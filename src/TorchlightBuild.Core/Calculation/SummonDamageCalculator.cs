using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using TorchlightBuild.Core.Summons;

namespace TorchlightBuild.Core.Calculation;

/// <summary>召唤物计算的一次性结果（召唤物基础点伤 / 速度 / 增伤 / 暴击 / 数量与召唤物秒伤）。</summary>
public sealed record SummonCalculationResult(
    double BaseFlat,
    double SkillMultiplierPercent,
    double Speed,
    double DamageBonusPercent,
    double ExtraDamageBonusPercent,
    double ExtraDamageFactor,
    double CritChancePercent,
    double CritDamagePercent,
    int Count,
    double Dps,
    IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> Rows);

/// <summary>
/// 召唤物伤害计算器（纯函数，2026-12-30 需求）。
/// <list type="bullet">
///   <item>召唤物基础点伤读取 tlidb 编年史 Minion /60 页签（<see cref="SummonMinionDatabase"/>）的 damage 列，
///   按所选召唤技能等级取表值；不读取角色武器 / 角色技能面板。</item>
///   <item>召唤物技能倍率 / 基础速度读取该召唤物的第一个召唤物技能（MinionSkills[0]，如烈焰挥舞 110% / 施法速度 1.25）。</item>
///   <item>词缀文本中出现「召唤物」的分句只在本计算器解析（角色侧不参与）；支持「召唤物伤害 / 额外召唤物伤害 /
///   召唤物元素伤害（按伤害类型匹配） / 召唤物攻击与施法速度 / 召唤物暴击值 / 召唤物暴击伤害 / 召唤物数量上限」。</item>
///   <item>召唤物秒伤 = 基础点伤 × 技能倍率% × 速度 × (1 + 召唤物伤害提高%) × 额外召唤物伤害乘区 × 暴击期望 × 召唤物数量。</item>
/// </list>
/// </summary>
public static class SummonDamageCalculator
{
    private const string NumToken = @"(?:\(\s*(?<lo>[+-]?\d+(?:\.\d+)?)\s*[-–~—]\s*(?<hi>[+-]?\d+(?:\.\d+)?)\s*\)|(?<num>[+-]?\d+(?:\.\d+)?))";
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);
    private static readonly char[] ClauseSeparators = { '，', ',', '；', ';', '：', ':', '\n', '/', '／' };

    private static readonly string[] ConditionCues =
    {
        "若", "如果", "每", "当", "周围", "范围", "生命健康", "最近", "触发", "期间", "至少", "敌人",
    };

    // 「+(10-12)% 召唤物伤害」「额外 +10% 召唤物伤害」「额外 +(1000-1130)% 智械召唤物伤害」
    private static readonly Regex SummonDamageAfterRegex = new(
        @"(?<extra>额外)?\s*(?<sign>[+-])?\s*(?<val>" + NumToken + @")\s*%\s*(?:额外\s*)?(?<construct>智械)?召唤物(?<type>元素|物理|火焰|冰冷|冰霜|闪电|腐蚀)?伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「召唤物额外 +10% 伤害」「召唤物 +10% 伤害」「召唤物 +9% 火焰伤害」「智械召唤物额外 +10% 伤害」
    private static readonly Regex SummonDamageAroundRegex = new(
        @"(?<construct>智械)?召唤物\s*(?<extra>额外)?\s*(?<sign>[+-])?\s*(?<val>" + NumToken + @")\s*%\s*(?:额外\s*)?(?<type>元素|物理|火焰|冰冷|冰霜|闪电|腐蚀)?伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「召唤物附加 100 - 100 点火焰伤害」「召唤物附加 (107-109) - (139-147) 点火焰伤害」
    // 直接附加点伤适配召唤物自身伤害类型：仅当召唤物伤害类型包含该元素/物理类型时计入召唤物基础点伤。
    private const string RangeOrNumber = @"(?:\(\s*\d+(?:\.\d+)?\s*[-~–—]\s*\d+(?:\.\d+)?\s*\)|\d+(?:\.\d+)?)";
    private static readonly Regex SummonAddedFlatRegex = new(
        @"召唤物附加\s*(?<lo1>" + RangeOrNumber + @")\s*[-~–—]\s*(?<hi1>" + RangeOrNumber + @")\s*点\s*(?<type>物理|火焰|冰冷|冰霜|闪电|腐蚀|元素)?伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「+(10-12)% 召唤物攻击与施法速度」「+(10-12)% 召唤物施法速度」「召唤物移动速度，攻击速度和施法速度」
    private static readonly Regex SummonSpeedRegex = new(
        @"(?<extra>额外)?\s*(?<sign>[+-])?\s*(?<val>" + NumToken + @")\s*%\s*召唤物(?:移动速度[，,、]?)?(?:攻击[与和]施法速度|攻击速度|施法速度)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「+(100–120) 召唤物暴击值」「+(10-12)% 召唤物暴击值」
    private static readonly Regex SummonCritValueRegex = new(
        @"(?<sign>[+-])?\s*(?<val>" + NumToken + @")\s*(?<pct>%?)\s*召唤物暴击值",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「+(250-300) 魔灵暴击值」：仅魔灵召唤物生效
    private static readonly Regex MagusCritValueRegex = new(
        @"(?<sign>[+-])?\s*(?<val>" + NumToken + @")\s*(?<pct>%?)\s*魔灵暴击值",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「+(106-150)% 召唤物暴击伤害」
    private static readonly Regex SummonCritDamageRegex = new(
        @"(?<sign>[+-])?\s*(?<val>" + NumToken + @")\s*%\s*召唤物暴击伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「+N 召唤物数量上限」「+N 智械召唤物数量上限」
    private static readonly Regex SummonCountRegex = new(
        @"(?<sign>[+-])?\s*(?<num>\d+)\s*(?:智械)?召唤物数量上限",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「智械召唤物造成伤害时，淘汰生命值低于 (18-22)% 的敌人」（2027-01-01）
    private static readonly Regex SummonEliminationRegex = new(
        @"淘汰\s*(?:[^，,。；;\n]{0,24}?)?生命(?:值)?低于\s*(?:\(\s*(?<lo>\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>\d+(?:\.\d+)?)\s*\)|(?<num>\d+(?:\.\d+)?))\s*%",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「如果装备了鞋子，额外 N% 伤害和召唤物伤害」（2027-01-01）
    private static readonly Regex BootsSummonExtraRegex = new(
        @"如果装备了鞋子[，,]?\s*额外\s*(?<sign>[+-])?\s*(?:\(\s*(?<lo>\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>\d+(?:\.\d+)?)\s*\)|(?<num>\d+(?:\.\d+)?))\s*%\s*伤害和召唤物伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「灵药技能持续期间，额外 N% 伤害和召唤物伤害」（2027-01-01）：与鞋子词缀同族，计入额外召唤物伤害乘区（条件按常驻口径）。
    private static readonly Regex ElixirSummonExtraRegex = new(
        @"灵药技能持续期间[，,]?\s*额外\s*(?<sign>[+-])?\s*(?:\(\s*(?<lo>\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>\d+(?:\.\d+)?)\s*\)|(?<num>\d+(?:\.\d+)?))\s*%\s*伤害和召唤物伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly string[] ExcludedClauseKeywords =
    {
        "受到", "转移", "免疫", "无法", "持续", "持续时间", "技能范围", "最大生命", "生命", "回复", "抗性",
        "穿透", "移动速度", "复活", "冷却", "范围",
    };

    /// <summary>计算召唤物结果；仅当召唤技能有效且存在 Minion 数据时返回非 null。</summary>
    public static SummonCalculationResult? Calculate(
        BuildAffixList list,
        Skill? selectedSkill,
        int selectedSkillLevel,
        double strength,
        double intelligence,
        double dexterity,
        BlessingSnapshot? blessings = null,
        HeroTraitEffects? traitEffects = null,
        bool hasBond = false,
        int bondStacks = 0,
        double monsterTakenFactor = 1.0,
        double dominance = 0,
        bool recentIntelligentConstructSkillCast = false,
        bool recentMagusSkillCast = false,
        int enemyStatusCount = 0,
        AttackWeaponSnapshot? mainWeapon = null,
        DamageLuckState? luck = null,
        MagusSkillMode magusMode = MagusSkillMode.Normal,
        int summonCount = 0,
        bool hasBoots = false,
        bool isLifeOrShieldAtLeastHalf = false,
        bool recentExcitationSkillCast = false,
        SkillInnateAffixResult? skillInnate = null)
    {
        if (selectedSkill is null || !SkillCalcModeRules.IsSummonOnly(selectedSkill.Id))
        {
            return null;
        }

        SummonMinionDefinition? def = SummonMinionDatabase.Default.Find(selectedSkill.Id);
        if (def is null)
        {
            return null;
        }

        int level = Math.Clamp(selectedSkillLevel <= 0 ? 20 : selectedSkillLevel, 1, 60);
        double minionBaseFlat = def.DamageAt(level);
        double summonAddedFlat = 0;
        var baseFlatContribs = new List<StatAffixContribution>();
        bool isMagus = def.IsMagus;
        MagusSkillMode effectiveMode = isMagus ? magusMode : MagusSkillMode.Normal;
        SummonMinionSkill? primary = def.PrimarySkill;
        SummonMinionSkill? activeSkill = isMagus ? def.FindSkill(effectiveMode) ?? primary : primary;
        double skillMultiplier = activeSkill?.DamageMultiplier ?? primary?.DamageMultiplier ?? 100;
        double baseSpeed = activeSkill?.CastSpeed ?? activeSkill?.AttackSpeed ?? primary?.CastSpeed ?? primary?.AttackSpeed ?? 1.0;

        var damageContribs = new List<StatAffixContribution>();
        var extraDamageContribs = new List<StatAffixContribution>();
        var speedContribs = new List<StatAffixContribution>();
        var critValueContribs = new List<StatAffixContribution>();
        var critDamageContribs = new List<StatAffixContribution>();
        var countContribs = new List<StatAffixContribution>();

        double damageNormalPct = 0;
        double damageExtraNormalPct = 0;
        double damageExtraFactor = 1.0;
        double speedNormalPct = 0;
        double speedExtraFactor = 1.0;
        double critValueFlat = 0;
        double critValuePct = 0;
        double critValueExtraFactor = 1.0;
        double critDamageBonusPct = 0;
        double critDamageExtraFactor = 1.0;
        int countBonus = 0;

        AffixStatCalculator.SegmentItem[] segments = AffixStatCalculator.MaterializeSegments(list, blessings, traitEffects);
        string summonCondition = string.Empty;
        foreach (AffixStatCalculator.SegmentItem item in segments)
        {
            foreach ((string rawClause, bool conditional) in SplitClauses(item.Segment))
            {
                if (conditional)
                {
                    // 条件类召唤物词缀（2027-01-02）：按配置页开关 / 祝福层数严格判定，条件成立时按普通词缀文本继续解析。
                    if (rawClause.Contains("召唤物", StringComparison.Ordinal)
                        && TryApplyConditionalSummonClause(
                            summonCondition, rawClause, item, def, blessings, isLifeOrShieldAtLeastHalf, recentExcitationSkillCast,
                            extraDamageContribs, critValueContribs, critDamageContribs,
                            ref damageExtraNormalPct, ref damageExtraFactor, ref critValuePct, ref critDamageBonusPct))
                    {
                        continue;
                    }

                    continue;
                }

                if (IsConditionClause(rawClause))
                {
                    summonCondition = rawClause;
                }

                string clause = rawClause;
                // 「+(250-300) 魔灵暴击值」只含「魔灵」不含「召唤物」，同样进入召唤物解析（仅魔灵召唤物生效由下方标签判断）。
                if (!clause.Contains("召唤物", StringComparison.Ordinal) && !clause.Contains("魔灵", StringComparison.Ordinal)) continue;

                // 召唤物直接附加点伤（按召唤物伤害类型适配，计入召唤物基础点伤）
                foreach (Match m in SummonAddedFlatRegex.Matches(clause))
                {
                    string flatType = m.Groups["type"].Success ? m.Groups["type"].Value : "";
                    if (!TypeMatches(flatType, def)) continue;
                    double lo = ParseRangeOrNumber(m.Groups["lo1"].Value);
                    double hi = ParseRangeOrNumber(m.Groups["hi1"].Value);
                    double added = (lo + hi) / 2.0;
                    if (added == 0) continue;
                    summonAddedFlat += added;
                    baseFlatContribs.Add(AffixStatCalculator.CreateContribution(
                        item, StatAffixContributionKind.Flat, added));
                }

                // 速度（「移动速度，攻击速度和施法速度」行含「移动速度」但属于复合速度词缀，先于排除判定解析）
                foreach (Match m in SummonSpeedRegex.Matches(clause))
                {
                    double v = MatchValue(m);
                    if (v == 0) continue;
                    var contrib = AffixStatCalculator.CreateContribution(
                        item, clause.Contains("额外", StringComparison.Ordinal) ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, v);
                    speedContribs.Add(contrib);
                    if (clause.Contains("额外", StringComparison.Ordinal))
                    {
                        speedExtraFactor *= 1 + v / 100.0;
                    }
                    else
                    {
                        speedNormalPct += v;
                    }
                }

                if (IsExcludedClause(clause)) continue;

                // 伤害 / 元素伤害
                bool matchedDamage = false;
                foreach (Regex rx in new[] { SummonDamageAfterRegex, SummonDamageAroundRegex })
                {
                    foreach (Match m in rx.Matches(clause))
                    {
                        // 「智械召唤物伤害」只对带「智械」标签的召唤物生效（2027-01-01）。
                        if (m.Groups["construct"].Success && !def.Tags.Contains("智械", StringComparer.Ordinal)) continue;
                        string type = m.Groups["type"].Success ? m.Groups["type"].Value : "";
                        if (!TypeMatches(type, def)) continue;
                        double v = MatchValue(m);
                        if (v == 0) continue;
                        bool isExtra = m.Groups["extra"].Success || clause.Contains("额外", StringComparison.Ordinal);
                        var contrib = AffixStatCalculator.CreateContribution(
                            item, isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, v);
                        if (isExtra)
                        {
                            extraDamageContribs.Add(contrib);
                            damageExtraNormalPct += v;
                            damageExtraFactor *= 1 + v / 100.0;
                        }
                        else
                        {
                            damageContribs.Add(contrib);
                            damageNormalPct += v;
                        }

                        matchedDamage = true;
                    }
                }

                if (matchedDamage) continue;

                // 暴击值
                foreach (Match m in SummonCritValueRegex.Matches(clause))
                {
                    double v = MatchValue(m);
                    if (v == 0) continue;
                    bool pct = m.Groups["pct"].Value == "%";
                    var contrib = AffixStatCalculator.CreateContribution(
                        item, pct ? StatAffixContributionKind.Percent : StatAffixContributionKind.Flat, v);
                    critValueContribs.Add(contrib);
                    if (pct) critValuePct += v; else critValueFlat += v;
                    if (clause.Contains("额外", StringComparison.Ordinal)) critValueExtraFactor *= 1 + v / 100.0;
                }

                if (def.Tags.Contains("魔灵", StringComparer.Ordinal))
                {
                    foreach (Match m in MagusCritValueRegex.Matches(clause))
                    {
                        double v = MatchValue(m);
                        if (v == 0) continue;
                        bool pct = m.Groups["pct"].Value == "%";
                        var contrib = AffixStatCalculator.CreateContribution(
                            item, pct ? StatAffixContributionKind.Percent : StatAffixContributionKind.Flat, v);
                        critValueContribs.Add(contrib);
                        if (pct) critValuePct += v; else critValueFlat += v;
                        if (clause.Contains("额外", StringComparison.Ordinal)) critValueExtraFactor *= 1 + v / 100.0;
                    }
                }

                foreach (Match m in SummonCritDamageRegex.Matches(clause))
                {
                    double v = MatchValue(m);
                    if (v == 0) continue;
                    var contrib = AffixStatCalculator.CreateContribution(
                        item, clause.Contains("额外", StringComparison.Ordinal) ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, v);
                    critDamageContribs.Add(contrib);
                    if (clause.Contains("额外", StringComparison.Ordinal)) critDamageExtraFactor *= 1 + v / 100.0;
                    else critDamageBonusPct += v;
                }

                foreach (Match m in SummonCountRegex.Matches(clause))
                {
                    double v = MatchValue(m);
                    if (v == 0) continue;
                    int delta = (int)Math.Round(v);
                    countBonus += delta;
                    countContribs.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Flat, delta));
                }
            }
        }

        // 「智械召唤物造成伤害时，淘汰生命值低于 N% 的敌人」（2027-01-01）：仅智械召唤物生效，
        // 按 100 / (100 − N) − 1 折算为独立额外增伤乘区并并入额外召唤物伤害乘区（角色侧淘汰口径仍排除智械归属）。
        if (def.Tags.Contains("智械", StringComparer.Ordinal))
        {
            foreach (AffixStatCalculator.SegmentItem item in segments)
            {
                if (!item.Segment.Contains("智械召唤物造成伤害时", StringComparison.Ordinal)) continue;
                foreach (Match m in SummonEliminationRegex.Matches(item.Segment))
                {
                    double threshold = m.Groups["hi"].Success ? ParseRangeOrNumber(m.Groups["hi"].Value) : ParseRangeOrNumber(m.Groups["num"].Value);
                    double gain = EliminationCalculator.GainPercentForThreshold(threshold);
                    if (gain <= 0) continue;
                    damageExtraFactor *= 1 + gain / 100.0;
                    extraDamageContribs.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Extra, gain) with { CustomLabel = "智械淘汰" });
                }
            }
        }

        // 「如果装备了鞋子，额外 N% 伤害和召唤物伤害」（2027-01-01）：装备鞋子时额外召唤物伤害计入额外乘区。
        if (hasBoots)
        {
            foreach (AffixStatCalculator.SegmentItem item in segments)
            {
                if (!item.Segment.Contains("装备了鞋子", StringComparison.Ordinal)) continue;
                foreach (Match m in BootsSummonExtraRegex.Matches(item.Segment))
                {
                    double v = m.Groups["hi"].Success ? ParseRangeOrNumber(m.Groups["hi"].Value) : ParseRangeOrNumber(m.Groups["num"].Value);
                    if (m.Groups["sign"].Value == "-") v = -v;
                    if (v == 0) continue;
                    damageExtraFactor *= 1 + v / 100.0;
                    damageExtraNormalPct += v;
                    extraDamageContribs.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Extra, v) with { CustomLabel = "装备鞋子" });
                }
            }
        }

        // 「灵药技能持续期间，额外 N% 伤害和召唤物伤害」（2027-01-01）：条件按常驻口径计入额外召唤物伤害乘区。
        foreach (AffixStatCalculator.SegmentItem item in segments)
        {
            if (!item.Segment.Contains("灵药技能持续期间", StringComparison.Ordinal)) continue;
            foreach (Match m in ElixirSummonExtraRegex.Matches(item.Segment))
            {
                double v = m.Groups["hi"].Success ? ParseRangeOrNumber(m.Groups["hi"].Value) : ParseRangeOrNumber(m.Groups["num"].Value);
                if (m.Groups["sign"].Value == "-") v = -v;
                if (v == 0) continue;
                damageExtraFactor *= 1 + v / 100.0;
                damageExtraNormalPct += v;
                extraDamageContribs.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Extra, v) with { CustomLabel = "灵药技能" });
            }
        }

        // 纽带（2026-12-30 用户口径）：初始上限 3 层；每层 +40% 召唤物伤害、+10% 召唤物攻击/施法速度（额外 -50% 受伤不参与输出计算）。
        int bondCap = CoreTalentRules.BondMaxStacks(list);
        int effectiveBondStacks = CoreTalentRules.EffectiveBondStacks(list, hasBond, bondStacks);
        if (hasBond && effectiveBondStacks > 0)
        {
            double bondDamage = CoreTalentRules.BondDamagePerStackPercent * effectiveBondStacks;
            damageNormalPct += bondDamage;
            damageContribs.Add(new StatAffixContribution(
                "配置项", "纽带", "纽带", $"{effectiveBondStacks} 层", $"上限 {bondCap} 层", "纽带",
                $"每层纽带 +{CoreTalentRules.BondDamagePerStackPercent:0.##}% 召唤物伤害 × {effectiveBondStacks} 层",
                StatAffixContributionKind.Percent, bondDamage, 1, "纽带"));
            double bondSpeed = CoreTalentRules.BondSpeedPerStackPercent * effectiveBondStacks;
            speedNormalPct += bondSpeed;
            speedContribs.Add(new StatAffixContribution(
                "配置项", "纽带", "纽带", $"{effectiveBondStacks} 层", $"上限 {bondCap} 层", "纽带",
                $"每层纽带 +{CoreTalentRules.BondSpeedPerStackPercent:0.##}% 召唤物攻击与施法速度 × {effectiveBondStacks} 层",
                StatAffixContributionKind.Percent, bondSpeed, 1, "纽带"));
        }

        ApplyBondAffixes(
            segments, hasBond, effectiveBondStacks, bondCap,
            ref damageNormalPct, ref damageExtraNormalPct, ref damageExtraFactor, ref critValuePct,
            damageContribs, extraDamageContribs, critValueContribs);

        // 核心天赋「赋能」：只作用于魔灵（5 种之灵），额外 +100% 魔灵技能伤害，魔灵最大数量上限为 1。
        bool empowerTalent = isMagus && CoreTalentRules.HasCoreTalent(list, "赋能");
        SummonMinionSkill? selectedMinionSkill = activeSkill ?? primary;
        string modeName = MagusSkillModeRules.DisplayName(effectiveMode);

        // 「魔灵技能伤害」：仅召唤物为魔灵（带魔灵标签）时生效，普通与额外均计入；含核心天赋「赋能」的额外 +100%。
        // 「魔灵强化技能伤害和强化技能造成的异常伤害」「魔灵终极技能伤害和终极技能造成的异常伤害」：
        // 仅当魔灵技能模式分别为强化 / 终极时计入（2027-01-01 需求）。
        if (isMagus)
        {
            foreach (AffixStatCalculator.SegmentItem item in segments)
            {
                if (item.Segment.Contains("魔灵技能伤害", StringComparison.Ordinal))
                {
                    ApplyMagusDamageAffixes(item, MagusSkillDamageRegex, "魔灵技能伤害");
                }

                if (effectiveMode == MagusSkillMode.Enhanced && item.Segment.Contains("魔灵强化技能伤害", StringComparison.Ordinal))
                {
                    ApplyMagusDamageAffixes(item, MagusEnhancedSkillDamageRegex, "魔灵强化技能伤害");
                }

                if (effectiveMode == MagusSkillMode.Ultimate && item.Segment.Contains("魔灵终极技能伤害", StringComparison.Ordinal))
                {
                    ApplyMagusDamageAffixes(item, MagusUltimateSkillDamageRegex, "魔灵终极技能伤害");
                }
            }
        }

        void ApplyMagusDamageAffixes(AffixStatCalculator.SegmentItem item, Regex regex, string label)
        {
            foreach (Match m in regex.Matches(item.Segment))
            {
                if (!TryReadSummonValue(m, out double value) || value == 0) continue;
                bool isExtra = m.Groups["extra"].Success || AffixStatCalculator.IsExtraMatch(item.Segment, m);
                StatAffixContribution c = AffixStatCalculator.CreateContribution(item,
                    isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value)
                    with { CustomLabel = label };
                if (isExtra)
                {
                    damageExtraFactor *= Math.Max(0, 1 + c.TotalValue / 100.0);
                    extraDamageContribs.Add(c);
                }
                else
                {
                    damageNormalPct += c.TotalValue;
                    damageContribs.Add(c);
                }
            }
        }

        double baseFlat = minionBaseFlat + summonAddedFlat;
        double damageFactor = 1 + damageNormalPct / 100.0;
        double speedFactor = Math.Max(0, (1 + speedNormalPct / 100.0) * speedExtraFactor);
        double speed = baseSpeed * speedFactor;
        double critValue = (Math.Max(0, def.CritValue ?? 0) + critValueFlat) * (1 + critValuePct / 100.0) * critValueExtraFactor;
        double critChance = Math.Clamp(critValue / 100.0, 0, 100);
        double critDamage = Math.Max(0, (def.CritDamage ?? 150) + critDamageBonusPct) * critDamageExtraFactor;
        double critExpectation = 1 + critChance / 100.0 * (critDamage / 100.0 - 1);
        int baseCount = Math.Max(1, def.MaxCount ?? 1);
        int count = Math.Max(1, baseCount + countBonus);
        if (empowerTalent) count = 1;
        // 召唤物最大生命 / 移动速度 / 技能范围 / 魔灵初始生长值
        double summonMaxLifePct = 0;
        double summonMoveSpeedPct = 0;
        double summonSkillRangePct = 0;
        double magusInitialGrowth = 0;
        var summonMaxLifeContribs = new List<StatAffixContribution>();
        var summonMoveSpeedContribs = new List<StatAffixContribution>();
        var summonSkillRangeContribs = new List<StatAffixContribution>();
        var magusGrowthContribs = new List<StatAffixContribution>();
        foreach (AffixStatCalculator.SegmentItem item in segments)
        {
            string seg = item.Segment;
            if (seg.Contains("召唤物最大生命", StringComparison.Ordinal))
            {
                foreach (Match m in SummonMaxLifeRegex.Matches(seg))
                {
                    double v = MatchValue(m);
                    if (v == 0) continue;
                    summonMaxLifePct += v;
                    summonMaxLifeContribs.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Percent, v));
                }
            }
            if (seg.Contains("召唤物移动速度", StringComparison.Ordinal))
            {
                foreach (Match m in SummonMoveSpeedRegex.Matches(seg))
                {
                    double v = MatchValue(m);
                    if (v == 0) continue;
                    summonMoveSpeedPct += v;
                    summonMoveSpeedContribs.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Percent, v));
                }
            }
            if (seg.Contains("召唤物技能范围", StringComparison.Ordinal))
            {
                foreach (Match m in SummonSkillRangeRegex.Matches(seg))
                {
                    double v = MatchValue(m);
                    if (v == 0) continue;
                    summonSkillRangePct += v;
                    summonSkillRangeContribs.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Percent, v));
                }
            }
            if (seg.Contains("初始生长值", StringComparison.Ordinal))
            {
                foreach (Match m in MagusGrowthRegex.Matches(seg))
                {
                    double v = MatchValue(m);
                    if (v == 0) continue;
                    magusInitialGrowth += v;
                    magusGrowthContribs.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Flat, v));
                }
            }
        }
        if (enemyStatusCount > 0)
        {
            foreach (AffixStatCalculator.SegmentItem item in segments)
            {
                if (item.Segment.Contains("召唤物造成伤害时", StringComparison.Ordinal)
                    && item.Segment.Contains("敌人每有一种异常状态", StringComparison.Ordinal)
                    && item.Segment.Contains("击中伤害", StringComparison.Ordinal))
                {
                    double bonus = 15.0 * enemyStatusCount;
                    damageNormalPct += bonus;
                    damageContribs.Add(new StatAffixContribution(
                        "天赋", "敌人每有一种异常状态", "天赋", "异常状态计数", $"{enemyStatusCount} 种", "异常状态",
                        $"召唤物造成伤害时，敌人每有一种异常状态 +15% 击中伤害 × {enemyStatusCount} 种 = +{bonus:0.##}%",
                        StatAffixContributionKind.Percent, bonus, 1, CustomLabel: "敌人异常状态击中伤害"));
                    break;
                }
            }
        }

        // 核心天赋「同构武装」：召唤物获得主手武器加成；携带法杖或锡杖时额外 +30% 法术伤害。
        if (CoreTalentRules.HasCoreTalent(list, "同构武装"))
        {
            if (mainWeapon is not null)
            {
                double[] weaponBase = BasicFlatDamageCalculator.ComputeWeaponBaseFlat(mainWeapon, luck);
                double weaponSum = weaponBase.Sum();
                if (weaponSum > 0)
                {
                    minionBaseFlat += weaponSum;
                    baseFlatContribs.Add(new StatAffixContribution(
                        "天赋", "核心天赋 · 同构武装", "核心天赋", "主手武器加成", mainWeapon.WeaponName, "同构武装",
                        $"召唤物获得主手武器基础点伤 {weaponSum:0.##}", StatAffixContributionKind.BaseDamage, weaponSum, 1, CustomLabel: "同构武装"));
                }
                if (mainWeapon.WeaponName.Contains("法杖", StringComparison.Ordinal) || mainWeapon.WeaponName.Contains("锡杖", StringComparison.Ordinal))
                {
                    damageExtraFactor *= 1.30;
                    extraDamageContribs.Add(new StatAffixContribution(
                        "天赋", "核心天赋 · 同构武装", "核心天赋", "法杖/锡杖", mainWeapon.WeaponName, "同构武装",
                        "携带法杖或锡杖时，召唤物额外 +30% 法术伤害（×1.3）",
                        StatAffixContributionKind.Extra, 30, 1, CustomLabel: "同构武装"));
                }
            }
        }

        // 传奇中型天赋：每 2 点统御值，召唤物 +1% 攻击与施法速度。
        if (dominance > 0)
        {
            foreach (AffixStatCalculator.SegmentItem item in segments)
            {
                if (!item.Segment.Contains("点统御值", StringComparison.Ordinal) || !item.Segment.Contains("攻击与施法速度", StringComparison.Ordinal)) continue;
                foreach (Match m in DominationSpeedRegex.Matches(item.Segment))
                {
                    if (!double.TryParse(m.Groups["step"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double step)
                        || !double.TryParse(m.Groups["gain"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double gain)
                        || step <= 0 || gain <= 0) continue;
                    double add = Math.Floor(dominance / step) * gain * item.Mult;
                    if (add <= 0) continue;
                    speedNormalPct += add;
                    speedContribs.Add(new StatAffixContribution(
                        "天赋", "每 2 点统御值，召唤物 +1% 攻击与施法速度", "天赋", "统御值", $"{dominance:0.##} 点", "统御值",
                        $"floor({dominance:0.##} ÷ {step:0.##}) × {gain:0.##}% = +{add:0.##}% 召唤物攻击与施法速度",
                        StatAffixContributionKind.Percent, add, 1, CustomLabel: "统御值速度"));
                }
            }
        }

        bool isIntelligentConstruct = def.Tags.Contains("智械", StringComparer.Ordinal);
        double effectiveDominance = isIntelligentConstruct ? Math.Max(0, dominance) : 0;
        // 「至少拥有 N 点统御值时，智械召唤物额外 +X% 伤害」（仅智械）与「至少拥有 N 点统御值时，召唤物额外 +X% 伤害」（全部召唤物）；
        // 要求值区间（如 (70-80)）取上限作为门槛。
        if (dominance > 0)
        {
            foreach (AffixStatCalculator.SegmentItem item in segments)
            {
                if (!item.Segment.Contains("统御值", StringComparison.Ordinal) || !item.Segment.Contains("额外", StringComparison.Ordinal)) continue;
                foreach (Match dm in DominanceThresholdDamageRegex.Matches(item.Segment))
                {
                    bool onlyConstruct = dm.Groups["target"].Success;
                    if (onlyConstruct && !isIntelligentConstruct) continue;
                    double need = ReadThreshold(dm);
                    if (dominance < need) continue;
                    if (!TryReadSummonValue(dm, out double v) || v == 0) continue;
                    damageExtraFactor *= Math.Max(0, 1 + v * item.Mult * item.StackScale / 100.0);
                    extraDamageContribs.Add((AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Extra, v)
                        with { CustomLabel = onlyConstruct ? "统御值智械增伤" : "统御值召唤物增伤" }));
                }
            }
        }

        // 「具有 N 个召唤物时，额外 +X% 召唤物伤害」（配置项召唤物数量 ≥ 要求数量时生效，区间取上限）
        // 「每拥有一个召唤物，额外 +X% 召唤物伤害，最多 N 层」（按配置召唤物数量叠乘，上限 N 层）
        if (summonCount > 0)
        {
            foreach (AffixStatCalculator.SegmentItem item in segments)
            {
                if (!item.Segment.Contains("额外", StringComparison.Ordinal)) continue;
                if (!item.Segment.Contains("个召唤物", StringComparison.Ordinal)) continue;
                foreach (Match m in SummonCountThresholdDamageRegex.Matches(item.Segment))
                {
                    double need = ReadThreshold(m);
                    if (summonCount < need) continue;
                    if (!TryReadSummonValue(m, out double v) || v == 0) continue;
                    double scaled = v * item.Mult * item.StackScale;
                    damageExtraFactor *= Math.Max(0, 1 + scaled / 100.0);
                    extraDamageContribs.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Extra, v)
                        with { CustomLabel = "召唤物数量" });
                }

                foreach (Match m in PerSummonDamageRegex.Matches(item.Segment))
                {
                    if (!TryReadSummonValue(m, out double v) || v == 0) continue;
                    int cap = m.Groups["cap"].Success && int.TryParse(m.Groups["cap"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int c) ? c : 6;
                    int layers = Math.Min(summonCount, Math.Max(0, cap));
                    if (layers <= 0) continue;
                    damageExtraFactor *= Math.Max(0, 1 + v * layers * item.Mult * item.StackScale / 100.0);
                    extraDamageContribs.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Extra, v * layers)
                        with { CustomLabel = $"召唤物数量 ×{layers} 层" });
                }
            }
        }
        double summonMaxLife = Math.Max(0, def.HpAt(level) * (1 + summonMaxLifePct / 100.0));

        double summonDoubleChance = 0;
        foreach (AffixStatCalculator.SegmentItem item in segments)
        {
            if (!item.Segment.Contains("召唤物", StringComparison.Ordinal) || !item.Segment.Contains("双倍伤害", StringComparison.Ordinal)) continue;
            foreach (Match m in SummonDoubleDamageRegex.Matches(item.Segment))
            {
                if (!TryReadSummonValue(m, out double v) || v <= 0) continue;
                summonDoubleChance += v;
            }
        }
        // 「最近释放过智械 / 魔灵技能，+N% / 额外 +N% 召唤物伤害」：由配置项开关决定是否生效。
        if (recentIntelligentConstructSkillCast || recentMagusSkillCast)
        {
            foreach (AffixStatCalculator.SegmentItem item in segments)
            {
                foreach (string rawLine in item.Segment.Split('\n'))
                {
                    string line = rawLine.Trim();
                    bool applies = (recentIntelligentConstructSkillCast && line.Contains("最近释放过智械技能", StringComparison.Ordinal))
                        || (recentMagusSkillCast && line.Contains("最近释放过魔灵技能", StringComparison.Ordinal));
                    if (!applies) continue;
                    foreach (Match m in RecentSkillSummonDamageRegex.Matches(line))
                    {
                        if (!TryReadSummonValue(m, out double v) || v == 0) continue;
                        bool isExtra = m.Groups["extra"].Success || AffixStatCalculator.IsExtraMatch(line, m);
                        StatAffixContribution c = AffixStatCalculator.CreateContribution(item,
                            isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, v);
                        if (isExtra)
                        {
                            damageExtraFactor *= Math.Max(0, 1 + v * item.Mult * item.StackScale / 100.0);
                            extraDamageContribs.Add(c with { CustomLabel = "最近释放过智械/魔灵技能" });
                        }
                        else
                        {
                            damageNormalPct += v * item.Mult * item.StackScale;
                            damageContribs.Add(c with { CustomLabel = "最近释放过智械/魔灵技能" });
                        }
                    }
                }
            }
        }
        double summonDoubleFactor = 1 + Math.Min(100, summonDoubleChance) / 100.0;
        if (effectiveDominance > 0)
        {
            damageExtraFactor *= 1 + 0.03 * effectiveDominance;
            summonMoveSpeedPct += 2 * effectiveDominance;
        }

        // 第七批（2027-01-01）技能自带条件行：按统御值 / 召唤物数量折算的召唤物额外伤害、技能范围、移动速度
        // （如「每 20 点统御值，该技能召唤的召唤物额外 +5% 伤害」「每召唤 1 个蜘蛛坦克…额外 +3% 伤害」
        //  「每有一个召唤物，所有召唤物额外 +4.5% 伤害 / +4% 移动速度」）。
        if (skillInnate is { HasAnyEffect: true } summonInnate)
        {
            foreach (StatAffixContribution c in summonInnate.ContributionsOf(SkillInnateEffect.SummonExtraDamage))
            {
                if (Math.Abs(c.TotalValue) <= 1e-9) continue;
                damageExtraFactor *= Math.Max(0, 1 + c.TotalValue / 100.0);
                extraDamageContribs.Add(c);
            }

            foreach (StatAffixContribution c in summonInnate.ContributionsOf(SkillInnateEffect.SummonSkillRange))
            {
                if (Math.Abs(c.TotalValue) <= 1e-9) continue;
                summonSkillRangePct += c.TotalValue;
                summonSkillRangeContribs.Add(c);
            }

            foreach (StatAffixContribution c in summonInnate.ContributionsOf(SkillInnateEffect.SummonMoveSpeed))
            {
                if (Math.Abs(c.TotalValue) <= 1e-9) continue;
                summonMoveSpeedPct += c.TotalValue;
                summonMoveSpeedContribs.Add(c);
            }
        }

        // 冰焰特性：召唤物通用额外伤害（欢愉之焰·狱火沉沦）与按召唤物伤害类型匹配的元素额外伤害（冰结之心·你和召唤物额外 +X% 冰冷伤害）。
        if (traitEffects?.Gemma is { } gemma)
        {
            foreach (StatAffixContribution c in gemma.SummonExtraDamageContributions)
            {
                if (Math.Abs(c.TotalValue) <= 1e-9) continue;
                damageExtraFactor *= Math.Max(0, 1 + c.TotalValue / 100.0);
                extraDamageContribs.Add(c);
            }
            for (int e = 0; e < BasicFlatElements.Count; e++)
            {
                double elementFactor = gemma.SummonElementExtraFactor(e);
                if (Math.Abs(elementFactor - 1.0) <= 1e-9) continue;
                bool matchesType = def.DamageTypes.Any(t => BasicFlatElements.FromLabel(t) == e);
                if (!matchesType) continue;
                damageExtraFactor *= elementFactor;
                foreach (StatAffixContribution c in gemma.SummonElementExtra[e]) extraDamageContribs.Add(c);
            }
        }

        double dpsPerMinion = baseFlat * (skillMultiplier / 100.0) * speed * damageFactor * damageExtraFactor * critExpectation * summonDoubleFactor;
        double dps = dpsPerMinion * count * Math.Max(0, monsterTakenFactor);

        var rows = new Dictionary<CalcAffixStatRow, StatAffixResult>
        {
            [CalcAffixStatRow.SummonMaxLife] = new(
                CalcAffixStatRow.SummonMaxLife, "召唤物生命", Num(summonMaxLife), summonMaxLife, def.HpAt(level), summonMaxLifePct, 1,
                "Minion 表 hp", Num(def.HpAt(level)), $"来自召唤物编年史 Minion /60 页签（{def.Name} Lv.{level}）",
                "词缀提高", "「+N% 召唤物最大生命」合计", Signed(summonMaxLifePct) + "%",
                "额外乘区", "不产生额外乘区", "×1",
                "召唤物生命", "召唤物生命 = 编年史 hp × (1 + 召唤物最大生命% ÷ 100)",
                "公式：召唤物生命 = Minion 表 hp（按技能等级）×（1 + Σ「+N% 召唤物最大生命」÷ 100）。",
                "当前无召唤物最大生命词缀。", summonMaxLifeContribs),
            [CalcAffixStatRow.SummonMoveSpeed] = new(
                CalcAffixStatRow.SummonMoveSpeed, "召唤物移动速度", Signed(summonMoveSpeedPct) + "%", summonMoveSpeedPct, summonMoveSpeedPct, 0, 1,
                "基础移动速度", "0%", "默认召唤物移动速度加成为 0%",
                "词缀合计", "「+N% 召唤物移动速度」合计", Signed(summonMoveSpeedPct) + "%",
                "额外乘区", "不产生额外乘区", "×1",
                "召唤物移动速度", "仅统计含「召唤物移动速度」的普通百分比词缀",
                "公式：召唤物移动速度 = Σ「+N% 召唤物移动速度」。",
                "当前无召唤物移动速度词缀。", summonMoveSpeedContribs),
            [CalcAffixStatRow.SummonSkillRange] = new(
                CalcAffixStatRow.SummonSkillRange, "召唤物技能范围", Signed(summonSkillRangePct) + "%", summonSkillRangePct, summonSkillRangePct, 0, 1,
                "基础范围", "0%", "默认召唤物技能范围加成为 0%",
                "词缀合计", "「+N% 召唤物技能范围」合计", Signed(summonSkillRangePct) + "%",
                "额外乘区", "不产生额外乘区", "×1",
                "召唤物技能范围", "召唤物模式下核心技能范围使用该类词缀",
                "公式：召唤物技能范围 = Σ「+N% 召唤物技能范围」；仅召唤物模式下替代角色技能范围。",
                "当前无召唤物技能范围词缀。", summonSkillRangeContribs),
            [CalcAffixStatRow.MagusInitialGrowth] = new(
                CalcAffixStatRow.MagusInitialGrowth, "魔灵初始生长值", Num(magusInitialGrowth), magusInitialGrowth, magusInitialGrowth, 0, 1,
                "基础生长值", "0", "默认初始生长值为 0",
                "词缀合计", "「魔灵 +N 初始生长值」固定值相加", Signed(magusInitialGrowth),
                "额外乘区", "不产生额外乘区", "×1",
                "魔灵初始生长值", "固定值合计",
                "公式：魔灵初始生长值 = Σ「魔灵 +N 初始生长值」。",
                "当前无魔灵初始生长值词缀。", magusGrowthContribs),
            [CalcAffixStatRow.SummonBaseFlat] = new(
                CalcAffixStatRow.SummonBaseFlat, "召唤物基础点伤", Num(baseFlat), baseFlat, summonAddedFlat, 0, 1,
                "Minion 表 damage", Num(minionBaseFlat), $"来自召唤物编年史 Minion /60 页签（{def.Name} Lv.{level}）",
                "召唤物附加点伤", "「召唤物附加 X - Y 点<类型>伤害」按召唤物伤害类型匹配取均值", Signed(summonAddedFlat),
                "技能等级", "按所选召唤技能等级取表值", $"Lv.{level}",
                "召唤物基础点伤", summonAddedFlat != 0 ? "编年史 Minion 表 damage + 召唤物附加点伤" : "编年史 Minion 表 damage 列",
                $"公式：召唤物基础点伤 = tlidb Minion /60 页签 skill_level={level} 行的 damage 值（{Num(minionBaseFlat)}）+ 匹配召唤物伤害类型的「召唤物附加 X - Y 点…伤害」均值（{Num(summonAddedFlat)}），来源 {def.SourceUrl}。",
                "未找到对应召唤物编年史数据。", baseFlatContribs),
            [CalcAffixStatRow.SummonSkillMultiplier] = new(
                CalcAffixStatRow.SummonSkillMultiplier, "召唤物技能倍率", Num(skillMultiplier) + "%", skillMultiplier, skillMultiplier, 0, 1,
                isMagus ? $"魔灵{modeName}技能" : "召唤物基础技能", selectedMinionSkill is null ? "—" : selectedMinionSkill.Name,
                isMagus
                    ? $"Minion 页签魔灵{modeName}技能（{MagusSkillModeRules.SkillTag(effectiveMode)}）"
                    : "Minion 页签召唤物技能第一项（基础技能）",
                "伤害倍率", "页面「伤害倍率」静态数值", Num(skillMultiplier) + "%",
                "额外乘区", "技能倍率不参与额外乘区", "×" + Num(skillMultiplier / 100.0),
                "召唤物技能倍率", isMagus ? $"按魔灵{modeName}技能的伤害倍率" : "按 Minion 数据中召唤物基础技能的伤害倍率",
                isMagus
                    ? $"公式：召唤物技能倍率取 Minion 数据中魔灵{modeName}技能（{MagusSkillModeRules.SkillTag(effectiveMode)}标签）的伤害倍率；缺失时回退基础技能，均缺失时按 100%。"
                    : "公式：召唤物技能倍率取 Minion 数据 MinionSkills[0].damageMultiplier；缺失时按 100%。",
                "当前无召唤物技能倍率数据（按 100% 计）。", Array.Empty<StatAffixContribution>()),
            [CalcAffixStatRow.SummonSpeed] = new(
                CalcAffixStatRow.SummonSpeed, "召唤物速度", Num(speed), speed, baseSpeed, speedNormalPct,
                (1 + speedNormalPct / 100.0) * speedExtraFactor,
                "基础速度", Num(baseSpeed), selectedMinionSkill is null ? "无召唤物技能数据，默认 1" : $"{selectedMinionSkill.Name} 基础速度（{(selectedMinionSkill.CastSpeed is not null ? "施法速度" : "攻击速度")}）",
                "词缀提高", "召唤物攻击 / 施法速度提高% 相加", Signed(speedNormalPct) + "%",
                "额外乘区", "额外召唤物速度词缀独立相乘", "×" + Num(speedExtraFactor),
                "召唤物速度", "最终速度 = 基础速度 × (1 + 普通提高%) × 额外乘区",
                "公式：召唤物速度 = 基础速度 × (1 + 召唤物速度提高% ÷ 100) × Π(1 + 额外召唤物速度% ÷ 100)。",
                "当前无召唤物速度词缀。", speedContribs),
            [CalcAffixStatRow.SummonDamageBonus] = new(
                CalcAffixStatRow.SummonDamageBonus, "召唤物伤害提高", Signed(damageNormalPct) + "%", damageNormalPct, damageNormalPct, damageNormalPct, 1,
                "基础提高", "0%", "无召唤物伤害词缀时为 0%",
                "词缀合计", "「召唤物伤害 / 召唤物元素伤害 / 召唤物火焰伤害…」普通提高% 相加", Signed(damageNormalPct) + "%",
                "额外乘区", "普通提高不产生额外乘区", "×1",
                "召唤物伤害提高", "仅统计含「召唤物」文本的词缀",
                "公式：召唤物伤害提高% = Σ 含「召唤物」的普通伤害词缀百分点（按召唤物伤害类型匹配，元素词缀命中非物理类型时计入）。",
                "当前词缀列表中暂无召唤物伤害词缀。", damageContribs),
            [CalcAffixStatRow.SummonExtraDamageBonus] = new(
                CalcAffixStatRow.SummonExtraDamageBonus, "额外召唤物伤害", Signed(damageExtraNormalPct) + "%", damageExtraNormalPct, damageExtraNormalPct, damageExtraNormalPct, damageExtraFactor,
                "额外乘区", "×1", "无额外召唤物伤害词缀时乘区为 ×1",
                "词缀合计", "额外召唤物伤害% 相加后独立相乘", Signed(damageExtraNormalPct) + "%",
                "额外乘区", "独立乘区 = Π(1 + 额外召唤物伤害% ÷ 100)", "×" + Num(damageExtraFactor),
                "额外召唤物伤害", "行值显示净百分点，乘区实际为乘算",
                "公式：额外召唤物伤害乘区 = Π(1 + 每条额外召唤物伤害% ÷ 100)。",
                "当前词缀列表中暂无额外召唤物伤害词缀。", extraDamageContribs),
            [CalcAffixStatRow.SummonCritChance] = new(
                CalcAffixStatRow.SummonCritChance, "召唤物暴击率", Num(critChance) + "%", critChance, critValue, critValuePct, critValueExtraFactor,
                "Minion 暴击值", Num(def.CritValue ?? 0), $"来自 Minion 页签暴击值（{def.Name}）",
                "词缀暴击值", "固定 + 百分比提高", Signed(critValueFlat) + " / " + Signed(critValuePct) + "%",
                "额外乘区", "额外召唤物暴击值独立相乘", "×" + Num(critValueExtraFactor),
                "召唤物暴击率", "最终暴击值 ÷ 100 = 暴击率%（上限 100%）",
                "公式：最终暴击值 = (Minion 暴击值 + 固定召唤物暴击值) × (1 + 召唤物暴击值提高%) × 额外乘区；暴击率% = clamp(最终暴击值 ÷ 100, 0, 100)。",
                "当前无召唤物暴击值词缀（Minion 基础暴击值 500 → 5%）。", critValueContribs),
            [CalcAffixStatRow.SummonCritDamage] = new(
                CalcAffixStatRow.SummonCritDamage, "召唤物暴击伤害", Num(critDamage) + "%", critDamage, def.CritDamage ?? 150, critDamageBonusPct, critDamageExtraFactor,
                "Minion 暴击伤害", Num(def.CritDamage ?? 150) + "%", $"来自 Minion 页签暴击伤害（{def.Name}）",
                "词缀合计", "「召唤物暴击伤害」% 相加", Signed(critDamageBonusPct) + "%",
                "额外乘区", "额外召唤物暴击伤害独立相乘", "×" + Num(critDamageExtraFactor),
                "召唤物暴击伤害", "基础暴击伤害 + 词缀加成（额外词缀另乘）",
                "公式：召唤物暴击伤害 = (Minion 基础暴击伤害 + 词缀百分点) × Π(1 + 额外召唤物暴击伤害% ÷ 100)。",
                "当前无召唤物暴击伤害词缀（Minion 基础 150%）。", critDamageContribs),
            [CalcAffixStatRow.SummonCount] = new(
                CalcAffixStatRow.SummonCount, "召唤物数量", count.ToString(CultureInfo.InvariantCulture), count, baseCount, countBonus, 1,
                "技能最大召唤数", baseCount.ToString(CultureInfo.InvariantCulture), "来自技能描述「最多召唤 N 个召唤物」",
                "词缀增量", "「+N 召唤物数量上限」合计", Signed(countBonus),
                "额外乘区", "数量不参与额外乘区", "×1",
                "召唤物数量", "总秒伤按数量乘算",
                "公式：召唤物数量 = 技能最大召唤数 + Σ「+N 召唤物数量上限」。",
                $"当前使用技能最大召唤数 {baseCount}。", countContribs),
            [CalcAffixStatRow.SummonDps] = new(
                CalcAffixStatRow.SummonDps, "召唤物秒伤", DpsCalculator.FormatDps(dps), dps, dpsPerMinion, 0, damageExtraFactor,
                "单召唤物秒伤", Num(dpsPerMinion), "基础点伤 × 技能倍率 × 速度 × 召唤物伤害提高 × 暴击期望",
                "召唤物数量", "技能最大召唤数 + 词缀", count.ToString(CultureInfo.InvariantCulture) + " 个",
                "额外乘区", $"额外召唤物伤害乘区 ×{Num(damageExtraFactor)}", "×" + Num(damageExtraFactor),
                "召唤物秒伤", "总秒伤 = 单召唤物秒伤 × 数量",
                "公式：召唤物秒伤 = 基础点伤 × 召唤物技能倍率% × 召唤物速度 × (1 + 召唤物伤害提高% ÷ 100) × 额外召唤物伤害乘区 × 暴击期望 × 召唤物数量（仅「计算模式」为召唤物时计入）。",
                "当前无召唤物数据。", extraDamageContribs),
        };

        return new SummonCalculationResult(
            baseFlat, skillMultiplier, speed, damageNormalPct, damageExtraNormalPct, damageExtraFactor,
            critChance, critDamage, count, dps, rows);
    }

    private static readonly Regex MagusSkillDamageRegex = new(
        @"(?<extra>额外\s*)?(?:(?<outer>[+-])\s*)?" + NumToken + @"\s*%\s*(?:额外\s*)?魔灵技能伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex MagusEnhancedSkillDamageRegex = new(
        @"(?<extra>额外\s*)?(?:(?<outer>[+-])\s*)?" + NumToken + @"\s*%\s*魔灵强化技能伤害和强化技能造成的异常伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex MagusUltimateSkillDamageRegex = new(
        @"(?<extra>额外\s*)?(?:(?<outer>[+-])\s*)?" + NumToken + @"\s*%\s*魔灵终极技能伤害和终极技能造成的异常伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「至少拥有 N 点统御值时，智械召唤物额外 +X% 伤害」「至少拥有 (70-80) 点统御值时，召唤物额外 +(45-50)% 伤害」
    private static readonly Regex DominanceThresholdDamageRegex = new(
        @"至少拥有\s*(?:\(\s*(?<needLo>\d+(?:\.\d+)?)\s*[-~–—]\s*(?<needHi>\d+(?:\.\d+)?)\s*\)|(?<need>\d+(?:\.\d+)?))\s*点统御值时[，,]?\s*(?<target>智械)?召唤物额外\s*\+?\s*(?:" + NumToken + @")\s*%\s*伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「具有 (1-8) 个召唤物时，额外 +(35-36)% 召唤物伤害」（要求数量区间取上限）
    private static readonly Regex SummonCountThresholdDamageRegex = new(
        @"具有\s*(?:\(\s*(?<needLo>\d+(?:\.\d+)?)\s*[-~–—]\s*(?<needHi>\d+(?:\.\d+)?)\s*\)|(?<need>\d+(?:\.\d+)?))\s*个召唤物时[，,]?\s*额外\s*\+?\s*(?:" + NumToken + @")\s*%\s*召唤物伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「每拥有一个召唤物，额外 +N% 召唤物伤害，最多 6 层」
    private static readonly Regex PerSummonDamageRegex = new(
        @"每拥有(?:一|1)个召唤物[，,]\s*额外\s*\+?\s*(?:" + NumToken + @")\s*%\s*召唤物伤害(?:[，,]\s*最多\s*(?<cap>\d+)\s*层)?",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex DominationSpeedRegex = new(
        @"每\s*(?<step>\d+(?:\.\d+)?)\s*点统御值[，,\s]*召唤物\s*\+?\s*(?<gain>\d+(?:\.\d+)?)\s*%\s*攻击与施法速度",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex RecentSkillSummonDamageRegex = new(
        @"(?<extra>额外\s*)?(?:(?<outer>[+-])\s*)?" + NumToken + @"\s*%\s*(?:额外\s*)?召唤物伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex SummonDoubleDamageRegex = new(
        @"召唤物\s*(?:(?<outer>[+-])?\s*)?" + NumToken + @"\s*%\s*几率造成双倍伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static bool TryReadSummonValue(Match m, out double value)
    {
        value = 0;
        string raw = m.Groups["hi"].Success ? m.Groups["hi"].Value : m.Groups["num"].Value;
        if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value)) return false;
        if (m.Groups["outer"].Value == "-" && value > 0) value = -value;
        return true;
    }

    /// <summary>读取「至少拥有 N / 具有 N」阈值：区间 (lo-hi) 取上限作为要求数量。</summary>
    private static double ReadThreshold(Match m)
    {
        string raw = m.Groups["needHi"].Success ? m.Groups["needHi"].Value
            : m.Groups["need"].Success ? m.Groups["need"].Value : string.Empty;
        return double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0;
    }

    private static readonly Regex SummonMaxLifeRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + NumToken + @"\s*%\s*(?:额外\s*)?召唤物最大生命",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex SummonMoveSpeedRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + NumToken + @"\s*%\s*(?:额外\s*)?召唤物移动速度",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex SummonSkillRangeRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + NumToken + @"\s*%\s*(?:额外\s*)?召唤物技能范围",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex MagusGrowthRegex = new(
        @"魔灵\s*\+?\s*" + NumToken + @"\s*初始生长值",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex BondSummonDamageRegex = new(
        @"(?<extra>额外\s*)?(?:(?<outer>[+-])\s*)?" + NumToken + @"\s*%\s*(?:额外\s*)?召唤物伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex BondSummonCritValueRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + NumToken + @"\s*%\s*召唤物暴击值",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static void ApplyBondAffixes(
        AffixStatCalculator.SegmentItem[] segments,
        bool hasBond, int stacks, int cap,
        ref double damageNormalPct, ref double damageExtraNormalPct, ref double damageExtraFactor, ref double critValuePct,
        List<StatAffixContribution> damageContribs, List<StatAffixContribution> extraDamageContribs,
        List<StatAffixContribution> critValueContribs)
    {
        if (!hasBond) return;

        foreach (AffixStatCalculator.SegmentItem item in segments)
        {
            foreach (string rawLine in item.Segment.Split('\n'))
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || !line.Contains("纽带", StringComparison.Ordinal)) continue;

                bool atCap = cap > 0 && stacks >= cap;
                bool applies = line.Contains("拥有纽带时", StringComparison.Ordinal) && hasBond
                    || line.Contains("纽带达到上限时", StringComparison.Ordinal) && atCap
                    || line.Contains("每拥有 1 层纽带", StringComparison.Ordinal) && stacks > 0;
                if (!applies) continue;

                foreach (Match m in BondSummonDamageRegex.Matches(line))
                {
                    double v = MatchValue(m);
                    if (v == 0) continue;
                    bool isExtra = m.Groups["extra"].Success || line.Contains("额外", StringComparison.Ordinal);
                    double scale = line.Contains("每拥有 1 层纽带", StringComparison.Ordinal) ? stacks : 1;
                    var contrib = AffixStatCalculator.CreateContribution(
                        item, isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, v);
                    if (isExtra)
                    {
                        double total = v * scale;
                        damageExtraNormalPct += total;
                        damageExtraFactor *= Math.Max(0, 1 + total / 100.0);
                        extraDamageContribs.Add(contrib with { CustomLabel = line.Contains("每拥有 1 层纽带", StringComparison.Ordinal) ? $"纽带 ×{stacks} 层" : "纽带" });
                    }
                    else
                    {
                        double total = v * scale;
                        damageNormalPct += total;
                        damageContribs.Add(contrib with { CustomLabel = line.Contains("每拥有 1 层纽带", StringComparison.Ordinal) ? $"纽带 ×{stacks} 层" : "纽带" });
                    }
                }

                if (line.Contains("每拥有 1 层纽带", StringComparison.Ordinal))
                {
                    foreach (Match m in BondSummonCritValueRegex.Matches(line))
                    {
                        double v = MatchValue(m);
                        if (v == 0) continue;
                        double total = v * stacks;
                        critValuePct += total;
                        critValueContribs.Add(AffixStatCalculator.CreateContribution(
                            item, StatAffixContributionKind.Percent, v) with { CustomLabel = $"纽带 ×{stacks} 层" });
                    }
                }
            }
        }
    }

    // 「召唤物 +(220-250)% 暴击值和 130% 暴击伤害」（2027-01-02）：释放激发技能时生效。
    private static readonly Regex SummonCritSetRegex = new(
        @"召唤物\s*(?<sign>[+-])?\s*(?:\(\s*(?<vlo>\d+(?:\.\d+)?)\s*[-~–—]\s*(?<vhi>\d+(?:\.\d+)?)\s*\)|(?<vnum>\d+(?:\.\d+)?))\s*%\s*暴击值"
        + @"(?:和\s*(?<sign2>[+-])?\s*(?:\(\s*(?<dlo>\d+(?:\.\d+)?)\s*[-~–—]\s*(?<dhi>\d+(?:\.\d+)?)\s*\)|(?<dnum>\d+(?:\.\d+)?))\s*%\s*暴击伤害)?",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「至少拥有 (6-7) 层聚能祝福时」（2027-01-02）。
    private static readonly Regex FocusStacksConditionRegex = new(
        @"至少拥有\s*(?:\(\s*(?<lo>\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>\d+(?:\.\d+)?)\s*\)|(?<num>\d+(?:\.\d+)?))\s*层聚能祝福",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>
    /// 条件类召唤物词缀（2027-01-02 新增）：条件从句由调用方传入，开关 / 层数不满足时返回 false（不计入）；
    /// 满足时按普通词缀文本解析并累加到对应累加器。
    /// </summary>
    private static bool TryApplyConditionalSummonClause(
        string condition,
        string clause,
        AffixStatCalculator.SegmentItem item,
        SummonMinionDefinition def,
        BlessingSnapshot? blessings,
        bool isLifeOrShieldAtLeastHalf,
        bool recentExcitationSkillCast,
        List<StatAffixContribution> extraDamageContribs,
        List<StatAffixContribution> critValueContribs,
        List<StatAffixContribution> critDamageContribs,
        ref double damageExtraNormalPct,
        ref double damageExtraFactor,
        ref double critValuePct,
        ref double critDamageBonusPct)
    {
        if (condition.Length == 0)
        {
            return false;
        }

        // 生命或护盾大于等于 50% 时，额外 +N% 召唤物伤害
        if (condition.Contains("生命或护盾", StringComparison.Ordinal))
        {
            if (!isLifeOrShieldAtLeastHalf)
            {
                return false;
            }

            bool matched = false;
            foreach (Regex rx in new[] { SummonDamageAfterRegex, SummonDamageAroundRegex })
            {
                foreach (Match m in rx.Matches(clause))
                {
                    if (m.Groups["construct"].Success && !def.Tags.Contains("智械", StringComparer.Ordinal)) continue;
                    string type = m.Groups["type"].Success ? m.Groups["type"].Value : "";
                    if (!TypeMatches(type, def)) continue;
                    double v = MatchValue(m);
                    if (v == 0) continue;
                    extraDamageContribs.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Extra, v));
                    damageExtraNormalPct += v;
                    damageExtraFactor *= 1 + v / 100.0;
                    matched = true;
                }
            }

            return matched;
        }

        // 至少拥有 N 层聚能祝福时，额外 +N% 召唤物伤害
        if (condition.Contains("聚能祝福", StringComparison.Ordinal))
        {
            double need = 0;
            Match cm = FocusStacksConditionRegex.Match(condition);
            if (cm.Success)
            {
                string token = cm.Groups["hi"].Success ? cm.Groups["hi"].Value : cm.Groups["num"].Value;
                double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out need);
            }

            if (blessings is not { IsFocusEnabled: true } || blessings.FocusStacks < need)
            {
                return false;
            }

            bool matched = false;
            foreach (Regex rx in new[] { SummonDamageAfterRegex, SummonDamageAroundRegex })
            {
                foreach (Match m in rx.Matches(clause))
                {
                    if (m.Groups["construct"].Success && !def.Tags.Contains("智械", StringComparer.Ordinal)) continue;
                    string type = m.Groups["type"].Success ? m.Groups["type"].Value : "";
                    if (!TypeMatches(type, def)) continue;
                    double v = MatchValue(m);
                    if (v == 0) continue;
                    extraDamageContribs.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Extra, v));
                    damageExtraNormalPct += v;
                    damageExtraFactor *= 1 + v / 100.0;
                    matched = true;
                }
            }

            return matched;
        }

        // 释放激发技能时，召唤物 +N% 暴击值和 N% 暴击伤害
        if (condition.Contains("激发", StringComparison.Ordinal))
        {
            if (!recentExcitationSkillCast)
            {
                return false;
            }

            bool matched = false;
            foreach (Match m in SummonCritSetRegex.Matches(clause))
            {
                double cv = ReadAverage(m, "vlo", "vhi", "vnum");
                if (m.Groups["sign"].Value == "-") cv = -cv;
                if (cv != 0)
                {
                    critValueContribs.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Percent, cv));
                    critValuePct += cv;
                    matched = true;
                }

                if (m.Groups["dnum"].Success || m.Groups["dlo"].Success)
                {
                    double cd = ReadAverage(m, "dlo", "dhi", "dnum");
                    if (m.Groups["sign2"].Value == "-") cd = -cd;
                    if (cd != 0)
                    {
                        critDamageContribs.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Percent, cd));
                        critDamageBonusPct += cd;
                        matched = true;
                    }
                }
            }

            return matched;
        }

        return false;
    }

    private static double ReadAverage(Match m, string loGroup, string hiGroup, string numGroup)
    {
        if (m.Groups[numGroup].Success)
        {
            return ParseDouble(m.Groups[numGroup].Value);
        }

        if (m.Groups[loGroup].Success && m.Groups[hiGroup].Success)
        {
            return (ParseDouble(m.Groups[loGroup].Value) + ParseDouble(m.Groups[hiGroup].Value)) / 2.0;
        }

        return 0;
    }

    private static bool TypeMatches(string type, SummonMinionDefinition def)
    {
        if (string.IsNullOrEmpty(type)) return true;
        if (type == "元素")
        {
            return def.DamageTypes.Any(t => t is "火焰" or "冰冷" or "冰霜" or "闪电" or "腐蚀");
        }

        string normalized = type == "冰霜" ? "冰冷" : type;
        return def.DamageTypes.Any(t => (t == "冰霜" ? "冰冷" : t) == normalized);
    }

    private static bool IsExcludedClause(string clause)
    {
        foreach (string kw in ExcludedClauseKeywords)
        {
            if (clause.Contains(kw, StringComparison.Ordinal)) return true;
        }

        return false;
    }

    private static bool IsConditionClause(string clause)
    {
        if (clause.EndsWith("时", StringComparison.Ordinal) || clause.EndsWith("后", StringComparison.Ordinal)) return true;
        foreach (string cue in ConditionCues)
        {
            if (clause.Contains(cue, StringComparison.Ordinal)) return true;
        }

        return false;
    }

    private static IEnumerable<(string Clause, bool Conditional)> SplitClauses(string segment)
    {
        foreach (string rawLine in segment.Split('\n'))
        {
            bool conditional = false;
            foreach (string raw in rawLine.Split(ClauseSeparators, StringSplitOptions.RemoveEmptyEntries))
            {
                string clause = raw.Trim();
                if (clause.Length == 0) continue;
                yield return (clause, conditional);
                if (!conditional && IsConditionClause(clause))
                {
                    conditional = true;
                }
            }
        }
    }

    private static double ParseDouble(string text)
        => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0;

    private static double ParseRangeOrNumber(string text)
    {
        string s = text.Trim();
        if (s.StartsWith('(') && s.EndsWith(')'))
        {
            s = s[1..^1].Trim();
            string[] parts = s.Split(new[] { '-', '~', '–', '—' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2)
            {
                return (ParseDouble(parts[0]) + ParseDouble(parts[1])) / 2.0;
            }
        }

        return ParseDouble(s);
    }

    private static double MatchValue(Match m)
    {
        Group num = m.Groups["num"];
        Group lo = m.Groups["lo"];
        Group hi = m.Groups["hi"];
        double value;
        if (num.Success)
        {
            value = ParseDouble(num.Value);
        }
        else if (lo.Success && hi.Success)
        {
            value = (ParseDouble(lo.Value) + ParseDouble(hi.Value)) / 2.0;
        }
        else
        {
            return 0;
        }

        string sign = m.Groups["sign"].Value;
        if (sign == "-" && value > 0)
        {
            value = -value;
        }

        return value;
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
