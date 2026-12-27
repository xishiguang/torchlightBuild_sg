using System.Collections.ObjectModel;
using TorchlightBuild.Core.Affix;

namespace TorchlightBuild.Core.Equipment;

/// <summary>高塔序列的等阶：中阶序列（基础研发 · 3 枚芯片）/ 高阶序列（深度研发 · 4 枚芯片）。</summary>
public enum TowerSequenceKind
{
    /// <summary>中阶序列：基础研发（选择 3 枚芯片）可获得。</summary>
    Mid,

    /// <summary>高阶序列：只在深度研发（选择 4 枚芯片）中出现。</summary>
    High,
}

/// <summary><see cref="TowerSequenceKind"/> 的展示顺序、显示名、序列 id 前缀与芯片数量。</summary>
public static class TowerSequenceKinds
{
    /// <summary>两个等阶，顺序：中阶序列 → 高阶序列。</summary>
    public static IReadOnlyList<TowerSequenceKind> All { get; } = new[]
    {
        TowerSequenceKind.Mid,
        TowerSequenceKind.High,
    };

    /// <summary>等阶显示名（中文），也是 tower_sequence_affixes.json 中 <c>kind</c> 字段的取值。</summary>
    public static string DisplayName(this TowerSequenceKind kind) => kind switch
    {
        TowerSequenceKind.Mid => "中阶序列",
        TowerSequenceKind.High => "高阶序列",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "未知的高塔序列等阶。"),
    };

    /// <summary>序列 id 前缀（mid / high），如 <c>mid-1-2-6</c>、<c>high-1-1-1-5</c>。</summary>
    public static string Slug(this TowerSequenceKind kind) => kind switch
    {
        TowerSequenceKind.Mid => "mid",
        TowerSequenceKind.High => "high",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "未知的高塔序列等阶。"),
    };

    /// <summary>该等阶的芯片数量：中阶序列 3 枚、高阶序列 4 枚。</summary>
    public static int ChipCount(this TowerSequenceKind kind) => kind switch
    {
        TowerSequenceKind.Mid => 3,
        TowerSequenceKind.High => 4,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "未知的高塔序列等阶。"),
    };

    /// <summary>按显示名（中文）解析等阶；无法识别返回 <c>false</c>。</summary>
    public static bool TryParse(string? displayName, out TowerSequenceKind kind)
    {
        if (!string.IsNullOrWhiteSpace(displayName))
        {
            string trimmed = displayName.Trim();
            foreach (TowerSequenceKind candidate in All)
            {
                if (string.Equals(candidate.DisplayName(), trimmed, StringComparison.Ordinal))
                {
                    kind = candidate;
                    return true;
                }
            }
        }

        kind = default;
        return false;
    }
}

/// <summary>
/// 一条高塔序列词缀：某个序列（芯片颜色组合）在某一组武器类型上的效果（tlidb 高塔序列表格的一行）。
/// <para>
/// 序列由芯片颜色组合决定（顺序不限）：中阶序列 3 枚芯片（基础研发）、高阶序列 4 枚芯片（深度研发）；
/// 同一序列在不同武器类型上效果不同，因此一个序列对应多条词缀（按适用武器类型区分）。
/// </para>
/// </summary>
public sealed class TowerSequenceAffixDefinition
{
    public TowerSequenceAffixDefinition(
        string id,
        string modifierId,
        TowerSequenceKind kind,
        IReadOnlyList<int> chips,
        string sequenceId,
        string sequenceName,
        string template,
        string text,
        IReadOnlyList<string> sources)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("高塔序列词缀 id 不能为空。", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(modifierId))
        {
            throw new ArgumentException($"高塔序列词缀 {id} 缺少 modifierId。", nameof(modifierId));
        }

        ArgumentNullException.ThrowIfNull(chips);
        if (chips.Count != kind.ChipCount())
        {
            throw new ArgumentException($"高塔序列词缀 {id}：{kind.DisplayName()}应有 {kind.ChipCount()} 枚芯片，实际 {chips.Count} 枚。", nameof(chips));
        }

        if (chips.Any(c => c < 1))
        {
            throw new ArgumentException($"高塔序列词缀 {id} 的芯片颜色必须是正整数。", nameof(chips));
        }

        if (string.IsNullOrWhiteSpace(sequenceId))
        {
            throw new ArgumentException($"高塔序列词缀 {id} 缺少序列 id。", nameof(sequenceId));
        }

        if (string.IsNullOrWhiteSpace(sequenceName))
        {
            throw new ArgumentException($"高塔序列词缀 {id} 缺少序列名称。", nameof(sequenceName));
        }

        if (string.IsNullOrWhiteSpace(template))
        {
            throw new ArgumentException($"高塔序列词缀 {id} 的文本模板（template）不能为空。", nameof(template));
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException($"高塔序列词缀 {id} 的效果文本不能为空。", nameof(text));
        }

        ArgumentNullException.ThrowIfNull(sources);
        if (sources.Count == 0)
        {
            throw new ArgumentException($"高塔序列词缀 {id} 至少需要一个适用武器类型（sources）。", nameof(sources));
        }

        if (sources.Any(s => string.IsNullOrWhiteSpace(s)))
        {
            throw new ArgumentException($"高塔序列词缀 {id} 的适用武器类型不能为空。", nameof(sources));
        }

        Id = id;
        ModifierId = modifierId;
        Kind = kind;
        Chips = new ReadOnlyCollection<int>(chips.ToList());
        SequenceId = sequenceId;
        SequenceName = sequenceName;
        Template = template;
        Text = text;
        Lines = new ReadOnlyCollection<string>(
            text.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0).ToList());
        Sources = new ReadOnlyCollection<string>(sources.Distinct(StringComparer.Ordinal).ToList());
    }

    /// <summary>全局唯一 id：<c>tower-sequence.{序列id}.{modifierId}</c>（如 <c>tower-sequence.mid-1-2-6.160401001</c>）。</summary>
    public string Id { get; }

    /// <summary>tlidb 原始词条编号（<c>data-modifier-id</c>），全库唯一。</summary>
    public string ModifierId { get; }

    /// <summary>序列等阶（中阶序列 / 高阶序列）。</summary>
    public TowerSequenceKind Kind { get; }

    /// <summary>等阶显示名（中文）。</summary>
    public string KindName => Kind.DisplayName();

    /// <summary>芯片颜色组合（升序，如 <c>[1, 2, 6]</c>；中阶 3 枚、高阶 4 枚，顺序不限）。</summary>
    public IReadOnlyList<int> Chips { get; }

    /// <summary>芯片颜色文本，如 <c>1|2|6</c>。</summary>
    public string ChipText => string.Join("|", Chips);

    /// <summary>所属序列 id（如 <c>mid-1-2-6</c>、<c>high-1-1-1-5</c>）。</summary>
    public string SequenceId { get; }

    /// <summary>所属序列名称（tlidb「类型」列文本，如「中阶序列 1|2|6」「高阶序列 1|1|1|5」）。</summary>
    public string SequenceName { get; }

    /// <summary>文本模板：把效果文本里的数值项替换为 <c>#</c>（百分比保留 <c>%</c>），多行用 <c> / </c> 连接，如 <c>额外 #% 主手武器伤害</c>。</summary>
    public string Template { get; }

    /// <summary>效果文本（纯文本，多行用 <c>\n</c> 连接，如「核心技能被 25 级的碾压辅助\n额外 +25% 近战伤害」）。</summary>
    public string Text { get; }

    /// <summary>按行拆分的效果文本。</summary>
    public IReadOnlyList<string> Lines { get; }

    /// <summary>适用武器类型（装备类型名，如「爪」「力量盾牌」，保持 tlidb 页面顺序）。</summary>
    public IReadOnlyList<string> Sources { get; }

    /// <summary>适用武器类型拼接文本（<c> / </c> 分隔），用于来源列展示与搜索。</summary>
    public string SourceText => string.Join(" / ", Sources);

    /// <summary>适用武器类型数量。</summary>
    public int WeaponCount => Sources.Count;

    /// <summary>是否带「额外」词条写法（文本含「额外 +N」「额外 N%」等，见 <see cref="AffixTextRules.HasExtraWording"/>）。</summary>
    public bool IsExtra => AffixTextRules.HasExtraWording(Text);

    /// <summary>该词缀是否适用于指定武器类型（装备类型名，如「法杖」）。</summary>
    public bool AppliesTo(string weaponType)
        => !string.IsNullOrEmpty(weaponType) && Sources.Contains(weaponType, StringComparer.Ordinal);

    public override string ToString() => $"{SequenceName} · {Template}";
}

/// <summary>
/// 一个高塔序列：一组芯片颜色（顺序不限）以及该序列在各武器类型上的词缀（至少 1 条）。
/// </summary>
public sealed class TowerSequenceDefinition
{
    public TowerSequenceDefinition(
        string id,
        string name,
        TowerSequenceKind kind,
        IReadOnlyList<int> chips,
        IReadOnlyList<TowerSequenceAffixDefinition> affixes)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("高塔序列 id 不能为空。", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException($"高塔序列 {id} 缺少名称。", nameof(name));
        }

        ArgumentNullException.ThrowIfNull(chips);
        if (chips.Count != kind.ChipCount())
        {
            throw new ArgumentException($"高塔序列 {id}：{kind.DisplayName()}应有 {kind.ChipCount()} 枚芯片，实际 {chips.Count} 枚。", nameof(chips));
        }

        ArgumentNullException.ThrowIfNull(affixes);
        if (affixes.Count == 0)
        {
            throw new ArgumentException($"高塔序列 {name} 至少需要一条词缀。", nameof(affixes));
        }

        if (affixes.Any(a => a is null))
        {
            throw new ArgumentException($"高塔序列 {name} 的词缀不能包含 null。", nameof(affixes));
        }

        foreach (TowerSequenceAffixDefinition affix in affixes)
        {
            if (affix.Kind != kind)
            {
                throw new ArgumentException($"词缀 {affix.Id} 的等阶是{affix.KindName}，不能放入{kind.DisplayName()} {name}。", nameof(affixes));
            }

            if (!string.Equals(affix.SequenceId, id, StringComparison.Ordinal))
            {
                throw new ArgumentException($"词缀 {affix.Id} 属于序列 {affix.SequenceId}，不能放入序列 {id}。", nameof(affixes));
            }
        }

        Id = id;
        Name = name;
        Kind = kind;
        Chips = new ReadOnlyCollection<int>(chips.ToList());
        Affixes = new ReadOnlyCollection<TowerSequenceAffixDefinition>(affixes.ToList());
    }

    /// <summary>序列 id：<c>{mid|high}-{芯片颜色用 - 连接}</c>，如 <c>mid-1-2-6</c>、<c>high-1-1-1-5</c>。</summary>
    public string Id { get; }

    /// <summary>序列名称（tlidb「类型」列文本，如「中阶序列 1|2|6」）。</summary>
    public string Name { get; }

    /// <summary>序列等阶（中阶序列 / 高阶序列）。</summary>
    public TowerSequenceKind Kind { get; }

    /// <summary>等阶显示名（中文）。</summary>
    public string KindName => Kind.DisplayName();

    /// <summary>芯片颜色组合（升序，顺序不限）。</summary>
    public IReadOnlyList<int> Chips { get; }

    /// <summary>芯片颜色文本，如 <c>1|2|6</c>。</summary>
    public string ChipText => string.Join("|", Chips);

    /// <summary>该序列的全部词缀（按适用武器类型区分，保持 tlidb 页面顺序）。</summary>
    public IReadOnlyList<TowerSequenceAffixDefinition> Affixes { get; }

    /// <summary>该序列的词缀条数。</summary>
    public int AffixCount => Affixes.Count;

    public override string ToString() => Name;
}
