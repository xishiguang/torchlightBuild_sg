using System.Globalization;
using TorchlightBuild.Core.Affix;
using TorchlightBuild.Core.Memories;

namespace TorchlightBuild.Core.Items;

/// <summary>词缀总览里一条词缀的单个档位：档位名（如 <c>至臻</c> / <c>T1</c> / <c>t0+</c>）与该档位的数值文本。</summary>
public sealed record AffixCatalogTier(string Label, string Text);

/// <summary>
/// 「词缀库」页词缀总览里的一条词缀（只读展示，不参与任何数值计算）。
/// 覆盖两个词缀库：追忆词缀库（<see cref="MemoryAffixLibrary"/>，真实数据）与通用词条库（<see cref="AffixLibrary"/>，占位示例）。
/// </summary>
public sealed record AffixCatalogEntry(
    string Id,
    string Name,
    string Library,
    string Category,
    bool IsExtra,
    string EffectText,
    string TierText,
    IReadOnlyList<string> Tags,
    IReadOnlyList<AffixCatalogTier> Tiers)
{
    /// <summary>普通词条 / 额外词条。</summary>
    public string KindLabel => IsExtra ? "额外" : "普通";

    /// <summary>标签拼接文本（界面提示用）。</summary>
    public string TagsText => string.Join(" · ", Tags);

    /// <summary>悬停提示：ID / 词缀库 / 类型 / 标签 / 档位。</summary>
    public string ToolTipText => $"ID：{Id}\n词缀库：{Library}\n类型：{KindLabel}\n标签：{TagsText}\n档位：{TierText}";

    /// <summary>搜索用的拼接文本（名称 / ID / 来源 / 类型 / 效果 / 档位 / 标签）。</summary>
    public string SearchText => string.Join('\n', Id, Name, Library, Category, KindLabel, EffectText, TierText, TagsText);
}

/// <summary>
/// 词缀总览构建器：把「词缀库」页要展示的全部词缀（追忆词缀 + 通用词条库）汇总为 <see cref="AffixCatalogEntry"/> 列表，
/// 并提供关键词搜索（只展示、不计算）。
/// </summary>
public static class AffixCatalogBuilder
{
    /// <summary>追忆词缀条目的词缀库名。</summary>
    public const string MemoryLibraryLabel = "追忆词缀";

    /// <summary>通用词条条目的词缀库名。</summary>
    public const string GeneralLibraryLabel = "通用词条";

    /// <summary>
    /// 构建词缀总览：先列追忆词缀库（按追忆 本源 → 守己 → 奋进，词条位 基础 → 固有 → 随机），
    /// 再列通用词条库（按加入顺序）。
    /// </summary>
    /// <param name="generalLibrary">通用词条库；为 <c>null</c> 时使用内置示例词条库。</param>
    /// <param name="memoryLibrary">追忆词缀库；为 <c>null</c> 时使用内嵌追忆数据。</param>
    public static IReadOnlyList<AffixCatalogEntry> Build(
        AffixLibrary? generalLibrary = null,
        MemoryAffixLibrary? memoryLibrary = null)
    {
        generalLibrary ??= AffixLibrary.CreateWithSeedData();
        memoryLibrary ??= MemoryDatabase.Default.Affixes;

        var entries = new List<AffixCatalogEntry>(memoryLibrary.Count + generalLibrary.Count);

        foreach (MemoryAffixDefinition definition in memoryLibrary.All)
        {
            entries.Add(FromMemoryAffix(definition));
        }

        foreach (AffixDefinition definition in generalLibrary.All)
        {
            entries.Add(FromGeneralAffix(definition));
        }

        return entries;
    }

    /// <summary>
    /// 按关键词过滤：不区分大小写；空格分隔多个关键词时要求全部命中
    /// （命中范围：名称 / ID / 词缀库 / 来源 / 类型 / 效果文本 / 档位 / 标签）。
    /// 关键词为空或全空白时返回全部条目。
    /// </summary>
    public static IReadOnlyList<AffixCatalogEntry> Filter(IEnumerable<AffixCatalogEntry> entries, string? query)
    {
        ArgumentNullException.ThrowIfNull(entries);

        List<AffixCatalogEntry> source = entries.ToList();
        if (string.IsNullOrWhiteSpace(query))
        {
            return source;
        }

        string[] tokens = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return source
            .Where(entry => tokens.All(token => entry.SearchText.Contains(token, StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }

    private static AffixCatalogEntry FromMemoryAffix(MemoryAffixDefinition definition)
    {
        // 追忆词缀的标签固定为 { 追忆, 追忆名, 词条位 }；来源列取「追忆名 · 词条位」。
        string category = definition.Tags.Count >= 3
            ? string.Join(" · ", definition.Tags.Skip(1))
            : string.Join(" · ", definition.Tags);

        var tiers = definition.Tiers
            .Select(t => new AffixCatalogTier(FormatMemoryTierLabel(definition.Slot, t.Label), t.Text))
            .ToList();

        return new AffixCatalogEntry(
            Id: definition.Id,
            Name: definition.Name,
            Library: MemoryLibraryLabel,
            Category: category,
            IsExtra: definition.Kind == AffixKind.Extra,
            EffectText: definition.TextAt(0),
            TierText: $"{definition.TierCount} 档（{definition.TierAt(0).Label} 最好）",
            Tags: definition.Tags,
            Tiers: tiers);
    }

    /// <summary>追忆档位显示名：基础词条保持「至臻 / 卓越 / 稀有」，固有（1~3）与随机（0~3）补上 T 前缀（T1~T3 / T0~T3）。</summary>
    private static string FormatMemoryTierLabel(MemoryAffixSlot slot, string rawLabel)
    {
        if (slot == MemoryAffixSlot.Base)
        {
            return rawLabel;
        }

        return rawLabel.Length > 0 && char.IsDigit(rawLabel[0]) ? "T" + rawLabel : rawLabel;
    }

    private static AffixCatalogEntry FromGeneralAffix(AffixDefinition definition)
    {
        var tiers = AffixTiers.All
            .Select(t => new AffixCatalogTier(t.DisplayName(), FormatGeneralEffect(definition, t)))
            .ToList();

        return new AffixCatalogEntry(
            Id: definition.Id,
            Name: definition.Name,
            Library: GeneralLibraryLabel,
            Category: string.Join(" · ", definition.Tags),
            IsExtra: definition.Kind == AffixKind.Extra,
            EffectText: FormatGeneralEffect(definition, AffixTier.T0Plus),
            TierText: $"{AffixTiers.All.Count} 阶（{AffixTiers.All[0].DisplayName()} 最好）",
            Tags: definition.Tags,
            Tiers: tiers);
    }

    /// <summary>通用词条按指定 t 阶的区间生成效果文本，例如「+30-34 力量」「额外 +12-14% 伤害」。</summary>
    private static string FormatGeneralEffect(AffixDefinition definition, AffixTier tier)
    {
        AffixRange range = definition.RangeOf(tier);
        string value = FormatNumber(range.Min) == FormatNumber(range.Max)
            ? FormatNumber(range.Min)
            : $"{FormatNumber(range.Min)}-{FormatNumber(range.Max)}";
        string unit = definition.ValueType == AffixValueType.Percent ? "%" : string.Empty;
        string extra = definition.Kind == AffixKind.Extra ? "额外 " : string.Empty;
        return $"{extra}+{value}{unit} {definition.Stat}";
    }

    private static string FormatNumber(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}
