using System.Windows.Media;
using TorchlightBuild.App.Services;
using TorchlightBuild.Core;
using TorchlightBuild.Core.Prisms;
using TorchlightBuild.Core.Talents;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 天赋页的「异度棱镜 / 逆像」配置与养成 ViewModel：
/// 选择棱镜 / 逆像（支持搜索）、查看基础词缀与特殊核心、在 7 × 5 天赋板上选择安装位置、
/// 直接从符合条件的词缀库中选择 3 个随机词缀、还原全部随机词缀。
/// 切换棱镜类型不会重置随机词缀；诡幻棱镜的 +75% 效果按生效文本展示。
/// </summary>
public sealed class PrismConfigViewModel : ObservableObject
{
    private readonly BuildState _state;
    private readonly PrismDatabase _database;
    private readonly Action _onPrismChanged;

    private TalentBoard? _activeBoard;
    private int _activeBoardSlotNumber;

    private bool _isOpen;
    private bool _isInverseMode;
    private bool _isCalibrating;
    private PrismAffixSlot _calibrationSlot = PrismAffixSlot.Range;
    private string _calibrationFilterKey = "all";
    private string _prismQuery = string.Empty;
    private string _calibrationQuery = string.Empty;

    private IReadOnlyList<PrismOptionViewModel> _prismOptions = Array.Empty<PrismOptionViewModel>();
    private PrismOptionViewModel? _selectedOption;
    private IReadOnlyList<PrismAffixSlotViewModel> _affixSlots = Array.Empty<PrismAffixSlotViewModel>();
    private IReadOnlyList<PrismPlacementCellViewModel> _placementCells = Array.Empty<PrismPlacementCellViewModel>();
    private IReadOnlyList<PrismCalibrationFilterViewModel> _calibrationFilters = Array.Empty<PrismCalibrationFilterViewModel>();
    private IReadOnlyList<PrismCalibrationOptionViewModel> _calibrationOptions = Array.Empty<PrismCalibrationOptionViewModel>();
    private string _statusText = "选择一件棱镜，并在当前天赋板选择一个非核心位置进行安装。";
    private string _placementBoardText = "尚未选择天赋板";
    private string _installedStatusText = "未安装";
    private bool _isAffixLibraryOpen;
    private PrismLibraryCategory _selectedLibraryCategory = PrismLibraryCategory.Range;
    private IReadOnlyList<PrismLibraryCategoryViewModel> _affixLibraryCategories = Array.Empty<PrismLibraryCategoryViewModel>();
    private IReadOnlyList<PrismLibraryItemViewModel> _affixLibraryItems = Array.Empty<PrismLibraryItemViewModel>();

    public PrismConfigViewModel(BuildState state, Action onPrismChanged)
        : this(state, onPrismChanged, PrismDatabase.Default)
    {
    }

    public PrismConfigViewModel(BuildState state, Action onPrismChanged, PrismDatabase database)
    {
        _state = state ?? throw new ArgumentNullException(nameof(state));
        _onPrismChanged = onPrismChanged ?? throw new ArgumentNullException(nameof(onPrismChanged));
        _database = database ?? throw new ArgumentNullException(nameof(database));

        OpenEtherealCommand = new RelayCommand(() => OpenMode(false));
        OpenInverseCommand = new RelayCommand(() => OpenMode(true));
        SwitchToEtherealCommand = new RelayCommand(() => SwitchMode(false));
        SwitchToInverseCommand = new RelayCommand(() => SwitchMode(true));
        CloseCommand = new RelayCommand(Close);
        UninstallCommand = new RelayCommand(Uninstall, () => IsInstalled);
        ResetAffixesCommand = new RelayCommand(ResetAffixes, () => SelectedInstance is { AffixCount: > 0 });
        RemovePrismCommand = new RelayCommand(RemovePrism, () => SelectedInstance is not null);
        CancelCalibrationCommand = new RelayCommand(CancelCalibration, () => IsCalibrating);
        OpenAffixLibraryCommand = new RelayCommand(OpenAffixLibrary);
        CloseAffixLibraryCommand = new RelayCommand(CloseAffixLibrary);

        RefreshAll();
    }

    // ==================== 弹窗与模式 ====================

    public bool IsOpen
    {
        get => _isOpen;
        private set => SetProperty(ref _isOpen, value);
    }

    /// <summary>当前配置的是逆像（true）还是异度棱镜（false）。</summary>
    public bool IsInverseMode
    {
        get => _isInverseMode;
        private set
        {
            if (SetProperty(ref _isInverseMode, value))
            {
                OnPropertyChanged(nameof(IsEtherealMode));
                OnPropertyChanged(nameof(ModeTitle));
                OnPropertyChanged(nameof(ModeSubtitle));
            }
        }
    }

    public bool IsEtherealMode => !IsInverseMode;

    public string ModeTitle => IsInverseMode ? "逆像（未完成）" : "异度棱镜";

    public string ModeSubtitle => IsInverseMode
        ? "【未完成】逆像功能尚未完成：目前仅支持配置、安装位置与镜像 / 前置规则预览，映射后的实际效果尚未接入计算。逆像与异度棱镜各最多安装 1 个。"
        : $"从 {_database.EtherealPrisms.Count} 件异度棱镜中选择 1 件；每件可校准 3 个随机词缀孔位。";

    /// <summary>棱镜选择搜索关键词（名称 / 简称 / 效果 / 核心名均可匹配）；为空显示全部。</summary>
    public string PrismQuery
    {
        get => _prismQuery;
        set
        {
            if (SetProperty(ref _prismQuery, value ?? string.Empty))
            {
                RebuildOptions(SelectedInstance);
            }
        }
    }

    /// <summary>由界面搜索框（中文输入法安全，无双向绑定）推送棱镜搜索关键词。</summary>
    public void SetPrismQuery(string? query) => PrismQuery = query ?? string.Empty;

    /// <summary>当前模式下是否没有任何棱镜匹配搜索关键词。</summary>
    public bool HasNoPrismMatch => PrismOptions.Count == 0;

    /// <summary>校准词缀库搜索关键词；为空显示符合条件的全部词缀。</summary>
    public string CalibrationQuery
    {
        get => _calibrationQuery;
        set
        {
            if (SetProperty(ref _calibrationQuery, value ?? string.Empty))
            {
                RebuildCalibrationOptions();
                OnPropertyChanged(nameof(CalibrationEmptyHint));
            }
        }
    }

    /// <summary>由界面搜索框推送校准词缀搜索关键词。</summary>
    public void SetCalibrationQuery(string? query) => CalibrationQuery = query ?? string.Empty;

    /// <summary>校准词缀库当前是否有匹配项。</summary>
    public bool HasNoCalibrationMatch => IsCalibrating && CalibrationOptions.Count == 0;

    /// <summary>当前模式下的可选棱镜（逆像模式只有 1 件）。</summary>
    public IReadOnlyList<PrismOptionViewModel> PrismOptions
    {
        get => _prismOptions;
        private set => SetProperty(ref _prismOptions, value);
    }

    public PrismOptionViewModel? SelectedOption
    {
        get => _selectedOption;
        private set
        {
            if (SetProperty(ref _selectedOption, value))
            {
                OnPropertyChanged(nameof(SelectedDefinition));
                OnPropertyChanged(nameof(SelectedName));
                OnPropertyChanged(nameof(SelectedKindName));
                OnPropertyChanged(nameof(SelectedIcon));
                OnPropertyChanged(nameof(SelectedBaseEffectText));
                OnPropertyChanged(nameof(SelectedCoreEffectText));
                OnPropertyChanged(nameof(HasSelectedCoreEffect));
                OnPropertyChanged(nameof(SelectedDescription));
                OnPropertyChanged(nameof(SelectedEffectSummary));
                OnPropertyChanged(nameof(HasSelectedPrism));
                OnPropertyChanged(nameof(SelectedRangeSummary));
                OnPropertyChanged(nameof(SelectedAffixSummary));
            }
        }
    }

    public PrismInstance? SelectedInstance => _state.Prisms.Get(IsInverseMode);

    public PrismDefinition? SelectedDefinition => SelectedOption?.Definition ?? SelectedInstance?.Definition;

    public bool HasSelectedPrism => SelectedDefinition is not null;

    public string SelectedName => SelectedDefinition?.Name ?? "未选择棱镜";

    public string SelectedKindName => SelectedDefinition?.KindName ?? string.Empty;

    public ImageSource? SelectedIcon => SelectedDefinition is null ? null : AssetImages.PrismIcon(SelectedDefinition.Icon);

    public string SelectedBaseEffectText
    {
        get
        {
            if (SelectedDefinition is null)
            {
                return "请选择一件棱镜。";
            }

            string text = SelectedDefinition.FullBaseEffectText;
            return string.IsNullOrWhiteSpace(text) ? "无基础词缀；随机词缀全部来自校准。" : text;
        }
    }

    public string SelectedCoreEffectText => SelectedDefinition is { HasCoreReplacement: true } definition
        ? $"[{definition.CoreName}] {definition.CoreEffectText}"
        : string.Empty;

    public bool HasSelectedCoreEffect => !string.IsNullOrWhiteSpace(SelectedCoreEffectText);

    public string SelectedDescription => SelectedDefinition?.Description ?? string.Empty;

    public string SelectedEffectSummary => SelectedDefinition is null
        ? string.Empty
        : string.IsNullOrWhiteSpace(SelectedDefinition.FullBaseEffectText)
            ? "可校准 3 个随机词缀"
            : SelectedDefinition.FullBaseEffectText.Replace('\n', ' ');

    public string SelectedRangeSummary
    {
        get
        {
            PrismInstance? instance = SelectedInstance;
            if (instance is null)
            {
                return "未选择棱镜";
            }

            return $"{instance.RangeShape.Name}（棱镜位于第 {instance.RangeShape.AnchorRow} 行第 {instance.RangeShape.AnchorColumn} 列）";
        }
    }

    public string SelectedAffixSummary => SelectedInstance is { } instance
        ? $"已校准 {instance.AffixCount} / 3 个随机词缀"
        : "未校准";

    // ==================== 安装位置 ====================

    public bool HasActiveBoard => _activeBoard is not null;

    /// <summary>当前活动的天赋板槽位（0 = 未选择天赋板）。</summary>
    public int ActiveBoardSlotNumber => _activeBoardSlotNumber;

    public string PlacementBoardText
    {
        get => _placementBoardText;
        private set => SetProperty(ref _placementBoardText, value);
    }

    /// <summary>已安装状态（无论安装在哪个天赋板槽位）。</summary>
    public string InstalledStatusText
    {
        get => _installedStatusText;
        private set => SetProperty(ref _installedStatusText, value);
    }

    public bool IsInstalled => SelectedInstance is { IsInstalled: true };

    public IReadOnlyList<PrismPlacementCellViewModel> PlacementCells
    {
        get => _placementCells;
        private set => SetProperty(ref _placementCells, value);
    }

    // ==================== 词缀与校准 ====================

    public IReadOnlyList<PrismAffixSlotViewModel> AffixSlots
    {
        get => _affixSlots;
        private set => SetProperty(ref _affixSlots, value);
    }

    public bool IsCalibrating
    {
        get => _isCalibrating;
        private set
        {
            if (SetProperty(ref _isCalibrating, value))
            {
                OnPropertyChanged(nameof(ShowAffixEditor));
                OnPropertyChanged(nameof(HasNoCalibrationMatch));
                OnPropertyChanged(nameof(CalibrationMaterialText));
                OnPropertyChanged(nameof(CalibrationPickerTitle));
                OnPropertyChanged(nameof(CalibrationSummaryText));
                OnPropertyChanged(nameof(CalibrationEmptyHint));
            }
        }
    }

    public bool ShowAffixEditor => !IsCalibrating;

    /// <summary>校准词缀选择器的分类筛选（全部 / 小型天赋 / 中型天赋 / 传奇天赋 等）；范围孔位只有「全部」时不显示筛选行。</summary>
    public IReadOnlyList<PrismCalibrationFilterViewModel> CalibrationFilters
    {
        get => _calibrationFilters;
        private set
        {
            if (SetProperty(ref _calibrationFilters, value))
            {
                OnPropertyChanged(nameof(ShowCalibrationFilters));
            }
        }
    }

    public bool ShowCalibrationFilters => CalibrationFilters.Count > 1;

    /// <summary>词缀选择器标题（样式对齐装备词条选择：选择随机词缀（棱镜 · 孔位词缀池））。</summary>
    public string CalibrationPickerTitle => SelectedInstance is { } instance
        ? $"选择随机词缀（{instance.Definition.Name} · {_calibrationSlot.DisplayName()}词缀池）"
        : "选择随机词缀";

    public IReadOnlyList<PrismCalibrationOptionViewModel> CalibrationOptions
    {
        get => _calibrationOptions;
        private set
        {
            if (SetProperty(ref _calibrationOptions, value))
            {
                OnPropertyChanged(nameof(HasNoCalibrationMatch));
                OnPropertyChanged(nameof(CalibrationSummaryText));
            }
        }
    }

    /// <summary>选择器摘要（样式对齐装备词条选择：匹配 N 条 · 孔位 · 当前 …）。</summary>
    public string CalibrationSummaryText => IsCalibrating
        ? $"匹配 {CalibrationOptions.Count} 条 · {_calibrationSlot.DisplayName()} · 当前 {SelectedAffixSummary}"
        : string.Empty;

    /// <summary>无匹配时的提示文案（对齐装备词缀选择器）。</summary>
    public string CalibrationEmptyHint
    {
        get
        {
            string label = _calibrationSlot.DisplayName();
            return string.IsNullOrWhiteSpace(_calibrationQuery)
                ? $"当前筛选条件下没有{label}词缀。"
                : $"没有匹配「{_calibrationQuery}」的{label}词缀。";
        }
    }

    public string CalibrationMaterialText => IsCalibrating
        ? $"校准材料：{_calibrationSlot.GaugeName()} · 直接从符合条件的词缀库中选择 1 条"
        : string.Empty;

    public string AffixPoolSummaryText
        => $"词缀库：范围 {_database.CalibrationPool(PrismAffixSlot.Range).Count} · 稀有 {_database.CalibrationPool(PrismAffixSlot.Rare).Count} · 传奇 {_database.CalibrationPool(PrismAffixSlot.Legendary).Count} · 核心 {_database.CoreEffects.Count}";

    public string RulesText => string.Join("\n", _database.Rules.Select(r => "· " + r.Text));

    public string DataSourceText => $"来源：{_database.Source} · 原始词缀 {_database.BaseAffixes.Count + _database.RangeAffixes.Sum(a => a.Weight) + _database.RareAffixes.Sum(a => a.Weight) + _database.LegendaryAffixes.Sum(a => a.Weight) + _database.AlteredCoreAffixes.Count} 条记录";

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    // ==================== 词缀图鉴 ====================

    public bool IsAffixLibraryOpen
    {
        get => _isAffixLibraryOpen;
        private set
        {
            if (SetProperty(ref _isAffixLibraryOpen, value))
            {
                OnPropertyChanged(nameof(AffixLibrarySubtitle));
            }
        }
    }

    public IReadOnlyList<PrismLibraryCategoryViewModel> AffixLibraryCategories
    {
        get => _affixLibraryCategories;
        private set => SetProperty(ref _affixLibraryCategories, value);
    }

    public IReadOnlyList<PrismLibraryItemViewModel> AffixLibraryItems
    {
        get => _affixLibraryItems;
        private set => SetProperty(ref _affixLibraryItems, value);
    }

    public string AffixLibrarySubtitle => $"共 {AffixLibraryItems.Count} 条 · 覆盖范围 / 稀有 / 传奇 / 基础 / 异化核心 / 特殊核心";

    // ==================== 主页面左侧摘要 ====================

    public string EtherealSummaryTitle => _state.Prisms.EtherealPrism?.Definition.Name ?? "未配置异度棱镜";

    public string EtherealSummaryDetail => DescribePanelInstance(_state.Prisms.EtherealPrism);

    public ImageSource? EtherealSummaryIcon
        => _state.Prisms.EtherealPrism is { } instance ? AssetImages.PrismIcon(instance.Definition.Icon) : null;

    public bool HasEtherealPrism => _state.Prisms.EtherealPrism is not null;

    public string InverseSummaryTitle => _state.Prisms.InverseImage?.Definition.Name ?? "未配置逆像";

    public string InverseSummaryDetail => DescribePanelInstance(_state.Prisms.InverseImage);

    public ImageSource? InverseSummaryIcon
        => _state.Prisms.InverseImage is { } instance ? AssetImages.PrismIcon(instance.Definition.Icon) : null;

    public bool HasInverseImage => _state.Prisms.InverseImage is not null;

    private static string DescribePanelInstance(PrismInstance? instance)
    {
        if (instance is null)
        {
            return "点击配置选择";
        }

        string range = instance.RangeShape.ShortName;
        if (!instance.IsInstalled)
        {
            return $"未安装 · 范围 {range} · {instance.AffixCount}/3 词缀";
        }

        return $"已安装 · {instance.NodeId} · 范围 {range} · {instance.AffixCount}/3 词缀";
    }

    // ==================== 命令 ====================

    public RelayCommand OpenEtherealCommand { get; }

    public RelayCommand OpenInverseCommand { get; }

    public RelayCommand SwitchToEtherealCommand { get; }

    public RelayCommand SwitchToInverseCommand { get; }

    public RelayCommand CloseCommand { get; }

    public RelayCommand UninstallCommand { get; }

    public RelayCommand ResetAffixesCommand { get; }

    public RelayCommand RemovePrismCommand { get; }

    public RelayCommand CancelCalibrationCommand { get; }

    public RelayCommand OpenAffixLibraryCommand { get; }

    public RelayCommand CloseAffixLibraryCommand { get; }

    // ==================== 主流程 ====================

    /// <summary>由天赋页在外部状态变化（例如重选天赋板卸下了棱镜）后调用，刷新所有显示。</summary>
    public void Refresh() => RefreshAll();

    /// <summary>由界面在构建状态变化后写入一条操作反馈。</summary>
    public void ReportStatus(string text) => StatusText = text ?? string.Empty;

    /// <summary>由天赋页在切换当前槽位 / 天赋板时调用，用于刷新安装位置网格。</summary>
    public void UpdateActiveBoard(int slotNumber, TalentBoard? board)
    {
        _activeBoardSlotNumber = board is null ? 0 : slotNumber;
        _activeBoard = board;
        PlacementBoardText = board is null
            ? "尚未选择天赋板。请先在天赋页选择一个天赋板槽位后再安装。"
            : $"安装到当前天赋板：{board.Name}（{slotNumber} 号槽位）";
        RebuildPlacementCells();
        OnPropertyChanged(nameof(HasActiveBoard));
        OnPropertyChanged(nameof(ActiveBoardSlotNumber));
        OnPropertyChanged(nameof(PlacementCells));
    }

    private void OpenMode(bool inverse)
    {
        IsInverseMode = inverse;
        IsOpen = true;
        IsCalibrating = false;
        IsAffixLibraryOpen = false;
        _prismQuery = string.Empty;
        OnPropertyChanged(nameof(PrismQuery));
        _calibrationQuery = string.Empty;
        OnPropertyChanged(nameof(CalibrationQuery));
        if (_state.Prisms.Get(inverse) is null)
        {
            PrismDefinition definition = inverse ? _database.InverseImage : _database.EtherealPrisms[0];
            _state.Prisms.Select(inverse, definition);
            _state.NotifyPrismsChanged();
            _onPrismChanged();
            StatusText = $"已选择：{definition.Name}。点击当前天赋板上的天赋格进行安装。";
        }
        else
        {
            StatusText = "在左侧选择棱镜，在右侧选择安装位置或校准词缀。";
        }

        if (inverse)
        {
            StatusText = "逆像功能尚未完成：仅支持配置、安装与镜像 / 前置规则预览，实际映射效果尚未接入计算。";
        }

        RefreshAll();
    }

    private void SwitchMode(bool inverse)
    {
        if (!IsOpen)
        {
            return;
        }

        OpenMode(inverse);
    }

    private void SelectPrism(PrismOptionViewModel option)
    {
        if (_state.Prisms.Get(IsInverseMode) is { } existing
            && string.Equals(existing.Definition.Id, option.Definition.Id, StringComparison.Ordinal))
        {
            return;
        }

        _state.Prisms.Select(IsInverseMode, option.Definition);
        StatusText = $"已选择：{option.Definition.Name}（随机词缀与安装位置保留）。";
        IsCalibrating = false;
        NotifyPrismChanged();
        RefreshAll();
    }

    private void SelectPlacement(PrismPlacementCellViewModel cell)
    {
        if (!cell.IsNode || _activeBoard is null || _activeBoardSlotNumber == 0 || SelectedInstance is null)
        {
            return;
        }

        if (_state.Prisms.Install(IsInverseMode, _activeBoardSlotNumber, cell.NodeId!, cell.Column, cell.Row))
        {
            StatusText = $"已安装到 {_activeBoard.Name}（{_activeBoardSlotNumber} 号槽位）· 第 {cell.Column + 1} 列第 {cell.Row + 1} 行，覆盖该位置原本效果。";
            NotifyPrismChanged();
            RefreshAll();
        }
    }

    private void Uninstall()
    {
        if (_state.Prisms.Uninstall(IsInverseMode))
        {
            StatusText = "已卸下棱镜，校准结果保留。";
            NotifyPrismChanged();
            RefreshAll();
        }
    }

    private void RemovePrism()
    {
        if (_state.Prisms.Remove(IsInverseMode))
        {
            StatusText = $"已移除{ModeTitle}。";
            IsCalibrating = false;
            NotifyPrismChanged();
            RefreshAll();
        }
    }

    private void ClearAffix(PrismAffixSlotViewModel slot)
    {
        if (_state.Prisms.ClearAffix(IsInverseMode, slot.Slot))
        {
            StatusText = $"已移除「{slot.Title}」的词缀。";
            NotifyPrismChanged();
            RefreshAll();
        }
    }

    private void ResetAffixes()
    {
        if (_state.Prisms.ClearAffixes(IsInverseMode))
        {
            StatusText = "已还原棱镜的全部随机词缀（模拟消耗棱镜修复仪）。";
            IsCalibrating = false;
            NotifyPrismChanged();
            RefreshAll();
        }
    }

    private void OpenCalibration(PrismAffixSlot slot)
    {
        if (SelectedInstance is null)
        {
            return;
        }

        _calibrationSlot = slot;
        _calibrationFilterKey = "all";
        _calibrationQuery = string.Empty;
        OnPropertyChanged(nameof(CalibrationQuery));
        RebuildCalibrationFilters();
        IsCalibrating = true;
        OnPropertyChanged(nameof(CalibrationPickerTitle));
        RebuildCalibrationOptions();
        OnPropertyChanged(nameof(CalibrationMaterialText));
        OnPropertyChanged(nameof(CalibrationSummaryText));
        OnPropertyChanged(nameof(CalibrationEmptyHint));
        CancelCalibrationCommand.RaiseCanExecuteChanged();
    }

    /// <summary>按当前孔位重建词缀选择器的分类筛选（全部 + 该孔位词缀的子类别）。</summary>
    private void RebuildCalibrationFilters()
    {
        var filters = new List<PrismCalibrationFilterViewModel>
        {
            new("all", "全部", _calibrationFilterKey == "all", SelectCalibrationFilter),
        };
        switch (_calibrationSlot)
        {
            case PrismAffixSlot.Rare:
                filters.Add(new("small", "小型天赋", _calibrationFilterKey == "small", SelectCalibrationFilter));
                filters.Add(new("medium", "中型天赋", _calibrationFilterKey == "medium", SelectCalibrationFilter));
                filters.Add(new("legendary", "传奇中型天赋", _calibrationFilterKey == "legendary", SelectCalibrationFilter));
                break;
            case PrismAffixSlot.Legendary:
                filters.Add(new("extra-points", "额外加点", _calibrationFilterKey == "extra-points", SelectCalibrationFilter));
                filters.Add(new("ignore-prereq", "无视前置", _calibrationFilterKey == "ignore-prereq", SelectCalibrationFilter));
                filters.Add(new("two-legendary", "2 传奇条件", _calibrationFilterKey == "two-legendary", SelectCalibrationFilter));
                break;
        }

        CalibrationFilters = filters;
    }

    private void SelectCalibrationFilter(PrismCalibrationFilterViewModel filter)
    {
        if (string.Equals(_calibrationFilterKey, filter.Key, StringComparison.Ordinal))
        {
            return;
        }

        _calibrationFilterKey = filter.Key;
        RebuildCalibrationFilters();
        RebuildCalibrationOptions();
        OnPropertyChanged(nameof(CalibrationEmptyHint));
    }

    /// <summary>当前孔位下词缀是否命中选中的分类筛选。</summary>
    private bool MatchesCalibrationFilter(PrismAffixDefinition affix) => _calibrationFilterKey switch
    {
        "small" => affix.TargetKind == TalentNodeKind.Small,
        "medium" => affix.TargetKind == TalentNodeKind.Medium,
        "legendary" => affix.TargetKind == TalentNodeKind.Legendary,
        "extra-points" => affix.ExtraPointBonuses.Count > 0,
        "ignore-prereq" => affix.IgnorePrerequisiteKinds.Count > 0,
        "two-legendary" => affix.RequiresTwoLegendaryInRange,
        _ => true,
    };

    /// <summary>按当前孔位与所选棱镜类型，把符合条件的词缀库（含诡幻 +75% 生效文本）与搜索关键词刷新到列表。</summary>
    private void RebuildCalibrationOptions()
    {
        if (!IsCalibrating || SelectedInstance is null)
        {
            CalibrationOptions = Array.Empty<PrismCalibrationOptionViewModel>();
            return;
        }

        PrismDefinition? prism = SelectedDefinition;
        PrismAffixDefinition? current = SelectedInstance.GetAffix(_calibrationSlot);
        string[] tokens = _calibrationQuery.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var options = new List<PrismCalibrationOptionViewModel>();
        foreach (PrismAffixDefinition affix in _database.CalibrationPool(_calibrationSlot))
        {
            if (!MatchesCalibrationFilter(affix))
            {
                continue;
            }

            PrismAffixDefinition effective = _database.EffectiveAffix(prism, affix) ?? affix;
            if (!MatchesPrismQuery(tokens, affix.Text, effective.Text, effective.KindName, effective.Shape?.Name, effective.Shape?.Rule))
            {
                continue;
            }

            options.Add(new PrismCalibrationOptionViewModel(
                affix,
                effective,
                ReferenceEquals(current, affix) || string.Equals(current?.Id, affix.Id, StringComparison.Ordinal),
                SelectCalibrationOption));
        }

        CalibrationOptions = options;
        OnPropertyChanged(nameof(CalibrationEmptyHint));
    }

    private void SelectCalibrationOption(PrismCalibrationOptionViewModel option)
    {
        if (SelectedInstance is null || !IsCalibrating)
        {
            return;
        }

        PrismAffixDefinition? current = SelectedInstance.GetAffix(_calibrationSlot);
        if (string.Equals(current?.Id, option.Definition.Id, StringComparison.Ordinal))
        {
            IsCalibrating = false;
            StatusText = $"{_calibrationSlot.Title()} 未改变：{option.Text}";
            return;
        }

        if (_state.Prisms.SetAffix(IsInverseMode, _calibrationSlot, option.Definition))
        {
            StatusText = $"{_calibrationSlot.Title()} 已校准为：{option.Text}";
            IsCalibrating = false;
            NotifyPrismChanged();
            RefreshAll();
        }
    }

    private void CancelCalibration()
    {
        IsCalibrating = false;
        StatusText = "已取消本次校准，词缀未改变。";
    }

    private void Close()
    {
        IsOpen = false;
        IsCalibrating = false;
        IsAffixLibraryOpen = false;
    }

    // ==================== 词缀图鉴 ====================

    private void OpenAffixLibrary()
    {
        RebuildLibraryCategories();
        RebuildLibraryItems();
        IsAffixLibraryOpen = true;
    }

    private void CloseAffixLibrary() => IsAffixLibraryOpen = false;

    private void SelectLibraryCategory(PrismLibraryCategoryViewModel category)
    {
        if (category.Category == _selectedLibraryCategory)
        {
            return;
        }

        _selectedLibraryCategory = category.Category;
        RebuildLibraryCategories();
        RebuildLibraryItems();
    }

    private void RebuildLibraryCategories()
    {
        var categories = new (PrismLibraryCategory Category, string Name, int Count)[]
        {
            (PrismLibraryCategory.Range, "影响范围", _database.RangeAffixes.Count),
            (PrismLibraryCategory.Rare, "稀有附加", _database.RareAffixes.Count),
            (PrismLibraryCategory.Legendary, "传奇机制", _database.LegendaryAffixes.Count),
            (PrismLibraryCategory.Base, "基础词缀", _database.BaseAffixes.Count),
            (PrismLibraryCategory.AlteredCore, "异化核心", _database.AlteredCoreAffixes.Count),
            (PrismLibraryCategory.CoreEffects, "特殊核心", _database.CoreEffects.Count),
        };
        AffixLibraryCategories = categories
            .Select(c => new PrismLibraryCategoryViewModel(
                c.Category, c.Name, c.Count, c.Category == _selectedLibraryCategory, SelectLibraryCategory))
            .ToList();
        OnPropertyChanged(nameof(AffixLibraryCategories));
    }

    private void RebuildLibraryItems()
    {
        AffixLibraryItems = _selectedLibraryCategory switch
        {
            PrismLibraryCategory.Range => _database.RangeAffixes
                .Select(a => new PrismLibraryItemViewModel(
                    "范围",
                    a.Shape?.Name ?? "影响范围",
                    $"权重 {a.Weight} · 棱镜锚点：第 {a.Shape?.AnchorRow} 行第 {a.Shape?.AnchorColumn} 列",
                    $"{a.Text}\n{a.Shape?.Rule}"))
                .ToList(),
            PrismLibraryCategory.Rare => _database.RareAffixes
                .Select(a => new PrismLibraryItemViewModel(
                    "稀有",
                    $"{TalentTreeRules.KindName(a.TargetKind ?? TalentNodeKind.Small)}天赋",
                    $"权重 {a.Weight}",
                    a.Text))
                .ToList(),
            PrismLibraryCategory.Legendary => _database.LegendaryAffixes
                .Select(a => new PrismLibraryItemViewModel(
                    "传奇",
                    "传奇机制",
                    $"权重 {a.Weight}",
                    a.Text))
                .ToList(),
            PrismLibraryCategory.Base => _database.BaseAffixes
                .Select(a => new PrismLibraryItemViewModel(
                    "基础",
                    string.IsNullOrWhiteSpace(a.CoreName) ? BaseAffixKindName(a.BaseKind) : a.CoreName,
                    "基础词缀（不可校准）",
                    string.IsNullOrWhiteSpace(a.CoreEffectText)
                        ? a.Text
                        : $"{a.Text}\n{a.CoreEffectText}"))
                .ToList(),
            PrismLibraryCategory.AlteredCore => _database.AlteredCoreAffixes
                .Select(a => new PrismLibraryItemViewModel(
                    "异化",
                    a.CoreName,
                    a.PenaltyText,
                    a.EffectText))
                .ToList(),
            PrismLibraryCategory.CoreEffects => _database.CoreEffects
                .Select(c => new PrismLibraryItemViewModel(
                    "核心",
                    c.Name,
                    "特殊核心",
                    $"{c.EffectText}\n{c.ReplaceText}"))
                .ToList(),
            _ => Array.Empty<PrismLibraryItemViewModel>(),
        };
        OnPropertyChanged(nameof(AffixLibraryItems));
        OnPropertyChanged(nameof(AffixLibrarySubtitle));
    }

    private static string BaseAffixKindName(string kind) => kind switch
    {
        "core-replace" => "核心替换",
        "core-bonus" => "核心附加",
        "random-affix-bonus" => "随机词缀加成",
        _ => "基础词缀",
    };

    private void NotifyPrismChanged()
    {
        _state.NotifyPrismsChanged();
        _onPrismChanged();
    }

    private void RefreshAll()
    {
        PrismInstance? instance = SelectedInstance;
        RebuildOptions(instance);
        RebuildAffixSlots(instance);
        RebuildPlacementCells();
        RefreshPanelSummaries();
        RefreshDerivedState(instance);
    }

    private void RebuildOptions(PrismInstance? instance)
    {
        IEnumerable<PrismDefinition> source = IsInverseMode
            ? new[] { _database.InverseImage }
            : _database.EtherealPrisms;
        string[] tokens = _prismQuery.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        string? selectedId = instance?.Definition.Id;
        PrismOptions = source
            .Where(definition => MatchesPrismQuery(
                tokens,
                definition.Name,
                definition.ShortName,
                definition.KindName,
                definition.FullBaseEffectText,
                definition.CoreName,
                definition.CoreEffectText))
            .Select(definition => new PrismOptionViewModel(definition, definition.Id == selectedId, SelectPrism))
            .ToList();
        SelectedOption = PrismOptions.FirstOrDefault(o => o.IsSelected);
        OnPropertyChanged(nameof(HasNoPrismMatch));
    }

    private static bool MatchesPrismQuery(string[] tokens, params string?[] fields)
    {
        if (tokens.Length == 0)
        {
            return true;
        }

        foreach (string token in tokens)
        {
            bool hit = false;
            foreach (string? field in fields)
            {
                if (!string.IsNullOrEmpty(field) && field.Contains(token, StringComparison.OrdinalIgnoreCase))
                {
                    hit = true;
                    break;
                }
            }

            if (!hit)
            {
                return false;
            }
        }

        return true;
    }

    private void RebuildAffixSlots(PrismInstance? instance)
    {
        if (instance is null)
        {
            AffixSlots = Array.Empty<PrismAffixSlotViewModel>();
            return;
        }

        AffixSlots = PrismAffixSlots.All
            .Select(slot =>
            {
                PrismAffixDefinition? affix = instance.GetAffix(slot);
                // 诡幻棱镜：随机词缀展示按 +75% 生效后的高值版本。
                PrismAffixDefinition? display = _database.EffectiveAffix(instance.Definition, affix);
                return new PrismAffixSlotViewModel(slot, display, OpenCalibration, ClearAffix);
            })
            .ToList();
    }

    private void RebuildPlacementCells()
    {
        if (_activeBoard is null)
        {
            PlacementCells = Array.Empty<PrismPlacementCellViewModel>();
            return;
        }

        PrismInstance? instance = SelectedInstance;
        bool installedHere = instance is { IsInstalled: true } && instance.BoardSlotNumber == _activeBoardSlotNumber;
        var nodes = _activeBoard.Tree.Nodes.ToDictionary(n => (n.Column, n.Row));
        var mirrorTargets = new HashSet<(int Column, int Row)>();
        if (installedHere && instance is { IsInverse: true })
        {
            foreach (TalentTreeNode node in _activeBoard.Tree.Nodes)
            {
                if (!instance.Covers(node))
                {
                    continue;
                }

                int mirrorColumn = PrismBoardContext.MirrorColumn(node.Column);
                if (nodes.ContainsKey((mirrorColumn, node.Row)))
                {
                    mirrorTargets.Add((mirrorColumn, node.Row));
                }
            }
        }

        var cells = new List<PrismPlacementCellViewModel>(TalentTreeRules.ColumnCount * TalentTreeRules.RowCount);
        for (int row = 0; row < TalentTreeRules.RowCount; row++)
        {
            for (int column = 0; column < TalentTreeRules.ColumnCount; column++)
            {
                nodes.TryGetValue((column, row), out TalentTreeNode? node);
                bool inRange = installedHere && instance!.Covers(column, row);
                bool selected = installedHere && node is not null && instance!.IsHostNode(node.Id);
                bool mirror = mirrorTargets.Contains((column, row));
                cells.Add(new PrismPlacementCellViewModel(
                    column,
                    row,
                    node,
                    selected,
                    inRange,
                    mirror,
                    IsInverseMode,
                    SelectPlacement));
            }
        }

        PlacementCells = cells;
    }

    private void RefreshPanelSummaries()
    {
        OnPropertyChanged(nameof(EtherealSummaryTitle));
        OnPropertyChanged(nameof(EtherealSummaryDetail));
        OnPropertyChanged(nameof(EtherealSummaryIcon));
        OnPropertyChanged(nameof(HasEtherealPrism));
        OnPropertyChanged(nameof(InverseSummaryTitle));
        OnPropertyChanged(nameof(InverseSummaryDetail));
        OnPropertyChanged(nameof(InverseSummaryIcon));
        OnPropertyChanged(nameof(HasInverseImage));
    }

    private void RefreshDerivedState(PrismInstance? instance)
    {
        PlacementBoardText = _activeBoard is null
            ? "尚未选择天赋板。请先在天赋页选择一个天赋板槽位后再安装。"
            : $"安装到当前天赋板：{_activeBoard.Name}（{_activeBoardSlotNumber} 号槽位）";
        InstalledStatusText = instance is { IsInstalled: true }
            ? DescribeInstalled(instance)
            : "未安装（在下方选择位置）";

        OnPropertyChanged(nameof(SelectedInstance));
        OnPropertyChanged(nameof(SelectedDefinition));
        OnPropertyChanged(nameof(HasSelectedPrism));
        OnPropertyChanged(nameof(SelectedName));
        OnPropertyChanged(nameof(SelectedKindName));
        OnPropertyChanged(nameof(SelectedIcon));
        OnPropertyChanged(nameof(SelectedBaseEffectText));
        OnPropertyChanged(nameof(SelectedCoreEffectText));
        OnPropertyChanged(nameof(HasSelectedCoreEffect));
        OnPropertyChanged(nameof(SelectedDescription));
        OnPropertyChanged(nameof(SelectedEffectSummary));
        OnPropertyChanged(nameof(SelectedRangeSummary));
        OnPropertyChanged(nameof(SelectedAffixSummary));
        OnPropertyChanged(nameof(AffixSlots));
        OnPropertyChanged(nameof(PlacementCells));
        OnPropertyChanged(nameof(IsInstalled));
        OnPropertyChanged(nameof(InstalledStatusText));
        OnPropertyChanged(nameof(PlacementBoardText));
        OnPropertyChanged(nameof(HasActiveBoard));
        OnPropertyChanged(nameof(ActiveBoardSlotNumber));
        OnPropertyChanged(nameof(IsCalibrating));
        OnPropertyChanged(nameof(ShowAffixEditor));
        OnPropertyChanged(nameof(HasNoCalibrationMatch));
        OnPropertyChanged(nameof(CalibrationMaterialText));
        OnPropertyChanged(nameof(CalibrationPickerTitle));
        OnPropertyChanged(nameof(CalibrationSummaryText));
        OnPropertyChanged(nameof(CalibrationEmptyHint));
        OnPropertyChanged(nameof(AffixPoolSummaryText));
        OnPropertyChanged(nameof(ModeSubtitle));
        OnPropertyChanged(nameof(DataSourceText));

        UninstallCommand.RaiseCanExecuteChanged();
        ResetAffixesCommand.RaiseCanExecuteChanged();
        RemovePrismCommand.RaiseCanExecuteChanged();
        CancelCalibrationCommand.RaiseCanExecuteChanged();
    }

    private string DescribeInstalled(PrismInstance instance)
    {
        int slot = instance.BoardSlotNumber!.Value;
        string boardName = _state.Talents.GetSlot(slot)?.Board.Name ?? $"{slot} 号天赋板";
        return $"已安装于 {slot} 号槽位「{boardName}」· 第 {instance.PrismColumn + 1} 列第 {instance.PrismRow + 1} 行";
    }
}

/// <summary>棱镜选择列表中的一项。</summary>
public sealed class PrismOptionViewModel : ObservableObject
{
    private bool _isSelected;

    public PrismOptionViewModel(PrismDefinition definition, bool isSelected, Action<PrismOptionViewModel> onSelect)
    {
        Definition = definition ?? throw new ArgumentNullException(nameof(definition));
        Icon = AssetImages.PrismIcon(definition.Icon);
        IsSelected = isSelected;
        SelectCommand = new RelayCommand(() => onSelect(this));
    }

    public PrismDefinition Definition { get; }

    public string Name => Definition.Name;

    public string ShortName => Definition.ShortName;

    public string KindName => Definition.KindName;

    public ImageSource? Icon { get; }

    public string Summary => string.IsNullOrWhiteSpace(Definition.FullBaseEffectText)
        ? "无基础词缀"
        : Definition.FullBaseEffectText.Replace('\n', ' ');

    public string ToolTipText => $"{Definition.Name}\n{Definition.KindName}\n{Summary}\n{Definition.Description}";

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public RelayCommand SelectCommand { get; }
}

/// <summary>棱镜三个随机词缀孔位之一。</summary>
public sealed class PrismAffixSlotViewModel
{
    public PrismAffixSlotViewModel(
        PrismAffixSlot slot,
        PrismAffixDefinition? affix,
        Action<PrismAffixSlot> onCalibrate,
        Action<PrismAffixSlotViewModel> onClear)
    {
        Slot = slot;
        Affix = affix;
        CalibrateCommand = new RelayCommand(() => onCalibrate(slot));
        ClearCommand = new RelayCommand(() => onClear(this), () => HasAffix);
    }

    public PrismAffixSlot Slot { get; }

    public string Title => Slot.Title();

    public string SlotBadge => Slot switch
    {
        PrismAffixSlot.Range => "1",
        PrismAffixSlot.Rare => "2",
        PrismAffixSlot.Legendary => "3",
        _ => "?",
    };

    public PrismAffixDefinition? Affix { get; }

    public bool HasAffix => Affix is not null;

    public bool IsEmpty => Affix is null;

    public string CurrentText => Affix is null
        ? "未校准"
        : Slot == PrismAffixSlot.Range
            ? Affix.Shape?.Name ?? Affix.Text
            : Affix.Text.Replace('\n', ' ');

    public string CurrentKindName => Affix?.KindName ?? string.Empty;

    public string EmptyHint => Slot switch
    {
        PrismAffixSlot.Range => "默认 1 × 1；点击校准直接从符合条件的范围词缀库中选择",
        PrismAffixSlot.Rare => "点击校准，从符合条件的稀有附加词缀库中直接选择",
        PrismAffixSlot.Legendary => "点击校准，从符合条件的传奇机制词缀库中直接选择",
        _ => "未校准",
    };

    public string MaterialText => $"{Slot.GaugeName()} · 直接从符合条件的词缀库中选择";

    public string ToolTipText => Affix is null ? EmptyHint : $"{Title}\n{Affix.Text}";

    public RelayCommand CalibrateCommand { get; }

    public RelayCommand ClearCommand { get; }
}

/// <summary>校准词缀选择器的一个分类筛选（样式对齐装备词条选择器的词缀库胶囊）。</summary>
public sealed class PrismCalibrationFilterViewModel
{
    private readonly Action<PrismCalibrationFilterViewModel> _onSelect;

    public PrismCalibrationFilterViewModel(
        string key,
        string label,
        bool isSelected,
        Action<PrismCalibrationFilterViewModel> onSelect)
    {
        Key = key ?? throw new ArgumentNullException(nameof(key));
        Label = label ?? throw new ArgumentNullException(nameof(label));
        IsSelected = isSelected;
        _onSelect = onSelect ?? throw new ArgumentNullException(nameof(onSelect));
        SelectCommand = new RelayCommand(() => _onSelect(this));
    }

    public string Key { get; }

    public string Label { get; }

    public bool IsSelected { get; }

    public RelayCommand SelectCommand { get; }
}

/// <summary>
/// 校准词缀库中的一个可选词缀（<see cref="Definition"/> 为写入棱镜的普通版词缀；Text / ShapeRule 为当前棱镜下的生效文本）。
/// 行结构与装备词条选择器一致：左侧词缀库徽标 + 主文本 + 右侧「当前 / 诡幻 +75%」徽标与「选择」按钮。
/// </summary>
public sealed class PrismCalibrationOptionViewModel
{
    public PrismCalibrationOptionViewModel(
        PrismAffixDefinition definition,
        PrismAffixDefinition effective,
        bool isCurrent,
        Action<PrismCalibrationOptionViewModel> onSelect)
    {
        Definition = definition ?? throw new ArgumentNullException(nameof(definition));
        Effective = effective ?? definition;
        IsCurrent = isCurrent;
        SelectCommand = new RelayCommand(() => onSelect(this));
    }

    /// <summary>写入棱镜实例的词缀定义（普通版，切换棱镜类型时保持不变）。</summary>
    public PrismAffixDefinition Definition { get; }

    /// <summary>当前棱镜下的生效版本（诡幻为 +75% 高值版；其余与 Definition 相同）。</summary>
    public PrismAffixDefinition Effective { get; }

    public string KindName => Effective.KindName;

    /// <summary>左侧词缀库徽标文案。</summary>
    public string LibraryName => Definition.Kind switch
    {
        PrismAffixKind.Range => "范围词缀",
        PrismAffixKind.Rare => "稀有词缀",
        PrismAffixKind.Legendary => "传奇词缀",
        _ => Definition.KindName,
    };

    /// <summary>子类别徽标（稀有按作用天赋类型、传奇按机制类型、范围按矩形形状）。</summary>
    public string CategoryTag => Definition.Kind switch
    {
        PrismAffixKind.Range => Definition.Shape?.Name ?? "影响范围",
        PrismAffixKind.Rare => Definition.TargetKind is { } kind ? TalentTreeRules.KindName(kind) : "通用",
        PrismAffixKind.Legendary => Definition.ExtraPointBonuses.Count > 0
            ? "额外加点"
            : Definition.IgnorePrerequisiteKinds.Count > 0
                ? "无视前置"
                : Definition.RequiresTwoLegendaryInRange ? "2 传奇条件" : "传奇机制",
        _ => string.Empty,
    };

    public string Text => Effective.Text.Replace('\n', ' ');

    public string ShapeRule => Effective.Shape is null ? string.Empty : Effective.Shape.Rule;

    public bool HasShapeRule => !string.IsNullOrWhiteSpace(ShapeRule);

    /// <summary>是否即当前已校准的词缀。</summary>
    public bool IsCurrent { get; }

    public bool IsBoosted => !ReferenceEquals(Definition, Effective);

    public string SelectButtonText => "选择";

    public string SelectButtonToolTip => IsCurrent
        ? "当前已校准为该词缀；再次点击将保留原结果"
        : IsBoosted
            ? "选择该词缀作为最终校准结果（诡幻 +75% 生效文本）"
            : "选择该词缀作为最终校准结果";

    public string MetaText
    {
        get
        {
            string lines = string.IsNullOrEmpty(ShapeRule) ? Effective.Text : $"{Effective.Text}\n{ShapeRule}";
            return $"{LibraryName} · {CategoryTag} · 权重 {Definition.Weight}\n{lines}";
        }
    }

    public RelayCommand SelectCommand { get; }
}

/// <summary>7 × 5 安装位置预览格。</summary>
public sealed class PrismPlacementCellViewModel
{
    public PrismPlacementCellViewModel(
        int column,
        int row,
        TalentTreeNode? node,
        bool isSelected,
        bool isInRange,
        bool isMirrorTarget,
        bool isInverseMode,
        Action<PrismPlacementCellViewModel> onSelect)
    {
        Column = column;
        Row = row;
        Node = node;
        NodeId = node?.Id ?? string.Empty;
        IsNode = node is not null;
        IsSelected = isSelected;
        IsInRange = isInRange;
        IsMirrorTarget = isMirrorTarget;
        Command = new RelayCommand(() => onSelect(this), () => IsNode);

        Label = node is null ? string.Empty : node.Kind switch
        {
            TalentNodeKind.Small => "小",
            TalentNodeKind.Medium => "中",
            TalentNodeKind.Legendary => "传",
            _ => string.Empty,
        };
        Badge = isSelected ? "镜" : isMirrorTarget ? "映" : string.Empty;

        if (!IsNode)
        {
            Background = PrismUiPalette.Create("#0B111C");
            BorderBrush = PrismUiPalette.Create("#1B2433");
            BorderThickness = 1;
            Opacity = 0.55;
        }
        else if (isSelected)
        {
            Background = PrismUiPalette.Create("#3B2B11");
            BorderBrush = PrismUiPalette.Create("#F5BE55");
            BorderThickness = 2.2;
            Opacity = 1;
        }
        else if (isMirrorTarget)
        {
            Background = PrismUiPalette.Create("#12303C");
            BorderBrush = PrismUiPalette.Create("#38BDF8");
            BorderThickness = 1.6;
            Opacity = 1;
        }
        else if (isInRange)
        {
            Background = isInverseMode ? PrismUiPalette.Create("#14313D") : PrismUiPalette.Create("#2B2142");
            BorderBrush = isInverseMode ? PrismUiPalette.Create("#38BDF8") : PrismUiPalette.Create("#A78BFA");
            BorderThickness = 1.4;
            Opacity = 1;
        }
        else
        {
            Background = PrismUiPalette.Create("#182131");
            BorderBrush = PrismUiPalette.Create("#34425B");
            BorderThickness = 1;
            Opacity = 0.95;
        }

        ToolTipText = BuildToolTip();
    }

    public int Column { get; }

    public int Row { get; }

    public TalentTreeNode? Node { get; }

    public string NodeId { get; }

    public bool IsNode { get; }

    public bool IsSelected { get; }

    public bool IsInRange { get; }

    public bool IsMirrorTarget { get; }

    public string Label { get; }

    public string Badge { get; }

    public bool HasBadge => !string.IsNullOrEmpty(Badge);

    public string AccessibleName => Node is null
        ? $"第 {Column + 1} 列第 {Row + 1} 行（空位）"
        : $"第 {Column + 1} 列第 {Row + 1} 行 {TalentTreeRules.KindName(Node.Kind)}（{(IsSelected ? "当前安装位置" : IsMirrorTarget ? "逆像映射目标，无前置需求" : IsInRange ? "影响范围内" : "可安装")}）";

    public Brush Background { get; }

    public Brush BorderBrush { get; }

    public double BorderThickness { get; }

    public double Opacity { get; }

    public RelayCommand Command { get; }

    public string ToolTipText { get; }

    private string BuildToolTip()
    {
        if (Node is null)
        {
            return IsInRange ? $"第 {Column + 1} 列第 {Row + 1} 行（空位，范围覆盖但无可影响天赋）" : string.Empty;
        }

        var lines = new List<string>
        {
            $"第 {Column + 1} 列第 {Row + 1} 行 · {TalentTreeRules.KindName(Node.Kind)}（{Node.MaxPoints} 点）",
        };
        if (IsSelected)
        {
            lines.Add("当前为棱镜安装位置；该位置原本效果被覆盖");
        }
        else if (IsInRange)
        {
            lines.Add("位于棱镜影响范围内");
        }

        if (IsMirrorTarget)
        {
            lines.Add("逆像镜像映射的目标位置");
        }

        return string.Join("\n", lines);
    }
}

/// <summary>词缀图鉴分类。</summary>
public enum PrismLibraryCategory
{
    Range,
    Rare,
    Legendary,
    Base,
    AlteredCore,
    CoreEffects,
}

/// <summary>词缀图鉴左侧 / 顶部的分类按钮。</summary>
public sealed class PrismLibraryCategoryViewModel
{
    public PrismLibraryCategoryViewModel(
        PrismLibraryCategory category,
        string name,
        int count,
        bool isSelected,
        Action<PrismLibraryCategoryViewModel> onSelect)
    {
        Category = category;
        Name = name;
        Count = count;
        IsSelected = isSelected;
        SelectCommand = new RelayCommand(() => onSelect(this));
    }

    public PrismLibraryCategory Category { get; }

    public string Name { get; }

    public int Count { get; }

    public bool IsSelected { get; }

    public RelayCommand SelectCommand { get; }
}

/// <summary>词缀图鉴中的一条只读记录。</summary>
public sealed class PrismLibraryItemViewModel
{
    public PrismLibraryItemViewModel(string badge, string title, string meta, string text)
    {
        Badge = badge ?? string.Empty;
        Title = title ?? string.Empty;
        Meta = meta ?? string.Empty;
        Text = text ?? string.Empty;
    }

    public string Badge { get; }

    public string Title { get; }

    public string Meta { get; }

    public string Text { get; }

    public bool HasMeta => !string.IsNullOrWhiteSpace(Meta);

    public string ToolTipText => string.IsNullOrWhiteSpace(Meta)
        ? $"{Title}\n{Text}"
        : $"{Title}\n{Meta}\n{Text}";
}

/// <summary>异度棱镜配置弹窗使用的画刷（冻结后复用）。</summary>
internal static class PrismUiPalette
{
    public static Brush Create(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
}
