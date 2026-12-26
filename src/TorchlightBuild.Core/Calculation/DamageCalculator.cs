using TorchlightBuild.Core;

namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 伤害计算（初版占位公式，只保留最小乘区骨架，待扩展）：
/// <list type="bullet">
///   <item>理论单次命中 = 技能基础伤害 × (1 + 增伤%) × (1 + 更多伤害%)</item>
///   <item>暴击期望乘区 = 1 + 暴击率 × (暴击伤害 − 1)</item>
///   <item>期望单次命中 = 理论单次命中 × 暴击期望乘区</item>
///   <item>预期 DPS = 期望单次命中 × 每秒攻击 / 施法次数</item>
/// </list>
/// </summary>
public static class DamageCalculator
{
    public static DamageResult Calculate(BuildState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        double baseDamage = Math.Max(0, state.SkillBaseDamage);
        double increasedMultiplier = 1.0 + Math.Max(0, state.IncreasedDamagePercent) / 100.0;
        double moreMultiplier = 1.0 + Math.Max(0, state.MoreDamagePercent) / 100.0;
        double expectedHit = baseDamage * increasedMultiplier * moreMultiplier;

        double critChance = Clamp(state.CritChancePercent / 100.0, 0.0, 1.0);
        double critMultiplier = Math.Max(1.0, state.CritMultiplierPercent / 100.0);
        double critExpectedMultiplier = 1.0 + critChance * (critMultiplier - 1.0);

        double attacksPerSecond = Math.Max(0, state.SkillSpeed);
        double expectedHitWithCrit = expectedHit * critExpectedMultiplier;
        double expectedDps = expectedHitWithCrit * attacksPerSecond;

        return new DamageResult(
            BaseDamage: baseDamage,
            IncreasedMultiplier: increasedMultiplier,
            MoreMultiplier: moreMultiplier,
            ExpectedHit: expectedHit,
            CritChance: critChance,
            CritMultiplier: critMultiplier,
            CritExpectedMultiplier: critExpectedMultiplier,
            AttacksPerSecond: attacksPerSecond,
            ExpectedHitWithCrit: expectedHitWithCrit,
            ExpectedDps: expectedDps);
    }

    private static double Clamp(double value, double min, double max)
        => double.IsNaN(value) ? 0 : Math.Clamp(value, min, max);
}
