using System.Globalization;
using System.Text;
using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Heroes;

namespace TorchlightBuild.App.ViewModels;

/// <summary>药香师药材下拉框的一个选项（Label / DisplayName 显示名，Value 对应枚举值）。</summary>
public sealed record SageHerbOptionViewModel(string Label, object Value)
{
    /// <summary>兼容计算页通用 ComboBox 样式（该样式绑定 SelectedItem.DisplayName）。</summary>
    public string DisplayName => Label;
}

/// <summary>药香师特性计算明细的一行（供「计算」页展示）。</summary>
public sealed record SageTraitLineViewModel(
    string SlotLabel,
    string Title,
    string ValueText,
    string Note,
    bool IsAffectedByElixirEffect);

/// <summary>
/// 「计算」页的药香师｜赛琪特性面板：药材互斥选择（伤害 / 防御 / 功能 / 特殊各选一项）与
/// 1~5 级特性数值、灵药技能效果加成汇总、生效前置提示。仅在当期英雄为药香师时显示。
/// </summary>
public sealed class SageTraitPanelViewModel : ObservableObject
{
    private readonly BuildState _state;

    private bool _isVisible;
    private string _statusText = string.Empty;
    private string _elixirBonusText = string.Empty;
    private string _elixirBonusSourceText = string.Empty;
    private string _preparableHint = string.Empty;
    private IReadOnlyList<SageTraitLineViewModel> _lines = Array.Empty<SageTraitLineViewModel>();
    private SageDamageHerb _selectedDamageHerb = SageDamageHerb.None;
    private SageDefenseHerb _selectedDefenseHerb = SageDefenseHerb.None;
    private SageUtilityHerb _selectedUtilityHerb = SageUtilityHerb.None;
    private SageSpecialHerb _selectedSpecialHerb = SageSpecialHerb.None;
    private string _extraElixirEffectBonusText = "0";
    private string _maxManaIncreasedText = "0";
    private bool _hasSummon = true;
    private string _temporaryResourceText = "0";
    private string _maxShieldText = "0";
    private string _calculationSummaryText = string.Empty;

    public SageTraitPanelViewModel(BuildState state)
    {
        _state = state ?? throw new ArgumentNullException(nameof(state));
        DamageHerbOptions = new[]
        {
            new SageHerbOptionViewModel("未选择", SageDamageHerb.None),
            new SageHerbOptionViewModel("锐叶草", SageDamageHerb.SharpLeaf),
            new SageHerbOptionViewModel("双棘花", SageDamageHerb.TwinThornFlower),
            new SageHerbOptionViewModel("弥散孢子", SageDamageHerb.DiffuseSpore),
        };
        DefenseHerbOptions = new[]
        {
            new SageHerbOptionViewModel("未选择", SageDefenseHerb.None),
            new SageHerbOptionViewModel("韧苔", SageDefenseHerb.ToughMoss),
            new SageHerbOptionViewModel("幽灵花蕊", SageDefenseHerb.GhostFlowerCore),
            new SageHerbOptionViewModel("变色藤", SageDefenseHerb.ChameleonVine),
        };
        UtilityHerbOptions = new[]
        {
            new SageHerbOptionViewModel("未选择", SageUtilityHerb.None),
            new SageHerbOptionViewModel("荚果壳", SageUtilityHerb.PodShell),
            new SageHerbOptionViewModel("剑兰叶片", SageUtilityHerb.GladiolusLeaf),
            new SageHerbOptionViewModel("风滚草种籽", SageUtilityHerb.TumbleweedSeed),
        };
        SpecialHerbOptions = new[]
        {
            new SageHerbOptionViewModel("未选择", SageSpecialHerb.None),
            new SageHerbOptionViewModel("妖精的眼泪", SageSpecialHerb.FairyTear),
            new SageHerbOptionViewModel("雷龙的鳞片", SageSpecialHerb.DragonScale),
            new SageHerbOptionViewModel("石像鬼的犄角", SageSpecialHerb.GargoyleHorn),
        };
        Refresh();
    }

    public IReadOnlyList<SageHerbOptionViewModel> DamageHerbOptions { get; }
    public IReadOnlyList<SageHerbOptionViewModel> DefenseHerbOptions { get; }
    public IReadOnlyList<SageHerbOptionViewModel> UtilityHerbOptions { get; }
    public IReadOnlyList<SageHerbOptionViewModel> SpecialHerbOptions { get; }

    public bool IsVisible
    {
        get => _isVisible;
        private set => SetProperty(ref _isVisible, value);
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public string ElixirBonusText
    {
        get => _elixirBonusText;
        private set => SetProperty(ref _elixirBonusText, value);
    }

    public string ElixirBonusSourceText
    {
        get => _elixirBonusSourceText;
        private set => SetProperty(ref _elixirBonusSourceText, value);
    }

    public string PreparableHint
    {
        get => _preparableHint;
        private set => SetProperty(ref _preparableHint, value);
    }

    public IReadOnlyList<SageTraitLineViewModel> Lines
    {
        get => _lines;
        private set => SetProperty(ref _lines, value);
    }

    /// <summary>已并入核心输出 / 额外伤害 / 减伤行的药香师数值摘要。</summary>
    public string CalculationSummaryText
    {
        get => _calculationSummaryText;
        private set => SetProperty(ref _calculationSummaryText, value);
    }

    public SageDamageHerb SelectedDamageHerb
    {
        get => _selectedDamageHerb;
        set
        {
            if (SetProperty(ref _selectedDamageHerb, value))
            {
                _state.SageTraits.DamageHerb = value;
                _state.NotifySageTraitsChanged();
            }
        }
    }

    public SageDefenseHerb SelectedDefenseHerb
    {
        get => _selectedDefenseHerb;
        set
        {
            if (SetProperty(ref _selectedDefenseHerb, value))
            {
                _state.SageTraits.DefenseHerb = value;
                _state.NotifySageTraitsChanged();
            }
        }
    }

    public SageUtilityHerb SelectedUtilityHerb
    {
        get => _selectedUtilityHerb;
        set
        {
            if (SetProperty(ref _selectedUtilityHerb, value))
            {
                _state.SageTraits.UtilityHerb = value;
                _state.NotifySageTraitsChanged();
            }
        }
    }

    public SageSpecialHerb SelectedSpecialHerb
    {
        get => _selectedSpecialHerb;
        set
        {
            if (SetProperty(ref _selectedSpecialHerb, value))
            {
                _state.SageTraits.SpecialHerb = value;
                _state.NotifySageTraitsChanged();
            }
        }
    }

    public string ExtraElixirEffectBonusText
    {
        get => _extraElixirEffectBonusText;
        set
        {
            if (SetProperty(ref _extraElixirEffectBonusText, value))
            {
                _state.SageTraits.ExtraElixirEffectBonusPercent = ParseNonNegative(value);
                _state.NotifySageTraitsChanged();
            }
        }
    }

    public string MaxManaIncreasedText
    {
        get => _maxManaIncreasedText;
        set
        {
            if (SetProperty(ref _maxManaIncreasedText, value))
            {
                _state.SageTraits.MaxManaIncreasedPercent = ParseNonNegative(value);
                _state.NotifySageTraitsChanged();
            }
        }
    }

    public bool HasSummon
    {
        get => _hasSummon;
        set
        {
            if (SetProperty(ref _hasSummon, value))
            {
                _state.SageTraits.HasSummon = value;
                _state.NotifySageTraitsChanged();
            }
        }
    }

    public string TemporaryResourceText
    {
        get => _temporaryResourceText;
        set
        {
            if (SetProperty(ref _temporaryResourceText, value))
            {
                _state.SageTraits.TemporaryResourcePercent = ParseNonNegative(value);
                _state.NotifySageTraitsChanged();
            }
        }
    }

    public string MaxShieldText
    {
        get => _maxShieldText;
        set
        {
            if (SetProperty(ref _maxShieldText, value))
            {
                _state.SageTraits.MaxShield = ParseNonNegative(value);
                _state.NotifySageTraitsChanged();
            }
        }
    }

    /// <summary>按当前 BuildState 重新计算并刷新全部展示字段。</summary>
    public void Refresh()
    {
        SageTraitResult result = SageTraitCalculator.Calculate(_state);
        IsVisible = result.IsSageHero;
        if (!result.IsSageHero)
        {
            StatusText = string.Empty;
            ElixirBonusText = string.Empty;
            ElixirBonusSourceText = string.Empty;
            PreparableHint = string.Empty;
            Lines = Array.Empty<SageTraitLineViewModel>();
            CalculationSummaryText = string.Empty;
            return;
        }

        StatusText = result.StatusText;
        ElixirBonusText = $"灵药技能效果加成合计 +{Format(result.ElixirEffectBonusPercent)}%";
        ElixirBonusSourceText = result.ElixirBonusSources.Count == 0
            ? "暂无灵药技能效果加成来源（甘草前调 Lv.5 / 野心家香氛 / 不凋花蜜露 / 其他来源）"
            : string.Join("\n", result.ElixirBonusSources);
        PreparableHint = result.PreparableSkillCount > 1
            ? $"带「激发 / 诅咒」标签的已装技能共 {result.PreparableSkillCount} 个：辛味通窍盐的预备加成同一时间仅作用于其中 1 个"
            : string.Empty;
        Lines = result.Lines
            .Select(l => new SageTraitLineViewModel(
                l.SlotLabel,
                $"{l.TraitName} · {l.Name}",
                l.ValueText,
                l.Note,
                l.AffectedByElixirEffect))
            .ToList();

        SageTraitLoadout loadout = _state.SageTraits;
        SetProperty(ref _selectedDamageHerb, loadout.DamageHerb, nameof(SelectedDamageHerb));
        SetProperty(ref _selectedDefenseHerb, loadout.DefenseHerb, nameof(SelectedDefenseHerb));
        SetProperty(ref _selectedUtilityHerb, loadout.UtilityHerb, nameof(SelectedUtilityHerb));
        SetProperty(ref _selectedSpecialHerb, loadout.SpecialHerb, nameof(SelectedSpecialHerb));
        SetProperty(ref _extraElixirEffectBonusText, Format(loadout.ExtraElixirEffectBonusPercent), nameof(ExtraElixirEffectBonusText));
        SetProperty(ref _maxManaIncreasedText, Format(loadout.MaxManaIncreasedPercent), nameof(MaxManaIncreasedText));
        SetProperty(ref _hasSummon, loadout.HasSummon, nameof(HasSummon));
        SetProperty(ref _temporaryResourceText, Format(loadout.TemporaryResourcePercent), nameof(TemporaryResourceText));
        SetProperty(ref _maxShieldText, Format(loadout.MaxShield), nameof(MaxShieldText));

        CalculationSummaryText = BuildCalculationSummary();
    }

    private string BuildCalculationSummary()
    {
        if (HeroTraitSnapshot.Capture(_state) is not { } snapshot)
        {
            return string.Empty;
        }

        Dictionary<CalcAffixStatRow, List<StatAffixContribution>> contributions =
            SageTraitCalculator.BuildContributions(snapshot);
        if (contributions.Count == 0)
        {
            return "当前没有已计入核心输出 / 额外伤害 / 减伤行的药香师数值（机制型词条见下方明细）";
        }

        var parts = new List<string>();
        if (contributions.TryGetValue(CalcAffixStatRow.CoreOutput, out List<StatAffixContribution>? damage)
            && damage.Count > 0)
        {
            double extra = damage.Sum(c => c.TotalValue);
            parts.Add($"核心输出 / 额外伤害 +{Format(extra)}%（{string.Join("、", damage.Select(c => $"{c.AffixName} +{Format(c.TotalValue)}%"))}）");
        }

        if (contributions.TryGetValue(CalcAffixStatRow.DamageReduction, out List<StatAffixContribution>? reduction)
            && reduction.Count > 0)
        {
            double rate = (1 - reduction.Aggregate(1.0, (acc, c) => acc * (1 - c.TotalValue / 100.0))) * 100.0;
            parts.Add($"减伤 {Format(rate)}%（{string.Join("、", reduction.Select(c => $"{c.AffixName} -{Format(c.TotalValue)}%"))}）");
        }

        return parts.Count == 0
            ? "当前没有已计入核心输出 / 额外伤害 / 减伤行的药香师数值（机制型词条见下方明细）"
            : "已计入计算：" + string.Join(" · ", parts);
    }

    private static double ParseNonNegative(string text)
        => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && v > 0 ? v : 0;

    private static string Format(double value)
        => value.ToString(value % 1 == 0 ? "0" : "0.##", CultureInfo.InvariantCulture);
}
