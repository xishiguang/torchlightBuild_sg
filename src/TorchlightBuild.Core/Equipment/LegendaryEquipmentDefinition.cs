using System.Collections.ObjectModel;

namespace TorchlightBuild.Core.Equipment;

/// <summary>
/// 传奇装备的一个固定词缀条目：真实词缀（<see cref="Affix"/>）或页面上的随机占位文本（<see cref="Placeholder"/>）。
/// </summary>
public sealed class LegendaryEquipmentEntry
{
    private LegendaryEquipmentEntry(LegendaryAffixDefinition? affix, string? placeholder)
    {
        Affix = affix;
        Placeholder = placeholder;
    }

    /// <summary>真实固定词缀；占位条目为 <c>null</c>。</summary>
    public LegendaryAffixDefinition? Affix { get; }

    /// <summary>占位文本（如「&lt;随机一条暴击或返还词缀&gt;」）；真实词缀为 <c>null</c>。</summary>
    public string? Placeholder { get; }

    /// <summary>是否是随机占位条目（没有可解析的真实词缀）。</summary>
    public bool IsPlaceholder => Affix is null;

    public static LegendaryEquipmentEntry ForAffix(LegendaryAffixDefinition affix)
    {
        ArgumentNullException.ThrowIfNull(affix);
        return new LegendaryEquipmentEntry(affix, null);
    }

    public static LegendaryEquipmentEntry ForPlaceholder(string placeholder)
    {
        if (string.IsNullOrWhiteSpace(placeholder))
        {
            throw new ArgumentException("传奇装备占位文本不能为空。", nameof(placeholder));
        }

        return new LegendaryEquipmentEntry(null, placeholder);
    }
}

/// <summary>
/// 一件传奇装备的固定词缀定义（来自 tlidb 各装备类型页的「传奇装备」与「传奇装备已侵蚀」页签）。
/// 词缀固定、不可打造编辑；<see cref="Affixes"/> 只包含真实词缀，占位条目保留在 <see cref="Entries"/> 中。
/// </summary>
public sealed class LegendaryEquipmentDefinition
{
    public LegendaryEquipmentDefinition(
        string id,
        string name,
        string slug,
        string typeId,
        string typeName,
        EquipmentCategory category,
        int requiredLevel,
        IReadOnlyList<LegendaryEquipmentEntry> entries,
        string iconUrl = "")
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("传奇装备 id 不能为空。", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException($"传奇装备 {id} 的名称不能为空。", nameof(name));
        }

        if (string.IsNullOrWhiteSpace(typeId))
        {
            throw new ArgumentException($"传奇装备 {id} 缺少装备类型 id。", nameof(typeId));
        }

        if (string.IsNullOrWhiteSpace(typeName))
        {
            throw new ArgumentException($"传奇装备 {id} 缺少装备类型名称。", nameof(typeName));
        }

        if (requiredLevel < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(requiredLevel), requiredLevel, $"传奇装备 {id} 的需求等级必须大于 0。");
        }

        ArgumentNullException.ThrowIfNull(entries);
        if (entries.Count == 0)
        {
            throw new ArgumentException($"传奇装备 {name} 至少需要一条固定词缀。", nameof(entries));
        }

        if (entries.Any(e => e is null))
        {
            throw new ArgumentException($"传奇装备 {name} 的词缀条目不能包含 null。", nameof(entries));
        }

        Id = id;
        Name = name;
        Slug = slug ?? string.Empty;
        TypeId = typeId;
        TypeName = typeName;
        Category = category;
        RequiredLevel = requiredLevel;
        IconUrl = iconUrl ?? string.Empty;
        Entries = new ReadOnlyCollection<LegendaryEquipmentEntry>(entries.ToList());
        Affixes = new ReadOnlyCollection<LegendaryAffixDefinition>(
            entries.Where(e => e.Affix is not null).Select(e => e.Affix!).ToList());
        Placeholders = new ReadOnlyCollection<string>(
            entries.Where(e => e.Placeholder is not null).Select(e => e.Placeholder!).ToList());
    }

    /// <summary>传奇装备 id（如 <c>eternal-moon</c>）。</summary>
    public string Id { get; }

    /// <summary>传奇装备中文名（如「不落之月」）。</summary>
    public string Name { get; }

    /// <summary>tlidb 页面 slug（如 <c>Eternal_Moon</c>）。</summary>
    public string Slug { get; }

    /// <summary>所属装备类型 id（如 <c>claw</c>）。</summary>
    public string TypeId { get; }

    /// <summary>所属装备类型中文名（如「爪」）。</summary>
    public string TypeName { get; }

    /// <summary>装备大类（用于槽位过滤与分类筛选）。</summary>
    public EquipmentCategory Category { get; }

    /// <summary>装备大类显示名。</summary>
    public string CategoryName => Category.DisplayName();

    /// <summary>需求等级（1 ~ 66），同时作为装备实例的物品等级。</summary>
    public int RequiredLevel { get; }

    /// <summary>需求等级展示文本（「需求等级 N」）。</summary>
    public string RequiredLevelText => $"需求等级 {RequiredLevel}";

    /// <summary>tlidb 图标地址（仅记录，不打包）。</summary>
    public string IconUrl { get; }

    /// <summary>全部词缀条目（含随机占位条目，保持页面顺序）。</summary>
    public IReadOnlyList<LegendaryEquipmentEntry> Entries { get; }

    /// <summary>真实固定词缀（不含占位条目，保持页面顺序）。</summary>
    public IReadOnlyList<LegendaryAffixDefinition> Affixes { get; }

    /// <summary>随机占位文本（保持页面顺序）。</summary>
    public IReadOnlyList<string> Placeholders { get; }

    /// <summary>固定词缀条目数量（含占位条目）。</summary>
    public int AffixCount => Entries.Count;

    /// <summary>按 T1 modifierId 查找本装备的一条真实词缀；找不到返回 <c>null</c>。</summary>
    public LegendaryAffixDefinition? FindAffixByModifierId(string? modifierId)
        => string.IsNullOrWhiteSpace(modifierId)
            ? null
            : Affixes.FirstOrDefault(a => string.Equals(a.T1.ModifierId, modifierId, StringComparison.Ordinal));

    public override string ToString() => $"{Name}（{Id} · {TypeName}）";
}
