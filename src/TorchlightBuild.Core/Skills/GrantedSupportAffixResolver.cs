using System.Text.RegularExpressions;
using TorchlightBuild.Core.Equipment;
using TorchlightBuild.Core.Items;

namespace TorchlightBuild.Core.Skills;

/// <summary>授予辅助的作用目标类型。</summary>
public enum GrantedSupportTargetKind
{
    /// <summary>核心技能：技能页主动第 1 行（核心槽）。</summary>
    CoreActive,

    /// <summary>带指定标签的主动技能（破击技能 / 战吼技能），按技能 <c>tags</c> 匹配。</summary>
    ActiveSkillTag,

    /// <summary>指定编号的被动技能栏（0 基）：前两个 0/1、后两个 2/3、所有被动 0~3。</summary>
    PassiveRows,
}

/// <summary>
/// 一条「XX 技能被 N 级 YY 辅助」词缀解析结果：目标范围、条件、辅助与覆盖率。
/// <paramref name="Coverage"/> 为期望覆盖率（普通词缀 1.0；「间隔 N 秒轮流获得」每组 = 1 / 组数）。
/// </summary>
public sealed record GrantedSupportGrant(
    Skill Support,
    int Level,
    GrantedSupportTargetKind TargetKind,
    string? RequiredTag,
    IReadOnlyList<int> PassiveRows,
    double Coverage,
    bool RequiresSingleRing,
    string SourceText);

/// <summary>
/// 「核心 / 主动（破击、战吼）/ 被动技能被 N 级 XX 辅助」词缀解析（R11 / T-12）。
/// <para>
/// 支持形态：<c>核心技能被 10 级的速决辅助</c>、<c>破击技能被 (30-35) 级快速回气辅助</c>、
/// <c>战吼技能被 (16-20) 级角斗怒吼辅助</c>、<c>前两个 / 后两个 / 所有被动技能栏被 (31-40) 级的精密 节流辅助</c>、
/// <c>A 和 B</c> 两个辅助并列、区间取上限、
/// 条件型 <c>如果只装备了一个戒指，则核心技能被 (8-10) 级附加火焰伤害辅助</c>（戒指1 / 戒指2 槽恰好 1 件装备时生效）、
/// 轮换型 <c>间隔 10 秒，轮流获得以下效果：…；…</c>（每组覆盖率 = 1 / 组数，数值按覆盖率折算）。
/// 「每隔 0.6 秒，触发一次核心主动技能」不属于授予辅助，不解析。
/// 高塔序列（<c>TowerSequenceAffixDatabase</c>）当前不进入 <see cref="BuildAffixList"/>，故其词缀不在此解析范围。
/// </para>
/// </summary>
public static class GrantedSupportAffixResolver
{
    private const string LevelPattern =
        @"(?:\(\s*(?<lo>\d+)\s*[-~–—]\s*(?<hi>\d+)\s*\)|(?<num>\d+))";

    private static readonly Regex GrantRegex = new(
        @"(?<target>核心技能|破击技能|战吼技能|前两个被动技能栏|后两个被动技能栏|所有被动技能栏)\s*被\s*"
            + LevelPattern
            + @"\s*级\s*(?:的)?\s*(?<names>[\u4e00-\u9fffA-Za-z0-9 ]+?)\s*辅助",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    private const string RotationKeyword = "轮流获得以下效果";
    private const string SingleRingKeyword = "如果只装备了一个戒指";
    private const string EquipmentSourceTab = "装备";
    private const string SkillSourceTab = "技能";
    private static readonly Regex RingBadgeRegex = new(@"^戒指[12]$", RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    /// <summary>
    /// 从词缀列表（装备 / 传奇 / 追忆 / 天赋 / 特性等，跳过「技能」页签）解析授予辅助；
    /// 条件型词缀按列表中的戒指装备枚数判定（戒指1 / 戒指2 槽恰好 1 件时生效）。
    /// </summary>
    public static IReadOnlyList<GrantedSupportGrant> Resolve(BuildAffixList list)
    {
        ArgumentNullException.ThrowIfNull(list);
        int ringCount = CountOccupiedRingSlots(list);
        var texts = new List<string>();
        foreach (BuildAffixGroup group in list.Groups)
        {
            if (group.SourceTab == SkillSourceTab)
            {
                continue;
            }

            // 英雄特性分组的词条行 IncludeInCalculation 恒为 false（由特性专项解析器处理），
            // 但其中「核心技能被 10 级 XX 辅助」等授予辅助文本仍需纳入解析（如猫1 嬉戏）。
            bool isTraitGroup = BuildAffixListBuilder.IsHeroTraitGroup(group);
            foreach (BuildAffixLine line in group.Lines)
            {
                if (line.IsEmpty || string.IsNullOrWhiteSpace(line.EffectiveCalculationText))
                {
                    continue;
                }

                if (!isTraitGroup && !line.IncludeInCalculation)
                {
                    continue;
                }

                texts.Add(line.EffectiveCalculationText);
            }
        }

        return ResolveTexts(texts, singleRingEquipped: ringCount == 1, ignoreRingCondition: false);
    }

    /// <summary>
    /// 从任意文本行解析授予辅助。<paramref name="ignoreRingCondition"/> 为 true 时忽略「如果只装备了一个戒指」条件
    /// （仅供无装备上下文的历史直接调用路径使用）。
    /// </summary>
    public static IReadOnlyList<GrantedSupportGrant> ResolveTexts(
        IEnumerable<string> texts, bool singleRingEquipped = false, bool ignoreRingCondition = false)
    {
        ArgumentNullException.ThrowIfNull(texts);
        var results = new List<GrantedSupportGrant>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string text in texts)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                continue;
            }

            foreach ((string rawGrantText, double coverage, bool requiresSingleRing) in ExpandText(text))
            {
                if (requiresSingleRing && !ignoreRingCondition && !singleRingEquipped)
                {
                    continue;
                }

                ParseSection(rawGrantText, text, coverage, requiresSingleRing, results, seen);
            }
        }

        return results;
    }

    private static IEnumerable<(string GrantText, double Coverage, bool RequiresSingleRing)> ExpandText(string text)
    {
        bool requiresSingleRing = text.Contains(SingleRingKeyword, StringComparison.Ordinal);
        int rotationIndex = text.IndexOf(RotationKeyword, StringComparison.Ordinal);
        if (rotationIndex < 0)
        {
            yield return (text, 1.0, requiresSingleRing);
            yield break;
        }

        int colon = text.IndexOfAny(new[] { '：', ':' }, rotationIndex);
        if (colon < 0)
        {
            yield break;
        }

        string payload = text[(colon + 1)..];
        string[] sections = payload.Split(new[] { '；', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (sections.Length == 0)
        {
            yield break;
        }

        double coverage = 1.0 / sections.Length;
        foreach (string section in sections)
        {
            yield return (section, coverage, requiresSingleRing);
        }
    }

    private static void ParseSection(
        string section,
        string sourceText,
        double coverage,
        bool requiresSingleRing,
        List<GrantedSupportGrant> results,
        HashSet<string> seen)
    {
        foreach (Match match in GrantRegex.Matches(section))
        {
            (GrantedSupportTargetKind kind, string? tag, IReadOnlyList<int> rows) = ParseTarget(match.Groups["target"].Value);
            if (!TryReadLevel(match, out int level))
            {
                continue;
            }

            string names = match.Groups["names"].Value.Trim();
            IReadOnlyList<Skill> supports = ResolveSupports(names);
            foreach (Skill support in supports)
            {
                string key = string.Join('|',
                    support.Id,
                    level.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    kind.ToString(),
                    tag ?? string.Empty,
                    string.Join(',', rows),
                    coverage.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture),
                    requiresSingleRing ? "ring" : string.Empty);
                if (!seen.Add(key))
                {
                    continue;
                }

                results.Add(new GrantedSupportGrant(
                    support, level, kind, tag, rows, coverage, requiresSingleRing, sourceText));
            }
        }
    }

    private static bool TryReadLevel(Match match, out int level)
    {
        string raw = match.Groups["hi"].Success ? match.Groups["hi"].Value : match.Groups["num"].Value;
        return int.TryParse(raw, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out level) && level > 0;
    }

    private static (GrantedSupportTargetKind Kind, string? Tag, IReadOnlyList<int> Rows) ParseTarget(string target)
    {
        switch (target)
        {
            case "核心技能":
                return (GrantedSupportTargetKind.CoreActive, null, Array.Empty<int>());
            case "破击技能":
                return (GrantedSupportTargetKind.ActiveSkillTag, "破击", Array.Empty<int>());
            case "战吼技能":
                return (GrantedSupportTargetKind.ActiveSkillTag, "战吼", Array.Empty<int>());
            case "前两个被动技能栏":
                return (GrantedSupportTargetKind.PassiveRows, null, new[] { 0, 1 });
            case "后两个被动技能栏":
                return (GrantedSupportTargetKind.PassiveRows, null, new[] { 2, 3 });
            case "所有被动技能栏":
                return (GrantedSupportTargetKind.PassiveRows, null, new[] { 0, 1, 2, 3 });
            default:
                return (GrantedSupportTargetKind.PassiveRows, null, Array.Empty<int>());
        }
    }

    private static IReadOnlyList<Skill> ResolveSupports(string names)
    {
        if (string.IsNullOrWhiteSpace(names))
        {
            return Array.Empty<Skill>();
        }

        // 1) 整体精确匹配（如「速决」「精密 节流」「精密 全神贯注」）
        Skill? exact = FindExactSupport(names);
        if (exact is not null)
        {
            return new[] { exact };
        }

        // 2) 「A 和 B」并列两个辅助（如「致盲和疾风投射」「范围扩大和慢速投射」）
        if (names.Contains('和'))
        {
            string[] parts = names.Split('和', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (parts.Length > 1)
            {
                var resolved = new List<Skill>(parts.Length);
                foreach (string part in parts)
                {
                    Skill? support = FindSupport(part);
                    if (support is not null)
                    {
                        resolved.Add(support);
                    }
                }

                if (resolved.Count > 0)
                {
                    return resolved;
                }
            }
        }

        // 3) 后缀匹配（如「高阶元素冲击」→「元素冲击」）
        Skill? suffix = FindSuffixSupport(names);
        return suffix is null ? Array.Empty<Skill>() : new[] { suffix };
    }

    private static Skill? FindSupport(string name)
        => FindExactSupport(name) ?? FindSuffixSupport(name);

    private static Skill? FindExactSupport(string name)
        => SkillDatabase.Default.SupportSkills.FirstOrDefault(s =>
            string.Equals(s.Name, name, StringComparison.Ordinal));

    private static Skill? FindSuffixSupport(string name)
        => SkillDatabase.Default.SupportSkills.FirstOrDefault(s =>
            name.EndsWith(s.Name, StringComparison.Ordinal));

    /// <summary>当前列表中已装备的戒指枚数（装备页签的戒指1 / 戒指2 槽，含普通戒指与灵戒）。</summary>
    private static int CountOccupiedRingSlots(BuildAffixList list)
    {
        int count = 0;
        foreach (BuildAffixGroup group in list.Groups)
        {
            if (group.SourceTab != EquipmentSourceTab)
            {
                continue;
            }

            bool isRing = group.Category is EquipmentCategory.Ring or EquipmentCategory.SpiritRing
                || RingBadgeRegex.IsMatch(group.SourceBadge ?? string.Empty);
            if (isRing)
            {
                count++;
            }
        }

        return count;
    }
}
