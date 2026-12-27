using System.Reflection;
using System.Text.Json;

namespace TorchlightBuild.Core.Divinities;

/// <summary>
/// 神格石板数据库：读取内嵌资源 <c>Data/divinity_slates.json</c>
/// （由 <c>tools/fetch_tlidb_divinity_slates.py</c> 从 tlidb「神格石板」页与各详情页抓取生成）。
/// <para>
/// 包含基础规则、24 格棋盘布局、6 种四格形状、6 类非传奇神格石板（绑定六神天赋页）、
/// 957 条非传奇天赋（含 27 条新神额外中型天赋）、163 条核心天赋、7 件传奇神格石板与冥王分类摘要。
/// </para>
/// </summary>
public sealed class DivinitySlateDatabase
{
    private const string EmbeddedResourceName = "TorchlightBuild.Core.Data.divinity_slates.json";

    private static readonly Lazy<DivinitySlateDatabase> LazyDefault = new(LoadEmbedded, isThreadSafe: true);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly Dictionary<string, DivinitySlateShape> _shapes;
    private readonly Dictionary<string, DivinitySlateTypeDefinition> _types;
    private readonly Dictionary<string, DivinityLegendarySlateDefinition> _legendaries;

    private DivinitySlateDatabase(
        string source,
        string fetchedAt,
        string note,
        DivinitySlateRules rules,
        IReadOnlyList<DivinitySlateShape> shapes,
        IReadOnlyList<DivinitySlateTypeDefinition> nonLegendaryTypes,
        IReadOnlyList<DivinitySlateTalentDefinition> nonLegendaryTalents,
        IReadOnlyList<DivinitySlateTalentDefinition> extraTalents,
        IReadOnlyList<DivinitySlateTalentDefinition> coreTalents,
        IReadOnlyList<DivinityLegendarySlateDefinition> legendarySlates,
        IReadOnlyList<DivinityNetherKingTypeSummary> netherKingTypes,
        int netherKingAffixCount,
        int netherKingMaxEquipped,
        int netherKingSlotCount)
    {
        Source = source;
        FetchedAt = fetchedAt;
        Note = note;
        Rules = rules;
        Shapes = shapes;
        NonLegendaryTypes = nonLegendaryTypes;
        NonLegendaryTalents = nonLegendaryTalents;
        ExtraTalents = extraTalents;
        CoreTalents = coreTalents;
        LegendarySlates = legendarySlates;
        NetherKingTypes = netherKingTypes;
        NetherKingAffixCount = netherKingAffixCount;
        NetherKingMaxEquipped = netherKingMaxEquipped;
        NetherKingSlotCount = netherKingSlotCount;

        _shapes = shapes.ToDictionary(s => s.Id, StringComparer.Ordinal);
        _types = new Dictionary<string, DivinitySlateTypeDefinition>(StringComparer.Ordinal);
        foreach (DivinitySlateTypeDefinition type in nonLegendaryTypes)
        {
            if (!_types.TryAdd(type.Id, type))
            {
                throw new ArgumentException($"非传奇神格石板类型 id 重复：{type.Id}");
            }

            foreach (DivinitySlateBaseShape baseShape in type.Shapes)
            {
                if (!_shapes.ContainsKey(baseShape.ShapeId))
                {
                    throw new ArgumentException($"非传奇神格石板 {type.Id} 引用了未知形状：{baseShape.ShapeId}");
                }
            }
        }

        _legendaries = new Dictionary<string, DivinityLegendarySlateDefinition>(StringComparer.Ordinal);
        foreach (DivinityLegendarySlateDefinition slate in legendarySlates)
        {
            if (!_legendaries.TryAdd(slate.Id, slate))
            {
                throw new ArgumentException($"传奇神格石板 id 重复：{slate.Id}");
            }
        }
    }

    /// <summary>默认数据库（程序集内嵌资源，只加载一次）。</summary>
    public static DivinitySlateDatabase Default => LazyDefault.Value;

    public string Source { get; }

    public string FetchedAt { get; }

    public string Note { get; }

    public DivinitySlateRules Rules { get; }

    /// <summary>六种基础四格形状（L1 / L2 / O1 / T1 / Z1 / Z2）。</summary>
    public IReadOnlyList<DivinitySlateShape> Shapes { get; }

    /// <summary>六类非传奇神格石板（狩猎 / 欺诈 / 知识 / 征战 / 机械 / 巨力）。</summary>
    public IReadOnlyList<DivinitySlateTypeDefinition> NonLegendaryTypes { get; }

    /// <summary>957 条非传奇天赋（小型 395 / 中型 312 / 传奇中型 250；含 27 条 IsExtra 的新神中型）。</summary>
    public IReadOnlyList<DivinitySlateTalentDefinition> NonLegendaryTalents { get; }

    /// <summary>27 条新神中型天赋（不归入六类标准石板，单独保留）。</summary>
    public IReadOnlyList<DivinitySlateTalentDefinition> ExtraTalents { get; }

    /// <summary>163 条核心天赋（只能出现在神之谱系上）。</summary>
    public IReadOnlyList<DivinitySlateTalentDefinition> CoreTalents { get; }

    /// <summary>7 件传奇神格石板。</summary>
    public IReadOnlyList<DivinityLegendarySlateDefinition> LegendarySlates { get; }

    /// <summary>冥王神格石板 3 种（审判 / 侵染 / 放逐）的分类摘要。</summary>
    public IReadOnlyList<DivinityNetherKingTypeSummary> NetherKingTypes { get; }

    public int NetherKingAffixCount { get; }

    public int NetherKingMaxEquipped { get; }

    public int NetherKingSlotCount { get; }

    public int ShapeCount => Shapes.Count;

    public int NonLegendaryTypeCount => NonLegendaryTypes.Count;

    public int LegendarySlateCount => LegendarySlates.Count;

    public int CoreTalentCount => CoreTalents.Count;

    public int NetherKingTypeCount => NetherKingTypes.Count;

    /// <summary>编年史「非传奇神格石板 /1236」包含的总条目：957 天赋 + 163 核心 + 116 冥王。</summary>
    public int TotalTalentPoolCount => NonLegendaryTalents.Count + CoreTalents.Count + NetherKingAffixCount;

    public bool HasCoreTalents => CoreTalents.Count > 0;

    public DivinitySlateShape? FindShape(string? id)
        => !string.IsNullOrWhiteSpace(id) && _shapes.TryGetValue(id, out DivinitySlateShape? shape) ? shape : null;

    public DivinitySlateTypeDefinition? FindType(string? id)
        => !string.IsNullOrWhiteSpace(id) && _types.TryGetValue(id, out DivinitySlateTypeDefinition? type) ? type : null;

    public DivinityLegendarySlateDefinition? FindLegendarySlate(string? id)
        => !string.IsNullOrWhiteSpace(id) && _legendaries.TryGetValue(id, out DivinityLegendarySlateDefinition? slate) ? slate : null;

    /// <summary>指定六神类别（hunting / deception / knowledge / war / machines / might）的非传奇天赋，不含额外新神。</summary>
    public IReadOnlyList<DivinitySlateTalentDefinition> TalentsForCategory(string categoryId)
        => NonLegendaryTalents
            .Where(t => !t.IsExtra && string.Equals(t.CategoryId, categoryId, StringComparison.Ordinal))
            .ToList();

    public IReadOnlyList<DivinitySlateTalentDefinition> NonLegendaryTalentsByKind(DivinitySlateTalentKind kind)
        => NonLegendaryTalents.Where(t => t.Kind == kind).ToList();

    public IReadOnlyList<DivinitySlateTalentDefinition> CoreTalentsByGroup(string groupName)
        => CoreTalents.Where(t => string.Equals(t.GroupName, groupName, StringComparison.Ordinal)).ToList();

    /// <summary>从 JSON 文本构造数据库（便于测试）。</summary>
    public static DivinitySlateDatabase FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        PayloadDto? payload = JsonSerializer.Deserialize<PayloadDto>(json, JsonOptions);
        if (payload is null)
        {
            throw new InvalidDataException("神格石板数据格式不正确。");
        }

        if (payload.NonLegendaryTypes is null || payload.NonLegendaryTypes.Count == 0)
        {
            throw new InvalidDataException("神格石板数据缺少 nonLegendaryTypes 数组。");
        }

        if (payload.Shapes is null || payload.Shapes.Count == 0)
        {
            throw new InvalidDataException("神格石板数据缺少 shapes 数组。");
        }

        if (payload.NonLegendaryTalents is null || payload.NonLegendaryTalents.Count == 0)
        {
            throw new InvalidDataException("神格石板数据缺少 nonLegendaryTalents 数组。");
        }

        if (payload.CoreTalents is null || payload.CoreTalents.Count == 0)
        {
            throw new InvalidDataException("神格石板数据缺少 coreTalents 数组。");
        }

        if (payload.LegendarySlates is null || payload.LegendarySlates.Count == 0)
        {
            throw new InvalidDataException("神格石板数据缺少 legendarySlates 数组。");
        }

        var shapes = new List<DivinitySlateShape>(payload.Shapes.Count);
        var shapeIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (ShapeDto dto in payload.Shapes)
        {
            if (string.IsNullOrWhiteSpace(dto.Id) || dto.Cells is null || dto.Cells.Count == 0)
            {
                throw new InvalidDataException("神格石板 shapes 中存在缺少 id / cells 的条目。");
            }

            if (!shapeIds.Add(dto.Id))
            {
                throw new InvalidDataException($"神格石板形状 id 重复：{dto.Id}");
            }

            var cells = new List<DivinityBoardCell>();
            foreach (int[] cell in dto.Cells)
            {
                if (cell.Length != 2)
                {
                    throw new InvalidDataException($"神格石板形状 {dto.Id} 的格子必须为 [row, col]。");
                }

                cells.Add(new DivinityBoardCell(cell[0], cell[1]));
            }

            shapes.Add(new DivinitySlateShape(dto.Id, dto.Name ?? dto.Id, cells));
        }

        var types = new List<DivinitySlateTypeDefinition>(payload.NonLegendaryTypes.Count);
        foreach (TypeDto dto in payload.NonLegendaryTypes)
        {
            if (string.IsNullOrWhiteSpace(dto.Id) || string.IsNullOrWhiteSpace(dto.Name))
            {
                throw new InvalidDataException("非传奇神格石板类型缺少 id 或名称。");
            }

            if (dto.Shapes is null || dto.Shapes.Count != 6)
            {
                throw new InvalidDataException($"非传奇神格石板 {dto.Id} 应有 6 种形状。");
            }

            var baseShapes = dto.Shapes
                .Select(s => new DivinitySlateBaseShape(s.ShapeId ?? string.Empty, s.ItemId ?? string.Empty, s.Icon ?? string.Empty))
                .ToList();
            TalentCountsDto? counts = dto.TalentCounts;
            types.Add(new DivinitySlateTypeDefinition(
                dto.Id ?? string.Empty,
                dto.Name ?? string.Empty,
                dto.GodId ?? string.Empty,
                dto.GodName ?? string.Empty,
                dto.Attribute ?? string.Empty,
                dto.IconSlug ?? string.Empty,
                dto.Slug ?? string.Empty,
                dto.Icon ?? string.Empty,
                dto.SourceUrl ?? string.Empty,
                baseShapes,
                counts?.Small ?? 0,
                counts?.Medium ?? 0,
                counts?.Legendary ?? 0));
        }

        var regularTalents = new List<DivinitySlateTalentDefinition>(payload.NonLegendaryTalents.Count);
        foreach (TalentDto dto in payload.NonLegendaryTalents)
        {
            if (!DivinitySlateLabels.TryParseKind(dto.KindKey, out DivinitySlateTalentKind kind)
                && !DivinitySlateLabels.TryParseKind(dto.Kind, out kind))
            {
                throw new InvalidDataException($"非传奇天赋 {dto.Id} 的分类未知：{dto.KindKey} / {dto.Kind}");
            }

            if (kind == DivinitySlateTalentKind.Core)
            {
                throw new InvalidDataException($"非传奇天赋 {dto.Id} 不能是核心天赋。");
            }

            regularTalents.Add(BuildTalent(dto, kind));
        }

        var coreTalents = new List<DivinitySlateTalentDefinition>(payload.CoreTalents.Count);
        foreach (TalentDto dto in payload.CoreTalents)
        {
            coreTalents.Add(BuildTalent(dto, DivinitySlateTalentKind.Core));
        }

        var extraTalents = payload.ExtraTalents is null
            ? regularTalents.Where(t => t.IsExtra).ToList()
            : payload.ExtraTalents.Select(dto =>
            {
                if (!DivinitySlateLabels.TryParseKind(dto.KindKey, out DivinitySlateTalentKind kind))
                {
                    kind = DivinitySlateTalentKind.Medium;
                }

                return BuildTalent(dto, kind);
            }).ToList();

        var legendaries = new List<DivinityLegendarySlateDefinition>(payload.LegendarySlates.Count);
        foreach (LegendaryDto dto in payload.LegendarySlates)
        {
            if (string.IsNullOrWhiteSpace(dto.Id) || string.IsNullOrWhiteSpace(dto.Name))
            {
                throw new InvalidDataException("传奇神格石板缺少 id 或名称。");
            }

            if (dto.ShapeCells is null || dto.ShapeCells.Count == 0)
            {
                throw new InvalidDataException($"传奇神格石板 {dto.Name} 缺少形状。");
            }

            var cells = new List<DivinityBoardCell>();
            foreach (int[] cell in dto.ShapeCells)
            {
                if (cell.Length != 2)
                {
                    throw new InvalidDataException($"传奇神格石板 {dto.Name} 的形状格子必须为 [row, col]。");
                }

                cells.Add(new DivinityBoardCell(cell[0], cell[1]));
            }

            var shape = new DivinitySlateShape(dto.Id, dto.ShapeName ?? "传奇形状", cells);
            var effects = dto.Effects ?? new List<string>();
            legendaries.Add(new DivinityLegendarySlateDefinition(
                dto.Id,
                dto.Slug ?? string.Empty,
                dto.Name,
                dto.ShapeName ?? string.Empty,
                shape,
                dto.Icon ?? string.Empty,
                dto.IconUrl ?? string.Empty,
                dto.Cap,
                effects,
                dto.Flavor ?? string.Empty,
                dto.SourceUrl ?? string.Empty,
                dto.ItemId ?? string.Empty,
                dto.DropLevel,
                dto.Rarity ?? string.Empty,
                dto.DropSource ?? string.Empty));
        }

        var rules = BuildRules(payload.Rules);
        NetherDto? nether = payload.NetherKing;
        var netherTypes = new List<DivinityNetherKingTypeSummary>();
        if (nether?.Types is not null)
        {
            foreach (NetherTypeDto dto in nether.Types)
            {
                netherTypes.Add(new DivinityNetherKingTypeSummary(
                    dto.Id ?? string.Empty,
                    dto.Name ?? string.Empty,
                    dto.ShortName ?? string.Empty,
                    dto.Icon ?? string.Empty,
                    dto.Description ?? string.Empty,
                    dto.SourceUrl ?? string.Empty));
            }
        }

        if (regularTalents.Count != 957)
        {
            throw new InvalidDataException($"非传奇天赋应为 957 条，实际 {regularTalents.Count}。");
        }

        if (coreTalents.Count != 163)
        {
            throw new InvalidDataException($"核心天赋应为 163 条，实际 {coreTalents.Count}。");
        }

        if (legendaries.Count != 7)
        {
            throw new InvalidDataException($"传奇神格石板应为 7 件，实际 {legendaries.Count}。");
        }

        return new DivinitySlateDatabase(
            payload.Source ?? string.Empty,
            payload.FetchedAt ?? string.Empty,
            payload.Note ?? string.Empty,
            rules,
            shapes,
            types,
            regularTalents,
            extraTalents,
            coreTalents,
            legendaries,
            netherTypes,
            nether?.AffixCount ?? 0,
            nether?.MaxEquipped ?? 1,
            nether?.SlotCount ?? 3);
    }

    private static DivinitySlateTalentDefinition BuildTalent(TalentDto dto, DivinitySlateTalentKind kind)
    {
        if (string.IsNullOrWhiteSpace(dto.Id) || string.IsNullOrWhiteSpace(dto.Text))
        {
            throw new InvalidDataException("神格石板天赋缺少 id 或效果文本。");
        }

        string name = !string.IsNullOrWhiteSpace(dto.Name) ? dto.Name : kind.DisplayName();
        string boardName = dto.BoardName ?? string.Empty;
        string groupName = dto.GroupName ?? (kind == DivinitySlateTalentKind.Core ? boardName : string.Empty);
        return new DivinitySlateTalentDefinition(
            dto.Id,
            dto.SourceId ?? string.Empty,
            name,
            kind,
            dto.Text,
            dto.Cap,
            dto.CoreLevel,
            dto.BoardId ?? string.Empty,
            boardName,
            dto.GodId ?? string.Empty,
            dto.GodName ?? string.Empty,
            groupName,
            dto.GroupSlug ?? string.Empty,
            dto.CategoryId ?? string.Empty,
            dto.CategoryName ?? string.Empty,
            dto.IsExtra,
            dto.SourceUrl ?? string.Empty,
            dto.IconUrl ?? string.Empty);
    }

    private static DivinitySlateRules BuildRules(RulesDto? dto)
    {
        dto ??= new RulesDto();
        return new DivinitySlateRules(
            dto.Overview ?? string.Empty,
            dto.DropRules ?? new List<string>(),
            dto.ImprintRules ?? new List<string>(),
            dto.BoardConcept ?? string.Empty,
            dto.NonLegendary?.ShapeAdjustNote ?? string.Empty,
            dto.NonLegendary?.CategoryNote ?? string.Empty,
            dto.NonLegendary?.CapNote ?? string.Empty,
            dto.Legendary?.CoreTalentRule ?? string.Empty,
            dto.Legendary?.CapNote ?? string.Empty,
            dto.NetherKing?.Concept ?? string.Empty,
            dto.NonLegendary?.CellCount > 0 ? dto.NonLegendary.CellCount : 4,
            dto.NonLegendary?.ShapeCount > 0 ? dto.NonLegendary.ShapeCount : 6,
            dto.NonLegendary?.CategoryCount > 0 ? dto.NonLegendary.CategoryCount : 6,
            dto.NonLegendary?.MaxTalentAffixes > 0 ? dto.NonLegendary.MaxTalentAffixes : 5,
            dto.NonLegendary?.MaxLegendaryMediumTalents > 0 ? dto.NonLegendary.MaxLegendaryMediumTalents : 5);
    }

    private static DivinitySlateDatabase LoadEmbedded()
    {
        Assembly assembly = typeof(DivinitySlateDatabase).Assembly;
        using Stream? stream = assembly.GetManifestResourceStream(EmbeddedResourceName);
        if (stream is null)
        {
            throw new InvalidOperationException($"缺少内嵌资源：{EmbeddedResourceName}");
        }

        using var reader = new StreamReader(stream);
        return FromJson(reader.ReadToEnd());
    }

    // ==================== JSON DTO ====================

    private sealed class PayloadDto
    {
        public string? Source { get; set; }
        public string? FetchedAt { get; set; }
        public string? Note { get; set; }
        public RulesDto? Rules { get; set; }
        public List<ShapeDto>? Shapes { get; set; }
        public List<TypeDto>? NonLegendaryTypes { get; set; }
        public List<TalentDto>? NonLegendaryTalents { get; set; }
        public List<TalentDto>? ExtraTalents { get; set; }
        public List<TalentDto>? CoreTalents { get; set; }
        public List<LegendaryDto>? LegendarySlates { get; set; }
        public NetherDto? NetherKing { get; set; }
    }

    private sealed class RulesDto
    {
        public string? Overview { get; set; }
        public List<string>? DropRules { get; set; }
        public List<string>? ImprintRules { get; set; }
        public string? BoardConcept { get; set; }
        public NonLegendaryRulesDto? NonLegendary { get; set; }
        public LegendaryRulesDto? Legendary { get; set; }
        public NetherRulesDto? NetherKing { get; set; }
    }

    private sealed class NonLegendaryRulesDto
    {
        public int CellCount { get; set; }
        public int ShapeCount { get; set; }
        public int CategoryCount { get; set; }
        public int MaxTalentAffixes { get; set; }
        public int MaxLegendaryMediumTalents { get; set; }
        public string? ShapeAdjustNote { get; set; }
        public string? CategoryNote { get; set; }
        public string? CapNote { get; set; }
    }

    private sealed class LegendaryRulesDto
    {
        public string? CoreTalentRule { get; set; }
        public string? CapNote { get; set; }
    }

    private sealed class NetherRulesDto
    {
        public string? Concept { get; set; }
    }

    private sealed class ShapeDto
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public List<int[]>? Cells { get; set; }
    }

    private sealed class TypeDto
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? GodId { get; set; }
        public string? GodName { get; set; }
        public string? Attribute { get; set; }
        public string? IconSlug { get; set; }
        public string? Slug { get; set; }
        public string? Icon { get; set; }
        public string? SourceUrl { get; set; }
        public List<ShapeOptionDto>? Shapes { get; set; }
        public TalentCountsDto? TalentCounts { get; set; }
    }

    private sealed class ShapeOptionDto
    {
        public string? ShapeId { get; set; }
        public string? ItemId { get; set; }
        public string? Icon { get; set; }
    }

    private sealed class TalentCountsDto
    {
        public int Small { get; set; }
        public int Medium { get; set; }
        public int Legendary { get; set; }
    }

    private sealed class TalentDto
    {
        public string? Id { get; set; }
        public string? SourceId { get; set; }
        public string? Name { get; set; }
        public string? Kind { get; set; }
        public string? KindKey { get; set; }
        public string? Text { get; set; }
        public int? Cap { get; set; }
        public int? CoreLevel { get; set; }
        public string? BoardId { get; set; }
        public string? BoardName { get; set; }
        public string? GodId { get; set; }
        public string? GodName { get; set; }
        public string? GroupName { get; set; }
        public string? GroupSlug { get; set; }
        public string? CategoryId { get; set; }
        public string? CategoryName { get; set; }
        public bool IsExtra { get; set; }
        public string? SourceUrl { get; set; }
        public string? IconUrl { get; set; }
    }

    private sealed class LegendaryDto
    {
        public string? Id { get; set; }
        public string? Slug { get; set; }
        public string? Name { get; set; }
        public List<int[]>? ShapeCells { get; set; }
        public string? ShapeName { get; set; }
        public string? Icon { get; set; }
        public string? IconUrl { get; set; }
        public int? Cap { get; set; }
        public List<string>? Effects { get; set; }
        public string? Flavor { get; set; }
        public string? SourceUrl { get; set; }
        public string? ItemId { get; set; }
        public int? DropLevel { get; set; }
        public string? Rarity { get; set; }
        public string? DropSource { get; set; }
    }

    private sealed class NetherDto
    {
        public int TypeCount { get; set; }
        public int AffixCount { get; set; }
        public int MaxEquipped { get; set; }
        public int SlotCount { get; set; }
        public string? Note { get; set; }
        public List<NetherTypeDto>? Types { get; set; }
    }

    private sealed class NetherTypeDto
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? ShortName { get; set; }
        public string? Icon { get; set; }
        public string? Description { get; set; }
        public string? SourceUrl { get; set; }
    }
}
