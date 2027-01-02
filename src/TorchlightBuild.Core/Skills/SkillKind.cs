namespace TorchlightBuild.Core.Skills;

/// <summary>技能大类：主动 / 辅助 / 被动（分别对应 tlidb 的 Active_Skill / Support_Skill / Passive_Skill 页面）。</summary>
public enum SkillKind
{
    /// <summary>主动技能（技能等级 1 ~ 21，21 级可通过技能页等级下拉选择）。</summary>
    Active,

    /// <summary>辅助技能（技能等级 1 ~ 40）。</summary>
    Support,

    /// <summary>被动技能（技能等级 1 ~ 40）。</summary>
    Passive,
}

/// <summary>辅助技能来源类型：普通 / 华贵（Magnificent）/ 崇高（Noble）；后两者是专属辅助。</summary>
public enum SkillSupportType
{
    Normal,
    Magnificent,
    Noble,

    /// <summary>触媒技能（Activation_Medium_Skill，Tier 0~3 品质档位）。</summary>
    ActivationMedium,
}

/// <summary>技能库规则（与 AGENTS.md 第 11 节一致）。</summary>
public static class SkillRules
{
    /// <summary>主动技能收录与可选等级上限（1 ~ 21；21 级无 damage_effective 栏，22 ~ 40 级不收录）。</summary>
    public const int ActiveMaxLevel = 21;

    /// <summary>辅助技能收录等级上限（1 ~ 40）。</summary>
    public const int SupportMaxLevel = 40;

    /// <summary>专属辅助（华贵 / 崇高）等级下限（Lv.1 ~ Lv.5）。</summary>
    public const int SpecialSupportMinLevel = 1;

    /// <summary>专属辅助（华贵 / 崇高）等级上限；只有 Lv.1 ~ Lv.5，不映射 1 ~ 40 级。</summary>
    public const int SpecialSupportMaxLevel = 5;

    /// <summary>专属辅助（华贵 / 崇高）选择后默认等级（Lv.5，满级）。</summary>
    public const int SpecialSupportDefaultLevel = SpecialSupportMaxLevel;

    /// <summary>专属辅助（华贵 / 崇高）每级使被辅助技能额外 +4% 伤害（Lv.5 = +20%，与页面满级文本一致）。</summary>
    public const int SpecialSupportExtraDamagePerLevel = 4;

    /// <summary>被动技能收录等级上限（1 ~ 40）。</summary>
    public const int PassiveMaxLevel = 40;

    /// <summary>主动技能标签（每个主动技能都带此标签）。</summary>
    public const string ActiveTag = "主动";

    /// <summary>辅助技能标签（每个辅助技能都带此标签）。</summary>
    public const string SupportTag = "辅助";

    /// <summary>被动技能标签（每个被动技能都带此标签）。</summary>
    public const string PassiveTag = "被动";

    /// <summary>华贵专属辅助类型标签（非技能原生标签，由 <see cref="SkillSupportType.Magnificent"/> 推导，用于技能选择弹窗标签栏）。</summary>
    public const string MagnificentTag = "华贵";

    /// <summary>崇高专属辅助类型标签（非技能原生标签，由 <see cref="SkillSupportType.Noble"/> 推导，用于技能选择弹窗标签栏）。</summary>
    public const string NobleTag = "崇高";

    /// <summary>某类技能的收录等级上限：主动 21，辅助 / 被动 40。</summary>
    public static int MaxLevel(SkillKind kind) => kind switch
    {
        SkillKind.Active => ActiveMaxLevel,
        SkillKind.Support => SupportMaxLevel,
        SkillKind.Passive => PassiveMaxLevel,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "未知技能类型。"),
    };

    /// <summary>技能类型对应的标签名：主动 / 辅助 / 被动。</summary>
    public static string TagName(SkillKind kind) => kind switch
    {
        SkillKind.Active => ActiveTag,
        SkillKind.Support => SupportTag,
        SkillKind.Passive => PassiveTag,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "未知技能类型。"),
    };
}
