namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 魔灵技能模式（2027-01-01 需求）：普通 / 强化 / 终极，分别对应魔灵数据中的
/// 「基础技能」「强化技能」「终极技能」三类召唤物技能。
/// 仅魔灵（带「魔灵」标签的召唤物）拥有该模式；智械召唤物固定按普通技能结算。
/// </summary>
public enum MagusSkillMode
{
    /// <summary>普通技能（MinionSkills 中带「基础技能」标签的技能，缺失时回退第一项）。</summary>
    Normal = 0,

    /// <summary>强化技能（MinionSkills 中带「强化技能」标签的技能）。</summary>
    Enhanced = 1,

    /// <summary>终极技能（MinionSkills 中带「终极技能」标签的技能）。</summary>
    Ultimate = 2,
}

/// <summary>魔灵技能模式的显示名与标签映射。</summary>
public static class MagusSkillModeRules
{
    public static string DisplayName(MagusSkillMode mode) => mode switch
    {
        MagusSkillMode.Enhanced => "强化",
        MagusSkillMode.Ultimate => "终极",
        _ => "普通",
    };

    public static string SkillTag(MagusSkillMode mode) => mode switch
    {
        MagusSkillMode.Enhanced => "强化技能",
        MagusSkillMode.Ultimate => "终极技能",
        _ => "基础技能",
    };
}
