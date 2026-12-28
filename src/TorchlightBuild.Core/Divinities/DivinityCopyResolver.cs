using System.Collections.ObjectModel;

namespace TorchlightBuild.Core.Divinities;

/// <summary>
/// 神格词缀 / 复制方向的统一引用（Core 层输入，供复制结算与后续计算使用）。
/// </summary>
public sealed class DivinityAffixReference
{
    internal DivinityAffixReference(
        string id,
        string text,
        DivinitySlateTalentKind? talentKind,
        NetherKingDivinityAffixKind? netherKind,
        int? cap,
        int? coreLevel,
        DivinityCopyDirection? copyDirection,
        string sourceLabel)
    {
        Id = id;
        Text = text;
        TalentKind = talentKind;
        NetherKind = netherKind;
        Cap = cap;
        CoreLevel = coreLevel;
        CopyDirection = copyDirection;
        SourceLabel = sourceLabel;
    }

    public string Id { get; }

    public string Text { get; }

    public DivinitySlateTalentKind? TalentKind { get; }

    public NetherKingDivinityAffixKind? NetherKind { get; }

    public int? Cap { get; }

    public int? CoreLevel { get; }

    public DivinityCopyDirection? CopyDirection { get; }

    public string SourceLabel { get; }

    public bool IsCore => TalentKind == DivinitySlateTalentKind.Core;

    public bool IsCopyDirection => CopyDirection is not null;

    public bool IsNetherKing => NetherKind is not null;

    public bool IsTalent => !IsCopyDirection;

    public string KindLabel => CopyDirection is not null
        ? "方向"
        : IsNetherKing
            ? NetherKind!.Value.ShortName()
            : IsCore
                ? CoreLevel switch
                {
                    1 => "核心·一级",
                    2 => "核心·二级",
                    _ => "核心",
                }
                : TalentKind switch
                {
                    DivinitySlateTalentKind.Small => "小型",
                    DivinitySlateTalentKind.Medium => "中型",
                    DivinitySlateTalentKind.LegendaryMedium => "传奇中型",
                    _ => "词条",
                };

    public static DivinityAffixReference ForTalent(DivinitySlateTalentDefinition talent)
    {
        ArgumentNullException.ThrowIfNull(talent);
        return new DivinityAffixReference(
            talent.Id,
            talent.Text,
            talent.Kind,
            null,
            talent.Cap,
            talent.CoreLevel,
            null,
            !string.IsNullOrWhiteSpace(talent.BoardName) ? talent.BoardName : talent.CategoryName);
    }

    public static DivinityAffixReference ForNether(NetherKingDivinityAffixDefinition affix)
    {
        ArgumentNullException.ThrowIfNull(affix);
        return new DivinityAffixReference(affix.Id, affix.Text, null, affix.Kind, affix.Cap, null, null, "冥王天赋点");
    }

    public static DivinityAffixReference ForDirection(
        DivinityCopyDirection direction,
        string sourceLabel = "星星蛾火",
        string? text = null)
        => new(
            direction.ChoiceId(),
            text ?? direction.EffectText(),
            null,
            null,
            null,
            null,
            direction,
            sourceLabel);
}

/// <summary>一条已装备词条 / 复制结果。</summary>
public sealed class DivinityAffixEffect
{
    public DivinityAffixEffect(
        DivinityAffixReference reference,
        bool isCopied,
        bool isEffective,
        string? sourcePlacementName = null,
        string? ineffectiveReason = null)
    {
        Reference = reference;
        IsCopied = isCopied;
        IsEffective = isEffective;
        SourcePlacementName = sourcePlacementName;
        IneffectiveReason = ineffectiveReason;
    }

    public DivinityAffixReference Reference { get; }

    public bool IsCopied { get; }

    public bool IsEffective { get; }

    public string? SourcePlacementName { get; }

    public string? IneffectiveReason { get; }
}

/// <summary>一块已放置石板的词条与复制结算结果。</summary>
public sealed class DivinitySlateAffixResolution
{
    public DivinitySlateAffixResolution(
        DivinityPlacedSlate placement,
        IReadOnlyList<DivinityAffixEffect> manual,
        IReadOnlyList<DivinityAffixEffect> copied,
        DivinityCopyDirection? copyDirection)
    {
        Placement = placement;
        Manual = manual;
        Copied = copied;
        CopyDirection = copyDirection;
    }

    public DivinityPlacedSlate Placement { get; }

    /// <summary>手动选择的词缀（方向槽不在此列表；用 <see cref="CopyDirection"/> 表示）。</summary>
    public IReadOnlyList<DivinityAffixEffect> Manual { get; }

    /// <summary>由星星蛾火 / 蛾火燎原等复制得到的词条（含复制成功但因生效上限无效的条目）。</summary>
    public IReadOnlyList<DivinityAffixEffect> Copied { get; }

    public DivinityCopyDirection? CopyDirection { get; }
}

/// <summary>棋盘全部石板的词条与复制结算结果。</summary>
public sealed class DivinityBoardAffixResolution
{
    public DivinityBoardAffixResolution(IReadOnlyList<DivinitySlateAffixResolution> slates)
    {
        Slates = slates;
    }

    public IReadOnlyList<DivinitySlateAffixResolution> Slates { get; }
}

/// <summary>
/// 复制类传奇石板的结算：
/// 星星蛾火按选中的四方向之一复制相邻石板最后一条天赋；蛾火燎原复制全部相邻石板最后一条天赋；
/// 寰空神隙按选中的左 / 右方向复制该侧相邻石板的中型 / 传奇中型 / 至臻冥王；众星归所复制相邻石板的中型天赋（不含传奇中型）。
/// 核心天赋不可复制；复制出的词条若已达到「神格生效上限」则保留为“已复制但无效”。
/// </summary>
public static class DivinityCopyResolver
{
    private static readonly (int Row, int Column)[] EightDirections =
    {
        (-1, -1), (-1, 0), (-1, 1),
        (0, -1),           (0, 1),
        (1, -1),  (1, 0),  (1, 1),
    };

    public static DivinityBoardAffixResolution Resolve(
        DivinitySlateBoard board,
        IReadOnlyDictionary<string, IReadOnlyList<DivinityAffixReference?>> selections)
    {
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(selections);

        IReadOnlyList<DivinityPlacedSlate> placements = board.Placements;
        var selectionByPlacement = new Dictionary<string, IReadOnlyList<DivinityAffixReference?>>(StringComparer.Ordinal);
        foreach (DivinityPlacedSlate placement in placements)
        {
            selectionByPlacement[placement.InstanceId] = selections.TryGetValue(placement.InstanceId, out IReadOnlyList<DivinityAffixReference?>? list)
                ? list
                : Array.Empty<DivinityAffixReference?>();
        }

        var manualByPlacement = new Dictionary<string, List<DivinityAffixReference>>(StringComparer.Ordinal);
        var directionByPlacement = new Dictionary<string, DivinityCopyDirection?>(StringComparer.Ordinal);
        var capCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (DivinityPlacedSlate placement in placements)
        {
            IReadOnlyList<DivinityAffixReference?> list = selectionByPlacement[placement.InstanceId];
            var manual = new List<DivinityAffixReference>();
            DivinityCopyDirection? direction = null;
            foreach (DivinityAffixReference? reference in list)
            {
                if (reference is null)
                {
                    continue;
                }

                if (reference.IsCopyDirection)
                {
                    direction = reference.CopyDirection;
                    continue;
                }

                if (!reference.IsTalent)
                {
                    continue;
                }

                manual.Add(reference);
                capCounts[reference.Id] = capCounts.TryGetValue(reference.Id, out int count) ? count + 1 : 1;
            }

            manualByPlacement[placement.InstanceId] = manual;
            directionByPlacement[placement.InstanceId] = direction;
        }

        var copiedByPlacement = placements.ToDictionary(
            p => p.InstanceId,
            _ => new List<DivinityAffixEffect>(),
            StringComparer.Ordinal);

        foreach (DivinityPlacedSlate placement in placements)
        {
            string slateId = placement.SlateId;
            if (slateId is not ("sparks_of_moth_fire" or "when_sparks_set_the_prairie_ablaze" or "space_rift" or "residence_of_stars"))
            {
                continue;
            }

            var candidates = new List<(DivinityAffixReference Reference, string SourceName)>();
            switch (slateId)
            {
                case "sparks_of_moth_fire":
                {
                    DivinityCopyDirection? direction = directionByPlacement.GetValueOrDefault(placement.InstanceId);
                    if (direction is null)
                    {
                        break;
                    }

                    DivinityPlacedSlate? neighbor = GetDirectionNeighbor(board, placement, direction.Value);
                    AddLastTalent(manualByPlacement, neighbor, candidates);
                    break;
                }
                case "when_sparks_set_the_prairie_ablaze":
                {
                    foreach (DivinityPlacedSlate neighbor in GetNeighbors(board, placement, includeDiagonals: true, leftRightOnly: false))
                    {
                        AddLastTalent(manualByPlacement, neighbor, candidates);
                    }

                    break;
                }
                case "space_rift":
                {
                    DivinityCopyDirection? direction = directionByPlacement.GetValueOrDefault(placement.InstanceId);
                    if (direction is not (DivinityCopyDirection.Left or DivinityCopyDirection.Right))
                    {
                        break;
                    }

                    foreach (DivinityPlacedSlate neighbor in GetSideNeighbors(board, placement, direction.Value))
                    {
                        AddQualifyingSpaceRiftTalents(manualByPlacement, neighbor, candidates);
                    }

                    break;
                }
                case "residence_of_stars":
                {
                    foreach (DivinityPlacedSlate neighbor in GetNeighbors(board, placement, includeDiagonals: true, leftRightOnly: false))
                    {
                        AddQualifyingResidenceTalents(manualByPlacement, neighbor, candidates);
                    }

                    break;
                }
            }

            foreach ((DivinityAffixReference reference, string sourceName) in candidates)
            {
                if (reference.IsCore)
                {
                    continue;
                }

                int current = capCounts.TryGetValue(reference.Id, out int count) ? count : 0;
                bool effective = reference.Cap is null || current < reference.Cap.Value;
                string? reason = null;
                if (effective)
                {
                    capCounts[reference.Id] = current + 1;
                }
                else
                {
                    reason = $"神格生效上限为 {reference.Cap}（已复制，但效果无效）";
                }

                copiedByPlacement[placement.InstanceId].Add(new DivinityAffixEffect(
                    reference,
                    isCopied: true,
                    isEffective: effective,
                    sourcePlacementName: sourceName,
                    ineffectiveReason: reason));
            }
        }

        var result = new List<DivinitySlateAffixResolution>(placements.Count);
        foreach (DivinityPlacedSlate placement in placements)
        {
            List<DivinityAffixReference> manualRefs = manualByPlacement[placement.InstanceId];
            var manualEffects = manualRefs
                .Select(r => new DivinityAffixEffect(r, isCopied: false, isEffective: true))
                .ToList();
            result.Add(new DivinitySlateAffixResolution(
                placement,
                new ReadOnlyCollection<DivinityAffixEffect>(manualEffects),
                new ReadOnlyCollection<DivinityAffixEffect>(copiedByPlacement[placement.InstanceId]),
                directionByPlacement.GetValueOrDefault(placement.InstanceId)));
        }

        return new DivinityBoardAffixResolution(new ReadOnlyCollection<DivinitySlateAffixResolution>(result));
    }

    private static void AddLastTalent(
        Dictionary<string, List<DivinityAffixReference>> manualByPlacement,
        DivinityPlacedSlate? source,
        List<(DivinityAffixReference Reference, string SourceName)> candidates)
    {
        if (source is null)
        {
            return;
        }

        if (!manualByPlacement.TryGetValue(source.InstanceId, out List<DivinityAffixReference>? manual) || manual.Count == 0)
        {
            return;
        }

        // “最后一条天赋”按石板槽位顺序取最后一条已选天赋；核心天赋不能复制，且不向前回退。
        DivinityAffixReference last = manual[^1];
        if (last.IsCore)
        {
            return;
        }

        candidates.Add((last, source.DisplayName));
    }

    private static void AddQualifyingSpaceRiftTalents(
        Dictionary<string, List<DivinityAffixReference>> manualByPlacement,
        DivinityPlacedSlate source,
        List<(DivinityAffixReference Reference, string SourceName)> candidates)
    {
        if (!manualByPlacement.TryGetValue(source.InstanceId, out List<DivinityAffixReference>? manual))
        {
            return;
        }

        foreach (DivinityAffixReference reference in manual)
        {
            bool allowed = reference.TalentKind is DivinitySlateTalentKind.Medium or DivinitySlateTalentKind.LegendaryMedium
                || reference.NetherKind == NetherKingDivinityAffixKind.Pinnacle;
            if (allowed && !reference.IsCore)
            {
                candidates.Add((reference, source.DisplayName));
            }
        }
    }

    private static void AddQualifyingResidenceTalents(
        Dictionary<string, List<DivinityAffixReference>> manualByPlacement,
        DivinityPlacedSlate source,
        List<(DivinityAffixReference Reference, string SourceName)> candidates)
    {
        if (!manualByPlacement.TryGetValue(source.InstanceId, out List<DivinityAffixReference>? manual))
        {
            return;
        }

        foreach (DivinityAffixReference reference in manual)
        {
            if (reference.TalentKind == DivinitySlateTalentKind.Medium)
            {
                candidates.Add((reference, source.DisplayName));
            }
        }
    }

    private static DivinityPlacedSlate? GetDirectionNeighbor(
        DivinitySlateBoard board,
        DivinityPlacedSlate placement,
        DivinityCopyDirection direction)
    {
        // 星星蛾火是 1 格石板；取该格在指定方向上的直接相邻格。
        DivinityBoardCell cell = placement.Cells[0];
        (int dr, int dc) = direction switch
        {
            DivinityCopyDirection.Up => (-1, 0),
            DivinityCopyDirection.Down => (1, 0),
            DivinityCopyDirection.Left => (0, -1),
            DivinityCopyDirection.Right => (0, 1),
            _ => (0, 0),
        };
        DivinityPlacedSlate? neighbor = board.GetPlacementAt(cell.Row + dr, cell.Column + dc);
        return neighbor is not null && neighbor.InstanceId != placement.InstanceId ? neighbor : null;
    }

    private static IReadOnlyList<DivinityPlacedSlate> GetSideNeighbors(
        DivinitySlateBoard board,
        DivinityPlacedSlate placement,
        DivinityCopyDirection direction)
    {
        int columnDelta = direction switch
        {
            DivinityCopyDirection.Left => -1,
            DivinityCopyDirection.Right => 1,
            _ => 0,
        };
        if (columnDelta == 0)
        {
            return Array.Empty<DivinityPlacedSlate>();
        }

        var result = new List<DivinityPlacedSlate>();
        var seen = new HashSet<string>(StringComparer.Ordinal) { placement.InstanceId };
        foreach (DivinityBoardCell cell in placement.Cells)
        {
            DivinityPlacedSlate? neighbor = board.GetPlacementAt(cell.Row, cell.Column + columnDelta);
            if (neighbor is not null && seen.Add(neighbor.InstanceId))
            {
                result.Add(neighbor);
            }
        }

        return result;
    }

    private static IReadOnlyList<DivinityPlacedSlate> GetNeighbors(
        DivinitySlateBoard board,
        DivinityPlacedSlate placement,
        bool includeDiagonals,
        bool leftRightOnly)
    {
        if (leftRightOnly)
        {
            includeDiagonals = false;
        }

        var result = new List<DivinityPlacedSlate>();
        var seen = new HashSet<string>(StringComparer.Ordinal) { placement.InstanceId };
        foreach (DivinityBoardCell cell in placement.Cells)
        {
            if (leftRightOnly)
            {
                foreach (int dc in new[] { -1, 1 })
                {
                    AddNeighbor(cell.Row, cell.Column + dc);
                }
            }
            else
            {
                foreach ((int dr, int dc) in EightDirections)
                {
                    if (!includeDiagonals && dr != 0 && dc != 0)
                    {
                        continue;
                    }

                    AddNeighbor(cell.Row + dr, cell.Column + dc);
                }
            }
        }

        return result;

        void AddNeighbor(int row, int column)
        {
            DivinityPlacedSlate? neighbor = board.GetPlacementAt(row, column);
            if (neighbor is not null && seen.Add(neighbor.InstanceId))
            {
                result.Add(neighbor);
            }
        }
    }
}
