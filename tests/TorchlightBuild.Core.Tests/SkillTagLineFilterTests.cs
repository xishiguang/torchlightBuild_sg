using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 技能自带词缀第四批补充（2027-01-01）：激发技能效果行的标签限定过滤（按所选主技能标签）。
/// <list type="bullet">
///   <item>「技能持续时，近战技能额外 27.5% 伤害」（公牛之怒）→ 仅所选主技能带「近战」标签时计入；</item>
///   <item>「投射物和射线技能额外 +36% 伤害 / 异常伤害」（瞄准）→ 带「投射物」或「射线」任一标签时计入；</item>
///   <item>「20.5% 攻击投射物技能的攻击速度 / 20.5% 法术投射物技能的施法速度」（射术羁绊）→ 需同时带「攻击 + 投射物」或「法术 + 投射物」；</item>
///   <item>「终极技能额外 +50% 伤害」（凋敝奉还）→ 仅带「终极技能」标签时计入；</item>
///   <item>无标签限定的行（如「技能持续时，额外 +17% 法术伤害」）与条件引用文本（「每释放一次召唤技能…」「触发一次基础或强化技能…」）不做过滤。</item>
/// </list>
/// </summary>
public sealed class SkillTagLineFilterTests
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

    // ==================== 1. 过滤规则：直接单测 ====================

    [Fact]
    public void MeleeTagLine_OnlyAppliesToMeleeSkill()
    {
        const string line = "技能持续时，近战技能额外 27.5% 伤害";
        Assert.True(SkillTagLineFilter.IsApplicable(line, Active("Whirlwind")));
        Assert.True(SkillTagLineFilter.IsApplicable(line, Active("Flame_Slash")));
        Assert.False(SkillTagLineFilter.IsApplicable(line, Active("Frost_Terra")));
        Assert.False(SkillTagLineFilter.IsApplicable(line, Active("Split_Shot")));
    }

    [Fact]
    public void ProjectileOrRayTagLine_AppliesToEitherTag()
    {
        const string line = "投射物和射线技能额外 +36% 伤害";
        Assert.True(SkillTagLineFilter.IsApplicable(line, Active("Frost_Core")));   // 投射物
        Assert.True(SkillTagLineFilter.IsApplicable(line, Active("Icebound_Beam"))); // 投射物 + 射线
        Assert.False(SkillTagLineFilter.IsApplicable(line, Active("Frost_Terra")));
        Assert.False(SkillTagLineFilter.IsApplicable(line, Active("Whirlwind")));
    }

    [Fact]
    public void CombinedTagLine_RequiresAllTagsInSameGroup()
    {
        const string attackProjectile = "20.5% 攻击投射物技能的攻击速度";
        const string spellProjectile = "20.5% 法术投射物技能的施法速度";
        Assert.True(SkillTagLineFilter.IsApplicable(attackProjectile, Active("Split_Shot"))); // 攻击 + 投射物
        Assert.False(SkillTagLineFilter.IsApplicable(attackProjectile, Active("Frost_Core"))); // 法术 + 投射物
        Assert.True(SkillTagLineFilter.IsApplicable(spellProjectile, Active("Frost_Core")));
        Assert.False(SkillTagLineFilter.IsApplicable(spellProjectile, Active("Split_Shot")));
        Assert.False(SkillTagLineFilter.IsApplicable(attackProjectile, Active("Frost_Terra")));
    }

    [Fact]
    public void UltimateSkillTagLine_RequiresUltimateSkillTag()
    {
        const string line = "该技能持续时，至少为 4 阶时，终极技能额外 +50% 伤害";
        Assert.True(SkillTagLineFilter.IsApplicable(line, Active("Molten_Rising"))); // 终极技能
        Assert.False(SkillTagLineFilter.IsApplicable(line, Active("Frost_Terra")));
        Assert.False(SkillTagLineFilter.IsApplicable(line, Active("Blazing_Dance"))); // 基础技能
    }

    [Fact]
    public void UntaggedAndConditionalLines_NotFiltered()
    {
        // 无法术 / 近战等标签限定的行不按标签过滤。
        Assert.True(SkillTagLineFilter.IsApplicable("技能持续时，额外 +17% 法术伤害", Active("Whirlwind")));
        // 条件 / 触发文本（限定词后不紧跟效果）不做过滤。
        Assert.True(SkillTagLineFilter.IsApplicable("每释放一次召唤技能，额外 5.1% 召唤物伤害，最多叠加 5 层", Active("Frost_Terra")));
        Assert.True(SkillTagLineFilter.IsApplicable("该技能持续时，受到伤害时对敌人触发一次基础或强化技能，取决于强化技能几率；该效果对同一敌人有 1 秒间隔时间", Active("Frost_Terra")));
        // 未指定主技能时不做过滤。
        Assert.True(SkillTagLineFilter.IsApplicable("技能持续时，近战技能额外 27.5% 伤害", null));
    }

    // ==================== 2. 词缀列表接入：不匹配行保留展示但不参与计算 ====================

    private static BuildState StateWithExcite(string mainSkillId, string exciteSkillId, int exciteLevel = 21)
    {
        var state = new BuildState();
        state.Skills.SetSkill(isPassive: false, row: 0, skillId: mainSkillId);
        state.Skills.SetSkill(isPassive: false, row: 1, skillId: exciteSkillId);
        state.Skills.SetSkillLevel(isPassive: false, row: 1, level: exciteLevel);
        return state;
    }

    private static BuildAffixLine ExciteLine(BuildAffixList list, string skillName, string keyword)
    {
        BuildAffixGroup group = list.Groups.Single(g => g.SourceBadge == "激发" && g.ItemTitle == skillName);
        return group.Lines.Single(l => l.Text.Contains(keyword, StringComparison.Ordinal));
    }

    [Fact]
    public void BuildAffixList_BullsRage_MeleeLineFilteredBySelectedMainSkill()
    {
        // 主技能为近战（旋风斩）→ 公牛之怒「近战技能额外 27.5% 伤害」参与计算。
        BuildState meleeState = StateWithExcite("Whirlwind", "Bulls_Rage");
        BuildAffixList meleeList = BuildAffixListBuilder.Build(meleeState);
        BuildAffixLine meleeLine = ExciteLine(meleeList, "公牛之怒", "近战技能");
        Assert.True(meleeLine.IncludeInCalculation);
        StatAffixResult meleeExtra = AffixStatCalculator.Calculate(meleeState, meleeList)[CalcAffixStatRow.ExtraDamageBonus];
        Assert.Contains(meleeExtra.Contributions, c => c.ItemTitle == "公牛之怒" && Math.Abs(c.TotalValue - 27.5) < 1e-6);

        // 主技能为非法术系近战（寒霜地面）→ 该行保留展示但不参与计算（不产生额外伤害贡献）。
        BuildState casterState = StateWithExcite("Frost_Terra", "Bulls_Rage");
        BuildAffixList casterList = BuildAffixListBuilder.Build(casterState);
        BuildAffixLine casterLine = ExciteLine(casterList, "公牛之怒", "近战技能");
        Assert.False(casterLine.IncludeInCalculation);
        Assert.Contains("近战技能", casterLine.Text, StringComparison.Ordinal); // 文本仍保留展示
        StatAffixResult casterExtra = AffixStatCalculator.Calculate(casterState, casterList)[CalcAffixStatRow.ExtraDamageBonus];
        Assert.DoesNotContain(casterExtra.Contributions, c => c.ItemTitle == "公牛之怒");
    }

    [Fact]
    public void BuildAffixList_Aim_ProjectileOrRayLinesFilteredBySelectedMainSkill()
    {
        // 主技能带「投射物」标签（寒霜之核）→ 瞄准「投射物和射线技能额外 +36% 伤害」参与计算。
        BuildState projectileState = StateWithExcite("Frost_Core", "Aim");
        BuildAffixList projectileList = BuildAffixListBuilder.Build(projectileState);
        BuildAffixLine damageLine = ExciteLine(projectileList, "瞄准", "投射物和射线技能额外 +36% 伤害");
        BuildAffixLine ailmentLine = ExciteLine(projectileList, "瞄准", "投射物和射线技能额外 +36% 异常伤害");
        Assert.True(damageLine.IncludeInCalculation);
        Assert.True(ailmentLine.IncludeInCalculation);
        StatAffixResult extra = AffixStatCalculator.Calculate(projectileState, projectileList)[CalcAffixStatRow.ExtraDamageBonus];
        Assert.Contains(extra.Contributions, c => c.ItemTitle == "瞄准" && Math.Abs(c.TotalValue - 36) < 1e-6);

        // 主技能为射线（冰魄射线）→ 同样满足「投射物和射线」任一标签。
        BuildState rayState = StateWithExcite("Icebound_Beam", "Aim");
        BuildAffixList rayList = BuildAffixListBuilder.Build(rayState);
        Assert.True(ExciteLine(rayList, "瞄准", "投射物和射线技能额外 +36% 伤害").IncludeInCalculation);

        // 主技能既非投射物也非射线（寒霜地面）→ 两行都不参与计算。
        BuildState otherState = StateWithExcite("Frost_Terra", "Aim");
        BuildAffixList otherList = BuildAffixListBuilder.Build(otherState);
        Assert.False(ExciteLine(otherList, "瞄准", "投射物和射线技能额外 +36% 伤害").IncludeInCalculation);
        Assert.False(ExciteLine(otherList, "瞄准", "投射物和射线技能额外 +36% 异常伤害").IncludeInCalculation);
        StatAffixResult otherExtra = AffixStatCalculator.Calculate(otherState, otherList)[CalcAffixStatRow.ExtraDamageBonus];
        Assert.DoesNotContain(otherExtra.Contributions, c => c.ItemTitle == "瞄准");
    }
}
