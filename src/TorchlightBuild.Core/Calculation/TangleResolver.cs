using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 当前模拟的法术纠缠数量快照：数量上限（基础 2、最大 4，仅作信息展示）、对单可附着数与激活纠缠数量。
/// 口径（2026-12-29 用户确认）：默认怪物附身 1 个纠缠，点出「奇幻莫测」等额外附着词缀再 +N；
/// 激活纠缠数量 = 怪物可附身的纠缠数量 = 对单可附着数（1 + 额外附着合计），纠缠数量上限不影响伤害。
/// </summary>
/// <param name="BaseCap">基础纠缠数量上限（官方机制为 2，仅作信息展示，不影响伤害）。</param>
/// <param name="CapBonus">词缀带来的纠缠数量上限净增量（含哨卫数量上限转换，仅作信息展示）。</param>
/// <param name="Cap">有效纠缠数量上限（clamp(2 + 增量, 0, 4)，最大数量上限 4；仅作信息展示，不影响伤害）。</param>
/// <param name="ExtraAttachBonus">词缀「你可以对敌人附着 N 个额外纠缠」的额外附着数合计（如奇幻莫测 +1）。</param>
/// <param name="AttachLimitPerEnemy">对单可附着纠缠数（基础怪物附身 1 + 额外附着合计，即怪物可附身的纠缠数量）。</param>
/// <param name="ActiveCount">激活纠缠数量 = 怪物可附身的纠缠数量 = 对单可附着数（不按纠缠数量上限截断）。</param>
/// <param name="CapContributions">数量上限相关来源贡献明细。</param>
/// <param name="AttachContributions">额外附着相关来源贡献明细。</param>
public sealed record TangleSnapshot(
    int BaseCap,
    int CapBonus,
    int Cap,
    int ExtraAttachBonus,
    int AttachLimitPerEnemy,
    int ActiveCount,
    IReadOnlyList<StatAffixContribution> CapContributions,
    IReadOnlyList<StatAffixContribution> AttachContributions)
{
    public static TangleSnapshot Empty { get; } = new(2, 0, 2, 0, 1, 1, Array.Empty<StatAffixContribution>(), Array.Empty<StatAffixContribution>());
}

/// <summary>
/// 纠缠数量解析器：从词缀列表（装备、天赋、石板、命运、特性等）解析「+N 纠缠数量上限」与「附着 N 个额外纠缠」，
/// 并提供「每有 1 个激活纠缠，…」条件分句识别供各行统一按激活纠缠数放大。
/// </summary>
public static class TangleResolver
{
    /// <summary>官方机制：纠缠基础数量上限为 2，最大数量上限为 4（仅展示，不影响伤害）。</summary>
    public const int BaseMaxCap = 2;
    public const int AbsoluteMaxCap = 4;

    /// <summary>基础怪物附身纠缠数（默认对单怪物附着 1 个纠缠）。</summary>
    public const int BaseAttachPerEnemy = 1;

    /// <summary>辅助技能「法术纠缠」的 id：被其辅助的技能视为纠缠技能，适配所有「纠缠」增伤。</summary>
    public const string SpellTangleSupportId = "Spell_Tangle";

    /// <summary>「纠缠」标签文本。</summary>
    public const string TangleTag = "纠缠";

    public static bool IsSpellTangleSupportId(string? supportId)
        => string.Equals(supportId, SpellTangleSupportId, StringComparison.Ordinal);

    public static bool IsSpellTangleSupport(Skill support)
        => support is not null && IsSpellTangleSupportId(support.Id);

    public static bool HasSpellTangleSupport(IEnumerable<(Skill Support, int Level)>? supports)
        => supports is not null && supports.Any(s => IsSpellTangleSupport(s.Support));

    /// <summary>是否为纠缠技能：技能自带「纠缠」标签，或被「法术纠缠」（Spell_Tangle）辅助。</summary>
    public static bool IsTangleSkill(Skill? skill, IEnumerable<(Skill Support, int Level)>? supports)
        => skill is not null && (skill.HasTag(TangleTag) || HasSpellTangleSupport(supports));

    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    private static readonly Regex CapDeltaPattern = new(
        @"(?<![\d.])(?<outer>[+-])?\s*(?<n>\d+)\s*纠缠数量上限",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex SentryCapPattern = new(
        @"(?<![\d.])(?<outer>[+-])\s*(?<n>\d+)\s*哨卫数量上限",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex SentryConvertPattern = new(
        @"每拥有\s*\+?\s*1\s*哨卫数量上限\s*[，,]\s*\+?(?<m>\d+)\s*纠缠数量上限",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex ExtraAttachPattern = new(
        @"附着\s*(?<n>\d+)\s*个\s*额外纠缠",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex PerActiveTanglePattern = new(
        @"每\s*(?:有|拥有)\s*(?:1|一)?\s*个\s*激活纠缠",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex TalentPointsBadgePattern = new(
        @"^\s*(?<pts>\d+)\s*/\s*\d+\s*点",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>判断分句是否属于「每有 1 个激活纠缠，…」按激活纠缠数量加成的条件分句。</summary>
    public static bool IsPerActiveTangleSegment(string segment)
        => !string.IsNullOrEmpty(segment) && PerActiveTanglePattern.IsMatch(segment);

    public static TangleSnapshot Resolve(BuildAffixList? list)
    {
        if (list is null || list.Groups.Count == 0)
        {
            return TangleSnapshot.Empty;
        }

        var capContribs = new List<StatAffixContribution>();
        var attachContribs = new List<StatAffixContribution>();
        var convertEntries = new List<(BuildAffixGroup Group, BuildAffixLine Line, int Rate)>();

        foreach (BuildAffixGroup group in list.Groups)
        {
            foreach (BuildAffixLine line in group.Lines)
            {
                if (line.IsEmpty || !line.IncludeInCalculation || string.IsNullOrWhiteSpace(line.Text))
                {
                    continue;
                }

                int points = PointsMultiplier(line.TierBadge);
                foreach (string rawLine in line.Text.Split('\n'))
                {
                    string text = rawLine.Trim();
                    if (text.Length == 0)
                    {
                        continue;
                    }

                    // 哨卫数量上限 → 纠缠数量上限 转换（如特性「我即最终之人」）：不按固定 +1 重复计入
                    foreach (Match cm in SentryConvertPattern.Matches(text))
                    {
                        if (int.TryParse(cm.Groups["m"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int rate) && rate > 0)
                        {
                            convertEntries.Add((group, line, rate));
                        }
                    }

                    foreach (Match m in CapDeltaPattern.Matches(text))
                    {
                        if (IsConditionalOrExcludedPrefix(text, m.Index))
                        {
                            continue;
                        }

                        if (!double.TryParse(m.Groups["n"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || value == 0)
                        {
                            continue;
                        }

                        if (m.Groups["outer"].Value == "-") value = -value;
                        capContribs.Add(MakeContribution(group, line, value, points));
                    }

                    foreach (Match m in ExtraAttachPattern.Matches(text))
                    {
                        if (IsConditionalOrExcludedPrefix(text, m.Index))
                        {
                            continue;
                        }

                        if (!double.TryParse(m.Groups["n"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || value <= 0)
                        {
                            continue;
                        }

                        attachContribs.Add(MakeContribution(group, line, value, points));
                    }
                }
            }
        }

        int sentryCapDelta = ComputeSentryCapDelta(list);
        if (sentryCapDelta > 0)
        {
            foreach ((BuildAffixGroup group, BuildAffixLine line, int rate) in convertEntries)
            {
                double bonus = sentryCapDelta * rate;
                capContribs.Add(MakeContribution(group, line, bonus, 1, customLabel: $"哨卫转换 ×{rate}"));
            }
        }

        int capBonus = (int)Math.Round(capContribs.Sum(c => c.TotalValue), MidpointRounding.AwayFromZero);
        int cap = Math.Clamp(BaseMaxCap + capBonus, 0, AbsoluteMaxCap);
        int extraAttach = (int)Math.Round(attachContribs.Sum(c => c.TotalValue), MidpointRounding.AwayFromZero);
        int attachLimit = Math.Max(0, BaseAttachPerEnemy + extraAttach);
        // 用户口径（2026-12-29）：激活纠缠数量 = 怪物可附身的纠缠数量（默认 1，奇幻莫测等额外附着 +N）；纠缠数量上限不影响伤害。
        int active = attachLimit;

        return new TangleSnapshot(BaseMaxCap, capBonus, cap, extraAttach, attachLimit, active, capContribs, attachContribs);
    }

    private static int ComputeSentryCapDelta(BuildAffixList list)
    {
        double sum = 0;
        foreach (BuildAffixGroup group in list.Groups)
        {
            foreach (BuildAffixLine line in group.Lines)
            {
                if (line.IsEmpty || !line.IncludeInCalculation || string.IsNullOrWhiteSpace(line.Text)) continue;
                int points = PointsMultiplier(line.TierBadge);
                foreach (Match m in SentryCapPattern.Matches(line.Text))
                {
                    if (IsConditionalOrExcludedPrefix(line.Text, m.Index)) continue;
                    if (!double.TryParse(m.Groups["n"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) || v == 0) continue;
                    if (m.Groups["outer"].Value == "-") v = -v;
                    sum += v * points;
                }
            }
        }

        return Math.Max(0, (int)Math.Round(sum, MidpointRounding.AwayFromZero));
    }

    /// <summary>排除召唤物归属，以及「每拥有 / 每有 / 等同于」条件或转换分句（避免把「每拥有 +1 哨卫…+1 纠缠上限」当常驻 +1）。</summary>
    private static bool IsConditionalOrExcludedPrefix(string text, int matchIndex)
    {
        string before = text[..matchIndex];
        int commaIdx = before.LastIndexOfAny(new[] { '，', ',', '；', ';' });
        string clausePrefix = commaIdx >= 0 ? before[(commaIdx + 1)..] : before;
        if (clausePrefix.Contains("每拥有", StringComparison.Ordinal)
            || clausePrefix.Contains("每有", StringComparison.Ordinal)
            || clausePrefix.Contains("等同于", StringComparison.Ordinal)
            || clausePrefix.Contains("召唤物", StringComparison.Ordinal)
            || clausePrefix.Contains("魔灵", StringComparison.Ordinal))
        {
            return true;
        }

        // 条件跨逗号时（如「每拥有 +1 哨卫数量上限，+1 纠缠数量上限」），前半句以「每」开头也视为条件句
        int firstLineEnd = before.IndexOfAny(new[] { '。', '\n' });
        string sentence = firstLineEnd >= 0 ? before[..firstLineEnd] : before;
        return sentence.TrimStart().StartsWith("每", StringComparison.Ordinal);
    }

    private static StatAffixContribution MakeContribution(
        BuildAffixGroup group, BuildAffixLine line, double value, int multiplier, string? customLabel = null)
        => new(
            group.SourceTab, group.ItemTitle, group.SourceBadge, line.SlotLabel, line.TierBadge,
            line.Name, line.Text, StatAffixContributionKind.Flat, value, Math.Max(1, multiplier), CustomLabel: customLabel);

    private static int PointsMultiplier(string? tierBadge)
    {
        if (string.IsNullOrEmpty(tierBadge)) return 1;
        Match match = TalentPointsBadgePattern.Match(tierBadge);
        if (match.Success && int.TryParse(match.Groups["pts"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int points) && points > 0)
        {
            return points;
        }

        return 1;
    }
}
