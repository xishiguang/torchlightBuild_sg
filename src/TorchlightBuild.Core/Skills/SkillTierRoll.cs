using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Affix;

namespace TorchlightBuild.Core.Skills;

/// <summary>
/// 专属辅助（华贵 / 崇高）Tier 档位效果文本的数值区间（<c>(6.5–7.0)%</c>、<c>(-8–-6)%</c>）解析与 roll 值折算。
/// <para>
/// 口径（2027-01-02 用户确认）：Tier 档位文本里的数值区间与装备词缀一致支持 roll 值——
/// 区间下限对应 roll 最低、上限对应 roll 最高（默认满值，取上限，与原口径一致）；
/// 按 roll 比例 [0, 1] 线性插值后把区间文本替换为具体数值，供既有解析器直接读取。
/// </para>
/// </summary>
public static class SkillTierRoll
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(1);
    private const RegexOptions Options = RegexOptions.Compiled | RegexOptions.CultureInvariant;

    /// <summary>Tier 文本里的括号数值区间；支持负数下限（如 <c>(-8–-6)</c>）与小数。</summary>
    private static readonly Regex RangeRegex = new(
        @"\(\s*(?<lo>[+-]?\d+(?:\.\d+)?)\s*[–—~\-]\s*(?<hi>[+-]?\d+(?:\.\d+)?)\s*\)",
        Options, Timeout);

    /// <summary>依次提取文本中的全部括号数值区间（与 <see cref="Materialize"/> 的 roll 顺序一一对应）。</summary>
    public static IReadOnlyList<AffixRange> ExtractRanges(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return Array.Empty<AffixRange>();
        }

        var ranges = new List<AffixRange>();
        foreach (Match match in RangeRegex.Matches(text))
        {
            if (TryReadRange(match, out AffixRange range))
            {
                ranges.Add(range);
            }
        }

        return ranges;
    }

    /// <summary>
    /// 按 roll 比例把文本中的括号区间替换为实际数值：比例 0 → 下限，1 → 上限（默认满值）；
    /// 未提供的比例按 1（满值）处理，超界钳制到 [0, 1]。
    /// </summary>
    public static string Materialize(string? text, IReadOnlyList<double>? ratios)
    {
        if (string.IsNullOrEmpty(text) || !text.Contains('('))
        {
            return text ?? string.Empty;
        }

        int index = 0;
        return RangeRegex.Replace(text, match =>
        {
            int current = index++;
            if (!TryReadRange(match, out AffixRange range))
            {
                return match.Value;
            }

            double ratio = 1.0;
            if (ratios is not null && current < ratios.Count)
            {
                ratio = double.IsNaN(ratios[current]) ? 1.0 : Math.Clamp(ratios[current], 0.0, 1.0);
            }

            return FormatNumber(range.RollAt(ratio));
        });
    }

    /// <summary>
    /// 该数值区间可选的 roll 值列表（由小到大，与 <c>EquipmentAffixRange.RollValues</c> 同口径）：
    /// 整数区间且跨度 ≤ 100 时列出全部整数；小数区间或跨度 &gt; 100 时按 10 等分取点；固定值返回空列表。
    /// </summary>
    public static IReadOnlyList<double> RollValues(AffixRange range)
    {
        if (range.Max - range.Min <= 1e-9)
        {
            return Array.Empty<double>();
        }

        bool integerBounds = Math.Abs(range.Min - Math.Round(range.Min)) < 1e-9
            && Math.Abs(range.Max - Math.Round(range.Max)) < 1e-9;
        if (integerBounds && range.Max - range.Min <= 100)
        {
            var integers = new List<double>((int)(range.Max - range.Min) + 1);
            for (double v = Math.Round(range.Min); v <= Math.Round(range.Max) + 1e-9; v += 1)
            {
                integers.Add(v);
            }

            return integers;
        }

        var points = new List<double>(11);
        for (int i = 0; i <= 10; i++)
        {
            double value = Math.Round(range.Min + (range.Max - range.Min) * i / 10.0, 2, MidpointRounding.AwayFromZero);
            if (points.Count == 0 || Math.Abs(points[^1] - value) > 1e-9)
            {
                points.Add(value);
            }
        }

        return points;
    }

    /// <summary>数值的展示格式：整数不带小数点，其余去掉多余尾零（最多 3 位小数）。</summary>
    public static string FormatNumber(double value)
    {
        double rounded = Math.Round(value, 3, MidpointRounding.AwayFromZero);
        return Math.Abs(rounded - Math.Round(rounded)) < 1e-9
            ? ((long)Math.Round(rounded)).ToString(CultureInfo.InvariantCulture)
            : rounded.ToString("0.###", CultureInfo.InvariantCulture);
    }

    private static bool TryReadRange(Match match, out AffixRange range)
    {
        range = default;
        if (!double.TryParse(match.Groups["lo"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double lo)
            || !double.TryParse(match.Groups["hi"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double hi))
        {
            return false;
        }

        if (lo > hi)
        {
            (lo, hi) = (hi, lo);
        }

        range = new AffixRange(lo, hi);
        return true;
    }
}
