using System.Windows.Input;
using System.Windows.Media;
using TorchlightBuild.App.Services;
using TorchlightBuild.Core.Memories;

namespace TorchlightBuild.App.ViewModels;

/// <summary>追忆稀有度按钮：稀有（紫）/ 卓越（金）/ 至臻（红）；追忆等级与稀有度绑定（30 / 40 / 50）。</summary>
public sealed class MemoryRarityOptionViewModel : ObservableObject
{
    private bool _isSelected;

    public MemoryRarityOptionViewModel(MemoryRarity rarity, Action<MemoryRarityOptionViewModel> onSelect)
    {
        Rarity = rarity;
        Label = rarity.DisplayName();
        ColorBrush = ToBrush(rarity.ColorHex());
        SelectCommand = new RelayCommand(() => onSelect(this));
    }

    public MemoryRarity Rarity { get; }

    public string Label { get; }

    /// <summary>稀有度颜色（紫 / 金 / 红）。</summary>
    public Brush ColorBrush { get; }

    /// <summary>悬停提示：稀有 + 颜色 + 绑定的追忆等级（不可修改）。</summary>
    public string ToolTipText => $"{Label}（{Rarity.ColorName()}）· 追忆等级 {Rarity.MaxLevel()} 级（不可修改）";

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public ICommand SelectCommand { get; }

    internal static Brush ToBrush(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)!);
        brush.Freeze();
        return brush;
    }
}

/// <summary>追忆词条位的一个可选 roll 值（例如区间 2~4 中的 2 / 3 / 4）。</summary>
public sealed class MemoryRollOptionViewModel
{
    public MemoryRollOptionViewModel(double value, string label)
    {
        Value = value;
        Label = label;
    }

    /// <summary>该 roll 值对应的数值。</summary>
    public double Value { get; }

    /// <summary>下拉框显示文本（整数不带小数点）。</summary>
    public string Label { get; }
}

/// <summary>固有词缀 T 阶下拉选项（如 T1 / T2 / T3）。</summary>
public sealed class MemoryTierOptionViewModel
{
    public MemoryTierOptionViewModel(int tierIndex, string label, string toolTip)
    {
        TierIndex = tierIndex;
        Label = label;
        ToolTip = toolTip;
    }

    public int TierIndex { get; }

    public string Label { get; }

    public string ToolTip { get; }
}

/// <summary>
/// 追忆上的一个词条位（基础 / 固有 1 / 固有 2 / 随机 1 / 随机 2）：
/// 显示已选词缀的名称、效果文本与档位徽标；点击打开候选列表，可清除；
/// 多档固有词缀可在 T 阶下拉框选择档位（T1 ~ T3），区间型词缀可在可选 roll 值中选择具体数值。
/// </summary>
public sealed class MemoryAffixSlotViewModel : ObservableObject
{
    private readonly Action<MemoryAffixSlotViewModel, double> _onRollSelected;
    private readonly Action<MemoryAffixSlotViewModel, int> _onTierSelected;

    private bool _hasSelection;
    private string _name = "未选择";
    private string _detail = string.Empty;
    private string _badge = string.Empty;
    private IReadOnlyList<MemoryTierOptionViewModel> _tierOptions = Array.Empty<MemoryTierOptionViewModel>();
    private MemoryTierOptionViewModel? _selectedTier;
    private bool _suppressTierCallback;
    private MemoryAffixTier? _rollTier;
    private IReadOnlyList<MemoryRollOptionViewModel> _rollOptions = Array.Empty<MemoryRollOptionViewModel>();
    private MemoryRollOptionViewModel? _selectedRoll;
    private string _rollRangeText = string.Empty;
    private bool _suppressRollCallback;

    public MemoryAffixSlotViewModel(
        MemoryAffixSlot slot,
        int index,
        Action<MemoryAffixSlotViewModel> onOpen,
        Action<MemoryAffixSlotViewModel> onClear,
        Action<MemoryAffixSlotViewModel, double> onRollSelected,
        Action<MemoryAffixSlotViewModel, int> onTierSelected)
    {
        _onRollSelected = onRollSelected;
        _onTierSelected = onTierSelected;
        Slot = slot;
        Index = index;
        SlotLabel = slot switch
        {
            MemoryAffixSlot.Base => "基础",
            MemoryAffixSlot.Inherent => $"固有 {index + 1}",
            MemoryAffixSlot.Random => $"随机 {index + 1}",
            _ => slot.ShortLabel(),
        };
        OpenCommand = new RelayCommand(() => onOpen(this));
        ClearCommand = new RelayCommand(() => onClear(this));
    }

    public MemoryAffixSlot Slot { get; }

    /// <summary>同一词条位里的序号（基础恒为 0；固有 / 随机为 0 或 1）。</summary>
    public int Index { get; }

    public string SlotLabel { get; }

    public ICommand OpenCommand { get; }

    public ICommand ClearCommand { get; }

    public bool HasSelection
    {
        get => _hasSelection;
        private set
        {
            if (SetProperty(ref _hasSelection, value))
            {
                OnPropertyChanged(nameof(IsEmpty));
                OnPropertyChanged(nameof(HasTierSelection));
                OnPropertyChanged(nameof(ShowBadge));
            }
        }
    }

    public bool IsEmpty => !_hasSelection;

    /// <summary>词缀名称；未选择时为「未选择」。</summary>
    public string Name
    {
        get => _name;
        private set => SetProperty(ref _name, value);
    }

    /// <summary>词缀效果文本（当前档位），例如 <c>+(38-42)% 暴击伤害</c>。</summary>
    public string Detail
    {
        get => _detail;
        private set => SetProperty(ref _detail, value);
    }

    /// <summary>档位徽标：基础词条为「17 档」，固有 / 随机为「T1」等；未选择时为空。</summary>
    public string Badge
    {
        get => _badge;
        private set
        {
            if (SetProperty(ref _badge, value))
            {
                OnPropertyChanged(nameof(HasBadge));
                OnPropertyChanged(nameof(ShowBadge));
            }
        }
    }

    public bool HasBadge => !string.IsNullOrEmpty(_badge);

    /// <summary>是否在右侧 T 阶下拉框中展示档位（有多档可切换的固有词缀显示下拉框时隐藏静态徽标，避免重复）。</summary>
    public bool ShowBadge => HasBadge && !HasTierSelection;

    /// <summary>是否显示 T 阶选择下拉框：仅有多于 1 个档位的固有词缀显示（基础词条随稀有度、单档固有固定徽标）。</summary>
    public bool HasTierSelection => Slot == MemoryAffixSlot.Inherent && HasSelection && _tierOptions.Count > 1;

    /// <summary>可选 T 阶列表（如 T1 / T2 / T3）。</summary>
    public IReadOnlyList<MemoryTierOptionViewModel> TierOptions
    {
        get => _tierOptions;
        private set
        {
            if (SetProperty(ref _tierOptions, value))
            {
                OnPropertyChanged(nameof(HasTierSelection));
                OnPropertyChanged(nameof(ShowBadge));
            }
        }
    }

    /// <summary>当前选中的 T 阶（双向绑定到下拉框）。</summary>
    public MemoryTierOptionViewModel? SelectedTier
    {
        get => _selectedTier;
        set
        {
            if (!SetProperty(ref _selectedTier, value))
            {
                return;
            }

            if (!_suppressTierCallback && value is not null)
            {
                _onTierSelected(this, value.TierIndex);
            }
        }
    }

    /// <summary>当前词缀是否为区间型（可选 roll 值）。</summary>
    public bool HasRoll
    {
        get => _rollOptions.Count > 0;
    }

    /// <summary>当前档位可选的全部 roll 值（由小到大）。</summary>
    public IReadOnlyList<MemoryRollOptionViewModel> RollOptions
    {
        get => _rollOptions;
        private set
        {
            if (SetProperty(ref _rollOptions, value))
            {
                OnPropertyChanged(nameof(HasRoll));
            }
        }
    }

    /// <summary>当前选中的 roll 值（双向绑定到下拉框）。</summary>
    public MemoryRollOptionViewModel? SelectedRoll
    {
        get => _selectedRoll;
        set
        {
            if (!SetProperty(ref _selectedRoll, value))
            {
                return;
            }

            if (!_suppressRollCallback && value is not null)
            {
                _onRollSelected(this, value.Value);
            }
        }
    }

    /// <summary>roll 区间文案，例如「2 ~ 4」；固定值词缀为空。</summary>
    public string RollRangeText
    {
        get => _rollRangeText;
        private set => SetProperty(ref _rollRangeText, value);
    }

    public void Update(
        string? name,
        string? detail,
        string? badge,
        MemoryAffixTier? tier = null,
        double? rollValue = null,
        IReadOnlyList<MemoryAffixTier>? tierChoices = null,
        int selectedTierIndex = 0)
    {
        HasSelection = name is not null;
        Name = name ?? "未选择";
        Detail = detail ?? string.Empty;
        Badge = badge ?? string.Empty;

        _suppressTierCallback = true;
        try
        {
            if (Slot != MemoryAffixSlot.Inherent || name is null || tierChoices is null || tierChoices.Count == 0)
            {
                TierOptions = Array.Empty<MemoryTierOptionViewModel>();
                SelectedTier = null;
            }
            else
            {
                TierOptions = tierChoices
                    .Select((t, i) => new MemoryTierOptionViewModel(i, "T" + t.Label, $"档位 T{t.Label}：{t.Text}"))
                    .ToList();
                SelectedTier = _tierOptions.FirstOrDefault(o => o.TierIndex == selectedTierIndex) ?? _tierOptions[0];
            }
        }
        finally
        {
            _suppressTierCallback = false;
        }

        OnPropertyChanged(nameof(HasTierSelection));
        OnPropertyChanged(nameof(ShowBadge));

        _suppressRollCallback = true;
        try
        {
            if (tier is null || !tier.HasRange)
            {
                _rollTier = null;
                RollOptions = Array.Empty<MemoryRollOptionViewModel>();
                SelectedRoll = null;
                RollRangeText = string.Empty;
                return;
            }

            if (!ReferenceEquals(_rollTier, tier))
            {
                _rollTier = tier;
                RollOptions = tier.RollValues()
                    .Select(value => new MemoryRollOptionViewModel(value, MemoryAffixTier.FormatNumber(value)))
                    .ToList();
            }

            RollRangeText = $"{MemoryAffixTier.FormatNumber(tier.Min!.Value)} ~ {MemoryAffixTier.FormatNumber(tier.Max!.Value)}";
            double target = rollValue ?? tier.Max!.Value;
            SelectedRoll = _rollOptions.FirstOrDefault(o => Math.Abs(o.Value - target) < 1e-6)
                ?? _rollOptions[^1];
        }
        finally
        {
            _suppressRollCallback = false;
        }
    }
}

/// <summary>追忆词条选择器里的一个候选词缀（来自当前追忆该词条位的词缀池，按标签过滤）。</summary>
public sealed class MemoryPickerCandidateViewModel
{
    public MemoryPickerCandidateViewModel(MemoryAffixDefinition definition, Action<MemoryAffixDefinition> onPick)
    {
        Definition = definition;
        Name = definition.Name;
        SampleText = definition.TextAt(0);
        Badge = definition.Slot == MemoryAffixSlot.Base ? string.Empty : "T" + definition.TierAt(0).Label;
        SelectCommand = new RelayCommand(() => onPick(definition));
    }

    public MemoryAffixDefinition Definition { get; }

    public string Name { get; }

    /// <summary>最优档位下的效果文本（选择后默认按该档上限计）。</summary>
    public string SampleText { get; }

    public string Badge { get; }

    public ICommand SelectCommand { get; }
}

/// <summary>
/// 追忆编辑弹窗：点击追忆图标后打开，编辑该追忆的稀有度（追忆等级随稀有度自动绑定且不可修改）、词条位与词缀 / roll 值。
/// 所有修改直接写回 <see cref="MemoryState"/>，再通过 <c>onChanged</c> 通知角色页与计算页刷新。
/// </summary>
public sealed class MemoryEditorViewModel : ObservableObject
{
    private readonly Action _onChanged;

    private MemoryState? _memory;
    private MemoryDefinition? _definition;
    private bool _isOpen;
    private bool _isPickerOpen;
    private string _pickerTitle = string.Empty;
    private IReadOnlyList<MemoryPickerCandidateViewModel> _pickerCandidates = Array.Empty<MemoryPickerCandidateViewModel>();
    private MemoryAffixSlot _pickerSlot;
    private int _pickerIndex;
    private string _traitBonusText = string.Empty;
    private bool _hasTraitLevelBonus;

    public MemoryEditorViewModel(Action onChanged)
    {
        _onChanged = onChanged;

        RarityOptions = MemoryRarities.All
            .Select(r => new MemoryRarityOptionViewModel(r, OnRaritySelected))
            .ToList();

        var affixSlots = new List<MemoryAffixSlotViewModel>();
        foreach (MemoryAffixSlot slot in MemoryAffixSlots.All)
        {
            for (int i = 0; i < slot.SlotCount(); i++)
            {
                affixSlots.Add(new MemoryAffixSlotViewModel(slot, i, OpenPicker, OnClearAffix, OnRollSelected, OnTierSelected));
            }
        }

        AffixSlots = affixSlots;
        ClosePickerCommand = new RelayCommand(() => IsPickerOpen = false);
        CloseCommand = new RelayCommand(Close);
    }

    /// <summary>追忆全名（本源的追忆 / 守己的追忆 / 奋进的追忆）。</summary>
    public string Title => _definition?.Name ?? string.Empty;

    /// <summary>追忆图标。</summary>
    public ImageSource? Icon => AssetImages.MemoryIcon(_definition?.Icon);

    /// <summary>三档稀有度按钮（稀有 / 卓越 / 至臻）。</summary>
    public IReadOnlyList<MemoryRarityOptionViewModel> RarityOptions { get; }

    /// <summary>五个词条位：基础 1 + 固有 2 + 随机 2。</summary>
    public IReadOnlyList<MemoryAffixSlotViewModel> AffixSlots { get; }

    /// <summary>追忆等级：由稀有度决定（稀有 30 / 卓越 40 / 至臻 50），只读不可修改。</summary>
    public int Level => _memory?.Level ?? MemoryRarity.Rare.MaxLevel();

    /// <summary>等级只读文案，例如「30 级」。</summary>
    public string LevelText => _memory is null ? string.Empty : $"{_memory.Level} 级";

    /// <summary>追忆等级带来的特性等级加成说明（30 / 50 级各 +1）。</summary>
    public string TraitBonusText
    {
        get => _traitBonusText;
        private set => SetProperty(ref _traitBonusText, value);
    }

    public bool HasTraitLevelBonus
    {
        get => _hasTraitLevelBonus;
        private set => SetProperty(ref _hasTraitLevelBonus, value);
    }

    /// <summary>编辑弹窗是否打开（角色页遮罩层可见性绑定）。</summary>
    public bool IsOpen
    {
        get => _isOpen;
        private set => SetProperty(ref _isOpen, value);
    }

    /// <summary>词缀选择器是否展开。</summary>
    public bool IsPickerOpen
    {
        get => _isPickerOpen;
        set => SetProperty(ref _isPickerOpen, value);
    }

    public string PickerTitle
    {
        get => _pickerTitle;
        private set => SetProperty(ref _pickerTitle, value);
    }

    public IReadOnlyList<MemoryPickerCandidateViewModel> PickerCandidates
    {
        get => _pickerCandidates;
        private set => SetProperty(ref _pickerCandidates, value);
    }

    public ICommand ClosePickerCommand { get; }

    /// <summary>关闭编辑弹窗（保留已做的修改）。</summary>
    public ICommand CloseCommand { get; }

    /// <summary>切换到指定追忆（槽位 0 传入 null，面板隐藏/置空）。</summary>
    public void Load(MemoryState? memory, MemoryDefinition? definition)
    {
        _memory = memory;
        _definition = definition;
        IsPickerOpen = false;
        Refresh();
    }

    /// <summary>打开编辑弹窗（需先 <see cref="Load"/> 指定追忆）。</summary>
    public void Open()
    {
        if (_memory is null || _definition is null)
        {
            return;
        }

        IsPickerOpen = false;
        Refresh();
        IsOpen = true;
    }

    /// <summary>关闭编辑弹窗（同时收起词缀选择器）。</summary>
    public void Close()
    {
        IsPickerOpen = false;
        IsOpen = false;
    }

    /// <summary>按当前 <see cref="MemoryState"/> 刷新全部显示。</summary>
    public void Refresh()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Icon));

        if (_memory is null || _definition is null)
        {
            TraitBonusText = string.Empty;
            HasTraitLevelBonus = false;
            OnPropertyChanged(nameof(Level));
            OnPropertyChanged(nameof(LevelText));
            return;
        }

        MemoryState memory = _memory;
        foreach (MemoryRarityOptionViewModel option in RarityOptions)
        {
            option.IsSelected = option.Rarity == memory.Rarity;
        }

        OnPropertyChanged(nameof(Level));
        OnPropertyChanged(nameof(LevelText));

        int fromLevel = memory.TraitLevelBonusFromLevel;
        int fromAffix = memory.TraitLevelFlat;
        int total = memory.TraitLevelBonus;
        TraitBonusText = total <= 0
            ? "该追忆不提供特性等级加成"
            : fromAffix > 0
                ? $"对应特性等级 +{total}（追忆等级 {memory.Level} 级 +{fromLevel}、词条 +{fromAffix}）"
                : $"对应特性等级 +{total}（追忆等级 {memory.Level} 级 +{fromLevel}）";
        HasTraitLevelBonus = total > 0;

        foreach (MemoryAffixSlotViewModel slot in AffixSlots)
        {
            if (slot.Slot == MemoryAffixSlot.Base)
            {
                MemoryAffixRef? affix = memory.BaseAffix;
                slot.Update(
                    affix?.Definition.Name,
                    affix is null ? null : memory.BaseAffixText,
                    affix is null ? null : memory.BaseAffixTierLabel,
                    affix?.Tier,
                    affix?.Value);
            }
            else
            {
                MemoryAffixRef? affix = memory.GetAffix(slot.Slot, slot.Index);
                bool canPickTier = slot.Slot == MemoryAffixSlot.Inherent;
                slot.Update(
                    affix?.Definition.Name,
                    affix is null ? null : memory.EffectiveAffixDisplayText(affix),
                    affix?.TierBadge,
                    affix?.Tier,
                    affix?.Value,
                    canPickTier ? affix?.Definition.Tiers : null,
                    affix?.TierIndex ?? 0);
            }
        }
    }

    private void OnRaritySelected(MemoryRarityOptionViewModel option)
    {
        if (_memory is null)
        {
            return;
        }

        // 追忆等级与稀有度绑定且不可修改（稀有 30 / 卓越 40 / 至臻 50）：设置稀有度即自动变为对应等级
        _memory.SetRarity(option.Rarity);
        Refresh();
        _onChanged();
    }

    private void OnRollSelected(MemoryAffixSlotViewModel slot, double value)
    {
        if (_memory is null)
        {
            return;
        }

        MemoryAffixRef? affix = _memory.GetAffix(slot.Slot, slot.Index);
        if (affix is null)
        {
            return;
        }

        _memory.SetAffixRoll(slot.Slot, slot.Index, affix.Tier.RatioForValue(value));
        Refresh();
        _onChanged();
    }

    private void OnTierSelected(MemoryAffixSlotViewModel slot, int tierIndex)
    {
        if (_memory is null)
        {
            return;
        }

        _memory.SetAffixTier(slot.Slot, slot.Index, tierIndex);
        Refresh();
        _onChanged();
    }

    private void OpenPicker(MemoryAffixSlotViewModel slot)
    {
        if (_memory is null || _definition is null)
        {
            return;
        }

        _pickerSlot = slot.Slot;
        _pickerIndex = slot.Index;
        PickerTitle = $"选择词缀 · {_definition.Name} · {slot.SlotLabel}";
        // 按标签过滤：只用词缀库中同时带 { 追忆, 追忆名, 词条位 } 标签的词缀
        PickerCandidates = _definition.Eligible(_pickerSlot)
            .Select(definition => new MemoryPickerCandidateViewModel(definition, OnCandidatePicked))
            .ToList();
        IsPickerOpen = true;
    }

    private void OnCandidatePicked(MemoryAffixDefinition definition)
    {
        if (_memory is null)
        {
            return;
        }

        _memory.SetAffix(_pickerSlot, _pickerIndex, definition);
        IsPickerOpen = false;
        Refresh();
        _onChanged();
    }

    private void OnClearAffix(MemoryAffixSlotViewModel slot)
    {
        if (_memory is null || !slot.HasSelection)
        {
            return;
        }

        _memory.SetAffix(slot.Slot, slot.Index, null);
        Refresh();
        _onChanged();
    }
}
