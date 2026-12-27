using System.Windows.Media;
using TorchlightBuild.App.Services;
using TorchlightBuild.Core.Divinities;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 「神格摆放」：把非传奇 / 传奇神格石板放入 24 格棋盘。石板形状可旋转；点击已放置石板可查看 / 移除。
/// 非传奇石板本版本的 5 条天赋词缀只展示对应天赋池，词缀配置留待后续迭代。
/// </summary>
public sealed class DivinitySlatesViewModel : ObservableObject
{
    private readonly DivinitySlateDatabase _database;
    private readonly DivinitySlateBoard _board = new();
    private readonly List<DivinitySlateOptionViewModel> _allOptions = new();
    private readonly List<DivinitySlateFilterOptionViewModel> _filters;

    private DivinitySlateFilterOptionViewModel _selectedFilter;
    private IReadOnlyList<DivinitySlateOptionViewModel> _filteredOptions = Array.Empty<DivinitySlateOptionViewModel>();
    private DivinitySlateOptionViewModel? _selectedOption;
    private IReadOnlyList<DivinityBoardCellViewModel> _boardCells = Array.Empty<DivinityBoardCellViewModel>();
    private string? _selectedPlacementId;
    private int _rotationSteps;
    private string _statusText = "选择右侧神格石板，再点击棋盘上的黑色空格放置。";

    public DivinitySlatesViewModel()
        : this(DivinitySlateDatabase.Default)
    {
    }

    public DivinitySlatesViewModel(DivinitySlateDatabase database)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));

        foreach (DivinitySlateTypeDefinition type in _database.NonLegendaryTypes)
        {
            IReadOnlyList<DivinitySlateTalentDefinition> pool = _database.TalentsForCategory(type.Id);
            int small = pool.Count(t => t.Kind == DivinitySlateTalentKind.Small);
            int medium = pool.Count(t => t.Kind == DivinitySlateTalentKind.Medium);
            int legendary = pool.Count(t => t.Kind == DivinitySlateTalentKind.LegendaryMedium);
            string poolSummary = $"小型 {small} / 中型 {medium} / 传奇中型 {legendary}";

            foreach (DivinitySlateBaseShape baseShape in type.Shapes)
            {
                DivinitySlateShape? shape = _database.FindShape(baseShape.ShapeId);
                if (shape is null)
                {
                    continue;
                }

                var lines = new List<string>
                {
                    $"占 4 格 · {shape.Name}（{shape.Id}）",
                    $"对应天赋页：{type.GodName}（{type.Attribute}）",
                    $"天赋池：{poolSummary}",
                    "最高 5 条天赋词缀；这一版本先展示天赋池，词缀配置待后续迭代。",
                };
                _allOptions.Add(new DivinitySlateOptionViewModel(
                    DivinitySlateKind.NonLegendary,
                    $"{type.Id}:{baseShape.ShapeId}",
                    type.Name,
                    $"{type.Attribute} · {baseShape.ShapeId}",
                    baseShape.Icon,
                    shape,
                    type.Id,
                    type.Name,
                    GlyphForNonLegendary(type.Id),
                    lines,
                    null,
                    "最高 5 条天赋词缀",
                    poolSummary));
            }
        }

        foreach (DivinityLegendarySlateDefinition slate in _database.LegendarySlates)
        {
            _allOptions.Add(new DivinitySlateOptionViewModel(
                DivinitySlateKind.Legendary,
                slate.Id,
                slate.Name,
                $"传奇 · {slate.Shape.CellCount} 格",
                slate.Icon,
                slate.Shape,
                "legendary",
                "传奇神格石板",
                "传",
                slate.Effects,
                slate.EffectCap,
                slate.EffectCap is null ? "该页未标注该神格石板生效上限" : $"该神格石板生效上限：{slate.EffectCap}",
                null));
        }

        _filters = new List<DivinitySlateFilterOptionViewModel>
        {
            new("全部", null),
            new("非传奇神格石板", DivinitySlateKind.NonLegendary),
            new("传奇神格石板", DivinitySlateKind.Legendary),
        };
        _selectedFilter = _filters[0];
        _filteredOptions = _allOptions.ToList();

        RotateSelectedSlateCommand = new RelayCommand(RotateSelectedSlate, () => _selectedOption is not null);
        RemoveSelectedPlacementCommand = new RelayCommand(RemoveSelectedPlacement, () => _selectedPlacementId is not null);
        ClearBoardCommand = new RelayCommand(ClearBoard);
        RefreshBoardCells();
    }

    public IReadOnlyList<DivinitySlateFilterOptionViewModel> Filters => _filters;

    public IReadOnlyList<DivinitySlateOptionViewModel> SlateOptions => _filteredOptions;

    public DivinitySlateFilterOptionViewModel SelectedFilter
    {
        get => _selectedFilter;
        set
        {
            if (value is not null && SetProperty(ref _selectedFilter, value))
            {
                ApplyFilter();
            }
        }
    }

    public DivinitySlateOptionViewModel? SelectedSlateOption
    {
        get => _selectedOption;
        set
        {
            if (ReferenceEquals(_selectedOption, value))
            {
                return;
            }

            _selectedOption = value;
            _rotationSteps = 0;
            if (value is not null)
            {
                _selectedPlacementId = null;
                _statusText = $"已选「{value.Title} · {value.Subtitle}」，点击棋盘黑色空格放置。";
            }
            else if (_selectedPlacementId is null)
            {
                _statusText = "选择右侧神格石板，再点击棋盘上的黑色空格放置。";
            }

            OnPropertyChanged(nameof(SelectedSlateOption));
            OnPropertyChanged(nameof(StatusText));
            NotifySelectionChanged(rebuildBoard: true);
        }
    }

    public IReadOnlyList<DivinityBoardCellViewModel> BoardCells
    {
        get => _boardCells;
        private set => SetProperty(ref _boardCells, value);
    }

    public string BoardSummaryText => $"已放置 {_board.PlacementCount} 块 · 占用 {_board.UsedCellCount} / {_board.CellCount} 格";

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public RelayCommand RotateSelectedSlateCommand { get; }

    public RelayCommand RemoveSelectedPlacementCommand { get; }

    public RelayCommand ClearBoardCommand { get; }

    // ==================== 选中项详情 ====================

    public bool HasDetail => _selectedOption is not null || _selectedPlacementId is not null;

    public bool HasNoDetail => !HasDetail;

    public bool CanRotateSelectedSlate => _selectedOption is not null;

    public bool CanRemoveSelectedPlacement => _selectedPlacementId is not null;

    public string DetailTitle
    {
        get
        {
            if (_selectedOption is not null)
            {
                return _selectedOption.Title;
            }

            DivinityPlacedSlate? placement = CurrentPlacement;
            return placement is null ? string.Empty : placement.DisplayName;
        }
    }

    public string DetailSubtitle
    {
        get
        {
            if (_selectedOption is not null)
            {
                return _selectedOption.Subtitle;
            }

            DivinityPlacedSlate? placement = CurrentPlacement;
            return placement is null ? string.Empty : $"{placement.Kind.ShortName()} · {placement.Shape.Name}";
        }
    }

    public ImageSource? DetailIcon
    {
        get
        {
            if (_selectedOption is not null)
            {
                return _selectedOption.IconSource;
            }

            DivinityPlacedSlate? placement = CurrentPlacement;
            return placement is null ? null : AssetImages.DivinitySlateIcon(placement.Icon);
        }
    }

    public IReadOnlyList<string> DetailLines
    {
        get
        {
            if (_selectedOption is not null)
            {
                return _selectedOption.EffectLines;
            }

            DivinityPlacedSlate? placement = CurrentPlacement;
            return placement?.EffectLines ?? Array.Empty<string>();
        }
    }

    public string DetailCapText
    {
        get
        {
            if (_selectedOption is not null)
            {
                return _selectedOption.CapText;
            }

            DivinityPlacedSlate? placement = CurrentPlacement;
            if (placement is null)
            {
                return string.Empty;
            }

            if (placement.EffectCap is int cap)
            {
                return $"该神格石板生效上限：{cap}";
            }

            return placement.Kind == DivinitySlateKind.Legendary
                ? "该页未标注该神格石板生效上限"
                : "最高 5 条天赋词缀";
        }
    }

    public string RotationText => _selectedOption is null ? string.Empty : $"当前旋转：{_rotationSteps * 90}°";

    public string SelectedOptionShapeName
    {
        get
        {
            DivinitySlateShape? shape = SelectedShape;
            return shape is null ? string.Empty : $"{shape.Name}（{shape.Id}）";
        }
    }

    // ==================== 内部状态 ====================

    private DivinitySlateShape? SelectedShape
    {
        get
        {
            if (_selectedOption is null)
            {
                return null;
            }

            DivinitySlateShape shape = _selectedOption.Shape;
            for (int i = 0; i < _rotationSteps; i++)
            {
                shape = shape.RotateClockwise();
            }

            return shape;
        }
    }

    private DivinityPlacedSlate? CurrentPlacement
        => _selectedPlacementId is null ? null : _board.Placements.FirstOrDefault(p => p.InstanceId == _selectedPlacementId);

    // ==================== 操作 ====================

    private void ApplyFilter()
    {
        IReadOnlyList<DivinitySlateOptionViewModel> list = _selectedFilter.Kind is null
            ? _allOptions.ToList()
            : _allOptions.Where(o => o.Kind == _selectedFilter.Kind).ToList();
        _filteredOptions = list;
        OnPropertyChanged(nameof(SlateOptions));

        if (_selectedOption is not null && !list.Contains(_selectedOption))
        {
            _selectedOption = null;
            _rotationSteps = 0;
            OnPropertyChanged(nameof(SelectedSlateOption));
            NotifySelectionChanged(rebuildBoard: true);
        }

        StatusText = $"当前列表：{list.Count} 块神格石板。";
    }

    private void RotateSelectedSlate()
    {
        if (_selectedOption is null)
        {
            return;
        }

        _rotationSteps = (_rotationSteps + 1) % 4;
        OnPropertyChanged(nameof(RotationText));
        OnPropertyChanged(nameof(SelectedOptionShapeName));
        StatusText = $"当前形状：{SelectedOptionShapeName}（{RotationText}）。";
    }

    private void OnBoardCellClicked(int row, int column)
    {
        if (!DivinityBoardLayout.Contains(row, column))
        {
            return;
        }

        DivinityPlacedSlate? existing = _board.GetPlacementAt(row, column);
        if (existing is not null)
        {
            _selectedOption = null;
            _rotationSteps = 0;
            _selectedPlacementId = existing.InstanceId;
            OnPropertyChanged(nameof(SelectedSlateOption));
            StatusText = $"已选中已放置的「{existing.DisplayName}」；可在右侧移除。";
            NotifySelectionChanged(rebuildBoard: true);
            return;
        }

        if (_selectedOption is null)
        {
            if (_selectedPlacementId is not null)
            {
                _selectedPlacementId = null;
                StatusText = "已取消选择已放置石板。选择右侧石板后点击黑色空格放置。";
                NotifySelectionChanged(rebuildBoard: true);
            }
            else
            {
                StatusText = "请先选择右侧的一块神格石板。";
            }

            return;
        }

        DivinitySlateOptionViewModel option = _selectedOption;
        DivinitySlateShape? shape = SelectedShape;
        if (shape is null)
        {
            return;
        }

        if (option.Kind == DivinitySlateKind.Legendary && option.EffectCap is int cap)
        {
            int placedCount = _board.Placements.Count(p => p.Kind == DivinitySlateKind.Legendary && p.SlateId == option.SlateId);
            if (placedCount >= cap)
            {
                StatusText = $"「{option.Title}」已达到该神格石板生效上限（{cap}）。";
                return;
            }
        }

        var request = new DivinitySlatePlacementRequest
        {
            Kind = option.Kind,
            SlateId = option.SlateId,
            DisplayName = option.Title,
            Icon = option.Icon,
            Shape = shape,
            EffectLines = option.EffectLines,
            EffectCap = option.EffectCap,
            CategoryId = option.CategoryId,
        };

        if (!_board.TryPlace(request, row, column, out DivinityPlacedSlate? placed, out string? reason) || placed is null)
        {
            StatusText = reason ?? "无法放置这块神格石板。";
            return;
        }

        _selectedOption = null;
        _rotationSteps = 0;
        _selectedPlacementId = placed.InstanceId;
        OnPropertyChanged(nameof(SelectedSlateOption));
        StatusText = $"已放置「{placed.DisplayName}」，占用 {placed.Cells.Count} 格。点击棋盘石板可查看 / 移除。";
        NotifySelectionChanged(rebuildBoard: true);
    }

    private void RemoveSelectedPlacement()
    {
        if (_selectedPlacementId is null)
        {
            return;
        }

        DivinityPlacedSlate? placement = CurrentPlacement;
        if (_board.Remove(_selectedPlacementId))
        {
            _selectedPlacementId = null;
            StatusText = placement is null ? "已移除石板。" : $"已移除「{placement.DisplayName}」。";
            NotifySelectionChanged(rebuildBoard: true);
        }
    }

    private void ClearBoard()
    {
        if (_board.PlacementCount == 0)
        {
            StatusText = "棋盘已经是空的。";
            return;
        }

        _board.Clear();
        _selectedOption = null;
        _selectedPlacementId = null;
        _rotationSteps = 0;
        OnPropertyChanged(nameof(SelectedSlateOption));
        StatusText = "棋盘已清空。";
        NotifySelectionChanged(rebuildBoard: true);
    }

    private void NotifySelectionChanged(bool rebuildBoard)
    {
        OnPropertyChanged(nameof(HasDetail));
        OnPropertyChanged(nameof(HasNoDetail));
        OnPropertyChanged(nameof(CanRotateSelectedSlate));
        OnPropertyChanged(nameof(CanRemoveSelectedPlacement));
        OnPropertyChanged(nameof(DetailTitle));
        OnPropertyChanged(nameof(DetailSubtitle));
        OnPropertyChanged(nameof(DetailIcon));
        OnPropertyChanged(nameof(DetailLines));
        OnPropertyChanged(nameof(DetailCapText));
        OnPropertyChanged(nameof(RotationText));
        OnPropertyChanged(nameof(SelectedOptionShapeName));
        RotateSelectedSlateCommand.RaiseCanExecuteChanged();
        RemoveSelectedPlacementCommand.RaiseCanExecuteChanged();
        if (rebuildBoard)
        {
            RefreshBoardCells();
        }
    }

    private void RefreshBoardCells()
    {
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
                        DivinitySlatePalette.EmptyGlyph,
                        string.Empty, string.Empty, OnBoardCellClicked));
                    continue;
                }

                DivinityPlacedSlate? placement = _board.GetPlacementAt(row, column);
                if (placement is null)
                {
                    cells.Add(new DivinityBoardCellViewModel(
                        row, column, true,
                        DivinitySlatePalette.EmptyBackground,
                        DivinitySlatePalette.EmptyBorder,
                        DivinitySlatePalette.EmptyGlyph,
                        string.Empty,
                        "黑色格子：可放置神格石板",
                        OnBoardCellClicked));
                    continue;
                }

                bool selected = placement.InstanceId == _selectedPlacementId;
                cells.Add(new DivinityBoardCellViewModel(
                    row, column, true,
                    DivinitySlatePalette.BackgroundBrush(placement.Kind, placement.CategoryId),
                    selected
                        ? DivinitySlatePalette.SelectedBorder
                        : DivinitySlatePalette.BorderBrush(placement.Kind, placement.CategoryId),
                    DivinitySlatePalette.GlyphBrush(placement.Kind, placement.CategoryId),
                    GlyphForPlacement(placement),
                    $"{placement.DisplayName}\n{placement.Shape.Name} · 点击查看 / 移除",
                    OnBoardCellClicked));
            }
        }

        BoardCells = cells;
        OnPropertyChanged(nameof(BoardSummaryText));
    }

    private static string GlyphForNonLegendary(string categoryId) => categoryId switch
    {
        "hunting" => "狩",
        "deception" => "欺",
        "knowledge" => "知",
        "war" => "征",
        "machines" => "机",
        "might" => "巨",
        _ => "石",
    };

    private static string GlyphForPlacement(DivinityPlacedSlate placement) => placement.Kind switch
    {
        DivinitySlateKind.Legendary => "传",
        DivinitySlateKind.NetherKing => "冥",
        _ => GlyphForNonLegendary(placement.CategoryId),
    };
}
