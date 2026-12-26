#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
从 tlidb.com 各装备类型详情页的第一个页签（与类型同名的页签，如「爪」）抓取具体装备基底，产出：
  src/TorchlightBuild.Core/Data/equipment_bases.json —— 具体装备基底库（含固有词条）

与第 11 节装备类型库（38 种类型，如「爪」）的区别：
  - 第 11 节收录的是 Craft 页「基础词缀」（可打造的基础词条池，共 785 条）；
  - 本脚本收录的是装备类型详情页首个页签里的具体普通装备基底（如 猎龙者利爪、寂夜破空之爪，共 627 个），
    每个基底自带固定固有词条（武器如 物理伤害 / 暴击值 / 攻击速度，防具如 该装备护甲值 等）与需求等级。

用法：
  python tools/fetch_tlidb_equipment_bases.py            # 优先读缓存，缺页则联网抓取
  python tools/fetch_tlidb_equipment_bases.py --offline  # 仅使用 tools/.cache/equip/<slug>.html
"""
import argparse
import datetime
import html as html_mod
import json
import os
import re

from fetch_tlidb_equipments import CATEGORIES
from fetch_tlidb_equipment_affixes import fetch, pane_html, plain_text, parse_ranges

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CACHE_DIR = os.path.join(ROOT, "tools", ".cache", "equip")
DATA_JSON = os.path.join(ROOT, "src", "TorchlightBuild.Core", "Data", "equipment_bases.json")
BASE_URL = "https://tlidb.com/cn/"

LINK_RE = re.compile(r'<a data-hover="[^"]*ItemBase_hover[^"]*" href="([^"]+)">([^<]+)</a>')
REQ_RE = re.compile(r"<div>需求等级 (\d+)</div>")
MOD_DIV_RE = re.compile(r'<div><span data-modifier-id="(\d+)">(.*?)</span></div>', re.S)
IMG_RE = re.compile(r'<img src="([^"]+)"')


def build_json(offline=False):
    bases = []
    used_ids = set()
    for cat_name, items in CATEGORIES:
        for type_id, type_cn, type_en in items:
            slug = type_en.replace(" ", "_")
            cache_name = slug + ".html"
            raw = fetch(BASE_URL + slug, cache_name, offline=offline)
            page = raw.decode("utf-8")
            pane = pane_html(page, type_cn)
            cols = pane.split('<div class="col">')[1:]
            count_for_type = 0
            for col in cols:
                m = LINK_RE.search(col)
                if not m:
                    continue
                href = m.group(1).strip()
                name = html_mod.unescape(m.group(2)).strip()
                req_match = REQ_RE.search(col)
                required_level = int(req_match.group(1)) if req_match else 0
                img_match = IMG_RE.search(col)
                icon_url = img_match.group(1) if img_match else ""

                inherent = []
                for mod_m in MOD_DIV_RE.finditer(col):
                    modifier_id, inner = mod_m.group(1), mod_m.group(2)
                    text = "\n".join(plain_text(inner))
                    if not text:
                        continue
                    inherent.append({
                        "modifierId": modifier_id,
                        "text": text,
                        "ranges": parse_ranges(inner, modifier_id),
                    })

                base_id = re.sub(r"[^a-z0-9]+", "-", href.lower()).strip("-")
                if base_id in used_ids:
                    base_id = "%s-%d" % (base_id, required_level)
                suffix = 2
                candidate = base_id
                while candidate in used_ids:
                    candidate = "%s-%d" % (base_id, suffix)
                    suffix += 1
                used_ids.add(candidate)

                bases.append({
                    "id": candidate,
                    "name": name,
                    "slug": href,
                    "typeId": type_id,
                    "typeName": type_cn,
                    "category": cat_name,
                    "requiredLevel": required_level,
                    "iconUrl": icon_url,
                    "inherentAffixes": inherent,
                })
                count_for_type += 1
            if count_for_type == 0:
                raise RuntimeError("类型页 %s（%s）未解析到任何具体基底" % (type_cn, slug))

    payload = {
        "source": "https://tlidb.com/cn/ 38 个装备类型详情页的同名普通装备页签",
        "fetchedAt": datetime.date.today().isoformat(),
        "note": "具体装备基底（如 寂夜破空之爪、猎龙者利爪）及其固有词条（基础点伤、攻击速度、基础暴击值、护甲值等）与需求等级",
        "count": len(bases),
        "bases": bases,
    }
    with open(DATA_JSON, "w", encoding="utf-8") as f:
        json.dump(payload, f, ensure_ascii=False, indent=2)
    return payload


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--offline", action="store_true", help="只使用本地缓存 HTML")
    args = parser.parse_args()
    payload = build_json(offline=args.offline)
    print("写入 %s，共 %d 个具体装备基底" % (DATA_JSON, payload["count"]))


if __name__ == "__main__":
    main()
