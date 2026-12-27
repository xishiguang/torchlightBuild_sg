using System.Collections.ObjectModel;

namespace TorchlightBuild.Core.Equipment;

/// <summary>
/// 传奇装备的一条固定词缀：同一词缀的 T1（普通档）与 T0（侵蚀档）两套文本。
/// 与打造词缀不同，它不属于任何词缀库，不能被随机打造或替换；只随传奇装备固定出现，
/// 或作为渴瘾装备缝合所选传奇装备的词缀来源。
/// </summary>
public sealed class LegendaryAffixDefinition
{
    public LegendaryAffixDefinition(
        string id,
        string itemId,
        LegendaryAffixTier t1,
        LegendaryAffixTier t0)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("传奇装备词缀 id 不能为空。", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(itemId))
        {
            throw new ArgumentException($"传奇装备词缀 {id} 缺少所属装备 id。", nameof(itemId));
        }

        ArgumentNullException.ThrowIfNull(t1);
        ArgumentNullException.ThrowIfNull(t0);
        if (!string.Equals(t1.Tier, LegendaryAffixTier.NormalTier, StringComparison.Ordinal))
        {
            throw new ArgumentException($"传奇装备词缀 {id} 的普通档档位必须是 {LegendaryAffixTier.NormalTier}。", nameof(t1));
        }

        if (!string.Equals(t0.Tier, LegendaryAffixTier.CorrodedTier, StringComparison.Ordinal))
        {
            throw new ArgumentException($"传奇装备词缀 {id} 的侵蚀档档位必须是 {LegendaryAffixTier.CorrodedTier}。", nameof(t0));
        }

        Id = id;
        ItemId = itemId;
        T1 = t1;
        T0 = t0;
        Tiers = new ReadOnlyCollection<LegendaryAffixTier>(new[] { t1, t0 });
    }

    /// <summary>全局唯一 id：<c>legendary.{装备id}.{T1 modifierId}</c>。</summary>
    public string Id { get; }

    /// <summary>所属传奇装备 id（如 <c>eternal-moon</c>）。</summary>
    public string ItemId { get; }

    /// <summary>T1 普通档文本。</summary>
    public LegendaryAffixTier T1 { get; }

    /// <summary>T0 侵蚀档文本。</summary>
    public LegendaryAffixTier T0 { get; }

    /// <summary>两档词条（T1 → T0）。</summary>
    public IReadOnlyList<LegendaryAffixTier> Tiers { get; }

    /// <summary>默认展示文本（T1 普通档）。</summary>
    public string Text => T1.Text;

    /// <summary>默认文本模板（T1 普通档）。</summary>
    public string Template => T1.Template;

    /// <summary>按档位码 / 徽标查找（<c>1</c>、<c>T1</c>、<c>0</c>、<c>T0</c>）；找不到返回 <c>null</c>。</summary>
    public LegendaryAffixTier? FindTier(string? tier)
    {
        if (string.IsNullOrWhiteSpace(tier))
        {
            return null;
        }

        return tier.Trim().ToUpperInvariant() switch
        {
            "1" or "T1" => T1,
            "0" or "T0" => T0,
            _ => null,
        };
    }

    public override string ToString() => $"{ItemId} T1/T0（{T1.ModifierId}）";
}
