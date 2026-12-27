using TorchlightBuild.Core.PactSpirits;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>校验命运数据库、安装资格、双生天命激活与契灵抵消规则。</summary>
public class DestinyTests
{
    private static readonly DestinyDatabase Db = DestinyDatabase.Default;
    private static readonly PactSpiritDatabase PactDb = PactSpiritDatabase.Default;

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
        Assert.Equal(5, Db.MaxKismet);
        Assert.Equal(1, Db.MaxUndetermined);
        Assert.NotEmpty(Db.Rules);
        Assert.NotEmpty(Db.HelpTexts);
        Assert.Contains(Db.Rules, rule => rule.Contains("安装资格上限 9"));
        Assert.Contains(Db.Rules, rule => rule.Contains("需要同时安装两个相同条目"));
        Assert.Contains(Db.Rules, rule => rule.Contains("抵消"));
    }

    [Fact]
    public void Known_Destinies_Match_Tlidb_Data()
    {
        DestinyDefinition fire = Db.Find("Micro_Fate_Fire_Resistance")!;
        Assert.Equal("小型宿命：火焰抗性", fire.Name);
        Assert.Equal(DestinyCategory.Small, fire.Category);
        Assert.Contains("火焰抗性", fire.EffectText);
        Assert.Contains("替换一个小型天赋点", fire.Footer);
        Assert.True(fire.HasIcon);

        DestinyDefinition strength = Db.Find("Medium_Fate_Strength")!;
        Assert.Equal(DestinyCategory.Medium, strength.Category);
        Assert.Contains("力量", strength.EffectText);
        Assert.Contains("替换一个中型天赋点", strength.Footer);

        DestinyDefinition dual = Db.Find("Dual_Kismet_Solid_Rock")!;
        Assert.Equal("双生天命：坚岩", dual.Name);
        Assert.Equal(DestinyCategory.DualKismet, dual.Category);
        Assert.True(dual.IsDualKismet);
        Assert.Equal(DestinySlotGroup.Kismet, dual.SlotGroup);
        Assert.Contains(dual.EffectLines, line => line.Contains("两个该天命"));

        DestinyDefinition undetermined = Db.Find("Undetermined_Fate")!;
        Assert.Equal("未定宿命", undetermined.Name);
        Assert.Equal(DestinyCategory.Undetermined, undetermined.Category);
        Assert.True(undetermined.IsUndetermined);
        Assert.Equal(DestinySlotGroup.Undetermined, undetermined.SlotGroup);
        Assert.Contains("扩展若干个额外的命运槽位", undetermined.EffectText);

        Assert.Null(Db.Find("missing-destiny"));
    }

    [Fact]
    public void Installing_A_Destiny_Cancels_Pactspirit_Stats_And_Contract_Points()
    {
        var loadout = new PactSpiritLoadout();
        PactSpiritDefinition redUmbrella = PactDb.Find("Red_Umbrella")!;
        DestinyDefinition fire = Db.Find("Micro_Fate_Fire_Resistance")!;

        Assert.True(loadout.SetBattle(0, redUmbrella));
        Assert.Equal(2, loadout.ActiveContractPointBonus);
        Assert.False(loadout.BattleSlots[0].IsOffset);
        Assert.Equal(2, loadout.BattleSlots[0].ContractPointBonus);

        Assert.True(loadout.InstallDestiny(0, fire));
        Assert.True(loadout.BattleSlots[0].IsOffset);
        Assert.Equal(1, loadout.BattleSlots[0].DestinyCount);
        Assert.Equal(0, loadout.BattleSlots[0].ContractPointBonus);
        Assert.Equal(0, loadout.ActiveContractPointBonus);
        Assert.Equal(1, loadout.SmallDestinyCount);
        Assert.Single(loadout.InstalledDestinies);
        Assert.True(loadout.InstalledDestinies[0].IsActive);

        Assert.True(loadout.RemoveDestiny(0, 0));
        Assert.False(loadout.BattleSlots[0].IsOffset);
        Assert.Equal(2, loadout.ActiveContractPointBonus);
        Assert.Equal(0, loadout.SmallDestinyCount);
        Assert.Empty(loadout.BattleSlots[0].Destinies);
    }

    [Fact]
    public void Destiny_Cannot_Be_Installed_On_Empty_Slot_Or_Drop_Pactspirit()
    {
        var loadout = new PactSpiritLoadout();
        DestinyDefinition fire = Db.Find("Micro_Fate_Fire_Resistance")!;
        Assert.False(loadout.CanInstallDestiny(0, fire, out string? reason));
        Assert.Contains("战斗契灵", reason);
        Assert.False(loadout.InstallDestiny(0, fire));

        Assert.Throws<ArgumentException>(() => loadout.SetBattle(0, PactDb.Find("Mistville_Orphan")));
        Assert.Equal(0, loadout.Count);
    }

    [Fact]
    public void Small_Medium_Kismet_And_Undetermined_Install_Limits_Are_Enforced()
    {
        DestinyDefinition small = Db.Find("Micro_Fate_Fire_Resistance")!;
        DestinyDefinition medium = Db.Find("Medium_Fate_Strength")!;
        DestinyDefinition kismet = Db.Find("Kismet_Double_Blade")!;
        DestinyDefinition dual = Db.Find("Dual_Kismet_Solid_Rock")!;
        DestinyDefinition undetermined = Db.Find("Undetermined_Fate")!;
        PactSpiritDefinition redUmbrella = PactDb.Find("Red_Umbrella")!;

        var smallLoadout = new PactSpiritLoadout();
        smallLoadout.SetBattle(0, redUmbrella);
        for (int i = 0; i < DestinyRules.MaxSmall; i++)
        {
            Assert.True(smallLoadout.InstallDestiny(0, small));
        }

        Assert.False(smallLoadout.CanInstallDestiny(0, small, out string? smallReason));
        Assert.Contains("小型宿命", smallReason);
        Assert.Equal(9, smallLoadout.SmallDestinyCount);

        var mediumLoadout = new PactSpiritLoadout();
        mediumLoadout.SetBattle(0, redUmbrella);
        for (int i = 0; i < DestinyRules.MaxMedium; i++)
        {
            Assert.True(mediumLoadout.InstallDestiny(0, medium));
        }

        Assert.False(mediumLoadout.InstallDestiny(0, medium));
        Assert.Equal(4, mediumLoadout.MediumDestinyCount);

        var kismetLoadout = new PactSpiritLoadout();
        kismetLoadout.SetBattle(0, redUmbrella);
        for (int i = 0; i < DestinyRules.MaxKismet - 1; i++)
        {
            Assert.True(kismetLoadout.InstallDestiny(0, kismet));
        }

        Assert.True(kismetLoadout.InstallDestiny(0, dual));
        Assert.Equal(5, kismetLoadout.KismetDestinyCount);
        Assert.False(kismetLoadout.InstallDestiny(0, kismet));

        var undeterminedLoadout = new PactSpiritLoadout();
        undeterminedLoadout.SetBattle(0, redUmbrella);
        Assert.True(undeterminedLoadout.InstallDestiny(0, undetermined));
        Assert.Equal(1, undeterminedLoadout.UndeterminedDestinyCount);
        Assert.False(undeterminedLoadout.InstallDestiny(0, undetermined));
    }

    [Fact]
    public void Dual_Kismet_Activates_Only_With_Two_Identical_Installed()
    {
        var loadout = new PactSpiritLoadout();
        DestinyDefinition dual = Db.Find("Dual_Kismet_Solid_Rock")!;
        loadout.SetBattle(0, PactDb.Find("Red_Umbrella")!);

        Assert.False(loadout.IsDestinyActive(dual));
        Assert.True(loadout.InstallDestiny(0, dual));
        Assert.Equal(1, loadout.CountDestiny(dual));
        Assert.False(loadout.IsDestinyActive(dual));
        Assert.False(loadout.InstalledDestinies[0].IsActive);

        Assert.False(loadout.InstallDestiny(1, dual));
        Assert.True(loadout.SetBattle(1, PactDb.Find("Traveling_Lizard_-_Green_Leaf")!));
        Assert.True(loadout.InstallDestiny(1, dual));
        Assert.Equal(2, loadout.CountDestiny(dual));
        Assert.True(loadout.IsDestinyActive(dual));
        Assert.All(loadout.InstalledDestinies, item => Assert.True(item.IsActive));
    }

    [Fact]
    public void Replacing_Or_Clearing_Pactspirit_Removes_Its_Destinies()
    {
        var loadout = new PactSpiritLoadout();
        DestinyDefinition fire = Db.Find("Micro_Fate_Fire_Resistance")!;
        DestinyDefinition strength = Db.Find("Medium_Fate_Strength")!;
        loadout.SetBattle(0, PactDb.Find("Red_Umbrella")!);
        loadout.InstallDestiny(0, fire);
        loadout.InstallDestiny(0, strength);
        Assert.Equal(2, loadout.BattleSlots[0].DestinyCount);

        Assert.True(loadout.SetBattle(0, PactDb.Find("Traveling_Lizard_-_Green_Leaf")!));
        Assert.Empty(loadout.BattleSlots[0].Destinies);
        Assert.False(loadout.BattleSlots[0].IsOffset);
        Assert.Equal(1, loadout.ActiveContractPointBonus);

        loadout.InstallDestiny(0, fire);
        Assert.True(loadout.ClearBattle(0));
        Assert.Empty(loadout.BattleSlots[0].Destinies);
        Assert.Equal(0, loadout.Count);
        Assert.Equal(0, loadout.ActiveContractPointBonus);
    }
}
