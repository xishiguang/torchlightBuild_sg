using TorchlightBuild.Core;
using TorchlightBuild.Core.Memories;

namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 伤害计算（规则见 <c>AGENTS.md</c> 第 6、8 节）：
/// <list type="bullet">
///   <item>属性乘区 = 1 + 0.5% × 技能关联属性点合计（角色输入 + 追忆词条；多主属性先叠加）</item>
///   <item>暴击前伤害 = 基础点伤 × 属性乘区 × (1 + 增伤%) × (1 + 更多伤害%)；增伤% = 手工输入 + 追忆的通用 / 按点伤类型区分的增伤</item>
///   <item>最终暴击值 = (基础暴击值 + 固定加成) × (1 + 暴击值提高%)；实际暴击率 = 最终暴击值 / 10000（钳制 0~100%）</item>
///   <item>暴击期望乘区 = 1 + 暴击率 × (暴击伤害 − 1)；暴击伤害基础 150%，追忆的「+x% 暴击伤害」直接加到该百分点上</item>
///   <item>攻击 / 法术：速度 = 基础速度 × (1 + 速度提高%)，间隔 = 1 / 速度，DPS = 期望单次命中 × 速度；攻击取追忆攻速、法术取追忆施法速度</item>
///   <item>持续点伤：基础值为每秒伤害，不暴击、不乘速度，DPS = 暴击前每秒伤害</item>
/// </list>
/// 攻击的基础点伤 / 基础暴击值 / 基础速度来自武器；法术的三项来自技能。
/// </summary>
public static class DamageCalculator
{
    public static DamageResult Calculate(BuildState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        MemorySummary memory = MemoryCalculator.Summarize(state.Memories);
        DamageKind kind = state.DamageKind;
        bool isDot = kind == DamageKind.DamageOverTime;

        // ---------- 基础点伤与乘区 ----------
        double baseDamage = Math.Max(0, state.SkillBaseDamage);
        double attributePoints = AttributePointsFor(state.SkillAttributes, state, memory);
        double attributeMultiplier = 1.0 + GameConstants.DamageBonusPerAttributePoint * attributePoints;

        double increasedPercent = Math.Max(0, state.IncreasedDamagePercent) + memory.DamageIncreasedPercent;
        increasedPercent += isDot
            ? memory.DotDamageIncreasedPercent
            : kind == DamageKind.Attack ? memory.AttackDamageIncreasedPercent : memory.SpellDamageIncreasedPercent;
        double increasedMultiplier = 1.0 + Math.Max(0, increasedPercent) / 100.0;
        double moreMultiplier = 1.0 + Math.Max(0, state.MoreDamagePercent) / 100.0;
        double preCritDamage = baseDamage * attributeMultiplier * increasedMultiplier * moreMultiplier;

        // ---------- 暴击 ----------
        double memoryCritValueInc = memory.CritValueIncreasedPercent
            + (kind == DamageKind.Attack ? memory.AttackCritValueIncreasedPercent
                : kind == DamageKind.Spell ? memory.SpellCritValueIncreasedPercent : 0.0);
        double critValueBonusPercent = Math.Max(-100.0, state.CritValueIncreasedPercent + memoryCritValueInc);
        double finalCritValue = Math.Max(0, state.BaseCritValue + state.AddedCritValue) * (1.0 + critValueBonusPercent / 100.0);
        double critChance = isDot
            ? 0.0
            : Math.Clamp(finalCritValue / GameConstants.CritValuePerFullCritChance, 0.0, 1.0);
        double memoryCritDamage = memory.CritDamageFlatPercent
            + (kind == DamageKind.Attack ? memory.AttackCritDamageFlatPercent
                : kind == DamageKind.Spell ? memory.SpellCritDamageFlatPercent : 0.0);
        double critDamageMultiplier = isDot ? 1.0 : Math.Max(1.0, (state.CritDamagePercent + memoryCritDamage) / 100.0);
        double critExpectedMultiplier = 1.0 + critChance * (critDamageMultiplier - 1.0);

        // ---------- 输出节奏 ----------
        double memorySpeedInc = kind == DamageKind.Attack ? memory.AttackSpeedIncreasedPercent
            : kind == DamageKind.Spell ? memory.CastSpeedIncreasedPercent : 0.0;
        double speedIncreasedPercent = Math.Max(0, state.SpeedIncreasedPercent) + Math.Max(0, memorySpeedInc);
        double speed = isDot ? 0.0 : Math.Max(0, state.BaseSpeed) * (1.0 + speedIncreasedPercent / 100.0);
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

    /// <summary>技能关联属性（主属性）的点数合计（角色输入 + 追忆词条）；未选任何主属性时为 0。</summary>
    public static double AttributePointsFor(GameAttribute attributes, BuildState state) => AttributePointsFor(attributes, state, null);

    /// <summary>技能关联属性（主属性）的点数合计：角色输入 + 指定的追忆汇总；未选任何主属性时为 0。</summary>
    public static double AttributePointsFor(GameAttribute attributes, BuildState state, MemorySummary? memory)
    {
        ArgumentNullException.ThrowIfNull(state);
        MemorySummary m = memory ?? MemoryCalculator.Summarize(state.Memories);

        double points = 0;
        if (attributes.HasFlag(GameAttribute.Strength))
        {
            points += Math.Max(0, state.Strength) + m.Strength;
        }

        if (attributes.HasFlag(GameAttribute.Dexterity))
        {
            points += Math.Max(0, state.Dexterity) + m.Dexterity;
        }

        if (attributes.HasFlag(GameAttribute.Intelligence))
        {
            points += Math.Max(0, state.Intelligence) + m.Intelligence;
        }

        return points;
    }
}
