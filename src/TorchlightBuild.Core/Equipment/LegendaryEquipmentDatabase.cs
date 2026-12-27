using System.Reflection;
using System.Text.Json;

namespace TorchlightBuild.Core.Equipment;

/// <summary>
/// 传奇装备数据库：读取内嵌资源 <c>Data/legendary_equipment.json</c>
/// （由 <c>tools/fetch_tlidb_legendary_equipment.py</c> 从 tlidb 38 个装备类型详情页的
/// 「传奇装备」与「传奇装备已侵蚀」页签抓取生成）。
/// <para>
/// 每件传奇装备包含 T1 普通档 / T0 侵蚀档两套固定词缀文本；页面上的随机占位条目按原文保留，不生成可选词缀。
/// 数据只读，提供按 id / 分类查询。
/// </para>
/// </summary>
public sealed class LegendaryEquipmentDatabase
{
    private const string EmbeddedResourceName = "TorchlightBuild.Core.Data.legendary_equipment.json";

    private static readonly Lazy<LegendaryEquipmentDatabase> LazyDefault = new(LoadEmbedded, isThreadSafe: true);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly Dictionary<string, LegendaryEquipmentDefinition> _byId;

    private LegendaryEquipmentDatabase(
        IReadOnlyList<LegendaryEquipmentDefinition> items,
        string source,
        string fetchedAt,
        string note)
    {
        Items = items;
        Source = source;
        FetchedAt = fetchedAt;
        Note = note;
        _byId = new Dictionary<string, LegendaryEquipmentDefinition>(StringComparer.Ordinal);
        foreach (LegendaryEquipmentDefinition item in items)
        {
            if (!_byId.TryAdd(item.Id, item))
            {
                throw new ArgumentException($"传奇装备 id 重复：{item.Id}", nameof(items));
            }
        }
    }

    /// <summary>默认数据库（程序集内嵌资源，只加载一次）。</summary>
    public static LegendaryEquipmentDatabase Default => LazyDefault.Value;

    /// <summary>全部传奇装备，顺序：装备分类顺序 → 类型顺序 → tlidb 页面顺序。</summary>
    public IReadOnlyList<LegendaryEquipmentDefinition> Items { get; }

    /// <summary>数据来源地址。</summary>
    public string Source { get; }

    /// <summary>抓取日期（yyyy-MM-dd）。</summary>
    public string FetchedAt { get; }

    /// <summary>数据说明。</summary>
    public string Note { get; }

    /// <summary>传奇装备数量。</summary>
    public int Count => Items.Count;

    /// <summary>按 id 查找（如 <c>eternal-moon</c>）；找不到返回 <c>null</c>。</summary>
    public LegendaryEquipmentDefinition? Find(string? id)
        => !string.IsNullOrWhiteSpace(id) && _byId.TryGetValue(id, out LegendaryEquipmentDefinition? item) ? item : null;

    /// <summary>取某个装备大类下的全部传奇装备（保持库内顺序）。</summary>
    public IReadOnlyList<LegendaryEquipmentDefinition> ByCategory(EquipmentCategory category)
        => Items.Where(i => i.Category == category).ToList();

    /// <summary>从 JSON 文本构造数据库（便于测试与后续支持外部导入）。</summary>
    public static LegendaryEquipmentDatabase FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        PayloadDto? payload = JsonSerializer.Deserialize<PayloadDto>(json, JsonOptions);
        if (payload?.Items is null || payload.Items.Count == 0)
        {
            throw new InvalidDataException("传奇装备数据格式不正确：缺少 items 数组。");
        }

        var items = new List<LegendaryEquipmentDefinition>(payload.Items.Count);
        foreach (ItemDto dto in payload.Items)
        {
            if (string.IsNullOrWhiteSpace(dto.Id))
            {
                throw new InvalidDataException("传奇装备数据格式不正确：装备缺少 id。");
            }

            if (string.IsNullOrWhiteSpace(dto.Name))
            {
                throw new InvalidDataException($"传奇装备 {dto.Id} 缺少名称。");
            }

            if (string.IsNullOrWhiteSpace(dto.TypeId))
            {
                throw new InvalidDataException($"传奇装备 {dto.Id} 缺少 typeId。");
            }

            if (string.IsNullOrWhiteSpace(dto.TypeName))
            {
                throw new InvalidDataException($"传奇装备 {dto.Id} 缺少 typeName。");
            }

            if (!EquipmentCategories.TryParse(dto.Category, out EquipmentCategory category))
            {
                throw new InvalidDataException($"传奇装备 {dto.Id} 的分类「{dto.Category}」未知。");
            }

            if (dto.RequiredLevel < 1)
            {
                throw new InvalidDataException($"传奇装备 {dto.Id} 的需求等级无效：{dto.RequiredLevel}。");
            }

            if (dto.Entries is null || dto.Entries.Count == 0)
            {
                throw new InvalidDataException($"传奇装备 {dto.Id} 缺少 entries。");
            }

            var entries = new List<LegendaryEquipmentEntry>(dto.Entries.Count);
            foreach (EntryDto entryDto in dto.Entries)
            {
                if (!string.IsNullOrWhiteSpace(entryDto.Placeholder))
                {
                    if (entryDto.T1 is not null || entryDto.T0 is not null)
                    {
                        throw new InvalidDataException($"传奇装备 {dto.Id} 的条目同时包含占位文本与真实词缀。");
                    }

                    entries.Add(LegendaryEquipmentEntry.ForPlaceholder(entryDto.Placeholder));
                    continue;
                }

                if (entryDto.T1 is null || entryDto.T0 is null)
                {
                    throw new InvalidDataException($"传奇装备 {dto.Id} 的条目缺少 T1 或 T0 词缀。");
                }

                LegendaryAffixTier t1 = BuildTier(dto.Id, entryDto.T1, LegendaryAffixTier.NormalTier);
                LegendaryAffixTier t0 = BuildTier(dto.Id, entryDto.T0, LegendaryAffixTier.CorrodedTier);
                var affix = new LegendaryAffixDefinition(
                    $"legendary.{dto.Id}.{t1.ModifierId}", dto.Id, t1, t0);
                entries.Add(LegendaryEquipmentEntry.ForAffix(affix));
            }

            items.Add(new LegendaryEquipmentDefinition(
                dto.Id,
                dto.Name,
                dto.Slug ?? string.Empty,
                dto.TypeId,
                dto.TypeName,
                category,
                dto.RequiredLevel,
                entries,
                dto.IconUrl ?? string.Empty));
        }

        return new LegendaryEquipmentDatabase(
            items,
            payload.Source ?? string.Empty,
            payload.FetchedAt ?? string.Empty,
            payload.Note ?? string.Empty);
    }

    private static LegendaryAffixTier BuildTier(string itemId, TierDto dto, string expectedTier)
    {
        if (string.IsNullOrWhiteSpace(dto.Tier))
        {
            throw new InvalidDataException($"传奇装备 {itemId} 的词缀缺少 tier。");
        }

        if (!string.Equals(dto.Tier, expectedTier, StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"传奇装备 {itemId} 的词缀档位为 {dto.Tier}，期望 {expectedTier}。");
        }

        if (string.IsNullOrWhiteSpace(dto.ModifierId))
        {
            throw new InvalidDataException($"传奇装备 {itemId} 的词缀缺少 modifierId。");
        }

        if (string.IsNullOrWhiteSpace(dto.Text))
        {
            throw new InvalidDataException($"传奇装备 {itemId} 的词缀 {dto.ModifierId} 缺少文本。");
        }

        var ranges = new List<EquipmentAffixRange>();
        if (dto.Ranges is not null)
        {
            foreach (RangeDto rangeDto in dto.Ranges)
            {
                ranges.Add(new EquipmentAffixRange(rangeDto.Min, rangeDto.Max, rangeDto.Percent));
            }
        }

        return new LegendaryAffixTier(dto.Tier, dto.ModifierId, dto.Text, ranges, dto.Template);
    }

    private static string ReadResource(Assembly assembly, string resourceName)
    {
        using Stream? stream = assembly.GetManifestResourceStream(resourceName);
        if (stream is null)
        {
            throw new InvalidOperationException($"找不到内嵌资源：{resourceName}");
        }

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static LegendaryEquipmentDatabase LoadEmbedded()
    {
        Assembly assembly = typeof(LegendaryEquipmentDatabase).Assembly;
        return FromJson(ReadResource(assembly, EmbeddedResourceName));
    }

    private sealed class PayloadDto
    {
        public string? Source { get; set; }
        public string? FetchedAt { get; set; }
        public string? Note { get; set; }
        public List<ItemDto>? Items { get; set; }
    }

    private sealed class ItemDto
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? Slug { get; set; }
        public string? TypeId { get; set; }
        public string? TypeName { get; set; }
        public string? Category { get; set; }
        public int RequiredLevel { get; set; }
        public string? IconUrl { get; set; }
        public List<EntryDto>? Entries { get; set; }
    }

    private sealed class EntryDto
    {
        public string? Placeholder { get; set; }
        public TierDto? T1 { get; set; }
        public TierDto? T0 { get; set; }
    }

    private sealed class TierDto
    {
        public string? Tier { get; set; }
        public string? ModifierId { get; set; }
        public string? Text { get; set; }
        public string? Template { get; set; }
        public List<RangeDto>? Ranges { get; set; }
    }

    private sealed class RangeDto
    {
        public double Min { get; set; }
        public double Max { get; set; }
        public bool Percent { get; set; }
    }
}
