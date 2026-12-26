namespace TorchlightBuild.Core.Heroes;

/// <summary>
/// 一个可选英雄（= 角色 + 一套英雄特性），数据来源于 tlidb.com/cn/Hero。
/// <para>
/// 普通英雄（<see cref="IsTree"/> = false）：基础特性常驻 + <see cref="ChoiceGroups"/> 三组互斥选择（45 / 60 / 75）。
/// 特殊英雄（<see cref="IsTree"/> = true）：特性呈树状，由 <see cref="TreeEdges"/> 定义前置关系，
/// 节点坐标见各 <see cref="HeroTrait"/> 的 X / Y / Radius 与 <see cref="TreeViewBox"/>。
/// </para>
/// </summary>
public sealed class Hero
{
    private readonly Dictionary<string, HeroTrait> _traitsById;
    private readonly Dictionary<string, List<HeroTrait>> _parents = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<HeroTrait>> _children = new(StringComparer.Ordinal);

    public Hero(
        string id,
        string name,
        string traitName,
        string description,
        string recommendedSkill,
        string? portrait,
        bool isTree,
        IReadOnlyList<double>? treeViewBox,
        IReadOnlyList<HeroTreeEdge> treeEdges,
        IReadOnlyList<HeroTrait> traits)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("英雄 id 不能为空。", nameof(id));
        }

        Id = id;
        Name = name ?? string.Empty;
        TraitName = traitName ?? string.Empty;
        Description = description ?? string.Empty;
        RecommendedSkill = recommendedSkill ?? string.Empty;
        Portrait = portrait;
        IsTree = isTree;
        TreeViewBox = treeViewBox is { Count: 4 } ? treeViewBox : null;
        TreeEdges = treeEdges ?? Array.Empty<HeroTreeEdge>();
        Traits = traits ?? throw new ArgumentNullException(nameof(traits));

        _traitsById = new Dictionary<string, HeroTrait>(StringComparer.Ordinal);
        foreach (HeroTrait trait in Traits)
        {
            if (!_traitsById.TryAdd(trait.Id, trait))
            {
                throw new ArgumentException($"英雄 {id} 的特性 id 重复：{trait.Id}", nameof(traits));
            }
        }

        foreach (HeroTreeEdge edge in TreeEdges)
        {
            if (!_traitsById.TryGetValue(edge.ParentId, out HeroTrait? parent))
            {
                throw new ArgumentException($"英雄 {id} 的树连线引用了不存在的特性：{edge.ParentId}", nameof(treeEdges));
            }

            if (!_traitsById.TryGetValue(edge.ChildId, out HeroTrait? child))
            {
                throw new ArgumentException($"英雄 {id} 的树连线引用了不存在的特性：{edge.ChildId}", nameof(treeEdges));
            }

            if (!_children.TryGetValue(parent.Id, out List<HeroTrait>? children))
            {
                children = new List<HeroTrait>();
                _children[parent.Id] = children;
            }

            children.Add(child);

            if (!_parents.TryGetValue(child.Id, out List<HeroTrait>? parents))
            {
                parents = new List<HeroTrait>();
                _parents[child.Id] = parents;
            }

            parents.Add(parent);
        }

        ChoiceGroups = Traits
            .Where(t => !t.IsBase)
            .GroupBy(t => t.RequiredLevel)
            .OrderBy(g => g.Key)
            .Select(g => new HeroTraitGroup(g.Key, g.ToList()))
            .ToList();
    }

    /// <summary>页面 slug（如 <c>Anger</c>），全局唯一标识。</summary>
    public string Id { get; }

    /// <summary>角色名，如「狂人 雷恩」。</summary>
    public string Name { get; }

    /// <summary>英雄特性流派名，如「怒火」。</summary>
    public string TraitName { get; }

    /// <summary>界面显示名：「角色名 · 特性流派名」。</summary>
    public string DisplayName => string.IsNullOrEmpty(TraitName) ? Name : $"{Name} · {TraitName}";

    /// <summary>英雄特性的一句话介绍（来自 tlidb）。</summary>
    public string Description { get; }

    /// <summary>推荐核心技能名（来自 tlidb，仅作展示）。</summary>
    public string RecommendedSkill { get; }

    /// <summary>头像文件名（App 的 Assets/Heroes 下），可能为空。</summary>
    public string? Portrait { get; }

    /// <summary>是否为树状特性英雄（赛琳娜·与深海共舞、最终之人、众神之伟智）。</summary>
    public bool IsTree { get; }

    /// <summary>树状 SVG 的 viewBox：X, Y, Width, Height（仅树状英雄有值）。</summary>
    public IReadOnlyList<double>? TreeViewBox { get; }

    /// <summary>树状前置边（父 → 子）。</summary>
    public IReadOnlyList<HeroTreeEdge> TreeEdges { get; }

    /// <summary>全部特性（含基础特性），保持数据原顺序。</summary>
    public IReadOnlyList<HeroTrait> Traits { get; }

    /// <summary>基础特性（需求等级 1，常驻生效）。</summary>
    public HeroTrait? BaseTrait => Traits.FirstOrDefault(t => t.IsBase);

    /// <summary>该英雄所有特性的最高档位等级（通常 5；创想鬼才的分支特性为 6）。</summary>
    public int MaxTier => Traits.Count == 0 ? 0 : Traits.Max(t => t.MaxTier);

    /// <summary>普通英雄按需求等级分组的互斥选择（基础特性不在其中）；树状英雄同样可按等级查看但选择走前置规则。</summary>
    public IReadOnlyList<HeroTraitGroup> ChoiceGroups { get; }

    public HeroTrait? FindTrait(string id) => _traitsById.GetValueOrDefault(id);

    /// <summary>指定特性的前置特性（树状英雄）。</summary>
    public IReadOnlyList<HeroTrait> ParentsOf(string traitId)
        => _parents.TryGetValue(traitId, out List<HeroTrait>? list) ? list : Array.Empty<HeroTrait>();

    /// <summary>指定特性的直接后续特性（树状英雄）。</summary>
    public IReadOnlyList<HeroTrait> ChildrenOf(string traitId)
        => _children.TryGetValue(traitId, out List<HeroTrait>? list) ? list : Array.Empty<HeroTrait>();

    public override string ToString() => DisplayName;
}
