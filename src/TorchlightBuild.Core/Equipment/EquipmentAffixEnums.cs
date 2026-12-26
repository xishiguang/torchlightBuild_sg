namespace TorchlightBuild.Core.Equipment;

/// <summary>
/// 装备词缀类别（tlidb 装备详情页「打造」页签里的四类词缀）：
/// 前缀 / 后缀（打造词缀，带词缀库与 T0+ ~ T7 全部 T 阶）与 基础词缀 / 侵蚀基底（单档词缀）。
/// </summary>
public enum EquipmentAffixCategory
{
    /// <summary>前缀：来自「前缀」表，带词缀库（初阶 / 进阶 / 至臻词缀），T 阶 T0+ ~ T7。</summary>
    Prefix,

    /// <summary>后缀：来自「后缀」表，带词缀库（初阶 / 进阶 / 至臻词缀），T 阶 T0+ ~ T7。</summary>
    Suffix,

    /// <summary>基础词缀：来自「基础词缀」卡片，单档（tlidb 原始档位 T0 / T1 / T2），没有词缀库。</summary>
    Base,

    /// <summary>侵蚀基底：来自「侵蚀基底」卡片，单档（T0），没有词缀库。</summary>
    CorrosionBase,
}

/// <summary><see cref="EquipmentAffixCategory"/> 的展示顺序、显示名与解析。</summary>
public static class EquipmentAffixCategories
{
    /// <summary>全部词缀类别，顺序与打造页签一致：前缀 → 后缀 → 基础词缀 → 侵蚀基底。</summary>
    public static IReadOnlyList<EquipmentAffixCategory> All { get; } = new[]
    {
        EquipmentAffixCategory.Prefix,
        EquipmentAffixCategory.Suffix,
        EquipmentAffixCategory.Base,
        EquipmentAffixCategory.CorrosionBase,
    };

    /// <summary>类别显示名（中文），也是 equipment_affixes.json 中词缀所在数组对应的类别。</summary>
    public static string DisplayName(this EquipmentAffixCategory category) => category switch
    {
        EquipmentAffixCategory.Prefix => "前缀",
        EquipmentAffixCategory.Suffix => "后缀",
        EquipmentAffixCategory.Base => "基础词缀",
        EquipmentAffixCategory.CorrosionBase => "侵蚀基底",
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, "未知的装备词缀类别。"),
    };

    /// <summary>是否是带词缀库的打造词缀（前缀 / 后缀）。</summary>
    public static bool IsCraftable(this EquipmentAffixCategory category)
        => category is EquipmentAffixCategory.Prefix or EquipmentAffixCategory.Suffix;

    /// <summary>按显示名（中文）解析类别；无法识别返回 <c>false</c>。</summary>
    public static bool TryParse(string? displayName, out EquipmentAffixCategory category)
    {
        if (!string.IsNullOrWhiteSpace(displayName))
        {
            string trimmed = displayName.Trim();
            foreach (EquipmentAffixCategory candidate in All)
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

/// <summary>
/// 打造词缀库（tlidb 打造页「Library」列）：初阶词缀 / 进阶词缀 / 至臻词缀。
/// 只有前缀 / 后缀有词缀库；基础词缀与侵蚀基底没有词缀库（<see cref="EquipmentAffixDefinition.Library"/> 为 <c>null</c>）。
/// </summary>
public enum EquipmentAffixLibraryKind
{
    /// <summary>初阶词缀：可打造在任意非传奇装备上。</summary>
    Basic,

    /// <summary>进阶词缀：每件装备至多 2 条进阶词缀。</summary>
    Advanced,

    /// <summary>至臻词缀：只有珍品装备才能打造，每件装备至多 2 条至臻词缀。</summary>
    Pinnacle,
}

/// <summary><see cref="EquipmentAffixLibraryKind"/> 的展示顺序、显示名与解析。</summary>
public static class EquipmentAffixLibraryKinds
{
    /// <summary>三个词缀库，顺序：初阶 → 进阶 → 至臻。</summary>
    public static IReadOnlyList<EquipmentAffixLibraryKind> All { get; } = new[]
    {
        EquipmentAffixLibraryKind.Basic,
        EquipmentAffixLibraryKind.Advanced,
        EquipmentAffixLibraryKind.Pinnacle,
    };

    /// <summary>词缀库显示名（中文），也是 equipment_affixes.json 中 <c>library</c> 字段的取值。</summary>
    public static string DisplayName(this EquipmentAffixLibraryKind library) => library switch
    {
        EquipmentAffixLibraryKind.Basic => "初阶词缀",
        EquipmentAffixLibraryKind.Advanced => "进阶词缀",
        EquipmentAffixLibraryKind.Pinnacle => "至臻词缀",
        _ => throw new ArgumentOutOfRangeException(nameof(library), library, "未知的装备词缀库。"),
    };

    /// <summary>按显示名（中文）解析词缀库；无法识别返回 <c>false</c>。</summary>
    public static bool TryParse(string? displayName, out EquipmentAffixLibraryKind library)
    {
        if (!string.IsNullOrWhiteSpace(displayName))
        {
            string trimmed = displayName.Trim();
            foreach (EquipmentAffixLibraryKind candidate in All)
            {
                if (string.Equals(candidate.DisplayName(), trimmed, StringComparison.Ordinal))
                {
                    library = candidate;
                    return true;
                }
            }
        }

        library = default;
        return false;
    }
}
