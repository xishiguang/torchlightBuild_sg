using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Affix;

namespace TorchlightBuild.Core.Memories;

/// <summary>
/// 追忆词缀的一个档位：tlidb 的档位标签（基础属性 1~40、固有 T1~T3、随机 T0~T3）、
/// 展示文本与数值区间（纯文本词缀如「免疫减速」无数值）。
/// </summary>
public sealed class MemoryAffixTier
{
    public MemoryAffixTier(string label, string text, double? min, double? max, int level = 0, int weight = 0)
    {
        if (string.IsNullOrWhiteSpace(label))
        {
            throw new ArgumentException("档位标签不能为空。", nameof(label));
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException("档位文本不能为空。", nameof(text));
        }

        if (min.HasValue != max.HasValue)
        {
            throw new ArgumentException($"档位 {label}：数值区间必须同时给出下限与上限，或同时为空。", nameof(max));
        }

        if (min.HasValue && max.HasValue)
        {
            if (min.Value > max.Value)
            {
                throw new ArgumentException($"档位 {label}：下限 {min} 不能大于上限 {max}。", nameof(min));
            }
        }

        Label = label;
        Text = text;
        Min = min;
        Max = max;
        Level = level;
        Weight = weight;

        if (HasRange)
        {
            string minText = FormatNumber(Min!.Value);
            string maxText = FormatNumber(Max!.Value);
            var spans = new List<(int Start, int Length)>();
            foreach (Match m in RangeIntervalPattern.Matches(Text))
            {
                if (string.Equals(m.Groups[1].Value, minText, StringComparison.Ordinal)
                    && string.Equals(m.Groups[2].Value, maxText, StringComparison.Ordinal))
                {
                    spans.Add((m.Index, m.Length));
                }
            }

            _rangeSpans = spans.ToArray();
            _minTextLength = minText.Length;
            _fallbackMinIndex = _rangeSpans.Length == 0 ? Text.IndexOf(minText, StringComparison.Ordinal) : -1;
        }
        else
        {
            _rangeSpans = Array.Empty<(int Start, int Length)>();
            _minTextLength = 0;
            _fallbackMinIndex = -1;
            int fixedIndex = -1;
            int fixedLength = 0;
            if (HasNumeric)
            {
                string valueText = FormatNumber(Min!.Value);
                fixedIndex = FindStandaloneNumber(Text, valueText);
                fixedLength = fixedIndex >= 0 ? valueText.Length : 0;
            }

            _fixedValueSpan = (fixedIndex, fixedLength);
        }
    }

    private static readonly Regex RangeIntervalPattern = new(
        @"\(\s*([-+]?\d+(?:\.\d+)?)\s*[-~]\s*([-+]?\d+(?:\.\d+)?)\s*\)",
        RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    private readonly (int Start, int Length)[] _rangeSpans;
    private readonly int _minTextLength;
    private readonly int _fallbackMinIndex;
    private readonly (int Start, int Length) _fixedValueSpan;

    /// <summary>tlidb 原始档位标签：基础属性为 1~40（1 最好），固有词缀为 1~3（1 最好），随机词缀为 0~3（0 最好）。</summary>
    public string Label { get; }

    /// <summary>展示文本，例如 <c>+(38-42)% 暴击伤害</c>、<c>免疫减速</c>。</summary>
    public string Text { get; }

    /// <summary>数值下限（满值 = 上限）；纯文本词缀为 <c>null</c>。</summary>
    public double? Min { get; }

    /// <summary>数值上限（默认按上限参与计算）；纯文本词缀为 <c>null</c>。</summary>
    public double? Max { get; }

    /// <summary>是否是带数值的词缀（区间型如 +(38-42)% 或固定值 +32%）。</summary>
    public bool HasNumeric => Min.HasValue && Max.HasValue;

    /// <summary>是否是波动区间（下限 ≠ 上限）。</summary>
    public bool HasRange => HasNumeric && Max!.Value - Min!.Value > 1e-9;

    /// <summary>需求等级（tlidb Level 列，0 表示无门槛记录）。</summary>
    public int Level { get; }

    /// <summary>权重（tlidb Weight 列，0 表示固定词缀不参与随机）。</summary>
    public int Weight { get; }

    /// <summary>按品质比例 [0, 1] 取值：0 = 下限，1 = 上限；纯文本词缀返回 0。</summary>
    public double ValueAt(double ratio)
    {
        if (!HasNumeric)
        {
            return 0;
        }

        double clamped = double.IsNaN(ratio) ? 1 : Math.Clamp(ratio, 0.0, 1.0);
        return Min!.Value + clamped * (Max!.Value - Min!.Value);
    }

    /// <summary>
    /// 该档位可选的 roll 值列表（由小到大）：区间型词缀列举区间内全部整数（如 2~4 → 2, 3, 4）；
    /// 非整数区间按 10 等分取点；固定值（下限 = 上限）与纯文本词缀返回空列表。
    /// </summary>
    public IReadOnlyList<double> RollValues()
    {
        if (!HasRange)
        {
            return Array.Empty<double>();
        }

        double min = Min!.Value;
        double max = Max!.Value;
        bool integerBounds = Math.Abs(min - Math.Round(min)) < 1e-9 && Math.Abs(max - Math.Round(max)) < 1e-9;

        if (integerBounds && max - min <= 100)
        {
            var integers = new List<double>((int)(max - min) + 1);
            for (double v = Math.Round(min); v <= Math.Round(max) + 1e-9; v += 1)
            {
                integers.Add(v);
            }

            return integers;
        }

        var points = new List<double>(11);
        for (int i = 0; i <= 10; i++)
        {
            double value = Math.Round(min + (max - min) * i / 10.0, 2, MidpointRounding.AwayFromZero);
            if (points.Count == 0 || Math.Abs(points[^1] - value) > 1e-9)
            {
                points.Add(value);
            }
        }

        return points;
    }

    /// <summary>把 roll 值换算为品质比例 [0, 1]（下限 → 0，上限 → 1，越界钳制）。</summary>
    public double RatioForValue(double value)
    {
        if (!HasNumeric || !HasRange)
        {
            return 1.0;
        }

        return Math.Clamp((value - Min!.Value) / (Max!.Value - Min!.Value), 0.0, 1.0);
    }

    /// <summary>
    /// 把展示文本里的区间 / 数值替换为指定 roll 值：
    /// 如 <c>+(2-4)% 火焰抗性上限</c> 取值 3 → <c>+3% 火焰抗性上限</c>；纯文本词缀原样返回。
    /// </summary>
    public string TextForValue(double value)
    {
        if (!HasRange)
        {
            return Text;
        }

        string rolled = FormatNumber(value);
        if (_rangeSpans.Length > 0)
        {
            var sb = new StringBuilder(Text.Length + 8);
            int pos = 0;
            foreach ((int start, int length) in _rangeSpans)
            {
                sb.Append(Text, pos, start - pos);
                sb.Append(rolled);
                pos = start + length;
            }

            sb.Append(Text, pos, Text.Length - pos);
            return sb.ToString();
        }

        // 兜底：文本里直接替换第一个出现的下限数字（构造时已定位）
        return _fallbackMinIndex < 0
            ? Text
            : string.Concat(Text.AsSpan(0, _fallbackMinIndex), rolled, Text.AsSpan(_fallbackMinIndex + _minTextLength));
    }

    /// <summary>
    /// 按追忆复苏等倍率缩放后的展示文本：区间型与 <see cref="TextForValue"/> 一致；
    /// 固定数值词缀（如 <c>+110 力量</c>）也把文本中的固定数值替换为缩放后的数值，保证展示与计算一致；
    /// 纯文本词缀原样返回。
    /// </summary>
    public string TextForScaledValue(double value)
    {
        if (!HasNumeric)
        {
            return Text;
        }

        if (HasRange)
        {
            return TextForValue(value);
        }

        string rolled = FormatNumber(value);
        return _fixedValueSpan.Start < 0
            ? Text
            : string.Concat(Text.AsSpan(0, _fixedValueSpan.Start), rolled, Text.AsSpan(_fixedValueSpan.Start + _fixedValueSpan.Length));
    }

    /// <summary>在文本中定位独立的数值片段（前后不紧跟数字或小数点），避免误匹配数字子串。</summary>
    private static int FindStandaloneNumber(string text, string token)
    {
        int start = 0;
        while (start <= text.Length - token.Length)
        {
            int index = text.IndexOf(token, start, StringComparison.Ordinal);
            if (index < 0)
            {
                return -1;
            }

            bool beforeOk = index == 0 || !IsNumericChar(text[index - 1]);
            int after = index + token.Length;
            bool afterOk = after >= text.Length || !IsNumericChar(text[after]);
            if (beforeOk && afterOk)
            {
                return index;
            }

            start = index + 1;
        }

        return -1;
    }

    private static bool IsNumericChar(char ch) => char.IsDigit(ch) || ch == '.';

    /// <summary>数值的展示格式：整数不带小数点，其余去掉多余尾零（最多 3 位小数）。</summary>
    public static string FormatNumber(double value)
    {
        double rounded = Math.Round(value, 3, MidpointRounding.AwayFromZero);
        return Math.Abs(rounded - Math.Round(rounded)) < 1e-9
            ? ((long)Math.Round(rounded)).ToString(CultureInfo.InvariantCulture)
            : rounded.ToString("0.###", CultureInfo.InvariantCulture);
    }

    public override string ToString() => $"{Label}: {Text}";
}
