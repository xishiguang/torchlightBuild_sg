using TorchlightBuild.Core.PactSpirits;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 「契灵」页：战斗契灵配置、掉落契灵数据、手动战斗契约板，以及后续命运系统的整合入口。
/// 节点数据与契约板内容不在 tlidb 中，因此契约板名称 / 效果由用户手动录入。
/// </summary>
public sealed class PactSpiritViewModel : ObservableObject
{
    private const double BoardCenterX = 380;
    private const double BoardCenterY = 280;
    private const double BoardNodeSize = 36;
    private const int BoardMaxManualBasePoints = 30;

    private readonly PactSpiritDatabase _database;
    private readonly PactSpiritLoadout _loadout;
    private readonly PactBoardPlan _boardPlan;
    private readonly List<PactSpiritCatalogItemViewModel> _battleAllItems;
    private readonly List<PactSpiritCatalogItemViewModel> _dropAllItems;
    private readonly List<PactSpiritSlotViewModel> _battleSlotViewModels;
    private readonly List<PactBoardNodeViewModel> _boardNodeViewModels;

    private PactSpiritTabOptionViewModel _selectedTab;
    private PactSpiritFilterOptionViewModel _selectedBattleFilter;
    private PactSpiritFilterOptionViewModel _selectedDropFilter;
    private PactSpiritSlotViewModel _selectedSlot;
    private PactBoardNodeViewModel? _selectedBoardNode;
    private PactSpiritCatalogItemViewModel? _selectedBattleCatalogItem;
    private IReadOnlyList<PactSpiritCatalogItemViewModel> _battleCatalog =
        Array.Empty<PactSpiritCatalogItemViewModel>();
    private IReadOnlyList<PactSpiritCatalogItemViewModel> _dropCatalog =
        Array.Empty<PactSpiritCatalogItemViewModel>();
    private string _battleQuery = string.Empty;
    private string _dropQuery = string.Empty;

    public PactSpiritViewModel()
    {
        _database = PactSpiritDatabase.Default;
        _loadout = new PactSpiritLoadout(_database.MaxBattleSlots);
        _boardPlan = PactBoardPlan.CreateDefault();

        _battleSlotViewModels = _loadout.BattleSlots
            .Select(slot => new PactSpiritSlotViewModel(slot, SelectSlot))
            .ToList();
        _selectedSlot = _battleSlotViewModels[0];
        _selectedSlot.IsSelected = true;

        _battleAllItems = _database.Battle
            .Select(item => new PactSpiritCatalogItemViewModel(item))
            .ToList();
        _dropAllItems = _database.Drops
            .Select(item => new PactSpiritCatalogItemViewModel(item))
            .ToList();

        _boardNodeViewModels = _boardPlan.Nodes
            .Select(node =>
            {
                (double left, double top) = BoardPosition(node);
                return new PactBoardNodeViewModel(node, left, top, SelectBoardNode, OnBoardActiveChanged);
            })
            .ToList();
        if (_boardNodeViewModels.Count > 0)
        {
            _selectedBoardNode = _boardNodeViewModels[0];
            _selectedBoardNode.IsSelected = true;
        }

        var battleFilters = new List<PactSpiritFilterOptionViewModel>
        {
            new($"全部 {_database.BattleCount}", null, null, SelectBattleFilter),
        };
        foreach (PactSpiritCategory category in PactSpiritCategories.Battle)
        {
            battleFilters.Add(new PactSpiritFilterOptionViewModel(
                $"{category.DisplayName()} {_database.CountByCategory(category)}",
                category,
                null,
                SelectBattleFilter));
        }

        BattleFilters = battleFilters;
        _selectedBattleFilter = battleFilters[0];
        _selectedBattleFilter.IsSelected = true;

        var dropFilters = new List<PactSpiritFilterOptionViewModel>
        {
            new($"全部 {_database.DropCount}", null, null, SelectDropFilter),
        };
        foreach (PactSpiritRarity rarity in PactSpiritRarities.All)
        {
            int count = _database.Drops.Count(item => item.Rarity == rarity);
            dropFilters.Add(new PactSpiritFilterOptionViewModel(
                $"{rarity.DisplayName()} {count}",
                null,
                rarity,
                SelectDropFilter));
        }

        DropFilters = dropFilters;
        _selectedDropFilter = dropFilters[0];
        _selectedDropFilter.IsSelected = true;

        SubTabs = new List<PactSpiritTabOptionViewModel>
        {
            new("battle", "战斗契灵", SelectTab),
            new("board", "契约板 · 手动规划", SelectTab),
            new("destiny", "命运", SelectTab),
            new("drop", "掉落契灵", SelectTab),
        };
        _selectedTab = SubTabs[0];
        _selectedTab.IsSelected = true;

        EquipToSlotCommand = new RelayCommand(EquipToSlot);
        ClearSelectedSlotCommand = new RelayCommand(ClearSelectedSlot, () => CanClearSelectedSlot);
        IncreaseBoardBasePointsCommand = new RelayCommand(() => AdjustBoardBasePoints(1));
        DecreaseBoardBasePointsCommand = new RelayCommand(() => AdjustBoardBasePoints(-1));
        ResetBoardCommand = new RelayCommand(ResetBoard);

        ApplyBattleFilter();
        ApplyDropFilter();
    }

    // ==================== 页面 / 子页签 ====================

    public IReadOnlyList<PactSpiritTabOptionViewModel> SubTabs { get; }

    public string HeaderSummaryText =>
        $"{_database.BattleCount} 战斗 · {_database.DropCount} 掉落 · 已选 {_loadout.Count}/{_loadout.SlotCount}";

    public bool IsBattleTab => _selectedTab.Key == "battle";

    public bool IsBoardTab => _selectedTab.Key == "board";

    public bool IsDestinyTab => _selectedTab.Key == "destiny";

    public bool IsDropTab => _selectedTab.Key == "drop";

    public string SourceText => $"数据来源：{_database.Source} · 抓取日期：{_database.FetchedAt}";

    public string RulesText => string.Join("\n", _database.Rules);

    // ==================== 战斗契灵列表 / 详情 ====================

    public IReadOnlyList<PactSpiritFilterOptionViewModel> BattleFilters { get; }

    public IReadOnlyList<PactSpiritCatalogItemViewModel> BattleCatalog
    {
        get => _battleCatalog;
        private set => SetProperty(ref _battleCatalog, value);
    }

    public PactSpiritCatalogItemViewModel? SelectedBattleCatalogItem
    {
        get => _selectedBattleCatalogItem;
        set
        {
            if (SetProperty(ref _selectedBattleCatalogItem, value))
            {
                OnPropertyChanged(nameof(HasSelectedBattleItem));
            }
        }
    }

    public bool HasSelectedBattleItem => _selectedBattleCatalogItem is not null;

    public string BattleResultText => $"{BattleCatalog.Count} / {_database.BattleCount} 条";

    public string BattleQuery
    {
        get => _battleQuery;
        set
        {
            if (SetProperty(ref _battleQuery, value ?? string.Empty))
            {
                ApplyBattleFilter();
            }
        }
    }

    // ==================== 战斗契灵槽位 ====================

    public IReadOnlyList<PactSpiritSlotViewModel> BattleSlots => _battleSlotViewModels;

    public PactSpiritSlotViewModel SelectedSlot => _selectedSlot;

    public string SelectedSlotHeaderText => $"当前操作槽位：{_selectedSlot.DisplayName} · {_selectedSlot.Name}";

    public string BattleSelectionSummary => $"已选 {_loadout.Count} / {_loadout.SlotCount}";

    public bool CanClearSelectedSlot => _selectedSlot.HasPactSpirit;

    public RelayCommand EquipToSlotCommand { get; }

    public RelayCommand ClearSelectedSlotCommand { get; }

    // ==================== 掉落契灵（仅数据） ====================

    public IReadOnlyList<PactSpiritFilterOptionViewModel> DropFilters { get; }

    public IReadOnlyList<PactSpiritCatalogItemViewModel> DropCatalog
    {
        get => _dropCatalog;
        private set => SetProperty(ref _dropCatalog, value);
    }

    public string DropResultText => $"{DropCatalog.Count} / {_database.DropCount} 条";

    public string DropQuery
    {
        get => _dropQuery;
        set
        {
            if (SetProperty(ref _dropQuery, value ?? string.Empty))
            {
                ApplyDropFilter();
            }
        }
    }

    // ==================== 战斗契约板（手动规划） ====================

    public IReadOnlyList<PactBoardNodeViewModel> BoardNodes => _boardNodeViewModels;

    public PactBoardNodeViewModel? SelectedBoardNode
    {
        get => _selectedBoardNode;
        private set
        {
            if (SetProperty(ref _selectedBoardNode, value))
            {
                OnPropertyChanged(nameof(HasSelectedBoardNode));
            }
        }
    }

    public bool HasSelectedBoardNode => _selectedBoardNode is not null;

    public int BoardManualBasePoints => _boardPlan.ManualBasePoints;

    public string BoardManualBasePointsText => _boardPlan.ManualBasePoints.ToString();

    public int BoardPactSpiritBonusPoints => _loadout.ActiveContractPointBonus;

    public string BoardPactSpiritBonusText => $"+{BoardPactSpiritBonusPoints}";

    public int BoardAvailablePoints => _boardPlan.ManualBasePoints + BoardPactSpiritBonusPoints;

    public int BoardUsedPoints => _boardPlan.UsedPoints;

    public int BoardRemainingPoints => BoardAvailablePoints - BoardUsedPoints;

    public bool BoardOverflow => BoardRemainingPoints < 0;

    public string BoardPointSummary =>
        $"可用 {BoardAvailablePoints} = 手动基础 {BoardManualBasePoints} + 契灵加赠 {BoardPactSpiritBonusPoints}；已用 {BoardUsedPoints}，剩余 {BoardRemainingPoints}";

    public string BoardActiveNodeText => $"已点亮 {BoardNodes.Count(node => node.IsActive)} / {PactBoardPlan.NodeCount}";

    public string BoardCenterHint => "契约板为手动规划区：节点名称 / 效果可逐一点击录入";

    public RelayCommand IncreaseBoardBasePointsCommand { get; }

    public RelayCommand DecreaseBoardBasePointsCommand { get; }

    public RelayCommand ResetBoardCommand { get; }

    // ==================== 命令实现 ====================

    private void SelectTab(PactSpiritTabOptionViewModel tab)
    {
        if (ReferenceEquals(_selectedTab, tab))
        {
            return;
        }

        _selectedTab.IsSelected = false;
        _selectedTab = tab;
        _selectedTab.IsSelected = true;
        OnPropertyChanged(nameof(IsBattleTab));
        OnPropertyChanged(nameof(IsBoardTab));
        OnPropertyChanged(nameof(IsDestinyTab));
        OnPropertyChanged(nameof(IsDropTab));

        if (IsBoardTab && _selectedBoardNode is null && _boardNodeViewModels.Count > 0)
        {
            SelectBoardNode(_boardNodeViewModels[0]);
        }
    }

    private void SelectBattleFilter(PactSpiritFilterOptionViewModel option)
    {
        foreach (PactSpiritFilterOptionViewModel candidate in BattleFilters)
        {
            candidate.IsSelected = ReferenceEquals(candidate, option);
        }

        _selectedBattleFilter = option;
        ApplyBattleFilter();
    }

    private void SelectDropFilter(PactSpiritFilterOptionViewModel option)
    {
        foreach (PactSpiritFilterOptionViewModel candidate in DropFilters)
        {
            candidate.IsSelected = ReferenceEquals(candidate, option);
        }

        _selectedDropFilter = option;
        ApplyDropFilter();
    }

    private void ApplyBattleFilter()
    {
        IEnumerable<PactSpiritCatalogItemViewModel> source = _battleAllItems;
        if (_selectedBattleFilter.Category is { } category)
        {
            source = source.Where(item => item.Definition.Category == category);
        }

        if (!string.IsNullOrWhiteSpace(_battleQuery))
        {
            source = source.Where(item => MatchesQuery(item.SearchText, _battleQuery));
        }

        List<PactSpiritCatalogItemViewModel> result = source.ToList();
        string? selectedId = _selectedBattleCatalogItem?.Id;
        BattleCatalog = result;

        if (result.Count == 0)
        {
            SelectedBattleCatalogItem = null;
        }
        else if (selectedId is null || result.All(item => item.Id != selectedId))
        {
            SelectedBattleCatalogItem = result[0];
        }
        else
        {
            OnPropertyChanged(nameof(HasSelectedBattleItem));
        }

        OnPropertyChanged(nameof(BattleResultText));
    }

    private void ApplyDropFilter()
    {
        IEnumerable<PactSpiritCatalogItemViewModel> source = _dropAllItems;
        if (_selectedDropFilter.Rarity is { } rarity)
        {
            source = source.Where(item => item.Definition.Rarity == rarity);
        }

        if (!string.IsNullOrWhiteSpace(_dropQuery))
        {
            source = source.Where(item => MatchesQuery(item.SearchText, _dropQuery));
        }

        DropCatalog = source.ToList();
        OnPropertyChanged(nameof(DropResultText));
    }

    private void SelectSlot(PactSpiritSlotViewModel slot)
    {
        if (ReferenceEquals(_selectedSlot, slot))
        {
            return;
        }

        foreach (PactSpiritSlotViewModel candidate in _battleSlotViewModels)
        {
            candidate.IsSelected = ReferenceEquals(candidate, slot);
        }

        _selectedSlot = slot;
        OnPropertyChanged(nameof(SelectedSlot));
        OnPropertyChanged(nameof(SelectedSlotHeaderText));
        OnPropertyChanged(nameof(CanClearSelectedSlot));
        OnPropertyChanged(nameof(BattleSelectionSummary));
        ClearSelectedSlotCommand.RaiseCanExecuteChanged();
    }

    private void EquipToSlot(object? parameter)
    {
        if (_selectedBattleCatalogItem is null || !TryGetSlotIndex(parameter, out int slotIndex))
        {
            return;
        }

        SelectSlot(_battleSlotViewModels[slotIndex]);
        if (_loadout.SetBattle(slotIndex, _selectedBattleCatalogItem.Definition))
        {
            RefreshAfterLoadoutChanged();
        }
    }

    private void ClearSelectedSlot()
    {
        if (!_selectedSlot.HasPactSpirit)
        {
            return;
        }

        if (_loadout.ClearBattle(_selectedSlot.Index))
        {
            RefreshAfterLoadoutChanged();
        }
    }

    private void RefreshAfterLoadoutChanged()
    {
        foreach (PactSpiritSlotViewModel slot in _battleSlotViewModels)
        {
            slot.Refresh();
        }

        OnPropertyChanged(nameof(HeaderSummaryText));
        OnPropertyChanged(nameof(BattleSelectionSummary));
        OnPropertyChanged(nameof(SelectedSlotHeaderText));
        OnPropertyChanged(nameof(CanClearSelectedSlot));
        ClearSelectedSlotCommand.RaiseCanExecuteChanged();

        OnPropertyChanged(nameof(BoardPactSpiritBonusPoints));
        OnPropertyChanged(nameof(BoardPactSpiritBonusText));
        OnPropertyChanged(nameof(BoardAvailablePoints));
        OnPropertyChanged(nameof(BoardRemainingPoints));
        OnPropertyChanged(nameof(BoardOverflow));
        OnPropertyChanged(nameof(BoardPointSummary));
        OnPropertyChanged(nameof(BoardActiveNodeText));
    }

    private static bool TryGetSlotIndex(object? parameter, out int slotIndex)
    {
        switch (parameter)
        {
            case int value:
                slotIndex = value;
                return slotIndex >= 0 && slotIndex < PactSpiritLoadout.MaxBattleSlots;
            case string text when int.TryParse(text, out int parsed):
                slotIndex = parsed;
                return slotIndex >= 0 && slotIndex < PactSpiritLoadout.MaxBattleSlots;
            default:
                slotIndex = -1;
                return false;
        }
    }

    // ==================== 契约板 ====================

    private void SelectBoardNode(PactBoardNodeViewModel node)
    {
        if (ReferenceEquals(_selectedBoardNode, node))
        {
            return;
        }

        if (_selectedBoardNode is not null)
        {
            _selectedBoardNode.IsSelected = false;
        }

        _selectedBoardNode = node;
        node.IsSelected = true;
        OnPropertyChanged(nameof(SelectedBoardNode));
        OnPropertyChanged(nameof(HasSelectedBoardNode));
    }

    private void OnBoardActiveChanged()
    {
        OnPropertyChanged(nameof(BoardUsedPoints));
        OnPropertyChanged(nameof(BoardRemainingPoints));
        OnPropertyChanged(nameof(BoardOverflow));
        OnPropertyChanged(nameof(BoardPointSummary));
        OnPropertyChanged(nameof(BoardActiveNodeText));
    }

    private void AdjustBoardBasePoints(int delta)
    {
        int next = Math.Clamp(_boardPlan.ManualBasePoints + delta, 0, BoardMaxManualBasePoints);
        if (next == _boardPlan.ManualBasePoints)
        {
            return;
        }

        _boardPlan.ManualBasePoints = next;
        OnPropertyChanged(nameof(BoardManualBasePoints));
        OnPropertyChanged(nameof(BoardManualBasePointsText));
        OnPropertyChanged(nameof(BoardAvailablePoints));
        OnPropertyChanged(nameof(BoardRemainingPoints));
        OnPropertyChanged(nameof(BoardOverflow));
        OnPropertyChanged(nameof(BoardPointSummary));
    }

    private void ResetBoard()
    {
        _boardPlan.Reset();
        foreach (PactBoardNodeViewModel node in _boardNodeViewModels)
        {
            node.RefreshFromModel();
        }

        OnPropertyChanged(nameof(BoardManualBasePoints));
        OnPropertyChanged(nameof(BoardManualBasePointsText));
        OnPropertyChanged(nameof(BoardAvailablePoints));
        OnPropertyChanged(nameof(BoardRemainingPoints));
        OnPropertyChanged(nameof(BoardOverflow));
        OnPropertyChanged(nameof(BoardPointSummary));
        OnPropertyChanged(nameof(BoardActiveNodeText));
    }

    private static (double Left, double Top) BoardPosition(PactBoardNode node)
    {
        double centerAngle = node.RegionIndex switch
        {
            0 => -90,
            1 => 30,
            _ => 150,
        };
        double offset = node.Ring switch
        {
            PactBoardRing.Inner => (node.IndexInRing - 2.5) * 20,
            PactBoardRing.Middle => (node.IndexInRing - 1) * 30,
            _ => 0,
        };
        double radius = node.Ring switch
        {
            PactBoardRing.Inner => 135,
            PactBoardRing.Middle => 195,
            _ => 250,
        };
        double radians = (centerAngle + offset) * Math.PI / 180d;
        double x = BoardCenterX + radius * Math.Cos(radians);
        double y = BoardCenterY + radius * Math.Sin(radians);
        return (x - BoardNodeSize / 2d, y - BoardNodeSize / 2d);
    }

    private static bool MatchesQuery(string searchText, string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return true;
        }

        string normalized = searchText ?? string.Empty;
        string[] terms = query.Split(
            new[] { ' ', '\t', '\r', '\n' },
            StringSplitOptions.RemoveEmptyEntries);
        return terms.All(term => normalized.Contains(term, StringComparison.OrdinalIgnoreCase));
    }
}
