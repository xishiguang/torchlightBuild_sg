using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>基于默认“示例角色”数值校验生存公式（数值与 GameConstants 绑定，改动系数需同步更新断言）。</summary>
public class SurvivalCalculatorTests
{
    private static BuildState DefaultState() => new();

    [Fact]
    public void Calculate_DefaultSample_ProducesExpectedPoolAndReduction()
    {
        SurvivalResult result = SurvivalCalculator.Calculate(DefaultState());

        // 生命 = 1200 + 120 × 1.0；护盾 = 150 + 150 × 1.0
        Assert.Equal(1320, result.MaxLife, 6);
        Assert.Equal(300, result.MaxEnergyShield, 6);
        Assert.Equal(1620, result.EffectivePool, 6);

        // 护甲减伤 = 2500 / (2500 + 5000)
        Assert.Equal(1.0 / 3.0, result.PhysicalReduction, 6);

        // 四系抗性：75 / 45 / 30 / 20 → 平均 42.5%
        Assert.Equal(0.75, result.FireResistance, 6);
        Assert.Equal(0.45, result.IceResistance, 6);
        Assert.Equal(0.30, result.LightningResistance, 6);
        Assert.Equal(0.20, result.ErosionResistance, 6);
        Assert.Equal(0.425, result.AverageElementalReduction, 6);

        // 等效生命
        Assert.Equal(1620 / (1.0 - 1.0 / 3.0), result.PhysicalEhp, 6);
        Assert.Equal(1620 / (1.0 - 0.425), result.ElementalEhp, 6);
    }

    [Fact]
    public void Calculate_ResistanceIsClampedToConfiguredCaps()
    {
        var state = new BuildState
        {
            FireResistancePercent = 200,   // 超过上限，应钳制到 75%
            IceResistancePercent = -300,  // 低于下限，应钳制到 -60%
            LightningResistancePercent = 75,
            ErosionResistancePercent = 0,
        };

        SurvivalResult result = SurvivalCalculator.Calculate(state);

        Assert.Equal(GameConstants.MaxResistance, result.FireResistance, 6);
        Assert.Equal(GameConstants.MinResistance, result.IceResistance, 6);
        Assert.Equal(0.75, result.LightningResistance, 6);
        Assert.Equal(0.0, result.ErosionResistance, 6);
    }

    [Fact]
    public void Calculate_HugeArmor_IsCappedAtMaxPhysicalReduction()
    {
        var state = new BuildState { Armor = 1_000_000 };

        SurvivalResult result = SurvivalCalculator.Calculate(state);

        Assert.Equal(GameConstants.MaxPhysicalReduction, result.PhysicalReduction, 6);
    }

    [Fact]
    public void Calculate_ZeroArmorAndZeroResistance_EhpEqualsPool()
    {
        var state = new BuildState
        {
            Armor = 0,
            FireResistancePercent = 0,
            IceResistancePercent = 0,
            LightningResistancePercent = 0,
            ErosionResistancePercent = 0,
        };

        SurvivalResult result = SurvivalCalculator.Calculate(state);

        Assert.Equal(0, result.PhysicalReduction, 6);
        Assert.Equal(result.EffectivePool, result.PhysicalEhp, 6);
        Assert.Equal(result.EffectivePool, result.ElementalEhp, 6);
    }

    [Fact]
    public void Calculate_NullState_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => SurvivalCalculator.Calculate(null!));
    }
}
