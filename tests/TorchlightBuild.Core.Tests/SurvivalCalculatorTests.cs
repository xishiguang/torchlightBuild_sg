using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>校验基础生存规则（生命 / 护盾 / 护甲 / 抗性 / 闪避 / 充能 / 返还 / 等效生命）。</summary>
public class SurvivalCalculatorTests
{
    /// <summary>全零基准状态：只保留等级、敌人等级，其余加成清零。</summary>
    private static BuildState BaseState(int level = 90, int enemyLevel = 90) => new()
    {
        Level = level,
        EnemyLevel = enemyLevel,
        Armor = 0,
        Evasion = 0,
        FireResistancePercent = 0,
        IceResistancePercent = 0,
        LightningResistancePercent = 0,
        ErosionResistancePercent = 0,
        ResistanceCapBonusPercent = 0,
        LifeFlatBonus = 0,
        LifeIncreasedPercent = 0,
        EnergyShieldFlatBonus = 0,
        EnergyShieldIncreasedPercent = 0,
    };

    [Theory]
    [InlineData(1, 50)]
    [InlineData(2, 63)]
    [InlineData(50, 687)]
    [InlineData(90, 1207)]
    public void Calculate_LifeScalesWithLevel(int level, double expectedLife)
    {
        SurvivalResult result = SurvivalCalculator.Calculate(BaseState(level));

        Assert.Equal(expectedLife, result.MaxLife, 6);
        Assert.Equal(0, result.MaxEnergyShield, 6);
        Assert.Equal(expectedLife, result.EffectivePool, 6);
    }

    [Fact]
    public void Calculate_LifeAndShieldBonuses_AreApplied()
    {
        var state = BaseState(level: 90);
        state.LifeFlatBonus = 100;
        state.LifeIncreasedPercent = 50;
        state.EnergyShieldFlatBonus = 800;
        state.EnergyShieldIncreasedPercent = 50;

        SurvivalResult result = SurvivalCalculator.Calculate(state);

        // 生命 = (1207 + 100) × 1.5；护盾 = 800 × 1.5
        Assert.Equal(1960.5, result.MaxLife, 6);
        Assert.Equal(1200, result.MaxEnergyShield, 6);
        Assert.Equal(3160.5, result.EffectivePool, 6);
    }

    [Fact]
    public void Calculate_ArmorFormula_PhysicalAndNonPhysical()
    {
        var state = BaseState(level: 90, enemyLevel: 90);
        state.Armor = 20000;

        SurvivalResult result = SurvivalCalculator.Calculate(state);

        // 物理：20000 / (0.9 × 20000 + 3000 + 300 × 90) = 20000 / 48000
        Assert.Equal(20000.0 / 48000.0, result.ArmorReductionPhysical, 6);
        // 非物理：减伤率只生效 60%
        Assert.Equal(20000.0 / 48000.0 * 0.60, result.ArmorReductionNonPhysical, 6);
    }

    [Fact]
    public void Calculate_ArmorFormula_DependsOnEnemyLevelCappedAt90()
    {
        var low = BaseState(enemyLevel: 1);
        low.Armor = 10000;
        var high = BaseState(enemyLevel: 90);
        high.Armor = 10000;
        var over = BaseState(enemyLevel: 200);
        over.Armor = 10000;

        SurvivalResult lowResult = SurvivalCalculator.Calculate(low);
        SurvivalResult highResult = SurvivalCalculator.Calculate(high);
        SurvivalResult overResult = SurvivalCalculator.Calculate(over);

        // 1 级：10000 / (9000 + 3000 + 300) = 0.813…，物理封顶 80%，非物理 60% 后不封顶
        Assert.Equal(0.80, lowResult.ArmorReductionPhysical, 6);
        Assert.Equal(10000.0 / 12300.0 * 0.60, lowResult.ArmorReductionNonPhysical, 6);
        // 90 级：10000 / 39000
        Assert.Equal(10000.0 / 39000.0, highResult.ArmorReductionPhysical, 6);
        Assert.Equal(10000.0 / 39000.0 * 0.60, highResult.ArmorReductionNonPhysical, 6);
        // 敌人等级超过 90 按 90 算
        Assert.Equal(highResult.ArmorReductionPhysical, overResult.ArmorReductionPhysical, 6);
    }

    [Fact]
    public void Calculate_Armor_PhysicalCap80Percent_NonPhysicalCappedAfter60Percent()
    {
        var state = BaseState(level: 90, enemyLevel: 90);
        state.Armor = 85715; // 物理达到 80% 上限
        SurvivalResult capped = SurvivalCalculator.Calculate(state);
        Assert.Equal(0.80, capped.ArmorReductionPhysical, 5);
        Assert.Equal(0.48, capped.ArmorReductionNonPhysical, 5);

        var huge = BaseState(level: 90, enemyLevel: 90);
        huge.Armor = 1_000_000;
        SurvivalResult hugeResult = SurvivalCalculator.Calculate(huge);
        // 原始减伤已超过 100%，物理封顶 80%；非物理 原值×60% 仍低于上限
        Assert.Equal(0.80, hugeResult.ArmorReductionPhysical, 6);
        Assert.True(hugeResult.ArmorReductionNonPhysical < 0.80);
        Assert.True(hugeResult.ArmorReductionNonPhysical > 0.48);
    }

    [Fact]
    public void Calculate_Resistance_DefaultCap60_ExtendedUpTo90()
    {
        var state = BaseState(level: 90);
        state.FireResistancePercent = 90;
        state.IceResistancePercent = 45;
        state.LightningResistancePercent = -20; // 负抗性不封底
        state.ErosionResistancePercent = 0;

        SurvivalResult result = SurvivalCalculator.Calculate(state);

        Assert.Equal(0.60, result.ResistanceCap, 6);
        Assert.Equal(0.60, result.FireResistance, 6);
        Assert.Equal(0.45, result.IceResistance, 6);
        Assert.Equal(-0.20, result.LightningResistance, 6);
        Assert.Equal(0.0, result.ErosionResistance, 6);

        state.ResistanceCapBonusPercent = 30;
        state.FireResistancePercent = 95;
        SurvivalResult extended = SurvivalCalculator.Calculate(state);
        Assert.Equal(0.90, extended.ResistanceCap, 6);
        Assert.Equal(0.90, extended.FireResistance, 6);

        // 抗性上限提高再多也不超过 90%
        state.ResistanceCapBonusPercent = 100;
        state.FireResistancePercent = 200;
        SurvivalResult hardCap = SurvivalCalculator.Calculate(state);
        Assert.Equal(0.90, hardCap.ResistanceCap, 6);
        Assert.Equal(0.90, hardCap.FireResistance, 6);
    }

    [Fact]
    public void Calculate_Evasion_RatingAndChancesFollowFormula()
    {
        var state = BaseState(level: 90, enemyLevel: 90);
        state.Evasion = 3000;

        SurvivalResult result = SurvivalCalculator.Calculate(state);

        // 闪避值 = 2 × (90 − 1) + 3000 = 3178；敌人命中 = 680
        Assert.Equal(3178, result.EvasionRating, 6);
        Assert.Equal(680, result.EnemyHitRating, 6);
        // 攻击闪避 = 1 − 680×1.15 / (680 + 0.5 × 3178^0.75)
        Assert.Equal(0.122959, result.EvasionChanceAttack, 5);
        // 法术：闪避值额外降低 40%
        Assert.Equal(0.051290, result.EvasionChanceSpell, 5);
    }

    [Fact]
    public void Calculate_Evasion_IsCapped75Percent_AndZeroWithoutEvasion()
    {
        var high = BaseState(level: 90, enemyLevel: 90);
        high.Evasion = 83022; // 加上等级基础 178 → 83200
        SurvivalResult capped = SurvivalCalculator.Calculate(high);
        Assert.Equal(0.75, capped.EvasionChanceAttack, 6);
        Assert.True(capped.EvasionChanceSpell < 0.75);

        var none = BaseState(level: 1, enemyLevel: 1);
        SurvivalResult zero = SurvivalCalculator.Calculate(none);
        Assert.Equal(0, zero.EvasionChanceAttack, 6);
        Assert.Equal(0, zero.EvasionChanceSpell, 6);
    }

    [Theory]
    [InlineData(1, 130)]
    [InlineData(6, 180)]
    [InlineData(30, 320)]
    [InlineData(45, 390)]
    [InlineData(46, 420)]
    [InlineData(90, 680)]
    [InlineData(200, 680)]
    public void EnemyTable_HitRating_FollowsLevelTable(int level, double expectedHit)
    {
        var state = BaseState(level: 90, enemyLevel: level);

        SurvivalResult result = SurvivalCalculator.Calculate(state);

        Assert.Equal(expectedHit, result.EnemyHitRating, 6);
    }

    [Fact]
    public void Calculate_ShieldRechargeAndRegainConstants()
    {
        var state = BaseState(level: 90);
        state.EnergyShieldFlatBonus = 1000;

        SurvivalResult result = SurvivalCalculator.Calculate(state);

        Assert.Equal(GameConstants.ShieldRechargeDelaySeconds, result.ShieldRechargeDelaySeconds, 6);
        Assert.Equal(2.0, result.ShieldRechargeDelaySeconds, 6);
        Assert.Equal(20.0, result.ShieldRechargeRatePercent, 6);
        Assert.Equal(200, result.ShieldRechargePerSecond, 6); // 1000 × 20%

        // 返还上限 30%，间隔 0.5 秒
        Assert.Equal(1207 * 0.30, result.LifeRegainCap, 6);
        Assert.Equal(1000 * 0.30, result.ShieldRegainCap, 6);
        Assert.Equal(0.5, result.RegainIntervalSeconds, 6);

        // 没有护盾时充能速率为 0
        var noShield = BaseState(level: 90);
        SurvivalResult noShieldResult = SurvivalCalculator.Calculate(noShield);
        Assert.Equal(0, noShieldResult.ShieldRechargePerSecond, 6);
        Assert.Equal(0, noShieldResult.ShieldRegainCap, 6);
    }

    [Fact]
    public void Calculate_ZeroDefence_EhpEqualsPool()
    {
        var state = BaseState(level: 90, enemyLevel: 90);

        SurvivalResult result = SurvivalCalculator.Calculate(state);

        Assert.Equal(1207, result.EffectivePool, 6);
        Assert.Equal(1207, result.PhysicalHitEhp, 6);
        Assert.Equal(1207, result.ElementalSpellEhp, 6);
        Assert.Equal(1207, result.DamageOverTimeEhp, 6);
    }

    [Fact]
    public void Calculate_Ehp_CombinesEvasionArmorAndResistance()
    {
        var state = BaseState(level: 90, enemyLevel: 90);
        state.Armor = 20000;
        state.Evasion = 3000;
        state.FireResistancePercent = 60;
        state.IceResistancePercent = 45;
        state.LightningResistancePercent = 30;
        state.ErosionResistancePercent = 10;

        SurvivalResult result = SurvivalCalculator.Calculate(state);

        double pool = 1207;
        double avgRes = (0.60 + 0.45 + 0.30 + 0.10) / 4.0; // 0.3625
        Assert.Equal(0.3625, result.AverageResistance, 6);

        // 物理击中：闪避（攻击）× 护甲（物理）
        Assert.Equal(pool / ((1 - 0.122959) * (1 - 20000.0 / 48000.0)), result.PhysicalHitEhp, 2);
        // 元素法术：闪避（法术）× 护甲（非物理 60%）× 平均抗性
        Assert.Equal(pool / ((1 - 0.051290) * (1 - 20000.0 / 48000.0 * 0.6) * (1 - avgRes)), result.ElementalSpellEhp, 2);
        // 持续伤害：只吃抗性
        Assert.Equal(pool / (1 - avgRes), result.DamageOverTimeEhp, 6);
    }

    [Fact]
    public void Calculate_NullState_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => SurvivalCalculator.Calculate(null!));
    }
}
