using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Calculation;

/// <summary>一条被动技能栏快照（供魔力封印保留计算）。<paramref name="Row"/> 为被动技能栏行号（0 基，用于匹配「前两个 / 后两个 / 所有被动技能栏被 N 级 XX 辅助」词缀）；<paramref name="SupportTiers"/> 为专属辅助（华贵 / 崇高）所选 Tier 档位（SkillId → Tier）。<paramref name="IsActiveSlot"/> 为 true 表示该条来自主动技能槽（2027-01-02 博闻强识：主动槽可装备贯注被动），此时不参与指向被动技能栏的词缀授予辅助。</summary>
public sealed record PassiveSkillReservationInput(
    string SkillId,
    int Level,
    IReadOnlyList<(string SupportId, int Level)> Supports,
    int Row = -1,
    IReadOnlyDictionary<string, int>? SupportTiers = null,
    IReadOnlyDictionary<string, IReadOnlyList<double>>? SupportRolls = null,
    bool IsActiveSlot = false);

/// <summary>魔力封印 / 生命封印保留结果。</summary>
public sealed record ManaSealResult(
    double ReservedMana,
    double ReservedLife,
    IReadOnlyList<StatAffixContribution> Contributions)
{
    public static ManaSealResult Empty { get; } = new(0, 0, Array.Empty<StatAffixContribution>());
}

/// <summary>
/// 魔力封印保留计算（2026-12-31 需求，2027-01-01 修正封印转化）：
/// 最终保留 = 技能固定保留 / (1 + 魔力封印补偿% ÷ 100) / Π(1 + 额外魔力封印补偿% ÷ 100)；
/// 默认保留魔力；辅助技能「封印转化 / 精密 封印转化」将魔力封印替代为生命封印（按最大生命结算保留），
/// 其「被辅助技能额外 -X% 魔力封印补偿」作为额外补偿乘区一并计入（负值即放大封印比例）。
/// 核心天赋「独辟蹊径」生效时，带魔力保留的技能每有一个有效辅助技能，保留 ×0.95（按条数叠乘）。
/// 技能名匹配统一走 <see cref="SkillNameRules"/>：精密同名被动技能与非精密版本适用同一套专属词条。
/// </summary>
public static class ManaSealCalculator
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);
    private static readonly Regex CompensationRegex = new(
        @"(?<extra>额外\s*)?(?:(?<outer>[+-])\s*)?" + AffixStatCalculator.NumAlternation +
        @"\s*%\s*(?<label>[\u4e00-\u9fff]{0,10})魔力封印补偿",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    // 兼容两种语序：「被辅助技能额外 -65.25% 魔力封印补偿」（封印转化 / 精密 封印转化）与「被辅助技能 +10% 额外魔力封印补偿」
    private static readonly Regex SupportCompRegex = new(
        @"被辅助技能\s*(?<extraBefore>额外\s*)?(?:(?<outer>[+-])\s*)?" + AffixStatCalculator.NumAlternation +
        @"\s*%\s*(?<extraAfter>额外\s*)?魔力封印补偿",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    public static ManaSealResult Calculate(
        BuildAffixList list,
        IReadOnlyList<PassiveSkillReservationInput>? passives,
        double maxMana,
        double maxLife,
        BlessingSnapshot? blessings = null,
        HeroTraitEffects? traitEffects = null)
    {
        if (passives is null || passives.Count == 0) return ManaSealResult.Empty;
        var contributions = new List<StatAffixContribution>();
        double reservedMana = 0;
        double reservedLife = 0;
        AffixStatCalculator.SegmentItem[] segments = AffixStatCalculator.MaterializeSegments(list, blessings, traitEffects);
        // 词缀授予辅助（如「所有被动技能栏被 30 级的精密 节流辅助」）：与技能页该被动栏辅助合并（同名取等级高者）。
        IReadOnlyList<GrantedSupportGrant> grants = GrantedSupportAffixResolver.Resolve(list);

        for (int passiveIndex = 0; passiveIndex < passives.Count; passiveIndex++)
        {
            PassiveSkillReservationInput input = passives[passiveIndex];
            int passiveRow = input.Row >= 0 ? input.Row : passiveIndex;
            Skill? skill = SkillDatabase.Default.Find(input.SkillId);
            if (skill is null || skill.Kind != SkillKind.Passive) continue;
            double fixedPct = ParsePercentStat(skill.Stat("魔力封印"));
            if (fixedPct <= 0) continue;

            double compNormal = 0;
            double compExtraFactor = 1.0;
            void AddComp(double value, bool isExtra)
            {
                // 额外乘区 = Π(1 + 额外补偿% ÷ 100)；负值（如封印转化的额外 -65.25%）会缩小分母从而放大封印比例
                if (isExtra) compExtraFactor *= Math.Max(0, 1 + value / 100.0);
                else compNormal += value;
            }

            // 词缀列表补偿：通用 + 只对特定技能名 / 标签生效的补偿
            foreach (AffixStatCalculator.SegmentItem item in segments)
            {
                if (!item.Segment.Contains("魔力封印补偿", StringComparison.Ordinal)) continue;
                foreach (Match m in CompensationRegex.Matches(item.Segment))
                {
                    string rawNum = m.Groups["hi"].Success ? m.Groups["hi"].Value : m.Groups["num"].Value;
                    if (!double.TryParse(rawNum, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || value == 0) continue;
                    if (m.Groups["outer"].Value == "-" && value > 0) value = -value;
                    string label = m.Groups["label"].Value;
                    if (label.Length == 0)
                    {
                        string subject = item.Segment;
                        if (subject.Contains("魔灵", StringComparison.Ordinal)) label = "魔灵";
                        else if (subject.Contains("贯注", StringComparison.Ordinal)) label = "贯注";
                        else if (subject.Contains("光环", StringComparison.Ordinal)) label = "光环";
                    }
                    if (label.Length > 0)
                    {
                        // 精密同名规则：精密被动技能按去掉「精密 」前缀的基础名匹配专属补偿词条
                        bool matches = SkillNameRules.LabelReferencesSkill(label, skill)
                            || skill.Tags.Any(t => label.Contains(t, StringComparison.Ordinal))
                            || (label.Contains("魔灵", StringComparison.Ordinal) && (skill.Id.EndsWith("_Magus", StringComparison.Ordinal) || skill.Tags.Contains("魔灵")));
                        if (!matches)
                        {
                            // 常见命名：坚固 / 灵敏 / 能量壁垒 等按技能名匹配；其余未知标签保守不计入
                            if (!label.StartsWith("光环", StringComparison.Ordinal)
                                && !label.StartsWith("贯注", StringComparison.Ordinal)
                                && !label.StartsWith("魔灵", StringComparison.Ordinal))
                            {
                                continue;
                            }
                        }
                    }
                    bool isExtra = m.Groups["extra"].Success || AffixStatCalculator.IsExtraMatch(item.Segment, m);
                    AddComp(value * item.Mult * item.StackScale, isExtra);
                    contributions.Add(AffixStatCalculator.CreateContribution(item,
                        isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value));
                }
            }

            // 辅助技能补偿与封印转化（技能页该被动栏辅助 ∪ 词缀授予辅助，同名取等级高者；轮换授予按覆盖率折算）
            bool convertToLife = false;
            var pageSupports = new List<(Skill Support, int Level)>();
            if (input.Supports is { Count: > 0 })
            {
                foreach ((string supportId, int supportLevel) in input.Supports)
                {
                    if (SkillDatabase.Default.Find(supportId) is { } pageSupport)
                    {
                        pageSupports.Add((pageSupport, supportLevel));
                    }
                }
            }

            // 主动技能槽中的贯注被动不参与指向被动技能栏的词缀授予辅助（仅使用该主动行自身辅助）
            IReadOnlyList<EffectiveSupport> effectiveSupports =
                EffectiveSupportResolver.ResolveForPassiveRow(pageSupports, input.IsActiveSlot ? null : grants, passiveRow, input.SupportTiers, input.SupportRolls);
            foreach (EffectiveSupport entry in effectiveSupports)
            {
                Skill support = entry.Support;
                int supportLevel = Math.Max(1, entry.Level);
                double coverage = entry.EffectiveCoverage;
                // 专属辅助（华贵 / 崇高）：按所选 Tier 档位与 roll 比例拼接效果文本（普通辅助等同 TextAt）
                string text = support.EffectTextAt(supportLevel, entry.Tier, entry.RollRatios);
                string badge = support.HasTierTexts ? $"{entry.LevelBadge} · Tier {entry.Tier}" : entry.LevelBadge;
                if (text.Contains("魔力封印被替代为生命封印", StringComparison.Ordinal)
                    || text.Contains("替代为生命封印", StringComparison.Ordinal))
                {
                    convertToLife = true;
                }

                foreach (string rawLine in text.Split('\n'))
                {
                    Match m = SupportCompRegex.Match(rawLine.Trim());
                    if (!m.Success) continue;
                    double value = ParseMatchValue(m);
                    if (value == 0) continue;
                    value *= coverage;
                    if (value == 0) continue;
                    bool isExtra = m.Groups["extraBefore"].Success || m.Groups["extraAfter"].Success;
                    AddComp(value, isExtra);
                    contributions.Add(new StatAffixContribution(
                        "技能", entry.DisplayTitle, "辅助", "辅助效果", badge,
                        support.Name, rawLine.Trim(),
                        isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent,
                        value, 1, "魔力封印补偿"));
                }
            }

            double finalPct = fixedPct / Math.Max(0.0001, 1 + compNormal / 100.0) / Math.Max(0.0001, compExtraFactor);
            if (finalPct < 0) finalPct = 0;

            // 核心天赋「独辟蹊径」（巫妖 Lich · c-24-2）：带魔力保留的技能每有一个有效辅助技能，
            // 魔力保留 ×0.95（按有效辅助条数叠乘，含词缀授予辅助，同名取等级高者）。
            if (CoreTalentRules.HasCoreTalent(
                    list, CoreTalentRules.UniquePathCoreTalentName, CoreTalentRules.UniquePathManaMultiplierText)
                && effectiveSupports.Count > 0)
            {
                int supportCount = effectiveSupports.Count;
                double uniquePathFactor = Math.Pow(CoreTalentRules.UniquePathSupportManaMultiplier, supportCount);
                finalPct *= uniquePathFactor;
                contributions.Add(new StatAffixContribution(
                    "天赋", CoreTalentRules.UniquePathCoreTalentName, "核心天赋",
                    "魔力保留", "辅助技能魔力倍率",
                    CoreTalentRules.UniquePathCoreTalentName,
                    $"{supportCount} 个有效辅助技能：魔力保留 ×{CoreTalentRules.UniquePathSupportManaMultiplier:0.##}^{supportCount} = ×{uniquePathFactor:0.####}",
                    StatAffixContributionKind.Percent, (uniquePathFactor - 1.0) * 100.0, 1,
                    "独辟蹊径魔力保留倍率"));
            }

            double reserved = (convertToLife ? maxLife : maxMana) * finalPct / 100.0;
            if (convertToLife) reservedLife += reserved; else reservedMana += reserved;

            contributions.Add(new StatAffixContribution(
                "技能", skill.Name, "被动技能", "魔力封印",
                convertToLife ? "生命封印" : "魔力封印",
                skill.Name,
                $"{skill.Name} 固定保留 {fixedPct:0.##}% → 补偿后 {finalPct:0.##}%{(convertToLife ? "（已由魔力封印转换为生命封印，按最大生命结算）" : string.Empty)}",
                StatAffixContributionKind.Percent, finalPct, 1, convertToLife ? "生命封印保留" : "魔力封印保留"));
        }

        return new ManaSealResult(reservedMana, reservedLife, contributions);
    }

    private static double ParsePercentStat(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return 0;
        string s = text.Trim().TrimEnd('%');
        return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? Math.Max(0, v) : 0;
    }

    private static double ParseMatchValue(Match m)
    {
        string raw = m.Groups["hi"].Success ? m.Groups["hi"].Value : m.Groups["num"].Value;
        if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double v)) return 0;
        if (m.Groups["outer"].Value == "-" && v > 0) v = -v;
        return v;
    }
}
