using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Items;

namespace TorchlightBuild.Core.Calculation;

/// <summary>点燃 / 创伤 / 凋零 三项异常概率。</summary>
public enum AilmentChanceKind
{
    Ignite,
    Bleed,
    Wither,
}

/// <summary>
/// 单项异常概率的合计：专属词缀（如「+N% 点燃几率」）+ 异常通用词缀（「+N% 几率造成伤害型异常状态」），
/// 两者都是普通百分点直接相加，不封顶（可超过 100%）。
/// </summary>
public sealed record AilmentChanceValue(
    double SpecificPercent,
    double GenericPercent,
    IReadOnlyList<StatAffixContribution> Contributions)
{
    public double TotalPercent => SpecificPercent + GenericPercent;

    public static AilmentChanceValue Empty { get; } = new(0, 0, Array.Empty<StatAffixContribution>());
}

/// <summary>一套三行概率（角色侧或召唤物侧）：点燃 / 创伤 / 凋零。</summary>
public sealed record AilmentChanceProfile(
    AilmentChanceValue Ignite,
    AilmentChanceValue Bleed,
    AilmentChanceValue Wither)
{
    public static AilmentChanceProfile Empty { get; } = new(AilmentChanceValue.Empty, AilmentChanceValue.Empty, AilmentChanceValue.Empty);

    public double TotalPercent => Ignite.TotalPercent + Bleed.TotalPercent + Wither.TotalPercent;

    public AilmentChanceValue this[AilmentChanceKind kind] => kind switch
    {
        AilmentChanceKind.Ignite => Ignite,
        AilmentChanceKind.Bleed => Bleed,
        _ => Wither,
    };
}

/// <summary>
/// 异常概率解析结果：<see cref="Role"/> = 角色条款（不含「召唤物」分句）；<see cref="Summon"/> = 召唤物条款（仅「召唤物 +N% …」分句）。
/// 显示时按计算模式二选一：直击 / 持续取 Role，召唤物模式只显示 Summon（A13 / A14：不叠加角色条款）。
/// </summary>
public sealed record AilmentChanceResult(AilmentChanceProfile Role, AilmentChanceProfile Summon)
{
    public static AilmentChanceResult Empty { get; } = new(AilmentChanceProfile.Empty, AilmentChanceProfile.Empty);

    public AilmentChanceProfile ForMode(DamageCalcMode calcMode)
        => calcMode == DamageCalcMode.Summon ? Summon : Role;
}

/// <summary>
/// 点燃 / 创伤 / 凋零概率解析器（R12 / T-13）：
/// <list type="bullet">
///   <item>点燃 = 「+N% 点燃几率」专属 + 「+N% 几率造成伤害型异常状态 / +N% 攻击造成伤害型异常状态的几率」通用；创伤 / 凋零同理。</item>
///   <item>区间取上限、天赋节点按已投入点数放大；普通百分点加算、不封顶（可超过 100%）。</item>
///   <item>AI 口径（A10 补充）：无额外基础概率，基础为 0；异常通用只取「造成伤害型异常状态」类。</item>
///   <item>排除：双倍创伤伤害、避免元素异常、免疫异常、异常持续时间、点燃扩散、额外层数 / 必定施加、换算（每拥有…）、触发类等（正则只匹配「% 点燃几率 / % 几率造成伤害型异常状态」形态）。</item>
///   <item>A13 / A14：以「召唤物」开头的分句计入召唤物侧；角色侧与召唤物侧互不混算，召唤物模式只显示召唤物条款合计。</item>
/// </list>
/// </summary>
public static class AilmentChanceCalculator
{
    private const string NumberOrRange =
        @"(?:\(\s*(?<lo>[+-]?\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>[+-]?\d+(?:\.\d+)?)\s*\)|(?<num>[+-]?\d+(?:\.\d+)?))";

    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    private static readonly Regex IgnitePattern = new(
        @"(?:(?<outer>[+-])\s*)?" + NumberOrRange + @"\s*%\s*点燃几率",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex BleedPattern = new(
        @"(?:(?<outer>[+-])\s*)?" + NumberOrRange + @"\s*%\s*创伤几率",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex WitherPattern = new(
        @"(?:(?<outer>[+-])\s*)?" + NumberOrRange + @"\s*%\s*凋零几率",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「+N% 几率造成伤害型异常状态」「+(12-15)% 攻击造成伤害型异常状态的几率」
    private static readonly Regex GenericPattern = new(
        @"(?:(?<outer>[+-])\s*)?" + NumberOrRange + @"\s*%\s*(?:攻击)?(?:几率)?造成伤害型异常状态(?:的几率)?",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 诅咒技能词条「被诅咒的敌人被击中时，+N% 几率创伤 / 被点燃 / 凋零」（仅解析带「诅咒」徽标的技能分组）
    private static readonly Regex CurseSkillChancePattern = new(
        @"(?:(?<outer>[+-])\s*)?" + NumberOrRange + @"\s*%\s*几率(?:被)?(?<kind>创伤|点燃|凋零)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex TalentPointsBadgePattern = new(
        @"^\s*(?<pts>\d+)\s*/\s*\d+\s*点",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    public static AilmentChanceResult Calculate(BuildState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return Calculate(BuildAffixListBuilder.Build(state));
    }

    public static AilmentChanceResult Calculate(BuildAffixList affixList)
    {
        ArgumentNullException.ThrowIfNull(affixList);

        var builder = new ProfileBuilder();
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

                    // 条件型点燃几率（如「对未点燃的敌人 +40% 点燃几率」）列为无需实现词缀，不参与角色 / 召唤物概率合计。
                    if (segment.Contains("未点燃的敌人", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    foreach (Match match in IgnitePattern.Matches(segment))
                    {
                        Add(builder, group, line, segment, match, multiplier, AilmentChanceKind.Ignite, isGeneric: false);
                    }

                    foreach (Match match in BleedPattern.Matches(segment))
                    {
                        Add(builder, group, line, segment, match, multiplier, AilmentChanceKind.Bleed, isGeneric: false);
                    }

                    foreach (Match match in WitherPattern.Matches(segment))
                    {
                        Add(builder, group, line, segment, match, multiplier, AilmentChanceKind.Wither, isGeneric: false);
                    }

                    foreach (Match match in GenericPattern.Matches(segment))
                    {
                        Add(builder, group, line, segment, match, multiplier, AilmentChanceKind.Ignite, isGeneric: true);
                        Add(builder, group, line, segment, match, multiplier, AilmentChanceKind.Bleed, isGeneric: true);
                        Add(builder, group, line, segment, match, multiplier, AilmentChanceKind.Wither, isGeneric: true);
                    }

                    // 诅咒技能：被诅咒的敌人被击中时 +N% 几率创伤 / 被点燃 / 凋零（易伤 / 炽热 / 邪恶侵蚀）
                    if (string.Equals(group.SourceTab, "技能", StringComparison.Ordinal)
                        && string.Equals(group.SourceBadge, "诅咒", StringComparison.Ordinal))
                    {
                        foreach (Match match in CurseSkillChancePattern.Matches(segment))
                        {
                            AilmentChanceKind kind = match.Groups["kind"].Value switch
                            {
                                "点燃" => AilmentChanceKind.Ignite,
                                "创伤" => AilmentChanceKind.Bleed,
                                _ => AilmentChanceKind.Wither,
                            };
                            Add(builder, group, line, segment, match, multiplier, kind, isGeneric: false);
                        }
                    }
                }
            }
        }

        return new AilmentChanceResult(builder.Build(isSummon: false), builder.Build(isSummon: true));
    }

    private static void Add(
        ProfileBuilder builder,
        BuildAffixGroup group,
        BuildAffixLine line,
        string segment,
        Match match,
        int multiplier,
        AilmentChanceKind kind,
        bool isGeneric)
    {
        if (!TryReadValue(match, out double value) || value == 0)
        {
            return;
        }

        // 分句以「召唤物」开头（数字前出现「召唤物」）→ 召唤物侧条款
        string prefix = segment[..match.Index];
        bool isSummon = prefix.Contains("召唤物", StringComparison.Ordinal);
        var contribution = new StatAffixContribution(
            group.SourceTab,
            group.ItemTitle,
            group.SourceBadge,
            line.SlotLabel,
            line.TierBadge,
            line.Name,
            line.Text,
            StatAffixContributionKind.Percent,
            value,
            multiplier);
        builder.Add(isSummon, kind, isGeneric, value * multiplier, contribution);
    }

    private static bool TryReadValue(Match match, out double value)
    {
        value = 0;
        string raw = match.Groups["hi"].Success ? match.Groups["hi"].Value : match.Groups["num"].Value;
        if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            || double.IsNaN(value) || double.IsInfinity(value))
        {
            value = 0;
            return false;
        }

        if (match.Groups["outer"].Value == "-")
        {
            value = -value;
        }

        return true;
    }

    private static int PointsMultiplier(string tierBadge)
    {
        if (string.IsNullOrEmpty(tierBadge))
        {
            return 1;
        }

        Match match = TalentPointsBadgePattern.Match(tierBadge);
        return match.Success
            && int.TryParse(match.Groups["pts"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int points)
            && points > 0
            ? points
            : 1;
    }

    private sealed class ProfileBuilder
    {
        // 第 0 行 = 角色侧，第 1 行 = 召唤物侧；两侧各自独立累计，互不混算（A13 / A14）。
        private readonly double[][] _specific = { new double[3], new double[3] };
        private readonly double[][] _generic = { new double[3], new double[3] };
        private readonly List<StatAffixContribution>[][] _contribs =
        {
            new[] { new List<StatAffixContribution>(), new List<StatAffixContribution>(), new List<StatAffixContribution>() },
            new[] { new List<StatAffixContribution>(), new List<StatAffixContribution>(), new List<StatAffixContribution>() },
        };

        public void Add(bool isSummon, AilmentChanceKind kind, bool isGeneric, double total, StatAffixContribution contribution)
        {
            int side = isSummon ? 1 : 0;
            int index = (int)kind;
            if (isGeneric)
            {
                _generic[side][index] += total;
            }
            else
            {
                _specific[side][index] += total;
            }

            _contribs[side][index].Add(contribution);
        }

        public AilmentChanceProfile Build(bool isSummon)
        {
            int side = isSummon ? 1 : 0;
            return new AilmentChanceProfile(
                new AilmentChanceValue(_specific[side][0], _generic[side][0], _contribs[side][0].ToArray()),
                new AilmentChanceValue(_specific[side][1], _generic[side][1], _contribs[side][1].ToArray()),
                new AilmentChanceValue(_specific[side][2], _generic[side][2], _contribs[side][2].ToArray()));
        }
    }
}
