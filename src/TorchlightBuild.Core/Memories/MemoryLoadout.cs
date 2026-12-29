using TorchlightBuild.Core.Equipment;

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

    /// <summary>
    /// 启用 / 关闭追忆复苏基础特性追忆槽（0 号槽）。关闭时清空该槽。
    /// 启用时严格对应「基础特性新增基础特性槽位」词缀描述：追忆种类（本源 / 守己 / 奋进）、
    /// 最高稀有度（T1 卓越及以下、T2 稀有及以下）与基础 / 随机词缀数值倍率
    /// （由词缀 roll 值决定：T1 -60–-55% → ×0.40~0.45、T2 -35–-30% → ×0.65~0.70，默认满值）。
    /// </summary>
    public void SetBaseTraitMemoryEnabled(bool enabled)
    {
        if (!enabled)
        {
            BaseTraitMemory = null;
            return;
        }

        MemoryKind kind = BaseTraitSlotKind;
        double scale = BaseTraitSlotValueScale;
        MemoryRarity maxRarity = BaseTraitSlotMaxRarity;
        if (BaseTraitMemory is null)
        {
            BaseTraitMemory = new MemoryState(kind)
            {
                BaseAndRandomValueScale = scale,
            };
            return;
        }

        if (BaseTraitMemory.Kind != kind)
        {
            BaseTraitMemory = RebuildBaseTraitMemory(BaseTraitMemory, kind, scale, maxRarity);
            return;
        }

        BaseTraitMemory.BaseAndRandomValueScale = scale;
        if (BaseTraitMemory.Rarity > maxRarity)
        {
            BaseTraitMemory.SetRarity(maxRarity);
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

    /// <summary>解锁 0 号槽的追忆复苏词缀定义；无则 <c>null</c>。</summary>
    public MemoryRevivalAffixDefinition? BaseTraitSlotAffix => BaseTraitSlotRevivalSource?.RevivalAffix;

    /// <summary>
    /// 解析「基础特性新增基础特性槽位」词缀允许安装的最高追忆稀有度：
    /// T1（卓越及以下）→ <see cref="MemoryRarity.Excellent"/>；T2（稀有及以下）→ <see cref="MemoryRarity.Rare"/>。
    /// 非槽位词缀返回 <see cref="MemoryRarity.Pinnacle"/>（不施加额外限制）。
    /// </summary>
    public static MemoryRarity MaxRarityForBaseTraitSlotAffix(MemoryRevivalAffixDefinition? affix)
    {
        if (affix is null || !affix.EffectText.Contains(BaseTraitSlotAffixMarker, StringComparison.Ordinal))
        {
            return MemoryRarity.Pinnacle;
        }

        if (affix.Tier == 2 || affix.EffectText.Contains("稀有及以下品质", StringComparison.Ordinal))
        {
            return MemoryRarity.Rare;
        }

        if (affix.Tier == 1 || affix.EffectText.Contains("卓越及以下品质", StringComparison.Ordinal))
        {
            return MemoryRarity.Excellent;
        }

        return MemoryRarity.Pinnacle;
    }

    /// <summary>解析词缀内描述的可安装追忆种类（本源 / 守己 / 奋进；无法识别时取本源）。</summary>
    public static MemoryKind BaseTraitSlotKindFor(MemoryRevivalAffixDefinition? affix)
    {
        string text = affix?.EffectText ?? string.Empty;
        if (text.Contains("守己", StringComparison.Ordinal))
        {
            return MemoryKind.Discipline;
        }

        if (text.Contains("奋进", StringComparison.Ordinal))
        {
            return MemoryKind.Progress;
        }

        return MemoryKind.Origin;
    }

    /// <summary>
    /// 解析「基础特性新增基础特性槽位」词缀内数值减免 roll 区间在 <see cref="MemoryRevivalAffixDefinition.Ranges"/> 中的下标
    /// （如 T1 <c>(-60–-55)%</c>、T2 <c>(-35–-30)%</c>）；无区间（如人造月亮固定 -60% 的特殊随机词缀）时返回 -1。
    /// </summary>
    public static int RollRangeIndexForBaseTraitSlotAffix(MemoryRevivalAffixDefinition? affix)
    {
        if (affix is null || !affix.EffectText.Contains(BaseTraitSlotAffixMarker, StringComparison.Ordinal))
        {
            return -1;
        }

        for (int i = 0; i < affix.Ranges.Count; i++)
        {
            if (affix.Ranges[i].Percent && affix.Ranges[i].Min < 0)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>
    /// 解析「基础特性新增基础特性槽位」词缀内描述的数值减免 roll 区间（如 T1 <c>(-60–-55)%</c>、T2 <c>(-35–-30)%</c>）。
    /// 无区间时为 <c>null</c>。
    /// </summary>
    public static EquipmentAffixRange? RollRangeForBaseTraitSlotAffix(MemoryRevivalAffixDefinition? affix)
    {
        int index = RollRangeIndexForBaseTraitSlotAffix(affix);
        return index >= 0 ? affix!.Ranges[index] : null;
    }

    /// <summary>
    /// 解析词缀内描述的基础 / 随机词缀数值倍率：按所选 roll 值换算（T1 <c>(-60–-55)%</c> → 0.4 ~ 0.45，
    /// T2 <c>(-35–-30)%</c> → 0.65 ~ 0.70）；未提供 roll 时取区间上限满值（T1 -55 → 0.45 / T2 -30 → 0.70）。
    /// 无区间（兼容 legacy 直接启用 0 号槽）时按档位下限取 T1 0.4 / T2 0.65。
    /// </summary>
    public static double ValueScaleForBaseTraitSlotAffix(
        MemoryRevivalAffixDefinition? affix,
        IReadOnlyList<double>? rollValues = null)
    {
        int rangeIndex = RollRangeIndexForBaseTraitSlotAffix(affix);
        if (rangeIndex >= 0)
        {
            EquipmentAffixRange range = affix!.Ranges[rangeIndex];
            double roll = rollValues is not null && rangeIndex < rollValues.Count && double.IsFinite(rollValues[rangeIndex])
                ? rollValues[rangeIndex]
                : range.Max;
            return MemoryRules.ValueScaleFromRollPercent(Math.Clamp(roll, range.Min, range.Max));
        }

        return MaxRarityForBaseTraitSlotAffix(affix) == MemoryRarity.Rare
            ? MemoryRules.BaseTraitSlotT2ValueScale
            : MemoryRules.BaseTraitSlotT1ValueScale;
    }

    /// <summary>0 号槽当前允许安装的最高稀有度（对应词缀档位；无词缀时不限制）。</summary>
    public MemoryRarity BaseTraitSlotMaxRarity => MaxRarityForBaseTraitSlotAffix(BaseTraitSlotAffix);

    /// <summary>0 号槽当前允许安装的追忆种类（对应词缀内描述的本源 / 守己 / 奋进）。</summary>
    public MemoryKind BaseTraitSlotKind => BaseTraitSlotKindFor(BaseTraitSlotAffix);

    /// <summary>解锁 0 号槽词缀当前的数值减免 roll 区间（如 -60 ~ -55）；无数值区间时为 <c>null</c>。</summary>
    public EquipmentAffixRange? BaseTraitSlotRollRange => RollRangeForBaseTraitSlotAffix(BaseTraitSlotAffix);

    /// <summary>解锁 0 号槽词缀当前 roll 区间下标；无数值区间时为 -1。</summary>
    public int BaseTraitSlotRollRangeIndex => RollRangeIndexForBaseTraitSlotAffix(BaseTraitSlotAffix);

    /// <summary>解锁 0 号槽词缀当前所选的 roll 百分比（如 -55）；无数值区间时为 <c>null</c>。</summary>
    public double? BaseTraitSlotRollValue
    {
        get
        {
            int rangeIndex = BaseTraitSlotRollRangeIndex;
            if (rangeIndex < 0)
            {
                return null;
            }

            EquipmentAffixRange range = BaseTraitSlotAffix!.Ranges[rangeIndex];
            IReadOnlyList<double> rolls = BaseTraitSlotRevivalSource?.RevivalAffixRollValues ?? Array.Empty<double>();
            return rangeIndex < rolls.Count && double.IsFinite(rolls[rangeIndex])
                ? Math.Clamp(rolls[rangeIndex], range.Min, range.Max)
                : range.Max;
        }
    }

    /// <summary>0 号槽当前的基础 / 随机词缀数值倍率（由解锁词缀的 roll 值直接决定，默认满值）。</summary>
    public double BaseTraitSlotValueScale
        => ValueScaleForBaseTraitSlotAffix(BaseTraitSlotAffix, BaseTraitSlotRevivalSource?.RevivalAffixRollValues);

    /// <summary>调整解锁 0 号槽复苏词缀的 roll 值并同步 0 号槽数值倍率（保留已装配词条与各自 roll）。</summary>
    public void SetBaseTraitSlotRollValue(double rollValue)
    {
        int rangeIndex = BaseTraitSlotRollRangeIndex;
        if (BaseTraitSlotRevivalSource is null || rangeIndex < 0)
        {
            return;
        }

        EquipmentAffixRange range = BaseTraitSlotAffix!.Ranges[rangeIndex];
        BaseTraitSlotRevivalSource.SetRevivalAffixRoll(rangeIndex, Math.Clamp(rollValue, range.Min, range.Max));
        if (BaseTraitMemory is not null)
        {
            SetBaseTraitMemoryEnabled(true);
        }
    }

    /// <summary>0 号槽可选稀有度列表（由高到低中仅保留不超过词缀上限的档位）。</summary>
    public IReadOnlyList<MemoryRarity> AllowedRaritiesForBaseTraitSlot
        => MemoryRarities.All.Where(r => r <= BaseTraitSlotMaxRarity).ToList();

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

    /// <summary>词缀种类切换时重建 0 号槽追忆，保留已装配词条 / roll / 档位并按新词缀上限钳制稀有度。</summary>
    private static MemoryState RebuildBaseTraitMemory(MemoryState source, MemoryKind kind, double scale, MemoryRarity maxRarity)
    {
        var copy = new MemoryState(kind)
        {
            BaseAndRandomValueScale = scale,
        };
        copy.SetRarity(source.Rarity > maxRarity ? maxRarity : source.Rarity);

        if (source.BaseAffix is { } baseAffix)
        {
            copy.SetBaseAffix(baseAffix.Definition);
            copy.SetAffixRoll(MemoryAffixSlot.Base, 0, baseAffix.Ratio);
        }

        for (int i = 0; i < MemoryRules.InherentAffixCount; i++)
        {
            if (source.InherentAffixes[i] is { } inherent)
            {
                copy.SetInherent(i, inherent.Definition, inherent.TierIndex, inherent.Ratio);
            }
        }

        for (int i = 0; i < MemoryRules.RandomAffixCount; i++)
        {
            if (source.RandomAffixes[i] is { } random)
            {
                copy.SetRandom(i, random.Definition, random.TierIndex, random.Ratio);
            }
        }

        if (source.HasBaseAttributeBonus20 && MemoryRules.CanHaveBaseAttributeBonus(copy.Rarity))
        {
            copy.SetBaseAttributeBonus20(true);
        }

        return copy;
    }
}
