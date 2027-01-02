using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 辅助技能兼容规则：TLI 实测 need / exclude 标签组与华贵 / 崇高专属辅助的绑定目标。
/// </summary>
public class SkillSupportRulesTests
{
    private static readonly SkillDatabase Db = SkillDatabase.Default;

    [Fact]
    public void All_Active_Passive_And_Support_Skills_Have_Compatibility_Data()
    {
        Assert.All(Db.ActiveSkills.Concat(Db.PassiveSkills), skill => Assert.NotEmpty(skill.GameTags));
        Assert.All(Db.SupportSkills, skill => Assert.NotEmpty(skill.SupportNeeds));

        Assert.Equal(148, Db.SupportSkills.Count(s => s.SupportType == SkillSupportType.Magnificent));
        Assert.Equal(165, Db.SupportSkills.Count(s => s.SupportType == SkillSupportType.Noble));
        Assert.Equal(155, Db.SupportSkills.Count(s => s.SupportType == SkillSupportType.Normal));

        Skill magnificent = Assert.IsType<Skill>(Db.Find("Focused_Shot_Aspire_Magnificent"));
        Assert.True(magnificent.IsMagnificentSupport);
        Assert.True(magnificent.IsSpecialSupport);
        Assert.Empty(magnificent.Levels);
        Assert.Contains("辅助专注射击技能", magnificent.SimpleText);

        Skill noble = Assert.IsType<Skill>(Db.Find("Focused_Shot_Building_Momentum_Noble"));
        Assert.True(noble.IsNobleSupport);
        Assert.Empty(noble.Levels);

        // 专属辅助按名称前缀绑定唯一目标技能（含绑到被动召唤技能的华贵 / 崇高）。
        Assert.Equal(305, Db.SupportSkills.Count(s => s.HasBoundSkill));
        Skill summonPassive = Assert.IsType<Skill>(Db.Find("Summon_Thunder_Magus"));
        Skill summonSpecial = Assert.IsType<Skill>(Db.Find("Summon_Thunder_Magus_Lightning_Ward_Magnificent"));
        Assert.Equal(summonPassive.Id, summonSpecial.BoundSkillId);
        Assert.True(SkillSupportRules.CanSupport(summonPassive, summonSpecial));
        Assert.False(SkillSupportRules.CanSupport(Assert.IsType<Skill>(Db.Find("Leap_Attack")), summonSpecial));
        // TLI needs 也会命中共享数值标签的主动闪电技能（如闪电流星）；专属辅助的 boundSkillId 必须优先。
        Skill lightningActive = Db.ActiveSkills.First(s => s.Name == "闪电流星");
        Assert.False(SkillSupportRules.CanSupport(lightningActive, summonSpecial));
    }

    [Fact]
    public void Real_Supports_Filter_By_Need_Tags()
    {
        Skill leap = Assert.IsType<Skill>(Db.Find("Leap_Attack"));
        Skill costConversion = Assert.IsType<Skill>(Db.Find("Cost_Conversion"));
        Skill increasedArea = Assert.IsType<Skill>(Db.Find("Increased_Area"));
        Skill projectileSupport = Assert.IsType<Skill>(Db.Find("Multiple_Projectiles"));
        Skill auraSupport = Assert.IsType<Skill>(Db.Find("Aura_Amplification"));

        Assert.True(SkillSupportRules.CanSupport(leap, costConversion));
        Assert.True(SkillSupportRules.CanSupport(leap, increasedArea));
        Assert.False(SkillSupportRules.CanSupport(leap, projectileSupport));
        Assert.False(SkillSupportRules.CanSupport(leap, auraSupport));
    }

    [Fact]
    public void Need_Groups_Are_Any_All_And_Excludes_Block()
    {
        // 元素融合 needs = [[6001060], [6001170]]：命中任意一组即可；
        // 其中 6001060 是物理/击中类标签，单有 6001170 也满足第二组。
        Skill elemental = Assert.IsType<Skill>(Db.Find("Elemental_Fusion"));
        Skill onlyAura = new("test.aura", "测试光环目标", SkillKind.Active,
            new[] { "主动" }, "测试", "", gameTags: new[] { 6001170 });
        Skill noMatch = new("test.none", "测试无匹配目标", SkillKind.Active,
            new[] { "主动" }, "测试", "", gameTags: new[] { 1 });
        Assert.True(SkillSupportRules.CanSupport(onlyAura, elemental));
        Assert.False(SkillSupportRules.CanSupport(noMatch, elemental));

        // 散射 needs = [[6001110]]，excludes = [[6000160]]：包含 needs 但命中 excludes 时必须拒绝。
        Skill projectile = Assert.IsType<Skill>(Db.Find("Multiple_Projectiles"));
        Skill syntheticMatch = new("test.match", "测试命中", SkillKind.Active,
            new[] { "主动" }, "测试", "", gameTags: new[] { 6001110 });
        Skill syntheticExcluded = new("test.excluded", "测试排除", SkillKind.Active,
            new[] { "主动" }, "测试", "", gameTags: new[] { 6001110, 6000160 });
        Assert.True(SkillSupportRules.CanSupport(syntheticMatch, projectile));
        Assert.False(SkillSupportRules.CanSupport(syntheticExcluded, projectile));
    }

    [Fact]
    public void Special_Support_Only_Supports_Its_Bound_Target_And_Loadout_Prunes_On_Switch()
    {
        Skill focused = Assert.IsType<Skill>(Db.Find("Focused_Shot"));
        Skill leap = Assert.IsType<Skill>(Db.Find("Leap_Attack"));
        Skill magnificent = Assert.IsType<Skill>(Db.Find("Focused_Shot_Aspire_Magnificent"));
        Skill noble = Assert.IsType<Skill>(Db.Find("Focused_Shot_Building_Momentum_Noble"));

        Assert.True(SkillSupportRules.CanSupport(focused, magnificent));
        Assert.True(SkillSupportRules.CanSupport(focused, noble));
        Assert.False(SkillSupportRules.CanSupport(leap, magnificent));
        Assert.False(SkillSupportRules.CanSupport(leap, noble));

        var loadout = new SkillLoadout(Db);
        loadout.SetSkill(false, 0, "Leap_Attack");
        loadout.SetSupport(false, 0, 0, "Cost_Conversion");
        loadout.SetSupport(false, 0, 1, "Increased_Area");
        Assert.Throws<ArgumentException>(() => loadout.SetSupport(false, 0, 2, "Multiple_Projectiles"));

        // 公牛之怒：耗能转化仍兼容，范围扩大不再兼容 → 切换主技能时清理后者。
        loadout.SetSkill(false, 0, "Bulls_Rage");
        Assert.Equal("Cost_Conversion", loadout.GetSupport(false, 0, 0));
        Assert.Null(loadout.GetSupport(false, 0, 1));
    }

    [Fact]
    public void Magnificent_And_Noble_Supports_Have_Fixed_Slot_Restrictions()
    {
        Assert.Equal(2, SkillSupportRules.MagnificentSupportSlotIndex);
        Assert.Equal(4, SkillSupportRules.NobleSupportSlotIndex);
        Assert.All(Db.SupportSkills.Where(s => s.IsMagnificentSupport),
            s => Assert.Equal(2, SkillSupportRules.RequiredSlotIndex(s)));
        Assert.All(Db.SupportSkills.Where(s => s.IsNobleSupport),
            s => Assert.Equal(4, SkillSupportRules.RequiredSlotIndex(s)));
        Assert.All(Db.SupportSkills.Where(s => !s.IsSpecialSupport),
            s => Assert.Null(SkillSupportRules.RequiredSlotIndex(s)));
    }

    [Fact]
    public void Exclusive_Supports_Only_Equip_In_Third_And_Fifth_Slot()
    {
        Skill focused = Assert.IsType<Skill>(Db.Find("Focused_Shot"));
        Skill magnificent = Assert.IsType<Skill>(Db.Find("Focused_Shot_Aspire_Magnificent"));
        Skill noble = Assert.IsType<Skill>(Db.Find("Focused_Shot_Building_Momentum_Noble"));
        Skill normal = Assert.IsType<Skill>(Db.Find("Cost_Conversion"));

        Assert.True(SkillSupportRules.CanSupport(focused, magnificent));
        Assert.True(SkillSupportRules.CanSupport(focused, noble));
        Assert.False(SkillSupportRules.CanEquipInSlot(focused, magnificent, 0));
        Assert.False(SkillSupportRules.CanEquipInSlot(focused, magnificent, 4));
        Assert.True(SkillSupportRules.CanEquipInSlot(focused, magnificent, 2));
        Assert.False(SkillSupportRules.CanEquipInSlot(focused, noble, 0));
        Assert.False(SkillSupportRules.CanEquipInSlot(focused, noble, 2));
        Assert.True(SkillSupportRules.CanEquipInSlot(focused, noble, 4));
        for (int slot = 0; slot < SkillLoadout.SupportSlotCount; slot++)
        {
            Assert.True(SkillSupportRules.CanEquipInSlot(focused, normal, slot));
        }

        var loadout = new SkillLoadout(Db);
        loadout.SetSkill(false, 0, focused.Id);
        ArgumentException magError = Assert.Throws<ArgumentException>(() => loadout.SetSupport(false, 0, 0, magnificent.Id));
        Assert.Contains("第 3 个辅助技能槽位", magError.Message);
        ArgumentException nobleError = Assert.Throws<ArgumentException>(() => loadout.SetSupport(false, 0, 2, noble.Id));
        Assert.Contains("第 5 个辅助技能槽位", nobleError.Message);

        loadout.SetSupport(false, 0, 2, magnificent.Id);
        loadout.SetSupport(false, 0, 4, noble.Id);
        Assert.Equal(magnificent.Id, loadout.GetSupport(false, 0, 2));
        Assert.Equal(noble.Id, loadout.GetSupport(false, 0, 4));

        // 切换为不兼容主技能时清理专属辅助。
        loadout.SetSkill(false, 0, "Leap_Attack");
        Assert.Null(loadout.GetSupport(false, 0, 2));
        Assert.Null(loadout.GetSupport(false, 0, 4));
    }

    [Fact]
    public void Passive_Row_Exclusive_Supports_Follow_Same_Slot_Rule()
    {
        Skill passive = Assert.IsType<Skill>(Db.Find("Summon_Thunder_Magus"));
        Skill magnificent = Assert.IsType<Skill>(Db.Find("Summon_Thunder_Magus_Lightning_Ward_Magnificent"));
        Skill noble = Assert.IsType<Skill>(Db.Find("Summon_Thunder_Magus_Heavy_Arrow_Noble"));

        var loadout = new SkillLoadout(Db);
        loadout.SetSkill(true, 0, passive.Id);
        Assert.Throws<ArgumentException>(() => loadout.SetSupport(true, 0, 0, magnificent.Id));
        Assert.Throws<ArgumentException>(() => loadout.SetSupport(true, 0, 2, noble.Id));
        loadout.SetSupport(true, 0, 2, magnificent.Id);
        loadout.SetSupport(true, 0, 4, noble.Id);
        Assert.Equal(magnificent.Id, loadout.GetSupport(true, 0, 2));
        Assert.Equal(noble.Id, loadout.GetSupport(true, 0, 4));
    }
}
