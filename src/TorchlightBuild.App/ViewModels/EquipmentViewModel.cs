using System.Collections.ObjectModel;
using System.Windows.Media;
using TorchlightBuild.Core.Equipment;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 「装备」页：三栏布局 —— 左侧已装备槽位（下拉选择）、中间装备库（已保存的装备）、右侧「新增打造装备」入口。
/// 打造流程：新增打造装备 → 选择类型（11 大类）→ 选择具体装备基底（仅需求等级 ≥ 60，按需求等级倒序）
/// → 物品等级（下拉选择 100 / 86 / 82，默认 100）
/// → 进入词缀编辑（草稿）→ 满足至臻 / 进阶各最多 2 条规则后点「保存装备」才入库。
/// </summary>
public sealed class EquipmentViewModel : ObservableObject
{
    /// <summary>新增打造装备时基底列表允许的最低需求等级（低于该等级的基底屏蔽）。</summary>
    public const int MinCraftBaseRequiredLevel = 60;

    /// <summary>新增打造装备时可选的物品等级列表（顺序固定，默认第一个）。</summary>
    public static readonly IReadOnlyList<int> CraftItemLevelChoices = new[] { 100, 86, 82 };

    private readonly EquipmentDatabase _database;
    private readonly EquipmentBaseDatabase _baseDatabase;
    private EquipmentCategory? _selectedCraftCategory;
    private EquipmentBaseDefinition? _selectedCraftBase;
    private string _craftBaseSearchText = string.Empty;
    private int _craftItemLevel = EquipmentInstance.DefaultItemLevel;
    private EquipmentCraftItemLevelOptionViewModel? _selectedCraftItemLevelOption;
    private bool _isCraftDialogOpen;
    private string _addStatusText = "点击右侧「新增打造装备」，选择类型、具体基底与物品等级后开始打造";
    private bool _isAffixEditorOpen;
    private EquipmentAffixEditorViewModel? _affixEditor;

    public EquipmentViewModel()
        : this(EquipmentDatabase.Default, EquipmentBaseDatabase.Default)
    {
    }

    public EquipmentViewModel(EquipmentDatabase database)
        : this(database, EquipmentBaseDatabase.Default)
    {
    }

    public EquipmentViewModel(EquipmentDatabase database, EquipmentBaseDatabase baseDatabase)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _baseDatabase = baseDatabase ?? throw new ArgumentNullException(nameof(baseDatabase));
        Loadout = new EquipmentLoadout(_database);

        SlotRows = new ObservableCollection<EquipmentSlotRowViewModel>(
            Enumerable.Range(0, EquipmentLoadout.SlotCount)
                .Select(i => new EquipmentSlotRowViewModel(i, OnSlotRowSelected)));

        CraftTypeOptions = new ObservableCollection<EquipmentCraftTypeOptionViewModel>(
            EquipmentCategories.All.Select(category => new EquipmentCraftTypeOptionViewModel(
                category,
                _baseDatabase.ByCategory(category).Count(b => b.RequiredLevel >= MinCraftBaseRequiredLevel),
                SelectCraftCategory)));
        CraftBaseOptions = new ObservableCollection<EquipmentCraftBaseOptionViewModel>();
        CraftItemLevelOptions = CraftItemLevelChoices
            .Select(level => new EquipmentCraftItemLevelOptionViewModel(level))
            .ToList();
        _selectedCraftItemLevelOption = CraftItemLevelOptions[0];
        _craftItemLevel = _selectedCraftItemLevelOption.Level;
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

    /// <summary>第 1 步：11 个装备大类（计数为该大类下具体装备基底数量）。</summary>
    public ObservableCollection<EquipmentCraftTypeOptionViewModel> CraftTypeOptions { get; }

    /// <summary>第 2 步：当前类型与搜索关键词下的具体装备基底（如 寂夜破空之爪、猎龙者利爪）。</summary>
    public ObservableCollection<EquipmentCraftBaseOptionViewModel> CraftBaseOptions { get; }

    /// <summary>第 2 步基底搜索框文本（OneWay 显示，输入由 TextChanged 推送，避免打断中文输入法）。</summary>
    public string CraftBaseSearchText
    {
        get => _craftBaseSearchText;
        private set => SetProperty(ref _craftBaseSearchText, value);
    }

    /// <summary>打造弹窗可选的物品等级下拉项（100 / 86 / 82）。</summary>
    public IReadOnlyList<EquipmentCraftItemLevelOptionViewModel> CraftItemLevelOptions { get; }

    public EquipmentCraftItemLevelOptionViewModel? SelectedCraftItemLevelOption
    {
        get => _selectedCraftItemLevelOption;
        set
        {
            if (value is null || !SetProperty(ref _selectedCraftItemLevelOption, value))
            {
                return;
            }

            SetCraftItemLevel(value.Level);
        }
    }

    public int CraftItemLevel => _craftItemLevel;

    /// <summary>选择打造装备的物品等级（仅允许 <see cref="CraftItemLevelChoices"/> 中的档位）。</summary>
    public void SetCraftItemLevel(int itemLevel)
    {
        if (!CraftItemLevelChoices.Contains(itemLevel))
        {
            return;
        }

        _craftItemLevel = itemLevel;
        EquipmentCraftItemLevelOptionViewModel? option = CraftItemLevelOptions
            .FirstOrDefault(o => o.Level == itemLevel);
        if (option is not null && !ReferenceEquals(_selectedCraftItemLevelOption, option))
        {
            _selectedCraftItemLevelOption = option;
            OnPropertyChanged(nameof(SelectedCraftItemLevelOption));
        }

        OnPropertyChanged(nameof(CraftItemLevel));
        OnPropertyChanged(nameof(CraftLevelHintText));
        OnPropertyChanged(nameof(CraftTierSummaryText));
        OnPropertyChanged(nameof(CraftSelectionSummaryText));
    }

    public bool CanConfirmCraft => _selectedCraftBase is not null;

    public bool HasSelectedCraftCategory => _selectedCraftCategory is not null;

    public string CraftLevelHintText
    {
        get
        {
            int t1Level = TypicalT1LevelForSelectedBase();
            string tierHint = _craftItemLevel >= t1Level
                ? $"当前物品等级 {_craftItemLevel}：已解锁 T1（常规 T1 需求 Lv.{t1Level}），新选前后缀默认使用 T1"
                : $"当前物品等级 {_craftItemLevel}：未达 T1 需求（常规 T1 需 Lv.{t1Level}），新选前后缀默认使用当前等级可出现的最高档";
            string pricelessHint = _craftItemLevel == EquipmentInstance.PricelessItemLevel
                ? "；属于珍品装备：名称带（珍品），可选至臻词缀，基础词条最多 2 条"
                : "；非珍品装备：基础词条最多 1 条，不可选至臻词缀（调至 100 级解锁）";
            return tierHint + pricelessHint;
        }
    }

    public string CraftTierSummaryText
    {
        get
        {
            if (_selectedCraftBase is null)
            {
                return "选定具体基底后，词缀可选的 T 阶会按「Lv ≤ 物品等级」过滤。";
            }

            EquipmentAffixSet? set = EquipmentAffixDatabase.Default.Find(_selectedCraftBase.TypeId);
            if (set is null)
            {
                return string.Empty;
            }

            var crafted = set.Prefixes.Concat(set.Suffixes).ToList();
            int available = crafted.Count(a => a.HasAvailableTier(_craftItemLevel));
            return $"该基底所属类型（{_selectedCraftBase.TypeName}）词缀池共 {crafted.Count} 条前后缀，物品等级 {_craftItemLevel} 下可出现 {available} 条；固有词条由基底固定提供。";
        }
    }

    public string CraftSelectedBaseInherentText => _selectedCraftBase is null
        ? string.Empty
        : $"固有词条：{_selectedCraftBase.InherentSummary}";

    public string CraftBaseCountText
    {
        get
        {
            if (_selectedCraftCategory is null)
            {
                return string.Empty;
            }

            int total = _baseDatabase.ByCategory(_selectedCraftCategory.Value)
                .Count(b => b.RequiredLevel >= MinCraftBaseRequiredLevel);
            return CraftBaseOptions.Count == total
                ? $"共 {total} 个基底（仅需求等级 ≥ 60）"
                : $"显示 {CraftBaseOptions.Count} / {total} 个基底（需求等级 ≥ 60）";
        }
    }

    public string CraftBaseEmptyHint => !HasSelectedCraftCategory
        ? "请先点击上方一个类型（如 单手 / 双手 / 头部），再选择具体装备基底。"
        : CraftBaseOptions.Count == 0
            ? $"在需求等级 ≥ {MinCraftBaseRequiredLevel} 的基底中没有匹配「{_craftBaseSearchText}」的结果，请换个关键词或清空搜索。"
            : string.Empty;

    public bool HasCraftBaseEmpty => CraftBaseEmptyHint.Length > 0;

    public string CraftSelectionSummaryText => _selectedCraftBase is null
        ? (_selectedCraftCategory is null ? "尚未选择类型与具体基底" : $"已选类型：{_selectedCraftCategory.Value.DisplayName()}，请选择具体装备基底")
        : $"已选：{_selectedCraftBase.CategoryName} / {_selectedCraftBase.TypeName} · {(_craftItemLevel == EquipmentInstance.PricelessItemLevel ? _selectedCraftBase.Name + "（珍品）" : _selectedCraftBase.Name)} · 物品等级 {_craftItemLevel}";

    /// <summary>词缀编辑弹窗是否展开。</summary>
    public bool IsAffixEditorOpen
    {
        get => _isAffixEditorOpen;
        private set => SetProperty(ref _isAffixEditorOpen, value);
    }

    /// <summary>当前正在编辑词缀的装备草稿 VM（保存成功后才写入 Loadout）。</summary>
    public EquipmentAffixEditorViewModel? AffixEditor
    {
        get => _affixEditor;
        private set => SetProperty(ref _affixEditor, value);
    }

    public RelayCommand CloseAffixEditorCommand { get; }

    /// <summary>打开装备库 / 已穿戴装备的词缀编辑窗口（在草稿副本上修改，保存后才写回原实例）。</summary>
    public void OpenAffixEditor(EquipmentInstance instance)
    {
        ArgumentNullException.ThrowIfNull(instance);
        EquipmentInstance draft = instance.CreateCopy("draft-edit");
        OpenAffixEditorCore(draft, instance);
    }

    private void OpenAffixEditorCore(EquipmentInstance draft, EquipmentInstance? sourceInstance)
    {
        var editor = new EquipmentAffixEditorViewModel(
            draft,
            close: () =>
            {
                IsAffixEditorOpen = false;
                AddStatusText = sourceInstance is null
                    ? $"已取消打造 {draft.DisplayName}，未保存装备"
                    : $"已关闭词缀编辑，{draft.DisplayName} 的未保存修改已放弃";
            },
            onSave: () => TrySaveEditorDraft(draft, sourceInstance));
        AffixEditor = editor;
        IsAffixEditorOpen = true;
    }

    private bool TrySaveEditorDraft(EquipmentInstance draft, EquipmentInstance? sourceInstance)
    {
        if (!draft.CanSave)
        {
            return false;
        }

        if (sourceInstance is null)
        {
            if (!Loadout.TryCommitNewDraft(draft, out EquipmentInstance? saved) || saved is null)
            {
                return false;
            }

            IsAffixEditorOpen = false;
            AddStatusText = $"已保存装备：{saved.DisplayName}（{saved.Definition.Name} · 物品等级 {saved.ItemLevel} · 至臻 {saved.PinnacleCount}/2 · 进阶 {saved.AdvancedCount}/2）→ 装备库";
            RefreshAll();
            return true;
        }

        if (!Loadout.TrySaveDraftTo(sourceInstance.InstanceId, draft))
        {
            return false;
        }

        IsAffixEditorOpen = false;
        AddStatusText = $"已保存装备修改：{sourceInstance.DisplayName}（物品等级 {sourceInstance.ItemLevel} · 至臻 {sourceInstance.PinnacleCount}/2 · 进阶 {sourceInstance.AdvancedCount}/2）";
        RefreshAll();
        return true;
    }

    private void CloseAffixEditor()
    {
        if (_affixEditor is not null)
        {
            _affixEditor.CloseWithoutSaving();
        }
        else
        {
            IsAffixEditorOpen = false;
        }
    }

    public EquipmentLoadout Loadout { get; }

    public ObservableCollection<EquipmentSlotRowViewModel> SlotRows { get; }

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
        CraftBaseSearchText = string.Empty;
        _craftItemLevel = EquipmentInstance.DefaultItemLevel;
        _selectedCraftItemLevelOption = CraftItemLevelOptions
            .FirstOrDefault(o => o.Level == EquipmentInstance.DefaultItemLevel) ?? CraftItemLevelOptions.FirstOrDefault();
        OnPropertyChanged(nameof(CraftItemLevel));
        OnPropertyChanged(nameof(SelectedCraftItemLevelOption));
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
        CraftBaseSearchText = string.Empty;
        foreach (EquipmentCraftTypeOptionViewModel item in CraftTypeOptions)
        {
            item.IsSelected = item.Category == category;
        }

        RebuildCraftBaseOptions(selectFirstIfMissing: true);
        if (_selectedCraftBase is null)
        {
            NotifyCraftSelectionChanged();
        }
    }

    private void RebuildCraftBaseOptions(bool selectFirstIfMissing)
    {
        string previousSelectedId = _selectedCraftBase?.Id ?? string.Empty;
        CraftBaseOptions.Clear();
        if (_selectedCraftCategory is { } category)
        {
            string query = _craftBaseSearchText.Trim();
            IEnumerable<EquipmentBaseDefinition> source = _baseDatabase.ByCategory(category)
                .Where(b => b.RequiredLevel >= MinCraftBaseRequiredLevel)
                .OrderByDescending(b => b.RequiredLevel);
            if (query.Length > 0)
            {
                string[] terms = query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                foreach (string term in terms)
                {
                    source = source.Where(b =>
                        b.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                        || b.TypeName.Contains(term, StringComparison.OrdinalIgnoreCase));
                }
            }

            foreach (EquipmentBaseDefinition item in source)
            {
                CraftBaseOptions.Add(new EquipmentCraftBaseOptionViewModel(item, SelectCraftBase));
            }
        }

        EquipmentCraftBaseOptionViewModel? selected = CraftBaseOptions.FirstOrDefault(o => o.Base.Id == previousSelectedId)
            ?? (selectFirstIfMissing ? CraftBaseOptions.FirstOrDefault() : null);
        _selectedCraftBase = selected?.Base;
        foreach (EquipmentCraftBaseOptionViewModel option in CraftBaseOptions)
        {
            option.IsSelected = ReferenceEquals(option.Base, selected?.Base);
        }

        NotifyCraftSelectionChanged();
    }

    /// <summary>第 2 步基底搜索输入（TextChanged 调用）：仅刷新候选列表，不回写输入框。</summary>
    public void SetCraftBaseSearchInput(string? text)
    {
        string raw = text ?? string.Empty;
        if (string.Equals(_craftBaseSearchText, raw, StringComparison.Ordinal))
        {
            return;
        }

        _craftBaseSearchText = raw;
        RebuildCraftBaseOptions(selectFirstIfMissing: false);
    }

    private void SelectCraftBase(EquipmentBaseDefinition baseDefinition)
    {
        _selectedCraftBase = baseDefinition;
        foreach (EquipmentCraftBaseOptionViewModel item in CraftBaseOptions)
        {
            item.IsSelected = ReferenceEquals(item.Base, baseDefinition);
        }

        NotifyCraftSelectionChanged();
    }

    private int TypicalT1LevelForSelectedBase()
    {
        if (_selectedCraftBase is not null
            && EquipmentAffixDatabase.Default.Find(_selectedCraftBase.TypeId) is { } set)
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
        OnPropertyChanged(nameof(HasCraftBaseEmpty));
        OnPropertyChanged(nameof(CraftLevelHintText));
        OnPropertyChanged(nameof(CraftTierSummaryText));
        OnPropertyChanged(nameof(CraftSelectedBaseInherentText));
        OnPropertyChanged(nameof(CraftSelectionSummaryText));
        OnPropertyChanged(nameof(CraftBaseCountText));
    }

    private void ConfirmCraft()
    {
        if (_selectedCraftBase is null)
        {
            return;
        }

        EquipmentInstance draft = Loadout.CreateDraft(_selectedCraftBase, _craftItemLevel);
        IsCraftDialogOpen = false;
        AddStatusText = $"正在打造：{draft.DisplayName}（物品等级 {draft.ItemLevel}）—— 保存后才会写入装备库";
        OpenAffixEditorCore(draft, sourceInstance: null);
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
                AddStatusText = $"已卸下 {row.Label}，装备仍保留在装备库";
            }
        }
        else if (current is null || !string.Equals(current.InstanceId, option.InstanceId, StringComparison.Ordinal))
        {
            bool offHandHadWeapon = row.SlotIndex == EquipmentLoadout.Weapon1Slot
                && Loadout.GetEquipped(EquipmentLoadout.Weapon2Slot) is { } off
                && EquipmentLoadout.IsWeaponCategory(off.Definition.Category);
            if (Loadout.Equip(option.InstanceId, row.SlotIndex))
            {
                AddStatusText = $"已装备 {row.Label}：{Loadout.GetEquipped(row.SlotIndex)?.DisplayName}"
                    + (offHandHadWeapon ? "（双手武器已自动卸下武器2的武器，装备仍保留在装备库）" : string.Empty);
            }
            else if (option.Instance is { } inst && Loadout.IsBlockedByTwoHandRule(row.SlotIndex, inst.Definition.Category))
            {
                AddStatusText = "无法装备：" + EquipmentLoadout.TwoHandWeapon2RestrictionText;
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
                    bool offHandHadWeapon = Loadout.GetEquipped(EquipmentLoadout.Weapon2Slot) is { } off
                        && EquipmentLoadout.IsWeaponCategory(off.Definition.Category);
                    if (Loadout.EquipAuto(item.Instance.InstanceId))
                    {
                        bool isTwoHandInMain = ReferenceEquals(Loadout.GetEquipped(EquipmentLoadout.Weapon1Slot), item.Instance)
                            && item.Instance.Definition.Category == EquipmentCategory.TwoHand;
                        AddStatusText = $"已装备：{item.Name}（{item.TypeName}）"
                            + (isTwoHandInMain && offHandHadWeapon ? "；双手武器已自动卸下武器2的武器（仍保留在装备库）" : string.Empty);
                    }
                    else if (item.Instance.Definition.Category == EquipmentCategory.OneHand && Loadout.HasTwoHandInWeapon1)
                    {
                        AddStatusText = $"无法装备 {item.Name}：{EquipmentLoadout.TwoHandWeapon2RestrictionText}";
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
        ItemName = instance?.DisplayName ?? "无";
        LabelPrefix = $"{label}: ";
        CategoryName = instance?.Definition.CategoryName ?? string.Empty;
        DisplayText = $"{label}: {ItemName}";
        NameColorHex = instance?.Rarity.ColorHex() ?? "#AEB8CC";
        NameBrush = EquipmentBrushHelper.FromHex(NameColorHex);
        ToolTipText = instance is null
            ? $"{label}：无（不装备物品）"
            : $"{label}：{instance.DisplayName}（{instance.Rarity.DisplayName()}装备 · {instance.Definition.CategoryName} · {instance.Definition.Name}）\n{EquipmentFormatHelper.FullAffixText(instance)}";
    }

    public EquipmentInstance? Instance { get; }

    public string? InstanceId { get; }

    public string ItemName { get; }

    /// <summary>槽位前缀（如 <c>武器1: </c>），以下拉项浅灰色显示，装备名另按品质着色。</summary>
    public string LabelPrefix { get; }

    public string CategoryName { get; }

    public bool HasItem => Instance is not null;

    public string RarityText => Instance is null ? string.Empty : Instance.Rarity.DisplayName() + "装备";

    public string NameColorHex { get; }

    public SolidColorBrush NameBrush { get; }

    /// <summary>下拉框内与选中态显示文本，形如「武器1: 无」「武器1: 寂夜破空之爪」。</summary>
    public string DisplayText { get; }

    public string ToolTipText { get; }
}

/// <summary>左侧「已装备」的一行下拉框槽位。</summary>
public sealed class EquipmentSlotRowViewModel : ObservableObject
{
    private readonly Action<EquipmentSlotRowViewModel, EquipmentSlotOptionViewModel?> _onSelected;
    private IReadOnlyList<EquipmentSlotOptionViewModel> _options = Array.Empty<EquipmentSlotOptionViewModel>();
    private EquipmentSlotOptionViewModel? _selectedOption;
    private string _restrictionHintText = string.Empty;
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

    /// <summary>因双手武器规则产生的副手武器限制提示（非空时显示在武器2下拉框下方）。</summary>
    public string RestrictionHintText
    {
        get => _restrictionHintText;
        private set
        {
            if (SetProperty(ref _restrictionHintText, value))
            {
                OnPropertyChanged(nameof(HasRestrictionHint));
            }
        }
    }

    public bool HasRestrictionHint => RestrictionHintText.Length > 0;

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
            // 装备穿戴后仍保留在装备库中，CandidatesForSlot 已包含当前槽位已装备实例，直接取候选即可且不重复
            foreach (EquipmentInstance instance in loadout.CandidatesForSlot(SlotIndex))
            {
                list.Add(new EquipmentSlotOptionViewModel(Label, instance));
            }

            EquipmentInstance? equipped = loadout.GetEquipped(SlotIndex);
            Options = list;
            SelectedOption = list.FirstOrDefault(o => o.InstanceId == equipped?.InstanceId) ?? list[0];
            RestrictionHintText = SlotIndex == EquipmentLoadout.Weapon2Slot && loadout.HasTwoHandInWeapon1
                ? "双手武器占用：武器2不可带武器（可选盾牌）"
                : string.Empty;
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

    public string Name => Instance.DisplayName;

    public string NameColorHex => Instance.Rarity.ColorHex();

    public SolidColorBrush NameBrush => EquipmentBrushHelper.FromHex(NameColorHex);

    public string RarityBadgeText => Instance.Rarity.DisplayName();

    public SolidColorBrush RarityBrush => NameBrush;

    public string TypeName => Instance.Base.TypeName;

    public string CategoryName => Instance.Base.CategoryName;

    public string ItemLevelText => $"物品等级 {Instance.ItemLevel}";

    public string BaseAffixCountText => $"基础 {Instance.BaseAffixCount}/{Instance.MaxBaseAffixCount}";

    public string PrefixCountText => $"前缀 {Instance.PrefixCount}/3";

    public string SuffixCountText => $"后缀 {Instance.SuffixCount}/3";

    public string PinnacleCountText => $"至臻 {Instance.PinnacleCount}/2";

    public string AdvancedCountText => $"进阶 {Instance.AdvancedCount}/2";

    public string AffixSummary => EquipmentFormatHelper.ShortAffixText(Instance);

    public string ToolTipText => $"{Name}（{CategoryName} · {TypeName}）\n{EquipmentFormatHelper.FullAffixText(Instance)}";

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

/// <summary>新增打造弹窗第 2 步的具体装备基底选项（如 寂夜破空之爪、猎龙者利爪）。</summary>
public sealed class EquipmentCraftBaseOptionViewModel : ObservableObject
{
    private bool _isSelected;

    public EquipmentCraftBaseOptionViewModel(EquipmentBaseDefinition baseDefinition, Action<EquipmentBaseDefinition> onSelect)
    {
        Base = baseDefinition ?? throw new ArgumentNullException(nameof(baseDefinition));
        SelectCommand = new RelayCommand(() => onSelect(Base));
    }

    public EquipmentBaseDefinition Base { get; }

    public string Name => Base.Name;

    public string TypeName => Base.TypeName;

    public string CategoryName => Base.CategoryName;

    public string RequiredLevelText => Base.RequiredLevelText;

    public string AffixSummary => Base.InherentAffixes.Count == 0
        ? "固有词条：无"
        : string.Join(" · ", Base.InherentAffixes.Select(a => a.Text.Replace('\n', ' ')));

    public string ToolTipText
    {
        get
        {
            string inherent = Base.InherentAffixes.Count == 0
                ? "（tlidb 未列出固有词条）"
                : string.Join("\n", Base.InherentAffixes.Select(a => a.Text));
            return $"{Name}（{CategoryName} · {TypeName} · {RequiredLevelText}）\n固有词条：\n{inherent}";
        }
    }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public RelayCommand SelectCommand { get; }
}

/// <summary>新增打造弹窗第 3 步的物品等级下拉项（100 / 86 / 82）。</summary>
public sealed class EquipmentCraftItemLevelOptionViewModel
{
    public EquipmentCraftItemLevelOptionViewModel(int level)
    {
        Level = level;
    }

    public int Level { get; }

    public string DisplayText => Level == EquipmentInstance.PricelessItemLevel ? $"{Level} 级（珍品）" : $"{Level} 级";
}

internal static class EquipmentBrushHelper
{
    public static SolidColorBrush FromHex(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
}

internal static class EquipmentFormatHelper
{
    public static string ShortAffixText(EquipmentInstance instance)
    {
        var lines = new List<string>();
        if (instance.InherentAffixes.Count > 0)
        {
            lines.Add("固：" + string.Join(" · ", instance.InherentAffixes.Select(a => SingleLine(a.Text))));
        }

        lines.AddRange(instance.BaseAffixes.Where(c => c is not null).Select(c => "基：" + SingleLine(c!.DisplayText)));
        lines.AddRange(instance.Prefixes.Where(c => c is not null).Select(c => "前：" + SingleLine(c!.DisplayText)));
        lines.AddRange(instance.Suffixes.Where(c => c is not null).Select(c => "后：" + SingleLine(c!.DisplayText)));
        return string.Join("\n", lines);
    }

    public static string FullAffixText(EquipmentInstance instance)
    {
        var lines = new List<string>
        {
            $"装备名称：{instance.DisplayName}（{instance.Base.CategoryName} · {instance.Base.TypeName} · {instance.Base.RequiredLevelText}）",
            instance.IsPriceless
                ? $"物品等级：{instance.ItemLevel}（珍品：可选至臻词缀，最多 2 条基础词条）"
                : $"物品等级：{instance.ItemLevel}（非珍品：最多 1 条基础词条，不可选至臻词缀）",
            "—— 固有词条（随基底，只读）——",
        };
        if (instance.InherentAffixes.Count == 0)
        {
            lines.Add("（无）");
        }
        else
        {
            foreach (EquipmentInherentAffix inherent in instance.InherentAffixes)
            {
                lines.Add(inherent.Text);
            }
        }

        lines.Add($"—— 基础词条 {instance.BaseAffixCount}/{instance.MaxBaseAffixCount} ——");
        for (int i = 0; i < instance.MaxBaseAffixCount; i++)
        {
            EquipmentAffixChoice? b = instance.BaseAffixes[i];
            lines.Add($"基础词条 {i + 1}：{(b is null ? "（空）" : SingleLine(b.DisplayText))}");
        }

        lines.Add($"—— 前缀 {instance.PrefixCount}/3 ——");
        for (int i = 0; i < EquipmentInstance.CraftedSlotCount; i++)
        {
            EquipmentAffixChoice? p = instance.Prefixes[i];
            lines.Add($"前缀 {i + 1}：{(p is null ? "（空）" : p.TierLabel + " " + p.DisplayText)}");
        }

        lines.Add($"—— 后缀 {instance.SuffixCount}/3 ——");
        for (int i = 0; i < EquipmentInstance.CraftedSlotCount; i++)
        {
            EquipmentAffixChoice? s = instance.Suffixes[i];
            lines.Add($"后缀 {i + 1}：{(s is null ? "（空）" : s.TierLabel + " " + s.DisplayText)}");
        }

        lines.Add($"词缀库计数：至臻 {instance.PinnacleCount}/2 · 进阶 {instance.AdvancedCount}/2");
        return string.Join("\n", lines);
    }

    private static string SingleLine(string text) => text.Replace('\n', ' ').Trim();
}
