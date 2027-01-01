using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 技能自带词缀第四批（2027-01-01）：同目标命中规则（同名词缀共用实现）。
/// <list type="bullet">
///   <item>「一般情况下，该技能发射的投射物无法命中同一个敌人」（3 个技能同名）→ 所有投射物模式有效命中倍率按 1 计；</item>
///   <item>「该技能发射的投射物 / 爆炸箭矢 / 射线…可以命中同一个敌人」（多个技能同名）→ 允许同一次释放的多个投射物命中同一目标，保留霰弹衰减折算。</item>
/// </list>
/// </summary>
public sealed class SameTargetHitRuleTests
{
    private static Skill Active(string id) => SkillDatabase.Default.Find(id)!;

    private static BuildAffixList PlainList(params string[] texts)
    {
        var lines = texts.Select(t => new BuildAffixLine("效果 1", "Lv.20", "测试", t, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("装备", "测试", "测试", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static AttackWeaponSnapshot Weapon()
        => new("测试武器", new[] { "100 - 100 物理伤害", "500 暴击值", "2 攻击速度" }, Array.Empty<WeaponAffixText>());

    [Theory]
    [InlineData("Split_Shot")]
    [InlineData("Corrosive_Throw")]
    [InlineData("Ice_Lances")]
    public void CannotHitSameEnemy_AllProjectiles_KeepsSingleHitFactor(string id)
    {
        Skill skill = Active(id);
        SkillShotProfile profile = SkillShotProfileResolver.Resolve(skill, 21, SkillHitMode.AllProjectiles, 3);

        Assert.True(profile.IsProjectileSkill);
        Assert.True(profile.UsesAllProjectiles);
        Assert.False(profile.CanHitSameEnemy);
        Assert.Equal(1, profile.EffectiveHitFactor, 6);
        Assert.Contains("无法命中同一个敌人", profile.DecaySource);
        Assert.Contains("无法命中同一个敌人", profile.FormulaHint);
    }

    [Theory]
    [InlineData("Chromatic_Shot")]
    [InlineData("Rain_of_Arrows")]
    [InlineData("Marked_Rain_of_Arrows")]
    [InlineData("Icebound_Beam")]
    [InlineData("Blazing_Bullet")]
    [InlineData("Arrow_Einherjar")]
    [InlineData("Whirlwind_Blade")]
    [InlineData("Spikeburst")]
    [InlineData("Hammer_of_Ash")]
    public void CanHitSameEnemy_AllProjectiles_AllowsShotgunAttenuation(string id)
    {
        Skill skill = Active(id);
        SkillShotProfile profile = SkillShotProfileResolver.Resolve(skill, 21, SkillHitMode.AllProjectiles, 3);

        Assert.True(profile.IsProjectileSkill);
        Assert.True(profile.CanHitSameEnemy);
        Assert.True(profile.EffectiveHitFactor > 1.0, $"期望有效命中倍率 > 1，实际 {profile.EffectiveHitFactor}");
        Assert.True(profile.DecaySource.Contains("可以命中同一个敌人", StringComparison.Ordinal)
            || profile.DecaySource.Contains("可以击中同一个敌人", StringComparison.Ordinal));
    }

    [Fact]
    public void UnspecifiedSkill_KeepsDefaultShotgunBehavior()
    {
        // 未声明同目标规则的投射物技能（寒冰射击）保持既有口径：所有投射物模式按霰弹衰减折算。
        SkillShotProfile profile = SkillShotProfileResolver.Resolve(Active("Ice_Shot"), 21, SkillHitMode.AllProjectiles, 4);
        Assert.True(profile.CanHitSameEnemy);
        Assert.Equal(1.9, profile.EffectiveHitFactor, 6);
        Assert.DoesNotContain("命中同一个敌人", profile.DecaySource);
    }

    [Fact]
    public void OneProjectileMode_CannotHitSkill_UnchangedSingleHit()
    {
        SkillShotProfile profile = SkillShotProfileResolver.Resolve(Active("Split_Shot"), 21, SkillHitMode.OneProjectile, 3);
        Assert.False(profile.CanHitSameEnemy);
        Assert.Equal(1, profile.EffectiveHitFactor, 6);
    }

    [Fact]
    public void Computation_CannotHitSkill_AllProjectilesMatchesOneProjectileDps()
    {
        // 分裂射击 + 通用 +2 投射物数量 → 实际投射物 3 个；因声明「无法命中同一个敌人」，所有投射物模式与 1 个投射物模式秒伤相同。
        BuildAffixList list = PlainList("+2 投射物数量");
        Skill skill = Active("Split_Shot");
        var baseInput = new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, skill.Id, 0, skill, 21, Weapon(), CalcMode: DamageCalcMode.Hit);

        CalculatorComputationResult one = CalculatorComputation.Compute(baseInput with { SkillHitMode = SkillHitMode.OneProjectile });
        CalculatorComputationResult all = CalculatorComputation.Compute(baseInput with { SkillHitMode = SkillHitMode.AllProjectiles });

        Assert.True(all.Shot!.ProjectileCount >= 2, $"期望投射物数量 ≥ 2，实际 {all.Shot.ProjectileCount}");
        Assert.False(all.Shot.CanHitSameEnemy);
        Assert.Equal(1, all.Shot.EffectiveHitFactor, 6);
        Assert.Equal(one.Dps!.TotalDps, all.Dps!.TotalDps, 6);
    }
    [Theory]
    [InlineData("Icy_Blade")]
    [InlineData("Scorching_Beam")]
    [InlineData("High_Energy_Beam")]
    [InlineData("World_of_Thorns")]
    [InlineData("Thunderfall")]
    [InlineData("Burst_Hammer")]
    public void NonProjectileSameTargetSkills_HaveNoProjectileMode_OutOfScope(string id)
    {
        // 同目标命中规则的适用范围按技能模式（1 个投射物 / 所有投射物）区分：
        // 上述技能虽含「可以命中 / 击中同一个敌人」行，但无「投射物」标签、不存在投射物技能模式，不参与霰弹/同目标折算。
        Skill skill = Active(id);
        Assert.False(skill.HasTag("投射物"));
        SkillShotProfile profile = SkillShotProfileResolver.Resolve(skill, 21, SkillHitMode.AllProjectiles, 3);
        Assert.False(profile.IsProjectileSkill);
        Assert.Equal(1, profile.EffectiveHitFactor, 6);
    }
}
