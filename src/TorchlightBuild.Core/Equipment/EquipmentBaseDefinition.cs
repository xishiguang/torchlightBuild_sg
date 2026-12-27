using System.Collections.ObjectModel;

namespace TorchlightBuild.Core.Equipment;

/// <summary>
/// 装备基底自带的一条固有词条（跟随具体基底，不可更换 / 清空），
/// 如武器的基础点伤、攻击速度、基础暴击值，防具的该装备护甲值 / 闪避值 / 护盾等。
/// </summary>
public sealed class EquipmentInherentAffix
{
    public EquipmentInherentAffix(
        string modifierId,
        string text,
        IReadOnlyList<EquipmentAffixRange>? ranges = null)
    {
        if (string.IsNullOrWhiteSpace(modifierId))
        {
            throw new ArgumentException("固有词条 modifierId 不能为空。", nameof(modifierId));
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException("固有词条文本不能为空。", nameof(text));
        }

        ranges ??= Array.Empty<EquipmentAffixRange>();
        ModifierId = modifierId;
        Text = text;
        Lines = new ReadOnlyCollection<string>(text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList());
        Ranges = new ReadOnlyCollection<EquipmentAffixRange>(ranges.ToList());
    }

    public string ModifierId { get; }

    public string Text { get; }

    public IReadOnlyList<string> Lines { get; }

    public IReadOnlyList<EquipmentAffixRange> Ranges { get; }

    public bool HasNumeric => Ranges.Count > 0;

    public override string ToString() => Text.Replace('\n', ' ');
}

/// <summary>
/// 一件具体的普通装备基底（tlidb 装备类型详情页首个同名页签中的条目），
/// 例如「猎龙者利爪」「寂夜破空之爪」（对应类型 <c>claw</c> / 爪 / 单手），而非泛化的装备类型名。
/// 装备的固有词条与需求等级由基底决定；前后缀与基础词条则使用该类型（<see cref="TypeId"/>）对应的词缀库。
/// </summary>
public sealed class EquipmentBaseDefinition
{
    public EquipmentBaseDefinition(
        string id,
        string name,
        string slug,
        string typeId,
        string typeName,
        EquipmentCategory category,
        int requiredLevel,
        string iconUrl,
        IReadOnlyList<EquipmentInherentAffix> inherentAffixes)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("基底 id 不能为空。", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException($"基底 {id} 的名称不能为空。", nameof(name));
        }

        if (string.IsNullOrWhiteSpace(typeId))
        {
            throw new ArgumentException($"基底 {name} 的装备类型 id 不能为空。", nameof(typeId));
        }

        if (requiredLevel < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(requiredLevel), requiredLevel, "基底需求等级不能为负数。");
        }

        ArgumentNullException.ThrowIfNull(inherentAffixes);
        if (inherentAffixes.Any(a => a is null))
        {
            throw new ArgumentException($"基底 {name} 的固有词条不能包含 null。", nameof(inherentAffixes));
        }

        Id = id;
        Name = name;
        Slug = slug ?? string.Empty;
        TypeId = typeId;
        TypeName = string.IsNullOrWhiteSpace(typeName) ? typeId : typeName;
        Category = category;
        RequiredLevel = requiredLevel;
        IconUrl = iconUrl ?? string.Empty;
        InherentAffixes = new ReadOnlyCollection<EquipmentInherentAffix>(inherentAffixes.ToList());
    }

    /// <summary>基底唯一 id（由英文名 slug 生成，冲突时附需求等级），例如 <c>silence-piercing-claw</c>。</summary>
    public string Id { get; }

    /// <summary>具体基底中文名，例如「寂夜破空之爪」「猎龙者利爪」。</summary>
    public string Name { get; }

    /// <summary>tlidb 详情页英文名 slug，例如 <c>Silence_Piercing_Claw</c>。</summary>
    public string Slug { get; }

    /// <summary>所属装备类型 id（对应 <see cref="EquipmentDefinition.Id"/>，如 <c>claw</c>、<c>str-helmet</c>），决定词缀池。</summary>
    public string TypeId { get; }

    /// <summary>所属装备类型中文名（如「爪」「力量头部」）。</summary>
    public string TypeName { get; }

    /// <summary>所属装备大类（11 类之一，如单手 / 头部）。</summary>
    public EquipmentCategory Category { get; }

    public string CategoryName => Category.DisplayName();

    /// <summary>tlidb 标注的需求等级（如 86）。</summary>
    public int RequiredLevel { get; }

    public string IconUrl { get; }

    /// <summary>本地图标文件名（Assets/Equipment/Bases 下的 PNG，保持源图 7:10 比例）。</summary>
    public string IconFileName => IconFileNaming.ToPngFileName(IconUrl);

    /// <summary>基底自带的固有词条（只读，跟随基底）。</summary>
    public IReadOnlyList<EquipmentInherentAffix> InherentAffixes { get; }

    public string RequiredLevelText => $"需求等级 {RequiredLevel}";

    /// <summary>固有词条简要拼接（用于卡片摘要展示）。</summary>
    public string InherentSummary => InherentAffixes.Count == 0
        ? "固有词条：无（tlidb 未列出）"
        : string.Join("；", InherentAffixes.Select(a => a.Text.Replace('\n', ' ')));

    public override string ToString() => $"{Name}（{TypeName} · Lv.{RequiredLevel}）";
}
