using System.Windows;
using System.Windows.Media;
using TorchlightBuild.App.Services;
using TorchlightBuild.Core;
using TorchlightBuild.Core.Divinities;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 「神格摆放」：24 格【新神的造像】棋盘。
/// 选择区为「大类 → 天赋 / 种类 / 类型」级联下拉，形状改为点击按钮弹出图形卡片（格子示意图 + 旋转图标）选择；放置后可点击棋盘石板移除或编辑词条。
/// 神格词条数据来自 DivinitySlateDatabase（非传奇 / 核心天赋）与 NetherKingDivinityDatabase（冥王 116 条）。
/// </summary>
public sealed class DivinitySlatesViewModel : ObservableObject
{
    private sealed class SelectedSlateInfo
    {
        public DivinitySlateKind Kind { get; init; }
        public string SlateId { get; init; } = string.Empty;
        public string DisplayName { get; init; } = string.Empty;
        public string Subtitle { get; init; } = string.Empty;
        public string Icon { get; init; } = string.Empty;
        public bool IconIsNether { get; init; }
        public ImageSource? IconSource { get; init; }
        public string CategoryId { get; init; } = string.Empty;
        public DivinitySlateShape Shape { get; init; } = null!;
        public IReadOnlyList<string> EffectLines { get; init; } = Array.Empty<string>();
        public int? EffectCap { get; init; }
        public string CapText { get; init; } = string.Empty;
        public string AffixSummary { get; init; } = string.Empty;
        public string Hint { get; init; } = string.Empty;
        public bool IsJudgment { get; init; }
        public IReadOnlyList<DivinitySlateAffixSlotRule> AffixRules { get; init; } = Array.Empty<DivinitySlateAffixSlotRule>();
    }

    private readonly BuildState _state;
    private readonly DivinitySlateDatabase _database;
    private readonly NetherKingDivinityDatabase _netherDatabase;
    private DivinitySlateBoard Board => _state.DivinitySlates.Board;
    private readonly Dictionary<string, List<DivinityAffixChoiceViewModel?>> _affixSelections = new(StringComparer.Ordinal);
    private readonly List<DivinitySelectOptionViewModel> _categories;
    private readonly List<DivinitySelectOptionViewModel> _affixSummaryCategories;

    private IReadOnlyList<DivinitySelectOptionViewModel> _subtypes = Array.Empty<DivinitySelectOptionViewModel>();
    private IReadOnlyList<DivinitySelectOptionViewModel> _shapeOptions = Array.Empty<DivinitySelectOptionViewModel>();
    private DivinitySelectOptionViewModel _selectedCategory;
    private DivinitySelectOptionViewModel _selectedAffixSummaryCategory;
    private DivinitySelectOptionViewModel? _selectedSubtype;
    private DivinitySelectOptionViewModel? _selectedShape;
    private SelectedSlateInfo? _selectedInfo;

    private IReadOnlyList<DivinityBoardCellViewModel> _boardCells = Array.Empty<DivinityBoardCellViewModel>();
    private IReadOnlyList<DivinityBoardIconViewModel> _boardIcons = Array.Empty<DivinityBoardIconViewModel>();
    private IReadOnlyList<DivinityBoardCellViewModel> _dragPreviewCells = Array.Empty<DivinityBoardCellViewModel>();
    private DivinityPlacedSlate? _dragPlacement;
    private int _dragOriginalRow;
    private int _dragOriginalColumn;
    private int _dragTargetRow;
    private int _dragTargetColumn;
    private bool _dragTargetValid;
    private string _dragMessage = string.Empty;
    private string _statusText = "选择大类、天赋 / 种类与形状后，点击棋盘黑色空格放置。";
    private bool _isAffixSummaryExpanded;
    private IReadOnlyList<DivinityEquippedSlateGroupViewModel> _affixSummaryGroups = Array.Empty<DivinityEquippedSlateGroupViewModel>();
    private string _affixSummaryEmptyText = "尚未装备神格石板。";
    private bool _isEquippedDetailOpen;
    private IReadOnlyList<DivinityEquippedSlateGroupViewModel> _equippedDetailGroups = Array.Empty<DivinityEquippedSlateGroupViewModel>();
    private string _equippedDetailSummaryText = string.Empty;

    private bool _isShapePickerOpen;
    private IReadOnlyList<DivinityShapeOptionCardViewModel> _shapeCards = Array.Empty<DivinityShapeOptionCardViewModel>();

    private bool _isActionModalOpen;
    private DivinityPlacedSlate? _actionPlacement;
    private string _actionMessage = string.Empty;
    private IReadOnlyList<DivinityJudgmentPositionOptionViewModel> _judgmentPositionOptions = Array.Empty<DivinityJudgmentPositionOptionViewModel>();
    private IReadOnlyList<DivinityAffixLineViewModel> _actionAffixLines = Array.Empty<DivinityAffixLineViewModel>();
    private string _actionAffixEmptyText = "尚未选择或复制词条";

    private bool _isAffixEditorOpen;
    private DivinityPlacedSlate? _editingPlacement;
    private IReadOnlyList<DivinitySlateAffixSlotViewModel> _affixSlots = Array.Empty<DivinitySlateAffixSlotViewModel>();
    private DivinitySlateAffixSlotViewModel? _activeAffixSlot;
    private IReadOnlyList<DivinityAffixChoiceViewModel> _affixCandidates = Array.Empty<DivinityAffixChoiceViewModel>();
    private DivinityAffixChoiceViewModel? _selectedAffixCandidate;
    private string _affixSearch = string.Empty;
    private string _affixEditorMessage = string.Empty;

    public DivinitySlatesViewModel()
        : this(new BuildState())
    {
    }

    public DivinitySlatesViewModel(BuildState state)
        : this(state, DivinitySlateDatabase.Default, NetherKingDivinityDatabase.Default)
    {
    }

    public DivinitySlatesViewModel(BuildState state, DivinitySlateDatabase database, NetherKingDivinityDatabase netherDatabase)
    {
        _state = state ?? throw new ArgumentNullException(nameof(state));
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _netherDatabase = netherDatabase ?? throw new ArgumentNullException(nameof(netherDatabase));

        _categories = new List<DivinitySelectOptionViewModel>
        {
            new("nonlegendary", "非传奇神格石板", DivinitySlateKind.NonLegendary),
            new("legendary", "传奇神格石板", DivinitySlateKind.Legendary),
            new("nether", "冥王神格石板", DivinitySlateKind.NetherKing),
        };
        _selectedCategory = _categories[0];
        _affixSummaryCategories = new List<DivinitySelectOptionViewModel>
        {
            new("all", "全部已装备石板"),
            new("nonlegendary", "非传奇神格"),
            new("legendary", "传奇神格"),
            new("nether", "冥王神格"),
        };
        _selectedAffixSummaryCategory = _affixSummaryCategories[0];

        ClearBoardCommand = new RelayCommand(ClearBoard);
        ToggleAffixSummaryCommand = new RelayCommand(() => IsAffixSummaryExpanded = !IsAffixSummaryExpanded);
        OpenEquippedDetailCommand = new RelayCommand(OpenEquippedDetail);
        CloseEquippedDetailCommand = new RelayCommand(() => IsEquippedDetailOpen = false);
        PlaceJudgmentCommand = new RelayCommand(TryPlaceSelectedJudgment);
        CloseActionModalCommand = new RelayCommand(CloseActionModal);
        RemoveActionPlacementCommand = new RelayCommand(RemoveActionPlacement);
        OpenAffixEditorCommand = new RelayCommand(OpenAffixEditor, () => ActionCanEditAffixes);
        CloseAffixEditorCommand = new RelayCommand(CloseAffixEditor);
        ClearActiveAffixSlotCommand = new RelayCommand(ClearActiveAffixSlot);
        OpenShapePickerCommand = new RelayCommand(OpenShapePicker);
        CloseShapePickerCommand = new RelayCommand(CloseShapePicker);
        InstallAffixCommand = new RelayCommand(parameter =>
        {
            if (parameter is DivinityAffixChoiceViewModel choice)
            {
                TryInstallAffix(choice);
            }
        });

        RebuildSubtypes();
        RebuildShapeOptions();
        RebuildSelectedInfo();
        RefreshBoardCells();
    }

    // ==================== 页面回调：主页面区域 ====================

    public IReadOnlyList<DivinitySelectOptionViewModel> Categories => _categories;

    public IReadOnlyList<DivinitySelectOptionViewModel> Subtypes => _subtypes;

    public IReadOnlyList<DivinitySelectOptionViewModel> ShapeOptions => _shapeOptions;

    public DivinitySelectOptionViewModel SelectedCategory
    {
        get => _selectedCategory;
        set
        {
            if (value is not null && SetProperty(ref _selectedCategory, value))
            {
                OnPropertyChanged(nameof(SubtypeLabel));
                RebuildSubtypes();
                RebuildShapeOptions();
                RebuildSelectedInfo();
                RefreshBoardCells();
            }
        }
    }

    public DivinitySelectOptionViewModel? SelectedSubtype
    {
        get => _selectedSubtype;
        set
        {
            if (value is null)
            {
                return;
            }

            if (SetProperty(ref _selectedSubtype, value))
            {
                RebuildShapeOptions();
                RebuildSelectedInfo();
                RefreshBoardCells();
            }
        }
    }

    public DivinitySelectOptionViewModel? SelectedShape
    {
        get => _selectedShape;
        set
        {
            if (value is null)
            {
                return;
            }

            if (SetProperty(ref _selectedShape, value))
            {
                RefreshShapeCardSelection();
                RebuildSelectedInfo();
                RefreshBoardCells();
            }
        }
    }

    /// <summary>形状选择弹窗是否打开（点击形状按钮弹出图形卡片列表，替代原下拉框）。</summary>
    public bool IsShapePickerOpen
    {
        get => _isShapePickerOpen;
        private set => SetProperty(ref _isShapePickerOpen, value);
    }

    /// <summary>弹窗内的形状卡片（含格子示意图与石板图标）。</summary>
    public IReadOnlyList<DivinityShapeOptionCardViewModel> ShapeCards
    {
        get => _shapeCards;
        private set => SetProperty(ref _shapeCards, value);
    }

    public string ShapePickerTitle => $"选择神格形状 · {_selectedCategory.DisplayText}";

    public string ShapePickerSubtitle =>
        $"{(_selectedSubtype is null ? string.Empty : _selectedSubtype.DisplayText + " · ")}共 {ShapeCards.Count} 种形状可选";

    public RelayCommand OpenShapePickerCommand { get; }

    public RelayCommand CloseShapePickerCommand { get; }

    public string SubtypeLabel => _selectedCategory.Value switch
    {
        DivinitySlateKind.NonLegendary => "对应天赋",
        DivinitySlateKind.Legendary => "传奇种类",
        DivinitySlateKind.NetherKing => "冥王类型",
        _ => "细分",
    };

    public IReadOnlyList<DivinityBoardCellViewModel> BoardCells => _boardCells;

    /// <summary>已放置石板的图标（tlidb 物品卡样式：只显示图标，不再显示文字字样）。</summary>
    public IReadOnlyList<DivinityBoardIconViewModel> BoardIcons => _boardIcons;


    /// <summary>拖动已放置石板时的 6×6 预览格（不改变实际棋盘，松手时才提交 / 退回）。</summary>
    public IReadOnlyList<DivinityBoardCellViewModel> DragPreviewCells => _dragPreviewCells;

    public string BoardSummaryText => $"已放置 {Board.PlacementCount} 块 · 占用 {Board.UsedCellCount} / {Board.CellCount} 格";

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public RelayCommand ClearBoardCommand { get; }

    public RelayCommand PlaceJudgmentCommand { get; }

    // ==================== 当前选择详情 ====================

    public string DetailTitle => _selectedInfo?.DisplayName ?? string.Empty;

    public string DetailSubtitle => _selectedInfo?.Subtitle ?? string.Empty;

    public ImageSource? DetailIcon => _selectedInfo?.IconSource;

    /// <summary>预览图顺时针旋转角度（来自形状的 _r1/_r2/_r3 旋转后缀；左右镜像型使用各自的原图标）。</summary>
    public double DetailIconRotation => _selectedInfo?.Shape.RotationDegrees ?? 0;

    public IReadOnlyList<string> DetailLines => _selectedInfo?.EffectLines ?? Array.Empty<string>();

    public string DetailCapText => _selectedInfo?.CapText ?? string.Empty;

    public string DetailAffixSummary => _selectedInfo?.AffixSummary ?? string.Empty;

    public string DetailHint => _selectedInfo?.Hint ?? string.Empty;

    public bool IsJudgmentSelected => _selectedInfo?.IsJudgment == true;

    public int SelectedAffixSlotCount => _selectedInfo?.AffixRules.Count ?? 0;

    // ==================== 点击石板后的操作弹窗 ====================

    public bool IsActionModalOpen
    {
        get => _isActionModalOpen;
        private set => SetProperty(ref _isActionModalOpen, value);
    }

    public string ActionTitle => _actionPlacement?.DisplayName ?? string.Empty;

    public string ActionSubtitle => _actionPlacement is null
        ? string.Empty
        : $"{_actionPlacement.Kind.ShortName()} · {_actionPlacement.Shape.Name}";

    public ImageSource? ActionIcon => _actionPlacement is null
        ? null
        : ActionPlacementIcon(_actionPlacement);

    public IReadOnlyList<string> ActionLines => _actionPlacement?.EffectLines ?? Array.Empty<string>();

    public string ActionCapText
    {
        get
        {
            if (_actionPlacement is null)
            {
                return string.Empty;
            }

            if (_actionPlacement.EffectCap is int cap)
            {
                return $"该神格石板生效上限：{cap}";
            }

            return _actionPlacement.Kind == DivinitySlateKind.Legendary
                ? "该页未标注该神格石板生效上限"
                : _actionPlacement.Kind == DivinitySlateKind.NetherKing
                    ? "每名角色最多安装 1 枚"
                    : "最高 5 条天赋词缀";
        }
    }

    public string ActionAffixSummary
    {
        get
        {
            if (_actionPlacement is null)
            {
                return string.Empty;
            }

            IReadOnlyList<DivinitySlateAffixSlotRule> rules = RulesFor(_actionPlacement);
            if (rules.Count == 0)
            {
                return "复制类效果：词条由相邻石板决定";
            }

            int filled = FilledAffixCount(_actionPlacement.InstanceId);
            return $"词条 {filled} / {rules.Count}";
        }
    }

    public bool ActionCanEditAffixes => _actionPlacement is not null && RulesFor(_actionPlacement).Count > 0;

    public bool ActionCanAdjustJudgment => _actionPlacement is { Kind: DivinitySlateKind.NetherKing, CategoryId: NetherKingDivinityTypeIds.Judgment };

    public string ActionShapeText => _actionPlacement is null ? string.Empty : $"当前形状：{_actionPlacement.Shape.Name}";

    public string ActionMessage
    {
        get => _actionMessage;
        private set => SetProperty(ref _actionMessage, value);
    }

    public IReadOnlyList<DivinityJudgmentPositionOptionViewModel> JudgmentPositionOptions => _judgmentPositionOptions;

    public RelayCommand CloseActionModalCommand { get; }

    public RelayCommand RemoveActionPlacementCommand { get; }

    public RelayCommand OpenAffixEditorCommand { get; }

    public IReadOnlyList<DivinityAffixLineViewModel> ActionAffixLines => _actionAffixLines;

    public bool HasActionAffixLines => _actionAffixLines.Count > 0;

    public string ActionAffixEmptyText => _actionAffixEmptyText;

    // ==================== 已装备词条总览 ====================

    public IReadOnlyList<DivinitySelectOptionViewModel> AffixSummaryCategories => _affixSummaryCategories;

    public DivinitySelectOptionViewModel SelectedAffixSummaryCategory
    {
        get => _selectedAffixSummaryCategory;
        set
        {
            if (value is not null && SetProperty(ref _selectedAffixSummaryCategory, value))
            {
                RefreshAffixSummary();
            }
        }
    }

    public bool IsAffixSummaryExpanded
    {
        get => _isAffixSummaryExpanded;
        set
        {
            if (SetProperty(ref _isAffixSummaryExpanded, value))
            {
                OnPropertyChanged(nameof(AffixSummaryToggleText));
                RefreshAffixSummary();
            }
        }
    }

    public string AffixSummaryToggleText => IsAffixSummaryExpanded ? "收起明细 ▴" : "展开明细 ▾";

    public RelayCommand ToggleAffixSummaryCommand { get; }

    public IReadOnlyList<DivinityEquippedSlateGroupViewModel> AffixSummaryGroups => _affixSummaryGroups;

    public bool HasAffixSummaryGroups => _affixSummaryGroups.Count > 0;

    public string AffixSummaryEmptyText => _affixSummaryEmptyText;

    public string AffixSummaryHintText => "点击卡片右上角「编辑词条」会弹出与左侧棋盘一致的词条编辑弹窗进行修改。含复制效果：核心天赋不可复制；复制后达到神格生效上限的词条仍显示，但标记为已复制但无效。";

    // ==================== 新神的造像 · 查看明细弹窗 ====================

    /// <summary>「新神的造像」标题右侧「查看明细」弹窗是否打开。</summary>
    public bool IsEquippedDetailOpen
    {
        get => _isEquippedDetailOpen;
        private set => SetProperty(ref _isEquippedDetailOpen, value);
    }

    /// <summary>已装备神格石板分组（全部，不受右侧「已装备词条」分类筛选影响）。</summary>
    public IReadOnlyList<DivinityEquippedSlateGroupViewModel> EquippedDetailGroups => _equippedDetailGroups;

    public bool HasEquippedDetailGroups => _equippedDetailGroups.Count > 0;

    public string EquippedDetailSummaryText
    {
        get => _equippedDetailSummaryText;
        private set => SetProperty(ref _equippedDetailSummaryText, value);
    }

    public RelayCommand OpenEquippedDetailCommand { get; }

    public RelayCommand CloseEquippedDetailCommand { get; }

    private void OpenEquippedDetail()
    {
        RefreshAffixSummary();
        IsEquippedDetailOpen = true;
    }

    // ==================== 词条编辑弹窗 ====================

    public bool IsAffixEditorOpen
    {
        get => _isAffixEditorOpen;
        private set => SetProperty(ref _isAffixEditorOpen, value);
    }

    public string AffixEditorTitle => _editingPlacement?.DisplayName ?? string.Empty;

    public string AffixEditorSubtitle
    {
        get
        {
            if (_editingPlacement is null)
            {
                return string.Empty;
            }

            return $"{_editingPlacement.Kind.ShortName()} · {_editingPlacement.Shape.Name}";
        }
    }

    public IReadOnlyList<DivinitySlateAffixSlotViewModel> AffixSlots
    {
        get => _affixSlots;
        private set => SetProperty(ref _affixSlots, value);
    }

    public DivinitySlateAffixSlotViewModel? ActiveAffixSlot
    {
        get => _activeAffixSlot;
        set
        {
            if (SetProperty(ref _activeAffixSlot, value))
            {
                _selectedAffixCandidate = null;
                AffixEditorMessage = string.Empty;
                OnPropertyChanged(nameof(SelectedAffixCandidate));
                RefreshAffixCandidates();
            }
        }
    }

    public string AffixSearch
    {
        get => _affixSearch;
        set
        {
            if (SetProperty(ref _affixSearch, value ?? string.Empty))
            {
                AffixEditorMessage = string.Empty;
                RefreshAffixCandidates();
            }
        }
    }

    public IReadOnlyList<DivinityAffixChoiceViewModel> AffixCandidates
    {
        get => _affixCandidates;
        private set
        {
            if (SetProperty(ref _affixCandidates, value))
            {
                OnPropertyChanged(nameof(AffixCandidateCountText));
                OnPropertyChanged(nameof(HasNoAffixCandidates));
            }
        }
    }

    public DivinityAffixChoiceViewModel? SelectedAffixCandidate
    {
        get => _selectedAffixCandidate;
        set
        {
            if (value is null)
            {
                _selectedAffixCandidate = null;
                OnPropertyChanged(nameof(SelectedAffixCandidate));
                return;
            }

            // 候选列表单击即安装；安装后清空选择，便于继续点选 / 切换槽位。
            _selectedAffixCandidate = null;
            OnPropertyChanged(nameof(SelectedAffixCandidate));
            TryInstallAffix(value);
        }
    }

    public string AffixCandidateCountText => $"显示 {AffixCandidates.Count} 条";

    public bool HasNoAffixCandidates => AffixCandidates.Count == 0;

    public string AffixEditorMessage
    {
        get => _affixEditorMessage;
        private set => SetProperty(ref _affixEditorMessage, value);
    }

    public RelayCommand CloseAffixEditorCommand { get; }

    public RelayCommand ClearActiveAffixSlotCommand { get; }

    public RelayCommand InstallAffixCommand { get; }

    // ==================== 级联选择 ====================

    private void RebuildSubtypes()
    {
        var options = new List<DivinitySelectOptionViewModel>();
        switch (_selectedCategory.Value)
        {
            case DivinitySlateKind.NonLegendary:
                foreach (DivinitySlateTypeDefinition type in _database.NonLegendaryTypes)
                {
                    options.Add(new DivinitySelectOptionViewModel(type.Id, type.Name, type));
                }

                break;
            case DivinitySlateKind.Legendary:
                foreach (DivinityLegendarySlateDefinition slate in _database.LegendarySlates)
                {
                    options.Add(new DivinitySelectOptionViewModel(slate.Id, slate.Name, slate));
                }

                break;
            case DivinitySlateKind.NetherKing:
                foreach (DivinityNetherKingTypeSummary summary in _database.NetherKingTypes)
                {
                    options.Add(new DivinitySelectOptionViewModel(summary.Id, summary.Name, summary));
                }

                break;
        }

        _subtypes = options;
        _selectedSubtype = options.FirstOrDefault();
        OnPropertyChanged(nameof(Subtypes));
        OnPropertyChanged(nameof(SelectedSubtype));
    }

    private void RebuildShapeOptions()
    {
        var options = new List<DivinitySelectOptionViewModel>();
        DivinitySlateKind kind = (DivinitySlateKind)_selectedCategory.Value!;
        switch (kind)
        {
            case DivinitySlateKind.NonLegendary when _selectedSubtype?.Value is DivinitySlateTypeDefinition type:
            {
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (DivinitySlateBaseShape baseShape in type.Shapes)
                {
                    DivinitySlateShape? baseShapeData = _database.FindShape(baseShape.ShapeId);
                    if (baseShapeData is null)
                    {
                        continue;
                    }

                    foreach (DivinitySlateShape shape in DivinitySlateShapeRotations.UniqueRotations(baseShapeData))
                    {
                        string key = string.Join(";", shape.Cells
                            .OrderBy(c => c.Row)
                            .ThenBy(c => c.Column)
                            .Select(c => $"{c.Row},{c.Column}"));
                        if (!seen.Add(key))
                        {
                            continue;
                        }

                        string name = $"{baseShape.ShapeId} · {shape.Name}";
                        options.Add(new DivinitySelectOptionViewModel($"{type.Id}:{baseShape.ShapeId}:{shape.Id}", name, shape));
                    }
                }

                break;
            }
            case DivinitySlateKind.Legendary when _selectedSubtype?.Value is DivinityLegendarySlateDefinition slate:
                foreach (DivinitySlateShape shape in DivinitySlateShapeRotations.UniqueRotations(slate.Shape))
                {
                    options.Add(new DivinitySelectOptionViewModel($"{slate.Id}:{shape.Id}", shape.Name, shape));
                }

                break;
            case DivinitySlateKind.NetherKing when _selectedSubtype?.Value is DivinityNetherKingTypeSummary summary:
                foreach (DivinitySlateShape shape in DivinityNetherSlateShapes.ShapesFor(summary.Id))
                {
                    options.Add(new DivinitySelectOptionViewModel($"{summary.Id}:{shape.Id}", shape.Name, shape));
                }

                break;
        }

        _shapeOptions = options;
        int defaultIndex = 0;
        if (kind == DivinitySlateKind.NetherKing
            && _selectedSubtype?.Key == NetherKingDivinityTypeIds.Judgment
            && options.Count > DivinityNetherSlateShapes.DefaultJudgmentShapeIndex)
        {
            defaultIndex = DivinityNetherSlateShapes.DefaultJudgmentShapeIndex;
        }

        _selectedShape = options.Count > defaultIndex ? options[defaultIndex] : options.FirstOrDefault();
        OnPropertyChanged(nameof(ShapeOptions));
        OnPropertyChanged(nameof(SelectedShape));
        RebuildShapeCards();
        OnPropertyChanged(nameof(ShapePickerTitle));
        OnPropertyChanged(nameof(ShapePickerSubtitle));
    }

    private void RebuildShapeCards()
    {
        Brush tileBackground = DivinitySlatePalette.EmptyBackground;
        Brush tileBorder = DivinitySlatePalette.EmptyBorder;
        ImageSource? typeIcon = null;

        switch (_selectedCategory.Value)
        {
            case DivinitySlateKind.NonLegendary when _selectedSubtype?.Value is DivinitySlateTypeDefinition type:
                tileBackground = DivinitySlatePalette.BackgroundBrush(DivinitySlateKind.NonLegendary, type.Id);
                tileBorder = DivinitySlatePalette.BorderBrush(DivinitySlateKind.NonLegendary, type.Id);
                typeIcon = AssetImages.DivinitySlateIcon(type.Icon);
                break;
            case DivinitySlateKind.Legendary when _selectedSubtype?.Value is DivinityLegendarySlateDefinition slate:
                tileBackground = DivinitySlatePalette.BackgroundBrush(DivinitySlateKind.Legendary, "legendary");
                tileBorder = DivinitySlatePalette.BorderBrush(DivinitySlateKind.Legendary, "legendary");
                typeIcon = AssetImages.DivinitySlateIcon(slate.Icon);
                break;
            case DivinitySlateKind.NetherKing when _selectedSubtype?.Value is DivinityNetherKingTypeSummary summary:
                tileBackground = DivinitySlatePalette.BackgroundBrush(DivinitySlateKind.NetherKing, summary.Id);
                tileBorder = DivinitySlatePalette.BorderBrush(DivinitySlateKind.NetherKing, summary.Id);
                typeIcon = AssetImages.DivinityIcon(summary.Icon);
                break;
        }

        var cards = new List<DivinityShapeOptionCardViewModel>(_shapeOptions.Count);
        foreach (DivinitySelectOptionViewModel option in _shapeOptions)
        {
            if (option.Value is not DivinitySlateShape shape)
            {
                continue;
            }

            ImageSource? icon = typeIcon;
            if (_selectedCategory.Value is DivinitySlateKind.NonLegendary
                && _selectedSubtype?.Value is DivinitySlateTypeDefinition type
                && type.Shapes.FirstOrDefault(s =>
                    s.ShapeId == shape.Id || shape.Id.StartsWith(s.ShapeId + "_r", StringComparison.Ordinal)) is DivinitySlateBaseShape baseShape
                && !string.IsNullOrEmpty(baseShape.Icon))
            {
                icon = AssetImages.DivinitySlateIcon(baseShape.Icon);
            }

            cards.Add(new DivinityShapeOptionCardViewModel(
                option, shape, icon, tileBackground, tileBorder, ChooseShapeCard));
        }

        ShapeCards = cards;
        RefreshShapeCardSelection();
    }

    private void RefreshShapeCardSelection()
    {
        foreach (DivinityShapeOptionCardViewModel card in ShapeCards)
        {
            card.IsSelected = ReferenceEquals(card.Option, _selectedShape);
        }
    }

    private void OpenShapePicker()
    {
        if (_shapeOptions.Count == 0)
        {
            return;
        }

        IsShapePickerOpen = true;
        RefreshShapeCardSelection();
    }

    private void CloseShapePicker() => IsShapePickerOpen = false;

    private void ChooseShapeCard(DivinitySelectOptionViewModel option)
    {
        SelectedShape = option;
        IsShapePickerOpen = false;
        StatusText = $"已选择形状：{option.DisplayText}（点击棋盘黑色空格放置）。";
    }

    private void RebuildSelectedInfo()
    {
        SelectedSlateInfo? info = null;
        if (_selectedSubtype is not null && _selectedShape?.Value is DivinitySlateShape shape)
        {
            switch (_selectedCategory.Value)
            {
                case DivinitySlateKind.NonLegendary when _selectedSubtype.Value is DivinitySlateTypeDefinition type:
                {
                    DivinitySlateBaseShape? baseShape = type.Shapes.FirstOrDefault(s =>
                        s.ShapeId == shape.Id || shape.Id.StartsWith(s.ShapeId + "_r", StringComparison.Ordinal));
                    string icon = baseShape?.Icon ?? type.Icon;
                    var lines = new List<string>
                    {
                        $"占 {shape.CellCount} 格 · {shape.Name}（{shape.Id}）",
                        $"对应天赋页：{type.GodName}（{type.Attribute}）",
                        $"天赋池：小型 {type.SmallTalentCount} / 中型 {type.MediumTalentCount} / 传奇中型 {type.LegendaryMediumTalentCount}",
                        "最高 5 条天赋词缀；放置后点击棋盘石板编辑词条。",
                    };
                    info = new SelectedSlateInfo
                    {
                        Kind = DivinitySlateKind.NonLegendary,
                        SlateId = type.Id,
                        DisplayName = type.Name,
                        Subtitle = $"{type.Attribute} · {shape.Name}",
                        Icon = icon,
                        IconSource = AssetImages.DivinitySlateIcon(icon),
                        CategoryId = type.Id,
                        Shape = shape,
                        EffectLines = lines,
                        CapText = "最高 5 条天赋词缀",
                        AffixSummary = "词条槽位 5 · 放置后可编辑",
                        Hint = "点击棋盘黑色空格放置；形状左上角为落点。",
                        AffixRules = DivinitySlateAffixRules.ForNonLegendary(type.Id),
                    };
                    break;
                }
                case DivinitySlateKind.Legendary when _selectedSubtype.Value is DivinityLegendarySlateDefinition slate:
                {
                    IReadOnlyList<DivinitySlateAffixSlotRule> rules = DivinitySlateAffixRules.ForLegendary(slate.Id);
                    info = new SelectedSlateInfo
                    {
                        Kind = DivinitySlateKind.Legendary,
                        SlateId = slate.Id,
                        DisplayName = slate.Name,
                        Subtitle = $"{slate.ShapeName} · 当前 {shape.CellCount} 格",
                        Icon = slate.Icon,
                        IconSource = AssetImages.DivinitySlateIcon(slate.Icon),
                        CategoryId = "legendary",
                        Shape = shape,
                        EffectLines = slate.Effects,
                        EffectCap = slate.EffectCap,
                        CapText = slate.EffectCap is null ? "该页未标注该神格石板生效上限" : $"该神格石板生效上限：{slate.EffectCap}",
                        AffixSummary = rules.Count == 0 ? "复制类效果：词条由相邻石板决定" : $"词条槽位 {rules.Count} · 放置后可编辑",
                        Hint = rules.Count == 0
                            ? "点击棋盘黑色空格放置；效果由相邻石板决定。"
                            : "点击棋盘黑色空格放置；放置后点击石板编辑词条。",
                        AffixRules = rules,
                    };
                    break;
                }
                case DivinitySlateKind.NetherKing when _selectedSubtype.Value is DivinityNetherKingTypeSummary summary:
                {
                    NetherKingDivinityTypeDefinition? nether = _netherDatabase.FindType(summary.Id);
                    bool judgment = summary.Id == NetherKingDivinityTypeIds.Judgment;
                    IReadOnlyList<DivinitySlateAffixSlotRule> rules = DivinitySlateAffixRules.ForNetherKing();
                    var lines = new List<string>();
                    if (nether is not null)
                    {
                        lines.Add(nether.Description);
                        if (nether.Effects.Count > 0)
                        {
                            lines.Add($"放逐效果分支：{nether.Effects.Count} 个");
                        }
                    }

                    lines.Add("3 个孔位可编辑冥王天赋点（116 条）。");

                    info = new SelectedSlateInfo
                    {
                        Kind = DivinitySlateKind.NetherKing,
                        SlateId = summary.Id,
                        DisplayName = nether?.Name ?? summary.Name,
                        Subtitle = $"{summary.ShortName} · {shape.CellCount} 格",
                        Icon = nether?.Icon ?? summary.Icon,
                        IconIsNether = true,
                        IconSource = AssetImages.DivinityIcon(nether?.Icon ?? summary.Icon),
                        CategoryId = summary.Id,
                        Shape = shape,
                        EffectLines = lines,
                        CapText = "每名角色最多安装 1 枚",
                        AffixSummary = "词条槽位 3 · 冥王天赋点",
                        Hint = judgment
                            ? $"审判固定在四个标记位置中的三个（当前缺：{shape.Name}）；点击标记格或「放置审判」放置，放置后可点击石板调整缺格。"
                            : "点击棋盘黑色空格放置；锚点为形状左上角。",
                        IsJudgment = judgment,
                        AffixRules = rules,
                    };
                    break;
                }
            }
        }

        _selectedInfo = info;
        OnPropertyChanged(nameof(DetailTitle));
        OnPropertyChanged(nameof(DetailSubtitle));
        OnPropertyChanged(nameof(DetailIcon));
        OnPropertyChanged(nameof(DetailIconRotation));
        OnPropertyChanged(nameof(DetailLines));
        OnPropertyChanged(nameof(DetailCapText));
        OnPropertyChanged(nameof(DetailAffixSummary));
        OnPropertyChanged(nameof(DetailHint));
        OnPropertyChanged(nameof(IsJudgmentSelected));
        OnPropertyChanged(nameof(SelectedAffixSlotCount));
    }

    // ==================== 棋盘 ====================

    /// <summary>鼠标按住已放置石板时进入拖动；空格的点击仍交给原有放置逻辑。</summary>
    public bool BeginSlateDrag(int row, int column)
    {
        if (_isActionModalOpen || _isAffixEditorOpen || _isShapePickerOpen)
        {
            return false;
        }

        if (!DivinityBoardLayout.Contains(row, column))
        {
            return false;
        }

        DivinityPlacedSlate? placement = Board.GetPlacementAt(row, column);
        if (placement is null)
        {
            return false;
        }

        _dragPlacement = placement;
        _dragOriginalRow = placement.AnchorRow;
        _dragOriginalColumn = placement.AnchorColumn;
        _dragTargetRow = placement.AnchorRow;
        _dragTargetColumn = placement.AnchorColumn;
        _dragTargetValid = false;
        _dragMessage = string.Empty;
        if (_dragPreviewCells.Count > 0)
        {
            _dragPreviewCells = Array.Empty<DivinityBoardCellViewModel>();
            OnPropertyChanged(nameof(DragPreviewCells));
        }

        return true;
    }

    /// <summary>拖动移动时更新预览；只计算目标格并检查越界 / 重叠，不改动已提交棋盘。</summary>
    public void UpdateSlateDrag(int deltaRow, int deltaColumn)
    {
        if (_dragPlacement is null)
        {
            return;
        }

        _dragTargetRow = _dragOriginalRow + deltaRow;
        _dragTargetColumn = _dragOriginalColumn + deltaColumn;
        _dragTargetValid = Board.CanMove(
            _dragPlacement.InstanceId,
            _dragTargetRow,
            _dragTargetColumn,
            out string? reason);
        _dragMessage = reason ?? string.Empty;

        IReadOnlyList<DivinityBoardCell> targetCells = _dragPlacement.Shape.At(_dragTargetRow, _dragTargetColumn);
        _dragPreviewCells = BuildDragPreviewCells(_dragPlacement, targetCells, _dragTargetValid);
        OnPropertyChanged(nameof(DragPreviewCells));
    }

    /// <summary>松手提交：目标有效则直接移动并保留词缀；重叠 / 越界则保持原位并提示。</summary>
    public void EndSlateDrag()
    {
        if (_dragPlacement is null)
        {
            ClearSlateDrag();
            return;
        }

        DivinityPlacedSlate placement = _dragPlacement;
        int targetRow = _dragTargetRow;
        int targetColumn = _dragTargetColumn;
        bool targetValid = _dragTargetValid;
        string message = _dragMessage;

        if (!targetValid)
        {
            ClearSlateDrag();
            StatusText = $"{(string.IsNullOrWhiteSpace(message) ? "目标位置不可用。" : message)} 已退回原位。";
            return;
        }

        if (Board.TryMove(placement.InstanceId, targetRow, targetColumn, out string? moveReason))
        {
            ClearSlateDrag();
            StatusText = $"已将「{placement.DisplayName}」移动到新位置。";
            RefreshBoardCells();
            NotifyBoardChanged();
        }
        else
        {
            ClearSlateDrag();
            StatusText = $"{(moveReason ?? "无法移动到该位置。")} 已退回原位。";
        }
    }

    public void CancelSlateDrag() => ClearSlateDrag();

    /// <summary>没有发生拖动时按普通点击处理（打开操作弹窗）。</summary>
    public void HandleBoardCellClick(int row, int column) => OnBoardCellClicked(row, column);

    private void ClearSlateDrag()
    {
        _dragPlacement = null;
        _dragTargetValid = false;
        _dragMessage = string.Empty;
        if (_dragPreviewCells.Count > 0)
        {
            _dragPreviewCells = Array.Empty<DivinityBoardCellViewModel>();
            OnPropertyChanged(nameof(DragPreviewCells));
        }
    }

    private static IReadOnlyList<DivinityBoardCellViewModel> BuildDragPreviewCells(
        DivinityPlacedSlate placement,
        IReadOnlyList<DivinityBoardCell> targetCells,
        bool valid)
    {
        var targetSet = new HashSet<DivinityBoardCell>(targetCells);
        Brush background = valid ? DivinitySlatePalette.PreviewValidBackground : DivinitySlatePalette.PreviewInvalidBackground;
        Brush border = valid ? DivinitySlatePalette.SelectedBorder : DivinitySlatePalette.InvalidPreviewBorder;

        var cells = new List<DivinityBoardCellViewModel>(36);
        for (int row = 0; row < 6; row++)
        {
            for (int column = 0; column < 6; column++)
            {
                bool preview = targetSet.Contains(new DivinityBoardCell(row, column));
                (Thickness borderThickness, Thickness margin, CornerRadius corners) = ConnectedCellMetrics(
                    (r, c) => targetSet.Contains(new DivinityBoardCell(r, c)), row, column, 2);
                cells.Add(new DivinityBoardCellViewModel(
                    row,
                    column,
                    preview,
                    preview ? background : System.Windows.Media.Brushes.Transparent,
                    border,
                    string.Empty,
                    static (_, _) => { },
                    borderThickness,
                    margin,
                    corners));
            }
        }

        return cells;
    }

    /// <summary>
    /// 计算棋盘格的连接外观：与同一块石板相邻的一侧不画边框、不留缝、内角去圆角，
    /// 使占多格的石板渲染为一个连续色块；外缘保留边框与圆角。
    /// </summary>
    /// <param name="sameSlateAt">判断指定格是否属于同一块石板（越界返回 false）。</param>
    /// <param name="row">当前格行号。</param>
    /// <param name="column">当前格列号。</param>
    /// <param name="thickness">外缘边框厚度（选中态可加粗）。</param>
    private static (Thickness Border, Thickness Margin, CornerRadius Corners) ConnectedCellMetrics(
        Func<int, int, bool> sameSlateAt, int row, int column, double thickness = 1.2)
    {
        bool up = sameSlateAt(row - 1, column);
        bool down = sameSlateAt(row + 1, column);
        bool left = sameSlateAt(row, column - 1);
        bool right = sameSlateAt(row, column + 1);
        const double gap = 2.5;

        var border = new Thickness(left ? 0 : thickness, up ? 0 : thickness, right ? 0 : thickness, down ? 0 : thickness);
        var margin = new Thickness(left ? 0 : gap, up ? 0 : gap, right ? 0 : gap, down ? 0 : gap);
        var corners = new CornerRadius(
            up || left ? 0 : 4,
            up || right ? 0 : 4,
            down || right ? 0 : 4,
            down || left ? 0 : 4);
        return (border, margin, corners);
    }

    private void OnBoardCellClicked(int row, int column)
    {
        if (!DivinityBoardLayout.Contains(row, column))
        {
            return;
        }

        DivinityPlacedSlate? existing = Board.GetPlacementAt(row, column);
        if (existing is not null)
        {
            OpenActionModal(existing);
            return;
        }

        TryPlaceSelected(row, column);
    }

    private void TryPlaceSelectedJudgment()
    {
        if (_selectedInfo is null || !_selectedInfo.IsJudgment)
        {
            return;
        }

        TryPlaceSelected(DivinityNetherSlateShapes.JudgmentAnchor.Row, DivinityNetherSlateShapes.JudgmentAnchor.Column);
    }

    private void TryPlaceSelected(int clickRow, int clickColumn)
    {
        SelectedSlateInfo? info = _selectedInfo;
        if (info is null)
        {
            StatusText = "请先选择神格石板。";
            return;
        }

        if (info.Kind == DivinitySlateKind.NetherKing
            && Board.Placements.Any(p => p.Kind == DivinitySlateKind.NetherKing))
        {
            StatusText = "每名角色最多安装 1 枚冥王神格；先移除棋盘上的冥王神格后再放置。";
            return;
        }

        if (info.Kind == DivinitySlateKind.Legendary
            && info.EffectCap is int effectCap
            && Board.Placements.Count(p => p.Kind == DivinitySlateKind.Legendary && p.SlateId == info.SlateId) >= effectCap)
        {
            StatusText = $"「{info.DisplayName}」该神格石板生效上限为 {effectCap}，无法继续放置。";
            return;
        }

        int anchorRow = info.IsJudgment ? DivinityNetherSlateShapes.JudgmentAnchor.Row : clickRow;
        int anchorColumn = info.IsJudgment ? DivinityNetherSlateShapes.JudgmentAnchor.Column : clickColumn;

        var request = new DivinitySlatePlacementRequest
        {
            Kind = info.Kind,
            SlateId = info.SlateId,
            DisplayName = info.DisplayName,
            Icon = info.Icon,
            Shape = info.Shape,
            EffectLines = info.EffectLines,
            EffectCap = info.EffectCap,
            CategoryId = info.CategoryId,
        };

        if (!Board.TryPlace(request, anchorRow, anchorColumn, out DivinityPlacedSlate? placed, out string? reason) || placed is null)
        {
            StatusText = reason ?? "无法放置这块神格石板。";
            return;
        }

        _affixSelections[placed.InstanceId] = Enumerable.Repeat<DivinityAffixChoiceViewModel?>(null, info.AffixRules.Count).ToList();
        for (int i = 0; i < info.AffixRules.Count; i++)
        {
            _state.DivinitySlates.SetSelection(placed.InstanceId, i, null);
        }
        StatusText = $"已放置「{placed.DisplayName}」{placed.Shape.Name}，占用 {placed.Cells.Count} 格。点击棋盘石板可编辑词条或移除。";
        RefreshBoardCells();
        NotifyBoardChanged();
    }

    private void OpenActionModal(DivinityPlacedSlate placement)
    {
        _isAffixEditorOpen = false;
        _editingPlacement = null;
        _actionPlacement = placement;
        ActionMessage = string.Empty;
        _isActionModalOpen = true;
        DivinityBoardAffixResolution resolution = BuildAffixResolution();
        DivinitySlateAffixResolution? slateResolution = resolution.Slates
            .FirstOrDefault(s => string.Equals(s.Placement.InstanceId, placement.InstanceId, StringComparison.Ordinal));
        _actionAffixLines = BuildAffixLines(placement, slateResolution);
        _actionAffixEmptyText = _actionAffixLines.Count > 0 ? string.Empty : AffixEmptyTextForPlacement(placement);
        RebuildJudgmentPositionOptions();
        OnPropertyChanged(nameof(IsActionModalOpen));
        OnPropertyChanged(nameof(ActionTitle));
        OnPropertyChanged(nameof(ActionSubtitle));
        OnPropertyChanged(nameof(ActionIcon));
        OnPropertyChanged(nameof(ActionLines));
        OnPropertyChanged(nameof(ActionCapText));
        OnPropertyChanged(nameof(ActionAffixSummary));
        OnPropertyChanged(nameof(ActionCanEditAffixes));
        OnPropertyChanged(nameof(ActionCanAdjustJudgment));
        OnPropertyChanged(nameof(ActionShapeText));
        OnPropertyChanged(nameof(ActionMessage));
        OnPropertyChanged(nameof(JudgmentPositionOptions));
        OnPropertyChanged(nameof(ActionAffixLines));
        OnPropertyChanged(nameof(HasActionAffixLines));
        OnPropertyChanged(nameof(ActionAffixEmptyText));
        OpenAffixEditorCommand.RaiseCanExecuteChanged();
        RefreshBoardCells();
    }

    private void CloseActionModal()
    {
        _isActionModalOpen = false;
        _actionPlacement = null;
        ActionMessage = string.Empty;
        OnPropertyChanged(nameof(IsActionModalOpen));
        OnPropertyChanged(nameof(ActionTitle));
        OnPropertyChanged(nameof(ActionSubtitle));
        OnPropertyChanged(nameof(ActionIcon));
        OnPropertyChanged(nameof(ActionLines));
        OnPropertyChanged(nameof(ActionCapText));
        OnPropertyChanged(nameof(ActionAffixSummary));
        OnPropertyChanged(nameof(ActionCanEditAffixes));
        OnPropertyChanged(nameof(ActionCanAdjustJudgment));
        OnPropertyChanged(nameof(ActionShapeText));
        RefreshBoardCells();
    }

    private void RemoveActionPlacement()
    {
        if (_actionPlacement is null)
        {
            return;
        }

        string id = _actionPlacement.InstanceId;
        string name = _actionPlacement.DisplayName;
        if (Board.Remove(id))
        {
            _affixSelections.Remove(id);
            _state.DivinitySlates.RemoveSelections(id);
            _isActionModalOpen = false;
            _actionPlacement = null;
            StatusText = $"已移除「{name}」。";
            OnPropertyChanged(nameof(IsActionModalOpen));
            OnPropertyChanged(nameof(ActionTitle));
            OnPropertyChanged(nameof(ActionSubtitle));
            OnPropertyChanged(nameof(ActionIcon));
            OnPropertyChanged(nameof(ActionLines));
            OnPropertyChanged(nameof(ActionCapText));
            OnPropertyChanged(nameof(ActionAffixSummary));
            OnPropertyChanged(nameof(ActionCanEditAffixes));
            OnPropertyChanged(nameof(ActionCanAdjustJudgment));
            OnPropertyChanged(nameof(ActionShapeText));
            OpenAffixEditorCommand.RaiseCanExecuteChanged();
            RefreshBoardCells();
            NotifyBoardChanged();
        }
    }

    private void RebuildJudgmentPositionOptions()
    {
        if (_actionPlacement is not { CategoryId: NetherKingDivinityTypeIds.Judgment } placement)
        {
            _judgmentPositionOptions = Array.Empty<DivinityJudgmentPositionOptionViewModel>();
            return;
        }

        int missingIndex = GetJudgmentMissingIndex(placement.Shape.Id);
        string[] labels = { "缺左上", "缺右上", "缺左下", "缺右下" };
        var options = new List<DivinityJudgmentPositionOptionViewModel>(4);
        for (int i = 0; i < 4; i++)
        {
            int index = i;
            options.Add(new DivinityJudgmentPositionOptionViewModel(index, labels[i], SetJudgmentMissingIndex)
            {
                IsSelected = index == missingIndex,
            });
        }

        _judgmentPositionOptions = options;
    }

    private void SetJudgmentMissingIndex(int index)
    {
        if (_actionPlacement is not { CategoryId: NetherKingDivinityTypeIds.Judgment } placement)
        {
            return;
        }

        if (index < 0 || index >= DivinityNetherSlateShapes.JudgmentShapes.Count)
        {
            return;
        }

        DivinitySlateShape shape = DivinityNetherSlateShapes.JudgmentShapes[index];
        if (!Board.TryReplaceShape(
                placement.InstanceId,
                shape,
                DivinityNetherSlateShapes.JudgmentAnchor.Row,
                DivinityNetherSlateShapes.JudgmentAnchor.Column,
                out string? reason))
        {
            ActionMessage = reason ?? "无法调整审判位置。";
            return;
        }

        ActionMessage = string.Empty;
        StatusText = $"审判已调整为「{shape.Name}」。";
        RebuildJudgmentPositionOptions();
        OnPropertyChanged(nameof(ActionShapeText));
        OnPropertyChanged(nameof(ActionSubtitle));
        OnPropertyChanged(nameof(ActionMessage));
        OnPropertyChanged(nameof(JudgmentPositionOptions));
        RefreshBoardCells();
        NotifyBoardChanged();
    }

    private void ClearBoard()
    {
        if (Board.PlacementCount == 0)
        {
            StatusText = "棋盘已经是空的。";
            return;
        }

        _state.DivinitySlates.Clear();
        _affixSelections.Clear();
        _isActionModalOpen = false;
        _actionPlacement = null;
        _isAffixEditorOpen = false;
        _editingPlacement = null;
        IsShapePickerOpen = false;
        StatusText = "棋盘已清空。";
        OnPropertyChanged(nameof(IsActionModalOpen));
        OnPropertyChanged(nameof(IsAffixEditorOpen));
        OnPropertyChanged(nameof(ActionTitle));
        OnPropertyChanged(nameof(ActionSubtitle));
        OnPropertyChanged(nameof(ActionIcon));
        OnPropertyChanged(nameof(ActionLines));
        OnPropertyChanged(nameof(ActionCapText));
        OnPropertyChanged(nameof(ActionAffixSummary));
        OnPropertyChanged(nameof(ActionCanEditAffixes));
        OnPropertyChanged(nameof(ActionCanAdjustJudgment));
        OnPropertyChanged(nameof(ActionShapeText));
        OpenAffixEditorCommand.RaiseCanExecuteChanged();
        RefreshBoardCells();
        NotifyBoardChanged();
    }

    // ==================== 词条编辑 ====================

    private IReadOnlyList<DivinitySlateAffixSlotRule> RulesFor(DivinityPlacedSlate placement) => placement.Kind switch
    {
        DivinitySlateKind.NonLegendary => DivinitySlateAffixRules.ForNonLegendary(placement.CategoryId),
        DivinitySlateKind.Legendary => DivinitySlateAffixRules.ForLegendary(placement.SlateId),
        DivinitySlateKind.NetherKing => DivinitySlateAffixRules.ForNetherKing(),
        _ => Array.Empty<DivinitySlateAffixSlotRule>(),
    };

    private List<DivinityAffixChoiceViewModel?> GetSelections(string instanceId)
    {
        if (!_affixSelections.TryGetValue(instanceId, out List<DivinityAffixChoiceViewModel?>? selections))
        {
            selections = new List<DivinityAffixChoiceViewModel?>();
            _affixSelections[instanceId] = selections;
        }

        return selections;
    }

    private int FilledAffixCount(string instanceId)
        => _affixSelections.TryGetValue(instanceId, out List<DivinityAffixChoiceViewModel?>? list)
            ? list.Count(c => c is not null)
            : 0;

    private DivinityBoardAffixResolution BuildAffixResolution()
    {
        // 把页面词条选择镜像到共享的 BuildState，供「计算」页汇总神格词缀；
        // 仅同步页面已管理的石板（导入后未在页面初始化 _affixSelections 的石板保留 state 中的选择，避免空列表覆盖）
        foreach (DivinityPlacedSlate placement in Board.Placements)
        {
            if (!_affixSelections.TryGetValue(placement.InstanceId, out List<DivinityAffixChoiceViewModel?>? choices))
            {
                continue;
            }

            for (int i = 0; i < choices.Count; i++)
            {
                _state.DivinitySlates.SetSelection(placement.InstanceId, i, choices[i]?.ToReference());
            }
        }

        return _state.DivinitySlates.Resolve();
    }

    /// <summary>导入配置或外部修改共享状态后调用：从 <see cref="BuildState.DivinitySlates"/> 重建页面词条选择缓存与棋盘显示。</summary>
    public void ReloadFromState()
    {
        _isAffixEditorOpen = false;
        _editingPlacement = null;
        _affixSlots = Array.Empty<DivinitySlateAffixSlotViewModel>();
        _activeAffixSlot = null;
        _affixCandidates = Array.Empty<DivinityAffixChoiceViewModel>();
        _isActionModalOpen = false;
        _actionPlacement = null;
        _actionAffixLines = Array.Empty<DivinityAffixLineViewModel>();
        IsShapePickerOpen = false;
        ActionMessage = string.Empty;

        var talentLookup = _database.NonLegendaryTalents
            .Concat(_database.ExtraTalents)
            .Concat(_database.CoreTalents)
            .GroupBy(t => t.Id, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        _affixSelections.Clear();
        foreach (DivinityPlacedSlate placement in Board.Placements)
        {
            List<DivinityAffixReference?> references = _state.DivinitySlates.GetSelections(placement.InstanceId);
            int count = Math.Max(RulesFor(placement).Count, references.Count);
            var list = new List<DivinityAffixChoiceViewModel?>(count);
            for (int i = 0; i < count; i++)
            {
                list.Add(i < references.Count ? ChoiceFromReference(references[i], talentLookup) : null);
            }

            _affixSelections[placement.InstanceId] = list;
        }

        OnPropertyChanged(nameof(IsAffixEditorOpen));
        OnPropertyChanged(nameof(IsActionModalOpen));
        OnPropertyChanged(nameof(AffixSlots));
        OnPropertyChanged(nameof(ActiveAffixSlot));
        OnPropertyChanged(nameof(AffixCandidates));
        OnPropertyChanged(nameof(ActionAffixLines));
        OnPropertyChanged(nameof(HasActionAffixLines));
        _affixSummaryGroups = Array.Empty<DivinityEquippedSlateGroupViewModel>();
        RefreshBoardCells();
        StatusText = Board.PlacementCount > 0 ? $"已同步棋盘上的 {Board.PlacementCount} 块石板及其词条。" : "棋盘当前为空。";
    }

    private DivinityAffixChoiceViewModel? ChoiceFromReference(
        DivinityAffixReference? reference,
        IReadOnlyDictionary<string, DivinitySlateTalentDefinition> talentLookup)
    {
        if (reference is null)
        {
            return null;
        }

        if (reference.CopyDirection is { } direction)
        {
            return new DivinityAffixChoiceViewModel(
                direction,
                string.IsNullOrWhiteSpace(reference.SourceLabel) ? "复制方向" : reference.SourceLabel,
                reference.Text);
        }

        if (reference.IsNetherKing)
        {
            NetherKingDivinityAffixDefinition? nether = _netherDatabase.FindAffix(reference.Id);
            return nether is not null ? new DivinityAffixChoiceViewModel(nether) : null;
        }

        return talentLookup.TryGetValue(reference.Id, out DivinitySlateTalentDefinition? talent)
            ? new DivinityAffixChoiceViewModel(talent)
            : null;
    }

    private void NotifyBoardChanged() => _state.NotifyDivinitySlatesChanged();

    private IReadOnlyList<DivinityAffixLineViewModel> BuildAffixLines(
        DivinityPlacedSlate placement,
        DivinitySlateAffixResolution? slateResolution)
    {
        var lines = new List<DivinityAffixLineViewModel>();
        IReadOnlyList<DivinitySlateAffixSlotRule> rules = RulesFor(placement);
        List<DivinityAffixChoiceViewModel?> choices = GetSelections(placement.InstanceId);
        for (int i = 0; i < rules.Count; i++)
        {
            if (i >= choices.Count || choices[i] is not DivinityAffixChoiceViewModel choice)
            {
                continue;
            }

            lines.Add(new DivinityAffixLineViewModel(
                rules[i].Label,
                choice.KindLabel,
                choice.Text,
                choice.SourceLabel,
                string.Empty,
                choice.CapText,
                isCopied: false,
                isIneffective: false));
        }

        if (slateResolution is not null)
        {
            foreach (DivinityAffixEffect effect in slateResolution.Copied)
            {
                string status = effect.IsEffective
                    ? "已复制"
                    : effect.Reference.Cap is int copiedCap
                        ? $"已复制但无效（上限 {copiedCap}）"
                        : "已复制但无效";
                string meta = effect.SourcePlacementName is null ? string.Empty : $"来自 {effect.SourcePlacementName}";
                string capText = effect.Reference.Cap is int cap ? $"神格生效上限：{cap}" : string.Empty;
                lines.Add(new DivinityAffixLineViewModel(
                    "复制",
                    effect.Reference.KindLabel,
                    effect.Reference.Text,
                    meta,
                    status,
                    capText,
                    isCopied: true,
                    isIneffective: !effect.IsEffective));
            }
        }

        return lines;
    }

    private static string AffixEmptyTextForPlacement(DivinityPlacedSlate placement)
        => placement.SlateId switch
        {
            "sparks_of_moth_fire" or "space_rift" => "尚未选择复制方向",
            "when_sparks_set_the_prairie_ablaze" or "residence_of_stars" => "没有可复制的相邻词条",
            _ => "尚未选择词条",
        };

    private void RefreshAffixSummary()
    {
        DivinityBoardAffixResolution resolution = BuildAffixResolution();
        var allGroups = new List<DivinityEquippedSlateGroupViewModel>();
        foreach (DivinityPlacedSlate placement in Board.Placements)
        {
            DivinitySlateAffixResolution? slateResolution = resolution.Slates
                .FirstOrDefault(s => string.Equals(s.Placement.InstanceId, placement.InstanceId, StringComparison.Ordinal));
            IReadOnlyList<DivinityAffixLineViewModel> allLines = BuildAffixLines(placement, slateResolution);
            allGroups.Add(new DivinityEquippedSlateGroupViewModel(
                placement.DisplayName,
                $"{placement.Kind.ShortName()} · {placement.Shape.Name}",
                ActionPlacementIcon(placement),
                allLines,
                allLines.Count > 0 ? string.Empty : AffixEmptyTextForPlacement(placement),
                placement,
                RulesFor(placement).Count > 0,
                group => OpenAffixEditorForPlacement(group.Placement),
                RemoveSummaryPlacement,
                BuildJudgmentOptionsForPlacement(placement)));
        }

        // 「查看明细」弹窗：展示全部已装备石板词条（不受右侧「已装备词条」分类筛选影响）
        _equippedDetailGroups = allGroups;
        EquippedDetailSummaryText = allGroups.Count == 0
            ? "尚未装备神格石板。"
            : $"已装备 {allGroups.Count} 块石板 · 词缀 {allGroups.Sum(g => g.Lines.Count)} 条";
        OnPropertyChanged(nameof(EquippedDetailGroups));
        OnPropertyChanged(nameof(HasEquippedDetailGroups));

        string filter = _selectedAffixSummaryCategory.Key;
        IReadOnlyList<DivinityEquippedSlateGroupViewModel> groups = filter switch
        {
            "nonlegendary" => allGroups.Where(g => g.Placement.Kind == DivinitySlateKind.NonLegendary).ToList(),
            "legendary" => allGroups.Where(g => g.Placement.Kind == DivinitySlateKind.Legendary).ToList(),
            "nether" => allGroups.Where(g => g.Placement.Kind == DivinitySlateKind.NetherKing).ToList(),
            _ => allGroups,
        };

        _affixSummaryGroups = groups;
        _affixSummaryEmptyText = groups.Count == 0
            ? (Board.PlacementCount == 0 ? "尚未装备神格石板。" : "当前分类下没有词条。")
            : string.Empty;
        OnPropertyChanged(nameof(AffixSummaryGroups));
        OnPropertyChanged(nameof(HasAffixSummaryGroups));
        OnPropertyChanged(nameof(AffixSummaryEmptyText));
        OnPropertyChanged(nameof(AffixSummaryHintText));
    }

    private void RemoveSummaryPlacement(DivinityEquippedSlateGroupViewModel group)
    {
        DivinityPlacedSlate placement = group.Placement;
        string id = placement.InstanceId;
        string name = placement.DisplayName;
        if (!Board.Remove(id))
        {
            return;
        }

        _affixSelections.Remove(id);
        _state.DivinitySlates.RemoveSelections(id);
        if (_actionPlacement?.InstanceId == id)
        {
            CloseActionModal();
        }

        if (_editingPlacement?.InstanceId == id)
        {
            CloseAffixEditor();
        }

        StatusText = $"已移除「{name}」。";
        OpenAffixEditorCommand.RaiseCanExecuteChanged();
        RefreshBoardCells();
        NotifyBoardChanged();
    }

    private IReadOnlyList<DivinityJudgmentPositionOptionViewModel> BuildJudgmentOptionsForPlacement(DivinityPlacedSlate placement)
    {
        if (placement.CategoryId != NetherKingDivinityTypeIds.Judgment)
        {
            return Array.Empty<DivinityJudgmentPositionOptionViewModel>();
        }

        int missingIndex = GetJudgmentMissingIndex(placement.Shape.Id);
        string[] labels = { "缺左上", "缺右上", "缺左下", "缺右下" };
        var options = new List<DivinityJudgmentPositionOptionViewModel>(4);
        for (int i = 0; i < 4; i++)
        {
            int index = i;
            options.Add(new DivinityJudgmentPositionOptionViewModel(index, labels[i], idx => SetSummaryJudgmentMissingIndex(placement.InstanceId, idx))
            {
                IsSelected = index == missingIndex,
            });
        }

        return options;
    }

    private void SetSummaryJudgmentMissingIndex(string instanceId, int index)
    {
        DivinityPlacedSlate? placement = Board.Placements
            .FirstOrDefault(p => string.Equals(p.InstanceId, instanceId, StringComparison.Ordinal)
                && p.CategoryId == NetherKingDivinityTypeIds.Judgment);
        if (placement is null || index < 0 || index >= DivinityNetherSlateShapes.JudgmentShapes.Count)
        {
            return;
        }

        DivinitySlateShape shape = DivinityNetherSlateShapes.JudgmentShapes[index];
        if (!Board.TryReplaceShape(
                placement.InstanceId,
                shape,
                DivinityNetherSlateShapes.JudgmentAnchor.Row,
                DivinityNetherSlateShapes.JudgmentAnchor.Column,
                out string? reason))
        {
            StatusText = reason ?? "无法调整审判位置。";
            return;
        }

        StatusText = $"审判已调整为「{shape.Name}」。";
        RefreshBoardCells();
        NotifyBoardChanged();
    }

    private void OpenAffixEditor()
    {
        if (_actionPlacement is null)
        {
            return;
        }

        OpenAffixEditorForPlacement(_actionPlacement);
    }

    private void OpenAffixEditorForPlacement(DivinityPlacedSlate placement)
    {
        if (RulesFor(placement).Count == 0)
        {
            return;
        }
        _editingPlacement = placement;
        _isActionModalOpen = false;
        _actionPlacement = null;
        _isAffixEditorOpen = true;
        _affixSearch = string.Empty;
        AffixEditorMessage = string.Empty;

        IReadOnlyList<DivinitySlateAffixSlotRule> rules = RulesFor(placement);
        List<DivinityAffixChoiceViewModel?> selections = GetSelections(placement.InstanceId);
        while (selections.Count < rules.Count)
        {
            selections.Add(null);
        }

        var slots = new List<DivinitySlateAffixSlotViewModel>(rules.Count);
        foreach (DivinitySlateAffixSlotRule rule in rules)
        {
            var slot = new DivinitySlateAffixSlotViewModel(rule.Index, rule.Label, rule.Hint);
            slot.SetChoice(rule.Index < selections.Count ? selections[rule.Index] : null);
            slots.Add(slot);
        }

        _affixSlots = slots;
        _activeAffixSlot = slots.FirstOrDefault();
        _selectedAffixCandidate = null;
        OnPropertyChanged(nameof(IsActionModalOpen));
        OnPropertyChanged(nameof(IsAffixEditorOpen));
        OnPropertyChanged(nameof(AffixEditorTitle));
        OnPropertyChanged(nameof(AffixEditorSubtitle));
        OnPropertyChanged(nameof(AffixSlots));
        OnPropertyChanged(nameof(ActiveAffixSlot));
        OnPropertyChanged(nameof(AffixSearch));
        OnPropertyChanged(nameof(SelectedAffixCandidate));
        OnPropertyChanged(nameof(AffixEditorMessage));
        RefreshAffixCandidates();
        RefreshBoardCells();
    }

    private void CloseAffixEditor()
    {
        _isAffixEditorOpen = false;
        _editingPlacement = null;
        _affixSlots = Array.Empty<DivinitySlateAffixSlotViewModel>();
        _activeAffixSlot = null;
        _affixCandidates = Array.Empty<DivinityAffixChoiceViewModel>();
        _selectedAffixCandidate = null;
        _affixSearch = string.Empty;
        AffixEditorMessage = string.Empty;
        OnPropertyChanged(nameof(IsAffixEditorOpen));
        OnPropertyChanged(nameof(AffixSlots));
        OnPropertyChanged(nameof(ActiveAffixSlot));
        OnPropertyChanged(nameof(AffixCandidates));
        OnPropertyChanged(nameof(AffixSearch));
        OnPropertyChanged(nameof(SelectedAffixCandidate));
        OnPropertyChanged(nameof(AffixEditorMessage));
        OnPropertyChanged(nameof(AffixCandidateCountText));
        OnPropertyChanged(nameof(HasNoAffixCandidates));
        RefreshBoardCells();
    }

    private void RefreshAffixCandidates()
    {
        if (_editingPlacement is null || _activeAffixSlot is null)
        {
            AffixCandidates = Array.Empty<DivinityAffixChoiceViewModel>();
            return;
        }

        IReadOnlyList<DivinitySlateAffixSlotRule> rules = RulesFor(_editingPlacement);
        if (_activeAffixSlot.Index < 0 || _activeAffixSlot.Index >= rules.Count)
        {
            AffixCandidates = Array.Empty<DivinityAffixChoiceViewModel>();
            return;
        }

        AffixCandidates = BuildCandidatesForRule(_editingPlacement, rules[_activeAffixSlot.Index], _affixSearch);
    }

    private IReadOnlyList<DivinityAffixChoiceViewModel> BuildCandidatesForRule(
        DivinityPlacedSlate placement,
        DivinitySlateAffixSlotRule rule,
        string query)
    {
        var candidates = new List<DivinityAffixChoiceViewModel>();
        if (rule.AllowCopyDirection)
        {
            IReadOnlyList<DivinityCopyDirection> directions = rule.CopyDirectionOptions.Count > 0
                ? rule.CopyDirectionOptions
                : DivinityCopyDirections.All;
            string sourceLabel = placement.DisplayName;
            bool isSpaceRift = string.Equals(placement.SlateId, "space_rift", StringComparison.Ordinal);
            foreach (DivinityCopyDirection direction in directions)
            {
                string? effectText = isSpaceRift ? direction.SpaceRiftEffectText() : null;
                candidates.Add(new DivinityAffixChoiceViewModel(direction, sourceLabel, effectText));
            }
        }
        else if (rule.AllowNetherKingAffix)
        {
            candidates.AddRange(_netherDatabase.Affixes.Select(a => new DivinityAffixChoiceViewModel(a)));
        }
        else
        {
            IReadOnlyList<DivinitySlateTalentDefinition> regular = string.IsNullOrEmpty(rule.CategoryId)
                ? _database.NonLegendaryTalents
                : _database.TalentsForCategory(rule.CategoryId);
            foreach (DivinitySlateTalentDefinition talent in regular)
            {
                if (rule.AllowsTalent(talent))
                {
                    candidates.Add(new DivinityAffixChoiceViewModel(talent));
                }
            }

            if (rule.AllowCore)
            {
                foreach (DivinitySlateTalentDefinition talent in _database.CoreTalents)
                {
                    if (rule.AllowsTalent(talent))
                    {
                        candidates.Add(new DivinityAffixChoiceViewModel(talent));
                    }
                }
            }
        }

        string trimmed = (query ?? string.Empty).Trim();
        if (trimmed.Length > 0)
        {
            candidates = candidates
                .Where(c => MatchesAffix(c, trimmed))
                .ToList();
        }

        return candidates;
    }

    private static bool MatchesAffix(DivinityAffixChoiceViewModel choice, string query)
    {
        string haystack = string.Join('\n', choice.Text, choice.KindLabel, choice.SourceLabel, choice.CapText, choice.Id);
        return haystack.Contains(query, StringComparison.OrdinalIgnoreCase);
    }

    private void TryInstallAffix(DivinityAffixChoiceViewModel candidate)
    {
        if (_editingPlacement is null || _activeAffixSlot is null)
        {
            return;
        }

        IReadOnlyList<DivinitySlateAffixSlotRule> rules = RulesFor(_editingPlacement);
        if (_activeAffixSlot.Index < 0 || _activeAffixSlot.Index >= rules.Count)
        {
            return;
        }

        // 同一块神格石板内不允许出现两条相同词缀（参考装备词缀重复校验）。
        List<DivinityAffixChoiceViewModel?> sameSlateSelections = GetSelections(_editingPlacement.InstanceId);
        int sameSlateDuplicate = 0;
        for (int i = 0; i < sameSlateSelections.Count; i++)
        {
            if (i == _activeAffixSlot.Index) continue;
            if (sameSlateSelections[i] is DivinityAffixChoiceViewModel existing
                && string.Equals(existing.Id, candidate.Id, StringComparison.Ordinal))
            {
                sameSlateDuplicate++;
            }
        }
        if (sameSlateDuplicate > 0)
        {
            AffixEditorMessage = $"同一块神格石板不允许出现两条相同词缀：「{candidate.Text}」已存在。";
            return;
        }

        int otherCount = CountChoice(candidate.Id, _editingPlacement.InstanceId, _activeAffixSlot.Index);
        if (candidate.Cap is int cap && otherCount >= cap)
        {
            AffixEditorMessage = $"「{candidate.Text}」已达到{choiceCapText(candidate)}，无法继续安装。";
            return;
        }

        List<DivinityAffixChoiceViewModel?> selections = GetSelections(_editingPlacement.InstanceId);
        while (selections.Count <= _activeAffixSlot.Index)
        {
            selections.Add(null);
        }

        selections[_activeAffixSlot.Index] = candidate;

        _activeAffixSlot.SetChoice(candidate);
        AffixEditorMessage = string.Empty;
        OnPropertyChanged(nameof(ActionAffixSummary));
        OnPropertyChanged(nameof(ActionShapeText));
        RefreshAffixSummary();
        NotifyBoardChanged();
    }

    private static string choiceCapText(DivinityAffixChoiceViewModel candidate)
        => candidate.Cap is int cap ? $"神格生效上限（{cap}）" : "上限";

    private int CountChoice(string choiceId, string excludePlacementId, int excludeSlotIndex)
    {
        int count = 0;
        foreach ((string instanceId, List<DivinityAffixChoiceViewModel?> list) in _affixSelections)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (instanceId == excludePlacementId && i == excludeSlotIndex)
                {
                    continue;
                }

                if (list[i] is DivinityAffixChoiceViewModel choice
                    && string.Equals(choice.Id, choiceId, StringComparison.Ordinal))
                {
                    count++;
                }
            }
        }

        return count;
    }

    private void ClearActiveAffixSlot()
    {
        if (_editingPlacement is null || _activeAffixSlot is null)
        {
            return;
        }

        if (_affixSelections.TryGetValue(_editingPlacement.InstanceId, out List<DivinityAffixChoiceViewModel?>? list)
            && _activeAffixSlot.Index >= 0
            && _activeAffixSlot.Index < list.Count)
        {
            list[_activeAffixSlot.Index] = null;
        }

        _activeAffixSlot.SetChoice(null);
        AffixEditorMessage = string.Empty;
        OnPropertyChanged(nameof(ActionAffixSummary));
        RefreshAffixSummary();
        NotifyBoardChanged();
    }

    // ==================== 棋盘渲染 ====================

    private void RefreshBoardCells()
    {
        string? selectedPlacementId = _isAffixEditorOpen
            ? _editingPlacement?.InstanceId
            : _isActionModalOpen
                ? _actionPlacement?.InstanceId
                : null;
        bool markJudgmentCells = _selectedInfo?.IsJudgment == true
            || (_isActionModalOpen && _actionPlacement?.CategoryId == NetherKingDivinityTypeIds.Judgment)
            || (_isAffixEditorOpen && _editingPlacement?.CategoryId == NetherKingDivinityTypeIds.Judgment);

        // 每块石板预先算好：最上一行 / 最左列（用于连续渐变与底部 / 左下角），以及图标叠层（裁掉留白后铺满占用形状）。
        var blockInfo = new Dictionary<string, (int MinRow, int MinColumn, int MaxRow, int MaxColumn)>(StringComparer.Ordinal);
        var icons = new List<DivinityBoardIconViewModel>(Board.Placements.Count);
        foreach (DivinityPlacedSlate placed in Board.Placements)
        {
            int minRow = placed.Cells.Min(c => c.Row);
            int minColumn = placed.Cells.Min(c => c.Column);
            int maxRow = placed.Cells.Max(c => c.Row);
            int maxColumn = placed.Cells.Max(c => c.Column);
            blockInfo[placed.InstanceId] = (minRow, minColumn, maxRow, maxColumn);
            icons.AddRange(BuildBoardIcons(placed, minRow, minColumn, maxRow, maxColumn));
        }

        var cells = new List<DivinityBoardCellViewModel>(36);
        for (int row = 0; row < 6; row++)
        {
            for (int column = 0; column < 6; column++)
            {
                if (!DivinityBoardLayout.Contains(row, column))
                {
                    cells.Add(new DivinityBoardCellViewModel(
                        row, column, false,
                        DivinitySlatePalette.EmptyBackground,
                        DivinitySlatePalette.EmptyBorder,
                        string.Empty, OnBoardCellClicked));
                    continue;
                }

                DivinityPlacedSlate? placement = Board.GetPlacementAt(row, column);
                if (placement is null)
                {
                    bool isJudgmentMark = markJudgmentCells && DivinityNetherSlateShapes.JudgmentMarkedCells.Contains(new DivinityBoardCell(row, column));
                    cells.Add(new DivinityBoardCellViewModel(
                        row, column, true,
                        DivinitySlatePalette.EmptyBackground,
                        isJudgmentMark ? DivinitySlatePalette.JudgmentMarkerBorder : DivinitySlatePalette.EmptyBorder,
                        isJudgmentMark ? "审判候选位置（四选三中的一个标记格）" : "黑色格子：可放置神格石板",
                        OnBoardCellClicked));
                    continue;
                }

                // 已放置石板：tlidb 物品卡样式（连续渐变底 + 右上 / 左下圆角 + 底部品质色条 + 中心格图标），不再显示文字字样。
                bool selected = placement.InstanceId == selectedPlacementId;
                string placementId = placement.InstanceId;
                (int minRow, int minColumn, int maxRow, int maxColumn) = blockInfo[placementId];
                int blockRows = maxRow - minRow + 1;
                (Thickness border, Thickness margin, CornerRadius corners) = CardCellMetrics(
                    (r, c) => Board.GetPlacementAt(r, c)?.InstanceId == placementId, row, column,
                    selected ? 2.0 : 1.2);
                bool isBlockBottom = row == maxRow;
                bool isBlockLeft = column == minColumn;
                CornerRadius barCorners = isBlockBottom && isBlockLeft ? new CornerRadius(0, 0, 0, 12) : new CornerRadius(0);
                cells.Add(new DivinityBoardCellViewModel(
                    row, column, true,
                    DivinitySlatePalette.CardCellBackground(placement.Kind, row - minRow, blockRows),
                    selected
                        ? DivinitySlatePalette.SelectedBorder
                        : DivinitySlatePalette.CardBorder(placement.Kind),
                    $"{placement.DisplayName}\n{placement.Shape.Name} · 点击编辑词条 / 移除",
                    OnBoardCellClicked,
                    border,
                    margin,
                    corners,
                    DivinitySlatePalette.CardBar(placement.Kind),
                    isBlockBottom,
                    barCorners));
            }
        }

        _boardCells = cells;
        _boardIcons = icons;
        OnPropertyChanged(nameof(BoardCells));
        OnPropertyChanged(nameof(BoardIcons));
        OnPropertyChanged(nameof(BoardSummaryText));
        RefreshAffixSummary();
    }

    /// <summary>棋盘单格边长（6 × 6 格铺满 528 × 528 棋盘）。</summary>
    private const double BoardCellSize = 88.0;

    /// <summary>格子与棋盘格边缘的缝隙（与 <see cref="CardCellMetrics"/> 的 gap 一致）。</summary>
    private const double SlateCardGap = 2.5;

    /// <summary>石板外边框厚度（与 <see cref="CardCellMetrics"/> 的非选中态厚度一致）。</summary>
    private const double SlateCardBorder = 1.2;

    /// <summary>石板底部品质色条高度（图标铺满时给色条留出的空间）。</summary>
    private const double SlateCardBarHeight = 3.0;

    /// <summary>
    /// 生成已放置石板的图标叠层：裁掉图标四周的透明留白，把彩色部分（本身就是 L / T 等形状）
    /// 铺满石板占用的整个外接形状；形状带旋转时绕图标中心顺时针旋转到对应方向。
    /// 冥王审判为 4×4 四个角落稀疏三格，改由 3 个独立方块分别贴到占用格（见 <see cref="BuildJudgmentBoardIcons"/>）。
    /// </summary>
    private static IEnumerable<DivinityBoardIconViewModel> BuildBoardIcons(
        DivinityPlacedSlate placed, int minRow, int minColumn, int maxRow, int maxColumn)
    {
        if (DivinityNetherSlateShapes.IsJudgmentShape(placed.Shape.Id))
        {
            return BuildJudgmentBoardIcons(placed, minRow, minColumn);
        }

        ImageSource? icon = placed.Kind == DivinitySlateKind.NetherKing
            ? AssetImages.DivinityIconContent(placed.Icon)
            : AssetImages.DivinitySlateIconContent(placed.Icon);
        if (icon is null)
        {
            return Array.Empty<DivinityBoardIconViewModel>();
        }

        int rowSpan = maxRow - minRow + 1;
        int columnSpan = maxColumn - minColumn + 1;
        double boxLeft = minColumn * BoardCellSize + SlateCardGap + SlateCardBorder;
        double boxTop = minRow * BoardCellSize + SlateCardGap + SlateCardBorder;
        double boxWidth = columnSpan * BoardCellSize - 2 * (SlateCardGap + SlateCardBorder);
        double boxHeight = rowSpan * BoardCellSize - 2 * (SlateCardGap + SlateCardBorder) - SlateCardBarHeight;
        double rotation = placed.Shape.RotationDegrees;
        bool sideways = rotation is 90 or 270;
        double width = sideways ? boxHeight : boxWidth;
        double height = sideways ? boxWidth : boxHeight;

        // 旋转 90° / 270° 时按旋转前的尺寸居中放入目标框，绕中心旋转后正好覆盖整个框。
        var result = new DivinityBoardIconViewModel(
            boxLeft + (boxWidth - width) / 2.0,
            boxTop + (boxHeight - height) / 2.0,
            width,
            height,
            rotation,
            icon);
        return new[] { result };
    }

    /// <summary>审判的四个角落格相对石板外接框左上角的偏移（左上 / 右上 / 左下 / 右下）。</summary>
    private static readonly (int Row, int Column)[] JudgmentCornerOffsets =
    {
        (0, 0),
        (0, 3),
        (3, 0),
        (3, 3),
    };

    /// <summary>
    /// 审判图标只有一种（缺左下：方块位于左上 / 右上 / 右下）。缺格位置不同时，按镜像 / 旋转关系
    /// 把 3 个图标方块对应到实际占用的角落格（每项为图标 3 个方块依次落到的四角索引）。
    /// 索引顺序：0 缺左上（上下翻转）、1 缺右上（旋转 180°）、2 缺左下（原图）、3 缺右下（左右翻转）。
    /// </summary>
    private static readonly int[][] JudgmentTileCorners =
    {
        new[] { 2, 3, 1 },
        new[] { 3, 2, 0 },
        new[] { 0, 1, 3 },
        new[] { 1, 0, 2 },
    };

    private static IReadOnlyList<DivinityBoardIconViewModel> BuildJudgmentBoardIcons(
        DivinityPlacedSlate placed, int minRow, int minColumn)
    {
        IReadOnlyList<ImageSource> tiles = AssetImages.DivinityJudgmentTileIcons(placed.Icon);
        if (tiles.Count == 0)
        {
            return Array.Empty<DivinityBoardIconViewModel>();
        }

        int[] corners = JudgmentTileCorners[GetJudgmentMissingIndex(placed.Shape.Id)];
        double tileSize = BoardCellSize - 2 * (SlateCardGap + SlateCardBorder);
        var icons = new List<DivinityBoardIconViewModel>(tiles.Count);
        for (int i = 0; i < tiles.Count && i < corners.Length; i++)
        {
            (int rowOffset, int columnOffset) = JudgmentCornerOffsets[corners[i]];
            double left = (minColumn + columnOffset) * BoardCellSize + SlateCardGap + SlateCardBorder;
            double top = (minRow + rowOffset) * BoardCellSize + SlateCardGap + SlateCardBorder;
            icons.Add(new DivinityBoardIconViewModel(left, top, tileSize, tileSize - SlateCardBarHeight, 0, tiles[i]));
        }

        return icons;
    }

    /// <summary>
    /// tlidb 物品卡样式的棋盘格连接外观：与同一块石板相邻的一侧不画边框、不留缝、内角去圆角；
    /// 外缘仅右上角、左下角保留 12 圆角（与 tlidb 物品图标一致），左上 / 右下保持直角。
    /// </summary>
    private static (Thickness Border, Thickness Margin, CornerRadius Corners) CardCellMetrics(
        Func<int, int, bool> sameSlateAt, int row, int column, double thickness)
    {
        bool up = sameSlateAt(row - 1, column);
        bool down = sameSlateAt(row + 1, column);
        bool left = sameSlateAt(row, column - 1);
        bool right = sameSlateAt(row, column + 1);
        const double gap = 2.5;
        const double radius = 12;

        var border = new Thickness(left ? 0 : thickness, up ? 0 : thickness, right ? 0 : thickness, down ? 0 : thickness);
        var margin = new Thickness(left ? 0 : gap, up ? 0 : gap, right ? 0 : gap, down ? 0 : gap);
        // CornerRadius(左上, 右上, 右下, 左下)：仅右上 / 左下保留圆角。
        var corners = new CornerRadius(0, up || right ? 0 : radius, 0, down || left ? 0 : radius);
        return (border, margin, corners);
    }

    private static int GetJudgmentMissingIndex(string shapeId)
        => shapeId switch
        {
            "judgment_missing_top_left" => 0,
            "judgment_missing_top_right" => 1,
            "judgment_missing_lower_right" => 3,
            _ => DivinityNetherSlateShapes.DefaultJudgmentShapeIndex,
        };

    private static ImageSource? ActionPlacementIcon(DivinityPlacedSlate placement)
        => placement.Kind == DivinitySlateKind.NetherKing
            ? AssetImages.DivinityIcon(placement.Icon)
            : AssetImages.DivinitySlateIcon(placement.Icon);
}
