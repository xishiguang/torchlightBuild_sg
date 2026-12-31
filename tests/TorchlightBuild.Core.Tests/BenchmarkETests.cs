using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

public class BenchmarkETests
{
    private static BuildState Load()
    {
        var state = new BuildState();
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "全T2月1.json"));
        Assert.Empty(BuildDataTransfer.ImportJson(state, json).Warnings);
        return state;
    }

    private static DpsResult Compute(BuildState s)
    {
        var id = s.Skills.GetSkill(false, 0);
        Assert.Equal("Chromatic_Shot", id);
        var (weapon, offhand) = AttackWeaponSnapshot.CaptureDualWield(s.Equipment);
        var supports = Enumerable.Range(0, 5).Select(i =>
            (SkillDatabase.Default.Find(s.Skills.GetSupport(false, 0, i)!)!, s.Skills.GetSupportLevel(false, 0, i))).ToList();
        Assert.Equal("法术纠缠", supports[4].Item1.Name);
        var input = new CalculatorComputationInput(BuildAffixListBuilder.Build(s), s.Level, s.EnemyLevel,
            s.Strength, s.Intelligence, s.Dexterity, id, 0, SkillDatabase.Default.Find(id!),
            s.Skills.GetSkillLevel(false, 0), weapon, BlessingSnapshot.Capture(s),
            s.MonsterArmor, s.MonsterResistancePercent, SkillHitMode.AllProjectiles, supports,
            s.IsMonsterFrostbitten, HeroTraitSnapshot.Capture(s), s.IsDamageLuckyEnabled,
            s.IsDamageSuperLuckyEnabled, s.IsMonsterParalyzed, s.MonsterParalysisStacks,
            OffhandWeapon: offhand, IsNearEnemyCombat: s.IsNearEnemyCombat,
            HasActiveCurseSkill: Enumerable.Range(0, SkillLoadout.ActiveRowCount).Any(row =>
                s.Skills.GetSkill(false, row) is { } key && SkillDatabase.Default.Find(key)?.HasTag("诅咒") == true),
            ExcitementStacks: s.ExcitementStacks);
        return CalculatorComputation.Compute(input).Dps!;
    }

    [Fact]
    public void TemplateUsesSavedStacksAndAdditiveDamage()
    {
        var state = Load();
        Assert.False(state.AutoFocusStacks);
        Assert.Equal(5, state.FocusBlessingStacks);
        var result = Compute(state);
        var cold = Assert.Single(result.Elements, e => e.HasValue);
        Assert.Equal(BasicFlatElements.Cold, cold.Index);
        Assert.Equal(703969496.37, result.TotalDps, 2);
        Assert.Equal(829.5, result.GenericIncreasePercent, 6);
        Assert.Equal(226, cold.ElementBonusPercent, 6);
        Assert.Equal(1 + (226 + result.GenericIncreasePercent) / 100, cold.NormalFactor, 6);
        Assert.DoesNotContain(cold.ExtraContributions, c => c.Text.Contains("冰封") || c.Text.Contains("亢奋"));
        Assert.Contains(cold.ExtraContributions, c => c.Text.Contains("法术技能造成的元素伤害"));
        state.ExcitementStacks = 8;
        Assert.Equal(1.208, Compute(state).TotalDps / result.TotalDps, 6);
        state.ExcitementStacks = 0;
        state.AutoFocusStacks = true;
        Assert.True(Compute(state).TotalDps > result.TotalDps);
    }

    [Fact]
    public void DistanceSwitchesProjectileBonusesAndSpeed()
    {
        var state = Load();
        Assert.True(state.IsNearEnemyCombat);
        var near = Compute(state);
        state.IsNearEnemyCombat = false;
        var far = Compute(state);
        Assert.Equal(48 - 60, far.GenericIncreasePercent - near.GenericIncreasePercent, 6);
        Assert.Equal(1.08, far.Speed / near.Speed, 6);
    }

    [Fact]
    public void ConfigurationRoundTrips()
    {
        var state = Load();
        state.ExcitementStacks = 20;
        var copy = new BuildState();
        BuildDataTransfer.ImportJson(copy, BuildDataTransfer.Serialize(state));
        Assert.Equal(8, copy.ExcitementStacks);
        Assert.False(copy.AutoFocusStacks);
        Assert.Equal(5, copy.FocusBlessingStacks);
    }

    [Theory]
    [InlineData(71, true, false)]
    [InlineData(90, false, false)]
    [InlineData(90, true, true)]
    public void FrozenRequiresActiveHundredPoints(int bonus, bool active, bool frozen)
    {
        var lines = new[] { $"+{bonus} 冰结值上限", "对冰封的敌人额外 +10% 伤害" }
            .Select(t => new BuildAffixLine("词条", "", "", t, false)).ToList();
        var group = new BuildAffixGroup("装备", "", "", "", "#FFFFFF", lines);
        var list = new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, 2, 0);
        var stats = AffixStatCalculator.Calculate(list, 0, 0, 0, isFrostbitten: active);
        Assert.Equal(frozen, stats[CalcAffixStatRow.ExtraDamageBonus].Contributions.Any(c => c.Text.Contains("冰封")));
    }
}
