#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
从 tlidb.com 抓取《火炬之光：无限》契灵（Pactspirit）数据，产出：
  src/TorchlightBuild.Core/Data/pactspirits.json
  src/TorchlightBuild.App/Assets/Pactspirits/*.png

数据来源：
  - https://tlidb.com/cn/Pactspirit （列表页；Pactspirit /183）
  - 列表页内各战斗契灵详情页（用于补齐「进攻强化」与「提前解锁契约点」字段）
  - 帮助手册：Plactsperit / Drop_Pactspirit / Regular_Pactspirit_Setting / Pact_Point / Pactspirit_Rally

约定：
  - 掉落契灵只作为数据录入（isBattle=false），不要求详情页。
  - 契灵图标原图为 232×384（2x 的 116×192 资产）；输出保持 116:192 原比例，
    不做强制正方形 resize（由 Pillow 等比缩放到最大 116×192）。
  - 契约点：稀有「提前解锁1个契约点」、传奇「提前解锁2个契约点」；
    魔法契灵没有该字段。

用法：
  python tools/fetch_tlidb_pactspirits.py            # 优先读缓存，缺页则联网抓取
  python tools/fetch_tlidb_pactspirits.py --offline  # 仅使用 tools/.cache/equip 里已下载的页面 / 图片
"""
import argparse
import html as html_mod
import io
import json
import os
import re
import time

from lxml import html
from PIL import Image

from fetch_tlidb_equipment_affixes import fetch

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DATA_JSON = os.path.join(ROOT, "src", "TorchlightBuild.Core", "Data", "pactspirits.json")
ASSET_DIR = os.path.join(ROOT, "src", "TorchlightBuild.App", "Assets", "Pactspirits")
BASE = "https://tlidb.com/cn/"
PAGE_SLUG = "Pactspirit"

EXPECTED_TOTAL = 183
EXPECTED_BATTLE = 114
EXPECTED_DROP = 69

CATEGORY_KEYS = {
    "攻击": "attack",
    "法术": "spell",
    "召唤": "summon",
    "生存": "survival",
    "持续": "duration",
    "火焰": "fire",
    "冰冷": "cold",
    "闪电": "lightning",
    "腐蚀": "erosion",
    "灵药": "elixir",
    "掉落": "drop",
}
RARITY_KEYS = {
    "魔法": "magic",
    "稀有": "rare",
    "传奇": "legendary",
}
BATTLE_CATEGORIES = [category for category in CATEGORY_KEYS if category != "掉落"]
BATTLE_RARITIES = ["魔法", "稀有", "传奇"]

NOTE = (
    "契灵（Pactspirit）数据：读取 tlidb「契灵 /183」列表与战斗契灵详情页；"
    "共 183 条 = 114 条战斗契灵（攻击 39 / 法术 18 / 召唤 15 / 生存 15 / 持续 12 / "
    "火冰电腐蚀各 3 / 灵药 3）+ 69 条掉落契灵。"
    "掉落契灵只做数据录入，不参与契灵 / 契约板配置。"
    "每名角色可同时结契 3 个战斗契灵与 3 个掉落契灵；"
    "稀有契灵提前解锁 1 个契约点，传奇契灵提前解锁 2 个契约点。"
)


def normalize(text):
    return " ".join((text or "").replace("\xa0", " ").split())


def text_lines(node):
    """把 HTML 片段转成保留 <br> 换行的行列表。"""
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


def join_lines(node):
    return "\n".join(text_lines(node))


def image_file_name(url):
    name = url.rsplit("/", 1)[-1].rsplit("?", 1)[0]
    name = re.sub(r"\.(webp|png|jpg|jpeg)$", "", name, flags=re.I)
    return name + ".png"


def save_png(raw, out_path, max_width, max_height):
    """等比缩放到最大边框内并量化 PNG；不强制压成正方形。"""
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


def find_primary_root(doc):
    panes = doc.xpath('//div[@id="契灵"]')
    if not panes:
        raise ValueError("Pactspirit 页面缺少「契灵」主面板")
    return panes[0]


def parse_list(doc, offline):
    pane = find_primary_root(doc)
    items = []
    for col in pane.xpath('.//div[@class="col"]'):
        anchor = col.xpath('.//div[contains(@class,"flex-grow-1")]/a[@href]')
        img = col.xpath('.//img/@src')
        if not img:
            continue
        type_texts = col.xpath('.//div[contains(@class,"flex-grow-1")]/div')
        if not type_texts:
            continue
        type_line = normalize(type_texts[0].text_content())
        tokens = type_line.split()
        if len(tokens) != 2 or tokens[0] not in CATEGORY_KEYS or tokens[1] not in RARITY_KEYS:
            raise ValueError("契灵列表类型行无法解析：" + type_line)
        category, rarity = tokens
        modifiers = [join_lines(m) for m in col.xpath('.//div[@class="modifier"]')]

        slug = anchor[0].get("href") if anchor else ""
        name = normalize(anchor[0].text_content()) if anchor else ""
        unnamed = not name
        if unnamed:
            # 列表页有两张没有 <a> 的掉落契灵卡，保留为未命名数据；
            # 用图标文件名作为稳定 id，避免凭空猜测名称。
            icon_stem = image_file_name(img[0])[:-4]
            slug = "unnamed-" + icon_stem
            name = "未命名掉落契灵（%s）" % rarity
        else:
            slug = slug.strip()

        items.append(
            {
                "id": slug,
                "slug": slug,
                "name": name,
                "category": category,
                "categoryKey": CATEGORY_KEYS[category],
                "rarity": rarity,
                "rarityKey": RARITY_KEYS[rarity],
                "isBattle": category != "掉落",
                "isDropOnly": category == "掉落",
                "isUnnamed": unnamed,
                "icon": image_file_name(img[0]),
                "iconUrl": img[0],
                "overview": normalize(type_texts[1].text_content()) if len(type_texts) > 1 else "",
                "listAscensionRewards": modifiers,
                "sourceUrl": (BASE + slug) if anchor else "",
            }
        )
    return items


def parse_detail(raw_for_html):
    doc = html.document_fromstring(raw_for_html)
    cards = doc.xpath('//div[contains(@class,"popupItem")]')
    if not cards:
        raise ValueError("契灵详情页缺少 popupItem 卡片")
    card = cards[0]
    des = card.xpath('.//div[@data-src="des_effect"]')
    point = card.xpath('.//div[@data-src="point"]')
    contract_text = normalize(point[0].text_content()) if point else ""
    advance = 0
    m = re.search(r"提前解锁\s*(\d+)\s*个契约点", contract_text)
    if m:
        advance = int(m.group(1))

    enhancement_name = ""
    enhancement_modifiers = []
    rings = card.xpath('.//div[contains(@class,"ring")]')
    if rings:
        section = rings[0].getparent()
        title = section.xpath('./div[1]')
        if title:
            enhancement_name = normalize(title[0].text_content())
        enhancement_modifiers = [join_lines(m) for m in section.xpath('./div[contains(@class,"modifier")]')]

    ascension_rewards = []
    headers = card.xpath('.//div[normalize-space(text())="升阶奖励"]')
    if headers:
        sibling = headers[0].getnext()
        if sibling is not None:
            ascension_rewards = [join_lines(m) for m in sibling.xpath('.//div[contains(@class,"modifier")]')]

    # 「进攻强化」图标：tlidb 用 data-id / data-level 标记契约技能；保存为数据字段以便后续扩展。
    enhancement_icon = ""
    enhancement_id = 0
    enhancement_level = 0
    icon_nodes = card.xpath('.//img[@data-id]')
    if icon_nodes:
        enhancement_icon = icon_nodes[0].get("src") or ""
        try:
            enhancement_id = int(icon_nodes[0].get("data-id") or 0)
        except ValueError:
            enhancement_id = 0
        try:
            enhancement_level = int(icon_nodes[0].get("data-level") or 0)
        except ValueError:
            enhancement_level = 0

    return {
        "overview": normalize(des[0].text_content()) if des else "",
        "contractPointText": contract_text,
        "advanceUnlockPoints": advance,
        "enhancementName": enhancement_name,
        "enhancementModifiers": enhancement_modifiers,
        "ascensionRewards": ascension_rewards,
        "enhancementIconUrl": enhancement_icon,
        "enhancementId": enhancement_id,
        "enhancementLevel": enhancement_level,
    }


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--offline", action="store_true", help="仅使用 tools/.cache/equip 中的缓存")
    parser.add_argument("--no-images", action="store_true", help="不下载图片，仅生成 JSON")
    args = parser.parse_args()

    page = fetch(BASE + PAGE_SLUG, PAGE_SLUG + ".html", offline=args.offline)
    doc = html.document_fromstring(page)
    items = parse_list(doc, args.offline)

    if len(items) != EXPECTED_TOTAL:
        raise ValueError("契灵数量异常：%d（期望 %d）" % (len(items), EXPECTED_TOTAL))
    if sum(1 for i in items if i["isBattle"]) != EXPECTED_BATTLE:
        raise ValueError("战斗契灵数量异常：%d（期望 %d）" % (sum(1 for i in items if i["isBattle"]), EXPECTED_BATTLE))
    if sum(1 for i in items if i["isDropOnly"]) != EXPECTED_DROP:
        raise ValueError("掉落契灵数量异常：%d（期望 %d）" % (sum(1 for i in items if i["isDropOnly"]), EXPECTED_DROP))

    for item in items:
        if item["isBattle"]:
            if not item["sourceUrl"]:
                raise ValueError("战斗契灵缺少详情页：" + item["id"])
            detail_html = fetch(item["sourceUrl"], "Pactspirit/" + item["id"] + ".html", offline=args.offline)
            detail = parse_detail(detail_html)
            if detail["overview"]:
                item["overview"] = detail["overview"]
            item.update({
                "contractPointText": detail["contractPointText"],
                "advanceUnlockPoints": detail["advanceUnlockPoints"],
                "enhancementName": detail["enhancementName"],
                "enhancementModifiers": detail["enhancementModifiers"],
                "ascensionRewards": detail["ascensionRewards"],
                "enhancementIconUrl": detail["enhancementIconUrl"],
                "enhancementId": detail["enhancementId"],
                "enhancementLevel": detail["enhancementLevel"],
            })
            if not item["ascensionRewards"]:
                item["ascensionRewards"] = item.get("listAscensionRewards", [])
        else:
            item.update({
                "contractPointText": "",
                "advanceUnlockPoints": 0,
                "enhancementName": "",
                "enhancementModifiers": [],
                "ascensionRewards": item.get("listAscensionRewards", []),
                "enhancementIconUrl": "",
                "enhancementId": 0,
                "enhancementLevel": 0,
            })

        item.pop("listAscensionRewards", None)

        if not args.no_images:
            try:
                icon_raw = fetch(item["iconUrl"], "Pactspirit/img/" + item["icon"].replace(".png", ".webp"), offline=args.offline)
                save_png(icon_raw, os.path.join(ASSET_DIR, item["icon"]), 116, 192)
            except Exception as ex:
                # 个别 CDN 图标会返回 403；保留数据并允许界面显示占位，不阻塞整批导入。
                item["iconMissing"] = True
                print("  [warn] 契灵图标不可用 %s: %s" % (item["name"], ex))
                item["icon"] = ""

    payload = {
        "source": BASE + PAGE_SLUG,
        "fetchedAt": time.strftime("%Y-%m-%d"),
        "note": NOTE,
        "maxBattleSlots": 3,
        "maxDropSlots": 3,
        "rules": [
            "战斗契灵与掉落契灵各可同时结契 3 个；掉落契灵只作为数据录入。",
            "契灵概述 / 进攻强化 / 升阶奖励为契灵原始属性；稀有与传奇契灵分别提前解锁 1 / 2 个契约点。",
            "战斗契灵可在「战斗契灵」页签选择，并用于手动规划战斗契约板；契约板节点由用户手动录入。",
            "安装命运后，被安装契灵的原始属性值与契约点加成都将被抵消（详见后续命运数据与页面提示）。",
        ],
        "pactspirits": items,
    }
    os.makedirs(os.path.dirname(DATA_JSON), exist_ok=True)
    with open(DATA_JSON, "w", encoding="utf-8", newline="\n") as f:
        json.dump(payload, f, ensure_ascii=False, indent=1)
        f.write("\n")

    print(
        "契灵 %d（战斗 %d / 掉落 %d），图标 %d 张 → %s"
        % (
            len(items),
            sum(1 for i in items if i["isBattle"]),
            sum(1 for i in items if i["isDropOnly"]),
            0 if args.no_images else len({i["icon"] for i in items}),
            DATA_JSON,
        )
    )


if __name__ == "__main__":
    main()
