namespace TorchlightBuild.Core.Memories;

/// <summary>
/// 追忆词缀库：全部追忆词缀定义的唯一登记处与查询入口（与 <see cref="Affix.AffixLibrary"/> 同一套约定）。
/// <list type="bullet">
///   <item>任何来源的追忆词条都必须通过 <see cref="Add"/> / <see cref="Import"/> 进入词缀库；</item>
///   <item>id 全局唯一，重复 id 整批拒绝；</item>
///   <item>界面给追忆设置词条时一律用 <see cref="FindEligible"/> 按容器标签（{ 追忆, 追忆名, 词条位 }）过滤。</item>
/// </list>
/// </summary>
public sealed class MemoryAffixLibrary
{
    private readonly Dictionary<string, MemoryAffixDefinition> _byId = new(StringComparer.Ordinal);
    private readonly List<MemoryAffixDefinition> _ordered = new();

    /// <summary>按加入顺序返回全部追忆词缀定义。</summary>
    public IReadOnlyList<MemoryAffixDefinition> All => _ordered;

    /// <summary>词缀总数。</summary>
    public int Count => _ordered.Count;

    /// <summary>加入一条词缀定义；id 重复时抛 <see cref="InvalidOperationException"/>。</summary>
    public MemoryAffixDefinition Add(MemoryAffixDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (_byId.ContainsKey(definition.Id))
        {
            throw new InvalidOperationException($"追忆词缀库中已存在 id 为「{definition.Id}」的词缀；导入的词缀 id 必须唯一。");
        }

        _byId.Add(definition.Id, definition);
        _ordered.Add(definition);
        return definition;
    }

    /// <summary>批量导入：先整体校验（null / 批次内重复 / 与库内重复），全部通过后一次性写入。</summary>
    public void Import(IEnumerable<MemoryAffixDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);

        List<MemoryAffixDefinition> batch = definitions.ToList();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (MemoryAffixDefinition definition in batch)
        {
            if (definition is null)
            {
                throw new ArgumentException("导入列表不能包含 null。", nameof(definitions));
            }

            if (_byId.ContainsKey(definition.Id) || !seen.Add(definition.Id))
            {
                throw new InvalidOperationException(
                    $"导入的追忆词缀 id「{definition.Id}」重复（与词缀库已有词缀或本批次内其他词缀冲突）。");
            }
        }

        foreach (MemoryAffixDefinition definition in batch)
        {
            _byId.Add(definition.Id, definition);
            _ordered.Add(definition);
        }
    }

    /// <summary>按 id 查找。</summary>
    public MemoryAffixDefinition? Find(string id)
        => !string.IsNullOrEmpty(id) && _byId.TryGetValue(id, out MemoryAffixDefinition? definition) ? definition : null;

    /// <summary>返回带有指定标签的全部追忆词缀。</summary>
    public IEnumerable<MemoryAffixDefinition> FindByTag(string tag)
        => _ordered.Where(d => d.Tags.Contains(tag, StringComparer.Ordinal));

    /// <summary>返回归属指定属性键的全部追忆词缀。</summary>
    public IEnumerable<MemoryAffixDefinition> FindByStat(string stat)
        => _ordered.Where(d => string.Equals(d.Stat, stat, StringComparison.Ordinal));

    /// <summary>按词条位筛选。</summary>
    public IEnumerable<MemoryAffixDefinition> FindBySlot(MemoryAffixSlot slot)
        => _ordered.Where(d => d.Slot == slot);

    /// <summary>
    /// 按容器标签过滤可放入的词缀（界面给追忆选择词条时的标准过滤入口）。
    /// 例：本源的追忆 · 基础词条位 → <c>FindEligible(new[] { "追忆", "本源的追忆", "基础词条" })</c>。
    /// </summary>
    public IReadOnlyList<MemoryAffixDefinition> FindEligible(IReadOnlyCollection<string> containerTags)
    {
        ArgumentNullException.ThrowIfNull(containerTags);
        return _ordered.Where(d => d.IsEligibleFor(containerTags)).ToList();
    }
}
