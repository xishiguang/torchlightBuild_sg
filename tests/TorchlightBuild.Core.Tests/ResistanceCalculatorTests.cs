using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using Xunit;

namespace TorchlightBuild.Core.Tests;

public class ResistanceCalculatorTests
{
    private static BuildAffixList ListOf(params (string Badge, string Text)[] lines)
    {
        var group = new BuildAffixGroup(
            SourceTab: "装备",
            SourceBadge: "戒指",
            ItemTitle: "戒指 · 测试",
            ItemSubtitle: "",
            AccentHex: "#FFFFFF",
            Lines: lines
                .Select((l, i) => new BuildAffixLine($"后缀 {i + 1}", l.Badge, "词缀", l.Text, IsEmpty: false))
                .ToList());
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, group.AffixCount, 0);
    }

    private static ResistanceCalculationResult Calc(params string[] texts)
        => ResistanceCalculator.Calculate(90, ListOf(texts.Select(t => ("T1", t)).ToArray()));

    [Fact]
    public void Defaults_AreZeroValue_AndSixtyCap()
    {
        var result = ResistanceCalculator.Calculate(90, BuildAffixList.Empty);

        Assert.Equal(4, result.Items.Count);
        foreach (ResistanceItemResult item in result.Items)
        {
            Assert.Equal(0, item.BaseValue);
            Assert.Equal(0, item.ValueTotal);
            Assert.Equal(60, item.Cap);
            Assert.Equal(0, item.EffectiveValue);
        }
        Assert.Equal("冰霜抗性", result.Cold.Name);
    }

    [Fact]
    public void SingleAndCompoundResistances_MapToCorrectElements()
    {
        var result = Calc("+20% 火焰抗性", "+15% 元素抗性", "+10% 火焰与闪电抗性", "+8% 冰冷抗性");

        // 火焰：20 + 15(元素) + 10(火与电) = 45
        Assert.Equal(45, result.Fire.ValueTotal);
        Assert.Equal(45, result.Fire.EffectiveValue);
        // 闪电：15 + 10 = 25
        Assert.Equal(25, result.Lightning.ValueTotal);
        // 冰霜：15(元素) + 8(冰冷) = 23
        Assert.Equal(23, result.Cold.ValueTotal);
        // 腐蚀：不受元素抗性影响
        Assert.Equal(0, result.Erosion.ValueTotal);
    }

    [Theory]
    [InlineData("+16% 元素和腐蚀抗性")]
    [InlineData("+(8-10)% 元素抗性和腐蚀抗性")]
    [InlineData("12.2% 元素抗性和腐蚀抗性")]
    public void AllFourResistanceCompounds_ApplyToAllFour(string text)
    {
        var result = ResistanceCalculator.Calculate(90, ListOf(("T1", text)));
        foreach (ResistanceItemResult item in result.Items)
        {
            Assert.True(item.ValueTotal > 0);
            Assert.Equal(item.ValueTotal, result.Fire.ValueTotal);
        }
    }

    [Fact]
    public void CapAffixes_RaiseCapOnly_AndClampAt90()
    {
        var capped = Calc("+80% 火焰抗性", "+10% 火焰抗性上限", "+3% 元素抗性上限");
        // 火上限 = 60 + 10 + 3 = 73；词缀抗性 80 → 有效抗性 = min(80, 73) = 73
        Assert.Equal(73, capped.Fire.Cap);
        Assert.Equal(80, capped.Fire.ValueTotal);
        Assert.Equal(73, capped.Fire.EffectiveValue);
        // 电上限 = 60 + 3 = 63；词缀抗性 0
        Assert.Equal(63, capped.Lightning.Cap);
        Assert.Equal(0, capped.Lightning.EffectiveValue);

        var over = Calc("+200% 火焰抗性", "+50% 元素和腐蚀抗性上限");
        Assert.Equal(90, over.Fire.Cap);
        Assert.Equal(90, over.Erosion.Cap);
        Assert.Equal(90, over.Fire.EffectiveValue);
    }

    [Fact]
    public void CombinedCapAndValueOnSameLine_AreParsedSeparately()
    {
        var result = Calc("+(6-7)% 腐蚀抗性上限， +20% 腐蚀抗性");
        Assert.Equal(20, result.Erosion.ValueTotal);
        Assert.Equal(67, result.Erosion.Cap);
        Assert.Equal(20, result.Erosion.EffectiveValue);
        Assert.Equal(2, result.Erosion.Contributions.Count);
        Assert.True(result.Erosion.Contributions[0].IsCap);
        Assert.False(result.Erosion.Contributions[1].IsCap);
    }

    [Theory]
    [InlineData("+(12-30)% 元素和腐蚀抗性穿透")]
    [InlineData("敌人加剧值达到上限时，-10% 所有抗性")]
    [InlineData("敌人被冰霜脉冲击中时，-20% 冰冷抗性，持续 6 秒")]
    [InlineData("法术击中造成火焰伤害时，-20% 目标冰冷、闪电、腐蚀抗性，持续 3 秒")]
    [InlineData("召唤物 +10% 元素抗性")]
    [InlineData("每有 1% 火焰、冰冷、闪电、腐蚀抗性或 500 点护甲值，对应的魔灵 +1% 强化技能使用几率")]
    public void IgnoresPenetrationEnemyAndSummonTexts(string text)
    {
        var result = Calc(text);
        foreach (ResistanceItemResult item in result.Items)
        {
            Assert.Empty(item.Contributions);
        }
    }

    [Fact]
    public void TalentPointsMultiplier_ScalesValueAndCapAffixes()
    {
        var list = ListOf(("2/3 点", "+4% 元素抗性"), ("3/3 点", "+2% 元素抗性上限"));
        var result = ResistanceCalculator.Calculate(90, list);

        Assert.Equal(8, result.Fire.ValueTotal);
        Assert.Equal(66, result.Fire.Cap);
        Assert.Equal(8, result.Fire.EffectiveValue);
    }

    [Fact]
    public void OverflowValue_IsZeroWhenBelowOrEqualToCap()
    {
        ResistanceCalculationResult empty = ResistanceCalculator.Calculate(90, BuildAffixList.Empty);
        Assert.All(empty.Items, item => Assert.Equal(0, item.OverflowValue));

        var belowOrAtCap = Calc("+50% 火焰抗性", "+60% 闪电抗性");
        Assert.Equal(0, belowOrAtCap.Fire.OverflowValue);
        Assert.Equal(0, belowOrAtCap.Lightning.OverflowValue);
    }

    [Fact]
    public void OverflowValue_ReportsExcessAboveCurrentCap()
    {
        var overDefaultCap = Calc("+80% 火焰抗性");
        Assert.Equal(60, overDefaultCap.Fire.Cap);
        Assert.Equal(60, overDefaultCap.Fire.EffectiveValue);
        Assert.Equal(20, overDefaultCap.Fire.OverflowValue);
        Assert.Equal(0, overDefaultCap.Cold.OverflowValue);

        // 抗性上限提高后，按提高后的当前上限重新计算溢出量
        var raisedCap = Calc("+80% 火焰抗性", "+10% 火焰抗性上限");
        Assert.Equal(70, raisedCap.Fire.Cap);
        Assert.Equal(70, raisedCap.Fire.EffectiveValue);
        Assert.Equal(10, raisedCap.Fire.OverflowValue);

        // 负抗性词缀会抵消溢出，不单独按正向词缀算
        var offset = Calc("+90% 火焰抗性", "-20% 火焰抗性");
        Assert.Equal(70, offset.Fire.ValueTotal);
        Assert.Equal(10, offset.Fire.OverflowValue);
    }

    [Fact]
    public void OverflowValue_AppliesIndependentlyToEachElement()
    {
        var result = Calc("+100% 所有抗性", "+12% 元素和腐蚀抗性上限");
        Assert.All(result.Items, item =>
        {
            Assert.Equal(72, item.Cap);
            Assert.Equal(72, item.EffectiveValue);
            Assert.Equal(28, item.OverflowValue);
        });
    }
}
