using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 异常伤害适配持续伤害中的三类异常（创伤 / 点燃 / 凋零）：
/// 普通「+N% 异常伤害」只作用三类异常持续池；「额外 +N% 异常伤害」与「+N% 异常伤害加深」为异常独立乘区；不影响技能本身元素持续点伤。
/// </summary>
public class AnomalyDamageTests
{
    private static readonly Skill Flames = SkillDatabase.Default.Find("Path_of_Flames")!;

    private static BuildAffixList ListOf(params string[] texts)
    {
        var lines = texts.Select(t => new BuildAffixLine("前缀 1", "T1", "测试", t, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("装备", "武器1", "测试物品", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static CalculatorComputationResult Compute(BuildAffixList list)
        => CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, Flames.Id, 0, Flames, 20, null, CalcMode: DamageCalcMode.Dot));

    [Fact]
    public void AnomalyDamage_AppliesOnlyToAnomalyPools_NotSkillElementDot()
    {
        // 烈焰之径 932 火焰持续 + 100 点燃点伤；收割 0.5 秒
        BuildAffixList baselineList = ListOf("造成持续伤害时，收割 0.5 秒持续伤害", "附加 100 - 100 基础点燃伤害");
        CalculatorComputationResult baseline = Compute(baselineList);
        Assert.Equal((932 + 100) * 0.5, baseline.Dot!.ContinuousDps, 5);

        // +50% 异常伤害：只作用点燃池 100 → (932 + 100×1.5)×0.5 = 541
        CalculatorComputationResult normal = Compute(ListOf(
            "造成持续伤害时，收割 0.5 秒持续伤害", "附加 100 - 100 基础点燃伤害", "+50% 异常伤害"));
        Assert.Equal((932 + 100 * 1.5) * 0.5, normal.Dot!.ContinuousDps, 5);

        // 额外 +20% 异常伤害：异常池 ×1.2 → (932 + 100×1.2)×0.5 = 526
        CalculatorComputationResult extra = Compute(ListOf(
            "造成持续伤害时，收割 0.5 秒持续伤害", "附加 100 - 100 基础点燃伤害", "额外 +20% 异常伤害"));
        Assert.Equal((932 + 100 * 1.2) * 0.5, extra.Dot!.ContinuousDps, 5);

        // +50% 异常伤害加深：异常池 ×1.5
        CalculatorComputationResult deepen = Compute(ListOf(
            "造成持续伤害时，收割 0.5 秒持续伤害", "附加 100 - 100 基础点燃伤害", "+50% 异常伤害加深"));
        Assert.Equal((932 + 100 * 1.5) * 0.5, deepen.Dot!.ContinuousDps, 5);

        // 没有异常点伤时，异常伤害不改变技能火焰持续点伤
        BuildAffixList pureSkill = ListOf("造成持续伤害时，收割 0.5 秒持续伤害");
        BuildAffixList pureSkillWithAnomaly = ListOf(
            "造成持续伤害时，收割 0.5 秒持续伤害", "+50% 异常伤害", "额外 +20% 异常伤害", "+50% 异常伤害加深");
        Assert.Equal(Compute(pureSkill).Dot!.ContinuousDps, Compute(pureSkillWithAnomaly).Dot!.ContinuousDps, 5);
    }

    [Fact]
    public void AttackAnomalyDamage_OnlyAppliesToAttackSkill()
    {
        BuildAffixList list = ListOf(
            "造成持续伤害时，收割 0.5 秒持续伤害",
            "附加 100 - 100 基础点燃伤害",
            "额外 +30% 攻击造成的异常伤害");
        // 烈焰之径为法术技能：不吃「攻击造成的异常伤害」
        CalculatorComputationResult spell = Compute(list);
        Assert.Equal((932 + 100) * 0.5, spell.Dot!.ContinuousDps, 5);
    }
}
