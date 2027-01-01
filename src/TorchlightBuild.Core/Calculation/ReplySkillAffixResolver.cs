using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Calculation;

/// <summary>「回复技能 ±N% 回复效果 / 回复技能 ±N% 回复时间」词缀解析结果（仅对带「回复」标签的技能生效）。</summary>
public sealed record ReplySkillAffixValues(
    double EffectPercent,
    double TimePercent,
    IReadOnlyList<StatAffixContribution> EffectContributions,
    IReadOnlyList<StatAffixContribution> TimeContributions)
{
    public static ReplySkillAffixValues Empty { get; } = new(
        0, 0, Array.Empty<StatAffixContribution>(), Array.Empty<StatAffixContribution>());
}

/// <summary>
/// 回复技能词缀解析：
/// <list type="bullet">
///   <item>「回复技能 +(30-40)% 回复效果」：对带「回复」标签的技能生效，与「灵药技能效果」普通百分点加算；</item>
///   <item>「回复技能 (-20--15)% 回复时间」：对带「回复」标签的技能生效，与「技能效果持续时间」词缀加算（影响实际持续时间 / 每秒回复）。</item>
/// </list>
/// 区间取上限（负值区间取绝对值较小的一端，如 (-20--15) → -15）。
/// </summary>
public static class ReplySkillAffixResolver
{
    private const string NumPattern =
        @"(?:\(\s*(?<lo>[+-]?\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>[+-]?\d+(?:\.\d+)?)\s*\)|(?<num>[+-]?\d+(?:\.\d+)?))";

    private static readonly Regex ReplySkillRegex = new(
        @"回复技能\s*(?:(?<outer>[+-])\s*)?" + NumPattern + @"\s*%\s*(?<label>回复效果|回复时间)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, AffixStatCalculator.RegexTimeout);

    /// <summary>解析词缀列表中所有「回复技能」词缀；<paramref name="applies"/> 为 false（当前技能不带「回复」标签）时返回空。</summary>
    public static ReplySkillAffixValues Resolve(BuildAffixList? list, bool applies)
    {
        if (list is null || !applies) return ReplySkillAffixValues.Empty;

        double effect = 0;
        double time = 0;
        var effectContribs = new List<StatAffixContribution>();
        var timeContribs = new List<StatAffixContribution>();
        foreach (AffixStatCalculator.SegmentItem item in AffixStatCalculator.MaterializeSegments(list))
        {
            if (!item.Segment.Contains("回复技能", StringComparison.Ordinal)) continue;
            foreach (string rawLine in item.Segment.Split('\n'))
            {
                if (!rawLine.Contains("回复效果", StringComparison.Ordinal) && !rawLine.Contains("回复时间", StringComparison.Ordinal))
                {
                    continue;
                }

                foreach (Match m in ReplySkillRegex.Matches(rawLine))
                {
                    string raw = m.Groups["hi"].Success ? m.Groups["hi"].Value : m.Groups["num"].Value;
                    if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || value == 0) continue;
                    if (m.Groups["outer"].Value == "-" && value > 0) value = -value;
                    string label = m.Groups["label"].Value;
                    StatAffixContribution contrib = AffixStatCalculator.CreateContribution(
                        item, StatAffixContributionKind.Percent, value) with { CustomLabel = $"回复技能{label}" };
                    double scaled = value * item.Mult * item.StackScale;
                    if (label == "回复效果")
                    {
                        effect += scaled;
                        effectContribs.Add(contrib);
                    }
                    else
                    {
                        time += scaled;
                        timeContribs.Add(contrib);
                    }
                }
            }
        }

        return new ReplySkillAffixValues(effect, time, effectContribs, timeContribs);
    }

    /// <summary>按当前技能是否带「回复」标签解析。</summary>
    public static ReplySkillAffixValues ResolveForSkill(BuildAffixList? list, Skill? skill)
        => Resolve(list, skill?.HasTag("回复") == true);
}
