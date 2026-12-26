using System.Collections.ObjectModel;

namespace TorchlightBuild.Core.Equipment;

/// <summary>
/// 一件基础装备：一个装备类型（如 爪 / 力量头部）+ 它的全部基础词条（tlidb Craft 页 类型 = 基础词缀）。
/// 装备库中的 38 件基础装备覆盖 单手 / 双手 / 头部 / 胸甲 / 手套 / 鞋子 / 盾牌 / 项链 / 戒指 / 灵戒 / 腰带 11 个分类。
/// </summary>
public sealed class EquipmentDefinition
{
    public EquipmentDefinition(
        string id,
        string name,
        string englishName,
        EquipmentCategory category,
        IReadOnlyList<EquipmentBaseAffix> baseAffixes)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("装备 id 不能为空。", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException($"装备 {id} 的名称不能为空。", nameof(name));
        }

        ArgumentNullException.ThrowIfNull(baseAffixes);
        if (baseAffixes.Count == 0)
        {
            throw new ArgumentException($"装备 {name} 至少需要一条基础词条。", nameof(baseAffixes));
        }

        if (baseAffixes.Any(a => a is null))
        {
            throw new ArgumentException($"装备 {name} 的基础词条不能包含 null。", nameof(baseAffixes));
        }

        Id = id;
        Name = name;
        EnglishName = englishName ?? string.Empty;
        Category = category;
        BaseAffixes = new ReadOnlyCollection<EquipmentBaseAffix>(baseAffixes.ToList());
    }

    /// <summary>装备类型 id（tlidb 英文名的小写连字符形式），例如 <c>claw</c>、<c>str-helmet</c>。</summary>
    public string Id { get; }

    /// <summary>中文名，例如「爪」「力量头部」。</summary>
    public string Name { get; }

    /// <summary>英文名（tlidb 英文站 Craft 页对照），例如 <c>Claw</c>、<c>STR Helmet</c>。</summary>
    public string EnglishName { get; }

    /// <summary>所属装备分类。</summary>
    public EquipmentCategory Category { get; }

    /// <summary>分类显示名（中文），例如「单手」。</summary>
    public string CategoryName => Category.DisplayName();

    /// <summary>全部基础词条（保持 tlidb Craft 页顺序）。</summary>
    public IReadOnlyList<EquipmentBaseAffix> BaseAffixes { get; }

    /// <summary>基础词条数量。</summary>
    public int BaseAffixCount => BaseAffixes.Count;

    /// <summary>按 tlidb modifierId 查找本装备的一条基础词条；找不到返回 <c>null</c>。</summary>
    public EquipmentBaseAffix? FindBaseAffix(string modifierId)
        => string.IsNullOrEmpty(modifierId)
            ? null
            : BaseAffixes.FirstOrDefault(a => string.Equals(a.ModifierId, modifierId, StringComparison.Ordinal));

    public override string ToString() => $"{Name}（{Id}）";
}
