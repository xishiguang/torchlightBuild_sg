using TorchlightBuild.Core;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Memories;

namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 生存计算（规则见 <c>AGENTS.md</c> 第 6、8 节）：
/// <list type="bullet">
///   <item>最大生命 = (50 + 13 × (等级 − 1) + 额外生命) × (1 + 生命提高%)；额外生命 / 生命提高 = 手工输入 + 追忆词条</item>
///   <item>最大护盾 = 额外护盾 × (1 + 护盾提高%)；玩家初始无护盾；护盾先于生命结算（同口径叠加追忆词条）</item>
///   <item>护甲 = (手工输入 + 追忆固定护甲) × (1 + 追忆护甲提高%)；减伤率 = 护甲 / (0.9 × 护甲 + 3000 + 300 × Min(敌人等级, 90))，上限 80%；非物理伤害只生效 60%</item>
///   <item>抗性：基础上限 60%，可由抗性上限提高到最高 90%；有效抗性 = min(抗性, 上限)</item>
///   <item>闪避值 = (2 × (等级 − 1) + 额外闪避 + 追忆固定闪避) × (1 + 追忆闪避提高%)；闪避率 = 1 − 敌人命中 × 1.15 / (敌人命中 + 0.5 × 闪避值^0.75)，上限 75%；法术伤害的闪避值额外降低 40%</item>
///   <item>护盾充能：未受伤害 2 秒后开始，每秒 20% 最大护盾</item>
///   <item>返还：生命 / 护盾返还上限均为 30%，间隔 0.5 秒（两者独立）</item>
///   <item>等效生命 = 有效生命池 ÷ 各层减伤（闪避 × 护甲 × 抗性）</item>
/// </list>
/// </summary>
public static class SurvivalCalculator
{
    public static SurvivalResult Calculate(BuildState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        MemorySummary memory = MemoryCalculator.Summarize(state.Memories);
        int enemyLevel = Math.Max(1, state.EnemyLevel);

        // ---------- 生命 / 护盾 ----------
        double levelLife = GameConstants.BaseLife + GameConstants.LifePerLevel * Math.Max(0, state.Level - 1);
        double lifeFlat = state.LifeFlatBonus + memory.LifeFlat;
        double lifeIncreased = state.LifeIncreasedPercent + memory.LifeIncreasedPercent;
        double maxLife = NonNegative((levelLife + lifeFlat) * (1.0 + lifeIncreased / 100.0));
        double esFlat = state.EnergyShieldFlatBonus + memory.EnergyShieldFlat;
        double esIncreased = state.EnergyShieldIncreasedPercent + memory.EnergyShieldIncreasedPercent;
        double maxEnergyShield = NonNegative(esFlat * (1.0 + esIncreased / 100.0));
        double pool = maxLife + maxEnergyShield;

        // ---------- 护甲 ----------
        double armor = Math.Max(0, (state.Armor + memory.ArmorFlat) * (1.0 + memory.ArmorIncreasedPercent / 100.0));
        double armorRaw = ArmorFormula.PlayerReduction(armor, enemyLevel);
        double armorPhysical = Math.Min(armorRaw, GameConstants.ArmorDamageReductionCap);
        double armorNonPhysEffectiveness = CoreTalentRules.ArmorNonPhysicalEffectiveness(BuildAffixListBuilder.Build(state));
        double armorNonPhysical = Math.Min(armorRaw * armorNonPhysEffectiveness, GameConstants.ArmorDamageReductionCap);

        // ---------- 抗性 ----------
        double resistanceCap = Math.Clamp(
            GameConstants.BaseResistanceCap + Math.Max(0, state.ResistanceCapBonusPercent) / 100.0,
            GameConstants.BaseResistanceCap,
            GameConstants.MaxResistanceCap);
        double fire = EffectiveResistance(state.FireResistancePercent, resistanceCap);
        double ice = EffectiveResistance(state.IceResistancePercent, resistanceCap);
        double lightning = EffectiveResistance(state.LightningResistancePercent, resistanceCap);
        double erosion = EffectiveResistance(state.ErosionResistancePercent, resistanceCap);
        double averageResistance = (fire + ice + lightning + erosion) / 4.0;

        // ---------- 闪避 ----------
        double evasionBase = GameConstants.EvasionPerLevel * Math.Max(0, state.Level - 1) + state.Evasion + memory.EvasionFlat;
        double evasionRating = Math.Max(0, evasionBase * (1.0 + memory.EvasionIncreasedPercent / 100.0));
        double enemyHit = EnemyTable.HitRatingAt(enemyLevel);
        double dodgeAttack = EvasionFormula.Chance(evasionRating, enemyHit);
        BuildAffixList affixListForEvasion = BuildAffixListBuilder.Build(state);
        bool noSpellEvasionPenalty = affixListForEvasion.Groups
            .SelectMany(g => g.Lines)
            .Any(l => !l.IsEmpty && l.Text.Contains("对法术伤害，闪避值不再默认额外降低", StringComparison.Ordinal));
        double dodgeSpell = EvasionFormula.Chance(
            noSpellEvasionPenalty ? evasionRating : evasionRating * (1.0 - GameConstants.EvasionSpellPenalty),
            enemyHit);

        // ---------- 护盾充能 / 返还 ----------
        const double rechargeRatePercent = GameConstants.ShieldRechargePercentPerSecond;
        double rechargePerSecond = maxEnergyShield * rechargeRatePercent / 100.0;
        double lifeRegainCap = maxLife * GameConstants.RegainCapRatio;
        double shieldRegainCap = maxEnergyShield * GameConstants.RegainCapRatio;

        // ---------- 等效生命 ----------
        // 物理击中（攻击）：闪避（攻击）→ 护甲（物理全额）
        double physicalHitEhp = pool / ((1.0 - dodgeAttack) * (1.0 - armorPhysical));
        // 元素法术：闪避（法术，闪避值 −40%）→ 护甲（非物理 60%）→ 平均抗性
        double elementalSpellEhp = pool / ((1.0 - dodgeSpell) * (1.0 - armorNonPhysical) * (1.0 - averageResistance));
        // 持续伤害：不吃闪避与护甲，只吃抗性
        double dotEhp = pool / (1.0 - averageResistance);

        return new SurvivalResult(
            MaxLife: maxLife,
            MaxEnergyShield: maxEnergyShield,
            EffectivePool: pool,
            ResistanceCap: resistanceCap,
            FireResistance: fire,
            IceResistance: ice,
            LightningResistance: lightning,
            ErosionResistance: erosion,
            AverageResistance: averageResistance,
            Armor: armor,
            ArmorReductionPhysical: armorPhysical,
            ArmorReductionNonPhysical: armorNonPhysical,
            EvasionRating: evasionRating,
            EnemyHitRating: enemyHit,
            EvasionChanceAttack: dodgeAttack,
            EvasionChanceSpell: dodgeSpell,
            ShieldRechargeDelaySeconds: GameConstants.ShieldRechargeDelaySeconds,
            ShieldRechargeRatePercent: rechargeRatePercent,
            ShieldRechargePerSecond: rechargePerSecond,
            LifeRegainCap: lifeRegainCap,
            ShieldRegainCap: shieldRegainCap,
            RegainIntervalSeconds: GameConstants.RegainIntervalSeconds,
            PhysicalHitEhp: physicalHitEhp,
            ElementalSpellEhp: elementalSpellEhp,
            DamageOverTimeEhp: dotEhp);
    }

    /// <summary>把“百分点”形式的抗性换算为受抗性上限约束的有效抗性（小数）。</summary>
    public static double EffectiveResistance(double percent, double cap)
    {
        double fraction = percent / 100.0;
        if (double.IsNaN(fraction))
        {
            return 0;
        }

        return Math.Min(fraction, cap);
    }

    private static double NonNegative(double value) => double.IsNaN(value) || value < 0 ? 0 : value;
}
