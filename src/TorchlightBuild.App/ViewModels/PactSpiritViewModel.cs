using TorchlightBuild.Core.PactSpirits;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 「契灵」页：以契约板为中心，整合战斗契灵选择、命运安装/移除、手动契约板加点与掉落契灵数据。
/// 战斗契灵由契约板中央 3 个槽位直接选择；命运在契约板页面直接编辑；安装命运会抵消该契灵原属性与契约点加成。
/// </summary>
public sealed class PactSpiritViewModel : ObservableObject
{
    private const double BoardCenterX = 380;
    private const double BoardCenterY = 280;
    private const double BoardNodeSize = 36;
    private const int BoardMaxManualBasePoints = 30;

    private readonly PactSpiritDatabase _database;
    private readonly DestinyDatabase _destinyDatabase;
    private readonly PactSpiritLoadout _loadout;
    private readonly PactBoardPlan _boardPlan;
    private readonly List<PactSpiritCatalogItemViewModel> _battleAllItems;
    private readonly List<PactSpiritCatalogItemViewModel> _dropAllItems;
    private readonly List<DestinyCatalogItemViewModel> _destinyAllItems;
    private readonly List<PactSpiritSlotViewModel> _battleSlotViewModels;
    private readonly List<PactBoardNodeViewModel> _boardNodeViewModels;

    private readonly HashSet<PactSpiritCategory> _selectedBattleCategories = new();
    private readonly HashSet<PactSpiritRarity> _selectedBattleRarities = new();
    private readonly HashSet<PactSpiritRarity> _selectedDropRarities = new();

    private PactSpiritTabOptionViewModel _selectedTab;
    private DestinyFilterOptionViewModel _selectedDestinyFilter;
    private PactSpiritSlotViewModel _selectedSlot;
    private PactBoardNodeViewModel? _selectedBoardNode;
    private PactSpiritCatalogItemViewModel? _selectedBattleCatalogItem;
    private DestinyCatalogItemViewModel? _selectedDestinyCatalogItem;
    private IReadOnlyList<PactSpiritCatalogItemViewModel> _battleCatalog =
        Array.Empty<PactSpiritCatalogItemViewModel>();
    private IReadOnlyList<PactSpiritCatalogItemViewModel> _dropCatalog =
        Array.Empty<PactSpiritCatalogItemViewModel>();
    private IReadOnlyList<DestinyCatalogItemViewModel> _destinyCatalog =
        Array.Empty<DestinyCatalogItemViewModel>();
    private IReadOnlyList<PactGainGroupViewModel> _pactSpiritGains =
        Array.Empty<PactGainGroupViewModel>();
    private IReadOnlyList<PactGainGroupViewModel> _destinyGains =
        Array.Empty<PactGainGroupViewModel>();
    private IReadOnlyList<PactGainGroupViewModel> _boardNodeGains =
        Array.Empty<PactGainGroupViewModel>();
    private string _battleQuery = string.Empty;
    private string _dropQuery = string.Empty;
    private string _destinyQuery = string.Empty;
    private bool _isBattlePickerOpen;
    private bool _isDestinyPickerOpen;
    private bool _isNodeEditorOpen;
    private int _battlePickerSlotIndex;
    private int _destinyPickerSlotIndex;
    private string _destinyPickerFeedback = string.Empty;

    public PactSpiritViewModel()
    {
        _database = PactSpiritDatabase.Default;
        _destinyDatabase = DestinyDatabase.Default;
        _loadout = new PactSpiritLoadout(_database.MaxBattleSlots);
        _boardPlan = PactBoardPlan.CreateDefault();

        _battleSlotViewModels = _loadout.BattleSlots
            .Select(slot => new PactSpiritSlotViewModel(
                slot,
                SelectSlot,
                RemoveDestiny,
                destiny => _loadout.IsDestinyActive(destiny)))
            .ToList();
        _selectedSlot = _battleSlotViewModels[0];
        _selectedSlot.IsSelected = true;

        _battleAllItems = _database.Battle
            .Select(item => new PactSpiritCatalogItemViewModel(item))
            .ToList();
        _dropAllItems = _database.Drops
            .Select(item => new PactSpiritCatalogItemViewModel(item))
            .ToList();
        _destinyAllItems = _destinyDatabase.All
            .Select(item => new DestinyCatalogItemViewModel(item))
            .ToList();

        _boardNodeViewModels = _boardPlan.Nodes
            .Select(node =>
            {
                (double left, double top) = BoardPosition(node);
                return new PactBoardNodeViewModel(node, left, top, OpenNodeEditor, OnBoardChanged);
            })
            .ToList();
        if (_boardNodeViewModels.Count > 0)
        {
            _selectedBoardNode = _boardNodeViewModels[0];
            _selectedBoardNode.IsSelected = true;
        }

        var battleCategoryFilters = new List<PactSpiritFilterOptionViewModel>
        {
            new($"全部 {_database.BattleCount}", null, null, ToggleBattleCategoryFilter),
        };
        foreach (PactSpiritCategory category in PactSpiritCategories.Battle)
        {
            battleCategoryFilters.Add(new PactSpiritFilterOptionViewModel(
                $"{category.DisplayName()} {_database.CountByCategory(category)}",
                category,
                null,
                ToggleBattleCategoryFilter));
        }

        BattleCategoryFilters = battleCategoryFilters;

        var battleRarityFilters = new List<PactSpiritFilterOptionViewModel>
        {
            new($"全部 {_database.BattleCount}", null, null, ToggleBattleRarityFilter),
        };
        foreach (PactSpiritRarity rarity in PactSpiritRarities.All)
        {
            int count = _database.Battle.Count(item => item.Rarity == rarity);
            battleRarityFilters.Add(new PactSpiritFilterOptionViewModel(
                $"{rarity.DisplayName()} {count}",
                null,
                rarity,
                ToggleBattleRarityFilter));
        }

        BattleRarityFilters = battleRarityFilters;

        var dropFilters = new List<PactSpiritFilterOptionViewModel>
        {
            new($"全部 {_database.DropCount}", null, null, ToggleDropRarityFilter),
        };
        foreach (PactSpiritRarity rarity in PactSpiritRarities.All)
        {
            int count = _database.Drops.Count(item => item.Rarity == rarity);
            dropFilters.Add(new PactSpiritFilterOptionViewModel(
                $"{rarity.DisplayName()} {count}",
                null,
                rarity,
                ToggleDropRarityFilter));
        }

        DropFilters = dropFilters;

        var destinyFilters = new List<DestinyFilterOptionViewModel>
        {
            new($"全部 {_destinyDatabase.Count}", null, SelectDestinyFilter),
            new($"小型宿命 {_destinyDatabase.SmallCount}", DestinyCategory.Small, SelectDestinyFilter),
            new($"中型宿命 {_destinyDatabase.MediumCount}", DestinyCategory.Medium, SelectDestinyFilter),
            new($"天命 {_destinyDatabase.KismetCount}", DestinyCategory.Kismet, SelectDestinyFilter),
            new($"双生天命 {_destinyDatabase.DualKismetCount}", DestinyCategory.DualKismet, SelectDestinyFilter),
            new($"未定宿命 {_destinyDatabase.UndeterminedCount}", DestinyCategory.Undetermined, SelectDestinyFilter),
        };
        DestinyFilters = destinyFilters;
        _selectedDestinyFilter = destinyFilters[0];
        _selectedDestinyFilter.IsSelected = true;

        SubTabs = new List<PactSpiritTabOptionViewModel>
        {
            new("board", "契约板", SelectTab),
            new("drop", "掉落契灵", SelectTab),
        };
        _selectedTab = SubTabs[0];
        _selectedTab.IsSelected = true;

        OpenBattlePickerCommand = new RelayCommand(OpenBattlePicker);
        OpenSelectedSlotPickerCommand = new RelayCommand(OpenSelectedSlotPicker);
        CloseBattlePickerCommand = new RelayCommand(() => IsBattlePickerOpen = false);
        ConfirmBattlePickerCommand = new RelayCommand(ConfirmBattlePicker, () => HasSelectedBattleItem);
        OpenDestinyPickerCommand = new RelayCommand(OpenDestinyPicker, () => _selectedSlot.HasPactSpirit);
        CloseDestinyPickerCommand = new RelayCommand(() => IsDestinyPickerOpen = false);
        InstallDestinyCommand = new RelayCommand(InstallSelectedDestiny, () => HasSelectedDestinyItem);
        CloseNodeEditorCommand = new RelayCommand(() => IsNodeEditorOpen = false);

        ClearSelectedSlotCommand = new RelayCommand(ClearSelectedSlot, () => CanClearSelectedSlot);
        IncreaseBoardBasePointsCommand = new RelayCommand(() => AdjustBoardBasePoints(1));
        DecreaseBoardBasePointsCommand = new RelayCommand(() => AdjustBoardBasePoints(-1));
        ResetBoardCommand = new RelayCommand(ResetBoard);

        RefreshBattleFilterSelection();
        RefreshDropFilterSelection();
        ApplyBattleFilter();
        ApplyDropFilter();
        ApplyDestinyFilter();
        RefreshGainsSummary();
    }

    // ==================== 页面 / 子页签 ====================

    public IReadOnlyList<PactSpiritTabOptionViewModel> SubTabs { get; }

    public string HeaderSummaryText =>
        $"{_database.BattleCount} 战斗 · {_database.DropCount} 掉落 · 已选 {_loadout.Count}/{_loadout.SlotCount}";

    public bool IsBoardTab => _selectedTab.Key == "board";

    public bool IsDropTab => _selectedTab.Key == "drop";

    public string SourceText => $"数据来源：{_database.Source} / {_destinyDatabase.Source} · 抓取日期：{_database.FetchedAt}";

    public string RulesText =>
        "帮助手册：战斗契灵与掉落契灵各可同时结契 3 个；契约板分为战斗 / 掉落契约板，每个契约板 3 个区域（内环 18 / 中环 9 / 外环 3 节点）。" +
        "命运资格上限：小型宿命 9 / 中型宿命 4 / 天命 5；双生天命需同时安装 2 个相同条目才激活。" +
        "安装命运后，对应契灵的原属性与契约点加成会被抵消。";

    public string DestinyCapacitySummary =>
        $"命运资格：小型宿命 {_loadout.SmallDestinyCount}/{_destinyDatabase.MaxSmall} · " +
        $"中型宿命 {_loadout.MediumDestinyCount}/{_destinyDatabase.MaxMedium} · " +
        $"天命 {_loadout.KismetDestinyCount}/{_destinyDatabase.MaxKismet} · " +
        $"未定宿命 {_loadout.UndeterminedDestinyCount}/{_destinyDatabase.MaxUndetermined}";

    // ==================== 战斗契灵槽位 / 选择弹窗 ====================

    public IReadOnlyList<PactSpiritSlotViewModel> BattleSlots => _battleSlotViewModels;

    public PactSpiritSlotViewModel SelectedSlot => _selectedSlot;

    public bool CanClearSelectedSlot => _selectedSlot.HasPactSpirit;

    public string SelectedSlotHeaderText => $"当前操作槽位：{_selectedSlot.DisplayName} · {_selectedSlot.Name}";

    public string BattleSelectionSummary => $"已选 {_loadout.Count} / {_loadout.SlotCount}";

    public IReadOnlyList<PactSpiritFilterOptionViewModel> BattleCategoryFilters { get; }

    public IReadOnlyList<PactSpiritFilterOptionViewModel> BattleRarityFilters { get; }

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
                ConfirmBattlePickerCommand.RaiseCanExecuteChanged();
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

    public bool IsBattlePickerOpen
    {
        get => _isBattlePickerOpen;
        set
        {
            if (SetProperty(ref _isBattlePickerOpen, value))
            {
                OnPropertyChanged(nameof(BattlePickerTitle));
            }
        }
    }

    public string BattlePickerTitle =>
        $"选择战斗契灵 · {_loadout.BattleSlots[Math.Clamp(_battlePickerSlotIndex, 0, _loadout.SlotCount - 1)].DisplayName}";

    public RelayCommand OpenBattlePickerCommand { get; }

    public RelayCommand OpenSelectedSlotPickerCommand { get; }

    public RelayCommand CloseBattlePickerCommand { get; }

    public RelayCommand ConfirmBattlePickerCommand { get; }

    // ==================== 命运选择弹窗 ====================

    public IReadOnlyList<DestinyFilterOptionViewModel> DestinyFilters { get; }

    public IReadOnlyList<DestinyCatalogItemViewModel> DestinyCatalog
    {
        get => _destinyCatalog;
        private set => SetProperty(ref _destinyCatalog, value);
    }

    public DestinyCatalogItemViewModel? SelectedDestinyCatalogItem
    {
        get => _selectedDestinyCatalogItem;
        set
        {
            if (SetProperty(ref _selectedDestinyCatalogItem, value))
            {
                OnPropertyChanged(nameof(HasSelectedDestinyItem));
                InstallDestinyCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool HasSelectedDestinyItem => _selectedDestinyCatalogItem is not null;

    public string DestinyResultText => $"{DestinyCatalog.Count} / {_destinyDatabase.Count} 条";

    public string DestinyQuery
    {
        get => _destinyQuery;
        set
        {
            if (SetProperty(ref _destinyQuery, value ?? string.Empty))
            {
                ApplyDestinyFilter();
            }
        }
    }

    public bool IsDestinyPickerOpen
    {
        get => _isDestinyPickerOpen;
        set
        {
            if (SetProperty(ref _isDestinyPickerOpen, value))
            {
                OnPropertyChanged(nameof(DestinyPickerTitle));
            }
        }
    }

    public string DestinyPickerTitle =>
        $"安装命运 · {_loadout.BattleSlots[Math.Clamp(_destinyPickerSlotIndex, 0, _loadout.SlotCount - 1)].DisplayName}";

    public string DestinyPickerFeedback
    {
        get => _destinyPickerFeedback;
        private set
        {
            if (SetProperty(ref _destinyPickerFeedback, value ?? string.Empty))
            {
                OnPropertyChanged(nameof(HasDestinyPickerFeedback));
            }
        }
    }

    public bool HasDestinyPickerFeedback => !string.IsNullOrWhiteSpace(_destinyPickerFeedback);

    public RelayCommand OpenDestinyPickerCommand { get; }

    public RelayCommand CloseDestinyPickerCommand { get; }

    public RelayCommand InstallDestinyCommand { get; }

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

    // ==================== 契约板（手动规划） ====================

    public IReadOnlyList<PactBoardNodeViewModel> BoardNodes => _boardNodeViewModels;

    public PactBoardNodeViewModel? SelectedBoardNode
    {
        get => _selectedBoardNode;
        private set
        {
            if (SetProperty(ref _selectedBoardNode, value))
            {
                OnPropertyChanged(nameof(HasSelectedBoardNode));
                OnPropertyChanged(nameof(NodeEditorTitle));
            }
        }
    }

    public bool HasSelectedBoardNode => _selectedBoardNode is not null;

    public string NodeEditorTitle => _selectedBoardNode?.Label ?? "节点编辑";

    public bool IsNodeEditorOpen
    {
        get => _isNodeEditorOpen;
        set => SetProperty(ref _isNodeEditorOpen, value);
    }

    public RelayCommand CloseNodeEditorCommand { get; }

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

    public string BoardCenterHint => "点击中央 3 个槽位选择 / 更换战斗契灵；右侧编辑命运；点击节点录入效果。";

    public RelayCommand IncreaseBoardBasePointsCommand { get; }

    public RelayCommand DecreaseBoardBasePointsCommand { get; }

    public RelayCommand ResetBoardCommand { get; }

    public RelayCommand ClearSelectedSlotCommand { get; }

    // ==================== 已生效增益统计 ====================

    public IReadOnlyList<PactGainGroupViewModel> PactSpiritGains
    {
        get => _pactSpiritGains;
        private set
        {
            if (SetProperty(ref _pactSpiritGains, value))
            {
                OnPropertyChanged(nameof(HasPactSpiritGains));
            }
        }
    }

    public IReadOnlyList<PactGainGroupViewModel> DestinyGains
    {
        get => _destinyGains;
        private set
        {
            if (SetProperty(ref _destinyGains, value))
            {
                OnPropertyChanged(nameof(HasDestinyGains));
            }
        }
    }

    public IReadOnlyList<PactGainGroupViewModel> BoardNodeGains
    {
        get => _boardNodeGains;
        private set
        {
            if (SetProperty(ref _boardNodeGains, value))
            {
                OnPropertyChanged(nameof(HasBoardNodeGains));
            }
        }
    }

    public bool HasPactSpiritGains => PactSpiritGains.Count > 0;

    public bool HasDestinyGains => DestinyGains.Count > 0;

    public bool HasBoardNodeGains => BoardNodeGains.Count > 0;

    public string PactSpiritGainSummaryText
    {
        get
        {
            int total = _loadout.Count;
            int offset = _loadout.BattleSlots.Count(slot => slot.IsOffset);
            if (total == 0)
            {
                return "尚未选择战斗契灵";
            }

            return $"{total} 个战斗契灵 · {total - offset} 个生效 · {offset} 个已抵消";
        }
    }

    public string DestinyGainSummaryText
    {
        get
        {
            int total = _loadout.InstalledDestinies.Count;
            if (total == 0)
            {
                return "尚未安装命运";
            }

            int inactive = _loadout.InstalledDestinies.Count(item => !item.IsActive);
            return $"{total} 件命运 · {total - inactive} 件生效 · {inactive} 件未激活";
        }
    }

    public string BoardNodeGainSummaryText
    {
        get
        {
            int active = BoardNodes.Count(node => node.IsActive);
            return active == 0 ? "暂无已点亮节点" : $"已点亮 {active} 个节点";
        }
    }

    // ==================== 子页签 / 筛选 ====================

    private void SelectTab(PactSpiritTabOptionViewModel tab)
    {
        if (ReferenceEquals(_selectedTab, tab))
        {
            return;
        }

        _selectedTab.IsSelected = false;
        _selectedTab = tab;
        _selectedTab.IsSelected = true;
        OnPropertyChanged(nameof(IsBoardTab));
        OnPropertyChanged(nameof(IsDropTab));
    }

    private void ToggleBattleCategoryFilter(PactSpiritFilterOptionViewModel option)
    {
        if (option.Category is { } category)
        {
            if (!_selectedBattleCategories.Remove(category))
            {
                _selectedBattleCategories.Add(category);
            }
        }
        else
        {
            _selectedBattleCategories.Clear();
        }

        RefreshBattleFilterSelection();
        ApplyBattleFilter();
    }

    private void ToggleBattleRarityFilter(PactSpiritFilterOptionViewModel option)
    {
        if (option.Rarity is { } rarity)
        {
            if (!_selectedBattleRarities.Remove(rarity))
            {
                _selectedBattleRarities.Add(rarity);
            }
        }
        else
        {
            _selectedBattleRarities.Clear();
        }

        RefreshBattleFilterSelection();
        ApplyBattleFilter();
    }

    private void ToggleDropRarityFilter(PactSpiritFilterOptionViewModel option)
    {
        if (option.Rarity is { } rarity)
        {
            if (!_selectedDropRarities.Remove(rarity))
            {
                _selectedDropRarities.Add(rarity);
            }
        }
        else
        {
            _selectedDropRarities.Clear();
        }

        RefreshDropFilterSelection();
        ApplyDropFilter();
    }

    private void RefreshBattleFilterSelection()
    {
        foreach (PactSpiritFilterOptionViewModel candidate in BattleCategoryFilters)
        {
            candidate.IsSelected = candidate.Category is { } category
                ? _selectedBattleCategories.Contains(category)
                : _selectedBattleCategories.Count == 0;
        }

        foreach (PactSpiritFilterOptionViewModel candidate in BattleRarityFilters)
        {
            candidate.IsSelected = candidate.Rarity is { } rarity
                ? _selectedBattleRarities.Contains(rarity)
                : _selectedBattleRarities.Count == 0;
        }
    }

    private void RefreshDropFilterSelection()
    {
        foreach (PactSpiritFilterOptionViewModel candidate in DropFilters)
        {
            candidate.IsSelected = candidate.Rarity is { } rarity
                ? _selectedDropRarities.Contains(rarity)
                : _selectedDropRarities.Count == 0;
        }
    }

    private void SelectDestinyFilter(DestinyFilterOptionViewModel option)
    {
        foreach (DestinyFilterOptionViewModel candidate in DestinyFilters)
        {
            candidate.IsSelected = ReferenceEquals(candidate, option);
        }

        _selectedDestinyFilter = option;
        ApplyDestinyFilter();
    }

    private void ApplyBattleFilter()
    {
        IEnumerable<PactSpiritCatalogItemViewModel> source = _battleAllItems;
        if (_selectedBattleCategories.Count > 0)
        {
            source = source.Where(item => _selectedBattleCategories.Contains(item.Definition.Category));
        }

        if (_selectedBattleRarities.Count > 0)
        {
            source = source.Where(item => _selectedBattleRarities.Contains(item.Definition.Rarity));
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
        ConfirmBattlePickerCommand.RaiseCanExecuteChanged();
    }

    private void ApplyDropFilter()
    {
        IEnumerable<PactSpiritCatalogItemViewModel> source = _dropAllItems;
        if (_selectedDropRarities.Count > 0)
        {
            source = source.Where(item => _selectedDropRarities.Contains(item.Definition.Rarity));
        }

        if (!string.IsNullOrWhiteSpace(_dropQuery))
        {
            source = source.Where(item => MatchesQuery(item.SearchText, _dropQuery));
        }

        DropCatalog = source.ToList();
        OnPropertyChanged(nameof(DropResultText));
    }

    private void ApplyDestinyFilter()
    {
        IEnumerable<DestinyCatalogItemViewModel> source = _destinyAllItems;
        if (_selectedDestinyFilter.Category is { } category)
        {
            source = source.Where(item => item.Definition.Category == category);
        }

        if (!string.IsNullOrWhiteSpace(_destinyQuery))
        {
            source = source.Where(item => MatchesQuery(item.SearchText, _destinyQuery));
        }

        List<DestinyCatalogItemViewModel> result = source.ToList();
        string? selectedId = _selectedDestinyCatalogItem?.Id;
        DestinyCatalog = result;

        if (result.Count == 0)
        {
            SelectedDestinyCatalogItem = null;
        }
        else if (selectedId is null || result.All(item => item.Id != selectedId))
        {
            SelectedDestinyCatalogItem = result[0];
        }
        else
        {
            OnPropertyChanged(nameof(HasSelectedDestinyItem));
        }

        OnPropertyChanged(nameof(DestinyResultText));
        InstallDestinyCommand.RaiseCanExecuteChanged();
    }

    // ==================== 槽位 / 选择 / 安装 / 移除 ====================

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
        ClearSelectedSlotCommand.RaiseCanExecuteChanged();
        OpenDestinyPickerCommand.RaiseCanExecuteChanged();
    }

    private void OpenBattlePicker(object? parameter)
    {
        if (!TryGetSlotIndex(parameter, out int slotIndex))
        {
            return;
        }

        SelectSlot(_battleSlotViewModels[slotIndex]);
        _battlePickerSlotIndex = slotIndex;
        OnPropertyChanged(nameof(BattlePickerTitle));

        PactSpiritDefinition? current = _loadout.BattleSlots[slotIndex].PactSpirit;
        if (current is not null)
        {
            SelectedBattleCatalogItem = _battleAllItems.FirstOrDefault(item => item.Id == current.Id)
                ?? BattleCatalog.FirstOrDefault();
        }

        DestinyPickerFeedback = string.Empty;
        IsBattlePickerOpen = true;
    }

    private void OpenSelectedSlotPicker() => OpenBattlePicker(_selectedSlot.Index);

    private void ConfirmBattlePicker()
    {
        if (_selectedBattleCatalogItem is null || !TryGetSlotIndex(_battlePickerSlotIndex, out int slotIndex))
        {
            return;
        }

        if (_loadout.SetBattle(slotIndex, _selectedBattleCatalogItem.Definition))
        {
            RefreshAfterLoadoutChanged();
        }

        IsBattlePickerOpen = false;
    }

    private void OpenDestinyPicker()
    {
        if (!_selectedSlot.HasPactSpirit)
        {
            return;
        }

        _destinyPickerSlotIndex = _selectedSlot.Index;
        OnPropertyChanged(nameof(DestinyPickerTitle));
        DestinyPickerFeedback = string.Empty;
        IsDestinyPickerOpen = true;
    }

    private void InstallSelectedDestiny()
    {
        if (_selectedDestinyCatalogItem is null || !TryGetSlotIndex(_destinyPickerSlotIndex, out int slotIndex))
        {
            return;
        }

        if (_loadout.InstallDestiny(slotIndex, _selectedDestinyCatalogItem.Definition, out string? reason))
        {
            DestinyPickerFeedback = string.Empty;
            IsDestinyPickerOpen = false;
            RefreshAfterLoadoutChanged();
        }
        else
        {
            DestinyPickerFeedback = reason ?? "无法安装这条命运。";
        }
    }

    private void RemoveDestiny(int slotIndex, int destinyIndex)
    {
        if (_loadout.RemoveDestiny(slotIndex, destinyIndex))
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
        OnPropertyChanged(nameof(DestinyCapacitySummary));
        ClearSelectedSlotCommand.RaiseCanExecuteChanged();
        OpenDestinyPickerCommand.RaiseCanExecuteChanged();

        NotifyBoardPointProperties();
        RefreshGainsSummary();
    }

    // ==================== 契约节点 / 点数 ====================

    private void OpenNodeEditor(PactBoardNodeViewModel node)
    {
        if (!ReferenceEquals(_selectedBoardNode, node))
        {
            if (_selectedBoardNode is not null)
            {
                _selectedBoardNode.IsSelected = false;
            }

            _selectedBoardNode = node;
            node.IsSelected = true;
            OnPropertyChanged(nameof(SelectedBoardNode));
            OnPropertyChanged(nameof(HasSelectedBoardNode));
            OnPropertyChanged(nameof(NodeEditorTitle));
        }

        IsNodeEditorOpen = true;
    }

    private void OnBoardChanged()
    {
        NotifyBoardPointProperties();
        RefreshGainsSummary();
    }

    private void NotifyBoardPointProperties()
    {
        OnPropertyChanged(nameof(BoardManualBasePoints));
        OnPropertyChanged(nameof(BoardManualBasePointsText));
        OnPropertyChanged(nameof(BoardPactSpiritBonusPoints));
        OnPropertyChanged(nameof(BoardPactSpiritBonusText));
        OnPropertyChanged(nameof(BoardAvailablePoints));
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
        NotifyBoardPointProperties();
    }

    private void ResetBoard()
    {
        _boardPlan.Reset();
        foreach (PactBoardNodeViewModel node in _boardNodeViewModels)
        {
            node.RefreshFromModel();
        }

        NotifyBoardPointProperties();
        RefreshGainsSummary();
    }

    // ==================== 增益统计 ====================

    private void RefreshGainsSummary()
    {
        var pactGroups = new List<PactGainGroupViewModel>();
        foreach (PactSpiritSlot slot in _loadout.BattleSlots)
        {
            PactSpiritDefinition? definition = slot.PactSpirit;
            if (definition is null)
            {
                continue;
            }

            var lines = new List<string>();
            lines.AddRange(definition.EnhancementModifiers);
            lines.AddRange(definition.AscensionRewards);
            if (!string.IsNullOrWhiteSpace(definition.ContractPointText))
            {
                lines.Add(definition.ContractPointText);
            }

            pactGroups.Add(new PactGainGroupViewModel(
                $"{slot.DisplayName} · {definition.Name}",
                lines.Count > 0 ? lines : new List<string> { "（无原始词条）" },
                slot.IsOffset ? "已抵消" : "生效",
                slot.IsOffset));
        }

        var destinyGroups = new List<PactGainGroupViewModel>();
        foreach (InstalledDestiny installed in _loadout.InstalledDestinies)
        {
            DestinyDefinition destiny = installed.Destiny;
            var lines = destiny.EffectLines.Count > 0
                ? destiny.EffectLines.ToList()
                : new List<string> { "（无效果文本）" };
            destinyGroups.Add(new PactGainGroupViewModel(
                $"{installed.SlotDisplayName} · {destiny.Name}",
                lines,
                installed.IsActive ? "生效" : "未激活",
                !installed.IsActive));
        }

        var nodeGroups = new List<PactGainGroupViewModel>();
        foreach (PactBoardNodeViewModel node in _boardNodeViewModels.Where(node => node.IsActive))
        {
            var lines = string.IsNullOrWhiteSpace(node.Effect)
                ? new List<string> { "（未填写效果）" }
                : node.Effect
                    .Replace("\r", string.Empty, StringComparison.Ordinal)
                    .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .ToList();
            nodeGroups.Add(new PactGainGroupViewModel(node.Label, lines, "已点亮", false));
        }

        PactSpiritGains = pactGroups;
        DestinyGains = destinyGroups;
        BoardNodeGains = nodeGroups;
        OnPropertyChanged(nameof(PactSpiritGainSummaryText));
        OnPropertyChanged(nameof(DestinyGainSummaryText));
        OnPropertyChanged(nameof(BoardNodeGainSummaryText));
    }

    // ==================== 工具方法 ====================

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
