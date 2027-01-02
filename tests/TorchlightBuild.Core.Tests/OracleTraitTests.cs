using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Memories;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 神谕者·希雅两系特性（众神之化身 / 渎神）计算与接入测试：
/// 神域祝福增伤 / 祝福转化 / 神力流转 / 神域威能 / 化身降身 / 圣者神行 / 迈过神域之槛；
/// 亵渎层数与腐蚀承伤 / 污秽洗礼 / 玷辱孤臣 / 群贤蒙垢 / 堕落之始 / 亵渎已极 / 倒置神龛。
/// </summary>
public sealed class OracleTraitTests
{
    private static readonly AttackWeaponSnapshot TestWeapon = new(
        "测试武器", new[] { "100 - 100 物理伤害", "1.5 攻击速度", "500 暴击值" }, Array.Empty<WeaponAffixText>());

    private static BuildState CreateState(string heroId, params string[] selectedTraits)
    {
        Hero hero = HeroDatabase.Default.Find(heroId)!;
        var state = new BuildState { Level = 95, SelectedHeroId = heroId };
        state.HeroTraits = new HeroTraitSelection(hero, state.Level);
        foreach (string id in selectedTraits)
        {
            state.HeroTraits.Select(id);
        }

        return state;
    }

    private static HeroTraitSnapshot Snapshot(BuildState state, int baseRank = 5, int traitRank = 5)
    {
        HeroTraitSnapshot snap = HeroTraitSnapshot.Capture(state)!;
        return snap with
        {
            BaseTraitRank = baseRank,
            ActiveTraits = snap.ActiveTraits
                .Select(t => new ActiveHeroTrait(t.Trait, t.Trait.IsBase ? baseRank : traitRank))
                .ToList(),
        };
    }

    private static BlessingSnapshot Blessings(int focus, int tenacity, int agility, bool autoFocus = false)
        => new(true, focus, true, tenacity, true, agility) { AutoFocusStacks = autoFocus };

    private static OracleTraitEffects Build(
        HeroTraitSnapshot snap, BlessingCaps? rawCaps = null, BlessingSnapshot? blessings = null)
        => OracleTraitCalculator.BuildEffects(snap, rawCaps ?? new BlessingCaps(4, 4, 4), blessings)!;

    private static CalculatorComputationResult Compute(
        HeroTraitSnapshot? snapshot, string skillId, BlessingSnapshot? blessings = null,
        DamageCalcMode mode = DamageCalcMode.Hit, int nearbyEnemyCount = 1, double enemyMissingLifePercent = 0)
    {
        Skill skill = SkillDatabase.Default.Find(skillId)!;
        return CalculatorComputation.Compute(new CalculatorComputationInput(
            BuildAffixList.Empty, 95, 90, 100, 100, 100, skill.Id, 0, skill, 20, TestWeapon,
            Blessings: blessings, SkillHitMode: SkillHitMode.OneProjectile, HeroTraits: snapshot,
            CalcMode: mode, NearbyEnemyCount: nearbyEnemyCount));
    }

    [Fact]
    public void NonOracleHero_HasNoOracleEffects()
    {
        BuildState state = CreateState("Anger");
        Assert.Null(OracleTraitCalculator.BuildEffects(Snapshot(state), new BlessingCaps(4, 4, 4), null));
    }

    // ==================== 众神之化身 ====================

    [Fact]
    public void Incarnation_BaseRealmAndArtificialMoon_AddBlessingExtraDamage()
    {
        BuildState state = CreateState("Incarnation_of_the_Gods");
        HeroTraitSnapshot snap = Snapshot(state);
        BlessingSnapshot blessings = Blessings(4, 4, 4);
        OracleTraitEffects effects = Build(snap, new BlessingCaps(4, 4, 4), blessings);

        // 神域内：坚韧有效 = 坚韧 4 + 灵动 4 = 8，灵动 = 0；总祝福层数 12
        // 基础神域：min(8, 12) 层 × 6% = 48%；人造月亮 Lv5：min(15, 8) × 1% = 8%
        Assert.Contains(effects.GenericExtraContributions, c => c.CustomLabel == "神域祝福增伤" && Math.Abs(c.TotalValue - 48) < 1e-6);
        Assert.Contains(effects.GenericExtraContributions, c => c.CustomLabel == "人造月亮增伤" && Math.Abs(c.TotalValue - 8) < 1e-6);

        // 端到端：火焰法术 DPS 相对无特性基准 = 1.48 × 1.08
        CalculatorComputationResult withHero = Compute(snap, "Fire_Burst", blessings);
        CalculatorComputationResult baseline = Compute(null, "Fire_Burst", blessings);
        Assert.Equal(1.48 * 1.08, withHero.Dps!.TotalDps / baseline.Dps!.TotalDps, 4);
    }

    [Fact]
    public void Incarnation_BlessingCapsTransfer_InsideOutsideAndRevival()
    {
        BuildState state = CreateState("Incarnation_of_the_Gods");
        HeroTraitSnapshot insideSnap = Snapshot(state) with { IsInsideDivineRealm = true };
        HeroTraitSnapshot outsideSnap = Snapshot(state) with { IsInsideDivineRealm = false };
        BlessingCaps raw = new(5, 6, 7); // 聚能 +1、坚韧 +2、灵动 +3

        // 神域内：灵动上限增减同样作用于坚韧 → 坚韧 6 + 3 = 9，灵动 7，聚能 5
        BlessingCaps inside = HeroTraitEffectBuilder.AdjustBlessingCaps(raw, insideSnap);
        Assert.Equal(new BlessingCaps(5, 9, 7), inside);
        // 神域外：坚韧上限增减同样作用于灵动 → 灵动 7 + 2 = 9，坚韧 6，聚能 5
        BlessingCaps outside = HeroTraitEffectBuilder.AdjustBlessingCaps(raw, outsideSnap);
        Assert.Equal(new BlessingCaps(5, 6, 9), outside);

        // 追忆复苏「迈过神域之槛」神域外 +1 所有祝福层数上限
        state.Memories.SetRevivalAffix(MemoryKind.Origin, MemoryRevivalDatabase.Default.Find("500203600")!);
        HeroTraitSnapshot outsideRevival = Snapshot(state) with { IsInsideDivineRealm = false };
        Assert.Equal("500203600", outsideRevival.SelectedRevivalAffixId);
        Assert.Equal(new BlessingCaps(6, 7, 10), HeroTraitEffectBuilder.AdjustBlessingCaps(raw, outsideRevival));
    }

    [Fact]
    public void Incarnation_AuthorityAndEthereal_ThresholdEffects()
    {
        // 神域内 + 神权稳固 Lv5：坚韧有效 8 层（≥6 且 <10）→ 额外 +38% 伤害
        BuildState authorityState = CreateState("Incarnation_of_the_Gods", "1110011");
        HeroTraitSnapshot authoritySnap = Snapshot(authorityState);
        BlessingSnapshot eightStacks = Blessings(0, 4, 4); // 坚韧 4 + 灵动 4 = 8
        OracleTraitEffects authority = Build(authoritySnap, new BlessingCaps(4, 4, 4), eightStacks);
        Assert.Contains(authority.GenericExtraContributions, c => c.CustomLabel == "神权稳固" && Math.Abs(c.TotalValue - 38) < 1e-6);

        // 坚韧有效 10 层 + 化身降身 Lv5（6.5 秒 / 10 秒冷却 = 65%）：11% × 10 层 × 65% = 71.5%
        BuildState nearDeathState = CreateState("Incarnation_of_the_Gods", "1110011", "1110031");
        HeroTraitSnapshot nearDeathSnap = Snapshot(nearDeathState);
        BlessingSnapshot tenStacks = Blessings(0, 5, 5);
        OracleTraitEffects nearDeath = Build(nearDeathSnap, new BlessingCaps(4, 4, 4), tenStacks);
        Assert.Contains(nearDeath.GenericExtraContributions, c => c.CustomLabel == "神权稳固" && Math.Abs(c.TotalValue - 71.5) < 1e-6);
        Assert.Equal(65.0, nearDeath.EnemyNearDeathUptimePercent, 6);
        Assert.Contains(nearDeath.GenericExtraContributions, c => c.CustomLabel == "化身降身" && Math.Abs(c.TotalValue - 25) < 1e-6);

        // 神域外 + 神性空灵 Lv5：灵动有效 8 层（≥6 且 <10）→ 额外 +34% 攻击和施法速度
        BuildState etherealState = CreateState("Incarnation_of_the_Gods", "1110012");
        HeroTraitSnapshot etherealSnap = Snapshot(etherealState) with { IsInsideDivineRealm = false };
        OracleTraitEffects ethereal = Build(etherealSnap, new BlessingCaps(4, 4, 4), eightStacks);
        Assert.Equal(34.0, ethereal.SpeedContributions.Sum(c => c.TotalValue), 6);

        // 灵动有效 10 层 + 生命濒危（配置项生命未满）→ 4% × 10 层 = 40% 额外伤害
        HeroTraitSnapshot etherealNearDeath = etherealSnap with { IsLifeNotFull = true };
        OracleTraitEffects etherealDmg = Build(etherealNearDeath, new BlessingCaps(4, 4, 4), tenStacks);
        Assert.Contains(etherealDmg.GenericExtraContributions, c => c.CustomLabel == "神性空灵" && Math.Abs(c.TotalValue - 40) < 1e-6);
        Assert.Equal(0.0, etherealDmg.SpeedContributions.Sum(c => c.TotalValue), 6);
    }

    [Fact]
    public void Incarnation_FlowMightAndSaintTravel_ApplyByRealmSide()
    {
        BlessingSnapshot tenStacks = Blessings(2, 4, 4); // 总祝福 10 层

        // 神域内 + 神力流转 Lv5：每层 -1.8% 受到伤害，上限 -38% → min(38, 18) = 18 减伤
        BuildState flowState = CreateState("Incarnation_of_the_Gods", "1110021");
        HeroTraitSnapshot flowSnap = Snapshot(flowState);
        OracleTraitEffects flowInside = Build(flowSnap, new BlessingCaps(4, 4, 4), tenStacks);
        Assert.Equal(18.0, flowInside.DamageReductionContributions.Sum(c => c.TotalValue), 6);

        // 神域外 + 神力流转 Lv5：速度 min(15, 10 × 0.75 = 7.5) = 7.5；伤害 min(34, 10 × 1.7 = 17) = 17
        HeroTraitSnapshot flowOutsideSnap = flowSnap with { IsInsideDivineRealm = false };
        OracleTraitEffects flowOutside = Build(flowOutsideSnap, new BlessingCaps(4, 4, 4), tenStacks);
        Assert.Equal(7.5, flowOutside.SpeedContributions.Sum(c => c.TotalValue), 6);
        Assert.Contains(flowOutside.GenericExtraContributions, c => c.CustomLabel == "神力流转增伤" && Math.Abs(c.TotalValue - 17) < 1e-6);

        // 神域内 + 神域威能 Lv5：对神域内敌人额外 +45% 伤害
        BuildState mightState = CreateState("Incarnation_of_the_Gods", "1110022");
        HeroTraitSnapshot mightSnap = Snapshot(mightState);
        OracleTraitEffects mightInside = Build(mightSnap, new BlessingCaps(4, 4, 4), tenStacks);
        Assert.Contains(mightInside.GenericExtraContributions, c => c.CustomLabel == "神域威能增伤" && Math.Abs(c.TotalValue - 45) < 1e-6);

        // 神域外 + 神域威能 Lv5：+65% 攻击和施法速度、+20% 移动速度
        HeroTraitSnapshot mightOutsideSnap = mightSnap with { IsInsideDivineRealm = false };
        OracleTraitEffects mightOutside = Build(mightOutsideSnap, new BlessingCaps(4, 4, 4), tenStacks);
        Assert.Equal(65.0, mightOutside.SpeedContributions.Sum(c => c.TotalValue), 6);
        Assert.Equal(20.0, mightOutside.MoveSpeedContributions.Sum(c => c.TotalValue), 6);

        // 神域外 + 圣者神行 Lv5：已损生命 30% → 10 档 × 2.3% = +23% 伤害，受到伤害 +6%（减伤贡献 -6）
        BuildState saintState = CreateState("Incarnation_of_the_Gods", "1110032");
        HeroTraitSnapshot saintSnap = Snapshot(saintState) with { IsInsideDivineRealm = false, MissingLifePercent = 30 };
        OracleTraitEffects saint = Build(saintSnap, new BlessingCaps(4, 4, 4), tenStacks);
        Assert.Contains(saint.GenericExtraContributions, c => c.CustomLabel == "圣者神行增伤" && Math.Abs(c.TotalValue - 23) < 1e-6);
        Assert.Contains(saint.DamageReductionContributions, c => c.CustomLabel == "圣者神行承伤" && Math.Abs(c.TotalValue - (-6)) < 1e-6);
    }

    [Fact]
    public void Incarnation_RevivalBeyondThreshold_ImmunityInside()
    {
        BuildState state = CreateState("Incarnation_of_the_Gods");
        state.Memories.SetRevivalAffix(MemoryKind.Origin, MemoryRevivalDatabase.Default.Find("500203600")!);
        HeroTraitSnapshot insideSnap = Snapshot(state) with { IsInsideDivineRealm = true };
        OracleTraitEffects inside = Build(insideSnap, new BlessingCaps(4, 4, 4), Blessings(4, 4, 4));
        Assert.True(inside.ImmuneControlAndCurse);

        var traits = new HeroTraitEffects(new BlessingCaps(4, 4, 4), Array.Empty<StatAffixContribution>(), Array.Empty<StatAffixContribution>(), Array.Empty<StatAffixContribution>(), Array.Empty<StatAffixContribution>(), Array.Empty<StatAffixContribution>(), Array.Empty<StatAffixContribution>(), Array.Empty<StatAffixContribution>(), oracle: inside);
        ImmunityResult immunity = ImmunityCalculator.Calculate(BuildAffixList.Empty, 0, null, traits);
        foreach (NegativeStatusKind kind in new[] { NegativeStatusKind.Frostbite, NegativeStatusKind.Freeze, NegativeStatusKind.Stun, NegativeStatusKind.Knockback, NegativeStatusKind.Weakness, NegativeStatusKind.Slow, NegativeStatusKind.Taunt, NegativeStatusKind.Blind, NegativeStatusKind.Curse })
        {
            Assert.True(immunity[kind].IsImmune, $"{kind} 应免疫");
        }
        // 非控制类异常（点燃 / 麻痹 / 凋零 / 创伤）不免疫
        Assert.False(immunity[NegativeStatusKind.Ignite].IsImmune);
        Assert.False(immunity[NegativeStatusKind.Paralysis].IsImmune);
        Assert.False(immunity[NegativeStatusKind.Wither].IsImmune);
        Assert.False(immunity[NegativeStatusKind.Trauma].IsImmune);

        // 神域外不免疫
        HeroTraitSnapshot outsideSnap = Snapshot(state) with { IsInsideDivineRealm = false };
        Assert.False(Build(outsideSnap, new BlessingCaps(4, 4, 4), Blessings(4, 4, 4)).ImmuneControlAndCurse);
    }

    // ==================== 渎神 ====================

    [Fact]
    public void Blasphemer_DesecrationStacksAndErosionExtra_ScaleErosionDamage()
    {
        // 无祝福上限词缀：亵渎层数 = 基础 3 层；每层 +15% 受到腐蚀伤害（叠乘）→ 1.15^3 − 1 = 52.0875%
        BuildState state = CreateState("Blasphemer");
        HeroTraitSnapshot snap = Snapshot(state);
        OracleTraitEffects effects = Build(snap, new BlessingCaps(4, 4, 4), null);
        Assert.Equal(3, effects.DesecrationStacks);
        Assert.Equal(Math.Pow(1.15, 3) * 100 - 100, effects.EnemyErosionTakenPercent, 6);
        // 基础 Lv5 额外 +20% 腐蚀伤害 × 45 污秽洗礼（唯一候选自动激活）Lv5 额外 +25% 腐蚀伤害
        Assert.Equal(1.20 * 1.25, effects.ElementExtraFactor(BasicFlatElements.Erosion), 6);
        Assert.Equal(1.0, effects.ElementExtraFactor(BasicFlatElements.Fire), 6);

        // 端到端：腐蚀法术（暗影弹）DPS 相对无特性基准 = 1.20 × 1.25 × 1.15^3
        CalculatorComputationResult withHero = Compute(snap, "Shadow_Shot");
        CalculatorComputationResult baseline = Compute(null, "Shadow_Shot");
        Assert.Equal(1.20 * 1.25 * Math.Pow(1.15, 3), withHero.Dps!.TotalDps / baseline.Dps!.TotalDps, 4);

        // 祝福上限词缀转化：每种祝福最多 +4 层亵渎上限（聚能 +2、坚韧 +5 → 4、灵动 +1 → 共 7）→ 3 + 7 = 10 层
        OracleTraitEffects converted = Build(snap, new BlessingCaps(6, 9, 5), null);
        Assert.Equal(10, converted.DesecrationStacks);

        // 75 亵渎已极：所有祝福上限为 0 后，超出 4 层的上限增量继续转为亵渎上限（上限 25）
        BuildState extremeState = CreateState("Blasphemer", "1120032");
        HeroTraitSnapshot extremeSnap = Snapshot(extremeState);
        // 聚能 +5、坚韧 +5、灵动 +4 → 上限降低后均为 0；转化 4+4+4=12 → 15 层，超出 1+1+0=2 → 17 层
        Assert.Equal(17, Build(extremeSnap, new BlessingCaps(9, 9, 8), null).DesecrationStacks);
        // 聚能 +12、坚韧 +12、灵动 +12 → 转化 12 + 超出 24 → 3 + 12 + 24 = 39 → 封顶 25
        Assert.Equal(25, Build(extremeSnap, new BlessingCaps(16, 16, 16), null).DesecrationStacks);
    }

    [Fact]
    public void Blasphemer_BlessingCapsAreReducedInsteadOfIncreased()
    {
        BuildState state = CreateState("Blasphemer");
        HeroTraitSnapshot snap = Snapshot(state);
        // 原上限 聚能 6(+2)、坚韧 9(+5)、灵动 5(+1) → 渎神下祝福上限变为 4−2=2、4−5→0、4−1=3
        BlessingCaps adjusted = HeroTraitEffectBuilder.AdjustBlessingCaps(new BlessingCaps(6, 9, 5), snap);
        Assert.Equal(new BlessingCaps(2, 0, 3), adjusted);
    }

    [Fact]
    public void Blasphemer_DisgracedAndSages_AddResistanceSpeedAndSacrificialPawn()
    {
        // 60 玷辱孤臣 Lv5：+30% 腐蚀抗性、+5% 腐蚀抗性上限；周围敌人数量 ≤1 时目标获得弃子 +10% 受到腐蚀伤害
        BuildState disgracedState = CreateState("Blasphemer", "1120021");
        HeroTraitSnapshot disgracedSnap = Snapshot(disgracedState);
        OracleTraitEffects disgraced = Build(disgracedSnap, new BlessingCaps(4, 4, 4), null);
        Assert.Equal(30.0, disgraced.ErosionResistancePercent, 6);
        Assert.Equal(5.0, disgraced.ErosionResistanceCapPercent, 6);
        double expectedTaken = (Math.Pow(1.15, 3) - 1) * 100 + 10;
        Assert.Equal(expectedTaken, disgraced.EnemyErosionTakenPercent, 6);

        var traits = new HeroTraitEffects(new BlessingCaps(4, 4, 4), Array.Empty<StatAffixContribution>(), Array.Empty<StatAffixContribution>(), Array.Empty<StatAffixContribution>(), Array.Empty<StatAffixContribution>(), Array.Empty<StatAffixContribution>(), Array.Empty<StatAffixContribution>(), Array.Empty<StatAffixContribution>(), oracle: disgraced);
        ResistanceCalculationResult resistances = ResistanceCalculator.Calculate(95, BuildAffixList.Empty, null, 0, traits);
        Assert.Equal(30.0, resistances.Erosion.ValueTotal, 6);
        Assert.Equal(5.0, resistances.Erosion.CapBonus, 6);
        Assert.Contains(resistances.Erosion.Contributions, c => c.AffixName == "玷辱孤臣" && Math.Abs(c.TotalValue - 30) < 1e-9);

        // 周围敌人数量 ≥2 时无弃子
        HeroTraitSnapshot manyEnemies = disgracedSnap with { NearbyEnemyCount = 3 };
        Assert.Equal((Math.Pow(1.15, 3) - 1) * 100, Build(manyEnemies, new BlessingCaps(4, 4, 4), null).EnemyErosionTakenPercent, 6);

        // 60 群贤蒙垢 Lv5：对亵渎目标造成伤害时攻击和施法速度 +60%
        BuildState sagesState = CreateState("Blasphemer", "1120022");
        OracleTraitEffects sages = Build(Snapshot(sagesState), new BlessingCaps(4, 4, 4), null);
        Assert.Equal(60.0, sages.SpeedContributions.Sum(c => c.TotalValue), 6);

        // 端到端：攻速 / 施法速度行计入 +60% 额外速度（施法速度行额外乘区 ×1.6）
        HeroTraitSnapshot sagesSnap = Snapshot(sagesState);
        CalculatorComputationResult result = Compute(sagesSnap, "Shadow_Shot");
        Assert.Contains(result.StatResults[CalcAffixStatRow.CastsPerSecond].Contributions, c => c.CustomLabel == "群贤蒙垢速度" && Math.Abs(c.TotalValue - 60) < 1e-6);
        Assert.Equal(1.6, result.StatResults[CalcAffixStatRow.CastsPerSecond].ExtraFactor, 4);
    }

    [Fact]
    public void Blasphemer_FallAndExtreme_AddPenetrationAndMissingLifeTaken()
    {
        // 75 堕落之始 Lv5：亵渎目标拥有控制类状态时获得如山罪愆（腐蚀抗性 -20%）→ 腐蚀穿透 +20
        BuildState fallState = CreateState("Blasphemer", "1120031");
        HeroTraitSnapshot fallSnap = Snapshot(fallState);
        OracleTraitEffects fall = Build(fallSnap, new BlessingCaps(4, 4, 4), null);
        Assert.Equal(20.0, fall.ErosionResistancePenetrationPercent, 6);
        var traits = new HeroTraitEffects(new BlessingCaps(4, 4, 4), Array.Empty<StatAffixContribution>(), Array.Empty<StatAffixContribution>(), Array.Empty<StatAffixContribution>(), Array.Empty<StatAffixContribution>(), Array.Empty<StatAffixContribution>(), Array.Empty<StatAffixContribution>(), Array.Empty<StatAffixContribution>(), oracle: fall);
        MonsterMitigationResult monster = MonsterMitigationCalculator.Calculate(
            BuildAffixList.Empty, GameConstants.DefaultMonsterArmor, GameConstants.DefaultMonsterResistancePercent, traitEffects: traits);
        Assert.Equal(GameConstants.DefaultMonsterResistancePercent - 20, monster.EffectiveResistancePercents[BasicFlatElements.Erosion], 6);
        Assert.Contains(monster.ResistancePenetrationContributions[BasicFlatElements.Erosion], c => c.CustomLabel == "如山罪愆穿透");

        // 75 亵渎已极 Lv5：目标每损失 5% 生命额外 +0.4% 受到腐蚀伤害；25% → 5 档 × 0.4% = +2%
        BuildState extremeState = CreateState("Blasphemer", "1120032");
        HeroTraitSnapshot extremeSnap = Snapshot(extremeState) with { EnemyMissingLifePercent = 25 };
        OracleTraitEffects extreme = Build(extremeSnap, new BlessingCaps(4, 4, 4), null);
        double expected = (Math.Pow(1.15, 3) - 1) * 100 + 5 * 0.4;
        Assert.Equal(expected, extreme.EnemyErosionTakenPercent, 6);
    }

    [Fact]
    public void OracleConfigFields_RoundTripThroughBuildDataTransfer()
    {
        var state = new BuildState { IsInsideDivineRealm = false, EnemyMissingLifePercent = 25 };
        string json = BuildDataTransfer.Serialize(state, "0.1.0");
        var target = new BuildState();
        BuildDataTransfer.ImportJson(target, json);
        Assert.False(target.IsInsideDivineRealm);
        Assert.Equal(25, target.EnemyMissingLifePercent, 6);
    }

    [Fact]
    public void Blasphemer_RevivalInvertedShrine_AddsErosionExtra50Percent()
    {
        BuildState state = CreateState("Blasphemer");
        state.Memories.SetRevivalAffix(MemoryKind.Origin, MemoryRevivalDatabase.Default.Find("500203700")!);
        HeroTraitSnapshot snap = Snapshot(state);
        Assert.Equal("500203700", snap.SelectedRevivalAffixId);
        OracleTraitEffects effects = Build(snap, new BlessingCaps(4, 4, 4), null);
        // 基础 Lv5 +20% × 污秽洗礼 Lv5 +25% × 倒置神龛 +50%
        Assert.Equal(1.20 * 1.25 * 1.50, effects.ElementExtraFactor(BasicFlatElements.Erosion), 6);
    }
}
