namespace TorchlightBuild.Core.Divinities;

/// <summary>冥王天赋点的四种分类（对应 tlidb 冥王页的「小型 / 中型 / 传奇中型 / 至臻冥王天赋点」）。</summary>
public enum NetherKingDivinityAffixKind
{
    /// <summary>小型冥王天赋点：蓝孔可写入。</summary>
    Small,

    /// <summary>中型冥王天赋点：紫孔可写入。</summary>
    Medium,

    /// <summary>传奇中型冥王天赋点：橙孔可写入。</summary>
    LegendaryMedium,

    /// <summary>至臻冥王天赋点（烙印天赋点）：红孔可写入。</summary>
    Pinnacle,
}

/// <summary><see cref="NetherKingDivinityAffixKind"/> 的展示顺序、显示名、JSON 键与解析。</summary>
public static class NetherKingDivinityAffixKinds
{
    /// <summary>全部分类，顺序与 tlidb 冥王页一致：小型 → 中型 → 传奇中型 → 至臻。</summary>
    public static IReadOnlyList<NetherKingDivinityAffixKind> All { get; } = new[]
    {
        NetherKingDivinityAffixKind.Small,
        NetherKingDivinityAffixKind.Medium,
        NetherKingDivinityAffixKind.LegendaryMedium,
        NetherKingDivinityAffixKind.Pinnacle,
    };

    /// <summary>分类完整显示名（与 tlidb 一致）：小型冥王天赋点 / 中型冥王天赋点 / 传奇中型冥王天赋点 / 至臻冥王天赋点。</summary>
    public static string DisplayName(this NetherKingDivinityAffixKind kind) => kind switch
    {
        NetherKingDivinityAffixKind.Small => "小型冥王天赋点",
        NetherKingDivinityAffixKind.Medium => "中型冥王天赋点",
        NetherKingDivinityAffixKind.LegendaryMedium => "传奇中型冥王天赋点",
        NetherKingDivinityAffixKind.Pinnacle => "至臻冥王天赋点",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "未知的冥王天赋点分类。"),
    };

    /// <summary>分类简称（界面胶囊 / 徽标）：小型 / 中型 / 传奇中型 / 至臻。</summary>
    public static string ShortName(this NetherKingDivinityAffixKind kind) => kind switch
    {
        NetherKingDivinityAffixKind.Small => "小型",
        NetherKingDivinityAffixKind.Medium => "中型",
        NetherKingDivinityAffixKind.LegendaryMedium => "传奇中型",
        NetherKingDivinityAffixKind.Pinnacle => "至臻",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "未知的冥王天赋点分类。"),
    };

    /// <summary>数据文件中的稳定键：small / medium / legendary / pinnacle。</summary>
    public static string Key(this NetherKingDivinityAffixKind kind) => kind switch
    {
        NetherKingDivinityAffixKind.Small => "small",
        NetherKingDivinityAffixKind.Medium => "medium",
        NetherKingDivinityAffixKind.LegendaryMedium => "legendary",
        NetherKingDivinityAffixKind.Pinnacle => "pinnacle",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "未知的冥王天赋点分类。"),
    };

    /// <summary>按完整显示名或数据键解析分类；无法识别返回 <c>false</c>。</summary>
    public static bool TryParse(string? value, out NetherKingDivinityAffixKind kind)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            string trimmed = value.Trim();
            foreach (NetherKingDivinityAffixKind candidate in All)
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

/// <summary>冥王神格的三种完整类型（tlidb「冥王的神格 /3」）。</summary>
public static class NetherKingDivinityTypeIds
{
    public const string Judgment = "judgment";
    public const string Contamination = "contamination";
    public const string Banishment = "banishment";
}
