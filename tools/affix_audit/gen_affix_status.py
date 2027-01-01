#!/usr/bin/env python3
"""词缀库三分类文档生成器（T-01）。

数据源（唯一）：
  - tools/affix_audit/out/current_report.json   AffixAudit 分析器的参与检测结果
  - docs/词缀库/无需实现.json                    人工豁免（唯一人工入口）
  - tools/affix_audit/category_map.json         未实现词缀的主要机制类别映射
  - tools/affix_audit/templates/                未实现清单的口径说明 / 附录模板

输出（同源生成，口径一致）：
  - docs/词缀库/词缀实现状态.md   已实现 / 未实现 / 无需实现 三分类总表
  - 未实现词缀清单.md             仅「未实现」类（兼容旧入口）

分类优先级：无需实现 > 未实现（Participated=false）> 已实现（Participated=true）。

用法：
  python tools/affix_audit/gen_affix_status.py [--report PATH]
"""
from __future__ import annotations

import argparse
import collections
import datetime
import json
import sys
from pathlib import Path

TOOL_DIR = Path(__file__).resolve().parent
ROOT = TOOL_DIR.parent.parent
DEFAULT_REPORT = TOOL_DIR / "out" / "current_report.json"
EXEMPT_PATH = ROOT / "docs" / "词缀库" / "无需实现.json"
STATUS_DOC_PATH = ROOT / "docs" / "词缀库" / "词缀实现状态.md"
UNIMPL_DOC_PATH = ROOT / "docs" / "未实现词缀清单.md"
CATEGORY_MAP_PATH = TOOL_DIR / "category_map.json"
TEMPLATES_DIR = TOOL_DIR / "templates"

LIBS = ["追忆词缀", "天赋词缀", "装备词缀", "高塔序列", "传奇装备", "追忆复苏"]
CATEGORIES = [
    "回复 / 返还 / 格挡 / 减伤 / 免疫",
    "持续伤害 / 异常状态 / 收割 / 加剧",
    "增益 / 减益 / 诅咒 / 战意 / 恶兆 / 资源状态",
    "召唤物 / 魔灵 / 智械 / 宠物 / 幻影",
    "投射物 / 范围 / 近战远程 / 技能形态限定",
    "其他条件 / 触发 / 特殊机制",
    "伤害类型 / 元素转化 / 附加点伤",
    "武器 / 装备部位限定与局部词缀",
    "抗性 / 穿透 / 护甲 / 闪避 / 护盾 / 生命上限",
    "属性 / 属性阈值与转化",
    "暴击 / 双倍 / 幸运 / 攻速施法速度",
    "技能等级 / 英雄特性等级",
]
DEFAULT_CATEGORY = "其他条件 / 触发 / 特殊机制"

STATUS_IMPL = "已实现"
STATUS_UNIMPL = "未实现"
STATUS_EXEMPT = "无需实现"


def fail(msg: str) -> "NoReturn":
    print(f"[gen_affix_status] 错误：{msg}", file=sys.stderr)
    sys.exit(1)


def cell(text: str | None) -> str:
    return (text or "").replace("\r", "").replace("\n", "<br>").replace("|", "\\|").strip()


def load_json(path: Path, label: str):
    if not path.exists():
        fail(f"找不到{label}：{path}")
    try:
        return json.loads(path.read_text(encoding="utf-8-sig"))
    except json.JSONDecodeError as exc:
        fail(f"{label}不是合法 JSON：{path}（{exc}）")


def load_exemptions(report_ids: set[str]) -> dict[str, dict]:
    data = load_json(EXEMPT_PATH, "人工豁免源")
    if not isinstance(data, list):
        fail(f"{EXEMPT_PATH} 顶层必须是 JSON 数组")
    result: dict[str, dict] = {}
    for i, item in enumerate(data):
        where = f"{EXEMPT_PATH.name}[{i}]"
        if not isinstance(item, dict):
            fail(f"{where} 必须是对象（含 id / reason / added_at）")
        eid = item.get("id")
        if not isinstance(eid, str) or not eid.strip():
            fail(f"{where} 缺少非空字符串字段 id")
        eid = eid.strip()
        reason = item.get("reason")
        if not isinstance(reason, str) or not reason.strip():
            fail(f"{where}（{eid}）缺少非空字符串字段 reason（说明为何无需实现）")
        added_at = item.get("added_at")
        if not isinstance(added_at, str) or not added_at.strip():
            fail(f"{where}（{eid}）缺少非空字符串字段 added_at（YYYY-MM-DD）")
        if eid in result:
            fail(f"无需实现.json 中 id 重复：{eid}")
        if eid not in report_ids:
            fail(f"无需实现.json 中 id 不存在于词缀库（分析器报告）：{eid}")
        result[eid] = item
    return result


def part_of(category: str) -> str:
    return (category or "").split(" · ", 1)[0].strip()


def suffix_of(category: str) -> str:
    parts = (category or "").split(" · ", 1)
    return parts[1].strip() if len(parts) > 1 else ""


def merge_by_name(items: list[dict]) -> list[list[dict]]:
    """同一来源库内按名称合并（典型场景：力量/敏捷/智慧同部位的同名词缀）。

    仅合并显示行，不改动统计口径：调用方仍按原始条目数统计。
    """
    groups: dict[str, list[dict]] = collections.OrderedDict()
    for e in items:
        groups.setdefault(e["Name"], []).append(e)
    return list(groups.values())


def merged_row(n: int, grp: list[dict]) -> str:
    first = grp[0]
    ids = "<br>".join(f"`{e['Id']}`" for e in grp)
    cats = list(dict.fromkeys(cell(e["Category"]) for e in grp if cell(e["Category"])))
    parts = list(dict.fromkeys(part_of(e["Category"]) for e in grp if part_of(e["Category"])))
    suffixes = list(dict.fromkeys(suffix_of(e["Category"]) for e in grp if suffix_of(e["Category"])))
    if len(suffixes) <= 1:
        cat_text = " / ".join(parts) if parts else cell(first["Category"])
        if suffixes:
            cat_text += " · " + suffixes[0]
    else:
        cat_text = "<br>".join(cats)
    tiers = "<br>".join(dict.fromkeys(cell(e["TierText"]) for e in grp))
    distinct_texts = list(dict.fromkeys(cell(e["EffectText"]) for e in grp))
    if len(distinct_texts) == 1:
        texts = distinct_texts[0]
    else:
        # 不同部位的同名词缀数值不同时，按「部位：文本」逐组展示，避免丢失对应关系
        by_text: dict[str, list[str]] = collections.OrderedDict()
        for e in grp:
            by_text.setdefault(cell(e["EffectText"]), []).append(part_of(e["Category"]) or cell(e["Category"]))
        texts = "<br>".join(
            f"{' / '.join(list(dict.fromkeys(ps)))}：{txt}" for txt, ps in by_text.items()
        )
    merge_note = f"{len(grp)} 条" + (f"（{len(parts)} 个部位）" if len(parts) > 1 else "")
    return (
        f"| {n} | {ids} | {cell(first['Name'])} | {cell(cat_text)} | {merge_note} "
        f"| {tiers} | {texts} | {first['_cat']} |"
    )


def fallback_category(entry: dict) -> str:
    text = entry.get("EffectText", "") + " " + entry.get("Name", "")
    rules = [
        ("其他条件 / 触发 / 特殊机制", ["迸发"]),
        ("持续伤害 / 异常状态 / 收割 / 加剧", ["持续", "点燃", "凋零", "创伤", "加剧", "收割", "异常"]),
        ("召唤物 / 魔灵 / 智械 / 宠物 / 幻影", ["召唤物", "魔灵", "智械", "幻影", "哨卫", "宠物"]),
        ("暴击 / 双倍 / 幸运 / 攻速施法速度", ["暴击", "双倍", "幸运", "攻击速度", "施法速度"]),
        ("技能等级 / 英雄特性等级", ["技能等级", "英雄特性等级", "特性等级"]),
        ("抗性 / 穿透 / 护甲 / 闪避 / 护盾 / 生命上限", ["抗性", "穿透", "护甲", "闪避", "护盾", "生命上限", "屏障"]),
        ("属性 / 属性阈值与转化", ["力量", "敏捷", "智慧", "属性"]),
        ("回复 / 返还 / 格挡 / 减伤 / 免疫", ["回复", "返还", "格挡", "减伤", "免疫", "受到", "恢复"]),
        ("武器 / 装备部位限定与局部词缀", ["该装备", "武器", "饰品"]),
        ("伤害类型 / 元素转化 / 附加点伤", ["伤害", "元素", "物理", "火焰", "冰冷", "闪电", "腐蚀", "点伤"]),
    ]
    for cat, kws in rules:
        if any(k in text for k in kws):
            return cat
    return DEFAULT_CATEGORY


def build_status_doc(entries: list[dict], exempt: dict[str, dict], today: str, context_note: str) -> str:
    total = len(entries)
    by_status = collections.OrderedDict((s, []) for s in (STATUS_IMPL, STATUS_UNIMPL, STATUS_EXEMPT))
    for e in entries:
        status = e["_status"]
        by_status[status].append(e)
    if sum(len(v) for v in by_status.values()) != total:
        fail(f"分类计数之和 {sum(len(v) for v in by_status.values())} != 总数 {total}")

    lines: list[str] = []
    lines.append("# 词缀库实现状态")
    lines.append("")
    lines.append(f"> 生成日期：{today}；由 `tools/affix_audit/gen_affix_status.py` 自动生成，**请勿手改**。  ")
    lines.append(
        f"> 数据源：`tools/affix_audit/out/current_report.json`（`AffixAudit` 分析器，{context_note}）+ `docs/词缀库/无需实现.json`（唯一人工豁免源）。  "
    )
    lines.append(
        "> 分类优先级：**无需实现**（人工豁免） > **未实现**（分析器判定所有上下文均未参与） > **已实现**（至少 1 组计算上下文参与）。  "
    )
    lines.append(
        "> 指定某条词缀「无需实现」：只向 `docs/词缀库/无需实现.json` 追加条目（`id` / `reason` / `added_at`），然后重跑生成器；不要手改本文件。  "
    )
    lines.append("> 判定口径详见 `docs/未实现词缀清单.md` 第一节；同源生成的未实现清单（仅「未实现」类）见根目录 `docs/未实现词缀清单.md`。")
    lines.append("")

    lines.append("## 总览")
    lines.append("")
    lines.append("| 分类 | 条数 | 占比 |")
    lines.append("| --- | ---: | ---: |")
    for s in (STATUS_IMPL, STATUS_UNIMPL, STATUS_EXEMPT):
        n = len(by_status[s])
        lines.append(f"| {s} | {n} | {n / total * 100:.1f}% |")
    lines.append(f"| **合计** | **{total}** | **100.0%** |")
    lines.append("")
    lines.append(
        f"计数校验：{len(by_status[STATUS_IMPL])} + {len(by_status[STATUS_UNIMPL])} + {len(by_status[STATUS_EXEMPT])} = {total}（与词缀库总数一致）。"
    )
    lines.append("")

    lines.append("### 按来源库分布")
    lines.append("")
    lines.append("| 来源库 | 总数 | 已实现 | 未实现 | 无需实现 |")
    lines.append("| --- | ---: | ---: | ---: | ---: |")
    for lib in LIBS:
        items = [e for e in entries if e["Library"] == lib]
        c = collections.Counter(e["_status"] for e in items)
        lines.append(
            f"| {lib} | {len(items)} | {c[STATUS_IMPL]} | {c[STATUS_UNIMPL]} | {c[STATUS_EXEMPT]} |"
        )
    lines.append(
        f"| **合计** | **{total}** | **{len(by_status[STATUS_IMPL])}** | **{len(by_status[STATUS_UNIMPL])}** | **{len(by_status[STATUS_EXEMPT])}** |"
    )
    lines.append("")

    def status_section(heading: str, status: str, note_help: str) -> None:
        items = by_status[status]
        lines.append(f"## {heading}")
        lines.append("")
        lines.append(f"共 **{len(items)}** 条。{note_help}")
        lines.append("")
        lines.append("| id | source | name | text | status | note |")
        lines.append("| --- | --- | --- | --- | --- | --- |")
        for e in items:
            if status == STATUS_IMPL:
                if e.get("SpecialExcluded"):
                    special_via = e.get("Via", "")
                    special_label = {
                        "special-slot-unlock": "槽位解锁",
                        "special-memory-trait-level": "追忆绑定特性等级（MemoryState.TraitLevelFlat）",
                        "special-aura-specific": "专属光环效果（AuraEffectBonus，需 BuildAffixListBuilder 装备对应光环）",
                        "special-passive-aura-grant": "被动光环行授予辅助（GrantedSupportAffixResolver，需 BuildAffixListBuilder 技能页被动行）",
                        "special-config-layer-state": "配置页层数直接生效（入定 / 王权 / 樊笼层数按配置页勾选与层数计算，词缀只描述层数来源、不自动改层数）",
                    }.get(special_via, special_via)
                    note = f"特殊实现：{special_label}"
                else:
                    note = f"参与上下文：{e.get('Via', '')}"
            elif status == STATUS_EXEMPT:
                note = exempt[e["Id"]]["reason"]
            else:
                note = "-"
            lines.append(
                f"| `{e['Id']}` | {cell(e['Library'])} | {cell(e['Name'])} | {cell(e['EffectText'])} | {status} | {cell(note)} |"
            )
        lines.append("")

    status_section(
        STATUS_IMPL,
        STATUS_IMPL,
        "分析器在至少一组计算上下文中检测到输出变化；`note` 为首次触发参与的上下文名（或特殊实现标记）。",
    )
    status_section(
        STATUS_UNIMPL,
        STATUS_UNIMPL,
        "分析器在所有计算上下文中均未检测到输出变化；机制类别分布见 `docs/未实现词缀清单.md`。",
    )
    status_section(
        STATUS_EXEMPT,
        STATUS_EXEMPT,
        "人工在 `docs/词缀库/无需实现.json` 中标记为无需实现；`note` 为豁免原因（即使分析器判定已参与，也优先归入本类）。",
    )
    return "\n".join(lines) + "\n"


def build_unimplemented_doc(
    entries: list[dict],
    category_map: dict[str, str],
    exempt: dict[str, dict],
    today: str,
    context_note: str,
) -> tuple[str, int]:
    total = len(entries)
    c_all = collections.Counter(e["_status"] for e in entries)
    un = [e for e in entries if e["_status"] == STATUS_UNIMPL]

    intro_path = TEMPLATES_DIR / "unimplemented_intro.md"
    appendix_path = TEMPLATES_DIR / "unimplemented_appendix.md"
    if not intro_path.exists() or not appendix_path.exists():
        fail(f"缺少模板文件：{TEMPLATES_DIR}")
    sec1 = intro_path.read_text(encoding="utf-8").rstrip("\n")
    sec5 = appendix_path.read_text(encoding="utf-8").rstrip("\n")
    ctx_count = context_note.split(" ", 1)[0]
    sec1 = sec1.replace("{context_count}", ctx_count)

    # 主要机制类别：优先 category_map，缺失则关键词回退
    fallback_used = []
    for e in un:
        cat = category_map.get(e["Id"]) or fallback_category(e)
        if cat not in CATEGORIES:
            cat = DEFAULT_CATEGORY
        if e["Id"] not in category_map:
            fallback_used.append(e["Id"])
        e["_cat"] = cat

    header_lines = [
        "# 词缀库未实现词缀清单",
        "",
        f"> 生成日期：{today}；由 `tools/affix_audit/gen_affix_status.py` 从分析器报告（{context_note}）与 `docs/词缀库/无需实现.json` 同源生成，**请勿手改**。  ",
        f"> 词缀库（`AffixCatalogBuilder.Build`）共 **{total}** 条（6 个真实来源：追忆 / 天赋 / 装备 / 高塔序列 / 传奇装备 / 追忆复苏）；其中已实现 **{c_all[STATUS_IMPL]}**、未实现 **{c_all[STATUS_UNIMPL]}**、无需实现 **{c_all[STATUS_EXEMPT]}**。完整三分类总表见 `docs/词缀库/词缀实现状态.md`。  ",
        "> 本文件由脚本按程序实际运行结果自动生成，仅列「未实现」类，用于快速定位「装配 / 生效后不参与『计算』Tab 逻辑」的词缀库条目；口径与总表一致，不会出现两份口径。",
        "",
    ]

    sec2: list[str] = []
    sec2.append("## 二、总体统计")
    sec2.append("")
    sec2.append("| 词缀库来源 | 库内总条数 | 已实现条数 | **未实现条数（本清单）** | 无需实现条数 | 未实现占比 |")
    sec2.append("| --- | ---: | ---: | ---: | ---: | ---: |")
    for lib in LIBS:
        all_lib = [e for e in entries if e["Library"] == lib]
        c = collections.Counter(e["_status"] for e in all_lib)
        pct = (c[STATUS_UNIMPL] / len(all_lib) * 100) if all_lib else 0
        sec2.append(
            f"| {lib} | {len(all_lib)} | {c[STATUS_IMPL]} | **{c[STATUS_UNIMPL]}** | {c[STATUS_EXEMPT]} | {pct:.1f}% |"
        )
    sec2.append(
        f"| **合计** | **{total}** | **{c_all[STATUS_IMPL]}** | **{c_all[STATUS_UNIMPL]}** | **{c_all[STATUS_EXEMPT]}** | **{c_all[STATUS_UNIMPL] / total * 100:.1f}%** |"
    )
    sec2.append("")

    leg = [e for e in entries if e["Library"] == "传奇装备"]
    leg_choice = [e for e in leg if "随机词缀" in (e.get("Tags") or [])]
    leg_fixed = [e for e in leg if "随机词缀" not in (e.get("Tags") or [])]
    leg_un = [e for e in leg if e["_status"] == STATUS_UNIMPL]
    leg_un_choice = [e for e in leg_un if "随机词缀" in (e.get("Tags") or [])]
    leg_un_fixed = [e for e in leg_un if "随机词缀" not in (e.get("Tags") or [])]
    rev_un = [e for e in un if e["Library"] == "追忆复苏"]
    rev_un_hero = [e for e in rev_un if "仅限对应英雄及基础特性生效并使用" in (e.get("Tags") or [])]

    sec2.append(
        f"- 传奇装备未实现 {len(leg_un)} 条中：固定词缀 {len(leg_un_fixed)} 条（库内固定共 {len(leg_fixed)} 条），随机词缀候选 {len(leg_un_choice)} 条（库内候选共 {len(leg_choice)} 条）。"
    )
    sec2.append(
        f"- 追忆复苏未实现 {len(rev_un)} 条中，带「仅限对应英雄及基础特性生效并使用」标签的英雄专属词缀有 {len(rev_un_hero)} 条（库内英雄专属中其余已通过专属开关或部分文本参与计算，不在此列）。"
    )
    if exempt:
        sec2.append(
            f"- 人工标记「无需实现」共 {len(exempt)} 条，已从本清单移出（不计入未实现统计），原因见 `docs/词缀库/词缀实现状态.md` 的「无需实现」节。"
        )
    sec2.append("")
    sec2.append(
        "> 历史变化（各轮任务前后数量差）记录在 `已完成任务.md` 完成记录 / `docs/词缀库/词缀实现状态.md` 所在提交的 git 历史中；本文件每次重跑只反映当前代码状态。"
    )
    sec2.append("")

    sec3: list[str] = []
    sec3.append("## 三、按主要机制类别分布")
    sec3.append("")
    sec3.append("| 主要机制类别 | " + " | ".join(LIBS) + " | 合计 |")
    sec3.append("| --- | " + " | ".join("---:" for _ in LIBS) + " | ---: |")
    for cat in CATEGORIES:
        counts = [sum(1 for e in un if e["_cat"] == cat and e["Library"] == lib) for lib in LIBS]
        sec3.append(f"| {cat} | " + " | ".join(str(c) for c in counts) + f" | **{sum(counts)}** |")
    all_counts = [sum(1 for e in un if e["Library"] == lib) for lib in LIBS]
    sec3.append("| **合计** | " + " | ".join(f"**{c}**" for c in all_counts) + f" | **{len(un)}** |")
    sec3.append("")

    sec4: list[str] = []
    merged_groups = {lib: merge_by_name([e for e in un if e["Library"] == lib]) for lib in LIBS}
    display_rows = sum(len(groups) for groups in merged_groups.values())
    sec4.append(f"## 四、逐库完整清单（共 {len(un)} 条，合并显示 {display_rows} 行）")
    sec4.append("")
    sec4.append(
        "以下各表按词缀在 `AffixCatalogBuilder.Build`（即「词缀库」页面）中的原始顺序排列；"
        "**同名词缀但不同部位（如力量 / 敏捷 / 智慧同部位）合并为一行显示**，保留全部词条 ID、部位与词缀文本，"
        "「合并条数」列标明该行对应的原始条目数。合并仅影响显示，**第二、三节及全部统计数量仍按原始条目数计算（共 "
        f"{len(un)} 条）**。多行词缀整行内 `<br>` 显示。"
    )
    sec4.append("")
    for idx, lib in enumerate(LIBS, start=1):
        groups = merged_groups[lib]
        items = [e for e in un if e["Library"] == lib]
        sec4.append(f"### 4.{idx} {lib}（{len(items)} 条，合并显示 {len(groups)} 行）")
        sec4.append("")
        sec4.append("| # | 词条 ID | 名称 | 来源分类 | 合并条数 | 档位 | 词缀文本 | 主要类别 |")
        sec4.append("| ---: | --- | --- | --- | --- | --- | --- | --- |")
        for n, grp in enumerate(groups, start=1):
            sec4.append(merged_row(n, grp))
        sec4.append("")

    doc = (
        "\n".join(header_lines)
        + "\n"
        + sec1
        + "\n\n"
        + "\n".join(sec2)
        + "\n"
        + "\n".join(sec3)
        + "\n"
        + "\n".join(sec4)
        + "\n"
        + sec5
        + "\n"
    )
    if fallback_used:
        print(f"[gen_affix_status] 提示：{len(fallback_used)} 条未实现词缀不在 category_map.json 中，已按关键词回退分类：{fallback_used[:10]}")
    return doc, len(un)


def main() -> None:
    parser = argparse.ArgumentParser(description="生成词缀库三分类文档（T-01）")
    parser.add_argument("--report", default=str(DEFAULT_REPORT), help="AffixAudit 输出 JSON 路径")
    parser.add_argument("--today", default=None, help="生成日期（默认系统日期 YYYY-MM-DD）")
    args = parser.parse_args()

    report_path = Path(args.report)
    if not report_path.is_absolute():
        report_path = (Path.cwd() / report_path).resolve()
    report = load_json(report_path, "分析器报告")
    if not isinstance(report, list) or not report:
        fail(f"分析器报告为空或格式错误：{report_path}")
    for i, e in enumerate(report):
        if not isinstance(e, dict) or not e.get("Id") or e.get("Library") is None:
            fail(f"分析器报告第 {i} 项缺少 Id / Library 字段")

    report_ids = [e["Id"] for e in report]
    dup = [k for k, v in collections.Counter(report_ids).items() if v > 1]
    if dup:
        fail(f"分析器报告中 id 重复：{dup[:5]}")

    exempt = load_exemptions(set(report_ids))
    category_map = load_json(CATEGORY_MAP_PATH, "类别映射")

    for e in report:
        if e["Id"] in exempt:
            e["_status"] = STATUS_EXEMPT
        elif e.get("Participated"):
            e["_status"] = STATUS_IMPL
        else:
            e["_status"] = STATUS_UNIMPL

    total = len(report)
    counts = collections.Counter(e["_status"] for e in report)
    if counts[STATUS_IMPL] + counts[STATUS_UNIMPL] + counts[STATUS_EXEMPT] != total:
        fail("三类计数之和与词缀总数不一致（内部错误）")

    today = args.today or datetime.date.today().isoformat()
    meta_path = report_path.with_name(report_path.stem + ".meta.json")
    context_note = "多上下文参与检测"
    if meta_path.exists():
        try:
            meta = json.loads(meta_path.read_text(encoding="utf-8-sig"))
            n_ctx = meta.get("contexts")
            if isinstance(n_ctx, int) and n_ctx > 0:
                context_note = f"{n_ctx} 组计算上下文参与检测"
        except json.JSONDecodeError:
            pass

    status_doc = build_status_doc(report, exempt, today, context_note)
    STATUS_DOC_PATH.parent.mkdir(parents=True, exist_ok=True)
    STATUS_DOC_PATH.write_text(status_doc, encoding="utf-8", newline="\n")

    unimpl_doc, un_count = build_unimplemented_doc(report, category_map, exempt, today, context_note)
    UNIMPL_DOC_PATH.write_text(unimpl_doc, encoding="utf-8", newline="\n")

    per_lib = []
    for lib in LIBS:
        items = [e for e in report if e["Library"] == lib]
        c = collections.Counter(e["_status"] for e in items)
        per_lib.append(f"  {lib}: total={len(items)} 已实现={c[STATUS_IMPL]} 未实现={c[STATUS_UNIMPL]} 无需实现={c[STATUS_EXEMPT]}")
    print(f"[gen_affix_status] 生成完成：{today}，词缀总数 {total}")
    print(f"  已实现={counts[STATUS_IMPL]}  未实现={counts[STATUS_UNIMPL]}  无需实现={counts[STATUS_EXEMPT]}  合计校验={counts[STATUS_IMPL] + counts[STATUS_UNIMPL] + counts[STATUS_EXEMPT]}")
    print("\n".join(per_lib))
    print(f"  输出：{STATUS_DOC_PATH}")
    print(f"  输出：{UNIMPL_DOC_PATH}（未实现 {un_count} 条）")


if __name__ == "__main__":
    main()
