using TorchlightBuild.Core.Heroes;

namespace TorchlightBuild.Core.Skills;

/// <summary>枪1（荣光游侠）特殊弹药辅助槽类型。</summary>
public enum RangerSpecialAmmoSlotKind
{
    /// <summary>只能放普通辅助（弹药专家 600011 的 +2 特殊弹药槽位）。</summary>
    NormalOnly,

    /// <summary>可放普通辅助，也可放投射物专属华贵 / 崇高辅助（有备无患 600032 的 +1 特殊弹药槽位）。</summary>
    SpecialAllowed,
}

/// <summary>
/// 枪1（圣枪 卡里诺 · 荣光游侠）英雄特性提供的特殊弹药辅助槽规则。
/// <para>
/// 特性 600011「弹药专家」提供 2 个只能放普通辅助的特殊弹药槽位；
/// 特性 600032「有备无患」提供 1 个额外允许安装投射物专属华贵 / 崇高辅助的特殊弹药槽位。
/// 两类槽位都只能放「可以辅助某一个投射物技能」的辅助技能（候选库与技能页不同）。
/// </para>
/// </summary>
public static class RangerSpecialAmmoSupportRules
{
    public const string HeroId = "Ranger_of_Glory";

    /// <summary>弹药专家：+2 特殊弹药槽位（仅普通辅助）。</summary>
    public const string NormalSlotsTraitId = "600011";

    /// <summary>有备无患：+1 特殊弹药槽位，允许安装投射物专属华贵和崇高辅助技能。</summary>
    public const string SpecialAllowedTraitId = "600032";

    /// <summary>投射物技能标签。</summary>
    public const string ProjectileTag = "投射物";

    public const int NormalSlotCount = 2;
    public const int SpecialAllowedSlotCount = 1;
    public const int TotalSlotCount = NormalSlotCount + SpecialAllowedSlotCount;
    public const int SpecialAllowedSlotIndex = NormalSlotCount;

    /// <summary>特殊弹药槽的显示名称（1 起）。</summary>
    public static string SlotTitle(int slot)
        => slot == SpecialAllowedSlotIndex
            ? "特殊弹药槽 3（可装投射物专属华贵 / 崇高）"
            : $"特殊弹药槽 {slot + 1}（仅普通辅助）";

    public static RangerSpecialAmmoSlotKind KindOf(int slot)
        => slot is >= 0 and < NormalSlotCount ? RangerSpecialAmmoSlotKind.NormalOnly
            : RangerSpecialAmmoSlotKind.SpecialAllowed;

    /// <summary>特性是否已激活（枪1 且该特性等级 &gt; 0）。</summary>
    public static bool IsTraitActive(HeroTraitSnapshot? traits, string traitId)
        => traits is not null && traits.IsRangerOfGlory && traits.HasActiveTrait(traitId);

    /// <summary>该槽位对应的特性是否已激活。</summary>
    public static bool IsSlotActive(HeroTraitSnapshot? traits, int slot)
        => slot is >= 0 and < TotalSlotCount
            && IsTraitActive(traits, slot < NormalSlotCount ? NormalSlotsTraitId : SpecialAllowedTraitId);

    /// <summary>该辅助是否可以辅助技能库中的某一个投射物技能。</summary>
    public static bool CanSupportSomeProjectileSkill(Skill support, SkillDatabase? database = null)
    {
        ArgumentNullException.ThrowIfNull(support);
        if (support.Kind != SkillKind.Support)
        {
            return false;
        }

        SkillDatabase db = database ?? SkillDatabase.Default;
        return db.ActiveSkills.Any(skill => skill.HasTag(ProjectileTag) && SkillSupportRules.CanSupport(skill, support));
    }

    /// <summary>该辅助能否放入指定特殊弹药槽。</summary>
    public static bool IsEligible(int slot, Skill support, SkillDatabase? database = null)
    {
        if (slot is < 0 or >= TotalSlotCount || support.Kind != SkillKind.Support)
        {
            return false;
        }

        if (KindOf(slot) == RangerSpecialAmmoSlotKind.NormalOnly && support.IsSpecialSupport)
        {
            return false;
        }

        return CanSupportSomeProjectileSkill(support, database);
    }

    /// <summary>指定特殊弹药槽的可选辅助候选库（与技能页不同：只保留可辅助任一投射物技能的辅助）。</summary>
    public static IReadOnlyList<Skill> CandidatesFor(int slot, SkillDatabase? database = null)
    {
        SkillDatabase db = database ?? SkillDatabase.Default;
        // 仅遍历投射物技能集合一次，避免对全部辅助逐条重复扫描主动技能
        IReadOnlyList<Skill> projectileSkills = db.ActiveSkills
            .Where(skill => skill.HasTag(ProjectileTag))
            .ToList();
        var eligible = new List<Skill>();
        foreach (Skill support in db.SupportSkills)
        {
            if (KindOf(slot) == RangerSpecialAmmoSlotKind.NormalOnly && support.IsSpecialSupport)
            {
                continue;
            }

            if (projectileSkills.Any(skill => SkillSupportRules.CanSupport(skill, support)))
            {
                eligible.Add(support);
            }
        }

        return eligible;
    }

    /// <summary>该槽位对应的特性提示文本（用于特性详情中的插槽区标题）。</summary>
    public static string SlotSectionHint(int slot)
        => slot == SpecialAllowedSlotIndex
            ? "可放普通辅助或投射物专属华贵 / 崇高辅助；均须能辅助某一个投射物技能。需激活「有备无患」后生效。"
            : "仅可放普通辅助，且须能辅助某一个投射物技能。需激活「弹药专家」后生效。";

    /// <summary>按已激活的英雄特性返回可用的特殊弹药槽序号（0、1 来自弹药专家，2 来自有备无患）。</summary>
    public static IReadOnlyList<int> ActiveSlotIndices(HeroTraitSnapshot? traits)
    {
        var slots = new List<int>(TotalSlotCount);
        if (IsTraitActive(traits, NormalSlotsTraitId))
        {
            for (int slot = 0; slot < NormalSlotCount; slot++)
            {
                slots.Add(slot);
            }
        }

        if (IsTraitActive(traits, SpecialAllowedTraitId))
        {
            slots.Add(SpecialAllowedSlotIndex);
        }

        return slots;
    }
}

/// <summary>枪1 特殊弹药槽的不可变快照（供后台计算线程使用，不持有可变 Loadout）。</summary>
public sealed record RangerSpecialAmmoSupportSnapshot(
    string? SkillId,
    int Level,
    int Tier = 0,
    IReadOnlyList<double>? Rolls = null)
{
    /// <summary>从技能装配中采集 3 个特殊弹药槽的当前配置。</summary>
    public static IReadOnlyList<RangerSpecialAmmoSupportSnapshot?> Capture(SkillLoadout skills)
    {
        ArgumentNullException.ThrowIfNull(skills);
        var result = new RangerSpecialAmmoSupportSnapshot?[RangerSpecialAmmoSupportRules.TotalSlotCount];
        for (int slot = 0; slot < result.Length; slot++)
        {
            string? id = skills.GetRangerAmmoSupport(slot);
            if (id is null)
            {
                continue;
            }

            IReadOnlyList<double> rolls = skills.GetRangerAmmoSupportRolls(slot);
            result[slot] = new RangerSpecialAmmoSupportSnapshot(
                id,
                skills.GetRangerAmmoSupportLevel(slot),
                skills.GetRangerAmmoSupportTier(slot),
                rolls.Count > 0 ? rolls.ToArray() : null);
        }

        return result;
    }
}
