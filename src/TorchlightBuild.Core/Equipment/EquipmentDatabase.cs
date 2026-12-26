using System.Reflection;
using System.Text.Json;

namespace TorchlightBuild.Core.Equipment;

/// <summary>
/// 装备物品库数据库：读取内嵌资源 <c>Data/equipments.json</c>
/// （由 <c>tools/fetch_tlidb_equipments.py</c> 从 tlidb Craft 页抓取生成）。
/// 只读；提供 38 件基础装备（11 个分类：单手 / 双手 / 头部 / 胸甲 / 手套 / 鞋子 / 盾牌 / 项链 / 戒指 / 灵戒 / 腰带）
/// 与全部基础词条，按 id / 名称 / 分类 / modifierId 查询。
/// </summary>
public sealed class EquipmentDatabase
{
    private const string EmbeddedResourceName = "TorchlightBuild.Core.Data.equipments.json";

    private static readonly Lazy<EquipmentDatabase> LazyDefault = new(LoadEmbedded, isThreadSafe: true);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly Dictionary<string, EquipmentDefinition> _byId;
    private readonly Dictionary<string, EquipmentDefinition> _byName;
    private readonly Dictionary<string, EquipmentBaseAffix> _affixById;
    private readonly Dictionary<string, EquipmentBaseAffix> _affixByModifierId;

    private EquipmentDatabase(
        IReadOnlyList<EquipmentDefinition> equipments,
        IReadOnlyList<EquipmentCategory> categories,
        string source,
        string fetchedAt,
        string note)
    {
        Equipments = equipments;
        Categories = categories;
        Source = source;
        FetchedAt = fetchedAt;
        Note = note;

        _byId = new Dictionary<string, EquipmentDefinition>(StringComparer.Ordinal);
        _byName = new Dictionary<string, EquipmentDefinition>(StringComparer.Ordinal);
        _affixById = new Dictionary<string, EquipmentBaseAffix>(StringComparer.Ordinal);
        _affixByModifierId = new Dictionary<string, EquipmentBaseAffix>(StringComparer.Ordinal);
        var allAffixes = new List<EquipmentBaseAffix>();

        foreach (EquipmentDefinition equipment in equipments)
        {
            if (!_byId.TryAdd(equipment.Id, equipment))
            {
                throw new ArgumentException($"装备 id 重复：{equipment.Id}", nameof(equipments));
            }

            if (!_byName.TryAdd(equipment.Name, equipment))
            {
                throw new ArgumentException($"装备名称重复：{equipment.Name}", nameof(equipments));
            }

            foreach (EquipmentBaseAffix affix in equipment.BaseAffixes)
            {
                if (!_affixById.TryAdd(affix.Id, affix))
                {
                    throw new ArgumentException($"基础词条 id 重复：{affix.Id}", nameof(equipments));
                }

                if (!_affixByModifierId.TryAdd(affix.ModifierId, affix))
                {
                    throw new ArgumentException($"基础词条 modifierId 重复：{affix.ModifierId}", nameof(equipments));
                }

                allAffixes.Add(affix);
            }
        }

        AllBaseAffixes = allAffixes;
    }

    /// <summary>默认数据库（加载程序集内嵌的 equipments.json，只加载一次）。</summary>
    public static EquipmentDatabase Default => LazyDefault.Value;

    /// <summary>全部基础装备，顺序：单手 → 双手 → 头部 → 胸甲 → 手套 → 鞋子 → 盾牌 → 项链 → 戒指 → 灵戒 → 腰带（各分类内按装备库顺序）。</summary>
    public IReadOnlyList<EquipmentDefinition> Equipments { get; }

    /// <summary>全部分类（保持 equipments.json 的分类顺序）。</summary>
    public IReadOnlyList<EquipmentCategory> Categories { get; }

    /// <summary>全部基础词条（按装备顺序拼接，每件装备内保持 tlidb Craft 页顺序）。</summary>
    public IReadOnlyList<EquipmentBaseAffix> AllBaseAffixes { get; }

    /// <summary>数据来源地址。</summary>
    public string Source { get; }

    /// <summary>抓取日期（yyyy-MM-dd）。</summary>
    public string FetchedAt { get; }

    /// <summary>数据说明。</summary>
    public string Note { get; }

    /// <summary>基础装备数量（38）。</summary>
    public int Count => Equipments.Count;

    /// <summary>基础词条总数（785）。</summary>
    public int BaseAffixCount => AllBaseAffixes.Count;

    /// <summary>按装备 id 查找（如 <c>claw</c> / <c>str-helmet</c>）；找不到返回 <c>null</c>。</summary>
    public EquipmentDefinition? Find(string id)
        => !string.IsNullOrEmpty(id) && _byId.TryGetValue(id, out EquipmentDefinition? equipment) ? equipment : null;

    /// <summary>按中文名查找（如「爪」「力量头部」）；找不到返回 <c>null</c>。</summary>
    public EquipmentDefinition? FindByName(string name)
        => !string.IsNullOrEmpty(name) && _byName.TryGetValue(name, out EquipmentDefinition? equipment) ? equipment : null;

    /// <summary>取某个分类下的全部基础装备（保持装备库顺序）。</summary>
    public IReadOnlyList<EquipmentDefinition> ByCategory(EquipmentCategory category)
        => Equipments.Where(e => e.Category == category).ToList();

    /// <summary>按基础词条 id 查找（如 <c>equipment.claw.base.1500100</c>）；找不到返回 <c>null</c>。</summary>
    public EquipmentBaseAffix? FindBaseAffix(string id)
        => !string.IsNullOrEmpty(id) && _affixById.TryGetValue(id, out EquipmentBaseAffix? affix) ? affix : null;

    /// <summary>按 tlidb modifierId 查找基础词条（如 <c>1500100</c>）；找不到返回 <c>null</c>。</summary>
    public EquipmentBaseAffix? FindBaseAffixByModifierId(string modifierId)
        => !string.IsNullOrEmpty(modifierId) && _affixByModifierId.TryGetValue(modifierId, out EquipmentBaseAffix? affix) ? affix : null;

    /// <summary>从 JSON 文本构造数据库（便于测试与后续支持外部导入）。</summary>
    public static EquipmentDatabase FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        PayloadDto? payload = JsonSerializer.Deserialize<PayloadDto>(json, JsonOptions);
        if (payload?.Equipments is null || payload.Equipments.Count == 0)
        {
            throw new InvalidDataException("装备库数据格式不正确：缺少 equipments 数组。");
        }

        if (payload.Categories is null || payload.Categories.Count == 0)
        {
            throw new InvalidDataException("装备库数据格式不正确：缺少 categories 数组。");
        }

        var categories = new List<EquipmentCategory>(payload.Categories.Count);
        foreach (string? categoryName in payload.Categories)
        {
            if (!EquipmentCategories.TryParse(categoryName, out EquipmentCategory category))
            {
                throw new InvalidDataException($"装备库数据格式不正确：未知的分类「{categoryName}」。");
            }

            if (categories.Contains(category))
            {
                throw new InvalidDataException($"装备库数据格式不正确：分类「{categoryName}」重复。");
            }

            categories.Add(category);
        }

        var equipments = new List<EquipmentDefinition>(payload.Equipments.Count);
        foreach (EquipmentDto dto in payload.Equipments)
        {
            if (string.IsNullOrWhiteSpace(dto.Id))
            {
                throw new InvalidDataException("装备库数据格式不正确：装备缺少 id。");
            }

            if (string.IsNullOrWhiteSpace(dto.Name))
            {
                throw new InvalidDataException($"装备 {dto.Id} 缺少名称。");
            }

            if (!EquipmentCategories.TryParse(dto.Category, out EquipmentCategory category))
            {
                throw new InvalidDataException($"装备 {dto.Id} 的分类「{dto.Category}」未知。");
            }

            if (!categories.Contains(category))
            {
                throw new InvalidDataException($"装备 {dto.Id} 的分类「{dto.Category}」不在 categories 列表中。");
            }

            if (dto.BaseAffixes is null || dto.BaseAffixes.Count == 0)
            {
                throw new InvalidDataException($"装备 {dto.Id} 缺少基础词条（baseAffixes）。");
            }

            var baseAffixes = new List<EquipmentBaseAffix>(dto.BaseAffixes.Count);
            foreach (AffixDto affixDto in dto.BaseAffixes)
            {
                baseAffixes.Add(BuildBaseAffix(dto.Id, affixDto));
            }

            equipments.Add(new EquipmentDefinition(
                dto.Id,
                dto.Name,
                dto.EnglishName ?? string.Empty,
                category,
                baseAffixes));
        }

        return new EquipmentDatabase(
            equipments,
            categories,
            payload.Source ?? string.Empty,
            payload.FetchedAt ?? string.Empty,
            payload.Note ?? string.Empty);
    }

    /// <summary>加载程序集内嵌的 equipments.json。</summary>
    public static EquipmentDatabase LoadEmbedded()
    {
        Assembly assembly = typeof(EquipmentDatabase).Assembly;
        using Stream? stream = assembly.GetManifestResourceStream(EmbeddedResourceName);
        if (stream is null)
        {
            throw new InvalidDataException(
                $"找不到内嵌资源 {EmbeddedResourceName}；请确认 TorchlightBuild.Core.csproj 已把 Data/equipments.json 标记为 EmbeddedResource。");
        }

        using var reader = new StreamReader(stream);
        return FromJson(reader.ReadToEnd());
    }

    private static EquipmentBaseAffix BuildBaseAffix(string equipmentId, AffixDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Id))
        {
            throw new InvalidDataException($"装备 {equipmentId} 的基础词条缺少 id。");
        }

        if (string.IsNullOrWhiteSpace(dto.ModifierId))
        {
            throw new InvalidDataException($"基础词条 {dto.Id} 缺少 modifierId。");
        }

        if (dto.Tier is null || dto.Tier is < 0 or > 2)
        {
            throw new InvalidDataException($"基础词条 {dto.Id} 的档位（tier）只能是 0 / 1 / 2。");
        }

        if (string.IsNullOrWhiteSpace(dto.Text))
        {
            throw new InvalidDataException($"基础词条 {dto.Id} 缺少文本（text）。");
        }

        var ranges = new List<EquipmentAffixRange>();
        if (dto.Ranges is not null)
        {
            foreach (RangeDto rangeDto in dto.Ranges)
            {
                if (rangeDto.Min is null || rangeDto.Max is null)
                {
                    throw new InvalidDataException($"基础词条 {dto.Id} 的数值项缺少 min 或 max。");
                }

                if (rangeDto.Min.Value > rangeDto.Max.Value)
                {
                    throw new InvalidDataException($"基础词条 {dto.Id} 的数值项下限 {rangeDto.Min} 大于上限 {rangeDto.Max}。");
                }

                ranges.Add(new EquipmentAffixRange(rangeDto.Min.Value, rangeDto.Max.Value, rangeDto.Percent));
            }
        }

        return new EquipmentBaseAffix(dto.Id, dto.ModifierId, dto.Tier.Value, dto.Text, ranges);
    }

    // ---------- JSON DTO（字段与 equipments.json 的 camelCase 对应） ----------

    private sealed class PayloadDto
    {
        public string? Source { get; set; }

        public string? FetchedAt { get; set; }

        public string? Note { get; set; }

        public List<string>? Categories { get; set; }

        public List<EquipmentDto>? Equipments { get; set; }
    }

    private sealed class EquipmentDto
    {
        public string? Id { get; set; }

        public string? Name { get; set; }

        public string? EnglishName { get; set; }

        public string? Category { get; set; }

        public List<AffixDto>? BaseAffixes { get; set; }
    }

    private sealed class AffixDto
    {
        public string? Id { get; set; }

        public string? ModifierId { get; set; }

        public int? Tier { get; set; }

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
