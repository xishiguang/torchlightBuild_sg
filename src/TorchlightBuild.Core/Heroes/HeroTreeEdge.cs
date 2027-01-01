namespace TorchlightBuild.Core.Heroes;

/// <summary>树状特性的一条前置边：<see cref="ParentId"/> 点亮后才能点亮 <see cref="ChildId"/>。</summary>
public sealed record HeroTreeEdge(string ParentId, string ChildId);

/// <summary>普通英雄中「同一需求等级」的一组互斥特性（只能选一个）。</summary>
public sealed class HeroTraitGroup
{
    public HeroTraitGroup(int requiredLevel, IReadOnlyList<HeroTrait> traits, HeroTraitCategory category = HeroTraitCategory.None)
    {
        RequiredLevel = requiredLevel;
        Category = category;
        Traits = traits ?? throw new ArgumentNullException(nameof(traits));
    }

    /// <summary>该组的需求等级（45 / 60 / 75 等）。</summary>
    public int RequiredLevel { get; }

    /// <summary>该组的特性分类：普通英雄为未分类；创想鬼才按大特性 / 小特性分别成组。</summary>
    public HeroTraitCategory Category { get; }

    /// <summary>是否为带分类的特性组（大特性 / 小特性）。</summary>
    public bool IsCategorized => Category != HeroTraitCategory.None;

    /// <summary>该组可选特性（不含基础特性）。</summary>
    public IReadOnlyList<HeroTrait> Traits { get; }

    /// <summary>组内只有一个候选：满足等级后自动选中，不可取消。</summary>
    public bool IsForced => Traits.Count == 1;
}
