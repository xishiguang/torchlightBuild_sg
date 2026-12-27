#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
从 TLI Companion（tlicompanion.com，底层数据来自 tli-dps-calc）补充技能辅助兼容规则：

  - 主动 / 被动技能：游戏数值标签（gameTags）。
  - 辅助技能：辅助可连接的需求组（supportNeeds）、排除组（supportExcludes）。

规则语义与游戏一致：
    supportNeeds 中至少有一组「全部标签」被目标技能包含，且
    supportExcludes 中没有任何一组被目标技能全部包含。
  专属辅助（华贵 / 崇高）的 needs 是绑定主动技能的唯一标签，天然只对应其技能。

写入 src/TorchlightBuild.Core/Data/skills.json；必须在
tools/fetch_tlidb_skills.py 之后运行（tlidb 提供技能文本与标签，本脚本补充数值标签规则）。

用法：
  python tools/fetch_tli_skill_compat.py            # 联网刷新（支持 http_proxy / https_proxy）
  python tools/fetch_tli_skill_compat.py --offline  # 只用 tools/.cache/tli_skill_compat/ 缓存
"""
import argparse
import concurrent.futures
import json
import os
import subprocess
import time

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CACHE_DIR = os.path.join(ROOT, "tools", ".cache", "tli_skill_compat")
DATA_JSON = os.path.join(ROOT, "src", "TorchlightBuild.Core", "Data", "skills.json")
API_BASE = "https://tlicompanion.com/api/data/v1/tables"
PAGE_SIZE = 100
WORKERS = 6
UA = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0 Safari/537.36"


def fetch_json(url, cache_path, offline):
    if offline:
        if os.path.exists(cache_path) and os.path.getsize(cache_path) > 0:
            return json.load(open(cache_path, encoding="utf-8"))
        raise RuntimeError("离线模式缺少缓存：" + cache_path)
    last = None
    for attempt in range(5):
        r = subprocess.run(
            ["curl", "-sSL", "--compressed", "--max-time", "40", "-A", UA, "-o", cache_path, "-w", "%{http_code}", url],
            capture_output=True, text=True,
        )
        code = r.stdout.strip()
        if r.returncode == 0 and code == "200" and os.path.exists(cache_path) and os.path.getsize(cache_path) > 0:
            try:
                return json.load(open(cache_path, encoding="utf-8"))
            except Exception as exc:
                last = RuntimeError("JSON 解析失败 %s: %s" % (url, exc))
        else:
            last = RuntimeError("下载失败 %s -> HTTP %s %s" % (url, code, r.stderr.strip()))
        if os.path.exists(cache_path):
            os.remove(cache_path)
        time.sleep(1.5 * (attempt + 1))
    raise last


def fetch_table(name, offline):
    """读取整张 TLI Companion 表（每页 100 行，缓存合并后的 rows）。"""
    cache_path = os.path.join(CACHE_DIR, name + ".json")
    if offline:
        payload = fetch_json("", cache_path, True)
        return payload.get("rows", [])
    first = fetch_json("%s/%s?limit=%d&offset=0" % (API_BASE, name, PAGE_SIZE),
                       os.path.join(CACHE_DIR, name + ".page0.json"), False)
    total = int(first.get("total", 0))
    limit = int(first.get("limit", PAGE_SIZE)) or PAGE_SIZE
    rows = list(first.get("rows", []))
    offsets = list(range(limit, total, limit))
    if offsets:
        def one(offset):
            return fetch_json("%s/%s?limit=%d&offset=%d" % (API_BASE, name, limit, offset),
                              os.path.join(CACHE_DIR, "%s.page%d.json" % (name, offset)), False)
        with concurrent.futures.ThreadPoolExecutor(max_workers=WORKERS) as pool:
            for page in pool.map(one, offsets):
                rows.extend(page.get("rows", []))
    if len(rows) != total:
        raise RuntimeError("%s 行数不一致：total=%d，实际=%d" % (name, total, len(rows)))
    with open(cache_path, "w", encoding="utf-8", newline="\n") as f:
        json.dump({"table": name, "total": total, "rows": rows}, f, ensure_ascii=False)
    return rows


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--offline", action="store_true")
    args = parser.parse_args()
    os.makedirs(CACHE_DIR, exist_ok=True)

    support_rows = fetch_table("supports", args.offline)
    skill_rows = fetch_table("skill-stones", args.offline)

    # 名称 → 技能数值标签（只取主动 / 被动；同名重复行（真火之焚）标签一致）
    tags_by_name = {}
    for row in skill_rows:
        name = (row.get("names") or {}).get("zh")
        data = row.get("data") or {}
        if not name or data.get("kind") not in (1, 3):
            continue
        tags_by_name[name] = data.get("tags") or []

    # 辅助名称 → 规则
    rule_by_name = {}
    for row in support_rows:
        name = (row.get("names") or {}).get("zh")
        data = row.get("data") or {}
        if not name or data.get("kind") not in (2, 6):
            continue
        rule_by_name[name] = {
            "supportNeeds": data.get("needs") or [],
            "supportExcludes": data.get("excludes") or [],
        }

    data = json.load(open(DATA_JSON, encoding="utf-8"))
    missing_targets = []
    for key in ("active", "passive"):
        for skill in data[key]:
            tags = tags_by_name.get(skill["name"])
            if tags is None:
                missing_targets.append(skill["name"])
                continue
            skill["gameTags"] = list(tags)

    # 华贵 / 崇高专属辅助：名称前缀（「：」之前）对应唯一主动 / 被动技能时写入 boundSkillId，
    # 运行时仅允许该目标；「智械 / 模组化」等没有单个技能前缀的专属辅助继续使用 TLI 需求组。
    target_id_by_name = {
        skill["name"]: skill["id"]
        for key in ("active", "passive")
        for skill in data[key]
    }
    bound_specials = 0
    missing_supports = []
    for skill in data["support"]:
        rule = rule_by_name.get(skill["name"])
        if rule is None:
            missing_supports.append(skill["name"])
            continue
        skill["supportNeeds"] = rule["supportNeeds"]
        skill["supportExcludes"] = rule["supportExcludes"]
        skill.pop("boundSkillId", None)
        if skill.get("supportType"):
            prefix = skill["name"].split("：", 1)[0]
            if prefix in target_id_by_name:
                skill["boundSkillId"] = target_id_by_name[prefix]
                bound_specials += 1

    data["supportRuleSource"] = {
        "supports": "https://tlicompanion.com/data/tables/supports",
        "skillStones": "https://tlicompanion.com/data/tables/skill-stones",
        "upstream": "https://github.com/SheF1k/tli-dps-calc/blob/97155fc20832fa31467e3927413ae3003d45a689/data/derived",
        "note": "supportNeeds 为 OR 组、组内 AND；supportExcludes 同样按 OR 组 / 组内 AND 排除。gameTags 来自游戏数值标签。",
    }

    with open(DATA_JSON, "w", encoding="utf-8", newline="\n") as f:
        json.dump(data, f, ensure_ascii=False, indent=1)
        f.write("\n")

    if missing_targets:
        print("警告：以下主动 / 被动技能缺少 TLI 标签，兼容规则会将它们视为无标签：")
        for name in missing_targets:
            print("  -", name)
    if missing_supports:
        print("警告：以下辅助技能缺少 TLI 兼容规则，将回退到页面标签匹配：")
        for name in missing_supports:
            print("  -", name)
    print("主动 / 被动 %d 个已写入 gameTags；辅助 %d 个已写入 supportNeeds / supportExcludes（其中 %d 个专属辅助写入 boundSkillId）→ %s（%.1f KB）" % (
        len(data["active"]) + len(data["passive"]),
        len(data["support"]),
        bound_specials,
        DATA_JSON, os.path.getsize(DATA_JSON) / 1024.0))


if __name__ == "__main__":
    main()
