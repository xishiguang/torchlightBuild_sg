using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 计算页百分比显示口径（2027-01-01 用户要求，docs/计算页设计.md）：
/// 与移动速度一致去掉最基础的 100%——仅技能范围展示为净百分比（ResultValue − 100%）；
/// 暴击伤害保留原始口径，基础 150% 显示为 150%（2027-01-01 追加要求）。
/// </summary>
public class CalculatorPercentDisplayTests
{
    private static BuildAffixList ListOf(params string[] texts)
    {
        if (texts.Length == 0)
        {
            return BuildAffixList.Empty;
        }

        var group = new BuildAffixGroup(
            "装备", "测试", "测试装备", string.Empty, "#FFFFFF",
            texts.Select(t => new BuildAffixLine("测试", "T1", "测试词缀", t, IsEmpty: false)).ToList());
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, group.AffixCount, 0);
    }

    private static StatAffixResult Row(CalcAffixStatRow row, BuildAffixList list)
        => AffixStatCalculator.Calculate(new BuildState { Strength = 0 }, list, null, 0)[row];

    [Fact]
    public void SkillRange_DisplayRemovesBaseHundred()
    {
        StatAffixResult row = Row(CalcAffixStatRow.SkillRange, ListOf("+6% 技能范围"));
        Assert.Equal(106, row.ResultValue, 6);
        Assert.Equal("106%", row.ValueText);                       // 计算行原始文本保持 100% 基口径
        Assert.True(CalculatorPercentDisplay.RemovesBaseHundred(row));
        Assert.Equal("6%", CalculatorPercentDisplay.FormatValueText(row));
    }

    [Fact]
    public void SkillRange_SummonCombinedRow_IsAlreadyNet_AndNotAdjustedAgain()
    {
        StatAffixResult normal = Row(CalcAffixStatRow.SkillRange, ListOf("+6% 技能范围"));
        StatAffixResult summonCombined = normal with
        {
            BaseLabel = "基础范围",
            BaseValueText = "0%",
            ResultValue = 12.5,
            ValueText = "12.5%",
        };
        Assert.False(CalculatorPercentDisplay.RemovesBaseHundred(summonCombined));
        Assert.Equal("12.5%", CalculatorPercentDisplay.FormatValueText(summonCombined));
    }

    [Fact]
    public void CritDamageRows_KeepRawDisplay_BaseIs150Percent()
    {
        StatAffixResult spell = Row(CalcAffixStatRow.SpellCritDamage, ListOf("+25% 法术暴击伤害", "+15% 暴击伤害"));
        Assert.Equal(190, spell.ResultValue, 6);
        Assert.Equal("190%", spell.ValueText);
        Assert.False(CalculatorPercentDisplay.RemovesBaseHundred(spell));
        Assert.Equal("190%", CalculatorPercentDisplay.FormatValueText(spell));

        StatAffixResult spellBase = Row(CalcAffixStatRow.SpellCritDamage, BuildAffixList.Empty);
        Assert.Equal(150, spellBase.ResultValue, 6);
        Assert.Equal("150%", CalculatorPercentDisplay.FormatValueText(spellBase)); // 基础暴击伤害 150% 显示为 150%

        StatAffixResult attack = Row(CalcAffixStatRow.AttackCritDamage, ListOf("+20% 攻击暴击伤害"));
        Assert.Equal(170, attack.ResultValue, 6);
        Assert.Equal("170%", CalculatorPercentDisplay.FormatValueText(attack));

        // 召唤物暴击伤害同样保留原始口径
        StatAffixResult summonCrit = spell with { Row = CalcAffixStatRow.SummonCritDamage };
        Assert.Equal("190%", CalculatorPercentDisplay.FormatValueText(summonCrit));
    }

    [Fact]
    public void NetPercent_ZeroAndNegative_AreNormalizedAndFormatted()
    {
        StatAffixResult zero = Row(CalcAffixStatRow.SkillRange, ListOf("+0% 技能范围"));
        Assert.True(CalculatorPercentDisplay.TryGetNetPercent(zero, out double zeroNet));
        Assert.Equal(0, zeroNet, 6);
        Assert.Equal("0%", CalculatorPercentDisplay.FormatValueText(zero));

        // 负向词缀导致低于 100% 时显示负净百分比
        StatAffixResult negative = Row(CalcAffixStatRow.SkillRange, ListOf("-30% 技能范围"));
        Assert.Equal(70, negative.ResultValue, 6);
        Assert.Equal("-30%", CalculatorPercentDisplay.FormatValueText(negative));
    }

    [Fact]
    public void OtherRows_AlreadyNetOrRawPercent_AreUnchanged()
    {
        StatAffixResult aura = Row(CalcAffixStatRow.AuraEffect, ListOf("+50% 光环效果"));
        Assert.Equal(50, aura.ResultValue, 6);
        Assert.Equal("50%", aura.ValueText);
        Assert.False(CalculatorPercentDisplay.TryGetNetPercent(aura, out _));
        Assert.Equal("50%", CalculatorPercentDisplay.FormatValueText(aura));

        StatAffixResult moveSpeed = Row(CalcAffixStatRow.MoveSpeed, ListOf("+10% 移动速度"));
        Assert.False(CalculatorPercentDisplay.TryGetNetPercent(moveSpeed, out _));
        Assert.Equal(moveSpeed.ValueText, CalculatorPercentDisplay.FormatValueText(moveSpeed)); // 移动速度由 App 层单独格式化
    }
}
