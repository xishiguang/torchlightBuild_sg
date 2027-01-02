using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Calculation;

/// <summary>连续攻击通用结算结果（所有英雄 / 攻击技能 / 辅助 / 词缀共用）。</summary>
public sealed record MultistrikeResult(
    bool IsEligible,
    bool HasContinuousAttack,
    double ChancePercent,
    double DamageIncrementPercent,
    double ExtraIncrementPercent,
    double EffectiveIncrementPercent,
    double InitialCount,
    double MaxCount,
    double AverageAttacksPerUse,
    double AverageCountFactor,
    double MaxCountFactor,
    double AttackSpeedPercent,
    double HuntingInstinctUptimePercent,
    double DamageMultiplier,
    IReadOnlyList<StatAffixContribution> Contributions);

/// <summary>
/// 连续攻击底层计算：
/// 1) 连续攻击几率：超过 100% 每 100% 多一次额外攻击，不足 100% 按几率折算；平均每轮攻击次数 = 1 + 几率/100；
/// 2) 最大连续攻击计数 = ceil(几率/100) + 1（含最大计数上限加成）；初始计数默认 1，按初始计数加成夹到最大计数；
/// 3) 连续攻击伤害递增：第 N 次攻击享受 (N-1) 次递增；连续攻击伤害额外递增会乘算递增数值；
/// 4) 连续攻击时默认 +20% 攻击速度（普通提高，注入「每秒攻击速度」的攻击速度加成池；连续攻击本身不提供频率倍率）；
///    移动 / 使用其他技能会中断，猫1 追猎可防止计数中断；
/// 5) 自带辅助（如猫1 嬉戏的 10 级连续攻击辅助）与手动同名辅助不可并存，手动同名辅助无效（基础规则）。
/// </summary>
public static class MultistrikeCalculator
{
    private const string Num = @"(?:\(\s*(?<lo>[+-]?\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>[+-]?\d+(?:\.\d+)?)\s*\)|(?<num>[+-]?\d+(?:\.\d+)?))";

    private static readonly Regex ChanceRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + Num + @"\s*%\s*连续攻击几率",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    private static readonly Regex TriggerChanceRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + Num + @"\s*%\s*几率触发连续攻击",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    private static readonly Regex IncrementRegex = new(
        @"连续攻击(?:时[，,]?\s*)?伤害递增\s*(?:(?<outer>[+-])\s*)?" + Num + @"\s*%",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    private static readonly Regex ExtraIncrementRegex = new(
        @"连续攻击伤害额外递增\s*(?:(?<outer>[+-])\s*)?" + Num + @"\s*%",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    private static readonly Regex InitialCountRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + Num + @"\s*初始连续攻击计数",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    private static readonly Regex MaxCountCapRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + Num + @"\s*连续攻击最大计数上限",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    private static readonly Regex AttackSpeedRegex = new(
        @"连续攻击时[，,]?\s*(?:(?<outer>[+-])\s*)?" + Num + @"\s*%\s*攻击速度",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    /// <summary>
    /// 兼容入口（直接调用 / 历史测试）：由词缀列表、英雄特性文本与手动辅助在内部按 A9 合并出有效辅助后计算。
    /// 主计算链路请使用接受 <see cref="EffectiveSupport"/> 列表（已按目标范围 / 条件 / 覆盖率解析）的重载。
    /// </summary>
    public static MultistrikeResult Calculate(
        BuildAffixList affixList,
        Skill? selectedSkill,
        int selectedSkillLevel,
        IReadOnlyList<(Skill Support, int Level)> supports,
        HeroTraitSnapshot? heroTraits,
        LayerStateSnapshot? layerStates = null,
        SkillInnateAffixResult? skillInnate = null,
        double slashChanceTotal = 0)
    {
        IReadOnlyList<EffectiveSupport> effective = BuildLegacyEffectiveSupports(affixList, heroTraits, supports);
        return CalculateCore(affixList, selectedSkill, selectedSkillLevel, effective, heroTraits, layerStates, skillInnate, slashChanceTotal);
    }

    /// <summary>有效辅助入口（含词缀授予辅助；同名取等级高者，A9）。</summary>
    public static MultistrikeResult Calculate(
        BuildAffixList affixList,
        Skill? selectedSkill,
        int selectedSkillLevel,
        IReadOnlyList<EffectiveSupport> supports,
        HeroTraitSnapshot? heroTraits,
        LayerStateSnapshot? layerStates = null,
        SkillInnateAffixResult? skillInnate = null,
        double slashChanceTotal = 0)
        => CalculateCore(affixList, selectedSkill, selectedSkillLevel, supports, heroTraits, layerStates, skillInnate, slashChanceTotal);

    private static IReadOnlyList<EffectiveSupport> BuildLegacyEffectiveSupports(
        BuildAffixList affixList,
        HeroTraitSnapshot? heroTraits,
        IReadOnlyList<(Skill Support, int Level)> supports)
    {
        ArgumentNullException.ThrowIfNull(affixList);
        var grantedTexts = new List<string>();
        if (heroTraits is not null)
        {
            foreach (ActiveHeroTrait active in heroTraits.ActiveTraits)
            {
                HeroTraitTier? tier = active.Trait.TierAt(active.Rank);
                if (tier is not null)
                {
                    grantedTexts.AddRange(tier.Lines);
                }
            }
        }

        foreach (BuildAffixGroup group in affixList.Groups)
        {
            if (BuildAffixListBuilder.IsHeroTraitGroup(group))
            {
                continue;
            }

            foreach (BuildAffixLine line in group.Lines)
            {
                if (!line.IsEmpty && line.IncludeInCalculation && !string.IsNullOrWhiteSpace(line.EffectiveCalculationText))
                {
                    grantedTexts.Add(line.EffectiveCalculationText);
                }
            }
        }

        IReadOnlyList<GrantedSupportGrant> grants = GrantedSupportAffixResolver.ResolveTexts(grantedTexts, ignoreRingCondition: true);
        var map = new Dictionary<string, EffectiveSupport>(StringComparer.Ordinal);
        foreach ((Skill support, int level) in supports)
        {
            MergeEffective(map, new EffectiveSupport(support, level, 1.0, false));
        }

        // 旧入口无技能行上下文：全部授予按目标无关处理（保留历史行为：自带辅助对当前所选攻击技能生效）
        foreach (GrantedSupportGrant grant in grants)
        {
            MergeEffective(map, new EffectiveSupport(grant.Support, grant.Level, grant.Coverage, true, grant.SourceText));
        }

        return map.Values.OrderBy(x => x.Support.Id, StringComparer.Ordinal).ToList();
    }

    private static void MergeEffective(Dictionary<string, EffectiveSupport> map, EffectiveSupport candidate)
    {
        if (!map.TryGetValue(candidate.Support.Id, out EffectiveSupport? current)
            || candidate.Level > current.Level
            || (candidate.Level == current.Level && candidate.EffectiveCoverage > current.EffectiveCoverage))
        {
            map[candidate.Support.Id] = candidate;
        }
    }

    private static MultistrikeResult CalculateCore(
        BuildAffixList affixList,
        Skill? selectedSkill,
        int selectedSkillLevel,
        IReadOnlyList<EffectiveSupport> effectiveSupports,
        HeroTraitSnapshot? heroTraits,
        LayerStateSnapshot? layerStates = null,
        SkillInnateAffixResult? skillInnate = null,
        double slashChanceTotal = 0)
    {
        ArgumentNullException.ThrowIfNull(affixList);
        bool eligible = selectedSkill is { Kind: SkillKind.Active }
            && selectedSkill.HasTag("攻击")
            && !selectedSkill.HasTag("位移")
            && !selectedSkill.HasTag("引导")
            && !selectedSkill.HasTag("哨卫");
        if (!eligible)
        {
            return new MultistrikeResult(false, false, 0, 0, 0, 0, 1, 1, 1, 1, 1, 0, 0, 1,
                Array.Empty<StatAffixContribution>());
        }

        var contributions = new List<StatAffixContribution>();
        double chance = 0;
        double increment = 0;
        double extraIncrement = 0;
        double initialBonus = 0;
        double maxCapBonus = 0;
        double attackSpeed = 0;

        foreach (EffectiveSupport entry in effectiveSupports)
        {
            Skill support = entry.Support;
            if (!SkillSupportRules.CanSupport(selectedSkill!, support))
            {
                continue;
            }

            int level = Math.Max(1, entry.Level);
            ParseText(entry.DisplayTitle, support.TextAt(level), contributions, true,
                ref chance, ref increment, ref extraIncrement, ref initialBonus, ref maxCapBonus, ref attackSpeed);
        }

        ParseText($"技能 · {selectedSkill!.Name}", selectedSkill.TextAt(selectedSkillLevel), contributions, true,
            ref chance, ref increment, ref extraIncrement, ref initialBonus, ref maxCapBonus, ref attackSpeed);

        foreach (BuildAffixGroup group in affixList.Groups)
        {
            if (BuildAffixListBuilder.IsHeroTraitGroup(group))
            {
                continue;
            }

            foreach (BuildAffixLine line in group.Lines)
            {
                if (line.IsEmpty || !line.IncludeInCalculation || string.IsNullOrWhiteSpace(line.EffectiveCalculationText))
                {
                    continue;
                }

                ParseText($"{group.SourceTab} · {line.Name}", line.EffectiveCalculationText, contributions, false,
                    ref chance, ref increment, ref extraIncrement, ref initialBonus, ref maxCapBonus, ref attackSpeed);
            }
        }

        // 第七批（2027-01-01）技能自带条件行：
        // ①「每 +1% 斩击几率，该技能连续攻击伤害额外递增 N%」→ 按「斩击几率」行总值折算为连续攻击伤害额外递增（同源加算）；
        // ②「连续攻击中，每攻击一次，该技能 +N% 攻击速度」→ 按连续攻击最大计数（ceil(几率/100) + 1 + 上限加成）层数折算。
        if (skillInnate is not null)
        {
            double perSlash = skillInnate.Sum(SkillInnateEffect.ExtraIncrementPerSlashChance);
            if (perSlash != 0)
            {
                double slashBase = Math.Max(0, slashChanceTotal);
                double slashAdd = perSlash * slashBase;
                if (slashAdd != 0)
                {
                    extraIncrement += slashAdd;
                    contributions.Add(Make("技能", skillInnate.SkillName, "斩击几率转额外递增",
                        $"每 +1% 斩击几率，该技能连续攻击伤害额外递增 {NumText(perSlash)}%；斩击几率合计 {NumText(slashBase)}% → 额外递增 +{NumText(slashAdd)}%",
                        StatAffixContributionKind.Percent, slashAdd, "斩击几率转额外递增"));
                }
            }

            double perAttack = skillInnate.Sum(SkillInnateEffect.AttackSpeedPerContinuousAttack);
            if (perAttack != 0 && chance > 0)
            {
                double maxLayer = Math.Max(1, Math.Ceiling(Math.Max(0, chance) / 100.0) + 1 + Math.Max(0, maxCapBonus));
                double speedAdd = perAttack * maxLayer;
                if (speedAdd != 0)
                {
                    attackSpeed += speedAdd;
                    contributions.Add(Make("技能", skillInnate.SkillName, "连续攻击每击攻速",
                        $"连续攻击中，每攻击一次 +{NumText(perAttack)}% 攻击速度；按最大连续攻击计数 {NumText(maxLayer)} 层 → +{NumText(speedAdd)}%",
                        StatAffixContributionKind.Percent, speedAdd, "连续攻击每击攻速"));
                }
            }
        }

        // 状态「入定」（2027-01-01）：每层连续攻击伤害递增 +10%（上限 5 层），与「连续攻击伤害递增」词缀同池相加。
        LayerStateSnapshot layerStatesEffective = layerStates ?? LayerStateSnapshot.None;
        if (layerStatesEffective.MeditationMultistrikeIncrementPercent > 0)
        {
            double meditationIncrement = layerStatesEffective.MeditationMultistrikeIncrementPercent;
            increment += meditationIncrement;
            contributions.Add(Make("配置项", "入定", "入定", $"每层连续攻击伤害递增 +{NumText(LayerStateSnapshot.MeditationMultistrikeIncrementPerStackPercent)}%（{layerStatesEffective.MeditationEffectiveStacks} 层）",
                StatAffixContributionKind.Percent, meditationIncrement, "入定"));
        }

        // 猫1 特性增量：嬉戏额外攻速 / 猫爪无影额外递增 / 猫爪连弹初始计数 / 追猎满层。
        if (heroTraits?.IsWindStalker == true)
        {
            WindStalkerValues cat = WindStalkerTraitCalculator.Evaluate(heroTraits);
            attackSpeed += cat.PlayAttackSpeedPercent;
            extraIncrement += cat.CatClawExtraIncrementPercent;
            initialBonus += WindStalkerTraitCalculator.ResolveInitialCountBonus(heroTraits);
            if (cat.PlayAttackSpeedPercent > 0)
            {
                contributions.Add(Make("角色", "猫1特性", "嬉戏", $"额外 +{NumText(cat.PlayAttackSpeedPercent)}% 攻击速度", StatAffixContributionKind.Percent, cat.PlayAttackSpeedPercent, "嬉戏攻速"));
            }

            if (cat.CatClawExtraIncrementPercent > 0)
            {
                contributions.Add(Make("角色", "猫1特性", "猫爪无影", $"连续攻击伤害额外递增 +{NumText(cat.CatClawExtraIncrementPercent)}%", StatAffixContributionKind.Percent, cat.CatClawExtraIncrementPercent, "猫爪无影"));
            }

            if (WindStalkerTraitCalculator.ResolveInitialCountBonus(heroTraits) > 0)
            {
                contributions.Add(Make("角色", "猫1特性", "猫爪连弹", $"每 3 层追猎 +1 初始连续攻击计数（满层 {NumText(cat.StalkerLayers)} 层 → +{NumText(WindStalkerTraitCalculator.ResolveInitialCountBonus(heroTraits))}）", StatAffixContributionKind.Flat, WindStalkerTraitCalculator.ResolveInitialCountBonus(heroTraits), "猫爪连弹初始计数"));
            }
        }

        double huntingUptime = 0;
        WindStalkerValues catValues = heroTraits?.IsWindStalker == true ? WindStalkerTraitCalculator.Evaluate(heroTraits) : WindStalkerValues.Inactive;
        if (catValues.HasRevival)
        {
            huntingUptime = catValues.HuntingInstinctUptimePercent / 100.0;
        }

        MultistrikeEvaluation inactive = Evaluate(chance, increment, extraIncrement, initialBonus, maxCapBonus, attackSpeed, maxCountAttackBonusPercent: 0);
        MultistrikeEvaluation effective = inactive;
        if (huntingUptime > 0)
        {
            MultistrikeEvaluation active = Evaluate(chance, increment, extraIncrement, initialBonus + 1, maxCapBonus + 1, attackSpeed,
                maxCountAttackBonusPercent: WindStalkerTraitCalculator.HuntingInstinctMaxAttackDamagePercent);
            effective = new MultistrikeEvaluation(
                active.ChancePercent,
                active.MaxCount,
                active.InitialCount,
                active.AverageAttacksPerUse,
                Blend(inactive.AverageCountFactor, active.AverageCountFactor, huntingUptime),
                Blend(inactive.MaxCountFactor, active.MaxCountFactor, huntingUptime),
                active.AttackSpeedPercent,
                Blend(inactive.DamageMultiplier, active.DamageMultiplier, huntingUptime))
            {
                EffectiveIncrementPercent = active.EffectiveIncrementPercent,
            };
        }

        if (huntingUptime > 0)
        {
            contributions.Add(Make("角色", "追忆复苏", "猫咪的彻夜游猎", $"狩猎本能覆盖率 {NumText(huntingUptime * 100)}%（5 层游兴 + 30 秒狩猎本能循环）", StatAffixContributionKind.Percent, huntingUptime * 100, "狩猎本能覆盖率"));
        }

        return new MultistrikeResult(
            true,
            chance > 0,
            effective.ChancePercent,
            increment,
            extraIncrement,
            effective.EffectiveIncrementPercent,
            effective.InitialCount,
            effective.MaxCount,
            effective.AverageAttacksPerUse,
            effective.AverageCountFactor,
            effective.MaxCountFactor,
            effective.AttackSpeedPercent,
            huntingUptime * 100,
            effective.DamageMultiplier,
            contributions);
    }

    public static StatAffixResult BuildRow(MultistrikeResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (!result.IsEligible)
        {
            return new StatAffixResult(CalcAffixStatRow.Multistrike, "连续攻击", "--", 0, 0, 0, 1,
                "连续攻击", "--", "攻击技能才可触发连续攻击", "连续攻击", string.Empty, string.Empty,
                "当前结果", string.Empty, string.Empty, "连续攻击", "当前技能不可连续攻击",
                "位移 / 引导 / 哨卫技能无法连续攻击。", "当前技能不可连续攻击。", Array.Empty<StatAffixContribution>());
        }

        string value = result.HasContinuousAttack
            ? $"几率 {NumText(result.ChancePercent)}% · 最大计数 {NumText(result.MaxCount)} · 平均 {NumText(result.AverageAttacksPerUse)} 次 · 伤害 ×{NumText(result.AverageCountFactor)}"
            : "0% · 无连续攻击";
        return new StatAffixResult(
            CalcAffixStatRow.Multistrike,
            "连续攻击",
            value,
            result.DamageMultiplier,
            1,
            result.ChancePercent,
            result.DamageMultiplier,
            "连续攻击几率",
            $"{NumText(result.ChancePercent)}%",
            "连续攻击几率 = 技能 / 辅助 / 词缀 / 特性提供几率之和；超过 100% 每 100% 多一次额外攻击，不足 100% 按几率折算；连续攻击时默认 +20% 攻击速度（普通提高，计入「攻击速度加成」，不提供频率倍率）。",
            "最大连续攻击计数",
            "ceil(几率/100) + 1 + 上限加成",
            $"{NumText(result.MaxCount)}",
            "连续攻击伤害递增",
            "基础递增 ×（1 + 额外递增%）",
            $"基础 {NumText(result.DamageIncrementPercent)}% / 额外 {NumText(result.ExtraIncrementPercent)}% → 有效 {NumText(result.EffectiveIncrementPercent)}%",
            "当前结果",
            $"平均伤害倍率 ×{NumText(result.AverageCountFactor)}；每轮平均 {NumText(result.AverageAttacksPerUse)} 次攻击；综合倍率 ×{NumText(result.DamageMultiplier)}",
            "连续攻击综合倍率 = 平均每轮攻击次数 × 平均计数伤害倍率（不提供频率倍率）；连续攻击默认 +20% 攻击速度作为普通提高计入「每秒攻击速度」行；持续资源不足 / 移动 / 使用其他技能会中断，猫1 追猎期间计数不中断。",
            "当前技能 / 辅助 / 词缀没有连续攻击几率。",
            result.Contributions);
    }

    private static MultistrikeEvaluation Evaluate(
        double chance,
        double increment,
        double extraIncrement,
        double initialBonus,
        double maxCapBonus,
        double attackSpeed,
        double maxCountAttackBonusPercent)
    {
        chance = Math.Max(0, chance);
        double maxCount = chance > 0
            ? Math.Max(1, Math.Ceiling(chance / 100.0) + 1 + Math.Max(0, maxCapBonus))
            : 1;
        double initial = Math.Clamp(1 + initialBonus, 1, maxCount);
        double averageAttacks = chance > 0 ? 1 + chance / 100.0 : 1;
        double effectiveIncrement = increment * (1 + extraIncrement / 100.0);
        double sum = 0;
        double maxFactor = 1 + effectiveIncrement * (maxCount - 1) / 100.0;
        int first = (int)Math.Floor(initial);
        int max = (int)Math.Floor(maxCount);
        int count = 0;
        for (int c = first; c <= max; c++)
        {
            double f = 1 + effectiveIncrement * (c - 1) / 100.0;
            if (c == max)
            {
                f *= 1 + maxCountAttackBonusPercent / 100.0;
            }

            sum += f;
            count++;
        }

        double avgFactor = count > 0 ? sum / count : 1;
        double speed = chance > 0 ? 20 + attackSpeed : attackSpeed;
        // 连续攻击的 +20%（及额外连续攻击攻速）是普通攻击速度提高，已注入「每秒攻击速度」行；
        // 这里只保留「平均每轮攻击次数 × 平均计数伤害倍率」，不再额外乘频率倍率，避免重复计算。
        double damageMultiplier = averageAttacks * avgFactor;
        return new MultistrikeEvaluation(chance, maxCount, initial, averageAttacks, avgFactor, maxFactor, speed, damageMultiplier)
        {
            EffectiveIncrementPercent = effectiveIncrement,
        };
    }

    private static void ParseText(
        string source,
        string text,
        List<StatAffixContribution> contributions,
        bool allowSkillText,
        ref double chance,
        ref double increment,
        ref double extraIncrement,
        ref double initialBonus,
        ref double maxCapBonus,
        ref double attackSpeed)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        foreach (string raw in text.Split('\n'))
        {
            string segment = raw.Trim();
            if (segment.Length == 0)
            {
                continue;
            }

            if (!allowSkillText && !BuildAffixEligible(segment))
            {
                continue;
            }

            // 第七批（2027-01-01）：技能自带条件行不按固定值解析，改由 SkillInnateEffect 按条件值折算：
            // 「每 +1% 斩击几率，该技能连续攻击伤害额外递增 N%」（按「斩击几率」行总值）与
            // 「连续攻击中，每攻击一次，该技能 +N% 攻击速度」（按连续攻击最大计数层数）。
            if (segment.Contains("斩击几率", StringComparison.Ordinal)
                && segment.Contains("连续攻击伤害额外递增", StringComparison.Ordinal))
            {
                continue;
            }

            if (segment.Contains("每攻击一次", StringComparison.Ordinal)
                && segment.Contains("攻击速度", StringComparison.Ordinal))
            {
                continue;
            }

            foreach (Match m in ChanceRegex.Matches(segment))
            {
                double v = ParseValue(m);
                if (v == 0) continue;
                chance += v;
                contributions.Add(Make("角色", source, "连续攻击几率", segment, StatAffixContributionKind.Percent, v, "连续攻击几率"));
            }

            foreach (Match m in TriggerChanceRegex.Matches(segment))
            {
                double v = ParseValue(m);
                if (v == 0) continue;
                chance += v;
                contributions.Add(Make("角色", source, "连续攻击几率", segment, StatAffixContributionKind.Percent, v, "连续攻击几率"));
            }

            foreach (Match m in IncrementRegex.Matches(segment))
            {
                double v = ParseValue(m);
                if (v == 0) continue;
                increment += v;
                contributions.Add(Make("角色", source, "连续攻击伤害递增", segment, StatAffixContributionKind.Percent, v, "连续攻击伤害递增"));
            }

            foreach (Match m in ExtraIncrementRegex.Matches(segment))
            {
                double v = ParseValue(m);
                if (v == 0) continue;
                extraIncrement += v;
                contributions.Add(Make("角色", source, "连续攻击伤害额外递增", segment, StatAffixContributionKind.Percent, v, "连续攻击伤害额外递增"));
            }

            foreach (Match m in InitialCountRegex.Matches(segment))
            {
                double v = ParseValue(m);
                if (v == 0) continue;
                initialBonus += v;
                contributions.Add(Make("角色", source, "初始连续攻击计数", segment, StatAffixContributionKind.Flat, v, "初始连续攻击计数"));
            }

            foreach (Match m in MaxCountCapRegex.Matches(segment))
            {
                double v = ParseValue(m);
                if (v == 0) continue;
                maxCapBonus += v;
                contributions.Add(Make("角色", source, "连续攻击最大计数上限", segment, StatAffixContributionKind.Flat, v, "连续攻击最大计数上限"));
            }

            foreach (Match m in AttackSpeedRegex.Matches(segment))
            {
                double v = ParseValue(m);
                if (v == 0) continue;
                attackSpeed += v;
                contributions.Add(Make("角色", source, "连续攻击攻击速度", segment, StatAffixContributionKind.Percent, v, "连续攻击时攻击速度"));
            }
        }
    }

    private static bool BuildAffixEligible(string segment)
        => !segment.Contains("召唤物", StringComparison.Ordinal)
            && !segment.Contains("魔灵", StringComparison.Ordinal)
            && !segment.Contains("智械", StringComparison.Ordinal)
            && !segment.Contains("哨卫", StringComparison.Ordinal)
            && !segment.Contains("幻影", StringComparison.Ordinal)
            && !segment.Contains("宠物", StringComparison.Ordinal)
            && !segment.Contains("每", StringComparison.Ordinal)
            && !segment.Contains("最近", StringComparison.Ordinal)
            && !segment.Contains("如果", StringComparison.Ordinal);

    private static StatAffixContribution Make(string sourceTab, string itemTitle, string affixName, string text,
        StatAffixContributionKind kind, double value, string label)
        => new(sourceTab, itemTitle, "连续攻击", "—", string.Empty, affixName, text, kind, value, 1, CustomLabel: label);

    private static double Blend(double a, double b, double t) => a * (1 - t) + b * t;

    private static double ParseValue(Match m)
    {
        string txt = m.Groups["hi"].Success ? m.Groups["hi"].Value : m.Groups["num"].Value;
        if (!double.TryParse(txt, NumberStyles.Float, CultureInfo.InvariantCulture, out double v))
        {
            return 0;
        }

        return m.Groups["outer"].Success && m.Groups["outer"].Value == "-" ? -Math.Abs(v) : v;
    }

    private static string NumText(double value) => Math.Abs(value) < 1e-9 ? "0" : value.ToString("0.##", CultureInfo.InvariantCulture);

    private sealed record MultistrikeEvaluation(
        double ChancePercent,
        double MaxCount,
        double InitialCount,
        double AverageAttacksPerUse,
        double AverageCountFactor,
        double MaxCountFactor,
        double AttackSpeedPercent,
        double DamageMultiplier)
    {
        public double EffectiveIncrementPercent { get; init; } = 0;
    }
}
