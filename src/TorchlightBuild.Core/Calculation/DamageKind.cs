namespace TorchlightBuild.Core.Calculation;

/// <summary>点伤类型：三类点伤的基础来源与结算方式不同，见 <see cref="DamageCalculator"/>。</summary>
public enum DamageKind
{
    /// <summary>攻击：基础点伤来自武器，基础暴击值来自武器，基础攻速来自武器。</summary>
    Attack,

    /// <summary>法术：基础点伤来自技能，基础暴击值来自技能（默认 500），基础施法速度来自技能。</summary>
    Spell,

    /// <summary>持续点伤：基础值为每秒伤害；不暴击，也不按攻击 / 施法速度结算。</summary>
    DamageOverTime,
}

/// <summary>点伤类型的显示名。</summary>
public static class DamageKindExtensions
{
    public static string DisplayName(this DamageKind kind) => kind switch
    {
        DamageKind.Attack => "攻击",
        DamageKind.Spell => "法术",
        DamageKind.DamageOverTime => "持续点伤",
        _ => kind.ToString(),
    };
}
