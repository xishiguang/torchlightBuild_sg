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
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "法系纠缠（T2）.json"));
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
            ExcitementStacks: s.ExcitementStacks,
            // 2027-01-01 技能模式口径：模板主技能带「法术纠缠」辅助，按新口径以技能模式「纠缠」结算（辅助不再自动视为纠缠）
            SpellSkillMode: SpellSkillMode.Tangle);
        return CalculatorComputation.Compute(input).Dps!;
    }

    [Fact]
    public void TemplateUsesSavedStacksAndAdditiveDamage()
    {
        var state = Load();
        Assert.True(state.AutoFocusStacks);
        Assert.Equal(9, state.FocusBlessingStacks);
        var result = Compute(state);
        var cold = Assert.Single(result.Elements, e => e.HasValue);
        Assert.Equal(BasicFlatElements.Cold, cold.Index);
        // 2027-01-01：契灵改为 1~6 级，模板 3 只契灵按 6 级取累计外环属性（含铁铸雄狮 6 级「+14% 投射物速度」）
        // 2027-01-01：契灵词缀中状态层数按最大层数结算（星捕手移动/施法速度、织梦者抗性穿透等取满层）
        Assert.Equal(2775903828.73, result.TotalDps, 2);
        Assert.Equal(829.5, result.GenericIncreasePercent, 6);
        Assert.Equal(226, cold.ElementBonusPercent, 6);
        Assert.Equal(1 + (226 + result.GenericIncreasePercent) / 100, cold.NormalFactor, 6);
        Assert.DoesNotContain(cold.ExtraContributions, c => c.Text.Contains("冰封"));
        // 5 层亢奋：每层额外 2.6% 法术伤害 → 5 × 2.6% = 13%（独立额外乘区）
        Assert.Contains(cold.ExtraContributions, c => c.Text.Contains("亢奋") && Math.Abs(c.Value - 13) < 1e-9);
        Assert.Contains(cold.ExtraContributions, c => c.Text.Contains("法术技能造成的元素伤害"));
        state.ExcitementStacks = 8;
        Assert.Equal(1.208 / 1.13, Compute(state).TotalDps / result.TotalDps, 6);
        state.ExcitementStacks = 0;
        var zeroExcitement = Compute(state);
        Assert.Equal(2456552060.83, zeroExcitement.TotalDps, 2);
        state.ExcitementStacks = 5;
        state.AutoFocusStacks = false;
        state.FocusBlessingStacks = 5;
        var manualFocus = Compute(state);
        state.AutoFocusStacks = true;
        Assert.True(Compute(state).TotalDps > manualFocus.TotalDps);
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
        Assert.True(copy.AutoFocusStacks);
        Assert.Equal(9, copy.FocusBlessingStacks);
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
