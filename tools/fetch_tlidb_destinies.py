#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
从 tlidb.com 抓取《火炬之光：无限》命运（Destiny）数据，产出：
  src/TorchlightBuild.Core/Data/destinies.json
  src/TorchlightBuild.App/Assets/Destinies/*.png

数据来源：
  - https://tlidb.com/cn/Destiny （命运 /193）
  - 帮助手册：Destiny_Type（小型 9 / 中型 4 / 天命 5 等）、Undetermined_Fate
  - 各命运详情页用于核对「安装后替换... / 移除时...」说明。

内容：
  - 小型宿命 51、中型宿命 42、天命 46、双生天命 53、未定宿命 1，共 193 条。
  - 命运图标原图为 256×256（2x 的 128×128 资产），输出保持原始比例 128×128。

用法：
  python tools/fetch_tlidb_destinies.py            # 优先读缓存，缺页则联网抓取
  python tools/fetch_tlidb_destinies.py --offline  # 仅使用 tools/.cache/equip 里已下载的页面 / 图片
"""
import argparse
import io
import json
import os
import re
import time

from lxml import html
from PIL import Image

from fetch_tlidb_equipment_affixes import fetch

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DATA_JSON = os.path.join(ROOT, "src", "TorchlightBuild.Core", "Data", "destinies.json")
ASSET_DIR = os.path.join(ROOT, "src", "TorchlightBuild.App", "Assets", "Destinies")
BASE = "https://tlidb.com/cn/"
PAGE_SLUG = "Destiny"
HELP_TYPE_SLUG = "Destiny_Type"
HELP_UNDETERMINED_SLUG = "Undetermined_Fate"

EXPECTED = {
    "small": 51,
    "medium": 42,
    "kismet": 46,
    "dualKismet": 53,
    "undetermined": 1,
}
EXPECTED_TOTAL = sum(EXPECTED.values())

MAX_SMALL = 9
MAX_MEDIUM = 4
MAX_UNDETERMINED = 3
MAX_EXTRA_FATE_SLOTS = 5
MAX_EXTRA_MEDIUM_FATES = 3

NOTE = (
    "命运（Destiny）数据：读取 tlidb「命运 /193」列表与帮助手册 Destiny_Type / Undetermined_Fate。"
    "共 193 条 = 小型宿命 51 + 中型宿命 42 + 天命 46 + 双生天命 53 + 未定宿命 1。"
    "安装资格上限：小型宿命 9、中型宿命 4（天命 / 双生天命均为中型命运，计入中型资格）；"
    "未定宿命为独立特殊槽位，每个战斗契灵 1 个（共 3 个），固定预留 5 个额外命运槽位。"
    "小型宿命只能替换内环节点；中型命运（含天命 / 双生天命）只能替换中环节点；外环节点永久生效不可替换。"
    "双生天命需要同时安装两个相同条目才会激活（每种仅生效一次）。"
    "未定宿命扩展槽位最多 5 个（最多 3 个中型命运 + 其余小型命运），不占用小型 / 中型安装资格。"
)

CATEGORY_LABELS = {
    "small": "小型宿命",
    "medium": "中型宿命",
    "kismet": "天命",
    "dualKismet": "双生天命",
    "undetermined": "未定宿命",
}


def normalize(text):
    return " ".join((text or "").replace("\xa0", " ").split())


def text_lines(node):
    parts = []

    def walk(element):
        if element.tag == "br":
            parts.append("\n")
        if element.text:
            parts.append(element.text)
        for child in element:
            walk(child)
            if child.tail:
                parts.append(child.tail)

    walk(node)
    raw = "".join(parts).replace("\xa0", " ")
    lines = [normalize(line) for line in raw.split("\n")]
    return [line for line in lines if line]


def image_file_name(url):
    name = url.rsplit("/", 1)[-1].rsplit("?", 1)[0]
    name = re.sub(r"\.(webp|png|jpg|jpeg)$", "", name, flags=re.I)
    return name + ".png"


def save_png(raw, out_path, max_width=128, max_height=128):
    """等比缩放到最大边框内并量化 PNG，不强制压成正方形。"""
    im = Image.open(io.BytesIO(raw)).convert("RGBA")
    if im.size != (max_width, max_height):
        scale = min(max_width / im.width, max_height / im.height)
        im = im.resize(
            (max(1, round(im.width * scale)), max(1, round(im.height * scale))),
            Image.LANCZOS,
        )
    quantized = im.quantize(colors=256, method=Image.FASTOCTREE, dither=Image.NONE)
    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    quantized.save(out_path, "PNG", optimize=True)


def classify(name):
    if name.startswith("双生天命"):
        return "dualKismet"
    if name.startswith("天命"):
        return "kismet"
    if name.startswith("小型宿命"):
        return "small"
    if name.startswith("中型宿命"):
        return "medium"
    if name.startswith("未定宿命"):
        return "undetermined"
    raise ValueError("无法识别命运类别：" + name)


def parse_list(doc):
    panes = doc.xpath('//div[@id="命运"]')
    if not panes:
        raise ValueError("Destiny 页面缺少「命运」主面板")
    pane = panes[0]
    items = []
    for col in pane.xpath('.//div[@class="col"]'):
        anchor = col.xpath('.//div[contains(@class,"flex-grow-1")]/a[@href]')
        img = col.xpath('.//img/@src')
        if not anchor or not img:
            raise ValueError("命运列表条目缺少名称或图标")
        name = normalize(anchor[0].text_content())
        slug = (anchor[0].get("href") or "").strip()
        category_key = classify(name)

        # flex-grow-1 的子节点：a + 效果 div + hr + 空 div + ... + 说明 div。
        flex = col.xpath('.//div[contains(@class,"flex-grow-1")]')[0]
        children = list(flex)
        anchor_index = children.index(anchor[0])
        after = children[anchor_index + 1:]

        hr_index = next((i for i, child in enumerate(after) if child.tag == "hr"), None)
        effect_lines = []
        footer_lines = []
        if hr_index is None:
            # 未定宿命：没有 <hr>，其后 div 中的说明就是效果文本。
            for child in after:
                if child.tag == "div":
                    effect_lines.extend(text_lines(child))
        else:
            for child in after[:hr_index]:
                if child.tag == "div":
                    effect_lines.extend(text_lines(child))
            for child in after[hr_index + 1:]:
                if child.tag == "div":
                    footer_lines.extend(text_lines(child))

        if category_key == "undetermined" and not footer_lines:
            footer_lines = []

        items.append(
            {
                "id": slug,
                "slug": slug,
                "name": name,
                "category": CATEGORY_LABELS[category_key],
                "categoryKey": category_key,
                "effectLines": effect_lines,
                "effectText": "\n".join(effect_lines),
                "footer": "\n".join(footer_lines),
                "icon": image_file_name(img[0]),
                "iconUrl": img[0],
                "sourceUrl": BASE + slug,
            }
        )
    return items


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--offline", action="store_true", help="仅使用 tools/.cache/equip 中的缓存")
    parser.add_argument("--no-images", action="store_true", help="不下载图片，仅生成 JSON")
    args = parser.parse_args()

    page = fetch(BASE + PAGE_SLUG, PAGE_SLUG + ".html", offline=args.offline)
    doc = html.document_fromstring(page)
    items = parse_list(doc)

    if len(items) != EXPECTED_TOTAL:
        raise ValueError("命运数量异常：%d（期望 %d）" % (len(items), EXPECTED_TOTAL))
    counts = {key: sum(1 for item in items if item["categoryKey"] == key) for key in EXPECTED}
    if counts != EXPECTED:
        raise ValueError("命运分类数量异常：%r（期望 %r）" % (counts, EXPECTED))

    if not args.no_images:
        for item in items:
            try:
                raw = fetch(
                    item["iconUrl"],
                    "Destiny/img/" + item["icon"].replace(".png", ".webp"),
                    offline=args.offline,
                )
                save_png(raw, os.path.join(ASSET_DIR, item["icon"]))
            except Exception as ex:
                # 个别 CDN 图标可能 403；保留数据，界面使用占位，不阻塞整批导入。
                print("  [warn] 命运图标不可用：%s: %s" % (item["name"], ex))
                item["iconMissing"] = True
                item["icon"] = ""

    # 帮助手册原文（有缓存则用于校验；缺失时仍保留本脚本已知规则）。
    help_texts = []
    for slug, cache_name in [
        (HELP_TYPE_SLUG, "Destiny_help_type.html"),
        (HELP_UNDETERMINED_SLUG, "Destiny_help_undetermined.html"),
    ]:
        try:
            raw = fetch(BASE + slug, cache_name, offline=args.offline)
            help_doc = html.document_fromstring(raw)
            card = help_doc.xpath('//div[contains(@class,"card-body")]')
            if card:
                help_texts.append(normalize(card[0].text_content()))
        except Exception as ex:
            print("  [warn] 命运帮助手册未读取：%s: %s" % (slug, ex))

    payload = {
        "source": BASE + PAGE_SLUG,
        "helpSource": BASE + HELP_TYPE_SLUG,
        "fetchedAt": time.strftime("%Y-%m-%d"),
        "note": NOTE,
        "maxSmall": MAX_SMALL,
        "maxMedium": MAX_MEDIUM,
        "maxUndetermined": MAX_UNDETERMINED,
        "maxExtraFateSlots": MAX_EXTRA_FATE_SLOTS,
        "maxExtraMediumFates": MAX_EXTRA_MEDIUM_FATES,
        "rules": [
            "小型宿命：只能替换内环节点，或安装在符合条件的未定宿命扩展槽位中；安装资格上限 9。",
            "中型宿命：只能替换中环节点，或安装到符合条件的未定宿命扩展槽位中；安装资格上限 4。",
            "天命与双生天命都属于中型宿命：只能替换中环节点或安装在未定宿命扩展槽位中；占用中型安装资格。",
            "双生天命需要同时安装两个相同条目才会激活；每种双生天命仅可生效一次。",
            "未定宿命：安装在每个战斗契灵独有的未定宿命槽位（共 3 个），替换该槽位原本效果并固定预留 5 个额外命运槽位；5 个槽位中最多 3 个可安装中型命运（含天命 / 双生天命），其余可安装小型命运。",
            "未定宿命扩展槽位上的命运不占用小型 / 中型安装资格。",
            "安装命运只替换对应内环节点（小型）或中环节点（中型）原本效果；外环节点永久生效，契灵基础属性、其他节点与背景效果不受影响。",
        ],
        "helpTexts": help_texts,
        "destinies": items,
    }
    os.makedirs(os.path.dirname(DATA_JSON), exist_ok=True)
    with open(DATA_JSON, "w", encoding="utf-8", newline="\n") as f:
        json.dump(payload, f, ensure_ascii=False, indent=1)
        f.write("\n")

    print(
        "命运 %d（小型 %d / 中型 %d / 天命 %d / 双生天命 %d / 未定 %d），图标 %d 张 → %s"
        % (
            len(items),
            counts["small"],
            counts["medium"],
            counts["kismet"],
            counts["dualKismet"],
            counts["undetermined"],
            0 if args.no_images else len({item["icon"] for item in items if item["icon"]}),
            DATA_JSON,
        )
    )


if __name__ == "__main__":
    main()
