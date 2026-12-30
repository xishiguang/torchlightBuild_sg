using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// T-13（R12）点燃 / 创伤 / 凋零概率：
/// 专属「+N% 点燃 / 创伤 / 凋零几率」+ 异常通用「+N% 几率造成伤害型异常状态 / 攻击造成伤害型异常状态的几率」；
/// 普通百分点加算、不封顶；基础 0；直击 / 持续显示角色条款，召唤物模式只显示召唤物条款合计（A10 / A11 / A13 / A14）。
/// </summary>
public class AilmentChanceTests
{
    private static readonly Skill Flames = SkillDatabase.Default.Find("Path_of_Flames")!;
    private static readonly Skill FireMagus = SkillDatabase.Default.Find("Summon_Fire_Magus")!;

    private static BuildAffixList ListOfLines(params (string Badge, string Text)[] items)
    {
        var lines = items.Select(i => new BuildAffixLine("前缀 1", i.Badge, "测试", i.Text, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("装备", "武器1", "测试物品", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static BuildAffixList ListOf(params string[] texts)
        => ListOfLines(texts.Select(t => ("T2", t)).ToArray());

    private static CalculatorComputationResult Compute(BuildAffixList list, Skill? skill, DamageCalcMode mode)
        => CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, skill?.Id, 0, skill, 20, null, CalcMode: mode));

    [Fact]
    public void SpecificAndGenericAffixes_AddUp_AndCanExceed100Percent()
    {
        BuildAffixList list = ListOf("+60% 点燃几率", "+30% 几率造成伤害型异常状态", "+50% 点燃几率");

        AilmentChanceResult result = AilmentChanceCalculator.Calculate(list);
        Assert.Equal(110, result.Role.Ignite.SpecificPercent, 6); // 60 + 50
        Assert.Equal(30, result.Role.Ignite.GenericPercent, 6);
        Assert.Equal(140, result.Role.Ignite.TotalPercent, 6);   // 超过 100%
        Assert.Equal(30, result.Role.Bleed.TotalPercent, 6);
        Assert.Equal(30, result.Role.Wither.TotalPercent, 6);
        Assert.Equal(0, result.Role.Bleed.SpecificPercent, 6);
        Assert.Equal(0, result.Summon.TotalPercent, 6);
        Assert.Equal(3, result.Role.Ignite.Contributions.Count); // 点燃专属两条 + 通用一条
        Assert.Single(result.Role.Bleed.Contributions);          // 仅通用
        Assert.Single(result.Role.Wither.Contributions);

        // 计算行：值文本不带正号、可超过 100%
        CalculatorComputationResult dot = Compute(list, Flames, DamageCalcMode.Dot);
        StatAffixResult ignite = dot.StatResults[CalcAffixStatRow.IgniteChance];
        Assert.Equal("140%", ignite.ValueText);
        Assert.Equal(140, ignite.ResultValue, 6);
        Assert.Equal("30%", dot.StatResults[CalcAffixStatRow.BleedChance].ValueText);
        Assert.Equal("30%", dot.StatResults[CalcAffixStatRow.WitherChance].ValueText);
    }

    [Fact]
    public void AttackAilmentChanceGeneric_AddsToAllThree_WithRangeUpperBound_AndZeroBaseline()
    {
        BuildAffixList list = ListOf("+(12-15)% 攻击造成伤害型异常状态的几率", "+50% 点燃几率");
        AilmentChanceResult result = AilmentChanceCalculator.Calculate(list);

        Assert.Equal(15, result.Role.Ignite.GenericPercent, 6);
        Assert.Equal(65, result.Role.Ignite.TotalPercent, 6);
        Assert.Equal(15, result.Role.Bleed.TotalPercent, 6);
        Assert.Equal(15, result.Role.Wither.TotalPercent, 6);

        AilmentChanceResult empty = AilmentChanceCalculator.Calculate(BuildAffixList.Empty);
        Assert.Equal(0, empty.Role.TotalPercent, 6);
        Assert.Equal(0, empty.Summon.TotalPercent, 6);
        CalculatorComputationResult dot = Compute(BuildAffixList.Empty, Flames, DamageCalcMode.Dot);
        Assert.Equal("0%", dot.StatResults[CalcAffixStatRow.IgniteChance].ValueText);
        Assert.Equal("0%", dot.StatResults[CalcAffixStatRow.BleedChance].ValueText);
        Assert.Equal("0%", dot.StatResults[CalcAffixStatRow.WitherChance].ValueText);
    }

    [Fact]
    public void RangeUpperBound_AndTalentPointsScaling_Apply()
    {
        BuildAffixList list = ListOfLines(
            ("T2", "+(41-50)% 点燃几率"),
            ("2/3 点", "+3% 创伤几率"),
            ("T2", "+(12-15)% 攻击造成伤害型异常状态的几率"));

        AilmentChanceResult result = AilmentChanceCalculator.Calculate(list);
        Assert.Equal(50, result.Role.Ignite.SpecificPercent, 6);
        Assert.Equal(15, result.Role.Ignite.GenericPercent, 6);
        Assert.Equal(65, result.Role.Ignite.TotalPercent, 6);

        // 天赋 2/3 点 → 3% × 2 = 6%，再加通用 15%
        Assert.Equal(6, result.Role.Bleed.SpecificPercent, 6);
        Assert.Equal(21, result.Role.Bleed.TotalPercent, 6);
        Assert.Equal(15, result.Role.Wither.TotalPercent, 6);
    }

    [Fact]
    public void ConditionalIgniteChance_IsExcluded_AsExemptAffix()
    {
        // 「对未点燃的敌人 +40% 点燃几率」列为无需实现词缀，不参与概率合计（docs/词缀库/无需实现.json）。
        AilmentChanceResult result = AilmentChanceCalculator.Calculate(ListOf("对未点燃的敌人 +40% 点燃几率"));
        Assert.Equal(0, result.Role.Ignite.TotalPercent, 6);
        Assert.Equal(0, result.Role.Bleed.TotalPercent, 6);
        Assert.Equal(0, result.Role.Wither.TotalPercent, 6);
    }

    [Theory]
    [InlineData("+(8-12)% 几率造成双倍创伤伤害")]
    [InlineData("+5% 几率避免元素异常状态")]
    [InlineData("造成点燃时，点燃有 100% 几率扩散到周围敌人")]
    [InlineData("每拥有 +2% 点燃、凋零、创伤几率，分别 +1% 点燃、凋零、创伤伤害")]
    [InlineData("+(15-40)% 几率额外造成一层凋零")]
    [InlineData("灵药技能持续期间，造成伤害时必定造成凋零")]
    [InlineData("+30% 几率造成元素异常状态时，+30% 几率获得兴奋屏障")]
    public void ExcludedTexts_DoNotContribute(string text)
    {
        AilmentChanceResult result = AilmentChanceCalculator.Calculate(ListOf(text));
        Assert.Equal(0, result.Role.TotalPercent, 6);
        Assert.Equal(0, result.Summon.TotalPercent, 6);
    }

    [Fact]
    public void SummonClauses_GoToSummonProfileOnly_AndDoNotMixWithRoleRows()
    {
        AilmentChanceResult generic = AilmentChanceCalculator.Calculate(ListOf("召唤物 +12% 几率造成伤害型异常状态"));
        Assert.Equal(0, generic.Role.TotalPercent, 6);
        Assert.Equal(12, generic.Summon.Ignite.TotalPercent, 6);
        Assert.Equal(12, generic.Summon.Bleed.TotalPercent, 6);
        Assert.Equal(12, generic.Summon.Wither.TotalPercent, 6);

        AilmentChanceResult specific = AilmentChanceCalculator.Calculate(ListOf("召唤物 +6% 点燃几率"));
        Assert.Equal(0, specific.Role.TotalPercent, 6);
        Assert.Equal(6, specific.Summon.Ignite.TotalPercent, 6);
        Assert.Equal(0, specific.Summon.Bleed.TotalPercent, 6);
        Assert.Equal(0, specific.Summon.Wither.TotalPercent, 6);

        // 同一行同时含角色 +3% 与召唤物 +6%：两侧互不混算；按模式二选一
        BuildAffixList mixed = ListOf("+3% 点燃几率\n召唤物 +6% 点燃几率");
        AilmentChanceResult both = AilmentChanceCalculator.Calculate(mixed);
        Assert.Equal(3, both.Role.Ignite.TotalPercent, 6);
        Assert.Equal(6, both.Summon.Ignite.TotalPercent, 6);
        Assert.Equal(3, both.ForMode(DamageCalcMode.Hit).Ignite.TotalPercent, 6);
        Assert.Equal(3, both.ForMode(DamageCalcMode.Dot).Ignite.TotalPercent, 6);
        Assert.Equal(6, both.ForMode(DamageCalcMode.Summon).Ignite.TotalPercent, 6);

        CalculatorComputationResult summon = Compute(mixed, FireMagus, DamageCalcMode.Summon);
        Assert.Equal("6%", summon.StatResults[CalcAffixStatRow.IgniteChance].ValueText);
        Assert.Equal("0%", summon.StatResults[CalcAffixStatRow.BleedChance].ValueText);
        Assert.Equal("0%", summon.StatResults[CalcAffixStatRow.WitherChance].ValueText);

        CalculatorComputationResult dot = Compute(mixed, Flames, DamageCalcMode.Dot);
        Assert.Equal("3%", dot.StatResults[CalcAffixStatRow.IgniteChance].ValueText);

        CalculatorComputationResult hit = Compute(mixed, Flames, DamageCalcMode.Hit);
        Assert.Equal("3%", hit.StatResults[CalcAffixStatRow.IgniteChance].ValueText);
    }

    [Fact]
    public void ThreeRows_AreShownInAllModes_WithRoleValues_ExceptSummonModeWhichShowsSummonOnly()
    {
        BuildAffixList roleList = ListOf("+60% 点燃几率", "+40% 创伤几率", "+20% 凋零几率", "+30% 几率造成伤害型异常状态");

        foreach (DamageCalcMode mode in new[] { DamageCalcMode.Hit, DamageCalcMode.Dot })
        {
            CalculatorComputationResult result = Compute(roleList, Flames, mode);
            Assert.Equal("90%", result.StatResults[CalcAffixStatRow.IgniteChance].ValueText);
            Assert.Equal("70%", result.StatResults[CalcAffixStatRow.BleedChance].ValueText);
            Assert.Equal("50%", result.StatResults[CalcAffixStatRow.WitherChance].ValueText);
        }

        // 召唤物模式（选了召唤技能）：仅有角色词缀，无召唤物条款 → 三行 0%（不显示角色值）
        CalculatorComputationResult summon = Compute(roleList, FireMagus, DamageCalcMode.Summon);
        Assert.Equal("0%", summon.StatResults[CalcAffixStatRow.IgniteChance].ValueText);
        Assert.Equal("0%", summon.StatResults[CalcAffixStatRow.BleedChance].ValueText);
        Assert.Equal("0%", summon.StatResults[CalcAffixStatRow.WitherChance].ValueText);
    }

    [Fact]
    public void SummonChance_CanAlsoExceed100Percent()
    {
        BuildAffixList list = ListOf("召唤物 +60% 点燃几率\n召唤物 +60% 几率造成伤害型异常状态");
        AilmentChanceResult result = AilmentChanceCalculator.Calculate(list);
        Assert.Equal(120, result.Summon.Ignite.TotalPercent, 6);
        Assert.Equal(60, result.Summon.Bleed.TotalPercent, 6);
        Assert.Equal(0, result.Role.TotalPercent, 6);

        CalculatorComputationResult summon = Compute(list, FireMagus, DamageCalcMode.Summon);
        Assert.Equal("120%", summon.StatResults[CalcAffixStatRow.IgniteChance].ValueText);
        Assert.Equal("60%", summon.StatResults[CalcAffixStatRow.BleedChance].ValueText);
    }
}
