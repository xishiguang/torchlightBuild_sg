namespace TorchlightBuild.Core.Affix;

/// <summary>
/// 词条实例：某条词条定义在某个 t 阶下掷出的具体数值（落在该阶区间内）。
/// 物品（追忆、装备、天赋、神格、天命、宠物）由一组 <see cref="RolledAffix"/> 构成。
/// </summary>
public sealed class RolledAffix
{
    /// <param name="definition">词条定义。</param>
    /// <param name="tier">该实例的 t 阶。</param>
    /// <param name="value">掷出的数值，必须落在该 t 阶的区间内。</param>
    public RolledAffix(AffixDefinition definition, AffixTier tier, double value)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (double.IsNaN(value))
        {
            throw new ArgumentOutOfRangeException(nameof(value), "词条数值不能为 NaN。");
        }

        AffixRange range = definition.RangeOf(tier);
        if (!range.Contains(value))
        {
            throw new ArgumentOutOfRangeException(
                nameof(value),
                $"词条 {definition.Id} 在 {tier.DisplayName()} 阶的取值 {value} 超出区间 [{range.Min}, {range.Max}]。");
        }

        Definition = definition;
        Tier = tier;
        Value = value;
    }

    /// <summary>词条定义。</summary>
    public AffixDefinition Definition { get; }

    /// <summary>t 阶。</summary>
    public AffixTier Tier { get; }

    /// <summary>掷出的数值（单位见 <see cref="AffixDefinition.ValueType"/>）。</summary>
    public double Value { get; }

    /// <summary>归属的属性键（聚合时的“同名”依据）。</summary>
    public string Stat => Definition.Stat;

    /// <summary>普通 / 额外。</summary>
    public AffixKind Kind => Definition.Kind;

    /// <summary>在指定 t 阶按随机数掷出一个实例。</summary>
    public static RolledAffix Roll(AffixDefinition definition, AffixTier tier, Random random)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(random);
        return new RolledAffix(definition, tier, definition.RollValue(tier, random));
    }

    /// <summary>在指定 t 阶按比例 [0, 1] 取一个实例（0 = 下限，1 = 上限）。</summary>
    public static RolledAffix RollAt(AffixDefinition definition, AffixTier tier, double ratio)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return new RolledAffix(definition, tier, definition.RollValueAt(tier, ratio));
    }

    public override string ToString() => $"{Definition.Name} {Definition.Id} {Tier.DisplayName()} = {Value}";
}
