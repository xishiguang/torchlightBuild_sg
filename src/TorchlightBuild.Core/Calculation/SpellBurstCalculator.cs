using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;

namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 「法术迸发」机制（2026-12-30 用户口径）：
/// 迸发基础 0 层，仅由「法术迸发上限」词缀获得层数；实际每秒触发次数直接使用配置项「每秒迸发触发次数」（0.5 ~ 30）。
/// 迸发专有增伤乘区 = 1 + Σ「法术迸发释放的技能额外 N% 击中伤害」÷ 100。
/// 迸发增伤 = 每秒迸发触发次数 × 迸发层数 × 迸发专有增伤乘区，折算为额外增伤百分点（例：5 × 6 × (1 + 146%) = 73.8 → +7380% 额外增伤）。
/// 「法术迸发充能速度」合计仅用于计算页「击中 · 法术迸发充能速度」展示与明细，不参与伤害计算。
/// </summary>
public static class SpellBurstCalculator
{
    /// <summary>迸发增伤在明细弹窗中的同类分组标签。</summary>
    public const string CustomLabel = "迸发增伤";

    private const string NumAlternation =
        @"(?:\(\s*(?<lo>[+-]?\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>[+-]?\d+(?:\.\d+)?)\s*\)|(?<num>[+-]?\d+(?:\.\d+)?))";

    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    /// <summary>「法术迸发上限 +2」「[灯塔] 法术迸发上限 #」「+1 法术迸发上限」。</summary>
    private static readonly Regex CapRegex = new(
        @"法术迸发上限\s*(?:\+|＋)?\s*(?<num>\d+)|(?:\+|＋)\s*(?<num2>\d+)\s*法术迸发上限",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>「法术迸发释放的技能额外 +(102-115)% 击中伤害」「法术迸发释放的被辅助技能额外 +21% 击中伤害」。</summary>
    private static readonly Regex BurstExtraDamageRegex = new(
        @"法术迸发释放的(?:被辅助技能|技能)?额外\s*(?:\+|＋)?\s*" + NumAlternation + @"\s*%\s*(?:击中)?伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>「额外 -5% 法术迸发击中伤害」（追忆复苏写法）。</summary>
    private static readonly Regex BurstHitDamageRegex = new(
        @"额外\s*(?:\+|＋)?\s*" + NumAlternation + @"\s*%\s*法术迸发击中伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>「+(100-130)% 法术迸发充能速度」「额外 +30% 法术迸发充能速度」「#% 法术迸发充能速度」。</summary>
    private static readonly Regex ChargeSpeedRegex = new(
        @"(?:\+|＋)?\s*" + NumAlternation + @"\s*%\s*法术迸发充能速度(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>
    /// 「每 +(30-40)% 法术迸发充能速度，法术迸发释放的技能额外 +(25-30)% 击中伤害，最多 +180%」（2027-01-01 凝河）：
    /// 按法术迸发充能速度合计每满 N% 获得一层额外击中伤害，封顶「最多」。
    /// </summary>
    private static readonly Regex ChargeToHitDamageRegex = new(
        @"每\s*\+?\s*(?:\(\s*(?<stepLo>\d+(?:\.\d+)?)\s*[-~–—]\s*(?<stepHi>\d+(?:\.\d+)?)\s*\)|(?<stepNum>\d+(?:\.\d+)?))\s*%\s*法术迸发充能速度\s*[，,]\s*"
        + @"法术迸发释放的(?:被辅助技能|技能)?额外\s*\+?\s*(?:\(\s*(?<perLo>\d+(?:\.\d+)?)\s*[-~–—]\s*(?<perHi>\d+(?:\.\d+)?)\s*\)|(?<perNum>\d+(?:\.\d+)?))\s*%\s*(?:击中)?伤害\s*[，,]\s*"
        + @"最多\s*\+?\s*(?:\(\s*(?<capLo>\d+(?:\.\d+)?)\s*[-~–—]\s*(?<capHi>\d+(?:\.\d+)?)\s*\)|(?<capNum>\d+(?:\.\d+)?))\s*%",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>非自身迸发归属（召唤物 / 哨卫 / 地面蓄能等）不计入角色迸发。</summary>
    private static readonly string[] ExcludedAttributionKeywords =
        { "召唤物", "魔灵", "智械", "幻影", "哨卫", "宠物", "地面蓄能" };

    /// <summary>条件 / 触发 / 减半机制不做静态无条件累计。</summary>
    private static readonly string[] ConditionalMarkers =
        { "时，", "时,", "每受到", "最近每", "下 1 次", "下一次", "不低于", "不高于", "减半", "激活以下效果", "持续 ", "每 +", "每＋", "每(" };

    /// <summary>一轮迸发解析结果（全部为纯数值与只读贡献，可跨线程传递）。</summary>
    public sealed record SpellBurstResult(
        int CapStacks,
        double ChargeSpeedPercent,
        double ExtraDamagePercent,
        double ExtraFactor,
        double TriggersPerSecond,
        double GainPercent,
        IReadOnlyList<StatAffixContribution> CapContributions,
        IReadOnlyList<StatAffixContribution> ExtraDamageContributions,
        IReadOnlyList<StatAffixContribution> ChargeSpeedContributions);

    /// <summary>
    /// 从词缀列表解析迸发层数、充能速度合计与专有增伤合计，并按配置项每秒触发次数折算额外增伤百分点。
    /// <paramref name="triggersPerSecond"/> 为 0 时（旧调用未传配置）仍解析层数与充能速度，但不产生增伤贡献。
    /// </summary>
    public static SpellBurstResult Resolve(
        BuildAffixList list,
        double triggersPerSecond = 0,
        BlessingSnapshot? blessings = null,
        HeroTraitEffects? traitEffects = null)
    {
        ArgumentNullException.ThrowIfNull(list);
        return Resolve(AffixStatCalculator.MaterializeSegments(list, blessings, traitEffects), triggersPerSecond);
    }

    /// <summary>复用已物化分段的内部入口，避免同一轮计算重复拆分词缀文本。</summary>
    internal static SpellBurstResult Resolve(
        AffixStatCalculator.SegmentItem[] segments, double triggersPerSecond = 0)
    {
        var capContribs = new List<StatAffixContribution>();
        var extraContribs = new List<StatAffixContribution>();
        var chargeContribs = new List<StatAffixContribution>();
        var chargeConversions = new List<(double Step, double PerStep, double Cap, AffixStatCalculator.SegmentItem Item)>();

        foreach (AffixStatCalculator.SegmentItem item in segments)
        {
            if (item.Segment.Contains("法术迸发充能速度", StringComparison.Ordinal))
            {
                foreach (Match cm in ChargeToHitDamageRegex.Matches(item.Segment))
                {
                    double step = ReadValueOrUpper(cm, "stepLo", "stepHi", "stepNum");
                    double perStep = ReadValueOrUpper(cm, "perLo", "perHi", "perNum");
                    double cap = ReadValueOrUpper(cm, "capLo", "capHi", "capNum");
                    if (step > 0 && perStep > 0 && cap > 0)
                    {
                        chargeConversions.Add((step, perStep, cap, item));
                    }
                }
            }
        }

        foreach (AffixStatCalculator.SegmentItem item in segments)
        {
            if (ChargeToHitDamageRegex.IsMatch(item.Segment))
            {
                // 「每 N% 法术迸发充能速度 → 额外 M% 击中伤害」整行由下方换算处理，不在此处按充能速度 / 迸发额外伤害逐项累加。
                continue;
            }

            foreach (string part in item.Segment.Split('/'))
            {
                string text = part.Trim();
                if (text.Length == 0 || IsExcluded(text))
                {
                    continue;
                }

                foreach (Match m in CapRegex.Matches(text))
                {
                    string numText = m.Groups["num"].Success ? m.Groups["num"].Value : m.Groups["num2"].Value;
                    if (double.TryParse(numText, NumberStyles.Integer, CultureInfo.InvariantCulture, out double n) && n > 0)
                    {
                        capContribs.Add(Create(item, StatAffixContributionKind.Flat, n));
                    }
                }

                foreach (Match m in BurstExtraDamageRegex.Matches(text))
                {
                    if (TryReadUpperBound(m, out double value))
                    {
                        extraContribs.Add(Create(item, StatAffixContributionKind.Extra, value));
                    }
                }

                foreach (Match m in BurstHitDamageRegex.Matches(text))
                {
                    if (TryReadUpperBound(m, out double value))
                    {
                        extraContribs.Add(Create(item, StatAffixContributionKind.Extra, value));
                    }
                }

                foreach (Match m in ChargeSpeedRegex.Matches(text))
                {
                    if (TryReadUpperBound(m, out double value) && Math.Abs(value) > 1e-9)
                    {
                        chargeContribs.Add(Create(item, StatAffixContributionKind.Percent, value));
                    }
                }
            }
        }

        int capStacks = Math.Max(0, (int)Math.Round(capContribs.Sum(c => c.TotalValue)));
        double chargeSpeed = chargeContribs.Sum(c => c.TotalValue);

        // 「每 N% 法术迸发充能速度，法术迸发释放的技能额外 M% 击中伤害，最多 K%」（2027-01-01）：
        // 先汇总法术迸发充能速度，每满 N% 折算一层额外 M% 击中伤害，封顶 K%；并入迸发专有增伤乘区。
        foreach ((double step, double perStep, double cap, AffixStatCalculator.SegmentItem item) in chargeConversions)
        {
            int layers = (int)Math.Floor(chargeSpeed / step + 1e-9);
            if (layers <= 0) continue;
            double bonus = Math.Min(layers * perStep, cap);
            if (bonus <= 0) continue;
            extraContribs.Add(Create(item, StatAffixContributionKind.Extra, bonus));
        }

        double extraPercent = extraContribs.Sum(c => c.TotalValue);
        double extraFactor = Math.Max(0, 1.0 + extraPercent / 100.0);
        double triggers = double.IsFinite(triggersPerSecond) ? Math.Max(0, triggersPerSecond) : 0;
        double gainPercent = capStacks > 0 ? triggers * capStacks * extraFactor * 100.0 : 0;

        return new SpellBurstResult(
            capStacks, chargeSpeed, extraPercent, extraFactor, triggers, gainPercent,
            capContribs, extraContribs, chargeContribs);
    }

    /// <summary>把迸发理论收益构造为单条独立额外乘区贡献（供「额外伤害加成」「输出」与秒伤 5 元素乘区复用）。</summary>
    public static StatAffixContribution? BuildGainContribution(SpellBurstResult burst)
    {
        if (burst.CapStacks <= 0 || burst.GainPercent <= 0)
        {
            return null;
        }

        string text =
            $"每秒迸发触发 {Num(burst.TriggersPerSecond)} 次 × 法术迸发上限 {burst.CapStacks} 层 × "
            + $"迸发专有增伤乘区 ×{burst.ExtraFactor.ToString("0.####", CultureInfo.InvariantCulture)}"
            + $" = +{Num(burst.GainPercent)}% 额外增伤";
        return new StatAffixContribution(
            "汇总", "法术迸发", "迸发机制", "每秒迸发触发次数", "配置",
            "法术迸发增伤", text, StatAffixContributionKind.Extra, burst.GainPercent, 1, CustomLabel);
    }

    /// <summary>构造计算页「击中 · 法术迸发充能速度」行（仅展示合计与来源，不参与伤害计算）。</summary>
    public static StatAffixResult BuildChargeSpeedRow(SpellBurstResult burst)
    {
        var contributions = new List<StatAffixContribution>(burst.ChargeSpeedContributions);
        contributions.AddRange(burst.CapContributions);
        contributions.AddRange(burst.ExtraDamageContributions);

        double speed = burst.ChargeSpeedPercent;
        string hint =
            "公式：法术迸发充能速度合计 = Σ 所有「法术迸发充能速度」词缀百分点（区间取上限并乘天赋点数 / 祝福层数缩放）；"
            + "本行仅展示合计，不参与伤害计算，实际迸发频率直接使用配置项「每秒迸发触发次数」。"
            + $" 当前法术迸发上限 {burst.CapStacks} 层（基础 0，仅由「法术迸发上限」词缀获得）、"
            + $"专有增伤合计 {Signed(burst.ExtraDamagePercent)}%（乘区 ×{burst.ExtraFactor.ToString("0.####", CultureInfo.InvariantCulture)}）、"
            + $"配置触发 {Num(burst.TriggersPerSecond)} 次/秒 → 折算额外增伤 +{Num(burst.GainPercent)}%。";

        return new StatAffixResult(
            CalcAffixStatRow.SpellBurstChargeSpeed, "法术迸发充能速度", Signed(speed) + "%", speed, speed, 0, 1,
            "基础充能速度", "0%", "迸发基础 0 层，充能速度仅统计词缀合计（不折算实际触发频率）",
            "充能速度合计", "所有「法术迸发充能速度」词缀百分点相加（区间取上限，召唤物 / 哨卫与条件文本不计入）", Signed(speed) + "%",
            "额外乘区", "本行不按独立乘区叠乘", "×1",
            "法术迸发充能速度", "仅展示词缀合计，不参与伤害计算", hint,
            "当前词缀列表中暂无「法术迸发充能速度」词缀（合计 0%）。",
            contributions);
    }

    private static StatAffixContribution Create(
        AffixStatCalculator.SegmentItem item, StatAffixContributionKind kind, double value)
        => new(
            item.Group.SourceTab, item.Group.ItemTitle, item.Group.SourceBadge,
            item.Line.SlotLabel, item.Line.TierBadge, item.Line.Name, item.Line.Text,
            kind, value * item.StackScale, item.Mult);

    private static bool TryReadUpperBound(Match m, out double value)
    {
        string numText = m.Groups["hi"].Success ? m.Groups["hi"].Value : m.Groups["num"].Value;
        return double.TryParse(numText, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    private static double ReadValueOrUpper(Match m, string loGroup, string hiGroup, string numGroup)
    {
        string text = m.Groups[hiGroup].Success
            ? m.Groups[hiGroup].Value
            : m.Groups[numGroup].Success ? m.Groups[numGroup].Value : m.Groups[loGroup].Value;
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0;
    }

    /// <summary>迸发专有增伤条款统一由迸发机制折算，不再作为通用「额外伤害」重复计入。</summary>
    internal static bool IsExcludedFromGenericExtraDamage(string segment)
        => segment.Contains("法术迸发释放的", StringComparison.Ordinal)
           || segment.Contains("法术迸发击中伤害", StringComparison.Ordinal);

    private static bool IsExcluded(string text)
    {
        foreach (string keyword in ExcludedAttributionKeywords)
        {
            if (text.Contains(keyword, StringComparison.Ordinal))
            {
                return true;
            }
        }

        foreach (string marker in ConditionalMarkers)
        {
            if (text.Contains(marker, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static string Num(double value)
    {
        if (Math.Abs(value) < 1e-9) value = 0;
        return value.ToString("0.##", CultureInfo.InvariantCulture);
    }

    private static string Signed(double value)
        => (value > 1e-9 ? "+" : string.Empty) + Num(value);
}
