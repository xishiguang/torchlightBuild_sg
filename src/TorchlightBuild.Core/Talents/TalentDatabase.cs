using System.Reflection;
using System.Text.Json;

namespace TorchlightBuild.Core.Talents;

/// <summary>
/// 天赋板数据库：读取内嵌资源 <c>Data/talents.json</c>（由 <c>tools/fetch_tlidb_talents.py</c> 生成）。
/// 只读；提供全部天赋板、6 块「……之神」基础板、24 块进阶板，以及按槽位查询可选天赋板（规则见 <see cref="TalentRules"/>）。
/// </summary>
public sealed class TalentDatabase
{
    private const string EmbeddedResourceName = "TorchlightBuild.Core.Data.talents.json";

    private static readonly Lazy<TalentDatabase> LazyDefault = new(LoadEmbedded, isThreadSafe: true);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly Dictionary<string, TalentBoard> _byId;
    private readonly List<TalentBoard> _gods;
    private readonly List<TalentBoard> _advanced;

    private TalentDatabase(IReadOnlyList<TalentBoard> boards, string source, string fetchedAt, string note)
    {
        Boards = boards;
        Source = source;
        FetchedAt = fetchedAt;
        Note = note;
        _byId = new Dictionary<string, TalentBoard>(StringComparer.Ordinal);
        foreach (TalentBoard board in boards)
        {
            if (!_byId.TryAdd(board.Id, board))
            {
                throw new ArgumentException($"天赋板 id 重复：{board.Id}", nameof(boards));
            }
        }

        _gods = boards.Where(b => b.IsGod).ToList();
        _advanced = boards.Where(b => b.IsAdvanced).ToList();

        foreach (TalentBoard god in _gods)
        {
            if (!_byId.ContainsKey(god.GodId))
            {
                throw new ArgumentException($"「……之神」{god.Name} 的 GodId 未指向自身：{god.GodId}");
            }
        }

        foreach (TalentBoard board in _advanced)
        {
            if (!_byId.TryGetValue(board.GodId, out TalentBoard? god) || !god.IsGod)
            {
                throw new ArgumentException($"进阶天赋板 {board.Name} 的所属之神不存在：{board.GodId}");
            }
        }

        Affixes = TalentAffixLibrary.FromBoards(boards);
    }

    /// <summary>默认数据库（加载程序集内嵌的 talents.json，只加载一次）。</summary>
    public static TalentDatabase Default => LazyDefault.Value;

    /// <summary>全部天赋板（tlidb 顺序：6 块「……之神」在前，随后 24 块进阶板按所属之神分组）。</summary>
    public IReadOnlyList<TalentBoard> Boards { get; }

    /// <summary>天赋词缀库：30 块天赋板全部天赋点（天赋树节点 882 + 核心天赋 132）的效果词缀（见 <see cref="TalentAffixLibrary"/>）。</summary>
    public TalentAffixLibrary Affixes { get; }

    /// <summary>6 块「……之神」基础天赋板（1 号槽位可选）。</summary>
    public IReadOnlyList<TalentBoard> Gods => _gods;

    /// <summary>24 块进阶天赋板（2 ~ 4 号槽位可选；不含新神与冥王）。</summary>
    public IReadOnlyList<TalentBoard> AdvancedBoards => _advanced;

    /// <summary>数据来源地址。</summary>
    public string Source { get; }

    /// <summary>抓取日期（yyyy-MM-dd）。</summary>
    public string FetchedAt { get; }

    /// <summary>数据说明。</summary>
    public string Note { get; }

    public int Count => Boards.Count;

    public TalentBoard? Find(string id) => id is not null && _byId.TryGetValue(id, out TalentBoard? board) ? board : null;

    /// <summary>某块「……之神」对应的 4 块进阶天赋板（按 tlidb 顺序）。</summary>
    public IReadOnlyList<TalentBoard> ChildrenOf(string godId)
    {
        if (!_byId.TryGetValue(godId, out TalentBoard? god) || !god.IsGod)
        {
            return Array.Empty<TalentBoard>();
        }

        return god.Children
            .Select(Find)
            .Where(b => b is not null)
            .Select(b => b!)
            .ToList();
    }

    /// <summary>
    /// 某个天赋板槽位可选的天赋板池（槽位编号 1 ~ 4）：
    /// 1 号槽位只能从 6 块「……之神」基础板中选择；2 ~ 4 号槽位从 24 块进阶板中选择。
    /// </summary>
    public IReadOnlyList<TalentBoard> BoardsForSlot(int slotNumber)
    {
        if (!TalentRules.IsValidSlot(slotNumber))
        {
            throw new ArgumentOutOfRangeException(nameof(slotNumber), slotNumber, $"天赋板槽位编号必须为 1 ~ {TalentRules.SlotCount}。");
        }

        return TalentRules.IsGodSlot(slotNumber) ? Gods : AdvancedBoards;
    }

    /// <summary>从 JSON 文本构造数据库（便于测试与后续支持外部导入）。</summary>
    public static TalentDatabase FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        PayloadDto? payload = JsonSerializer.Deserialize<PayloadDto>(json, JsonOptions);
        if (payload?.Boards is null)
        {
            throw new InvalidDataException("天赋板数据格式不正确：缺少 boards 数组。");
        }

        var boards = new List<TalentBoard>(payload.Boards.Count);
        foreach (BoardDto dto in payload.Boards)
        {
            boards.Add(new TalentBoard(
                dto.Id,
                dto.Name,
                dto.IsGod,
                dto.GodId,
                dto.GodName,
                dto.Theme,
                dto.Relation,
                dto.Summary,
                dto.PrimaryAttribute,
                dto.Tags ?? new List<string>(),
                dto.Flavor,
                dto.Avatar,
                ParseTree(dto),
                dto.Children));
        }

        return new TalentDatabase(boards, payload.Source ?? string.Empty, payload.FetchedAt ?? string.Empty, payload.Note ?? string.Empty);
    }

    /// <summary>解析一块天赋板的 tree 字段（节点 / 连线 / 核心天赋）。</summary>
    private static TalentTree ParseTree(BoardDto dto)
    {
        if (dto.Tree?.Nodes is null || dto.Tree.Nodes.Count == 0)
        {
            throw new InvalidDataException($"天赋板 {dto.Id} 缺少 tree.nodes 数据。");
        }

        var nodes = new List<TalentTreeNode>(dto.Tree.Nodes.Count);
        foreach (TreeNodeDto n in dto.Tree.Nodes)
        {
            if (string.IsNullOrWhiteSpace(n.Id))
            {
                throw new InvalidDataException($"天赋板 {dto.Id} 存在缺少 id 的节点。");
            }

            nodes.Add(new TalentTreeNode(
                n.Id,
                n.Name ?? string.Empty,
                TalentTreeRules.ParseKind(n.Kind),
                n.MaxPoints,
                n.Column,
                n.Row,
                n.RequiredPoints,
                n.Icon ?? string.Empty,
                n.Description ?? string.Empty,
                n.PrerequisiteId));
        }

        // JSON 中的连线是无序节点 id 对：按列号定向为「左列前置 → 右列升级」
        var byId = nodes.ToDictionary(n => n.Id, StringComparer.Ordinal);
        var edges = new List<TalentTreeEdge>();
        foreach (List<string>? pair in dto.Tree.Edges ?? new List<List<string>>())
        {
            if (pair is null || pair.Count != 2)
            {
                throw new InvalidDataException($"天赋板 {dto.Id} 的连线格式不正确（应为两个节点 id）。");
            }

            if (!byId.TryGetValue(pair[0], out TalentTreeNode? a) || !byId.TryGetValue(pair[1], out TalentTreeNode? b))
            {
                throw new InvalidDataException($"天赋板 {dto.Id} 的连线引用了不存在的节点：{pair[0]} - {pair[1]}");
            }

            if (a.Column == b.Column)
            {
                throw new InvalidDataException($"天赋板 {dto.Id} 的连线连接了同一列节点：{a.Id} - {b.Id}");
            }

            edges.Add(a.Column < b.Column ? new TalentTreeEdge(a.Id, b.Id) : new TalentTreeEdge(b.Id, a.Id));
        }

        var cores = new List<TalentCoreNode>();
        foreach (CoreTalentDto c in dto.Tree.CoreTalents ?? new List<CoreTalentDto>())
        {
            cores.Add(new TalentCoreNode(
                c.Id ?? string.Empty,
                c.Name ?? string.Empty,
                c.RequiredPoints,
                c.Order,
                c.Icon ?? string.Empty,
                c.Description ?? string.Empty));
        }

        return new TalentTree(nodes, edges, cores);
    }

    /// <summary>加载程序集内嵌的 talents.json。</summary>
    public static TalentDatabase LoadEmbedded()
    {
        Assembly assembly = typeof(TalentDatabase).Assembly;
        using Stream? stream = assembly.GetManifestResourceStream(EmbeddedResourceName);
        if (stream is null)
        {
            throw new InvalidDataException(
                $"找不到内嵌资源 {EmbeddedResourceName}；请确认 TorchlightBuild.Core.csproj 已把 Data/talents.json 标记为 EmbeddedResource。");
        }

        using var reader = new StreamReader(stream);
        return FromJson(reader.ReadToEnd());
    }

    // ---------- JSON DTO（字段与 talents.json 的 camelCase 对应） ----------

    private sealed class PayloadDto
    {
        public string? Source { get; set; }

        public string? FetchedAt { get; set; }

        public string? Note { get; set; }

        public List<BoardDto>? Boards { get; set; }
    }

    private sealed class BoardDto
    {
        public string Id { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public bool IsGod { get; set; }

        public string GodId { get; set; } = string.Empty;

        public string GodName { get; set; } = string.Empty;

        public string Theme { get; set; } = string.Empty;

        public string Relation { get; set; } = string.Empty;

        public string Summary { get; set; } = string.Empty;

        public string PrimaryAttribute { get; set; } = string.Empty;

        public List<string>? Tags { get; set; }

        public string Flavor { get; set; } = string.Empty;

        public string Avatar { get; set; } = string.Empty;

        public TreeDto? Tree { get; set; }

        public List<string>? Children { get; set; }
    }

    private sealed class TreeDto
    {
        public List<CoreTalentDto>? CoreTalents { get; set; }

        public List<TreeNodeDto>? Nodes { get; set; }

        /// <summary>连线列表：每项为 [节点 id, 节点 id]（顺序无关，解析时按列号定向）。</summary>
        public List<List<string>>? Edges { get; set; }
    }

    private sealed class TreeNodeDto
    {
        public string? Id { get; set; }

        public string? Name { get; set; }

        public string? Kind { get; set; }

        public int MaxPoints { get; set; }

        public int Column { get; set; }

        public int Row { get; set; }

        public int RequiredPoints { get; set; }

        public string? Icon { get; set; }

        public string? Description { get; set; }

        public string? PrerequisiteId { get; set; }
    }

    private sealed class CoreTalentDto
    {
        public string? Id { get; set; }

        public string? Name { get; set; }

        public int RequiredPoints { get; set; }

        public int Order { get; set; }

        public string? Icon { get; set; }

        public string? Description { get; set; }
    }
}
