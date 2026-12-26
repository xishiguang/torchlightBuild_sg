namespace TorchlightBuild.Core;

/// <summary>一次计算得到的完整结果：生存 + 伤害。</summary>
public sealed record BuildResult(SurvivalResult Survival, DamageResult Damage);

/// <summary>
/// 生存计算结果。所有比率字段均为小数（0.333 表示 33.3%）。
/// </summary>
public sealed record SurvivalResult(
    double MaxLife,
    double MaxEnergyShield,
    double EffectivePool,
    double PhysicalReduction,
    double FireResistance,
    double IceResistance,
    double LightningResistance,
    double ErosionResistance,
    double AverageElementalReduction,
    double PhysicalEhp,
    double ElementalEhp);

/// <summary>
/// 伤害计算结果。暴击率、暴击伤害等字段在结果中已换算为小数 / 倍率。
/// </summary>
public sealed record DamageResult(
    double BaseDamage,
    double IncreasedMultiplier,
    double MoreMultiplier,
    double ExpectedHit,
    double CritChance,
    double CritMultiplier,
    double CritExpectedMultiplier,
    double AttacksPerSecond,
    double ExpectedHitWithCrit,
    double ExpectedDps);
