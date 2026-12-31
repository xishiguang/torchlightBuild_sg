using System.Windows.Media;
using TorchlightBuild.App.Services;
using TorchlightBuild.Core;
using TorchlightBuild.Core.PactSpirits;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 「契灵」页：三个战斗契灵槽位以对称卡片展示。
/// 选择战斗契灵后自动点亮其专属契约盘的 10 个增益节点；外环节点永久生效。
/// 小型命运只替换内环节点，中型命运（含天命 / 双生天命）只替换中环节点。
/// 未定宿命固定预留 5 个额外命运槽位（最多 3 个中型），这些槽位不占安装资格。
/// </summary>
public sealed class PactSpiritViewModel : ObservableObject
{
    private enum FatePickerScope
    {
        All,
        Small,
        Medium,
    }

    private readonly BuildState _state;
    private readonly PactSpiritDatabase _database;
    private readonly DestinyDatabase _destinyDatabase;
    private PactSpiritLoadout _loadout => _state.PactSpiritLoadout;
    private readonly List<PactSpiritCatalogItemViewModel> _battleAllItems;
    private readonly List<PactSpiritCatalogItemViewModel> _dropAllItems;
    private readonly List<DestinyCatalogItemViewModel> _destinyAllItems;
    private readonly List<PactSpiritSlotViewModel> _battleSlotViewModels;
    private readonly DestinyDefinition? _undeterminedFate;
    private readonly int _destinyInstallableCount;
    private readonly List<PactGainCategoryOptionViewModel> _gainCategories;
    private readonly List<PactSpiritLevelOptionViewModel> _battleLevelOptions;

    private readonly HashSet<PactSpiritCategory> _selectedBattleCategories = new();
    private readonly HashSet<PactSpiritRarity> _selectedBattleRarities = new();
    private readonly HashSet<PactSpiritRarity> _selectedDropRarities = new();

    private PactSpiritTabOptionViewModel _selectedTab;
    private IReadOnlyList<DestinyFilterOptionViewModel> _destinyFilters = Array.Empty<DestinyFilterOptionViewModel>();
    private DestinyFilterOptionViewModel _selectedDestinyFilter = null!;
    private PactBoardNodeViewModel? _selectedBoardNode;
    private PactBoardNodeViewModel? _pendingFateTarget;
    private PactSpiritCatalogItemViewModel? _selectedBattleCatalogItem;
    private DestinyCatalogItemViewModel? _selectedDestinyCatalogItem;
    private IReadOnlyList<PactSpiritCatalogItemViewModel> _battleCatalog = Array.Empty<PactSpiritCatalogItemViewModel>();
    private IReadOnlyList<PactSpiritCatalogItemViewModel> _dropCatalog = Array.Empty<PactSpiritCatalogItemViewModel>();
    private IReadOnlyList<DestinyCatalogItemViewModel> _destinyCatalog = Array.Empty<DestinyCatalogItemViewModel>();
    private IReadOnlyList<PactGainGroupViewModel> _pactSpiritGains = Array.Empty<PactGainGroupViewModel>();
    private IReadOnlyList<PactGainGroupViewModel> _boardNodeGains = Array.Empty<PactGainGroupViewModel>();
    private IReadOnlyList<PactGainGroupViewModel> _destinyGains = Array.Empty<PactGainGroupViewModel>();
    private IReadOnlyList<PactGainGroupViewModel> _displayedGains = Array.Empty<PactGainGroupViewModel>();
    private PactGainCategoryOptionViewModel _selectedGainCategory;
    private string _battleQuery = string.Empty;
    private string _dropQuery = string.Empty;
    private string _destinyQuery = string.Empty;
    private string _destinyPickerFeedback = string.Empty;
    private string _nodeEditorFeedback = string.Empty;
    private bool _isBattlePickerOpen;
    private bool _isDestinyPickerOpen;
    private bool _isNodeEditorOpen;
    private bool _isGainDetailsExpanded;
    private bool _isRulesExpanded;
    private int _battlePickerSlotIndex;
    private int _selectedBattleLevel = PactSpiritLevelRules.DefaultLevel;
    private int _destinyScopeCount = 192;

    public PactSpiritViewModel()
        : this(new BuildState())
    {
    }

    public PactSpiritViewModel(BuildState state)
    {
        _state = state ?? throw new ArgumentNullException(nameof(state));
        _database = PactSpiritDatabase.Default;
        _destinyDatabase = DestinyDatabase.Default;
        _undeterminedFate = _destinyDatabase.Undetermined.FirstOrDefault();
        _destinyInstallableCount = _destinyDatabase.Count - _destinyDatabase.UndeterminedCount;
        _destinyScopeCount = _destinyInstallableCount;

        _battleSlotViewModels = _loadout.BattleSlots
            .Select(slot => new PactSpiritSlotViewModel(slot, OpenNodeEditor))
            .ToList();

        _battleAllItems = _database.Battle.Select(item => new PactSpiritCatalogItemViewModel(item)).ToList();
        _dropAllItems = _database.Drops.Select(item => new PactSpiritCatalogItemViewModel(item)).ToList();
        _destinyAllItems = _destinyDatabase.All.Select(item => new DestinyCatalogItemViewModel(item)).ToList();

        _gainCategories = new List<PactGainCategoryOptionViewModel>
        {
            new("spirit", "契灵增益"),
            new("nodes", "契约盘节点"),
            new("destiny", "命运增益"),
        };
        _selectedGainCategory = _gainCategories[0];

        _battleLevelOptions = Enumerable.Range(PactSpiritLevelRules.MinLevel, PactSpiritLevelRules.MaxLevel - PactSpiritLevelRules.MinLevel + 1)
            .Select(level => new PactSpiritLevelOptionViewModel(level, SelectBattleLevel))
            .ToList();
        RefreshBattleLevelSelection();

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

        IReadOnlyList<DestinyFilterOptionViewModel> initialDestinyFilters = BuildDestinyFilters(FatePickerScope.All);
        DestinyFilters = initialDestinyFilters;
        _selectedDestinyFilter = initialDestinyFilters[0];
        _selectedDestinyFilter.IsSelected = true;

        SubTabs = new List<PactSpiritTabOptionViewModel>
        {
            new("board", "契约板", SelectTab),
            new("drop", "掉落契灵", SelectTab),
        };
        _selectedTab = SubTabs[0];
        _selectedTab.IsSelected = true;

        OpenBattlePickerCommand = new RelayCommand(OpenBattlePicker);
        ClearBattleSlotCommand = new RelayCommand(
            ClearBattleSlot,
            parameter => TryGetSlotIndex(parameter, out int slotIndex) && !_loadout.BattleSlots[slotIndex].IsEmpty);
        CloseBattlePickerCommand = new RelayCommand(() => IsBattlePickerOpen = false);
        ConfirmBattlePickerCommand = new RelayCommand(ConfirmBattlePicker, () => HasSelectedBattleItem);
        CloseDestinyPickerCommand = new RelayCommand(CloseDestinyPicker);
        InstallDestinyCommand = new RelayCommand(InstallSelectedDestiny, () => HasSelectedDestinyItem && _pendingFateTarget is not null);
        CloseNodeEditorCommand = new RelayCommand(CloseNodeEditor);
        OpenNodeFatePickerCommand = new RelayCommand(OpenFatePickerForSelectedNode, () => SelectedNodeCanChangeFate);
        RemoveSelectedNodeFateCommand = new RelayCommand(RemoveSelectedNodeFate, () => SelectedNodeCanChangeFate && SelectedNodeHasFate);
        InstallSelectedUndeterminedFateCommand = new RelayCommand(InstallSelectedUndeterminedFate, () => SelectedNodeIsUndeterminedEmpty);
        RemoveSelectedUndeterminedFateCommand = new RelayCommand(RemoveSelectedUndeterminedFate, () => SelectedNodeIsUndeterminedInstalled);
        ToggleGainDetailsCommand = new RelayCommand(() => IsGainDetailsExpanded = !IsGainDetailsExpanded);
        ToggleRulesCommand = new RelayCommand(() => IsRulesExpanded = !IsRulesExpanded);

        RefreshBattleFilterSelection();
        RefreshDropFilterSelection();
        ApplyBattleFilter();
        ApplyDropFilter();
        ApplyDestinyFilter();
        RefreshGainsSummary();
        RaiseNodeCommandStates();
        _state.NotifyPactSpiritLoadoutChanged();
    }

    // ==================== 页面 / 子页签 ====================

    public IReadOnlyList<PactSpiritTabOptionViewModel> SubTabs { get; }

    public string HeaderSummaryText =>
        $"{_database.BattleCount} 战斗 · {_database.DropCount} 掉落 · 已选 {_loadout.Count}/{_loadout.SlotCount} · 已安装命运 {_loadout.TotalDestinyCount}";

    public bool IsBoardTab => _selectedTab.Key == "board";

    public bool IsDropTab => _selectedTab.Key == "drop";

    public string SourceText => $"数据来源：{_database.Source} / {_destinyDatabase.Source} · 抓取日期：{_database.FetchedAt}";

    public string RulesText =>
        "小型命运只能替换内环节点；中型命运（含天命 / 双生天命）只能替换中环节点；外环节点永久生效，不可被命运替换。" +
        "安装命运只替换对应节点的原本效果，契灵基础属性与其他节点不受影响。" +
        "安装资格：小型命运 9 / 中型命运 4。每个战斗契灵有 1 个未定宿命槽位，共 3 个；未定宿命固定预留 5 个额外命运槽位，" +
        "其中最多 3 个可安装中型命运（含天命 / 双生天命），其余可安装小型命运；额外槽位不占用小型 / 中型安装资格。" +
        "契灵分 1~6 级，不同等级的外环属性不同；加入契灵时可选择等级，默认 6 级。";

    public string DestinyCapacitySummary
    {
        get
        {
            int extraUnlocked = _loadout.ExtraFateSlotTotalCount;
            string extra = extraUnlocked == 0
                ? "未定宿命 0/3 · 额外槽位未解锁"
                : $"未定宿命 {_loadout.UndeterminedDestinyCount}/{_loadout.SlotCount} · 额外槽位 {_loadout.ExtraFateDestinyCount}/{extraUnlocked}";
            return $"安装资格：小型命运 {_loadout.SmallDestinyCount}/{DestinyRules.MaxSmall} · " +
                   $"中型命运 {_loadout.MediumDestinyCount}/{DestinyRules.MaxMedium} ｜ {extra}";
        }
    }

    public string DestinyCapacityHint => "未定宿命扩展槽位上的命运不占安装资格；每个未定宿命的 5 个额外槽位中，最多 3 个可安装中型命运。";

    public string UndeterminedFateName => _undeterminedFate?.Name ?? "未定宿命";

    public string UndeterminedFateEffectText =>
        _undeterminedFate?.EffectText ?? "安装在未定宿命槽位，取代原本的效果，并扩展若干个额外的命运槽位。";

    public ImageSource? UndeterminedFateIcon =>
        _undeterminedFate is { HasIcon: true } fate ? AssetImages.DestinyIcon(fate.Icon) : null;

    public bool HasUndeterminedFateIcon => UndeterminedFateIcon is not null;

    // ==================== 战斗契灵槽位 / 选择弹窗 ====================

    public IReadOnlyList<PactSpiritSlotViewModel> BattleSlots => _battleSlotViewModels;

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
                NotifySelectedBattleLevelChanged();
                ConfirmBattlePickerCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool HasSelectedBattleItem => _selectedBattleCatalogItem is not null;

    /// <summary>契灵选择弹窗中的等级选项（1~6 级，默认 6 级）。</summary>
    public IReadOnlyList<PactSpiritLevelOptionViewModel> BattleLevelOptions => _battleLevelOptions;

    /// <summary>当前在加入契灵时选择的等级（1~6 级）。</summary>
    public int SelectedBattleLevel
    {
        get => _selectedBattleLevel;
        set
        {
            int clamped = PactSpiritLevelRules.Clamp(value);
            if (_selectedBattleLevel == clamped)
            {
                return;
            }

            _selectedBattleLevel = clamped;
            RefreshBattleLevelSelection();
            NotifySelectedBattleLevelChanged();
        }
    }

    public string SelectedBattleLevelHeader
    {
        get
        {
            string name = _selectedBattleCatalogItem is { } item && !string.IsNullOrWhiteSpace(item.Definition.EnhancementName)
                ? item.Definition.EnhancementName
                : "外环属性";
            return $"{name} · {PactSpiritLevelRules.DisplayName(_selectedBattleLevel)}";
        }
    }

    /// <summary>当前所选契灵在所选等级下的外环属性行（弹窗右侧详情实时预览）。</summary>
    public IReadOnlyList<string> SelectedBattleLevelLines =>
        _selectedBattleCatalogItem is { } item
            ? item.Definition.GetLevelEffectLines(_selectedBattleLevel)
            : Array.Empty<string>();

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

    public RelayCommand ClearBattleSlotCommand { get; }

    public RelayCommand CloseBattlePickerCommand { get; }

    public RelayCommand ConfirmBattlePickerCommand { get; }

    // ==================== 命运选择弹窗 ====================

    public IReadOnlyList<DestinyFilterOptionViewModel> DestinyFilters
    {
        get => _destinyFilters;
        private set => SetProperty(ref _destinyFilters, value);
    }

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

    public string DestinyResultText => $"{DestinyCatalog.Count} / {_destinyScopeCount} 条（未定宿命请通过未定宿命槽位安装）";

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
            if (_pendingFateTarget is not { } target)
            {
                return "安装命运";
            }

            PactSpiritSlotViewModel slot = _battleSlotViewModels[Math.Clamp(target.SlotIndex, 0, _battleSlotViewModels.Count - 1)];
            string prefix = target.IsInnerNode ? "安装小型命运"
                : target.IsMiddleNode ? "安装中型命运"
                : "安装命运";
            return $"{prefix} · {slot.DisplayName} · {target.Name}";
        }
    }

    public string DestinyPickerHint
    {
        get
        {
            if (_pendingFateTarget is { IsInnerNode: true })
            {
                return "替换所选内环节点原本效果；外环节点、其它节点与契灵基础效果不受影响。";
            }

            if (_pendingFateTarget is { IsMiddleNode: true })
            {
                return "替换所选中环节点原本效果；外环节点、其它节点与契灵基础效果不受影响。";
            }

            if (_pendingFateTarget is { IsExtraFateSlot: true })
            {
                return "安装在未定宿命扩展槽位；不占安装资格；5 个额外槽位中最多 3 个中型天命（含天命 / 双生天命）。";
            }

            return "小型命运只能安装在内环，中型命运只能安装在中环。";
        }
    }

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

    private void SelectBattleLevel(PactSpiritLevelOptionViewModel option)
    {
        if (option is null)
        {
            return;
        }

        SelectedBattleLevel = option.Level;
    }

    private void RefreshBattleLevelSelection()
    {
        foreach (PactSpiritLevelOptionViewModel option in _battleLevelOptions)
        {
            option.IsSelected = option.Level == _selectedBattleLevel;
        }
    }

    private void NotifySelectedBattleLevelChanged()
    {
        OnPropertyChanged(nameof(SelectedBattleLevelHeader));
        OnPropertyChanged(nameof(SelectedBattleLevelLines));
    }

    // ==================== 契约盘节点弹窗 ====================

    public string BoardSummaryText
    {
        get
        {
            if (_loadout.Count == 0)
            {
                return "尚未选择战斗契灵";
            }

            int replaceable = _loadout.Count * 9;
            return $"已选择 {_loadout.Count} 个战斗契灵 · {replaceable} 个内环 / 中环节点可替换 · " +
                   $"{_loadout.Count} 个外环节点永久生效 · 已替换 {_loadout.NodeDestinyCount} 个节点";
        }
    }

    public PactBoardNodeViewModel? SelectedBoardNode
    {
        get => _selectedBoardNode;
        private set
        {
            if (SetProperty(ref _selectedBoardNode, value))
            {
                NotifySelectedNodeChanged();
            }
        }
    }

    public bool HasSelectedBoardNode => _selectedBoardNode is not null;

    /// <summary>内环 / 中环 / 未定宿命扩展槽位可以安装、更换或移除命运。</summary>
    public bool SelectedNodeCanChangeFate =>
        _selectedBoardNode is { IsLocked: false, IsInnerNode: true }
            or { IsLocked: false, IsMiddleNode: true }
            or { IsLocked: false, IsExtraFateSlot: true };

    public bool SelectedNodeIsUndeterminedEmpty => _selectedBoardNode is { IsUndeterminedSlot: true, HasFate: false };

    public bool SelectedNodeIsUndeterminedInstalled => _selectedBoardNode is { IsUndeterminedSlot: true, HasFate: true };

    public bool SelectedNodeHasFate => _selectedBoardNode?.HasFate == true;

    public bool SelectedNodeIsGainNode => _selectedBoardNode?.IsGainNode == true;

    public bool SelectedNodeIsOuterNode => _selectedBoardNode?.IsOuterNode == true;

    public bool SelectedNodeHasReplaceableFate => SelectedNodeCanChangeFate && SelectedNodeHasFate;

    public string SelectedNodeFateActionText
    {
        get
        {
            if (_selectedBoardNode is { IsInnerNode: true })
            {
                return SelectedNodeHasFate ? "更换小型命运" : "安装小型命运";
            }

            if (_selectedBoardNode is { IsMiddleNode: true })
            {
                return SelectedNodeHasFate ? "更换中型命运" : "安装中型命运";
            }

            return SelectedNodeHasFate ? "更换命运" : "安装命运";
        }
    }

    public string SelectedNodeFateHint
    {
        get
        {
            if (_selectedBoardNode is { IsInnerNode: true })
            {
                return "小型命运只能替换内环节点；外环节点、其它节点与契灵基础效果不受影响。";
            }

            if (_selectedBoardNode is { IsMiddleNode: true })
            {
                return "中型命运（含天命 / 双生天命）只能替换中环节点；外环节点、其它节点与契灵基础效果不受影响。";
            }

            if (_selectedBoardNode is { IsExtraFateSlot: true })
            {
                return "未定宿命扩展槽位可以安装小型或中型命运；不占安装资格，最多 3 个中型命运。";
            }

            return string.Empty;
        }
    }

    public string NodeEditorTitle => _selectedBoardNode?.Name ?? "契约盘节点";

    public string NodeEditorSubtitle => _selectedBoardNode?.KindText ?? string.Empty;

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

    public IReadOnlyList<PactGainCategoryOptionViewModel> GainCategories => _gainCategories;

    public PactGainCategoryOptionViewModel SelectedGainCategory
    {
        get => _selectedGainCategory;
        set
        {
            if (value is not null && SetProperty(ref _selectedGainCategory, value))
            {
                RefreshDisplayedGains();
                OnPropertyChanged(nameof(GainCategoryHint));
                OnPropertyChanged(nameof(GainCategoryEmptyText));
            }
        }
    }

    /// <summary>三大类加成中当前下拉框选中的一类（未展开时也保持选中项）。</summary>
    public IReadOnlyList<PactGainGroupViewModel> DisplayedGains
    {
        get => _displayedGains;
        private set
        {
            if (SetProperty(ref _displayedGains, value))
            {
                OnPropertyChanged(nameof(HasDisplayedGains));
            }
        }
    }

    public bool HasDisplayedGains => DisplayedGains.Count > 0;

    public string GainCategoryHint => SelectedGainCategory.Key switch
    {
        "nodes" => "内环 / 中环节点：可被对应大小的命运替换；被替换的节点灰显并保留原效果。",
        "destiny" => "已安装命运效果：双生天命需 2 个相同才激活；额外槽位与未定宿命不占安装资格。",
        _ => "契灵基础效果 + 按当前等级（1~6 级）生效的外环属性，永久生效。",
    };

    public string GainCategoryEmptyText => SelectedGainCategory.Key == "destiny"
        ? "尚未安装命运"
        : "尚未选择战斗契灵";

    public bool IsGainDetailsExpanded
    {
        get => _isGainDetailsExpanded;
        set
        {
            if (SetProperty(ref _isGainDetailsExpanded, value))
            {
                OnPropertyChanged(nameof(GainDetailsToggleText));
            }
        }
    }

    public string GainDetailsToggleText => IsGainDetailsExpanded ? "收起明细 ▴" : "展开明细 ▾";

    public RelayCommand ToggleGainDetailsCommand { get; }

    public bool IsRulesExpanded
    {
        get => _isRulesExpanded;
        set
        {
            if (SetProperty(ref _isRulesExpanded, value))
            {
                OnPropertyChanged(nameof(RulesToggleText));
            }
        }
    }

    public string RulesToggleText => IsRulesExpanded ? "收起规则与数据来源 ▴" : "规则与数据来源 ▾";

    public RelayCommand ToggleRulesCommand { get; }

    public IReadOnlyList<PactGainGroupViewModel> PactSpiritGains
    {
        get => _pactSpiritGains;
        private set => SetProperty(ref _pactSpiritGains, value);
    }

    public IReadOnlyList<PactGainGroupViewModel> BoardNodeGains
    {
        get => _boardNodeGains;
        private set => SetProperty(ref _boardNodeGains, value);
    }

    public IReadOnlyList<PactGainGroupViewModel> DestinyGains
    {
        get => _destinyGains;
        private set => SetProperty(ref _destinyGains, value);
    }

    public string PactSpiritGainSummaryText => _loadout.Count == 0
        ? "尚未选择战斗契灵"
        : $"{_loadout.Count} 个战斗契灵 · 按契灵等级生效的外环属性永久生效";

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
            int replaceable = _loadout.Count * 9;
            if (replaceable == 0)
            {
                return "尚未选择战斗契灵";
            }

            int replaced = _loadout.NodeDestinyCount;
            return $"可替换节点 {replaceable} 个 · 已生效 {replaceable - replaced} 个 · 已替换 {replaced} 个";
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

    private IReadOnlyList<DestinyFilterOptionViewModel> BuildDestinyFilters(FatePickerScope scope)
    {
        int smallCount = _destinyDatabase.SmallCount;
        int mediumCount = _destinyDatabase.MediumCount;
        int kismetCount = _destinyDatabase.KismetCount;
        int dualCount = _destinyDatabase.DualKismetCount;
        int allCount = scope switch
        {
            FatePickerScope.Small => smallCount,
            FatePickerScope.Medium => mediumCount + kismetCount + dualCount,
            _ => _destinyInstallableCount,
        };

        var filters = new List<DestinyFilterOptionViewModel>
        {
            new($"全部 {allCount}", null, SelectDestinyFilter),
        };
        if (scope is FatePickerScope.All or FatePickerScope.Small)
        {
            filters.Add(new($"小型宿命 {smallCount}", DestinyCategory.Small, SelectDestinyFilter));
        }

        if (scope is FatePickerScope.All or FatePickerScope.Medium)
        {
            filters.Add(new($"中型宿命 {mediumCount}", DestinyCategory.Medium, SelectDestinyFilter));
            filters.Add(new($"天命 {kismetCount}", DestinyCategory.Kismet, SelectDestinyFilter));
            filters.Add(new($"双生天命 {dualCount}", DestinyCategory.DualKismet, SelectDestinyFilter));
        }

        return filters;
    }

    private void ConfigureDestinyFilters(FatePickerScope scope)
    {
        _destinyScopeCount = scope switch
        {
            FatePickerScope.Small => _destinyDatabase.SmallCount,
            FatePickerScope.Medium => _destinyDatabase.MediumCount + _destinyDatabase.KismetCount + _destinyDatabase.DualKismetCount,
            _ => _destinyInstallableCount,
        };

        IReadOnlyList<DestinyFilterOptionViewModel> filters = BuildDestinyFilters(scope);
        DestinyFilters = filters;
        _selectedDestinyFilter = filters[0];
        _selectedDestinyFilter.IsSelected = true;
        _selectedDestinyCatalogItem = null;
        OnPropertyChanged(nameof(SelectedDestinyCatalogItem));
        OnPropertyChanged(nameof(HasSelectedDestinyItem));
        if (!string.IsNullOrEmpty(_destinyQuery))
        {
            _destinyQuery = string.Empty;
            OnPropertyChanged(nameof(DestinyQuery));
        }

        ApplyDestinyFilter();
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

    private FatePickerScope ScopeForTarget(PactBoardNodeViewModel target)
    {
        if (target.IsInnerNode)
        {
            return FatePickerScope.Small;
        }

        if (target.IsMiddleNode)
        {
            return FatePickerScope.Medium;
        }

        return FatePickerScope.All;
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
        if (_pendingFateTarget is { } target)
        {
            if (target.IsInnerNode)
            {
                source = source.Where(item => item.Definition.SlotGroup == DestinySlotGroup.Small);
            }
            else if (target.IsMiddleNode)
            {
                source = source.Where(item => item.Definition.SlotGroup == DestinySlotGroup.Medium);
            }
        }

        if (_selectedDestinyFilter?.Category is { } category)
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

    // ==================== 槽位 / 契灵选择 ====================

    private void OpenBattlePicker(object? parameter)
    {
        if (!TryGetSlotIndex(parameter, out int slotIndex))
        {
            return;
        }

        _battlePickerSlotIndex = slotIndex;
        OnPropertyChanged(nameof(BattlePickerTitle));

        PactSpiritSlot slot = _loadout.BattleSlots[slotIndex];
        SelectedBattleLevel = slot.PactSpirit is not null ? slot.Level : PactSpiritLevelRules.DefaultLevel;
        PactSpiritDefinition? current = slot.PactSpirit;
        if (current is not null)
        {
            SelectedBattleCatalogItem = _battleAllItems.FirstOrDefault(item => item.Id == current.Id)
                ?? BattleCatalog.FirstOrDefault();
        }

        CloseNodeEditor();
        IsBattlePickerOpen = true;
    }

    private void ConfirmBattlePicker()
    {
        if (_selectedBattleCatalogItem is null || !TryGetSlotIndex(_battlePickerSlotIndex, out int slotIndex))
        {
            return;
        }

        if (_loadout.SetBattle(slotIndex, _selectedBattleCatalogItem.Definition, _selectedBattleLevel))
        {
            RefreshAfterLoadoutChanged();
        }

        IsBattlePickerOpen = false;
    }

    private void ClearBattleSlot(object? parameter)
    {
        if (!TryGetSlotIndex(parameter, out int slotIndex))
        {
            return;
        }

        if (_loadout.ClearBattle(slotIndex))
        {
            RefreshAfterLoadoutChanged();
        }
    }

    // ==================== 契约盘节点弹窗 ====================

    private void OpenNodeEditor(PactBoardNodeViewModel node)
    {
        if (node.IsLocked)
        {
            return;
        }

        _selectedBoardNode = node;
        NodeEditorFeedback = string.Empty;
        IsNodeEditorOpen = true;
        NotifySelectedNodeChanged();
        RaiseNodeCommandStates();
    }

    private void CloseNodeEditor()
    {
        SelectedBoardNode = null;
        IsNodeEditorOpen = false;
        NodeEditorFeedback = string.Empty;
        RaiseNodeCommandStates();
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
        ConfigureDestinyFilters(ScopeForTarget(node));
        OnPropertyChanged(nameof(DestinyPickerTitle));
        OnPropertyChanged(nameof(DestinyPickerHint));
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
        if (target.GainNodeIndex is { } gainNodeIndex)
        {
            success = _loadout.InstallNodeDestiny(target.SlotIndex, gainNodeIndex, destiny, out reason);
        }
        else if (target.ExtraSlotIndex is { } extraSlotIndex)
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
        else if (node.GainNodeIndex is { } gainNodeIndex)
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

        if (_loadout.InstallUndeterminedFate(node.SlotIndex, _undeterminedFate, out string? reason))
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

    /// <summary>导入配置后调用：把共享 <see cref="PactSpiritLoadout"/> 的最新契灵 / 命运状态刷新到各槽位卡片与汇总显示。</summary>
    public void ReloadFromState() => RefreshAfterLoadoutChanged();

    private void RefreshAfterLoadoutChanged()
    {
        CloseNodeEditor();

        foreach (PactSpiritSlotViewModel slot in _battleSlotViewModels)
        {
            slot.Refresh();
        }

        OnPropertyChanged(nameof(HeaderSummaryText));
        OnPropertyChanged(nameof(BattleSelectionSummary));
        OnPropertyChanged(nameof(BoardSummaryText));
        OnPropertyChanged(nameof(DestinyCapacitySummary));
        ClearBattleSlotCommand.RaiseCanExecuteChanged();

        RefreshGainsSummary();
        RaiseNodeCommandStates();
        _state.NotifyPactSpiritLoadoutChanged();
    }

    private void RaiseNodeCommandStates()
    {
        OpenNodeFatePickerCommand.RaiseCanExecuteChanged();
        RemoveSelectedNodeFateCommand.RaiseCanExecuteChanged();
        InstallSelectedUndeterminedFateCommand.RaiseCanExecuteChanged();
        RemoveSelectedUndeterminedFateCommand.RaiseCanExecuteChanged();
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

            string outerName = definition.OuterNode?.Name ?? definition.EnhancementName;
            foreach (string outerLine in definition.GetLevelEffectLines(slot.Level))
            {
                if (!string.IsNullOrWhiteSpace(outerLine))
                {
                    lines.Add($"外环 · {outerName}：{outerLine}");
                }
            }

            pactGroups.Add(new PactGainGroupViewModel(
                $"{slot.DisplayName} · {definition.Name} · {PactSpiritLevelRules.DisplayName(slot.Level)}",
                lines.Count > 0 ? lines : new List<string> { "（无原始词条）" },
                "基础 + 外环永久生效",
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

            foreach (PactContractNodeDefinition node in definition.GainNodes.Where(item => item.IsInnerNode || item.IsMiddleNode))
            {
                DestinyDefinition? fate = slot.GetNodeDestiny(node.Index);
                var lines = node.EffectLines.Count > 0
                    ? node.EffectLines.ToList()
                    : new List<string> { "（无效果文本）" };
                nodeGroups.Add(new PactGainGroupViewModel(
                    $"{slot.DisplayName} · {node.RingDisplayName} · {node.Name}",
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
                lines.Add("固定预留 5 个额外命运槽位（最多 3 个中型命运）。");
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

        _gainCategories[0].Summary = PactSpiritGainSummaryText;
        _gainCategories[1].Summary = BoardNodeGainSummaryText;
        _gainCategories[2].Summary = DestinyGainSummaryText;
        RefreshDisplayedGains();
    }

    private void RefreshDisplayedGains()
    {
        IReadOnlyList<PactGainGroupViewModel> source = SelectedGainCategory.Key switch
        {
            "nodes" => BoardNodeGains,
            "destiny" => DestinyGains,
            _ => PactSpiritGains,
        };
        DisplayedGains = source;
    }

    // ==================== 工具方法 ====================

    private void NotifySelectedNodeChanged()
    {
        OnPropertyChanged(nameof(SelectedBoardNode));
        OnPropertyChanged(nameof(HasSelectedBoardNode));
        OnPropertyChanged(nameof(SelectedNodeCanChangeFate));
        OnPropertyChanged(nameof(SelectedNodeIsUndeterminedEmpty));
        OnPropertyChanged(nameof(SelectedNodeIsUndeterminedInstalled));
        OnPropertyChanged(nameof(SelectedNodeHasFate));
        OnPropertyChanged(nameof(SelectedNodeIsGainNode));
        OnPropertyChanged(nameof(SelectedNodeIsOuterNode));
        OnPropertyChanged(nameof(SelectedNodeHasReplaceableFate));
        OnPropertyChanged(nameof(SelectedNodeFateActionText));
        OnPropertyChanged(nameof(SelectedNodeFateHint));
        OnPropertyChanged(nameof(NodeEditorTitle));
        OnPropertyChanged(nameof(NodeEditorSubtitle));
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
