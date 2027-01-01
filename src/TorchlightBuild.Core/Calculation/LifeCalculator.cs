using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;

namespace TorchlightBuild.Core.Calculation;

/// <summary>影响生命的词缀加成类型。</summary>
public enum LifeAffixKind
{
    /// <summary>固定基础值（如 <c>+257 最大生命</c>）。</summary>
    Flat,

    /// <summary>百分比提高（如 <c>+8% 最大生命</c>）。</summary>
    Percent,

    /// <summary>额外百分比提高（如 <c>额外 +10% 最大生命</c>），独立乘区相乘。</summary>
    Extra,
}

/// <summary>
/// 一条影响了生命的词缀来源明细（供「计算」页点击生命查看）。
/// </summary>
public sealed record LifeAffixContribution(
    string SourceTab,
    string ItemTitle,
    string SourceBadge,
    string SlotLabel,
    string TierBadge,
    string AffixName,
    string Text,
    LifeAffixKind Kind,
    double Value,
    int Multiplier)
{
    /// <summary>乘入点数倍数后的实际贡献值（普通词缀 <see cref="Multiplier"/> 为 1）。</summary>
    public double TotalValue => Value * Multiplier;

    public bool IsPercent => Kind is LifeAffixKind.Percent or LifeAffixKind.Extra;

    public string KindLabel => Kind == LifeAffixKind.Extra ? "额外" : IsPercent ? "百分比" : "基础值";
}

/// <summary>生命计算结果：基础生命 + 词缀基础值，乘以词缀生命百分比之和，再乘额外生命乘区。</summary>
public sealed record LifeCalculationResult(
    int Level,
    double BaseLife,
    double FlatTotal,
    double PercentTotal,
    double MaxLife,
    IReadOnlyList<LifeAffixContribution> Contributions,
    double ExtraFactor = 1.0)
{
    /// <summary>四舍五入后的整数最大生命（界面展示用）。</summary>
    public long RoundedMaxLife => (long)Math.Round(MaxLife, MidpointRounding.AwayFromZero);

    /// <summary>基础值合计 = 基础生命 + 固定生命合计。</summary>
    public double BaseSum => BaseLife + FlatTotal;

    /// <summary>额外合计净增益（百分点）=（额外乘区 − 1）× 100。</summary>
    public double ExtraGainPercent => (ExtraFactor - 1.0) * 100.0;
}

/// <summary>
/// 生命计算（计算页口径）：
/// <list type="bullet">
///   <item>基础生命 = 37 + 等级 × 13（等价于 1 级 50、90 级 1207）。</item>
///   <item>从「计算」页词缀列表（<see cref="BuildAffixList"/>）的已选词条文本中解析影响玩家「最大生命」的固定值与百分比值；
///   天赋树节点（徽标形如 <c>3/3 点</c>）按已投入点数放大单点数值。</item>
///   <item>最大生命 = (基础生命 + 基础值合计) × (1 + 百分比合计 / 100)。</item>
///   <item>不计入：召唤物最大生命、生命返还 / 回复 / 消耗 / 失去百分比、按力量等属性换算条件生命的词条、最大生命固定为某值等特殊机制。</item>
/// </list>
/// </summary>
public static class LifeCalculator
{
    /// <summary>基础生命公式常数项：基础生命 = 37 + 等级 × 13。</summary>
    public const double BaseLifeConstant = 37;

    // 匹配「+(100-120) 最大生命」「+257 最大生命」「+8% 最大生命」「(-10--1)% 最大生命」等；
    // 最大生命后不接「值」（避免最大生命值伤害），且数字与最大生命之间仅允许空格 / %（排除「+1 点最大生命」等换算描述）。
    private static readonly Regex LifeBonusPattern = new(
        @"(?:(?<outer>[+-])\s*)?(?:\(\s*(?<lo>[+-]?\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>[+-]?\d+(?:\.\d+)?)\s*\)|(?<num>[+-]?\d+(?:\.\d+)?))\s*(?<pct>%?)\s*最大生命(?!值)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    private static readonly Regex TalentPointsBadgePattern = new(
        @"^\s*(?<pts>\d+)\s*/\s*\d+\s*点",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    public static LifeCalculationResult Calculate(BuildState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        BuildAffixList list = BuildAffixListBuilder.Build(state);
        HeroTraitEffects traits = HeroTraitEffectBuilder.Build(
            HeroTraitSnapshot.Capture(state), list, BlessingSnapshot.Capture(state));
        return Calculate(state.Level, list, traits);
    }

    private static readonly Regex LifePerStrengthPattern = new(
        @"每\s*(?<step>\d+(?:\.\d+)?)\s*点力量\s*[，,]?\s*\+?\s*(?<gain>\d+(?:\.\d+)?)\s*点?最大生命",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    public static LifeCalculationResult Calculate(int level, BuildAffixList affixList, HeroTraitEffects? traitEffects = null, double strength = 0)
    {
        ArgumentNullException.ThrowIfNull(affixList);

        double baseLife = BaseLifeConstant + GameConstants.LifePerLevel * level;
        var contributions = new List<LifeAffixContribution>();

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
                string[] segments = line.EffectiveCalculationText.Split('\n');
                foreach (string rawSegment in segments)
                {
                    string segment = rawSegment.Trim();
                    if (segment.Length == 0)
                    {
                        continue;
                    }

                    foreach (Match match in LifeBonusPattern.Matches(segment))
                    {
                        if (!IsBonusMatch(segment, match, out double value, out bool isPercent))
                        {
                            continue;
                        }

                        contributions.Add(new LifeAffixContribution(
                            SourceTab: group.SourceTab,
                            ItemTitle: group.ItemTitle,
                            SourceBadge: group.SourceBadge,
                            SlotLabel: line.SlotLabel,
                            TierBadge: line.TierBadge,
                            AffixName: line.Name,
                            Text: line.Text,
                            Kind: !isPercent ? LifeAffixKind.Flat : IsExtraMatch(segment, match) ? LifeAffixKind.Extra : LifeAffixKind.Percent,
                            Value: value,
                            Multiplier: multiplier));
                    }

                    // 「每 N 点力量，+X 最大生命」：按最终力量向下取整折算固定生命
                    foreach (Match match in LifePerStrengthPattern.Matches(segment))
                    {
                        if (!double.TryParse(match.Groups["step"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double step)
                            || !double.TryParse(match.Groups["gain"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double gain)
                            || step <= 0 || gain <= 0 || strength <= 0) continue;
                        double value = Math.Floor(strength / step) * gain;
                        if (value <= 0) continue;
                        contributions.Add(new LifeAffixContribution(
                            group.SourceTab, group.ItemTitle, group.SourceBadge, line.SlotLabel, line.TierBadge,
                            line.Name, line.Text, LifeAffixKind.Flat, value, multiplier));
                    }
                }
            }
        }

        if (traitEffects is not null)
        {
            foreach (StatAffixContribution extra in traitEffects.MaxLifeExtra)
            {
                contributions.Add(new LifeAffixContribution(
                    extra.SourceTab, extra.ItemTitle, extra.SourceBadge, extra.SlotLabel, extra.TierBadge,
                    extra.AffixName, extra.Text, LifeAffixKind.Extra, extra.Value, extra.Multiplier));
            }
        }

        double flatTotal = contributions.Where(c => c.Kind == LifeAffixKind.Flat).Sum(c => c.TotalValue);
        double percentTotal = contributions.Where(c => c.Kind == LifeAffixKind.Percent).Sum(c => c.TotalValue);
        double extraFactor = 1.0;
        foreach (LifeAffixContribution extra in contributions.Where(c => c.Kind == LifeAffixKind.Extra))
        {
            extraFactor *= 1.0 + extra.TotalValue / 100.0;
        }
        double maxLife = (baseLife + flatTotal) * (1.0 + percentTotal / 100.0) * extraFactor;
        if (double.IsNaN(maxLife) || maxLife < 0)
        {
            maxLife = 0;
        }

        return new LifeCalculationResult(level, baseLife, flatTotal, percentTotal, maxLife, contributions, extraFactor);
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

        // 无正负号且非区间值时，必须是行首直接加成或紧跟「额外」（排除「回复 3% 最大生命」「每 40 最大生命」等机制文本）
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
