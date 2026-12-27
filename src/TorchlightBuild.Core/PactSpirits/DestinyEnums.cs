namespace TorchlightBuild.Core.PactSpirits;

/// <summary>命运类别（对应 tlidb「命运」页与帮助手册）。</summary>
public enum DestinyCategory
{
    Small,
    Medium,
    Kismet,
    DualKismet,
    Undetermined,
}

/// <summary>命运占用资格的槽位分组；天命 / 双生天命是传奇中型命运，计入中型资格。</summary>
public enum DestinySlotGroup
{
    Small,
    Medium,
    Undetermined,
}

/// <summary>
/// 安装资格上限（帮助手册：小型 9 / 中型 4，每个战斗契灵一个未定宿命槽位，共 3 个）。
/// 未定宿命提供 5 个额外命运槽位，其中最多 3 个可安装中型命运（天命 / 双生天命同样按中型计入）。
/// 额外命运槽位不占用小型 / 中型安装资格。
/// </summary>
public static class DestinyRules
{
    public const int MaxSmall = 9;
    public const int MaxMedium = 4;
    public const int MaxUndetermined = 3;
    public const int MaxExtraFateSlots = 5;
    public const int MaxExtraMediumFates = 3;
}

/// <summary>命运类别的显示名、数据键、槽位分组与解析。</summary>
public static class DestinyCategories
{
    /// <summary>全部类别，按 tlidb 顺序：小型 → 中型 → 天命 → 双生天命 → 未定宿命。</summary>
    public static IReadOnlyList<DestinyCategory> All { get; } = new[]
    {
        DestinyCategory.Small,
        DestinyCategory.Medium,
        DestinyCategory.Kismet,
        DestinyCategory.DualKismet,
        DestinyCategory.Undetermined,
    };

    public static string DisplayName(this DestinyCategory category) => category switch
    {
        DestinyCategory.Small => "小型宿命",
        DestinyCategory.Medium => "中型宿命",
        DestinyCategory.Kismet => "天命",
        DestinyCategory.DualKismet => "双生天命",
        DestinyCategory.Undetermined => "未定宿命",
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, "未知的命运类别。"),
    };

    public static string Key(this DestinyCategory category) => category switch
    {
        DestinyCategory.Small => "small",
        DestinyCategory.Medium => "medium",
        DestinyCategory.Kismet => "kismet",
        DestinyCategory.DualKismet => "dualKismet",
        DestinyCategory.Undetermined => "undetermined",
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, "未知的命运类别。"),
    };

    /// <summary>该类别占用哪一种安装资格（天命 / 双生天命均计入中型资格）。</summary>
    public static DestinySlotGroup SlotGroup(this DestinyCategory category) => category switch
    {
        DestinyCategory.Small => DestinySlotGroup.Small,
        DestinyCategory.Medium => DestinySlotGroup.Medium,
        DestinyCategory.Kismet => DestinySlotGroup.Medium,
        DestinyCategory.DualKismet => DestinySlotGroup.Medium,
        DestinyCategory.Undetermined => DestinySlotGroup.Undetermined,
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, "未知的命运类别。"),
    };

    public static string DisplayName(this DestinySlotGroup group) => group switch
    {
        DestinySlotGroup.Small => "小型宿命",
        DestinySlotGroup.Medium => "中型宿命",
        DestinySlotGroup.Undetermined => "未定宿命",
        _ => throw new ArgumentOutOfRangeException(nameof(group), group, "未知的命运槽位分组。"),
    };

    public static int Limit(this DestinySlotGroup group) => group switch
    {
        DestinySlotGroup.Small => DestinyRules.MaxSmall,
        DestinySlotGroup.Medium => DestinyRules.MaxMedium,
        DestinySlotGroup.Undetermined => DestinyRules.MaxUndetermined,
        _ => throw new ArgumentOutOfRangeException(nameof(group), group, "未知的命运槽位分组。"),
    };

    public static bool TryParse(string? value, out DestinyCategory category)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            string trimmed = value.Trim();
            foreach (DestinyCategory candidate in All)
            {
                if (string.Equals(candidate.DisplayName(), trimmed, StringComparison.Ordinal)
                    || string.Equals(candidate.Key(), trimmed, StringComparison.OrdinalIgnoreCase))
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
