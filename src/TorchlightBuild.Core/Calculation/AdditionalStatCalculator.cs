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

    /// <summary>技能自带「该技能 +N% 斩击几率」整行（2027-01-01）：仅从当前所选技能描述读取。</summary>
    private static readonly Regex SkillInnateSlashChanceRegex = new(
        @"^该技能\s*(?<sign>[+-])?\s*(?<n>\d+(?:\.\d+)?)\s*%\s*斩击几率\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>「+N 点连携起手技获得的连携点」（装备 / 天赋 / 专属词缀 / 辅助「调息」等，第七批 2027-01-01）。</summary>
    private static readonly Regex ComboPointGainRegex = new(
        @"(?<sign>[+-])?\s*(?<n>\d+)\s*点连携起手技获得的连携点",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>「+N% 连携终结技增幅」（装备 / 天赋 / 专属词缀，区间取上限；排除技能自带「该技能」与辅助「被辅助技能」，2027-01-01 连携菜单）。</summary>
    private static readonly Regex ComboFinisherAmpAffixRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + AffixStatCalculator.NumAlternation + @"\s*%\s*连携终结技增幅",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    /// <summary>辅助「被辅助技能 +N% 连携终结技增幅」（如调息；无加号写法如「被辅助技能 5.4% 连携终结技增幅」同样匹配）。</summary>
    private static readonly Regex ComboFinisherAmpSupportRegex = new(
        @"被辅助技能\s*(?:额外\s*)?(?:(?<outer>[+-])\s*)?" + AffixStatCalculator.NumAlternation + @"\s*%\s*连携终结技增幅",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    /// <summary>技能自带「该技能 +N% 连携终结技增幅」整行。</summary>
    private static readonly Regex ComboFinisherAmpInnateRegex = new(
        @"^该技能\s*(?:额外\s*)?(?:(?<outer>[+-])\s*)?" + AffixStatCalculator.NumAlternation + @"\s*%\s*连携终结技增幅\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    /// <summary>技能自带「每消耗 1 点连携点，该技能的连携终结技 +N% 技能范围」等行不视为终结技增幅。</summary>
    /// <summary>非终结技增幅的文本排除（技能范围 / 返还 / 攻击速度等）。</summary>
    private static readonly string[] ComboFinisherAmpExcludedKeywords = { "该技能", "被辅助技能", "技能范围", "返还", "攻击速度", "施法速度" };
    /// <summary>技能自带「该技能的地面蓄能层数上限为 N」整行（2027-01-01 第四批，地面技能同名共用）。</summary>
    private static readonly Regex SkillGroundChargeStackCapRegex = new(
        @"^该技能的地面蓄能层数上限为\s*(?<n>\d+)\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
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

    // ===== 2027-01-01 第五批：射线条数（技能基础条数 + Σ「+N 射线条数」词缀；毁灭光炮按每条 +21.5% 伤害） =====

    /// <summary>技能描述「基础发射 N 条射线」（如高能光束「基础发射 1 条射线」）。</summary>
    private static readonly Regex SkillBaseRayCountRegex = new(
        @"基础发射\s*(?<n>\d+)\s*条射线",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>
    /// 技能声明射线条数不受加成影响（射线条数按基础条数封顶）：
    /// 「该技能的射线条数不受数量加成」（雷暴射线）/「该技能发射的射线不受射线条数加成影响」（冰霜羁绊）/
    /// 「不受射线条数加成和折射次数加成影响」（冰魄射线）/「该技能的射线数量不受射线条数影响」（流焰炎蛇引）。
    /// 不含「不受射线长度加成影响」（射线长度，非条数），也不含毁灭光炮「该技能发射的射线不受任何加成影响」
    /// （该句为射线本体不受加成、射线长度加成转技能范围；毁灭光炮的「每 1 射线条数，该技能额外 21.5% 伤害」需按词缀 +N 射线条数正常折算）。
    /// </summary>
    private static readonly Regex SkillNoRayCountBonusRegex = new(
        @"(?:射线条数|射线数量)不受(?:射线条数|数量)(?:加成)?(?:影响)?|不受射线条数加成(?:和折射次数加成)?(?:影响)?",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>词缀「+N 射线条数」（如锡杖至臻后缀「+4 射线条数」）。</summary>
    private static readonly Regex RayCountAffixRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + AffixStatCalculator.NumAlternation + @"\s*射线条数",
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

    /// <summary>
    /// 计算页「引导层数上限」行的**额外增量**合计（词缀列表中「+N 引导层数上限」+ 英雄特性提供的引导层数上限，
    /// 不含所选技能自身的基础引导层数；2027-01-01 第三批，第四批补充英雄特性来源），
    /// 供所选技能「每 +1 额外引导层数上限，该技能额外 N% 伤害」按额外层数折算为额外伤害（多层同源加算，不叠乘）。
    /// </summary>
    public static double CalculateGuideLayerUpperBonus(
        BuildAffixList list, BlessingSnapshot? blessings = null, HeroTraitEffects? traitEffects = null)
    {
        double total = 0;
        if (list is not null)
        {
            AffixStatCalculator.SegmentItem[] segments = AffixStatCalculator.MaterializeSegments(list, blessings, traitEffects);
            var contribs = new List<StatAffixContribution>();
            foreach (AffixStatCalculator.SegmentItem item in segments)
            {
                CollectFlatRange(item, GuideUpperRegex, contribs, "引导层数上限", prefilter: "引导");
            }
            total += contribs.Sum(c => c.TotalValue);
        }

        if (traitEffects is not null)
        {
            total += traitEffects.GuideLayerUpperExtra.Sum(c => c.TotalValue);
        }

        return total;
    }

    /// <summary>
    /// 计算页「引导层数上限」行的**总值** = 技能基础层数（所选技能描述「引导层数最多 N 层」，有引导说明但无明确数字按 5 层；
    /// 无引导说明按 0）+ <see cref="CalculateGuideLayerUpperBonus"/>（词缀 + 英雄特性额外增量），
    /// 供「每层引导层数使该技能 +N% 范围 / 使狂风 +N% 技能范围」（2027-01-01 第六批）按层数折算；与「引导层数上限」行取值一致。
    /// </summary>
    public static double CalculateGuideLayerUpperTotal(
        BuildAffixList list, string? selectedSkillText, BlessingSnapshot? blessings = null, HeroTraitEffects? traitEffects = null)
    {
        double baseValue = 0;
        if (!string.IsNullOrEmpty(selectedSkillText) && selectedSkillText.Contains("引导层数", StringComparison.Ordinal))
        {
            Match m = SkillGuideMaxRegex.Match(selectedSkillText);
            baseValue = m.Success && int.TryParse(m.Groups["n"].Value, out int n) ? n : 5;
        }

        return Math.Max(0, baseValue + CalculateGuideLayerUpperBonus(list, blessings, traitEffects));
    }

    /// <summary>
    /// 计算页「地面蓄能层数」行的总值 = 基础层数（所选技能描述「该技能的地面蓄能层数上限为 N」，未指定时默认 1 层）
    /// + Σ「+N 地面蓄能层数上限」词缀（区间取上限、天赋按投入点数放大；2027-01-01 第四批补充）。
    /// 供「每消耗 1 地面蓄能…额外 +N% 伤害」按满层折算；计算入口在技能自带词缀解析前调用，与后续属性行取值一致。
    /// </summary>
    public static double CalculateGroundChargeStacks(
        BuildAffixList list, string? selectedSkillText, BlessingSnapshot? blessings = null, HeroTraitEffects? traitEffects = null)
    {
        double baseStacks = GameConstants.BaseGroundChargeStacks;
        if (!string.IsNullOrWhiteSpace(selectedSkillText))
        {
            foreach (string rawLine in selectedSkillText.Split('\n'))
            {
                Match gm = SkillGroundChargeStackCapRegex.Match(rawLine.Trim());
                if (gm.Success
                    && int.TryParse(gm.Groups["n"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int cap)
                    && cap >= 0)
                {
                    baseStacks = cap;
                }
            }
        }

        double bonus = 0;
        if (list is not null)
        {
            AffixStatCalculator.SegmentItem[] segments = AffixStatCalculator.MaterializeSegments(list, blessings, traitEffects);
            foreach (AffixStatCalculator.SegmentItem item in segments)
            {
                if (!item.Segment.Contains("地面蓄能层数上限", StringComparison.Ordinal)) continue;
                foreach (Match m in GroundChargeStackCapRegex.Matches(item.Segment))
                {
                    if (!AffixStatCalculator.TryGetSignedValue(item.Segment, m, out double v) || v == 0) continue;
                    bonus += v * item.Mult * item.StackScale;
                }
            }
        }

        // 与深海共舞·绝音断骨：+1 地面蓄能层数上限
        bonus += traitEffects?.Selena?.GroundChargeStackCapBonus ?? 0;

        return Math.Max(0, baseStacks + bonus);
    }

    /// <summary>
    /// 计算页「射线条数」行的实际条数（2027-01-01 第五批）：基础条数 = 所选技能描述「基础发射 N 条射线」（未声明时按 1 条）
    /// + Σ「+N 射线条数」词缀（区间取上限、天赋按投入点数放大）；技能声明「射线条数不受加成影响 / 射线不受任何加成影响」时词缀不生效（按基础条数封顶）。
    /// 供技能自带「每 1 射线条数，该技能额外 +N% 伤害」（毁灭光炮）折算；与「射线条数」行取值一致。
    /// </summary>
    public static double CalculateRayCount(
        BuildAffixList list, string? selectedSkillText, BlessingSnapshot? blessings = null, HeroTraitEffects? traitEffects = null)
    {
        (double baseCount, bool blocked) = ParseSkillRayCount(selectedSkillText);
        if (blocked || list is null)
        {
            return Math.Max(1, baseCount);
        }

        double bonus = 0;
        foreach (AffixStatCalculator.SegmentItem item in AffixStatCalculator.MaterializeSegments(list, blessings, traitEffects))
        {
            bonus += SumRayCountBonus(item.Segment) * item.Mult * item.StackScale;
        }

        return Math.Max(1, baseCount + bonus);
    }

    /// <summary>解析所选技能文本中的基础射线条数（「基础发射 N 条射线」，默认 1）与是否声明不受射线条数加成影响。</summary>
    private static (double BaseCount, bool Blocked) ParseSkillRayCount(string? selectedSkillText)
    {
        double baseCount = 1;
        bool blocked = false;
        if (string.IsNullOrWhiteSpace(selectedSkillText))
        {
            return (baseCount, blocked);
        }

        foreach (string rawLine in selectedSkillText.Split('\n'))
        {
            string line = rawLine.Trim();
            Match bm = SkillBaseRayCountRegex.Match(line);
            if (bm.Success
                && double.TryParse(bm.Groups["n"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double n)
                && n > 0)
            {
                baseCount = n;
            }

            if (SkillNoRayCountBonusRegex.IsMatch(line))
            {
                blocked = true;
            }
        }

        return (baseCount, blocked);
    }

    /// <summary>词缀片段中的「+N 射线条数」合计（跳过含「每 / 转化 / 不受 / 影响 / 额外条数」的条件或机制文本）。</summary>
    private static double SumRayCountBonus(string segment)
    {
        if (!segment.Contains("射线条数", StringComparison.Ordinal)) return 0;
        if (segment.Contains("每", StringComparison.Ordinal)
            || segment.Contains("转化", StringComparison.Ordinal)
            || segment.Contains("不受", StringComparison.Ordinal)
            || segment.Contains("影响", StringComparison.Ordinal)
            || segment.Contains("额外条数", StringComparison.Ordinal))
        {
            return 0;
        }

        double total = 0;
        foreach (Match m in RayCountAffixRegex.Matches(segment))
        {
            if (!AffixStatCalculator.TryGetSignedValue(segment, m, out double v) || v == 0) continue;
            total += v;
        }

        return total;
    }

    public static IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> Calculate(
        BuildAffixList list,
        BlessingSnapshot? blessings = null,
        HeroTraitEffects? traitEffects = null,
        double blurAvoidDamagePercent = 0,
        string? selectedSkillText = null,
        bool isCoreSpellHit = false,
        bool isBombardSkill = false,
        Skill? selectedSkill = null,
        SkillInnateAffixResult? skillInnate = null,
        IReadOnlyList<EffectiveSupport>? effectiveSupports = null,
        IReadOnlyDictionary<CalcAffixStatRow, IReadOnlyList<StatAffixContribution>>? supportRowContributions = null,
        double selenaExtraGroundChargeStackCap = 0)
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
        var rayCount = new List<StatAffixContribution>();
        (double rayBaseCount, bool rayBonusBlocked) = ParseSkillRayCount(selectedSkillText);
        var comboFinisherAmp = CollectComboFinisherAmpContributions(
            list, blessings, traitEffects, selectedSkillText, selectedSkill, effectiveSupports);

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

            // 射线条数：「+N 射线条数」（如锡杖至臻后缀）；技能声明射线条数不受加成影响时不收集（按基础条数封顶）。
            if (!rayBonusBlocked && item.Segment.Contains("射线条数", StringComparison.Ordinal))
            {
                double rayBonus = SumRayCountBonus(item.Segment);
                if (Math.Abs(rayBonus) > 1e-9)
                {
                    rayCount.Add(AffixStatCalculator.CreateContribution(
                        item, StatAffixContributionKind.Flat, rayBonus));
                }
            }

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
        // 技能自带「该技能 +N% 斩击几率」「该技能的地面蓄能层数上限为 N」（2027-01-01）：
        // 仅当前所选主动技能描述中的无条件整行计入斩击几率 / 覆盖地面蓄能层数基础值。
        double? skillGroundChargeStackCap = null;
        if (!string.IsNullOrWhiteSpace(selectedSkillText))
        {
            foreach (string rawLine in selectedSkillText.Split('\n'))
            {
                string line = rawLine.Trim();
                Match sm = SkillInnateSlashChanceRegex.Match(line);
                if (sm.Success)
                {
                    if (!double.TryParse(sm.Groups["n"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double sv) || sv == 0) continue;
                    slash.Add(new StatAffixContribution(
                        "技能", selectedSkill?.Name ?? "主动技能", "技能自带", "技能描述", "主动技能",
                        "斩击几率", line, StatAffixContributionKind.Percent,
                        sm.Groups["sign"].Value == "-" ? -sv : sv, 1, "技能自带"));
                    continue;
                }

                Match gm = SkillGroundChargeStackCapRegex.Match(line);
                if (gm.Success && int.TryParse(gm.Groups["n"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int gcCap) && gcCap >= 0)
                {
                    skillGroundChargeStackCap = gcCap;
                }
            }
        }

        // 英雄特性提供的「+N 引导层数上限」（2027-01-01 第四批补充）：计入「引导层数上限」行的额外增量与来源明细。
        if (traitEffects is not null)
        {
            guideUpper.AddRange(traitEffects.GuideLayerUpperExtra);
        }

        // 技能自带词缀（2027-01-01 第六批）：「每影响一个敌人，+N% 破击蓄能回复速度 / +N% 标记效果」
        // 由 SkillInnateAffixResolver 按配置项「战吼影响敌人数量」（默认 5）折算后注入对应行。
        if (skillInnate is { HasAnyEffect: true } innate)
        {
            breakCharge.AddRange(innate.ContributionsOf(SkillInnateEffect.BreakChargeRecovery));
            markEffect.AddRange(innate.ContributionsOf(SkillInnateEffect.MarkEffect));
        }

        if (blurAvoidDamagePercent > 0)
        {
            avoidDamage.Add(new StatAffixContribution(
                "配置项", "角色状态 · 迷踪", "状态", "迷踪", $"{GameConstants.BlurMaxPoints} 点", "迷踪",
                $"每点迷踪 +{GameConstants.BlurAvoidDamagePerPointPercent:0.##}% 几率避免伤害 × {GameConstants.BlurMaxPoints} 点 = +{blurAvoidDamagePercent:0.##}%（受迷踪效果放大）",
                StatAffixContributionKind.Percent, blurAvoidDamagePercent, 1, "迷踪"));
        }

        // 普通辅助技能提供的专项行贡献（如弹射 / 分裂 / 破击蓄能 / 引导层数 / 地面蓄能 / 充能点数等）
        // 按行并入各专项列表，沿用同一套行结算公式与明细格式。
        if (supportRowContributions is { Count: > 0 })
        {
            foreach ((CalcAffixStatRow row, IReadOnlyList<StatAffixContribution> contribs) in supportRowContributions)
            {
                List<StatAffixContribution>? target = row switch
                {
                    CalcAffixStatRow.KnockbackDistance => knockback,
                    CalcAffixStatRow.BreakChargeRecoverySpeed => breakCharge,
                    CalcAffixStatRow.SlashChance => slash,
                    CalcAffixStatRow.CurseEffect => curse,
                    CalcAffixStatRow.ElixirChargeProgressPerSecond => elixir,
                    CalcAffixStatRow.ManaDamagePriority => manaPriority,
                    CalcAffixStatRow.DominancePerSecond => dominance,
                    CalcAffixStatRow.EnhancedSkillChance => enhanced,
                    CalcAffixStatRow.UltimateSkillCooldownRecoverySpeed => ultimateCd,
                    CalcAffixStatRow.UltimateSkillDamage or CalcAffixStatRow.UltimateSkillAilmentDamage => ultimateDamage,
                    CalcAffixStatRow.DeflectionCap => deflectionCap,
                    CalcAffixStatRow.FortitudeCap => fortitudeCap,
                    CalcAffixStatRow.DamageBuffer => damageBuffer,
                    CalcAffixStatRow.AvoidDamageChance => avoidDamage,
                    CalcAffixStatRow.CritDamageReduction => critDamageReduction,
                    CalcAffixStatRow.MarkEffect => markEffect,
                    CalcAffixStatRow.ElixirSkillEffect => elixirEffect,
                    CalcAffixStatRow.ProjectileSplitCount => projectileSplit,
                    CalcAffixStatRow.CoreSpellExtraCastChance => coreSpellExtraCast,
                    CalcAffixStatRow.GuideLayerUpper => guideUpper,
                    CalcAffixStatRow.GuideLayerLower => guideLower,
                    CalcAffixStatRow.DamageTransferToSummon => damageTransfer,
                    CalcAffixStatRow.ChargePointCap => chargePointCap,
                    CalcAffixStatRow.GroundChargeStackCap => groundChargeStackCap,
                    CalcAffixStatRow.RayCount => rayCount,
                    _ => null,
                };
                target?.AddRange(contribs);
            }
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
            [CalcAffixStatRow.ComboPoint] = BuildComboPointRow(CollectComboPointContributions(list, effectiveSupports)),
            [CalcAffixStatRow.ComboFinisherAmp] = BuildComboFinisherAmpRow(comboFinisherAmp),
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
            [CalcAffixStatRow.GroundChargeStackCap] = BuildGroundChargeStackCapRow(
                selenaExtraGroundChargeStackCap > 0
                    ? new List<StatAffixContribution>(groundChargeStackCap)
                    {
                        new("角色", $"英雄特性 · 赛琳娜 · 与深海共舞", "与深海共舞", "绝音断骨 / 层染的裙裾", "Lv.5", "地面蓄能层数上限",
                            $"+{selenaExtraGroundChargeStackCap.ToString("0.##", CultureInfo.InvariantCulture)} 地面蓄能层数上限（绝音断骨 +1 与层染的裙裾法术迸发上限转移）",
                            StatAffixContributionKind.Flat, selenaExtraGroundChargeStackCap, 1, "与深海共舞")
                    }
                    : groundChargeStackCap,
                skillGroundChargeStackCap),
            [CalcAffixStatRow.RayCount] = BuildRayCountRow(rayBaseCount, rayBonusBlocked, rayCount),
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
            upper ? "词缀 / 特性增量" : "词缀增量", upper ? $"「+N {name}」合计（含英雄特性）" : $"「+N {name}」合计", Signed(bonus),
            "额外乘区", "不产生额外乘区", "×1",
            name, "引导层数上限 / 下限",
            upper
                ? "公式：引导层数上限 = 技能描述「引导层数最多 N 层」（无明确数字但有引导说明按 5 层）+ Σ「+N 引导层数上限」（词缀与英雄特性）；技能无引导说明时不生效。技能自带「每 +1 额外引导层数上限，该技能额外 N% 伤害」按本行额外增量（不含基础层数）折算，多层同源加算不叠乘。"
                : "公式：引导层数下限 = 基础 0 + Σ「+N 引导层数下限」；技能无引导说明时不生效。",
            $"当前词缀列表中暂无「{name}」词缀。", contributions);
    }

    /// <summary>
    /// 第七批（2027-01-01）：「+N 点连携起手技获得的连携点」来源收集（装备 / 天赋 / 专属词缀，以及已配置辅助技能文本）。
    /// 每条贡献值按「两次起手技合计」计 = 2 × N（连携起手1 + 连携起手2 各获得 N 点）；行总值 = 2 + 贡献合计。
    /// </summary>
    public static List<StatAffixContribution> CollectComboPointContributions(
        BuildAffixList list, IReadOnlyList<EffectiveSupport>? effectiveSupports = null)
    {
        var result = new List<StatAffixContribution>();
        if (list is not null)
        {
            foreach (AffixStatCalculator.SegmentItem item in AffixStatCalculator.MaterializeSegments(list))
            {
                if (!item.Segment.Contains("连携起手技获得的连携点", StringComparison.Ordinal)) continue;
                foreach (Match m in ComboPointGainRegex.Matches(item.Segment))
                {
                    if (!double.TryParse(m.Groups["n"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double n) || n == 0) continue;
                    double signed = m.Groups["sign"].Success && m.Groups["sign"].Value == "-" ? -Math.Abs(n) : Math.Abs(n);
                    double scaled = signed * item.Mult * item.StackScale;
                    if (Math.Abs(scaled) < 1e-9) continue;
                    StatAffixContribution created = AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Flat, scaled * 2);
                    result.Add(created with
                    {
                        AffixName = "连携点",
                        Text = $"{m.Value.Trim()}（起手1 + 起手2 共 {Signed(scaled * 2)} 点）",
                        CustomLabel = "连携点",
                    });
                }
            }
        }

        if (effectiveSupports is { Count: > 0 })
        {
            foreach (EffectiveSupport entry in effectiveSupports)
            {
                int level = Math.Max(1, entry.Level);
                string text = entry.Support.TextAt(level) ?? string.Empty;
                foreach (string raw in text.Split('\n'))
                {
                    string line = raw.Trim();
                    if (!line.Contains("连携起手技获得的连携点", StringComparison.Ordinal)) continue;
                    Match m = ComboPointGainRegex.Match(line);
                    if (!m.Success || !double.TryParse(m.Groups["n"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double n) || n == 0) continue;
                    double signed = m.Groups["sign"].Success && m.Groups["sign"].Value == "-" ? -Math.Abs(n) : Math.Abs(n);
                    double value = signed * entry.EffectiveCoverage * 2;
                    if (Math.Abs(value) < 1e-9) continue;
                    result.Add(new StatAffixContribution(
                        SourceTab: "技能",
                        ItemTitle: entry.DisplayTitle,
                        SourceBadge: entry.IsGranted ? "词缀授予" : "辅助",
                        SlotLabel: "辅助效果",
                        TierBadge: entry.LevelBadge,
                        AffixName: "连携点",
                        Text: $"{line}（起手1 + 起手2 共 {Signed(value)} 点）",
                        Kind: StatAffixContributionKind.Flat,
                        Value: value,
                        Multiplier: 1,
                        CustomLabel: "连携点"));
                }
            }
        }

        return result;
    }

    /// <summary>计算页「连携点」行总值 = 2（两次起手各基础 1 点）+ Σ 连携点来源贡献（辅助与词缀）。</summary>
    public static double CalculateComboPointTotal(BuildAffixList list, IReadOnlyList<EffectiveSupport>? effectiveSupports = null)
        => Math.Max(0, 2 + CollectComboPointContributions(list, effectiveSupports).Sum(c => c.TotalValue));

    /// <summary>计算页「斩击几率」行总值（词缀 + 所选技能自带「该技能 +N% 斩击几率」），供雷霆斩「每 +1% 斩击几率…」按行折算。</summary>
    public static double CalculateSlashChanceTotal(BuildAffixList list, string? selectedSkillText)
    {
        double total = 0;
        var slashNational = new List<StatAffixContribution>();
        foreach (AffixStatCalculator.SegmentItem item in AffixStatCalculator.MaterializeSegments(list))
        {
            CollectSumPercent(item, SlashChanceRegex, slashNational, "斩击几率");
        }

        total += slashNational.Sum(c => c.TotalValue);
        if (!string.IsNullOrWhiteSpace(selectedSkillText))
        {
            foreach (string raw in selectedSkillText.Split('\n'))
            {
                Match sm = SkillInnateSlashChanceRegex.Match(raw.Trim());
                if (!sm.Success) continue;
                if (!double.TryParse(sm.Groups["n"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double sv) || sv == 0) continue;
                total += sm.Groups["sign"].Value == "-" ? -sv : sv;
            }
        }

        return Math.Max(0, total);
    }

    private static StatAffixResult BuildComboPointRow(IReadOnlyList<StatAffixContribution> contributions)
    {
        double bonus = contributions.Sum(c => c.TotalValue);
        double total = Math.Max(0, 2 + bonus);
        return new StatAffixResult(
            CalcAffixStatRow.ComboPoint, "连携点", Num(total), total, bonus, 0, 1,
            "基础连携点", "2", "连携起手1 + 连携起手2 各基础 1 点 = 2 点",
            "词缀 / 辅助增量", "两次起手各 +N 点（合计 2 × Σ「+N 点连携起手技获得的连携点」）", Signed(bonus),
            "额外乘区", "不产生额外乘区", "×1",
            "连携点", "两次连携起手技获得、供连携终结技消耗的连携点",
            "公式：连携点 = 2（连携起手1 + 连携起手2 各基础 1 点）+ 2 × Σ「+N 点连携起手技获得的连携点」（装备 / 天赋 / 专属词缀 / 辅助「调息」，天赋按投入点数放大、辅助按等级与轮换覆盖率折算）；用于「若最近释放的连携终结技至少消耗了 N 点连携点」条件判定（连携点 ≥ N 时生效）。",
            "当前词缀 / 辅助中没有「+N 点连携起手技获得的连携点」。", contributions);
    }

    /// <summary>
    /// 2027-01-01 连携菜单：「连携终结技增幅」来源收集（装备 / 天赋词缀 + 辅助「被辅助技能 +N% 连携终结技增幅」+ 技能自带「该技能 +N% 连携终结技增幅」）。
    /// 各来源百分比直接相加；<paramref name="selectedSkillText"/> 传 null 时不含技能自带（供连携终结段解析单独拼技能自带，避免重复）。
    /// </summary>
    public static List<StatAffixContribution> CollectComboFinisherAmpContributions(
        BuildAffixList list, BlessingSnapshot? blessings = null, HeroTraitEffects? traitEffects = null,
        string? selectedSkillText = null, Skill? selectedSkill = null,
        IReadOnlyList<EffectiveSupport>? effectiveSupports = null)
    {
        var result = new List<StatAffixContribution>();
        if (list is not null)
        {
            foreach (AffixStatCalculator.SegmentItem item in AffixStatCalculator.MaterializeSegments(list, blessings, traitEffects))
            {
                string segment = item.Segment;
                if (!segment.Contains("连携终结技增幅", StringComparison.Ordinal)) continue;
                if (segment.Contains("该技能", StringComparison.Ordinal) || segment.Contains("被辅助技能", StringComparison.Ordinal)) continue;
                if (ComboFinisherAmpExcludedKeywords.Any(k => segment.Contains(k, StringComparison.Ordinal))) continue;
                foreach (Match m in ComboFinisherAmpAffixRegex.Matches(segment))
                {
                    string raw = m.Groups["hi"].Success ? m.Groups["hi"].Value : m.Groups["num"].Value;
                    if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || value == 0) continue;
                    if (m.Groups["outer"].Value == "-") value = -Math.Abs(value);
                    double scaled = value * item.StackScale;
                    if (Math.Abs(scaled) < 1e-9) continue;
                    result.Add(AffixStatCalculator.CreateContribution(item, StatAffixContributionKind.Percent, value) with
                    {
                        AffixName = "连携终结技增幅",
                        Text = m.Value.Trim(),
                        CustomLabel = "连携终结技增幅",
                    });
                }
            }
        }

        if (effectiveSupports is { Count: > 0 })
        {
            foreach (EffectiveSupport entry in effectiveSupports)
            {
                int level = Math.Max(1, entry.Level);
                string text = entry.Support.TextAt(level) ?? string.Empty;
                foreach (string raw in text.Split('\n'))
                {
                    string line = raw.Trim();
                    if (!line.Contains("连携终结技增幅", StringComparison.Ordinal)
                        || !line.Contains("被辅助技能", StringComparison.Ordinal)) continue;
                    Match m = ComboFinisherAmpSupportRegex.Match(line);
                    if (!m.Success) continue;
                    string rawNum = m.Groups["hi"].Success ? m.Groups["hi"].Value : m.Groups["num"].Value;
                    if (!double.TryParse(rawNum, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || value == 0) continue;
                    if (m.Groups["outer"].Value == "-") value = -Math.Abs(value);
                    double scaled = value * entry.EffectiveCoverage;
                    if (Math.Abs(scaled) < 1e-9) continue;
                    result.Add(new StatAffixContribution(
                        SourceTab: "技能",
                        ItemTitle: entry.DisplayTitle,
                        SourceBadge: entry.IsGranted ? "词缀授予" : "辅助",
                        SlotLabel: "辅助效果",
                        TierBadge: entry.LevelBadge,
                        AffixName: "连携终结技增幅",
                        Text: line,
                        Kind: StatAffixContributionKind.Percent,
                        Value: scaled,
                        Multiplier: 1,
                        CustomLabel: "连携终结技增幅"));
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(selectedSkillText))
        {
            foreach (string raw in selectedSkillText.Split('\n'))
            {
                string line = raw.Trim();
                if (!line.Contains("该技能", StringComparison.Ordinal)
                    || !line.Contains("连携终结技增幅", StringComparison.Ordinal)) continue;
                Match m = ComboFinisherAmpInnateRegex.Match(line);
                if (!m.Success) continue;
                string rawNum = m.Groups["hi"].Success ? m.Groups["hi"].Value : m.Groups["num"].Value;
                if (!double.TryParse(rawNum, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || value == 0) continue;
                if (m.Groups["outer"].Value == "-") value = -Math.Abs(value);
                result.Add(new StatAffixContribution(
                    SourceTab: "技能",
                    ItemTitle: selectedSkill?.Name ?? "主动技能",
                    SourceBadge: "技能自带",
                    SlotLabel: "技能描述",
                    TierBadge: "主动技能",
                    AffixName: "连携终结技增幅",
                    Text: line,
                    Kind: StatAffixContributionKind.Percent,
                    Value: value,
                    Multiplier: 1,
                    CustomLabel: "技能自带"));
            }
        }

        return result;
    }

    /// <summary>「连携终结技增幅」合计百分比（词缀 + 辅助 + 可选技能自带）。</summary>
    public static double CalculateComboFinisherAmpTotal(
        BuildAffixList list, BlessingSnapshot? blessings = null, HeroTraitEffects? traitEffects = null,
        string? selectedSkillText = null, Skill? selectedSkill = null,
        IReadOnlyList<EffectiveSupport>? effectiveSupports = null)
        => CollectComboFinisherAmpContributions(list, blessings, traitEffects, selectedSkillText, selectedSkill, effectiveSupports)
            .Sum(c => c.TotalValue);

    /// <summary>
    /// 「连携终结技增幅」行：释放连携终结技时终结技击中伤害额外增加，增加数值 = 消耗的连携点数量 × 连携终结技增幅；
    /// 即连携终结技伤害 = 基础伤害 ×（1 + 连携点数量 × 连携终结技增幅）。
    /// </summary>
    private static StatAffixResult BuildComboFinisherAmpRow(IReadOnlyList<StatAffixContribution> contributions)
    {
        double total = contributions.Sum(c => c.TotalValue);
        string text = Num(total) + "%";
        return new StatAffixResult(
            CalcAffixStatRow.ComboFinisherAmp, "连携终结技增幅", text, total, total, 0, 1,
            "基础效果", "0%", "基础连携终结技增幅为 0%",
            "词缀 / 辅助 / 技能自带合计",
            "Σ「+N% 连携终结技增幅」词缀（装备 / 天赋，区间取上限、天赋按投入点数放大）+ 辅助「被辅助技能 +N% 连携终结技增幅」（如调息，按等级与轮换覆盖率折算）+ 技能自带「该技能 +N% 连携终结技增幅」",
            Signed(total) + "%",
            "额外乘区", "不产生额外乘区", "×1",
            "连携终结技增幅", "释放连携终结技时，每消耗 1 点连携点使终结技击中伤害额外增加的百分比",
            "公式：连携终结技增幅 = Σ「+N% 连携终结技增幅」（词缀 + 辅助 + 技能自带）；释放连携终结技时，终结技的击中伤害额外增加，增加的数值等于消耗的连携点数量 × 连携终结技增幅，即连携终结技伤害 = 基础伤害 ×（1 + 连携点数量 × 连携终结技增幅 ÷ 100）。连携点取「连携」菜单「连携点」行（默认 2 点）；「每消耗 1 点连携点额外造成一次伤害 / 额外生成一个分身」的次数同样按连携点数量取小（不超过文本上限）。",
            "当前词缀 / 辅助 / 技能中没有「+N% 连携终结技增幅」。",
            contributions);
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

    /// <summary>
    /// 地面蓄能层数：基础层数（所选地面技能描述「该技能的地面蓄能层数上限为 N」，未指定时默认 1 层）
    /// + Σ「+N 地面蓄能层数上限」（区间取上限、天赋按投入点数放大）。
    /// </summary>
    private static StatAffixResult BuildGroundChargeStackCapRow(
        IReadOnlyList<StatAffixContribution> contributions, double? skillBaseStacks = null)
    {
        double baseStacks = skillBaseStacks ?? GameConstants.BaseGroundChargeStacks;
        double bonus = contributions.Sum(c => c.TotalValue);
        double total = Math.Max(0, baseStacks + bonus);
        string text = Num(total);
        string baseLabelText = skillBaseStacks.HasValue ? "技能基础层数" : "基础地面蓄能层数";
        string baseFormula = skillBaseStacks.HasValue
            ? "所选技能描述「该技能的地面蓄能层数上限为 N」"
            : "默认地面蓄能层数为 1 层";
        return new StatAffixResult(
            CalcAffixStatRow.GroundChargeStackCap, "地面蓄能层数", text, total, bonus, 0, 1,
            baseLabelText, Num(baseStacks), baseFormula,
            "词缀增量", "「+N 地面蓄能层数上限」合计", Signed(bonus),
            "额外乘区", "不产生额外乘区", "×1",
            "地面蓄能层数", $"最终层数 = 基础 {Num(baseStacks)} + Σ「+N 地面蓄能层数上限」",
            $"公式：地面蓄能层数 = 基础 {Num(baseStacks)}（{(skillBaseStacks.HasValue ? "技能描述「该技能的地面蓄能层数上限为 N」" : "默认 1 层")}）+ Σ「+N 地面蓄能层数上限」（区间取上限、天赋按投入点数放大）。",
            skillBaseStacks.HasValue
                ? "所选技能描述未指定额外地面蓄能层数上限，且词缀列表中暂无「+N 地面蓄能层数上限」词缀。"
                : "当前词缀列表中暂无「+N 地面蓄能层数上限」词缀（默认 1 层）。",
            contributions);
    }

    /// <summary>
    /// 射线条数（2027-01-01 第五批）：基础条数（所选技能描述「基础发射 N 条射线」，未声明默认 1 条）+ Σ「+N 射线条数」词缀；
    /// 技能声明「射线条数不受加成影响 / 射线不受任何加成影响」时词缀不生效（按基础条数封顶）。
    /// </summary>
    private static StatAffixResult BuildRayCountRow(
        double baseCount, bool blocked, IReadOnlyList<StatAffixContribution> contributions)
    {
        double bonus = blocked ? 0 : contributions.Sum(c => c.TotalValue);
        double total = Math.Max(1, baseCount + bonus);
        string text = Num(total);
        string baseFormula = blocked
            ? $"所选技能声明射线不受射线条数加成影响，按基础 {Num(baseCount)} 条封顶"
            : "默认 1 条射线；所选技能描述「基础发射 N 条射线」时取 N";
        return new StatAffixResult(
            CalcAffixStatRow.RayCount, "射线条数", text, total, bonus, 0, 1,
            "基础射线条数", Num(baseCount), baseFormula,
            "词缀增量", blocked ? "技能声明不受射线条数加成影响，词缀不生效" : "「+N 射线条数」合计", Signed(bonus),
            "额外乘区", "不产生额外乘区", "×1",
            "射线条数", blocked ? "最终条数 = 基础条数（词缀不生效）" : "最终条数 = 基础条数 + Σ「+N 射线条数」",
            "公式：射线条数 = 基础条数（技能描述「基础发射 N 条射线」，未声明默认 1）+ Σ「+N 射线条数」（区间取上限、天赋按投入点数放大）；技能声明「射线条数不受加成影响 / 射线不受任何加成影响」时词缀不生效。技能自带「每 1 射线条数，该技能额外 +N% 伤害」按本行实际条数折算。",
            blocked ? "所选技能声明射线不受射线条数加成影响（基础条数封顶）。" : "当前词缀列表中暂无「+N 射线条数」词缀（默认 1 条）。",
            contributions);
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
