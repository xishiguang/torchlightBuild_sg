using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 计算页补充行（2026-12-30）：其他 5 行、生存 1 行、召唤物 5 行。
/// </summary>
public class AdditionalStatCalculatorTests
{
    private static readonly Skill Chromatic = SkillDatabase.Default.Find("Chromatic_Shot")!;

    private static BuildAffixList ListOfLines(params (string Badge, string Text)[] items)
    {
        var lines = items.Select(i => new BuildAffixLine("前缀 1", i.Badge, "测试", i.Text, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("装备", "武器1", "测试物品", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static BuildAffixList ListOf(params string[] texts)
        => ListOfLines(texts.Select(t => ("T1", t)).ToArray());

    [Fact]
    public void OtherRows_ParseCorrespondingAffixes()
    {
        BuildAffixList list = ListOfLines(
            ("T1", "+15% 击退距离"),
            ("T1", "额外 +40% 击退距离"),
            ("T1", "+(188-211)% 破击蓄能回复速度"),
            ("T1", "+12% 斩击几率"),
            ("T1", "+25% 诅咒效果"),
            ("T1", "灵药技能每秒获得 0.5 充能进度"),
            ("T1", "灵药技能每秒获得 (7-8) 充能进度"));

        var rows = AdditionalStatCalculator.Calculate(list);
        Assert.Equal((100 + 15) * 1.4 - 100, rows[CalcAffixStatRow.KnockbackDistance].ResultValue, 6);
        Assert.Equal(211, rows[CalcAffixStatRow.BreakChargeRecoverySpeed].ResultValue, 6);
        Assert.Equal(12, rows[CalcAffixStatRow.SlashChance].ResultValue, 6);
        Assert.Equal(25, rows[CalcAffixStatRow.CurseEffect].ResultValue, 6);
        Assert.Equal(8.5, rows[CalcAffixStatRow.ElixirChargeProgressPerSecond].ResultValue, 6); // 0.5 + 8
        Assert.Equal("8.5", rows[CalcAffixStatRow.ElixirChargeProgressPerSecond].ValueText);
    }

    [Fact]
    public void SurvivalRow_ManaDamagePriority_SumsPercentAndCapsAt100()
    {
        BuildAffixList list = ListOfLines(
            ("T1", "8% 的伤害优先抵扣魔力"),
            ("T1", "(31-34)% 的伤害优先抵扣魔力"));
        var rows = AdditionalStatCalculator.Calculate(list);
        Assert.Equal(42, rows[CalcAffixStatRow.ManaDamagePriority].ResultValue, 6);

        var capped = AdditionalStatCalculator.Calculate(ListOf("(31-34)% 的伤害优先抵扣魔力", "8% 的伤害优先抵扣魔力", "60% 的伤害优先抵扣魔力"));
        Assert.Equal(100, capped[CalcAffixStatRow.ManaDamagePriority].ResultValue, 6);
    }

    [Fact]
    public void SummonRows_ParseCorrespondingAffixes()
    {
        BuildAffixList list = ListOfLines(
            ("T1", "每秒统御值增加 2 点"),
            ("T1", "每秒统御值增加 (16-17) 点"),
            ("T1", "魔灵 +6% 强化技能使用几率"),
            ("T1", "4.5% 魔灵终极技能冷却回复速度"),
            ("T1", "+12% 魔灵终极技能伤害和终极技能造成的异常伤害"),
            ("T1", "额外 +(90-101)% 魔灵终极技能伤害和终极技能造成的异常伤害"));

        var rows = AdditionalStatCalculator.Calculate(list);
        Assert.Equal(19, rows[CalcAffixStatRow.DominancePerSecond].ResultValue, 6);
        Assert.Equal(6, rows[CalcAffixStatRow.EnhancedSkillChance].ResultValue, 6);
        Assert.Equal(4.5, rows[CalcAffixStatRow.UltimateSkillCooldownRecoverySpeed].ResultValue, 6);

        // 普通 12% 与额外 101%：实际 = (100 + 12) × 2.01 = 225.12 → 净增益 125.12%
        double expectedUltimate = (100 + 12) * (1 + 101.0 / 100.0) - 100;
        Assert.Equal(expectedUltimate, rows[CalcAffixStatRow.UltimateSkillDamage].ResultValue, 5);
        Assert.Equal(expectedUltimate, rows[CalcAffixStatRow.UltimateSkillAilmentDamage].ResultValue, 5);
    }

    [Fact]
    public void DamageBuffer_SumsPlayerAffixes_AndExcludesEnemyAndRecentConditional()
    {
        BuildAffixList list = ListOfLines(
            ("T1", "+3% 受伤缓冲"),
            ("T1", "+(24-28)% 受伤缓冲"),
            ("T1", "敌人 +20% 受伤缓冲"),
            ("T1", "如果最近 8 秒内有生命返还，+8% 受伤缓冲"));
        var rows = AdditionalStatCalculator.Calculate(list);
        Assert.Equal(31, rows[CalcAffixStatRow.DamageBuffer].ResultValue, 6);
    }

    [Fact]
    public void AvoidDamageChance_SumsAffixes_AndIncludesBlur()
    {
        BuildAffixList list = ListOfLines(
            ("T1", "1.5% 几率避免伤害"),
            ("T1", "+(12-16)% 几率避免伤害"),
            ("T1", "周围有普通敌人时， +15% 几率避免伤害"));
        // 无迷踪：1.5 + 16 + 15 = 32.5%
        var noBlur = AdditionalStatCalculator.Calculate(list);
        Assert.Equal(32.5, noBlur[CalcAffixStatRow.AvoidDamageChance].ResultValue, 6);

        // 启用迷踪（25% × 迷踪效果 100%）：32.5 + 25 = 57.5%
        var withBlur = AdditionalStatCalculator.Calculate(list, blurAvoidDamagePercent: 25);
        Assert.Equal(57.5, withBlur[CalcAffixStatRow.AvoidDamageChance].ResultValue, 6);
        Assert.Contains(withBlur[CalcAffixStatRow.AvoidDamageChance].Contributions,
            c => c.CustomLabel == "迷踪" && c.Value == 25);
    }

    [Fact]
    public void AvoidDamageChance_ReducesSurvivalDamageTaken()
    {
        BuildAffixList list = ListOf("+20% 几率避免伤害");
        CalculatorComputationResult baseline = CalculatorComputation.Compute(new CalculatorComputationInput(
            ListOf(), 95, 90, 100, 100, 100, Chromatic.Id, 0, Chromatic, 20, null));
        CalculatorComputationResult withAvoid = CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, Chromatic.Id, 0, Chromatic, 20, null));
        Assert.Equal(20, withAvoid.StatResults[CalcAffixStatRow.AvoidDamageChance].ResultValue, 6);
        Assert.True(withAvoid.SurvivalValue.AverageLethalDamage > baseline.SurvivalValue.AverageLethalDamage);
    }

    [Fact]
    public void Computation_ProducesAllAdditionalRows()
    {
        BuildAffixList list = ListOf("+15% 击退距离", "8% 的伤害优先抵扣魔力", "每秒统御值增加 2 点");
        CalculatorComputationResult result = CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, Chromatic.Id, 0, Chromatic, 20, null));
        Assert.Equal(15, result.StatResults[CalcAffixStatRow.KnockbackDistance].ResultValue, 6);
        Assert.Equal(8, result.StatResults[CalcAffixStatRow.ManaDamagePriority].ResultValue, 6);
        Assert.Equal(2, result.StatResults[CalcAffixStatRow.DominancePerSecond].ResultValue, 6);
    }
}
