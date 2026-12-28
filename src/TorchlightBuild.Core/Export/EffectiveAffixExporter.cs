using System.Globalization;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Divinities;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Export;

/// <summary>导出词条的「默认 / 选择」分类口径。</summary>
public enum AffixOriginCategory
{
    /// <summary>玩家在本次模拟中主动加点 / 打造 / 挑选的词条（天赋加点、前缀后缀、随机词缀、神格所选词缀、宿命、校准、技能与辅助、特性点亮等）。</summary>
    Selected,

    /// <summary>随物品 / 英雄 / 技能 / 棱镜 / 契灵固定自带、无需从词缀池挑选的默认词条（固有、基础、传奇固定、基础特性、契约盘默认节点、棱镜基础效果、石板自带效果等）。</summary>
    Default,
}

/// <summary>一次 Excel 导出的统计（总词条行数 / 选择词条数 / 默认词条数）。</summary>
public sealed record EffectiveAffixExportSummary(int AllCount, int SelectedCount, int DefaultCount);

/// <summary>
/// 「计算」页导出所有生效词条到 Excel 的数据构建器（纯函数，不依赖 WPF，便于单元测试）。
/// 词条来源 = <see cref="BuildAffixListBuilder.Build(BuildState)"/> 的全部非空词条（含装备 / 天赋 / 追忆 / 英雄特性 / 技能 / 神格 / 契灵 / 宿命 / 异度棱镜），
/// 并补充主技能自身词缀与主技能挂载辅助技能效果（辅助增伤只作用于当前主技能，不在全局词缀列表中重复列出）。
/// </summary>
public static class EffectiveAffixExporter
{
    public const string CategorySelectedText = "选择词条";
    public const string CategoryDefaultText = "默认词条";

    private static readonly string[] MainColumns =
    {
        "序号", "词条类别", "来源页签", "来源标签", "物品 / 来源", "位置说明",
        "词缀槽位", "档位 / 等级", "词条名称", "词条内容", "通用词缀解析",
    };

    public static EffectiveAffixExportSummary WriteToFile(BuildState state, string filePath, string? skillModeLabel = null)
    {
        IReadOnlyList<XlsxSheet> sheets = BuildWorkbookSheets(state, out EffectiveAffixExportSummary summary, skillModeLabel);
        SimpleXlsxWriter.Write(filePath, sheets);
        return summary;
    }

    public static IReadOnlyList<XlsxSheet> BuildWorkbookSheets(BuildState state, string? skillModeLabel = null)
        => BuildWorkbookSheets(state, out _, skillModeLabel);

    public static IReadOnlyList<XlsxSheet> BuildWorkbookSheets(
        BuildState state, out EffectiveAffixExportSummary summary, string? skillModeLabel = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        BuildAffixList list = BuildAffixListBuilder.Build(state);

        var entries = new List<Entry>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (BuildAffixGroup group in list.Groups)
        {
            foreach (BuildAffixLine line in group.Lines)
            {
                if (line.IsEmpty || string.IsNullOrWhiteSpace(line.Text))
                {
                    continue;
                }

                string category = IsDefaultAffix(group, line) ? CategoryDefaultText : CategorySelectedText;
                string key = string.Join("|", group.SourceTab, group.SourceBadge, group.ItemTitle, line.SlotLabel, category, line.Text);
                if (seen.Add(key))
                {
                    entries.Add(new Entry(category, group.SourceTab, group.SourceBadge, group.ItemTitle, group.ItemSubtitle,
                        line.SlotLabel, line.TierBadge, line.Name, line.Text,
                        line.IncludeInCalculation ? "是" : "否（由特性等专属模块结算）"));
                }
            }
        }

        AppendSelectedSkillExtras(state, list, entries, seen);

        List<IReadOnlyList<string>> allRows = entries.Select((e, i) => e.ToRow(i + 1)).ToList();
        List<IReadOnlyList<string>> selectedRows = entries.Where(e => e.Category == CategorySelectedText).Select((e, i) => e.ToRow(i + 1)).ToList();
        List<IReadOnlyList<string>> defaultRows = entries.Where(e => e.Category == CategoryDefaultText).Select((e, i) => e.ToRow(i + 1)).ToList();

        summary = new EffectiveAffixExportSummary(allRows.Count, selectedRows.Count, defaultRows.Count);
        return new List<XlsxSheet>
        {
            new("全部词条", MainColumns, allRows),
            new("选择的词条", MainColumns, selectedRows),
            new("默认词条", MainColumns, defaultRows),
            new("配置与技能选择", new[] { "类别", "项目", "当前值", "补充说明" }, BuildConfigRows(state, list, skillModeLabel)),
        };
    }

    /// <summary>
    /// 默认 vs 选择词条口径：
    /// 默认 = 装备固有/基础/传奇固定词缀、追忆固有词缀、英雄基础特性、传奇石板自带效果、契灵契约盘默认节点与升阶奖励、棱镜基础效果；
    /// 选择 = 天赋加点与核心、装备前缀/后缀、追忆基础与随机词缀、已点亮特性、激发/光环/诅咒技能效果、主技能自身与辅助技能、神格所选与复制词缀、已安装宿命、棱镜校准词缀。
    /// </summary>
    public static bool IsDefaultAffix(BuildAffixGroup group, BuildAffixLine line)
    {
        string slot = line.SlotLabel;
        if (group.SourceTab == "角色" && group.SourceBadge == "特性")
        {
            return slot == "基础";
        }

        if (group.SourceTab == "装备")
        {
            if (slot.StartsWith("固有", StringComparison.Ordinal) || slot.StartsWith("基础", StringComparison.Ordinal))
            {
                return true;
            }

            return line.Name == "传奇词缀";
        }

        if (group.SourceTab == "角色" && group.SourceBadge == "追忆")
        {
            return slot.StartsWith("固有", StringComparison.Ordinal);
        }

        if (group.SourceTab == "神格")
        {
            return slot == "石板效果";
        }

        if (group.SourceTab == "契灵")
        {
            return true;
        }

        if (group.SourceTab == "异度棱镜")
        {
            return slot == "基础效果";
        }

        return false;
    }

    private static void AppendSelectedSkillExtras(
        BuildState state,
        BuildAffixList list,
        List<Entry> entries,
        HashSet<string> seen)
    {
        SkillDatabase db = SkillDatabase.Default;
        SkillLoadout loadout = state.Skills;
        IReadOnlyList<SkillLevelBonusSource> levelSources = SkillLevelResolver.CollectSources(list);

        // 本次模拟主技能：优先取计算页当前所选技能（记录行优先，否则在主动栏查找 id），未选时回退主动第 1 栏
        int mainRow = -1;
        Skill? mainSkill = null;
        if (!string.IsNullOrWhiteSpace(state.SelectedCalculatorSkillId))
        {
            mainSkill = db.Find(state.SelectedCalculatorSkillId);
            if (state.SelectedCalculatorSkillRow is >= 0 and < SkillLoadout.ActiveRowCount
                && string.Equals(loadout.GetSkill(false, state.SelectedCalculatorSkillRow), state.SelectedCalculatorSkillId, StringComparison.Ordinal))
            {
                mainRow = state.SelectedCalculatorSkillRow;
            }
            else
            {
                for (int r = 0; r < SkillLoadout.ActiveRowCount; r++)
                {
                    if (string.Equals(loadout.GetSkill(false, r), state.SelectedCalculatorSkillId, StringComparison.Ordinal))
                    {
                        mainRow = r;
                        break;
                    }
                }
            }
        }

        if (mainSkill is null)
        {
            for (int r = 0; r < SkillLoadout.ActiveRowCount; r++)
            {
                string? id = loadout.GetSkill(false, r);
                if (!string.IsNullOrEmpty(id) && db.Find(id) is { } found)
                {
                    mainSkill = found;
                    mainRow = r;
                    break;
                }
            }
        }

        if (mainSkill is null)
        {
            return;
        }

        int baseLevel = mainRow >= 0 ? loadout.GetSkillLevel(false, mainRow) : SkillLoadout.DefaultSkillLevel;
        int mainLevel = SkillLevelResolver.Resolve(mainSkill, baseLevel, allSources: levelSources, isCoreSkill: mainRow == 0).EffectiveLevel;
        string mainTitle = mainRow >= 0 ? $"主技能 · {mainSkill.Name}" : $"当前主技能 · {mainSkill.Name}";

        foreach (string rawLine in mainSkill.TextAt(mainLevel).Split('\n'))
        {
            string line = rawLine.Trim();
            if (!line.Contains("该技能", StringComparison.Ordinal) || line.Length == 0 || line.EndsWith('：') || line.EndsWith(':'))
            {
                continue;
            }

            string key = string.Join("|", "技能", "主技能自身", mainTitle, line);
            if (seen.Add(key))
            {
                entries.Add(new Entry(CategorySelectedText, "技能", "主技能自身", mainTitle,
                    $"主动栏第 {mainRow + 1} 槽 · 实际 Lv.{mainLevel}（面板 Lv.{baseLevel}）",
                    "技能自身", $"Lv.{mainLevel}", mainSkill.Name, line, "由技能自身规则结算"));
            }
        }

        // 主技能 5 个辅助槽：辅助效果仅作用于当前主技能，按辅助实际等级列出其效果文本
        for (int slot = 0; slot < SkillLoadout.SupportSlotCount; slot++)
        {
            if (mainRow < 0)
            {
                break;
            }

            string? supportId = loadout.GetSupport(false, mainRow, slot);
            if (string.IsNullOrEmpty(supportId) || db.Find(supportId) is not { } support)
            {
                continue;
            }

            int supportBaseLevel = loadout.GetSupportLevel(false, mainRow, slot);
            int supportLevel = SkillLevelResolver.Resolve(support, supportBaseLevel, allSources: levelSources).EffectiveLevel;
            string title = $"{mainSkill.Name} · {support.Name}";
            foreach (string rawLine in support.TextAt(supportLevel).Split('\n'))
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || line.EndsWith('：') || line.EndsWith(':')
                    || line.Contains("无法辅助", StringComparison.Ordinal)
                    || line.Contains("该技能只能", StringComparison.Ordinal)
                    || line.Contains("被辅助技能以", StringComparison.Ordinal)
                    || line.Contains("失去该", StringComparison.Ordinal))
                {
                    continue;
                }

                string key = string.Join("|", "技能", "辅助技能", title, slot.ToString(CultureInfo.InvariantCulture), line);
                if (seen.Add(key))
                {
                    entries.Add(new Entry(CategorySelectedText, "技能", "辅助技能", title,
                        $"辅助槽 {slot + 1} · 实际 Lv.{supportLevel}（面板 Lv.{supportBaseLevel}）",
                        $"辅助 {slot + 1}", $"Lv.{supportLevel}", support.Name, line, "作用于当前主技能"));
                }
            }
        }
    }

    private static List<IReadOnlyList<string>> BuildConfigRows(BuildState state, BuildAffixList list, string? skillModeLabel)
    {
        var rows = new List<IReadOnlyList<string>>();
        void Add(string category, string item, object? value, string note = "")
            => rows.Add(new[] { category, item, Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty, note });

        string yesNo(bool b) => b ? "开启 / 勾选" : "关闭 / 未勾选";
        string num(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        Add("概况", "导出时间", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
        Add("概况", "英雄", state.HeroTraits?.Hero.DisplayName ?? "未选择英雄");
        Add("概况", "角色等级", state.Level);
        Add("概况", "基础力量输入", num(state.Strength), "不含词缀加成");
        Add("概况", "基础敏捷输入", num(state.Dexterity), "不含词缀加成");
        Add("概况", "基础智慧输入", num(state.Intelligence), "不含词缀加成");
        Add("概况", "计算页所选技能", state.SelectedCalculatorSkillId is { } id ? SkillDatabase.Default.Find(id)?.Name ?? id : "未选择",
            state.SelectedCalculatorSkillRow >= 0 ? $"主动栏第 {state.SelectedCalculatorSkillRow + 1} 槽" : string.Empty);
        if (!string.IsNullOrWhiteSpace(skillModeLabel))
        {
            Add("概况", "技能模式", skillModeLabel);
        }

        Add("词条统计", "词缀列表非空词条数（不含主技能/辅助补充行）", list.AffixCount);
        Add("神格与契灵", "已放置神格石板数", state.DivinitySlates.Board.Placements.Count);
        for (int i = 0; i < state.PactSpiritLoadout.BattleSlots.Count; i++)
        {
            var slot = state.PactSpiritLoadout.BattleSlots[i];
            Add("神格与契灵", $"战斗契灵槽 {i + 1}",
                slot.PactSpirit?.Name ?? "空",
                $"升阶档位 {slot.AscensionRank}/3 · 已装命运 {slot.DestinyCount} 个");
        }

        Add("祝福配置", "聚能祝福", yesNo(state.IsFocusBlessingEnabled), $"层数 {state.FocusBlessingStacks}（默认按上限）");
        Add("祝福配置", "坚韧祝福", yesNo(state.IsTenacityBlessingEnabled), $"层数 {state.TenacityBlessingStacks}");
        Add("祝福配置", "灵动祝福", yesNo(state.IsAgilityBlessingEnabled), $"层数 {state.AgilityBlessingStacks}");
        Add("祝福配置", "神赐", yesNo(state.IsDivineGiftEnabled), $"消耗聚能层数 {state.DivineGiftConsumedFocusStacks}");
        Add("状态与战斗", "伤害幸运", yesNo(state.IsDamageLuckyEnabled));
        Add("状态与战斗", "伤害特别幸运", yesNo(state.IsDamageSuperLuckyEnabled));
        Add("状态与战斗", "偏斜层数", state.DeflectionStacks);
        Add("状态与战斗", "强硬层数", state.FortitudeStacks);
        Add("状态与战斗", "静止状态", yesNo(state.IsStationary));
        Add("状态与战斗", "近处战斗", yesNo(state.IsNearEnemyCombat));
        Add("状态与战斗", "暴气状态", yesNo(state.IsBerserk), $"当前怒气 {num(state.Rage)}");
        Add("状态与战斗", "使用手动升温层数", yesNo(state.UseManualHeat), $"手动升温 {num(state.ManualHeatStacks)}");

        Add("怪物配置", "怪物护甲", num(state.MonsterArmor));
        Add("怪物配置", "怪物抗性 %", num(state.MonsterResistancePercent));
        Add("怪物配置", "怪物被冰结", yesNo(state.IsMonsterFrostbitten));
        Add("怪物配置", "怪物被麻痹", yesNo(state.IsMonsterParalyzed), $"麻痹层数 {state.MonsterParalysisStacks}");

        SkillDatabase db = SkillDatabase.Default;
        for (int r = 0; r < SkillLoadout.ActiveRowCount; r++)
        {
            string? skillId = state.Skills.GetSkill(false, r);
            if (string.IsNullOrEmpty(skillId))
            {
                continue;
            }

            string name = db.Find(skillId)?.Name ?? skillId;
            int lv = state.Skills.GetSkillLevel(false, r);
            Add("主动技能栏", $"第 {r + 1} 槽 · {name}", $"面板 Lv.{lv}", FormatSupportSlots(state.Skills, false, r));
        }

        for (int r = 0; r < SkillLoadout.PassiveRowCount; r++)
        {
            string? skillId = state.Skills.GetSkill(true, r);
            if (string.IsNullOrEmpty(skillId))
            {
                continue;
            }

            string name = db.Find(skillId)?.Name ?? skillId;
            int lv = state.Skills.GetSkillLevel(true, r);
            Add("被动技能栏", $"第 {r + 1} 槽 · {name}", $"面板 Lv.{lv}", FormatSupportSlots(state.Skills, true, r));
        }

        return rows;
    }

    private static string FormatSupportSlots(SkillLoadout loadout, bool isPassive, int row)
    {
        SkillDatabase db = SkillDatabase.Default;
        var parts = new List<string>();
        for (int s = 0; s < SkillLoadout.SupportSlotCount; s++)
        {
            string? id = loadout.GetSupport(isPassive, row, s);
            if (string.IsNullOrEmpty(id))
            {
                continue;
            }

            string name = db.Find(id)?.Name ?? id;
            parts.Add($"{s + 1}.{name} (Lv.{loadout.GetSupportLevel(isPassive, row, s)})");
        }

        return parts.Count > 0 ? "辅助：" + string.Join("；", parts) : string.Empty;
    }

    private sealed record Entry(
        string Category,
        string SourceTab,
        string SourceBadge,
        string ItemTitle,
        string Subtitle,
        string SlotLabel,
        string TierBadge,
        string Name,
        string Text,
        string ParseNote)
    {
        public IReadOnlyList<string> ToRow(int index)
            => new[]
            {
                index.ToString(CultureInfo.InvariantCulture), Category, SourceTab, SourceBadge, ItemTitle, Subtitle,
                SlotLabel, TierBadge, Name, Text.Replace("\r\n", "\n"), ParseNote,
            };
    }
}
