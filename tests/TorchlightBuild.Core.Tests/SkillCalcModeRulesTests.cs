using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 计算模式白名单（2026-12-30 需求）：
/// 9 个持续专属技能只能「持续」；8 个召唤专属技能只能「召唤物」；其他技能可选「直击 / 持续」。
/// 不得按 tag / 文本推断（如召唤机械警卫带「持续」tag 仍只能召唤物）。
/// </summary>
public sealed class SkillCalcModeRulesTests
{
    [Theory]
    [InlineData("Shadow_Swamp", "暗影之沼")]
    [InlineData("Path_of_Flames", "烈焰之径")]
    [InlineData("Mind_Control", "摄念夺识")]
    [InlineData("Flame_Jet", "烈焰释放")]
    [InlineData("Frost_Terra", "寒霜地面")]
    [InlineData("Wilting_Beam", "枯萎射线")]
    [InlineData("Black_Hole", "黑洞")]
    [InlineData("Voltaic_Ripple", "电光涟漪")]
    [InlineData("Thornfield", "荆棘之域")]
    public void DotOnlySkills_OnlyAllowDotMode(string id, string name)
    {
        Skill skill = SkillDatabase.Default.Find(id)!;
        Assert.Equal(name, skill.Name);
        Assert.True(SkillCalcModeRules.IsDotOnly(id));
        Assert.False(SkillCalcModeRules.IsSummonOnly(id));
        Assert.Equal(new[] { DamageCalcMode.Dot }, SkillCalcModeRules.AllowedModes(skill));
        Assert.Equal(DamageCalcMode.Dot, SkillCalcModeRules.DefaultMode(skill));
    }

    [Theory]
    [InlineData("Summon_Machine_Guard", "召唤机械警卫")]
    [InlineData("Summon_Spider_Tank", "召唤蜘蛛坦克")]
    [InlineData("Summon_Grim_Phantom", "召唤幽浮魅影")]
    [InlineData("Summon_Fire_Magus", "召唤火焰之灵")]
    [InlineData("Summon_Thunder_Magus", "召唤雷霆之灵")]
    [InlineData("Summon_Frost_Magus", "召唤寒冰之灵")]
    [InlineData("Summon_Rock_Magus", "召唤磐石之灵")]
    [InlineData("Summon_Erosion_Magus", "召唤腐化之灵")]
    public void SummonOnlySkills_OnlyAllowSummonMode(string id, string name)
    {
        Skill skill = SkillDatabase.Default.Find(id)!;
        Assert.Equal(name, skill.Name);
        Assert.True(SkillCalcModeRules.IsSummonOnly(id));
        Assert.False(SkillCalcModeRules.IsDotOnly(id));
        Assert.Equal(new[] { DamageCalcMode.Summon }, SkillCalcModeRules.AllowedModes(skill));
        Assert.Equal(DamageCalcMode.Summon, SkillCalcModeRules.DefaultMode(skill));
    }

    [Fact]
    public void SummonSkillWithDotTag_IsStillSummonOnly()
    {
        Skill guard = SkillDatabase.Default.Find("Summon_Machine_Guard")!;
        Assert.Contains("持续", guard.Tags);
        Assert.Equal(new[] { DamageCalcMode.Summon }, SkillCalcModeRules.AllowedModes(guard));
    }

    [Fact]
    public void OtherSkills_AllowHitAndDot_DefaultHit()
    {
        Skill chromatic = SkillDatabase.Default.Find("Chromatic_Shot")!;
        Assert.Equal(new[] { DamageCalcMode.Hit, DamageCalcMode.Dot }, SkillCalcModeRules.AllowedModes(chromatic));
        Assert.Equal(DamageCalcMode.Hit, SkillCalcModeRules.DefaultMode(chromatic));
        Assert.True(SkillCalcModeRules.IsAllowed(chromatic.Id, DamageCalcMode.Hit));
        Assert.True(SkillCalcModeRules.IsAllowed(chromatic.Id, DamageCalcMode.Dot));
        Assert.False(SkillCalcModeRules.IsAllowed(chromatic.Id, DamageCalcMode.Summon));

        // 未选择 / 未知技能按普通技能处理
        Assert.Equal(new[] { DamageCalcMode.Hit, DamageCalcMode.Dot }, SkillCalcModeRules.AllowedModes(null));
        Assert.Equal(DamageCalcMode.Hit, SkillCalcModeRules.DefaultMode(null));
        Assert.Equal(new[] { DamageCalcMode.Hit, DamageCalcMode.Dot }, SkillCalcModeRules.AllowedModesById("Not_A_Skill"));
        Assert.Equal(DamageCalcMode.Hit, SkillCalcModeRules.DefaultModeById("Not_A_Skill"));
    }

    [Fact]
    public void Whitelists_MatchSkillDatabaseNames()
    {
        Assert.Equal(9, SkillCalcModeRules.DotOnlySkillIds.Count);
        Assert.Equal(8, SkillCalcModeRules.SummonOnlySkillIds.Count);
        foreach (string id in SkillCalcModeRules.DotOnlySkillIds.Concat(SkillCalcModeRules.SummonOnlySkillIds))
        {
            Assert.NotNull(SkillDatabase.Default.Find(id));
        }

        // 两个白名单不得有交集
        Assert.Empty(SkillCalcModeRules.DotOnlySkillIds.Intersect(SkillCalcModeRules.SummonOnlySkillIds));
    }

    [Fact]
    public void Computation_EchoesSelectedCalcMode()
    {
        Skill flames = SkillDatabase.Default.Find("Path_of_Flames")!;
        var input = new CalculatorComputationInput(
            BuildAffixList.Empty, 95, 90, 100, 100, 100, flames.Id, 0, flames, 20, null,
            CalcMode: DamageCalcMode.Dot);
        CalculatorComputationResult result = CalculatorComputation.Compute(input);
        Assert.Equal(DamageCalcMode.Dot, result.CalcMode);

        var hitInput = input with { CalcMode = DamageCalcMode.Hit };
        Assert.Equal(DamageCalcMode.Hit, CalculatorComputation.Compute(hitInput).CalcMode);
    }
}
