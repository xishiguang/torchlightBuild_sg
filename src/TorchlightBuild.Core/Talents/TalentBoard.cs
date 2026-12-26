namespace TorchlightBuild.Core.Talents;

/// <summary>天赋板选择规则（与 AGENTS.md 7.7 一致）。</summary>
public static class TalentRules
{
    /// <summary>玩家总共可选择的天赋板数量（4 个槽位）。</summary>
    public const int SlotCount = 4;

    /// <summary>只能选择「……之神」基础天赋板的槽位（1 号槽位）。</summary>
    public const int GodSlot = 1;

    /// <summary>每块「……之神」基础天赋板对应的进阶天赋板数量。</summary>
    public const int AdvancedPerGod = 4;

    /// <summary>某槽位可选的天赋板池：1 号槽位只允许 6 块「……之神」基础板，其余槽位为 24 块进阶板。</summary>
    public static bool IsGodSlot(int slotNumber) => slotNumber == GodSlot;

    /// <summary>槽位编号是否合法（1 ~ 4）。</summary>
    public static bool IsValidSlot(int slotNumber) => slotNumber >= 1 && slotNumber <= SlotCount;
}

/// <summary>
/// 一块天赋板（tlidb「Profession」）：6 块「……之神」基础板之一，或 24 块进阶板之一。
/// 数据来自 <c>tools/fetch_tlidb_talents.py</c> 生成的 <c>Data/talents.json</c>（已排除「新神」「冥王」）。
/// </summary>
public sealed class TalentBoard
{
    public TalentBoard(
        string id,
        string name,
        bool isGod,
        string godId,
        string godName,
        string theme,
        string relation,
        string summary,
        string primaryAttribute,
        IReadOnlyList<string> tags,
        string flavor,
        string avatar,
        TalentTree tree,
        IReadOnlyList<string>? children = null)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("天赋板 id 不能为空。", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("天赋板名称不能为空。", nameof(name));
        }

        if (!isGod && string.IsNullOrWhiteSpace(godId))
        {
            throw new ArgumentException($"进阶天赋板 {id} 必须声明所属的「……之神」。", nameof(godId));
        }

        Id = id;
        Name = name;
        IsGod = isGod;
        GodId = string.IsNullOrWhiteSpace(godId) ? id : godId;
        GodName = string.IsNullOrWhiteSpace(godName) ? name : godName;
        Theme = theme ?? string.Empty;
        Relation = relation ?? string.Empty;
        Summary = summary ?? string.Empty;
        PrimaryAttribute = primaryAttribute ?? string.Empty;
        Tags = tags ?? Array.Empty<string>();
        Flavor = flavor ?? string.Empty;
        Avatar = avatar ?? string.Empty;
        Tree = tree ?? throw new ArgumentNullException(nameof(tree));
        Children = children ?? Array.Empty<string>();
    }

    /// <summary>tlidb 页面 slug（如 <c>God_of_Might</c>、<c>The_Brave</c>），全局唯一。</summary>
    public string Id { get; }

    /// <summary>天赋板名称（如「巨力之神」「勇者」）。</summary>
    public string Name { get; }

    /// <summary>是否为「……之神」基础天赋板（1 号槽位只能选这一类）。</summary>
    public bool IsGod { get; }

    /// <summary>所属「……之神」的 id；基础板即自身。</summary>
    public string GodId { get; }

    /// <summary>所属「……之神」的名称。</summary>
    public string GodName { get; }

    /// <summary>主题色键：might / hunting / knowledge / war / deception / machines。</summary>
    public string Theme { get; }

    /// <summary>进阶板的传承关系：传承 / 侍者；基础板为空。</summary>
    public string Relation { get; }

    /// <summary>进阶板的归属说明（如「巨力之神的侍者，融合征战之神力」）；基础板为空。</summary>
    public string Summary { get; }

    /// <summary>基础板的主要属性（如「力量、敏捷」）；进阶板为空。</summary>
    public string PrimaryAttribute { get; }

    /// <summary>流派标签（如 攻击 / 单手武器、护甲）。</summary>
    public IReadOnlyList<string> Tags { get; }

    /// <summary>一句话简介。</summary>
    public string Flavor { get; }

    /// <summary>头像资源文件名（App 端 <c>Assets/Talents</c> 下）。</summary>
    public string Avatar { get; }

    /// <summary>该天赋板的天赋树（节点 / 连线 / 核心天赋）。</summary>
    public TalentTree Tree { get; }

    /// <summary>该「……之神」对应的 4 块进阶天赋板 id（按 tlidb 顺序）；进阶板为空。</summary>
    public IReadOnlyList<string> Children { get; }

    /// <summary>是否为进阶天赋板。</summary>
    public bool IsAdvanced => !IsGod;
}
