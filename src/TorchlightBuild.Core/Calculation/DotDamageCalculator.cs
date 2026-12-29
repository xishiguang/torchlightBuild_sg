using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 「持续」伤体系一次性解析结果：八行持续点伤、每秒加剧值 / 加剧效果、收割时间 / 收割冷却速度 /
/// 基础每秒收割时间 / 收割系数 / 加剧额外增伤、地面蓄能速度、异常层数上限与持续秒伤。
/// </summary>
public sealed record DotCalculationResult(
    double AggravationPerSecond,
    double AggravationEffectNetPercent,
    double ExtraAggravationEffectNetPercent,
    double AggravationExtraDamagePercent,
    double BaseReapSecondsPerSecond,
    double ReapTimeNetPercent,
    double ReapCooldownRecoveryNetPercent,
    double ReapCoefficient,
    double GroundChargeRecoveryNetPercent,
    int TraumaStackCap,
    int IgniteStackCap,
    int WitherStackCap,
    double TotalFlatDotDamage,
    double ContinuousDps,
    IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> Rows);

/// <summary>
/// 持续伤 / 异常点伤 / 加剧 / 收割 / 地面蓄能速度解析器（纯函数，口径由用户提供，2026-12-30）。
/// <list type="bullet">
///   <item>五系持续点伤（物理 / 火焰 / 冰霜 / 闪电 / 腐蚀）只能由所选技能词缀「每秒造成 X 持续 Y 伤害」获得，取当前有效等级文本中的秒伤。</item>
///   <item>创伤 / 点燃 / 凋零点伤两种来源：「附加 X - Y 基础 Z 伤害」（区间均值）与「获得附加点伤 A% - B% 的基础 Z 伤害」
///   （按武器一经过局部加成后的五系基础点伤之和 × 百分比均值转换）。</item>
///   <item>点燃默认上限 1 层（「+N 点燃上限」增加；「额外造成 N 层点燃」不改变点伤），凋零默认上限 30 层，
///   创伤默认 1 层（「+N 创伤上限」增加）；点燃 / 凋零 / 创伤点伤行值 = 基础点伤 × 对应层数上限。</item>
///   <item>基础每秒收割时间 = Σ 词缀「收割 X 秒（持续 / 创伤 / 凋零 / 点燃）伤害」中的 X；
///   收割系数 = 基础每秒收割时间 × (1 + 收割时间%) × (1 + 收割冷却速度%)。</item>
///   <item>加剧：每点加剧值提供 1% 额外持续伤害（上限 100 点），加剧效果与额外加剧效果提升每点加成；
///   加剧额外增伤 = 1 + 加剧值 ÷ 100 × (1 + 加剧效果%) × Π(1 + 额外加剧效果%)。</item>
///   <item>持续秒伤 = 持续点伤 × 伤害提升 × 额外伤害提升 × 收割系数 × 加剧额外增伤（仅持续模式显示）。</item>
/// </list>
/// </summary>
public static class DotDamageCalculator
{
    private const string NumToken = @"(?:\(\s*(?<lo>[+-]?\d+(?:\.\d+)?)\s*[-–~]\s*(?<hi>[+-]?\d+(?:\.\d+)?)\s*\)|(?<num>[+-]?\d+(?:\.\d+)?))";
    private const string RangeTokenSingle = @"(?:\(\s*(?<lo>\d+(?:\.\d+)?)\s*[-–~]\s*(?<hi>\d+(?:\.\d+)?)\s*\)|(?<num>\d+(?:\.\d+)?))";
    private const string RangeToken1 = @"(?:\(\s*(?<lo1>\d+(?:\.\d+)?)\s*[-–~]\s*(?<hi1>\d+(?:\.\d+)?)\s*\)|(?<num1>\d+(?:\.\d+)?))";
    private const string RangeToken2 = @"(?:\(\s*(?<lo2>\d+(?:\.\d+)?)\s*[-–~]\s*(?<hi2>\d+(?:\.\d+)?)\s*\)|(?<num2>\d+(?:\.\d+)?))";
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    public const double DefaultAggravationCap = 100;
    public const int DefaultIgniteStackCap = 1;
    public const int DefaultWitherStackCap = 30;
    public const int DefaultTraumaStackCap = 1;

    private static readonly char[] ClauseSeparators = { '，', ',', '；', ';', '：', ':', '\n' };

    // 五系技能持续秒伤：「每秒造成 932 持续火焰伤害」
    private static readonly Regex SkillDotRegex = new(
        @"每秒造成\s*(?<n>\d+(?:\.\d+)?)\s*持续\s*(?<elem>物理|火焰|冰冷|冰霜|闪电|腐蚀)伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 直接异常基础点伤：「附加 125 - 230 基础点燃伤害」「附加 (200-250) - (350-400) 基础点燃伤害」
    private static readonly Regex AnomalyBaseFlatRegex = new(
        @"(?<prefix>附加)\s*" + RangeToken1 + @"\s*[-–~]\s*" + RangeToken2 + @"\s*基础\s*(?<anom>创伤|点燃|凋零)伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 武器基础点伤转换异常基础点伤：「获得附加点伤 100% - 120% 的基础凋零伤害」
    private static readonly Regex AnomalyWeaponConversionRegex = new(
        @"获得附加点伤\s*" + RangeToken1 + @"\s*%\s*[-–~]\s*" + RangeToken2 + @"\s*%\s*的\s*基础\s*(?<anom>创伤|点燃|凋零)伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 每秒加剧值：「+(70-80) 每秒施加加剧值」
    private static readonly Regex AggravationPerSecondRegex = new(
        @"(?:(?<outer>[+-])\s*)?(?<n>" + NumToken + @")\s*每秒施加加剧值(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「每 +4% 加剧效果，+1 每秒施加加剧值」「每 +10% 加剧效果，-6 每秒施加加剧值」
    private static readonly Regex AggravationPerEffectPointRegex = new(
        @"每\s*\+?\s*(?<step>\d+(?:\.\d+)?)\s*%\s*加剧效果\s*[，,]\s*(?<sign>[+-])?\s*(?<val>\d+(?:\.\d+)?)\s*每秒施加加剧值",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 基础每秒收割时间：「造成持续伤害时，收割 0.3 秒持续伤害」「收割其具有的 (1.3-1.5) 秒持续伤害」
    private static readonly Regex BaseReapSecondsRegex = new(
        @"收割(?:其具有的)?\s*" + RangeTokenSingle + @"\s*秒\s*(?:持续|创伤|凋零|点燃)伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 异常层数上限
    private static readonly Regex IgniteCapRegex = new(
        @"(?:(?<outer>[+-])\s*)?(?<n>" + NumToken + @")\s*点燃上限(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex TraumaCapRegex = new(
        @"(?:(?<outer>[+-])\s*)?(?<n>" + NumToken + @")\s*创伤上限(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex WitherCapRegex = new(
        @"(?:(?<outer>[+-])\s*)?(?<n>" + NumToken + @")\s*凋零(?:层数)?上限(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex AggravationEffectRegex = AffixStatCalculator.BuildGenericOtherPercentRegex("加剧效果");
    private static readonly Regex ReapTimeRegex = AffixStatCalculator.BuildGenericOtherPercentRegex("收割时间");
    private static readonly Regex ReapCooldownRegex = AffixStatCalculator.BuildGenericOtherPercentRegex("收割回复速度|收割冷却回复速度|收割冷却速度");
    private static readonly Regex GroundChargeRegex = AffixStatCalculator.BuildGenericOtherPercentRegex("地面蓄能回复速度");

    private static readonly string[] ExcludedKeywords =
    {
        "召唤物", "魔灵", "智械", "幻影", "哨卫", "宠物", "敌人", "受到", "如果", "最近",
        "几率", "上限", "固定为", "该技能", "被辅助技能", "暴击时", "范围内", "最多", "变本加厉",
    };

    /// <summary>所选技能是否为持续伤害技能（当前有效等级描述含「每秒造成 X 持续 Y 伤害」）。</summary>
    public static bool IsDotSkill(Skill? skill, int level = 20)
    {
        if (skill is null) return false;
        return SkillDotRegex.IsMatch(skill.TextAt(level));
    }

    public static DotCalculationResult Calculate(
        BuildAffixList list,
        Skill? selectedSkill,
        int selectedSkillLevel,
        AttackWeaponSnapshot? weapon,
        double strength,
        double intelligence,
        double dexterity,
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats,
        BlessingSnapshot? blessings = null,
        HeroTraitEffects? traitEffects = null,
        DamageLuckState? luck = null,
        double? mergedNormalBonusPct = null)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(stats);

        AffixStatCalculator.SegmentItem[] segments = AffixStatCalculator.MaterializeSegments(list, blessings, traitEffects);
        var rows = new Dictionary<CalcAffixStatRow, StatAffixResult>();

        // 1. 五系技能持续点伤
        double[] elementFlat = new double[BasicFlatElements.Count];
        var elementContribs = new List<StatAffixContribution>[BasicFlatElements.Count];
        for (int i = 0; i < elementContribs.Length; i++) elementContribs[i] = new List<StatAffixContribution>();
        if (selectedSkill is not null)
        {
            string skillText = selectedSkill.TextAt(selectedSkillLevel);
            foreach (string rawLine in skillText.Split('\n'))
            {
                string line = rawLine.Trim();
                foreach (Match m in SkillDotRegex.Matches(line))
                {
                    int elem = BasicFlatElements.FromLabel(m.Groups["elem"].Value);
                    if (elem < 0) continue;
                    if (AffixStatCalculator.IsExcludedClause(line, m, "受到", "敌人", "召唤物")) continue;
                    double val = ParseDouble(m.Groups["n"].Value);
                    elementFlat[elem] += val;
                    string clause = AffixStatCalculator.ClauseAround(line, m);
                    elementContribs[elem].Add(new StatAffixContribution(
                        "技能", selectedSkill.Name, "主动技能", "技能描述", $"Lv.{selectedSkillLevel}",
                        "持续伤害", clause, StatAffixContributionKind.Flat, val, 1));
                }
            }
        }

        CalcAffixStatRow[] elementRows =
        {
            CalcAffixStatRow.DotPhysicalFlat, CalcAffixStatRow.DotFireFlat, CalcAffixStatRow.DotColdFlat,
            CalcAffixStatRow.DotLightningFlat, CalcAffixStatRow.DotErosionFlat,
        };
        string[] elementShortNames = { "物理", "火焰", "冰霜", "闪电", "腐蚀" };
        for (int i = 0; i < elementRows.Length; i++)
        {
            rows[elementRows[i]] = BuildFlatRow(
                elementRows[i], $"{elementShortNames[i]}持续点伤", elementFlat[i], elementContribs[i],
                "仅来自所选技能描述中的「每秒造成 X 持续 Y 伤害」，当前无法通过其他途径增加。");
        }

        // 2. 异常基础点伤（直接「附加 X - Y 基础 Z 伤害」 + 武器基础点伤转换）
        double[] weaponBase = BasicFlatDamageCalculator.ComputeWeaponBaseFlat(weapon, luck);
        double weaponFlatTotal = weaponBase.Sum();
        double[] anomalyBase = new double[3]; // 创伤 / 点燃 / 凋零
        var anomalyContribs = new List<StatAffixContribution>[3];
        for (int i = 0; i < 3; i++) anomalyContribs[i] = new List<StatAffixContribution>();

        foreach (AffixStatCalculator.SegmentItem item in segments)
        {
            foreach ((string clause, bool conditional) in SplitClauses(item.Segment, strength, intelligence, dexterity))
            {
                if (conditional || IsExcludedAnomalyClause(clause)) continue;

                foreach (Match m in AnomalyBaseFlatRegex.Matches(clause))
                {
                    int idx = AnomalyIndex(m.Groups["anom"].Value);
                    if (idx < 0) continue;
                    double mean = (RangeMean(m, "1") + RangeMean(m, "2")) / 2.0;
                    if (IsExcludedClause(clause, m, "获得附加点伤", "受到", "几率", "免疫")) continue;
                    anomalyBase[idx] += mean * item.Mult * item.StackScale;
                    anomalyContribs[idx].Add(AffixStatCalculator.CreateContribution(
                        item, StatAffixContributionKind.BaseDamage, mean));
                }

                foreach (Match m in AnomalyWeaponConversionRegex.Matches(clause))
                {
                    int idx = AnomalyIndex(m.Groups["anom"].Value);
                    if (idx < 0 || weaponFlatTotal <= 0) continue;
                    if (!MatchesAttributeCondition(clause, strength, intelligence, dexterity)) continue;
                    double pctMean = (RangeMean(m, "1") + RangeMean(m, "2")) / 2.0;
                    double converted = weaponFlatTotal * pctMean / 100.0;
                    anomalyBase[idx] += converted * item.Mult * item.StackScale;
                    anomalyContribs[idx].Add(AffixStatCalculator.CreateContribution(
                        item, StatAffixContributionKind.BaseDamage, converted));
                }
            }
        }

        // 3. 异常层数上限（点燃默认 1 + 「+N 点燃上限」；凋零默认 30；创伤默认 1 + 「+N 创伤上限」）
        //    注意「额外造成 1 层点燃」是独立词缀，不进入点燃上限、不影响点伤。
        double igniteCapBonus = SumFlat(segments, IgniteCapRegex, strength, intelligence, dexterity, "额外造成", "被辅助技能", "对麻痹的敌人");
        double traumaCapBonus = SumFlat(segments, TraumaCapRegex, strength, intelligence, dexterity, "被辅助技能", "敌人");
        double witherCapBonus = SumFlat(segments, WitherCapRegex, strength, intelligence, dexterity, "被辅助技能", "敌人");
        int igniteStackCap = Math.Max(1, DefaultIgniteStackCap + (int)Math.Round(igniteCapBonus, MidpointRounding.AwayFromZero));
        int traumaStackCap = Math.Max(1, DefaultTraumaStackCap + (int)Math.Round(traumaCapBonus, MidpointRounding.AwayFromZero));
        int witherStackCap = Math.Max(1, DefaultWitherStackCap + (int)Math.Round(witherCapBonus, MidpointRounding.AwayFromZero));

        rows[CalcAffixStatRow.DotTraumaStackCap] = BuildCapRow(
            CalcAffixStatRow.DotTraumaStackCap, "创伤层数上限", traumaStackCap, DefaultTraumaStackCap,
            $"基础 {DefaultTraumaStackCap} 层 +「+N 创伤上限」合计 {traumaCapBonus:0.##} 层");
        rows[CalcAffixStatRow.DotIgniteStackCap] = BuildCapRow(
            CalcAffixStatRow.DotIgniteStackCap, "点燃层数上限", igniteStackCap, DefaultIgniteStackCap,
            $"基础 {DefaultIgniteStackCap} 层 +「+N 点燃上限」合计 {igniteCapBonus:0.##} 层；「额外造成 N 层点燃」不影响点伤");
        rows[CalcAffixStatRow.DotWitherStackCap] = BuildCapRow(
            CalcAffixStatRow.DotWitherStackCap, "凋零层数上限", witherStackCap, DefaultWitherStackCap,
            $"默认满层 {DefaultWitherStackCap} 层 +「+N 凋零层数上限」合计 {witherCapBonus:0.##} 层");

        double traumaFlat = anomalyBase[0] * traumaStackCap;
        double igniteFlat = anomalyBase[1] * igniteStackCap;
        double witherFlat = anomalyBase[2] * witherStackCap;
        rows[CalcAffixStatRow.DotTraumaFlat] = BuildAnomalyFlatRow(
            CalcAffixStatRow.DotTraumaFlat, "创伤点伤", anomalyBase[0], traumaFlat, traumaStackCap, anomalyContribs[0]);
        rows[CalcAffixStatRow.DotIgniteFlat] = BuildAnomalyFlatRow(
            CalcAffixStatRow.DotIgniteFlat, "点燃点伤", anomalyBase[1], igniteFlat, igniteStackCap, anomalyContribs[1]);
        rows[CalcAffixStatRow.DotWitherFlat] = BuildAnomalyFlatRow(
            CalcAffixStatRow.DotWitherFlat, "凋零点伤", anomalyBase[2], witherFlat, witherStackCap, anomalyContribs[2]);

        double totalFlat = elementFlat.Sum() + traumaFlat + igniteFlat + witherFlat;
        rows[CalcAffixStatRow.DotTotalFlat] = BuildFlatRow(
            CalcAffixStatRow.DotTotalFlat, "持续点伤", totalFlat,
            elementContribs.SelectMany(c => c).Concat(anomalyContribs.SelectMany(c => c)).ToList(),
            "持续点伤 = 五系技能持续点伤 + 创伤点伤 + 点燃点伤（× 点燃上限）+ 凋零点伤（× 凋零上限）。");

        // 4. 加剧：每秒加剧值、加剧效果、额外加剧效果、加剧额外增伤
        StatAffixResult aggravationEffectRow = BuildPercentRow(
            CalcAffixStatRow.DotAggravationEffect, "加剧效果", segments, AggravationEffectRegex,
            "加剧效果", "加剧", out double aggravationNormalPct, out double aggravationEffectFactor,
            strength, intelligence, dexterity);
        rows[CalcAffixStatRow.DotAggravationEffect] = aggravationEffectRow;
        double extraAggravationNetPct = (aggravationEffectRow.ExtraFactor - 1) * 100;
        rows[CalcAffixStatRow.DotExtraAggravationEffect] = BuildExtraPercentRow(
            CalcAffixStatRow.DotExtraAggravationEffect, "额外加剧效果", aggravationEffectRow.Contributions,
            extraAggravationNetPct, aggravationEffectRow.ExtraFactor);

        var aggravationContribs = new List<StatAffixContribution>();
        double aggravationPerSecond = 0;
        foreach (AffixStatCalculator.SegmentItem item in segments)
        {
            foreach (string rawLine in item.Segment.Split('\n'))
            {
                // 「每 +N% 加剧效果，+M 每秒施加加剧值」：整行匹配（跨逗号），按 floor(加剧效果普通提高% ÷ N) × M 折算；
                // 匹配片段从直接累计文本中剥离，避免其中的 "+M 每秒施加加剧值" 被重复计入。
                string directLine = rawLine;
                foreach (Match m in AggravationPerEffectPointRegex.Matches(rawLine))
                {
                    if (HasConditionalPrefix(rawLine, m.Index, strength, intelligence, dexterity)) continue;
                    double step = ParseDouble(m.Groups["step"].Value);
                    double val = ParseDouble(m.Groups["val"].Value);
                    if (m.Groups["sign"].Value == "-") val = -val;
                    if (step <= 0) continue;
                    double ratio = Math.Floor(Math.Max(0, aggravationNormalPct) / step);
                    double add = ratio * val * item.Mult * item.StackScale;
                    if (add != 0)
                    {
                        aggravationPerSecond += add;
                        aggravationContribs.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Flat, add));
                    }

                    directLine = directLine.Replace(m.Value, "；", StringComparison.Ordinal);
                }

                foreach ((string clause, bool conditional) in SplitClauses(directLine, strength, intelligence, dexterity))
                {
                    if (conditional) continue;
                    foreach (Match m in AggravationPerSecondRegex.Matches(clause))
                    {
                        if (AffixStatCalculator.IsExcludedClause(clause, m, ExcludedKeywords)) continue;
                        double val = SignedEndpointMean(m, clause);
                        aggravationPerSecond += val * item.Mult * item.StackScale;
                        aggravationContribs.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Flat, val));
                    }
                }
            }
        }

        double rawAggravation = aggravationPerSecond;
        double aggravationValue = Math.Clamp(rawAggravation, 0, DefaultAggravationCap);
        rows[CalcAffixStatRow.DotAggravationPerSecond] = BuildAggravationPerSecondRow(
            aggravationValue, rawAggravation, aggravationContribs);

        // 加剧效果倍率 = (1 + 普通加剧效果%) × Π(1 + 额外加剧效果%)，每 1 点加剧值提供 1% × 该倍率额外持续伤害
        double aggravationEffectFactorTotal = 1 + aggravationNormalPct / 100.0;
        foreach (StatAffixContribution c in aggravationEffectRow.Contributions)
        {
            if (c.Kind == StatAffixContributionKind.Extra)
            {
                aggravationEffectFactorTotal *= 1 + c.TotalValue / 100.0;
            }
        }

        double aggravationExtraFactor = 1 + aggravationValue / 100.0 * aggravationEffectFactorTotal;
        double aggravationExtraPct = (aggravationExtraFactor - 1) * 100.0;
        rows[CalcAffixStatRow.DotAggravationExtraDamage] = BuildAggravationExtraRow(
            aggravationExtraPct, aggravationExtraFactor, aggravationValue, aggravationEffectFactorTotal);

        // 5. 收割：基础每秒收割时间、收割时间、收割冷却速度、收割系数
        var baseReapContribs = new List<StatAffixContribution>();
        double baseReapSeconds = 0;
        foreach (AffixStatCalculator.SegmentItem item in segments)
        {
            foreach ((string clause, bool conditional) in SplitClauses(item.Segment, strength, intelligence, dexterity))
            {
                if (conditional) continue;
                foreach (Match m in BaseReapSecondsRegex.Matches(clause))
                {
                    if (IsExcludedClause(clause, m, ExcludedKeywords)) continue;
                    double secs = RangeMean(m, string.Empty);
                    baseReapSeconds += secs * item.Mult * item.StackScale;
                    baseReapContribs.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Flat, secs));
                }
            }
        }

        rows[CalcAffixStatRow.DotBaseReapSecondsPerSecond] = BuildFlatRow(
            CalcAffixStatRow.DotBaseReapSecondsPerSecond, "基础每秒收割时间", baseReapSeconds, baseReapContribs,
            "汇总词缀「造成持续伤害时，收割 0.XX 秒（持续 / 创伤 / 凋零 / 点燃）伤害」中的秒数（区间取均值，天赋按点数放大）。");

        StatAffixResult reapTimeRow = BuildPercentRow(
            CalcAffixStatRow.DotReapTime, "收割时间", segments, ReapTimeRegex, "收割时间", "收割时间",
            out _, out double reapTimeFactor, strength, intelligence, dexterity);
        rows[CalcAffixStatRow.DotReapTime] = reapTimeRow;

        StatAffixResult reapCooldownRow = BuildPercentRow(
            CalcAffixStatRow.DotReapCooldownRecovery, "收割冷却速度", segments, ReapCooldownRegex, "收割回复速度", "收割冷却速度",
            out _, out double reapCooldownFactor, strength, intelligence, dexterity);
        rows[CalcAffixStatRow.DotReapCooldownRecovery] = reapCooldownRow;

        double reapCoefficient = baseReapSeconds * reapTimeFactor * reapCooldownFactor;
        rows[CalcAffixStatRow.DotReapCoefficient] = BuildReapCoefficientRow(
            reapCoefficient, baseReapSeconds, reapTimeFactor, reapCooldownFactor);

        // 6. 地面蓄能速度
        StatAffixResult groundChargeRow = BuildPercentRow(
            CalcAffixStatRow.GroundChargeRecoverySpeed, "地面蓄能速度", segments, GroundChargeRegex, "地面蓄能回复速度", "地面蓄能速度",
            out _, out _, strength, intelligence, dexterity);
        rows[CalcAffixStatRow.GroundChargeRecoverySpeed] = groundChargeRow;

        // 7. 持续秒伤 = 持续点伤 × 伤害提升 × 额外伤害提升 × 收割系数 × 加剧额外增伤
        double normalBonusPct = mergedNormalBonusPct ?? (stats.TryGetValue(CalcAffixStatRow.DamageBonus, out StatAffixResult? db) ? db.FlatTotal : 0);
        double extraDamageFactor = stats.TryGetValue(CalcAffixStatRow.ExtraDamageBonus, out StatAffixResult? edb)
            ? Math.Max(0, edb.ExtraFactor) : 1;
        double damageFactor = 1 + normalBonusPct / 100.0;
        double continuousDps = totalFlat * damageFactor * extraDamageFactor * reapCoefficient * aggravationExtraFactor;
        rows[CalcAffixStatRow.ContinuousDps] = BuildContinuousDpsRow(
            continuousDps, totalFlat, damageFactor, extraDamageFactor, reapCoefficient, aggravationExtraFactor, normalBonusPct);

        return new DotCalculationResult(
            aggravationValue,
            aggravationEffectRow.ResultValue,
            extraAggravationNetPct,
            aggravationExtraPct,
            baseReapSeconds,
            reapTimeRow.ResultValue,
            reapCooldownRow.ResultValue,
            reapCoefficient,
            groundChargeRow.ResultValue,
            traumaStackCap,
            igniteStackCap,
            witherStackCap,
            totalFlat,
            continuousDps,
            rows);
    }

    private static readonly string[] GenericDotTriggers =
    {
        "造成持续伤害时", "造成创伤时", "造成点燃时", "造成凋零时", "造成异常状态时",
    };

    private static readonly string[] ConditionCues =
    {
        "若", "如果", "每", "当", "周围", "范围", "生命健康", "最近", "触发", "期间", "至少", "敌人",
    };

    private static bool IsGenericDotTrigger(string clause)
    {
        foreach (string trigger in GenericDotTriggers)
        {
            if (clause.StartsWith(trigger, StringComparison.Ordinal)) return true;
        }

        return false;
    }

    /// <summary>判断分句是否为条件 / 触发前提（其后续分句的数值不应按无条件常驻计入）。</summary>
    private static bool IsConditionClause(string clause, double strength, double intelligence, double dexterity)
    {
        if (IsGenericDotTrigger(clause)) return false;
        bool isAttributeCondition = clause.Contains("当力量大于敏捷时", StringComparison.Ordinal)
            || clause.Contains("当敏捷大于智慧时", StringComparison.Ordinal)
            || clause.Contains("当智慧大于力量时", StringComparison.Ordinal);
        if (isAttributeCondition)
        {
            return !MatchesAttributeCondition(clause, strength, intelligence, dexterity);
        }

        if (clause.EndsWith("时", StringComparison.Ordinal) || clause.EndsWith("后", StringComparison.Ordinal)) return true;
        foreach (string cue in ConditionCues)
        {
            if (clause.Contains(cue, StringComparison.Ordinal)) return true;
        }

        return false;
    }

    private static bool HasConditionalPrefix(string line, int matchIndex,
        double strength, double intelligence, double dexterity)
    {
        string before = line[..matchIndex];
        foreach (string raw in before.Split(ClauseSeparators, StringSplitOptions.RemoveEmptyEntries))
        {
            string clause = raw.Trim();
            if (clause.Length > 0 && IsConditionClause(clause, strength, intelligence, dexterity)) return true;
        }

        return false;
    }

    private static IEnumerable<(string Clause, bool Conditional)> SplitClauses(
        string segment, double strength, double intelligence, double dexterity)
    {
        foreach (string rawLine in segment.Split('\n'))
        {
            bool conditional = false;
            foreach (string raw in rawLine.Split(ClauseSeparators, StringSplitOptions.RemoveEmptyEntries))
            {
                string clause = raw.Trim();
                if (clause.Length == 0) continue;
                yield return (clause, conditional);
                if (!conditional && IsConditionClause(clause, strength, intelligence, dexterity))
                {
                    conditional = true;
                }
            }
        }
    }

    private static bool IsExcludedAnomalyClause(string clause)
        => clause.Contains("受到", StringComparison.Ordinal)
           || clause.Contains("召唤物", StringComparison.Ordinal)
           || clause.Contains("魔灵", StringComparison.Ordinal)
           || clause.Contains("免疫", StringComparison.Ordinal)
           || clause.Contains("几率", StringComparison.Ordinal)
           || clause.Contains("如果", StringComparison.Ordinal)
           || clause.Contains("最近", StringComparison.Ordinal)
           || clause.Contains("你一直", StringComparison.Ordinal);

    private static bool MatchesAttributeCondition(string clause, double strength, double intelligence, double dexterity)
    {
        if (clause.Contains("当力量大于敏捷时", StringComparison.Ordinal) && !(strength > dexterity)) return false;
        if (clause.Contains("当敏捷大于智慧时", StringComparison.Ordinal) && !(dexterity > intelligence)) return false;
        if (clause.Contains("当智慧大于力量时", StringComparison.Ordinal) && !(intelligence > strength)) return false;
        return true;
    }

    private static int AnomalyIndex(string label) => label switch
    {
        "创伤" => 0,
        "点燃" => 1,
        "凋零" => 2,
        _ => -1,
    };

    private static double ParseDouble(string text)
        => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0;

    private static double RangeMean(Match m, string suffix)
    {
        if (m.Groups["num" + suffix].Success)
        {
            return ParseDouble(m.Groups["num" + suffix].Value);
        }

        return (ParseDouble(m.Groups["lo" + suffix].Value) + ParseDouble(m.Groups["hi" + suffix].Value)) / 2.0;
    }

    private static double SignedEndpointMean(Match m, string clause)
    {
        string numText = m.Groups["num"].Success ? m.Groups["num"].Value : m.Groups["lo"].Value;
        double value = m.Groups["hi"].Success
            ? (ParseDouble(m.Groups["lo"].Value) + ParseDouble(m.Groups["hi"].Value)) / 2.0
            : ParseDouble(numText);
        if (m.Groups["outer"].Value == "-" && !numText.StartsWith('-'))
        {
            value = -Math.Abs(value);
        }

        return value;
    }

    private static bool IsExcludedClause(string clause, Match match, params string[] keywords)
    {
        foreach (string kw in keywords)
        {
            if (clause.Contains(kw, StringComparison.Ordinal)) return true;
        }

        return false;
    }

    private static double SumFlat(
        AffixStatCalculator.SegmentItem[] segments, Regex regex,
        double strength, double intelligence, double dexterity, params string[] extraExclusions)
    {
        double total = 0;
        foreach (AffixStatCalculator.SegmentItem item in segments)
        {
            foreach ((string clause, bool conditional) in SplitClauses(item.Segment, strength, intelligence, dexterity))
            {
                if (conditional) continue;
                foreach (Match m in regex.Matches(clause))
                {
                    if (AffixStatCalculator.IsExcludedClause(clause, m, ExcludedKeywords)) continue;
                    if (IsExcludedClause(clause, m, extraExclusions)) continue;
                    total += SignedEndpointMean(m, clause) * item.Mult * item.StackScale;
                }
            }
        }

        return total;
    }

    private static string Num(double value)
    {
        if (Math.Abs(value) < 1e-9) value = 0;
        return value.ToString("0.##", CultureInfo.InvariantCulture);
    }

    private static string Signed(double value) => (value > 1e-9 ? "+" : string.Empty) + Num(value);

    private static StatAffixResult BuildFlatRow(
        CalcAffixStatRow row, string name, double value, IReadOnlyList<StatAffixContribution> contributions, string formulaHint)
        => new(
            row, name, Num(value), value, value, 0, 1,
            "基础点伤", Num(value), "由各来源词缀求和",
            "来源条数", "匹配到的词缀 / 技能描述条数", $"{contributions.Count} 条",
            "额外乘区", "持续点伤行展示基础点伤，额外伤害在持续秒伤行结算", "×1",
            name, "直接展示基础点伤均值（层数乘算已计入）", formulaHint,
            $"当前暂无「{name}」来源。", contributions);

    private static StatAffixResult BuildAnomalyFlatRow(
        CalcAffixStatRow row, string name, double baseFlat, double value, int stacks,
        IReadOnlyList<StatAffixContribution> contributions)
        => new(
            row, name, Num(value), value, baseFlat, stacks, 1,
            "基础异常点伤", Num(baseFlat), "「附加 X - Y 基础Z伤害」均值 + 武器基础点伤 ×「获得附加点伤 A% - B% 的基础Z伤害」均值",
            "层数上限", "点燃 / 凋零 / 创伤按对应层数上限乘算", $"{stacks} 层",
            "额外乘区", "层数不参与额外乘区", "×1",
            name, $"{Num(baseFlat)} × {stacks} 层 = {Num(value)}",
            $"公式：{name} = 基础异常点伤 × 层数上限（{Num(baseFlat)} × {stacks} = {Num(value)}）。基础点伤来源：①「附加 X - Y 基础Z伤害」区间均值；②「获得附加点伤 A% - B% 的基础Z伤害」= 武器一基础点伤（固有物理与该装备附加局部物理先乘 (1 + 该装备物理%) 再加该装备附加局部非物理）五系之和 × 百分比均值。「额外造成 N 层点燃」不影响点伤。",
            $"当前暂无基础异常点伤词缀（{name} = 0）。", contributions);

    private static StatAffixResult BuildCapRow(
        CalcAffixStatRow row, string name, int cap, int baseCap, string note)
        => new(
            row, name, $"{cap} 层", cap, baseCap, 0, 1,
            "默认层数", $"{baseCap} 层", note,
            "词缀增量", "「+N 上限」词缀合计（按天赋点数放大）", Signed(cap - baseCap) + " 层",
            "额外乘区", "层数上限不参与额外乘区", "×1",
            name, note,
            $"公式：{name} = 默认 {baseCap} 层 + Σ「+N 上限」词缀。{note}",
            $"默认 {baseCap} 层。", Array.Empty<StatAffixContribution>());

    private static StatAffixResult BuildAggravationPerSecondRow(
        double value, double rawValue, IReadOnlyList<StatAffixContribution> contributions)
        => new(
            CalcAffixStatRow.DotAggravationPerSecond, "每秒加剧值", Num(value), value, value, 0, 1,
            "基础值", Num(value), "「每秒施加加剧值」合计 + 「每 +N% 加剧效果，+M 每秒施加加剧值」折算",
            "原始合计", "封顶前每秒施加加剧值合计", Num(rawValue),
            "加剧上限", "按帮助手册上限 100 点封顶", $"{DefaultAggravationCap} 点",
            "最终每秒加剧值", rawValue > DefaultAggravationCap ? $"原始 {Num(rawValue)} 已按上限 {DefaultAggravationCap} 封顶" : "未触及上限",
            "公式：每秒加剧值 = min(100, Σ「每秒施加加剧值」+「每 +N% 加剧效果，+M 每秒施加加剧值」按加剧效果折算)；天赋按投入点数放大，召唤物 / 敌人归属不计入。",
            "当前词缀列表中暂无「每秒施加加剧值」词缀（每秒加剧值 = 0）。", contributions);

    private static StatAffixResult BuildAggravationExtraRow(
        double pct, double factor, double aggravationValue, double effectFactor)
        => new(
            CalcAffixStatRow.DotAggravationExtraDamage, "加剧额外增伤", Signed(pct) + "%", pct,
            aggravationValue, pct, factor,
            "每秒加剧值", Num(aggravationValue) + " 点", "每点加剧值提供 1% 额外持续伤害（上限 100 点）",
            "加剧效果倍率", "(1 + 加剧效果%) × Π(1 + 额外加剧效果%)", "×" + Num(effectFactor),
            "额外持续伤害", "加剧额外增伤 = 1 + 加剧值 ÷ 100 × 加剧效果倍率", "×" + Num(factor),
            "加剧值额外增伤", "以百分点展示（×倍率 − 1）× 100%",
            "公式：加剧额外增伤倍率 = 1 + 每秒加剧值 ÷ 100 × (1 + 加剧效果%) × Π(1 + 额外加剧效果%)；行值显示折算额外持续伤害百分点。",
            "当前无加剧值来源：加剧额外增伤 +0%（×1）。", Array.Empty<StatAffixContribution>());

    private static StatAffixResult BuildReapCoefficientRow(
        double value, double baseSeconds, double reapTimeFactor, double reapCooldownFactor)
        => new(
            CalcAffixStatRow.DotReapCoefficient, "收割系数", Num(value), value, value, 0, 1,
            "基础每秒收割时间", Num(baseSeconds) + " 秒", "「收割 X 秒持续伤害」词缀秒数合计",
            "收割时间 / 冷却速度乘区", "每秒收割时间 × (1 + 收割时间) × (1 + 收割冷却速度)",
            $"×{Num(reapTimeFactor)} × {Num(reapCooldownFactor)}",
            "额外乘区", "收割时间与收割冷却速度合并乘区", "×" + Num(reapTimeFactor * reapCooldownFactor),
            "收割系数", "每秒可结算的持续伤害秒数",
            "公式：收割系数 = 基础每秒收割时间 × (1 + 收割时间) × (1 + 收割冷却速度)。",
            "当前无「收割 X 秒持续伤害」词缀：基础每秒收割时间 = 0，收割系数 = 0。",
            Array.Empty<StatAffixContribution>());

    private static StatAffixResult BuildContinuousDpsRow(
        double dps, double flat, double damageFactor, double extraFactor, double reapCoefficient, double aggravationFactor,
        double normalBonusPct)
        => new(
            CalcAffixStatRow.ContinuousDps, "持续秒伤", DpsCalculator.FormatDps(dps), dps, flat, 0, 1,
            "持续点伤", Num(flat), "五系技能持续点伤 + 创伤 / 点燃 / 凋零点伤（已乘对应层数上限）",
            "伤害提升", "普通伤害加成合计", "×" + Num(damageFactor) + $"（+{Num(normalBonusPct)}%）",
            "额外伤害提升", "额外伤害加成乘区", "×" + Num(extraFactor),
            "收割 × 加剧", $"收割系数 ×{Num(reapCoefficient)} × 加剧额外增伤 ×{Num(aggravationFactor)} = ×{Num(reapCoefficient * aggravationFactor)}",
            "公式：持续秒伤 = 持续点伤 × 伤害提升 × 额外伤害提升 × 收割系数 × 加剧额外增伤（仅「计算模式」为持续时显示）。",
            "当前无持续点伤来源：持续秒伤 = 0。", Array.Empty<StatAffixContribution>());

    private static StatAffixResult BuildPercentRow(
        CalcAffixStatRow row, string name, AffixStatCalculator.SegmentItem[] segments, Regex regex,
        string keyword, string displayLabel, out double normalPct, out double factor,
        double strength, double intelligence, double dexterity)
    {
        var contributions = new List<StatAffixContribution>();
        foreach (AffixStatCalculator.SegmentItem item in segments)
        {
            if (!item.Segment.Contains(keyword, StringComparison.Ordinal)) continue;
            foreach ((string clause, bool conditional) in SplitClauses(item.Segment, strength, intelligence, dexterity))
            {
                if (conditional) continue;
                if (!clause.Contains(keyword, StringComparison.Ordinal)) continue;
                foreach (Match m in regex.Matches(clause))
                {
                    if (!AffixStatCalculator.MatchGenericOtherStat(clause, m, out double value, out bool isExtra) || value == 0)
                    {
                        continue;
                    }

                    contributions.Add(AffixStatCalculator.CreateContribution(
                        item, isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value));
                }
            }
        }

        AffixStatCalculator.AccumulateKinds(contributions, out _, out normalPct, out double extraFactor, out int extraCount);
        double actual = Math.Max(0, (100 + normalPct) * extraFactor);
        double net = actual - 100;
        factor = actual / 100.0;
        return new StatAffixResult(
            row, name, Signed(net) + "%", net, normalPct, net, extraFactor,
            "基础效果", "100%", $"基础{displayLabel}视为 100%（行值已扣除该基础值）",
            "普通提高合计", $"通用「{keyword}」非额外百分点相加", Signed(normalPct) + "%",
            "额外乘区", $"额外「{keyword}」词缀独立相乘（共 {extraCount} 条）", "×" + Num(extraFactor),
            $"实际{displayLabel}", $"行值 = 实际{displayLabel} − 100%",
            $"公式：实际{displayLabel} = (100% + 通用「{keyword}」普通提高% 合计) × Π（1 + 额外「{keyword}」% ÷ 100），行值显示扣除基础 100% 后的净增益；召唤物 / 条件 / 几率 / 上限文本不计入。",
            $"当前词缀列表中暂无通用「{keyword}」词缀（基础 100%，行值显示 0%）。", contributions);
    }

    private static StatAffixResult BuildExtraPercentRow(
        CalcAffixStatRow row, string name, IReadOnlyList<StatAffixContribution> parentContributions,
        double netPct, double factor)
    {
        var extraContribs = parentContributions.Where(c => c.Kind == StatAffixContributionKind.Extra).ToList();
        return new StatAffixResult(
            row, name, Signed(netPct) + "%", netPct, 0, netPct, factor,
            "基础乘区", "×1", "无额外加剧效果词缀时额外乘区为 ×1",
            "额外词缀条数", "匹配到的「额外加剧效果」词缀条数", $"{extraContribs.Count} 条",
            "额外乘区增益", "额外词缀独立相乘后的净增益", Signed(netPct) + "%",
            name, "行值 = (Π(1 + 额外加剧效果%) − 1) × 100%",
            "公式：额外加剧效果 = [Π（1 + 额外「加剧效果」% ÷ 100）− 1] × 100%，与「加剧效果」普通提高共同提升每点加剧值的 1% 额外持续伤害。",
            "当前词缀列表中暂无「额外加剧效果」词缀。", extraContribs);
    }
}
