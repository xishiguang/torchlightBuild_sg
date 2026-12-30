using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 负面状态免疫 / 百分比避免（2026-12-30 需求）：
/// 计算页「免疫」分组 12 行（冰结 / 冰封 / 瘫痪 / 击退 / 虚弱 / 减速 / 嘲讽 / 致盲 / 点燃 / 麻痹 / 凋零 / 创伤）；
/// 完全免疫或百分比避免合计 ≥ 100% 显示「免疫」，否则显示百分比；不计入生存与秒伤。
/// </summary>
public class ImmunityCalculatorTests
{
    private static readonly Skill Chromatic = SkillDatabase.Default.Find("Chromatic_Shot")!;

    private static BuildAffixList ListOfLines(params (string Badge, string Text)[] items)
    {
        var lines = items.Select(i => new BuildAffixLine("前缀 1", i.Badge, "测试", i.Text, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("装备", "头盔", "测试装备", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static BuildAffixList ListOf(params string[] texts)
        => ListOfLines(texts.Select(t => ("T1", t)).ToArray());

    [Fact]
    public void FullImmunity_DirectAndGenericGroups()
    {
        ImmunityResult element = ImmunityCalculator.Calculate(ListOf("免疫元素异常状态"));
        Assert.True(element[NegativeStatusKind.Ignite].IsImmune);
        Assert.True(element[NegativeStatusKind.Frostbite].IsImmune);
        Assert.True(element[NegativeStatusKind.Freeze].IsImmune);
        Assert.True(element[NegativeStatusKind.Paralysis].IsImmune);
        Assert.False(element[NegativeStatusKind.Wither].IsImmune);
        Assert.False(element[NegativeStatusKind.Trauma].IsImmune);
        Assert.False(element[NegativeStatusKind.Slow].IsImmune);

        ImmunityResult control = ImmunityCalculator.Calculate(ListOf("免疫控制类状态"));
        foreach (NegativeStatusKind k in new[]
        {
            NegativeStatusKind.Frostbite, NegativeStatusKind.Freeze, NegativeStatusKind.Stun, NegativeStatusKind.Knockback,
            NegativeStatusKind.Weakness, NegativeStatusKind.Slow, NegativeStatusKind.Taunt, NegativeStatusKind.Blind,
        })
        {
            Assert.True(control[k].IsImmune, k.ToString());
        }
        Assert.False(control[NegativeStatusKind.Ignite].IsImmune);
        Assert.False(control[NegativeStatusKind.Paralysis].IsImmune);
        Assert.False(control[NegativeStatusKind.Wither].IsImmune);
        Assert.False(control[NegativeStatusKind.Trauma].IsImmune);

        ImmunityResult ailment = ImmunityCalculator.Calculate(ListOf("免疫异常状态"));
        foreach (NegativeStatusKind k in new[]
        {
            NegativeStatusKind.Ignite, NegativeStatusKind.Frostbite, NegativeStatusKind.Freeze,
            NegativeStatusKind.Paralysis, NegativeStatusKind.Wither, NegativeStatusKind.Trauma,
        })
        {
            Assert.True(ailment[k].IsImmune, k.ToString());
        }
        Assert.False(ailment[NegativeStatusKind.Stun].IsImmune);
        Assert.False(ailment[NegativeStatusKind.Curse].IsImmune);

        ImmunityResult all = ImmunityCalculator.Calculate(ListOf("免疫负面状态"));
        foreach (NegativeStatusKind k in Enum.GetValues<NegativeStatusKind>())
        {
            Assert.True(all[k].IsImmune, k.ToString());
        }

        ImmunityResult list = ImmunityCalculator.Calculate(ListOf("免疫创伤、点燃和凋零", "免疫致盲\n免疫瘫痪"));
        Assert.True(list[NegativeStatusKind.Trauma].IsImmune);
        Assert.True(list[NegativeStatusKind.Ignite].IsImmune);
        Assert.True(list[NegativeStatusKind.Wither].IsImmune);
        Assert.True(list[NegativeStatusKind.Blind].IsImmune);
        Assert.True(list[NegativeStatusKind.Stun].IsImmune);
        Assert.False(list[NegativeStatusKind.Slow].IsImmune);
    }

    [Fact]
    public void PercentageAvoid_SumsRangeUpper_AndReachesImmunityAt100()
    {
        ImmunityResult partial = ImmunityCalculator.Calculate(ListOf("+(26-30)% 几率避免元素异常状态"));
        Assert.Equal(30, partial[NegativeStatusKind.Ignite].AvoidPercent, 6);
        Assert.Equal("30%", partial[NegativeStatusKind.Ignite].ValueText);
        Assert.Equal(30, partial[NegativeStatusKind.Ignite].ResultValue, 6);
        Assert.Equal(30, partial[NegativeStatusKind.Frostbite].AvoidPercent, 6);
        Assert.Equal(30, partial[NegativeStatusKind.Freeze].AvoidPercent, 6);
        Assert.Equal(30, partial[NegativeStatusKind.Paralysis].AvoidPercent, 6);
        Assert.Equal(0, partial[NegativeStatusKind.Wither].AvoidPercent, 6);
        Assert.False(partial[NegativeStatusKind.Ignite].IsImmune);

        ImmunityResult full = ImmunityCalculator.Calculate(ListOf("+(26-30)% 几率避免元素异常状态", "+70% 几率避免元素异常状态"));
        Assert.Equal(100, full[NegativeStatusKind.Ignite].AvoidPercent, 6);
        Assert.True(full[NegativeStatusKind.Ignite].IsImmune);
        Assert.Equal("免疫", full[NegativeStatusKind.Ignite].ValueText);
        Assert.Equal(100, full[NegativeStatusKind.Ignite].ResultValue, 6);

        // 天赋按点数放大：3/3 点 × 3% = 9%
        ImmunityResult scaled = ImmunityCalculator.Calculate(
            ListOfLines(("3/3 点", "+3% 几率避免元素异常状态")));
        Assert.Equal(9, scaled[NegativeStatusKind.Ignite].AvoidPercent, 6);
        Assert.Equal("9%", scaled[NegativeStatusKind.Ignite].ValueText);
    }

    [Fact]
    public void SummonOrEnemyOwnedImmunity_IsExcluded_ButYouAndSummonIncluded()
    {
        ImmunityResult summon = ImmunityCalculator.Calculate(ListOf("召唤物免疫冰结和冰封"));
        foreach (NegativeStatusKind k in Enum.GetValues<NegativeStatusKind>())
        {
            Assert.False(summon[k].IsImmune, k.ToString());
        }

        ImmunityResult enemy = ImmunityCalculator.Calculate(ListOf("受到地面持续伤害的敌人免疫异常状态"));
        foreach (NegativeStatusKind k in Enum.GetValues<NegativeStatusKind>())
        {
            Assert.False(enemy[k].IsImmune, k.ToString());
        }

        ImmunityResult both = ImmunityCalculator.Calculate(ListOf("同时受到磐石之源和腐化之源影响时，你和召唤物免疫凋零和创伤"));
        Assert.True(both[NegativeStatusKind.Wither].IsImmune);
        Assert.True(both[NegativeStatusKind.Trauma].IsImmune);
        Assert.False(both[NegativeStatusKind.Ignite].IsImmune);

        ImmunityResult youAndSummonElement = ImmunityCalculator.Calculate(ListOf("你和召唤物免疫元素异常"));
        Assert.True(youAndSummonElement[NegativeStatusKind.Ignite].IsImmune);
        Assert.True(youAndSummonElement[NegativeStatusKind.Frostbite].IsImmune);
    }

    [Fact]
    public void EffectiveErosionResistanceConversion_ScalesAvoidPercent()
    {
        BuildAffixList list = ListOf("每有 1% 有效腐蚀抗性，+1% 几率避免元素异常状态");
        ImmunityResult zero = ImmunityCalculator.Calculate(list, 0);
        Assert.Equal(0, zero[NegativeStatusKind.Ignite].AvoidPercent, 6);

        ImmunityResult res35 = ImmunityCalculator.Calculate(list, 35);
        Assert.Equal(35, res35[NegativeStatusKind.Ignite].AvoidPercent, 6);
        Assert.Equal(35, res35[NegativeStatusKind.Paralysis].AvoidPercent, 6);
        Assert.Equal("35%", res35[NegativeStatusKind.Ignite].ValueText);

        ImmunityResult res100 = ImmunityCalculator.Calculate(list, 100);
        Assert.Equal("免疫", res100[NegativeStatusKind.Ignite].ValueText);
        Assert.True(res100[NegativeStatusKind.Ignite].IsImmune);
    }

    [Fact]
    public void CurseRow_AdaptsImmunityAndCurseEffectTakenReduction()
    {
        ImmunityResult immune = ImmunityCalculator.Calculate(ListOf("免疫诅咒"));
        Assert.True(immune[NegativeStatusKind.Curse].IsImmune);
        Assert.Equal("免疫", immune[NegativeStatusKind.Curse].ValueText);

        // (-60--40)% 受到诅咒效果：按最大降幅 60% 计入，显示 60%
        ImmunityResult range = ImmunityCalculator.Calculate(ListOf("(-60--40)% 受到诅咒效果"));
        Assert.Equal(60, range[NegativeStatusKind.Curse].AvoidPercent, 6);
        Assert.Equal("60%", range[NegativeStatusKind.Curse].ValueText);
        Assert.False(range[NegativeStatusKind.Curse].IsImmune);

        ImmunityResult single = ImmunityCalculator.Calculate(ListOf("-95% 受到诅咒效果"));
        Assert.Equal(95, single[NegativeStatusKind.Curse].AvoidPercent, 6);
        Assert.Equal("95%", single[NegativeStatusKind.Curse].ValueText);

        // 多条合计达到 100% → 显示「免疫」
        ImmunityResult reached = ImmunityCalculator.Calculate(ListOf("(-60--40)% 受到诅咒效果", "-50% 受到诅咒效果"));
        Assert.Equal(110, reached[NegativeStatusKind.Curse].AvoidPercent, 6);
        Assert.Equal("免疫", reached[NegativeStatusKind.Curse].ValueText);
        Assert.True(reached[NegativeStatusKind.Curse].IsImmune);

        // 「免疫控制类状态和诅咒」同时计入控制类状态与诅咒
        ImmunityResult combined = ImmunityCalculator.Calculate(ListOf("免疫控制类状态和诅咒"));
        Assert.True(combined[NegativeStatusKind.Curse].IsImmune);
        Assert.True(combined[NegativeStatusKind.Stun].IsImmune);

        // 施加诅咒 / 提高诅咒效果（+25% 诅咒效果）与敌人受到诅咒不计入角色诅咒行
        ImmunityResult notCounted = ImmunityCalculator.Calculate(ListOf("+25% 诅咒效果", "周围 15 米内敌人受到 20 级不祥诅咒"));
        Assert.Equal(0, notCounted[NegativeStatusKind.Curse].AvoidPercent, 6);
        Assert.False(notCounted[NegativeStatusKind.Curse].IsImmune);
    }

    [Fact]
    public void AllThirteenRows_AreProducedWithExpectedNames()
    {
        ImmunityResult result = ImmunityCalculator.Calculate(ListOf());
        var rows = ImmunityCalculator.BuildRows(result);
        Assert.Equal(13, rows.Count);
        Assert.Equal("冰结", rows[CalcAffixStatRow.ImmuneFrostbite].Name);
        Assert.Equal("冰封", rows[CalcAffixStatRow.ImmuneFreeze].Name);
        Assert.Equal("瘫痪", rows[CalcAffixStatRow.ImmuneStun].Name);
        Assert.Equal("击退", rows[CalcAffixStatRow.ImmuneKnockback].Name);
        Assert.Equal("虚弱", rows[CalcAffixStatRow.ImmuneWeakness].Name);
        Assert.Equal("减速", rows[CalcAffixStatRow.ImmuneSlow].Name);
        Assert.Equal("嘲讽", rows[CalcAffixStatRow.ImmuneTaunt].Name);
        Assert.Equal("致盲", rows[CalcAffixStatRow.ImmuneBlind].Name);
        Assert.Equal("点燃", rows[CalcAffixStatRow.ImmuneIgnite].Name);
        Assert.Equal("麻痹", rows[CalcAffixStatRow.ImmuneParalysis].Name);
        Assert.Equal("凋零", rows[CalcAffixStatRow.ImmuneWither].Name);
        Assert.Equal("创伤", rows[CalcAffixStatRow.ImmuneTrauma].Name);
        Assert.Equal("诅咒", rows[CalcAffixStatRow.ImmuneCurse].Name);
        Assert.All(rows.Values, r => Assert.Equal("0%", r.ValueText));
    }

    [Fact]
    public void Immunity_DoesNotAffectDpsOrSurvival()
    {
        BuildAffixList baseline = ListOf();
        BuildAffixList withImmunity = ListOf(
            "免疫元素异常状态", "免疫控制类状态", "免疫点燃", "免疫创伤",
            "+(79-85)% 几率避免元素异常状态", "+35% 几率避免元素异常状态");

        CalculatorComputationResult baseResult = CalculatorComputation.Compute(new CalculatorComputationInput(
            baseline, 95, 90, 100, 100, 100, Chromatic.Id, 0, Chromatic, 20, null));
        CalculatorComputationResult result = CalculatorComputation.Compute(new CalculatorComputationInput(
            withImmunity, 95, 90, 100, 100, 100, Chromatic.Id, 0, Chromatic, 20, null));

        Assert.Equal(baseResult.Dps!.TotalDps, result.Dps!.TotalDps, 6);
        Assert.Equal(baseResult.SurvivalValue.AverageLethalDamage, result.SurvivalValue.AverageLethalDamage, 6);
        Assert.Equal(baseResult.Life.RoundedMaxLife, result.Life.RoundedMaxLife);
        Assert.Equal(baseResult.Shield.RoundedMaxShield, result.Shield.RoundedMaxShield);

        // 行结果：完全免疫 + 百分比合计 120% → 免疫
        Assert.Equal("免疫", result.StatResults[CalcAffixStatRow.ImmuneIgnite].ValueText);
        Assert.Equal("免疫", result.StatResults[CalcAffixStatRow.ImmuneStun].ValueText);
        Assert.Equal("免疫", result.StatResults[CalcAffixStatRow.ImmuneTrauma].ValueText);
        Assert.Equal("免疫", result.StatResults[CalcAffixStatRow.ImmuneFrostbite].ValueText);
        Assert.Equal("0%", result.StatResults[CalcAffixStatRow.ImmuneWither].ValueText);
    }
}
