namespace TorchlightBuild.Core.Skills;

/// <summary>可选的英雄特性特殊技能目录（目前只有狂人·雷恩「怒火」的爆裂）。</summary>
public static class SpecialSkillDatabase
{
    public const string BurstId = "Burst";

    /// <summary>可使用爆裂的英雄 id：狂人·雷恩「怒火」（用户口语中的狂人1）。</summary>
    public const string BurstHeroId = "Anger";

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

    public static IReadOnlyList<SpecialSkillDefinition> All { get; } = new[] { Burst };

    public static SpecialSkillDefinition? Find(string? id)
        => string.IsNullOrWhiteSpace(id) ? null : All.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.Ordinal));

    private static readonly IReadOnlyList<SpecialSkillDefinition> BurstForAnger = new[] { Burst };

    /// <summary>
    /// 指定英雄可用的特殊技能（会默认并入计算页「选择技能」下拉）：
    /// 爆裂仅在选择英雄特性为狂人1（<see cref="BurstHeroId"/>）时可用，其他英雄返回空。
    /// </summary>
    public static IReadOnlyList<SpecialSkillDefinition> ForHero(string? heroId)
        => string.Equals(heroId, BurstHeroId, StringComparison.Ordinal) ? BurstForAnger : Array.Empty<SpecialSkillDefinition>();
}
