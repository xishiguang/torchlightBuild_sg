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
    public void Equip_Keeps_Item_In_Library_And_Unequip_Does_Not_Duplicate()
    {
        var loadout = new EquipmentLoadout(Db);
        EquipmentInstance helmetA = loadout.Add("str-helmet");
        EquipmentInstance helmetB = loadout.Add("int-helmet");
        EquipmentInstance claw = loadout.Add("claw");

        Assert.True(loadout.Equip(helmetA.InstanceId, EquipmentLoadout.HelmetSlot));
        Assert.Same(helmetA, loadout.GetEquipped(EquipmentLoadout.HelmetSlot));
        Assert.Contains(loadout.Library, i => i.InstanceId == helmetA.InstanceId);
        Assert.Equal(3, loadout.Library.Count);
        Assert.Single(loadout.CandidatesForSlot(EquipmentLoadout.HelmetSlot), i => i.InstanceId == helmetA.InstanceId);

        // 换一件头盔：原头盔本来就在装备库，不会重复加回
        Assert.True(loadout.Equip(helmetB.InstanceId, EquipmentLoadout.HelmetSlot));
        Assert.Same(helmetB, loadout.GetEquipped(EquipmentLoadout.HelmetSlot));
        Assert.Equal(3, loadout.Library.Count);
        Assert.Single(loadout.Library, i => i.InstanceId == helmetA.InstanceId);
        Assert.Equal(1, loadout.EquippedCount);

        // 不相容部位不能装备：头盔放胸甲失败且不改变状态
        Assert.False(loadout.Equip(helmetA.InstanceId, EquipmentLoadout.ChestSlot));
        Assert.False(loadout.Equip(claw.InstanceId, EquipmentLoadout.HelmetSlot));
        Assert.False(loadout.Equip(helmetB.InstanceId, EquipmentLoadout.ChestSlot));

        // 卸下头盔：只清空槽位，装备库仍只有原来的 3 件
        EquipmentInstance? unequipped = loadout.Unequip(EquipmentLoadout.HelmetSlot);
        Assert.Same(helmetB, unequipped);
        Assert.Null(loadout.GetEquipped(EquipmentLoadout.HelmetSlot));
        Assert.Equal(3, loadout.Library.Count);
        Assert.Equal(0, loadout.EquippedCount);
        Assert.Null(loadout.Unequip(EquipmentLoadout.HelmetSlot));
    }

    [Fact]
    public void Priceless_Level100_Appends_Name_Allows_Pinnacle_And_Two_Base_Affixes()
    {
        var loadout = new EquipmentLoadout(Db);
        EquipmentInstance claw = loadout.Add("claw", 100);
        EquipmentAffixSet set = claw.AffixSet!;
        EquipmentAffixDefinition pin1 = set.Prefixes.First(a => a.Library == EquipmentAffixLibraryKind.Pinnacle);
        EquipmentAffixDefinition pin2 = set.Suffixes.First(a => a.Library == EquipmentAffixLibraryKind.Pinnacle);

        Assert.True(claw.IsPriceless);
        Assert.Equal($"{claw.Base.Name}（珍品）", claw.DisplayName);
        Assert.Equal(2, claw.MaxBaseAffixCount);
        Assert.True(claw.SetBaseAffix(0, set.BaseAffixes[0]));
        Assert.True(claw.SetBaseAffix(1, set.BaseAffixes[1]));
        Assert.True(claw.SetPrefix(0, pin1));
        Assert.True(claw.SetSuffix(0, pin2));
        Assert.Equal(2, claw.BaseAffixCount);
        Assert.True(claw.CanSave);

        // 降到 99：不再是珍品，名字去掉（珍品），至臻与基础词条全部清空且两个基础槽均拒绝写入
        claw.SetItemLevel(99);
        Assert.False(claw.IsPriceless);
        Assert.Equal(claw.Base.Name, claw.DisplayName);
        Assert.Equal(0, claw.MaxBaseAffixCount);
        Assert.Equal(0, claw.PinnacleCount);
        Assert.Equal(0, claw.BaseAffixCount);
        Assert.False(claw.SetPrefix(1, pin1));
        Assert.False(claw.SetSuffix(1, pin2));
        Assert.False(claw.SetBaseAffix(0, set.BaseAffixes[0]));
        Assert.False(claw.SetBaseAffix(1, set.BaseAffixes[1]));
        Assert.True(claw.CanSave);

        // 升回 100 恢复全部珍品能力
        claw.SetItemLevel(100);
        Assert.Equal($"{claw.Base.Name}（珍品）", claw.DisplayName);
        Assert.Equal(2, claw.MaxBaseAffixCount);
        Assert.True(claw.SetPrefix(1, pin1));
        Assert.True(claw.SetBaseAffix(0, set.BaseAffixes[0]));
        Assert.True(claw.SetBaseAffix(1, set.BaseAffixes[1]));
        Assert.True(claw.CanSave);
    }

    [Fact]
    public void TwoHand_In_Weapon1_Blocks_All_Items_In_Weapon2()
    {
        var loadout = new EquipmentLoadout(Db);
        EquipmentInstance claw = loadout.Add("claw");
        EquipmentInstance sword2h = loadout.Add("two-handed-sword");
        EquipmentInstance bow2h = loadout.Add("bow");
        EquipmentInstance shield = loadout.Add("str-shield");

        // 武器2先装备盾牌：武器1装上双手剑后，武器2的盾牌也会被自动卸下
        Assert.True(loadout.Equip(shield.InstanceId, EquipmentLoadout.Weapon2Slot));
        Assert.True(loadout.Equip(claw.InstanceId, EquipmentLoadout.Weapon2Slot));
        Assert.Equal(4, loadout.CandidatesForSlot(EquipmentLoadout.Weapon2Slot).Count);
        Assert.False(loadout.HasTwoHandInWeapon1);

        // 武器1装上双手剑：武器2原有的装备被自动卸下（仍留在装备库）
        Assert.True(loadout.Equip(sword2h.InstanceId, EquipmentLoadout.Weapon1Slot));
        Assert.True(loadout.HasTwoHandInWeapon1);
        Assert.Same(sword2h, loadout.GetEquipped(EquipmentLoadout.Weapon1Slot));
        Assert.Null(loadout.GetEquipped(EquipmentLoadout.Weapon2Slot));
        Assert.Equal(4, loadout.Library.Count);
        Assert.Contains(loadout.Library, i => ReferenceEquals(i, claw));

        // 武器2整槽不可选：候选为空，盾牌 / 单手 / 双手都不能装
        Assert.Empty(loadout.CandidatesForSlot(EquipmentLoadout.Weapon2Slot));
        Assert.False(loadout.CanEquip(claw.InstanceId, EquipmentLoadout.Weapon2Slot));
        Assert.False(loadout.CanEquip(bow2h.InstanceId, EquipmentLoadout.Weapon2Slot));
        Assert.False(loadout.CanEquip(shield.InstanceId, EquipmentLoadout.Weapon2Slot));
        Assert.False(loadout.Equip(claw.InstanceId, EquipmentLoadout.Weapon2Slot));
        Assert.False(loadout.Equip(bow2h.InstanceId, EquipmentLoadout.Weapon2Slot));
        Assert.False(loadout.Equip(shield.InstanceId, EquipmentLoadout.Weapon2Slot));
        Assert.Null(loadout.GetEquipped(EquipmentLoadout.Weapon2Slot));

        // 装备盾牌到武器2后再装双手武器到武器1：盾牌同样被自动卸下
        Assert.True(loadout.Unequip(EquipmentLoadout.Weapon1Slot) is not null);
        Assert.True(loadout.Equip(shield.InstanceId, EquipmentLoadout.Weapon2Slot));
        Assert.Same(shield, loadout.GetEquipped(EquipmentLoadout.Weapon2Slot));
        Assert.True(loadout.Equip(sword2h.InstanceId, EquipmentLoadout.Weapon1Slot));
        Assert.Null(loadout.GetEquipped(EquipmentLoadout.Weapon2Slot));

        // 卸下武器1的双手剑后恢复，可再装武器到武器2
        Assert.True(loadout.Unequip(EquipmentLoadout.Weapon1Slot) is not null);
        Assert.False(loadout.HasTwoHandInWeapon1);
        Assert.True(loadout.Equip(bow2h.InstanceId, EquipmentLoadout.Weapon2Slot));
        Assert.Same(bow2h, loadout.GetEquipped(EquipmentLoadout.Weapon2Slot));

        // 再次装上双手武器到武器1，会再次自动卸下武器2的武器；换成单手武器到武器1则解除限制
        Assert.True(loadout.Equip(sword2h.InstanceId, EquipmentLoadout.Weapon1Slot));
        Assert.Null(loadout.GetEquipped(EquipmentLoadout.Weapon2Slot));
        Assert.True(loadout.Equip(claw.InstanceId, EquipmentLoadout.Weapon1Slot));
        Assert.False(loadout.HasTwoHandInWeapon1);
        Assert.True(loadout.Equip(bow2h.InstanceId, EquipmentLoadout.Weapon2Slot));
        Assert.Same(bow2h, loadout.GetEquipped(EquipmentLoadout.Weapon2Slot));
    }

    [Fact]
    public void EquipAuto_Respects_TwoHand_Weapon2_Rule_And_Same_Instance_Moves_Cleanly()
    {
        var loadout = new EquipmentLoadout(Db);
        EquipmentInstance claw = loadout.Add("claw");
        EquipmentInstance bow2h = loadout.Add("bow");
        EquipmentInstance dagger = loadout.Add("dagger");

        // 装备库自动穿戴双手弓：放入武器1
        Assert.True(loadout.EquipAuto(bow2h.InstanceId));
        Assert.Same(bow2h, loadout.GetEquipped(EquipmentLoadout.Weapon1Slot));

        // 自动穿戴单手爪：武器2被双手弓限制，回到武器1替换双手弓（不会违规放进武器2）
        Assert.True(loadout.EquipAuto(claw.InstanceId));
        Assert.Same(claw, loadout.GetEquipped(EquipmentLoadout.Weapon1Slot));
        Assert.Null(loadout.GetEquipped(EquipmentLoadout.Weapon2Slot));

        // 再装双手弓到武器1清掉武器2单手匕首
        Assert.True(loadout.Equip(dagger.InstanceId, EquipmentLoadout.Weapon2Slot));
        Assert.True(loadout.EquipAuto(bow2h.InstanceId));
        Assert.Same(bow2h, loadout.GetEquipped(EquipmentLoadout.Weapon1Slot));
        Assert.Null(loadout.GetEquipped(EquipmentLoadout.Weapon2Slot));

        // 双手弓在武器2时，移到武器1不会误清自己之外的槽位
        loadout.Unequip(EquipmentLoadout.Weapon1Slot);
        Assert.True(loadout.Equip(bow2h.InstanceId, EquipmentLoadout.Weapon2Slot));
        Assert.True(loadout.Equip(bow2h.InstanceId, EquipmentLoadout.Weapon1Slot));
        Assert.Same(bow2h, loadout.GetEquipped(EquipmentLoadout.Weapon1Slot));
        Assert.Null(loadout.GetEquipped(EquipmentLoadout.Weapon2Slot));
    }

    [Fact]
    public void Same_OneHand_Weapon_Can_Occupy_Both_Weapon_Slots_And_Remove_Unequips_Both()
    {
        var loadout = new EquipmentLoadout(Db);
        EquipmentInstance claw = loadout.Add("claw");
        EquipmentInstance ring = loadout.Add("ring");

        // 同一把单手武器先装武器1再装武器2：武器1不再被顶掉，两个武器槽同时引用同一实例
        Assert.True(loadout.Equip(claw.InstanceId, EquipmentLoadout.Weapon1Slot));
        Assert.True(loadout.CanEquip(claw.InstanceId, EquipmentLoadout.Weapon2Slot));
        Assert.True(loadout.Equip(claw.InstanceId, EquipmentLoadout.Weapon2Slot));
        Assert.Same(claw, loadout.GetEquipped(EquipmentLoadout.Weapon1Slot));
        Assert.Same(claw, loadout.GetEquipped(EquipmentLoadout.Weapon2Slot));
        Assert.Equal(2, loadout.EquippedCount);
        Assert.Single(loadout.Library, i => i.InstanceId == claw.InstanceId);
        Assert.Contains(claw, loadout.CandidatesForSlot(EquipmentLoadout.Weapon1Slot));
        Assert.Contains(claw, loadout.CandidatesForSlot(EquipmentLoadout.Weapon2Slot));

        // 选「无」只卸下武器2，武器1仍保留
        Assert.NotNull(loadout.Unequip(EquipmentLoadout.Weapon2Slot));
        Assert.Same(claw, loadout.GetEquipped(EquipmentLoadout.Weapon1Slot));
        Assert.Null(loadout.GetEquipped(EquipmentLoadout.Weapon2Slot));

        // 从装备库移除则两个槽位同步卸下
        Assert.True(loadout.Equip(claw.InstanceId, EquipmentLoadout.Weapon2Slot));
        Assert.True(loadout.Equip(ring.InstanceId, EquipmentLoadout.Ring1Slot));
        Assert.True(loadout.Remove(claw.InstanceId));
        Assert.Null(loadout.GetEquipped(EquipmentLoadout.Weapon1Slot));
        Assert.Null(loadout.GetEquipped(EquipmentLoadout.Weapon2Slot));
        Assert.DoesNotContain(loadout.Library, i => i.InstanceId == claw.InstanceId);
        Assert.Same(ring, loadout.GetEquipped(EquipmentLoadout.Ring1Slot));
    }

    [Fact]
    public void TwoHand_And_Other_Instances_Still_Cannot_Share_Slots()
    {
        var loadout = new EquipmentLoadout(Db);
        EquipmentInstance bow2h = loadout.Add("bow");
        EquipmentInstance ring = loadout.Add("ring");
        EquipmentInstance dagger = loadout.Add("dagger");

        // 双手武器不能同时占武器1与武器2（武器1持双手武器时武器2禁止武器；反向从武器2移入武器1也会自动移动而非共享）
        Assert.True(loadout.Equip(bow2h.InstanceId, EquipmentLoadout.Weapon2Slot));
        Assert.True(loadout.Equip(bow2h.InstanceId, EquipmentLoadout.Weapon1Slot));
        Assert.Same(bow2h, loadout.GetEquipped(EquipmentLoadout.Weapon1Slot));
        Assert.Null(loadout.GetEquipped(EquipmentLoadout.Weapon2Slot));
        Assert.False(loadout.Equip(bow2h.InstanceId, EquipmentLoadout.Weapon2Slot));
        Assert.False(EquipmentLoadout.CanShareInstanceBetweenSlots(bow2h, EquipmentLoadout.Weapon2Slot, EquipmentLoadout.Weapon1Slot));
        Assert.True(EquipmentLoadout.CanShareInstanceBetweenSlots(dagger, EquipmentLoadout.Weapon2Slot, EquipmentLoadout.Weapon1Slot));

        // 非武器配对（戒指1 / 戒指2）仍不共享同一实例
        Assert.True(loadout.Equip(ring.InstanceId, EquipmentLoadout.Ring1Slot));
        Assert.True(loadout.Equip(ring.InstanceId, EquipmentLoadout.Ring2Slot));
        Assert.Null(loadout.GetEquipped(EquipmentLoadout.Ring1Slot));
        Assert.Same(ring, loadout.GetEquipped(EquipmentLoadout.Ring2Slot));
    }

    [Fact]
    public void EquipAuto_Same_OneHand_Fills_Other_Empty_Weapon_Slot_Without_Replacing_Occupied_One()
    {
        var loadout = new EquipmentLoadout(Db);
        EquipmentInstance claw = loadout.Add("claw");
        EquipmentInstance dagger = loadout.Add("dagger");
        EquipmentInstance bow2h = loadout.Add("bow");

        Assert.True(loadout.EquipAuto(claw.InstanceId));
        Assert.Same(claw, loadout.GetEquipped(EquipmentLoadout.Weapon1Slot));
        Assert.Null(loadout.GetEquipped(EquipmentLoadout.Weapon2Slot));

        // 再次自动穿戴同一把单手武器：武器2为空时补入武器2
        Assert.True(loadout.EquipAuto(claw.InstanceId));
        Assert.Same(claw, loadout.GetEquipped(EquipmentLoadout.Weapon1Slot));
        Assert.Same(claw, loadout.GetEquipped(EquipmentLoadout.Weapon2Slot));

        // 两个槽位都已装同一把时保持不变
        Assert.True(loadout.EquipAuto(claw.InstanceId));
        Assert.Same(claw, loadout.GetEquipped(EquipmentLoadout.Weapon1Slot));
        Assert.Same(claw, loadout.GetEquipped(EquipmentLoadout.Weapon2Slot));

        // 另一武器槽已装别的武器时不自动顶掉
        loadout.Unequip(EquipmentLoadout.Weapon2Slot);
        Assert.True(loadout.Equip(dagger.InstanceId, EquipmentLoadout.Weapon2Slot));
        Assert.True(loadout.EquipAuto(claw.InstanceId));
        Assert.Same(claw, loadout.GetEquipped(EquipmentLoadout.Weapon1Slot));
        Assert.Same(dagger, loadout.GetEquipped(EquipmentLoadout.Weapon2Slot));

        // 武器1装入双手武器会自动卸下武器2武器；之后武器2被规则禁止装武器，单手武器自动穿戴也不会违规补入武器2
        Assert.True(loadout.Equip(bow2h.InstanceId, EquipmentLoadout.Weapon1Slot));
        Assert.Null(loadout.GetEquipped(EquipmentLoadout.Weapon2Slot));
        Assert.True(loadout.EquipAuto(dagger.InstanceId));
        Assert.Same(dagger, loadout.GetEquipped(EquipmentLoadout.Weapon1Slot));
        Assert.Null(loadout.GetEquipped(EquipmentLoadout.Weapon2Slot));
    }

    [Fact]
    public void Rarity_Defaults_To_Crafted_Pink_And_Supports_Legendary_Dark_Gold()
    {
        var loadout = new EquipmentLoadout(Db);
        EquipmentInstance crafted = loadout.Add("claw");
        Assert.Equal(EquipmentRarity.Crafted, crafted.Rarity);
        Assert.Equal("#F07AC8", crafted.Rarity.ColorHex());
        Assert.Equal("打造", crafted.Rarity.DisplayName());

        crafted.SetRarity(EquipmentRarity.Legendary);
        Assert.Equal(EquipmentRarity.Legendary, crafted.Rarity);
        Assert.Equal("#C89B3C", crafted.Rarity.ColorHex());
        Assert.Equal("传奇", crafted.Rarity.DisplayName());
    }

    [Fact]
    public void EquipAutoIfSlotEmpty_EquipsOnlyIntoEmptyCompatibleSlot_WithoutReplacing()
    {
        var loadout = new EquipmentLoadout(Db);
        EquipmentInstance claw1 = loadout.Add("claw");
        EquipmentInstance dagger = loadout.Add("dagger");
        EquipmentInstance claw2 = loadout.Add("claw");
        EquipmentInstance bow = loadout.Add("bow");

        // 武器1为空：直接装备到武器1
        Assert.True(loadout.EquipAutoIfSlotEmpty(claw1.InstanceId));
        Assert.Same(claw1, loadout.GetEquipped(EquipmentLoadout.Weapon1Slot));
        Assert.Null(loadout.GetEquipped(EquipmentLoadout.Weapon2Slot));

        // 武器1已占用、武器2为空：放入武器2，不顶掉武器1
        Assert.True(loadout.EquipAutoIfSlotEmpty(dagger.InstanceId));
        Assert.Same(claw1, loadout.GetEquipped(EquipmentLoadout.Weapon1Slot));
        Assert.Same(dagger, loadout.GetEquipped(EquipmentLoadout.Weapon2Slot));

        // 两个武器槽都已占用：返回 false 且不替换已有装备
        Assert.False(loadout.EquipAutoIfSlotEmpty(claw2.InstanceId));
        Assert.Same(claw1, loadout.GetEquipped(EquipmentLoadout.Weapon1Slot));
        Assert.Same(dagger, loadout.GetEquipped(EquipmentLoadout.Weapon2Slot));

        // 双手武器：任一武器槽有装备即视为对应位置已占用，不自动装也不顶掉武器2
        Assert.False(loadout.EquipAutoIfSlotEmpty(bow.InstanceId));
        Assert.Same(claw1, loadout.GetEquipped(EquipmentLoadout.Weapon1Slot));
        Assert.Same(dagger, loadout.GetEquipped(EquipmentLoadout.Weapon2Slot));

        // 戒指空槽依次自动装备；两槽已满后第三枚不替换（与 EquipAuto 的替换行为不同）
        EquipmentInstance ring1 = loadout.Add("ring");
        EquipmentInstance ring2 = loadout.Add("ring");
        EquipmentInstance ring3 = loadout.Add("ring");
        Assert.True(loadout.EquipAutoIfSlotEmpty(ring1.InstanceId));
        Assert.True(loadout.EquipAutoIfSlotEmpty(ring2.InstanceId));
        Assert.False(loadout.EquipAutoIfSlotEmpty(ring3.InstanceId));
        Assert.Same(ring1, loadout.GetEquipped(EquipmentLoadout.Ring1Slot));
        Assert.Same(ring2, loadout.GetEquipped(EquipmentLoadout.Ring2Slot));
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

    [Fact]
    public void New_Instance_Has_Specific_Base_Inherent_Two_Empty_Base_And_Three_Crafted_Slots()
    {
        var loadout = new EquipmentLoadout(Db);
        EquipmentInstance claw = loadout.Add("claw");
        EquipmentAffixSet affixSet = EquipmentAffixDatabase.Default.Find("claw")!;

        Assert.Equal(affixSet, claw.AffixSet);
        Assert.NotNull(claw.Base);
        Assert.Equal("claw", claw.Base.TypeId);
        Assert.Same(claw.Base.InherentAffixes, claw.InherentAffixes);
        Assert.Equal(2, claw.BaseAffixes.Count);
        Assert.All(claw.BaseAffixes, b => Assert.Null(b));
        Assert.Equal(0, claw.BaseAffixCount);

        Assert.Equal(3, claw.Prefixes.Count);
        Assert.Equal(3, claw.Suffixes.Count);
        Assert.All(claw.Prefixes, p => Assert.Null(p));
        Assert.All(claw.Suffixes, s => Assert.Null(s));
        Assert.Equal(0, claw.PrefixCount);
        Assert.Equal(0, claw.SuffixCount);
    }

    [Fact]
    public void Prefix_And_Suffix_Slots_Are_Limited_To_Three_And_Match_Category_And_Affix_Set()
    {
        var loadout = new EquipmentLoadout(Db);
        EquipmentInstance claw = loadout.Add("claw");
        EquipmentAffixSet clawSet = claw.AffixSet!;
        EquipmentAffixSet otherSet = EquipmentAffixDatabase.Default.Find("str-shield")!;

        // 正确放入 3 条前缀（来自 claw 前缀池），并指定 T 阶
        for (int i = 0; i < 3; i++)
        {
            Assert.True(claw.SetPrefix(i, clawSet.Prefixes[i], "1"));
            Assert.Equal("1", claw.Prefixes[i]!.Tier.Tier);
        }

        Assert.Equal(3, claw.PrefixCount);
        // 第 4 个前缀槽不存在（索引越界）→ 拒绝
        Assert.False(claw.SetPrefix(3, clawSet.Prefixes[3]));
        Assert.False(claw.SetPrefix(-1, clawSet.Prefixes[3]));

        // 后缀不能放进前缀槽，其他装备类型的前缀也不能放入 claw
        Assert.False(claw.SetPrefix(0, clawSet.Suffixes[0]));
        Assert.False(claw.SetPrefix(0, otherSet.Prefixes[0]));

        // 已占用的前缀槽可直接替换为新前缀；也可清空
        Assert.True(claw.SetPrefix(1, clawSet.Prefixes[5])); // 默认 T1（无 T1 时取最好档）
        Assert.Equal(clawSet.Prefixes[5].DefaultTier.Tier, claw.Prefixes[1]!.Tier.Tier);
        Assert.Equal("1", claw.Prefixes[1]!.Tier.Tier);
        Assert.True(claw.ClearPrefix(1));
        Assert.Null(claw.Prefixes[1]);
        Assert.Equal(2, claw.PrefixCount);

        // 后缀同理
        for (int i = 0; i < 3; i++)
        {
            Assert.True(claw.SetSuffix(i, clawSet.Suffixes[i]));
        }

        Assert.Equal(3, claw.SuffixCount);
        Assert.False(claw.SetSuffix(3, clawSet.Suffixes[3]));
        Assert.False(claw.SetSuffix(0, clawSet.Prefixes[0]));
        Assert.False(claw.SetSuffix(0, otherSet.Suffixes[0]));
        Assert.False(claw.SetSuffix(0, clawSet.Suffixes[0], "99")); // 不存在的 T 阶

        // 切换 T 阶
        EquipmentAffixTier t5 = claw.Suffixes[0]!.Affix.Tiers.Last(t => t.Tier == "5");
        Assert.True(claw.SetSuffixTier(0, t5));
        Assert.Equal("5", claw.Suffixes[0]!.Tier.Tier);
        Assert.False(claw.SetSuffixTier(1, t5)); // 空槽或不同词缀的 T 阶不可直接设置
    }

    [Fact]
    public void Base_Affix_Can_Be_Changed_Only_From_Own_Base_Pool_And_Survives_Equip()
    {
        var loadout = new EquipmentLoadout(Db);
        EquipmentInstance claw = loadout.Add("claw");
        EquipmentAffixSet clawSet = claw.AffixSet!;
        EquipmentAffixDefinition secondBase = clawSet.BaseAffixes[1];

        Assert.True(claw.SetBaseAffix(secondBase));
        Assert.Equal(secondBase.Id, claw.BaseAffix!.Affix.Id);
        Assert.False(claw.SetBaseAffix(clawSet.Prefixes[0]));
        Assert.False(claw.SetBaseAffix(EquipmentAffixDatabase.Default.Find("str-helmet")!.BaseAffixes[0]));

        claw.SetPrefix(0, clawSet.Prefixes[0]);
        Assert.True(loadout.Equip(claw.InstanceId, EquipmentLoadout.Weapon1Slot));
        EquipmentInstance equipped = loadout.GetEquipped(EquipmentLoadout.Weapon1Slot)!;
        Assert.Same(claw, equipped);
        Assert.Equal(secondBase.Id, equipped.BaseAffix!.Affix.Id);
        Assert.Equal(1, equipped.PrefixCount);
    }

    [Fact]
    public void DefaultTier_Is_T1_For_Crafted_And_BestTier_For_Base_And_Fallback_When_No_T1()
    {
        var loadout = new EquipmentLoadout(Db);
        EquipmentInstance claw = loadout.Add("claw");
        EquipmentAffixSet set = claw.AffixSet!;
        EquipmentAffixDatabase db = EquipmentAffixDatabase.Default;

        // 绝大多数前后缀默认档即 T1，且 SetPrefix / SetSuffix 默认写入 T1
        EquipmentAffixDefinition prefix = set.Prefixes.First(a => a.FindTier("1") is not null);
        EquipmentAffixDefinition suffix = set.Suffixes.First(a => a.FindTier("1") is not null);
        Assert.Equal("1", prefix.DefaultTier.Tier);
        Assert.Equal("1", suffix.DefaultTier.Tier);
        Assert.True(claw.SetPrefix(0, prefix));
        Assert.True(claw.SetSuffix(0, suffix));
        Assert.Equal("1", claw.Prefixes[0]!.Tier.Tier);
        Assert.Equal("1", claw.Suffixes[0]!.Tier.Tier);
        Assert.Equal(prefix.DefaultTier.Text, claw.Prefixes[0]!.Text);

        // 没有 T1 的前后缀回退到最好档
        EquipmentAffixDefinition noT1Prefix = db.AllAffixes.FirstOrDefault(a =>
            a.Category == EquipmentAffixCategory.Prefix && a.FindTier("1") is null)!;
        Assert.NotNull(noT1Prefix);
        Assert.Same(noT1Prefix.BestTier, noT1Prefix.DefaultTier);

        EquipmentAffixDefinition noT1Suffix = db.AllAffixes.First(a =>
            a.Category == EquipmentAffixCategory.Suffix && a.FindTier("1") is null);
        Assert.Same(noT1Suffix.BestTier, noT1Suffix.DefaultTier);

        // 基础词缀 / 显式指定其他 T 阶不受影响
        Assert.Same(set.BaseAffixes[0].BestTier, set.BaseAffixes[0].DefaultTier);
        Assert.True(claw.SetPrefix(0, prefix, "3")); // 同槽位换 T 阶允许
        Assert.Equal("3", claw.Prefixes[0]!.Tier.Tier);
        Assert.False(claw.SetPrefix(1, prefix, "3")); // 同一词缀即使不同 T 阶也不能放入第二个槽位
        Assert.Null(claw.Prefixes[1]);
    }

    [Fact]
    public void ItemLevel_Defaults_To_100_And_Filters_Available_Tiers_And_Default_Tier()
    {
        var loadout = new EquipmentLoadout(Db);
        EquipmentInstance claw = loadout.Add("claw");
        Assert.Equal(EquipmentInstance.DefaultItemLevel, 100);
        Assert.Equal(100, claw.ItemLevel);

        EquipmentAffixDefinition prefix = claw.AffixSet!.Prefixes.First(a =>
            a.FindTier("1") is { Level: 86 } && a.FindTier("2") is { Level: 82 } && a.FindTier("3") is { Level: 76 });

        // 物品等级 100：可选档只包含 Lv ≤ 100，默认 T1
        Assert.Equal("1", prefix.DefaultTierForItemLevel(100)!.Tier);
        Assert.True(claw.SetPrefix(0, prefix));
        Assert.Equal("1", claw.Prefixes[0]!.Tier.Tier);

        // 物品等级 80：T1（Lv.86）与 T2（Lv.82）都不可出，默认取当前最高可出档 T3（Lv.76）
        claw.SetItemLevel(80);
        Assert.Equal(80, claw.ItemLevel);
        Assert.All(prefix.AvailableTiers(80), t => Assert.True(t.Level <= 80));
        Assert.DoesNotContain(prefix.AvailableTiers(80), t => t.Tier is "0+" or "0" or "1" or "2");
        Assert.Equal("3", prefix.DefaultTierForItemLevel(80)!.Tier);
        Assert.True(claw.SetPrefix(0, prefix));
        Assert.Equal("3", claw.Prefixes[0]!.Tier.Tier);

        // 显式指定未解锁的 T1 或切换到 T1 均被拒绝
        Assert.False(claw.SetPrefix(0, prefix, "1"));
        Assert.False(claw.SetPrefixTier(0, prefix.FindTier("1")!));
        Assert.False(claw.SetPrefixTier(0, prefix.FindTier("2")!));

        // 物品等级 50：默认取当前最高可出档（Lv ≤ 50 中最好的一档）
        claw.SetItemLevel(50);
        EquipmentAffixTier expectedAt50 = prefix.Tiers.First(t => t.Level <= 50);
        Assert.Equal(expectedAt50.Tier, prefix.DefaultTierForItemLevel(50)!.Tier);
        Assert.True(claw.SetPrefix(0, prefix));
        Assert.Equal(expectedAt50.Tier, claw.Prefixes[0]!.Tier.Tier);
    }

    [Fact]
    public void SetItemLevel_Clamps_Existing_Choices_And_Clears_Affixes_Not_Rollable_At_Low_Level()
    {
        var loadout = new EquipmentLoadout(Db);
        EquipmentAffixDatabase affixDb = EquipmentAffixDatabase.Default;
        var highLevelOnly = Db.Equipments
            .Select(def => (def, affix: affixDb.Find(def.Id)!.Prefixes.FirstOrDefault(a => a.Tiers.Min(t => t.Level) >= 80)))
            .First(x => x.affix is not null);

        EquipmentInstance instance = loadout.Add(highLevelOnly.def.Id, 100);
        EquipmentAffixSet set = instance.AffixSet!;
        EquipmentAffixDefinition normal = set.Prefixes.First(a => a.FindTier("1") is { Level: 86 });
        Assert.True(instance.SetPrefix(0, normal)); // T1
        Assert.True(instance.SetPrefix(1, highLevelOnly.affix!)); // 全部档位 Lv ≥ 80

        instance.SetItemLevel(50);
        // 槽 0 的普通词缀未解锁 T1，自动收敛到当前默认最高可出档；槽 1 完全不可出，清空
        Assert.NotNull(instance.Prefixes[0]);
        Assert.Equal(normal.DefaultTierForItemLevel(50)!.Tier, instance.Prefixes[0]!.Tier.Tier);
        Assert.Null(instance.Prefixes[1]);
        Assert.Equal(1, instance.PrefixCount);

        // 再升回 100：T1 已解锁，默认再选仍为 T1；已存在的 T 阶若仍可用则保留
        instance.SetItemLevel(100);
        Assert.False(instance.SetPrefix(1, normal)); // 槽 0 仍占用 normal，不可重复放入槽 1
        instance.ClearPrefix(0);
        Assert.True(instance.SetPrefix(1, normal));
        Assert.Equal("1", instance.Prefixes[1]!.Tier.Tier);
        instance.SetItemLevel(90);
        Assert.Equal("1", instance.Prefixes[1]!.Tier.Tier);

        // 非珍品（物品等级 < 100）不可选基础词条：降到非 100 时两槽均清空并拒绝写入
        instance.SetItemLevel(100);
        Assert.True(instance.SetBaseAffix(1, set.BaseAffixes[0]));
        instance.SetItemLevel(1);
        Assert.Null(instance.BaseAffixes[0]);
        Assert.Null(instance.BaseAffixes[1]);
        Assert.Equal(0, instance.BaseAffixCount);
        Assert.False(instance.SetBaseAffix(0, set.BaseAffixes[1]));
        Assert.False(instance.SetBaseAffix(1, set.BaseAffixes[1]));
    }

    [Fact]
    public void ItemLevel_Outside_Range_Is_Rejected()
    {
        var loadout = new EquipmentLoadout(Db);
        Assert.Throws<ArgumentOutOfRangeException>(() => loadout.Add("claw", 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => loadout.Add("claw", 101));

        EquipmentInstance claw = loadout.Add("claw", 75);
        Assert.Equal(75, claw.ItemLevel);
        Assert.Throws<ArgumentOutOfRangeException>(() => claw.SetItemLevel(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => claw.SetItemLevel(101));
        Assert.Equal(75, claw.ItemLevel);
    }

    [Fact]
    public void Same_Affix_Cannot_Be_Put_Into_Two_Slots_Even_With_Different_Tiers()
    {
        var loadout = new EquipmentLoadout(Db);
        EquipmentInstance claw = loadout.Add("claw");
        EquipmentAffixSet set = claw.AffixSet!;
        EquipmentAffixDefinition prefix = set.Prefixes.First(a => a.FindTier("1") is not null && a.FindTier("2") is not null);

        Assert.True(claw.SetPrefix(0, prefix, "1"));
        Assert.True(claw.IsAffixSelectedElsewhere(prefix, EquipmentAffixCategory.Prefix, 1));
        Assert.False(claw.IsAffixSelectedElsewhere(prefix, EquipmentAffixCategory.Prefix, 0)); // 当前槽位自身不算重复
        Assert.Equal("前缀 1", claw.FindAffixOccupiedSlotLabel(prefix, EquipmentAffixCategory.Prefix, 1));

        // 不同 T 阶、另一个前缀槽也拒绝；原槽位保持不变
        Assert.False(claw.SetPrefix(1, prefix, "2"));
        Assert.False(claw.SetPrefix(2, prefix));
        Assert.Null(claw.Prefixes[1]);
        Assert.Equal("1", claw.Prefixes[0]!.Tier.Tier);
        Assert.Equal(1, claw.PrefixCount);

        // 当前槽位自身换 T 阶允许
        Assert.True(claw.SetPrefix(0, prefix, "2"));
        Assert.Equal("2", claw.Prefixes[0]!.Tier.Tier);

        // 清空原槽位后即可在其他槽位选择
        Assert.True(claw.ClearPrefix(0));
        Assert.Null(claw.FindAffixOccupiedSlotLabel(prefix, EquipmentAffixCategory.Prefix, 1));
        Assert.True(claw.SetPrefix(1, prefix, "2"));

        // 后缀槽、基础词条槽同理
        EquipmentAffixDefinition suffix = set.Suffixes[0];
        Assert.True(claw.SetSuffix(0, suffix));
        Assert.False(claw.SetSuffix(1, suffix));
        Assert.True(claw.SetPrefixTier(1, prefix.FindTier("1")!)); // 切回已选词缀的其它档位不影响去重

        EquipmentAffixDefinition baseAffix = set.BaseAffixes[0];
        Assert.True(claw.SetBaseAffix(0, baseAffix));
        Assert.False(claw.SetBaseAffix(1, baseAffix));
        Assert.Equal("基础词条 1", claw.FindAffixOccupiedSlotLabel(baseAffix, EquipmentAffixCategory.Base, 1));
        Assert.True(claw.CanSave);
    }

    [Fact]
    public void Same_Template_Across_Base_And_Crafted_Pools_Does_Not_Conflict()
    {
        var loadout = new EquipmentLoadout(Db);
        EquipmentInstance helmet = loadout.Add("str-helmet");
        EquipmentAffixSet set = helmet.AffixSet!;

        // 力量头部「基础词条池」与「前缀池」都有模板为「# 力量」的词缀（不同 modifierId）
        EquipmentAffixDefinition baseStrength = set.BaseAffixes.First(a => a.Template == "# 力量");
        EquipmentAffixDefinition prefixStrength = set.Prefixes.First(a => a.Template == "# 力量");
        Assert.NotEqual(baseStrength.Id, prefixStrength.Id);

        // 用户口径：词条不冲突，基础 / 固有 / 前缀 / 后缀 / 序列互不影响
        Assert.True(helmet.SetBaseAffix(0, baseStrength));
        Assert.True(helmet.SetPrefix(0, prefixStrength));
        Assert.Null(helmet.FindAffixOccupiedSlotLabel(prefixStrength, EquipmentAffixCategory.Base, 0));
        Assert.Null(helmet.FindAffixOccupiedSlotLabel(baseStrength, EquipmentAffixCategory.Prefix, 0));
        // 同类别内仍保持去重
        Assert.Equal("基础词条 1", helmet.FindAffixOccupiedSlotLabel(baseStrength, EquipmentAffixCategory.Base, 1));
        Assert.Equal("前缀 1", helmet.FindAffixOccupiedSlotLabel(prefixStrength, EquipmentAffixCategory.Prefix, 1));

        Assert.True(helmet.ClearBaseAffix(0));
        Assert.True(helmet.SetPrefix(0, prefixStrength));
        Assert.True(helmet.SetBaseAffix(1, baseStrength)); // 反向同样允许
        Assert.Empty(helmet.ValidateCraftLimits());
        Assert.True(helmet.CanSave);
    }

    [Fact]
    public void No_T1_Affix_At_ItemLevel_100_Falls_Back_To_Best_Available_Tier()
    {
        EquipmentAffixDefinition noT1 = EquipmentAffixDatabase.Default.AllAffixes
            .First(a => a.Category == EquipmentAffixCategory.Prefix && a.FindTier("1") is null);
        EquipmentAffixTier? expected = noT1.Tiers.FirstOrDefault(t => t.Level <= 100);
        Assert.Equal(expected, noT1.DefaultTierForItemLevel(100));
    }

    [Fact]
    public void Roll_Range_Enumerates_Values_And_Computes_Ratios()
    {
        var intRange = new EquipmentAffixRange(23, 25, true);
        Assert.True(intRange.HasRange);
        Assert.Equal(new double[] { 23, 24, 25 }, intRange.RollValues());
        Assert.Equal(0.5, intRange.RatioForValue(24));
        Assert.Equal(25, intRange.ValueAt(1));

        var negRange = new EquipmentAffixRange(-11, -10, true);
        Assert.Equal(new double[] { -11, -10 }, negRange.RollValues());

        var fixedRange = new EquipmentAffixRange(4, 4, false);
        Assert.False(fixedRange.HasRange);
        Assert.Empty(fixedRange.RollValues());

        var decimalRange = new EquipmentAffixRange(0.28, 0.3, false);
        Assert.Contains(0.3, decimalRange.RollValues());
        Assert.All(decimalRange.RollValues(), v => Assert.InRange(v, 0.28, 0.3));
    }

    [Fact]
    public void Tier_TextForValues_Formats_Single_Multi_And_Negative_Ranges()
    {
        var single = new EquipmentAffixTier("1", "m1", "+(23-25)% 生命返还", new[] { new EquipmentAffixRange(23, 25, true) });
        Assert.Equal("+25% 生命返还", single.TextForValues(null)); // 默认满值
        Assert.Equal("+24% 生命返还", single.TextForValues(new double[] { 24 }));
        Assert.Equal("+23% 生命返还", single.TextForValues(new double[] { 10 })); // 越界钳制到下限

        var multi = new EquipmentAffixTier("1", "m2", "攻击附加 (10-13) - (14-19) 点物理伤害",
            new[] { new EquipmentAffixRange(10, 13, false), new EquipmentAffixRange(14, 19, false) });
        Assert.Equal("攻击附加 11 - 16 点物理伤害", multi.TextForValues(new double[] { 11, 16 }));
        Assert.Equal("攻击附加 12 - 19 点物理伤害", multi.TextForValues(new double[] { 12 })); // 缺省第二项取上限

        var neg = new EquipmentAffixTier("1", "m3", "+(71-74)% 该装备攻击速度；额外 (-11--10)% 攻击伤害",
            new[] { new EquipmentAffixRange(71, 74, true), new EquipmentAffixRange(-11, -10, true) });
        Assert.Equal("+72% 该装备攻击速度；额外 -11% 攻击伤害", neg.TextForValues(new double[] { 72, -11 }));

        // 文本中固定值不带括号时，波动区间仍能精确替换
        var partialFixed = new EquipmentAffixTier("1", "m4", "该装备附加 4 - (5-7) 点物理伤害",
            new[] { new EquipmentAffixRange(4, 4, false), new EquipmentAffixRange(5, 7, false) });
        Assert.Equal("该装备附加 4 - 6 点物理伤害", partialFixed.TextForValues(new double[] { 4, 6 }));
    }

    [Fact]
    public void Equipment_RollValues_Default_To_Max_Persist_And_Isolate_Between_Copies()
    {
        var loadout = new EquipmentLoadout();
        EquipmentInstance draft = loadout.CreateDraft(EquipmentBaseDatabase.Default.ByTypeId("claw")[0], 100);
        EquipmentAffixSet set = draft.AffixSet!;
        EquipmentAffixDefinition affix = set.Prefixes.First(a => a.DefaultTierForItemLevel(100)?.HasRange == true);
        EquipmentAffixTier tier = affix.DefaultTierForItemLevel(100)!;
        int rangeIndex = tier.Ranges.ToList().FindIndex(r => r.HasRange);
        EquipmentAffixRange range = tier.Ranges[rangeIndex];
        double minOption = range.RollValues().First();

        // 默认满值
        Assert.True(draft.SetPrefix(0, affix, tier.Tier));
        EquipmentAffixChoice choice = draft.Prefixes[0]!;
        Assert.Equal(range.Max, choice.RollValues[rangeIndex]);
        Assert.Equal(tier.Text, choice.Text);
        Assert.Equal(tier.TextForValues(choice.RollValues), choice.DisplayText);

        // 指定非满 roll 值入槽
        Assert.True(draft.SetPrefix(0, affix, tier.Tier, new[] { minOption }));
        Assert.Equal(minOption, draft.Prefixes[0]!.RollValues[rangeIndex]);
        Assert.Contains(EquipmentAffixRange.FormatNumber(minOption), draft.Prefixes[0]!.DisplayText);
        Assert.DoesNotContain("(" + EquipmentAffixRange.FormatNumber(range.Min), draft.Prefixes[0]!.DisplayText);

        // SetRollValues 更新已入槽词缀
        double midOption = range.RollValues().Count > 2 ? range.RollValues()[1] : range.Min;
        Assert.True(draft.SetRollValues(EquipmentAffixCategory.Prefix, 0, new[] { midOption }));
        Assert.Equal(midOption, draft.Prefixes[0]!.RollValues[rangeIndex]);

        // 副本改 roll 不影响原实例，保存入库后保留 roll
        EquipmentInstance copy = draft.CreateCopy("copy");
        Assert.True(copy.SetRollValues(EquipmentAffixCategory.Prefix, 0, new[] { range.Max }));
        Assert.Equal(range.Max, copy.Prefixes[0]!.RollValues[rangeIndex]);
        Assert.Equal(midOption, draft.Prefixes[0]!.RollValues[rangeIndex]);

        Assert.True(loadout.TryCommitNewDraft(draft, out EquipmentInstance? saved));
        Assert.Equal(midOption, saved!.Prefixes[0]!.RollValues[rangeIndex]);
        Assert.Equal(draft.Prefixes[0]!.DisplayText, saved.Prefixes[0]!.DisplayText);
    }

    [Fact]
    public void AddLegendary_Adds_Fixed_Affix_Item_To_Library_And_Can_Equip()
    {
        LegendaryEquipmentDefinition legendary = LegendaryEquipmentDatabase.Default.Find("eternal-moon")!;
        var loadout = new EquipmentLoadout(Db);

        EquipmentInstance instance = loadout.AddLegendary(legendary);

        Assert.Same(legendary, instance.Legendary);
        Assert.True(instance.IsLegendary);
        Assert.Equal(EquipmentRarity.Legendary, instance.Rarity);
        Assert.Equal(legendary.Name, instance.DisplayName);
        Assert.Equal(legendary.RequiredLevel, instance.ItemLevel);
        Assert.Empty(instance.InherentAffixes);
        Assert.Equal(legendary.Entries.Count, instance.LegendaryAffixLines.Count);
        Assert.Equal(legendary.Entries[0].Affix!.T1.TextForValues(null), instance.LegendaryAffixLines[0]);
        Assert.True(instance.CanSave);
        Assert.Single(loadout.Library);

        Assert.True(loadout.EquipAuto(instance.InstanceId));
        Assert.Same(instance, loadout.GetEquipped(EquipmentLoadout.Weapon1Slot));

        loadout.Remove(instance.InstanceId);
        Assert.Empty(loadout.Library);
        Assert.Null(loadout.GetEquipped(EquipmentLoadout.Weapon1Slot));
    }

    [Fact]
    public void AddLegendary_Can_Choose_T0_Corroded_Tier_Or_T1_Normal_Tier()
    {
        LegendaryEquipmentDefinition legendary = LegendaryEquipmentDatabase.Default.Find("eternal-moon")!;
        LegendaryAffixDefinition affix = legendary.Affixes.First(a => !string.Equals(a.T1.Text, a.T0.Text, StringComparison.Ordinal));
        int affixIndex = legendary.Entries.ToList().FindIndex(e => ReferenceEquals(e.Affix, affix));
        var loadout = new EquipmentLoadout(Db);

        EquipmentInstance t1 = loadout.AddLegendary(legendary, LegendaryAffixTier.NormalTier);
        EquipmentInstance t0 = loadout.AddLegendary(legendary, LegendaryAffixTier.CorrodedTier);

        Assert.Equal("T1", t1.LegendaryTierLabel);
        Assert.Equal("T0", t0.LegendaryTierLabel);
        Assert.Equal(affix.T1.TextForValues(null), t1.LegendaryAffixLines[affixIndex]);
        Assert.Equal(affix.T0.TextForValues(null), t0.LegendaryAffixLines[affixIndex]);
        Assert.Equal(t1.LegendaryAffixLines.Count, t0.LegendaryAffixLines.Count);
        for (int i = 0; i < legendary.Entries.Count; i++)
        {
            if (legendary.Entries[i].IsPlaceholder)
            {
                Assert.Equal(legendary.Entries[i].Placeholder, t1.LegendaryAffixLines[i]);
                Assert.Equal(legendary.Entries[i].Placeholder, t0.LegendaryAffixLines[i]);
            }
        }

        Assert.Equal(affix.T0.TextForValues(null), t0.CreateCopy("copy").LegendaryAffixLines[affixIndex]);
        Assert.Throws<ArgumentException>(() => loadout.AddLegendary(legendary, "2"));
    }

    [Fact]
    public void Legendary_PerAffix_Tier_Override_Is_Independent_And_Preserved_On_Copy()
    {
        var loadout = new EquipmentLoadout(Db);
        LegendaryEquipmentDefinition def = LegendaryEquipmentDatabase.Default.Items
            .First(l => l.Entries.Count(e => e.Affix is not null && e.Affix.T1.Text != e.Affix.T0.Text) >= 2);
        int firstAffix = def.Entries.ToList().FindIndex(e => e.Affix is not null && e.Affix.T1.Text != e.Affix.T0.Text);
        int secondAffix = Enumerable.Range(firstAffix + 1, def.Entries.Count - firstAffix - 1).FirstOrDefault(i => def.Entries[i].Affix is not null && def.Entries[i].Affix!.T1.Text != def.Entries[i].Affix!.T0.Text, -1);
        Assert.True(firstAffix >= 0 && secondAffix > firstAffix);

        // 默认加入即全部 T1
        EquipmentInstance inst = loadout.AddLegendary(def);
        Assert.Equal("1", inst.LegendaryTier);
        Assert.Equal("T1", inst.LegendaryTierLabel);
        Assert.Equal("T1", inst.LegendaryTierSummary);

        // 只改第二条真实词缀到 T0，第一条仍保持 T1
        Assert.True(inst.SetLegendaryEntryTier(secondAffix, LegendaryAffixTier.CorrodedTier));
        Assert.Equal(def.Entries[firstAffix].Affix!.T1.TextForValues(null), inst.LegendaryAffixLines[firstAffix]);
        Assert.Equal(def.Entries[secondAffix].Affix!.T0.TextForValues(null), inst.LegendaryAffixLines[secondAffix]);
        Assert.Equal("T1", inst.LegendaryEntryTierLabelAt(firstAffix));
        Assert.Equal("T0", inst.LegendaryEntryTierLabelAt(secondAffix));
        Assert.Equal(string.Empty, inst.LegendaryTier);
        Assert.Equal("混合档位", inst.LegendaryTierLabel);
        Assert.Equal("T1×" + (def.AffixCount - 1) + " / T0×1", inst.LegendaryTierSummary);

        // 非法档位与占位文本拒绝修改
        Assert.False(inst.SetLegendaryEntryTier(secondAffix, "2"));
        Assert.False(inst.SetLegendaryEntryTier(-1, "0"));
        Assert.False(loadout.Add("claw").SetLegendaryEntryTier(0, "0"));
        for (int i = 0; i < def.Entries.Count; i++)
        {
            if (def.Entries[i].Affix is null)
            {
                Assert.False(inst.SetLegendaryEntryTier(i, "0"));
                Assert.Equal(string.Empty, inst.LegendaryEntryTierLabelAt(i));
            }
        }

        // 复制保留逐条档位
        EquipmentInstance copy = inst.CreateCopy("copy");
        Assert.Equal(inst.LegendaryAffixLines, copy.LegendaryAffixLines);
        Assert.Equal("T1×" + (def.AffixCount - 1) + " / T0×1", copy.LegendaryTierSummary);
        copy.SetLegendaryEntryTier(firstAffix, LegendaryAffixTier.CorrodedTier);
        Assert.Equal(def.Entries[firstAffix].Affix!.T1.TextForValues(null), inst.LegendaryAffixLines[firstAffix]); // 互不影响
    }

    [Fact]
    public void Legendary_EntryRoll_Can_Be_Selected_Clamped_And_Preserved_On_Copy()
    {
        var loadout = new EquipmentLoadout(Db);
        LegendaryEquipmentDefinition def = LegendaryEquipmentDatabase.Default.Items
            .First(l => l.Entries.Any(e => e.Affix is not null
                && e.Affix.T1.Ranges.Count(r => r.HasRange) >= 2));
        int entryIndex = Enumerable.Range(0, def.Entries.Count)
            .First(i => def.Entries[i].Affix is { } a && a.T1.Ranges.Count(r => r.HasRange) >= 2);
        LegendaryAffixDefinition affix = def.Entries[entryIndex].Affix!;
        EquipmentInstance inst = loadout.AddLegendary(def);

        LegendaryAffixTier tier = affix.T1;
        var defaults = tier.Ranges.Select(r => r.Max).ToArray();
        Assert.Equal(defaults, inst.LegendaryEntryRollValuesAt(entryIndex).ToArray());
        Assert.Equal(tier.TextForValues(null), inst.LegendaryAffixLines[entryIndex]);

        List<int> varIndices = tier.Ranges.Select((r, i) => (r, i)).Where(x => x.r.HasRange).Select(x => x.i).ToList();
        int r0 = varIndices[0];
        int r1 = varIndices[1];
        double low0 = tier.Ranges[r0].RollValues().First();
        double low1 = tier.Ranges[r1].RollValues().First();
        Assert.True(inst.SetLegendaryEntryRoll(entryIndex, r0, low0));
        Assert.True(inst.SetLegendaryEntryRoll(entryIndex, r1, low1));

        Assert.Equal(low0, inst.LegendaryEntryRollValuesAt(entryIndex)[r0], 6);
        Assert.Equal(low1, inst.LegendaryEntryRollValuesAt(entryIndex)[r1], 6);
        Assert.Equal(tier.TextForValues(new[] { low0, low1 }), inst.LegendaryAffixLines[entryIndex]);
        Assert.DoesNotContain("(", inst.LegendaryAffixLines[entryIndex]);

        // 越界钳制并吸附到可选 roll 值；非波动区间与非法下标拒绝
        Assert.True(inst.SetLegendaryEntryRoll(entryIndex, r0, double.MaxValue));
        Assert.Equal(tier.Ranges[r0].Max, inst.LegendaryEntryRollValuesAt(entryIndex)[r0], 6);
        Assert.False(inst.SetLegendaryEntryRoll(entryIndex, r0, double.NaN));
        int fixedIdx = Array.FindIndex(tier.Ranges.ToArray(), r => !r.HasRange);
        if (fixedIdx >= 0)
        {
            Assert.False(inst.SetLegendaryEntryRoll(entryIndex, fixedIdx, 123));
        }
        Assert.False(inst.SetLegendaryEntryRoll(-1, r0, low0));
        Assert.False(inst.SetLegendaryEntryRoll(entryIndex, 999, low0));

        // 副本独立保留 roll 值，修改副本不影响原实例
        inst.SetLegendaryEntryRoll(entryIndex, r0, low0);
        EquipmentInstance copy = inst.CreateCopy("roll-copy");
        Assert.Equal(inst.LegendaryEntryRollValuesAt(entryIndex), copy.LegendaryEntryRollValuesAt(entryIndex));
        Assert.Equal(inst.LegendaryAffixLines[entryIndex], copy.LegendaryAffixLines[entryIndex]);
        Assert.True(copy.SetLegendaryEntryRoll(entryIndex, r0, tier.Ranges[r0].Max));
        Assert.Equal(low0, inst.LegendaryEntryRollValuesAt(entryIndex)[r0], 6);

        // 切换 T1 / T0 后 roll 重置为新档位满值
        Assert.True(inst.SetLegendaryEntryTier(entryIndex, LegendaryAffixTier.CorrodedTier));
        LegendaryAffixTier t0 = affix.T0;
        Assert.Equal(t0.Ranges.Select(r => r.Max).ToArray(), inst.LegendaryEntryRollValuesAt(entryIndex).ToArray());
        Assert.Equal(t0.TextForValues(null), inst.LegendaryAffixLines[entryIndex]);
    }

    [Fact]
    public void Legendary_TextForValues_Formats_Decimal_And_Negative_Ranges()
    {
        var decimalTier = new LegendaryAffixTier("1", "m1", "连携额外 +#% 伤害", "连携额外 +(3.0-4.0)% 伤害",
            new[] { new EquipmentAffixRange(3, 4, true) });
        Assert.Equal("连携额外 +3.37% 伤害", decimalTier.TextForValues(new[] { 3.37 }));
        Assert.Equal("连携额外 +4% 伤害", decimalTier.TextForValues(null));

        var negativeTier = new LegendaryAffixTier("1", "m2", "#% 技能效果持续时间", "(-20--10)% 技能效果持续时间",
            new[] { new EquipmentAffixRange(-20, -10, true) });
        Assert.Equal("-15% 技能效果持续时间", negativeTier.TextForValues(new double[] { -15 }));
    }

    [Fact]
    public void Legendary_Placeholder_Has_No_Roll_And_SetRollValues_Normalizes_Input()
    {
        // 现有传奇装备的占位文本行均已带候选词缀池（真实词缀可 roll）；纯占位行用自定义定义验证「无候选、不可 roll」的防御路径
        var loadout = new EquipmentLoadout(Db);
        LegendaryEquipmentDefinition def = BuildPurePlaceholderDefinition();
        EquipmentInstance inst = loadout.AddLegendary(def);
        int placeholderIdx = 0;
        Assert.True(def.Entries[placeholderIdx].IsPlaceholder);
        Assert.False(def.Entries[placeholderIdx].HasChoiceOptions);
        Assert.False(inst.SetLegendaryEntryRoll(placeholderIdx, 0, 1));
        Assert.False(inst.SetLegendaryEntryRollValues(placeholderIdx, new[] { 1.0 }));
        Assert.Empty(inst.LegendaryEntryRollValuesAt(placeholderIdx));
        Assert.False(inst.SetLegendaryEntryTier(placeholderIdx, LegendaryAffixTier.CorrodedTier));

        int affixIdx = Enumerable.Range(0, def.Entries.Count).First(i => def.Entries[i].Affix is { } a && a.T1.HasRange);
        LegendaryAffixTier tier = def.Entries[affixIdx].Affix!.T1;
        Assert.True(inst.SetLegendaryEntryRollValues(affixIdx, new[] { double.PositiveInfinity }));
        Assert.Equal(tier.Ranges.Select(r => r.Max).ToArray(), inst.LegendaryEntryRollValuesAt(affixIdx).ToArray());
        Assert.True(inst.SetLegendaryEntryRollValues(affixIdx, new[] { 1e9 }));
        Assert.Equal(tier.Ranges[0].Max, inst.LegendaryEntryRollValuesAt(affixIdx)[0], 6);
    }

    [Fact]
    public void LoneWalkers_RandomPrecisionAura_Options_Are_Selectable_As_Roll()
    {
        var loadout = new EquipmentLoadout(Db);
        LegendaryEquipmentDefinition def = LegendaryEquipmentDatabase.Default.Find("lone-walkers-boots")!;
        LegendaryEquipmentEntry auraEntry = def.Entries[0];
        Assert.True(auraEntry.IsPlaceholder);
        Assert.True(auraEntry.HasChoiceOptions);
        Assert.Equal(4, auraEntry.ChoiceOptions.Count);
        Assert.Equal(3, def.AffixCount);
        Assert.Equal(1, def.PlaceholderCount);

        EquipmentInstance inst = loadout.AddLegendary(def);
        Assert.Equal(0, inst.LegendaryEntryChoiceIndexAt(0));
        Assert.Equal("1", inst.LegendaryEntryTierAt(0));
        Assert.Equal("T1", inst.LegendaryEntryTierLabelAt(0));
        Assert.Equal("你拥有 20 级精密 法术增幅", inst.LegendaryAffixLines[0]);

        string[] expectedT1 =
        {
            "你拥有 20 级精密 法术增幅",
            "你拥有 20 级精密 暴虐",
            "你拥有 20 级精密 深层苦痛",
            "你拥有 20 级精密 激进号令",
        };
        for (int i = 0; i < expectedT1.Length; i++)
        {
            Assert.True(inst.SetLegendaryEntryChoice(0, i));
            Assert.Equal(i, inst.LegendaryEntryChoiceIndexAt(0));
            Assert.Equal(expectedT1[i], inst.LegendaryAffixLines[0]);
        }

        Assert.False(inst.SetLegendaryEntryChoice(0, -1));
        Assert.False(inst.SetLegendaryEntryChoice(0, 4));
        Assert.False(inst.SetLegendaryEntryRoll(0, 0, 20)); // T1 等级固定 20，无数值 roll 区间

        // T0 侵蚀档：候选不变，等级为 (25-30) 可 roll
        Assert.True(inst.SetLegendaryEntryTier(0, LegendaryAffixTier.CorrodedTier));
        Assert.Equal(3, inst.LegendaryEntryChoiceIndexAt(0));
        Assert.Equal("T0", inst.LegendaryEntryTierLabelAt(0));
        Assert.Equal("你拥有 30 级精密 激进号令", inst.LegendaryAffixLines[0]);
        Assert.True(inst.SetLegendaryEntryRoll(0, 0, 25));
        Assert.Equal("你拥有 25 级精密 激进号令", inst.LegendaryAffixLines[0]);

        // 切换 T1 保留所选光环，等级回到 20
        Assert.True(inst.SetLegendaryEntryTier(0, LegendaryAffixTier.NormalTier));
        Assert.Equal("你拥有 20 级精密 激进号令", inst.LegendaryAffixLines[0]);

        // 副本保留光环选择与 roll
        Assert.True(inst.SetLegendaryEntryTier(0, LegendaryAffixTier.CorrodedTier));
        Assert.True(inst.SetLegendaryEntryRoll(0, 0, 27));
        EquipmentInstance copy = inst.CreateCopy("aura-copy");
        Assert.Equal(3, copy.LegendaryEntryChoiceIndexAt(0));
        Assert.Equal("你拥有 27 级精密 激进号令", copy.LegendaryAffixLines[0]);
        Assert.True(copy.SetLegendaryEntryChoice(0, 1));
        Assert.Equal("你拥有 30 级精密 暴虐", copy.LegendaryAffixLines[0]);
        Assert.Equal("你拥有 27 级精密 激进号令", inst.LegendaryAffixLines[0]);

        // 无候选池的纯占位词条不支持候选选择；固定词缀同样不支持
        LegendaryEquipmentDefinition plain = BuildPurePlaceholderDefinition();
        EquipmentInstance plainInst = loadout.AddLegendary(plain);
        Assert.False(plainInst.SetLegendaryEntryChoice(0, 0));
        Assert.Equal(-1, plainInst.LegendaryEntryChoiceIndexAt(0));
        Assert.False(inst.SetLegendaryEntryChoice(1, 0));
        Assert.Equal(-1, inst.LegendaryEntryChoiceIndexAt(1));
    }

    [Fact]
    public void Pentagram_Placeholder_ChoiceOptions_Are_Selectable_As_Roll()
    {
        var loadout = new EquipmentLoadout(Db);
        LegendaryEquipmentDefinition def = LegendaryEquipmentDatabase.Default.Find("pentagram-astrolabe")!;
        Assert.Equal(5, def.PlaceholderCount);
        Assert.Equal(0, def.AffixCount);
        Assert.Equal(10, def.ChoiceAffixCount);
        Assert.All(def.Entries, e =>
        {
            Assert.True(e.IsPlaceholder);
            Assert.True(e.HasChoiceOptions);
            Assert.Equal(2, e.ChoiceOptions.Count);
        });

        // 5 行占位文本各自独立选择候选；默认选第 0 条候选的 T1 满值（各行元素不同）
        string[] expectedAttackT1 =
        {
            "攻击附加 7 - 9 点物理伤害",
            "攻击附加 7 - 9 点火焰伤害",
            "攻击附加 7 - 9 点闪电伤害",
            "攻击附加 7 - 9 点冰冷伤害",
            "攻击附加 7 - 9 点腐蚀伤害",
        };
        EquipmentInstance inst = loadout.AddLegendary(def);
        for (int i = 0; i < def.Entries.Count; i++)
        {
            Assert.Equal(0, inst.LegendaryEntryChoiceIndexAt(i));
            Assert.Equal("1", inst.LegendaryEntryTierAt(i));
            Assert.Equal("T1", inst.LegendaryEntryTierLabelAt(i));
            Assert.Equal(expectedAttackT1[i], inst.LegendaryAffixLines[i]);
        }

        // 改选法术候选不影响其它占位行
        Assert.True(inst.SetLegendaryEntryChoice(0, 1));
        Assert.Equal(1, inst.LegendaryEntryChoiceIndexAt(0));
        Assert.Equal("51521411", inst.LegendaryEntryChoiceModifierIdAt(0));
        Assert.Equal("法术附加 7 - 9 点物理伤害", inst.LegendaryAffixLines[0]);
        Assert.Equal(0, inst.LegendaryEntryChoiceIndexAt(1));
        Assert.Equal("攻击附加 7 - 9 点火焰伤害", inst.LegendaryAffixLines[1]);

        // 候选词缀可 roll（两个数值项）：负数 / NaN / 越界 / 非法下标的行为与固定词缀一致
        Assert.False(inst.SetLegendaryEntryRoll(0, 0, double.NaN));
        Assert.False(inst.SetLegendaryEntryRoll(0, 2, 1));
        Assert.False(inst.SetLegendaryEntryChoice(0, -1));
        Assert.False(inst.SetLegendaryEntryChoice(0, 2));
        Assert.True(inst.SetLegendaryEntryRoll(0, 0, 6));
        Assert.Equal("法术附加 6 - 9 点物理伤害", inst.LegendaryAffixLines[0]);
        Assert.True(inst.SetLegendaryEntryRoll(0, 1, 1));
        Assert.Equal("法术附加 6 - 7 点物理伤害", inst.LegendaryAffixLines[0]);

        // 切 T0 侵蚀：保留所选候选，roll 重置为 T0 满值
        Assert.True(inst.SetLegendaryEntryTier(0, LegendaryAffixTier.CorrodedTier));
        Assert.Equal(1, inst.LegendaryEntryChoiceIndexAt(0));
        Assert.Equal("T0", inst.LegendaryEntryTierLabelAt(0));
        Assert.Equal("法术附加 13 - 15 点物理伤害", inst.LegendaryAffixLines[0]);
        Assert.Equal("T1", inst.LegendaryEntryTierLabelAt(1));

        // 侵蚀档下切换候选：roll 重置为新候选的 T0 满值
        Assert.True(inst.SetLegendaryEntryChoice(0, 0));
        Assert.Equal("攻击附加 13 - 15 点物理伤害", inst.LegendaryAffixLines[0]);
        Assert.True(inst.SetLegendaryEntryRoll(0, 0, 12));
        Assert.Equal("攻击附加 12 - 15 点物理伤害", inst.LegendaryAffixLines[0]);

        // 副本保留候选选择、档位与 roll，修改副本不影响原实例
        EquipmentInstance copy = inst.CreateCopy("pentagram-copy");
        Assert.Equal(0, copy.LegendaryEntryChoiceIndexAt(0));
        Assert.Equal("T0", copy.LegendaryEntryTierLabelAt(0));
        Assert.Equal("攻击附加 12 - 15 点物理伤害", copy.LegendaryAffixLines[0]);
        Assert.True(copy.SetLegendaryEntryChoice(0, 1));
        Assert.Equal("法术附加 13 - 15 点物理伤害", copy.LegendaryAffixLines[0]);
        Assert.Equal("攻击附加 12 - 15 点物理伤害", inst.LegendaryAffixLines[0]);

        // 其它装备的候选池互不干扰：达摩束带占位行在固定词缀之间，选第 2 条候选可 roll
        LegendaryEquipmentDefinition girdle = LegendaryEquipmentDatabase.Default.Find("bodhi-girdle")!;
        EquipmentInstance girdleInst = loadout.AddLegendary(girdle);
        int choiceIdx = girdle.Entries.ToList().FindIndex(e => e.HasChoiceOptions);
        Assert.True(choiceIdx > 0);
        Assert.True(girdle.Entries[choiceIdx - 1].Affix is not null);
        Assert.True(girdle.Entries[^1].Affix is not null);
        Assert.True(girdleInst.SetLegendaryEntryChoice(choiceIdx, 1));
        Assert.Equal("连携终结技额外 +24% 攻击和施法速度", girdleInst.LegendaryAffixLines[choiceIdx]);
        Assert.True(girdleInst.SetLegendaryEntryRoll(choiceIdx, 0, 21));
        Assert.Equal("连携终结技额外 +21% 攻击和施法速度", girdleInst.LegendaryAffixLines[choiceIdx]);
    }

    /// <summary>
    /// 取一件带数值词缀的传奇装备，改成「纯占位文本行 + 该装备固定词缀」的自定义定义。
    /// 现有传奇装备的占位文本行已全部带候选词缀池（真实词缀可 roll），用它验证无候选占位行的防御路径。
    /// </summary>
    private static LegendaryEquipmentDefinition BuildPurePlaceholderDefinition()
    {
        LegendaryEquipmentDefinition source = LegendaryEquipmentDatabase.Default.Items
            .First(l => l.Entries.Any(e => e.Affix is { } a && a.T1.HasRange));
        var entries = new List<LegendaryEquipmentEntry>
        {
            new("<随机一条纯占位词缀>"),
        };
        entries.AddRange(source.Entries.Where(e => e.Affix is not null));
        return new LegendaryEquipmentDefinition(
            source.Id,
            source.Name,
            source.Slug,
            source.TypeId,
            source.TypeName,
            source.Category,
            source.RequiredLevel,
            source.IconUrl,
            source.SourceUrl,
            entries);
    }

    [Fact]
    public void RemarkName_Overrides_DisplayName_And_Can_Be_Cleared()
    {
        var loadout = new EquipmentLoadout(Db);
        EquipmentInstance claw = loadout.Add("claw", 100);
        string original = $"{claw.Base.Name}（珍品）";
        Assert.Equal(original, claw.DisplayName);
        Assert.Equal(original, claw.DefaultDisplayName);
        Assert.False(claw.HasRemarkName);
        Assert.Null(claw.RemarkName);

        // 设置备注名（去首尾空白）后优先显示备注名，原名保留在 DefaultDisplayName
        claw.SetRemarkName("  毕业主手  ");
        Assert.True(claw.HasRemarkName);
        Assert.Equal("毕业主手", claw.RemarkName);
        Assert.Equal("毕业主手", claw.DisplayName);
        Assert.Equal(original, claw.DefaultDisplayName);

        // 草稿副本保留备注名；保存草稿写回原实例时同步备注名
        EquipmentInstance copy = claw.CreateCopy("copy-1");
        Assert.Equal("毕业主手", copy.RemarkName);
        Assert.Equal("毕业主手", copy.DisplayName);
        EquipmentInstance draft = claw.CreateCopy("draft-edit");
        draft.SetRemarkName("毕业主手·改");
        Assert.True(loadout.TrySaveDraftTo(claw.InstanceId, draft));
        Assert.Equal("毕业主手·改", claw.RemarkName);
        Assert.Equal("毕业主手·改", claw.DisplayName);

        // 空白 / null 清空备注名，恢复显示原名
        claw.SetRemarkName("   ");
        Assert.False(claw.HasRemarkName);
        Assert.Null(claw.RemarkName);
        Assert.Equal(original, claw.DisplayName);
        claw.SetRemarkName("临时");
        claw.SetRemarkName(null);
        Assert.False(claw.HasRemarkName);
        Assert.Equal(original, claw.DisplayName);

        // 传奇装备同样适用
        LegendaryEquipmentDefinition legDef = LegendaryEquipmentDatabase.Default.Items[0];
        EquipmentInstance legendary = loadout.AddLegendary(legDef);
        legendary.SetRemarkName("光环鞋");
        Assert.Equal("光环鞋", legendary.DisplayName);
        Assert.Equal(legDef.Name, legendary.DefaultDisplayName);

        // 超长或包含换行 / 控制字符拒绝，原备注名保持不变
        legendary.SetRemarkName("光环鞋");
        Assert.Throws<ArgumentException>(() => legendary.SetRemarkName(new string('长', EquipmentInstance.MaxRemarkNameLength + 1)));
        Assert.Throws<ArgumentException>(() => legendary.SetRemarkName("第一行\n第二行"));
        Assert.Throws<ArgumentException>(() => legendary.SetRemarkName("带\t制表符"));
        Assert.Equal("光环鞋", legendary.RemarkName);
        legendary.SetRemarkName(new string('长', EquipmentInstance.MaxRemarkNameLength));
        Assert.Equal(EquipmentInstance.MaxRemarkNameLength, legendary.RemarkName!.Length);
    }
}
