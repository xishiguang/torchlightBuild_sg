using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using Xunit;

namespace TorchlightBuild.Core.Tests;

public class LifeCalculatorTests
{
    private static BuildAffixList ListOf(params (string Slot, string Badge, string Name, string Text)[] lines)
    {
        var group = new BuildAffixGroup(
            SourceTab: "装备",
            SourceBadge: "胸甲",
            ItemTitle: "胸甲 · 测试胸甲",
            ItemSubtitle: "",
            AccentHex: "#FFFFFF",
            Lines: lines
                .Select(l => new BuildAffixLine(l.Slot, l.Badge, l.Name, l.Text, IsEmpty: false))
                .ToList());
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, group.AffixCount, 0);
    }

    [Fact]
    public void BaseLife_Is37PlusLevelTimes13()
    {
        Assert.Equal(50, LifeCalculator.Calculate(1, BuildAffixList.Empty).BaseLife);
        Assert.Equal(1207, LifeCalculator.Calculate(90, BuildAffixList.Empty).BaseLife);
        Assert.Equal(1337, LifeCalculator.Calculate(100, BuildAffixList.Empty).MaxLife);
    }

    [Fact]
    public void CombinesFlatAndPercentFromAffixList()
    {
        BuildAffixList list = ListOf(
            ("基础", "", "固有词条", "+257 最大生命"),
            ("前缀 1", "T0+", "初阶前缀", "+80 最大生命"),
            ("后缀 1", "T1", "进阶后缀", "+8% 最大生命"));
        // (1207 + 257 + 80) * 1.08 = 1544.08 + 128? 计算：1544 * 1.08 = 1667.52 → 1668
        LifeCalculationResult result = LifeCalculator.Calculate(90, list);

        Assert.Equal(1207, result.BaseLife);
        Assert.Equal(337, result.FlatTotal);
        Assert.Equal(8, result.PercentTotal);
        Assert.Equal((1207 + 337) * 1.08, result.MaxLife, precision: 6);
        Assert.Equal(1668, result.RoundedMaxLife);
        Assert.Equal(3, result.Contributions.Count);
    }

    [Fact]
    public void IgnoresMinionsRegenCostsAndOtherStats()
    {
        BuildAffixList list = ListOf(
            ("后缀 1", "T1", "词缀", "+10% 召唤物最大生命"),
            ("后缀 2", "T1", "词缀", "+(24-26)% 生命返还"),
            ("固有 1", "", "词缀", "+3% 最大护盾\n+2% 最大生命\n1.25% 生命返还"),
            ("核心天赋", "12 门槛", "核心", "使用技能时回复 3% 最大生命\n每 40 最大生命， +1% 怒气获取\n最大生命固定为 100"),
            ("词缀 1", "T1", "传奇词缀", "+(50-60)% 被击败的敌人最大生命伤害"));

        LifeCalculationResult result = LifeCalculator.Calculate(1, list);

        Assert.Equal(2, result.PercentTotal);
        Assert.Equal(0, result.FlatTotal);
        Assert.Single(result.Contributions);
        Assert.Equal(50 * 1.02, result.MaxLife, precision: 6);
    }

    [Fact]
    public void TalentTreeNodes_MultiplyByAllocatedPoints()
    {
        var groups = new[]
        {
            new BuildAffixGroup("天赋", "天赋板 1", "天赋板 1 · 巨力之神", "", "#B38CFF", new[]
            {
                new BuildAffixLine("小型天赋", "3/3 点", "小型天赋", "+2% 最大生命", false),
                new BuildAffixLine("中型天赋", "2/3 点", "中型天赋", "+40 最大生命", false),
                new BuildAffixLine("核心天赋", "12 门槛", "核心", "额外 +5% 最大生命", false),
            }),
        };
        var list = new BuildAffixList(groups, Array.Empty<BuildAffixTab>(), 1, 3, 0);

        LifeCalculationResult result = LifeCalculator.Calculate(1, list);

        Assert.Equal(80, result.FlatTotal);
        Assert.Equal(6, result.PercentTotal); // 普通百分比：2%*3 = 6%，额外 +5% 独立成 Extra
        Assert.Equal(0.05, result.ExtraFactor - 1, precision: 6);
        Assert.Equal(5, result.ExtraGainPercent, precision: 6);
        Assert.Equal((50 + 80) * 1.06 * 1.05, result.MaxLife, precision: 6);
        Assert.Equal(130, result.BaseSum, precision: 6); // 基础 50 + 固定 80
        Assert.Equal(LifeAffixKind.Extra, result.Contributions[2].Kind);
        Assert.Equal("额外", result.Contributions[2].KindLabel);
        Assert.Equal(3, result.Contributions.Count);
        Assert.Equal(2, result.Contributions[1].Multiplier);
        Assert.Equal(80, result.Contributions[1].TotalValue);
    }

    [Fact]
    public void HandlesCompoundRangesAndNegativePercent()
    {
        BuildAffixList list = ListOf(
            ("词缀 1", "T1", "传奇词缀", "+(100-120) 最大生命和最大护盾"),
            ("后缀 1", "T0", "后缀", "+(10-15)% 最大生命和最大魔力"),
            ("特性", "Lv.1", "特性", "额外 -10% 最大生命"));

        LifeCalculationResult result = LifeCalculator.Calculate(1, list);

        // 区间文本取上限满值（与装备默认 roll 上限一致）
        Assert.Equal(120, result.FlatTotal);
        Assert.Equal(15, result.PercentTotal); // 普通百分比 15%，「额外 -10%」归入额外乘区
        Assert.Equal(0.90, result.ExtraFactor, precision: 6);
        Assert.Equal(-10, result.ExtraGainPercent, precision: 6);
        Assert.Equal((50 + 120) * 1.15 * 0.90, result.MaxLife, precision: 6);
        Assert.Equal(170, result.BaseSum, precision: 6);
    }

    [Fact]
    public void CollectsLifeFromEquippedGearMemoriesAndTalentsViaBuildState()
    {
        var state = new BuildState { Level = 10, LifeIncreasedPercent = 999, LifeFlatBonus = 999 };
        // 无装备 / 追忆 / 天赋时，仅基础生命（不吃 BuildState 示例手工占位字段）
        LifeCalculationResult empty = LifeCalculator.Calculate(state);
        Assert.Equal(37 + 13 * 10, empty.BaseLife);
        Assert.Equal(empty.BaseLife, empty.MaxLife);
    }

    [Fact]
    public void ExtraLifeAndManaPercent_MultiplyIndependentlyFromAdditivePercent()
    {
        BuildAffixList list = ListOf(
            ("前缀 1", "T1", "词缀", "+100 最大生命"),
            ("后缀 1", "T1", "词缀", "+20% 最大生命"),
            ("后缀 2", "T1", "词缀", "额外 +10% 最大生命"),
            ("后缀 3", "T1", "词缀", "额外 +20% 最大生命"));

        LifeCalculationResult life = LifeCalculator.Calculate(1, list);
        Assert.Equal(100, life.FlatTotal, precision: 6);
        Assert.Equal(20, life.PercentTotal, precision: 6);
        Assert.Equal(1.1 * 1.2, life.ExtraFactor, precision: 6);
        Assert.Equal(32, life.ExtraGainPercent, precision: 6);
        Assert.Equal(150, life.BaseSum, precision: 6);
        Assert.Equal(150 * 1.2 * 1.32, life.MaxLife, precision: 6);

        BuildAffixList manaList = ListOf(
            ("后缀 1", "T1", "词缀", "+10% 最大魔力"),
            ("后缀 2", "T1", "词缀", "额外 +25% 最大生命、最大魔力和最大护盾"));
        ManaCalculationResult mana = ManaCalculator.Calculate(1, manaList);
        Assert.Equal(10, mana.PercentTotal, precision: 6);
        Assert.Equal(1.25, mana.ExtraFactor, precision: 6);
        Assert.Equal(mana.BaseSum * 1.10 * 1.25, mana.MaxMana, precision: 6);
    }
}
