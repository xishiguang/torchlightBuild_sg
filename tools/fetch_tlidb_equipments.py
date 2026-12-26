#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
从 tlidb.com 抓取《火炬之光：无限》打造页（Craft）数据，产出装备物品库：
  src/TorchlightBuild.Core/Data/equipments.json —— 38 种装备类型的基础装备（装备类型 + 基础词条）

用法：
  python tools/fetch_tlidb_equipments.py            # 抓取（带 tools/.cache/Craft.html 磁盘缓存）
  python tools/fetch_tlidb_equipments.py --offline  # 不联网，仅用缓存 html 重新解析

数据来源：
  - https://tlidb.com/cn/Craft  「词缀」页签主表：列 = 词缀效果 / 来源 / 类型
  - 英文名对照：https://tlidb.com/en/Craft 同表（按 modifier-id 集合一一对应，仅用于生成稳定 id）

规则摘要（与 AGENTS.md 第 11 节一致）：
  - 本次只收录 38 种非传奇装备类型（单手 10 / 双手 9 / 头部 3 / 胸甲 3 / 手套 3 / 鞋子 3 / 盾牌 3 / 项链 1 / 戒指 1 / 灵戒 1 / 腰带 1）。
  - 每件「基础装备」= 一个装备类型 + 该类型在 Craft 页主表中「类型 = 基础词缀」的全部词条（基础词条），保持页面顺序。
  - 基础词条保留 tlidb 原始档位（tier0 / tier1 / tier2 → T0 / T1 / T2）与全部数值项：
    每个 text-mod 解析为 { min, max, percent }，区间型如 +(20–24)% → min 20 / max 24 / percent true；
    固定值如 +1 → min = max = 1；纯文本词条（无 text-mod）ranges 为空数组。
  - 侵蚀基底、初阶 / 进阶 / 至臻前后缀、传奇装备词缀、序列词缀等本次不收录。
"""
import argparse
import html as html_mod
import json
import os
import re
import subprocess
import time

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CACHE_DIR = os.path.join(ROOT, "tools", ".cache")
DATA_JSON = os.path.join(ROOT, "src", "TorchlightBuild.Core", "Data", "equipments.json")

BASE = "https://tlidb.com/cn/"
SOURCE_URL = "https://tlidb.com/cn/Craft"
CACHE_NAME = "Craft.html"
UA = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0 Safari/537.36"

# 本次收录的装备分类与装备类型（顺序 = 装备库展示顺序）。
# 每项：(分类名, [(装备 id, 中文名, 英文名), ...])；英文名取自 https://tlidb.com/en/Craft（按 modifier-id 集合匹配）。
CATEGORIES = [
    ("单手", [
        ("claw", "爪", "Claw"),
        ("dagger", "匕首", "Dagger"),
        ("one-handed-sword", "单手剑", "One-Handed Sword"),
        ("one-handed-hammer", "单手锤", "One-Handed Hammer"),
        ("one-handed-axe", "单手斧", "One-Handed Axe"),
        ("wand", "法杖", "Wand"),
        ("rod", "灵杖", "Rod"),
        ("scepter", "魔杖", "Scepter"),
        ("cane", "手杖", "Cane"),
        ("pistol", "手枪", "Pistol"),
    ]),
    ("双手", [
        ("two-handed-sword", "双手剑", "Two-Handed Sword"),
        ("two-handed-hammer", "双手锤", "Two-Handed Hammer"),
        ("two-handed-axe", "双手斧", "Two-Handed Axe"),
        ("tin-staff", "锡杖", "Tin Staff"),
        ("cudgel", "武杖", "Cudgel"),
        ("bow", "弓", "Bow"),
        ("crossbow", "弩", "Crossbow"),
        ("musket", "火枪", "Musket"),
        ("fire-cannon", "火炮", "Fire Cannon"),
    ]),
    ("头部", [
        ("str-helmet", "力量头部", "STR Helmet"),
        ("dex-helmet", "敏捷头部", "DEX Helmet"),
        ("int-helmet", "智慧头部", "INT Helmet"),
    ]),
    ("胸甲", [
        ("str-chest-armor", "力量胸甲", "STR Chest Armor"),
        ("dex-chest-armor", "敏捷胸甲", "DEX Chest Armor"),
        ("int-chest-armor", "智慧胸甲", "INT Chest Armor"),
    ]),
    ("手套", [
        ("str-gloves", "力量手套", "STR Gloves"),
        ("dex-gloves", "敏捷手套", "DEX Gloves"),
        ("int-gloves", "智慧手套", "INT Gloves"),
    ]),
    ("鞋子", [
        ("str-boots", "力量鞋子", "STR Boots"),
        ("dex-boots", "敏捷鞋子", "DEX Boots"),
        ("int-boots", "智慧鞋子", "INT Boots"),
    ]),
    ("盾牌", [
        ("str-shield", "力量盾牌", "STR Shield"),
        ("dex-shield", "敏捷盾牌", "DEX Shield"),
        ("int-shield", "智慧盾牌", "INT Shield"),
    ]),
    ("项链", [
        ("necklace", "项链", "Necklace"),
    ]),
    ("戒指", [
        ("ring", "戒指", "Ring"),
    ]),
    ("灵戒", [
        ("spirit-ring", "灵戒", "Spirit Ring"),
    ]),
    ("腰带", [
        ("belt", "腰带", "Belt"),
    ]),
]

BASE_AFFIX_TYPE = "基础词缀"

TEXT_MOD_RE = re.compile(r'<span class="text-mod">(.*?)</span>', re.S)
# text-mod 内容只有 4 种形态：+(N–N) / (N–N) / +N / N（N 可为负数、小数；区间分隔符为 –）
MOD_RE = re.compile(
    r"^([+-]?)(?:\(\s*(-?\d+(?:\.\d+)?)\s*[–~—]\s*(-?\d+(?:\.\d+)?)\s*\)|(\d+(?:\.\d+)?))$"
)
TIER_RE = re.compile(r'class="tier (tier\d)"')
MODIFIER_ID_RE = re.compile(r'data-modifier-id="([^"]+)"')


def fetch(url, cache_name, offline=False):
    """带磁盘缓存与退避重试的下载；使用 curl（--compressed），失败抛异常。"""
    path = os.path.join(CACHE_DIR, cache_name)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    if os.path.exists(path) and os.path.getsize(path) > 0:
        return open(path, "rb").read()
    if offline:
        raise RuntimeError("离线模式缺少缓存：" + cache_name)
    last = None
    for attempt in range(5):
        r = subprocess.run(
            ["curl", "-sSL", "--compressed", "--max-time", "60", "-A", UA, "-e", BASE,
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


def plain_text(cell_html):
    """把单元格 HTML 转纯文本：<br/> 换行，去标签、反转义，统一短横线与空白。"""
    s = re.sub(r"<br\s*/?>", "\n", cell_html)
    s = re.sub(r"<[^>]+>", "", s)
    s = html_mod.unescape(s)
    s = s.replace("\u2013", "-").replace("\u2014", "-").replace("\xa0", " ")
    lines = [re.sub(r"\s+", " ", ln).strip() for ln in s.split("\n")]
    return [ln for ln in lines if ln]


def parse_mod(raw):
    """解析一个 text-mod 的数值：返回 (min, max)；无法识别返回 None。"""
    m = MOD_RE.match(raw)
    if not m:
        return None
    sign, a, b, n = m.group(1), m.group(2), m.group(3), m.group(4)
    if a is not None:
        lo, hi = float(a), float(b)
        if sign == "-":
            lo, hi = -lo, -hi
        if lo > hi:
            lo, hi = hi, lo
    else:
        value = float(n)
        if sign == "-":
            value = -value
        lo = hi = value

    def number(x):
        return int(x) if abs(x - round(x)) < 1e-9 else x

    return number(lo), number(hi)


def parse_base_affix(effect_html, modifier_id):
    """解析一条基础词条：档位、文本、数值项。"""
    tier_match = TIER_RE.search(effect_html)
    if not tier_match:
        raise ValueError("基础词条缺少 tier 档位：%s" % modifier_id)
    tier = int(tier_match.group(1)[len("tier"):])

    lines = plain_text(effect_html)
    if not lines:
        raise ValueError("基础词条缺少文本：%s" % modifier_id)

    ranges = []
    for m in TEXT_MOD_RE.finditer(effect_html):
        raw = html_mod.unescape(m.group(1)).strip()
        parsed = parse_mod(raw)
        if parsed is None:
            raise ValueError("无法解析的 text-mod 数值 %r（%s）" % (raw, modifier_id))
        lo, hi = parsed
        percent = effect_html[m.end():m.end() + 4].lstrip().startswith("%")
        ranges.append({"min": lo, "max": hi, "percent": percent})

    return {
        "modifierId": modifier_id,
        "tier": tier,
        "text": "\n".join(lines),
        "ranges": ranges,
    }


def parse_table_rows(html_text):
    """解析页面全部 <table>，返回 [[(effectHtml, source, type), ...], ...]（跳过表头）。"""
    tables = []
    for table in re.findall(r"<table.*?</table>", html_text, re.S):
        rows = []
        for tr in re.findall(r"<tr>(.*?)</tr>", table, re.S):
            tds = re.findall(r"<td>(.*?)</td>", tr, re.S)
            if len(tds) < 3:
                continue
            source = " ".join(plain_text(tds[1])).strip()
            affix_type = " ".join(plain_text(tds[2])).strip()
            rows.append((tds[0], source, affix_type))
        tables.append(rows)
    return tables


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--offline", action="store_true", help="仅使用 tools/.cache 里已下载的 html")
    args = parser.parse_args()

    html_text = fetch(SOURCE_URL, CACHE_NAME, args.offline).decode("utf-8")

    wanted = [(cat_name, equip_id, name, english) for cat_name, items in CATEGORIES for equip_id, name, english in items]
    wanted_names = {name for _, _, name, _ in wanted}

    # 主表 = 同时包含全部 38 种装备类型「基础词缀」的那张表（Craft 页「词缀」页签第 1 张表）。
    tables = parse_table_rows(html_text)
    main_rows = None
    best = -1
    for rows in tables:
        covered = {src for _, src, typ in rows if typ == BASE_AFFIX_TYPE and src in wanted_names}
        if len(covered) > best:
            best = len(covered)
            main_rows = rows
    if main_rows is None or best != len(wanted_names):
        covered = {src for _, src, typ in (main_rows or []) if typ == BASE_AFFIX_TYPE}
        missing = sorted(wanted_names - covered)
        raise ValueError("主表未覆盖全部装备类型，缺少：%s" % ", ".join(missing))

    # 按来源归集基础词条（保持页面顺序）。
    by_source = {}
    for effect_html, source, affix_type in main_rows:
        if affix_type != BASE_AFFIX_TYPE or source not in wanted_names:
            continue
        id_match = MODIFIER_ID_RE.search(effect_html)
        if not id_match:
            raise ValueError("基础词条缺少 data-modifier-id：%s" % " ".join(plain_text(effect_html)))
        by_source.setdefault(source, []).append(parse_base_affix(effect_html, id_match.group(1)))

    equipments = []
    seen_affix_ids = set()
    for cat_name, equip_id, name, english in wanted:
        affixes = by_source.get(name)
        if not affixes:
            raise ValueError("装备类型缺少基础词条：%s" % name)
        base_affixes = []
        for affix in affixes:
            affix_id = "equipment.%s.base.%s" % (equip_id, affix["modifierId"])
            if affix_id in seen_affix_ids:
                raise ValueError("基础词条 id 重复：%s" % affix_id)
            seen_affix_ids.add(affix_id)
            # 字段顺序：id 放最前，便于阅读与 diff。
            base_affixes.append({
                "id": affix_id,
                "modifierId": affix["modifierId"],
                "tier": affix["tier"],
                "text": affix["text"],
                "ranges": affix["ranges"],
            })
        equipments.append({
            "id": equip_id,
            "name": name,
            "englishName": english,
            "category": cat_name,
            "baseAffixes": base_affixes,
        })
        print("  %-18s %-6s 基础词条 %d 条" % (equip_id, name, len(base_affixes)))

    payload = {
        "source": SOURCE_URL,
        "fetchedAt": time.strftime("%Y-%m-%d"),
        "note": (
            "装备物品库：读取 tlidb Craft 页「词缀」主表中 38 种装备类型的基础词缀（类型 = 基础词缀），"
            "每个装备类型形成一件基础装备（装备类型 + 基础词条列表）。档位为 tlidb 原始 T0 / T1 / T2；"
            "数值项取自 text-mod（min / max / 是否百分比），固定值 min = max；纯文本词条 ranges 为空。"
            "侵蚀基底、初阶 / 进阶 / 至臻前后缀、传奇装备词缀、序列词缀等本次不收录。"
        ),
        "categories": [cat_name for cat_name, _ in CATEGORIES],
        "equipments": equipments,
    }

    os.makedirs(os.path.dirname(DATA_JSON), exist_ok=True)
    with open(DATA_JSON, "w", encoding="utf-8") as f:
        json.dump(payload, f, ensure_ascii=False, indent=1)
    total = sum(len(e["baseAffixes"]) for e in equipments)
    print("装备 %d 件（%d 类），基础词条 %d 条，写入 %s（%.1f KB）" % (
        len(equipments), len(CATEGORIES), total, DATA_JSON, os.path.getsize(DATA_JSON) / 1024.0))


if __name__ == "__main__":
    main()
