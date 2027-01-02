using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 枪1 特殊弹药加入计算的期望模型（用户 2027-01-02 六条口径及两条纠正）：
/// 6 发弹匣 / 每次装填 1 颗 / 装填间隔 ≤ 攻击间隔可连续攻击 / 魔术射击 1 帧装填 / 顺序循环 / 消耗特殊弹药才生效 / 期望值。
/// </summary>
public class RangerSpecialAmmoModelTests
{
    private const string HeroId = "Ranger_of_Glory";
    private static readonly SkillDatabase Db = SkillDatabase.Default;
    private static Skill SplitShot => Db.Find("Split_Shot")!;

    private static HeroTraitSnapshot Snapshot(params string[] traitIds)
    {
        var state = new BuildState { SelectedHeroId = HeroId, Level = 90 };
        Hero hero = HeroDatabase.Default.Find(HeroId)!;
        var selection = new HeroTraitSelection(hero, state.Level, state.IsMemoryCarried);
        selection.SelectDefaults();
        foreach (string id in traitIds)
        {
            Assert.True(selection.Select(id));
        }

        state.HeroTraits = selection;
        return HeroTraitSnapshot.Capture(state)!;
    }

    private static RangerSpecialAmmoSupportSnapshot?[] Supports(params string?[] ids)
    {
        var result = new RangerSpecialAmmoSupportSnapshot?[RangerSpecialAmmoSupportRules.TotalSlotCount];
        for (int i = 0; i < Math.Min(ids.Length, result.Length); i++)
        {
            result[i] = ids[i] is { } id
                ? new RangerSpecialAmmoSupportSnapshot(id, SkillLoadout.DefaultLevelFor(Db.Find(id)!))
                : null;
        }

        return result;
    }

    [Fact]
    public void ReloadInterval_And_ContinuousAttack_Use_LessThanOrEqual_And_OneAmmoPerReload()
    {
        HeroTraitSnapshot traits = Snapshot();
        // 0% 攻速：整匣 0.6 秒 / 6 颗 = 每颗 0.1 秒
        RangerSpecialAmmoModel slow = RangerSpecialAmmoModel.Evaluate(traits, null, SplitShot, speed: 5, speedBonusFraction: 0);
        Assert.Equal(RangerOfGloryTraitCalculator.MagazineCapacity, 6);
        Assert.Equal(0.1, slow.ReloadIntervalOutsideSeconds, 9);
        Assert.Equal(0.2, slow.AttackIntervalSeconds, 9);
        Assert.True(slow.ContinuousOutside);
        Assert.Equal(1.0, slow.FireFractionOutside, 9);

        // 临界：装填间隔 == 攻击间隔（0.1 秒 = 10 次/秒），按用户纠正「小于等于」应可连续攻击
        RangerSpecialAmmoModel equal = RangerSpecialAmmoModel.Evaluate(traits, null, SplitShot, speed: 10, speedBonusFraction: 0);
        Assert.Equal(0.1, equal.AttackIntervalSeconds, 9);
        Assert.True(equal.ContinuousOutside);
        Assert.Equal(1.0, equal.FireFractionOutside, 9);

        // 装填间隔 > 攻击间隔：弹匣打空 6 发后需等待 6 × 0.1 秒整匣装填完成
        RangerSpecialAmmoModel fast = RangerSpecialAmmoModel.Evaluate(traits, null, SplitShot, speed: 20, speedBonusFraction: 0);
        Assert.False(fast.ContinuousOutside);
        Assert.Equal(0.05, fast.AttackIntervalSeconds, 9);
        Assert.Equal(0.05 / (0.05 + 0.1), fast.FireFractionOutside, 9);

        // 攻速加成 150% 作用于装填速度：100% 攻速 → 每颗 0.1 / 2.5 = 0.04 秒
        RangerSpecialAmmoModel haste = RangerSpecialAmmoModel.Evaluate(traits, null, SplitShot, speed: 20, speedBonusFraction: 1.0);
        Assert.Equal(0.04, haste.ReloadIntervalOutsideSeconds, 9);
        Assert.True(haste.ContinuousOutside);
    }

    [Fact]
    public void MagicShot_ReloadInterval_IsOneFrame_And_ConsumesThreeAmmo()
    {
        HeroTraitSnapshot traits = Snapshot("600022");
        // 魔术射击每颗 1/30 秒、每发消耗 3 颗 → 临界攻击间隔 3/30 = 0.1 秒（攻速 10）
        RangerSpecialAmmoModel below = RangerSpecialAmmoModel.Evaluate(traits, null, SplitShot, speed: 10, speedBonusFraction: 0);
        Assert.Equal(1.0 / 30.0, below.ReloadIntervalInsideSeconds, 9);
        Assert.Equal(3, below.AmmoPerShotInside);
        Assert.True(below.ContinuousInside);
        Assert.Equal(1.0, below.FireFractionInside, 9);

        RangerSpecialAmmoModel above = RangerSpecialAmmoModel.Evaluate(traits, null, SplitShot, speed: 20, speedBonusFraction: 0);
        Assert.False(above.ContinuousInside);
        // 6 发弹匣 / 每发 3 颗 = 2 发后打空，等待整匣 6/30 = 0.2 秒
        Assert.Equal((2.0 / 20.0) / (2.0 / 20.0 + 0.2), above.FireFractionInside, 9);
    }

    [Fact]
    public void SequentialLoading_CyclesConfiguredSlots_And_MatchGatesSupportBonus()
    {
        HeroTraitSnapshot traits = Snapshot("600022", "600032");
        string slot0 = "Multiple_Projectiles";
        string slot1 = RangerSpecialAmmoSupportRules.CandidatesFor(0, Db)
            .First(s => s.Id != slot0 && SkillSupportRules.CanSupport(SplitShot, s)).Id;
        string slot2 = RangerSpecialAmmoSupportRules.CandidatesFor(2, Db)
            .First(s => s.IsSpecialSupport && SkillSupportRules.CanSupport(SplitShot, s)).Id;
        IReadOnlyList<RangerSpecialAmmoSupportSnapshot?> ammo = Supports(slot0, slot1, slot2);

        RangerSpecialAmmoModel model = RangerSpecialAmmoModel.Evaluate(traits, ammo, SplitShot, speed: 5, speedBonusFraction: 0);
        Assert.Equal(3, model.SlotExpectations.Count);
        Assert.Equal(new[] { 0, 1, 2 }, model.SlotExpectations.Select(s => s.SlotIndex).ToArray());
        Assert.All(model.SlotExpectations, slot =>
        {
            Assert.Equal(model.SpecialChance / 3, slot.PerAmmoProbability, 9);
            Assert.True(slot.MatchesSkill);
            Assert.Equal(slot.PerAmmoProbability * (model.ExpectedSpecialAmmoPerAttack / model.SpecialChance), slot.ExpectedActivationsPerAttack, 9);
            Assert.Equal(slot.ExpectedActivationsPerAttack, slot.EffectiveCoverage, 9);
        });

        // 不匹配当前技能的辅助仍在循环内（照常吃「消耗特殊弹药」特性加成），但不提供辅助加成
        string unmatched = RangerSpecialAmmoSupportRules.CandidatesFor(2, Db)
            .First(s => !SkillSupportRules.CanSupport(SplitShot, s)).Id;
        RangerSpecialAmmoModel unmatchedModel = RangerSpecialAmmoModel.Evaluate(traits, Supports(null, null, unmatched), SplitShot, 5, 0);
        Assert.Single(unmatchedModel.SlotExpectations);
        Assert.False(unmatchedModel.SlotExpectations[0].MatchesSkill);
        Assert.Empty(unmatchedModel.ToEffectiveSupports());
    }

    [Fact]
    public void ToEffectiveSupports_SplitsCoverageAboveOne_ForMultipleAmmoPerAttack()
    {
        HeroTraitSnapshot traits = Snapshot("600022");
        string slot0 = "Multiple_Projectiles";
        IReadOnlyList<RangerSpecialAmmoSupportSnapshot?> ammo = Supports(slot0);

        // 100% 特殊弹药几率（快照覆盖 base 5 + 45 级，此处用 100% 装填几率的豪爽场景通过期望概率 0.5 验证魔术射击 3 枚）
        RangerSpecialAmmoModel model = RangerSpecialAmmoModel.Evaluate(traits, ammo, SplitShot, speed: 5, speedBonusFraction: 0);
        // 覆盖率 = 每颗命中概率 × 每发期望消耗弹药数（普通 1 枚 / 魔术射击 3 枚加权）
        IReadOnlyList<EffectiveSupport> entries = model.ToEffectiveSupports();
        Assert.Single(entries);
        Assert.Equal(model.SlotExpectations[0].EffectiveCoverage, entries[0].EffectiveCoverage, 9);
        Assert.Equal("特殊弹药", entries[0].SourceBadge);

        // 构造覆盖率 > 1：特殊几率 100% + 魔术射击 100% + 3 枚 → 期望 3 次生效，拆成 3 条覆盖率 1 的条目
        RangerSpecialAmmoModel high = model with
        {
            SpecialChance = 1.0,
            OutsideAttackFraction = 0,
            InsideAttackFraction = 1,
            ExpectedSpecialAmmoPerAttack = 3.0,
            SlotExpectations = new[]
            {
                new RangerSpecialAmmoSlotExpectation(0, "特殊弹药槽 1", Db.Find(slot0), 20, 0, null, true, 1.0, 3.0),
            },
        };
        IReadOnlyList<EffectiveSupport> highEntries = high.ToEffectiveSupports();
        Assert.Equal(3, highEntries.Count);
        Assert.All(highEntries, e => Assert.Equal(1.0, e.EffectiveCoverage, 9));
    }

    [Fact]
    public void CalculatorComputation_IncludesSpecialAmmoSupports_InMainDps_AndRangerRows()
    {
        var state = new BuildState { SelectedHeroId = HeroId, Level = 90 };
        Hero hero = HeroDatabase.Default.Find(HeroId)!;
        var selection = new HeroTraitSelection(hero, state.Level, state.IsMemoryCarried);
        selection.SelectDefaults();
        state.HeroTraits = selection;
        state.Skills.SetRangerAmmoSupport(0, "Multiple_Projectiles");
        Assert.Equal("Multiple_Projectiles", state.Skills.GetRangerAmmoSupport(0));

        CalculatorComputationResult baseline = CalculatorComputation.Compute(new CalculatorComputationInput(
            BuildAffixListBuilder.Build(state), state.Level, state.EnemyLevel,
            state.Strength, state.Intelligence, state.Dexterity,
            SplitShot.Id, 0, SplitShot, 20,
            new AttackWeaponSnapshot("主手", new[] { "100 - 100 物理伤害", "2 攻击速度", "500 暴击值" }, Array.Empty<WeaponAffixText>()),
            HeroTraits: HeroTraitSnapshot.Capture(state)));

        CalculatorComputationResult withAmmo = CalculatorComputation.Compute(new CalculatorComputationInput(
            BuildAffixListBuilder.Build(state), state.Level, state.EnemyLevel,
            state.Strength, state.Intelligence, state.Dexterity,
            SplitShot.Id, 0, SplitShot, 20,
            new AttackWeaponSnapshot("主手", new[] { "100 - 100 物理伤害", "2 攻击速度", "500 暴击值" }, Array.Empty<WeaponAffixText>()),
            HeroTraits: HeroTraitSnapshot.Capture(state),
            RangerAmmoSupports: RangerSpecialAmmoSupportSnapshot.Capture(state.Skills)));

        Assert.True(withAmmo.Dps!.TotalDps > baseline.Dps!.TotalDps);
        RangerOfGloryCalculationResult ranger = Assert.IsType<RangerOfGloryCalculationResult>(withAmmo.Ranger);
        Assert.True(ranger.FinalDps > baseline.Ranger!.FinalDps);
        Assert.Equal(RangerSpecialAmmoModel.MagicShotReloadIntervalSeconds, ranger.ReloadIntervalInsideSeconds, 9);
        Assert.Single(ranger.SlotExpectations);
        Assert.Contains(withAmmo.StatResults[CalcAffixStatRow.RangerReloadTime].Contributions,
            c => c.CustomLabel == "魔术射击装填间隔（1/30 秒）");
        Assert.Contains(withAmmo.StatResults[CalcAffixStatRow.RangerSpecialAmmoPerShot].Contributions,
            c => c.CustomLabel == "特殊弹药辅助覆盖");
    }
}
