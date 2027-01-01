using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;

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
    private static readonly Regex FortitudeCapRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + AffixStatCalculator.NumAlternation + @"\s*强硬层数上限",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex DamageBufferRegex = BuildPercentRegex("受伤缓冲");
    private static readonly Regex AvoidDamageRegex = BuildPercentRegex("几率避免伤害");
    private static readonly Regex CritDamageReductionRegex = BuildPercentRegex("暴击伤害减免");
    private static readonly Regex MarkEffectRegex = BuildPercentRegex("标记效果");
    private static readonly Regex ElixirSkillEffectRegex = BuildPercentRegex("灵药技能效果");
    private static readonly Regex MagusMaxCountAddRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + AffixStatCalculator.NumAlternation + @"\s*魔灵最大数量上限",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex MagusMaxCountFixedRegex = new(
        @"魔灵最大数量上限为\s*(?<n>\d+)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex BombardWaveChanceRegex = new(
        @"释放轰炸技能时\s*[，,]?\s*有\s*(?:(?<outer>[+-])\s*)?" + AffixStatCalculator.NumAlternation +
        @"\s*%\s*几率该次轰炸技能总波次\s*\+?\s*1",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex BombardBaseWaveRegex = new(
        @"(?<n>\d+|[一二两三四五六七八九十]+)\s*波",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex DamageTransferRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + AffixStatCalculator.NumAlternation + @"\s*%\s*受到的伤害转移至随机召唤物",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex ChargePointCapRegex = new(
        @"(?:(?<outer>[+-])\s*)?(?<val>" + AffixStatCalculator.NumAlternation + @")\s*(?<type>[\u4e00-\u9fff]{0,6}?)充能点数上限",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex ProjectileSplitCountRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + AffixStatCalculator.NumAlternation + @"\s*抛射投射物分裂数量",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex CoreSpellExtraCastRegex = new(
        @"使用核心法术技能时\s*[，,]?\s*(?:(?<outer>[+-])\s*)?" + AffixStatCalculator.NumAlternation + @"\s*(?<pct>%)\s*几率额外触发一次",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex GuideUpperRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + AffixStatCalculator.NumAlternation + @"\s*引导(?:层数)?上限",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex GuideLowerRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + AffixStatCalculator.NumAlternation + @"\s*引导(?:层数)?下限",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex GroundChargeStackCapRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + AffixStatCalculator.NumAlternation + @"\s*地面蓄能层数上限",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex SkillGuideMaxRegex = new(
        @"引导层数最多\s*(?<n>\d+)\s*层",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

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
        double blurAvoidDamagePercent = 0,
        string? selectedSkillText = null,
        bool isCoreSpellHit = false,
        bool isBombardSkill = false,
        Skill? selectedSkill = null)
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
        var fortitudeCap = new List<StatAffixContribution>();
        var damageBuffer = new List<StatAffixContribution>();
        var avoidDamage = new List<StatAffixContribution>();
        var critDamageReduction = new List<StatAffixContribution>();
        var markEffect = new List<StatAffixContribution>();
        var elixirEffect = new List<StatAffixContribution>();
        var projectileSplit = new List<StatAffixContribution>();
        var coreSpellExtraCast = new List<StatAffixContribution>();
        var guideUpper = new List<StatAffixContribution>();
        var guideLower = new List<StatAffixContribution>();
        var damageTransfer = new List<StatAffixContribution>();
        double magusMaxAdd = 0;
        int? magusMaxFixed = null;
        double bombardWaveBonus = 0;
        var chargePointCap = new List<StatAffixContribution>();
        var groundChargeStackCap = new List<StatAffixContribution>();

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
            CollectFlatRange(item, FortitudeCapRegex, fortitudeCap, "强硬层数上限");
            CollectDamageBuffer(item, damageBuffer);
            CollectAvoidDamagePercent(item, avoidDamage);
            CollectPercent(item, CritDamageReductionRegex, critDamageReduction, "暴击伤害减免");
            CollectPercent(item, MarkEffectRegex, markEffect, "标记效果");
            if (!item.Segment.Contains("受到不超过 2 个灵药技能影响时", StringComparison.Ordinal))
            {
                CollectPercent(item, ElixirSkillEffectRegex, elixirEffect, "灵药技能效果");
            }
            CollectFlatRange(item, ProjectileSplitCountRegex, projectileSplit, "抛射投射物分裂数量");
            if (isCoreSpellHit) CollectCoreSpellExtraCast(item, coreSpellExtraCast);
            // 「+N 引导上限 / 引导层数上限」两种写法都由 GuideUpperRegex 匹配，预筛只按「引导」判断。
            CollectFlatRange(item, GuideUpperRegex, guideUpper, "引导层数上限", prefilter: "引导");
            CollectFlatRange(item, GuideLowerRegex, guideLower, "引导层数下限", prefilter: "引导");
            CollectFlatRange(item, GroundChargeStackCapRegex, groundChargeStackCap, "地面蓄能层数上限");

            // 伤害转移至随机召唤物
            if (item.Segment.Contains("受到的伤害转移至随机召唤物", StringComparison.Ordinal))
            {
                foreach (Match m in DamageTransferRegex.Matches(item.Segment))
                {
                    if (!AffixStatCalculator.TryGetSignedValue(item.Segment, m, out double v) || v == 0) continue;
                    damageTransfer.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Percent, v));
                }
            }

            // 魔灵最大数量上限（默认 2；固定值「为 N」优先于 +N）
            if (item.Segment.Contains("魔灵最大数量上限", StringComparison.Ordinal))
            {
                foreach (Match m in MagusMaxCountFixedRegex.Matches(item.Segment))
                {
                    if (int.TryParse(m.Groups["n"].Value, out int fixedVal)) magusMaxFixed = fixedVal;
                }
                foreach (Match m in MagusMaxCountAddRegex.Matches(item.Segment))
                {
                    if (m.Groups["outer"].Value == "+" || m.Groups["outer"].Value == "-")
                    {
                        if (!AffixStatCalculator.TryGetSignedValue(item.Segment, m, out double v) || v == 0) continue;
                        magusMaxAdd += v * item.Mult * item.StackScale;
                    }
                }
            }

            // 充能点数上限：通用 +N 始终计入；类型限定（战吼 / 回复 / 位移等）仅所选技能具备对应 tag 时计入。
            if (item.Segment.Contains("充能点数上限", StringComparison.Ordinal)
                && !item.Segment.Contains("每引导", StringComparison.Ordinal)
                && !item.Segment.Contains("充能进度", StringComparison.Ordinal))
            {
                foreach (Match m in ChargePointCapRegex.Matches(item.Segment))
                {
                    string typeLabel = m.Groups["type"].Value.Trim();
                    if (typeLabel.EndsWith("技能", StringComparison.Ordinal)) typeLabel = typeLabel[..^2];
                    if (typeLabel.Length > 0 && (selectedSkill is null || !selectedSkill.HasTag(typeLabel))) continue;
                    string raw = m.Groups["val"].Value;
                    double v = ParseRangeUpper(raw);
                    if (m.Groups["outer"].Value == "-" && v > 0) v = -v;
                    if (v == 0) continue;
                    chargePointCap.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Flat, v)
                        with { CustomLabel = typeLabel.Length == 0 ? "充能点数上限" : $"{typeLabel}技能充能点数上限" });
                }
            }

            // 轰炸技能总波次
            if (isBombardSkill && item.Segment.Contains("轰炸技能总波次", StringComparison.Ordinal))
            {
                foreach (Match m in BombardWaveChanceRegex.Matches(item.Segment))
                {
                    string raw = m.Groups["hi"].Success ? m.Groups["hi"].Value : m.Groups["num"].Value;
                    if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double v)) continue;
                    if (m.Groups["outer"].Value == "-" && v > 0) v = -v;
                    bombardWaveBonus += v * item.Mult * item.StackScale / 100.0;
                }
            }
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
            [CalcAffixStatRow.FortitudeCap] = BuildFortitudeCapRow(fortitudeCap),
            [CalcAffixStatRow.GroundChargeStackCap] = BuildGroundChargeStackCapRow(groundChargeStackCap),
            [CalcAffixStatRow.DamageBuffer] = BuildSimpleSumRow(CalcAffixStatRow.DamageBuffer, "受伤缓冲", damageBuffer,
                "公式：受伤缓冲 = Σ「+N% 受伤缓冲」百分比合计（区间取上限、天赋按投入点数放大）；排除「敌人 +N% 受伤缓冲」与最近条件词缀。",
                "当前词缀列表中暂无「受伤缓冲」词缀。"),
            [CalcAffixStatRow.AvoidDamageChance] = BuildSimpleSumRow(CalcAffixStatRow.AvoidDamageChance, "几率避免伤害", avoidDamage,
                "公式：几率避免伤害 = Σ「+N% 几率避免伤害」百分比合计 + 迷踪（100 点 × 0.25% × 迷踪效果）；区间取上限、天赋按投入点数放大，上限 60%；超出时显示溢出值。",
                "当前词缀列表中暂无「几率避免伤害」词缀，且未启用迷踪。", cap: 60),
            [CalcAffixStatRow.CritDamageReduction] = BuildSimpleSumRow(CalcAffixStatRow.CritDamageReduction, "暴击伤害减免", critDamageReduction,
                "公式：暴击伤害减免 = Σ「+N% 暴击伤害减免」百分比合计（区间取上限、天赋按投入点数放大）。",
                "当前词缀列表中暂无「暴击伤害减免」词缀。"),
            [CalcAffixStatRow.MarkEffect] = BuildPercentRow(CalcAffixStatRow.MarkEffect, "标记效果", markEffect,
                "公式：实际标记效果 = (100% + 普通「+N% 标记效果」合计) × Π(1 + 额外% ÷ 100)，行值显示净增益。",
                "当前词缀列表中暂无「标记效果」词缀。"),
            [CalcAffixStatRow.ElixirSkillEffect] = BuildPercentRow(CalcAffixStatRow.ElixirSkillEffect, "灵药技能效果", elixirEffect,
                "公式：实际灵药技能效果 = (100% + 普通「+N% 灵药技能效果」合计) × Π(1 + 额外% ÷ 100)，行值显示净增益；「对症下药」的条件额外 +60% 仅在灵药技能≤2 时生效，不在此行重复计入。",
                "当前词缀列表中暂无「灵药技能效果」词缀。"),
            [CalcAffixStatRow.ProjectileSplitCount] = BuildSimpleFlatRow(CalcAffixStatRow.ProjectileSplitCount, "抛射投射物分裂数量", projectileSplit,
                "公式：抛射投射物分裂数量 = 默认 0 + Σ「+N 抛射投射物分裂数量」固定值（天赋按投入点数放大）。",
                "当前词缀列表中暂无「+N 抛射投射物分裂数量」词缀。"),
            [CalcAffixStatRow.CoreSpellExtraCastChance] = BuildCoreSpellExtraCastRow(coreSpellExtraCast, isCoreSpellHit),
            [CalcAffixStatRow.GuideLayerUpper] = BuildGuideLayerRow(CalcAffixStatRow.GuideLayerUpper, "引导层数上限", guideUpper, selectedSkillText, true),
            [CalcAffixStatRow.GuideLayerLower] = BuildGuideLayerRow(CalcAffixStatRow.GuideLayerLower, "引导层数下限", guideLower, selectedSkillText, false),
            [CalcAffixStatRow.ChargePointCap] = BuildChargePointCapRow(chargePointCap),
            [CalcAffixStatRow.MagusMaxCount] = BuildMagusMaxCountRow(magusMaxFixed, magusMaxAdd),
            [CalcAffixStatRow.BombardmentWaves] = BuildBombardmentWavesRow(selectedSkillText, isBombardSkill, bombardWaveBonus),
            [CalcAffixStatRow.DamageTransferToSummon] = BuildSimpleSumRow(CalcAffixStatRow.DamageTransferToSummon, "伤害转移至召唤物", damageTransfer,
                "公式：伤害转移至召唤物 = Σ「N% 受到的伤害转移至随机召唤物」百分比合计（上限 100%）；按减伤处理，计入生存承伤。",
                "当前词缀列表中暂无「受到的伤害转移至随机召唤物」词缀。", cap: 100),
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
        AffixStatCalculator.SegmentItem item, Regex regex, List<StatAffixContribution> contribs, string label, string? prefilter = null)
    {
        string segment = item.Segment;
        if (!segment.Contains(prefilter ?? label, StringComparison.Ordinal)) return;
        foreach (Match m in regex.Matches(segment))
        {
            string raw = m.Groups["hi"].Success ? m.Groups["hi"].Value : m.Groups["num"].Value;
            if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double value)) continue;
            if (value == 0) continue;
            contribs.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Flat, value));
        }
    }

    private static void CollectCoreSpellExtraCast(AffixStatCalculator.SegmentItem item, List<StatAffixContribution> contribs)
    {
        string segment = item.Segment;
        if (!segment.Contains("几率额外触发一次", StringComparison.Ordinal)) return;
        foreach (Match m in CoreSpellExtraCastRegex.Matches(segment))
        {
            if (!AffixStatCalculator.TryGetSignedValue(segment, m, out double value) || value == 0) continue;
            contribs.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Percent, value));
        }
    }

    private static StatAffixResult BuildCoreSpellExtraCastRow(IReadOnlyList<StatAffixContribution> contributions, bool active)
    {
        double raw = contributions.Sum(c => c.TotalValue);
        double value = active ? Math.Clamp(raw, 0, 100) : 0;
        string text = active ? AffixStatCalculator.FormatCappedProbability(raw, 100) : "0%";
        return new StatAffixResult(
            CalcAffixStatRow.CoreSpellExtraCastChance, "核心法术额外触发几率", text, value, raw, 0, 1,
            "基础几率", "0%", "基础额外触发几率为 0%",
            "词缀合计", "「使用核心法术技能时，+N% 几率额外触发一次」百分点相加（上限 100%）", Signed(raw) + "%",
            "额外乘区", "按双倍伤害同口径折算期望乘区 1 + 几率 ÷ 100", "×" + Num(1 + value / 100.0),
            "最终额外触发几率", active ? "仅核心法术技能直击模式生效" : "非核心法术技能直击模式不生效",
            "公式：额外触发期望乘区 = 1 + min(100%, 词缀合计%) ÷ 100；仅所选技能为核心法术技能且计算模式为直击时生效。",
            "当前词缀列表中暂无「使用核心法术技能时，+N% 几率额外触发一次」词缀。", contributions);
    }

    private static StatAffixResult BuildGuideLayerRow(
        CalcAffixStatRow row, string name, IReadOnlyList<StatAffixContribution> contributions, string? skillText, bool upper)
    {
        double bonus = contributions.Sum(c => c.TotalValue);
        double baseValue = 0;
        bool hasGuideDescription = !string.IsNullOrEmpty(skillText) && skillText.Contains("引导层数", StringComparison.Ordinal);
        if (upper && hasGuideDescription)
        {
            Match m = SkillGuideMaxRegex.Match(skillText!);
            baseValue = m.Success && int.TryParse(m.Groups["n"].Value, out int n) ? n : 5;
        }
        double total = Math.Max(0, baseValue + bonus);
        string text = Num(total);
        return new StatAffixResult(
            row, name, text, total, bonus, 0, 1,
            "技能基础" + name, Num(baseValue), hasGuideDescription ? "来自所选技能描述的引导层数" : "技能描述中没有引导说明，不生效",
            "词缀增量", $"「+N {name}」合计", Signed(bonus),
            "额外乘区", "不产生额外乘区", "×1",
            name, "引导层数上限 / 下限",
            upper
                ? "公式：引导层数上限 = 技能描述「引导层数最多 N 层」（无明确数字但有引导说明按 5 层）+ Σ「+N 引导层数上限」；技能无引导说明时不生效。"
                : "公式：引导层数下限 = 基础 0 + Σ「+N 引导层数下限」；技能无引导说明时不生效。",
            $"当前词缀列表中暂无「{name}」词缀。", contributions);
    }

    private static StatAffixResult BuildSimpleFlatRow(
        CalcAffixStatRow row, string name, IReadOnlyList<StatAffixContribution> contributions,
        string formulaHint, string emptyHint)
    {
        double total = contributions.Sum(c => c.TotalValue);
        return new StatAffixResult(
            row, name, Num(total), total, total, 0, 1,
            "基础效果", "0", $"基础{name}为 0",
            "词缀合计", $"「{name}」固定值相加（天赋按投入点数放大）", Signed(total),
            "额外乘区", "不产生额外乘区", "×1",
            name, "固定值合计", formulaHint, emptyHint, contributions);
    }

    public static double CalculateDamageTransferPercent(BuildAffixList list)
    {
        if (list is null) return 0;
        double total = 0;
        foreach (AffixStatCalculator.SegmentItem item in AffixStatCalculator.MaterializeSegments(list))
        {
            if (!item.Segment.Contains("受到的伤害转移至随机召唤物", StringComparison.Ordinal)) continue;
            foreach (Match m in DamageTransferRegex.Matches(item.Segment))
            {
                if (!AffixStatCalculator.TryGetSignedValue(item.Segment, m, out double v) || v == 0) continue;
                total += v * item.Mult * item.StackScale;
            }
        }
        return total;
    }

    private static StatAffixResult BuildChargePointCapRow(IReadOnlyList<StatAffixContribution> contributions)
    {
        double total = 1 + contributions.Sum(c => c.TotalValue);
        return new StatAffixResult(
            CalcAffixStatRow.ChargePointCap, "充能点数上限", Num(total), total, 0, 0, 1,
            "基础充能点数上限", "1", "默认充能点数上限为 1",
            "词缀合计", "通用 +N 充能点数上限始终计入；类型限定（战吼 / 回复 / 位移等）仅所选技能具备对应标签时计入", Signed(total - 1),
            "额外乘区", "不产生额外乘区", "×1",
            "充能点数上限", "默认 1 + 匹配词缀合计（下限 0）",
            "公式：充能点数上限 = 1 + Σ 通用「+N 充能点数上限」+ Σ 所选技能标签匹配的「+N XX技能充能点数上限」；战吼 / 回复 / 位移等类型限定仅对应技能生效。",
            "当前词缀列表中暂无影响当前技能充能点数上限的词缀。", contributions);
    }

    private static double ParseRangeUpper(string token)
    {
        string s = token.Trim();
        if (s.StartsWith('(') && s.Contains('-'))
        {
            string inner = s.Trim('(', ')');
            string[] parts = inner.Split(new[] { '-', '~', '–', '—' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2 && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double hi)) return hi;
        }
        return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0;
    }

    private static StatAffixResult BuildMagusMaxCountRow(int? fixedValue, double additive)
    {
        double total = fixedValue ?? (2 + additive);
        total = Math.Max(0, Math.Floor(total + 1e-9));
        string text = Num(total);
        return new StatAffixResult(
            CalcAffixStatRow.MagusMaxCount, "魔灵最大数量上限", text, total, additive, 0, 1,
            "基础上限", "2", "魔灵最大数量上限默认为 2",
            "词缀合计", "「+N 魔灵最大数量上限」或「魔灵最大数量上限为 N」", fixedValue is not null ? $"固定为 {fixedValue}" : Signed(additive),
            "额外乘区", "不产生额外乘区", "×1",
            "魔灵最大数量上限", "固定值优先于加值",
            "公式：魔灵最大数量上限 = 默认 2 + Σ「+N 魔灵最大数量上限」；若存在「魔灵最大数量上限为 N」则直接按 N 计。",
            "当前词缀列表中暂无「魔灵最大数量上限」词缀。", Array.Empty<StatAffixContribution>());
    }

    private static StatAffixResult BuildBombardmentWavesRow(string? skillText, bool isBombardSkill, double bonusWaves)
    {
        double baseWaves = 0;
        if (isBombardSkill && !string.IsNullOrEmpty(skillText))
        {
            Match m = BombardBaseWaveRegex.Match(skillText);
            if (m.Success) baseWaves = ParseWaveNumber(m.Groups["n"].Value);
            foreach (Match extra in Regex.Matches(skillText, @"该技能\s*\+?\s*(?<n>\d+)\s*总波次"))
            {
                if (int.TryParse(extra.Groups["n"].Value, out int add)) baseWaves += add;
            }
        }
        double total = isBombardSkill ? Math.Max(0, baseWaves + bonusWaves) : 0;
        string text = isBombardSkill ? total.ToString("0.##", CultureInfo.InvariantCulture) : "--";
        return new StatAffixResult(
            CalcAffixStatRow.BombardmentWaves, "轰炸技能总波次", text, total, 0, bonusWaves * 100, 1,
            "技能基础波次", isBombardSkill ? baseWaves.ToString("0.##", CultureInfo.InvariantCulture) : "--",
            isBombardSkill ? "从所选轰炸技能描述提取基础波次" : "所选技能不是轰炸技能，不生效",
            "词缀额外波次", "Σ（「释放轰炸技能时，有 +N% 几率该次轰炸技能总波次 +1」的 N% ÷ 100），允许溢出为多波",
            isBombardSkill ? Signed(bonusWaves) : "--",
            "额外乘区", "不足 1 的概率按小数折算", "×1",
            "轰炸技能总波次", "总波次 = 基础波次 + Σ几率 ÷ 100",
            "公式：轰炸技能总波次 = 技能描述基础波次 + Σ（该次轰炸总波次 +1 几率% ÷ 100）；仅所选技能带「轰炸」标签时生效；+200% 视为 +2 波，不足 1 按小数折算。",
            "当前所选技能不是轰炸技能或词缀列表中没有轰炸总波次词缀。", Array.Empty<StatAffixContribution>());
    }

    private static double ParseWaveNumber(string text)
    {
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double v)) return v;
        return text switch
        {
            "一" => 1, "二" => 2, "两" => 2, "三" => 3, "四" => 4, "五" => 5,
            "六" => 6, "七" => 7, "八" => 8, "九" => 9, "十" => 10, _ => 0,
        };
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
        string text = cap is { } capValue
            ? AffixStatCalculator.FormatCappedProbability(raw, capValue)
            : Signed(total) + "%";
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

    private static StatAffixResult BuildFortitudeCapRow(IReadOnlyList<StatAffixContribution> contributions)
    {
        double bonus = contributions.Sum(c => c.TotalValue);
        double total = Math.Max(0, GameConstants.FortitudeBaseMaxStacks + bonus);
        string text = Num(total);
        return new StatAffixResult(
            CalcAffixStatRow.FortitudeCap, "强硬层数上限", text, total, bonus, 0, 1,
            "基础强硬层数上限", GameConstants.FortitudeBaseMaxStacks.ToString(CultureInfo.InvariantCulture),
            "基础上限 3 层（每层使受到的击中伤害额外 -5%，持续 10 秒）",
            "词缀增量", "「+N 强硬层数上限」合计", Signed(bonus),
            "额外乘区", "不产生额外乘区", "×1",
            "强硬层数上限", "最终上限 = 基础 3 + Σ「+N 强硬层数上限」",
            "公式：强硬层数上限 = 基础 3 + Σ「+N 强硬层数上限」（区间取上限、天赋按投入点数放大）。",
            "当前词缀列表中暂无「+N 强硬层数上限」词缀。", contributions);
    }

    /// <summary>地面蓄能层数：默认 1 层 + Σ「+N 地面蓄能层数上限」（区间取上限、天赋按投入点数放大）。</summary>
    private static StatAffixResult BuildGroundChargeStackCapRow(IReadOnlyList<StatAffixContribution> contributions)
    {
        double bonus = contributions.Sum(c => c.TotalValue);
        double total = Math.Max(0, GameConstants.BaseGroundChargeStacks + bonus);
        string text = Num(total);
        return new StatAffixResult(
            CalcAffixStatRow.GroundChargeStackCap, "地面蓄能层数", text, total, bonus, 0, 1,
            "基础地面蓄能层数", GameConstants.BaseGroundChargeStacks.ToString(CultureInfo.InvariantCulture),
            "默认地面蓄能层数为 1 层",
            "词缀增量", "「+N 地面蓄能层数上限」合计", Signed(bonus),
            "额外乘区", "不产生额外乘区", "×1",
            "地面蓄能层数", "最终层数 = 基础 1 + Σ「+N 地面蓄能层数上限」",
            "公式：地面蓄能层数 = 1（默认 1 层）+ Σ「+N 地面蓄能层数上限」（区间取上限、天赋按投入点数放大）。",
            "当前词缀列表中暂无「+N 地面蓄能层数上限」词缀（默认 1 层）。", contributions);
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
        string text = cap is { } capValue
            ? AffixStatCalculator.FormatCappedProbability(raw, capValue)
            : Num(value) + "%";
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
