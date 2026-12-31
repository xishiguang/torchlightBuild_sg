#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
从 tlidb.com 抓取《火炬之光：无限》三类技能数据，产出：
  src/TorchlightBuild.Core/Data/skills.json
    - active  ：主动技能库（214 个，技能等级 1 ~ 21）
    - support ：辅助技能库（468 个 = 普通 155 + 华贵 148 + 崇高 165，技能等级 1 ~ 40）
    - passive ：被动技能库（55 个，技能等级 1 ~ 40）

用法：
  python tools/fetch_tlidb_skills.py            # 抓取全部（使用 tools/.cache/skills/ 缓存）
  python tools/fetch_tlidb_skills.py --offline  # 不联网，只用缓存重新解析

规则摘要（与 AGENTS.md 第 10 节一致）：
  - 数据来源：Active_Skill / Support_Skill / Passive_Skill 三个列表页 + 每个技能的详情页；
    华贵 / 崇高辅助另从 Magnificent_Support_Skill（148）/ Noble_Support_Skill（165）列表页与详情页抓取，合并进 support。
  - 技能数值只保留 1 ~ 21 级（主动，供 21 级技能选择与悬浮数值）/ 1 ~ 40 级（辅助、被动）；主动 22 ~ 40 级不收录；主动 21 级页面无 damage_effective 栏（伤害倍率与 20 级一致），模型层回退卡片伤害倍率。
  - 每个技能都带标签：页面列表上的原生标签（保留原顺序、去重）+ 类型标签（主动 / 辅助 / 被动）。
  - 没有「成长」表的技能（页面未提供逐级数值）记为 levels = []，其说明保留在 simpleText / detailsText 中。
  - 召唤技能的「Minion /60」召唤物属性表不在技能等级数据范围内，未收录。
"""
import argparse
import concurrent.futures
import html as html_mod
import json
import os
import re
import subprocess
import time

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CACHE_DIR = os.path.join(ROOT, "tools", ".cache")
PAGE_DIR = os.path.join(CACHE_DIR, "skills")
DATA_JSON = os.path.join(ROOT, "src", "TorchlightBuild.Core", "Data", "skills.json")

BASE = "https://tlidb.com/cn/"
UA = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0 Safari/537.36"

# 列表页 → 类型键 / 标题 / 类型标签 / 收录等级上限
KINDS = (
    ("Active", "active", "主动技能", "主动", 21),
    ("Support", "support", "辅助技能", "辅助", 40),
    ("Passive", "passive", "被动技能", "被动", 40),
)
SOURCES = {
    "active": "https://tlidb.com/cn/Active_Skill",
    "support": "https://tlidb.com/cn/Support_Skill",
    "passive": "https://tlidb.com/cn/Passive_Skill",
    "magnificent": "https://tlidb.com/cn/Magnificent_Support_Skill",
    "noble": "https://tlidb.com/cn/Noble_Support_Skill",
    "activationMedium": "https://tlidb.com/cn/Activation_Medium_Skill",
}

# 华贵 / 崇高辅助（专属辅助）列表页：仍属于 Support，但各自用独立页面 / 详情内容 / 独立 supportType 标记。
EXTRA_SUPPORT_KINDS = (
    ("Magnificent", "Magnificent_Support_Skill", "华贵辅助技能", "magnificent"),
    ("Noble", "Noble_Support_Skill", "崇高辅助技能", "noble"),
)

# 触媒技能（Activation_Medium_Skill，29 个，Tier 0~3 品质档位，归入独立 activationMedium 数组）。
ACTIVATION_MEDIUM_KIND = ("ActivationMedium", "Activation_Medium_Skill", "触媒技能", "触媒", "activationMedium")
WORKERS = 8


def fetch_page(slug, offline=False):
    """读取（必要时下载）某个页面到缓存；返回 HTML 文本。"""
    path = os.path.join(PAGE_DIR, slug + ".html")
    if os.path.exists(path) and os.path.getsize(path) > 2000:
        return open(path, encoding="utf-8", errors="replace").read()
    if offline:
        raise RuntimeError("离线模式缺少缓存：" + os.path.basename(path))
    last = None
    for attempt in range(5):
        r = subprocess.run(
            ["curl", "-sSL", "--compressed", "--max-time", "40", "-A", UA, "-e", BASE,
             "-o", path, "-w", "%{http_code}", BASE + slug],
            capture_output=True, text=True,
        )
        code = r.stdout.strip()
        if r.returncode == 0 and code == "200" and os.path.exists(path) and os.path.getsize(path) > 2000:
            return open(path, encoding="utf-8", errors="replace").read()
        last = RuntimeError("下载失败 %s -> HTTP %s %s" % (slug, code, r.stderr.strip()))
        if os.path.exists(path):
            os.remove(path)
        time.sleep(1.5 * (attempt + 1))
    raise last


def clean_text(raw):
    """把 tlidb 的描述 HTML 转成纯文本：<br> 换行，<hr> 空行分段，<e> 保留链接文字。"""
    raw = re.sub(r"<br\s*/?>", "\n", raw)
    raw = re.sub(r"<hr[^>]*?>", "\n\n", raw)
    raw = re.sub(r"</?RichText[^>]*>", "", raw)
    raw = re.sub(r"<[^>]+>", "", raw)
    raw = html_mod.unescape(raw).replace("\xa0", " ")
    lines = [re.sub(r"[ \t]+", " ", ln).strip() for ln in raw.split("\n")]
    text = "\n".join(lines)
    text = re.sub(r"\n{3,}", "\n\n", text)
    return text.strip()


def parse_list(html, heading):
    """解析列表页的技能卡片：id / 名称 / 图标 / 原生标签（保持页面顺序，按 slug 去重）。"""
    declared = re.search(re.escape(heading) + r"\s*/\s*(\d+)", html)
    if not declared:
        raise ValueError("找不到「%s /N」数量标题" % heading)
    expected_total = int(declared.group(1))

    entries = []
    seen = set()
    for m in re.finditer(r'<div class="col"><div class="d-flex border-top rounded">([\s\S]*?)</div></div></div>', html):
        card = m.group(1)
        link = re.search(r'<a data-hover="([^"]+)" href="([^"]+)"><img src="([^"]+)"', card)
        if not link:
            continue
        hover, slug, icon_url = link.groups()
        name_m = re.search(r'href="%s">([^<]+)</a>' % re.escape(slug), card)
        if not name_m:
            continue
        if slug in seen:
            continue
        seen.add(slug)
        tags = []
        for _tid, _filter, label in re.findall(
            r'data-skilltagid="([^"]*)"[^>]*data-filter="([^"]*)"[^>]*>([^<]+)</span>', card
        ):
            label = html_mod.unescape(label).strip()
            if label and label not in tags:
                tags.append(label)
        entries.append(
            {
                "id": slug,
                "name": html_mod.unescape(name_m.group(1)).strip(),
                "iconUrl": icon_url,
                "hover": hover,
                "nativeTags": tags,
            }
        )
    if len(entries) != expected_total:
        raise ValueError("%s 列表数量不一致：标题 %d，解析到 %d" % (heading, expected_total, len(entries)))
    return entries


def parse_detail(html, entry, kind, kind_tag, max_level):
    """解析技能详情页：卡片数值、描述文本、成长表（1 ~ max_level 级）。"""
    h1s = [m.start() for m in re.finditer(r"<h1[^>]*>", html)]
    if not h1s:
        raise ValueError("详情页缺少 <h1>：" + entry["id"])
    seg = html[h1s[0]:h1s[1] if len(h1s) > 1 else len(html)]
    title = clean_text(re.search(r"<h1[^>]*>([\s\S]*?)</h1>", seg).group(1))
    if title != entry["name"]:
        raise ValueError("%s 标题不一致：%s / %s" % (entry["id"], title, entry["name"]))

    j = seg.find('<div class="card ui_item')
    k = seg.find('<div class="card-header">Info</div>')
    if j < 0:
        raise ValueError("详情页缺少技能卡片：" + entry["id"])
    card = seg[j:k if k > j else j + 20000]

    # 卡片数值（主属性 / 魔力消耗 / 施法速度 / 伤害倍率 / 冷却时间 / 魔力消耗倍率 / 魔力封印）
    stats = []
    for label, value in re.findall(
        r'<div class="d-flex justify-content-center">\s*<div>([^<]+)</div>\s*<div[^>]*>([\s\S]*?)</div>\s*</div>',
        card,
    ):
        label = clean_text(label).rstrip("：:").strip()
        value = clean_text(value)
        if label and value:
            stats.append({"label": label, "value": value})

    weapon = re.search(r'<div class="fst-italic" data-block="weapon_restrict_description">([\s\S]*?)</div>', card)
    weapon_restriction = clean_text(weapon.group(1)) if weapon else ""

    minion_skills = []
    detail_block = re.search(r'<div data-block="detail">([\s\S]*?)</div>', card)
    if detail_block:
        detail_text = clean_text(detail_block.group(1))
        if detail_text.startswith("召唤物技能:"):
            body = detail_text[len("召唤物技能:"):].strip()
            minion_skills = [s.strip() for s in re.split(r"[,，]\s*", body) if s.strip()]

    # Simple / Details 描述块（每块是一个 <div class="explicitMod">）
    blocks = [(m.start(), m.group(1)) for m in re.finditer(r'<div class="explicitMod">([\s\S]*?)</div>', card)]
    simple_at = card.find("Simple</div>")
    details_at = card.find("Details</div>")
    simple_blocks = [b for pos, b in blocks if simple_at >= 0 and pos > simple_at and (details_at < 0 or pos < details_at)]
    detail_blocks = [b for pos, b in blocks if details_at >= 0 and pos > details_at]
    if not simple_blocks:
        raise ValueError("详情页缺少 Simple 描述：" + entry["id"])
    # 辅助技能在 Simple 之后还有一个不带标签的简写块，只取带 Simple 标签的第一块
    if kind == "Support":
        simple_blocks = simple_blocks[:1]
    simple_text = "\n".join(clean_text(b) for b in simple_blocks if clean_text(b))
    details_text = "\n".join(clean_text(b) for b in detail_blocks if clean_text(b))

    # 成长表（level / Descript）：主动取 1 ~ 21 级，辅助与被动取 1 ~ 40 级。
    # 只认「成长 /N」卡片下的表；召唤技能的「Minion /N」召唤物表不使用。
    levels = []
    growth_at = seg.find('<div class="card-header">成长')
    table_html = ""
    if growth_at >= 0:
        table_at = seg.find("<table", growth_at)
        table_end = seg.find("</table>", table_at) if table_at >= 0 else -1
        if table_at < 0 or table_end < 0:
            raise ValueError("%s 的「成长」卡片缺少数据表" % entry["id"])
        table_html = seg[table_at:table_end]
    headers = tuple(clean_text(h) for h in re.findall(r"<th[^>]*>([^<]*)</th>", table_html[:table_html.find("</tr>")])) if table_html else ()
    tier_texts = []
    if table_html and headers == ("Tier", "name") and kind == "Support":
        # 华贵 / 崇高 / 触媒辅助页面有「成长 /N」但结构为 Tier / name（品质档位），不是 1~40 级成长表；
        # 按固定描述技能处理（Simple 保留），并把各 Tier 档位文本另存 tierTexts，不强行映射成等级。
        for tier, content in re.findall(r"<tr><td>(\d+)</td><td>([\s\S]*?)</td></tr>", table_html):
            tier_texts.append({"tier": int(tier), "text": clean_text(content)})
        table_html = ""
    if table_html and headers != ("level", "Descript"):
        raise ValueError("%s 出现未知成长数据表：%s" % (entry["id"], headers))
    if table_html:
        rows = {}
        for lv_text, content in re.findall(r"<tr><td>(\d+)</td><td>([\s\S]*?)</td></tr>", table_html):
            rows[int(lv_text)] = content
        missing = [lv for lv in range(1, max_level + 1) if lv not in rows]
        if missing:
            raise ValueError("%s 成长表缺少等级：%s" % (entry["id"], missing))
        for lv in range(1, max_level + 1):
            content = rows[lv]
            des = re.search(r'<div data-source="des">([\s\S]*?)</div>\s*(?=<div data-source=|$)', content)
            text = clean_text(des.group(1)) if des else ""
            if not text:
                raise ValueError("%s 的 %d 级缺少描述" % (entry["id"], lv))
            effective = re.search(r'<div data-source="damage_effective">([\s\S]*?)</div>', content)
            item = {"level": lv, "text": text}
            if effective:
                item["damageSummary"] = clean_text(effective.group(1))
            levels.append(item)

    tags = list(entry["nativeTags"])
    if kind_tag not in tags:
        tags.append(kind_tag)

    skill = {
        "id": entry["id"],
        "name": entry["name"],
        "kind": kind,
        "iconUrl": entry["iconUrl"],
        "tags": tags,
        "simpleText": simple_text,
        "detailsText": details_text,
        "stats": stats,
        "levels": levels,
    }
    if weapon_restriction:
        skill["weaponRestriction"] = weapon_restriction
    if minion_skills:
        skill["minionSkills"] = minion_skills
    if tier_texts:
        skill["tierTexts"] = tier_texts
        if kind_tag == "触媒" and not details_text:
            skill["detailsText"] = "\n".join("Tier %d：%s" % (t["tier"], t["text"]) for t in tier_texts)
    return skill


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--offline", action="store_true")
    args = parser.parse_args()
    os.makedirs(PAGE_DIR, exist_ok=True)

    listing = {}
    for kind, key, heading, kind_tag, max_level in KINDS:
        listing[kind] = parse_list(fetch_page(kind + "_Skill", offline=args.offline), heading)
    for kind, slug, heading, support_type in EXTRA_SUPPORT_KINDS:
        listing[kind] = parse_list(fetch_page(slug, offline=args.offline), heading)
    am_kind, am_slug, am_heading, am_tag, am_key = ACTIVATION_MEDIUM_KIND
    listing[am_kind] = parse_list(fetch_page(am_slug, offline=args.offline), am_heading)

    # 并发补齐详情页缓存（已缓存则直接读取）
    all_entries = [e for kind, _, _, _, _ in KINDS for e in listing[kind]]
    all_entries += [e for kind, _, _, _ in EXTRA_SUPPORT_KINDS for e in listing[kind]]
    all_entries += listing[am_kind]
    if not args.offline:
        with concurrent.futures.ThreadPoolExecutor(max_workers=WORKERS) as pool:
            list(pool.map(lambda e: fetch_page(e["id"], offline=False), all_entries))

    ids = set()
    payload = {
        "sources": SOURCES,
        "fetchedAt": time.strftime("%Y-%m-%d"),
        "note": "数据来自 tlidb 编年史技能页（测试期数据，可能随版本变动）；主动 1~21 级，辅助 / 被动 1~40 级；"
                "标签 = 页面原生标签 + 类型标签（主动 / 辅助 / 被动 / 触媒）；"
                "辅助包含普通 / 华贵 / 崇高（supportType），触媒技能单列 activationMedium（Tier 0~3 品质档位）。",
    }
    summary = []
    total_levels = 0
    for kind, key, heading, kind_tag, max_level in KINDS:
        skills = []
        for entry in listing[kind]:
            if entry["id"] in ids:
                raise ValueError("技能 id 重复：" + entry["id"])
            ids.add(entry["id"])
            html = fetch_page(entry["id"], offline=True)
            skills.append(parse_detail(html, entry, kind, kind_tag, max_level))
        payload[key] = skills
        with_levels = sum(1 for s in skills if s["levels"])
        total_levels += sum(len(s["levels"]) for s in skills)
        summary.append("%s %d（有成长表 %d，固定描述 %d，各 %d 级）" % (
            heading, len(skills), with_levels, len(skills) - with_levels, max_level))

    # 华贵 / 崇高辅助并入 support 数组，并写入 supportType（普通辅助缺省即可）
    for kind, slug, heading, support_type in EXTRA_SUPPORT_KINDS:
        skills = []
        for entry in listing[kind]:
            if entry["id"] in ids:
                raise ValueError("技能 id 重复：" + entry["id"])
            ids.add(entry["id"])
            html = fetch_page(entry["id"], offline=True)
            skill = parse_detail(html, entry, "Support", "辅助", 40)
            skill["supportType"] = support_type
            skills.append(skill)
        payload["support"].extend(skills)
        with_levels = sum(1 for s in skills if s["levels"])
        total_levels += sum(len(s["levels"]) for s in skills)
        summary.append("%s %d（有成长表 %d，固定描述 %d，各 40 级）" % (
            heading, len(skills), with_levels, len(skills) - with_levels))

    activation_skills = []
    for entry in listing[am_kind]:
        if entry["id"] in ids:
            raise ValueError("技能 id 重复：" + entry["id"])
        ids.add(entry["id"])
        html = fetch_page(entry["id"], offline=True)
        skill = parse_detail(html, entry, "Support", am_tag, 40)
        skill["supportType"] = am_key
        if am_tag not in skill["tags"]:
            skill["tags"].append(am_tag)
        activation_skills.append(skill)
    payload[am_key] = activation_skills
    summary.append("%s %d（Tier 0~3 品质档位，固定描述）" % (am_heading, len(activation_skills)))

    with open(DATA_JSON, "w", encoding="utf-8", newline="\n") as f:
        json.dump(payload, f, ensure_ascii=False, indent=1)
        f.write("\n")

    for line in summary:
        print(line)
    print("等级条目共 %d 条 → %s（%.1f KB）" % (total_levels, DATA_JSON, os.path.getsize(DATA_JSON) / 1024.0))


if __name__ == "__main__":
    main()
