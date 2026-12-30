using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 计算页「其他」新增魔灵之源效果 / 贯注速度两行：
/// 统计对应词缀合计（区间取上限、天赋按点数放大、额外乘区独立相乘），并计入当前所选技能的有效辅助技能
/// （「被辅助技能 +N% 提供的魔灵之源效果」「被辅助技能 +N% 贯注速度」，按辅助有效等级与轮换覆盖率折算）。
/// </summary>
public class SpiritSourceChannelCalculatorTests
{
    private static readonly Skill Chromatic = SkillDatabase.Default.Find("Chromatic_Shot")!;
    private static readonly Skill FocusAcceleration = SkillDatabase.Default.Find("Focus_Acceleration")!;
    private static readonly Skill FriendOfSpiritMagi = SkillDatabase.Default.Find("Friend_of_Spirit_Magi")!;
    private static readonly Skill PreciseSuperpower = SkillDatabase.Default.Find("Precise_Superpower")!;

    private static BuildAffixList ListOfLines(params (string Badge, string Text)[] items)
    {
        var lines = items.Select(i => new BuildAffixLine("前缀 1", i.Badge, "测试", i.Text, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("装备", "武器1", "测试物品", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static BuildAffixList ListOf(params string[] texts)
        => ListOfLines(texts.Select(t => ("T1", t)).ToArray());

    [Fact]
    public void SpiritSourceAffixes_SumRangeUpper_AndMultiplyExtra()
    {
        BuildAffixList list = ListOfLines(
            ("T1", "+(18-23)% 魔灵之源效果"),
            ("T1", "+4% 魔灵之源效果"),
            ("T1", "额外 +30% 魔灵之源效果"));
        var rows = SpiritSourceChannelCalculator.Calculate(list);
        StatAffixResult row = rows[CalcAffixStatRow.SpiritSourceEffect];

        Assert.Equal(27, row.FlatTotal, 6); // 23 + 4
        Assert.Equal(1.3, row.ExtraFactor, 6);
        Assert.Equal((100 + 27) * 1.3 - 100, row.ResultValue, 6);
        Assert.Equal(3, row.Contributions.Count);
        Assert.Contains(row.Contributions, c => c.Kind == StatAffixContributionKind.Extra && c.Value == 30);
    }

    [Fact]
    public void ChannelSpeedAffixes_SumRangeUpper_AndTalentPoints()
    {
        BuildAffixList list = ListOfLines(
            ("T1", "+(25-32)% 贯注速度"),
            ("T1", "4.5% 贯注速度"),
            ("3/3 点", "+9% 贯注速度"));
        var rows = SpiritSourceChannelCalculator.Calculate(list);
        StatAffixResult row = rows[CalcAffixStatRow.ChannelSpeed];

        // 32 + 4.5 + 9×3 = 63.5
        Assert.Equal(63.5, row.FlatTotal, 6);
        Assert.Equal(63.5, row.ResultValue, 6);
        Assert.Equal(3, row.Contributions.Count);
    }

    [Fact]
    public void SelectedSkillSupports_AreIncludedInRows_WithLevelAndCoverage()
    {
        BuildAffixList global = ListOf("+10% 魔灵之源效果", "+20% 贯注速度");

        var supports = new[]
        {
            new EffectiveSupport(FocusAcceleration, 20),
            new EffectiveSupport(FriendOfSpiritMagi, 20),
            new EffectiveSupport(PreciseSuperpower, 20),
        };
        var rows = SpiritSourceChannelCalculator.Calculate(global, supports);

        // 魔灵之源：词缀 10 + 魔灵之友 55 + 精密 超能共生 52 = 117
        StatAffixResult spirit = rows[CalcAffixStatRow.SpiritSourceEffect];
        Assert.Equal(117, spirit.ResultValue, 6);
        Assert.Contains(spirit.Contributions, c => c.ItemTitle == "辅助 · 魔灵之友" && c.Value == 55 && c.TierBadge == "Lv.20");
        Assert.Contains(spirit.Contributions, c => c.ItemTitle == "辅助 · 精密 超能共生" && c.Value == 52);
        Assert.Contains(spirit.Contributions, c => c.ItemTitle == "测试物品" && c.Value == 10);

        // 贯注速度：词缀 20 + 贯注强化 75 = 95
        StatAffixResult channel = rows[CalcAffixStatRow.ChannelSpeed];
        Assert.Equal(95, channel.ResultValue, 6);
        Assert.Contains(channel.Contributions, c => c.ItemTitle == "辅助 · 贯注强化" && c.Value == 75 && c.TierBadge == "Lv.20");
        Assert.Contains(channel.Contributions, c => c.ItemTitle == "测试物品" && c.Value == 20);

        // 轮换 50% 覆盖率：辅助数值按期望值 ×0.5
        var rotational = new[] { new EffectiveSupport(FocusAcceleration, 20, Coverage: 0.5) };
        StatAffixResult half = SpiritSourceChannelCalculator.Calculate(ListOf(), rotational)[CalcAffixStatRow.ChannelSpeed];
        Assert.Equal(37.5, half.ResultValue, 6);
        Assert.Contains(half.Contributions, c => c.Value == 37.5 && c.TierBadge.Contains("轮换 50% 覆盖率"));
    }

    [Fact]
    public void Computation_IncludesSelectedSkillSupports_AndOnlySelected()
    {
        BuildAffixList list = ListOf("+10% 魔灵之源效果", "+20% 贯注速度");
        CalculatorComputationResult withSupports = CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, Chromatic.Id, 0, Chromatic, 20, null,
            SelectedSkillSupports: new[] { (FocusAcceleration, 20), (FriendOfSpiritMagi, 20) }));
        Assert.Equal(65, withSupports.StatResults[CalcAffixStatRow.SpiritSourceEffect].ResultValue, 6); // 10 + 55
        Assert.Equal(95, withSupports.StatResults[CalcAffixStatRow.ChannelSpeed].ResultValue, 6);     // 20 + 75
        Assert.Contains(withSupports.StatResults[CalcAffixStatRow.ChannelSpeed].Contributions,
            c => c.ItemTitle == "辅助 · 贯注强化");

        // 未挂载辅助时只统计词缀
        CalculatorComputationResult withoutSupports = CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, Chromatic.Id, 0, Chromatic, 20, null));
        Assert.Equal(10, withoutSupports.StatResults[CalcAffixStatRow.SpiritSourceEffect].ResultValue, 6);
        Assert.Equal(20, withoutSupports.StatResults[CalcAffixStatRow.ChannelSpeed].ResultValue, 6);
        Assert.DoesNotContain(withoutSupports.StatResults[CalcAffixStatRow.ChannelSpeed].Contributions,
            c => c.ItemTitle.StartsWith("辅助 ·", StringComparison.Ordinal));
    }
}
