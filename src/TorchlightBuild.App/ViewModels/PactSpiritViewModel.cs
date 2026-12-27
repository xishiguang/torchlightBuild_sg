using System.Windows.Media;
using TorchlightBuild.App.Services;
using TorchlightBuild.Core.PactSpirits;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 「契灵」页：以游戏内三区域契约盘为中心。
/// 战斗契灵由契约盘中央 3 个槽位选择；选择后自动点满该契灵专属契约盘的 10 个增益节点。
/// 命运可安装在已点满的内环（Micro）节点上，只替换该节点原本效果，不会使整只契灵失效。
/// 每个战斗契灵还有一个未定宿命槽位，未定宿命会解锁 1~5 个不占用安装资格的额外命运槽位。
/// </summary>
public sealed class PactSpiritViewModel : ObservableObject
{
    private readonly PactSpiritDatabase _database;
    private readonly DestinyDatabase _destinyDatabase;
    private readonly PactSpiritLoadout _loadout;
    private readonly List<PactSpiritCatalogItemViewModel> _battleAllItems;
    private readonly List<PactSpiritCatalogItemViewModel> _dropAllItems;
    private readonly List<DestinyCatalogItemViewModel> _destinyAllItems;
    private readonly List<PactSpiritSlotViewModel> _battleSlotViewModels;
    private readonly DestinyDefinition? _undeterminedFate;
    private readonly int _destinyInstallableCount;

    private readonly HashSet<PactSpiritCategory> _selectedBattleCategories = new();
    private readonly HashSet<PactSpiritRarity> _selectedBattleRarities = new();
    private readonly HashSet<PactSpiritRarity> _selectedDropRarities = new();

    private PactSpiritTabOptionViewModel _selectedTab;
    private DestinyFilterOptionViewModel _selectedDestinyFilter;
    private PactSpiritSlotViewModel _selectedSlot;
    private PactBoardNodeViewModel? _selectedBoardNode;
    private PactBoardNodeViewModel? _pendingFateTarget;
    private PactSpiritCatalogItemViewModel? _selectedBattleCatalogItem;
    private DestinyCatalogItemViewModel? _selectedDestinyCatalogItem;
    private IReadOnlyList<PactSpiritCatalogItemViewModel> _battleCatalog = Array.Empty<PactSpiritCatalogItemViewModel>();
    private IReadOnlyList<PactSpiritCatalogItemViewModel> _dropCatalog = Array.Empty<PactSpiritCatalogItemViewModel>();
    private IReadOnlyList<DestinyCatalogItemViewModel> _destinyCatalog = Array.Empty<DestinyCatalogItemViewModel>();
    private IReadOnlyList<PactBoardNodeViewModel> _boardNodes = Array.Empty<PactBoardNodeViewModel>();
    private IReadOnlyList<PactBoardConnectionViewModel> _boardConnections = Array.Empty<PactBoardConnectionViewModel>();
    private IReadOnlyList<PactGainGroupViewModel> _pactSpiritGains = Array.Empty<PactGainGroupViewModel>();
    private IReadOnlyList<PactGainGroupViewModel> _boardNodeGains = Array.Empty<PactGainGroupViewModel>();
    private IReadOnlyList<PactGainGroupViewModel> _destinyGains = Array.Empty<PactGainGroupViewModel>();
    private string _battleQuery = string.Empty;
    private string _dropQuery = string.Empty;
    private string _destinyQuery = string.Empty;
    private string _destinyPickerFeedback = string.Empty;
    private string _nodeEditorFeedback = string.Empty;
    private bool _isBattlePickerOpen;
    private bool _isDestinyPickerOpen;
    private bool _isNodeEditorOpen;
    private int _battlePickerSlotIndex;
    private int _pendingUndeterminedSlotCount = 3;

    public PactSpiritViewModel()
    {
        _database = PactSpiritDatabase.Default;
        _destinyDatabase = DestinyDatabase.Default;
        _loadout = new PactSpiritLoadout(_database.MaxBattleSlots);
        _undeterminedFate = _destinyDatabase.Undetermined.FirstOrDefault();
        _destinyInstallableCount = _destinyDatabase.Count - _destinyDatabase.UndeterminedCount;

        _battleSlotViewModels = _loadout.BattleSlots
            .Select(slot => new PactSpiritSlotViewModel(slot, _loadout, SelectSlot, RemoveDestiny))
            .ToList();
        _selectedSlot = _battleSlotViewModels[0];
        _selectedSlot.IsSelected = true;

        _battleAllItems = _database.Battle.Select(item => new PactSpiritCatalogItemViewModel(item)).ToList();
        _dropAllItems = _database.Drops.Select(item => new PactSpiritCatalogItemViewModel(item)).ToList();
        _destinyAllItems = _destinyDatabase.All.Select(item => new DestinyCatalogItemViewModel(item)).ToList();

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

        // 命运选择弹窗只用于“安装到内环节点 / 未定宿命扩展槽位”；
        // 未定宿命有独立槽位，从契约盘上的未定宿命槽位安装。
        var destinyFilters = new List<DestinyFilterOptionViewModel>
        {
            new($"全部 {_destinyInstallableCount}", null, SelectDestinyFilter),
            new($"小型宿命 {_destinyDatabase.SmallCount}", DestinyCategory.Small, SelectDestinyFilter),
            new($"中型宿命 {_destinyDatabase.MediumCount}", DestinyCategory.Medium, SelectDestinyFilter),
            new($"天命 {_destinyDatabase.KismetCount}", DestinyCategory.Kismet, SelectDestinyFilter),
            new($"双生天命 {_destinyDatabase.DualKismetCount}", DestinyCategory.DualKismet, SelectDestinyFilter),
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
        CloseDestinyPickerCommand = new RelayCommand(CloseDestinyPicker);
        InstallDestinyCommand = new RelayCommand(InstallSelectedDestiny, () => HasSelectedDestinyItem && _pendingFateTarget is not null);
        CloseNodeEditorCommand = new RelayCommand(CloseNodeEditor);
        OpenNodeFatePickerCommand = new RelayCommand(OpenFatePickerForSelectedNode, () => SelectedNodeCanChangeFate);
        RemoveSelectedNodeFateCommand = new RelayCommand(RemoveSelectedNodeFate, () => SelectedNodeCanChangeFate && SelectedNodeHasFate);
        InstallSelectedUndeterminedFateCommand = new RelayCommand(InstallSelectedUndeterminedFate, () => SelectedNodeIsUndeterminedEmpty);
        RemoveSelectedUndeterminedFateCommand = new RelayCommand(RemoveSelectedUndeterminedFate, () => SelectedNodeIsUndeterminedInstalled);
        IncreaseUndeterminedSlotCountCommand = new RelayCommand(
            () => PendingUndeterminedSlotCount = Math.Min(DestinyRules.MaxExtraFateSlots, PendingUndeterminedSlotCount + 1),
            () => SelectedNodeIsUndeterminedEmpty && PendingUndeterminedSlotCount < DestinyRules.MaxExtraFateSlots);
        DecreaseUndeterminedSlotCountCommand = new RelayCommand(
            () => PendingUndeterminedSlotCount = Math.Max(1, PendingUndeterminedSlotCount - 1),
            () => SelectedNodeIsUndeterminedEmpty && PendingUndeterminedSlotCount > 1);
        ClearSelectedSlotCommand = new RelayCommand(ClearSelectedSlot, () => CanClearSelectedSlot);

        RefreshBattleFilterSelection();
        RefreshDropFilterSelection();
        ApplyBattleFilter();
        ApplyDropFilter();
        ApplyDestinyFilter();
        BuildBoard();
        RefreshGainsSummary();
        RaisedNodeCommandStates();
    }

    // ==================== 页面 / 子页签 ====================

    public IReadOnlyList<PactSpiritTabOptionViewModel> SubTabs { get; }

    public string HeaderSummaryText =>
        $"{_database.BattleCount} 战斗 · {_database.DropCount} 掉落 · 已选 {_loadout.Count}/{_loadout.SlotCount} · 已安装命运 {_loadout.TotalDestinyCount}";

    public bool IsBoardTab => _selectedTab.Key == "board";

    public bool IsDropTab => _selectedTab.Key == "drop";

    public string SourceText => $"数据来源：{_database.Source} / {_destinyDatabase.Source} · 抓取日期：{_database.FetchedAt}";

    public string RulesText =>
        "帮助手册：战斗契灵安装后提供专属契约盘（3 个区域，每区 10 个增益节点）；选择契灵后默认点满全部增益节点。" +
        "命运安装在已生效的内环节点上时只替换该节点原本效果，不会使整只契灵失效。" +
        "安装资格：小型宿命 9 / 中型宿命 4（天命、双生天命按中型计入）；每个战斗契灵有 1 个未定宿命槽位，共 3 个。" +
        "未定宿命提供额外命运槽位（数据说明至多 5 个，帮助手册为 1~3 个），这些槽位上的命运不占用小型 / 中型安装资格。";

    public string DestinyCapacitySummary =>
        $"安装资格：小型宿命 {_loadout.SmallDestinyCount}/{DestinyRules.MaxSmall} · " +
        $"中型宿命 {_loadout.MediumDestinyCount}/{DestinyRules.MaxMedium} · " +
        $"未定宿命 {_loadout.UndeterminedDestinyCount}/{_loadout.SlotCount}";

    public string DestinyCapacityHint => "未定宿命扩展槽位上的命运不占用安装资格；未定宿命只能在契约盘的未定宿命槽位安装。";

    public string UndeterminedFateName => _undeterminedFate?.Name ?? "未定宿命";

    public string UndeterminedFateEffectText =>
        _undeterminedFate?.EffectText ?? "安装在未定宿命槽位，取代原本的效果，并扩展若干个额外的命运槽位。";

    public ImageSource? UndeterminedFateIcon =>
        _undeterminedFate is { HasIcon: true } fate ? AssetImages.DestinyIcon(fate.Icon) : null;

    public bool HasUndeterminedFateIcon => UndeterminedFateIcon is not null;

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

    public RelayCommand ClearSelectedSlotCommand { get; }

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

    public string DestinyResultText => $"{DestinyCatalog.Count} / {_destinyInstallableCount} 条（未定宿命请通过未定宿命槽位安装）";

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
                OnPropertyChanged(nameof(DestinyPickerHint));
            }
        }
    }

    public string DestinyPickerTitle
    {
        get
        {
            if (_pendingFateTarget is null)
            {
                return "安装命运";
            }

            PactSpiritSlotViewModel slot = _battleSlotViewModels[Math.Clamp(_pendingFateTarget.SlotIndex, 0, _battleSlotViewModels.Count - 1)];
            return $"安装命运 · {slot.DisplayName} · {_pendingFateTarget.Name}";
        }
    }

    public string DestinyPickerHint => _pendingFateTarget is { IsExtraFateSlot: true }
        ? "安装在未定宿命扩展槽位；该槽位中的命运不占用小型 / 中型安装资格。"
        : "替换所选内环节点原本效果；该契灵的其它属性、其它节点和基础效果不受影响。";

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

    public RelayCommand CloseDestinyPickerCommand { get; }

    public RelayCommand InstallDestinyCommand { get; }

    // ==================== 契约盘 ====================

    public IReadOnlyList<PactBoardNodeViewModel> BoardNodes
    {
        get => _boardNodes;
        private set
        {
            if (SetProperty(ref _boardNodes, value))
            {
                OnPropertyChanged(nameof(BoardEmptyHint));
            }
        }
    }

    public IReadOnlyList<PactBoardConnectionViewModel> BoardConnections
    {
        get => _boardConnections;
        private set => SetProperty(ref _boardConnections, value);
    }

    public string BoardCenterHint => "点击中央 3 个战斗契灵头像选择 / 更换；点击内环节点替换命运；点击紫色槽位安装未定宿命。";

    public string BoardEmptyHint =>
        _loadout.Count == 0
            ? "当前没有战斗契灵。点击中央三个位置选择契灵，选择后会自动点满其专属契约盘的 10 个增益节点。"
            : string.Empty;

    public string BoardSummaryText
    {
        get
        {
            if (_loadout.Count == 0)
            {
                return "未选择战斗契灵";
            }

            return $"已选择 {_loadout.Count} 个战斗契灵 · 契约盘 {_loadout.Count * 10} 个增益节点已自动点满 · 命运替换 {_loadout.NodeDestinyCount} 个内环节点";
        }
    }

    public PactBoardNodeViewModel? SelectedBoardNode
    {
        get => _selectedBoardNode;
        private set
        {
            if (SetProperty(ref _selectedBoardNode, value))
            {
                OnPropertyChanged(nameof(HasSelectedBoardNode));
                OnPropertyChanged(nameof(NodeEditorTitle));
                OnPropertyChanged(nameof(NodeEditorSubtitle));
                OnPropertyChanged(nameof(SelectedNodeCanChangeFate));
                OnPropertyChanged(nameof(SelectedNodeIsUndeterminedEmpty));
                OnPropertyChanged(nameof(SelectedNodeIsUndeterminedInstalled));
                OnPropertyChanged(nameof(SelectedNodeHasFate));
                OnPropertyChanged(nameof(SelectedNodeIsGainNode));
            }
        }
    }

    public bool HasSelectedBoardNode => _selectedBoardNode is not null;

    public bool SelectedNodeCanChangeFate => _selectedBoardNode is { IsInnerNode: true } or { IsExtraFateSlot: true };

    public bool SelectedNodeIsUndeterminedEmpty => _selectedBoardNode is { IsUndeterminedSlot: true, HasFate: false };

    public bool SelectedNodeIsUndeterminedInstalled => _selectedBoardNode is { IsUndeterminedSlot: true, HasFate: true };

    public bool SelectedNodeHasFate => _selectedBoardNode?.HasFate == true;

    public bool SelectedNodeIsGainNode => _selectedBoardNode?.GainNode?.IsGainNode == true;

    public bool SelectedNodeHasReplaceableFate => SelectedNodeCanChangeFate && SelectedNodeHasFate;

    public bool SelectedNodeIsLockedGainNode => SelectedNodeIsGainNode && !SelectedNodeCanChangeFate;

    public string SelectedNodeFateActionText => SelectedNodeHasFate ? "更换命运" : "安装命运";

    public string NodeEditorTitle => _selectedBoardNode?.Name ?? "契约盘节点";

    public string NodeEditorSubtitle => _selectedBoardNode?.KindText ?? string.Empty;

    public int PendingUndeterminedSlotCount
    {
        get => _pendingUndeterminedSlotCount;
        private set
        {
            int next = Math.Clamp(value, 1, DestinyRules.MaxExtraFateSlots);
            if (SetProperty(ref _pendingUndeterminedSlotCount, next))
            {
                OnPropertyChanged(nameof(PendingUndeterminedSlotCountText));
                IncreaseUndeterminedSlotCountCommand.RaiseCanExecuteChanged();
                DecreaseUndeterminedSlotCountCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string PendingUndeterminedSlotCountText => PendingUndeterminedSlotCount.ToString();

    public bool IsNodeEditorOpen
    {
        get => _isNodeEditorOpen;
        set => SetProperty(ref _isNodeEditorOpen, value);
    }

    public string NodeEditorFeedback
    {
        get => _nodeEditorFeedback;
        private set
        {
            if (SetProperty(ref _nodeEditorFeedback, value ?? string.Empty))
            {
                OnPropertyChanged(nameof(HasNodeEditorFeedback));
            }
        }
    }

    public bool HasNodeEditorFeedback => !string.IsNullOrWhiteSpace(_nodeEditorFeedback);

    public RelayCommand CloseNodeEditorCommand { get; }

    public RelayCommand OpenNodeFatePickerCommand { get; }

    public RelayCommand RemoveSelectedNodeFateCommand { get; }

    public RelayCommand InstallSelectedUndeterminedFateCommand { get; }

    public RelayCommand RemoveSelectedUndeterminedFateCommand { get; }

    public RelayCommand IncreaseUndeterminedSlotCountCommand { get; }

    public RelayCommand DecreaseUndeterminedSlotCountCommand { get; }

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

    public string PactSpiritGainSummaryText => _loadout.Count == 0
        ? "尚未选择战斗契灵"
        : $"{_loadout.Count} 个战斗契灵 · 基础效果始终生效";

    public string DestinyGainSummaryText
    {
        get
        {
            int total = _loadout.TotalDestinyCount;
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
            int totalNodes = _loadout.Count * PactContractBoardLayout.GainNodesPerRegion;
            if (totalNodes == 0)
            {
                return "尚未选择战斗契灵";
            }

            int replaced = _loadout.NodeDestinyCount;
            return $"已生效 {totalNodes - replaced} 个节点 · 已替换 {replaced} 个节点";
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
        IEnumerable<DestinyCatalogItemViewModel> source = _destinyAllItems
            .Where(item => !item.IsUndetermined);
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

    // ==================== 槽位 / 契灵选择 / 继承 ====================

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

        CloseNodeEditor();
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

    // ==================== 契约盘节点 ====================

    private void OpenNodeEditor(PactBoardNodeViewModel node)
    {
        if (_selectedBoardNode is not null)
        {
            _selectedBoardNode.IsSelected = false;
        }

        _selectedBoardNode = node;
        node.IsSelected = true;
        SelectSlot(_battleSlotViewModels[node.SlotIndex]);
        _pendingUndeterminedSlotCount = node.IsUndeterminedSlot
            ? (node.HasFate ? Math.Max(1, node.ExtraFateSlotCount) : 3)
            : 3;
        OnPropertyChanged(nameof(PendingUndeterminedSlotCount));
        OnPropertyChanged(nameof(PendingUndeterminedSlotCountText));
        NotifySelectedNodeChanged();
        NodeEditorFeedback = string.Empty;
        IsNodeEditorOpen = true;
        RaisedNodeCommandStates();
    }

    private void CloseNodeEditor()
    {
        if (_selectedBoardNode is not null)
        {
            _selectedBoardNode.IsSelected = false;
        }

        SelectedBoardNode = null;
        IsNodeEditorOpen = false;
        NodeEditorFeedback = string.Empty;
        NotifySelectedNodeChanged();
        RaisedNodeCommandStates();
    }

    private void RemoveDestiny(InstalledDestiny installed)
    {
        bool changed;
        switch (installed.LocationKind)
        {
            case DestinyInstallLocationKind.InnerNode:
                changed = _loadout.RemoveNodeDestiny(installed.SlotIndex, installed.NodeIndex ?? -1);
                break;
            case DestinyInstallLocationKind.ExtraFateSlot:
                changed = _loadout.RemoveExtraDestiny(installed.SlotIndex, (installed.ExtraSlotIndex ?? 1) - 1);
                break;
            case DestinyInstallLocationKind.UndeterminedFateSlot:
                changed = _loadout.RemoveUndeterminedFate(installed.SlotIndex);
                break;
            default:
                changed = false;
                break;
        }

        if (changed)
        {
            RefreshAfterLoadoutChanged();
        }
    }

    private void OpenFatePickerForSelectedNode()
    {
        if (_selectedBoardNode is not { } node || !SelectedNodeCanChangeFate)
        {
            return;
        }

        _pendingFateTarget = node;
        DestinyPickerFeedback = string.Empty;
        CloseNodeEditor();
        OnPropertyChanged(nameof(DestinyPickerTitle));
        OnPropertyChanged(nameof(DestinyPickerHint));
        ApplyDestinyFilter();
        IsDestinyPickerOpen = true;
    }

    private void CloseDestinyPicker()
    {
        _pendingFateTarget = null;
        IsDestinyPickerOpen = false;
        DestinyPickerFeedback = string.Empty;
    }

    private void InstallSelectedDestiny()
    {
        if (_selectedDestinyCatalogItem is null || _pendingFateTarget is not { } target)
        {
            return;
        }

        DestinyDefinition destiny = _selectedDestinyCatalogItem.Definition;
        bool success;
        string? reason;
        if (target.IsInnerNode && target.GainNodeIndex is { } gainNodeIndex)
        {
            success = _loadout.InstallNodeDestiny(target.SlotIndex, gainNodeIndex, destiny, out reason);
        }
        else if (target.IsExtraFateSlot && target.ExtraSlotIndex is { } extraSlotIndex)
        {
            success = _loadout.InstallExtraDestiny(target.SlotIndex, extraSlotIndex, destiny, out reason);
        }
        else
        {
            return;
        }

        if (success)
        {
            _pendingFateTarget = null;
            IsDestinyPickerOpen = false;
            DestinyPickerFeedback = string.Empty;
            RefreshAfterLoadoutChanged();
        }
        else
        {
            DestinyPickerFeedback = reason ?? "无法安装这条命运。";
        }
    }

    private void RemoveSelectedNodeFate()
    {
        if (_selectedBoardNode is not { } node)
        {
            return;
        }

        bool changed;
        if (node.IsExtraFateSlot && node.ExtraSlotIndex is { } extraSlotIndex)
        {
            changed = _loadout.RemoveExtraDestiny(node.SlotIndex, extraSlotIndex);
        }
        else if (node.IsInnerNode && node.GainNodeIndex is { } gainNodeIndex)
        {
            changed = _loadout.RemoveNodeDestiny(node.SlotIndex, gainNodeIndex);
        }
        else
        {
            return;
        }

        if (changed)
        {
            RefreshAfterLoadoutChanged();
        }
    }

    private void InstallSelectedUndeterminedFate()
    {
        if (_selectedBoardNode is not { IsUndeterminedSlot: true } node || node.HasFate)
        {
            return;
        }

        if (_undeterminedFate is null)
        {
            NodeEditorFeedback = "命运数据中没有未定宿命条目。";
            return;
        }

        if (_loadout.InstallUndeterminedFate(node.SlotIndex, _undeterminedFate, PendingUndeterminedSlotCount, out string? reason))
        {
            RefreshAfterLoadoutChanged();
        }
        else
        {
            NodeEditorFeedback = reason ?? "无法安装未定宿命。";
        }
    }

    private void RemoveSelectedUndeterminedFate()
    {
        if (_selectedBoardNode is not { IsUndeterminedSlot: true } node)
        {
            return;
        }

        if (_loadout.RemoveUndeterminedFate(node.SlotIndex))
        {
            RefreshAfterLoadoutChanged();
        }
    }

    private void RefreshAfterLoadoutChanged()
    {
        CloseNodeEditor();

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

        BuildBoard();
        RefreshGainsSummary();
        RaisedNodeCommandStates();
    }

    private void BuildBoard()
    {
        var nodes = new List<PactBoardNodeViewModel>();
        var connections = new List<PactBoardConnectionViewModel>();

        foreach (PactSpiritSlot slot in _loadout.BattleSlots)
        {
            PactSpiritDefinition? definition = slot.PactSpirit;
            if (definition is null)
            {
                continue;
            }

            IReadOnlyList<PactBoardPoint> geometry = PactContractBoardLayout.GeometryOrderPositions(slot.Index);
            for (int i = 0; i < geometry.Count; i++)
            {
                PactBoardPoint from = geometry[i];
                PactBoardPoint to = geometry[(i + 1) % geometry.Count];
                connections.Add(new PactBoardConnectionViewModel(from.X, from.Y, to.X, to.Y));
            }

            foreach (PactContractNodeDefinition gainNode in definition.GainNodes)
            {
                DestinyDefinition? fate = slot.GetNodeDestiny(gainNode.Index);
                PactBoardPoint position = PactContractBoardLayout.DataNodePosition(slot.Index, gainNode.Index);
                nodes.Add(new PactBoardNodeViewModel(
                    slot.Index,
                    gainNode,
                    gainNode.Index,
                    null,
                    fate,
                    $"r{slot.Index}-gain-{gainNode.Index}",
                    gainNode.Name,
                    $"{gainNode.RingDisplayName}节点 · {(gainNode.IsInnerNode ? "可替换命运" : "不可替换")}",
                    gainNode.Icon,
                    "契",
                    gainNode.EffectText,
                    position.X,
                    position.Y,
                    PactContractBoardLayout.NodeIconSize(gainNode.Kind),
                    0,
                    OpenNodeEditor));
            }

            if (definition.UndeterminedFateSlot is { } undeterminedNode)
            {
                PactBoardPoint position = PactContractBoardLayout.UndeterminedSlotPosition(slot.Index);
                nodes.Add(new PactBoardNodeViewModel(
                    slot.Index,
                    undeterminedNode,
                    null,
                    null,
                    slot.UndeterminedFate,
                    $"r{slot.Index}-undetermined",
                    "未定宿命槽位",
                    "未定宿命槽位 · 点击安装 / 管理",
                    undeterminedNode.Icon,
                    "未",
                    string.Empty,
                    position.X,
                    position.Y,
                    PactContractBoardLayout.NodeIconSize(PactContractNodeKind.UndeterminedFateSlot),
                    slot.ExtraFateSlotCount,
                    OpenNodeEditor));

                PactBoardPoint socket = position;
                IReadOnlyList<PactBoardPoint> extraPositions = PactContractBoardLayout.ExtraFateSlotPositions(slot.Index, slot.ExtraFateSlotCount);
                for (int i = 0; i < slot.ExtraFateSlotCount; i++)
                {
                    PactContractNodeDefinition? slotNode = i < definition.FateSlots.Count ? definition.FateSlots[i] : null;
                    DestinyDefinition? extraFate = slot.GetExtraFate(i);
                    PactBoardPoint extraPosition = extraPositions[i];
                    nodes.Add(new PactBoardNodeViewModel(
                        slot.Index,
                        null,
                        null,
                        i,
                        extraFate,
                        $"r{slot.Index}-extra-{i}",
                        $"未定宿命扩展槽位 {i + 1}",
                        "未定宿命扩展槽位 · 可替换命运",
                        slotNode?.Icon ?? string.Empty,
                        "槽",
                        string.Empty,
                        extraPosition.X,
                        extraPosition.Y,
                        PactContractBoardLayout.ExtraFateSlotIconSize,
                        0,
                        OpenNodeEditor));
                    connections.Add(new PactBoardConnectionViewModel(
                        socket.X,
                        socket.Y,
                        extraPosition.X,
                        extraPosition.Y,
                        isExtra: true));
                }
            }
        }

        BoardNodes = nodes;
        BoardConnections = connections;
        OnPropertyChanged(nameof(BoardSummaryText));
        OnPropertyChanged(nameof(BoardEmptyHint));
    }

    private void RaisedNodeCommandStates()
    {
        OpenNodeFatePickerCommand.RaiseCanExecuteChanged();
        RemoveSelectedNodeFateCommand.RaiseCanExecuteChanged();
        InstallSelectedUndeterminedFateCommand.RaiseCanExecuteChanged();
        RemoveSelectedUndeterminedFateCommand.RaiseCanExecuteChanged();
        IncreaseUndeterminedSlotCountCommand.RaiseCanExecuteChanged();
        DecreaseUndeterminedSlotCountCommand.RaiseCanExecuteChanged();
        InstallDestinyCommand.RaiseCanExecuteChanged();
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
            if (!string.IsNullOrWhiteSpace(definition.Overview))
            {
                lines.Add(definition.Overview);
            }

            lines.AddRange(definition.EnhancementModifiers);
            lines.AddRange(definition.AscensionRewards);
            pactGroups.Add(new PactGainGroupViewModel(
                $"{slot.DisplayName} · {definition.Name}",
                lines.Count > 0 ? lines : new List<string> { "（无原始词条）" },
                "基础生效",
                false));
        }

        var nodeGroups = new List<PactGainGroupViewModel>();
        foreach (PactSpiritSlot slot in _loadout.BattleSlots)
        {
            PactSpiritDefinition? definition = slot.PactSpirit;
            if (definition is null)
            {
                continue;
            }

            foreach (PactContractNodeDefinition node in definition.GainNodes)
            {
                DestinyDefinition? fate = slot.GetNodeDestiny(node.Index);
                var lines = node.EffectLines.Count > 0
                    ? node.EffectLines.ToList()
                    : new List<string> { "（无效果文本）" };
                nodeGroups.Add(new PactGainGroupViewModel(
                    $"{slot.DisplayName} · {node.Name}",
                    lines,
                    fate is null ? "生效" : $"已被「{fate.Name}」替换",
                    fate is not null));
            }
        }

        var destinyGroups = new List<PactGainGroupViewModel>();
        foreach (InstalledDestiny installed in _loadout.InstalledDestinies)
        {
            DestinyDefinition destiny = installed.Destiny;
            var lines = destiny.EffectLines.Count > 0
                ? destiny.EffectLines.ToList()
                : new List<string> { "（无效果文本）" };
            if (installed.LocationKind == DestinyInstallLocationKind.UndeterminedFateSlot)
            {
                lines.Add($"当前扩展命运槽位：{_loadout.BattleSlots[installed.SlotIndex].ExtraFateSlotCount} 个");
            }

            string status = !installed.IsActive
                ? "未激活"
                : installed.UsesInstallQualification ? "生效" : "生效（不占资格）";
            destinyGroups.Add(new PactGainGroupViewModel(
                $"{installed.SlotDisplayName} · {installed.LocationText} · {destiny.Name}",
                lines,
                status,
                !installed.IsActive));
        }

        PactSpiritGains = pactGroups;
        BoardNodeGains = nodeGroups;
        DestinyGains = destinyGroups;
        OnPropertyChanged(nameof(PactSpiritGainSummaryText));
        OnPropertyChanged(nameof(DestinyGainSummaryText));
        OnPropertyChanged(nameof(BoardNodeGainSummaryText));
        OnPropertyChanged(nameof(BoardSummaryText));
    }

    private void NotifySelectedNodeChanged()
    {
        OnPropertyChanged(nameof(SelectedBoardNode));
        OnPropertyChanged(nameof(HasSelectedBoardNode));
        OnPropertyChanged(nameof(NodeEditorTitle));
        OnPropertyChanged(nameof(NodeEditorSubtitle));
        OnPropertyChanged(nameof(SelectedNodeCanChangeFate));
        OnPropertyChanged(nameof(SelectedNodeIsUndeterminedEmpty));
        OnPropertyChanged(nameof(SelectedNodeIsUndeterminedInstalled));
        OnPropertyChanged(nameof(SelectedNodeHasFate));
        OnPropertyChanged(nameof(SelectedNodeIsGainNode));
        OnPropertyChanged(nameof(SelectedNodeHasReplaceableFate));
        OnPropertyChanged(nameof(SelectedNodeIsLockedGainNode));
        OnPropertyChanged(nameof(SelectedNodeFateActionText));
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

    private static bool MatchesQuery(string searchText, string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return true;
        }

        string normalized = searchText ?? string.Empty;
        string[] terms = query.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        return terms.All(term => normalized.Contains(term, StringComparison.OrdinalIgnoreCase));
    }
}
