using TorchlightBuild.Core.PactSpirits;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>校验契灵数据库、专属契约盘数据与战斗槽位。</summary>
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
    public void Battle_Pactspirits_Have_Original_Effects()
    {
        Assert.All(Db.Battle, item =>
        {
            Assert.True(item.IsBattle);
            Assert.False(item.IsDropOnly);
            Assert.False(string.IsNullOrWhiteSpace(item.Overview));
            Assert.False(string.IsNullOrWhiteSpace(item.EnhancementName));
            Assert.NotEmpty(item.EnhancementModifiers);
            Assert.NotEmpty(item.AscensionRewards);
        });

        Assert.Equal("狂暴", Db.Find("Red_Umbrella")!.EnhancementName);
        Assert.Equal("雾都孤女", Db.Find("Mistville_Orphan")!.Name);
    }

    [Fact]
    public void Every_Battle_Pactspirit_Has_Real_Contract_Board_Nodes()
    {
        Assert.All(Db.Battle, item =>
        {
            Assert.True(item.HasContractBoard);
            Assert.Equal(16, item.ContractNodes.Count);
            Assert.Equal(10, item.GainNodes.Count);
            Assert.Equal(6, item.GainNodes.Count(node => node.Kind == PactContractNodeKind.Inner));
            Assert.Equal(3, item.GainNodes.Count(node => node.Kind == PactContractNodeKind.Middle));
            Assert.Equal(1, item.GainNodes.Count(node => node.Kind == PactContractNodeKind.Outer));
            Assert.Equal(6, item.InnerNodes.Count);
            Assert.Equal(3, item.MiddleNodes.Count);
            Assert.NotNull(item.OuterNode);
            Assert.True(item.OuterNode!.IsOuterNode);
            Assert.Equal(5, item.FateSlots.Count);
            Assert.NotNull(item.UndeterminedFateSlot);
            Assert.All(item.InnerNodes, node => Assert.True(node.IsInnerNode));
            Assert.All(item.MiddleNodes, node => Assert.True(node.IsMiddleNode));
            Assert.All(item.GainNodes, node =>
            {
                Assert.False(string.IsNullOrWhiteSpace(node.Name));
                Assert.NotEmpty(node.EffectLines);
                Assert.True(node.HasIcon);
            });
        });

        Assert.All(Db.Drops, item =>
        {
            Assert.False(item.HasContractBoard);
            Assert.Empty(item.ContractNodes);
        });

        Assert.Equal(166, Db.Battle
            .SelectMany(item => item.ContractNodes)
            .Where(node => node.HasIcon)
            .Select(node => node.Icon)
            .Distinct()
            .Count());
    }

    [Fact]
    public void Known_Pactspirit_Board_Matches_Tlidb_Detail_Page()
    {
        PactSpiritDefinition redUmbrella = Db.Find("Red_Umbrella")!;
        Assert.Equal("赤伞", redUmbrella.Name);
        Assert.Equal(PactSpiritCategory.Attack, redUmbrella.Category);
        Assert.Equal(PactSpiritRarity.Legendary, redUmbrella.Rarity);
        Assert.Contains("瘫痪", redUmbrella.EnhancementModifiers[0]);

        PactContractNodeDefinition[] gain = redUmbrella.GainNodes.ToArray();
        Assert.Equal("攻击伤害Ⅰ", gain[0].Name);
        Assert.Equal("+12% 攻击伤害", gain[0].EffectText);
        Assert.Equal("UI_Contract_Small6_Icon_64.png", gain[0].Icon);
        Assert.Equal(PactContractNodeKind.Inner, gain[0].Kind);
        Assert.Equal("攻击伤害Ⅰ", gain[1].Name);

        Assert.Equal("攻击伤害Ⅱ", gain[6].Name);
        Assert.Equal("+24% 攻击伤害", gain[6].EffectText);
        Assert.Equal(PactContractNodeKind.Middle, gain[6].Kind);
        Assert.Equal("狂暴", gain[9].Name);
        Assert.Contains("瘫痪", gain[9].EffectText);
        Assert.Equal(PactContractNodeKind.Outer, gain[9].Kind);
        Assert.Equal("UI_Contract_Large4_Icon_64.png", gain[9].Icon);

        Assert.Equal("未定宿命槽位", redUmbrella.UndeterminedFateSlot!.Name);
        Assert.Equal("UI_Contract_Small62_Icon_64.png", redUmbrella.UndeterminedFateSlot.Icon);
        Assert.All(redUmbrella.FateSlots, slot => Assert.Equal("命运槽位", slot.Name));

        Assert.Equal(20, Db.Find("Awooawoo_-_Violet")!.EnhancementId);
        Assert.Equal(37, redUmbrella.EnhancementId);
        Assert.Equal(10, redUmbrella.EnhancementLevel);
    }

    [Fact]
    public void Battle_Pactspirits_Have_Six_Levels_With_Distinct_Outer_Effects()
    {
        Assert.All(Db.Battle, item =>
        {
            Assert.Equal(6, item.LevelEffects.Count);
            Assert.Equal(new[] { 1, 2, 3, 4, 5, 6 }, item.LevelEffects.Select(effect => effect.Level).ToArray());
            Assert.All(item.LevelEffects, effect => Assert.NotEmpty(effect.Lines));
        });

        PactSpiritDefinition awoo = Db.Find("Awooawoo_-_Violet")!;
        Assert.Equal(new[] { "额外 +5% 伤害；额外 +5% 召唤物伤害" }, awoo.GetLevelEffectLines(1));
        Assert.Equal(
            new[] { "额外 +7% 伤害；额外 +7% 召唤物伤害", "额外 +3% 对周围敌人造成的攻击伤害", "额外 +4% 伤害" },
            awoo.GetLevelEffectLines(6));
        Assert.NotEqual(awoo.GetLevelEffectText(1), awoo.GetLevelEffectText(6));
        // 超出范围按 1~6 级夹取；没有等级数据的定义回退为进攻强化原始词条
        Assert.Equal(awoo.GetLevelEffectLines(6), awoo.GetLevelEffectLines(99));
        Assert.Equal(awoo.GetLevelEffectLines(1), awoo.GetLevelEffectLines(0));
        var noLevelData = new PactSpiritDefinition("x", "x", "x", PactSpiritCategory.Attack, PactSpiritRarity.Magic, "", "", "", "进攻强化", new[] { "基础" }, Array.Empty<string>(), "", 0, 0, "");
        Assert.Equal(new[] { "基础" }, noLevelData.GetLevelEffectLines(1));

        var loadout = new PactSpiritLoadout();
        Assert.True(loadout.SetBattle(0, awoo));
        Assert.Equal(PactSpiritLevelRules.DefaultLevel, loadout.BattleSlots[0].Level);
        Assert.Equal(6, loadout.BattleSlots[0].Level);

        PactSpiritDefinition red = Db.Find("Red_Umbrella")!;
        Assert.True(loadout.SetBattle(1, red, 2));
        Assert.Equal(2, loadout.BattleSlots[1].Level);
        // 同一契灵允许在重新加入时改等级
        Assert.True(loadout.SetBattle(1, red, 5));
        Assert.Equal(5, loadout.BattleSlots[1].Level);
        Assert.False(loadout.SetBattle(1, red, 5));

        loadout.BattleSlots[0].Level = 99;
        Assert.Equal(PactSpiritLevelRules.MaxLevel, loadout.BattleSlots[0].Level);
        loadout.BattleSlots[0].Level = 0;
        Assert.Equal(PactSpiritLevelRules.MinLevel, loadout.BattleSlots[0].Level);
        Assert.True(loadout.ClearBattle(1));
        Assert.Equal(PactSpiritLevelRules.DefaultLevel, loadout.BattleSlots[1].Level);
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
    public void Loadout_Tracks_Three_Battle_Slots()
    {
        var loadout = new PactSpiritLoadout();
        PactSpiritDefinition magic = Db.Find("Awooawoo_-_Violet")!;
        PactSpiritDefinition rare = Db.Find("Traveling_Lizard_-_Green_Leaf")!;
        PactSpiritDefinition legendary = Db.Find("Red_Umbrella")!;

        Assert.Equal(3, loadout.SlotCount);
        Assert.Equal(0, loadout.Count);

        Assert.False(loadout.SetBattle(-1, magic));
        Assert.False(loadout.SetBattle(3, magic));
        Assert.True(loadout.SetBattle(0, magic));
        Assert.True(loadout.SetBattle(1, rare));
        Assert.True(loadout.SetBattle(2, legendary));
        Assert.False(loadout.SetBattle(2, legendary));
        Assert.Equal(3, loadout.Count);
        Assert.Equal(new[] { magic, rare, legendary }, loadout.BattlePactspirits);

        Assert.True(loadout.ClearBattle(2));
        Assert.Equal(2, loadout.Count);

        loadout.Clear();
        Assert.Equal(0, loadout.Count);
    }

    [Fact]
    public void Ring_Groups_Map_To_Small_Medium_And_Permanent_Outer_Nodes()
    {
        PactSpiritDefinition redUmbrella = Db.Find("Red_Umbrella")!;
        Assert.Equal(6, redUmbrella.InnerNodes.Count);
        Assert.Equal(3, redUmbrella.MiddleNodes.Count);
        Assert.NotNull(redUmbrella.OuterNode);

        Assert.All(redUmbrella.InnerNodes, node => Assert.Equal(PactContractNodeKind.Inner, node.Kind));
        Assert.All(redUmbrella.MiddleNodes, node => Assert.Equal(PactContractNodeKind.Middle, node.Kind));
        Assert.Equal(PactContractNodeKind.Outer, redUmbrella.OuterNode!.Kind);
        Assert.Equal("攻击伤害Ⅰ", redUmbrella.InnerNodes[0].Name);
        Assert.Equal("攻击伤害Ⅱ", redUmbrella.MiddleNodes[0].Name);
        Assert.Equal("狂暴", redUmbrella.OuterNode.Name);

        Assert.Equal(10, redUmbrella.InnerNodes.Count + redUmbrella.MiddleNodes.Count + 1);
    }
}
