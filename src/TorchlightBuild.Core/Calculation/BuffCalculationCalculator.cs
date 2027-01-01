using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Calculation;

/// <summary>「增益」计算模式的一行结果（包含明细贡献，供计算页与明细弹窗共用）。</summary>
public sealed record BuffCalculationResult(
    StatAffixResult ChargePoints,
    StatAffixResult Duration,
    StatAffixResult Cooldown,
    StatAffixResult LifeRegenPerSecond,
    StatAffixResult ManaRegenPerSecond)
{
    public IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> ToRows() => new Dictionary<CalcAffixStatRow, StatAffixResult>
    {
        [CalcAffixStatRow.BuffChargePoints] = ChargePoints,
        [CalcAffixStatRow.BuffDuration] = Duration,
        [CalcAffixStatRow.BuffCooldown] = Cooldown,
        [CalcAffixStatRow.BuffLifeRegenPerSecond] = LifeRegenPerSecond,
        [CalcAffixStatRow.BuffManaRegenPerSecond] = ManaRegenPerSecond,
    };
}

/// <summary>
/// 增益计算模式（战吼 / 激发 / 防护 / 诅咒 / 光环 / 魔灵 / 灵药）：
/// 充能点数、持续时间、冷却时间、每秒恢复生命 / 魔力回复。
/// 只依赖不可变输入快照，可在后台线程执行。
/// </summary>
public static class BuffCalculationCalculator
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);
    private const string NumToken = @"(?:\d+(?:\.\d+)?|\(\s*\d+(?:\.\d+)?\s*[-~–—]\s*\d+(?:\.\d+)?\s*\))";

    private static readonly Regex DurationRegex = new(
        @"持续\s*(?<sec>\d+(?:\.\d+)?)\s*秒|在\s*(?<sec2>\d+(?:\.\d+)?)\s*秒内回复",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex CooldownTextRegex = new(
        @"冷却时间\s*(?<sec>\d+(?:\.\d+)?)\s*秒|冷却\s*(?<sec2>\d+(?:\.\d+)?)\s*秒",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex SupportChargePointsRegex = new(
        @"被辅助技能\s*\+?\s*(?<n>\d+)\s*充能点数上限",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex SupportDurationRegex = new(
        @"被辅助技能\s*(?<extra>额外\s*)?(?:(?<sign>[+-])\s*)?(?<pct>\d+(?:\.\d+)?)\s*%\s*持续时间(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex SupportCooldownRecoveryRegex = new(
        @"被辅助技能\s*(?<extra>额外\s*)?(?:(?<sign>[+-])\s*)?(?<pct>\d+(?:\.\d+)?)\s*%\s*冷却回复速度",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex SupportCooldownOverrideRegex = new(
        @"被辅助技能的冷却时间改变为\s*(?<sec>\d+(?:\.\d+)?)\s*秒",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>「在 N 秒内回复 X% 最大生命/最大魔力」与「N 秒内回复 X 生命/魔力」。</summary>
    private static readonly Regex HealRegex = new(
        @"(?:在\s*)?(?<sec>\d+(?:\.\d+)?)\s*秒内回复\s*(?:(?<pct>\d+(?:\.\d+)?)\s*%\s*最大(?<targetPct>生命和最大魔力|生命|魔力)|(?<flat>\d+(?:\.\d+)?)\s*(?:点)?\s*(?<targetFlat>最大生命和最大魔力|生命和魔力|生命|魔力))",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    public static BuffCalculationResult Calculate(
        BuildAffixList list,
        Skill? skill,
        int skillLevel,
        IReadOnlyList<(Skill Support, int Level)>? effectiveSupports,
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats,
        double maxLife,
        double maxMana)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(stats);

        string skillText = skill is null
            ? string.Empty
            : string.IsNullOrWhiteSpace(skill.TextAt(skillLevel))
                ? (string.IsNullOrWhiteSpace(skill.DetailsText) ? skill.SimpleText : skill.DetailsText)
                : skill.TextAt(skillLevel);
        var supportTexts = new List<(Skill Support, int Level, string Text)>();
        if (effectiveSupports is not null)
        {
            foreach ((Skill support, int level) in effectiveSupports)
            {
                supportTexts.Add((support, level, support.TextAt(Math.Max(1, level))));
            }
        }

        var contributions = new List<StatAffixContribution>();
        // 「回复技能 +N% 回复效果 / 回复时间」：仅对带「回复」标签的技能生效（回复效果与灵药技能效果加算；回复时间与技能效果持续时间加算）。
        ReplySkillAffixValues replyAffix = ReplySkillAffixResolver.ResolveForSkill(list, skill);

        // 1) 充能点数：默认 1 + 词缀「充能点数上限」增量 + 辅助技能「被辅助技能 +N 充能点数上限」
        double affixChargeBonus = stats.TryGetValue(CalcAffixStatRow.ChargePointCap, out StatAffixResult? capRow)
            ? capRow.ResultValue - 1.0
            : 0.0;
        if (capRow is not null)
        {
            contributions.AddRange(capRow.Contributions);
        }

        double supportChargeBonus = 0;
        foreach ((Skill support, int level, string text) in supportTexts)
        {
            foreach (Match m in SupportChargePointsRegex.Matches(text))
            {
                double n = ParseDouble(m.Groups["n"].Value);
                if (n <= 0) continue;
                supportChargeBonus += n;
                contributions.Add(new StatAffixContribution(
                    "技能", $"辅助 · {support.Name}", "辅助", "辅助效果", $"Lv.{level}",
                    support.Name, m.Value.Trim(), StatAffixContributionKind.Flat, n, 1, "充能点数"));
            }
        }
        double chargePoints = Math.Max(0, 1 + affixChargeBonus + supportChargeBonus);
        StatAffixResult chargeRow = MakeRow(
            CalcAffixStatRow.BuffChargePoints, "充能点数", Num(chargePoints), chargePoints,
            "基础充能点数", "1", "默认 1 点充能点数",
            "词缀充能点数上限增量", "通用与类型限定「+N 充能点数上限」词缀合计", Signed(affixChargeBonus) + " 点",
            "辅助技能充能点数", "辅助技能「被辅助技能 +N 充能点数上限」合计", Signed(supportChargeBonus) + " 点",
            "最终充能点数", "默认 1 + 词缀「充能点数上限」增量 + 辅助技能「被辅助技能 +N 充能点数上限」",
            "充能点数 = 1 + 词缀「+N 充能点数上限」+ 辅助技能「被辅助技能 +N 充能点数上限」（区间取上限、天赋按投入点数放大）；计入当前所选技能的辅助技能。",
            contributions);

        // 2) 持续时间：技能描述 ×（1 + 通用技能效果持续时间净增益%）× 辅助技能额外持续时间乘区
        double baseDuration = ParseFirstDuration(skillText);
        double durationNetPct = stats.TryGetValue(CalcAffixStatRow.SkillEffectDuration, out StatAffixResult? sedRow)
            ? sedRow.ResultValue
            : 0;
        double supportDurationNormalPct = 0;
        double supportDurationExtraFactor = 1.0;
        var durationContribs = sedRow is not null ? new List<StatAffixContribution>(sedRow.Contributions) : new List<StatAffixContribution>();
        if (replyAffix.TimeContributions.Count > 0)
        {
            // 回复时间与「技能效果持续时间」词缀加算（仅回复标签技能）。
            durationContribs.AddRange(replyAffix.TimeContributions);
        }
        foreach ((Skill support, int level, string text) in supportTexts)
        {
            foreach (string raw in text.Split('\n'))
            {
                foreach (Match m in SupportDurationRegex.Matches(raw.Trim()))
                {
                    double val = ParseDouble(m.Groups["pct"].Value);
                    if (m.Groups["sign"].Value == "-") val = -Math.Abs(val);
                    bool isExtra = m.Groups["extra"].Success;
                    if (isExtra) supportDurationExtraFactor *= Math.Max(0, 1 + val / 100.0);
                    else supportDurationNormalPct += val;
                    durationContribs.Add(new StatAffixContribution(
                        "技能", $"辅助 · {support.Name}", "辅助", "辅助效果", $"Lv.{level}",
                        support.Name, raw.Trim(),
                        isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, val, 1, "持续时间"));
                }
            }
        }
        double actualDuration = baseDuration * Math.Max(0, 1 + (durationNetPct + replyAffix.TimePercent + supportDurationNormalPct) / 100.0) * supportDurationExtraFactor;
        StatAffixResult durationRow = MakeRow(
            CalcAffixStatRow.BuffDuration, "持续时间", FormatSeconds(actualDuration), actualDuration,
            "技能基础持续时间", FormatSeconds(baseDuration), "取技能描述中的「持续 N 秒」或「在 N 秒内回复」",
            "词缀技能效果持续时间", "通用「技能效果持续时间」净增益 +「回复技能回复时间」", Signed(durationNetPct + replyAffix.TimePercent) + "%",
            "辅助技能持续时间", "辅助技能「被辅助技能 ±N% 持续时间」", Signed(supportDurationNormalPct) + "%" + (supportDurationExtraFactor != 1 ? $"，额外乘区 ×{supportDurationExtraFactor:0.###}" : string.Empty),
            "实际持续时间", "技能基础持续时间 × (1 + 持续时间修正%) × 辅助额外乘区",
            "持续时间 = 技能描述基础持续时间 × (1 +「技能效果持续时间」净增益% + 回复技能「回复时间」% + 辅助技能「被辅助技能 ±N% 持续时间」普通合计) × 辅助技能「被辅助技能额外 ±N% 持续时间」独立乘区；「回复技能回复时间」仅对带「回复」标签的技能生效。",
            durationContribs);

        // 3) 冷却时间：技能描述冷却时间 ÷（1 + 冷却回复速度净增益% + 辅助技能冷却回复速度）
        double baseCooldown = ParseBaseCooldown(skill, skillText);
        double overrideCooldown = -1;
        double cdRecoveryNetPct = stats.TryGetValue(CalcAffixStatRow.CooldownRecoverySpeed, out StatAffixResult? cdRow)
            ? cdRow.ResultValue
            : 0;
        StatAffixResult? wcRow = null;
        double warcryCdPct = skill is not null && skill.HasTag("战吼")
            && stats.TryGetValue(CalcAffixStatRow.WarcryCooldownRecoverySpeed, out wcRow)
                ? wcRow.ResultValue : 0;
        double supportCdPct = 0;
        double supportCdExtraFactor = 1.0;
        var cdContribs = new List<StatAffixContribution>();
        if (cdRow is not null) cdContribs.AddRange(cdRow.Contributions);
        if (wcRow is not null) cdContribs.AddRange(wcRow.Contributions);
        foreach ((Skill support, int level, string text) in supportTexts)
        {
            foreach (string raw in text.Split('\n'))
            {
                string s = raw.Trim();
                Match ov = SupportCooldownOverrideRegex.Match(s);
                if (ov.Success) overrideCooldown = ParseDouble(ov.Groups["sec"].Value);
                foreach (Match m in SupportCooldownRecoveryRegex.Matches(s))
                {
                    double val = ParseDouble(m.Groups["pct"].Value);
                    if (m.Groups["sign"].Value == "-") val = -Math.Abs(val);
                    bool isExtra = m.Groups["extra"].Success;
                    if (isExtra) supportCdExtraFactor *= Math.Max(0, 1 + val / 100.0);
                    else supportCdPct += val;
                    cdContribs.Add(new StatAffixContribution(
                        "技能", $"辅助 · {support.Name}", "辅助", "辅助效果", $"Lv.{level}",
                        support.Name, s,
                        isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, val, 1, "冷却回复速度"));
                }
            }
        }
        double effectiveBaseCooldown = overrideCooldown >= 0 ? overrideCooldown : baseCooldown;
        double recoveryFactor = Math.Max(0.0001, 1 + (cdRecoveryNetPct + warcryCdPct + supportCdPct) / 100.0) * supportCdExtraFactor;
        double actualCooldown = effectiveBaseCooldown / recoveryFactor;
        StatAffixResult cooldownRow = MakeRow(
            CalcAffixStatRow.BuffCooldown, "冷却时间", FormatSeconds(actualCooldown), actualCooldown,
            "技能基础冷却时间", FormatSeconds(effectiveBaseCooldown), "取技能卡片「冷却时间」或描述中的冷却秒数（辅助技能「冷却时间改变为 N 秒」优先）",
            "冷却回复速度", "通用 + 战吼 + 辅助冷却回复速度普通合计", Signed(cdRecoveryNetPct + warcryCdPct + supportCdPct) + "%",
            "额外冷却回复乘区", "辅助技能「额外冷却回复速度」独立乘区", "×" + supportCdExtraFactor.ToString("0.###", CultureInfo.InvariantCulture),
            "实际冷却时间", "技能基础冷却时间 ÷ (1 + 冷却回复速度%) ÷ 额外乘区",
            "冷却时间 = 技能描述基础冷却时间 ÷ [(1 + 冷却回复速度净增益% + 战吼技能冷却回复速度% + 辅助技能冷却回复速度%) × 辅助额外冷却回复乘区]。",
            cdContribs);

        // 4) 每秒恢复生命 / 每秒魔力回复：技能描述的回复 ÷ 技能实际持续时间 × 灵药技能效果（回复技能额外加算「回复效果」）
        double elixirNetPct = 0;
        if (skill is not null && skill.HasTag("灵药")
            && stats.TryGetValue(CalcAffixStatRow.ElixirSkillEffect, out StatAffixResult? elixirRow))
        {
            elixirNetPct = elixirRow.ResultValue;
        }
        double elixirFactor = Math.Max(0, 1 + (elixirNetPct + replyAffix.EffectPercent) / 100.0);
        double denom = actualDuration > 1e-9 ? actualDuration : 1.0;
        double healLife = 0, healMana = 0;
        var lifeHealContribs = new List<StatAffixContribution>();
        var manaHealContribs = new List<StatAffixContribution>();
        if (skill is not null && !string.IsNullOrWhiteSpace(skillText))
        {
            foreach (Match m in HealRegex.Matches(skillText))
            {
                string desc = m.Value.Trim();
                if (m.Groups["pct"].Success)
                {
                    double pct = ParseDouble(m.Groups["pct"].Value);
                    string target = m.Groups["targetPct"].Value;
                    if (target.Contains("生命"))
                    {
                        double amount = maxLife * pct / 100.0;
                        healLife += amount;
                        lifeHealContribs.Add(new StatAffixContribution("技能", skill.Name, skill.Kind.ToString(), "描述回复", $"Lv.{skillLevel}", skill.Name, desc, StatAffixContributionKind.Flat, amount, 1, "描述生命回复"));
                    }
                    if (target.Contains("魔力"))
                    {
                        double amount = maxMana * pct / 100.0;
                        healMana += amount;
                        manaHealContribs.Add(new StatAffixContribution("技能", skill.Name, skill.Kind.ToString(), "描述回复", $"Lv.{skillLevel}", skill.Name, desc, StatAffixContributionKind.Flat, amount, 1, "描述魔力回复"));
                    }
                }
                else if (m.Groups["flat"].Success)
                {
                    double flat = ParseDouble(m.Groups["flat"].Value);
                    string target = m.Groups["targetFlat"].Value;
                    if (target.Contains("生命"))
                    {
                        healLife += flat;
                        lifeHealContribs.Add(new StatAffixContribution("技能", skill.Name, skill.Kind.ToString(), "描述回复", $"Lv.{skillLevel}", skill.Name, desc, StatAffixContributionKind.Flat, flat, 1, "描述生命回复"));
                    }
                    if (target.Contains("魔力"))
                    {
                        healMana += flat;
                        manaHealContribs.Add(new StatAffixContribution("技能", skill.Name, skill.Kind.ToString(), "描述回复", $"Lv.{skillLevel}", skill.Name, desc, StatAffixContributionKind.Flat, flat, 1, "描述魔力回复"));
                    }
                }
            }
        }
        double lifePerSecond = healLife / denom * elixirFactor;
        double manaPerSecond = healMana / denom * elixirFactor;
        if (replyAffix.EffectContributions.Count > 0)
        {
            lifeHealContribs.AddRange(replyAffix.EffectContributions);
            manaHealContribs.AddRange(replyAffix.EffectContributions);
        }
        string healHint = "每秒恢复 = 技能描述回复总量 ÷ 技能实际持续时间 × 灵药技能效果（回复技能再加算「回复技能回复效果」；灵药持续时间缩短会提高每秒回复；灵药技能效果为 (100% + 词缀净增益) 倍）";
        StatAffixResult lifeRegenRow = MakeRow(
            CalcAffixStatRow.BuffLifeRegenPerSecond, "每秒恢复生命", Num(lifePerSecond) + "/秒", lifePerSecond,
            "技能描述回复总量", Num(healLife), "按技能当前等级描述「在 N 秒内回复 X 生命 / X% 最大生命」合计",
            "实际持续时间", "技能实际持续时间（秒）", FormatSeconds(actualDuration),
            "灵药技能效果乘区", "仅灵药技能计入「灵药技能效果」", "×" + elixirFactor.ToString("0.###", CultureInfo.InvariantCulture),
            "每秒恢复生命", "描述回复总量 ÷ 实际持续时间 × 灵药技能效果", healHint, lifeHealContribs);
        StatAffixResult manaRegenRow = MakeRow(
            CalcAffixStatRow.BuffManaRegenPerSecond, "每秒魔力回复", Num(manaPerSecond) + "/秒", manaPerSecond,
            "技能描述回复总量", Num(healMana), "按技能当前等级描述「在 N 秒内回复 X 魔力 / X% 最大魔力」合计",
            "实际持续时间", "技能实际持续时间（秒）", FormatSeconds(actualDuration),
            "灵药技能效果乘区", "仅灵药技能计入「灵药技能效果」", "×" + elixirFactor.ToString("0.###", CultureInfo.InvariantCulture),
            "每秒魔力回复", "描述回复总量 ÷ 实际持续时间 × 灵药技能效果", healHint, manaHealContribs);

        return new BuffCalculationResult(chargeRow, durationRow, cooldownRow, lifeRegenRow, manaRegenRow);
    }

    private static double ParseFirstDuration(string text)
    {
        Match m = DurationRegex.Match(text);
        if (!m.Success) return 0;
        return ParseDouble(m.Groups["sec"].Success ? m.Groups["sec"].Value : m.Groups["sec2"].Value);
    }

    private static double ParseBaseCooldown(Skill? skill, string text)
    {
        string? stat = skill?.Stat("冷却时间");
        if (!string.IsNullOrWhiteSpace(stat))
        {
            Match sm = Regex.Match(stat, @"(\d+(?:\.\d+)?)\s*秒");
            if (sm.Success) return ParseDouble(sm.Groups[1].Value);
        }
        Match m = CooldownTextRegex.Match(text);
        return m.Success ? ParseDouble(m.Groups["sec"].Success ? m.Groups["sec"].Value : m.Groups["sec2"].Value) : 0;
    }

    private static StatAffixResult MakeRow(
        CalcAffixStatRow row, string name, string valueText, double resultValue,
        string baseLabel, string baseValueText, string baseFormulaText,
        string flatLabel, string flatSubText, string flatTotalText,
        string percentLabel, string percentSubText, string percentTotalText,
        string resultLabel, string resultSubText, string formulaHint,
        IReadOnlyList<StatAffixContribution> contributions)
        => new(
            row, name, valueText, resultValue, 0, 0, 1,
            baseLabel, baseValueText, baseFormulaText,
            flatLabel, flatSubText, flatTotalText,
            percentLabel, percentSubText, percentTotalText,
            resultLabel, resultSubText, formulaHint,
            "当前词缀列表中暂无影响「" + name + "」的词缀。", contributions);

    private static double ParseDouble(string token)
        => double.TryParse(token.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0;

    private static string Num(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

    private static string Signed(double v) => (v >= 0 ? "+" : "") + Num(v);

    private static string FormatSeconds(double v)
        => v <= 1e-9 ? "0 秒" : Num(Math.Round(v, 2)) + " 秒";
}
