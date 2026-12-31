using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Items;

namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 计算页「其他」分组新增两行：恶兆累计效率 / 恶化几率。
/// <list type="bullet">
///   <item>恶兆累计效率：统计「+N% / 额外 +N% 恶兆累计效率」普通提高与额外乘区，实际 = (100% + 普通合计) × 额外乘区，行值显示净增益。</item>
///   <item>恶化几率：统计「+N% 恶化几率」百分点合计（区间取上限、天赋按投入点数放大，不封顶）；排除「额外造成 1 层恶化」「恶化伤害」「恶化持续时间」等文本。</item>
/// </list>
/// </summary>
public static class OmenDeteriorationCalculator
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    private static readonly Regex OmenEfficiencyRegex = new(
        @"(?<extra>额外\s*)?(?:(?<outer>[+-])\s*)?" + AffixStatCalculator.NumAlternation +
        @"\s*%\s*(?:额外\s*)?恶兆累计效率",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex DeteriorationChanceRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + AffixStatCalculator.NumAlternation +
        @"\s*%\s*恶化几率",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex DeteriorationDamageRegex = new(
        @"(?<extra>额外\s*)?(?:(?<outer>[+-])\s*)?" + AffixStatCalculator.NumAlternation + @"\s*%\s*(?:额外\s*)?恶化伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex DeteriorationDurationRegex = new(
        @"(?<extra>额外\s*)?(?:(?<outer>[+-])\s*)?" + AffixStatCalculator.NumAlternation + @"\s*%\s*(?:额外\s*)?恶化持续时间",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    public static IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> Calculate(
        BuildAffixList list,
        BlessingSnapshot? blessings = null,
        HeroTraitEffects? traitEffects = null,
        bool isHitMode = true)
    {
        ArgumentNullException.ThrowIfNull(list);

        var omenContribs = new List<StatAffixContribution>();
        var chanceContribs = new List<StatAffixContribution>();
        var detDamageContribs = new List<StatAffixContribution>();
        var detDurationContribs = new List<StatAffixContribution>();
        AffixStatCalculator.SegmentItem[] segments = AffixStatCalculator.MaterializeSegments(list, blessings, traitEffects);
        foreach (AffixStatCalculator.SegmentItem item in segments)
        {
            string segment = item.Segment;
            if (segment.Contains("恶兆累计效率", StringComparison.Ordinal))
            {
                foreach (Match m in OmenEfficiencyRegex.Matches(segment))
                {
                    if (AffixStatCalculator.IsExcludedClause(segment, m, "受到", "敌人", "召唤物", "魔灵", "智械", "宠物"))
                    {
                        continue;
                    }

                    if (!AffixStatCalculator.TryGetSignedValue(segment, m, out double value) || value == 0) continue;
                    bool isExtra = m.Groups["extra"].Success || AffixStatCalculator.IsExtraMatch(segment, m);
                    omenContribs.Add(AffixStatCalculator.CreateContribution(
                        item, isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value));
                }
            }

            if (segment.Contains("恶化几率", StringComparison.Ordinal))
            {
                foreach (Match m in DeteriorationChanceRegex.Matches(segment))
                {
                    if (AffixStatCalculator.IsExcludedClause(segment, m, "受到", "敌人", "召唤物", "魔灵", "智械", "宠物", "额外造成"))
                    {
                        continue;
                    }

                    if (!AffixStatCalculator.TryGetSignedValue(segment, m, out double value) || value == 0) continue;
                    chanceContribs.Add(AffixStatCalculator.CreateContribution(
                        item, StatAffixContributionKind.Percent, value));
                }
            }

            if (segment.Contains("恶化伤害", StringComparison.Ordinal))
            {
                foreach (Match m in DeteriorationDamageRegex.Matches(segment))
                {
                    if (AffixStatCalculator.IsExcludedClause(segment, m, "受到", "敌人", "召唤物", "魔灵", "智械", "宠物")) continue;
                    if (!AffixStatCalculator.TryGetSignedValue(segment, m, out double value) || value == 0) continue;
                    bool isExtra = m.Groups["extra"].Success || AffixStatCalculator.IsExtraMatch(segment, m);
                    detDamageContribs.Add(AffixStatCalculator.CreateContribution(item,
                        isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value));
                }
            }

            if (segment.Contains("恶化持续时间", StringComparison.Ordinal))
            {
                foreach (Match m in DeteriorationDurationRegex.Matches(segment))
                {
                    if (AffixStatCalculator.IsExcludedClause(segment, m, "受到", "敌人", "召唤物", "魔灵", "智械", "宠物")) continue;
                    if (!AffixStatCalculator.TryGetSignedValue(segment, m, out double value) || value == 0) continue;
                    bool isExtra = m.Groups["extra"].Success || AffixStatCalculator.IsExtraMatch(segment, m);
                    detDurationContribs.Add(AffixStatCalculator.CreateContribution(item,
                        isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value));
                }
            }
        }

        double rawChance = chanceContribs.Sum(c => c.TotalValue);
        bool deteriorationActive = isHitMode && rawChance > 0;

        return new Dictionary<CalcAffixStatRow, StatAffixResult>
        {
            [CalcAffixStatRow.OmenAccumulationEfficiency] = BuildOmenRow(omenContribs),
            [CalcAffixStatRow.DeteriorationChance] = BuildDeteriorationChanceRow(chanceContribs),
            [CalcAffixStatRow.DeteriorationDamage] = BuildDeteriorationDamageRow(detDamageContribs, deteriorationActive),
            [CalcAffixStatRow.DeteriorationDuration] = BuildDeteriorationDurationRow(detDurationContribs, deteriorationActive),
        };
    }

    private static StatAffixResult BuildOmenRow(IReadOnlyList<StatAffixContribution> contributions)
    {
        AffixStatCalculator.AccumulateKinds(contributions, out _, out double pct, out double extraFactor, out int extraCount);
        double actual = Math.Max(0, (100 + pct) * extraFactor);
        double net = actual - 100;
        string text = Signed(net) + "%";
        return new StatAffixResult(
            CalcAffixStatRow.OmenAccumulationEfficiency, "恶兆累计效率", text, net, pct, net, extraFactor,
            "基础效果", "100%", "基础恶兆累计效率视为 100%（行值已扣除该基础值）",
            "普通提高合计", $"「+N% 恶兆累计效率」普通百分点相加（共 {contributions.Count - extraCount} 条；区间取上限、天赋按投入点数放大）", Signed(pct) + "%",
            "额外乘区", $"额外「恶兆累计效率」词缀独立相乘（共 {extraCount} 条）", "×" + extraFactor.ToString("0.###", CultureInfo.InvariantCulture),
            "实际恶兆累计效率", $"行值 = 实际恶兆累计效率 − 100%", "公式：实际恶兆累计效率 = (100% + Σ「+N% 恶兆累计效率」普通提高) × Π(1 + 额外恶兆累计效率% ÷ 100)，行值显示实际 − 100%。区间取上限、天赋按已投入点数放大；排除受到 / 敌人 / 召唤物归属文本。",
            "当前词缀列表中暂无「恶兆累计效率」词缀（如「+6% 恶兆累计效率」）。",
            contributions);
    }

    private static StatAffixResult BuildDeteriorationDamageRow(IReadOnlyList<StatAffixContribution> contributions, bool active)
    {
        AffixStatCalculator.AccumulateKinds(contributions, out _, out double pct, out double extraFactor, out int extraCount);
        double actual = Math.Max(0, (100 + pct) * extraFactor);
        double net = actual - 100;
        string text = active ? Signed(net) + "%" : "--";
        return new StatAffixResult(
            CalcAffixStatRow.DeteriorationDamage, "恶化伤害", text, active ? net : 0, pct, active ? net : 0, extraFactor,
            "基础效果", "100%", "基础恶化伤害视为 100%（行值显示净增益）",
            "普通提高合计", $"「+N% 恶化伤害」合计（共 {contributions.Count - extraCount} 条）", Signed(pct) + "%",
            "额外乘区", $"额外「恶化伤害」独立相乘（共 {extraCount} 条）", "×" + extraFactor.ToString("0.###", CultureInfo.InvariantCulture),
            "实际恶化伤害", active ? "行值 = 实际恶化伤害 − 100%" : "仅拥有恶化概率且直击模式显示",
            "公式：实际恶化伤害 = (100% + Σ「+N% 恶化伤害」) × Π(1 + 额外恶化伤害% ÷ 100)，行值显示净增益；仅直击模式且恶化概率 > 0 时生效。",
            "当前词缀列表中暂无「恶化伤害」词缀。", contributions);
    }

    private static StatAffixResult BuildDeteriorationDurationRow(IReadOnlyList<StatAffixContribution> contributions, bool active)
    {
        AffixStatCalculator.AccumulateKinds(contributions, out _, out double pct, out double extraFactor, out int extraCount);
        double seconds = active ? Math.Max(0, 1.0 * (1 + pct / 100.0) * extraFactor) : 0;
        string text = active ? seconds.ToString("0.00", CultureInfo.InvariantCulture) + " 秒" : "--";
        return new StatAffixResult(
            CalcAffixStatRow.DeteriorationDuration, "恶化持续时间", text, seconds, pct, active ? (seconds - 1.0) * 100 : 0, extraFactor,
            "基础持续时间", "1.00 秒", "恶化基础时间为 1 秒",
            "普通提高合计", $"「+N% 恶化持续时间」合计（共 {contributions.Count - extraCount} 条）", Signed(pct) + "%",
            "额外乘区", $"额外「恶化持续时间」独立相乘（共 {extraCount} 条）", "×" + extraFactor.ToString("0.###", CultureInfo.InvariantCulture),
            "恶化持续时间", active ? "保留两位小数四舍五入，单位秒" : "仅拥有恶化概率且直击模式显示",
            "公式：恶化持续时间 = 1 秒 ×（1 + Σ「+N% 恶化持续时间」÷ 100）× Π(1 + 额外% ÷ 100)，显示保留两位小数；仅直击模式且恶化概率 > 0 时生效。",
            "当前词缀列表中暂无「恶化持续时间」词缀。", contributions);
    }

    private static StatAffixResult BuildDeteriorationChanceRow(IReadOnlyList<StatAffixContribution> contributions)
    {
        double rawTotal = contributions.Sum(c => c.TotalValue);
        double total = Math.Clamp(rawTotal, 0, 100);
        string text = AffixStatCalculator.FormatCappedProbability(rawTotal, 100);
        return new StatAffixResult(
            CalcAffixStatRow.DeteriorationChance, "恶化几率", text, total, rawTotal, total, 1,
            "基础几率", "0%", "无额外基础恶化几率，基础为 0%",
            "词缀合计", $"「+N% 恶化几率」百分点相加（共 {contributions.Count} 条；区间取上限、天赋按已投入点数放大）", Signed(rawTotal) + "%",
            "额外乘区", "恶化几率为百分点相加，不产生额外乘区", "×1",
            "最终恶化几率", "上限 100%；超出时显示溢出值", "公式：恶化几率 = min(100%, 基础 0% + Σ「+N% 恶化几率」百分点（区间取上限、天赋按已投入点数放大）)；超出上限显示「100%(超出+N%)」；排除「额外造成 1 层恶化」「恶化伤害」「恶化持续时间」与召唤物 / 敌人归属文本。",
            "当前词缀列表中暂无「恶化几率」词缀（如「+4% 恶化几率」）。",
            contributions);
    }

    private static string Num(double value)
    {
        if (Math.Abs(value) < 1e-9) value = 0;
        return value.ToString("0.##", CultureInfo.InvariantCulture);
    }

    private static string Signed(double value)
    {
        if (Math.Abs(value) < 1e-9) value = 0;
        return (value > 0 ? "+" : string.Empty) + value.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
