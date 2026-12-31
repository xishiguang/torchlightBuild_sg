using System.Collections.ObjectModel;
using System.Windows.Input;
using TorchlightBuild.Core.Equipment;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 装备词缀编辑窗口（草稿模式）：编辑对象为一份独立的装备草稿（<see cref="Instance"/>），
/// 构成 = 固有词条（跟随基底只读）+ 基础词条（仅珍品最多 2 条，非珍品不可选）+ 3 前缀 + 3 后缀。
/// 至臻词缀与进阶词缀各最多 2 条；超出时 <see cref="CanSave"/> 为 <c>false</c>，「保存装备」按钮禁用且不可保存。
/// </summary>
public sealed class EquipmentAffixEditorViewModel : ObservableObject
{
    private readonly Action _close;
    private readonly Func<bool> _onSave;
    private readonly LegendaryEquipmentDatabase _legendaryDatabase;
    private readonly VoraxDatabase _voraxDatabase;
    private bool _isPickerOpen;
    private EquipmentAffixCategory _pickCategory = EquipmentAffixCategory.Prefix;
    private int _pickSlotIndex;
    private EquipmentAffixLibraryKind? _selectedLibrary;
    private bool _isStitchedLegendaryFilterActive;
    private bool _isStitchDialogOpen;
    private bool _isStitchTierDialogOpen;
    private bool _isSequenceDialogOpen;
    private bool _isBlendingDialogOpen;
    private EquipmentLegendaryOptionViewModel? _selectedStitchLegendary;
    private EquipmentLegendaryTierOptionViewModel? _selectedStitchTierOption;
    private string _searchQuery = string.Empty;
    private bool _closed;

    public EquipmentAffixEditorViewModel(EquipmentInstance instance, Action close, Func<bool> onSave)
    {
        Instance = instance ?? throw new ArgumentNullException(nameof(instance));
        ItemLevelOptions = EquipmentViewModel.CraftItemLevelChoices
            .Select(level => new EquipmentCraftItemLevelOptionViewModel(level))
            .ToList();
        _close = close ?? throw new ArgumentNullException(nameof(close));
        _onSave = onSave ?? throw new ArgumentNullException(nameof(onSave));
        _legendaryDatabase = LegendaryEquipmentDatabase.Default;
        _voraxDatabase = VoraxDatabase.Default;
        BlendingOptions = new ObservableCollection<EquipmentBlendingRitualOptionViewModel>();
        if (IsBelt)
        {
            foreach (BlendingRitualAffixDefinition affix in BlendingRitualsDatabase.Default.Affixes)
            {
                BlendingOptions.Add(new EquipmentBlendingRitualOptionViewModel(affix, SelectBlendingRitual));
            }
        }
        SequenceOptions = new ObservableCollection<EquipmentTowerSequenceOptionViewModel>();
        if (IsWeapon)
        {
            foreach (TowerSequenceAffixDefinition affix in TowerSequenceAffixDatabase.Default.AllAffixes
                         .Where(a => a.Sources.Contains(instance.Definition.Name, StringComparer.Ordinal)))
            {
                SequenceOptions.Add(new EquipmentTowerSequenceOptionViewModel(affix, SelectTowerSequence));
            }
        }
        AffixSet = instance.AffixSet ?? EquipmentAffixDatabase.Default.Find(instance.Base.TypeId)
            ?? throw new InvalidOperationException($"找不到装备类型 {instance.Base.TypeName} 的词缀库。");

        CloseCommand = new RelayCommand(CloseWithoutSaving);
        SaveEquipmentCommand = new RelayCommand(_ => SaveDraft(), _ => CanSave);
        BackToSlotsCommand = new RelayCommand(ClosePicker);
        OpenSequenceDialogCommand = new RelayCommand(OpenSequenceDialog);
        CloseSequenceDialogCommand = new RelayCommand(() => IsSequenceDialogOpen = false);
        ClearSequenceCommand = new RelayCommand(ClearTowerSequence);
        OpenBlendingDialogCommand = new RelayCommand(OpenBlendingDialog);
        CloseBlendingDialogCommand = new RelayCommand(() => IsBlendingDialogOpen = false);
        ClearBlendingCommand = new RelayCommand(ClearBlendingRitual);

        BaseAffixRows = new ObservableCollection<EquipmentAffixSlotEditorRowViewModel>(
            Enumerable.Range(0, EquipmentInstance.BaseAffixSlotCount)
                .Select(i => new EquipmentAffixSlotEditorRowViewModel(this, EquipmentAffixCategory.Base, i)));
        PrefixRows = new ObservableCollection<EquipmentAffixSlotEditorRowViewModel>(
            Enumerable.Range(0, EquipmentInstance.CraftedSlotCount)
                .Select(i => new EquipmentAffixSlotEditorRowViewModel(this, EquipmentAffixCategory.Prefix, i)));
        SuffixRows = new ObservableCollection<EquipmentAffixSlotEditorRowViewModel>(
            Enumerable.Range(0, EquipmentInstance.CraftedSlotCount)
                .Select(i => new EquipmentAffixSlotEditorRowViewModel(this, EquipmentAffixCategory.Suffix, i)));

        LibraryFilters = new ObservableCollection<EquipmentAffixLibraryFilterViewModel>
        {
            new("全部词缀库", null, SelectLibraryFilter),
            new("初阶词缀", EquipmentAffixLibraryKind.Basic, SelectLibraryFilter),
            new("进阶词缀", EquipmentAffixLibraryKind.Advanced, SelectLibraryFilter),
            new("至臻词缀", EquipmentAffixLibraryKind.Pinnacle, SelectLibraryFilter),
        };
        LibraryFilters[0].IsSelected = true;

        StitchLegendaryOptions = new ObservableCollection<EquipmentLegendaryOptionViewModel>();
        StitchTierOptions = new ObservableCollection<EquipmentLegendaryTierOptionViewModel>();
        if (IsVorax)
        {
            foreach (string id in _voraxDatabase.AllowedLegendaryIds(instance.VoraxLimb!))
            {
                if (_legendaryDatabase.Find(id) is { } definition)
                {
                    StitchLegendaryOptions.Add(new EquipmentLegendaryOptionViewModel(definition, SelectStitchLegendary));
                }
            }
        }

        OpenStitchDialogCommand = new RelayCommand(OpenStitchDialog);
        CloseStitchDialogCommand = new RelayCommand(() => IsStitchDialogOpen = false);
        BackFromStitchTierCommand = new RelayCommand(() => IsStitchTierDialogOpen = false);
        ClearStitchedLegendaryCommand = new RelayCommand(ClearStitchedLegendary, () => HasStitchedLegendary);
        ConfirmStitchTierCommand = new RelayCommand(ConfirmStitchTier, () => _selectedStitchLegendary is not null && _selectedStitchTierOption is not null);
        ToggleStitchedLegendaryFilterCommand = new RelayCommand(ToggleStitchedLegendaryFilter, () => HasStitchedLegendary);

        FilteredAffixes = new ObservableCollection<EquipmentAffixPickOptionViewModel>();
        RefreshAll();
    }

    /// <summary>正在编辑的草稿实例（与装备库中的实例隔离，保存时才提交）。</summary>
    public EquipmentInstance Instance { get; }

    public EquipmentAffixSet AffixSet { get; }

    public bool IsVorax => Instance.IsVorax;

    public bool HasStitchedLegendary => Instance.StitchedLegendary is not null;

    public string VoraxStitchHintText => Instance.VoraxLimb is { } limb
        ? $"{limb.StitchHint} · 最多同时穿戴 1 件渴瘾装备"
        : string.Empty;

    public string StitchedLegendaryText => Instance.StitchedLegendary is { } legendary
        ? $"已选缝合传奇：{legendary.Name}（{Instance.StitchedLegendaryTierLabel} · {legendary.AffixCount} 条词缀可加入前缀 / 后缀）"
        : "尚未选择缝合传奇装备（可选 1 件）";

    public bool IsWeapon => EquipmentLoadout.IsWeaponCategory(Instance.Definition.Category);

    public bool IsBelt => Instance.Definition.Category == EquipmentCategory.Belt;

    public ObservableCollection<EquipmentBlendingRitualOptionViewModel> BlendingOptions { get; }

    public bool IsBlendingDialogOpen
    {
        get => _isBlendingDialogOpen;
        private set => SetProperty(ref _isBlendingDialogOpen, value);
    }

    public string BlendingSummaryText => Instance.BlendingRitualAffix is { } affix
        ? $"已选调香：{affix.Type} · {affix.Text.Replace('\n', ' ')}"
        : $"尚未选择调香词缀（当前腰带可选 {BlendingOptions.Count} 条调香词缀）";

    public RelayCommand OpenBlendingDialogCommand { get; }
    public RelayCommand CloseBlendingDialogCommand { get; }
    public RelayCommand ClearBlendingCommand { get; }

    private void OpenBlendingDialog()
    {
        if (!IsBelt || BlendingOptions.Count == 0) return;
        IsBlendingDialogOpen = true;
    }

    private void SelectBlendingRitual(BlendingRitualAffixDefinition affix)
    {
        if (!Instance.SetBlendingRitualAffix(affix)) return;
        IsBlendingDialogOpen = false;
        RefreshAll();
        OnPropertyChanged(nameof(BlendingSummaryText));
    }

    private void ClearBlendingRitual()
    {
        if (!Instance.ClearBlendingRitualAffix()) return;
        RefreshAll();
        OnPropertyChanged(nameof(BlendingSummaryText));
    }

    public ObservableCollection<EquipmentTowerSequenceOptionViewModel> SequenceOptions { get; }

    public bool IsSequenceDialogOpen
    {
        get => _isSequenceDialogOpen;
        private set => SetProperty(ref _isSequenceDialogOpen, value);
    }

    public string TowerSequenceSummaryText => Instance.TowerSequenceAffix is { } seq
        ? $"已选高塔序列：{seq.SequenceName} · {seq.Text.Replace('\n', ' ')}"
        : $"尚未选择高塔序列词缀（当前武器类型：{Instance.Definition.Name}，可选 {SequenceOptions.Count} 条）";

    public RelayCommand OpenSequenceDialogCommand { get; }
    public RelayCommand CloseSequenceDialogCommand { get; }
    public RelayCommand ClearSequenceCommand { get; }

    private void OpenSequenceDialog()
    {
        if (!IsWeapon || SequenceOptions.Count == 0) return;
        IsSequenceDialogOpen = true;
    }

    private void SelectTowerSequence(TowerSequenceAffixDefinition affix)
    {
        if (!Instance.SetTowerSequenceAffix(affix)) return;
        IsSequenceDialogOpen = false;
        RefreshAll();
        OnPropertyChanged(nameof(TowerSequenceSummaryText));
    }

    private void ClearTowerSequence()
    {
        if (!Instance.ClearTowerSequenceAffix()) return;
        RefreshAll();
        OnPropertyChanged(nameof(TowerSequenceSummaryText));
    }

    public bool IsStitchDialogOpen
    {
        get => _isStitchDialogOpen;
        private set => SetProperty(ref _isStitchDialogOpen, value);
    }

    public bool IsStitchTierDialogOpen
    {
        get => _isStitchTierDialogOpen;
        private set => SetProperty(ref _isStitchTierDialogOpen, value);
    }

    public ObservableCollection<EquipmentLegendaryOptionViewModel> StitchLegendaryOptions { get; }

    public ObservableCollection<EquipmentLegendaryTierOptionViewModel> StitchTierOptions { get; }

    public string SelectedStitchLegendaryTitleText => _selectedStitchLegendary is null
        ? string.Empty
        : $"已选：{_selectedStitchLegendary.Name}（{_selectedStitchLegendary.TypeName} · {_selectedStitchLegendary.RequiredLevelText}）";

    public EquipmentLegendaryTierOptionViewModel? SelectedStitchTierOption
    {
        get => _selectedStitchTierOption;
        set
        {
            if (value is null || !SetProperty(ref _selectedStitchTierOption, value))
            {
                return;
            }

            foreach (EquipmentLegendaryTierOptionViewModel option in StitchTierOptions)
            {
                option.IsSelected = ReferenceEquals(option, value);
            }

            ConfirmStitchTierCommand.RaiseCanExecuteChanged();
        }
    }

    public bool IsStitchedLegendaryFilterActive => _isStitchedLegendaryFilterActive;

    public bool ShowStitchedLegendaryFilter => IsVorax && HasStitchedLegendary && _pickCategory.IsCraftable() && IsPickerOpen;

    public string StitchedLegendaryFilterLabel => Instance.StitchedLegendary is { } legendary
        ? $"缝合传奇：{legendary.Name}（{Instance.StitchedLegendaryTierLabel}）"
        : string.Empty;

    public ICommand OpenStitchDialogCommand { get; }

    public ICommand CloseStitchDialogCommand { get; }

    public ICommand BackFromStitchTierCommand { get; }

    public RelayCommand ClearStitchedLegendaryCommand { get; }

    public RelayCommand ConfirmStitchTierCommand { get; }

    public RelayCommand ToggleStitchedLegendaryFilterCommand { get; }

    public ICommand CloseCommand { get; }

    public ICommand SaveEquipmentCommand { get; }

    public ICommand BackToSlotsCommand { get; }

    public ObservableCollection<EquipmentAffixSlotEditorRowViewModel> BaseAffixRows { get; }

    public ObservableCollection<EquipmentAffixSlotEditorRowViewModel> PrefixRows { get; }

    public ObservableCollection<EquipmentAffixSlotEditorRowViewModel> SuffixRows { get; }

    public ObservableCollection<EquipmentAffixLibraryFilterViewModel> LibraryFilters { get; }

    public ObservableCollection<EquipmentAffixPickOptionViewModel> FilteredAffixes { get; }

    public string TitleText => $"{(Instance.HasRemarkName ? $"{Instance.DisplayName}（原名：{Instance.DefaultDisplayName}）" : Instance.DisplayName)} · {Instance.Rarity.DisplayName()}装备";

    public string CategoryText => $"{Instance.Base.CategoryName} · {Instance.Base.TypeName}";

    public string BaseTagText => Instance.IsPriceless
        ? $"{Instance.Base.RequiredLevelText} · 珍品草稿"
        : $"{Instance.Base.RequiredLevelText} · 草稿";

    public IReadOnlyList<EquipmentInherentAffix> InherentAffixes => Instance.InherentAffixes;

    public bool HasInherentAffixes => InherentAffixes.Count > 0;

    public bool ShowNoInherentAffixes => !HasInherentAffixes;

    public string RuleText => IsVorax
        ? $"渴瘾装备（红色 · 渴瘾专属词缀库 · 最多同时穿戴 1 件）：可选 1 件缝合传奇装备并在前 / 后缀中加入其词缀 · 物品等级 {Instance.ItemLevel} · 至臻与进阶各最多 2 条 · 同一词缀不可重复选择"
        : Instance.IsPriceless
            ? $"珍品装备（物品等级 {Instance.ItemLevel}）：名称附（珍品）· 可选至臻词缀 · 基础词条最多 2 条 + 3 前缀 + 3 后缀 · 同一词缀不可重复选择"
            : $"非珍品装备（物品等级 {Instance.ItemLevel}）：不可选基础词条与至臻词缀（物品等级 100 珍品装备解锁至臻与 2 条基础词条）· 3 前缀 + 3 后缀 · 同一词缀不可重复选择";

    /// <summary>打造时可下拉选择的物品等级档位（100 / 86 / 82）。</summary>
    public IReadOnlyList<EquipmentCraftItemLevelOptionViewModel> ItemLevelOptions { get; }

    public EquipmentCraftItemLevelOptionViewModel? SelectedItemLevelOption
    {
        get => ItemLevelOptions.FirstOrDefault(o => o.Level == Instance.ItemLevel);
        set
        {
            if (value is not null && value.Level != Instance.ItemLevel)
            {
                SetItemLevel(value.Level);
            }
        }
    }

    public string ItemLevelBadgeText => $"物品等级 {Instance.ItemLevel}";

    public string ItemLevelHintText => Instance.IsPriceless
        ? $"仅显示 Lv ≤ {Instance.ItemLevel} 的 T 阶 · 当前为珍品（名称带（珍品））：可选至臻词缀，2 条基础词条槽已开放"
        : $"仅显示 Lv ≤ {Instance.ItemLevel} 的 T 阶 · 非珍品：不可选基础词条与至臻词缀（调至 100 级解锁）";

    public string BaseAffixCountText => $"{Instance.BaseAffixCount} / {Instance.MaxBaseAffixCount}";

    public string PrefixCountText => $"{Instance.PrefixCount} / {EquipmentInstance.CraftedSlotCount}";

    public string SuffixCountText => $"{Instance.SuffixCount} / {EquipmentInstance.CraftedSlotCount}";

    public string PinnacleCountText => $"至臻 {Instance.PinnacleCount} / {EquipmentInstance.MaxPinnacleCount}";

    public string AdvancedCountText => $"进阶 {Instance.AdvancedCount} / {EquipmentInstance.MaxAdvancedCount}";

    public bool IsPinnacleOverLimit => Instance.PinnacleCount > EquipmentInstance.MaxPinnacleCount;

    public bool IsAdvancedOverLimit => Instance.AdvancedCount > EquipmentInstance.MaxAdvancedCount;

    public bool CanSave => Instance.CanSave;

    public bool IsSaveBlocked => !CanSave;

    public string SaveBlockHintText => CanSave
        ? string.Empty
        : "无法保存：" + string.Join("；", Instance.ValidateCraftLimits());

    public string BaseAffixSectionHintText => Instance.IsPriceless
        ? "（珍品装备：最多 2 条，可空、可更换、可清空）"
        : "（非珍品不可选；物品等级 100 珍品装备解锁 2 条）";

    public string LimitSummaryText => $"至臻 {Instance.PinnacleCount}/2 · 进阶 {Instance.AdvancedCount}/2";

    public bool IsPickerOpen
    {
        get => _isPickerOpen;
        private set
        {
            if (SetProperty(ref _isPickerOpen, value))
            {
                OnPropertyChanged(nameof(ShowSlotsPanel));
            }
        }
    }

    public bool ShowSlotsPanel => !IsPickerOpen;

    private static string LabelOf(EquipmentAffixCategory category) => category switch
    {
        EquipmentAffixCategory.Base => "基础词条",
        EquipmentAffixCategory.Prefix => "前缀",
        EquipmentAffixCategory.Suffix => "后缀",
        _ => category.DisplayName(),
    };

    public string PickerTitle => _isStitchedLegendaryFilterActive && Instance.StitchedLegendary is { } legendary
        ? $"选择{LabelOf(_pickCategory)}（缝合传奇：{legendary.Name} · {Instance.StitchedLegendaryTierLabel}）"
        : IsVorax
            ? $"选择{LabelOf(_pickCategory)}（{Instance.Base.Name} · 渴瘾专属词缀库）"
            : $"选择{LabelOf(_pickCategory)}（{Instance.Base.Name} · {Instance.Base.TypeName}词缀池）";

    public bool ShowLibraryFilters => _pickCategory.IsCraftable();

    public string SearchQuery
    {
        get => _searchQuery;
        private set => SetProperty(ref _searchQuery, value);
    }

    public string PickerSummaryText => _isStitchedLegendaryFilterActive
        ? $"匹配 {FilteredAffixes.Count} 条 · 缝合传奇「{Instance.StitchedLegendary?.Name}」{Instance.StitchedLegendaryTierLabel} · 当前 {LimitSummaryText}"
        : IsVorax
            ? $"匹配 {FilteredAffixes.Count} 条 · {LabelOf(_pickCategory)} · 物品等级 {Instance.ItemLevel} · 当前 {LimitSummaryText}"
            : $"匹配 {FilteredAffixes.Count} 条 · {LabelOf(_pickCategory)} · 物品等级 {Instance.ItemLevel} · 当前 {LimitSummaryText}";

    public bool HasNoAffixMatch => FilteredAffixes.Count == 0;

    public string PickerEmptyHint => _pickCategory.IsCraftable()
        && _selectedLibrary == EquipmentAffixLibraryKind.Pinnacle
        && !Instance.IsPriceless
        ? $"只有物品等级 {EquipmentInstance.PricelessItemLevel} 的珍品装备可以选择至臻词缀（当前物品等级 {Instance.ItemLevel}），请先将物品等级调至 100。"
        : $"没有匹配「{_searchQuery}」的{LabelOf(_pickCategory)}。";

    private IEnumerable<EquipmentAffixDefinition> PoolForPick => AffixSet.ByCategory(_pickCategory);

    /// <summary>关闭窗口但不保存（关闭按钮 / 取消按钮 / 外层关闭命令共用）。</summary>
    public void CloseWithoutSaving()
    {
        if (_closed)
        {
            return;
        }

        _closed = true;
        _close();
    }

    private void SaveDraft()
    {
        if (!CanSave)
        {
            NotifyLimitStateChanged();
            return;
        }

        if (!Instance.CanSave)
        {
            NotifyLimitStateChanged();
            return;
        }

        if (_onSave())
        {
            _closed = true;
        }
        else
        {
            NotifyLimitStateChanged();
        }
    }

    /// <summary>切换打造物品等级（范围 1 ~ 100，下拉框提供 100 / 86 / 82 三档），自动收敛可选 T 阶、珍品与基础词条限制并刷新界面。</summary>
    public void SetItemLevel(int level)
    {
        if (level < EquipmentInstance.MinItemLevel || level > EquipmentInstance.MaxItemLevel)
        {
            return;
        }

        if (level != Instance.ItemLevel)
        {
            ApplyItemLevel(level);
        }
    }

    private void ApplyItemLevel(int level)
    {
        Instance.SetItemLevel(level);
        RefreshAll();
    }

    /// <summary>由界面 TextChanged 事件调用（避免中文输入法组合串被 TwoWay 绑定打断）。</summary>
    public void SetSearchQuery(string? query)
    {
        SearchQuery = query ?? string.Empty;
        RebuildAffixOptions();
    }

    internal void OpenPicker(EquipmentAffixCategory category, int slotIndex)
    {
        if (category is EquipmentAffixCategory.Base)
        {
            if (slotIndex < 0 || slotIndex >= Instance.MaxBaseAffixCount)
            {
                return;
            }
        }
        else if (category.IsCraftable())
        {
            if (slotIndex < 0 || slotIndex >= EquipmentInstance.CraftedSlotCount)
            {
                return;
            }
        }
        else
        {
            return;
        }

        _pickCategory = category;
        _pickSlotIndex = slotIndex;
        _isStitchedLegendaryFilterActive = false;
        IsPickerOpen = true;
        OnPropertyChanged(nameof(PickerTitle));
        OnPropertyChanged(nameof(ShowLibraryFilters));
        OnPropertyChanged(nameof(ShowStitchedLegendaryFilter));
        RebuildAffixOptions();
    }

    private void OpenStitchDialog()
    {
        if (!IsVorax)
        {
            return;
        }

        _selectedStitchLegendary = null;
        _selectedStitchTierOption = null;
        StitchTierOptions.Clear();
        IsStitchTierDialogOpen = false;
        OnPropertyChanged(nameof(SelectedStitchLegendaryTitleText));
        IsStitchDialogOpen = true;
    }

    private void SelectStitchLegendary(EquipmentLegendaryOptionViewModel option)
    {
        _selectedStitchLegendary = option;
        StitchTierOptions.Clear();
        StitchTierOptions.Add(new EquipmentLegendaryTierOptionViewModel(
            option.Definition, LegendaryAffixTier.NormalTier, "普通档", "未侵蚀传奇词缀", SelectStitchTier));
        StitchTierOptions.Add(new EquipmentLegendaryTierOptionViewModel(
            option.Definition, LegendaryAffixTier.CorrodedTier, "侵蚀档", "侵蚀后的传奇词缀", SelectStitchTier));
        _selectedStitchTierOption = StitchTierOptions[0];
        StitchTierOptions[0].IsSelected = true;
        OnPropertyChanged(nameof(SelectedStitchLegendaryTitleText));
        OnPropertyChanged(nameof(SelectedStitchTierOption));
        ConfirmStitchTierCommand.RaiseCanExecuteChanged();
        IsStitchTierDialogOpen = true;
    }

    private void SelectStitchTier(EquipmentLegendaryTierOptionViewModel option) => SelectedStitchTierOption = option;

    private void ConfirmStitchTier()
    {
        if (_selectedStitchLegendary is null || _selectedStitchTierOption is null)
        {
            return;
        }

        Instance.SetStitchedLegendary(_selectedStitchLegendary.Definition, _selectedStitchTierOption.Tier);
        _isStitchedLegendaryFilterActive = false;
        IsStitchTierDialogOpen = false;
        IsStitchDialogOpen = false;
        RefreshAll();
    }

    private void ClearStitchedLegendary()
    {
        if (!Instance.SetStitchedLegendary(null))
        {
            return;
        }

        _isStitchedLegendaryFilterActive = false;
        RefreshAll();
    }

    private void ToggleStitchedLegendaryFilter()
    {
        if (!HasStitchedLegendary)
        {
            return;
        }

        _isStitchedLegendaryFilterActive = !_isStitchedLegendaryFilterActive;
        if (_isStitchedLegendaryFilterActive)
        {
            LibraryFilters[0].IsSelected = true;
            _selectedLibrary = null;
            foreach (EquipmentAffixLibraryFilterViewModel item in LibraryFilters)
            {
                item.IsSelected = ReferenceEquals(item, LibraryFilters[0]);
            }
        }

        OnPropertyChanged(nameof(IsStitchedLegendaryFilterActive));
        OnPropertyChanged(nameof(PickerTitle));
        RebuildAffixOptions();
    }

    private void ClosePicker()
    {
        IsPickerOpen = false;
        RefreshSlotRows();
    }

    private void SelectLibraryFilter(EquipmentAffixLibraryFilterViewModel filter)
    {
        _selectedLibrary = filter.Kind;
        _isStitchedLegendaryFilterActive = false;
        foreach (EquipmentAffixLibraryFilterViewModel item in LibraryFilters)
        {
            item.IsSelected = ReferenceEquals(item, filter);
        }

        OnPropertyChanged(nameof(IsStitchedLegendaryFilterActive));
        OnPropertyChanged(nameof(PickerTitle));
        RebuildAffixOptions();
    }

    private void RebuildAffixOptions()
    {
        FilteredAffixes.Clear();
        string[] keywords = _searchQuery
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        IEnumerable<EquipmentAffixDefinition> source;
        if (_isStitchedLegendaryFilterActive && _pickCategory.IsCraftable() && Instance.StitchedLegendary is { } stitched)
        {
            string tierLabel = Instance.StitchedLegendaryTier;
            source = stitched.Affixes.Select(a =>
                EquipmentAffixDefinition.ForStitchedLegendary(
                    a, a.FindTier(tierLabel) ?? a.T1, _pickCategory));
        }
        else
        {
            source = PoolForPick;
            if (_pickCategory.IsCraftable())
            {
                source = source.Where(a => a.HasAvailableTier(Instance.ItemLevel)
                    && (!a.IsPinnacle || Instance.IsPriceless));
            }

            if (_pickCategory.IsCraftable() && _selectedLibrary is { } library)
            {
                source = source.Where(a => a.Library == library);
            }
        }

        foreach (string keyword in keywords)
        {
            source = source.Where(a =>
                a.Template.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                || a.Tiers.Any(t => t.Text.Contains(keyword, StringComparison.OrdinalIgnoreCase)));
        }

        foreach (EquipmentAffixDefinition affix in source)
        {
            string? occupiedLabel = Instance.FindAffixOccupiedSlotLabel(affix, _pickCategory, _pickSlotIndex);
            FilteredAffixes.Add(new EquipmentAffixPickOptionViewModel(
                affix,
                Instance.ItemLevel,
                SelectAffixFromPicker,
                occupiedLabel));
        }

        OnPropertyChanged(nameof(PickerSummaryText));
        OnPropertyChanged(nameof(PickerEmptyHint));
        OnPropertyChanged(nameof(HasNoAffixMatch));
    }

    private void SelectAffixFromPicker(EquipmentAffixDefinition affix, EquipmentAffixTier tier, IReadOnlyList<double> rollValues)
    {
        if (Instance.IsAffixSelectedElsewhere(affix, _pickCategory, _pickSlotIndex)
            || (affix.IsPinnacle && !Instance.IsPriceless)
            || (_pickCategory == EquipmentAffixCategory.Base && _pickSlotIndex >= Instance.MaxBaseAffixCount))
        {
            RefreshAll();
            return;
        }

        bool ok;
        if (_isStitchedLegendaryFilterActive && _pickCategory.IsCraftable() && Instance.StitchedLegendary is { } stitched)
        {
            LegendaryAffixDefinition? legendaryAffix = stitched.FindAffixByModifierId(tier.ModifierId);
            ok = _pickCategory switch
            {
                EquipmentAffixCategory.Prefix => legendaryAffix is not null
                    && Instance.SetStitchedPrefix(_pickSlotIndex, legendaryAffix, tier.Tier, rollValues),
                EquipmentAffixCategory.Suffix => legendaryAffix is not null
                    && Instance.SetStitchedSuffix(_pickSlotIndex, legendaryAffix, tier.Tier, rollValues),
                _ => false,
            };
        }
        else
        {
            ok = _pickCategory switch
            {
                EquipmentAffixCategory.Base => Instance.SetBaseAffix(_pickSlotIndex, affix, rollValues),
                EquipmentAffixCategory.Prefix => Instance.SetPrefix(_pickSlotIndex, affix, tier.Tier, rollValues),
                EquipmentAffixCategory.Suffix => Instance.SetSuffix(_pickSlotIndex, affix, tier.Tier, rollValues),
                _ => false,
            };
        }

        if (ok)
        {
            ClosePicker();
        }

        RefreshAll();
    }

    internal void NotifySlotsEdited()
    {
        RefreshSlotRows();
        NotifyLimitStateChanged();
    }

    private void NotifyLimitStateChanged()
    {
        OnPropertyChanged(nameof(PinnacleCountText));
        OnPropertyChanged(nameof(AdvancedCountText));
        OnPropertyChanged(nameof(LimitSummaryText));
        OnPropertyChanged(nameof(IsPinnacleOverLimit));
        OnPropertyChanged(nameof(IsAdvancedOverLimit));
        OnPropertyChanged(nameof(CanSave));
        OnPropertyChanged(nameof(IsSaveBlocked));
        OnPropertyChanged(nameof(SaveBlockHintText));
        OnPropertyChanged(nameof(PickerSummaryText));
    }

    private void RefreshAll()
    {
        RefreshSlotRows();
        RebuildAffixOptions();
        OnPropertyChanged(nameof(TowerSequenceSummaryText));
        OnPropertyChanged(nameof(BlendingSummaryText));
    }

    private void RefreshSlotRows()
    {
        foreach (EquipmentAffixSlotEditorRowViewModel row in BaseAffixRows)
        {
            row.Refresh();
        }

        foreach (EquipmentAffixSlotEditorRowViewModel row in PrefixRows)
        {
            row.Refresh();
        }

        foreach (EquipmentAffixSlotEditorRowViewModel row in SuffixRows)
        {
            row.Refresh();
        }

        OnPropertyChanged(nameof(BaseAffixCountText));
        OnPropertyChanged(nameof(BaseAffixSectionHintText));
        OnPropertyChanged(nameof(PrefixCountText));
        OnPropertyChanged(nameof(SuffixCountText));
        OnPropertyChanged(nameof(RuleText));
        OnPropertyChanged(nameof(SelectedItemLevelOption));
        OnPropertyChanged(nameof(ItemLevelBadgeText));
        OnPropertyChanged(nameof(ItemLevelHintText));
        OnPropertyChanged(nameof(TitleText));
        OnPropertyChanged(nameof(BaseTagText));
        OnPropertyChanged(nameof(StitchedLegendaryText));
        OnPropertyChanged(nameof(HasStitchedLegendary));
        OnPropertyChanged(nameof(ShowStitchedLegendaryFilter));
        OnPropertyChanged(nameof(StitchedLegendaryFilterLabel));
        OnPropertyChanged(nameof(PickerTitle));
        OnPropertyChanged(nameof(PickerSummaryText));
        ClearStitchedLegendaryCommand.RaiseCanExecuteChanged();
        ToggleStitchedLegendaryFilterCommand.RaiseCanExecuteChanged();
        NotifyLimitStateChanged();
    }
}

/// <summary>装备词缀编辑窗口中的一个槽位（基础词条 0 ~ 1、前缀 / 后缀 0 ~ 2）。</summary>
public sealed class EquipmentAffixSlotEditorRowViewModel : ObservableObject
{
    private readonly EquipmentAffixEditorViewModel _owner;

    public EquipmentAffixSlotEditorRowViewModel(
        EquipmentAffixEditorViewModel owner,
        EquipmentAffixCategory category,
        int slotIndex)
    {
        _owner = owner;
        Category = category;
        SlotIndex = slotIndex;
        CategoryLabel = category switch
        {
            EquipmentAffixCategory.Base => "基础词条",
            EquipmentAffixCategory.Prefix => "前缀",
            EquipmentAffixCategory.Suffix => "后缀",
            _ => category.DisplayName(),
        };
        SlotLabel = $"{CategoryLabel} {slotIndex + 1}";
        PickCommand = new RelayCommand(_ => _owner.OpenPicker(category, slotIndex), _ => CanPick);
        ClearCommand = new RelayCommand(() =>
        {
            bool ok = category switch
            {
                EquipmentAffixCategory.Base => _owner.Instance.ClearBaseAffix(slotIndex),
                EquipmentAffixCategory.Prefix => _owner.Instance.ClearPrefix(slotIndex),
                EquipmentAffixCategory.Suffix => _owner.Instance.ClearSuffix(slotIndex),
                _ => false,
            };
            if (ok)
            {
                _owner.NotifySlotsEdited();
            }
        });
    }

    public EquipmentAffixCategory Category { get; }

    public int SlotIndex { get; }

    public string CategoryLabel { get; }

    public string SlotLabel { get; }

    public EquipmentAffixChoice? Choice => Category switch
    {
        EquipmentAffixCategory.Base => _owner.Instance.BaseAffixes[SlotIndex],
        EquipmentAffixCategory.Prefix => _owner.Instance.Prefixes[SlotIndex],
        EquipmentAffixCategory.Suffix => _owner.Instance.Suffixes[SlotIndex],
        _ => null,
    };

    public bool HasAffix => Choice is not null;

    public bool IsEmpty => !HasAffix;

    public bool IsCrafted => Category.IsCraftable();

    /// <summary>非珍品装备的基础词条槽位全部锁定（物品等级达到 100 珍品才开放 2 条）。</summary>
    public bool IsSlotLocked => Category == EquipmentAffixCategory.Base && SlotIndex >= _owner.Instance.MaxBaseAffixCount;

    public bool CanPick => !IsSlotLocked;

    public string LockedHintText => $"未解锁：物品等级达到 {EquipmentInstance.PricelessItemLevel}（珍品）才可放置 {EquipmentInstance.BaseAffixSlotCount} 条基础词条";

    /// <summary>当前已选档位徽标（只读展示，T 阶与 roll 值只在添加 / 更换词缀时指定，槽位卡不再调整）。</summary>
    public string CurrentTierBadgeText => IsCrafted && Choice is { } c ? c.TierLabel : string.Empty;

    public bool ShowCurrentTierBadge => CurrentTierBadgeText.Length > 0;

    public string AffixText => IsSlotLocked
        ? LockedHintText
        : Choice?.DisplayText.Replace('\n', ' ') ?? $"空槽位（点击右侧按钮从{CategoryLabel}池添加）";

    public string AffixToolTip => Choice is { } choice
        ? $"{CategoryLabel} · {(choice.Affix.IsStitchedLegendary ? $"缝合传奇 {choice.TierLabel}" : choice.Affix.Library?.DisplayName() ?? "基础词条池")}\n{choice.DisplayText}\n原始区间：{choice.Tier.Text}\n词缀模板：{choice.Affix.Template}"
        : $"{SlotLabel}：尚未添加";

    public string PickButtonText => IsSlotLocked ? "未解锁" : HasAffix ? "更换" : $"+ 添加{CategoryLabel}";

    public string LibraryTagText => Choice is { } choice
        ? choice.Affix.IsStitchedLegendary ? "缝合传奇" : choice.Affix.Library?.DisplayName() ?? string.Empty
        : string.Empty;

    public bool HasLibraryTag => Choice is not null && (Choice.Affix.HasLibrary || Choice.Affix.IsStitchedLegendary);

    public ICommand PickCommand { get; }

    public ICommand ClearCommand { get; }

    public void Refresh()
    {
        OnPropertyChanged(nameof(Choice));
        OnPropertyChanged(nameof(HasAffix));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(IsSlotLocked));
        OnPropertyChanged(nameof(CanPick));
        OnPropertyChanged(nameof(LockedHintText));
        OnPropertyChanged(nameof(CurrentTierBadgeText));
        OnPropertyChanged(nameof(ShowCurrentTierBadge));
        OnPropertyChanged(nameof(AffixText));
        OnPropertyChanged(nameof(AffixToolTip));
        OnPropertyChanged(nameof(PickButtonText));
        OnPropertyChanged(nameof(LibraryTagText));
        OnPropertyChanged(nameof(HasLibraryTag));
    }
}

/// <summary>T 阶下拉框选项：下拉中直接展示该 T 阶的数值文本（含 T 阶标签、需求等级与效果文本）。</summary>
public sealed class EquipmentAffixTierOptionViewModel
{
    public EquipmentAffixTierOptionViewModel(EquipmentAffixTier tier)
    {
        Tier = tier;
        string levelPart = tier.Level > 0 ? $" · Lv.{tier.Level}" : string.Empty;
        string text = tier.Text.Replace('\n', ' ').Trim();
        DisplayText = $"{tier.TierLabel}{levelPart} · {text}";
        string rangeSummary = tier.Ranges.Count > 0
            ? string.Join(" / ", tier.Ranges.Select(r => r.ToString()))
            : "纯文本词条（无数值区间）";
        ToolTipText = $"{DisplayText}\n数值区间：{rangeSummary}（权重 Wt: {tier.Weight}）";
    }

    public EquipmentAffixTier Tier { get; }

    public string DisplayText { get; }

    public string ToolTipText { get; }
}

/// <summary>
/// 词缀选择列表中的一条可选词缀（收敛成一行）：只列当前物品等级可选 T 阶，下拉中展示各 T 阶数值；
/// 选定 T 阶后右侧可选该档各波动区间的 roll 值（默认满值），点「选择」按所选 T 阶与 roll 值入槽。
/// 默认优先 T1，未达 T1 时取当前最高可用档。
/// </summary>
public sealed class EquipmentAffixPickOptionViewModel : ObservableObject
{
    private readonly Action<EquipmentAffixDefinition, EquipmentAffixTier, IReadOnlyList<double>> _onSelect;
    private EquipmentAffixTierOptionViewModel? _selectedTierOption;
    private IReadOnlyList<EquipmentAffixRollFieldViewModel> _rollFields = Array.Empty<EquipmentAffixRollFieldViewModel>();

    public EquipmentAffixPickOptionViewModel(
        EquipmentAffixDefinition affix,
        int itemLevel,
        Action<EquipmentAffixDefinition, EquipmentAffixTier, IReadOnlyList<double>> onSelect,
        string? occupiedSlotLabel = null)
    {
        Affix = affix;
        ItemLevel = itemLevel;
        OccupiedSlotLabel = occupiedSlotLabel;
        _onSelect = onSelect;
        DefaultTier = affix.DefaultTierForItemLevel(itemLevel) ?? affix.BestTier;
        TierOptions = affix.AvailableTiers(itemLevel)
            .Select(t => new EquipmentAffixTierOptionViewModel(t))
            .ToList();
        _selectedTierOption = TierOptions.FirstOrDefault(o => string.Equals(o.Tier.Tier, DefaultTier.Tier, StringComparison.Ordinal))
            ?? TierOptions.FirstOrDefault();

        RollFields = BuildRollFields(SelectedTier);
        SelectCommand = new RelayCommand(
            _ => { if (CanPick) _onSelect(affix, SelectedTier, CurrentRollValues()); },
            _ => CanPick);
    }

    /// <summary>当前选定 T 阶下各波动数值区间的 roll 值下拉项（必须选择）。</summary>
    public IReadOnlyList<EquipmentAffixRollFieldViewModel> RollFields
    {
        get => _rollFields;
        private set
        {
            if (SetProperty(ref _rollFields, value))
            {
                OnPropertyChanged(nameof(HasRollFields));
            }
        }
    }

    public bool HasRollFields => RollFields.Count > 0;

    public string RollSectionTitle => RollFields.Count > 1 ? $"roll 值（{RollFields.Count} 项，必须选择）" : "roll 值（必须选择）";

    public bool HasAllRollValuesSelected => RollFields.All(f => f.SelectedOption is not null);

    public EquipmentAffixDefinition Affix { get; }

    public int ItemLevel { get; }

    /// <summary>该词缀已被占用的其他槽位名称（如「前缀 1」）；未被占用为 <c>null</c>。</summary>
    public string? OccupiedSlotLabel { get; }

    /// <summary>已被其他槽位选用：同一装备不能选择两条相同词缀，卡片不可重复选入。</summary>
    public bool IsDuplicateBlocked => OccupiedSlotLabel is not null;

    /// <summary>T 阶与 roll 选择控件是否可操作（仅受重复占用限制；roll 必须全部选定后才能点选择）。</summary>
    public bool IsEditable => !IsDuplicateBlocked;

    public bool CanPick => !IsDuplicateBlocked && HasAllRollValuesSelected;

    public string OccupiedBadgeText => OccupiedSlotLabel is null ? string.Empty : $"已选于{OccupiedSlotLabel}";

    public EquipmentAffixTier DefaultTier { get; }

    public IReadOnlyList<EquipmentAffixTierOptionViewModel> TierOptions { get; }

    public bool ShowTierSelector => Affix.Category.IsCraftable() && !Affix.IsStitchedLegendary;

    /// <summary>当前在选词缀卡上选定的 T 阶档位选项（单行下拉框双向绑定）。</summary>
    public EquipmentAffixTierOptionViewModel? SelectedTierOption
    {
        get => _selectedTierOption;
        set
        {
            if (!SetProperty(ref _selectedTierOption, value) || value is null)
            {
                return;
            }

            RollFields = BuildRollFields(SelectedTier);
            OnPropertyChanged(nameof(RollSectionTitle));
            OnPropertyChanged(nameof(HasAllRollValuesSelected));
            OnPropertyChanged(nameof(CanPick));
            SelectCommand.RaiseCanExecuteChanged();
            NotifySelectedTierChanged();
        }
    }

    public EquipmentAffixTier SelectedTier => _selectedTierOption?.Tier ?? DefaultTier;

    public string SelectedTierBadgeText => SelectedTier.TierLabel;

    public string SelectedTierText => HasAllRollValuesSelected
        ? SelectedTier.TextForValues(CurrentRollValues())
        : "请选择全部 roll 值";

    public string SelectedTierMetaText
    {
        get
        {
            if (Affix.IsStitchedLegendary)
            {
                return $"缝合传奇固定档位 · {SelectedTier.TierLabel}";
            }

            if (!Affix.Category.IsCraftable())
            {
                return $"基础词条档位 · {SelectedTier.TierLabel}";
            }

            string tag = string.Equals(SelectedTier.Tier, DefaultTier.Tier, StringComparison.Ordinal) ? "当前选中（默认档）" : "当前选中档位";
            return $"{tag} · 需求等级 Lv.{SelectedTier.Level}（物品等级 {ItemLevel}）";
        }
    }

    public string SelectButtonText => "选择";

    public string TemplateLineText => $"模板：{Affix.Template.Replace(" / ", "；")}";

    /// <summary>基础词条池不显示 T 阶下拉，直接显示固定档位数值文本。</summary>
    public bool ShowFixedTierText => !ShowTierSelector;

    public string LibraryName => Affix.IsStitchedLegendary
        ? "缝合传奇"
        : Affix.Library?.DisplayName() ?? (Affix.Category == EquipmentAffixCategory.Base ? "基础词条" : Affix.CategoryName);

    public bool HasLibrary => Affix.HasLibrary || Affix.IsStitchedLegendary;

    public string MetaText => Affix.IsStitchedLegendary
        ? $"缝合传奇固定档位 · {Affix.BestTier.TierLabel} · 右侧可调 roll 值"
        : Affix.Category.IsCraftable()
            ? $"{TierOptions.Count}/{Affix.TierCount} 个 T 阶当前可选 · 下拉选 T 阶后右侧调 roll 值"
            : $"基础词条 · {Affix.BestTier.TierLabel}";

    public string SelectButtonToolTip => IsDuplicateBlocked
        ? $"该词缀已在{OccupiedSlotLabel}选用，同一装备不能选择两条相同词缀；如需调整请先清空原槽位"
        : !HasAllRollValuesSelected
            ? "必须为所有波动区间选定 roll 值后才能选择该词缀"
            : Affix.Category.IsCraftable()
                ? $"按当前选定的 {SelectedTier.TierLabel} 档位加入该词缀；注意至臻 / 进阶各最多 2 条，且不可重复选同一词缀"
                : "加入该基础词条槽位（最多 2 条，且不可与已有词缀重复）";

    public RelayCommand SelectCommand { get; }

    private void NotifySelectedTierChanged()
    {
        OnPropertyChanged(nameof(SelectedTier));
        OnPropertyChanged(nameof(SelectedTierBadgeText));
        OnPropertyChanged(nameof(SelectedTierText));
        OnPropertyChanged(nameof(SelectedTierMetaText));
        OnPropertyChanged(nameof(SelectButtonText));
        OnPropertyChanged(nameof(SelectButtonToolTip));
        OnPropertyChanged(nameof(CanPick));
        SelectCommand.RaiseCanExecuteChanged();
    }

    private IReadOnlyList<EquipmentAffixRollFieldViewModel> BuildRollFields(EquipmentAffixTier tier)
    {
        var fields = new List<EquipmentAffixRollFieldViewModel>();
        for (int i = 0; i < tier.Ranges.Count; i++)
        {
            EquipmentAffixRange range = tier.Ranges[i];
            if (range.HasRange)
            {
                fields.Add(new EquipmentAffixRollFieldViewModel(range, i, OnRollValueChanged));
            }
        }

        return fields;
    }

    private void OnRollValueChanged(int rangeIndex, double value)
    {
        // 刷新预览文本为当前所选 T 阶 + 当前 roll 值的实际效果，并更新是否已选完全部 roll
        OnPropertyChanged(nameof(SelectedTierText));
        OnPropertyChanged(nameof(HasAllRollValuesSelected));
        OnPropertyChanged(nameof(CanPick));
        OnPropertyChanged(nameof(SelectButtonToolTip));
        SelectCommand.RaiseCanExecuteChanged();
    }

    private double[] CurrentRollValues()
    {
        var values = SelectedTier.Ranges.Select(r => r.Max).ToArray();
        foreach (EquipmentAffixRollFieldViewModel field in RollFields)
        {
            if (field.RangeIndex < values.Length && field.SelectedOption is not null)
            {
                values[field.RangeIndex] = field.SelectedValue;
            }
        }

        return values;
    }
}

/// <summary>词缀数值区间的一个可选 roll 值下拉选项。</summary>
public sealed class EquipmentAffixRollOptionViewModel
{
    public EquipmentAffixRollOptionViewModel(double value, string label)
    {
        Value = value;
        Label = label;
    }

    public double Value { get; }

    public string Label { get; }
}

/// <summary>词缀选中档位中一个波动数值区间的 roll 值选择项（一条词缀有多个区间时会有多个该选择项）。</summary>
public sealed class EquipmentAffixRollFieldViewModel : ObservableObject
{
    private readonly Action<int, double> _onRollChanged;
    private EquipmentAffixRollOptionViewModel? _selectedOption;

    public EquipmentAffixRollFieldViewModel(EquipmentAffixRange range, int rangeIndex, Action<int, double> onRollChanged, double? initialValue = null)
    {
        Range = range;
        RangeIndex = rangeIndex;
        _onRollChanged = onRollChanged;
        Options = range.RollValues()
            .Select(v => new EquipmentAffixRollOptionViewModel(v, EquipmentAffixRange.FormatNumber(v)))
            .ToList();
        LabelText = range.ToString();
        ToolTipText = $"数值区间 {EquipmentAffixRange.FormatNumber(range.Min)} ~ {EquipmentAffixRange.FormatNumber(range.Max)}"
            + (range.Percent ? "%" : string.Empty) + " 的 roll 值（必须选择具体数值）";
        _selectedOption = initialValue is { } init
            ? Options.FirstOrDefault(o => Math.Abs(o.Value - init) < 1e-6)
            : null;
    }

    public EquipmentAffixRollFieldViewModel(EquipmentAffixRange range, int rangeIndex, double initialValue, Action<int, double> onRollChanged)
        : this(range, rangeIndex, onRollChanged, initialValue)
    {
    }

    public EquipmentAffixRange Range { get; }

    public int RangeIndex { get; }

    public IReadOnlyList<EquipmentAffixRollOptionViewModel> Options { get; }

    /// <summary>区间标签（如 <c>61-63</c>、<c>71-74%</c>），便于多区间词缀区分调的是哪一项数值。</summary>
    public string LabelText { get; }

    public string ToolTipText { get; }

    public double SelectedValue => _selectedOption?.Value ?? double.NaN;

    public EquipmentAffixRollOptionViewModel? SelectedOption
    {
        get => _selectedOption;
        set
        {
            if (!SetProperty(ref _selectedOption, value))
            {
                return;
            }

            if (value is not null)
            {
                _onRollChanged(RangeIndex, value.Value);
            }
        }
    }
}

/// <summary>词缀库筛选胶囊（全部 / 初阶 / 进阶 / 至臻）。</summary>
/// <summary>腰带调香词缀选项。</summary>
public sealed class EquipmentBlendingRitualOptionViewModel
{
    private readonly Action<BlendingRitualAffixDefinition> _onSelect;

    public EquipmentBlendingRitualOptionViewModel(BlendingRitualAffixDefinition definition, Action<BlendingRitualAffixDefinition> onSelect)
    {
        Definition = definition;
        _onSelect = onSelect;
        SelectCommand = new RelayCommand(() => _onSelect(Definition));
    }

    public BlendingRitualAffixDefinition Definition { get; }
    public string Type => Definition.Type;
    public string Text => Definition.Text.Replace('\n', ' ');
    public string Summary => $"{Definition.Type} · {Definition.ModifierId}";
    public ICommand SelectCommand { get; }
}

/// <summary>高塔序列词缀选项（按武器类型过滤后的可选序列词条）。</summary>
public sealed class EquipmentTowerSequenceOptionViewModel
{
    private readonly Action<TowerSequenceAffixDefinition> _onSelect;

    public EquipmentTowerSequenceOptionViewModel(TowerSequenceAffixDefinition definition, Action<TowerSequenceAffixDefinition> onSelect)
    {
        Definition = definition;
        _onSelect = onSelect;
        SelectCommand = new RelayCommand(() => _onSelect(Definition));
    }

    public TowerSequenceAffixDefinition Definition { get; }

    public string KindText => Definition.Kind.DisplayName();

    public string SequenceName => Definition.SequenceName;

    public string Text => Definition.Text.Replace('\n', ' ');

    public string Summary => $"{Definition.SequenceName} · {Definition.Kind.DisplayName()} · {Definition.Sources.Count} 种武器可用";

    public ICommand SelectCommand { get; }
}

public sealed class EquipmentAffixLibraryFilterViewModel : ObservableObject
{
    private readonly Action<EquipmentAffixLibraryFilterViewModel> _onSelect;
    private bool _isSelected;

    public EquipmentAffixLibraryFilterViewModel(string label, EquipmentAffixLibraryKind? kind, Action<EquipmentAffixLibraryFilterViewModel> onSelect)
    {
        Label = label;
        Kind = kind;
        _onSelect = onSelect;
        SelectCommand = new RelayCommand(() => _onSelect(this));
    }

    public string Label { get; }

    public EquipmentAffixLibraryKind? Kind { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public ICommand SelectCommand { get; }
}
