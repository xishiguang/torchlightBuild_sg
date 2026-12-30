using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 召唤物计算与召唤物词缀隔离（T-04 / T-05）：
/// 基础点伤来自编年史 Minion 表；词缀文本含「召唤物」只进入召唤物计算，不影响角色直击/持续。
/// </summary>
public sealed class SummonDamageCalculatorTests
{
    private static BuildAffixList ListOf(params string[] texts)
    {
        var lines = texts.Select(t => new BuildAffixLine("前缀 1", "T2", "测试", t, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("装备", "武器1", "测试物品", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static readonly Skill FireMagus = SkillDatabase.Default.Find("Summon_Fire_Magus")!;
    private static readonly Skill FrostMagus = SkillDatabase.Default.Find("Summon_Frost_Magus")!;
    private static readonly Skill MachineGuard = SkillDatabase.Default.Find("Summon_Machine_Guard")!;
    private static readonly Skill Flames = SkillDatabase.Default.Find("Path_of_Flames")!;
    private static readonly Skill Chromatic = SkillDatabase.Default.Find("Chromatic_Shot")!;

    [Fact]
    public void FireMagus_BaseDps_FromMinionTablePrimarySkillAndCrit()
    {
        SummonCalculationResult result = SummonDamageCalculator.Calculate(
            ListOf(), FireMagus, 20, 100, 100, 100)!;
        // 基础点伤 300（Minion Lv20 damage）× 110%（烈焰挥舞）× 1.25 速度 × 暴击期望(5% × 150% → 1.025)
        double expected = 300 * 1.10 * 1.25 * 1.025;
        Assert.Equal(300, result.BaseFlat, 6);
        Assert.Equal(110, result.SkillMultiplierPercent, 6);
        Assert.Equal(1.25, result.Speed, 6);
        Assert.Equal(5, result.CritChancePercent, 6);
        Assert.Equal(150, result.CritDamagePercent, 6);
        Assert.Equal(1, result.Count);
        Assert.Equal(expected, result.Dps, 6);
        Assert.Equal(CalcAffixStatRow.SummonBaseFlat, result.Rows[CalcAffixStatRow.SummonBaseFlat].Row);
    }

    [Fact]
    public void SummonDamageAffixes_ScaleOnlySummonCalculation()
    {
        SummonCalculationResult result = SummonDamageCalculator.Calculate(
            ListOf("+50% 召唤物伤害", "额外 +20% 召唤物伤害", "+25% 召唤物攻击与施法速度",
                "+(100-120) 召唤物暴击值", "+30% 召唤物暴击伤害"),
            FireMagus, 20, 100, 100, 100)!;
        double critValue = 500 + 110;
        double critChance = critValue / 100.0;
        double critDamage = 150 + 30;
        double critExpectation = 1 + critChance / 100.0 * (critDamage / 100.0 - 1);
        double expected = 300 * 1.10 * (1.25 * 1.25) * 1.50 * 1.20 * critExpectation;
        Assert.Equal(50, result.DamageBonusPercent, 6);
        Assert.Equal(20, result.ExtraDamageBonusPercent, 6);
        Assert.Equal(1.2, result.ExtraDamageFactor, 6);
        Assert.Equal(1.5625, result.Speed, 6);
        Assert.Equal(6.1, result.CritChancePercent, 6);
        Assert.Equal(180, result.CritDamagePercent, 6);
        Assert.Equal(expected, result.Dps, 6);
    }

    [Fact]
    public void ElementScopedSummonAffix_OnlyMatchesMatchingDamageType()
    {
        SummonCalculationResult fire = SummonDamageCalculator.Calculate(
            ListOf("+100% 召唤物火焰伤害"), FireMagus, 20, 100, 100, 100)!;
        Assert.Equal(100, fire.DamageBonusPercent, 6);

        SummonCalculationResult frost = SummonDamageCalculator.Calculate(
            ListOf("+100% 召唤物火焰伤害"), FrostMagus, 20, 100, 100, 100)!;
        Assert.Equal(0, frost.DamageBonusPercent, 6);

        // 前缀写法「召唤物 +9% 火焰伤害 / 召唤物额外 +12% 火焰伤害」同样适配召唤物火焰秒伤，且只命中火焰伤害召唤物
        SummonCalculationResult firePrefix = SummonDamageCalculator.Calculate(
            ListOf("召唤物 +9% 火焰伤害", "召唤物额外 +12% 火焰伤害"), FireMagus, 20, 100, 100, 100)!;
        Assert.Equal(9, firePrefix.DamageBonusPercent, 6);
        Assert.Equal(12, firePrefix.ExtraDamageBonusPercent, 6);
        Assert.Equal(1.12, firePrefix.ExtraDamageFactor, 6);
        double baseline = SummonDamageCalculator.Calculate(ListOf(), FireMagus, 20, 100, 100, 100)!.Dps;
        Assert.Equal(baseline * 1.09 * 1.12, firePrefix.Dps, 6);

        SummonCalculationResult frostPrefix = SummonDamageCalculator.Calculate(
            ListOf("召唤物 +9% 火焰伤害"), FrostMagus, 20, 100, 100, 100)!;
        Assert.Equal(0, frostPrefix.DamageBonusPercent, 6);

        // 物理伤害前缀写法适配物理伤害召唤物（召唤机械警卫）
        SummonCalculationResult guardPhys = SummonDamageCalculator.Calculate(
            ListOf("召唤物 +(162-183)% 物理伤害"), MachineGuard, 20, 100, 100, 100)!;
        Assert.Equal(172.5, guardPhys.DamageBonusPercent, 6); // (162-183) 区间取均值
    }

    [Fact]
    public void SummonAddedFlatElementalDamage_MatchesSummonDamageType()
    {
        SummonCalculationResult fire = SummonDamageCalculator.Calculate(
            ListOf("召唤物附加 100 - 100 点火焰伤害"), FireMagus, 20, 100, 100, 100)!;
        Assert.Equal(400, fire.BaseFlat, 6); // 300 + 100
        Assert.Contains(fire.Rows[CalcAffixStatRow.SummonBaseFlat].Contributions,
            c => c.Text.Contains("召唤物附加 100 - 100 点火焰伤害", StringComparison.Ordinal));

        SummonCalculationResult frost = SummonDamageCalculator.Calculate(
            ListOf("召唤物附加 100 - 100 点火焰伤害"), FrostMagus, 20, 100, 100, 100)!;
        Assert.Equal(300, frost.BaseFlat, 6); // 火焰附加点伤不命中冰冷召唤物

        // 区间写法取两端点均值：(107-109) - (139-147) → 108 与 143 → 125.5
        SummonCalculationResult ranged = SummonDamageCalculator.Calculate(
            ListOf("召唤物附加 (107-109) - (139-147) 点火焰伤害"), FireMagus, 20, 100, 100, 100)!;
        Assert.Equal(300 + 125.5, ranged.BaseFlat, 6);
    }

    [Fact]
    public void SummonCount_ScalesTotalDpsByCount()
    {
        SummonCalculationResult guard = SummonDamageCalculator.Calculate(
            ListOf(), MachineGuard, 20, 100, 100, 100)!;
        Assert.Equal(4, guard.Count);
        double perMinion = guard.Rows[CalcAffixStatRow.SummonDps].FlatTotal;
        Assert.Equal(perMinion * 4, guard.Dps, 6);
    }

    [Fact]
    public void SummonAffixes_DoNotAffectCharacterHitDps()
    {
        BuildAffixList affixes = ListOf("+50% 召唤物伤害", "额外 +20% 召唤物伤害", "+25% 召唤物攻击与施法速度",
            "+(100-120) 召唤物暴击值", "+30% 召唤物暴击伤害");
        double baseline = CalculatorComputation.Compute(new CalculatorComputationInput(
            ListOf(), 95, 90, 100, 100, 100, Chromatic.Id, 0, Chromatic, 20, null)).Dps!.TotalDps;
        double withSummonAffixes = CalculatorComputation.Compute(new CalculatorComputationInput(
            affixes, 95, 90, 100, 100, 100, Chromatic.Id, 0, Chromatic, 20, null)).Dps!.TotalDps;
        Assert.Equal(baseline, withSummonAffixes, 6);

        // 除召唤物专属行外，所有角色属性行均不得因含「召唤物」词缀改变
        CalculatorComputationResult baseResult = CalculatorComputation.Compute(new CalculatorComputationInput(
            ListOf(), 95, 90, 100, 100, 100, Chromatic.Id, 0, Chromatic, 20, null));
        CalculatorComputationResult affixResult = CalculatorComputation.Compute(new CalculatorComputationInput(
            affixes, 95, 90, 100, 100, 100, Chromatic.Id, 0, Chromatic, 20, null));
        foreach (CalcAffixStatRow row in baseResult.StatResults.Keys)
        {
            if (row is CalcAffixStatRow.SummonBaseFlat or CalcAffixStatRow.SummonSkillMultiplier
                or CalcAffixStatRow.SummonSpeed or CalcAffixStatRow.SummonDamageBonus
                or CalcAffixStatRow.SummonExtraDamageBonus or CalcAffixStatRow.SummonCritChance
                or CalcAffixStatRow.SummonCritDamage or CalcAffixStatRow.SummonCount or CalcAffixStatRow.SummonDps)
            {
                continue;
            }

            if (!affixResult.StatResults.TryGetValue(row, out StatAffixResult? withRow))
            {
                continue;
            }

            Assert.Equal(baseResult.StatResults[row].ResultValue, withRow.ResultValue, 6);
        }

        // 持续技能也不受影响
        double dotBaseline = CalculatorComputation.Compute(new CalculatorComputationInput(
            ListOf(), 95, 90, 100, 100, 100, Flames.Id, 0, Flames, 20, null, CalcMode: DamageCalcMode.Dot))
            .Dot!.ContinuousDps;
        double dotWithSummon = CalculatorComputation.Compute(new CalculatorComputationInput(
            affixes, 95, 90, 100, 100, 100, Flames.Id, 0, Flames, 20, null, CalcMode: DamageCalcMode.Dot))
            .Dot!.ContinuousDps;
        Assert.Equal(dotBaseline, dotWithSummon, 6);
    }

    [Fact]
    public void SummonResult_OnlyProducedInSummonModeWithSummonSkill()
    {
        CalculatorComputationResult hitMode = CalculatorComputation.Compute(new CalculatorComputationInput(
            ListOf(), 95, 90, 100, 100, 100, FireMagus.Id, 0, FireMagus, 20, null, CalcMode: DamageCalcMode.Hit));
        Assert.Null(hitMode.Summon);

        CalculatorComputationResult summonMode = CalculatorComputation.Compute(new CalculatorComputationInput(
            ListOf(), 95, 90, 100, 100, 100, FireMagus.Id, 0, FireMagus, 20, null, CalcMode: DamageCalcMode.Summon));
        Assert.NotNull(summonMode.Summon);
        Assert.Equal(300, summonMode.Summon!.BaseFlat, 6);

        // 非召唤技能即使在召唤模式下也不产生召唤物结果
        CalculatorComputationResult wrongSkill = CalculatorComputation.Compute(new CalculatorComputationInput(
            ListOf(), 95, 90, 100, 100, 100, Chromatic.Id, 0, Chromatic, 20, null, CalcMode: DamageCalcMode.Summon));
        Assert.Null(wrongSkill.Summon);
    }

    [Fact]
    public void ConditionalSummonAffix_IsNotCounted()
    {
        SummonCalculationResult result = SummonDamageCalculator.Calculate(
            ListOf("若召唤物生命高于 50% 时，+100% 召唤物伤害"), FireMagus, 20, 100, 100, 100)!;
        Assert.Equal(0, result.DamageBonusPercent, 6);
    }
}
