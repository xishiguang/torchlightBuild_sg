using System.Collections.ObjectModel;

namespace TorchlightBuild.Core.Affix;

/// <summary>
/// 词条定义（词条库中的一条记录）：描述一种词条的名称、归属属性、普通 / 额外类型、
/// 所属标签，以及 t0+ / t0 / t1 / t2 / t3 五个 t 阶各自的数值波动区间。
/// <para>
/// 构造时即完成校验：t 阶必须齐全、标签必须已注册、额外词条必须是百分比类型。
/// </para>
/// </summary>
public sealed class AffixDefinition
{
    private readonly Dictionary<AffixTier, AffixRange> _tierRanges;

    /// <param name="id">全局唯一 id，例如 <c>equip.strength</c>。导入时以此去重。</param>
    /// <param name="name">显示名，例如“力量”。</param>
    /// <param name="stat">归属的属性键（见 <see cref="StatKeys"/>），是“同名”的判定依据。</param>
    /// <param name="kind">普通词条（同名相加）或额外词条（相乘）。</param>
    /// <param name="valueType">数值表达方式：固定值或百分比（百分点）。</param>
    /// <param name="tags">所属标签，至少一个，可多个（来自 <see cref="AffixTags"/>）。</param>
    /// <param name="tierRanges">5 个 t 阶各自的取值区间，必须同时包含 t0+、t0、t1、t2、t3。</param>
    public AffixDefinition(
        string id,
        string name,
        string stat,
        AffixKind kind,
        AffixValueType valueType,
        IEnumerable<string> tags,
        IReadOnlyDictionary<AffixTier, AffixRange> tierRanges)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("词条 id 不能为空。", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException($"词条 {id} 的名称不能为空。", nameof(name));
        }

        if (string.IsNullOrWhiteSpace(stat))
        {
            throw new ArgumentException($"词条 {id} 的归属属性键（stat）不能为空。", nameof(stat));
        }

        if (kind == AffixKind.Extra && valueType != AffixValueType.Percent)
        {
            throw new ArgumentException(
                $"词条 {id}：额外词条必须以百分比（{nameof(AffixValueType.Percent)}）表示，才能按 (1 + 数值%) 相乘。",
                nameof(valueType));
        }

        ArgumentNullException.ThrowIfNull(tags);
        List<string> tagList = tags.Distinct(StringComparer.Ordinal).ToList();
        if (tagList.Count == 0)
        {
            throw new ArgumentException($"词条 {id} 至少需要一个标签。", nameof(tags));
        }

        foreach (string tag in tagList)
        {
            if (!AffixTags.IsRegistered(tag))
            {
                throw new ArgumentException(
                    $"词条 {id} 使用了未注册的标签「{tag}」，请先通过 AffixTags.Register 注册所属分组。",
                    nameof(tags));
            }
        }

        ArgumentNullException.ThrowIfNull(tierRanges);
        List<AffixTier> missing = AffixTiers.All.Where(t => !tierRanges.ContainsKey(t)).ToList();
        if (missing.Count > 0)
        {
            throw new ArgumentException(
                $"词条 {id} 缺少 t 阶：{string.Join("、", missing.Select(t => t.DisplayName()))}；" +
                "每个词条必须为 t0+、t0、t1、t2、t3 五档都提供数值区间。",
                nameof(tierRanges));
        }

        if (tierRanges.Count != AffixTiers.All.Count)
        {
            throw new ArgumentException(
                $"词条 {id} 的 t 阶数量应为 {AffixTiers.All.Count}，只能包含 t0+、t0、t1、t2、t3。",
                nameof(tierRanges));
        }

        Id = id;
        Name = name;
        Stat = stat;
        Kind = kind;
        ValueType = valueType;
        Tags = new ReadOnlyCollection<string>(tagList);
        _tierRanges = tierRanges.ToDictionary(kv => kv.Key, kv => kv.Value);
        TierRanges = new ReadOnlyDictionary<AffixTier, AffixRange>(_tierRanges);
    }

    /// <summary>全局唯一 id。</summary>
    public string Id { get; }

    /// <summary>显示名。</summary>
    public string Name { get; }

    /// <summary>归属的属性键（“同名”的判定依据）。</summary>
    public string Stat { get; }

    /// <summary>普通词条（同名相加）或额外词条（相乘）。</summary>
    public AffixKind Kind { get; }

    /// <summary>数值表达方式。</summary>
    public AffixValueType ValueType { get; }

    /// <summary>所属标签（只读）。</summary>
    public IReadOnlyList<string> Tags { get; }

    /// <summary>5 个 t 阶的取值区间（只读）。</summary>
    public IReadOnlyDictionary<AffixTier, AffixRange> TierRanges { get; }

    /// <summary>取某个 t 阶的取值区间。</summary>
    public AffixRange RangeOf(AffixTier tier)
    {
        if (_tierRanges.TryGetValue(tier, out AffixRange range))
        {
            return range;
        }

        throw new ArgumentOutOfRangeException(nameof(tier), tier, $"词条 {Id} 未定义该 t 阶。");
    }

    /// <summary>按随机数在指定 t 阶的区间内掷出一个数值。</summary>
    public double RollValue(AffixTier tier, Random random) => RangeOf(tier).Roll(random);

    /// <summary>按比例 [0, 1] 在指定 t 阶的区间内取一个数值（0 = 下限，1 = 上限）。</summary>
    public double RollValueAt(AffixTier tier, double ratio) => RangeOf(tier).RollAt(ratio);

    /// <summary>在指定 t 阶随机掷出一个词条实例（数值落在该阶区间内）。</summary>
    public RolledAffix Roll(AffixTier tier, Random random) => new(this, tier, RollValue(tier, random));

    /// <summary>按比例在指定 t 阶确定一个词条实例（便于测试与“品质滑条”）。</summary>
    public RolledAffix RollAt(AffixTier tier, double ratio) => new(this, tier, RollValueAt(tier, ratio));

    /// <summary>
    /// 判断该词条能否放入带有 <paramref name="containerTags"/> 标签的容器（物品 / 槽位 / 追忆等）。
    /// <para>
    /// 规则（按标签分组逐组判断）：对每个分组（来源分组、装备位置分组），
    /// 若词条在该分组声明了标签且容器在该分组也声明了标签，则两组标签必须有交集；
    /// 任一方在该分组没有声明标签时，该分组不构成限制。
    /// </para>
    /// <para>
    /// 示例：容器“法杖”的标签为 {装备, 法杖}。词条 {装备}（通用装备词条，未声明位置）可放入；
    /// 词条 {装备, 法杖} 可放入；词条 {装备, 匕首}（位置不匹配）不可放入；
    /// 词条 {追忆}（来源不匹配）不可放入。
    /// </para>
    /// </summary>
    public bool IsEligibleFor(IReadOnlyCollection<string> containerTags)
    {
        ArgumentNullException.ThrowIfNull(containerTags);

        foreach (string containerTag in containerTags)
        {
            if (AffixTags.GroupOf(containerTag) is null)
            {
                throw new ArgumentException($"容器使用了未注册的标签「{containerTag}」。", nameof(containerTags));
            }
        }

        foreach (AffixTagGroup group in Enum.GetValues<AffixTagGroup>())
        {
            List<string> affixTagsInGroup = Tags.Where(t => AffixTags.GroupOf(t) == group).ToList();
            List<string> containerTagsInGroup = containerTags.Where(t => AffixTags.GroupOf(t) == group).ToList();

            if (affixTagsInGroup.Count == 0 || containerTagsInGroup.Count == 0)
            {
                continue; // 任一方未在该分组声明标签 → 该分组不构成限制
            }

            if (!affixTagsInGroup.Any(t => containerTagsInGroup.Contains(t, StringComparer.Ordinal)))
            {
                return false;
            }
        }

        return true;
    }

    public override string ToString() => $"{Name}（{Id}）";
}
