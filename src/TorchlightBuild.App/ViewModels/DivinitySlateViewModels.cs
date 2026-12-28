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

/// <summary>“已装备词条”明细中的一块石板；展开明细后可直接在卡片内切换槽位、搜索并安装 / 清空词条、移除石板或调整审判位置。</summary>
public sealed class DivinityEquippedSlateGroupViewModel : ObservableObject
{
    private readonly IReadOnlyList<DivinitySlateAffixSlotRule> _rules;
    private readonly Func<DivinityPlacedSlate, DivinitySlateAffixSlotRule, string, IReadOnlyList<DivinityAffixChoiceViewModel>> _candidateProvider;
    private readonly Func<DivinityEquippedSlateGroupViewModel, int, DivinityAffixChoiceViewModel, string?> _onInstall;
    private readonly Action<DivinityEquippedSlateGroupViewModel, int> _onClearSlot;
    private readonly Action<DivinityEquippedSlateGroupViewModel> _onRemove;
    private readonly Action<DivinityEquippedSlateGroupViewModel> _onOpenModalEditor;

    private bool _isEditorOpen;
    private DivinitySlateAffixSlotViewModel? _activeSlot;
    private string _searchText;
    private IReadOnlyList<DivinityAffixChoiceViewModel> _candidates = Array.Empty<DivinityAffixChoiceViewModel>();
    private string _message;

    public DivinityEquippedSlateGroupViewModel(
        string title,
        string subtitle,
        ImageSource? icon,
        IReadOnlyList<DivinityAffixLineViewModel> lines,
        string emptyText,
        DivinityPlacedSlate placement,
        IReadOnlyList<DivinitySlateAffixSlotRule> rules,
        IReadOnlyList<DivinityAffixChoiceViewModel?> selections,
        Func<DivinityPlacedSlate, DivinitySlateAffixSlotRule, string, IReadOnlyList<DivinityAffixChoiceViewModel>> candidateProvider,
        Func<DivinityEquippedSlateGroupViewModel, int, DivinityAffixChoiceViewModel, string?> onInstall,
        Action<DivinityEquippedSlateGroupViewModel, int> onClearSlot,
        Action<DivinityEquippedSlateGroupViewModel> onRemove,
        Action<DivinityEquippedSlateGroupViewModel> onOpenModalEditor,
        IReadOnlyList<DivinityJudgmentPositionOptionViewModel> judgmentOptions,
        bool initialEditorOpen = false,
        int? initialActiveSlotIndex = null,
        string initialSearchText = "",
        string initialMessage = "")
    {
        Title = title;
        Subtitle = subtitle;
        Icon = icon;
        Lines = lines;
        EmptyText = emptyText;
        Placement = placement;
        _rules = rules ?? Array.Empty<DivinitySlateAffixSlotRule>();
        _candidateProvider = candidateProvider;
        _onInstall = onInstall;
        _onClearSlot = onClearSlot;
        _onRemove = onRemove;
        _onOpenModalEditor = onOpenModalEditor;
        JudgmentOptions = judgmentOptions ?? Array.Empty<DivinityJudgmentPositionOptionViewModel>();

        var slots = new List<DivinitySlateAffixSlotViewModel>(_rules.Count);
        for (int i = 0; i < _rules.Count; i++)
        {
            var slot = new DivinitySlateAffixSlotViewModel(_rules[i].Index, _rules[i].Label, _rules[i].Hint);
            slot.SetChoice(i < selections.Count ? selections[i] : null);
            slots.Add(slot);
        }

        Slots = slots;
        _isEditorOpen = initialEditorOpen && CanEditAffixes;
        _activeSlot = Slots.FirstOrDefault(s => initialActiveSlotIndex is int idx && s.Index == idx)
            ?? Slots.FirstOrDefault();
        _searchText = initialSearchText ?? string.Empty;
        _message = initialMessage ?? string.Empty;

        ToggleEditorCommand = new RelayCommand(() => IsEditorOpen = !IsEditorOpen);
        ClearActiveSlotCommand = new RelayCommand(
            () =>
            {
                if (ActiveSlot is null) return;
                Message = string.Empty;
                _onClearSlot(this, ActiveSlot.Index);
            },
            () => ActiveSlot?.HasSelection == true);
        InstallCandidateCommand = new RelayCommand(
            param =>
            {
                if (param is DivinityAffixChoiceViewModel choice && ActiveSlot is not null)
                {
                    Message = _onInstall(this, ActiveSlot.Index, choice) ?? string.Empty;
                }
            });
        RemovePlacementCommand = new RelayCommand(() => _onRemove(this));
        OpenModalEditorCommand = new RelayCommand(() => _onOpenModalEditor(this));

        if (_isEditorOpen)
        {
            ReloadCandidates();
        }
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

    public bool CanEditAffixes => _rules.Count > 0;

    public bool CanAdjustJudgment => JudgmentOptions.Count > 0;

    public IReadOnlyList<DivinityJudgmentPositionOptionViewModel> JudgmentOptions { get; }

    public IReadOnlyList<DivinitySlateAffixSlotViewModel> Slots { get; }

    public DivinitySlateAffixSlotViewModel? ActiveSlot
    {
        get => _activeSlot;
        set
        {
            if (SetProperty(ref _activeSlot, value))
            {
                OnPropertyChanged(nameof(ActiveSlotLabel));
                OnPropertyChanged(nameof(ActiveSlotHint));
                ClearActiveSlotCommand.RaiseCanExecuteChanged();
                ReloadCandidates();
            }
        }
    }

    public string ActiveSlotLabel => ActiveSlot?.Label ?? string.Empty;

    public string ActiveSlotHint => ActiveSlot?.Hint ?? string.Empty;

    public bool IsEditorOpen
    {
        get => _isEditorOpen;
        set
        {
            if (!CanEditAffixes && value)
            {
                return;
            }

            if (SetProperty(ref _isEditorOpen, value))
            {
                OnPropertyChanged(nameof(EditorToggleText));
                if (value)
                {
                    ActiveSlot ??= Slots.FirstOrDefault();
                    ReloadCandidates();
                }
                else
                {
                    Candidates = Array.Empty<DivinityAffixChoiceViewModel>();
                    Message = string.Empty;
                }
            }
        }
    }

    public string EditorToggleText => IsEditorOpen ? "收起编辑 ▴" : "编辑词条 ▾";

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value ?? string.Empty))
            {
                ReloadCandidates();
            }
        }
    }

    public IReadOnlyList<DivinityAffixChoiceViewModel> Candidates
    {
        get => _candidates;
        private set
        {
            if (SetProperty(ref _candidates, value))
            {
                OnPropertyChanged(nameof(CandidateCountText));
                OnPropertyChanged(nameof(HasNoCandidates));
            }
        }
    }

    public string CandidateCountText => $"显示 {Candidates.Count} 条候选";

    public bool HasNoCandidates => IsEditorOpen && Candidates.Count == 0;

    public string Message
    {
        get => _message;
        private set => SetProperty(ref _message, value);
    }

    public RelayCommand ToggleEditorCommand { get; }

    public RelayCommand ClearActiveSlotCommand { get; }

    public RelayCommand InstallCandidateCommand { get; }

    public RelayCommand RemovePlacementCommand { get; }

    public RelayCommand OpenModalEditorCommand { get; }

    private void ReloadCandidates()
    {
        if (!_isEditorOpen || ActiveSlot is null || ActiveSlot.Index < 0 || ActiveSlot.Index >= _rules.Count)
        {
            Candidates = Array.Empty<DivinityAffixChoiceViewModel>();
            return;
        }

        Candidates = _candidateProvider(Placement, _rules[ActiveSlot.Index], SearchText.Trim());
        OnPropertyChanged(nameof(HasNoCandidates));
    }
}


/// <summary>棋盘的 36 个 6×6 网格位置（其中 24 个是黑色可放置格，其余 12 个隐藏）。</summary>
public sealed class DivinityBoardCellViewModel
{
    public DivinityBoardCellViewModel(
        int row,
        int column,
        bool isBoardCell,
        Brush background,
        Brush borderBrush,
        Brush glyphBrush,
        string glyph,
        string toolTipText,
        Action<int, int> onClick)
    {
        Row = row;
        Column = column;
        IsBoardCell = isBoardCell;
        Background = background;
        BorderBrush = borderBrush;
        GlyphBrush = glyphBrush;
        DisplayGlyph = glyph;
        ToolTipText = toolTipText;
        Visibility = isBoardCell ? Visibility.Visible : Visibility.Collapsed;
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

    public Brush GlyphBrush { get; }

    public string DisplayGlyph { get; }

    public string ToolTipText { get; }

    public RelayCommand Command { get; }
}

/// <summary>神格石板 / 棋盘格配色（按六神、传奇、冥王与空位区分）。</summary>
public static class DivinitySlatePalette
{
    private static readonly Dictionary<string, Brush> BorderBrushes = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Brush> BackgroundBrushes = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Brush> GlyphBrushes = new(StringComparer.Ordinal);

    public static readonly Brush EmptyBackground = Hex("#0E141D");
    public static readonly Brush EmptyBorder = Hex("#263245");
    public static readonly Brush EmptyGlyph = Hex("#8C96AB");
    public static readonly Brush SelectedBorder = Hex("#FFE0A0");
    public static readonly Brush InvalidPreviewBorder = Hex("#FF6B6B");
    public static readonly Brush SelectedBackground = Hex("#223044");
    public static readonly Brush JudgmentMarkerBorder = Hex("#8B6FD6");

    static DivinitySlatePalette()
    {
        Add("hunting", "#1F3D36", "#4E8C78", "#B7F1DB");
        Add("deception", "#332A4D", "#7C69B8", "#DCCBFF");
        Add("knowledge", "#1D3554", "#4A7EB5", "#BED9FF");
        Add("war", "#4A2624", "#B56760", "#FFD0C9");
        Add("machines", "#3E341B", "#AD8A45", "#FFE0A6");
        Add("might", "#4A3018", "#B47435", "#FFD3A8");
        Add("legendary", "#4B3E1C", "#D8B45B", "#FFF1C4");
        Add("judgment", "#2B2A5A", "#8174D6", "#D8D5FF");
        Add("contamination", "#2B2A5A", "#8174D6", "#D8D5FF");
        Add("banishment", "#2B2A5A", "#8174D6", "#D8D5FF");
        Add("nether", "#2B2A5A", "#8174D6", "#D8D5FF");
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

    public static Brush GlyphBrush(DivinitySlateKind kind, string categoryId)
    {
        string key = Key(kind, categoryId);
        return GlyphBrushes.TryGetValue(key, out Brush? brush) ? brush : EmptyGlyph;
    }

    private static string Key(DivinitySlateKind kind, string categoryId) => kind switch
    {
        DivinitySlateKind.NonLegendary => categoryId,
        DivinitySlateKind.Legendary => "legendary",
        DivinitySlateKind.NetherKing => categoryId,
        _ => "unknown",
    };

    private static void Add(string key, string background, string border, string glyph)
    {
        BackgroundBrushes[key] = Hex(background);
        BorderBrushes[key] = Hex(border);
        GlyphBrushes[key] = Hex(glyph);
    }

    private static Brush Hex(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
}
