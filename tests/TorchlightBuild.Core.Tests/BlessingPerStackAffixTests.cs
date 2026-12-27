using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 「每有 1 层 X 祝福，…」类条件词缀在各类输出项中的统一结算：
/// 勾选对应祝福时按当前层数放大（带「最多叠加 / 上限 N 层（次）」取 min(层数, N)），当前层数为 0 时分段不生效；
/// 未勾选对应祝福时按原文本常驻计一次（1 层）。
/// </summary>
public class BlessingPerStackAffixTests
{
    private static readonly Skill ColdSpell = SkillDatabase.Default.Find("Ring_of_Ice")!; // 法术 / 冰冷

    private static BuildAffixList ListOf(params string[] texts)
    {
        var group = new BuildAffixGroup(
            "装备", "传奇", "测试装备", "", "#FFFFFF",
            texts.Select(t => new BuildAffixLine("测试", "", "测试词缀", t, false)).ToList());
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, group.AffixCount, 0);
    }

    private static BuildState StateWithBlessings(int focus = 0, int tenacity = 0, int agility = 0, bool enabled = true)
        => new()
        {
            IsFocusBlessingEnabled = enabled && focus >= 0,
            FocusBlessingStacks = Math.Max(0, focus),
            IsTenacityBlessingEnabled = enabled && tenacity >= 0,
            TenacityBlessingStacks = Math.Max(0, tenacity),
            IsAgilityBlessingEnabled = enabled && agility >= 0,
            AgilityBlessingStacks = Math.Max(0, agility),
            Level = 90,
        };

    [Fact]
    public void ExtraColdDamagePerFocusStack_ScalesWithStacks_AndSkipsAtZero()
    {
        // 用户示例：每有 1 层聚能祝福，额外 +(13-14)% 冰冷伤害（区间取上限 14%）
        BuildAffixList list = ListOf("每有 1 层聚能祝福，额外 +(13-14)% 冰冷伤害");

        // 勾选 5 层聚能：冰冷额外乘区 = 14% × 5 = +70% → ×1.70；聚能基础 +5%/层 → ×1.25；火焰不受影响
        var five = new BlessingSnapshot(true, 5, false, 0, false, 0);
        AffixStatCalculator.ExtraDamageFilterResult scaled =
            AffixStatCalculator.ComputeExtraDamageByElement(list, ColdSpell, five);
        Assert.Equal(1.25, scaled.Factors[BasicFlatElements.Fire], 6);
        Assert.Equal(1.25 * 1.70, scaled.Factors[BasicFlatElements.Cold], 6);
        StatAffixContribution contrib = Assert.Single(
            scaled.AllContributions, c => c.Text.Contains("每有 1 层聚能祝福", StringComparison.Ordinal));
        Assert.Equal(70.0, contrib.TotalValue, 6);

        // 勾选聚能但 0 层：分段不生效，冰冷额外乘区仅保留基础祝福
        var zero = new BlessingSnapshot(true, 0, false, 0, false, 0);
        Assert.Equal(1.0, AffixStatCalculator.ComputeExtraDamageByElement(list, ColdSpell, zero).Factors[BasicFlatElements.Cold], 6);

        // 未勾选聚能：原文本常驻计一次（+14%）
        var off = new BlessingSnapshot(false, 0, false, 0, false, 0);
        Assert.Equal(1.14, AffixStatCalculator.ComputeExtraDamageByElement(list, ColdSpell, off).Factors[BasicFlatElements.Cold], 6);
    }

    [Fact]
    public void FlatAddedDamagePerTenacityStack_ScalesWithRangeEndpointMeans()
    {
        // 每有 1 层坚韧祝福，攻击和法术附加 (7-8) - (9-10) 火焰伤害：均值 = (7.5 + 9.5) / 2 = 8.5
        BuildAffixList list = ListOf("每有 1 层坚韧祝福， 攻击和法术附加 (7-8) - (9-10) 火焰伤害");

        BuildState five = StateWithBlessings(tenacity: 5);
        BasicFlatDamageResult scaled = BasicFlatDamageCalculator.Calculate(five, list, ColdSpell, 20);
        Assert.Equal(8.5 * 5, scaled.Elements[BasicFlatElements.Fire].AddedFlatMean, 6);
        Assert.Equal(0, scaled.Elements[BasicFlatElements.Cold].AddedFlatMean, 6);

        // 勾选 0 层：分段不生效
        BasicFlatDamageResult zero = BasicFlatDamageCalculator.Calculate(StateWithBlessings(tenacity: 0), list, ColdSpell, 20);
        Assert.Equal(0, zero.Elements[BasicFlatElements.Fire].AddedFlatMean, 6);

        // 未勾选坚韧：原文本常驻计一次（8.5）
        BasicFlatDamageResult off = BasicFlatDamageCalculator.Calculate(StateWithBlessings(tenacity: 0, enabled: false), list, ColdSpell, 20);
        Assert.Equal(8.5, off.Elements[BasicFlatElements.Fire].AddedFlatMean, 6);
    }

    [Fact]
    public void NormalElementBonusesPerStack_ScaleWithStacks_RespectCap_AndSupportElementLabel()
    {
        // 每有 1 层坚韧祝福，+(15-20)% 火焰伤害，最多叠加 6 层：区间取均值 17.5%，× min(层数, 6)
        BuildAffixList fireList = ListOf("每有 1 层坚韧祝福，+(15-20)% 火焰伤害，最多叠加 6 层");
        BasicFlatDamageResult five = BasicFlatDamageCalculator.Calculate(StateWithBlessings(tenacity: 5), fireList, ColdSpell, 20);
        Assert.Equal(17.5 * 5, five.Elements[BasicFlatElements.Fire].ElementIncreasePercent, 6);
        Assert.Equal(0, five.Elements[BasicFlatElements.Cold].ElementIncreasePercent, 6);

        BasicFlatDamageResult capped = BasicFlatDamageCalculator.Calculate(StateWithBlessings(tenacity: 10), fireList, ColdSpell, 20);
        Assert.Equal(17.5 * 6, capped.Elements[BasicFlatElements.Fire].ElementIncreasePercent, 6);

        BasicFlatDamageResult zero = BasicFlatDamageCalculator.Calculate(StateWithBlessings(tenacity: 0), fireList, ColdSpell, 20);
        Assert.Equal(0, zero.Elements[BasicFlatElements.Fire].ElementIncreasePercent, 6);

        // 每有 1 层灵动祝福， +(4-6)% 元素伤害：均值 5% × 3 = 15%，作用于火 / 冰 / 电，不含物理 / 腐蚀
        BuildAffixList elementList = ListOf("每有 1 层灵动祝福， +(4-6)% 元素伤害");
        BasicFlatDamageResult three = BasicFlatDamageCalculator.Calculate(StateWithBlessings(agility: 3), elementList, ColdSpell, 20);
        Assert.Equal(15.0, three.Elements[BasicFlatElements.Fire].ElementIncreasePercent, 6);
        Assert.Equal(15.0, three.Elements[BasicFlatElements.Cold].ElementIncreasePercent, 6);
        Assert.Equal(15.0, three.Elements[BasicFlatElements.Lightning].ElementIncreasePercent, 6);
        Assert.Equal(0, three.Elements[BasicFlatElements.Physical].ElementIncreasePercent, 6);
        Assert.Equal(0, three.Elements[BasicFlatElements.Erosion].ElementIncreasePercent, 6);
    }

    [Fact]
    public void ResistancesPerTenacityStack_ScaleWithStacks_RespectExplicitCap()
    {
        // 每有 1 层坚韧祝福， 1.5% 元素抗性和腐蚀抗性，最多叠加 18 层
        BuildAffixList list = ListOf("每有 1 层坚韧祝福， 1.5% 元素抗性和腐蚀抗性，最多叠加 18 层");

        ResistanceCalculationResult four = ResistanceCalculator.Calculate(90, list, new BlessingSnapshot(false, 0, true, 4, false, 0));
        foreach (ResistanceItemResult item in four.Items)
        {
            Assert.Equal(6.0, item.EffectiveValue, 6); // 1.5% × 4
        }

        ResistanceCalculationResult capped = ResistanceCalculator.Calculate(90, list, new BlessingSnapshot(false, 0, true, 30, false, 0));
        foreach (ResistanceItemResult item in capped.Items)
        {
            Assert.Equal(27.0, item.EffectiveValue, 6); // 1.5% × min(30, 18)
        }

        ResistanceCalculationResult zero = ResistanceCalculator.Calculate(90, list, new BlessingSnapshot(false, 0, true, 0, false, 0));
        foreach (ResistanceItemResult item in zero.Items)
        {
            Assert.Equal(0, item.EffectiveValue, 6);
        }

        // 未勾选坚韧：原文本常驻计一次（1.5%）
        ResistanceCalculationResult off = ResistanceCalculator.Calculate(90, list);
        Assert.Equal(1.5, off.Items[0].EffectiveValue, 6);
    }

    [Fact]
    public void PenetrationPerAgilityStack_ScalesWithStacks_AndSkipsAtZero()
    {
        // 每有 1 层灵动祝福，伤害穿透 1% 元素抗性 → 火 / 冰 / 电抗性穿透各 +1% × 层数
        BuildAffixList list = ListOf("每有 1 层灵动祝福，伤害穿透 1% 元素抗性");

        var fourStacks = new BlessingSnapshot(false, 0, false, 0, true, 4);
        MonsterMitigationResult scaled = MonsterMitigationCalculator.Calculate(list, 27273, 30, fourStacks);
        Assert.Equal(0, scaled.ResistancePenetrationPercents[BasicFlatElements.Physical], 6);
        Assert.Equal(4.0, scaled.ResistancePenetrationPercents[BasicFlatElements.Fire], 6);
        Assert.Equal(4.0, scaled.ResistancePenetrationPercents[BasicFlatElements.Cold], 6);
        Assert.Equal(4.0, scaled.ResistancePenetrationPercents[BasicFlatElements.Lightning], 6);
        Assert.Equal(0, scaled.ResistancePenetrationPercents[BasicFlatElements.Erosion], 6);
        // 火抗穿透后 30% − 4% = 26%，非物理护甲减伤 ≈ 50% × 60% = 30% → 承伤 = (1 − 30%) × (1 − 26%)
        Assert.Equal(30.0, scaled.NonPhysicalArmorReductionPercent, 3);
        Assert.Equal((1 - scaled.NonPhysicalArmorReductionPercent / 100.0) * (1 - 0.26), scaled.DamageTakenFactors[BasicFlatElements.Fire], 9);

        var zeroStacks = new BlessingSnapshot(false, 0, false, 0, true, 0);
        MonsterMitigationResult zero = MonsterMitigationCalculator.Calculate(list, 27273, 30, zeroStacks);
        Assert.Equal(0, zero.ResistancePenetrationPercents[BasicFlatElements.Fire], 6);

        // 未传祝福快照或未勾选灵动：原文本常驻计一次（1%）
        MonsterMitigationResult off = MonsterMitigationCalculator.Calculate(list, 27273, 30);
        Assert.Equal(1.0, off.ResistancePenetrationPercents[BasicFlatElements.Fire], 6);
    }

    [Fact]
    public void CritValuePerAgilityStack_RespectsTimesCap()
    {
        // 每有1层灵动祝福， -24% 暴击值，最多叠加 4 次 → 5 层按 4 次截断 = -96%
        BuildAffixList list = ListOf("每有1层灵动祝福， -24% 暴击值，最多叠加 4 次");

        var five = new BlessingSnapshot(false, 0, false, 0, true, 5);
        var stats = AffixStatCalculator.Calculate(list, 0, 0, 0, null, 0, five);
        Assert.Equal(-96.0, stats[CalcAffixStatRow.SpellCritChance].PercentTotal, 6);

        var zero = new BlessingSnapshot(false, 0, false, 0, true, 0);
        var zeroStats = AffixStatCalculator.Calculate(list, 0, 0, 0, null, 0, zero);
        Assert.Equal(0, zeroStats[CalcAffixStatRow.SpellCritChance].PercentTotal, 6);
    }
}
