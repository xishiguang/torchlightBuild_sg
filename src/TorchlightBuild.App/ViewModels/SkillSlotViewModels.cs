using System.Windows.Input;
using System.Windows.Media;
using TorchlightBuild.App.Services;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.App.ViewModels;

/// <summary>技能槽位右侧等级节点的底层显示状态（仅用于技能页样式呈现；被高亮或被辅助技能占用时另算）。</summary>
public enum SkillNodeState
{
    /// <summary>已解锁：亮青色六边形节点（无锁）。</summary>
    Unlocked,

    /// <summary>未解锁（带节点轮廓）：暗色六边形 + 锁图标。</summary>
    LockedFrame,

    /// <summary>未解锁（无轮廓）：仅锁图标。</summary>
    LockedPlain,
}

/// <summary>
/// 技能槽位横线上的一个等级节点（同时是一个辅助技能槽）：点击后打开辅助技能选择弹窗；
/// 选定辅助技能后节点显示该辅助技能的图标，被选为当前槽位时显示高亮外框。
/// </summary>
public sealed class SkillNodeViewModel : ObservableObject
{
    private readonly Action<SkillNodeViewModel, int>? _onLevelChanged;
    private readonly Action<SkillNodeViewModel, int>? _onTierChanged;
    private readonly Action<SkillNodeViewModel>? _onEditSupport;
    private Skill? _support;
    private ImageBrush? _supportBrush;
    private bool _isHighlighted;
    private int _skillLevel = SkillLoadout.DefaultSkillLevel;
    private SkillLevelOptionViewModel? _selectedSkillLevelOption;
    private int _supportTier = SkillLoadout.DefaultSupportTier;
    private IReadOnlyList<SkillTierOptionViewModel> _supportTierOptions = Array.Empty<SkillTierOptionViewModel>();
    private SkillTierOptionViewModel? _selectedSupportTierOption;
    private IReadOnlyList<double> _supportRolls = Array.Empty<double>();

    public SkillNodeViewModel(
        SkillSlotRowViewModel row,
        int column,
        SkillNodeState baseState,
        Action<SkillNodeViewModel> onPick,
        Action<SkillNodeViewModel, int>? onLevelChanged = null,
        Action<SkillNodeViewModel, int>? onTierChanged = null,
        Action<SkillNodeViewModel>? onEditSupport = null)
    {
        Row = row;
        Column = column;
        BaseState = baseState;
        _onLevelChanged = onLevelChanged;
        _onTierChanged = onTierChanged;
        _onEditSupport = onEditSupport;
        SkillLevelOptions = Enumerable.Range(1, SkillRules.MaxLevel(SkillKind.Support))
            .Select(level => new SkillLevelOptionViewModel(level))
            .ToList();
        _selectedSkillLevelOption = SkillLevelOptions.First(o => o.Level == _skillLevel);
        PickCommand = new RelayCommand(() => onPick(this));
        EditSupportCommand = new RelayCommand(() => _onEditSupport?.Invoke(this));
    }

    /// <summary>所属技能行（主动第 1 ~ 5 行 / 被动第 1 ~ 4 行）。</summary>
    public SkillSlotRowViewModel Row { get; }

    /// <summary>辅助技能槽序号（0 ~ 4，对应列头 0 / 10 / 15 / 50 / 100）。</summary>
    public int Column { get; }

    /// <summary>未选择辅助技能时的底层显示状态。</summary>
    public SkillNodeState BaseState { get; }

    /// <summary>点击节点：打开辅助技能选择弹窗。</summary>
    public ICommand PickCommand { get; }

    /// <summary>专属辅助（华贵 / 崇高）卡片上的「编辑」按钮：打开等级 / T 阶 / roll 配置弹窗。</summary>
    public ICommand EditSupportCommand { get; }

    /// <summary>是否为专属辅助（华贵 / 崇高）：卡片名称下不显示等级 / 阶位下拉，改为「编辑」按钮。</summary>
    public bool IsSpecialSupport => _support is { IsSpecialSupport: true };

    /// <summary>普通辅助：卡片名称下显示等级下拉（专属辅助为 false）。</summary>
    public bool ShowStandardSelectors => _support is not null && !_support.IsSpecialSupport;

    /// <summary>专属辅助：卡片名称下显示「编辑」按钮。</summary>
    public bool ShowSpecialEditor => _support is { IsSpecialSupport: true };

    public string EditButtonToolTip
    {
        get
        {
            if (_support is not { IsSpecialSupport: true })
            {
                return string.Empty;
            }

            bool allFull = _supportRolls.Count == 0 || _supportRolls.All(r => r >= 1.0 - 1e-9);
            string roll = allFull
                ? "满值"
                : $"已调整 {_supportRolls.Count(r => r < 1.0 - 1e-9)} 项";
            return $"编辑专属辅助：当前 Lv.{_skillLevel} · Tier {_supportTier} · roll {roll}\n点击选择等级（Lv.1~5）、T 阶与 roll 值";
        }
    }

    /// <summary>当前放入的辅助技能；未选择时为 null。</summary>
    public Skill? SupportSkill => _support;

    public bool HasSupport => _support is not null;

    /// <summary>辅助技能图标画刷；技能缺失图标（CDN 上 403 的 5 个）时为 null。</summary>
    public ImageBrush? SupportBrush => _supportBrush;

    public bool HasSupportIcon => _supportBrush is not null;

    /// <summary>没有图标时用技能名首字占位。</summary>
    public bool ShowSupportFallback => _support is not null && _supportBrush is null;

    public string SupportFallbackText => _support is { Name.Length: > 0 } skill ? skill.Name[..1] : string.Empty;

    public string SupportName => _support?.Name ?? string.Empty;

    /// <summary>辅助技能等级下拉选项（1 ~ 40 级，默认选中 20 级）。</summary>
    public IReadOnlyList<SkillLevelOptionViewModel> SkillLevelOptions { get; }

    public SkillLevelOptionViewModel? SelectedSkillLevelOption
    {
        get => _selectedSkillLevelOption;
        set
        {
            if (value is null || !SetProperty(ref _selectedSkillLevelOption, value))
            {
                return;
            }

            _skillLevel = value.Level;
            NotifyLevelChanged();
            _onLevelChanged?.Invoke(this, _skillLevel);
        }
    }

    public int SkillLevel => _skillLevel;

    public string SkillLevelText => $"Lv.{_skillLevel}";

    /// <summary>专属辅助（华贵 / 崇高）的 Tier 档位下拉选项（按 Tier 升序，Tier 0 最好）；普通辅助为空。</summary>
    public IReadOnlyList<SkillTierOptionViewModel> SupportTierOptions => _supportTierOptions;

    /// <summary>当前辅助技能是否带 Tier 档位（界面据此显示档位下拉）。</summary>
    public bool HasTierOptions => _supportTierOptions.Count > 0;

    public SkillTierOptionViewModel? SelectedSupportTierOption
    {
        get => _selectedSupportTierOption;
        set
        {
            if (value is null || ReferenceEquals(_selectedSupportTierOption, value))
            {
                return;
            }

            _selectedSupportTierOption = value;
            _supportTier = value.Tier;
            OnPropertyChanged();
            NotifyTierChanged();
            _onTierChanged?.Invoke(this, _supportTier);
        }
    }

    /// <summary>当前所选 Tier 档位（普通辅助恒为 0）。</summary>
    public int SupportTier => _supportTier;

    public string SupportTierText => $"Tier {_supportTier}";

    /// <summary>专属辅助 Tier 档位文本各数值区间的 roll 比例（空 = 全部满值）。</summary>
    public IReadOnlyList<double> SupportRolls => _supportRolls;

    /// <summary>悬浮提示内容：已选辅助技能时为该等级 / 档位的属性面板，未选时为基础提示文本。</summary>
    public SkillTooltipViewModel ToolTipContent => _support is null
        ? SkillTooltipViewModel.CreateHint("辅助技能槽", ToolTipText)
        : SkillTooltipViewModel.Create(_support, _skillLevel, _support.HasTierTexts ? _supportTier : null,
            _supportRolls.Count > 0 ? _supportRolls : null);

    /// <summary>是否为当前高亮的辅助技能槽（仅记录状态，样式已与主技能框统一）。</summary>
    public bool IsHighlighted
    {
        get => _isHighlighted;
        set => SetProperty(ref _isHighlighted, value);
    }

    // 以下属性供与主技能共用的 SkillPlusButtonStyle 模板绑定：辅助技能框与主技能框样式完全一致（无锁定图标）
    public bool IsPassive => Row.IsPassive;

    public bool HasSkill => _support is not null;

    public ImageBrush? SkillBrush => _supportBrush;

    public bool ShowSkillFallback => ShowSupportFallback;

    public string SkillFallbackText => SupportFallbackText;

    /// <summary>专属辅助槽提示（第 3 槽华贵、第 5 槽崇高）。</summary>
    private string ExclusiveSlotHint => Column switch
    {
        SkillSupportRules.MagnificentSupportSlotIndex => "第 3 辅助槽：华贵专属辅助仅限此槽",
        SkillSupportRules.NobleSupportSlotIndex => "第 5 辅助槽：崇高专属辅助仅限此槽",
        _ => string.Empty,
    };

    public string ToolTipText => _support is null
        ? $"左键选择辅助技能（耗能 {EnergyCost}，左侧低耗能空槽优先）\n{ExclusiveSlotHint}\n右键快速清空该辅助槽".Replace("\n\n", "\n")
        : $"{_support.Name} · 耗能 {EnergyCost}\n左键更换（左侧空槽优先） · 右键快速清空"
            + (ExclusiveSlotHint.Length > 0 ? $"\n{ExclusiveSlotHint}" : string.Empty);

    /// <summary>该辅助槽提供的能量（主动行 0 / 10 / 15 / 50 / 100；被动行 10 / 10 / 15 / 50 / 100）。</summary>
    public int EnergyCost => SkillLoadout.SupportEnergyCost(Row.IsPassive, Column);

    internal void SetSupport(Skill? skill)
    {
        _support = skill;
        _supportBrush = skill is null ? null : AssetImages.SkillIconBrush(skill.IconFileName);
        _skillLevel = SkillLoadout.DefaultLevelFor(skill);
        _selectedSkillLevelOption = SkillLevelOptions.First(o => o.Level == _skillLevel);
        _supportTierOptions = skill is { HasTierTexts: true }
            ? skill.TierTexts.Select(t => new SkillTierOptionViewModel(t.Tier, t.Text)).ToList()
            : Array.Empty<SkillTierOptionViewModel>();
        _supportTier = skill is { HasTierTexts: true } ? skill.DefaultTier : SkillLoadout.DefaultSupportTier;
        _selectedSupportTierOption = _supportTierOptions.FirstOrDefault(o => o.Tier == _supportTier);
        _supportRolls = Array.Empty<double>();
        OnPropertyChanged(nameof(SelectedSkillLevelOption));
        OnPropertyChanged(nameof(SupportTierOptions));
        OnPropertyChanged(nameof(HasTierOptions));
        OnPropertyChanged(nameof(SelectedSupportTierOption));
        OnPropertyChanged(nameof(SupportRolls));
        NotifyLevelChanged();
        NotifyTierChanged();
        OnPropertyChanged(nameof(SupportSkill));
        OnPropertyChanged(nameof(HasSupport));
        OnPropertyChanged(nameof(SupportBrush));
        OnPropertyChanged(nameof(HasSupportIcon));
        OnPropertyChanged(nameof(ShowSupportFallback));
        OnPropertyChanged(nameof(SupportFallbackText));
        OnPropertyChanged(nameof(SupportName));
        OnPropertyChanged(nameof(IsSpecialSupport));
        OnPropertyChanged(nameof(ShowStandardSelectors));
        OnPropertyChanged(nameof(ShowSpecialEditor));
        OnPropertyChanged(nameof(EditButtonToolTip));
        OnPropertyChanged(nameof(HasSkill));
        OnPropertyChanged(nameof(SkillBrush));
        OnPropertyChanged(nameof(ShowSkillFallback));
        OnPropertyChanged(nameof(SkillFallbackText));
        OnPropertyChanged(nameof(ToolTipText));
    }

    internal void SetSkillLevelSilent(int level)
    {
        int maxLevel = _support?.MaxLevel ?? SkillRules.MaxLevel(SkillKind.Support);
        int clamped = Math.Clamp(level, 1, maxLevel);
        _skillLevel = clamped;
        _selectedSkillLevelOption = SkillLevelOptions.First(o => o.Level == clamped);
        OnPropertyChanged(nameof(SelectedSkillLevelOption));
        NotifyLevelChanged();
    }

    /// <summary>静默同步 Tier 档位（导入 / 重载时用，不触发回写回调）。</summary>
    internal void SetSupportTierSilent(int tier)
    {
        if (_supportTierOptions.Count == 0)
        {
            _supportTier = SkillLoadout.DefaultSupportTier;
            _selectedSupportTierOption = null;
        }
        else
        {
            int clamped = Math.Clamp(tier, _supportTierOptions[0].Tier, _supportTierOptions[^1].Tier);
            _selectedSupportTierOption = _supportTierOptions.FirstOrDefault(o => o.Tier == clamped) ?? _supportTierOptions[0];
            _supportTier = _selectedSupportTierOption.Tier;
        }

        OnPropertyChanged(nameof(SelectedSupportTierOption));
        NotifyTierChanged();
    }

    /// <summary>静默同步 Tier 档位文本各数值区间的 roll 比例（导入 / 重载 / 弹窗确认时用，不触发回写回调）。</summary>
    internal void SetSupportRollsSilent(IReadOnlyList<double>? rolls)
    {
        _supportRolls = rolls is { Count: > 0 } ? rolls.ToArray() : Array.Empty<double>();
        OnPropertyChanged(nameof(SupportRolls));
        OnPropertyChanged(nameof(ToolTipContent));
        OnPropertyChanged(nameof(EditButtonToolTip));
    }

    private void NotifyLevelChanged()
    {
        OnPropertyChanged(nameof(SkillLevel));
        OnPropertyChanged(nameof(SkillLevelText));
        OnPropertyChanged(nameof(ToolTipContent));
        OnPropertyChanged(nameof(EditButtonToolTip));
    }

    private void NotifyTierChanged()
    {
        OnPropertyChanged(nameof(SupportTier));
        OnPropertyChanged(nameof(SupportTierText));
        OnPropertyChanged(nameof(ToolTipContent));
        OnPropertyChanged(nameof(EditButtonToolTip));
    }
}

/// <summary>专属辅助 Tier 档位下拉选项（显示如 Tier 0）。</summary>
public sealed class SkillTierOptionViewModel
{
    public SkillTierOptionViewModel(int tier, string effectText)
    {
        Tier = tier;
        EffectText = effectText ?? string.Empty;
    }

    /// <summary>Tier 档位（0 最好）。</summary>
    public int Tier { get; }

    /// <summary>该档位的效果文本（用于悬浮提示 / 说明）。</summary>
    public string EffectText { get; }

    public string Label => $"Tier {Tier}";

    public override string ToString() => Label;
}

/// <summary>技能等级下拉选项（显示如 Lv.20）。</summary>
public sealed class SkillLevelOptionViewModel
{
    public SkillLevelOptionViewModel(int level)
    {
        Level = level;
    }

    public int Level { get; }

    public string Label => $"Lv.{Level}";

    public override string ToString() => Label;
}

/// <summary>
/// 技能悬浮提示：标题（技能名 + 类型 + 等级）+ 当前等级数值行（主属性 / 魔力 / 倍率等）+ 当前等级完整描述文本。
/// </summary>
public sealed class SkillTooltipViewModel
{
    private SkillTooltipViewModel(string headerText, IReadOnlyList<string> statLines, string bodyText, string footnoteText)
    {
        HeaderText = headerText;
        StatLines = statLines;
        BodyText = bodyText;
        FootnoteText = footnoteText;
    }

    public string HeaderText { get; }

    public IReadOnlyList<string> StatLines { get; }

    public bool HasStats => StatLines.Count > 0;

    public string BodyText { get; }

    public string FootnoteText { get; }

    public bool HasFootnote => FootnoteText.Length > 0;

    public static SkillTooltipViewModel CreateHint(string headerText, string bodyText)
        => new(headerText, Array.Empty<string>(), bodyText, string.Empty);

    public static SkillTooltipViewModel Create(Skill skill, int level, int? tier = null, IReadOnlyList<double>? rollRatios = null)
    {
        ArgumentNullException.ThrowIfNull(skill);
        int clamped = Math.Clamp(level, 1, skill.MaxLevel);
        string? damageSummary = skill.DamageSummaryAt(clamped);
        var stats = new List<string>(skill.Stats.Count);
        foreach (SkillStat stat in skill.Stats)
        {
            if (string.Equals(stat.Label, "伤害倍率", StringComparison.Ordinal) && damageSummary is not null)
            {
                string value = damageSummary.StartsWith("伤害倍率", StringComparison.Ordinal)
                    ? damageSummary["伤害倍率".Length..].Trim()
                    : damageSummary;
                stats.Add($"伤害倍率：{value}");
            }
            else
            {
                stats.Add($"{stat.Label}：{stat.Value}");
            }
        }

        bool useTier = skill.HasTierTexts;
        int effectiveTier = tier ?? skill.DefaultTier;
        string body = (useTier ? skill.EffectTextAt(clamped, effectiveTier, rollRatios) : skill.TextAt(clamped)).Trim();
        string footnote = useTier
            ? skill.IsSpecialSupport
                ? "专属辅助（华贵 / 崇高）：Lv.1~5，每级使被辅助技能额外 +4% 伤害（Lv.5 为 +20%）；正文为「基础描述 + 所选 Tier 档位效果（按 roll 值折算）」，Tier 0 最好。"
                : "专属辅助（华贵 / 崇高 / 触媒）：正文为「基础描述 + 所选 Tier 档位效果」，数值随档位变化（Tier 0 最好）。"
            : skill.HasLevels
                ? string.Empty
                : "该技能为固定描述（无逐级成长表），说明文本不随等级变化。";
        string header = useTier
            ? skill.IsSpecialSupport
                ? $"{skill.Name} · Lv.{clamped} · Tier {effectiveTier}（{skill.KindTag}）"
                : $"{skill.Name} · Tier {effectiveTier}（{skill.KindTag}）"
            : $"{skill.Name} · Lv.{clamped}（{skill.KindTag}）";
        return new SkillTooltipViewModel(header, stats, body, footnote);
    }
}

/// <summary>
/// 技能页的一行技能槽：左侧六边形主技能按钮（主动蓝 / 被动红，选定后显示技能图标与名称）
/// + 右侧 5 个辅助技能槽节点。
/// </summary>
public sealed class SkillSlotRowViewModel : ObservableObject
{
    private readonly Action<SkillSlotRowViewModel, int>? _onSkillLevelChanged;
    private Skill? _skill;
    private ImageBrush? _skillBrush;
    private int _skillLevel = SkillLoadout.DefaultSkillLevel;
    private IReadOnlyList<SkillLevelOptionViewModel> _skillLevelOptions;
    private SkillLevelOptionViewModel? _selectedSkillLevelOption;

    public SkillSlotRowViewModel(
        bool isPassive,
        int rowIndex,
        IReadOnlyList<SkillNodeState> baseStates,
        Action<SkillSlotRowViewModel> onPickSkill,
        Action<SkillNodeViewModel> onPickSupport,
        Action<SkillSlotRowViewModel, int>? onSkillLevelChanged = null,
        Action<SkillNodeViewModel, int>? onSupportLevelChanged = null,
        Action<SkillNodeViewModel, int>? onSupportTierChanged = null,
        Action<SkillNodeViewModel>? onEditSupport = null)
    {
        IsPassive = isPassive;
        RowIndex = rowIndex;
        _onSkillLevelChanged = onSkillLevelChanged;
        _skillLevelOptions = BuildLevelOptions(SkillRules.MaxLevel(isPassive ? SkillKind.Passive : SkillKind.Active));
        _selectedSkillLevelOption = _skillLevelOptions.First(o => o.Level == _skillLevel);
        Nodes = baseStates
            .Select((state, index) => new SkillNodeViewModel(this, index, state, onPickSupport, onSupportLevelChanged, onSupportTierChanged, onEditSupport))
            .ToList();
        PickSkillCommand = new RelayCommand(() => onPickSkill(this));
    }

    /// <summary>是否为被动技能行（左侧红色加号槽）。</summary>
    public bool IsPassive { get; }

    public bool IsActive => !IsPassive;

    /// <summary>行号（从 0 开始）。</summary>
    public int RowIndex { get; }

    /// <summary>组序号文案（01 ~ 05 / 01 ~ 04），用于行首标示「同一行为一组」。</summary>
    public string RowNumberText => $"{RowIndex + 1:00}";

    /// <summary>右侧 5 个辅助技能槽。</summary>
    public IReadOnlyList<SkillNodeViewModel> Nodes { get; }

    /// <summary>点击左侧六边形：打开主动 / 被动技能选择弹窗。</summary>
    public ICommand PickSkillCommand { get; }

    /// <summary>当前选定的主技能；未选择时为 null。</summary>
    public Skill? Skill => _skill;

    public bool HasSkill => _skill is not null;

    /// <summary>主技能图标画刷；缺失图标时为 null。</summary>
    public ImageBrush? SkillBrush => _skillBrush;

    public bool HasSkillIcon => _skillBrush is not null;

    public bool ShowSkillFallback => _skill is not null && _skillBrush is null;

    public string SkillFallbackText => _skill is { Name.Length: > 0 } skill ? skill.Name[..1] : string.Empty;

    public string SelectedSkillName => _skill?.Name ?? string.Empty;

    /// <summary>
    /// 主技能等级下拉选项：随当前主技能类型变化（主动 1 ~ 21，被动 1 ~ 40）。
    /// 2027-01-02 博闻强识：主动技能槽可装备贯注被动技能，此时等级上限取该被动的 40 级。
    /// </summary>
    public IReadOnlyList<SkillLevelOptionViewModel> SkillLevelOptions => _skillLevelOptions;

    /// <summary>当前主技能可选的最高等级：主技能自身的 MaxLevel（被动 40 / 主动 21）；未选技能时按行类型取 40 / 21。</summary>
    private int MaxLevelForCurrentSkill
        => _skill?.MaxLevel ?? SkillRules.MaxLevel(IsPassive ? SkillKind.Passive : SkillKind.Active);

    private static IReadOnlyList<SkillLevelOptionViewModel> BuildLevelOptions(int maxLevel)
        => Enumerable.Range(1, maxLevel).Select(level => new SkillLevelOptionViewModel(level)).ToList();

    public SkillLevelOptionViewModel? SelectedSkillLevelOption
    {
        get => _selectedSkillLevelOption;
        set
        {
            if (value is null || !SetProperty(ref _selectedSkillLevelOption, value))
            {
                return;
            }

            _skillLevel = value.Level;
            NotifyLevelChanged();
            _onSkillLevelChanged?.Invoke(this, _skillLevel);
        }
    }

    public int SkillLevel => _skillLevel;

    public string SkillLevelText => $"Lv.{_skillLevel}";

    public string SkillToolTip => _skill is null
        ? $"左键选择{(IsPassive ? "被动" : "主动")}技能\n右键清空该槽（连带辅助技能）"
        : !IsPassive && RowIndex == 0
            ? $"{_skill.Name}\n左键切换技能（保留辅助技能） · 右键恢复当前角色默认技能（保留辅助技能）"
            : $"{_skill.Name}\n左键切换技能（保留辅助技能） · 右键清空主技能及辅助技能";

    /// <summary>悬浮提示内容：已选主技能时显示该等级属性，未选时显示操作提示。</summary>
    public SkillTooltipViewModel ToolTipContent => _skill is null
        ? SkillTooltipViewModel.CreateHint($"{(IsPassive ? "被动" : "主动")}技能槽", SkillToolTip)
        : SkillTooltipViewModel.Create(_skill, _skillLevel);

    internal void SetSkill(Skill? skill)
    {
        _skill = skill;
        _skillBrush = skill is null ? null : AssetImages.SkillIconBrush(skill.IconFileName);
        int maxLevel = MaxLevelForCurrentSkill;
        _skillLevelOptions = BuildLevelOptions(maxLevel);
        _skillLevel = Math.Min(SkillLoadout.DefaultSkillLevel, maxLevel);
        _selectedSkillLevelOption = _skillLevelOptions.First(o => o.Level == _skillLevel);
        OnPropertyChanged(nameof(SkillLevelOptions));
        OnPropertyChanged(nameof(SelectedSkillLevelOption));
        NotifyLevelChanged();
        OnPropertyChanged(nameof(Skill));
        OnPropertyChanged(nameof(HasSkill));
        OnPropertyChanged(nameof(SkillBrush));
        OnPropertyChanged(nameof(HasSkillIcon));
        OnPropertyChanged(nameof(ShowSkillFallback));
        OnPropertyChanged(nameof(SkillFallbackText));
        OnPropertyChanged(nameof(SelectedSkillName));
        OnPropertyChanged(nameof(SkillToolTip));
    }

    internal void SetSkillLevelSilent(int level)
    {
        int maxLevel = MaxLevelForCurrentSkill;
        if (_skillLevelOptions.Count != maxLevel)
        {
            _skillLevelOptions = BuildLevelOptions(maxLevel);
            OnPropertyChanged(nameof(SkillLevelOptions));
        }

        int clamped = Math.Clamp(level, 1, maxLevel);
        _skillLevel = clamped;
        _selectedSkillLevelOption = _skillLevelOptions.First(o => o.Level == clamped);
        OnPropertyChanged(nameof(SelectedSkillLevelOption));
        NotifyLevelChanged();
    }

    private void NotifyLevelChanged()
    {
        OnPropertyChanged(nameof(SkillLevel));
        OnPropertyChanged(nameof(SkillLevelText));
        OnPropertyChanged(nameof(ToolTipContent));
    }
}

/// <summary>技能选择弹窗里的一张技能卡片（图标 + 名称 + 原生标签）；选择辅助技能时本组已用过的会置灰不可选。</summary>
public sealed class SkillPickerItemViewModel : ObservableObject
{
    private bool _isCurrent;

    public SkillPickerItemViewModel(
        Skill skill,
        bool isCurrent,
        Action<SkillPickerItemViewModel> onSelect,
        bool isUnavailable = false,
        string? unavailableBadgeText = null,
        string? unavailableReason = null)
    {
        Skill = skill;
        _isCurrent = isCurrent;
        IsUnavailable = isUnavailable;
        UnavailableBadgeText = unavailableBadgeText ?? "本组已用";
        UnavailableReason = unavailableReason ?? "该辅助技能已在本组其他槽位使用，不能重复装配";
        IconBrush = AssetImages.SkillIconBrush(skill.IconFileName);
        SelectCommand = new RelayCommand(() =>
        {
            if (!IsUnavailable)
            {
                onSelect(this);
            }
        });

        // 只展示页面原生标签（去掉类型标签「主动 / 辅助 / 被动」），最多 4 个
        IReadOnlyList<string> native = skill.Tags.Where(t => !string.Equals(t, skill.KindTag, StringComparison.Ordinal)).Take(4).ToList();
        TagsText = native.Count > 0 ? string.Join(" · ", native) : skill.KindTag;

        string firstLine = skill.SimpleText.Split('\n', 2)[0].Trim();
        if (firstLine.Length > 120)
        {
            firstLine = firstLine[..120] + "…";
        }

        ToolTipText = IsUnavailable
            ? $"{skill.Name}\n{UnavailableReason}"
            : firstLine.Length > 0 ? $"{skill.Name}\n{firstLine}" : skill.Name;
    }

    public Skill Skill { get; }

    public string Name => Skill.Name;

    /// <summary>辅助技能选择时：该技能已在本组（同一行）的其他辅助槽中使用，不可重复选择。</summary>
    public bool IsUnavailable { get; }

    /// <summary>卡片右上角不可选角标文案（「本组已用」或「仅限第 3 / 5 槽」）。</summary>
    public string UnavailableBadgeText { get; }

    /// <summary>不可选原因（悬浮提示）。</summary>
    public string UnavailableReason { get; }

    /// <summary>技能图标画刷；缺失图标时为 null（界面用首字占位）。</summary>
    public ImageBrush? IconBrush { get; }

    public bool HasIcon => IconBrush is not null;

    public bool ShowFallback => IconBrush is null;

    public string FallbackText => Skill.Name[..1];

    /// <summary>原生标签（去类型标签），如「位移 · 攻击 · 近战 · 物理」。</summary>
    public string TagsText { get; }

    public string ToolTipText { get; }

    /// <summary>选择弹窗卡片悬浮提示：本组已用时给出去重说明，其余展示该技能默认 20 级的属性。</summary>
    public SkillTooltipViewModel TooltipContent => IsUnavailable
        ? SkillTooltipViewModel.CreateHint($"{Skill.Name} · {UnavailableBadgeText}", UnavailableReason + "。")
        : SkillTooltipViewModel.Create(Skill, SkillLoadout.DefaultSkillLevel);

    /// <summary>是否为当前槽位已选的技能（绿色边框 + 右上角 ✔）。</summary>
    public bool IsCurrent
    {
        get => _isCurrent;
        set => SetProperty(ref _isCurrent, value);
    }

    public ICommand SelectCommand { get; }

    /// <summary>按技能名称或标签搜索：单个关键词是否命中（不区分大小写）。</summary>
    public bool Matches(string keyword)
        => Name.Contains(keyword, StringComparison.OrdinalIgnoreCase)
           || Skill.Tags.Any(tag => tag.Contains(keyword, StringComparison.OrdinalIgnoreCase));
}
