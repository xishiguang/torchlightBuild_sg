#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
从 tlidb.com 抓取《火炬之光：无限》传奇装备（Legendary Equipment）数据，产出传奇装备库：
  src/TorchlightBuild.Core/Data/legendary_equipment.json
  —— 338 件传奇装备（37 个装备类型）、1437 条传奇词缀（每条含 T1 普通 + T0 侵蚀两档）、47 行占位文本

用法：
  python tools/fetch_tlidb_legendary_equipment.py            # 优先读缓存，缺页则联网抓取
  python tools/fetch_tlidb_legendary_equipment.py --offline  # 仅使用 tools/.cache/equip/<slug>.html

数据来源：
  - 38 个装备类型详情页（清单与 fetch_tlidb_equipments.CATEGORIES 共用，slug = 英文名把空格换成下划线，如 Dagger）的
    「传奇装备」与「传奇装备已侵蚀」两个页签（https://tlidb.com/cn/Dagger#传奇装备 / #传奇装备已侵蚀）：
    - 传奇装备：每张卡片 = 图标 + 名称（链接 href = 英文 slug）+ 需求等级 + 若干词缀行（tier tier1，带 data-modifier-id）；
    - 传奇装备已侵蚀：同一批卡片的侵蚀版本（tier tier0），每条词缀与普通版本按位置一一对应，即对应的 T0 词缀；
    - 没有 data-modifier-id 的行是占位文本（如「<随机一条属性词缀>」），两个页签完全相同，原样保留在 entries 里。
  - 灵杖（Rod）/ 武杖（Cudgel）/ 火炮（Fire_Cannon）三个类型页没有传奇装备页签。

规则摘要（与 AGENTS.md 第 14 节一致）：
  - 一件传奇装备 = id / 名称 / slug / 类型 / 需求等级 / 图标 + 按页面顺序排列的条目 entries：
    真实词缀（t1 = 普通档 T1，t0 = 侵蚀档 T0）或占位文本（placeholder）。
  - 普通页签与侵蚀页签按卡片顺序一一配对（同 href、同名称、同需求等级、同条目结构、同占位文本）：
    普通词缀 = T1 档，侵蚀词缀 = T0 档。两档的 modifierId 通常只差最后一位（普通 …1 / 侵蚀 …0），
    但页面编号并非总是规整（如 恶劫 89035311 → 80935310），所以按位置配对，不按编号配对。
  - 传奇装备 id = 英文 slug 的 kebab-case（如 imploration-dagger）；同一页同名多张卡片（戒指「污秽祝祷」×3，三种祝福）追加 -2 / -3。
  - 词缀 id = legendary.{装备 id}.{T1 modifierId}（如 legendary.imploration-dagger.51280411）；T1 / T0 的 modifierId 全库唯一（共 2874 个）。
"""
import argparse
import html as html_mod
import json
import os
import re
import time

from fetch_tlidb_equipments import CATEGORIES
from fetch_tlidb_equipment_affixes import (
    balanced_div,
    fetch,
    pane_html,
    parse_ranges,
    plain_text,
    template_of,
)

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DATA_JSON = os.path.join(ROOT, "src", "TorchlightBuild.Core", "Data", "legendary_equipment.json")
BASE = "https://tlidb.com/cn/"

PANE_NORMAL = "传奇装备"
PANE_CORRODED = "传奇装备已侵蚀"

BLOCK_MARK = '<div class="col"><div class="d-flex border-top rounded">'
TIER_PARENT = '<div class="tierParent">'

ICON_RE = re.compile(r'<a href="([^"]+)"><img src="([^"]+)" alt="([^"]*)"')
NAME_RE = re.compile(r'<a data-hover="([^"]*)" href="([^"]+)">(.*?)</a>', re.S)
LEVEL_RE = re.compile(r"需求等级\s*(\d+)")
MODIFIER_ID_RE = re.compile(r'data-modifier-id="([^"]+)"')
TIER_CLASS_RE = re.compile(r'<span class="tier (tier\d)"></span>')


def kebab(text):
    """英文 slug → kebab-case id：Imploration_Dagger → imploration-dagger。"""
    return re.sub(r"[^a-z0-9]+", "-", text.lower()).strip("-")


def child_divs(html_text, start_tag):
    """取 start_tag（一个 <div ...> 开始标签）对应 div 的直接子 <div> 列表（按 div 配对）。"""
    start = html_text.find(start_tag)
    if start < 0:
        raise ValueError("缺少容器：%s" % start_tag)
    block = balanced_div(html_text, start)
    inner = block[len(start_tag):-len("</div>")]
    children = []
    depth = 0
    cur = None
    for m in re.finditer(r"<div\b[^>]*>|</div>", inner):
        if m.group(0).startswith("</"):
            depth -= 1
            if depth == 0 and cur is not None:
                children.append(inner[cur:m.end()])
                cur = None
        else:
            if depth == 0:
                cur = m.start()
            depth += 1
    if depth != 0 or cur is not None:
        raise ValueError("div 未配对：%s" % inner[:120])
    return children


def parse_affix_line(child, expected_tier, where):
    """解析一条带 data-modifier-id 的词缀行：返回 {modifierId, template, text, ranges}。"""
    mid_match = MODIFIER_ID_RE.search(child)
    if not mid_match:
        raise ValueError("缺少 data-modifier-id：%s" % where)
    modifier_id = mid_match.group(1)
    tier_match = TIER_CLASS_RE.search(child)
    if not tier_match:
        raise ValueError("词缀缺少 tier 档位：%s（%s）" % (modifier_id, where))
    if tier_match.group(1) != expected_tier:
        raise ValueError("%s 的词缀 %s 档位应为 %s，实际 %s" % (where, modifier_id, expected_tier, tier_match.group(1)))
    inner_html = child[child.find(">") + 1:child.rfind("</div>")]
    after_tier = inner_html.find("</span>", tier_match.start()) + len("</span>")
    inner = re.sub(r"</span>\s*$", "", inner_html[after_tier:])
    lines = plain_text(inner)
    if not lines:
        raise ValueError("%s 的词缀 %s 缺少文本" % (where, modifier_id))
    return {
        "modifierId": modifier_id,
        "template": template_of(inner),
        "text": "\n".join(lines),
        "ranges": parse_ranges(inner, modifier_id),
    }


def parse_legendary_pane(pane, expected_tier, where):
    """解析一个传奇装备页签：返回卡片列表 [{href, name, iconUrl, iconAlt, hover, level, entries}]。

    entries 每项：{"affix": {modifierId, template, text, ranges}} 或 {"placeholder": "<随机一条…>"}。
    """
    cards = []
    for b in pane.split(BLOCK_MARK)[1:]:
        icon_match = ICON_RE.search(b)
        name_match = NAME_RE.search(b)
        if not icon_match or not name_match:
            raise ValueError("%s 的传奇装备卡片缺少图标或名称：%s" % (where, b[:160]))
        href, icon_url, icon_alt = icon_match.group(1).strip(), icon_match.group(2), icon_match.group(3)
        hover, name_href, name_html = name_match.group(1), name_match.group(2).strip(), name_match.group(3)
        if href != name_href:
            raise ValueError("%s 的卡片链接不一致：%s / %s" % (where, href, name_href))
        name_lines = plain_text(name_html)
        if not name_lines:
            raise ValueError("%s 的卡片 %s 缺少名称" % (where, href))
        level_match = LEVEL_RE.search(b)
        if not level_match:
            raise ValueError("%s 的卡片 %s 缺少需求等级" % (where, href))
        entries = []
        for child in child_divs(b, TIER_PARENT):
            if "data-modifier-id" in child:
                entries.append({"affix": parse_affix_line(child, expected_tier, "%s · %s" % (where, href))})
            else:
                placeholder = html_mod.unescape(re.sub(r"<[^>]+>", "", child)).strip()
                if not (placeholder.startswith("<") and placeholder.endswith(">")):
                    raise ValueError("%s 的卡片 %s 出现无法识别的词缀行：%r" % (where, href, placeholder))
                entries.append({"placeholder": placeholder})
        if not entries:
            raise ValueError("%s 的卡片 %s 没有任何词缀或占位文本" % (where, href))
        cards.append({
            "href": href,
            "name": name_lines[0],
            "iconUrl": icon_url,
            "iconAlt": icon_alt,
            "hover": hover,
            "level": int(level_match.group(1)),
            "entries": entries,
        })
    return cards


def build_item(cards_normal, cards_corroded, where):
    """把同一页的普通卡片与侵蚀卡片按顺序配对，返回该页的传奇装备列表。"""
    if len(cards_normal) != len(cards_corroded):
        raise ValueError("%s 的传奇装备卡片数量不一致：普通 %d / 已侵蚀 %d" % (where, len(cards_normal), len(cards_corroded)))
    items = []
    for n, c in zip(cards_normal, cards_corroded):
        for field in ("href", "name", "level", "iconUrl", "iconAlt", "hover"):
            if n[field] != c[field]:
                raise ValueError("%s 的卡片 %s 在已侵蚀页签不一致（%s）：%r ≠ %r" % (where, n["href"], field, n[field], c[field]))
        if len(n["entries"]) != len(c["entries"]):
            raise ValueError("%s 的卡片 %s 词缀行数不一致：普通 %d / 已侵蚀 %d" % (where, n["href"], len(n["entries"]), len(c["entries"])))
        entries = []
        for ne, ce in zip(n["entries"], c["entries"]):
            if ("placeholder" in ne) != ("placeholder" in ce):
                raise ValueError("%s 的卡片 %s 词缀行与占位文本位置不一致" % (where, n["href"]))
            if "placeholder" in ne:
                if ne["placeholder"] != ce["placeholder"]:
                    raise ValueError("%s 的卡片 %s 的占位文本不一致：%r ≠ %r" % (where, n["href"], ne["placeholder"], ce["placeholder"]))
                entries.append({"placeholder": ne["placeholder"]})
            else:
                entries.append({"affix": {"t1": ne["affix"], "t0": ce["affix"]}})
        items.append({
            "href": n["href"],
            "name": n["name"],
            "requiredLevel": n["level"],
            "iconUrl": n["iconUrl"],
            "entries": entries,
        })
    return items


def tier_payload(tier):
    """一个档位（T1 普通 / T0 侵蚀）转成 JSON 对象（字段顺序固定）。"""
    return {
        "modifierId": tier["modifierId"],
        "template": tier["template"],
        "text": tier["text"],
        "ranges": tier["ranges"],
    }


def build_json(offline=False):
    items = []
    used_ids = set()
    seen_affix_ids = set()
    seen_modifier_ids = set()
    stats = {"types": 0, "items": 0, "variants": 0, "affixes": 0, "placeholders": 0, "tiers": 0, "multiLine": 0, "changedByCorrosion": 0}

    def register(affix_id, t1, t0):
        if affix_id in seen_affix_ids:
            raise ValueError("传奇装备词缀 id 重复：%s" % affix_id)
        seen_affix_ids.add(affix_id)
        for tier in (t1, t0):
            mid = tier["modifierId"]
            if mid in seen_modifier_ids:
                raise ValueError("传奇装备词缀 modifierId 重复：%s（%s）" % (mid, affix_id))
            seen_modifier_ids.add(mid)

    for cat_name, type_items in CATEGORIES:
        for type_id, type_cn, type_en in type_items:
            slug = type_en.replace(" ", "_")
            url = BASE + slug
            page = fetch(url, slug + ".html", offline=offline).decode("utf-8")
            panes = re.findall(r'<div id="([^"]+)" class="tab-pane[^"]*"', page)
            if PANE_NORMAL not in panes:
                if PANE_CORRODED in panes:
                    raise ValueError("%s 只有已侵蚀页签、没有传奇装备页签" % slug)
                print("  %-18s %-6s 无传奇装备页签" % (type_id, type_cn))
                continue
            where = "%s（%s）" % (type_cn, slug)
            normal = parse_legendary_pane(pane_html(page, PANE_NORMAL), "tier1", where + " · " + PANE_NORMAL)
            corroded = parse_legendary_pane(pane_html(page, PANE_CORRODED), "tier0", where + " · " + PANE_CORRODED)
            page_items = build_item(normal, corroded, where)
            stats["types"] += 1
            href_counts = {}
            for raw in page_items:
                href = raw["href"]
                href_counts[href] = href_counts.get(href, 0) + 1
                base_id = kebab(href)
                if not base_id:
                    raise ValueError("%s 的卡片 %s 无法生成 id" % (where, href))
                item_id = base_id if href_counts[href] == 1 else "%s-%d" % (base_id, href_counts[href])
                if item_id in used_ids:
                    raise ValueError("传奇装备 id 重复：%s（%s）" % (item_id, where))
                used_ids.add(item_id)
                if href_counts[href] > 1:
                    stats["variants"] += 1

                entries = []
                for entry in raw["entries"]:
                    if "placeholder" in entry:
                        entries.append({"placeholder": entry["placeholder"]})
                        stats["placeholders"] += 1
                        continue
                    t1 = tier_payload(entry["affix"]["t1"])
                    t0 = tier_payload(entry["affix"]["t0"])
                    affix_id = "legendary.%s.%s" % (item_id, t1["modifierId"])
                    register(affix_id, t1, t0)
                    entries.append({"id": affix_id, "t1": t1, "t0": t0})
                    stats["affixes"] += 1
                    stats["tiers"] += 2
                    if "\n" in t1["text"] or "\n" in t0["text"]:
                        stats["multiLine"] += 1
                    if t1["text"] != t0["text"]:
                        stats["changedByCorrosion"] += 1

                items.append({
                    "id": item_id,
                    "name": raw["name"],
                    "slug": href,
                    "typeId": type_id,
                    "typeName": type_cn,
                    "category": cat_name,
                    "requiredLevel": raw["requiredLevel"],
                    "iconUrl": raw["iconUrl"],
                    "sourceUrl": url + "#" + PANE_NORMAL,
                    "entries": entries,
                })
                stats["items"] += 1
            print("  %-18s %-6s 传奇装备 %d 件" % (type_id, type_cn, len(page_items)))

    payload = {
        "source": "https://tlidb.com/cn/ 38 个装备类型详情页的「传奇装备」与「传奇装备已侵蚀」页签",
        "fetchedAt": time.strftime("%Y-%m-%d"),
        "note": (
            "传奇装备库：读取 38 个装备类型详情页的「传奇装备」与「传奇装备已侵蚀」页签（灵杖 / 武杖 / 火炮 没有传奇装备）。"
            "每件传奇装备的 entries 按页面顺序列出词缀与占位文本：词缀 id = legendary.{装备 id}.{T1 modifierId}，"
            "t1 为普通页签的词缀（T1 档），t0 为已侵蚀页签同一位置的词缀（侵蚀词缀，即对应的 T0 档）；"
            "placeholder 为没有 modifierId 的占位文本（如 <随机一条属性词缀>，两个页签相同）。"
            "template 把数值项替换为 #（百分比保留 %），ranges 为文本里的数值项（min / max / 是否百分比）。"
        ),
        "count": stats["items"],
        "affixCount": stats["affixes"],
        "placeholderCount": stats["placeholders"],
        "items": items,
    }

    os.makedirs(os.path.dirname(DATA_JSON), exist_ok=True)
    with open(DATA_JSON, "w", encoding="utf-8") as f:
        json.dump(payload, f, ensure_ascii=False, indent=1)
    print("写入 %s：%d 个类型、%d 件传奇装备（同名多形态 %d 件）、%d 条词缀（%d 个档位，多行 %d 条，侵蚀后文本有变化 %d 条）、%d 行占位文本（%.1f KB）" % (
        DATA_JSON, stats["types"], stats["items"], stats["variants"], stats["affixes"], stats["tiers"],
        stats["multiLine"], stats["changedByCorrosion"], stats["placeholders"], os.path.getsize(DATA_JSON) / 1024.0))
    return payload


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--offline", action="store_true", help="只使用本地缓存 HTML")
    args = parser.parse_args()
    build_json(offline=args.offline)


if __name__ == "__main__":
    main()
