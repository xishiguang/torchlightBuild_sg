using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Calculation;

/// <summary>「计算」页计算模式：直击 / 持续 / 召唤物。</summary>
public enum DamageCalcMode
{
    /// <summary>直击伤害模式（默认）。</summary>
    Hit = 0,

    /// <summary>持续伤害模式（持续点伤 / 加剧 / 收割 / 持续秒伤）。</summary>
    Dot = 1,

    /// <summary>召唤物模式（召唤物基础点伤 / 召唤物词缀 / 召唤物秒伤）。</summary>
    Summon = 2,
}

/// <summary>
/// 计算模式权限规则（显式白名单，2026-12-30）：
/// <list type="bullet">
///   <item>9 个持续专属技能（暗影之沼 / 烈焰之径 / 摄念夺识 / 烈焰释放 / 寒霜地面 / 枯萎射线 / 黑洞 / 电光涟漪 / 荆棘之域）只能选择「持续」。</item>
///   <item>8 个召唤专属技能（召唤机械警卫 / 召唤蜘蛛坦克 / 召唤幽浮魅影 / 召唤火焰之灵 / 召唤雷霆之灵 / 召唤寒冰之灵 / 召唤磐石之灵 / 召唤腐化之灵）只能选择「召唤物」。</item>
///   <item>其余技能（含未选择 / 未知技能）可选「直击」与「持续」，默认「直击」。</item>
/// </list>
/// 注意：不得按技能标签或描述文本推断模式（例如召唤机械警卫带有「持续」标签，但仍只能选「召唤物」）。
/// </summary>
public static class SkillCalcModeRules
{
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

    private static readonly HashSet<string> DotOnlySet = new(DotOnlyIds, StringComparer.Ordinal);
    private static readonly HashSet<string> SummonOnlySet = new(SummonOnlyIds, StringComparer.Ordinal);

    /// <summary>持续专属技能 ID 列表（按界面展示顺序）。</summary>
    public static IReadOnlyList<string> DotOnlySkillIds => DotOnlyIds;

    /// <summary>召唤专属技能 ID 列表（按界面展示顺序）。</summary>
    public static IReadOnlyList<string> SummonOnlySkillIds => SummonOnlyIds;

    /// <summary>该技能是否只能使用「持续」模式。</summary>
    public static bool IsDotOnly(string? skillId)
        => !string.IsNullOrEmpty(skillId) && DotOnlySet.Contains(skillId);

    /// <summary>该技能是否只能使用「召唤物」模式。</summary>
    public static bool IsSummonOnly(string? skillId)
        => !string.IsNullOrEmpty(skillId) && SummonOnlySet.Contains(skillId);

    /// <summary>指定技能允许选择的计算模式（不可变顺序列表）。</summary>
    public static IReadOnlyList<DamageCalcMode> AllowedModes(Skill? skill)
    {
        string? id = skill?.Id;
        if (IsDotOnly(id))
        {
            return new[] { DamageCalcMode.Dot };
        }

        if (IsSummonOnly(id))
        {
            return new[] { DamageCalcMode.Summon };
        }

        return new[] { DamageCalcMode.Hit, DamageCalcMode.Dot };
    }

    /// <summary>指定技能允许选择的计算模式（按技能 ID；null / 未知技能按普通技能处理）。</summary>
    public static IReadOnlyList<DamageCalcMode> AllowedModesById(string? skillId)
    {
        if (IsDotOnly(skillId))
        {
            return new[] { DamageCalcMode.Dot };
        }

        if (IsSummonOnly(skillId))
        {
            return new[] { DamageCalcMode.Summon };
        }

        return new[] { DamageCalcMode.Hit, DamageCalcMode.Dot };
    }

    /// <summary>指定技能的默认计算模式：持续专属 → 持续；召唤专属 → 召唤物；其余 → 直击。</summary>
    public static DamageCalcMode DefaultMode(Skill? skill) => DefaultModeById(skill?.Id);

    /// <summary>指定技能（按 ID）的默认计算模式。</summary>
    public static DamageCalcMode DefaultModeById(string? skillId)
    {
        if (IsDotOnly(skillId))
        {
            return DamageCalcMode.Dot;
        }

        if (IsSummonOnly(skillId))
        {
            return DamageCalcMode.Summon;
        }

        return DamageCalcMode.Hit;
    }

    /// <summary>指定技能是否允许某个计算模式。</summary>
    public static bool IsAllowed(string? skillId, DamageCalcMode mode)
        => AllowedModesById(skillId).Contains(mode);

    /// <summary>计算模式的中文显示名。</summary>
    public static string DisplayName(DamageCalcMode mode) => mode switch
    {
        DamageCalcMode.Dot => "持续",
        DamageCalcMode.Summon => "召唤物",
        _ => "直击",
    };
}
