using System.Collections.ObjectModel;

namespace TorchlightBuild.Core.Equipment;

/// <summary>
/// 一条装备词缀（词缀族）：同一条词缀的全部 T 阶，按由好到差排列（前缀 / 后缀如 T0+ → T0 → T1 … T7；
/// 基础词缀 / 侵蚀基底只有 1 个档位）。
/// <para>
/// 前缀 / 后缀必须带词缀库（<see cref="Library"/> = 初阶词缀 / 进阶词缀 / 至臻词缀）；
/// 基础词缀与侵蚀基底没有词缀库（<see cref="Library"/> 为 <c>null</c>）。
/// </para>
/// </summary>
public sealed class EquipmentAffixDefinition
{
    public EquipmentAffixDefinition(
        string id,
        EquipmentAffixCategory category,
        EquipmentAffixLibraryKind? library,
        string template,
        IReadOnlyList<EquipmentAffixTier> tiers,
        bool isStitchedLegendary = false)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("词缀 id 不能为空。", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(template))
        {
            throw new ArgumentException($"词缀 {id} 的文本模板（template）不能为空。", nameof(template));
        }

        if (category.IsCraftable() && library is null && !isStitchedLegendary)
        {
            throw new ArgumentException($"词缀 {id} 是{category.DisplayName()}，必须带词缀库（初阶 / 进阶 / 至臻词缀）。", nameof(library));
        }

        if (!category.IsCraftable() && library is not null)
        {
            throw new ArgumentException($"词缀 {id} 是{category.DisplayName()}，没有词缀库（library 必须为 null）。", nameof(library));
        }

        ArgumentNullException.ThrowIfNull(tiers);
        if (tiers.Count == 0)
        {
            throw new ArgumentException($"词缀 {id} 至少需要一个 T 阶。", nameof(tiers));
        }

        if (tiers.Any(t => t is null))
        {
            throw new ArgumentException($"词缀 {id} 的 T 阶不能包含 null。", nameof(tiers));
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (EquipmentAffixTier tier in tiers)
        {
            if (!seen.Add(tier.Tier))
            {
                throw new ArgumentException($"词缀 {id} 的 T 阶 {tier.TierLabel} 重复。", nameof(tiers));
            }
        }

        if (!category.IsCraftable() && tiers.Count != 1)
        {
            throw new ArgumentException($"词缀 {id} 是{category.DisplayName()}，只能有一个档位。", nameof(tiers));
        }

        Id = id;
        Category = category;
        Library = library;
        IsStitchedLegendary = isStitchedLegendary;
        Template = template;
        Tiers = new ReadOnlyCollection<EquipmentAffixTier>(tiers.ToList());
    }

    /// <summary>
    /// 把缝合传奇装备的一条固定词缀包装成可放入渴瘾装备前缀 / 后缀槽的词缀定义。
    /// 它不属于渴瘾打造词缀库（<see cref="Library"/> 为 <c>null</c>），只有所选 T1 / T0 一个档位。
    /// </summary>
    public static EquipmentAffixDefinition ForStitchedLegendary(
        LegendaryAffixDefinition affix,
        LegendaryAffixTier tier,
        EquipmentAffixCategory category)
    {
        ArgumentNullException.ThrowIfNull(affix);
        ArgumentNullException.ThrowIfNull(tier);
        if (category is not (EquipmentAffixCategory.Prefix or EquipmentAffixCategory.Suffix))
        {
            throw new ArgumentException("缝合传奇词缀只能放入前缀或后缀槽。", nameof(category));
        }

        string id = $"stitched.{affix.ItemId}.{(category == EquipmentAffixCategory.Prefix ? "prefix" : "suffix")}.{tier.ModifierId}";
        var slotTier = new EquipmentAffixTier(tier.Tier, tier.ModifierId, tier.Text, tier.Ranges, 0, 0);
        return new EquipmentAffixDefinition(id, category, null, tier.Template, new[] { slotTier }, isStitchedLegendary: true);
    }

    /// <summary>
    /// 把缝合传奇装备的一条固定词缀包装成可放入渴瘾装备前缀 / 后缀槽的词缀定义（同时提供 T0 侵蚀档与 T1 普通档，由好到差排列；
    /// 选择词缀时可按单条词缀选择 T1 或 T0）。Id 沿用 T1 普通档编号，保持与旧存档导出兼容。
    /// </summary>
    public static EquipmentAffixDefinition ForStitchedLegendary(
        LegendaryAffixDefinition affix,
        EquipmentAffixCategory category)
    {
        ArgumentNullException.ThrowIfNull(affix);
        if (category is not (EquipmentAffixCategory.Prefix or EquipmentAffixCategory.Suffix))
        {
            throw new ArgumentException("缝合传奇词缀只能放入前缀或后缀槽。", nameof(category));
        }

        string id = $"stitched.{affix.ItemId}.{(category == EquipmentAffixCategory.Prefix ? "prefix" : "suffix")}.{affix.T1.ModifierId}";
        var tiers = new[]
        {
            new EquipmentAffixTier(affix.T0.Tier, affix.T0.ModifierId, affix.T0.Text, affix.T0.Ranges, 0, 0),
            new EquipmentAffixTier(affix.T1.Tier, affix.T1.ModifierId, affix.T1.Text, affix.T1.Ranges, 0, 0),
        };
        return new EquipmentAffixDefinition(id, category, null, affix.Template, tiers, isStitchedLegendary: true);
    }

    /// <summary>全局唯一 id：<c>equipment.{装备id}.{prefix|suffix|base|corrosion}.{首档 modifierId}</c>。</summary>
    public string Id { get; }

    /// <summary>词缀类别（前缀 / 后缀 / 基础词缀 / 侵蚀基底）。</summary>
    public EquipmentAffixCategory Category { get; }

    /// <summary>类别显示名（中文）。</summary>
    public string CategoryName => Category.DisplayName();

    /// <summary>词缀库（初阶词缀 / 进阶词缀 / 至臻词缀）；基础词缀与侵蚀基底为 <c>null</c>。</summary>
    public EquipmentAffixLibraryKind? Library { get; }

    /// <summary>是否带词缀库（前缀 / 后缀为 true；缝合传奇词缀为 false）。</summary>
    public bool HasLibrary => Library is not null;

    /// <summary>是否来自渴瘾装备缝合的传奇装备词缀（不属于打造词缀库，只有固定 T1 / T0 档）。</summary>
    public bool IsStitchedLegendary { get; }

    /// <summary>是否是至臻词缀（只有物品等级 100 的珍品装备可以选择）。</summary>
    public bool IsPinnacle => Library == EquipmentAffixLibraryKind.Pinnacle;

    /// <summary>
    /// 文本模板：把词缀文本里的数值项替换为 <c>#</c>（百分比保留 <c>%</c>），多行用 <c> / </c> 连接。
    /// 例如 <c># 最大生命</c>、<c>#% 攻击与施法速度 / #% 召唤物攻击与施法速度</c>；取最好档（首行）的文本。
    /// </summary>
    public string Template { get; }

    /// <summary>全部 T 阶，顺序与 tlidb 一致（由好到差：0+、0、1 … 7）。</summary>
    public IReadOnlyList<EquipmentAffixTier> Tiers { get; }

    /// <summary>T 阶数量。</summary>
    public int TierCount => Tiers.Count;

    /// <summary>最好档（第一个 T 阶）。</summary>
    public EquipmentAffixTier BestTier => Tiers[0];

    /// <summary>
    /// 默认物品等级（100）下选择词缀时的默认档位：前缀 / 后缀优先取 <b>T1</b>（<c>Tier == "1"</c>），
    /// 无 T1 时取最好档 <see cref="BestTier"/>；基础词缀 / 侵蚀基底为唯一档位。
    /// </summary>
    public EquipmentAffixTier DefaultTier => DefaultTierForItemLevel(EquipmentInstance.DefaultItemLevel) ?? BestTier;

    /// <summary>某 T 阶在给定装备物品等级下是否已解锁（前缀 / 后缀要求 <c>Lv ≤ 物品等级</c>，且至臻词缀仅限物品等级 100；基础词缀 Lv=0 恒可选）。</summary>
    public bool IsTierAvailable(EquipmentAffixTier? tier, int itemLevel)
        => tier is not null
           && Tiers.Contains(tier)
           && (!Category.IsCraftable() || tier.Level <= itemLevel)
           && (!IsPinnacle || itemLevel >= EquipmentInstance.PricelessItemLevel);

    /// <summary>给定装备物品等级下可选的全部 T 阶（保持由好到差顺序；至臻词缀非物品等级 100 时返回空列表）。</summary>
    public IReadOnlyList<EquipmentAffixTier> AvailableTiers(int itemLevel)
        => !Category.IsCraftable()
            ? Tiers
            : new ReadOnlyCollection<EquipmentAffixTier>(Tiers
                .Where(t => t.Level <= itemLevel && (!IsPinnacle || itemLevel >= EquipmentInstance.PricelessItemLevel))
                .ToList());

    /// <summary>给定装备物品等级下是否至少有一个可选 T 阶。</summary>
    public bool HasAvailableTier(int itemLevel)
        => !Category.IsCraftable()
           || (Tiers.Any(t => t.Level <= itemLevel) && (!IsPinnacle || itemLevel >= EquipmentInstance.PricelessItemLevel));

    /// <summary>
    /// 给定装备物品等级下的默认档位：前缀 / 后缀优先 T1（T1 的 Lv ≤ 物品等级）；
    /// 物品等级不够 T1（或该词缀无 T1）时，取当前物品等级能出现的最高档（Tiers 中首个 Lv ≤ 物品等级者）；
    /// 若该物品等级下没有任何可出 T 阶则返回 <c>null</c>。基础词缀恒为唯一档。
    /// </summary>
    public EquipmentAffixTier? DefaultTierForItemLevel(int itemLevel)
    {
        if (!Category.IsCraftable())
        {
            return BestTier;
        }

        if (IsPinnacle && itemLevel < EquipmentInstance.PricelessItemLevel)
        {
            return null;
        }

        EquipmentAffixTier? t1 = FindTier("1");
        if (t1 is not null && t1.Level <= itemLevel)
        {
            return t1;
        }

        return Tiers.FirstOrDefault(t => t.Level <= itemLevel);
    }

    /// <summary>取指定下标的 T 阶（越界钳制到首尾）。</summary>
    public EquipmentAffixTier TierAt(int index) => Tiers[Math.Clamp(index, 0, Tiers.Count - 1)];

    /// <summary>按 T 阶标签查找（如 <c>0+</c>、<c>1</c>、<c>7</c>）；找不到返回 <c>null</c>。</summary>
    public EquipmentAffixTier? FindTier(string tier)
        => string.IsNullOrEmpty(tier)
            ? null
            : Tiers.FirstOrDefault(t => string.Equals(t.Tier, tier, StringComparison.Ordinal));

    public override string ToString() => $"{Template}（{Id}）";
}
