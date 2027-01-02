using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Divinities;
using TorchlightBuild.Core.Equipment;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Memories;
using TorchlightBuild.Core.PactSpirits;
using TorchlightBuild.Core.Prisms;
using TorchlightBuild.Core.Skills;
using TorchlightBuild.Core.Talents;

namespace TorchlightBuild.Core.Items;

/// <summary>
/// 「计算」页词缀总览里的一条词缀（既在右侧展示，也供左侧各计算行解析关联与来源明细）。
/// 对应物品上的一个词条位：基础 / 固有 1 / 固有 2 / 随机 1 / 随机 2；未选词缀时 <see cref="IsEmpty"/> 为 true。
/// </summary>
public sealed record BuildAffixLine(
    string SlotLabel,
    string TierBadge,
    string Name,
    string Text,
    bool IsEmpty,
    bool IncludeInCalculation = true,
    string? CalculationText = null)
{
    /// <summary>是否显示档位徽标（空位没有徽标）。</summary>
    public bool HasTierBadge => !string.IsNullOrEmpty(TierBadge);

    /// <summary>计算用文本：未指定时等同原文 <see cref="Text"/>；契灵状态层数词缀会改写为满层数值（展示仍用原文）。</summary>
    public string EffectiveCalculationText => string.IsNullOrWhiteSpace(CalculationText) ? Text : CalculationText;
}

/// <summary>
/// 词缀总览里的一个物品分组：列出该物品上的全部词缀位（含未选择的空位）。
/// </summary>
public sealed record BuildAffixGroup(
    string SourceTab,
    string SourceBadge,
    string ItemTitle,
    string ItemSubtitle,
    string AccentHex,
    IReadOnlyList<BuildAffixLine> Lines)
{
    /// <summary>该分组实际列出的词缀条数（不含空位）。</summary>
    public int AffixCount => Lines.Count(l => !l.IsEmpty);

    /// <summary>该分组的空位数量。</summary>
    public int EmptySlotCount => Lines.Count(l => l.IsEmpty);

    /// <summary>装备分组对应的装备分类（非装备分组为 <c>null</c>）；用于「从盾牌 / 所有防具获得」按分类定位目标装备。</summary>
    public EquipmentCategory? Category { get; init; }
}

/// <summary>
/// 词缀总览的第一级：来源页签（如「角色」「装备」），其下挂该页签里的全部实际物品。
/// </summary>
public sealed record BuildAffixTab(
    string TabLabel,
    IReadOnlyList<BuildAffixGroup> Groups)
{
    /// <summary>该页签下的物品数量。</summary>
    public int ItemCount => Groups.Count;

    /// <summary>该页签下已选词缀总数（不含空位）。</summary>
    public int AffixCount => Groups.Sum(g => g.AffixCount);

    /// <summary>该页签下的空位数量。</summary>
    public int EmptySlotCount => Groups.Sum(g => g.EmptySlotCount);
}

/// <summary>
/// 一次汇总得到的词缀总览：全部物品分组 + 按来源页签归并的三级结构 + 统计。
/// 三级层次：来源页签（<see cref="Tabs"/>）→ 实际物品（<see cref="BuildAffixTab.Groups"/>）→ 物品上的词条（<see cref="BuildAffixGroup.Lines"/>）。
/// </summary>
public sealed record BuildAffixList(
    IReadOnlyList<BuildAffixGroup> Groups,
    IReadOnlyList<BuildAffixTab> Tabs,
    int ItemCount,
    int AffixCount,
    int EmptySlotCount)
{
    // 仅存在于本轮计算的副本，供所有按激活纠缠数量展开的词条使用。
    internal bool HasClockwork { get; init; }

    /// <summary>空列表（尚未构建或没有任何物品时使用）。</summary>
    public static BuildAffixList Empty { get; } = new(Array.Empty<BuildAffixGroup>(), Array.Empty<BuildAffixTab>(), 0, 0, 0);
}

/// <summary>
/// 词缀总览收集器：把其他页签物品上的全部词缀汇总为 <see cref="BuildAffixList"/>，供「计算」页只读展示。
/// <para>
/// 词缀列表为计算页各行提供统一的词缀输入（生命/护盾/魔力/四抗及 AffixStatCalculator 各行均基于该列表解析）。
/// 三级层次：来源页签（角色 / 装备 …）→ 实际物品 → 物品上的词条。
/// 已接入物品：角色页的 英雄特性（当前生效的特性 = 基础特性 + 已点亮/已选中的特性，每个特性作为一条词条：
/// 档位徽标 `Lv.特性等级`、名称 = 特性名、文本 = 该等级档位的效果文本）与追忆 1 / 2 / 3
/// （槽位 0 未开放，不列出；每个追忆 5 个词条位：基础 1 + 固有 2 + 随机 2）；
/// 装备页当前携带的全部装备（仅已装备槽位，未装备的装备库物品不列出；打造 / 渴瘾装备列固有 + 基础 + 前缀 + 后缀，
/// 传奇装备列固定传奇词缀）；天赋页已选出的天赋词缀（已投入点数的树节点按点数列示，外加已选中的核心天赋，空天赋板不列出）；
/// 技能页当前主技能栏携带的激发（主动，含「激发」标签）与光环（被动，含「光环」标签）技能，按当前等级列出效果文本；
/// 神格棋盘已放置石板（含复制结算与生效上限）、契灵（基础 / 外环 / 未被命运替换的契约盘节点）、宿命（已安装命运）、
/// 异度棱镜与逆像（已安装的基础效果与校准词缀）。
/// 追随者页签尚未接入物品模型，接入后在 <see cref="Build"/> 为每个物品追加一个分组（<see cref="BuildAffixGroup.SourceTab"/> 填对应页签名），
/// 一级页签由 <see cref="Build"/> 按 <see cref="BuildAffixGroup.SourceTab"/> 自动归并。
/// </para>
/// </summary>
public static class BuildAffixListBuilder
{
    private const string MemorySourceTab = "角色";
    private const string TraitSourceTab = "角色";
    private const string TraitSourceBadge = "特性";
    private const string EquipmentSourceTab = "装备";
    private const string TalentSourceTab = "天赋";
    private const string SkillSourceTab = "技能";
    private const string DivinitySourceTab = "神格";
    private const string PactSpiritSourceTab = "契灵";
    private const string DestinySourceTab = "宿命";
    private const string PrismSourceTab = "异度棱镜";
    private const string TraitAccentHex = "#F6D58E";
    private const string InspirationAccentHex = "#E8C478";
    private const string AuraAccentHex = "#58C6FF";
    private const string CurseAccentHex = "#C478F2";
    private const string ProtectionAccentHex = "#58D6A4";
    private const string FocusAccentHex = "#7ED0B8";
    private const string MagusAccentHex = "#D08CFF";
    private const string TalentAccentHex = "#B38CFF";
    private const string DivinityAccentHex = "#C478F2";
    private const string PactSpiritAccentHex = "#58C6FF";
    private const string DestinyAccentHex = "#E8C478";
    private const string PrismAccentHex = "#7C8CFF";

    /// <summary>
    /// 是否为「角色 · 英雄特性」分组：该分组文本由 <see cref="Calculation.HeroTraitEffectBuilder"/> 按特性节点精确解析，
    /// 通用词缀正则 / 专项计算器需跳过它，避免特性条件文本被当作常驻词缀误算。
    /// </summary>
    public static bool IsHeroTraitGroup(BuildAffixGroup group)
        => group is not null && group.SourceTab == TraitSourceTab && group.SourceBadge == TraitSourceBadge;

    public static BuildAffixList Build(BuildState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        var groups = new List<BuildAffixGroup>();

        // 角色页 · 英雄特性（基础特性 + 已选择特性，每个特性一条词条）
        BuildAffixGroup? traitGroup = BuildTraitGroup(state);
        if (traitGroup is not null)
        {
            groups.Add(traitGroup);
        }

        // 角色页 · 追忆 0（追忆复苏后的基础特性槽）与追忆 1 / 2 / 3
        if (state.Memories.BaseTraitMemory is { } baseTraitMemory)
        {
            groups.Add(BuildMemoryGroup(baseTraitMemory, isBaseTraitSlot: true));
        }

        foreach (MemoryState memory in state.Memories.All)
        {
            groups.Add(BuildMemoryGroup(memory));
        }

        // 装备页 · 当前携带的装备（按 10 个槽位顺序）
        for (int slot = 0; slot < EquipmentLoadout.SlotCount; slot++)
        {
            if (state.Equipment.GetEquipped(slot) is { } item)
            {
                groups.Add(BuildEquipmentGroup(slot, item));
            }
        }

        // 天赋页 · 已选出的天赋词缀（已加点节点 + 已选核心天赋）
        for (int slotNumber = 1; slotNumber <= TalentRules.SlotCount; slotNumber++)
        {
            if (state.Talents.GetSlot(slotNumber) is { } allocation)
            {
                BuildAffixGroup? talentGroup = BuildTalentGroup(slotNumber, allocation);
                if (talentGroup is not null)
                {
                    groups.Add(talentGroup);
                }
            }
        }

        // 技能页 · 当前携带的激发（主动，带「激发」标签）与光环（被动，带「光环」标签）技能效果：
        // 文本按技能实际等级（面板等级 + 词缀「+N XX技能等级」加成）读取，需在其余分组构建完成后插入（位置保持在天赋之后、神格之前）
        int skillGroupInsertIndex = groups.Count;

        // 神格页 · 24 格棋盘已放置石板的生效词条与石板自带效果
        groups.AddRange(BuildDivinityGroups(state));

        // 契灵页 · 契灵基础 / 外环 / 未被命运替换的契约盘节点
        groups.AddRange(BuildPactSpiritGroups(state));

        // 契灵页 · 已安装并生效的命运（宿命）
        groups.AddRange(BuildDestinyGroups(state));

        // 天赋页 · 已安装的异度棱镜 / 逆像基础效果与校准词缀
        groups.AddRange(BuildPrismGroups(state));

        var skillLevelBasis = new BuildAffixList(groups.ToList(), Array.Empty<BuildAffixTab>(), 0, 0, 0);
        // 授予辅助（R11 / T-12）：技能分组构建前先从其余分组解析，供被动光环行的「有效辅助视图」合并词缀授予辅助
        IReadOnlyList<GrantedSupportGrant> grantedSupports = GrantedSupportAffixResolver.Resolve(skillLevelBasis);
        groups.InsertRange(skillGroupInsertIndex, BuildSkillGroups(state, skillLevelBasis, grantedSupports));

        int itemCount = groups.Count;
        int affixCount = groups.Sum(g => g.AffixCount);
        int emptyCount = groups.Sum(g => g.EmptySlotCount);

        // 第一级按来源页签归并（保持物品出现顺序：角色在前，后续接入的页签按追加顺序排列）
        List<BuildAffixTab> tabs = groups
            .GroupBy(g => g.SourceTab)
            .Select(g => new BuildAffixTab(g.Key, g.ToList()))
            .ToList();

        return new BuildAffixList(groups, tabs, itemCount, affixCount, emptyCount);
    }

    /// <summary>
    /// 装备页「查看明细」用：按 10 个槽位顺序返回当前已装备装备的词缀分组（复用计算页词缀列表的装备分组规则，
    /// 含固有 / 基础 / 前缀 / 后缀 / 传奇固定词缀 / 高塔序列 / 调香 / 缝合传奇词缀与档位徽标）。
    /// </summary>
    public static IReadOnlyList<BuildAffixGroup> BuildEquippedEquipmentGroups(EquipmentLoadout loadout)
    {
        ArgumentNullException.ThrowIfNull(loadout);
        var groups = new List<BuildAffixGroup>();
        for (int slot = 0; slot < EquipmentLoadout.SlotCount; slot++)
        {
            if (loadout.GetEquipped(slot) is { } item)
            {
                groups.Add(BuildEquipmentGroup(slot, item));
            }
        }

        return groups;
    }

    /// <summary>
    /// 角色页 · 英雄特性分组：把当前生效的特性（基础特性 + 已点亮 / 已选中的特性）逐个做成词条。
    /// 尚未选择英雄（<see cref="BuildState.HeroTraits"/> 为 null）或没有任何生效特性时不生成分组。
    /// </summary>
    private static BuildAffixGroup? BuildTraitGroup(BuildState state)
    {        HeroTraitSelection? selection = state.HeroTraits;
        if (selection is null)
        {
            return null;
        }

        Hero hero = selection.Hero;
        IReadOnlyList<HeroTrait> active = selection.ActiveTraits;
        if (active.Count == 0)
        {
            return null;
        }

        var lines = new List<BuildAffixLine>(active.Count);
        foreach (HeroTrait trait in active)
        {
            int rank = state.TraitRankFor(trait);
            lines.Add(new BuildAffixLine(
                SlotLabel: TraitSlotLabel(trait),
                TierBadge: $"Lv.{rank}",
                Name: trait.Name,
                Text: string.Join("\n", trait.LinesAt(rank)),
                IsEmpty: false,
                IncludeInCalculation: false));
        }

        int selectedCount = active.Count(t => !t.IsBase);
        string subtitle = $"{(hero.IsTree ? "树状特性" : "四选一特性")} · 基础特性 + 已点亮 {selectedCount} 个 · 生效 {active.Count} 个";

        return new BuildAffixGroup(
            SourceTab: TraitSourceTab,
            SourceBadge: TraitSourceBadge,
            ItemTitle: $"英雄特性 · {hero.DisplayName}",
            ItemSubtitle: subtitle,
            AccentHex: TraitAccentHex,
            Lines: lines);
    }

    private static string TraitSlotLabel(HeroTrait trait) => trait.IsBase ? "基础" : $"{trait.RequiredLevel} 级";

    private static BuildAffixGroup BuildMemoryGroup(MemoryState memory, bool isBaseTraitSlot = false)
    {
        string rarityName = memory.Rarity.DisplayName();
        string colorName = memory.Rarity.ColorName();
        string subtitle = $"{rarityName}（{colorName}）· {memory.Level} 级";
        if (memory.TraitLevelBonus > 0)
        {
            subtitle += isBaseTraitSlot
                ? $" · 基础特性等级 +{memory.TraitLevelBonus}"
                : $" · 特性等级 +{memory.TraitLevelBonus}";
        }

        if (isBaseTraitSlot && memory.BaseAndRandomValueScale < 1.0 - 1e-9)
        {
            double reduction = (1.0 - memory.BaseAndRandomValueScale) * 100.0;
            subtitle += $" · 复苏 -{reduction.ToString("0.##", CultureInfo.InvariantCulture)}%";
        }

        if (memory.HasBaseAttributeBonus20)
        {
            subtitle += $" · 基础属性 +{MemoryRules.BaseAttributeBonusPercent}%";
        }

        var lines = new List<BuildAffixLine>(5);

        // 基础词条（1 条）：档位随追忆稀有度变化（稀有 / 卓越 / 至臻），文本取当前稀有度对应档位
        MemoryAffixRef? baseAffix = memory.BaseAffix;
        lines.Add(baseAffix is null
            ? EmptyLine(MemoryAffixSlot.Base, 0)
            : new BuildAffixLine(
                SlotLabel: SlotLabel(MemoryAffixSlot.Base, 0),
                TierBadge: memory.BaseAffixTierLabel ?? string.Empty,
                Name: baseAffix.Definition.Name,
                Text: memory.BaseAffixText,
                IsEmpty: false));

        // 固有词条（2 条）+ 随机词条（2 条）
        for (int i = 0; i < MemoryRules.InherentAffixCount; i++)
        {
            lines.Add(LineOf(MemoryAffixSlot.Inherent, i, memory.InherentAffixes[i], memory));
        }

        for (int i = 0; i < MemoryRules.RandomAffixCount; i++)
        {
            lines.Add(LineOf(MemoryAffixSlot.Random, i, memory.RandomAffixes[i], memory));
        }

        return new BuildAffixGroup(
            SourceTab: MemorySourceTab,
            SourceBadge: "追忆",
            ItemTitle: isBaseTraitSlot ? $"追忆 0 · 基础特性追忆（{memory.Kind.ShortName()}）" : $"追忆 {memory.Slot} · {memory.Kind.DisplayName()}",
            ItemSubtitle: subtitle,
            AccentHex: memory.Rarity.ColorHex(),
            Lines: lines);
    }

    private static BuildAffixLine LineOf(MemoryAffixSlot slot, int index, MemoryAffixRef? affix, MemoryState? memory = null)
    {
        if (affix is null)
        {
            return EmptyLine(slot, index);
        }

        return new BuildAffixLine(
            SlotLabel: SlotLabel(slot, index),
            TierBadge: affix.TierBadge,
            Name: affix.Definition.Name,
            Text: memory is null ? affix.DisplayText : memory.EffectiveAffixDisplayText(affix),
            IsEmpty: false);
    }

    private static BuildAffixLine EmptyLine(MemoryAffixSlot slot, int index)
        => new(SlotLabel(slot, index), TierBadge: string.Empty, Name: "未选择", Text: string.Empty, IsEmpty: true);

    private static string SlotLabel(MemoryAffixSlot slot, int index) => slot switch
    {
        MemoryAffixSlot.Base => "基础",
        MemoryAffixSlot.Inherent => $"固有 {index + 1}",
        MemoryAffixSlot.Random => $"随机 {index + 1}",
        _ => slot.DisplayName(),
    };

    /// <summary>
    /// 装备页 · 单件已携带装备分组：传奇装备列出所选 T1 / T0 固定词缀；
    /// 打造 / 渴瘾装备列出基底固有词条 + 已解锁的基础词条位 + 3 前缀 + 3 后缀（未选槽位保留空位）。
    /// </summary>
    private static BuildAffixGroup BuildEquipmentGroup(int slot, EquipmentInstance item)
    {
        string slotName = EquipmentLoadout.SlotName(slot);
        string subtitle = $"{item.Definition.CategoryName} · {item.Base.TypeName} · {item.Rarity.DisplayName()} · 物品等级 {item.ItemLevel}";
        if (item.IsLegendary)
        {
            subtitle += $" · 词缀档位 {item.LegendaryTierSummary}";
        }
        else if (item.IsVorax)
        {
            subtitle += item.StitchedLegendary is { } stitched
                ? $" · 缝合传奇：{stitched.Name}（{item.StitchedLegendaryTierLabel}）"
                : " · 未选缝合传奇";
        }

        var lines = new List<BuildAffixLine>();
        if (item.IsLegendary)
        {
            IReadOnlyList<string> legendaryLines = item.LegendaryAffixLines;
            for (int i = 0; i < legendaryLines.Count; i++)
            {
                bool isPlaceholder = item.Legendary!.Entries[i].Affix is null && !item.Legendary.Entries[i].HasChoiceOptions;
                lines.Add(new BuildAffixLine(
                    SlotLabel: $"词缀 {i + 1}",
                    TierBadge: item.LegendaryEntryTierLabelAt(i),
                    Name: isPlaceholder ? "占位文本" : "传奇词缀",
                    Text: legendaryLines[i],
                    IsEmpty: false));
            }
        }
        else
        {
            for (int i = 0; i < item.InherentAffixes.Count; i++)
            {
                lines.Add(new BuildAffixLine(
                    SlotLabel: $"固有 {i + 1}",
                    TierBadge: string.Empty,
                    Name: "固有词条",
                    Text: item.InherentAffixes[i].Text,
                    IsEmpty: false));
            }

            for (int i = 0; i < item.BaseAffixes.Count; i++)
            {
                if (i < item.MaxBaseAffixCount || item.BaseAffixes[i] is not null)
                {
                    lines.Add(EquipmentAffixLine($"基础 {i + 1}", item.BaseAffixes[i], "基础词条"));
                }
            }

            for (int i = 0; i < EquipmentInstance.CraftedSlotCount; i++)
            {
                lines.Add(EquipmentAffixLine($"前缀 {i + 1}", item.Prefixes[i], "前缀"));
            }

            for (int i = 0; i < EquipmentInstance.CraftedSlotCount; i++)
            {
                lines.Add(EquipmentAffixLine($"后缀 {i + 1}", item.Suffixes[i], "后缀"));
            }
        }

        if (item.TowerSequenceAffix is { } sequenceAffix)
        {
            lines.Add(new BuildAffixLine(
                SlotLabel: "序列",
                TierBadge: sequenceAffix.SequenceName,
                Name: "高塔序列",
                Text: sequenceAffix.Text,
                IsEmpty: false));
        }

        if (item.BlendingRitualAffix is { } blendingAffix)
        {
            lines.Add(new BuildAffixLine(
                SlotLabel: "调香",
                TierBadge: blendingAffix.Type,
                Name: "调香",
                Text: blendingAffix.Text,
                IsEmpty: false));
        }

        return new BuildAffixGroup(
            SourceTab: EquipmentSourceTab,
            SourceBadge: slotName,
            ItemTitle: $"{slotName} · {item.DisplayName}",
            ItemSubtitle: subtitle,
            AccentHex: item.Rarity.ColorHex(),
            Lines: lines)
        {
            Category = item.Definition.Category,
        };
    }

    private static BuildAffixLine EquipmentAffixLine(string slotLabel, EquipmentAffixChoice? choice, string fallbackName)
    {
        if (choice is null)
        {
            return new BuildAffixLine(slotLabel, string.Empty, "未选择", string.Empty, IsEmpty: true);
        }

        string name = choice.Affix.IsStitchedLegendary
            ? "缝合传奇"
            : choice.Affix.Library?.DisplayName() ?? fallbackName;
        return new BuildAffixLine(
            SlotLabel: slotLabel,
            TierBadge: choice.TierLabel,
            Name: name,
            Text: choice.DisplayText,
            IsEmpty: false);
    }

    // 抓取数据把占位变量错误替换成了整段效果文本（如魔力沸腾的「每秒消耗 技能持续时，额外 +10% 法术伤害 魔力」）：
    // 「消耗」后紧跟非数字内容且分句内含逗号即判定为脏行，正常消耗文本（每秒消耗 12 魔力 / 消耗 2% 生命）不会命中。
    private static readonly Regex CorruptedSkillCostPattern = new(
        @"(?:每秒)?消耗\s+(?![\d(+.-])[^，\n]*，",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    private static bool IsSkillAffixEffectLine(string line)
    {
        if (line.Length == 0 || line.EndsWith('：') || line.EndsWith(':'))
        {
            return false;
        }

        // 纯引导 / 失去效果的条件说明（如「魔力降至0时，失去该亢奋效果」）不算增益词缀行
        if (line.Contains("失去该", StringComparison.Ordinal))
        {
            return false;
        }

        return !CorruptedSkillCostPattern.IsMatch(line);
    }

    /// <summary>
    /// 技能页 · 当前主技能栏携带的激发技能（主动技能中含「激发」标签）与光环技能（被动技能中含「光环」标签）分组：
    /// 每个技能一个分组（徽标为「激发」/「光环」，名称为技能名），按该槽位当前**实际技能等级**（面板等级 + 词缀列表中的「+N XX技能等级」加成）取 <see cref="Skill.TextAt"/> 的效果行
    /// （跳过末尾为「：」的引导标题行、抓取错位的重复消耗文本行及「失去该…效果」条件说明），每条效果带 <c>Lv.等级</c> 徽标；
    /// 光环技能的效果数值再按**实际光环效果**（通用光环效果 + 仅作用于该技能的专属光环效果，见 <see cref="AuraEffectBonus"/>）放大后写入文本（后续全部计算自动生效），
    /// 含「光环效果 / 不受光环效果影响」的行原样保留；激发技能不享受光环效果；
    /// 光环行挂载的辅助技能（如光环增幅「被辅助技能 +X% 光环效果」）只放大该光环自身的实际光环效果；
    /// 主动栏带「诅咒」标签的诅咒技能（如胆怯）按实际等级列出效果行（徽标「诅咒」），供诅咒来源判定与诅咒承伤结算；
    /// 主动栏带「防护」标签的防护技能按实际等级列出效果行（徽标「防护」），供防护类减伤 / 格挡 / 闪避等属性行结算（2027-01-01 追加，与激发 / 诅咒同为常驻口径）；
    /// 其余普通主动/被动技能与辅助槽技能不列入全局词缀列表（当前主技能的辅助增伤与投射物数量由 SupportDamageResolver 按作用域单独接入）。
    /// </summary>
    private static IEnumerable<BuildAffixGroup> BuildSkillGroups(
        BuildState state, BuildAffixList skillLevelBasis, IReadOnlyList<GrantedSupportGrant> grantedSupports)
    {
        SkillLoadout loadout = state.Skills;
        IReadOnlyList<SkillLevelBonusSource> levelSources = SkillLevelResolver.CollectSources(skillLevelBasis);
        StatAffixResult genericAuraEffect = AffixStatCalculator.CalculateAuraEffect(skillLevelBasis);
        IReadOnlyList<AuraEffectModifier> specificAuraEffects = AuraEffectBonus.CollectSpecific(skillLevelBasis);
        // 已装备的光环技能名集合（专属「X% AA光环效果」按精密同名规则作用于已装备的同名光环及其精密版本，见 SkillNameRules）
        var equippedAuraNames = new HashSet<string>(StringComparer.Ordinal);
        for (int row = 0; row < SkillLoadout.PassiveRowCount; row++)
        {
            string? passiveId = loadout.GetSkill(true, row);
            if (!string.IsNullOrEmpty(passiveId)
                && SkillDatabase.Default.Find(passiveId) is { } passiveSkill
                && passiveSkill.HasTag("光环"))
            {
                equippedAuraNames.Add(passiveSkill.Name);
            }
        }

        // 激发技能效果行的标签限定过滤（2027-01-01 第四批补充）：按所选主技能（主动栏第 1 槽）的标签过滤
        // （如「近战技能额外 27.5% 伤害」只对带「近战」标签的主技能生效）；不匹配的行保留展示但标记为不参与计算。
        Skill? selectedMainSkill = null;
        string? selectedMainSkillId = loadout.GetSkill(false, 0);
        if (!string.IsNullOrEmpty(selectedMainSkillId))
        {
            selectedMainSkill = SkillDatabase.Default.Find(selectedMainSkillId);
        }

        // 6 passes：0 激发主动（徽标「激发」）、1 光环被动（徽标「光环」）、2 诅咒主动（徽标「诅咒」）、
        // 3 防护主动（徽标「防护」）、4 贯注被动（徽标「贯注」，数值增益行接入计算）、5 魔灵被动（徽标「魔灵」，魔灵之源数值行接入计算）
        for (int pass = 0; pass < 6; pass++)
        {
            bool isPassive = pass is 1 or 4 or 5;
            bool isAuraPass = pass == 1;
            bool isFocusPass = pass == 4;
            bool isMagusPass = pass == 5;
            int rowCount = isPassive ? SkillLoadout.PassiveRowCount : SkillLoadout.ActiveRowCount;
            string tag = pass switch { 1 => "光环", 2 => "诅咒", 3 => "防护", 4 => "贯注", 5 => "魔灵", _ => "激发" };
            string accent = pass switch
            {
                1 => AuraAccentHex,
                2 => CurseAccentHex,
                3 => ProtectionAccentHex,
                4 => FocusAccentHex,
                5 => MagusAccentHex,
                _ => InspirationAccentHex,
            };

            // 被动行辅助（技能页辅助 ∪ 指向该被动栏的词缀授予辅助），供光环 / 魔灵之源放大计算
            List<(Skill Support, int Level)> CollectPassiveRowSupports(int passiveRow)
            {
                var pageSupports = new List<(Skill Support, int Level)>();
                for (int slot = 0; slot < SkillLoadout.SupportSlotCount; slot++)
                {
                    string? pageSupportId = loadout.GetSupport(isPassive: true, passiveRow, slot);
                    if (pageSupportId is null || SkillDatabase.Default.Find(pageSupportId) is not { } pageSupport)
                    {
                        continue;
                    }

                    int pageSupportLevel = SkillLevelResolver.Resolve(
                        pageSupport, loadout.GetSupportLevel(isPassive: true, passiveRow, slot), allSources: levelSources).EffectiveLevel;
                    pageSupports.Add((pageSupport, pageSupportLevel));
                }

                return pageSupports;
            }

            // 扫描目标行：常规为该类技能行；2027-01-02「博闻强识」解锁后，贯注被动也可装在主动技能槽，
            // 故「贯注」分段还要追加主动 5 行（仅当已点出博闻强识，且行内技能带「贯注」标签时命中）。
            var rowTargets = new List<(bool RowIsPassive, int Row)>(rowCount + (isFocusPass ? SkillLoadout.ActiveRowCount : 0));
            for (int row = 0; row < rowCount; row++)
            {
                rowTargets.Add((isPassive, row));
            }

            if (isFocusPass && TalentUnlockRules.AllowsFocusInActiveSlots(state.Talents))
            {
                for (int row = 0; row < SkillLoadout.ActiveRowCount; row++)
                {
                    rowTargets.Add((false, row));
                }
            }

            foreach ((bool rowIsPassive, int row) in rowTargets)
            {
                string? skillId = loadout.GetSkill(rowIsPassive, row);
                if (string.IsNullOrEmpty(skillId) || SkillDatabase.Default.Find(skillId) is not { } skill || !skill.HasTag(tag))
                {
                    continue;
                }

                int baseLevel = loadout.GetSkillLevel(rowIsPassive, row);
                int level = SkillLevelResolver.Resolve(skill, baseLevel, allSources: levelSources,
                    isCoreSkill: !rowIsPassive && row == 0).EffectiveLevel;
                string levelText = skill.TextAt(level);
                List<string> effectLines = levelText
                    .Split('\n')
                    .Select(l => l.Trim())
                    .Where(IsSkillAffixEffectLine)
                    .ToList();

                // 光环技能：实际光环效果 = (100 + 通用普通 + 专属普通 + 光环辅助普通) × 通用额外乘区 × 光环辅助额外乘区；激发/诅咒技能不享受光环效果
                double auraActualPercent = 100;
                double supportNormalAura = 0;
                double supportExtraAura = 1.0;
                double auraStackExtraPercent = 0;
                double spiritSourceFactor = 1.0;
                if (isAuraPass)
                {
                    // 光环行挂载辅助（技能页辅助 ∪ 指向该被动栏的词缀授予辅助，同名取等级高者）只放大该光环自身的实际光环效果
                    List<(Skill Support, int Level)> pageSupports = CollectPassiveRowSupports(row);
                    IReadOnlyList<EffectiveSupport> rowSupports = EffectiveSupportResolver.ResolveForPassiveRow(pageSupports, grantedSupports, row);
                    (supportNormalAura, supportExtraAura) = SupportDamageResolver.ResolveAuraSupportEffect(rowSupports);
                    // 叠层行（如暴虐「每层增益使该技能额外 N% 光环效果，最多增加 M 次」）按满层口径折算为额外光环效果乘区
                    auraStackExtraPercent = ResolveAuraStackExtraPercent(levelText);
                    double totalExtraAura = supportExtraAura * (1 + auraStackExtraPercent / 100.0);
                    double specificPercent = AuraEffectBonus.SumForSkill(specificAuraEffects, skill.Name, equippedAuraNames) + supportNormalAura;
                    auraActualPercent = Math.Max(0, AuraEffectBonus.ResolveActualPercent(genericAuraEffect, specificPercent) * totalExtraAura);
                }
                else if (isMagusPass)
                {
                    // 魔灵之源：按实际「魔灵之源效果」放大（词缀合计 + 该被动行有效辅助「被辅助技能 +N% 提供的魔灵之源效果」）
                    List<(Skill Support, int Level)> pageSupports = CollectPassiveRowSupports(row);
                    IReadOnlyList<EffectiveSupport> rowSupports = EffectiveSupportResolver.ResolveForPassiveRow(pageSupports, grantedSupports, row);
                    StatAffixResult spiritRow = SpiritSourceChannelCalculator.Calculate(skillLevelBasis, rowSupports)[CalcAffixStatRow.SpiritSourceEffect];
                    spiritSourceFactor = Math.Max(0, 1 + spiritRow.ResultValue / 100.0);
                }

                double auraFactor = auraActualPercent / 100.0;
                string? magusSourceLine = isMagusPass ? FindMagusSourceLine(levelText) : null;
                var lines = new List<BuildAffixLine>(effectLines.Count);
                for (int i = 0; i < effectLines.Count; i++)
                {
                    string effectText = isAuraPass ? AuraEffectBonus.ScaleText(effectLines[i], auraFactor) : effectLines[i];
                    bool includeInCalculation;
                    string? calculationText = null;
                    if (isFocusPass)
                    {
                        // 贯注被动：只把「激活贯注，获得增益」的数值增益行接入计算，其余（贯注值 / 触发机制 / 技能说明）仅展示
                        includeInCalculation = IsFocusGainLine(effectLines[i]);
                    }
                    else if (isMagusPass)
                    {
                        // 魔灵被动：只把「魔灵之源」数值行按魔灵之源效果倍率接入计算，其余（召唤描述 / 技能列表 / 重聚等）仅展示
                        includeInCalculation = magusSourceLine is not null
                            && string.Equals(effectLines[i], magusSourceLine, StringComparison.Ordinal);
                        if (includeInCalculation)
                        {
                            calculationText = ConvertMagusSourceLine(effectLines[i], spiritSourceFactor);
                        }
                    }
                    else
                    {
                        includeInCalculation = pass != 0
                            || SkillTagLineFilter.IsApplicable(effectLines[i], selectedMainSkill);
                    }

                    lines.Add(new BuildAffixLine(
                        SlotLabel: $"效果 {i + 1}",
                        TierBadge: $"Lv.{level}",
                        Name: skill.Name,
                        Text: effectText,
                        IsEmpty: false,
                        IncludeInCalculation: includeInCalculation,
                        CalculationText: calculationText));
                }

                string subtitle = $"{(rowIsPassive ? "被动" : "主动")}栏第 {row + 1} 槽 · Lv.{level}";
                if (isAuraPass && Math.Abs(auraActualPercent - 100.0) > 1e-9)
                {
                    subtitle += $" · 实际光环效果 {FormatAuraNumber(auraActualPercent)}%（效果数值 ×{FormatAuraNumber(auraFactor)}）";
                }
                if (isAuraPass && (Math.Abs(supportNormalAura) > 1e-9 || Math.Abs(supportExtraAura - 1.0) > 1e-9))
                {
                    subtitle += $" · 含光环辅助效果（普通 +{FormatAuraNumber(supportNormalAura)}%）";
                }
                if (isAuraPass && auraStackExtraPercent > 0)
                {
                    subtitle += $" · 叠层按满层折算（额外光环效果 +{FormatAuraNumber(auraStackExtraPercent)}%）";
                }
                if (isMagusPass && Math.Abs(spiritSourceFactor - 1.0) > 1e-9)
                {
                    subtitle += $" · 魔灵之源效果 ×{FormatAuraNumber(spiritSourceFactor)}";
                }

                yield return new BuildAffixGroup(
                    SourceTab: SkillSourceTab,
                    SourceBadge: tag,
                    ItemTitle: skill.Name,
                    ItemSubtitle: subtitle,
                    AccentHex: accent,
                    Lines: lines);
            }
        }
    }

    private static readonly Regex AuraStackExtraRegex = new(
        @"每层增益使该技能额外\s*(?<per>\d+(?:\.\d+)?)\s*%\s*光环效果.*?最多增加\s*(?<cap>\d+)\s*次",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static readonly Regex FocusExtraDamageGainRegex = new(
        @"^额外\s*(?:[+-]\s*)?\d+(?:\.\d+)?\s*%\s*(?:物理|火焰|冰冷|闪电|腐蚀)伤害$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static readonly Regex FocusAilmentChanceGainRegex = new(
        @"^(?:\+\s*)?\d+(?:\.\d+)?\s*%\s*(?:创伤|凋零|点燃)几率$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static readonly Regex FocusAddedAilmentFlatRegex = new(
        @"^附加\s*\d+(?:\.\d+)?\s*-\s*\d+(?:\.\d+)?\s*基础(?:创伤|凋零|点燃)伤害$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static readonly Regex MagusSourceNumberRegex = new(
        @"(?<sign>[+-])?(?<num>\d+(?:\.\d+)?)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    /// <summary>光环被动叠层行（如暴虐「每层增益使该技能额外 2.5% 光环效果，持续 N 秒，最多增加 40 次」）按满层口径折算的额外光环效果百分比。</summary>
    private static double ResolveAuraStackExtraPercent(string skillText)
    {
        double extra = 0;
        foreach (Match m in AuraStackExtraRegex.Matches(skillText))
        {
            double per = double.Parse(m.Groups["per"].Value, CultureInfo.InvariantCulture);
            int cap = int.Parse(m.Groups["cap"].Value, CultureInfo.InvariantCulture);
            extra += per * cap;
        }

        return extra;
    }

    /// <summary>贯注被动「激活贯注，获得增益：」的数值增益行（额外元素伤害 / 异常几率 / 附加基础异常伤害）；机制与技能描述行不计入。</summary>
    private static bool IsFocusGainLine(string line)
        => FocusExtraDamageGainRegex.IsMatch(line)
            || FocusAilmentChanceGainRegex.IsMatch(line)
            || FocusAddedAilmentFlatRegex.IsMatch(line);

    /// <summary>魔灵被动文本「魔灵之源：」后的效果行（如「获得烈火之源，使召唤者 +115 攻击和法术暴击值」）；没有时返回 null。</summary>
    private static string? FindMagusSourceLine(string skillText)
    {
        string[] rawLines = skillText.Split('\n').Select(l => l.Trim()).ToArray();
        for (int i = 0; i < rawLines.Length - 1; i++)
        {
            if (!rawLines[i].StartsWith("魔灵之源", StringComparison.Ordinal))
            {
                continue;
            }

            for (int j = i + 1; j < rawLines.Length; j++)
            {
                if (rawLines[j].Length > 0)
                {
                    return rawLines[j];
                }
            }
        }

        return null;
    }

    /// <summary>
    /// 把魔灵之源效果行改写为可被计算行解析的数值文本，并按「魔灵之源效果」倍率放大：
    /// 「获得…之源，使召唤者 X」去掉来源前缀只保留对召唤者的数值效果；减伤行（「额外 -N% 受到的…伤害」）的数值按「至多额外 -50%」封顶。
    /// </summary>
    private static string ConvertMagusSourceLine(string sourceLine, double factor)
    {
        const double maxExtraMitigationPercent = 50;
        string body = sourceLine;
        int summonerIndex = sourceLine.IndexOf("使召唤者", StringComparison.Ordinal);
        if (summonerIndex >= 0)
        {
            body = sourceLine[(summonerIndex + "使召唤者".Length)..].Trim();
        }

        bool isMitigation = body.Contains("受到的", StringComparison.Ordinal);
        var segments = new List<string>();
        foreach (string rawSegment in body.Split('，', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            Match m = MagusSourceNumberRegex.Match(rawSegment);
            if (!m.Success)
            {
                segments.Add(rawSegment);
                continue;
            }

            bool negative = m.Groups["sign"].Value == "-";
            double value = double.Parse(m.Groups["num"].Value, CultureInfo.InvariantCulture);
            double scaled = value * factor;
            if (isMitigation && scaled > maxExtraMitigationPercent)
            {
                scaled = maxExtraMitigationPercent;
            }

            string replacement = (negative ? "-" : m.Groups["sign"].Value)
                + scaled.ToString("0.####", CultureInfo.InvariantCulture);
            segments.Add(rawSegment[..m.Index] + replacement + rawSegment[(m.Index + m.Length)..]);
        }

        return string.Join("\n", segments);
    }

    private static string FormatAuraNumber(double value)
        => Math.Round(value, 2, MidpointRounding.AwayFromZero).ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>
    /// 天赋页 · 单块天赋板分组：只列已投入点数的树节点（徽标 `点数/上限`，文本取该节点描述）与已选中的核心天赋；
    /// 尚未加点且未选核心天赋的天赋板不生成分组。
    /// </summary>
    private static BuildAffixGroup? BuildTalentGroup(int slotNumber, TalentBoardAllocation allocation)
    {
        var lines = new List<BuildAffixLine>();
        int nodeCount = 0;
        foreach (TalentTreeNode node in allocation.Tree.Nodes)
        {
            int points = allocation.PointsOf(node.Id);
            if (points <= 0 || string.IsNullOrWhiteSpace(node.Description))
            {
                continue;
            }

            nodeCount++;
            lines.Add(new BuildAffixLine(
                SlotLabel: TalentTreeRules.KindName(node.Kind),
                TierBadge: $"{points}/{node.MaxPoints} 点",
                Name: node.Name,
                Text: node.Description,
                IsEmpty: false));
        }

        int coreCount = 0;
        foreach (TalentCoreNode core in allocation.Tree.CoreNodes)
        {
            if (!allocation.IsCoreSelected(core.Id) || string.IsNullOrWhiteSpace(core.Description))
            {
                continue;
            }

            coreCount++;
            lines.Add(new BuildAffixLine(
                SlotLabel: "核心天赋",
                TierBadge: $"{core.RequiredPoints} 门槛",
                Name: core.Name,
                Text: core.Description,
                IsEmpty: false));
        }

        if (lines.Count == 0)
        {
            return null;
        }

        string subtitle = $"已投入 {allocation.Spent} 点 · 天赋节点 {nodeCount} 个 · 核心天赋 {coreCount} 个";
        return new BuildAffixGroup(
            SourceTab: TalentSourceTab,
            SourceBadge: $"天赋板 {slotNumber}",
            ItemTitle: $"天赋板 {slotNumber} · {allocation.Board.Name}",
            ItemSubtitle: subtitle,
            AccentHex: TalentAccentHex,
            Lines: lines);
    }

    // ==================== 神格棋盘 ====================

    /// <summary>神格棋盘每块已放置石板的生效词条（含复制结算、排除已复制但无效）与传奇石板自带效果。</summary>
    private static IEnumerable<BuildAffixGroup> BuildDivinityGroups(BuildState state)
    {
        DivinitySlateLoadout loadout = state.DivinitySlates;
        DivinityBoardAffixResolution resolution = loadout.Resolve();
        foreach (DivinityPlacedSlate placement in loadout.Board.Placements)
        {
            var lines = new List<BuildAffixLine>();
            DivinitySlateAffixResolution? slateResolution = resolution.Slates
                .FirstOrDefault(s => string.Equals(s.Placement.InstanceId, placement.InstanceId, StringComparison.Ordinal));
            if (slateResolution is not null)
            {
                foreach (DivinityAffixEffect effect in slateResolution.Manual)
                {
                    AddDivinityEffectLines(lines, effect, placement.DisplayName, isCopied: false);
                }

                foreach (DivinityAffixEffect effect in slateResolution.Copied)
                {
                    AddDivinityEffectLines(lines, effect, placement.DisplayName, isCopied: true);
                }
            }

            // 传奇石板自带效果（如核心「风卷残云」的「投射物数量上限为 5」），非传奇 / 冥王石板的 EffectLines 为说明文案，不列入
            if (placement.Kind == DivinitySlateKind.Legendary)
            {
                foreach (string effectText in placement.EffectLines)
                {
                    foreach (string line in effectText.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    {
                        lines.Add(new BuildAffixLine(
                            SlotLabel: "石板效果", TierBadge: string.Empty, Name: placement.DisplayName,
                            Text: line, IsEmpty: false));
                    }
                }
            }

            // 已放置的石板即使尚未选满词条也始终保留分组（空位展示），确保「计算」页词缀列表出现「神格」页签
            if (lines.Count == 0)
            {
                lines.Add(new BuildAffixLine("词条", string.Empty, "未选择", string.Empty, IsEmpty: true));
            }

            yield return new BuildAffixGroup(
                SourceTab: DivinitySourceTab,
                SourceBadge: "神格石板",
                ItemTitle: placement.DisplayName,
                ItemSubtitle: $"{placement.Kind.ShortName()} · {placement.Shape.Name} · 已生效 {lines.Count(l => !l.IsEmpty)} 条",
                AccentHex: DivinityAccentHex,
                Lines: lines);
        }
    }

    private static void AddDivinityEffectLines(
        List<BuildAffixLine> lines, DivinityAffixEffect effect, string placementName, bool isCopied)
    {
        if (!effect.IsEffective || effect.Reference.IsCopyDirection || string.IsNullOrWhiteSpace(effect.Reference.Text))
        {
            return;
        }

        foreach (string line in effect.Reference.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            lines.Add(new BuildAffixLine(
                SlotLabel: isCopied ? "复制" : "词缀",
                TierBadge: effect.Reference.KindLabel,
                Name: placementName,
                Text: line,
                IsEmpty: false));
        }
    }

    // ==================== 契灵 / 宿命 ====================

    /// <summary>
    /// 契灵（宠物）生效词条：按当前契灵等级（1~6 级）取累计生效的外环属性、未被命运替换的内环/中环节点。
    /// 外环属性按等级只取一组（不重复叠加基础外环与升阶奖励）；Overview 只是类别摘要（无数值），不作为词条行加入；已安装命运由 <see cref="BuildDestinyGroups"/> 另行计入。
    /// </summary>
    private static IEnumerable<BuildAffixGroup> BuildPactSpiritGroups(BuildState state)
    {
        foreach (PactSpiritSlot slot in state.PactSpiritLoadout.BattleSlots)
        {
            PactSpiritDefinition? definition = slot.PactSpirit;
            if (definition is null)
            {
                continue;
            }

            int level = slot.Level;
            var lines = new List<BuildAffixLine>();

            // 外环属性随契灵等级（1~6 级）变化：按等级取累计生效的一整组外环词条
            if (definition.OuterNode is { } outerNode)
            {
                AddPactLines(lines, $"外环 · {outerNode.Name}（{level} 级）", outerNode.Name, definition.GetLevelEffectLines(level));
            }
            else
            {
                AddPactLines(lines, $"外环 · 进攻强化（{level} 级）", definition.Name, definition.GetLevelEffectLines(level));
            }

            if (definition.UndeterminedFateSlot is not null && !slot.HasUndeterminedFate)
            {
                AddPactLines(lines, "未定宿命 · 空槽", definition.Name, "+6% 伤害");
                AddPactLines(lines, "未定宿命 · 空槽", definition.Name, "+6% 召唤物伤害");
            }

            foreach (PactContractNodeDefinition node in definition.GainNodes.Where(n => n.IsInnerNode || n.IsMiddleNode))
            {
                if (slot.GetNodeDestiny(node.Index) is not null)
                {
                    continue; // 已被命运替换，原节点效果不生效
                }

                AddPactLines(lines, $"{node.RingDisplayName} · {node.Name}", definition.Name, node.EffectLines);
            }

            if (lines.Count == 0)
            {
                lines.Add(new BuildAffixLine("词条", string.Empty, "未选择", string.Empty, IsEmpty: true));
            }

            lines = Calculation.PactSpiritAffixTextNormalizer.Apply(lines);

            yield return new BuildAffixGroup(
                SourceTab: PactSpiritSourceTab,
                SourceBadge: slot.DisplayName,
                ItemTitle: $"{slot.DisplayName} · {definition.Name}",
                ItemSubtitle: $"契灵契约盘与外环词条（契灵 {level} 级，默认 6 级） · 生效 {lines.Count(l => !l.IsEmpty)} 条",
                AccentHex: PactSpiritAccentHex,
                Lines: lines);
        }
    }

    /// <summary>契灵契约盘上已安装并生效的命运（宿命）。</summary>
    private static IEnumerable<BuildAffixGroup> BuildDestinyGroups(BuildState state)
    {
        foreach (InstalledDestiny installed in state.PactSpiritLoadout.InstalledDestinies)
        {
            if (!installed.IsActive)
            {
                continue;
            }

            var lines = new List<BuildAffixLine>();
            AddPactLines(lines, installed.LocationText, installed.Destiny.Name, installed.Destiny.EffectLines);
            if (lines.Count == 0)
            {
                continue;
            }

            yield return new BuildAffixGroup(
                SourceTab: DestinySourceTab,
                SourceBadge: installed.SlotDisplayName,
                ItemTitle: $"{installed.SlotDisplayName} · {installed.Destiny.Name}",
                ItemSubtitle: installed.LocationText,
                AccentHex: DestinyAccentHex,
                Lines: lines);
        }
    }

    private static void AddPactLines(List<BuildAffixLine> lines, string slotLabel, string name, string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        foreach (string line in text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            lines.Add(new BuildAffixLine(slotLabel, string.Empty, name, line, IsEmpty: false));
        }
    }

    private static void AddPactLines(List<BuildAffixLine> lines, string slotLabel, string name, IEnumerable<string> texts)
    {
        foreach (string text in texts)
        {
            AddPactLines(lines, slotLabel, name, text);
        }
    }

    // ==================== 异度棱镜 / 逆像 ====================

    /// <summary>已安装的异度棱镜与逆像：基础效果与 3 个已校准词缀。</summary>
    private static IEnumerable<BuildAffixGroup> BuildPrismGroups(BuildState state)
    {
        PrismDatabase database = PrismDatabase.Default;
        foreach (bool inverse in new[] { false, true })
        {
            if (state.Prisms.GetInstalled(inverse) is not { } instance)
            {
                continue;
            }

            var lines = new List<BuildAffixLine>();
            foreach (string line in instance.Definition.FullBaseEffectText.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                lines.Add(new BuildAffixLine("基础效果", string.Empty, instance.Definition.Name, line, IsEmpty: false));
            }

            for (int slot = 0; slot < instance.AffixSlots.Count; slot++)
            {
                if (instance.AffixSlots[slot] is not { } affix)
                {
                    continue;
                }

                // 诡幻棱镜：随机词缀按 +75% 效果取诡幻高值版（普通版词缀 → 122 配对词缀）。
                PrismAffixDefinition effective = database.EffectiveAffix(instance.Definition, affix) ?? affix;
                if (affix.Kind == PrismAffixKind.Rare)
                {
                    // 稀有附加效果（「范围内的所有小型 / 中型 / 传奇中型天赋还获得：…」）：
                    // 每点落在棱镜范围内、对应类型的天赋都会提供一次该效果（按已投入点数放大）。
                    int points = CountRareAffixCoveredPoints(state, instance, effective.TargetKind);
                    foreach (string line in effective.EffectText.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    {
                        lines.Add(new BuildAffixLine(
                            $"校准 {slot + 1} · {affix.Kind.DisplayName()}",
                            points > 0 ? $"{points}/{points} 点" : "0 点",
                            instance.Definition.Name,
                            line,
                            IsEmpty: false,
                            IncludeInCalculation: points > 0));
                    }

                    continue;
                }

                foreach (string line in effective.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    lines.Add(new BuildAffixLine(
                        $"校准 {slot + 1}", affix.Kind.DisplayName(), instance.Definition.Name, line, IsEmpty: false));
                }
            }

            if (lines.Count == 0)
            {
                continue;
            }

            yield return new BuildAffixGroup(
                SourceTab: PrismSourceTab,
                SourceBadge: instance.IsInverse ? "逆像" : "异度棱镜",
                ItemTitle: instance.Definition.Name,
                ItemSubtitle: $"天赋板 {instance.BoardSlotNumber} · 第 {instance.PrismColumn + 1} 列第 {instance.PrismRow + 1} 行",
                AccentHex: PrismAccentHex,
                Lines: lines);
        }
    }

    /// <summary>
    /// 统计棱镜范围内、指定类型天赋已投入的总点数（不含被棱镜覆盖的宿主位置）；
    /// 稀有附加效果按「每点天赋 +一次词缀效果」结算时作为倍数使用。
    /// </summary>
    private static int CountRareAffixCoveredPoints(BuildState state, PrismInstance instance, TalentNodeKind? targetKind)
    {
        if (targetKind is not { } kind || instance.BoardSlotNumber is not { } boardSlotNumber)
        {
            return 0;
        }

        TalentBoardAllocation? allocation = state.Talents.GetSlot(boardSlotNumber);
        if (allocation is null)
        {
            return 0;
        }

        int total = 0;
        foreach (TalentTreeNode node in allocation.Tree.Nodes)
        {
            if (node.Kind != kind || instance.IsHostNode(node.Id) || !instance.Covers(node))
            {
                continue;
            }

            total += allocation.PointsOf(node.Id);
        }

        return total;
    }
}
