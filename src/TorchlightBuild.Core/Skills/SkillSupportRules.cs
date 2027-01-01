namespace TorchlightBuild.Core.Skills;

/// <summary>
/// 技能页的辅助技能大前提：辅助技能只能连接标签匹配的主动 / 被动技能。
/// <para>
/// 优先使用 TLI 实测的数值标签需求组（<see cref="Skill.SupportNeeds"/> /
/// <see cref="Skill.SupportExcludes"/>）：需求组之间为 OR、组内标签为 AND；
/// 任意排除组全部命中则不可辅助。华贵 / 崇高专属辅助的 needs 是绑定目标技能的唯一标签，
/// 因而只会出现在对应技能下。若数据缺少实测规则，则回退为 tlidb 页面原生标签的
/// 「辅助非类型标签全部包含于目标标签」判断。
/// </para>
/// </summary>
public static class SkillSupportRules
{
    /// <summary>目标技能（主动 / 被动）是否可以使用该辅助技能。</summary>
    public static bool CanSupport(Skill target, Skill support)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(support);

        if (target.Kind is not (SkillKind.Active or SkillKind.Passive)
            || support.Kind != SkillKind.Support)
        {
            return false;
        }

        // 华贵 / 崇高专属辅助：名称前缀对应唯一目标技能时，只允许该技能（精密同名版本视为同一技能）。
        if (support.HasBoundSkill)
        {
            if (string.Equals(target.Id, support.BoundSkillId, StringComparison.Ordinal))
            {
                return true;
            }

            Skill? bound = SkillDatabase.Default.Find(support.BoundSkillId);
            return bound is not null && SkillNameRules.AreSameSkill(target, bound);
        }

        if (support.SupportNeeds.Count > 0 && target.GameTags.Count > 0)
        {
            if (!support.SupportNeeds.Any(group => Matches(target, group)))
            {
                return false;
            }

            if (support.SupportExcludes.Any(group => Matches(target, group)))
            {
                return false;
            }

            return true;
        }

        // 数据缺失时的可读回退：辅助的页面原生标签（去掉类型标签）全部出现在目标标签中。
        List<string> requiredTags = support.Tags
            .Where(tag => !IsKindTag(tag))
            .ToList();
        return requiredTags.Count == 0 || requiredTags.All(target.HasTag);
    }

    private static bool Matches(Skill target, IReadOnlyList<int> group)
        => group.Count > 0 && group.All(tag => target.GameTags.Contains(tag));

    private static bool IsKindTag(string tag)
        => string.Equals(tag, SkillRules.ActiveTag, StringComparison.Ordinal)
            || string.Equals(tag, SkillRules.SupportTag, StringComparison.Ordinal)
            || string.Equals(tag, SkillRules.PassiveTag, StringComparison.Ordinal);
}
