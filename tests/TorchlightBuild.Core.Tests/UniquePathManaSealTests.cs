using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 核心天赋「独辟蹊径」（巫妖 Lich · c-24-2）魔力保留叠乘（2027-01-02 用户口径）：
/// 带魔力保留的技能每有一个有效辅助技能，魔力保留 ×0.95（按有效辅助条数叠乘）。
/// </summary>
public class UniquePathManaSealTests
{
    private const string UniquePathLine = "+4 辅助技能等级\n辅助技能魔力倍率固定为 95%";

    private static BuildAffixList ListOf(params string[] texts)
    {
        var lines = texts.Select(t => new BuildAffixLine("前缀 1", "T1", "测试", t, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("天赋", "核心天赋", "测试", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static ManaSealResult Calc(
        BuildAffixList list,
        params (string SupportId, int Level)[] supports)
        => ManaSealCalculator.Calculate(
            list,
            new[] { new PassiveSkillReservationInput("Flame_Focus", 20, supports, Row: 0) },
            maxMana: 1000, maxLife: 2000);

    [Fact]
    public void WithoutUniquePath_NoMultiplierApplied()
    {
        ManaSealResult result = Calc(ListOf(),
            ("Focus_Acceleration", 20), ("Increased_Area", 20));
        // 熔火贯注固定魔力封印 20% × 1000 = 200
        Assert.Equal(200, result.ReservedMana, 6);
        Assert.DoesNotContain(result.Contributions, c => c.CustomLabel == "独辟蹊径魔力保留倍率");
    }

    [Fact]
    public void UniquePath_WithNoSupport_KeepsBaseReservation()
    {
        ManaSealResult result = Calc(ListOf(UniquePathLine));
        Assert.Equal(200, result.ReservedMana, 6);
    }

    [Fact]
    public void UniquePath_Multiplies095PerEffectiveSupport()
    {
        BuildAffixList list = ListOf(UniquePathLine);
        Assert.Equal(200 * 0.95, Calc(list, ("Focus_Acceleration", 20)).ReservedMana, 6);
        Assert.Equal(200 * 0.95 * 0.95, Calc(list,
            ("Focus_Acceleration", 20), ("Increased_Area", 20)).ReservedMana, 6);
        Assert.Equal(200 * Math.Pow(0.95, 3), Calc(list,
            ("Focus_Acceleration", 20), ("Increased_Area", 20), ("Quick_Decision", 20)).ReservedMana, 6);
    }

    [Fact]
    public void UniquePath_CountsGrantedSupports_AsEffectiveSupports()
    {
        // 词缀授予辅助「所有被动技能栏被 30 级的精密 节流辅助」同样计入有效辅助条数
        BuildAffixList list = ListOf(
            UniquePathLine,
            "所有被动技能栏被 30 级的精密 节流辅助");

        ManaSealResult result = Calc(list, ("Focus_Acceleration", 20));
        // 2 条有效辅助（技能页 1 + 词缀授予 1）：200 × 0.95² = 180.5（节流提供的补偿照常参与分母）
        double compensation = 0;
        foreach (StatAffixContribution c in result.Contributions)
        {
            if (c.CustomLabel == "魔力封印补偿") compensation += c.TotalValue;
        }
        double expected = 200 / (1 + compensation / 100.0) * 0.95 * 0.95;
        Assert.Equal(expected, result.ReservedMana, 4);
        Assert.Contains(result.Contributions, c => c.CustomLabel == "独辟蹊径魔力保留倍率" && c.Text.Contains("2 个有效辅助技能", StringComparison.Ordinal));
    }
}
