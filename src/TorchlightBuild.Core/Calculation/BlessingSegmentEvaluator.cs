using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Items;

namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 祝福层数条件词缀判定（仅处理配置项中已勾选「读取层数」的祝福种类；未勾选的祝福对应词缀原样保留）：
/// <list type="bullet">
///   <item>「每有 1 层 / 每层 / 每拥有 1 层 X 祝福」（非「层上限」）→ 数值乘当前层数；若同行带「上限 N 层 / 最多叠加 N 次 / 最多增加 N 次」则按 min(层数, N) 截断；层数为 0 时分句不参与计算。</item>
///   <item>「至少拥有 N 层 X 祝福」→ 当前层数 ≥ N 才生效，否则该分句不计入。</item>
///   <item>「拥有 / 具有 X 祝福时」（无数值限定）→ 当前层数 ≥ 1 才生效。</item>
///   <item>「X 祝福达到上限 / 处于层数上限」→ 当前层数 ≥ 该祝福有效层数上限（基础 4 + 词缀层数上限合计）才生效。</item>
/// </list>
/// 除 <see cref="AffixStatCalculator"/> 外，基础点伤（<see cref="BasicFlatDamageCalculator"/>）、抗性（<see cref="ResistanceCalculator"/>）
/// 与穿透（<see cref="MonsterMitigationCalculator"/>）等自行遍历词缀文本的解析器同样调用 <see cref="ResolveCaps"/> + <see cref="TryEvaluate"/>，
/// 保证「每有 1 层 X 祝福，…」类词缀在所有输出项中一致地按层数放大 / 截断 / 0 层跳过。
/// </summary>
public static class BlessingSegmentEvaluator
{
    private const string NumAlternation =
        @"(?:\(\s*(?<lo>[+-]?\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>[+-]?\d+(?:\.\d+)?)\s*\)|(?<num>[+-]?\d+(?:\.\d+)?))";

    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    private static readonly Regex CapAffixPattern = new(
        @"(?<![\d.])" + NumAlternation + @"\s*层?\s*(?<kind>聚能|坚韧|灵动|所有|全部)\s*祝福层数上限",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex PerStackPattern = new(
        @"每\s*(?:有|拥有)?\s*(?:1|一)?\s*层\s*(?<kind>聚能|坚韧|灵动)\s*祝福(?!上限)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex ThresholdPattern = new(
        @"(?:至少\s*拥有|拥有\s*至少|至少\s*有|至少)\s*(?<n>\d+)\s*层\s*(?<kind>聚能|坚韧|灵动)\s*祝福",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex PossessionPattern = new(
        @"(?:拥有|具有)\s*(?<kind>聚能|坚韧|灵动)\s*祝福(?!上限|层数)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex MaxStackCapPattern = new(
        @"(?:上限|最多(?:叠加|增加))\s*(?<m>\d+)\s*(?:层|次)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex TalentPointsBadgePattern = new(
        @"^\s*(?<pts>\d+)\s*/\s*\d+\s*点",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    public static BlessingCaps ComputeCaps(BuildAffixList list)
    {
        int focus = 0, tenacity = 0, agility = 0;
        foreach (BuildAffixGroup group in list.Groups)
        {
            foreach (BuildAffixLine line in group.Lines)
            {
                if (line.IsEmpty || !line.IncludeInCalculation || string.IsNullOrWhiteSpace(line.EffectiveCalculationText))
                {
                    continue;
                }

                int points = PointsMultiplier(line.TierBadge);
                foreach (string rawLine in line.EffectiveCalculationText.Split('\n'))
                {
                    string segment = rawLine.Trim();
                    if (!segment.Contains("祝福层数上限", StringComparison.Ordinal)
                        || segment.Contains("召唤物", StringComparison.Ordinal)
                        || segment.Contains("魔灵", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    foreach (Match m in CapAffixPattern.Matches(segment))
                    {
                        string numText = m.Groups["num"].Success ? m.Groups["num"].Value : m.Groups["hi"].Value;
                        if (!double.TryParse(numText, NumberStyles.Float, CultureInfo.InvariantCulture, out double v))
                        {
                            continue;
                        }

                        int delta = (int)Math.Round(v, MidpointRounding.AwayFromZero) * points;
                        switch (m.Groups["kind"].Value)
                        {
                            case "聚能": focus += delta; break;
                            case "坚韧": tenacity += delta; break;
                            case "灵动": agility += delta; break;
                            case "所有":
                            case "全部":
                                focus += delta;
                                tenacity += delta;
                                agility += delta;
                                break;
                        }
                    }
                }
            }
        }

        return new BlessingCaps(
            Math.Max(0, GameConstants.BaseBlessingMaxStacks + focus),
            Math.Max(0, GameConstants.BaseBlessingMaxStacks + tenacity),
            Math.Max(0, GameConstants.BaseBlessingMaxStacks + agility));
    }

    /// <summary>
    /// 供各词缀文本解析器复用：勾选任意祝福时返回有效层数上限（优先使用英雄特性修正后的上限，如公正预言的聚能上限转移），
    /// 未勾选任何祝福时返回 <c>null</c>（不做条件过滤与层数放大，词缀文本原样常驻计一次）。
    /// </summary>
    public static BlessingCaps? ResolveCaps(BuildAffixList list, BlessingSnapshot? blessings, HeroTraitEffects? traitEffects = null)
        => blessings is { HasAnyEnabled: true }
            ? traitEffects?.EffectiveCaps ?? ComputeCaps(list)
            : null;

    /// <summary>判断一个分段在祝福层数配置下是否参与计算；参与时输出 <paramref name="stackScale"/>（每 1 层词缀的层数放大倍数）。</summary>
    public static bool TryEvaluate(string segment, BlessingSnapshot blessings, BlessingCaps caps, out int stackScale)
    {
        stackScale = 1;
        if (blessings is null || !blessings.HasAnyEnabled || string.IsNullOrEmpty(segment))
        {
            return true;
        }

        // 1. 层数上限条件（先于「拥有」等泛化判断）
        if ((blessings.IsFocusEnabled && HasCapCondition(segment, "聚能") && (caps.Focus <= 0 || blessings.FocusStacks < caps.Focus))
            || (blessings.IsTenacityEnabled && HasCapCondition(segment, "坚韧") && (caps.Tenacity <= 0 || blessings.TenacityStacks < caps.Tenacity))
            || (blessings.IsAgilityEnabled && HasCapCondition(segment, "灵动") && (caps.Agility <= 0 || blessings.AgilityStacks < caps.Agility)))
        {
            return false;
        }

        // 2. 至少拥有 N 层阈值
        foreach (Match m in ThresholdPattern.Matches(segment))
        {
            if (!TryGetStacks(blessings, m.Groups["kind"].Value, out int stacks))
            {
                continue;
            }

            int threshold = int.Parse(m.Groups["n"].Value, CultureInfo.InvariantCulture);
            if (stacks < threshold)
            {
                return false;
            }
        }

        // 3. 每有 1 层（非层上限）按层数放大数值；带明确层数上限截断时取 min(层数, 上限)
        Match perStack = PerStackPattern.Match(segment);
        if (perStack.Success && TryGetStacks(blessings, perStack.Groups["kind"].Value, out int perStackCount))
        {
            int effective = perStackCount;
            Match capMatch = MaxStackCapPattern.Match(segment);
            if (capMatch.Success && int.TryParse(capMatch.Groups["m"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int capTimes) && capTimes >= 0)
            {
                effective = Math.Min(effective, capTimes);
            }

            if (effective <= 0)
            {
                return false;
            }

            stackScale = effective;
        }

        // 4. 拥有 / 具有 X 祝福（无层数阈值）
        foreach (Match m in PossessionPattern.Matches(segment))
        {
            if (TryGetStacks(blessings, m.Groups["kind"].Value, out int stacks) && stacks < 1)
            {
                return false;
            }
        }

        return true;
    }

    private static bool HasCapCondition(string segment, string kind)
        => segment.Contains(kind + "祝福达到上限", StringComparison.Ordinal)
           || segment.Contains(kind + "祝福层数达到上限", StringComparison.Ordinal)
           || segment.Contains(kind + "祝福处于层数上限", StringComparison.Ordinal)
           || segment.Contains(kind + "祝福处于上限", StringComparison.Ordinal);

    private static bool TryGetStacks(BlessingSnapshot blessings, string kind, out int stacks)
    {
        switch (kind)
        {
            case "聚能" when blessings.IsFocusEnabled:
                stacks = blessings.FocusStacks;
                return true;
            case "坚韧" when blessings.IsTenacityEnabled:
                stacks = blessings.TenacityStacks;
                return true;
            case "灵动" when blessings.IsAgilityEnabled:
                stacks = blessings.AgilityStacks;
                return true;
            default:
                stacks = 0;
                return false;
        }
    }

    private static int PointsMultiplier(string tierBadge)
    {
        if (string.IsNullOrEmpty(tierBadge))
        {
            return 1;
        }

        Match match = TalentPointsBadgePattern.Match(tierBadge);
        return match.Success && int.TryParse(match.Groups["pts"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int points) && points > 0
            ? points
            : 1;
    }
}

/// <summary>三种祝福的有效层数上限（基础 4 + 词缀「X 祝福层数上限」合计，下限 0）。</summary>
public sealed record BlessingCaps(int Focus, int Tenacity, int Agility);
