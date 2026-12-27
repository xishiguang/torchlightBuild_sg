using TorchlightBuild.Core.Heroes;

namespace TorchlightBuild.Core.Skills;

/// <summary>
/// 各英雄在第 1 主动技能栏（<see cref="SkillLoadout.ActiveRowCount"/> 第 0 行）的固定默认技能规则。
/// <para>
/// 默认取英雄的推荐核心技能（<see cref="Hero.RecommendedSkill"/>，对应 tlidb 页面「推荐核心技能」字段）中的主动技能；
/// 个别英雄的推荐核心技能是被动召唤技能（伊瑞斯的魔灵技能带 20% 魔力封印、属于被动库），不能放入主动栏，
/// 此时回退到该英雄的专属主动技能（伊瑞斯魔灵增益 / 指挥主动技能）。
/// </para>
/// </summary>
public static class HeroDefaultSkills
{
    /// <summary>推荐核心技能为被动技能时的主动默认技能回退表（按 <see cref="Hero.Id"/>）。</summary>
    private static readonly IReadOnlyDictionary<string, string> ActiveFallbackByHeroId =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            // 生长的微风推荐「召唤雷霆之灵」（被动）→ 回退魔灵生长增益主动「生息滋养」
            ["Growing_Breeze"] = "Nourishment_of_Life",
            // 守望的暖风推荐「召唤磐石之灵」（被动）→ 回退魔灵作战指挥主动「夺目绽放」
            ["Vigilant_Breeze"] = "Dazzling_Bloom",
        };

    /// <summary>解析指定英雄的默认主动技能（找不到时返回 null）。</summary>
    public static Skill? ResolveSkill(Hero? hero, SkillDatabase? database = null)
    {
        SkillDatabase db = database ?? SkillDatabase.Default;
        if (hero is null)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(hero.RecommendedSkill))
        {
            Skill? matched = db.ActiveSkills.FirstOrDefault(
                s => string.Equals(s.Name, hero.RecommendedSkill, StringComparison.Ordinal));
            if (matched is not null)
            {
                return matched;
            }
        }

        if (ActiveFallbackByHeroId.TryGetValue(hero.Id, out string? fallbackId))
        {
            Skill? fallback = db.Find(fallbackId);
            if (fallback is { Kind: SkillKind.Active })
            {
                return fallback;
            }
        }

        return null;
    }

    /// <summary>按英雄 id（<see cref="HeroDatabase"/> 中的 id）解析默认主动技能。</summary>
    public static Skill? ResolveForHeroId(string? heroId, SkillDatabase? database = null)
        => heroId is { Length: > 0 } ? ResolveSkill(HeroDatabase.Default.Find(heroId), database) : null;

    /// <summary>解析指定英雄默认主动技能的 id（未解析到时返回 null）。</summary>
    public static string? ResolveSkillId(Hero? hero, SkillDatabase? database = null)
        => ResolveSkill(hero, database)?.Id;
}
