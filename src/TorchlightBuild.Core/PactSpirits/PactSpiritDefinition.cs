namespace TorchlightBuild.Core.PactSpirits;

/// <summary>
/// 一只契灵（Pactspirit）的定义。
/// 战斗契灵包含专属契约盘、进攻强化与升阶奖励；掉落契灵只保留数据字段。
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
        string enhancementName,
        IReadOnlyList<string> enhancementModifiers,
        IReadOnlyList<string> ascensionRewards,
        string enhancementIconUrl,
        int enhancementId,
        int enhancementLevel,
        string sourceUrl,
        bool isUnnamed = false,
        IReadOnlyList<PactContractNodeDefinition>? contractNodes = null)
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
        EnhancementName = enhancementName ?? string.Empty;
        EnhancementModifiers = enhancementModifiers ?? Array.Empty<string>();
        AscensionRewards = ascensionRewards ?? Array.Empty<string>();
        EnhancementIconUrl = enhancementIconUrl ?? string.Empty;
        EnhancementId = Math.Max(0, enhancementId);
        EnhancementLevel = Math.Max(0, enhancementLevel);
        SourceUrl = sourceUrl ?? string.Empty;
        IsUnnamed = isUnnamed;

        ContractNodes = contractNodes ?? Array.Empty<PactContractNodeDefinition>();
        GainNodes = ContractNodes
            .Where(node => node.IsGainNode)
            .OrderBy(node => node.Index)
            .ToList();
        InnerNodes = GainNodes.Where(node => node.IsInnerNode).ToList();
        MiddleNodes = GainNodes.Where(node => node.IsMiddleNode).ToList();
        OuterNode = GainNodes.FirstOrDefault(node => node.IsOuterNode);
        FateSlots = ContractNodes.Where(node => node.IsFateSlot).ToList();
        UndeterminedFateSlot = ContractNodes.FirstOrDefault(node => node.IsUndeterminedFateSlot);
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

    /// <summary>详情页解析出的专属契约盘全部节点（10 个增益 + 1 未定宿命槽 + 5 个命运槽）。</summary>
    public IReadOnlyList<PactContractNodeDefinition> ContractNodes { get; }

    /// <summary>自动点满的 10 个增益节点（内环 6 / 中环 3 / 外环 1）。</summary>
    public IReadOnlyList<PactContractNodeDefinition> GainNodes { get; }

    /// <summary>内环（Micro）节点；可被小型命运替换。</summary>
    public IReadOnlyList<PactContractNodeDefinition> InnerNodes { get; }

    /// <summary>中环节点；可被中型命运（含天命 / 双生天命）替换。</summary>
    public IReadOnlyList<PactContractNodeDefinition> MiddleNodes { get; }

    /// <summary>外环节点；永久生效，不可被命运替换。</summary>
    public PactContractNodeDefinition? OuterNode { get; }

    /// <summary>未定宿命解锁的额外命运槽位节点（当前数据固定 5 个，实际容量由未定宿命决定）。</summary>
    public IReadOnlyList<PactContractNodeDefinition> FateSlots { get; }

    /// <summary>未定宿命槽位。</summary>
    public PactContractNodeDefinition? UndeterminedFateSlot { get; }

    /// <summary>该契灵是否有完整契约盘数据（10 个增益节点）。</summary>
    public bool HasContractBoard => GainNodes.Count == 10;

    /// <summary>契灵原始属性词条（进攻强化 + 升阶奖励），不会因为安装命运而整体失效。</summary>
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
                EnhancementName,
                Id,
            }.Concat(EnhancementModifiers)
             .Concat(AscensionRewards)
             .Concat(ContractNodes.SelectMany(node => new[] { node.Name, node.EffectText })));

    public override string ToString() => $"{Name}（{Category.DisplayName()} / {Rarity.DisplayName()}）";
}
