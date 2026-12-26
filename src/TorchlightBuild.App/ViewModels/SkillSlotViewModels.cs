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
    private Skill? _support;
    private ImageBrush? _supportBrush;
    private bool _isHighlighted;

    public SkillNodeViewModel(
        SkillSlotRowViewModel row,
        int column,
        SkillNodeState baseState,
        Action<SkillNodeViewModel> onPick)
    {
        Row = row;
        Column = column;
        BaseState = baseState;
        PickCommand = new RelayCommand(() => onPick(this));
    }

    /// <summary>所属技能行（主动第 1 ~ 5 行 / 被动第 1 ~ 4 行）。</summary>
    public SkillSlotRowViewModel Row { get; }

    /// <summary>辅助技能槽序号（0 ~ 4，对应列头 0 / 10 / 15 / 50 / 100）。</summary>
    public int Column { get; }

    /// <summary>未选择辅助技能时的底层显示状态。</summary>
    public SkillNodeState BaseState { get; }

    /// <summary>点击节点：打开辅助技能选择弹窗。</summary>
    public ICommand PickCommand { get; }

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

    /// <summary>是否为当前高亮的辅助技能槽（发光大六边形外框）。</summary>
    public bool IsHighlighted
    {
        get => _isHighlighted;
        set
        {
            if (SetProperty(ref _isHighlighted, value))
            {
                OnPropertyChanged(nameof(ShowUnlocked));
                OnPropertyChanged(nameof(ShowSupportNode));
                OnPropertyChanged(nameof(IsLockedFrame));
                OnPropertyChanged(nameof(IsLockedPlain));
                OnPropertyChanged(nameof(ShowHighlightRing));
            }
        }
    }

    /// <summary>已解锁且没有辅助技能时的空槽样式（青色六边形 + 星点）。</summary>
    public bool ShowUnlocked => !IsHighlighted && _support is null && BaseState == SkillNodeState.Unlocked;

    /// <summary>
    /// 已放入辅助技能（非高亮）：显示为与同一行主动 / 被动技能一致的六边形图标
    /// （主动行蓝色、被动行红色，中央同尺寸技能图标）。
    /// </summary>
    public bool ShowSupportNode => !IsHighlighted && _support is not null;

    /// <summary>未解锁（带节点轮廓）。</summary>
    public bool IsLockedFrame => !IsHighlighted && _support is null && BaseState == SkillNodeState.LockedFrame;

    /// <summary>未解锁（纯锁图标）。</summary>
    public bool IsLockedPlain => !IsHighlighted && _support is null && BaseState == SkillNodeState.LockedPlain;

    /// <summary>高亮且没有辅助技能时显示中心圆环 + 白点；有辅助技能时显示高亮外框 + 技能图标。</summary>
    public bool ShowHighlightRing => IsHighlighted && _support is null;

    public string ToolTipText => _support is null
        ? $"点击选择辅助技能（耗能 {EnergyCost}）"
        : $"{_support.Name} · 耗能 {EnergyCost} · 点击更换或清空辅助技能";

    /// <summary>该辅助槽提供的能量（主动行 0 / 10 / 15 / 50 / 100；被动行 10 / 10 / 15 / 50 / 100）。</summary>
    public int EnergyCost => SkillLoadout.SupportEnergyCost(Row.IsPassive, Column);

    internal void SetSupport(Skill? skill)
    {
        _support = skill;
        _supportBrush = skill is null ? null : AssetImages.SkillIconBrush(skill.IconFileName);
        OnPropertyChanged(nameof(SupportSkill));
        OnPropertyChanged(nameof(HasSupport));
        OnPropertyChanged(nameof(SupportBrush));
        OnPropertyChanged(nameof(HasSupportIcon));
        OnPropertyChanged(nameof(ShowSupportFallback));
        OnPropertyChanged(nameof(SupportFallbackText));
        OnPropertyChanged(nameof(SupportName));
        OnPropertyChanged(nameof(ShowUnlocked));
        OnPropertyChanged(nameof(ShowSupportNode));
        OnPropertyChanged(nameof(IsLockedFrame));
        OnPropertyChanged(nameof(IsLockedPlain));
        OnPropertyChanged(nameof(ShowHighlightRing));
        OnPropertyChanged(nameof(ToolTipText));
    }
}

/// <summary>
/// 技能页的一行技能槽：左侧六边形主技能按钮（主动蓝 / 被动红，选定后显示技能图标与名称）
/// + 右侧 5 个辅助技能槽节点。
/// </summary>
public sealed class SkillSlotRowViewModel : ObservableObject
{
    private Skill? _skill;
    private ImageBrush? _skillBrush;

    public SkillSlotRowViewModel(
        bool isPassive,
        int rowIndex,
        IReadOnlyList<SkillNodeState> baseStates,
        Action<SkillSlotRowViewModel> onPickSkill,
        Action<SkillNodeViewModel> onPickSupport)
    {
        IsPassive = isPassive;
        RowIndex = rowIndex;
        Nodes = baseStates
            .Select((state, index) => new SkillNodeViewModel(this, index, state, onPickSupport))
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

    public string SkillToolTip => _skill is null
        ? (IsPassive ? "点击选择被动技能" : "点击选择主动技能")
        : $"{_skill.Name}\n点击更换或清空{(IsPassive ? "被动" : "主动")}技能";

    internal void SetSkill(Skill? skill)
    {
        _skill = skill;
        _skillBrush = skill is null ? null : AssetImages.SkillIconBrush(skill.IconFileName);
        OnPropertyChanged(nameof(Skill));
        OnPropertyChanged(nameof(HasSkill));
        OnPropertyChanged(nameof(SkillBrush));
        OnPropertyChanged(nameof(HasSkillIcon));
        OnPropertyChanged(nameof(ShowSkillFallback));
        OnPropertyChanged(nameof(SkillFallbackText));
        OnPropertyChanged(nameof(SelectedSkillName));
        OnPropertyChanged(nameof(SkillToolTip));
    }
}

/// <summary>技能选择弹窗里的一张技能卡片（图标 + 名称 + 原生标签）；选择辅助技能时本组已用过的会置灰不可选。</summary>
public sealed class SkillPickerItemViewModel : ObservableObject
{
    private bool _isCurrent;

    public SkillPickerItemViewModel(Skill skill, bool isCurrent, Action<SkillPickerItemViewModel> onSelect, bool isUnavailable = false)
    {
        Skill = skill;
        _isCurrent = isCurrent;
        IsUnavailable = isUnavailable;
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
            ? $"{skill.Name}\n该辅助技能已在本组其他槽位使用，不能重复装配"
            : firstLine.Length > 0 ? $"{skill.Name}\n{firstLine}" : skill.Name;
    }

    public Skill Skill { get; }

    public string Name => Skill.Name;

    /// <summary>辅助技能选择时：该技能已在本组（同一行）的其他辅助槽中使用，不可重复选择。</summary>
    public bool IsUnavailable { get; }

    /// <summary>卡片右上角「本组已用」角标文案。</summary>
    public string UnavailableBadgeText => "本组已用";

    /// <summary>技能图标画刷；缺失图标时为 null（界面用首字占位）。</summary>
    public ImageBrush? IconBrush { get; }

    public bool HasIcon => IconBrush is not null;

    public bool ShowFallback => IconBrush is null;

    public string FallbackText => Skill.Name[..1];

    /// <summary>原生标签（去类型标签），如「位移 · 攻击 · 近战 · 物理」。</summary>
    public string TagsText { get; }

    public string ToolTipText { get; }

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
