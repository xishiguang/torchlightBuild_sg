using TorchlightBuild.Core;
using TorchlightBuild.Core.Heroes;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>药香师｜赛琪 特性数值、互斥选择与灵药技能效果加成分流测试。</summary>
public class SageTraitRulesTests
{
    private static BuildState CreateSageState(bool withElixirInSecondSlot = true, bool withDefaults = true)
    {
        Hero hero = HeroDatabase.Default.Find(SageTraitCalculator.HeroId)!;
        var state = new BuildState
        {
            Level = 90,
            SelectedHeroId = SageTraitCalculator.HeroId,
        };
        var selection = new HeroTraitSelection(hero, state.Level);
        if (withDefaults)
        {
            selection.SelectDefaults();
        }

        state.HeroTraits = selection;
        if (withElixirInSecondSlot)
        {
            state.Skills.SetSkill(false, SageTraitCalculator.SecondActiveSlotRow, "Life_Tonic");
        }

        return state;
    }

    private static SageTraitResult CalculateAtRank(BuildState state, int rank)
        => SageTraitCalculator.Calculate(state, _ => rank);

    [Fact]
    public void NonSageHero_ReturnsNotApplicable()
    {
        BuildState state = CreateSageState();
        state.SelectedHeroId = BuildState.DefaultHeroId;
        state.HeroTraits = new HeroTraitSelection(HeroDatabase.Default.Find(BuildState.DefaultHeroId)!, state.Level);

        SageTraitResult result = SageTraitCalculator.Calculate(state);

        Assert.False(result.IsSageHero);
        Assert.Empty(result.Lines);
    }

    [Fact]
    public void BaseTrait_RequiresElixirSkillInSecondActiveSlot()
    {
        BuildState locked = CreateSageState(withElixirInSecondSlot: false);
        SageTraitResult lockedResult = CalculateAtRank(locked, 5);
        Assert.False(lockedResult.BaseTraitActive);
        Assert.Contains("未配置灵药技能", lockedResult.StatusText);
        Assert.Contains(lockedResult.Lines, l => l.ValueText == "不生效");
        Assert.DoesNotContain(lockedResult.Lines, l => l.AffectedByElixirEffect);

        BuildState active = CreateSageState(withElixirInSecondSlot: true);
        SageTraitResult activeResult = CalculateAtRank(active, 5);
        Assert.True(activeResult.BaseTraitActive);
        Assert.Contains("已配置灵药技能", activeResult.StatusText);
        Assert.Contains(activeResult.Lines, l => l.Name == "锐叶草" && l.AffectedByElixirEffect);
        Assert.Contains(activeResult.Lines, l => l.Name == "韧苔" && l.AffectedByElixirEffect);
    }

    [Fact]
    public void Herbs_AreSingleChoice_AndMutuallyExclusiveWithinCategory()
    {
        BuildState state = CreateSageState();
        state.SageTraits.DamageHerb = SageDamageHerb.DiffuseSpore;
        state.SageTraits.DefenseHerb = SageDefenseHerb.GhostFlowerCore;

        SageTraitResult result = CalculateAtRank(state, 5);
        string[] damageHerbs = { "锐叶草", "双棘花", "弥散孢子" };
        string[] defenseHerbs = { "韧苔", "幽灵花蕊", "变色藤" };

        Assert.Contains(result.Lines, l => l.Name == "弥散孢子");
        Assert.Contains(result.Lines, l => l.Name == "幽灵花蕊");
        Assert.Single(result.Lines, l => damageHerbs.Contains(l.Name));
        Assert.Single(result.Lines, l => defenseHerbs.Contains(l.Name));
    }

    [Fact]
    public void ElixirBonus_AppliesToDamageAndDefenseHerbs_ButNotUtilityOrSpecialHerbs()
    {
        BuildState state = CreateSageState(withDefaults: false);
        HeroTraitSelection selection = state.HeroTraits!;
        selection.Select("1800011"); // 辛味通窍盐
        selection.Select("1800022"); // 野心家香氛（常驻 +30%）
        selection.Select("1800032"); // 复调甘草酊（特殊药材不受灵药技能效果影响）

        state.SageTraits.DamageHerb = SageDamageHerb.SharpLeaf;
        state.SageTraits.DefenseHerb = SageDefenseHerb.ToughMoss;
        state.SageTraits.UtilityHerb = SageUtilityHerb.PodShell;
        state.SageTraits.SpecialHerb = SageSpecialHerb.FairyTear;

        SageTraitResult result = CalculateAtRank(state, 5);

        // 人造月亮 +12% + 野心家香氛 Lv5 +30% = +42%
        Assert.Equal(42, result.ElixirEffectBonusPercent, 6);
        Assert.Contains(result.Lines, l => l.Name == "锐叶草" && l.ValueText == "+12% → +17.04%");
        Assert.Contains(result.Lines, l => l.Name == "韧苔" && l.ValueText == "-10% → -14.2%");
        Assert.Contains(result.Lines, l => l.Name == "荚果壳" && l.ValueText == "充能进度 +6" && !l.AffectedByElixirEffect);
        Assert.Contains(result.Lines, l => l.Name == "妖精的眼泪" && !l.AffectedByElixirEffect);
        Assert.Contains(result.Lines, l => l.TraitName == "野心家香氛" && l.ValueText.Contains("常驻视为"));
    }

    [Fact]
    public void SixtyLevelTraits_AreMutuallyExclusive()
    {
        BuildState state = CreateSageState(withDefaults: false);
        HeroTraitSelection selection = state.HeroTraits!;

        Assert.True(selection.Select("1800021")); // 长生不老药
        Assert.True(selection.Select("1800022")); // 野心家香氛替换同组
        Assert.False(selection.IsSelected("1800021"));
        Assert.True(selection.IsSelected("1800022"));

        SageTraitResult result = CalculateAtRank(state, 5);
        Assert.Contains(result.Lines, l => l.TraitName == "野心家香氛");
        Assert.DoesNotContain(result.Lines, l => l.TraitName == "长生不老药");
    }

    [Fact]
    public void ImmortalityDew_CapsElixirEffectBonusAtTierCap()
    {
        BuildState state = CreateSageState(withDefaults: false);
        state.HeroTraits!.Select("1800031"); // 不凋花蜜露
        state.LifeIncreasedPercent = 100;
        state.SageTraits.ExtraElixirEffectBonusPercent = 5;

        SageTraitResult result = CalculateAtRank(state, 5);

        // 100% × 180% = 180%，受 Lv5 上限 +70% 约束；另有人造月亮 +12% 与手动补充 +5%
        Assert.Equal(87, result.ElixirEffectBonusPercent, 6);
        Assert.Contains(result.Lines, l => l.TraitName == "不凋花蜜露" && l.ValueText.Contains("→ +70%"));
    }

    [Fact]
    public void PrepareBonus_HintMentionsExactlyOnePreparedSkill()
    {
        BuildState state = CreateSageState(withDefaults: false);
        state.HeroTraits!.Select("1800011");
        state.Skills.SetSkill(false, 0, "Bulls_Rage");   // 激发
        state.Skills.SetSkill(false, 3, "Timid");        // 诅咒

        SageTraitResult result = CalculateAtRank(state, 3);

        Assert.Equal(2, result.PreparableSkillCount);
        Assert.Contains(result.Lines, l => l.TraitName == "辛味通窍盐" && l.Note.Contains("同一时间仅 1 个"));
        Assert.Contains(result.Lines, l => l.ValueText.Contains("6 秒") && l.ValueText.Contains("260%"));
    }
}
