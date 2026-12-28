using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Memories;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

public class RangerOfGloryTraitTests
{
    private const string HeroId = "Ranger_of_Glory";

    private static BuildState NewState(string? selectedTraitId = null)
    {
        var state = new BuildState
        {
            SelectedHeroId = HeroId,
            Level = 90,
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

    private static Skill SplitShot => SkillDatabase.Default.Find("Split_Shot")!;

    private static Skill FlameSlash => SkillDatabase.Default.Find("Flame_Slash")!;

    private static AttackWeaponSnapshot Weapon()
        => new("主手", new[] { "100 - 100 物理伤害", "2 攻击速度", "500 暴击值" }, Array.Empty<WeaponAffixText>());

    private static CalculatorComputationResult Compute(BuildState state, Skill skill)
    {
        BuildAffixList list = BuildAffixListBuilder.Build(state);
        return CalculatorComputation.Compute(new CalculatorComputationInput(
            list, state.Level, state.EnemyLevel, state.Strength, state.Intelligence, state.Dexterity,
            skill.Id, 0, skill, 20, Weapon(), HeroTraits: HeroTraitSnapshot.Capture(state)));
    }

    private static void SelectRevivalAffix(BuildState state, string affixId)
    {
        MemoryRevivalAffixDefinition? definition = MemoryRevivalDatabase.Default.Find(affixId);
        Assert.NotNull(definition);
        state.Memories.SetRevivalAffix(MemoryKind.Origin, definition);
    }

    [Fact]
    public void BaseTrait_HasSixMagazineCapacity_AndAmmoDamageRanks()
    {
        BuildState state = NewState();
        HeroTraitSnapshot snapshot = HeroTraitSnapshot.Capture(state)!;
        RangerOfGloryValues rank1 = RangerOfGloryTraitCalculator.Evaluate(snapshot);

        Assert.True(rank1.IsActive);
        Assert.Equal(6, rank1.MagazineCapacity);
        Assert.Equal(35, rank1.BaseAmmoDamagePercent);
        Assert.False(rank1.HasArtificialMoon);
        Assert.Equal("600001", RangerOfGloryTraitCalculator.BaseTraitId);

        RangerOfGloryValues rank5 = RangerOfGloryTraitCalculator.Evaluate(snapshot with { BaseTraitRank = 5 });
        Assert.Equal(63, rank5.BaseAmmoDamagePercent);
        Assert.True(rank5.HasArtificialMoon);
    }

    [Fact]
    public void DefaultTraits_ComputeFinalDps_AndRows()
    {
        BuildState state = NewState();
        CalculatorComputationResult result = Compute(state, SplitShot);
        RangerOfGloryCalculationResult ranger = Assert.IsType<RangerOfGloryCalculationResult>(result.Ranger);

        Assert.True(ranger.IsActive);
        Assert.True(ranger.IsProjectileSkill);
        Assert.True(ranger.BaseDps > 0);
        Assert.True(ranger.FinalDps > ranger.BaseDps);
        Assert.Equal(ranger.BaseDps * ranger.DamageMultiplier, ranger.FinalDps, 6);
        Assert.InRange(ranger.SpecialAmmoChancePercent, 29.99, 30.01);
        Assert.True(ranger.MagicShotUptimePercent > 0);
        Assert.True(ranger.ReloadTimeSeconds > 0);
        Assert.InRange(ranger.FireUptimePercent, 0, 100);
        Assert.True(ranger.SpecialAmmoSlots >= 2);
        Assert.True(ranger.HasCleave);
        Assert.True(ranger.HasEternal);

        Assert.True(result.StatResults.ContainsKey(CalcAffixStatRow.RangerFinalDps));
        Assert.True(result.StatResults.ContainsKey(CalcAffixStatRow.RangerDamageMultiplier));
        Assert.True(result.StatResults.ContainsKey(CalcAffixStatRow.RangerSpecialAmmoChance));
        Assert.True(result.StatResults.ContainsKey(CalcAffixStatRow.RangerMagicShotUptime));
        Assert.True(result.StatResults.ContainsKey(CalcAffixStatRow.RangerReloadTime));
        Assert.True(result.StatResults.ContainsKey(CalcAffixStatRow.RangerFireUptime));
        Assert.True(result.StatResults.ContainsKey(CalcAffixStatRow.RangerSpecialAmmoPerShot));
        Assert.True(result.StatResults.ContainsKey(CalcAffixStatRow.RangerRevival));
        Assert.Contains(result.StatResults[CalcAffixStatRow.RangerDamageMultiplier].Contributions,
            c => c.CustomLabel == "基础弹药增伤" && c.Value == 35);
        Assert.Contains(result.StatResults[CalcAffixStatRow.RangerDamageMultiplier].Contributions,
            c => c.CustomLabel == "倾泻" && c.Value == 8);
    }

    [Fact]
    public void ArtificialMoonLevel5_AddsSpecialAmmoChance_AndMagicShotDuration()
    {
        BuildState state = NewState();
        HeroTraitSnapshot snapshot = HeroTraitSnapshot.Capture(state)!;
        CalculatorComputationResult baseResult = Compute(state, SplitShot);
        DpsResult dps = baseResult.Dps!;

        RangerOfGloryCalculationResult rank1 = RangerOfGloryCalculator.Calculate(snapshot, dps, SplitShot);
        RangerOfGloryCalculationResult rank5 = RangerOfGloryCalculator.Calculate(snapshot with { BaseTraitRank = 5 }, dps, SplitShot);

        Assert.InRange(rank1.SpecialAmmoChancePercent, 29.99, 30.01);
        Assert.InRange(rank5.SpecialAmmoChancePercent, 49.99, 50.01);
        Assert.True(rank5.MagicShotDurationSeconds > rank1.MagicShotDurationSeconds);
        Assert.True(rank5.FinalDps > rank1.FinalDps);
    }

    [Fact]
    public void RapidTrigger_AddsSpeedBasedSpecialAmmoChance_AndSwitches60Trait()
    {
        BuildState cleaveState = NewState();
        BuildState rapidState = NewState("600022");
        CalculatorComputationResult cleave = Compute(cleaveState, SplitShot);
        CalculatorComputationResult rapid = Compute(rapidState, SplitShot);

        Assert.True(cleave.Ranger!.HasCleave);
        Assert.False(cleave.Ranger.HasRapidTrigger);
        Assert.True(rapid.Ranger!.HasRapidTrigger);
        Assert.False(rapid.Ranger.HasCleave);

        // 用一个明确带 100% 攻击速度加成的 DPS 快照验证裂风扳机的速度转特殊弹药装填几率。
        DpsResult boosted = cleave.Dps! with { Speed = cleave.Dps!.SpeedBase * 2.0 };
        RangerOfGloryCalculationResult cleaveBoosted = RangerOfGloryCalculator.Calculate(
            HeroTraitSnapshot.Capture(cleaveState)!, boosted, SplitShot);
        RangerOfGloryCalculationResult rapidBoosted = RangerOfGloryCalculator.Calculate(
            HeroTraitSnapshot.Capture(rapidState)!, boosted, SplitShot);
        Assert.True(rapidBoosted.SpecialAmmoChancePercent > cleaveBoosted.SpecialAmmoChancePercent);
    }

    [Fact]
    public void Cleave_UsesAllMagazineAmmo_AndAddsPerSpecialAmmoDamage()
    {
        BuildState state = NewState();
        CalculatorComputationResult result = Compute(state, SplitShot);
        RangerOfGloryCalculationResult ranger = result.Ranger!;

        Assert.True(ranger.HasCleave);
        Assert.True(ranger.CleaveDamageFactor > 1);
        Assert.True(ranger.SpecialAmmoPerShot > ranger.SpecialAmmoChancePercent / 100.0);
        Assert.True(ranger.InsideShotFractionPercent > 0);
    }

    [Fact]
    public void Eternal_ExtendsMagicShot_AndPreparednessAddsSlotAndDamage()
    {
        BuildState eternalState = NewState();
        BuildState preparedState = NewState("600032");
        CalculatorComputationResult eternal = Compute(eternalState, SplitShot);
        CalculatorComputationResult prepared = Compute(preparedState, SplitShot);

        Assert.True(eternal.Ranger!.HasEternal);
        Assert.False(prepared.Ranger!.HasEternal);
        Assert.True(prepared.Ranger.HasPreparedness);
        Assert.Equal(3, prepared.Ranger.SpecialAmmoSlots);
        Assert.True(eternal.Ranger.MagicShotUptimePercent > prepared.Ranger.MagicShotUptimePercent);
        Assert.True(eternal.Ranger.MagicShotDurationSeconds > prepared.Ranger.MagicShotDurationSeconds);
    }

    [Fact]
    public void RoyalArsenal_CountsAllEquippedNobleAndMagnificentSupports_AndCaps()
    {
        BuildState state = NewState();
        Skill noble = SkillDatabase.Default.SupportSkills.First(s => s.IsNobleSupport);
        Skill noble2 = SkillDatabase.Default.SupportSkills.Last(s => s.IsNobleSupport);
        Skill magnificent = SkillDatabase.Default.SupportSkills.First(s => s.IsMagnificentSupport);
        state.Skills.SetSupport(false, 0, 0, noble.Id);
        state.Skills.SetSupport(false, 0, 1, magnificent.Id);
        state.Skills.SetSupport(true, 0, 0, noble2.Id);
        HeroTraitSnapshot captured = HeroTraitSnapshot.Capture(state)!;
        Assert.Equal(2, captured.NobleSupportCount);
        Assert.Equal(1, captured.MagnificentSupportCount);

        SelectRevivalAffix(state, RangerOfGloryTraitCalculator.RoyalArsenalId);
        HeroTraitSnapshot snapshot = HeroTraitSnapshot.Capture(state)!;
        RangerOfGloryValues values = RangerOfGloryTraitCalculator.Evaluate(snapshot);
        Assert.True(values.HasRoyalArsenal);
        Assert.Equal(50, values.RoyalArsenalProjectileSpeedPercent);
        Assert.Equal(20, values.RoyalArsenalProjectileDamagePercent);

        RangerOfGloryValues capped = RangerOfGloryTraitCalculator.Evaluate(snapshot with
        {
            MagnificentSupportCount = 4,
            NobleSupportCount = 4,
        });
        Assert.Equal(150, capped.RoyalArsenalProjectileSpeedPercent);
        Assert.Equal(30, capped.RoyalArsenalProjectileDamagePercent);

        CalculatorComputationResult result = Compute(state, SplitShot);
        Assert.True(result.Ranger!.HasRoyalArsenal);
        Assert.True(result.StatResults.ContainsKey(CalcAffixStatRow.RangerRevival));
        Assert.Contains(result.StatResults[CalcAffixStatRow.RangerRevival].Contributions,
            c => c.CustomLabel == "皇家军火库");
    }

    [Fact]
    public void RoyalArsenal_IncreasesProjectileDamageOnly_NotNonProjectile()
    {
        BuildState without = NewState();
        BuildState with = NewState();
        SelectRevivalAffix(with, RangerOfGloryTraitCalculator.RoyalArsenalId);
        with.Skills.SetSupport(false, 0, 0, SkillDatabase.Default.SupportSkills.First(s => s.IsNobleSupport).Id);

        CalculatorComputationResult baseline = Compute(without, SplitShot);
        CalculatorComputationResult revival = Compute(with, SplitShot);
        Assert.True(revival.Ranger!.FinalDps > baseline.Ranger!.FinalDps);
    }

    [Fact]
    public void NonProjectileSkill_DoesNotApplyRangerRows()
    {
        BuildState state = NewState();
        CalculatorComputationResult result = Compute(state, FlameSlash);
        RangerOfGloryCalculationResult ranger = Assert.IsType<RangerOfGloryCalculationResult>(result.Ranger);

        Assert.True(ranger.IsActive);
        Assert.False(ranger.IsProjectileSkill);
        Assert.Equal(1, ranger.DamageMultiplier);
        Assert.Empty(ranger.Rows);
        Assert.False(result.StatResults.ContainsKey(CalcAffixStatRow.RangerFinalDps));
    }
}
