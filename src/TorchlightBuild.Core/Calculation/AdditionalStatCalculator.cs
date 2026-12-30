using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Items;

namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 计算页补充行（2026-12-30 需求）：
/// 其他：击退距离 / 破击蓄能回复速度 / 斩击几率 / 诅咒效果 / 灵药每秒充能进度；
/// 生存：伤害优先抵扣魔力；
/// 召唤物：每秒统御值 / 强化技能使用几率 / 魔灵终极技能冷却回复速度 / 魔灵终极技能伤害 / 魔灵终极技能异常伤害。
/// </summary>
public static class AdditionalStatCalculator
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    private static Regex BuildPercentRegex(string label) => new(
        @"(?:(?<outer>[+-])\s*)?" + AffixStatCalculator.NumAlternation +
        @"\s*(?<pct>%)\s*(?<label>" + label + @")(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex KnockbackDistanceRegex = BuildPercentRegex(@"(?:[\u4e00-\u9fff]{0,8})?击退距离");
    private static readonly Regex BreakChargeRecoverySpeedRegex = BuildPercentRegex("破击蓄能回复速度");
    private static readonly Regex SlashChanceRegex = BuildPercentRegex("斩击几率");
    private static readonly Regex CurseEffectRegex = BuildPercentRegex("诅咒效果");
    private static readonly Regex ElixirChargeProgressRegex = new(
        @"灵药技能每秒获得\s*(?<val>" + AffixStatCalculator.NumAlternation + @")\s*充能进度",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex ManaDamagePriorityRegex = BuildPercentRegex("的伤害优先抵扣魔力");
    private static readonly Regex DominancePerSecondRegex = new(
        @"每秒统御值增加\s*(?<val>" + AffixStatCalculator.NumAlternation + @")\s*点",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex EnhancedSkillChanceRegex = new(
        @"魔灵\s*(?:(?<outer>[+-])\s*)?" + AffixStatCalculator.NumAlternation + @"\s*(?<pct>%)\s*强化技能使用几率",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex UltimateCooldownRegex = BuildPercentRegex("魔灵终极技能冷却回复速度");
    private static readonly Regex UltimateDamageRegex = new(
        @"(?<extra>额外\s*)?(?:(?<outer>[+-])\s*)?" + AffixStatCalculator.NumAlternation +
        @"\s*%\s*魔灵终极技能伤害和终极技能造成的异常伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex DeflectionCapRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + AffixStatCalculator.NumAlternation + @"\s*偏斜层数上限",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex DamageBufferRegex = BuildPercentRegex("受伤缓冲");
    private static readonly Regex AvoidDamageRegex = BuildPercentRegex("几率避免伤害");

    public static double CalculateAvoidDamagePercent(BuildAffixList list)
    {
        if (list is null) return 0;
        var contribs = new List<StatAffixContribution>();
        AffixStatCalculator.SegmentItem[] segments = AffixStatCalculator.MaterializeSegments(list);
        foreach (AffixStatCalculator.SegmentItem item in segments)
        {
            CollectAvoidDamagePercent(item, contribs);
        }
        return contribs.Sum(c => c.TotalValue);
    }

    public static IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> Calculate(
        BuildAffixList list,
        BlessingSnapshot? blessings = null,
        HeroTraitEffects? traitEffects = null,
        double blurAvoidDamagePercent = 0)
    {
        ArgumentNullException.ThrowIfNull(list);

        AffixStatCalculator.SegmentItem[] segments = AffixStatCalculator.MaterializeSegments(list, blessings, traitEffects);
        var knockback = new List<StatAffixContribution>();
        var breakCharge = new List<StatAffixContribution>();
        var slash = new List<StatAffixContribution>();
        var curse = new List<StatAffixContribution>();
        var elixir = new List<StatAffixContribution>();
        var manaPriority = new List<StatAffixContribution>();
        var dominance = new List<StatAffixContribution>();
        var enhanced = new List<StatAffixContribution>();
        var ultimateCd = new List<StatAffixContribution>();
        var ultimateDamage = new List<StatAffixContribution>();
        var deflectionCap = new List<StatAffixContribution>();
        var damageBuffer = new List<StatAffixContribution>();
        var avoidDamage = new List<StatAffixContribution>();

        foreach (AffixStatCalculator.SegmentItem item in segments)
        {
            CollectPercent(item, KnockbackDistanceRegex, knockback, "击退距离", excludeExtraKeywords: new[] { "每", "转化", "受到" });
            CollectPercent(item, BreakChargeRecoverySpeedRegex, breakCharge, "破击蓄能回复速度");
            CollectSumPercent(item, SlashChanceRegex, slash, "斩击几率");
            CollectPercent(item, CurseEffectRegex, curse, "诅咒效果", excludeExtraKeywords: new[] { "受到" });
            CollectFlatRange(item, ElixirChargeProgressRegex, elixir, "充能进度");
            CollectSumPercent(item, ManaDamagePriorityRegex, manaPriority, "优先抵扣魔力");
            CollectFlatRange(item, DominancePerSecondRegex, dominance, "每秒统御值");
            CollectSumPercent(item, EnhancedSkillChanceRegex, enhanced, "强化技能使用几率");
            CollectPercent(item, UltimateCooldownRegex, ultimateCd, "魔灵终极技能冷却回复速度");
            CollectUltimateDamage(item, ultimateDamage);
            CollectFlatRange(item, DeflectionCapRegex, deflectionCap, "偏斜层数上限");
            CollectDamageBuffer(item, damageBuffer);
            CollectAvoidDamagePercent(item, avoidDamage);
        }
        if (blurAvoidDamagePercent > 0)
        {
            avoidDamage.Add(new StatAffixContribution(
                "配置项", "角色状态 · 迷踪", "状态", "迷踪", $"{GameConstants.BlurMaxPoints} 点", "迷踪",
                $"每点迷踪 +{GameConstants.BlurAvoidDamagePerPointPercent:0.##}% 几率避免伤害 × {GameConstants.BlurMaxPoints} 点 = +{blurAvoidDamagePercent:0.##}%（受迷踪效果放大）",
                StatAffixContributionKind.Percent, blurAvoidDamagePercent, 1, "迷踪"));
        }

        return new Dictionary<CalcAffixStatRow, StatAffixResult>
        {
            [CalcAffixStatRow.KnockbackDistance] = BuildPercentRow(CalcAffixStatRow.KnockbackDistance, "击退距离", knockback,
                "公式：实际击退距离 = (100% + 普通「+N% 击退距离」合计) × Π(1 + 额外击退距离% ÷ 100)，行值显示净增益；排除每 / 转化 / 受到文本。",
                "当前词缀列表中暂无「击退距离」词缀。"),
            [CalcAffixStatRow.BreakChargeRecoverySpeed] = BuildPercentRow(CalcAffixStatRow.BreakChargeRecoverySpeed, "破击蓄能回复速度", breakCharge,
                "公式：实际破击蓄能回复速度 = (100% + 普通「+N% 破击蓄能回复速度」合计) × Π(1 + 额外% ÷ 100)，行值显示净增益；区间取上限、天赋按点数放大。",
                "当前词缀列表中暂无「破击蓄能回复速度」词缀。"),
            [CalcAffixStatRow.SlashChance] = BuildChanceRow(CalcAffixStatRow.SlashChance, "斩击几率", slash,
                "公式：斩击几率 = Σ「+N% 斩击几率」百分点（区间取上限、天赋按投入点数放大，不封顶）；排除斩击伤害文本。",
                "当前词缀列表中暂无「斩击几率」词缀。"),
            [CalcAffixStatRow.CurseEffect] = BuildPercentRow(CalcAffixStatRow.CurseEffect, "诅咒效果", curse,
                "公式：实际诅咒效果 = (100% + 普通「+N% 诅咒效果」合计) × Π(1 + 额外% ÷ 100)，行值显示净增益；排除「受到诅咒效果」与条件 / 归属文本。",
                "当前词缀列表中暂无「诅咒效果」词缀。"),
            [CalcAffixStatRow.ElixirChargeProgressPerSecond] = BuildFlatRow(CalcAffixStatRow.ElixirChargeProgressPerSecond, "灵药每秒充能进度", elixir,
                "公式：灵药每秒充能进度 = Σ「灵药技能每秒获得 N 充能进度」固定值（区间取上限、天赋按投入点数放大）。",
                "当前词缀列表中暂无「灵药技能每秒获得 N 充能进度」词缀。"),
            [CalcAffixStatRow.ManaDamagePriority] = BuildChanceRow(CalcAffixStatRow.ManaDamagePriority, "伤害优先抵扣魔力", manaPriority,
                "公式：伤害优先抵扣魔力 = Σ「N% 的伤害优先抵扣魔力」百分点（区间取上限、天赋按投入点数放大，上限 100%）。",
                "当前词缀列表中暂无「伤害优先抵扣魔力」词缀。", cap: 100),
            [CalcAffixStatRow.DominancePerSecond] = BuildFlatRow(CalcAffixStatRow.DominancePerSecond, "每秒统御值", dominance,
                "公式：每秒统御值 = Σ「每秒统御值增加 N 点」固定值（区间取上限、天赋按投入点数放大）。",
                "当前词缀列表中暂无「每秒统御值增加 N 点」词缀。"),
            [CalcAffixStatRow.EnhancedSkillChance] = BuildChanceRow(CalcAffixStatRow.EnhancedSkillChance, "强化技能使用几率", enhanced,
                "公式：强化技能使用几率 = Σ「魔灵 +N% 强化技能使用几率」百分点（区间取上限、天赋按投入点数放大，不封顶）。",
                "当前词缀列表中暂无「魔灵 +N% 强化技能使用几率」词缀。"),
            [CalcAffixStatRow.UltimateSkillCooldownRecoverySpeed] = BuildPercentRow(CalcAffixStatRow.UltimateSkillCooldownRecoverySpeed, "魔灵终极技能冷却回复速度", ultimateCd,
                "公式：实际魔灵终极技能冷却回复速度 = (100% + 普通「+N% 魔灵终极技能冷却回复速度」合计) × Π(1 + 额外% ÷ 100)，行值显示净增益。",
                "当前词缀列表中暂无「魔灵终极技能冷却回复速度」词缀。"),
            [CalcAffixStatRow.UltimateSkillDamage] = BuildPercentRow(CalcAffixStatRow.UltimateSkillDamage, "魔灵终极技能伤害", ultimateDamage,
                "公式：实际魔灵终极技能伤害 = (100% + 普通「+N% 魔灵终极技能伤害和终极技能造成的异常伤害」合计) × Π(1 + 额外% ÷ 100)，行值显示净增益。",
                "当前词缀列表中暂无「魔灵终极技能伤害」词缀。"),
            [CalcAffixStatRow.UltimateSkillAilmentDamage] = BuildPercentRow(CalcAffixStatRow.UltimateSkillAilmentDamage, "魔灵终极技能异常伤害", ultimateDamage,
                "公式：实际魔灵终极技能异常伤害 = (100% + 普通「+N% 魔灵终极技能伤害和终极技能造成的异常伤害」合计) × Π(1 + 额外% ÷ 100)，行值显示净增益。",
                "当前词缀列表中暂无「魔灵终极技能异常伤害」词缀。"),
            [CalcAffixStatRow.DeflectionCap] = BuildDeflectionCapRow(deflectionCap),
            [CalcAffixStatRow.DamageBuffer] = BuildSimpleSumRow(CalcAffixStatRow.DamageBuffer, "受伤缓冲", damageBuffer,
                "公式：受伤缓冲 = Σ「+N% 受伤缓冲」百分比合计（区间取上限、天赋按投入点数放大）；排除「敌人 +N% 受伤缓冲」与最近条件词缀。",
                "当前词缀列表中暂无「受伤缓冲」词缀。"),
            [CalcAffixStatRow.AvoidDamageChance] = BuildSimpleSumRow(CalcAffixStatRow.AvoidDamageChance, "几率避免伤害", avoidDamage,
                "公式：几率避免伤害 = Σ「+N% 几率避免伤害」百分比合计 + 迷踪（100 点 × 0.25% × 迷踪效果）；区间取上限、天赋按投入点数放大，上限 100%。",
                "当前词缀列表中暂无「几率避免伤害」词缀，且未启用迷踪。", cap: 100),
        };
    }

    private static void CollectPercent(
        AffixStatCalculator.SegmentItem item, Regex regex, List<StatAffixContribution> contribs, string label,
        string[]? excludeExtraKeywords = null)
    {
        string segment = item.Segment;
        if (!segment.Contains(label, StringComparison.Ordinal)) return;
        foreach (Match m in regex.Matches(segment))
        {
            if (!AffixStatCalculator.MatchGenericOtherStat(segment, m, out double value, out bool isExtra) || value == 0) continue;
            if (excludeExtraKeywords is not null)
            {
                bool excluded = false;
                string clause = AffixStatCalculator.ClauseBefore(segment, m.Index);
                foreach (string kw in excludeExtraKeywords)
                {
                    if (clause.Contains(kw, StringComparison.Ordinal)) { excluded = true; break; }
                }
                if (excluded) continue;
            }
            contribs.Add(AffixStatCalculator.CreateContribution(item,
                isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value));
        }
    }

    private static void CollectSumPercent(
        AffixStatCalculator.SegmentItem item, Regex regex, List<StatAffixContribution> contribs, string label)
    {
        string segment = item.Segment;
        if (!segment.Contains(label, StringComparison.Ordinal)) return;
        foreach (Match m in regex.Matches(segment))
        {
            if (!AffixStatCalculator.MatchGenericOtherStat(segment, m, out double value, out _) || value == 0) continue;
            contribs.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Percent, value));
        }
    }

    private static void CollectFlatRange(
        AffixStatCalculator.SegmentItem item, Regex regex, List<StatAffixContribution> contribs, string label)
    {
        string segment = item.Segment;
        if (!segment.Contains(label, StringComparison.Ordinal)) return;
        foreach (Match m in regex.Matches(segment))
        {
            string raw = m.Groups["hi"].Success ? m.Groups["hi"].Value : m.Groups["num"].Value;
            if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double value)) continue;
            if (value == 0) continue;
            contribs.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Flat, value));
        }
    }

    private static void CollectDamageBuffer(AffixStatCalculator.SegmentItem item, List<StatAffixContribution> contribs)
    {
        string segment = item.Segment;
        if (!segment.Contains("受伤缓冲", StringComparison.Ordinal)) return;
        foreach (Match m in DamageBufferRegex.Matches(segment))
        {
            if (!AffixStatCalculator.MatchGenericOtherStat(segment, m, out double value, out _) || value == 0) continue;
            string clause = AffixStatCalculator.ClauseBefore(segment, m.Index).TrimStart();
            string beforeMatch = segment[..m.Index];
            if (clause.StartsWith("敌人", StringComparison.Ordinal)
                || beforeMatch.Contains("最近", StringComparison.Ordinal)) continue;
            contribs.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Percent, value));
        }
    }

    private static void CollectAvoidDamagePercent(AffixStatCalculator.SegmentItem item, List<StatAffixContribution> contribs)
    {
        string segment = item.Segment;
        if (!segment.Contains("几率避免伤害", StringComparison.Ordinal)) return;
        foreach (Match m in AvoidDamageRegex.Matches(segment))
        {
            if (m.Groups["pct"].Value != "%" || !AffixStatCalculator.TryGetSignedValue(segment, m, out double value) || value == 0) continue;
            if (AffixStatCalculator.IsExcludedClause(segment, m, "召唤物", "魔灵", "智械", "幻影", "哨卫", "宠物", "无法")) continue;
            contribs.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Percent, value));
        }
    }

    private static StatAffixResult BuildSimpleSumRow(
        CalcAffixStatRow row, string name, IReadOnlyList<StatAffixContribution> contributions,
        string formulaHint, string emptyHint, double? cap = null)
    {
        double raw = contributions.Sum(c => c.TotalValue);
        double total = cap is { } limit ? Math.Clamp(raw, 0, limit) : raw;
        string text = Signed(total) + "%";
        return new StatAffixResult(
            row, name, text, total, raw, 0, 1,
            "基础效果", "0%", $"基础{name}为 0%",
            "词缀合计", $"「{name}」百分比相加（区间取上限、天赋按投入点数放大）", Signed(raw) + "%",
            "额外乘区", "不产生额外乘区", "×1",
            name, cap is { } c ? $"上限 {Num(c)}%" : "百分比合计", formulaHint, emptyHint, contributions);
    }

    private static StatAffixResult BuildDeflectionCapRow(IReadOnlyList<StatAffixContribution> contributions)
    {
        double bonus = contributions.Sum(c => c.TotalValue);
        double total = GameConstants.DeflectionBaseMaxStacks + bonus;
        string text = Num(total);
        return new StatAffixResult(
            CalcAffixStatRow.DeflectionCap, "偏斜层数上限", text, total, bonus, 0, 1,
            "基础偏斜层数上限", GameConstants.DeflectionBaseMaxStacks.ToString(CultureInfo.InvariantCulture),
            "基础上限 4 层（绝对上限 10 层）",
            "词缀增量", "「+N 偏斜层数上限」合计", Signed(bonus),
            "绝对上限", "编年史偏斜绝对上限", GameConstants.DeflectionAbsoluteMaxStacks.ToString(CultureInfo.InvariantCulture),
            "偏斜层数上限", "最终上限 = min(基础 4 + 词缀增量, 绝对上限 10)",
            "公式：偏斜层数上限 = min(基础 4 + Σ「+N 偏斜层数上限」, 10)。",
            "当前词缀列表中暂无「+N 偏斜层数上限」词缀。", contributions);
    }

    private static void CollectUltimateDamage(AffixStatCalculator.SegmentItem item, List<StatAffixContribution> contribs)
    {
        string segment = item.Segment;
        if (!segment.Contains("魔灵终极技能伤害", StringComparison.Ordinal)) return;
        foreach (Match m in UltimateDamageRegex.Matches(segment))
        {
            if (!AffixStatCalculator.TryGetSignedValue(segment, m, out double value) || value == 0) continue;
            if (AffixStatCalculator.IsExcludedClause(segment, m, "受到", "敌人")) continue;
            bool isExtra = m.Groups["extra"].Success || AffixStatCalculator.IsExtraMatch(segment, m);
            contribs.Add(AffixStatCalculator.CreateContribution(item,
                isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value));
        }
    }

    private static StatAffixResult BuildPercentRow(
        CalcAffixStatRow row, string name, IReadOnlyList<StatAffixContribution> contributions, string formulaHint, string emptyHint)
    {
        AffixStatCalculator.AccumulateKinds(contributions, out _, out double pct, out double extraFactor, out int extraCount);
        double actual = Math.Max(0, (100 + pct) * extraFactor);
        double net = actual - 100;
        string text = Signed(net) + "%";
        return new StatAffixResult(
            row, name, text, net, pct, net, extraFactor,
            "基础效果", "100%", $"基础{name}视为 100%（行值已扣除该基础值）",
            "普通提高合计", $"「{name}」普通百分点相加（共 {contributions.Count - extraCount} 条；区间取上限、天赋按投入点数放大）", Signed(pct) + "%",
            "额外乘区", $"额外「{name}」词缀独立相乘（共 {extraCount} 条）", "×" + extraFactor.ToString("0.###", CultureInfo.InvariantCulture),
            $"实际{name}", $"行值 = 实际{name} − 100%", formulaHint, emptyHint, contributions);
    }

    private static StatAffixResult BuildChanceRow(
        CalcAffixStatRow row, string name, IReadOnlyList<StatAffixContribution> contributions, string formulaHint, string emptyHint,
        double? cap = null)
    {
        double raw = contributions.Sum(c => c.TotalValue);
        double value = cap is { } limit ? Math.Clamp(raw, 0, limit) : raw;
        string text = Num(value) + "%";
        return new StatAffixResult(
            row, name, text, value, value, value, 1,
            "基础效果", "0%", $"基础{name}为 0%",
            "词缀合计", $"「{name}」百分点相加（区间取上限、天赋按投入点数放大）", Signed(raw) + "%",
            "额外乘区", "不产生额外乘区", "×1",
            name, cap is { } c ? $"上限 {Num(c)}%" : "不封顶", formulaHint, emptyHint, contributions);
    }

    private static StatAffixResult BuildFlatRow(
        CalcAffixStatRow row, string name, IReadOnlyList<StatAffixContribution> contributions, string formulaHint, string emptyHint)
    {
        double total = contributions.Sum(c => c.TotalValue);
        string text = Num(total);
        return new StatAffixResult(
            row, name, text, total, total, 0, 1,
            "基础效果", "0", $"基础{name}为 0",
            "词缀合计", $"「{name}」固定值相加（区间取上限、天赋按投入点数放大）", Signed(total),
            "额外乘区", "不产生额外乘区", "×1",
            name, "固定值合计", formulaHint, emptyHint, contributions);
    }

    private static string Num(double value)
    {
        if (Math.Abs(value) < 1e-9) value = 0;
        return value.ToString("0.##", CultureInfo.InvariantCulture);
    }

    private static string Signed(double value)
    {
        if (Math.Abs(value) < 1e-9) value = 0;
        return (value > 0 ? "+" : string.Empty) + value.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
