using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>校验基础伤害构成（三类点伤、属性乘区、暴击、攻速 / 施法速度、移动速度）。</summary>
public class DamageCalculatorTests
{
    [Fact]
    public void Calculate_Attack_UsesAttributeCritAndWeaponSpeed()
    {
        var state = new BuildState
        {
            DamageKind = DamageKind.Attack,
            SkillAttributes = GameAttribute.Strength,
            Strength = 200,
            Dexterity = 500,   // 非主属性，不计入
            Intelligence = 500,
            SkillBaseDamage = 100,
            BaseSpeed = 1.0,
            SpeedIncreasedPercent = 0,
            IncreasedDamagePercent = 100,
            MoreDamagePercent = 0,
            BaseCritValue = 500,
            AddedCritValue = 0,
            CritValueIncreasedPercent = 0,
            CritDamagePercent = 150,
        };

        DamageResult result = DamageCalculator.Calculate(state);

        // 属性：200 × 0.5% = +100% → 2.0；增伤 2.0
        Assert.Equal(200, result.AttributePoints, 6);
        Assert.Equal(2.0, result.AttributeMultiplier, 6);
        Assert.Equal(2.0, result.IncreasedMultiplier, 6);
        Assert.Equal(1.0, result.MoreMultiplier, 6);
        Assert.Equal(400, result.PreCritDamage, 6);

        // 暴击：500 / 10000 = 5%；暴击伤害 150% → 期望乘区 1.025
        Assert.Equal(500, result.FinalCritValue, 6);
        Assert.Equal(0.05, result.CritChance, 6);
        Assert.Equal(1.5, result.CritDamageMultiplier, 6);
        Assert.Equal(1.025, result.CritExpectedMultiplier, 6);

        Assert.Equal(410, result.ExpectedHit, 6);
        Assert.Equal(1.0, result.Speed, 6);
        Assert.Equal(1.0, result.IntervalSeconds, 6);
        Assert.Equal(410, result.ExpectedDps, 6);
    }

    [Fact]
    public void Calculate_CritValue_MergesFlatBonusAndPercentBonus()
    {
        var state = new BuildState
        {
            DamageKind = DamageKind.Spell,
            SkillAttributes = GameAttribute.None,
            SkillBaseDamage = 100,
            BaseSpeed = 1.0,
            IncreasedDamagePercent = 0,
            MoreDamagePercent = 0,
            BaseCritValue = 500,
            AddedCritValue = 200,
            CritValueIncreasedPercent = 100,
            CritDamagePercent = 200,
        };

        DamageResult result = DamageCalculator.Calculate(state);

        // 最终暴击值 = (500 + 200) × (1 + 100%) = 1400 → 14%
        Assert.Equal(1400, result.FinalCritValue, 6);
        Assert.Equal(0.14, result.CritChance, 6);
        Assert.Equal(2.0, result.CritDamageMultiplier, 6);
        Assert.Equal(1.14, result.CritExpectedMultiplier, 6);
        // 属性乘区 1.0，无增伤 → 暴击前 100，期望单次命中 114
        Assert.Equal(100, result.PreCritDamage, 6);
        Assert.Equal(114, result.ExpectedHit, 6);
    }

    [Fact]
    public void Calculate_CritChanceOverHundredPercent_IsClamped()
    {
        var state = new BuildState
        {
            DamageKind = DamageKind.Attack,
            SkillAttributes = GameAttribute.None,
            BaseCritValue = 500,
            AddedCritValue = 20000,
            CritValueIncreasedPercent = 0,
            CritDamagePercent = 200,
            IncreasedDamagePercent = 0,
            MoreDamagePercent = 0,
            SkillBaseDamage = 100,
        };

        DamageResult result = DamageCalculator.Calculate(state);

        Assert.Equal(1.0, result.CritChance, 6);
        Assert.Equal(2.0, result.CritExpectedMultiplier, 6);
    }

    [Fact]
    public void Calculate_CritDamageBelowHundredPercent_IsClampedToOne()
    {
        var state = new BuildState
        {
            DamageKind = DamageKind.Attack,
            SkillAttributes = GameAttribute.None,
            BaseCritValue = 500,
            AddedCritValue = 0,
            CritValueIncreasedPercent = 0,
            CritDamagePercent = 40,
            IncreasedDamagePercent = 0,
            MoreDamagePercent = 0,
            SkillBaseDamage = 100,
        };

        DamageResult result = DamageCalculator.Calculate(state);

        Assert.Equal(1.0, result.CritDamageMultiplier, 6);
        Assert.Equal(1.0, result.CritExpectedMultiplier, 6);
    }

    [Fact]
    public void Calculate_MultiplePrimaryAttributes_SumPointsBeforeBonus()
    {
        var state = new BuildState
        {
            DamageKind = DamageKind.Spell,
            SkillAttributes = GameAttribute.Strength | GameAttribute.Intelligence,
            Strength = 100,
            Intelligence = 50,
            Dexterity = 999,
            SkillBaseDamage = 200,
            IncreasedDamagePercent = 0,
            MoreDamagePercent = 0,
            BaseCritValue = 0, // 去掉暴击干扰
            AddedCritValue = 0,
            CritValueIncreasedPercent = 0,
            BaseSpeed = 1.0,
            SpeedIncreasedPercent = 0,
        };

        DamageResult result = DamageCalculator.Calculate(state);

        // (100 + 50) × 0.5% = +75% → 1.75
        Assert.Equal(150, result.AttributePoints, 6);
        Assert.Equal(1.75, result.AttributeMultiplier, 6);
        Assert.Equal(350, result.PreCritDamage, 6);
        Assert.Equal(350, result.ExpectedHit, 6);
    }

    [Fact]
    public void Calculate_NoPrimaryAttribute_NoAttributeBonus()
    {
        var state = new BuildState
        {
            DamageKind = DamageKind.Attack,
            SkillAttributes = GameAttribute.None,
            Strength = 1000,
            SkillBaseDamage = 100,
            IncreasedDamagePercent = 0,
            MoreDamagePercent = 0,
            BaseCritValue = 0,
            AddedCritValue = 0,
            CritValueIncreasedPercent = 0,
            BaseSpeed = 1.0,
            SpeedIncreasedPercent = 0,
        };

        DamageResult result = DamageCalculator.Calculate(state);

        Assert.Equal(0, result.AttributePoints, 6);
        Assert.Equal(1.0, result.AttributeMultiplier, 6);
    }

    [Fact]
    public void Calculate_Spell_CastSpeedScalesOutputIntervalAndDps()
    {
        var state = new BuildState
        {
            DamageKind = DamageKind.Spell,
            SkillAttributes = GameAttribute.None,
            SkillBaseDamage = 200,
            BaseSpeed = 0.8,
            SpeedIncreasedPercent = 25,
            IncreasedDamagePercent = 0,
            MoreDamagePercent = 0,
            BaseCritValue = 500,
            AddedCritValue = 0,
            CritValueIncreasedPercent = 0,
            CritDamagePercent = 150,
        };

        DamageResult result = DamageCalculator.Calculate(state);

        // 施法速度 = 0.8 × 1.25 = 1.0 次/秒 → 间隔 1 秒
        Assert.Equal(1.0, result.Speed, 6);
        Assert.Equal(1.0, result.IntervalSeconds, 6);
        // 200 × 暴击期望 1.025 = 205
        Assert.Equal(205, result.ExpectedHit, 6);
        Assert.Equal(205, result.ExpectedDps, 6);
    }

    [Fact]
    public void Calculate_DamageOverTime_IgnoresCritAndSpeed()
    {
        var state = new BuildState
        {
            DamageKind = DamageKind.DamageOverTime,
            SkillAttributes = GameAttribute.Strength,
            Strength = 100,
            SkillBaseDamage = 50, // 每秒基础持续点伤
            IncreasedDamagePercent = 100,
            MoreDamagePercent = 0,
            BaseCritValue = 500,
            AddedCritValue = 5000,
            CritValueIncreasedPercent = 100,
            CritDamagePercent = 300,
            BaseSpeed = 2.0,
            SpeedIncreasedPercent = 100,
        };

        DamageResult result = DamageCalculator.Calculate(state);

        // 50 × 1.5（属性）× 2.0（增伤）= 150 / 秒
        Assert.Equal(150, result.PreCritDamage, 6);
        Assert.Equal(0, result.CritChance, 6);
        Assert.Equal(1.0, result.CritExpectedMultiplier, 6);
        Assert.Equal(150, result.ExpectedHit, 6);
        Assert.Equal(0, result.Speed, 6);
        Assert.Equal(0, result.IntervalSeconds, 6);
        Assert.Equal(150, result.ExpectedDps, 6);
    }

    [Fact]
    public void Calculate_NegativeInputs_AreTreatedAsZero()
    {
        var state = new BuildState
        {
            SkillBaseDamage = -50,
            IncreasedDamagePercent = -100,
            MoreDamagePercent = -100,
            BaseSpeed = -2,
            BaseCritValue = 0,
            AddedCritValue = 0,
            CritValueIncreasedPercent = 0,
            SkillAttributes = GameAttribute.None,
        };

        DamageResult result = DamageCalculator.Calculate(state);

        Assert.Equal(0, result.BaseDamage, 6);
        Assert.Equal(1.0, result.IncreasedMultiplier, 6);
        Assert.Equal(1.0, result.MoreMultiplier, 6);
        Assert.Equal(0, result.Speed, 6);
        Assert.Equal(0, result.ExpectedDps, 6);
    }

    [Fact]
    public void BuildCalculator_ReturnsSurvivalDamageAndMovementSpeed()
    {
        var state = new BuildState
        {
            Level = 90,
            EnemyLevel = 90,
            Strength = 300,
            SkillAttributes = GameAttribute.Strength,
            SkillBaseDamage = 100,
            BaseSpeed = 1.2,
            SpeedIncreasedPercent = 20,
            IncreasedDamagePercent = 100,
            MoreDamagePercent = 20,
            BaseCritValue = 500,
            CritValueIncreasedPercent = 100,
            CritDamagePercent = 200,
            LifeIncreasedPercent = 0,
            EnergyShieldFlatBonus = 0,
            Armor = 0,
            Evasion = 0,
            FireResistancePercent = 0,
            IceResistancePercent = 0,
            LightningResistancePercent = 0,
            ErosionResistancePercent = 0,
            MovementSpeedIncreasedPercent = 30,
        };

        BuildResult result = BuildCalculator.Calculate(state);

        Assert.Equal(1207, result.Survival.EffectivePool, 6);
        // 100 × 2.5（属性）× 2.0（增伤）× 1.2（更多）= 600；暴击 10% / 200% → 期望 1.10 → 660 / 次
        // 攻速 = 1.2 × 1.2 = 1.44 次/秒 → DPS = 950.4
        Assert.Equal(660, result.Damage.ExpectedHit, 6);
        Assert.Equal(1.44, result.Damage.Speed, 6);
        Assert.Equal(950.4, result.Damage.ExpectedDps, 6);
        // 移动速度 = 6.5 × 1.3 = 8.45
        Assert.Equal(8.45, result.Character.MovementSpeed, 6);
    }

    [Fact]
    public void BuildCalculator_DefaultMovementSpeed_IsSixPointFive()
    {
        var state = new BuildState { MovementSpeedIncreasedPercent = 0 };

        Assert.Equal(6.5, BuildCalculator.Calculate(state).Character.MovementSpeed, 6);
    }

    [Fact]
    public void BuildCalculator_NullState_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => BuildCalculator.Calculate(null!));
    }
}
