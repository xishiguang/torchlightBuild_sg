using System.Reflection;
using System.Text.Json;
using TorchlightBuild.Core.Affix;

namespace TorchlightBuild.Core.Memories;

/// <summary>
/// 追忆数据库：读取内嵌资源 <c>Data/memories.json</c>（由 <c>tools/fetch_tlidb_memories.py</c> 从 tlidb 抓取生成）。
/// 只读；提供按种类 / 槽位查询、词缀库（<see cref="Affixes"/>）以及全部追忆列表。
/// </summary>
public sealed class MemoryDatabase
{
    private const string EmbeddedResourceName = "TorchlightBuild.Core.Data.memories.json";

    private static readonly Lazy<MemoryDatabase> LazyDefault = new(LoadEmbedded, isThreadSafe: true);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly Dictionary<MemoryKind, MemoryDefinition> _byKind;

    private MemoryDatabase(
        IReadOnlyList<MemoryDefinition> memories,
        MemoryAffixLibrary affixes,
        string source,
        string itemSource,
        string fetchedAt,
        string note)
    {
        Memories = memories;
        Affixes = affixes;
        Source = source;
        ItemSource = itemSource;
        FetchedAt = fetchedAt;
        Note = note;
        _byKind = new Dictionary<MemoryKind, MemoryDefinition>();
        foreach (MemoryDefinition memory in memories)
        {
            if (!_byKind.TryAdd(memory.Kind, memory))
            {
                throw new ArgumentException($"追忆槽位重复：{memory.Slot}", nameof(memories));
            }
        }
    }

    /// <summary>默认数据库（加载程序集内嵌的 memories.json，只加载一次）。</summary>
    public static MemoryDatabase Default => LazyDefault.Value;

    /// <summary>全部追忆，按槽位 1 / 2 / 3 顺序（本源的追忆、守己的追忆、奋进的追忆）。</summary>
    public IReadOnlyList<MemoryDefinition> Memories { get; }

    /// <summary>全部追忆词缀所在的词缀库（234 条：基础 15 + 固有 111 + 随机 108）。</summary>
    public MemoryAffixLibrary Affixes { get; }

    /// <summary>数据来源地址。</summary>
    public string Source { get; }

    /// <summary>基础属性档位来源（物品页）。</summary>
    public string ItemSource { get; }

    /// <summary>抓取日期（yyyy-MM-dd）。</summary>
    public string FetchedAt { get; }

    /// <summary>数据说明（基础属性三档稀有度取值等）。</summary>
    public string Note { get; }

    /// <summary>按追忆种类查找。</summary>
    public MemoryDefinition? Find(MemoryKind kind)
        => _byKind.TryGetValue(kind, out MemoryDefinition? memory) ? memory : null;

    /// <summary>按槽位（1 / 2 / 3）查找；0 或其他值返回 <c>null</c>。</summary>
    public MemoryDefinition? FindBySlot(int slot)
        => slot is >= 1 and <= 3 ? Find((MemoryKind)slot) : null;

    public MemoryDefinition this[MemoryKind kind] => Find(kind)
        ?? throw new KeyNotFoundException($"数据库中没有追忆 {kind}。");

    /// <summary>从 JSON 文本构造数据库（便于测试与后续支持外部导入）。</summary>
    public static MemoryDatabase FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        PayloadDto? payload = JsonSerializer.Deserialize<PayloadDto>(json, JsonOptions);
        if (payload?.Memories is null || payload.Memories.Count == 0)
        {
            throw new InvalidDataException("追忆数据格式不正确：缺少 memories 数组。");
        }

        var library = new MemoryAffixLibrary();
        var memories = new List<MemoryDefinition>(payload.Memories.Count);
        foreach (MemoryDto dto in payload.Memories.OrderBy(m => m.Slot))
        {
            if (string.IsNullOrWhiteSpace(dto.Name))
            {
                throw new InvalidDataException($"追忆 {dto.Id} 缺少名称。");
            }

            MemoryDefinition memory = new(
                dto.Id ?? string.Empty,
                dto.Slot,
                dto.Name,
                dto.ShortName ?? string.Empty,
                dto.Slug ?? string.Empty,
                dto.Icon ?? string.Empty,
                dto.IconUrl ?? string.Empty,
                BuildPool(dto.Base, dto.Name, MemoryAffixSlot.Base, library),
                BuildPool(dto.Inherent, dto.Name, MemoryAffixSlot.Inherent, library),
                BuildPool(dto.Random, dto.Name, MemoryAffixSlot.Random, library));
            memories.Add(memory);
        }

        return new MemoryDatabase(
            memories,
            library,
            payload.Source ?? string.Empty,
            payload.ItemSource ?? string.Empty,
            payload.FetchedAt ?? string.Empty,
            payload.Note ?? string.Empty);
    }

    /// <summary>加载程序集内嵌的 memories.json。</summary>
    public static MemoryDatabase LoadEmbedded()
    {
        Assembly assembly = typeof(MemoryDatabase).Assembly;
        using Stream? stream = assembly.GetManifestResourceStream(EmbeddedResourceName);
        if (stream is null)
        {
            throw new InvalidDataException(
                $"找不到内嵌资源 {EmbeddedResourceName}；请确认 TorchlightBuild.Core.csproj 已把 Data/memories.json 标记为 EmbeddedResource。");
        }

        using var reader = new StreamReader(stream);
        return FromJson(reader.ReadToEnd());
    }

    private static IReadOnlyList<MemoryAffixDefinition> BuildPool(
        List<AffixDto>? dtos, string memoryName, MemoryAffixSlot slot, MemoryAffixLibrary library)
    {
        if (dtos is null || dtos.Count == 0)
        {
            throw new InvalidDataException($"追忆「{memoryName}」缺少 {slot.DisplayName()} 池。");
        }

        var pool = new List<MemoryAffixDefinition>(dtos.Count);
        foreach (AffixDto dto in dtos)
        {
            if (dto.Tiers is null || dto.Tiers.Count == 0)
            {
                throw new InvalidDataException($"追忆词缀 {dto.Id} 缺少档位（tiers）。");
            }

            var tiers = dto.Tiers
                .Select(t => new MemoryAffixTier(t.Tier ?? string.Empty, t.Text ?? string.Empty, t.Min, t.Max, t.Level, t.Weight))
                .ToList();

            var definition = new MemoryAffixDefinition(
                dto.Id ?? string.Empty,
                dto.Name ?? string.Empty,
                dto.Stat ?? string.Empty,
                slot,
                ParseKind(dto.Kind),
                ParseValueType(dto.ValueType),
                new[] { AffixTags.Reminiscence, memoryName, slot.DisplayName() },
                tiers,
                dto.Numeric ?? true);

            library.Add(definition);
            pool.Add(definition);
        }

        return pool;
    }

    private static AffixKind ParseKind(string? kind)
        => string.Equals(kind, "extra", StringComparison.OrdinalIgnoreCase) ? AffixKind.Extra : AffixKind.Normal;

    private static AffixValueType ParseValueType(string? valueType)
        => string.Equals(valueType, "percent", StringComparison.OrdinalIgnoreCase) ? AffixValueType.Percent : AffixValueType.Flat;

    // ---------- JSON DTO（字段与 memories.json 的 camelCase 对应） ----------

    private sealed class PayloadDto
    {
        public string? Source { get; set; }

        public string? ItemSource { get; set; }

        public string? FetchedAt { get; set; }

        public string? Note { get; set; }

        public List<MemoryDto>? Memories { get; set; }
    }

    private sealed class MemoryDto
    {
        public string? Id { get; set; }

        public int Slot { get; set; }

        public string? Name { get; set; }

        public string? ShortName { get; set; }

        public string? Slug { get; set; }

        public string? Icon { get; set; }

        public string? IconUrl { get; set; }

        public List<AffixDto>? Base { get; set; }

        public List<AffixDto>? Inherent { get; set; }

        public List<AffixDto>? Random { get; set; }
    }

    private sealed class AffixDto
    {
        public string? Id { get; set; }

        public string? Name { get; set; }

        public string? Stat { get; set; }

        public string? ValueType { get; set; }

        public string? Kind { get; set; }

        public bool? Numeric { get; set; }

        public List<TierDto>? Tiers { get; set; }
    }

    private sealed class TierDto
    {
        public string? Tier { get; set; }

        public string? Text { get; set; }

        public double? Min { get; set; }

        public double? Max { get; set; }

        public int Level { get; set; }

        public int Weight { get; set; }
    }
}
