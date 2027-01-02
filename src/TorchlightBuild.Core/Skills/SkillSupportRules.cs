using TorchlightBuild.Core.Talents;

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
    /// <summary>华贵专属辅助的固定辅助技能槽（0 起，游戏内第 3 个辅助技能栏位）。</summary>
    public const int MagnificentSupportSlotIndex = 2;

    /// <summary>崇高专属辅助的固定辅助技能槽（0 起，游戏内第 5 个辅助技能栏位）。</summary>
    public const int NobleSupportSlotIndex = 4;

    /// <summary>华贵专属辅助的辅助技能槽序号（1 起，与界面显示一致）。</summary>
    public const int MagnificentSupportSlotNumber = MagnificentSupportSlotIndex + 1;

    /// <summary>崇高专属辅助的辅助技能槽序号（1 起，与界面显示一致）。</summary>
    public const int NobleSupportSlotNumber = NobleSupportSlotIndex + 1;

    /// <summary>主动伤害技能数值标签（6000200）：贯注被动缺少该标签，匹配法术 / 攻击辅助需求时补齐。</summary>
    private const int ActiveSkillGameTag = 6000200;

    /// <summary>击中 / 伤害数值标签（6001060）：贯注被动（熔火贯注）缺少该标签，匹配法术 / 攻击辅助需求时补齐。</summary>
    private const int HitDamageGameTag = 6001060;

    /// <summary>专属辅助技能要求装配的固定辅助槽序号（0 起）；普通辅助技能为 null（任意槽位）。</summary>
    public static int? RequiredSlotIndex(Skill support)
    {
        ArgumentNullException.ThrowIfNull(support);
        if (support.IsMagnificentSupport) return MagnificentSupportSlotIndex;
        if (support.IsNobleSupport) return NobleSupportSlotIndex;
        return null;
    }

    /// <summary>专属辅助技能要求的游戏内辅助槽序号（1 起，华贵 = 3、崇高 = 5）；普通辅助技能为 null。</summary>
    public static int? RequiredSlotNumber(Skill support) => RequiredSlotIndex(support) is int index ? index + 1 : null;

    /// <summary>该辅助槽是否为专属辅助槽（第 3 槽华贵、第 5 槽崇高）。</summary>
    public static bool IsExclusiveSupportSlot(int slot)
        => slot == MagnificentSupportSlotIndex || slot == NobleSupportSlotIndex;

    /// <summary>
    /// 选择辅助技能时的候选排序：第 3 辅助槽把华贵专属辅助排在最前、第 5 辅助槽把崇高专属辅助排在最前；
    /// 其它槽位或不存在对应专属辅助时保持原有顺序（稳定排序）。
    /// </summary>
    public static IReadOnlyList<Skill> OrderCandidatesForSlot(IEnumerable<Skill> candidates, int slotIndex)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        IReadOnlyList<Skill> list = candidates as IReadOnlyList<Skill> ?? candidates.ToList();
        return slotIndex switch
        {
            MagnificentSupportSlotIndex => list.OrderByDescending(skill => skill.IsMagnificentSupport).ToList(),
            NobleSupportSlotIndex => list.OrderByDescending(skill => skill.IsNobleSupport).ToList(),
            _ => list,
        };
    }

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

        // 贯注技能在被动栏时，辅助技能也可选择法术或攻击技能对应的辅助技能（2027-01-02 用户口径）：
        // 贯注被动已带「法术」(6001100) 或「攻击」(6001090) 与元素标签，但缺少主动技能的
        // 「主动」(6000200) 与「击中 / 伤害」(6001060) 数值标签，按需求组匹配时补齐这两个标签。
        IReadOnlyList<int> effectiveGameTags = TalentUnlockRules.IsFocusSkill(target)
            ? target.GameTags.Concat(new[] { ActiveSkillGameTag, HitDamageGameTag }).Distinct().ToList()
            : target.GameTags;

        if (support.SupportNeeds.Count > 0 && effectiveGameTags.Count > 0)
        {
            if (!support.SupportNeeds.Any(group => Matches(effectiveGameTags, group)))
            {
                return false;
            }

            if (support.SupportExcludes.Any(group => Matches(effectiveGameTags, group)))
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

    /// <summary>
    /// 目标技能是否可以在指定辅助槽装配该辅助技能：除 <see cref="CanSupport"/> 外，
    /// 华贵专属辅助仅限第 3 个辅助技能槽、崇高专属辅助仅限第 5 个辅助技能槽。
    /// </summary>
    public static bool CanEquipInSlot(Skill target, Skill support, int slot)
        => CanSupport(target, support) && (RequiredSlotIndex(support) is not int required || required == slot);

    private static bool Matches(IReadOnlyList<int> gameTags, IReadOnlyList<int> group)
        => group.Count > 0 && group.All(gameTags.Contains);

    private static bool IsKindTag(string tag)
        => string.Equals(tag, SkillRules.ActiveTag, StringComparison.Ordinal)
            || string.Equals(tag, SkillRules.SupportTag, StringComparison.Ordinal)
            || string.Equals(tag, SkillRules.PassiveTag, StringComparison.Ordinal);
}
