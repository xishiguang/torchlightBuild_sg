using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Heroes;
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
///   <item>持续伤害专属词缀（仅「持续」计算模式生效，直击 / 召唤模式不计入）：
///   「+N% 持续伤害」与通用普通增伤同池相加；「+N% 火焰持续伤害」等元素限定只作用于对应元素持续池；
///   「额外 +N% 持续伤害」独立乘区，与通用额外伤害乘区相乘。</item>
///   <item>持续秒伤 = Σ_元素 元素持续池 × (1 + (通用普通增伤 + 持续伤害加成 + 该元素持续伤害加成) ÷ 100)
///   × 通用额外伤害乘区 × 额外持续伤害乘区 × 收割系数 × 加剧额外增伤（仅持续模式显示）。</item>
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

    // 第八批（2027-01-01，纵火）：「造成68% 基础伤害的持续火焰伤害」→ 持续点伤 = 召唤物基础伤害（Minion 表 damage）× N%。
    private static readonly Regex SummonBaseDotRegex = new(
        @"造成\s*(?<pct>\d+(?:\.\d+)?)\s*%\s*基础伤害的持续\s*(?<elem>物理|火焰|冰冷|冰霜|闪电|腐蚀)伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 直接异常基础点伤：「附加 125 - 230 基础点燃伤害」「附加 (200-250) - (350-400) 基础点燃伤害」
    private static readonly Regex AnomalyBaseFlatRegex = new(
        @"(?<prefix>附加)\s*" + RangeToken1 + @"\s*[-–~]\s*" + RangeToken2 + @"\s*基础\s*(?<anom>创伤|点燃|凋零)伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 武器基础点伤转换异常基础点伤：「获得附加点伤 100% - 120% 的基础凋零伤害」
    // 「附加 10 - 10 异常基础伤害」：未指定类型的异常基础点伤，同时计入创伤 / 点燃 / 凋零。
    private static readonly Regex AnomalyGenericBaseFlatRegex = new(
        @"附加\s*" + RangeToken1 + @"\s*[-–~]\s*" + RangeToken2 + @"\s*异常基础伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex DurationAffixRegex = new(
        @"(?<extra>额外\s*)?(?:(?<outer>[+-])\s*)?" + NumToken + @"\s*%\s*(?<label>点燃持续时间|创伤持续时间|凋零持续时间|异常状态持续时间)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static (double NormalPct, double ExtraFactor, List<StatAffixContribution> Contributions) CollectDurationAffixes(
        AffixStatCalculator.SegmentItem[] segments, string label)
    {
        double normal = 0;
        double extraFactor = 1.0;
        var contribs = new List<StatAffixContribution>();
        foreach (AffixStatCalculator.SegmentItem item in segments)
        {
            if (!item.Segment.Contains(label, StringComparison.Ordinal)) continue;
            foreach (Match m in DurationAffixRegex.Matches(item.Segment))
            {
                if (m.Groups["label"].Value != label) continue;
                if (IsExcludedClause(item.Segment, m, "受到", "免疫", "无法")) continue;
                if (!AffixStatCalculator.TryGetSignedValue(item.Segment, m, out double value) || value == 0) continue;
                bool extra = m.Groups["extra"].Success || AffixStatCalculator.IsExtraMatch(item.Segment, m);
                double scaled = value * item.Mult * item.StackScale;
                StatAffixContribution c = AffixStatCalculator.CreateContribution(item,
                    extra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value);
                if (extra) extraFactor *= Math.Max(0, 1 + scaled / 100.0);
                else normal += scaled;
                contribs.Add(c);
            }
        }
        return (normal, extraFactor, contribs);
    }

    private static StatAffixResult BuildDurationRow(
        CalcAffixStatRow row, string name, double seconds, double baseSeconds, double normalPct, double extraFactor,
        IReadOnlyList<StatAffixContribution> contributions)
    {
        string text = seconds.ToString("0.##", CultureInfo.InvariantCulture) + " 秒";
        return new StatAffixResult(
            row, name, text, seconds, 0, normalPct, extraFactor,
            "基础持续时间", baseSeconds.ToString("0.##", CultureInfo.InvariantCulture) + " 秒", $"{name}基础为 {baseSeconds.ToString("0.##", CultureInfo.InvariantCulture)} 秒",
            "普通提高合计", $"「{name}」+「异常状态持续时间」普通百分点合计（共 {contributions.Count} 条）", Signed(normalPct) + "%",
            "额外乘区", $"额外「{name} / 异常状态持续时间」独立相乘", "×" + Num(extraFactor),
            name, "显示保留两位小数",
            $"公式：{name} = 基础 {baseSeconds.ToString("0.##", CultureInfo.InvariantCulture)} 秒 ×（1 +（专属持续时间普通% + 异常状态持续时间普通%）÷ 100）× 额外乘区。",
            $"当前词缀列表中暂无影响{name}的词缀。", contributions);
    }

    private static readonly Regex AnomalyWeaponConversionRegex = new(
        @"获得附加点伤\s*" + RangeToken1 + @"\s*%\s*[-–~]\s*" + RangeToken2 + @"\s*%\s*的\s*基础\s*(?<anom>创伤|点燃|凋零)伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「获得附加点伤 10% - 10% 的异常基础伤害」：未指定异常类型的武器点伤转换，同时计入创伤 / 点燃 / 凋零。
    private static readonly Regex AnomalyGenericWeaponConversionRegex = new(
        @"获得附加点伤\s*" + RangeToken1 + @"\s*%\s*[-–~]\s*" + RangeToken2 + @"\s*%\s*的\s*异常基础伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「地面蓄能回复速度固定为默认值的 (310-350)%」：锁定地面蓄能回复速度为指定值（覆盖其他回复速度加成）。
    private static readonly Regex GroundChargeFixedRegex = new(
        @"地面蓄能回复速度固定为默认值的\s*" + RangeTokenSingle + @"\s*%",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「至少拥有 N 层 灵动/坚韧/聚能 祝福时，…」：祝福层数阈值条件已由 BlessingSegmentEvaluator（MaterializeSegments）处理，
    // 通过阈值的分段中该前缀不作为「条件分句」跳过后续数值。
    private static readonly Regex BlessingThresholdClauseRegex = new(
        @"(?:至少\s*拥有|拥有\s*至少|至少\s*有|至少)\s*\d+\s*层\s*(?:聚能|坚韧|灵动)\s*祝福",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「造成点燃时，扩散点燃，并额外 +(15-60)% 周围的敌人所受到的点燃伤害」（2027-01-01，蚀焰）：
    // 用户口径「默认计算为额外点燃伤害」——按额外乘区仅作用于点燃持续池（火焰异常池），区间取上限。
    private static readonly Regex IgniteSpreadExtraRegex = new(
        @"额外\s*\+?\s*(?:\(\s*(?<lo>\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>\d+(?:\.\d+)?)\s*\)|(?<num>\d+(?:\.\d+)?))\s*%\s*周围的?敌人所受到的\s*点燃伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>「造成点燃时，扩散点燃，并额外 +N% 周围的敌人所受到的点燃伤害」：返回点燃异常池额外乘区（无则 1）。</summary>
    private static double CollectIgniteSpreadExtraFactor(AffixStatCalculator.SegmentItem[] segments)
    {
        double factor = 1.0;
        foreach (AffixStatCalculator.SegmentItem item in segments)
        {
            if (!item.Segment.Contains("扩散点燃", StringComparison.Ordinal)
                || !item.Segment.Contains("点燃伤害", StringComparison.Ordinal))
            {
                continue;
            }

            foreach (Match m in IgniteSpreadExtraRegex.Matches(item.Segment))
            {
                double v = m.Groups["hi"].Success ? ParseDouble(m.Groups["hi"].Value) : ParseDouble(m.Groups["num"].Value);
                v *= item.Mult * item.StackScale;
                if (Math.Abs(v) < 1e-9) continue;
                factor *= Math.Max(0.0, 1.0 + v / 100.0);
            }
        }

        return factor;
    }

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

    // 持续伤害专属增伤：「+12% 持续伤害」「+(17-22)% 持续伤害」「+9% 火焰持续伤害」「额外 +8% 持续伤害」「额外 36.5% 持续伤害」
    // 注意：仅匹配「数字% + [元素]持续伤害」形态；「受到持续伤害」「每秒造成 X 持续 Y 伤害」「持续 X 秒」等不匹配
    private const string DotElementLabel = "物理|火焰|冰冷|冰霜|闪电|腐蚀|元素";
    private static readonly Regex DotDamageBonusRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + NumToken + @"\s*(?<pct>%)\s*(?<label>(?<elem>" + DotElementLabel + @")?持续伤害)(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 异常伤害专属：「+9% 异常伤害」「额外 +25% 异常伤害」「额外 +30% 攻击造成的异常伤害」「额外 45.5% 投射物造成的异常伤害」
    // 「额外 43.5% 范围技能造成的异常伤害」「+(78-85)% 异常伤害加深」；带标签限定的按所选技能标签生效（光环被动·精准投射 / 领域扩张）
    private static readonly Regex AnomalyDamageBonusRegex = new(
        @"(?<extra>额外\s*)?(?:(?<outer>[+-])\s*)?" + NumToken +
        @"\s*(?<pct>%)\s*(?<label>(?:(?<scope>攻击|投射物|范围技能)造成的)?异常伤害)(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static bool AnomalyScopeApplies(string scope, Skill? selectedSkill, bool isAttack)
        => scope switch
        {
            "攻击" => isAttack,
            "投射物" => selectedSkill is not null && selectedSkill.HasTag("投射物"),
            "范围技能" => selectedSkill is not null && selectedSkill.HasTag("范围"),
            _ => true,
        };

    private static readonly Regex AnomalyDamageDeepenRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + NumToken + @"\s*(?<pct>%)\s*(?<label>异常伤害加深)(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「造成伤害时，敌人每有一种异常状态，额外 +8% 异常伤害（叠乘）」：按配置页敌人拥有的异常状态数量叠乘。
    private static readonly Regex EnemyAilmentAnomalyDamageRegex = new(
        @"敌人每有一种异常状态\s*[，,]?\s*(?<extra>额外\s*)?(?:(?<outer>[+-])\s*)?" + NumToken +
        @"\s*%\s*异常伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>
    /// 「敌人每有一种异常状态，额外 +N% 异常伤害（叠乘）」：按敌人异常状态数量 N 计算 (1 + N% ÷ 100)^N 的独立乘区。
    /// 数量取自配置页敌人拥有的异常（点燃 / 创伤 / 凋零 / 冰结 / 冻结 / 麻痹），无异常时乘区为 1。
    /// </summary>
    private static double CollectEnemyAilmentAnomalyFactor(AffixStatCalculator.SegmentItem[] segments, int enemyStatusCount)
    {
        double factor = 1.0;
        foreach (AffixStatCalculator.SegmentItem item in segments)
        {
            if (!item.Segment.Contains("每有一种异常状态", StringComparison.Ordinal)) continue;
            foreach (string rawLine in item.Segment.Split('\n'))
            {
                if (!rawLine.Contains("异常伤害", StringComparison.Ordinal)) continue;
                foreach (Match m in EnemyAilmentAnomalyDamageRegex.Matches(rawLine))
                {
                    string numText = m.Groups["hi"].Success ? m.Groups["hi"].Value : m.Groups["num"].Value;
                    if (!double.TryParse(numText, NumberStyles.Float, CultureInfo.InvariantCulture, out double per) || per == 0) continue;
                    if (m.Groups["outer"].Value == "-" && per > 0) per = -per;
                    double scaled = per * item.Mult * item.StackScale;
                    factor *= Math.Pow(Math.Max(0, 1 + scaled / 100.0), enemyStatusCount);
                }
            }
        }

        return factor;
    }

    private static readonly string[] DotAffixExcludedKeywords =
    {
        "受到", "敌人", "召唤物", "魔灵", "智械", "幻影", "哨卫", "宠物", "被辅助技能",
        "无法", "扩散", "随机", "转化", "免疫", "额外增加", "持续时间", "持续伤害状态", "该技能",
    };

    private static readonly string[] ExcludedKeywords =
    {
        "召唤物", "魔灵", "智械", "幻影", "哨卫", "宠物", "敌人", "受到", "如果", "最近",
        "几率", "上限", "固定为", "该技能", "被辅助技能", "暴击时", "范围内", "最多", "变本加厉",
    };

    /// <summary>
    /// 所选技能是否为持续伤害技能（当前有效等级描述含「每秒造成 X 持续 Y 伤害」，
    /// 或召唤物技能行「造成 N% 基础伤害的持续 Y 伤害」如纵火；增益专属技能除外）。
    /// </summary>
    public static bool IsDotSkill(Skill? skill, int level = 20)
    {
        if (skill is null) return false;
        string text = skill.TextAt(level);
        if (SkillDotRegex.IsMatch(text)) return true;
        return !SkillCalcModeRules.IsBuffOnly(skill) && SummonBaseDotRegex.IsMatch(text);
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
        double? mergedNormalBonusPct = null,
        DamageCalcMode calcMode = DamageCalcMode.Dot,
        SpacetimeElapseValues? spacetime = null,
        bool isBlurActive = false,
        int enemyDamageAilmentCount = 0,
        bool enemyAggravationCapped = true,
        IReadOnlyList<StatAffixContribution>? supportDotContributions = null,
        MovementAffixEffects? movement = null,
        int enemyStatusCount = 0,
        double supportAggravationPerSecond = 0,
        double supportAggravationEffectExtraFactor = 1.0,
        IReadOnlyList<StatAffixContribution>? supportAggravationContributions = null,
        LayerStateSnapshot? layerStates = null,
        int nearbyEnemyCount = 1,
        bool hasBarrier = false,
        SkillInnateAffixResult? skillInnate = null,
        double curseDotTakenFactor = 1.0,
        IReadOnlyDictionary<CalcAffixStatRow, IReadOnlyList<StatAffixContribution>>? supportRowContributions = null,
        IReadOnlyList<StatAffixContribution>? supportAilmentChanceContributions = null,
        TorchlightBuild.Core.Heroes.SelenaTideResult? tide = null)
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
            // 熔火贯注：火石（华贵）派生（熔火打击）：描述原文「然后对这些敌人每秒造成 498 持续火焰伤害」，
            // 需放宽「敌人」排除词，使 498 计入火焰持续点伤（2027-01-02）。
            bool flintDerived = FlameFocusFlintSkill.IsDerivedSkill(selectedSkill);
            foreach (string rawLine in skillText.Split('\n'))
            {
                string line = rawLine.Trim();
                foreach (Match m in SkillDotRegex.Matches(line))
                {
                    int elem = BasicFlatElements.FromLabel(m.Groups["elem"].Value);
                    if (elem < 0) continue;
                    if (flintDerived
                        ? AffixStatCalculator.IsExcludedClause(line, m, "受到", "召唤物")
                        : AffixStatCalculator.IsExcludedClause(line, m, "受到", "敌人", "召唤物")) continue;
                    double val = ParseDouble(m.Groups["n"].Value);
                    elementFlat[elem] += val;
                    string clause = AffixStatCalculator.ClauseAround(line, m);
                    elementContribs[elem].Add(new StatAffixContribution(
                        "技能", selectedSkill.Name, "主动技能", "技能描述", $"Lv.{selectedSkillLevel}",
                        "持续伤害", clause, StatAffixContributionKind.Flat, val, 1));
                }
            }

            // 第八批（2027-01-01，用户口径「纵火按持续技能处理」）：
            // 「造成68% 基础伤害的持续火焰伤害」→ 持续点伤 = 召唤物基础伤害（Minion 表 damage 列）× N%。
            SummonSkillDamageInfo? summonDot = SummonSkillDamageResolver.Resolve(
                selectedSkill, selectedSkillLevel, SummonSkillDamageResolver.DotKind);
            if (summonDot is not null)
            {
                elementFlat[summonDot.Element] += summonDot.Value;
                elementContribs[summonDot.Element].Add(new StatAffixContribution(
                    "技能", selectedSkill.Name, "主动技能", "技能描述", $"Lv.{selectedSkillLevel}",
                    "持续伤害", summonDot.Line, StatAffixContributionKind.Flat, summonDot.Value, 1,
                    CustomLabel: "召唤物基础持续伤害"));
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
                elementRows[i], $"{elementShortNames[i]}持续伤害", elementFlat[i], elementContribs[i],
                "仅来自所选技能描述中的「每秒造成 X 持续 Y 伤害」（召唤物技能「造成 N% 基础伤害的持续 X 伤害」按召唤物基础伤害 × N% 计入），当前无法通过其他途径增加。");
        }

        // 2. 异常基础点伤（直接「附加 X - Y 基础 Z 伤害」 + 武器基础点伤转换）
        double[] weaponBase = BasicFlatDamageCalculator.ComputeWeaponBaseFlat(weapon, luck);
        double weaponFlatTotal = weaponBase.Sum();
        double[] anomalyBase = new double[3]; // 创伤 / 点燃 / 凋零
        var anomalyContribs = new List<StatAffixContribution>[3];
        for (int i = 0; i < 3; i++) anomalyContribs[i] = new List<StatAffixContribution>();
        // 冰焰·欢愉之焰 追忆复苏「甜痛」：拥有 20 级精密 侵蚀贯注增益 → 附加基础凋零伤害。
        if (traitEffects?.Gemma is { AddedWitherFlatMean: > 0 } gemmaWitherFlat)
        {
            anomalyBase[2] += gemmaWitherFlat.AddedWitherFlatMean;
            anomalyContribs[2].Add(new StatAffixContribution("角色", "追忆复苏 · 甜痛", "追忆复苏", "复苏词缀", "Lv.20", "精密 侵蚀贯注增益",
                $"拥有 20 级精密 侵蚀贯注增益：附加基础凋零伤害（均值 {Num(gemmaWitherFlat.AddedWitherFlatMean)}）",
                StatAffixContributionKind.BaseDamage, gemmaWitherFlat.AddedWitherFlatMean, 1, "侵蚀贯注增益"));
        }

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

                foreach (Match m in AnomalyGenericBaseFlatRegex.Matches(clause))
                {
                    if (IsExcludedClause(clause, m, "获得附加点伤", "受到", "几率", "免疫", "召唤物", "魔灵")) continue;
                    double mean = (RangeMean(m, "1") + RangeMean(m, "2")) / 2.0;
                    for (int idx = 0; idx < 3; idx++)
                    {
                        anomalyBase[idx] += mean * item.Mult * item.StackScale;
                        anomalyContribs[idx].Add(AffixStatCalculator.CreateContribution(
                            item, StatAffixContributionKind.BaseDamage, mean));
                    }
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

                // 「获得附加点伤 A% - B% 的异常基础伤害」：未指定异常类型，同时计入创伤 / 点燃 / 凋零。
                foreach (Match m in AnomalyGenericWeaponConversionRegex.Matches(clause))
                {
                    if (weaponFlatTotal <= 0) continue;
                    double pctMean = (RangeMean(m, "1") + RangeMean(m, "2")) / 2.0;
                    double converted = weaponFlatTotal * pctMean / 100.0;
                    for (int idx = 0; idx < 3; idx++)
                    {
                        anomalyBase[idx] += converted * item.Mult * item.StackScale;
                        anomalyContribs[idx].Add(AffixStatCalculator.CreateContribution(
                            item, StatAffixContributionKind.BaseDamage, converted));
                    }
                }
            }
        }

        // 技能自带「该技能附加 X - Y 基础创伤 / 点燃 / 凋零伤害」（2027-01-01）：区间均值直接计入对应异常基础点伤。
        if (skillInnate is { HasAnyEffect: true } innateForFlat)
        {
            AddInnateAnomalyFlat(innateForFlat, SkillInnateEffect.AddedTraumaFlat, 0, anomalyBase, anomalyContribs);
            AddInnateAnomalyFlat(innateForFlat, SkillInnateEffect.AddedIgniteFlat, 1, anomalyBase, anomalyContribs);
            AddInnateAnomalyFlat(innateForFlat, SkillInnateEffect.AddedWitherFlat, 2, anomalyBase, anomalyContribs);
        }

        // 3. 异常层数上限（点燃默认 1 + 「+N 点燃上限」；凋零默认 30；创伤默认 1 + 「+N 创伤上限」）
        //    注意「额外造成 1 层点燃」是独立词缀，不进入点燃上限、不影响点伤。
        double igniteCapBonus = SumFlat(segments, IgniteCapRegex, strength, intelligence, dexterity, "额外造成", "被辅助技能", "对麻痹的敌人");
        double traumaCapBonus = SumFlat(segments, TraumaCapRegex, strength, intelligence, dexterity, "被辅助技能", "敌人");
        double witherCapBonus = SumFlat(segments, WitherCapRegex, strength, intelligence, dexterity, "被辅助技能", "敌人");
        int igniteStackCap = Math.Max(1, DefaultIgniteStackCap + (int)Math.Round(igniteCapBonus, MidpointRounding.AwayFromZero));
        int traumaStackCap = Math.Max(1, DefaultTraumaStackCap + (int)Math.Round(traumaCapBonus, MidpointRounding.AwayFromZero));
        int witherStackCap = Math.Max(1, DefaultWitherStackCap + (int)Math.Round(witherCapBonus, MidpointRounding.AwayFromZero));

        // 行名按计算页「伤害异常」菜单清单统一为「创伤 / 点燃 / 凋零」（同名行靠明细与悬浮提示区分：概率 / 层数上限 / 持续时间）。
        rows[CalcAffixStatRow.DotTraumaStackCap] = BuildCapRow(
            CalcAffixStatRow.DotTraumaStackCap, "创伤", "创伤层数上限", traumaStackCap, DefaultTraumaStackCap,
            $"基础 {DefaultTraumaStackCap} 层 +「+N 创伤上限」合计 {traumaCapBonus:0.##} 层");
        rows[CalcAffixStatRow.DotIgniteStackCap] = BuildCapRow(
            CalcAffixStatRow.DotIgniteStackCap, "点燃", "点燃层数上限", igniteStackCap, DefaultIgniteStackCap,
            $"基础 {DefaultIgniteStackCap} 层 +「+N 点燃上限」合计 {igniteCapBonus:0.##} 层；「额外造成 N 层点燃」不影响点伤");
        rows[CalcAffixStatRow.DotWitherStackCap] = BuildCapRow(
            CalcAffixStatRow.DotWitherStackCap, "凋零", "凋零层数上限", witherStackCap, DefaultWitherStackCap,
            $"默认满层 {DefaultWitherStackCap} 层 +「+N 凋零层数上限」合计 {witherCapBonus:0.##} 层");

        // 3.5 异常持续时间：点燃 / 创伤基础 4 秒，凋零基础 1.5 秒；通用「异常状态持续时间」同时作用于三类。
        (double genericNormal, double genericExtra, List<StatAffixContribution> genericContribs) = CollectDurationAffixes(segments, "异常状态持续时间");
        if (supportRowContributions is not null
            && supportRowContributions.TryGetValue(CalcAffixStatRow.DotAilmentDuration, out IReadOnlyList<StatAffixContribution>? supportAilmentDuration)
            && supportAilmentDuration.Count > 0)
        {
            genericContribs.AddRange(supportAilmentDuration);
            foreach (StatAffixContribution c in supportAilmentDuration)
            {
                if (c.Kind == StatAffixContributionKind.Extra) genericExtra *= Math.Max(0, 1 + c.TotalValue / 100.0);
                else genericNormal += c.TotalValue;
            }
        }
        (double igniteNormal, double igniteExtra, List<StatAffixContribution> igniteContribs) = CollectDurationAffixes(segments, "点燃持续时间");
        (double traumaNormal, double traumaExtra, List<StatAffixContribution> traumaContribs) = CollectDurationAffixes(segments, "创伤持续时间");
        (double witherNormal, double witherExtra, List<StatAffixContribution> witherContribs) = CollectDurationAffixes(segments, "凋零持续时间");

        double igniteDuration = 4.0 * Math.Max(0, 1 + (genericNormal + igniteNormal) / 100.0) * genericExtra * igniteExtra;
        double traumaDuration = 4.0 * Math.Max(0, 1 + (genericNormal + traumaNormal) / 100.0) * genericExtra * traumaExtra;
        double witherDuration = 1.5 * Math.Max(0, 1 + (genericNormal + witherNormal) / 100.0) * genericExtra * witherExtra;
        double genericDurationNet = Math.Max(0, (100 + genericNormal) * genericExtra) - 100;

        // 行名按计算页「伤害异常」菜单清单统一为「点燃 / 创伤 / 凋零」（与概率、层数上限同名，靠明细与悬浮提示区分）。
        rows[CalcAffixStatRow.DotIgniteDuration] = BuildDurationRow(
            CalcAffixStatRow.DotIgniteDuration, "点燃", igniteDuration, 4.0, genericNormal + igniteNormal, genericExtra * igniteExtra,
            genericContribs.Concat(igniteContribs).ToList());
        rows[CalcAffixStatRow.DotTraumaDuration] = BuildDurationRow(
            CalcAffixStatRow.DotTraumaDuration, "创伤", traumaDuration, 4.0, genericNormal + traumaNormal, genericExtra * traumaExtra,
            genericContribs.Concat(traumaContribs).ToList());
        rows[CalcAffixStatRow.DotWitherDuration] = BuildDurationRow(
            CalcAffixStatRow.DotWitherDuration, "凋零", witherDuration, 1.5, genericNormal + witherNormal, genericExtra * witherExtra,
            genericContribs.Concat(witherContribs).ToList());
        rows[CalcAffixStatRow.DotAilmentDuration] = new StatAffixResult(
            CalcAffixStatRow.DotAilmentDuration, "异常状态", Signed(genericDurationNet) + "%", genericDurationNet,
            0, genericDurationNet, genericExtra,
            "基础效果", "0%", "通用异常状态持续时间词缀基础为 0%",
            "普通提高合计", $"「+N% 异常状态持续时间」普通百分点相加（共 {genericContribs.Count} 条）", Signed(genericNormal) + "%",
            "额外乘区", "额外「异常状态持续时间」独立相乘", "×" + Num(genericExtra),
            "异常状态持续时间", "通用加成同时作用于点燃 / 创伤 / 凋零持续时间",
            "公式：通用异常状态持续时间 = (100% + Σ「+N% 异常状态持续时间」) × 额外乘区 − 100%；点燃 / 创伤 / 凋零持续时间各自再与对应专属词缀相加后再乘额外乘区。",
            "当前词缀列表中暂无「异常状态持续时间」词缀。", genericContribs);

        double traumaFlat = anomalyBase[0] * traumaStackCap;
        double igniteFlat = anomalyBase[1] * igniteStackCap;
        double witherFlat = anomalyBase[2] * witherStackCap;
        // 2027-01-01 口径（用户确认）：持续菜单「基础创伤 / 点燃 / 凋零伤害」三行只显示基础点伤（不乘层数上限）；
        // 层数上限仅继续在持续秒伤内部乘算（traumaFlat / igniteFlat / witherFlat）。
        rows[CalcAffixStatRow.DotTraumaFlat] = BuildAnomalyFlatRow(
            CalcAffixStatRow.DotTraumaFlat, "基础创伤伤害", anomalyBase[0], traumaFlat, traumaStackCap, anomalyContribs[0]);
        rows[CalcAffixStatRow.DotIgniteFlat] = BuildAnomalyFlatRow(
            CalcAffixStatRow.DotIgniteFlat, "基础点燃伤害", anomalyBase[1], igniteFlat, igniteStackCap, anomalyContribs[1]);
        rows[CalcAffixStatRow.DotWitherFlat] = BuildAnomalyFlatRow(
            CalcAffixStatRow.DotWitherFlat, "基础凋零伤害", anomalyBase[2], witherFlat, witherStackCap, anomalyContribs[2]);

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
        // 条件类加剧效果（2027-01-02）：周围敌人数量 / 迷踪每点迷踪值 → 计入加剧效果普通提高。
        var conditionalAggravationContribs = new List<StatAffixContribution>();
        double conditionalAggravationPct = 0;
        CollectConditionalAggravation(
            segments, isBlurActive, nearbyEnemyCount, conditionalAggravationContribs, ref conditionalAggravationPct);
        if (conditionalAggravationContribs.Count > 0)
        {
            aggravationEffectRow = InjectPercentRow(aggravationEffectRow, conditionalAggravationPct, conditionalAggravationContribs);
            aggravationNormalPct += conditionalAggravationPct;
            aggravationEffectFactor = (100 + aggravationNormalPct) / 100.0 * aggravationEffectRow.ExtraFactor;
        }

        rows[CalcAffixStatRow.DotAggravationEffect] = aggravationEffectRow;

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
        // 辅助技能（如催化剂「对敌人施加 N 点加剧值，冷却 S 秒」）提供的每秒加剧值：按 N ÷ S × 覆盖率计入（封顶前累加）。
        if (supportAggravationPerSecond != 0)
        {
            rawAggravation += supportAggravationPerSecond;
        }
        double aggravationValue = Math.Clamp(rawAggravation, 0, DefaultAggravationCap);
        if (supportAggravationContributions is { Count: > 0 })
        {
            // 明细展示：按「点加剧值」/「效果」文本区分来源行归属（每秒加剧值行 vs 额外加剧效果行）。
            foreach (StatAffixContribution c in supportAggravationContributions)
            {
                if (c.Text.Contains("加剧值", StringComparison.Ordinal)) aggravationContribs.Add(c);
            }
        }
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

        // 辅助技能（如催化剂「加剧对被辅助技能额外 +N% 效果」）提供的额外加剧效果独立乘区。
        aggravationEffectFactorTotal *= Math.Max(0, supportAggravationEffectExtraFactor);
        var aggravationEffectExtraContribs = new List<StatAffixContribution>();
        foreach (StatAffixContribution c in aggravationEffectRow.Contributions)
        {
            if (c.Kind == StatAffixContributionKind.Extra) aggravationEffectExtraContribs.Add(c);
        }
        if (supportAggravationContributions is { Count: > 0 })
        {
            foreach (StatAffixContribution c in supportAggravationContributions)
            {
                if (!c.Text.Contains("加剧值", StringComparison.Ordinal)) aggravationEffectExtraContribs.Add(c);
            }
        }
        double aggravationEffectExtraTotal = aggravationEffectRow.ExtraFactor * Math.Max(0, supportAggravationEffectExtraFactor);
        double extraAggravationNetPct = (aggravationEffectExtraTotal - 1) * 100;
        rows[CalcAffixStatRow.DotExtraAggravationEffect] = BuildExtraPercentRow(
            CalcAffixStatRow.DotExtraAggravationEffect, "额外加剧效果", aggravationEffectExtraContribs,
            extraAggravationNetPct, aggravationEffectExtraTotal);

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

        // 追忆复苏「致另一个时空的我」（时空流逝限定）：对扭曲时空中的敌人造成伤害时收割 1 秒持续伤害（同一目标 2 秒回复时间）
        // → 平均每秒 +0.5 秒收割，并入基础每秒收割时间（仅持续模式生效）。
        if (calcMode == DamageCalcMode.Dot && spacetime is { IsActive: true, OtherWorldReapSecondsPerSecond: > 0 })
        {
            double otherWorldReap = spacetime.OtherWorldReapSecondsPerSecond;
            baseReapSeconds += otherWorldReap;
            baseReapContribs.Add(new StatAffixContribution(
                "角色", "英雄特性 · 时空流逝", "追忆复苏", "特殊随机词缀", "致另一个时空的我", "基础每秒收割时间",
                "对扭曲时空中的敌人造成伤害时，收割 1 秒持续伤害（同一目标 2 秒回复时间）→ 平均每秒 +0.5 秒收割",
                StatAffixContributionKind.Flat, otherWorldReap, 1, "致另一个时空的我"));
        }

        rows[CalcAffixStatRow.DotBaseReapSecondsPerSecond] = BuildFlatRow(
            CalcAffixStatRow.DotBaseReapSecondsPerSecond, "基础每秒收割", baseReapSeconds, baseReapContribs,
            "汇总词缀「造成持续伤害时，收割 0.XX 秒（持续 / 创伤 / 凋零 / 点燃）伤害」中的秒数（区间取均值，天赋按点数放大）。");

        StatAffixResult reapTimeRow = BuildPercentRow(
            CalcAffixStatRow.DotReapTime, "收割时间", segments, ReapTimeRegex, "收割时间", "收割时间",
            out _, out double reapTimeFactor, strength, intelligence, dexterity);
        // 核心天赋「卑劣」：收割时，敌人每有一种伤害性异常状态（点燃 / 创伤 / 凋零，不含恶化）额外 +10% 收割时间。
        if (CoreTalentRules.HasCoreTalent(list, "卑劣") && enemyDamageAilmentCount > 0)
        {
            reapTimeFactor *= 1.0 + 0.10 * enemyDamageAilmentCount;
        }
        rows[CalcAffixStatRow.DotReapTime] = reapTimeRow;

        StatAffixResult reapCooldownRow = BuildPercentRow(
            CalcAffixStatRow.DotReapCooldownRecovery, "收割冷却速度", segments, ReapCooldownRegex, "收割回复速度", "收割冷却速度",
            out _, out double reapCooldownFactor, strength, intelligence, dexterity);
        // 条件类收割回复速度（2027-01-02）：「每拥有 1 层任意祝福，+N% 收割回复速度，上限 N 层」「收割回复速度固定为默认值的 N%」。
        var conditionalReapContribs = new List<StatAffixContribution>();
        double conditionalReapPct = 0;
        double? reapFixedFactor = null;
        CollectConditionalReapSpeed(segments, blessings, conditionalReapContribs, ref conditionalReapPct, ref reapFixedFactor);
        if (conditionalReapContribs.Count > 0 || reapFixedFactor.HasValue)
        {
            reapCooldownRow = InjectPercentRow(reapCooldownRow, conditionalReapPct, conditionalReapContribs, reapFixedFactor);
            reapCooldownFactor = (100 + reapCooldownRow.FlatTotal) / 100.0 * reapCooldownRow.ExtraFactor;
        }

        rows[CalcAffixStatRow.DotReapCooldownRecovery] = reapCooldownRow;

        double reapCoefficient = baseReapSeconds * reapTimeFactor * reapCooldownFactor;
        rows[CalcAffixStatRow.DotReapCoefficient] = BuildReapCoefficientRow(
            reapCoefficient, baseReapSeconds, reapTimeFactor, reapCooldownFactor);

        // 6. 地面蓄能速度
        //    「地面蓄能回复速度固定为默认值的 N%」：拥有该词缀时，地面蓄能回复速度锁定为该值（忽略其他回复速度加成与额外乘区）。
        double? groundChargeFixedPercent = null;
        foreach (AffixStatCalculator.SegmentItem item in segments)
        {
            if (!item.Segment.Contains("地面蓄能回复速度固定为默认值", StringComparison.Ordinal)) continue;
            Match fm = GroundChargeFixedRegex.Match(item.Segment);
            if (!fm.Success) continue;
            double fixedPercent = fm.Groups["num"].Success
                ? ParseDouble(fm.Groups["num"].Value)
                : ParseDouble(fm.Groups["hi"].Value);
            if (fixedPercent <= 0 && fm.Groups["hi"].Success)
            {
                fixedPercent = ParseDouble(fm.Groups["hi"].Value);
            }

            if (fixedPercent > 0)
            {
                groundChargeFixedPercent = (groundChargeFixedPercent ?? 0) + fixedPercent;
            }
        }

        StatAffixResult groundChargeRow;
        if (groundChargeFixedPercent is > 0)
        {
            double lockedNet = groundChargeFixedPercent.Value - 100.0;
            var lockedContribs = new List<StatAffixContribution>();
            foreach (AffixStatCalculator.SegmentItem item in segments)
            {
                if (!item.Segment.Contains("地面蓄能回复速度固定为默认值", StringComparison.Ordinal)) continue;
                if (GroundChargeFixedRegex.IsMatch(item.Segment))
                {
                    lockedContribs.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Percent, lockedNet));
                }
            }

            groundChargeRow = new StatAffixResult(
                CalcAffixStatRow.GroundChargeRecoverySpeed, "地面蓄能速度", Signed(lockedNet) + "%", lockedNet, lockedNet, lockedNet, 1,
                "默认回复速度", "100%", "地面蓄能回复速度基础值视为默认值的 100%",
                "固定值锁定", "「地面蓄能回复速度固定为默认值的 N%」：锁定为默认值的 N%，忽略其他回复速度加成", Num(groundChargeFixedPercent.Value) + "%",
                "额外乘区", "锁定值不再叠乘其他回复速度加成", "×1",
                "地面蓄能速度", "拥有固定值词缀时锁定为该值",
                "公式：地面蓄能回复速度 = 锁定值（默认值的 N%，区间取上限）− 100%（净增益）；未拥有该词缀时为 (100 + 普通提高% 合计) × 额外乘区 − 100%。",
                "当前词缀列表中暂无地面蓄能回复速度词缀。", lockedContribs);
        }
        else
        {
            groundChargeRow = BuildPercentRow(
                CalcAffixStatRow.GroundChargeRecoverySpeed, "地面蓄能速度", segments, GroundChargeRegex, "地面蓄能回复速度", "地面蓄能速度",
                out _, out _, strength, intelligence, dexterity);
        }

        if (supportRowContributions is not null
            && supportRowContributions.TryGetValue(CalcAffixStatRow.GroundChargeRecoverySpeed, out IReadOnlyList<StatAffixContribution>? supportGroundCharge)
            && supportGroundCharge.Count > 0)
        {
            double add = supportGroundCharge.Sum(c => c.TotalValue);
            var contribList = new List<StatAffixContribution>(groundChargeRow.Contributions);
            contribList.AddRange(supportGroundCharge);
            groundChargeRow = groundChargeRow with
            {
                Contributions = contribList,
                ResultValue = groundChargeRow.ResultValue + add,
                PercentTotal = groundChargeRow.PercentTotal + add,
                ValueText = Signed(groundChargeRow.ResultValue + add) + "%",
            };
        }

        if (traitEffects?.Selena is { GroundChargeRecoveryContributions.Count: > 0 } selenaRecovery)
        {
            var contribList = new List<StatAffixContribution>(groundChargeRow.Contributions);
            contribList.AddRange(selenaRecovery.GroundChargeRecoveryContributions);
            double add = selenaRecovery.GroundChargeRecoveryContributions.Sum(c => c.TotalValue);
            groundChargeRow = groundChargeRow with
            {
                Contributions = contribList,
                ResultValue = groundChargeRow.ResultValue + add,
                PercentTotal = groundChargeRow.PercentTotal + add,
                ValueText = Signed(groundChargeRow.ResultValue + add) + "%",
            };
        }

        rows[CalcAffixStatRow.GroundChargeRecoverySpeed] = groundChargeRow;

        // 7. 持续伤害专属词缀（仅持续模式生效）：+N% 持续伤害 / +N% 火焰持续伤害（普通提高，与通用增伤同池相加）、
        //    额外 +N% 持续伤害（独立乘区）。直击 / 召唤模式不计入，保证跨模式隔离。
        bool dotAffixesActive = calcMode == DamageCalcMode.Dot;
        double[] elementDotNormalPct = new double[BasicFlatElements.Count];
        var dotNormalContribs = new List<StatAffixContribution>();
        var dotElementContribs = new List<StatAffixContribution>();
        var dotExtraContribs = new List<StatAffixContribution>();
        double dotNormalPct = 0;
        if (dotAffixesActive)
        {
            CollectDotDamageAffixes(
                segments, strength, intelligence, dexterity,
                dotNormalContribs, dotElementContribs, dotExtraContribs, elementDotNormalPct, out dotNormalPct);

            // 条件类持续伤害（2027-01-02）：屏障状态下 +N% 持续伤害、迷踪每点迷踪值 → 持续伤害 / 额外持续伤害。
            double conditionalDotPct = 0;
            CollectConditionalDotDamage(
                segments, isBlurActive, hasBarrier, dotNormalContribs, dotExtraContribs, ref conditionalDotPct);
            dotNormalPct += conditionalDotPct;
        }

        double dotExtraFactor = 1.0;
        foreach (StatAffixContribution c in dotExtraContribs)
        {
            dotExtraFactor *= Math.Max(0.0, 1.0 + c.TotalValue / 100.0);
        }

        // 异常伤害（仅持续模式生效）：普通「+N% 异常伤害」只作用于三类异常（创伤 / 点燃 / 凋零）持续池；
        // 「额外 +N% 异常伤害」与「+N% 异常伤害加深」按独立乘区作用于三类异常池，不影响技能本身的元素持续点伤。
        double anomalyNormalPct = 0;
        double anomalyExtraFactor = 1.0;
        double anomalyDeepenSum = 0;
        if (dotAffixesActive)
        {
            CollectAnomalyDamageAffixes(
                segments, selectedSkill, strength, intelligence, dexterity,
                out anomalyNormalPct, out anomalyExtraFactor, out anomalyDeepenSum);

            // 静止时触发瞄准（2027-01-01）：投射物和射线技能额外 +X% 异常伤害，独立乘入异常伤害额外乘区。
            if (movement is { AimAilmentFactor: > 1.0 })
            {
                anomalyExtraFactor *= movement.AimAilmentFactor;
            }
        }
        double enemyAilmentAnomalyFactor = 1.0;
        if (dotAffixesActive && enemyStatusCount > 0)
        {
            // 「造成伤害时，敌人每有一种异常状态，额外 +N% 异常伤害（叠乘）」：按配置页敌人异常状态数量叠乘。
            enemyAilmentAnomalyFactor = CollectEnemyAilmentAnomalyFactor(segments, enemyStatusCount);
            anomalyExtraFactor *= enemyAilmentAnomalyFactor;
        }
        // 「击中敌人时，触发 N 级狂猛战吼」（2027-01-01，常驻满层）：狂猛战吼「挥斩技能造成的异常伤害」额外增伤乘入异常伤害额外乘区（仅挥斩技能）。
        if (dotAffixesActive && selectedSkill is not null && selectedSkill.HasTag("挥斩"))
        {
            LegendaryAffixResolver.WarcryExtra warcry = LegendaryAffixResolver.ResolveWarcry(list);
            if (warcry.AilmentExtraPercent > 0)
            {
                anomalyExtraFactor *= 1.0 + warcry.AilmentExtraPercent / 100.0;
            }
        }
        double anomalyDeepenFactor = Math.Max(0.0, 1.0 + anomalyDeepenSum / 100.0);
        double anomalyTotalFactor = anomalyExtraFactor * anomalyDeepenFactor;

        // 「造成点燃时，扩散点燃，并额外 +N% 周围的敌人所受到的点燃伤害」（2027-01-01）：仅作用于点燃持续池（火焰异常池）的额外乘区。
        double igniteSpreadExtraFactor = dotAffixesActive ? CollectIgniteSpreadExtraFactor(segments) : 1.0;

        // 技能自带「该技能额外 +N% 创伤 / 点燃 / 凋零伤害」（2027-01-01）：仅作用于对应异常持续池的独立额外乘区（仅持续模式生效，
        // 与「持续伤害专属词缀只在持续模式生效」口径一致）；「该技能额外 +N% 伤害」已通过额外伤害加成行的合成贡献计入 extraDamageFactor。
        double innateTraumaExtraFactor = 1.0, innateIgniteExtraFactor = 1.0, innateWitherExtraFactor = 1.0;
        // 技能自带「每消耗 1 层地面蓄能，沼泽地面每次移动时的加成获得额外效果：额外 +N% 持续伤害（不对异常伤害生效）」（暗影之沼，第四批补充）：
        // 按满层地面蓄能折算，仅作用于该技能自身的元素持续池，不作用于创伤 / 点燃 / 凋零异常伤害池。
        double innateDotExtraFactor = dotAffixesActive && skillInnate is { HasAnyEffect: true } innateDotSkill
            ? innateDotSkill.Factor(SkillInnateEffect.DotExtraDamage)
            : 1.0;
        if (dotAffixesActive && skillInnate is { HasAnyEffect: true } innateAnomaly)
        {
            innateTraumaExtraFactor = innateAnomaly.Factor(SkillInnateEffect.TraumaExtraDamage);
            innateIgniteExtraFactor = innateAnomaly.Factor(SkillInnateEffect.IgniteExtraDamage);
            innateWitherExtraFactor = innateAnomaly.Factor(SkillInnateEffect.WitherExtraDamage);
        }

        rows[CalcAffixStatRow.DotDamageBonus] = BuildDotDamageBonusRow(dotNormalPct, dotNormalContribs, dotAffixesActive);
        rows[CalcAffixStatRow.DotExtraDamageBonus] = BuildDotExtraDamageBonusRow(
            dotExtraContribs, dotExtraFactor, dotAffixesActive);

        // 8. 持续秒伤 = Σ_元素 元素持续池 ×（1 +（通用普通增伤 + 持续伤害加成 + 该元素持续伤害加成）÷ 100）
        //              × 通用额外伤害乘区 × 额外持续伤害乘区 × 收割系数 × 加剧额外增伤
        // 元素持续池：该元素技能持续点伤 + 归属异常点伤（创伤→物理、点燃→火焰、凋零→腐蚀）。
        double baseNormalPct = mergedNormalBonusPct ?? (stats.TryGetValue(CalcAffixStatRow.DamageBonus, out StatAffixResult? db) ? db.PercentTotal : 0);
        double normalBonusPct = baseNormalPct + dotNormalPct;
        double extraDamageFactor = (stats.TryGetValue(CalcAffixStatRow.ExtraDamageBonus, out StatAffixResult? edb)
            ? Math.Max(0, edb.ExtraFactor) : 1) * dotExtraFactor;

        double[] elementPool = new double[BasicFlatElements.Count];
        for (int i = 0; i < elementPool.Length; i++) elementPool[i] = elementFlat[i];
        elementPool[BasicFlatElements.Physical] += traumaFlat;
        elementPool[BasicFlatElements.Fire] += igniteFlat;
        elementPool[BasicFlatElements.Erosion] += witherFlat;

        // 元素限定持续伤害行按当前持续秒伤类型适配：仅将当前元素持续池中实际存在的元素加成计入行值（按元素池占比加权），
        // 不存在的元素（例如火焰持续技能带「+50% 冰冷持续伤害」）在行内显示为 0%，也不影响持续秒伤。
        double totalElementPool = elementPool.Sum();
        double effectiveElementDotPct = 0;
        if (totalElementPool > 1e-12)
        {
            for (int i = 0; i < elementPool.Length; i++)
            {
                if (elementPool[i] <= 0) continue;
                effectiveElementDotPct += elementPool[i] * elementDotNormalPct[i] / totalElementPool;
            }
        }

        rows[CalcAffixStatRow.DotElementDamageBonus] = BuildDotElementDamageBonusRow(
            elementDotNormalPct, elementPool, effectiveElementDotPct, dotElementContribs, dotAffixesActive);

        // 技能元素持续点伤只吃持续伤害 / 元素持续伤害；三类异常持续池（创伤→物理、点燃→火焰、凋零→腐蚀）
        // 额外吃「异常伤害」普通提高、「额外异常伤害」与「异常伤害加深」独立乘区。
        double[] anomalyPool = new double[BasicFlatElements.Count];
        anomalyPool[BasicFlatElements.Physical] = traumaFlat;
        anomalyPool[BasicFlatElements.Fire] = igniteFlat;
        anomalyPool[BasicFlatElements.Erosion] = witherFlat;

        // 「每拥有 +2% 点燃、凋零、创伤几率，分别 +1% 点燃、凋零、创伤伤害」：仅作用于对应异常持续池。
        double[] anomalyChanceConversionPct = new double[BasicFlatElements.Count];
        if (segments.Any(s => s.Segment.Contains("每拥有", StringComparison.Ordinal) && s.Segment.Contains("点燃、凋零、创伤几率", StringComparison.Ordinal)))
        {
            AilmentChanceProfile roleChances = ResolveAilmentChances(list, skillInnate).Role;
            anomalyChanceConversionPct[BasicFlatElements.Fire] = Math.Floor(Math.Max(0, roleChances.Ignite.TotalPercent) / 2.0);
            anomalyChanceConversionPct[BasicFlatElements.Physical] = Math.Floor(Math.Max(0, roleChances.Bleed.TotalPercent) / 2.0);
            anomalyChanceConversionPct[BasicFlatElements.Erosion] = Math.Floor(Math.Max(0, roleChances.Wither.TotalPercent) / 2.0);
        }
        double traumaDoubleChance = 0;
        if (segments.Any(s => s.Segment.Contains("双倍创伤伤害", StringComparison.Ordinal)))
        {
            foreach (AffixStatCalculator.SegmentItem item in segments)
            {
                if (!item.Segment.Contains("双倍创伤伤害", StringComparison.Ordinal)) continue;
                foreach (Match tm in Regex.Matches(item.Segment, @"(?:(?<outer>[+-])?\s*)?(?<n>\d+(?:\.\d+)?)\s*%\s*几率造成双倍创伤伤害"))
                {
                    if (double.TryParse(tm.Groups["n"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double v)) traumaDoubleChance += v * item.Mult * item.StackScale;
                }
            }
        }
        double traumaDoubleFactor = 1 + Math.Min(100, traumaDoubleChance) / 100.0;

        // 新状态（2027-01-01）：樊笼「额外 +14% 冰冷伤害（叠乘）」作用于冰冷持续池；王权「每层额外 +1% 引导技能伤害」作用于引导技能全部持续池。
        LayerStateSnapshot states = layerStates ?? LayerStateSnapshot.None;
        double cageColdFactor = states.CageColdExtraFactor;
        double sovereigntyChannelFactor = states.SovereigntyChannelDamageFactor(LayerStateSnapshot.IsChanneledSkill(selectedSkill));

        // 神谕者·渎神：腐蚀伤害额外乘区（额外腐蚀伤害）与敌人额外受到腐蚀伤害（亵渎 / 弃子 / 亵渎已极）作用于腐蚀持续池（元素与凋零）。
        OracleTraitEffects? oracleDot = traitEffects?.Oracle;
        double oracleErosionExtra = oracleDot is not null ? oracleDot.ElementExtraFactor(BasicFlatElements.Erosion) : 1.0;
        double oracleErosionTaken = oracleDot is not null ? Math.Max(0, 1 + oracleDot.EnemyErosionTakenPercent / 100.0) : 1.0;
        double weightedFlat = 0;
        for (int i = 0; i < elementPool.Length; i++)
        {
            double stateFactor = sovereigntyChannelFactor * (i == BasicFlatElements.Cold ? cageColdFactor : 1.0)
                * (i == BasicFlatElements.Erosion ? oracleErosionExtra * oracleErosionTaken : 1.0);
            if (elementFlat[i] > 0)
            {
                weightedFlat += elementFlat[i] * (1 + (normalBonusPct + elementDotNormalPct[i]) / 100.0) * stateFactor * innateDotExtraFactor;
            }
            if (anomalyPool[i] > 0)
            {
                double doubleFactor = i == BasicFlatElements.Physical ? traumaDoubleFactor : 1.0;
                double igniteSpreadFactor = i == BasicFlatElements.Fire ? igniteSpreadExtraFactor : 1.0;
                double innateAnomalyFactor = i == BasicFlatElements.Physical ? innateTraumaExtraFactor
                    : i == BasicFlatElements.Fire ? innateIgniteExtraFactor
                    : i == BasicFlatElements.Erosion ? innateWitherExtraFactor : 1.0;
                weightedFlat += anomalyPool[i] * (1 + (normalBonusPct + anomalyNormalPct + elementDotNormalPct[i] + anomalyChanceConversionPct[i]) / 100.0) * anomalyTotalFactor * doubleFactor * stateFactor * igniteSpreadFactor * innateAnomalyFactor;
            }
        }

        double damageFactor = totalFlat > 1e-12 ? weightedFlat / totalFlat : 1 + normalBonusPct / 100.0;

        // 9. 时空流逝（时空见证者 尤加）特性增伤（仅持续模式生效，直击 / 召唤模式恒为 ×1）：
        //    特性增伤倍率 M = (X% × 记录伤害1 + X% × 记录伤害2) × （1 + 技能效果持续时间）× 时空乱流基础持续时间（2 秒）× （1 + 时空乱流额外持续时间）
        //    记录伤害1 = 持续伤害占比（收割系数 ≥ 1 时为 1 ÷ 收割系数，否则 100%）、记录伤害2 = 收割 / 额外结算占比（1 − 记录伤害1）；
        //    spacetime.TurbulenceDurationFactor 已含基础 2 秒（SpacetimeElapseTraitCalculator.TurbulenceBaseDurationSeconds）；
        //    特性总乘区 =（1 + M）×（1 + 时空剧变%）×（1 + 时空切割折磨%），作用于持续秒伤。
        double spacetimeFactor = 1.0;
        double spacetimeRecordPct = 0, spacetimeShare1 = 0, spacetimeShare2 = 0;
        double spacetimeSedFactor = 1.0, spacetimeTurbulenceFactor = 1.0;
        if (calcMode == DamageCalcMode.Dot && spacetime is { IsActive: true })
        {
            spacetimeRecordPct = Math.Max(0, spacetime.RecordPercent);
            double recordRatio = spacetimeRecordPct / 100.0;
            double reapShare = reapCoefficient > 1e-12 ? Math.Min(1.0, 1.0 / reapCoefficient) : 1.0;
            spacetimeShare1 = reapShare;
            spacetimeShare2 = 1.0 - reapShare;
            spacetimeSedFactor = (100 + (stats.TryGetValue(CalcAffixStatRow.SkillEffectDuration, out StatAffixResult? sedRow)
                ? sedRow.ResultValue : 0)) / 100.0;
            spacetimeTurbulenceFactor = spacetime.TurbulenceDurationFactor;
            double recordBonus = (recordRatio * spacetimeShare1 + recordRatio * spacetimeShare2)
                * spacetimeSedFactor * spacetimeTurbulenceFactor;
            double upheavalFactor = 1 + spacetime.UpheavalDotExtraPercent / 100.0;
            double tormentFactor = 1 + spacetime.TormentDotExtraPercent / 100.0;
            spacetimeFactor = (1 + recordBonus) * upheavalFactor * tormentFactor;
        }

        double talentDotFactor = 1.0;
        if (CoreTalentRules.HasCoreTalent(list, "潜移默化") && isBlurActive) talentDotFactor *= 1.30;
        if (CoreTalentRules.HasCoreTalent(list, "疾徐") && enemyAggravationCapped) talentDotFactor *= 1.60;
        if (CoreTalentRules.HasCoreTalent(list, "近在眉睫")) talentDotFactor *= 1.30;
        double supportDotFactor = 1.0;
        if (supportDotContributions is { Count: > 0 })
        {
            AffixStatCalculator.AccumulateKinds(supportDotContributions, out _, out double sPct, out double sExtra, out _);
            supportDotFactor = Math.Max(0, 1 + sPct / 100.0) * Math.Max(0, sExtra);
        }
        // 诅咒「被诅咒的敌人额外 ±N% 受到的持续伤害」只作用于持续模式（与持续专属词缀口径一致：直击 / 召唤模式下恒为 ×1）
        double safeCurseDotTakenFactor = calcMode == DamageCalcMode.Dot ? Math.Max(0, curseDotTakenFactor) : 1.0;
        // 冰焰·欢愉之焰：炼狱 / 裙下之臣「敌人额外 +X% 受到的伤害」同样作用于持续伤害（通用承伤乘区）。
        double gemmaEnemyTakenFactor = traitEffects?.Gemma is { EnemyGeneralTakenPercent: not 0 } gemmaTaken
            ? Math.Max(0, 1 + gemmaTaken.EnemyGeneralTakenPercent / 100.0) : 1.0;
        double tideEnemyTakenFactor = tide is { IsActive: true } ? Math.Max(0, 1 + tide.EnemyTakenPercent / 100.0) : 1.0;
        double continuousDps = weightedFlat * extraDamageFactor * reapCoefficient * aggravationExtraFactor * spacetimeFactor * talentDotFactor * supportDotFactor * safeCurseDotTakenFactor * gemmaEnemyTakenFactor * tideEnemyTakenFactor;
        string? anomalyExtraNote = null;
        if (dotAffixesActive && enemyStatusCount > 0 && Math.Abs(enemyAilmentAnomalyFactor - 1) > 1e-9)
        {
            anomalyExtraNote = $"敌人异常状态叠乘 ×{Num(enemyAilmentAnomalyFactor)}（{enemyStatusCount} 种异常，每有一种额外 +N% 叠乘）";
        }

        if (Math.Abs(igniteSpreadExtraFactor - 1) > 1e-9)
        {
            string spreadNote = $"点燃扩散额外点燃伤害 ×{Num(igniteSpreadExtraFactor)}（仅作用于点燃持续池）";
            anomalyExtraNote = anomalyExtraNote is null ? spreadNote : anomalyExtraNote + "；" + spreadNote;
        }

        if (dotAffixesActive
            && (Math.Abs(innateTraumaExtraFactor - 1) > 1e-9 || Math.Abs(innateIgniteExtraFactor - 1) > 1e-9 || Math.Abs(innateWitherExtraFactor - 1) > 1e-9))
        {
            var innateParts = new List<string>();
            if (Math.Abs(innateTraumaExtraFactor - 1) > 1e-9) innateParts.Add($"创伤 ×{Num(innateTraumaExtraFactor)}");
            if (Math.Abs(innateIgniteExtraFactor - 1) > 1e-9) innateParts.Add($"点燃 ×{Num(innateIgniteExtraFactor)}");
            if (Math.Abs(innateWitherExtraFactor - 1) > 1e-9) innateParts.Add($"凋零 ×{Num(innateWitherExtraFactor)}");
            string innateNote = "技能自带异常额外伤害：" + string.Join("、", innateParts) + "（仅作用于对应异常持续池）";
            anomalyExtraNote = anomalyExtraNote is null ? innateNote : anomalyExtraNote + "；" + innateNote;
        }

        if (Math.Abs(innateDotExtraFactor - 1.0) > 1e-9)
        {
            string innateDotNote = $"技能自带地面蓄能持续伤害额外乘区 ×{Num(innateDotExtraFactor)}（仅作用于该技能自身持续伤害池，不作用于异常伤害）";
            anomalyExtraNote = anomalyExtraNote is null ? innateDotNote : anomalyExtraNote + "；" + innateDotNote;
        }

        if (Math.Abs(safeCurseDotTakenFactor - 1.0) > 1e-9)
        {
            string curseNote = $"诅咒·受到持续伤害额外乘区 ×{Num(safeCurseDotTakenFactor)}（诅咒技能「被诅咒的敌人额外 ±N% 受到的持续伤害」，仅作用于持续秒伤）";
            anomalyExtraNote = anomalyExtraNote is null ? curseNote : anomalyExtraNote + "；" + curseNote;
        }

        var dpsContributions = new List<StatAffixContribution>();
        if (supportDotContributions is { Count: > 0 }) dpsContributions.AddRange(supportDotContributions);
        if (supportAggravationContributions is { Count: > 0 }) dpsContributions.AddRange(supportAggravationContributions);
        rows[CalcAffixStatRow.ContinuousDps] = BuildContinuousDpsRow(
            continuousDps, totalFlat, damageFactor, extraDamageFactor, reapCoefficient, aggravationExtraFactor,
            normalBonusPct, dotNormalPct, effectiveElementDotPct, dotExtraFactor, spacetimeFactor,
            anomalyNormalPct, anomalyExtraFactor, anomalyDeepenSum,
            anomalyExtraNote, dpsContributions);
        rows[CalcAffixStatRow.SpacetimeElapseBonus] = BuildSpacetimeElapseBonusRow(
            spacetime, spacetimeFactor, spacetimeRecordPct, spacetimeShare1, spacetimeShare2,
            spacetimeSedFactor, spacetimeTurbulenceFactor, calcMode);

        // 10. 点燃 / 创伤 / 凋零概率三行（所有计算模式都显示、可超过 100%）：直击 / 持续取角色条款，召唤物模式只取召唤物条款合计（A11 / A13 / A14）
        AilmentChanceResult ailmentChances = ResolveAilmentChances(list, skillInnate, supportAilmentChanceContributions, traitEffects?.Gemma);
        bool summonChanceProfile = calcMode == DamageCalcMode.Summon;
        AilmentChanceProfile ailmentProfile = ailmentChances.ForMode(calcMode);
        rows[CalcAffixStatRow.IgniteChance] = BuildAilmentChanceRow(
            CalcAffixStatRow.IgniteChance, "点燃", ailmentProfile.Ignite, summonChanceProfile);
        rows[CalcAffixStatRow.BleedChance] = BuildAilmentChanceRow(
            CalcAffixStatRow.BleedChance, "创伤", ailmentProfile.Bleed, summonChanceProfile);
        rows[CalcAffixStatRow.WitherChance] = BuildAilmentChanceRow(
            CalcAffixStatRow.WitherChance, "凋零", ailmentProfile.Wither, summonChanceProfile);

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

    /// <summary>技能自带「该技能附加 X - Y 基础 Z 伤害」：区间均值累计到对应异常基础点伤（0 创伤 / 1 点燃 / 2 凋零）。</summary>
    private static void AddInnateAnomalyFlat(
        SkillInnateAffixResult innate, SkillInnateEffect effect, int anomalyIndex,
        double[] anomalyBase, List<StatAffixContribution>[] anomalyContribs)
    {
        foreach (StatAffixContribution c in innate.ContributionsOf(effect))
        {
            if (Math.Abs(c.TotalValue) < 1e-12) continue;
            anomalyBase[anomalyIndex] += c.TotalValue;
            anomalyContribs[anomalyIndex].Add(c);
        }
    }

    /// <summary>
    /// 异常几率 = 词缀列表解析结果 + 技能自带「该技能 +N% 点燃 / 创伤 / 凋零几率」（仅角色侧 Role；
    /// 召唤物模式只取 Summon 条款，不叠加角色与技能自带几率）。
    /// </summary>
    private static AilmentChanceResult ResolveAilmentChances(
        BuildAffixList list, SkillInnateAffixResult? skillInnate,
        IReadOnlyList<StatAffixContribution>? supportChances = null,
        GemmaTraitEffects? gemma = null)
    {
        AilmentChanceResult baseResult = AilmentChanceCalculator.Calculate(list);
        var extraByLabel = new Dictionary<string, List<StatAffixContribution>>(StringComparer.Ordinal);
        if (supportChances is { Count: > 0 })
        {
            foreach (StatAffixContribution c in supportChances)
            {
                string label = c.CustomLabel ?? string.Empty;
                if (!extraByLabel.TryGetValue(label, out List<StatAffixContribution>? bucket))
                {
                    bucket = new List<StatAffixContribution>();
                    extraByLabel[label] = bucket;
                }
                bucket.Add(c);
            }
        }

        AilmentChanceValue Merge(AilmentChanceValue value, IReadOnlyList<StatAffixContribution> extra, bool generic = false)
        {
            if (extra.Count == 0) return value;
            var contribs = new List<StatAffixContribution>(value.Contributions.Count + extra.Count);
            contribs.AddRange(value.Contributions);
            contribs.AddRange(extra);
            double add = extra.Sum(c => c.TotalValue);
            return generic
                ? value with { GenericPercent = value.GenericPercent + add, Contributions = contribs }
                : value with { SpecificPercent = value.SpecificPercent + add, Contributions = contribs };
        }

        AilmentChanceProfile role = baseResult.Role;
        if (skillInnate is { HasAnyEffect: true })
        {
            role = role with
            {
                Ignite = Merge(role.Ignite, skillInnate.ContributionsOf(SkillInnateEffect.IgniteChance)),
                Bleed = Merge(role.Bleed, skillInnate.ContributionsOf(SkillInnateEffect.TraumaChance)),
                Wither = Merge(role.Wither, skillInnate.ContributionsOf(SkillInnateEffect.WitherChance)),
            };
        }
        if (extraByLabel.Count > 0)
        {
            IReadOnlyList<StatAffixContribution> EmptyContribs = Array.Empty<StatAffixContribution>();
            role = role with
            {
                Ignite = Merge(role.Ignite, extraByLabel.GetValueOrDefault("点燃几率") ?? EmptyContribs),
                Bleed = Merge(role.Bleed, extraByLabel.GetValueOrDefault("创伤几率") ?? EmptyContribs),
                Wither = Merge(role.Wither, extraByLabel.GetValueOrDefault("凋零几率") ?? EmptyContribs),
            };
            IReadOnlyList<StatAffixContribution> generic = extraByLabel.GetValueOrDefault("伤害型异常状态几率") ?? EmptyContribs;
            if (generic.Count > 0)
            {
                role = role with
                {
                    Ignite = Merge(role.Ignite, generic, generic: true),
                    Bleed = Merge(role.Bleed, generic, generic: true),
                    Wither = Merge(role.Wither, generic, generic: true),
                };
            }
        }
        if (gemma is { WitherChancePercent: not 0 } && gemma.WitherChanceContributions.Count > 0)
        {
            role = role with { Wither = Merge(role.Wither, gemma.WitherChanceContributions) };
        }
        return baseResult with { Role = role };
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
        // 祝福层数阈值条件（「至少拥有 N 层 灵动祝福时」）：已在 MaterializeSegments 中按配置层数过滤/放大，
        // 通过阈值的分段后续数值按已生效处理，不再作为条件分句跳过。
        if (BlessingThresholdClauseRegex.IsMatch(clause)) return false;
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

    /// <summary>
    /// 异常基础点伤行（持续菜单「基础创伤 / 点燃 / 凋零伤害」）：行值只显示基础点伤（不乘层数上限，2027-01-01 用户确认）；
    /// 层数上限仍通过 <paramref name="stackedValue"/> 参数展示在明细中，并继续用于持续秒伤内部乘算。
    /// </summary>
    private static StatAffixResult BuildAnomalyFlatRow(
        CalcAffixStatRow row, string name, double baseFlat, double stackedValue, int stacks,
        IReadOnlyList<StatAffixContribution> contributions)
        => new(
            row, name, Num(baseFlat), baseFlat, baseFlat, stacks, 1,
            "基础异常点伤", Num(baseFlat), "「附加 X - Y 基础Z伤害」均值 + 武器基础点伤 ×「获得附加点伤 A% - B% 的基础Z伤害」均值",
            "层数上限", "层数上限仅用于持续秒伤内部乘算，不乘入本行行值", $"{stacks} 层",
            "额外乘区", "行值只显示基础点伤（不乘层数上限）", "×1",
            name, $"基础点伤 {Num(baseFlat)}（持续秒伤内部按 × {stacks} 层 = {Num(stackedValue)} 计入）",
            $"公式：{name}（行值） = 基础异常点伤（不乘层数上限）；持续秒伤内部按 基础异常点伤 × 层数上限 计入（{Num(baseFlat)} × {stacks} = {Num(stackedValue)}）。基础点伤来源：①「附加 X - Y 基础Z伤害」区间均值；②「获得附加点伤 A% - B% 的基础Z伤害」= 武器一基础点伤（固有物理与该装备附加局部物理先乘 (1 + 该装备物理%) 再加该装备附加局部非物理）五系之和 × 百分比均值。「额外造成 N 层点燃」不影响点伤。",
            $"当前暂无基础异常点伤词缀（{name} = 0）。", contributions);

    private static StatAffixResult BuildCapRow(
        CalcAffixStatRow row, string name, string metricLabel, int cap, int baseCap, string note)
        => new(
            row, name, $"{cap} 层", cap, baseCap, 0, 1,
            "默认层数", $"{baseCap} 层", note,
            "词缀增量", "「+N 上限」词缀合计（按天赋点数放大）", Signed(cap - baseCap) + " 层",
            "额外乘区", "层数上限不参与额外乘区", "×1",
            metricLabel, note,
            $"公式：{metricLabel} = 默认 {baseCap} 层 + Σ「+N 上限」词缀。{note}",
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
        double normalBonusPct, double dotNormalPct, double dotElementNormalPct, double dotExtraFactor,
        double spacetimeFactor = 1.0, double anomalyNormalPct = 0, double anomalyExtraFactor = 1.0, double anomalyDeepenSum = 0,
        string? anomalyExtraNote = null,
        IReadOnlyList<StatAffixContribution>? extraContributions = null)
    {
        string normalDetail = $"（+{Num(normalBonusPct)}%" + (Math.Abs(dotNormalPct) > 1e-9 ? $"（含持续伤害加成 +{Num(dotNormalPct)}%）" : string.Empty)
            + (Math.Abs(dotElementNormalPct) > 1e-9 ? $"、元素限定持续伤害 +{Num(dotElementNormalPct)}%（仅作用于对应元素持续池）" : string.Empty)
            + (Math.Abs(anomalyNormalPct) > 1e-9 ? $"、异常伤害加成 +{Num(anomalyNormalPct)}%（仅作用于创伤 / 点燃 / 凋零持续池）" : string.Empty) + "）";
        double anomalyCombined = anomalyExtraFactor * Math.Max(0, 1 + anomalyDeepenSum / 100.0);
        string extraText = "×" + Num(extraFactor) + (Math.Abs(dotExtraFactor - 1) > 1e-9 ? $"（通用额外伤害乘区 × 额外持续伤害乘区 ×{Num(dotExtraFactor)}）" : string.Empty)
            + (Math.Abs(anomalyCombined - 1) > 1e-9 ? $"；异常伤害独立乘区 ×{Num(anomalyCombined)}（额外异常伤害 ×{Num(anomalyExtraFactor)} × 异常伤害加深 ×{Num(Math.Max(0, 1 + anomalyDeepenSum / 100.0))}）" : string.Empty)
            + (anomalyExtraNote is not null ? $"；{anomalyExtraNote}" : string.Empty)
            + (Math.Abs(spacetimeFactor - 1) > 1e-9 ? $"；时空流逝·特性增伤 ×{Num(spacetimeFactor)}（仅持续模式）" : string.Empty);
        return new(
            CalcAffixStatRow.ContinuousDps, "持续伤害秒伤", DpsCalculator.FormatDps(dps), dps, flat, 0, 1,
            "持续点伤", Num(flat), "五系技能持续点伤 + 创伤 / 点燃 / 凋零点伤（已乘对应层数上限）",
            "伤害提升", "普通伤害加成合计", "×" + Num(damageFactor) + normalDetail,
            "额外伤害提升", "通用额外伤害乘区 × 额外持续伤害乘区（× 时空流逝·特性增伤）", extraText,
            "收割 × 加剧", $"收割系数 ×{Num(reapCoefficient)} × 加剧额外增伤 ×{Num(aggravationFactor)} = ×{Num(reapCoefficient * aggravationFactor)}",
            "公式：持续秒伤 = Σ_元素 元素持续池 ×（1 +（通用/标签普通增伤 + 「持续伤害」普通提高 + 该元素限定持续伤害）÷ 100）× 通用额外伤害乘区 × 额外持续伤害乘区 × 收割系数 × 加剧额外增伤 ×（1 + 时空流逝·特性增伤）；元素持续池 = 该元素技能持续点伤 + 归属异常点伤（创伤→物理、点燃→火焰、凋零→腐蚀）。「+N% / 额外 +N% 持续伤害」词缀与时空流逝特性增伤仅在「计算模式」为持续时生效，直击 / 召唤模式不计入；仅「计算模式」选择持续时显示。",
            "当前无持续点伤来源：持续秒伤 = 0。", extraContributions ?? Array.Empty<StatAffixContribution>());
    }

    /// <summary>
    /// 时空流逝·特性增伤行（仅英雄为时空流逝且持续模式时生效，其余显示 "--"）：
    /// 行值为特性总净增伤 =（1 + (X% × 记录1 + X% × 记录2) ×（1 + 技能效果持续时间）× 时空乱流基础持续时间 2 秒 ×（1 + 时空乱流额外持续时间)）×（1 + 时空剧变%）×（1 + 折磨%）− 1。
    /// </summary>
    private static StatAffixResult BuildSpacetimeElapseBonusRow(
        SpacetimeElapseValues? spacetime, double factor, double recordPct, double share1, double share2,
        double sedFactor, double turbulenceFactor, DamageCalcMode calcMode)
    {
        bool active = calcMode == DamageCalcMode.Dot && spacetime is { IsActive: true };
        if (!active || spacetime is null)
        {
            return new StatAffixResult(
                CalcAffixStatRow.SpacetimeElapseBonus, "时空流逝·特性增伤", "--", 0, 0, 0, 1,
                "特性状态", "未生效", "仅英雄特性为「时空见证者 尤加 · 时空流逝」且「计算模式」选择持续时生效",
                "记录比例 X%", "未生效", "0%",
                "记录乘区", "未生效", "×1",
                "特性增伤", "未生效（特性增伤 0%）：仅英雄特性为「时空见证者 尤加 · 时空流逝」且「计算模式」选择持续时生效",
                "公式：特性增伤 = (X% × 记录伤害1 + X% × 记录伤害2) ×（1 + 技能效果持续时间）× 时空乱流基础持续时间 2 秒 ×（1 + 时空乱流额外持续时间），再乘（1 + 时空剧变%）×（1 + 折磨%）；仅对持续伤害有效，直击 / 召唤模式不计入。",
                "当前未生效：需要英雄特性为「时空流逝」且「计算模式」选择持续。",
                Array.Empty<StatAffixContribution>());
        }

        double net = (factor - 1) * 100.0;
        string recordText = Signed(recordPct) + "%";
        string shareText = $"记录伤害1（持续伤害占比）{Num(share1 * 100)}% / 记录伤害2（收割与额外结算占比）{Num(share2 * 100)}%";
        string durationText = $"技能效果持续时间 ×{Num(sedFactor)}；时空乱流持续时间 ×{Num(turbulenceFactor)}（基础 {Num(SpacetimeElapseTraitCalculator.TurbulenceBaseDurationSeconds)} 秒 × 额外持续时间）";
        double recordBonusPct = ((recordPct / 100.0) * share1 + (recordPct / 100.0) * share2) * sedFactor * turbulenceFactor * 100.0;
        string extraParts = string.Empty;
        if (spacetime.UpheavalDotExtraPercent != 0)
        {
            extraParts += $"；时空剧变 +{Num(spacetime.UpheavalDotExtraPercent)}%";
        }

        if (spacetime.TormentDotExtraPercent != 0)
        {
            extraParts += $"；时空切割折磨 +{Num(spacetime.TormentDotExtraPercent)}%（满 3 层 × 折磨效果）";
        }

        string text = Signed(net) + "%";
        return new StatAffixResult(
            CalcAffixStatRow.SpacetimeElapseBonus, "时空流逝·特性增伤", text, net, 0, net, factor,
            "基础乘区", "×1", "无时空流逝特性时乘区为 ×1",
            "记录比例 X%", $"基础特性 Lv.{spacetime.BaseTraitRank} {Num(spacetime.BaseRecordPercent)}%"
                + (spacetime.AccelerateRecordPercent != 0 ? $" + 时空加速 {Num(spacetime.AccelerateRecordPercent)}%" : string.Empty)
                + (spacetime.StagnationRecordPercent != 0 ? $" + 时空停滞 {Num(spacetime.StagnationRecordPercent)}%" : string.Empty)
                + "（记录伤害提高百分比直接相加）", recordText,
            "记录乘区", $"({Num(recordPct)}% × 记录1 + {Num(recordPct)}% × 记录2) × 技能效果持续时间 {Num(sedFactor)} × 时空乱流持续时间 {Num(turbulenceFactor)}（基础 2 秒）", Signed(recordBonusPct) + "%",
            "特性增伤", $"{shareText}；{durationText}；特性总乘区 ×{Num(factor)}{extraParts} → {text}",
            "公式：时空流逝·特性增伤（仅持续伤害）=（1 +（X% × 记录伤害1 + X% × 记录伤害2）×（1 + 技能效果持续时间）× 时空乱流基础持续时间 2 秒 ×（1 + 时空乱流额外持续时间)）×（1 + 时空剧变%）×（1 + 时空切割折磨%）− 1；X% = 基础特性等级 30/35/40/45/50% + 时空加速（每层 5/6.5/8/9.5/11% × 5 层）+ 时空停滞（60~100%）直接相加；技能效果持续时间取「其他 · 技能效果持续时间」行；时空乱流持续时间 = 基础 2 秒 ×（1 + 私人宇宙 40%）×（1 + 人造月亮 25%）×（1 + 时空膨胀 50~98% 或 时空停滞 -40~-50%）；记录伤害1 = 持续伤害占持续秒伤比例（收割系数 ≥ 1 时 1 ÷ 收割系数），记录伤害2 = 收割与额外结算占比（1 − 记录伤害1）。仅英雄为「时空见证者 尤加 · 时空流逝」且计算模式为持续时生效，直击 / 召唤模式不计入。",
            "当前未生效：需要英雄特性为「时空流逝」且「计算模式」选择持续。",
            Array.Empty<StatAffixContribution>());
    }

    /// <summary>
    /// 点燃 / 创伤 / 凋零概率行：基础 0 + 专属「+N% XX几率」+ 异常通用「+N% 几率造成伤害型异常状态」，
    /// 普通百分点加算、不封顶（可超过 100%）；召唤物模式只显示召唤物条款合计（A14）。
    /// </summary>
    private static StatAffixResult BuildAilmentChanceRow(
        CalcAffixStatRow row, string name, AilmentChanceValue value, bool isSummon)
    {
        double total = value.TotalPercent;
        string text = Num(total) + "%";
        string specificLabel = name.Replace("概率", "几率", StringComparison.Ordinal);
        string scope = isSummon
            ? "召唤物模式：仅统计「召唤物 +N% …」条款合计（不叠加角色概率）"
            : "直击 / 持续模式：统计角色条款（不含「召唤物 +N% …」条款）";
        return new StatAffixResult(
            row, name, text, total, total, total, 1.0,
            "基础概率", "0%", "无额外基础概率，基础为 0（A10 补充）",
            "专属词缀", $"「+N% {specificLabel}」普通百分点相加（区间取上限、天赋按已投入点数放大）", Signed(value.SpecificPercent) + "%",
            "异常通用词缀", "「+N% 几率造成伤害型异常状态 / 攻击造成伤害型异常状态的几率」同时计入点燃 / 创伤 / 凋零三项", Signed(value.GenericPercent) + "%",
            "最终" + name, $"可超过 100%（不封顶）；{scope}",
            "公式：点燃 / 创伤 / 凋零概率 = 基础 0 + 专属「+N% XX几率」+ 异常通用「+N% 几率造成伤害型异常状态 / 攻击造成伤害型异常状态的几率」；普通百分点直接相加、不封顶（可超过 100%）；区间取上限、天赋节点按已投入点数放大；排除双倍创伤伤害、避免 / 免疫异常、异常状态持续时间、点燃扩散、额外层数 / 必定施加、换算与触发类词缀；所有计算模式都显示：直击 / 持续取角色条款，召唤物模式只取召唤物条款合计（A11 / A13 / A14）。",
            $"当前词缀列表中暂无影响{name}的词缀。",
            value.Contributions);
    }

    private static bool IsExcludedDotAffixClause(string clause)
    {
        foreach (string kw in DotAffixExcludedKeywords)
        {
            if (clause.Contains(kw, StringComparison.Ordinal)) return true;
        }

        return false;
    }

    private static void CollectAnomalyDamageAffixes(
        AffixStatCalculator.SegmentItem[] segments, Skill? selectedSkill,
        double strength, double intelligence, double dexterity,
        out double anomalyNormalPct, out double anomalyExtraFactor, out double anomalyDeepenSum)
    {
        anomalyNormalPct = 0;
        anomalyExtraFactor = 1.0;
        anomalyDeepenSum = 0;
        bool isAttack = selectedSkill is not null && OutputRowVisibility.IsAttackSkill(selectedSkill);
        var extraContribs = new List<StatAffixContribution>();
        foreach (AffixStatCalculator.SegmentItem item in segments)
        {
            foreach ((string clause, bool conditional) in SplitClauses(item.Segment, strength, intelligence, dexterity))
            {
                if (conditional) continue;
                if (!clause.Contains("异常伤害", StringComparison.Ordinal)) continue;

                foreach (Match m in AnomalyDamageDeepenRegex.Matches(clause))
                {
                    if (IsExcludedClause(clause, m, "受到", "魔灵", "召唤物", "强化技能", "终极技能", "智械", "宠物", "敌人")) continue;
                    if (!AffixStatCalculator.TryGetSignedValue(clause, m, out double value) || value == 0) continue;
                    anomalyDeepenSum += value * item.Mult * item.StackScale;
                }

                foreach (Match m in AnomalyDamageBonusRegex.Matches(clause))
                {
                    string scope = m.Groups["scope"].Value;
                    if (!AnomalyScopeApplies(scope, selectedSkill, isAttack)) continue;
                    if (IsExcludedClause(clause, m, "受到", "魔灵", "召唤物", "强化技能", "终极技能", "智械", "宠物", "敌人")) continue;
                    if (!AffixStatCalculator.TryGetSignedValue(clause, m, out double value) || value == 0) continue;
                    bool isExtra = m.Groups["extra"].Success || AffixStatCalculator.IsExtraMatch(clause, m);
                    if (isExtra)
                    {
                        extraContribs.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Extra, value));
                    }
                    else
                    {
                        anomalyNormalPct += value * item.Mult * item.StackScale;
                    }
                }
            }
        }

        foreach (StatAffixContribution c in extraContribs)
        {
            anomalyExtraFactor *= Math.Max(0.0, 1.0 + c.TotalValue / 100.0);
        }
    }

    private static void CollectDotDamageAffixes(
        AffixStatCalculator.SegmentItem[] segments,
        double strength, double intelligence, double dexterity,
        List<StatAffixContribution> normalContribs,
        List<StatAffixContribution> elementContribs,
        List<StatAffixContribution> extraContribs,
        double[] elementNormalPct,
        out double normalPct)
    {
        normalPct = 0;
        foreach (AffixStatCalculator.SegmentItem item in segments)
        {
            foreach ((string clause, bool conditional) in SplitClauses(item.Segment, strength, intelligence, dexterity))
            {
                if (conditional) continue;
                if (!clause.Contains("持续伤害", StringComparison.Ordinal)) continue;
                foreach (Match m in DotDamageBonusRegex.Matches(clause))
                {
                    if (m.Groups["pct"].Value != "%") continue;
                    if (IsExcludedDotAffixClause(clause)) continue;
                    if (!AffixStatCalculator.TryGetSignedValue(clause, m, out double value) || value == 0) continue;
                    bool isExtra = AffixStatCalculator.IsExtraMatch(clause, m);
                    if (isExtra)
                    {
                        // 额外持续伤害：独立乘区（数据中无元素限定额外持续伤害；若出现则按整体持续伤害乘区处理）
                        extraContribs.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Extra, value));
                        continue;
                    }

                    string elemLabel = m.Groups["elem"].Value;
                    if (elemLabel.Length == 0)
                    {
                        normalPct += value * item.Mult * item.StackScale;
                        normalContribs.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Percent, value));
                        continue;
                    }

                    bool matched = false;
                    for (int e = 0; e < BasicFlatElements.Count; e++)
                    {
                        if (!DotElementMatchesLabel(e, elemLabel)) continue;
                        elementNormalPct[e] += value * item.Mult * item.StackScale;
                        matched = true;
                    }

                    if (matched)
                    {
                        elementContribs.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Percent, value));
                    }
                }
            }
        }
    }

    private static bool DotElementMatchesLabel(int element, string label) => label switch
    {
        "物理" => element == BasicFlatElements.Physical,
        "火焰" => element == BasicFlatElements.Fire,
        "冰冷" or "冰霜" => element == BasicFlatElements.Cold,
        "闪电" => element == BasicFlatElements.Lightning,
        "腐蚀" => element == BasicFlatElements.Erosion,
        "元素" => element == BasicFlatElements.Fire || element == BasicFlatElements.Cold || element == BasicFlatElements.Lightning,
        _ => false,
    };

    private static StatAffixResult BuildDotDamageBonusRow(
        double normalPct, IReadOnlyList<StatAffixContribution> contributions, bool active)
    {
        string text = Signed(normalPct) + "%";
        return new StatAffixResult(
            CalcAffixStatRow.DotDamageBonus, "持续伤害加成", text, normalPct, 0, normalPct, 1,
            "基础效果", "0%", "无「+N% 持续伤害」词缀时普通提高为 0%",
            "词缀条数", "匹配到的「+N% 持续伤害」非额外词缀条数（不含元素限定与条件 / 归属文本）", contributions.Count + " 条",
            "普通提高合计", "「+N% 持续伤害」百分点相加（区间取上限、天赋按投入点数放大）", text,
            "持续伤害加成", "与通用「伤害」等普通增伤同池相加（不单独相乘）：" + text,
            "公式：持续伤害加成 = Σ「+N% 持续伤害」非额外词缀（区间取上限、天赋按投入点数放大）；与通用伤害 / 标签普通增伤百分点直接相加后共同乘算持续点伤，不重复计入。元素限定持续伤害（如「+N% 火焰持续伤害」）见「元素持续伤害加成」行。仅「计算模式」为持续时生效，直击 / 召唤模式不计入；条件分句（若 / 每 / 当…时）、范围 / 光环描述与召唤物 / 魔灵 / 敌人 / 受到伤害文本不计入。",
            active ? "当前词缀列表中暂无通用「+N% 持续伤害」词缀（如「+12% 持续伤害」）。"
                : "当前非持续模式：持续伤害专属词缀仅在「计算模式」选择持续时生效。",
            contributions);
    }

    private static StatAffixResult BuildDotElementDamageBonusRow(
        double[] elementPct, double[] elementPool, double effectivePct,
        IReadOnlyList<StatAffixContribution> contributions, bool active)
    {
        string text = Signed(effectivePct) + "%";
        string detail = $"物理 {Signed(elementPct[BasicFlatElements.Physical])}%（池 {Num(elementPool[BasicFlatElements.Physical])}） / "
            + $"火焰 {Signed(elementPct[BasicFlatElements.Fire])}%（池 {Num(elementPool[BasicFlatElements.Fire])}） / "
            + $"冰冷 {Signed(elementPct[BasicFlatElements.Cold])}%（池 {Num(elementPool[BasicFlatElements.Cold])}） / "
            + $"闪电 {Signed(elementPct[BasicFlatElements.Lightning])}%（池 {Num(elementPool[BasicFlatElements.Lightning])}） / "
            + $"腐蚀 {Signed(elementPct[BasicFlatElements.Erosion])}%（池 {Num(elementPool[BasicFlatElements.Erosion])}）";
        return new StatAffixResult(
            CalcAffixStatRow.DotElementDamageBonus, "元素持续伤害加成", text, effectivePct, 0, effectivePct, 1,
            "基础效果", "0%", "无元素限定持续伤害词缀时普通提高为 0%",
            "词缀条数", "匹配到的「+N% 火焰持续伤害」等元素限定非额外词缀条数", contributions.Count + " 条",
            "分元素普通提高（按当前持续秒伤类型适配）", "各元素持续伤害加成合计 / 当前元素持续池大小；行值 = Σ（元素池 × 该元素加成）÷ Σ 元素池", detail,
            "元素持续伤害加成", "按当前持续秒伤的元素类型适配后，仅作用于对应元素持续池（技能对应元素持续点伤 + 归属异常点伤），与通用普通增伤同池相加：" + text,
            "公式：元素限定持续伤害只作用于对应元素持续池（如「+N% 火焰持续伤害」作用于火焰技能持续点伤与点燃点伤）；各元素持续池 = 该元素技能持续点伤 + 归属异常点伤（创伤→物理、点燃→火焰、凋零→腐蚀），再按 (1 +（通用/标签普通增伤 + 持续伤害加成 + 该元素持续伤害）÷ 100) 乘算；行值按当前持续秒伤类型适配 = Σ（元素持续池 × 该元素持续伤害加成）÷ Σ 元素持续池（不存在对应元素池时不生效、行内显示 0%）；冰霜→冰冷归一化，元素→火焰 / 冰冷 / 闪电。仅「计算模式」为持续时生效，条件分句与召唤物 / 敌人 / 受到文本不计入。",
            active ? "当前词缀列表中暂无元素限定持续伤害词缀（如「+9% 火焰持续伤害」）。"
                : "当前非持续模式：持续伤害专属词缀仅在「计算模式」选择持续时生效。",
            contributions);
    }

    private static StatAffixResult BuildDotExtraDamageBonusRow(
        IReadOnlyList<StatAffixContribution> contributions, double extraFactor, bool active)
    {
        double net = (extraFactor - 1) * 100;
        string text = Signed(net) + "%";
        return new StatAffixResult(
            CalcAffixStatRow.DotExtraDamageBonus, "额外持续伤害加成", text, net, 0, net, extraFactor,
            "基础乘区", "×1", "无额外持续伤害词缀时乘区为 ×1",
            "额外词缀条数", "匹配到的「额外 …% 持续伤害」词缀条数", contributions.Count + " 条",
            "额外乘区", "各额外持续伤害词缀独立相乘", "×" + Num(extraFactor),
            "合计额外持续伤害加成", "Π(1 + 每条额外持续伤害% ÷ 100) − 1：" + text,
            "公式：额外持续伤害乘区 = Π(1 + 每条「额外 …% 持续伤害」词缀% ÷ 100)，与通用额外伤害乘区相乘后作用于持续秒伤（区间取上限、天赋按投入点数放大；负值额外词缀按 max(0, 1 + 值/100) 处理）。仅「计算模式」为持续时生效，直击 / 召唤模式不计入；条件分句（若 / 每 / 当…时）与召唤物 / 魔灵 / 敌人 / 受到伤害文本不计入。",
            active ? "当前词缀列表中暂无「额外 …% 持续伤害」词缀。"
                : "当前非持续模式：持续伤害专属词缀仅在「计算模式」选择持续时生效。",
            contributions);
    }

    // ==================== 条件类词缀（2027-01-02 新增） ====================

    private const string RangeA = @"(?:\(\s*(?<alo>\d+(?:\.\d+)?)\s*[-~–—]\s*(?<ahi>\d+(?:\.\d+)?)\s*\)|(?<anum>\d+(?:\.\d+)?))";
    private const string RangeB = @"(?:\(\s*(?<blo>\d+(?:\.\d+)?)\s*[-~–—]\s*(?<bhi>\d+(?:\.\d+)?)\s*\)|(?<bnum>\d+(?:\.\d+)?))";

    // 「周围 20 米内每有一个敌人，+(18–20)% 加剧效果，上限 +120%」
    private static readonly Regex PerEnemyAggravationEffectRegex = new(
        @"每有一个敌人，?\s*[+]?\s*" + RangeA + @"\s*%\s*加剧效果，?\s*上限\s*[+]?\s*" + RangeB + @"\s*%",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「迷踪获得额外效果：每 1 点迷踪值，0.7% 加剧效果」
    private static readonly Regex BlurPerPointAggravationEffectRegex = new(
        @"每\s*1\s*点迷踪值，?\s*(?<val>\d+(?:\.\d+)?)\s*%\s*加剧效果",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「迷踪获得额外效果：每 1 点迷踪值，额外 +1% 持续伤害」/「每 1 点迷踪值， +2.5% 持续伤害」
    private static readonly Regex BlurPerPointDotDamageRegex = new(
        @"每\s*1\s*点迷踪值，?\s*(?<extra>额外\s*)?[+]?\s*(?<val>\d+(?:\.\d+)?)\s*%\s*持续伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「当你处于屏障状态时， +(90-100)% 持续伤害」
    private static readonly Regex BarrierDotDamageRegex = new(
        @"当你处于屏障状态时，?\s*(?<extra>额外\s*)?[+]?\s*" + RangeA + @"\s*%\s*持续伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「每拥有 1 层任意祝福，+(30-35)% 收割回复速度，上限 12 层」
    private static readonly Regex PerBlessingReapSpeedRegex = new(
        @"每拥有\s*1\s*层任意祝福，?\s*[+]?\s*" + RangeA + @"\s*%\s*收割回复速度，?\s*上限\s*(?<cap>\d+)\s*层",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「收割回复速度固定为默认值的 450%」
    private static readonly Regex FixedReapSpeedRegex = new(
        @"收割回复速度固定为默认值的\s*" + RangeA + @"\s*%",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static double ReadRange(Match m, string lo, string hi, string num)
    {
        if (m.Groups[num].Success)
        {
            return ParseDouble(m.Groups[num].Value);
        }

        if (m.Groups[lo].Success && m.Groups[hi].Success)
        {
            return (ParseDouble(m.Groups[lo].Value) + ParseDouble(m.Groups[hi].Value)) / 2.0;
        }

        return 0;
    }

    /// <summary>条件类加剧效果（2027-01-02）：周围敌人数量 / 迷踪每点迷踪值 → 计入加剧效果普通提高。</summary>
    private static void CollectConditionalAggravation(
        AffixStatCalculator.SegmentItem[] segments,
        bool isBlurActive,
        int nearbyEnemyCount,
        List<StatAffixContribution> contribs,
        ref double extraNormalPct)
    {
        foreach (AffixStatCalculator.SegmentItem item in segments)
        {
            foreach (string rawLine in item.Segment.Split('\n'))
            {
                if (rawLine.Contains("每有一个敌人", StringComparison.Ordinal))
                {
                    foreach (Match m in PerEnemyAggravationEffectRegex.Matches(rawLine))
                    {
                        double per = ReadRange(m, "alo", "ahi", "anum");
                        double cap = ReadRange(m, "blo", "bhi", "bnum");
                        int count = Math.Max(0, nearbyEnemyCount);
                        double add = Math.Min(cap, count * per);
                        if (add == 0) continue;
                        extraNormalPct += add * item.Mult * item.StackScale;
                        contribs.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Percent, add));
                    }
                }

                if (isBlurActive
                    && rawLine.Contains("迷踪", StringComparison.Ordinal)
                    && rawLine.Contains("加剧效果", StringComparison.Ordinal))
                {
                    foreach (Match m in BlurPerPointAggravationEffectRegex.Matches(rawLine))
                    {
                        double add = ParseDouble(m.Groups["val"].Value) * GameConstants.BlurMaxPoints;
                        if (add == 0) continue;
                        extraNormalPct += add * item.Mult * item.StackScale;
                        contribs.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Percent, add));
                    }
                }
            }
        }
    }

    /// <summary>条件类持续伤害（2027-01-02）：屏障状态下 +N% 持续伤害、迷踪每点迷踪值 → 持续伤害 / 额外持续伤害。</summary>
    private static void CollectConditionalDotDamage(
        AffixStatCalculator.SegmentItem[] segments,
        bool isBlurActive,
        bool hasBarrier,
        List<StatAffixContribution> dotNormalContribs,
        List<StatAffixContribution> dotExtraContribs,
        ref double extraNormalPct)
    {
        foreach (AffixStatCalculator.SegmentItem item in segments)
        {
            foreach (string rawLine in item.Segment.Split('\n'))
            {
                if (hasBarrier && rawLine.Contains("当你处于屏障状态时", StringComparison.Ordinal))
                {
                    foreach (Match m in BarrierDotDamageRegex.Matches(rawLine))
                    {
                        double val = ReadRange(m, "alo", "ahi", "anum");
                        if (val == 0) continue;
                        if (m.Groups["extra"].Success)
                        {
                            dotExtraContribs.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Extra, val));
                        }
                        else
                        {
                            extraNormalPct += val * item.Mult * item.StackScale;
                            dotNormalContribs.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Percent, val));
                        }
                    }
                }

                if (isBlurActive
                    && rawLine.Contains("迷踪", StringComparison.Ordinal)
                    && rawLine.Contains("持续伤害", StringComparison.Ordinal))
                {
                    foreach (Match m in BlurPerPointDotDamageRegex.Matches(rawLine))
                    {
                        double add = ParseDouble(m.Groups["val"].Value) * GameConstants.BlurMaxPoints;
                        if (add == 0) continue;
                        if (m.Groups["extra"].Success)
                        {
                            dotExtraContribs.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Extra, add));
                        }
                        else
                        {
                            extraNormalPct += add * item.Mult * item.StackScale;
                            dotNormalContribs.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Percent, add));
                        }
                    }
                }
            }
        }
    }

    /// <summary>条件类收割回复速度（2027-01-02）：每层任意祝福 / 固定为默认值。</summary>
    private static void CollectConditionalReapSpeed(
        AffixStatCalculator.SegmentItem[] segments,
        BlessingSnapshot? blessings,
        List<StatAffixContribution> contribs,
        ref double extraNormalPct,
        ref double? fixedFactor)
    {
        int blessingStacks = 0;
        if (blessings is { } b)
        {
            if (b.IsFocusEnabled) blessingStacks += Math.Max(0, b.FocusStacks);
            if (b.IsTenacityEnabled) blessingStacks += Math.Max(0, b.TenacityStacks);
            if (b.IsAgilityEnabled) blessingStacks += Math.Max(0, b.AgilityStacks);
        }

        foreach (AffixStatCalculator.SegmentItem item in segments)
        {
            foreach (string rawLine in item.Segment.Split('\n'))
            {
                if (rawLine.Contains("层任意祝福", StringComparison.Ordinal))
                {
                    foreach (Match m in PerBlessingReapSpeedRegex.Matches(rawLine))
                    {
                        double per = ReadRange(m, "alo", "ahi", "anum");
                        int cap = int.TryParse(m.Groups["cap"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedCap)
                            ? parsedCap : 0;
                        int stacks = Math.Min(blessingStacks, cap);
                        if (stacks <= 0) continue;
                        double add = per * stacks;
                        extraNormalPct += add * item.Mult * item.StackScale;
                        contribs.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Percent, add));
                    }
                }

                if (rawLine.Contains("收割回复速度固定为默认值", StringComparison.Ordinal))
                {
                    Match fm = FixedReapSpeedRegex.Match(rawLine);
                    if (fm.Success)
                    {
                        double fixedPercent = ReadRange(fm, "alo", "ahi", "anum");
                        if (fixedPercent > 0)
                        {
                            fixedFactor = fixedPercent / 100.0;
                        }
                    }
                }
            }
        }
    }

    /// <summary>把条件类词缀折算的普通百分点 / 额外乘区并入既有百分比行（重算行值与明细）。</summary>
    private static StatAffixResult InjectPercentRow(
        StatAffixResult row,
        double extraNormalPct,
        IReadOnlyList<StatAffixContribution> extra,
        double? overrideFactor = null)
    {
        double normal = row.FlatTotal + extraNormalPct;
        double extraFactor = overrideFactor ?? row.ExtraFactor;
        double actual = Math.Max(0, (100 + normal) * extraFactor);
        double net = actual - 100;
        var contribs = new List<StatAffixContribution>(row.Contributions);
        contribs.AddRange(extra);
        return row with
        {
            FlatTotal = normal,
            ExtraFactor = extraFactor,
            ResultValue = net,
            PercentTotal = net,
            ValueText = Signed(net) + "%",
            Contributions = contribs,
        };
    }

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
