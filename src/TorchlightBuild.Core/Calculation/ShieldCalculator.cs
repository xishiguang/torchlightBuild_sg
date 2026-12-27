using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Items;

namespace TorchlightBuild.Core.Calculation;

/// <summary>影响护盾的词缀加成类型。</summary>
public enum ShieldAffixKind
{
    /// <summary>固定基础值（如 <c>+180 最大护盾</c>、<c>+50 该装备护盾</c>）。</summary>
    Flat,

    /// <summary>百分比提高（如 <c>+8% 最大护盾</c>、<c>+100% 该装备护盾</c>）。</summary>
    Percent,
}

/// <summary>
/// 一条影响了护盾的词缀来源明细（供「计算」页点击护盾查看）。
/// </summary>
public sealed record ShieldAffixContribution(
    string SourceTab,
    string ItemTitle,
    string SourceBadge,
    string SlotLabel,
    string TierBadge,
    string AffixName,
    string Text,
    ShieldAffixKind Kind,
    double Value,
    int Multiplier)
{
    /// <summary>乘入点数倍数后的实际贡献值（普通词缀 <see cref="Multiplier"/> 为 1）。</summary>
    public double TotalValue => Value * Multiplier;

    public bool IsPercent => Kind == ShieldAffixKind.Percent;

    public string KindLabel => IsPercent ? "百分比" : "基础值";
}

/// <summary>护盾计算结果：基础护盾（0）+ 词缀基础值，再乘以词缀护盾百分比之和。</summary>
public sealed record ShieldCalculationResult(
    int Level,
    double BaseShield,
    double FlatTotal,
    double PercentTotal,
    double MaxShield,
    IReadOnlyList<ShieldAffixContribution> Contributions)
{
    /// <summary>四舍五入后的整数最大护盾（界面展示用）。</summary>
    public long RoundedMaxShield => (long)Math.Round(MaxShield, MidpointRounding.AwayFromZero);
}

/// <summary>
/// 护盾计算（计算页口径，与生命 / 魔力同一叠加结构）：
/// <list type="bullet">
///   <item>玩家基础护盾 = 0（不随等级变化）。</item>
///   <item>从「计算」页词缀列表（<see cref="BuildAffixList"/>）的已选词条文本中解析护盾的固定值与百分比值：
///   计入「最大护盾」「该装备护盾」以及「最大生命和最大护盾」「最大生命、最大魔力和最大护盾」等复合词缀；
///   天赋树节点（徽标形如 <c>3/3 点</c>）按已投入点数放大。</item>
///   <item>最大护盾 = (0 + 基础值合计) × (1 + 百分比合计 / 100)。</item>
///   <item>不计入：召唤物最大护盾、护盾充能速度 / 充能间隔、护盾返还 / 回复、以及条件描述（如「最大护盾高于…时」）等机制文本。</item>
/// </list>
/// </summary>
public static class ShieldCalculator
{
    /// <summary>玩家基础护盾恒为 0。</summary>
    public const double BaseShieldValue = 0;

    // 匹配「+180 最大护盾」「+50 该装备护盾」「+(10-16)% 最大护盾」「+8% 最大生命和最大护盾」等。
    private static readonly Regex ShieldBonusPattern = new(
        @"(?:(?<outer>[+-])\s*)?(?:\(\s*(?<lo>[+-]?\d+(?:\.\d+)?)\s*[-~]\s*(?<hi>[+-]?\d+(?:\.\d+)?)\s*\)|(?<num>[+-]?\d+(?:\.\d+)?))\s*(?<pct>%?)\s*(?:(?:最大生命(?:和|、最大魔力和|、))?最大护盾(?!值)|该装备护盾(?!值))",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    private static readonly Regex TalentPointsBadgePattern = new(
        @"^\s*(?<pts>\d+)\s*/\s*\d+\s*点",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    public static ShieldCalculationResult Calculate(BuildState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return Calculate(state.Level, BuildAffixListBuilder.Build(state));
    }

    public static ShieldCalculationResult Calculate(int level, BuildAffixList affixList)
    {
        ArgumentNullException.ThrowIfNull(affixList);

        var contributions = new List<ShieldAffixContribution>();

        foreach (BuildAffixGroup group in affixList.Groups)
        {
            foreach (BuildAffixLine line in group.Lines)
            {
                if (line.IsEmpty || string.IsNullOrWhiteSpace(line.Text))
                {
                    continue;
                }

                int multiplier = PointsMultiplier(line.TierBadge);
                foreach (string rawSegment in line.Text.Split('\n'))
                {
                    string segment = rawSegment.Trim();
                    if (segment.Length == 0)
                    {
                        continue;
                    }

                    foreach (Match match in ShieldBonusPattern.Matches(segment))
                    {
                        if (!IsBonusMatch(segment, match, out double value, out bool isPercent))
                        {
                            continue;
                        }

                        contributions.Add(new ShieldAffixContribution(
                            SourceTab: group.SourceTab,
                            ItemTitle: group.ItemTitle,
                            SourceBadge: group.SourceBadge,
                            SlotLabel: line.SlotLabel,
                            TierBadge: line.TierBadge,
                            AffixName: line.Name,
                            Text: line.Text,
                            Kind: isPercent ? ShieldAffixKind.Percent : ShieldAffixKind.Flat,
                            Value: value,
                            Multiplier: multiplier));
                    }
                }
            }
        }

        double flatTotal = contributions.Where(c => c.Kind == ShieldAffixKind.Flat).Sum(c => c.TotalValue);
        double percentTotal = contributions.Where(c => c.Kind == ShieldAffixKind.Percent).Sum(c => c.TotalValue);
        double maxShield = (BaseShieldValue + flatTotal) * (1.0 + percentTotal / 100.0);
        if (double.IsNaN(maxShield) || maxShield < 0)
        {
            maxShield = 0;
        }

        return new ShieldCalculationResult(level, BaseShieldValue, flatTotal, percentTotal, maxShield, contributions);
    }

    private static int PointsMultiplier(string tierBadge)
    {
        if (string.IsNullOrEmpty(tierBadge))
        {
            return 1;
        }

        Match match = TalentPointsBadgePattern.Match(tierBadge);
        if (match.Success && int.TryParse(match.Groups["pts"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int points) && points > 0)
        {
            return points;
        }

        return 1;
    }

    private static bool IsBonusMatch(string segment, Match match, out double value, out bool isPercent)
    {
        value = 0;
        isPercent = match.Groups["pct"].Value == "%";

        string prefixBefore = segment[..match.Index].TrimEnd();
        if (prefixBefore.EndsWith("召唤物", StringComparison.Ordinal)
            || prefixBefore.EndsWith("召唤物的", StringComparison.Ordinal))
        {
            return false;
        }

        string numText = match.Groups["num"].Success ? match.Groups["num"].Value : match.Groups["hi"].Value;
        string loText = match.Groups["lo"].Success ? match.Groups["lo"].Value : numText;
        bool hasExplicitSign = numText.StartsWith('+') || numText.StartsWith('-')
            || loText.StartsWith('+') || loText.StartsWith('-')
            || match.Groups["outer"].Success;

        if (!hasExplicitSign)
        {
            string before = segment[..match.Index].TrimEnd();
            bool atLineStart = before.Length == 0;
            bool afterExtraKeyword = before.EndsWith("额外", StringComparison.Ordinal);
            if (!atLineStart && !afterExtraKeyword)
            {
                return false;
            }
        }

        string numberString = match.Groups["hi"].Success ? match.Groups["hi"].Value : numText;
        if (!double.TryParse(numberString, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            || double.IsNaN(value) || double.IsInfinity(value))
        {
            value = 0;
            return false;
        }

        if (match.Groups["outer"].Value == "-")
        {
            value = -Math.Abs(value);
        }

        return true;
    }
}
