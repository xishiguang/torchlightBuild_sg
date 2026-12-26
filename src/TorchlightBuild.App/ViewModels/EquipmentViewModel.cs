using System.Collections.ObjectModel;
using TorchlightBuild.Core.Equipment;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 「装备」页：三栏布局 —— 左侧已装备槽位（下拉选择）、中间装备库（已新增的物品）、右侧「新增打造装备」入口。
/// 点击新增打造装备后依次选择类型、武器基底、物品等级（默认 100），再加入装备库并打开词缀编辑窗口。
/// 数据落在 <see cref="EquipmentLoadout"/>，物品来源为 <see cref="EquipmentDatabase"/>（装备物品库）。
/// </summary>
public sealed class EquipmentViewModel : ObservableObject
{
    private readonly EquipmentDatabase _database;
    private EquipmentCategory? _selectedCraftCategory;
    private EquipmentDefinition? _selectedCraftBase;
    private int _craftItemLevel = EquipmentInstance.DefaultItemLevel;
    private string _craftItemLevelText = EquipmentInstance.DefaultItemLevel.ToString();
    private bool _isCraftDialogOpen;
    private string _addStatusText = "点击右侧「新增打造装备」，选择类型、基底与物品等级后打造装备";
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

        CraftTypeOptions = new ObservableCollection<EquipmentCraftTypeOptionViewModel>(
            EquipmentCategories.All.Select(category => new EquipmentCraftTypeOptionViewModel(
                category,
                _database.ByCategory(category).Count,
                SelectCraftCategory)));
        CraftBaseOptions = new ObservableCollection<EquipmentCraftBaseOptionViewModel>();
        LibraryItems = new ObservableCollection<EquipmentLibraryItemViewModel>();

        OpenCraftDialogCommand = new RelayCommand(OpenCraftDialog);
        CloseCraftDialogCommand = new RelayCommand(CloseCraftDialog);
        ConfirmCraftCommand = new RelayCommand(_ => ConfirmCraft(), _ => CanConfirmCraft);
        CloseAffixEditorCommand = new RelayCommand(CloseAffixEditor);
        RefreshAll();
    }

    /// <summary>新增打造装备弹窗是否打开。</summary>
    public bool IsCraftDialogOpen
    {
        get => _isCraftDialogOpen;
        private set => SetProperty(ref _isCraftDialogOpen, value);
    }

    public RelayCommand OpenCraftDialogCommand { get; }

    public RelayCommand CloseCraftDialogCommand { get; }

    public RelayCommand ConfirmCraftCommand { get; }

    /// <summary>第 1 步：11 个装备类型。</summary>
    public ObservableCollection<EquipmentCraftTypeOptionViewModel> CraftTypeOptions { get; }

    /// <summary>第 2 步：当前选中类型下的武器基底（基础装备）。</summary>
    public ObservableCollection<EquipmentCraftBaseOptionViewModel> CraftBaseOptions { get; }

    public string CraftItemLevelText
    {
        get => _craftItemLevelText;
        private set => SetProperty(ref _craftItemLevelText, value);
    }

    public int CraftItemLevel => _craftItemLevel;

    public bool CanConfirmCraft => _selectedCraftBase is not null;

    public bool HasSelectedCraftCategory => _selectedCraftCategory is not null;

    public string CraftBaseEmptyHint => HasSelectedCraftCategory
        ? string.Empty
        : "请先点击上方一个类型（如 单手 / 双手 / 头部），再选择对应的武器基底。";

    public string CraftLevelHintText
    {
        get
        {
            int t1Level = TypicalT1LevelForSelectedBase();
            return _craftItemLevel >= t1Level
                ? $"当前物品等级 {_craftItemLevel}：已解锁 T1（常规 T1 需求 Lv.{t1Level}），新选前后缀默认使用 T1"
                : $"当前物品等级 {_craftItemLevel}：未达 T1 需求（常规 T1 需 Lv.{t1Level}），新选前后缀默认使用当前等级可出现的最高档";
        }
    }

    public string CraftTierSummaryText
    {
        get
        {
            if (_selectedCraftBase is null)
            {
                return "选定基底后，词缀可选的 T 阶会按「Lv ≤ 物品等级」过滤。";
            }

            EquipmentAffixSet? set = EquipmentAffixDatabase.Default.Find(_selectedCraftBase.Id);
            if (set is null)
            {
                return string.Empty;
            }

            var crafted = set.Prefixes.Concat(set.Suffixes).ToList();
            int available = crafted.Count(a => a.HasAvailableTier(_craftItemLevel));
            return $"该基底词缀池共 {crafted.Count} 条前后缀，物品等级 {_craftItemLevel} 下可出现 {available} 条（每条词缀仅开放 Lv ≤ {_craftItemLevel} 的 T 阶）。";
        }
    }

    public string CraftSelectionSummaryText => _selectedCraftBase is null
        ? (_selectedCraftCategory is null ? "尚未选择类型与基底" : $"已选类型：{_selectedCraftCategory.Value.DisplayName()}，请选择武器基底")
        : $"已选：{_selectedCraftCategory?.DisplayName()} / {_selectedCraftBase.Name} · 物品等级 {_craftItemLevel}";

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

    public string LibraryCountText => $"{Loadout.Library.Count} 件";

    public string EquippedCountText => $"已装备 {Loadout.EquippedCount} / {EquipmentLoadout.SlotCount}";

    public bool HasLibraryItems => Loadout.Library.Count > 0;

    public bool ShowLibraryEmpty => !HasLibraryItems;

    public string AddStatusText
    {
        get => _addStatusText;
        private set => SetProperty(ref _addStatusText, value);
    }

    private void OpenCraftDialog()
    {
        _selectedCraftCategory = null;
        _selectedCraftBase = null;
        _craftItemLevel = EquipmentInstance.DefaultItemLevel;
        CraftItemLevelText = EquipmentInstance.DefaultItemLevel.ToString();
        foreach (EquipmentCraftTypeOptionViewModel item in CraftTypeOptions)
        {
            item.IsSelected = false;
        }

        CraftBaseOptions.Clear();
        NotifyCraftSelectionChanged();
        IsCraftDialogOpen = true;
    }

    private void CloseCraftDialog() => IsCraftDialogOpen = false;

    private void SelectCraftCategory(EquipmentCategory category)
    {
        _selectedCraftCategory = category;
        foreach (EquipmentCraftTypeOptionViewModel item in CraftTypeOptions)
        {
            item.IsSelected = item.Category == category;
        }

        CraftBaseOptions.Clear();
        foreach (EquipmentDefinition definition in _database.ByCategory(category))
        {
            CraftBaseOptions.Add(new EquipmentCraftBaseOptionViewModel(definition, SelectCraftBase));
        }

        if (CraftBaseOptions.FirstOrDefault() is { } first)
        {
            SelectCraftBase(first.Definition);
        }
        else
        {
            _selectedCraftBase = null;
            NotifyCraftSelectionChanged();
        }
    }

    private void SelectCraftBase(EquipmentDefinition definition)
    {
        _selectedCraftBase = definition;
        foreach (EquipmentCraftBaseOptionViewModel item in CraftBaseOptions)
        {
            item.IsSelected = ReferenceEquals(item.Definition, definition);
        }

        NotifyCraftSelectionChanged();
    }

    /// <summary>打造弹窗物品等级输入（TextChanged 推送）：仅输入合法 1 ~ 100 时实时生效，不强制改写输入框文本。</summary>
    public void SetCraftItemLevelInput(string? text)
    {
        string raw = text ?? string.Empty;
        if (string.Equals(_craftItemLevelText, raw, StringComparison.Ordinal))
        {
            return;
        }

        _craftItemLevelText = raw;
        if (int.TryParse(raw.Trim(), out int value)
            && value >= EquipmentInstance.MinItemLevel
            && value <= EquipmentInstance.MaxItemLevel)
        {
            _craftItemLevel = value;
            OnPropertyChanged(nameof(CraftItemLevel));
            OnPropertyChanged(nameof(CraftLevelHintText));
            OnPropertyChanged(nameof(CraftTierSummaryText));
            OnPropertyChanged(nameof(CraftSelectionSummaryText));
        }
    }

    /// <summary>输入框失焦 / 确认打造时收敛物品等级文本：非数字保持当前值，超范围钳制到 1 ~ 100。</summary>
    public string CommitCraftItemLevelText()
    {
        if (int.TryParse(_craftItemLevelText.Trim(), out int value))
        {
            _craftItemLevel = Math.Clamp(value, EquipmentInstance.MinItemLevel, EquipmentInstance.MaxItemLevel);
        }

        _craftItemLevelText = _craftItemLevel.ToString();
        OnPropertyChanged(nameof(CraftItemLevelText));
        OnPropertyChanged(nameof(CraftItemLevel));
        OnPropertyChanged(nameof(CraftLevelHintText));
        OnPropertyChanged(nameof(CraftTierSummaryText));
        OnPropertyChanged(nameof(CraftSelectionSummaryText));
        return CraftItemLevelText;
    }

    private int TypicalT1LevelForSelectedBase()
    {
        if (_selectedCraftBase is not null
            && EquipmentAffixDatabase.Default.Find(_selectedCraftBase.Id) is { } set)
        {
            return set.Prefixes.Concat(set.Suffixes)
                .Select(a => a.FindTier("1")?.Level)
                .FirstOrDefault(level => level is > 0) ?? 86;
        }

        return 86;
    }

    private void NotifyCraftSelectionChanged()
    {
        OnPropertyChanged(nameof(CanConfirmCraft));
        OnPropertyChanged(nameof(HasSelectedCraftCategory));
        OnPropertyChanged(nameof(CraftBaseEmptyHint));
        OnPropertyChanged(nameof(CraftLevelHintText));
        OnPropertyChanged(nameof(CraftTierSummaryText));
        OnPropertyChanged(nameof(CraftSelectionSummaryText));
    }

    private void ConfirmCraft()
    {
        if (_selectedCraftBase is null)
        {
            return;
        }

        CommitCraftItemLevelText();
        EquipmentInstance added = Loadout.Add(_selectedCraftBase.Id, _craftItemLevel);
        IsCraftDialogOpen = false;
        AddStatusText = $"已打造：{added.Definition.Name}（物品等级 {added.ItemLevel}）→ 装备库；词缀可选 T 阶已按物品等级过滤";
        RefreshAll();
        OpenAffixEditor(added);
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

        OnPropertyChanged(nameof(LibraryCountText));
        OnPropertyChanged(nameof(EquippedCountText));
        OnPropertyChanged(nameof(HasLibraryItems));
        OnPropertyChanged(nameof(ShowLibraryEmpty));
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

    public string ItemLevelText => $"物品等级 {Instance.ItemLevel}";

    public string PrefixCountText => $"前缀 {Instance.PrefixCount}/3";

    public string SuffixCountText => $"后缀 {Instance.SuffixCount}/3";

    public string AffixSummary => EquipmentFormatHelper.ShortAffixText(Instance);

    public string ToolTipText => $"{Name}（{CategoryName}）\n{EquipmentFormatHelper.FullAffixText(Instance)}";

    public string InstanceTag => $"#{Instance.InstanceId.TrimStart('e')}";

    public RelayCommand EditAffixCommand { get; }

    public RelayCommand EquipCommand { get; }

    public RelayCommand RemoveCommand { get; }
}

/// <summary>新增打造弹窗第 1 步的类型选项（11 个装备大类）。</summary>
public sealed class EquipmentCraftTypeOptionViewModel : ObservableObject
{
    private bool _isSelected;

    public EquipmentCraftTypeOptionViewModel(EquipmentCategory category, int baseCount, Action<EquipmentCategory> onSelect)
    {
        Category = category;
        Name = category.DisplayName();
        CountText = $"{baseCount} 个基底";
        SelectCommand = new RelayCommand(() => onSelect(category));
    }

    public EquipmentCategory Category { get; }

    public string Name { get; }

    public string CountText { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public RelayCommand SelectCommand { get; }
}

/// <summary>新增打造弹窗第 2 步的武器基底（基础装备）选项。</summary>
public sealed class EquipmentCraftBaseOptionViewModel : ObservableObject
{
    private bool _isSelected;

    public EquipmentCraftBaseOptionViewModel(EquipmentDefinition definition, Action<EquipmentDefinition> onSelect)
    {
        Definition = definition;
        SelectCommand = new RelayCommand(() => onSelect(definition));
    }

    public EquipmentDefinition Definition { get; }

    public string Name => Definition.Name;

    public string CategoryName => Definition.CategoryName;

    public string AffixSummary => EquipmentFormatHelper.ShortAffixText(Definition);

    public string ToolTipText => $"{Name}（{CategoryName}）\n{EquipmentFormatHelper.FullAffixText(Definition)}";

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public RelayCommand SelectCommand { get; }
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
            $"物品等级：{instance.ItemLevel}（仅可出现 Lv ≤ {instance.ItemLevel} 的前后缀档位）",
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
