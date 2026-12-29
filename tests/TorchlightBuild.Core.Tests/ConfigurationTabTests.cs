using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using Xunit;

namespace TorchlightBuild.Core.Tests;

public class ConfigurationTabTests
{
    private static BuildAffixList ListOf(params string[] texts)
        => ListOfLines(texts.Select(t => (Slot: "测试", Badge: "", Text: t)).ToArray());

    private static BuildAffixList ListOfLines(params (string Slot, string Badge, string Text)[] lines)
    {
        var group = new BuildAffixGroup(
            "装备", "测试", "测试装备", "", "#FFFFFF",
            lines.Select(l => new BuildAffixLine(l.Slot, l.Badge, "测试词缀", l.Text, false)).ToList());
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, group.AffixCount, 0);
    }

    [Fact]
    public void BuildState_Defaults_MatchRequestedMonsterAndBlessingDefaults()
    {
        var state = new BuildState();
        Assert.Equal(27273, state.MonsterArmor);
        Assert.Equal(30, state.MonsterResistancePercent);
        Assert.False(state.IsFocusBlessingEnabled);
        Assert.False(state.IsTenacityBlessingEnabled);
        Assert.False(state.IsAgilityBlessingEnabled);
        Assert.Equal(0, state.FocusBlessingStacks);
        Assert.Equal(0, state.TenacityBlessingStacks);
        Assert.Equal(0, state.AgilityBlessingStacks);

        BuildAffixList list = ListOf("每有 1 层聚能祝福，额外 +3% 法术伤害", "拥有坚韧祝福时，额外 +8% 伤害");
        var withNull = AffixStatCalculator.Calculate(list, 0, 0, 0, blessings: null);
        var withDisabledSnapshot = AffixStatCalculator.Calculate(list, 0, 0, 0, blessings: BlessingSnapshot.Capture(state));
        foreach (CalcAffixStatRow row in Enum.GetValues<CalcAffixStatRow>().Where(r => !AffixStatCalculator.IsSpecialStatRow(r)))
        {
            Assert.Equal(withNull[row].ResultValue, withDisabledSnapshot[row].ResultValue, 9);
            Assert.Equal(withNull[row].Contributions.Count, withDisabledSnapshot[row].Contributions.Count);
        }
    }

    [Fact]
    public void BuildState_ConfigSetters_ClampAndNotify()
    {
        var state = new BuildState();
        var changed = new List<string>();
        state.PropertyChanged += (_, e) => changed.Add(e.PropertyName ?? "");

        state.MonsterArmor = -100;
        Assert.Equal(0, state.MonsterArmor);
        state.MonsterArmor = double.NaN;
        Assert.Equal(27273, state.MonsterArmor);
        state.MonsterResistancePercent = -15;
        Assert.Equal(-15, state.MonsterResistancePercent);
        state.FocusBlessingStacks = 5;
        state.FocusBlessingStacks = -3;
        Assert.Equal(0, state.FocusBlessingStacks);

        Assert.Contains(nameof(BuildState.MonsterArmor), changed);
        Assert.Contains(nameof(BuildState.MonsterResistancePercent), changed);
        Assert.Contains(nameof(BuildState.FocusBlessingStacks), changed);
        Assert.Contains(BuildState.ConfigurationPropertyName, changed);

        // 同值重复赋值不重复发聚合通知；勾选/切换层数会发聚合通知
        changed.Clear();
        state.MonsterArmor = state.MonsterArmor;
        Assert.DoesNotContain(BuildState.ConfigurationPropertyName, changed);
        state.IsFocusBlessingEnabled = true;
        Assert.Contains(BuildState.ConfigurationPropertyName, changed);
    }

    [Fact]
    public void BlessingBaseEffects_InjectOnlyWhenChecked()
    {
        var state = new BuildState
        {
            IsFocusBlessingEnabled = true,
            FocusBlessingStacks = 4,     // 额外 +20% 伤害
            IsAgilityBlessingEnabled = true,
            AgilityBlessingStacks = 5,   // +20% 施法速度（普通），额外 +10% 伤害
            IsTenacityBlessingEnabled = true,
            TenacityBlessingStacks = 4,  // 承伤 ×0.96^4
        };
        BlessingSnapshot snap = BlessingSnapshot.Capture(state);
        var res = AffixStatCalculator.Calculate(BuildAffixList.Empty, 0, 0, 0, blessings: snap);

        Assert.Equal(20.0, res[CalcAffixStatRow.CastSpeedBonus].ResultValue, 6);
        // 聚能与灵动基础额外伤害分属两个祝福来源，独立乘区相乘：1.20 × 1.10 = 1.32
        Assert.Equal(1.32, res[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);
        Assert.Equal(1.32, res[CalcAffixStatRow.CoreOutput].ResultValue, 6);
        Assert.Equal(2, res[CalcAffixStatRow.ExtraDamageBonus].Contributions.Count(c => c.CustomLabel == "祝福"));
        Assert.Equal(1.0 - Math.Pow(0.96, 4), res[CalcAffixStatRow.DamageReduction].ResultValue / 100.0, 8);
        Assert.Contains(res[CalcAffixStatRow.DamageReduction].Contributions, c => c.CustomLabel == "祝福");

        // 全部取消勾选后恢复原始值
        var offState = new BuildState();
        var offRes = AffixStatCalculator.Calculate(BuildAffixList.Empty, 0, 0, 0, blessings: BlessingSnapshot.Capture(offState));
        Assert.Equal(0, offRes[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 9);
        Assert.Equal(0, offRes[CalcAffixStatRow.DamageReduction].ResultValue, 9);
    }

    [Fact]
    public void FocusBlessing_LayerConditionsAndCaps_RespectCheckboxAndStacks()
    {
        BuildAffixList list = ListOf(
            "每有 1 层聚能祝福，额外 +3% 法术伤害",
            "至少拥有 6 层聚能祝福时，额外 +30% 法术伤害",
            "拥有聚能祝福时， +10% 伤害");

        // 未勾选：不读配置层数，保留原有词缀直接汇总口径
        var uncheckedRes = AffixStatCalculator.Calculate(
            list, 0, 0, 0, blessings: new BlessingSnapshot(false, 8, false, 0, false, 0));
        Assert.Equal(2, uncheckedRes[CalcAffixStatRow.SpellDamage].Contributions.Count);
        Assert.Equal(1.03 * 1.30, uncheckedRes[CalcAffixStatRow.SpellDamage].ExtraFactor, 6);
        Assert.Equal(10.0, uncheckedRes[CalcAffixStatRow.DamageBonus].ResultValue, 6);

        // 勾选 8 层：每层 3% 放大 8 倍 = 24%，阈值 6 满足 → +30% 生效，拥有条件生效
        var at8 = AffixStatCalculator.Calculate(
            list, 0, 0, 0, blessings: new BlessingSnapshot(true, 8, false, 0, false, 0));
        Assert.Equal((1 + 24.0 / 100) * 1.30, at8[CalcAffixStatRow.SpellDamage].ExtraFactor, 6);
        Assert.Equal(10.0, at8[CalcAffixStatRow.DamageBonus].ResultValue, 6);

        // 勾选 4 层：每层放大 4 倍（12%），至少 6 层不满足被剔除，拥有条件满足
        var at4 = AffixStatCalculator.Calculate(
            list, 0, 0, 0, blessings: new BlessingSnapshot(true, 4, false, 0, false, 0));
        Assert.Single(at4[CalcAffixStatRow.SpellDamage].Contributions);
        Assert.Equal(1.12, at4[CalcAffixStatRow.SpellDamage].ExtraFactor, 6);
        Assert.Equal(10.0, at4[CalcAffixStatRow.DamageBonus].ResultValue, 6);

        // 勾选 0 层：每层词缀为 0、至少 6 层与拥有祝福均不满足
        var at0 = AffixStatCalculator.Calculate(
            list, 0, 0, 0, blessings: new BlessingSnapshot(true, 0, false, 0, false, 0));
        Assert.Empty(at0[CalcAffixStatRow.SpellDamage].Contributions);
        Assert.Equal(0.0, at0[CalcAffixStatRow.DamageBonus].ResultValue, 6);

        // 层数上限由词缀提高：基础 4 + 词缀 2 = 6；达到上限时 stacks >= 6 才生效
        BuildAffixList capList = ListOf("+2 聚能祝福层数上限", "聚能祝福达到上限时，+15% 法术伤害");
        Assert.Equal(6, BlessingSegmentEvaluator.ComputeCaps(capList).Focus);
        var fiveLayers = AffixStatCalculator.Calculate(capList, 0, 0, 0, blessings: new BlessingSnapshot(true, 5, false, 0, false, 0));
        Assert.Empty(fiveLayers[CalcAffixStatRow.SpellDamage].Contributions);
        var sixLayers = AffixStatCalculator.Calculate(capList, 0, 0, 0, blessings: new BlessingSnapshot(true, 6, false, 0, false, 0));
        Assert.Single(sixLayers[CalcAffixStatRow.SpellDamage].Contributions);

        // 「每有 1 层 X 祝福上限」按上限而非当前层数结算，不被当前层数放大
        BuildAffixList capScaleList = ListOf("每有 1 层聚能祝福上限，+5% 施法速度");
        var capScaleRes = AffixStatCalculator.Calculate(capScaleList, 0, 0, 0, blessings: new BlessingSnapshot(true, 9, false, 0, false, 0));
        Assert.Equal(5.0, capScaleRes[CalcAffixStatRow.CastSpeedBonus].ResultValue, 6);
    }

    [Fact]
    public void AgilityBlessing_PerStackAffixes_ApplyStackCountAndExplicitMaxTimes()
    {
        BuildAffixList list = ListOf("每拥有 1 层灵动祝福，+5% 施法速度，最多增加 4 次");
        var on = AffixStatCalculator.Calculate(list, 0, 0, 0, blessings: new BlessingSnapshot(false, 0, false, 0, true, 5));
        // 词缀部分 min(5, 4) × 5% = 20%，加上灵动基础速度 4% × 5 = 20%，合计 40%
        Assert.Equal(40.0, on[CalcAffixStatRow.CastSpeedBonus].ResultValue, 6);

        var off = AffixStatCalculator.Calculate(list, 0, 0, 0, blessings: new BlessingSnapshot(false, 0, false, 0, false, 5));
        Assert.Equal(5.0, off[CalcAffixStatRow.CastSpeedBonus].ResultValue, 6);
    }

    [Fact]
    public void TenacityBlessing_MultiplicativeReduction_FeedsDamageReductionAndSurvivalValue()
    {
        var blessings = new BlessingSnapshot(false, 0, true, 4, false, 0);
        double expectedFactor = Math.Pow(0.96, 4);
        Assert.Equal(expectedFactor, blessings.TenacityDamageTakenFactor, 9);

        var res = AffixStatCalculator.Calculate(BuildAffixList.Empty, 0, 0, 0, blessings: blessings);
        Assert.Equal((1 - expectedFactor) * 100.0, res[CalcAffixStatRow.DamageReduction].ResultValue, 6);

        ResistanceCalculationResult resistances = ResistanceCalculator.Calculate(90, BuildAffixList.Empty);
        SurvivalValueResult without = SurvivalValueCalculator.Calculate(0, resistances, BuildAffixList.Empty, 1000);
        SurvivalValueResult with = SurvivalValueCalculator.Calculate(0, resistances, BuildAffixList.Empty, 1000, blessings);
        Assert.Equal(1.0, without.GeneralReductionFactor, 6);
        Assert.Equal(expectedFactor, with.GeneralReductionFactor, 6);
        Assert.True(with.SurvivalValuePercent > without.SurvivalValuePercent);
        Assert.Contains(with.ReductionContributions, c => c.CustomLabel == "祝福");
    }

    [Fact]
    public void MonsterMitigation_Default27273And30_GivesExpectedBaseline()
    {
        MonsterMitigationResult r = MonsterMitigationCalculator.Calculate(BuildAffixList.Empty, 27273, 30);
        Assert.Equal(27273, r.MonsterArmor);
        Assert.Equal(30, r.MonsterResistancePercent);
        Assert.Equal(50.0, r.RawArmorReductionPercent, 3); // 27273 / (0.9*27273 + 30000) ≈ 50%
        Assert.Equal(r.RawArmorReductionPercent, r.PhysicalArmorReductionPercent, 9);
        Assert.Equal(r.RawArmorReductionPercent * 0.6, r.NonPhysicalArmorReductionPercent, 9);
        for (int i = 1; i < BasicFlatElements.Count; i++)
        {
            Assert.Equal(30, r.EffectiveResistancePercents[i], 9);
            Assert.Equal(0, r.ResistancePenetrationPercents[i], 9);
        }

        Assert.Equal(1 - r.PhysicalArmorReductionPercent / 100.0, r.PhysicalTakenFactor, 9);
    }

    [Fact]
    public void MonsterMitigation_PenetrationRulesAndNegativeArmorReduction()
    {
        BuildAffixList list = ListOf(
            "+20% 护甲减伤穿透",
            "召唤物 +50% 护甲减伤穿透",
            "+12% 火焰穿透",
            "伤害穿透 5% 元素抗性",
            "+10% 元素和腐蚀抗性穿透",
            "+(8-16)% 元素穿透");

        MonsterMitigationResult r = MonsterMitigationCalculator.Calculate(list, 27273, 30);
        Assert.Equal(20.0, r.ArmorPenetrationPercent, 6); // 召唤物穿透被排除
        Assert.Equal(43.0, r.ResistancePenetrationPercents[BasicFlatElements.Fire], 6);   // 12+5+10+16
        Assert.Equal(31.0, r.ResistancePenetrationPercents[BasicFlatElements.Cold], 6);   // 5+10+16
        Assert.Equal(31.0, r.ResistancePenetrationPercents[BasicFlatElements.Lightning], 6);
        Assert.Equal(10.0, r.ResistancePenetrationPercents[BasicFlatElements.Erosion], 6); // 10（不含元素穿透）
        Assert.Equal(30.0 - 43.0, r.EffectiveResistancePercents[BasicFlatElements.Fire], 6); // 负抗性允许

        // 护甲减伤穿透可扣到负值并放大物理承伤
        MonsterMitigationResult highPen = MonsterMitigationCalculator.Calculate(ListOf("+80% 护甲减伤穿透"), 27273, 30);
        Assert.True(highPen.PhysicalArmorReductionPercent < 0);
        Assert.True(highPen.PhysicalTakenFactor > 1.0);

        // 天赋点数放大
        MonsterMitigationResult talentPen = MonsterMitigationCalculator.Calculate(
            ListOfLines(("天赋", "2/3 点", "+6% 护甲减伤穿透")), 27273, 30);
        Assert.Equal(12.0, talentPen.ArmorPenetrationPercent, 6);
    }

    [Fact]
    public void CalculatorComputation_PassesBlessingsAndMonsterConfigIntoBundle()
    {
        var state = new BuildState
        {
            IsFocusBlessingEnabled = true,
            FocusBlessingStacks = 3,
            MonsterArmor = 10000,
            MonsterResistancePercent = 45,
        };
        var input = new CalculatorComputationInput(
            BuildAffixList.Empty, state.Level, state.EnemyLevel, 0, 0, 0, null, -1, null, 0, null,
            BlessingSnapshot.Capture(state), state.MonsterArmor, state.MonsterResistancePercent);
        CalculatorComputationResult result = CalculatorComputation.Compute(input);

        Assert.NotNull(result.MonsterMitigation);
        Assert.Equal(10000, result.MonsterMitigation!.MonsterArmor);
        Assert.Equal(45, result.MonsterMitigation.MonsterResistancePercent);
        // 聚能祝福开启后默认按最大层数（基础 4 层）计算，而非快照中的 3 层
        Assert.Equal(20.0, result.StatResults[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 6);
    }
}
