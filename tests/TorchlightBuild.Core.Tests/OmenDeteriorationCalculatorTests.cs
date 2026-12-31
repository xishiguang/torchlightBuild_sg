using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 计算页「其他」新增恶兆累计效率 / 恶化几率两行：
/// 恶兆累计效率按 (100 + 普通合计) × 额外乘区显示净增益；恶化几率按百分点合计（区间取上限、天赋点数放大、不封顶）。
/// </summary>
public class OmenDeteriorationCalculatorTests
{
    private static readonly Skill Chromatic = SkillDatabase.Default.Find("Chromatic_Shot")!;

    private static BuildAffixList ListOfLines(params (string Badge, string Text)[] items)
    {
        var lines = items.Select(i => new BuildAffixLine("前缀 1", i.Badge, "测试", i.Text, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("装备", "项链", "测试物品", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static BuildAffixList ListOf(params string[] texts)
        => ListOfLines(texts.Select(t => ("T1", t)).ToArray());

    [Fact]
    public void OmenEfficiency_SumRangeUpper_AndMultiplyExtra()
    {
        BuildAffixList list = ListOfLines(
            ("T1", "+6% 恶兆累计效率"),
            ("T1", "+(75-85)% 恶兆累计效率"),
            ("T1", "额外 +30% 恶兆累计效率"));
        StatAffixResult row = OmenDeteriorationCalculator.Calculate(list)[CalcAffixStatRow.OmenAccumulationEfficiency];
        Assert.Equal(91, row.FlatTotal, 6); // 6 + 85
        Assert.Equal(1.3, row.ExtraFactor, 6);
        Assert.Equal((100 + 91) * 1.3 - 100, row.ResultValue, 6);
        Assert.Equal(3, row.Contributions.Count);
        Assert.Contains(row.Contributions, c => c.Kind == StatAffixContributionKind.Extra && c.Value == 30);
    }

    [Fact]
    public void OmenEfficiency_NegativeValue_ReducesNetGain()
    {
        BuildAffixList list = ListOf("-50% 恶兆累计效率", "+30% 恶兆累计效率");
        StatAffixResult row = OmenDeteriorationCalculator.Calculate(list)[CalcAffixStatRow.OmenAccumulationEfficiency];
        Assert.Equal(-20, row.ResultValue, 6);
        Assert.Equal("-20%", row.ValueText);
    }

    [Fact]
    public void DeteriorationChance_SumsPercent_WithRangeUpperAndTalentPoints_NoCap()
    {
        BuildAffixList list = ListOfLines(
            ("T1", "+4% 恶化几率"),
            ("T1", "+(49-54)% 恶化几率"),
            ("3/3 点", "+8% 恶化几率"));
        StatAffixResult row = OmenDeteriorationCalculator.Calculate(list)[CalcAffixStatRow.DeteriorationChance];
        Assert.Equal(4 + 54 + 24, row.ResultValue, 6); // 82%
        Assert.Equal("82%", row.ValueText);
        Assert.Equal(3, row.Contributions.Count);

        // 上限 100%，超出显示溢出值
        StatAffixResult over = OmenDeteriorationCalculator.Calculate(ListOf("+50% 恶化几率", "+(49-54)% 恶化几率"))
            [CalcAffixStatRow.DeteriorationChance];
        Assert.Equal(100, over.ResultValue, 6);
        Assert.Equal("100%(超出+4%)", over.ValueText);
    }

    [Fact]
    public void ExcludedDeteriorationTexts_DoNotContribute()
    {
        BuildAffixList list = ListOf(
            "10% 几率额外造成 1 层恶化",
            "额外 -15% 恶化持续时间",
            "+8% 恶化伤害",
            "对腐蚀伤害加成的 20% 同样作用于恶化伤害，上限 +40%",
            "召唤物 +20% 恶化几率",
            "敌人受到 +30% 恶化几率");
        StatAffixResult chance = OmenDeteriorationCalculator.Calculate(list)[CalcAffixStatRow.DeteriorationChance];
        Assert.Equal(0, chance.ResultValue, 6);
        Assert.Empty(chance.Contributions);

        StatAffixResult omen = OmenDeteriorationCalculator.Calculate(list)[CalcAffixStatRow.OmenAccumulationEfficiency];
        Assert.Equal(0, omen.ResultValue, 6);
    }

    [Fact]
    public void Computation_ProducesOmenAndDeteriorationRows()
    {
        BuildAffixList list = ListOf("+30% 恶兆累计效率", "+50% 恶化几率");
        CalculatorComputationResult result = CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, Chromatic.Id, 0, Chromatic, 20, null));
        Assert.Equal(30, result.StatResults[CalcAffixStatRow.OmenAccumulationEfficiency].ResultValue, 6);
        Assert.Equal(50, result.StatResults[CalcAffixStatRow.DeteriorationChance].ResultValue, 6);
        Assert.Equal("50%", result.StatResults[CalcAffixStatRow.DeteriorationChance].ValueText);
    }
}
