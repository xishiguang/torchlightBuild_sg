using System.Reflection;
using System.Text.Json;

namespace TorchlightBuild.Core.Equipment;

/// <summary>
/// 具体装备基底数据库：读取内嵌资源 <c>Data/equipment_bases.json</c>
/// （由 <c>tools/fetch_tlidb_equipment_bases.py</c> 从 tlidb 38 个装备类型详情页首个同名页签抓取生成）。
/// 共 627 个具体基底（如 寂夜破空之爪、猎龙者利爪），按 id / 类型 id / 11 大类查询。
/// </summary>
public sealed class EquipmentBaseDatabase
{
    private const string EmbeddedResourceName = "TorchlightBuild.Core.Data.equipment_bases.json";

    private static readonly Lazy<EquipmentBaseDatabase> LazyDefault = new(LoadEmbedded, isThreadSafe: true);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly Dictionary<string, EquipmentBaseDefinition> _byId;

    private EquipmentBaseDatabase(IReadOnlyList<EquipmentBaseDefinition> bases, string source, string fetchedAt, string note)
    {
        Bases = bases;
        Source = source;
        FetchedAt = fetchedAt;
        Note = note;
        _byId = new Dictionary<string, EquipmentBaseDefinition>(StringComparer.Ordinal);
        foreach (EquipmentBaseDefinition item in bases)
        {
            if (!_byId.TryAdd(item.Id, item))
            {
                throw new ArgumentException($"装备基底 id 重复：{item.Id}", nameof(bases));
            }
        }
    }

    public static EquipmentBaseDatabase Default => LazyDefault.Value;

    public IReadOnlyList<EquipmentBaseDefinition> Bases { get; }

    public string Source { get; }

    public string FetchedAt { get; }

    public string Note { get; }

    public int Count => Bases.Count;

    public EquipmentBaseDefinition? Find(string? id)
        => !string.IsNullOrEmpty(id) && _byId.TryGetValue(id, out EquipmentBaseDefinition? found) ? found : null;

    /// <summary>取某装备类型（<see cref="EquipmentDefinition.Id"/>，如 <c>claw</c>）下的全部具体基底。</summary>
    public IReadOnlyList<EquipmentBaseDefinition> ByTypeId(string typeId)
        => string.IsNullOrEmpty(typeId)
            ? Array.Empty<EquipmentBaseDefinition>()
            : Bases.Where(b => string.Equals(b.TypeId, typeId, StringComparison.Ordinal)).ToList();

    /// <summary>取某 11 大类（单手 / 头部 等）下的全部具体基底。</summary>
    public IReadOnlyList<EquipmentBaseDefinition> ByCategory(EquipmentCategory category)
        => Bases.Where(b => b.Category == category).ToList();

    /// <summary>按名称精确查找第一个匹配的基底（同名不同需求等级的基底可能存在多个，优先用 <see cref="Find"/> 按 id 查）。</summary>
    public EquipmentBaseDefinition? FindByName(string? name)
        => string.IsNullOrWhiteSpace(name)
            ? null
            : Bases.FirstOrDefault(b => string.Equals(b.Name, name, StringComparison.Ordinal));

    public static EquipmentBaseDatabase FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        PayloadDto? payload = JsonSerializer.Deserialize<PayloadDto>(json, JsonOptions);
        if (payload?.Bases is null || payload.Bases.Count == 0)
        {
            throw new InvalidDataException("装备基底库数据格式不正确：缺少 bases 数组。");
        }

        var bases = new List<EquipmentBaseDefinition>(payload.Bases.Count);
        foreach (BaseDto dto in payload.Bases)
        {
            if (!EquipmentCategories.TryParse(dto.Category, out EquipmentCategory category))
            {
                throw new InvalidDataException($"基底 {dto.Id} 的分类「{dto.Category}」未知。");
            }

            var inherent = new List<EquipmentInherentAffix>();
            foreach (InherentDto affix in dto.InherentAffixes ?? new List<InherentDto>())
            {
                var ranges = new List<EquipmentAffixRange>();
                foreach (RangeDto range in affix.Ranges ?? new List<RangeDto>())
                {
                    if (range.Min is null || range.Max is null || range.Min > range.Max)
                    {
                        throw new InvalidDataException($"基底 {dto.Id} 固有词条数值区间不合法。");
                    }

                    ranges.Add(new EquipmentAffixRange(range.Min.Value, range.Max.Value, range.Percent));
                }

                inherent.Add(new EquipmentInherentAffix(affix.ModifierId ?? string.Empty, affix.Text ?? string.Empty, ranges));
            }

            bases.Add(new EquipmentBaseDefinition(
                dto.Id ?? string.Empty,
                dto.Name ?? string.Empty,
                dto.Slug ?? string.Empty,
                dto.TypeId ?? string.Empty,
                dto.TypeName ?? string.Empty,
                category,
                dto.RequiredLevel ?? 0,
                dto.IconUrl ?? string.Empty,
                inherent));
        }

        return new EquipmentBaseDatabase(bases, payload.Source ?? string.Empty, payload.FetchedAt ?? string.Empty, payload.Note ?? string.Empty);
    }

    public static EquipmentBaseDatabase LoadEmbedded()
    {
        Assembly assembly = typeof(EquipmentBaseDatabase).Assembly;
        using Stream? stream = assembly.GetManifestResourceStream(EmbeddedResourceName);
        if (stream is null)
        {
            throw new InvalidDataException($"找不到内嵌资源 {EmbeddedResourceName}；请确认 TorchlightBuild.Core.csproj 已把 Data/equipment_bases.json 标记为 EmbeddedResource。");
        }

        using var reader = new StreamReader(stream);
        return FromJson(reader.ReadToEnd());
    }

    private sealed class PayloadDto
    {
        public string? Source { get; set; }
        public string? FetchedAt { get; set; }
        public string? Note { get; set; }
        public List<BaseDto>? Bases { get; set; }
    }

    private sealed class BaseDto
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? Slug { get; set; }
        public string? TypeId { get; set; }
        public string? TypeName { get; set; }
        public string? Category { get; set; }
        public int? RequiredLevel { get; set; }
        public string? IconUrl { get; set; }
        public List<InherentDto>? InherentAffixes { get; set; }
    }

    private sealed class InherentDto
    {
        public string? ModifierId { get; set; }
        public string? Text { get; set; }
        public List<RangeDto>? Ranges { get; set; }
    }

    private sealed class RangeDto
    {
        public double? Min { get; set; }
        public double? Max { get; set; }
        public bool Percent { get; set; }
    }
}
