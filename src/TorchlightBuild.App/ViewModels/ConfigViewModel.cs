using System.Globalization;
using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 「配置项」页 ViewModel：配置自身三种祝福（勾选读取层数）与怪物护甲 / 抗性。
/// 所有字段直接写入共享的 <see cref="BuildState"/> 并触发其 PropertyChanged，计算页按既有去抖后台管线自动刷新。
/// </summary>
public sealed class ConfigViewModel : ObservableObject
{
    private readonly BuildState _state;
    private string _focusStacksText;
    private string _tenacityStacksText;
    private string _agilityStacksText;
    private string _monsterArmorText;
    private string _monsterResistanceText;

    public ConfigViewModel(BuildState state)
    {
        _state = state ?? throw new ArgumentNullException(nameof(state));
        _focusStacksText = _state.FocusBlessingStacks.ToString(CultureInfo.InvariantCulture);
        _tenacityStacksText = _state.TenacityBlessingStacks.ToString(CultureInfo.InvariantCulture);
        _agilityStacksText = _state.AgilityBlessingStacks.ToString(CultureInfo.InvariantCulture);
        _monsterArmorText = FormatNumber(_state.MonsterArmor);
        _monsterResistanceText = FormatNumber(_state.MonsterResistancePercent);
    }

    // ==================== 自身祝福 ====================

    public bool EnableFocusBlessing
    {
        get => _state.IsFocusBlessingEnabled;
        set
        {
            if (_state.IsFocusBlessingEnabled != value)
            {
                _state.IsFocusBlessingEnabled = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(FocusStatusText));
                OnPropertyChanged(nameof(FocusEffectSummary));
            }
        }
    }

    public string FocusStacksText
    {
        get => _focusStacksText;
        set
        {
            if (SetProperty(ref _focusStacksText, value ?? string.Empty) && TryParseNonNegativeInt(value, out int n))
            {
                _state.FocusBlessingStacks = n;
                OnPropertyChanged(nameof(FocusEffectSummary));
            }
        }
    }

    public string FocusStatusText => EnableFocusBlessing ? "读取中" : "未读取";

    public string FocusEffectSummary => EnableFocusBlessing
        ? $"生效：额外 +{FormatNumber(GameConstants.FocusBlessingExtraDamagePerStackPercent * _state.FocusBlessingStacks)}% 伤害"
        : $"勾选后每层额外 +{FormatNumber(GameConstants.FocusBlessingExtraDamagePerStackPercent)}% 伤害";

    public bool EnableTenacityBlessing
    {
        get => _state.IsTenacityBlessingEnabled;
        set
        {
            if (_state.IsTenacityBlessingEnabled != value)
            {
                _state.IsTenacityBlessingEnabled = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(TenacityStatusText));
                OnPropertyChanged(nameof(TenacityEffectSummary));
            }
        }
    }

    public string TenacityStacksText
    {
        get => _tenacityStacksText;
        set
        {
            if (SetProperty(ref _tenacityStacksText, value ?? string.Empty) && TryParseNonNegativeInt(value, out int n))
            {
                _state.TenacityBlessingStacks = n;
                OnPropertyChanged(nameof(TenacityEffectSummary));
            }
        }
    }

    public string TenacityStatusText => EnableTenacityBlessing ? "读取中" : "未读取";

    public string TenacityEffectSummary
    {
        get
        {
            if (!EnableTenacityBlessing)
            {
                return $"勾选后每层额外 -{FormatNumber(GameConstants.TenacityBlessingDamageReductionPerStackPercent)}% 受到的伤害（叠乘）";
            }

            double reduction = GameConstants.TenacityBlessingDamageReductionPerStackPercent;
            double factor = Math.Pow(1.0 - reduction / 100.0, _state.TenacityBlessingStacks);
            double pct = (1.0 - factor) * 100.0;
            return $"生效：受到的伤害 -{FormatNumber(pct)}%（叠乘）";
        }
    }

    public bool EnableAgilityBlessing
    {
        get => _state.IsAgilityBlessingEnabled;
        set
        {
            if (_state.IsAgilityBlessingEnabled != value)
            {
                _state.IsAgilityBlessingEnabled = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(AgilityStatusText));
                OnPropertyChanged(nameof(AgilityEffectSummary));
            }
        }
    }

    public string AgilityStacksText
    {
        get => _agilityStacksText;
        set
        {
            if (SetProperty(ref _agilityStacksText, value ?? string.Empty) && TryParseNonNegativeInt(value, out int n))
            {
                _state.AgilityBlessingStacks = n;
                OnPropertyChanged(nameof(AgilityEffectSummary));
            }
        }
    }

    public string AgilityStatusText => EnableAgilityBlessing ? "读取中" : "未读取";

    public string AgilityEffectSummary => EnableAgilityBlessing
        ? $"生效：+{FormatNumber(GameConstants.AgilityBlessingSpeedPerStackPercent * _state.AgilityBlessingStacks)}% 攻击和施法速度，额外 +{FormatNumber(GameConstants.AgilityBlessingExtraDamagePerStackPercent * _state.AgilityBlessingStacks)}% 伤害"
        : $"勾选后每层 +{FormatNumber(GameConstants.AgilityBlessingSpeedPerStackPercent)}% 攻击和施法速度、额外 +{FormatNumber(GameConstants.AgilityBlessingExtraDamagePerStackPercent)}% 伤害";

    // ==================== 怪物属性 ====================

    public string MonsterArmorText
    {
        get => _monsterArmorText;
        set
        {
            if (SetProperty(ref _monsterArmorText, value ?? string.Empty) && TryParseDouble(value, out double v) && v >= 0)
            {
                _state.MonsterArmor = v;
                OnPropertyChanged(nameof(MonsterArmorSummaryText));
            }
        }
    }

    public string MonsterArmorSummaryText
    {
        get
        {
            double raw = Math.Min(GameConstants.ArmorDamageReductionCap * 100.0, ArmorFormula.MonsterReduction(_state.MonsterArmor) * 100.0);
            return $"原始护甲减伤 {FormatNumber(raw)}%";
        }
    }

    public string MonsterResistanceText
    {
        get => _monsterResistanceText;
        set
        {
            if (SetProperty(ref _monsterResistanceText, value ?? string.Empty) && TryParseDouble(value, out double v))
            {
                _state.MonsterResistancePercent = v;
                OnPropertyChanged(nameof(MonsterResistanceSummaryText));
            }
        }
    }

    public string MonsterResistanceSummaryText => $"四系基准抗性 {FormatNumber(_state.MonsterResistancePercent)}%（穿透前）";

    /// <summary>输入框失焦时把空串 / 非法中间文本恢复为当前已生效数值的标准文本。</summary>
    public void FormatInputTexts()
    {
        FocusStacksText = _state.FocusBlessingStacks.ToString(CultureInfo.InvariantCulture);
        TenacityStacksText = _state.TenacityBlessingStacks.ToString(CultureInfo.InvariantCulture);
        AgilityStacksText = _state.AgilityBlessingStacks.ToString(CultureInfo.InvariantCulture);
        MonsterArmorText = FormatNumber(_state.MonsterArmor);
        MonsterResistanceText = FormatNumber(_state.MonsterResistancePercent);
    }

    private static bool TryParseNonNegativeInt(string? text, out int value)
        => int.TryParse(text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value) && value >= 0;

    private static bool TryParseDouble(string? text, out double value)
        => double.TryParse(text?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
           || double.TryParse(text?.Trim(), NumberStyles.Float, CultureInfo.CurrentCulture, out value);

    private static string FormatNumber(double value)
        => (Math.Abs(value) < 1e-9 ? 0 : value).ToString("0.##", CultureInfo.InvariantCulture);
}
