namespace TorchlightBuild.Core.Talents;

/// <summary>
/// 天赋词缀库：30 块天赋板的全部天赋点（天赋树节点 + 核心天赋）构成的天赋词缀库。
/// <para>
/// 数据直接派生自 <see cref="TalentDatabase"/>（talents.json 的 <c>tree.nodes</c> / <c>tree.coreTalents</c> 的
/// <c>description</c>），不另存数据文件：每个天赋点一条词缀，id = <c>talent.{天赋板id}.{节点id}</c>；
/// 没有效果文本（<c>description</c> 为空）的节点不产生词缀。
/// 顺序：天赋板顺序（6 块「……之神」→ 24 块进阶板）→ 板内先天赋树节点（按列、行），再核心天赋（按门槛、组内序号）。
/// </para>
/// </summary>
public sealed class TalentAffixLibrary
{
    private static readonly Lazy<TalentAffixLibrary> LazyDefault = new(() => TalentDatabase.Default.Affixes, isThreadSafe: true);

    private readonly Dictionary<string, TalentAffixDefinition> _byId;

    public TalentAffixLibrary(IEnumerable<TalentAffixDefinition> affixes)
    {
        ArgumentNullException.ThrowIfNull(affixes);

        var all = new List<TalentAffixDefinition>();
        _byId = new Dictionary<string, TalentAffixDefinition>(StringComparer.Ordinal);
        foreach (TalentAffixDefinition affix in affixes)
        {
            if (affix is null)
            {
                throw new ArgumentException("天赋词缀列表不能包含 null。", nameof(affixes));
            }

            if (!_byId.TryAdd(affix.Id, affix))
            {
                throw new ArgumentException($"天赋词缀 id 重复：{affix.Id}", nameof(affixes));
            }

            all.Add(affix);
        }

        All = all;
    }

    /// <summary>默认天赋词缀库（= <see cref="TalentDatabase.Default"/> 的 <see cref="TalentDatabase.Affixes"/>）。</summary>
    public static TalentAffixLibrary Default => LazyDefault.Value;

    /// <summary>由一组天赋板构造天赋词缀库（每个天赋树节点 / 核心天赋一条词缀，跳过没有效果文本的节点）。</summary>
    public static TalentAffixLibrary FromBoards(IEnumerable<TalentBoard> boards)
    {
        ArgumentNullException.ThrowIfNull(boards);

        var affixes = new List<TalentAffixDefinition>();
        foreach (TalentBoard board in boards)
        {
            ArgumentNullException.ThrowIfNull(board);

            foreach (TalentTreeNode node in board.Tree.Nodes)
            {
                if (string.IsNullOrWhiteSpace(node.Description))
                {
                    continue;
                }

                affixes.Add(new TalentAffixDefinition(
                    $"talent.{board.Id}.{node.Id}",
                    board.Id,
                    board.Name,
                    board.IsGod,
                    node.Id,
                    node.Name,
                    TalentAffixKinds.FromNodeKind(node.Kind),
                    node.RequiredPoints,
                    node.MaxPoints,
                    node.Description));
            }

            foreach (TalentCoreNode core in board.Tree.CoreNodes)
            {
                if (string.IsNullOrWhiteSpace(core.Description))
                {
                    continue;
                }

                affixes.Add(new TalentAffixDefinition(
                    $"talent.{board.Id}.{core.Id}",
                    board.Id,
                    board.Name,
                    board.IsGod,
                    core.Id,
                    core.Name,
                    TalentAffixKind.Core,
                    core.RequiredPoints,
                    1,
                    core.Description));
            }
        }

        return new TalentAffixLibrary(affixes);
    }

    /// <summary>全部天赋词缀（天赋板顺序 → 板内天赋树节点（按列、行）→ 核心天赋（按门槛、组内序号））。</summary>
    public IReadOnlyList<TalentAffixDefinition> All { get; }

    /// <summary>天赋词缀条数（1014 = 天赋树节点 882 + 核心天赋 132）。</summary>
    public int Count => All.Count;

    /// <summary>按 id 查找（如 <c>talent.God_of_Might.n-2-0</c>）；找不到返回 <c>null</c>。</summary>
    public TalentAffixDefinition? Find(string id)
        => !string.IsNullOrEmpty(id) && _byId.TryGetValue(id, out TalentAffixDefinition? affix) ? affix : null;

    /// <summary>取某块天赋板的全部天赋词缀（保持库内顺序）。</summary>
    public IReadOnlyList<TalentAffixDefinition> ByBoard(string boardId)
        => string.IsNullOrEmpty(boardId)
            ? Array.Empty<TalentAffixDefinition>()
            : All.Where(a => string.Equals(a.BoardId, boardId, StringComparison.Ordinal)).ToList();

    /// <summary>取指定类型的全部天赋词缀（保持库内顺序）。</summary>
    public IReadOnlyList<TalentAffixDefinition> ByKind(TalentAffixKind kind)
        => All.Where(a => a.Kind == kind).ToList();
}
