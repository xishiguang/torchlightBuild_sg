using System.Reflection;
using System.Text.Json;

namespace TorchlightBuild.Core.Divinities;

/// <summary>
/// 冥王神格数据库：读取内嵌资源 <c>Data/nether_kings_divinity.json</c>
/// （由 <c>tools/fetch_tlidb_nether_kings_divinity.py</c> 从 tlidb「冥王的神格」页抓取生成）。
/// <para>
/// 包含三种完整神格（审判 / 侵染 / 放逐）与 116 条冥王天赋点词缀（小型 20 / 中型 20 / 传奇中型 21 / 至臻 55）。
/// 每名角色最多安装 1 枚、完整神格 3 个孔位。
/// </para>
/// </summary>
public sealed class NetherKingDivinityDatabase
{
    private const string EmbeddedResourceName = "TorchlightBuild.Core.Data.nether_kings_divinity.json";

    private static readonly Lazy<NetherKingDivinityDatabase> LazyDefault = new(LoadEmbedded, isThreadSafe: true);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly Dictionary<string, NetherKingDivinityTypeDefinition> _typesById;

    private NetherKingDivinityDatabase(
        IReadOnlyList<NetherKingDivinityTypeDefinition> types,
        IReadOnlyList<NetherKingDivinityAffixDefinition> affixes,
        int maxEquipped,
        int slotCount,
        string source,
        string fetchedAt,
        string note)
    {
        Types = types;
        Affixes = affixes;
        AffixLibrary = new NetherKingDivinityAffixLibrary(affixes);
        MaxEquipped = maxEquipped;
        SlotCount = slotCount;
        Source = source;
        FetchedAt = fetchedAt;
        Note = note;

        _typesById = new Dictionary<string, NetherKingDivinityTypeDefinition>(StringComparer.Ordinal);
        foreach (NetherKingDivinityTypeDefinition type in types)
        {
            if (!_typesById.TryAdd(type.Id, type))
            {
                throw new ArgumentException($"冥王神格类型 id 重复：{type.Id}", nameof(types));
            }
        }
    }

    /// <summary>默认数据库（程序集内嵌资源，只加载一次）。</summary>
    public static NetherKingDivinityDatabase Default => LazyDefault.Value;

    /// <summary>三种完整神格（审判 / 侵染 / 放逐），保持 tlidb 顺序。</summary>
    public IReadOnlyList<NetherKingDivinityTypeDefinition> Types { get; }

    /// <summary>全部冥王天赋点词缀（116 条）。</summary>
    public IReadOnlyList<NetherKingDivinityAffixDefinition> Affixes { get; }

    /// <summary>冥王神格词缀库（与 <see cref="Affixes"/> 同源）。</summary>
    public NetherKingDivinityAffixLibrary AffixLibrary { get; }

    /// <summary>每名角色可同时安装的神格数量上限（1）。</summary>
    public int MaxEquipped { get; }

    /// <summary>完整神格的孔位数（3）。</summary>
    public int SlotCount { get; }

    /// <summary>数据来源地址。</summary>
    public string Source { get; }

    /// <summary>抓取日期（yyyy-MM-dd）。</summary>
    public string FetchedAt { get; }

    /// <summary>数据说明。</summary>
    public string Note { get; }

    /// <summary>神格类型数量（3）。</summary>
    public int TypeCount => Types.Count;

    /// <summary>词缀总数（116）。</summary>
    public int AffixCount => Affixes.Count;

    /// <summary>按类型 id 查找（judgment / contamination / banishment）；找不到返回 <c>null</c>。</summary>
    public NetherKingDivinityTypeDefinition? FindType(string? id)
        => !string.IsNullOrWhiteSpace(id) && _typesById.TryGetValue(id, out NetherKingDivinityTypeDefinition? type) ? type : null;

    /// <summary>按词缀 id 查找；找不到返回 <c>null</c>。</summary>
    public NetherKingDivinityAffixDefinition? FindAffix(string? id) => AffixLibrary.Find(id);

    /// <summary>取指定分类的全部词缀。</summary>
    public IReadOnlyList<NetherKingDivinityAffixDefinition> ByKind(NetherKingDivinityAffixKind kind)
        => AffixLibrary.ByKind(kind);

    /// <summary>从 JSON 文本构造数据库（便于测试）。</summary>
    public static NetherKingDivinityDatabase FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        PayloadDto? payload = JsonSerializer.Deserialize<PayloadDto>(json, JsonOptions);
        if (payload?.Types is null || payload.Types.Count == 0)
        {
            throw new InvalidDataException("冥王神格数据格式不正确：缺少 types 数组。");
        }

        if (payload.Affixes is null || payload.Affixes.Count == 0)
        {
            throw new InvalidDataException("冥王神格数据格式不正确：缺少 affixes 数组。");
        }

        var types = new List<NetherKingDivinityTypeDefinition>(payload.Types.Count);
        foreach (TypeDto dto in payload.Types)
        {
            if (string.IsNullOrWhiteSpace(dto.Id))
            {
                throw new InvalidDataException("冥王神格数据格式不正确：类型缺少 id。");
            }

            if (string.IsNullOrWhiteSpace(dto.Name))
            {
                throw new InvalidDataException($"冥王神格类型 {dto.Id} 缺少名称。");
            }

            if (string.IsNullOrWhiteSpace(dto.ShortName))
            {
                throw new InvalidDataException($"冥王神格类型 {dto.Id} 缺少简称。");
            }

            if (string.IsNullOrWhiteSpace(dto.Description))
            {
                throw new InvalidDataException($"冥王神格类型 {dto.Id} 缺少描述。");
            }

            var keywords = new List<string>();
            if (dto.Keywords is not null)
            {
                foreach (string? keyword in dto.Keywords)
                {
                    if (!string.IsNullOrWhiteSpace(keyword))
                    {
                        keywords.Add(keyword.Trim());
                    }
                }
            }

            var effects = new List<NetherKingDivinityEffect>();
            if (dto.Effects is not null)
            {
                foreach (EffectDto effectDto in dto.Effects)
                {
                    if (string.IsNullOrWhiteSpace(effectDto.Name) || effectDto.Lines is null || effectDto.Lines.Count == 0)
                    {
                        throw new InvalidDataException($"冥王神格类型 {dto.Id} 的放逐效果缺少名称或说明。");
                    }

                    effects.Add(new NetherKingDivinityEffect(effectDto.Name, effectDto.Lines));
                }
            }

            types.Add(new NetherKingDivinityTypeDefinition(
                dto.Id,
                dto.Name,
                dto.ShortName,
                dto.Slug ?? string.Empty,
                dto.Icon ?? string.Empty,
                dto.IconUrl ?? string.Empty,
                keywords,
                dto.Description,
                effects,
                dto.SourceUrl ?? string.Empty));
        }

        var affixes = new List<NetherKingDivinityAffixDefinition>(payload.Affixes.Count);
        var seenSourceIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (AffixDto dto in payload.Affixes)
        {
            if (string.IsNullOrWhiteSpace(dto.Id))
            {
                throw new InvalidDataException("冥王神格数据格式不正确：词缀缺少 id。");
            }

            if (string.IsNullOrWhiteSpace(dto.SourceId))
            {
                throw new InvalidDataException($"冥王神格词缀 {dto.Id} 缺少 sourceId。");
            }

            if (!seenSourceIds.Add(dto.SourceId))
            {
                throw new InvalidDataException($"冥王神格词缀 sourceId 重复：{dto.SourceId}");
            }

            if (!NetherKingDivinityAffixKinds.TryParse(dto.KindKey, out NetherKingDivinityAffixKind kind)
                && !NetherKingDivinityAffixKinds.TryParse(dto.Kind, out kind))
            {
                throw new InvalidDataException($"冥王神格词缀 {dto.Id} 的分类未知：「{dto.KindKey} / {dto.Kind}」。");
            }

            if (string.IsNullOrWhiteSpace(dto.Text))
            {
                throw new InvalidDataException($"冥王神格词缀 {dto.Id} 缺少文本。");
            }

            affixes.Add(new NetherKingDivinityAffixDefinition(dto.Id, dto.SourceId, kind, dto.Text));
        }

        return new NetherKingDivinityDatabase(
            types,
            affixes,
            payload.MaxEquipped > 0 ? payload.MaxEquipped : 1,
            payload.SlotCount > 0 ? payload.SlotCount : 3,
            payload.Source ?? string.Empty,
            payload.FetchedAt ?? string.Empty,
            payload.Note ?? string.Empty);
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

    private static NetherKingDivinityDatabase LoadEmbedded()
    {
        Assembly assembly = typeof(NetherKingDivinityDatabase).Assembly;
        return FromJson(ReadResource(assembly, EmbeddedResourceName));
    }

    private sealed class PayloadDto
    {
        public string? Source { get; set; }
        public string? FetchedAt { get; set; }
        public string? Note { get; set; }
        public int MaxEquipped { get; set; }
        public int SlotCount { get; set; }
        public List<TypeDto>? Types { get; set; }
        public List<AffixDto>? Affixes { get; set; }
    }

    private sealed class TypeDto
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? ShortName { get; set; }
        public string? Slug { get; set; }
        public string? Icon { get; set; }
        public string? IconUrl { get; set; }
        public List<string>? Keywords { get; set; }
        public string? Description { get; set; }
        public List<EffectDto>? Effects { get; set; }
        public string? SourceUrl { get; set; }
    }

    private sealed class EffectDto
    {
        public string? Name { get; set; }
        public List<string>? Lines { get; set; }
    }

    private sealed class AffixDto
    {
        public string? Id { get; set; }
        public string? SourceId { get; set; }
        public string? Kind { get; set; }
        public string? KindKey { get; set; }
        public string? Text { get; set; }
    }
}
