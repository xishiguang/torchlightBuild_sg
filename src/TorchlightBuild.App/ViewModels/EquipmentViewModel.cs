using System.Collections.ObjectModel;
using TorchlightBuild.Core.Equipment;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 「装备」页：三栏布局 —— 左侧已装备槽位（下拉选择）、中间装备库（已新增的物品）、右侧装备新增（从装备物品库挑选加入）。
/// 数据落在 <see cref="EquipmentLoadout"/>，物品来源为 <see cref="EquipmentDatabase"/>（装备物品库）。
/// </summary>
public sealed class EquipmentViewModel : ObservableObject
{
    private readonly EquipmentDatabase _database;
    private EquipmentCategoryFilterViewModel? _selectedFilter;
    private string _addStatusText = "点击「新增」把物品库中的装备加入中间装备库，并可在弹出的词缀窗口中按词缀库添加词缀";
    private bool _isAffixEditorOpen;
    private EquipmentAffixEditorViewModel? _affixEditor;

    public EquipmentViewModel()
        : this(EquipmentDatabase.Default)
    {
    }

    public EquipmentViewModel(EquipmentDatabase database)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        Loadout = new EquipmentLoadout(_database);

        SlotRows = new ObservableCollection<EquipmentSlotRowViewModel>(
            Enumerable.Range(0, EquipmentLoadout.SlotCount)
                .Select(i => new EquipmentSlotRowViewModel(i, OnSlotRowSelected)));

        CategoryFilters = new ObservableCollection<EquipmentCategoryFilterViewModel>();
        var allFilter = new EquipmentCategoryFilterViewModel("全部", null, SelectCategoryFilter);
        CategoryFilters.Add(allFilter);
        foreach (EquipmentCategory category in EquipmentCategories.All)
        {
            CategoryFilters.Add(new EquipmentCategoryFilterViewModel(category.DisplayName(), category, SelectCategoryFilter));
        }

        _selectedFilter = allFilter;
        LibraryItems = new ObservableCollection<EquipmentLibraryItemViewModel>();
        AddItems = new ObservableCollection<EquipmentAddItemViewModel>();
        CloseAffixEditorCommand = new RelayCommand(CloseAffixEditor);
        RefreshAll();
    }

    /// <summary>词缀编辑弹窗是否展开。</summary>
    public bool IsAffixEditorOpen
    {
        get => _isAffixEditorOpen;
        private set => SetProperty(ref _isAffixEditorOpen, value);
    }

    /// <summary>当前正在编辑词缀的装备实例（弹窗 VM）。</summary>
    public EquipmentAffixEditorViewModel? AffixEditor
    {
        get => _affixEditor;
        private set => SetProperty(ref _affixEditor, value);
    }

    public RelayCommand CloseAffixEditorCommand { get; }

    public void OpenAffixEditor(EquipmentInstance instance)
    {
        ArgumentNullException.ThrowIfNull(instance);
        AffixEditor = new EquipmentAffixEditorViewModel(
            instance,
            CloseAffixEditor,
            () =>
            {
                EquipmentInstance? target = instance;
                AddStatusText = $"已更新词缀：{target.Definition.Name}（前缀 {target.PrefixCount}/3 · 后缀 {target.SuffixCount}/3）";
                RefreshAll();
            });
        IsAffixEditorOpen = true;
    }

    private void CloseAffixEditor()
    {
        IsAffixEditorOpen = false;
        RefreshAll();
    }

    /// <summary>装备装配数据（10 个已装备槽位 + 装备库列表）。</summary>
    public EquipmentLoadout Loadout { get; }

    /// <summary>左侧已装备槽位（10 行下拉框）。</summary>
    public ObservableCollection<EquipmentSlotRowViewModel> SlotRows { get; }

    /// <summary>中间装备库物品卡片。</summary>
    public ObservableCollection<EquipmentLibraryItemViewModel> LibraryItems { get; }

    /// <summary>右侧分类筛选胶囊（全部 + 11 分类）。</summary>
    public ObservableCollection<EquipmentCategoryFilterViewModel> CategoryFilters { get; }

    /// <summary>右侧当前筛选下可新增的装备物品。</summary>
    public ObservableCollection<EquipmentAddItemViewModel> AddItems { get; }

    public string LibraryCountText => $"{Loadout.Library.Count} 件";

    public string EquippedCountText => $"已装备 {Loadout.EquippedCount} / {EquipmentLoadout.SlotCount}";

    public bool HasLibraryItems => Loadout.Library.Count > 0;

    public bool ShowLibraryEmpty => !HasLibraryItems;

    public string AddStatusText
    {
        get => _addStatusText;
        private set => SetProperty(ref _addStatusText, value);
    }

    private void SelectCategoryFilter(EquipmentCategoryFilterViewModel filter)
    {
        _selectedFilter = filter;
        foreach (EquipmentCategoryFilterViewModel item in CategoryFilters)
        {
            item.IsSelected = ReferenceEquals(item, filter);
        }

        RebuildAddItems();
    }

    private void OnSlotRowSelected(EquipmentSlotRowViewModel row, EquipmentSlotOptionViewModel? option)
    {
        if (option is null)
        {
            return;
        }

        EquipmentInstance? current = Loadout.GetEquipped(row.SlotIndex);
        if (option.InstanceId is null)
        {
            if (Loadout.Unequip(row.SlotIndex) is not null)
            {
                AddStatusText = $"已卸下 {row.Label}，装备退回装备库";
            }
        }
        else if (current is null || !string.Equals(current.InstanceId, option.InstanceId, StringComparison.Ordinal))
        {
            if (Loadout.Equip(option.InstanceId, row.SlotIndex))
            {
                AddStatusText = $"已装备 {row.Label}：{Loadout.GetEquipped(row.SlotIndex)?.Definition.Name}";
            }
        }

        RefreshAll();
    }

    private void RefreshAll()
    {
        foreach (EquipmentSlotRowViewModel row in SlotRows)
        {
            row.RefreshOptions(Loadout);
        }

        LibraryItems.Clear();
        foreach (EquipmentInstance instance in Loadout.Library)
        {
            LibraryItems.Add(new EquipmentLibraryItemViewModel(
                instance,
                onEditAffix: item => OpenAffixEditor(item.Instance),
                onEquip: item =>
                {
                    if (Loadout.EquipAuto(item.Instance.InstanceId))
                    {
                        AddStatusText = $"已装备：{item.Name}（{item.CategoryName}）";
                    }
                    else
                    {
                        AddStatusText = $"没有可放置 {item.Name} 的槽位";
                    }

                    RefreshAll();
                },
                onRemove: item =>
                {
                    Loadout.Remove(item.Instance.InstanceId);
                    AddStatusText = $"已从装备库移除：{item.Name}";
                    RefreshAll();
                }));
        }

        RebuildAddItems();

        OnPropertyChanged(nameof(LibraryCountText));
        OnPropertyChanged(nameof(EquippedCountText));
        OnPropertyChanged(nameof(HasLibraryItems));
        OnPropertyChanged(nameof(ShowLibraryEmpty));
    }

    private void RebuildAddItems()
    {
        AddItems.Clear();
        EquipmentCategory? category = _selectedFilter?.Category;
        IEnumerable<EquipmentDefinition> source = category is null
            ? _database.Equipments
            : _database.ByCategory(category.Value);

        foreach (EquipmentDefinition definition in source)
        {
            AddItems.Add(new EquipmentAddItemViewModel(definition, item =>
            {
                EquipmentInstance added = Loadout.Add(item.Definition.Id);
                AddStatusText = $"已新增：{item.Name}（{item.CategoryName}）→ 装备库，请在词缀窗口中按词缀库添加词缀";
                RefreshAll();
                OpenAffixEditor(added);
            }));
        }
    }
}

/// <summary>左侧「已装备」某一行下拉框中的选项（「无」或装备库中的一个实例）。</summary>
public sealed class EquipmentSlotOptionViewModel
{
    public EquipmentSlotOptionViewModel(string label, EquipmentInstance? instance)
    {
        Instance = instance;
        InstanceId = instance?.InstanceId;
        ItemName = instance?.Definition.Name ?? "无";
        CategoryName = instance?.Definition.CategoryName ?? string.Empty;
        DisplayText = $"{label}: {ItemName}";
        ToolTipText = instance is null
            ? $"{label}：无（不装备物品）"
            : $"{label}：{instance.Definition.Name}（{instance.Definition.CategoryName}）\n{EquipmentFormatHelper.FullAffixText(instance)}";
    }

    public EquipmentInstance? Instance { get; }

    public string? InstanceId { get; }

    public string ItemName { get; }

    public string CategoryName { get; }

    /// <summary>下拉框内与选中态显示文本，形如「武器1: 无」「头盔: 力量头部」。</summary>
    public string DisplayText { get; }

    public string ToolTipText { get; }
}

/// <summary>左侧「已装备」的一行下拉框槽位。</summary>
public sealed class EquipmentSlotRowViewModel : ObservableObject
{
    private readonly Action<EquipmentSlotRowViewModel, EquipmentSlotOptionViewModel?> _onSelected;
    private IReadOnlyList<EquipmentSlotOptionViewModel> _options = Array.Empty<EquipmentSlotOptionViewModel>();
    private EquipmentSlotOptionViewModel? _selectedOption;
    private bool _isRefreshing;

    public EquipmentSlotRowViewModel(int slotIndex, Action<EquipmentSlotRowViewModel, EquipmentSlotOptionViewModel?> onSelected)
    {
        SlotIndex = slotIndex;
        Label = EquipmentLoadout.SlotName(slotIndex);
        _onSelected = onSelected;
    }

    public int SlotIndex { get; }

    public string Label { get; }

    public IReadOnlyList<EquipmentSlotOptionViewModel> Options
    {
        get => _options;
        private set => SetProperty(ref _options, value);
    }

    public EquipmentSlotOptionViewModel? SelectedOption
    {
        get => _selectedOption;
        set
        {
            if (!SetProperty(ref _selectedOption, value))
            {
                return;
            }

            if (!_isRefreshing)
            {
                _onSelected(this, value);
            }
        }
    }

    public void RefreshOptions(EquipmentLoadout loadout)
    {
        _isRefreshing = true;
        try
        {
            var list = new List<EquipmentSlotOptionViewModel> { new(Label, null) };
            EquipmentInstance? equipped = loadout.GetEquipped(SlotIndex);
            if (equipped is not null)
            {
                list.Add(new EquipmentSlotOptionViewModel(Label, equipped));
            }

            foreach (EquipmentInstance instance in loadout.CandidatesForSlot(SlotIndex))
            {
                list.Add(new EquipmentSlotOptionViewModel(Label, instance));
            }

            Options = list;
            SelectedOption = list.FirstOrDefault(o => o.InstanceId == equipped?.InstanceId) ?? list[0];
        }
        finally
        {
            _isRefreshing = false;
        }
    }
}

/// <summary>中间「装备库」的一张物品卡片。</summary>
public sealed class EquipmentLibraryItemViewModel
{
    public EquipmentLibraryItemViewModel(
        EquipmentInstance instance,
        Action<EquipmentLibraryItemViewModel> onEditAffix,
        Action<EquipmentLibraryItemViewModel> onEquip,
        Action<EquipmentLibraryItemViewModel> onRemove)
    {
        Instance = instance;
        EditAffixCommand = new RelayCommand(() => onEditAffix(this));
        EquipCommand = new RelayCommand(() => onEquip(this));
        RemoveCommand = new RelayCommand(() => onRemove(this));
    }

    public EquipmentInstance Instance { get; }

    public string Name => Instance.Definition.Name;

    public string CategoryName => Instance.Definition.CategoryName;

    public string PrefixCountText => $"前缀 {Instance.PrefixCount}/3";

    public string SuffixCountText => $"后缀 {Instance.SuffixCount}/3";

    public string AffixSummary => EquipmentFormatHelper.ShortAffixText(Instance);

    public string ToolTipText => $"{Name}（{CategoryName}）\n{EquipmentFormatHelper.FullAffixText(Instance)}";

    public string InstanceTag => $"#{Instance.InstanceId.TrimStart('e')}";

    public RelayCommand EditAffixCommand { get; }

    public RelayCommand EquipCommand { get; }

    public RelayCommand RemoveCommand { get; }
}

/// <summary>右侧「装备新增」分类筛选胶囊。</summary>
public sealed class EquipmentCategoryFilterViewModel : ObservableObject
{
    private readonly Action<EquipmentCategoryFilterViewModel> _onSelect;
    private bool _isSelected;

    public EquipmentCategoryFilterViewModel(string label, EquipmentCategory? category, Action<EquipmentCategoryFilterViewModel> onSelect)
    {
        Label = label;
        Category = category;
        _onSelect = onSelect;
        SelectCommand = new RelayCommand(() => _onSelect(this));
    }

    public string Label { get; }

    public EquipmentCategory? Category { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public RelayCommand SelectCommand { get; }
}

/// <summary>右侧「装备新增」的一张候选物品卡片。</summary>
public sealed class EquipmentAddItemViewModel
{
    public EquipmentAddItemViewModel(EquipmentDefinition definition, Action<EquipmentAddItemViewModel> onAdd)
    {
        Definition = definition;
        AddCommand = new RelayCommand(() => onAdd(this));
    }

    public EquipmentDefinition Definition { get; }

    public string Name => Definition.Name;

    public string CategoryName => Definition.CategoryName;

    public string AffixSummary => EquipmentFormatHelper.ShortAffixText(Definition);

    public string ToolTipText => $"{Name}（{CategoryName}）\n{EquipmentFormatHelper.FullAffixText(Definition)}";

    public RelayCommand AddCommand { get; }
}

internal static class EquipmentFormatHelper
{
    public static string ShortAffixText(EquipmentDefinition definition)
    {
        string joined = string.Join("；", definition.BaseAffixes
            .Take(2)
            .Select(a => a.Text.Replace('\n', ' ').Replace("  ", " ").Trim()));
        return definition.BaseAffixes.Count > 2 ? joined + $" 等 {definition.BaseAffixCount} 条基础词条" : joined;
    }

    public static string FullAffixText(EquipmentDefinition definition)
        => string.Join("\n", definition.BaseAffixes.Select(a => $"{a.TierLabel} {a.Text}"));

    public static string ShortAffixText(EquipmentInstance instance)
    {
        var lines = new List<string>();
        if (instance.BaseAffix is { } baseAffix)
        {
            lines.Add("底：" + SingleLine(baseAffix.Text));
        }

        lines.AddRange(instance.Prefixes.Where(c => c is not null).Take(2).Select(c => "前：" + SingleLine(c!.Text)));
        lines.AddRange(instance.Suffixes.Where(c => c is not null).Take(2).Select(c => "后：" + SingleLine(c!.Text)));
        return string.Join("\n", lines);
    }

    public static string FullAffixText(EquipmentInstance instance)
    {
        var lines = new List<string>
        {
            $"基础词缀（底子自带）：{(instance.BaseAffix is { } b ? b.TierLabel + " " + b.Text : "无")}",
            $"—— 前缀 {instance.PrefixCount}/3 ——",
        };
        for (int i = 0; i < EquipmentInstance.CraftedSlotCount; i++)
        {
            EquipmentAffixChoice? p = instance.Prefixes[i];
            lines.Add($"前缀 {i + 1}：{(p is null ? "（空）" : p.TierLabel + " " + p.Text)}");
        }

        lines.Add($"—— 后缀 {instance.SuffixCount}/3 ——");
        for (int i = 0; i < EquipmentInstance.CraftedSlotCount; i++)
        {
            EquipmentAffixChoice? s = instance.Suffixes[i];
            lines.Add($"后缀 {i + 1}：{(s is null ? "（空）" : s.TierLabel + " " + s.Text)}");
        }

        return string.Join("\n", lines);
    }

    private static string SingleLine(string text) => text.Replace('\n', ' ').Trim();
}
