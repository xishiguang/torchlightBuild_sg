using System.ComponentModel;
using System.Globalization;
using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 「配置项」页 ViewModel：配置「状态」三种祝福（聚能 / 坚韧 / 灵动）与怪物护甲 / 抗性。
/// <para>
/// 祝福层数上限读取自词缀列表（<see cref="BuildAffixListBuilder.Build"/>：装备 / 天赋 / 追忆 / 技能等）：
/// 上限 = 基础 4 层 + 词缀「+N X 祝福层数上限」合计（<see cref="BlessingSegmentEvaluator.ComputeCaps"/>）。
/// 勾选祝福时按词缀列表重新计算上限并<b>默认把层数设为最大值（上限）</b>；手动输入不得超过上限（超过时收敛到上限）；
/// 词缀列表变化（装备 / 天赋 / 追忆 / 技能等变更）时自动重新计算上限：仍为自动（层数 = 上限）的祝福跟随新上限，手动调低的层数在上限变低时收敛到上限。
/// </para>
/// <para>所有字段直接写入共享的 <see cref="BuildState"/> 并触发其 PropertyChanged，计算页按既有去抖后台管线自动刷新。</para>
/// </summary>
public sealed class ConfigViewModel : ObservableObject, IDisposable
{
    private readonly BuildState _state;
    private string _focusStacksText;
    private string _tenacityStacksText;
    private string _agilityStacksText;
    private string _divineStacksText;
    private string _monsterArmorText;
    private string _monsterResistanceText;
    private string _spellBurstTriggersText;
    private string _monsterParalysisStacksText;
    private string _deflectionStacksText;
    private string _fortitudeStacksText;
    private string _meditationStacksText = string.Empty;
    private string _sovereigntyStacksText = string.Empty;
    private string _cageStacksText = string.Empty;
    private string _manualHeatStacksText;
    private string _dominanceText = "0";
    private string _recentManaConsumedText = "0";
    private string _recentLifeConsumedText = "0";
    private string _sealedManaText = "0";
    private string _sealedLifeText = "0";
    private string _bondStacksText = "0";
    private string _summonCountText = "0";
    private string _nearbyEnemyCountText = "1";
    private string _warcryEnemyCountText = "5";
    private string _enemyMissingLifePercentText = "0";
    private string _lostLifePercentText = "50";
    private double _paralysisEffectNetPercent;
    private int _deflectionCap = GameConstants.DeflectionBaseMaxStacks;
    private int _fortitudeCap = GameConstants.FortitudeBaseMaxStacks;
    private int _spellBurstStacks;
    private int _focusCap;
    private int _tenacityCap;
    private int _agilityCap;
    private bool _focusAuto
    {
        get => _state.AutoFocusStacks;
        set => _state.AutoFocusStacks = value;
    }

    private bool _tenacityAuto;
    private bool _agilityAuto;
    private bool _divineAuto;
    private bool _damageLuckyLocked;
    private bool _damageSuperLuckyLocked;
    private bool _lastLockLuckyFlag;
    private string _lastLockConfigKey = string.Empty;
    private IReadOnlyList<string> _luckSources = Array.Empty<string>();
    private IReadOnlyList<string> _superLuckSources = Array.Empty<string>();
    private bool _disposed;

    public ConfigViewModel(BuildState state)
    {
        _state = state ?? throw new ArgumentNullException(nameof(state));
        RefreshCaps(applyToStacks: false);
        _focusStacksText = _state.FocusBlessingStacks.ToString(CultureInfo.InvariantCulture);
        _tenacityStacksText = _state.TenacityBlessingStacks.ToString(CultureInfo.InvariantCulture);
        _agilityStacksText = _state.AgilityBlessingStacks.ToString(CultureInfo.InvariantCulture);

        // 神赐默认常驻：本次消耗聚能祝福层数默认取聚能祝福上限（并随上限自动跟随，除非手动调低）；
        // 若已从模板恢复了非 0 的消耗层数（如手动设的 4 层），保留恢复值不强行覆盖为上限。
        if (_state.DivineGiftConsumedFocusStacks <= 0)
        {
            _state.DivineGiftConsumedFocusStacks = _focusCap;
            _divineAuto = true;
        }
        else
        {
            _divineAuto = _state.DivineGiftConsumedFocusStacks == _focusCap;
        }

        _divineStacksText = _state.DivineGiftConsumedFocusStacks.ToString(CultureInfo.InvariantCulture);
        _monsterArmorText = FormatNumber(_state.MonsterArmor);
        _monsterResistanceText = FormatNumber(_state.MonsterResistancePercent);
        _spellBurstTriggersText = FormatNumber(_state.SpellBurstTriggersPerSecond);
        _monsterParalysisStacksText = _state.MonsterParalysisStacks.ToString(CultureInfo.InvariantCulture);
        _deflectionStacksText = _state.DeflectionStacks.ToString(CultureInfo.InvariantCulture);
        _fortitudeStacksText = _state.FortitudeStacks.ToString(CultureInfo.InvariantCulture);
        _meditationStacksText = _state.MeditationStacks.ToString(CultureInfo.InvariantCulture);
        _sovereigntyStacksText = _state.SovereigntyStacks.ToString(CultureInfo.InvariantCulture);
        _cageStacksText = _state.CageStacks.ToString(CultureInfo.InvariantCulture);
        _manualHeatStacksText = FormatNumber(_state.ManualHeatStacks);
        _dominanceText = FormatNumber(_state.Dominance);
        _recentManaConsumedText = FormatNumber(_state.RecentManaConsumed);
        _recentLifeConsumedText = FormatNumber(_state.RecentLifeConsumed);
        _sealedManaText = FormatNumber(_state.SealedMana);
        _sealedLifeText = FormatNumber(_state.SealedLife);
        _bondStacksText = _state.BondStacks.ToString(CultureInfo.InvariantCulture);
        _summonCountText = _state.SummonCount.ToString(CultureInfo.InvariantCulture);
        _nearbyEnemyCountText = _state.NearbyEnemyCount.ToString(CultureInfo.InvariantCulture);
        _warcryEnemyCountText = _state.WarcryEnemyCount.ToString(CultureInfo.InvariantCulture);
        _enemyMissingLifePercentText = FormatNumber(_state.EnemyMissingLifePercent);
        _lostLifePercentText = FormatNumber(_state.LostLifePercent);
        RefreshLuckLock();
        RefreshStatusCaps();
        _state.PropertyChanged += OnStateChanged;
    }

    // ==================== 状态（三种祝福） ====================

    /// <summary>聚能祝福层数上限（基础 4 层 + 词缀列表「+N 聚能祝福层数上限」合计）。</summary>
    public int FocusCap => _focusCap;

    /// <summary>坚韧祝福层数上限。</summary>
    public int TenacityCap => _tenacityCap;

    /// <summary>灵动祝福层数上限。</summary>
    public int AgilityCap => _agilityCap;

    public string FocusCapText => $"上限 {_focusCap} 层";
    public string TenacityCapText => $"上限 {_tenacityCap} 层";
    public string AgilityCapText => $"上限 {_agilityCap} 层";

    public string FocusStacksToolTip => BuildStacksToolTip("聚能祝福", _focusCap, "每层额外 +5% 伤害");
    public string TenacityStacksToolTip => BuildStacksToolTip("坚韧祝福", _tenacityCap, "每层额外 -4% 受到的伤害（叠乘）");
    public string AgilityStacksToolTip => BuildStacksToolTip("灵动祝福", _agilityCap, "每层 +4% 攻击和施法速度，额外 +2% 伤害");

    public bool EnableFocusBlessing
    {
        get => _state.IsFocusBlessingEnabled;
        set
        {
            if (_state.IsFocusBlessingEnabled == value)
            {
                return;
            }

            _state.IsFocusBlessingEnabled = value;
            if (value)
            {
                RefreshCaps(applyToStacks: false);
                SetFocusStacks(_focusCap, auto: true);
            }

            OnPropertyChanged();
            OnPropertyChanged(nameof(FocusStacksText));
            OnPropertyChanged(nameof(FocusEffectSummary));
            OnPropertyChanged(nameof(EffectSummaryText));
        }
    }

    public string FocusStacksText
    {
        get => _focusStacksText;
        set
        {
            string text = value ?? string.Empty;
            if (!SetProperty(ref _focusStacksText, text))
            {
                return;
            }

            if (TryParseNonNegativeInt(text, out int n))
            {
                int clamped = Math.Min(n, _focusCap);
                _focusAuto = clamped >= _focusCap;
                if (_state.FocusBlessingStacks != clamped)
                {
                    _state.FocusBlessingStacks = clamped;
                }

                if (clamped != n)
                {
                    // 超过上限：立即收敛到上限并回写文本
                    _focusStacksText = clamped.ToString(CultureInfo.InvariantCulture);
                    OnPropertyChanged(nameof(FocusStacksText));
                }

                OnPropertyChanged(nameof(FocusEffectSummary));
                OnPropertyChanged(nameof(EffectSummaryText));
            }
        }
    }

    public string FocusEffectSummary => _state.IsFocusBlessingEnabled
        ? $"生效：额外 +{FormatNumber(GameConstants.FocusBlessingExtraDamagePerStackPercent * _state.FocusBlessingStacks)}% 伤害"
        : $"勾选后每层额外 +{FormatNumber(GameConstants.FocusBlessingExtraDamagePerStackPercent)}% 伤害";

    public bool EnableTenacityBlessing
    {
        get => _state.IsTenacityBlessingEnabled;
        set
        {
            if (_state.IsTenacityBlessingEnabled == value)
            {
                return;
            }

            _state.IsTenacityBlessingEnabled = value;
            if (value)
            {
                RefreshCaps(applyToStacks: false);
                SetTenacityStacks(_tenacityCap, auto: true);
            }

            OnPropertyChanged();
            OnPropertyChanged(nameof(TenacityStacksText));
            OnPropertyChanged(nameof(TenacityEffectSummary));
            OnPropertyChanged(nameof(EffectSummaryText));
        }
    }

    public string TenacityStacksText
    {
        get => _tenacityStacksText;
        set
        {
            string text = value ?? string.Empty;
            if (!SetProperty(ref _tenacityStacksText, text))
            {
                return;
            }

            if (TryParseNonNegativeInt(text, out int n))
            {
                int clamped = Math.Min(n, _tenacityCap);
                _tenacityAuto = clamped >= _tenacityCap;
                if (_state.TenacityBlessingStacks != clamped)
                {
                    _state.TenacityBlessingStacks = clamped;
                }

                if (clamped != n)
                {
                    _tenacityStacksText = clamped.ToString(CultureInfo.InvariantCulture);
                    OnPropertyChanged(nameof(TenacityStacksText));
                }

                OnPropertyChanged(nameof(TenacityEffectSummary));
                OnPropertyChanged(nameof(EffectSummaryText));
            }
        }
    }

    public string TenacityEffectSummary
    {
        get
        {
            if (!_state.IsTenacityBlessingEnabled)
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
            if (_state.IsAgilityBlessingEnabled == value)
            {
                return;
            }

            _state.IsAgilityBlessingEnabled = value;
            if (value)
            {
                RefreshCaps(applyToStacks: false);
                SetAgilityStacks(_agilityCap, auto: true);
            }

            OnPropertyChanged();
            OnPropertyChanged(nameof(AgilityStacksText));
            OnPropertyChanged(nameof(AgilityEffectSummary));
            OnPropertyChanged(nameof(EffectSummaryText));
        }
    }

    public string AgilityStacksText
    {
        get => _agilityStacksText;
        set
        {
            string text = value ?? string.Empty;
            if (!SetProperty(ref _agilityStacksText, text))
            {
                return;
            }

            if (TryParseNonNegativeInt(text, out int n))
            {
                int clamped = Math.Min(n, _agilityCap);
                _agilityAuto = clamped >= _agilityCap;
                if (_state.AgilityBlessingStacks != clamped)
                {
                    _state.AgilityBlessingStacks = clamped;
                }

                if (clamped != n)
                {
                    _agilityStacksText = clamped.ToString(CultureInfo.InvariantCulture);
                    OnPropertyChanged(nameof(AgilityStacksText));
                }

                OnPropertyChanged(nameof(AgilityEffectSummary));
                OnPropertyChanged(nameof(EffectSummaryText));
            }
        }
    }

    public string AgilityEffectSummary => _state.IsAgilityBlessingEnabled
        ? $"生效：+{FormatNumber(GameConstants.AgilityBlessingSpeedPerStackPercent * _state.AgilityBlessingStacks)}% 攻击和施法速度，额外 +{FormatNumber(GameConstants.AgilityBlessingExtraDamagePerStackPercent * _state.AgilityBlessingStacks)}% 伤害"
        : $"勾选后每层 +{FormatNumber(GameConstants.AgilityBlessingSpeedPerStackPercent)}% 攻击和施法速度、额外 +{FormatNumber(GameConstants.AgilityBlessingExtraDamagePerStackPercent)}% 伤害";

        // ==================== 角色状态（偏斜 / 强硬） ====================

    public string DeflectionStacksText
    {
        get => _deflectionStacksText;
        set
        {
            string text = value ?? string.Empty;
            if (!SetProperty(ref _deflectionStacksText, text))
            {
                return;
            }

            if (TryParseNonNegativeInt(text, out int n))
            {
                int clamped = Math.Clamp(n, 0, 99);
                if (_state.DeflectionStacks != clamped)
                {
                    _state.DeflectionStacks = clamped;
                }

                if (clamped != n)
                {
                    _deflectionStacksText = clamped.ToString(CultureInfo.InvariantCulture);
                    OnPropertyChanged(nameof(DeflectionStacksText));
                }

                OnPropertyChanged(nameof(DeflectionSummaryText));
            }
        }
    }

    public string FortitudeStacksText
    {
        get => _fortitudeStacksText;
        set
        {
            string text = value ?? string.Empty;
            if (!SetProperty(ref _fortitudeStacksText, text))
            {
                return;
            }

            if (TryParseNonNegativeInt(text, out int n))
            {
                int clamped = Math.Clamp(n, 0, 20);
                if (_state.FortitudeStacks != clamped)
                {
                    _state.FortitudeStacks = clamped;
                }

                if (clamped != n)
                {
                    _fortitudeStacksText = clamped.ToString(CultureInfo.InvariantCulture);
                    OnPropertyChanged(nameof(FortitudeStacksText));
                }

                OnPropertyChanged(nameof(FortitudeSummaryText));
            }
        }
    }

    // ==================== 英雄独立变量 ====================

    /// <summary>
    /// 当前英雄是否激活指定特性：基础特性恒为激活（随英雄选择生效），
    /// 非基础特性看是否已点亮。依赖英雄特性的变量区按此门控——
    /// 选择对应特性后才显示，不是对应英雄特性时整块隐藏。
    /// </summary>
    private bool HasTraitActive(string traitId) =>
        _state.HeroTraits is { } selection
        && selection.Hero.FindTrait(traitId) is { } trait
        && selection.IsActive(trait);

    /// <summary>是否显示月1「众神之伟智」的神赐变量（依赖基础特性众神之伟智）。</summary>
    public bool ShowDivineGiftVariables => HasTraitActive(HeroTraitEffectBuilder.TraitRoot);

    /// <summary>是否显示枪3「战火狂徒」的热量变量（依赖基础特性战火狂徒）。</summary>
    public bool ShowHeatVariables => HasTraitActive(ZealotOfWarTraitCalculator.BaseTraitId);

    /// <summary>是否显示众神之化身的神域变量（依赖基础特性众神之化身）。</summary>
    public bool ShowDivineRealmVariables => HasTraitActive(OracleTraitCalculator.IncarnationBaseId);

    /// <summary>是否显示渎神的目标已损生命变量（依赖基础特性渎神）。</summary>
    public bool ShowBlasphemerVariables => HasTraitActive(OracleTraitCalculator.BlasphemerBaseId);

    /// <summary>是否显示与海潮同歌的高歌状态变量（依赖基础特性与海潮同歌）。</summary>
    public bool ShowHighSongVariables => HasTraitActive(SelenaTraitCalculator.TideBaseId);

    /// <summary>当前英雄是否拥有独立变量。</summary>
    public bool HasHeroVariables => ShowDivineGiftVariables || ShowHeatVariables || ShowDivineRealmVariables || ShowBlasphemerVariables || ShowHighSongVariables;

    /// <summary>当前英雄没有独立变量时显示提示。</summary>
    public bool ShowNoHeroVariables => !HasHeroVariables;

    /// <summary>当前英雄独立变量区标题。</summary>
    public string HeroVariablesTitle => _state.HeroTraits is { } selection
        ? $"英雄独立变量 · {selection.Hero.Name}"
        : "英雄独立变量";

    /// <summary>没有独立变量时的提示。</summary>
    public string NoHeroVariablesHint => "当前英雄没有可配置的独立变量；变量区按所选英雄及其激活的特性自动切换，依赖英雄特性的机制只有选择对应特性后才会显示，后续登记的英雄同样在此登记可选变量。";

    /// <summary>配置项·枪3：是否手动覆盖有效升温层数。</summary>
    public bool EnableManualHeat
    {
        get => _state.UseManualHeat;
        set
        {
            if (_state.UseManualHeat == value)
            {
                return;
            }

            _state.UseManualHeat = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ManualHeatSummaryText));
        }
    }

    /// <summary>配置项·枪3：手动有效升温层数（0 ~ 200）。</summary>
    public string ManualHeatStacksText
    {
        get => _manualHeatStacksText;
        set
        {
            _manualHeatStacksText = value;
            if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
            {
                double clamped = Math.Clamp(parsed, 0, 200);
                if (Math.Abs(_state.ManualHeatStacks - clamped) > 1e-9)
                {
                    _state.ManualHeatStacks = clamped;
                }
            }

            OnPropertyChanged();
            OnPropertyChanged(nameof(ManualHeatSummaryText));
        }
    }

    /// <summary>枪3 手动热量变量说明。</summary>
    public string ManualHeatSummaryText => _state.UseManualHeat
        ? $"手动覆盖生效：枪3 有效升温层数按 {FormatNumber(_state.ManualHeatStacks)} 层参与 45 / 75 级升温伤害与战火永燃攻速；不改变温度循环 / 红温覆盖率。"
        : "未启用手动热量：枪3 使用自动温度循环（升温满层 / 红温 / 过热按自动温度循环长期期望计算）。";

    /// <summary>配置项「移动和距离」（多选，2027-01-01 起）：停止移动 / 正在移动 / 近处作战相互独立。</summary>
    public bool IsMovementStationary
    {
        get => _state.IsStationary;
        set
        {
            if (_state.IsStationary == value) return;
            _state.IsStationary = value;
            OnPropertyChanged();
        }
    }

    /// <summary>移动和距离（多选）：正在移动。</summary>
    public bool IsMovementMoving
    {
        get => _state.IsMoving;
        set
        {
            if (_state.IsMoving == value) return;
            _state.IsMoving = value;
            OnPropertyChanged();
        }
    }

    /// <summary>移动和距离（多选）：近处作战。</summary>
    public bool IsMovementNearCombat
    {
        get => _state.IsNearEnemyCombat;
        set
        {
            if (_state.IsNearEnemyCombat == value) return;
            _state.IsNearEnemyCombat = value;
            OnPropertyChanged();
        }
    }

    public bool HasDeflection
    {
        get => _state.HasDeflection;
        set
        {
            if (_state.HasDeflection == value) return;
            _state.HasDeflection = value;
            if (value)
            {
                int cap = CoreTalentRules.DeflectionMaxStacks(BuildAffixListBuilder.Build(_state));
                _state.DeflectionStacks = cap;
                _deflectionStacksText = cap.ToString(CultureInfo.InvariantCulture);
                OnPropertyChanged(nameof(DeflectionStacksText));
            }
            OnPropertyChanged();
            OnPropertyChanged(nameof(DeflectionSummaryText));
        }
    }

    public string DeflectionSummaryText => _state.HasDeflection && _state.DeflectionStacks > 0
        ? $"当前 {_state.DeflectionStacks} 层：受到的击中伤害额外 -{FormatNumber(Math.Min(_state.DeflectionStacks * GameConstants.DeflectionDamageReductionPerStackPercent, GameConstants.DeflectionFortitudeReductionCapPercent))}%（封顶 {FormatNumber(GameConstants.DeflectionFortitudeReductionCapPercent)}%）；受击时消耗全部层数；当前上限 {_deflectionCap} 层（可填超过上限的层数，减伤按封顶计）"
        : $"未拥有偏斜：每层使受到的击中伤害额外 -{FormatNumber(GameConstants.DeflectionDamageReductionPerStackPercent)}%；受击时消耗全部层数；基础上限 {GameConstants.DeflectionBaseMaxStacks} 层（装备 / 天赋可提高，当前 {_deflectionCap} 层；可填超过上限的层数，减伤封顶 {FormatNumber(GameConstants.DeflectionFortitudeReductionCapPercent)}%）";

    public bool HasFortitude
    {
        get => _state.HasFortitude;
        set
        {
            if (_state.HasFortitude == value) return;
            _state.HasFortitude = value;
            if (value)
            {
                int cap = CoreTalentRules.FortitudeMaxStacks(BuildAffixListBuilder.Build(_state));
                _state.FortitudeStacks = cap;
                _fortitudeStacksText = cap.ToString(CultureInfo.InvariantCulture);
                OnPropertyChanged(nameof(FortitudeStacksText));
            }
            OnPropertyChanged();
            OnPropertyChanged(nameof(FortitudeSummaryText));
        }
    }

    public string FortitudeSummaryText => _state.HasFortitude && _state.FortitudeStacks > 0
        ? $"当前 {_state.FortitudeStacks} 层：受到的击中伤害额外 -{FormatNumber(Math.Min(_state.FortitudeStacks * GameConstants.FortitudeDamageReductionPerStackPercent, GameConstants.DeflectionFortitudeReductionCapPercent))}%（封顶 {FormatNumber(GameConstants.DeflectionFortitudeReductionCapPercent)}%）；持续 {GameConstants.FortitudeDurationSeconds:0} 秒；当前上限 {_fortitudeCap} 层（可填超过上限的层数，减伤按封顶计）"
        : $"未拥有强硬：每层使受到的击中伤害额外 -{FormatNumber(GameConstants.FortitudeDamageReductionPerStackPercent)}%，持续 {GameConstants.FortitudeDurationSeconds:0} 秒；基础上限 {GameConstants.FortitudeBaseMaxStacks} 层（装备 / 天赋可提高，当前 {_fortitudeCap} 层；可填超过上限的层数，减伤封顶 {FormatNumber(GameConstants.DeflectionFortitudeReductionCapPercent)}%）";

    /// <summary>偏斜当前最大层数上限（基础 4 层 + 词缀「偏斜层数上限」，显示在层数输入框右侧；可填超过上限的层数）。</summary>
    public int DeflectionCap => _deflectionCap;

    public string DeflectionMaxCapText => $"最大 {_deflectionCap} 层";

    /// <summary>强硬当前最大层数上限（基础 3 层 + 词缀「强硬层数上限」，显示在层数输入框右侧；可填超过上限的层数）。</summary>
    public int FortitudeCap => _fortitudeCap;

    public string FortitudeMaxCapText => $"最大 {_fortitudeCap} 层";

    // ==================== 入定 / 王权 / 樊笼（2027-01-01 新状态，默认勾选满层） ====================

    /// <summary>配置项：是否拥有入定（上限 5 层，默认勾选满层）。</summary>
    public bool IsMeditationEnabled
    {
        get => _state.IsMeditationEnabled;
        set
        {
            if (_state.IsMeditationEnabled == value) return;
            _state.IsMeditationEnabled = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(NewLayerStateSummaryText));
        }
    }

    /// <summary>入定层数输入文本（0 ~ 5）。</summary>
    public string MeditationStacksText
    {
        get => _meditationStacksText;
        set
        {
            string text = value ?? string.Empty;
            if (!SetProperty(ref _meditationStacksText, text)) return;
            if (TryParseNonNegativeInt(text, out int n))
            {
                int clamped = Math.Clamp(n, 0, LayerStateSnapshot.MeditationCap);
                if (_state.MeditationStacks != clamped) _state.MeditationStacks = clamped;
                if (clamped != n)
                {
                    _meditationStacksText = clamped.ToString(CultureInfo.InvariantCulture);
                    OnPropertyChanged(nameof(MeditationStacksText));
                }

                OnPropertyChanged(nameof(NewLayerStateSummaryText));
            }
        }
    }

    /// <summary>配置项：是否拥有王权（上限 10 层，默认勾选满层）。</summary>
    public bool IsSovereigntyEnabled
    {
        get => _state.IsSovereigntyEnabled;
        set
        {
            if (_state.IsSovereigntyEnabled == value) return;
            _state.IsSovereigntyEnabled = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(NewLayerStateSummaryText));
        }
    }

    /// <summary>王权层数输入文本（0 ~ 10）。</summary>
    public string SovereigntyStacksText
    {
        get => _sovereigntyStacksText;
        set
        {
            string text = value ?? string.Empty;
            if (!SetProperty(ref _sovereigntyStacksText, text)) return;
            if (TryParseNonNegativeInt(text, out int n))
            {
                int clamped = Math.Clamp(n, 0, LayerStateSnapshot.SovereigntyCap);
                if (_state.SovereigntyStacks != clamped) _state.SovereigntyStacks = clamped;
                if (clamped != n)
                {
                    _sovereigntyStacksText = clamped.ToString(CultureInfo.InvariantCulture);
                    OnPropertyChanged(nameof(SovereigntyStacksText));
                }

                OnPropertyChanged(nameof(NewLayerStateSummaryText));
            }
        }
    }

    /// <summary>配置项：是否拥有樊笼（上限 4 层，默认勾选满层，叠乘）。</summary>
    public bool IsCageEnabled
    {
        get => _state.IsCageEnabled;
        set
        {
            if (_state.IsCageEnabled == value) return;
            _state.IsCageEnabled = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(NewLayerStateSummaryText));
        }
    }

    /// <summary>樊笼层数输入文本（0 ~ 4）。</summary>
    public string CageStacksText
    {
        get => _cageStacksText;
        set
        {
            string text = value ?? string.Empty;
            if (!SetProperty(ref _cageStacksText, text)) return;
            if (TryParseNonNegativeInt(text, out int n))
            {
                int clamped = Math.Clamp(n, 0, LayerStateSnapshot.CageCap);
                if (_state.CageStacks != clamped) _state.CageStacks = clamped;
                if (clamped != n)
                {
                    _cageStacksText = clamped.ToString(CultureInfo.InvariantCulture);
                    OnPropertyChanged(nameof(CageStacksText));
                }

                OnPropertyChanged(nameof(NewLayerStateSummaryText));
            }
        }
    }

    /// <summary>入定 / 王权 / 樊笼当前生效摘要。</summary>
    public string NewLayerStateSummaryText
    {
        get
        {
            var parts = new List<string>();
            if (_state.IsMeditationEnabled && _state.MeditationStacks > 0)
            {
                parts.Add($"入定 {_state.MeditationStacks} 层：连续攻击伤害递增 +{FormatNumber(_state.MeditationStacks * LayerStateSnapshot.MeditationMultistrikeIncrementPerStackPercent)}%，受到伤害额外 -{FormatNumber(_state.MeditationStacks * LayerStateSnapshot.MeditationTakenReductionPerStackPercent)}%");
            }

            if (_state.IsSovereigntyEnabled && _state.SovereigntyStacks > 0)
            {
                parts.Add($"王权 {_state.SovereigntyStacks} 层：引导技能额外 +{FormatNumber(_state.SovereigntyStacks * LayerStateSnapshot.SovereigntyChannelDamagePerStackPercent)}% 伤害，受到伤害额外 -{FormatNumber(_state.SovereigntyStacks * LayerStateSnapshot.SovereigntyTakenReductionPerStackPercent)}%");
            }

            if (_state.IsCageEnabled && _state.CageStacks > 0)
            {
                parts.Add($"樊笼 {_state.CageStacks} 层：冰冷伤害额外 ×{FormatNumber(Math.Pow(1 + LayerStateSnapshot.CageColdDamagePerStackPercent / 100.0, _state.CageStacks))}，持续承伤 ×{FormatNumber(Math.Pow(1 - LayerStateSnapshot.CageDotTakenReductionPerStackPercent / 100.0, _state.CageStacks))}（叠乘）");
            }

            return parts.Count > 0 ? string.Join("；", parts) : "未启用入定 / 王权 / 樊笼（均未勾选或层数为 0）";
        }
    }

    /// <summary>词缀列表中是否存在「法术迸发上限」层数（法术迸发层数 > 0 时才显示每秒触发次数配置）。</summary>
    public bool HasSpellBurstStacks => _spellBurstStacks > 0;

    /// <summary>词缀列表变化时重读偏斜 / 强硬层数上限与法术迸发层数。</summary>
    private void RefreshStatusCaps()
    {
        try
        {
            BuildAffixList list = BuildAffixListBuilder.Build(_state);
            _deflectionCap = CoreTalentRules.DeflectionMaxStacks(list);
            _fortitudeCap = CoreTalentRules.FortitudeMaxStacks(list);
            _spellBurstStacks = SpellBurstCalculator.Resolve(list).CapStacks;
        }
        catch
        {
            _deflectionCap = GameConstants.DeflectionBaseMaxStacks;
            _fortitudeCap = GameConstants.FortitudeBaseMaxStacks;
            _spellBurstStacks = 0;
        }

        OnPropertyChanged(nameof(DeflectionCap));
        OnPropertyChanged(nameof(DeflectionMaxCapText));
        OnPropertyChanged(nameof(DeflectionSummaryText));
        OnPropertyChanged(nameof(FortitudeCap));
        OnPropertyChanged(nameof(FortitudeMaxCapText));
        OnPropertyChanged(nameof(FortitudeSummaryText));
        OnPropertyChanged(nameof(HasSpellBurstStacks));
        OnPropertyChanged(nameof(SpellBurstSummaryText));
    }

    // ==================== 神赐（英雄特性：众神之伟智） ====================

    /// <summary>神赐是否生效（默认常驻）。勾选后按「本次消耗的聚能祝福层数」计算神赐相关特性增益。</summary>
    public bool EnableDivineGift
    {
        get => _state.IsDivineGiftEnabled;
        set
        {
            if (_state.IsDivineGiftEnabled == value)
            {
                return;
            }

            _state.IsDivineGiftEnabled = value;
            if (value)
            {
                RefreshCaps(applyToStacks: false);
                SetDivineGiftStacks(_focusCap, auto: true);
            }

            OnPropertyChanged();
            OnPropertyChanged(nameof(DivineGiftSummaryText));
        }
    }

    /// <summary>本次神赐消耗的聚能祝福层数（默认 = 聚能祝福上限，手动输入不超过上限）。</summary>
    public string DivineGiftStacksText
    {
        get => _divineStacksText;
        set
        {
            string text = value ?? string.Empty;
            if (!SetProperty(ref _divineStacksText, text))
            {
                return;
            }

            if (TryParseNonNegativeInt(text, out int n))
            {
                int clamped = Math.Min(n, _focusCap);
                _divineAuto = clamped >= _focusCap;
                if (_state.DivineGiftConsumedFocusStacks != clamped)
                {
                    _state.DivineGiftConsumedFocusStacks = clamped;
                }

                if (clamped != n)
                {
                    _divineStacksText = clamped.ToString(CultureInfo.InvariantCulture);
                    OnPropertyChanged(nameof(DivineGiftStacksText));
                }

                OnPropertyChanged(nameof(DivineGiftSummaryText));
            }
        }
    }

    /// <summary>神赐消耗层数的默认值说明（取聚能祝福上限，含公正预言的上限转移修正）。</summary>
    public string DivineGiftCapText => $"默认取聚能祝福上限 {_focusCap} 层";

    /// <summary>神赐区块状态汇总。</summary>
    public string DivineGiftSummaryText
    {
        get
        {
            if (!_state.IsDivineGiftEnabled)
            {
                return "未启用神赐：神赐相关增益（满层聚能额外伤害 / 轮回·告别每层叠层 / 人造月亮等）不计入计算。";
            }

            if (!_state.IsFocusBlessingEnabled)
            {
                return "神赐常驻生效：未勾选聚能祝福（当前 0 层），神赐实际消耗 0 层；勾选聚能祝福后按 min(神赐消耗, 当前聚能祝福层数) 计算满层额外伤害与轮回 / 告别叠层。";
            }

            int configured = _state.DivineGiftConsumedFocusStacks;
            int available = Math.Max(0, _state.FocusBlessingStacks);
            int consumed = Math.Min(configured, available);
            bool full = _focusCap > 0 && consumed >= _focusCap;
            string clamp = configured > consumed ? $"（配置消耗 {configured} 层，按当前聚能祝福 {available} 层计）" : string.Empty;
            return $"神赐常驻生效：本次消耗聚能祝福 {consumed} 层{clamp}（聚能上限 {_focusCap} 层{(full ? "，聚能祝福满层触发满层额外伤害" : string.Empty)}）；"
                + "每消耗一层驱动轮回预言（额外伤害，最多 5 层）、告别预言（双倍几率，最多 8 次）等叠层。";
        }
    }

    // ==================== 伤害幸运 / 伤害特别幸运 ====================

    /// <summary>配置项「伤害幸运」：外部来源（特性 / 词缀 / 当前技能文本）授予伤害幸运时锁定勾选，不可取消。</summary>
    public bool EnableDamageLuck
    {
        get => _state.IsDamageLuckyEnabled || _damageLuckyLocked;
        set
        {
            if (_damageLuckyLocked)
            {
                // 锁定期间不可取消：通知界面恢复为勾选态
                OnPropertyChanged();
                return;
            }

            if (_state.IsDamageLuckyEnabled == value)
            {
                return;
            }

            _state.IsDamageLuckyEnabled = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(DamageLuckSummaryText));
            OnPropertyChanged(nameof(DamageSuperLuckySummaryText));
            OnPropertyChanged(nameof(EnableDamageSuperLucky));
        }
    }

    /// <summary>配置项「伤害特别幸运」（roll 三次取最高值，覆盖伤害幸运）。外部来源授予时锁定勾选。</summary>
    public bool EnableDamageSuperLucky
    {
        get => _state.IsDamageSuperLuckyEnabled || _damageSuperLuckyLocked;
        set
        {
            if (_damageSuperLuckyLocked)
            {
                // 锁定期间不可取消：通知界面恢复为勾选态
                OnPropertyChanged();
                return;
            }

            if (_state.IsDamageSuperLuckyEnabled == value)
            {
                return;
            }

            _state.IsDamageSuperLuckyEnabled = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(DamageLuckSummaryText));
            OnPropertyChanged(nameof(DamageSuperLuckySummaryText));
            OnPropertyChanged(nameof(EnableDamageSuperLucky));
        }
    }

    /// <summary>「伤害幸运」是否因外部来源锁定勾选（锁定后复选框禁用且恒为勾选）。</summary>
    public bool DamageLuckLocked => _damageLuckyLocked;

    /// <summary>「伤害特别幸运」是否因外部来源锁定勾选。</summary>
    public bool DamageSuperLuckyLocked => _damageSuperLuckyLocked;

    public bool CanEditDamageLuck => !_damageLuckyLocked;

    public bool CanEditDamageSuperLucky => !_damageSuperLuckyLocked;

    public string DamageLuckToolTip
    {
        get
        {
            string baseline = "伤害幸运：伤害随机值 roll 两次取较高值；启用后基础点伤（技能面板 / 武器基础 / 附加点伤）不再取均值，"
                + "按均匀分布 2 次取高的期望 E = 下限 + 2/3 × (上限 − 下限) 计算。";
            return _damageLuckyLocked
                ? baseline + "\n已由以下来源授予（锁定勾选，不可取消）：\n· " + string.Join("\n· ", _luckSources)
                : baseline;
        }
    }

    public string DamageSuperLuckyToolTip
    {
        get
        {
            string baseline = "伤害特别幸运：伤害随机值 roll 三次取最高值；启用后基础点伤按均匀分布 3 次取高的期望 E = 下限 + 3/4 × (上限 − 下限) 计算（覆盖伤害幸运）。";
            return _damageSuperLuckyLocked
                ? baseline + "\n已由以下来源授予（锁定勾选，不可取消）：\n· " + string.Join("\n· ", _superLuckSources)
                : baseline;
        }
    }

    public string DamageLuckSummaryText
    {
        get
        {
            if (_damageLuckyLocked)
            {
                return $"已锁定勾选（来源：{string.Join("；", _luckSources)}）→ 基础点伤按 roll 2 次取高期望计算（E = 下限 + 2/3 × (上限 − 下限)）。";
            }

            return _state.IsDamageLuckyEnabled
                ? "已启用：基础点伤按 roll 2 次取高期望计算（E = 下限 + 2/3 × (上限 − 下限)）。"
                : "未启用：基础点伤区间取均值（roll 1 次）。";
        }
    }

    public string DamageSuperLuckySummaryText
    {
        get
        {
            if (_damageSuperLuckyLocked)
            {
                return $"已锁定勾选（来源：{string.Join("；", _superLuckSources)}）→ 基础点伤按 roll 3 次取高期望计算（E = 下限 + 3/4 × (上限 − 下限)）。";
            }

            return _state.IsDamageSuperLuckyEnabled
                ? "已启用：基础点伤按 roll 3 次取高期望计算（E = 下限 + 3/4 × (上限 − 下限)），覆盖伤害幸运。"
                : "未启用：基础点伤区间按 roll 1 次（均值）或伤害幸运（roll 2 次）计算。";
        }
    }

    /// <summary>已勾选祝福的生效汇总（一行）；未勾选任何祝福时说明保持原样汇总。</summary>
    public string EffectSummaryText
    {
        get
        {
            var parts = new List<string>(3);
            if (_state.IsFocusBlessingEnabled)
            {
                parts.Add($"聚能祝福 {_state.FocusBlessingStacks} 层 → 额外 +{FormatNumber(GameConstants.FocusBlessingExtraDamagePerStackPercent * _state.FocusBlessingStacks)}% 伤害");
            }

            if (_state.IsTenacityBlessingEnabled)
            {
                double factor = Math.Pow(1.0 - GameConstants.TenacityBlessingDamageReductionPerStackPercent / 100.0, _state.TenacityBlessingStacks);
                parts.Add($"坚韧祝福 {_state.TenacityBlessingStacks} 层 → 受到的伤害 -{FormatNumber((1.0 - factor) * 100.0)}%（叠乘）");
            }

            if (_state.IsAgilityBlessingEnabled)
            {
                parts.Add($"灵动祝福 {_state.AgilityBlessingStacks} 层 → +{FormatNumber(GameConstants.AgilityBlessingSpeedPerStackPercent * _state.AgilityBlessingStacks)}% 攻击和施法速度，额外 +{FormatNumber(GameConstants.AgilityBlessingExtraDamagePerStackPercent * _state.AgilityBlessingStacks)}% 伤害");
            }

            return parts.Count == 0
                ? "未勾选任何祝福：不注入祝福基础效果，相关条件词缀保持原样汇总。"
                : "生效：" + string.Join(" · ", parts);
        }
    }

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
                OnPropertyChanged(nameof(MonsterArmorShortText));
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

    /// <summary>怪物属性单行内显示的护甲简述（完整说明见 <see cref="MonsterArmorSummaryText"/> 与下方提示）。</summary>
    public string MonsterArmorShortText
    {
        get
        {
            double raw = Math.Min(GameConstants.ArmorDamageReductionCap * 100.0, ArmorFormula.MonsterReduction(_state.MonsterArmor) * 100.0);
            return $"减伤 {FormatNumber(raw)}%";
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

    /// <summary>怪物属性单行内显示的抗性简述（完整说明见 <see cref="MonsterResistanceSummaryText"/> 与下方提示）。</summary>
    public string MonsterResistanceShortText => "四系共用";

    // ==================== 法术迸发触发频率 ====================

    /// <summary>每秒迸发触发次数文本（0.5 ~ 30 次/秒；迸发基础 0 层，仅由「法术迸发上限」词缀获得层数；空串 / 非法中间态保留文本，失焦恢复）。</summary>
    public string SpellBurstTriggersPerSecondText
    {
        get => _spellBurstTriggersText;
        set
        {
            string text = value ?? string.Empty;
            if (!SetProperty(ref _spellBurstTriggersText, text))
            {
                return;
            }

            if (TryParseDouble(text, out double v))
            {
                double clamped = Math.Clamp(v,
                    GameConstants.MinSpellBurstTriggersPerSecond, GameConstants.MaxSpellBurstTriggersPerSecond);
                if (Math.Abs(_state.SpellBurstTriggersPerSecond - clamped) > 1e-9)
                {
                    _state.SpellBurstTriggersPerSecond = clamped;
                }

                if (Math.Abs(clamped - v) > 1e-9)
                {
                    _spellBurstTriggersText = FormatNumber(clamped);
                    OnPropertyChanged(nameof(SpellBurstTriggersPerSecondText));
                }

                OnPropertyChanged(nameof(SpellBurstSummaryText));
            }
        }
    }

    /// <summary>法术迸发触发频率与增伤公式说明。</summary>
    public string SpellBurstSummaryText =>
        $"当前每秒触发 {FormatNumber(_state.SpellBurstTriggersPerSecond)} 次（可填 {FormatNumber(GameConstants.MinSpellBurstTriggersPerSecond)} ~ {FormatNumber(GameConstants.MaxSpellBurstTriggersPerSecond)}）；"
        + "迸发基础 0 层，仅由「法术迸发上限」词缀获得层数；法术技能「技能模式」选择「迸发」时，速度改用本配置的每秒触发次数（施法速度不计入），额外乘区乘入 迸发层数 × 迸发专有增伤乘区";

    // ==================== 编年史状态（怪物 5 类 / 角色 8 类，默认满层） ====================

    public bool IsMonsterParalysisControl
    {
        get => _state.IsMonsterParalysisControl;
        set => SetStatusFlag(v => _state.IsMonsterParalysisControl = v, value);
    }

    public bool IsMonsterFrail
    {
        get => _state.IsMonsterFrail;
        set => SetStatusFlag(v => _state.IsMonsterFrail = v, value);
    }

    public bool IsMonsterFireInfiltration
    {
        get => _state.IsMonsterFireInfiltration;
        set => SetStatusFlag(v => _state.IsMonsterFireInfiltration = v, value);
    }

    public bool IsMonsterLightningInfiltration
    {
        get => _state.IsMonsterLightningInfiltration;
        set => SetStatusFlag(v => _state.IsMonsterLightningInfiltration = v, value);
    }

    public bool IsMonsterColdInfiltration
    {
        get => _state.IsMonsterColdInfiltration;
        set => SetStatusFlag(v => _state.IsMonsterColdInfiltration = v, value);
    }

    public bool IsCharacterSpellAggression
    {
        get => _state.IsCharacterSpellAggression;
        set => SetStatusFlag(v => _state.IsCharacterSpellAggression = v, value);
    }

    public bool IsCharacterAttackAggression
    {
        get => _state.IsCharacterAttackAggression;
        set => SetStatusFlag(v => _state.IsCharacterAttackAggression = v, value);
    }

    public bool IsCharacterFerocity
    {
        get => _state.IsCharacterFerocity;
        set => SetStatusFlag(v => _state.IsCharacterFerocity = v, value);
    }

    public bool IsCharacterProfane
    {
        get => _state.IsCharacterProfane;
        set => SetStatusFlag(v => _state.IsCharacterProfane = v, value);
    }

    public bool IsCharacterTorment
    {
        get => _state.IsCharacterTorment;
        set => SetStatusFlag(v => _state.IsCharacterTorment = v, value);
    }

    public bool IsCharacterFightingWill
    {
        get => _state.IsCharacterFightingWill;
        set => SetStatusFlag(v => _state.IsCharacterFightingWill = v, value);
    }

    public bool IsCharacterBlur
    {
        get => _state.IsCharacterBlur;
        set => SetStatusFlag(v => _state.IsCharacterBlur = v, value);
    }

    public bool IsCharacterBarrier
    {
        get => _state.IsCharacterBarrier;
        set => SetStatusFlag(v => _state.IsCharacterBarrier = v, value);
    }

    public bool IsCharacterSwift
    {
        get => _state.IsCharacterSwift;
        set => SetStatusFlag(v => _state.IsCharacterSwift = v, value);
    }

    /// <summary>当前勾选的编年史状态摘要（含满层信息与状态效果词缀说明）。</summary>
    public string StatusEffectsSummaryText
    {
        get
        {
            var active = new List<string>();
            if (_state.IsMonsterParalysisControl) active.Add("怪物·瘫痪（受伤 +15%，控制类）");
            if (_state.IsMonsterFrail) active.Add("怪物·软弱（受法术伤害 +15%）");
            if (_state.IsMonsterFireInfiltration) active.Add("怪物·火焰渗透（受火伤 +13%）");
            if (_state.IsMonsterLightningInfiltration) active.Add("怪物·闪电渗透（受电伤 +13%）");
            if (_state.IsMonsterColdInfiltration) active.Add("怪物·冰冷渗透（受冰伤 +13%）");
            if (_state.IsCharacterSpellAggression) active.Add("角色·法术激进（+7% 施法速度/法术伤害）");
            if (_state.IsCharacterAttackAggression) active.Add("角色·攻击激进（+5% 攻速/攻击伤害，+10% 移动速度）");
            if (_state.IsCharacterFerocity) active.Add("角色·刚猛（+10% 物理伤害，-3% 受到伤害）");
            if (_state.IsCharacterProfane) active.Add("角色·邪祟（+7% 腐蚀伤害与凋零/恶化持续时间）");
            if (_state.IsCharacterTorment) active.Add($"角色·折磨（满 {GameConstants.TormentMaxStacks} 层，持续伤害 +{GameConstants.TormentDotDamagePerStackPercent * GameConstants.TormentMaxStacks}%）");
            if (_state.IsCharacterFightingWill) active.Add($"角色·战意（满 {GameConstants.FightingWillMaxPoints} 点，+{GameConstants.FightingWillCritValuePerPointPercent * GameConstants.FightingWillMaxPoints}% 暴击值）");
            if (_state.IsCharacterBlur) active.Add($"角色·迷踪（满 {GameConstants.BlurMaxPoints} 点，{GameConstants.BlurAvoidDamagePerPointPercent * GameConstants.BlurMaxPoints}% 避免伤害）");
            if (_state.IsCharacterBarrier) active.Add($"角色·屏障（{GameConstants.BarrierPoolPercentOfLifeAndShield}% 生命+护盾防御罩，吸收 {GameConstants.BarrierHitDamageAbsorptionPercent}% 击中伤害）");
            if (_state.IsCharacterSwift) active.Add($"角色·迅捷（+{GameConstants.SwiftExtraSpeedPercent}% 攻击/施法/移动速度，位移技能冷却回复速度 +{GameConstants.SwiftExtraSpeedPercent}%）");
            return active.Count == 0
                ? "未勾选编年史状态；勾选后按满层计算，并受「+X% XX效果」「+X% 控制类状态效果」等词缀放大。"
                : "已生效（满层 × 实际状态效果）：" + string.Join("；", active);
        }
    }

    private void SetStatusFlag(Action<bool> setter, bool value)
    {
        setter(value);
        OnPropertyChanged(nameof(StatusEffectsSummaryText));
        OnPropertyChanged(nameof(EffectSummaryText));
    }

    private void NotifyStatusFlagsChanged()
    {
        foreach (string name in new[]
                 {
                     nameof(IsMonsterParalysisControl), nameof(IsMonsterFrail),
                     nameof(IsMonsterFireInfiltration), nameof(IsMonsterLightningInfiltration), nameof(IsMonsterColdInfiltration),
                     nameof(IsCharacterSpellAggression), nameof(IsCharacterAttackAggression), nameof(IsCharacterFerocity),
                     nameof(IsCharacterProfane), nameof(IsCharacterTorment), nameof(IsCharacterFightingWill),
                     nameof(IsCharacterBlur), nameof(IsCharacterBarrier), nameof(IsCharacterSwift),
                 })
        {
            OnPropertyChanged(name);
        }

        OnPropertyChanged(nameof(StatusEffectsSummaryText));
    }

    // ==================== 新增配置：怪物被点燃/创伤/凋零、资源与纽带 ====================

    public bool IsMonsterIgnited
    {
        get => _state.IsMonsterIgnited;
        set { if (_state.IsMonsterIgnited != value) { _state.IsMonsterIgnited = value; OnPropertyChanged(); } }
    }

    public bool IsMonsterTrauma
    {
        get => _state.IsMonsterTrauma;
        set { if (_state.IsMonsterTrauma != value) { _state.IsMonsterTrauma = value; OnPropertyChanged(); } }
    }

    public bool IsMonsterWithered
    {
        get => _state.IsMonsterWithered;
        set { if (_state.IsMonsterWithered != value) { _state.IsMonsterWithered = value; OnPropertyChanged(); } }
    }

    public bool IsMonsterFrozen
    {
        get => _state.IsMonsterFrozen;
        set { if (_state.IsMonsterFrozen != value) { _state.IsMonsterFrozen = value; OnPropertyChanged(); } }
    }

    public string DominanceText
    {
        get => _dominanceText;
        set
        {
            string text = value ?? string.Empty;
            if (!SetProperty(ref _dominanceText, text)) return;
            if (TryParseDouble(text, out double n) && !double.IsNaN(n) && !double.IsInfinity(n))
            {
                _state.Dominance = n;
                OnPropertyChanged(nameof(DominanceText));
            }
        }
    }

    public string RecentManaConsumedText
    {
        get => _recentManaConsumedText;
        set
        {
            string text = value ?? string.Empty;
            if (!SetProperty(ref _recentManaConsumedText, text)) return;
            if (TryParseNonNegativeDouble(text, out double n))
            {
                _state.RecentManaConsumed = n;
                OnPropertyChanged(nameof(RecentManaConsumedText));
            }
        }
    }

    /// <summary>配置项「最近消耗生命」（2026-12-31 新增；后续相关词缀从此处读取）。</summary>
    public string RecentLifeConsumedText
    {
        get => _recentLifeConsumedText;
        set
        {
            string text = value ?? string.Empty;
            if (!SetProperty(ref _recentLifeConsumedText, text)) return;
            if (TryParseNonNegativeDouble(text, out double n))
            {
                _state.RecentLifeConsumed = n;
                OnPropertyChanged(nameof(RecentLifeConsumedText));
            }
        }
    }

    public string SealedManaText
    {
        get => _sealedManaText;
        set
        {
            string text = value ?? string.Empty;
            if (!SetProperty(ref _sealedManaText, text)) return;
            if (TryParseNonNegativeDouble(text, out double n))
            {
                _state.SealedMana = n;
                OnPropertyChanged(nameof(SealedManaText));
            }
        }
    }

    public string SealedLifeText
    {
        get => _sealedLifeText;
        set
        {
            string text = value ?? string.Empty;
            if (!SetProperty(ref _sealedLifeText, text)) return;
            if (TryParseNonNegativeDouble(text, out double n))
            {
                _state.SealedLife = n;
                OnPropertyChanged(nameof(SealedLifeText));
            }
        }
    }

    public bool HasBond
    {
        get => _state.HasBond;
        set { if (_state.HasBond != value) { _state.HasBond = value; OnPropertyChanged(); } }
    }

    public bool RecentIntelligentConstructSkillCast
    {
        get => _state.RecentIntelligentConstructSkillCast;
        set { if (_state.RecentIntelligentConstructSkillCast != value) { _state.RecentIntelligentConstructSkillCast = value; OnPropertyChanged(); } }
    }

    public bool RecentMagusSkillCast
    {
        get => _state.RecentMagusSkillCast;
        set { if (_state.RecentMagusSkillCast != value) { _state.RecentMagusSkillCast = value; OnPropertyChanged(); } }
    }

    // ==================== 条件类词缀开关（2027-01-02 新增） ====================

    /// <summary>生命值未满：供「生命值未满时，每秒自然回复 N% 生命」等词缀使用。</summary>
    public bool IsLifeNotFull
    {
        get => _state.IsLifeNotFull;
        set { if (_state.IsLifeNotFull != value) { _state.IsLifeNotFull = value; OnPropertyChanged(); } }
    }

    /// <summary>魔力未满：勾选时「非满魔时…」生效，「满魔时…」不生效；不勾选视为满魔。</summary>
    public bool IsManaNotFull
    {
        get => _state.IsManaNotFull;
        set { if (_state.IsManaNotFull != value) { _state.IsManaNotFull = value; OnPropertyChanged(); } }
    }

    /// <summary>护盾未满：供「非满护盾时，+N% 攻击、施法和移动速度」等词缀使用。</summary>
    public bool IsShieldNotFull
    {
        get => _state.IsShieldNotFull;
        set { if (_state.IsShieldNotFull != value) { _state.IsShieldNotFull = value; OnPropertyChanged(); } }
    }

    /// <summary>法术迸发充能中：供「法术迸发充能时，每秒自然回复 N% 生命 / 护盾」等词缀使用。</summary>
    public bool IsSpellBurstCharging
    {
        get => _state.IsSpellBurstCharging;
        set { if (_state.IsSpellBurstCharging != value) { _state.IsSpellBurstCharging = value; OnPropertyChanged(); } }
    }

    /// <summary>最近释放过激发技能：供「释放激发技能时，召唤物 +N% 暴击值和 N% 暴击伤害」等词缀使用。</summary>
    public bool RecentExcitationSkillCast
    {
        get => _state.RecentExcitationSkillCast;
        set { if (_state.RecentExcitationSkillCast != value) { _state.RecentExcitationSkillCast = value; OnPropertyChanged(); } }
    }

    /// <summary>生命或护盾大于等于 50%：供「生命或护盾大于等于 50% 时，额外 +N% 召唤物伤害」等词缀使用。</summary>
    public bool IsLifeOrShieldAtLeastHalf
    {
        get => _state.IsLifeOrShieldAtLeastHalf;
        set { if (_state.IsLifeOrShieldAtLeastHalf != value) { _state.IsLifeOrShieldAtLeastHalf = value; OnPropertyChanged(); } }
    }

    /// <summary>最近释放过核心技能：不勾选视为「最近未使用过核心技能」（刎颈之刻等词缀）。</summary>
    public bool RecentCoreSkillCast
    {
        get => _state.RecentCoreSkillCast;
        set { if (_state.RecentCoreSkillCast != value) { _state.RecentCoreSkillCast = value; OnPropertyChanged(); } }
    }

    /// <summary>是否在神域范围内（神谕者·众神之化身；默认在神域内）。</summary>
    public bool IsInsideDivineRealm
    {
        get => _state.IsInsideDivineRealm;
        set { if (_state.IsInsideDivineRealm != value) { _state.IsInsideDivineRealm = value; OnPropertyChanged(); } }
    }

    /// <summary>是否处于高歌状态（汐语·赛琳娜「与海潮同歌」；默认高歌，取消勾选为吟游）。</summary>
    public bool IsHighSongStance
    {
        get => _state.IsHighSongStance;
        set { if (_state.IsHighSongStance != value) { _state.IsHighSongStance = value; OnPropertyChanged(); } }
    }

    /// <summary>目标已损生命百分比（神谕者·渎神「亵渎已极」；0~99）。</summary>
    public string EnemyMissingLifePercentText
    {
        get => _enemyMissingLifePercentText;
        set
        {
            string text = value ?? string.Empty;
            if (!SetProperty(ref _enemyMissingLifePercentText, text)) return;
            if (TryParseDouble(text, out double v))
            {
                _state.EnemyMissingLifePercent = Math.Clamp(v, 0, 99);
                OnPropertyChanged(nameof(EnemyMissingLifePercentText));
            }
        }
    }

    /// <summary>角色已损失生命百分比（0~100，默认 50）：生命返还 / 每秒回复已损生命按未封印生命的该比例估算。</summary>
    public string LostLifePercentText
    {
        get => _lostLifePercentText;
        set
        {
            string text = value ?? string.Empty;
            if (!SetProperty(ref _lostLifePercentText, text)) return;
            if (TryParseDouble(text, out double v))
            {
                _state.LostLifePercent = Math.Clamp(v, 0, 100);
                OnPropertyChanged(nameof(LostLifePercentText));
            }
        }
    }

    /// <summary>周围敌人数量：供「周围 20 米内每有一个敌人，+N% 加剧效果，上限 +N%」等词缀使用。</summary>
    public string NearbyEnemyCountText
    {
        get => _nearbyEnemyCountText;
        set
        {
            string text = value ?? string.Empty;
            if (!SetProperty(ref _nearbyEnemyCountText, text)) return;
            if (TryParseNonNegativeInt(text, out int n))
            {
                _state.NearbyEnemyCount = n;
                OnPropertyChanged(nameof(NearbyEnemyCountText));
            }
        }
    }

    /// <summary>
    /// 战吼影响敌人数量（默认 5）：供战吼 / 标记类技能自带「每影响一个敌人，…，上限 N 层」按 min(该值, N) 层折算使用
    /// （2027-01-01 第六批新增）。
    /// </summary>
    public string WarcryEnemyCountText
    {
        get => _warcryEnemyCountText;
        set
        {
            string text = value ?? string.Empty;
            if (!SetProperty(ref _warcryEnemyCountText, text)) return;
            if (TryParseNonNegativeInt(text, out int n))
            {
                _state.WarcryEnemyCount = n;
                OnPropertyChanged(nameof(WarcryEnemyCountText));
            }
        }
    }

    public string BondStacksText
    {
        get => _bondStacksText;
        set
        {
            string text = value ?? string.Empty;
            if (!SetProperty(ref _bondStacksText, text)) return;
            if (TryParseNonNegativeInt(text, out int n))
            {
                _state.BondStacks = n;
                OnPropertyChanged(nameof(BondStacksText));
            }
        }
    }

    /// <summary>配置项「召唤物数量」（2027-01-01 新增；供「具有 N 个召唤物时…」「每拥有一个召唤物…」词缀使用）。</summary>
    public string SummonCountText
    {
        get => _summonCountText;
        set
        {
            string text = value ?? string.Empty;
            if (!SetProperty(ref _summonCountText, text)) return;
            if (TryParseNonNegativeInt(text, out int n))
            {
                _state.SummonCount = n;
                OnPropertyChanged(nameof(SummonCountText));
            }
        }
    }

    // ==================== 怪物是否被冰结 ====================

    /// <summary>
    /// 怪物是否被冰结（勾选后按「冰结值 ÷ 100 × 实际冰结效果」计算每点冰结值额外 +1% 受到冰冷伤害的冰结增伤，仅作用于冰霜元素）。
    /// </summary>
    public bool IsMonsterFrostbitten
    {
        get => _state.IsMonsterFrostbitten;
        set
        {
            if (_state.IsMonsterFrostbitten == value)
            {
                return;
            }

            _state.IsMonsterFrostbitten = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(MonsterFrostbittenSummaryText));
        }
    }

    public string MonsterFrostbittenSummaryText => _state.IsMonsterFrostbitten
        ? "已勾选：按冰结值计算冰结增伤（冰结值 ÷ 100 × 实际冰结效果，独立额外乘区，仅冰霜元素；数值见计算页「其他 · 冰结值 / 冰结效果」）"
        : "未勾选：不计算冰结值增伤（冰霜元素秒伤不乘冰结增伤乘区）";

    // ==================== 怪物是否被麻痹 ====================

    /// <summary>
    /// 怪物是否被麻痹（勾选后按「每层 5% × 实际麻痹效果 × 层数」计算受到的闪电伤害额外增加，独立额外乘区，仅作用于闪电元素）。
    /// 层数默认 10（上限），可手动调整为 1–10。
    /// </summary>
    public bool IsMonsterParalyzed
    {
        get => _state.IsMonsterParalyzed;
        set
        {
            if (_state.IsMonsterParalyzed == value)
            {
                return;
            }

            _state.IsMonsterParalyzed = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(MonsterParalysisSummaryText));
        }
    }

    /// <summary>怪物当前麻痹层数文本（1–10，默认 10；输入超过上限立即收敛回写，空串 / 非法输入失焦时恢复）。</summary>
    public string MonsterParalysisStacksText
    {
        get => _monsterParalysisStacksText;
        set
        {
            string text = value ?? string.Empty;
            if (!SetProperty(ref _monsterParalysisStacksText, text))
            {
                return;
            }

            if (TryParseNonNegativeInt(text, out int n))
            {
                int clamped = Math.Clamp(n, 1, GameConstants.MaxParalysisStacks);
                if (_state.MonsterParalysisStacks != clamped)
                {
                    _state.MonsterParalysisStacks = clamped;
                }

                if (clamped != n)
                {
                    // 低于 1 或超过上限：立即收敛并回写文本
                    _monsterParalysisStacksText = clamped.ToString(CultureInfo.InvariantCulture);
                    OnPropertyChanged(nameof(MonsterParalysisStacksText));
                }

                OnPropertyChanged(nameof(MonsterParalysisSummaryText));
            }
        }
    }

    /// <summary>麻痹层数输入框 ToolTip：说明上下限与逐层独立计时、10% 生命护盾阈值等未模拟的动态规则。</summary>
    public string MonsterParalysisStacksToolTip
        => $"怪物当前麻痹层数（1 ~ {GameConstants.MaxParalysisStacks} 层，默认 {GameConstants.DefaultParalysisStacks} 层，可手动调低）。"
           + $"每层使敌人受到的闪电伤害额外 +{FormatNumber(GameConstants.ParalysisExtraLightningDamagePercentPerStack)}% × 实际麻痹效果（基础 100% + 词缀「麻痹效果」）。"
           + "静态计算取当前层数快照：不模拟闪电击中概率施加、单次击中造成最大护盾与生命之和 10% 伤害补 1 层、默认 2 秒逐层独立衰减。";

    public string MonsterParalysisSummaryText
    {
        get
        {
            if (!_state.IsMonsterParalyzed)
            {
                return "未勾选：不计算麻痹增伤（闪电元素秒伤不乘麻痹乘区）";
            }

            double effect = 100 + _paralysisEffectNetPercent;
            ParalysisSnapshot snapshot = ParalysisSnapshot.Build(true, _state.MonsterParalysisStacks, effect);
            return $"已麻痹 {snapshot.Stacks} 层：实际麻痹效果 {FormatNumber(effect)}%（基础 100% {(_paralysisEffectNetPercent >= 0 ? "+" : string.Empty)}{FormatNumber(_paralysisEffectNetPercent)}%）"
                + $" → 每层额外 +{FormatNumber(snapshot.PerStackPercent)}% 受到闪电伤害 × {snapshot.Stacks} 层 = 额外 +{FormatNumber(snapshot.ExtraDamagePercent)}%"
                + $"（×{snapshot.Factor.ToString("0.###", CultureInfo.InvariantCulture)}，独立额外乘区，仅闪电元素）";
        }
    }

    /// <summary>重新读取词缀列表中的「麻痹效果」净增益（用于配置页摘要展示；异常时回退 0%）。</summary>
    private void RefreshParalysisEffect()
    {
        try
        {
            BuildAffixList list = BuildAffixListBuilder.Build(_state);
            _paralysisEffectNetPercent = AffixStatCalculator.CalculateParalysisEffect(list).ResultValue;
        }
        catch
        {
            _paralysisEffectNetPercent = 0;
        }

        OnPropertyChanged(nameof(MonsterParalysisSummaryText));
    }

    /// <summary>输入框失焦时把空串 / 非法中间文本恢复为当前已生效数值的标准文本。</summary>
    public void FormatInputTexts()
    {
        _focusStacksText = _state.FocusBlessingStacks.ToString(CultureInfo.InvariantCulture);
        _tenacityStacksText = _state.TenacityBlessingStacks.ToString(CultureInfo.InvariantCulture);
        _agilityStacksText = _state.AgilityBlessingStacks.ToString(CultureInfo.InvariantCulture);
        _divineStacksText = _state.DivineGiftConsumedFocusStacks.ToString(CultureInfo.InvariantCulture);
        _monsterArmorText = FormatNumber(_state.MonsterArmor);
        _monsterResistanceText = FormatNumber(_state.MonsterResistancePercent);
        _spellBurstTriggersText = FormatNumber(_state.SpellBurstTriggersPerSecond);
        _monsterParalysisStacksText = _state.MonsterParalysisStacks.ToString(CultureInfo.InvariantCulture);
        _dominanceText = FormatNumber(_state.Dominance);
        _recentManaConsumedText = FormatNumber(_state.RecentManaConsumed);
        _recentLifeConsumedText = FormatNumber(_state.RecentLifeConsumed);
        _sealedManaText = FormatNumber(_state.SealedMana);
        _sealedLifeText = FormatNumber(_state.SealedLife);
        _bondStacksText = _state.BondStacks.ToString(CultureInfo.InvariantCulture);
        _summonCountText = _state.SummonCount.ToString(CultureInfo.InvariantCulture);
        _nearbyEnemyCountText = _state.NearbyEnemyCount.ToString(CultureInfo.InvariantCulture);
        _warcryEnemyCountText = _state.WarcryEnemyCount.ToString(CultureInfo.InvariantCulture);
        _enemyMissingLifePercentText = FormatNumber(_state.EnemyMissingLifePercent);
        _lostLifePercentText = FormatNumber(_state.LostLifePercent);
        OnPropertyChanged(nameof(IsInsideDivineRealm));
        OnPropertyChanged(nameof(IsHighSongStance));
        OnPropertyChanged(nameof(EnemyMissingLifePercentText));
        OnPropertyChanged(nameof(LostLifePercentText));
        OnPropertyChanged(nameof(FocusStacksText));
        OnPropertyChanged(nameof(TenacityStacksText));
        OnPropertyChanged(nameof(AgilityStacksText));
        OnPropertyChanged(nameof(DivineGiftStacksText));
        OnPropertyChanged(nameof(MonsterArmorText));
        OnPropertyChanged(nameof(MonsterResistanceText));
        OnPropertyChanged(nameof(SpellBurstTriggersPerSecondText));
        OnPropertyChanged(nameof(SpellBurstSummaryText));
        OnPropertyChanged(nameof(MonsterParalysisStacksText));
        OnPropertyChanged(nameof(DominanceText));
        OnPropertyChanged(nameof(RecentManaConsumedText));
        OnPropertyChanged(nameof(RecentLifeConsumedText));
        OnPropertyChanged(nameof(SealedManaText));
        OnPropertyChanged(nameof(SealedLifeText));
        OnPropertyChanged(nameof(BondStacksText));
        OnPropertyChanged(nameof(SummonCountText));
        OnPropertyChanged(nameof(NearbyEnemyCountText));
        OnPropertyChanged(nameof(WarcryEnemyCountText));
        OnPropertyChanged(nameof(IsInsideDivineRealm));
        OnPropertyChanged(nameof(IsHighSongStance));
        OnPropertyChanged(nameof(EnemyMissingLifePercentText));
        OnPropertyChanged(nameof(LostLifePercentText));
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _disposed = true;
            _state.PropertyChanged -= OnStateChanged;
        }
    }

    /// <summary>词缀列表（装备 / 天赋 / 追忆 / 技能等）变化时重新读取层数上限与幸运来源锁定。</summary>
    private void OnStateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(BuildState.Memories)
            or nameof(BuildState.HeroTraits)
            or nameof(BuildState.Equipment)
            or nameof(BuildState.Talents)
            or nameof(BuildState.Skills))
        {
            RefreshCaps(applyToStacks: true);
            RefreshStatusCaps();
            RefreshLuckLock();
            NotifyHeroVariablesChanged();
            return;
        }

        if (e.PropertyName is BuildState.ConfigurationPropertyName)
        {
            // 配置项通知包含层数 / 怪物属性等：仅当伤害幸运开关或三种祝福层数变化时才重建词缀列表刷新幸运锁定
            if (_state.IsDamageLuckyEnabled != _lastLockLuckyFlag || BuildLuckConfigKey() != _lastLockConfigKey)
            {
                RefreshLuckLock();
            }

            OnPropertyChanged(nameof(DivineGiftSummaryText));
            OnPropertyChanged(nameof(EnableManualHeat));
            OnPropertyChanged(nameof(ManualHeatSummaryText));

            // 外部（如 BD 导入配置快照）修改配置项时，同步文本框缓存与勾选框绑定通知，确保已打开的配置页即时刷新
            FormatInputTexts();
            _divineAuto = _state.DivineGiftConsumedFocusStacks == _focusCap;
            OnPropertyChanged(nameof(EnableFocusBlessing));
            OnPropertyChanged(nameof(EnableTenacityBlessing));
            OnPropertyChanged(nameof(EnableAgilityBlessing));
            OnPropertyChanged(nameof(EnableDivineGift));
            OnPropertyChanged(nameof(EnableDamageLuck));
            OnPropertyChanged(nameof(EnableDamageSuperLucky));
            OnPropertyChanged(nameof(IsMonsterFrostbitten));
            OnPropertyChanged(nameof(MonsterFrostbittenSummaryText));
            OnPropertyChanged(nameof(IsMonsterParalyzed));
            OnPropertyChanged(nameof(MonsterParalysisSummaryText));
            OnPropertyChanged(nameof(HasDeflection));
            OnPropertyChanged(nameof(HasFortitude));
            OnPropertyChanged(nameof(IsMonsterIgnited));
            OnPropertyChanged(nameof(IsMonsterTrauma));
            OnPropertyChanged(nameof(IsMonsterWithered));
            OnPropertyChanged(nameof(IsMonsterFrozen));
            OnPropertyChanged(nameof(HasBond));
            OnPropertyChanged(nameof(RecentIntelligentConstructSkillCast));
            OnPropertyChanged(nameof(RecentMagusSkillCast));
            OnPropertyChanged(nameof(IsLifeNotFull));
            OnPropertyChanged(nameof(IsManaNotFull));
            OnPropertyChanged(nameof(IsShieldNotFull));
            OnPropertyChanged(nameof(IsSpellBurstCharging));
            OnPropertyChanged(nameof(RecentExcitationSkillCast));
            OnPropertyChanged(nameof(IsLifeOrShieldAtLeastHalf));
            OnPropertyChanged(nameof(RecentCoreSkillCast));
            OnPropertyChanged(nameof(NearbyEnemyCountText));
            OnPropertyChanged(nameof(WarcryEnemyCountText));
            OnPropertyChanged(nameof(IsInsideDivineRealm));
            OnPropertyChanged(nameof(IsHighSongStance));
            OnPropertyChanged(nameof(EnemyMissingLifePercentText));
            OnPropertyChanged(nameof(LostLifePercentText));
            NotifyMovementChanged();
            OnPropertyChanged(nameof(SpellBurstSummaryText));
            NotifyStatusFlagsChanged();
            OnPropertyChanged(nameof(EffectSummaryText));
            return;
        }

        if (e.PropertyName is nameof(BuildState.DeflectionStacks))
        {
            string next = _state.DeflectionStacks.ToString(CultureInfo.InvariantCulture);
            if (!string.Equals(_deflectionStacksText, next, StringComparison.Ordinal))
            {
                _deflectionStacksText = next;
                OnPropertyChanged(nameof(DeflectionStacksText));
            }

            OnPropertyChanged(nameof(DeflectionSummaryText));
            return;
        }

        if (e.PropertyName is nameof(BuildState.IsStationary) or nameof(BuildState.IsMoving) or nameof(BuildState.IsNearEnemyCombat))
        {
            NotifyMovementChanged();
            return;
        }

        if (e.PropertyName is nameof(BuildState.FortitudeStacks))
        {
            string next = _state.FortitudeStacks.ToString(CultureInfo.InvariantCulture);
            if (!string.Equals(_fortitudeStacksText, next, StringComparison.Ordinal))
            {
                _fortitudeStacksText = next;
                OnPropertyChanged(nameof(FortitudeStacksText));
            }

            OnPropertyChanged(nameof(FortitudeSummaryText));
            return;
        }

        if (e.PropertyName is nameof(BuildState.MeditationStacks) or nameof(BuildState.SovereigntyStacks) or nameof(BuildState.CageStacks))
        {
            SyncLayerStateText(ref _meditationStacksText, _state.MeditationStacks, nameof(MeditationStacksText));
            SyncLayerStateText(ref _sovereigntyStacksText, _state.SovereigntyStacks, nameof(SovereigntyStacksText));
            SyncLayerStateText(ref _cageStacksText, _state.CageStacks, nameof(CageStacksText));
            OnPropertyChanged(nameof(NewLayerStateSummaryText));
            return;
        }

        if (e.PropertyName is nameof(BuildState.IsMeditationEnabled) or nameof(BuildState.IsSovereigntyEnabled) or nameof(BuildState.IsCageEnabled))
        {
            OnPropertyChanged(nameof(IsMeditationEnabled));
            OnPropertyChanged(nameof(IsSovereigntyEnabled));
            OnPropertyChanged(nameof(IsCageEnabled));
            OnPropertyChanged(nameof(NewLayerStateSummaryText));
            return;
        }

        if (e.PropertyName is BuildState.SelectedCalculatorSkillPropertyName)
        {
            RefreshLuckLock();
        }
    }

    /// <summary>把入定 / 王权 / 樊笼层数从状态同步回输入框文本（外部导入或其它入口改动状态字段时调用）。</summary>
    private void SyncLayerStateText(ref string field, int value, string propertyName)
    {
        string next = value.ToString(CultureInfo.InvariantCulture);
        if (string.Equals(field, next, StringComparison.Ordinal)) return;
        field = next;
        OnPropertyChanged(propertyName);
    }

    /// <summary>「移动和距离」多选绑定项刷新（外部状态变化 / BD 导入时同步界面）。</summary>
    private void NotifyMovementChanged()
    {
        OnPropertyChanged(nameof(IsMovementStationary));
        OnPropertyChanged(nameof(IsMovementMoving));
        OnPropertyChanged(nameof(IsMovementNearCombat));
    }

    private void NotifyHeroVariablesChanged()
    {
        OnPropertyChanged(nameof(ShowDivineGiftVariables));
        OnPropertyChanged(nameof(ShowHeatVariables));
        OnPropertyChanged(nameof(ShowDivineRealmVariables));
        OnPropertyChanged(nameof(ShowBlasphemerVariables));
        OnPropertyChanged(nameof(ShowHighSongVariables));
        OnPropertyChanged(nameof(HasHeroVariables));
        OnPropertyChanged(nameof(ShowNoHeroVariables));
        OnPropertyChanged(nameof(HeroVariablesTitle));
        OnPropertyChanged(nameof(NoHeroVariablesHint));
        OnPropertyChanged(nameof(EnableManualHeat));
        OnPropertyChanged(nameof(ManualHeatSummaryText));
    }

    /// <summary>
    /// 重新解析幸运来源（特性 / 词缀列表 / 当前所选技能与挂载辅助技能文本）并刷新配置页两个复选框的锁定勾选状态。
    /// 解析时配置项按未勾选处理（仅看外部来源），避免手动勾选造成「自己锁定自己」。
    /// 条件型特别幸运（「拥有伤害幸运时…使击中伤害非常幸运」）在已拥有伤害幸运（外部来源或手动勾选）时锁定特别幸运。
    /// </summary>
    private void RefreshLuckLock()
    {
        DamageLuckState luck;
        try
        {
            BuildAffixList list = BuildAffixListBuilder.Build(_state);
            HeroTraitEffects traits = HeroTraitEffectBuilder.Build(
                HeroTraitSnapshot.Capture(_state), list, BlessingSnapshot.Capture(_state));
            luck = DamageLuckResolver.Resolve(
                list,
                traits,
                configLucky: false,
                configSuperLucky: false,
                DamageLuckResolver.CollectExtraTextLines(_state, list));
        }
        catch
        {
            luck = DamageLuckState.None;
        }

        bool luckyLocked = luck.IsLuckyLocked;
        bool conditionalSuperLocked = !luck.IsSuperLuckyLocked
            && luck.ConditionalSuperLuckySources.Count > 0
            && (luckyLocked || _state.IsDamageLuckyEnabled);
        bool superLocked = luck.IsSuperLuckyLocked || conditionalSuperLocked;

        var superSources = new List<string>(luck.SuperLuckySources);
        if (conditionalSuperLocked)
        {
            superSources.AddRange(luck.ConditionalSuperLuckySources);
        }

        _damageLuckyLocked = luckyLocked;
        _damageSuperLuckyLocked = superLocked;
        _lastLockLuckyFlag = _state.IsDamageLuckyEnabled;
        _lastLockConfigKey = BuildLuckConfigKey();
        _luckSources = luck.LuckySources;
        _superLuckSources = superSources;

        OnPropertyChanged(nameof(DamageLuckLocked));
        OnPropertyChanged(nameof(DamageSuperLuckyLocked));
        OnPropertyChanged(nameof(CanEditDamageLuck));
        OnPropertyChanged(nameof(CanEditDamageSuperLucky));
        OnPropertyChanged(nameof(EnableDamageLuck));
        OnPropertyChanged(nameof(EnableDamageSuperLucky));
        OnPropertyChanged(nameof(DamageLuckToolTip));
        OnPropertyChanged(nameof(DamageSuperLuckyToolTip));
        OnPropertyChanged(nameof(DamageLuckSummaryText));
        OnPropertyChanged(nameof(DamageSuperLuckySummaryText));
    }

    /// <summary>影响幸运锁定的配置项摘要（伤害幸运开关 + 三种祝福的勾选与层数）；变化时才重新解析来源。</summary>
    private string BuildLuckConfigKey()
        => $"{( _state.IsDamageLuckyEnabled ? 1 : 0)}{(_state.IsDamageSuperLuckyEnabled ? 1 : 0)}|"
           + $"{( _state.IsFocusBlessingEnabled ? 1 : 0)}:{_state.FocusBlessingStacks}|"
           + $"{( _state.IsTenacityBlessingEnabled ? 1 : 0)}:{_state.TenacityBlessingStacks}|"
           + $"{( _state.IsAgilityBlessingEnabled ? 1 : 0)}:{_state.AgilityBlessingStacks}";

    /// <summary>读取词缀列表计算三种祝福的层数上限（含「公正预言」上限转移修正）；<paramref name="applyToStacks"/> 为 true 时把已勾选祝福的层数按新上限收敛 / 跟随。</summary>
    private void RefreshCaps(bool applyToStacks)
    {
        BlessingCaps caps;
        try
        {
            BuildAffixList list = BuildAffixListBuilder.Build(_state);
            caps = BlessingSegmentEvaluator.ComputeCaps(list);
            caps = HeroTraitEffectBuilder.AdjustBlessingCaps(caps, HeroTraitSnapshot.Capture(_state));
        }
        catch
        {
            caps = new BlessingCaps(GameConstants.BaseBlessingMaxStacks, GameConstants.BaseBlessingMaxStacks, GameConstants.BaseBlessingMaxStacks);
        }

        _focusCap = Math.Max(0, caps.Focus);
        _tenacityCap = Math.Max(0, caps.Tenacity);
        _agilityCap = Math.Max(0, caps.Agility);
        OnPropertyChanged(nameof(FocusCap));
        OnPropertyChanged(nameof(TenacityCap));
        OnPropertyChanged(nameof(AgilityCap));
        OnPropertyChanged(nameof(FocusCapText));
        OnPropertyChanged(nameof(TenacityCapText));
        OnPropertyChanged(nameof(AgilityCapText));
        OnPropertyChanged(nameof(FocusStacksToolTip));
        OnPropertyChanged(nameof(TenacityStacksToolTip));
        OnPropertyChanged(nameof(AgilityStacksToolTip));
        OnPropertyChanged(nameof(DivineGiftCapText));
        OnPropertyChanged(nameof(DivineGiftSummaryText));
        RefreshParalysisEffect();

        if (!applyToStacks)
        {
            return;
        }

        if (_state.IsFocusBlessingEnabled && (_focusAuto || _state.FocusBlessingStacks > _focusCap))
        {
            SetFocusStacks(_focusCap, auto: true);
        }

        if (_state.IsTenacityBlessingEnabled && (_tenacityAuto || _state.TenacityBlessingStacks > _tenacityCap))
        {
            SetTenacityStacks(_tenacityCap, auto: true);
        }

        if (_state.IsAgilityBlessingEnabled && (_agilityAuto || _state.AgilityBlessingStacks > _agilityCap))
        {
            SetAgilityStacks(_agilityCap, auto: true);
        }

        if (_state.IsDivineGiftEnabled && (_divineAuto || _state.DivineGiftConsumedFocusStacks > _focusCap))
        {
            SetDivineGiftStacks(_focusCap, auto: true);
        }
    }

    private void SetDivineGiftStacks(int value, bool auto)
    {
        _divineAuto = auto;
        if (_state.DivineGiftConsumedFocusStacks != value)
        {
            _state.DivineGiftConsumedFocusStacks = value;
        }

        _divineStacksText = value.ToString(CultureInfo.InvariantCulture);
        OnPropertyChanged(nameof(DivineGiftStacksText));
        OnPropertyChanged(nameof(DivineGiftSummaryText));
    }

    private void SetFocusStacks(int value, bool auto)
    {
        _focusAuto = auto;
        if (_state.FocusBlessingStacks != value)
        {
            _state.FocusBlessingStacks = value;
        }

        _focusStacksText = value.ToString(CultureInfo.InvariantCulture);
        OnPropertyChanged(nameof(FocusStacksText));
        OnPropertyChanged(nameof(FocusEffectSummary));
        OnPropertyChanged(nameof(EffectSummaryText));
    }

    private void SetTenacityStacks(int value, bool auto)
    {
        _tenacityAuto = auto;
        if (_state.TenacityBlessingStacks != value)
        {
            _state.TenacityBlessingStacks = value;
        }

        _tenacityStacksText = value.ToString(CultureInfo.InvariantCulture);
        OnPropertyChanged(nameof(TenacityStacksText));
        OnPropertyChanged(nameof(TenacityEffectSummary));
        OnPropertyChanged(nameof(EffectSummaryText));
    }

    private void SetAgilityStacks(int value, bool auto)
    {
        _agilityAuto = auto;
        if (_state.AgilityBlessingStacks != value)
        {
            _state.AgilityBlessingStacks = value;
        }

        _agilityStacksText = value.ToString(CultureInfo.InvariantCulture);
        OnPropertyChanged(nameof(AgilityStacksText));
        OnPropertyChanged(nameof(AgilityEffectSummary));
        OnPropertyChanged(nameof(EffectSummaryText));
    }

    private static string BuildStacksToolTip(string blessingName, int cap, string perStackEffect)
    {
        int bonus = cap - GameConstants.BaseBlessingMaxStacks;
        string bonusText = bonus >= 0 ? "+" + bonus.ToString(CultureInfo.InvariantCulture) : bonus.ToString(CultureInfo.InvariantCulture);
        return $"{blessingName}当前层数（0 ~ 上限 {cap} 层；上限 = 基础 {GameConstants.BaseBlessingMaxStacks} 层 + 词缀列表「{blessingName}层数上限」合计 {bonusText} 层；{perStackEffect}）。勾选后默认取上限（最大值），手动输入超过上限时按上限计。";
    }

    private static bool TryParseNonNegativeInt(string? text, out int value)
        => int.TryParse(text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value) && value >= 0;

    private static bool TryParseNonNegativeDouble(string? text, out double value)
    {
        bool ok = TryParseDouble(text, out value);
        if (!ok || double.IsNaN(value) || double.IsInfinity(value) || value < 0)
        {
            value = 0;
            return false;
        }
        return true;
    }

    private static bool TryParseDouble(string? text, out double value)
        => double.TryParse(text?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
           || double.TryParse(text?.Trim(), NumberStyles.Float, CultureInfo.CurrentCulture, out value);

    private static string FormatNumber(double value)
        => (Math.Abs(value) < 1e-9 ? 0 : value).ToString("0.##", CultureInfo.InvariantCulture);
}
