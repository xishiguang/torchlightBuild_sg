namespace TorchlightBuild.Core.Divinities;

/// <summary>复制方向：星星蛾火四向；寰空神隙左右。</summary>
public enum DivinityCopyDirection
{
    Up,
    Down,
    Left,
    Right,
}

/// <summary>复制方向的显示名、稳定 id 与四个方向集合。</summary>
public static class DivinityCopyDirections
{
    public static IReadOnlyList<DivinityCopyDirection> All { get; } = new[]
    {
        DivinityCopyDirection.Up,
        DivinityCopyDirection.Down,
        DivinityCopyDirection.Left,
        DivinityCopyDirection.Right,
    };

    public static IReadOnlyList<DivinityCopyDirection> LeftRight { get; } = new[]
    {
        DivinityCopyDirection.Left,
        DivinityCopyDirection.Right,
    };

    public static string DisplayName(this DivinityCopyDirection direction) => direction switch
    {
        DivinityCopyDirection.Up => "上",
        DivinityCopyDirection.Down => "下",
        DivinityCopyDirection.Left => "左",
        DivinityCopyDirection.Right => "右",
        _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, "未知的复制方向。"),
    };

    public static string Key(this DivinityCopyDirection direction) => direction switch
    {
        DivinityCopyDirection.Up => "up",
        DivinityCopyDirection.Down => "down",
        DivinityCopyDirection.Left => "left",
        DivinityCopyDirection.Right => "right",
        _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, "未知的复制方向。"),
    };

    public static string ChoiceId(this DivinityCopyDirection direction) => $"copy.direction.{direction.Key()}";

    public static string EffectText(this DivinityCopyDirection direction) => direction switch
    {
        DivinityCopyDirection.Up => "复制上侧相邻石板的最后一条天赋到该石板，无法复制核心天赋",
        DivinityCopyDirection.Down => "复制下侧相邻石板的最后一条天赋到该石板，无法复制核心天赋",
        DivinityCopyDirection.Left => "复制左侧相邻石板的最后一条天赋到该石板，无法复制核心天赋",
        DivinityCopyDirection.Right => "复制右侧相邻石板的最后一条天赋到该石板，无法复制核心天赋",
        _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, "未知的复制方向。"),
    };

    /// <summary>寰空神隙的左右方向效果文本（复制中型 / 传奇中型 / 至臻冥王天赋）。</summary>
    public static string SpaceRiftEffectText(this DivinityCopyDirection direction) => direction switch
    {
        DivinityCopyDirection.Left => "复制左侧相邻石板的中型天赋、传奇中型天赋和至臻冥王天赋到该石板",
        DivinityCopyDirection.Right => "复制右侧相邻石板的中型天赋、传奇中型天赋和至臻冥王天赋到该石板",
        _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, "寰空神隙只支持左 / 右方向。"),
    };

    public static bool TryParse(string? key, out DivinityCopyDirection direction)
    {
        switch (key?.Trim().ToLowerInvariant())
        {
            case "up":
                direction = DivinityCopyDirection.Up;
                return true;
            case "down":
                direction = DivinityCopyDirection.Down;
                return true;
            case "left":
                direction = DivinityCopyDirection.Left;
                return true;
            case "right":
                direction = DivinityCopyDirection.Right;
                return true;
            default:
                direction = default;
                return false;
        }
    }
}
