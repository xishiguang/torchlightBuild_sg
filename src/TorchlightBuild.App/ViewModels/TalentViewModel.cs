using System.Windows.Input;
using System.Windows.Media;
using TorchlightBuild.App.Services;

namespace TorchlightBuild.App.ViewModels;

/// <summary>天赋树节点状态（当前仅用于布局占位：已点亮 / 未点亮）。</summary>
public enum TalentNodeState
{
    /// <summary>已点亮（青色光环 + 右上星芒）。</summary>
    Lit,

    /// <summary>未点亮（灰色）。</summary>
    Locked,
}

/// <summary>「天赋」页左侧的一块天赋板（知识之神 / 魔导师 / 巫妖 / 督军）。</summary>
public sealed class TalentBoardViewModel : ObservableObject
{
    private bool _isSelected;

    public TalentBoardViewModel(string name, string iconFile, string gradientStart, string gradientEnd, string glowColor)
    {
        Name = name;
        Icon = AssetImages.TraitIcon(iconFile + ".png");
        GlowBrush = TalentPalette.Solid(glowColor);
        Background = TalentPalette.Horizontal(gradientStart, gradientEnd);
        SelectCommand = new RelayCommand(() => Selected?.Invoke(this));
    }

    /// <summary>点击后请求选中该天赋板（由 <see cref="TalentViewModel"/> 统一维护互斥选中）。</summary>
    internal Action<TalentBoardViewModel>? Selected { get; set; }

    public string Name { get; }

    public ImageSource? Icon { get; }

    /// <summary>天赋板底色（左亮右暗的横向渐变）。</summary>
    public Brush Background { get; }

    /// <summary>图标圆环与描边颜色。</summary>
    public Brush GlowBrush { get; }

    public ICommand SelectCommand { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}

/// <summary>横向刻度上的一条刻度标签（0 / 3 / 6 / 9 / 12 / 15 / 18），X 与该列节点居中对齐。</summary>
public sealed class TalentTrackLabelViewModel
{
    public TalentTrackLabelViewModel(double x, string label)
    {
        X = x;
        Label = label;
    }

    public double X { get; }

    public string Label { get; }

    public double Left => X - 20;
}

/// <summary>天赋树上的一个节点（圆形图标 + 右下角已投入点数 + 点亮光环 / 星芒）。</summary>
public sealed class TalentNodeViewModel
{
    public const double Size = 54;

    public TalentNodeViewModel(double centerX, double centerY, string iconFile, int points, TalentNodeState state, bool hasSpark)
    {
        CenterX = centerX;
        CenterY = centerY;
        // 未点亮节点使用灰度图标（与游戏内灰色石盘一致），点亮节点使用原色图标
        Icon = state == TalentNodeState.Lit
            ? AssetImages.TraitIcon(iconFile + ".png")
            : AssetImages.TraitIconGray(iconFile + ".png");
        Points = points;
        State = state;
        HasSpark = hasSpark;
    }

    public double CenterX { get; }

    public double CenterY { get; }

    public double Left => CenterX - Size / 2;

    public double Top => CenterY - Size / 2;

    public ImageSource? Icon { get; }

    public int Points { get; }

    public string PointsText => Points.ToString();

    public TalentNodeState State { get; }

    public bool IsLit => State == TalentNodeState.Lit;

    /// <summary>点亮节点右上角的绿色星芒（可继续加点）。</summary>
    public bool HasSpark { get; }
}

/// <summary>天赋树节点之间的一条连线；两端都点亮时以青色发光显示。</summary>
public sealed class TalentEdgeViewModel
{
    public TalentEdgeViewModel(TalentNodeViewModel from, TalentNodeViewModel to)
    {
        X1 = from.CenterX;
        Y1 = from.CenterY;
        X2 = to.CenterX;
        Y2 = to.CenterY;
        IsActive = from.IsLit && to.IsLit;
    }

    public double X1 { get; }

    public double Y1 { get; }

    public double X2 { get; }

    public double Y2 { get; }

    public bool IsActive { get; }
}

/// <summary>
/// 「天赋」页：按游戏内天赋板布局还原界面 —— 左侧天赋板列表（总览 + 4 块天赋板 + 新神的造像），
/// 右侧顶部为英雄头像、已加点数的两枚徽章与「重选 / 清空」，下方为 0~18 横向刻度与节点树。
/// <para>
/// 当前**仅还原布局与视觉状态**（与技能页相同）：天赋树数据、加点逻辑与词条库尚未接入，
/// 节点、连线、点数均为静态占位；左侧天赋板点击只切换高亮。
/// </para>
/// </summary>
public sealed class TalentViewModel : ObservableObject
{
    // 画布设计尺寸（Viewbox 等比缩放到可用区域）
    public const double CanvasWidth = 1000;
    public const double CanvasHeight = 432;

    private const double FirstColumnX = 70;
    private const double ColumnSpacing = 143;
    private const double FirstRowY = 102;
    private const double RowSpacing = 60;
    private const double TrackLineY = 36;

    public TalentViewModel()
    {
        Boards = CreateBoards();
        TrackLabels = Enumerable.Range(0, 7)
            .Select(i => new TalentTrackLabelViewModel(ColumnX(i), (i * 3).ToString()))
            .ToList();
        TrackStartX = FirstColumnX - 48;
        TrackEndX = ColumnX(6) + 48;

        var nodes = new Dictionary<(int Column, int Row), TalentNodeViewModel>();

        void Add(int column, int row, string iconFile, int points, TalentNodeState state, bool spark)
        {
            nodes[(column, row)] = new TalentNodeViewModel(ColumnX(column), RowY(row), iconFile, points, state, spark);
        }

        // 节点布局参照游戏内「知识之神」天赋板：7 列（对应刻度 0 / 3 / 6 / 9 / 12 / 15 / 18）× 6 行；
        // 点亮节点为青色光环 + 右上绿色星芒，未点亮为灰色，右下角为已投入点数。
        Add(0, 3, "1100001", 3, TalentNodeState.Lit, true);

        Add(1, 1, "1100011", 5, TalentNodeState.Lit, true);
        Add(1, 2, "1120021", 0, TalentNodeState.Locked, false);
        Add(1, 4, "1300021", 0, TalentNodeState.Locked, false);

        Add(2, 0, "1400021", 0, TalentNodeState.Locked, false);
        Add(2, 2, "1100011", 3, TalentNodeState.Lit, true);
        Add(2, 3, "1110011", 3, TalentNodeState.Lit, true);
        Add(2, 4, "1100021", 0, TalentNodeState.Locked, false);
        Add(2, 5, "1100001", 0, TalentNodeState.Lit, true);

        Add(3, 0, "1410021", 0, TalentNodeState.Locked, false);
        Add(3, 2, "1110011", 3, TalentNodeState.Lit, true);
        Add(3, 3, "1110012", 3, TalentNodeState.Lit, true);
        Add(3, 4, "1110021", 0, TalentNodeState.Lit, true);
        Add(3, 5, "1300031", 0, TalentNodeState.Locked, false);

        Add(4, 0, "1500011", 0, TalentNodeState.Locked, false);
        Add(4, 1, "1400031", 0, TalentNodeState.Locked, false);
        Add(4, 3, "1110022", 1, TalentNodeState.Locked, true);
        Add(4, 4, "1310021", 0, TalentNodeState.Locked, false);

        Add(5, 1, "1400011", 3, TalentNodeState.Lit, true);
        Add(5, 2, "1410031", 0, TalentNodeState.Locked, false);
        Add(5, 3, "1400012", 3, TalentNodeState.Lit, true);
        Add(5, 4, "1400022", 3, TalentNodeState.Lit, true);
        Add(5, 5, "1120031", 0, TalentNodeState.Lit, true);

        Add(6, 0, "1300032", 0, TalentNodeState.Locked, false);
        Add(6, 1, "1320021", 1, TalentNodeState.Lit, true);
        Add(6, 3, "1320022", 1, TalentNodeState.Lit, true);
        Add(6, 5, "1320023", 1, TalentNodeState.Lit, true);

        Nodes = nodes.Values.OrderBy(n => n.CenterX).ThenBy(n => n.CenterY).ToList();

        TalentNodeViewModel N(int column, int row) => nodes[(column, row)];
        Edges = new List<TalentEdgeViewModel>
        {
            // 0 → 3
            new(N(0, 3), N(1, 2)),
            new(N(0, 3), N(1, 4)),
            // 3 → 6
            new(N(1, 1), N(2, 2)),
            new(N(1, 2), N(2, 2)),
            new(N(1, 4), N(2, 4)),
            // 6 → 9
            new(N(2, 0), N(3, 0)),
            new(N(2, 2), N(3, 2)),
            new(N(2, 3), N(3, 3)),
            new(N(2, 4), N(3, 4)),
            new(N(2, 5), N(3, 5)),
            // 9 → 12
            new(N(3, 0), N(4, 0)),
            new(N(3, 3), N(4, 3)),
            new(N(3, 4), N(4, 4)),
            new(N(3, 5), N(4, 4)),
            // 12 → 15
            new(N(4, 0), N(5, 1)),
            new(N(4, 1), N(5, 1)),
            new(N(4, 3), N(5, 3)),
            new(N(4, 4), N(5, 4)),
            // 15 → 18
            new(N(5, 1), N(6, 1)),
            new(N(5, 2), N(6, 1)),
            new(N(5, 3), N(6, 3)),
            new(N(5, 4), N(6, 5)),
            new(N(5, 5), N(6, 5)),
            // 18 列内的纵向连线
            new(N(6, 1), N(6, 3)),
            new(N(6, 3), N(6, 5)),
        };

        HeroAvatar = AssetImages.HeroPortrait("anger.png");
        Watermark = AssetImages.HeroPortrait("the_ultimate_one.png");
        MedallionA = AssetImages.TraitIcon("1100021.png");
        MedallionB = AssetImages.TraitIcon("1320001.png");
    }

    /// <summary>左侧 4 块天赋板（知识之神默认选中）。</summary>
    public IReadOnlyList<TalentBoardViewModel> Boards { get; }

    /// <summary>横向刻度标签（0 / 3 / 6 / 9 / 12 / 15 / 18）。</summary>
    public IReadOnlyList<TalentTrackLabelViewModel> TrackLabels { get; }

    /// <summary>天赋树节点（占位数据）。</summary>
    public IReadOnlyList<TalentNodeViewModel> Nodes { get; }

    /// <summary>天赋树连线（两端都点亮的连线高亮）。</summary>
    public IReadOnlyList<TalentEdgeViewModel> Edges { get; }

    /// <summary>刻度横线的起止 X 与 Y。</summary>
    public double TrackStartX { get; }

    public double TrackEndX { get; }

    public double TrackY => TrackLineY;

    /// <summary>顶部英雄头像（暗色）。</summary>
    public ImageSource? HeroAvatar { get; }

    /// <summary>右侧背景装饰立绘（低透明度）。</summary>
    public ImageSource? Watermark { get; }

    /// <summary>顶部两枚已加点数徽章（蓝 / 紫）。</summary>
    public ImageSource? MedallionA { get; }

    public ImageSource? MedallionB { get; }

    /// <summary>「当前天赋板已加 24 点天赋」说明文案。</summary>
    public string AddedPointsText => "当前天赋板已加24点天赋";

    public string MedallionAPoints => "12";

    public string MedallionBPoints => "24";

    private static double ColumnX(int column) => FirstColumnX + ColumnSpacing * column;

    private static double RowY(int row) => FirstRowY + RowSpacing * row;

    private IReadOnlyList<TalentBoardViewModel> CreateBoards()
    {
        var boards = new List<TalentBoardViewModel>
        {
            new("知识之神", "1100011", "#3B4F7E", "#1A2136", "#8FC0FF"),
            new("魔导师", "1300001", "#2C3F9E", "#1A2148", "#7E9DFF"),
            new("巫妖", "1320001", "#7A2B9A", "#2C163E", "#DD8BFF"),
            new("督军", "1410001", "#9C6120", "#34200E", "#FFC469"),
        };

        foreach (TalentBoardViewModel board in boards)
        {
            board.Selected = OnBoardSelected;
        }

        boards[0].IsSelected = true;
        return boards;
    }

    private void OnBoardSelected(TalentBoardViewModel board)
    {
        foreach (TalentBoardViewModel item in Boards)
        {
            item.IsSelected = ReferenceEquals(item, board);
        }
    }
}

/// <summary>天赋页画刷小工具（冻结后供多处复用）。</summary>
internal static class TalentPalette
{
    public static Brush Solid(string hex)
    {
        var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
        brush.Freeze();
        return brush;
    }

    public static Brush Horizontal(string startHex, string endHex)
    {
        var brush = new LinearGradientBrush(
            (Color)ColorConverter.ConvertFromString(startHex)!,
            (Color)ColorConverter.ConvertFromString(endHex)!,
            new System.Windows.Point(0, 0),
            new System.Windows.Point(1, 0));
        brush.Freeze();
        return brush;
    }
}
