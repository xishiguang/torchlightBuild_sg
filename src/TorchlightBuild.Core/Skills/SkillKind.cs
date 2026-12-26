namespace TorchlightBuild.Core.Skills;

/// <summary>技能大类：主动 / 辅助 / 被动（分别对应 tlidb 的 Active_Skill / Support_Skill / Passive_Skill 页面）。</summary>
public enum SkillKind
{
    /// <summary>主动技能（技能等级 1 ~ 20）。</summary>
    Active,

    /// <summary>辅助技能（技能等级 1 ~ 40）。</summary>
    Support,

    /// <summary>被动技能（技能等级 1 ~ 40）。</summary>
    Passive,
}

/// <summary>技能库规则（与 AGENTS.md 第 11 节一致）。</summary>
public static class SkillRules
{
    /// <summary>主动技能收录等级上限（1 ~ 20；页面上 21 ~ 40 级为 20 级重复值，不收录）。</summary>
    public const int ActiveMaxLevel = 20;

    /// <summary>辅助技能收录等级上限（1 ~ 40）。</summary>
    public const int SupportMaxLevel = 40;

    /// <summary>被动技能收录等级上限（1 ~ 40）。</summary>
    public const int PassiveMaxLevel = 40;

    /// <summary>主动技能标签（每个主动技能都带此标签）。</summary>
    public const string ActiveTag = "主动";

    /// <summary>辅助技能标签（每个辅助技能都带此标签）。</summary>
    public const string SupportTag = "辅助";

    /// <summary>被动技能标签（每个被动技能都带此标签）。</summary>
    public const string PassiveTag = "被动";

    /// <summary>某类技能的收录等级上限：主动 20，辅助 / 被动 40。</summary>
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
