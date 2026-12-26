using System.Collections.ObjectModel;
using System.Windows.Input;
using TorchlightBuild.Core.Equipment;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 装备词缀编辑窗口（草稿模式）：编辑对象为一份独立的装备草稿（<see cref="Instance"/>），
/// 构成 = 固有词条（跟随基底只读）+ 基础词条最多 2 条 + 3 前缀 + 3 后缀。
/// 至臻词缀与进阶词缀各最多 2 条；超出时 <see cref="CanSave"/> 为 <c>false</c>，「保存装备」按钮禁用且不可保存。
/// </summary>
public sealed class EquipmentAffixEditorViewModel : ObservableObject
{
    private readonly Action _close;
    private readonly Func<bool> _onSave;
    private bool _isPickerOpen;
    private EquipmentAffixCategory _pickCategory = EquipmentAffixCategory.Prefix;
    private int _pickSlotIndex;
    private EquipmentAffixLibraryKind? _selectedLibrary;
    private string _searchQuery = string.Empty;
    private string _itemLevelText;
    private bool _closed;

    public EquipmentAffixEditorViewModel(EquipmentInstance instance, Action close, Func<bool> onSave)
    {
        Instance = instance ?? throw new ArgumentNullException(nameof(instance));
        _itemLevelText = instance.ItemLevel.ToString();
        _close = close ?? throw new ArgumentNullException(nameof(close));
        _onSave = onSave ?? throw new ArgumentNullException(nameof(onSave));
        AffixSet = instance.AffixSet ?? EquipmentAffixDatabase.Default.Find(instance.Base.TypeId)
            ?? throw new InvalidOperationException($"找不到装备类型 {instance.Base.TypeName} 的词缀库。");

        CloseCommand = new RelayCommand(CloseWithoutSaving);
        SaveEquipmentCommand = new RelayCommand(_ => SaveDraft(), _ => CanSave);
        BackToSlotsCommand = new RelayCommand(ClosePicker);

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

        FilteredAffixes = new ObservableCollection<EquipmentAffixPickOptionViewModel>();
        RefreshAll();
    }

    /// <summary>正在编辑的草稿实例（与装备库中的实例隔离，保存时才提交）。</summary>
    public EquipmentInstance Instance { get; }

    public EquipmentAffixSet AffixSet { get; }

    public ICommand CloseCommand { get; }

    public ICommand SaveEquipmentCommand { get; }

    public ICommand BackToSlotsCommand { get; }

    public ObservableCollection<EquipmentAffixSlotEditorRowViewModel> BaseAffixRows { get; }

    public ObservableCollection<EquipmentAffixSlotEditorRowViewModel> PrefixRows { get; }

    public ObservableCollection<EquipmentAffixSlotEditorRowViewModel> SuffixRows { get; }

    public ObservableCollection<EquipmentAffixLibraryFilterViewModel> LibraryFilters { get; }

    public ObservableCollection<EquipmentAffixPickOptionViewModel> FilteredAffixes { get; }

    public string TitleText => $"{Instance.DisplayName} · {Instance.Rarity.DisplayName()}装备";

    public string CategoryText => $"{Instance.Base.CategoryName} · {Instance.Base.TypeName}";

    public string BaseTagText => Instance.IsPriceless
        ? $"{Instance.Base.RequiredLevelText} · 珍品草稿"
        : $"{Instance.Base.RequiredLevelText} · 草稿";

    public IReadOnlyList<EquipmentInherentAffix> InherentAffixes => Instance.InherentAffixes;

    public bool HasInherentAffixes => InherentAffixes.Count > 0;

    public bool ShowNoInherentAffixes => !HasInherentAffixes;

    public string RuleText => Instance.IsPriceless
        ? $"珍品装备（物品等级 {Instance.ItemLevel}）：名称附（珍品）· 可选至臻词缀 · 基础词条最多 2 条 + 3 前缀 + 3 后缀 · 同一词缀不可重复选择"
        : $"非珍品装备（物品等级 {Instance.ItemLevel}）：基础词条最多 1 条，不可选至臻词缀（物品等级 100 珍品装备解锁至臻与第 2 条基础词条）· 3 前缀 + 3 后缀 · 同一词缀不可重复选择";

    public string ItemLevelText
    {
        get => _itemLevelText;
        private set => SetProperty(ref _itemLevelText, value);
    }

    public string ItemLevelBadgeText => $"物品等级 {Instance.ItemLevel}";

    public string ItemLevelHintText => Instance.IsPriceless
        ? $"仅显示 Lv ≤ {Instance.ItemLevel} 的 T 阶 · 当前为珍品（名称带（珍品））：可选至臻词缀，2 条基础词条槽已开放"
        : $"仅显示 Lv ≤ {Instance.ItemLevel} 的 T 阶 · 非珍品：基础词条限 1 条、不可选至臻词缀（调至 100 级解锁）";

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
        ? "保存规则：至臻（仅物品等级 100 珍品可选）与进阶各最多 2 条；基础词条珍品最多 2 条、非珍品最多 1 条；同一词缀不可重复"
        : "无法保存：" + string.Join("；", Instance.ValidateCraftLimits());

    public string BaseAffixSectionHintText => Instance.IsPriceless
        ? "（珍品装备：最多 2 条，可空、可更换、可清空）"
        : "（非珍品最多 1 条；物品等级 100 珍品装备解锁第 2 条）";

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

    public string PickerTitle => $"选择{LabelOf(_pickCategory)}（{Instance.Base.Name} · {Instance.Base.TypeName}词缀池）";

    public bool ShowLibraryFilters => _pickCategory.IsCraftable();

    public string SearchQuery
    {
        get => _searchQuery;
        private set => SetProperty(ref _searchQuery, value);
    }

    public string PickerSummaryText => $"匹配 {FilteredAffixes.Count} 条（{LabelOf(_pickCategory)}池当前等级可出词缀）"
        + (_pickCategory.IsCraftable()
            ? $" · 物品等级 {Instance.ItemLevel} · 卡片选 T 阶与 roll 值（默认满值）· 当前 {LimitSummaryText} · 已被其他槽位选用的词缀不可重复选"
            + (Instance.IsPriceless ? "" : " · 非珍品不可选至臻词缀（仅物品等级 100 可选）")
            : $" · 基础词条最多 {Instance.MaxBaseAffixCount} 条（已放 {Instance.BaseAffixCount}/{Instance.MaxBaseAffixCount}）· roll 值默认满值可在卡片调整"
            + (Instance.IsPriceless ? "（珍品装备）" : "（物品等级 100 珍品装备解锁第 2 条基础词条）"));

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

        CommitItemLevelText();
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

        ItemLevelText = Instance.ItemLevel.ToString();
        OnPropertyChanged(nameof(ItemLevelText));
        return ItemLevelText;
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

        IEnumerable<EquipmentAffixDefinition> source = PoolForPick;
        if (_pickCategory.IsCraftable())
        {
            source = source.Where(a => a.HasAvailableTier(Instance.ItemLevel)
                && (!a.IsPinnacle || Instance.IsPriceless));
        }

        if (_pickCategory.IsCraftable() && _selectedLibrary is { } library)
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

        bool ok = _pickCategory switch
        {
            EquipmentAffixCategory.Base => Instance.SetBaseAffix(_pickSlotIndex, affix, rollValues),
            EquipmentAffixCategory.Prefix => Instance.SetPrefix(_pickSlotIndex, affix, tier.Tier, rollValues),
            EquipmentAffixCategory.Suffix => Instance.SetSuffix(_pickSlotIndex, affix, tier.Tier, rollValues),
            _ => false,
        };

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
        OnPropertyChanged(nameof(ItemLevelBadgeText));
        OnPropertyChanged(nameof(ItemLevelHintText));
        OnPropertyChanged(nameof(TitleText));
        OnPropertyChanged(nameof(BaseTagText));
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

    /// <summary>非珍品装备的第 2 个基础词条槽位锁定（物品等级达到 100 才解锁）。</summary>
    public bool IsSlotLocked => Category == EquipmentAffixCategory.Base && SlotIndex >= _owner.Instance.MaxBaseAffixCount;

    public bool CanPick => !IsSlotLocked;

    public string LockedHintText => $"未解锁：物品等级达到 {EquipmentInstance.PricelessItemLevel}（珍品）才开放第 2 条基础词条";

    /// <summary>当前已选档位徽标（只读展示，T 阶在选择词缀时指定，槽位页不再切换 T 阶）。</summary>
    public string CurrentTierBadgeText => IsCrafted && Choice is { } c ? c.TierLabel : string.Empty;

    public bool ShowCurrentTierBadge => CurrentTierBadgeText.Length > 0;

    public string AffixText => IsSlotLocked
        ? LockedHintText
        : Choice?.DisplayText.Replace('\n', ' ') ?? $"空槽位（点击右侧按钮从{CategoryLabel}池添加）";

    public string AffixToolTip => Choice is { } choice
        ? $"{CategoryLabel} · {(choice.Affix.Library?.DisplayName() ?? "基础词条池")}\n{choice.DisplayText}\n原始区间：{choice.Tier.Text}\n词缀模板：{choice.Affix.Template}"
        : $"{SlotLabel}：尚未添加";

    private IReadOnlyList<EquipmentAffixRollFieldViewModel> _rollFields = Array.Empty<EquipmentAffixRollFieldViewModel>();

    /// <summary>已选词缀各波动数值区间的 roll 下拉项（可在槽位卡直接微调 roll）。</summary>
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

    public bool HasRollFields => !IsSlotLocked && RollFields.Count > 0;

    public string PickButtonText => IsSlotLocked ? "未解锁" : HasAffix ? "更换" : $"+ 添加{CategoryLabel}";

    public string LibraryTagText => Choice?.Affix.Library?.DisplayName() ?? string.Empty;

    public bool HasLibraryTag => Choice?.Affix.Library is not null;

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
        OnPropertyChanged(nameof(HasRollFields));
        RefreshRollFields();
    }

    private void RefreshRollFields()
    {
        if (IsSlotLocked || Choice is not { HasRollRange: true } choice)
        {
            RollFields = Array.Empty<EquipmentAffixRollFieldViewModel>();
            return;
        }

        var fields = new List<EquipmentAffixRollFieldViewModel>();
        for (int i = 0; i < choice.Tier.Ranges.Count; i++)
        {
            EquipmentAffixRange range = choice.Tier.Ranges[i];
            if (!range.HasRange)
            {
                continue;
            }

            int rangeIndex = i;
            fields.Add(new EquipmentAffixRollFieldViewModel(range, i, choice.RollValues[i], (_, value) =>
            {
                if (Choice is not { } current)
                {
                    return;
                }

                var values = current.RollValues.ToArray();
                values[rangeIndex] = value;
                if (_owner.Instance.SetRollValues(Category, SlotIndex, values))
                {
                    OnPropertyChanged(nameof(AffixText));
                    OnPropertyChanged(nameof(AffixToolTip));
                }
            }));
        }

        RollFields = fields;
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

/// <summary>
/// 词缀选择列表中的一条可选词缀：只列当前物品等级可选 T 阶；T 阶数值行列表默认收起，可点展开按钮后点选，
/// 也可直接用卡片右侧下拉框选定 T 阶，点「选择」按所选 T 阶入槽（默认优先 T1，未达 T1 时取当前最高可用档）。
/// </summary>
public sealed class EquipmentAffixPickOptionViewModel : ObservableObject
{
    private readonly Action<EquipmentAffixDefinition, EquipmentAffixTier, IReadOnlyList<double>> _onSelect;
    private EquipmentAffixTierOptionViewModel? _selectedTierOption;
    private bool _isTierListExpanded;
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

        TierLines = TierOptions
            .Select(o => new EquipmentAffixTierLineViewModel(
                o.Tier,
                string.Equals(o.Tier.Tier, SelectedTier.Tier, StringComparison.Ordinal),
                SelectTier))
            .ToList();
        RollFields = BuildRollFields(SelectedTier);
        SelectCommand = new RelayCommand(
            _ => { if (!IsDuplicateBlocked) _onSelect(affix, SelectedTier, CurrentRollValues()); },
            _ => !IsDuplicateBlocked);
        ToggleTierListCommand = new RelayCommand(() => IsTierListExpanded = !IsTierListExpanded);
    }

    /// <summary>当前选定 T 阶下各波动数值区间的 roll 值下拉项（默认满值）。</summary>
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

    public string RollSectionTitle => RollFields.Count > 1 ? $"roll 值（{RollFields.Count} 项，默认满值）" : "roll 值（默认满值）";

    public EquipmentAffixDefinition Affix { get; }

    public int ItemLevel { get; }

    /// <summary>该词缀已被占用的其他槽位名称（如「前缀 1」）；未被占用为 <c>null</c>。</summary>
    public string? OccupiedSlotLabel { get; }

    /// <summary>已被其他槽位选用：同一装备不能选择两条相同词缀，卡片不可重复选入。</summary>
    public bool IsDuplicateBlocked => OccupiedSlotLabel is not null;

    public bool CanPick => !IsDuplicateBlocked;

    public string OccupiedBadgeText => OccupiedSlotLabel is null ? string.Empty : $"已选于{OccupiedSlotLabel}";

    public EquipmentAffixTier DefaultTier { get; }

    public IReadOnlyList<EquipmentAffixTierOptionViewModel> TierOptions { get; }

    public bool ShowTierSelector => Affix.Category.IsCraftable();

    /// <summary>当前在选词缀卡上选定的 T 阶档位选项（下拉框双向绑定）。</summary>
    public EquipmentAffixTierOptionViewModel? SelectedTierOption
    {
        get => _selectedTierOption;
        set
        {
            if (!SetProperty(ref _selectedTierOption, value) || value is null)
            {
                return;
            }

            foreach (EquipmentAffixTierLineViewModel line in TierLines)
            {
                line.IsSelected = string.Equals(line.Tier.Tier, value.Tier.Tier, StringComparison.Ordinal);
            }

            RollFields = BuildRollFields(SelectedTier);
            OnPropertyChanged(nameof(RollSectionTitle));
            NotifySelectedTierChanged();
        }
    }

    public EquipmentAffixTier SelectedTier => _selectedTierOption?.Tier ?? DefaultTier;

    public string SelectedTierBadgeText => SelectedTier.TierLabel;

    public string SelectedTierText => SelectedTier.TextForValues(CurrentRollValues());

    public string SelectedTierMetaText
    {
        get
        {
            if (!Affix.Category.IsCraftable())
            {
                return $"基础词条档位 · {SelectedTier.TierLabel}";
            }

            string tag = string.Equals(SelectedTier.Tier, DefaultTier.Tier, StringComparison.Ordinal) ? "当前选中（默认档）" : "当前选中档位";
            return $"{tag} · 需求等级 Lv.{SelectedTier.Level}（物品等级 {ItemLevel}）";
        }
    }

    public string SelectButtonText => Affix.Category.IsCraftable() ? $"选择 {SelectedTier.TierLabel}" : "选择";

    public string DefaultCaptionText => IsDuplicateBlocked ? $"已在 {OccupiedSlotLabel} 选用" : $"已选 {SelectedTier.TierLabel}";

    public string TemplateLineText => $"模板：{Affix.Template.Replace(" / ", "；")}";

    public IReadOnlyList<EquipmentAffixTierLineViewModel> TierLines { get; }

    /// <summary>T 阶数值行列表是否展开（默认 <c>false</c> 收起，点「展开 T 阶数值列表」后显示）。</summary>
    public bool IsTierListExpanded
    {
        get => _isTierListExpanded;
        set
        {
            if (SetProperty(ref _isTierListExpanded, value))
            {
                OnPropertyChanged(nameof(TierListToggleText));
            }
        }
    }

    public string TierListToggleText => IsTierListExpanded
        ? "收起 T 阶数值列表 ▴"
        : $"展开 T 阶数值列表（{TierLines.Count} 档）▾";

    public ICommand ToggleTierListCommand { get; }

    public string LibraryName => Affix.Library?.DisplayName() ?? (Affix.Category == EquipmentAffixCategory.Base ? "基础词条" : Affix.CategoryName);

    public bool HasLibrary => Affix.HasLibrary;

    public string MetaText => Affix.Category.IsCraftable()
        ? $"{TierLines.Count}/{Affix.TierCount} 个 T 阶当前可选 · 右侧下拉选档或展开数值行点选"
        : $"基础词条 · {Affix.BestTier.TierLabel}";

    public string SelectButtonToolTip => IsDuplicateBlocked
        ? $"该词缀已在{OccupiedSlotLabel}选用，同一装备不能选择两条相同词缀；如需调整请先清空原槽位"
        : Affix.Category.IsCraftable()
            ? $"按当前选定的 {SelectedTier.TierLabel} 档位加入该词缀；注意至臻 / 进阶各最多 2 条，且不可重复选同一词缀"
            : "加入该基础词条槽位（最多 2 条，且不可与已有词缀重复）";

    public ICommand SelectCommand { get; }

    private void SelectTier(EquipmentAffixTier tier)
    {
        if (IsDuplicateBlocked)
        {
            return;
        }

        EquipmentAffixTierOptionViewModel? option = TierOptions.FirstOrDefault(o => ReferenceEquals(o.Tier, tier))
            ?? TierOptions.FirstOrDefault(o => string.Equals(o.Tier.Tier, tier.Tier, StringComparison.Ordinal));
        if (option is not null)
        {
            if (ReferenceEquals(_selectedTierOption, option))
            {
                return;
            }

            SelectedTierOption = option;
        }
    }

    private void NotifySelectedTierChanged()
    {
        OnPropertyChanged(nameof(SelectedTier));
        OnPropertyChanged(nameof(SelectedTierBadgeText));
        OnPropertyChanged(nameof(SelectedTierText));
        OnPropertyChanged(nameof(SelectedTierMetaText));
        OnPropertyChanged(nameof(SelectButtonText));
        OnPropertyChanged(nameof(DefaultCaptionText));
        OnPropertyChanged(nameof(SelectButtonToolTip));
    }

    private IReadOnlyList<EquipmentAffixRollFieldViewModel> BuildRollFields(EquipmentAffixTier tier)
    {
        var fields = new List<EquipmentAffixRollFieldViewModel>();
        for (int i = 0; i < tier.Ranges.Count; i++)
        {
            EquipmentAffixRange range = tier.Ranges[i];
            if (range.HasRange)
            {
                fields.Add(new EquipmentAffixRollFieldViewModel(range, i, range.Max, OnRollValueChanged));
            }
        }

        return fields;
    }

    private void OnRollValueChanged(int rangeIndex, double value)
    {
        // 刷新预览文本为当前所选 T 阶 + 当前 roll 值的实际效果
        OnPropertyChanged(nameof(SelectedTierText));
    }

    private double[] CurrentRollValues()
    {
        var values = SelectedTier.Ranges.Select(r => r.Max).ToArray();
        foreach (EquipmentAffixRollFieldViewModel field in RollFields)
        {
            if (field.RangeIndex < values.Length)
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

    public EquipmentAffixRollFieldViewModel(EquipmentAffixRange range, int rangeIndex, double initialValue, Action<int, double> onRollChanged)
    {
        Range = range;
        RangeIndex = rangeIndex;
        _onRollChanged = onRollChanged;
        Options = range.RollValues()
            .Select(v => new EquipmentAffixRollOptionViewModel(v, EquipmentAffixRange.FormatNumber(v)))
            .ToList();
        LabelText = range.ToString();
        ToolTipText = $"数值区间 {EquipmentAffixRange.FormatNumber(range.Min)} ~ {EquipmentAffixRange.FormatNumber(range.Max)}"
            + (range.Percent ? "%" : string.Empty) + $" 的 roll 值（默认满值 {EquipmentAffixRange.FormatNumber(range.Max)}）";
        double target = double.IsNaN(initialValue) ? range.Max : Math.Clamp(initialValue, range.Min, range.Max);
        _selectedOption = Options.FirstOrDefault(o => Math.Abs(o.Value - target) < 1e-6) ?? Options.LastOrDefault();
    }

    public EquipmentAffixRange Range { get; }

    public int RangeIndex { get; }

    public IReadOnlyList<EquipmentAffixRollOptionViewModel> Options { get; }

    /// <summary>区间标签（如 <c>61-63</c>、<c>71-74%</c>），便于多区间词缀区分调的是哪一项数值。</summary>
    public string LabelText { get; }

    public string ToolTipText { get; }

    public double SelectedValue => _selectedOption?.Value ?? Range.Max;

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

/// <summary>词缀选择卡片中某一 T 阶的可点击数值行：点击即把该 T 阶设为当前待选档位。</summary>
public sealed class EquipmentAffixTierLineViewModel : ObservableObject
{
    private bool _isSelected;

    public EquipmentAffixTierLineViewModel(EquipmentAffixTier tier, bool isSelected, Action<EquipmentAffixTier> onSelectTier)
    {
        Tier = tier;
        _isSelected = isSelected;
        TierLabel = tier.TierLabel;
        LevelText = tier.Level > 0 ? $"Lv.{tier.Level}" : string.Empty;
        Text = tier.Text;
        RangeSummary = tier.Ranges.Count > 0
            ? string.Join(" / ", tier.Ranges.Select(r => r.ToString()))
            : "纯文本词条（无数值区间）";
        SelectCommand = new RelayCommand(() => onSelectTier(tier));
    }

    public EquipmentAffixTier Tier { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public string TierLabel { get; }

    public string LevelText { get; }

    public bool HasLevel => LevelText.Length > 0;

    public string Text { get; }

    public string RangeSummary { get; }

    public string ToolTipText => $"点击选择此档位加入 · 数值区间：{RangeSummary}（权重 Wt: {Tier.Weight}）";

    public ICommand SelectCommand { get; }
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
