using TorchlightBuild.Core.PactSpirits;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>校验契灵数据库、战斗契灵配置与手动契约板规划。</summary>
public class PactSpiritTests
{
    private static readonly PactSpiritDatabase Db = PactSpiritDatabase.Default;

    [Fact]
    public void Database_Loads_All_183_Pactspirits_With_Expected_Battle_Drop_Split()
    {
        Assert.Equal(183, Db.Count);
        Assert.Equal(114, Db.BattleCount);
        Assert.Equal(69, Db.DropCount);
        Assert.Equal(3, Db.MaxBattleSlots);
        Assert.Equal(3, Db.MaxDropSlots);

        Assert.Equal(39, Db.CountByCategory(PactSpiritCategory.Attack));
        Assert.Equal(18, Db.CountByCategory(PactSpiritCategory.Spell));
        Assert.Equal(15, Db.CountByCategory(PactSpiritCategory.Summon));
        Assert.Equal(15, Db.CountByCategory(PactSpiritCategory.Survival));
        Assert.Equal(12, Db.CountByCategory(PactSpiritCategory.Duration));
        Assert.Equal(3, Db.CountByCategory(PactSpiritCategory.Fire));
        Assert.Equal(3, Db.CountByCategory(PactSpiritCategory.Cold));
        Assert.Equal(3, Db.CountByCategory(PactSpiritCategory.Lightning));
        Assert.Equal(3, Db.CountByCategory(PactSpiritCategory.Erosion));
        Assert.Equal(3, Db.CountByCategory(PactSpiritCategory.Elixir));
        Assert.Equal(69, Db.CountByCategory(PactSpiritCategory.Drop));

        Assert.Equal(61, Db.CountByRarity(PactSpiritRarity.Magic));
        Assert.Equal(61, Db.CountByRarity(PactSpiritRarity.Rare));
        Assert.Equal(61, Db.CountByRarity(PactSpiritRarity.Legendary));
    }

    [Fact]
    public void Battle_Pactspirits_Have_Original_Effects_And_Contract_Points()
    {
        Assert.All(Db.Battle, item =>
        {
            Assert.True(item.IsBattle);
            Assert.False(item.IsDropOnly);
            Assert.False(string.IsNullOrWhiteSpace(item.Overview));
            Assert.False(string.IsNullOrWhiteSpace(item.EnhancementName));
            Assert.NotEmpty(item.EnhancementModifiers);
            Assert.NotEmpty(item.AscensionRewards);
            Assert.True(item.AdvanceUnlockPoints >= 0);
        });

        Assert.Equal(0, Db.Find("Awooawoo_-_Violet")!.AdvanceUnlockPoints);
        Assert.Equal(1, Db.Find("Traveling_Lizard_-_Green_Leaf")!.AdvanceUnlockPoints);
        Assert.Equal(2, Db.Find("Red_Umbrella")!.AdvanceUnlockPoints);
    }

    [Fact]
    public void Known_Pactspirits_Match_Tlidb_Data()
    {
        PactSpiritDefinition redUmbrella = Db.Find("Red_Umbrella")!;
        Assert.Equal("赤伞", redUmbrella.Name);
        Assert.Equal(PactSpiritCategory.Attack, redUmbrella.Category);
        Assert.Equal(PactSpiritRarity.Legendary, redUmbrella.Rarity);
        Assert.Equal("狂暴", redUmbrella.EnhancementName);
        Assert.Equal("提前解锁2个契约点", redUmbrella.ContractPointText);
        Assert.Contains("瘫痪", redUmbrella.EnhancementModifiers[0]);
        Assert.Contains("额外 +4% 伤害", redUmbrella.AscensionRewards[^1]);
        Assert.Equal(20, Db.Find("Awooawoo_-_Violet")!.EnhancementId);
        Assert.Equal(37, redUmbrella.EnhancementId);
        Assert.Equal(10, redUmbrella.EnhancementLevel);

        PactSpiritDefinition orphan = Db.Find("Mistville_Orphan")!;
        Assert.True(orphan.IsDropOnly);
        Assert.Equal("雾都孤女", orphan.Name);
        Assert.Equal(PactSpiritCategory.Drop, orphan.Category);
        Assert.Equal(PactSpiritRarity.Legendary, orphan.Rarity);
        Assert.Empty(orphan.EnhancementModifiers);
        Assert.NotEmpty(orphan.AscensionRewards);
        Assert.Contains("雾都", orphan.AscensionRewards[0]);
    }

    [Fact]
    public void Unnamed_Drop_Entries_Are_Preserved_And_Drop_Cannot_Enter_Battle_Slots()
    {
        List<PactSpiritDefinition> unnamed = Db.All.Where(item => item.IsUnnamed).ToList();
        Assert.Equal(2, unnamed.Count);
        Assert.All(unnamed, item =>
        {
            Assert.True(item.IsDropOnly);
            Assert.StartsWith("未命名掉落契灵（", item.Name);
        });

        var loadout = new PactSpiritLoadout();
        Assert.Throws<ArgumentException>(() => loadout.SetBattle(0, Db.Find("Mistville_Orphan")));
    }

    [Fact]
    public void Loadout_Tracks_Three_Battle_Slots_And_Contract_Point_Bonus()
    {
        var loadout = new PactSpiritLoadout();
        PactSpiritDefinition magic = Db.Find("Awooawoo_-_Violet")!;
        PactSpiritDefinition rare = Db.Find("Traveling_Lizard_-_Green_Leaf")!;
        PactSpiritDefinition legendary = Db.Find("Red_Umbrella")!;

        Assert.Equal(3, loadout.SlotCount);
        Assert.Equal(0, loadout.Count);
        Assert.Equal(0, loadout.ActiveContractPointBonus);

        Assert.False(loadout.SetBattle(-1, magic));
        Assert.False(loadout.SetBattle(3, magic));
        Assert.True(loadout.SetBattle(0, magic));
        Assert.True(loadout.SetBattle(1, rare));
        Assert.True(loadout.SetBattle(2, legendary));
        Assert.False(loadout.SetBattle(2, legendary));
        Assert.Equal(3, loadout.Count);
        Assert.Equal(3, loadout.ActiveContractPointBonus);
        Assert.Equal(new[] { magic, rare, legendary }, loadout.BattlePactspirits);

        Assert.True(loadout.ClearBattle(2));
        Assert.Equal(2, loadout.Count);
        Assert.Equal(1, loadout.ActiveContractPointBonus);

        loadout.Clear();
        Assert.Equal(0, loadout.Count);
        Assert.Equal(0, loadout.ActiveContractPointBonus);
    }

    [Fact]
    public void Board_Default_Has_Three_Regions_And_Ten_Nodes_Per_Region()
    {
        PactBoardPlan board = PactBoardPlan.CreateDefault();

        Assert.Equal("战斗契约板", board.Name);
        Assert.Equal(PactBoardPlan.NodeCount, board.Nodes.Count);
        Assert.Equal(30, board.Nodes.Count);
        Assert.Equal(PactBoardPlan.DefaultManualBasePoints, board.ManualBasePoints);
        Assert.Equal(24, board.ManualBasePoints);
        Assert.Equal(0, board.ActiveNodeCount);
        Assert.Equal(0, board.UsedPoints);

        for (int region = 0; region < PactBoardPlan.RegionCount; region++)
        {
            Assert.Equal(6, board.Nodes.Count(n => n.RegionIndex == region && n.Ring == PactBoardRing.Inner));
            Assert.Equal(3, board.Nodes.Count(n => n.RegionIndex == region && n.Ring == PactBoardRing.Middle));
            Assert.Equal(1, board.Nodes.Count(n => n.RegionIndex == region && n.Ring == PactBoardRing.Outer));
        }

        Assert.Equal("区域一 · 内环 1", board.FindNode("r0-inner-0")!.Label);
        Assert.Equal("区域三 · 外环 1", board.FindNode("r2-outer-0")!.Label);
    }

    [Fact]
    public void Board_Supports_Manual_Node_Editing_And_Point_Tracking()
    {
        PactBoardPlan board = PactBoardPlan.CreateDefault();
        PactBoardNode node = board.FindNode("r1-middle-1")!;

        Assert.True(board.SetNodeActive(node.Id, true));
        Assert.False(board.SetNodeActive(node.Id, true));
        Assert.Equal(1, board.UsedPoints);
        Assert.Equal(1, board.ActiveNodeCount);
        Assert.Equal(1, board.ActiveCount(1, PactBoardRing.Middle));

        Assert.True(board.UpdateNode(node.Id, "手动节点", "额外 +10% 伤害"));
        Assert.Equal("手动节点", node.Label);
        Assert.Equal("额外 +10% 伤害", node.Effect);
        Assert.False(board.UpdateNode(node.Id, "手动节点", "额外 +10% 伤害"));
        Assert.False(board.UpdateNode("missing", "x", "y"));

        board.ManualBasePoints = 12;
        Assert.Equal(12, board.ManualBasePoints);

        board.Reset();
        Assert.Equal(PactBoardPlan.DefaultManualBasePoints, board.ManualBasePoints);
        Assert.Equal(0, board.ActiveNodeCount);
        Assert.Equal(string.Empty, node.Effect);
        Assert.Equal("区域二 · 中环 2", node.Label);
    }
}
