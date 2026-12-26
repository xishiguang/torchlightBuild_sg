using TorchlightBuild.Core.Affix;

namespace TorchlightBuild.Core.Memories;

/// <summary>
/// 一个追忆的定义（本源的追忆 / 守己的追忆 / 奋进的追忆）：槽位、图标以及三组词缀池
/// （基础属性 5 条 / 固有词缀 37 条 / 随机词缀 36 条，均为 tlidb 原始数据）。
/// </summary>
public sealed class MemoryDefinition
{
    public MemoryDefinition(
        string id,
        int slot,
        string name,
        string shortName,
        string slug,
        string icon,
        string iconUrl,
        IReadOnlyList<MemoryAffixDefinition> baseAffixes,
        IReadOnlyList<MemoryAffixDefinition> inherentAffixes,
        IReadOnlyList<MemoryAffixDefinition> randomAffixes)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("追忆 id 不能为空。", nameof(id));
        }

        if (slot is < 1 or > 3)
        {
            throw new ArgumentOutOfRangeException(nameof(slot), slot, "追忆槽位只能是 1 / 2 / 3（槽位 0 暂不可选）。");
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("追忆名称不能为空。", nameof(name));
        }

        Id = id;
        Slot = slot;
        Name = name;
        ShortName = shortName ?? string.Empty;
        Slug = slug ?? string.Empty;
        Icon = icon ?? string.Empty;
        IconUrl = iconUrl ?? string.Empty;
        BaseAffixes = ValidatePool(baseAffixes, MemoryAffixSlot.Base, nameof(baseAffixes));
        InherentAffixes = ValidatePool(inherentAffixes, MemoryAffixSlot.Inherent, nameof(inherentAffixes));
        RandomAffixes = ValidatePool(randomAffixes, MemoryAffixSlot.Random, nameof(randomAffixes));

        var all = new List<MemoryAffixDefinition>(BaseAffixes.Count + InherentAffixes.Count + RandomAffixes.Count);
        all.AddRange(BaseAffixes);
        all.AddRange(InherentAffixes);
        all.AddRange(RandomAffixes);
        Affixes = all;
        Tags = new[] { AffixTags.Reminiscence, name };
    }

    /// <summary>追忆 id：origin / discipline / progress。</summary>
    public string Id { get; }

    /// <summary>追忆槽位：1 / 2 / 3。</summary>
    public int Slot { get; }

    /// <summary>追忆种类（= 槽位对应的枚举）。</summary>
    public MemoryKind Kind => (MemoryKind)Slot;

    /// <summary>全名：本源的追忆 / 守己的追忆 / 奋进的追忆。</summary>
    public string Name { get; }

    /// <summary>短名：本源 / 守己 / 奋进。</summary>
    public string ShortName { get; }

    /// <summary>tlidb 页面 slug：Memory_of_Origin 等。</summary>
    public string Slug { get; }

    /// <summary>图标文件名（位于 App 的 Assets/Memories 下）。</summary>
    public string Icon { get; }

    /// <summary>图标原始地址。</summary>
    public string IconUrl { get; }

    /// <summary>基础词条池（基础属性）：本源的追忆为 5 个主属性 / 伤害类，守己为防御类，奋进为速度类。</summary>
    public IReadOnlyList<MemoryAffixDefinition> BaseAffixes { get; }

    /// <summary>固有词条池（37 条，档位 T1 ~ T3）。</summary>
    public IReadOnlyList<MemoryAffixDefinition> InherentAffixes { get; }

    /// <summary>随机词条池（36 条，档位 T0 ~ T3）。</summary>
    public IReadOnlyList<MemoryAffixDefinition> RandomAffixes { get; }

    /// <summary>该追忆的全部词缀（基础 + 固有 + 随机，按此顺序）。</summary>
    public IReadOnlyList<MemoryAffixDefinition> Affixes { get; }

    /// <summary>追忆对象自身的标签：{ 追忆, 追忆名 }（例：{ 追忆, 本源的追忆 }）。</summary>
    public IReadOnlyList<string> Tags { get; }

    /// <summary>取某个词条位的词缀池。</summary>
    public IReadOnlyList<MemoryAffixDefinition> PoolOf(MemoryAffixSlot slot) => slot switch
    {
        MemoryAffixSlot.Base => BaseAffixes,
        MemoryAffixSlot.Inherent => InherentAffixes,
        MemoryAffixSlot.Random => RandomAffixes,
        _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, "未知的追忆词条位。"),
    };

    /// <summary>
    /// 某个词条位的容器标签：{ 追忆, 本源的追忆, 基础词条 }。
    /// 界面选词条时作为 <see cref="MemoryAffixLibrary.FindEligible"/> 的过滤条件。
    /// </summary>
    public IReadOnlyCollection<string> ContainerTags(MemoryAffixSlot slot)
        => new[] { AffixTags.Reminiscence, Name, slot.DisplayName() };

    /// <summary>按标签过滤后、该词条位可选的全部词缀（等价于词缀库 FindEligible(ContainerTags(slot))）。</summary>
    public IReadOnlyList<MemoryAffixDefinition> Eligible(MemoryAffixSlot slot)
    {
        IReadOnlyCollection<string> containerTags = ContainerTags(slot);
        return PoolOf(slot).Where(d => d.IsEligibleFor(containerTags)).ToList();
    }

    private static IReadOnlyList<MemoryAffixDefinition> ValidatePool(
        IReadOnlyList<MemoryAffixDefinition> pool, MemoryAffixSlot expectedSlot, string paramName)
    {
        ArgumentNullException.ThrowIfNull(pool, paramName);
        if (pool.Count == 0)
        {
            throw new ArgumentException($"追忆的{expectedSlot.DisplayName()}池不能为空。", paramName);
        }

        foreach (MemoryAffixDefinition definition in pool)
        {
            if (definition is null)
            {
                throw new ArgumentException("词缀池不能包含 null。", paramName);
            }

            if (definition.Slot != expectedSlot)
            {
                throw new ArgumentException(
                    $"词缀 {definition.Id} 的词条位是 {definition.Slot}，不能放进 {expectedSlot} 池。", paramName);
            }
        }

        if (pool.Select(d => d.Id).Distinct(StringComparer.Ordinal).Count() != pool.Count)
        {
            throw new ArgumentException("词缀池内存在重复 id。", paramName);
        }

        return pool;
    }
}
