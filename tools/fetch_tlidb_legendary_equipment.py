#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
从 tlidb.com 抓取《火炬之光：无限》传奇装备（Legendary Equipment）数据，产出传奇装备库：
  src/TorchlightBuild.Core/Data/legendary_equipment.json
  —— 338 件传奇装备（37 个装备类型）、1437 条固定传奇词缀（每条含 T1 普通 + T0 侵蚀两档）、
  47 行占位文本（全部带候选词缀池，共 233 条候选传奇词缀）

用法：
  python tools/fetch_tlidb_legendary_equipment.py            # 优先读缓存，缺页则联网抓取
  python tools/fetch_tlidb_legendary_equipment.py --offline  # 仅使用 tools/.cache/equip/ 下的缓存 HTML

数据来源：
  - 38 个装备类型详情页（清单与 fetch_tlidb_equipments.CATEGORIES 共用，slug = 英文名把空格换成下划线，如 Dagger）的
    「传奇装备」与「传奇装备已侵蚀」两个页签（https://tlidb.com/cn/Dagger#传奇装备 / #传奇装备已侵蚀）：
    - 传奇装备：每张卡片 = 图标 + 名称（链接 href = 英文 slug）+ 需求等级 + 若干词缀行（tier tier1，带 data-modifier-id）；
    - 传奇装备已侵蚀：同一批卡片的侵蚀版本（tier tier0），每条词缀与普通版本按位置一一对应，即对应的 T0 词缀；
    - 没有 data-modifier-id 的行是占位文本（如「<随机一条属性词缀>」），两个页签完全相同，原样保留在 entries 里。
  - 含占位文本的传奇装备还会抓取其详情页（https://tlidb.com/cn/<slug>，缓存 tools/.cache/equip/legendary_detail/<slug>.html）：
    详情页底部用橙色标题（style="color: #ffc130"）的卡片列出每个占位文本的候选词缀池，
    普通卡片给 T1（tier tier1）、标题带「已侵蚀」的卡片给对应 T0（tier tier0），按顺序一一配对；
    占位文本行写入 choices = [{id, t1, t0}, ...]（id = legendary.{装备 id}.{T1 modifierId}），
    多行相同占位文本共享同一候选池（优先按标题对应；标题重复且卡片数与占位行数相同时按顺序一一对应）。
  - 灵杖（Rod）/ 武杖（Cudgel）/ 火炮（Fire_Cannon）三个类型页没有传奇装备页签。

规则摘要（与 AGENTS.md 第 14 节一致）：
  - 一件传奇装备 = id / 名称 / slug / 类型 / 需求等级 / 图标 + 按页面顺序排列的条目 entries：
    真实词缀（t1 = 普通档 T1，t0 = 侵蚀档 T0）或占位文本（placeholder）。
  - 普通页签与侵蚀页签按卡片顺序一一配对（同 href、同名称、同需求等级、同条目结构、同占位文本）：
    普通词缀 = T1 档，侵蚀词缀 = T0 档。两档的 modifierId 通常只差最后一位（普通 …1 / 侵蚀 …0），
    但页面编号并非总是规整（如 恶劫 89035311 → 80935310），所以按位置配对，不按编号配对。
  - 传奇装备 id = 英文 slug 的 kebab-case（如 imploration-dagger）；同一页同名多张卡片（戒指「污秽祝祷」×3，三种祝福）追加 -2 / -3。
  - 词缀 id = legendary.{装备 id}.{T1 modifierId}（如 legendary.imploration-dagger.51280411）；固定词缀的 T1 / T0 modifierId 全库唯一（共 2874 个），
    候选词缀与之不重叠（233 条候选 × 2 档 = 466 个，其中悼神两组候选池共享 6 条，去重后共 460 个 modifierId）。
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


DETAIL_CARD_RE = re.compile(r'<div class="col">\s*<div class="card ui_item[^"]*">')
DETAIL_CARD_HEADER_RE = re.compile(r'<div class="card-header([^"]*)"([^>]*)>(.*?)</div>', re.S)
CORRODED_SUFFIX = "已侵蚀"
CHOICE_CACHE_PREFIX = "legendary_detail/"


def parse_detail_choice_groups(page, slug):
    """解析详情页底部的候选词缀池卡片（橙色标题 style="color: #ffc130"）。

    返回 [(占位文本, [{t1, t0}, ...]), ...]：普通卡片为 T1、标题带「已侵蚀」的卡片为 T0，
    两张卡片按出现顺序一一配对，每条词缀（卡片内一个 data-modifier-id 行）按位置配对成 T1 / T0。
    """
    normal_groups = []
    corroded_groups = []
    for m in DETAIL_CARD_RE.finditer(page):
        block = balanced_div(page, m.start())
        header_match = DETAIL_CARD_HEADER_RE.search(block)
        if not header_match or "#ffc130" not in header_match.group(2):
            continue
        header = html_mod.unescape(re.sub(r"<[^>]+>", "", header_match.group(3))).strip()
        corroded = header.endswith(CORRODED_SUFFIX)
        base = header[:-len(CORRODED_SUFFIX)].strip() if corroded else header
        if not (base.startswith("<") and base.endswith(">")):
            raise ValueError("%s 详情页出现无法识别的候选池标题：%r" % (slug, header))
        tier = "tier0" if corroded else "tier1"
        where = "%s 详情页候选池「%s」" % (slug, header)
        mods = [parse_affix_line(child, tier, where) for child in child_divs(block, TIER_PARENT)]
        if not mods:
            raise ValueError("%s 没有任何词缀" % where)
        (corroded_groups if corroded else normal_groups).append((base, mods))

    if len(normal_groups) != len(corroded_groups):
        raise ValueError("%s 详情页候选池普通卡片与已侵蚀卡片数量不一致：%d / %d" % (
            slug, len(normal_groups), len(corroded_groups)))
    groups = []
    for (normal_header, normal_mods), (corroded_header, corroded_mods) in zip(normal_groups, corroded_groups):
        if normal_header != corroded_header:
            raise ValueError("%s 详情页候选池标题配对不一致：%r ≠ %r" % (slug, normal_header, corroded_header))
        if len(normal_mods) != len(corroded_mods):
            raise ValueError("%s 详情页候选池「%s」普通 %d 条 / 已侵蚀 %d 条不一致" % (
                slug, normal_header, len(normal_mods), len(corroded_mods)))
        groups.append((normal_header, [{"t1": n, "t0": c} for n, c in zip(normal_mods, corroded_mods)]))
    if not groups:
        raise ValueError("%s 详情页没有找到任何候选词缀池卡片" % slug)
    return groups


def attach_placeholder_choices(item_id, entries, groups, where):
    """把详情页候选池挂到占位文本条目上（写 choices）；返回 (挂上的占位行数, 候选池组数)。"""
    by_header = {}
    for header, options in groups:
        by_header.setdefault(header, []).append(options)

    placeholder_texts = [e["placeholder"] for e in entries if "placeholder" in e]
    counts = {}
    for text in placeholder_texts:
        counts[text] = counts.get(text, 0) + 1
    for header in by_header:
        if header not in counts:
            raise ValueError("%s 详情页候选池「%s」在装备词条中找不到对应占位文本" % (where, header))
    for header, count in counts.items():
        pools = by_header.get(header)
        if not pools:
            raise ValueError("%s 占位文本「%s」在详情页找不到候选词缀池" % (where, header))
        if len(pools) != 1 and len(pools) != count:
            raise ValueError("%s 占位文本「%s」有 %d 行，但详情页候选池有 %d 组，无法一一对应" % (
                where, header, count, len(pools)))

    cursor = {}
    attached = 0
    for entry in entries:
        if "placeholder" not in entry:
            continue
        header = entry["placeholder"]
        pools = by_header[header]
        pool = pools[0] if len(pools) == 1 else pools[cursor.get(header, 0)]
        cursor[header] = cursor.get(header, 0) + 1
        entry["choices"] = [
            {
                "id": "legendary.%s.%s" % (item_id, option["t1"]["modifierId"]),
                "t1": tier_payload(option["t1"]),
                "t0": tier_payload(option["t0"]),
            }
            for option in pool
        ]
        attached += 1
    return attached, len(groups)


def validate_choice_affixes(items):
    """校验候选词缀：同一 id 的重复定义必须完全一致；modifierId 不与固定词缀或其它候选词缀冲突。

    返回 (去重后的候选词缀条数, 去重后的候选词缀 modifierId 数)。
    """
    by_id = {}
    modifier_owner = {}
    for item in items:
        item_id = item["id"]
        for entry in item["entries"]:
            for choice in entry.get("choices", []):
                cid = choice["id"]
                payload = (choice["t1"], choice["t0"])
                if cid in by_id:
                    if by_id[cid] != payload:
                        raise ValueError("候选词缀 id %s 的定义不一致" % cid)
                else:
                    by_id[cid] = payload
                    for tier in (choice["t1"], choice["t0"]):
                        mid = tier["modifierId"]
                        owner = modifier_owner.get(mid)
                        if owner is not None and owner != cid:
                            raise ValueError("候选词缀 modifierId %s 冲突：%s / %s" % (mid, owner, cid))
                        modifier_owner[mid] = cid
        for entry in item["entries"]:
            if "id" not in entry:
                continue
            for key in ("t1", "t0"):
                mid = entry[key]["modifierId"]
                if mid in modifier_owner:
                    raise ValueError("固定词缀 modifierId %s（%s）与候选词缀 %s 冲突" % (
                        mid, item_id, modifier_owner[mid]))
    return len(by_id), len(modifier_owner)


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
    stats = {"types": 0, "items": 0, "variants": 0, "affixes": 0, "placeholders": 0, "tiers": 0, "multiLine": 0, "changedByCorrosion": 0,
             "choiceItems": 0, "choicePlaceholders": 0, "choiceGroups": 0, "choiceAffixes": 0, "choiceModifierIds": 0}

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
                has_placeholder = False
                for entry in raw["entries"]:
                    if "placeholder" in entry:
                        entries.append({"placeholder": entry["placeholder"]})
                        stats["placeholders"] += 1
                        has_placeholder = True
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

                if has_placeholder:
                    detail_url = BASE + raw["href"]
                    detail_page = fetch(detail_url, CHOICE_CACHE_PREFIX + raw["href"] + ".html", offline=offline).decode("utf-8")
                    groups = parse_detail_choice_groups(detail_page, raw["href"])
                    attached, group_count = attach_placeholder_choices(
                        item_id, entries, groups, "%s · %s（%s）" % (where, raw["name"], raw["href"]))
                    stats["choiceItems"] += 1
                    stats["choicePlaceholders"] += attached
                    stats["choiceGroups"] += group_count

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

    stats["choiceAffixes"], stats["choiceModifierIds"] = validate_choice_affixes(items)

    payload = {
        "source": "https://tlidb.com/cn/ 38 个装备类型详情页的「传奇装备」与「传奇装备已侵蚀」页签",
        "fetchedAt": time.strftime("%Y-%m-%d"),
        "note": (
            "传奇装备库：读取 38 个装备类型详情页的「传奇装备」与「传奇装备已侵蚀」页签（灵杖 / 武杖 / 火炮 没有传奇装备）。"
            "每件传奇装备的 entries 按页面顺序列出词缀与占位文本：词缀 id = legendary.{装备 id}.{T1 modifierId}，"
            "t1 为普通页签的词缀（T1 档），t0 为已侵蚀页签同一位置的词缀（侵蚀词缀，即对应的 T0 档）；"
            "placeholder 为没有 modifierId 的占位文本（如 <随机一条属性词缀>，两个页签相同）；"
            "占位文本行附带 choices = [{id, t1, t0}, ...] 候选词缀池（抓自该传奇装备详情页底部橙色标题的候选卡片，"
            "普通卡片 T1 / 已侵蚀卡片 T0，按位置配对；id 同样为 legendary.{装备 id}.{T1 modifierId}，"
            "多行相同占位文本共享同一候选池，悼神两组候选池共享的 6 条候选词缀复用同一条定义）。"
            "template 把数值项替换为 #（百分比保留 %），ranges 为文本里的数值项（min / max / 是否百分比）。"
        ),
        "count": stats["items"],
        "affixCount": stats["affixes"],
        "choiceAffixCount": stats["choiceAffixes"],
        "placeholderCount": stats["placeholders"],
        "items": items,
    }

    os.makedirs(os.path.dirname(DATA_JSON), exist_ok=True)
    with open(DATA_JSON, "w", encoding="utf-8") as f:
        json.dump(payload, f, ensure_ascii=False, indent=1)
    print("写入 %s：%d 个类型、%d 件传奇装备（同名多形态 %d 件）、%d 条固定词缀（%d 个档位，多行 %d 条，侵蚀后文本有变化 %d 条）、%d 行占位文本（%d 件装备 / %d 行带候选池、%d 组池、%d 条候选词缀 / %d 个候选 modifierId）（%.1f KB）" % (
        DATA_JSON, stats["types"], stats["items"], stats["variants"], stats["affixes"], stats["tiers"],
        stats["multiLine"], stats["changedByCorrosion"], stats["placeholders"],
        stats["choiceItems"], stats["choicePlaceholders"], stats["choiceGroups"], stats["choiceAffixes"], stats["choiceModifierIds"],
        os.path.getsize(DATA_JSON) / 1024.0))
    return payload


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--offline", action="store_true", help="只使用本地缓存 HTML")
    args = parser.parse_args()
    build_json(offline=args.offline)


if __name__ == "__main__":
    main()
