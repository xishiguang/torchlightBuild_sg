using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Memories;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

public class ZealotOfWarTraitTests
{
    private const string HeroId = "Zealot_of_War";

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

    private static Skill LightningShot => SkillDatabase.Default.Find("Lightning_Shot")!;
    private static Skill FlameSlash => SkillDatabase.Default.Find("Flame_Slash")!;

    private static AttackWeaponSnapshot Weapon()
        => new("主手", new[] { "100 - 100 物理伤害", "2 攻击速度", "500 暴击值" }, Array.Empty<WeaponAffixText>());

    private static BuildAffixList AddLines(BuildAffixList list, params string[] lines)
    {
        var extra = new BuildAffixGroup(
            "装备", "测试", "测试物品", string.Empty, "#FFFFFF",
            lines.Select((text, i) => new BuildAffixLine("前缀", $"T{i + 1}", "测试词缀", text, false)).ToArray());
        return list with { Groups = list.Groups.Append(extra).ToList() };
    }

    private static CalculatorComputationResult Compute(BuildState state, Skill skill, BuildAffixList? overrideList = null)
    {
        BuildAffixList list = overrideList ?? BuildAffixListBuilder.Build(state);
        return CalculatorComputation.Compute(new CalculatorComputationInput(
            list, state.Level, state.EnemyLevel, state.Strength, state.Intelligence, state.Dexterity,
            skill.Id, 0, skill, 20, Weapon(), HeroTraits: HeroTraitSnapshot.Capture(state),
            IsStationary: state.IsStationary));
    }

    private static IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> Stats(BuildState state, Skill skill)
    {
        BuildAffixList list = BuildAffixListBuilder.Build(state);
        return AffixStatCalculator.Calculate(state, list, skill, 20);
    }

    private static void SelectRevivalAffix(BuildState state, string affixId)
    {
        MemoryRevivalAffixDefinition? definition = MemoryRevivalDatabase.Default.Find(affixId);
        Assert.NotNull(definition);
        state.Memories.SetRevivalAffix(MemoryKind.Origin, definition);
    }

    [Fact]
    public void BaseTrait_HasTwelveCapacity_TwoProjectiles_AndExternalCounts()
    {
        BuildState state = NewState();
        BuildAffixList baseList = BuildAffixListBuilder.Build(state);
        ZealotOfWarValues values = ZealotOfWarTraitCalculator.Evaluate(HeroTraitSnapshot.Capture(state), baseList);

        Assert.True(values.IsActive);
        Assert.Equal(12, values.MagazineCapacity);
        Assert.Equal(20, values.BaseAmmoDamagePercent);
        Assert.True(values.HasHeat);
        Assert.True(values.HasStopWar);
        Assert.False(values.HasArtificialMoon);

        BuildAffixList list = AddLines(baseList, "+1 投射物数量", "+1 抛射投射物分裂数量");
        ZealotOfWarValues withCounts = ZealotOfWarTraitCalculator.Evaluate(HeroTraitSnapshot.Capture(state), list);
        Assert.Equal(18, withCounts.MagazineCapacity);
        Assert.Equal(1, withCounts.ExternalProjectileCount);
        Assert.Equal(1, withCounts.ExternalSplitCount);

        ZealotOfWarValues rank5 = ZealotOfWarTraitCalculator.Evaluate(
            HeroTraitSnapshot.Capture(state)! with { BaseTraitRank = 5 }, baseList);
        Assert.True(rank5.HasArtificialMoon);
        Assert.Equal(38, rank5.BaseAmmoDamagePercent);

        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats = Stats(state, LightningShot);
        Assert.Contains(stats[CalcAffixStatRow.ProjectileCount].Contributions,
            c => c.CustomLabel == "枪3基础投射物" && c.Value == 2);
    }

    [Fact]
    public void DefaultStopWar_UsesFullHeat_AndProducesRows()
    {
        BuildState state = NewState();
        CalculatorComputationResult result = Compute(state, LightningShot);
        ZealotOfWarCalculationResult zealot = Assert.IsType<ZealotOfWarCalculationResult>(result.Zealot);

        Assert.True(zealot.IsActive);
        Assert.True(zealot.IsProjectileSkill);
        Assert.True(zealot.HasStopWar);
        Assert.True(zealot.HasOverheat);
        Assert.Equal(100, zealot.FireUptimePercent, 6);
        Assert.Equal(12, zealot.EffectiveHeatStacks, 6);
        Assert.True(zealot.FinalDps > zealot.BaseDps);
        Assert.Equal(zealot.BaseDps * zealot.DamageMultiplier, zealot.FinalDps, 6);
        Assert.True(result.StatResults.ContainsKey(CalcAffixStatRow.ZealotFinalDps));
        Assert.Contains(result.StatResults[CalcAffixStatRow.ZealotHeat].Contributions,
            c => c.CustomLabel == "焚尽荣光");
        Assert.Contains(result.StatResults[CalcAffixStatRow.ZealotFinalDps].Contributions,
            c => c.CustomLabel == "枪3最终秒伤");
    }

    [Fact]
    public void ExtremeTemp_AutoCycle_EstimatesRedTemperatureUptimeAndEffectiveHeat()
    {
        BuildState state = NewState("620022");
        CalculatorComputationResult result = Compute(state, LightningShot);
        ZealotOfWarCalculationResult zealot = result.Zealot!;

        Assert.True(zealot.HasExtremeTemp);
        Assert.True(zealot.HasRedTemperature);
        Assert.False(zealot.HasOverheat);
        Assert.True(zealot.RedTemperatureUptimePercent > 0 && zealot.RedTemperatureUptimePercent < 100);
        Assert.Equal(16.8, zealot.CycleSeconds, 6);
        Assert.Equal(16.4286, zealot.EffectiveHeatStacks, 3);
        Assert.Equal(10.0 / 16.8 * 100, zealot.RedTemperatureUptimePercent, 6);
        Assert.True(zealot.DamageMultiplier > 1);
    }

    [Fact]
    public void EndlessWar_ParsesKnockbackDistanceFromAffixes()
    {
        BuildState state = NewState("620031");
        BuildAffixList list = AddLines(BuildAffixListBuilder.Build(state), "+100% 击退距离");
        CalculatorComputationResult result = Compute(state, LightningShot, list);
        ZealotOfWarCalculationResult zealot = result.Zealot!;
        ZealotOfWarValues values = ZealotOfWarTraitCalculator.Evaluate(HeroTraitSnapshot.Capture(state), list);

        Assert.True(zealot.HasEndlessWar);
        Assert.Equal(100, zealot.KnockbackDistancePercent, 6);
        Assert.Equal(100 * values.KnockbackDamagePerPercent, zealot.KnockbackDamagePercent, 6);
        Assert.Contains(result.StatResults[CalcAffixStatRow.ZealotKnockback].Contributions,
            c => c.CustomLabel == "狂战无止");
    }

    [Fact]
    public void EternalFlame_AppliesHeatAttackSpeed()
    {
        BuildState eternal = NewState("620032");
        BuildState baseline = NewState("620031");
        ZealotOfWarCalculationResult a = Compute(eternal, LightningShot).Zealot!;
        ZealotOfWarCalculationResult b = Compute(baseline, LightningShot).Zealot!;

        Assert.True(a.HasEternalFlame);
        Assert.Equal(0.4, a.HeatAttackSpeedPerStackPercent, 6);
        Assert.True(a.FinalDps > b.FinalDps);
    }

    [Fact]
    public void SelfBinding_Stationary_AddsBlockAndHeatEffect()
    {
        BuildState state = NewState("620021");
        SelectRevivalAffix(state, ZealotOfWarTraitCalculator.SelfBindingId);
        BuildAffixList list = BuildAffixListBuilder.Build(state);
        HeroTraitSnapshot movingSnapshot = HeroTraitSnapshot.Capture(state)!;

        BlockStats moving = BlockCalculator.Calculate(list, movingSnapshot, isStationary: false);
        Assert.Equal(0, moving.AttackBlockChancePercent, 6);
        Assert.Equal(0, moving.SpellBlockChancePercent, 6);
        Assert.Equal(60, moving.BlockRatioCapPercent, 6);
        CalculatorComputationResult movingResult = Compute(state, LightningShot, list);
        Assert.Equal(0, movingResult.Resistances.Items[0].Cap, 6);

        state.IsStationary = true;
        HeroTraitSnapshot stationarySnapshot = HeroTraitSnapshot.Capture(state)!;
        BlockStats stationary = BlockCalculator.Calculate(list, stationarySnapshot, isStationary: true);
        Assert.Equal(20, stationary.AttackBlockChancePercent, 6);
        Assert.Equal(20, stationary.SpellBlockChancePercent, 6);
        Assert.Equal(80, stationary.BlockRatioCapPercent, 6);
        Assert.Equal(30, stationary.BlockRatioPercent, 6);
        CalculatorComputationResult stationaryResult = Compute(state, LightningShot, list);
        Assert.Equal(60, stationaryResult.Resistances.Items[0].Cap, 6);
        Assert.Equal(20, stationaryResult.Block!.AttackBlockChancePercent, 6);

        ZealotOfWarValues values = ZealotOfWarTraitCalculator.Evaluate(HeroTraitSnapshot.Capture(state), list);
        Assert.True(values.HasRevival);
        Assert.Equal(30, values.RevivalHeatEffectBonusPercent, 6);
        Assert.True(values.IsStationary);
    }

    [Fact]
    public void Block_AffixesAndSurvivalRow_AreCalculated()
    {
        BuildState state = NewState();
        BuildAffixList list = AddLines(BuildAffixListBuilder.Build(state),
            "+20% 攻击格挡率", "+20% 法术格挡率", "+10% 格挡比例", "+20% 格挡比例上限");
        CalculatorComputationResult result = Compute(state, LightningShot, list);
        BlockStats block = result.Block!;

        Assert.Equal(20, block.AttackBlockChancePercent, 6);
        Assert.Equal(20, block.SpellBlockChancePercent, 6);
        Assert.Equal(40, block.BlockRatioPercent, 6);
        Assert.Equal(80, block.BlockRatioCapPercent, 6);
        Assert.Contains(result.StatResults[CalcAffixStatRow.Block].Contributions,
            c => c.CustomLabel == "攻击格挡率");
        Assert.True(result.StatResults.ContainsKey(CalcAffixStatRow.Block));
    }

    [Fact]
    public void NonProjectileSkill_DoesNotApplyZealotRows()
    {
        BuildState state = NewState();
        CalculatorComputationResult result = Compute(state, FlameSlash);
        ZealotOfWarCalculationResult zealot = Assert.IsType<ZealotOfWarCalculationResult>(result.Zealot);

        Assert.True(zealot.IsActive);
        Assert.False(zealot.IsProjectileSkill);
        Assert.Equal(1, zealot.DamageMultiplier);
        Assert.Empty(zealot.Rows);
        Assert.False(result.StatResults.ContainsKey(CalcAffixStatRow.ZealotFinalDps));
    }

    [Fact]
    public void ManualHeat_OverridesEffectiveHeatForConfigurationVariable()
    {
        BuildState state = NewState();
        state.UseManualHeat = true;
        state.ManualHeatStacks = 50;
        CalculatorComputationResult result = Compute(state, LightningShot);
        ZealotOfWarCalculationResult zealot = result.Zealot!;

        Assert.Equal(50, zealot.EffectiveHeatStacks, 6);
        Assert.Contains("手动", result.StatResults[CalcAffixStatRow.ZealotHeat].ValueText);
    }
}
