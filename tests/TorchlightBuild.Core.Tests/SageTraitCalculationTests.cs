using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>药香师特性接入核心计算引擎（核心输出 / 额外伤害 / 减伤 / 生存值）的端到端测试。</summary>
public class SageTraitCalculationTests
{
    private static BuildState CreateSageState(bool withElixirInSecondSlot = true)
    {
        Hero hero = HeroDatabase.Default.Find(SageTraitCalculator.HeroId)!;
        var state = new BuildState
        {
            Level = 90,
            SelectedHeroId = SageTraitCalculator.HeroId,
        };
        var selection = new HeroTraitSelection(hero, state.Level);
        state.HeroTraits = selection;
        if (withElixirInSecondSlot)
        {
            state.Skills.SetSkill(false, SageTraitCalculator.SecondActiveSlotRow, "Life_Tonic");
        }

        return state;
    }

    private static Dictionary<CalcAffixStatRow, List<StatAffixContribution>> Contributions(BuildState state)
        => SageTraitCalculator.BuildContributions(HeroTraitSnapshot.Capture(state)!);

    private static HeroTraitSnapshot SnapshotWithRanks(BuildState state, int rank)
    {
        HeroTraitSnapshot snapshot = HeroTraitSnapshot.Capture(state)!;
        return snapshot with
        {
            ActiveTraits = snapshot.ActiveTraits
                .Select(t => new ActiveHeroTrait(t.Trait, rank))
                .ToList(),
            BaseTraitRank = rank,
        };
    }

    [Fact]
    public void HeroTraitSnapshot_Capture_CarriesSageLoadout()
    {
        BuildState state = CreateSageState();
        state.SageTraits.DamageHerb = SageDamageHerb.DiffuseSpore;
        state.SageTraits.HasSummon = false;
        state.SageTraits.TemporaryResourcePercent = 15;
        state.SageTraits.MaxShield = 2000;

        HeroTraitSnapshot? snapshot = HeroTraitSnapshot.Capture(state);

        Assert.NotNull(snapshot);
        Assert.True(snapshot.IsSage);
        Assert.NotNull(snapshot.Sage);
        Assert.Equal(SageDamageHerb.DiffuseSpore, snapshot.Sage.DamageHerb);
        Assert.False(snapshot.Sage.HasSummon);
        Assert.Equal(15, snapshot.Sage.TemporaryResourcePercent);
        Assert.Equal(2000, snapshot.Sage.MaxShield);
        Assert.True(snapshot.Sage.SecondActiveSlotHasElixir);
    }

    [Fact]
    public void WithoutElixirInSecondActiveSlot_HerbContributionsAreAbsent()
    {
        BuildState state = CreateSageState(withElixirInSecondSlot: false);
        state.SageTraits.DamageHerb = SageDamageHerb.SharpLeaf;
        state.SageTraits.DefenseHerb = SageDefenseHerb.ToughMoss;

        Dictionary<CalcAffixStatRow, List<StatAffixContribution>> contributions = Contributions(state);

        Assert.False(contributions.ContainsKey(CalcAffixStatRow.CoreOutput));
        Assert.False(contributions.ContainsKey(CalcAffixStatRow.DamageReduction));
    }

    [Fact]
    public void SharpLeaf_And_ToughMoss_ApplyElixirEffectBonus_AndToughMossCap()
    {
        BuildState state = CreateSageState();
        state.HeroTraits!.Select("1800022"); // 野心家香氛 Lv5 常驻 +30% 灵药技能效果
        state.SageTraits.ExtraElixirEffectBonusPercent = 0;

        // 基础特性人造月亮（Lv5）+12% + 野心家香氛 +30% = +42%
        Dictionary<CalcAffixStatRow, List<StatAffixContribution>> contributions =
            SageTraitCalculator.BuildContributions(SnapshotWithRanks(state, 5));

        Assert.True(contributions.TryGetValue(CalcAffixStatRow.CoreOutput, out List<StatAffixContribution>? damage));
        StatAffixContribution sharp = Assert.Single(damage!);
        Assert.Equal("甘草前调 · 锐叶草", sharp.AffixName);
        Assert.Equal(StatAffixContributionKind.Extra, sharp.Kind);
        Assert.Equal(12 * 1.42, sharp.TotalValue, 6);

        Assert.True(contributions.TryGetValue(CalcAffixStatRow.DamageReduction, out List<StatAffixContribution>? reduction));
        StatAffixContribution moss = Assert.Single(reduction!);
        Assert.Equal("甘草前调 · 韧苔", moss.AffixName);
        Assert.Equal(StatAffixContributionKind.Reduction, moss.Kind);
        Assert.Equal(10 * 1.42, moss.TotalValue, 6);

        // 无召唤物时韧苔不进入减伤行
        state.SageTraits.HasSummon = false;
        Assert.False(SageTraitCalculator.BuildContributions(SnapshotWithRanks(state, 5))
            .ContainsKey(CalcAffixStatRow.DamageReduction));

        // 极端灵药加成下韧苔仍封顶 -60%
        state.SageTraits.HasSummon = true;
        state.SageTraits.ExtraElixirEffectBonusPercent = 1000;
        Assert.Equal(60, SageTraitCalculator.BuildContributions(SnapshotWithRanks(state, 5))
            [CalcAffixStatRow.DamageReduction][0].TotalValue, 6);
    }

    [Fact]
    public void Longevity_And_SpecialHerbs_EnterDamageRows_WithoutElixirEffectOnSpecialHerbs()
    {
        BuildState state = CreateSageState();
        state.HeroTraits!.Select("1800021"); // 长生不老药（60 级）
        state.HeroTraits!.Select("1800032"); // 复调甘草酊（75 级）
        state.SageTraits.SpecialHerb = SageSpecialHerb.FairyTear;
        state.SageTraits.TemporaryResourcePercent = 25;
        state.SageTraits.MaxShield = 4000;
        state.SageTraits.ExtraElixirEffectBonusPercent = 500; // 不影响特殊药材

        Dictionary<CalcAffixStatRow, List<StatAffixContribution>> contributions =
            SageTraitCalculator.BuildContributions(SnapshotWithRanks(state, 5));

        Assert.True(contributions.TryGetValue(CalcAffixStatRow.CoreOutput, out List<StatAffixContribution>? damage));
        // 长生不老药：25% / 5 = 5 档 × 每档 3% = 15%（上限 25%）
        Assert.Contains(damage!, c => c.AffixName == "长生不老药 · 临时资源增伤" && c.TotalValue == 15);
        // 妖精的眼泪：4000 / 400 = 10 × 1.8% = 18%（不受灵药技能效果影响）
        Assert.Contains(damage!, c => c.AffixName == "复调甘草酊 · 妖精的眼泪" && c.TotalValue == 18);

        state.SageTraits.SpecialHerb = SageSpecialHerb.DragonScale;
        Assert.Contains(SageTraitCalculator.BuildContributions(SnapshotWithRanks(state, 5))[CalcAffixStatRow.CoreOutput],
            c => c.AffixName == "复调甘草酊 · 雷龙的鳞片" && c.TotalValue == 20);
    }

    [Fact]
    public void CalculatorComputation_IncludesSageDamageAndReduction()
    {
        BuildState state = CreateSageState();
        state.SageTraits.DamageHerb = SageDamageHerb.SharpLeaf;
        state.SageTraits.DefenseHerb = SageDefenseHerb.ToughMoss;
        state.SageTraits.ExtraElixirEffectBonusPercent = 10;
        HeroTraitSnapshot snapshot = HeroTraitSnapshot.Capture(state)!;

        var input = new CalculatorComputationInput(
            BuildAffixListBuilder.Build(state),
            state.Level,
            state.EnemyLevel,
            state.Strength,
            state.Intelligence,
            state.Dexterity,
            SelectedSkillId: null,
            SelectedSkillRowIndex: -1,
            SelectedSkill: null,
            SelectedSkillLevel: 0,
            Weapon: null,
            HeroTraits: snapshot);

        CalculatorComputationResult result = CalculatorComputation.Compute(input);

        // 基础 Lv1（其他来源 +10%）：锐叶草 8% × 1.10 = 8.8%；韧苔 6% × 1.10 = 6.6%
        StatAffixContribution core = Assert.Single(
            result.StatResults[CalcAffixStatRow.CoreOutput].Contributions,
            c => c.AffixName == "甘草前调 · 锐叶草");
        Assert.Equal(8 * 1.10, core.TotalValue, 6);
        Assert.Contains(result.StatResults[CalcAffixStatRow.ExtraDamageBonus].Contributions,
            c => c.AffixName == "甘草前调 · 锐叶草");
        Assert.Contains(result.StatResults[CalcAffixStatRow.DamageReduction].Contributions,
            c => c.AffixName == "甘草前调 · 韧苔" && Math.Abs(c.TotalValue - 6 * 1.10) < 1e-6);
        Assert.Contains(result.SurvivalValue.ReductionContributions, c => c.AffixName == "甘草前调 · 韧苔");
        Assert.Equal(1 - 0.06 * 1.10, result.SurvivalValue.GeneralReductionFactor, 6);
    }

    [Fact]
    public void SageTraits_RoundTripThroughBuildDataTransfer_AndHeroIsRegisteredImplemented()
    {
        Assert.True(HeroImplementation.IsImplemented(SageTraitCalculator.HeroId));
        Assert.Equal(HeroImplementation.CompletedLabel,
            HeroImplementation.LabelFor(HeroDatabase.Default.Find(SageTraitCalculator.HeroId)!));

        BuildState state = CreateSageState();
        state.SageTraits.DamageHerb = SageDamageHerb.DiffuseSpore;
        state.SageTraits.DefenseHerb = SageDefenseHerb.GhostFlowerCore;
        state.SageTraits.UtilityHerb = SageUtilityHerb.GladiolusLeaf;
        state.SageTraits.SpecialHerb = SageSpecialHerb.DragonScale;
        state.SageTraits.ExtraElixirEffectBonusPercent = 25.5;
        state.SageTraits.MaxManaIncreasedPercent = 40;
        state.SageTraits.HasSummon = false;
        state.SageTraits.TemporaryResourcePercent = 30;
        state.SageTraits.MaxShield = 3600;

        string json = BuildDataTransfer.Serialize(state, "0.1.0");
        var target = new BuildState();
        BuildImportSummary summary = BuildDataTransfer.ImportJson(target, json);
        Assert.Empty(summary.Warnings);

        Assert.Equal(SageDamageHerb.DiffuseSpore, target.SageTraits.DamageHerb);
        Assert.Equal(SageDefenseHerb.GhostFlowerCore, target.SageTraits.DefenseHerb);
        Assert.Equal(SageUtilityHerb.GladiolusLeaf, target.SageTraits.UtilityHerb);
        Assert.Equal(SageSpecialHerb.DragonScale, target.SageTraits.SpecialHerb);
        Assert.Equal(25.5, target.SageTraits.ExtraElixirEffectBonusPercent, 6);
        Assert.Equal(40, target.SageTraits.MaxManaIncreasedPercent, 6);
        Assert.False(target.SageTraits.HasSummon);
        Assert.Equal(30, target.SageTraits.TemporaryResourcePercent, 6);
        Assert.Equal(3600, target.SageTraits.MaxShield, 6);
    }
}
