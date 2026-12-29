using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;

namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 「淘汰」机制理论收益折算（2026-12-30 用户口径）：
/// 淘汰生命低于 N% 的敌人，等效于省去目标最后 N% 生命，理论收益 = 100 / (100 − N) − 1，
/// 直接换算为额外增伤百分点（如 N = 18 → 100 / 82 − 1 = 0.2195121951 → +21.9512% 额外伤害）。
/// 每条淘汰词缀作为独立 <see cref="StatAffixContributionKind.Extra"/> 贡献接入「额外伤害加成」与秒伤按元素额外乘区。
/// </summary>
public static class EliminationCalculator
{
    /// <summary>明细弹窗中淘汰理论收益的同类分组标签。</summary>
    public const string CustomLabel = "淘汰增伤";

    private const string NumAlternation =
        @"(?:\(\s*(?<lo>[+-]?\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>[+-]?\d+(?:\.\d+)?)\s*\)|(?<num>[+-]?\d+(?:\.\d+)?))";

    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    /// <summary>
    /// 匹配「淘汰 … 生命(值)?低于 N% 的敌人」，兼容区间写法 (min-max)%（按全库口径取上限）、
    /// 「生命低于」/「生命值低于」以及「淘汰 12 米内生命值低于 N%」等修饰语。
    /// 不含生命阈值的「有 N% 概率淘汰 10 米内非劲敌」「淘汰劲敌时，失去…」不匹配。
    /// </summary>
    private static readonly Regex EliminationThresholdRegex = new(
        @"淘汰\s*(?:[^，,。；;\n]{0,24}?)?生命(?:值)?低于\s*" + NumAlternation + @"\s*%",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>非自身伤害归属（召唤物 / 魔灵 / 智械等）不计入角色额外增伤。</summary>
    private static readonly string[] ExcludedAttributionKeywords =
        { "召唤物", "魔灵", "智械", "幻影", "哨卫", "宠物" };

    /// <summary>淘汰阈值 N% 对应的理论额外增伤百分点：100 / (100 − N) − 1，再 ×100 转为百分点。</summary>
    public static double GainPercentForThreshold(double thresholdPercent)
    {
        if (double.IsNaN(thresholdPercent) || thresholdPercent <= 0 || thresholdPercent >= 100)
        {
            return 0;
        }

        return (100.0 / (100.0 - thresholdPercent) - 1.0) * 100.0;
    }

    /// <summary>从已分句、已按祝福条件与天赋点数预处理的分段中收集全部淘汰理论收益贡献。</summary>
    internal static List<StatAffixContribution> CollectContributions(
        IReadOnlyList<AffixStatCalculator.SegmentItem> segments)
    {
        var result = new List<StatAffixContribution>();
        if (segments is null)
        {
            return result;
        }

        foreach (AffixStatCalculator.SegmentItem item in segments)
        {
            // 归属词可能位于逗号之前（如「智械召唤物造成伤害时，淘汰生命值低于 (18-22)% 的敌人」），按整句排除
            if (ContainsExcludedAttribution(item.Segment))
            {
                continue;
            }

            foreach (Match m in EliminationThresholdRegex.Matches(item.Segment))
            {
                string numText = m.Groups["hi"].Success ? m.Groups["hi"].Value : m.Groups["num"].Value;
                if (!double.TryParse(numText, NumberStyles.Float, CultureInfo.InvariantCulture, out double threshold))
                {
                    continue;
                }

                double gain = GainPercentForThreshold(threshold);
                if (gain <= 0)
                {
                    continue;
                }

                result.Add(new StatAffixContribution(
                    item.Group.SourceTab, item.Group.ItemTitle, item.Group.SourceBadge,
                    item.Line.SlotLabel, item.Line.TierBadge, item.Line.Name, item.Line.Text,
                    StatAffixContributionKind.Extra, gain, item.Mult * item.StackScale, CustomLabel));
            }
        }

        return result;
    }

    /// <summary>从词缀列表收集淘汰理论收益贡献（复用 <see cref="AffixStatCalculator.MaterializeSegments"/> 同一预处理口径）。</summary>
    public static List<StatAffixContribution> CollectContributions(
        BuildAffixList list, BlessingSnapshot? blessings = null, HeroTraitEffects? traitEffects = null)
    {
        ArgumentNullException.ThrowIfNull(list);
        return CollectContributions(AffixStatCalculator.MaterializeSegments(list, blessings, traitEffects));
    }

    private static bool ContainsExcludedAttribution(string segment)
    {
        foreach (string keyword in ExcludedAttributionKeywords)
        {
            if (segment.Contains(keyword, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
