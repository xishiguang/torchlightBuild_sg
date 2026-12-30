using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>「每 6 点智慧，+1 点魔力」词缀：按当前智慧折算固定魔力。</summary>
public class ManaPerIntelligenceTests
{
    private static readonly Skill Chromatic = SkillDatabase.Default.Find("Chromatic_Shot")!;

    private static BuildAffixList ListOf(params string[] texts)
    {
        var lines = texts.Select(t => new BuildAffixLine("前缀 1", "T1", "测试", t, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("装备", "武器1", "测试物品", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    [Fact]
    public void ManaPerIntelligence_AddsFloorIntelligenceOver6()
    {
        BuildAffixList list = ListOf("每 6 点智慧， +1 点魔力");
        ManaCalculationResult r13 = ManaCalculator.Calculate(1, list, intelligence: 13);
        Assert.Equal(2, r13.FlatTotal, 6); // floor(13/6) = 2
        ManaCalculationResult r18 = ManaCalculator.Calculate(1, list, intelligence: 18);
        Assert.Equal(3, r18.FlatTotal, 6);
        ManaCalculationResult r0 = ManaCalculator.Calculate(1, list, intelligence: 0);
        Assert.Equal(0, r0.FlatTotal, 6);
    }

    [Fact]
    public void Computation_UsesAttributeIntelligence_ForManaPerIntelligence()
    {
        BuildAffixList withInt = ListOf("+30 智慧", "每 6 点智慧， +1 点魔力");
        CalculatorComputationResult with = CalculatorComputation.Compute(new CalculatorComputationInput(
            withInt, 95, 90, 100, 100, 100, Chromatic.Id, 0, Chromatic, 20, null));
        Assert.Equal(130, with.StatResults[CalcAffixStatRow.Intelligence].ResultValue, 6); // 基础 100 + 30
        Assert.Equal(21, with.Mana.FlatTotal, 6); // floor(130/6) = 21
        Assert.Contains(with.Mana.Contributions, c => c.Text.Contains("每 6 点智慧", StringComparison.Ordinal));
    }
}
