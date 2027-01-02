using System.ComponentModel;
using System.Globalization;
using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 「计算」页「英雄特性配置」ViewModel：按当前英雄及其激活的特性显示可配置的独立变量
/// （月1 神赐消耗聚能祝福层数 / 枪3 手动热量 / 众神之化身在神域范围内 / 渎神目标已损生命 / 赛琳娜高歌状态），
/// 后续英雄特性配置统一在此扩展。所有字段直接写入共享 <see cref="BuildState"/> 并触发其 PropertyChanged，
/// 计算页按既有去抖后台管线自动刷新。
/// </summary>
public sealed class HeroTraitConfigViewModel : ObservableObject, IDisposable
{
    private readonly BuildState _state;
    private string _manualHeatStacksText;
    private string _divineStacksText = "0";
    private string _enemyMissingLifePercentText = "0";
    private int _focusCap;
    private bool _divineAuto;
    private bool _disposed;

    public HeroTraitConfigViewModel(BuildState state)
    {
        _state = state ?? throw new ArgumentNullException(nameof(state));
        _manualHeatStacksText = FormatNumber(_state.ManualHeatStacks);
        _enemyMissingLifePercentText = FormatNumber(_state.EnemyMissingLifePercent);

        // 神赐默认常驻：本次消耗聚能祝福层数默认取聚能祝福上限（并随上限自动跟随，除非手动调低）；
        // 若已从模板恢复了非 0 的消耗层数（如手动设的 4 层），保留恢复值不强行覆盖为上限。
        RefreshCaps(applyToStacks: false);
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
        RangerAmmoPicker = new RangerAmmoSupportPickerViewModel(_state, OnRangerAmmoSupportChanged);
        RangerAmmoNormalSlots = Enumerable.Range(0, RangerSpecialAmmoSupportRules.NormalSlotCount)
            .Select(slot => new RangerAmmoSlotViewModel(_state, slot, RangerAmmoPicker.Open))
            .ToArray();
        RangerAmmoSpecialSlots = Enumerable.Range(RangerSpecialAmmoSupportRules.SpecialAllowedSlotIndex,
                RangerSpecialAmmoSupportRules.SpecialAllowedSlotCount)
            .Select(slot => new RangerAmmoSlotViewModel(_state, slot, RangerAmmoPicker.Open))
            .ToArray();
        _state.PropertyChanged += OnStateChanged;
    }

    // ==================== 英雄特性可见性 ====================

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

    /// <summary>是否显示枪1 弹药专家的 2 个特殊弹药辅助槽（仅普通辅助，依赖 600011）。</summary>
    public bool ShowRangerAmmoNormalSlots => HasTraitActive(RangerSpecialAmmoSupportRules.NormalSlotsTraitId);

    /// <summary>是否显示枪1 有备无患的特殊弹药辅助槽（可装投射物专属华贵 / 崇高，依赖 600032）。</summary>
    public bool ShowRangerAmmoSpecialSlot => HasTraitActive(RangerSpecialAmmoSupportRules.SpecialAllowedTraitId);

    /// <summary>枪1 特殊弹药辅助槽（弹药专家 2 槽）。</summary>
    public IReadOnlyList<RangerAmmoSlotViewModel> RangerAmmoNormalSlots { get; }

    /// <summary>枪1 特殊弹药辅助槽（有备无患 1 槽）。</summary>
    public IReadOnlyList<RangerAmmoSlotViewModel> RangerAmmoSpecialSlots { get; }

    /// <summary>特殊弹药辅助选择弹窗（与技能页选择器同款交互，候选库不同）。</summary>
    public RangerAmmoSupportPickerViewModel RangerAmmoPicker { get; }

    /// <summary>当前英雄是否拥有可配置的英雄特性变量（决定计算页「英雄特性配置」卡片是否显示）。</summary>
    public bool HasHeroVariables => ShowDivineGiftVariables || ShowHeatVariables || ShowDivineRealmVariables
        || ShowBlasphemerVariables || ShowHighSongVariables || ShowRangerAmmoNormalSlots || ShowRangerAmmoSpecialSlot;

    /// <summary>当前英雄没有独立变量时显示提示。</summary>
    public bool ShowNoHeroVariables => !HasHeroVariables;

    /// <summary>「英雄特性配置」卡片标题。</summary>
    public string HeroVariablesTitle => _state.HeroTraits is { } selection
        ? $"英雄特性配置 · {selection.Hero.Name}"
        : "英雄特性配置";

    /// <summary>没有独立变量时的提示。</summary>
    public string NoHeroVariablesHint => "当前英雄没有可配置的英雄特性变量；变量区按所选英雄及其激活的特性自动切换，依赖英雄特性的机制只有选择对应特性后才会显示，后续英雄特性配置统一登记在此。";

    // ==================== 枪3 手动热量 ====================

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

    // ==================== 众神之化身 / 渎神 / 与海潮同歌 ====================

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
            if (!SetProperty(ref _enemyMissingLifePercentText, text))
            {
                return;
            }

            if (TryParseDouble(text, out double v))
            {
                _state.EnemyMissingLifePercent = Math.Clamp(v, 0, 99);
                OnPropertyChanged(nameof(EnemyMissingLifePercentText));
            }
        }
    }

    /// <summary>输入框失焦时把空串 / 非法中间文本恢复为当前已生效数值的标准文本。</summary>
    public void FormatInputTexts()
    {
        SyncInputTexts();
        OnPropertyChanged(nameof(IsInsideDivineRealm));
        OnPropertyChanged(nameof(IsHighSongStance));
        OnPropertyChanged(nameof(EnableManualHeat));
        OnPropertyChanged(nameof(EnableDivineGift));
        OnPropertyChanged(nameof(ManualHeatSummaryText));
        OnPropertyChanged(nameof(DivineGiftSummaryText));
    }

    private void SyncInputTexts()
    {
        string divine = _state.DivineGiftConsumedFocusStacks.ToString(CultureInfo.InvariantCulture);
        if (!string.Equals(_divineStacksText, divine, StringComparison.Ordinal))
        {
            _divineStacksText = divine;
            OnPropertyChanged(nameof(DivineGiftStacksText));
        }

        string manualHeat = FormatNumber(_state.ManualHeatStacks);
        if (!string.Equals(_manualHeatStacksText, manualHeat, StringComparison.Ordinal))
        {
            _manualHeatStacksText = manualHeat;
            OnPropertyChanged(nameof(ManualHeatStacksText));
        }

        string missingLife = FormatNumber(_state.EnemyMissingLifePercent);
        if (!string.Equals(_enemyMissingLifePercentText, missingLife, StringComparison.Ordinal))
        {
            _enemyMissingLifePercentText = missingLife;
            OnPropertyChanged(nameof(EnemyMissingLifePercentText));
        }
    }

    private void NotifyHeroVariablesChanged()
    {
        OnPropertyChanged(nameof(ShowDivineGiftVariables));
        OnPropertyChanged(nameof(ShowHeatVariables));
        OnPropertyChanged(nameof(ShowDivineRealmVariables));
        OnPropertyChanged(nameof(ShowBlasphemerVariables));
        OnPropertyChanged(nameof(ShowHighSongVariables));
        OnPropertyChanged(nameof(ShowRangerAmmoNormalSlots));
        OnPropertyChanged(nameof(ShowRangerAmmoSpecialSlot));
        RefreshRangerAmmoSlots();
        OnPropertyChanged(nameof(HasHeroVariables));
        OnPropertyChanged(nameof(ShowNoHeroVariables));
        OnPropertyChanged(nameof(HeroVariablesTitle));
        OnPropertyChanged(nameof(NoHeroVariablesHint));
        OnPropertyChanged(nameof(EnableManualHeat));
        OnPropertyChanged(nameof(ManualHeatSummaryText));
        OnPropertyChanged(nameof(EnableDivineGift));
        OnPropertyChanged(nameof(DivineGiftCapText));
        OnPropertyChanged(nameof(DivineGiftSummaryText));
    }

    private void OnStateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(BuildState.Memories)
            or nameof(BuildState.HeroTraits)
            or nameof(BuildState.Equipment)
            or nameof(BuildState.Talents)
            or nameof(BuildState.Skills))
        {
            RefreshCaps(applyToStacks: true);
            NotifyHeroVariablesChanged();
            return;
        }

        if (e.PropertyName is BuildState.ConfigurationPropertyName)
        {
            _divineAuto = _state.DivineGiftConsumedFocusStacks == _focusCap;
            SyncInputTexts();
            OnPropertyChanged(nameof(EnableDivineGift));
            OnPropertyChanged(nameof(EnableManualHeat));
            OnPropertyChanged(nameof(IsInsideDivineRealm));
            OnPropertyChanged(nameof(IsHighSongStance));
            OnPropertyChanged(nameof(ManualHeatSummaryText));
            OnPropertyChanged(nameof(DivineGiftSummaryText));
        }
    }

    private void RefreshRangerAmmoSlots()
    {
        foreach (RangerAmmoSlotViewModel slot in RangerAmmoNormalSlots.Concat(RangerAmmoSpecialSlots))
        {
            slot.Refresh();
        }

        OnPropertyChanged(nameof(RangerAmmoPicker.HasPickerSelection));
    }

    private void OnRangerAmmoSupportChanged()
    {
        _state.NotifySkillsChanged();
        RefreshRangerAmmoSlots();
    }

    /// <summary>读取词缀列表计算聚能祝福层数上限（含「公正预言」上限转移修正）；<paramref name="applyToStacks"/> 为 true 时把神赐消耗层数按新上限收敛 / 跟随。</summary>
    private void RefreshCaps(bool applyToStacks)
    {
        int focusCap;
        try
        {
            BuildAffixList list = BuildAffixListBuilder.Build(_state);
            BlessingCaps caps = BlessingSegmentEvaluator.ComputeCaps(list);
            caps = HeroTraitEffectBuilder.AdjustBlessingCaps(caps, HeroTraitSnapshot.Capture(_state));
            focusCap = Math.Max(0, caps.Focus);
        }
        catch
        {
            focusCap = GameConstants.BaseBlessingMaxStacks;
        }

        _focusCap = focusCap;
        OnPropertyChanged(nameof(DivineGiftCapText));
        OnPropertyChanged(nameof(DivineGiftSummaryText));

        if (!applyToStacks)
        {
            return;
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

    public void Dispose()
    {
        if (!_disposed)
        {
            _disposed = true;
            _state.PropertyChanged -= OnStateChanged;
        }
    }

    private static bool TryParseNonNegativeInt(string? text, out int value)
        => int.TryParse(text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value) && value >= 0;

    private static bool TryParseDouble(string? text, out double value)
        => double.TryParse(text?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
           || double.TryParse(text?.Trim(), NumberStyles.Float, CultureInfo.CurrentCulture, out value);

    private static string FormatNumber(double value)
        => (Math.Abs(value) < 1e-9 ? 0 : value).ToString("0.##", CultureInfo.InvariantCulture);
}
