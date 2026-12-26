namespace TorchlightBuild.Core.Affix;

/// <summary>
/// 词条 t 阶。品质顺序（由高到低）：t0+ &gt; t0 &gt; t1 &gt; t2 &gt; t3。
/// 每个词条定义都必须为这 5 档分别给出数值波动区间。
/// </summary>
public enum AffixTier
{
    /// <summary>t0+：最高品质。</summary>
    T0Plus,

    /// <summary>t0。</summary>
    T0,

    /// <summary>t1。</summary>
    T1,

    /// <summary>t2。</summary>
    T2,

    /// <summary>t3：最低品质。</summary>
    T3,
}

public static class AffixTiers
{
    /// <summary>全部 5 个 t 阶，按品质由高到低排列。</summary>
    public static IReadOnlyList<AffixTier> All { get; } = new[]
    {
        AffixTier.T0Plus, AffixTier.T0, AffixTier.T1, AffixTier.T2, AffixTier.T3,
    };

    /// <summary>界面显示名：t0+ / t0 / t1 / t2 / t3。</summary>
    public static string DisplayName(this AffixTier tier) => tier switch
    {
        AffixTier.T0Plus => "t0+",
        AffixTier.T0 => "t0",
        AffixTier.T1 => "t1",
        AffixTier.T2 => "t2",
        AffixTier.T3 => "t3",
        _ => throw new ArgumentOutOfRangeException(nameof(tier), tier, "未知的词条 t 阶。"),
    };
}
