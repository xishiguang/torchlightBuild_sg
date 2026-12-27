using TorchlightBuild.Core;
using TorchlightBuild.Core.Affix;
using TorchlightBuild.Core.Divinities;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>校验冥王神格词缀库（116 条）、三种完整神格与神格装载状态。</summary>
public class NetherKingDivinityTests
{
    private static readonly NetherKingDivinityDatabase Db = NetherKingDivinityDatabase.Default;
    private static readonly NetherKingDivinityAffixLibrary Library = NetherKingDivinityAffixLibrary.Default;

    [Fact]
    public void Database_Loads_Three_Types_And_116_Affixes()
    {
        Assert.Equal(3, Db.TypeCount);
        Assert.Equal(116, Db.AffixCount);
        Assert.Equal(116, Library.Count);
        Assert.Equal(116, Library.All.Count);
        Assert.Equal(1, Db.MaxEquipped);
        Assert.Equal(3, Db.SlotCount);

        Assert.Equal(20, Db.ByKind(NetherKingDivinityAffixKind.Small).Count);
        Assert.Equal(20, Db.ByKind(NetherKingDivinityAffixKind.Medium).Count);
        Assert.Equal(21, Db.ByKind(NetherKingDivinityAffixKind.LegendaryMedium).Count);
        Assert.Equal(55, Db.ByKind(NetherKingDivinityAffixKind.Pinnacle).Count);
        Assert.Equal(116, NetherKingDivinityAffixKinds.All.Sum(k => Library.ByKind(k).Count));
    }

    [Fact]
    public void AffixIds_SourceIds_And_Texts_Are_Unique_And_NonEmpty()
    {
        Assert.Equal(116, Library.All.Select(a => a.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(116, Library.All.Select(a => a.SourceId).Distinct(StringComparer.Ordinal).Count());
        Assert.All(Library.All, affix =>
        {
            Assert.StartsWith("divinity.nether-king.", affix.Id);
            Assert.False(string.IsNullOrWhiteSpace(affix.Text));
            Assert.NotEmpty(affix.Lines);
            Assert.Equal(affix.KindName, affix.Name);
            Assert.Equal($"冥王的神格 · {affix.KindName}", affix.Category);
            Assert.Equal(new[] { AffixTags.Divinity, "冥王的神格", affix.KindName }, affix.Tags);
        });
    }

    [Fact]
    public void Known_Affixes_Match_Tlidb_Text()
    {
        NetherKingDivinityAffixDefinition damage = Library.Find("divinity.nether-king.90000000")!;
        Assert.Equal(NetherKingDivinityAffixKind.Small, damage.Kind);
        Assert.Equal("+9% 伤害", damage.Text);

        NetherKingDivinityAffixDefinition physical = Library.Find("divinity.nether-king.90000002")!;
        Assert.Equal("你与召唤物的攻击和法术附加 7 - 8 点物理伤害", physical.Text);

        NetherKingDivinityAffixDefinition banishment = Library.Find("divinity.nether-king.92200001")!;
        Assert.Equal(NetherKingDivinityAffixKind.Pinnacle, banishment.Kind);
        Assert.Contains("放逐", banishment.Text);
        Assert.Contains("光环效果", banishment.Text);

        NetherKingDivinityAffixDefinition judgment = Library.Find("divinity.nether-king.92300005")!;
        Assert.Equal("审判效果激活时，连线上的非传奇神格石板，效果提升系数 +10%", judgment.Text);
        Assert.Equal("92300005", judgment.SourceId);

        Assert.Null(Library.Find("divinity.nether-king.00000000"));
        Assert.Null(Library.Find(null));
    }

    [Fact]
    public void Types_Include_Names_Icons_Descriptions_And_Banishment_Effects()
    {
        NetherKingDivinityTypeDefinition judgment = Db.FindType(NetherKingDivinityTypeIds.Judgment)!;
        Assert.Equal("冥王的神格：审判", judgment.Name);
        Assert.Equal("审判", judgment.ShortName);
        Assert.Equal("divinity_judgment.png", judgment.Icon);
        Assert.Contains("40%", judgment.Description);
        Assert.Empty(judgment.Effects);
        Assert.Equal(new[] { "审判" }, judgment.Keywords);

        NetherKingDivinityTypeDefinition contamination = Db.FindType(NetherKingDivinityTypeIds.Contamination)!;
        Assert.Equal("冥王的神格：侵染", contamination.Name);
        Assert.Equal("侵染", contamination.ShortName);
        Assert.Contains("-88%", contamination.Description);
        Assert.Empty(contamination.Effects);

        NetherKingDivinityTypeDefinition banishment = Db.FindType(NetherKingDivinityTypeIds.Banishment)!;
        Assert.Equal("冥王的神格：放逐", banishment.Name);
        Assert.Equal("放逐", banishment.ShortName);
        Assert.Equal(10, banishment.Effects.Count);
        Assert.Equal(
            new[]
            {
                "放逐：破击", "放逐：斩击", "放逐：影袭", "放逐：迸发", "放逐：恶兆",
                "放逐：迷沼", "放逐：投射", "放逐：供养", "放逐：纠缠", "放逐：不灭",
            },
            banishment.Effects.Select(e => e.Name));
        Assert.All(banishment.Effects, e => Assert.NotEmpty(e.Lines));
        Assert.Equal(11, banishment.Keywords.Count);
        Assert.Contains("效果：不灭", banishment.Keywords);

        Assert.Null(Db.FindType("unknown"));
    }

    [Fact]
    public void AffixKind_Parse_Supports_DisplayName_And_Key()
    {
        Assert.True(NetherKingDivinityAffixKinds.TryParse("小型冥王天赋点", out NetherKingDivinityAffixKind small));
        Assert.Equal(NetherKingDivinityAffixKind.Small, small);
        Assert.True(NetherKingDivinityAffixKinds.TryParse("pinnacle", out NetherKingDivinityAffixKind pinnacle));
        Assert.Equal(NetherKingDivinityAffixKind.Pinnacle, pinnacle);
        Assert.Equal("legendary", NetherKingDivinityAffixKind.LegendaryMedium.Key());
        Assert.Equal("传奇中型", NetherKingDivinityAffixKind.LegendaryMedium.ShortName());
        Assert.False(NetherKingDivinityAffixKinds.TryParse("核心天赋", out _));
    }

    [Fact]
    public void Loadout_Installs_One_Divinity_And_Manages_Three_Slots()
    {
        NetherKingDivinityTypeDefinition judgment = Db.FindType(NetherKingDivinityTypeIds.Judgment)!;
        NetherKingDivinityAffixDefinition small = Library.Find("divinity.nether-king.90000000")!;
        NetherKingDivinityAffixDefinition legendary = Library.Find("divinity.nether-king.90000100")!;
        NetherKingDivinityAffixDefinition pinnacle = Library.Find("divinity.nether-king.90000200")!;

        var loadout = new NetherKingDivinityLoadout(Db.SlotCount);
        Assert.False(loadout.HasInstalled);
        Assert.Null(loadout.Installed);
        Assert.Equal(3, loadout.SlotCount);
        Assert.Equal(3, loadout.EmptySlotCount);
        Assert.False(loadout.SetAffix(0, small));

        NetherKingDivinityInstance instance = loadout.Install(judgment);
        Assert.True(loadout.HasInstalled);
        Assert.Equal(1, loadout.Count);
        Assert.Same(instance, loadout.Installed);
        Assert.Equal("divinity1", instance.InstanceId);
        Assert.Equal(3, instance.SlotCount);
        Assert.Equal(0, instance.FilledCount);
        Assert.False(instance.IsComplete);
        Assert.All(instance.AffixSlots, Assert.Null);

        // 最多同时安装 1 枚
        Assert.Throws<InvalidOperationException>(() => loadout.Install(judgment));

        Assert.True(loadout.SetAffix(0, small));
        Assert.True(loadout.SetAffix(1, legendary));
        Assert.True(loadout.SetAffix(2, pinnacle));
        Assert.Equal(3, loadout.FilledCount);
        Assert.True(instance.IsComplete);
        Assert.Equal(0, loadout.EmptySlotCount);
        Assert.Equal(new[] { small, legendary, pinnacle }, instance.Affixes);

        // 同一词缀允许写入多个孔位；索引越界返回 false
        Assert.True(loadout.SetAffix(1, small));
        Assert.Equal(2, instance.Affixes.Count(a => ReferenceEquals(a, small)));
        Assert.False(loadout.SetAffix(-1, small));
        Assert.False(loadout.SetAffix(3, small));
        Assert.False(loadout.ClearAffix(3));

        // 清空孔位
        Assert.True(loadout.ClearAffix(2));
        Assert.Equal(2, loadout.FilledCount);
        Assert.Null(instance.AffixSlots[2]);
        Assert.False(loadout.ClearAffix(2));

        // 复制副本与原件隔离
        NetherKingDivinityInstance copy = instance.CreateCopy("copy");
        Assert.Equal(instance.AffixSlots, copy.AffixSlots);
        Assert.True(copy.ClearAffix(0));
        Assert.NotNull(instance.AffixSlots[0]);

        // 移除后可以重新安装
        Assert.True(loadout.Remove());
        Assert.False(loadout.HasInstalled);
        Assert.False(loadout.Remove());
        NetherKingDivinityInstance second = loadout.Install(judgment);
        Assert.Equal("divinity2", second.InstanceId);
        Assert.Equal(0, second.FilledCount);
    }

    [Fact]
    public void Loadout_Replace_Switches_Type_And_Clears_Slots()
    {
        NetherKingDivinityTypeDefinition judgment = Db.FindType(NetherKingDivinityTypeIds.Judgment)!;
        NetherKingDivinityTypeDefinition banishment = Db.FindType(NetherKingDivinityTypeIds.Banishment)!;
        var loadout = new NetherKingDivinityLoadout(Db.SlotCount);

        NetherKingDivinityInstance first = loadout.Install(judgment);
        Assert.True(loadout.SetAffix(0, Library.Find("divinity.nether-king.90000000")));

        NetherKingDivinityInstance replaced = loadout.Replace(banishment);
        Assert.NotSame(first, replaced);
        Assert.Same(banishment, replaced.Type);
        Assert.Equal("divinity2", replaced.InstanceId);
        Assert.Equal(0, replaced.FilledCount);
        Assert.Same(replaced, loadout.Installed);
    }

    [Fact]
    public void BuildState_Shares_Installed_Divinity_And_Notifies()
    {
        var state = new BuildState();
        var changed = new List<string?>();
        state.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        NetherKingDivinityTypeDefinition judgment = Db.FindType(NetherKingDivinityTypeIds.Judgment)!;
        NetherKingDivinityInstance instance = state.Divinities.Install(judgment);
        state.NotifyDivinitiesChanged();

        Assert.Same(instance, state.Divinities.Installed);
        Assert.Contains(nameof(BuildState.Divinities), changed);
        Assert.Equal(3, state.Divinities.SlotCount);
    }
}
