namespace TorchlightBuild.Core.Divinities;

/// <summary>神格石板三大类：非传奇 / 传奇 / 冥王神格石板。</summary>
public enum DivinitySlateKind
{
    /// <summary>非传奇神格石板：占用 4 格，6 类 × 6 种形状。</summary>
    NonLegendary,

    /// <summary>传奇神格石板：7 种，固定效果与各自形状。</summary>
    Legendary,

    /// <summary>冥王神格石板：3 种（审判 / 侵染 / 放逐），独立配置。</summary>
    NetherKing,
}

/// <summary>神格石板天赋（非传奇石板词缀 / 核心天赋）的分类。</summary>
public enum DivinitySlateTalentKind
{
    /// <summary>小型天赋。</summary>
    Small,

    /// <summary>中型天赋。</summary>
    Medium,

    /// <summary>传奇中型天赋。</summary>
    LegendaryMedium,

    /// <summary>核心天赋：只能出现在传奇神格石板「神之谱系」上。</summary>
    Core,
}

/// <summary>神格石板枚举的显示名与解析。</summary>
public static class DivinitySlateLabels
{
    public static string DisplayName(this DivinitySlateKind kind) => kind switch
    {
        DivinitySlateKind.NonLegendary => "非传奇神格石板",
        DivinitySlateKind.Legendary => "传奇神格石板",
        DivinitySlateKind.NetherKing => "冥王神格石板",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "未知的神格石板大类。"),
    };

    public static string ShortName(this DivinitySlateKind kind) => kind switch
    {
        DivinitySlateKind.NonLegendary => "非传奇",
        DivinitySlateKind.Legendary => "传奇",
        DivinitySlateKind.NetherKing => "冥王",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "未知的神格石板大类。"),
    };

    public static string DisplayName(this DivinitySlateTalentKind kind) => kind switch
    {
        DivinitySlateTalentKind.Small => "小型天赋",
        DivinitySlateTalentKind.Medium => "中型天赋",
        DivinitySlateTalentKind.LegendaryMedium => "传奇中型天赋",
        DivinitySlateTalentKind.Core => "核心天赋",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "未知的神格石板天赋分类。"),
    };

    public static string ShortName(this DivinitySlateTalentKind kind) => kind switch
    {
        DivinitySlateTalentKind.Small => "小型",
        DivinitySlateTalentKind.Medium => "中型",
        DivinitySlateTalentKind.LegendaryMedium => "传奇中型",
        DivinitySlateTalentKind.Core => "核心",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "未知的神格石板天赋分类。"),
    };

    public static string Key(this DivinitySlateTalentKind kind) => kind switch
    {
        DivinitySlateTalentKind.Small => "small",
        DivinitySlateTalentKind.Medium => "medium",
        DivinitySlateTalentKind.LegendaryMedium => "legendary",
        DivinitySlateTalentKind.Core => "core",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "未知的神格石板天赋分类。"),
    };

    public static bool TryParseKind(string? value, out DivinitySlateTalentKind kind)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            string trimmed = value.Trim();
            foreach (DivinitySlateTalentKind candidate in Enum.GetValues<DivinitySlateTalentKind>())
            {
                if (string.Equals(candidate.DisplayName(), trimmed, StringComparison.Ordinal)
                    || string.Equals(candidate.Key(), trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    kind = candidate;
                    return true;
                }
            }
        }

        kind = default;
        return false;
    }
}
