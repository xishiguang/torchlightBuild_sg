namespace TorchlightBuild.Core.Affix;

/// <summary>
/// 词条库：全部词条定义的唯一登记处与查询入口。
/// <para>
/// 约定：
/// <list type="bullet">
///   <item>任何来源（手工录入、批量导入、AI 生成）的词条都必须通过 <see cref="Add"/> / <see cref="Import"/> 进入词条库；</item>
///   <item>id 全局唯一，重复 id 会被拒绝（整批导入要么全部成功，要么全部不写入）；</item>
///   <item>界面给物品（追忆 / 装备 / 天赋 / 神格 / 天命 / 宠物）设置词条时，一律用
///     <see cref="FindEligible"/> 按容器标签过滤，不允许绕过标签规则直接取全部词条。</item>
/// </list>
/// </para>
/// </summary>
public sealed class AffixLibrary
{
    private readonly Dictionary<string, AffixDefinition> _byId = new(StringComparer.Ordinal);
    private readonly List<AffixDefinition> _ordered = new();

    /// <summary>按加入顺序返回全部词条定义。</summary>
    public IReadOnlyList<AffixDefinition> All => _ordered;

    /// <summary>词条总数。</summary>
    public int Count => _ordered.Count;

    /// <summary>
    /// 创建内置示例词条库（数据见 <see cref="AffixSeedData"/>）。
    /// 示例数值仅用于跑通链路与测试，不是游戏真实数值。
    /// </summary>
    public static AffixLibrary CreateWithSeedData()
    {
        var library = new AffixLibrary();
        library.Import(AffixSeedData.CreateDefinitions());
        return library;
    }

    /// <summary>加入一条词条定义；id 重复时抛 <see cref="InvalidOperationException"/>。</summary>
    public AffixDefinition Add(AffixDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (_byId.ContainsKey(definition.Id))
        {
            throw new InvalidOperationException($"词条库中已存在 id 为「{definition.Id}」的词条；导入的词条 id 必须唯一。");
        }

        _byId.Add(definition.Id, definition);
        _ordered.Add(definition);
        return definition;
    }

    /// <summary>
    /// 批量导入词条定义：先整体校验（空项、批次内重复、与库内重复），全部通过后一次性写入。
    /// 任一条不合法都会抛异常且不写入任何词条，避免留下半截数据。
    /// </summary>
    public void Import(IEnumerable<AffixDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);

        List<AffixDefinition> batch = definitions.ToList();
        var seenInBatch = new HashSet<string>(StringComparer.Ordinal);
        foreach (AffixDefinition definition in batch)
        {
            if (definition is null)
            {
                throw new ArgumentException("导入列表不能包含 null。", nameof(definitions));
            }

            if (_byId.ContainsKey(definition.Id) || !seenInBatch.Add(definition.Id))
            {
                throw new InvalidOperationException(
                    $"导入的词条 id「{definition.Id}」重复（与词条库已有词条或本批次内其他词条冲突）。");
            }
        }

        foreach (AffixDefinition definition in batch)
        {
            _byId.Add(definition.Id, definition);
            _ordered.Add(definition);
        }
    }

    /// <summary>按 id 查找词条定义。</summary>
    public AffixDefinition? Find(string id)
        => !string.IsNullOrEmpty(id) && _byId.TryGetValue(id, out AffixDefinition? definition) ? definition : null;

    /// <summary>返回带有指定标签的全部词条。</summary>
    public IEnumerable<AffixDefinition> FindByTag(string tag)
        => _ordered.Where(d => d.Tags.Contains(tag, StringComparer.Ordinal));

    /// <summary>返回归属指定属性键的全部词条。</summary>
    public IEnumerable<AffixDefinition> FindByStat(string stat)
        => _ordered.Where(d => string.Equals(d.Stat, stat, StringComparison.Ordinal));

    /// <summary>按普通 / 额外类型筛选。</summary>
    public IEnumerable<AffixDefinition> FindByKind(AffixKind kind)
        => _ordered.Where(d => d.Kind == kind);

    /// <summary>
    /// 按容器标签过滤可放入的词条（界面给物品设置词条时的标准过滤入口）。
    /// <paramref name="containerTags"/> 传物品自身的标签，例如法杖为 { 装备, 法杖 }、追忆为 { 追忆 }。
    /// 匹配规则见 <see cref="AffixDefinition.IsEligibleFor"/>。
    /// </summary>
    public IReadOnlyList<AffixDefinition> FindEligible(IReadOnlyCollection<string> containerTags)
    {
        ArgumentNullException.ThrowIfNull(containerTags);
        return _ordered.Where(d => d.IsEligibleFor(containerTags)).ToList();
    }
}
