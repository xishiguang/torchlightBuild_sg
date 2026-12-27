namespace TorchlightBuild.Core.PactSpirits;

/// <summary>契约盘画布坐标（内部坐标系 1000 × 1000，由 Viewbox 等比缩放）。</summary>
public readonly record struct PactBoardPoint(double X, double Y);

/// <summary>
/// 游戏内契约盘的固定几何：3 个战斗契灵区域绕中心旋转 120°；每个区域 10 个增益节点
/// 构成一个环，另有 1 个未定宿命槽位。坐标由游戏内 5120×2160 截图测量后归一化，
/// 节点先后顺序与 tlidb 详情页的数据顺序通过 <see cref="GeometryIndexForDataIndex"/> 对应。
/// </summary>
public static class PactContractBoardLayout
{
    public const double CanvasSize = 1000;
    public const double CenterX = 500;
    public const double CenterY = 500;
    public const int RegionCount = 3;
    public const int GainNodesPerRegion = 10;
    public const int InnerNodesPerRegion = 6;
    public const int MiddleNodesPerRegion = 3;
    public const int OuterNodesPerRegion = 1;
    public const int FateSlotsPerPactspirit = 5;
    public const int UndeterminedSlotsPerPactspirit = 1;
    public const int ExtraFateSlotMax = 5;

    // 一个区域（截图中的左上区域）10 个节点的相对坐标，
    // 顺序为沿游戏内白色连线的一圈：外环 → 中环(施法速度) → 内环(施法速度×2)
    // → 中环(暴击) → 内环(暴击×2) → 中环(伤害) → 内环(伤害×2)。
    private static readonly PactBoardPoint[] RegionTemplate =
    {
        new(-214.56, -134.88),
        new(-135.84, -456.48),
        new(-217.44, -372.48),
        new(-305.28, -310.08),
        new(-413.28, -241.44),
        new(-424.32, -106.08),
        new(-432.96, -4.32),
        new(-458.40, 120.96),
        new(-361.92, 91.68),
        new(-263.04, 66.24),
    };

    // tlidb 详情页顺序（内环 A×2、内环 B×2、内环 C×2、中环 A/B/C、外环）
    // → 游戏内一圈的几何顺序（外环、中环 C、内环 C×2、中环 B、内环 B×2、中环 A、内环 A×2）。
    private static readonly int[] DataToGeometryIndex = { 8, 9, 5, 6, 2, 3, 7, 4, 1, 0 };

    // 三个战斗槽位头像（截图中心三角布局）。
    private static readonly PactBoardPoint[] Portraits =
    {
        new(430.40, 465.92),
        new(574.40, 463.04),
        new(504.32, 590.24),
    };

    // 一个区域的未定宿命槽位相对坐标（截图中的紫色漩涡）。
    private static readonly PactBoardPoint UndeterminedSlotOffset = new(-247.68, -62.88);
    private const double ExtraFateSlotArcRadius = 105;
    private const double ExtraFateSlotStepDegrees = 20;

    public static double NodeIconSize(PactContractNodeKind kind) => kind switch
    {
        PactContractNodeKind.Inner => 31,
        PactContractNodeKind.Middle => 46,
        PactContractNodeKind.Outer => 61,
        PactContractNodeKind.UndeterminedFateSlot => 34,
        PactContractNodeKind.FateSlot => 30,
        _ => 31,
    };

    public const double ExtraFateSlotIconSize = 30;
    public const double PortraitWidth = 100;
    public const double PortraitHeight = 96;

    /// <summary>一个战斗槽位的契约盘区域角度（0 / 120 / 240 度）。</summary>
    public static int RegionAngle(int regionIndex) => Math.Clamp(regionIndex, 0, 2) * 120;

    /// <summary>tlidb 数据顺序 → 游戏内一圈的几何顺序。</summary>
    public static int GeometryIndexForDataIndex(int dataIndex)
        => DataToGeometryIndex[Math.Clamp(dataIndex, 0, GainNodesPerRegion - 1)];

    public static PactBoardPoint DataNodePosition(int regionIndex, int dataIndex)
        => ToCanvas(Rotate(RegionTemplate[GeometryIndexForDataIndex(dataIndex)], regionIndex));

    /// <summary>按游戏内一圈顺序返回 10 个节点（用于连线和位置测试）。</summary>
    public static IReadOnlyList<PactBoardPoint> GeometryOrderPositions(int regionIndex)
        => RegionTemplate.Select(point => ToCanvas(Rotate(point, regionIndex))).ToList();

    public static PactBoardPoint UndeterminedSlotPosition(int regionIndex)
        => ToCanvas(Rotate(UndeterminedSlotOffset, regionIndex));

    public static PactBoardPoint PortraitPosition(int regionIndex) => Portraits[Math.Clamp(regionIndex, 0, 2)];

    /// <summary>
    /// 未定宿命扩展的命运槽位：位于未定宿命槽位朝棋盘中心一侧的弧线上。
    /// 实际数量由未定宿命的随机属性决定（当前版本 1 ~ 5 个）。
    /// </summary>
    public static IReadOnlyList<PactBoardPoint> ExtraFateSlotPositions(int regionIndex, int count)
    {
        int slots = Math.Clamp(count, 0, ExtraFateSlotMax);
        if (slots == 0)
        {
            return Array.Empty<PactBoardPoint>();
        }

        PactBoardPoint socket = UndeterminedSlotPosition(regionIndex);
        double toCenterX = CenterX - socket.X;
        double toCenterY = CenterY - socket.Y;
        double baseAngle = Math.Atan2(toCenterY, toCenterX);
        double totalSpread = slots <= 1 ? 0 : (slots - 1) * ExtraFateSlotStepDegrees * Math.PI / 180d;

        var result = new List<PactBoardPoint>(slots);
        for (int i = 0; i < slots; i++)
        {
            double angle = baseAngle - totalSpread / 2d + (slots <= 1 ? 0 : totalSpread * i / (slots - 1));
            result.Add(new PactBoardPoint(
                socket.X + ExtraFateSlotArcRadius * Math.Cos(angle),
                socket.Y + ExtraFateSlotArcRadius * Math.Sin(angle)));
        }

        return result;
    }

    private static PactBoardPoint Rotate(PactBoardPoint point, int regionIndex)
    {
        double radians = RegionAngle(regionIndex) * Math.PI / 180d;
        double cos = Math.Cos(radians);
        double sin = Math.Sin(radians);
        return new PactBoardPoint(
            point.X * cos - point.Y * sin,
            point.X * sin + point.Y * cos);
    }

    private static PactBoardPoint ToCanvas(PactBoardPoint relative)
        => new(CenterX + relative.X, CenterY + relative.Y);
}
