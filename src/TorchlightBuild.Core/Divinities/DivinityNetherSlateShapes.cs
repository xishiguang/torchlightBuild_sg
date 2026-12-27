using System.Collections.ObjectModel;

namespace TorchlightBuild.Core.Divinities;

/// <summary>
/// 冥王神格石板的摆放规则：审判固定从四个标记位置中选择三个（缺一格）；
/// 侵染 / 放逐使用图标对应的 3 格形状（可旋转）。
/// </summary>
public static class DivinityNetherSlateShapes
{
    /// <summary>四个标记位置（绝对棋盘坐标）：(1,1)、(1,4)、(4,1)、(4,4)。</summary>
    public static IReadOnlyList<DivinityBoardCell> JudgmentMarkedCells { get; } = new ReadOnlyCollection<DivinityBoardCell>(new[]
    {
        new DivinityBoardCell(1, 1),
        new DivinityBoardCell(1, 4),
        new DivinityBoardCell(4, 1),
        new DivinityBoardCell(4, 4),
    });

    /// <summary>审判四个候选形状的固定锚点。形状相对坐标以 (1,1) 为原点。</summary>
    public static DivinityBoardCell JudgmentAnchor { get; } = new(1, 1);

    /// <summary>审判四个候选形状：缺左上 / 缺右上 / 缺左下 / 缺右下（默认缺左下，按图标 L 形）。</summary>
    public static IReadOnlyList<DivinitySlateShape> JudgmentShapes { get; } = BuildJudgmentShapes();

    public const int DefaultJudgmentShapeIndex = 2;

    private static readonly IReadOnlyList<DivinitySlateShape> ContaminationShapes = DivinitySlateShapeRotations.UniqueRotations(
        new DivinitySlateShape("contamination", "3 格直线", new[]
        {
            new DivinityBoardCell(0, 0),
            new DivinityBoardCell(1, 0),
            new DivinityBoardCell(2, 0),
        }));

    private static readonly IReadOnlyList<DivinitySlateShape> BanishmentShapes = DivinitySlateShapeRotations.UniqueRotations(
        new DivinitySlateShape("banishment", "3 格斜线", new[]
        {
            new DivinityBoardCell(0, 2),
            new DivinityBoardCell(1, 1),
            new DivinityBoardCell(2, 0),
        }));

    /// <summary>返回指定冥王神格石板的形状选项；审判返回 4 个三选四形状，其余返回图标形状的旋转。</summary>
    public static IReadOnlyList<DivinitySlateShape> ShapesFor(string typeId) => typeId switch
    {
        NetherKingDivinityTypeIds.Judgment => JudgmentShapes,
        NetherKingDivinityTypeIds.Contamination => ContaminationShapes,
        NetherKingDivinityTypeIds.Banishment => BanishmentShapes,
        _ => Array.Empty<DivinitySlateShape>(),
    };

    public static bool IsJudgmentShape(string? shapeId)
        => !string.IsNullOrWhiteSpace(shapeId) && shapeId.StartsWith("judgment_missing_", StringComparison.Ordinal);

    private static IReadOnlyList<DivinitySlateShape> BuildJudgmentShapes()
    {
        string[] keys = { "top_left", "top_right", "lower_left", "lower_right" };
        string[] labels = { "缺左上", "缺右上", "缺左下", "缺右下" };
        var shapes = new List<DivinitySlateShape>(4);
        for (int missing = 0; missing < 4; missing++)
        {
            var cells = new List<DivinityBoardCell>(3);
            for (int i = 0; i < JudgmentMarkedCells.Count; i++)
            {
                if (i == missing)
                {
                    continue;
                }

                DivinityBoardCell cell = JudgmentMarkedCells[i];
                cells.Add(new DivinityBoardCell(cell.Row - JudgmentAnchor.Row, cell.Column - JudgmentAnchor.Column));
            }

            shapes.Add(new DivinitySlateShape($"judgment_missing_{keys[missing]}", labels[missing], cells));
        }

        return new ReadOnlyCollection<DivinitySlateShape>(shapes);
    }
}

/// <summary>形状旋转工具：生成去重后的 4 个方向（0° / 90° / 180° / 270°）。</summary>
public static class DivinitySlateShapeRotations
{
    public static IReadOnlyList<DivinitySlateShape> UniqueRotations(DivinitySlateShape baseShape)
    {
        ArgumentNullException.ThrowIfNull(baseShape);

        var result = new List<DivinitySlateShape>(4);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        DivinitySlateShape current = baseShape;
        for (int i = 0; i < 4; i++)
        {
            string key = string.Join(";", current.Cells
                .OrderBy(c => c.Row)
                .ThenBy(c => c.Column)
                .Select(c => $"{c.Row},{c.Column}"));
            if (seen.Add(key))
            {
                string name = i == 0 ? baseShape.Name : $"{baseShape.Name} · {i * 90}°";
                result.Add(i == 0
                    ? new DivinitySlateShape(baseShape.Id, name, current.Cells)
                    : new DivinitySlateShape($"{baseShape.Id}_r{i}", name, current.Cells));
            }

            current = current.RotateClockwise();
        }

        return new ReadOnlyCollection<DivinitySlateShape>(result);
    }
}
