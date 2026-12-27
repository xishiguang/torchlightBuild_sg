using System.Windows.Media;
using TorchlightBuild.App.Services;
using TorchlightBuild.Core;
using TorchlightBuild.Core.Divinities;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 「神格」页：安装 / 移除一枚冥王的神格（每名角色最多 1 枚），并为完整神格的 3 个孔位
/// 从冥王神格词缀库（116 条冥王天赋点）中选择词缀。
/// <para>
/// 新增流程：点击「新增冥王神格」→ 在弹窗选择审判 / 侵染 / 放逐 → 确认后安装 → 自动打开孔位 1 的词缀选择。
/// 本页只维护神格与词缀选择，不参与伤害 / 生存计算。
/// </para>
/// </summary>
public sealed class DivinityViewModel : ObservableObject
{
    private readonly BuildState _state;
    private readonly NetherKingDivinityDatabase _database;
    private readonly IReadOnlyList<DivinityTypeOptionViewModel> _typeOptions;

    private IReadOnlyList<DivinitySlotViewModel> _slots;
    private DivinityTypeOptionViewModel? _selectedTypeOption;
    private DivinityKindFilterOptionViewModel _selectedKindFilter;
    private IReadOnlyList<DivinityAffixOptionViewModel> _affixOptions;

    private bool _isTypeDialogOpen;
    private bool _isAffixPickerOpen;
    private int _activeSlotIndex = -1;
    private string _affixQuery = string.Empty;
    private string _statusText = "尚未安装冥王神格。点击「新增冥王神格」从词缀库开始配置。";

    public DivinityViewModel(BuildState state)
        : this(state, NetherKingDivinityDatabase.Default)
    {
    }

    public DivinityViewModel(BuildState state, NetherKingDivinityDatabase database)
    {
        _state = state ?? throw new ArgumentNullException(nameof(state));
        _database = database ?? throw new ArgumentNullException(nameof(database));

        _typeOptions = _database.Types
            .Select(type => new DivinityTypeOptionViewModel(type, SelectType))
            .ToList();
        _selectedTypeOption = _typeOptions.FirstOrDefault();
        if (_selectedTypeOption is not null)
        {
            _selectedTypeOption.IsSelected = true;
        }

        var filters = CreateKindFilters();
        KindFilters = filters;
        _selectedKindFilter = filters[0];
        _selectedKindFilter.IsSelected = true;
        _affixOptions = BuildAffixOptions();

        _slots = Array.Empty<DivinitySlotViewModel>();
        OpenTypeDialogCommand = new RelayCommand(OpenTypeDialog, () => !HasInstalled);
        CloseTypeDialogCommand = new RelayCommand(() => IsTypeDialogOpen = false);
        ConfirmAddCommand = new RelayCommand(ConfirmAdd, () => _selectedTypeOption is not null);
        RemoveDivinityCommand = new RelayCommand(RemoveDivinity, () => HasInstalled);
        CloseAffixPickerCommand = new RelayCommand(() => IsAffixPickerOpen = false);
        ClearActiveSlotCommand = new RelayCommand(ClearActiveSlot, () => ActiveSlotHasAffix);

        Refresh();
    }

    // ==================== 页头 / 已安装神格 ====================

    /// <summary>当前安装的冥王神格；未安装为 <c>null</c>。</summary>
    public NetherKingDivinityInstance? Installed => _state.Divinities.Installed;

    /// <summary>是否已安装冥王神格。</summary>
    public bool HasInstalled => Installed is not null;

    /// <summary>是否显示「尚未安装」空态。</summary>
    public bool ShowEmpty => !HasInstalled;

    /// <summary>已安装神格的类型名称。</summary>
    public string InstalledTypeName => Installed?.DisplayName ?? "未安装冥王神格";

    /// <summary>已安装神格的简称（审判 / 侵染 / 放逐）。</summary>
    public string InstalledShortName => Installed?.Type.ShortName ?? string.Empty;

    /// <summary>已安装神格的主效果说明。</summary>
    public string InstalledDescription => Installed?.Type.Description ?? string.Empty;

    /// <summary>已安装神格的图标。</summary>
    public ImageSource? InstalledIcon => Installed is null ? null : AssetImages.DivinityIcon(Installed.Type.Icon);

    /// <summary>已安装神格的关键词。</summary>
    public IReadOnlyList<string> InstalledKeywords => Installed?.Type.Keywords ?? Array.Empty<string>();

    /// <summary>已安装神格的附加效果（目前仅「放逐」有 10 条）。</summary>
    public IReadOnlyList<NetherKingDivinityEffect> InstalledEffects => Installed?.Type.Effects ?? Array.Empty<NetherKingDivinityEffect>();

    /// <summary>是否显示放逐效果列表。</summary>
    public bool ShowInstalledEffects => InstalledEffects.Count > 0;

    /// <summary>已安装神格的悬停说明（主效果 + 放逐分支）。</summary>
    public string InstalledToolTipText
    {
        get
        {
            if (Installed is null)
            {
                return "尚未安装冥王神格";
            }

            var lines = new List<string>
            {
                Installed.Type.Name,
                Installed.Type.Description,
            };
            if (Installed.Type.Effects.Count > 0)
            {
                lines.Add(string.Empty);
                lines.Add("—— 放逐效果 ——");
                foreach (NetherKingDivinityEffect effect in Installed.Type.Effects)
                {
                    lines.Add($"{effect.Name}：{effect.Text.Replace('\n', ' ')}");
                }
            }

            return string.Join("\n", lines);
        }
    }

    /// <summary>当前神格的 3 个孔位（未安装时为空）。</summary>
    public IReadOnlyList<DivinitySlotViewModel> Slots
    {
        get => _slots;
        private set => SetProperty(ref _slots, value);
    }

    /// <summary>已写入孔位数量展示（如「已写入 1 / 3 孔位」）。</summary>
    public string SlotSummaryText => HasInstalled
        ? $"已写入 {_state.Divinities.FilledCount} / {_state.Divinities.SlotCount} 孔位"
        : "未安装";

    /// <summary>操作反馈文案。</summary>
    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    /// <summary>冥王神格词缀库总条数。</summary>
    public string LibrarySummaryText => $"词缀库 {_database.AffixCount} 条";

    /// <summary>冥王神格词缀库分类统计。</summary>
    public string LibraryBreakdownText
    {
        get
        {
            IReadOnlyList<NetherKingDivinityAffixDefinition> all = _database.Affixes;
            return "小型 " + all.Count(a => a.Kind == NetherKingDivinityAffixKind.Small)
                + " · 中型 " + all.Count(a => a.Kind == NetherKingDivinityAffixKind.Medium)
                + " · 传奇中型 " + all.Count(a => a.Kind == NetherKingDivinityAffixKind.LegendaryMedium)
                + " · 至臻 " + all.Count(a => a.Kind == NetherKingDivinityAffixKind.Pinnacle);
        }
    }

    // ==================== 新增神格弹窗 ====================

    /// <summary>三种完整神格（审判 / 侵染 / 放逐）的候选卡片。</summary>
    public IReadOnlyList<DivinityTypeOptionViewModel> TypeOptions => _typeOptions;

    /// <summary>新增神格弹窗是否打开。</summary>
    public bool IsTypeDialogOpen
    {
        get => _isTypeDialogOpen;
        set => SetProperty(ref _isTypeDialogOpen, value);
    }

    /// <summary>新增神格弹窗当前选中的类型。</summary>
    public DivinityTypeOptionViewModel? SelectedTypeOption
    {
        get => _selectedTypeOption;
        private set
        {
            if (SetProperty(ref _selectedTypeOption, value))
            {
                OnPropertyChanged(nameof(TypeSelectionSummaryText));
                ConfirmAddCommand.RaiseCanExecuteChanged();
            }
        }
    }

    /// <summary>新增神格弹窗底部的已选类型摘要。</summary>
    public string TypeSelectionSummaryText => SelectedTypeOption is null
        ? "请选择一种冥王的神格"
        : $"已选：{SelectedTypeOption.Name}（{SelectedTypeOption.Description}）";

    public RelayCommand OpenTypeDialogCommand { get; }

    public RelayCommand CloseTypeDialogCommand { get; }

    public RelayCommand ConfirmAddCommand { get; }

    public RelayCommand RemoveDivinityCommand { get; }

    // ==================== 词缀选择弹窗 ====================

    /// <summary>词缀选择弹窗是否打开。</summary>
    public bool IsAffixPickerOpen
    {
        get => _isAffixPickerOpen;
        set => SetProperty(ref _isAffixPickerOpen, value);
    }

    /// <summary>搜索关键词（名称 / 来源 / 效果 / 分类 / 标签 / id，空格分隔多词全部命中）。</summary>
    public string AffixQuery
    {
        get => _affixQuery;
        set
        {
            if (SetProperty(ref _affixQuery, value ?? string.Empty))
            {
                ApplyAffixFilter();
            }
        }
    }

    /// <summary>分类筛选胶囊：全部 / 小型 / 中型 / 传奇中型 / 至臻。</summary>
    public IReadOnlyList<DivinityKindFilterOptionViewModel> KindFilters { get; }

    /// <summary>当前选中的分类筛选。</summary>
    public DivinityKindFilterOptionViewModel SelectedKindFilter => _selectedKindFilter;

    /// <summary>当前展示的词缀候选。</summary>
    public IReadOnlyList<DivinityAffixOptionViewModel> AffixOptions
    {
        get => _affixOptions;
        private set
        {
            if (SetProperty(ref _affixOptions, value))
            {
                OnPropertyChanged(nameof(HasNoAffixMatch));
                OnPropertyChanged(nameof(AffixCountText));
            }
        }
    }

    /// <summary>当前孔位标题（如「孔位 1」）。</summary>
    public string PickerTitleText => _activeSlotIndex >= 0 ? $"选择冥王天赋点 · 孔位 {_activeSlotIndex + 1}" : "选择冥王天赋点";

    /// <summary>当前孔位已选词缀的展示文本；未选择时为空。</summary>
    public string ActiveSlotCurrentText
    {
        get
        {
            if (Installed is null || _activeSlotIndex < 0 || _activeSlotIndex >= Installed.SlotCount)
            {
                return string.Empty;
            }

            NetherKingDivinityAffixDefinition? affix = Installed.AffixSlots[_activeSlotIndex];
            return affix is null ? string.Empty : $"{affix.KindShortName} · {affix.Text.Replace('\n', ' ')}";
        }
    }

    /// <summary>当前孔位是否已有词缀（决定「清空当前孔位」按钮是否可用）。</summary>
    public bool ActiveSlotHasAffix => Installed is not null
        && _activeSlotIndex >= 0
        && _activeSlotIndex < Installed.SlotCount
        && Installed.AffixSlots[_activeSlotIndex] is not null;

    /// <summary>当前筛选结果数量提示。</summary>
    public string AffixCountText => $"共 {_database.AffixCount} 条 · 当前 {AffixOptions.Count} 条";

    /// <summary>当前筛选结果是否为空。</summary>
    public bool HasNoAffixMatch => AffixOptions.Count == 0;

    /// <summary>空结果提示。</summary>
    public string EmptyAffixHint => $"没有匹配「{_affixQuery.Trim()}」的冥王天赋点。";

    public RelayCommand CloseAffixPickerCommand { get; }

    public RelayCommand ClearActiveSlotCommand { get; }

    // ==================== 命令实现 ====================

    private void OpenTypeDialog()
    {
        if (HasInstalled)
        {
            return;
        }

        if (SelectedTypeOption is null)
        {
            SetSelectedType(_typeOptions.FirstOrDefault());
        }

        IsTypeDialogOpen = true;
    }

    private void SelectType(DivinityTypeOptionViewModel option)
    {
        SetSelectedType(option);
    }

    private void SetSelectedType(DivinityTypeOptionViewModel? option)
    {
        foreach (DivinityTypeOptionViewModel candidate in _typeOptions)
        {
            candidate.IsSelected = ReferenceEquals(candidate, option);
        }

        SelectedTypeOption = option;
    }

    private void ConfirmAdd()
    {
        if (SelectedTypeOption is null)
        {
            return;
        }

        try
        {
            NetherKingDivinityInstance instance = _state.Divinities.Install(SelectedTypeOption.Definition);
            _state.NotifyDivinitiesChanged();
            IsTypeDialogOpen = false;
            StatusText = $"已新增：{instance.DisplayName}（完整神格 · {instance.SlotCount} 个孔位）→ 点击孔位选择冥王天赋点";
            Refresh();
            OpenAffixPicker(0);
        }
        catch (InvalidOperationException ex)
        {
            StatusText = ex.Message;
            IsTypeDialogOpen = false;
        }
    }

    private void RemoveDivinity()
    {
        if (!_state.Divinities.Remove())
        {
            return;
        }

        _state.NotifyDivinitiesChanged();
        IsAffixPickerOpen = false;
        StatusText = "已移除冥王神格。";
        Refresh();
    }

    private void SelectSlot(DivinitySlotViewModel slot) => OpenAffixPicker(slot.Index);

    private void ClearSlot(DivinitySlotViewModel slot)
    {
        if (!_state.Divinities.ClearAffix(slot.Index))
        {
            return;
        }

        _state.NotifyDivinitiesChanged();
        StatusText = $"已清空 {slot.SlotLabel} 的冥王天赋点。";
        Refresh();
    }

    private void OpenAffixPicker(int slotIndex)
    {
        if (Installed is null || slotIndex < 0 || slotIndex >= Installed.SlotCount)
        {
            return;
        }

        _activeSlotIndex = slotIndex;
        _selectedKindFilter.IsSelected = false;
        _selectedKindFilter = KindFilters[0];
        _selectedKindFilter.IsSelected = true;

        _affixQuery = string.Empty;
        OnPropertyChanged(nameof(AffixQuery));
        OnPropertyChanged(nameof(SelectedKindFilter));
        OnPropertyChanged(nameof(PickerTitleText));
        OnPropertyChanged(nameof(ActiveSlotCurrentText));
        OnPropertyChanged(nameof(ActiveSlotHasAffix));
        ClearActiveSlotCommand.RaiseCanExecuteChanged();
        ApplyAffixFilter();
        IsAffixPickerOpen = true;
    }

    private void SelectAffix(DivinityAffixOptionViewModel option)
    {
        if (Installed is null || _activeSlotIndex < 0)
        {
            return;
        }

        if (_state.Divinities.SetAffix(_activeSlotIndex, option.Definition))
        {
            _state.NotifyDivinitiesChanged();
            StatusText = $"孔位 {_activeSlotIndex + 1} 已选择：{option.KindShortName} · {option.Text.Replace('\n', ' ')}";
            Refresh();
        }

        IsAffixPickerOpen = false;
    }

    private void ClearActiveSlot()
    {
        if (Installed is null || _activeSlotIndex < 0)
        {
            return;
        }

        if (_state.Divinities.ClearAffix(_activeSlotIndex))
        {
            _state.NotifyDivinitiesChanged();
            StatusText = $"已清空孔位 {_activeSlotIndex + 1} 的冥王天赋点。";
            Refresh();
            OnPropertyChanged(nameof(ActiveSlotCurrentText));
            OnPropertyChanged(nameof(ActiveSlotHasAffix));
            ClearActiveSlotCommand.RaiseCanExecuteChanged();
        }
    }

    private void SelectKindFilter(DivinityKindFilterOptionViewModel option)
    {
        foreach (DivinityKindFilterOptionViewModel candidate in KindFilters)
        {
            candidate.IsSelected = ReferenceEquals(candidate, option);
        }

        _selectedKindFilter = option;
        OnPropertyChanged(nameof(SelectedKindFilter));
        ApplyAffixFilter();
    }

    private List<DivinityKindFilterOptionViewModel> CreateKindFilters()
    {
        var filters = new List<DivinityKindFilterOptionViewModel>
        {
            new(null, "全部", _database.AffixCount, SelectKindFilter),
        };

        foreach (NetherKingDivinityAffixKind kind in NetherKingDivinityAffixKinds.All)
        {
            filters.Add(new DivinityKindFilterOptionViewModel(
                kind,
                kind.ShortName(),
                _database.Affixes.Count(a => a.Kind == kind),
                SelectKindFilter));
        }

        return filters;
    }

    private IReadOnlyList<DivinityAffixOptionViewModel> BuildAffixOptions()
    {
        IEnumerable<NetherKingDivinityAffixDefinition> source = _selectedKindFilter.Kind is { } kind
            ? _database.Affixes.Where(a => a.Kind == kind)
            : _database.Affixes;

        string query = _affixQuery.Trim();
        if (query.Length > 0)
        {
            string[] tokens = query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (string token in tokens)
            {
                source = source.Where(a =>
                    a.Text.Contains(token, StringComparison.OrdinalIgnoreCase)
                    || a.KindName.Contains(token, StringComparison.OrdinalIgnoreCase)
                    || a.KindShortName.Contains(token, StringComparison.OrdinalIgnoreCase)
                    || a.Id.Contains(token, StringComparison.OrdinalIgnoreCase)
                    || a.Category.Contains(token, StringComparison.OrdinalIgnoreCase)
                    || a.SourceId.Contains(token, StringComparison.OrdinalIgnoreCase));
            }
        }

        return source.Select(a => new DivinityAffixOptionViewModel(a, SelectAffix)).ToList();
    }

    private void ApplyAffixFilter()
    {
        AffixOptions = BuildAffixOptions();
        OnPropertyChanged(nameof(EmptyAffixHint));
    }

    private void Refresh()
    {
        if (Installed is null)
        {
            Slots = Array.Empty<DivinitySlotViewModel>();
        }
        else
        {
            var slots = new List<DivinitySlotViewModel>(Installed.SlotCount);
            for (int i = 0; i < Installed.SlotCount; i++)
            {
                slots.Add(new DivinitySlotViewModel(i, Installed.AffixSlots[i], SelectSlot, ClearSlot));
            }

            Slots = slots;
        }

        OnPropertyChanged(nameof(Installed));
        OnPropertyChanged(nameof(HasInstalled));
        OnPropertyChanged(nameof(ShowEmpty));
        OnPropertyChanged(nameof(InstalledTypeName));
        OnPropertyChanged(nameof(InstalledShortName));
        OnPropertyChanged(nameof(InstalledDescription));
        OnPropertyChanged(nameof(InstalledIcon));
        OnPropertyChanged(nameof(InstalledKeywords));
        OnPropertyChanged(nameof(InstalledEffects));
        OnPropertyChanged(nameof(ShowInstalledEffects));
        OnPropertyChanged(nameof(InstalledToolTipText));
        OnPropertyChanged(nameof(SlotSummaryText));
        OnPropertyChanged(nameof(ActiveSlotCurrentText));
        OnPropertyChanged(nameof(ActiveSlotHasAffix));
        OpenTypeDialogCommand.RaiseCanExecuteChanged();
        RemoveDivinityCommand.RaiseCanExecuteChanged();
        ClearActiveSlotCommand.RaiseCanExecuteChanged();
    }
}

/// <summary>「新增冥王神格」弹窗中的一张类型卡片（审判 / 侵染 / 放逐）。</summary>
public sealed class DivinityTypeOptionViewModel : ObservableObject
{
    private bool _isSelected;

    public DivinityTypeOptionViewModel(NetherKingDivinityTypeDefinition definition, Action<DivinityTypeOptionViewModel> onSelect)
    {
        Definition = definition ?? throw new ArgumentNullException(nameof(definition));
        Icon = AssetImages.DivinityIcon(definition.Icon);
        SelectCommand = new RelayCommand(() => onSelect(this));
    }

    public NetherKingDivinityTypeDefinition Definition { get; }

    public string Name => Definition.Name;

    public string ShortName => Definition.ShortName;

    public string Description => Definition.Description;

    public ImageSource? Icon { get; }

    public IReadOnlyList<string> Keywords => Definition.Keywords;

    public IReadOnlyList<NetherKingDivinityEffect> Effects => Definition.Effects;

    public bool HasEffects => Effects.Count > 0;

    public string EffectCountText => Effects.Count > 0 ? $"{Effects.Count} 个放逐效果分支" : "固定神格效果";

    public string ToolTipText
    {
        get
        {
            var lines = new List<string> { Name, Description };
            foreach (NetherKingDivinityEffect effect in Effects)
            {
                lines.Add($"{effect.Name}：{effect.Text.Replace('\n', ' ')}");
            }

            return string.Join("\n", lines);
        }
    }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public RelayCommand SelectCommand { get; }
}

/// <summary>神格页中的一个孔位（0 ~ 2）：空位时提示选择，已选时展示分类与效果文本。</summary>
public sealed class DivinitySlotViewModel
{
    public DivinitySlotViewModel(
        int index,
        NetherKingDivinityAffixDefinition? affix,
        Action<DivinitySlotViewModel> onSelect,
        Action<DivinitySlotViewModel> onClear)
    {
        Index = index;
        Affix = affix;
        SelectCommand = new RelayCommand(() => onSelect(this));
        ClearCommand = new RelayCommand(() => onClear(this), () => HasAffix);
    }

    public int Index { get; }

    public int SlotNumber => Index + 1;

    public string SlotLabel => $"孔位 {Index + 1}";

    public NetherKingDivinityAffixDefinition? Affix { get; }

    public bool HasAffix => Affix is not null;

    public bool IsEmpty => Affix is null;

    public string KindName => Affix?.KindName ?? string.Empty;

    public string KindShortName => Affix?.KindShortName ?? string.Empty;

    public string Text => Affix?.Text ?? string.Empty;

    public string SelectButtonText => HasAffix ? "更换词缀" : "选择词条";

    public string ToolTipText => Affix is null
        ? $"{SlotLabel}：点击从冥王神格词缀库（116 条）选择一条冥王天赋点"
        : $"{SlotLabel}：{Affix.KindName}\n{Affix.Text}";

    public RelayCommand SelectCommand { get; }

    public RelayCommand ClearCommand { get; }
}

/// <summary>词缀选择弹窗的一个分类筛选胶囊（全部 / 小型 / 中型 / 传奇中型 / 至臻）。</summary>
public sealed class DivinityKindFilterOptionViewModel : ObservableObject
{
    private bool _isSelected;

    public DivinityKindFilterOptionViewModel(
        NetherKingDivinityAffixKind? kind,
        string name,
        int count,
        Action<DivinityKindFilterOptionViewModel> onSelect)
    {
        Kind = kind;
        Name = name;
        Count = count;
        SelectCommand = new RelayCommand(() => onSelect(this));
    }

    public NetherKingDivinityAffixKind? Kind { get; }

    public string Name { get; }

    public int Count { get; }

    public string Label => $"{Name} {Count}";

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public RelayCommand SelectCommand { get; }
}

/// <summary>词缀选择弹窗中的一条候选冥王天赋点。</summary>
public sealed class DivinityAffixOptionViewModel
{
    public DivinityAffixOptionViewModel(
        NetherKingDivinityAffixDefinition definition,
        Action<DivinityAffixOptionViewModel> onSelect)
    {
        Definition = definition ?? throw new ArgumentNullException(nameof(definition));
        SelectCommand = new RelayCommand(() => onSelect(this));
    }

    public NetherKingDivinityAffixDefinition Definition { get; }

    public string Id => Definition.Id;

    public string KindName => Definition.KindName;

    public string KindShortName => Definition.KindShortName;

    public string Text => Definition.Text;

    public string ToolTipText => $"ID：{Definition.Id}\n来源：{Definition.Category}\n{Definition.Text}";

    public RelayCommand SelectCommand { get; }
}
