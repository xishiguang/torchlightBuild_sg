using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Memories;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

public class WindStalkerTraitTests
{
    private const string HeroId = "Wind_Stalker";

    private static BuildState NewState(string? selectedTraitId = null)
    {
        var state = new BuildState { SelectedHeroId = HeroId, Level = 90 };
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

    private static Skill FlameSlash => SkillDatabase.Default.Find("Flame_Slash")!;
    private static Skill ThunderSlash => SkillDatabase.Default.Find("Thunder_Slash")!;
    private static Skill ChromaticShot => SkillDatabase.Default.Find("Chromatic_Shot")!;
    private static Skill MultistrikeSupport => SkillDatabase.Default.Find("Multistrike")!;

    private static AttackWeaponSnapshot Weapon()
        => new("主手", new[] { "100 - 100 物理伤害", "2 攻击速度", "500 暴击值" }, Array.Empty<WeaponAffixText>());

    private static CalculatorComputationResult Compute(
        BuildState state,
        Skill skill,
        HeroTraitSnapshot? traitOverride = null,
        IReadOnlyList<(Skill Support, int Level)>? supports = null)
    {
        BuildAffixList list = BuildAffixListBuilder.Build(state);
        return CalculatorComputation.Compute(new CalculatorComputationInput(
            list, state.Level, state.EnemyLevel, state.Strength, state.Intelligence, state.Dexterity,
            skill.Id, 0, skill, 20, Weapon(), HeroTraits: traitOverride ?? HeroTraitSnapshot.Capture(state),
            SelectedSkillSupports: supports));
    }

    [Fact]
    public void DefaultCat_UsesMoveSpeedConversionAndShowsRows()
    {
        BuildState state = NewState();
        CalculatorComputationResult result = Compute(state, FlameSlash);
        WindStalkerCalculationResult cat = Assert.IsType<WindStalkerCalculationResult>(result.WindStalker);

        Assert.True(cat.IsActive);
        Assert.True(cat.IsAttackSkill);
        Assert.True(cat.MoveSpeedPercent >= 26);
        Assert.True(cat.MerryDamageBonusPercent > 0);
        Assert.True(cat.FinalDps > 0);
        Assert.Contains(result.StatResults[CalcAffixStatRow.MoveSpeed].Contributions,
            c => c.CustomLabel == "疾风追猎移速" && c.Value == 26);
        Assert.True(result.StatResults.ContainsKey(CalcAffixStatRow.WindStalkerFinalDps));
        Assert.True(result.StatResults.ContainsKey(CalcAffixStatRow.Multistrike));
        Assert.True(cat.StalkerLayers >= 3);
    }

    [Fact]
    public void Play_GrantsLevelTenSupport_AndAppliesAttackSpeed()
    {
        BuildState state = NewState("700012");
        CalculatorComputationResult result = Compute(state, FlameSlash);
        WindStalkerCalculationResult cat = result.WindStalker!;
        MultistrikeResult multi = result.Multistrike!;

        Assert.True(cat.IsAttackSkill);
        Assert.Equal(110, multi.ChancePercent, 6);
        Assert.Equal(27, multi.DamageIncrementPercent, 6);
        Assert.Equal(3, multi.MaxCount, 6);
        Assert.True(multi.AttackSpeedPercent > 20);
        Assert.True(multi.DamageMultiplier > 1);
    }

    [Fact]
    public void ArtificialMoonLv5_AddsMarkCritDamageToDps()
    {
        BuildState state = NewState("700012");
        HeroTraitSnapshot snapshot = HeroTraitSnapshot.Capture(state)! with { BaseTraitRank = 5 };
        CalculatorComputationResult result = Compute(state, FlameSlash, snapshot);
        WindStalkerCalculationResult cat = result.WindStalker!;

        Assert.True(cat.MarkCritDamageTakenPercent > 13 - 1e-6);
        Assert.Equal(13, cat.MarkCritDamageTakenPercent, 6);
        Assert.True(cat.MarkEvasionReductionPercent > 26 - 1e-6);
        Assert.True(cat.MarkDamageFactor > 1);
    }

    [Fact]
    public void Revival_HuntingInstinct_UsesUptimeCycle()
    {
        BuildState state = NewState("700012");
        MemoryRevivalAffixDefinition? definition = MemoryRevivalDatabase.Default.Find(WindStalkerTraitCalculator.NightSafariId);
        Assert.NotNull(definition);
        state.Memories.SetRevivalAffix(MemoryKind.Origin, definition);
        CalculatorComputationResult result = Compute(state, FlameSlash);
        MultistrikeResult multi = result.Multistrike!;
        WindStalkerCalculationResult cat = result.WindStalker!;

        Assert.True(multi.HuntingInstinctUptimePercent > 80 && multi.HuntingInstinctUptimePercent < 90);
        Assert.Equal(30.0 / 35.0 * 100, multi.HuntingInstinctUptimePercent, 6);
        Assert.Equal(multi.HuntingInstinctUptimePercent, cat.HuntingInstinctUptimePercent, 6);
        Assert.Contains(result.StatResults[CalcAffixStatRow.Multistrike].Contributions,
            c => c.CustomLabel == "狩猎本能覆盖率");
    }

    [Fact]
    public void CatPounce_ConvertsMoveSpeedToChanceAndExpectedFactor()
    {
        BuildState state = NewState("700032");
        CalculatorComputationResult result = Compute(state, ThunderSlash);
        WindStalkerCalculationResult cat = result.WindStalker!;

        Assert.True(cat.CatPounceChancePercent > 0);
        Assert.True(cat.CatPounceFactor >= 1);
        Assert.Contains(result.StatResults[CalcAffixStatRow.WindStalkerClaw].Contributions,
            c => c.CustomLabel == "猫猫俯冲");
    }

    [Fact]
    public void CatEyeRaisesStalkerCap_AndNonAttackSkillHasNoCatRows()
    {
        BuildState eyeState = NewState("700021");
        WindStalkerValues eye = WindStalkerTraitCalculator.Evaluate(HeroTraitSnapshot.Capture(eyeState));
        Assert.Equal(6, eye.StalkerLayers, 6);

        BuildState state = NewState("700012");
        CalculatorComputationResult result = Compute(state, ChromaticShot);
        WindStalkerCalculationResult cat = result.WindStalker!;
        Assert.False(cat.IsAttackSkill);
        Assert.False(result.StatResults.ContainsKey(CalcAffixStatRow.WindStalkerFinalDps));
    }
}
