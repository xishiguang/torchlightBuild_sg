namespace TorchlightBuild.Core.Skills;

/// <summary>
/// 可选的英雄特性特殊技能目录（目前只有狂人·雷恩「怒火」的爆裂，以及追忆复苏「英雄的多谋」替换后的爆裂术）。
/// </summary>
public static class SpecialSkillDatabase
{
    public const string BurstId = "Burst";
    public const string BurstSpellId = "BurstSpell";

    /// <summary>可使用爆裂 / 爆裂术的英雄 id：狂人·雷恩「怒火」（用户口语中的狂人1）。</summary>
    public const string BurstHeroId = "Anger";

    /// <summary>
    /// 追忆复苏「英雄的多谋」（特殊随机词缀 500200100，英雄限定：狂人·雷恩|怒火）：
    /// 爆裂更改为爆裂术，且允许激活法术迸发；该特性中所有限定攻击触发的条件改为由击中触发。
    /// </summary>
    public const string HeroMultiSchemeRevivalId = "500200100";

    /// <summary>爆裂：当前 tlidb 口径为 340% 武器伤害、3 米范围、冷却 0.3 秒、基础等级 20，每 +1 技能等级额外 +10% 伤害（叠乘）。</summary>
    public static SpecialSkillDefinition Burst { get; } = new(
        id: BurstId,
        name: "爆裂",
        tags: new[] { "攻击", "近战", "物理", "触发", "范围", "力量", "敏捷" },
        baseLevel: 20,
        weaponDamagePercent: 340,
        cooldownSeconds: 0.3,
        areaRadiusMeters: 3,
        skillLevelExtraDamagePercent: 10,
        description: "触发时，对 3 米范围内敌人造成相当于 340% 武器伤害的范围爆炸伤害。双持时，计算两把武器的平均值作为基础伤害。每 +1 技能等级，爆裂额外 +10% 伤害（叠乘）。技能标签：攻击、近战、物理、触发、范围、力量、敏捷。");

    /// <summary>
    /// 爆裂术：追忆复苏「英雄的多谋」将爆裂替换为此技能。
    /// 触发时，对 3 米范围内的敌人造成 1166-1944 点法术物理伤害，伤害效用 288%；
    /// 每 +1 技能等级额外 +10% 伤害（叠乘）；技能标签：法术、物理、触发、范围、力量、敏捷；
    /// 由击中触发（不限攻击击中），允许激活法术迸发。
    /// </summary>
    public static SpecialSkillDefinition BurstSpell { get; } = new(
        id: BurstSpellId,
        name: "爆裂术",
        tags: new[] { "法术", "物理", "触发", "范围", "力量", "敏捷" },
        baseLevel: 20,
        weaponDamagePercent: 0,
        cooldownSeconds: 0.3,
        areaRadiusMeters: 3,
        skillLevelExtraDamagePercent: 10,
        description: "触发时，对 3 米范围内的敌人造成 1166-1944 点法术物理伤害，该技能的伤害效用为 288%。每 +1 技能等级，爆裂额外 +10% 伤害（乘算）。技能标签：法术、物理、触发、范围、力量、敏捷。",
        panelBaseMin: 1166,
        panelBaseMax: 1944,
        damageEffectivenessPercent: 288,
        allowsSpellBurst: true,
        triggersOnHit: true);

    public static IReadOnlyList<SpecialSkillDefinition> All { get; } = new[] { Burst, BurstSpell };

    public static SpecialSkillDefinition? Find(string? id)
        => string.IsNullOrWhiteSpace(id) ? null : All.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.Ordinal));

    private static readonly IReadOnlyList<SpecialSkillDefinition> BurstForAnger = new[] { Burst };
    private static readonly IReadOnlyList<SpecialSkillDefinition> BurstSpellForAnger = new[] { BurstSpell };

    /// <summary>
    /// 指定英雄可用的特殊技能（会默认并入计算页「选择技能」下拉）：
    /// 仅在选择狂人1（<see cref="BurstHeroId"/>）时可用；装配追忆复苏「英雄的多谋」
    /// （<paramref name="revivalAffixId"/> = <see cref="HeroMultiSchemeRevivalId"/>）时，
    /// 「爆裂」替换为「爆裂术」，不再同时出现两个选项。
    /// </summary>
    public static IReadOnlyList<SpecialSkillDefinition> ForHero(string? heroId, string? revivalAffixId = null)
    {
        if (!string.Equals(heroId, BurstHeroId, StringComparison.Ordinal))
        {
            return Array.Empty<SpecialSkillDefinition>();
        }

        return string.Equals(revivalAffixId, HeroMultiSchemeRevivalId, StringComparison.Ordinal)
            ? BurstSpellForAnger
            : BurstForAnger;
    }
}
