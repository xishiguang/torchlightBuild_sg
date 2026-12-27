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

/// <summary>命运占用资格的槽位分组；双生天命计入天命资格。</summary>
public enum DestinySlotGroup
{
    Small,
    Medium,
    Kismet,
    Undetermined,
}

/// <summary>安装资格上限（帮助手册：小型 9 / 中型 4 / 天命 5；未定宿命独立特殊槽位）。</summary>
public static class DestinyRules
{
    public const int MaxSmall = 9;
    public const int MaxMedium = 4;
    public const int MaxKismet = 5;
    public const int MaxUndetermined = 1;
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

    /// <summary>该类别占用哪一种安装资格（双生天命占用天命资格）。</summary>
    public static DestinySlotGroup SlotGroup(this DestinyCategory category) => category switch
    {
        DestinyCategory.Small => DestinySlotGroup.Small,
        DestinyCategory.Medium => DestinySlotGroup.Medium,
        DestinyCategory.Kismet => DestinySlotGroup.Kismet,
        DestinyCategory.DualKismet => DestinySlotGroup.Kismet,
        DestinyCategory.Undetermined => DestinySlotGroup.Undetermined,
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, "未知的命运类别。"),
    };

    public static string DisplayName(this DestinySlotGroup group) => group switch
    {
        DestinySlotGroup.Small => "小型宿命",
        DestinySlotGroup.Medium => "中型宿命",
        DestinySlotGroup.Kismet => "天命",
        DestinySlotGroup.Undetermined => "未定宿命",
        _ => throw new ArgumentOutOfRangeException(nameof(group), group, "未知的命运槽位分组。"),
    };

    public static int Limit(this DestinySlotGroup group) => group switch
    {
        DestinySlotGroup.Small => DestinyRules.MaxSmall,
        DestinySlotGroup.Medium => DestinyRules.MaxMedium,
        DestinySlotGroup.Kismet => DestinyRules.MaxKismet,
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
