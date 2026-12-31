using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Memories;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

public class LethalFlashTraitTests
{
    private const string HeroId = "Lethal_Flash";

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

    private static Skill LightningShot => SkillDatabase.Default.Find("Lightning_Shot")!;
    private static Skill RainOfArrows => SkillDatabase.Default.Find("Rain_of_Arrows")!;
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

    private static BuildAffixList WithLine(BuildAffixList list, string text)
    {
        var extra = new BuildAffixGroup(
            "装备", "测试", "测试物品", string.Empty, "#FFFFFF",
            new[] { new BuildAffixLine("前缀", "T1", "测试词缀", text, false) });
        return list with { Groups = list.Groups.Append(extra).ToList() };
    }

    [Fact]
    public void BaseTrait_HasTwelveMagazine_TwoProjectiles_AndRanks()
    {
        BuildState state = NewState();
        HeroTraitSnapshot snapshot = HeroTraitSnapshot.Capture(state)!;
        LethalFlashValues rank1 = LethalFlashTraitCalculator.Evaluate(snapshot);

        Assert.True(rank1.IsActive);
        Assert.Equal(12, rank1.MagazineCapacity);
        Assert.Equal(50, rank1.BaseAmmoDamagePercent);
        Assert.Equal(2, rank1.BaseProjectileCountBonus);
        Assert.False(rank1.HasArtificialMoon);
        Assert.Equal(0, rank1.ScatteringExtraProjectileCount);

        LethalFlashValues rank5 = LethalFlashTraitCalculator.Evaluate(snapshot with { BaseTraitRank = 5 });
        Assert.Equal(82, rank5.BaseAmmoDamagePercent);
        Assert.True(rank5.HasArtificialMoon);
        Assert.Equal(2, rank5.ScatteringExtraProjectileCount);
        Assert.Equal(7.4, rank5.ScatteringExtraDamagePercent);

        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats = Stats(state, LightningShot);
        Assert.Contains(stats[CalcAffixStatRow.ProjectileCount].Contributions,
            c => c.CustomLabel == "枪2基础投射物" && c.Value == 2);
        Assert.True(stats[CalcAffixStatRow.ProjectileCount].ActualValue >= 3);
    }

    [Fact]
    public void DefaultTraits_ComputeFinalDps_ReloadCycle_AndRows()
    {
        BuildState state = NewState();
        CalculatorComputationResult result = Compute(state, LightningShot);
        LethalFlashCalculationResult flash = Assert.IsType<LethalFlashCalculationResult>(result.LethalFlash);

        Assert.True(flash.IsActive);
        Assert.True(flash.IsProjectileSkill);
        Assert.True(flash.BaseDps > 0);
        Assert.True(flash.FinalDps > flash.BaseDps);
        Assert.Equal(flash.BaseDps * flash.DamageMultiplier, flash.FinalDps, 6);
        Assert.Equal(12, flash.MagazineCapacity);
        Assert.Equal(2, flash.ReloadCount);
        Assert.True(flash.ReloadTimeSeconds > 0);
        Assert.True(flash.OuroborosFactor > 1);
        Assert.True(flash.FireUptimePercent >= 0 && flash.FireUptimePercent <= 100);

        Assert.True(result.StatResults.ContainsKey(CalcAffixStatRow.LethalFlashFinalDps));
        Assert.True(result.StatResults.ContainsKey(CalcAffixStatRow.LethalFlashDamageMultiplier));
        Assert.True(result.StatResults.ContainsKey(CalcAffixStatRow.LethalFlashReloadTime));
        Assert.True(result.StatResults.ContainsKey(CalcAffixStatRow.LethalFlashReloadCount));
        Assert.True(result.StatResults.ContainsKey(CalcAffixStatRow.LethalFlashFireUptime));
        Assert.True(result.StatResults.ContainsKey(CalcAffixStatRow.LethalFlashProjectileSpeed));
        Assert.True(result.StatResults.ContainsKey(CalcAffixStatRow.LethalFlashDefense));
        Assert.True(result.StatResults.ContainsKey(CalcAffixStatRow.LethalFlashRevival));
        Assert.Contains(result.StatResults[CalcAffixStatRow.LethalFlashDamageMultiplier].Contributions,
            c => c.CustomLabel == "基础弹药增伤" && c.Value == 50);
        Assert.Contains(result.StatResults[CalcAffixStatRow.LethalFlashDamageMultiplier].Contributions,
            c => c.CustomLabel == "衔尾恶蛇");
    }

    [Fact]
    public void Ouroboros_ReturnsForSecondHit_AndAppliesPenalty()
    {
        BuildState state = NewState("610011");
        LethalFlashValues values = LethalFlashTraitCalculator.Evaluate(HeroTraitSnapshot.Capture(state));
        CalculatorComputationResult result = Compute(state, LightningShot);
        LethalFlashCalculationResult flash = result.LethalFlash!;

        Assert.True(values.HasOuroboros);
        Assert.Equal(75, values.OuroborosReturnDistancePercent);
        Assert.Equal(2.0 * (1 - values.OuroborosDamagePenaltyPercent / 100.0), flash.OuroborosFactor, 6);
        Assert.True(flash.OuroborosFactor > 1);
        Assert.Contains(result.StatResults[CalcAffixStatRow.LethalFlashDamageMultiplier].Contributions,
            c => c.CustomLabel == "衔尾恶蛇");
    }

    [Fact]
    public void DesperateClose_AppliesOnlyToRangedAttackHorizontalProjectile()
    {
        BuildState state = NewState("610012");
        CalculatorComputationResult horizontal = Compute(state, LightningShot);
        CalculatorComputationResult fall = Compute(state, RainOfArrows);

        Assert.True(horizontal.LethalFlash!.DesperateCloseApplies);
        Assert.True(horizontal.LethalFlash.DesperateCloseDamagePercent > 0);
        Assert.False(fall.LethalFlash!.DesperateCloseApplies);
        Assert.Equal(0, fall.LethalFlash.DesperateCloseDamagePercent);
    }

    [Fact]
    public void ShadowMagazine_UsesProjectileSpeedForReloadSpeedAndReloadCount()
    {
        BuildState state = NewState("610021");
        BuildAffixList baseList = BuildAffixListBuilder.Build(state);
        BuildAffixList list = WithLine(baseList, "+70% 投射物速度");
        double speed = AffixStatCalculator.CalculateProjectileSpeedPercent(list);
        Assert.Equal(70, speed, 6);

        CalculatorComputationResult result = CalculatorComputation.Compute(new CalculatorComputationInput(
            list, state.Level, state.EnemyLevel, state.Strength, state.Intelligence, state.Dexterity,
            LightningShot.Id, 0, LightningShot, 20, Weapon(), HeroTraits: HeroTraitSnapshot.Capture(state)));
        LethalFlashCalculationResult flash = result.LethalFlash!;
        LethalFlashValues values = LethalFlashTraitCalculator.Evaluate(HeroTraitSnapshot.Capture(state));

        Assert.True(values.HasShadowMagazine);
        Assert.Equal(70, flash.ProjectileSpeedPercent, 6);
        Assert.Equal(3, flash.ReloadCount);
        Assert.Equal(175, flash.ReloadSpeedPercent, 6);
        Assert.Equal(0.6 / 2.75, flash.ReloadTimeSeconds, 6);
    }

    [Fact]
    public void BornOfShadow_UsesDeflectionForDamageOrNoDeflectionForMitigation()
    {
        BuildState withDeflection = NewState("610032");
        withDeflection.DeflectionStacks = 4;
        withDeflection.FortitudeStacks = 3;
        CalculatorComputationResult withResult = Compute(withDeflection, LightningShot);
        LethalFlashCalculationResult withFlash = withResult.LethalFlash!;
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> withStats = Stats(withDeflection, LightningShot);

        Assert.True(withFlash.HasDeflection);
        Assert.True(withFlash.BornOfShadowProjectileDamagePercent > 0);
        Assert.Equal(0, withFlash.BornOfShadowNoDeflectionDamageReductionPercent);
        Assert.Equal(24, withFlash.DeflectionDamageReductionPercent, 6);
        Assert.Equal(15, withFlash.FortitudeDamageReductionPercent, 6);
        // 配置项「角色状态」偏斜 / 强硬现统一并入「击中减伤」行（StatusHitReduction，封顶 90%），不再进通用「减伤」行
        Assert.Contains(withStats[CalcAffixStatRow.HitDamageReduction].Contributions,
            c => c.CustomLabel == "偏斜减伤" && c.Value == 24);
        Assert.Contains(withStats[CalcAffixStatRow.HitDamageReduction].Contributions,
            c => c.CustomLabel == "强硬减伤" && c.Value == 15);
        Assert.DoesNotContain(withStats[CalcAffixStatRow.DamageReduction].Contributions,
            c => c.CustomLabel == "偏斜减伤" || c.CustomLabel == "强硬减伤" || c.CustomLabel == "向影而生减伤");

        BuildState noDeflection = NewState("610032");
        CalculatorComputationResult noResult = Compute(noDeflection, LightningShot);
        LethalFlashCalculationResult noFlash = noResult.LethalFlash!;
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> noStats = Stats(noDeflection, LightningShot);
        Assert.False(noFlash.HasDeflection);
        Assert.Equal(0, noFlash.BornOfShadowProjectileDamagePercent);
        Assert.True(noFlash.BornOfShadowNoDeflectionDamageReductionPercent > 0);
        Assert.Contains(noStats[CalcAffixStatRow.DamageReduction].Contributions,
            c => c.CustomLabel == "向影而生减伤");
    }

    [Fact]
    public void SilentBounce_AddsProjectileDamageAndBounceCount()
    {
        BuildState state = NewState("610031");
        LethalFlashValues values = LethalFlashTraitCalculator.Evaluate(HeroTraitSnapshot.Capture(state));
        CalculatorComputationResult result = Compute(state, LightningShot);

        Assert.True(values.HasSilentBounce);
        Assert.Equal(1, values.SilentBounceExtraBounceCount);
        Assert.True(values.SilentBounceDamagePercent >= 28);
        Assert.True(result.LethalFlash!.DamageMultiplier > 1);
    }

    [Fact]
    public void HiddenNight_AddsDeflectionCap_AndProjectileDamageWhenDeflected()
    {
        BuildState state = NewState("610032");
        SelectRevivalAffix(state, LethalFlashTraitCalculator.HiddenNightId);
        state.DeflectionStacks = 1;
        LethalFlashValues values = LethalFlashTraitCalculator.Evaluate(HeroTraitSnapshot.Capture(state));
        CalculatorComputationResult result = Compute(state, LightningShot);

        Assert.True(values.HasHiddenNight);
        Assert.Equal(6, values.DeflectionMaxStacks);
        Assert.Equal(20, values.HiddenNightProjectileDamagePercent);
        Assert.Equal(20, result.LethalFlash!.HiddenNightProjectileDamagePercent);
        Assert.Equal(6, result.LethalFlash.DeflectionMaxStacks);
        Assert.Contains(result.StatResults[CalcAffixStatRow.LethalFlashRevival].Contributions,
            c => c.CustomLabel == "潜入夜色");
    }

    [Fact]
    public void NonProjectileSkill_DoesNotApplyLethalRows()
    {
        BuildState state = NewState();
        CalculatorComputationResult result = Compute(state, FlameSlash);
        LethalFlashCalculationResult flash = Assert.IsType<LethalFlashCalculationResult>(result.LethalFlash);

        Assert.True(flash.IsActive);
        Assert.False(flash.IsProjectileSkill);
        Assert.Equal(1, flash.DamageMultiplier);
        Assert.Empty(flash.Rows);
        Assert.False(result.StatResults.ContainsKey(CalcAffixStatRow.LethalFlashFinalDps));
    }

    [Fact]
    public void ArtificialMoonLevel5_AddsScatteringProjectileCountContribution()
    {
        BuildState state = NewState();
        HeroTraitSnapshot snapshot = HeroTraitSnapshot.Capture(state)! with { BaseTraitRank = 5 };
        Dictionary<CalcAffixStatRow, List<StatAffixContribution>> contributions =
            LethalFlashTraitCalculator.BuildContributions(snapshot);
        List<StatAffixContribution> projectiles = contributions[CalcAffixStatRow.ProjectileCount];

        Assert.Contains(projectiles, c => c.CustomLabel == "枪2基础投射物" && c.Value == 2);
        Assert.Contains(projectiles, c => c.CustomLabel == "人造月亮散射" && c.Value == 2);
    }
}
