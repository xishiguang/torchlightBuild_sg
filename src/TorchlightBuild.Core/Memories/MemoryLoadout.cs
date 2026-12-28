namespace TorchlightBuild.Core.Memories;

/// <summary>
/// 三个已开放追忆槽位（1 / 2 / 3）的装配状态；槽位 0 暂不可选，不在此列。
/// 通过 <see cref="BuildState.Memories"/> 挂到构建状态上，由「角色」页装配、计算层汇总。
/// </summary>
public sealed class MemoryLoadout
{
    public MemoryLoadout()
    {
        Origin = new MemoryState(MemoryKind.Origin);
        Discipline = new MemoryState(MemoryKind.Discipline);
        Progress = new MemoryState(MemoryKind.Progress);
        All = new[] { Origin, Discipline, Progress };
    }

    /// <summary>槽位 1：本源的追忆。</summary>
    public MemoryState Origin { get; }

    /// <summary>槽位 2：守己的追忆。</summary>
    public MemoryState Discipline { get; }

    /// <summary>槽位 3：奋进的追忆。</summary>
    public MemoryState Progress { get; }

    /// <summary>三个槽位，按槽位顺序（1 → 2 → 3）。</summary>
    public IReadOnlyList<MemoryState> All { get; }

    /// <summary>
    /// 追忆复苏后的基础特性追忆槽（0 号槽；安装「人造月亮：本源」复苏词条后开放）。
    /// 为空表示未启用追忆复苏 / 未安装基础特性追忆。
    /// </summary>
    public MemoryState? BaseTraitMemory { get; private set; }

    public bool HasBaseTraitMemory => BaseTraitMemory is not null;

    /// <summary>基础特性追忆（0 号槽）对基础特性的等级加成；未启用时为 0。</summary>
    public int BaseTraitLevelBonus => BaseTraitMemory?.TraitLevelBonus ?? 0;

    /// <summary>启用 / 关闭追忆复苏基础特性追忆槽（本源追忆，基础与随机词缀数值 -60%）。关闭时清空该槽。</summary>
    public void SetBaseTraitMemoryEnabled(bool enabled)
    {
        if (!enabled)
        {
            BaseTraitMemory = null;
            return;
        }

        if (BaseTraitMemory is null)
        {
            BaseTraitMemory = new MemoryState(MemoryKind.Origin)
            {
                BaseAndRandomValueScale = MemoryRules.ArtificialMoonValueScale,
            };
        }
    }

    /// <summary>「基础特性新增基础特性槽位」复苏词缀的标记文本（区别于「基础特性新增特殊追忆槽位」的人造月亮词缀）。</summary>
    public const string BaseTraitSlotAffixMarker = "基础特性新增基础特性槽位";

    /// <summary>
    /// 三个英雄追忆中提供「基础特性新增基础特性槽位」复苏词缀的那一件；无则 <c>null</c>。
    /// 仅此类词缀可解锁 0 号基础特性槽位（适用于所有英雄）。
    /// </summary>
    public MemoryState? BaseTraitSlotRevivalSource => All.FirstOrDefault(m =>
        m.RevivalAffix is not null
        && m.RevivalAffix.EffectText.Contains(BaseTraitSlotAffixMarker, StringComparison.Ordinal));

    /// <summary>三个英雄追忆中是否存在「基础特性新增基础特性槽位」复苏词缀（决定 0 号槽位是否显示）。</summary>
    public bool HasBaseTraitSlotRevivalAffix => BaseTraitSlotRevivalSource is not null;

    /// <summary>是否允许启用 0 号基础特性槽位：必须有「基础特性新增基础特性槽位」复苏词缀。</summary>
    public bool CanEnableBaseTraitMemory => HasBaseTraitSlotRevivalAffix;

    /// <summary>
    /// 依据当前三个英雄追忆的复苏词缀同步 0 号基础特性槽位：
    /// 无「基础特性新增基础特性槽位」词缀时强制关闭并清空 0 号槽（基础特性回到默认 1 级）；
    /// 有该词缀时按 <paramref name="enabled"/> 启用 / 关闭。
    /// </summary>
    public void SyncBaseTraitMemory(bool enabled)
        => SetBaseTraitMemoryEnabled(enabled && CanEnableBaseTraitMemory);

    /// <summary>包含 0 号基础特性追忆槽的全部已启用槽位（先 1/2/3，再 0 号追忆复苏槽）。</summary>
    public IReadOnlyList<MemoryState> AllWithBaseTrait
        => BaseTraitMemory is null ? All : new[] { Origin, Discipline, Progress, BaseTraitMemory };

    /// <summary>按槽位编号（1 / 2 / 3）取追忆状态；槽位 0 不可选会抛 <see cref="ArgumentOutOfRangeException"/>。</summary>
    public MemoryState this[int slot] => slot switch
    {
        1 => Origin,
        2 => Discipline,
        3 => Progress,
        _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, "追忆槽位只有 1 / 2 / 3 可选（0 号槽位暂不可选）。"),
    };

    /// <summary>按追忆种类取状态。</summary>
    public MemoryState this[MemoryKind kind] => this[(int)kind];

    /// <summary>指定追忆为「对应特性」提供的特性等级加成（强化等级加成 + 词条固定值）。</summary>
    public int TraitLevelBonusFor(MemoryKind kind) => this[kind].TraitLevelBonus;

    /// <summary>指定追忆对应特性的最终等级 = 基础 1 级 + 该追忆提供的加成（未按英雄最高档截断）。</summary>
    public int TraitLevelFor(MemoryKind kind) => 1 + TraitLevelBonusFor(kind);

    /// <summary>
    /// 指定追忆是否被携带：槽位 1 / 2 / 3 各自固定携带一件追忆（本源的追忆 / 守己的追忆 / 奋进的追忆）。
    /// 每携带一个追忆：树状特性天赋点 +1；非树状英雄对应需求等级（45 ↔ 本源、60 ↔ 守己、75 ↔ 奋进）的特性组被激活。
    /// </summary>
    public bool IsCarried(MemoryKind kind)
        => kind is MemoryKind.Origin or MemoryKind.Discipline or MemoryKind.Progress;

    /// <summary>携带的追忆数量（1 / 2 / 3 号槽位各携带 1 件，当前固定为 3）。</summary>
    public int CarriedCount => All.Count(m => IsCarried(m.Kind));

    /// <summary>三个槽位是否都没有装配任何原本词条。</summary>
    public bool IsEmpty => All.All(m => !m.HasAnyAffix);

    /// <summary>
    /// 三个英雄追忆中唯一装配了追忆复苏词缀的那一件；均未装配时为 <c>null</c>。
    /// 追忆复苏词缀只作用于英雄追忆，三个槽位中仅一件可以装上带复苏词缀的英雄追忆。
    /// </summary>
    public MemoryState? RevivedMemory => All.FirstOrDefault(m => m.RevivalAffix is not null);

    /// <summary>三个追忆上已选的追忆复苏词缀（独立可选栏，不占原本词条；角色最多只生效一条）。</summary>
    public IReadOnlyList<MemoryRevivalAffixDefinition> SelectedRevivalAffixes => All
        .Where(m => m.RevivalAffix is not null)
        .Select(m => m.RevivalAffix!)
        .ToList();

    /// <summary>
    /// 指定英雄追忆是否可以装配复苏词缀：传 <c>null</c>（清空）恒可；
    /// 装配非空词缀时，仅当当前没有其他槽位已装复苏词缀（或已装的就是该槽位）才可；
    /// 传入英雄与基础特性名时，还要求该词缀对当前英雄可用（英雄限定词条须匹配）。
    /// </summary>
    public bool CanSetRevivalAffix(
        MemoryKind kind,
        MemoryRevivalAffixDefinition? definition,
        string? heroName = null,
        string? baseTraitName = null)
    {
        if (definition is null)
        {
            return true;
        }

        if (!string.IsNullOrEmpty(heroName) && !MemoryRevivalRules.IsUsableBy(definition, heroName, baseTraitName))
        {
            return false;
        }

        MemoryState? revived = RevivedMemory;
        return revived is null || revived.Kind == kind;
    }

    /// <summary>
    /// 移除对指定英雄与基础特性不可用的已选复苏词缀（英雄限定词条换英雄 / 导入配置后可能残留），返回被移除的词缀。
    /// 三个英雄追忆中最多只有一件装有复苏词缀；基础特性追忆槽不可装配复苏词缀。
    /// </summary>
    public IReadOnlyList<MemoryRevivalAffixDefinition> RemoveUnusableRevivalAffixes(string? heroName, string? baseTraitName)
    {
        var removed = new List<MemoryRevivalAffixDefinition>();
        foreach (MemoryState memory in All)
        {
            if (memory.RevivalAffix is { } affix && !MemoryRevivalRules.IsUsableBy(affix, heroName, baseTraitName))
            {
                memory.SetRevivalAffix(null);
                removed.Add(affix);
            }
        }

        return removed;
    }

    /// <summary>
    /// 为三个英雄追忆之一设置 / 清空复苏词缀（独立可选栏，不占原本词条）。
    /// 设置时自动清空另外两个槽位的复苏词缀，确保三个英雄追忆中最多只有一件装配复苏词缀。
    /// <paramref name="rollValues"/> 为各数值区间的 roll 值（未传默认满值）。
    /// </summary>
    public void SetRevivalAffix(MemoryKind kind, MemoryRevivalAffixDefinition? definition, IReadOnlyList<double>? rollValues = null)
    {
        MemoryState target = this[kind];
        foreach (MemoryState memory in All)
        {
            if (!ReferenceEquals(memory, target) && memory.RevivalAffix is not null)
            {
                memory.SetRevivalAffix(null);
            }
        }

        target.SetRevivalAffix(definition, rollValues);
    }

    /// <summary>已开启「+20% 基础属性加成」独立可选栏的追忆数量（仅稀有 / 至臻可选）。</summary>
    public int BaseAttributeBonusCount => All.Count(m => m.HasBaseAttributeBonus20);

    /// <summary>清空全部词条（保留稀有度与等级）。</summary>
    public void ClearAffixes()
    {
        foreach (MemoryState state in All)
        {
            state.ClearAffixes();
        }

        BaseTraitMemory?.ClearAffixes();
    }
}
