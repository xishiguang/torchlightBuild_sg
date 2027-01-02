using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Equipment;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Memories;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

public class AngerTraitTests
{
    private static BuildState NewAngerState(double rage = 100, bool berserk = true)
    {
        var state = new BuildState
        {
            SelectedHeroId = "Anger",
            Rage = rage,
            IsBerserk = berserk,
        };
        Hero anger = HeroDatabase.Default.Find("Anger")!;
        var selection = new HeroTraitSelection(anger, 90, state.IsMemoryCarried);
        selection.SelectDefaults();
        state.HeroTraits = selection;
        return state;
    }

    private static HeroTraitSnapshot Snapshot(BuildState state) => state.CaptureHeroTraitSnapshot()!;

    private static IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> Stats(BuildState state, BuildAffixList list)
        => AffixStatCalculator.Calculate(state, list);

    [Fact]
    public void BaseTrait_PerRageDamageAndMoveSpeed_AreDoubledInBerserk()
    {
        BuildState state = NewAngerState(100, berserk: true);
        var snapshot = Snapshot(state);
        AngerTraitValues values = AngerTraitCalculator.Evaluate(snapshot);

        Assert.True(values.IsActive);
        Assert.Equal(100, values.RawRage);
        Assert.Equal(200, values.EffectiveRage);
        Assert.Equal(44, values.RageDamageExtraPercent, 6);
        Assert.Equal(20, values.RageMoveSpeedPercent, 6);
        Assert.Equal(2.9, values.BurstBasePerLevelPercent, 6);

        BuildAffixList list = BuildAffixListBuilder.Build(state);
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats = Stats(state, list);
        Assert.Contains(stats[CalcAffixStatRow.MoveSpeed].Contributions, c => c.AffixName == "怒火" && c.Value == 20);
        Assert.Contains(stats[CalcAffixStatRow.ExtraDamageBonus].Contributions, c => c.AffixName == "怒火" && c.Value == 44);
    }

    [Fact]
    public void FrenzyFurious_AddsPerRageCritValue()
    {
        BuildState state = NewAngerState(100, berserk: true);
        Hero anger = HeroDatabase.Default.Find("Anger")!;
        HeroTrait frenzy = anger.FindTrait(AngerTraitCalculator.FrenzyFuriousId)!;
        Assert.True(state.HeroTraits!.Select(frenzy.Id));

        AngerTraitValues values = AngerTraitCalculator.Evaluate(Snapshot(state));
        Assert.True(values.HasFrenzyFurious);
        double perRage = state.TraitRankFor(frenzy) switch { 1 => 0.3, 2 => 0.5, 3 => 0.7, 4 => 0.9, _ => 1.1 };
        double expectedCrit = perRage * 200; // 100 怒气 × 暴气 2 倍
        Assert.Equal(expectedCrit, values.RageCritValuePercent, 6);

        BuildAffixList list = BuildAffixListBuilder.Build(state);
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats = Stats(state, list);
        Assert.Contains(stats[CalcAffixStatRow.AttackCritChance].Contributions, c => c.CustomLabel == "怒气暴击值" && c.Value == expectedCrit);
        Assert.Contains(stats[CalcAffixStatRow.SpellCritChance].Contributions, c => c.CustomLabel == "怒气暴击值" && c.Value == expectedCrit);
    }

    [Fact]
    public void TunnelVision_AppliesNonBurstPenalty_AndBurstBonus()
    {
        BuildState state = NewAngerState(100, berserk: true);
        AngerTraitValues values = AngerTraitCalculator.Evaluate(Snapshot(state));

        Assert.True(values.HasTunnelVision);
        Assert.Equal(-80, values.NonBurstDamageExtraPercent, 6);
        HeroTrait tunnel = HeroDatabase.Default.Find("Anger")!.FindTrait(AngerTraitCalculator.TunnelVisionId)!;
        double expectedBurst = state.TraitRankFor(tunnel) switch { 1 => 66, 2 => 77, 3 => 88, 4 => 99, _ => 110 };
        Assert.Equal(expectedBurst, values.BurstExtraDamagePercent, 6);
    }

    [Fact]
    public void RighteousFury_ChangesRageFlow_AndBurstCost()
    {
        BuildState state = NewAngerState(100, berserk: true);
        AngerTraitValues values = AngerTraitCalculator.Evaluate(Snapshot(state));

        Assert.True(values.HasRighteousFury);
        Assert.True(values.RagePerSecond > 0);
        Assert.True(values.BurstRageCost > 0);
    }

    [Fact]
    public void Burst_BaseLevel20_Uses340PercentAndDualWieldAverage()
    {
        var state = new BuildState { SelectedHeroId = BuildState.DefaultHeroId };
        BuildAffixList list = BuildAffixListBuilder.Build(state);
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats =
            AffixStatCalculator.Calculate(list, 0, 0, 0);

        var weapon1 = new AttackWeaponSnapshot("主手", new[] { "100 - 100 物理伤害" }, Array.Empty<WeaponAffixText>());
        var weapon2 = new AttackWeaponSnapshot("副手", new[] { "200 - 200 物理伤害" }, Array.Empty<WeaponAffixText>());
        BurstSkillCalculationResult result = BurstSkillCalculator.Calculate(
            list, SpecialSkillDatabase.Burst, null, 90, null, weapon1, weapon2, stats);

        Assert.Equal(20, result.SkillLevel);
        Assert.Equal(150.0 * 3.4, result.BaseFlatDamage, 6);
        Assert.Equal(1.0, result.SkillLevelMultiplier, 6);
        Assert.Equal(0.0, result.ExpectedDps, 6);
    }

    [Fact]
    public void Burst_AppliesSkillLevelBonus_WithTenPercentMultiplicativeScaling()
    {
        var state = new BuildState();
        var group = new BuildAffixGroup("装备", "测试", "测试装备", "", "#FFFFFF", new[]
        {
            new BuildAffixLine("前缀 1", "+5", "测试", "+5 攻击技能等级", false),
        });
        var list = new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, 1, 0);
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats = AffixStatCalculator.Calculate(list, 0, 0, 0);
        var weapon = new AttackWeaponSnapshot("主手", new[] { "100 - 100 物理伤害" }, Array.Empty<WeaponAffixText>());

        BurstSkillCalculationResult result = BurstSkillCalculator.Calculate(
            list, SpecialSkillDatabase.Burst, null, 90, null, weapon, null, stats);

        Assert.Equal(25, result.SkillLevel);
        Assert.Equal(Math.Pow(1.1, 5), result.SkillLevelMultiplier, 6);
    }

    [Fact]
    public void FourthMemory_AtPinnacleWithTraitLevelInherent_RaisesBaseTraitTo5_AndUnlocksArtificialMoon()
    {
        BuildState state = NewAngerState(100, berserk: true);
        state.Memories.SetBaseTraitMemoryEnabled(true);
        MemoryState baseMemory = state.Memories.BaseTraitMemory!;
        baseMemory.SetRarity(MemoryRarity.Pinnacle);
        MemoryAffixDefinition traitLevel = MemoryDatabase.Default.Affixes.Find("memory.origin.inherent.trait-level")!;
        baseMemory.SetInherent(0, traitLevel, 0);

        Hero anger = HeroDatabase.Default.Find("Anger")!;
        Assert.Equal(4, baseMemory.TraitLevelBonus);
        Assert.Equal(5, state.TraitRankFor(anger.BaseTrait!));

        AngerTraitValues values = AngerTraitCalculator.Evaluate(Snapshot(state));
        Assert.Equal(5, values.BaseTraitRank);
        Assert.Equal(1.5, values.ArtificialMoonCooldownPerTenRagePercent, 6);
        Assert.Equal(3.7, values.BurstBasePerLevelPercent, 6);
        Assert.Equal(0.4, baseMemory.BaseAndRandomValueScale, 6);
    }

    [Fact]
    public void FourthMemory_BaseAndRandomAffixes_AreReduced60Percent_WhileInherentIsNot()
    {
        BuildState state = NewAngerState(100, berserk: true);
        state.Memories.SetBaseTraitMemoryEnabled(true);
        MemoryState baseMemory = state.Memories.BaseTraitMemory!;
        baseMemory.SetRarity(MemoryRarity.Pinnacle); // 至臻最高 T0：固有 T1 与随机 T0 可选
        MemoryAffixDefinition traitLevel = MemoryDatabase.Default.Affixes.Find("memory.origin.inherent.trait-level")!;
        baseMemory.SetInherent(0, traitLevel, 0);
        MemoryAffixDefinition randomDef = MemoryDatabase.Default.Affixes.FindBySlot(MemoryAffixSlot.Random)
            .First(a => a.Numeric);
        baseMemory.SetRandom(0, randomDef, 0);
        double full = randomDef.ValueAt(0, 1.0);
        double effective = baseMemory.EffectiveAffixValue(baseMemory.RandomAffixes[0]!);
        Assert.Equal(full * 0.4, effective, 6);
        Assert.Equal(2, baseMemory.TraitLevelFlat); // 固有词条不参与 -60% 缩放
    }

    [Fact]
    public void BuildDataTransfer_RoundTrips_AngerRage_AndFourthMemory()
    {
        BuildState source = NewAngerState(75, berserk: false);
        source.Memories.SetBaseTraitMemoryEnabled(true);
        source.Memories.BaseTraitMemory!.SetRarity(MemoryRarity.Pinnacle);
        MemoryAffixDefinition traitLevel = MemoryDatabase.Default.Affixes.Find("memory.origin.inherent.trait-level")!;
        source.Memories.BaseTraitMemory.SetInherent(0, traitLevel, 0);

        string json = BuildDataTransfer.Serialize(source);
        var target = new BuildState();
        BuildDataTransfer.ImportJson(target, json);

        Assert.Equal(75, target.Rage);
        Assert.False(target.IsBerserk);
        Assert.NotNull(target.Memories.BaseTraitMemory);
        Assert.Equal(4, target.Memories.BaseTraitMemory!.TraitLevelBonus);
        Hero anger = HeroDatabase.Default.Find("Anger")!;
        Assert.Equal(5, target.TraitRankFor(anger.BaseTrait!));
    }

    [Fact]
    public void FourthMemory_DoesNotPolluteOriginTraitLevelSummary()
    {
        BuildState state = NewAngerState(100, berserk: true);
        MemorySummary before = MemoryCalculator.Summarize(state.Memories);
        state.Memories.SetBaseTraitMemoryEnabled(true);
        MemoryState baseMemory = state.Memories.BaseTraitMemory!;
        baseMemory.SetRarity(MemoryRarity.Pinnacle);
        MemoryAffixDefinition traitLevel = MemoryDatabase.Default.Affixes.Find("memory.origin.inherent.trait-level")!;
        baseMemory.SetInherent(0, traitLevel, 0);
        MemorySummary after = MemoryCalculator.Summarize(state.Memories);

        Assert.Equal(before.OriginTraitLevelBonus, after.OriginTraitLevelBonus);
        Assert.Equal(4, after.BaseTraitLevelBonus);
    }

    [Fact]
    public void AngerBurst_WithBerserkAndAttackMainSkill_ProducesNonZeroHitAndDps()
    {
        BuildState state = NewAngerState(100, berserk: true);
        Hero anger = HeroDatabase.Default.Find("Anger")!;
        state.HeroTraits!.Select(anger.FindTrait(AngerTraitCalculator.FrenzyFuriousId)!.Id);
        BuildAffixList list = BuildAffixListBuilder.Build(state);
        Skill main = SkillDatabase.Default.ActiveSkills.First(s => OutputRowVisibility.IsAttackSkill(s));
        HeroTraitSnapshot snapshot = Snapshot(state);
        var weapon = new AttackWeaponSnapshot("主手", new[] { "100 - 100 物理伤害", "1.0 攻击速度", "500 暴击值" }, Array.Empty<WeaponAffixText>());
        HeroTraitEffects effects = HeroTraitEffectBuilder.Build(snapshot, list);
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats =
            AffixStatCalculator.Calculate(list, state.Strength, state.Intelligence, state.Dexterity, main, 20, null, weapon, effects);

        BurstSkillCalculationResult burst = BurstSkillCalculator.Calculate(
            list, SpecialSkillDatabase.Burst, snapshot, state.Level, main, weapon, null, stats);

        Assert.True(burst.ExpectedHit > 0);
        Assert.True(burst.TriggerRate > 0);
        Assert.True(burst.ExpectedDps > 0);
        Assert.Equal(SpecialSkillDatabase.Burst.CooldownSeconds, burst.CooldownSeconds, 6);
    }

    [Fact]
    public void AngerBurst_WhenNotBerserk_HasNoTriggerRateOrDps()
    {
        BuildState state = NewAngerState(100, berserk: false);
        BuildAffixList list = BuildAffixListBuilder.Build(state);
        Skill main = SkillDatabase.Default.ActiveSkills.First(s => OutputRowVisibility.IsAttackSkill(s));
        HeroTraitSnapshot snapshot = Snapshot(state);
        var weapon = new AttackWeaponSnapshot("主手", new[] { "100 - 100 物理伤害" }, Array.Empty<WeaponAffixText>());
        HeroTraitEffects effects = HeroTraitEffectBuilder.Build(snapshot, list);
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats =
            AffixStatCalculator.Calculate(list, state.Strength, state.Intelligence, state.Dexterity, main, 20, null, weapon, effects);

        BurstSkillCalculationResult burst = BurstSkillCalculator.Calculate(
            list, SpecialSkillDatabase.Burst, snapshot, state.Level, main, weapon, null, stats);

        Assert.Equal(0, burst.TriggerRate);
        Assert.Equal(0, burst.ExpectedDps);
        Assert.True(burst.ExpectedHit > 0);
    }

    [Fact]
    public void Burst_AvailableInSkillSelection_OnlyForAngerHero()
    {
        SpecialSkillDefinition burst = Assert.Single(SpecialSkillDatabase.ForHero(SpecialSkillDatabase.BurstHeroId));
        Assert.Same(SpecialSkillDatabase.Burst, burst);
        Assert.Empty(SpecialSkillDatabase.ForHero(BuildState.DefaultHeroId));
        Assert.Empty(SpecialSkillDatabase.ForHero(null));
    }

    [Fact]
    public void CalculatorComputation_BurstSelectedAsSkill_ComputesBurstWithSkillLevelBonus()
    {
        BuildState state = NewAngerState(100, berserk: true);
        var group = new BuildAffixGroup("装备", "测试", "测试装备", "", "#FFFFFF", new[]
        {
            new BuildAffixLine("前缀 1", "+5", "测试", "+5 攻击技能等级", false),
        });
        var list = new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, 1, 0);
        Skill burstView = SpecialSkillDatabase.Burst.ToSkillView();
        var weapon = new AttackWeaponSnapshot("主手", new[] { "100 - 100 物理伤害", "1.0 攻击速度", "500 暴击值" }, Array.Empty<WeaponAffixText>());
        var input = new CalculatorComputationInput(
            AffixList: list,
            Level: state.Level,
            EnemyLevel: state.EnemyLevel,
            Strength: state.Strength,
            Intelligence: state.Intelligence,
            Dexterity: state.Dexterity,
            SelectedSkillId: SpecialSkillDatabase.BurstId,
            SelectedSkillRowIndex: -1,
            SelectedSkill: burstView,
            SelectedSkillLevel: SpecialSkillDatabase.Burst.BaseLevel,
            Weapon: weapon,
            HeroTraits: Snapshot(state),
            SpecialSkill: SpecialSkillDatabase.Burst);

        CalculatorComputationResult result = CalculatorComputation.Compute(input);

        Assert.NotNull(result.Burst);
        Assert.Equal(25, result.Burst!.SkillLevel);
        Assert.Equal(Math.Pow(1.1, 5), result.Burst.SkillLevelMultiplier, 6);
        Assert.True(result.Burst.ExpectedHit > 0);
        Assert.True(result.Burst.TriggerRate > 0);
        Assert.True(result.Burst.ExpectedDps > 0);
        Assert.Equal(25, result.StatResults[CalcAffixStatRow.BurstSkillLevel].ResultValue);
    }

    [Fact]
    public void Burst_Definition_MatchesCurrentTlidb_AndSkillLevelBonusUsesTags()
    {
        SpecialSkillDefinition burst = SpecialSkillDatabase.Burst;
        Assert.Equal(20, burst.BaseLevel);
        Assert.Equal(340, burst.WeaponDamagePercent, 6);
        Assert.Contains("攻击", burst.Tags);
        Assert.Contains("近战", burst.Tags);
        Assert.Contains("物理", burst.Tags);
        Assert.Contains("触发", burst.Tags);
        Assert.Contains("范围", burst.Tags);
        Assert.Contains("力量", burst.Tags);
        Assert.Contains("敏捷", burst.Tags);

        var group = new BuildAffixGroup("装备", "测试", "测试装备", "", "#FFFFFF", new[]
        {
            new BuildAffixLine("前缀 1", "T1", "测试", "+5 攻击技能等级", false),
            new BuildAffixLine("前缀 2", "T1", "测试", "+3 法术技能等级", false),
            new BuildAffixLine("前缀 3", "T1", "测试", "+1 全部技能等级", false),
            new BuildAffixLine("前缀 4", "T1", "测试", "+2 触发技能等级", false),
            new BuildAffixLine("前缀 5", "T1", "测试", "+7 近战技能等级", false),
        });
        var list = new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, 5, 0);

        Assert.Equal(20 + 5 + 1 + 2 + 7, SkillLevelResolver.Resolve(burst.ToSkillView(), burst.BaseLevel, list).EffectiveLevel);
    }

    [Fact]
    public void BurstSpell_Definition_MatchesHeroMultiSchemeRevivalScreenshot()
    {
        SpecialSkillDefinition spell = SpecialSkillDatabase.BurstSpell;
        Assert.Equal("爆裂术", spell.Name);
        Assert.Equal(20, spell.BaseLevel);
        Assert.Equal(1166, spell.PanelBaseMin, 6);
        Assert.Equal(1944, spell.PanelBaseMax, 6);
        Assert.Equal(288, spell.DamageEffectivenessPercent, 6);
        Assert.Equal(288, spell.EffectiveMultiplierPercent, 6);
        Assert.True(spell.IsPanelBaseSpell);
        Assert.True(spell.AllowsSpellBurst);
        Assert.True(spell.TriggersOnHit);
        Assert.Equal(new[] { "法术", "物理", "触发", "范围", "力量", "敏捷" }, spell.Tags);
        Assert.Contains(spell.ToSkillView().Stats, s => s.Label == "伤害倍率" && s.Value == "288%");

        var empty = new BuildAffixList(Array.Empty<BuildAffixGroup>(), Array.Empty<BuildAffixTab>(), 1, 0, 0);
        BasicFlatDamageResult flat = BasicFlatDamageCalculator.Calculate(empty, spell.ToSkillView(), spell.BaseLevel, null);
        Assert.Equal(false, flat.IsAttackSkill);
        Assert.Equal(1555, flat.Elements.Sum(e => e.BonusAppliedReferenceValue), 6);

        var group = new BuildAffixGroup("装备", "测试", "测试装备", "", "#FFFFFF", new[]
        {
            new BuildAffixLine("前缀 1", "T1", "测试", "+5 法术技能等级", false),
            new BuildAffixLine("前缀 2", "T1", "测试", "+3 攻击技能等级", false),
            new BuildAffixLine("前缀 3", "T1", "测试", "+1 全部技能等级", false),
        });
        var list = new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, 3, 0);
        Assert.Equal(20 + 5 + 1, SkillLevelResolver.Resolve(spell.ToSkillView(), spell.BaseLevel, list).EffectiveLevel);
    }

    [Fact]
    public void ForHero_WithHeroMultiSchemeRevival_ReplacesBurstWithBurstSpell()
    {
        Assert.Same(SpecialSkillDatabase.Burst, Assert.Single(SpecialSkillDatabase.ForHero(SpecialSkillDatabase.BurstHeroId)));
        Assert.Same(SpecialSkillDatabase.BurstSpell,
            Assert.Single(SpecialSkillDatabase.ForHero(SpecialSkillDatabase.BurstHeroId, SpecialSkillDatabase.HeroMultiSchemeRevivalId)));
        Assert.Empty(SpecialSkillDatabase.ForHero(BuildState.DefaultHeroId, SpecialSkillDatabase.HeroMultiSchemeRevivalId));
        Assert.Empty(SpecialSkillDatabase.ForHero(null, SpecialSkillDatabase.HeroMultiSchemeRevivalId));
    }

    [Fact]
    public void BurstSpell_UsesSpellDamageAndSpellBurstMultiplier_WithoutCritExpectation()
    {
        BuildState state = NewAngerState(100, berserk: true);
        var group = new BuildAffixGroup("装备", "测试", "测试装备", "", "#FFFFFF", new[]
        {
            new BuildAffixLine("前缀 1", "T1", "测试", "+100% 法术伤害", false),
            new BuildAffixLine("前缀 2", "T1", "测试", "+200% 攻击伤害", false),
            new BuildAffixLine("前缀 3", "T1", "测试", "法术迸发上限 +3", false),
            new BuildAffixLine("前缀 4", "T1", "测试", "法术迸发释放的技能额外 +50% 击中伤害", false),
        });
        var list = new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, 4, 0);
        Skill spellMain = SkillDatabase.Default.ActiveSkills.First(s => !OutputRowVisibility.IsAttackSkill(s) && s.HasTag("法术"));
        var weapon = new AttackWeaponSnapshot("主手", new[] { "999 - 999 物理伤害", "1.0 攻击速度" }, Array.Empty<WeaponAffixText>());
        HeroTraitSnapshot snapshot = Snapshot(state);
        HeroTraitEffects effects = HeroTraitEffectBuilder.Build(snapshot, list);
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats =
            AffixStatCalculator.Calculate(list, state.Strength, state.Intelligence, state.Dexterity, spellMain, 20, null, weapon, effects);

        var spellBurst = SpellBurstCalculator.Resolve(list, 5);
        Assert.Equal(3, spellBurst.CapStacks);
        Assert.Equal(50, spellBurst.ExtraDamagePercent, 6);
        Assert.Equal(1.5, spellBurst.ExtraFactor, 6);

        BurstSkillCalculationResult plain = BurstSkillCalculator.Calculate(
            list, SpecialSkillDatabase.BurstSpell, snapshot, state.Level, spellMain, weapon, null, stats);
        BurstSkillCalculationResult bursted = BurstSkillCalculator.Calculate(
            list, SpecialSkillDatabase.BurstSpell, snapshot, state.Level, spellMain, weapon, null, stats, spellBurst: spellBurst);

        Assert.True(plain.IsSpell);
        Assert.Equal(1555, plain.BaseFlatDamage, 6); // 不吃武器 999 点伤
        Assert.Equal(2.0, plain.TypeDamageMultiplier, 6); // 只吃 +100% 法术伤害，不吃 +200% 攻击伤害
        Assert.Equal("爆裂术单次期望伤害", plain.Rows[CalcAffixStatRow.BurstDamage].Name);
        Assert.Equal("爆裂术触发频率", plain.Rows[CalcAffixStatRow.BurstTriggerRate].Name);
        Assert.True(plain.TriggerRate > 0); // 法术主技能也能触发
        Assert.Equal(plain.ExpectedHit * 3 * 1.5, bursted.ExpectedHit, 6); // 迸发层数 × 专有增伤
        Assert.True(bursted.ExpectedDps > 0);

        BurstSkillCalculationResult originalBurst = BurstSkillCalculator.Calculate(
            list, SpecialSkillDatabase.Burst, snapshot, state.Level, spellMain, weapon, null, stats);
        Assert.False(originalBurst.IsSpell);
        // 用户口径：爆裂 / 爆裂术频率只看冷却上限，不看击中频率与暴击率
        Assert.Equal(1.0 / originalBurst.CooldownSeconds, originalBurst.TriggerRate, 6);
        Assert.Equal(1.0 / plain.CooldownSeconds, plain.TriggerRate, 6);
        Assert.Equal(plain.ExpectedHit * plain.TriggerRate, plain.ExpectedDps, 6);
    }

    [Fact]
    public void BurstTriggersAtCooldownCap_IgnoringHitSpeedAndCrit()
    {
        BuildState state = NewAngerState(100, berserk: true);
        var group = new BuildAffixGroup("装备", "测试", "测试装备", "", "#FFFFFF", new[]
        {
            new BuildAffixLine("前缀 1", "T1", "测试", "+500 暴击值", false),
            new BuildAffixLine("前缀 2", "T1", "测试", "+300% 暴击伤害", false),
            new BuildAffixLine("前缀 3", "T1", "测试", "+500% 攻击速度", false),
        });
        var list = new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, 3, 0);
        Skill spellMain = SkillDatabase.Default.Find("Fire_Burst")!;
        var weapon = new AttackWeaponSnapshot("主手", new[] { "100 - 100 物理伤害", "1.0 攻击速度" }, Array.Empty<WeaponAffixText>());
        HeroTraitSnapshot snapshot = Snapshot(state);
        HeroTraitEffects effects = HeroTraitEffectBuilder.Build(snapshot, list);
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats =
            AffixStatCalculator.Calculate(list, state.Strength, state.Intelligence, state.Dexterity, spellMain, 20, null, weapon, effects);

        BurstSkillCalculationResult burst = BurstSkillCalculator.Calculate(
            list, SpecialSkillDatabase.Burst, snapshot, state.Level, spellMain, weapon, null, stats);

        Assert.True(burst.CritChancePercent > 0);
        Assert.True(stats[CalcAffixStatRow.AttackSpeed].PercentTotal > 100);
        Assert.Equal(1.0 / burst.CooldownSeconds, burst.TriggerRate, 6);
        Assert.Contains("冷却上限", burst.Rows[CalcAffixStatRow.BurstTriggerRate].BaseFormulaText);
        Assert.DoesNotContain("× 暴击期望", burst.Rows[CalcAffixStatRow.BurstDamage].BaseFormulaText);
    }

    [Fact]
    public void Revival_ShoutingWrath_AddsExtraBurstTriggerAndReducesBurstDamage()
    {
        BuildState state = NewAngerState(100, berserk: true);
        MemoryRevivalAffixDefinition revival = MemoryRevivalDatabase.Default.Find("500200200")!;
        state.Memories.SetRevivalAffix(MemoryKind.Origin, revival, new double[] { 0 });
        HeroTraitSnapshot snapshot = Snapshot(state);
        MemoryRevivalEffects effects = MemoryRevivalCalculator.Evaluate(revival);
        Assert.Equal(MemoryRevivalCoverage.FullyCalculated, effects.Coverage);
        Assert.Equal(1, effects.Burst.ExtraTriggersPerCooldown);
        Assert.Equal(0.8, effects.Burst.DamageFactor, 6);

        var list = new BuildAffixList(Array.Empty<BuildAffixGroup>(), Array.Empty<BuildAffixTab>(), 1, 0, 0);
        Skill spellMain = SkillDatabase.Default.Find("Fire_Burst")!;
        var weapon = new AttackWeaponSnapshot("主手", new[] { "100 - 100 物理伤害", "1.0 攻击速度" }, Array.Empty<WeaponAffixText>());
        HeroTraitEffects traitEffects = HeroTraitEffectBuilder.Build(snapshot, list);
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats =
            AffixStatCalculator.Calculate(list, state.Strength, state.Intelligence, state.Dexterity, spellMain, 20, null, weapon, traitEffects);

        BurstSkillCalculationResult withoutRevival = BurstSkillCalculator.Calculate(
            list, SpecialSkillDatabase.Burst, snapshot, state.Level, spellMain, weapon, null, stats);
        BurstSkillCalculationResult withRevival = BurstSkillCalculator.Calculate(
            list, SpecialSkillDatabase.Burst, snapshot, state.Level, spellMain, weapon, null, stats,
            revival: effects.Burst);

        Assert.Equal(withoutRevival.ExpectedHit * 0.8, withRevival.ExpectedHit, 6);
        Assert.Equal(withoutRevival.TriggerRate * 2, withRevival.TriggerRate, 6);
        Assert.Equal(withRevival.ExpectedHit * withRevival.TriggerRate, withRevival.ExpectedDps, 6);
        Assert.Equal(1.0 / withRevival.CooldownSeconds, withRevival.RevivalExtraTriggerRate, 6);
    }

    [Fact]
    public void Revival_ShoutingWrath_ExtraTriggerAlsoBenefitsFromCooldownRecovery()
    {
        BuildState state = NewAngerState(100, berserk: true);
        MemoryRevivalAffixDefinition revival = MemoryRevivalDatabase.Default.Find("500200200")!;
        state.Memories.SetRevivalAffix(MemoryKind.Origin, revival, new double[] { 0 });
        HeroTraitSnapshot snapshot = Snapshot(state);
        MemoryRevivalEffects effects = MemoryRevivalCalculator.Evaluate(revival);

        var group = new BuildAffixGroup("装备", "测试", "测试装备", "", "#FFFFFF", new[]
        {
            new BuildAffixLine("前缀 1", "T1", "测试", "+300% 攻击速度", false),
        });
        var list = new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, 1, 0);
        Skill spellMain = SkillDatabase.Default.Find("Fire_Burst")!;
        var weapon = new AttackWeaponSnapshot("主手", new[] { "100 - 100 物理伤害", "1.0 攻击速度" }, Array.Empty<WeaponAffixText>());
        HeroTraitEffects traitEffects = HeroTraitEffectBuilder.Build(snapshot, list);
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats =
            AffixStatCalculator.Calculate(list, state.Strength, state.Intelligence, state.Dexterity, spellMain, 20, null, weapon, traitEffects);

        BurstSkillCalculationResult burst = BurstSkillCalculator.Calculate(
            list, SpecialSkillDatabase.Burst, snapshot, state.Level, spellMain, weapon, null, stats,
            revival: effects.Burst);

        Assert.True(burst.CooldownRecoveryPercent > 0);
        Assert.True(burst.CooldownSeconds < 0.3);
        // 额外触发同样吃冷却回复：频率 = 1 ÷ 有效冷却（> 1 ÷ 0.3 = 3.3333），而非固定 3.33 次/秒
        Assert.Equal(1.0 / burst.CooldownSeconds, burst.RevivalExtraTriggerRate, 6);
        Assert.True(burst.RevivalExtraTriggerRate > 1.0 / 0.3);
        Assert.Equal(2.0 / burst.CooldownSeconds, burst.TriggerRate, 6);
        Assert.Contains("冷却回复", burst.Rows[CalcAffixStatRow.BurstTriggerRate].Contributions
            .Single(c => c.CustomLabel == "震怒高吼").Text);
    }

    [Fact]
    public void CalculatorComputation_WithHeroMultiSchemeRevival_ComputesBurstSpell()
    {
        BuildState state = NewAngerState(100, berserk: true);
        MemoryRevivalAffixDefinition revival = MemoryRevivalDatabase.Default.Find(SpecialSkillDatabase.HeroMultiSchemeRevivalId)!;
        state.Memories.SetRevivalAffix(MemoryKind.Origin, revival, new double[] { 0 });
        HeroTraitSnapshot snapshot = Snapshot(state);
        Assert.Equal(SpecialSkillDatabase.HeroMultiSchemeRevivalId, snapshot.SelectedRevivalAffixId);
        Assert.Same(SpecialSkillDatabase.BurstSpell,
            Assert.Single(SpecialSkillDatabase.ForHero(snapshot.HeroId, snapshot.SelectedRevivalAffixId)));

        var group = new BuildAffixGroup("装备", "测试", "测试装备", "", "#FFFFFF", new[]
        {
            new BuildAffixLine("前缀 1", "T1", "测试", "法术迸发上限 +2", false),
        });
        var list = new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, 1, 0);
        Skill spellMain = SkillDatabase.Default.Find("Fire_Burst")!;
        SpellBurstCalculator.SpellBurstResult spellBurst = SpellBurstCalculator.Resolve(list, 5);
        var input = new CalculatorComputationInput(
            AffixList: list,
            Level: state.Level,
            EnemyLevel: state.EnemyLevel,
            Strength: state.Strength,
            Intelligence: state.Intelligence,
            Dexterity: state.Dexterity,
            SelectedSkillId: SpecialSkillDatabase.BurstSpellId,
            SelectedSkillRowIndex: -1,
            SelectedSkill: spellMain,
            SelectedSkillLevel: 20,
            Weapon: null,
            HeroTraits: snapshot,
            SpecialSkill: SpecialSkillDatabase.BurstSpell,
            SpellBurstTriggersPerSecond: 5);

        CalculatorComputationResult result = CalculatorComputation.Compute(input);

        Assert.Equal(2, spellBurst.CapStacks);
        Assert.NotNull(result.Burst);
        Assert.True(result.Burst!.IsSpell);
        Assert.Equal("爆裂术", result.Burst.SkillName);
        Assert.Equal(1555, result.Burst.BaseFlatDamage, 6);
        Assert.True(result.Burst.TriggerRate > 0);
        Assert.Equal(result.Burst.ExpectedHit * result.Burst.TriggerRate, result.Burst.ExpectedDps, 6);
        BurstSkillCalculationResult withoutSpellBurst = BurstSkillCalculator.Calculate(
            list, SpecialSkillDatabase.BurstSpell, snapshot, state.Level, spellMain, null, null, result.StatResults);
        Assert.Equal(withoutSpellBurst.ExpectedHit * spellBurst.CapStacks, result.Burst.ExpectedHit, 6);
        Assert.Equal("爆裂术技能等级", result.StatResults[CalcAffixStatRow.BurstSkillLevel].Name);
        Assert.Equal("爆裂术单次期望伤害", result.StatResults[CalcAffixStatRow.BurstDamage].Name);
        // 核心「每次 / 每秒击中伤害」应与英雄独立算法的爆裂单次 / DPS 完全一致（避免 138 vs 9396.84 口径割裂）
        StatAffixResult hitRow = result.StatResults[CalcAffixStatRow.HitDamage];
        Assert.Equal(result.Burst.ExpectedHit, hitRow.ResultValue, 6);
        Assert.Equal(DpsCalculator.FormatDps(result.Burst.ExpectedHit), hitRow.ValueText);
        Assert.Equal(DpsCalculator.FormatDps(result.Burst.ExpectedDps), hitRow.BaseValueText);
        Assert.Contains("次/秒", hitRow.FlatTotalText);
    }
}
