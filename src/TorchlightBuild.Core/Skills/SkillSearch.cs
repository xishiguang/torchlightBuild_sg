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
    /// 「华贵 / 崇高」类型标签（由辅助类型推导，非技能原生标签）固定排在最前；
    /// 其余为原生标签（排除「主动 / 辅助 / 被动」类型标签）。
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

        List<SkillTagCount> tags = new();
        AddTypeTag(tags, list, SkillRules.MagnificentTag, skill => skill.IsMagnificentSupport);
        AddTypeTag(tags, list, SkillRules.NobleTag, skill => skill.IsNobleSupport);
        tags.AddRange(list
            .SelectMany(skill => skill.Tags)
            .Where(tag => !kindTags.Contains(tag))
            .GroupBy(tag => tag, StringComparer.Ordinal)
            .Select(group => new SkillTagCount(group.Key, group.Count()))
            .OrderByDescending(item => item.Count)
            .ThenBy(item => item.Tag, StringComparer.Ordinal));
        return tags;
    }

    private static void AddTypeTag(List<SkillTagCount> tags, IReadOnlyList<Skill> skills, string tag, Func<Skill, bool> predicate)
    {
        int count = 0;
        foreach (Skill skill in skills)
        {
            if (predicate(skill))
            {
                count++;
            }
        }

        if (count > 0)
        {
            tags.Add(new SkillTagCount(tag, count));
        }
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
