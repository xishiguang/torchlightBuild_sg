using System.Globalization;

namespace TorchlightBuild.Core.Equipment;

/// <summary>
/// 基础词条里的一个数值项（来自 tlidb 的 text-mod）：闭区间 [<see cref="Min"/>, <see cref="Max"/>]，
/// 以及该数值是否为百分比（如 <c>+(20-24)%</c> 的 percent = true、<c>+(54-74)</c> 的 percent = false）。
/// 固定值（如 <c>+1</c>、<c>10</c>）的 <see cref="Min"/> = <see cref="Max"/>，<see cref="HasRange"/> 为 false。
/// </summary>
public sealed class EquipmentAffixRange
{
    public EquipmentAffixRange(double min, double max, bool percent)
    {
        if (double.IsNaN(min) || double.IsInfinity(min) || double.IsNaN(max) || double.IsInfinity(max))
        {
            throw new ArgumentException($"基础词条的数值区间必须有限：{min} ~ {max}。");
        }

        if (min > max)
        {
            throw new ArgumentException($"基础词条的数值区间下限 {min} 不能大于上限 {max}。", nameof(min));
        }

        Min = min;
        Max = max;
        Percent = percent;
    }

    /// <summary>数值下限。</summary>
    public double Min { get; }

    /// <summary>数值上限。</summary>
    public double Max { get; }

    /// <summary>是否为百分比数值（文本里该数值后面紧跟 %）。</summary>
    public bool Percent { get; }

    /// <summary>是否是波动区间（下限 ≠ 上限）。</summary>
    public bool HasRange => Max - Min > 1e-9;

    /// <summary>按品质比例 [0, 1] 取值：0 = 下限，1 = 上限；固定值恒为 <see cref="Min"/>。</summary>
    public double ValueAt(double ratio)
    {
        if (!HasRange)
        {
            return Min;
        }

        double clamped = double.IsNaN(ratio) ? 1 : Math.Clamp(ratio, 0.0, 1.0);
        return Min + clamped * (Max - Min);
    }

    /// <summary>数值的展示格式：整数不带小数点，其余去掉多余尾零（最多 3 位小数）。</summary>
    public static string FormatNumber(double value)
    {
        double rounded = Math.Round(value, 3, MidpointRounding.AwayFromZero);
        return Math.Abs(rounded - Math.Round(rounded)) < 1e-9
            ? ((long)Math.Round(rounded)).ToString(CultureInfo.InvariantCulture)
            : rounded.ToString("0.###", CultureInfo.InvariantCulture);
    }

    public override string ToString()
    {
        string unit = Percent ? "%" : string.Empty;
        return HasRange
            ? $"{FormatNumber(Min)}-{FormatNumber(Max)}{unit}"
            : $"{FormatNumber(Min)}{unit}";
    }
}
