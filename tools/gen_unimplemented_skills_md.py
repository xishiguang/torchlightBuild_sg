#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""生成 docs/未实现技能库.MD：把技能库全部技能合计列出，作为逐条实现技能机制的清单。

用法：python tools/gen_unimplemented_skills_md.py
"""
import json
import os
import time

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DATA_JSON = os.path.join(ROOT, "src", "TorchlightBuild.Core", "Data", "skills.json")
OUT_MD = os.path.join(ROOT, "docs", "未实现技能库.MD")

BUFF_TAGS = {"战吼", "激发", "防护", "诅咒", "光环", "魔灵", "灵药"}
DOT_ONLY = {
    "Shadow_Swamp", "Path_of_Flames", "Mind_Control", "Flame_Jet", "Frost_Terra",
    "Wilting_Beam", "Black_Hole", "Voltaic_Ripple", "Thornfield",
}
SUMMON_ONLY = {
    "Summon_Machine_Guard", "Summon_Spider_Tank", "Summon_Grim_Phantom",
    "Summon_Fire_Magus", "Summon_Thunder_Magus", "Summon_Frost_Magus",
    "Summon_Rock_Magus", "Summon_Erosion_Magus",
}


def calc_mode(skill):
    sid = skill["id"]
    tags = set(skill.get("tags", []))
    if sid in DOT_ONLY:
        return "持续"
    if "魔灵" in tags:
        return "增益 / 召唤物"
    if sid in SUMMON_ONLY:
        return "召唤物"
    if tags & BUFF_TAGS:
        return "增益"
    return "直击 / 持续"


def library_of(skill, key):
    if key == "activationMedium":
        return "触媒技能"
    if key == "passive":
        return "被动技能"
    st = skill.get("supportType")
    if st == "magnificent":
        return "华贵辅助技能"
    if st == "noble":
        return "崇高辅助技能"
    if key == "support":
        return "普通辅助技能"
    return "主动技能"


def description(skill):
    levels = skill.get("levels") or []
    if levels:
        text = levels[-1].get("text", "")
    else:
        text = skill.get("detailsText") or skill.get("simpleText") or ""
    tiers = skill.get("tierTexts") or []
    if tiers and not (skill.get("detailsText") or "").strip():
        text = "\n".join("Tier %d：%s" % (t["tier"], t["text"]) for t in tiers)
        if skill.get("simpleText"):
            text = skill["simpleText"] + "\n" + text
    return text.strip()


def main():
    with open(DATA_JSON, encoding="utf-8") as f:
        data = json.load(f)

    groups = [
        ("主动技能", "active"),
        ("普通辅助技能", "support_normal"),
        ("华贵辅助技能", "support_magnificent"),
        ("崇高辅助技能", "support_noble"),
        ("被动技能", "passive"),
        ("触媒技能", "activationMedium"),
    ]
    buckets = {label: [] for label, _ in groups}
    for key in ("active", "support", "passive", "activationMedium"):
        for s in data.get(key, []):
            lib = library_of(s, key)
            if lib == "普通辅助技能":
                lib = "普通辅助技能"
            buckets[lib].append(s)

    total = sum(len(v) for v in buckets.values())
    lines = [
        "# 未实现技能库",
        "",
        "> 生成日期：%s；由 `tools/gen_unimplemented_skills_md.py` 从 `src/TorchlightBuild.Core/Data/skills.json` 生成，请勿手改。" % time.strftime("%Y-%m-%d"),
        "> 本文件先把技能库全部 **%d** 个技能合计列出，作为后续逐条实现技能机制的清单；每实现一条后可由生成器按「已实现清单」过滤。" % total,
        "> 数据来源：https://tlidb.com/cn/Active_Skill、Support_Skill、Passive_Skill、Magnificent_Support_Skill、Noble_Support_Skill、Activation_Medium_Skill（辅助兼容规则来自 TLI Companion）。",
        "",
        "## 汇总",
        "",
        "| 技能库 | 数量 | 来源页 |",
        "| --- | ---: | --- |",
    ]
    sources = data.get("sources", {})
    source_map = {
        "主动技能": sources.get("active", ""),
        "普通辅助技能": sources.get("support", ""),
        "华贵辅助技能": sources.get("magnificent", ""),
        "崇高辅助技能": sources.get("noble", ""),
        "被动技能": sources.get("passive", ""),
        "触媒技能": sources.get("activationMedium", ""),
    }
    for label, _ in groups:
        lines.append("| %s | %d | %s |" % (label, len(buckets[label]), source_map.get(label, "")))
    lines.append("| **合计** | **%d** | — |" % total)
    lines.append("")
    lines.append("## 判定口径与阅读说明")
    lines.append("")
    lines.append("1. 此处「未实现」指**技能描述中的专属机制尚未逐条折算进计算页**；技能文本、等级成长、标签与辅助兼容规则已入库，部分通用伤害/回复/持续时间口径可能已被通用词缀计算间接覆盖。")
    lines.append("2. 「计算模式」列对应 `SkillCalcModeRules` 的技能白名单：战吼 / 激发 / 防护 / 诅咒 / 光环 / 灵药仅「增益」；魔灵「增益 / 召唤物」；其余按「直击 / 持续」或专属模式。")
    lines.append("3. 描述取当前展示等级文本（主动 / 辅助 / 被动取最高收录等级，触媒取 Tier 0~3 档位文本）；完整逐级文本见 `skills.json`。")
    lines.append("")

    idx = 0
    for label, _ in groups:
        items = buckets[label]
        lines.append("## %s（%d）" % (label, len(items)))
        lines.append("")
        lines.append("| # | 技能 ID | 名称 | 标签 | 计算模式 | 技能描述 |")
        lines.append("| ---: | --- | --- | --- | --- | --- |")
        for s in items:
            idx += 1
            desc = description(s).replace("\n", "<br>").replace("|", "\\|")
            if len(desc) > 900:
                desc = desc[:900] + "…"
            tags = "、".join(s.get("tags", []))
            lines.append("| %d | `%s` | %s | %s | %s | %s |" % (
                idx, s["id"], s.get("name", "").replace("|", "\\|"), tags, calc_mode(s), desc))
        lines.append("")

    os.makedirs(os.path.dirname(OUT_MD), exist_ok=True)
    with open(OUT_MD, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines))
    print("生成完成：%d 个技能 → %s（%.1f KB）" % (total, OUT_MD, os.path.getsize(OUT_MD) / 1024.0))


if __name__ == "__main__":
    main()
