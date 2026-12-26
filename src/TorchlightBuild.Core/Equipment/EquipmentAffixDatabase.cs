using System.Reflection;
using System.Text.Json;

namespace TorchlightBuild.Core.Equipment;

/// <summary>
/// 装备词缀库数据库：读取内嵌资源 <c>Data/equipment_affixes.json</c>
/// （由 <c>tools/fetch_tlidb_equipment_affixes.py</c> 从 tlidb 各装备类型详情页「打造」页签抓取生成）。
/// 只读；提供 38 种装备类型的词缀库（前缀 / 后缀全部 T 阶 + 基础词缀 + 侵蚀基底），
/// 按装备 id / 名称 / 词缀 id / modifierId / 类别 / 词缀库查询。
/// </summary>
public sealed class EquipmentAffixDatabase
{
    private const string EmbeddedResourceName = "TorchlightBuild.Core.Data.equipment_affixes.json";

    private static readonly Lazy<EquipmentAffixDatabase> LazyDefault = new(LoadEmbedded, isThreadSafe: true);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly Dictionary<string, EquipmentAffixSet> _byId;
    private readonly Dictionary<string, EquipmentAffixSet> _byName;
    private readonly Dictionary<string, EquipmentAffixDefinition> _affixById;
    private readonly Dictionary<string, EquipmentAffixTier> _tierByModifierId;

    private EquipmentAffixDatabase(
        IReadOnlyList<EquipmentAffixSet> equipments,
        string source,
        string fetchedAt,
        string note)
    {
        Equipments = equipments;
        Source = source;
        FetchedAt = fetchedAt;
        Note = note;

        _byId = new Dictionary<string, EquipmentAffixSet>(StringComparer.Ordinal);
        _byName = new Dictionary<string, EquipmentAffixSet>(StringComparer.Ordinal);
        _affixById = new Dictionary<string, EquipmentAffixDefinition>(StringComparer.Ordinal);
        _tierByModifierId = new Dictionary<string, EquipmentAffixTier>(StringComparer.Ordinal);
        var allAffixes = new List<EquipmentAffixDefinition>();

        foreach (EquipmentAffixSet equipment in equipments)
        {
            if (!_byId.TryAdd(equipment.Id, equipment))
            {
                throw new ArgumentException($"装备 id 重复：{equipment.Id}", nameof(equipments));
            }

            if (!_byName.TryAdd(equipment.Name, equipment))
            {
                throw new ArgumentException($"装备名称重复：{equipment.Name}", nameof(equipments));
            }

            foreach (EquipmentAffixDefinition affix in equipment.AllAffixes)
            {
                if (!_affixById.TryAdd(affix.Id, affix))
                {
                    throw new ArgumentException($"词缀 id 重复：{affix.Id}", nameof(equipments));
                }

                foreach (EquipmentAffixTier tier in affix.Tiers)
                {
                    if (!_tierByModifierId.TryAdd(tier.ModifierId, tier))
                    {
                        throw new ArgumentException($"modifierId 重复：{tier.ModifierId}（{affix.Id}）", nameof(equipments));
                    }
                }

                allAffixes.Add(affix);
            }
        }

        AllAffixes = allAffixes;
    }

    /// <summary>默认数据库（加载程序集内嵌的 equipment_affixes.json，只加载一次）。</summary>
    public static EquipmentAffixDatabase Default => LazyDefault.Value;

    /// <summary>全部装备类型的词缀库（顺序与 <see cref="EquipmentDatabase.Equipments"/> 一致，38 件）。</summary>
    public IReadOnlyList<EquipmentAffixSet> Equipments { get; }

    /// <summary>全部词缀（按装备顺序拼接：前缀 → 后缀 → 基础词缀 → 侵蚀基底）。</summary>
    public IReadOnlyList<EquipmentAffixDefinition> AllAffixes { get; }

    /// <summary>数据来源地址。</summary>
    public string Source { get; }

    /// <summary>抓取日期（yyyy-MM-dd）。</summary>
    public string FetchedAt { get; }

    /// <summary>数据说明。</summary>
    public string Note { get; }

    /// <summary>装备类型数量（38）。</summary>
    public int Count => Equipments.Count;

    /// <summary>词缀条数（2534：前缀 713 + 后缀 684 + 基础词缀 785 + 侵蚀基底 352）。</summary>
    public int AffixCount => AllAffixes.Count;

    /// <summary>T 阶总行数（10868）。</summary>
    public int TierCount => AllAffixes.Sum(a => a.TierCount);

    /// <summary>按装备 id 查找（如 <c>claw</c> / <c>str-shield</c>）；找不到返回 <c>null</c>。</summary>
    public EquipmentAffixSet? Find(string equipmentId)
        => !string.IsNullOrEmpty(equipmentId) && _byId.TryGetValue(equipmentId, out EquipmentAffixSet? equipment) ? equipment : null;

    /// <summary>按装备中文名查找（如「爪」「力量盾牌」）；找不到返回 <c>null</c>。</summary>
    public EquipmentAffixSet? FindByName(string name)
        => !string.IsNullOrEmpty(name) && _byName.TryGetValue(name, out EquipmentAffixSet? equipment) ? equipment : null;

    /// <summary>按词缀 id 查找（如 <c>equipment.str-shield.prefix.104800080</c>）；找不到返回 <c>null</c>。</summary>
    public EquipmentAffixDefinition? FindAffix(string affixId)
        => !string.IsNullOrEmpty(affixId) && _affixById.TryGetValue(affixId, out EquipmentAffixDefinition? affix) ? affix : null;

    /// <summary>按 tlidb modifierId 查找 T 阶（如 <c>104800080</c>）；找不到返回 <c>null</c>。</summary>
    public EquipmentAffixTier? FindByModifierId(string modifierId)
        => !string.IsNullOrEmpty(modifierId) && _tierByModifierId.TryGetValue(modifierId, out EquipmentAffixTier? tier) ? tier : null;

    /// <summary>取全部装备类型中指定类别的词缀（保持装备顺序）。</summary>
    public IReadOnlyList<EquipmentAffixDefinition> ByCategory(EquipmentAffixCategory category)
        => AllAffixes.Where(a => a.Category == category).ToList();

    /// <summary>取全部装备类型中指定词缀库的词缀（前缀 + 后缀，保持装备顺序）。</summary>
    public IReadOnlyList<EquipmentAffixDefinition> ByLibrary(EquipmentAffixLibraryKind library)
        => AllAffixes.Where(a => a.Library == library).ToList();

    /// <summary>从 JSON 文本构造数据库（便于测试与后续支持外部导入）。</summary>
    public static EquipmentAffixDatabase FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        PayloadDto? payload = JsonSerializer.Deserialize<PayloadDto>(json, JsonOptions);
        if (payload?.Equipments is null || payload.Equipments.Count == 0)
        {
            throw new InvalidDataException("装备词缀库数据格式不正确：缺少 equipments 数组。");
        }

        var equipments = new List<EquipmentAffixSet>(payload.Equipments.Count);
        foreach (EquipmentDto dto in payload.Equipments)
        {
            if (string.IsNullOrWhiteSpace(dto.Id))
            {
                throw new InvalidDataException("装备词缀库数据格式不正确：装备缺少 id。");
            }

            if (string.IsNullOrWhiteSpace(dto.Name))
            {
                throw new InvalidDataException($"装备 {dto.Id} 缺少名称。");
            }

            if (!EquipmentCategories.TryParse(dto.Category, out EquipmentCategory category))
            {
                throw new InvalidDataException($"装备 {dto.Id} 的分类「{dto.Category}」未知。");
            }

            var prefixes = BuildPool(dto.Id, dto.Prefixes, EquipmentAffixCategory.Prefix, "prefixes");
            var suffixes = BuildPool(dto.Id, dto.Suffixes, EquipmentAffixCategory.Suffix, "suffixes");
            var baseAffixes = BuildPool(dto.Id, dto.BaseAffixes, EquipmentAffixCategory.Base, "baseAffixes");
            var corrosionBaseAffixes = BuildPool(dto.Id, dto.CorrosionBaseAffixes, EquipmentAffixCategory.CorrosionBase, "corrosionBaseAffixes");
            if (prefixes.Count + suffixes.Count + baseAffixes.Count + corrosionBaseAffixes.Count == 0)
            {
                throw new InvalidDataException($"装备 {dto.Id} 没有任何词缀。");
            }

            equipments.Add(new EquipmentAffixSet(
                dto.Id,
                dto.Name,
                category,
                dto.Slug ?? string.Empty,
                dto.SourceUrl ?? string.Empty,
                prefixes,
                suffixes,
                baseAffixes,
                corrosionBaseAffixes));
        }

        return new EquipmentAffixDatabase(
            equipments,
            payload.Source ?? string.Empty,
            payload.FetchedAt ?? string.Empty,
            payload.Note ?? string.Empty);
    }

    /// <summary>加载程序集内嵌的 equipment_affixes.json。</summary>
    public static EquipmentAffixDatabase LoadEmbedded()
    {
        Assembly assembly = typeof(EquipmentAffixDatabase).Assembly;
        using Stream? stream = assembly.GetManifestResourceStream(EmbeddedResourceName);
        if (stream is null)
        {
            throw new InvalidDataException(
                $"找不到内嵌资源 {EmbeddedResourceName}；请确认 TorchlightBuild.Core.csproj 已把 Data/equipment_affixes.json 标记为 EmbeddedResource。");
        }

        using var reader = new StreamReader(stream);
        return FromJson(reader.ReadToEnd());
    }

    private static List<EquipmentAffixDefinition> BuildPool(
        string equipmentId,
        List<AffixDto>? dtos,
        EquipmentAffixCategory category,
        string fieldName)
    {
        var affixes = new List<EquipmentAffixDefinition>();
        if (dtos is null)
        {
            return affixes;
        }

        foreach (AffixDto dto in dtos)
        {
            if (string.IsNullOrWhiteSpace(dto.Id))
            {
                throw new InvalidDataException($"装备 {equipmentId} 的{category.DisplayName()}（{fieldName}）缺少词缀 id。");
            }

            if (string.IsNullOrWhiteSpace(dto.Template))
            {
                throw new InvalidDataException($"词缀 {dto.Id} 缺少文本模板（template）。");
            }

            EquipmentAffixLibraryKind? library = null;
            if (category.IsCraftable())
            {
                if (!EquipmentAffixLibraryKinds.TryParse(dto.Library, out EquipmentAffixLibraryKind parsedLibrary))
                {
                    throw new InvalidDataException($"词缀 {dto.Id} 的词缀库「{dto.Library}」未知（应为 初阶词缀 / 进阶词缀 / 至臻词缀）。");
                }

                library = parsedLibrary;
            }
            else if (!string.IsNullOrWhiteSpace(dto.Library))
            {
                throw new InvalidDataException($"词缀 {dto.Id} 是{category.DisplayName()}，不应带词缀库「{dto.Library}」。");
            }

            if (dto.Tiers is null || dto.Tiers.Count == 0)
            {
                throw new InvalidDataException($"词缀 {dto.Id} 缺少 T 阶（tiers）。");
            }

            var tiers = new List<EquipmentAffixTier>(dto.Tiers.Count);
            var seenTiers = new HashSet<string>(StringComparer.Ordinal);
            foreach (TierDto tierDto in dto.Tiers)
            {
                EquipmentAffixTier tier = BuildTier(dto.Id, tierDto);
                if (!seenTiers.Add(tier.Tier))
                {
                    throw new InvalidDataException($"词缀 {dto.Id} 的 T 阶 {tier.TierLabel} 重复。");
                }

                tiers.Add(tier);
            }

            affixes.Add(new EquipmentAffixDefinition(dto.Id, category, library, dto.Template, tiers));
        }

        return affixes;
    }

    private static EquipmentAffixTier BuildTier(string affixId, TierDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Tier))
        {
            throw new InvalidDataException($"词缀 {affixId} 的 T 阶缺少 tier 标签。");
        }

        if (string.IsNullOrWhiteSpace(dto.ModifierId))
        {
            throw new InvalidDataException($"词缀 {affixId} 的 T{tierDtoText(dto)} 缺少 modifierId。");
        }

        if (string.IsNullOrWhiteSpace(dto.Text))
        {
            throw new InvalidDataException($"词缀 {affixId} 的 T{tierDtoText(dto)} 缺少文本（text）。");
        }

        if (dto.Level < 0 || dto.Weight < 0)
        {
            throw new InvalidDataException($"词缀 {affixId} 的 T{tierDtoText(dto)} 的 level / weight 不能为负。");
        }

        var ranges = new List<EquipmentAffixRange>();
        if (dto.Ranges is not null)
        {
            foreach (RangeDto rangeDto in dto.Ranges)
            {
                if (rangeDto.Min is null || rangeDto.Max is null)
                {
                    throw new InvalidDataException($"词缀 {affixId} 的 T{tierDtoText(dto)} 的数值项缺少 min 或 max。");
                }

                if (rangeDto.Min.Value > rangeDto.Max.Value)
                {
                    throw new InvalidDataException($"词缀 {affixId} 的 T{tierDtoText(dto)} 的数值项下限 {rangeDto.Min} 大于上限 {rangeDto.Max}。");
                }

                ranges.Add(new EquipmentAffixRange(rangeDto.Min.Value, rangeDto.Max.Value, rangeDto.Percent));
            }
        }

        return new EquipmentAffixTier(dto.Tier, dto.ModifierId, dto.Text, ranges, dto.Level ?? 0, dto.Weight ?? 0);
    }

    private static string tierDtoText(TierDto dto) => dto.Tier?.Trim() ?? string.Empty;

    // ---------- JSON DTO（字段与 equipment_affixes.json 的 camelCase 对应） ----------

    private sealed class PayloadDto
    {
        public string? Source { get; set; }

        public string? FetchedAt { get; set; }

        public string? Note { get; set; }

        public List<EquipmentDto>? Equipments { get; set; }
    }

    private sealed class EquipmentDto
    {
        public string? Id { get; set; }

        public string? Name { get; set; }

        public string? Category { get; set; }

        public string? Slug { get; set; }

        public string? SourceUrl { get; set; }

        public List<AffixDto>? Prefixes { get; set; }

        public List<AffixDto>? Suffixes { get; set; }

        public List<AffixDto>? BaseAffixes { get; set; }

        public List<AffixDto>? CorrosionBaseAffixes { get; set; }
    }

    private sealed class AffixDto
    {
        public string? Id { get; set; }

        public string? Library { get; set; }

        public string? Template { get; set; }

        public List<TierDto>? Tiers { get; set; }
    }

    private sealed class TierDto
    {
        public string? Tier { get; set; }

        public string? ModifierId { get; set; }

        public int? Level { get; set; }

        public int? Weight { get; set; }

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
