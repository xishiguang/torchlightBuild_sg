#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
从 tlidb.com 抓取《火炬之光：无限》各装备类型详情页「打造」页签的词缀库，产出：
  src/TorchlightBuild.Core/Data/equipment_affixes.json —— 38 种装备类型的词缀库

用法：
  python tools/fetch_tlidb_equipment_affixes.py            # 抓取（缓存 tools/.cache/equip/<slug>.html）
  python tools/fetch_tlidb_equipment_affixes.py --offline  # 不联网，仅用缓存 html 重新解析

数据来源：
  - https://tlidb.com/cn/STR_Shield#力量盾牌打造 这类「<装备类型>打造」页签（38 个装备类型页；
    装备类型清单与 fetch_tlidb_equipments.CATEGORIES 共用，页面 slug = 英文名把空格换成下划线，如 STR_Shield）。
  - 页签内共四类词缀：
    - 「前缀」「后缀」两张表：列 = T / Modifier / Lv / Wt / Library；每行是某条词缀的一个 T 阶。
      页面默认只显示 T1（前端脚本按 data-tier 显隐），勾选 Show All 才显示全部 T 阶（T0+ / T0 / T1 … T7）；
      HTML 里全部行都在，脚本直接读取全部行，不受默认显隐影响。
    - 「基础词缀」卡片：单档基础词缀（档位取 tier class：T0 / T1 / T2）。
    - 「侵蚀基底」卡片：单档侵蚀基底词缀（T0）。
  - Library 列 = 词缀库：初阶词缀 / 进阶词缀 / 至臻词缀（仅前缀 / 后缀有词缀库；基础词缀与侵蚀基底没有）。

规则摘要（与 AGENTS.md 第 12 节一致）：
  - 一个「词缀」= 同一词缀的若干 T 阶（词缀族）。按页面顺序把相邻行归为一族：
    下一行 T 阶未在当前族出现，且（文本模板相同 或 modifierId 前缀相同）→ 并入当前族；否则另起一族。
  - 每条词缀保留：id、library（初阶 / 进阶 / 至臻词缀；基础词缀与侵蚀基底为 null）、
    template（把数值替换为 # 的文本模板）、tiers（由好到差：tier、modifierId、text、ranges、level、weight）。
  - 基础词缀 / 侵蚀基底为单档词缀（tiers 长度 1，level = weight = 0）。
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
CACHE_DIR = os.path.join(ROOT, "tools", ".cache", "equip")
DATA_JSON = os.path.join(ROOT, "src", "TorchlightBuild.Core", "Data", "equipment_affixes.json")

BASE = "https://tlidb.com/cn/"
UA = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0 Safari/537.36"

# T 阶由好到差（前缀 / 后缀表）
TIER_ORDER = ["0+", "0", "1", "2", "3", "4", "5", "6", "7"]
# 基础词缀 / 侵蚀基底的档位（tier class：tier0 / tier1 / tier2）
BASE_TIER_ORDER = ["0", "1", "2"]

TEXT_MOD_RE = re.compile(r'<span class="text-mod">(.*?)</span>(%?)', re.S)
MOD_RE = re.compile(
    r"^([+-]?)(?:\(\s*(-?\d+(?:\.\d+)?)\s*[–~—]\s*(-?\d+(?:\.\d+)?)\s*\)|(\d+(?:\.\d+)?))$"
)
TIER_CLASS_RE = re.compile(r'<span class="tier tier(\d)"></span>')
MODIFIER_ID_RE = re.compile(r'data-modifier-id="([^"]+)"')
CAPTION_RE = re.compile(r"<caption[^>]*>(.*?)</caption>")
COMMENT_RE = re.compile(r"<!--.*?-->", re.S)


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


def plain_text(inner_html):
    """把词缀文本 HTML 转纯文本：<br/> 换行，去标签、反转义，统一短横线与空白。返回行列表。"""
    s = re.sub(r"<br\s*/?>", "\n", inner_html)
    s = re.sub(r"<[^>]+>", "", s)
    s = html_mod.unescape(s)
    s = s.replace("\u2013", "-").replace("\u2014", "-").replace("\xa0", " ")
    lines = [re.sub(r"\s+", " ", ln).strip() for ln in s.split("\n")]
    return [ln for ln in lines if ln]


def parse_mod(raw):
    """解析一个 text-mod 的数值：返回 (min, max)；无法识别返回 None。"""
    m = MOD_RE.match(raw)
    if not m:
        return None
    sign, a, b, n = m.group(1), m.group(2), m.group(3), m.group(4)
    if a is not None:
        lo, hi = float(a), float(b)
        if sign == "-":
            lo, hi = -lo, -hi
        if lo > hi:
            lo, hi = hi, lo
    else:
        value = float(n)
        if sign == "-":
            value = -value
        lo = hi = value

    def number(x):
        return int(x) if abs(x - round(x)) < 1e-9 else x

    return number(lo), number(hi)


def parse_ranges(inner_html, modifier_id):
    """解析词缀文本里的全部 text-mod 数值项：返回 [{min, max, percent}]（按出现顺序）。"""
    ranges = []
    for m in TEXT_MOD_RE.finditer(inner_html):
        raw = html_mod.unescape(m.group(1)).strip()
        parsed = parse_mod(raw)
        if parsed is None:
            raise ValueError("无法解析的 text-mod 数值 %r（%s）" % (raw, modifier_id))
        lo, hi = parsed
        ranges.append({"min": lo, "max": hi, "percent": bool(m.group(2))})
    return ranges


def template_of(inner_html):
    """文本模板：每个 text-mod 数值替换为 #（带 % 的保留 %），<br/> 换成 ' / '，去标签并压空白。"""
    s = TEXT_MOD_RE.sub(lambda m: "#" + m.group(2), inner_html)
    s = re.sub(r"<br\s*/?>", " / ", s)
    s = re.sub(r"<[^>]+>", "", s)
    s = html_mod.unescape(s).replace("\u2013", "-").replace("\xa0", " ")
    return re.sub(r"\s+", " ", s).strip()


def pane_html(page_html, pane_id):
    """取指定 tab-pane 的 HTML（从该页签到下一个 tab-pane 之前）。"""
    m = re.search(r'<div id="' + re.escape(pane_id) + r'" class="tab-pane[^"]*">', page_html)
    if not m:
        raise ValueError("页面缺少页签：%s" % pane_id)
    nxt = re.search(r'<div id="[^"]+" class="tab-pane', page_html[m.end():])
    end = m.end() + nxt.start() if nxt else len(page_html)
    return page_html[m.end():end]


def parse_craft_table(table_html, caption):
    """解析「前缀」/「后缀」表：返回行列表（每行 = 一个 T 阶）。"""
    rows = []
    body = COMMENT_RE.sub("", table_html)
    for tr in body.split("<tr")[1:]:
        tier_match = re.search(r'data-tier="([^"]+)"', tr)
        if not tier_match:
            continue
        tier = tier_match.group(1).strip()
        if tier not in TIER_ORDER:
            raise ValueError("%s表出现未知 T 阶：%r" % (caption, tier))
        cells = [c.strip() for c in tr.split("<td>")[1:]]
        if len(cells) < 5:
            raise ValueError("%s表行列数不足：%r" % (caption, tr[:120]))
        mod_cell = cells[1]
        mid_match = MODIFIER_ID_RE.search(mod_cell)
        if not mid_match:
            raise ValueError("%s表行缺少 data-modifier-id：%r" % (caption, mod_cell[:120]))
        modifier_id = mid_match.group(1)
        inner = re.sub(r'^<span data-modifier-id="[^"]+"><span class="tier tier\d+"></span>', "", mod_cell, flags=re.S)
        inner = re.sub(r"</span>\s*$", "", inner)
        lines = plain_text(inner)
        if not lines:
            raise ValueError("%s表行缺少文本：%s" % (caption, modifier_id))
        library = re.sub(r"<[^>]+>", "", cells[4]).strip()
        rows.append({
            "tier": tier,
            "modifierId": modifier_id,
            "level": int(re.sub(r"<[^>]+>", "", cells[2]).strip() or 0),
            "weight": int(re.sub(r"<[^>]+>", "", cells[3]).strip() or 0),
            "library": library,
            "template": template_of(inner),
            "text": "\n".join(lines),
            "ranges": parse_ranges(inner, modifier_id),
        })
    return rows


def group_families(rows, caption):
    """把表行按页面顺序归并成词缀族（一个词缀 = 若干 T 阶）。"""
    families = []
    for row in rows:
        base = row["modifierId"][:-2]  # tlidb modifier 编号前段：同一 modifier 族（同后缀 2 位为 T 阶编码）
        cur = families[-1] if families else None
        same = cur is not None and row["tier"] not in cur["tiers"] and (
            row["template"] == cur["template"] or base in cur["bases"])
        if not same:
            families.append({"template": row["template"], "tiers": set(), "bases": set(), "rows": []})
            cur = families[-1]
        cur["tiers"].add(row["tier"])
        cur["bases"].add(base)
        cur["rows"].append(row)

    for family in families:
        order = [TIER_ORDER.index(r["tier"]) for r in family["rows"]]
        if order != sorted(order):
            raise ValueError("%s表词缀族 T 阶顺序异常：%s" % (caption, [r["tier"] for r in family["rows"]]))
        libraries = {r["library"] for r in family["rows"]}
        if len(libraries) != 1:
            raise ValueError("%s表词缀族跨词缀库：%s" % (caption, sorted(libraries)))
    return families


def balanced_div(html_text, start):
    """从 start（指向 <div ...> 开头）起按 div 配对取到该 div 的闭合标签为止。"""
    depth = 0
    for m in re.finditer(r"<div\b|</div>", html_text[start:]):
        depth += -1 if m.group(0) == "</div>" else 1
        if depth == 0:
            return html_text[start:start + m.end()]
    raise ValueError("HTML div 未闭合：%s" % html_text[start:start + 80])


def parse_base_card(pane, title, tier_order):
    """解析「基础词缀」/「侵蚀基底」卡片：返回单档词缀列表（每条 = 一个词缀）。"""
    m = re.search(r'<h5 class="card-title">' + re.escape(title) + r"</h5>", pane)
    if not m:
        raise ValueError("打造页缺少卡片：%s" % title)
    nxt = re.search(r'<h5 class="card-title">', pane[m.end():])
    end = m.end() + nxt.start() if nxt else len(pane)
    seg = pane[m.end():end]
    block_start = seg.find('<div class="tierParent">')
    if block_start < 0:
        raise ValueError("卡片 %s 缺少 tierParent 容器" % title)
    content = balanced_div(seg, block_start)
    items = re.findall(r"<div>\s*(<span data-modifier-id=.*?)\s*</div>", content, re.S)
    affixes = []
    for item in items:
        mid_match = MODIFIER_ID_RE.search(item)
        if not mid_match:
            raise ValueError("卡片 %s 的词条缺少 data-modifier-id" % title)
        modifier_id = mid_match.group(1)
        tier_match = TIER_CLASS_RE.search(item)
        if not tier_match:
            raise ValueError("卡片 %s 的词条缺少 tier 档位：%s" % (title, modifier_id))
        tier = tier_match.group(1)
        if tier not in tier_order:
            raise ValueError("卡片 %s 出现未知档位 tier%s：%s" % (title, tier, modifier_id))
        inner = item[item.find("</span>", tier_match.start()) + len("</span>"):]
        inner = re.sub(r"</span>\s*$", "", inner)
        lines = plain_text(inner)
        if not lines:
            raise ValueError("卡片 %s 的词条缺少文本：%s" % (title, modifier_id))
        affixes.append({
            "modifierId": modifier_id,
            "tier": tier,
            "template": template_of(inner),
            "text": "\n".join(lines),
            "ranges": parse_ranges(inner, modifier_id),
        })
    if not affixes:
        raise ValueError("卡片 %s 没有解析到任何词条" % title)
    return affixes


def tier_payload(row):
    """把一行（一个 T 阶）转成 JSON 的 tier 对象（字段顺序固定）。"""
    return {
        "tier": row["tier"],
        "modifierId": row["modifierId"],
        "level": row.get("level", 0),
        "weight": row.get("weight", 0),
        "text": row["text"],
        "ranges": row["ranges"],
    }


def family_payload(equipment_id, category_slug, family, library):
    rows = family["rows"]
    return {
        "id": "equipment.%s.%s.%s" % (equipment_id, category_slug, rows[0]["modifierId"]),
        "library": library,
        "template": family["template"],
        "tiers": [tier_payload(r) for r in rows],
    }


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--offline", action="store_true", help="仅使用 tools/.cache/equip 里已下载的 html")
    args = parser.parse_args()

    equipments = []
    seen_affix_ids = set()
    seen_modifier_ids = set()
    stats = {"prefix": 0, "suffix": 0, "base": 0, "corrosion": 0, "tiers": 0}

    def register(affix_id, modifier_ids):
        if affix_id in seen_affix_ids:
            raise ValueError("词缀 id 重复：%s" % affix_id)
        seen_affix_ids.add(affix_id)
        for modifier_id in modifier_ids:
            if modifier_id in seen_modifier_ids:
                raise ValueError("modifierId 重复：%s（%s）" % (modifier_id, affix_id))
            seen_modifier_ids.add(modifier_id)

    for cat_name, items in CATEGORIES:
        for equip_id, name, english in items:
            slug = english.replace(" ", "_")
            url = BASE + slug
            page = fetch(url, slug + ".html", args.offline).decode("utf-8")
            pane = pane_html(page, name + "打造")

            tables = re.findall(r'<table class="table table-hover table-striped table-sm">(.*?)</table>', pane, re.S)
            by_caption = {}
            for t in tables:
                cap = CAPTION_RE.search(t)
                if cap:
                    by_caption[html_mod.unescape(cap.group(1)).strip()] = t
            if "前缀" not in by_caption or "后缀" not in by_caption:
                raise ValueError("%s 打造页缺少前缀 / 后缀表：%s" % (name, sorted(by_caption)))

            prefixes = []
            for fam in group_families(parse_craft_table(by_caption["前缀"], "前缀"), "前缀"):
                payload = family_payload(equip_id, "prefix", fam, fam["rows"][0]["library"])
                register(payload["id"], [r["modifierId"] for r in fam["rows"]])
                prefixes.append(payload)
                stats["prefix"] += 1
                stats["tiers"] += len(payload["tiers"])

            suffixes = []
            for fam in group_families(parse_craft_table(by_caption["后缀"], "后缀"), "后缀"):
                payload = family_payload(equip_id, "suffix", fam, fam["rows"][0]["library"])
                register(payload["id"], [r["modifierId"] for r in fam["rows"]])
                suffixes.append(payload)
                stats["suffix"] += 1
                stats["tiers"] += len(payload["tiers"])

            base_affixes = []
            for a in parse_base_card(pane, "基础词缀", BASE_TIER_ORDER):
                affix_id = "equipment.%s.base.%s" % (equip_id, a["modifierId"])
                register(affix_id, [a["modifierId"]])
                base_affixes.append({
                    "id": affix_id,
                    "library": None,
                    "template": a["template"],
                    "tiers": [tier_payload(a)],
                })
                stats["base"] += 1
                stats["tiers"] += 1

            corrosion = []
            for a in parse_base_card(pane, "侵蚀基底", BASE_TIER_ORDER):
                affix_id = "equipment.%s.corrosion.%s" % (equip_id, a["modifierId"])
                register(affix_id, [a["modifierId"]])
                corrosion.append({
                    "id": affix_id,
                    "library": None,
                    "template": a["template"],
                    "tiers": [tier_payload(a)],
                })
                stats["corrosion"] += 1
                stats["tiers"] += 1

            equipments.append({
                "id": equip_id,
                "name": name,
                "category": cat_name,
                "slug": slug,
                "sourceUrl": url,
                "prefixes": prefixes,
                "suffixes": suffixes,
                "baseAffixes": base_affixes,
                "corrosionBaseAffixes": corrosion,
            })
            print("  %-18s %-6s 前缀 %2d 族 / 后缀 %2d 族 / 基础 %2d / 侵蚀 %2d" % (
                equip_id, name, len(prefixes), len(suffixes), len(base_affixes), len(corrosion)))

    payload = {
        "source": "https://tlidb.com/cn/Craft",
        "fetchedAt": time.strftime("%Y-%m-%d"),
        "note": (
            "装备词缀库：读取 38 种装备类型详情页「打造」页签的全部词缀（前缀 / 后缀表的全部 T 阶：T0+、T0~T7；"
            "基础词缀；侵蚀基底）。前缀 / 后缀的 library 为 tlidb 词缀库（初阶词缀 / 进阶词缀 / 至臻词缀），"
            "基础词缀与侵蚀基底没有词缀库（library = null）且为单档词缀（level = weight = 0）。"
            "文本模板 template 把数值项替换为 #（百分比保留 %）；ranges 为文本里的数值项（min / max / 是否百分比）。"
        ),
        "equipments": equipments,
    }

    os.makedirs(os.path.dirname(DATA_JSON), exist_ok=True)
    with open(DATA_JSON, "w", encoding="utf-8") as f:
        json.dump(payload, f, ensure_ascii=False, indent=1)
    print("装备 %d 件；词缀 %d 条（前缀 %d / 后缀 %d / 基础 %d / 侵蚀 %d），T 阶共 %d 行；写入 %s（%.1f KB）" % (
        len(equipments), stats["prefix"] + stats["suffix"] + stats["base"] + stats["corrosion"],
        stats["prefix"], stats["suffix"], stats["base"], stats["corrosion"], stats["tiers"],
        DATA_JSON, os.path.getsize(DATA_JSON) / 1024.0))


if __name__ == "__main__":
    main()
