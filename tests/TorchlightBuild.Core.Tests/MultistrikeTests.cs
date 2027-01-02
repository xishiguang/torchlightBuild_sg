using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

public class MultistrikeTests
{
    private static Skill Support => SkillDatabase.Default.Find("Multistrike")!;
    private static Skill FlameSlash => SkillDatabase.Default.Find("Flame_Slash")!;

    private static BuildAffixList ListWithLines(params string[] lines)
    {
        var group = new BuildAffixGroup("装备", "测试", "测试物品", string.Empty, "#FFFFFF",
            lines.Select((text, i) => new BuildAffixLine("前缀", $"T{i + 1}", "测试词缀", text, false)).ToArray());
        return BuildAffixList.Empty with { Groups = new[] { group } };
    }

    [Fact]
    public void Support_ChanceAndIncrement_ProduceExpectedMaxCountAndDamage()
    {
        MultistrikeResult r = MultistrikeCalculator.Calculate(
            BuildAffixList.Empty, FlameSlash, 20, new[] { (Support, 20) }, null);

        Assert.True(r.IsEligible);
        Assert.True(r.HasContinuousAttack);
        Assert.Equal(120, r.ChancePercent, 6);
        Assert.Equal(27, r.DamageIncrementPercent, 6);
        Assert.Equal(3, r.MaxCount, 6);
        Assert.Equal(2.2, r.AverageAttacksPerUse, 6);
        Assert.Equal(20, r.AttackSpeedPercent, 6);
        Assert.Equal(1.27, r.AverageCountFactor, 6);
        // 连续攻击 +20% 攻速是普通提高（注入「每秒攻击速度」行），不再作为频率乘区
        Assert.Equal(2.2 * 1.27, r.DamageMultiplier, 6);
    }

    [Fact]
    public void AffixInitialCountExtraIncrementAndAttackSpeed_AreApplied()
    {
        BuildAffixList list = ListWithLines(
            "+40% 连续攻击几率", "连续攻击伤害递增 (8–10)%", "连续攻击伤害额外递增 50%",
            "+1 初始连续攻击计数", "连续攻击时，-20% 攻击速度");
        MultistrikeResult r = MultistrikeCalculator.Calculate(list, FlameSlash, 20, Array.Empty<(Skill, int)>(), null);

        Assert.Equal(40, r.ChancePercent, 6);
        Assert.Equal(10, r.DamageIncrementPercent, 6);
        Assert.Equal(50, r.ExtraIncrementPercent, 6);
        Assert.Equal(15, r.EffectiveIncrementPercent, 6);
        Assert.Equal(2, r.InitialCount, 6);
        Assert.Equal(2, r.MaxCount, 6);
        Assert.Equal(1.4, r.AverageAttacksPerUse, 6);
        Assert.Equal(1.15, r.AverageCountFactor, 6);
        Assert.Equal(0, r.AttackSpeedPercent, 6);
        Assert.Equal(1.4 * 1.15, r.DamageMultiplier, 6);
    }

    [Fact]
    public void ContinuousAttackSpeed_IsInjectedAsNormalIncAttackSpeed_NotFrequencyMultiplier()
    {
        var weapon = new AttackWeaponSnapshot("测试武器", new[] { "100 - 100 物理伤害", "500 暴击值", "2 攻击速度" }, Array.Empty<WeaponAffixText>());
        CalculatorComputationResult Compute(IReadOnlyList<(Skill Support, int Level)> supports)
            => CalculatorComputation.Compute(new CalculatorComputationInput(
                BuildAffixList.Empty, 95, 95, 100, 100, 100, FlameSlash.Id, 0, FlameSlash, 20, weapon,
                SelectedSkillSupports: supports));

        CalculatorComputationResult baseline = Compute(Array.Empty<(Skill, int)>());
        CalculatorComputationResult boosted = Compute(new[] { (Support, 20) });

        Assert.NotNull(baseline.Dps);
        Assert.NotNull(boosted.Dps);
        Assert.NotNull(boosted.Multistrike);

        // 连续攻击 +20% 攻速以普通提高注入「每秒攻击速度」行，与攻击速度词缀同池加算
        StatAffixResult speedRow = boosted.StatResults[CalcAffixStatRow.AttackSpeed];
        Assert.Contains(speedRow.Contributions, c => c.AffixName == "连续攻击"
            && c.Kind == StatAffixContributionKind.Percent && Math.Abs(c.TotalValue - 20) < 1e-6);
        Assert.Equal(baseline.StatResults[CalcAffixStatRow.AttackSpeed].ResultValue * 1.2, speedRow.ResultValue, 6);
        Assert.Equal(20, boosted.StatResults[CalcAffixStatRow.AttackSpeedBonus].ResultValue, 6);

        // 连续攻击不提供频率倍率：每秒频率 = 攻速行速度本身
        Assert.Equal(boosted.Dps.Speed, boosted.Dps.FrequencyPerSecond, 6);
        Assert.Equal(baseline.Dps.HitDamage * boosted.Multistrike.DamageMultiplier, boosted.Dps.HitDamage, 4);
        Assert.Equal(boosted.Dps.HitDamage * boosted.Dps.FrequencyPerSecond, boosted.Dps.TotalDps, 4);
    }

    [Fact]
    public void GrantedSupport_LevelTen_StillWorks_AndManualHigherLevelWins()
    {
        var state = new BuildState { SelectedHeroId = "Wind_Stalker", Level = 90 };
        Hero hero = HeroDatabase.Default.Find("Wind_Stalker")!;
        var selection = new HeroTraitSelection(hero, state.Level, state.IsMemoryCarried);
        selection.SelectDefaults();
        Assert.True(selection.Select("700012")); // 嬉戏
        state.HeroTraits = selection;
        HeroTraitSnapshot snapshot = HeroTraitSnapshot.Capture(state)!;
        BuildAffixList list = BuildAffixListBuilder.Build(state);

        IReadOnlyList<GrantedSupport> granted = GrantedSupportResolver.ResolveFromHeroTraits(snapshot);
        Assert.Contains(granted, g => g.Support.Id == "Multistrike" && g.Level == 10);

        MultistrikeResult withoutManual = MultistrikeCalculator.Calculate(
            list, FlameSlash, 20, Array.Empty<(Skill, int)>(), snapshot);
        MultistrikeResult withManual = MultistrikeCalculator.Calculate(
            list, FlameSlash, 20, new[] { (Support, 20) }, snapshot);

        // 猫1 嬉戏授予的 10 级连续攻击辅助仍生效（无手动辅助时 +10% 几率，Lv10 文本）
        Assert.Equal(110, withoutManual.ChancePercent, 6);
        Assert.Equal(27, withoutManual.DamageIncrementPercent, 6);
        // A9（R11 / T-12 口径）：同名辅助取等级高者 —— 技能页手动 Lv20 高于授予 Lv10 → 采用 20 级（+20% 几率 = 120%），
        // 不再沿用旧规则「手动同名一律无效」；同名不会重复叠加。
        Assert.Equal(120, withManual.ChancePercent, 6);
        Assert.Equal(withManual.ChancePercent, withoutManual.ChancePercent + (120 - 110), 6);
    }
}
