namespace TorchlightBuild.Core.Heroes;

/// <summary>
/// 英雄特性（天赋树上的一个节点）。
/// <para>
/// 普通英雄：按 <see cref="RequiredLevel"/> 分组，同组互斥；需求等级 1 的为基础特性（常驻，不占特性点）。
/// 若特性带 <see cref="Category"/>（大特性 / 小特性），则按「需求等级 + 分类」分组，同等级大特性、小特性各选 1 个。
/// 特殊英雄（<see cref="Hero.IsTree"/>）：带树坐标，通过 <see cref="Hero.TreeEdges"/> 表达前置关系。
/// </para>
/// </summary>
public sealed class HeroTrait
{
    public HeroTrait(
        string id,
        string name,
        int requiredLevel,
        string? icon,
        double? x,
        double? y,
        double? radius,
        IReadOnlyList<HeroTraitTier> tiers,
        HeroTraitCategory category = HeroTraitCategory.None)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("特性 id 不能为空。", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("特性名称不能为空。", nameof(name));
        }

        if (requiredLevel < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(requiredLevel), requiredLevel, "需求等级必须 ≥ 1。");
        }

        Id = id;
        Name = name;
        RequiredLevel = requiredLevel;
        Icon = icon;
        X = x;
        Y = y;
        Radius = radius;
        Tiers = (tiers ?? throw new ArgumentNullException(nameof(tiers))).OrderBy(t => t.Level).ToList();
        Category = category;
    }

    public string Id { get; }

    public string Name { get; }

    /// <summary>需求角色等级。</summary>
    public int RequiredLevel { get; }

    /// <summary>特性分类：未分类（普通）/ 大特性 / 小特性。基础特性恒为未分类。</summary>
    public HeroTraitCategory Category { get; }

    /// <summary>特性图标文件名（位于 App 的 Assets/Heroes/Traits 下），可能为空。</summary>
    public string? Icon { get; }

    /// <summary>树状坐标（仅 <see cref="Hero.IsTree"/> 的英雄有值），坐标系与 <see cref="Hero.TreeViewBox"/> 一致。</summary>
    public double? X { get; }

    public double? Y { get; }

    public double? Radius { get; }

    /// <summary>各等级档位，按等级升序。</summary>
    public IReadOnlyList<HeroTraitTier> Tiers { get; }

    /// <summary>是否基础特性（需求等级 1，默认激活，不占特性点）。</summary>
    public bool IsBase => RequiredLevel <= 1;

    /// <summary>最高可选特性等级（无档位时为 0）。</summary>
    public int MaxTier => Tiers.Count == 0 ? 0 : Tiers[^1].Level;

    /// <summary>最低档位等级（无档位时为 0）。</summary>
    public int MinTier => Tiers.Count == 0 ? 0 : Tiers[0].Level;

    /// <summary>
    /// 取指定特性等级对应的档位：取不超过 <paramref name="rank"/> 的最高档；低于最低档时取最低档。
    /// 无任何档位时返回 <c>null</c>。
    /// </summary>
    public HeroTraitTier? TierAt(int rank)
    {
        if (Tiers.Count == 0)
        {
            return null;
        }

        HeroTraitTier? found = null;
        foreach (HeroTraitTier tier in Tiers)
        {
            if (tier.Level <= rank)
            {
                found = tier;
            }
            else
            {
                break;
            }
        }

        return found ?? Tiers[0];
    }

    /// <summary>取指定特性等级下的效果文本；无档位时返回空列表。</summary>
    public IReadOnlyList<string> LinesAt(int rank) => TierAt(rank)?.Lines ?? Array.Empty<string>();

    public override string ToString() => $"{Name}（需求等级 {RequiredLevel}）";
}
