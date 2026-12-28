using System.Globalization;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Calculation;

/// <summary>爆裂特殊技能一轮计算的关键数值（同时附带可展示的 <see cref="CalcAffixStatRow"/> 的爆裂行）。</summary>
public sealed record BurstSkillCalculationResult(
    string SkillId,
    string SkillName,
    int SkillLevel,
    double BaseFlatDamage,
    double AttributeMultiplier,
    double GenericDamageMultiplier,
    double AttackDamageMultiplier,
    double TraitDamageMultiplier,
    double SkillLevelMultiplier,
    double CritChancePercent,
    double CritDamagePercent,
    double ExpectedHit,
    double CooldownRecoveryPercent,
    double CooldownSeconds,
    double TriggerRate,
    double ExpectedDps,
    double RagePerSecond,
    double BurstRageCost,
    double BurstAreaExtraPercent,
    double BurstAreaDamagePercent,
    IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> Rows);

/// <summary>
/// 特殊技能「爆裂」计算器（狂人·雷恩 怒火）。
/// <para>口径：340% 武器伤害、双持取两把武器平均值；
/// 每 +1 技能等级额外 +10% 伤害（叠乘，基础等级 20）；
/// 标签带入力量 / 敏捷属性、攻击伤害、通用 / 额外增伤、攻击暴击；
/// 怒火基础特性按角色等级额外提高爆裂伤害；顾此失彼 / 暴怒原罪 / 尽情挥发 / 人造月亮按特性等级生效。</para>
/// </summary>
public static class BurstSkillCalculator
{
    public static BurstSkillCalculationResult Calculate(
        BuildAffixList affixList,
        SpecialSkillDefinition definition,
        HeroTraitSnapshot? heroTraits,
        int characterLevel,
        Skill? mainSkill,
        AttackWeaponSnapshot? mainWeapon,
        AttackWeaponSnapshot? offhandWeapon,
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats,
        DamageLuckState? damageLuck = null,
        BlessingSnapshot? blessings = null)
    {
        ArgumentNullException.ThrowIfNull(affixList);
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(stats);

        AngerTraitValues anger = AngerTraitCalculator.Evaluate(heroTraits);
        Skill skillView = definition.ToSkillView();
        IReadOnlyList<SkillLevelBonusSource> levelSources = SkillLevelResolver.CollectSources(affixList);
        SkillLevelSnapshot levelSnapshot = SkillLevelResolver.Resolve(skillView, definition.BaseLevel, allSources: levelSources);
        int skillLevel = levelSnapshot.EffectiveLevel;
        double skillLevelMultiplier = levelSnapshot.ExtraDamageFactor;

        BasicFlatDamageResult flat = BasicFlatDamageCalculator.Calculate(
            affixList, skillView, definition.BaseLevel, mainWeapon, damageLuck, offhandWeapon, blessings);
        double baseFlat = flat.Elements.Sum(e => e.BonusAppliedReferenceValue);

        double attributePoints = Math.Max(0, stats[CalcAffixStatRow.Strength].ResultValue)
            + Math.Max(0, stats[CalcAffixStatRow.Dexterity].ResultValue);
        double attributeMultiplier = 1.0 + GameConstants.DamageBonusPerAttributePoint * attributePoints;

        // 通用「输出」倍率含通用增伤与额外伤害；非爆裂 -80% 只作用于非爆裂技能，计算爆裂时先还原该乘区。
        double genericMultiplier = Math.Max(0, stats[CalcAffixStatRow.CoreOutput].ResultValue);
        if (anger.HasTunnelVision && anger.NonBurstDamageExtraPercent != 0)
        {
            double penaltyFactor = Math.Max(1e-9, 1.0 + anger.NonBurstDamageExtraPercent / 100.0);
            genericMultiplier /= penaltyFactor;
        }

        double attackMultiplier = Math.Max(0, 1.0 + stats[CalcAffixStatRow.AttackDamage].ResultValue / 100.0);

        double baseBurstPerLevel = anger.IsActive
            ? Math.Max(0, anger.BurstBasePerLevelPercent * Math.Max(0, characterLevel) / 100.0)
            : 0.0;
        double tunnelExtra = anger.IsActive && anger.HasTunnelVision ? anger.BurstExtraDamagePercent / 100.0 : 0.0;
        double skillAreaBonusPercent = Math.Max(0.0, stats[CalcAffixStatRow.SkillRange].ResultValue - 100.0);
        double areaBurstExtra = anger.IsActive && anger.HasUncontrolledAnger
            ? Math.Min(anger.BurstAreaDamageCapPercent, skillAreaBonusPercent / 2.0) / 100.0
            : 0.0;
        double traitDamageMultiplier = (1.0 + baseBurstPerLevel) * (1.0 + tunnelExtra) * (1.0 + areaBurstExtra);

        double critChancePercent = Math.Clamp(stats[CalcAffixStatRow.AttackCritChance].ResultValue, 0.0, 100.0);
        double critDamagePercent = Math.Max(100.0, stats[CalcAffixStatRow.AttackCritDamage].ResultValue);
        double critExpectedMultiplier = 1.0 + (critChancePercent / 100.0) * (critDamagePercent / 100.0 - 1.0);

        double expectedHit = baseFlat
            * attributeMultiplier
            * genericMultiplier
            * attackMultiplier
            * traitDamageMultiplier
            * skillLevelMultiplier
            * critExpectedMultiplier;

        double cooldownRecoveryPercent = 0.0;
        if (anger.IsActive && anger.HasRampaging)
        {
            StatAffixResult attackSpeedRow = stats[CalcAffixStatRow.AttackSpeed];
            double attackSpeedNormal = Math.Max(0, attackSpeedRow.PercentTotal);
            double attackSpeedExtra = Math.Max(0, (attackSpeedRow.ExtraFactor - 1.0) * 100.0);
            cooldownRecoveryPercent += anger.BurstCooldownRatioPercent / 100.0 * (attackSpeedNormal + attackSpeedExtra);
        }

        if (anger.IsActive && anger.BaseTraitRank >= 5)
        {
            cooldownRecoveryPercent += anger.RawRage / 10.0 * anger.ArtificialMoonCooldownPerTenRagePercent;
        }

        double cooldownSeconds = definition.CooldownSeconds / (1.0 + Math.Max(-99.0, cooldownRecoveryPercent) / 100.0);
        cooldownSeconds = Math.Max(0.0, cooldownSeconds);

        bool isAttackMain = mainSkill is not null && OutputRowVisibility.IsAttackSkill(mainSkill);
        double attackSpeed = isAttackMain ? Math.Max(0.0, stats[CalcAffixStatRow.AttackSpeed].ResultValue) : 0.0;
        double triggerRate = anger.IsActive && anger.IsBerserk && cooldownSeconds > 0
            ? Math.Min(attackSpeed, 1.0 / cooldownSeconds)
            : 0.0;
        double expectedDps = expectedHit * triggerRate;

        var levelContributions = new List<StatAffixContribution>
        {
            new("技能", $"特殊技能 · {definition.Name}", "特殊技能", "基础等级", string.Empty, definition.Name,
                $"基础等级 {definition.BaseLevel}", StatAffixContributionKind.Flat, definition.BaseLevel, 1, CustomLabel: "基础"),
        };
        foreach (SkillLevelBonusSource bonus in levelSnapshot.Sources)
        {
            levelContributions.Add(new StatAffixContribution(
                bonus.SourceTab, bonus.ItemTitle, bonus.SourceBadge, bonus.SlotLabel, bonus.TierBadge, bonus.AffixName,
                bonus.Text, StatAffixContributionKind.Flat, bonus.TotalValue, 1, CustomLabel: "技能等级"));
        }

        var rows = new Dictionary<CalcAffixStatRow, StatAffixResult>
        {
            [CalcAffixStatRow.BurstSkillLevel] = CreateRow(
                CalcAffixStatRow.BurstSkillLevel, "爆裂技能等级", $"Lv.{skillLevel}", skillLevel,
                definition.Name, $"{skillLevel} = 基础 {definition.BaseLevel} + 技能等级加成 {skillLevel - definition.BaseLevel}",
                levelContributions,
                "公式：爆裂基础等级 20，加上词缀列表中适用于爆裂的「全部技能等级 / 主动 / 攻击 / 近战 / 物理 / 触发 / 范围 / 力量 / 敏捷技能等级」加成；技能等级超过 20 级后按 21~30 级每级 ×1.10、31 级起每级 ×1.08 提供额外增伤。"),
            [CalcAffixStatRow.BurstDamage] = CreateRow(
                CalcAffixStatRow.BurstDamage, "爆裂单次期望伤害", Num(expectedHit), expectedHit,
                "340% 武器伤害（双持取平均）", $"基础 {Num(baseFlat)} × 属性 {attributeMultiplier:0.###} × 通用 {genericMultiplier:0.###} × 攻击 {attackMultiplier:0.###} × 特性 {traitDamageMultiplier:0.###} × 技能等级 {skillLevelMultiplier:0.###} × 暴击期望 {critExpectedMultiplier:0.###}",
                BuildDamageContributions(definition, heroTraits, anger, characterLevel, skillLevel, skillLevelMultiplier, tunnelExtra, areaBurstExtra, baseBurstPerLevel),
                "340% 武器伤害；双持取两把武器平均值；每 +1 技能等级额外 +10%（叠乘）；含力量 / 敏捷属性、通用 / 额外增伤、攻击增伤、攻击暴击与怒火特性增伤。"),
            [CalcAffixStatRow.BurstCooldown] = CreateRow(
                CalcAffixStatRow.BurstCooldown, "爆裂冷却", Num(cooldownSeconds) + " 秒", cooldownSeconds,
                "基础冷却 0.3 秒", $"冷却回复 +{Num(cooldownRecoveryPercent)}% → 0.3 ÷ (1 + {Num(cooldownRecoveryPercent)}%)",
                BuildCooldownContributions(heroTraits, anger, stats),
                "公式：冷却 = 0.3 秒 ÷（1 + 冷却回复速度合计 ÷ 100）；尽情挥发将攻击速度与额外攻击速度加成的 70%~110% 作用于冷却回复；基础特性 Lv5「人造月亮」每 10 点怒气提供 1.5% 冷却回复。"),
            [CalcAffixStatRow.BurstTriggerRate] = CreateRow(
                CalcAffixStatRow.BurstTriggerRate, "爆裂触发频率", Num(triggerRate) + " 次/秒", triggerRate,
                "暴气状态下攻击命中触发", triggerRate > 0 ? $"攻击速度 {Num(attackSpeed)} 次/秒，冷却上限 {Num(1.0 / Math.Max(1e-9, cooldownSeconds))} 次/秒，取较小值" : "未暴气 / 主技能不是攻击技能 / 无攻击速度",
                Array.Empty<StatAffixContribution>(),
                "爆裂触发频率 = min(当前攻击技能每秒攻击速度, 1 ÷ 爆裂冷却)；只有暴气且主技能为攻击技能时触发。"),
            [CalcAffixStatRow.BurstDps] = CreateRow(
                CalcAffixStatRow.BurstDps, "爆裂 DPS", Num(expectedDps), expectedDps,
                "单次期望伤害 × 触发频率", $"{Num(expectedHit)} × {Num(triggerRate)}", Array.Empty<StatAffixContribution>(),
                "爆裂 DPS = 爆裂单次期望伤害 × 爆裂触发频率。"),
            [CalcAffixStatRow.BurstArea] = CreateRow(
                CalcAffixStatRow.BurstArea, "爆裂范围加成", anger.IsActive && anger.HasUncontrolledAnger ? $"+{Num(anger.BurstAreaExtraPercent)}%" : "0%",
                anger.IsActive && anger.HasUncontrolledAnger ? anger.BurstAreaExtraPercent : 0.0,
                "基础范围 3 米", anger.IsActive && anger.HasUncontrolledAnger ? "暴怒原罪：额外 +200% 爆裂范围" : "未选择暴怒原罪",
                Array.Empty<StatAffixContribution>(),
                "爆裂基础范围 3 米；暴怒原罪额外 +200% 爆裂范围。"),
            [CalcAffixStatRow.BurstRageFlow] = CreateRow(
                CalcAffixStatRow.BurstRageFlow, "爆裂怒气收支", RageFlowText(anger), anger.RagePerSecond,
                "暴气状态", RageFlowDetail(anger), BuildRageContributions(heroTraits, anger),
                "暴气状态下基础特性每秒消耗 15 点怒气；义愤填膺改为每秒生成 18~40 点怒气，同时爆裂每次消耗 8~4 点怒气。"),
        };

        return new BurstSkillCalculationResult(
            definition.Id,
            definition.Name,
            skillLevel,
            baseFlat,
            attributeMultiplier,
            genericMultiplier,
            attackMultiplier,
            traitDamageMultiplier,
            skillLevelMultiplier,
            critChancePercent,
            critDamagePercent,
            expectedHit,
            cooldownRecoveryPercent,
            cooldownSeconds,
            triggerRate,
            expectedDps,
            anger.RagePerSecond,
            anger.BurstRageCost,
            anger.BurstAreaExtraPercent,
            anger.IsActive && anger.HasUncontrolledAnger ? Math.Min(anger.BurstAreaDamageCapPercent, skillAreaBonusPercent / 2.0) : 0.0,
            rows);
    }

    private static IReadOnlyList<StatAffixContribution> BuildDamageContributions(
        SpecialSkillDefinition definition, HeroTraitSnapshot? snapshot, AngerTraitValues anger, int characterLevel,
        int skillLevel, double skillLevelMultiplier, double tunnelExtra, double areaBurstExtra, double baseBurstPerLevel)
    {
        var list = new List<StatAffixContribution>
        {
            new("技能", $"特殊技能 · {definition.Name}", "特殊技能", "基础", string.Empty, definition.Name,
                $"340% 武器伤害（双持平均）", StatAffixContributionKind.BaseDamage, definition.WeaponDamagePercent, 1, CustomLabel: "武器倍率"),
        };

        if (Math.Abs(skillLevelMultiplier - 1.0) > 1e-9)
        {
            list.Add(new StatAffixContribution(
                "技能", $"特殊技能 · {definition.Name}", "特殊技能", "技能等级", $"Lv.{skillLevel}", definition.Name,
                $"每 +1 技能等级额外 +{definition.SkillLevelExtraDamagePercent:0.##}% 伤害（叠乘）", StatAffixContributionKind.Extra,
                (skillLevelMultiplier - 1.0) * 100.0, 1, CustomLabel: "技能等级"));
        }

        if (snapshot is { } s && anger.IsActive)
        {
            string title = $"英雄特性 · {s.HeroName} · {s.TraitName}";
            if (Math.Abs(baseBurstPerLevel - 0.0) > 1e-9)
            {
                list.Add(new StatAffixContribution(
                    "角色", title, "怒火", "基础", $"Lv.{anger.BaseTraitRank}", "怒火",
                    $"每 1 等级额外 +{anger.BurstBasePerLevelPercent:0.##}% 爆裂伤害 × 角色等级 {characterLevel} = +{baseBurstPerLevel * 100:0.##}%",
                    StatAffixContributionKind.Extra, baseBurstPerLevel * 100.0, 1, CustomLabel: "基础特性"));
            }

            if (Math.Abs(tunnelExtra - 0.0) > 1e-9)
            {
                list.Add(new StatAffixContribution(
                    "角色", title, "怒火", "60 级", "Lv.5", "顾此失彼",
                    $"额外 +{anger.BurstExtraDamagePercent:0.##}% 爆裂伤害", StatAffixContributionKind.Extra,
                    anger.BurstExtraDamagePercent, 1, CustomLabel: "顾此失彼"));
            }

            if (Math.Abs(areaBurstExtra - 0.0) > 1e-9)
            {
                list.Add(new StatAffixContribution(
                    "角色", title, "怒火", "75 级", "Lv.5", "暴怒原罪",
                    $"每 +2% 技能范围额外 +1% 爆裂伤害（上限 {anger.BurstAreaDamageCapPercent:0.##}%），当前 +{areaBurstExtra * 100:0.##}%",
                    StatAffixContributionKind.Extra, areaBurstExtra * 100.0, 1, CustomLabel: "暴怒原罪"));
            }
        }

        return list;
    }

    private static IReadOnlyList<StatAffixContribution> BuildCooldownContributions(
        HeroTraitSnapshot? snapshot, AngerTraitValues anger, IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats)
    {
        var list = new List<StatAffixContribution>();
        if (snapshot is not { } s || !anger.IsActive)
        {
            return list;
        }

        string title = $"英雄特性 · {s.HeroName} · {s.TraitName}";
        if (anger.HasRampaging)
        {
            StatAffixResult attackSpeedRow = stats[CalcAffixStatRow.AttackSpeed];
            double attackSpeedNormal = Math.Max(0, attackSpeedRow.PercentTotal);
            double attackSpeedExtra = Math.Max(0, (attackSpeedRow.ExtraFactor - 1.0) * 100.0);
            list.Add(new StatAffixContribution(
                "角色", title, "怒火", "75 级", "Lv.5", "尽情挥发",
                $"攻击速度加成 {Num(attackSpeedNormal)}% + 额外加成 {Num(attackSpeedExtra)}% 的 {anger.BurstCooldownRatioPercent:0.##}% 作用于爆裂冷却回复",
                StatAffixContributionKind.Percent, anger.BurstCooldownRatioPercent / 100.0 * (attackSpeedNormal + attackSpeedExtra), 1, CustomLabel: "尽情挥发"));
        }

        if (anger.BaseTraitRank >= 5)
        {
            double amount = anger.RawRage / 10.0 * anger.ArtificialMoonCooldownPerTenRagePercent;
            list.Add(new StatAffixContribution(
                "角色", title, "怒火", "基础·人造月亮", "Lv.5", "怒火",
                $"每拥有 10 点怒气提供 {anger.ArtificialMoonCooldownPerTenRagePercent:0.##}% 爆裂冷却回复速度 × {anger.RawRage / 10.0:0.##} = +{amount:0.##}%",
                StatAffixContributionKind.Percent, amount, 1, CustomLabel: "人造月亮"));
        }

        return list;
    }

    private static IReadOnlyList<StatAffixContribution> BuildRageContributions(HeroTraitSnapshot? snapshot, AngerTraitValues anger)
    {
        var list = new List<StatAffixContribution>();
        if (snapshot is not { } s || !anger.IsActive)
        {
            return list;
        }

        string title = $"英雄特性 · {s.HeroName} · {s.TraitName}";
        list.Add(new StatAffixContribution(
            "角色", title, "怒火", "45 级", "Lv.5", anger.HasRighteousFury ? "义愤填膺" : "怒火",
            anger.IsBerserk
                ? (anger.HasRighteousFury ? $"暴气时每秒生成 {anger.RagePerSecond:0.##} 点怒气，不再自然消耗" : "暴气状态下每秒自然消耗 15 点怒气")
                : "未暴气（不计怒气消耗）",
            StatAffixContributionKind.Flat, anger.RagePerSecond, 1, CustomLabel: "每秒怒气"));
        if (anger.BurstRageCost > 0)
        {
            list.Add(new StatAffixContribution(
                "角色", title, "怒火", "45 级", "Lv.5", "义愤填膺",
                $"触发爆裂时消耗 {anger.BurstRageCost:0.##} 点怒气", StatAffixContributionKind.Flat, -anger.BurstRageCost, 1, CustomLabel: "每次爆裂怒气"));
        }

        list.Add(new StatAffixContribution(
            "角色", title, "怒火", "基础", $"Lv.{anger.BaseTraitRank}", "怒火",
            "未暴气时：使用近战攻击技能生成 10 点怒气；每引导一层近战攻击技能生成 5 点怒气",
            StatAffixContributionKind.Flat, 0, 1, CustomLabel: "非暴气怒气获取"));
        if (anger.HasFrenzyFurious)
        {
            list.Add(new StatAffixContribution(
                "角色", title, "怒火", "45 级", "Lv.5", "怒不可遏",
                "爆裂暴击时生成 3 点怒气，间隔 0.03 秒",
                StatAffixContributionKind.Flat, 0, 1, CustomLabel: "爆裂暴击回怒"));
        }

        return list;
    }

    private static string RageFlowText(AngerTraitValues anger)
    {
        if (!anger.IsActive)
        {
            return "未启用怒火";
        }

        if (!anger.IsBerserk)
        {
            return "未暴气";
        }

        return anger.HasRighteousFury
            ? $"每秒 +{anger.RagePerSecond:0.##} 怒气 · 每次爆裂 -{anger.BurstRageCost:0.##}"
            : "每秒 -15 怒气";
    }

    private static string RageFlowDetail(AngerTraitValues anger)
    {
        if (!anger.IsActive)
        {
            return "当前英雄不是狂人·雷恩或怒火基础特性未激活。";
        }

        if (!anger.IsBerserk)
        {
            return "未暴气：不触发爆裂；进入暴气后按基础特性消耗 15 怒气/秒，或按义愤填膺生成 18~40 怒气/秒。";
        }

        return anger.HasRighteousFury
            ? $"义愤填膺：暴气时每秒生成 {anger.RagePerSecond:0.##} 怒气；每次爆裂消耗 {anger.BurstRageCost:0.##} 怒气。"
            : "怒火基础特性：暴气状态下每秒消耗 15 点怒气；义愤填膺会改为生成怒气。";
    }

    private static StatAffixResult CreateRow(
        CalcAffixStatRow row, string name, string valueText, double resultValue, string baseLabel, string baseFormulaText,
        IReadOnlyList<StatAffixContribution> contributions, string formulaHint)
    {
        return new StatAffixResult(
            row, name, valueText, resultValue, resultValue, resultValue, 1.0,
            baseLabel, valueText, baseFormulaText,
            "特性 / 技能", formulaHint, string.Empty,
            "当前结果", string.Empty, string.Empty,
            name, baseFormulaText,
            formulaHint,
            "当前英雄特性或特殊技能未启用时该行不显示。",
            contributions);
    }

    private static string Num(double value)
    {
        if (Math.Abs(value) < 1e-9)
        {
            return "0";
        }

        return value.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
