using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 2026-12-31 配置页 / 技能页快捷改动：
/// 全部技能一键 20/21 级、移动和距离三选一、迅法幻身默认 5 层、
/// 偏斜 / 强硬层数可超上限但减伤封顶 90%、消耗与召唤物状态配置导入导出往返。
/// </summary>
public sealed class ConfigAndSkillQuickFixTests
{
    private static readonly Skill SpellSkill = SkillDatabase.Default.Find("Chromatic_Shot")!;

    private static readonly AttackWeaponSnapshot TestWeapon = new(
        "测试法杖", new[] { "100 - 100 物理伤害", "1.5 攻击速度", "500 暴击值" }, Array.Empty<WeaponAffixText>());

    [Fact]
    public void SetAllLevels_SetsEveryAssignedSkillAndClampsToMaxLevel()
    {
        var loadout = new SkillLoadout(SkillDatabase.Default);
        loadout.SetSkill(false, 0, "Leap_Attack");
        loadout.SetSupport(false, 0, 0, "Cost_Conversion");
        loadout.SetSkill(true, 0, "Fearless");
        loadout.SetSkillLevel(false, 0, 5);
        loadout.SetSupportLevel(false, 0, 0, 5);
        loadout.SetSkillLevel(true, 0, 5);

        loadout.SetAllLevels(20);
        Assert.Equal(20, loadout.GetSkillLevel(false, 0));
        Assert.Equal(20, loadout.GetSupportLevel(false, 0, 0));
        Assert.Equal(20, loadout.GetSkillLevel(true, 0));
        // 空槽位不受影响（仍为默认 20）
        Assert.Null(loadout.GetSkill(false, 1));
        Assert.Equal(20, loadout.GetSkillLevel(false, 1));

        loadout.SetAllLevels(21);
        Assert.Equal(21, loadout.GetSkillLevel(false, 0));
        Assert.Equal(21, loadout.GetSupportLevel(false, 0, 0));
        Assert.Equal(21, loadout.GetSkillLevel(true, 0));

        // 统一超上限设置：主动夹到 21、被动 / 辅助夹到 40
        loadout.SetAllLevels(99);
        Assert.Equal(21, loadout.GetSkillLevel(false, 0));
        Assert.Equal(40, loadout.GetSupportLevel(false, 0, 0));
        Assert.Equal(40, loadout.GetSkillLevel(true, 0));
    }

    [Fact]
    public void MovementMode_IsMutuallyExclusiveAndRoundTrips()
    {
        var state = new BuildState();
        Assert.Equal(MovementDistanceMode.NearCombat, state.MovementMode);
        Assert.True(state.IsNearEnemyCombat);
        Assert.False(state.IsStationary);

        var changed = new List<string>();
        state.PropertyChanged += (_, e) => changed.Add(e.PropertyName ?? "");

        state.MovementMode = MovementDistanceMode.Stationary;
        Assert.True(state.IsStationary);
        Assert.False(state.IsNearEnemyCombat);
        Assert.Contains(nameof(BuildState.MovementMode), changed);
        Assert.Contains(nameof(BuildState.IsStationary), changed);
        Assert.Contains(nameof(BuildState.IsNearEnemyCombat), changed);
        Assert.Contains(BuildState.ConfigurationPropertyName, changed);

        state.MovementMode = MovementDistanceMode.Moving;
        Assert.False(state.IsStationary);
        Assert.False(state.IsNearEnemyCombat);
        Assert.Equal(MovementDistanceMode.Moving, state.MovementMode);

        state.MovementMode = MovementDistanceMode.NearCombat;
        Assert.False(state.IsStationary);
        Assert.True(state.IsNearEnemyCombat);
        Assert.Equal(MovementDistanceMode.NearCombat, state.MovementMode);

        state.MovementMode = MovementDistanceMode.Stationary;
        string json = BuildDataTransfer.Serialize(state);
        var copy = new BuildState();
        BuildDataTransfer.ImportJson(copy, json);
        Assert.Equal(MovementDistanceMode.Stationary, copy.MovementMode);
        Assert.True(copy.IsStationary);
        Assert.False(copy.IsNearEnemyCombat);
    }

    [Fact]
    public void MovementSelection_IsMultiSelect_AndRoundTrips()
    {
        var state = new BuildState();
        // 默认：近处作战勾选，停止移动 / 正在移动未勾选
        Assert.True(state.IsNearEnemyCombat);
        Assert.False(state.IsStationary);
        Assert.False(state.IsMoving);

        // 多选：停止移动、正在移动、近处作战互不排斥
        state.IsStationary = true;
        state.IsMoving = true;
        Assert.True(state.IsStationary);
        Assert.True(state.IsMoving);
        Assert.True(state.IsNearEnemyCombat);

        state.IsNearEnemyCombat = false;
        Assert.True(state.IsStationary);
        Assert.True(state.IsMoving);
        Assert.False(state.IsNearEnemyCombat);

        string json = BuildDataTransfer.Serialize(state);
        var copy = new BuildState();
        Assert.Empty(BuildDataTransfer.ImportJson(copy, json).Warnings);
        Assert.True(copy.IsStationary);
        Assert.True(copy.IsMoving);
        Assert.False(copy.IsNearEnemyCombat);

        // 旧档没有 isMoving 字段：导入保持默认未勾选
        string legacy = json.Replace("\"isMoving\": true", "\"isMoving\": null", StringComparison.Ordinal);
        var imported = new BuildState();
        Assert.Empty(BuildDataTransfer.ImportJson(imported, legacy).Warnings);
        Assert.False(imported.IsMoving);
        Assert.True(imported.IsStationary);
    }

    [Fact]
    public void ExcitementStacks_DefaultToFive_AndLegacyImportDefaultsToFive()
    {
        Assert.Equal(5, new BuildState().ExcitementStacks);

        var source = new BuildState { ExcitementStacks = 8 };
        string json = BuildDataTransfer.Serialize(source);
        // 旧档未保存亢奋层数 → 导入默认 5 层
        Assert.Contains("\"excitementStacks\": 8", json, StringComparison.Ordinal);
        string legacy = json.Replace("\"excitementStacks\": 8", "\"excitementStacks\": null", StringComparison.Ordinal);
        var imported = new BuildState { ExcitementStacks = 0 };
        Assert.Empty(BuildDataTransfer.ImportJson(imported, legacy).Warnings);
        Assert.Equal(5, imported.ExcitementStacks);
    }

    [Fact]
    public void RecentLifeConsumed_AndMergedStatusConfig_RoundTrip()
    {
        var state = new BuildState();
        state.RecentLifeConsumed = -10;
        Assert.Equal(0, state.RecentLifeConsumed);
        state.RecentLifeConsumed = double.NaN;
        Assert.Equal(0, state.RecentLifeConsumed);

        state.RecentLifeConsumed = 123.5;
        state.RecentManaConsumed = 55;
        state.Dominance = 7;
        state.SealedMana = 100;
        state.SealedLife = 20;
        state.HasBond = true;
        state.BondStacks = 3;
        state.RecentMagusSkillCast = true;
        state.RecentIntelligentConstructSkillCast = true;

        string json = BuildDataTransfer.Serialize(state);
        var copy = new BuildState();
        Assert.Empty(BuildDataTransfer.ImportJson(copy, json).Warnings);
        Assert.Equal(123.5, copy.RecentLifeConsumed, 9);
        Assert.Equal(55, copy.RecentManaConsumed, 9);
        Assert.Equal(7, copy.Dominance, 9);
        Assert.Equal(100, copy.SealedMana, 9);
        Assert.Equal(20, copy.SealedLife, 9);
        Assert.True(copy.HasBond);
        Assert.Equal(3, copy.BondStacks);
        Assert.True(copy.RecentMagusSkillCast);
        Assert.True(copy.RecentIntelligentConstructSkillCast);
    }

    [Fact]
    public void DeflectionAndFortitude_AllowStacksBeyondCap_AndCapHitReductionAt90Percent()
    {
        var state = NewState(hasDeflection: true, deflectionStacks: 15, hasFortitude: true, fortitudeStacks: 18);
        Assert.Equal(15, state.DeflectionStacks);
        Assert.Equal(18, state.FortitudeStacks);

        var stats = AffixStatCalculator.Calculate(state, BuildAffixList.Empty, SpellSkill, 20);
        IReadOnlyList<StatAffixContribution> hitReduction = stats[CalcAffixStatRow.HitDamageReduction].Contributions;
        Assert.Contains(hitReduction, c => c.CustomLabel == "偏斜减伤" && Math.Abs(c.Value - 90) < 1e-9);
        Assert.Contains(hitReduction, c => c.CustomLabel == "强硬减伤" && Math.Abs(c.Value - 90) < 1e-9);
        Assert.DoesNotContain(stats[CalcAffixStatRow.DamageReduction].Contributions,
            c => c.CustomLabel is "偏斜减伤" or "强硬减伤");

        double capped = ComputeTaken(state);
        var beyond = NewState(hasDeflection: true, deflectionStacks: 40, hasFortitude: true, fortitudeStacks: 30);
        Assert.Equal(capped, ComputeTaken(beyond), 9);
        Assert.True(capped < ComputeTaken(NewState(hasDeflection: false, deflectionStacks: 0, hasFortitude: false, fortitudeStacks: 0)));
    }

    private static BuildState NewState(bool hasDeflection, int deflectionStacks, bool hasFortitude, int fortitudeStacks)
    {
        var state = new BuildState
        {
            HasDeflection = hasDeflection,
            DeflectionStacks = deflectionStacks,
            HasFortitude = hasFortitude,
            FortitudeStacks = fortitudeStacks,
        };
        Hero hero = HeroDatabase.Default.Heroes[0];
        var selection = new HeroTraitSelection(hero, state.Level, state.IsMemoryCarried);
        selection.SelectDefaults();
        state.HeroTraits = selection;
        return state;
    }

    private static double ComputeTaken(BuildState state)
    {
        CalculatorComputationResult result = CalculatorComputation.Compute(new CalculatorComputationInput(
            BuildAffixList.Empty, state.Level, state.EnemyLevel, state.Strength, state.Intelligence, state.Dexterity,
            SpellSkill.Id, 0, SpellSkill, 20, TestWeapon, HeroTraits: HeroTraitSnapshot.Capture(state),
            HasFortitude: state.HasFortitude, FortitudeStacks: state.FortitudeStacks));
        return result.SurvivalValue.AverageDamageTakenFactor;
    }
}
