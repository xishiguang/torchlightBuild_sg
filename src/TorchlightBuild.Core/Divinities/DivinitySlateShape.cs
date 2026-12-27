using System.Collections.ObjectModel;

namespace TorchlightBuild.Core.Divinities;

/// <summary>棋盘坐标（行、列均从 0 开始）。</summary>
public readonly record struct DivinityBoardCell(int Row, int Column);

/// <summary>
/// 神格石板形状：相对坐标（[row, col]）的格子集合。构造时自动归一化到左上角，
/// 支持顺时针旋转；旋转后仍保持归一化。
/// </summary>
public sealed class DivinitySlateShape
{
    public DivinitySlateShape(string id, string name, IEnumerable<DivinityBoardCell> cells)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("神格石板形状 id 不能为空。", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException($"神格石板形状 {id} 缺少名称。", nameof(name));
        }

        ArgumentNullException.ThrowIfNull(cells);
        List<DivinityBoardCell> list = cells.ToList();
        if (list.Count == 0)
        {
            throw new ArgumentException($"神格石板形状 {id} 至少需要 1 个格子。", nameof(cells));
        }

        if (list.Distinct().Count() != list.Count)
        {
            throw new ArgumentException($"神格石板形状 {id} 包含重复格子。", nameof(cells));
        }

        Id = id;
        Name = name;
        Cells = new ReadOnlyCollection<DivinityBoardCell>(Normalize(list));
    }

    public string Id { get; }

    public string Name { get; }

    /// <summary>归一化后的相对格子（最小行 / 列为 0）。</summary>
    public IReadOnlyList<DivinityBoardCell> Cells { get; }

    public int CellCount => Cells.Count;

    public int RowCount => Cells.Count == 0 ? 0 : Cells.Max(c => c.Row) + 1;

    public int ColumnCount => Cells.Count == 0 ? 0 : Cells.Max(c => c.Column) + 1;

    /// <summary>
    /// 由旋转工具（<see cref="DivinitySlateShapeRotations.UniqueRotations"/>）生成的顺时针角度：
    /// 0 / 90 / 180 / 270。基础形状（含左右镜像型 L2 / Z2 等）为 0；轮廓仅 2 个方向时
    /// 只生成 0° / 90° 两个选项，角度仍与格子一致。
    /// </summary>
    public int RotationDegrees
    {
        get
        {
            if (Id.EndsWith("_r1", StringComparison.Ordinal)) return 90;
            if (Id.EndsWith("_r2", StringComparison.Ordinal)) return 180;
            if (Id.EndsWith("_r3", StringComparison.Ordinal)) return 270;
            if (Name.EndsWith("· 90°", StringComparison.Ordinal)) return 90;
            if (Name.EndsWith("· 180°", StringComparison.Ordinal)) return 180;
            if (Name.EndsWith("· 270°", StringComparison.Ordinal)) return 270;
            return 0;
        }
    }

    /// <summary>顺时针旋转 90°（返回新形状，保持归一化）。</summary>
    public DivinitySlateShape RotateClockwise()
    {
        // 屏幕坐标（行向下、列向右）顺时针旋转： (row, col) → (col, -row)。
        var rotated = Cells.Select(c => new DivinityBoardCell(c.Column, -c.Row)).ToList();
        return new DivinitySlateShape(Id, Name, rotated);
    }

    /// <summary>将相对形状平移到指定锚点，返回绝对坐标。</summary>
    public IReadOnlyList<DivinityBoardCell> At(int anchorRow, int anchorColumn)
        => Cells.Select(c => new DivinityBoardCell(anchorRow + c.Row, anchorColumn + c.Column)).ToList();

    private static List<DivinityBoardCell> Normalize(IReadOnlyList<DivinityBoardCell> cells)
    {
        int minRow = cells.Min(c => c.Row);
        int minColumn = cells.Min(c => c.Column);
        return cells.Select(c => new DivinityBoardCell(c.Row - minRow, c.Column - minColumn)).ToList();
    }

    public override string ToString() => $"{Name}（{Id}，{CellCount} 格）";
}

/// <summary>
/// 【新神的造像】神格石板棋盘：6×6 网格中去掉四角，共 24 个黑色格子。
/// 行宽度：2 / 4 / 6 / 6 / 4 / 2；行内偏移：2 / 1 / 0 / 0 / 1 / 2。
/// </summary>
public static class DivinityBoardLayout
{
    private static readonly int[][] RowColumns =
    {
        new[] { 2, 3 },
        new[] { 1, 2, 3, 4 },
        new[] { 0, 1, 2, 3, 4, 5 },
        new[] { 0, 1, 2, 3, 4, 5 },
        new[] { 1, 2, 3, 4 },
        new[] { 2, 3 },
    };

    public static IReadOnlyList<DivinityBoardCell> Cells { get; } = BuildCells();

    public static bool Contains(int row, int column)
        => row >= 0 && row < RowColumns.Length && RowColumns[row].Contains(column);

    private static IReadOnlyList<DivinityBoardCell> BuildCells()
    {
        var cells = new List<DivinityBoardCell>();
        for (int row = 0; row < RowColumns.Length; row++)
        {
            foreach (int column in RowColumns[row])
            {
                cells.Add(new DivinityBoardCell(row, column));
            }
        }

        return new ReadOnlyCollection<DivinityBoardCell>(cells);
    }
}
