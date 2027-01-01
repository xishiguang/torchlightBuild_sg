using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Items;

namespace TorchlightBuild.Core.Calculation;

/// <summary>影响最大魔力的词缀加成类型。</summary>
public enum ManaAffixKind
{
    /// <summary>固定基础值（如 <c>+180 最大魔力</c>）。</summary>
    Flat,

    /// <summary>百分比提高（如 <c>+8% 最大魔力</c>）。</summary>
    Percent,

    /// <summary>额外百分比提高（如 <c>额外 +25% 最大魔力</c>），独立乘区相乘。</summary>
    Extra,
}

/// <summary>一条影响了魔力的词缀来源明细（供「计算」页点击魔力查看）。</summary>
public sealed record ManaAffixContribution(
    string SourceTab,
    string ItemTitle,
    string SourceBadge,
    string SlotLabel,
    string TierBadge,
    string AffixName,
    string Text,
    ManaAffixKind Kind,
    double Value,
    int Multiplier)
{
    /// <summary>乘入点数倍数后的实际贡献值（普通词缀 <see cref="Multiplier"/> 为 1）。</summary>
    public double TotalValue => Value * Multiplier;

    public bool IsPercent => Kind is ManaAffixKind.Percent or ManaAffixKind.Extra;

    public string KindLabel => Kind == ManaAffixKind.Extra ? "额外" : IsPercent ? "百分比" : "基础值";
}

/// <summary>魔力计算结果：基础魔力 + 词缀基础值，乘以词缀魔力百分比之和，再乘额外魔力乘区。</summary>
public sealed record ManaCalculationResult(
    int Level,
    double BaseMana,
    double FlatTotal,
    double PercentTotal,
    double MaxMana,
    IReadOnlyList<ManaAffixContribution> Contributions,
    double ExtraFactor = 1.0)
{
    /// <summary>四舍五入后的整数最大魔力（界面展示用）。</summary>
    public long RoundedMaxMana => (long)Math.Round(MaxMana, MidpointRounding.AwayFromZero);

    /// <summary>基础值合计 = 基础魔力 + 固定魔力合计。</summary>
    public double BaseSum => BaseMana + FlatTotal;

    /// <summary>额外合计净增益（百分点）=（额外乘区 − 1）× 100。</summary>
    public double ExtraGainPercent => (ExtraFactor - 1.0) * 100.0;
}

/// <summary>
/// 魔力计算（计算页口径，与生命一致）：
/// <list type="bullet">
///   <item>基础魔力 = 35 + 等级 × 5（1 级 40、90 级 485）。</item>
///   <item>从「计算」页词缀列表（<see cref="BuildAffixList"/>）的已选词条文本中解析影响玩家「最大魔力」的固定值与百分比值，
///   兼容「最大生命和最大魔力」「最大生命、最大魔力和最大护盾」等复合词缀；天赋树节点（徽标形如 <c>3/3 点</c>）按已投入点数放大。</item>
///   <item>最大魔力 = (基础魔力 + 基础值合计) × (1 + 百分比合计 / 100)。</item>
///   <item>不计入：召唤物最大魔力、魔力封印补偿 / 封印 / 消耗 / 回复魔力、按魔力上限换算伤害或光环的效果文本。</item>
/// </list>
/// </summary>
public static class ManaCalculator
{
    /// <summary>基础魔力公式常数项：基础魔力 = 35 + 等级 × 5。</summary>
    public const double BaseManaConstant = 35;

    /// <summary>每级增加的基础魔力。</summary>
    public const double ManaPerLevel = 5;

    // 匹配「+180 最大魔力」「+(40-45)% 最大魔力」「+8% 最大生命和最大魔力」「+N% 最大生命、最大魔力和最大护盾」等；
    // 「最大魔力」紧跟在数字（或「最大生命和/、」）之后，可排除「召唤物最大魔力」「回复 3% 最大魔力」「每拥有 100 最大魔力」。
    private static readonly Regex ManaBonusPattern = new(
        @"(?:(?<outer>[+-])\s*)?(?:\(\s*(?<lo>[+-]?\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>[+-]?\d+(?:\.\d+)?)\s*\)|(?<num>[+-]?\d+(?:\.\d+)?))\s*(?<pct>%?)\s*(?:最大生命(?:和|、))?最大魔力(?!值|封印|回复|恢复)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    private static readonly Regex TalentPointsBadgePattern = new(
        @"^\s*(?<pts>\d+)\s*/\s*\d+\s*点",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    // 「每 6 点智慧， +1 点魔力」：每 step 点智慧提供 gain 点固定魔力
    private static readonly Regex ManaPerIntelligencePattern = new(
        @"每\s*(?<step>\d+(?:\.\d+)?)\s*点智慧\s*[，,]?\s*\+?\s*(?<gain>\d+(?:\.\d+)?)\s*点魔力",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    public static ManaCalculationResult Calculate(BuildState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return Calculate(state.Level, BuildAffixListBuilder.Build(state), state.Intelligence);
    }

    public static ManaCalculationResult Calculate(int level, BuildAffixList affixList, double intelligence = 0)
    {
        ArgumentNullException.ThrowIfNull(affixList);

        double baseMana = BaseManaConstant + ManaPerLevel * level;
        var contributions = new List<ManaAffixContribution>();

        foreach (BuildAffixGroup group in affixList.Groups)
        {
            if (BuildAffixListBuilder.IsHeroTraitGroup(group))
            {
                continue;
            }

            foreach (BuildAffixLine line in group.Lines)
            {
                if (line.IsEmpty || !line.IncludeInCalculation || string.IsNullOrWhiteSpace(line.EffectiveCalculationText))
                {
                    continue;
                }

                int multiplier = PointsMultiplier(line.TierBadge);
                foreach (string rawSegment in line.EffectiveCalculationText.Split('\n'))
                {
                    string segment = rawSegment.Trim();
                    if (segment.Length == 0)
                    {
                        continue;
                    }

                    foreach (Match match in ManaBonusPattern.Matches(segment))
                    {
                        if (!IsBonusMatch(segment, match, out double value, out bool isPercent))
                        {
                            continue;
                        }

                        contributions.Add(new ManaAffixContribution(
                            SourceTab: group.SourceTab,
                            ItemTitle: group.ItemTitle,
                            SourceBadge: group.SourceBadge,
                            SlotLabel: line.SlotLabel,
                            TierBadge: line.TierBadge,
                            AffixName: line.Name,
                            Text: line.Text,
                            Kind: !isPercent ? ManaAffixKind.Flat : IsExtraMatch(segment, match) ? ManaAffixKind.Extra : ManaAffixKind.Percent,
                            Value: value,
                            Multiplier: multiplier));
                    }

                    foreach (Match match in ManaPerIntelligencePattern.Matches(segment))
                    {
                        if (!double.TryParse(match.Groups["step"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double step)
                            || !double.TryParse(match.Groups["gain"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double gain)
                            || step <= 0 || gain <= 0 || intelligence <= 0)
                        {
                            continue;
                        }

                        double value = Math.Floor(intelligence / step) * gain;
                        if (value <= 0) continue;
                        contributions.Add(new ManaAffixContribution(
                            SourceTab: group.SourceTab,
                            ItemTitle: group.ItemTitle,
                            SourceBadge: group.SourceBadge,
                            SlotLabel: line.SlotLabel,
                            TierBadge: line.TierBadge,
                            AffixName: line.Name,
                            Text: line.Text,
                            Kind: ManaAffixKind.Flat,
                            Value: value,
                            Multiplier: multiplier));
                    }
                }
            }
        }

        double flatTotal = contributions.Where(c => c.Kind == ManaAffixKind.Flat).Sum(c => c.TotalValue);
        double percentTotal = contributions.Where(c => c.Kind == ManaAffixKind.Percent).Sum(c => c.TotalValue);
        double extraFactor = 1.0;
        foreach (ManaAffixContribution extra in contributions.Where(c => c.Kind == ManaAffixKind.Extra))
        {
            extraFactor *= 1.0 + extra.TotalValue / 100.0;
        }
        double maxMana = (baseMana + flatTotal) * (1.0 + percentTotal / 100.0) * extraFactor;
        if (double.IsNaN(maxMana) || maxMana < 0)
        {
            maxMana = 0;
        }

        return new ManaCalculationResult(level, baseMana, flatTotal, percentTotal, maxMana, contributions, extraFactor);
    }

    private static bool IsExtraMatch(string segment, Match match)
        => ExtraKeywordMatcher.IsExtra(segment, match);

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
