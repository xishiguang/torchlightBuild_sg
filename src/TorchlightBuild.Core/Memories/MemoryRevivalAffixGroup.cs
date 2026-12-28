namespace TorchlightBuild.Core.Memories;

/// <summary>
/// 追忆复苏词缀族：同一类词条的不同 T 阶合并为一个候选组（参考装备词缀 <c>EquipmentAffixDefinition</c> 的词缀族概念）。
/// <list type="bullet">
///   <item>「复苏词缀」在 tlidb 的 modifier-id 按十位递增、末位区分 T 阶（如 500100400/401/402 为同族 T1/T2/T3，
///   500101600/601 为本源槽位 T1/T2，与奋进 5001017xx、守己 5001018xx 区分），故按「类型 + 去掉末位的 id 前缀」归族；</item>
///   <item>「特殊随机词缀」每条只有 T0 一个档位，各自成组（<see cref="Name"/> 取 <c>[...]</c> 名称）。</item>
/// </list>
/// 组内档位按 <see cref="MemoryRevivalAffixDefinition.Tier"/> 升序排列（T0 最前、T1 → T3，即由好到差），第 0 档为默认档。
/// </summary>
public sealed class MemoryRevivalAffixGroup
{
    internal MemoryRevivalAffixGroup(string familyKey, IReadOnlyList<MemoryRevivalAffixDefinition> tiers)
    {
        if (tiers.Count == 0)
        {
            throw new ArgumentException("复苏词缀组至少需要一个档位。", nameof(tiers));
        }

        FamilyKey = familyKey;
        Tiers = tiers;
    }

    /// <summary>分组键（含类型前缀，如 <c>复苏词缀|50010040</c> 或 <c>特殊随机词缀|500200300</c>）。</summary>
    public string FamilyKey { get; }

    /// <summary>词缀类型：「复苏词缀」或「特殊随机词缀」。</summary>
    public string Type => Tiers[0].Type;

    /// <summary>展示名：特殊随机词缀取 <c>[...]</c> 名称；复苏词缀取最优档首行文本（卡内另以档位下拉展示完整文本）。</summary>
    public string Name => Tiers[0].Name;

    /// <summary>是否带「英雄特性限定」。</summary>
    public bool IsHeroSpecific => Tiers[0].IsHeroSpecific;

    /// <summary>英雄特性限定文本（如 <c>药香师·赛琪|甘草前调</c>）；无限制为空串。</summary>
    public string HeroLimitation => Tiers[0].HeroLimitation;

    /// <summary>组内全部 T 阶，按由好到差（T0 / T1 → T2 → T3）排列。</summary>
    public IReadOnlyList<MemoryRevivalAffixDefinition> Tiers { get; }

    /// <summary>T 阶数量（复苏词缀为 2 或 3；特殊随机词缀为 1）。</summary>
    public int TierCount => Tiers.Count;

    /// <summary>默认 / 最优档位（<see cref="Tiers"/> 第 0 项）。</summary>
    public MemoryRevivalAffixDefinition BestTier => Tiers[0];

    /// <summary>计算某条词缀所属的分组键：复苏词缀取类型 + id 去末位前缀；特殊随机词缀取类型 + 完整 id。</summary>
    public static string KeyFor(MemoryRevivalAffixDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        string familyId = definition.Type == "复苏词缀" && definition.Id.Length > 1
            ? definition.Id[..^1]
            : definition.Id;
        return definition.Type + "|" + familyId;
    }

    /// <summary>
    /// 把（已按英雄等条件筛选后的）词缀列表按同类词条分组成词缀族列表；组顺序保持各组首次出现的顺序，组内按 T 阶升序。
    /// </summary>
    public static IReadOnlyList<MemoryRevivalAffixGroup> BuildGroups(IEnumerable<MemoryRevivalAffixDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        return definitions
            .GroupBy(KeyFor, StringComparer.Ordinal)
            .Select(g => new MemoryRevivalAffixGroup(
                g.Key,
                g.OrderBy(t => t.Tier ?? int.MaxValue).ToList()))
            .ToList();
    }

    public override string ToString() => $"{Name}（{Type}，{TierCount} 档）";
}
