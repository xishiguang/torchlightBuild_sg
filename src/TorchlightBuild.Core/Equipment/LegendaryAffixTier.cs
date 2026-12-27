using System.Collections.ObjectModel;

namespace TorchlightBuild.Core.Equipment;

/// <summary>
/// 传奇装备的一条固定词缀在指定档位（T1 普通档 / T0 侵蚀档）下的文本、数值项与模板。
/// 与打造词缀的 <see cref="EquipmentAffixTier"/> 同构，但不属于打造词缀库，只用于传奇装备与渴瘾缝合作业。
/// </summary>
public sealed class LegendaryAffixTier
{
    /// <summary>普通档（未侵蚀）的档位码：T1。</summary>
    public const string NormalTier = "1";

    /// <summary>侵蚀档的档位码：T0。</summary>
    public const string CorrodedTier = "0";

    public LegendaryAffixTier(
        string tier,
        string modifierId,
        string text,
        IReadOnlyList<EquipmentAffixRange>? ranges = null,
        string? template = null)
    {
        if (string.IsNullOrWhiteSpace(tier))
        {
            throw new ArgumentException("传奇装备词缀档位不能为空。", nameof(tier));
        }

        string normalizedTier = tier.Trim();
        if (normalizedTier is not (NormalTier or CorrodedTier))
        {
            throw new ArgumentException($"传奇装备词缀档位只能是 {NormalTier}（T1）或 {CorrodedTier}（T0），实际「{tier}」。", nameof(tier));
        }

        if (string.IsNullOrWhiteSpace(modifierId))
        {
            throw new ArgumentException($"T{normalizedTier} 缺少 modifierId。", nameof(modifierId));
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException($"T{normalizedTier}（{modifierId}）的文本不能为空。", nameof(text));
        }

        ranges ??= Array.Empty<EquipmentAffixRange>();
        if (ranges.Any(r => r is null))
        {
            throw new ArgumentException($"T{normalizedTier}（{modifierId}）的数值项不能包含 null。", nameof(ranges));
        }

        Tier = normalizedTier;
        ModifierId = modifierId;
        Text = text;
        Lines = new ReadOnlyCollection<string>(
            text.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0).ToList());
        Template = string.IsNullOrWhiteSpace(template) ? text.Replace('\n', ' ') : template;
        Ranges = new ReadOnlyCollection<EquipmentAffixRange>(ranges.ToList());
    }

    /// <summary>档位码：<c>1</c>（T1 普通档）/ <c>0</c>（T0 侵蚀档）。</summary>
    public string Tier { get; }

    /// <summary>档位徽标：<c>T1</c> / <c>T0</c>。</summary>
    public string TierLabel => "T" + Tier;

    /// <summary>tlidb 原始词条编号（<c>data-modifier-id</c>）。</summary>
    public string ModifierId { get; }

    /// <summary>展示文本；多行词条用换行符 <c>\n</c> 连接。</summary>
    public string Text { get; }

    /// <summary>按行拆分的展示文本。</summary>
    public IReadOnlyList<string> Lines { get; }

    /// <summary>词缀文本模板：把数值替换为 <c>#</c>（百分比保留 <c>%</c>），多行用 <c> / </c> 连接。</summary>
    public string Template { get; }

    /// <summary>文本里的全部数值项（按出现顺序）；纯文本词条为空。</summary>
    public IReadOnlyList<EquipmentAffixRange> Ranges { get; }

    /// <summary>是否带数值。</summary>
    public bool HasNumeric => Ranges.Count > 0;

    /// <summary>是否含波动区间。</summary>
    public bool HasRange => Ranges.Any(r => r.HasRange);

    public override string ToString() => $"{TierLabel} {Text.Replace('\n', ' ')}";
}
