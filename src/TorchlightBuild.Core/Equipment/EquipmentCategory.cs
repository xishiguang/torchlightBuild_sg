namespace TorchlightBuild.Core.Equipment;

/// <summary>
/// 装备大类（装备物品库的分类）：单手 / 双手 / 头部 / 胸甲 / 手套 / 鞋子 / 盾牌 / 项链 / 戒指 / 灵戒 / 腰带。
/// 与 tlidb Craft 页的装备类型对应关系见 <see cref="EquipmentDatabase"/>。
/// </summary>
public enum EquipmentCategory
{
    /// <summary>单手武器：爪 / 匕首 / 单手剑 / 单手锤 / 单手斧 / 法杖 / 灵杖 / 魔杖 / 手杖 / 手枪。</summary>
    OneHand,

    /// <summary>双手武器：双手剑 / 双手锤 / 双手斧 / 锡杖 / 武杖 / 弓 / 弩 / 火枪 / 火炮。</summary>
    TwoHand,

    /// <summary>头部：力量头部 / 敏捷头部 / 智慧头部。</summary>
    Head,

    /// <summary>胸甲：力量胸甲 / 敏捷胸甲 / 智慧胸甲。</summary>
    Chest,

    /// <summary>手套：力量手套 / 敏捷手套 / 智慧手套。</summary>
    Gloves,

    /// <summary>鞋子：力量鞋子 / 敏捷鞋子 / 智慧鞋子。</summary>
    Boots,

    /// <summary>盾牌：力量盾牌 / 敏捷盾牌 / 智慧盾牌。</summary>
    Shield,

    /// <summary>项链。</summary>
    Necklace,

    /// <summary>戒指。</summary>
    Ring,

    /// <summary>灵戒（召唤物向戒指）。</summary>
    SpiritRing,

    /// <summary>腰带。</summary>
    Belt,
}

/// <summary><see cref="EquipmentCategory"/> 的展示顺序、显示名与解析。</summary>
public static class EquipmentCategories
{
    /// <summary>全部装备大类，顺序与装备库 / tlidb Craft 页一致。</summary>
    public static IReadOnlyList<EquipmentCategory> All { get; } = new[]
    {
        EquipmentCategory.OneHand,
        EquipmentCategory.TwoHand,
        EquipmentCategory.Head,
        EquipmentCategory.Chest,
        EquipmentCategory.Gloves,
        EquipmentCategory.Boots,
        EquipmentCategory.Shield,
        EquipmentCategory.Necklace,
        EquipmentCategory.Ring,
        EquipmentCategory.SpiritRing,
        EquipmentCategory.Belt,
    };

    /// <summary>分类显示名（中文），也是 equipments.json 中 <c>category</c> 字段的取值。</summary>
    public static string DisplayName(this EquipmentCategory category) => category switch
    {
        EquipmentCategory.OneHand => "单手",
        EquipmentCategory.TwoHand => "双手",
        EquipmentCategory.Head => "头部",
        EquipmentCategory.Chest => "胸甲",
        EquipmentCategory.Gloves => "手套",
        EquipmentCategory.Boots => "鞋子",
        EquipmentCategory.Shield => "盾牌",
        EquipmentCategory.Necklace => "项链",
        EquipmentCategory.Ring => "戒指",
        EquipmentCategory.SpiritRing => "灵戒",
        EquipmentCategory.Belt => "腰带",
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, "未知的装备分类。"),
    };

    /// <summary>按显示名（中文）解析分类；无法识别返回 <c>false</c>。</summary>
    public static bool TryParse(string? displayName, out EquipmentCategory category)
    {
        if (!string.IsNullOrWhiteSpace(displayName))
        {
            string trimmed = displayName.Trim();
            foreach (EquipmentCategory candidate in All)
            {
                if (string.Equals(candidate.DisplayName(), trimmed, StringComparison.Ordinal))
                {
                    category = candidate;
                    return true;
                }
            }
        }

        category = default;
        return false;
    }
}
