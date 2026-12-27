#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
从 tlidb.com 抓取《火炬之光：无限》传奇装备库，产出：
  src/TorchlightBuild.Core/Data/legendary_equipment.json

用法：
  python tools/fetch_tlidb_legendary_equipment.py            # 优先读缓存，缺页则联网抓取
  python tools/fetch_tlidb_legendary_equipment.py --offline  # 仅使用 tools/.cache/equip 里已下载的 html

数据来源：
  - 38 个装备类型详情页的「传奇装备」与「传奇装备已侵蚀」页签（如
    https://tlidb.com/cn/Claw#传奇装备 / #传奇装备已侵蚀）。
  - 每个传奇装备的固定词缀按页面顺序记录；T1 = 普通档，T0 = 侵蚀档。
  - 含 <...> 的随机占位条目（如 <随机一条暴击或返还词缀>）单独保存为 placeholder，
    不生成可选词缀。

规则摘要：
  - 同一装备的 T1 / T0 条目数量与顺序一致；真实词缀按 T1 modifierId 生成稳定 id。
  - 传奇装备 id = 页面 slug 的 kebab-case（如 Eternal_Moon → eternal-moon），
    与 vorax_stitch_legendaries.json 中 legendaryIds 对齐。
"""
import argparse
import html as html_mod
import json
import os
import re
import time

from fetch_tlidb_equipment_affixes import (
    MODIFIER_ID_RE,
    TIER_CLASS_RE,
    balanced_div,
    fetch,
    parse_ranges,
    plain_text,
    template_of,
)
from fetch_tlidb_equipments import CATEGORIES

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DATA_JSON = os.path.join(ROOT, "src", "TorchlightBuild.Core", "Data", "legendary_equipment.json")
BASE = "https://tlidb.com/cn/"

BLOCK_MARK = '<div class="col">'
NAME_RE = re.compile(
    r'(<div class="flex-grow-1 mx-2 my-1">\s*)'
    r'(<a\b[^>]*>)'
    r'([^<]+)'
    r'(</a>)',
    re.S,
)
HREF_RE = re.compile(r'href="([^"]+)"')
LEVEL_RE = re.compile(r"需求等级\s*(\d+)")
ICON_RE = re.compile(r'<img src="([^"]+)"')
ENTRY_RE = re.compile(r"<div>(.*?)</div>", re.S)
LINK_RE = re.compile(r'<a\b[^>]*href="([^"]+)"[^>]*>([^<]+)</a>', re.S)


def kebab(slug):
    """把 tlidb 页面 slug 转成稳定 id：Eternal_Moon → eternal-moon。"""
    return re.sub(r"[^a-z0-9]+", "-", slug.lower()).strip("-")


def pane_html(page_html, pane_id):
    """取指定 tab-pane 的 HTML（从该页签到下一个 tab-pane 之前）；缺少该页签时返回空串。"""
    m = re.search(r'<div id="' + re.escape(pane_id) + r'" class="tab-pane[^"]*">', page_html)
    if not m:
        return ""
    nxt = re.search(r'<div id="[^"]+" class="tab-pane', page_html[m.end():])
    end = m.end() + nxt.start() if nxt else len(page_html)
    return page_html[m.end():end]


def parse_card(block, expected_tier):
    """解析一个传奇装备卡片；返回 (id, name, requiredLevel, entries, iconUrl)。"""
    link_match = LINK_RE.search(block)
    if not link_match:
        raise ValueError("传奇装备卡片缺少名称链接：%s" % block[:160])
    slug = link_match.group(1)
    name = re.sub(r"\s+", " ", html_mod.unescape(link_match.group(2))).strip()
    if not name:
        raise ValueError("传奇装备卡片名称为空：%s" % block[:160])
    level_match = LEVEL_RE.search(block)
    if not level_match:
        raise ValueError("传奇装备「%s」缺少需求等级" % name)
    icon_match = ICON_RE.search(block)
    icon_url = icon_match.group(1) if icon_match else ""

    tp_start = block.find('<div class="tierParent">')
    if tp_start < 0:
        raise ValueError("传奇装备「%s」缺少 tierParent" % name)
    tier_parent = balanced_div(block, tp_start)
    entry_blocks = ENTRY_RE.findall(tier_parent)
    if not entry_blocks:
        raise ValueError("传奇装备「%s」没有任何词缀条目" % name)

    entries = []
    for entry_html in entry_blocks:
        mid_match = MODIFIER_ID_RE.search(entry_html)
        if not mid_match:
            text_lines = plain_text(entry_html)
            if not text_lines:
                raise ValueError("传奇装备「%s」的占位条目为空" % name)
            entries.append({"placeholder": "\n".join(text_lines)})
            continue

        modifier_id = mid_match.group(1)
        tier_match = TIER_CLASS_RE.search(entry_html)
        if not tier_match:
            raise ValueError("传奇装备「%s」词缀 %s 缺少 tier 档位" % (name, modifier_id))
        tier = tier_match.group(1)
        if tier != expected_tier:
            raise ValueError(
                "传奇装备「%s」词缀 %s 的档位为 tier%s，期望 tier%s"
                % (name, modifier_id, tier, expected_tier)
            )
        # 去掉 data-modifier-id 外层与 tier 标签，保留内部文本 / 超链接 / 数值 span。
        prefix_end = entry_html.find("</span>", tier_match.start())
        if prefix_end < 0:
            raise ValueError("传奇装备「%s」词缀 %s 的 tier 标签未闭合" % (name, modifier_id))
        inner = entry_html[prefix_end + len("</span>"):]
        inner = re.sub(r"</span>\s*$", "", inner)
        lines = plain_text(inner)
        if not lines:
            raise ValueError("传奇装备「%s」词缀 %s 缺少文本" % (name, modifier_id))
        entries.append({
            "t": {
                "tier": tier,
                "modifierId": modifier_id,
                "text": "\n".join(lines),
                "template": template_of(inner),
                "ranges": parse_ranges(inner, modifier_id),
            }
        })

    return kebab(slug), {
        "id": kebab(slug),
        "name": name,
        "slug": slug,
        "requiredLevel": int(level_match.group(1)),
        "iconUrl": icon_url,
        "entries": entries,
    }


def parse_pane(page_html, pane_id, expected_tier):
    pane = pane_html(page_html, pane_id)
    cards = pane.split(BLOCK_MARK)[1:]
    result = []
    for block in cards:
        if NAME_RE.search(block):
            item_id, item = parse_card(block, expected_tier)
            item["id"] = item_id
            result.append(item)
    return result


def merge_item(t1_item, t0_item, item_id):
    """合并同一装备的 T1 / T0 两个页面卡片，输出一个 item 对象。"""
    if t1_item["name"] != t0_item["name"]:
        raise ValueError("T1 / T0 装备名称不一致：%s != %s" % (t1_item["name"], t0_item["name"]))
    if t1_item["requiredLevel"] != t0_item["requiredLevel"]:
        raise ValueError("传奇装备「%s」T1 / T0 需求等级不一致" % t1_item["name"])
    if len(t1_item["entries"]) != len(t0_item["entries"]):
        raise ValueError(
            "传奇装备「%s」T1 / T0 词缀数量不一致：%d != %d"
            % (t1_item["name"], len(t1_item["entries"]), len(t0_item["entries"]))
        )

    entries = []
    for t1_entry, t0_entry in zip(t1_item["entries"], t0_item["entries"]):
        if "placeholder" in t1_entry and "placeholder" in t0_entry:
            entries.append({"placeholder": t1_entry["placeholder"]})
        elif "placeholder" in t1_entry or "placeholder" in t0_entry:
            raise ValueError("传奇装备「%s」T1 / T0 词缀类型不一致（真实 / 占位）" % t1_item["name"])
        else:
            t1 = t1_entry["t"]
            t0 = t0_entry["t"]
            entries.append({"t1": t1, "t0": t0})

    return {
        "id": item_id,
        "name": t1_item["name"],
        "slug": t1_item["slug"],
        "requiredLevel": t1_item["requiredLevel"],
        "iconUrl": t1_item["iconUrl"],
        "entries": entries,
    }


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--offline", action="store_true", help="仅使用 tools/.cache/equip 已下载的 html")
    args = parser.parse_args()

    items = []
    seen_ids = set()
    id_counts = {}
    for category_name, type_list in CATEGORIES:
        for type_id, type_name, english_name in type_list:
            slug = english_name.replace(" ", "_")
            page = fetch(BASE + slug, slug + ".html", args.offline).decode("utf-8")
            t1_pane = pane_html(page, "传奇装备")
            t0_pane = pane_html(page, "传奇装备已侵蚀")
            if not t1_pane and not t0_pane:
                print("  %-18s %-8s 无传奇装备页签，跳过" % (type_id, type_name))
                continue
            if not t1_pane or not t0_pane:
                raise ValueError("%s 缺少 T1 或 T0 的传奇装备页签" % type_name)
            t1_list = parse_pane(page, "传奇装备", "1")
            t0_list = parse_pane(page, "传奇装备已侵蚀", "0")
            if len(t1_list) != len(t0_list):
                raise ValueError(
                    "%s 的传奇装备 T1 / T0 数量不一致：%d != %d"
                    % (type_name, len(t1_list), len(t0_list))
                )
            for t1_item, t0_item in zip(t1_list, t0_list):
                if t1_item["id"] != t0_item["id"]:
                    raise ValueError(
                        "%s 的传奇装备 T1 / T0 顺序不一致：%s != %s"
                        % (type_name, t1_item["id"], t0_item["id"])
                    )
                base_id = t1_item["id"]
                id_counts[base_id] = id_counts.get(base_id, 0) + 1
                item_id = base_id if id_counts[base_id] == 1 else "%s-%d" % (base_id, id_counts[base_id])
                if item_id in seen_ids:
                    raise ValueError("传奇装备 id 重复：%s" % item_id)
                seen_ids.add(item_id)
                item = merge_item(t1_item, t0_item, item_id)
                item["typeId"] = type_id
                item["typeName"] = type_name
                item["category"] = category_name
                items.append(item)
            print("  %-18s %-8s 传奇装备 %2d 件" % (type_id, type_name, len(t1_list)))

    payload = {
        "source": "https://tlidb.com/cn/Legendary_Gear 及各装备类型详情页",
        "fetchedAt": time.strftime("%Y-%m-%d"),
        "note": (
            "传奇装备库：读取 38 个装备类型详情页的「传奇装备」与「传奇装备已侵蚀」页签，"
            "T1 = 普通档固定词缀，T0 = 侵蚀档固定词缀；占位条目按原文保存。"
            "id 为页面 slug 的 kebab-case，与 vorax_stitch_legendaries.json 的 legendaryIds 对齐。"
        ),
        "items": items,
    }

    os.makedirs(os.path.dirname(DATA_JSON), exist_ok=True)
    with open(DATA_JSON, "w", encoding="utf-8") as f:
        json.dump(payload, f, ensure_ascii=False, indent=1)
    affix_count = sum(1 for item in items for entry in item["entries"] if "t1" in entry)
    placeholder_count = sum(1 for item in items for entry in item["entries"] if "placeholder" in entry)
    print("写入 %s（%.1f KB）：传奇装备 %d 件，真实词缀 %d 条，占位 %d 条" % (
        DATA_JSON, os.path.getsize(DATA_JSON) / 1024.0,
        len(items), affix_count, placeholder_count))


if __name__ == "__main__":
    main()
