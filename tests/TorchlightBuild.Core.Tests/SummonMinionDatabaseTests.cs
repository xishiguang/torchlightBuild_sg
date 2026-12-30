using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Summons;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 召唤物基础数据（T-03）：8 个召唤物技能均来自 tlidb Minion /60 页签；基础点伤按召唤物等级取 damage 列。
/// </summary>
public sealed class SummonMinionDatabaseTests
{
    [Fact]
    public void Database_ContainsAllEightSummonSkills()
    {
        Assert.Equal(8, SummonMinionDatabase.Default.Entries.Count);
        foreach (string id in SkillCalcModeRules.SummonOnlySkillIds)
        {
            SummonMinionDefinition? def = SummonMinionDatabase.Default.Find(id);
            Assert.NotNull(def);
            Assert.Equal(id, def!.SkillId);
            Assert.Equal(60, def.Levels.Count);
            Assert.Contains("tlidb.com/cn/" + id, def.SourceUrl);
            Assert.NotNull(def.PrimarySkill);
            Assert.NotEmpty(def.DamageTypes);
        }
    }

    [Fact]
    public void FireMagus_BaseDamageAtLevel20_MatchesMinionTable()
    {
        SummonMinionDefinition def = SummonMinionDatabase.Default.Find("Summon_Fire_Magus")!;
        Assert.Equal("召唤火焰之灵", def.Name);
        Assert.Equal(300, def.DamageAt(20), 6);
        Assert.Equal(10, def.DamageAt(1), 6);
        Assert.Equal(300, def.DamageAt(60), 6);
        Assert.Equal(4500, def.HpAt(20), 6);
        Assert.Equal(500, def.CritValue!.Value, 6);
        Assert.Equal(150, def.CritDamage!.Value, 6);
        Assert.Equal(1, def.MaxCount);
        Assert.Contains("火焰", def.DamageTypes);

        SummonMinionSkill primary = def.PrimarySkill!;
        Assert.Equal("Blazing_Dance", primary.Id);
        Assert.Equal("烈焰挥舞", primary.Name);
        Assert.Equal(1.25, primary.CastSpeed!.Value, 6);
        Assert.Equal(110, primary.DamageMultiplier!.Value, 6);
    }

    [Fact]
    public void LevelAt_ClampsOutOfRangeLevel()
    {
        SummonMinionDefinition def = SummonMinionDatabase.Default.Find("Summon_Machine_Guard")!;
        Assert.Equal(10, def.DamageAt(1), 6);
        Assert.Equal(10, def.DamageAt(-5), 6);
        Assert.Equal(300, def.DamageAt(20), 6);
        Assert.Equal(300, def.DamageAt(99), 6);
        Assert.Equal(1500, def.HpAt(20), 6);
    }

    [Fact]
    public void UnknownSkill_ReturnsNull()
    {
        Assert.Null(SummonMinionDatabase.Default.Find("Not_A_Summon"));
        Assert.Null(SummonMinionDatabase.Default.Find(null));
        Assert.False(SummonMinionDatabase.Default.TryGet("Path_of_Flames", out _));
    }
}
