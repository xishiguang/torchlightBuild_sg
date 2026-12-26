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
/// 一次汇总得到的词缀总览：全部物品分组 + 统计。
/// </summary>
public sealed record BuildAffixList(
    IReadOnlyList<BuildAffixGroup> Groups,
    int ItemCount,
    int AffixCount,
    int EmptySlotCount)
{
    /// <summary>空列表（尚未构建或没有任何物品时使用）。</summary>
    public static BuildAffixList Empty { get; } = new(Array.Empty<BuildAffixGroup>(), 0, 0, 0);
}

/// <summary>
/// 词缀总览收集器：把其他页签物品上的全部词缀汇总为 <see cref="BuildAffixList"/>，供「计算」页只读展示。
/// <para>
/// 规则：计算页当前<b>只展示词缀、不计算实际输出与生存</b>（规则后续填充）。
/// 已接入物品：角色页的追忆 1 / 2 / 3（槽位 0 未开放，不列出；每个追忆 5 个词条位：基础 1 + 固有 2 + 随机 2）；
/// 装备 / 天赋 / 神格 / 天命 / 宠物页签尚未接入物品模型，接入后在此为每个物品追加一个分组。
/// </para>
/// </summary>
public static class BuildAffixListBuilder
{
    private const string MemorySourceTab = "角色";

    public static BuildAffixList Build(BuildState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        var groups = new List<BuildAffixGroup>();

        // 角色页 · 追忆 1 / 2 / 3（槽位 0 未开放，不列出）
        foreach (MemoryState memory in state.Memories.All)
        {
            groups.Add(BuildMemoryGroup(memory));
        }

        int itemCount = groups.Count;
        int affixCount = groups.Sum(g => g.AffixCount);
        int emptyCount = groups.Sum(g => g.EmptySlotCount);
        return new BuildAffixList(groups, itemCount, affixCount, emptyCount);
    }

    private static BuildAffixGroup BuildMemoryGroup(MemoryState memory)
    {
        string rarityName = memory.Rarity.DisplayName();
        string colorName = memory.Rarity.ColorName();
        string subtitle = $"{rarityName}（{colorName}）· {memory.Level} / {memory.MaxLevel} 级";
        if (memory.TraitLevelBonusFromLevel > 0)
        {
            subtitle += $" · 特性等级 +{memory.TraitLevelBonusFromLevel}";
        }

        var lines = new List<BuildAffixLine>(5);

        // 基础词条（1 条）：档位随追忆等级变化，文本取当前等级对应档位
        MemoryAffixRef? baseAffix = memory.BaseAffix;
        lines.Add(baseAffix is null
            ? EmptyLine(MemoryAffixSlot.Base, 0)
            : new BuildAffixLine(
                SlotLabel: SlotLabel(MemoryAffixSlot.Base, 0),
                TierBadge: $"{memory.BaseAffixTierLabel} 档",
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
