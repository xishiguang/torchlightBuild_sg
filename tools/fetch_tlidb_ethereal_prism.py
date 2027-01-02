#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
从 tlidb.com 抓取《火炬之光：无限》异度棱镜数据，产出：
  src/TorchlightBuild.Core/Data/ethereal_prism.json
  src/TorchlightBuild.App/Assets/Prisms/*.png

用法：
  python tools/fetch_tlidb_ethereal_prism.py            # 优先读缓存，缺页则联网抓取
  python tools/fetch_tlidb_ethereal_prism.py --offline  # 仅使用 tools/.cache/equip 已下载的 html

数据来源：
  - https://tlidb.com/cn/Ethereal_Prism
    「异度棱镜 Affix /393」「Item /31」「校准棱镜 - 帮助手册」
  - https://tlidb.com/cn/Calibrate_Ethereal_Prism
  - 7 个范围形状页（如 https://tlidb.com/cn/3x4_Rectangle）中的棱镜锚点规则
  - 22 个特殊核心页（如 https://tlidb.com/cn/One_For_All）中的核心效果说明

规则摘要：
  - 异度棱镜与逆像各最多安装 1 个，安装在非核心天赋位置，覆盖该位置原本的效果。
  - 每个棱镜 3 个随机词缀孔位：1 = 影响范围、2 = 附加效果（棱镜校尺-稀有）、
    3 = 传奇机制（棱镜校尺-传奇）；校准出现 3 个备选，棱镜水平仪可刷新 1 次。
  - 范围形状决定矩形影响区域与棱镜在区域内的固定行列（锚点）。
  - 逆像把范围内天赋镜像映射到天赋板另一侧，映射区域内的天赋无前置需求。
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
DATA_JSON = os.path.join(ROOT, "src", "TorchlightBuild.Core", "Data", "ethereal_prism.json")
ASSET_DIR = os.path.join(ROOT, "src", "TorchlightBuild.App", "Assets", "Prisms")
BASE = "https://tlidb.com/cn/"
PAGE_SLUG = "Ethereal_Prism"

RULE_TEXTS = [
    ("install-limit", "异度棱镜与逆像各最多安装 1 个。"),
    ("install-position", "安装在非核心天赋位置，覆盖其原本的效果。"),
    ("affix-slots", "每个异度棱镜拥有 1~3 个随机词缀孔位；第 1 个孔位为棱镜影响范围词缀，第 2 个孔位为棱镜附加效果词缀，第 3 个孔位为棱镜传奇机制效果词缀。"),
    ("calibration", "校准时会生成 3 个随机备选词缀，可在其中选择一个作为最终结果。"),
    ("leveler", "棱镜水平仪可在本次校准时刷新一次备选随机词缀（棱镜水平仪 I / II / III 分别对应第 1 / 2 / 3 个孔位）。"),
    ("restore", "已经拥有至少 1 条随机词缀的棱镜，可通过还原功能消耗特定材料进行还原；已达到可塑性上限的棱镜无法还原。"),
    ("range-anchor", "影响范围是由棱镜展开的矩形区域，棱镜位于该区域内的固定行 / 列（见各范围形状）。"),
    ("inverse-mirror", "逆像：将范围内所有天赋镜像映射到镜像区域，映射区域内的所有天赋无前置需求；未淬亮词缀固定为 -100%。"),
    ("core-replace", "特殊棱镜的基础词缀可替换进阶天赋板的核心天赋；异化核心天赋不再替换，而是为当前天赋板核心天赋附加对应效果，并附带一种负面效果。"),
]


def kebab(slug):
    return re.sub(r"[^a-z0-9]+", "-", slug.lower()).strip("-")


def node_text(node):
    """按阅读顺序提取文本；<br/> 转换行，统一空白，保留多行效果。"""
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


def parse_modifier_ids(el):
    ids = []
    for value in el.xpath(".//*[@data-modifier-id]/@data-modifier-id"):
        value = (value or "").strip()
        if value and value not in ids:
            ids.append(value)
    return ids


def fetch_shape(width, height, offline):
    """读取范围形状页中的锚点：棱镜位于影响范围第 R 行第 C 列（1 起）。"""
    slug = "%dx%d_Rectangle" % (width, height)
    page = fetch(BASE + slug, slug + ".html", offline).decode("utf-8")
    doc = html.fromstring(page)
    bodies = doc.xpath('//div[contains(@class,"card-body")]')
    text = node_text(bodies[0]) if bodies else ""
    match = re.search(r"第\s*(\d+)\s*行第\s*(\d+)\s*列", text)
    if not match:
        raise ValueError("范围形状 %s 缺少锚点说明：%s" % (slug, text[:120]))
    return {
        "slug": slug,
        "source": BASE + slug,
        "anchorRow": int(match.group(1)),
        "anchorColumn": int(match.group(2)),
        "rule": text,
    }


def parse_affix_table(doc):
    table = doc.xpath('//*[@id="异度棱镜Affix"]//table')[0]
    rows = []
    for tr in table.xpath(".//tr")[1:]:
        cells = tr.xpath("./td")
        if len(cells) < 3:
            continue
        source = node_text(cells[1])
        type_name = node_text(cells[2])
        text = node_text(cells[0])
        if not text:
            continue
        rows.append({
            "text": text,
            "source": source,
            "type": type_name,
            "modifierIds": parse_modifier_ids(cells[0]),
        })
    return rows


def parse_rare_affixes(rows):
    grouped = {}
    for row in rows:
        if row["type"] != "棱镜校尺-稀有":
            continue
        key = row["text"]
        if key not in grouped:
            lines = key.split("\n")
            first = lines[0]
            match = re.match(r"范围内的所有(小型|中型|传奇中型)天赋还获得：\s*(.*)$", first)
            if not match:
                raise ValueError("无法解析稀有词缀范围：%s" % first[:100])
            kind_map = {"小型": "small", "中型": "medium", "传奇中型": "legendary"}
            effect = "\n".join([match.group(2)] + lines[1:]).strip()
            grouped[key] = {
                "id": row["modifierIds"][0] if row["modifierIds"] else "prism.rare.%d" % len(grouped),
                "targetKind": kind_map[match.group(1)],
                "text": key,
                "effectText": effect,
                "lines": lines,
                "weight": 0,
                "modifierIds": [],
            }
        grouped[key]["weight"] += 1
        for mid in row["modifierIds"]:
            if mid not in grouped[key]["modifierIds"]:
                grouped[key]["modifierIds"].append(mid)
    return list(grouped.values())


def parse_legendary_affixes(rows):
    grouped = {}
    for row in rows:
        if row["type"] != "棱镜校尺-传奇":
            continue
        key = row["text"]
        if key not in grouped:
            extra_points = []
            ignore_kinds = []
            for line in key.split("\n"):
                match = re.search(r"范围内的所有(小型|中型|传奇中型)天赋可额外加点\s*(\d+)\s*次", line)
                if match:
                    kind = {"小型": "small", "中型": "medium", "传奇中型": "legendary"}[match.group(1)]
                    item = {"kind": kind, "points": int(match.group(2))}
                    if item not in extra_points:
                        extra_points.append(item)
                if re.search(r"范围内的所有(小型|中型|传奇中型)天赋可无视前置点数要求", line):
                    kind = re.search(r"范围内的所有(小型|中型|传奇中型)天赋可无视前置点数要求", line)
                    kind = {"小型": "small", "中型": "medium", "传奇中型": "legendary"}[kind.group(1)]
                    if kind not in ignore_kinds:
                        ignore_kinds.append(kind)
            requires_two = "范围内激活2个传奇中型天赋时" in key
            effect_text = key
            if requires_two:
                effect_text = key.split("时，", 1)[1] if "时，" in key else key
            grouped[key] = {
                "id": row["modifierIds"][0] if row["modifierIds"] else "prism.legendary.%d" % len(grouped),
                "text": key,
                "lines": key.split("\n"),
                "effectText": effect_text,
                "extraPoints": extra_points,
                "ignorePrerequisiteKinds": ignore_kinds,
                "requiresTwoLegendaryInRange": requires_two,
                "weight": 0,
                "modifierIds": [],
            }
        grouped[key]["weight"] += 1
        for mid in row["modifierIds"]:
            if mid not in grouped[key]["modifierIds"]:
                grouped[key]["modifierIds"].append(mid)
    return list(grouped.values())


def parse_range_affixes(rows, offline):
    grouped = {}
    for row in rows:
        if row["type"] != "随机词缀" or "影响范围扩大至" not in row["text"]:
            continue
        key = row["text"]
        if key not in grouped:
            match = re.search(r"(\d+)\s*×\s*(\d+)\s*矩形", key)
            if not match:
                raise ValueError("无法解析范围形状：%s" % key)
            width, height = int(match.group(1)), int(match.group(2))
            shape = fetch_shape(width, height, offline)
            grouped[key] = {
                "id": row["modifierIds"][0] if row["modifierIds"] else "%dx%d" % (width, height),
                "shapeId": "%dx%d" % (width, height),
                "text": key,
                "weight": 0,
                "modifierIds": [],
                "shape": shape,
            }
        grouped[key]["weight"] += 1
        for mid in row["modifierIds"]:
            if mid not in grouped[key]["modifierIds"]:
                grouped[key]["modifierIds"].append(mid)
    return list(grouped.values())


def parse_base_affixes(rows, doc, offline):
    """解析 33 条基础词缀，并把 22 条「替换核心」链接到核心能力页。"""
    table = doc.xpath('//*[@id="异度棱镜Affix"]//table')[0]
    base_rows = []
    for tr in table.xpath(".//tr")[1:]:
        cells = tr.xpath("./td")
        if len(cells) < 3 or node_text(cells[-1]) != "基础词缀":
            continue
        text = node_text(cells[0])
        links = cells[0].xpath('.//a[@href or self::e]')
        cores = [(node_text(e), e.get("href") or "") for e in cells[0].xpath(".//e[@href]")]
        base_rows.append({
            "text": text,
            "modifierIds": parse_modifier_ids(cells[0]),
            "coreLinks": cores,
        })

    core_cache = {}
    base_affixes = []
    for row in base_rows:
        text = row["text"]
        kind = "core-bonus" if "附加额外效果" in text else ("core-replace" if "替换" in text else "random-affix-bonus")
        core_name = core_links = core_slug = ""
        core_effect = ""
        if kind == "core-replace":
            if not row["coreLinks"]:
                raise ValueError("核心替换基础词缀缺少核心链接：%s" % text[:100])
            core_name, core_slug = row["coreLinks"][0]
            if core_slug not in core_cache:
                page = fetch(BASE + core_slug, core_slug + ".html", offline).decode("utf-8")
                core_doc = html.fromstring(page)
                bodies = core_doc.xpath('//div[contains(@class,"card-body")]')
                core_effect = next((node_text(body) for body in bodies if node_text(body)), "")
                core_cache[core_slug] = core_effect
            core_effect = core_cache[core_slug]
        base_affixes.append({
            "id": row["modifierIds"][0] if row["modifierIds"] else "prism.base.%d" % len(base_affixes),
            "text": text,
            "lines": text.split("\n"),
            "kind": kind,
            "modifierIds": row["modifierIds"],
            "coreName": core_name,
            "coreSlug": core_slug,
            "coreEffectText": core_effect,
        })
    return base_affixes


def parse_altered_core_affixes(rows, base_affixes):
    """解析 66 条「异化核心天赋」：22 个核心 × 3 种负面效果。"""
    # 核心 id 前缀对应：1204210021 → 1204411002（取 0021 的前 3 位 002）
    name_by_inner = {}
    for base in base_affixes:
        if base["kind"] != "core-replace" or not base["coreName"]:
            continue
        outer = base["modifierIds"][0]
        if len(outer) >= 4:
            inner = "1204411" + outer[-4:-1]
            name_by_inner[inner] = base["coreName"]
    grouped = {}
    for row in rows:
        if row["type"] != "随机词缀" or "异化核心" not in row["text"]:
            continue
        key = row["text"]
        if key in grouped:
            continue
        lines = key.split("\n")
        body_index = next((i for i, line in enumerate(lines) if "异化核心" in line), 0)
        penalty = "\n".join(lines[:body_index]).strip()
        body = "\n".join(lines[body_index:])
        effect_body = body.split("：", 1)[1].strip() if "：" in body else body
        match = re.search(r"\[([^\]]+)\]\s*(.*)", effect_body, re.S)
        if match:
            core_name = match.group(1)
            effect_text = match.group(2).strip()
        else:
            core_name = ""
            effect_text = effect_body.strip()
        if not core_name:
            inner_candidates = []
            if effect_text.isdigit():
                inner_candidates.append(effect_text)
            if row["modifierIds"]:
                inner_candidates.append(row["modifierIds"][-1])
            for inner in inner_candidates:
                core_name = name_by_inner.get(inner, "")
                if core_name:
                    break
                # 兼容页面里遗漏核心名的条目（例如 1204411023 → 运筹帷幄）。
                for base in base_affixes:
                    if base["kind"] != "core-replace":
                        continue
                    outer = base["modifierIds"][0]
                    if outer[-4:-1] == inner[-3:]:
                        core_name = base["coreName"]
                        break
                if core_name:
                    break
        if not core_name:
            raise ValueError("无法解析异化核心名称：%s" % key[:140])
        # 页面部分条目只显示核心 id（如运筹帷幄显示 1204411023），用核心页补全效果文本。
        if effect_text.isdigit():
            for base in base_affixes:
                if base["kind"] == "core-replace" and base["coreName"] == core_name:
                    effect_text = base.get("coreEffectText", "") or effect_text
                    break
        grouped[key] = {
            "id": row["modifierIds"][0] if row["modifierIds"] else "prism.altered.%d" % len(grouped),
            "coreName": core_name,
            "penaltyText": penalty,
            "effectText": effect_text,
            "text": key,
            "lines": lines,
            "modifierIds": row["modifierIds"],
        }
    return list(grouped.values())


def parse_items(doc):
    pane = doc.get_element_by_id("Item")
    prisms = []
    materials = []
    for col in pane.xpath('.//div[@class="col"]'):
        name_link = col.xpath('.//div[contains(@class,"flex-grow-1")]/a[@href]')
        if not name_link:
            continue
        link = name_link[0]
        slug = link.get("href")
        name = node_text(link)
        content = link.getparent()
        icon = col.xpath(".//img/@src")
        icon_url = icon[0] if icon else ""
        hr = content.xpath("./hr")
        effect_div = None
        desc_div = None
        divs = content.xpath("./div")
        if hr:
            hr_index = list(content).index(hr[0])
            before = [d for d in divs if list(content).index(d) < hr_index and node_text(d)]
            after = [d for d in divs if list(content).index(d) > hr_index and node_text(d)]
            effect_div = before[0] if before else None
            desc_div = after[0] if after else None
        else:
            desc_div = divs[0] if divs else None
        base_effect = node_text(effect_div) if effect_div is not None else ""
        description = node_text(desc_div) if desc_div is not None else ""
        base_modifier_ids = parse_modifier_ids(effect_div) if effect_div is not None else []
        is_inverse = slug == "Inverse_Image"
        is_prism = slug.startswith("Ethereal_Prism") or is_inverse
        # 用户要求删除「异度棱镜：朦胧」，重新抓取时跳过该物品。
        if slug == "Ethereal_Prism_Haze":
            continue
        item = {
            "id": kebab(slug),
            "name": name,
            "shortName": name.split("：", 1)[1] if "：" in name else name,
            "slug": slug,
            "kind": "inverse" if is_inverse else ("special" if is_prism and slug != "Ethereal_Prism_Haze" else "normal"),
            "isInverse": is_inverse,
            "icon": kebab(slug) + ".png",
            "iconUrl": icon_url,
            "baseEffectText": base_effect,
            "baseEffectLines": base_effect.split("\n") if base_effect else [],
            "baseModifierIds": base_modifier_ids,
            "description": description,
        }
        if is_prism:
            prisms.append(item)
        else:
            materials.append(item)
    return prisms, materials


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--offline", action="store_true", help="仅使用 tools/.cache/equip 已下载的 html")
    args = parser.parse_args()

    page_html = fetch(BASE + PAGE_SLUG, PAGE_SLUG + ".html", args.offline).decode("utf-8")
    doc = html.fromstring(page_html)

    rows = parse_affix_table(doc)
    type_counts = {}
    for row in rows:
        type_counts[row["type"]] = type_counts.get(row["type"], 0) + 1

    base_affixes = parse_base_affixes(rows, doc, args.offline)
    base_by_modifier = {}
    for base in base_affixes:
        for mid in base["modifierIds"]:
            base_by_modifier[mid] = base

    range_affixes = parse_range_affixes(rows, args.offline)
    rare_affixes = parse_rare_affixes(rows)
    legendary_affixes = parse_legendary_affixes(rows)
    altered_affixes = parse_altered_core_affixes(rows, base_affixes)

    prisms, materials = parse_items(doc)

    shapes = [{
        "id": "1x1",
        "name": "1 × 1 矩形",
        "shortName": "1×1",
        "width": 1,
        "height": 1,
        "anchorRow": 1,
        "anchorColumn": 1,
        "text": "默认影响范围（1 × 1 矩形）",
        "rule": "未校准时棱镜只影响自身所在的天赋位置。",
        "source": "",
        "isDefault": True,
    }]
    for affix in range_affixes:
        shape = affix["shape"]
        shapes.append({
            "id": affix["shapeId"],
            "name": "%d × %d 矩形" % (int(affix["shapeId"].split("x")[0]), int(affix["shapeId"].split("x")[1])),
            "shortName": affix["shapeId"].replace("x", "×"),
            "width": int(affix["shapeId"].split("x")[0]),
            "height": int(affix["shapeId"].split("x")[1]),
            "anchorRow": shape["anchorRow"],
            "anchorColumn": shape["anchorColumn"],
            "text": affix["text"],
            "rule": shape["rule"],
            "source": shape["source"],
            "isDefault": False,
        })

    # 关联棱镜基础词缀与特殊核心
    for prism in prisms:
        prism["baseAffixId"] = ""
        prism["baseAffixKind"] = ""
        prism["coreName"] = ""
        prism["coreSlug"] = ""
        prism["coreEffectText"] = ""
        for mid in prism["baseModifierIds"]:
            base = base_by_modifier.get(mid)
            if base is None:
                continue
            prism["baseAffixId"] = base["id"]
            prism["baseAffixKind"] = base["kind"]
            prism["coreName"] = base.get("coreName", "")
            prism["coreSlug"] = base.get("coreSlug", "")
            prism["coreEffectText"] = base.get("coreEffectText", "")
            break
        if prism["isInverse"]:
            prism["baseAffixId"] = "inverse.mirror"
            prism["baseAffixKind"] = "inverse"
        prism["coreEffectText"] = prism["coreEffectText"] or ""
        prism["baseEffectText"] = prism["baseEffectText"] or ""

    # 22 个特殊核心效果（按基础替换词缀 + 异化变体）
    core_effects = []
    for base in base_affixes:
        if base["kind"] != "core-replace":
            continue
        variants = [
            {
                "penaltyText": a["penaltyText"],
                "effectText": a["effectText"],
                "text": a["text"],
            }
            for a in altered_affixes
            if a["coreName"] == base["coreName"]
        ]
        core_effects.append({
            "name": base["coreName"],
            "slug": base["coreSlug"],
            "effectText": base["coreEffectText"],
            "replaceText": base["text"],
            "alteredVariants": variants,
            "source": BASE + base["coreSlug"] if base["coreSlug"] else "",
        })

    # 下载 / 转换棱镜图标
    os.makedirs(ASSET_DIR, exist_ok=True)
    for prism in prisms:
        raw = fetch(prism["iconUrl"], "prisms/" + prism["id"] + ".webp", args.offline)
        from PIL import Image
        image = Image.open(io.BytesIO(raw)).convert("RGBA")
        quantized = image.quantize(colors=256, method=Image.FASTOCTREE, dither=Image.NONE)
        quantized.save(os.path.join(ASSET_DIR, prism["icon"]), "PNG", optimize=True)

    payload = {
        "source": BASE + PAGE_SLUG,
        "fetchedAt": time.strftime("%Y-%m-%d"),
        "note": (
            "异度棱镜 / 逆像数据：读取 tlidb「异度棱镜 Affix /393」「Item /31」「校准棱镜 - 帮助手册」、"
            "7 个范围形状页与 22 个特殊核心页。词缀池按效果文本去重并保留权重；"
            "逆像与异度棱镜各最多安装 1 个，安装在非核心天赋位置并覆盖其原本效果。"
        ),
        "maxEtherealPrism": 1,
        "maxInverseImage": 1,
        "defaultAffixSlotCount": 3,
        "rules": [{"id": key, "text": text} for key, text in RULE_TEXTS],
        "shapes": shapes,
        "prisms": prisms,
        "materials": materials,
        "baseAffixes": base_affixes,
        "rangeAffixes": range_affixes,
        "rareAffixes": rare_affixes,
        "legendaryAffixes": legendary_affixes,
        "alteredCoreAffixes": altered_affixes,
        "coreEffects": core_effects,
        "counts": {
            "affixRows": len(rows),
            "baseAffixRows": type_counts.get("基础词缀", 0),
            "randomAffixRows": type_counts.get("随机词缀", 0),
            "rareAffixRows": type_counts.get("棱镜校尺-稀有", 0),
            "legendaryAffixRows": type_counts.get("棱镜校尺-传奇", 0),
            "prisms": len(prisms),
            "materials": len(materials),
            "uniqueRangeAffixes": len(range_affixes),
            "uniqueRareAffixes": len(rare_affixes),
            "uniqueLegendaryAffixes": len(legendary_affixes),
            "uniqueBaseAffixes": len(base_affixes),
            "uniqueAlteredCoreAffixes": len(altered_affixes),
            "coreEffects": len(core_effects),
        },
    }

    os.makedirs(os.path.dirname(DATA_JSON), exist_ok=True)
    with open(DATA_JSON, "w", encoding="utf-8", newline="\n") as f:
        json.dump(payload, f, ensure_ascii=False, indent=1)
        f.write("\n")
    print("写入 %s（%.1f KB）：棱镜 %d（逆像 %d）、材料 %d、原始词缀 %d 行" % (
        DATA_JSON, os.path.getsize(DATA_JSON) / 1024.0,
        len(prisms), sum(1 for p in prisms if p["isInverse"]), len(materials), len(rows)))
    print("  范围 %d 种 / 稀有 %d 条 / 传奇 %d 条 / 基础 %d 条 / 异化核心 %d 条 / 特殊核心 %d 个" % (
        len(range_affixes), len(rare_affixes), len(legendary_affixes),
        len(base_affixes), len(altered_affixes), len(core_effects)))
    print("  图标 %d 个写入 %s" % (len(prisms), ASSET_DIR))


if __name__ == "__main__":
    main()
