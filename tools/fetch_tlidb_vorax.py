#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
从 tlidb.com 抓取《火炬之光：无限》渴瘾装备（Vorax Limb / 渴瘾异肢）词缀库与可缝合传奇装备清单，产出：
  src/TorchlightBuild.Core/Data/vorax_affixes.json             —— 10 件渴瘾肢体的基础词缀 + 打造词缀（全 T 阶）
  src/TorchlightBuild.Core/Data/vorax_stitch_legendaries.json  —— 3 组可缝合传奇装备 id 清单 + 10 件渴瘾肢体定义

用法：
  python tools/fetch_tlidb_vorax.py            # 优先读缓存，缺页则联网抓取
  python tools/fetch_tlidb_vorax.py --offline  # 仅使用 tools/.cache/equip 里已下载的 html

数据来源：
  - https://tlidb.com/cn/Craft「词缀」页签第 2 张表：来源为 10 个渴瘾肢体 / 渴瘾异肢的基础词缀与打造词缀；
  - 各渴瘾肢体详情页「打造」页签（如 https://tlidb.com/cn/Vorax_Limb_Digits#打造）：前缀 / 后缀的全部 T 阶
    （T0+、T0 ~ T7）及基础词缀卡片，与 Craft 页一致但保留完整数值档位；
  - 各渴瘾肢体详情页「传奇品质」页签（如 https://tlidb.com/cn/Vorax_Limb_Digits#传奇品质）：可缝合的传奇装备列表
    （头部/颈部 73 件、胸甲/手套 82 件、鞋子/腰带/戒指 90 件；指部即用户指定的 90 件清单）；
  - 详情页「渴瘾肢体：xxx」页签给出「可缝合包含：…」与「最多同时穿戴 1 件渴瘾装备」。
  - 可缝合传奇装备的词缀内容复用 src/TorchlightBuild.Core/Data/legendary_equipment.json（按名称匹配 id）。
"""
import argparse
import html as html_mod
import json
import os
import re
import time

from fetch_tlidb_equipment_affixes import (
    BASE_TIER_ORDER,
    CAPTION_RE,
    MODIFIER_ID_RE,
    TIER_CLASS_RE,
    balanced_div,
    family_payload,
    fetch,
    group_families,
    parse_base_card,
    parse_craft_table,
    template_of,
    tier_payload,
)
from fetch_tlidb_legendary_equipment import BLOCK_MARK, NAME_RE, plain_text

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DATA_DIR = os.path.join(ROOT, "src", "TorchlightBuild.Core", "Data")
AFFIX_JSON = os.path.join(DATA_DIR, "vorax_affixes.json")
STITCH_JSON = os.path.join(DATA_DIR, "vorax_stitch_legendaries.json")
LEGENDARY_JSON = os.path.join(DATA_DIR, "legendary_equipment.json")
BASE = "https://tlidb.com/cn/"

# (id, 中文名, slug, 装备大类, 缝合组, 部位说明)
LIMBS = [
    ("vorax-limb-head", "渴瘾肢体：脑部", "Vorax_Limb_Head", "头部", "head-neck", "头部"),
    ("vorax-limb-neck", "渴瘾肢体：颈部", "Vorax_Limb_Neck", "项链", "head-neck", "颈部"),
    ("vorax-limb-chest", "渴瘾肢体：胸部", "Vorax_Limb_Chest", "胸甲", "chest-gloves", "胸部"),
    ("vorax-limb-hands", "渴瘾肢体：手部", "Vorax_Limb_Hands", "手套", "chest-gloves", "手部"),
    ("vorax-limb-legs", "渴瘾肢体：腿部", "Vorax_Limb_Legs", "鞋子", "boots-belt-ring", "腿部"),
    ("vorax-aberrant-limb-legs", "渴瘾异肢：腿部", "Vorax_Aberrant_Limb_Legs", "鞋子", "boots-belt-ring", "腿部"),
    ("vorax-limb-digits", "渴瘾肢体：指部", "Vorax_Limb_Digits", "戒指", "boots-belt-ring", "手指"),
    ("vorax-aberrant-limb-digits", "渴瘾异肢：指部", "Vorax_Aberrant_Limb_Digits", "戒指", "boots-belt-ring", "手指"),
    ("vorax-limb-waist", "渴瘾肢体：腰部", "Vorax_Limb_Waist", "腰带", "boots-belt-ring", "腰部"),
    ("vorax-aberrant-limb-waist", "渴瘾异肢：腰部", "Vorax_Aberrant_Limb_Waist", "腰带", "boots-belt-ring", "腰部"),
]

# 每组选一个代表页解析「传奇品质」页签与缝合说明
GROUP_SOURCES = {
    "head-neck": "Vorax_Limb_Head",
    "chest-gloves": "Vorax_Limb_Chest",
    "boots-belt-ring": "Vorax_Limb_Digits",
}


def kebab(slug):
    return re.sub(r"[^a-z0-9]+", "-", slug.lower()).strip("-")


def pane_text(page, pane_id):
    """取 <div id="pane_id" class="tab-pane..."> 到下一个 tab-pane 之间的 HTML。"""
    m = re.search(r'<div id="' + re.escape(pane_id) + r'" class="tab-pane[^"]*">', page)
    if not m:
        raise ValueError("页面缺少页签：%s" % pane_id)
    nxt = re.search(r'<div id="[^"]+" class="tab-pane', page[m.end():])
    end = m.end() + nxt.start() if nxt else len(page)
    return page[m.end():end]


def parse_vorax_affixes(limb_id, name, slug, page):
    """解析一件渴瘾肢体「打造」页签的前缀 / 后缀 / 基础词缀。"""
    pane = pane_text(page, "打造")
    tables = re.findall(r'<table class="table table-hover table-striped table-sm">(.*?)</table>', pane, re.S)
    by_caption = {}
    for t in tables:
        cap = CAPTION_RE.search(t)
        if cap:
            by_caption[html_mod.unescape(cap.group(1)).strip()] = t
    if "前缀" not in by_caption or "后缀" not in by_caption:
        raise ValueError("%s 打造页缺少前缀 / 后缀表：%s" % (name, sorted(by_caption)))

    def build_pool(caption, kind):
        families = group_families(parse_craft_table(by_caption[caption], caption), caption)
        result = []
        for fam in families:
            payload = family_payload(limb_id, kind, fam, fam["rows"][0]["library"])
            payload["id"] = "vorax.%s.%s.%s" % (kebab(slug), kind, fam["rows"][0]["modifierId"])
            result.append(payload)
        return result

    prefixes = build_pool("前缀", "prefix")
    suffixes = build_pool("后缀", "suffix")
    base_affixes = []
    for a in parse_base_card(pane, "基础词缀", BASE_TIER_ORDER):
        base_affixes.append({
            "id": "vorax.%s.base.%s" % (kebab(slug), a["modifierId"]),
            "library": None,
            "template": a["template"],
            "tiers": [tier_payload(a)],
        })
    return prefixes, suffixes, base_affixes


def parse_stitch_hint_and_icon(page, name):
    """从详情页「渴瘾肢体：xxx」页签读取可缝合说明与图标地址。"""
    m = re.search(r'<img src="([^"]+)"[^>]*>', pane_text(page, name))
    icon_url = m.group(1).strip() if m else ""
    hint_match = re.search(r"可缝合包含：[^<]*", page)
    hint = html_mod.unescape(hint_match.group(0)).strip() if hint_match else ""
    if "最多同时穿戴 1 件渴瘾装备" not in page:
        raise ValueError("%s 详情页缺少「最多同时穿戴 1 件渴瘾装备」说明" % name)
    return icon_url, hint


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--offline", action="store_true", help="仅使用 tools/.cache/equip 里已下载的 html")
    args = parser.parse_args()

    legendary_db = json.load(open(LEGENDARY_JSON, encoding="utf-8"))
    by_name = {item["name"]: item["id"] for item in legendary_db["items"]}

    affix_equipments = []
    limbs = []
    groups = {}
    seen_affix_ids = set()
    seen_modifier_ids = set()
    stats = {"prefix": 0, "suffix": 0, "base": 0, "tiers": 0}

    for limb_id, name, slug, category, stitch_group, slot_hint in LIMBS:
        page = fetch(BASE + slug, slug + ".html", args.offline).decode("utf-8")
        prefixes, suffixes, base_affixes = parse_vorax_affixes(limb_id, name, slug, page)
        for affix in prefixes + suffixes + base_affixes:
            if affix["id"] in seen_affix_ids:
                raise ValueError("渴瘾词缀 id 重复：%s" % affix["id"])
            seen_affix_ids.add(affix["id"])
            for tier in affix["tiers"]:
                mid = tier["modifierId"]
                if mid in seen_modifier_ids:
                    raise ValueError("渴瘾 modifierId 重复：%s（%s）" % (mid, affix["id"]))
                seen_modifier_ids.add(mid)
                stats["tiers"] += 1
        stats["prefix"] += len(prefixes)
        stats["suffix"] += len(suffixes)
        stats["base"] += len(base_affixes)
        affix_equipments.append({
            "id": limb_id,
            "name": name,
            "category": category,
            "slug": slug,
            "sourceUrl": BASE + slug + "#打造",
            "prefixes": prefixes,
            "suffixes": suffixes,
            "baseAffixes": base_affixes,
            "corrosionBaseAffixes": [],
        })

        icon_url, stitch_hint = parse_stitch_hint_and_icon(page, name)
        limbs.append({
            "id": limb_id,
            "name": name,
            "slug": slug,
            "category": category,
            "slotHint": slot_hint,
            "stitchGroup": stitch_group,
            "stitchHint": stitch_hint,
            "iconUrl": icon_url,
            "sourceUrl": BASE + slug,
        })
        print("  %-24s %-6s 前缀 %2d / 后缀 %2d / 基础 %2d | %s" % (
            limb_id, category, len(prefixes), len(suffixes), len(base_affixes), stitch_hint))

    for group, source_slug in GROUP_SOURCES.items():
        page = fetch(BASE + source_slug, source_slug + ".html", args.offline).decode("utf-8")
        legend_pane = pane_text(page, "传奇品质")
        ids = []
        for block in legend_pane.split(BLOCK_MARK)[1:]:
            name_match = NAME_RE.search(block)
            if not name_match:
                raise ValueError("%s#传奇品质 卡片缺少名称" % source_slug)
            card_name = plain_text(name_match.group(3))[0]
            legendary_id = by_name.get(card_name)
            if legendary_id is None:
                raise ValueError("可缝合传奇「%s」不在 legendary_equipment.json 中" % card_name)
            if legendary_id not in ids:
                ids.append(legendary_id)
        _, stitch_hint = parse_stitch_hint_and_icon(page, [l[1] for l in LIMBS if l[2] == source_slug][0])
        groups[group] = {
            "stitchHint": stitch_hint,
            "sourceUrl": BASE + source_slug + "#传奇品质",
            "legendaryIds": ids,
        }
        print("  缝合组 %-16s %3d 件（%s）" % (group, len(ids), stitch_hint))

    payload_affixes = {
        "source": "https://tlidb.com/cn/Craft",
        "fetchedAt": time.strftime("%Y-%m-%d"),
        "note": (
            "渴瘾装备专属词缀库：读取 https://tlidb.com/cn/Craft「词缀」页签中来源为 10 个渴瘾肢体 / 渴瘾异肢的"
            "基础词缀与打造词缀，并按各渴瘾肢体详情页「打造」页签展开前缀 / 后缀全部 T 阶（T0+、T0 ~ T7）。"
            "与正常装备词缀库（equipment_affixes.json）独立存放，词缀 id 以 vorax. 开头。"
        ),
        "equipments": affix_equipments,
    }
    payload_stitch = {
        "source": "https://tlidb.com/cn/Vorax_Limb_Digits#传奇品质",
        "fetchedAt": time.strftime("%Y-%m-%d"),
        "note": (
            "渴瘾装备可缝合传奇装备清单：按 3 个缝合组读取对应渴瘾肢体详情页「传奇品质」页签"
            "（头部/颈部 73 件、胸甲/手套 82 件、鞋子/腰带/戒指 90 件，其中指部清单即 Vorax_Limb_Digits#传奇品质）。"
            "legendaryIds 为 legendary_equipment.json 中的传奇装备 id；渴瘾装备最多同时穿戴 1 件。"
        ),
        "maxEquipped": 1,
        "groups": groups,
        "limbs": limbs,
    }

    os.makedirs(DATA_DIR, exist_ok=True)
    with open(AFFIX_JSON, "w", encoding="utf-8") as f:
        json.dump(payload_affixes, f, ensure_ascii=False, indent=1)
    with open(STITCH_JSON, "w", encoding="utf-8") as f:
        json.dump(payload_stitch, f, ensure_ascii=False, indent=1)
    print("写入 %s（%.1f KB）：词缀 %d 条（前缀 %d / 后缀 %d / 基础 %d），T 阶 %d 行" % (
        AFFIX_JSON, os.path.getsize(AFFIX_JSON) / 1024.0,
        stats["prefix"] + stats["suffix"] + stats["base"],
        stats["prefix"], stats["suffix"], stats["base"], stats["tiers"]))
    print("写入 %s（%.1f KB）：%d 件渴瘾肢体，%d 组可缝合传奇" % (
        STITCH_JSON, os.path.getsize(STITCH_JSON) / 1024.0, len(limbs), len(groups)))


if __name__ == "__main__":
    main()
