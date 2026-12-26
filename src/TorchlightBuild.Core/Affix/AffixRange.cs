namespace TorchlightBuild.Core.Affix;

/// <summary>
/// 词条在某个 t 阶下的数值波动区间 [Min, Max]（闭区间）。
/// 词条的实际数值是落在该区间内的一个掷出值（见 <see cref="RolledAffix"/>）。
/// </summary>
public readonly struct AffixRange
{
    private const double Tolerance = 1e-9;

    public AffixRange(double min, double max)
    {
        if (double.IsNaN(min) || double.IsNaN(max) || double.IsInfinity(min) || double.IsInfinity(max))
        {
            throw new ArgumentException("词条数值区间必须是有限数字。");
        }

        if (min > max)
        {
            throw new ArgumentException($"词条数值区间下限 {min} 不能大于上限 {max}。");
        }

        Min = min;
        Max = max;
    }

    /// <summary>区间下限（该 t 阶的最差取值）。</summary>
    public double Min { get; }

    /// <summary>区间上限（该 t 阶的最好取值）。</summary>
    public double Max { get; }

    /// <summary>判断一个掷出值是否落在区间内（含端点，带浮点容差）。</summary>
    public bool Contains(double value) => value >= Min - Tolerance && value <= Max + Tolerance;

    /// <summary>按随机数在区间内均匀掷出一个值。</summary>
    public double Roll(Random random)
    {
        ArgumentNullException.ThrowIfNull(random);
        return Min + random.NextDouble() * (Max - Min);
    }

    /// <summary>
    /// 按比例 [0, 1] 取区间内的一个值：0 取下限，1 取上限。
    /// 用于按“词条品质百分比”确定数值（也便于测试与界面滑条）。
    /// </summary>
    public double RollAt(double ratio)
    {
        double clamped = double.IsNaN(ratio) ? 0 : Math.Clamp(ratio, 0.0, 1.0);
        return Min + clamped * (Max - Min);
    }

    public override string ToString() => $"[{Min}, {Max}]";
}
