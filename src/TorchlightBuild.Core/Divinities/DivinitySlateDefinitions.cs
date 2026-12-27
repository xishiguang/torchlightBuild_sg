using System.Collections.ObjectModel;

namespace TorchlightBuild.Core.Divinities;

/// <summary>
/// 一条神格石板天赋：非传奇神格石板的小型 / 中型 / 传奇中型词缀，或传奇神格石板「神之谱系」可用的核心天赋。
/// </summary>
public sealed class DivinitySlateTalentDefinition
{
    public DivinitySlateTalentDefinition(
        string id,
        string sourceId,
        string name,
        DivinitySlateTalentKind kind,
        string text,
        int? cap,
        int? coreLevel,
        string boardId,
        string boardName,
        string godId,
        string godName,
        string groupName,
        string groupSlug,
        string categoryId,
        string categoryName,
        bool isExtra,
        string sourceUrl,
        string iconUrl)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("神格石板天赋 id 不能为空。", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException($"神格石板天赋 {id} 缺少名称。", nameof(name));
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException($"神格石板天赋 {id} 缺少效果文本。", nameof(text));
        }

        if (cap is < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(cap), cap, "神格生效上限必须为正整数或 null。");
        }

        if (coreLevel is not null and not (1 or 2))
        {
            throw new ArgumentOutOfRangeException(nameof(coreLevel), coreLevel, "核心天赋层级只能是 1、2 或 null。");
        }

        Id = id;
        SourceId = sourceId ?? string.Empty;
        Name = name;
        Kind = kind;
        Text = text;
        Lines = new ReadOnlyCollection<string>(
            text.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0).ToList());
        Cap = cap;
        CoreLevel = coreLevel;
        BoardId = boardId ?? string.Empty;
        BoardName = boardName ?? string.Empty;
        GodId = godId ?? string.Empty;
        GodName = godName ?? string.Empty;
        GroupName = groupName ?? string.Empty;
        GroupSlug = groupSlug ?? string.Empty;
        CategoryId = categoryId ?? string.Empty;
        CategoryName = categoryName ?? string.Empty;
        IsExtra = isExtra;
        SourceUrl = sourceUrl ?? string.Empty;
        IconUrl = iconUrl ?? string.Empty;
    }

    public string Id { get; }

    public string SourceId { get; }

    public string Name { get; }

    /// <summary>天赋分类：小型 / 中型 / 传奇中型 / 核心天赋。</summary>
    public DivinitySlateTalentKind Kind { get; }

    public string KindName => Kind.DisplayName();

    public string KindShortName => Kind.ShortName();

    /// <summary>效果文本（多行用 <c>\n</c> 连接，已去除「神格生效上限」标记）。</summary>
    public string Text { get; }

    public IReadOnlyList<string> Lines { get; }

    /// <summary>神格生效上限（null 表示编年史未标注上限）。</summary>
    public int? Cap { get; }

    /// <summary>核心天赋层级：1 = 一级核心天赋，2 = 二级核心天赋，null = 编年史未标注。</summary>
    public int? CoreLevel { get; }

    public bool HasCap => Cap is not null;

    public string CapText => Cap is null ? "无上限标注" : $"神格生效上限：{Cap}";

    public string BoardId { get; }

    public string BoardName { get; }

    public string GodId { get; }

    public string GodName { get; }

    /// <summary>核心天赋的来源职业 / 神分组名；普通天赋为空。</summary>
    public string GroupName { get; }

    public string GroupSlug { get; }

    /// <summary>所属六神类别 id（hunting / deception / knowledge / war / machines / might / new-god / other）。</summary>
    public string CategoryId { get; }

    public string CategoryName { get; }

    /// <summary>是否为编年史中额外的新神中型天赋（不归入六类标准石板）。</summary>
    public bool IsExtra { get; }

    public bool IsCore => Kind == DivinitySlateTalentKind.Core;

    public string SourceUrl { get; }

    public string IconUrl { get; }

    public override string ToString() => $"{KindName}：{Text}";
}

/// <summary>非传奇神格石板的一种四格形状底材（类型 × 形状 → 道具 id 与图标）。</summary>
public sealed class DivinitySlateBaseShape
{
    public DivinitySlateBaseShape(string shapeId, string itemId, string icon)
    {
        if (string.IsNullOrWhiteSpace(shapeId))
        {
            throw new ArgumentException("石板底材缺少形状 id。", nameof(shapeId));
        }

        ShapeId = shapeId;
        ItemId = itemId ?? string.Empty;
        Icon = icon ?? string.Empty;
    }

    public string ShapeId { get; }

    public string ItemId { get; }

    /// <summary>程序包内的图标文件名（Assets/DivinitySlates 下）。</summary>
    public string Icon { get; }

    public override string ToString() => $"{ShapeId}（{ItemId}）";
}

/// <summary>一种非传奇神格石板（六神之一）：属性、6 种形状与对应天赋池统计。</summary>
public sealed class DivinitySlateTypeDefinition
{
    public DivinitySlateTypeDefinition(
        string id,
        string name,
        string godId,
        string godName,
        string attribute,
        string iconSlug,
        string slug,
        string icon,
        string sourceUrl,
        IReadOnlyList<DivinitySlateBaseShape> shapes,
        int smallCount,
        int mediumCount,
        int legendaryMediumCount)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("非传奇神格石板类型 id 不能为空。", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException($"非传奇神格石板类型 {id} 缺少名称。", nameof(name));
        }

        ArgumentNullException.ThrowIfNull(shapes);
        if (shapes.Count != 6)
        {
            throw new ArgumentException($"非传奇神格石板类型 {id} 应有 6 种形状，实际 {shapes.Count}。", nameof(shapes));
        }

        Id = id;
        Name = name;
        GodId = godId ?? string.Empty;
        GodName = godName ?? string.Empty;
        Attribute = attribute ?? string.Empty;
        IconSlug = iconSlug ?? string.Empty;
        Slug = slug ?? string.Empty;
        Icon = icon ?? string.Empty;
        SourceUrl = sourceUrl ?? string.Empty;
        Shapes = new ReadOnlyCollection<DivinitySlateBaseShape>(shapes.ToList());
        SmallTalentCount = smallCount;
        MediumTalentCount = mediumCount;
        LegendaryMediumTalentCount = legendaryMediumCount;
    }

    public string Id { get; }

    /// <summary>如「狩猎之神的神格」。</summary>
    public string Name { get; }

    public string GodId { get; }

    public string GodName { get; }

    public string Attribute { get; }

    public string IconSlug { get; }

    public string Slug { get; }

    public string Icon { get; }

    public string SourceUrl { get; }

    public IReadOnlyList<DivinitySlateBaseShape> Shapes { get; }

    public int SmallTalentCount { get; }

    public int MediumTalentCount { get; }

    public int LegendaryMediumTalentCount { get; }

    public int TalentCount => SmallTalentCount + MediumTalentCount + LegendaryMediumTalentCount;

    public override string ToString() => Name;
}

/// <summary>传奇神格石板：固定效果、各自形状与「该神格石板生效上限」。</summary>
public sealed class DivinityLegendarySlateDefinition
{
    public DivinityLegendarySlateDefinition(
        string id,
        string slug,
        string name,
        string shapeName,
        DivinitySlateShape shape,
        string icon,
        string iconUrl,
        int? effectCap,
        IReadOnlyList<string> effects,
        string flavor,
        string sourceUrl,
        string itemId,
        int? dropLevel,
        string rarity,
        string dropSource)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("传奇神格石板 id 不能为空。", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException($"传奇神格石板 {id} 缺少名称。", nameof(name));
        }

        ArgumentNullException.ThrowIfNull(shape);
        ArgumentNullException.ThrowIfNull(effects);
        if (effects.Count == 0)
        {
            throw new ArgumentException($"传奇神格石板 {name} 缺少效果。", nameof(effects));
        }

        if (effectCap is < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(effectCap), effectCap, "传奇神格石板生效上限必须为正整数或 null。");
        }

        Id = id;
        Slug = slug ?? string.Empty;
        Name = name;
        ShapeName = shapeName ?? string.Empty;
        Shape = shape;
        Icon = icon ?? string.Empty;
        IconUrl = iconUrl ?? string.Empty;
        EffectCap = effectCap;
        Effects = new ReadOnlyCollection<string>(effects.Select(e => e.Trim()).Where(e => e.Length > 0).ToList());
        Flavor = flavor ?? string.Empty;
        SourceUrl = sourceUrl ?? string.Empty;
        ItemId = itemId ?? string.Empty;
        DropLevel = dropLevel;
        Rarity = rarity ?? string.Empty;
        DropSource = dropSource ?? string.Empty;
    }

    public string Id { get; }

    public string Slug { get; }

    public string Name { get; }

    public string ShapeName { get; }

    public DivinitySlateShape Shape { get; }

    public string Icon { get; }

    public string IconUrl { get; }

    /// <summary>该神格石板生效上限；null 表示详情页未标注。</summary>
    public int? EffectCap { get; }

    public bool HasEffectCap => EffectCap is not null;

    public string EffectCapText => EffectCap is null ? "未标注上限" : $"该神格石板生效上限：{EffectCap}";

    public IReadOnlyList<string> Effects { get; }

    public string EffectText => string.Join("\n", Effects);

    public string Flavor { get; }

    public string SourceUrl { get; }

    public string ItemId { get; }

    public int? DropLevel { get; }

    public string Rarity { get; }

    public string DropSource { get; }

    public override string ToString() => Name;
}

/// <summary>神格石板基础概述、掉落与烙印规则（来自 tlidb Divinity_Slate）。</summary>
public sealed class DivinitySlateRules
{
    public DivinitySlateRules(
        string overview,
        IReadOnlyList<string> dropRules,
        IReadOnlyList<string> imprintRules,
        string boardConcept,
        string shapeNote,
        string categoryNote,
        string capNote,
        string coreTalentRule,
        string legendaryCapNote,
        string netherConcept,
        int nonLegendaryCellCount,
        int nonLegendaryShapeCount,
        int nonLegendaryCategoryCount,
        int nonLegendaryMaxTalentAffixes,
        int nonLegendaryMaxLegendaryMediumTalents)
    {
        Overview = overview ?? string.Empty;
        DropRules = new ReadOnlyCollection<string>((dropRules ?? Array.Empty<string>()).ToList());
        ImprintRules = new ReadOnlyCollection<string>((imprintRules ?? Array.Empty<string>()).ToList());
        BoardConcept = boardConcept ?? string.Empty;
        ShapeNote = shapeNote ?? string.Empty;
        CategoryNote = categoryNote ?? string.Empty;
        CapNote = capNote ?? string.Empty;
        CoreTalentRule = coreTalentRule ?? string.Empty;
        LegendaryCapNote = legendaryCapNote ?? string.Empty;
        NetherConcept = netherConcept ?? string.Empty;
        NonLegendaryCellCount = nonLegendaryCellCount;
        NonLegendaryShapeCount = nonLegendaryShapeCount;
        NonLegendaryCategoryCount = nonLegendaryCategoryCount;
        NonLegendaryMaxTalentAffixes = nonLegendaryMaxTalentAffixes;
        NonLegendaryMaxLegendaryMediumTalents = nonLegendaryMaxLegendaryMediumTalents;
    }

    public string Overview { get; }

    public IReadOnlyList<string> DropRules { get; }

    public IReadOnlyList<string> ImprintRules { get; }

    public string BoardConcept { get; }

    public string ShapeNote { get; }

    public string CategoryNote { get; }

    public string CapNote { get; }

    public string CoreTalentRule { get; }

    public string LegendaryCapNote { get; }

    public string NetherConcept { get; }

    public int NonLegendaryCellCount { get; }

    public int NonLegendaryShapeCount { get; }

    public int NonLegendaryCategoryCount { get; }

    public int NonLegendaryMaxTalentAffixes { get; }

    public int NonLegendaryMaxLegendaryMediumTalents { get; }
}

/// <summary>冥王神格石板分类摘要（完整数据仍由 <see cref="NetherKingDivinityDatabase"/> 提供）。</summary>
public sealed class DivinityNetherKingTypeSummary
{
    public DivinityNetherKingTypeSummary(string id, string name, string shortName, string icon, string description, string sourceUrl)
    {
        Id = id ?? string.Empty;
        Name = name ?? string.Empty;
        ShortName = shortName ?? string.Empty;
        Icon = icon ?? string.Empty;
        Description = description ?? string.Empty;
        SourceUrl = sourceUrl ?? string.Empty;
    }

    public string Id { get; }

    public string Name { get; }

    public string ShortName { get; }

    public string Icon { get; }

    public string Description { get; }

    public string SourceUrl { get; }
}

/// <summary>摆放到棋盘上的一个神格石板请求（形状为旋转后的形状）。</summary>
public sealed class DivinitySlatePlacementRequest
{
    public DivinitySlateKind Kind { get; init; }

    public string SlateId { get; init; } = string.Empty;

    public string DisplayName { get; init; } = string.Empty;

    public string Icon { get; init; } = string.Empty;

    public DivinitySlateShape Shape { get; init; } = null!;

    public IReadOnlyList<string> EffectLines { get; init; } = Array.Empty<string>();

    public int? EffectCap { get; init; }

    public string CategoryId { get; init; } = string.Empty;
}

/// <summary>已经摆放在棋盘上的神格石板（绝对格子坐标）。</summary>
public sealed class DivinityPlacedSlate
{
    internal DivinityPlacedSlate(
        string instanceId,
        DivinitySlatePlacementRequest request,
        int anchorRow,
        int anchorColumn,
        IReadOnlyList<DivinityBoardCell> cells)
    {
        InstanceId = instanceId;
        Kind = request.Kind;
        SlateId = request.SlateId;
        DisplayName = request.DisplayName;
        Icon = request.Icon;
        Shape = request.Shape;
        AnchorRow = anchorRow;
        AnchorColumn = anchorColumn;
        Cells = new ReadOnlyCollection<DivinityBoardCell>(cells.ToList());
        EffectLines = new ReadOnlyCollection<string>(request.EffectLines.ToList());
        EffectCap = request.EffectCap;
        CategoryId = request.CategoryId;
    }

    public string InstanceId { get; }

    public DivinitySlateKind Kind { get; }

    public string SlateId { get; }

    public string DisplayName { get; }

    public string Icon { get; }

    public DivinitySlateShape Shape { get; private set; }

    public int AnchorRow { get; private set; }

    public int AnchorColumn { get; private set; }

    public IReadOnlyList<DivinityBoardCell> Cells { get; private set; }

    public IReadOnlyList<string> EffectLines { get; }

    public int? EffectCap { get; }

    public string CategoryId { get; }

    public string ShapeName => Shape.Name;

    public bool Contains(int row, int column) => Cells.Contains(new DivinityBoardCell(row, column));

    internal void ReplaceShape(DivinitySlateShape shape, int anchorRow, int anchorColumn, IReadOnlyList<DivinityBoardCell> cells)
    {
        Shape = shape;
        AnchorRow = anchorRow;
        AnchorColumn = anchorColumn;
        Cells = new ReadOnlyCollection<DivinityBoardCell>(cells.ToList());
    }
}

/// <summary>
/// 神格石板棋盘状态：24 格布局；放置时校验形状完整落在棋盘内且不与已有石板重叠。
/// 不负责石板获得数量 / 场上同名上限等玩法限制（由上层页面按数据校验）。
/// </summary>
public sealed class DivinitySlateBoard
{
    private readonly List<DivinityPlacedSlate> _placements = new();
    private readonly Dictionary<DivinityBoardCell, DivinityPlacedSlate> _occupied = new();
    private int _nextSequence;

    public IReadOnlyList<DivinityPlacedSlate> Placements => _placements;

    public int PlacementCount => _placements.Count;

    public int UsedCellCount => _occupied.Count;

    public int CellCount => DivinityBoardLayout.Cells.Count;

    public bool IsCellOccupied(int row, int column)
        => _occupied.ContainsKey(new DivinityBoardCell(row, column));

    public DivinityPlacedSlate? GetPlacementAt(int row, int column)
        => _occupied.TryGetValue(new DivinityBoardCell(row, column), out DivinityPlacedSlate? placement) ? placement : null;

    public bool TryPlace(
        DivinitySlatePlacementRequest request,
        int anchorRow,
        int anchorColumn,
        out DivinityPlacedSlate? placement,
        out string? reason)
    {
        ArgumentNullException.ThrowIfNull(request);
        placement = null;
        reason = null;

        if (request.Shape is null)
        {
            reason = "缺少石板形状。";
            return false;
        }

        if (string.IsNullOrWhiteSpace(request.DisplayName))
        {
            reason = "石板缺少名称。";
            return false;
        }

        if (request.Shape.Cells.Any(c => !DivinityBoardLayout.Contains(anchorRow + c.Row, anchorColumn + c.Column)))
        {
            reason = "石板超出棋盘范围。";
            return false;
        }

        var cells = request.Shape.At(anchorRow, anchorColumn);
        DivinityPlacedSlate? overlap = cells.Select(c => GetPlacementAt(c.Row, c.Column)).FirstOrDefault(p => p is not null);
        if (overlap is not null)
        {
            reason = $"目标位置与已放置的「{overlap.DisplayName}」重叠。";
            return false;
        }

        DivinityPlacedSlate created = new($"slate{++_nextSequence}", request, anchorRow, anchorColumn, cells);
        _placements.Add(created);
        foreach (DivinityBoardCell cell in cells)
        {
            _occupied[cell] = created;
        }

        placement = created;
        return true;
    }

    /// <summary>
    /// 检查已有石板能否移动到新的锚点（保持当前形状、实例 id 与词缀）。
    /// 与 <see cref="TryMove"/> 共用同一套越界 / 重叠校验，供拖动预览使用。
    /// </summary>
    public bool CanMove(string instanceId, int anchorRow, int anchorColumn, out string? reason)
    {
        reason = null;
        if (string.IsNullOrWhiteSpace(instanceId))
        {
            reason = "缺少石板。";
            return false;
        }

        DivinityPlacedSlate? target = _placements.FirstOrDefault(p => string.Equals(p.InstanceId, instanceId, StringComparison.Ordinal));
        if (target is null)
        {
            reason = "找不到已放置的石板。";
            return false;
        }

        var newCells = target.Shape.At(anchorRow, anchorColumn);
        if (newCells.Any(c => !DivinityBoardLayout.Contains(c.Row, c.Column)))
        {
            reason = "石板超出棋盘范围。";
            return false;
        }

        DivinityPlacedSlate? conflict = newCells
            .Select(c => GetPlacementAt(c.Row, c.Column))
            .FirstOrDefault(p => p is not null && !ReferenceEquals(p, target));
        if (conflict is not null)
        {
            reason = $"目标位置与已放置的「{conflict.DisplayName}」重叠。";
            return false;
        }

        return true;
    }

    /// <summary>
    /// 把已有石板移动到新的锚点，保留实例 id 与词缀状态；失败时保持原位置不变。
    /// </summary>
    public bool TryMove(string instanceId, int anchorRow, int anchorColumn, out string? reason)
    {
        if (!CanMove(instanceId, anchorRow, anchorColumn, out reason))
        {
            return false;
        }

        DivinityPlacedSlate target = _placements.First(p => string.Equals(p.InstanceId, instanceId, StringComparison.Ordinal));
        return TryReplaceShape(instanceId, target.Shape, anchorRow, anchorColumn, out reason);
    }

    /// <summary>原地更换已放置石板的形状 / 锚点（如调整审判占用的三格），保留实例 id 与词缀状态。</summary>
    public bool TryReplaceShape(
        string instanceId,
        DivinitySlateShape newShape,
        int anchorRow,
        int anchorColumn,
        out string? reason)
    {
        reason = null;
        if (string.IsNullOrWhiteSpace(instanceId) || newShape is null)
        {
            reason = "缺少石板或形状。";
            return false;
        }

        DivinityPlacedSlate? target = _placements.FirstOrDefault(p => string.Equals(p.InstanceId, instanceId, StringComparison.Ordinal));
        if (target is null)
        {
            reason = "找不到已放置的石板。";
            return false;
        }

        var newCells = newShape.At(anchorRow, anchorColumn);
        if (newCells.Any(c => !DivinityBoardLayout.Contains(c.Row, c.Column)))
        {
            reason = "石板超出棋盘范围。";
            return false;
        }

        DivinityPlacedSlate? conflict = newCells
            .Select(c => GetPlacementAt(c.Row, c.Column))
            .FirstOrDefault(p => p is not null && !ReferenceEquals(p, target));
        if (conflict is not null)
        {
            reason = $"目标位置与已放置的「{conflict.DisplayName}」重叠。";
            return false;
        }

        foreach (DivinityBoardCell cell in target.Cells)
        {
            _occupied.Remove(cell);
        }

        target.ReplaceShape(newShape, anchorRow, anchorColumn, newCells);
        foreach (DivinityBoardCell cell in newCells)
        {
            _occupied[cell] = target;
        }

        return true;
    }

    public bool Remove(string instanceId)
    {
        if (string.IsNullOrWhiteSpace(instanceId))
        {
            return false;
        }

        DivinityPlacedSlate? target = _placements.FirstOrDefault(p => string.Equals(p.InstanceId, instanceId, StringComparison.Ordinal));
        if (target is null)
        {
            return false;
        }

        _placements.Remove(target);
        foreach (DivinityBoardCell cell in target.Cells)
        {
            _occupied.Remove(cell);
        }

        return true;
    }

    public bool RemoveAt(int row, int column)
    {
        DivinityPlacedSlate? target = GetPlacementAt(row, column);
        return target is not null && Remove(target.InstanceId);
    }

    public void Clear()
    {
        _placements.Clear();
        _occupied.Clear();
    }
}
