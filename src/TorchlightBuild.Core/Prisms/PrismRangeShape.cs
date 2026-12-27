using TorchlightBuild.Core.Talents;

namespace TorchlightBuild.Core.Prisms;

/// <summary>
/// 异度棱镜的影响范围形状：矩形宽 / 高（列数 × 行数）与棱镜在矩形内的固定锚点（1 起）。
/// <para>
/// tlidb 范围页示例：2 × 2 矩形「棱镜位于第 1 行第 1 列」；3 × 3 矩形「棱镜位于第 2 行第 2 列」。
/// 将棱镜放在天赋板某节点后，矩形左上角 = 棱镜列 − (AnchorColumn − 1)，行同理。
/// </para>
/// </summary>
public sealed class PrismRangeShape
{
    /// <summary>默认范围：未校准范围词缀时仅覆盖棱镜自身所在的 1 × 1 位置。</summary>
    public static PrismRangeShape Default { get; } = new(
        "1x1", "1 × 1 矩形", "1×1", 1, 1, 1, 1,
        "默认影响范围（1 × 1 矩形）",
        "未校准时棱镜只影响自身所在的天赋位置。",
        string.Empty,
        isDefault: true);

    public PrismRangeShape(
        string id,
        string name,
        string shortName,
        int width,
        int height,
        int anchorRow,
        int anchorColumn,
        string text,
        string rule,
        string source,
        bool isDefault = false)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("范围形状 id 不能为空。", nameof(id));
        }

        if (width < 1 || height < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "范围宽度与高度必须大于 0。");
        }

        if (anchorRow < 1 || anchorRow > height)
        {
            throw new ArgumentOutOfRangeException(nameof(anchorRow), anchorRow, $"棱镜锚点行必须为 1 ~ {height}。");
        }

        if (anchorColumn < 1 || anchorColumn > width)
        {
            throw new ArgumentOutOfRangeException(nameof(anchorColumn), anchorColumn, $"棱镜锚点列必须为 1 ~ {width}。");
        }

        Id = id;
        Name = name ?? string.Empty;
        ShortName = shortName ?? string.Empty;
        Width = width;
        Height = height;
        AnchorRow = anchorRow;
        AnchorColumn = anchorColumn;
        Text = text ?? string.Empty;
        Rule = rule ?? string.Empty;
        Source = source ?? string.Empty;
        IsDefault = isDefault;
    }

    /// <summary>形状 id（如 <c>3x4</c>）。</summary>
    public string Id { get; }

    /// <summary>完整名称（如「3 × 4 矩形」）。</summary>
    public string Name { get; }

    /// <summary>简称（如「3×4」）。</summary>
    public string ShortName { get; }

    /// <summary>矩形宽度（列数）。</summary>
    public int Width { get; }

    /// <summary>矩形高度（行数）。</summary>
    public int Height { get; }

    /// <summary>棱镜位于矩形内的行号（1 起）。</summary>
    public int AnchorRow { get; }

    /// <summary>棱镜位于矩形内的列号（1 起）。</summary>
    public int AnchorColumn { get; }

    /// <summary>词缀文本（如「影响范围扩大至 3 × 3 矩形」）。</summary>
    public string Text { get; }

    /// <summary>范围页的规则说明。</summary>
    public string Rule { get; }

    /// <summary>tlidb 范围页地址。</summary>
    public string Source { get; }

    /// <summary>是否是未校准时的默认 1 × 1 范围。</summary>
    public bool IsDefault { get; }

    /// <summary>以棱镜位置（列 / 行，0 起）定位后，范围左上角的列号。</summary>
    public int OriginColumn(int prismColumn) => prismColumn - (AnchorColumn - 1);

    /// <summary>以棱镜位置（列 / 行，0 起）定位后，范围左上角的行号。</summary>
    public int OriginRow(int prismRow) => prismRow - (AnchorRow - 1);

    /// <summary>判断某天赋板格（0 起列 / 行）是否落在以 <paramref name="prismColumn"/> / <paramref name="prismRow"/> 为棱镜位置的范围矩形内。</summary>
    public bool Contains(int prismColumn, int prismRow, int column, int row)
    {
        int left = OriginColumn(prismColumn);
        int top = OriginRow(prismRow);
        return column >= left && column < left + Width && row >= top && row < top + Height;
    }

    /// <summary>枚举范围内的格子（可能超出天赋板 7 × 5 边界，由调用方过滤）。</summary>
    public IEnumerable<(int Column, int Row)> Cells(int prismColumn, int prismRow)
    {
        int left = OriginColumn(prismColumn);
        int top = OriginRow(prismRow);
        for (int row = top; row < top + Height; row++)
        {
            for (int column = left; column < left + Width; column++)
            {
                yield return (column, row);
            }
        }
    }

    /// <summary>枚举落在天赋板 7 × 5 范围内的格子。</summary>
    public IEnumerable<(int Column, int Row)> CellsInBoard(int prismColumn, int prismRow)
        => Cells(prismColumn, prismRow)
            .Where(c => c.Column >= 0 && c.Column < TalentTreeRules.ColumnCount
                && c.Row >= 0 && c.Row < TalentTreeRules.RowCount);

    public override string ToString() => $"{Name}（棱镜在第 {AnchorRow} 行第 {AnchorColumn} 列）";
}
