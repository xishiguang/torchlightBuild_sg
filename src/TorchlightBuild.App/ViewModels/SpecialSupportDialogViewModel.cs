using System.Globalization;
using System.Windows.Input;
using TorchlightBuild.Core.Affix;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.App.ViewModels;

/// <summary>专属辅助（华贵 / 崇高）配置结果：等级（Lv.1~5）、Tier 档位与档位文本各数值区间的 roll 比例。</summary>
public sealed record SpecialSupportConfig(int Level, int Tier, IReadOnlyList<double> RollRatios);

/// <summary>T 阶下拉选项：下拉项直接展示该档位的完整效果文本（参考装备选词缀的 T 阶下拉）。</summary>
public sealed class SpecialSupportTierOptionViewModel
{
    public SpecialSupportTierOptionViewModel(SkillTierText tierText)
    {
        Tier = tierText.Tier;
        EffectText = tierText.Text;
        string flat = tierText.Text.Replace('\n', ' ').Trim();
        DisplayText = $"Tier {tierText.Tier} · {flat}";
        ToolTipText = $"Tier {tierText.Tier}（Tier 0 最好）\n{flat}";
    }

    public int Tier { get; }

    public string EffectText { get; }

    public string DisplayText { get; }

    public string ToolTipText { get; }

    public override string ToString() => DisplayText;
}

/// <summary>一个 roll 值下拉选项（数值 + 显示文本）。</summary>
public sealed class SpecialSupportRollOptionViewModel
{
    public SpecialSupportRollOptionViewModel(double value)
    {
        Value = value;
        Label = SkillTierRoll.FormatNumber(value);
    }

    public double Value { get; }

    public string Label { get; }

    public override string ToString() => Label;
}

/// <summary>档位文本里一个数值区间的 roll 值选择项（与装备词缀 roll 下拉一致：默认满值）。</summary>
public sealed class SpecialSupportRollFieldViewModel : ObservableObject
{
    private readonly Action _onRollChanged;
    private SpecialSupportRollOptionViewModel? _selectedOption;

    public SpecialSupportRollFieldViewModel(AffixRange range, int rangeIndex, double initialRatio, Action onRollChanged)
    {
        Range = range;
        RangeIndex = rangeIndex;
        _onRollChanged = onRollChanged;
        Options = SkillTierRoll.RollValues(range).Select(v => new SpecialSupportRollOptionViewModel(v)).ToList();
        LabelText = $"{SkillTierRoll.FormatNumber(range.Min)}–{SkillTierRoll.FormatNumber(range.Max)}";
        ToolTipText = $"数值区间 {SkillTierRoll.FormatNumber(range.Min)} ~ {SkillTierRoll.FormatNumber(range.Max)} 的 roll 值（默认最大满值，可下拉调整）";
        double target = range.RollAt(double.IsNaN(initialRatio) ? 1.0 : Math.Clamp(initialRatio, 0.0, 1.0));
        _selectedOption = Options
            .OrderBy(o => Math.Abs(o.Value - target))
            .FirstOrDefault();
    }

    public AffixRange Range { get; }

    public int RangeIndex { get; }

    public string LabelText { get; }

    public string ToolTipText { get; }

    public IReadOnlyList<SpecialSupportRollOptionViewModel> Options { get; }

    public SpecialSupportRollOptionViewModel? SelectedOption
    {
        get => _selectedOption;
        set
        {
            if (!SetProperty(ref _selectedOption, value) || value is null)
            {
                return;
            }

            _onRollChanged();
        }
    }

    /// <summary>当前 roll 值在该区间内的比例（0 = 下限，1 = 上限）。</summary>
    public double Ratio
    {
        get
        {
            double span = Range.Max - Range.Min;
            if (span <= 1e-9)
            {
                return 1.0;
            }

            double value = SelectedOption?.Value ?? Range.Max;
            return Math.Clamp((value - Range.Min) / span, 0.0, 1.0);
        }
    }
}

/// <summary>
/// 专属辅助（华贵 / 崇高）等级 / T 阶 / roll 值配置弹窗（参考装备选择词缀）：
/// 选择专属辅助技能后先弹出本弹窗确认（默认 Lv.5、Tier 0、roll 满值）；已装配的专属辅助可点卡片上的「编辑」再次打开调整。
/// </summary>
public sealed class SpecialSupportDialogViewModel : ObservableObject
{
    private readonly Skill _skill;
    private readonly Action<SpecialSupportConfig> _onConfirm;
    private readonly Action _onCancel;

    private SkillLevelOptionViewModel? _selectedLevelOption;
    private SpecialSupportTierOptionViewModel? _selectedTierOption;
    private IReadOnlyList<SpecialSupportRollFieldViewModel> _rollFields = Array.Empty<SpecialSupportRollFieldViewModel>();

    public SpecialSupportDialogViewModel(
        Skill skill,
        int level,
        int tier,
        IReadOnlyList<double>? initialRolls,
        string confirmButtonText,
        Action<SpecialSupportConfig> onConfirm,
        Action onCancel)
    {
        _skill = skill ?? throw new ArgumentNullException(nameof(skill));
        _onConfirm = onConfirm ?? throw new ArgumentNullException(nameof(onConfirm));
        _onCancel = onCancel ?? throw new ArgumentNullException(nameof(onCancel));
        ConfirmButtonText = confirmButtonText;

        LevelOptions = Enumerable.Range(SkillRules.SpecialSupportMinLevel,
                SkillRules.SpecialSupportMaxLevel - SkillRules.SpecialSupportMinLevel + 1)
            .Select(l => new SkillLevelOptionViewModel(l))
            .ToList();
        int clampedLevel = Math.Clamp(level, SkillRules.SpecialSupportMinLevel, SkillRules.SpecialSupportMaxLevel);
        _selectedLevelOption = LevelOptions.First(o => o.Level == clampedLevel);

        TierOptions = skill.TierTexts.OrderBy(t => t.Tier).Select(t => new SpecialSupportTierOptionViewModel(t)).ToList();
        _selectedTierOption = TierOptions.FirstOrDefault(o => o.Tier == tier) ?? TierOptions.FirstOrDefault();
        initialRolls ??= Array.Empty<double>();
        _rollFields = BuildRollFields(initialRolls);

        ConfirmCommand = new RelayCommand(() => _onConfirm(new SpecialSupportConfig(Level, SelectedTier, CurrentRollRatios())));
        CancelCommand = new RelayCommand(() => _onCancel());
    }

    public string TitleText => $"配置专属辅助 · {_skill.Name}";

    public string SubtitleText => _skill.IsMagnificentSupport
        ? $"华贵专属辅助 · 仅限主动 / 被动技能第 {SkillSupportRules.MagnificentSupportSlotNumber} 个辅助技能槽"
        : $"崇高专属辅助 · 仅限主动 / 被动技能第 {SkillSupportRules.NobleSupportSlotNumber} 个辅助技能槽";

    /// <summary>等级下拉选项（Lv.1 ~ Lv.5，选中后默认 Lv.5）。</summary>
    public IReadOnlyList<SkillLevelOptionViewModel> LevelOptions { get; }

    public SkillLevelOptionViewModel? SelectedLevelOption
    {
        get => _selectedLevelOption;
        set
        {
            if (!SetProperty(ref _selectedLevelOption, value) || value is null)
            {
                return;
            }

            OnPropertyChanged(nameof(Level));
            OnPropertyChanged(nameof(LevelRuleText));
            OnPropertyChanged(nameof(PreviewText));
        }
    }

    public int Level => _selectedLevelOption?.Level ?? SkillRules.SpecialSupportDefaultLevel;

    public string LevelRuleText
        => $"Lv.{Level}：每级使被辅助技能额外 +{SkillRules.SpecialSupportExtraDamagePerLevel}% 伤害 → 当前 +{Level * SkillRules.SpecialSupportExtraDamagePerLevel}%（Lv.1 ~ Lv.5，默认 Lv.5）";

    /// <summary>T 阶下拉选项（下拉列出各档位完整数值文本）。</summary>
    public IReadOnlyList<SpecialSupportTierOptionViewModel> TierOptions { get; }

    public SpecialSupportTierOptionViewModel? SelectedTierOption
    {
        get => _selectedTierOption;
        set
        {
            if (!SetProperty(ref _selectedTierOption, value) || value is null)
            {
                return;
            }

            _rollFields = BuildRollFields(Array.Empty<double>());
            OnPropertyChanged(nameof(RollFields));
            OnPropertyChanged(nameof(HasRollFields));
            OnPropertyChanged(nameof(RollSectionTitle));
            OnPropertyChanged(nameof(SelectedTier));
            OnPropertyChanged(nameof(PreviewText));
        }
    }

    public int SelectedTier => _selectedTierOption?.Tier ?? _skill.DefaultTier;

    /// <summary>当前档位文本各数值区间的 roll 值选择项（无区间时为空）。</summary>
    public IReadOnlyList<SpecialSupportRollFieldViewModel> RollFields
    {
        get => _rollFields;
        private set => SetProperty(ref _rollFields, value);
    }

    public bool HasRollFields => _rollFields.Count > 0;

    public string RollSectionTitle => _rollFields.Count > 1 ? $"roll 值（{_rollFields.Count} 项，默认满值）" : "roll 值（默认满值）";

    /// <summary>效果预览：当前等级基础文本 + 当前档位按 roll 值折算后的档位文本。</summary>
    public string PreviewText => _skill.EffectTextAt(Level, SelectedTier, CurrentRollRatios());

    public string ConfirmButtonText { get; }

    public ICommand ConfirmCommand { get; }

    public ICommand CancelCommand { get; }

    private IReadOnlyList<SpecialSupportRollFieldViewModel> BuildRollFields(IReadOnlyList<double> initialRolls)
    {
        IReadOnlyList<AffixRange> ranges = SkillTierRoll.ExtractRanges(_skill.TierTextAt(SelectedTier));
        var fields = new List<SpecialSupportRollFieldViewModel>();
        for (int i = 0; i < ranges.Count; i++)
        {
            AffixRange range = ranges[i];
            if (range.Max - range.Min <= 1e-9)
            {
                continue;
            }

            double initial = i < initialRolls.Count ? initialRolls[i] : 1.0;
            fields.Add(new SpecialSupportRollFieldViewModel(range, i, initial, OnRollChanged));
        }

        return fields;
    }

    private void OnRollChanged()
    {
        OnPropertyChanged(nameof(PreviewText));
    }

    private IReadOnlyList<double> CurrentRollRatios()
    {
        IReadOnlyList<AffixRange> ranges = SkillTierRoll.ExtractRanges(_skill.TierTextAt(SelectedTier));
        if (ranges.Count == 0)
        {
            return Array.Empty<double>();
        }

        var ratios = new double[ranges.Count];
        for (int i = 0; i < ratios.Length; i++)
        {
            ratios[i] = 1.0;
        }

        foreach (SpecialSupportRollFieldViewModel field in _rollFields)
        {
            if (field.RangeIndex >= 0 && field.RangeIndex < ratios.Length)
            {
                ratios[field.RangeIndex] = field.Ratio;
            }
        }

        return ratios;
    }
}
