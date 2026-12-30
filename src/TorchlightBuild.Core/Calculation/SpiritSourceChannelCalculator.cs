using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 计算页「其他」分组新增两行：魔灵之源效果 / 贯注速度。
/// <list type="bullet">
///   <item>词缀合计：解析词缀列表中的「+N% / 额外 +N% 魔灵之源效果」「+N% 贯注速度」（区间取上限、天赋按投入点数放大）。</item>
///   <item>所选技能的辅助技能：解析当前有效辅助（技能页辅助 ∪ 词缀授予辅助）中的
///         「被辅助技能 +N% 提供的魔灵之源效果」（魔灵之友 / 精密 超能共生 / 精密 魔灵之友等）
///         与「被辅助技能 +N% 贯注速度」（贯注强化等），按有效辅助等级与轮换覆盖率折算后并入对应行。</item>
///   <item>公式与其他百分比行一致：实际 = (100% + 普通提高合计) × Π(1 + 额外提高% ÷ 100)，行值显示实际 − 100%。</item>
/// </list>
/// </summary>
public static class SpiritSourceChannelCalculator
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    private static readonly Regex SpiritSourceRegex = new(
        @"(?<extra>额外\s*)?(?:(?<outer>[+-])\s*)?" + AffixStatCalculator.NumAlternation +
        @"\s*%\s*(?:额外\s*)?魔灵之源效果",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex ChannelSpeedRegex = new(
        @"(?<extra>额外\s*)?(?:(?<outer>[+-])\s*)?" + AffixStatCalculator.NumAlternation +
        @"\s*%\s*(?:额外\s*)?贯注速度",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 辅助技能文本：「被辅助技能 +55% 提供的魔灵之源效果」「被辅助技能 +75% 贯注速度」
    private static readonly Regex SupportSpiritSourceRegex = new(
        @"被辅助技能\s*(?:(?<outer>[+-])\s*)?" + AffixStatCalculator.NumAlternation +
        @"\s*%\s*提供的魔灵之源效果",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex SupportChannelSpeedRegex = new(
        @"被辅助技能\s*(?:(?<outer>[+-])\s*)?" + AffixStatCalculator.NumAlternation +
        @"\s*%\s*(?:额外\s*)?贯注速度",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    public static IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> Calculate(
        BuildAffixList list,
        IReadOnlyList<EffectiveSupport>? effectiveSupports = null,
        BlessingSnapshot? blessings = null,
        HeroTraitEffects? traitEffects = null)
    {
        ArgumentNullException.ThrowIfNull(list);

        var spiritContribs = new List<StatAffixContribution>();
        var channelContribs = new List<StatAffixContribution>();
        CollectGlobal(list, blessings, traitEffects, spiritContribs, channelContribs);
        CollectSupportContributions(effectiveSupports, spiritContribs, channelContribs);

        var rows = new Dictionary<CalcAffixStatRow, StatAffixResult>
        {
            [CalcAffixStatRow.SpiritSourceEffect] = BuildRow(
                CalcAffixStatRow.SpiritSourceEffect, "魔灵之源效果", spiritContribs,
                "公式：实际魔灵之源效果 = (100% + 词缀「+N% 魔灵之源效果」普通提高合计 + 所选技能有效辅助「被辅助技能 +N% 提供的魔灵之源效果」) × Π(1 + 额外魔灵之源效果% ÷ 100)，行值显示实际 − 100%。区间取上限、天赋按已投入点数放大、辅助按有效等级与轮换覆盖率折算；不计入「对魔灵之源效果最终加成的 40% 同样作用于…」等转换描述。",
                "当前词缀列表与所选技能辅助中暂无「魔灵之源效果」来源（如「+18% 魔灵之源效果」「被辅助技能 +55% 提供的魔灵之源效果」）。"),
            [CalcAffixStatRow.ChannelSpeed] = BuildRow(
                CalcAffixStatRow.ChannelSpeed, "贯注速度", channelContribs,
                "公式：实际贯注速度 = (100% + 词缀「+N% 贯注速度」普通提高合计 + 所选技能有效辅助「被辅助技能 +N% 贯注速度」) × Π(1 + 额外贯注速度% ÷ 100)，行值显示实际 − 100%。区间取上限、天赋按已投入点数放大、辅助按有效等级与轮换覆盖率折算；不计入「对贯注速度加成的 X% 同样作用于…」等转换描述。",
                "当前词缀列表与所选技能辅助中暂无「贯注速度」来源（如「+25% 贯注速度」「被辅助技能 +75% 贯注速度」）。"),
        };

        return rows;
    }

    private static void CollectGlobal(
        BuildAffixList list,
        BlessingSnapshot? blessings,
        HeroTraitEffects? traitEffects,
        List<StatAffixContribution> spiritContribs,
        List<StatAffixContribution> channelContribs)
    {
        AffixStatCalculator.SegmentItem[] segments = AffixStatCalculator.MaterializeSegments(list, blessings, traitEffects);
        foreach (AffixStatCalculator.SegmentItem item in segments)
        {
            CollectFromSegment(item, SpiritSourceRegex, spiritContribs, "魔灵之源效果");
            CollectFromSegment(item, ChannelSpeedRegex, channelContribs, "贯注速度");
        }
    }

    private static void CollectFromSegment(
        AffixStatCalculator.SegmentItem item,
        Regex regex,
        List<StatAffixContribution> contribs,
        string label)
    {
        string segment = item.Segment;
        if (!segment.Contains(label, StringComparison.Ordinal)) return;

        foreach (Match m in regex.Matches(segment))
        {
            if (AffixStatCalculator.IsExcludedClause(segment, m, "被辅助技能", "该技能", "受到"))
            {
                continue;
            }

            if (!AffixStatCalculator.TryGetSignedValue(segment, m, out double value) || value == 0) continue;
            bool isExtra = m.Groups["extra"].Success || AffixStatCalculator.IsExtraMatch(segment, m);
            contribs.Add(AffixStatCalculator.CreateContribution(
                item,
                isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent,
                value));
        }
    }

    private static void CollectSupportContributions(
        IReadOnlyList<EffectiveSupport>? effectiveSupports,
        List<StatAffixContribution> spiritContribs,
        List<StatAffixContribution> channelContribs)
    {
        if (effectiveSupports is null || effectiveSupports.Count == 0) return;

        foreach (EffectiveSupport entry in effectiveSupports)
        {
            Skill support = entry.Support;
            int level = Math.Max(1, entry.Level);
            double coverage = entry.EffectiveCoverage;
            string text = support.TextAt(level);
            foreach (string rawLine in text.Split('\n'))
            {
                string line = rawLine.Trim();
                if (line.Length == 0) continue;

                AddSupportMatch(entry, line, SupportSpiritSourceRegex, coverage, spiritContribs);
                AddSupportMatch(entry, line, SupportChannelSpeedRegex, coverage, channelContribs);
            }
        }
    }

    private static void AddSupportMatch(
        EffectiveSupport entry,
        string line,
        Regex regex,
        double coverage,
        List<StatAffixContribution> contribs)
    {
        foreach (Match m in regex.Matches(line))
        {
            string raw = m.Groups["hi"].Success ? m.Groups["hi"].Value : m.Groups["num"].Value;
            if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
                || double.IsNaN(value) || double.IsInfinity(value))
            {
                continue;
            }

            if (m.Groups["outer"].Value == "-" && value > 0) value = -value;
            value *= coverage;
            if (value == 0) continue;

            bool isExtra = ExtraKeywordMatcher.IsExtra(line, m);
            contribs.Add(new StatAffixContribution(
                "技能",
                entry.DisplayTitle,
                "辅助",
                "辅助效果",
                entry.LevelBadge,
                entry.Support.Name,
                line,
                isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent,
                value,
                1));
        }
    }

    private static StatAffixResult BuildRow(
        CalcAffixStatRow row,
        string name,
        IReadOnlyList<StatAffixContribution> contributions,
        string formulaHint,
        string emptyHint)
    {
        AffixStatCalculator.AccumulateKinds(contributions, out _, out double pct, out double extraFactor, out int extraCount);
        double actual = Math.Max(0, (100 + pct) * extraFactor);
        double net = actual - 100;
        string text = Signed(net) + "%";
        return new StatAffixResult(
            row, name, text, net, pct, net, extraFactor,
            "基础效果", "100%", $"基础{name}视为 100%（行值已扣除该基础值）",
            "普通提高合计", $"词缀普通「{name}」+ 所选技能有效辅助提供的「{name}」合计（共 {contributions.Count - extraCount} 条；辅助按有效等级与轮换覆盖率折算）", Signed(pct) + "%",
            "额外乘区", $"额外「{name}」词缀独立相乘（共 {extraCount} 条）", "×" + extraFactor.ToString("0.###", CultureInfo.InvariantCulture),
            $"实际{name}", $"行值 = 实际{name} − 100%", formulaHint, emptyHint,
            contributions);
    }

    private static string Signed(double value)
    {
        if (Math.Abs(value) < 1e-9) value = 0;
        return (value > 0 ? "+" : string.Empty) + value.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
