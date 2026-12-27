namespace TorchlightBuild.Core.Divinities;

/// <summary>
/// 冥王神格词缀库：tlidb「冥王 /116」的 116 条冥王天赋点（小型 20 / 中型 20 / 传奇中型 21 / 至臻 55）。
/// 每条词缀是一份固定效果文本，没有数值档位与波动区间；id = <c>divinity.nether-king.{tlidb 节点 id}</c>。
/// </summary>
public sealed class NetherKingDivinityAffixLibrary
{
    private readonly Dictionary<string, NetherKingDivinityAffixDefinition> _byId;

    public NetherKingDivinityAffixLibrary(IEnumerable<NetherKingDivinityAffixDefinition> affixes)
    {
        ArgumentNullException.ThrowIfNull(affixes);

        var all = new List<NetherKingDivinityAffixDefinition>();
        _byId = new Dictionary<string, NetherKingDivinityAffixDefinition>(StringComparer.Ordinal);
        foreach (NetherKingDivinityAffixDefinition affix in affixes)
        {
            if (affix is null)
            {
                throw new ArgumentException("冥王神格词缀列表不能包含 null。", nameof(affixes));
            }

            if (!_byId.TryAdd(affix.Id, affix))
            {
                throw new ArgumentException($"冥王神格词缀 id 重复：{affix.Id}", nameof(affixes));
            }

            all.Add(affix);
        }

        All = all;
    }

    /// <summary>默认冥王神格词缀库（= <see cref="NetherKingDivinityDatabase.Default"/> 的词缀列表）。</summary>
    public static NetherKingDivinityAffixLibrary Default => NetherKingDivinityDatabase.Default.AffixLibrary;

    /// <summary>全部词缀，顺序与 tlidb 冥王页一致：小型 → 中型 → 传奇中型 → 至臻。</summary>
    public IReadOnlyList<NetherKingDivinityAffixDefinition> All { get; }

    /// <summary>词缀条数（116）。</summary>
    public int Count => All.Count;

    /// <summary>按 id 查找（如 <c>divinity.nether-king.90000000</c>）；找不到返回 <c>null</c>。</summary>
    public NetherKingDivinityAffixDefinition? Find(string? id)
        => !string.IsNullOrWhiteSpace(id) && _byId.TryGetValue(id, out NetherKingDivinityAffixDefinition? affix) ? affix : null;

    /// <summary>取指定分类的全部词缀（保持库内顺序）。</summary>
    public IReadOnlyList<NetherKingDivinityAffixDefinition> ByKind(NetherKingDivinityAffixKind kind)
        => All.Where(a => a.Kind == kind).ToList();
}
