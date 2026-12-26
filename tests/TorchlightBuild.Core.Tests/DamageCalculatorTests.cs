using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>基于默认“示例角色”数值校验伤害公式。</summary>
public class DamageCalculatorTests
{
    [Fact]
    public void Calculate_DefaultSample_ProducesExpectedHitAndDps()
    {
        DamageResult result = DamageCalculator.Calculate(new BuildState());

        // 120 × (1 + 150%) × (1 + 20%) = 360
        Assert.Equal(2.5, result.IncreasedMultiplier, 6);
        Assert.Equal(1.2, result.MoreMultiplier, 6);
        Assert.Equal(360, result.ExpectedHit, 6);

        // 暴击期望乘区 = 1 + 35% × (180% − 1) = 1.28
        Assert.Equal(0.35, result.CritChance, 6);
        Assert.Equal(1.8, result.CritMultiplier, 6);
        Assert.Equal(1.28, result.CritExpectedMultiplier, 6);

        // 期望单次命中 = 360 × 1.28 = 460.8；DPS = 460.8 × 1.6 = 737.28
        Assert.Equal(460.8, result.ExpectedHitWithCrit, 6);
        Assert.Equal(737.28, result.ExpectedDps, 6);
    }

    [Fact]
    public void Calculate_CritChanceAboveHundredPercent_IsClamped()
    {
        var state = new BuildState { CritChancePercent = 180, CritMultiplierPercent = 200 };

        DamageResult result = DamageCalculator.Calculate(state);

        Assert.Equal(1.0, result.CritChance, 6);
        Assert.Equal(2.0, result.CritExpectedMultiplier, 6);
    }

    [Fact]
    public void Calculate_CritMultiplierBelowHundredPercent_IsClampedToOne()
    {
        var state = new BuildState { CritChancePercent = 50, CritMultiplierPercent = 40 };

        DamageResult result = DamageCalculator.Calculate(state);

        Assert.Equal(1.0, result.CritMultiplier, 6);
        Assert.Equal(1.0, result.CritExpectedMultiplier, 6);
    }

    [Fact]
    public void Calculate_NegativeInputs_AreTreatedAsZero()
    {
        var state = new BuildState
        {
            SkillBaseDamage = -50,
            IncreasedDamagePercent = -100,
            MoreDamagePercent = -100,
            SkillSpeed = -2,
        };

        DamageResult result = DamageCalculator.Calculate(state);

        Assert.Equal(0, result.BaseDamage, 6);
        Assert.Equal(1.0, result.IncreasedMultiplier, 6);
        Assert.Equal(1.0, result.MoreMultiplier, 6);
        Assert.Equal(0, result.AttacksPerSecond, 6);
        Assert.Equal(0, result.ExpectedDps, 6);
    }

    [Fact]
    public void BuildCalculator_ReturnsBothSurvivalAndDamage()
    {
        BuildResult result = BuildCalculator.Calculate(new BuildState());

        Assert.Equal(1620, result.Survival.EffectivePool, 6);
        Assert.Equal(737.28, result.Damage.ExpectedDps, 6);
    }

    [Fact]
    public void BuildCalculator_NullState_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => BuildCalculator.Calculate(null!));
    }
}
