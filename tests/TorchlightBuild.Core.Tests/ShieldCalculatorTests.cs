using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using Xunit;

namespace TorchlightBuild.Core.Tests;

public class ShieldCalculatorTests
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

    private static BuildAffixList Single(string text, string badge = "T1")
        => ListOf(("前缀 1", badge, "前缀", text));

    [Fact]
    public void BaseShield_IsZero_And_NoAffixes_YieldsZero()
    {
        var result = ShieldCalculator.Calculate(90, BuildAffixList.Empty);

        Assert.Equal(0, result.BaseShield);
        Assert.Equal(0, result.FlatTotal);
        Assert.Equal(0, result.PercentTotal);
        Assert.Equal(0, result.MaxShield);
        Assert.Empty(result.Contributions);
    }

    [Theory]
    [InlineData("+180 最大护盾", ShieldAffixKind.Flat, 180)]
    [InlineData("+(100-120) 最大护盾", ShieldAffixKind.Flat, 120)]
    [InlineData("+8% 最大护盾", ShieldAffixKind.Percent, 8)]
    [InlineData("(-25--10)% 最大护盾", ShieldAffixKind.Percent, -10)]
    [InlineData("+50 该装备护盾", ShieldAffixKind.Flat, 50)]
    [InlineData("+(100-112)% 该装备护盾", ShieldAffixKind.Percent, 112)]
    [InlineData("+16% 最大生命和最大护盾", ShieldAffixKind.Percent, 16)]
    [InlineData("+20% 最大生命、最大魔力和最大护盾", ShieldAffixKind.Percent, 20)]
    [InlineData("+150 最大生命和最大护盾", ShieldAffixKind.Flat, 150)]
    public void ParsesShieldAndCompoundAffixes(string text, ShieldAffixKind expectedKind, double expectedValue)
    {
        var result = ShieldCalculator.Calculate(90, Single(text));

        var contribution = Assert.Single(result.Contributions);
        Assert.Equal(expectedKind, contribution.Kind);
        Assert.Equal(expectedValue, contribution.Value);
    }

    [Theory]
    [InlineData("+(11-12)% 护盾返还")]
    [InlineData("+(15-20)% 护盾充能速度")]
    [InlineData("+(10-14)% 召唤物最大护盾")]
    [InlineData("召唤物 +200 最大护盾")]
    [InlineData("召唤物 +15% 最大护盾")]
    [InlineData("每 100 最大护盾 +2% 伤害")]
    [InlineData("最大护盾高于 1000 时，额外 +20% 伤害")]
    [InlineData("护盾充能：每秒回复 20% 最大护盾")]
    public void IgnoresNonShieldValueTexts(string text)
    {
        var result = ShieldCalculator.Calculate(90, Single(text));

        Assert.Empty(result.Contributions);
        Assert.Equal(0, result.MaxShield);
    }

    [Fact]
    public void Formula_IsBasePlusFlat_TimesOnePlusPercent_AndScalesTalentPoints()
    {
        BuildAffixList list = ListOf(
            ("基础", "", "固有词条", "+200 最大护盾"),
            ("后缀 1", "T1", "后缀", "+20% 最大护盾"),
            ("树节点", "2/3 点", "天赋", "+3% 最大护盾"));
        var result = ShieldCalculator.Calculate(1, list);

        Assert.Equal(200, result.FlatTotal);
        Assert.Equal(26, result.PercentTotal); // 20% + 3% × 2 点
        Assert.Equal(200 * 1.26, result.MaxShield, precision: 6);
        Assert.Equal(252, result.RoundedMaxShield);
    }

    [Fact]
    public void NegativePercent_CanReduceShield_AndClampsAtZero()
    {
        var result = ShieldCalculator.Calculate(90, Single("+100 最大护盾\n-120% 最大护盾"));
        Assert.Equal(-120, result.PercentTotal);
        Assert.Equal(0, result.MaxShield);
    }

    [Fact]
    public void LocalEquipmentShieldPercent_OnlyAppliesToOwnEquipmentBase_NotGlobalPercentTotal()
    {
        var armorA = new BuildAffixGroup("装备", "胸甲", "胸甲 · A", "", "#FFFFFF", new BuildAffixLine[]
        {
            new("固有 1", "", "固有词条", "+200 该装备护盾", false),
            new("前缀 1", "T1", "前缀", "+100% 该装备护盾", false),
        });
        var armorB = new BuildAffixGroup("装备", "头盔", "头盔 · B", "", "#FFFFFF", new BuildAffixLine[]
        {
            new("固有 1", "", "固有词条", "+100 该装备护盾", false),
        });
        var memory = new BuildAffixGroup("角色", "追忆", "追忆 1", "", "#FFFFFF", new BuildAffixLine[]
        {
            new("基础", "", "基础", "+100 最大护盾\n+20% 最大护盾\n+10% 防御值", false),
        });
        var list = new BuildAffixList(new[] { armorA, armorB, memory }, Array.Empty<BuildAffixTab>(), 3, 5, 0);

        var result = ShieldCalculator.Calculate(90, list);

        // A 自身护盾 = 200 × (1 + 100%) = 400；B 不受 A 的局部百分比影响仍为 100
        Assert.Equal(500, result.EquipmentShieldTotal, 6);
        Assert.Equal(100, result.FlatTotal, 6); // 全局固定护盾只含 +100 最大护盾
        Assert.Equal(30, result.PercentTotal, 6); // 20% 最大护盾 + 10% 防御值，不含 A 的 100% 该装备护盾
        Assert.Equal(600, result.BaseSum, 6);
        Assert.Equal(780, result.MaxShield, 6); // 600 × 1.30
        Assert.Equal(780, result.RoundedMaxShield);
        Assert.Contains(result.Contributions, c => c.KindLabel == "该装备%" && c.Value == 100);
        Assert.Contains(result.Contributions, c => c.KindLabel == "装备基础值" && c.Value == 200);
    }

    [Fact]
    public void ScopedDefenseFromSpecificSlot_IsLocalToTargetSlot_NotGlobalPercent()
    {
        var result = ShieldCalculator.Calculate(90, Single("+40% 从胸甲获得的防御值\n+40% 从盾牌获得的防御值"));

        // 仅胸甲分组：从胸甲获得属胸甲局部百分比（胸甲无护盾基础值 → 护盾为 0）；从盾牌获得因未装盾牌不生效
        Assert.Equal(0, result.PercentTotal);
        Assert.Equal(1.0, result.ExtraFactor);
        Assert.Equal(0, result.MaxShield);
        var contribution = Assert.Single(result.Contributions);
        Assert.True(contribution.IsLocal);
        Assert.Equal("从胸甲获得", contribution.CustomLabel);
        Assert.Equal(40, contribution.Value);
    }

    [Fact]
    public void ExtraShieldPercent_MultipliesIndependently_NotInPercentTotal()
    {
        var result = ShieldCalculator.Calculate(90, ListOf(
            ("固有 1", "", "固有", "+200 最大护盾"),
            ("后缀 1", "T1", "后缀", "+20% 最大护盾"),
            ("后缀 2", "T1", "后缀", "额外 +20% 最大护盾"),
            ("后缀 3", "T1", "后缀", "移动时，额外 +(25-30)% 最大护盾"),
            ("效果 1", "Lv.20", "光环", "额外 10% 最大护盾"),
            ("天赋 1", "T1", "天赋", "额外 +15% 防御值"),
            ("后缀 4", "T1", "复合", "额外 +10% 最大生命、最大魔力和最大护盾")));

        // 普通百分比只有 +20% 最大护盾；「额外 +15% 防御值」按额外乘区计入（额外防御值等价拆分为额外护甲 / 额外护盾 / 额外闪避）
        Assert.Equal(20, result.PercentTotal, 6);
        double expectedExtra = 1.2 * 1.3 * 1.1 * 1.1 * 1.15;
        Assert.Equal(expectedExtra, result.ExtraFactor, 6);
        Assert.Equal((expectedExtra - 1) * 100, result.ExtraGainPercent, 6);
        Assert.Equal(result.BaseSum * 1.20 * expectedExtra, result.MaxShield, 6);

        Assert.DoesNotContain(result.Contributions, c => c.Kind == ShieldAffixKind.Percent && c.KindLabel == "百分比" && c.Text.Contains("最大护盾") && c.Text.Contains("额外 +20%"));
        Assert.Equal(5, result.Contributions.Count(c => c.Kind == ShieldAffixKind.Extra));
        Assert.Contains(result.Contributions, c => c.Kind == ShieldAffixKind.Extra && c.KindLabel == "额外" && c.Text.Contains("额外 +15% 防御值"));
        Assert.All(result.Contributions.Where(c => c.Kind == ShieldAffixKind.Extra), c => Assert.Equal("额外", c.KindLabel));
    }

    [Fact]
    public void LocalEquipmentShieldExtraPercent_StaysInLocalEquipmentPercent()
    {
        var list = ListOf(
            ("固有 1", "", "固有", "+100 该装备护盾"),
            ("前缀 1", "T1", "前缀", "额外 +50% 该装备护盾"));
        var result = ShieldCalculator.Calculate(90, list);

        Assert.Equal(0, result.PercentTotal, 6);
        Assert.Equal(1.0, result.ExtraFactor, 6);
        Assert.Equal(150, result.EquipmentShieldTotal, 6);
        Assert.Equal(150, result.MaxShield, 6);
    }
}
