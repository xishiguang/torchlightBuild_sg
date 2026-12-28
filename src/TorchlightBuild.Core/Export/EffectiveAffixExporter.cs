using System.Globalization;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Divinities;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.PactSpirits;
using TorchlightBuild.Core.Prisms;
using TorchlightBuild.Core.Skills;
using TorchlightBuild.Core.Talents;

namespace TorchlightBuild.Core.Export;

/// <summary>导出词条的「默认 / 选择」分类口径。</summary>
public enum AffixOriginCategory
{
    /// <summary>玩家在本次模拟中主动加点 / 打造 / 挑选的词条（天赋加点、前缀后缀、随机词缀、神格所选词缀、宿命、校准、技能与辅助、特性点亮等）。</summary>
    Selected,

    /// <summary>随物品 / 英雄 / 技能 / 棱镜 / 契灵固定自带、无需从词缀池挑选的默认词条（固有、基础、传奇固定、基础特性、契约盘默认节点、棱镜基础效果、石板自带效果等）。</summary>
    Default,
}

/// <summary>一次 Excel 导出的统计（总词条行数 / 选择词条数 / 默认词条数 / 生效词条数 / 不生效词条数）。</summary>
public sealed record EffectiveAffixExportSummary(
    int AllCount,
    int SelectedCount,
    int DefaultCount,
    int EffectiveCount = 0,
    int IneffectiveCount = 0);

/// <summary>
/// 「计算」页导出所有词条（含不生效词条）到 Excel 的数据构建器（纯函数，不依赖 WPF，便于单元测试）。
/// 词条来源 = <see cref="BuildAffixListBuilder.Build(BuildState)"/> 的全部非空词条（含装备 / 天赋 / 追忆 / 英雄特性 / 技能 / 神格 / 契灵 / 宿命 / 异度棱镜），
/// 并额外补充本次模拟中已配置但因各种原因未生效、先前未导出的词条：
/// 未点亮英雄特性、已选天赋板未加点节点与未选核心天赋、神格复制超上限无效词条与复制方向说明、
/// 被命运替换的契灵原节点与未达升阶档位的升阶奖励、未激活双生命运、已选未安装棱镜的基础与校准词缀、
/// 非当前主技能的其他主动/被动技能自身效果与其辅助槽效果（辅助只作用于所属技能），以及旧版独立冥王神格实例词缀。
/// 每条词条用「生效状态」（生效 / 不生效）与「生效说明 / 不生效原因」两列标明，便于在 Excel 中筛选。
/// </summary>
public static class EffectiveAffixExporter
{
    public const string CategorySelectedText = "选择词条";
    public const string CategoryDefaultText = "默认词条";
    public const string StatusEffectiveText = "生效";
    public const string StatusIneffectiveText = "不生效";

    private static readonly string[] MainColumns =
    {
        "序号", "词条类别", "生效状态", "来源页签", "来源标签", "物品 / 来源", "位置说明",
        "词缀槽位", "档位 / 等级", "词条名称", "词条内容", "通用词缀解析", "生效说明 / 不生效原因",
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

        // 1. 词缀总览（BuildAffixList）中的全部非空词条：来源均处于已装备/已放置/已激活状态
        foreach (BuildAffixGroup group in list.Groups)
        {
            foreach (BuildAffixLine line in group.Lines)
            {
                if (line.IsEmpty || string.IsNullOrWhiteSpace(line.Text))
                {
                    continue;
                }

                string category = IsDefaultAffix(group, line) ? CategoryDefaultText : CategorySelectedText;
                string parseNote = line.IncludeInCalculation ? "是" : "否（专属模块）";
                string note = line.IncludeInCalculation ? "进入通用词缀池" : "由英雄特性等专属模块结算（不参与通用正则解析）";
                TryAdd(entries, seen, new Entry(
                    category, StatusEffectiveText, group.SourceTab, group.SourceBadge, group.ItemTitle, group.ItemSubtitle,
                    line.SlotLabel, line.TierBadge, line.Name, line.Text, parseNote, note));
            }
        }

        // 2. 本次模拟已配置但不生效 / 先前未列入词缀总览的词条
        AppendUnselectedHeroTraits(state, entries, seen);
        AppendUnselectedTalents(state, entries, seen);
        AppendDivinityIneffective(state, entries, seen);
        AppendPactSpiritIneffective(state, entries, seen);
        AppendInactiveDestinies(state, entries, seen);
        AppendUninstalledPrisms(state, entries, seen);
        AppendSkillAndSupportRows(state, list, entries, seen);

        List<IReadOnlyList<string>> allRows = entries.Select((e, i) => e.ToRow(i + 1)).ToList();
        List<IReadOnlyList<string>> selectedRows = entries.Where(e => e.Category == CategorySelectedText).Select((e, i) => e.ToRow(i + 1)).ToList();
        List<IReadOnlyList<string>> defaultRows = entries.Where(e => e.Category == CategoryDefaultText).Select((e, i) => e.ToRow(i + 1)).ToList();
        int effectiveCount = entries.Count(e => e.Status == StatusEffectiveText);
        int ineffectiveCount = entries.Count(e => e.Status == StatusIneffectiveText);

        summary = new EffectiveAffixExportSummary(allRows.Count, selectedRows.Count, defaultRows.Count, effectiveCount, ineffectiveCount);
        return new List<XlsxSheet>
        {
            new("全部词条", MainColumns, allRows),
            new("选择的词条", MainColumns, selectedRows),
            new("默认词条", MainColumns, defaultRows),
            new("配置与技能选择", new[] { "类别", "项目", "当前值", "补充说明" }, BuildConfigRows(state, list, skillModeLabel, summary)),
        };
    }

    /// <summary>
    /// 默认 vs 选择词条口径：
    /// 默认 = 装备固有/基础/传奇固定词缀、追忆固有词缀、英雄基础特性、传奇石板自带效果、契灵契约盘默认节点与升阶奖励（含被替换/未解锁部分）、棱镜基础效果；
    /// 选择 = 天赋加点与核心（含已选板未点节点/未选核心）、装备前缀/后缀、追忆基础与随机词缀、非基础特性、激发/光环/诅咒技能效果、
    /// 主技能与其他技能自身及辅助技能效果、神格所选与复制词缀、已安装宿命（含未激活）、棱镜校准词缀。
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

    // ==================== 不生效词条补充 ====================

    private static void AppendUnselectedHeroTraits(BuildState state, List<Entry> entries, HashSet<string> seen)
    {
        HeroTraitSelection? selection = state.HeroTraits;
        if (selection is null)
        {
            return;
        }

        foreach (HeroTrait trait in selection.Hero.Traits)
        {
            if (selection.IsActive(trait))
            {
                continue;
            }

            int rank = state.TraitRankFor(trait);
            string text = string.Join("\n", trait.LinesAt(rank));
            if (string.IsNullOrWhiteSpace(text))
            {
                continue;
            }

            string reason = DescribeTraitState(selection.GetState(trait), trait, selection);
            TryAdd(entries, seen, new Entry(
                CategorySelectedText, StatusIneffectiveText, "角色", "特性",
                $"英雄特性 · {selection.Hero.DisplayName}（未点亮/未选择）",
                $"未点亮 / 未选择的特性分支 · {reason}",
                trait.IsBase ? "基础" : $"{trait.RequiredLevel} 级", $"Lv.{rank}", trait.Name, text,
                "否", reason));
        }
    }

    private static string DescribeTraitState(HeroTraitState state, HeroTrait trait, HeroTraitSelection selection)
        => state switch
        {
            HeroTraitState.Available => trait.IsBase || !selection.Hero.IsTree
                ? "同组互斥未选中（未激活）"
                : "满足解锁条件但未点亮",
            HeroTraitState.LevelLocked => $"角色等级不足（需求等级 {trait.RequiredLevel}，当前 {selection.CharacterLevel} 级）",
            HeroTraitState.PrerequisiteLocked => "前置特性尚未点亮",
            HeroTraitState.PointsExhausted => "特性天赋点不足（已用完）",
            HeroTraitState.MemoryLocked => "未携带对应追忆，该需求等级组尚未激活",
            _ => "未点亮 / 未选择",
        };

    private static void AppendUnselectedTalents(BuildState state, List<Entry> entries, HashSet<string> seen)
    {
        for (int slotNumber = 1; slotNumber <= TalentRules.SlotCount; slotNumber++)
        {
            if (state.Talents.GetSlot(slotNumber) is not { } allocation)
            {
                continue;
            }

            string sourceBadge = $"天赋板 {slotNumber}";
            string itemTitle = $"天赋板 {slotNumber} · {allocation.Board.Name}";
            foreach (TalentTreeNode node in allocation.Tree.Nodes)
            {
                int points = allocation.PointsOf(node.Id);
                if (points > 0 || string.IsNullOrWhiteSpace(node.Description))
                {
                    continue;
                }

                TryAdd(entries, seen, new Entry(
                    CategorySelectedText, StatusIneffectiveText, "天赋", sourceBadge, itemTitle,
                    "已选天赋板中未加点的节点（不生效）",
                    TalentTreeRules.KindName(node.Kind), $"0/{node.MaxPoints} 点", node.Name, node.Description,
                    "否", "未投入天赋点（0 点）"));
            }

            foreach (TalentCoreNode core in allocation.Tree.CoreNodes)
            {
                if (allocation.IsCoreSelected(core.Id) || string.IsNullOrWhiteSpace(core.Description))
                {
                    continue;
                }

                TryAdd(entries, seen, new Entry(
                    CategorySelectedText, StatusIneffectiveText, "天赋", sourceBadge, itemTitle,
                    "已选天赋板中未选中的核心天赋（不生效）",
                    "核心天赋", $"{core.RequiredPoints} 门槛", core.Name, core.Description,
                    "否", "未选择该核心天赋（未激活）"));
            }
        }
    }

    private static void AppendDivinityIneffective(BuildState state, List<Entry> entries, HashSet<string> seen)
    {
        DivinityBoardAffixResolution resolution = state.DivinitySlates.Resolve();
        foreach (DivinityPlacedSlate placement in state.DivinitySlates.Board.Placements)
        {
            DivinitySlateAffixResolution? slateResolution = resolution.Slates
                .FirstOrDefault(s => string.Equals(s.Placement.InstanceId, placement.InstanceId, StringComparison.Ordinal));
            if (slateResolution is null)
            {
                continue;
            }

            foreach (DivinityAffixEffect effect in slateResolution.Manual.Concat(slateResolution.Copied))
            {
                if (effect.IsEffective || effect.Reference.IsCopyDirection)
                {
                    continue;
                }

                AddTextLines(entries, seen, effect.Reference.Text, text => new Entry(
                    CategorySelectedText, StatusIneffectiveText, "神格", "神格石板", placement.DisplayName,
                    $"{placement.Kind.ShortName()} · 石板已放置但词条未生效",
                    effect.IsCopied ? "复制（未生效）" : "词缀（未生效）", effect.Reference.KindLabel, placement.DisplayName, text,
                    "否", effect.IneffectiveReason ?? "神格词条未达到生效条件"));
            }

            if (slateResolution.CopyDirection is { } direction)
            {
                string directionText = placement.SlateId == "space_rift"
                    ? direction.SpaceRiftEffectText()
                    : direction.EffectText();
                TryAdd(entries, seen, new Entry(
                    CategorySelectedText, StatusIneffectiveText, "神格", "神格石板", placement.DisplayName,
                    "复制类石板的复制方向选择（配置说明，非属性加成）",
                    "复制方向", "方向", placement.DisplayName, directionText,
                    "否", "复制方向配置说明（本身不产生属性加成，复制结果已单列）"));
            }
        }

        // 旧版独立冥王神格实例（state.Divinities）中填入的词缀不在石板棋盘词缀池内，单独列出并标不生效
        if (state.Divinities.Installed is { } netherInstance)
        {
            for (int i = 0; i < netherInstance.AffixSlots.Count; i++)
            {
                if (netherInstance.AffixSlots[i] is not { } affix)
                {
                    continue;
                }

                AddTextLines(entries, seen, affix.Text, text => new Entry(
                    CategorySelectedText, StatusIneffectiveText, "神格", "冥王神格（独立实例）", netherInstance.DisplayName,
                    "独立冥王神格实例孔位词缀（未接入石板棋盘词缀池）",
                    $"冥王孔位 {i + 1}", affix.Kind.ShortName(), netherInstance.DisplayName, text,
                    "否", "独立冥王神格实例词缀未写入石板棋盘词缀池，当前不参与通用计算"));
            }
        }
    }

    private static void AppendPactSpiritIneffective(BuildState state, List<Entry> entries, HashSet<string> seen)
    {
        foreach (PactSpiritSlot slot in state.PactSpiritLoadout.BattleSlots)
        {
            if (slot.PactSpirit is not { } definition)
            {
                continue;
            }

            int rank = Math.Clamp(slot.AscensionRank, 0, 3);
            string itemTitle = $"{slot.DisplayName} · {definition.Name}";
            string subtitle = $"契灵未生效部分（升阶档位 {rank}/3 · 被命运替换节点）";

            // 一阶升阶奖励：rank>=1 时替换基础外环（基础外环不再生效）；rank<1 时自身未解锁
            if (rank >= 1 && definition.AscensionRewards.Count >= 1)
            {
                if (definition.OuterNode is { } replacedOuter)
                {
                    AddTextLines(entries, seen, string.Join("\n", replacedOuter.EffectLines), text => new Entry(
                        CategoryDefaultText, StatusIneffectiveText, "契灵", slot.DisplayName, itemTitle, subtitle,
                        $"外环 · {replacedOuter.Name}", string.Empty, replacedOuter.Name, text,
                        "否", $"已被一阶升阶奖励替换（升阶档位 {rank}/3，升阶版已生效，基础版不重复叠加）"));
                }
            }
            else if (definition.AscensionRewards.Count >= 1)
            {
                AddTextLines(entries, seen, definition.AscensionRewards[0], text => new Entry(
                    CategoryDefaultText, StatusIneffectiveText, "契灵", slot.DisplayName, itemTitle, subtitle,
                    "外环 · 升阶进攻强化（未解锁）", string.Empty, definition.Name, text,
                    "否", $"当前升阶档位 {rank}/3 未解锁（需 1 阶才生效）"));
            }

            if (rank < 2 && definition.AscensionRewards.Count >= 2)
            {
                AddTextLines(entries, seen, definition.AscensionRewards[1], text => new Entry(
                    CategoryDefaultText, StatusIneffectiveText, "契灵", slot.DisplayName, itemTitle, subtitle,
                    "升阶奖励 · 二阶（未解锁）", string.Empty, definition.Name, text,
                    "否", $"当前升阶档位 {rank}/3 未解锁二阶升阶奖励（需 2 阶）"));
            }

            if (rank < 3 && definition.AscensionRewards.Count >= 3)
            {
                AddTextLines(entries, seen, definition.AscensionRewards[2], text => new Entry(
                    CategoryDefaultText, StatusIneffectiveText, "契灵", slot.DisplayName, itemTitle, subtitle,
                    "升阶奖励 · 三阶（未解锁）", string.Empty, definition.Name, text,
                    "否", $"当前升阶档位 {rank}/3 未解锁三阶升阶奖励（需 3 阶）"));
            }

            foreach (PactContractNodeDefinition node in definition.GainNodes.Where(n => n.IsInnerNode || n.IsMiddleNode))
            {
                if (slot.GetNodeDestiny(node.Index) is not { } destiny)
                {
                    continue;
                }

                AddTextLines(entries, seen, node.EffectText, text => new Entry(
                    CategoryDefaultText, StatusIneffectiveText, "契灵", slot.DisplayName, itemTitle, subtitle,
                    $"{node.RingDisplayName} · {node.Name}", string.Empty, node.Name, text,
                    "否", $"原节点已被命运「{destiny.Name}」替换（被替换的原效果不生效）"));
            }
        }
    }

    private static void AppendInactiveDestinies(BuildState state, List<Entry> entries, HashSet<string> seen)
    {
        PactSpiritLoadout loadout = state.PactSpiritLoadout;
        foreach (InstalledDestiny installed in loadout.InstalledDestinies)
        {
            if (installed.IsActive)
            {
                continue;
            }

            int copies = loadout.CountDestiny(installed.Destiny);
            AddTextLines(entries, seen, string.Join("\n", installed.Destiny.EffectLines), text => new Entry(
                CategorySelectedText, StatusIneffectiveText, "宿命", installed.SlotDisplayName,
                $"{installed.SlotDisplayName} · {installed.Destiny.Name}", installed.LocationText,
                installed.LocationText, string.Empty, installed.Destiny.Name, text,
                "否", $"双生天命需安装 2 个同名命运才激活（当前已安装 {copies} 个，尚未激活）"));
        }
    }

    private static void AppendUninstalledPrisms(BuildState state, List<Entry> entries, HashSet<string> seen)
    {
        foreach (bool inverse in new[] { false, true })
        {
            if (state.Prisms.Get(inverse) is not { IsInstalled: false } instance)
            {
                continue;
            }

            string sourceBadge = instance.IsInverse ? "逆像" : "异度棱镜";
            foreach (string line in instance.Definition.FullBaseEffectText.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                TryAdd(entries, seen, new Entry(
                    CategoryDefaultText, StatusIneffectiveText, "异度棱镜", sourceBadge, instance.Definition.Name,
                    "已选择但尚未安装到天赋板（整体不生效）",
                    "基础效果", string.Empty, instance.Definition.Name, line,
                    "否", "棱镜未安装到天赋板，基础效果不生效"));
            }

            for (int slot = 0; slot < instance.AffixSlots.Count; slot++)
            {
                if (instance.AffixSlots[slot] is not { } affix)
                {
                    continue;
                }

                AddTextLines(entries, seen, affix.Text, text => new Entry(
                    CategorySelectedText, StatusIneffectiveText, "异度棱镜", sourceBadge, instance.Definition.Name,
                    "已选择但尚未安装到天赋板（整体不生效）",
                    $"校准 {slot + 1}", affix.Kind.DisplayName(), instance.Definition.Name, text,
                    "否", "棱镜未安装到天赋板，校准词缀不生效"));
            }
        }
    }

    /// <summary>
    /// 技能与辅助：主技能自身全部效果行与主技能 5 个辅助（生效）；
    /// 其他主动/被动技能中未进入 BuildAffixList 的技能自身效果，以及所有非主技能行挂载的辅助（不生效，因只作用于所属技能）。
    /// </summary>
    private static void AppendSkillAndSupportRows(
        BuildState state,
        BuildAffixList list,
        List<Entry> entries,
        HashSet<string> seen)
    {
        SkillDatabase db = SkillDatabase.Default;
        SkillLoadout loadout = state.Skills;
        IReadOnlyList<SkillLevelBonusSource> levelSources = SkillLevelResolver.CollectSources(list);

        // 计算页当前所选主技能（未选时回退主动第 1 栏起的第一个非空主动技能）
        int mainRow = -1;
        if (!string.IsNullOrWhiteSpace(state.SelectedCalculatorSkillId))
        {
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

        if (mainRow < 0)
        {
            for (int r = 0; r < SkillLoadout.ActiveRowCount; r++)
            {
                if (!string.IsNullOrEmpty(loadout.GetSkill(false, r)))
                {
                    mainRow = r;
                    break;
                }
            }
        }

        for (int pass = 0; pass < 2; pass++)
        {
            bool isPassive = pass == 1;
            int rowCount = isPassive ? SkillLoadout.PassiveRowCount : SkillLoadout.ActiveRowCount;
            string barName = isPassive ? "被动" : "主动";

            for (int row = 0; row < rowCount; row++)
            {
                string? skillId = loadout.GetSkill(isPassive, row);
                if (string.IsNullOrEmpty(skillId) || db.Find(skillId) is not { } skill)
                {
                    continue;
                }

                bool isMain = !isPassive && row == mainRow;
                bool alreadyInGlobalList = isPassive
                    ? skill.HasTag("光环")
                    : skill.HasTag("激发") || skill.HasTag("诅咒");

                int baseLevel = loadout.GetSkillLevel(isPassive, row);
                int level = SkillLevelResolver.Resolve(skill, baseLevel, allSources: levelSources,
                    isCoreSkill: !isPassive && row == 0).EffectiveLevel;
                string levelSubtitle = $"{barName}栏第 {row + 1} 槽 · 实际 Lv.{level}（面板 Lv.{baseLevel}）";

                if (isMain)
                {
                    foreach (string line in skill.TextAt(level).Split('\n').Select(l => l.Trim()).Where(IsExportableSkillLine))
                    {
                        TryAdd(entries, seen, new Entry(
                            CategorySelectedText, StatusEffectiveText, "技能", "主技能自身",
                            $"主技能 · {skill.Name}", levelSubtitle,
                            "技能自身", $"Lv.{level}", skill.Name, line,
                            "由技能自身规则结算", "当前计算主技能自身效果"));
                    }
                }
                else if (!alreadyInGlobalList)
                {
                    string badge = isPassive ? "其他被动技能" : "其他主动技能";
                    string note = isPassive
                        ? "非光环类被动技能且非当前计算主技能，未计入当前主技能词缀结算"
                        : "非当前计算主技能，该技能自身的伤害/效果不计入当前主技能秒伤";
                    foreach (string line in skill.TextAt(level).Split('\n').Select(l => l.Trim()).Where(IsExportableSkillLine))
                    {
                        TryAdd(entries, seen, new Entry(
                            CategorySelectedText, StatusIneffectiveText, "技能", badge,
                            $"{skill.Name}（{barName}栏 {row + 1}）", levelSubtitle + " · 非当前主技能",
                            "技能效果", $"Lv.{level}", skill.Name, line,
                            "未进入当前主技能词缀池", note));
                    }
                }

                // 辅助技能：只强化所属技能。主技能辅助生效；其他技能辅助对当前主技能不生效
                for (int slot = 0; slot < SkillLoadout.SupportSlotCount; slot++)
                {
                    string? supportId = loadout.GetSupport(isPassive, row, slot);
                    if (string.IsNullOrEmpty(supportId) || db.Find(supportId) is not { } support)
                    {
                        continue;
                    }

                    int supportBaseLevel = loadout.GetSupportLevel(isPassive, row, slot);
                    int supportLevel = SkillLevelResolver.Resolve(support, supportBaseLevel, allSources: levelSources).EffectiveLevel;
                    string supportSubtitle = isMain
                        ? $"辅助槽 {slot + 1} · 实际 Lv.{supportLevel}（面板 Lv.{supportBaseLevel}）"
                        : $"{barName}栏 {row + 1} 辅助槽 {slot + 1} · 实际 Lv.{supportLevel}（面板 Lv.{supportBaseLevel}）";

                    foreach (string line in support.TextAt(supportLevel).Split('\n').Select(l => l.Trim()).Where(IsExportableSupportLine))
                    {
                        TryAdd(entries, seen, new Entry(
                            CategorySelectedText,
                            isMain ? StatusEffectiveText : StatusIneffectiveText,
                            "技能",
                            isMain ? "辅助技能" : "其他技能辅助",
                            $"{skill.Name} · {support.Name}",
                            supportSubtitle,
                            $"辅助 {slot + 1}",
                            $"Lv.{supportLevel}",
                            support.Name,
                            line,
                            isMain ? "作用于当前主技能" : "不作用于当前主技能",
                            isMain
                                ? "作用于当前计算主技能"
                                : $"辅助只作用于所属技能「{skill.Name}」，该技能非当前计算主技能，对当前主技能不生效",
                            slot.ToString(CultureInfo.InvariantCulture)));
                    }
                }
            }
        }
    }

    // ==================== 辅助方法 ====================

    private static bool IsExportableSkillLine(string line)
        => line.Length > 0
           && !line.EndsWith('：')
           && !line.EndsWith(':')
           && !line.Contains("失去该", StringComparison.Ordinal);

    private static bool IsExportableSupportLine(string line)
        => IsExportableSkillLine(line)
           && !line.Contains("无法辅助", StringComparison.Ordinal)
           && !line.Contains("该技能只能", StringComparison.Ordinal)
           && !line.Contains("被辅助技能以", StringComparison.Ordinal);

    private static void AddTextLines(
        List<Entry> entries, HashSet<string> seen, string? text, Func<string, Entry> factory)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        foreach (string line in text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            TryAdd(entries, seen, factory(line));
        }
    }

    private static void TryAdd(List<Entry> entries, HashSet<string> seen, Entry entry)
    {
        string key = string.Join("|", entry.SourceTab, entry.SourceBadge, entry.ItemTitle, entry.SlotLabel,
            entry.Category, entry.Status, entry.Text, entry.DedupTag ?? string.Empty);
        if (seen.Add(key))
        {
            entries.Add(entry);
        }
    }

    private static List<IReadOnlyList<string>> BuildConfigRows(
        BuildState state, BuildAffixList list, string? skillModeLabel, EffectiveAffixExportSummary summary)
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

        Add("词条统计", "全部导出词条数（含不生效）", summary.AllCount, "不含空槽位占位行");
        Add("词条统计", "生效词条数", summary.EffectiveCount, "可在「生效状态」列筛选");
        Add("词条统计", "不生效词条数", summary.IneffectiveCount, "未点亮/未加点/被替换/未解锁/超上限/未安装/非主技能等作用域外词条");
        Add("词条统计", "选择词条数", summary.SelectedCount);
        Add("词条统计", "默认词条数", summary.DefaultCount);
        Add("词条统计", "词缀列表非空词条数（不含主技能/辅助及不生效补充行）", list.AffixCount);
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
        string Status,
        string SourceTab,
        string SourceBadge,
        string ItemTitle,
        string Subtitle,
        string SlotLabel,
        string TierBadge,
        string Name,
        string Text,
        string ParseNote,
        string Note,
        string? DedupTag = null)
    {
        public IReadOnlyList<string> ToRow(int index)
            => new[]
            {
                index.ToString(CultureInfo.InvariantCulture), Category, Status, SourceTab, SourceBadge, ItemTitle, Subtitle,
                SlotLabel, TierBadge, Name, Text.Replace("\r\n", "\n"), ParseNote, Note,
            };
    }
}
