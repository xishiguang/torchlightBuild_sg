#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
从 tlidb.com 抓取《火炬之光：无限》冥王的神格，产出：
  src/TorchlightBuild.Core/Data/nether_kings_divinity.json
  src/TorchlightBuild.App/Assets/Divinities/divinity_*.png

用法：
  python tools/fetch_tlidb_nether_kings_divinity.py            # 优先读缓存，缺页则联网抓取
  python tools/fetch_tlidb_nether_kings_divinity.py --offline  # 仅使用 tools/.cache/equip 已下载的 html

数据来源：
  - https://tlidb.com/cn/Nether_Kings_Divinity
  - 词缀列表「冥王 /116」：小型冥王天赋点 20、中型 20、传奇中型 21、至臻 55，共 116 条。
  - 「冥王的神格 /3」：审判 / 侵染 / 放逐三种完整神格（每名角色最多安装 1 枚）。
  - 需要 lxml 与 Pillow。

规则摘要：
  - 每条词缀保留 tlidb 的 data-talent-id、分类（小型 / 中型 / 传奇中型 / 至臻）与完整效果文本。
  - 神格类型包含 slug、图标、主效果说明；「放逐」额外保留 10 个放逐效果分支。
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
DATA_JSON = os.path.join(ROOT, "src", "TorchlightBuild.Core", "Data", "nether_kings_divinity.json")
ASSET_DIR = os.path.join(ROOT, "src", "TorchlightBuild.App", "Assets", "Divinities")
BASE = "https://tlidb.com/cn/"
PAGE_SLUG = "Nether_Kings_Divinity"

KIND_KEYS = {
    "小型冥王天赋点": "small",
    "中型冥王天赋点": "medium",
    "传奇中型冥王天赋点": "legendary",
    "至臻冥王天赋点": "pinnacle",
}
EXPECTED_COUNTS = {"small": 20, "medium": 20, "legendary": 21, "pinnacle": 55}

TYPE_IDS = {
    "Nether_Kings_Divinity_Judgment": "judgment",
    "Nether_Kings_Divinity_Contamination": "contamination",
    "Nether_Kings_Divinity_Banishment": "banishment",
}


def node_text(node):
    """按阅读顺序提取文本；<br/> 转换行，统一空白，保留词条中的多行效果。"""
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


def find_element_by_id(doc, element_id):
    matches = doc.xpath('//*[@id=$id]', id=element_id)
    if not matches:
        raise ValueError("页面缺少元素：%s" % element_id)
    return matches[0]


def pane_for(doc, pane_id):
    return find_element_by_id(doc, pane_id)


def parse_affixes(doc):
    affixes = []
    seen_ids = set()
    for span in doc.xpath('//span[contains(@class,"talent-node-name")]'):
        source_id = (span.get("data-talent-id") or "").strip()
        if not source_id:
            continue
        kind = re.sub(r"\s+", " ", span.text_content()).strip()
        if kind not in KIND_KEYS:
            raise ValueError("未知的冥王天赋点分类：%r" % kind)
        card = span.xpath('ancestor::div[contains(@class,"border-top")][1]')
        if not card:
            raise ValueError("冥王天赋点 %s 找不到卡片容器" % source_id)
        effect_nodes = card[0].xpath('.//div[@data-source]')
        if not effect_nodes:
            raise ValueError("冥王天赋点 %s 缺少效果文本" % source_id)
        text = node_text(effect_nodes[0])
        if not text:
            raise ValueError("冥王天赋点 %s 的效果文本为空" % source_id)
        if source_id in seen_ids:
            raise ValueError("冥王天赋点 id 重复：%s" % source_id)
        seen_ids.add(source_id)
        affixes.append({
            "id": "divinity.nether-king.%s" % source_id,
            "sourceId": source_id,
            "kind": kind,
            "kindKey": KIND_KEYS[kind],
            "text": text,
        })

    counts = {}
    for affix in affixes:
        counts[affix["kindKey"]] = counts.get(affix["kindKey"], 0) + 1
    for key, expected in EXPECTED_COUNTS.items():
        if counts.get(key, 0) != expected:
            raise ValueError("分类 %s 词缀数量应为 %d，实际 %d" % (key, expected, counts.get(key, 0)))
    if len(affixes) != 116:
        raise ValueError("冥王天赋点总数应为 116，实际 %d" % len(affixes))
    return affixes


def parse_types(doc, page_html):
    pane = pane_for(doc, "冥王的神格")
    cards = []
    for col in pane.xpath('.//div[@class="col"]'):
        links = [a for a in col.xpath('.//a[@href]') if a.get("href") in TYPE_IDS]
        if not links:
            continue
        link = links[0]
        slug = link.get("href")
        img = col.xpath('.//img[@src]')
        icon_url = img[0].get("src") if img else ""
        keywords = []
        for hyperlink in col.xpath('.//e'):
            keyword = node_text(hyperlink)
            if keyword and keyword not in keywords:
                keywords.append(keyword)
        cards.append({
            "id": TYPE_IDS[slug],
            "name": node_text(link),
            "slug": slug,
            "icon": "divinity_%s.png" % TYPE_IDS[slug],
            "iconUrl": icon_url,
            "keywords": keywords,
        })

    if len(cards) != 3:
        raise ValueError("冥王的神格类型应为 3 种，实际 %d" % len(cards))

    # 从页面下方「三种冥王的神格」读取说明与放逐分支。
    sections = {}
    for heading in doc.xpath("//h3"):
        title = node_text(heading)
        if not title.startswith("冥王的神格："):
            continue
        short_name = title.split("：", 1)[1]
        description = ""
        effects = []
        sibling = heading.getnext()
        while sibling is not None and sibling.tag != "h3":
            if sibling.tag == "p" and not description:
                description = node_text(sibling)
            elif sibling.tag == "ul":
                for item in sibling.xpath("./li"):
                    label_parts = item.xpath("./text()")
                    label = re.sub(r"\s+", " ", "".join(label_parts)).strip()
                    inner = [node_text(li) for li in item.xpath("./ul/li")]
                    inner = [line for line in inner if line]
                    if not label or not inner:
                        continue
                    effects.append({
                        "name": label.strip("「」"),
                        "lines": inner,
                    })
            sibling = sibling.getnext()
        sections[short_name] = {"description": description, "effects": effects}

    for card in cards:
        short_name = card["name"].split("：", 1)[-1]
        section = sections.get(short_name)
        if section is None:
            raise ValueError("页面缺少类型说明章节：%s" % card["name"])
        card["shortName"] = short_name
        card["description"] = section["description"]
        card["effects"] = section["effects"]
        card["sourceUrl"] = BASE + card["slug"]

    # 页面标题「冥王的神格」保证不是藏在导航中的同名文本。
    if "冥王的神格 /3" not in page_html:
        raise ValueError("页面缺少「冥王的神格 /3」区块")
    return cards


def save_icon(icon_url, file_name):
    if not icon_url:
        raise ValueError("神格图标地址为空：%s" % file_name)
    from PIL import Image

    raw = fetch(icon_url, "divinity/" + file_name.replace(".png", ".webp"))
    image = Image.open(io.BytesIO(raw)).convert("RGBA")
    quantized = image.quantize(colors=256, method=Image.FASTOCTREE, dither=Image.NONE)
    os.makedirs(ASSET_DIR, exist_ok=True)
    out_path = os.path.join(ASSET_DIR, file_name)
    quantized.save(out_path, "PNG", optimize=True)
    return out_path


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--offline", action="store_true", help="仅使用 tools/.cache/equip 已下载的 html")
    args = parser.parse_args()

    page = fetch(BASE + PAGE_SLUG, PAGE_SLUG + ".html", args.offline).decode("utf-8")
    doc = html.fromstring(page)

    affixes = parse_affixes(doc)
    types = parse_types(doc, page)

    for item in types:
        save_icon(item["iconUrl"], item["icon"])

    payload = {
        "source": BASE + PAGE_SLUG,
        "fetchedAt": time.strftime("%Y-%m-%d"),
        "note": (
            "冥王的神格词缀库与三种完整神格定义：读取 tlidb「冥王 /116」的 116 条冥王天赋点"
            "（小型 20 / 中型 20 / 传奇中型 21 / 至臻 55）与「冥王的神格 /3」的审判 / 侵染 / 放逐，"
            "并保存页面下方神格说明与放逐的 10 个效果分支；每名角色最多安装 1 枚。"
        ),
        "maxEquipped": 1,
        "slotCount": 3,
        "types": types,
        "affixes": affixes,
    }

    os.makedirs(os.path.dirname(DATA_JSON), exist_ok=True)
    with open(DATA_JSON, "w", encoding="utf-8", newline="\n") as f:
        json.dump(payload, f, ensure_ascii=False, indent=1)
        f.write("\n")
    counts = {}
    for affix in affixes:
        counts[affix["kindKey"]] = counts.get(affix["kindKey"], 0) + 1
    print("写入 %s（%.1f KB）：神格 %d 种，词缀 %d 条（小型 %d / 中型 %d / 传奇中型 %d / 至臻 %d）" % (
        DATA_JSON, os.path.getsize(DATA_JSON) / 1024.0, len(types), len(affixes),
        counts.get("small", 0), counts.get("medium", 0),
        counts.get("legendary", 0), counts.get("pinnacle", 0)))
    for item in types:
        print("  图标 %s → %s" % (item["id"], item["icon"]))


if __name__ == "__main__":
    main()
