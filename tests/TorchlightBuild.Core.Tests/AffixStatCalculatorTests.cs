using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

public class AffixStatCalculatorTests
{
    private static BuildAffixList ListOf(params (string Slot, string Badge, string Text)[] lines)
    {
        var group = new BuildAffixGroup(
            SourceTab: "装备",
            SourceBadge: "测试",
            ItemTitle: "测试装备",
            ItemSubtitle: "",
            AccentHex: "#FFFFFF",
            Lines: lines
                .Select(l => new BuildAffixLine(l.Slot, l.Badge, "测试词缀", l.Text, IsEmpty: false))
                .ToList());
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, group.AffixCount, 0);
    }

    private static StatAffixResult One(CalcAffixStatRow row, BuildAffixList list, Skill? skill = null, int level = 0)
    {
        var results = AffixStatCalculator.Calculate(new BuildState { Strength = 0 }, list, skill, level);
        return results[row];
    }

    [Fact]
    public void ReturnsAllNonSpecialRows_WithEmptyContributionsWhenListEmpty()
    {
        var results = AffixStatCalculator.Calculate(new BuildState(), BuildAffixList.Empty);
        int expectedCount = Enum.GetValues<CalcAffixStatRow>().Count(r => !AffixStatCalculator.IsSpecialStatRow(r));
        Assert.Equal(expectedCount, results.Count);
        foreach (CalcAffixStatRow row in Enum.GetValues<CalcAffixStatRow>())
        {
            if (AffixStatCalculator.IsSpecialStatRow(row))
            {
                continue;
            }

            StatAffixResult r = results[row];
            Assert.Equal(row, r.Row);
            Assert.False(string.IsNullOrWhiteSpace(r.ValueText));
            Assert.Empty(r.Contributions);
            Assert.False(string.IsNullOrWhiteSpace(r.FormulaHint));
        }
    }

    [Fact]
    public void MoveSpeed_AppliesPercentAndExtra_Multipliers()
    {
        BuildAffixList list = ListOf(
            ("前缀 1", "T1", "+10% 移动速度"),
            ("后缀 1", "T2", "额外 +20% 移动速度"),
            ("后缀 2", "T2", "+5% 召唤物移动速度"));
        StatAffixResult r = One(CalcAffixStatRow.MoveSpeed, list);

        Assert.Equal(10, r.PercentTotal, 6);
        Assert.Equal(1.2, r.ExtraFactor, 6);
        Assert.Equal(6.5 * 1.1 * 1.2, r.ResultValue, 6);
        Assert.Equal(2, r.Contributions.Count);
        Assert.Equal("基础值合计", r.BaseLabel);
        Assert.Equal("6.5", r.BaseValueText);
        Assert.Equal("百分比合计", r.FlatLabel);
        Assert.Equal("+10%", r.FlatTotalText);
        Assert.Equal("额外合计", r.PercentLabel);
        Assert.Equal("+20%", r.PercentTotalText);
        Assert.Equal("最终移动速度", r.ResultLabel);
        Assert.Equal(r.ResultValue.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " 米/秒", r.ValueText);
    }

    [Fact]
    public void SkillRange_OnlyMatchesGenericSkillRangeLabel()
    {
        BuildAffixList list = ListOf(
            ("小天赋", "1/1 点", "+6% 技能范围"),
            ("后缀 1", "T1", "+12% 地面技能范围"),
            ("后缀 2", "T1", "+10% 攻击技能范围"));
        StatAffixResult r = One(CalcAffixStatRow.SkillRange, list);

        Assert.Single(r.Contributions);
        Assert.Equal(6, r.PercentTotal, 6);
        Assert.Equal(106, r.ResultValue, 6);
    }

    [Fact]
    public void Armor_IncludesArmorAndCompound_ExcludesPenetration()
    {
        BuildAffixList list = ListOf(
            ("固有 1", "", "+450 护甲值"),
            ("前缀 1", "T1", "+(10-13)% 护甲值"),
            ("前缀 2", "T1", "+200 点护甲和闪避值"),
            ("固有 2", "", "+500 该装备护甲值"),
            ("后缀 1", "T1", "+8% 护甲减伤穿透"),
            ("后缀 2", "T1", "+20% 召唤物护甲值"),
            ("后缀 3", "T1", "+25% 护甲有效率"));

        StatAffixResult r = One(CalcAffixStatRow.Armor, list);
        Assert.Equal(1150, r.FlatTotal, 6);
        Assert.Equal(13, r.PercentTotal, 6);
        Assert.Equal((0 + 1150) * 1.13, r.ResultValue, 6);
        Assert.Equal("1300", r.ValueText);

        // 复合词缀同时计入闪避
        StatAffixResult evasion = One(CalcAffixStatRow.Evasion, ListOf(("前缀 2", "T1", "+200 点护甲和闪避值"), ("后缀 1", "T1", "+300 闪避值"), ("后缀 2", "T1", "+20% 闪避值")));
        Assert.Equal(500, evasion.FlatTotal, 6);
        Assert.Equal(20, evasion.PercentTotal, 6);
        Assert.Equal("600", evasion.ValueText);
    }

    [Fact]
    public void ArmorAndEvasion_IncludeDefenseValueInAdditivePercent_WithUnifiedFourCards()
    {
        BuildAffixList list = ListOf(
            ("固有 1", "", "+1000 护甲值"),
            ("前缀 1", "T1", "+20% 护甲值"),
            ("前缀 2", "T1", "+15% 防御值"),
            ("后缀 1", "T1", "+500 闪避值"),
            ("后缀 2", "T1", "+10% 闪避值"),
            ("词缀 3", "T1", "+40% 从胸甲获得的防御值"),
            ("词缀 4", "T1", "额外 +25% 护甲值"));

        StatAffixResult armor = One(CalcAffixStatRow.Armor, list);
        Assert.Equal(1000, armor.FlatTotal, 6);
        Assert.Equal(35, armor.PercentTotal, 6); // 20% 护甲值 + 15% 防御值（不含「从胸甲获得的防御值」）
        Assert.Equal(1.25, armor.ExtraFactor, 6);
        Assert.Equal(1000 * 1.35 * 1.25, armor.ResultValue, 6);
        Assert.Equal("1688", armor.ValueText); // 1687.5 四舍五入
        Assert.Equal("基础值合计", armor.BaseLabel);
        Assert.Equal("1000", armor.BaseValueText);
        Assert.Equal("百分比合计", armor.FlatLabel);
        Assert.Equal("+35%", armor.FlatTotalText);
        Assert.Equal("额外合计", armor.PercentLabel);
        Assert.Equal("+25%", armor.PercentTotalText);
        Assert.Equal("最终护甲值", armor.ResultLabel);

        StatAffixResult evasion = One(CalcAffixStatRow.Evasion, list);
        Assert.Equal(500, evasion.FlatTotal, 6);
        Assert.Equal(25, evasion.PercentTotal, 6); // 10% 闪避值 + 15% 防御值
        Assert.Equal("625", evasion.ValueText);
        Assert.Equal("基础值合计", evasion.BaseLabel);
        Assert.Equal("百分比合计", evasion.FlatLabel);
        Assert.Equal("额外合计", evasion.PercentLabel);
        Assert.Equal("最终闪避值", evasion.ResultLabel);
    }

    [Fact]
    public void Reductions_OnlyNegativeSelfDamageTaken_AndMultiplyIndependently()
    {
        BuildAffixList list = ListOf(
            ("词缀 1", "", "额外 -15% 受到的伤害"),
            ("词缀 2", "", "额外 (-20--12)% 受到的伤害"),
            ("词缀 3", "", "低魔时，额外 (-10--8)% 受到的伤害"),
            ("词缀 4", "", "坚韧祝福达到上限时，+(10-13)% 受到的伤害"),
            ("词缀 5", "", "召唤物额外 -90% 受到的伤害"),
            ("词缀 6", "", "周围 1 米内的敌人额外 -30% 受到的伤害"),
            ("词缀 7", "", "8% 受到的伤害转移至随机召唤物"));

        StatAffixResult r = One(CalcAffixStatRow.DamageReduction, list);
        Assert.Equal(3, r.Contributions.Count);
        Assert.Equal(35, r.FlatTotal, 6); // 原始加总 15 + 12 + 8 = 35
        double expectedRate = (1 - 0.85 * 0.88 * 0.92) * 100;
        Assert.Equal(expectedRate, r.ResultValue, 6);
        Assert.All(r.Contributions, c => Assert.True(c.IsPercent));
    }

    [Fact]
    public void HitAndDotReductions_SeparateScopes()
    {
        BuildAffixList list = ListOf(
            ("词缀 1", "", "额外 -20% 受到的物理伤害"),
            ("词缀 2", "", "额外 -15% 受到的火焰与闪电伤害"),
            ("词缀 3", "", "额外 -10% 受到的伤害"),
            ("词缀 4", "", "额外 -25% 受到的持续伤害"),
            ("词缀 5", "", "8% 受到的物理伤害转化为冰冷伤害"));

        StatAffixResult hit = One(CalcAffixStatRow.HitDamageReduction, list);
        Assert.Equal(2, hit.Contributions.Count);
        Assert.Equal((1 - 0.8 * 0.85) * 100, hit.ResultValue, 6);

        StatAffixResult dot = One(CalcAffixStatRow.DotDamageReduction, list);
        Assert.Single(dot.Contributions);
        Assert.Equal(25, dot.ResultValue, 6);
    }

    [Fact]
    public void SpellAndAttackDamage_AggregateOnlyMatchingLabel()
    {
        BuildAffixList list = ListOf(
            ("词缀 1", "", "+10% 法术伤害"),
            ("词缀 2", "", "额外 +20% 法术伤害"),
            ("词缀 3", "", "+8% 法术暴击伤害"),
            ("词缀 4", "", "+6% 攻击伤害"),
            ("词缀 5", "", "+5% 召唤物法术伤害"));

        StatAffixResult spell = One(CalcAffixStatRow.SpellDamage, list);
        Assert.Equal(2, spell.Contributions.Count);
        Assert.Equal(10, spell.FlatTotal, 6);
        Assert.Equal("+32%", spell.ValueText);

        StatAffixResult attack = One(CalcAffixStatRow.AttackDamage, list);
        Assert.Single(attack.Contributions);
        Assert.Equal("+6%", attack.ValueText);
    }

    [Fact]
    public void IgniteDamage_LinksBasePointDamageAndBonus()
    {
        BuildAffixList list = ListOf(
            ("词缀 1", "", "附加 100 - 200 基础点燃伤害"),
            ("词缀 2", "", "+30% 点燃伤害"),
            ("词缀 3", "", "额外 +50% 点燃伤害"));

        StatAffixResult r = One(CalcAffixStatRow.IgniteDamage, list);
        Assert.Equal(3, r.Contributions.Count);
        Assert.Equal("150", r.BaseValueText);
        Assert.Equal(95, r.ResultValue, 6);
        Assert.Equal("+95%", r.ValueText);
        Assert.Contains(r.Contributions, c => c.Kind == StatAffixContributionKind.BaseDamage && c.IsPercent == false && c.KindLabel == "点伤");
    }

    [Fact]
    public void Attributes_HandleCompound_AndRejectPerPointDenominator()
    {
        BuildAffixList list = ListOf(
            ("固有 1", "", "+85 点力量与智慧"),
            ("后缀 1", "T1", "+16 力量"),
            ("后缀 2", "T1", "+10% 力量"),
            ("小天赋", "1/1 点", "每 24 点敏捷， +1% 闪避"),
            ("后缀 3", "T1", "+12 敏捷"));

        StatAffixResult str = One(CalcAffixStatRow.Strength, list);
        Assert.Equal(101, str.FlatTotal, 6); // 85 + 16
        Assert.Equal("111", str.ValueText); // 101 * 1.1 = 111.1 → 111

        StatAffixResult intl = One(CalcAffixStatRow.Intelligence, list);
        Assert.Equal("85", intl.ValueText);

        StatAffixResult dex = One(CalcAffixStatRow.Dexterity, list);
        Assert.Equal("12", dex.ValueText); // 不含「每 24 点敏捷」中的 24

        // BuildState 基础力量/敏捷/智慧默认均为 0，仅计入词缀数值（无基础 300 力量）
        var defaultState = new BuildState();
        Assert.Equal(0, defaultState.Strength);
        Assert.Equal(0, defaultState.Dexterity);
        Assert.Equal(0, defaultState.Intelligence);
        Assert.Equal("16", AffixStatCalculator.Calculate(defaultState, ListOf(("词缀 1", "", "召唤物伤害 +5%，+16 力量")))[CalcAffixStatRow.Strength].ValueText);
    }

    [Fact]
    public void DamageBonus_And_ExtraDamageBonus_AreSeparated()
    {
        BuildAffixList list = ListOf(
            ("小天赋", "3/3 点", "+9% 伤害"),
            ("后缀 1", "T1", "+18% 伤害"),
            ("后缀 2", "T1", "额外 +30% 伤害"),
            ("后缀 3", "T1", "额外 +20% 伤害"));

        StatAffixResult bonus = One(CalcAffixStatRow.DamageBonus, list);
        Assert.Equal(2, bonus.Contributions.Count);
        Assert.Equal(45, bonus.ResultValue, 6); // 9*3 + 18 = 45
        Assert.Equal("+45%", bonus.ValueText);

        StatAffixResult extra = One(CalcAffixStatRow.ExtraDamageBonus, list);
        Assert.Equal(2, extra.Contributions.Count);
        Assert.Equal(56, extra.ResultValue, 4); // 1.3*1.2 - 1 = 56%
        Assert.Equal("+56%", extra.ValueText);
    }

    [Fact]
    public void ExtraDamageBonus_IncludesTypedExtraDamage_AndExcludesCritMinionAndNonExtra()
    {
        BuildAffixList list = ListOf(
            ("效果 1", "Lv.20", "技能持续时，额外 16.65% 法术伤害"),
            ("效果 2", "T1", "额外 +20% 腐蚀伤害"),
            ("效果 3", "T1", "近战技能额外 +27% 伤害"),
            ("后缀 1", "T1", "+10% 法术伤害"),
            ("后缀 2", "T1", "额外 +12% 法术暴击伤害"),
            ("后缀 3", "T1", "额外 +20% 召唤物伤害"));

        StatAffixResult extra = One(CalcAffixStatRow.ExtraDamageBonus, list);
        Assert.Equal(3, extra.Contributions.Count);
        double expectedFactor = 1.1665 * 1.2 * 1.27;
        Assert.Equal(expectedFactor, extra.ExtraFactor, 6);
        Assert.Equal((expectedFactor - 1) * 100, extra.ResultValue, 6);
    }

    [Fact]
    public void CastSpeed_Rows_UseSelectedSkillBaseSpeed()
    {
        var skill = new Skill("TestCast", "测试法术", SkillKind.Active, new[] { "法术", "主动" }, "说明", "",
            stats: new[] { new SkillStat("施法速度", "1.5") });
        BuildAffixList list = ListOf(
            ("小天赋", "1/1 点", "+6% 施法速度"),
            ("后缀 1", "T1", "+20% 攻击与施法速度"),
            ("后缀 2", "T1", "额外 +10% 施法速度"));

        StatAffixResult perSecond = One(CalcAffixStatRow.CastsPerSecond, list, skill, 20);
        Assert.Equal(2.079, perSecond.ResultValue, 6);
        Assert.Equal("2.08 次/秒", perSecond.ValueText);

        StatAffixResult inc = One(CalcAffixStatRow.CastSpeedBonus, list);
        Assert.Equal("+26%", inc.ValueText);

        StatAffixResult extra = One(CalcAffixStatRow.ExtraCastSpeedBonus, list);
        Assert.Equal("+10%", extra.ValueText);

        // 未选技能时基础速度为 0
        Assert.Equal(0, One(CalcAffixStatRow.CastsPerSecond, list, skill: null).ResultValue, 6);
    }

    [Fact]
    public void SpellCritChance_ConvertsCritValuePerGameFormula()
    {
        BuildAffixList list = ListOf(
            ("固有 1", "", "+100 法术暴击值"),
            ("后缀 1", "T1", "+40% 法术暴击值"),
            ("后缀 2", "T1", "+10% 攻击暴击值"),
            ("后缀 3", "T1", "+50 召唤物法术暴击值"));

        StatAffixResult r = One(CalcAffixStatRow.SpellCritChance, list);
        Assert.Equal(100, r.FlatTotal, 6);
        Assert.Equal(40, r.PercentTotal, 6);
        Assert.Equal(8.4, r.ResultValue, 6);
        Assert.Equal("8.4%", r.ValueText);

        // 无词缀时默认 500 暴击值 → 5%
        Assert.Equal("5%", One(CalcAffixStatRow.SpellCritChance, BuildAffixList.Empty).ValueText);
    }

    [Fact]
    public void SpellCritDamage_AddsSpellAndGeneralCritDamage_ExcludesAttackAndReduction()
    {
        BuildAffixList list = ListOf(
            ("词缀 1", "", "+25% 法术暴击伤害"),
            ("词缀 2", "", "+15% 暴击伤害"),
            ("词缀 3", "", "+30% 攻击暴击伤害"),
            ("词缀 4", "", "+25% 暴击伤害减免"),
            ("词缀 5", "", "+15% 召唤物暴击伤害"));

        StatAffixResult r = One(CalcAffixStatRow.SpellCritDamage, list);
        Assert.Equal(2, r.Contributions.Count);
        Assert.Equal("190%", r.ValueText);
    }

    [Fact]
    public void CoreOutput_CombinesGeneralDamageAndExtra()
    {
        BuildAffixList list = ListOf(
            ("后缀 1", "T1", "+9% 伤害"),
            ("后缀 2", "T1", "额外 +30% 伤害"),
            ("后缀 3", "T1", "+12% 火焰伤害"));
        StatAffixResult r = One(CalcAffixStatRow.CoreOutput, list);
        Assert.Equal(2, r.Contributions.Count);
        Assert.Equal(1.09 * 1.3, r.ResultValue, 6);
        Assert.Equal("1.42 倍", r.ValueText);
    }

    [Fact]
    public void ClauseScoping_DoesNotLeakOtherClauseKeywords()
    {
        // 前半句出现「召唤物」不影响逗号后玩家自身的力量词缀
        BuildAffixList list = ListOf(("词缀 1", "", "召唤物伤害 +5%，+16 力量"));
        Assert.Equal("16", One(CalcAffixStatRow.Strength, list).ValueText);
    }

    [Fact]
    public void CombinePoolContributions_MarksLifeAndShieldLabels()
    {
        BuildAffixList list = ListOf(
            ("基础", "", "+100 最大生命\n+50 最大护盾"),
            ("后缀 1", "T1", "+8% 最大生命"));
        LifeCalculationResult life = LifeCalculator.Calculate(10, list);
        ShieldCalculationResult shield = ShieldCalculator.Calculate(10, list);
        var merged = AffixStatCalculator.CombinePoolContributions(life, shield);

        Assert.Equal(life.Contributions.Count + shield.Contributions.Count, merged.Count);
        Assert.Contains(merged, c => c.CustomLabel == "生命");
        Assert.Contains(merged, c => c.CustomLabel == "护盾");
    }

    [Fact]
    public void CombinePoolContributions_PreservesExtraKind()
    {
        BuildAffixList list = ListOf(
            ("后缀 1", "T1", "+8% 最大生命"),
            ("后缀 2", "T1", "额外 +10% 最大生命"),
            ("后缀 3", "T1", "额外 +20% 最大护盾"));
        LifeCalculationResult life = LifeCalculator.Calculate(10, list);
        ShieldCalculationResult shield = ShieldCalculator.Calculate(10, list);
        var merged = AffixStatCalculator.CombinePoolContributions(life, shield);

        Assert.Equal(2, merged.Count(c => c.Kind == StatAffixContributionKind.Extra));
        Assert.Single(merged, c => c.Kind == StatAffixContributionKind.Percent && c.TotalValue == 8);
    }

    [Fact]
    public void SharedExtraPrefixAndSuffixLabelExtra_AreClassifiedAsExtra()
    {
        BuildAffixList list = ListOf(
            ("传奇", "T0", "释放核心斩击技能时，并使该次触发的技能额外 +40% 伤害、+40% 技能范围"),
            ("光环", "Lv.20", "周围有劲敌时，每秒 +8% 额外施法速度，最多 +24%"),
            ("天赋", "T1", "对攻击速度的加成与额外加成的 70% 同样作用于爆裂冷却回复速度"),
            ("天命", "T1", "精密 狂猛获得额外基础效果：+5% 施法速度"));

        StatAffixResult range = One(CalcAffixStatRow.SkillRange, list);
        Assert.Equal(0, range.PercentTotal, 6);
        Assert.Equal(1.4, range.ExtraFactor, 6);

        StatAffixResult extraCast = One(CalcAffixStatRow.ExtraCastSpeedBonus, list);
        Assert.Equal(1.08, extraCast.ExtraFactor, 6);

        StatAffixResult castBonus = One(CalcAffixStatRow.CastSpeedBonus, list);
        // 额外基础效果：+5% 施法速度 是普通施法速度（不共享额外）；对攻击速度的加成… 不被算入
        Assert.Equal(5, castBonus.ResultValue, 6);
    }

    [Fact]
    public void DoubleDamageChance_SumsChanceAndCountsIndependentMultiplierIntoExtraBonus()
    {
        BuildAffixList list = ListOf(
            ("前缀 1", "T1", "+30% 几率造成双倍伤害"),
            ("前缀 2", "T2", "+(20-25)% 几率造成双倍伤害"),
            ("后缀 1", "T1", "+10% 双倍伤害几率"),
            ("小天赋", "3/3 点", "+5% 几率造成双倍伤害"),
            ("后缀 2", "T1", "召唤物 +50% 几率造成双倍伤害"),
            ("传奇", "T0", "每 10 点力量，+5% 几率造成双倍伤害，上限 +50%"),
            ("传奇 2", "T0", "每 10% 溢出的双倍伤害几率，有 20% 几率转而造成四倍伤害"));

        StatAffixResult chance = One(CalcAffixStatRow.DoubleDamageChance, list);
        Assert.Equal(80, chance.ResultValue, 6); // 30 + 25 + 10 + 5*3 = 80
        Assert.Equal("80%", chance.ValueText);
        Assert.Equal(1.8, chance.ExtraFactor, 6); // 独立乘区 1 + 80/100

        StatAffixResult extra = One(CalcAffixStatRow.ExtraDamageBonus, list);
        Assert.Equal(1.8, extra.ExtraFactor, 6);
        Assert.Equal(80, extra.ResultValue, 6); // 无其它额外词缀时双倍几率 80% 折算为 +80%
        Assert.Equal("+80%", extra.ValueText);
        StatAffixContribution summary = Assert.Single(extra.Contributions);
        Assert.Equal("双倍几率", summary.CustomLabel);
    }

    [Fact]
    public void DoubleDamageChance_CapsAt100_InExtraDamageBonus_AndCombinesWithExtraDamageWords()
    {
        BuildAffixList list = ListOf(
            ("前缀 1", "T1", "+60% 几率造成双倍伤害"),
            ("后缀 1", "T1", "+55% 双倍伤害几率"),
            ("后缀 2", "T1", "额外 +30% 伤害"),
            ("后缀 3", "T1", "额外 +20% 法术伤害"),
            ("后缀 4", "T1", "额外 +20% 几率造成双倍伤害"));

        StatAffixResult chance = One(CalcAffixStatRow.DoubleDamageChance, list);
        Assert.Equal(100, chance.ResultValue, 6); // 60+55+20=135 封顶 100
        Assert.Equal("100%(超出+35%)", chance.ValueText);

        StatAffixResult extra = One(CalcAffixStatRow.ExtraDamageBonus, list);
        // 额外词缀 1.3*1.2 = 1.56；双倍几率乘区上限 ×2 → 3.12 倍（+212%）
        Assert.Equal(3.12, extra.ExtraFactor, 6);
        Assert.Equal(212, extra.ResultValue, 6);
        Assert.Equal("+212%", extra.ValueText);
        Assert.Equal(2, extra.Contributions.Count(c => c.CustomLabel != "双倍几率")); // 双倍几率词缀未被额外词缀重复计入
        StatAffixContribution doubleItem = Assert.Single(extra.Contributions, c => c.CustomLabel == "双倍几率");
        Assert.Equal(100, doubleItem.TotalValue, 6); // 计入额外伤害加成的双倍几率本身也不超过 100%
    }
}
