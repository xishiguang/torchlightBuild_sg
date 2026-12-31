using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 封印转化（魔力封印 → 生命封印）回归：
/// 辅助技能「封印转化 / 精密 封印转化」装在带「魔力封印」的被动技能上后，
/// 该被动技能按最大生命结算保留（生命封印），不再保留魔力；其「被辅助技能额外 -X% 魔力封印补偿」一并参与计算。
/// </summary>
public class ManaSealConversionTests
{
    private static BuildAffixList ListOf(params string[] texts)
    {
        var lines = texts.Select(t => new BuildAffixLine("前缀 1", "T1", "测试", t, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("天赋", "核心天赋", "测试", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    [Fact]
    public void SealConversion_ConvertsToLife_AndAppliesExtraNegativeCompensation()
    {
        // 狂猛（Fearless）固定魔力封印 50%；Lv.20 封印转化：额外 -65.25% 魔力封印补偿 → 额外乘区 1 - 0.6525 = 0.3475
        // 补偿后比例 = 50% / 0.3475 = 143.8849%；按最大生命 2000 结算生命封印 2877.70，不再保留魔力
        var passives = new[]
        {
            new PassiveSkillReservationInput("Fearless", 20, new[] { ("Seal_Conversion", 20) }),
        };
        ManaSealResult result = ManaSealCalculator.Calculate(ListOf(), passives, maxMana: 1000, maxLife: 2000);

        double expectedPct = 50.0 / (1 - 0.6525);
        Assert.Equal(0, result.ReservedMana, 6);
        Assert.Equal(2000 * expectedPct / 100.0, result.ReservedLife, 2);
        Assert.Contains(result.Contributions, c => c.CustomLabel == "魔力封印补偿" && Math.Abs(c.Value - (-65.25)) < 1e-6);
        Assert.Contains(result.Contributions, c => c.CustomLabel == "生命封印保留");
    }

    [Fact]
    public void SealConversion_OnPrecisePassive_AlsoConvertsToLife()
    {
        var passives = new[]
        {
            new PassiveSkillReservationInput("Precise_Fearless", 20, new[] { ("Seal_Conversion", 20) }),
        };
        ManaSealResult result = ManaSealCalculator.Calculate(ListOf(), passives, maxMana: 1000, maxLife: 2000);
        Assert.Equal(0, result.ReservedMana, 6);
        Assert.Equal(2000 * (50.0 / (1 - 0.6525)) / 100.0, result.ReservedLife, 2);
    }

    [Fact]
    public void PreciseSealConversion_UsesOwnExtraCompensationValue()
    {
        // Lv.20 精密 封印转化：额外 -50.5% 魔力封印补偿 → 乘区 0.495；50% / 0.495 = 101.0101%
        var passives = new[]
        {
            new PassiveSkillReservationInput("Fearless", 20, new[] { ("Precise_Seal_Conversion", 20) }),
        };
        ManaSealResult result = ManaSealCalculator.Calculate(ListOf(), passives, maxMana: 1000, maxLife: 2000);
        Assert.Equal(0, result.ReservedMana, 6);
        Assert.Equal(2000 * (50.0 / 0.495) / 100.0, result.ReservedLife, 2);
    }

    [Fact]
    public void SealConversion_IsAffectedBySkillEffectLevel()
    {
        // 等级影响额外补偿数值：Lv.1 封印转化额外 -70% → 乘区 0.30；50% / 0.30 = 166.6667%
        var passives = new[]
        {
            new PassiveSkillReservationInput("Fearless", 20, new[] { ("Seal_Conversion", 1) }),
        };
        ManaSealResult result = ManaSealCalculator.Calculate(ListOf(), passives, maxMana: 1000, maxLife: 2000);
        Assert.Equal(0, result.ReservedMana, 6);
        Assert.Equal(2000 * (50.0 / 0.30) / 100.0, result.ReservedLife, 2);
    }

    [Fact]
    public void NormalPassive_WithoutConversion_StillReservesMana()
    {
        var passives = new[]
        {
            new PassiveSkillReservationInput("Fearless", 20, new[] { ("Restrain", 20) }),
        };
        ManaSealResult result = ManaSealCalculator.Calculate(ListOf(), passives, maxMana: 1000, maxLife: 2000);
        // 节流 Lv.20：被辅助技能 +10% 魔力封印补偿 → 50% / 1.1 = 45.4545%
        Assert.Equal(0, result.ReservedLife, 6);
        Assert.Equal(1000 * (50.0 / 1.1) / 100.0, result.ReservedMana, 2);
    }
}
