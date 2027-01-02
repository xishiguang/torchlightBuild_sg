namespace TorchlightBuild.Core.Skills;

/// <summary>
/// 华贵辅助「熔火贯注：火石（华贵）」（<c>Flame_Focus_Flint_Magnificent</c>）对被辅助技能「熔火贯注」的机制改写
/// （2027-01-02 用户口径）：
/// <list type="bullet">
///   <item>携带该辅助后，被辅助技能「熔火贯注」（含精密版 <c>Precise_Flame_Focus</c>）视为持续技能，
///         技能文本改用「熔火打击」（Melting Strike，https://tlidb.com/cn/Melting_Strike）描述：
///         向敌人坠落一颗陨石，落地后对半径 4 米内的敌人造成 20-20 法术火焰伤害，然后对这些敌人每秒造成 498 持续火焰伤害，持续 1 秒；
///         该技能的基础暴击值为 0。</item>
///   <item>被辅助技能获得「击中 / 持续 / 持续伤害」标签（辅助描述原文：「被辅助技能现在拥有击中、持续和持续伤害标签」），
///         因此持续伤害词缀、持续伤害加成与火焰 / 法术 / 范围标签词缀均对其生效；基础持续火焰伤害由技能文本中的 498 解析。</item>
///   <item>作为持续技能处理：计算页「选择技能」在被动栏「熔火贯注」的第 3 辅助槽装备火石后出现该派生技能选项，
///         计算模式固定为「持续」（仅可选「持续」），辅助增伤（火石基础 +20% 与所选 T 阶额外增伤）照常计入额外伤害乘区。</item>
/// </list>
/// </summary>
public static class FlameFocusFlintSkill
{
    /// <summary>华贵辅助「熔火贯注：火石（华贵）」技能 id。</summary>
    public const string FlintSupportId = "Flame_Focus_Flint_Magnificent";

    /// <summary>普通「熔火贯注」被动技能 id。</summary>
    public const string FlameFocusId = "Flame_Focus";

    /// <summary>精密「熔火贯注」被动技能 id。</summary>
    public const string PreciseFlameFocusId = "Precise_Flame_Focus";

    /// <summary>熔火打击的基础持续火焰伤害（每秒，tlidb 现行口径 498）。</summary>
    public const double BaseDotFireDamage = 498;

    /// <summary>熔火打击技能描述（tlidb 原文；命中与持续两段伤害均按原文交给通用解析器折算）。</summary>
    public const string MeltingStrikeDescription =
        "向敌人坠落一颗陨石，落地后对半径 4 米内的敌人造成 20-20 法术火焰伤害，然后对这些敌人每秒造成 498 持续火焰伤害，持续 1 秒。\n"
        + "该技能的基础暴击值为 0。";

    private static readonly string[] GrantedTags = { "击中", "持续", "持续伤害" };

    /// <summary>是否为「熔火贯注」被动技能（普通版或精密版）。</summary>
    public static bool IsFlameFocusPassive(Skill? skill)
        => skill is not null
            && (string.Equals(skill.Id, FlameFocusId, StringComparison.Ordinal)
                || string.Equals(skill.Id, PreciseFlameFocusId, StringComparison.Ordinal));

    /// <summary>是否为华贵辅助「熔火贯注：火石（华贵）」（按技能 id 字符串）。</summary>
    public static bool IsFlintSupportId(string? skillId)
        => string.Equals(skillId, FlintSupportId, StringComparison.Ordinal);

    /// <summary>是否为华贵辅助「熔火贯注：火石（华贵）」（按技能对象）。</summary>
    public static bool IsFlintSupport(Skill? support)
        => support is not null && string.Equals(support.Id, FlintSupportId, StringComparison.Ordinal);

    /// <summary>
    /// 被动技能栏某行（0 基）是否装备了「熔火贯注：火石（华贵）」。
    /// 该辅助绑定熔火贯注被动，技能页只能装在对应行的第 3 辅助槽（槽位 2）；此处遍历全部辅助槽以兼容旧存档 / 导入数据。
    /// </summary>
    public static bool RowHasFlintSupport(SkillLoadout? loadout, int passiveRow)
        => RowHasFlintSupport(loadout, isPassive: true, passiveRow);

    /// <summary>
    /// 指定技能行是否装备了「熔火贯注：火石（华贵）」。
    /// <paramref name="isPassive"/> 为 true 时是被动技能栏行，false 时是主动技能栏行（点出「博闻强识」后熔火贯注可装入主动槽）。
    /// </summary>
    public static bool RowHasFlintSupport(SkillLoadout? loadout, bool isPassive, int row)
    {
        if (loadout is null)
        {
            return false;
        }

        int rowCount = isPassive ? SkillLoadout.PassiveRowCount : SkillLoadout.ActiveRowCount;
        if (row < 0 || row >= rowCount)
        {
            return false;
        }

        for (int slot = 0; slot < SkillLoadout.SupportSlotCount; slot++)
        {
            if (IsFlintSupportId(loadout.GetSupport(isPassive, row, slot)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 携带火石后的派生技能视图（判定条件：被动技能本身是熔火贯注 / 精密熔火贯注，且被动行第 3 辅助槽装备火石）。
    /// 未装备火石或不是熔火贯注时返回 null。
    /// </summary>
    public static Skill? TryBuildForPassiveRow(SkillLoadout? loadout, int passiveRow)
        => TryBuildForRow(loadout, isPassive: true, passiveRow);

    /// <summary>
    /// 携带火石后的派生技能视图（按指定技能行：被动行，或点出「博闻强识」后装有熔火贯注的主动技能行）。
    /// 该行主技能为熔火贯注 / 精密熔火贯注且该行辅助槽装备火石时返回熔火打击视图，否则返回 null。
    /// </summary>
    public static Skill? TryBuildForRow(SkillLoadout? loadout, bool isPassive, int row)
    {
        if (loadout is null)
        {
            return null;
        }

        int rowCount = isPassive ? SkillLoadout.PassiveRowCount : SkillLoadout.ActiveRowCount;
        if (row < 0 || row >= rowCount)
        {
            return null;
        }

        if (!RowHasFlintSupport(loadout, isPassive, row))
        {
            return null;
        }

        string? skillId = loadout.GetSkill(isPassive, row);
        Skill? passive = string.IsNullOrWhiteSpace(skillId) ? null : SkillDatabase.Default.Find(skillId);
        return IsFlameFocusPassive(passive) && passive is not null ? BuildDerivedSkill(passive) : null;
    }

    /// <summary>
    /// 由「熔火贯注」被动构造携带火石后的派生技能视图：
    /// 保留原技能 id / 名称 / 类型（被动，用于被动·贯注·火焰·法术等技能等级词条匹配）与图标 / 面板，
    /// 描述替换为熔火打击原文，标签追加「击中 / 持续 / 持续伤害」。
    /// </summary>
    public static Skill BuildDerivedSkill(Skill passive)
    {
        ArgumentNullException.ThrowIfNull(passive);
        if (!IsFlameFocusPassive(passive))
        {
            throw new ArgumentException($"只有熔火贯注（含精密版）可以构造火石派生技能，实际为 {passive.Id}。", nameof(passive));
        }

        var tags = new List<string>(passive.Tags.Count + GrantedTags.Length);
        foreach (string tag in passive.Tags)
        {
            if (!tags.Contains(tag, StringComparer.Ordinal))
            {
                tags.Add(tag);
            }
        }

        foreach (string tag in GrantedTags)
        {
            if (!tags.Contains(tag, StringComparer.Ordinal))
            {
                tags.Add(tag);
            }
        }

        return new Skill(
            id: passive.Id,
            name: passive.Name,
            kind: passive.Kind,
            tags: tags,
            simpleText: MeltingStrikeDescription,
            detailsText: MeltingStrikeDescription,
            iconUrl: passive.IconUrl,
            stats: passive.Stats);
    }

    /// <summary>
    /// 是否为火石派生技能视图（熔火贯注 / 精密熔火贯注且带「持续伤害」标签）：
    /// 用于计算模式规则判定为持续专属技能，以及持续伤害基础点伤解析放宽「敌人」排除词。
    /// </summary>
    public static bool IsDerivedSkill(Skill? skill)
        => IsFlameFocusPassive(skill)
            && skill!.HasTag("持续")
            && skill.HasTag("持续伤害")
            && skill.HasTag("击中");
}
