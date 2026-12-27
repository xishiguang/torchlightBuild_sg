#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
从 tlidb.com 抓取《火炬之光：无限》「追忆复苏」数据，产出：
  src/TorchlightBuild.Core/Data/memory_revival.json

数据来源：
  - https://tlidb.com/cn/Memory_Revival
    「追忆复苏 Affix /83」表格 +「追忆复苏」标签页 +「追忆复苏 - 帮助手册」标签页

内容：
  - 83 条追忆复苏词缀 = 复苏词缀 36 条 + 特殊随机词缀 47 条；
  - 每条含 modifier-id、tier（T0~T3，特殊随机词缀为 T0）、来源、类型、逐行原文；
  - 完整收录新月 / 弦月 / 满月复苏与盈亏 / 曜升 / 初生 / 月相、角色最多安装一枚已复苏英雄追忆等帮助手册规则。

注意：追忆复苏词条虽与英雄特性相关，但实际绑定「已装备的英雄追忆」，
不属于可直接获得的属性；属性来源判定与可直接获得属性汇总时不得将其计为
特性直接提供的属性。

用法：
  python tools/fetch_tlidb_memory_revival.py            # 优先读缓存，缺页则联网抓取
  python tools/fetch_tlidb_memory_revival.py --offline  # 仅使用 tools/.cache/memory_revival.html
"""
import argparse
import datetime
import html as html_mod
import json
import os
import re

from fetch_tlidb_equipment_affixes import BASE, fetch

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DATA_JSON = os.path.join(ROOT, "src", "TorchlightBuild.Core", "Data", "memory_revival.json")
PAGE_SLUG = "Memory_Revival"
CACHE_NAME = "memory_revival.html"
SOURCE_URL = BASE + "cn/" + PAGE_SLUG

NOTE = (
    "追忆复苏（Memory_Revival）数据：读取 tlidb「追忆复苏 Affix /83」表格与「追忆复苏」「追忆复苏 - 帮助手册」标签页。"
    "共 83 条 = 复苏词缀 36 条 + 特殊随机词缀 47 条。"
    "追忆复苏词条实际绑定已装备的英雄追忆，不属于可直接获得的属性；"
    "三个英雄追忆（本源/守己/奋进）中仅一件可以装上带复苏词缀的英雄追忆，且最多只生效一条；"
    "「基础特性新增基础特性槽位」相关规则适用于所有英雄的基础特性，"
    "当常规三个追忆（本源/守己/奋进）带有该复苏词缀时显示基础特性槽位，三个都没有时不显示。"
)


def clean_lines(text, block_breaks=False):
    text = re.sub(r"<br\s*/?>", "\n", text)
    if block_breaks:
        text = re.sub(r"</(div|li|p|h\d|tr)>", "\n", text)
    text = re.sub(r"<[^>]+>", "", text)
    text = html_mod.unescape(text).replace("\u00a0", " ")
    return [re.sub(r"\s+", " ", ln).strip() for ln in text.split("\n") if ln.strip()]


def parse_page(raw):
    page = raw.decode("utf-8", errors="replace")
    start = page.find('<div id="追忆复苏Affix"')
    if start < 0:
        raise RuntimeError("未找到「追忆复苏 Affix」表格页签")
    end = page.find('<div id="追忆复苏"', start)
    section = page[start:end if end > start else len(page)]

    affixes = []
    for tr in re.findall(r"<tr>([\s\S]*?)</tr>", section)[1:]:
        tds = re.findall(r"<td[^>]*>([\s\S]*?)</td>", tr)
        if len(tds) < 3:
            continue
        effect = tds[0]
        mid = re.search(r'data-modifier-id="(\d+)"', effect)
        tier = re.search(r'class="tier tier(\d+)"', effect)
        src_lines = clean_lines(tds[1])
        type_lines = clean_lines(tds[2])
        affixes.append({
            "id": mid.group(1) if mid else None,
            "tier": int(tier.group(1)) if tier else None,
            "type": type_lines[0] if type_lines else "",
            "source": src_lines[0] if src_lines else "",
            "lines": clean_lines(effect),
        })
    if len(affixes) != 83:
        raise RuntimeError("预期 83 条复苏词缀，实际解析 %d 条" % len(affixes))

    help_texts = []
    for pane_id in ("追忆复苏", "追忆复苏-帮助手册"):
        p = page.find('<div id="%s"' % pane_id)
        if p < 0:
            continue
        nxt = min([x for x in (page.find('<div id="', p + 20), page.find("Sites", p)) if x > 0] or [len(page)])
        help_texts.append({"title": pane_id, "lines": clean_lines(page[p:nxt], block_breaks=True)})

    return affixes, help_texts


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--offline", action="store_true", help="仅使用缓存页面")
    args = ap.parse_args()

    raw = fetch(SOURCE_URL, CACHE_NAME, offline=args.offline)
    affixes, help_texts = parse_page(raw)
    revival = [a for a in affixes if a["type"] == "复苏词缀"]
    special = [a for a in affixes if a["type"] == "特殊随机词缀"]

    data = {
        "source": SOURCE_URL,
        "fetchedAt": datetime.date.today().isoformat(),
        "note": NOTE,
        "counts": {
            "total": len(affixes),
            "revivalAffixes": len(revival),
            "specialRandomAffixes": len(special),
        },
        "helpTexts": help_texts,
        "affixes": affixes,
    }
    with open(DATA_JSON, "w", encoding="utf-8") as f:
        json.dump(data, f, ensure_ascii=False, indent=1)
    print("已写入 %s：共 %d 条（复苏词缀 %d / 特殊随机词缀 %d）" %
          (DATA_JSON, len(affixes), len(revival), len(special)))


if __name__ == "__main__":
    main()
