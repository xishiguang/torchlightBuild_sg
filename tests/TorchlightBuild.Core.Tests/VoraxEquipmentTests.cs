using TorchlightBuild.Core.Equipment;
using Xunit;

namespace TorchlightBuild.Core.Tests;

public class VoraxEquipmentTests
{
    private static readonly EquipmentDatabase Db = EquipmentDatabase.Default;

    [Fact]
    public void VoraxDatabase_Loads_Dedicated_Affix_Sets_And_Stitch_Groups()
    {
        VoraxDatabase vorax = VoraxDatabase.Default;

        Assert.Equal(10, vorax.Count);
        Assert.Equal(1, vorax.MaxEquipped);
        Assert.Equal(10, vorax.AffixDatabase.Count);
        Assert.Equal(3, vorax.Groups.Count);
        Assert.Equal(73, vorax.Groups["head-neck"].LegendaryIds.Count);
        Assert.Equal(82, vorax.Groups["chest-gloves"].LegendaryIds.Count);
        Assert.Equal(88, vorax.Groups["boots-belt-ring"].LegendaryIds.Count);
        Assert.Contains("https://tlidb.com/cn/Vorax_Limb_Digits#传奇品质", vorax.Groups["boots-belt-ring"].SourceUrl);

        VoraxLimbDefinition digits = vorax.FindLimb("vorax-limb-digits")!;
        Assert.Equal("渴瘾肢体：指部", digits.Name);
        Assert.Equal(EquipmentCategory.Ring, digits.Category);
        Assert.Equal("可缝合包含：鞋子、腰带、戒指词缀的器官", digits.StitchHint);
        EquipmentAffixSet affixSet = vorax.AffixSetOf(digits.Id)!;
        Assert.NotEmpty(affixSet.Prefixes);
        Assert.NotEmpty(affixSet.Suffixes);
        Assert.NotEmpty(affixSet.BaseAffixes);
        Assert.Empty(affixSet.CorrosionBaseAffixes);
        Assert.DoesNotContain(affixSet.AllAffixes, a => EquipmentAffixDatabase.Default.FindAffix(a.Id) is not null);
        Assert.All(vorax.Limbs, limb =>
        {
            Assert.NotNull(vorax.AffixSetOf(limb.Id));
            Assert.Equal(limb.Id, vorax.BaseOf(limb.Id).TypeId);
            Assert.Equal(limb.Category, vorax.DefinitionOf(limb.Id).Category);
        });
    }

    [Fact]
    public void CreateVoraxDraft_Uses_Dedicated_Pool_And_Red_Rarity()
    {
        VoraxLimbDefinition limb = VoraxDatabase.Default.FindLimb("vorax-limb-digits")!;
        var loadout = new EquipmentLoadout(Db);

        EquipmentInstance draft = loadout.CreateVoraxDraft(limb);

        Assert.True(draft.IsVorax);
        Assert.Same(limb, draft.VoraxLimb);
        Assert.Equal(EquipmentRarity.Vorax, draft.Rarity);
        Assert.Equal(EquipmentRarities.VoraxColorHex, draft.Rarity.ColorHex());
        Assert.Equal("渴瘾", draft.Rarity.DisplayName());
        Assert.Equal("渴瘾肢体：指部（珍品）", draft.DisplayName);
        Assert.Same(VoraxDatabase.Default.AffixSetOf(limb.Id), draft.AffixSet);
        Assert.Empty(draft.InherentAffixes);

        EquipmentAffixDefinition prefix = draft.AffixSet!.Prefixes[0];
        Assert.True(draft.SetPrefix(0, prefix, prefix.DefaultTier.Tier));
        Assert.Equal(prefix.Id, draft.Prefixes[0]!.Affix.Id);

        Assert.True(loadout.TryCommitNewDraft(draft, out EquipmentInstance? saved));
        Assert.True(saved!.IsVorax);
        Assert.Equal(EquipmentRarity.Vorax, saved.Rarity);
        Assert.Equal(prefix.Id, saved.Prefixes[0]!.Affix.Id);
        Assert.Single(loadout.Library);
    }

    [Fact]
    public void Vorax_Can_Stitch_One_Legendary_And_Pick_Its_Affixes_Into_Prefix_And_Suffix()
    {
        VoraxLimbDefinition digits = VoraxDatabase.Default.FindLimb("vorax-limb-digits")!;
        LegendaryEquipmentDatabase legendaries = LegendaryEquipmentDatabase.Default;
        string allowedId = VoraxDatabase.Default.AllowedLegendaryIds(digits)
            .First(id => legendaries.Find(id)!.Affixes.Count >= 2);
        LegendaryEquipmentDefinition allowed = legendaries.Find(allowedId)!;
        var loadout = new EquipmentLoadout(Db);
        EquipmentInstance draft = loadout.CreateVoraxDraft(digits);

        Assert.True(draft.SetStitchedLegendary(allowed, LegendaryAffixTier.CorrodedTier));
        Assert.Equal("T0", draft.StitchedLegendaryTierLabel);
        Assert.Equal(allowed.Affixes.Count, draft.StitchedLegendaryAffixes.Count);

        LegendaryAffixDefinition first = allowed.Affixes[0];
        LegendaryAffixDefinition second = allowed.Affixes[1];
        Assert.True(draft.SetStitchedPrefix(0, first));
        Assert.True(draft.SetStitchedSuffix(0, second));
        Assert.True(draft.Prefixes[0]!.Affix.IsStitchedLegendary);
        Assert.True(draft.Suffixes[0]!.Affix.IsStitchedLegendary);
        Assert.Equal(first.T0.ModifierId, draft.Prefixes[0]!.Tier.ModifierId);
        Assert.Equal(first.T0.Template, draft.Prefixes[0]!.Affix.Template);
        Assert.Equal(second.T0.ModifierId, draft.Suffixes[0]!.Tier.ModifierId);
        Assert.True(draft.CanSave);

        // 同一传奇词缀不可重复放入另一槽
        Assert.False(draft.SetStitchedSuffix(1, first));

        EquipmentInstance copy = draft.CreateCopy("copy");
        Assert.Same(allowed, copy.StitchedLegendary);
        Assert.Equal("0", copy.StitchedLegendaryTier);
        Assert.Equal("T0", copy.StitchedLegendaryTierLabel);
        Assert.Equal(first.T0.ModifierId, copy.Prefixes[0]!.Tier.ModifierId);

        // 更换缝合传奇时清空旧传奇已选入前 / 后缀槽的词缀
        string otherId = VoraxDatabase.Default.AllowedLegendaryIds(digits)
            .First(id => id != allowedId && legendaries.Find(id)!.Affixes.Count > 0);
        Assert.True(draft.SetStitchedLegendary(legendaries.Find(otherId)!, LegendaryAffixTier.NormalTier));
        Assert.Null(draft.Prefixes[0]);
        Assert.Null(draft.Suffixes[0]);
        Assert.Equal("T1", draft.StitchedLegendaryTierLabel);
    }

    [Fact]
    public void Vorax_Stitched_Affix_Is_Single_Line_With_T1_And_T0_Selectable()
    {
        VoraxLimbDefinition digits = VoraxDatabase.Default.FindLimb("vorax-limb-digits")!;
        LegendaryEquipmentDatabase legendaries = LegendaryEquipmentDatabase.Default;
        string allowedId = VoraxDatabase.Default.AllowedLegendaryIds(digits)
            .First(id => legendaries.Find(id)!.Affixes.Count >= 1);
        LegendaryEquipmentDefinition allowed = legendaries.Find(allowedId)!;
        var loadout = new EquipmentLoadout(Db);
        EquipmentInstance draft = loadout.CreateVoraxDraft(digits);

        // 选择缝合传奇后，其词缀进入前 / 后缀可选词缀池：每条词缀定义同时提供 T0 与 T1 两档
        Assert.True(draft.SetStitchedLegendary(allowed, LegendaryAffixTier.NormalTier));
        LegendaryAffixDefinition affix = allowed.Affixes[0];
        EquipmentAffixDefinition prefixDef = EquipmentAffixDefinition.ForStitchedLegendary(affix, EquipmentAffixCategory.Prefix);
        EquipmentAffixDefinition suffixDef = EquipmentAffixDefinition.ForStitchedLegendary(affix, EquipmentAffixCategory.Suffix);
        Assert.True(prefixDef.IsStitchedLegendary);
        Assert.True(suffixDef.IsStitchedLegendary);
        Assert.Equal(2, prefixDef.TierCount);
        Assert.Equal(2, suffixDef.TierCount);
        Assert.Equal(affix.T0.Tier, prefixDef.Tiers[0].Tier);
        Assert.Equal(affix.T1.Tier, prefixDef.Tiers[1].Tier);
        Assert.Equal(affix.T1.Tier, prefixDef.DefaultTier.Tier);
        Assert.Equal(2, prefixDef.AvailableTiers(100).Count);

        // 单条词缀可选 T1 或 T0
        Assert.True(draft.SetStitchedPrefix(0, affix, LegendaryAffixTier.NormalTier));
        Assert.Equal(affix.T1.ModifierId, draft.Prefixes[0]!.Tier.ModifierId);
        Assert.Equal("T1", draft.Prefixes[0]!.TierLabel);

        // 同一传奇词缀不论档位均不能重复放入另一槽
        Assert.False(draft.SetStitchedSuffix(0, affix, LegendaryAffixTier.CorrodedTier));

        // 清空后同一条词缀可改选 T0 放入后缀
        Assert.True(draft.ClearPrefix(0));
        Assert.True(draft.SetStitchedSuffix(0, affix, LegendaryAffixTier.CorrodedTier));
        Assert.Equal(affix.T0.ModifierId, draft.Suffixes[0]!.Tier.ModifierId);
        Assert.Equal("T0", draft.Suffixes[0]!.TierLabel);
        Assert.True(draft.CanSave);
    }

    [Fact]
    public void Vorax_Stitched_Legendary_Must_Be_In_Allowed_List()
    {
        VoraxLimbDefinition digits = VoraxDatabase.Default.FindLimb("vorax-limb-digits")!;
        LegendaryEquipmentDefinition disallowed = LegendaryEquipmentDatabase.Default.Find("eternal-moon")!;
        var loadout = new EquipmentLoadout(Db);
        EquipmentInstance draft = loadout.CreateVoraxDraft(digits);

        Assert.False(VoraxDatabase.Default.IsLegendaryAllowed(digits, disallowed));
        Assert.Throws<ArgumentException>(() => draft.SetStitchedLegendary(disallowed));
        Assert.Equal(EquipmentRarity.Vorax, draft.Rarity);

        EquipmentInstance normal = loadout.Add("claw");
        Assert.Throws<InvalidOperationException>(() => normal.SetStitchedLegendary(
            LegendaryEquipmentDatabase.Default.Find(VoraxDatabase.Default.AllowedLegendaryIds(digits)[0])!));
    }

    [Fact]
    public void Only_One_Vorax_Equipment_Can_Be_Equipped()
    {
        var loadout = new EquipmentLoadout(Db);
        EquipmentInstance first = loadout.AddVoraxDraftForTest("vorax-limb-digits");
        EquipmentInstance second = loadout.AddVoraxDraftForTest("vorax-aberrant-limb-digits");
        EquipmentInstance normalRing = loadout.Add("ring");

        Assert.True(loadout.Equip(first.InstanceId, EquipmentLoadout.Ring1Slot));
        Assert.Equal(1, loadout.EquippedVoraxCount);
        Assert.True(loadout.HasEquippedVorax);

        Assert.False(loadout.CanEquip(second.InstanceId, EquipmentLoadout.Ring2Slot));
        Assert.False(loadout.Equip(second.InstanceId, EquipmentLoadout.Ring2Slot));
        Assert.DoesNotContain(second, loadout.CandidatesForSlot(EquipmentLoadout.Ring2Slot));
        Assert.Null(loadout.GetEquipped(EquipmentLoadout.Ring2Slot));

        // 自动装备会替换同槽位的旧渴瘾装备，始终只保留 1 件渴瘾装备
        Assert.True(loadout.EquipAuto(second.InstanceId));
        Assert.Same(second, loadout.GetEquipped(EquipmentLoadout.Ring1Slot));
        Assert.Equal(1, loadout.EquippedVoraxCount);

        // 普通戒指不受渴瘾唯一规则影响
        Assert.True(loadout.Equip(normalRing.InstanceId, EquipmentLoadout.Ring2Slot));

        // 同一槽位替换渴瘾装备不受限（先卸旧再换新）
        Assert.True(loadout.Equip(first.InstanceId, EquipmentLoadout.Ring1Slot));
        Assert.Equal(1, loadout.EquippedVoraxCount);
        Assert.Same(first, loadout.GetEquipped(EquipmentLoadout.Ring1Slot));
        Assert.Same(normalRing, loadout.GetEquipped(EquipmentLoadout.Ring2Slot));
    }
}

internal static class VoraxTestExtensions
{
    public static EquipmentInstance AddVoraxDraftForTest(this EquipmentLoadout loadout, string limbId)
    {
        EquipmentInstance draft = loadout.CreateVoraxDraft(VoraxDatabase.Default.FindLimb(limbId)!);
        Assert.True(loadout.TryCommitNewDraft(draft, out EquipmentInstance? saved));
        return saved!;
    }
}
