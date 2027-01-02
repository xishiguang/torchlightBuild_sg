using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Memories;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 冰焰·吉玛三系特性（欢愉之焰 / 冰结之心 / 冰火融合）计算与接入测试：
/// 炼狱承伤与狱火沉沦、冰霜脉冲 / 凝冰 / 冰结值修正、冰火暴走覆盖率 / 穿透 / 抗性固定 / 转化与追忆复苏。
/// </summary>
public sealed class GemmaTraitTests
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

    private static BuildAffixList ListOf(params string[] texts)
    {
        var lines = texts.Select(t => new BuildAffixLine("前缀 1", "T1", "测试", t, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("装备", "武器1", "测试物品", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static CalculatorComputationResult Compute(
        BuildAffixList list,
        HeroTraitSnapshot? snapshot,
        string skillId,
        DamageCalcMode mode = DamageCalcMode.Hit,
        bool isMonsterFrostbitten = false,
        int skillLevel = 20)
    {
        Skill skill = SkillDatabase.Default.Find(skillId)!;
        return CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, skill.Id, 0, skill, skillLevel, TestWeapon,
            SkillHitMode: SkillHitMode.OneProjectile, IsMonsterFrostbitten: isMonsterFrostbitten,
            HeroTraits: snapshot, CalcMode: mode));
    }

    [Fact]
    public void NonGemmaHero_HasNoGemmaEffects()
    {
        BuildState state = CreateState("Anger");
        Assert.Null(GemmaTraitCalculator.BuildEffects(Snapshot(state)));
    }

    // ==================== 冰结之心 ====================

    [Fact]
    public void FrostbittenHeart_BaseAndSnowUponSnow_AddColdExtraAndFrostbiteBonuses()
    {
        BuildState state = CreateState("Frostbitten_Heart");
        HeroTraitSnapshot snap = Snapshot(state);
        GemmaTraitEffects effects = GemmaTraitCalculator.BuildEffects(snap)!;

        // 基础 Lv5：你和召唤物额外 +44% 冰冷伤害；人造月亮 +10 冰结值上限；45 雪上加霜（唯一候选自动激活）额外 +10% 冰冷伤害
        Assert.Equal(1.44 * 1.10, effects.PlayerElementExtraFactor(BasicFlatElements.Cold), 6);
        Assert.Equal(1.44 * 1.10, effects.SummonElementExtraFactor(BasicFlatElements.Cold), 6);
        Assert.Equal(10, effects.FrostbiteValueFlatBonus, 6);

        // 45 雪上加霜：突破上限 200、冰结效果 +80%
        Assert.Equal(200, effects.FrostbiteCapOverride);
        Assert.Equal(80, effects.FrostbiteEffectPercentBonus, 6);

        // 端到端：冰结值行 = 基础 10 + 人造月亮 10 = 20；冰结效果行 = +80%
        CalculatorComputationResult result = Compute(BuildAffixList.Empty, snap, "Ice_Shot");
        Assert.Equal(20.0, result.StatResults[CalcAffixStatRow.FrostbiteValue].ResultValue, 4);
        Assert.Equal(80.0, result.StatResults[CalcAffixStatRow.FrostbiteEffect].ResultValue, 4);
        Assert.Contains(result.StatResults[CalcAffixStatRow.FrostbiteEffect].Contributions, c => c.CustomLabel == "雪上加霜");

        // 冰冷技能 DPS 相对无特性基准提升 = 基础 44% × 雪上加霜 10%
        CalculatorComputationResult baseline = Compute(BuildAffixList.Empty, null, "Ice_Shot");
        Assert.Equal(1.44 * 1.10, result.Dps!.TotalDps / baseline.Dps!.TotalDps, 4);
    }

    [Fact]
    public void FrostbittenHeart_CondensedFrost_AddsColdTakenBasedOnFrostbiteOver120()
    {
        BuildState state = CreateState("Frostbitten_Heart", "910021"); // 60 级寒夜凝冰（Lv5 凝冰效果 +100%）
        HeroTraitSnapshot snap = Snapshot(state);
        GemmaTraitEffects effects = GemmaTraitCalculator.BuildEffects(snap)!;
        Assert.True(effects.HasCondensedFrost);
        Assert.Equal(100, effects.CondensedFrostEffectPercent, 6);

        // 每点 0.35% × (1 + 100%) = 0.7%；上限 28% × (1 + 100%) = 56%
        Assert.Equal(0.0, GemmaTraitCalculator.ResolveCondensedFrostColdTakenPercent(snap, 120), 6);
        Assert.Equal(7.0, GemmaTraitCalculator.ResolveCondensedFrostColdTakenPercent(snap, 130), 6);
        Assert.Equal(56.0, GemmaTraitCalculator.ResolveCondensedFrostColdTakenPercent(snap, 300), 6);

        // 端到端：+150 冰结值上限（基础 10 + 150 + 人造月亮 10 = 170，封顶 200）→ 超出 50 点 → +35% 受到冰冷伤害
        BuildAffixList list = ListOf("+150 冰结值上限");
        // 注意：凝冰效果按特性等级 1/5 与基础等级 1/5 对比时，基础 Lv1 无「+10 冰结值」且雪上加霜 +25% 冰结效果；
        // 这里只用高等级快照验证凝冰乘区公式与冰结值行数值。
        HeroTraitSnapshot lowSnap = Snapshot(state, baseRank: 1, traitRank: 1);
        HeroTraitSnapshot highSnap = Snapshot(state, baseRank: 5, traitRank: 5);
        CalculatorComputationResult low = Compute(list, lowSnap, "Ice_Shot", isMonsterFrostbitten: true);
        CalculatorComputationResult high = Compute(list, highSnap, "Ice_Shot", isMonsterFrostbitten: true);
        Assert.Equal(170.0, high.StatResults[CalcAffixStatRow.FrostbiteValue].ResultValue, 4);
        double expectedCondensed = GemmaTraitCalculator.ResolveCondensedFrostColdTakenPercent(highSnap, 170);
        Assert.Equal(35.0, expectedCondensed, 6);
        // 高等级同时有基础脉冲 +44% 与雪上加霜 +10% 冰冷额外伤害、冰结效果 +80%，这里只验证凝冰乘区按预期进入承伤。
        Assert.True(high.Dps!.TotalDps > low.Dps!.TotalDps);
    }

    [Fact]
    public void FrostbittenHeart_FrostDanceAndBitterCold_AddColdTakenAndPenetration()
    {
        BuildState state = CreateState("Frostbitten_Heart", "910022", "910031"); // 霜染舞步 + 苦寒浸染
        HeroTraitSnapshot snap = Snapshot(state);
        GemmaTraitEffects effects = GemmaTraitCalculator.BuildEffects(snap)!;

        // 霜染舞步 Lv5：每层 +18% 受到冰冷伤害 × 满 4 层 = +72%
        Assert.Equal(72.0, effects.EnemyElementTakenPercent[BasicFlatElements.Cold], 6);
        // 苦寒浸染 Lv5：冰冷抗性 -45%（计入冰冷穿透）
        Assert.Equal(45.0, effects.ElementPenetrationPercent[BasicFlatElements.Cold], 6);

        // 端到端：冰霜脉冲击中承伤 ×1.72（冰冷技能 DPS 相对未选 60/75 特性的同基础等级角色）
        BuildState baseOnlyState = CreateState("Frostbitten_Heart");
        HeroTraitSnapshot baseSnap = Snapshot(baseOnlyState);
        CalculatorComputationResult withDance = Compute(BuildAffixList.Empty, snap, "Ice_Shot");
        CalculatorComputationResult baseResult = Compute(BuildAffixList.Empty, baseSnap, "Ice_Shot");
        // 苦寒浸染同时使怪物冰冷抗性 -45%（默认抗性 30 → -15），也放大承伤。
        Assert.True(withDance.Dps!.TotalDps > baseResult.Dps!.TotalDps);

        // 怪物减伤：默认抗性 30 - 45 = -15；承伤倍率高于无穿透
        MonsterMitigationResult monster = MonsterMitigationCalculator.Calculate(
            BuildAffixList.Empty, GameConstants.DefaultMonsterArmor, GameConstants.DefaultMonsterResistancePercent,
            traitEffects: new HeroTraitEffects(new BlessingCaps(4, 4, 4), Array.Empty<StatAffixContribution>(), Array.Empty<StatAffixContribution>(), Array.Empty<StatAffixContribution>(), Array.Empty<StatAffixContribution>(), Array.Empty<StatAffixContribution>(), Array.Empty<StatAffixContribution>(), Array.Empty<StatAffixContribution>(), gemma: effects));
        Assert.Equal(-15.0, monster.EffectiveResistancePercents[BasicFlatElements.Cold], 6);
        Assert.Contains(monster.ResistancePenetrationContributions[BasicFlatElements.Cold], c => c.CustomLabel == "苦寒浸染穿透");
    }

    [Fact]
    public void FrostbittenHeart_RevivalFirstSnow_AddsFrostbitePerEnemyStatusAndReducesEffect()
    {
        BuildState state = CreateState("Frostbitten_Heart");
        state.Memories.SetRevivalAffix(MemoryKind.Origin, MemoryRevivalDatabase.Default.Find("500202600")!);
        state.IsMonsterFrostbitten = true;
        state.IsMonsterIgnited = true;
        state.IsMonsterParalyzed = true;
        HeroTraitSnapshot snap = Snapshot(state);
        Assert.Equal("500202600", snap.SelectedRevivalAffixId);
        Assert.Equal(3, snap.EnemyControlAilmentCurseCount);

        GemmaTraitEffects effects = GemmaTraitCalculator.BuildEffects(snap)!;
        // 冰结效果：雪上加霜 +80% - 50% = +30%
        Assert.Equal(30.0, effects.FrostbiteEffectPercentBonus, 6);
        // 冰结值上限：人造月亮 +10 + 3 种状态 × 50 = +160
        Assert.Equal(160.0, effects.FrostbiteValueFlatBonus, 6);
    }

    // ==================== 冰火融合 ====================

    [Fact]
    public void IceFireFusion_BurstUptimeAndEmbrace_ApplyFireColdExtra()
    {
        BuildState state = CreateState("Ice-Fire_Fusion");
        HeroTraitSnapshot snap = Snapshot(state); // 基础 Lv5 人造月亮：+100% 冰火暴走冷却回复速度
        GemmaTraitEffects effects = GemmaTraitCalculator.BuildEffects(snap)!;

        // 冷却 10 秒 / (1 + 100%) = 5 秒 = 持续时间 5 秒 → 期望覆盖率 100%
        Assert.Equal(100.0, effects.IceFireBurstUptimePercent, 4);
        // 45 冰火相拥（自动激活）Lv5：+22% 火焰与冰冷额外伤害；暴走 +33% → 火 / 冰乘区 = 1.33 × 1.22
        Assert.Equal(1.33 * 1.22, effects.PlayerElementExtraFactor(BasicFlatElements.Fire), 6);
        Assert.Equal(1.33 * 1.22, effects.PlayerElementExtraFactor(BasicFlatElements.Cold), 6);
        Assert.Equal(1.0, effects.PlayerElementExtraFactor(BasicFlatElements.Lightning), 6);

        // 端到端：火焰技能 DPS 相对基准 = 1.33 × 1.22
        CalculatorComputationResult withHero = Compute(BuildAffixList.Empty, snap, "Fire_Burst");
        CalculatorComputationResult baseline = Compute(BuildAffixList.Empty, null, "Fire_Burst");
        Assert.Equal(1.33 * 1.22, withHero.Dps!.TotalDps / baseline.Dps!.TotalDps, 4);
    }

    [Fact]
    public void IceFireFusion_RadiantAndRestless_AdjustUptimePenetrationMoveSpeedAndRegen()
    {
        // 60 冰火辉映 Lv5：持续时间 -50%（2.5 秒）；基础 Lv5 冷却 5 秒 → 覆盖率 50%；失去暴走后 3 秒衰减额外伤害期望 +30%；回复期望 3%/秒
        BuildState radiantState = CreateState("Ice-Fire_Fusion", "920022");
        HeroTraitSnapshot radiantSnap = Snapshot(radiantState);
        GemmaTraitEffects radiant = GemmaTraitCalculator.BuildEffects(radiantSnap)!;
        Assert.Equal(50.0, radiant.IceFireBurstUptimePercent, 4);
        // 暴走额外 33% × 50% = 16.5%；失去暴走额外 100%（平均 50% × 3/5 秒）= 30%；冰火相拥 22%
        Assert.Equal(1.165 * 1.30 * 1.22, radiant.PlayerElementExtraFactor(BasicFlatElements.Fire), 6);
        Assert.Equal(1.165 * 1.30 * 1.22, radiant.PlayerElementExtraFactor(BasicFlatElements.Cold), 6);
        Assert.Equal(3.0, radiant.LifeManaRegenPerSecondPercent, 6);

        // 60 躁动冰火 Lv5：冷却回复 +60%（含人造月亮共 +160% → 冷却 3.846 秒 < 5 秒 → 覆盖率 100%）；元素穿透 +24%；移速 +20%
        BuildState restlessState = CreateState("Ice-Fire_Fusion", "920021");
        HeroTraitSnapshot restlessSnap = Snapshot(restlessState);
        GemmaTraitEffects restless = GemmaTraitCalculator.BuildEffects(restlessSnap)!;
        Assert.Equal(100.0, restless.IceFireBurstUptimePercent, 4);
        Assert.Equal(24.0, restless.ElementPenetrationPercent[BasicFlatElements.Fire], 6);
        Assert.Equal(24.0, restless.ElementPenetrationPercent[BasicFlatElements.Cold], 6);
        Assert.Equal(24.0, restless.ElementPenetrationPercent[BasicFlatElements.Lightning], 6);
        Assert.Equal(0.0, restless.ElementPenetrationPercent[BasicFlatElements.Physical], 6);
        Assert.Equal(20.0, restless.MoveSpeedContributions.Sum(c => c.TotalValue), 6);
    }

    [Fact]
    public void IceFireFusion_PiercingHeartAndBurnIce_AddFirePercentDamageConversionAndFixedResistance()
    {
        // 75 级二选一：分别测试刺骨灼心（920031）与焚冰继火（920032）
        BuildState piercingState = CreateState("Ice-Fire_Fusion", "920031");
        HeroTraitSnapshot piercingSnap = Snapshot(piercingState);
        GemmaTraitEffects piercing = GemmaTraitCalculator.BuildEffects(piercingSnap)!;
        // 刺骨灼心 Lv5：附加冰冷伤害 54% 的火焰伤害
        Assert.Contains(piercing.AddedPercentDamages, a => a.SourceElement == BasicFlatElements.Cold
            && a.TargetElement == BasicFlatElements.Fire && Math.Abs(a.Percent - 54) < 1e-9);
        // 端到端：冰冷法术（冰锥术，面板法术冰冷伤害）产生火焰基础点伤 = 冰冷基础点伤 × 54%
        CalculatorComputationResult piercingResult = Compute(BuildAffixList.Empty, piercingSnap, "Ice_Lances");
        double coldBase = piercingResult.BasicFlatDamage.Elements[BasicFlatElements.Cold].PreConversionValue;
        Assert.True(coldBase > 0);
        Assert.Equal(coldBase * 0.54, piercingResult.BasicFlatDamage.Elements[BasicFlatElements.Fire].FinalValue, 2);

        BuildState burnState = CreateState("Ice-Fire_Fusion", "920032");
        HeroTraitSnapshot burnSnap = Snapshot(burnState);
        GemmaTraitEffects effects = GemmaTraitCalculator.BuildEffects(burnSnap)!;
        // 焚冰继火 Lv5：99% 冰冷伤害转化为火焰伤害；被冰结敌人火焰抗性固定为 -5%
        Assert.Contains(effects.Conversions, c => c.SourceElement == BasicFlatElements.Cold
            && c.TargetElement == BasicFlatElements.Fire && Math.Abs(c.Percent - 99) < 1e-9);
        Assert.Equal(-5.0, effects.FrostbiteFireResistanceFixedPercent);
        // 端到端：冰锥术 99% 冰冷伤害转化为火焰
        CalculatorComputationResult burnResult = Compute(BuildAffixList.Empty, burnSnap, "Ice_Lances");
        double burnColdPre = burnResult.BasicFlatDamage.Elements[BasicFlatElements.Cold].PreConversionValue;
        Assert.True(burnColdPre > 0);
        Assert.Equal(burnColdPre * 0.99, burnResult.BasicFlatDamage.Elements[BasicFlatElements.Fire].FinalValue, 2);
        Assert.Equal(burnColdPre * 0.01, burnResult.BasicFlatDamage.Elements[BasicFlatElements.Cold].FinalValue, 2);

        // 被冰结时火焰抗性固定为 -5%，不受抗性穿透影响；未被冰结时按正常抗性计算
        var traitOnly = new HeroTraitEffects(new BlessingCaps(4, 4, 4), Array.Empty<StatAffixContribution>(), Array.Empty<StatAffixContribution>(), Array.Empty<StatAffixContribution>(), Array.Empty<StatAffixContribution>(), Array.Empty<StatAffixContribution>(), Array.Empty<StatAffixContribution>(), Array.Empty<StatAffixContribution>(), gemma: effects);
        MonsterMitigationResult frozen = MonsterMitigationCalculator.Calculate(
            BuildAffixList.Empty, GameConstants.DefaultMonsterArmor, 75, traitEffects: traitOnly, isMonsterFrostbitten: true);
        Assert.Equal(-5.0, frozen.EffectiveResistancePercents[BasicFlatElements.Fire], 6);
        MonsterMitigationResult notFrozen = MonsterMitigationCalculator.Calculate(
            BuildAffixList.Empty, GameConstants.DefaultMonsterArmor, 75, traitEffects: traitOnly, isMonsterFrostbitten: false);
        Assert.Equal(75.0, notFrozen.EffectiveResistancePercents[BasicFlatElements.Fire], 6);

        // 45 冰火相拥：+10% 火焰和冰冷抗性
        ResistanceCalculationResult resistances = ResistanceCalculator.Calculate(95, BuildAffixList.Empty, null, 0, traitOnly);
        Assert.Contains(resistances.Fire.Contributions, c => c.AffixName == "冰火相拥" && Math.Abs(c.TotalValue - 10) < 1e-9);
        Assert.Contains(resistances.Cold.Contributions, c => c.AffixName == "冰火相拥" && Math.Abs(c.TotalValue - 10) < 1e-9);
    }

    [Fact]
    public void IceFireFusion_RevivalThreeMinds_GrantsElementalImpactLv40ToCoreSkill()
    {
        BuildState state = CreateState("Ice-Fire_Fusion");
        state.Memories.SetRevivalAffix(MemoryKind.Origin, MemoryRevivalDatabase.Default.Find("500202500")!);
        HeroTraitSnapshot snap = Snapshot(state);
        Assert.Equal("500202500", snap.SelectedRevivalAffixId);

        // 核心主动技能（灰烬之锤，火焰攻击）：额外获得 40 级元素冲击（+31.3% 元素额外伤害）
        CalculatorComputationResult withHero = Compute(BuildAffixList.Empty, snap, "Hammer_of_Ash");
        CalculatorComputationResult baseline = Compute(BuildAffixList.Empty, null, "Hammer_of_Ash");
        // 冰火暴走 33% × 冰火相拥 22% × 元素冲击 31.3%
        double expectedRatio = 1.33 * 1.22 * 1.313;
        Assert.Equal(expectedRatio, withHero.Dps!.TotalDps / baseline.Dps!.TotalDps, 3);
        Assert.Contains(withHero.Dps.ExtraContributions, c => c.AffixName == "元素冲击" && Math.Abs(c.TotalValue - 31.3) < 1e-6);
    }

    // ==================== 欢愉之焰 ====================

    [Fact]
    public void FlameOfPleasure_PurgatoryInfernalDamnationAndSubjectOfSkirt_ApplyTakenAndExtraDamage()
    {
        BuildState state = CreateState("Flame_of_Pleasure", "900022", "900032"); // 60 狱火沉沦 + 75 裙下之臣
        HeroTraitSnapshot snap = Snapshot(state);
        GemmaTraitEffects effects = GemmaTraitCalculator.BuildEffects(snap)!;

        // 基础 Lv5：炼狱范围内敌人额外 +76% 受到的伤害；45 绝望回声 Lv5：持续时间 +2 秒 → 7 秒
        Assert.Equal(76.0, effects.PurgatoryTakenPercent, 6);
        Assert.Equal(7.0, effects.PurgatoryDurationSeconds, 6);
        // 狱火沉沦 Lv5：每持续 1 秒额外 +10% 伤害和召唤物伤害 × 7 秒 = +70%
        Assert.Contains(effects.GenericExtraContributions, c => c.AffixName == "狱火沉沦" && Math.Abs(c.TotalValue - 70) < 1e-6);
        Assert.Contains(effects.SummonExtraDamageContributions, c => c.AffixName == "狱火沉沦" && Math.Abs(c.TotalValue - 70) < 1e-6);
        // 裙下之臣 Lv5：炼狱范围内敌人额外 +50% 受到的伤害、额外 +30% 火焰伤害
        Assert.Equal(126.0, effects.EnemyGeneralTakenPercent, 6);
        Assert.Equal(30.0, effects.EnemyElementTakenPercent[BasicFlatElements.Fire], 6);
        Assert.Equal(0.0, effects.EnemyElementTakenPercent[BasicFlatElements.Cold], 6);

        // 端到端：火焰法术（爆炎术）DPS 相对基准 = 狱火沉沦 ×1.70 × 通用承伤 ×2.26 × 火焰承伤 ×1.30
        CalculatorComputationResult withHero = Compute(BuildAffixList.Empty, snap, "Fire_Burst");
        CalculatorComputationResult baseline = Compute(BuildAffixList.Empty, null, "Fire_Burst");
        Assert.Equal(1.70 * 2.26 * 1.30, withHero.Dps!.TotalDps / baseline.Dps!.TotalDps, 3);

        // 60 无尽极刑 Lv5：淘汰 10% → 100 / 90 − 1 = +11.111% 额外伤害
        BuildState tormentState = CreateState("Flame_of_Pleasure", "900021");
        GemmaTraitEffects torment = GemmaTraitCalculator.BuildEffects(Snapshot(tormentState))!;
        double expectedGain = EliminationCalculator.GainPercentForThreshold(10);
        Assert.Contains(torment.GenericExtraContributions, c => c.AffixName == "无尽极刑" && Math.Abs(c.TotalValue - expectedGain) < 1e-6);
    }

    [Fact]
    public void FlameOfPleasure_BanquetOfBliss_AppliesScorchCurseFireTaken()
    {
        BuildState state = CreateState("Flame_of_Pleasure", "900031"); // 75 极乐狂宴（Lv5 40 级炽热诅咒）
        GemmaTraitEffects effects = GemmaTraitCalculator.BuildEffects(Snapshot(state))!;
        double expectedScorch = LegendaryAffixResolver.ResolveCurseTakenPercent("Scorch", 40);
        Assert.True(expectedScorch > 0);
        Assert.Equal(expectedScorch, effects.EnemyElementTakenPercent[BasicFlatElements.Fire], 6);
        Assert.Equal(76.0, effects.EnemyGeneralTakenPercent, 6);
        Assert.Contains(effects.EnemyTakenContributions, c => c.CustomLabel == "炽热诅咒");
    }

    [Fact]
    public void FlameOfPleasure_RevivalSweetPain_AppliesFireToErosionAndCorrosionFocusBuff()
    {
        BuildState state = CreateState("Flame_of_Pleasure");
        state.Memories.SetRevivalAffix(MemoryKind.Origin, MemoryRevivalDatabase.Default.Find("500202700")!);
        HeroTraitSnapshot snap = Snapshot(state);
        Assert.Equal("500202700", snap.SelectedRevivalAffixId);
        GemmaTraitEffects effects = GemmaTraitCalculator.BuildEffects(snap)!;

        // 99% 火焰伤害转化为腐蚀伤害
        Assert.Contains(effects.Conversions, c => c.SourceElement == BasicFlatElements.Fire
            && c.TargetElement == BasicFlatElements.Erosion && Math.Abs(c.Percent - 99) < 1e-9);
        // 20 级精密 侵蚀贯注增益：额外 +15.6% 腐蚀伤害、+15% 凋零几率、附加 2-2 基础凋零伤害
        Assert.Equal(1.156, effects.PlayerElementExtraFactor(BasicFlatElements.Erosion), 6);
        Assert.Equal(15.0, effects.WitherChancePercent, 6);
        Assert.Equal(2.0, effects.AddedWitherFlatMean, 6);
        // 20 级腐化之灵的魔灵之源效果：额外 -9.15% 受到的持续伤害
        Assert.Contains(effects.DotReductionContributions, c => Math.Abs(c.TotalValue - 9.15) < 1e-6);

        // 端到端：火焰法术（爆炎术）基础点伤 99% 转化为腐蚀
        CalculatorComputationResult result = Compute(BuildAffixList.Empty, snap, "Fire_Burst");
        double firePre = result.BasicFlatDamage.Elements[BasicFlatElements.Fire].PreConversionValue;
        Assert.True(result.BasicFlatDamage.Elements[BasicFlatElements.Erosion].FinalValue > 0);
        Assert.Equal(firePre * 0.99, result.BasicFlatDamage.Elements[BasicFlatElements.Erosion].FinalValue, 2);
    }

    [Fact]
    public void FlameOfPleasure_RevivalSweetPain_AddsDotReductionAndWitherChanceRows()
    {
        BuildState state = CreateState("Flame_of_Pleasure");
        state.Memories.SetRevivalAffix(MemoryKind.Origin, MemoryRevivalDatabase.Default.Find("500202700")!);
        HeroTraitSnapshot snap = Snapshot(state);
        CalculatorComputationResult result = Compute(BuildAffixListBuilder.Build(state), snap, "Fire_Burst", DamageCalcMode.Dot);
        Assert.Contains(result.StatResults[CalcAffixStatRow.DotDamageReduction].Contributions, c => c.CustomLabel == "魔灵之源");
        Assert.True(result.StatResults[CalcAffixStatRow.WitherChance].ResultValue >= 15.0 - 1e-6);
    }
}
