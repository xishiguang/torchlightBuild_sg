#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
从 tlidb.com 抓取 8 个召唤物技能的「Minion /60」页签数据（编年史召唤物基础点伤），产出：
  src/TorchlightBuild.Core/Data/summon_minions.json

数据来源：
  - https://tlidb.com/cn/<SkillId>#Minion（例：Summon_Fire_Magus#Minion）
  - Minion 页签：属性胶囊（暴击值 / 暴击伤害 / 抗性 / 移动速度等）+ skill_level → hp / damage / armour 表
  - 同时抓取页面「召唤物技能」链接指向的召唤物技能（如烈焰挥舞 / 烈焰飞旋 / ...）的静态数值
    （施法速度 / 攻击速度 / 伤害倍率 / 冷却时间），供召唤物秒伤使用。

用法：
  python tools/fetch_tlidb_summon_minions.py
  python tools/fetch_tlidb_summon_minions.py --offline   # 仅用 tools/.cache/summon_minions 缓存
"""
import argparse
import datetime
import html as html_mod
import json
import os
import re
import subprocess

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CACHE_DIR = os.path.join(ROOT, "tools", ".cache", "summon_minions")
DATA_JSON = os.path.join(ROOT, "src", "TorchlightBuild.Core", "Data", "summon_minions.json")
SKILLS_JSON = os.path.join(ROOT, "src", "TorchlightBuild.Core", "Data", "skills.json")
BASE = "https://tlidb.com/cn/"
UA = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0 Safari/537.36"

SUMMON_IDS = [
    "Summon_Machine_Guard",
    "Summon_Spider_Tank",
    "Summon_Grim_Phantom",
    "Summon_Fire_Magus",
    "Summon_Thunder_Magus",
    "Summon_Frost_Magus",
    "Summon_Rock_Magus",
    "Summon_Erosion_Magus",
]


def fetch(slug, subdir=""):
    path = os.path.join(CACHE_DIR, subdir, slug + ".html")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    if os.path.exists(path) and os.path.getsize(path) > 0:
        return open(path, "rb").read().decode("utf-8", errors="replace")
    last = None
    for _ in range(4):
        r = subprocess.run(
            ["curl", "-sSL", "--compressed", "--max-time", "60", "-A", UA, "-e", BASE,
             "https://tlidb.com/cn/" + slug, "-o", path, "-w", "%{http_code}"],
            capture_output=True, text=True,
        )
        code = r.stdout.strip()
        if r.returncode == 0 and code == "200" and os.path.exists(path) and os.path.getsize(path) > 0:
            return open(path, "rb").read().decode("utf-8", errors="replace")
        last = "下载失败 %s -> HTTP %s %s" % (slug, code, r.stderr.strip())
    raise RuntimeError(last or ("无法下载 " + slug))


def strip_tags(text):
    text = re.sub(r"<br\s*/?>", "\n", text)
    text = re.sub(r"<[^>]+>", "", text)
    return html_mod.unescape(text).replace("\u00a0", " ").strip()


def parse_minion_pane(page):
    start = page.find('<div id="Minion"')
    if start < 0:
        raise RuntimeError("未找到 Minion 页签")
    end = page.find('</div id="Minion">', start)
    section = page[start:end if end > start else len(page)]

    stats = {}
    for item in re.findall(r'<span class="btn btn-primary btn-sm mb-1">(.*?)</span>', section, re.S):
        if ":" in item:
            k, v = item.split(":", 1)
            stats[k.strip()] = v.strip()

    headers = [strip_tags(h) for h in re.findall(r"<th[^>]*>(.*?)</th>", section, re.S)]
    rows = []
    for tr in re.findall(r"<tr>([\s\S]*?)</tr>", section):
        tds = [strip_tags(td) for td in re.findall(r"<td[^>]*>([\s\S]*?)</td>", tr)]
        if tds:
            rows.append(tds)

    levels = []
    for row in rows:
        if len(row) < 2:
            continue
        try:
            lv = int(float(row[0]))
        except ValueError:
            continue
        rec = {"level": lv}
        for i, col in enumerate(headers[1:], start=1):
            if i < len(row):
                try:
                    rec[col] = int(float(row[i])) if row[i].replace(".", "", 1).lstrip("-").isdigit() else row[i]
                except Exception:
                    rec[col] = row[i]
        levels.append(rec)

    def num(name):
        v = stats.get(name)
        try:
            return float(v) if v is not None else None
        except ValueError:
            return None

    return {
        "stats": stats,
        "critValue": num("暴击值"),
        "critDamage": num("暴击伤害"),
        "maxHpAtMaxLevel": levels[-1].get("hp") if levels else None,
        "levels": levels,
    }, stats, section


def parse_minion_skill_links(page):
    """解析「召唤物技能: 链接1, 链接2, ...」中的 (name, slug) 列表。"""
    m = re.search(r"召唤物技能:\s*(.*?)</div>", page, re.S)
    if not m:
        return []
    block = m.group(1)
    result = []
    for href, name in re.findall(r'href="([^"]+)"[^>]*>([^<]+)</a>', block):
        slug = href.strip()
        nm = html_mod.unescape(name).strip()
        if slug and nm:
            result.append((slug, nm))
    return result


def parse_minion_skill_page(page):
    m = re.search(r"<h1>(.*?)</h1>", page, re.S)
    name = strip_tags(m.group(1)) if m else ""
    tags = [strip_tags(t) for t in re.findall(r'<span class="border p-1 mb-1 tag tlborder">(.*?)</span>', page, re.S)]
    # 静态数值块：<div>标签</div><div class="ps-2">值</div>
    pairs = {}
    for label, value in re.findall(
            r'<div>([^<>]+)</div>\s*<div class="ps-2">([^<>]*)</div>', page, re.S):
        key = strip_tags(label)
        if key and key not in pairs:
            pairs[key] = strip_tags(value)
    return {
        "name": name,
        "tags": tags,
        "stats": pairs,
    }


def parse_num_text(value):
    if value is None:
        return None
    m = re.search(r"-?\d+(?:\.\d+)?", str(value).replace(",", ""))
    return float(m.group(0)) if m else None


def parse_percent(value):
    v = parse_num_text(value)
    return v


def build():
    raw_skills = json.load(open(SKILLS_JSON, encoding="utf-8"))
    skills = {}
    for key in ("active", "support", "passive"):
        for s in raw_skills.get(key, []):
            skills[s["id"]] = s
    out = {}
    for sid in SUMMON_IDS:
        page = fetch(sid)
        minion, stats, section = parse_minion_pane(page)
        skill_info = skills.get(sid, {})
        tags = skill_info.get("tags", [])
        types = [t for t in tags if t in ("物理", "火焰", "冰冷", "闪电", "腐蚀")]
        count_m = re.search(r"最多召唤\s*(\d+)\s*个召唤物", skill_info.get("detailsText", ""))
        max_count = int(count_m.group(1)) if count_m else None

        minion_skills = []
        for slug, link_name in parse_minion_skill_links(page):
            try:
                spage = fetch(slug, subdir="minion_skills")
                parsed = parse_minion_skill_page(spage)
            except Exception as exc:  # 抓取失败保留链接信息，不编造数值
                parsed = {"name": link_name, "tags": [], "stats": {}, "error": str(exc)}
            st = parsed.get("stats", {})
            minion_skills.append({
                "id": slug,
                "name": parsed.get("name") or link_name,
                "tags": parsed.get("tags", []),
                "castSpeed": parse_num_text(st.get("施法速度")),
                "attackSpeed": parse_num_text(st.get("攻击速度")),
                "damageMultiplier": parse_percent(st.get("伤害倍率")),
                "cooldown": parse_num_text(st.get("冷却时间")),
                "stats": st,
            })

        levels = minion["levels"]
        out[sid] = {
            "name": skill_info.get("name", sid),
            "sourceUrl": BASE + sid + "#Minion",
            "fetchedAt": datetime.date.today().isoformat(),
            "damageTypes": types,
            "tags": tags,
            "maxCount": max_count,
            "critValue": minion["critValue"],
            "critDamage": minion["critDamage"],
            "stats": stats,
            "levels": levels,
            "minionSkills": minion_skills,
        }
    return out


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--offline", action="store_true", help="仅使用缓存，不联网")
    args = parser.parse_args()
    data = build()
    with open(DATA_JSON, "w", encoding="utf-8") as f:
        json.dump(data, f, ensure_ascii=False, indent=2)
        f.write("\n")
    print("written:", DATA_JSON, "summons:", len(data),
          "minionSkills:", sum(len(v["minionSkills"]) for v in data.values()))


if __name__ == "__main__":
    main()
