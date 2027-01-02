using System.Collections.Generic;

namespace TorchlightBuild.Core.Heroes;

/// <summary>
/// 英雄特性「计算实现状态」标记：选择英雄特性弹窗里按此给每张特性卡片显示「已完成 / 未实现」徽标。
/// 已实现：怒火、荣光游侠、至暗掠影、战火狂徒、疾风追猎、怒影、众神之伟智、时空流逝、甘草前调。
/// 某个英雄特性完成计算后，只要把它的 id 加入 <see cref="ImplementedHeroIds"/> 即自动变为「已完成」。
/// </summary>
public static class HeroImplementation
{
    /// <summary>已实现标记文案。</summary>
    public const string CompletedLabel = "已完成";

    /// <summary>未实现标记文案。</summary>
    public const string UnimplementedLabel = "未实现";

    /// <summary>已实现计算的英雄特性 id（与 Data/heroes.json 的 heroes[].id 一致）。</summary>
    public static IReadOnlySet<string> ImplementedHeroIds { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        "Anger",              // 狂人 雷恩 · 怒火（狂人1）
        "Ranger_of_Glory",    // 圣枪 卡里诺 · 荣光游侠（枪1）
        "Lethal_Flash",       // 圣枪 卡里诺 · 至暗掠影（枪2）
        "Zealot_of_War",      // 圣枪 卡里诺 · 战火狂徒（枪3）
        "Wind_Stalker",       // 猫眼 艾瑞卡 · 疾风追猎（猫1）
        "Seething_Silhouette", // 狂人 雷恩 · 怒影（狂人2）
        "Wisdom_of_The_Gods", // 神谕者 希雅 · 众神之伟智
        "Spacetime_Elapse",   // 时空见证者 尤加 · 时空流逝（持续伤害特性增伤）
        "Licorice_Note",      // 药香师 赛琪 · 甘草前调（药材三选一与灵药技能效果）
        "Flame_of_Pleasure",  // 冰焰 吉玛 · 欢愉之焰（炼狱）
        "Frostbitten_Heart",  // 冰焰 吉玛 · 冰结之心（冰霜脉冲 / 凝冰）
        "Ice-Fire_Fusion",    // 冰焰 吉玛 · 冰火融合（冰火暴走）
        "Incarnation_of_the_Gods", // 神谕者 希雅 · 众神之化身（神域 / 祝福转化）
        "Blasphemer",         // 神谕者 希雅 · 渎神（亵渎 / 弃子 / 如山罪愆）
        "The_Ultimate_One",   // 时空见证者 尤加 · 最终之人（发条核心 / 追迹冰矢 / 诸我之我 / 静滞天穹）
        "Lightning_Shadow",   // 猫眼 艾瑞卡 · 电光猫影（电光 / 猫猫灵影 / 麻痹效果）
        "Vendettas_Sting",    // 猫眼 艾瑞卡 · 寻仇之刺（寻仇 / 凌厉 / 双持）
        "Spacetime_Illusion", // 时空见证者 尤加 · 时空幻象（幻象协同施法 / 施法频率 / 冷却回复）
        "Sing_with_the_Tide", // 汐语 赛琳娜 · 与海潮同歌（吟游 / 高歌 / 海潮效果）
        "Dance_of_the_Deep",  // 汐语 赛琳娜 · 与深海共舞（地面技能跟随 / 赤潮 / 舞步）
    };

    /// <summary>指定英雄特性是否已实现计算（未知 / 空 id 视为未实现）。</summary>
    public static bool IsImplemented(string? heroId)
        => !string.IsNullOrEmpty(heroId) && ImplementedHeroIds.Contains(heroId);

    /// <summary>指定英雄特性是否已实现计算。</summary>
    public static bool IsImplemented(Hero hero)
    {
        ArgumentNullException.ThrowIfNull(hero);
        return IsImplemented(hero.Id);
    }

    /// <summary>指定英雄特性的实现状态文案：「已完成」或「未实现」。</summary>
    public static string LabelFor(Hero hero) => IsImplemented(hero) ? CompletedLabel : UnimplementedLabel;
}
