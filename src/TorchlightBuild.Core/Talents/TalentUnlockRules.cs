using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Talents;

/// <summary>
/// 天赋解锁机制（核心天赋对技能栏装配规则的放行，2027-01-02 用户口径）：
/// <list type="bullet">
///   <item>钢铁先锋（<c>Steel_Vanguard</c>）核心天赋「博闻强识」（<c>c-24-2</c>，词缀 id <c>talent.Steel_Vanguard.c-24-2</c>）：
///         「额外 +100% 贯注技能伤害 / +50% 贯注技能魔力封印补偿 / 允许在主动技能槽位装备贯注技能」。
///         点出该核心天赋后，主动技能 5 行（含第 1 行「核心技能位」）可装备带「贯注」标签的被动技能
///         （<see cref="IsFocusSkill"/>）；未点出时主动技能槽仍只接受 <see cref="SkillKind.Active"/> 主动技能。</item>
///   <item>判定按「天赋板 id + 核心天赋 id」精确匹配：各天赋板的核心天赋 id 都是 <c>c-24-2</c> 等同名格式，
///         必须同时校验天赋板为 <see cref="BroadKnowledgeBoardId"/>，其他板的 <c>c-24-2</c> 不触发解锁。</item>
///   <item>「额外 +100% 贯注技能伤害」由通用标签伤害解析按所选技能「贯注」标签生效；
///         「+50% 贯注技能魔力封印补偿」由 <c>ManaSealCalculator</c> 按魔力封印技能「贯注」标签生效（无需额外解析）。</item>
/// </list>
/// </summary>
public static class TalentUnlockRules
{
    /// <summary>「博闻强识」所在天赋板 id（钢铁先锋，机械之神侍者）。</summary>
    public const string BroadKnowledgeBoardId = "Steel_Vanguard";

    /// <summary>「博闻强识」核心天赋 id（该板 24 点门槛组第 3 个）。</summary>
    public const string BroadKnowledgeCoreId = "c-24-2";

    /// <summary>核心天赋名。</summary>
    public const string BroadKnowledgeName = "博闻强识";

    /// <summary>天赋词缀库中的词缀 id（<c>talent.{天赋板 id}.{节点 id}</c>）。</summary>
    public const string BroadKnowledgeAffixId = "talent.Steel_Vanguard.c-24-2";

    /// <summary>贯注技能标签。</summary>
    public const string FocusTag = "贯注";

    /// <summary>「博闻强识」的放行机制行原文（talents.json 该核心天赋描述第 3 行）。</summary>
    public const string AllowFocusInActiveSlotsText = "允许在主动技能槽位装备贯注技能";

    /// <summary>是否为贯注技能（被动技能且带「贯注」标签；主动 / 辅助技能不适用）。</summary>
    public static bool IsFocusSkill(Skill? skill)
        => skill is not null && skill.Kind == SkillKind.Passive && skill.HasTag(FocusTag);

    /// <summary>某块天赋板当前是否选中了核心天赋「博闻强识」（同时校验天赋板 id 与核心天赋 id）。</summary>
    public static bool IsBroadKnowledgeSelected(TalentBoardAllocation? allocation)
        => allocation is not null
           && string.Equals(allocation.Board.Id, BroadKnowledgeBoardId, StringComparison.Ordinal)
           && allocation.IsCoreSelected(BroadKnowledgeCoreId);

    /// <summary>任意天赋板槽位当前是否选中了核心天赋「博闻强识」。</summary>
    public static bool IsBroadKnowledgeSelected(TalentLoadout? talents)
    {
        if (talents is null)
        {
            return false;
        }

        for (int slot = 1; slot <= TalentRules.SlotCount; slot++)
        {
            if (IsBroadKnowledgeSelected(talents.GetSlot(slot)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>是否已解锁「主动技能槽位可装备贯注技能」（= 已点出核心天赋「博闻强识」）。</summary>
    public static bool AllowsFocusInActiveSlots(TalentLoadout? talents) => IsBroadKnowledgeSelected(talents);

    /// <summary>
    /// 指定技能能否装入主动技能槽：主动技能恒可；贯注被动技能仅在已解锁「博闻强识」后可；
    /// 其余被动 / 辅助技能不可。
    /// </summary>
    public static bool CanEquipInActiveSlot(Skill? skill, bool focusInActiveSlotsUnlocked)
        => skill is not null
           && (skill.Kind == SkillKind.Active || (focusInActiveSlotsUnlocked && IsFocusSkill(skill)));
}
