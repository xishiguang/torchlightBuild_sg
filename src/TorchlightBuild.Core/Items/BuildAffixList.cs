using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Memories;

namespace TorchlightBuild.Core.Items;

/// <summary>
/// 「计算」页词缀总览里的一条词缀（仅展示，不参与任何数值计算）。
/// 对应物品上的一个词条位：基础 / 固有 1 / 固有 2 / 随机 1 / 随机 2；未选词缀时 <see cref="IsEmpty"/> 为 true。
/// </summary>
public sealed record BuildAffixLine(
    string SlotLabel,
    string TierBadge,
    string Name,
    string Text,
    bool IsEmpty)
{
    /// <summary>是否显示档位徽标（空位没有徽标）。</summary>
    public bool HasTierBadge => !string.IsNullOrEmpty(TierBadge);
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
    /// <summary>空列表（尚未构建或没有任何物品时使用）。</summary>
    public static BuildAffixList Empty { get; } = new(Array.Empty<BuildAffixGroup>(), Array.Empty<BuildAffixTab>(), 0, 0, 0);
}

/// <summary>
/// 词缀总览收集器：把其他页签物品上的全部词缀汇总为 <see cref="BuildAffixList"/>，供「计算」页只读展示。
/// <para>
/// 规则：计算页当前<b>只展示词缀、不计算实际输出与生存</b>（规则后续填充）。
/// 三级层次：来源页签（角色 / 装备 …）→ 实际物品 → 物品上的词条。
/// 已接入物品：角色页的 英雄特性（当前生效的特性 = 基础特性 + 已点亮/已选中的特性，每个特性作为一条词条：
/// 档位徽标 `Lv.特性等级`、名称 = 特性名、文本 = 该等级档位的效果文本）与追忆 1 / 2 / 3
/// （槽位 0 未开放，不列出；每个追忆 5 个词条位：基础 1 + 固有 2 + 随机 2）；
/// 装备 / 天赋 / 神格 / 天命 / 宠物页签尚未接入物品模型，接入后在 <see cref="Build"/> 为每个物品追加一个分组（<see cref="BuildAffixGroup.SourceTab"/> 填对应页签名），
/// 一级页签由 <see cref="Build"/> 按 <see cref="BuildAffixGroup.SourceTab"/> 自动归并。
/// </para>
/// </summary>
public static class BuildAffixListBuilder
{
    private const string MemorySourceTab = "角色";
    private const string TraitSourceTab = "角色";
    private const string TraitAccentHex = "#F6D58E";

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

        // 角色页 · 追忆 1 / 2 / 3（槽位 0 未开放，不列出）
        foreach (MemoryState memory in state.Memories.All)
        {
            groups.Add(BuildMemoryGroup(memory));
        }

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
    /// 角色页 · 英雄特性分组：把当前生效的特性（基础特性 + 已点亮 / 已选中的特性）逐个做成词条。
    /// 尚未选择英雄（<see cref="BuildState.HeroTraits"/> 为 null）或没有任何生效特性时不生成分组。
    /// </summary>
    private static BuildAffixGroup? BuildTraitGroup(BuildState state)
    {
        HeroTraitSelection? selection = state.HeroTraits;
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
                IsEmpty: false));
        }

        int selectedCount = active.Count(t => !t.IsBase);
        string subtitle = $"{(hero.IsTree ? "树状特性" : "四选一特性")} · 基础特性 + 已点亮 {selectedCount} 个 · 生效 {active.Count} 个";

        return new BuildAffixGroup(
            SourceTab: TraitSourceTab,
            SourceBadge: "特性",
            ItemTitle: $"英雄特性 · {hero.DisplayName}",
            ItemSubtitle: subtitle,
            AccentHex: TraitAccentHex,
            Lines: lines);
    }

    private static string TraitSlotLabel(HeroTrait trait) => trait.IsBase ? "基础" : $"{trait.RequiredLevel} 级";

    private static BuildAffixGroup BuildMemoryGroup(MemoryState memory)
    {
        string rarityName = memory.Rarity.DisplayName();
        string colorName = memory.Rarity.ColorName();
        string subtitle = $"{rarityName}（{colorName}）· {memory.Level} 级";
        if (memory.TraitLevelBonus > 0)
        {
            subtitle += $" · 特性等级 +{memory.TraitLevelBonus}";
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
            lines.Add(LineOf(MemoryAffixSlot.Inherent, i, memory.InherentAffixes[i]));
        }

        for (int i = 0; i < MemoryRules.RandomAffixCount; i++)
        {
            lines.Add(LineOf(MemoryAffixSlot.Random, i, memory.RandomAffixes[i]));
        }

        return new BuildAffixGroup(
            SourceTab: MemorySourceTab,
            SourceBadge: "追忆",
            ItemTitle: $"追忆 {memory.Slot} · {memory.Kind.DisplayName()}",
            ItemSubtitle: subtitle,
            AccentHex: memory.Rarity.ColorHex(),
            Lines: lines);
    }

    private static BuildAffixLine LineOf(MemoryAffixSlot slot, int index, MemoryAffixRef? affix)
    {
        if (affix is null)
        {
            return EmptyLine(slot, index);
        }

        return new BuildAffixLine(
            SlotLabel: SlotLabel(slot, index),
            TierBadge: affix.TierBadge,
            Name: affix.Definition.Name,
            Text: affix.DisplayText,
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
}
