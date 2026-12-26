using System.Collections.ObjectModel;
using System.Windows.Input;
using TorchlightBuild.Core.Equipment;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 装备词缀编辑窗口（基础词缀 1 条 + 3 前缀 + 3 后缀）：
/// 词缀候选来自该装备类型的词缀库 <see cref="EquipmentAffixSet"/>；窗口内分「槽位编辑」与「词缀选择」两个视图。
/// </summary>
public sealed class EquipmentAffixEditorViewModel : ObservableObject
{
    private readonly Action _onChanged;
    private bool _isPickerOpen;
    private EquipmentAffixCategory _pickCategory = EquipmentAffixCategory.Prefix;
    private int _pickSlotIndex;
    private EquipmentAffixLibraryKind? _selectedLibrary;
    private string _searchQuery = string.Empty;
    private string _itemLevelText;

    public EquipmentAffixEditorViewModel(EquipmentInstance instance, Action close, Action onChanged)
    {
        Instance = instance ?? throw new ArgumentNullException(nameof(instance));
        _itemLevelText = instance.ItemLevel.ToString();
        _onChanged = onChanged ?? throw new ArgumentNullException(nameof(onChanged));
        AffixSet = instance.AffixSet ?? EquipmentAffixDatabase.Default.Find(instance.Definition.Id)
            ?? throw new InvalidOperationException($"找不到装备 {instance.Definition.Name} 的词缀库。");

        CloseCommand = new RelayCommand(() => close());
        BackToSlotsCommand = new RelayCommand(ClosePicker);
        PickBaseCommand = new RelayCommand(() => OpenPicker(EquipmentAffixCategory.Base, -1));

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

        FilteredAffixes = new ObservableCollection<EquipmentAffixPickOptionViewModel>();
        RefreshAll();
    }

    public EquipmentInstance Instance { get; }

    public EquipmentAffixSet AffixSet { get; }

    public ICommand CloseCommand { get; }

    public ICommand BackToSlotsCommand { get; }

    public ICommand PickBaseCommand { get; }

    public ObservableCollection<EquipmentAffixSlotEditorRowViewModel> PrefixRows { get; }

    public ObservableCollection<EquipmentAffixSlotEditorRowViewModel> SuffixRows { get; }

    public ObservableCollection<EquipmentAffixLibraryFilterViewModel> LibraryFilters { get; }

    public ObservableCollection<EquipmentAffixPickOptionViewModel> FilteredAffixes { get; }

    public string TitleText => $"{Instance.Definition.Name} · 编辑词缀";

    public string CategoryText => Instance.Definition.CategoryName;

    public string InstanceTag => $"#{Instance.InstanceId.TrimStart('e')}";

    public string RuleText => $"结构：基础词缀 1 条 + 3 前缀 + 3 后缀 · 物品等级 {Instance.ItemLevel} 决定可选 T 阶（Lv ≤ {Instance.ItemLevel}）· 默认 T1，未达 T1 时取当前最高可用档";

    public string ItemLevelText
    {
        get => _itemLevelText;
        private set => SetProperty(ref _itemLevelText, value);
    }

    public string ItemLevelBadgeText => $"物品等级 {Instance.ItemLevel}";

    public string BaseAffixText => Instance.BaseAffix is { } choice
        ? $"{choice.Text.Replace('\n', ' ')}"
        : "未选择基础词缀";

    public string BaseAffixTierLabel => Instance.BaseAffix?.TierLabel ?? string.Empty;

    public string PrefixCountText => $"{Instance.PrefixCount} / {EquipmentInstance.CraftedSlotCount}";

    public string SuffixCountText => $"{Instance.SuffixCount} / {EquipmentInstance.CraftedSlotCount}";

    public bool IsPickerOpen
    {
        get => _isPickerOpen;
        private set
        {
            if (SetProperty(ref _isPickerOpen, value))
            {
                OnPropertyChanged(nameof(ShowSlotsPanel));
                OnPropertyChanged(nameof(IsPickerOpen));
            }
        }
    }

    public bool ShowSlotsPanel => !IsPickerOpen;

    public string PickerTitle => $"选择{_pickCategory.DisplayName()}（{Instance.Definition.Name}词缀库）";

    public bool ShowLibraryFilters => _pickCategory.IsCraftable();

    public string SearchQuery
    {
        get => _searchQuery;
        private set => SetProperty(ref _searchQuery, value);
    }

    public string PickerSummaryText => $"匹配 {FilteredAffixes.Count} 条（{_pickCategory.DisplayName()}词缀池共 {_poolForPick.Count()} 条）"
        + (_pickCategory.IsCraftable() ? $" · 物品等级 {Instance.ItemLevel} 可出现的词缀 · 默认 T1（未达 T1 取当前最高可用档）" : string.Empty);

    public bool HasNoAffixMatch => FilteredAffixes.Count == 0;

    public string PickerEmptyHint => $"没有匹配「{_searchQuery}」的{_pickCategory.DisplayName()}词缀。";

    private IEnumerable<EquipmentAffixDefinition> _poolForPick => AffixSet.ByCategory(_pickCategory);

    /// <summary>由物品等级输入框 TextChanged 调用：合法 1 ~ 100 实时生效并刷新可选 T 阶，不打断输入过程。</summary>
    public void SetItemLevelInput(string? text)
    {
        string raw = text ?? string.Empty;
        if (string.Equals(_itemLevelText, raw, StringComparison.Ordinal))
        {
            return;
        }

        _itemLevelText = raw;
        if (int.TryParse(raw.Trim(), out int level)
            && level >= EquipmentInstance.MinItemLevel
            && level <= EquipmentInstance.MaxItemLevel
            && level != Instance.ItemLevel)
        {
            ApplyItemLevel(level);
        }
    }

    /// <summary>物品等级输入框失焦时回写规范后的整数文本。</summary>
    public string CommitItemLevelText()
    {
        if (int.TryParse(_itemLevelText.Trim(), out int level))
        {
            level = Math.Clamp(level, EquipmentInstance.MinItemLevel, EquipmentInstance.MaxItemLevel);
            if (level != Instance.ItemLevel)
            {
                ApplyItemLevel(level);
            }
        }

        _itemLevelText = Instance.ItemLevel.ToString();
        OnPropertyChanged(nameof(ItemLevelText));
        return ItemLevelText;
    }

    private void ApplyItemLevel(int level)
    {
        Instance.SetItemLevel(level);
        OnPropertyChanged(nameof(ItemLevelBadgeText));
        OnPropertyChanged(nameof(RuleText));
        _onChanged();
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
        if (category is not (EquipmentAffixCategory.Prefix or EquipmentAffixCategory.Suffix or EquipmentAffixCategory.Base))
        {
            return;
        }

        if (category.IsCraftable() && (slotIndex < 0 || slotIndex >= EquipmentInstance.CraftedSlotCount))
        {
            return;
        }

        _pickCategory = category;
        _pickSlotIndex = slotIndex;
        IsPickerOpen = true;
        OnPropertyChanged(nameof(PickerTitle));
        OnPropertyChanged(nameof(ShowLibraryFilters));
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
        foreach (EquipmentAffixLibraryFilterViewModel item in LibraryFilters)
        {
            item.IsSelected = ReferenceEquals(item, filter);
        }

        RebuildAffixOptions();
    }

    private void RebuildAffixOptions()
    {
        FilteredAffixes.Clear();
        string[] keywords = _searchQuery
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        IEnumerable<EquipmentAffixDefinition> source = _poolForPick;
        if (_pickCategory.IsCraftable())
        {
            source = source.Where(a => a.HasAvailableTier(Instance.ItemLevel));
        }

        if (_selectedLibrary is { } library)
        {
            source = source.Where(a => a.Library == library);
        }

        foreach (string keyword in keywords)
        {
            source = source.Where(a =>
                a.Template.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                || a.Tiers.Any(t => t.Text.Contains(keyword, StringComparison.OrdinalIgnoreCase)));
        }

        foreach (EquipmentAffixDefinition affix in source)
        {
            FilteredAffixes.Add(new EquipmentAffixPickOptionViewModel(affix, Instance.ItemLevel, SelectAffixFromPicker));
        }

        OnPropertyChanged(nameof(PickerSummaryText));
        OnPropertyChanged(nameof(HasNoAffixMatch));
    }

    private void SelectAffixFromPicker(EquipmentAffixDefinition affix)
    {
        bool ok = _pickCategory switch
        {
            EquipmentAffixCategory.Base => Instance.SetBaseAffix(affix),
            EquipmentAffixCategory.Prefix => Instance.SetPrefix(_pickSlotIndex, affix),
            EquipmentAffixCategory.Suffix => Instance.SetSuffix(_pickSlotIndex, affix),
            _ => false,
        };

        if (ok)
        {
            _onChanged();
        }

        ClosePicker();
        RefreshAll();
    }

    internal void NotifySlotsEdited()
    {
        _onChanged();
        RefreshSlotRows();
    }

    private void RefreshAll()
    {
        RefreshSlotRows();
        RebuildAffixOptions();
    }

    private void RefreshSlotRows()
    {
        foreach (EquipmentAffixSlotEditorRowViewModel row in PrefixRows)
        {
            row.Refresh();
        }

        foreach (EquipmentAffixSlotEditorRowViewModel row in SuffixRows)
        {
            row.Refresh();
        }

        OnPropertyChanged(nameof(BaseAffixText));
        OnPropertyChanged(nameof(BaseAffixTierLabel));
        OnPropertyChanged(nameof(PrefixCountText));
        OnPropertyChanged(nameof(SuffixCountText));
        OnPropertyChanged(nameof(RuleText));
        OnPropertyChanged(nameof(ItemLevelBadgeText));
    }
}

/// <summary>装备词缀编辑窗口中的一个前缀 / 后缀槽位（0 ~ 2 号槽）。</summary>
public sealed class EquipmentAffixSlotEditorRowViewModel : ObservableObject
{
    private readonly EquipmentAffixEditorViewModel _owner;
    private IReadOnlyList<EquipmentAffixTierOptionViewModel> _tierOptions = Array.Empty<EquipmentAffixTierOptionViewModel>();
    private EquipmentAffixTierOptionViewModel? _selectedTierOption;
    private bool _isRefreshing;

    public EquipmentAffixSlotEditorRowViewModel(
        EquipmentAffixEditorViewModel owner,
        EquipmentAffixCategory category,
        int slotIndex)
    {
        _owner = owner;
        Category = category;
        SlotIndex = slotIndex;
        SlotLabel = $"{category.DisplayName()} {slotIndex + 1}";
        PickCommand = new RelayCommand(() => _owner.OpenPicker(category, slotIndex));
        ClearCommand = new RelayCommand(() =>
        {
            if (category == EquipmentAffixCategory.Prefix)
            {
                _owner.Instance.ClearPrefix(slotIndex);
            }
            else
            {
                _owner.Instance.ClearSuffix(slotIndex);
            }

            _owner.NotifySlotsEdited();
        });
    }

    public EquipmentAffixCategory Category { get; }

    public int SlotIndex { get; }

    public string SlotLabel { get; }

    public EquipmentAffixChoice? Choice => Category == EquipmentAffixCategory.Prefix
        ? _owner.Instance.Prefixes[SlotIndex]
        : _owner.Instance.Suffixes[SlotIndex];

    public bool HasAffix => Choice is not null;

    public bool IsEmpty => !HasAffix;

    public string AffixText => Choice?.Text.Replace('\n', ' ') ?? "空槽位（点击右侧按钮从词缀库添加）";

    public string AffixToolTip => Choice is { } choice
        ? $"{choice.Affix.CategoryName} · {choice.Affix.Library?.DisplayName()}\n{choice.Tier.Text}\n词缀模板：{choice.Affix.Template}"
        : $"{SlotLabel}：尚未添加词缀";

    public string PickButtonText => HasAffix ? "更换" : $"+ 添加{Category.DisplayName()}";

    public ICommand PickCommand { get; }

    public ICommand ClearCommand { get; }

    public IReadOnlyList<EquipmentAffixTierOptionViewModel> TierOptions
    {
        get => _tierOptions;
        private set => SetProperty(ref _tierOptions, value);
    }

    public EquipmentAffixTierOptionViewModel? SelectedTierOption
    {
        get => _selectedTierOption;
        set
        {
            if (!SetProperty(ref _selectedTierOption, value) || _isRefreshing || value is null || Choice is null)
            {
                return;
            }

            bool ok = Category == EquipmentAffixCategory.Prefix
                ? _owner.Instance.SetPrefixTier(SlotIndex, value.Tier)
                : _owner.Instance.SetSuffixTier(SlotIndex, value.Tier);
            if (ok)
            {
                _owner.NotifySlotsEdited();
                OnPropertyChanged(nameof(AffixText));
                OnPropertyChanged(nameof(AffixToolTip));
            }
        }
    }

    public void Refresh()
    {
        _isRefreshing = true;
        try
        {
            EquipmentAffixChoice? choice = Choice;
            if (choice is null)
            {
                TierOptions = Array.Empty<EquipmentAffixTierOptionViewModel>();
                SelectedTierOption = null;
            }
            else
            {
                var options = choice.Affix.Tiers
                    .Where(t => choice.Affix.IsTierAvailable(t, _owner.Instance.ItemLevel))
                    .Select(t => new EquipmentAffixTierOptionViewModel(t))
                    .ToList();
                TierOptions = options;
                SelectedTierOption = options.FirstOrDefault(o => ReferenceEquals(o.Tier, choice.Tier))
                    ?? options.FirstOrDefault(o => o.Tier.Tier == choice.Tier.Tier);
            }
        }
        finally
        {
            _isRefreshing = false;
        }

        OnPropertyChanged(nameof(Choice));
        OnPropertyChanged(nameof(HasAffix));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(AffixText));
        OnPropertyChanged(nameof(AffixToolTip));
        OnPropertyChanged(nameof(PickButtonText));
    }
}

/// <summary>T 阶下拉框选项。</summary>
public sealed class EquipmentAffixTierOptionViewModel
{
    public EquipmentAffixTierOptionViewModel(EquipmentAffixTier tier)
    {
        Tier = tier;
        DisplayText = tier.Level > 0 ? $"{tier.TierLabel} · Lv.{tier.Level}" : tier.TierLabel;
    }

    public EquipmentAffixTier Tier { get; }

    public string DisplayText { get; }
}

/// <summary>词缀选择列表中的一条可选词缀：只列当前物品等级可选 T 阶；默认优先 T1，未达 T1 时取当前最高可用档。</summary>
public sealed class EquipmentAffixPickOptionViewModel
{
    public EquipmentAffixPickOptionViewModel(
        EquipmentAffixDefinition affix,
        int itemLevel,
        Action<EquipmentAffixDefinition> onSelect)
    {
        Affix = affix;
        ItemLevel = itemLevel;
        DefaultTier = affix.DefaultTierForItemLevel(itemLevel) ?? affix.BestTier;
        TierLines = affix.AvailableTiers(itemLevel)
            .Select(t => new EquipmentAffixTierLineViewModel(t, string.Equals(t.Tier, DefaultTier.Tier, StringComparison.Ordinal)))
            .ToList();
        SelectCommand = new RelayCommand(() => onSelect(affix));
    }

    public EquipmentAffixPickOptionViewModel(EquipmentAffixDefinition affix, Action<EquipmentAffixDefinition> onSelect)
        : this(affix, EquipmentInstance.DefaultItemLevel, onSelect)
    {
    }

    public EquipmentAffixDefinition Affix { get; }

    public int ItemLevel { get; }

    public EquipmentAffixTier DefaultTier { get; }

    public string DefaultTierBadgeText => DefaultTier.TierLabel;

    public string DefaultTierText => DefaultTier.Text;

    public string DefaultTierMetaText
    {
        get
        {
            if (!Affix.Category.IsCraftable())
            {
                return $"基础词缀自带档位 · {DefaultTier.TierLabel}";
            }

            return DefaultTier.Tier == "1"
                ? $"默认使用 T1 · 需求等级 Lv.{DefaultTier.Level}（物品等级 {ItemLevel} 已满足）"
                : $"物品等级 {ItemLevel} 未解锁 T1，默认使用当前最高可出档（需求 Lv.{DefaultTier.Level}）";
        }
    }

    public string DefaultCaptionText => $"默认 {DefaultTier.TierLabel}";

    public string TemplateLineText => $"模板：{Affix.Template.Replace(" / ", "；")}";

    public IReadOnlyList<EquipmentAffixTierLineViewModel> TierLines { get; }

    public string LibraryName => Affix.Library?.DisplayName() ?? Affix.CategoryName;

    public bool HasLibrary => Affix.HasLibrary;

    public string MetaText => Affix.Category.IsCraftable()
        ? $"{TierLines.Count}/{Affix.TierCount} 个 T 阶当前可选 · 点「选择」默认 {DefaultTier.TierLabel}"
        : Affix.BestTier.TierLabel;

    public string SelectButtonToolTip => Affix.Category.IsCraftable()
        ? $"加入该词缀，按物品等级 {ItemLevel} 默认使用 {DefaultTier.TierLabel}；槽位 T 阶下拉框也只列出当前已解锁档位"
        : "加入该基础词缀";

    public ICommand SelectCommand { get; }
}

/// <summary>词缀选择卡片中某一 T 阶的数值行（展示档位、需求等级与完整词缀数值文本）。</summary>
public sealed class EquipmentAffixTierLineViewModel
{
    public EquipmentAffixTierLineViewModel(EquipmentAffixTier tier, bool isDefault)
    {
        Tier = tier;
        IsDefault = isDefault;
        TierLabel = tier.TierLabel;
        LevelText = tier.Level > 0 ? $"Lv.{tier.Level}" : string.Empty;
        Text = tier.Text;
        RangeSummary = tier.Ranges.Count > 0
            ? string.Join(" / ", tier.Ranges.Select(r => r.ToString()))
            : "纯文本词条（无数值区间）";
    }

    public EquipmentAffixTier Tier { get; }

    public bool IsDefault { get; }

    public string TierLabel { get; }

    public string LevelText { get; }

    public bool HasLevel => LevelText.Length > 0;

    public string Text { get; }

    public string RangeSummary { get; }

    public string ToolTipText => $"数值区间：{RangeSummary}（权重 Wt: {Tier.Weight}）";
}

/// <summary>词缀库筛选胶囊（全部 / 初阶 / 进阶 / 至臻）。</summary>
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
