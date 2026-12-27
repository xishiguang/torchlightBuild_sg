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
    private const string CompatibleSupportId2 = "Increased_Area";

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
    public void SetSupport_Rejects_Duplicate_Support_In_Same_Row_Group()
    {
        var loadout = new SkillLoadout(Db);
        Assert.Equal(SkillKind.Support, Db.Find(SupportId)!.Kind);

        loadout.SetSupport(false, 1, 0, SupportId);

        // 同一组（同一行）其他槽位放入相同辅助技能 → 拒绝，原槽位不变
        ArgumentException ex = Assert.Throws<ArgumentException>(() => loadout.SetSupport(false, 1, 3, SupportId));
        Assert.Contains("不能重复", ex.Message);
        Assert.Equal(SupportId, loadout.GetSupport(false, 1, 0));
        Assert.Null(loadout.GetSupport(false, 1, 3));

        // 同一槽位重复设置同一个辅助技能不算冲突
        loadout.SetSupport(false, 1, 0, SupportId);
        Assert.Equal(SupportId, loadout.GetSupport(false, 1, 0));

        // 其他行（其他组，无论主动 / 被动）可以放同一个辅助技能
        loadout.SetSupport(false, 2, 0, SupportId);
        loadout.SetSupport(true, 0, 4, SupportId);
        Assert.Equal(SupportId, loadout.GetSupport(false, 2, 0));
        Assert.Equal(SupportId, loadout.GetSupport(true, 0, 4));

        // 原槽位清空后，该辅助技能可以放到同组其他槽位
        loadout.SetSupport(false, 1, 0, null);
        loadout.SetSupport(false, 1, 3, SupportId);
        Assert.Equal(SupportId, loadout.GetSupport(false, 1, 3));

        // 同一组内放不同辅助技能不受影响
        loadout.SetSupport(false, 1, 1, SupportId2);
        Assert.Equal(SupportId2, loadout.GetSupport(false, 1, 1));
    }

    [Fact]
    public void IsSupportInRow_Reports_Usage_And_Ignores_Given_Slot()
    {
        var loadout = new SkillLoadout(Db);
        loadout.SetSupport(false, 0, 2, SupportId);

        Assert.True(loadout.IsSupportInRow(false, 0, SupportId));
        Assert.False(loadout.IsSupportInRow(false, 0, SupportId, exceptSlot: 2));
        Assert.False(loadout.IsSupportInRow(false, 0, SupportId2));
        Assert.False(loadout.IsSupportInRow(false, 1, SupportId));
        Assert.False(loadout.IsSupportInRow(true, 0, SupportId));
        Assert.False(loadout.IsSupportInRow(false, 0, null));
        Assert.False(loadout.IsSupportInRow(false, 0, string.Empty));

        loadout.SetSupport(true, 2, 4, SupportId2);
        Assert.True(loadout.IsSupportInRow(true, 2, SupportId2));
        Assert.False(loadout.IsSupportInRow(true, 2, SupportId2, exceptSlot: 4));
    }

    [Fact]
    public void SupportEnergyCosts_Match_Active_And_Passive_Slot_Tables()
    {
        Assert.Equal(new[] { 0, 10, 15, 50, 100 }, SkillLoadout.SupportEnergyCosts(false));
        Assert.Equal(new[] { 10, 10, 15, 50, 100 }, SkillLoadout.SupportEnergyCosts(true));

        for (int slot = 0; slot < SkillLoadout.SupportSlotCount; slot++)
        {
            Assert.Equal(SkillLoadout.SupportEnergyCosts(false)[slot], SkillLoadout.SupportEnergyCost(false, slot));
            Assert.Equal(SkillLoadout.SupportEnergyCosts(true)[slot], SkillLoadout.SupportEnergyCost(true, slot));
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => SkillLoadout.SupportEnergyCost(false, 5));
    }

    [Fact]
    public void EnergyUsed_Accumulates_From_Used_Support_Slots_And_Reverts_On_Clear()
    {
        var loadout = new SkillLoadout(Db);
        Assert.Equal(0, loadout.EnergyUsed);

        // 主动行：0 / 10 / 15 / 50 / 100（同一组内用不同辅助技能）
        loadout.SetSupport(false, 0, 0, SupportId);              // +0
        Assert.Equal(0, loadout.EnergyUsed);
        loadout.SetSupport(false, 0, 1, SupportId2);             // +10
        Assert.Equal(10, loadout.EnergyUsed);
        loadout.SetSupport(false, 0, 2, "Multistrike");          // +15
        Assert.Equal(25, loadout.EnergyUsed);
        loadout.SetSupport(false, 0, 3, "Projectile_Split");     // +50
        Assert.Equal(75, loadout.EnergyUsed);
        loadout.SetSupport(false, 0, 4, "Increased_Area");       // +100
        Assert.Equal(175, loadout.EnergyUsed);

        // 被动行：10 / 10 / 15 / 50 / 100
        loadout.SetSupport(true, 0, 0, SupportId);               // +10
        Assert.Equal(185, loadout.EnergyUsed);
        loadout.SetSupport(true, 0, 1, SupportId2);              // +10
        Assert.Equal(195, loadout.EnergyUsed);
        loadout.SetSupport(true, 1, 2, "Multistrike");           // +15
        Assert.Equal(210, loadout.EnergyUsed);
        loadout.SetSupport(true, 2, 3, "Projectile_Split");      // +50
        Assert.Equal(260, loadout.EnergyUsed);
        loadout.SetSupport(true, 3, 4, "Increased_Area");        // +100
        Assert.Equal(360, loadout.EnergyUsed);

        // 清空槽位后能量回落；替换为另一个辅助技能按新槽位（同一格）计费不变
        loadout.SetSupport(false, 0, 4, null);
        Assert.Equal(260, loadout.EnergyUsed);
        loadout.SetSupport(false, 0, 4, "Increased_Area");
        Assert.Equal(360, loadout.EnergyUsed);
        loadout.SetSupport(true, 3, 4, null);
        Assert.Equal(260, loadout.EnergyUsed);
    }

    [Fact]
    public void EnergyCapacity_Is_430_Plus_Character_Level()
    {
        Assert.Equal(430, GameConstants.BaseSkillEnergy);
        Assert.Equal(431, GameConstants.SkillEnergyCapacityForLevel(1));
        Assert.Equal(520, GameConstants.SkillEnergyCapacityForLevel(90));
        Assert.Equal(530, GameConstants.SkillEnergyCapacityForLevel(100));
        Assert.Equal(431, GameConstants.SkillEnergyCapacityForLevel(0));
        Assert.Equal(431, GameConstants.SkillEnergyCapacityForLevel(-10));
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

    [Fact]
    public void SetSkill_Null_Clears_Row_Supports_But_Switching_Skill_Keeps_Compatible_Ones()
    {
        var loadout = new SkillLoadout(Db);
        string activeA = "Leap_Attack";
        string activeB = "Berserking_Blade";
        string passiveA = "Weapon_Amplification";
        string passiveB = "Fearless";
        string supA = "Increased_Area";
        string supB = "Cost_Conversion";
        string supC = "Elemental_Fusion";
        string passiveSupA = "Aura_Amplification";
        string passiveSupB = "Precise_Seal_Conversion";

        // 主动行：切换主技能保留仍兼容的辅助；清空主技能连带清空本行辅助，其他行不受影响
        loadout.SetSkill(false, 0, activeA);
        loadout.SetSupport(false, 0, 0, supA); // 0
        loadout.SetSupport(false, 0, 2, supB); // 15
        loadout.SetSupport(false, 0, 4, supC); // 100
        loadout.SetSkill(false, 1, activeB);
        loadout.SetSupport(false, 1, 1, supA); // 第 2 行允许重复 supA，耗能 10

        int energyBeforeSwitch = loadout.EnergyUsed;
        Assert.Equal(125, energyBeforeSwitch);
        loadout.SetSkill(false, 0, activeB); // 直接切换主动技能（supA/supB/supC 仍都兼容）
        Assert.Equal(activeB, loadout.GetSkill(false, 0));
        Assert.Equal(supA, loadout.GetSupport(false, 0, 0));
        Assert.Equal(supB, loadout.GetSupport(false, 0, 2));
        Assert.Equal(supC, loadout.GetSupport(false, 0, 4));
        Assert.Equal(125, loadout.EnergyUsed);

        loadout.SetSkill(false, 0, null); // 清空主动技能 → 连带清空辅助
        Assert.Null(loadout.GetSkill(false, 0));
        for (int slot = 0; slot < SkillLoadout.SupportSlotCount; slot++)
        {
            Assert.Null(loadout.GetSupport(false, 0, slot));
        }

        Assert.Equal(10, loadout.EnergyUsed); // 只剩第 2 行的 10
        Assert.Equal(activeB, loadout.GetSkill(false, 1));
        Assert.Equal(supA, loadout.GetSupport(false, 1, 1));

        // 被动行同理（使用与两个被动主技能都兼容的辅助）
        loadout.SetSkill(true, 2, passiveA);
        loadout.SetSupport(true, 2, 0, passiveSupA); // 10
        loadout.SetSupport(true, 2, 3, passiveSupB); // 50
        loadout.SetSkill(true, 2, passiveB);  // 切换被动保留辅助
        Assert.Equal(passiveB, loadout.GetSkill(true, 2));
        Assert.Equal(passiveSupA, loadout.GetSupport(true, 2, 0));
        Assert.Equal(passiveSupB, loadout.GetSupport(true, 2, 3));

        loadout.SetSkill(true, 2, null);
        Assert.Null(loadout.GetSkill(true, 2));
        Assert.All(Enumerable.Range(0, SkillLoadout.SupportSlotCount), slot => Assert.Null(loadout.GetSupport(true, 2, slot)));
        Assert.Equal(10, loadout.EnergyUsed); // 不受被动行影响的第 2 主动行仍为 10
    }

    [Fact]
    public void SkillLevels_Default_To_20_And_Are_Stored_Per_Slot()
    {
        var loadout = new SkillLoadout(Db);
        Assert.Equal(20, SkillLoadout.DefaultSkillLevel);

        loadout.SetSkill(false, 1, ActiveId);
        loadout.SetSkill(true, 2, PassiveId);
        loadout.SetSupport(false, 1, 3, SupportId2);
        loadout.SetSupport(true, 0, 4, SupportId2);

        Assert.Equal(20, loadout.GetSkillLevel(false, 1));
        Assert.Equal(20, loadout.GetSkillLevel(true, 2));
        Assert.Equal(20, loadout.GetSupportLevel(false, 1, 3));
        Assert.Equal(20, loadout.GetSupportLevel(true, 0, 4));

        loadout.SetSkillLevel(false, 1, 15);
        loadout.SetSkillLevel(true, 2, 35);
        loadout.SetSupportLevel(false, 1, 3, 28);
        loadout.SetSupportLevel(true, 0, 4, 40);

        Assert.Equal(15, loadout.GetSkillLevel(false, 1));
        Assert.Equal(35, loadout.GetSkillLevel(true, 2));
        Assert.Equal(28, loadout.GetSupportLevel(false, 1, 3));
        Assert.Equal(40, loadout.GetSupportLevel(true, 0, 4));
        // 其他槽位不受影响
        Assert.Equal(20, loadout.GetSkillLevel(false, 0));
        Assert.Equal(20, loadout.GetSupportLevel(false, 1, 2));
    }

    [Fact]
    public void SkillLevels_Clamp_To_Skill_MaxLevel()
    {
        var loadout = new SkillLoadout(Db);
        loadout.SetSkill(false, 0, ActiveId); // 主动上限 21
        loadout.SetSkill(true, 0, PassiveId); // 被动上限 40
        loadout.SetSupport(false, 0, 0, SupportId2); // 辅助上限 40（耗能转化对跃击兼容）

        loadout.SetSkillLevel(false, 0, 21);
        Assert.Equal(21, loadout.GetSkillLevel(false, 0));
        loadout.SetSkillLevel(false, 0, 99);
        Assert.Equal(21, loadout.GetSkillLevel(false, 0));
        loadout.SetSkillLevel(false, 0, 0);
        Assert.Equal(1, loadout.GetSkillLevel(false, 0));

        loadout.SetSkillLevel(true, 0, 99);
        Assert.Equal(40, loadout.GetSkillLevel(true, 0));
        loadout.SetSupportLevel(false, 0, 0, 99);
        Assert.Equal(40, loadout.GetSupportLevel(false, 0, 0));
        loadout.SetSupportLevel(false, 0, 0, -5);
        Assert.Equal(1, loadout.GetSupportLevel(false, 0, 0));
    }

    [Fact]
    public void SkillLevels_Require_Selected_Skill_And_Reset_On_Select_Or_Clear()
    {
        var loadout = new SkillLoadout(Db);
        Assert.Throws<InvalidOperationException>(() => loadout.SetSkillLevel(false, 0, 10));
        Assert.Throws<InvalidOperationException>(() => loadout.SetSupportLevel(false, 0, 0, 10));

        loadout.SetSkill(false, 0, ActiveId);
        loadout.SetSkillLevel(false, 0, 12);
        // 切换主技能重置为默认 20 级
        loadout.SetSkill(false, 0, ActiveId2);
        Assert.Equal(20, loadout.GetSkillLevel(false, 0));

        loadout.SetSupport(false, 0, 1, SupportId2);
        loadout.SetSupportLevel(false, 0, 1, 33);
        loadout.SetSupport(false, 0, 1, CompatibleSupportId2);
        Assert.Equal(20, loadout.GetSupportLevel(false, 0, 1));

        loadout.SetSupportLevel(false, 0, 1, 30);
        loadout.SetSupport(false, 0, 1, null);
        Assert.Equal(20, loadout.GetSupportLevel(false, 0, 1));

        loadout.SetSkillLevel(false, 0, 18);
        loadout.SetSkill(false, 0, null);
        Assert.Equal(20, loadout.GetSkillLevel(false, 0));
        Assert.Equal(20, loadout.GetSupportLevel(false, 0, 1));
    }

    [Fact]
    public void Selected_Level_Returns_Matching_Properties_Text()
    {
        Skill active = Db.Find(ActiveId)!;
        Assert.True(active.HasLevels);
        Assert.NotEqual(active.TextAt(20), active.TextAt(1));
        Assert.Equal(active.Levels[19].Text, active.TextAt(20));

        Skill fixedSkill = Db.AllSkills.First(s => !s.HasLevels);
        Assert.Equal(fixedSkill.MaxLevel > 0 ? fixedSkill.TextAt(20) : string.Empty, fixedSkill.TextAt(20));
    }
}