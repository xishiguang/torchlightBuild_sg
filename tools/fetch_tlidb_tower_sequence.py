#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
从 tlidb.com 抓取《火炬之光：无限》高塔序列（Tower Sequence）数据，产出武器高塔序列词缀库：
  src/TorchlightBuild.Core/Data/tower_sequence_affixes.json —— 24 条序列（中阶 10 + 高阶 14）、111 条序列词缀

用法：
  python tools/fetch_tlidb_tower_sequence.py            # 抓取（带缓存 tools/.cache/TOWER_Sequence.html）
  python tools/fetch_tlidb_tower_sequence.py --offline  # 不联网，仅用缓存 html 重新解析

数据来源：
  - https://tlidb.com/cn/TOWER_Sequence 「高塔序列」页签的表格：列 = 词缀效果 / 来源 / 类型
    - 词缀效果：带 data-modifier-id 与 tier 档位（tier1 = 中阶序列 / tier0 = 高阶序列）
    - 来源：适用武器类型（逗号分隔，如「爪, 手杖, 单手锤, …」「力量盾牌, 敏捷盾牌, 智慧盾牌」）
    - 类型：序列（芯片颜色组合），如「中阶序列 1|2|6」（3 枚芯片）/「高阶序列 1|1|1|5」（4 枚芯片）；data-chip = 颜色组合
  - 页面规则：高塔序列可为非传奇武器（包括盾牌）研发，序列是一种特殊词缀、不替换原有的基础词缀；
    基础研发选 3 枚芯片 → 中阶序列，深度研发选 4 枚芯片 → 高阶序列；芯片颜色（顺序不限）与目标序列一致即研发成功；
    每件武器仅可研发一条序列。

规则摘要（与 AGENTS.md 第 13 节一致）：
  - 一个序列 = 一组芯片颜色（顺序不限）+ 该序列在各武器类型上的词缀（同一序列在不同武器类型上效果不同）。
  - 序列 id = {mid|high}-{芯片颜色用 - 连接}，如 mid-1-2-6、high-1-1-1-5；序列名 = 页面「类型」列文本（如「中阶序列 1|2|6」）。
  - 词缀 id = tower-sequence.{序列 id}.{modifierId}；保留：template（数值替换为 # 的文本模板）、text（纯文本，多行 \\n）、
    sources（适用武器类型，保持页面顺序）。
  - 页面行按「适用武器组」排列（同一序列的词缀分散在各武器组里）：脚本按序列归并，序列顺序 = 页面上首次出现的顺序，
    序列内词缀保持页面顺序。
"""
import argparse
import html as html_mod
import json
import os
import re
import subprocess
import time

from fetch_tlidb_equipments import CATEGORIES

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CACHE_DIR = os.path.join(ROOT, "tools", ".cache")
DATA_JSON = os.path.join(ROOT, "src", "TorchlightBuild.Core", "Data", "tower_sequence_affixes.json")

BASE = "https://tlidb.com/cn/"
SOURCE_URL = "https://tlidb.com/cn/TOWER_Sequence"
CACHE_NAME = "TOWER_Sequence.html"
UA = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0 Safari/537.36"

PANE_ID = "高塔序列"

# tier class → (等阶名, 序列 id 前缀, 芯片数量)
KIND_BY_TIER = {
    "tier1": ("中阶序列", "mid", 3),
    "tier0": ("高阶序列", "high", 4),
}

TEXT_MOD_RE = re.compile(r'<span class="text-mod">(.*?)</span>(%?)', re.S)
TIER_CLASS_RE = re.compile(r'<span class="tier (tier\d)"></span>')
MODIFIER_ID_RE = re.compile(r'data-modifier-id="([^"]+)"')
CHIP_RE = re.compile(r'data-chip="([^"]+)"')


def fetch(url, cache_name, offline=False):
    """带磁盘缓存与退避重试的下载；使用 curl（--compressed），失败抛异常。"""
    path = os.path.join(CACHE_DIR, cache_name)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    if os.path.exists(path) and os.path.getsize(path) > 0:
        return open(path, "rb").read()
    if offline:
        raise RuntimeError("离线模式缺少缓存：" + cache_name)
    last = None
    for attempt in range(5):
        r = subprocess.run(
            ["curl", "-sSL", "--compressed", "--max-time", "60", "-A", UA, "-e", BASE,
             "-o", path, "-w", "%{http_code}", url],
            capture_output=True, text=True,
        )
        code = r.stdout.strip()
        if r.returncode == 0 and code == "200" and os.path.exists(path) and os.path.getsize(path) > 0:
            return open(path, "rb").read()
        last = RuntimeError("下载失败 %s -> HTTP %s %s" % (url, code, r.stderr.strip()))
        if os.path.exists(path):
            os.remove(path)
        if code in ("403", "404"):
            break
        time.sleep(2.0 * (attempt + 1))
    raise last


def pane_html(page_html, pane_id):
    """取指定 tab-pane 的 HTML（从该页签到下一个 tab-pane 之前）。"""
    m = re.search(r'<div id="' + re.escape(pane_id) + r'" class="tab-pane[^"]*">', page_html)
    if not m:
        raise ValueError("页面缺少页签：%s" % pane_id)
    nxt = re.search(r'<div id="[^"]+" class="tab-pane', page_html[m.end():])
    end = m.end() + nxt.start() if nxt else len(page_html)
    return page_html[m.end():end]


def plain_text(inner_html):
    """把词缀文本 HTML 转纯文本：<br/> 换行，去标签、反转义，统一短横线与空白。返回行列表。"""
    s = re.sub(r"<br\s*/?>", "\n", inner_html)
    s = re.sub(r"<[^>]+>", "", s)
    s = html_mod.unescape(s)
    s = s.replace("\u2013", "-").replace("\u2014", "-").replace("\xa0", " ")
    lines = [re.sub(r"\s+", " ", ln).strip() for ln in s.split("\n")]
    return [ln for ln in lines if ln]


def template_of(inner_html):
    """文本模板：每个 text-mod 数值替换为 #（带 % 的保留 %），<br/> 换成 ' / '，去标签并压空白。"""
    s = TEXT_MOD_RE.sub(lambda m: "#" + m.group(2), inner_html)
    s = re.sub(r"<br\s*/?>", " / ", s)
    s = re.sub(r"<[^>]+>", "", s)
    s = html_mod.unescape(s).replace("\u2013", "-").replace("\xa0", " ")
    return re.sub(r"\s+", " ", s).strip()


def parse_rows(html_text):
    """解析「高塔序列」表格：返回行列表（每行 = 一条序列词缀）。"""
    pane = pane_html(html_text, PANE_ID)
    table = re.search(r"<table.*?</table>", pane, re.S)
    if not table:
        raise ValueError("高塔序列页签缺少表格")
    rows = []
    for tr in re.findall(r"<tr>(.*?)</tr>", table.group(0), re.S):
        tds = re.findall(r"<td>(.*?)</td>", tr, re.S)
        if len(tds) < 3:
            continue
        effect_html, source_html, type_html = tds[0], tds[1], tds[2]

        mid_match = MODIFIER_ID_RE.search(effect_html)
        if not mid_match:
            raise ValueError("高塔序列行缺少 data-modifier-id：%r" % effect_html[:120])
        modifier_id = mid_match.group(1)

        tier_match = TIER_CLASS_RE.search(effect_html)
        if not tier_match or tier_match.group(1) not in KIND_BY_TIER:
            raise ValueError("高塔序列行缺少可识别的 tier 档位：%s" % modifier_id)
        kind_name, kind_slug, chip_count = KIND_BY_TIER[tier_match.group(1)]

        chip_match = CHIP_RE.search(type_html)
        type_text = " ".join(plain_text(type_html)).strip()
        if not chip_match:
            raise ValueError("高塔序列行缺少 data-chip：%s" % modifier_id)
        chip_str = chip_match.group(1).strip()
        chips = [int(x) for x in chip_str.split("|")]
        if len(chips) != chip_count:
            raise ValueError("序列 %s 的芯片数量应为 %d，实际 %d" % (type_text, chip_count, len(chips)))
        if chips != sorted(chips):
            raise ValueError("序列 %s 的芯片颜色未按升序排列" % type_text)
        expected_type_text = "%s %s" % (kind_name, chip_str)
        if type_text != expected_type_text:
            raise ValueError("序列类型文本 %r 与档位 / 芯片不符（期望 %r）" % (type_text, expected_type_text))

        # 词缀效果：去掉外层 data-modifier-id 与 tier 档位 span，取内部 HTML
        inner = re.sub(
            r'^<span data-modifier-id="[^"]+"><span class="tier tier\d"></span>', "", effect_html, flags=re.S)
        inner = re.sub(r"</span>\s*$", "", inner)
        lines = plain_text(inner)
        if not lines:
            raise ValueError("高塔序列行缺少效果文本：%s" % modifier_id)

        source_text = " ".join(plain_text(source_html)).strip()
        sources = [x.strip() for x in source_text.split(",") if x.strip()]
        if not sources:
            raise ValueError("高塔序列行缺少来源（适用武器）：%s" % modifier_id)

        rows.append({
            "modifierId": modifier_id,
            "kind": kind_name,
            "kindSlug": kind_slug,
            "chips": chips,
            "chipStr": chip_str,
            "sequenceName": type_text,
            "template": template_of(inner),
            "text": "\n".join(lines),
            "sources": sources,
        })
    if not rows:
        raise ValueError("高塔序列表格没有解析到任何行")
    return rows


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--offline", action="store_true", help="仅使用 tools/.cache 里已下载的 html")
    args = parser.parse_args()

    html_text = fetch(SOURCE_URL, CACHE_NAME, args.offline).decode("utf-8")
    rows = parse_rows(html_text)

    known_equipment = {name for _, items in CATEGORIES for _, name, _ in items}

    sequences = {}
    order = []
    seen_modifier_ids = set()
    seen_affix_ids = set()
    all_sources = set()

    for row in rows:
        seq_id = "%s-%s" % (row["kindSlug"], "-".join(str(c) for c in row["chips"]))
        if seq_id not in sequences:
            sequences[seq_id] = {
                "id": seq_id,
                "name": row["sequenceName"],
                "kind": row["kind"],
                "chips": row["chips"],
                "affixes": [],
            }
            order.append(seq_id)
        sequence = sequences[seq_id]
        if sequence["kind"] != row["kind"] or sequence["name"] != row["sequenceName"]:
            raise ValueError("序列 %s 的等阶 / 名称不一致" % seq_id)

        for source in row["sources"]:
            if source not in known_equipment:
                raise ValueError("未知的武器类型（不在 38 种装备类型里）：%r（%s）" % (source, row["modifierId"]))
            all_sources.add(source)

        if row["modifierId"] in seen_modifier_ids:
            raise ValueError("modifierId 重复：%s" % row["modifierId"])
        seen_modifier_ids.add(row["modifierId"])

        affix_id = "tower-sequence.%s.%s" % (seq_id, row["modifierId"])
        if affix_id in seen_affix_ids:
            raise ValueError("词缀 id 重复：%s" % affix_id)
        seen_affix_ids.add(affix_id)

        sequence["affixes"].append({
            "id": affix_id,
            "modifierId": row["modifierId"],
            "template": row["template"],
            "text": row["text"],
            "sources": row["sources"],
        })

    payload = {
        "source": SOURCE_URL,
        "fetchedAt": time.strftime("%Y-%m-%d"),
        "note": (
            "武器高塔序列词缀库：读取 tlidb 高塔序列页「高塔序列」表格（词缀效果 / 来源 / 类型）。"
            "序列 = 芯片颜色组合（中阶序列 3 枚芯片、高阶序列 4 枚芯片，顺序不限；研发时芯片颜色与目标序列一致即成功），"
            "每个序列在不同武器类型上各有一条词缀；sources 为适用武器类型（保持页面顺序），"
            "template 把数值项替换为 #（百分比保留 %），text 为纯文本（多行以 \\n 连接）。"
        ),
        "sequences": [sequences[seq_id] for seq_id in order],
    }

    os.makedirs(os.path.dirname(DATA_JSON), exist_ok=True)
    with open(DATA_JSON, "w", encoding="utf-8") as f:
        json.dump(payload, f, ensure_ascii=False, indent=1)

    mid = [s for s in payload["sequences"] if s["kind"] == "中阶序列"]
    high = [s for s in payload["sequences"] if s["kind"] == "高阶序列"]
    total_affixes = sum(len(s["affixes"]) for s in payload["sequences"])
    print("序列 %d 条（中阶 %d / 高阶 %d），序列词缀 %d 条，适用武器类型 %d 种；写入 %s（%.1f KB）" % (
        len(payload["sequences"]), len(mid), len(high), total_affixes, len(all_sources),
        DATA_JSON, os.path.getsize(DATA_JSON) / 1024.0))


if __name__ == "__main__":
    main()
