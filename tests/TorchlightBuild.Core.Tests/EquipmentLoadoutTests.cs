using TorchlightBuild.Core.Equipment;
using Xunit;

namespace TorchlightBuild.Core.Tests;

public class EquipmentLoadoutTests
{
    private static readonly EquipmentDatabase Db = EquipmentDatabase.Default;

    [Fact]
    public void Initial_State_Has_Ten_Empty_Slots_And_Empty_Library()
    {
        var loadout = new EquipmentLoadout(Db);

        Assert.Equal(10, EquipmentLoadout.SlotCount);
        Assert.Equal(
            new[] { "武器1", "武器2", "头盔", "胸甲", "手套", "鞋子", "项链", "戒指1", "戒指2", "腰带" },
            EquipmentLoadout.SlotNames);

        Assert.Empty(loadout.Library);
        Assert.Equal(0, loadout.EquippedCount);
        for (int slot = 0; slot < EquipmentLoadout.SlotCount; slot++)
        {
            Assert.Null(loadout.GetEquipped(slot));
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => loadout.GetEquipped(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => loadout.GetEquipped(10));
        Assert.Throws<ArgumentOutOfRangeException>(() => EquipmentLoadout.SlotName(10));
    }

    [Fact]
    public void Add_Creates_Independent_Instances_And_Rejects_Unknown_Id()
    {
        var loadout = new EquipmentLoadout(Db);

        EquipmentInstance first = loadout.Add("claw");
        EquipmentInstance second = loadout.Add("claw");

        Assert.Equal("claw", first.Definition.Id);
        Assert.Equal("claw", second.Definition.Id);
        Assert.NotEqual(first.InstanceId, second.InstanceId);
        Assert.Equal(2, loadout.Library.Count);

        Assert.True(loadout.Remove(first.InstanceId));
        Assert.False(loadout.Remove(first.InstanceId));
        Assert.False(loadout.Remove("nope"));
        Assert.Single(loadout.Library);
        Assert.Equal(second.InstanceId, loadout.Library[0].InstanceId);

        Assert.Throws<ArgumentException>(() => loadout.Add("not-a-real-id"));
    }

    [Fact]
    public void Slot_Compatibility_Matches_Equipment_Categories()
    {
        Assert.True(EquipmentLoadout.IsCategoryAllowed(EquipmentLoadout.Weapon1Slot, EquipmentCategory.OneHand));
        Assert.True(EquipmentLoadout.IsCategoryAllowed(EquipmentLoadout.Weapon1Slot, EquipmentCategory.TwoHand));
        Assert.False(EquipmentLoadout.IsCategoryAllowed(EquipmentLoadout.Weapon1Slot, EquipmentCategory.Shield));

        Assert.True(EquipmentLoadout.IsCategoryAllowed(EquipmentLoadout.Weapon2Slot, EquipmentCategory.Shield));
        Assert.True(EquipmentLoadout.IsCategoryAllowed(EquipmentLoadout.Weapon2Slot, EquipmentCategory.OneHand));

        Assert.True(EquipmentLoadout.IsCategoryAllowed(EquipmentLoadout.HelmetSlot, EquipmentCategory.Head));
        Assert.False(EquipmentLoadout.IsCategoryAllowed(EquipmentLoadout.HelmetSlot, EquipmentCategory.Chest));

        Assert.True(EquipmentLoadout.IsCategoryAllowed(EquipmentLoadout.ChestSlot, EquipmentCategory.Chest));
        Assert.True(EquipmentLoadout.IsCategoryAllowed(EquipmentLoadout.GlovesSlot, EquipmentCategory.Gloves));
        Assert.True(EquipmentLoadout.IsCategoryAllowed(EquipmentLoadout.BootsSlot, EquipmentCategory.Boots));
        Assert.True(EquipmentLoadout.IsCategoryAllowed(EquipmentLoadout.NecklaceSlot, EquipmentCategory.Necklace));

        Assert.True(EquipmentLoadout.IsCategoryAllowed(EquipmentLoadout.Ring1Slot, EquipmentCategory.Ring));
        Assert.True(EquipmentLoadout.IsCategoryAllowed(EquipmentLoadout.Ring2Slot, EquipmentCategory.SpiritRing));
        Assert.False(EquipmentLoadout.IsCategoryAllowed(EquipmentLoadout.Ring1Slot, EquipmentCategory.Necklace));

        Assert.True(EquipmentLoadout.IsCategoryAllowed(EquipmentLoadout.BeltSlot, EquipmentCategory.Belt));
    }

    [Fact]
    public void Equip_Moves_From_Library_To_Slot_And_Swaps_Back_Without_Duplication()
    {
        var loadout = new EquipmentLoadout(Db);
        EquipmentInstance helmetA = loadout.Add("str-helmet");
        EquipmentInstance helmetB = loadout.Add("int-helmet");
        EquipmentInstance claw = loadout.Add("claw");

        Assert.True(loadout.Equip(helmetA.InstanceId, EquipmentLoadout.HelmetSlot));
        Assert.Same(helmetA, loadout.GetEquipped(EquipmentLoadout.HelmetSlot));
        Assert.DoesNotContain(loadout.Library, i => i.InstanceId == helmetA.InstanceId);
        Assert.Equal(2, loadout.Library.Count);

        // 换一件头盔：原头盔退回装备库
        Assert.True(loadout.Equip(helmetB.InstanceId, EquipmentLoadout.HelmetSlot));
        Assert.Same(helmetB, loadout.GetEquipped(EquipmentLoadout.HelmetSlot));
        Assert.Contains(loadout.Library, i => i.InstanceId == helmetA.InstanceId);
        Assert.DoesNotContain(loadout.Library, i => i.InstanceId == helmetB.InstanceId);
        Assert.Equal(2, loadout.Library.Count);
        Assert.Equal(1, loadout.EquippedCount);

        // 不相容部位不能装备：头盔放胸甲失败且不改变状态
        Assert.False(loadout.Equip(helmetA.InstanceId, EquipmentLoadout.ChestSlot));
        Assert.False(loadout.Equip(claw.InstanceId, EquipmentLoadout.HelmetSlot));
        Assert.False(loadout.Equip(helmetB.InstanceId, EquipmentLoadout.ChestSlot));

        // 卸下头盔回装备库
        EquipmentInstance? unequipped = loadout.Unequip(EquipmentLoadout.HelmetSlot);
        Assert.Same(helmetB, unequipped);
        Assert.Null(loadout.GetEquipped(EquipmentLoadout.HelmetSlot));
        Assert.Equal(3, loadout.Library.Count);
        Assert.Equal(0, loadout.EquippedCount);
        Assert.Null(loadout.Unequip(EquipmentLoadout.HelmetSlot));
    }

    [Fact]
    public void EquipAuto_Fills_Empty_Compatible_Slots_First_Then_Replaces()
    {
        var loadout = new EquipmentLoadout(Db);
        EquipmentInstance ring1 = loadout.Add("ring");
        EquipmentInstance ring2 = loadout.Add("ring");
        EquipmentInstance ring3 = loadout.Add("spirit-ring");

        Assert.True(loadout.EquipAuto(ring1.InstanceId));
        Assert.True(loadout.EquipAuto(ring2.InstanceId));
        Assert.Same(ring1, loadout.GetEquipped(EquipmentLoadout.Ring1Slot));
        Assert.Same(ring2, loadout.GetEquipped(EquipmentLoadout.Ring2Slot));

        // 两枚戒指槽已满，第三枚替换戒指1，旧的 ring1 回到装备库
        Assert.True(loadout.EquipAuto(ring3.InstanceId));
        Assert.Same(ring3, loadout.GetEquipped(EquipmentLoadout.Ring1Slot));
        Assert.Same(ring2, loadout.GetEquipped(EquipmentLoadout.Ring2Slot));
        Assert.Contains(loadout.Library, i => i.InstanceId == ring1.InstanceId);
    }

    [Fact]
    public void CandidatesForSlot_And_ClearLibrary_Filter_Correctly()
    {
        var loadout = new EquipmentLoadout(Db);
        loadout.Add("claw");
        loadout.Add("str-shield");
        loadout.Add("str-helmet");

        Assert.Single(loadout.CandidatesForSlot(EquipmentLoadout.HelmetSlot));
        Assert.Equal(2, loadout.CandidatesForSlot(EquipmentLoadout.Weapon2Slot).Count);
        Assert.Single(loadout.CandidatesForSlot(EquipmentLoadout.Weapon1Slot));

        loadout.ClearLibrary();
        Assert.Empty(loadout.Library);
    }
}
