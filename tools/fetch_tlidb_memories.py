#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
从 tlidb.com 抓取《火炬之光：无限》英雄追忆（Hero Memories）数据，产出：
  1) src/TorchlightBuild.Core/Data/memories.json        —— 3 个追忆 × (基础 / 固有 / 随机) 词缀与全部档位数值
  2) src/TorchlightBuild.App/Assets/Memories/*.png      —— 3 个追忆图标（量化 PNG，WPF 可直接加载）

用法：
  python tools/fetch_tlidb_memories.py            # 抓取全部（带 tools/.cache 磁盘缓存）
  python tools/fetch_tlidb_memories.py --offline  # 不联网，仅用缓存 html 重新解析

数据来源：
  - https://tlidb.com/cn/Hero_Memories      英雄追忆页：英雄追忆列表 / 基础属性 / 固有词缀 / 随机词缀
  - https://tlidb.com/cn/Memory_of_Origin   物品页：基础属性的 40 个档位（基础属性随强化等级逐级提升）

规则摘要（与 AGENTS.md 第 8 节一致）：
  - 槽位 0 暂不可选；槽位 1/2/3 = 本源的追忆 / 守己的追忆 / 奋进的追忆。
  - 每个追忆：1 基础词条 + 2 固有词条 + 2 随机词条（复苏词条暂不纳入）。
  - 基础属性按追忆稀有度取三档数值（稀有 / 卓越 / 至臻），由 BASE_RARITY_VALUES 覆盖 tlidb 的 40 档数据；
    固有词缀 3 档（T1~T3）；随机词缀 4 档（T0~T3）。
  - 稀有度 稀有 / 卓越 / 至臻 → 绑定追忆等级 30 / 40 / 50。
"""
import argparse
import html as html_mod
import io
import json
import os
import re
import subprocess
import sys
import time

from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CACHE_DIR = os.path.join(ROOT, "tools", ".cache")
DATA_JSON = os.path.join(ROOT, "src", "TorchlightBuild.Core", "Data", "memories.json")
ASSET_DIR = os.path.join(ROOT, "src", "TorchlightBuild.App", "Assets", "Memories")

BASE = "https://tlidb.com/cn/"

# 基础属性三档数值（稀有 / 卓越 / 至臻，分别对应追忆 30 / 40 / 50 级）
BASE_RARITY_VALUES = {
    "力量": (70, 90, 110), "敏捷": (70, 90, 110), "智慧": (70, 90, 110),
    "伤害": (84, 108, 132), "召唤物伤害": (84, 108, 132),
    "最大生命": (257, 330, 403), "最大魔力": (140, 180, 220), "最大护盾": (408, 525, 642),
    "护甲值": (3700, 4320, 5280), "闪避值": (3700, 4320, 5280),
    "召唤物攻击速度": (28, 36, 44), "召唤物施法速度": (28, 36, 44),
    "攻击速度": (28, 36, 44), "施法速度": (28, 36, 44), "移动速度": (19, 25, 30),
}


def override_base_tiers(defs):
    """基础属性不再使用 tlidb 的 40 档：改写为三档（至臻 → 卓越 → 稀有，由好到差）。"""
    for d in defs:
        values = BASE_RARITY_VALUES.get(d["name"])
        if values is None:
            raise KeyError("基础属性缺少三档数值配置：%s" % d["name"])
        rare, excellent, pinnacle = values
        pct = d["valueType"] == "percent"
        tiers = []
        for label, value in (("至臻", pinnacle), ("卓越", excellent), ("稀有", rare)):
            text = ("+%g%% %s" if pct else "+%g %s") % (value, d["name"])
            tiers.append({
                "tier": label, "text": text, "level": 1, "weight": 0,
                "min": float(value), "max": float(value), "percent": pct,
            })
        d["tiers"] = tiers
UA = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0 Safari/537.36"
ICON_SIZE = (112, 160)  # 追忆原图为 112×160（7:10），保持原始比例，禁止压成正方形

# 追忆：槽位 / 中文名 / 图标 / 文件名 / tlidb 页面 slug
MEMORIES = [
    {"id": "origin", "slot": 1, "name": "本源的追忆", "shortName": "本源", "icon": "memory_origin.png", "page": "Memory_of_Origin"},
    {"id": "discipline", "slot": 2, "name": "守己的追忆", "shortName": "守己", "icon": "memory_discipline.png", "page": "Memory_of_Discipline"},
    {"id": "progress", "slot": 3, "name": "奋进的追忆", "shortName": "奋进", "icon": "memory_progress.png", "page": "Memory_of_Progress"},
]

# 词缀族（去掉数值后的文本）→ 英文 slug（用于生成稳定 id）
FAMILY_SLUG = {
    # 基础属性
    "力量": "strength", "敏捷": "dexterity", "智慧": "intelligence",
    "伤害": "damage", "召唤物伤害": "minion-damage",
    "最大生命": "max-life", "最大魔力": "max-mana",
    "护甲值": "armor", "闪避值": "evasion", "最大护盾": "max-energy-shield",
    "攻击速度": "attack-speed", "施法速度": "cast-speed", "移动速度": "movement-speed",
    "召唤物攻击速度": "minion-attack-speed", "召唤物施法速度": "minion-cast-speed",
    # 固有词缀
    "英雄特性等级": "trait-level",
    "火焰抗性上限": "fire-max-resistance", "冰冷抗性上限": "ice-max-resistance",
    "闪电抗性上限": "lightning-max-resistance", "腐蚀抗性上限": "erosion-max-resistance",
    "技能范围": "skill-area", "暴击伤害": "crit-damage", "投射物速度": "projectile-speed",
    "暴击值": "crit-value", "加剧效果": "aggravate-effect", "收割回复速度": "reap-recovery-speed",
    "召唤物暴击伤害": "minion-crit-damage", "召唤物暴击值": "minion-crit-value",
    "攻击格挡率": "attack-block-chance", "法术格挡率": "spell-block-chance",
    "几率避免元素异常状态": "avoid-elemental-ailment-chance",
    "免疫减速": "immune-slow", "免疫致盲": "immune-blind", "免疫虚弱": "immune-weakness",
    "免疫瘫痪": "immune-paralysis", "受到诅咒效果": "curse-effect-taken",
    "冷却回复速度": "cooldown-recovery-speed",
    "免疫点燃": "immune-ignite", "免疫凋零伤害": "immune-wither", "免疫创伤伤害": "immune-trauma",
    "技能效果持续时间": "skill-effect-duration",
    # 随机词缀
    "攻击暴击伤害": "attack-crit-damage", "法术暴击伤害": "spell-crit-damage",
    "物理技能暴击伤害": "physical-skill-crit-damage", "火焰技能暴击伤害": "fire-skill-crit-damage",
    "冰冷技能暴击伤害": "ice-skill-crit-damage", "闪电技能暴击伤害": "lightning-skill-crit-damage",
    "腐蚀技能暴击伤害": "erosion-skill-crit-damage",
    "攻击暴击值": "attack-crit-value", "法术暴击值": "spell-crit-value",
    "攻击与施法速度": "attack-and-cast-speed", "攻击伤害": "attack-damage",
    "法术伤害": "spell-damage", "物理伤害": "physical-damage", "冰冷伤害": "ice-damage",
    "火焰伤害": "fire-damage", "闪电伤害": "lightning-damage", "腐蚀伤害": "erosion-damage",
    "持续伤害": "dot-damage", "魔灵之源效果": "spirit-source-effect", "贯注速度": "channel-speed",
    "连携起手技": "combo-opener-finisher", "地面蓄能回复速度": "ground-charge-recovery-speed",
}

# 少数词缀在库中的显示名 / 属性键覆盖（默认：显示名 = 族名，属性键 = 族名）
NAME_OVERRIDE = {
    "免疫点燃": ("免疫点燃伤害与效果", "免疫点燃"),
    "连携起手技": ("连携：起手技 / 终结技", "连携起手技与终结技"),
}
STAT_OVERRIDE = {
    "护甲值": "护甲",  # 与 StatKeys.Armor 对齐
}


def fetch(url, cache_name):
    """带磁盘缓存与退避重试的下载；使用 curl（--compressed），失败抛异常。"""
    path = os.path.join(CACHE_DIR, cache_name)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    if os.path.exists(path) and os.path.getsize(path) > 0:
        return open(path, "rb").read()
    last = None
    for attempt in range(5):
        r = subprocess.run(
            ["curl", "-sSL", "--compressed", "--max-time", "40", "-A", UA, "-e", BASE,
             "-o", path, "-w", "%{http_code}", url],
            capture_output=True, text=True,
        )
        code = r.stdout.strip()
        if r.returncode == 0 and code == "200" and os.path.exists(path) and os.path.getsize(path) > 0:
            return open(path, "rb").read()
        last = RuntimeError("下载失败 %s -> HTTP %s %s" % (url, code, r.stderr.strip()))
        if os.path.exists(path):
            os.remove(path)
        if code in ("403", "404"):
            break
        time.sleep(2.0 * (attempt + 1))
    raise last


def save_png(webp_bytes, out_path, size):
    im = Image.open(io.BytesIO(webp_bytes)).convert("RGBA")
    if im.size != size:
        # 等比缩放到最大不超过 size；追忆原图为 112×160，保留 7:10 比例
        scale = min(size[0] / im.width, size[1] / im.height)
        im = im.resize((max(1, round(im.width * scale)), max(1, round(im.height * scale))), Image.LANCZOS)
    q = im.quantize(colors=256, method=Image.FASTOCTREE, dither=Image.NONE)
    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    q.save(out_path, "PNG", optimize=True)


def clean_cell(cell):
    """把单元格 HTML 转纯文本：<br/> 换行，去标签、反转义、压空白。"""
    s = re.sub(r"<br\s*/?>", "\n", cell)
    s = re.sub(r"<[^>]+>", "", s)
    s = html_mod.unescape(s).replace("\u2013", "-").replace("\xa0", " ")
    lines = [re.sub(r"\s+", " ", ln).strip() for ln in s.split("\n")]
    return [ln for ln in lines if ln]


def parse_table(html_text, start_marker, end_marker):
    """解析 start_marker 与 end_marker 之间的表格，返回 [[td文本列表...], ...]（跳过表头）。"""
    s = html_text.find(start_marker)
    if s < 0:
        raise ValueError("找不到起始标记 %r" % start_marker)
    e = html_text.find(end_marker, s)
    body = html_text[s:e] if e > 0 else html_text[s:]
    rows = []
    for tr in re.findall(r"<tr[^>]*>(.*?)</tr>", body, re.S):
        tds = re.findall(r"<td[^>]*>(.*?)</td>", tr, re.S)
        if tds:
            rows.append([clean_cell(td) for td in tds])
    return rows


NUM_RE = re.compile(r"^([+-]?)\(?\s*(-?\d+(?:\.\d+)?)\s*(?:-\s*(-?\d+(?:\.\d+)?))?\s*\)?\s*(%?)")
STRIP_NUM_RE = re.compile(r"[+-]?\(?\s*-?\d+(?:\.\d+)?(?:\s*-\s*-?\d+(?:\.\d+)?)?\s*\)?\s*%?\s*")


def parse_numeric(lines):
    """从词缀文本解析数值：返回 (min, max, percent, matched_prefix_len)；无数值返回 None。"""
    first = lines[0]
    m = NUM_RE.match(first)
    if not m:
        return None
    sign, a, b, pct = m.group(1), m.group(2), m.group(3), m.group(4)

    def num(txt):
        v = float(txt)
        return -abs(v) if sign == "-" else v

    lo = num(a)
    hi = num(b) if b is not None else lo
    if lo > hi:
        lo, hi = hi, lo
    return lo, hi, pct == "%", m.end()


def family_of(text):
    """词缀族（去掉数值后的名字），如 "+90 力量" → "力量"、"+（18-22）% 移动速度" → "移动速度"。"""
    name = STRIP_NUM_RE.sub("", text)
    name = re.sub(r"\s+", " ", name).strip()
    if "免疫点燃伤害" in text:
        return "免疫点燃"
    if "连携起手技" in text:
        return "连携起手技"
    if "攻击与施法速度" in text:
        return "攻击与施法速度"
    return name


def parse_affix_rows(rows, slot):
    """把 tlidb 表格行（来源, tier, 文本, level, weight）按 (来源, 词缀族) 聚合成词缀定义列表。"""
    grouped = {}  # (source_name, family) -> {"tiers": [...], "min":..., "max":..., "percent": bool, "first": text}
    order = []
    for cells in rows:
        if len(cells) < 5:
            continue
        tier_txt = " ".join(cells[0])
        lines = cells[1]
        text = " / ".join(lines)
        level_txt = cells[2][0] if cells[2] else ""
        weight_txt = cells[3][0] if cells[3] else ""
        source = " ".join(cells[4]).strip()
        family = family_of(text)
        key = (source, family)
        if key not in grouped:
            grouped[key] = {"tiers": [], "lines": []}
            order.append(key)
        num = parse_numeric(lines)
        tier = {"tier": tier_txt, "text": text, "level": int(level_txt or 0), "weight": int(weight_txt or 0)}
        if num:
            lo, hi, pct, _ = num
            tier["min"] = round(lo, 4)
            tier["max"] = round(hi, 4)
            tier["percent"] = pct
        grouped[key]["tiers"].append(tier)

    definitions = []
    for key in order:
        source, family = key
        g = grouped[key]
        tiers = g["tiers"]
        with_num = [t for t in tiers if "min" in t]
        percent = with_num[0]["percent"] if with_num else False
        name, stat = NAME_OVERRIDE.get(family, (family, STAT_OVERRIDE.get(family, family)))
        slug = FAMILY_SLUG.get(family)
        if not slug:
            raise KeyError("缺少英文 slug 映射：%r（请补充 FAMILY_SLUG）" % family)
        definitions.append({
            "family": family,
            "source": source,
            "slot": slot,
            "slug": slug,
            "name": name,
            "stat": stat,
            "valueType": "percent" if percent else "flat",
            "numeric": bool(with_num),
            "tiers": tiers,
        })
    return definitions


def parse_memory_list(html_text):
    """英雄追忆页签：3 个追忆的图标与页面链接。"""
    s = html_text.find('<div id="英雄追忆" class="tab-pane')
    e = html_text.find('<div id="基础属性" class="tab-pane', s)
    seg = html_text[s:e]
    items = []
    for m in re.finditer(r'<img src="([^"]+)"[^>]*>.*?<a [^>]*href="(Memory_of_[A-Za-z]+)"', seg, re.S):
        items.append({"iconUrl": m.group(1), "page": m.group(2)})
    return items


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--offline", action="store_true", help="仅使用 tools/.cache 里已下载的 html")
    args = parser.parse_args()

    if args.offline:
        def offline_fetch(url, cache_name):
            path = os.path.join(CACHE_DIR, cache_name)
            if not os.path.exists(path):
                raise RuntimeError("离线模式缺少缓存文件：%s" % path)
            return open(path, "rb").read()
        global fetch
        fetch = offline_fetch

    overview = fetch(BASE + "Hero_Memories", "hero_memories.html").decode("utf-8")
    item_page = fetch(BASE + "Memory_of_Origin", "Memory_of_Origin.html").decode("utf-8")

    # ---------- 追忆图标 ----------
    icons = parse_memory_list(overview)
    if len(icons) != len(MEMORIES):
        raise ValueError("英雄追忆列表数量不符：%d（期望 %d）" % (len(icons), len(MEMORIES)))

    # ---------- 词缀表 ----------
    base_rows = parse_table(item_page, '<div id="基础属性" class="tab-pane', '<div id="固有词缀" class="tab-pane')
    inherent_rows = parse_table(overview, '<div id="固有词缀" class="tab-pane', '<div id="随机词缀" class="tab-pane')
    random_rows = parse_table(overview, '<div id="随机词缀" class="tab-pane', '<div id="英雄追忆-成长之路" class="tab-pane')

    base_defs = parse_affix_rows(base_rows, "base")
    override_base_tiers(base_defs)
    inherent_defs = parse_affix_rows(inherent_rows, "inherent")
    random_defs = parse_affix_rows(random_rows, "random")

    print("基础属性词缀 %d 条（档位数 %s）" % (len(base_defs), sorted({len(d["tiers"]) for d in base_defs})))
    print("固有词缀 %d 条（档位数 %s）" % (len(inherent_defs), sorted({len(d["tiers"]) for d in inherent_defs})))
    print("随机词缀 %d 条（档位数 %s）" % (len(random_defs), sorted({len(d["tiers"]) for d in random_defs})))

    memories = []
    for idx, mem in enumerate(MEMORIES):
        icon_info = icons[idx]
        icon_url = icon_info["iconUrl"]
        try:
            save_png(fetch(icon_url, "mem_" + mem["id"] + ".webp"), os.path.join(ASSET_DIR, mem["icon"]), ICON_SIZE)
        except Exception as ex:  # 图标下载失败不致命：界面会降级为占位底色
            print("  [warn] 图标下载失败 %s: %s" % (icon_url, ex), file=sys.stderr)

        def build_pool(defs):
            pool = []
            for d in defs:
                if d["source"] != mem["name"]:
                    continue
                pool.append({
                    "id": "memory.%s.%s.%s" % (mem["id"], d["slot"], d["slug"]),
                    "slot": d["slot"],
                    "name": d["name"],
                    "stat": d["stat"],
                    "valueType": d["valueType"],
                    "kind": "normal",
                    "numeric": d["numeric"],
                    "tiers": d["tiers"],
                })
            return pool

        memories.append({
            "id": mem["id"],
            "slot": mem["slot"],
            "name": mem["name"],
            "shortName": mem["shortName"],
            "slug": mem["page"],
            "icon": mem["icon"],
            "iconUrl": icon_url,
            "base": build_pool(base_defs),
            "inherent": build_pool(inherent_defs),
            "random": build_pool(random_defs),
        })
        print("  %s：基础 %d · 固有 %d · 随机 %d" % (mem["name"], len(memories[-1]["base"]), len(memories[-1]["inherent"]), len(memories[-1]["random"])))

    payload = {
        "source": "https://tlidb.com/cn/Hero_Memories",
        "itemSource": "https://tlidb.com/cn/Memory_of_Origin",
        "fetchedAt": time.strftime("%Y-%m-%d"),
        "note": (
            "英雄追忆词缀取自 tlidb 英雄追忆页。基础属性为三档（稀有 / 卓越 / 至臻，分别对应追忆 30 / 40 / 50 级），"
            "按追忆稀有度取值；固有词缀 T1~T3；随机词缀 T0~T3。复苏词条暂不纳入。"
        ),
        "memories": memories,
    }
    os.makedirs(os.path.dirname(DATA_JSON), exist_ok=True)
    with open(DATA_JSON, "w", encoding="utf-8") as f:
        json.dump(payload, f, ensure_ascii=False, indent=1)
    print("写入 %s（%.1f KB）" % (DATA_JSON, os.path.getsize(DATA_JSON) / 1024.0))


if __name__ == "__main__":
    main()
