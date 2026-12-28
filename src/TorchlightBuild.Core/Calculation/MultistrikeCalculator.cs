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
/// 4) 连续攻击时默认 +20% 攻击速度；移动 / 使用其他技能会中断，猫1 追猎可防止计数中断；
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

    public static MultistrikeResult Calculate(
        BuildAffixList affixList,
        Skill? selectedSkill,
        int selectedSkillLevel,
        IReadOnlyList<(Skill Support, int Level)> supports,
        HeroTraitSnapshot? heroTraits)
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

        // 自带辅助：来自英雄特性与词缀列表文本；同名手动辅助无效。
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
                if (!line.IsEmpty && line.IncludeInCalculation && !string.IsNullOrWhiteSpace(line.Text))
                {
                    grantedTexts.Add(line.Text);
                }
            }
        }

        IReadOnlyList<GrantedSupport> granted = GrantedSupportResolver.Resolve(grantedTexts);
        var grantedById = granted.GroupBy(g => g.Support.Id, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Max(x => x.Level), StringComparer.Ordinal);

        foreach ((Skill support, int level) in supports)
        {
            if (!SkillSupportRules.CanSupport(selectedSkill!, support))
            {
                continue;
            }

            if (grantedById.ContainsKey(support.Id))
            {
                // 基础规则：自带同名辅助时，手动连接的同一辅助无效。
                continue;
            }

            ParseText($"辅助 · {support.Name}", support.TextAt(level), contributions, true,
                ref chance, ref increment, ref extraIncrement, ref initialBonus, ref maxCapBonus, ref attackSpeed);
        }

        foreach ((string id, int level) in grantedById)
        {
            if (SkillDatabase.Default.Find(id) is { } support)
            {
                ParseText($"自带辅助 · {support.Name}", support.TextAt(level), contributions, true,
                    ref chance, ref increment, ref extraIncrement, ref initialBonus, ref maxCapBonus, ref attackSpeed);
            }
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
                if (line.IsEmpty || !line.IncludeInCalculation || string.IsNullOrWhiteSpace(line.Text))
                {
                    continue;
                }

                ParseText($"{group.SourceTab} · {line.Name}", line.Text, contributions, false,
                    ref chance, ref increment, ref extraIncrement, ref initialBonus, ref maxCapBonus, ref attackSpeed);
            }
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
            "连续攻击几率 = 技能 / 辅助 / 词缀 / 特性提供几率之和；超过 100% 每 100% 多一次额外攻击，不足 100% 按几率折算；连续攻击时默认 +20% 攻击速度。",
            "最大连续攻击计数",
            "ceil(几率/100) + 1 + 上限加成",
            $"{NumText(result.MaxCount)}",
            "连续攻击伤害递增",
            "基础递增 ×（1 + 额外递增%）",
            $"基础 {NumText(result.DamageIncrementPercent)}% / 额外 {NumText(result.ExtraIncrementPercent)}% → 有效 {NumText(result.EffectiveIncrementPercent)}%",
            "当前结果",
            $"平均伤害倍率 ×{NumText(result.AverageCountFactor)}；每轮平均 {NumText(result.AverageAttacksPerUse)} 次攻击；综合倍率 ×{NumText(result.DamageMultiplier)}",
            "连续攻击综合倍率 = 平均每轮攻击次数 × 平均计数伤害倍率 ×（1 + 连续攻击攻速%）；默认连续攻击 +20% 攻击速度；持续资源不足 / 移动 / 使用其他技能会中断，猫1 追猎期间计数不中断。",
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
        double damageMultiplier = averageAttacks * avgFactor * (1 + speed / 100.0);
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
