using System.Collections.Generic;

namespace TorchlightBuild.Core.Heroes;

/// <summary>
/// 英雄特性「计算实现状态」标记：选择英雄特性弹窗里按此给每张特性卡片显示「已完成 / 未实现」徽标。
/// 目前只有「狂人 雷恩 · 怒火」（狂人1）与「神谕者 希雅 · 众神之伟智」已实现计算，其余英雄特性尚未实现。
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
