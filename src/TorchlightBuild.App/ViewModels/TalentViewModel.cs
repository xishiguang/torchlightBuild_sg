using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using TorchlightBuild.App.Services;
using TorchlightBuild.Core;
using TorchlightBuild.Core.Prisms;
using TorchlightBuild.Core.Talents;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 一块天赋板的主题配色（按 6 位「……之神」分 6 套，进阶板沿用所属之神的配色）。
/// 选择界面里的旗幡底色、头像额饰、徽记圆环、进阶卡片与悬停描边都取这里的画刷。
/// </summary>
public sealed class TalentThemePalette
{
    private TalentThemePalette(string key, string primaryHex, string brightHex, string darkHex)
    {
        Key = key;
        Primary = TalentPalette.Parse(primaryHex);
        Bright = TalentPalette.Parse(brightHex);
        Dark = TalentPalette.Parse(darkHex);

        PrimaryBrush = TalentPalette.Solid(Primary);
        BrightBrush = TalentPalette.Solid(Bright);
        BorderBrush = TalentPalette.Solid(Primary, 0.55);
        FrameBrush = TalentPalette.Radial(TalentPalette.Mix(Primary, Dark, 0.7), Dark);

        // 旗幡底：顶部（头像下方）最亮，向下渐隐到几乎透明
        BannerBrush = TalentPalette.Vertical(
            (0.00, Primary, 0.62),
            (0.38, Primary, 0.30),
            (0.78, Primary, 0.09),
            (1.00, Primary, 0.00));

        // 进阶板卡片底：主题色淡染 → 深色
        CardBrush = TalentPalette.Vertical(
            (0.00, Primary, 0.24),
            (0.55, Dark, 0.50),
            (1.00, TalentPalette.Parse("#0C1320"), 0.94));

        // 头像背后的柔光
        GlowBrush = TalentPalette.RadialGlow(Bright, Primary);
        // 徽记圆盘：主题色压暗的径向渐变
        SigilFillBrush = TalentPalette.Radial(TalentPalette.Mix(Dark, Primary, 0.5), TalentPalette.Parse("#0A0F18"));
        // 悬停 / 强调描边
        HoverBrush = TalentPalette.Solid(Bright);
    }

    public string Key { get; }

    public Color Primary { get; }

    public Color Bright { get; }

    public Color Dark { get; }

    /// <summary>主题色实色。</summary>
    public Brush PrimaryBrush { get; }

    /// <summary>主题亮色（悬停 / 强调）。</summary>
    public Brush BrightBrush { get; }

    /// <summary>主题色 55% 透明（旗幡描边 / 卡片描边）。</summary>
    public Brush BorderBrush { get; }

    /// <summary>头像菱形额饰的底色。</summary>
    public Brush FrameBrush { get; }

    /// <summary>旗幡竖向渐变底。</summary>
    public Brush BannerBrush { get; }

    /// <summary>进阶板卡片竖向渐变底。</summary>
    public Brush CardBrush { get; }

    /// <summary>头像背后径向柔光。</summary>
    public Brush GlowBrush { get; }

    /// <summary>4 枚徽记的圆盘底色。</summary>
    public Brush SigilFillBrush { get; }

    /// <summary>悬停描边。</summary>
    public Brush HoverBrush { get; }

    public static TalentThemePalette For(string key) => key switch
    {
        "might" => Might,
        "hunting" => Hunting,
        "knowledge" => Knowledge,
        "war" => War,
        "deception" => Deception,
        "machines" => Machines,
        _ => Might,
    };

    private static readonly TalentThemePalette Might = new("might", "#E3A83F", "#FFD27A", "#3E2A0E");
    private static readonly TalentThemePalette Hunting = new("hunting", "#78BE45", "#B4EC7C", "#1E3A16");
    private static readonly TalentThemePalette Knowledge = new("knowledge", "#4E90EA", "#8FC2FF", "#16295A");
    private static readonly TalentThemePalette War = new("war", "#D64C3E", "#FF8676", "#471512");
    private static readonly TalentThemePalette Deception = new("deception", "#B65CDD", "#E0A0FF", "#34164A");
    private static readonly TalentThemePalette Machines = new("machines", "#3FB4C6", "#86E8F4", "#0E3440");
}

/// <summary>
/// 「选择天赋板」中的一块候选天赋板（6 块「……之神」基础板 / 24 块进阶板）。
/// 「……之神」的 <see cref="Sigils"/> 为该神对应的 4 块进阶板（选择界面里排在神名下方的 4 枚徽记）。
/// </summary>
public sealed class TalentBoardViewModel
{
    public TalentBoardViewModel(TalentBoard board, TalentThemePalette theme)
    {
        Board = board;
        Theme = theme;
        Avatar = AssetImages.TalentAvatar(board.Avatar);
        AvatarBrush = ToAvatarBrush(Avatar);
        SelectCommand = new RelayCommand(() => Selected?.Invoke(this));
    }

    /// <summary>点击后请求把该天赋板装入当前槽位（由 <see cref="TalentViewModel"/> 校验槽位规则）。</summary>
    internal Action<TalentBoardViewModel>? Selected { get; set; }

    public TalentBoard Board { get; }

    /// <summary>对应「……之神」的 4 块进阶板（仅基础板有；进阶板为空）。</summary>
    public IReadOnlyList<TalentBoardViewModel> Sigils { get; internal set; } = Array.Empty<TalentBoardViewModel>();

    public string Id => Board.Id;

    public string Name => Board.Name;

    public bool IsGod => Board.IsGod;

    public TalentThemePalette Theme { get; }

    public ImageSource? Avatar { get; }

    /// <summary>头像画刷（冻结的 ImageBrush；供 Ellipse.Fill 直接绑定，避免 Freezable 内部绑定在模板卸载时报错）。</summary>
    public ImageBrush? AvatarBrush { get; }

    /// <summary>流派标签（如「单手武器 · 护甲」）。</summary>
    public string TagsText => string.Join(" · ", Board.Tags);

    /// <summary>进阶板的传承关系（传承 / 侍者）；基础板为空。</summary>
    public string RelationText => Board.Relation;

    /// <summary>选择卡片上的第三行小字：进阶板显示传承关系（传承 / 侍者）；「……之神」基础板显示「基础天赋板 · 主要属性」。</summary>
    public string CardSubtitle => Board.IsGod
        ? string.IsNullOrEmpty(Board.PrimaryAttribute) ? "基础天赋板" : $"基础天赋板 · {Board.PrimaryAttribute}"
        : Board.Relation;

    /// <summary>悬停提示：名称、所属 / 属性、标签、简介与可放入的槽位。</summary>
    public string ToolTipText => Board.IsGod
        ? $"{Board.Name}\n主要属性：{Board.PrimaryAttribute} · 标签：{TagsText}\n{Board.Flavor}\n（仅 1 号天赋板可选择「……之神」）"
        : $"{Board.Name}（{Board.Relation}）\n{Board.Summary}\n标签：{TagsText}\n{Board.Flavor}";

    public ICommand SelectCommand { get; }

    private static ImageBrush? ToAvatarBrush(ImageSource? source)
    {
        if (source is null)
        {
            return null;
        }

        var brush = new ImageBrush(source) { Stretch = Stretch.UniformToFill };
        brush.Freeze();
        return brush;
    }
}

/// <summary>左侧的一个天赋板槽位（1 ~ 4 号）：未选择时显示「+」，选择后显示该天赋板的头像与名称。</summary>
public sealed class TalentSlotViewModel : ObservableObject
{
    private TalentBoardViewModel? _board;
    private bool _isSelected;

    public TalentSlotViewModel(int index, Action<TalentSlotViewModel> onSelected)
    {
        Index = index;
        SelectCommand = new RelayCommand(() => onSelected(this));
    }

    /// <summary>从 0 开始的槽位下标。</summary>
    public int Index { get; }

    /// <summary>从 1 开始的槽位编号（1 号槽位只能选「……之神」）。</summary>
    public int Number => Index + 1;

    public string AccessibleName => $"天赋板 {Number}";

    public TalentBoardViewModel? Board
    {
        get => _board;
        set
        {
            if (SetProperty(ref _board, value))
            {
                OnPropertyChanged(nameof(HasBoard));
                OnPropertyChanged(nameof(IsEmpty));
            }
        }
    }

    public bool HasBoard => _board is not null;

    public bool IsEmpty => _board is null;

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public ICommand SelectCommand { get; }
}

/// <summary>选择天赋板界面的一列：列头为所属之神（头像 + 神名），下方为该列可选的卡片（1 号槽位为神本身 / 进阶板为 4 块进阶天赋板）。</summary>
public sealed class TalentPickerColumnViewModel
{
    public TalentPickerColumnViewModel(TalentBoardViewModel god, IReadOnlyList<TalentBoardViewModel> cards)
    {
        God = god;
        Cards = cards;
    }

    /// <summary>列头对应的「……之神」。</summary>
    public TalentBoardViewModel God { get; }

    /// <summary>该列可选的卡片（1 号槽位只有该神 1 张；2 ~ 4 号槽位为该神的 4 块进阶板）。</summary>
    public IReadOnlyList<TalentBoardViewModel> Cards { get; }
}

/// <summary>天赋树画布布局常量（设计坐标系 960 × 628，由 Viewbox 等比缩放到可用区域）。</summary>
internal static class TalentLayout
{
    /// <summary>画布宽（SVG 原始 viewBox 宽 896 + 左右各 32 留白）。</summary>
    public const double CanvasWidth = 960;

    /// <summary>画布高（SVG 原始 y 范围 -100 ~ 528，整体下移 100）。</summary>
    public const double CanvasHeight = 628;

    /// <summary>节点圆盘直径（SVG 半径 32）。</summary>
    public const double NodeSize = 64;

    /// <summary>刻度线 Y（SVG y = 24，下移 100）。</summary>
    public const double TrackY = 124;

    /// <summary>刻度圆点半径（SVG r = 15）。</summary>
    public const double TrackRadius = 15;

    /// <summary>核心天赋图标边长（SVG 64）。</summary>
    public const double CoreIconSize = 64;

    /// <summary>核心天赋图标顶部 Y（SVG y = -70，下移 100）。</summary>
    public const double CoreIconTop = 30;

    /// <summary>核心天赋组内图标间距（SVG 74）。</summary>
    public const double CoreStepX = 74;

    public const double TrackStartX = 128;
    public const double TrackEndX = 896;

    /// <summary>第 <paramref name="column"/> 列（0 ~ 6）的圆心 X（SVG 96 + 32，间距 128）。</summary>
    public static double ColumnX(int column) => 128 + 128 * column;

    /// <summary>第 <paramref name="row"/> 行（0 ~ 4）的圆心 Y（SVG 80 + 100，间距 96）。</summary>
    public static double RowY(int row) => 180 + 96 * row;

    /// <summary>第 <paramref name="groupIndex"/> 组核心天赋首枚图标的圆心 X（第 1 组 138 / 第 2 组 488）。</summary>
    public static double CoreCenterX(int groupIndex) => groupIndex == 0 ? 138 : 488;
}

/// <summary>横向刻度上的一个刻度点（0 / 3 / 6 / 9 / 12 / 15 / 18）：白色圆点 + 黑色数字，圆心与该列节点对齐。</summary>
public sealed class TalentTrackLabelViewModel
{
    public TalentTrackLabelViewModel(double centerX, string label)
    {
        CenterX = centerX;
        Label = label;
    }

    public double CenterX { get; }

    public string Label { get; }

    public double Left => CenterX - TalentLayout.TrackRadius;

    public double Top => TalentLayout.TrackY - TalentLayout.TrackRadius;
}

/// <summary>核心天赋门槛标签（黄色「12」/「24」，居中于该组首枚图标上方）。</summary>
public sealed class TalentCoreLabelViewModel
{
    public TalentCoreLabelViewModel(int threshold, double centerX)
    {
        Threshold = threshold;
        CenterX = centerX;
    }

    public int Threshold { get; }

    public double CenterX { get; }

    public string Text => Threshold.ToString();

    public double Left => CenterX - 20;

    public double Top => 6;
}

/// <summary>天赋树节点的配色（白色 = 小型天赋 / 蓝紫 = 中型天赋 / 金色 = 传奇中型天赋，与 tlidb 一致）。</summary>
internal static class TalentNodeVisuals
{
    private static readonly Color SmallFillColor = TalentPalette.Parse("#F2F4F8");
    private static readonly Color SmallStrokeColor = TalentPalette.Parse("#FFFFFF");
    private static readonly Color MediumFillColor = TalentPalette.Parse("#9393E0");
    private static readonly Color MediumStrokeColor = TalentPalette.Parse("#3939ED");
    private static readonly Color LegendaryFillColor = TalentPalette.Parse("#E6D371");
    private static readonly Color LegendaryStrokeColor = TalentPalette.Parse("#FFD700");

    // 未投入点数（0 点）的节点统一置灰
    private static readonly Color GrayFillColor = TalentPalette.Parse("#4A5261");
    private static readonly Color GrayStrokeColor = TalentPalette.Parse("#7C8698");

    public static readonly Brush SmallFill = TalentPalette.Solid(SmallFillColor);
    public static readonly Brush SmallStroke = TalentPalette.Solid(SmallStrokeColor);
    public static readonly Brush MediumFill = TalentPalette.Solid(MediumFillColor);
    public static readonly Brush MediumStroke = TalentPalette.Solid(MediumStrokeColor);
    public static readonly Brush LegendaryFill = TalentPalette.Solid(LegendaryFillColor);
    public static readonly Brush LegendaryStroke = TalentPalette.Solid(LegendaryStrokeColor);

    /// <summary>未投入点数节点的灰色圆盘 / 描边。</summary>
    public static readonly Brush GrayFill = TalentPalette.Solid(GrayFillColor);

    public static readonly Brush GrayStroke = TalentPalette.Solid(GrayStrokeColor);

    /// <summary>节点右下角点数角标的底色（深色半透明，保证黄色数字清晰可读）。</summary>
    public static readonly Brush BadgeBackground = TalentPalette.Solid(TalentPalette.Parse("#E6121824"));

    public static readonly Brush BadgeBorder = TalentPalette.Solid(TalentPalette.Parse("#8A93A5"));

    public static readonly Brush BadgeForeground = TalentPalette.Solid(TalentPalette.Parse("#FFE14D"));

    public static Brush FillFor(TalentNodeKind kind) => kind switch
    {
        TalentNodeKind.Small => SmallFill,
        TalentNodeKind.Medium => MediumFill,
        _ => LegendaryFill,
    };

    public static Brush StrokeFor(TalentNodeKind kind) => kind switch
    {
        TalentNodeKind.Small => SmallStroke,
        TalentNodeKind.Medium => MediumStroke,
        _ => LegendaryStroke,
    };

    public static double StrokeThicknessFor(TalentNodeKind kind) => kind == TalentNodeKind.Small ? 2.0 : 3.0;
}

/// <summary>
/// 天赋树上的一个节点（圆形图标 + 类型配色 + 右下角点数角标）。
/// 左键加点 / 右键减点（命令由 <see cref="TalentViewModel"/> 处理）；状态由所属加点快照计算，每次加点后整棵树重建。
/// </summary>
public sealed class TalentNodeViewModel
{
    public TalentNodeViewModel(
        TalentTreeNode node,
        int points,
        TalentAllocateBlock block,
        int boardSpent,
        TalentTreeNode? prerequisite,
        int prerequisitePoints,
        int maxPoints,
        bool isPrismHost,
        bool isInPrismRange,
        bool isPrismMirrorTarget,
        IReadOnlyList<string> prismEffectLines,
        ImageSource? prismHostIcon,
        Action<string> onAdd,
        Action<string> onRemove)
    {
        Node = node;
        Points = points;
        Block = block;
        BoardSpent = boardSpent;
        Prerequisite = prerequisite;
        PrerequisitePoints = prerequisitePoints;
        MaxPoints = maxPoints;
        IsPrismHost = isPrismHost;
        IsInPrismRange = isInPrismRange;
        IsPrismMirrorTarget = isPrismMirrorTarget;
        PrismEffectLines = prismEffectLines ?? Array.Empty<string>();
        PrismHostIcon = prismHostIcon;
        Icon = AssetImages.TalentNodeIcon(node.Icon);
        CenterX = TalentLayout.ColumnX(node.Column);
        CenterY = TalentLayout.RowY(node.Row);
        bool allocated = points > 0;

        // 没有投入点数的节点置灰；已投入点数按类型显示白 / 蓝紫 / 金色圆盘
        DiscFill = allocated ? TalentNodeVisuals.FillFor(node.Kind) : TalentNodeVisuals.GrayFill;
        DiscStroke = allocated ? TalentNodeVisuals.StrokeFor(node.Kind) : TalentNodeVisuals.GrayStroke;
        DiscStrokeThickness = allocated ? TalentNodeVisuals.StrokeThicknessFor(node.Kind) : 2.0;
        AddCommand = new RelayCommand(() => onAdd(node.Id));
        RemoveCommand = new RelayCommand(() => onRemove(node.Id));
        ToolTipText = BuildToolTip(node, points, block, boardSpent, prerequisite, prerequisitePoints, maxPoints, PrismEffectLines);
    }

    public TalentTreeNode Node { get; }

    public string Id => Node.Id;

    public string Name => Node.Name;

    public double CenterX { get; }

    public double CenterY { get; }

    public double Left => CenterX - TalentLayout.NodeSize / 2;

    public double Top => CenterY - TalentLayout.NodeSize / 2;

    public ImageSource? Icon { get; }

    public Brush DiscFill { get; }

    public Brush DiscStroke { get; }

    public double DiscStrokeThickness { get; }

    public int Points { get; }

    /// <summary>加入异度棱镜「额外加点」后的实际上限（未受棱镜影响时等于节点基础上限）。</summary>
    public int MaxPoints { get; }

    /// <summary>节点自身的基础最大点数（不含异度棱镜）。</summary>
    public int BaseMaxPoints => Node.MaxPoints;

    /// <summary>是否位于任一异度棱镜 / 逆像的影响范围内。</summary>
    public bool IsInPrismRange { get; }

    /// <summary>是否是某个棱镜的安装位置（原本效果被覆盖）。</summary>
    public bool IsPrismHost { get; }

    /// <summary>覆盖该位置的异度棱镜图标（安装后直接覆盖宿主节点可视化）。</summary>
    public ImageSource? PrismHostIcon { get; }

    /// <summary>是否有棱镜图标可覆盖宿主位置（图标缺失时退回显示原节点 +「镜」标记）。</summary>
    public bool ShowsPrismIcon => IsPrismHost && PrismHostIcon is not null;

    /// <summary>图标缺失时仍显示左上角「镜」标记。</summary>
    public bool ShowsHostBadge => IsPrismHost && PrismHostIcon is null;

    /// <summary>是否是逆像映射目标（映射区域内的天赋无前置需求）。</summary>
    public bool IsPrismMirrorTarget { get; }

    /// <summary>异度棱镜提供的词缀说明（悬停提示用）。</summary>
    public IReadOnlyList<string> PrismEffectLines { get; }

    /// <summary>是否有异度棱镜附加说明。</summary>
    public bool HasPrismEffectLines => PrismEffectLines.Count > 0;

    public TalentAllocateBlock Block { get; }

    public int BoardSpent { get; }

    public TalentTreeNode? Prerequisite { get; }

    public int PrerequisitePoints { get; }

    /// <summary>已投入点数（> 0 时显示光环 + 彩色圆盘；0 点时置灰）。</summary>
    public bool IsAllocated => Points > 0;

    /// <summary>可继续加点（未满 / 有剩余点数 / 满足本板门槛与前置）。</summary>
    public bool CanAdd => Block == TalentAllocateBlock.None;

    /// <summary>未投入且当前不可加点。</summary>
    public bool IsDimmed => Points == 0 && Block != TalentAllocateBlock.None;

    /// <summary>节点整体透明度：已投入或被棱镜图标覆盖 1.0；未投入可加 0.85；未投入不可加 0.55。</summary>
    public double NodeOpacity => IsAllocated || ShowsPrismIcon ? 1.0 : (IsDimmed ? 0.55 : 0.85);

    /// <summary>节点图标（黑色字形）透明度：未投入点数时半透明显示为灰色。</summary>
    public double IconOpacity => IsAllocated ? 1.0 : 0.55;

    /// <summary>角标文本：始终显示「已投入 / 可点次数」（未投入为 0/3、0/1）。</summary>
    public string BadgeText => $"{Points}/{MaxPoints}";

    public string KindName => TalentTreeRules.KindName(Node.Kind);

    /// <summary>供屏幕阅读器 / 自动化识别节点使用。</summary>
    public string AccessibleName => IsPrismHost
        ? $"{Name}（{KindName}，已被异度棱镜覆盖）"
        : $"{Name}（{KindName}）";

    public ICommand AddCommand { get; }

    public ICommand RemoveCommand { get; }

    public string ToolTipText { get; }

    private static string BuildToolTip(
        TalentTreeNode node,
        int points,
        TalentAllocateBlock block,
        int boardSpent,
        TalentTreeNode? prerequisite,
        int prerequisitePoints,
        int maxPoints,
        IReadOnlyList<string> prismEffectLines)
    {
        var lines = new List<string>
        {
            $"{TalentTreeRules.KindName(node.Kind)}（第 {node.Column * TalentTreeRules.PointsPerColumn} 点列）",
        };

        if (!string.IsNullOrEmpty(node.Description))
        {
            lines.Add(node.Description);
        }

        lines.Add(string.Empty);
        lines.Add(maxPoints > node.MaxPoints
            ? $"已投入：{points} / {maxPoints}（基础 {node.MaxPoints} + 异度棱镜 {maxPoints - node.MaxPoints}）"
            : $"已投入：{points} / {maxPoints}");
        lines.Add($"本板已加：{boardSpent} 点（该列门槛 {node.RequiredPoints} 点）");
        if (prismEffectLines.Count > 0)
        {
            lines.Add(string.Empty);
            lines.Add("—— 异度棱镜 ——");
            lines.AddRange(prismEffectLines);
        }
        if (prerequisite is not null)
        {
            lines.Add($"前置：{TalentTreeRules.KindName(prerequisite.Kind)}（已投入 {prerequisitePoints} / {prerequisite.MaxPoints}）");
        }

        lines.Add(block switch
        {
            TalentAllocateBlock.None => "左键加点（+1）",
            TalentAllocateBlock.Maxed => "已加满 · 右键减 1 点",
            TalentAllocateBlock.NoPoints => "可用天赋点不足（升级角色获得更多天赋点）",
            TalentAllocateBlock.BoardPoints => $"本板还需 {node.RequiredPoints - boardSpent} 点才能加这一列",
            TalentAllocateBlock.Prerequisite => node.Kind == TalentNodeKind.Medium
                ? $"需先点满前置小型天赋（{prerequisitePoints}/{prerequisite?.MaxPoints ?? 3}）才可以点中型天赋"
                : "需先激活前置天赋（至少投入 1 点）",
            TalentAllocateBlock.CoveredByPrism => "该位置被异度棱镜覆盖，无法加点",
            _ => string.Empty,
        });

        if (points > 0)
        {
            lines.Add("右键减 1 点");
        }

        return string.Join("\n", lines);
    }
}

/// <summary>当前天赋板上一个已安装棱镜 / 逆像的矩形影响范围覆盖层。</summary>
public sealed class PrismOverlayViewModel
{
    public PrismOverlayViewModel(
        PrismInstance instance,
        double left,
        double top,
        double width,
        double height,
        string title,
        bool isInverse,
        Brush fill,
        Brush stroke,
        double strokeThickness,
        string toolTipText)
    {
        Instance = instance;
        Left = left;
        Top = top;
        Width = width;
        Height = height;
        Title = title;
        IsInverse = isInverse;
        Fill = fill;
        Stroke = stroke;
        StrokeThickness = strokeThickness;
        ToolTipText = toolTipText;
    }

    public PrismInstance Instance { get; }

    public double Left { get; }

    public double Top { get; }

    public double Width { get; }

    public double Height { get; }

    public string Title { get; }

    public bool IsInverse { get; }

    public Brush Fill { get; }

    public Brush Stroke { get; }

    public double StrokeThickness { get; }

    public string ToolTipText { get; }
}

/// <summary>天赋树节点之间的一条连线（前置 → 升级）；两端都已投入点数时高亮。</summary>
public sealed class TalentEdgeViewModel
{
    public TalentEdgeViewModel(TalentNodeViewModel from, TalentNodeViewModel to)
    {
        X1 = from.CenterX;
        Y1 = from.CenterY;
        X2 = to.CenterX;
        Y2 = to.CenterY;
        IsActive = from.IsAllocated && to.IsAllocated;
    }

    public double X1 { get; }

    public double Y1 { get; }

    public double X2 { get; }

    public double Y2 { get; }

    public bool IsActive { get; }
}

/// <summary>天赋树顶部的一个核心天赋图标（大点）：本板已投入点数达到门槛后可任选 1 个，可随时切换。</summary>
public sealed class TalentCoreViewModel
{
    public TalentCoreViewModel(
        TalentCoreNode core,
        double centerX,
        bool isSelected,
        int boardSpent,
        Action<string> onToggle)
    {
        Core = core;
        CenterX = centerX;
        IsSelected = isSelected;
        IsAvailable = boardSpent >= core.RequiredPoints;
        Icon = AssetImages.TalentCoreIcon(core.Icon);
        GrayIcon = AssetImages.TalentCoreIconGray(core.Icon);
        ToggleCommand = new RelayCommand(() => onToggle(core.Id));
        ToolTipText = BuildToolTip(core, isSelected, IsAvailable, boardSpent);
    }

    public TalentCoreNode Core { get; }

    public string Id => Core.Id;

    public string Name => Core.Name;

    public int RequiredPoints => Core.RequiredPoints;

    public double CenterX { get; }

    public double Left => CenterX - TalentLayout.CoreIconSize / 2;

    public double Top => TalentLayout.CoreIconTop;

    public ImageSource? Icon { get; }

    /// <summary>灰度图标（未选中的核心天赋置灰显示）。</summary>
    public ImageSource? GrayIcon { get; }

    /// <summary>显示用图标：已选中显示彩色原图，未选中显示灰度图。</summary>
    public ImageSource? DisplayIcon => IsSelected ? Icon : GrayIcon;

    /// <summary>当前已选中。</summary>
    public bool IsSelected { get; }

    /// <summary>本板已投入点数达到门槛，可点击选择。</summary>
    public bool IsAvailable { get; }

    /// <summary>未达到门槛（压暗、不可选）。</summary>
    public bool IsLocked => !IsAvailable && !IsSelected;

    /// <summary>图标透明度：已选中 1.0；达标未选 0.8；未达标 0.45。</summary>
    public double IconOpacity => IsSelected ? 1.0 : (IsAvailable ? 0.8 : 0.45);

    public ICommand ToggleCommand { get; }

    public string ToolTipText { get; }

    private static string BuildToolTip(TalentCoreNode core, bool isSelected, bool isAvailable, int boardSpent)
    {
        var lines = new List<string>
        {
            $"{core.Name}（核心天赋 · {core.RequiredPoints} 点）",
        };

        if (!string.IsNullOrEmpty(core.Description))
        {
            lines.Add(core.Description);
        }

        lines.Add(string.Empty);
        lines.Add(isSelected
            ? "已选择 · 点击取消（可随时切换同组其他核心天赋）"
            : isAvailable
                ? "本板已加天赋点已达标 · 点击选择（不消耗天赋点）"
                : $"本板已加天赋点不足（需要 {core.RequiredPoints} 点，当前 {boardSpent} 点）");
        return string.Join("\n", lines);
    }
}

/// <summary>
/// 「天赋」页：按游戏内天赋板界面还原 —— 左侧「总览 + 4 个天赋板槽位」。
/// <para>
/// 玩家共有 4 个天赋板槽位（<see cref="TalentRules.SlotCount"/>）：点击某个空槽位后，右侧显示「选择任意一个天赋板」——
/// <b>1 号槽位只能从 6 块「……之神」基础板中选择</b>（每块板下方展示其对应的 4 块进阶板徽记）；
/// <b>2 ~ 4 号槽位从 24 块进阶板中选择</b>（按所属之神分 6 列，排除「新神」「冥王」）。
/// 选定后右侧显示该天赋板的真实天赋树（数据来自 tlidb，见 <see cref="TalentTree"/>）。
/// </para>
/// <para>
/// <b>天赋点</b>：可用天赋点 = 角色等级 − 1 + 16（<see cref="BuildState.TalentPoints"/>，4 块天赋板共享）。
/// <b>加点规则</b>（<see cref="TalentBoardAllocation"/>）：左键节点加 1 点（每点消耗 1 点天赋点，节点未满、有剩余点数、
/// 本板已加点数达到该节点所在列门槛 0 / 3 / 6 / 9 / 12 / 15 / 18、且前置节点已激活）；右键节点减 1 点；
/// 点击顶部核心天赋（12 / 24 点门槛）选择或取消，同门槛组内互斥，不消耗天赋点。
/// 「重选」清空当前槽位已选天赋板；「清空」重置当前天赋板的全部加点。
/// </para>
/// </summary>
public sealed class TalentViewModel : ObservableObject
{
    private readonly BuildState _state;
    private readonly TalentDatabase _database;
    private readonly IReadOnlyList<TalentPickerColumnViewModel> _godPickerColumns;
    private readonly IReadOnlyList<TalentPickerColumnViewModel> _advancedPickerColumns;

    private int _activeSlotIndex;

    private IReadOnlyList<TalentPickerColumnViewModel> _pickerColumns = Array.Empty<TalentPickerColumnViewModel>();
    private IReadOnlyList<TalentNodeViewModel> _nodes = Array.Empty<TalentNodeViewModel>();
    private IReadOnlyList<TalentEdgeViewModel> _edges = Array.Empty<TalentEdgeViewModel>();
    private IReadOnlyList<TalentCoreViewModel> _coreNodes = Array.Empty<TalentCoreViewModel>();
    private IReadOnlyList<TalentCoreLabelViewModel> _coreLabels = Array.Empty<TalentCoreLabelViewModel>();
    private IReadOnlyList<PrismOverlayViewModel> _prismOverlays = Array.Empty<PrismOverlayViewModel>();
    private double _trackMarkerLeft = TalentLayout.ColumnX(0) - 2;
    private string _addedPointsText = "当前天赋板已加0点天赋";
    private string _talentPointsText = string.Empty;
    private string _talentPointsToolTip = string.Empty;

    public TalentViewModel(BuildState state)
        : this(state, TalentDatabase.Default)
    {
    }

    public TalentViewModel(BuildState state, TalentDatabase database)
    {
        _state = state ?? throw new ArgumentNullException(nameof(state));
        _database = database ?? throw new ArgumentNullException(nameof(database));

        // ---------- 30 块天赋板（6 块「……之神」+ 24 块进阶板） ----------
        var byId = new Dictionary<string, TalentBoardViewModel>(StringComparer.Ordinal);
        foreach (TalentBoard board in database.Boards)
        {
            byId[board.Id] = new TalentBoardViewModel(board, TalentThemePalette.For(board.Theme))
            {
                Selected = OnBoardSelected,
            };
        }

        GodBoards = database.Gods.Select(b => byId[b.Id]).ToList();
        AdvancedBoards = database.AdvancedBoards.Select(b => byId[b.Id]).ToList();
        foreach (TalentBoard god in database.Gods)
        {
            byId[god.Id].Sigils = database.ChildrenOf(god.Id).Select(c => byId[c.Id]).ToList();
        }

        // 选择界面列数据：1 号槽位每列只有「……之神」本身 1 张卡；2 ~ 4 号槽位每列 4 块进阶板
        _godPickerColumns = GodBoards
            .Select(god => new TalentPickerColumnViewModel(god, new[] { god }))
            .ToList();
        _advancedPickerColumns = GodBoards
            .Select(god => new TalentPickerColumnViewModel(god, god.Sigils))
            .ToList();
        _pickerColumns = _godPickerColumns;

        // ---------- 左侧 4 个天赋板槽位（初始全部为空，默认选中 1 号槽位 → 显示 6 块「……之神」） ----------
        Slots = Enumerable.Range(0, TalentRules.SlotCount)
            .Select(i => new TalentSlotViewModel(i, OnSlotSelected))
            .ToList();
        _activeSlotIndex = 0;
        Slots[0].IsSelected = true;

        // ---------- 刻度（0 / 3 / 6 / 9 / 12 / 15 / 18） ----------
        TrackLabels = Enumerable.Range(0, TalentTreeRules.ColumnCount)
            .Select(i => new TalentTrackLabelViewModel(TalentLayout.ColumnX(i), TalentTreeRules.TrackLabel(i).ToString()))
            .ToList();

        ReselectCommand = new RelayCommand(ClearActiveBoard);
        ClearCommand = new RelayCommand(ResetActiveBoardAllocation);
        PrismConfig = new PrismConfigViewModel(_state, OnPrismConfigurationChanged);
        PrismConfig.UpdateActiveBoard(ActiveSlot.Number, ActiveSlot.Board?.Board);

        _state.PropertyChanged += OnStatePropertyChanged;
        RefreshPointsText();
    }

    /// <summary>左侧 4 个天赋板槽位（1 ~ 4 号）。</summary>
    public IReadOnlyList<TalentSlotViewModel> Slots { get; }

    /// <summary>6 块「……之神」基础天赋板（1 号槽位可选；每块带 4 枚进阶板徽记）。</summary>
    public IReadOnlyList<TalentBoardViewModel> GodBoards { get; }

    /// <summary>24 块进阶天赋板（2 ~ 4 号槽位可选；按 tlidb 顺序按所属之神分组）。</summary>
    public IReadOnlyList<TalentBoardViewModel> AdvancedBoards { get; }

    /// <summary>当前选中的槽位（左侧高亮的那一格）。</summary>
    public TalentSlotViewModel ActiveSlot => Slots[_activeSlotIndex];

    /// <summary>当前槽位已装入的天赋板；未选择时为 null。</summary>
    public TalentBoardViewModel? ActiveBoard => ActiveSlot.Board;

    /// <summary>当前槽位为空 → 显示选择界面（1 号槽位只列 6 块「……之神」，2 ~ 4 号槽位列 24 块进阶板，样式一致）。</summary>
    public bool ShowPicker => ActiveSlot.IsEmpty;

    /// <summary>当前槽位已选择天赋板 → 显示该天赋板的天赋树。</summary>
    public bool ShowBoardTree => !ActiveSlot.IsEmpty;

    /// <summary>选择界面顶部说明：1 号槽位说明只能从 6 块「……之神」中选择，其余槽位显示当前为第几号槽位。</summary>
    public string PickerHeaderText => TalentRules.IsGodSlot(ActiveSlot.Number)
        ? "为 1 号天赋板选择「……之神」天赋板（只能从 6 块「……之神」中选择）"
        : $"为 {ActiveSlot.Number} 号天赋板选择进阶天赋板";

    /// <summary>选择界面底部提示文案。</summary>
    public string PickerHint => "选择任意一个天赋板";

    /// <summary>选择界面按「所属之神」分 6 列的列数据（列头 = 之神，卡片 = 可选天赋板）。</summary>
    public IReadOnlyList<TalentPickerColumnViewModel> PickerColumns
    {
        get => _pickerColumns;
        private set => SetProperty(ref _pickerColumns, value);
    }

    /// <summary>横向刻度标签（0 / 3 / 6 / 9 / 12 / 15 / 18）。</summary>
    public IReadOnlyList<TalentTrackLabelViewModel> TrackLabels { get; }

    /// <summary>当前天赋板的天赋树节点（每次加点 / 减点 / 切换槽位后重建）。</summary>
    public IReadOnlyList<TalentNodeViewModel> Nodes
    {
        get => _nodes;
        private set => SetProperty(ref _nodes, value);
    }

    /// <summary>当前天赋板的连线（前置 → 升级）。</summary>
    public IReadOnlyList<TalentEdgeViewModel> Edges
    {
        get => _edges;
        private set => SetProperty(ref _edges, value);
    }

    /// <summary>当前天赋板的核心天赋（12 / 24 点门槛组）。</summary>
    public IReadOnlyList<TalentCoreViewModel> CoreNodes
    {
        get => _coreNodes;
        private set => SetProperty(ref _coreNodes, value);
    }

    /// <summary>核心天赋门槛标签（12 / 24）。</summary>
    public IReadOnlyList<TalentCoreLabelViewModel> CoreLabels
    {
        get => _coreLabels;
        private set => SetProperty(ref _coreLabels, value);
    }

    /// <summary>当前天赋板上已安装棱镜 / 逆像的影响范围覆盖层。</summary>
    public IReadOnlyList<PrismOverlayViewModel> PrismOverlays
    {
        get => _prismOverlays;
        private set => SetProperty(ref _prismOverlays, value);
    }

    /// <summary>异度棱镜 / 逆像配置与养成（弹窗、左侧摘要、安装位置与校准）。</summary>
    public PrismConfigViewModel PrismConfig { get; }

    /// <summary>刻度线上当前进度光带的 X（对应当前本板已加点数所在列）。</summary>
    public double TrackMarkerLeft
    {
        get => _trackMarkerLeft;
        private set => SetProperty(ref _trackMarkerLeft, value);
    }

    /// <summary>刻度横线的起止 X 与 Y。</summary>
    public double TrackStartX => TalentLayout.TrackStartX;

    public double TrackEndX => TalentLayout.TrackEndX;

    public double TrackY => TalentLayout.TrackY;

    /// <summary>节点树顶部头像 / 背景立绘：当前天赋板的头像。</summary>
    public ImageSource? ActiveAvatar => ActiveBoard?.Avatar;

    /// <summary>当前天赋板头像画刷（冻结的 ImageBrush，供 Ellipse.Fill 直接绑定）。</summary>
    public ImageBrush? ActiveAvatarBrush => ActiveBoard?.AvatarBrush;

    /// <summary>「当前天赋板已加 N 点天赋」说明文案（随加点变化）。</summary>
    public string AddedPointsText
    {
        get => _addedPointsText;
        private set => SetProperty(ref _addedPointsText, value);
    }

    /// <summary>左侧「总览」里的天赋点文案：<c>天赋点 已用/总</c>（总 = 等级 − 1 + 16）。</summary>
    public string TalentPointsText
    {
        get => _talentPointsText;
        private set => SetProperty(ref _talentPointsText, value);
    }

    /// <summary>天赋点文案的悬停提示（说明公式与剩余点数）。</summary>
    public string TalentPointsToolTip
    {
        get => _talentPointsToolTip;
        private set => SetProperty(ref _talentPointsToolTip, value);
    }

    /// <summary>「重选」：清空当前槽位已选的天赋板（连同该板加点），回到选择界面。</summary>
    public ICommand ReselectCommand { get; }

    /// <summary>「清空」：重置当前天赋板的全部加点（保留天赋板选择）。</summary>
    public ICommand ClearCommand { get; }

    /// <summary>点击左侧某个槽位：切换高亮；空槽位显示选择界面，已选槽位显示其天赋树。</summary>
    private void OnSlotSelected(TalentSlotViewModel slot)
    {
        _activeSlotIndex = slot.Index;
        foreach (TalentSlotViewModel item in Slots)
        {
            item.IsSelected = ReferenceEquals(item, slot);
        }

        PrismConfig.UpdateActiveBoard(slot.Number, slot.Board?.Board);
        RebuildTree();
        RaiseStateChanged();
    }

    /// <summary>在选择界面点击某块天赋板：按槽位规则装入当前槽位，并新建该板的加点状态。</summary>
    private void OnBoardSelected(TalentBoardViewModel board)
    {
        TalentSlotViewModel slot = ActiveSlot;
        bool godSlot = TalentRules.IsGodSlot(slot.Number);
        if (godSlot != board.IsGod)
        {
            return;
        }

        _state.Talents.SetBoard(slot.Number, board.Board);
        slot.Board = board;
        _state.NotifyTalentsChanged();
        PrismConfig.UpdateActiveBoard(slot.Number, board.Board);
        RebuildTree();
        RaiseStateChanged();
    }

    /// <summary>「重选」：清空当前槽位的天赋板与加点。</summary>
    private void ClearActiveBoard()
    {
        if (ActiveSlot.Board is null)
        {
            return;
        }

        _state.Talents.ClearBoard(ActiveSlot.Number);
        bool prismRemoved = _state.Prisms.UninstallFromBoard(ActiveSlot.Number);
        ActiveSlot.Board = null;
        _state.NotifyTalentsChanged();
        if (prismRemoved)
        {
            _state.NotifyPrismsChanged();
        }

        PrismConfig.UpdateActiveBoard(ActiveSlot.Number, null);
        PrismConfig.Refresh();
        RebuildTree();
        RaiseStateChanged();
    }

    /// <summary>「清空」：重置当前天赋板的全部加点（保留天赋板）。</summary>
    private void ResetActiveBoardAllocation()
    {
        TalentBoardAllocation? allocation = _state.Talents.GetSlot(ActiveSlot.Number);
        if (allocation is null || allocation.Spent == 0)
        {
            return;
        }

        _state.Talents.ResetSlot(ActiveSlot.Number);
        _state.NotifyTalentsChanged();
        RebuildTree();
    }

    private void AddPoint(string nodeId)
    {
        PrismBoardContext? prism = _state.Prisms.ContextForBoard(
            ActiveSlot.Number, _state.Talents.GetSlot(ActiveSlot.Number)?.Tree);
        if (!_state.Talents.TryAllocate(ActiveSlot.Number, nodeId, _state.TalentPoints, prism))
        {
            return;
        }

        _state.NotifyTalentsChanged();
        RebuildTree();
    }

    private void RemovePoint(string nodeId)
    {
        PrismBoardContext? prism = _state.Prisms.ContextForBoard(
            ActiveSlot.Number, _state.Talents.GetSlot(ActiveSlot.Number)?.Tree);
        if (!_state.Talents.TryDeallocate(ActiveSlot.Number, nodeId, prism))
        {
            return;
        }

        _state.NotifyTalentsChanged();
        RebuildTree();
    }

    private void ToggleCore(string coreId)
    {
        TalentBoardAllocation? allocation = _state.Talents.GetSlot(ActiveSlot.Number);
        if (allocation is null)
        {
            return;
        }

        bool changed = allocation.IsCoreSelected(coreId)
            ? _state.Talents.TryDeselectCore(ActiveSlot.Number, coreId)
            : _state.Talents.TrySelectCore(ActiveSlot.Number, coreId);
        if (!changed)
        {
            return;
        }

        _state.NotifyTalentsChanged();
        RebuildTree();
    }

    /// <summary>角色等级变化 → 天赋点总数变化：超出时按 LIFO 撤回最近的加点并刷新界面。</summary>
    private void OnStatePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(BuildState.TalentPoints))
        {
            return;
        }

        if (_state.Talents.TrimToTotal(_state.TalentPoints))
        {
            _state.NotifyTalentsChanged();
            RebuildTree();
        }
        else
        {
            RebuildTree();
        }

        RefreshPointsText();
    }

    /// <summary>从共享 <see cref="BuildState.Talents"/> 刷新左侧 4 个天赋板槽位与当前槽位天赋树显示（导入配置后调用）。</summary>
    public void ReloadFromState()
    {
        var boardVms = GodBoards.Concat(AdvancedBoards).ToList();
        foreach (TalentSlotViewModel slot in Slots)
        {
            TalentBoardAllocation? allocation = _state.Talents.GetSlot(slot.Number);
            slot.Board = allocation is null ? null : boardVms.FirstOrDefault(b => b.Id == allocation.Board.Id);
        }

        RefreshPointsText();
        PrismConfig.UpdateActiveBoard(ActiveSlot.Number, ActiveSlot.Board?.Board);
        PrismConfig.Refresh();
        RebuildTree();
        RaiseStateChanged();
    }

    private void RefreshPointsText()
    {
        int total = _state.TalentPoints;
        int used = _state.Talents.TotalSpent;
        TalentPointsText = $"天赋点 {used}/{total}";
        TalentPointsToolTip =
            $"可用天赋点 = 角色等级 − 1 + 16\n" +
            $"当前等级 {_state.Level} 级 → {total} 点\n" +
            $"4 块天赋板共享：已用 {used} 点，剩余 {Math.Max(0, total - used)} 点\n" +
            "左键节点加点（+1）· 右键节点减 1 点 · 点击顶部核心天赋选择 / 取消";
    }

    /// <summary>按当前槽位的加点状态重建整棵天赋树（节点 / 连线 / 核心天赋 / 刻度进度）。</summary>
    private void RebuildTree()
    {
        TalentBoardAllocation? allocation = _state.Talents.GetSlot(ActiveSlot.Number);
        if (allocation is null)
        {
            Nodes = Array.Empty<TalentNodeViewModel>();
            Edges = Array.Empty<TalentEdgeViewModel>();
            CoreNodes = Array.Empty<TalentCoreViewModel>();
            CoreLabels = Array.Empty<TalentCoreLabelViewModel>();
            PrismOverlays = Array.Empty<PrismOverlayViewModel>();
            AddedPointsText = "当前天赋板已加0点天赋";
            TrackMarkerLeft = TalentLayout.ColumnX(0) - 2;
            RefreshPointsText();
            return;
        }

        TalentTree tree = allocation.Tree;
        int spent = allocation.Spent;
        int remaining = _state.Talents.Remaining(_state.TalentPoints);
        PrismBoardContext? prism = _state.Prisms.ContextForBoard(ActiveSlot.Number, tree);

        var nodeVms = new Dictionary<string, TalentNodeViewModel>(tree.Nodes.Count, StringComparer.Ordinal);
        var nodes = new List<TalentNodeViewModel>(tree.Nodes.Count);
        foreach (TalentTreeNode node in tree.Nodes)
        {
            TalentTreeNode? prerequisite = tree.FindNode(node.PrerequisiteId);
            int prerequisitePoints = prerequisite is null ? 0 : allocation.PointsOf(prerequisite.Id);
            PrismInstance? hostPrism = prism?.Instances.FirstOrDefault(i => i.IsHostNode(node.Id));
            var vm = new TalentNodeViewModel(
                node,
                allocation.PointsOf(node.Id),
                allocation.CanAllocate(node.Id, remaining, prism),
                spent,
                prerequisite,
                prerequisitePoints,
                allocation.EffectiveMaxPoints(node, prism),
                prism?.IsHostNode(node.Id) ?? false,
                prism?.IsInAnyRange(node) ?? false,
                prism?.IsMirrorTarget(node) ?? false,
                prism?.EffectLinesFor(node) ?? Array.Empty<string>(),
                hostPrism is null ? null : AssetImages.PrismIcon(hostPrism.Definition.Icon),
                AddPoint,
                RemovePoint);
            nodeVms[node.Id] = vm;
            nodes.Add(vm);
        }

        var edges = new List<TalentEdgeViewModel>(tree.Edges.Count);
        foreach (TalentTreeEdge edge in tree.Edges)
        {
            edges.Add(new TalentEdgeViewModel(nodeVms[edge.PrerequisiteId], nodeVms[edge.NodeId]));
        }

        var cores = new List<TalentCoreViewModel>(tree.CoreNodes.Count);
        var labels = new List<TalentCoreLabelViewModel>(tree.CoreThresholds.Count);
        for (int group = 0; group < tree.CoreThresholds.Count; group++)
        {
            int threshold = tree.CoreThresholds[group];
            IReadOnlyList<TalentCoreNode> members = tree.CoreGroup(threshold);
            double groupCenter = TalentLayout.CoreCenterX(group);
            labels.Add(new TalentCoreLabelViewModel(threshold, groupCenter));
            foreach (TalentCoreNode core in members)
            {
                double centerX = groupCenter + TalentLayout.CoreStepX * core.Order;
                cores.Add(new TalentCoreViewModel(core, centerX, allocation.IsCoreSelected(core.Id), spent, ToggleCore));
            }
        }

        Nodes = nodes;
        Edges = edges;
        CoreNodes = cores;
        CoreLabels = labels;
        PrismOverlays = BuildPrismOverlays(prism);
        AddedPointsText = $"当前天赋板已加{spent}点天赋";
        int column = Math.Min(spent / TalentTreeRules.PointsPerColumn, TalentTreeRules.ColumnCount - 1);
        TrackMarkerLeft = TalentLayout.ColumnX(column) - 2;
        RefreshPointsText();
    }

    /// <summary>
    /// 异度棱镜规则变化后的回调：若某块已加点的天赋板在新规则下不再合法（例如移除了额外加点 / 无视前置），
    /// 重置该板加点，保证界面与核心状态始终合法。
    /// </summary>
    private void OnPrismConfigurationChanged()
    {
        bool resetAny = false;
        bool refundAny = false;
        for (int slotNumber = 1; slotNumber <= TalentRules.SlotCount; slotNumber++)
        {
            TalentBoardAllocation? allocation = _state.Talents.GetSlot(slotNumber);
            if (allocation is null)
            {
                continue;
            }

            PrismBoardContext? context = _state.Prisms.ContextForBoard(slotNumber, allocation.Tree);
            if (context is not null)
            {
                // 棱镜所在位置的天赋被覆盖、不能加点：退还该位置已投入的点数。
                foreach (TalentTreeNode node in allocation.Tree.Nodes)
                {
                    if (context.IsHostNode(node.Id) && allocation.PointsOf(node.Id) > 0
                        && _state.Talents.RefundNode(slotNumber, node.Id))
                    {
                        refundAny = true;
                    }
                }
            }

            if (!allocation.ValidateWithPrism(context))
            {
                _state.Talents.ResetSlot(slotNumber);
                resetAny = true;
            }
        }

        if (refundAny || resetAny)
        {
            _state.NotifyTalentsChanged();
        }

        if (resetAny)
        {
            PrismConfig.ReportStatus("异度棱镜规则变化导致部分天赋加点失效，相关天赋板加点已自动重置。");
        }
        else if (refundAny)
        {
            PrismConfig.ReportStatus("棱镜所在位置的天赋已被覆盖，该位置的加点已退还。");
        }

        RebuildTree();
    }

    private static IReadOnlyList<PrismOverlayViewModel> BuildPrismOverlays(PrismBoardContext? context)
    {
        if (context is null)
        {
            return Array.Empty<PrismOverlayViewModel>();
        }

        var overlays = new List<PrismOverlayViewModel>();
        foreach (PrismInstance instance in context.Instances)
        {
            List<(int Column, int Row)> cells = instance.RangeShape
                .CellsInBoard(instance.PrismColumn, instance.PrismRow)
                .ToList();
            if (cells.Count == 0)
            {
                continue;
            }

            int minColumn = cells.Min(c => c.Column);
            int maxColumn = cells.Max(c => c.Column);
            int minRow = cells.Min(c => c.Row);
            int maxRow = cells.Max(c => c.Row);

            double left = TalentLayout.ColumnX(minColumn) - 64;
            double top = TalentLayout.RowY(minRow) - 48;
            double width = (maxColumn - minColumn + 1) * 128;
            double height = (maxRow - minRow + 1) * 96;

            bool inverse = instance.IsInverse;
            overlays.Add(new PrismOverlayViewModel(
                instance,
                left,
                top,
                width,
                height,
                $"{instance.Definition.ShortName} · {instance.RangeShape.ShortName}",
                inverse,
                PrismUiPalette.Create(inverse ? "#1F38BDF8" : "#26A78BFA"),
                PrismUiPalette.Create(inverse ? "#38BDF8" : "#A78BFA"),
                inverse ? 1.6 : 1.4,
                BuildOverlayToolTip(instance)));
        }

        return overlays;
    }

    private static string BuildOverlayToolTip(PrismInstance instance)
    {
        var lines = new List<string>
        {
            instance.Definition.Name,
            $"范围：{instance.RangeShape.Name}（棱镜位于第 {instance.RangeShape.AnchorRow} 行第 {instance.RangeShape.AnchorColumn} 列）",
            $"安装位置：第 {instance.PrismColumn + 1} 列第 {instance.PrismRow + 1} 行",
        };
        if (!string.IsNullOrWhiteSpace(instance.Definition.FullBaseEffectText))
        {
            lines.Add($"基础效果：{instance.Definition.FullBaseEffectText.Replace('\n', ' ')}");
        }

        if (instance.RareAffix is { } rare)
        {
            lines.Add($"稀有：{rare.EffectText.Replace('\n', ' ')}");
        }

        if (instance.LegendaryAffix is { } legendary)
        {
            lines.Add($"传奇：{legendary.Text.Replace('\n', ' ')}");
        }

        return string.Join("\n", lines);
    }

    private void RaiseStateChanged()
    {
        PickerColumns = TalentRules.IsGodSlot(ActiveSlot.Number) ? _godPickerColumns : _advancedPickerColumns;
        OnPropertyChanged(nameof(ActiveSlot));
        OnPropertyChanged(nameof(ActiveBoard));
        OnPropertyChanged(nameof(ShowPicker));
        OnPropertyChanged(nameof(ShowBoardTree));
        OnPropertyChanged(nameof(PickerHeaderText));
        OnPropertyChanged(nameof(ActiveAvatar));
        OnPropertyChanged(nameof(ActiveAvatarBrush));
    }
}

/// <summary>天赋页画刷小工具（冻结后供多处复用）。</summary>
internal static class TalentPalette
{
    public static Color Parse(string hex) => (Color)ColorConverter.ConvertFromString(hex)!;

    public static Color Mix(Color a, Color b, double ratio)
    {
        double r = Math.Clamp(ratio, 0, 1);
        return Color.FromArgb(
            255,
            (byte)Math.Round(a.R + (b.R - a.R) * r),
            (byte)Math.Round(a.G + (b.G - a.G) * r),
            (byte)Math.Round(a.B + (b.B - a.B) * r));
    }

    public static Brush Solid(Color color, double opacity = 1)
    {
        var brush = new SolidColorBrush(color) { Opacity = opacity };
        brush.Freeze();
        return brush;
    }

    /// <summary>给颜色叠加透明度（0 ~ 1）。</summary>
    public static Color WithAlpha(Color color, double opacity)
    {
        byte a = (byte)Math.Round(Math.Clamp(opacity, 0, 1) * 255);
        return Color.FromArgb(a, color.R, color.G, color.B);
    }

    /// <summary>竖向多段渐变（offset 0 = 顶，1 = 底）。</summary>
    public static Brush Vertical(params (double Offset, Color Color, double Opacity)[] stops)
    {
        var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        foreach ((double offset, Color color, double opacity) in stops)
        {
            brush.GradientStops.Add(new GradientStop(WithAlpha(color, opacity), offset));
        }

        brush.Freeze();
        return brush;
    }

    /// <summary>径向渐变：中心 <paramref name="center"/> → 边缘 <paramref name="edge"/>。</summary>
    public static Brush Radial(Color center, Color edge)
    {
        var brush = new RadialGradientBrush
        {
            GradientOrigin = new Point(0.5, 0.35),
            Center = new Point(0.5, 0.46),
            RadiusX = 0.62,
            RadiusY = 0.62,
        };
        brush.GradientStops.Add(new GradientStop(center, 0));
        brush.GradientStops.Add(new GradientStop(edge, 1));
        brush.Freeze();
        return brush;
    }

    /// <summary>柔光：中心亮色 → 主题色 → 透明。</summary>
    public static Brush RadialGlow(Color bright, Color primary)
    {
        var brush = new RadialGradientBrush
        {
            GradientOrigin = new Point(0.5, 0.5),
            Center = new Point(0.5, 0.5),
            RadiusX = 0.5,
            RadiusY = 0.5,
        };
        brush.GradientStops.Add(new GradientStop(WithAlpha(bright, 0.55), 0));
        brush.GradientStops.Add(new GradientStop(WithAlpha(primary, 0.30), 0.35));
        brush.GradientStops.Add(new GradientStop(WithAlpha(primary, 0.08), 0.72));
        brush.GradientStops.Add(new GradientStop(WithAlpha(primary, 0), 1));
        brush.Freeze();
        return brush;
    }
}
