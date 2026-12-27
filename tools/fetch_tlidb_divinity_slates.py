#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
从 tlidb.com（火炬编年史）抓取「神格石板」大类资料，产出：
  src/TorchlightBuild.Core/Data/divinity_slates.json
  src/TorchlightBuild.App/Assets/DivinitySlates/*.png

用法：
  python tools/fetch_tlidb_divinity_slates.py            # 优先读缓存，缺页则联网抓取
  python tools/fetch_tlidb_divinity_slates.py --offline  # 仅用 tools/.cache/equip 已缓存 html

数据来源：
  - https://tlidb.com/cn/Divinity_Slate
    · 神格石板 ManualRule / 神格石板说明 / 烙印神格石板说明
    · Item /36：6 种“……之神的神格” × 6 种四格形状（L1/L2/O1/T1/Z1/Z2）
    · 非传奇神格石板 /1236：小型 / 中型 / 传奇中型 / 核心天赋 / 冥王天赋点
    · 传奇神格石板 /163：核心天赋（按职业 / 神分组）
    · 传奇装备 /7：7 件传奇神格石板
  - 6 个非传奇神格石板详情页（狩猎 / 欺诈 / 知识 / 征战 / 机械 / 巨力）：6 个形状各自的道具 id 与图标
  - 7 个传奇神格石板详情页：效果、神格生效上限、图标
  - 现有 Data/talents.json：职业 / 神天赋板到六神的归属，用于给天赋池分类

规则摘要：
  - 非传奇神格石板占用 4 格，形状为 4 格相连的 6 种形状（可旋转，可调整）；
    按关联天赋页分为 6 类（狩猎 / 欺诈 / 知识 / 征战 / 机械 / 巨力）。
  - 非传奇神格石板最高 5 条天赋词缀，理论上可同时拥有 5 条传奇中型天赋；
    部分传奇中型天赋带「神格生效上限」。
  - 传奇神格石板 7 种，各自有固定效果、图标、形状与「该神格石板生效上限」。
  - 163 条核心天赋只能出现在传奇神格石板「神之谱系」上。
  - 冥王神格石板（审判 / 侵染 / 放逐）数据沿用 nether_kings_divinity.json，本文件只记录分类摘要。
"""
import argparse
import io
import json
import os
import re
import time

from lxml import html

from fetch_tlidb_equipment_affixes import fetch

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DATA_JSON = os.path.join(ROOT, "src", "TorchlightBuild.Core", "Data", "divinity_slates.json")
TALENTS_JSON = os.path.join(ROOT, "src", "TorchlightBuild.Core", "Data", "talents.json")
ASSET_DIR = os.path.join(ROOT, "src", "TorchlightBuild.App", "Assets", "DivinitySlates")
BASE = "https://tlidb.com/cn/"
PAGE_SLUG = "Divinity_Slate"

# 6 种非传奇神格石板：顺序与 Divinity_Slate#Item 一致。
NON_LEGENDARY_TYPES = [
    {
        "id": "hunting",
        "name": "狩猎之神的神格",
        "godId": "Goddess_of_Hunting",
        "godName": "狩猎之神",
        "attribute": "敏捷",
        "iconSlug": "Agi",
        "slug": "Goddess_of_Huntings_Divinity",
    },
    {
        "id": "deception",
        "name": "欺诈之神的神格",
        "godId": "Goddess_of_Deception",
        "godName": "欺诈之神",
        "attribute": "敏捷、智慧",
        "iconSlug": "AI",
        "slug": "Goddess_of_Deceptions_Divinity",
    },
    {
        "id": "knowledge",
        "name": "知识之神的神格",
        "godId": "Goddess_of_Knowledge",
        "godName": "知识之神",
        "attribute": "智慧",
        "iconSlug": "Int",
        "slug": "Goddess_of_Knowledges_Divinity",
    },
    {
        "id": "war",
        "name": "征战之神的神格",
        "godId": "God_of_War",
        "godName": "征战之神",
        "attribute": "力量、敏捷",
        "iconSlug": "SA",
        "slug": "God_of_Wars_Divinity",
    },
    {
        "id": "machines",
        "name": "机械之神的神格",
        "godId": "God_of_Machines",
        "godName": "机械之神",
        "attribute": "力量、智慧",
        "iconSlug": "SI",
        "slug": "God_of_Machines_Divinity",
    },
    {
        "id": "might",
        "name": "巨力之神的神格",
        "godId": "God_of_Might",
        "godName": "巨力之神",
        "attribute": "力量",
        "iconSlug": "Str",
        "slug": "God_of_Mights_Divinity",
    },
]

# 四格相连形状（相对坐标 [row, col]）；与 Item#36 的 6 个图标一一对应。
SHAPES = [
    {"id": "L1", "name": "L 型（左）", "cells": [[0, 0], [1, 0], [1, 1], [1, 2]]},
    {"id": "L2", "name": "L 型（右）", "cells": [[0, 2], [1, 0], [1, 1], [1, 2]]},
    {"id": "O1", "name": "O 型（方）", "cells": [[0, 0], [0, 1], [1, 0], [1, 1]]},
    {"id": "T1", "name": "T 型", "cells": [[0, 0], [0, 1], [0, 2], [1, 1]]},
    {"id": "Z1", "name": "Z 型（左）", "cells": [[0, 0], [1, 0], [1, 1], [2, 1]]},
    {"id": "Z2", "name": "Z 型（右）", "cells": [[0, 1], [1, 0], [1, 1], [2, 0]]},
]

# 7 件传奇神格石板：形状来自 tlidb 图标中可见的格子（相对坐标）。
LEGENDARY_SLATES = [
    {
        "id": "sparks_of_moth_fire",
        "slug": "Sparks_of_Moth_Fire",
        "name": "星星蛾火",
        "shapeCells": [[0, 0]],
        "shapeName": "1 格",
    },
    {
        "id": "fallen_starlight",
        "slug": "Fallen_Starlight",
        "name": "群星辉陨",
        "shapeCells": [[0, 0], [1, 0]],
        "shapeName": "2 格直线",
    },
    {
        "id": "a_corner_of_divinity",
        "slug": "A_Corner_of_Divinity",
        "name": "神性一角",
        "shapeCells": [[0, 0], [1, 0], [1, 1]],
        "shapeName": "3 格折角",
    },
    {
        "id": "space_rift",
        "slug": "Space_Rift",
        "name": "寰空神隙",
        "shapeCells": [[0, 0], [1, 0], [2, 0], [3, 0], [4, 0], [5, 0]],
        "shapeName": "6 格直线",
    },
    {
        "id": "pedigree_of_gods",
        "slug": "Pedigree_of_Gods",
        "name": "神之谱系",
        "shapeCells": [[0, 0], [0, 1], [1, 0], [1, 1], [1, 2], [2, 1], [2, 2]],
        "shapeName": "7 格",
    },
    {
        "id": "residence_of_stars",
        "slug": "Residence_of_Stars",
        "name": "众星归所",
        "shapeCells": [[0, 2], [1, 0], [1, 1], [1, 2], [2, 1], [2, 2], [2, 3], [3, 1]],
        "shapeName": "8 格",
    },
    {
        "id": "when_sparks_set_the_prairie_ablaze",
        "slug": "When_Sparks_Set_the_Prairie_Ablaze",
        "name": "蛾火燎原之刻",
        "shapeCells": [[0, 0]],
        "shapeName": "1 格",
    },
]

# 传奇神格石板图标中可读出的 1~8 格形状已在 LEGENDARY_SLATES 中按图标像素网格记录；
# 非传奇形状的 6 个图标见 SHAPES；每个类型 × 形状对应一个 36 项道具。
REGULAR_KIND_KEYS = {
    "小型天赋": "small",
    "中型天赋": "medium",
    "传奇中型天赋": "legendary",
}
NETHER_KIND_LABELS = {
    "小型冥王天赋点",
    "中型冥王天赋点",
    "传奇中型冥王天赋点",
    "至臻冥王天赋点",
}
CAP_RE = re.compile(r"（神格生效上限：(\d+)）")
SLATE_CAP_RE = re.compile(r"（该神格石板生效上限：(\d+)）")


def node_text(node):
    """按阅读顺序提取文本；<br/> 转换行，保留多行效果。"""
    parts = []

    def walk(el):
        if el.tag == "br":
            parts.append("\n")
        if el.text:
            parts.append(el.text)
        for child in el:
            walk(child)
            if child.tail:
                parts.append(child.tail)

    walk(node)
    raw = "".join(parts).replace("\u00a0", " ").replace("\u2013", "-").replace("\u2014", "-")
    lines = [re.sub(r"[ \t]+", " ", line).strip() for line in raw.split("\n")]
    return "\n".join(line for line in lines if line)


def clean_text(text):
    return re.sub(r"\s+", " ", text or "").strip()


def normalize_effect(text):
    """保留效果文本内部换行，只清理每行多余空白。"""
    lines = [clean_text(line) for line in (text or "").split("\n")]
    return "\n".join(line for line in lines if line)


def find_page_links(doc):
    return {a.get("href") for a in doc.xpath('//a[@href]') if a.get("href")}


def parse_manual_rules(doc):
    pane = doc.get_element_by_id("神格石板ManualRule")
    richtexts = pane.xpath(".//richtext")
    lines = []
    for rt in richtexts:
        text = node_text(rt)
        for line in text.split("\n"):
            line = clean_text(line).rstrip(">").strip()
            if not line:
                continue
            if line not in lines:
                lines.append(line)
    # 页面同时保留旧文案与修正后的完整版本；优先保留修正后的三条。
    complete = [
        line for line in lines
        if ("非传奇神格石板全域掉落" in line
            or "传奇神格石板（除蛾火燎原之刻）" in line
            or "冥王神格石板是一种特殊" in line)
    ]
    if len(complete) >= 3:
        return complete[:3]
    drop_rules = [line for line in lines if "掉落" in line]
    return drop_rules or lines


def parse_imprint_rules(doc):
    pane = doc.get_element_by_id("烙印神格石板")
    lines = []
    for rt in pane.xpath(".//richtext"):
        text = node_text(rt)
        for line in text.split("\n"):
            line = clean_text(line).rstrip(">").strip()
            if line and line not in lines:
                lines.append(line)
    return lines


def parse_overview(doc):
    pane = doc.get_element_by_id("神格石板")
    nodes = pane.xpath(".//div[contains(@class,'card-body')]")
    if not nodes:
        return ""
    return clean_text(node_text(nodes[0]))


def parse_item_bases(doc):
    """Divinity_Slate#Item：6 类 × 6 形状的 36 个底材。"""
    pane = doc.get_element_by_id("Item")
    cards = pane.xpath('.//div[contains(@class,"d-flex border-top")]')
    entries = []
    for card in cards:
        link = card.xpath(".//a[@href]")[0]
        img = card.xpath(".//img")[0]
        icon_url = img.get("src")
        icon_file = icon_url.split("/")[-1]
        m = re.search(r"UI_TalantNG_([A-Za-z0-9]+)_0_Icon_([A-Za-z]+)_112\.webp", icon_file)
        if not m:
            raise ValueError("未知的神格石板图标：%s" % icon_file)
        shape_code, icon_slug = m.group(1), m.group(2)
        entries.append({
            "name": clean_text(link.text_content()),
            "slug": link.get("href"),
            "shapeCode": shape_code,
            "iconSlug": icon_slug,
            "iconUrl": icon_url,
            "iconFile": icon_file,
            "shapeIcon": "slate_%s_%s.png" % ("shape", shape_code) if False else None,
        })
    if len(entries) != 36:
        raise ValueError("Item 应为 36 项，实际 %d" % len(entries))
    return entries


def parse_type_items(doc, slug):
    """详情页：6 个形状对应的道具 id。"""
    panes = doc.xpath('//div[contains(@class,"tab-pane")]')
    type_pane = None
    for p in panes:
        if len(p.xpath('.//div[contains(@class,"card ui_item popupItem")]')) >= 6:
            type_pane = p
            break
    if type_pane is None:
        raise ValueError("%s 找不到 6 个石板道具" % slug)
    result = []
    for card in type_pane.xpath('.//div[contains(@class,"card ui_item popupItem")]'):
        img = card.xpath('.//img')
        if not img:
            continue
        icon_file = img[0].get("src").split("/")[-1]
        code_match = re.search(r"UI_TalantNG_([A-Za-z0-9]+)_0_Icon_", icon_file)
        if not code_match:
            continue
        shape_code = code_match.group(1)
        item_id = ""
        info = card.xpath('following::div[contains(@class,"ui_item")][1]')
        if info:
            m = re.search(r"Info\s*id:\s*(\d+)", clean_text(info[0].text_content()))
            if m:
                item_id = m.group(1)
        result.append({
            "shapeCode": shape_code,
            "itemId": item_id,
            "iconFile": icon_file,
        })
    if len(result) != 6:
        raise ValueError("%s 应有 6 个石板道具，实际 %d" % (slug, len(result)))
    return result

def parse_talents(doc, board_by_name):
    """非传奇神格石板：六类 930 条小/中/传奇中型天赋；新神 27 条改归核心专属，单独返回。"""
    pane = doc.get_element_by_id("非传奇神格石板")
    cards = pane.xpath('.//div[contains(@class,"d-flex border-top")]')
    talents = []
    new_god_core_talents = []
    core_from_regular_pane = []
    skipped_nether = 0
    for card in cards:
        first_span = card.xpath('.//div[contains(@class,"justify-content-between")]/span[1]')
        if not first_span:
            raise ValueError("非传奇天赋卡片缺少分类/名称")
        label = clean_text(first_span[0].text_content())
        source_id = (first_span[0].get("data-id") or "").strip()
        group_link = card.xpath('.//div[contains(@class,"justify-content-between")]/span[2]//a')
        group_name = clean_text(group_link[0].text_content()) if group_link else ""
        group_slug = group_link[0].get("href") if group_link else ""
        effect_nodes = card.xpath('.//div[@data-source]')
        if not effect_nodes:
            raise ValueError("天赋 %s 缺少效果" % source_id)
        effect_text = node_text(effect_nodes[0])
        cap_match = CAP_RE.search(clean_text(card.text_content()))
        cap = int(cap_match.group(1)) if cap_match else None
        effect_text = normalize_effect(CAP_RE.sub("", effect_text))
        if group_name == "冥王":
            skipped_nether += 1
            continue
        if group_name == "新神":
            # 用户确认：新神相关天赋不属于中型/非传奇天赋池，只能在「神之谱系」的一级/二级核心槽使用。
            # 非传奇面板里另有 9 条新神核心（与传奇面板重复），非普通词条，按核心天赋跳过。
            if label not in REGULAR_KIND_KEYS:
                core_from_regular_pane.append(source_id)
                continue
            new_god_core_talents.append({
                "id": "divinity.core.%s" % source_id,
                "sourceId": source_id,
                "name": "新神核心天赋",
                "text": effect_text,
                "cap": cap,
                "coreLevel": None,
                "boardId": "New_God",
                "boardName": "新神",
                "groupName": "新神",
                "groupSlug": "New_God",
                "godId": "New_God",
                "godName": "新神",
                "categoryId": "new-god",
                "categoryName": "新神",
                "isExtra": True,
                "sourceUrl": BASE + group_slug if group_slug else BASE + "New_God",
                "iconUrl": card.xpath(".//img")[0].get("src") if card.xpath(".//img") else "",
            })
            continue

        if label in REGULAR_KIND_KEYS:
            kind = REGULAR_KIND_KEYS[label]
            board = board_by_name.get(group_name)
            if board is not None:
                god_id = board.get("godId") or board.get("id")
                god_name = board.get("godName") or board.get("name")
                category_id = GOD_ID_TO_CATEGORY.get(god_id)
                category_name = GOD_ID_TO_CATEGORY_NAME.get(god_id, god_name)
            elif group_name == "新神":
                god_id = "New_God"
                god_name = "新神"
                category_id = "new-god"
                category_name = "新神"
            else:
                god_id = group_slug
                god_name = group_name
                category_id = "unknown"
                category_name = group_name or "未分类"
            talents.append({
                "id": "divinity.slate.%s" % source_id,
                "sourceId": source_id,
                "name": label,
                "kind": kind,
                "kindKey": kind,
                "text": effect_text,
                "cap": cap,
                "boardId": board.get("id") if board is not None else group_slug,
                "boardName": board.get("name") if board is not None else group_name,
                "godId": god_id,
                "godName": god_name,
                "categoryId": category_id,
                "categoryName": category_name,
                "isExtra": category_id == "new-god",
                "sourceUrl": BASE + group_slug if group_slug else "",
                "iconUrl": card.xpath(".//img")[0].get("src") if card.xpath(".//img") else "",
            })
        else:
            # 非传奇面板里也混有 163 条核心天赋；核心天赋从传奇面板单独解析。
            core_from_regular_pane.append(source_id)
    regular_count = len(talents)
    if regular_count != 930:
        raise ValueError("非传奇常规天赋（不含新神）应为 930 条，实际 %d" % regular_count)
    if len(new_god_core_talents) != 27:
        raise ValueError("新神核心天赋应为 27 条，实际 %d" % len(new_god_core_talents))
    if skipped_nether != 116:
        raise ValueError("非传奇面板中的冥王天赋点应为 116 条，实际 %d" % skipped_nether)
    return talents, new_god_core_talents


def parse_core_talents(doc, board_by_name, core_required_points, prism_core_names):
    pane = doc.get_element_by_id("传奇神格石板")
    cards = pane.xpath('.//div[contains(@class,"d-flex border-top")]')
    talents = []
    for card in cards:
        name_span = card.xpath('.//span[@data-id]')
        if not name_span:
            raise ValueError("核心天赋卡片缺少 data-id")
        source_id = (name_span[0].get("data-id") or "").strip()
        name = clean_text(name_span[0].text_content())
        group_link = card.xpath('.//div[contains(@class,"justify-content-between")]/span[2]//a')
        group_name = clean_text(group_link[0].text_content()) if group_link else ""
        group_slug = group_link[0].get("href") if group_link else ""
        effect_nodes = card.xpath('.//div[@data-source]')
        if not effect_nodes:
            raise ValueError("核心天赋 %s 缺少效果" % name)
        effect_text = node_text(effect_nodes[0])
        cap_match = CAP_RE.search(clean_text(card.text_content()))
        cap = int(cap_match.group(1)) if cap_match else None
        effect_text = normalize_effect(CAP_RE.sub("", effect_text))
        board = board_by_name.get(group_name)
        required = core_required_points.get(name)
        if required is not None:
            core_level = 1 if required <= 12 else 2
        elif name in prism_core_names:
            core_level = 2
        else:
            core_level = None
        god_id = board.get("godId") if board is not None else group_slug
        god_name = board.get("godName") if board is not None else group_name
        talents.append({
            "id": "divinity.core.%s" % source_id,
            "sourceId": source_id,
            "name": name,
            "text": effect_text,
            "cap": cap,
            "coreLevel": core_level,
            "boardId": board.get("id") if board is not None else group_slug,
            "boardName": board.get("name") if board is not None else group_name,
            "groupName": group_name,
            "groupSlug": group_slug,
            "godId": god_id,
            "godName": god_name,
            "categoryId": (GOD_ID_TO_CATEGORY.get(god_id, "other") if board is not None
                           else ("new-god" if group_name == "新神" else "other")),
            "categoryName": (GOD_ID_TO_CATEGORY_NAME.get(god_id, god_name) if board is not None
                             else (group_name or "未归属")),
            "sourceUrl": BASE + group_slug if group_slug else "",
            "iconUrl": card.xpath(".//img")[0].get("src") if card.xpath(".//img") else "",
        })
    if len(talents) != 163:
        raise ValueError("核心天赋应为 163 条，实际 %d" % len(talents))
    return talents


def parse_legendary_slates(doc, pages):
    pane = doc.get_element_by_id("传奇装备")
    cards = pane.xpath('.//div[contains(@class,"d-flex border-top")]')
    by_slug = {x["slug"]: x for x in LEGENDARY_SLATES}
    result = []
    for card in cards:
        link = card.xpath(".//a[@href]")[0]
        slug = link.get("href")
        if slug not in by_slug:
            raise ValueError("未知传奇神格石板：%s" % slug)
        meta = dict(by_slug[slug])
        icon_url = card.xpath(".//img")[0].get("src")
        meta["iconUrl"] = icon_url
        meta["icon"] = "legendary_%s.png" % meta["id"]
        # 从 #传奇装备 卡片取效果行（详情页有完整的上限/说明/基础信息）。
        effect_divs = card.xpath('.//div[contains(@class,"tierParent")]/div')
        effects = [clean_text(node_text(d)) for d in effect_divs if clean_text(node_text(d))]
        page = pages[slug]
        page_card = page.xpath('//div[contains(@class,"ui_item")]')
        if not page_card:
            raise ValueError("%s 找不到道具卡片" % slug)
        card_text = clean_text(page_card[0].text_content())
        cap_match = SLATE_CAP_RE.search(card_text)
        cap = int(cap_match.group(1)) if cap_match else None
        # 详情页中的效果行才是权威文本（含 <小型天赋> 这类占位）。
        detail_effect_divs = page_card[0].xpath('.//div[contains(@class,"tierParent")]/div')
        detail_effects = [clean_text(node_text(d)) for d in detail_effect_divs if clean_text(node_text(d))]
        if detail_effects:
            effects = detail_effects
        # 抽取 flavor：卡片里在（该神格石板生效上限：N）之后、不包含标签的句子。
        flavor = ""
        after_cap = SLATE_CAP_RE.split(card_text)
        if len(after_cap) > 2:
            tail = after_cap[-1].strip()
            # 去掉图鉴固定字段
            tail = tail.split("Info ")[0].strip()
            tail = re.sub(r"^SS14赛季\s*", "", tail)
            flavor = tail
        meta["effects"] = effects
        meta["cap"] = cap
        meta["flavor"] = flavor
        meta["sourceUrl"] = BASE + slug
        # 详情页基础信息（id / 掉落等级 / 稀有度 / 掉落地）
        info_text = clean_text(page.text_content())
        m = re.search(r"基础:\s*id:\s*(\d+)\s*drop level:\s*(\d+)\s*rarity level:\s*([^\s]+)", info_text)
        if m:
            meta["itemId"] = m.group(1)
            meta["dropLevel"] = int(m.group(2))
            meta["rarity"] = m.group(3)
        m = re.search(r"Drop Source\s*(.*?)\s*万神的回声", info_text)
        if m:
            meta["dropSource"] = m.group(1).strip()
        result.append(meta)
    if len(result) != 7:
        raise ValueError("传奇神格石板应为 7 种，实际 %d" % len(result))
    return result


def find_nether_summary():
    path = os.path.join(ROOT, "src", "TorchlightBuild.Core", "Data", "nether_kings_divinity.json")
    if not os.path.exists(path):
        return {"typeCount": 0, "affixCount": 0, "types": []}
    data = json.load(open(path, encoding="utf-8"))
    types = []
    for t in data.get("types", []):
        types.append({
            "id": t.get("id"),
            "name": t.get("name"),
            "shortName": t.get("shortName"),
            "icon": t.get("icon"),
            "description": t.get("description"),
            "sourceUrl": t.get("sourceUrl"),
        })
    return {
        "typeCount": len(types),
        "affixCount": len(data.get("affixes", [])),
        "maxEquipped": data.get("maxEquipped", 1),
        "slotCount": data.get("slotCount", 3),
        "note": "冥王神格石板（审判 / 侵染 / 放逐）沿用 nether_kings_divinity.json 的 3 种完整神格与 116 条冥王天赋点。",
        "types": types,
    }


GOD_ID_TO_CATEGORY = {}
GOD_ID_TO_CATEGORY_NAME = {}
for t in NON_LEGENDARY_TYPES:
    GOD_ID_TO_CATEGORY[t["godId"]] = t["id"]
    GOD_ID_TO_CATEGORY_NAME[t["godId"]] = t["godName"]


def save_icon(icon_url, file_name, cache_prefix):
    if not icon_url:
        raise ValueError("图标地址为空：%s" % file_name)
    from PIL import Image

    raw = fetch(icon_url, cache_prefix + "/" + file_name.replace(".png", ".webp"))
    image = Image.open(io.BytesIO(raw)).convert("RGBA")
    quantized = image.quantize(colors=256, method=Image.FASTOCTREE, dither=Image.NONE)
    os.makedirs(ASSET_DIR, exist_ok=True)
    out_path = os.path.join(ASSET_DIR, file_name)
    quantized.save(out_path, "PNG", optimize=True)
    return out_path


def load_talent_boards():
    with open(TALENTS_JSON, encoding="utf-8") as f:
        data = json.load(f)
    return {b["name"]: b for b in data.get("boards", [])}


def load_core_required_points():
    """现有 30 块天赋板核心天赋的 requiredPoints（12 → 一级核心天赋，24 → 二级核心天赋）。"""
    with open(TALENTS_JSON, encoding="utf-8") as f:
        data = json.load(f)
    result = {}
    for board in data.get("boards", []):
        for core in board.get("tree", {}).get("coreTalents", []):
            result[core.get("name")] = core.get("requiredPoints")
    return result


def load_prism_core_names():
    """22 个异度棱镜特殊核心：替换进阶天赋板核心天赋，按二级核心天赋记录。"""
    path = os.path.join(ROOT, "src", "TorchlightBuild.Core", "Data", "ethereal_prism.json")
    if not os.path.exists(path):
        return set()
    with open(path, encoding="utf-8") as f:
        data = json.load(f)
    return {p.get("shortName") for p in data.get("prisms", []) if p.get("kind") == "special"}


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--offline", action="store_true", help="仅使用 tools/.cache/equip 已下载的 html")
    args = parser.parse_args()

    page = fetch(BASE + PAGE_SLUG, PAGE_SLUG + ".html", args.offline).decode("utf-8")
    doc = html.fromstring(page)

    boards = load_talent_boards()
    core_required_points = load_core_required_points()
    prism_core_names = load_prism_core_names()
    item_bases = parse_item_bases(doc)
    manual_rules = parse_manual_rules(doc)
    overview = parse_overview(doc)
    imprint_rules = parse_imprint_rules(doc)
    talents, new_god_core_talents = parse_talents(doc, boards)
    core_talents = parse_core_talents(doc, boards, core_required_points, prism_core_names)
    core_talents.extend(new_god_core_talents)

    pages = {}
    for meta in LEGENDARY_SLATES:
        slug = meta["slug"]
        html_text = fetch(BASE + slug, slug + ".html", args.offline).decode("utf-8")
        pages[slug] = html.fromstring(html_text)
    legendary_slates = parse_legendary_slates(doc, pages)

    # 下载 36 个底材图标与 7 个传奇石板图标。
    for entry in item_bases:
        type_meta = next((t for t in NON_LEGENDARY_TYPES if t["slug"] == entry["slug"]), None)
        if type_meta is None:
            raise ValueError("Item 中的类型未在映射表中：%s" % entry["slug"])
        file_name = "slate_%s_%s.png" % (type_meta["id"], entry["shapeCode"])
        save_icon(entry["iconUrl"], file_name, "slate")
        entry["icon"] = file_name
        entry["typeId"] = type_meta["id"]
    for slate in legendary_slates:
        save_icon(slate["iconUrl"], slate["icon"], "slate")

    # 6 种类型 × 6 形状：从详情页补 itemId。
    non_legendary_types = []
    for t in NON_LEGENDARY_TYPES:
        detail_html = fetch(BASE + t["slug"], t["slug"] + ".html", args.offline).decode("utf-8")
        detail_doc = html.fromstring(detail_html)
        type_items = {x["shapeCode"]: x for x in parse_type_items(detail_doc, t["slug"])}
        shapes = []
        for code in ["L1", "L2", "O1", "T1", "Z1", "Z2"]:
            item = type_items.get(code, {})
            shapes.append({
                "shapeId": code,
                "itemId": item.get("itemId", ""),
                "icon": "slate_%s_%s.png" % (t["id"], code),
                "iconSource": item.get("iconFile", ""),
            })
        pool = [x for x in talents if x["categoryId"] == t["id"]]
        non_legendary_types.append({
            "id": t["id"],
            "name": t["name"],
            "godId": t["godId"],
            "godName": t["godName"],
            "attribute": t["attribute"],
            "iconSlug": t["iconSlug"],
            "slug": t["slug"],
            "sourceUrl": BASE + t["slug"],
            "shapes": shapes,
            "talentCounts": {
                "small": sum(1 for x in pool if x["kind"] == "small"),
                "medium": sum(1 for x in pool if x["kind"] == "medium"),
                "legendary": sum(1 for x in pool if x["kind"] == "legendary"),
            },
            "icon": "slate_%s_O1.png" % t["id"],
        })

    extra_talents = new_god_core_talents
    legendary_count = len(legendary_slates)
    core_count = len(core_talents)
    nether = find_nether_summary()

    payload = {
        "source": BASE + PAGE_SLUG,
        "fetchedAt": time.strftime("%Y-%m-%d"),
        "note": (
            "神格石板分类与摆放数据：读取 tlidb「神格石板」页的 ManualRule / 烙印规则 / Item(36) / "
            "非传奇神格石板(1236) / 传奇神格石板(163) / 传奇装备(7)，以及 6 个类型详情页与 7 个传奇石板详情页。"
            "非传奇按六神分成 6 类（狩猎 / 欺诈 / 知识 / 征战 / 机械 / 巨力）；" 
            "新神 27 条（tlidb 标为中型）按用户确认改归核心专属，与 9 条新神核心共 36 条新神核心；核心天赋 190 条只能出现在传奇神格石板「神之谱系」上。"
        ),
        "rules": {
            "overview": overview,
            "dropRules": manual_rules,
            "imprintRules": imprint_rules,
            "boardConcept": "神格石板放入【新神的造像】棋盘的黑色格子中生效；石板占用格子数由形状决定，必须完整落在棋盘内且不与其它石板重叠。",
            "nonLegendary": {
                "cellCount": 4,
                "shapeCount": 6,
                "categoryCount": 6,
                "maxTalentAffixes": 5,
                "maxLegendaryMediumTalents": 5,
                "shapeAdjustNote": "非传奇神格石板为 4 格相连的随机形状，可使用养成道具调整；编年史 Item#36 给出 L1/L2/O1/T1/Z1/Z2 六种形状。",
                "categoryNote": "按关联天赋页分为 6 类（狩猎之神 / 欺诈之神 / 知识之神 / 征战之神 / 机械之神 / 巨力之神）；每类石板可从对应天赋页（含该神基础板与关联职业板）的小型 / 中型 / 传奇中型天赋中取得词缀。",
                "capNote": "部分传奇中型天赋带有「神格生效上限」，超过上限后同名效果不再叠加/生效；上限随天赋逐条记录。",
            },
            "legendary": {
                "count": legendary_count,
                "coreTalentCount": core_count,
                "coreTalentRule": "核心天赋仅能出现在传奇神格石板「神之谱系」上；其余传奇神格石板不可出现核心天赋。",
                "capNote": "每件传奇神格石板在自己的详情页标注「该神格石板生效上限」；未标注的按该页数据记为空。",
            },
            "netherKing": {
                "concept": "冥王神格石板是特殊神格石板，仅在守夜玩法掉落；每名角色最多安装 1 枚，完整神格 3 个孔位。",
                "detail": nether,
            },
        },
        "board": {
            "width": 6,
            "height": 6,
            "rows": [
                {"row": 0, "cells": [2, 3]},
                {"row": 1, "cells": [1, 2, 3, 4]},
                {"row": 2, "cells": [0, 1, 2, 3, 4, 5]},
                {"row": 3, "cells": [0, 1, 2, 3, 4, 5]},
                {"row": 4, "cells": [1, 2, 3, 4]},
                {"row": 5, "cells": [2, 3]},
            ],
            "cellCount": 24,
        },
        "shapes": SHAPES,
        "nonLegendaryTypes": non_legendary_types,
        "nonLegendaryTalents": talents,
        "extraTalents": extra_talents,
        "coreTalents": core_talents,
        "legendarySlates": legendary_slates,
        "netherKing": nether,
        "counts": {
            "nonLegendaryTypeCount": len(non_legendary_types),
            "nonLegendaryShapeCount": len(SHAPES),
            "nonLegendaryBaseItemCount": len(item_bases),
            "nonLegendaryTalentCount": len(talents),
            "extraTalentCount": len(extra_talents),
            "coreTalentCount": len(core_talents),
            "legendarySlateCount": legendary_count,
            "netherKingTypeCount": nether.get("typeCount", 0),
            "netherKingAffixCount": nether.get("affixCount", 0),
        },
    }

    os.makedirs(os.path.dirname(DATA_JSON), exist_ok=True)
    with open(DATA_JSON, "w", encoding="utf-8", newline="\n") as f:
        json.dump(payload, f, ensure_ascii=False, indent=1)
        f.write("\n")

    print("写入 %s（%.1f KB）" % (DATA_JSON, os.path.getsize(DATA_JSON) / 1024.0))
    print("  非传奇类型 %d × 形状 %d → 底材 %d 个" % (len(non_legendary_types), len(SHAPES), len(item_bases)))
    print("  非传奇天赋 %d（小型 %d / 中型 %d / 传奇中型 %d），额外新神核心 %d" % (
        len(talents),
        sum(1 for x in talents if x["kind"] == "small"),
        sum(1 for x in talents if x["kind"] == "medium"),
        sum(1 for x in talents if x["kind"] == "legendary"),
        len(extra_talents)))
    print("  核心天赋 %d，传奇神格石板 %d，冥王神格 %s 种 / %s 条天赋" % (
        len(core_talents), legendary_count, nether.get("typeCount"), nether.get("affixCount")))


if __name__ == "__main__":
    main()
