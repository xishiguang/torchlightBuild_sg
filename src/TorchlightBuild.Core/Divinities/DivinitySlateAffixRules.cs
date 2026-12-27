namespace TorchlightBuild.Core.Divinities;

/// <summary>一条神格石板词缀槽位的可选范围规则。</summary>
public sealed class DivinitySlateAffixSlotRule
{
    public int Index { get; init; }

    /// <summary>槽位名称（如「天赋词缀 1」「小型天赋」「二级核心天赋」）。</summary>
    public string Label { get; init; } = string.Empty;

    /// <summary>允许范围提示（用于界面）。</summary>
    public string Hint { get; init; } = string.Empty;

    public bool AllowSmall { get; init; }

    public bool AllowMedium { get; init; }

    public bool AllowLegendaryMedium { get; init; }

    public bool AllowCore { get; init; }

    /// <summary>核心天赋层级限制：1 / 2；null 表示不限。</summary>
    public int? CoreLevel { get; init; }

    public bool AllowNetherKingAffix { get; init; }

    /// <summary>是否为复制方向槽位（星星蛾火四向 / 寰空神隙左右）。</summary>
    public bool AllowCopyDirection { get; init; }

    /// <summary>复制方向槽允许的方向；未设置时默认四向可选。</summary>
    public IReadOnlyList<DivinityCopyDirection> CopyDirectionOptions { get; init; } = DivinityCopyDirections.All;

    /// <summary>非传奇石板绑定的天赋页类别；null 表示不限神祇。</summary>
    public string? CategoryId { get; init; }

    /// <summary>该槽位是否接受普通神格石板天赋（小型 / 中型 / 传奇中型 / 核心天赋）。</summary>
    public bool AllowsTalent(DivinitySlateTalentDefinition talent)
    {
        ArgumentNullException.ThrowIfNull(talent);

        if (talent.Kind == DivinitySlateTalentKind.Core)
        {
            return AllowCore
                && (CoreLevel is null || talent.CoreLevel is null || talent.CoreLevel == CoreLevel);
        }

        if (!string.IsNullOrEmpty(CategoryId)
            && !string.Equals(CategoryId, talent.CategoryId, StringComparison.Ordinal))
        {
            return false;
        }

        return talent.Kind switch
        {
            DivinitySlateTalentKind.Small => AllowSmall,
            DivinitySlateTalentKind.Medium => AllowMedium,
            DivinitySlateTalentKind.LegendaryMedium => AllowLegendaryMedium,
            _ => false,
        };
    }
}

/// <summary>
/// 神格石板词缀槽位规则（依据编年史 Divinity_Slate 的传奇石板占位与统计数据）：
/// 非传奇 5 槽、群星辉陨 4 槽、神性一角 2 槽、神之谱系 4 槽、冥王神格 3 槽；
/// 星星蛾火 1 个复制方向槽（四选一），寰空神隙 1 个复制方向槽（左 / 右二选一）；
/// 蛾火燎原之刻 / 众星归所无手动槽位。
/// </summary>
public static class DivinitySlateAffixRules
{
    public const int NonLegendarySlotCount = 5;
    public const int NetherKingSlotCount = 3;

    public static IReadOnlyList<DivinitySlateAffixSlotRule> ForNonLegendary(string categoryId)
    {
        if (string.IsNullOrWhiteSpace(categoryId))
        {
            throw new ArgumentException("非传奇神格石板缺少类别 id。", nameof(categoryId));
        }

        var rules = new List<DivinitySlateAffixSlotRule>(NonLegendarySlotCount);
        for (int i = 0; i < NonLegendarySlotCount; i++)
        {
            rules.Add(new DivinitySlateAffixSlotRule
            {
                Index = i,
                Label = $"天赋词缀 {i + 1}",
                Hint = "小型 / 中型 / 传奇中型（对应天赋页）",
                AllowSmall = true,
                AllowMedium = true,
                AllowLegendaryMedium = true,
                CategoryId = categoryId,
            });
        }

        return rules;
    }

    public static IReadOnlyList<DivinitySlateAffixSlotRule> ForLegendary(string slateId)
    {
        return slateId switch
        {
            "sparks_of_moth_fire" => new List<DivinitySlateAffixSlotRule>
            {
                new()
                {
                    Index = 0,
                    Label = "复制方向",
                    Hint = "上 / 下 / 左 / 右",
                    AllowCopyDirection = true,
                },
            },
            "space_rift" => new List<DivinitySlateAffixSlotRule>
            {
                new()
                {
                    Index = 0,
                    Label = "复制方向",
                    Hint = "左 / 右",
                    AllowCopyDirection = true,
                    CopyDirectionOptions = new[] { DivinityCopyDirection.Left, DivinityCopyDirection.Right },
                },
            },
            "fallen_starlight" => new List<DivinitySlateAffixSlotRule>
            {
                LegendarySlot(0, "小型天赋", "小型天赋", allowSmall: true),
                LegendarySlot(1, "小型天赋", "小型天赋", allowSmall: true),
                LegendarySlot(2, "小型天赋或中型天赋", "小型 / 中型", allowSmall: true, allowMedium: true),
                LegendarySlot(3, "中型天赋", "中型", allowMedium: true),
            },
            "a_corner_of_divinity" => new List<DivinitySlateAffixSlotRule>
            {
                LegendarySlot(0, "传奇中型天赋", "传奇中型", allowLegendaryMedium: true),
                LegendarySlot(1, "传奇中型天赋", "传奇中型", allowLegendaryMedium: true),
            },
            "pedigree_of_gods" => new List<DivinitySlateAffixSlotRule>
            {
                LegendarySlot(0, "小型天赋或中型天赋", "小型 / 中型", allowSmall: true, allowMedium: true),
                LegendarySlot(1, "小型天赋或中型天赋", "小型 / 中型", allowSmall: true, allowMedium: true),
                LegendarySlot(2, "中型天赋或一级核心天赋", "中型 / 一级核心", allowMedium: true, allowCore: true, coreLevel: 1),
                LegendarySlot(3, "二级核心天赋", "二级核心", allowCore: true, coreLevel: 2),
            },
            _ => Array.Empty<DivinitySlateAffixSlotRule>(),
        };
    }

    public static IReadOnlyList<DivinitySlateAffixSlotRule> ForNetherKing()
    {
        var rules = new List<DivinitySlateAffixSlotRule>(NetherKingSlotCount);
        for (int i = 0; i < NetherKingSlotCount; i++)
        {
            rules.Add(new DivinitySlateAffixSlotRule
            {
                Index = i,
                Label = $"孔位 {i + 1}",
                Hint = "冥王天赋点（116 条）",
                AllowNetherKingAffix = true,
            });
        }

        return rules;
    }

    private static DivinitySlateAffixSlotRule LegendarySlot(
        int index,
        string label,
        string hint,
        bool allowSmall = false,
        bool allowMedium = false,
        bool allowLegendaryMedium = false,
        bool allowCore = false,
        int? coreLevel = null)
        => new()
        {
            Index = index,
            Label = label,
            Hint = hint,
            AllowSmall = allowSmall,
            AllowMedium = allowMedium,
            AllowLegendaryMedium = allowLegendaryMedium,
            AllowCore = allowCore,
            CoreLevel = coreLevel,
        };
}
