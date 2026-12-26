using System.Collections.ObjectModel;

namespace TorchlightBuild.Core.Affix;

/// <summary>
/// 单个属性键（同名）的聚合结果：
/// <code>最终值 = (基础值 + FlatBonus) × (1 + IncreasedPercentSum / 100) × ExtraMultiplier</code>
/// </summary>
public sealed class StatTotal
{
    internal StatTotal(
        string stat,
        double flatBonus,
        double increasedPercentSum,
        double extraMultiplier,
        IReadOnlyList<RolledAffix> contributions)
    {
        Stat = stat;
        FlatBonus = flatBonus;
        IncreasedPercentSum = increasedPercentSum;
        ExtraMultiplier = extraMultiplier;
        Contributions = contributions;
    }

    /// <summary>属性键。</summary>
    public string Stat { get; }

    /// <summary>普通词条（固定值）的代数和。</summary>
    public double FlatBonus { get; }

    /// <summary>普通词条（百分比）的百分点之和，例如 18 表示 +18%。</summary>
    public double IncreasedPercentSum { get; }

    /// <summary>额外词条的连乘结果：Π(1 + 数值%%)，没有额外词条时为 1。</summary>
    public double ExtraMultiplier { get; }

    /// <summary>参与该属性聚合的全部词条实例（按输入顺序）。</summary>
    public IReadOnlyList<RolledAffix> Contributions { get; }

    /// <summary>把聚合结果套用到基础值上，得到最终值。</summary>
    public double Apply(double baseValue) => (baseValue + FlatBonus) * (1.0 + IncreasedPercentSum / 100.0) * ExtraMultiplier;
}

/// <summary>
/// 一组词条实例聚合后的全部结果，按属性键（“同名”）分桶。
/// </summary>
public sealed class AffixTotals
{
    /// <summary>空聚合结果（任何属性都原样返回基础值）。</summary>
    public static AffixTotals Empty { get; } = new(new Dictionary<string, StatTotal>(StringComparer.Ordinal));

    internal AffixTotals(Dictionary<string, StatTotal> byStat)
    {
        ByStat = new ReadOnlyDictionary<string, StatTotal>(byStat);
    }

    /// <summary>按属性键组织的聚合结果。</summary>
    public IReadOnlyDictionary<string, StatTotal> ByStat { get; }

    /// <summary>涉及到的属性键数量。</summary>
    public int StatCount => ByStat.Count;

    /// <summary>取某个属性的聚合结果；没有词条涉及该属性时返回 <c>null</c>。</summary>
    public StatTotal? For(string stat)
        => !string.IsNullOrEmpty(stat) && ByStat.TryGetValue(stat, out StatTotal? total) ? total : null;

    /// <summary>把聚合结果套用到某个属性的基础值；没有词条涉及该属性时原样返回基础值。</summary>
    public double Apply(string stat, double baseValue) => For(stat)?.Apply(baseValue) ?? baseValue;
}
