namespace TorchlightBuild.Core.PactSpirits;

/// <summary>契约盘节点类型（tlidb 详情页「内环影响 / 中环影响 / 外环影响 / 命运」对应）。</summary>
public enum PactContractNodeKind
{
    Inner,
    Middle,
    Outer,
    FateSlot,
    UndeterminedFateSlot,
}

/// <summary>
/// 一个战斗契灵专属契约盘上的节点（来自 tlidb 详情页）。
/// 前 10 个为自动生效的增益节点（内环 6 / 中环 3 / 外环 1）；
/// 其余为 1 个未定宿命槽位与 5 个未定宿命解锁的额外命运槽位。
/// </summary>
public sealed class PactContractNodeDefinition
{
    public PactContractNodeDefinition(
        int index,
        int level,
        PactContractNodeKind kind,
        string ring,
        string name,
        IReadOnlyList<string> effectLines,
        string icon,
        string iconUrl,
        int dataId)
    {
        Index = index;
        Level = Math.Max(0, level);
        Kind = kind;
        Ring = ring ?? string.Empty;
        Name = name ?? string.Empty;
        EffectLines = effectLines ?? Array.Empty<string>();
        Icon = icon ?? string.Empty;
        IconUrl = iconUrl ?? string.Empty;
        DataId = Math.Max(0, dataId);
    }

    /// <summary>详情页中的顺序（0 起，依次为内环 6 / 中环 3 / 外环 1 / 未定槽 / 命运槽）。</summary>
    public int Index { get; }

    /// <summary>tlidb 的 data-level（1 起）。</summary>
    public int Level { get; }

    public PactContractNodeKind Kind { get; }

    /// <summary>页面原始环位文本（如「内环影响」）。</summary>
    public string Ring { get; }

    public string Name { get; }

    /// <summary>效果行（可能包含多行）。</summary>
    public IReadOnlyList<string> EffectLines { get; }

    public string EffectText => string.Join("\n", EffectLines);

    public string Icon { get; }

    public string IconUrl { get; }

    public int DataId { get; }

    /// <summary>是否为 10 个自动生效的增益节点之一。</summary>
    public bool IsGainNode => Kind is PactContractNodeKind.Inner or PactContractNodeKind.Middle or PactContractNodeKind.Outer;

    /// <summary>内环节点：可被小型命运替换。</summary>
    public bool IsInnerNode => Kind == PactContractNodeKind.Inner;

    /// <summary>中环节点：可被中型命运（含天命 / 双生天命）替换。</summary>
    public bool IsMiddleNode => Kind == PactContractNodeKind.Middle;

    /// <summary>外环节点：永久生效，不可被命运替换。</summary>
    public bool IsOuterNode => Kind == PactContractNodeKind.Outer;

    /// <summary>是否为未定宿命槽位。</summary>
    public bool IsUndeterminedFateSlot => Kind == PactContractNodeKind.UndeterminedFateSlot;

    /// <summary>是否为未定宿命解锁的额外命运槽位数据。</summary>
    public bool IsFateSlot => Kind == PactContractNodeKind.FateSlot;

    /// <summary>是否为可显示在契约盘上的节点（不含 5 个待解锁命运槽）。</summary>
    public bool IsVisibleOnBoard => IsGainNode || IsUndeterminedFateSlot;

    public bool HasIcon => !string.IsNullOrWhiteSpace(Icon);

    public string RingDisplayName => Kind switch
    {
        PactContractNodeKind.Inner => "内环",
        PactContractNodeKind.Middle => "中环",
        PactContractNodeKind.Outer => "外环",
        PactContractNodeKind.FateSlot => "命运槽",
        PactContractNodeKind.UndeterminedFateSlot => "未定宿命槽",
        _ => Ring,
    };

    public string SearchText => string.Join(" ", new[] { Name, Ring, EffectText, Icon, Level.ToString() });

    public override string ToString() => $"{Name}（{RingDisplayName}）";
}
