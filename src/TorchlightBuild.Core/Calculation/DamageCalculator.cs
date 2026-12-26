using TorchlightBuild.Core;

namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 伤害计算（规则见 <c>AGENTS.md</c> 第 6 节）：
/// <list type="bullet">
///   <item>属性乘区 = 1 + 0.5% × 技能关联属性点合计（多主属性先叠加）</item>
///   <item>暴击前伤害 = 基础点伤 × 属性乘区 × (1 + 增伤%) × (1 + 更多伤害%)</item>
///   <item>最终暴击值 = (基础暴击值 + 固定加成) × (1 + 暴击值提高%)；实际暴击率 = 最终暴击值 / 10000（钳制 0~100%）</item>
///   <item>暴击期望乘区 = 1 + 暴击率 × (暴击伤害 − 1)；暴击伤害基础 150%</item>
///   <item>攻击 / 法术：速度 = 基础速度 × (1 + 速度提高%)，间隔 = 1 / 速度，DPS = 期望单次命中 × 速度</item>
///   <item>持续点伤：基础值为每秒伤害，不暴击、不乘速度，DPS = 暴击前每秒伤害</item>
/// </list>
/// 攻击的基础点伤 / 基础暴击值 / 基础速度来自武器；法术的三项来自技能。
/// </summary>
public static class DamageCalculator
{
    public static DamageResult Calculate(BuildState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        DamageKind kind = state.DamageKind;
        bool isDot = kind == DamageKind.DamageOverTime;

        // ---------- 基础点伤与乘区 ----------
        double baseDamage = Math.Max(0, state.SkillBaseDamage);
        double attributePoints = AttributePointsFor(state.SkillAttributes, state);
        double attributeMultiplier = 1.0 + GameConstants.DamageBonusPerAttributePoint * attributePoints;
        double increasedMultiplier = 1.0 + Math.Max(0, state.IncreasedDamagePercent) / 100.0;
        double moreMultiplier = 1.0 + Math.Max(0, state.MoreDamagePercent) / 100.0;
        double preCritDamage = baseDamage * attributeMultiplier * increasedMultiplier * moreMultiplier;

        // ---------- 暴击 ----------
        double critValueBonusPercent = Math.Max(-100.0, state.CritValueIncreasedPercent);
        double finalCritValue = Math.Max(0, state.BaseCritValue + state.AddedCritValue) * (1.0 + critValueBonusPercent / 100.0);
        double critChance = isDot
            ? 0.0
            : Math.Clamp(finalCritValue / GameConstants.CritValuePerFullCritChance, 0.0, 1.0);
        double critDamageMultiplier = isDot ? 1.0 : Math.Max(1.0, state.CritDamagePercent / 100.0);
        double critExpectedMultiplier = 1.0 + critChance * (critDamageMultiplier - 1.0);

        // ---------- 输出节奏 ----------
        double speed = isDot ? 0.0 : Math.Max(0, state.BaseSpeed) * (1.0 + Math.Max(0, state.SpeedIncreasedPercent) / 100.0);
        double intervalSeconds = speed > 0 ? 1.0 / speed : 0.0;

        double expectedHit = preCritDamage * critExpectedMultiplier;
        double expectedDps = isDot ? expectedHit : expectedHit * speed;

        return new DamageResult(
            Kind: kind,
            BaseDamage: baseDamage,
            AttributePoints: attributePoints,
            AttributeMultiplier: attributeMultiplier,
            IncreasedMultiplier: increasedMultiplier,
            MoreMultiplier: moreMultiplier,
            PreCritDamage: preCritDamage,
            FinalCritValue: finalCritValue,
            CritChance: critChance,
            CritDamageMultiplier: critDamageMultiplier,
            CritExpectedMultiplier: critExpectedMultiplier,
            ExpectedHit: expectedHit,
            Speed: speed,
            IntervalSeconds: intervalSeconds,
            ExpectedDps: expectedDps);
    }

    /// <summary>技能关联属性（主属性）的点数合计；未选任何主属性时为 0。</summary>
    public static double AttributePointsFor(GameAttribute attributes, BuildState state)
    {
        double points = 0;
        if (attributes.HasFlag(GameAttribute.Strength))
        {
            points += Math.Max(0, state.Strength);
        }

        if (attributes.HasFlag(GameAttribute.Dexterity))
        {
            points += Math.Max(0, state.Dexterity);
        }

        if (attributes.HasFlag(GameAttribute.Intelligence))
        {
            points += Math.Max(0, state.Intelligence);
        }

        return points;
    }
}
