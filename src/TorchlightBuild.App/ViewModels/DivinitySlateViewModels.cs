using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using TorchlightBuild.App.Services;
using TorchlightBuild.Core.Divinities;

namespace TorchlightBuild.App.ViewModels;

/// <summary>下拉框中的一项（大类 / 细分 / 形状）。</summary>
public sealed class DivinitySelectOptionViewModel
{
    public DivinitySelectOptionViewModel(string key, string displayText, object? value = null)
    {
        Key = key;
        DisplayText = displayText;
        Value = value;
    }

    public string Key { get; }

    public string DisplayText { get; }

    public object? Value { get; }

    public override string ToString() => DisplayText;
}

/// <summary>形状示意图中的一个方块（实线=实际占用格；虚线=审判不占用的标记格），位置基于 104×104 画布居中。</summary>
public sealed class DivinityShapePreviewTileViewModel
{
    public DivinityShapePreviewTileViewModel(
        double left, double top, double size, Brush background, Brush borderBrush, bool isGhost)
    {
        Left = left;
        Top = top;
        Size = size;
        Background = background;
        BorderBrush = borderBrush;
        IsGhost = isGhost;
        StrokeThickness = isGhost ? 1.2 : 1.4;
        DashArray = isGhost ? "2.5,2.5" : string.Empty;
    }

    public double Left { get; }

    public double Top { get; }

    public double Size { get; }

    public Brush Background { get; }

    public Brush BorderBrush { get; }

    public bool IsGhost { get; }

    public double StrokeThickness { get; }

    public string DashArray { get; }
}

/// <summary>形状选择弹窗中的一张形状卡片：格子轮廓示意图 + 旋转后的石板图标，点击即选用。</summary>
public sealed class DivinityShapeOptionCardViewModel : ObservableObject
{
    public const double CanvasSize = 104.0;

    private readonly Action<DivinitySelectOptionViewModel> _onSelect;
    private bool _isSelected;

    private static Brush SolidTileFill(Brush border, Brush fallback)
    {
        if (border is SolidColorBrush sc)
        {
            Color c = sc.Color;
            const double k = 0.62;
            Color mixed = Color.FromRgb(
                (byte)(c.R * k + 0x14 * (1 - k)),
                (byte)(c.G * k + 0x1C * (1 - k)),
                (byte)(c.B * k + 0x2B * (1 - k)));
            var brush = new SolidColorBrush(mixed);
            brush.Freeze();
            return brush;
        }

        return fallback;
    }

    public DivinityShapeOptionCardViewModel(
        DivinitySelectOptionViewModel option,
        DivinitySlateShape shape,
        ImageSource? icon,
        Brush tileBackground,
        Brush tileBorder,
        Action<DivinitySelectOptionViewModel> onSelect)
    {
        Option = option;
        Shape = shape;
        Icon = icon;
        _onSelect = onSelect;

        Title = option.DisplayText;
        MetaText = shape.RotationDegrees > 0
            ? $"{shape.CellCount} 格 · {shape.RotationDegrees}°"
            : $"{shape.CellCount} 格 · 0°";
        SubMetaText = $"{shape.RowCount}×{shape.ColumnCount} 范围";

        // 示意图把包围盒（含审判四角间距）居中放在固定画布上，形状之间比例一致。
        double maxSide = Math.Max(1, Math.Max(shape.RowCount, shape.ColumnCount));
        double pitch = Math.Min(28.0, 100.0 / maxSide);
        double size = Math.Max(9.0, pitch - 4.5);
        double spanWidth = shape.ColumnCount * pitch - 4.5;
        double spanHeight = shape.RowCount * pitch - 4.5;
        double offsetX = (CanvasSize - spanWidth) / 2.0;
        double offsetY = (CanvasSize - spanHeight) / 2.0;

        var occupied = new HashSet<DivinityBoardCell>(shape.Cells);
        var tiles = new List<DivinityShapePreviewTileViewModel>(shape.Cells.Count + 1);
        foreach (DivinityBoardCell cell in shape.Cells)
        {
            tiles.Add(new DivinityShapePreviewTileViewModel(
                offsetX + cell.Column * pitch,
                offsetY + cell.Row * pitch,
                size,
                SolidTileFill(tileBorder, tileBackground),
                tileBorder,
                isGhost: false));
        }

        // 审判：四选三时把未占用的第 4 个标记位画成虚线空框，直观看出「缺哪一角」。
        if (DivinityNetherSlateShapes.IsJudgmentShape(shape.Id))
        {
            foreach (DivinityBoardCell marked in DivinityNetherSlateShapes.JudgmentMarkedCells)
            {
                var rel = new DivinityBoardCell(
                    marked.Row - DivinityNetherSlateShapes.JudgmentAnchor.Row,
                    marked.Column - DivinityNetherSlateShapes.JudgmentAnchor.Column);
                if (!occupied.Contains(rel))
                {
                    tiles.Add(new DivinityShapePreviewTileViewModel(
                        offsetX + rel.Column * pitch,
                        offsetY + rel.Row * pitch,
                        size,
                        DivinitySlatePalette.EmptyBackground,
                        DivinitySlatePalette.JudgmentMarkerBorder,
                        isGhost: true));
                }
            }
        }

        Tiles = tiles;
        SelectCommand = new RelayCommand(() => _onSelect(Option));
    }

    public DivinitySelectOptionViewModel Option { get; }

    public DivinitySlateShape Shape { get; }

    public string Title { get; }

    public string MetaText { get; }

    public string SubMetaText { get; }

    public ImageSource? Icon { get; }

    public double IconRotation => Shape.RotationDegrees;

    public IReadOnlyList<DivinityShapePreviewTileViewModel> Tiles { get; }

    public RelayCommand SelectCommand { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}

/// <summary>神格词缀候选项 / 已选项的统一包装（普通神格天赋、核心天赋或冥王天赋点）。</summary>
public sealed class DivinityAffixChoiceViewModel
{
    public DivinityAffixChoiceViewModel(DivinitySlateTalentDefinition talent)
    {
        ArgumentNullException.ThrowIfNull(talent);
        Id = talent.Id;
        Text = talent.Text;
        Cap = talent.Cap;
        Talent = talent;
        IsCore = talent.IsCore;
        CoreLevel = talent.CoreLevel;
        KindLabel = talent.IsCore
            ? talent.CoreLevel switch
            {
                1 => "核心·一级",
                2 => "核心·二级",
                _ => "核心",
            }
            : talent.KindShortName;
        SourceLabel = !string.IsNullOrWhiteSpace(talent.BoardName)
            ? talent.BoardName
            : !string.IsNullOrWhiteSpace(talent.GroupName)
                ? talent.GroupName
                : talent.CategoryName;
    }

    public DivinityAffixChoiceViewModel(NetherKingDivinityAffixDefinition affix)
    {
        ArgumentNullException.ThrowIfNull(affix);
        Id = affix.Id;
        Text = affix.Text;
        Cap = affix.Cap;
        NetherAffix = affix;
        KindLabel = affix.KindShortName;
        SourceLabel = "冥王天赋点";
    }

    public DivinityAffixChoiceViewModel(
        DivinityCopyDirection direction,
        string sourceLabel = "星星蛾火",
        string? text = null)
    {
        CopyDirection = direction;
        Id = direction.ChoiceId();
        Text = text ?? direction.EffectText();
        KindLabel = "方向";
        SourceLabel = sourceLabel;
    }

    public string Id { get; }

    public string Text { get; }

    public int? Cap { get; }

    public bool HasCap => Cap is not null;

    public string CapText => Cap is null ? string.Empty : $"神格生效上限：{Cap}";

    public string KindLabel { get; }

    public string SourceLabel { get; }

    public bool IsCore { get; }

    public int? CoreLevel { get; }

    public bool IsNetherKingAffix => NetherAffix is not null;

    public bool IsCopyDirection => CopyDirection is not null;

    public DivinityCopyDirection? CopyDirection { get; }

    public DivinitySlateTalentDefinition? Talent { get; }

    public NetherKingDivinityAffixDefinition? NetherAffix { get; }

    /// <summary>转为 Core 层引用，供复制结算 / 后续计算使用。</summary>
    public DivinityAffixReference ToReference()
    {
        if (CopyDirection is DivinityCopyDirection direction)
        {
            return DivinityAffixReference.ForDirection(direction, SourceLabel, Text);
        }

        if (NetherAffix is not null)
        {
            return DivinityAffixReference.ForNether(NetherAffix);
        }

        if (Talent is not null)
        {
            return DivinityAffixReference.ForTalent(Talent);
        }

        throw new InvalidOperationException($"词条 {Id} 缺少底层引用。");
    }

    public override string ToString() => Text;
}

/// <summary>词条编辑弹窗中的一个槽位。</summary>
public sealed class DivinitySlateAffixSlotViewModel : ObservableObject
{
    private DivinityAffixChoiceViewModel? _choice;

    public DivinitySlateAffixSlotViewModel(int index, string label, string hint)
    {
        Index = index;
        Label = label;
        Hint = hint;
    }

    public int Index { get; }

    public string Label { get; }

    public string Hint { get; }

    public DivinityAffixChoiceViewModel? Choice
    {
        get => _choice;
        private set
        {
            if (SetProperty(ref _choice, value))
            {
                OnPropertyChanged(nameof(SelectedText));
                OnPropertyChanged(nameof(HasSelection));
            }
        }
    }

    public bool HasSelection => Choice is not null;

    public string SelectedText => Choice is null ? "未选择" : Choice.Text.Replace('\n', ' ');

    public void SetChoice(DivinityAffixChoiceViewModel? choice) => Choice = choice;
}

/// <summary>审判位置调整弹窗中的一个候选（“缺哪一格”）。</summary>
public sealed class DivinityJudgmentPositionOptionViewModel : ObservableObject
{
    private bool _isSelected;

    public DivinityJudgmentPositionOptionViewModel(int index, string label, Action<int> onSelect)
    {
        Index = index;
        Label = label;
        SelectCommand = new RelayCommand(() => onSelect(Index));
    }

    public int Index { get; }

    public string Label { get; }

    public RelayCommand SelectCommand { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}


/// <summary>一条展示用的已选 / 已复制词条。</summary>
public sealed class DivinityAffixLineViewModel
{
    public DivinityAffixLineViewModel(
        string label,
        string kindLabel,
        string text,
        string metaText,
        string statusText,
        string capText,
        bool isCopied,
        bool isIneffective)
    {
        Label = label;
        KindLabel = kindLabel;
        Text = text;
        MetaText = metaText;
        StatusText = statusText;
        CapText = capText;
        IsCopied = isCopied;
        IsIneffective = isIneffective;
    }

    /// <summary>槽位名称，如「天赋词缀 1」「复制方向」「复制」。</summary>
    public string Label { get; }

    public string KindLabel { get; }

    public string Text { get; }

    public string MetaText { get; }

    public string StatusText { get; }

    public string CapText { get; }

    public bool HasCap => !string.IsNullOrWhiteSpace(CapText);

    public bool HasStatus => !string.IsNullOrWhiteSpace(StatusText);

    public bool IsCopied { get; }

    public bool IsIneffective { get; }
}

/// <summary>“已装备词条”明细中的一块石板；点击「编辑词条」打开与棋盘一致的词条编辑弹窗。</summary>
public sealed class DivinityEquippedSlateGroupViewModel
{
    public DivinityEquippedSlateGroupViewModel(
        string title,
        string subtitle,
        ImageSource? icon,
        IReadOnlyList<DivinityAffixLineViewModel> lines,
        string emptyText,
        DivinityPlacedSlate placement,
        bool canEditAffixes,
        Action<DivinityEquippedSlateGroupViewModel> onEditAffixes,
        Action<DivinityEquippedSlateGroupViewModel> onRemove,
        IReadOnlyList<DivinityJudgmentPositionOptionViewModel> judgmentOptions)
    {
        Title = title;
        Subtitle = subtitle;
        Icon = icon;
        Lines = lines;
        EmptyText = emptyText;
        Placement = placement;
        CanEditAffixes = canEditAffixes;
        JudgmentOptions = judgmentOptions;
        EditAffixesCommand = new RelayCommand(() => onEditAffixes(this));
        RemovePlacementCommand = new RelayCommand(() => onRemove(this));
    }

    public string PlacementId => Placement.InstanceId;

    public DivinityPlacedSlate Placement { get; }

    public string Title { get; }

    public string Subtitle { get; }

    public ImageSource? Icon { get; }

    public IReadOnlyList<DivinityAffixLineViewModel> Lines { get; }

    public string EmptyText { get; }

    public bool HasLines => Lines.Count > 0;

    public bool ShowEmptyText => Lines.Count == 0;

    public bool CanEditAffixes { get; }

    public bool CanAdjustJudgment => JudgmentOptions.Count > 0;

    public IReadOnlyList<DivinityJudgmentPositionOptionViewModel> JudgmentOptions { get; }

    public RelayCommand EditAffixesCommand { get; }

    public RelayCommand RemovePlacementCommand { get; }
}


/// <summary>
/// 棋盘的 36 个 6×6 网格位置（其中 24 个是黑色可放置格，其余 12 个隐藏）。
/// 已放置石板采用 tlidb 物品卡样式：纵向渐变底（顶 #303030 → 底品质色）、右上 / 左下圆角、
/// 底部品质色条与格内石板图标；不再显示文字字样。
/// </summary>
public sealed class DivinityBoardCellViewModel
{
    public DivinityBoardCellViewModel(
        int row,
        int column,
        bool isBoardCell,
        Brush background,
        Brush borderBrush,
        string toolTipText,
        Action<int, int> onClick,
        Thickness? borderThickness = null,
        Thickness? cellMargin = null,
        CornerRadius? cornerRadius = null,
        Brush? bottomBarBrush = null,
        bool showsBottomBar = false,
        CornerRadius? bottomBarCornerRadius = null)
    {
        Row = row;
        Column = column;
        IsBoardCell = isBoardCell;
        Background = background;
        BorderBrush = borderBrush;
        ToolTipText = toolTipText;
        Visibility = isBoardCell ? Visibility.Visible : Visibility.Collapsed;
        // 占多格的石板与同石板相邻的一侧：不画边框、不留缝、去圆角，使格子连成一个整体色块。
        BorderThickness = borderThickness ?? new Thickness(1.2);
        CellMargin = cellMargin ?? new Thickness(2.5);
        CornerRadius = cornerRadius ?? new CornerRadius(4);
        BottomBarBrush = bottomBarBrush ?? System.Windows.Media.Brushes.Transparent;
        ShowsBottomBar = showsBottomBar;
        BottomBarCornerRadius = bottomBarCornerRadius ?? new CornerRadius(0);
        Command = new RelayCommand(_ =>
        {
            if (isBoardCell)
            {
                onClick(row, column);
            }
        });
    }

    public int Row { get; }

    public int Column { get; }

    public bool IsBoardCell { get; }

    public Visibility Visibility { get; }

    public Brush Background { get; }

    public Brush BorderBrush { get; }

    /// <summary>逐侧边框厚度（与同石板相邻的一侧为 0）。</summary>
    public Thickness BorderThickness { get; }

    /// <summary>逐侧外边距（与同石板相邻的一侧为 0，使相邻格贴合）。</summary>
    public Thickness CellMargin { get; }

    /// <summary>逐角圆角（tlidb 物品卡只保留右上 / 左下圆角）。</summary>
    public CornerRadius CornerRadius { get; }

    /// <summary>底部品质色条画刷（仅石板最下方一行的格子显示）。</summary>
    public Brush BottomBarBrush { get; }

    /// <summary>是否显示底部品质色条（石板最下方一行）。</summary>
    public bool ShowsBottomBar { get; }

    /// <summary>底部品质色条圆角（左下角格保留左下圆角）。</summary>
    public CornerRadius BottomBarCornerRadius { get; }

    public string ToolTipText { get; }

    public RelayCommand Command { get; }
}

/// <summary>
/// 已放置石板的图标叠层（不拦截鼠标）：图标裁掉透明留白后按石板占用形状铺满整块
/// （L / T 等形状的彩色部分刚好覆盖占用的格子；旋转形状绕中心旋转对齐）。
/// </summary>
public sealed class DivinityBoardIconViewModel
{
    public DivinityBoardIconViewModel(double left, double top, double width, double height, double rotation, ImageSource icon)
    {
        Left = left;
        Top = top;
        Width = width;
        Height = height;
        Rotation = rotation;
        Icon = icon;
    }

    /// <summary>图标（未旋转时）左上角在 528 × 528 棋盘中的坐标。</summary>
    public double Left { get; }

    public double Top { get; }

    /// <summary>图标（未旋转时）的绘制宽度；旋转 90° / 270° 时为旋转后包围盒的高。</summary>
    public double Width { get; }

    public double Height { get; }

    /// <summary>绕图标中心顺时针旋转角度（0 / 90 / 180 / 270）。</summary>
    public double Rotation { get; }

    public ImageSource Icon { get; }
}

/// <summary>神格石板 / 棋盘格配色（按六神、传奇、冥王与空位区分）。</summary>
public static class DivinitySlatePalette
{
    private static readonly Dictionary<string, Brush> BorderBrushes = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Brush> BackgroundBrushes = new(StringComparer.Ordinal);

    public static readonly Brush EmptyBackground = Hex("#0E141D");
    public static readonly Brush EmptyBorder = Hex("#263245");
    public static readonly Brush SelectedBorder = Hex("#FFE0A0");
    public static readonly Brush InvalidPreviewBorder = Hex("#FF6B6B");
    public static readonly Brush SelectedBackground = Hex("#223044");
    public static readonly Brush JudgmentMarkerBorder = Hex("#8B6FD6");

    // tlidb 物品卡（#Item）品质底色：非传奇 = quality1 灰，传奇 = quality100 橙；冥王沿用紫色系。
    public static readonly Brush NonLegendaryCardBar = Hex("#FFFFFF");
    public static readonly Brush LegendaryCardBar = Hex("#F5BE75");
    public static readonly Brush NetherCardBar = Hex("#C9B6FF");

    // 拖动预览格：有效为金色半透明、无效为红色半透明。
    public static readonly Brush PreviewValidBackground = Translucent("#E8C26A", 0x55);
    public static readonly Brush PreviewInvalidBackground = Translucent("#FF6B6B", 0x55);

    private static readonly Brush NonLegendaryCardBorder = Hex("#C9CDD6");
    private static readonly Brush LegendaryCardBorder = Hex("#F5BE75");
    private static readonly Brush NetherCardBorder = Hex("#A695FF");

    static DivinitySlatePalette()
    {
        Add("hunting", "#1F3D36", "#4E8C78");
        Add("deception", "#332A4D", "#7C69B8");
        Add("knowledge", "#1D3554", "#4A7EB5");
        Add("war", "#4A2624", "#B56760");
        Add("machines", "#3E341B", "#AD8A45");
        Add("might", "#4A3018", "#B47435");
        Add("legendary", "#4B3E1C", "#D8B45B");
        Add("judgment", "#2B2A5A", "#8174D6");
        Add("contamination", "#2B2A5A", "#8174D6");
        Add("banishment", "#2B2A5A", "#8174D6");
        Add("nether", "#2B2A5A", "#8174D6");
    }

    public static Brush BackgroundBrush(DivinitySlateKind kind, string categoryId)
    {
        string key = Key(kind, categoryId);
        return BackgroundBrushes.TryGetValue(key, out Brush? brush) ? brush : EmptyBackground;
    }

    public static Brush BorderBrush(DivinitySlateKind kind, string categoryId)
    {
        string key = Key(kind, categoryId);
        return BorderBrushes.TryGetValue(key, out Brush? brush) ? brush : EmptyBorder;
    }

    /// <summary>
    /// 同一块石板某一格的底色：跨整块连续的纵向渐变（顶 #303030 → 底品质色）。
    /// 使用绝对坐标映射与「距块顶 / 整块高度」计算起止点，使各格拼起来是一条渐变而非逐格重复。
    /// </summary>
    /// <param name="kind">石板类别（决定底部品质色）。</param>
    /// <param name="rowsFromTop">当前格距石板最上一行的行数（0 起）。</param>
    /// <param name="blockRows">石板占用的总行数。</param>
    public static Brush CardCellBackground(DivinitySlateKind kind, int rowsFromTop, int blockRows)
    {
        const double cellSize = 88.0;
        Color bottom = kind switch
        {
            DivinitySlateKind.Legendary => Color.FromRgb(0xDD, 0x6E, 0x25),
            DivinitySlateKind.NetherKing => Color.FromRgb(0x6A, 0x4F, 0xC7),
            _ => Color.FromRgb(0xB8, 0xB8, 0xB8),
        };
        var brush = new LinearGradientBrush
        {
            MappingMode = BrushMappingMode.Absolute,
            StartPoint = new Point(0, -rowsFromTop * cellSize),
            EndPoint = new Point(0, (blockRows - rowsFromTop) * cellSize),
        };
        brush.GradientStops.Add(new GradientStop(Color.FromRgb(0x30, 0x30, 0x30), 0));
        brush.GradientStops.Add(new GradientStop(bottom, 1));
        brush.Freeze();
        return brush;
    }

    /// <summary>棋盘石板格子底部品质色条。</summary>
    public static Brush CardBar(DivinitySlateKind kind) => kind switch
    {
        DivinitySlateKind.Legendary => LegendaryCardBar,
        DivinitySlateKind.NetherKing => NetherCardBar,
        _ => NonLegendaryCardBar,
    };

    /// <summary>棋盘石板格子常态描边。</summary>
    public static Brush CardBorder(DivinitySlateKind kind) => kind switch
    {
        DivinitySlateKind.Legendary => LegendaryCardBorder,
        DivinitySlateKind.NetherKing => NetherCardBorder,
        _ => NonLegendaryCardBorder,
    };

    private static string Key(DivinitySlateKind kind, string categoryId) => kind switch
    {
        DivinitySlateKind.NonLegendary => categoryId,
        DivinitySlateKind.Legendary => "legendary",
        DivinitySlateKind.NetherKing => categoryId,
        _ => "unknown",
    };

    private static void Add(string key, string background, string border)
    {
        BackgroundBrushes[key] = Hex(background);
        BorderBrushes[key] = Hex(border);
    }

    private static Brush Hex(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    private static Brush Translucent(string hex, byte alpha)
    {
        Color color = (Color)ColorConverter.ConvertFromString(hex);
        var brush = new SolidColorBrush(Color.FromArgb(alpha, color.R, color.G, color.B));
        brush.Freeze();
        return brush;
    }
}