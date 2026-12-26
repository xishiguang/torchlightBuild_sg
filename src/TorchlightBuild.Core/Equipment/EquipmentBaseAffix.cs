using System.Collections.ObjectModel;

namespace TorchlightBuild.Core.Equipment;

/// <summary>
/// 一条基础词条：tlidb Craft 页「词缀」主表中类型 = 基础词缀的一行，属于某件基础装备（装备类型）。
/// <para>
/// 与通用词条库 <see cref="Affix.AffixDefinition"/>（5 个 t 阶）不同，基础词条按 tlidb 原始档位保存：
/// <see cref="Tier"/> 为 tlidb 的 tier0 / tier1 / tier2（显示为 T0 / T1 / T2），每条词条只出现一次、没有多档区间。
/// </para>
/// </summary>
public sealed class EquipmentBaseAffix
{
    public EquipmentBaseAffix(
        string id,
        string modifierId,
        int tier,
        string text,
        IReadOnlyList<EquipmentAffixRange>? ranges = null)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("基础词条 id 不能为空。", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(modifierId))
        {
            throw new ArgumentException($"基础词条 {id} 缺少 tlidb modifierId。", nameof(modifierId));
        }

        if (tier is < 0 or > 2)
        {
            throw new ArgumentOutOfRangeException(nameof(tier), tier, $"基础词条 {id} 的档位只能是 0 / 1 / 2（T0 / T1 / T2）。");
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException($"基础词条 {id} 的文本不能为空。", nameof(text));
        }

        ranges ??= Array.Empty<EquipmentAffixRange>();
        if (ranges.Any(r => r is null))
        {
            throw new ArgumentException($"基础词条 {id} 的数值项不能包含 null。", nameof(ranges));
        }

        Id = id;
        ModifierId = modifierId;
        Tier = tier;
        Text = text;
        Lines = new ReadOnlyCollection<string>(text.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0).ToList());
        Ranges = new ReadOnlyCollection<EquipmentAffixRange>(ranges.ToList());
    }

    /// <summary>全局唯一 id，例如 <c>equipment.claw.base.1500100</c>。</summary>
    public string Id { get; }

    /// <summary>tlidb 原始词条编号（<c>data-modifier-id</c>），例如 <c>1500100</c>。</summary>
    public string ModifierId { get; }

    /// <summary>tlidb 原始档位：0 / 1 / 2（显示为 T0 / T1 / T2）。</summary>
    public int Tier { get; }

    /// <summary>档位徽标：T0 / T1 / T2。</summary>
    public string TierLabel => $"T{Tier}";

    /// <summary>展示文本；多行词条用换行符 <c>\n</c> 连接（例如「暴击幸运\n(-50--40)% 暴击值」）。</summary>
    public string Text { get; }

    /// <summary>按行拆分的展示文本（<see cref="Text"/> 以 <c>\n</c> 分行）。</summary>
    public IReadOnlyList<string> Lines { get; }

    /// <summary>文本里的全部数值项（按出现顺序）；纯文本词条（如「免疫冰结」）为空。</summary>
    public IReadOnlyList<EquipmentAffixRange> Ranges { get; }

    /// <summary>是否带数值（至少有一个 text-mod 数值项）。</summary>
    public bool HasNumeric => Ranges.Count > 0;

    /// <summary>是否含波动区间（任一数值项下限 ≠ 上限）。</summary>
    public bool HasRange => Ranges.Any(r => r.HasRange);

    public override string ToString() => $"{TierLabel} {Text.Replace('\n', ' ')}";
}
