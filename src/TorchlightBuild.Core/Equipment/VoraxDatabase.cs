using System.Collections.ObjectModel;
using System.Reflection;
using System.Text.Json;

namespace TorchlightBuild.Core.Equipment;

/// <summary>
/// 一件渴瘾肢体（Vorax Limb / 渴瘾异肢）的定义：名称、所属装备大类、可缝合传奇组与页面说明。
/// 渴瘾装备最多同时穿戴 1 件（<see cref="VoraxDatabase.MaxEquipped"/>）。
/// </summary>
public sealed class VoraxLimbDefinition
{
    public VoraxLimbDefinition(
        string id,
        string name,
        string slug,
        EquipmentCategory category,
        string slotHint,
        string stitchGroup,
        string stitchHint,
        string iconUrl,
        string sourceUrl)
    {
        Id = id;
        Name = name;
        Slug = slug;
        Category = category;
        SlotHint = slotHint;
        StitchGroup = stitchGroup;
        StitchHint = stitchHint;
        IconUrl = iconUrl ?? string.Empty;
        SourceUrl = sourceUrl ?? string.Empty;
    }

    /// <summary>渴瘾肢体 id（如 <c>vorax-limb-digits</c>）。</summary>
    public string Id { get; }

    /// <summary>中文名（如「渴瘾肢体：指部」）。</summary>
    public string Name { get; }

    /// <summary>tlidb 页面 slug（如 <c>Vorax_Limb_Digits</c>）。</summary>
    public string Slug { get; }

    /// <summary>所属装备大类（决定可穿戴槽位）。</summary>
    public EquipmentCategory Category { get; }

    public string CategoryName => Category.DisplayName();

    /// <summary>部位说明（如「手指」）。</summary>
    public string SlotHint { get; }

    /// <summary>可缝合传奇装备分组 id。</summary>
    public string StitchGroup { get; }

    /// <summary>可缝合说明（如「可缝合包含：鞋子、腰带、戒指词缀的器官」）。</summary>
    public string StitchHint { get; }

    public string IconUrl { get; }

    /// <summary>本地图标文件名（Assets/Equipment/Vorax 下的 PNG，保持源图比例）。</summary>
    public string IconFileName => IconFileNaming.ToPngFileName(IconUrl);

    public string SourceUrl { get; }

    public override string ToString() => $"{Name}（{CategoryName}）";
}

/// <summary>一组渴瘾肢体可缝合的传奇装备清单。</summary>
public sealed class VoraxStitchGroup
{
    public VoraxStitchGroup(string stitchHint, string sourceUrl, IReadOnlyList<string> legendaryIds)
    {
        StitchHint = stitchHint;
        SourceUrl = sourceUrl;
        LegendaryIds = new ReadOnlyCollection<string>(legendaryIds.ToList());
        IdSet = new HashSet<string>(LegendaryIds, StringComparer.Ordinal);
    }

    public string StitchHint { get; }

    public string SourceUrl { get; }

    /// <summary>可缝合传奇装备 id 列表（对应 <see cref="LegendaryEquipmentDatabase"/>）。</summary>
    public IReadOnlyList<string> LegendaryIds { get; }

    private HashSet<string> IdSet { get; }

    public bool Contains(string legendaryId) => IdSet.Contains(legendaryId);
}

/// <summary>
/// 渴瘾装备数据库：加载内嵌的 <c>Data/vorax_affixes.json</c>（10 件渴瘾肢体的专属词缀库）
/// 与 <c>Data/vorax_stitch_legendaries.json</c>（3 组可缝合传奇装备清单、10 件肢体定义）。
/// 只读渴瘾装备相关静态数据；渴瘾装备实例与穿戴规则见 <see cref="EquipmentInstance"/> 与 <see cref="EquipmentLoadout"/>。
/// </summary>
public sealed class VoraxDatabase
{
    private const string AffixesResourceName = "TorchlightBuild.Core.Data.vorax_affixes.json";
    private const string StitchResourceName = "TorchlightBuild.Core.Data.vorax_stitch_legendaries.json";

    private static readonly Lazy<VoraxDatabase> LazyDefault = new(LoadEmbedded, isThreadSafe: true);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly Dictionary<string, VoraxLimbDefinition> _limbsById;
    private readonly Dictionary<string, VoraxStitchGroup> _groups;
    private readonly Dictionary<string, EquipmentAffixSet> _affixSetsById;
    private readonly Dictionary<string, EquipmentDefinition> _definitionsById;
    private readonly Dictionary<string, EquipmentBaseDefinition> _basesById;

    private VoraxDatabase(
        EquipmentAffixDatabase affixDatabase,
        IReadOnlyList<VoraxLimbDefinition> limbs,
        IReadOnlyDictionary<string, VoraxStitchGroup> groups,
        int maxEquipped,
        string source,
        string fetchedAt,
        string note)
    {
        AffixDatabase = affixDatabase;
        Limbs = limbs;
        Groups = groups;
        MaxEquipped = maxEquipped;
        Source = source;
        FetchedAt = fetchedAt;
        Note = note;

        _limbsById = limbs.ToDictionary(l => l.Id, StringComparer.Ordinal);
        _groups = new Dictionary<string, VoraxStitchGroup>(groups, StringComparer.Ordinal);
        _affixSetsById = new Dictionary<string, EquipmentAffixSet>(StringComparer.Ordinal);
        _definitionsById = new Dictionary<string, EquipmentDefinition>(StringComparer.Ordinal);
        _basesById = new Dictionary<string, EquipmentBaseDefinition>(StringComparer.Ordinal);
        foreach (EquipmentAffixSet set in affixDatabase.Equipments)
        {
            _affixSetsById[set.Id] = set;
        }

        foreach (VoraxLimbDefinition limb in limbs)
        {
            _definitionsById[limb.Id] = new EquipmentDefinition(
                limb.Id, limb.Name, limb.Slug, limb.Category,
                new[] { new EquipmentBaseAffix(limb.Id + ".vorax", "vorax", 0, "渴瘾装备专属词缀库") });
            _basesById[limb.Id] = new EquipmentBaseDefinition(
                limb.Id, limb.Name, limb.Slug, limb.Id, limb.Name, limb.Category,
                0, limb.IconUrl, Array.Empty<EquipmentInherentAffix>());
        }
    }

    /// <summary>默认数据库（程序集内嵌资源，只加载一次）。</summary>
    public static VoraxDatabase Default => LazyDefault.Value;

    /// <summary>渴瘾装备专属词缀库（10 件渴瘾肢体的基础词缀 + 打造词缀，与正常装备词缀库完全独立）。</summary>
    public EquipmentAffixDatabase AffixDatabase { get; }

    /// <summary>10 件渴瘾肢体定义。</summary>
    public IReadOnlyList<VoraxLimbDefinition> Limbs { get; }

    /// <summary>3 组可缝合传奇装备清单。</summary>
    public IReadOnlyDictionary<string, VoraxStitchGroup> Groups { get; }

    /// <summary>同时最多可穿戴的渴瘾装备件数（1）。</summary>
    public int MaxEquipped { get; }

    public string Source { get; }

    public string FetchedAt { get; }

    public string Note { get; }

    public int Count => Limbs.Count;

    /// <summary>按 id 查找渴瘾肢体定义。</summary>
    public VoraxLimbDefinition? FindLimb(string? limbId)
        => !string.IsNullOrEmpty(limbId) && _limbsById.TryGetValue(limbId, out VoraxLimbDefinition? limb) ? limb : null;

    /// <summary>取指定渴瘾肢体的专属词缀库；找不到返回 <c>null</c>。</summary>
    public EquipmentAffixSet? AffixSetOf(string? limbId)
        => !string.IsNullOrEmpty(limbId) && _affixSetsById.TryGetValue(limbId, out EquipmentAffixSet? set) ? set : null;

    /// <summary>取渴瘾肢体对应的装备类型定义（用于槽位分类与显示名）。</summary>
    public EquipmentDefinition DefinitionOf(string limbId)
        => _definitionsById.TryGetValue(limbId, out EquipmentDefinition? definition)
            ? definition
            : throw new ArgumentException($"未知的渴瘾肢体：{limbId}", nameof(limbId));

    /// <summary>取渴瘾肢体对应的装备基底（无固有词条，仅用于统一实例结构）。</summary>
    public EquipmentBaseDefinition BaseOf(string limbId)
        => _basesById.TryGetValue(limbId, out EquipmentBaseDefinition? baseDefinition)
            ? baseDefinition
            : throw new ArgumentException($"未知的渴瘾肢体：{limbId}", nameof(limbId));

    /// <summary>取指定渴瘾肢体可缝合的传奇装备 id 列表。</summary>
    public IReadOnlyList<string> AllowedLegendaryIds(VoraxLimbDefinition limb)
        => _groups.TryGetValue(limb.StitchGroup, out VoraxStitchGroup? group) ? group.LegendaryIds : Array.Empty<string>();

    /// <summary>判断某传奇装备能否作为该渴瘾肢体的缝合装备。</summary>
    public bool IsLegendaryAllowed(VoraxLimbDefinition limb, LegendaryEquipmentDefinition legendary)
        => _groups.TryGetValue(limb.StitchGroup, out VoraxStitchGroup? group)
           && group.Contains(legendary.Id);

    /// <summary>从内嵌资源加载默认数据库。</summary>
    public static VoraxDatabase LoadEmbedded()
    {
        Assembly assembly = typeof(VoraxDatabase).Assembly;
        string affixJson = ReadResource(assembly, AffixesResourceName);
        string stitchJson = ReadResource(assembly, StitchResourceName);
        return FromJson(affixJson, stitchJson);
    }

    /// <summary>从 JSON 文本构造数据库（便于测试）。</summary>
    public static VoraxDatabase FromJson(string affixJson, string stitchJson)
    {
        EquipmentAffixDatabase affixes = EquipmentAffixDatabase.FromJson(affixJson);
        StitchPayloadDto? payload = JsonSerializer.Deserialize<StitchPayloadDto>(stitchJson, JsonOptions)
            ?? throw new InvalidDataException("渴瘾缝合数据格式不正确。");

        var limbs = new List<VoraxLimbDefinition>();
        if (payload.Limbs is not null)
        {
            foreach (LimbDto dto in payload.Limbs)
            {
                if (string.IsNullOrWhiteSpace(dto.Id) || string.IsNullOrWhiteSpace(dto.Name))
                {
                    throw new InvalidDataException("渴瘾肢体定义缺少 id 或名称。");
                }

                if (!EquipmentCategories.TryParse(dto.Category, out EquipmentCategory category))
                {
                    throw new InvalidDataException($"渴瘾肢体 {dto.Id} 的分类「{dto.Category}」未知。");
                }

                limbs.Add(new VoraxLimbDefinition(
                    dto.Id, dto.Name, dto.Slug ?? string.Empty, category,
                    dto.SlotHint ?? string.Empty, dto.StitchGroup ?? string.Empty,
                    dto.StitchHint ?? string.Empty, dto.IconUrl ?? string.Empty, dto.SourceUrl ?? string.Empty));
            }
        }

        var groups = new Dictionary<string, VoraxStitchGroup>(StringComparer.Ordinal);
        if (payload.Groups is not null)
        {
            foreach ((string key, GroupDto dto) in payload.Groups)
            {
                groups[key] = new VoraxStitchGroup(
                    dto.StitchHint ?? string.Empty,
                    dto.SourceUrl ?? string.Empty,
                    dto.LegendaryIds ?? new List<string>());
            }
        }

        return new VoraxDatabase(
            affixes, limbs, groups,
            payload.MaxEquipped > 0 ? payload.MaxEquipped : 1,
            payload.Source ?? string.Empty,
            payload.FetchedAt ?? string.Empty,
            payload.Note ?? string.Empty);
    }

    private static string ReadResource(Assembly assembly, string resourceName)
    {
        using Stream? stream = assembly.GetManifestResourceStream(resourceName);
        if (stream is null)
        {
            throw new InvalidDataException($"找不到内嵌资源 {resourceName}；请确认 TorchlightBuild.Core.csproj 已把它标记为 EmbeddedResource。");
        }

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private sealed class StitchPayloadDto
    {
        public string? Source { get; set; }
        public string? FetchedAt { get; set; }
        public string? Note { get; set; }
        public int MaxEquipped { get; set; }
        public List<LimbDto>? Limbs { get; set; }
        public Dictionary<string, GroupDto>? Groups { get; set; }
    }

    private sealed class LimbDto
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? Slug { get; set; }
        public string? Category { get; set; }
        public string? SlotHint { get; set; }
        public string? StitchGroup { get; set; }
        public string? StitchHint { get; set; }
        public string? IconUrl { get; set; }
        public string? SourceUrl { get; set; }
    }

    private sealed class GroupDto
    {
        public string? StitchHint { get; set; }
        public string? SourceUrl { get; set; }
        public List<string>? LegendaryIds { get; set; }
    }
}
