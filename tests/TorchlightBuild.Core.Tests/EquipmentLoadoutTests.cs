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

    [Fact]
    public void New_Instance_Has_One_Default_Base_Affix_And_Three_Empty_Prefix_And_Suffix_Slots()
    {
        var loadout = new EquipmentLoadout(Db);
        EquipmentInstance claw = loadout.Add("claw");
        EquipmentAffixSet affixSet = EquipmentAffixDatabase.Default.Find("claw")!;

        Assert.Equal(affixSet, claw.AffixSet);
        Assert.NotNull(claw.BaseAffix);
        Assert.Equal(EquipmentAffixCategory.Base, claw.BaseAffix!.Category);
        Assert.Equal(affixSet.BaseAffixes[0].Id, claw.BaseAffix.Affix.Id);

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
        Assert.True(claw.SetPrefix(1, prefix, "3"));
        Assert.Equal("3", claw.Prefixes[1]!.Tier.Tier);
    }
}