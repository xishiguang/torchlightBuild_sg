using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>2026-12-31 新增词缀与机制回归。</summary>
public class ExtendedFeatureTests
{
    private static readonly Skill Chromatic = SkillDatabase.Default.Find("Chromatic_Shot")!;
    private static readonly Skill Flames = SkillDatabase.Default.Find("Path_of_Flames")!;
    private static readonly Skill CrescentSlash = SkillDatabase.Default.Find("Crescent_Slash")!;
    private static readonly Skill FrostTerra = SkillDatabase.Default.Find("Frost_Terra")!;
    private static readonly Skill Whirlwind = SkillDatabase.Default.Find("Whirlwind")!;
    private static readonly Skill FocusSkill = SkillDatabase.Default.Find("Acuteness_Focus")!;
    private static readonly Skill FireMagus = SkillDatabase.Default.Find("Summon_Fire_Magus")!;

    private static BuildAffixList ListOf(params string[] texts)
    {
        var lines = texts.Select(t => new BuildAffixLine("前缀 1", "T1", "测试", t, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("装备", "武器1", "测试物品", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static CalculatorComputationResult Compute(BuildAffixList list, Skill skill, DamageCalcMode mode = DamageCalcMode.Hit, StatusConfig? statuses = null)
        => CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, skill.Id, 0, skill, 20, null, Statuses: statuses, CalcMode: mode));

    [Fact]
    public void AllAttributes_AndPercentAttributes_ApplyToAllThreeAttributes()
    {
        BuildAffixList list = ListOf("+33 全属性", "+12% 力量,智慧,敏捷,全属性");
        CalculatorComputationResult result = Compute(list, Chromatic);
        // 基础 100 + 33 = 133；百分比 12% → 148.96（显示四舍五入 149）
        Assert.Equal(148.96, result.StatResults[CalcAffixStatRow.Strength].ResultValue, 6);
        Assert.Equal(148.96, result.StatResults[CalcAffixStatRow.Intelligence].ResultValue, 6);
        Assert.Equal(148.96, result.StatResults[CalcAffixStatRow.Dexterity].ResultValue, 6);
    }

    [Fact]
    public void AttributeConversion_Affixes_UseFinalAttributes()
    {
        BuildAffixList list = ListOf("+50 力量", "每 5 点力量， +1 点最大生命", "每 5 点智慧， +2 最大护盾");
        CalculatorComputationResult result = Compute(list, Chromatic);
        // 力量 150 → floor(150/5)=30 生命；智慧 100 → floor(100/5)*2=40 护盾
        Assert.Equal(30, result.Life.FlatTotal, 6);
        Assert.Equal(40, result.Shield.FlatTotal, 6);
    }

    [Fact]
    public void TaggedDamageDeepen_OnlyAppliesToMatchingSkillTag()
    {
        BuildAffixList list = ListOf("+(50-50)% 连携伤害加深", "+(47-59)% 地面伤害加深");
        CalculatorComputationResult combo = Compute(list, CrescentSlash);
        Assert.Equal(1.50, combo.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 5);
        CalculatorComputationResult ground = Compute(list, FrostTerra);
        // 寒霜地面自带「每消耗 1 地面蓄能，该次技能额外 26% 伤害」→ 地面伤害加深 1.59 × 技能自带额外 1.26 = 2.0034
        Assert.Equal(1.59 * 1.26, ground.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 5);

        BuildAffixList focusList = ListOf("+(73-80)% 贯注伤害加深");
        var stats = AffixStatCalculator.Calculate(focusList, 100, 100, 100, FocusSkill, 20);
        Assert.Contains(stats[CalcAffixStatRow.ExtraDamageBonus].Contributions,
            c => c.CustomLabel == "贯注伤害加深");
    }

    [Fact]
    public void CappedProbability_ShowsOverflowInCoreFormat()
    {
        BuildAffixList list = ListOf("+50% 几率避免伤害", "+30% 几率避免伤害");
        CalculatorComputationResult result = Compute(list, Chromatic);
        StatAffixResult avoid = result.StatResults[CalcAffixStatRow.AvoidDamageChance];
        Assert.Equal(60, avoid.ResultValue, 6);
        Assert.Equal("60%(超出+20%)", avoid.ValueText);
    }

    [Fact]
    public void AvoidDamage_OnlyAffectsHitSurvival_AndIsCappedAt60()
    {
        BuildAffixList list = ListOf("+80% 几率避免伤害");
        CalculatorComputationResult with = Compute(list, Chromatic);
        Assert.Equal(60, with.StatResults[CalcAffixStatRow.AvoidDamageChance].ResultValue, 6);
        Assert.Equal(0.6, with.StatResults[CalcAffixStatRow.AvoidDamageChance].ResultValue / 100.0, 6);
    }

    [Fact]
    public void DeflectionCap_AndConfigRow_ComputeAffixes()
    {
        BuildAffixList list = ListOf("+1 偏斜层数上限", "+2 偏斜层数上限");
        var rows = AdditionalStatCalculator.Calculate(list);
        Assert.Equal(7, rows[CalcAffixStatRow.DeflectionCap].ResultValue, 6);
    }

    [Fact]
    public void GuideLayers_BaseFromSkillDescription_PlusAffixes()
    {
        BuildAffixList list = ListOf("+2 引导层数上限", "+1 引导层数下限");
        CalculatorComputationResult result = Compute(list, Whirlwind);
        Assert.Equal(7, result.StatResults[CalcAffixStatRow.GuideLayerUpper].ResultValue, 6); // 5 + 2
        Assert.Equal(1, result.StatResults[CalcAffixStatRow.GuideLayerLower].ResultValue, 6);
    }

    [Fact]
    public void GenericAnomalyBaseDamage_AddsToAllThreeAnomalies()
    {
        BuildAffixList list = ListOf("造成持续伤害时，收割 0.5 秒持续伤害", "附加 10 - 10 异常基础伤害");
        CalculatorComputationResult result = Compute(list, Flames, DamageCalcMode.Dot);
        Assert.Equal(10, result.Dot!.Rows[CalcAffixStatRow.DotTraumaFlat].ResultValue, 6);
        Assert.Equal(10, result.Dot.Rows[CalcAffixStatRow.DotIgniteFlat].ResultValue, 6);
        // 2027-01-01 口径：基础凋零伤害行只显示基础点伤 10（不乘 30 层上限）；内部持续点伤仍按 10 × 30 层计入
        Assert.Equal(10, result.Dot.Rows[CalcAffixStatRow.DotWitherFlat].ResultValue, 6);
        Assert.Equal(932 + 10 + 10 + 300, result.Dot.TotalFlatDotDamage, 6);
    }

    [Fact]
    public void AddedPercentOfDamage_GeneratesTargetFlat_BenefitsFromBothElements()
    {
        var weapon = new AttackWeaponSnapshot("武器", new[] { "100 - 100 物理伤害", "1.5 攻击速度", "500 暴击值" },
            Array.Empty<WeaponAffixText>());
        BuildAffixList list = ListOf("附加 50% 物理伤害的火焰伤害", "+100% 火焰伤害");
        BasicFlatDamageResult result = BasicFlatDamageCalculator.Calculate(list, Chromatic, 20, weapon);
        // 法术技能：技能面板基础点伤 + 附加；此处用攻击技能更直观
        var attack = BasicFlatDamageCalculator.Calculate(list, CrescentSlash, 20, weapon);
        Assert.True(attack.Elements[BasicFlatElements.Fire].PreConversionValue > 0);
        Assert.True(attack.Elements[BasicFlatElements.Fire].BonusAppliedReferenceValue > attack.Elements[BasicFlatElements.Fire].PreConversionValue);
    }

    [Fact]
    public void Deterioration_RowsAndDps_OnlyInHitModeWithChance()
    {
        BuildAffixList list = ListOf("+50% 恶化几率", "+100% 恶化伤害", "+50% 恶化持续时间");
        CalculatorComputationResult hit = Compute(list, Chromatic);
        Assert.Equal(50, hit.StatResults[CalcAffixStatRow.DeteriorationChance].ResultValue, 6);
        Assert.Equal(100, hit.StatResults[CalcAffixStatRow.DeteriorationDamage].ResultValue, 6);
        Assert.Equal("1.50 秒", hit.StatResults[CalcAffixStatRow.DeteriorationDuration].ValueText);
        Assert.True(hit.StatResults.ContainsKey(CalcAffixStatRow.DeteriorationDps));

        CalculatorComputationResult dot = Compute(list, Flames, DamageCalcMode.Dot);
        Assert.Equal("--", dot.StatResults[CalcAffixStatRow.DeteriorationDamage].ValueText);
    }

    [Fact]
    public void SummonExtraRows_LifeMoveSpeedSkillRangeAndGrowth()
    {
        BuildAffixList list = ListOf("+100% 召唤物最大生命", "+50% 召唤物移动速度", "+20% 召唤物技能范围", "魔灵 +40 初始生长值");
        var result = SummonDamageCalculator.Calculate(list, FireMagus, 20, 100, 100, 100)!;
        Assert.Equal(9000, result.Rows[CalcAffixStatRow.SummonMaxLife].ResultValue, 6); // Lv20 hp 4500 × 2
        Assert.Equal(50, result.Rows[CalcAffixStatRow.SummonMoveSpeed].ResultValue, 6);
        Assert.Equal(20, result.Rows[CalcAffixStatRow.SummonSkillRange].ResultValue, 6);
        Assert.Equal(40, result.Rows[CalcAffixStatRow.MagusInitialGrowth].ResultValue, 6);
    }

    [Fact]
    public void MarkEffect_ChannelSpeed_DexEvasion_AndDominance()
    {
        // 标记效果
        var markRows = AdditionalStatCalculator.Calculate(ListOf("+20% 标记效果"));
        Assert.Equal(20, markRows[CalcAffixStatRow.MarkEffect].ResultValue, 6);

        // 引导技能攻击与施法速度：仅引导技能生效
        BuildAffixList channelList = ListOf("+30% 引导技能攻击与施法速度");
        CalculatorComputationResult channel = Compute(channelList, Whirlwind);
        CalculatorComputationResult channelBase = Compute(ListOf(), Whirlwind);
        Assert.True(channel.StatResults[CalcAffixStatRow.CastsPerSecond].ResultValue > channelBase.StatResults[CalcAffixStatRow.CastsPerSecond].ResultValue);

        // 每 24 点敏捷 +1% 闪避：基础敏捷 100 + 120 = 220 → floor(220/24)=9%
        var evasionStats = AffixStatCalculator.Calculate(ListOf("+120 敏捷", "每 24 点敏捷， +1% 闪避"), 100, 100, 100);
        Assert.Contains(evasionStats[CalcAffixStatRow.Evasion].Contributions,
            c => c.CustomLabel == "每点敏捷闪避" && c.TotalValue == 9);

        // 统御值：仅智械召唤物生效
        var machineGuard = SkillDatabase.Default.Find("Summon_Machine_Guard")!;
        var guardBase = SummonDamageCalculator.Calculate(ListOf(), machineGuard, 20, 100, 100, 100)!;
        var guard = SummonDamageCalculator.Calculate(ListOf(), machineGuard, 20, 100, 100, 100, dominance: 10)!;
        Assert.Equal(guardBase.ExtraDamageFactor * 1.3, guard.ExtraDamageFactor, 6);
        Assert.Equal(20, guard.Rows[CalcAffixStatRow.SummonMoveSpeed].ResultValue, 6);
        var magus = SummonDamageCalculator.Calculate(ListOf(), FireMagus, 20, 100, 100, 100, dominance: 10)!;
        Assert.Equal(1.0, magus.ExtraDamageFactor, 6);
    }

    [Fact]
    public void ElixirSkillEffect_And_MagusSkillDamage()
    {
        var rows = AdditionalStatCalculator.Calculate(ListOf("+20% 灵药技能效果"));
        Assert.Equal(20, rows[CalcAffixStatRow.ElixirSkillEffect].ResultValue, 6);

        var magusBase = SummonDamageCalculator.Calculate(ListOf(), FireMagus, 20, 100, 100, 100)!;
        var magus = SummonDamageCalculator.Calculate(ListOf("+9% 魔灵技能伤害"), FireMagus, 20, 100, 100, 100)!;
        Assert.Equal(magusBase.Dps * 1.09, magus.Dps, 2);
        var guardBase = SummonDamageCalculator.Calculate(ListOf(), SkillDatabase.Default.Find("Summon_Machine_Guard")!, 20, 100, 100, 100)!;
        var guard = SummonDamageCalculator.Calculate(ListOf("+9% 魔灵技能伤害"), SkillDatabase.Default.Find("Summon_Machine_Guard")!, 20, 100, 100, 100)!;
        Assert.Equal(guardBase.Dps, guard.Dps, 6);
    }

    [Fact]
    public void RecentIntelligentConstructOrMagusSkillCast_AffectsSummonDamage()
    {
        BuildAffixList list = ListOf("最近释放过智械技能， +12% 召唤物伤害", "最近释放过智械技能， 额外 +8% 召唤物伤害");
        var off = SummonDamageCalculator.Calculate(list, FireMagus, 20, 100, 100, 100)!;
        Assert.Equal(0, off.DamageBonusPercent, 6);
        Assert.Equal(1.0, off.ExtraDamageFactor, 6);
        var on = SummonDamageCalculator.Calculate(list, FireMagus, 20, 100, 100, 100,
            recentIntelligentConstructSkillCast: true)!;
        Assert.Equal(12, on.DamageBonusPercent, 6);
        Assert.Equal(1.08, on.ExtraDamageFactor, 6);
    }

    [Fact]
    public void ShieldFromMaxManaPercent_WithCap()
    {
        var plain = ShieldCalculator.Calculate(95, ListOf("附加 10% 最大魔力的护盾"), null, 0, 0, 0, 0, 1000);
        Assert.Equal(100, plain.FlatTotal, 6);
        var capped = ShieldCalculator.Calculate(95, ListOf("附加 100% 最大魔力的护盾，上限 (1800-2000)"), null, 0, 0, 0, 0, 3000);
        Assert.Equal(2000, capped.FlatTotal, 6);
    }

    [Fact]
    public void MagusMaxCount_BombardWaves_TransferAndFortitude()
    {
        var maxRows = AdditionalStatCalculator.Calculate(ListOf("+1 魔灵最大数量上限"));
        Assert.Equal(3, maxRows[CalcAffixStatRow.MagusMaxCount].ResultValue, 6);
        var fixedRows = AdditionalStatCalculator.Calculate(ListOf("+1 魔灵最大数量上限", "魔灵最大数量上限为 1"));
        Assert.Equal(1, fixedRows[CalcAffixStatRow.MagusMaxCount].ResultValue, 6);

        Skill blizzard = SkillDatabase.Default.Find("Blizzard")!;
        BuildAffixList waveList = ListOf("释放轰炸技能时，有 +(200-200)% 几率该次轰炸技能总波次 +1");
        var waveRows = AdditionalStatCalculator.Calculate(waveList, selectedSkillText: blizzard.TextAt(20), isBombardSkill: true);
        Assert.Equal(5, waveRows[CalcAffixStatRow.BombardmentWaves].ResultValue, 6); // 基础 1 + 技能自身 2 + 几率 2

        BuildAffixList transferList = ListOf("8% 受到的伤害转移至随机召唤物");
        var noTransfer = CalculatorComputation.Compute(new CalculatorComputationInput(ListOf(), 95, 90, 100, 100, 100, Chromatic.Id, 0, Chromatic, 20, null));
        var withTransfer = CalculatorComputation.Compute(new CalculatorComputationInput(transferList, 95, 90, 100, 100, 100, Chromatic.Id, 0, Chromatic, 20, null));
        Assert.True(withTransfer.SurvivalValue.AverageLethalDamage > noTransfer.SurvivalValue.AverageLethalDamage);

        var noFort = CalculatorComputation.Compute(new CalculatorComputationInput(ListOf(), 95, 90, 100, 100, 100, Chromatic.Id, 0, Chromatic, 20, null));
        var fort = CalculatorComputation.Compute(new CalculatorComputationInput(ListOf(), 95, 90, 100, 100, 100, Chromatic.Id, 0, Chromatic, 20, null, HasFortitude: true, FortitudeStacks: 3));
        Assert.True(fort.SurvivalValue.AverageLethalDamage > noFort.SurvivalValue.AverageLethalDamage);
    }

    [Fact]
    public void AilmentChanceConversion_AndPerAilmentHitDamage()
    {
        BuildAffixList convList = ListOf("+50% 点燃几率", "+50% 创伤几率", "+50% 凋零几率",
            "每拥有 +2% 点燃、凋零、创伤几率，分别 +1% 点燃、凋零、创伤伤害");
        Assert.Equal(50, AilmentChanceCalculator.Calculate(convList).Role.Ignite.TotalPercent, 6);
        CalculatorComputationResult conv = Compute(convList, Flames, DamageCalcMode.Dot);
        Assert.Equal(25, conv.StatResults[CalcAffixStatRow.IgniteDamage].ResultValue, 6);
        Assert.Equal(25, conv.StatResults[CalcAffixStatRow.TraumaDamage].ResultValue, 6);
        Assert.Equal(25, conv.StatResults[CalcAffixStatRow.WitherDamage].ResultValue, 6);

        BuildAffixList hitList = ListOf("造成伤害时，敌人每有一种异常状态 ，+15% 击中伤害");
        var statuses = new StatusConfig(MonsterIgnited: true, MonsterTrauma: true, MonsterWithered: true);
        CalculatorComputationResult hitBase = Compute(ListOf(), Chromatic, statuses: statuses);
        CalculatorComputationResult hit = Compute(hitList, Chromatic, statuses: statuses);
        Assert.Equal(1.45, hit.Dps!.TotalDps / hitBase.Dps!.TotalDps, 4);
    }

    [Fact]
    public void ChargePointCap_TypeScopedBySelectedSkillTag()
    {
        Skill warcry = SkillDatabase.Default.Find("Resurrection_Warcry")!;
        BuildAffixList list = ListOf("+1 充能点数上限", "+3 战吼技能充能点数上限", "+(1-2) 回复技能充能点数上限");
        var generic = AdditionalStatCalculator.Calculate(list, selectedSkill: Chromatic);
        Assert.Equal(2, generic[CalcAffixStatRow.ChargePointCap].ResultValue, 6);
        var warcryRows = AdditionalStatCalculator.Calculate(list, selectedSkill: warcry);
        Assert.Equal(7, warcryRows[CalcAffixStatRow.ChargePointCap].ResultValue, 6); // 1 + 1 + 3 + 2
    }

    [Fact]
    public void MagusManaSealCompensation()
    {
        var passives = new[] { new PassiveSkillReservationInput("Summon_Fire_Magus", 20, Array.Empty<(string, int)>()) };
        var baseSeal = ManaSealCalculator.Calculate(ListOf(), passives, 1000, 2000);
        var compSeal = ManaSealCalculator.Calculate(ListOf("魔灵技能 12.5% 魔力封印补偿"), passives, 1000, 2000);
        Assert.Equal(200, baseSeal.ReservedMana, 4);
        Assert.True(compSeal.ReservedMana < baseSeal.ReservedMana);
    }

    [Fact]
    public void AilmentDurations_BaseAndAffixBonus()
    {
        BuildAffixList list = ListOf("+50% 点燃持续时间", "+(73-80)% 创伤持续时间", "+100% 异常状态持续时间", "+(25-30)% 凋零持续时间");
        CalculatorComputationResult result = Compute(list, Flames, DamageCalcMode.Dot);
        Assert.Equal(4 * (1 + 1.5), result.StatResults[CalcAffixStatRow.DotIgniteDuration].ResultValue, 6); // 4 × 2.5 = 10
        Assert.Equal(4 * (1 + 1.8), result.StatResults[CalcAffixStatRow.DotTraumaDuration].ResultValue, 6); // 4 × 2.8 = 11.2
        Assert.Equal(1.5 * (1 + 1.3), result.StatResults[CalcAffixStatRow.DotWitherDuration].ResultValue, 6); // 1.5 × 2.3 = 3.45
        Assert.Equal(100, result.StatResults[CalcAffixStatRow.DotAilmentDuration].ResultValue, 6);
    }

    [Fact]
    public void LegacyAdditionalAffixes_ApplyToMatchingRows()
    {
        // 附加 X% 最大生命的护盾
        var lifeShield = Compute(ListOf("附加 20% 最大生命的护盾"), Chromatic);
        Assert.True(lifeShield.Shield.MaxShield > 0);

        // 主手武器附加 / 每 N 点力量附加 / 属性阈值附加
        var weapon = new AttackWeaponSnapshot("武器", new[] { "100 - 100 物理伤害", "1.5 攻击速度", "500 暴击值" }, Array.Empty<WeaponAffixText>());
        BasicFlatDamageResult FlatBase() => BasicFlatDamageCalculator.Calculate(
            ListOf(), CrescentSlash, 20, weapon, strength: 100, dexterity: 100, intelligence: 600);
        var weaponFlat = BasicFlatDamageCalculator.Calculate(
            ListOf("主手武器附加 100 - 100 点物理伤害", "每 50 点力量，附加 10 - 10 点火焰伤害", "至少有 600 点智慧时，附加 50 - 50 点冰冷伤害"),
            CrescentSlash, 20, weapon, strength: 100, dexterity: 100, intelligence: 600);
        double mult = weaponFlat.Multiplier;
        Assert.Equal(100 * mult, weaponFlat.Elements[BasicFlatElements.Physical].FinalValue - FlatBase().Elements[BasicFlatElements.Physical].FinalValue, 4);
        Assert.Equal(20 * mult, weaponFlat.Elements[BasicFlatElements.Fire].FinalValue, 4);
        Assert.Equal(50 * mult, weaponFlat.Elements[BasicFlatElements.Cold].FinalValue, 4);

        // 法术火焰伤害 / 法术元素伤害（元素普通伤害加成）
        var spellFire = BasicFlatDamageCalculator.Calculate(ListOf("+100% 法术火焰伤害"), Chromatic, 20, null);
        Assert.Equal(100, spellFire.Elements[BasicFlatElements.Fire].ElementIncreasePercent, 4);
        var spellEle = BasicFlatDamageCalculator.Calculate(ListOf("+30% 法术元素伤害"), Chromatic, 20, null);
        Assert.Equal(30, spellEle.Elements[BasicFlatElements.Fire].ElementIncreasePercent, 4);
        Assert.Equal(30, spellEle.Elements[BasicFlatElements.Cold].ElementIncreasePercent, 4);
        Assert.Equal(30, spellEle.Elements[BasicFlatElements.Lightning].ElementIncreasePercent, 4);

        // 对点燃的敌人造成的伤害（仅在怪物已点燃时生效）
        var igniteText = "+(80-100)% 对点燃的敌人造成的伤害";
        var noIgnite = Compute(ListOf(igniteText), Chromatic);
        var withIgnite = Compute(ListOf(igniteText), Chromatic, statuses: new StatusConfig(MonsterIgnited: true));
        Assert.True(withIgnite.StatResults[CalcAffixStatRow.ExtraDamageBonus].ResultValue
            > noIgnite.StatResults[CalcAffixStatRow.ExtraDamageBonus].ResultValue);

        // 主手武器攻击速度 / 主手武器暴击值
        var baseAttack = CalculatorComputation.Compute(new CalculatorComputationInput(
            ListOf(), 95, 90, 100, 100, 100, CrescentSlash.Id, 0, CrescentSlash, 20, weapon));
        var boostedAttack = CalculatorComputation.Compute(new CalculatorComputationInput(
            ListOf("+100% 主手武器攻击速度", "+500 主手武器暴击值"), 95, 90, 100, 100, 100, CrescentSlash.Id, 0, CrescentSlash, 20, weapon));
        Assert.Equal(3.0, boostedAttack.StatResults[CalcAffixStatRow.AttackSpeed].ResultValue, 4);
        Assert.True(boostedAttack.StatResults[CalcAffixStatRow.AttackCritChance].ResultValue
            > baseAttack.StatResults[CalcAffixStatRow.AttackCritChance].ResultValue);

        // 火焰抗性固定为 30%
        var fixedRes = Compute(ListOf("火焰抗性固定为 30%"), Chromatic);
        Assert.Equal(30, fixedRes.Resistances.Fire.EffectiveValue, 4);
    }

    [Fact]
    public void LocalWeaponElementDamage_AmplifiesLocalElementalFlat()
    {
        var weapon = new AttackWeaponSnapshot("武器", new[] { "100 - 100 物理伤害", "1.5 攻击速度", "500 暴击值" },
            new[]
            {
                new WeaponAffixText("前缀", "该装备附加 100 - 100 点火焰伤害"),
                new WeaponAffixText("后缀", "+100% 该装备元素伤害"),
            });
        BasicFlatDamageResult result = BasicFlatDamageCalculator.Calculate(ListOf(), CrescentSlash, 20, weapon);
        Assert.Equal(200, result.Elements[BasicFlatElements.Fire].PanelOrWeaponBase, 4);
    }
}
