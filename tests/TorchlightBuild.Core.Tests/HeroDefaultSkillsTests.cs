using TorchlightBuild.Core;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

public class HeroDefaultSkillsTests
{
    private static SkillDatabase Db => SkillDatabase.Default;

    [Fact]
    public void Every_Hero_Resolves_To_An_Active_Default_Skill()
    {
        IReadOnlyList<Hero> heroes = HeroDatabase.Default.Heroes;
        Assert.True(heroes.Count >= 28);

        foreach (Hero hero in heroes)
        {
            Skill? skill = HeroDefaultSkills.ResolveSkill(hero, Db);
            Assert.NotNull(skill);
            Assert.Equal(SkillKind.Active, skill!.Kind);
            Assert.Equal(hero, HeroDatabase.Default.Find(hero.Id));
            Assert.NotNull(HeroDefaultSkills.ResolveForHeroId(hero.Id, Db));
        }

        // 默认英雄（神谕者 希雅 · 众神之伟智）默认核心技能为「爆炎术」
        Assert.Equal("Fire_Burst", HeroDefaultSkills.ResolveForHeroId(BuildState.DefaultHeroId, Db)!.Id);
        // 狂人 雷恩 · 怒火 → 暴走巨刃
        Assert.Equal("Berserking_Blade", HeroDefaultSkills.ResolveForHeroId("Anger", Db)!.Id);
        // 伊瑞斯推荐核心技能为被动魔灵，回退到对应魔灵主动技能
        Assert.Equal("Nourishment_of_Life", HeroDefaultSkills.ResolveForHeroId("Growing_Breeze", Db)!.Id);
        Assert.Equal("Dazzling_Bloom", HeroDefaultSkills.ResolveForHeroId("Vigilant_Breeze", Db)!.Id);

        Assert.Null(HeroDefaultSkills.ResolveForHeroId("not-a-hero", Db));
        Assert.Null(HeroDefaultSkills.ResolveSkill(null, Db));
    }

    [Fact]
    public void First_Active_Default_Skill_Refills_On_Clear_And_Preserves_Supports()
    {
        var loadout = new SkillLoadout();
        Assert.Null(loadout.FirstActiveDefaultSkillId);
        Assert.Null(loadout.GetSkill(false, 0));

        // 未配置默认技能时，普通行与第 1 行清空行为一致
        loadout.SetSkill(false, 0, null);
        Assert.Null(loadout.GetSkill(false, 0));

        loadout.SetFirstActiveDefaultSkill("Fire_Burst", applyNow: true);
        Assert.Equal("Fire_Burst", loadout.FirstActiveDefaultSkillId);
        Assert.Equal("Fire_Burst", loadout.GetSkill(false, 0));
        Assert.Equal(SkillLoadout.DefaultSkillLevel, loadout.GetSkillLevel(false, 0));

        // 装配辅助并调整主技能等级、roll 后辅助等级，再清空主技能 → 回填默认主技能，辅助不动
        string supportA = Db.SupportSkills[0].Id;
        string supportB = Db.SupportSkills[1].Id;
        loadout.SetSupport(false, 0, 0, supportA);
        loadout.SetSupport(false, 0, 2, supportB);
        loadout.SetSupportLevel(false, 0, 2, 33);
        loadout.SetSkillLevel(false, 0, 18);
        int energyBefore = loadout.EnergyUsed;

        loadout.SetSkill(false, 0, null);
        Assert.Equal("Fire_Burst", loadout.GetSkill(false, 0));
        Assert.Equal(SkillLoadout.DefaultSkillLevel, loadout.GetSkillLevel(false, 0));
        Assert.Equal(supportA, loadout.GetSupport(false, 0, 0));
        Assert.Equal(supportB, loadout.GetSupport(false, 0, 2));
        Assert.Equal(33, loadout.GetSupportLevel(false, 0, 2));
        Assert.Equal(energyBefore, loadout.EnergyUsed);

        // 第 1 主动栏仍可手动切换为其它主动技能（不锁死），再次清空时回填固定默认技能
        loadout.SetSkill(false, 0, "Berserking_Blade");
        Assert.Equal("Berserking_Blade", loadout.GetSkill(false, 0));
        loadout.SetSkill(false, 0, null);
        Assert.Equal("Fire_Burst", loadout.GetSkill(false, 0));

        // 其它主动行清空仍然留空并清空该行辅助
        loadout.SetSkill(false, 1, "Berserking_Blade");
        loadout.SetSupport(false, 1, 0, supportA);
        loadout.SetSkill(false, 1, null);
        Assert.Null(loadout.GetSkill(false, 1));
        Assert.Null(loadout.GetSupport(false, 1, 0));
    }

    [Fact]
    public void SetFirstActiveDefaultSkill_Rejects_Passive_Support_Or_Missing_Skills()
    {
        var loadout = new SkillLoadout();
        Assert.Throws<ArgumentException>(() => loadout.SetFirstActiveDefaultSkill("Summon_Thunder_Magus"));
        Assert.Throws<ArgumentException>(() => loadout.SetFirstActiveDefaultSkill(Db.SupportSkills[0].Id));
        Assert.Throws<ArgumentException>(() => loadout.SetFirstActiveDefaultSkill("missing-skill"));
        Assert.Null(loadout.FirstActiveDefaultSkillId);

        // applyNow: false 只登记默认回填目标，不立即覆盖当前第 1 主动栏
        loadout.SetSkill(false, 0, "Berserking_Blade");
        loadout.SetFirstActiveDefaultSkill("Fire_Burst", applyNow: false);
        Assert.Equal("Berserking_Blade", loadout.GetSkill(false, 0));
        loadout.SetSkill(false, 0, null);
        Assert.Equal("Fire_Burst", loadout.GetSkill(false, 0));
    }
}
