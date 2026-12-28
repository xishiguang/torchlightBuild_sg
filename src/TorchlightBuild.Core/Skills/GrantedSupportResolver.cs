using System.Text.RegularExpressions;
using TorchlightBuild.Core.Heroes;

namespace TorchlightBuild.Core.Skills;

/// <summary>由英雄特性 / 装备等文本“自带 XX 级 XX 辅助”解析出的辅助技能。</summary>
public sealed record GrantedSupport(Skill Support, int Level);

/// <summary>
/// 基础规则：自带辅助（如枪3 / 猫1 特性“核心技能被 N 级的 XX 辅助”、装备打造与传奇装备的“自带 XX 辅助”）
/// 视为已占用同名辅助；玩家再手动连接同名辅助时无效，不重复叠加，只保留自带的那一份。
/// 当前从英雄特性与词缀列表文本解析，后续装备 / 传奇词缀文本走同一入口。
/// </summary>
public static class GrantedSupportResolver
{
    private static readonly Regex GrantRegex = new(
        @"被\s*(?<level>\d+)\s*级的?\s*(?<name>[\u4e00-\u9fffA-Za-z0-9 ]+?)\s*辅助",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    /// <summary>从任意文本行解析自带辅助；同一辅助只保留最高等级。</summary>
    public static IReadOnlyList<GrantedSupport> Resolve(IEnumerable<string> texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        var best = new Dictionary<string, GrantedSupport>(StringComparer.Ordinal);
        foreach (string text in texts)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                continue;
            }

            foreach (Match match in GrantRegex.Matches(text))
            {
                if (!int.TryParse(match.Groups["level"].Value, out int level) || level <= 0)
                {
                    continue;
                }

                string name = match.Groups["name"].Value.Trim();
                Skill? support = SkillDatabase.Default.SupportSkills.FirstOrDefault(s =>
                    string.Equals(s.Name, name, StringComparison.Ordinal));
                if (support is null)
                {
                    support = SkillDatabase.Default.SupportSkills.FirstOrDefault(s =>
                        name.EndsWith(s.Name, StringComparison.Ordinal));
                }

                if (support is null)
                {
                    continue;
                }

                if (!best.TryGetValue(support.Id, out GrantedSupport? current) || level > current.Level)
                {
                    best[support.Id] = new GrantedSupport(support, level);
                }
            }
        }

        return best.Values.OrderBy(x => x.Support.Id, StringComparer.Ordinal).ToList();
    }

    /// <summary>读取当前英雄已激活特性各等级文本中的自带辅助。</summary>
    public static IReadOnlyList<GrantedSupport> ResolveFromHeroTraits(HeroTraitSnapshot? snapshot)
    {
        if (snapshot is null || snapshot.ActiveTraits.Count == 0)
        {
            return Array.Empty<GrantedSupport>();
        }

        var texts = new List<string>();
        foreach (ActiveHeroTrait active in snapshot.ActiveTraits)
        {
            HeroTraitTier? tier = active.Trait.TierAt(active.Rank);
            if (tier is not null)
            {
                texts.AddRange(tier.Lines);
            }
        }

        return Resolve(texts);
    }
}
