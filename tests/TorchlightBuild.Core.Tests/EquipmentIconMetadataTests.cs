using TorchlightBuild.Core;
using TorchlightBuild.Core.Equipment;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>装备 / 传奇 / 渴瘾图标的 URL → 本地 PNG 文件名映射（源图比例不变，由界面等比显示）。</summary>
public class EquipmentIconMetadataTests
{
    [Fact]
    public void Icon_File_Name_Derivation_Removes_Query_And_Changes_Extension()
    {
        Assert.Equal("Icon_Equip_Weapon_Claw_Epic_101_112.png",
            IconFileNaming.ToPngFileName("https://cdn.tlidb.com/x/Icon_Equip_Weapon_Claw_Epic_101_112.webp?v=2"));
        Assert.Equal("Icon.png", IconFileNaming.ToPngFileName("https://cdn.tlidb.com/x/Icon.webp#fragment"));
        Assert.Equal(string.Empty, IconFileNaming.ToPngFileName(""));
        Assert.Equal(string.Empty, IconFileNaming.ToPngFileName(null));
    }

    [Fact]
    public void All_Equipment_Definitions_Have_Icon_Urls_And_File_Names()
    {
        IReadOnlyList<EquipmentBaseDefinition> bases = EquipmentBaseDatabase.Default.Bases;
        IReadOnlyList<LegendaryEquipmentDefinition> legendary = LegendaryEquipmentDatabase.Default.Items;
        IReadOnlyList<VoraxLimbDefinition> limbs = VoraxDatabase.Default.Limbs;

        Assert.Equal(627, bases.Count);
        Assert.Equal(338, legendary.Count);
        Assert.Equal(10, limbs.Count);
        Assert.All(bases, item =>
        {
            Assert.False(string.IsNullOrWhiteSpace(item.IconUrl));
            Assert.EndsWith(".png", item.IconFileName);
        });
        Assert.All(legendary, item =>
        {
            Assert.False(string.IsNullOrWhiteSpace(item.IconUrl));
            Assert.EndsWith(".png", item.IconFileName);
        });
        Assert.All(limbs, item =>
        {
            Assert.False(string.IsNullOrWhiteSpace(item.IconUrl));
            Assert.EndsWith(".png", item.IconFileName);
        });
    }
}
