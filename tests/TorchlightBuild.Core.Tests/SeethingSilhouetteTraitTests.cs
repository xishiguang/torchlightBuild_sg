using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Memories;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

public class SeethingSilhouetteTraitTests
{
    private const string HeroId = "Seething_Silhouette";

    private static BuildState NewState(double rage = 100, bool berserk = true, string? selectedTraitId = null)
    {
        var state = new BuildState
        {
            SelectedHeroId = HeroId,
            Level = 90,
            Rage = rage,
            IsBerserk = berserk,
        };
        Hero hero = HeroDatabase.Default.Find(HeroId)!;
        var selection = new HeroTraitSelection(hero, state.Level, state.IsMemoryCarried);
        selection.SelectDefaults();
        state.HeroTraits = selection;
        if (selectedTraitId is not null)
        {
            Assert.True(selection.Select(selectedTraitId));
        }

        return state;
    }

    private static void EnableBaseTraitLevel5(BuildState state)
    {
        state.Memories.SetBaseTraitMemoryEnabled(true);
        MemoryState baseMemory = state.Memories.BaseTraitMemory!;
        baseMemory.SetRarity(MemoryRarity.Pinnacle);
        MemoryAffixDefinition traitLevel = MemoryDatabase.Default.Affixes.Find("memory.origin.inherent.trait-level")!;
        baseMemory.SetInherent(0, traitLevel, 0);
    }

    private static void SelectRevivalAffix(BuildState state, string affixId)
    {
        MemoryRevivalAffixDefinition? definition = MemoryRevivalDatabase.Default.Find(affixId);
        Assert.NotNull(definition);
        state.Memories.SetRevivalAffix(MemoryKind.Origin, definition);
    }

    private static Skill FlameSlash => SkillDatabase.Default.Find("Flame_Slash")!;

    private static Skill LightningStar => SkillDatabase.Default.Find("Lightning_Star")!;

    private static AttackWeaponSnapshot Weapon()
        => new("主手", new[] { "100 - 100 物理伤害", "2 攻击速度", "500 暴击值" }, Array.Empty<WeaponAffixText>());

    private static CalculatorComputationResult Compute(BuildState state, Skill skill)
    {
        BuildAffixList list = BuildAffixListBuilder.Build(state);
        return CalculatorComputation.Compute(new CalculatorComputationInput(
            list, state.Level, state.EnemyLevel, state.Strength, state.Intelligence, state.Dexterity,
            skill.Id, 0, skill, 20, Weapon(), HeroTraits: HeroTraitSnapshot.Capture(state)));
    }

    private static IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> Stats(BuildState state, Skill? skill = null)
    {
        BuildAffixList list = BuildAffixListBuilder.Build(state);
        return AffixStatCalculator.Calculate(state, list, skill, 20);
    }

    [Fact]
    public void BaseTrait_AttackSpeedUsesFloorEveryFiveRage_AndDoubleBerserkRage()
    {
        BuildState state = NewState(rage: 50, berserk: true);
        SeethingSilhouetteValues values = SeethingSilhouetteTraitCalculator.Evaluate(HeroTraitSnapshot.Capture(state));

        Assert.True(values.IsActive);
        Assert.Equal(100, values.EffectiveRage);
        Assert.Equal(20, values.AttackSpeedPercent);
        Assert.Equal(20, values.BerserkMoveSpeedPercent);
        Assert.Equal(45, values.BerserkSkillRangePercent);
        Assert.Equal(10, values.BerserkExtraDamagePercent);

        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats = Stats(state, FlameSlash);
        Assert.Contains(stats[CalcAffixStatRow.AttackSpeed].Contributions, c => c.CustomLabel == "怒气攻速" && c.Value == 20);
        Assert.Contains(stats[CalcAffixStatRow.MoveSpeed].Contributions, c => c.CustomLabel == "暴气移速" && c.Value == 20);
        Assert.Contains(stats[CalcAffixStatRow.MoveSpeed].Contributions, c => c.CustomLabel == "献身仪典" && c.Value == -30);
        Assert.Contains(stats[CalcAffixStatRow.SkillRange].Contributions, c => c.CustomLabel == "暴气范围" && c.Value == 45);
        Assert.Contains(stats[CalcAffixStatRow.CoreOutput].Contributions, c => c.CustomLabel == "暴气增伤" && c.Value == 10);
    }

    [Fact]
    public void BaseTrait_DoesNotApplyBerserkBonuses_WhenNotBerserk()
    {
        BuildState state = NewState(rage: 50, berserk: false);
        SeethingSilhouetteValues values = SeethingSilhouetteTraitCalculator.Evaluate(HeroTraitSnapshot.Capture(state));

        Assert.Equal(50, values.EffectiveRage);
        Assert.Equal(10, values.AttackSpeedPercent);
        Assert.Equal(0, values.BerserkMoveSpeedPercent); // 未暴气不获得暴气移速
        Assert.Equal(-30, values.OfferingMoveSpeedPenaltyPercent);
        Assert.Equal(0, values.BerserkSkillRangePercent);
        Assert.Equal(0, values.BerserkExtraDamagePercent);
        Assert.False(values.SpiritAlwaysActive);
        Assert.False(values.PlayerDisarmed);
    }

    [Fact]
    public void ArtificialMoon_GivesDoubleChanceAtBaseLevel5_WithDoubleRage()
    {
        BuildState state = NewState(rage: 50, berserk: true);
        EnableBaseTraitLevel5(state);
        HeroTraitSnapshot snapshot = HeroTraitSnapshot.Capture(state)!;
        SeethingSilhouetteValues values = SeethingSilhouetteTraitCalculator.Evaluate(snapshot);

        Assert.Equal(5, values.BaseTraitRank);
        Assert.Equal(20, values.DoubleDamageChancePercent);

        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats = Stats(state, FlameSlash);
        Assert.Contains(stats[CalcAffixStatRow.DoubleDamageChance].Contributions,
            c => c.CustomLabel == "人造月亮" && c.Value == 20);
    }

    [Fact]
    public void Offering_DisarmsPlayer_AndSpiritInheritsBodyDps()
    {
        BuildState state = NewState(rage: 100, berserk: true);
        SeethingSilhouetteValues values = SeethingSilhouetteTraitCalculator.Evaluate(HeroTraitSnapshot.Capture(state));
        Assert.True(values.HasOffering);
        Assert.True(values.PlayerDisarmed);
        Assert.True(values.SpiritAlwaysActive);
        Assert.Equal(25, values.OfferingSpiritDamagePercent);

        CalculatorComputationResult result = Compute(state, FlameSlash);
        SeethingSpiritCalculationResult seething = Assert.IsType<SeethingSpiritCalculationResult>(result.Seething);

        Assert.True(seething.SpiritSkillEligible);
        Assert.True(seething.PlayerDisarmed);
        Assert.Equal(0, seething.PlayerDps, 6);
        Assert.True(seething.SpiritDps > 0);
        Assert.Equal(seething.SpiritDps, seething.TotalDps, 6);
        Assert.Equal(100, seething.SpiritUptimePercent, 6);
    }

    [Fact]
    public void Onslaught_AddsPlayerDamage_AndAppliesSpiritAttackSpeedPenalty()
    {
        BuildState state = NewState(rage: 100, berserk: true, selectedTraitId: SeethingSilhouetteTraitCalculator.OnslaughtId);
        SeethingSilhouetteValues values = SeethingSilhouetteTraitCalculator.Evaluate(HeroTraitSnapshot.Capture(state));
        Assert.True(values.HasOnslaught);
        Assert.False(values.PlayerDisarmed);
        Assert.True(values.NoNaturalRageDrain);
        Assert.Equal(47, values.OnslaughtPlayerDamagePercent);
        Assert.Equal(1.5, values.SpiritDurationSeconds);
        Assert.Equal(-30, values.SpiritAttackSpeedPenaltyPercent);
        Assert.Equal(0.5, values.MeleeRageCostFactor);

        CalculatorComputationResult result = Compute(state, FlameSlash);
        SeethingSpiritCalculationResult seething = Assert.IsType<SeethingSpiritCalculationResult>(result.Seething);
        Assert.True(seething.PlayerDps > 0);
        Assert.True(seething.SpiritDps > 0);
        Assert.True(seething.PlayerDps > seething.SpiritDps);
        Assert.Equal(100, seething.SpiritUptimePercent, 6);
        Assert.Equal(0.7 * seething.BodyAttackSpeed, seething.SpiritAttackSpeed, 6);
        // 计算页「愠怒之灵攻速」行必须有实际数值，不能停留在 "--"
        Assert.True(result.StatResults.TryGetValue(CalcAffixStatRow.SeethingSpiritAttackSpeed, out StatAffixResult? spiritSpeedRow));
        Assert.Equal(seething.SpiritAttackSpeed, spiritSpeedRow.ResultValue, 6);
        Assert.Contains(spiritSpeedRow.Contributions, c => c.CustomLabel == "灵体攻速");
    }

    [Fact]
    public void Hysteria_AddsMissingLifeExtraAttackDamage()
    {
        BuildState state = NewState(rage: 100, berserk: true);
        state.MissingLifePercent = 50;
        SeethingSilhouetteValues values = SeethingSilhouetteTraitCalculator.Evaluate(HeroTraitSnapshot.Capture(state));
        Assert.True(values.HasHysteria);
        Assert.Equal(20, values.MissingLifeAttackDamagePercent, 6);

        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats = Stats(state, FlameSlash);
        Assert.Contains(stats[CalcAffixStatRow.AttackDamage].Contributions,
            c => c.CustomLabel == "歇斯底里" && c.Value == 20);
    }

    [Fact]
    public void GrowingAnger_GrantsRagePerSpiritCast_AndDoublesOnDoubleDamage()
    {
        BuildState withoutMoon = NewState(rage: 50, berserk: true, selectedTraitId: SeethingSilhouetteTraitCalculator.GrowingAngerId);
        CalculatorComputationResult baseResult = Compute(withoutMoon, FlameSlash);
        double baseGain = baseResult.Seething!.SpiritRageGainPerSecond;

        BuildState withMoon = NewState(rage: 50, berserk: true, selectedTraitId: SeethingSilhouetteTraitCalculator.GrowingAngerId);
        EnableBaseTraitLevel5(withMoon);
        CalculatorComputationResult moonResult = Compute(withMoon, FlameSlash);

        Assert.True(baseGain > 0);
        Assert.True(moonResult.Seething!.DoubleDamageChancePercent > 0);
        Assert.True(moonResult.Seething.SpiritRageGainPerSecond > baseGain);
    }

    [Fact]
    public void SplitForm_AppliesMaxLifeExtra_AndRageGainPerMaxLife()
    {
        BuildState state = NewState(rage: 100, berserk: true);
        SeethingSilhouetteValues values = SeethingSilhouetteTraitCalculator.Evaluate(HeroTraitSnapshot.Capture(state));
        Assert.True(values.HasSplitForm);
        Assert.Equal(-10, values.MaxLifeExtraPercent);
        Assert.Equal(1, values.RageGainPercentPer40Life);
        Assert.True(values.LifeRecoupNoHit);

        BuildAffixList list = BuildAffixListBuilder.Build(state);
        HeroTraitEffects effects = HeroTraitEffectBuilder.Build(HeroTraitSnapshot.Capture(state), list);
        LifeCalculationResult noTrait = LifeCalculator.Calculate(state.Level, list);
        LifeCalculationResult withTrait = LifeCalculator.Calculate(state.Level, list, effects);
        Assert.True(withTrait.MaxLife < noTrait.MaxLife);
    }

    [Fact]
    public void RageInfusion_UsesRecentFourSeconds_AndRemovesDisarmAfterFiveSeconds()
    {
        BuildState state = NewState(rage: 100, berserk: true, selectedTraitId: SeethingSilhouetteTraitCalculator.RageInfusionId);
        state.RecentRageGained = 100;
        state.BerserkElapsedSeconds = 5;
        SeethingSilhouetteValues values = SeethingSilhouetteTraitCalculator.Evaluate(HeroTraitSnapshot.Capture(state));

        Assert.True(values.HasRageInfusion);
        Assert.Equal(4, values.RageInfusionStacks);
        Assert.Equal(20, values.RageInfusionDamagePercent);
        Assert.True(values.RageInfusionFiveSecondActive);
        Assert.False(values.PlayerDisarmed);
        Assert.Equal(40, values.RageGainBonusPercent);

        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats = Stats(state, FlameSlash);
        Assert.Contains(stats[CalcAffixStatRow.CoreOutput].Contributions,
            c => c.CustomLabel == "斗气化形" && c.Value == 20);

        state.BerserkElapsedSeconds = 4;
        SeethingSilhouetteValues beforeFive = SeethingSilhouetteTraitCalculator.Evaluate(HeroTraitSnapshot.Capture(state));
        Assert.True(beforeFive.PlayerDisarmed);
        Assert.False(beforeFive.RageInfusionFiveSecondActive);
        Assert.Equal(20, beforeFive.RageInfusionDamagePercent);
    }

    [Fact]
    public void StarfallWasteland_RequiresRangedProjectile_AndAddsRangedRage()
    {
        BuildState state = NewState(rage: 100, berserk: true);
        SelectRevivalAffix(state, SeethingSilhouetteTraitCalculator.StarfallWastelandId);
        SeethingSilhouetteValues values = SeethingSilhouetteTraitCalculator.Evaluate(HeroTraitSnapshot.Capture(state));
        Assert.True(values.HasStarfallWasteland);
        Assert.False(SeethingSilhouetteTraitCalculator.IsSpiritSkillEligible(FlameSlash, starfallWasteland: true));
        Assert.True(SeethingSilhouetteTraitCalculator.IsSpiritSkillEligible(LightningStar, starfallWasteland: true));
        Assert.True(SeethingSilhouetteTraitCalculator.IsSpiritSkillEligible(FlameSlash, starfallWasteland: false));

        CalculatorComputationResult result = Compute(state, LightningStar);
        SeethingSpiritCalculationResult seething = Assert.IsType<SeethingSpiritCalculationResult>(result.Seething);
        Assert.True(seething.SpiritSkillEligible);
        Assert.True(seething.StarfallWastelandGainPerSecond > 0);
        Assert.True(seething.SpiritDps > 0);
    }

    [Fact]
    public void RageInfusionStacks_UseFourSecondRecentWindow_AndRankCap()
    {
        Assert.Equal(0, SeethingSilhouetteTraitCalculator.RageInfusionStacksFor(24, 5));
        Assert.Equal(1, SeethingSilhouetteTraitCalculator.RageInfusionStacksFor(25, 5));
        Assert.Equal(4, SeethingSilhouetteTraitCalculator.RageInfusionStacksFor(100, 1));
        Assert.Equal(8, SeethingSilhouetteTraitCalculator.RageInfusionStacksFor(300, 5));
    }

    [Fact]
    public void BuildDataTransfer_RoundTrips_SeethingState()
    {
        BuildState source = NewState(rage: 65, berserk: true, selectedTraitId: SeethingSilhouetteTraitCalculator.OnslaughtId);
        source.MissingLifePercent = 33;
        source.BerserkElapsedSeconds = 6;
        source.RecentRageGained = 80;
        SelectRevivalAffix(source, SeethingSilhouetteTraitCalculator.StarfallWastelandId);

        string json = BuildDataTransfer.Serialize(source);
        var target = new BuildState();
        BuildDataTransfer.ImportJson(target, json);

        Assert.Equal(65, target.Rage);
        Assert.True(target.IsBerserk);
        Assert.Equal(33, target.MissingLifePercent);
        Assert.Equal(6, target.BerserkElapsedSeconds);
        Assert.Equal(80, target.RecentRageGained);
        Assert.Equal(SeethingSilhouetteTraitCalculator.StarfallWastelandId, target.Memories.RevivedMemory?.RevivalAffix?.Id);
        HeroTraitSnapshot snapshot = HeroTraitSnapshot.Capture(target)!;
        Assert.True(snapshot.IsSeethingSilhouette);
        Assert.Equal(SeethingSilhouetteTraitCalculator.StarfallWastelandId, snapshot.SelectedRevivalAffixId);
        Assert.True(snapshot.HasActiveTrait(SeethingSilhouetteTraitCalculator.OnslaughtId));
    }

    [Fact]
    public void AncientHatred_ConsumesLifeForHysteriaRage_AndIncreasesIncomingHitDamage()
    {
        BuildState baseline = NewState(rage: 100, berserk: true);
        CalculatorComputationResult baseResult = Compute(baseline, FlameSlash);

        BuildState ancient = NewState(rage: 100, berserk: true);
        SelectRevivalAffix(ancient, SeethingSilhouetteTraitCalculator.AncientHatredId);
        SeethingSilhouetteValues values = SeethingSilhouetteTraitCalculator.Evaluate(HeroTraitSnapshot.Capture(ancient));
        Assert.True(values.HasAncientHatred);
        Assert.False(values.HasStarfallWasteland);

        CalculatorComputationResult ancientResult = Compute(ancient, FlameSlash);
        SeethingSpiritCalculationResult seething = Assert.IsType<SeethingSpiritCalculationResult>(ancientResult.Seething);
        Assert.True(seething.RageGainPerSecond > baseResult.Seething!.RageGainPerSecond);
        Assert.Contains(seething.Rows[CalcAffixStatRow.SeethingRageFlow].Contributions,
            c => c.CustomLabel == "先古憎恶" && c.Text.Contains("受击伤害", StringComparison.Ordinal));
    }

    [Fact]
    public void StarfallWasteland_WithOnslaught_SupportsRangedSpiritUptime()
    {
        BuildState state = NewState(rage: 100, berserk: true, selectedTraitId: SeethingSilhouetteTraitCalculator.OnslaughtId);
        SelectRevivalAffix(state, SeethingSilhouetteTraitCalculator.StarfallWastelandId);
        CalculatorComputationResult result = Compute(state, LightningStar);
        SeethingSpiritCalculationResult seething = Assert.IsType<SeethingSpiritCalculationResult>(result.Seething);

        Assert.True(seething.SpiritSkillEligible);
        Assert.True(seething.SpiritUptimePercent > 0);
        Assert.True(seething.PlayerDps > 0);
        Assert.True(seething.SpiritDps > 0);
    }

    [Fact]
    public void Hysteria_MissingLife_ActuallyIncreasesAttackDps()
    {
        BuildState noMissing = NewState(rage: 100, berserk: false);
        BuildState withMissing = NewState(rage: 100, berserk: false);
        withMissing.MissingLifePercent = 50;

        // 未暴气时献身不缴械、灵体不存在；以烈焰斩本体 DPS 对比歇斯底里 +20% 额外攻击伤害是否真进入秒伤乘区。
        CalculatorComputationResult baseline = Compute(noMissing, FlameSlash);
        CalculatorComputationResult hysteria = Compute(withMissing, FlameSlash);

        Assert.True(baseline.Dps is { HasSkill: true });
        Assert.True(hysteria.Dps!.TotalDps > baseline.Dps!.TotalDps);
    }
}
