using System.Collections.ObjectModel;
using TorchlightBuild.Core.Affix;

namespace TorchlightBuild.Core.Memories;

/// <summary>
/// 追忆词缀定义（词缀库中的一条记录）：属于哪个追忆的哪个词条位、归属属性键、
/// 数值类型（固定值 / 百分比）以及全部档位（基础属性 3 档：至臻 / 卓越 / 稀有，固有 T1~T3、随机 T0~T3）。
/// <para>
/// 与 <see cref="AffixDefinition"/>（装备 / 天赋等 5 个 t 阶）不同，追忆词缀按 tlidb 原始档位保存，
/// 标签与过滤规则完全一致（见 <see cref="IsEligibleFor"/> 与 <see cref="AffixTags"/>）。
/// </para>
/// </summary>
public sealed class MemoryAffixDefinition
{
    public MemoryAffixDefinition(
        string id,
        string name,
        string stat,
        MemoryAffixSlot slot,
        AffixKind kind,
        AffixValueType valueType,
        IEnumerable<string> tags,
        IReadOnlyList<MemoryAffixTier> tiers,
        bool numeric = true)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("追忆词缀 id 不能为空。", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException($"追忆词缀 {id} 的名称不能为空。", nameof(name));
        }

        if (string.IsNullOrWhiteSpace(stat))
        {
            throw new ArgumentException($"追忆词缀 {id} 的属性键（stat）不能为空。", nameof(stat));
        }

        if (kind == AffixKind.Extra && valueType != AffixValueType.Percent)
        {
            throw new ArgumentException(
                $"追忆词缀 {id}：额外词条必须以百分比（{nameof(AffixValueType.Percent)}）表示。",
                nameof(valueType));
        }

        ArgumentNullException.ThrowIfNull(tags);
        List<string> tagList = tags.Distinct(StringComparer.Ordinal).ToList();
        if (tagList.Count == 0)
        {
            throw new ArgumentException($"追忆词缀 {id} 至少需要一个标签。", nameof(tags));
        }

        foreach (string tag in tagList)
        {
            if (!AffixTags.IsRegistered(tag))
            {
                throw new ArgumentException($"追忆词缀 {id} 使用了未注册的标签「{tag}」。", nameof(tags));
            }
        }

        ArgumentNullException.ThrowIfNull(tiers);
        if (tiers.Count == 0)
        {
            throw new ArgumentException($"追忆词缀 {id} 至少需要一个档位。", nameof(tiers));
        }

        if (tiers.Any(t => t is null))
        {
            throw new ArgumentException($"追忆词缀 {id} 的档位列表不能包含 null。", nameof(tiers));
        }

        Id = id;
        Name = name;
        Stat = stat;
        Slot = slot;
        Kind = kind;
        ValueType = valueType;
        Tags = new ReadOnlyCollection<string>(tagList);
        Tiers = tiers;
        Numeric = numeric && tiers.Any(t => t.HasNumeric);
    }

    /// <summary>全局唯一 id，例如 <c>memory.origin.base.strength</c>。</summary>
    public string Id { get; }

    /// <summary>显示名（去数值），例如「力量」「暴击伤害」。</summary>
    public string Name { get; }

    /// <summary>归属属性键（见 <see cref="StatKeys"/>），是“同名相加”的判定依据。</summary>
    public string Stat { get; }

    /// <summary>所属词条位（基础 / 固有 / 随机）。</summary>
    public MemoryAffixSlot Slot { get; }

    /// <summary>普通词条（同名相加）或额外词条（相乘）。追忆词缀目前全部为普通词条。</summary>
    public AffixKind Kind { get; }

    /// <summary>数值表达方式：固定值或百分比。</summary>
    public AffixValueType ValueType { get; }

    /// <summary>所属标签：{ 追忆, 追忆种类, 词条位 }。</summary>
    public IReadOnlyList<string> Tags { get; }

    /// <summary>全部档位，顺序由好到差（基础档：至臻 → 卓越 → 稀有；固有 T1→T3；随机 T0→T3）。</summary>
    public IReadOnlyList<MemoryAffixTier> Tiers { get; }

    /// <summary>是否带数值；纯文本词缀（免疫、连携说明等）为 false，不参与数值计算。</summary>
    public bool Numeric { get; }

    /// <summary>档位数量。</summary>
    public int TierCount => Tiers.Count;

    /// <summary>取指定档位（越界钳制到首尾）。</summary>
    public MemoryAffixTier TierAt(int tierIndex)
    {
        int index = Math.Clamp(tierIndex, 0, Tiers.Count - 1);
        return Tiers[index];
    }

    /// <summary>按档位与品质比例 [0, 1] 取数值（0 = 下限，1 = 上限；默认按上限满值）。</summary>
    public double ValueAt(int tierIndex, double ratio = 1.0) => TierAt(tierIndex).ValueAt(ratio);

    /// <summary>档位展示文本。</summary>
    public string TextAt(int tierIndex) => TierAt(tierIndex).Text;

    /// <summary>
    /// 基础词条（基础属性）在指定追忆稀有度下的档位下标：至臻 → 索引 0（最好档）、卓越 → 索引 1、稀有 → 索引 2（最差档）。
    /// </summary>
    public int TierIndexForRarity(MemoryRarity rarity) => MemoryRules.BaseTierIndexForRarity(rarity, Tiers.Count);

    /// <summary>基础词条在指定追忆稀有度下的数值（稀有 / 卓越 / 至臻 三档之一）。</summary>
    public double ValueForRarity(MemoryRarity rarity, double ratio = 1.0)
    {
        if (Slot != MemoryAffixSlot.Base)
        {
            throw new InvalidOperationException($"词缀 {Id} 不是基础词条，数值不随追忆稀有度变化。");
        }

        return ValueAt(TierIndexForRarity(rarity), ratio);
    }

    /// <summary>档位标签中的 T 阶数字（如「T2」→ 2、「0」→ 0）；非数字标签（基础属性的「至臻 / 卓越 / 稀有」）返回 null。</summary>
    public static int? TierNumber(MemoryAffixTier tier)
    {
        ArgumentNullException.ThrowIfNull(tier);
        string label = tier.Label.Trim();
        if (label.StartsWith("T", StringComparison.OrdinalIgnoreCase))
        {
            label = label[1..];
        }

        return int.TryParse(label, out int number) ? number : null;
    }

    /// <summary>
    /// 指定稀有度下该词缀允许的最小档位下标（下标越小档位越好）：
    /// 稀有最高 T2（下标跳到 T2）、卓越最高 T1、至臻最高 T0；档位标签非数字时返回 0（不限制）。
    /// </summary>
    public int FirstAllowedTierIndexForRarity(MemoryRarity rarity)
    {
        if (Slot == MemoryAffixSlot.Base)
        {
            return 0;
        }

        int bestAllowed = MemoryRules.BestAllowedTierNumber(rarity);
        for (int i = 0; i < Tiers.Count; i++)
        {
            if (TierNumber(Tiers[i]) is not { } number || number >= bestAllowed)
            {
                return i;
            }
        }

        return Tiers.Count - 1;
    }

    /// <summary>该稀有度下全部可选档位下标（由好到差）。</summary>
    public IReadOnlyList<int> AllowedTierIndicesForRarity(MemoryRarity rarity)
    {
        int first = FirstAllowedTierIndexForRarity(rarity);
        var indices = new List<int>(Tiers.Count - first);
        for (int i = first; i < Tiers.Count; i++)
        {
            indices.Add(i);
        }

        return indices;
    }

    /// <summary>把档位下标按稀有度上限钳制：低于允许的最佳档位（更好）时降到该稀有度允许的最佳档位，其余保持（越界钳到首尾）。</summary>
    public int ClampTierIndexForRarity(int tierIndex, MemoryRarity rarity)
    {
        int clamped = Math.Clamp(tierIndex, 0, Tiers.Count - 1);
        int first = FirstAllowedTierIndexForRarity(rarity);
        return clamped < first ? first : clamped;
    }

    /// <summary>该档位下标是否被指定稀有度允许。</summary>
    public bool IsTierIndexAllowedForRarity(int tierIndex, MemoryRarity rarity)
        => tierIndex >= FirstAllowedTierIndexForRarity(rarity) && tierIndex < Tiers.Count;

    /// <summary>
    /// 判断该词缀能否放入带有 <paramref name="containerTags"/> 标签的追忆词条位
    /// （追忆容器标签为 { 追忆, 本源的追忆, 基础词条 } 等）。规则见 <see cref="AffixTags.Matches"/>。
    /// </summary>
    public bool IsEligibleFor(IReadOnlyCollection<string> containerTags) => AffixTags.Matches(Tags, containerTags);

    public override string ToString() => $"{Name}（{Id}）";
}
