namespace TorchlightBuild.Core.Affix;

/// <summary>
/// 词条聚合器：把一组词条实例按属性键（同名）汇总成 <see cref="AffixTotals"/>。
/// <para>规则：</para>
/// <list type="bullet">
///   <item>普通词条 + 固定值：同一属性键的数值相加 → <see cref="StatTotal.FlatBonus"/>。</item>
///   <item>普通词条 + 百分比：同一属性键的百分点相加 → <see cref="StatTotal.IncreasedPercentSum"/>。</item>
///   <item>额外词条（必为百分比）：同一属性键各自贡献 (1 + 数值%) 并连乘 → <see cref="StatTotal.ExtraMultiplier"/>。</item>
/// </list>
/// </summary>
public static class AffixAggregator
{
    /// <summary>聚合任意数量的词条实例；传入空集合返回 <see cref="AffixTotals.Empty"/>。</summary>
    public static AffixTotals Aggregate(IEnumerable<RolledAffix> affixes)
    {
        ArgumentNullException.ThrowIfNull(affixes);

        var buckets = new Dictionary<string, Bucket>(StringComparer.Ordinal);
        foreach (RolledAffix affix in affixes)
        {
            if (affix is null)
            {
                throw new ArgumentException("词条实例列表中不能包含 null。", nameof(affixes));
            }

            if (!buckets.TryGetValue(affix.Stat, out Bucket? bucket))
            {
                bucket = new Bucket(affix.Stat);
                buckets.Add(affix.Stat, bucket);
            }

            bucket.Add(affix);
        }

        var totals = new Dictionary<string, StatTotal>(buckets.Count, StringComparer.Ordinal);
        foreach (KeyValuePair<string, Bucket> pair in buckets)
        {
            totals.Add(pair.Key, pair.Value.Build());
        }

        return new AffixTotals(totals);
    }

    private sealed class Bucket
    {
        private readonly string _stat;
        private readonly List<RolledAffix> _items = new();
        private double _flat;
        private double _increasedPercent;
        private double _extraMultiplier = 1.0;

        public Bucket(string stat) => _stat = stat;

        public void Add(RolledAffix affix)
        {
            _items.Add(affix);
            switch (affix.Kind)
            {
                case AffixKind.Normal when affix.Definition.ValueType == AffixValueType.Flat:
                    _flat += affix.Value;
                    break;
                case AffixKind.Normal:
                    _increasedPercent += affix.Value;
                    break;
                case AffixKind.Extra:
                    _extraMultiplier *= 1.0 + affix.Value / 100.0;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(affix), affix.Kind, "未知的词条类型。");
            }
        }

        public StatTotal Build()
            => new(_stat, _flat, _increasedPercent, _extraMultiplier, _items.ToList().AsReadOnly());
    }
}
