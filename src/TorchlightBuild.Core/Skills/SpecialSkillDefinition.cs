namespace TorchlightBuild.Core.Skills;

/// <summary>
/// 特殊技能（不占技能栏位、不能连接辅助技能，但可在计算页单独选择一个作为计算目标）。
/// <para>
/// 爆裂来自狂人·雷恩「怒火」英雄特性：触发时对 3 米内敌人造成相当于 340% 武器伤害的范围爆炸伤害；
/// 双持时计算两把武器的平均值；技能标签为攻击 / 近战 / 物理 / 触发 / 范围 / 力量 / 敏捷；
/// 基础等级 20，每 +1 技能等级额外 +10% 伤害（叠乘）。
/// </para>
/// </summary>
public sealed class SpecialSkillDefinition
{
    public SpecialSkillDefinition(
        string id,
        string name,
        IReadOnlyList<string> tags,
        int baseLevel,
        double weaponDamagePercent,
        double cooldownSeconds,
        double areaRadiusMeters,
        double skillLevelExtraDamagePercent,
        string description,
        double panelBaseMin = 0,
        double panelBaseMax = 0,
        double damageEffectivenessPercent = 0,
        bool allowsSpellBurst = false,
        bool triggersOnHit = false)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("特殊技能 id 不能为空。", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("特殊技能名称不能为空。", nameof(name));
        }

        if (baseLevel < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(baseLevel), baseLevel, "基础等级必须 ≥ 1。");
        }

        if (weaponDamagePercent < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(weaponDamagePercent), weaponDamagePercent, "武器伤害倍率不能为负。");
        }

        Id = id;
        Name = name;
        Tags = (tags ?? throw new ArgumentNullException(nameof(tags))).Where(t => !string.IsNullOrWhiteSpace(t)).Distinct(StringComparer.Ordinal).ToList();
        BaseLevel = baseLevel;
        WeaponDamagePercent = weaponDamagePercent;
        CooldownSeconds = Math.Max(0.0, cooldownSeconds);
        AreaRadiusMeters = Math.Max(0.0, areaRadiusMeters);
        SkillLevelExtraDamagePercent = Math.Max(0.0, skillLevelExtraDamagePercent);
        PanelBaseMin = Math.Max(0.0, panelBaseMin);
        PanelBaseMax = Math.Max(PanelBaseMin, panelBaseMax);
        DamageEffectivenessPercent = Math.Max(0.0, damageEffectivenessPercent);
        AllowsSpellBurst = allowsSpellBurst;
        TriggersOnHit = triggersOnHit;
        Description = description ?? string.Empty;
    }

    public string Id { get; }

    public string Name { get; }

    /// <summary>tlidb 技能标签（不含界面分类用的「主动 / 辅助 / 被动」类型标签）。</summary>
    public IReadOnlyList<string> Tags { get; }

    /// <summary>基础技能等级（爆裂为 20）。</summary>
    public int BaseLevel { get; }

    /// <summary>武器伤害倍率（340 表示 340% 武器伤害）。</summary>
    public double WeaponDamagePercent { get; }

    /// <summary>触发冷却（秒，爆裂为 0.3）。</summary>
    public double CooldownSeconds { get; }

    /// <summary>范围半径（米，爆裂为 3）。</summary>
    public double AreaRadiusMeters { get; }

    /// <summary>每 +1 技能等级的额外伤害百分比（10 表示额外 +10%，按叠乘计算）。</summary>
    public double SkillLevelExtraDamagePercent { get; }

    /// <summary>技能面板基础点伤下限（爆裂术为 1166；0 表示走武器伤害倍率口径）。</summary>
    public double PanelBaseMin { get; }

    /// <summary>技能面板基础点伤上限（爆裂术为 1944；0 表示走武器伤害倍率口径）。</summary>
    public double PanelBaseMax { get; }

    /// <summary>伤害效用百分比（爆裂术为 288%，仅作用于附加点伤；武器伤害倍率口径为 0）。</summary>
    public double DamageEffectivenessPercent { get; }

    /// <summary>该特殊技能是否允许激活法术迸发（爆裂术因带「法术」标签而允许）。</summary>
    public bool AllowsSpellBurst { get; }

    /// <summary>是否由「击中」触发（爆裂术：攻击或法术技能的击中均可触发，不再限定攻击击中）。</summary>
    public bool TriggersOnHit { get; }

    /// <summary>是否为面板固定点伤的法术型特殊技能（爆裂术）。</summary>
    public bool IsPanelBaseSpell => PanelBaseMax > 0;

    /// <summary>面板伤害倍率：法术技能取伤害效用，武器伤害技能取武器伤害倍率。</summary>
    public double EffectiveMultiplierPercent => IsPanelBaseSpell ? DamageEffectivenessPercent : WeaponDamagePercent;

    public string Description { get; }

    /// <summary>构造供现有基础点伤 / 标签计算管线复用的 <see cref="Skill"/> 视图（不加入技能库与技能栏）。</summary>
    public Skill ToSkillView()
    {
        var tags = new List<string>(Tags.Count + 1);
        tags.AddRange(Tags);
        if (!tags.Contains("主动", StringComparer.Ordinal))
        {
            tags.Add("主动");
        }

        var stats = new List<SkillStat>
        {
            new("主属性", "力量, 敏捷"),
            new("伤害倍率", $"{EffectiveMultiplierPercent.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)}%"),
        };

        return new Skill(
            id: Id,
            name: Name,
            kind: SkillKind.Active,
            tags: tags,
            simpleText: Description,
            detailsText: Description,
            stats: stats);
    }

    public override string ToString()
        => IsPanelBaseSpell
            ? $"{Name}（基础 Lv.{BaseLevel} · {PanelBaseMin}-{PanelBaseMax} 点法术物理伤害 · 伤害效用 {DamageEffectivenessPercent}% · 标签 {string.Join("/", Tags)}）"
            : $"{Name}（基础 Lv.{BaseLevel} · 标签 {string.Join("/", Tags)}）";
}
