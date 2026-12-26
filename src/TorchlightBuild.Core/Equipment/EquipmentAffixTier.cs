using System.Collections.ObjectModel;

namespace TorchlightBuild.Core.Equipment;

/// <summary>
/// 装备词缀的一个 T 阶（tlidb 打造页的一行）：T 阶标签（前缀 / 后缀为 <c>0+</c>、<c>0</c> ~ <c>7</c>；
/// 基础词缀 / 侵蚀基底为 <c>0</c> ~ <c>2</c>）、tlidb 词条编号（modifierId）、展示文本、数值项与 Lv / Wt。
/// 基础词缀与侵蚀基底没有 Lv / Wt 记录（<see cref="Level"/> = <see cref="Weight"/> = 0）。
/// </summary>
public sealed class EquipmentAffixTier
{
    public EquipmentAffixTier(
        string tier,
        string modifierId,
        string text,
        IReadOnlyList<EquipmentAffixRange>? ranges = null,
        int level = 0,
        int weight = 0)
    {
        if (string.IsNullOrWhiteSpace(tier))
        {
            throw new ArgumentException("T 阶标签不能为空。", nameof(tier));
        }

        if (string.IsNullOrWhiteSpace(modifierId))
        {
            throw new ArgumentException($"T{tier} 缺少 modifierId。", nameof(modifierId));
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException($"T{tier}（{modifierId}）的文本不能为空。", nameof(text));
        }

        if (level < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(level), level, "需求等级（Lv）不能为负。");
        }

        if (weight < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(weight), weight, "权重（Wt）不能为负。");
        }

        ranges ??= Array.Empty<EquipmentAffixRange>();
        if (ranges.Any(r => r is null))
        {
            throw new ArgumentException($"T{tier}（{modifierId}）的数值项不能包含 null。", nameof(ranges));
        }

        Tier = tier.Trim();
        ModifierId = modifierId;
        Text = text;
        Lines = new ReadOnlyCollection<string>(
            text.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0).ToList());
        Ranges = new ReadOnlyCollection<EquipmentAffixRange>(ranges.ToList());
        Level = level;
        Weight = weight;
    }

    /// <summary>tlidb T 阶标签：<c>0+</c> / <c>0</c> ~ <c>7</c>（基础词缀为 <c>0</c> ~ <c>2</c>），由好到差。</summary>
    public string Tier { get; }

    /// <summary>档位徽标：T + <see cref="Tier"/>，如 <c>T0+</c> / <c>T1</c> / <c>T7</c>。</summary>
    public string TierLabel => "T" + Tier;

    /// <summary>tlidb 原始词条编号（<c>data-modifier-id</c>），全库唯一。</summary>
    public string ModifierId { get; }

    /// <summary>展示文本；多行词条用换行符 <c>\n</c> 连接（tlidb 的 <c>&lt;br/&gt;</c>）。</summary>
    public string Text { get; }

    /// <summary>按行拆分的展示文本（<see cref="Text"/> 以 <c>\n</c> 分行）。</summary>
    public IReadOnlyList<string> Lines { get; }

    /// <summary>文本里的全部数值项（按出现顺序）；纯文本词条为空。</summary>
    public IReadOnlyList<EquipmentAffixRange> Ranges { get; }

    /// <summary>需求等级（tlidb 的 Lv 列）；基础词缀 / 侵蚀基底没有该列，为 0。</summary>
    public int Level { get; }

    /// <summary>权重（tlidb 的 Wt 列）；基础词缀 / 侵蚀基底没有该列，为 0。</summary>
    public int Weight { get; }

    /// <summary>是否带数值（至少有一个 text-mod 数值项）。</summary>
    public bool HasNumeric => Ranges.Count > 0;

    /// <summary>是否含波动区间（任一数值项下限 ≠ 上限）。</summary>
    public bool HasRange => Ranges.Any(r => r.HasRange);

    public override string ToString() => $"{TierLabel} {Text.Replace('\n', ' ')}";
}
