using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using TorchlightBuild.App.Services;
using TorchlightBuild.Core.Talents;

namespace TorchlightBuild.App.ViewModels;

/// <summary>天赋树节点状态（当前仅用于布局占位：已点亮 / 未点亮）。</summary>
public enum TalentNodeState
{
    /// <summary>已点亮（青色光环 + 右上星芒）。</summary>
    Lit,

    /// <summary>未点亮（灰色）。</summary>
    Locked,
}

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

    /// <summary>流派标签（如「单手武器 · 护甲」）。</summary>
    public string TagsText => string.Join(" · ", Board.Tags);

    /// <summary>进阶板的传承关系（传承 / 侍者）；基础板为空。</summary>
    public string RelationText => Board.Relation;

    /// <summary>悬停提示：名称、所属 / 属性、标签、简介与可放入的槽位。</summary>
    public string ToolTipText => Board.IsGod
        ? $"{Board.Name}\n主要属性：{Board.PrimaryAttribute} · 标签：{TagsText}\n{Board.Flavor}\n（仅 1 号天赋板可选择「……之神」）"
        : $"{Board.Name}（{Board.Relation}）\n{Board.Summary}\n标签：{TagsText}\n{Board.Flavor}";

    public ICommand SelectCommand { get; }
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
/// 「天赋」页：按游戏内天赋板界面还原 —— 左侧「总览 + 4 个天赋板槽位 + 新神的造像」。
/// <para>
/// 玩家共有 4 个天赋板槽位（<see cref="TalentRules.SlotCount"/>）：点击某个空槽位后，右侧显示「选择任意一个天赋板」——
/// <b>1 号槽位只能从 6 块「……之神」基础板中选择</b>（每块板下方展示其对应的 4 块进阶板徽记）；
/// <b>2 ~ 4 号槽位从 24 块进阶板中选择</b>（按所属之神分 6 列，排除「新神」「冥王」）。
/// 选定后右侧显示该天赋板的节点树（顶部「重选 / 清空」可清空当前槽位重新选择）。
/// </para>
/// <para>
/// 当前**仅还原布局与视觉状态**（与技能页相同）：天赋树数据、加点逻辑与词条库尚未接入，
/// 节点、连线、点数均为静态占位。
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

    private int _activeSlotIndex;

    public TalentViewModel()
        : this(TalentDatabase.Default)
    {
    }

    public TalentViewModel(TalentDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);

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

        // ---------- 左侧 4 个天赋板槽位（初始全部为空，默认选中 1 号槽位 → 显示 6 块「……之神」） ----------
        Slots = Enumerable.Range(0, TalentRules.SlotCount)
            .Select(i => new TalentSlotViewModel(i, OnSlotSelected))
            .ToList();
        _activeSlotIndex = 0;
        Slots[0].IsSelected = true;

        // ---------- 天赋板节点树（占位数据，参照游戏内「知识之神」天赋板） ----------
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

        // 7 列（对应刻度 0 / 3 / 6 / 9 / 12 / 15 / 18）× 6 行；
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

        MedallionA = AssetImages.TraitIcon("1100021.png");
        MedallionB = AssetImages.TraitIcon("1320001.png");

        ReselectCommand = new RelayCommand(ClearActiveSlot);
        ClearCommand = new RelayCommand(ClearActiveSlot);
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

    /// <summary>当前槽位为空且为 1 号槽位 → 显示 6 块「……之神」选择界面。</summary>
    public bool ShowGodPicker => ActiveSlot.IsEmpty && TalentRules.IsGodSlot(ActiveSlot.Number);

    /// <summary>当前槽位为空且为 2 ~ 4 号槽位 → 显示 24 块进阶板选择界面。</summary>
    public bool ShowAdvancedPicker => ActiveSlot.IsEmpty && !TalentRules.IsGodSlot(ActiveSlot.Number);

    /// <summary>当前槽位已选择天赋板 → 显示该天赋板的节点树。</summary>
    public bool ShowBoardTree => !ActiveSlot.IsEmpty;

    /// <summary>选择界面底部提示文案。</summary>
    public string PickerHint => "选择任意一个天赋板";

    /// <summary>进阶板选择界面左侧的说明文案（提示当前为第几号槽位）。</summary>
    public string AdvancedPickerHint => $"为 {ActiveSlot.Number} 号天赋板选择进阶天赋板";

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

    /// <summary>节点树顶部头像 / 背景立绘：当前天赋板的头像。</summary>
    public ImageSource? ActiveAvatar => ActiveBoard?.Avatar;

    /// <summary>顶部两枚已加点数徽章（蓝 / 紫）。</summary>
    public ImageSource? MedallionA { get; }

    public ImageSource? MedallionB { get; }

    /// <summary>「当前天赋板已加 24 点天赋」说明文案。</summary>
    public string AddedPointsText => "当前天赋板已加24点天赋";

    public string MedallionAPoints => "12";

    public string MedallionBPoints => "24";

    /// <summary>「重选」：清空当前槽位已选的天赋板，回到选择界面。</summary>
    public ICommand ReselectCommand { get; }

    /// <summary>「清空」：清空当前槽位已选的天赋板，回到选择界面。</summary>
    public ICommand ClearCommand { get; }

    private static double ColumnX(int column) => FirstColumnX + ColumnSpacing * column;

    private static double RowY(int row) => FirstRowY + RowSpacing * row;

    /// <summary>点击左侧某个槽位：切换高亮；空槽位显示选择界面，已选槽位显示其节点树。</summary>
    private void OnSlotSelected(TalentSlotViewModel slot)
    {
        _activeSlotIndex = slot.Index;
        foreach (TalentSlotViewModel item in Slots)
        {
            item.IsSelected = ReferenceEquals(item, slot);
        }

        RaiseStateChanged();
    }

    /// <summary>在选择界面点击某块天赋板：按槽位规则装入当前槽位（1 号槽位只能「……之神」，其余槽位只能进阶板）。</summary>
    private void OnBoardSelected(TalentBoardViewModel board)
    {
        TalentSlotViewModel slot = ActiveSlot;
        bool godSlot = TalentRules.IsGodSlot(slot.Number);
        if (godSlot != board.IsGod)
        {
            return;
        }

        slot.Board = board;
        RaiseStateChanged();
    }

    private void ClearActiveSlot()
    {
        if (ActiveSlot.Board is null)
        {
            return;
        }

        ActiveSlot.Board = null;
        RaiseStateChanged();
    }

    private void RaiseStateChanged()
    {
        OnPropertyChanged(nameof(ActiveSlot));
        OnPropertyChanged(nameof(ActiveBoard));
        OnPropertyChanged(nameof(ShowGodPicker));
        OnPropertyChanged(nameof(ShowAdvancedPicker));
        OnPropertyChanged(nameof(ShowBoardTree));
        OnPropertyChanged(nameof(ActiveAvatar));
        OnPropertyChanged(nameof(AdvancedPickerHint));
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
