namespace TorchlightBuild.Core.Memories;

/// <summary>
/// 一个槽位上的追忆实例：种类（= 槽位）+ 稀有度 + 已选词条
/// （1 基础词条、2 固有词条、2 随机词条）+ 两个独立可选栏（追忆复苏词缀、20% 基础属性加成）。
/// <para>两个独立可选栏<strong>不占用原本的 5 个词条位</strong>，不计入 <see cref="AllAffixes"/> 与 <see cref="HasAnyAffix"/>；
/// 追忆复苏词缀最多 1 条且仅作用于英雄追忆，带「英雄特性限定」的仅限对应英雄/基础特性生效并使用；
/// +20% 基础属性加成仅作用于装配了追忆复苏词缀的那件英雄追忆（且仅限稀有 30 级 / 卓越 40 级，至臻 50 级不适用），
/// 开启后直接按 ×1.2 计入本件追忆基础（基底）词条的数值与展示；清除或转移复苏词缀时自动清除该加成。</para>
/// <para>
/// 规则（见 AGENTS.md 第 8 节）：追忆等级与稀有度绑定且不可修改 —— 稀有 30 级 / 卓越 40 级 / 至臻 50 级
/// （默认稀有 30 级）；追忆等级 30 级时该追忆提供的特性等级 +1、50 级再 +1（即稀有 / 卓越 +1、至臻 +2）；
/// 基础词条数值随追忆稀有度变化（三档：稀有 / 卓越 / 至臻，对应追忆等级 30 / 40 / 50）；
/// 同一追忆的 2 条固有词缀之间、2 条随机词缀之间不会出现两条相同类型（同名 / 同属性键）词缀；
/// 固有词缀与随机词缀允许出现同一条词缀，基础词条不参与该互斥。
/// </para>
/// </summary>
public sealed class MemoryState
{
    private readonly MemoryAffixRef?[] _inherent = new MemoryAffixRef?[MemoryRules.InherentAffixCount];
    private readonly MemoryAffixRef?[] _random = new MemoryAffixRef?[MemoryRules.RandomAffixCount];

    public MemoryState(MemoryKind kind)
    {
        Kind = kind;
    }

    /// <summary>追忆种类（Origin / Discipline / Progress），对应槽位 1 / 2 / 3。</summary>
    public MemoryKind Kind { get; }

    /// <summary>
    /// 追忆复苏 / 基础特性槽的基础词条与随机词条数值倍率（默认 1；[人造月亮] 槽位为 0.4，即 -60%）。
    /// 固有词条不受该倍率影响（保留「英雄特性等级 +2」等固有词缀的完整数值）。
    /// </summary>
    public double BaseAndRandomValueScale { get; set; } = 1.0;

    /// <summary>
    /// 装配追忆复苏词缀的稀有 / 卓越英雄追忆「+20% 基础属性加成」对应的基底词条倍率（开启 ×1.2，否则 ×1.0）；
    /// 直接作用于本件追忆的基础（基底）词条，与复苏 / 0 号槽的 <see cref="BaseAndRandomValueScale"/> 相乘叠加。
    /// </summary>
    public double BaseAttributeBonusScale
        => HasBaseAttributeBonus20 ? 1.0 + MemoryRules.BaseAttributeBonusPercent / 100.0 : 1.0;

    /// <summary>各词条位的最终数值倍率：固有不变，基础词条叠加 +20% 基础属性加成，随机词条仅受复苏倍率影响。</summary>
    public double ValueScaleFor(MemoryAffixSlot slot) => slot switch
    {
        MemoryAffixSlot.Inherent => 1.0,
        MemoryAffixSlot.Base => BaseAndRandomValueScale * BaseAttributeBonusScale,
        _ => BaseAndRandomValueScale,
    };

    /// <summary>词条在追忆复苏倍率下的实际有效数值。</summary>
    public double EffectiveAffixValue(MemoryAffixRef affix)
    {
        ArgumentNullException.ThrowIfNull(affix);
        double raw = affix.Definition.Slot == MemoryAffixSlot.Base
            ? affix.Definition.ValueAt(affix.Definition.TierIndexForRarity(Rarity), affix.Ratio)
            : affix.Value;
        return raw * ValueScaleFor(affix.Definition.Slot);
    }

    /// <summary>词条在追忆复苏倍率下的展示文本。</summary>
    public string EffectiveAffixDisplayText(MemoryAffixRef affix)
        => affix.DisplayTextScaled(ValueScaleFor(affix.Definition.Slot));

    /// <summary>槽位编号：1 / 2 / 3。</summary>
    public int Slot => (int)Kind;

    /// <summary>稀有度，与追忆等级绑定。默认稀有（紫色，30 级）。</summary>
    public MemoryRarity Rarity { get; private set; } = MemoryRarity.Rare;

    /// <summary>追忆等级：完全由稀有度决定且不可修改（稀有 30 / 卓越 40 / 至臻 50）。</summary>
    public int Level => Rarity.MaxLevel();

    /// <summary>当前等级（= 稀有度绑定的等级）。</summary>
    public int MaxLevel => Rarity.MaxLevel();

    /// <summary>追忆等级带来的特性等级加成：30 级 +1，50 级再 +1（0 ~ 2）。</summary>
    public int TraitLevelBonusFromLevel => MemoryRules.TraitLevelBonusFromLevel(Level);

    /// <summary>该追忆词条提供的「英雄特性等级」固定值合计（如固有词条 +2；纯文本词条不计）。</summary>
    public int TraitLevelFlat
    {
        get
        {
            double total = 0;
            foreach (MemoryAffixRef affix in AllAffixes)
            {
                MemoryAffixDefinition definition = affix.Definition;
                if (!definition.Numeric || definition.Stat != StatKeys.TraitLevel)
                {
                    continue;
                }

                double raw = definition.Slot == MemoryAffixSlot.Base
                    ? definition.ValueAt(definition.TierIndexForRarity(Rarity), affix.Ratio)
                    : affix.Value;
                total += raw * ValueScaleFor(definition.Slot);
            }

            return (int)Math.Round(total, MidpointRounding.AwayFromZero);
        }
    }

    /// <summary>
    /// 该追忆为「对应特性」提供的特性等级总加成 = 强化等级加成（30 / 50 级各 +1）+ 词条固定值。
    /// 特性与追忆一一对应（按需求等级）：45 级特性 ↔ 本源的追忆、60 级特性 ↔ 守己的追忆、75 级特性 ↔ 奋进的追忆。
    /// </summary>
    public int TraitLevelBonus => TraitLevelBonusFromLevel + TraitLevelFlat;

    /// <summary>基础词条（1 条）。</summary>
    public MemoryAffixRef? BaseAffix { get; private set; }

    /// <summary>固有词条（2 条，按槽位先后）。</summary>
    public IReadOnlyList<MemoryAffixRef?> InherentAffixes => _inherent;

    /// <summary>随机词条（2 条，按槽位先后）。</summary>
    public IReadOnlyList<MemoryAffixRef?> RandomAffixes => _random;

    private IReadOnlyList<double> _revivalAffixRollValues = Array.Empty<double>();

    /// <summary>
    /// 独立可选栏 1：追忆复苏词缀（最多 1 条；不占用原本 5 个词条位），始终为词缀库中对应 T 阶的规范定义（保留原始区间文本）。
    /// 仅作用于英雄追忆，最多只生效一条；带「英雄特性限定」的仅限对应英雄与基础特性生效并使用。
    /// </summary>
    public MemoryRevivalAffixDefinition? RevivalAffix { get; private set; }

    /// <summary>
    /// 当前复苏词缀各数值区间的 roll 值（与 <see cref="MemoryRevivalAffixDefinition.Ranges"/> 对齐；未装配或无数值区间时为空列表）。
    /// 默认满值（各区间上限）。
    /// </summary>
    public IReadOnlyList<double> RevivalAffixRollValues => _revivalAffixRollValues;

    /// <summary>当前复苏词缀按所选 roll 值渲染的效果文本（未装配时为空串）。</summary>
    public string RevivalAffixEffectText => RevivalAffix?.EffectTextForRolls(_revivalAffixRollValues) ?? string.Empty;

    /// <summary>
    /// 本件追忆是否允许开启「+20% 基础属性加成」：必须装配了追忆复苏词缀（即游戏内带有追忆复苏词缀的那件英雄追忆），
    /// 且稀有度满足 <see cref="MemoryRules.CanHaveBaseAttributeBonus"/>（稀有 / 卓越，至臻不适用）。
    /// </summary>
    public bool CanHaveBaseAttributeBonus
        => RevivalAffix is not null && MemoryRules.CanHaveBaseAttributeBonus(Rarity);

    /// <summary>
    /// 独立可选栏 2：追忆复苏时有概率获得的「+20% 基础属性加成」（不占用原本 5 个词条位）。
    /// 仅 <see cref="CanHaveBaseAttributeBonus"/> 为真时可开启；
    /// 开启后直接按 ×1.2 计入本件追忆基础（基底）词条的数值、展示文本与汇总计算（见 <see cref="BaseAttributeBonusScale"/>）。
    /// </summary>
    public bool HasBaseAttributeBonus20 { get; private set; }

    /// <summary>是否装配了任意一条原本词条（不含两个独立可选栏）。</summary>
    public bool HasAnyAffix => BaseAffix is not null || _inherent.Any(a => a is not null) || _random.Any(a => a is not null);

    /// <summary>已选的全部非空词缀（基础 → 固有 → 随机）。</summary>
    public IEnumerable<MemoryAffixRef> AllAffixes
    {
        get
        {
            if (BaseAffix is not null)
            {
                yield return BaseAffix;
            }

            foreach (MemoryAffixRef? affix in _inherent)
            {
                if (affix is not null)
                {
                    yield return affix;
                }
            }

            foreach (MemoryAffixRef? affix in _random)
            {
                if (affix is not null)
                {
                    yield return affix;
                }
            }
        }
    }

    /// <summary>
    /// 设置稀有度：等级随稀有度自动变为绑定等级（稀有 30 / 卓越 40 / 至臻 50），并同步基础词条档位；
    /// 固有 / 随机词条按新稀有度上限钳制（稀有最高 T2、卓越最高 T1、至臻最高 T0，超出的高档自动降到允许的最佳档并保留 roll 品质比例）；
    /// 切换到至臻（不可获得 20% 基础属性加成）时自动清除该可选栏。
    /// </summary>
    public void SetRarity(MemoryRarity rarity)
    {
        Rarity = rarity;
        if (!MemoryRules.CanHaveBaseAttributeBonus(rarity))
        {
            HasBaseAttributeBonus20 = false;
        }

        SyncBaseTier();
        ClampTieredAffixes();
    }

    /// <summary>
    /// 设置 / 清空追忆复苏词缀可选栏（传 <c>null</c> 清空并清空 roll 值；不占用原本词条位，最多 1 条）。
    /// <paramref name="rollValues"/> 为各数值区间的 roll 值，未传或缺位时默认取该区间上限满值，越界自动钳制。
    /// </summary>
    public void SetRevivalAffix(MemoryRevivalAffixDefinition? definition, IReadOnlyList<double>? rollValues = null)
    {
        RevivalAffix = definition;
        _revivalAffixRollValues = definition is null ? Array.Empty<double>() : definition.NormalizeRollValues(rollValues);
        // +20% 基础属性加成只作用于带有追忆复苏词缀的英雄追忆：失去复苏词缀（或稀有度不支持）时自动清除
        if (!CanHaveBaseAttributeBonus)
        {
            HasBaseAttributeBonus20 = false;
        }
    }

    /// <summary>调整当前复苏词缀第 <paramref name="rangeIndex"/> 个数值区间的 roll 值（越界忽略；钳制到该区间范围）。</summary>
    public void SetRevivalAffixRoll(int rangeIndex, double value)
    {
        if (RevivalAffix is null || rangeIndex < 0 || rangeIndex >= RevivalAffix.Ranges.Count)
        {
            return;
        }

        _revivalAffixRollValues = RevivalAffix.NormalizeRollValues(
            _revivalAffixRollValues.Select((v, i) => i == rangeIndex ? value : v).ToArray());
    }

    /// <summary>
    /// 设置 / 清空「+20% 基础属性加成」可选栏（不占用原本词条位）。
    /// 仅装配了追忆复苏词缀的稀有（30 级）/ 卓越（40 级）英雄追忆可获得；至臻（50 级）与未装配复苏词缀的追忆不可开启。
    /// </summary>
    public void SetBaseAttributeBonus20(bool enabled)
    {
        if (enabled && RevivalAffix is null)
        {
            throw new InvalidOperationException(
                $"仅装配了追忆复苏词缀的英雄追忆可获得 {MemoryRules.BaseAttributeBonusPercent}% 基础属性加成（当前追忆未装配复苏词缀）。");
        }

        if (enabled && !MemoryRules.CanHaveBaseAttributeBonus(Rarity))
        {
            throw new InvalidOperationException(
                $"{Rarity.DisplayName()}追忆不可获得 {MemoryRules.BaseAttributeBonusPercent}% 基础属性加成（仅稀有 / 卓越可选，至臻不适用）。");
        }

        HasBaseAttributeBonus20 = enabled;
    }

    /// <summary>装配 / 清空基础词条（传 <c>null</c> 清空）。基础词条的档位由追忆稀有度决定（稀有 / 卓越 / 至臻）。</summary>
    public void SetBaseAffix(MemoryAffixDefinition? definition)
    {
        if (definition is null)
        {
            BaseAffix = null;
            return;
        }

        if (definition.Slot != MemoryAffixSlot.Base)
        {
            throw new ArgumentException($"词缀 {definition.Id} 不是基础词条，请用 SetInherent / SetRandom 装配。", nameof(definition));
        }

        BaseAffix = new MemoryAffixRef(definition, definition.TierIndexForRarity(Rarity));
    }

    /// <summary>
    /// 判断两条追忆词缀是否属于同一类型：显示名相同（或归属属性键相同）。
    /// 用于「同一追忆的 2 条固有词缀之间、2 条随机词缀之间各自不会出现两条相同类型词缀」约束。
    /// </summary>
    public static bool IsSameAffixType(MemoryAffixDefinition a, MemoryAffixDefinition b)
        => string.Equals(a.Name, b.Name, StringComparison.Ordinal)
           || string.Equals(a.Stat, b.Stat, StringComparison.Ordinal);

    /// <summary>
    /// 查找指定词缀已被当前追忆**同一词条位类别**其他槽位占用的槽位标签（如「固有 1」「随机 2」）；未被占用返回 <c>null</c>。
    /// 仅 2 条固有词缀之间、2 条随机词缀之间各自互斥；固有与随机**互不影响**，随机词条可以选择与固有词条相同类型（同名 / 同属性键）的词缀；基础词条（1 条）不参与。
    /// <paramref name="slot"/> + <paramref name="index"/> 指定的当前槽位自身会被排除，允许原槽位重选或换档。
    /// </summary>
    public string? FindAffixOccupiedSlotLabel(MemoryAffixDefinition? definition, MemoryAffixSlot slot, int index)
    {
        if (definition is null || slot == MemoryAffixSlot.Base)
        {
            return null;
        }

        if (slot == MemoryAffixSlot.Inherent)
        {
            for (int i = 0; i < _inherent.Length; i++)
            {
                if (i == index)
                {
                    continue;
                }

                if (_inherent[i] is { } inherent && IsSameAffixType(inherent.Definition, definition))
                {
                    return $"固有 {i + 1}";
                }
            }

            return null;
        }

        for (int i = 0; i < _random.Length; i++)
        {
            if (i == index)
            {
                continue;
            }

            if (_random[i] is { } random && IsSameAffixType(random.Definition, definition))
            {
                return $"随机 {i + 1}";
            }
        }

        return null;
    }

    /// <summary>指定词缀是否已被当前追忆同一词条位类别的其他槽位选用（固有之间 / 随机之间各自互斥，固有与随机可相同）。</summary>
    public bool IsAffixSelectedElsewhere(MemoryAffixDefinition? definition, MemoryAffixSlot slot, int index)
        => FindAffixOccupiedSlotLabel(definition, slot, index) is not null;

    /// <summary>按当前稀有度上限钳制档位下标（基础词条按稀有度取值，不在此处理）。</summary>
    private int ClampTierIndex(MemoryAffixDefinition definition, int tierIndex)
        => definition.Slot == MemoryAffixSlot.Base
            ? Math.Clamp(tierIndex, 0, definition.TierCount - 1)
            : definition.ClampTierIndexForRarity(tierIndex, Rarity);

    /// <summary>稀有度变化后把已装配的固有 / 随机词条档位钳制到新稀有度允许的范围（保留 roll 品质比例）。</summary>
    private void ClampTieredAffixes()
    {
        for (int i = 0; i < _inherent.Length; i++)
        {
            if (_inherent[i] is { } affix)
            {
                int clamped = ClampTierIndex(affix.Definition, affix.TierIndex);
                if (clamped != affix.TierIndex)
                {
                    _inherent[i] = affix.With(clamped);
                }
            }
        }

        for (int i = 0; i < _random.Length; i++)
        {
            if (_random[i] is { } affix)
            {
                int clamped = ClampTierIndex(affix.Definition, affix.TierIndex);
                if (clamped != affix.TierIndex)
                {
                    _random[i] = affix.With(clamped);
                }
            }
        }
    }

    /// <summary>装配 / 清空一条固有词条（<paramref name="index"/> 为 0 或 1；传 <c>null</c> 清空）。2 条固有词缀之间不可重复同类型；与随机词缀互不影响。</summary>
    public void SetInherent(int index, MemoryAffixDefinition? definition, int tierIndex = 0, double ratio = MemoryAffixRef.DefaultRatio)
    {
        int target = ValidateIndex(index, MemoryRules.InherentAffixCount);
        MemoryAffixRef? candidate = CreateRef(definition, MemoryAffixSlot.Inherent, definition is null ? tierIndex : ClampTierIndex(definition, tierIndex), ratio);
        string? occupied = FindAffixOccupiedSlotLabel(candidate?.Definition, MemoryAffixSlot.Inherent, target);
        if (occupied is not null)
        {
            throw new InvalidOperationException(
                $"追忆的 2 条固有词缀不可出现两条相同类型词缀：「{definition!.Name}」已选于{occupied}。");
        }

        _inherent[target] = candidate;
    }

    /// <summary>装配 / 清空一条随机词条（<paramref name="index"/> 为 0 或 1；传 <c>null</c> 清空）。2 条随机词缀之间不可重复同类型；与固有词缀互不影响（可与固有选择相同词条）。</summary>
    public void SetRandom(int index, MemoryAffixDefinition? definition, int tierIndex = 0, double ratio = MemoryAffixRef.DefaultRatio)
    {
        int target = ValidateIndex(index, MemoryRules.RandomAffixCount);
        MemoryAffixRef? candidate = CreateRef(definition, MemoryAffixSlot.Random, definition is null ? tierIndex : ClampTierIndex(definition, tierIndex), ratio);
        string? occupied = FindAffixOccupiedSlotLabel(candidate?.Definition, MemoryAffixSlot.Random, target);
        if (occupied is not null)
        {
            throw new InvalidOperationException(
                $"追忆的 2 条随机词缀不可出现两条相同类型词缀：「{definition!.Name}」已选于{occupied}。");
        }

        _random[target] = candidate;
    }

    /// <summary>按词条位与序号取词条（基础只有序号 0）。</summary>
    public MemoryAffixRef? GetAffix(MemoryAffixSlot slot, int index) => slot switch
    {
        MemoryAffixSlot.Base => index == 0 ? BaseAffix : throw new ArgumentOutOfRangeException(nameof(index), "基础词条位只有 1 个（序号 0）。"),
        MemoryAffixSlot.Inherent => _inherent[ValidateIndex(index, MemoryRules.InherentAffixCount)],
        MemoryAffixSlot.Random => _random[ValidateIndex(index, MemoryRules.RandomAffixCount)],
        _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, "未知的追忆词条位。"),
    };

    /// <summary>按词条位与序号装配 / 清空词条（传 <c>null</c> 清空）。</summary>
    public void SetAffix(MemoryAffixSlot slot, int index, MemoryAffixDefinition? definition, int tierIndex = 0, double ratio = MemoryAffixRef.DefaultRatio)
    {
        switch (slot)
        {
            case MemoryAffixSlot.Base:
                if (index != 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(index), "基础词条位只有 1 个（序号 0）。");
                }

                SetBaseAffix(definition);
                break;
            case MemoryAffixSlot.Inherent:
                SetInherent(index, definition, tierIndex, ratio);
                break;
            case MemoryAffixSlot.Random:
                SetRandom(index, definition, tierIndex, ratio);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(slot), slot, "未知的追忆词条位。");
        }
    }

    /// <summary>
    /// 按词条位与序号设置已装配固有（或随机）词缀的 T 档位下标（0 = 最好档，如 T1；越界自动钳制），
    /// 并按当前稀有度上限钳制（稀有最高 T2、卓越最高 T1、至臻最高 T0），
    /// 保持当前 roll 品质比例不变并更新数值与文本；未装配词缀或基础词条（档位随稀有度）时忽略。
    /// </summary>
    public void SetAffixTier(MemoryAffixSlot slot, int index, int tierIndex)
    {
        switch (slot)
        {
            case MemoryAffixSlot.Base:
                return;
            case MemoryAffixSlot.Inherent:
                int inherentIndex = ValidateIndex(index, MemoryRules.InherentAffixCount);
                if (_inherent[inherentIndex] is { } inherent)
                {
                    _inherent[inherentIndex] = inherent.With(ClampTierIndex(inherent.Definition, tierIndex));
                }

                break;
            case MemoryAffixSlot.Random:
                int randomIndex = ValidateIndex(index, MemoryRules.RandomAffixCount);
                if (_random[randomIndex] is { } random)
                {
                    _random[randomIndex] = random.With(ClampTierIndex(random.Definition, tierIndex));
                }

                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(slot), slot, "未知的追忆词条位。");
        }
    }

    /// <summary>
    /// 按词条位与序号设置已选词缀的 roll 值（品质比例 [0, 1]）；未装配词缀时忽略。
    /// 只改变数值与展示文本，不改变词缀定义与档位。
    /// </summary>
    public void SetAffixRoll(MemoryAffixSlot slot, int index, double ratio)
    {
        double clamped = double.IsNaN(ratio) ? MemoryAffixRef.DefaultRatio : Math.Clamp(ratio, 0.0, 1.0);
        switch (slot)
        {
            case MemoryAffixSlot.Base:
                if (index != 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(index), "基础词条位只有 1 个（序号 0）。");
                }

                if (BaseAffix is not null)
                {
                    BaseAffix = BaseAffix.With(BaseAffix.TierIndex, clamped);
                }

                break;
            case MemoryAffixSlot.Inherent:
                int inherentIndex = ValidateIndex(index, MemoryRules.InherentAffixCount);
                if (_inherent[inherentIndex] is { } inherent)
                {
                    _inherent[inherentIndex] = inherent.With(inherent.TierIndex, clamped);
                }

                break;
            case MemoryAffixSlot.Random:
                int randomIndex = ValidateIndex(index, MemoryRules.RandomAffixCount);
                if (_random[randomIndex] is { } random)
                {
                    _random[randomIndex] = random.With(random.TierIndex, clamped);
                }

                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(slot), slot, "未知的追忆词条位。");
        }
    }

    /// <summary>清空原本 5 个词条位（保留稀有度、等级与两个独立可选栏）。</summary>
    public void ClearAffixes()
    {
        BaseAffix = null;
        Array.Clear(_inherent, 0, _inherent.Length);
        Array.Clear(_random, 0, _random.Length);
    }

    /// <summary>
    /// 基础（基底）词条在当前稀有度档位下换算出的最终数值（含 +20% 基础属性加成与复苏倍率）；未装配时返回 0。
    /// </summary>
    public double BaseAffixValue => BaseAffix is null ? 0 : EffectiveAffixValue(BaseAffix);

    /// <summary>基础（基底）词条在当前稀有度与所选 roll 值下的展示文本（含 +20% 基础属性加成与复苏倍率）；未装配时返回空串。</summary>
    public string BaseAffixText => BaseAffix is null ? string.Empty : EffectiveAffixDisplayText(BaseAffix);

    /// <summary>基础词条在当前稀有度下对应的档位标签（稀有 / 卓越 / 至臻）；未装配时为 null。</summary>
    public string? BaseAffixTierLabel => BaseAffix is null
        ? null
        : BaseAffix.Definition.TierAt(BaseAffix.Definition.TierIndexForRarity(Rarity)).Label;

    private void SyncBaseTier()
    {
        if (BaseAffix is null)
        {
            return;
        }

        int tierIndex = BaseAffix.Definition.TierIndexForRarity(Rarity);
        if (tierIndex != BaseAffix.TierIndex)
        {
            BaseAffix = BaseAffix.With(tierIndex);
        }
    }

    private static MemoryAffixRef? CreateRef(MemoryAffixDefinition? definition, MemoryAffixSlot expectedSlot, int tierIndex, double ratio)
    {
        if (definition is null)
        {
            return null;
        }

        if (definition.Slot != expectedSlot)
        {
            throw new ArgumentException(
                $"词缀 {definition.Id} 的词条位是 {definition.Slot.DisplayName()}，不能装配到 {expectedSlot.DisplayName()} 位。", nameof(definition));
        }

        return new MemoryAffixRef(definition, tierIndex, ratio);
    }

    private static int ValidateIndex(int index, int count)
    {
        if (index < 0 || index >= count)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, $"词条序号必须在 0 ~ {count - 1} 之间。");
        }

        return index;
    }
}
