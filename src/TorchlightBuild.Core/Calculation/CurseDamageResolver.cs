using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Items;

namespace TorchlightBuild.Core.Calculation;

/// <summary>诅咒条件与诅咒承伤解析结果。</summary>
public sealed record CurseDamageTakenResult(
    bool HasCurseSource,
    double TakenFactor,
    IReadOnlyList<StatAffixContribution> Contributions,
    double FireTakenFactor = 1.0,
    double ColdTakenFactor = 1.0,
    double HitTakenFactor = 1.0)
{
    public static CurseDamageTakenResult None { get; } = new(false, 1.0, Array.Empty<StatAffixContribution>());
}

/// <summary>
/// 诅咒来源自动判定与诅咒技能承伤解析（用户确认口径 2026-12-28）：
/// <list type="bullet">
///   <item>「身上携带诅咒」判定：5 个主动技能栏装配了带「诅咒」标签的技能（由调用方传入 hasActiveCurseSkill 参数，
///         或词缀列表中已存在「诅咒」技能分组），或装备/天赋/辅助等词缀文本中存在明确「施加…诅咒 / 触发…诅咒」来源
///         （排除「对被诅咒的敌人…」等受益描述与免疫/抵抗文本）。满足任一即视为「敌人已被诅咒」。</item>
///   <item>敌人已被诅咒时，技能页诅咒分组（如胆怯「被诅咒的敌人额外 +X% 受到的击中伤害」）的额外承伤作为独立乘区计入 DPS；
///         按项目常驻口径直接读取，不额外做冷却/持续时间覆盖率折减。</item>
/// </list>
/// </summary>
public static class CurseDamageResolver
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    private static readonly Regex ApplyCursePattern = new(
        @"(?:施加[^，,。；;\n]{0,10}诅咒|触发\s*(?:\(\s*\d+(?:\.\d+)?\s*[-~–—]\s*\d+(?:\.\d+)?\s*\)|\d+(?:\.\d+)?)\s*级?\s*[^，,。；;\n]{0,10}诅咒|触发[^，,。；;\n]{0,6}诅咒)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex CurseTakenPattern = new(
        @"被诅咒的(?:敌人|目标)[^，,。；;\n]{0,12}?额外\s*(?<num>[+-]?\d+(?:\.\d+)?)\s*%",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    public static bool ResolveHasCurseSource(BuildAffixList list, bool hasActiveCurseSkill = false)
    {
        ArgumentNullException.ThrowIfNull(list);
        if (hasActiveCurseSkill)
        {
            return true;
        }

        foreach (BuildAffixGroup group in list.Groups)
        {
            if (BuildAffixListBuilder.IsHeroTraitGroup(group))
            {
                continue;
            }

            // 技能页「诅咒」徽标分组（装配了带诅咒标签的主动技能）
            if (string.Equals(group.SourceBadge, "诅咒", StringComparison.Ordinal)
                && group.Lines.Any(l => !l.IsEmpty && !string.IsNullOrWhiteSpace(l.Text)))
            {
                return true;
            }

            foreach (BuildAffixLine line in group.Lines)
            {
                if (line.IsEmpty || string.IsNullOrWhiteSpace(line.EffectiveCalculationText))
                {
                    continue;
                }

                foreach (string raw in line.EffectiveCalculationText.Split('\n'))
                {
                    string segment = raw.Trim();
                    if (segment.Contains("不祥诅咒", StringComparison.Ordinal))
                    {
                        return true;
                    }

                    // 词缀自带的范围诅咒（「周围 10 米内敌人受到 N 级蚀骨之寒诅咒」「哨卫周围 8 米的敌人受到 40 级胆怯诅咒」
                    // 「周围 20 米内敌人受到 40 级苦痛纠缠诅咒」），与「周围 N 米内敌人受到 N 级不祥诅咒」统一按诅咒源计。
                    if (segment.Contains("级蚀骨之寒诅咒", StringComparison.Ordinal)
                        || segment.Contains("级胆怯诅咒", StringComparison.Ordinal)
                        || segment.Contains("级苦痛纠缠诅咒", StringComparison.Ordinal))
                    {
                        return true;
                    }

                    if (segment.Length == 0
                        || segment.Contains("对被诅咒", StringComparison.Ordinal)
                        || segment.Contains("受到诅咒", StringComparison.Ordinal)
                        || segment.Contains("无法", StringComparison.Ordinal)
                        || segment.Contains("免疫", StringComparison.Ordinal)
                        || segment.Contains("抵抗", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (ApplyCursePattern.IsMatch(segment))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    /// <summary>解析技能页「诅咒」分组中的额外承伤词缀（如胆怯），返回对怪承伤乘区与来源明细。</summary>
    public static CurseDamageTakenResult ResolveCurseTaken(BuildAffixList list, bool hasCurseSource)
    {
        ArgumentNullException.ThrowIfNull(list);
        var contributions = new List<StatAffixContribution>();
        // 等级型诅咒词缀（2027-01-01）：炽热诅咒（自身承受火焰伤害提高）/ 蚀骨之寒 / 胆怯诅咒（敌人承伤提高），
        // 与是否有主动诅咒技能无关，按词缀自带的等级读取诅咒技能文本换算。
        LegendaryAffixResolver.CurseAffixTaken curseAffix = LegendaryAffixResolver.ResolveCurseTaken(list);
        double fireTaken = 1.0 + Math.Max(0, curseAffix.FireTakenPercent) / 100.0;
        double coldTaken = 1.0 + Math.Max(0, curseAffix.ColdTakenPercent) / 100.0;
        double hitTaken = 1.0 + Math.Max(0, curseAffix.HitTakenPercent) / 100.0;
        foreach ((string source, double percent) in curseAffix.Sources)
        {
            if (percent == 0) continue;
            contributions.Add(new StatAffixContribution(
                "传奇装备", source, "诅咒", "诅咒等级", "词缀", "等级型诅咒",
                $"{source}：按等级折算额外 +{percent.ToString("0.##", CultureInfo.InvariantCulture)}% 对应承伤",
                StatAffixContributionKind.Extra, percent, 1, CustomLabel: "诅咒承伤"));
        }

        if (!hasCurseSource)
        {
            return new CurseDamageTakenResult(false, 1.0, contributions, fireTaken, coldTaken, hitTaken);
        }

        double factor = 1.0;
        foreach (BuildAffixGroup group in list.Groups)
        {
            if (!string.Equals(group.SourceTab, "技能", StringComparison.Ordinal)
                || !string.Equals(group.SourceBadge, "诅咒", StringComparison.Ordinal))
            {
                continue;
            }

            foreach (BuildAffixLine line in group.Lines)
            {
                if (line.IsEmpty || string.IsNullOrWhiteSpace(line.EffectiveCalculationText)
                    || !line.EffectiveCalculationText.Contains("受到", StringComparison.Ordinal)
                    || !line.EffectiveCalculationText.Contains("伤害", StringComparison.Ordinal))
                {
                    continue;
                }

                foreach (string raw in line.EffectiveCalculationText.Split('\n'))
                {
                    string segment = raw.Trim();
                    if (!segment.Contains("被诅咒", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    Match m = CurseTakenPattern.Match(segment);
                    if (!m.Success || !double.TryParse(m.Groups["num"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || value == 0)
                    {
                        continue;
                    }

                    factor *= Math.Max(0, 1.0 + value / 100.0);
                    contributions.Add(new StatAffixContribution(
                        group.SourceTab, group.ItemTitle, group.SourceBadge, line.SlotLabel, line.TierBadge, line.Name,
                        segment, StatAffixContributionKind.Extra, value, 1, CustomLabel: "诅咒承伤"));
                }
            }
        }

        if (double.IsNaN(factor) || double.IsInfinity(factor) || factor < 0) factor = 1.0;
        return new CurseDamageTakenResult(true, factor, contributions, fireTaken, coldTaken, hitTaken);
    }
}
