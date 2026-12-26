using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 技能装配（主动 5 行 / 被动 4 行，每行 1 主技能 + 5 个辅助槽）的类型校验与清空语义，
/// 以及技能本地图标文件名（Skill.IconFileName）的推导。
/// </summary>
public class SkillLoadoutTests
{
    private static readonly SkillDatabase Db = SkillDatabase.Default;

    private const string ActiveId = "Leap_Attack";
    private const string ActiveId2 = "Blizzard";
    private const string PassiveId = "Fearless";
    private const string SupportId = "Multiple_Projectiles";
    private const string SupportId2 = "Cost_Conversion";

    [Fact]
    public void New_Loadout_IsEmpty_And_SlotCounts_Match_Skill_Page()
    {
        var loadout = new SkillLoadout(Db);

        Assert.Equal(5, SkillLoadout.ActiveRowCount);
        Assert.Equal(4, SkillLoadout.PassiveRowCount);
        Assert.Equal(5, SkillLoadout.SupportSlotCount);

        for (int row = 0; row < SkillLoadout.ActiveRowCount; row++)
        {
            Assert.Null(loadout.GetSkill(false, row));
            for (int slot = 0; slot < SkillLoadout.SupportSlotCount; slot++)
            {
                Assert.Null(loadout.GetSupport(false, row, slot));
            }
        }

        for (int row = 0; row < SkillLoadout.PassiveRowCount; row++)
        {
            Assert.Null(loadout.GetSkill(true, row));
            for (int slot = 0; slot < SkillLoadout.SupportSlotCount; slot++)
            {
                Assert.Null(loadout.GetSupport(true, row, slot));
            }
        }
    }

    [Fact]
    public void SetSkill_ActiveRow_Accepts_Only_Active_Skills()
    {
        var loadout = new SkillLoadout(Db);
        Assert.Equal(SkillKind.Active, Db.Find(ActiveId)!.Kind);

        loadout.SetSkill(false, 2, ActiveId);
        Assert.Equal(ActiveId, loadout.GetSkill(false, 2));

        // 其他行不受影响
        Assert.Null(loadout.GetSkill(false, 0));
        Assert.Null(loadout.GetSkill(false, 1));
        Assert.Null(loadout.GetSkill(false, 3));
        Assert.Null(loadout.GetSkill(false, 4));

        // 传 null 清空
        loadout.SetSkill(false, 2, null);
        Assert.Null(loadout.GetSkill(false, 2));
    }

    [Fact]
    public void SetSkill_PassiveRow_Accepts_Only_Passive_Skills()
    {
        var loadout = new SkillLoadout(Db);
        Assert.Equal(SkillKind.Passive, Db.Find(PassiveId)!.Kind);

        loadout.SetSkill(true, 0, PassiveId);
        Assert.Equal(PassiveId, loadout.GetSkill(true, 0));
        Assert.Null(loadout.GetSkill(false, 0)); // 主动行不受影响

        loadout.SetSkill(true, 0, null);
        Assert.Null(loadout.GetSkill(true, 0));
    }

    [Theory]
    [InlineData(SupportId, SkillKind.Support)]
    [InlineData(PassiveId, SkillKind.Passive)]
    public void SetSkill_ActiveRow_Rejects_Other_Kinds(string id, SkillKind kind)
    {
        var loadout = new SkillLoadout(Db);
        Assert.Equal(kind, Db.Find(id)!.Kind);

        Assert.Throws<ArgumentException>(() => loadout.SetSkill(false, 0, id));
        Assert.Null(loadout.GetSkill(false, 0));
    }

    [Theory]
    [InlineData(SupportId, SkillKind.Support)]
    [InlineData(ActiveId, SkillKind.Active)]
    public void SetSkill_PassiveRow_Rejects_Other_Kinds(string id, SkillKind kind)
    {
        var loadout = new SkillLoadout(Db);
        Assert.Equal(kind, Db.Find(id)!.Kind);

        Assert.Throws<ArgumentException>(() => loadout.SetSkill(true, 0, id));
        Assert.Null(loadout.GetSkill(true, 0));
    }

    [Fact]
    public void SetSkill_Rejects_Unknown_Id()
    {
        var loadout = new SkillLoadout(Db);
        Assert.Throws<ArgumentException>(() => loadout.SetSkill(false, 0, "Not_A_Skill"));
        Assert.Throws<ArgumentException>(() => loadout.SetSkill(true, 0, "Not_A_Skill"));
    }

    [Fact]
    public void SetSupport_Accepts_Only_Support_Skills_For_Every_Slot()
    {
        var loadout = new SkillLoadout(Db);
        Assert.Equal(SkillKind.Support, Db.Find(SupportId)!.Kind);

        loadout.SetSupport(false, 0, 0, SupportId);
        loadout.SetSupport(false, 2, 1, SupportId2);
        loadout.SetSupport(true, 3, 4, SupportId2);

        Assert.Equal(SupportId, loadout.GetSupport(false, 0, 0));
        Assert.Equal(SupportId2, loadout.GetSupport(false, 2, 1));
        Assert.Equal(SupportId2, loadout.GetSupport(true, 3, 4));

        // 未设置的槽位保持为空，且被动 / 主动行互不串
        Assert.Null(loadout.GetSupport(false, 0, 1));
        Assert.Null(loadout.GetSupport(false, 2, 0));
        Assert.Null(loadout.GetSupport(true, 0, 0));
        Assert.Null(loadout.GetSupport(true, 3, 3));

        // 清空
        loadout.SetSupport(false, 2, 1, null);
        Assert.Null(loadout.GetSupport(false, 2, 1));
        Assert.Equal(SupportId, loadout.GetSupport(false, 0, 0));
    }

    [Theory]
    [InlineData(ActiveId, SkillKind.Active)]
    [InlineData(PassiveId, SkillKind.Passive)]
    public void SetSupport_Rejects_Non_Support_Skills(string id, SkillKind kind)
    {
        var loadout = new SkillLoadout(Db);
        Assert.Equal(kind, Db.Find(id)!.Kind);

        Assert.Throws<ArgumentException>(() => loadout.SetSupport(false, 0, 0, id));
        Assert.Throws<ArgumentException>(() => loadout.SetSupport(true, 0, 0, id));
    }

    [Fact]
    public void SetSupport_Rejects_Unknown_Id()
    {
        var loadout = new SkillLoadout(Db);
        Assert.Throws<ArgumentException>(() => loadout.SetSupport(false, 0, 0, "Not_A_Skill"));
    }

    [Fact]
    public void Row_And_Slot_Are_Validated()
    {
        var loadout = new SkillLoadout(Db);

        Assert.Throws<ArgumentOutOfRangeException>(() => loadout.GetSkill(false, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => loadout.GetSkill(true, 4));
        Assert.Throws<ArgumentOutOfRangeException>(() => loadout.SetSkill(false, -1, null));
        Assert.Throws<ArgumentOutOfRangeException>(() => loadout.GetSupport(false, 0, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => loadout.SetSupport(true, 0, -1, null));
    }

    [Fact]
    public void IconFileName_Is_Derived_From_IconUrl()
    {
        Assert.Equal("Icon_Skill_Leapslam_128.png", Db.Find(ActiveId)!.IconFileName);
        Assert.Equal("Icon_Support_ExtraProjectiles_128.png", Db.Find(SupportId)!.IconFileName);
        Assert.Equal("UI_SkillIcon_Skill_Rabid_Icon_128.png", Db.Find(PassiveId)!.IconFileName);

        Assert.All(Db.AllSkills, skill =>
        {
            Assert.EndsWith(".png", skill.IconFileName);
            Assert.DoesNotContain("/", skill.IconFileName);
            Assert.DoesNotContain(".webp", skill.IconFileName);
        });
    }
}
