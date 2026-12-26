using System.Collections.ObjectModel;

namespace TorchlightBuild.Core.Equipment;

/// <summary>
/// 一个装备类型的词缀库（tlidb 装备详情页「打造」页签的全部词缀）：
/// 前缀、后缀（各含初阶 / 进阶 / 至臻词缀库的全部 T 阶）、基础词缀、侵蚀基底。
/// 38 件基础装备各对应一份，装备 id / 名称 / 分类与 <see cref="EquipmentDatabase"/> 一致。
/// </summary>
public sealed class EquipmentAffixSet
{
    public EquipmentAffixSet(
        string id,
        string name,
        EquipmentCategory category,
        string slug,
        string sourceUrl,
        IReadOnlyList<EquipmentAffixDefinition> prefixes,
        IReadOnlyList<EquipmentAffixDefinition> suffixes,
        IReadOnlyList<EquipmentAffixDefinition> baseAffixes,
        IReadOnlyList<EquipmentAffixDefinition> corrosionBaseAffixes)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("装备 id 不能为空。", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException($"装备 {id} 的名称不能为空。", nameof(name));
        }

        Id = id;
        Name = name;
        Category = category;
        Slug = slug ?? string.Empty;
        SourceUrl = sourceUrl ?? string.Empty;
        Prefixes = ValidatePool(prefixes, EquipmentAffixCategory.Prefix, nameof(prefixes));
        Suffixes = ValidatePool(suffixes, EquipmentAffixCategory.Suffix, nameof(suffixes));
        BaseAffixes = ValidatePool(baseAffixes, EquipmentAffixCategory.Base, nameof(baseAffixes));
        CorrosionBaseAffixes = ValidatePool(corrosionBaseAffixes, EquipmentAffixCategory.CorrosionBase, nameof(corrosionBaseAffixes));

        var all = new List<EquipmentAffixDefinition>(
            Prefixes.Count + Suffixes.Count + BaseAffixes.Count + CorrosionBaseAffixes.Count);
        all.AddRange(Prefixes);
        all.AddRange(Suffixes);
        all.AddRange(BaseAffixes);
        all.AddRange(CorrosionBaseAffixes);
        AllAffixes = new ReadOnlyCollection<EquipmentAffixDefinition>(all);
    }

    /// <summary>装备类型 id（与 <see cref="EquipmentDatabase"/> 一致），如 <c>claw</c>、<c>str-shield</c>。</summary>
    public string Id { get; }

    /// <summary>中文名，如「爪」「力量盾牌」。</summary>
    public string Name { get; }

    /// <summary>装备分类（单手 / 双手 / 头部 / 胸甲 / 手套 / 鞋子 / 盾牌 / 项链 / 戒指 / 灵戒 / 腰带）。</summary>
    public EquipmentCategory Category { get; }

    /// <summary>分类显示名（中文），如「单手」。</summary>
    public string CategoryName => Category.DisplayName();

    /// <summary>tlidb 装备类型页 slug，如 <c>STR_Shield</c>。</summary>
    public string Slug { get; }

    /// <summary>tlidb 装备类型页地址，如 <c>https://tlidb.com/cn/STR_Shield</c>（打造页签为 <c>#力量盾牌打造</c>）。</summary>
    public string SourceUrl { get; }

    /// <summary>前缀词缀（保持 tlidb 打造页「前缀」表顺序，即按词缀库 初阶 → 进阶 → 至臻）。</summary>
    public IReadOnlyList<EquipmentAffixDefinition> Prefixes { get; }

    /// <summary>后缀词缀（保持 tlidb 打造页「后缀」表顺序）。</summary>
    public IReadOnlyList<EquipmentAffixDefinition> Suffixes { get; }

    /// <summary>基础词缀（来自「基础词缀」卡片，单档）。</summary>
    public IReadOnlyList<EquipmentAffixDefinition> BaseAffixes { get; }

    /// <summary>侵蚀基底词缀（来自「侵蚀基底」卡片，单档）。</summary>
    public IReadOnlyList<EquipmentAffixDefinition> CorrosionBaseAffixes { get; }

    /// <summary>该装备类型的全部词缀：前缀 → 后缀 → 基础词缀 → 侵蚀基底。</summary>
    public IReadOnlyList<EquipmentAffixDefinition> AllAffixes { get; }

    /// <summary>词缀条数。</summary>
    public int AffixCount => AllAffixes.Count;

    /// <summary>T 阶总行数（全部词缀的 <see cref="EquipmentAffixDefinition.TierCount"/> 之和）。</summary>
    public int TierCount => AllAffixes.Sum(a => a.TierCount);

    /// <summary>取指定类别的全部词缀。</summary>
    public IReadOnlyList<EquipmentAffixDefinition> ByCategory(EquipmentAffixCategory category) => category switch
    {
        EquipmentAffixCategory.Prefix => Prefixes,
        EquipmentAffixCategory.Suffix => Suffixes,
        EquipmentAffixCategory.Base => BaseAffixes,
        EquipmentAffixCategory.CorrosionBase => CorrosionBaseAffixes,
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, "未知的装备词缀类别。"),
    };

    /// <summary>取指定词缀库的全部词缀（前缀 + 后缀中 <see cref="EquipmentAffixDefinition.Library"/> 等于该词缀库的词缀）。</summary>
    public IReadOnlyList<EquipmentAffixDefinition> ByLibrary(EquipmentAffixLibraryKind library)
        => Prefixes.Concat(Suffixes).Where(a => a.Library == library).ToList();

    /// <summary>取指定类别 + 词缀库的词缀池，例如 <c>PoolOf(EquipmentAffixCategory.Prefix, EquipmentAffixLibraryKind.Advanced)</c> = 进阶前缀。</summary>
    public IReadOnlyList<EquipmentAffixDefinition> PoolOf(EquipmentAffixCategory category, EquipmentAffixLibraryKind library)
        => ByCategory(category).Where(a => a.Library == library).ToList();

    private static IReadOnlyList<EquipmentAffixDefinition> ValidatePool(
        IReadOnlyList<EquipmentAffixDefinition> affixes,
        EquipmentAffixCategory expected,
        string paramName)
    {
        ArgumentNullException.ThrowIfNull(affixes, paramName);
        if (affixes.Any(a => a is null))
        {
            throw new ArgumentException($"词缀列表（{expected.DisplayName()}）不能包含 null。", paramName);
        }

        foreach (EquipmentAffixDefinition affix in affixes)
        {
            if (affix.Category != expected)
            {
                throw new ArgumentException(
                    $"词缀 {affix.Id} 的类别是{affix.Category.DisplayName()}，不能放入{expected.DisplayName()}列表。",
                    paramName);
            }
        }

        return new ReadOnlyCollection<EquipmentAffixDefinition>(affixes.ToList());
    }

    public override string ToString() => $"{Name}（{Id}）";
}
