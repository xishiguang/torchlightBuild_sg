using System.Globalization;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Memories;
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
    double TypeDamageMultiplier,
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
    IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> Rows,
    bool IsSpell = false,
    double RevivalExtraTriggerRate = 0,
    double RevivalDamageFactor = 1.0,
    string RevivalNote = "");

/// <summary>
/// 特殊技能「爆裂」/「爆裂术」计算器（狂人·雷恩 怒火）。
/// <para>
/// 爆裂：340% 武器伤害、双持取两把武器平均值；标签含攻击 / 近战 / 物理，攻击击中触发；
/// 爆裂术（追忆复苏「英雄的多谋」）：1166-1944 点法术物理伤害（均值 1555）、伤害效用 288%，
/// 标签含法术 / 物理 / 触发 / 范围，任意技能击中均可触发，并允许激活法术迸发。
/// </para>
/// <para>
/// 两者共同口径：每 +1 技能等级额外 +10% 伤害（叠乘，基础等级 20）；
/// 标签带入力量 / 敏捷属性、通用 / 额外增伤与技能对应类型增伤；
/// 按用户口径，爆裂 / 爆裂术的期望伤害不乘暴击期望，触发频率只看爆裂自身冷却上限（1 ÷ 冷却）与追忆复苏额外触发，
/// 不考虑主技能击中频率与暴击率；怒火基础特性按角色等级额外提高爆裂伤害；顾此失彼 / 暴怒原罪 / 尽情挥发 / 人造月亮按特性等级生效。
/// </para>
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
        BlessingSnapshot? blessings = null,
        SpellBurstCalculator.SpellBurstResult? spellBurst = null,
        BurstRevivalModifier? revival = null)
    {
        ArgumentNullException.ThrowIfNull(affixList);
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(stats);

        bool isSpell = definition.IsPanelBaseSpell;
        AngerTraitValues anger = AngerTraitCalculator.Evaluate(heroTraits);
        Skill skillView = definition.ToSkillView();
        IReadOnlyList<SkillLevelBonusSource> levelSources = SkillLevelResolver.CollectSources(affixList);
        SkillLevelSnapshot levelSnapshot = SkillLevelResolver.Resolve(skillView, definition.BaseLevel, allSources: levelSources);
        int skillLevel = levelSnapshot.EffectiveLevel;
        double skillLevelMultiplier = levelSnapshot.ExtraDamageFactor;

        // 爆裂术为面板固定点伤的法术技能，不吃武器；爆裂按武器伤害倍率走攻击管线。
        BasicFlatDamageResult flat = BasicFlatDamageCalculator.Calculate(
            affixList, skillView, definition.BaseLevel,
            isSpell ? null : mainWeapon, damageLuck, isSpell ? null : offhandWeapon, blessings);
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

        double typeMultiplier = isSpell
            ? Math.Max(0, 1.0 + stats[CalcAffixStatRow.SpellDamage].ResultValue / 100.0)
            : Math.Max(0, 1.0 + stats[CalcAffixStatRow.AttackDamage].ResultValue / 100.0);

        double baseBurstPerLevel = anger.IsActive
            ? Math.Max(0, anger.BurstBasePerLevelPercent * Math.Max(0, characterLevel) / 100.0)
            : 0.0;
        double tunnelExtra = anger.IsActive && anger.HasTunnelVision ? anger.BurstExtraDamagePercent / 100.0 : 0.0;
        double skillAreaBonusPercent = Math.Max(0.0, stats[CalcAffixStatRow.SkillRange].ResultValue - 100.0);
        double areaBurstExtra = anger.IsActive && anger.HasUncontrolledAnger
            ? Math.Min(anger.BurstAreaDamageCapPercent, skillAreaBonusPercent / 2.0) / 100.0
            : 0.0;
        double traitDamageMultiplier = (1.0 + baseBurstPerLevel) * (1.0 + tunnelExtra) * (1.0 + areaBurstExtra);

        double critChancePercent = Math.Clamp(
            stats[isSpell ? CalcAffixStatRow.SpellCritChance : CalcAffixStatRow.AttackCritChance].ResultValue, 0.0, 100.0);
        double critDamagePercent = Math.Max(100.0,
            stats[isSpell ? CalcAffixStatRow.SpellCritDamage : CalcAffixStatRow.AttackCritDamage].ResultValue);
        // 按用户口径：爆裂 / 爆裂术的期望伤害不乘暴击期望（暴击率与暴击伤害仅保留展示值，不参与本技能伤害与频率）。

        // 「英雄的多谋」允许爆裂术激活法术迸发：爆裂术作为法术技能被迸发释放时，
        // 按迸发层数 × 迸发专有增伤乘区折算额外伤害因子（与普通法术「迸发」模式一致）。
        double spellBurstFactor = 1.0;
        if (definition.AllowsSpellBurst && spellBurst is { CapStacks: > 0, TriggersPerSecond: > 0 })
        {
            spellBurstFactor = Math.Max(0.0, spellBurst.CapStacks) * Math.Max(0.0, spellBurst.ExtraFactor);
        }

        BurstRevivalModifier revivalModifier = revival ?? BurstRevivalModifier.None;
        double revivalDamageFactor = Math.Max(0.0, revivalModifier.DamageFactor);

        double expectedHit = baseFlat
            * attributeMultiplier
            * genericMultiplier
            * typeMultiplier
            * traitDamageMultiplier
            * skillLevelMultiplier
            * spellBurstFactor
            * revivalDamageFactor;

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

        // 用户口径：爆裂 / 爆裂术触发频率只看爆裂本身最高可到多少（1 ÷ 有效冷却），
        // 不考虑主技能击中频率与暴击率；追忆复苏「震怒高吼」的「额外触发一次爆裂，冷却 0.3 秒」
        // 与爆裂本体基础冷却相同，同样吃冷却回复加成，因此按同一个有效冷却叠加。
        double cooldownCapRate = cooldownSeconds > 0 ? 1.0 / cooldownSeconds : 0.0;
        double revivalExtraTriggerRate = Math.Max(0.0, revivalModifier.ExtraTriggersPerCooldown) * cooldownCapRate;
        double triggerRate = anger.IsActive && anger.IsBerserk && cooldownSeconds > 0
            ? cooldownCapRate + revivalExtraTriggerRate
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

        string skillName = definition.Name;
        string baseDamageLabel = isSpell
            ? $"面板 {Num(definition.PanelBaseMin)}-{Num(definition.PanelBaseMax)} 点法术物理伤害 · 伤害效用 {Num(definition.EffectiveMultiplierPercent)}%"
            : "340% 武器伤害（双持取平均）";
        string spellBurstNote = spellBurstFactor > 1.0
            ? $" × 法术迸发 {spellBurstFactor:0.###}"
            : string.Empty;
        string revivalDamageNote = Math.Abs(revivalDamageFactor - 1.0) > 1e-9
            ? $" × 追忆复苏 {revivalDamageFactor:0.###}"
            : string.Empty;
        string typeLabel = isSpell ? "法术" : "攻击";
        string levelTagHint = isSpell
            ? "全部技能等级 / 主动 / 法术 / 物理 / 触发 / 范围 / 力量 / 敏捷技能等级"
            : "全部技能等级 / 主动 / 攻击 / 近战 / 物理 / 触发 / 范围 / 力量 / 敏捷技能等级";

        var rows = new Dictionary<CalcAffixStatRow, StatAffixResult>
        {
            [CalcAffixStatRow.BurstSkillLevel] = CreateRow(
                CalcAffixStatRow.BurstSkillLevel, $"{skillName}技能等级", $"Lv.{skillLevel}", skillLevel,
                definition.Name, $"{skillLevel} = 基础 {definition.BaseLevel} + 技能等级加成 {skillLevel - definition.BaseLevel}",
                levelContributions,
                $"公式：{skillName}基础等级 20，加上词缀列表中适用于{skillName}的「{levelTagHint}」加成；技能等级超过 20 级后按 21~30 级每级 ×1.10、31 级起每级 ×1.08 提供额外增伤。"),
            [CalcAffixStatRow.BurstDamage] = CreateRow(
                CalcAffixStatRow.BurstDamage, $"{skillName}单次期望伤害", Num(expectedHit), expectedHit,
                baseDamageLabel, $"基础 {Num(baseFlat)} × 属性 {attributeMultiplier:0.###} × 通用 {genericMultiplier:0.###} × {typeLabel} {typeMultiplier:0.###} × 特性 {traitDamageMultiplier:0.###} × 技能等级 {skillLevelMultiplier:0.###}{spellBurstNote}{revivalDamageNote}（不计暴击期望）",
                BuildDamageContributions(definition, heroTraits, anger, characterLevel, skillLevel, skillLevelMultiplier, tunnelExtra, areaBurstExtra, baseBurstPerLevel, spellBurstFactor, revivalModifier),
                isSpell
                    ? "面板固定 1166-1944 点法术物理伤害（均值 1555，不吃武器），伤害效用 288% 仅作用于法术 / 攻击和法术附加点伤；每 +1 技能等级额外 +10%（叠乘）；含力量 / 敏捷属性、通用 / 额外增伤、法术增伤、怒火特性增伤；不计暴击期望（用户口径：爆裂 / 爆裂术不考虑暴击率）；允许激活法术迸发时按「法术迸发层数上限 × 迸发专有增伤」计入额外乘区。"
                    : "340% 武器伤害；双持取两把武器平均值；每 +1 技能等级额外 +10%（叠乘）；含力量 / 敏捷属性、通用 / 额外增伤、攻击增伤与怒火特性增伤；不计暴击期望（用户口径：爆裂 / 爆裂术不考虑暴击率）。"),
            [CalcAffixStatRow.BurstCooldown] = CreateRow(
                CalcAffixStatRow.BurstCooldown, $"{skillName}冷却", Num(cooldownSeconds) + " 秒", cooldownSeconds,
                "基础冷却 0.3 秒", $"冷却回复 +{Num(cooldownRecoveryPercent)}% → 0.3 ÷ (1 + {Num(cooldownRecoveryPercent)}%)",
                BuildCooldownContributions(heroTraits, anger, stats),
                "公式：冷却 = 0.3 秒 ÷（1 + 冷却回复速度合计 ÷ 100）；尽情挥发将攻击速度与额外攻击速度加成的 70%~110% 作用于冷却回复；基础特性 Lv5「人造月亮」每 10 点怒气提供 1.5% 冷却回复。"),
            [CalcAffixStatRow.BurstTriggerRate] = CreateRow(
                CalcAffixStatRow.BurstTriggerRate, $"{skillName}触发频率", Num(triggerRate) + " 次/秒", triggerRate,
                "暴气状态下按爆裂冷却上限触发",
                triggerRate > 0
                    ? $"冷却上限 1 ÷ {Num(cooldownSeconds)} 秒 = {Num(cooldownCapRate)} 次/秒" + (revivalExtraTriggerRate > 0
                        ? $" + 追忆复苏额外触发（同吃冷却回复）{Num(revivalExtraTriggerRate)} 次/秒 = {Num(triggerRate)} 次/秒"
                        : "（不考虑击中频率与暴击率）")
                    : "未暴气（触发频率为 0）",
                BuildTriggerRateContributions(heroTraits, anger, cooldownCapRate, cooldownSeconds, cooldownRecoveryPercent, revivalModifier),
                isSpell
                    ? "「英雄的多谋」：爆裂术触发频率只看自身冷却上限（1 ÷ 爆裂术有效冷却）与追忆复苏额外触发，不考虑主技能击中频率与暴击率；暴气状态下触发。追忆复苏「震怒高吼」额外触发一次爆裂（基础冷却 0.3 秒，与爆裂术同样吃冷却回复加成）按同一个有效冷却叠加。"
                    : "爆裂触发频率只看自身冷却上限（1 ÷ 爆裂有效冷却）与追忆复苏额外触发，不考虑攻击速度、击中频率与暴击率；暴气状态下触发。追忆复苏「震怒高吼」额外触发一次爆裂（基础冷却 0.3 秒，与爆裂同样吃冷却回复加成）按同一个有效冷却叠加。"),
            [CalcAffixStatRow.BurstDps] = CreateRow(
                CalcAffixStatRow.BurstDps, $"{skillName} DPS", Num(expectedDps), expectedDps,
                "单次期望伤害 × 触发频率", $"{Num(expectedHit)} × {Num(triggerRate)}", Array.Empty<StatAffixContribution>(),
                $"{skillName} DPS = {skillName}单次期望伤害 × {skillName}触发频率。"),
            [CalcAffixStatRow.BurstArea] = CreateRow(
                CalcAffixStatRow.BurstArea, $"{skillName}范围加成", anger.IsActive && anger.HasUncontrolledAnger ? $"+{Num(anger.BurstAreaExtraPercent)}%" : "0%",
                anger.IsActive && anger.HasUncontrolledAnger ? anger.BurstAreaExtraPercent : 0.0,
                "基础范围 3 米", anger.IsActive && anger.HasUncontrolledAnger ? $"暴怒原罪：额外 +200% {skillName}范围" : "未选择暴怒原罪",
                Array.Empty<StatAffixContribution>(),
                $"{skillName}基础范围 3 米；暴怒原罪额外 +200% {skillName}范围。"),
            [CalcAffixStatRow.BurstRageFlow] = CreateRow(
                CalcAffixStatRow.BurstRageFlow, $"{skillName}怒气收支", RageFlowText(anger, skillName), anger.RagePerSecond,
                "暴气状态", RageFlowDetail(anger, skillName), BuildRageContributions(heroTraits, anger, isSpell),
                $"暴气状态下基础特性每秒消耗 15 点怒气；义愤填膺改为每秒生成 18~40 点怒气，同时{skillName}每次消耗 8~4 点怒气。"),
        };

        return new BurstSkillCalculationResult(
            definition.Id,
            definition.Name,
            skillLevel,
            baseFlat,
            attributeMultiplier,
            genericMultiplier,
            typeMultiplier,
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
            rows,
            isSpell,
            revivalExtraTriggerRate,
            revivalDamageFactor,
            revivalModifier.Note);
    }

    private static IReadOnlyList<StatAffixContribution> BuildDamageContributions(
        SpecialSkillDefinition definition, HeroTraitSnapshot? snapshot, AngerTraitValues anger, int characterLevel,
        int skillLevel, double skillLevelMultiplier, double tunnelExtra, double areaBurstExtra, double baseBurstPerLevel,
        double spellBurstFactor, BurstRevivalModifier revival)
    {
        var list = new List<StatAffixContribution>
        {
            definition.IsPanelBaseSpell
                ? new("技能", $"特殊技能 · {definition.Name}", "特殊技能", "基础", string.Empty, definition.Name,
                    $"面板 {Num(definition.PanelBaseMin)}-{Num(definition.PanelBaseMax)} 点法术物理伤害（均值 {Num((definition.PanelBaseMin + definition.PanelBaseMax) / 2.0)}），伤害效用 {Num(definition.EffectiveMultiplierPercent)}%（仅作用于附加点伤）",
                    StatAffixContributionKind.BaseDamage, definition.EffectiveMultiplierPercent, 1, CustomLabel: "伤害效用")
                : new("技能", $"特殊技能 · {definition.Name}", "特殊技能", "基础", string.Empty, definition.Name,
                    "340% 武器伤害（双持平均）", StatAffixContributionKind.BaseDamage, definition.WeaponDamagePercent, 1, CustomLabel: "武器倍率"),
        };

        if (spellBurstFactor > 1.0)
        {
            list.Add(new StatAffixContribution(
                "技能", $"特殊技能 · {definition.Name}", "法术迸发", "迸发释放", string.Empty, "法术迸发",
                $"法术迸发层数上限 × 迸发专有增伤乘区 = ×{spellBurstFactor:0.###}",
                StatAffixContributionKind.Extra, (spellBurstFactor - 1.0) * 100.0, 1, CustomLabel: "法术迸发"));
        }

        if (Math.Abs(revival.DamageFactor - 1.0) > 1e-9)
        {
            list.Add(new StatAffixContribution(
                "角色", "追忆复苏", "追忆复苏", "复苏词缀", string.Empty, "震怒高吼",
                revival.Note, StatAffixContributionKind.Extra, (revival.DamageFactor - 1.0) * 100.0, 1, CustomLabel: "追忆复苏"));
        }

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

    private static IReadOnlyList<StatAffixContribution> BuildTriggerRateContributions(
        HeroTraitSnapshot? snapshot, AngerTraitValues anger, double cooldownCapRate,
        double cooldownSeconds, double cooldownRecoveryPercent, BurstRevivalModifier revival)
    {
        var list = new List<StatAffixContribution>();
        if (snapshot is not { } s || !anger.IsActive)
        {
            return list;
        }

        string title = $"英雄特性 · {s.HeroName} · {s.TraitName}";
        list.Add(new StatAffixContribution(
            "角色", title, "怒火", "暴气", string.Empty, "冷却上限",
            $"1 ÷ 爆裂有效冷却 = 1 ÷ {Num(cooldownSeconds)} 秒 = {Num(cooldownCapRate)} 次/秒（不考虑击中频率与暴击率）",
            StatAffixContributionKind.Flat, cooldownCapRate, 1, CustomLabel: "冷却上限"));
        if (revival.ExtraTriggersPerCooldown > 0)
        {
            double extraRate = revival.ExtraTriggersPerCooldown * cooldownCapRate;
            list.Add(new StatAffixContribution(
                "角色", "追忆复苏", "追忆复苏", "复苏词缀", string.Empty, "震怒高吼",
                $"额外触发一次爆裂（基础冷却 0.3 秒，同吃冷却回复 +{Num(cooldownRecoveryPercent)}% → 有效冷却 {Num(cooldownSeconds)} 秒）→ +{Num(extraRate)} 次/秒",
                StatAffixContributionKind.Flat, extraRate, 1, CustomLabel: "震怒高吼"));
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

    private static IReadOnlyList<StatAffixContribution> BuildRageContributions(HeroTraitSnapshot? snapshot, AngerTraitValues anger, bool isSpell)
    {
        var list = new List<StatAffixContribution>();
        if (snapshot is not { } s || !anger.IsActive)
        {
            return list;
        }

        string title = $"英雄特性 · {s.HeroName} · {s.TraitName}";
        string burstName = isSpell ? "爆裂术" : "爆裂";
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
                $"触发{burstName}时消耗 {anger.BurstRageCost:0.##} 点怒气", StatAffixContributionKind.Flat, -anger.BurstRageCost, 1, CustomLabel: $"每次{burstName}怒气"));
        }

        list.Add(new StatAffixContribution(
            "角色", title, "怒火", "基础", $"Lv.{anger.BaseTraitRank}", "怒火",
            isSpell
                ? "「英雄的多谋」：未暴气时使用技能生成 10 点怒气；每引导一层技能生成 5 点怒气"
                : "未暴气时：使用近战攻击技能生成 10 点怒气；每引导一层近战攻击技能生成 5 点怒气",
            StatAffixContributionKind.Flat, 0, 1, CustomLabel: "非暴气怒气获取"));
        if (anger.HasFrenzyFurious)
        {
            list.Add(new StatAffixContribution(
                "角色", title, "怒火", "45 级", "Lv.5", "怒不可遏",
                $"{burstName}暴击时生成 3 点怒气，间隔 0.03 秒",
                StatAffixContributionKind.Flat, 0, 1, CustomLabel: $"{burstName}暴击回怒"));
        }

        return list;
    }

    private static string RageFlowText(AngerTraitValues anger, string burstName = "爆裂")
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
            ? $"每秒 +{anger.RagePerSecond:0.##} 怒气 · 每次{burstName} -{anger.BurstRageCost:0.##}"
            : "每秒 -15 怒气";
    }

    private static string RageFlowDetail(AngerTraitValues anger, string burstName = "爆裂")
    {
        if (!anger.IsActive)
        {
            return "当前英雄不是狂人·雷恩或怒火基础特性未激活。";
        }

        if (!anger.IsBerserk)
        {
            return $"未暴气：不触发{burstName}；进入暴气后按基础特性消耗 15 怒气/秒，或按义愤填膺生成 18~40 怒气/秒。";
        }

        return anger.HasRighteousFury
            ? $"义愤填膺：暴气时每秒生成 {anger.RagePerSecond:0.##} 怒气；每次{burstName}消耗 {anger.BurstRageCost:0.##} 怒气。"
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
