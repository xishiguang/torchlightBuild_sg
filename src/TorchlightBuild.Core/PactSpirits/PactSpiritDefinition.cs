namespace TorchlightBuild.Core.PactSpirits;

/// <summary>
/// 一只契灵（Pactspirit）的定义。
/// 战斗契灵包含契约点、进攻强化与升阶奖励；掉落契灵只保留数据字段。
/// </summary>
public sealed class PactSpiritDefinition
{
    public PactSpiritDefinition(
        string id,
        string slug,
        string name,
        PactSpiritCategory category,
        PactSpiritRarity rarity,
        string icon,
        string iconUrl,
        string overview,
        string contractPointText,
        int advanceUnlockPoints,
        string enhancementName,
        IReadOnlyList<string> enhancementModifiers,
        IReadOnlyList<string> ascensionRewards,
        string enhancementIconUrl,
        int enhancementId,
        int enhancementLevel,
        string sourceUrl,
        bool isUnnamed = false)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("契灵 id 不能为空。", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException($"契灵 {id} 的名称不能为空。", nameof(name));
        }

        Id = id;
        Slug = slug ?? string.Empty;
        Name = name;
        Category = category;
        Rarity = rarity;
        Icon = icon ?? string.Empty;
        IconUrl = iconUrl ?? string.Empty;
        Overview = overview ?? string.Empty;
        ContractPointText = contractPointText ?? string.Empty;
        AdvanceUnlockPoints = Math.Max(0, advanceUnlockPoints);
        EnhancementName = enhancementName ?? string.Empty;
        EnhancementModifiers = enhancementModifiers ?? Array.Empty<string>();
        AscensionRewards = ascensionRewards ?? Array.Empty<string>();
        EnhancementIconUrl = enhancementIconUrl ?? string.Empty;
        EnhancementId = Math.Max(0, enhancementId);
        EnhancementLevel = Math.Max(0, enhancementLevel);
        SourceUrl = sourceUrl ?? string.Empty;
        IsUnnamed = isUnnamed;
    }

    /// <summary>稳定 id（tlidb slug；未命名掉落契灵使用图标文件名生成）。</summary>
    public string Id { get; }

    /// <summary>tlidb 页面 slug；未命名条目为空字符串。</summary>
    public string Slug { get; }

    /// <summary>显示名。</summary>
    public string Name { get; }

    /// <summary>类型（攻击 / 法术 / 召唤 / 生存 / 持续 / 元素 / 灵药 / 掉落）。</summary>
    public PactSpiritCategory Category { get; }

    /// <summary>稀有度（魔法 / 稀有 / 传奇）。</summary>
    public PactSpiritRarity Rarity { get; }

    /// <summary>是否为战斗契灵（非掉落）。</summary>
    public bool IsBattle => !Category.IsDrop();

    /// <summary>是否为掉落契灵（只作数据录入）。</summary>
    public bool IsDropOnly => Category.IsDrop();

    /// <summary>图标文件名（<c>Assets/Pactspirits</c> 下）；CDN 缺失时为空。</summary>
    public string Icon { get; }

    /// <summary>图标原始 URL。</summary>
    public string IconUrl { get; }

    /// <summary>是否有可用图标。</summary>
    public bool HasIcon => !string.IsNullOrWhiteSpace(Icon);

    /// <summary>契灵概述（如「增加攻击伤害，攻击暴击，攻击速度」）。</summary>
    public string Overview { get; }

    /// <summary>契约点说明（如「提前解锁1个契约点」）；魔法契灵为空。</summary>
    public string ContractPointText { get; }

    /// <summary>提前解锁的契约点数量（魔法 0 / 稀有 1 / 传奇 2）。</summary>
    public int AdvanceUnlockPoints { get; }

    /// <summary>进攻强化名称（如「进攻强化」或传奇的「狂暴」）。</summary>
    public string EnhancementName { get; }

    /// <summary>进攻强化词条；每项可能包含换行。</summary>
    public IReadOnlyList<string> EnhancementModifiers { get; }

    /// <summary>升阶奖励词条（按升阶档位顺序）；每项可能包含换行。</summary>
    public IReadOnlyList<string> AscensionRewards { get; }

    /// <summary>进攻强化契约技能图标的原始 URL（数据字段，当前不加载图片）。</summary>
    public string EnhancementIconUrl { get; }

    /// <summary>进攻强化契约技能 id（tlidb data-id）。</summary>
    public int EnhancementId { get; }

    /// <summary>进攻强化契约技能等级（tlidb data-level）。</summary>
    public int EnhancementLevel { get; }

    /// <summary>tlidb 详情页地址；未命名条目为空。</summary>
    public string SourceUrl { get; }

    /// <summary>tlidb 列表页没有给出名称的掉落契灵。</summary>
    public bool IsUnnamed { get; }

    /// <summary>契灵原始属性词条（进攻强化 + 升阶奖励）；安装命运后这些内容将被抵消。</summary>
    public IReadOnlyList<string> OriginalModifiers
    {
        get
        {
            var list = new List<string>(EnhancementModifiers.Count + AscensionRewards.Count);
            list.AddRange(EnhancementModifiers);
            list.AddRange(AscensionRewards);
            return list;
        }
    }

    /// <summary>是否带有任何原始属性词条。</summary>
    public bool HasOriginalModifiers => EnhancementModifiers.Count > 0 || AscensionRewards.Count > 0;

    /// <summary>搜索/过滤用的文本（名称 / 类型 / 稀有度 / 概述 / 词条 / id）。</summary>
    public string SearchText =>
        string.Join(
            " ",
            new[]
            {
                Name,
                Category.DisplayName(),
                Category.Key(),
                Rarity.DisplayName(),
                Rarity.Key(),
                Overview,
                ContractPointText,
                EnhancementName,
                Id,
            }.Concat(EnhancementModifiers).Concat(AscensionRewards));

    public override string ToString() => $"{Name}（{Category.DisplayName()} / {Rarity.DisplayName()}）";
}
