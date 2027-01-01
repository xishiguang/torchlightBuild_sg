using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 计算模式白名单（2026-12-30 需求）：
/// 10 个持续专属技能（第八批新增纵火）只能「持续」；8 个召唤专属技能只能「召唤物」；其他技能可选「直击 / 持续」。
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
    [InlineData("Pyromania", "纵火")]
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
    public void ConstructSummonSkills_OnlyAllowSummonMode(string id, string name)
    {
        Skill skill = SkillDatabase.Default.Find(id)!;
        Assert.Equal(name, skill.Name);
        Assert.True(SkillCalcModeRules.IsSummonOnly(id));
        Assert.False(SkillCalcModeRules.IsDotOnly(id));
        Assert.Equal(new[] { DamageCalcMode.Summon }, SkillCalcModeRules.AllowedModes(skill));
        Assert.Equal(DamageCalcMode.Summon, SkillCalcModeRules.DefaultMode(skill));
    }

    [Theory]
    [InlineData("Summon_Fire_Magus", "召唤火焰之灵")]
    [InlineData("Summon_Thunder_Magus", "召唤雷霆之灵")]
    [InlineData("Summon_Frost_Magus", "召唤寒冰之灵")]
    [InlineData("Summon_Rock_Magus", "召唤磐石之灵")]
    [InlineData("Summon_Erosion_Magus", "召唤腐化之灵")]
    public void MagusSkills_AllowBuffAndSummonModes(string id, string name)
    {
        Skill skill = SkillDatabase.Default.Find(id)!;
        Assert.Equal(name, skill.Name);
        Assert.True(SkillCalcModeRules.IsSummonOnly(id));
        Assert.True(SkillCalcModeRules.IsMagus(skill));
        Assert.Equal(new[] { DamageCalcMode.Buff, DamageCalcMode.Summon }, SkillCalcModeRules.AllowedModes(skill));
        Assert.Equal(DamageCalcMode.Buff, SkillCalcModeRules.DefaultMode(skill));
    }

    [Theory]
    [InlineData("Life_Tonic", "生命药水")]
    [InlineData("Fearless_Warcry", "狂猛战吼")]
    [InlineData("Bulls_Rage", "公牛之怒")]
    [InlineData("Stoneskin", "石肤术")]
    [InlineData("Timid", "胆怯")]
    public void NonMagusBuffSkills_OnlyAllowBuffMode(string id, string name)
    {
        Skill skill = SkillDatabase.Default.Find(id)!;
        Assert.Equal(name, skill.Name);
        Assert.True(SkillCalcModeRules.IsBuffOnly(skill));
        Assert.Equal(new[] { DamageCalcMode.Buff }, SkillCalcModeRules.AllowedModes(skill));
        Assert.Equal(DamageCalcMode.Buff, SkillCalcModeRules.DefaultMode(skill));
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
        Assert.Equal(10, SkillCalcModeRules.DotOnlySkillIds.Count);
        Assert.Equal(8, SkillCalcModeRules.SummonOnlySkillIds.Count);
        foreach (string id in SkillCalcModeRules.DotOnlySkillIds.Concat(SkillCalcModeRules.SummonOnlySkillIds))
        {
            Assert.NotNull(SkillDatabase.Default.Find(id));
        }

        // 两个白名单不得有交集
        Assert.Empty(SkillCalcModeRules.DotOnlySkillIds.Intersect(SkillCalcModeRules.SummonOnlySkillIds));
    }

    [Fact]
    public void BuffMode_ComputesChargePointsDurationCooldownAndHealPerSecond()
    {
        Skill lifeTonic = SkillDatabase.Default.Find("Life_Tonic")!;
        var baseLines = new[] { new BuildAffixLine("前缀", "T1", "测试", "+100% 灵药技能效果", IsEmpty: false) };
        var group = new BuildAffixGroup("装备", "武器1", "测试物品", string.Empty, "#FFFFFF", baseLines);
        var list = new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, baseLines.Length, 0);
        var input = new CalculatorComputationInput(
            list, 95, 90, 1000, 1000, 100, lifeTonic.Id, 1, lifeTonic, 20, null,
            CalcMode: DamageCalcMode.Buff);
        CalculatorComputationResult result = CalculatorComputation.Compute(input);
        Assert.Equal(1, result.StatResults[CalcAffixStatRow.BuffChargePoints].ResultValue, 4);
        Assert.Equal(2, result.StatResults[CalcAffixStatRow.BuffDuration].ResultValue, 4);
        Assert.Equal(0.5, result.StatResults[CalcAffixStatRow.BuffCooldown].ResultValue, 4);
        // 「在 2 秒内回复 60% 最大生命」→ 最大生命 × 60% ÷ 2 × (1 + 100% 灵药技能效果)
        double expectedLifePerSecond = result.Life.MaxLife * 0.60 / 2.0 * 2.0;
        Assert.Equal(expectedLifePerSecond, result.StatResults[CalcAffixStatRow.BuffLifeRegenPerSecond].ResultValue, 4);
        // 辅助「顽强」额外 -20% 持续时间 → 2 × 0.8 = 1.6 秒，秒回 = 610 ÷ 0.8 = 762.5；
        // 辅助「狮吼连连」+2 充能点数上限 → 充能点数 3，冷却回复 -10.25% → 冷却变长
        Skill resilient = SkillDatabase.Default.Find("Resilient")!;
        Skill lionsRoars = SkillDatabase.Default.Find("Lions_Roars")!;
        var buffInput = input with { SelectedSkillSupports = new[] { (resilient, 20), (lionsRoars, 20) } };
        CalculatorComputationResult buffResult = CalculatorComputation.Compute(buffInput);
        Assert.Equal(3, buffResult.StatResults[CalcAffixStatRow.BuffChargePoints].ResultValue, 4);
        Assert.Equal(1.6, buffResult.StatResults[CalcAffixStatRow.BuffDuration].ResultValue, 4);
        Assert.Equal(expectedLifePerSecond / 0.8, buffResult.StatResults[CalcAffixStatRow.BuffLifeRegenPerSecond].ResultValue, 4);
        Assert.True(buffResult.StatResults[CalcAffixStatRow.BuffCooldown].ResultValue > 0.5);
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
