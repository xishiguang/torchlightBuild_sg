using System.Collections.ObjectModel;
using System.Windows.Media;
using TorchlightBuild.App.Services;
using TorchlightBuild.Core;
using TorchlightBuild.Core.Equipment;
using TorchlightBuild.Core.Items;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 「装备」页：三栏布局 —— 左侧已装备槽位（下拉选择）、中间装备库（已保存的装备）、右侧「新增打造装备」「新增传奇装备」「新增渴瘾装备」入口。
/// 打造流程：新增打造装备 → 选择类型（11 大类）→ 选择具体装备基底（仅需求等级 ≥ 60，按需求等级倒序）
/// → 确认基底开始打造（默认物品等级 100）→ 进入词缀编辑（草稿，可下拉切换物品等级 100 / 86 / 82）
/// → 满足至臻 / 进阶各最多 2 条规则后点「保存装备」才入库。
/// 传奇流程：新增传奇装备 → 从传奇装备库搜索 / 按大类筛选 → 点击卡片后选择词缀等级（T1 普通档 / T0 侵蚀档）→ 确认加入装备库。
/// </summary>
public sealed class EquipmentViewModel : ObservableObject
{
    /// <summary>新增打造装备时基底列表允许的最低需求等级（低于该等级的基底屏蔽）。</summary>
    public const int MinCraftBaseRequiredLevel = 60;

    /// <summary>开始打造（词缀编辑）时可选的物品等级下拉档位（顺序固定，默认 100）。</summary>
    public static readonly IReadOnlyList<int> CraftItemLevelChoices = new[] { 100, 86, 82 };

    private readonly EquipmentDatabase _database;
    private readonly EquipmentBaseDatabase _baseDatabase;
    private readonly LegendaryEquipmentDatabase _legendaryDatabase;
    private readonly VoraxDatabase _voraxDatabase;
    private readonly Action? _equipmentChanged;
    private EquipmentCategory? _selectedCraftCategory;
    private string? _selectedCraftWeaponTypeId;
    private EquipmentBaseDefinition? _selectedCraftBase;
    private string _craftBaseSearchText = string.Empty;
    private bool _isCraftDialogOpen;
    private EquipmentCategory? _selectedLegendaryCategory;
    private string _legendarySearchText = string.Empty;
    private bool _isLegendaryDialogOpen;
    private bool _isLegendaryAffixTierDialogOpen;
    private EquipmentLegendaryOptionViewModel? _selectedLegendaryOption;
    private EquipmentInstance? _editingLegendaryInstance;
    private bool _isVoraxDialogOpen;
    private string _addStatusText = string.Empty;
    private bool _isAffixEditorOpen;
    private EquipmentAffixEditorViewModel? _affixEditor;
    private bool _isRemarkDialogOpen;
    private EquipmentInstance? _editingRemarkInstance;
    private string _remarkDialogInput = string.Empty;
    private string _remarkDialogErrorText = string.Empty;
    private bool _isEquippedDetailOpen;
    private IReadOnlyList<EquipmentDetailGroupViewModel> _equippedDetailGroups = Array.Empty<EquipmentDetailGroupViewModel>();
    private string _equippedDetailSummaryText = string.Empty;

    public EquipmentViewModel()
        : this(EquipmentDatabase.Default, EquipmentBaseDatabase.Default, LegendaryEquipmentDatabase.Default)
    {
    }

    public EquipmentViewModel(EquipmentDatabase database)
        : this(database, EquipmentBaseDatabase.Default, LegendaryEquipmentDatabase.Default)
    {
    }

    /// <summary>使用共享 <see cref="BuildState"/> 中的 <see cref="BuildState.Equipment"/>，变更时通知计算页刷新。</summary>
    public EquipmentViewModel(BuildState state)
        : this(
            EquipmentDatabase.Default,
            EquipmentBaseDatabase.Default,
            LegendaryEquipmentDatabase.Default,
            state?.Equipment ?? throw new ArgumentNullException(nameof(state)),
            state.NotifyEquipmentChanged)
    {
    }

    public EquipmentViewModel(
        EquipmentDatabase database,
        EquipmentBaseDatabase baseDatabase,
        LegendaryEquipmentDatabase? legendaryDatabase = null,
        EquipmentLoadout? loadout = null,
        Action? equipmentChanged = null)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _baseDatabase = baseDatabase ?? throw new ArgumentNullException(nameof(baseDatabase));
        _legendaryDatabase = legendaryDatabase ?? LegendaryEquipmentDatabase.Default;
        _voraxDatabase = VoraxDatabase.Default;
        Loadout = loadout ?? new EquipmentLoadout(_database);
        _equipmentChanged = equipmentChanged;

        SlotRows = new ObservableCollection<EquipmentSlotRowViewModel>(
            Enumerable.Range(0, EquipmentLoadout.SlotCount)
                .Select(i => new EquipmentSlotRowViewModel(i, OnSlotRowSelected)));

        CraftTypeOptions = new ObservableCollection<EquipmentCraftTypeOptionViewModel>(
            EquipmentCategories.All.Select(category => new EquipmentCraftTypeOptionViewModel(
                category, SelectCraftCategory)));
        CraftWeaponTypeOptions = new ObservableCollection<EquipmentCraftWeaponTypeOptionViewModel>();
        CraftBaseOptions = new ObservableCollection<EquipmentCraftBaseOptionViewModel>();
        VoraxLimbOptions = new ObservableCollection<EquipmentVoraxLimbOptionViewModel>(
            _voraxDatabase.Limbs.Select(limb => new EquipmentVoraxLimbOptionViewModel(limb, SelectVoraxLimb)));
        LegendaryCategoryOptions = new ObservableCollection<EquipmentLegendaryCategoryOptionViewModel>(
            new[] { (EquipmentCategory?)null }.Concat(EquipmentCategories.All.Select(c => (EquipmentCategory?)c))
                .Select(category => new EquipmentLegendaryCategoryOptionViewModel(
                    category,
                    category is null
                        ? _legendaryDatabase.Count
                        : _legendaryDatabase.ByCategory(category.Value).Count,
                    SelectLegendaryCategory)));
        LegendaryOptions = new ObservableCollection<EquipmentLegendaryOptionViewModel>();
        LegendaryEntryTierRows = new ObservableCollection<EquipmentLegendaryEntryTierRowViewModel>();
        LibraryItems = new ObservableCollection<EquipmentLibraryItemViewModel>();

        OpenCraftDialogCommand = new RelayCommand(OpenCraftDialog);
        CloseCraftDialogCommand = new RelayCommand(CloseCraftDialog);
        ConfirmCraftCommand = new RelayCommand(_ => ConfirmCraft(), _ => CanConfirmCraft);
        OpenLegendaryDialogCommand = new RelayCommand(OpenLegendaryDialog);
        CloseLegendaryDialogCommand = new RelayCommand(CloseLegendaryDialog);
        CloseLegendaryAffixTierDialogCommand = new RelayCommand(CloseLegendaryAffixTierDialog);
        OpenVoraxDialogCommand = new RelayCommand(OpenVoraxDialog);
        CloseVoraxDialogCommand = new RelayCommand(() => IsVoraxDialogOpen = false);
        CloseAffixEditorCommand = new RelayCommand(CloseAffixEditor);
        SaveRemarkDialogCommand = new RelayCommand(SaveRemarkDialog);
        ClearRemarkDialogCommand = new RelayCommand(ClearRemarkDialog);
        CloseRemarkDialogCommand = new RelayCommand(CloseRemarkDialog);
        OpenEquippedDetailCommand = new RelayCommand(OpenEquippedDetail);
        CloseEquippedDetailCommand = new RelayCommand(() => IsEquippedDetailOpen = false);
        ToggleExpandAllLibraryCommand = new RelayCommand(ToggleExpandAllLibrary);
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

    /// <summary>新增传奇装备弹窗是否打开。</summary>
    public bool IsLegendaryDialogOpen
    {
        get => _isLegendaryDialogOpen;
        private set => SetProperty(ref _isLegendaryDialogOpen, value);
    }

    /// <summary>传奇装备逐条词缀阶级编辑弹窗是否打开（加入装备库后或点击卡片「词缀阶级」时打开）。</summary>
    public bool IsLegendaryAffixTierDialogOpen
    {
        get => _isLegendaryAffixTierDialogOpen;
        private set => SetProperty(ref _isLegendaryAffixTierDialogOpen, value);
    }

    public RelayCommand OpenLegendaryDialogCommand { get; }

    public RelayCommand CloseLegendaryDialogCommand { get; }

    public RelayCommand CloseLegendaryAffixTierDialogCommand { get; }

    /// <summary>当前正在编辑逐条词缀阶级的传奇装备实例。</summary>
    public EquipmentInstance? EditingLegendaryInstance => _editingLegendaryInstance;

    public string LegendaryAffixTierDialogTitle => _editingLegendaryInstance is { } inst
        ? $"{(inst.HasRemarkName ? $"{inst.DisplayName}（原名：{inst.DefaultDisplayName}）" : inst.DisplayName)} · 词缀阶级与 roll 值"
        : "传奇装备词缀阶级与 roll 值";

    public string LegendaryAffixTierSummaryText => _editingLegendaryInstance is { Legendary: { } leg } inst
        ? $"共 {leg.Entries.Count} 个词条位（固定词缀 {leg.AffixCount} 条" +
          (leg.ChoiceAffixCount > 0 ? $" · 候选词缀 {leg.ChoiceAffixCount} 条" : string.Empty) +
          $"）· 当前档位：{inst.LegendaryTierSummary}"
        : string.Empty;

    /// <summary>当前传奇装备每个词条位的档位行（占位文本行带候选池时显示档位与候选下拉框，无候选池时只读）。</summary>
    public ObservableCollection<EquipmentLegendaryEntryTierRowViewModel> LegendaryEntryTierRows { get; }

    /// <summary>新增渴瘾装备弹窗是否打开。</summary>
    public bool IsVoraxDialogOpen
    {
        get => _isVoraxDialogOpen;
        private set => SetProperty(ref _isVoraxDialogOpen, value);
    }

    public RelayCommand OpenVoraxDialogCommand { get; }

    public RelayCommand CloseVoraxDialogCommand { get; }

    /// <summary>10 件渴瘾肢体选项（各自带专属词缀库与可缝合传奇清单）。</summary>
    public ObservableCollection<EquipmentVoraxLimbOptionViewModel> VoraxLimbOptions { get; }

    /// <summary>传奇装备弹窗的大类筛选选项（第 1 项为「全部」，计数为传奇库中该大类数量）。</summary>
    public ObservableCollection<EquipmentLegendaryCategoryOptionViewModel> LegendaryCategoryOptions { get; }

    /// <summary>传奇装备弹窗当前筛选结果（按传奇装备库顺序）。</summary>
    public ObservableCollection<EquipmentLegendaryOptionViewModel> LegendaryOptions { get; }

    /// <summary>传奇装备搜索框文本（OneWay 显示，输入由 TextChanged 推送，避免打断中文输入法）。</summary>
    public string LegendarySearchText
    {
        get => _legendarySearchText;
        private set => SetProperty(ref _legendarySearchText, value);
    }

    public string LegendaryCountText => LegendaryOptions.Count == _legendaryDatabase.Count
        ? $"共 {_legendaryDatabase.Count} 件传奇装备"
        : $"显示 {LegendaryOptions.Count} / {_legendaryDatabase.Count} 件传奇装备";

    public string LegendaryEmptyHint => LegendaryOptions.Count == 0
        ? $"传奇装备库中没有匹配「{_legendarySearchText}」的结果，请换个关键词或切换分类。"
        : string.Empty;

    public bool HasLegendaryEmpty => LegendaryOptions.Count == 0;

    /// <summary>第 1 步：11 个装备大类（计数为该大类下具体装备基底数量）。</summary>
    public ObservableCollection<EquipmentCraftTypeOptionViewModel> CraftTypeOptions { get; }

    /// <summary>第 1 步二级武器类型选项（仅单手 / 双手显示：首项「全部」+ 各武器子类型，如 爪 / 匕首 / 单手剑）。</summary>
    public ObservableCollection<EquipmentCraftWeaponTypeOptionViewModel> CraftWeaponTypeOptions { get; }

    /// <summary>第 2 步：当前类型、二级武器类型与搜索关键词下的具体装备基底（如 寂夜破空之爪、猎龙者利爪）。</summary>
    public ObservableCollection<EquipmentCraftBaseOptionViewModel> CraftBaseOptions { get; }

    /// <summary>是否显示二级武器类型筛选行（仅装备大类为单手或双手时显示）。</summary>
    public bool ShowCraftWeaponTypeOptions => _selectedCraftCategory is EquipmentCategory.OneHand or EquipmentCategory.TwoHand;

    public string CraftWeaponTypeLabelText => ShowCraftWeaponTypeOptions
        ? $"{_selectedCraftCategory!.Value.DisplayName()}二级武器类型（可选，默认全部）"
        : string.Empty;

    /// <summary>第 2 步基底搜索框文本（OneWay 显示，输入由 TextChanged 推送，避免打断中文输入法）。</summary>
    public string CraftBaseSearchText
    {
        get => _craftBaseSearchText;
        private set => SetProperty(ref _craftBaseSearchText, value);
    }

    public bool CanConfirmCraft => _selectedCraftBase is not null;

    public bool HasSelectedCraftCategory => _selectedCraftCategory is not null;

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

            int total = CraftCategoryBaseSource()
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
        ? (_selectedCraftCategory is null
            ? "尚未选择类型与具体基底"
            : _selectedCraftWeaponTypeId is { Length: > 0 } typeId
                ? $"已选类型：{_selectedCraftCategory.Value.DisplayName()} / {WeaponTypeName(typeId)}"
                : $"已选类型：{_selectedCraftCategory.Value.DisplayName()}")
        : $"已选：{_selectedCraftBase.CategoryName} / {_selectedCraftBase.TypeName} · {_selectedCraftBase.Name}（珍品）";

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

    /// <summary>装备备注名弹窗是否打开（装备库卡片「备注」按钮触发）。</summary>
    public bool IsRemarkDialogOpen
    {
        get => _isRemarkDialogOpen;
        private set => SetProperty(ref _isRemarkDialogOpen, value);
    }

    public RelayCommand SaveRemarkDialogCommand { get; }

    public RelayCommand ClearRemarkDialogCommand { get; }

    public RelayCommand CloseRemarkDialogCommand { get; }

    /// <summary>左侧「已装备」标题右侧「查看明细」弹窗是否打开。</summary>
    public bool IsEquippedDetailOpen
    {
        get => _isEquippedDetailOpen;
        private set => SetProperty(ref _isEquippedDetailOpen, value);
    }

    /// <summary>已装备装备的词缀明细分组（按槽位顺序，仅含实际已选词缀行）。</summary>
    public IReadOnlyList<EquipmentDetailGroupViewModel> EquippedDetailGroups => _equippedDetailGroups;

    public bool HasEquippedDetailGroups => _equippedDetailGroups.Count > 0;

    /// <summary>已装备明细摘要（件数与词缀条数）。</summary>
    public string EquippedDetailSummaryText
    {
        get => _equippedDetailSummaryText;
        private set => SetProperty(ref _equippedDetailSummaryText, value);
    }

    public RelayCommand OpenEquippedDetailCommand { get; }

    public RelayCommand CloseEquippedDetailCommand { get; }

    private void OpenEquippedDetail()
    {
        var groups = new List<EquipmentDetailGroupViewModel>();
        int affixCount = 0;
        foreach (BuildAffixGroup group in BuildAffixListBuilder.BuildEquippedEquipmentGroups(Loadout))
        {
            string slotLabel = group.SourceBadge;
            string itemName = group.ItemTitle.StartsWith(slotLabel + " · ", StringComparison.Ordinal)
                ? group.ItemTitle[(slotLabel.Length + 3)..]
                : group.ItemTitle;
            var lines = group.Lines
                .Where(line => !line.IsEmpty)
                .Select(line => new EquipmentDetailLineViewModel(line.SlotLabel, line.TierBadge, line.Text))
                .ToList();
            affixCount += lines.Count;
            groups.Add(new EquipmentDetailGroupViewModel(slotLabel, itemName, group.ItemSubtitle, group.AccentHex, lines));
        }

        _equippedDetailGroups = groups;
        _equippedDetailSummaryText = groups.Count == 0
            ? "尚未装备任何装备。"
            : $"已装备 {groups.Count} 件 · 词缀 {affixCount} 条";
        OnPropertyChanged(nameof(EquippedDetailGroups));
        OnPropertyChanged(nameof(HasEquippedDetailGroups));
        IsEquippedDetailOpen = true;
    }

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
            bool autoEquipped = Loadout.EquipAutoIfSlotEmpty(saved.InstanceId);
            AddStatusText = autoEquipped
                ? $"已保存并自动装备：{saved.DisplayName}（{saved.Definition.Name} · 物品等级 {saved.ItemLevel} · 至臻 {saved.PinnacleCount}/2 · 进阶 {saved.AdvancedCount}/2）"
                : $"已保存装备：{saved.DisplayName}（{saved.Definition.Name} · 物品等级 {saved.ItemLevel} · 至臻 {saved.PinnacleCount}/2 · 进阶 {saved.AdvancedCount}/2）→ 装备库（对应部位已有装备，未替换）";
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

    /// <summary>当前正在编辑备注名的装备实例。</summary>
    public EquipmentInstance? EditingRemarkInstance => _editingRemarkInstance;

    /// <summary>备注名弹窗标题。</summary>
    public string RemarkDialogTitle => _editingRemarkInstance is { } inst
        ? $"{inst.DisplayName} · 备注名"
        : "装备备注名";

    /// <summary>备注名弹窗中的装备原名提示。</summary>
    public string RemarkDialogOriginalNameText => _editingRemarkInstance is { } inst
        ? $"装备原名：{inst.DefaultDisplayName}"
        : string.Empty;

    /// <summary>备注名弹窗输入框文本（最多 <see cref="EquipmentInstance.MaxRemarkNameLength"/> 字，清空保存即恢复原名）。</summary>
    public string RemarkDialogInput
    {
        get => _remarkDialogInput;
        set
        {
            if (SetProperty(ref _remarkDialogInput, value ?? string.Empty))
            {
                OnPropertyChanged(nameof(ShowClearRemarkDialog));
            }
        }
    }

    /// <summary>备注名最大长度（绑定弹窗输入框 MaxLength）。</summary>
    public int MaxRemarkLength => EquipmentInstance.MaxRemarkNameLength;

    /// <summary>备注名保存失败提示（非法字符等）。</summary>
    public string RemarkDialogErrorText
    {
        get => _remarkDialogErrorText;
        private set
        {
            if (SetProperty(ref _remarkDialogErrorText, value))
            {
                OnPropertyChanged(nameof(HasRemarkDialogError));
            }
        }
    }

    public bool HasRemarkDialogError => RemarkDialogErrorText.Length > 0;

    /// <summary>弹窗「清除」按钮可见性：已有备注名或输入框有内容时显示。</summary>
    public bool ShowClearRemarkDialog => _editingRemarkInstance?.HasRemarkName == true
        || !string.IsNullOrWhiteSpace(_remarkDialogInput);

    /// <summary>打开指定装备的备注名弹窗（装备库卡片「备注」按钮调用）。</summary>
    public void OpenRemarkDialog(EquipmentInstance instance)
    {
        ArgumentNullException.ThrowIfNull(instance);
        _editingRemarkInstance = instance;
        RemarkDialogInput = instance.RemarkName ?? string.Empty;
        RemarkDialogErrorText = string.Empty;
        OnPropertyChanged(nameof(EditingRemarkInstance));
        OnPropertyChanged(nameof(RemarkDialogTitle));
        OnPropertyChanged(nameof(RemarkDialogOriginalNameText));
        OnPropertyChanged(nameof(ShowClearRemarkDialog));
        IsRemarkDialogOpen = true;
    }

    private void CloseRemarkDialog()
    {
        IsRemarkDialogOpen = false;
        _editingRemarkInstance = null;
        RemarkDialogErrorText = string.Empty;
        OnPropertyChanged(nameof(EditingRemarkInstance));
    }

    private void SaveRemarkDialog() => ApplyRemarkDialog(RemarkDialogInput);

    private void ClearRemarkDialog()
    {
        RemarkDialogInput = string.Empty;
        ApplyRemarkDialog(null);
    }

    private void ApplyRemarkDialog(string? remark)
    {
        EquipmentInstance? instance = _editingRemarkInstance;
        if (instance is null)
        {
            return;
        }

        try
        {
            instance.SetRemarkName(remark);
        }
        catch (ArgumentException ex)
        {
            string message = ex.Message;
            int suffix = message.IndexOf(" (Parameter", StringComparison.Ordinal);
            if (suffix > 0)
            {
                message = message[..suffix];
            }

            RemarkDialogErrorText = $"备注名未保存：{message}";
            return;
        }

        IsRemarkDialogOpen = false;
        _editingRemarkInstance = null;
        RemarkDialogErrorText = string.Empty;
        AddStatusText = instance.HasRemarkName
            ? $"已设置备注名：{instance.DisplayName}（原名：{instance.DefaultDisplayName}）"
            : $"已清除备注名：{instance.DefaultDisplayName}";
        RefreshAll();
    }

    public EquipmentLoadout Loadout { get; }

    public ObservableCollection<EquipmentSlotRowViewModel> SlotRows { get; }

    public ObservableCollection<EquipmentLibraryItemViewModel> LibraryItems { get; }

    /// <summary>装备库卡片的收起状态（InstanceId → 是否收起；缺省为展开）。刷新装备库（穿戴 / 移除 / 保存词缀）时保留各卡片的展开 / 收起状态。</summary>
    private readonly Dictionary<string, bool> _libraryCollapsed = new(StringComparer.Ordinal);

    /// <summary>装备库「全部收起 / 全部展开」按钮文案：有任一卡片展开时显示「全部收起」，全部收起时显示「全部展开」。</summary>
    public string LibraryExpandAllText => LibraryItems.Any(i => i.IsExpanded) ? "全部收起" : "全部展开";

    /// <summary>全部展开 / 全部收起装备库卡片（收起后卡片只显示名称与三个功能按钮）。</summary>
    public RelayCommand ToggleExpandAllLibraryCommand { get; }

    private void ToggleExpandAllLibrary()
    {
        bool collapse = LibraryItems.Any(i => i.IsExpanded);
        foreach (EquipmentLibraryItemViewModel item in LibraryItems)
        {
            item.IsExpanded = !collapse;
        }

        OnPropertyChanged(nameof(LibraryExpandAllText));
    }

    public string LibraryCountText => $"{Loadout.Library.Count} 件";

    public string EquippedCountText => $"已装备 {Loadout.EquippedCount} / {EquipmentLoadout.SlotCount}";

    public bool HasLibraryItems => Loadout.Library.Count > 0;

    public bool ShowLibraryEmpty => !HasLibraryItems;

    public string AddStatusText
    {
        get => _addStatusText;
        private set
        {
            if (SetProperty(ref _addStatusText, value))
            {
                OnPropertyChanged(nameof(HasAddStatusText));
            }
        }
    }

    public bool HasAddStatusText => AddStatusText.Length > 0;

    private void OpenCraftDialog()
    {
        _selectedCraftCategory = null;
        _selectedCraftWeaponTypeId = null;
        _selectedCraftBase = null;
        CraftBaseSearchText = string.Empty;
        foreach (EquipmentCraftTypeOptionViewModel item in CraftTypeOptions)
        {
            item.IsSelected = false;
        }

        CraftWeaponTypeOptions.Clear();
        CraftBaseOptions.Clear();
        NotifyCraftSelectionChanged();
        IsCraftDialogOpen = true;
    }

    private void CloseCraftDialog() => IsCraftDialogOpen = false;

    private void SelectCraftCategory(EquipmentCategory category)
    {
        _selectedCraftCategory = category;
        _selectedCraftWeaponTypeId = null;
        CraftBaseSearchText = string.Empty;
        foreach (EquipmentCraftTypeOptionViewModel item in CraftTypeOptions)
        {
            item.IsSelected = item.Category == category;
        }

        RebuildCraftWeaponTypeOptions(category);
        RebuildCraftBaseOptions(selectFirstIfMissing: true);
        if (_selectedCraftBase is null)
        {
            NotifyCraftSelectionChanged();
        }
    }

    private void RebuildCraftWeaponTypeOptions(EquipmentCategory category)
    {
        CraftWeaponTypeOptions.Clear();
        if (category is not (EquipmentCategory.OneHand or EquipmentCategory.TwoHand))
        {
            return;
        }

        var all = new EquipmentCraftWeaponTypeOptionViewModel(null, "全部", SelectCraftWeaponType) { IsSelected = true };
        CraftWeaponTypeOptions.Add(all);
        foreach (EquipmentDefinition definition in _database.ByCategory(category))
        {
            CraftWeaponTypeOptions.Add(new EquipmentCraftWeaponTypeOptionViewModel(definition.Id, definition.Name, SelectCraftWeaponType));
        }
    }

    private void SelectCraftWeaponType(string? typeId)
    {
        _selectedCraftWeaponTypeId = string.IsNullOrEmpty(typeId) ? null : typeId;
        foreach (EquipmentCraftWeaponTypeOptionViewModel option in CraftWeaponTypeOptions)
        {
            option.IsSelected = string.Equals(option.TypeId, _selectedCraftWeaponTypeId, StringComparison.Ordinal);
        }

        RebuildCraftBaseOptions(selectFirstIfMissing: true);
        if (_selectedCraftBase is null)
        {
            NotifyCraftSelectionChanged();
        }
    }

    private IEnumerable<EquipmentBaseDefinition> CraftCategoryBaseSource()
    {
        IEnumerable<EquipmentBaseDefinition> source = _baseDatabase.ByCategory(_selectedCraftCategory!.Value);
        if (_selectedCraftWeaponTypeId is { Length: > 0 } typeId)
        {
            source = source.Where(b => string.Equals(b.TypeId, typeId, StringComparison.Ordinal));
        }

        return source;
    }

    private string WeaponTypeName(string typeId)
        => _database.Find(typeId)?.Name ?? CraftWeaponTypeOptions.FirstOrDefault(o => o.TypeId == typeId)?.Name ?? typeId;

    private void RebuildCraftBaseOptions(bool selectFirstIfMissing)
    {
        string previousSelectedId = _selectedCraftBase?.Id ?? string.Empty;
        CraftBaseOptions.Clear();
        if (_selectedCraftCategory is not null)
        {
            string query = _craftBaseSearchText.Trim();
            IEnumerable<EquipmentBaseDefinition> source = CraftCategoryBaseSource()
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

    private void NotifyCraftSelectionChanged()
    {
        OnPropertyChanged(nameof(CanConfirmCraft));
        OnPropertyChanged(nameof(HasSelectedCraftCategory));
        OnPropertyChanged(nameof(ShowCraftWeaponTypeOptions));
        OnPropertyChanged(nameof(CraftWeaponTypeLabelText));
        OnPropertyChanged(nameof(CraftBaseEmptyHint));
        OnPropertyChanged(nameof(HasCraftBaseEmpty));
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

        EquipmentInstance draft = Loadout.CreateDraft(_selectedCraftBase, EquipmentInstance.DefaultItemLevel);
        IsCraftDialogOpen = false;
        AddStatusText = $"正在打造：{draft.DisplayName}（物品等级 {draft.ItemLevel}，可在上方切换）—— 保存后才会写入装备库";
        OpenAffixEditorCore(draft, sourceInstance: null);
    }

    private void OpenVoraxDialog()
    {
        IsVoraxDialogOpen = true;
    }

    /// <summary>点击渴瘾肢体卡片：直接以默认物品等级 100 创建渴瘾装备草稿并进入打造（无需二次确认）。</summary>
    private void SelectVoraxLimb(VoraxLimbDefinition limb)
    {
        EquipmentInstance draft = Loadout.CreateVoraxDraft(limb, EquipmentInstance.DefaultItemLevel);
        IsVoraxDialogOpen = false;
        AddStatusText = $"正在打造渴瘾装备：{draft.DisplayName}（红色 · 渴瘾专属词缀库 · 可选择 1 件缝合传奇装备）—— 保存后才会写入装备库";
        OpenAffixEditorCore(draft, sourceInstance: null);
    }

    private void OpenLegendaryDialog()
    {
        _selectedLegendaryCategory = null;
        LegendarySearchText = string.Empty;
        _selectedLegendaryOption = null;
        IsLegendaryAffixTierDialogOpen = false;
        foreach (EquipmentLegendaryCategoryOptionViewModel option in LegendaryCategoryOptions)
        {
            option.IsSelected = option.Category is null;
        }

        RebuildLegendaryOptions();
        IsLegendaryDialogOpen = true;
    }

    private void CloseLegendaryDialog()
    {
        IsLegendaryAffixTierDialogOpen = false;
        IsLegendaryDialogOpen = false;
    }

    private void SelectLegendaryCategory(EquipmentCategory? category)
    {
        _selectedLegendaryCategory = category;
        foreach (EquipmentLegendaryCategoryOptionViewModel option in LegendaryCategoryOptions)
        {
            option.IsSelected = option.Category == category;
        }

        RebuildLegendaryOptions();
    }

    /// <summary>传奇装备搜索输入（TextChanged 调用）：仅刷新候选列表，不回写输入框。</summary>
    public void SetLegendarySearchInput(string? text)
    {
        string raw = text ?? string.Empty;
        if (string.Equals(_legendarySearchText, raw, StringComparison.Ordinal))
        {
            return;
        }

        _legendarySearchText = raw;
        RebuildLegendaryOptions();
    }

    private void RebuildLegendaryOptions()
    {
        LegendaryOptions.Clear();
        IEnumerable<LegendaryEquipmentDefinition> source = _selectedLegendaryCategory is { } category
            ? _legendaryDatabase.ByCategory(category)
            : _legendaryDatabase.Items;
        string query = _legendarySearchText.Trim();
        if (query.Length > 0)
        {
            string[] terms = query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (string term in terms)
            {
                source = source.Where(item =>
                    item.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || item.TypeName.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || item.CategoryName.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || item.Affixes.Any(a => a.T1.Text.Contains(term, StringComparison.OrdinalIgnoreCase)
                                             || a.T0.Text.Contains(term, StringComparison.OrdinalIgnoreCase))
                    || item.Placeholders.Any(p => p.Contains(term, StringComparison.OrdinalIgnoreCase)));
            }
        }

        // 所有装备选择列表统一按物品需求等级倒序排列（需求等级相同保持原库顺序）
        foreach (LegendaryEquipmentDefinition item in source.OrderByDescending(d => d.RequiredLevel))
        {
            LegendaryOptions.Add(new EquipmentLegendaryOptionViewModel(item, SelectLegendaryOption));
        }

        OnPropertyChanged(nameof(LegendaryCountText));
        OnPropertyChanged(nameof(LegendaryEmptyHint));
        OnPropertyChanged(nameof(HasLegendaryEmpty));
    }

    /// <summary>点击传奇装备卡片：直接按默认 T1 普通档加入装备库，关闭选装备弹窗并打开逐条词缀阶级弹窗。</summary>
    private void SelectLegendaryOption(EquipmentLegendaryOptionViewModel option)
    {
        _selectedLegendaryOption = option;
        AddLegendaryToLibrary(option.Definition);
    }

    private void AddLegendaryToLibrary(LegendaryEquipmentDefinition definition)
    {
        try
        {
            EquipmentInstance saved = Loadout.AddLegendary(definition, LegendaryAffixTier.NormalTier);
            bool autoEquipped = Loadout.EquipAutoIfSlotEmpty(saved.InstanceId);
            AddStatusText = autoEquipped
                ? $"已加入并自动装备传奇装备：{saved.DisplayName}（默认 T1 普通档，可在「词缀阶级」中逐条修改 T1 / T0）"
                : $"已加入传奇装备：{saved.DisplayName}（默认 T1 普通档，可在「词缀阶级」中逐条修改 T1 / T0）→ 装备库（对应部位已有装备，未替换）";
            IsLegendaryDialogOpen = false;
            RefreshAll();
            OpenLegendaryAffixTierEditor(saved);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            AddStatusText = $"无法加入传奇装备「{definition.Name}」：{ex.Message}";
        }
    }

    /// <summary>打开指定传奇装备的逐条词缀阶级编辑弹窗（装备库卡片「词缀阶级」按钮或入库后直接调用）。</summary>
    public void OpenLegendaryAffixTierEditor(EquipmentInstance instance)
    {
        ArgumentNullException.ThrowIfNull(instance);
        if (!instance.IsLegendary)
        {
            return;
        }

        _editingLegendaryInstance = instance;
        IsLegendaryDialogOpen = false;
        RebuildLegendaryEntryTierRows();
        OnPropertyChanged(nameof(EditingLegendaryInstance));
        OnPropertyChanged(nameof(LegendaryAffixTierDialogTitle));
        OnPropertyChanged(nameof(LegendaryAffixTierSummaryText));
        IsLegendaryAffixTierDialogOpen = true;
    }

    private void CloseLegendaryAffixTierDialog()
    {
        IsLegendaryAffixTierDialogOpen = false;
        _editingLegendaryInstance = null;
        OnPropertyChanged(nameof(EditingLegendaryInstance));
        OnPropertyChanged(nameof(LegendaryAffixTierSummaryText));
        RefreshAll();
    }

    private void RebuildLegendaryEntryTierRows()
    {
        LegendaryEntryTierRows.Clear();
        EquipmentInstance? inst = _editingLegendaryInstance;
        if (inst?.Legendary is not { } legendary)
        {
            return;
        }

        for (int i = 0; i < legendary.Entries.Count; i++)
        {
            EquipmentLegendaryEntryTierRowViewModel row = new(
                i,
                legendary.Entries[i],
                inst.LegendaryEntryTierAt(i),
                OnLegendaryEntryTierSelected,
                inst.LegendaryEntryRollValuesAt(i),
                OnLegendaryEntryRollChanged,
                inst.LegendaryEntryChoiceIndexAt(i),
                OnLegendaryEntryChoiceChanged);
            LegendaryEntryTierRows.Add(row);
        }
    }

    private void OnLegendaryEntryTierSelected(EquipmentLegendaryEntryTierRowViewModel row, LegendaryEntryTierOptionViewModel option)
    {
        EquipmentInstance? inst = _editingLegendaryInstance;
        if (inst is null || !inst.SetLegendaryEntryTier(row.EntryIndex, option.Tier))
        {
            return;
        }

        row.Refresh(option.Tier, inst.LegendaryEntryRollValuesAt(row.EntryIndex), inst.LegendaryEntryChoiceIndexAt(row.EntryIndex));
        OnPropertyChanged(nameof(LegendaryAffixTierSummaryText));
        AddStatusText = $"已调整 {inst.DisplayName} 词缀 {row.EntryIndex + 1} 阶级为 {option.Label}（roll 重置为该档位满值，可继续调整）";
        RefreshAll();
    }

    private void OnLegendaryEntryRollChanged(EquipmentLegendaryEntryTierRowViewModel row, EquipmentAffixRollFieldViewModel field)
    {
        EquipmentInstance? inst = _editingLegendaryInstance;
        if (inst is null || !inst.SetLegendaryEntryRoll(row.EntryIndex, field.RangeIndex, field.SelectedValue))
        {
            return;
        }

        row.Refresh(inst.LegendaryEntryTierAt(row.EntryIndex), inst.LegendaryEntryRollValuesAt(row.EntryIndex), inst.LegendaryEntryChoiceIndexAt(row.EntryIndex));
        OnPropertyChanged(nameof(LegendaryAffixTierSummaryText));
        AddStatusText = $"已调整 {inst.DisplayName} 词条 {row.EntryIndex + 1} roll 值（{field.LabelText}）为 {EquipmentAffixRange.FormatNumber(field.SelectedValue)}";
        RefreshAll();
    }

    private void OnLegendaryEntryChoiceChanged(EquipmentLegendaryEntryTierRowViewModel row, LegendaryEntryChoiceOptionViewModel choice)
    {
        EquipmentInstance? inst = _editingLegendaryInstance;
        if (inst is null || !inst.SetLegendaryEntryChoice(row.EntryIndex, choice.Index))
        {
            return;
        }

        row.Refresh(inst.LegendaryEntryTierAt(row.EntryIndex), inst.LegendaryEntryRollValuesAt(row.EntryIndex), inst.LegendaryEntryChoiceIndexAt(row.EntryIndex));
        OnPropertyChanged(nameof(LegendaryAffixTierSummaryText));
        AddStatusText = $"已调整 {inst.DisplayName} 词条 {row.EntryIndex + 1} 候选词缀为 {inst.LegendaryAffixLines[row.EntryIndex]}";
        RefreshAll();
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
                && option.Instance?.Definition.Category == EquipmentCategory.TwoHand
                && Loadout.GetEquipped(EquipmentLoadout.Weapon2Slot) is { } off
                && EquipmentLoadout.IsWeaponCategory(off.Definition.Category);
            if (Loadout.Equip(option.InstanceId, row.SlotIndex))
            {
                bool dualWieldingSame = ReferenceEquals(Loadout.GetEquipped(EquipmentLoadout.Weapon1Slot), Loadout.GetEquipped(EquipmentLoadout.Weapon2Slot))
                    && Loadout.GetEquipped(EquipmentLoadout.Weapon1Slot) is not null;
                AddStatusText = $"已装备 {row.Label}：{Loadout.GetEquipped(row.SlotIndex)?.DisplayName}"
                    + (offHandHadWeapon ? "（双手武器已自动卸下武器2的武器，装备仍保留在装备库）" : string.Empty)
                    + (dualWieldingSame ? "（武器1与武器2双持同一把单手武器，词缀按两把计算）" : string.Empty);
            }
            else if (option.Instance is { } inst && Loadout.IsBlockedByTwoHandRule(row.SlotIndex, inst.Definition.Category))
            {
                AddStatusText = "无法装备：" + EquipmentLoadout.TwoHandWeapon2RestrictionText;
            }
        }

        RefreshAll();
    }

    /// <summary>关闭全部装备弹窗并从共享 <see cref="Loadout"/> 刷新槽位与装备库列表（导入配置后调用）。</summary>
    public void ReloadFromState()
    {
        IsCraftDialogOpen = false;
        IsLegendaryDialogOpen = false;
        IsLegendaryAffixTierDialogOpen = false;
        IsVoraxDialogOpen = false;
        IsAffixEditorOpen = false;
        IsRemarkDialogOpen = false;
        _editingRemarkInstance = null;
        RefreshAll();
        AddStatusText = $"已载入装备库 {Loadout.Library.Count} 件，已穿戴 {Loadout.EquippedCount} 件。";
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
                onEditLegendaryTiers: item => OpenLegendaryAffixTierEditor(item.Instance),
                onEquip: item =>
                {
                    bool offHandHadWeapon = Loadout.GetEquipped(EquipmentLoadout.Weapon2Slot) is { } off
                        && (EquipmentLoadout.IsWeaponCategory(off.Definition.Category)
                            || off.Definition.Category == EquipmentCategory.Shield);
                    if (Loadout.EquipAuto(item.Instance.InstanceId))
                    {
                        bool isTwoHandInMain = ReferenceEquals(Loadout.GetEquipped(EquipmentLoadout.Weapon1Slot), item.Instance)
                            && item.Instance.Definition.Category == EquipmentCategory.TwoHand;
                        bool dualWieldingSame = ReferenceEquals(Loadout.GetEquipped(EquipmentLoadout.Weapon1Slot), item.Instance)
                            && ReferenceEquals(Loadout.GetEquipped(EquipmentLoadout.Weapon2Slot), item.Instance);
                        AddStatusText = $"已装备：{item.Name}（{item.TypeName}）"
                            + (isTwoHandInMain && offHandHadWeapon ? "；双手武器已自动卸下武器2的装备（仍保留在装备库）" : string.Empty)
                            + (dualWieldingSame ? "（已双持同一把单手武器，词缀按两把计算）" : string.Empty);
                    }
                    else if (Loadout.HasTwoHandInWeapon1
                        && (EquipmentLoadout.IsWeaponCategory(item.Instance.Definition.Category)
                            || item.Instance.Definition.Category == EquipmentCategory.Shield))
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
                    _libraryCollapsed.Remove(item.Instance.InstanceId);
                    AddStatusText = $"已从装备库移除：{item.Name}";
                    RefreshAll();
                },
                onOpenRemarkDialog: item => OpenRemarkDialog(item.Instance),
                isExpanded: !_libraryCollapsed.TryGetValue(instance.InstanceId, out bool collapsed) || !collapsed,
                onExpandedChanged: (item, expanded) =>
                {
                    if (expanded)
                    {
                        _libraryCollapsed.Remove(item.Instance.InstanceId);
                    }
                    else
                    {
                        _libraryCollapsed[item.Instance.InstanceId] = true;
                    }

                    OnPropertyChanged(nameof(LibraryExpandAllText));
                }));
        }

        OnPropertyChanged(nameof(LibraryCountText));
        OnPropertyChanged(nameof(EquippedCountText));
        OnPropertyChanged(nameof(HasLibraryItems));
        OnPropertyChanged(nameof(ShowLibraryEmpty));
        OnPropertyChanged(nameof(LibraryExpandAllText));
        _equipmentChanged?.Invoke();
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
            : $"{label}：{instance.DisplayName}{(instance.HasRemarkName ? $"（原名：{instance.DefaultDisplayName}）" : string.Empty)}（{instance.Rarity.DisplayName()}装备 · {instance.Definition.CategoryName} · {instance.Definition.Name}）\n{EquipmentFormatHelper.FullAffixText(instance)}";
    }

    public EquipmentInstance? Instance { get; }

    public string? InstanceId { get; }

    public string ItemName { get; }

    /// <summary>槽位前缀（如 <c>武器1: </c>），以下拉项浅灰色显示，装备名另按品质着色。</summary>
    public string LabelPrefix { get; }

    public string CategoryName { get; }

    public bool HasItem => Instance is not null;

    public string RarityText => Instance is null ? string.Empty : Instance.Rarity.DisplayName() + "装备";

    /// <summary>槽位下拉项图标（按传奇 / 渴瘾 / 基底顺序取图；保持源图比例）。</summary>
    public ImageSource? IconSource => AssetImages.EquipmentIcon(Instance);

    public bool HasIcon => IconSource is not null;

    public string OptionSubtitle => Instance is null ? "未装备" : $"{RarityText} · {CategoryName}";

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
    private bool _isSelectionEnabled = true;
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

    /// <summary>槽位下拉框是否可选：武器1装备双手武器时「武器2」整槽禁用（不能携带任何装备）。</summary>
    public bool IsSelectionEnabled
    {
        get => _isSelectionEnabled;
        private set => SetProperty(ref _isSelectionEnabled, value);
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
            // 装备穿戴后仍保留在装备库中，CandidatesForSlot 已包含当前槽位已装备实例，直接取候选即可且不重复
            foreach (EquipmentInstance instance in loadout.CandidatesForSlot(SlotIndex))
            {
                list.Add(new EquipmentSlotOptionViewModel(Label, instance));
            }

            EquipmentInstance? equipped = loadout.GetEquipped(SlotIndex);
            Options = list;
            SelectedOption = list.FirstOrDefault(o => o.InstanceId == equipped?.InstanceId) ?? list[0];
            string restriction = SlotIndex == EquipmentLoadout.Weapon2Slot && loadout.HasTwoHandInWeapon1
                ? "双手武器占用：武器2不可选，不能携带任何装备"
                : string.Empty;
            IsSelectionEnabled = restriction.Length == 0;
            if (restriction.Length == 0 && loadout.HasEquippedVorax
                && loadout.Library.Any(i => i.IsVorax
                    && EquipmentLoadout.IsCategoryAllowed(SlotIndex, i.Definition.Category)
                    && loadout.IsBlockedByVoraxRule(i, SlotIndex)))
            {
                restriction = EquipmentLoadout.VoraxRestrictionText;
            }

            RestrictionHintText = restriction;
        }
        finally
        {
            _isRefreshing = false;
        }
    }
}

/// <summary>中间「装备库」的一张物品卡片：可展开（显示品质 / 类型 / 物品等级胶囊、词缀计数与词缀摘要）或收起（只显示名称与四个功能按钮）。</summary>
public sealed class EquipmentLibraryItemViewModel : ObservableObject
{
    private readonly Action<EquipmentLibraryItemViewModel, bool>? _onExpandedChanged;
    private bool _isExpanded;

    public EquipmentLibraryItemViewModel(
        EquipmentInstance instance,
        Action<EquipmentLibraryItemViewModel> onEditAffix,
        Action<EquipmentLibraryItemViewModel> onEditLegendaryTiers,
        Action<EquipmentLibraryItemViewModel> onEquip,
        Action<EquipmentLibraryItemViewModel> onRemove,
        bool isExpanded = true,
        Action<EquipmentLibraryItemViewModel, bool>? onExpandedChanged = null,
        Action<EquipmentLibraryItemViewModel>? onOpenRemarkDialog = null)
    {
        Instance = instance;
        _isExpanded = isExpanded;
        _onExpandedChanged = onExpandedChanged;
        EditAffixCommand = new RelayCommand(() => onEditAffix(this));
        EditLegendaryTiersCommand = new RelayCommand(() => onEditLegendaryTiers(this));
        EquipCommand = new RelayCommand(() => onEquip(this));
        RemoveCommand = new RelayCommand(() => onRemove(this));
        ToggleExpandCommand = new RelayCommand(() => IsExpanded = !IsExpanded);
        OpenRemarkDialogCommand = new RelayCommand(() => onOpenRemarkDialog?.Invoke(this));
    }

    public EquipmentInstance Instance { get; }

    /// <summary>卡片是否展开：true = 显示完整详情（胶囊、词缀计数、词缀摘要与底部按钮行）；false = 收起，只显示名称与四个功能按钮。</summary>
    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            if (SetProperty(ref _isExpanded, value))
            {
                OnPropertyChanged(nameof(IsCollapsed));
                OnPropertyChanged(nameof(ShowOriginalName));
                _onExpandedChanged?.Invoke(this, value);
            }
        }
    }

    /// <summary>卡片是否收起（<see cref="IsExpanded"/> 取反）。</summary>
    public bool IsCollapsed => !_isExpanded;

    /// <summary>点击卡片左侧箭头 / 卡片按钮切换展开与收起。</summary>
    public RelayCommand ToggleExpandCommand { get; }

    public ImageSource? IconSource => AssetImages.EquipmentIcon(Instance);

    public string Name => Instance.DisplayName;

    /// <summary>是否已设置备注名（名称旁显示原名提示）。</summary>
    public bool HasRemarkName => Instance.HasRemarkName;

    /// <summary>名称旁的原名提示文本（仅设置了备注名且卡片展开时显示）。</summary>
    public string OriginalNameText => $"原：{Instance.DefaultDisplayName}";

    public bool ShowOriginalName => IsExpanded && Instance.HasRemarkName;

    public string NameColorHex => Instance.Rarity.ColorHex();

    public SolidColorBrush NameBrush => EquipmentBrushHelper.FromHex(NameColorHex);

    public string RarityBadgeText => Instance.Rarity.DisplayName();

    public SolidColorBrush RarityBrush => NameBrush;

    public string TypeName => Instance.Base.TypeName;

    public string CategoryName => Instance.Base.CategoryName;

    public bool IsLegendary => Instance.IsLegendary;

    public bool IsCrafted => !Instance.IsLegendary;

    public string ItemLevelText => Instance.Legendary is { } legendary
        ? $"需求等级 {legendary.RequiredLevel}"
        : $"物品等级 {Instance.ItemLevel}";

    public string LegendaryAffixCountText => Instance.Legendary is { } legendary
        ? $"传奇词缀 {legendary.AffixCount} 条 · 档位 {Instance.LegendaryTierSummary}"
        : string.Empty;

    public string BaseAffixCountText => $"基础 {Instance.BaseAffixCount}/{Instance.MaxBaseAffixCount}";

    public string PrefixCountText => $"前缀 {Instance.PrefixCount}/3";

    public string SuffixCountText => $"后缀 {Instance.SuffixCount}/3";

    public string PinnacleCountText => $"至臻 {Instance.PinnacleCount}/2";

    public string AdvancedCountText => $"进阶 {Instance.AdvancedCount}/2";

    public string AffixSummary => EquipmentFormatHelper.ShortAffixText(Instance);

    public string ToolTipText => $"{Name}{(HasRemarkName ? $"（原名：{Instance.DefaultDisplayName}）" : string.Empty)}（{CategoryName} · {TypeName}）\n{EquipmentFormatHelper.FullAffixText(Instance)}";

    public string InstanceTag => $"#{Instance.InstanceId.TrimStart('e')}";

    public RelayCommand EditAffixCommand { get; }

    public RelayCommand EditLegendaryTiersCommand { get; }

    /// <summary>打开备注名弹窗（在「词缀 / 词缀阶级」按钮右侧）。</summary>
    public RelayCommand OpenRemarkDialogCommand { get; }

    public RelayCommand EquipCommand { get; }

    public RelayCommand RemoveCommand { get; }
}

/// <summary>新增打造弹窗第 1 步的类型选项（11 个装备大类）。</summary>
public sealed class EquipmentCraftTypeOptionViewModel : ObservableObject
{
    private bool _isSelected;

    public EquipmentCraftTypeOptionViewModel(EquipmentCategory category, Action<EquipmentCategory> onSelect)
    {
        Category = category;
        Name = category.DisplayName();
        SelectCommand = new RelayCommand(() => onSelect(category));
    }

    public EquipmentCategory Category { get; }

    public string Name { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public RelayCommand SelectCommand { get; }
}

/// <summary>新增打造弹窗第 1 步的二级武器类型选项（仅单手 / 双手；<see cref="TypeId"/> 为 null 表示「全部」）。</summary>
public sealed class EquipmentCraftWeaponTypeOptionViewModel : ObservableObject
{
    private bool _isSelected;

    public EquipmentCraftWeaponTypeOptionViewModel(string? typeId, string name, Action<string?> onSelect)
    {
        TypeId = typeId;
        Name = name;
        SelectCommand = new RelayCommand(() => onSelect(TypeId));
    }

    public string? TypeId { get; }

    public string Name { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public RelayCommand SelectCommand { get; }
}

/// <summary>新增渴瘾装备弹窗中的一件渴瘾肢体选项（10 件，各自带专属词缀库与可缝合传奇清单）。</summary>
public sealed class EquipmentVoraxLimbOptionViewModel : ObservableObject
{
    private bool _isSelected;

    public EquipmentVoraxLimbOptionViewModel(VoraxLimbDefinition limb, Action<VoraxLimbDefinition> onSelect)
    {
        Limb = limb ?? throw new ArgumentNullException(nameof(limb));
        SelectCommand = new RelayCommand(() => onSelect(limb));
    }

    public VoraxLimbDefinition Limb { get; }

    public ImageSource? IconSource => AssetImages.VoraxLimbIcon(Limb.IconFileName);

    public string Name => Limb.Name;

    public string CategoryName => Limb.CategoryName;

    public string SlotHint => Limb.SlotHint;

    public string StitchHint => Limb.StitchHint;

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

    public ImageSource? IconSource => AssetImages.EquipmentBaseIcon(Base.IconFileName);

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

/// <summary>开始打造（词缀编辑）时物品等级下拉项（100 / 86 / 82）。</summary>
public sealed class EquipmentCraftItemLevelOptionViewModel
{
    public EquipmentCraftItemLevelOptionViewModel(int level)
    {
        Level = level;
    }

    public int Level { get; }

    public string DisplayText => Level == EquipmentInstance.PricelessItemLevel ? $"{Level} 级（珍品）" : $"{Level} 级";
}

/// <summary>新增传奇装备弹窗的大类筛选选项（第 1 项为「全部」）。</summary>
public sealed class EquipmentLegendaryCategoryOptionViewModel : ObservableObject
{
    private bool _isSelected;

    public EquipmentLegendaryCategoryOptionViewModel(EquipmentCategory? category, int itemCount, Action<EquipmentCategory?> onSelect)
    {
        Category = category;
        Name = category?.DisplayName() ?? "全部";
        CountText = $"{itemCount} 件";
        SelectCommand = new RelayCommand(() => onSelect(category));
    }

    public EquipmentCategory? Category { get; }

    public string Name { get; }

    public string CountText { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public RelayCommand SelectCommand { get; }
}

/// <summary>新增传奇装备弹窗的一张传奇装备卡片（点击后进入词缀等级 T1 / T0 选择）。</summary>
public sealed class EquipmentLegendaryOptionViewModel
{
    public EquipmentLegendaryOptionViewModel(LegendaryEquipmentDefinition definition, Action<EquipmentLegendaryOptionViewModel> onSelect)
    {
        Definition = definition ?? throw new ArgumentNullException(nameof(definition));
        SelectCommand = new RelayCommand(() => onSelect(this));
    }

    public LegendaryEquipmentDefinition Definition { get; }

    public ImageSource? IconSource => AssetImages.LegendaryEquipmentIcon(Definition.IconFileName);

    public string Name => Definition.Name;

    public string TypeName => Definition.TypeName;

    public string CategoryName => Definition.CategoryName;

    public string RequiredLevelText => Definition.RequiredLevelText;

    public string AffixCountText => $"固定词缀 {Definition.AffixCount} 条"
        + (Definition.ChoiceAffixCount > 0 ? $" · 候选词缀 {Definition.ChoiceAffixCount} 条" : string.Empty)
        + " · T1 / T0 可选";

    public string AffixSummary => string.Join("\n", Definition.Entries.Select(e =>
        e.Affix is not null ? e.Affix.T1.Text.Replace('\n', ' ').Trim() : e.Placeholder!.Trim()));

    public string ToolTipText
    {
        get
        {
            var lines = new List<string>
            {
                $"{Name}（{CategoryName} · {TypeName} · {RequiredLevelText}）",
                "—— 普通档 T1 词缀预览 ——",
            };
            foreach (LegendaryEquipmentEntry entry in Definition.Entries)
            {
                lines.Add(entry.Affix is not null ? entry.Affix.T1.Text : entry.Placeholder!);
            }

            lines.Add("点击卡片直接按默认 T1 普通档加入装备库；加入后可逐条修改每条词缀的 T1 / T0 阶级");
            return string.Join("\n", lines);
        }
    }

    public RelayCommand SelectCommand { get; }
}

/// <summary>传奇装备词缀等级选项（T1 普通档 / T0 侵蚀档），展示该档位下的完整固定词缀文本（供渴瘾装备缝合传奇选档使用）。</summary>
public sealed class EquipmentLegendaryTierOptionViewModel : ObservableObject
{
    private bool _isSelected;

    public EquipmentLegendaryTierOptionViewModel(
        LegendaryEquipmentDefinition definition,
        string tier,
        string title,
        string description,
        Action<EquipmentLegendaryTierOptionViewModel> onSelect)
    {
        Definition = definition ?? throw new ArgumentNullException(nameof(definition));
        Tier = tier;
        Title = title;
        Description = description;
        AffixLines = definition.Entries.Select(e =>
            e.Affix is not null ? (e.Affix.FindTier(tier) ?? e.Affix.T1).Text : e.Placeholder!).ToList();
        SelectCommand = new RelayCommand(() => onSelect(this));
    }

    public LegendaryEquipmentDefinition Definition { get; }

    public string Tier { get; }

    public string TierLabel => "T" + Tier;

    public string Title { get; }

    public string Description { get; }

    public bool IsCorroded => string.Equals(Tier, LegendaryAffixTier.CorrodedTier, StringComparison.Ordinal);

    public IReadOnlyList<string> AffixLines { get; }

    public string AffixSummary => string.Join("\n", AffixLines.Select(line => line.Replace('\n', ' ').Trim()));

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public RelayCommand SelectCommand { get; }
}

/// <summary>传奇装备单条词缀的档位下拉选项（T1 普通档 / T0 侵蚀档）。</summary>
public sealed class LegendaryEntryTierOptionViewModel
{
    public LegendaryEntryTierOptionViewModel(string tier, string label, string toolTip)
    {
        Tier = tier;
        Label = label;
        ToolTip = toolTip;
    }

    /// <summary>档位值：<c>1</c>（T1 普通）/ <c>0</c>（T0 侵蚀）。</summary>
    public string Tier { get; }

    public string Label { get; }

    public string ToolTip { get; }
}

/// <summary>传奇装备随机池词条的候选词缀选项（如独行者之靴 4 种精密光环、五芒星盘 2 种物理点伤、幻造奇美拉 65 种传奇词缀）。</summary>
public sealed class LegendaryEntryChoiceOptionViewModel
{
    public LegendaryEntryChoiceOptionViewModel(int index, string label, string toolTip)
    {
        Index = index;
        Label = label;
        ToolTip = toolTip;
    }

    public int Index { get; }

    public string Label { get; }

    public string ToolTip { get; }
}

/// <summary>传奇装备逐条词缀阶级弹窗中的一行：显示按 roll 渲染的词缀文本、T1/T0 下拉框、随机池候选词缀与数值区间 roll 下拉框及预览；无候选池的纯占位文本只读展示。</summary>
public sealed class EquipmentLegendaryEntryTierRowViewModel : ObservableObject
{
    private readonly Action<EquipmentLegendaryEntryTierRowViewModel, LegendaryEntryTierOptionViewModel> _onSelected;
    private readonly Action<EquipmentLegendaryEntryTierRowViewModel, EquipmentAffixRollFieldViewModel>? _onRollChanged;
    private readonly Action<EquipmentLegendaryEntryTierRowViewModel, LegendaryEntryChoiceOptionViewModel>? _onChoiceChanged;
    private string _text = string.Empty;
    private string _tierBadge = string.Empty;
    private SolidColorBrush _tierBadgeBrush = EquipmentBrushHelper.FromHex("#E8C478");
    private LegendaryEntryTierOptionViewModel? _selectedOption;
    private IReadOnlyList<EquipmentAffixRollFieldViewModel> _rollFields = Array.Empty<EquipmentAffixRollFieldViewModel>();
    private IReadOnlyList<LegendaryEntryChoiceOptionViewModel> _choiceOptions = Array.Empty<LegendaryEntryChoiceOptionViewModel>();
    private LegendaryEntryChoiceOptionViewModel? _selectedChoice;
    private bool _suppressCallback;

    public EquipmentLegendaryEntryTierRowViewModel(
        int entryIndex,
        LegendaryEquipmentEntry entry,
        string initialTier,
        Action<EquipmentLegendaryEntryTierRowViewModel, LegendaryEntryTierOptionViewModel> onSelected,
        IReadOnlyList<double>? initialRollValues = null,
        Action<EquipmentLegendaryEntryTierRowViewModel, EquipmentAffixRollFieldViewModel>? onRollChanged = null,
        int initialChoiceIndex = 0,
        Action<EquipmentLegendaryEntryTierRowViewModel, LegendaryEntryChoiceOptionViewModel>? onChoiceChanged = null)
    {
        EntryIndex = entryIndex;
        Entry = entry;
        HasAffix = entry.Affix is not null;
        _onSelected = onSelected;
        _onRollChanged = onRollChanged;
        _onChoiceChanged = onChoiceChanged;
        string t0ToolTip = entry.Affix is { } a ? a.T0.Text : string.Empty;
        string t1ToolTip = entry.Affix is { } a2 ? a2.T1.Text : string.Empty;
        Options = new[]
        {
            new LegendaryEntryTierOptionViewModel(LegendaryAffixTier.NormalTier, "T1 普通", t1ToolTip),
            new LegendaryEntryTierOptionViewModel(LegendaryAffixTier.CorrodedTier, "T0 侵蚀", t0ToolTip),
        };
        if (entry.Affix is { } affix)
        {
            T1Preview = "T1 普通：" + SingleLine(affix.T1.Text);
            T0Preview = "T0 侵蚀：" + SingleLine(affix.T0.Text);
        }
        else if (entry.HasChoiceOptions)
        {
            T1Preview = "T1 普通池：" + SingleLine(string.Join(" / ", entry.ChoiceOptions.Select(c => c.T1.Text)));
            T0Preview = "T0 侵蚀池：" + SingleLine(string.Join(" / ", entry.ChoiceOptions.Select(c => c.T0.Text)));
        }
        else
        {
            T1Preview = string.Empty;
            T0Preview = string.Empty;
        }

        Refresh(initialTier, initialRollValues, initialChoiceIndex);
    }

    public int EntryIndex { get; }

    public LegendaryEquipmentEntry Entry { get; }

    public string SlotLabel => $"词条 {EntryIndex + 1}";

    public bool HasAffix { get; }

    public bool HasTierSelection => HasAffix || Entry.HasChoiceOptions;

    public bool IsPlaceholder => !HasTierSelection;

    public IReadOnlyList<LegendaryEntryTierOptionViewModel> Options { get; }

    /// <summary>当前档位各波动数值区间的 roll 值选择项（固定值与纯文本词缀为空）。</summary>
    public IReadOnlyList<EquipmentAffixRollFieldViewModel> RollFields
    {
        get => _rollFields;
        private set
        {
            if (SetProperty(ref _rollFields, value))
            {
                OnPropertyChanged(nameof(HasRollFields));
                OnPropertyChanged(nameof(HasAnyRollOptions));
            }
        }
    }

    public bool HasRollFields => RollFields.Count > 0;

    /// <summary>随机池候选词缀下拉项（独行者之靴随机精密光环、五芒星盘点伤、幻造奇美拉传奇词缀等）；非随机池词条为空。</summary>
    public IReadOnlyList<LegendaryEntryChoiceOptionViewModel> ChoiceOptions
    {
        get => _choiceOptions;
        private set
        {
            if (SetProperty(ref _choiceOptions, value))
            {
                OnPropertyChanged(nameof(HasChoices));
                OnPropertyChanged(nameof(HasAnyRollOptions));
            }
        }
    }

    public bool HasChoices => ChoiceOptions.Count > 0;

    public bool HasAnyRollOptions => HasRollFields || HasChoices;

    public LegendaryEntryChoiceOptionViewModel? SelectedChoice
    {
        get => _selectedChoice;
        set
        {
            if (!SetProperty(ref _selectedChoice, value))
            {
                return;
            }

            if (!_suppressCallback && value is not null)
            {
                _onChoiceChanged?.Invoke(this, value);
            }
        }
    }

    public string T1Preview { get; }

    public string T0Preview { get; }

    public string Text
    {
        get => _text;
        private set => SetProperty(ref _text, value);
    }

    public string TierBadge
    {
        get => _tierBadge;
        private set
        {
            if (SetProperty(ref _tierBadge, value))
            {
                OnPropertyChanged(nameof(HasTierBadge));
            }
        }
    }

    public bool HasTierBadge => !string.IsNullOrEmpty(TierBadge);

    public SolidColorBrush TierBadgeBrush
    {
        get => _tierBadgeBrush;
        private set => SetProperty(ref _tierBadgeBrush, value);
    }

    public LegendaryEntryTierOptionViewModel? SelectedOption
    {
        get => _selectedOption;
        set
        {
            if (!SetProperty(ref _selectedOption, value))
            {
                return;
            }

            if (!_suppressCallback && value is not null)
            {
                _onSelected(this, value);
            }
        }
    }

    /// <summary>根据实例当前档位、roll 值与随机池选中项刷新本行显示文本、下拉框与选中状态（不触发回写回调）。</summary>
    public void Refresh(string tier, IReadOnlyList<double>? rollValues = null, int choiceIndex = 0)
    {
        _suppressCallback = true;
        try
        {
            string effectiveTier = string.IsNullOrEmpty(tier) ? LegendaryAffixTier.NormalTier : tier;
            LegendaryAffixTier? currentTier = null;
            if (Entry.Affix is { } affix)
            {
                currentTier = affix.FindTier(effectiveTier) ?? affix.T1;
                ChoiceOptions = Array.Empty<LegendaryEntryChoiceOptionViewModel>();
                SelectedChoice = null;
            }
            else if (Entry.HasChoiceOptions)
            {
                int idx = Math.Clamp(choiceIndex, 0, Entry.ChoiceOptions.Count - 1);
                currentTier = Entry.ChoiceOptions[idx].FindTier(effectiveTier) ?? Entry.ChoiceOptions[idx].T1;
                var choices = new List<LegendaryEntryChoiceOptionViewModel>(Entry.ChoiceOptions.Count);
                for (int i = 0; i < Entry.ChoiceOptions.Count; i++)
                {
                    LegendaryAffixTier itemTier = Entry.ChoiceOptions[i].FindTier(effectiveTier) ?? Entry.ChoiceOptions[i].T1;
                    string label = i == idx ? itemTier.TextForValues(rollValues) : itemTier.TextForValues(null);
                    choices.Add(new LegendaryEntryChoiceOptionViewModel(i, label, label));
                }

                ChoiceOptions = choices;
                SelectedChoice = choices[idx];
            }
            else
            {
                ChoiceOptions = Array.Empty<LegendaryEntryChoiceOptionViewModel>();
                SelectedChoice = null;
            }

            Text = currentTier is not null ? currentTier.TextForValues(rollValues) : Entry.Placeholder!;
            TierBadge = HasTierSelection ? "T" + effectiveTier : string.Empty;
            TierBadgeBrush = EquipmentBrushHelper.FromHex(
                string.Equals(effectiveTier, LegendaryAffixTier.CorrodedTier, StringComparison.Ordinal) ? "#C478F2" : "#E8C478");
            SelectedOption = Options[string.Equals(effectiveTier, LegendaryAffixTier.CorrodedTier, StringComparison.Ordinal) ? 1 : 0];
            RollFields = BuildRollFields(currentTier, rollValues);
        }
        finally
        {
            _suppressCallback = false;
        }
    }

    private IReadOnlyList<EquipmentAffixRollFieldViewModel> BuildRollFields(LegendaryAffixTier? tier, IReadOnlyList<double>? rollValues)
    {
        if (tier is null)
        {
            return Array.Empty<EquipmentAffixRollFieldViewModel>();
        }

        var fields = new List<EquipmentAffixRollFieldViewModel>();
        for (int i = 0; i < tier.Ranges.Count; i++)
        {
            EquipmentAffixRange range = tier.Ranges[i];
            if (!range.HasRange)
            {
                continue;
            }

            double initial = rollValues is not null && i < rollValues.Count ? rollValues[i] : range.Max;
            EquipmentAffixRollFieldViewModel? field = null;
            field = new EquipmentAffixRollFieldViewModel(range, i, initial, (_, _) =>
            {
                if (!_suppressCallback)
                {
                    _onRollChanged?.Invoke(this, field!);
                }
            });
            fields.Add(field);
        }

        return fields;
    }

    private static string SingleLine(string text) => text.Replace('\n', ' ').Trim();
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

/// <summary>装备页「查看明细」弹窗中的一条词缀行（词条位标签 + 档位徽标 + 生效文本）。</summary>
public sealed class EquipmentDetailLineViewModel
{
    public EquipmentDetailLineViewModel(string slotLabel, string? tierBadge, string? text)
    {
        SlotLabel = slotLabel ?? string.Empty;
        TierBadge = tierBadge ?? string.Empty;
        Text = text ?? string.Empty;
    }

    public string SlotLabel { get; }

    public string TierBadge { get; }

    public bool HasTierBadge => TierBadge.Length > 0;

    public string Text { get; }
}

/// <summary>装备页「查看明细」弹窗中的一件已装备装备（槽位 + 名称 + 品质 / 类型副标题 + 词缀行列表）。</summary>
public sealed class EquipmentDetailGroupViewModel
{
    public EquipmentDetailGroupViewModel(
        string slotLabel,
        string itemName,
        string subtitle,
        string accentHex,
        IReadOnlyList<EquipmentDetailLineViewModel> lines)
    {
        SlotLabel = slotLabel;
        ItemName = itemName;
        Subtitle = subtitle;
        AccentHex = accentHex;
        NameBrush = EquipmentBrushHelper.FromHex(accentHex);
        Lines = lines;
    }

    public string SlotLabel { get; }

    public string ItemName { get; }

    public string Subtitle { get; }

    public string AccentHex { get; }

    public SolidColorBrush NameBrush { get; }

    public IReadOnlyList<EquipmentDetailLineViewModel> Lines { get; }

    public bool HasLines => Lines.Count > 0;

    public string EmptyText => "（无词缀）";
}

internal static class EquipmentFormatHelper
{
    public static string ShortAffixText(EquipmentInstance instance)
    {
        if (instance.Legendary is { } legendary)
        {
            var legendaryLines = instance.LegendaryAffixLines.Select(SingleLine).ToList();
            return legendaryLines.Count == 0 ? "（无词缀）" : string.Join("\n", legendaryLines);
        }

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
        if (instance.Legendary is { } legendary)
        {
            var legendaryLines = new List<string>
            {
                $"装备名称：{instance.DisplayName}{(instance.HasRemarkName ? $"（原名：{legendary.Name}）" : string.Empty)}（{legendary.CategoryName} · {legendary.TypeName} · {legendary.RequiredLevelText}）",
                "品质：传奇（词缀档位可逐条调整）",
                $"—— 传奇词缀（档位分布：{instance.LegendaryTierSummary}）——",
            };
            for (int i = 0; i < instance.LegendaryAffixLines.Count; i++)
            {
                string label = instance.LegendaryEntryTierLabelAt(i);
                string line = instance.LegendaryAffixLines[i];
                legendaryLines.Add(string.IsNullOrEmpty(label) ? line : $"[{label}] {line}");
            }
            return string.Join("\n", legendaryLines);
        }

        var lines = new List<string>
        {
            $"装备名称：{instance.DisplayName}{(instance.HasRemarkName ? $"（原名：{instance.DefaultDisplayName}）" : string.Empty)}（{instance.Base.CategoryName} · {instance.Base.TypeName} · {instance.Base.RequiredLevelText}）",
            instance.IsVorax
                ? $"品质：渴瘾（红色 · 渴瘾专属词缀库 · 最多同时穿戴 1 件）· 缝合传奇：{(instance.StitchedLegendary is { } stitched ? $"{stitched.Name}（{instance.StitchedLegendaryTierLabel}）" : "未选择")}"
                : $"品质：{instance.Rarity.DisplayName()}",
            instance.IsPriceless
                ? $"物品等级：{instance.ItemLevel}（珍品：可选至臻词缀，最多 2 条基础词条）"
                : $"物品等级：{instance.ItemLevel}（非珍品：不可选基础词条与至臻词缀）",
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

        if (instance.MaxBaseAffixCount > 0)
        {
            lines.Add($"—— 基础词条 {instance.BaseAffixCount}/{instance.MaxBaseAffixCount} ——");
            for (int i = 0; i < instance.MaxBaseAffixCount; i++)
            {
                EquipmentAffixChoice? b = instance.BaseAffixes[i];
                lines.Add($"基础词条 {i + 1}：{(b is null ? "（空）" : SingleLine(b.DisplayText))}");
            }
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
