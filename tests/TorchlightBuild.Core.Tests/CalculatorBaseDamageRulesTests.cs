using TorchlightBuild.Core.Calculation;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 基础伤害行显隐规则（2027-01-01 用户口径，docs/计算页设计.md「基础伤害行显隐」）：
/// 同菜单下基础伤害为 0 且存在其他非 0 基础伤害行时隐藏；全部为 0 时全部显示。
/// </summary>
public class CalculatorBaseDamageRulesTests
{
    [Fact]
    public void AllZero_ShowsEveryRow()
    {
        double[] values = { 0, 0, 0, 0, 0 };
        bool[] flags = CalculatorBaseDamageRules.VisibleFlags(values);
        Assert.Equal(new[] { true, true, true, true, true }, flags);
    }

    [Fact]
    public void MixedZeroAndNonZero_HidesOnlyZeroRows()
    {
        double[] values = { 0, 0, 125, 0, 300 };
        bool[] flags = CalculatorBaseDamageRules.VisibleFlags(values);
        Assert.Equal(new[] { false, false, true, false, true }, flags);
    }

    [Fact]
    public void SingleNonZero_KeepsOnlyThatRow()
    {
        double[] values = { 0, 0, 0, 0, 12.5 };
        bool[] flags = CalculatorBaseDamageRules.VisibleFlags(values);
        Assert.Equal(new[] { false, false, false, false, true }, flags);
    }

    [Fact]
    public void AllNonZero_ShowsEveryRow()
    {
        double[] values = { 10, 20, 30, 40, 50 };
        bool[] flags = CalculatorBaseDamageRules.VisibleFlags(values);
        Assert.All(flags, Assert.True);
    }

    [Fact]
    public void ValuesWithinTolerance_AreTreatedAsZero()
    {
        // 与 BasicFlatElementResult.HasValue（> 1e-9）一致：极小浮点残差视为 0
        double[] values = { 1e-12, 0, 88, 0, 0 };
        bool[] flags = CalculatorBaseDamageRules.VisibleFlags(values);
        Assert.Equal(new[] { false, false, true, false, false }, flags);

        double[] onlyResidual = { 0, 0, 1e-12, 0, 0 };
        bool[] allVisible = CalculatorBaseDamageRules.VisibleFlags(onlyResidual);
        Assert.All(allVisible, Assert.True);
    }

    [Fact]
    public void DotMenu_EightRows_ZeroHiddenWhenAnyNonZero()
    {
        // 持续菜单：五系持续伤害 + 基础创伤 / 点燃 / 凋零伤害（8 行同组判定）
        double[] values = { 0, 0, 0, 0, 0, 0, 120, 0 };
        bool[] flags = CalculatorBaseDamageRules.VisibleFlags(values);
        Assert.Equal(new[] { false, false, false, false, false, false, true, false }, flags);
    }

    [Fact]
    public void IsRowVisible_MatchesSiblingRule()
    {
        Assert.False(CalculatorBaseDamageRules.IsRowVisible(0, hasNonZeroSibling: true));
        Assert.True(CalculatorBaseDamageRules.IsRowVisible(0, hasNonZeroSibling: false));
        Assert.True(CalculatorBaseDamageRules.IsRowVisible(50, hasNonZeroSibling: true));
        Assert.True(CalculatorBaseDamageRules.IsRowVisible(50, hasNonZeroSibling: false));
    }

    [Fact]
    public void EmptyInput_ReturnsEmptyFlags()
    {
        Assert.Empty(CalculatorBaseDamageRules.VisibleFlags(Array.Empty<double>()));
    }
}
