namespace TorchlightBuild.Core.Skills;

/// <summary>某个原生标签及其在指定技能集合中的技能数量。</summary>
public sealed record SkillTagCount(string Tag, int Count);

/// <summary>
/// 技能选择弹窗的搜索与标签筛选规则：关键词匹配技能名或任意标签（不区分大小写），
/// 标签栏标签采用精确匹配，多个标签与多个关键词之间均为「同时满足」（AND）。
/// </summary>
public static class SkillSearch
{
    /// <summary>
    /// 统计技能集合中的筛选标签，按技能数量从多到少排序，数量相同按标签名排序。
    /// 标签仅来自技能原生标签（排除「主动 / 辅助 / 被动」类型标签）；
    /// 「华贵 / 崇高」不再作为标签筛选条件（专属辅助改为在对应槽位选择时排在候选最前）。
    /// </summary>
    public static IReadOnlyList<SkillTagCount> NativeTagCounts(IEnumerable<Skill> skills)
    {
        ArgumentNullException.ThrowIfNull(skills);
        IReadOnlyList<Skill> list = skills as IReadOnlyList<Skill> ?? skills.ToList();
        var kindTags = new HashSet<string>(StringComparer.Ordinal)
        {
            SkillRules.ActiveTag,
            SkillRules.SupportTag,
            SkillRules.PassiveTag,
        };

        return list
            .SelectMany(skill => skill.Tags)
            .Where(tag => !kindTags.Contains(tag))
            .GroupBy(tag => tag, StringComparer.Ordinal)
            .Select(group => new SkillTagCount(group.Key, group.Count()))
            .OrderByDescending(item => item.Count)
            .ThenBy(item => item.Tag, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>把搜索词按空格（含中文全角空格）拆成关键词列表。</summary>
    public static string[] SplitTerms(string? query)
    {
        return string.IsNullOrWhiteSpace(query)
            ? Array.Empty<string>()
            : query.Split(new[] { ' ', '　', '\t' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    /// <summary>判断技能是否同时满足搜索关键词与已选标签。</summary>
    public static bool Matches(Skill skill, IReadOnlyList<string> terms, IEnumerable<string>? selectedTags = null)
    {
        ArgumentNullException.ThrowIfNull(skill);
        ArgumentNullException.ThrowIfNull(terms);

        foreach (string term in terms)
        {
            bool hit = skill.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                       || skill.Tags.Any(tag => tag.Contains(term, StringComparison.OrdinalIgnoreCase));
            if (!hit)
            {
                return false;
            }
        }

        if (selectedTags is not null)
        {
            foreach (string tag in selectedTags)
            {
                bool hit = tag switch
                {
                    SkillRules.MagnificentTag => skill.IsMagnificentSupport,
                    SkillRules.NobleTag => skill.IsNobleSupport,
                    _ => skill.HasTag(tag),
                };
                if (!hit)
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>便捷重载：直接传入搜索字符串。</summary>
    public static bool Matches(Skill skill, string? query, IEnumerable<string>? selectedTags = null)
        => Matches(skill, SplitTerms(query), selectedTags);
}
