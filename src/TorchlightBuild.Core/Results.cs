using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Memories;

namespace TorchlightBuild.Core;

/// <summary>一次计算得到的完整结果：生存 + 伤害 + 角色机动 + 追忆汇总。</summary>
public sealed record BuildResult(SurvivalResult Survival, DamageResult Damage, CharacterResult Character, MemorySummary Memories);

/// <summary>角色机动结果。</summary>
public sealed record CharacterResult(double MovementSpeed);

/// <summary>
/// 生存计算结果。所有比率字段均为小数（0.333 表示 33.3%）。
/// </summary>
public sealed record SurvivalResult(
    double MaxLife,
    double MaxEnergyShield,
    double EffectivePool,
    double ResistanceCap,
    double FireResistance,
    double IceResistance,
    double LightningResistance,
    double ErosionResistance,
    double AverageResistance,
    double Armor,
    double ArmorReductionPhysical,
    double ArmorReductionNonPhysical,
    double EvasionRating,
    double EnemyHitRating,
    double EvasionChanceAttack,
    double EvasionChanceSpell,
    double ShieldRechargeDelaySeconds,
    double ShieldRechargeRatePercent,
    double ShieldRechargePerSecond,
    double LifeRegainCap,
    double ShieldRegainCap,
    double RegainIntervalSeconds,
    double PhysicalHitEhp,
    double ElementalSpellEhp,
    double DamageOverTimeEhp);

/// <summary>
/// 伤害计算结果。暴击率等字段已换算为小数，暴击伤害为倍率（150% → 1.5）。
/// </summary>
public sealed record DamageResult(
    DamageKind Kind,
    double BaseDamage,
    double AttributePoints,
    double AttributeMultiplier,
    double IncreasedMultiplier,
    double MoreMultiplier,
    double PreCritDamage,
    double FinalCritValue,
    double CritChance,
    double CritDamageMultiplier,
    double CritExpectedMultiplier,
    double ExpectedHit,
    double Speed,
    double IntervalSeconds,
    double ExpectedDps);
