using TorchlightBuild.Core.PactSpirits;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 校验命运数据库、内环 / 中环节点替换、安装资格、双生天命激活与未定宿命扩展槽位规则。
/// 规则：小型→内环，中型（含天命 / 双生天命）→中环；外环永久生效不可替换；
/// 未定宿命固定预留 5 个额外槽位，其中最多 3 个中型、其余小型。
/// </summary>
public class DestinyTests
{
    private static readonly DestinyDatabase Db = DestinyDatabase.Default;
    private static readonly PactSpiritDatabase PactDb = PactSpiritDatabase.Default;

    private static readonly DestinyDefinition Small = Db.Find("Micro_Fate_Fire_Resistance")!;
    private static readonly DestinyDefinition Medium = Db.Find("Medium_Fate_Strength")!;
    private static readonly DestinyDefinition Kismet = Db.Find("Kismet_Double_Blade")!;
    private static readonly DestinyDefinition Dual = Db.Find("Dual_Kismet_Solid_Rock")!;
    private static readonly DestinyDefinition Undetermined = Db.Find("Undetermined_Fate")!;

    private static PactSpiritLoadout CreateThreeSlotLoadout(
        out (int Slot, int Node)[] innerNodes,
        out (int Slot, int Node)[] middleNodes)
    {
        var loadout = new PactSpiritLoadout();
        loadout.SetBattle(0, PactDb.Find("Red_Umbrella")!);
        loadout.SetBattle(1, PactDb.Find("Traveling_Lizard_-_Green_Leaf")!);
        loadout.SetBattle(2, PactDb.Find("Witch_of_the_Night")!);
        innerNodes = loadout.BattleSlots
            .SelectMany(slot => slot.PactSpirit!.InnerNodes.Select(node => (slot.Index, node.Index)))
            .ToArray();
        middleNodes = loadout.BattleSlots
            .SelectMany(slot => slot.PactSpirit!.MiddleNodes.Select(node => (slot.Index, node.Index)))
            .ToArray();
        return loadout;
    }

    [Fact]
    public void Database_Loads_193_Destinies_With_Expected_Category_Counts()
    {
        Assert.Equal(193, Db.Count);
        Assert.Equal(51, Db.SmallCount);
        Assert.Equal(42, Db.MediumCount);
        Assert.Equal(46, Db.KismetCount);
        Assert.Equal(53, Db.DualKismetCount);
        Assert.Equal(1, Db.UndeterminedCount);
        Assert.Equal(9, Db.MaxSmall);
        Assert.Equal(4, Db.MaxMedium);
        Assert.Equal(3, Db.MaxUndetermined);
        Assert.Equal(5, DestinyRules.MaxExtraFateSlots);
        Assert.Equal(3, DestinyRules.MaxExtraMediumFates);
        Assert.NotEmpty(Db.Rules);
        Assert.NotEmpty(Db.HelpTexts);
        Assert.Contains(Db.Rules, rule => rule.Contains("安装资格上限 9"));
        Assert.Contains(Db.Rules, rule => rule.Contains("只能替换内环节点"));
        Assert.Contains(Db.Rules, rule => rule.Contains("只能替换中环节点"));
        Assert.Contains(Db.Rules, rule => rule.Contains("外环节点永久生效"));
        Assert.Contains(Db.Rules, rule => rule.Contains("最多 3 个可安装中型命运"));
        Assert.Contains(Db.Rules, rule => rule.Contains("需要同时安装两个相同条目"));
    }

    [Fact]
    public void Known_Destinies_Match_Tlidb_Data()
    {
        Assert.Equal("小型宿命：火焰抗性", Small.Name);
        Assert.Equal(DestinyCategory.Small, Small.Category);
        Assert.Equal(DestinySlotGroup.Small, Small.SlotGroup);
        Assert.Contains("火焰抗性", Small.EffectText);
        Assert.True(Small.HasIcon);

        Assert.Equal("中型宿命：力量", Medium.Name);
        Assert.Equal(DestinyCategory.Medium, Medium.Category);
        Assert.Equal(DestinySlotGroup.Medium, Medium.SlotGroup);
        Assert.Contains("力量", Medium.EffectText);

        Assert.Equal("双生天命：坚岩", Dual.Name);
        Assert.Equal(DestinyCategory.DualKismet, Dual.Category);
        Assert.True(Dual.IsDualKismet);
        Assert.Equal(DestinySlotGroup.Medium, Dual.SlotGroup);
        Assert.Equal(DestinySlotGroup.Medium, Kismet.SlotGroup);
        Assert.Contains("两个该天命", string.Join(" ", Dual.EffectLines));
        Assert.Equal(3, Db.MaxUndetermined);

        Assert.Equal("未定宿命", Undetermined.Name);
        Assert.True(Undetermined.IsUndetermined);
        Assert.Equal(DestinySlotGroup.Undetermined, Undetermined.SlotGroup);
        Assert.Contains("扩展若干个额外的命运槽位", Undetermined.EffectText);

        Assert.Null(Db.Find("missing-destiny"));
    }

    [Fact]
    public void Small_Replaces_Inner_Node_And_Medium_Replaces_Middle_Node_Only()
    {
        var loadout = new PactSpiritLoadout();
        PactSpiritDefinition spirit = PactDb.Find("Red_Umbrella")!;
        loadout.SetBattle(0, spirit);
        int inner = spirit.InnerNodes[0].Index;
        int middle = spirit.MiddleNodes[0].Index;
        int outer = spirit.OuterNode!.Index;

        Assert.True(loadout.InstallNodeDestiny(0, inner, Small, out string? smallReason), smallReason);
        Assert.True(loadout.InstallNodeDestiny(0, middle, Medium, out string? mediumReason), mediumReason);

        Assert.Equal(1, loadout.SmallDestinyCount);
        Assert.Equal(1, loadout.MediumDestinyCount);
        Assert.Equal(2, loadout.NodeDestinyCount);
        Assert.Same(Small, loadout.BattleSlots[0].GetNodeDestiny(inner));
        Assert.Same(Medium, loadout.BattleSlots[0].GetNodeDestiny(middle));
        Assert.Null(loadout.BattleSlots[0].GetNodeDestiny(outer));
        Assert.Equal(10, spirit.GainNodes.Count);
        Assert.All(spirit.InnerNodes.Skip(1), node => Assert.Null(loadout.BattleSlots[0].GetNodeDestiny(node.Index)));
        Assert.All(spirit.MiddleNodes.Skip(1), node => Assert.Null(loadout.BattleSlots[0].GetNodeDestiny(node.Index)));

        InstalledDestiny[] installed = loadout.InstalledDestinies.ToArray();
        Assert.Equal(2, installed.Length);
        InstalledDestiny innerInstalled = installed.Single(item => item.LocationKind == DestinyInstallLocationKind.InnerNode);
        Assert.Equal(inner, innerInstalled.NodeIndex);
        Assert.True(innerInstalled.UsesInstallQualification);
        Assert.Contains(spirit.InnerNodes[0].Name, innerInstalled.LocationText);

        InstalledDestiny middleInstalled = installed.Single(item => item.LocationKind == DestinyInstallLocationKind.MiddleNode);
        Assert.Equal(middle, middleInstalled.NodeIndex);
        Assert.True(middleInstalled.UsesInstallQualification);
        Assert.Contains("中环节点", middleInstalled.LocationText);
        Assert.Contains(spirit.MiddleNodes[0].Name, middleInstalled.LocationText);

        Assert.True(loadout.RemoveNodeDestiny(0, inner));
        Assert.True(loadout.RemoveNodeDestiny(0, middle));
        Assert.Empty(loadout.InstalledDestinies);
        Assert.Equal(0, loadout.SmallDestinyCount);
        Assert.Equal(0, loadout.MediumDestinyCount);
    }

    [Fact]
    public void Node_Type_Mismatches_And_Outer_Node_Are_Rejected()
    {
        var loadout = new PactSpiritLoadout();
        PactSpiritDefinition spirit = PactDb.Find("Red_Umbrella")!;
        loadout.SetBattle(0, spirit);
        int inner = spirit.InnerNodes[0].Index;
        int middle = spirit.MiddleNodes[0].Index;
        int outer = spirit.OuterNode!.Index;

        Assert.False(loadout.CanInstallNodeDestiny(0, middle, Small, out string? smallOnMiddle));
        Assert.Contains("小型命运只能替换内环节点", smallOnMiddle);
        Assert.False(loadout.InstallNodeDestiny(0, middle, Small, out _));

        Assert.False(loadout.CanInstallNodeDestiny(0, inner, Medium, out string? mediumOnInner));
        Assert.Contains("中型命运", mediumOnInner);
        Assert.False(loadout.InstallNodeDestiny(0, inner, Kismet, out _));
        Assert.False(loadout.InstallNodeDestiny(0, inner, Dual, out _));

        Assert.False(loadout.CanInstallNodeDestiny(0, outer, Small, out string? outerReason));
        Assert.Contains("外环节点永久生效", outerReason);
        Assert.False(loadout.InstallNodeDestiny(0, outer, Medium, out _));
        Assert.False(loadout.CanInstallNodeDestiny(0, inner, Undetermined, out string? undeterminedReason));
        Assert.Contains("未定宿命", undeterminedReason);

        Assert.Empty(loadout.InstalledDestinies);
    }

    [Fact]
    public void Empty_Slot_And_Drop_Pactspirit_Rules_Stay_Valid()
    {
        var loadout = new PactSpiritLoadout();
        Assert.False(loadout.CanInstallNodeDestiny(0, 0, Small, out string? reason));
        Assert.Contains("战斗契灵", reason);
        Assert.False(loadout.InstallNodeDestiny(0, 0, Small, out _));

        Assert.Throws<ArgumentException>(() => loadout.SetBattle(0, PactDb.Find("Mistville_Orphan")));
        Assert.Equal(0, loadout.Count);
    }

    [Fact]
    public void Small_And_Medium_Qualification_Limits_Apply_To_Inner_And_Middle_Nodes()
    {
        var smallLoadout = CreateThreeSlotLoadout(out (int Slot, int Node)[] innerNodes, out _);
        Assert.True(innerNodes.Length >= 9);
        foreach ((int slot, int node) in innerNodes.Take(9))
        {
            Assert.True(smallLoadout.InstallNodeDestiny(slot, node, Small, out string? reason), reason);
        }

        Assert.Equal(9, smallLoadout.SmallDestinyCount);
        (int tenthSlot, int tenthNode) = innerNodes[9];
        Assert.False(smallLoadout.CanInstallNodeDestiny(tenthSlot, tenthNode, Small, out string? smallReason));
        Assert.Contains("小型命运安装资格已满", smallReason);

        // 中型资格为 4：普通中型、天命、双生天命均计入中型资格，且只能放在中环节点。
        var mediumLoadout = CreateThreeSlotLoadout(out _, out (int Slot, int Node)[] middleNodes);
        Assert.True(middleNodes.Length >= 5);
        var firstFour = middleNodes.Take(4).ToArray();
        Assert.True(mediumLoadout.InstallNodeDestiny(firstFour[0].Slot, firstFour[0].Node, Medium, out _));
        Assert.True(mediumLoadout.InstallNodeDestiny(firstFour[1].Slot, firstFour[1].Node, Medium, out _));
        Assert.True(mediumLoadout.InstallNodeDestiny(firstFour[2].Slot, firstFour[2].Node, Kismet, out _));
        Assert.True(mediumLoadout.InstallNodeDestiny(firstFour[3].Slot, firstFour[3].Node, Dual, out _));
        Assert.Equal(4, mediumLoadout.MediumDestinyCount);

        (int fifthSlot, int fifthNode) = middleNodes[4];
        Assert.False(mediumLoadout.CanInstallNodeDestiny(fifthSlot, fifthNode, Medium, out string? mediumReason));
        Assert.Contains("中型命运安装资格已满", mediumReason);

        // 资格已满时，用同资格命运替换已有中环节点仍然合法，净数量不增加。
        Assert.True(mediumLoadout.CanInstallNodeDestiny(firstFour[0].Slot, firstFour[0].Node, Kismet, out _));
        Assert.True(mediumLoadout.InstallNodeDestiny(firstFour[0].Slot, firstFour[0].Node, Kismet, out _));
        Assert.Equal(4, mediumLoadout.MediumDestinyCount);
    }

    [Fact]
    public void Dual_Kismet_Activates_Only_With_Two_Identical_Installed()
    {
        var loadout = new PactSpiritLoadout();
        PactSpiritDefinition spirit = PactDb.Find("Red_Umbrella")!;
        loadout.SetBattle(0, spirit);
        int[] middleNodes = spirit.MiddleNodes.Select(node => node.Index).ToArray();
        Assert.True(loadout.InstallNodeDestiny(0, middleNodes[0], Dual, out _));
        Assert.False(loadout.IsDestinyActive(Dual));
        Assert.False(loadout.InstalledDestinies[0].IsActive);

        Assert.True(loadout.SetBattle(1, PactDb.Find("Traveling_Lizard_-_Green_Leaf")!));
        int node2 = loadout.BattleSlots[1].PactSpirit!.MiddleNodes[0].Index;
        Assert.True(loadout.InstallNodeDestiny(1, node2, Dual, out _));
        Assert.Equal(2, loadout.CountDestiny(Dual));
        Assert.True(loadout.IsDestinyActive(Dual));
        Assert.All(loadout.InstalledDestinies, item => Assert.True(item.IsActive));
        Assert.Equal(2, loadout.MediumDestinyCount);
    }

    [Fact]
    public void Undetermined_Fate_Always_Reserves_Five_Extra_Slots_And_They_Do_Not_Consume_Qualification()
    {
        var loadout = new PactSpiritLoadout();
        PactSpiritDefinition spirit = PactDb.Find("Red_Umbrella")!;
        loadout.SetBattle(0, spirit);

        Assert.False(loadout.CanInstallUndeterminedFate(0, Small, out string? wrongKind));
        Assert.Contains("未定宿命", wrongKind);
        Assert.True(loadout.CanInstallUndeterminedFate(0, Undetermined, out _));
        Assert.True(loadout.InstallUndeterminedFate(0, Undetermined, out _));
        Assert.Equal(1, loadout.UndeterminedDestinyCount);
        Assert.Equal(5, loadout.BattleSlots[0].ExtraFateSlotCount);
        Assert.Equal(1, loadout.TotalDestinyCount);
        Assert.False(loadout.CanInstallUndeterminedFate(0, Undetermined, out _));

        // 未定宿命扩展槽位可以安装小型或中型（含天命 / 双生天命），且不占小型 / 中型资格。
        Assert.True(loadout.InstallExtraDestiny(0, 0, Small, out string? reason), reason);
        Assert.True(loadout.InstallExtraDestiny(0, 1, Medium, out _));
        Assert.True(loadout.InstallExtraDestiny(0, 2, Kismet, out _));
        Assert.True(loadout.InstallExtraDestiny(0, 3, Dual, out _));
        Assert.Equal(4, loadout.ExtraFateDestinyCount);
        Assert.Equal(3, loadout.BattleSlots[0].ExtraMediumFateCount);
        Assert.Equal(0, loadout.SmallDestinyCount);
        Assert.Equal(0, loadout.MediumDestinyCount);

        InstalledDestiny extra = loadout.InstalledDestinies.First(item => item.LocationKind == DestinyInstallLocationKind.ExtraFateSlot);
        Assert.Equal(1, extra.ExtraSlotIndex);
        Assert.False(extra.UsesInstallQualification);
        Assert.Contains("扩展槽位", extra.LocationText);
        Assert.Equal(5, loadout.TotalDestinyCount);

        // 5 个槽位中最多 3 个中型命运；已满后再安装中型失败，但仍可安装小型。
        Assert.False(loadout.CanInstallExtraDestiny(0, 4, Medium, out string? mediumLimit));
        Assert.Contains("最多安装 3 个中型命运", mediumLimit);
        Assert.True(loadout.InstallExtraDestiny(0, 4, Small, out string? smallReason), smallReason);
        Assert.Equal(5, loadout.ExtraFateDestinyCount);
        Assert.Equal(0, loadout.SmallDestinyCount);
        Assert.Equal(0, loadout.MediumDestinyCount);

        Assert.False(loadout.CanInstallExtraDestiny(0, 5, Small, out string? noSlot));
        Assert.Contains("扩展槽位不存在", noSlot);
        Assert.False(loadout.InstallExtraDestiny(0, 4, Undetermined, out _));
        Assert.False(loadout.InstallNodeDestiny(0, spirit.InnerNodes[0].Index, Undetermined, out _));

        // 移除未定宿命会同时移除扩展槽位及其中的命运。
        Assert.True(loadout.RemoveUndeterminedFate(0));
        Assert.False(loadout.BattleSlots[0].HasUndeterminedFate);
        Assert.Equal(0, loadout.BattleSlots[0].ExtraFateSlotCount);
        Assert.Equal(0, loadout.TotalDestinyCount);
        Assert.Equal(0, loadout.ExtraFateDestinyCount);
    }

    [Fact]
    public void Five_Small_Extra_Fates_Are_Allowed_And_Medium_Can_Be_Replaced_By_Small()
    {
        var loadout = new PactSpiritLoadout();
        loadout.SetBattle(0, PactDb.Find("Red_Umbrella")!);
        Assert.True(loadout.InstallUndeterminedFate(0, Undetermined, out _));
        for (int i = 0; i < 5; i++)
        {
            Assert.True(loadout.InstallExtraDestiny(0, i, Small, out string? reason), reason);
        }

        Assert.Equal(5, loadout.ExtraFateDestinyCount);
        Assert.Equal(0, loadout.SmallDestinyCount);
        Assert.Equal(0, loadout.MediumDestinyCount);

        // 将其中一个槽位替换为中型不会占用中型资格；再替换回小型后中型数量回落。
        Assert.True(loadout.InstallExtraDestiny(0, 0, Medium, out _));
        Assert.Equal(1, loadout.BattleSlots[0].ExtraMediumFateCount);
        Assert.True(loadout.InstallExtraDestiny(0, 1, Kismet, out _));
        Assert.True(loadout.InstallExtraDestiny(0, 2, Dual, out _));
        Assert.Equal(3, loadout.BattleSlots[0].ExtraMediumFateCount);
        Assert.False(loadout.CanInstallExtraDestiny(0, 3, Medium, out _));
        Assert.True(loadout.InstallExtraDestiny(0, 0, Small, out _));
        Assert.Equal(2, loadout.BattleSlots[0].ExtraMediumFateCount);
        Assert.True(loadout.InstallExtraDestiny(0, 3, Medium, out _));
        Assert.Equal(3, loadout.BattleSlots[0].ExtraMediumFateCount);
    }

    [Fact]
    public void Undetermined_Fate_Extra_Slots_Can_Provide_Dual_Activation()
    {
        var loadout = new PactSpiritLoadout();
        loadout.SetBattle(0, PactDb.Find("Red_Umbrella")!);
        Assert.True(loadout.InstallUndeterminedFate(0, Undetermined, out _));
        Assert.True(loadout.InstallExtraDestiny(0, 0, Dual, out _));
        Assert.False(loadout.IsDestinyActive(Dual));
        Assert.True(loadout.InstallExtraDestiny(0, 1, Dual, out _));
        Assert.True(loadout.IsDestinyActive(Dual));
        Assert.All(loadout.InstalledDestinies.Where(item => item.Destiny.Id == Dual.Id), item => Assert.True(item.IsActive));
    }

    [Fact]
    public void Replacing_Or_Clearing_Pactspirit_Removes_All_Its_Destinies()
    {
        var loadout = new PactSpiritLoadout();
        PactSpiritDefinition spirit = PactDb.Find("Red_Umbrella")!;
        loadout.SetBattle(0, spirit);
        Assert.True(loadout.InstallNodeDestiny(0, spirit.InnerNodes[0].Index, Small, out _));
        Assert.True(loadout.InstallNodeDestiny(0, spirit.MiddleNodes[0].Index, Medium, out _));
        Assert.True(loadout.InstallUndeterminedFate(0, Undetermined, out _));
        Assert.True(loadout.InstallExtraDestiny(0, 0, Kismet, out _));
        Assert.Equal(4, loadout.TotalDestinyCount);

        Assert.True(loadout.SetBattle(0, PactDb.Find("Traveling_Lizard_-_Green_Leaf")!));
        Assert.Empty(loadout.InstalledDestinies);
        Assert.Equal(0, loadout.SmallDestinyCount);
        Assert.Equal(0, loadout.MediumDestinyCount);
        Assert.Equal(0, loadout.UndeterminedDestinyCount);

        PactSpiritDefinition witch = PactDb.Find("Witch_of_the_Night")!;
        loadout.SetBattle(0, witch);
        Assert.True(loadout.InstallNodeDestiny(0, witch.InnerNodes[0].Index, Small, out _));
        Assert.True(loadout.ClearBattle(0));
        Assert.Empty(loadout.InstalledDestinies);
        Assert.Equal(0, loadout.Count);
    }
}
