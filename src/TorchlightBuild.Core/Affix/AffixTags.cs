namespace TorchlightBuild.Core.Affix;

/// <summary>标签分组。匹配时按分组逐组判断（详见 <see cref="AffixDefinition.IsEligibleFor"/>）。</summary>
public enum AffixTagGroup
{
    /// <summary>来源标签：追忆、装备、天赋、神格、天命、宠物。</summary>
    Source,

    /// <summary>装备位置标签：匕首、法杖等。</summary>
    EquipmentSlot,

    /// <summary>追忆种类标签：本源的追忆 / 守己的追忆 / 奋进的追忆（决定词条属于哪一个追忆）。</summary>
    MemoryKind,

    /// <summary>追忆词条位标签：基础词条 / 固有词条 / 随机词条（决定词条能放进哪个词条位）。</summary>
    MemorySlot,
}

/// <summary>
/// 词条所属标签注册表。
/// <para>
/// 标签分为两组：来源标签（追忆 / 装备 / 天赋 / 神格 / 天命 / 宠物）与装备位置标签（匕首 / 法杖等）。
/// 一个词条可以同时拥有多个标签（可跨组）。新标签通过 <see cref="Register"/> 追加；
/// 词条定义只能使用已注册的标签，避免导入数据时出现“孤儿标签”。
/// </para>
/// </summary>
public static class AffixTags
{
    // ---------- 来源标签 ----------

    public const string Reminiscence = "追忆";
    public const string Equipment = "装备";
    public const string Talent = "天赋";
    public const string Divinity = "神格";
    public const string Destiny = "天命";
    public const string Pet = "宠物";

    // ---------- 装备位置标签（起始示例集，可继续 Register 追加） ----------

    public const string Dagger = "匕首";
    public const string Staff = "法杖";
    public const string LongStaff = "长杖";
    public const string OneHandSword = "单手剑";
    public const string OneHandAxe = "单手斧";
    public const string OneHandMace = "单手锤";
    public const string TwoHandSword = "双手剑";
    public const string TwoHandAxe = "双手斧";
    public const string TwoHandMace = "双手锤";
    public const string Bow = "弓";
    public const string Shield = "盾";

    // ---------- 追忆种类标签（第 3 组） ----------

    public const string MemoryOrigin = "本源的追忆";
    public const string MemoryDiscipline = "守己的追忆";
    public const string MemoryProgress = "奋进的追忆";

    // ---------- 追忆词条位标签（第 4 组） ----------

    public const string MemoryBaseAffix = "基础词条";
    public const string MemoryInherentAffix = "固有词条";
    public const string MemoryRandomAffix = "随机词条";

    private static readonly object SyncRoot = new();
    private static readonly Dictionary<string, AffixTagGroup> Registry = new(StringComparer.Ordinal);

    static AffixTags()
    {
        Register(AffixTagGroup.Source, Reminiscence, Equipment, Talent, Divinity, Destiny, Pet);
        Register(
            AffixTagGroup.EquipmentSlot,
            Dagger, Staff, LongStaff, OneHandSword, OneHandAxe, OneHandMace, TwoHandSword, TwoHandAxe, TwoHandMace, Bow, Shield);
        Register(AffixTagGroup.MemoryKind, MemoryOrigin, MemoryDiscipline, MemoryProgress);
        Register(AffixTagGroup.MemorySlot, MemoryBaseAffix, MemoryInherentAffix, MemoryRandomAffix);
    }

    /// <summary>当前已注册的全部标签。</summary>
    public static IReadOnlyList<string> All
    {
        get
        {
            lock (SyncRoot)
            {
                return Registry.Keys.ToList();
            }
        }
    }

    /// <summary>标签是否已注册。</summary>
    public static bool IsRegistered(string tag)
    {
        if (string.IsNullOrEmpty(tag))
        {
            return false;
        }

        lock (SyncRoot)
        {
            return Registry.ContainsKey(tag);
        }
    }

    /// <summary>查询标签所属分组；未注册时返回 <c>null</c>。</summary>
    public static AffixTagGroup? GroupOf(string tag)
    {
        if (string.IsNullOrEmpty(tag))
        {
            return null;
        }

        lock (SyncRoot)
        {
            return Registry.TryGetValue(tag, out AffixTagGroup group) ? group : null;
        }
    }

    /// <summary>列出某个分组下的全部标签。</summary>
    public static IReadOnlyList<string> InGroup(AffixTagGroup group)
    {
        lock (SyncRoot)
        {
            return Registry.Where(kv => kv.Value == group).Select(kv => kv.Key).ToList();
        }
    }

    /// <summary>
    /// 注册新标签（已注册且分组一致时静默跳过；分组冲突时抛异常）。
    /// 导入新类型的装备位置或新来源标签时先调用此方法。
    /// </summary>
    public static void Register(AffixTagGroup group, params string[] tags)
    {
        if (tags is null || tags.Length == 0)
        {
            throw new ArgumentException("至少提供一个标签。", nameof(tags));
        }

        lock (SyncRoot)
        {
            foreach (string tag in tags)
            {
                if (string.IsNullOrWhiteSpace(tag))
                {
                    throw new ArgumentException("标签不能为空。", nameof(tags));
                }

                if (Registry.TryGetValue(tag, out AffixTagGroup existing))
                {
                    if (existing != group)
                    {
                        throw new InvalidOperationException($"标签「{tag}」已注册在分组 {existing}，不能重复注册到 {group}。");
                    }

                    continue;
                }

                Registry.Add(tag, group);
            }
        }
    }

    /// <summary>
    /// 标签匹配（<see cref="AffixDefinition.IsEligibleFor"/> 与追忆词条共用的规则实现）：
    /// 按分组逐组判断，只有词条与容器在同一分组都声明了标签、且两组标签没有交集时才判定不匹配；
    /// 任一方在该分组未声明标签时不构成限制。容器标签必须全部已注册，否则抛 <see cref="ArgumentException"/>。
    /// </summary>
    public static bool Matches(IReadOnlyList<string> affixTags, IReadOnlyCollection<string> containerTags)
    {
        ArgumentNullException.ThrowIfNull(affixTags);
        ArgumentNullException.ThrowIfNull(containerTags);

        foreach (string containerTag in containerTags)
        {
            if (GroupOf(containerTag) is null)
            {
                throw new ArgumentException($"容器使用了未注册的标签「{containerTag}」。", nameof(containerTags));
            }
        }

        foreach (AffixTagGroup group in Enum.GetValues<AffixTagGroup>())
        {
            List<string> affixTagsInGroup = affixTags.Where(t => GroupOf(t) == group).ToList();
            if (affixTagsInGroup.Count == 0)
            {
                continue; // 词条未在该分组声明标签 → 该分组不构成限制
            }

            List<string> containerTagsInGroup = containerTags.Where(t => GroupOf(t) == group).ToList();
            if (containerTagsInGroup.Count == 0)
            {
                continue; // 容器未在该分组声明标签 → 该分组不构成限制
            }

            if (!affixTagsInGroup.Any(t => containerTagsInGroup.Contains(t, StringComparer.Ordinal)))
            {
                return false;
            }
        }

        return true;
    }
}
