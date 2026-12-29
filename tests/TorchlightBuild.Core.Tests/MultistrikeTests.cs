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
        Assert.Equal(2.2 * 1.27 * 1.2, r.DamageMultiplier, 6);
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
    public void GrantedSupport_LevelTen_AndManualSameSupportIsIgnored()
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

        Assert.Equal(110, withoutManual.ChancePercent, 6);
        Assert.Equal(27, withoutManual.DamageIncrementPercent, 6);
        Assert.Equal(withoutManual.ChancePercent, withManual.ChancePercent, 6);
        Assert.Equal(withoutManual.DamageIncrementPercent, withManual.DamageIncrementPercent, 6);
    }
}
