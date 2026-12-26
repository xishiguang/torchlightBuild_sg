namespace TorchlightBuild.App.ViewModels;

/// <summary>技能槽位右侧等级节点的显示状态（仅用于技能页样式呈现）。</summary>
public enum SkillNodeState
{
    /// <summary>已解锁：亮青色六边形节点（无锁）。</summary>
    Unlocked,

    /// <summary>未解锁（带节点轮廓）：暗色六边形 + 锁图标。</summary>
    LockedFrame,

    /// <summary>未解锁（无轮廓）：仅锁图标。</summary>
    LockedPlain,

    /// <summary>当前选中 / 高亮：发光的大六边形节点。</summary>
    Highlighted,
}

/// <summary>技能槽位横线上的一个等级节点。</summary>
public sealed class SkillNodeViewModel
{
    public SkillNodeViewModel(SkillNodeState state)
    {
        State = state;
    }

    public SkillNodeState State { get; }

    public bool IsUnlocked => State == SkillNodeState.Unlocked;

    public bool IsLockedFrame => State == SkillNodeState.LockedFrame;

    public bool IsLockedPlain => State == SkillNodeState.LockedPlain;

    public bool IsHighlighted => State == SkillNodeState.Highlighted;
}

/// <summary>技能页的一行技能槽（左侧六边形加号按钮 + 右侧 5 个等级节点）。</summary>
public sealed class SkillSlotRowViewModel
{
    public SkillSlotRowViewModel(bool isPassive, params SkillNodeState[] nodes)
    {
        IsPassive = isPassive;
        Nodes = nodes.Select(state => new SkillNodeViewModel(state)).ToList();
    }

    public bool IsPassive { get; }

    public bool IsActive => !IsPassive;

    public IReadOnlyList<SkillNodeViewModel> Nodes { get; }
}
