namespace TorchlightBuild.Core.Equipment;

/// <summary>装备品质类别：打造装备（默认粉色）与传奇装备（默认暗金色）。</summary>
public enum EquipmentRarity
{
    /// <summary>打造装备，默认品质。</summary>
    Crafted = 0,

    /// <summary>传奇装备。</summary>
    Legendary = 1,
}

/// <summary><see cref="EquipmentRarity"/> 的展示名与默认颜色。</summary>
public static class EquipmentRarities
{
    /// <summary>打造装备默认粉色（深底高对比亮粉）。</summary>
    public const string CraftedColorHex = "#F07AC8";

    /// <summary>传奇装备默认暗金色。</summary>
    public const string LegendaryColorHex = "#C89B3C";

    public static string DisplayName(this EquipmentRarity rarity) => rarity switch
    {
        EquipmentRarity.Legendary => "传奇",
        _ => "打造",
    };

    public static string ColorHex(this EquipmentRarity rarity) => rarity switch
    {
        EquipmentRarity.Legendary => LegendaryColorHex,
        _ => CraftedColorHex,
    };
}
