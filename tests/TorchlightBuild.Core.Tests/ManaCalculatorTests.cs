using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using Xunit;

namespace TorchlightBuild.Core.Tests;

public class ManaCalculatorTests
{
    private static BuildAffixList ListOf(params (string Slot, string Badge, string Name, string Text)[] lines)
    {
        var group = new BuildAffixGroup(
            SourceTab: "装备",
            SourceBadge: "戒指",
            ItemTitle: "戒指 · 测试戒指",
            ItemSubtitle: "",
            AccentHex: "#FFFFFF",
            Lines: lines
                .Select(l => new BuildAffixLine(l.Slot, l.Badge, l.Name, l.Text, IsEmpty: false))
                .ToList());
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, group.AffixCount, 0);
    }

    [Fact]
    public void BaseMana_Is35PlusLevelTimes5()
    {
        Assert.Equal(40, ManaCalculator.Calculate(1, BuildAffixList.Empty).BaseMana);
        Assert.Equal(485, ManaCalculator.Calculate(90, BuildAffixList.Empty).BaseMana);
        Assert.Equal(535, ManaCalculator.Calculate(100, BuildAffixList.Empty).MaxMana);
    }

    [Fact]
    public void CombinesFlatAndPercentAndIgnoresCostsRegenSealsAndMinions()
    {
        BuildAffixList list = ListOf(
            ("基础", "", "固有词条", "+180 最大魔力"),
            ("后缀 1", "T1", "后缀", "+8% 最大魔力"),
            ("后缀 2", "T1", "后缀", "+12% 最大生命和最大魔力"),
            ("后缀 3", "T1", "后缀", "+6% 最大生命、最大魔力和最大护盾"),
            ("核心天赋", "12 门槛", "核心",
                "封印 10% 最大魔力\n每拥有 100 最大魔力，+10% 范围\n每秒自然回复 3% 最大魔力\n附加 +5% 最大魔力封印补偿"));

        ManaCalculationResult result = ManaCalculator.Calculate(90, list);

        Assert.Equal(485, result.BaseMana);
        Assert.Equal(180, result.FlatTotal);
        Assert.Equal(26, result.PercentTotal); // 8 + 12 + 6（「最大魔力封印补偿」不算最大魔力加成）
        Assert.Equal(4, result.Contributions.Count);
        Assert.Equal((485 + 180) * 1.26, result.MaxMana, precision: 6);
        Assert.Equal(838, result.RoundedMaxMana); // 665 * 1.26 = 837.9 → 838
    }

    [Fact]
    public void ExcludesSummonMana()
    {
        BuildAffixList list = ListOf(("后缀 1", "T1", "后缀", "+(10-14)% 召唤物最大魔力"));
        ManaCalculationResult result = ManaCalculator.Calculate(1, list);
        Assert.Empty(result.Contributions);
        Assert.Equal(40, result.MaxMana);
    }

    [Fact]
    public void TalentPointsMultiplySinglePointValue()
    {
        var group = new BuildAffixGroup("天赋", "天赋板 2", "天赋板 2 · 元素师", "", "#B38CFF", new[]
        {
            new BuildAffixLine("小型天赋", "3/3 点", "小型天赋", "+40 最大魔力", false),
            new BuildAffixLine("核心天赋", "12 门槛", "核心天赋", "额外 +25% 最大魔力", false),
        });
        var list = new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, 2, 0);

        ManaCalculationResult result = ManaCalculator.Calculate(1, list);

        Assert.Equal(120, result.FlatTotal);
        Assert.Equal(0, result.PercentTotal); // 「额外 +25% 最大魔力」计入额外乘区而非普通百分比
        Assert.Equal(1.25, result.ExtraFactor, precision: 6);
        Assert.Equal(25, result.ExtraGainPercent, precision: 6);
        Assert.Equal((40 + 120) * 1.25, result.MaxMana);
        Assert.Equal(160, result.BaseSum, precision: 6);
        Assert.Equal(ManaAffixKind.Extra, result.Contributions[1].Kind);
        Assert.Equal("额外", result.Contributions[1].KindLabel);
    }
}
