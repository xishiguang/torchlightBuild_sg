namespace TorchlightBuild.Core.Memories;

/// <summary>
/// 三个已开放追忆槽位（1 / 2 / 3）的装配状态；槽位 0 暂不可选，不在此列。
/// 通过 <see cref="BuildState.Memories"/> 挂到构建状态上，由「角色」页装配、计算层汇总。
/// </summary>
public sealed class MemoryLoadout
{
    public MemoryLoadout()
    {
        Origin = new MemoryState(MemoryKind.Origin);
        Discipline = new MemoryState(MemoryKind.Discipline);
        Progress = new MemoryState(MemoryKind.Progress);
        All = new[] { Origin, Discipline, Progress };
    }

    /// <summary>槽位 1：本源的追忆。</summary>
    public MemoryState Origin { get; }

    /// <summary>槽位 2：守己的追忆。</summary>
    public MemoryState Discipline { get; }

    /// <summary>槽位 3：奋进的追忆。</summary>
    public MemoryState Progress { get; }

    /// <summary>三个槽位，按槽位顺序（1 → 2 → 3）。</summary>
    public IReadOnlyList<MemoryState> All { get; }

    /// <summary>按槽位编号（1 / 2 / 3）取追忆状态；槽位 0 不可选会抛 <see cref="ArgumentOutOfRangeException"/>。</summary>
    public MemoryState this[int slot] => slot switch
    {
        1 => Origin,
        2 => Discipline,
        3 => Progress,
        _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, "追忆槽位只有 1 / 2 / 3 可选（0 号槽位暂不可选）。"),
    };

    /// <summary>按追忆种类取状态。</summary>
    public MemoryState this[MemoryKind kind] => this[(int)kind];

    /// <summary>指定追忆为「对应特性」提供的特性等级加成（强化等级加成 + 词条固定值）。</summary>
    public int TraitLevelBonusFor(MemoryKind kind) => this[kind].TraitLevelBonus;

    /// <summary>指定追忆对应特性的最终等级 = 基础 1 级 + 该追忆提供的加成（未按英雄最高档截断）。</summary>
    public int TraitLevelFor(MemoryKind kind) => 1 + TraitLevelBonusFor(kind);

    /// <summary>
    /// 指定追忆是否被携带：槽位 1 / 2 / 3 各自固定携带一件追忆（本源的追忆 / 守己的追忆 / 奋进的追忆）。
    /// 每携带一个追忆：树状特性天赋点 +1；非树状英雄对应需求等级（45 ↔ 本源、60 ↔ 守己、75 ↔ 奋进）的特性组被激活。
    /// </summary>
    public bool IsCarried(MemoryKind kind)
        => kind is MemoryKind.Origin or MemoryKind.Discipline or MemoryKind.Progress;

    /// <summary>携带的追忆数量（1 / 2 / 3 号槽位各携带 1 件，当前固定为 3）。</summary>
    public int CarriedCount => All.Count(m => IsCarried(m.Kind));

    /// <summary>三个槽位是否都没有装配任何原本词条。</summary>
    public bool IsEmpty => All.All(m => !m.HasAnyAffix);

    /// <summary>三个追忆上已选的追忆复苏词缀（独立可选栏，不占原本词条；角色最多只生效一条）。</summary>
    public IReadOnlyList<MemoryRevivalAffixDefinition> SelectedRevivalAffixes => All
        .Where(m => m.RevivalAffix is not null)
        .Select(m => m.RevivalAffix!)
        .ToList();

    /// <summary>已开启「+20% 基础属性加成」独立可选栏的追忆数量（仅稀有 / 至臻可选）。</summary>
    public int BaseAttributeBonusCount => All.Count(m => m.HasBaseAttributeBonus20);

    /// <summary>清空全部词条（保留稀有度与等级）。</summary>
    public void ClearAffixes()
    {
        foreach (MemoryState state in All)
        {
            state.ClearAffixes();
        }
    }
}
