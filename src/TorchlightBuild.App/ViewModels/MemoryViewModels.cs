using System.Windows.Input;
using System.Windows.Media;
using TorchlightBuild.App.Services;
using TorchlightBuild.Core.Equipment;
using TorchlightBuild.Core.Memories;

namespace TorchlightBuild.App.ViewModels;

/// <summary>追忆稀有度按钮：稀有（紫）/ 卓越（金）/ 至臻（红）；追忆等级与稀有度绑定（30 / 40 / 50）。</summary>
public sealed class MemoryRarityOptionViewModel : ObservableObject
{
    private bool _isSelected;
    private bool _isVisible = true;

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

    /// <summary>该稀有度按钮是否显示（0 号基础特性槽按词缀档位隐藏超出上限的稀有度，如 T1 隐藏至臻、T2 隐藏卓越与至臻）。</summary>
    public bool IsVisible
    {
        get => _isVisible;
        set => SetProperty(ref _isVisible, value);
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
/// 多档固有 / 随机词缀可在 T 阶下拉框选择档位（受追忆稀有度上限限制），区间型词缀可在可选 roll 值中选择具体数值。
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

    /// <summary>档位徽标：基础词条为当前稀有度「稀有 / 卓越 / 至臻」，固有 / 随机为「T1」等；未选择时为空。</summary>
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

    /// <summary>是否显示 T 阶选择下拉框：有多于 1 个可选档位的固有 / 随机词缀显示（基础词条随稀有度、单档词缀固定徽标）。</summary>
    public bool HasTierSelection => Slot is MemoryAffixSlot.Inherent or MemoryAffixSlot.Random && HasSelection && _tierOptions.Count > 1;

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
        int selectedTierIndex = 0,
        int firstAllowedTierIndex = 0)
    {
        HasSelection = name is not null;
        Name = name ?? "未选择";
        Detail = detail ?? string.Empty;
        Badge = badge ?? string.Empty;

        _suppressTierCallback = true;
        try
        {
            if (Slot is not (MemoryAffixSlot.Inherent or MemoryAffixSlot.Random)
                || name is null
                || tierChoices is null
                || tierChoices.Count == 0)
            {
                TierOptions = Array.Empty<MemoryTierOptionViewModel>();
                SelectedTier = null;
            }
            else
            {
                TierOptions = tierChoices
                    .Select((t, i) => (Tier: t, Index: i))
                    .Where(x => x.Index >= firstAllowedTierIndex)
                    .Select(x => new MemoryTierOptionViewModel(x.Index, "T" + x.Tier.Label, $"档位 T{x.Tier.Label}：{x.Tier.Text}"))
                    .ToList();
                SelectedTier = _tierOptions.FirstOrDefault(o => o.TierIndex == selectedTierIndex) ?? _tierOptions.FirstOrDefault();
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

/// <summary>追忆词条选择器里的一个候选词缀（来自当前追忆该词条位的词缀池；复苏词缀选择器改用 <see cref="RevivalAffixPickOptionViewModel"/>）。</summary>
public sealed class MemoryPickerCandidateViewModel
{
    public MemoryPickerCandidateViewModel(
        MemoryAffixDefinition definition,
        Action<MemoryAffixDefinition> onPick,
        string? occupiedSlotLabel = null,
        MemoryRarity rarity = MemoryRarity.Pinnacle)
    {
        Definition = definition;
        Name = definition.Name;
        Rarity = rarity;
        // 基础词条数值随追忆稀有度变化（稀有 / 卓越 / 至臻），候选列表按当前稀有度显示对应档位数值；
        // 固有 / 随机词条受稀有度 T 阶上限约束，默认展示该稀有度允许的最佳档（稀有 T2 / 卓越 T1 / 至臻 T0）
        DefaultTierIndex = definition.Slot == MemoryAffixSlot.Base
            ? definition.TierIndexForRarity(rarity)
            : definition.FirstAllowedTierIndexForRarity(rarity);
        SampleText = definition.TextAt(DefaultTierIndex);
        Badge = definition.Slot == MemoryAffixSlot.Base
            ? rarity.DisplayName()
            : "T" + definition.TierAt(DefaultTierIndex).Label;
        OccupiedSlotLabel = occupiedSlotLabel;
        FullText = $"{Name}：{SampleText}"
            + (definition.Slot == MemoryAffixSlot.Base
                ? string.Empty
                : $"\n{rarity.DisplayName()}品质最高 {MemoryRules.BestAllowedTierLabel(rarity)}；选中后可在词条位下拉切换允许的 T 阶")
            + (IsDuplicateBlocked ? $"\n不可重复选择：同类型词缀已选于{OccupiedSlotLabel}" : string.Empty);
        SelectCommand = new RelayCommand(() =>
        {
            if (CanPick)
            {
                onPick(definition);
            }
        });
    }

    /// <summary>原本词条位的追忆词缀定义。</summary>
    public MemoryAffixDefinition? Definition { get; }

    public string Name { get; }

    /// <summary>当前追忆稀有度下候选默认展示的档位下标（基础词条按稀有度对应档位；固有 / 随机取允许的最佳档）。</summary>
    public int DefaultTierIndex { get; }

    /// <summary>当前追忆稀有度。</summary>
    public MemoryRarity Rarity { get; }

    /// <summary>展示用效果文本：基础词条按当前稀有度对应档位显示，固有 / 随机词条取所允许的最佳档（单行省略显示）。</summary>
    public string SampleText { get; }

    /// <summary>悬停提示的完整文本（含多行原文，弥补单行省略）。</summary>
    public string FullText { get; }

    public string Badge { get; }

    /// <summary>该词缀类型已被当前追忆同一词条位类别（固有 / 随机）其他槽位占用的槽位标签（如「固有 1」「随机 2」）。</summary>
    public string? OccupiedSlotLabel { get; }

    /// <summary>已被同类别其他槽位选用：2 条固有之间、2 条随机之间不可出现两条相同类型词缀；固有与随机互不影响。</summary>
    public bool IsDuplicateBlocked => OccupiedSlotLabel is not null;

    /// <summary>是否允许选入当前槽位。</summary>
    public bool CanPick => !IsDuplicateBlocked;

    /// <summary>占用徽标文案，例如「已选于随机 1」。</summary>
    public string OccupiedBadgeText => OccupiedSlotLabel is null ? string.Empty : $"已选于{OccupiedSlotLabel}";

    public ICommand SelectCommand { get; }
}

/// <summary>复苏词缀选择卡中一个波动数值区间的 roll 值下拉项（参考装备词缀 <c>EquipmentAffixRollFieldViewModel</c>）。</summary>
public sealed class RevivalAffixRollFieldViewModel : ObservableObject
{
    private readonly Action _onRollChanged;
    private MemoryRollOptionViewModel? _selectedOption;

    public RevivalAffixRollFieldViewModel(EquipmentAffixRange range, int rangeIndex, double initialValue, Action onRollChanged)
    {
        Range = range;
        RangeIndex = rangeIndex;
        _onRollChanged = onRollChanged;
        Options = range.RollValues()
            .Select(v => new MemoryRollOptionViewModel(v, EquipmentAffixRange.FormatNumber(v)))
            .ToList();
        LabelText = range.ToString();
        ToolTipText = $"数值区间 {EquipmentAffixRange.FormatNumber(range.Min)} ~ {EquipmentAffixRange.FormatNumber(range.Max)}"
            + (range.Percent ? "%" : string.Empty)
            + $" 的 roll 值（默认满值 {EquipmentAffixRange.FormatNumber(range.Max)}）";
        double target = double.IsFinite(initialValue) ? Math.Clamp(initialValue, range.Min, range.Max) : range.Max;
        _selectedOption = Options.FirstOrDefault(o => Math.Abs(o.Value - target) < 1e-6) ?? Options.LastOrDefault();
    }

    public EquipmentAffixRange Range { get; }

    public int RangeIndex { get; }

    public IReadOnlyList<MemoryRollOptionViewModel> Options { get; }

    /// <summary>区间标签（如 <c>98-100</c>、<c>24-25%</c>、<c>-60--55%</c>），便于区分调的是哪一项数值。</summary>
    public string LabelText { get; }

    public string ToolTipText { get; }

    public double SelectedValue => _selectedOption?.Value ?? Range.Max;

    public MemoryRollOptionViewModel? SelectedOption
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
                _onRollChanged();
            }
        }
    }
}

/// <summary>
/// 追忆复苏词缀选择器里的一条候选卡片（参考装备词缀选择 <c>EquipmentAffixPickOptionViewModel</c>）：
/// 同一类词条的不同 T 阶合并为一张卡，卡上下拉选 T 阶（下拉项展示该 T 阶效果文本），选定 T 阶后右侧可选各波动区间的 roll 值
/// （默认满值，切换 T 阶时保持原 roll 品质比例），下方实时预览按当前 T 阶与 roll 值渲染的效果文本，点「选择」入槽。
/// 若打开时该族已是当前追忆所选，自动回填当前档位与当前 roll 值。
/// </summary>
public sealed class RevivalAffixPickOptionViewModel : ObservableObject
{
    private readonly Action<MemoryRevivalAffixDefinition, IReadOnlyList<double>> _onSelect;
    private MemoryTierOptionViewModel? _selectedTierOption;
    private IReadOnlyList<RevivalAffixRollFieldViewModel> _rollFields = Array.Empty<RevivalAffixRollFieldViewModel>();

    public RevivalAffixPickOptionViewModel(
        MemoryRevivalAffixGroup group,
        Action<MemoryRevivalAffixDefinition, IReadOnlyList<double>> onSelect,
        string? initialTierId = null,
        IReadOnlyList<double>? initialRollValues = null)
    {
        Group = group ?? throw new ArgumentNullException(nameof(group));
        _onSelect = onSelect ?? throw new ArgumentNullException(nameof(onSelect));

        TierOptions = group.Tiers
            .Select((t, i) => new MemoryTierOptionViewModel(
                i,
                $"{t.TierLabel} · {t.EffectText.Replace('\n', ' ')}",
                $"{t.TierLabel}\n{t.EffectText}"))
            .ToList();

        int initialIndex = 0;
        if (!string.IsNullOrEmpty(initialTierId))
        {
            int found = group.Tiers.ToList().FindIndex(t => string.Equals(t.Id, initialTierId, StringComparison.Ordinal));
            if (found >= 0)
            {
                initialIndex = found;
            }
        }

        _selectedTierOption = TierOptions[initialIndex];
        _rollFields = BuildRollFields(SelectedTier, initialRollValues);

        SelectCommand = new RelayCommand(() => _onSelect(SelectedTier, CurrentRollValues()));
    }

    public MemoryRevivalAffixGroup Group { get; }

    public string Name => Group.Name;

    public string TypeBadge => Group.Type;

    public bool IsHeroSpecific => Group.IsHeroSpecific;

    public string HeroLimitation => Group.HeroLimitation;

    /// <summary>T 阶下拉选项（<see cref="MemoryTierOptionViewModel.TierIndex"/> 为组内档位下标）。</summary>
    public IReadOnlyList<MemoryTierOptionViewModel> TierOptions { get; }

    /// <summary>是否显示 T 阶下拉框：多档词缀显示下拉，单档词缀（特殊随机 T0）显示名称文本。</summary>
    public bool ShowTierSelector => TierOptions.Count > 1;

    public MemoryTierOptionViewModel? SelectedTierOption
    {
        get => _selectedTierOption;
        set
        {
            if (ReferenceEquals(_selectedTierOption, value) || value is null)
            {
                return;
            }

            // 切 T 阶前先用旧档位区间与当前 roll 值记录各区间品质比例（与 MemoryState.SetAffixTier 一致）
            IReadOnlyList<EquipmentAffixRange> previousRanges = _lastRollRanges ?? Array.Empty<EquipmentAffixRange>();
            var ratioByIndex = new Dictionary<int, double>();
            foreach (RevivalAffixRollFieldViewModel field in _rollFields)
            {
                if (field.RangeIndex < previousRanges.Count)
                {
                    ratioByIndex[field.RangeIndex] = previousRanges[field.RangeIndex].RatioForValue(field.SelectedValue);
                }
            }

            if (!SetProperty(ref _selectedTierOption, value))
            {
                return;
            }

            IReadOnlyList<EquipmentAffixRange> newRanges = SelectedTier.Ranges;
            var nextValues = newRanges.Select(r => r.Max).ToArray();
            foreach ((int index, double ratio) in ratioByIndex)
            {
                if (index < newRanges.Count && newRanges[index].HasRange)
                {
                    nextValues[index] = newRanges[index].ValueAt(ratio);
                }
            }

            RollFields = BuildRollFields(SelectedTier, nextValues);
            NotifySelectionChanged();
        }
    }

    public MemoryRevivalAffixDefinition SelectedTier
        => Group.Tiers[Math.Clamp(_selectedTierOption?.TierIndex ?? 0, 0, Group.TierCount - 1)];

    public IReadOnlyList<RevivalAffixRollFieldViewModel> RollFields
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

    private IReadOnlyList<EquipmentAffixRange>? _lastRollRanges;

    public bool HasRollFields => RollFields.Count > 0;

    /// <summary>按当前选定 T 阶与 roll 值实时渲染的效果文本（单行预览）。</summary>
    public string SelectedTierText => SelectedTier.EffectTextForRolls(CurrentRollValues()).Replace('\n', ' ');

    public string MetaText
    {
        get
        {
            string tierPart = Group.TierCount > 1
                ? $"{Group.TierCount} 个 T 阶可选（{string.Join(" / ", Group.Tiers.Select(t => t.TierLabel))}）"
                : $"{SelectedTier.TierLabel} 单档";
            string rollPart = HasRollFields ? " · 右侧调 roll 值（默认满值）" : " · 无数值区间";
            string limitPart = IsHeroSpecific ? $" · 仅限 {HeroLimitation}" : string.Empty;
            return tierPart + rollPart + limitPart;
        }
    }

    public string FullToolTip
    {
        get
        {
            string effect = SelectedTier.EffectTextForRolls(CurrentRollValues());
            string limit = IsHeroSpecific ? $"\n仅限 {HeroLimitation} 生效并使用" : string.Empty;
            return $"{Name}（{TypeBadge} · {SelectedTier.TierLabel}）\n{effect}{limit}\n三个英雄追忆中仅一件可装配复苏词缀（最多生效一条）";
        }
    }

    public string SelectButtonToolTip => $"按当前选定的 {SelectedTier.TierLabel} 档位与所选 roll 值装配该复苏词缀（自动替换其它追忆上已装的复苏词缀）";

    public ICommand SelectCommand { get; }

    private void NotifySelectionChanged()
    {
        OnPropertyChanged(nameof(SelectedTier));
        OnPropertyChanged(nameof(SelectedTierText));
        OnPropertyChanged(nameof(MetaText));
        OnPropertyChanged(nameof(FullToolTip));
        OnPropertyChanged(nameof(SelectButtonToolTip));
    }

    private double[] CurrentRollValues()
    {
        var values = SelectedTier.Ranges.Select(r => r.Max).ToArray();
        foreach (RevivalAffixRollFieldViewModel field in RollFields)
        {
            if (field.RangeIndex < values.Length)
            {
                values[field.RangeIndex] = field.SelectedValue;
            }
        }

        return values;
    }

    private IReadOnlyList<RevivalAffixRollFieldViewModel> BuildRollFields(
        MemoryRevivalAffixDefinition tier,
        IReadOnlyList<double>? initialValues)
    {
        IReadOnlyList<EquipmentAffixRange> ranges = tier.Ranges;
        _lastRollRanges = ranges;
        var fields = new List<RevivalAffixRollFieldViewModel>();
        for (int i = 0; i < ranges.Count; i++)
        {
            EquipmentAffixRange range = ranges[i];
            if (!range.HasRange)
            {
                continue;
            }

            double initial = initialValues is not null && i < initialValues.Count
                ? initialValues[i]
                : range.Max;
            fields.Add(new RevivalAffixRollFieldViewModel(range, i, initial, NotifySelectionChanged));
        }

        return fields;
    }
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
    private MemoryLoadout? _loadout;
    private MemoryKind? _kind;
    private bool _isOpen;
    private bool _isPickerOpen;
    private string _pickerTitle = string.Empty;
    private IReadOnlyList<object> _pickerCandidates = Array.Empty<object>();
    private MemoryAffixSlot _pickerSlot;
    private int _pickerIndex;
    private string _heroName = string.Empty;
    private string _baseTraitName = string.Empty;
    private string _traitBonusText = string.Empty;
    private bool _hasTraitLevelBonus;
    private string _revivalAffixName = "未选择";
    private string _revivalAffixDetail = string.Empty;
    private string _revivalAffixBadge = string.Empty;
    private bool _hasRevivalAffix;
    private bool _canSelectRevivalAffix = true;
    private string _revivalAffixHint = string.Empty;
    private bool _hasBaseAttributeBonus20;
    private bool _canSelectBaseAttributeBonus;
    private string _allowedRarityHint = string.Empty;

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
        ClosePickerCommand = new RelayCommand(() =>
        {
            IsPickerOpen = false;
        });
        OpenRevivalPickerCommand = new RelayCommand(OpenRevivalPicker);
        ClearRevivalAffixCommand = new RelayCommand(OnClearRevivalAffix);
        ToggleBaseAttributeBonusCommand = new RelayCommand(OnToggleBaseAttributeBonus);
        CloseCommand = new RelayCommand(Close);
    }

    /// <summary>追忆全名（本源的追忆 / 守己的追忆 / 奋进的追忆）。</summary>
    public string Title => _definition?.Name ?? string.Empty;

    /// <summary>追忆图标。</summary>
    public ImageSource? Icon => AssetImages.MemoryIcon(_definition?.Icon);

    /// <summary>三档稀有度按钮（稀有 / 卓越 / 至臻；0 号基础特性槽按词缀档位隐藏超出上限的按钮）。</summary>
    public IReadOnlyList<MemoryRarityOptionViewModel> RarityOptions { get; }

    /// <summary>0 号基础特性槽的稀有度上限说明（对应词缀描述；常规槽位为空）。</summary>
    public string AllowedRarityHint
    {
        get => _allowedRarityHint;
        private set => SetProperty(ref _allowedRarityHint, value);
    }

    public bool HasAllowedRarityHint => AllowedRarityHint.Length > 0;

    private string _tierRuleHint = string.Empty;

    /// <summary>当前稀有度下的词缀 T 阶上限说明（稀有最高 T2 / 卓越最高 T1 / 至臻最高 T0）。</summary>
    public string TierRuleHint
    {
        get => _tierRuleHint;
        private set => SetProperty(ref _tierRuleHint, value);
    }

    /// <summary>五个词条位：基础 1 + 固有 2 + 随机 2。</summary>
    public IReadOnlyList<MemoryAffixSlotViewModel> AffixSlots { get; }

    /// <summary>独立可选栏 1：已选追忆复苏词缀名称（不占用原本词条位，最多 1 条）。</summary>
    public string RevivalAffixName
    {
        get => _revivalAffixName;
        private set
        {
            if (SetProperty(ref _revivalAffixName, value))
            {
                OnPropertyChanged(nameof(RevivalAffixToolTip));
            }
        }
    }

    /// <summary>独立可选栏 1：已选追忆复苏词缀效果文本。</summary>
    public string RevivalAffixDetail
    {
        get => _revivalAffixDetail;
        private set
        {
            if (SetProperty(ref _revivalAffixDetail, value))
            {
                OnPropertyChanged(nameof(RevivalAffixToolTip));
            }
        }
    }

    /// <summary>独立可选栏 1：已选追忆复苏词缀徽标（英雄限定 / T0 ~ T3）。</summary>
    public string RevivalAffixBadge
    {
        get => _revivalAffixBadge;
        private set
        {
            if (SetProperty(ref _revivalAffixBadge, value))
            {
                OnPropertyChanged(nameof(RevivalAffixToolTip));
            }
        }
    }

    public bool HasRevivalAffix
    {
        get => _hasRevivalAffix;
        private set
        {
            if (SetProperty(ref _hasRevivalAffix, value))
            {
                OnPropertyChanged(nameof(RevivalAffixToolTip));
            }
        }
    }

    /// <summary>
    /// 独立可选栏 1 是否可选：三个英雄追忆中仅一件可以装上带复苏词缀的英雄追忆；
    /// 若另外两件之一已装配，当前槽位不可再选（基础特性追忆槽同样不可装配）。
    /// </summary>
    public bool CanSelectRevivalAffix
    {
        get => _canSelectRevivalAffix;
        private set => SetProperty(ref _canSelectRevivalAffix, value);
    }

    /// <summary>独立可选栏 1 的规则说明 / 禁用提示。</summary>
    public string RevivalAffixHint
    {
        get => _revivalAffixHint;
        private set
        {
            if (SetProperty(ref _revivalAffixHint, value))
            {
                OnPropertyChanged(nameof(RevivalAffixToolTip));
            }
        }
    }

    /// <summary>独立可选栏 1 的悬停提示：完整效果文本 + 装配规则。</summary>
    public string RevivalAffixToolTip => HasRevivalAffix
        ? $"{RevivalAffixName}（{RevivalAffixBadge}）\n{RevivalAffixDetail}\n\n{RevivalAffixHint}"
        : RevivalAffixHint;

    /// <summary>独立可选栏 2：是否开启带有追忆复苏词缀的稀有 / 卓越英雄追忆的「+20% 基础属性加成」。</summary>
    public bool HasBaseAttributeBonus20
    {
        get => _hasBaseAttributeBonus20;
        private set => SetProperty(ref _hasBaseAttributeBonus20, value);
    }

    /// <summary>独立可选栏 2 是否可选（仅装配追忆复苏词缀的稀有 / 卓越英雄追忆可选，至臻与未装配复苏词缀不可选）。</summary>
    public bool CanSelectBaseAttributeBonus
    {
        get => _canSelectBaseAttributeBonus;
        private set => SetProperty(ref _canSelectBaseAttributeBonus, value);
    }

    /// <summary>独立可选栏 2 的说明文案（明确仅作用于带有追忆复苏词缀的这件英雄追忆，并已直接计入基底词条）。</summary>
    public string BaseAttributeBonusText
    {
        get
        {
            if (_memory is null)
            {
                return "仅装配追忆复苏词缀的稀有 / 卓越英雄追忆可获得 +20% 基础属性加成（至臻不适用）";
            }

            if (_kind is null)
            {
                return "基础特性追忆槽不是装配追忆复苏词缀的英雄追忆，不可获得 +20% 基础属性加成";
            }

            if (_memory.RevivalAffix is null)
            {
                return "仅装配追忆复苏词缀的那件英雄追忆可获得 +20% 基础属性加成；请先选择追忆复苏词缀";
            }

            return MemoryRules.CanHaveBaseAttributeBonus(_memory.Rarity)
                ? $"稀有 / 卓越英雄追忆在追忆复苏时有概率获得 +{MemoryRules.BaseAttributeBonusPercent}% 基础属性加成，已直接 ×{(1.0 + MemoryRules.BaseAttributeBonusPercent / 100.0):0.##} 计入本件追忆基底词条数值与计算（不占用原本词条；仅作用于带有追忆复苏词缀的这件英雄追忆）"
                : "至臻追忆不适用 +20% 基础属性加成（仅稀有 / 卓越可获得）";
        }
    }

    public ICommand OpenRevivalPickerCommand { get; }

    public ICommand ClearRevivalAffixCommand { get; }

    public ICommand ToggleBaseAttributeBonusCommand { get; }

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

    /// <summary>
    /// 词缀选择器候选列表：原本词条位为 <see cref="MemoryPickerCandidateViewModel"/>，
    /// 追忆复苏词缀为合并 T 阶后的 <see cref="RevivalAffixPickOptionViewModel"/>（视图按类型匹配 DataTemplate）。
    /// </summary>
    public IReadOnlyList<object> PickerCandidates
    {
        get => _pickerCandidates;
        private set => SetProperty(ref _pickerCandidates, value);
    }

    public ICommand ClosePickerCommand { get; }

    /// <summary>关闭编辑弹窗（保留已做的修改）。</summary>
    public ICommand CloseCommand { get; }

    /// <summary>设置当前英雄与基础特性，用于按「英雄特性限定」过滤追忆复苏词缀候选。</summary>
    public void SetHeroContext(string heroName, string baseTraitName)
    {
        _heroName = heroName;
        _baseTraitName = baseTraitName;
    }

    /// <summary>
    /// 切换到指定追忆（槽位 0 传入 null，面板隐藏/置空）。
    /// 传入 <paramref name="loadout"/> 与 <paramref name="kind"/> 后启用「三个英雄追忆中仅一件可装配复苏词缀」约束。
    /// </summary>
    public void Load(MemoryState? memory, MemoryDefinition? definition, MemoryLoadout? loadout = null, MemoryKind? kind = null)
    {
        _memory = memory;
        _definition = definition;
        _loadout = loadout;
        _kind = kind;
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
            RevivalAffixName = "未选择";
            RevivalAffixDetail = string.Empty;
            RevivalAffixBadge = string.Empty;
            HasRevivalAffix = false;
            CanSelectRevivalAffix = false;
            RevivalAffixHint = "基础特性追忆槽不可装配追忆复苏词缀（仅三个英雄追忆之一可装配）";
            HasBaseAttributeBonus20 = false;
            CanSelectBaseAttributeBonus = false;
            AllowedRarityHint = string.Empty;
            TierRuleHint = string.Empty;
            foreach (MemoryRarityOptionViewModel option in RarityOptions)
            {
                option.IsVisible = true;
                option.IsSelected = false;
            }

            OnPropertyChanged(nameof(HasAllowedRarityHint));
            OnPropertyChanged(nameof(BaseAttributeBonusText));
            OnPropertyChanged(nameof(Level));
            OnPropertyChanged(nameof(LevelText));
            return;
        }

        MemoryState memory = _memory;
        MemoryRarity maxRarity = _kind is null
            ? _loadout?.BaseTraitSlotMaxRarity ?? MemoryRarity.Pinnacle
            : MemoryRarity.Pinnacle;
        foreach (MemoryRarityOptionViewModel option in RarityOptions)
        {
            option.IsVisible = option.Rarity <= maxRarity;
            option.IsSelected = option.IsVisible && option.Rarity == memory.Rarity;
        }

        AllowedRarityHint = _kind is null && _loadout?.BaseTraitSlotAffix is { } sourceAffix
            ? $"对应「{sourceAffix.TierLabel}」词缀：仅可安装{maxRarity.DisplayName()}及以下品质的{_loadout.BaseTraitSlotKind.ShortName()}追忆；"
                + $"基础 / 随机词缀数值 ×{_loadout.BaseTraitSlotValueScale:0.##}"
                + (_loadout.BaseTraitSlotRollValue is { } roll
                    ? $"（roll {EquipmentAffixRange.FormatNumber(roll)}%）"
                    : string.Empty)
            : string.Empty;
        TierRuleHint = $"{memory.Rarity.DisplayName()}品质词缀最高 {MemoryRules.BestAllowedTierLabel(memory.Rarity)}（固有 / 随机词缀选中后可在词条位切换允许的 T 阶）";
        OnPropertyChanged(nameof(HasAllowedRarityHint));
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

        MemoryRevivalAffixDefinition? revival = memory.RevivalAffix;
        bool revivalUsable = revival is null
            || _heroName.Length == 0
            || MemoryRevivalRules.IsUsableBy(revival, _heroName, _baseTraitName);
        RevivalAffixName = revival?.Name ?? "未选择";
        RevivalAffixDetail = revival is null
            ? string.Empty
            : revival.IsHeroSpecific
                ? $"{memory.RevivalAffixEffectText.Replace('\n', ' ')}（限定：{revival.HeroLimitation}）"
                : memory.RevivalAffixEffectText.Replace('\n', ' ');
        RevivalAffixBadge = revival is null
            ? string.Empty
            : !revivalUsable
                ? "不适用当前英雄"
                : revival.IsHeroSpecific ? "英雄限定" : revival.TierLabel;
        HasRevivalAffix = revival is not null;
        CanSelectRevivalAffix = _loadout is not null && _kind is not null
            && _loadout.CanSetRevivalAffix(_kind.Value, revivalUsable ? revival : null, _heroName, _baseTraitName);
        MemoryState? revivedElsewhere = _loadout?.RevivedMemory;
        RevivalAffixHint = _kind is null
            ? "基础特性追忆槽不可装配追忆复苏词缀（仅三个英雄追忆之一可装配）"
            : !revivalUsable
                ? $"当前英雄「{_heroName} · {_baseTraitName}」不满足该词缀限定（仅限 {revival!.HeroLimitation}），不生效；请重新选择"
                : _loadout is not null && !CanSelectRevivalAffix && revivedElsewhere is not null
                    ? $"三个英雄追忆中仅一件可装配复苏词缀；当前已由「{revivedElsewhere.Kind.DisplayName()}」装配"
                    : "三个英雄追忆中仅一件可装配复苏词缀（最多生效一条）；英雄限定词条仅限对应英雄及基础特性生效并使用";
        CanSelectBaseAttributeBonus = memory.CanHaveBaseAttributeBonus;
        HasBaseAttributeBonus20 = memory.HasBaseAttributeBonus20;
        OnPropertyChanged(nameof(BaseAttributeBonusText));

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
                bool canPickTier = slot.Slot is MemoryAffixSlot.Inherent or MemoryAffixSlot.Random;
                slot.Update(
                    affix?.Definition.Name,
                    affix is null ? null : memory.EffectiveAffixDisplayText(affix),
                    affix?.TierBadge,
                    affix?.Tier,
                    affix?.Value,
                    canPickTier ? affix?.Definition.Tiers : null,
                    affix?.TierIndex ?? 0,
                    affix is null ? 0 : affix.Definition.FirstAllowedTierIndexForRarity(memory.Rarity));
            }
        }
    }

    private void OnRaritySelected(MemoryRarityOptionViewModel option)
    {
        if (_memory is null || !option.IsVisible)
        {
            return;
        }

        // 0 号基础特性槽按词缀档位限制最高稀有度（T1 卓越、T2 稀有）
        if (_kind is null && option.Rarity > (_loadout?.BaseTraitSlotMaxRarity ?? MemoryRarity.Pinnacle))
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
        string pickerHint = _pickerSlot == MemoryAffixSlot.Base
            ? $"（按当前{_memory.Rarity.DisplayName()} · {_memory.Level} 级显示对应档位数值）"
            : "（固有之间 / 随机之间不重复同类词缀，固有与随机可相同；按稀有度上限显示最高 T 阶）";
        PickerTitle = $"选择词缀 · {_definition.Name} · {slot.SlotLabel}{pickerHint}";
        // 按标签过滤：只用词缀库中同时带 { 追忆, 追忆名, 词条位 } 标签的词缀；
        // 与装备页词缀选择一致，已被当前追忆同一类别（固有 / 随机）其他槽位占用的同类型词缀标记「已选于…」并禁用；
        // 固有与随机互不影响，随机词条可选与固有相同类型（同名 / 同属性键）的词缀。
        PickerCandidates = _definition.Eligible(_pickerSlot)
            .Select(definition => (object)new MemoryPickerCandidateViewModel(
                definition, OnCandidatePicked,
                _memory.FindAffixOccupiedSlotLabel(definition, _pickerSlot, _pickerIndex),
                _memory.Rarity))
            .ToList();
        IsPickerOpen = true;
    }

    private void OnCandidatePicked(MemoryAffixDefinition definition)
    {
        if (_memory is null || _memory.IsAffixSelectedElsewhere(definition, _pickerSlot, _pickerIndex))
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

    /// <summary>
    /// 打开追忆复苏词缀独立可选栏的候选列表：参考装备词缀选择，同类词条合并不同 T 阶（60 组），
    /// 卡内可选 T 阶与各区间 roll 值（默认满值），仅列当前英雄可用的英雄限定词条。
    /// </summary>
    private void OpenRevivalPicker()
    {
        if (_memory is null || !CanSelectRevivalAffix)
        {
            return;
        }

        PickerTitle = $"选择追忆复苏词缀 · {_definition?.Name}（同类词条已合并 T 阶，可选 roll 值）";
        string? currentId = _memory.RevivalAffix?.Id;
        IReadOnlyList<double> currentRolls = _memory.RevivalAffixRollValues;

        PickerCandidates = MemoryRevivalDatabase.Default
            .GroupsForHero(_heroName.Length > 0 ? _heroName : null, _baseTraitName)
            .Select(g => (object)new RevivalAffixPickOptionViewModel(g, OnRevivalCandidatePicked, currentId, currentRolls))
            .ToList();
        IsPickerOpen = true;
    }

    private void OnRevivalCandidatePicked(MemoryRevivalAffixDefinition definition, IReadOnlyList<double> rollValues)
    {
        if (_memory is null || !CanSelectRevivalAffix)
        {
            return;
        }

        if (_loadout is not null && _kind is not null)
        {
            _loadout.SetRevivalAffix(_kind.Value, definition, rollValues);
        }
        else
        {
            _memory.SetRevivalAffix(definition, rollValues);
        }

        IsPickerOpen = false;
        Refresh();
        _onChanged();
    }

    private void OnClearRevivalAffix()
    {
        if (_memory?.RevivalAffix is null)
        {
            return;
        }

        if (_loadout is not null && _kind is not null)
        {
            _loadout.SetRevivalAffix(_kind.Value, null);
        }
        else
        {
            _memory.SetRevivalAffix(null);
        }

        Refresh();
        _onChanged();
    }

    private void OnToggleBaseAttributeBonus()
    {
        if (_memory is null || !CanSelectBaseAttributeBonus)
        {
            return;
        }

        _memory.SetBaseAttributeBonus20(!_memory.HasBaseAttributeBonus20);
        Refresh();
        _onChanged();
    }
}
