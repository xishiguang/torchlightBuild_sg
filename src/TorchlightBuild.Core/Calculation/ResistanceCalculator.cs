using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;

namespace TorchlightBuild.Core.Calculation;

/// <summary>抗性类型（对应计算页四种抗性行）。</summary>
public enum ResistanceElement
{
    Fire,
    Lightning,
    Cold,
    Erosion,
}

/// <summary>抗性词缀加成类型：提升抗性数值，或提升抗性上限。</summary>
public enum ResistanceContributionKind
{
    /// <summary>抗性数值词缀（如 <c>+20% 火焰抗性</c>、<c>+15% 元素抗性</c>）。</summary>
    Value,

    /// <summary>抗性上限词缀（如 <c>+2% 火焰抗性上限</c>、<c>+3% 元素抗性上限</c>），只提高上限不直接加抗性。</summary>
    Cap,

    /// <summary>抗性固定值词缀（如 <c>火焰抗性固定为 30%</c>），覆盖该元素最终抗性。</summary>
    Fixed,
}

/// <summary>一条影响了某抗性的词缀来源明细。</summary>
public sealed record ResistanceContribution(
    string SourceTab,
    string ItemTitle,
    string SourceBadge,
    string SlotLabel,
    string TierBadge,
    string AffixName,
    string Text,
    ResistanceContributionKind Kind,
    double Value,
    int Multiplier)
{
    public double TotalValue => Value * Multiplier;

    public bool IsCap => Kind == ResistanceContributionKind.Cap;

    public string KindLabel => IsCap ? "上限" : "抗性";
}

/// <summary>单一抗性的计算结果（基础抗性 0，有效抗性受当前抗性上限封顶）。</summary>
public sealed record ResistanceItemResult(
    ResistanceElement Element,
    string Name,
    double BaseValue,
    double ValueTotal,
    double CapBonus,
    double Cap,
    double EffectiveValue,
    IReadOnlyList<ResistanceContribution> Contributions)
{
    /// <summary>超出当前抗性上限的溢出值（百分点）：max(0, 基础抗性 + 词缀抗性合计 − 当前抗性上限)，不溢出为 0。</summary>
    public double OverflowValue
    {
        get
        {
            double raw = BaseValue + ValueTotal;
            double overflow = raw - Cap;
            return double.IsNaN(overflow) || overflow <= 0 ? 0 : overflow;
        }
    }
}

/// <summary>四种抗性一次计算的结果。</summary>
public sealed record ResistanceCalculationResult(
    ResistanceItemResult Fire,
    ResistanceItemResult Lightning,
    ResistanceItemResult Cold,
    ResistanceItemResult Erosion)
{
    public IReadOnlyList<ResistanceItemResult> Items => new[] { Fire, Lightning, Cold, Erosion };
}

/// <summary>
/// 四种抗性计算（计算页口径）：
/// <list type="bullet">
///   <item>基础抗性 = 0；默认抗性上限 = 60%，抗性上限词缀可提升上限，最高上限 = 90%（与 <see cref="GameConstants.BaseResistanceCap"/> / <see cref="GameConstants.MaxResistanceCap"/> 一致）。</item>
///   <item>从「计算」页词缀列表解析：单个抗性（火焰 / 闪电 / 冰冷 / 腐蚀抗性）、组合抗性（如「火焰与闪电抗性」「冰冷与腐蚀抗性」）、
///   「元素抗性」（火/电/冰）、「元素和腐蚀抗性」「元素抗性和腐蚀抗性」（四种全加）以及各类「抗性上限」词缀（同标签作用范围提升对应上限）。
///   天赋树节点按已投入点数放大。</item>
///   <item>当前抗性上限 = clamp(60% + 抗性上限词缀合计, 0, 90%)；有效抗性 = min(基础抗性 + 词缀抗性合计, 当前抗性上限)。</item>
///   <item>不计入：抗性穿透、召唤物抗性、降低敌人 / 目标抗性的效果、护盾充能等其他机制文本。</item>
/// </list>
/// </summary>
public static class ResistanceCalculator
{
    public const double DefaultCapPercent = 60;
    public const double MaxCapPercent = 90;

    private const string LabelAlternation =
        @"所有|元素抗性和腐蚀|元素和腐蚀|元素|(?:火焰|冰冷|冰霜|闪电|腐蚀)(?:[与和、](?:火焰|冰冷|冰霜|闪电|腐蚀))*";

    private static readonly Regex ResistancePattern = new(
        @"(?:(?<outer>[+-])\s*)?(?:\(\s*(?<lo>[+-]?\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>[+-]?\d+(?:\.\d+)?)\s*\)|(?<num>[+-]?\d+(?:\.\d+)?))\s*(?<pct>%?)\s*(?<label>" + LabelAlternation + @")抗性(?<cap>上限)?(?!值|穿透)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    private static readonly Regex FixedResistanceRegex = new(
        @"(?<label>" + LabelAlternation + @")抗性固定为\s*(?:(?<lo>\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>\d+(?:\.\d+)?)|(?<num>\d+(?:\.\d+)?))\s*%",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    private static readonly Regex TalentPointsBadgePattern = new(
        @"^\s*(?<pts>\d+)\s*/\s*\d+\s*点",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    public static ResistanceCalculationResult Calculate(BuildState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        BuildAffixList list = BuildAffixListBuilder.Build(state);
        BlessingSnapshot blessings = BlessingSnapshot.Capture(state);
        HeroTraitEffects traits = HeroTraitEffectBuilder.Build(HeroTraitSnapshot.Capture(state), list, blessings);
        return Calculate(state.Level, list, blessings, traitEffects: traits);
    }

    /// <summary>
    /// <paramref name="blessings"/> 为祝福快照（可选）：勾选对应祝福时，「每有 1 层 X 祝福，…抗性」类词缀按当前层数放大
    /// （带上限时取 min(层数, 上限)），0 层 / 阈值不满足的分段跳过；<c>null</c> 或未勾选时按原文本常驻计一次。
    /// </summary>
    public static ResistanceCalculationResult Calculate(int level, BuildAffixList affixList, BlessingSnapshot? blessings = null, double extraCapPercent = 0, HeroTraitEffects? traitEffects = null)
    {
        ArgumentNullException.ThrowIfNull(affixList);

        BlessingCaps? blessingCaps = BlessingSegmentEvaluator.ResolveCaps(affixList, blessings);

        var valueLists = new Dictionary<ResistanceElement, List<ResistanceContribution>>
        {
            [ResistanceElement.Fire] = new(),
            [ResistanceElement.Lightning] = new(),
            [ResistanceElement.Cold] = new(),
            [ResistanceElement.Erosion] = new(),
        };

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

                    int stackScale = 1;
                    if (blessingCaps is not null
                        && !BlessingSegmentEvaluator.TryEvaluate(segment, blessings!, blessingCaps, out stackScale))
                    {
                        continue;
                    }

                    foreach (Match match in FixedResistanceRegex.Matches(segment))
                    {
                        string numText = match.Groups["hi"].Success ? match.Groups["hi"].Value : match.Groups["num"].Value;
                        if (!double.TryParse(numText, NumberStyles.Float, CultureInfo.InvariantCulture, out double fixedVal)) continue;
                        foreach (ResistanceElement element in TargetsOf(match.Groups["label"].Value))
                        {
                            valueLists[element].Add(new ResistanceContribution(
                                SourceTab: group.SourceTab,
                                ItemTitle: group.ItemTitle,
                                SourceBadge: group.SourceBadge,
                                SlotLabel: line.SlotLabel,
                                TierBadge: line.TierBadge,
                                AffixName: line.Name,
                                Text: line.Text,
                                Kind: ResistanceContributionKind.Fixed,
                                Value: fixedVal * stackScale,
                                Multiplier: multiplier));
                        }
                    }

                    foreach (Match match in ResistancePattern.Matches(segment))
                    {
                        if (!TryParseValue(segment, match, out double value))
                        {
                            continue;
                        }

                        var kind = match.Groups["cap"].Success ? ResistanceContributionKind.Cap : ResistanceContributionKind.Value;
                        string label = match.Groups["label"].Value;
                        foreach (ResistanceElement element in TargetsOf(label))
                        {
                            valueLists[element].Add(new ResistanceContribution(
                                SourceTab: group.SourceTab,
                                ItemTitle: group.ItemTitle,
                                SourceBadge: group.SourceBadge,
                                SlotLabel: line.SlotLabel,
                                TierBadge: line.TierBadge,
                                AffixName: line.Name,
                                Text: line.Text,
                                Kind: kind,
                                Value: value * stackScale,
                                Multiplier: multiplier));
                        }
                    }
                }
            }
        }

        // 冰焰特性：冰火融合·冰火相拥 +10% 火焰和冰冷抗性。
        if (traitEffects?.Gemma is { } gemma)
        {
            if (Math.Abs(gemma.FireResistancePercent) > 1e-9)
            {
                valueLists[ResistanceElement.Fire].Add(new ResistanceContribution(
                    "角色", "英雄特性 · 冰焰·吉玛 · 冰火融合", "特性", "45 级", "冰火相拥", "冰火相拥",
                    $"+{gemma.FireResistancePercent:0.##}% 火焰和冰冷抗性", ResistanceContributionKind.Value, gemma.FireResistancePercent, 1));
            }
            if (Math.Abs(gemma.ColdResistancePercent) > 1e-9)
            {
                valueLists[ResistanceElement.Cold].Add(new ResistanceContribution(
                    "角色", "英雄特性 · 冰焰·吉玛 · 冰火融合", "特性", "45 级", "冰火相拥", "冰火相拥",
                    $"+{gemma.ColdResistancePercent:0.##}% 火焰和冰冷抗性", ResistanceContributionKind.Value, gemma.ColdResistancePercent, 1));
            }
        }

        // 神谕者·渎神：玷辱孤臣 +10%~30% 腐蚀抗性与 +3%~5% 腐蚀抗性上限。
        if (traitEffects?.Oracle is { IsBlasphemer: true } oracle)
        {
            if (Math.Abs(oracle.ErosionResistancePercent) > 1e-9)
            {
                valueLists[ResistanceElement.Erosion].Add(new ResistanceContribution(
                    "角色", "英雄特性 · 神谕者·希雅 · 渎神", "特性", "60 级", "玷辱孤臣", "玷辱孤臣",
                    $"+{oracle.ErosionResistancePercent:0.##}% 腐蚀抗性", ResistanceContributionKind.Value, oracle.ErosionResistancePercent, 1));
            }
            if (Math.Abs(oracle.ErosionResistanceCapPercent) > 1e-9)
            {
                valueLists[ResistanceElement.Erosion].Add(new ResistanceContribution(
                    "角色", "英雄特性 · 神谕者·希雅 · 渎神", "特性", "60 级", "玷辱孤臣", "玷辱孤臣",
                    $"+{oracle.ErosionResistanceCapPercent:0.##}% 腐蚀抗性上限", ResistanceContributionKind.Cap, oracle.ErosionResistanceCapPercent, 1));
            }
        }

        return new ResistanceCalculationResult(
            BuildItem(ResistanceElement.Fire, "火焰抗性", valueLists[ResistanceElement.Fire], extraCapPercent),
            BuildItem(ResistanceElement.Lightning, "闪电抗性", valueLists[ResistanceElement.Lightning], extraCapPercent),
            BuildItem(ResistanceElement.Cold, "冰霜抗性", valueLists[ResistanceElement.Cold], extraCapPercent),
            BuildItem(ResistanceElement.Erosion, "腐蚀抗性", valueLists[ResistanceElement.Erosion], extraCapPercent));
    }

    private static ResistanceItemResult BuildItem(ResistanceElement element, string name, List<ResistanceContribution> contributions, double extraCapPercent = 0)
    {
        double baseValue = 0;
        double valueTotal = contributions.Where(c => c.Kind == ResistanceContributionKind.Value).Sum(c => c.TotalValue);
        double capBonus = contributions.Where(c => c.Kind == ResistanceContributionKind.Cap).Sum(c => c.TotalValue);
        double cap = Math.Clamp(DefaultCapPercent + capBonus + extraCapPercent, 0, MaxCapPercent);
        double effective = Math.Min(baseValue + valueTotal, cap);
        var fixedValues = contributions.Where(c => c.Kind == ResistanceContributionKind.Fixed).Select(c => c.TotalValue).ToList();
        if (fixedValues.Count > 0)
        {
            effective = Math.Clamp(fixedValues[^1], 0, MaxCapPercent);
            cap = Math.Max(cap, effective);
        }
        if (double.IsNaN(effective))
        {
            effective = 0;
        }

        return new ResistanceItemResult(element, name, baseValue, valueTotal, capBonus, cap, effective, contributions);
    }

    private static IReadOnlyList<ResistanceElement> TargetsOf(string label)
    {
        if (label == "所有")
        {
            return new[] { ResistanceElement.Fire, ResistanceElement.Lightning, ResistanceElement.Cold, ResistanceElement.Erosion };
        }

        var targets = new List<ResistanceElement>(4);
        bool isElemental = label.Contains("元素", StringComparison.Ordinal);
        if (isElemental || label.Contains("火焰", StringComparison.Ordinal))
        {
            targets.Add(ResistanceElement.Fire);
        }
        if (isElemental || label.Contains("闪电", StringComparison.Ordinal))
        {
            targets.Add(ResistanceElement.Lightning);
        }
        if (isElemental || label.Contains("冰冷", StringComparison.Ordinal) || label.Contains("冰霜", StringComparison.Ordinal))
        {
            targets.Add(ResistanceElement.Cold);
        }
        if (label.Contains("腐蚀", StringComparison.Ordinal))
        {
            targets.Add(ResistanceElement.Erosion);
        }

        return targets;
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

    private static bool TryParseValue(string segment, Match match, out double value)
    {
        value = 0;

        string numText = match.Groups["num"].Success ? match.Groups["num"].Value : match.Groups["hi"].Value;
        string loText = match.Groups["lo"].Success ? match.Groups["lo"].Value : numText;
        bool hasExplicitSign = numText.StartsWith('+') || numText.StartsWith('-')
            || loText.StartsWith('+') || loText.StartsWith('-')
            || match.Groups["outer"].Success;

        string beforeMatch = segment[..match.Index];
        int clauseStart = Math.Max(beforeMatch.LastIndexOf('，'), beforeMatch.LastIndexOf(',')) + 1;
        string beforeClause = beforeMatch[clauseStart..].TrimEnd();

        if (!hasExplicitSign && beforeClause.Length > 0 && !beforeClause.EndsWith("额外", StringComparison.Ordinal))
        {
            return false;
        }

        // 排除降低敌人 / 目标抗性、召唤物自身抗性等文本（同一句内出现对象词）
        if (beforeMatch.Contains("敌人", StringComparison.Ordinal)
            || beforeMatch.Contains("目标", StringComparison.Ordinal)
            || beforeMatch.Contains("召唤物", StringComparison.Ordinal))
        {
            return false;
        }

        // 排除「每有 1% …抗性 或 …」等条件描述
        if (segment[(match.Index + match.Length)..].TrimStart().StartsWith("或", StringComparison.Ordinal))
        {
            return false;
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
