using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 战吼三行（其他分组）：
/// 战吼技能冷却回复速度 / 战吼技能的效果（(100 + 普通%) × 额外乘区，行值显示净增益）；
/// 战吼至少影响的敌人数量（固定加值合计；影响上限默认 8，核心天赋「大象无形」翻倍为 16，超过上限行内显示）。
/// </summary>
public class WarcryAffixTests
{
    private static readonly Skill WarcrySkill = SkillDatabase.Default.Find("Raging_Warcry")
        ?? SkillDatabase.Default.Find("Resurrection_Warcry")!;

    private static BuildAffixList ListOfLines(params (string Badge, string Text)[] items)
    {
        var lines = items.Select(i => new BuildAffixLine("前缀 1", i.Badge, "测试", i.Text, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("天赋", "中型天赋", "测试天赋", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static BuildAffixList ListOf(params string[] texts)
        => ListOfLines(texts.Select(t => ("T1", t)).ToArray());

    private static IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> Calc(BuildAffixList list)
        => AffixStatCalculator.Calculate(list, 100, 100, 100, WarcrySkill, 20);

    [Fact]
    public void WarcryPercentRows_SumNormalAndMultiplyExtra()
    {
        BuildAffixList list = ListOfLines(
            ("3/3 点", "+5% 战吼技能冷却回复速度"),
            ("T1", "+(24-29)% 战吼技能冷却回复速度"),
            ("T1", "额外 +(21-24)% 战吼技能冷却回复速度"),
            ("T1", "+6% 战吼技能的效果"),
            ("T1", "+(72-81)% 战吼技能的效果"),
            ("T1", "额外 +9% 战吼技能的效果"));

        var rows = Calc(list);

        // 冷却：普通 = 5 × 3 + 29 = 44%；额外 ×1.24 → 实际 144% × 1.24 = 178.56%，行值净增益 78.56%
        StatAffixResult cd = rows[CalcAffixStatRow.WarcryCooldownRecoverySpeed];
        Assert.Equal(44, cd.FlatTotal, 6);
        Assert.Equal(1.24, cd.ExtraFactor, 6);
        Assert.Equal((100 + 44) * 1.24 - 100, cd.ResultValue, 6);
        Assert.Equal(3, cd.Contributions.Count);

        // 效果：普通 = 6 + 81 = 87%；额外 ×1.09 → 实际 187% × 1.09 = 203.83%，行值净增益 103.83%
        StatAffixResult effect = rows[CalcAffixStatRow.WarcryEffect];
        Assert.Equal(87, effect.FlatTotal, 6);
        Assert.Equal(1.09, effect.ExtraFactor, 6);
        Assert.Equal((100 + 87) * 1.09 - 100, effect.ResultValue, 6);
    }

    [Fact]
    public void WarcryMinEnemyCount_SumsFlatAndReportsCap()
    {
        // 默认上限 8：+4 + +6 = 10 → 超过上限并在行值文本中显示
        var rows = Calc(ListOf("+4 战吼至少影响的敌人数量", "勇者的悼言\n+6 战吼至少影响的敌人数量"));
        StatAffixResult count = rows[CalcAffixStatRow.WarcryMinEnemyCount];
        Assert.Equal(10, count.ResultValue, 6);
        Assert.Contains("上限 8", count.ValueText);
        Assert.Contains("超过上限", count.ValueText);
        Assert.Contains("8", count.PercentTotalText);

        // 区间取上限 + 天赋点数放大：+(7-9) × 2 = 18
        var scaled = Calc(ListOfLines(("2/3 点", "每释放一个不同的战吼，+(7-9) 战吼至少影响的敌人数量， 持续 8 秒")));
        Assert.Equal(18, scaled[CalcAffixStatRow.WarcryMinEnemyCount].ResultValue, 6);
    }

    [Fact]
    public void ElephantForm_DoublesCapToSixteen()
    {
        BuildAffixList withElephant = ListOf(
            "+4 战吼至少影响的敌人数量",
            "+6 战吼至少影响的敌人数量",
            "战吼技能的影响上限变为 2 倍\n+66% 战吼技能范围");
        StatAffixResult under = Calc(withElephant)[CalcAffixStatRow.WarcryMinEnemyCount];
        Assert.Equal(10, under.ResultValue, 6);
        Assert.Contains("上限 16", under.ValueText);
        Assert.DoesNotContain("超过上限", under.ValueText);
        Assert.Contains("×2", under.PercentTotalText);

        // 超过 16：+4 + +6 + +(7-9) 上限 9 = 19 → 超过上限 16
        BuildAffixList over = ListOf(
            "+4 战吼至少影响的敌人数量",
            "+6 战吼至少影响的敌人数量",
            "每释放一个不同的战吼，+(7-9) 战吼至少影响的敌人数量， 持续 8 秒",
            "战吼技能的影响上限变为 2 倍");
        StatAffixResult overRow = Calc(over)[CalcAffixStatRow.WarcryMinEnemyCount];
        Assert.Equal(19, overRow.ResultValue, 6);
        Assert.Contains("上限 16", overRow.ValueText);
        Assert.Contains("超过上限", overRow.ValueText);
    }

    [Fact]
    public void UnrelatedWarcryTexts_DoNotLeakIntoRows()
    {
        BuildAffixList list = ListOf(
            "+3 战吼技能充能点数上限",
            "+(120-180)% 战吼范围",
            "战吼技能每影响一个敌人，额外 +1% 本次战吼的持续时间",
            "如果最近 8 秒内释放过战吼技能，额外 +8% 攻击伤害");
        var rows = Calc(list);
        Assert.Equal(0, rows[CalcAffixStatRow.WarcryCooldownRecoverySpeed].ResultValue, 6);
        Assert.Equal(0, rows[CalcAffixStatRow.WarcryEffect].ResultValue, 6);
        Assert.Equal(0, rows[CalcAffixStatRow.WarcryMinEnemyCount].ResultValue, 6);
    }

    [Fact]
    public void WarcryRows_AreProducedInComputation()
    {
        BuildAffixList list = ListOf("+10% 战吼技能冷却回复速度", "+6% 战吼技能的效果", "+4 战吼至少影响的敌人数量");
        CalculatorComputationResult result = CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, WarcrySkill.Id, 0, WarcrySkill, 20, null));
        Assert.Equal(10, result.StatResults[CalcAffixStatRow.WarcryCooldownRecoverySpeed].ResultValue, 6);
        Assert.Equal(6, result.StatResults[CalcAffixStatRow.WarcryEffect].ResultValue, 6);
        Assert.Equal(4, result.StatResults[CalcAffixStatRow.WarcryMinEnemyCount].ResultValue, 6);
    }
}
