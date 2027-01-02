using TorchlightBuild.Core.Skills;
using TorchlightBuild.Core.Talents;

namespace TorchlightBuild.Core.Calculation;

/// <summary>「计算」页计算模式：直击 / 持续 / 召唤物 / 增益。</summary>
public enum DamageCalcMode
{
    /// <summary>直击伤害模式（默认）。</summary>
    Hit = 0,

    /// <summary>持续伤害模式（持续点伤 / 加剧 / 收割 / 持续秒伤）。</summary>
    Dot = 1,

    /// <summary>召唤物模式（召唤物基础点伤 / 召唤物词缀 / 召唤物秒伤）。</summary>
    Summon = 2,

    /// <summary>增益模式（战吼 / 激发 / 防护 / 诅咒 / 光环 / 魔灵 / 灵药）。</summary>
    Buff = 3,
}

/// <summary>
/// 计算模式权限规则（显式白名单）：
/// <list type="bullet">
///   <item>10 个持续专属技能（暗影之沼 / 烈焰之径 / 摄念夺识 / 烈焰释放 / 寒霜地面 / 枯萎射线 / 黑洞 / 电光涟漪 / 荆棘之域 / 纵火）只能选择「持续」。</item>
///   <item>携带「熔火贯注：火石（华贵）」的「熔火贯注」（含精密版）派生技能（熔火打击，见 <see cref="FlameFocusFlintSkill"/>）只能选择「持续」。</item>
///   <item>8 个召唤专属技能（召唤机械警卫 / 召唤蜘蛛坦克 / 召唤幽浮魅影 / 召唤火焰之灵 / 召唤雷霆之灵 / 召唤寒冰之灵 / 召唤磐石之灵 / 召唤腐化之灵）中，
///         5 个魔灵技能可选「增益 / 召唤物」，其余 3 个智械召唤物只能选择「召唤物」。</item>
///   <item>带「战吼 / 激发 / 防护 / 诅咒 / 光环 / 灵药」标签的技能只能选择「增益」。</item>
///   <item>贯注被动技能（「贯注」标签的被动技能，如锐利贯注 / 熔火贯注，2027-01-02 博闻强识后可装入主动技能槽）只能选择「增益」（携带火石的熔火贯注派生技能按上条仅「持续」）。</item>
///   <item>带「位移」标签的技能不计算每秒伤害（DPS）：计算入口返回 <see cref="DpsResult.HasSkill"/> = false、秒伤 0（计算页显示 "--"）。</item>
///   <item>其余技能（含未选择 / 未知技能）可选「直击」与「持续」，默认「直击」。</item>
/// </list>
/// </summary>
public static class SkillCalcModeRules
{
    /// <summary>位移技能标签：带该标签的技能不计算每秒伤害（DPS）。</summary>
    public const string MovementTag = "位移";

    private static readonly string[] DotOnlyIds =
    {
        "Shadow_Swamp",      // 暗影之沼
        "Path_of_Flames",    // 烈焰之径
        "Mind_Control",      // 摄念夺识
        "Flame_Jet",         // 烈焰释放
        "Frost_Terra",       // 寒霜地面
        "Wilting_Beam",      // 枯萎射线
        "Black_Hole",        // 黑洞
        "Voltaic_Ripple",    // 电光涟漪
        "Thornfield",        // 荆棘之域
        "Pyromania",         // 纵火（2027-01-01 第八批：用户口径按持续技能处理）
    };

    private static readonly string[] SummonOnlyIds =
    {
        "Summon_Machine_Guard",   // 召唤机械警卫
        "Summon_Spider_Tank",     // 召唤蜘蛛坦克
        "Summon_Grim_Phantom",    // 召唤幽浮魅影
        "Summon_Fire_Magus",      // 召唤火焰之灵
        "Summon_Thunder_Magus",   // 召唤雷霆之灵
        "Summon_Frost_Magus",     // 召唤寒冰之灵
        "Summon_Rock_Magus",      // 召唤磐石之灵
        "Summon_Erosion_Magus",   // 召唤腐化之灵
    };

    /// <summary>拥有「增益」计算模式的技能标签。</summary>
    public static readonly string[] BuffTags =
    {
        "战吼", "激发", "防护", "诅咒", "光环", "魔灵", "灵药",
    };

    private static readonly HashSet<string> DotOnlySet = new(DotOnlyIds, StringComparer.Ordinal);
    private static readonly HashSet<string> SummonOnlySet = new(SummonOnlyIds, StringComparer.Ordinal);
    private static readonly HashSet<string> BuffTagSet = new(BuffTags, StringComparer.Ordinal);

    /// <summary>持续专属技能 ID 列表（按界面展示顺序）。</summary>
    public static IReadOnlyList<string> DotOnlySkillIds => DotOnlyIds;

    /// <summary>召唤专属技能 ID 列表（按界面展示顺序）。</summary>
    public static IReadOnlyList<string> SummonOnlySkillIds => SummonOnlyIds;

    /// <summary>该技能是否只能使用「持续」模式。</summary>
    public static bool IsDotOnly(string? skillId)
        => !string.IsNullOrEmpty(skillId) && DotOnlySet.Contains(skillId);

    /// <summary>该技能是否属于召唤专属技能（含魔灵）。</summary>
    public static bool IsSummonOnly(string? skillId)
        => !string.IsNullOrEmpty(skillId) && SummonOnlySet.Contains(skillId);

    /// <summary>该技能是否为魔灵（可同时拥有「增益」与「召唤物」模式）。</summary>
    public static bool IsMagus(Skill? skill)
        => skill is not null && skill.HasTag("魔灵");

    /// <summary>该技能是否为位移技能（带「位移」标签）：位移技能不计算每秒伤害（DPS）。</summary>
    public static bool IsMovementSkill(Skill? skill)
        => skill is not null && skill.HasTag(MovementTag);

    /// <summary>该技能（按 ID）是否为位移技能（带「位移」标签）。</summary>
    public static bool IsMovementSkillById(string? skillId)
        => string.IsNullOrEmpty(skillId) ? false : IsMovementSkill(SkillDatabase.Default.Find(skillId));

    /// <summary>该技能是否拥有「增益」计算模式。</summary>
    public static bool IsBuffModeSkill(Skill? skill)
        => skill is not null && BuffTagSet.Any(tag => skill.HasTag(tag));

    /// <summary>该技能是否只能使用「增益」模式（除魔灵外的增益技能）。</summary>
    public static bool IsBuffOnly(Skill? skill)
        => IsBuffModeSkill(skill) && !IsMagus(skill);

    /// <summary>该技能 ID 是否拥有「增益」计算模式。</summary>
    public static bool IsBuffModeById(string? skillId)
        => string.IsNullOrEmpty(skillId) ? false : IsBuffModeSkill(SkillDatabase.Default.Find(skillId));

    /// <summary>指定技能允许选择的计算模式（不可变顺序列表）。</summary>
    public static IReadOnlyList<DamageCalcMode> AllowedModes(Skill? skill)
    {
        if (skill is null)
        {
            return new[] { DamageCalcMode.Hit, DamageCalcMode.Dot };
        }

        return AllowedModesById(skill.Id, skill);
    }

    /// <summary>指定技能允许选择的计算模式（按技能 ID；可传入技能对象以判定标签）。</summary>
    public static IReadOnlyList<DamageCalcMode> AllowedModesById(string? skillId, Skill? skill = null)
    {
        skill ??= string.IsNullOrEmpty(skillId) ? null : SkillDatabase.Default.Find(skillId);
        if (IsDotOnly(skillId))
        {
            return new[] { DamageCalcMode.Dot };
        }

        // 熔火贯注：火石（华贵）（2027-01-02）：携带该辅助后「熔火贯注」视为持续技能（熔火打击）。
        if (FlameFocusFlintSkill.IsDerivedSkill(skill))
        {
            return new[] { DamageCalcMode.Dot };
        }

        // 博闻强识（2027-01-02）：贯注被动技能（锐利 / 侵蚀 / 寒冰 / 雷霆 / 熔火贯注，含精密版）
        // 为「激活贯注，获得增益」型被动，装入主动技能槽后只能以「增益」模式计算。
        if (TalentUnlockRules.IsFocusSkill(skill))
        {
            return new[] { DamageCalcMode.Buff };
        }

        if (IsMagus(skill))
        {
            return new[] { DamageCalcMode.Buff, DamageCalcMode.Summon };
        }

        if (IsSummonOnly(skillId))
        {
            return new[] { DamageCalcMode.Summon };
        }

        if (IsBuffModeSkill(skill))
        {
            return new[] { DamageCalcMode.Buff };
        }

        return new[] { DamageCalcMode.Hit, DamageCalcMode.Dot };
    }

    /// <summary>指定技能的默认计算模式：持续专属 → 持续；召唤专属 → 召唤物；增益 → 增益；其余 → 直击。</summary>
    public static DamageCalcMode DefaultMode(Skill? skill) => DefaultModeById(skill?.Id, skill);

    /// <summary>指定技能（按 ID）的默认计算模式。</summary>
    public static DamageCalcMode DefaultModeById(string? skillId, Skill? skill = null)
        => AllowedModesById(skillId, skill)[0];

    /// <summary>指定技能是否允许某个计算模式。</summary>
    public static bool IsAllowed(string? skillId, DamageCalcMode mode, Skill? skill = null)
        => AllowedModesById(skillId, skill).Contains(mode);

    /// <summary>计算模式的中文显示名。</summary>
    public static string DisplayName(DamageCalcMode mode) => mode switch
    {
        DamageCalcMode.Dot => "持续",
        DamageCalcMode.Summon => "召唤物",
        DamageCalcMode.Buff => "增益",
        _ => "直击",
    };
}
