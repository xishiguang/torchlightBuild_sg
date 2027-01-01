using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;

namespace TorchlightBuild.Core.Calculation;

/// <summary>影响护盾的词缀加成类型。</summary>
public enum ShieldAffixKind
{
    /// <summary>固定基础值（如 <c>+180 最大护盾</c>、<c>+50 该装备护盾</c>）。</summary>
    Flat,

    /// <summary>百分比提高（如 <c>+8% 最大护盾</c>、<c>+100% 该装备护盾</c>）。</summary>
    Percent,

    /// <summary>额外百分比提高（如 <c>额外 +20% 最大护盾</c>），独立乘区相乘，不进全局百分比合计。</summary>
    Extra,
}

/// <summary>
/// 一条影响了护盾的词缀来源明细（供「计算」页点击护盾查看）。
/// </summary>
public sealed record ShieldAffixContribution(
    string SourceTab,
    string ItemTitle,
    string SourceBadge,
    string SlotLabel,
    string TierBadge,
    string AffixName,
    string Text,
    ShieldAffixKind Kind,
    double Value,
    int Multiplier,
    string? CustomLabel = null,
    bool IsLocal = false)
{
    /// <summary>乘入点数倍数后的实际贡献值（普通词缀 <see cref="Multiplier"/> 为 1）。</summary>
    public double TotalValue => Value * Multiplier;

    public bool IsPercent => Kind is ShieldAffixKind.Percent or ShieldAffixKind.Extra;

    public string KindLabel => CustomLabel ?? (Kind switch
    {
        ShieldAffixKind.Extra => "额外",
        ShieldAffixKind.Percent => "百分比",
        _ => "基础值",
    });
}

/// <summary>护盾计算结果：基础值合计（基础护盾 0 + 全局固定护盾 + 各装备自身护盾合计）×（1 + 全局普通百分比合计/100）× 额外乘区。</summary>
public sealed record ShieldCalculationResult(
    int Level,
    double BaseShield,
    double FlatTotal,
    double PercentTotal,
    double MaxShield,
    IReadOnlyList<ShieldAffixContribution> Contributions,
    double EquipmentShieldTotal = 0,
    double ExtraFactor = 1.0)
{
    /// <summary>进入全局百分比乘区前的基础值合计（基础护盾 + 全局固定护盾 + 各装备自身护盾合计）。</summary>
    public double BaseSum => BaseShield + FlatTotal + EquipmentShieldTotal;

    /// <summary>额外合计净增益（百分点）=（额外乘区 − 1）× 100。</summary>
    public double ExtraGainPercent => (ExtraFactor - 1.0) * 100.0;

    /// <summary>四舍五入后的整数最大护盾（界面展示用）。</summary>
    public long RoundedMaxShield => (long)Math.Round(MaxShield, MidpointRounding.AwayFromZero);
}

/// <summary>
/// 护盾计算（计算页口径）：
/// <list type="bullet">
///   <item>玩家基础护盾 = 0（不随等级变化）。</item>
///   <item>从「计算」页词缀列表（<see cref="BuildAffixList"/>）的已选词条文本中解析护盾词缀：
///   全局「最大护盾」「最大生命和最大护盾」等固定值与百分比、「防御值%」（视为护盾/护甲/闪避的普通百分比提高；带「额外」时为额外乘区）；
///   天赋树节点（徽标形如 <c>3/3 点</c>）按已投入点数放大；「角色 · 英雄特性」分组由特性专属解析器处理（跳过通用解析）。</item>
///   <item><b>「该装备护盾」按装备分组局部结算</b>：同一装备分组内的「+N 该装备护盾」固定值相加为该装备基础值，
///   乘以该装备自身「+% 该装备护盾」百分比得到这件装备的护盾并累加进基础值合计；
///   「该装备护盾%」<b>只作用于当前装备的基础值，不进入全局百分比合计</b>。</item>
///   <item>带「额外」前缀的全局百分比（如 <c>额外 +20% 最大护盾</c>）归入独立额外乘区，不进全局普通百分比合计。</item>
///   <item>最终护盾 = 基础值合计（基础 0 + 全局固定护盾 + 各装备自身护盾合计）×（1 + 全局普通百分比合计 / 100）× 额外乘区（Π(1 + 额外%/100)）。</item>
///   <item>不计入：召唤物最大护盾、护盾充能速度 / 充能间隔、护盾返还 / 回复、以及条件描述（如「最大护盾高于…时」）等机制文本。</item>
/// </list>
/// </summary>
public static class ShieldCalculator
{
    /// <summary>玩家基础护盾恒为 0。</summary>
    public const double BaseShieldValue = 0;

    // 匹配「+180 最大护盾」「+50 该装备护盾」「+(10-16)% 最大护盾」「+8% 最大生命和最大护盾」「+20% 防御值」等。
    private static readonly Regex ShieldBonusPattern = new(
        @"(?:(?<outer>[+-])\s*)?(?:\(\s*(?<lo>[+-]?\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>[+-]?\d+(?:\.\d+)?)\s*\)|(?<num>[+-]?\d+(?:\.\d+)?))\s*(?<pct>%?)\s*(?<label>(?:最大生命(?:和|、最大魔力和|、))?最大护盾(?!值)|该装备护盾(?!值)|防御值(?![\u4e00-\u9fff]))",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    private static readonly Regex TalentPointsBadgePattern = new(
        @"^\s*(?<pts>\d+)\s*/\s*\d+\s*点",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    public static ShieldCalculationResult Calculate(BuildState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        BuildAffixList list = BuildAffixListBuilder.Build(state);
        BlessingSnapshot blessings = BlessingSnapshot.Capture(state);
        HeroTraitEffects traits = HeroTraitEffectBuilder.Build(HeroTraitSnapshot.Capture(state), list, blessings);
        double maxMana = ManaCalculator.Calculate(state.Level, list, state.Intelligence).MaxMana;
        double maxLife = LifeCalculator.Calculate(state.Level, list, traits, state.Strength).MaxLife;
        return Calculate(state.Level, list, traits, state.RecentManaConsumed, state.SealedMana, state.SealedLife, state.Intelligence, maxMana, maxLife);
    }

    private const string NumAlternation = @"(?:\(\s*(?<lo>\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>\d+(?:\.\d+)?)\s*\)|(?<num>\d+(?:\.\d+)?))";
    private static readonly Regex ManaPercentShieldRegex = new(
        @"附加\s*(?<pct>" + NumAlternation + @")\s*%\s*最大(?<source>魔力|生命)的护盾(?:[，,]\s*上限\s*(?<cap>" + NumAlternation + @"))?",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static readonly Regex ShieldPerIntelligencePattern = new(
        @"每\s*(?<step>\d+(?:\.\d+)?)\s*点智慧\s*[，,]?\s*\+?\s*(?<gain>\d+(?:\.\d+)?)\s*点?最大护盾",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    // 「[结界] 附加 13% 已封印魔力的护盾 / 附加 13% 已封印生命的护盾」（核心天赋「结界」与传奇装备同描述统一解析）。
    private static readonly Regex SealedManaToShieldPattern = new(
        @"附加\s*(?<pct>\d+(?:\.\d+)?)\s*%\s*已封印魔力的护盾",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static readonly Regex SealedLifeToShieldPattern = new(
        @"附加\s*(?<pct>\d+(?:\.\d+)?)\s*%\s*已封印生命的护盾",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    public static ShieldCalculationResult Calculate(
        int level, BuildAffixList affixList, HeroTraitEffects? traitEffects = null,
        double recentManaConsumed = 0, double sealedMana = 0, double sealedLife = 0, double intelligence = 0, double maxMana = 0,
        double maxLife = 0)
    {
        ArgumentNullException.ThrowIfNull(affixList);

        var contributions = new List<ShieldAffixContribution>();
        double equipmentShieldTotal = 0;
        IReadOnlyList<ScopedDefenseBonus> scopedBonuses = SlotDefenseAffixes.Collect(affixList, DefenseChannel.Shield);

        foreach (BuildAffixGroup group in affixList.Groups)
        {
            if (BuildAffixListBuilder.IsHeroTraitGroup(group))
            {
                continue;
            }

            double localFlat = 0;
            double localPercent = 0;
            double localExtraFactor = 1.0;

            foreach (BuildAffixLine line in group.Lines)
            {
                if (line.IsEmpty || !line.IncludeInCalculation || string.IsNullOrWhiteSpace(line.EffectiveCalculationText))
                {
                    continue;
                }

                int multiplier = PointsMultiplier(line.TierBadge);
                foreach (string rawSegment in line.EffectiveCalculationText.Split('\n'))
                {
                    string segment = rawSegment.Trim();
                    if (segment.Length == 0)
                    {
                        continue;
                    }

                    if (ShieldPerIntelligencePattern.IsMatch(segment)) continue;
                    foreach (Match match in ShieldBonusPattern.Matches(segment))
                    {
                        if (!IsBonusMatch(segment, match, out double value, out bool isPercent))
                        {
                            continue;
                        }

                        string label = match.Groups["label"].Value;
                        if (label == "防御值" && !isPercent)
                        {
                            continue;
                        }

                        bool isLocalEquipment = label == "该装备护盾";
                        // 「该装备护盾%」只在当前装备局部结算；「额外 +N% 防御值」按额外乘区计入（等价拆分为额外护甲 / 护盾 / 闪避）
                        bool isExtra = isPercent && !isLocalEquipment
                            && ExtraKeywordMatcher.IsExtra(segment, match);
                        if (isLocalEquipment)
                        {
                            if (isPercent)
                            {
                                localPercent += value * multiplier;
                            }
                            else
                            {
                                localFlat += value * multiplier;
                            }
                        }

                        contributions.Add(new ShieldAffixContribution(
                            SourceTab: group.SourceTab,
                            ItemTitle: group.ItemTitle,
                            SourceBadge: group.SourceBadge,
                            SlotLabel: line.SlotLabel,
                            TierBadge: line.TierBadge,
                            AffixName: line.Name,
                            Text: line.Text,
                            Kind: !isPercent ? ShieldAffixKind.Flat : isExtra ? ShieldAffixKind.Extra : ShieldAffixKind.Percent,
                            Value: value,
                            Multiplier: multiplier,
                            CustomLabel: isLocalEquipment ? (isPercent ? "该装备%" : "装备基础值") : null,
                            IsLocal: isLocalEquipment));
                    }
                }
            }

            // 「从盾牌 / 从所有防具获得的护盾值 / 防御值」等部位限定词缀：只作用于目标装备分组的局部护盾；
            // 普通局部百分比与「该装备护盾%」加算，额外形式进局部额外乘区（A3：同名多条乘算），均不进全局乘区。
            foreach (ScopedDefenseBonus bonus in scopedBonuses)
            {
                if (!ReferenceEquals(bonus.TargetGroup, group))
                {
                    continue;
                }

                contributions.Add(new ShieldAffixContribution(
                    bonus.SourceGroup.SourceTab,
                    bonus.SourceGroup.ItemTitle,
                    bonus.SourceGroup.SourceBadge,
                    bonus.SourceLine.SlotLabel,
                    bonus.SourceLine.TierBadge,
                    bonus.SourceLine.Name,
                    bonus.SourceLine.Text,
                    Kind: bonus.IsExtra ? ShieldAffixKind.Extra : ShieldAffixKind.Percent,
                    Value: bonus.Value,
                    Multiplier: bonus.Multiplier,
                    CustomLabel: bonus.CustomLabel,
                    IsLocal: true));
                if (bonus.IsExtra)
                {
                    localExtraFactor *= Math.Max(0.0, 1.0 + bonus.TotalValue / 100.0);
                }
                else
                {
                    localPercent += bonus.TotalValue;
                }
            }

            // 「该装备护盾」固定与局部百分比（含部位限定词缀）只对当前装备分组的基础值结算，不进入全局百分比合计
            double localEffective = localFlat * Math.Max(0.0, 1.0 + localPercent / 100.0) * localExtraFactor;
            if (!double.IsNaN(localEffective) && !double.IsInfinity(localEffective) && localEffective > 0)
            {
                equipmentShieldTotal += localEffective;
            }
        }

        // 「每 N 点智慧，+X 最大护盾」：按最终智慧向下取整折算固定护盾。
        if (intelligence > 0)
        {
            foreach (BuildAffixGroup group in affixList.Groups)
            {
                if (BuildAffixListBuilder.IsHeroTraitGroup(group)) continue;
                foreach (BuildAffixLine line in group.Lines)
                {
                    if (line.IsEmpty || !line.IncludeInCalculation || string.IsNullOrWhiteSpace(line.EffectiveCalculationText)) continue;
                    int multiplier = PointsMultiplier(line.TierBadge);
                    foreach (string raw in line.EffectiveCalculationText.Split('\n'))
                    {
                        foreach (Match m in ShieldPerIntelligencePattern.Matches(raw.Trim()))
                        {
                            if (!double.TryParse(m.Groups["step"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double step)
                                || !double.TryParse(m.Groups["gain"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double gain)
                                || step <= 0 || gain <= 0) continue;
                            double value = Math.Floor(intelligence / step) * gain;
                            if (value <= 0) continue;
                            contributions.Add(new ShieldAffixContribution(
                                group.SourceTab, group.ItemTitle, group.SourceBadge, line.SlotLabel, line.TierBadge,
                                line.Name, line.Text, ShieldAffixKind.Flat, value, multiplier));
                        }
                    }
                }
            }
        }

        // 「附加 X% 最大魔力 / 最大生命的护盾」：按对应资源池折算基础护盾，支持「上限 N」封顶。
        if (maxMana > 0 || maxLife > 0)
        {
            foreach (BuildAffixGroup group in affixList.Groups)
            {
                if (BuildAffixListBuilder.IsHeroTraitGroup(group)) continue;
                foreach (BuildAffixLine line in group.Lines)
                {
                    if (line.IsEmpty || !line.IncludeInCalculation || string.IsNullOrWhiteSpace(line.EffectiveCalculationText)) continue;
                    if (!line.EffectiveCalculationText.Contains("的护盾", StringComparison.Ordinal)) continue;
                    if (line.EffectiveCalculationText.Contains("召唤物", StringComparison.Ordinal)) continue;
                    int multiplier = PointsMultiplier(line.TierBadge);
                    foreach (string raw in line.EffectiveCalculationText.Split('\n'))
                    {
                        foreach (Match m in ManaPercentShieldRegex.Matches(raw.Trim()))
                        {
                            double pct = ParseRangeUpper(m.Groups["pct"].Value);
                            if (pct <= 0) continue;
                            bool isLife = m.Groups["source"].Value == "生命";
                            double pool = isLife ? maxLife : maxMana;
                            if (pool <= 0) continue;
                            double bonus = pool * pct * multiplier / 100.0;
                            if (m.Groups["cap"].Success)
                            {
                                double cap = ParseRangeUpper(m.Groups["cap"].Value);
                                if (cap > 0) bonus = Math.Min(bonus, cap);
                            }
                            if (bonus <= 0) continue;
                            contributions.Add(new ShieldAffixContribution(
                                group.SourceTab, group.ItemTitle, group.SourceBadge, line.SlotLabel, line.TierBadge,
                                line.Name, line.Text, ShieldAffixKind.Flat, bonus, 1,
                                isLife ? "最大生命护盾" : "最大魔力护盾"));
                        }
                    }
                }
            }
        }

        // 核心天赋「养精蓄锐」：最近每消耗 50 魔力，附加 1 点最大护盾。
        if (CoreTalentRules.HasCoreTalent(affixList, "养精蓄锐") && recentManaConsumed > 0)
        {
            double bonus = Math.Floor(recentManaConsumed / 50.0);
            if (bonus > 0)
            {
                contributions.Add(new ShieldAffixContribution(
                    "配置项", "核心天赋 · 养精蓄锐", "核心天赋", "最近消耗魔力", $"{Num(recentManaConsumed)} 点", "养精蓄锐",
                    $"最近每消耗 50 魔力，附加 1 点最大护盾（{Num(recentManaConsumed)} ÷ 50 = {Num(bonus)} 点）",
                    ShieldAffixKind.Flat, bonus, 1, "养精蓄锐"));
            }
        }

        // 「[结界] 附加 N% 已封印魔力的护盾 / 附加 N% 已封印生命的护盾」：从词缀文本统一解析（核心天赋「结界」与传奇装备同描述共用口径）。
        int sealedShieldParsed = 0;
        foreach (BuildAffixGroup group in affixList.Groups)
        {
            if (BuildAffixListBuilder.IsHeroTraitGroup(group)) continue;
            foreach (BuildAffixLine line in group.Lines)
            {
                if (line.IsEmpty || !line.IncludeInCalculation || string.IsNullOrWhiteSpace(line.EffectiveCalculationText)) continue;
                foreach (string raw in line.EffectiveCalculationText.Split('\n'))
                {
                    string segment = raw.Trim();
                    if (segment.Contains("已封印魔力的护盾", StringComparison.Ordinal) && sealedMana > 0)
                    {
                        foreach (Match m in SealedManaToShieldPattern.Matches(segment))
                        {
                            if (!double.TryParse(m.Groups["pct"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double pct) || pct <= 0) continue;
                            double bonus = sealedMana * pct / 100.0;
                            if (bonus <= 0) continue;
                            sealedShieldParsed++;
                            contributions.Add(new ShieldAffixContribution(
                                group.SourceTab, group.ItemTitle, group.SourceBadge, line.SlotLabel, line.TierBadge,
                                line.Name,
                                $"附加 {pct:0.##}% 已封印魔力的护盾（{Num(sealedMana)} × {pct:0.##}% = {Num(bonus)}）",
                                ShieldAffixKind.Flat, bonus, 1, "结界·已封印魔力"));
                        }
                    }

                    if (segment.Contains("已封印生命的护盾", StringComparison.Ordinal) && sealedLife > 0)
                    {
                        foreach (Match m in SealedLifeToShieldPattern.Matches(segment))
                        {
                            if (!double.TryParse(m.Groups["pct"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double pct) || pct <= 0) continue;
                            double bonus = sealedLife * pct / 100.0;
                            if (bonus <= 0) continue;
                            sealedShieldParsed++;
                            contributions.Add(new ShieldAffixContribution(
                                group.SourceTab, group.ItemTitle, group.SourceBadge, line.SlotLabel, line.TierBadge,
                                line.Name,
                                $"附加 {pct:0.##}% 已封印生命的护盾（{Num(sealedLife)} × {pct:0.##}% = {Num(bonus)}）",
                                ShieldAffixKind.Flat, bonus, 1, "结界·已封印生命"));
                        }
                    }
                }
            }
        }

        // 兜底：核心天赋「结界」已选但词缀列表未带出文本（旧口径固定 13% 已封印魔力 / 生命）。
        if (sealedShieldParsed == 0 && CoreTalentRules.HasCoreTalent(affixList, "结界"))
        {
            if (sealedMana > 0)
            {
                double bonus = sealedMana * 0.13;
                contributions.Add(new ShieldAffixContribution(
                    "配置项", "核心天赋 · 结界", "核心天赋", "已封印魔力", $"{Num(sealedMana)} 点", "结界",
                    $"附加 13% 已封印魔力的护盾（{Num(sealedMana)} × 13% = {Num(bonus)}）",
                    ShieldAffixKind.Flat, bonus, 1, "结界·已封印魔力"));
            }
            if (sealedLife > 0)
            {
                double bonus = sealedLife * 0.13;
                contributions.Add(new ShieldAffixContribution(
                    "配置项", "核心天赋 · 结界", "核心天赋", "已封印生命", $"{Num(sealedLife)} 点", "结界",
                    $"附加 13% 已封印生命的护盾（{Num(sealedLife)} × 13% = {Num(bonus)}）",
                    ShieldAffixKind.Flat, bonus, 1, "结界·已封印生命"));
            }
        }

        // 英雄特性提供的额外防御值（庇护预言）：等价拆分为额外护甲 / 额外护盾 / 额外闪避，此处计入护盾额外乘区
        if (traitEffects is not null)
        {
            foreach (StatAffixContribution c in traitEffects.DefenseValueExtra)
            {
                contributions.Add(new ShieldAffixContribution(
                    c.SourceTab, c.ItemTitle, c.SourceBadge, c.SlotLabel, c.TierBadge,
                    c.AffixName, c.Text, ShieldAffixKind.Extra, c.Value, c.Multiplier, c.CustomLabel));
            }
        }

        // 全局固定值只统计非局部（非「该装备」且非「从<部位>获得」）的固定词缀（装备固定值已在装备自身护盾中计入）
        double flatTotal = contributions
            .Where(c => c.Kind == ShieldAffixKind.Flat && !c.IsLocal)
            .Sum(c => c.TotalValue);
        double percentTotal = contributions
            .Where(c => c.Kind == ShieldAffixKind.Percent && !c.IsLocal)
            .Sum(c => c.TotalValue);
        double extraFactor = 1.0;
        foreach (ShieldAffixContribution extra in contributions.Where(c => c.Kind == ShieldAffixKind.Extra && !c.IsLocal))
        {
            extraFactor *= Math.Max(0.0, 1.0 + extra.TotalValue / 100.0);
        }

        double baseSum = BaseShieldValue + flatTotal + equipmentShieldTotal;
        double maxShield = baseSum * (1.0 + percentTotal / 100.0) * extraFactor;
        if (double.IsNaN(maxShield) || maxShield < 0)
        {
            maxShield = 0;
        }

        return new ShieldCalculationResult(level, BaseShieldValue, flatTotal, percentTotal, maxShield, contributions, equipmentShieldTotal, extraFactor);
    }

    private static double ParseRangeUpper(string token)
    {
        string s = token.Trim();
        if (s.StartsWith('(') && s.Contains('-'))
        {
            string inner = s.Trim('(', ')');
            string[] parts = inner.Split(new[] { '-', '~', '–', '—' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2) return ParseDouble(parts[1]);
        }
        return ParseDouble(s);
    }

    private static double ParseDouble(string text)
        => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0;

    private static string Num(double value)
        => (Math.Abs(value) < 1e-9 ? 0 : value).ToString("0.##", CultureInfo.InvariantCulture);

    private static int PointsMultiplier(string tierBadge)
    {
        if (string.IsNullOrEmpty(tierBadge))
        {
            return 1;
        }

        Match match = TalentPointsBadgePattern.Match(tierBadge);
        if (match.Success && int.TryParse(match.Groups["pts"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int points) && points > 0)
        {
            return points;
        }

        return 1;
    }

    private static bool IsBonusMatch(string segment, Match match, out double value, out bool isPercent)
    {
        value = 0;
        isPercent = match.Groups["pct"].Value == "%";

        string prefixBefore = segment[..match.Index].TrimEnd();
        if (prefixBefore.EndsWith("召唤物", StringComparison.Ordinal)
            || prefixBefore.EndsWith("召唤物的", StringComparison.Ordinal))
        {
            return false;
        }

        string numText = match.Groups["num"].Success ? match.Groups["num"].Value : match.Groups["hi"].Value;
        string loText = match.Groups["lo"].Success ? match.Groups["lo"].Value : numText;
        bool hasExplicitSign = numText.StartsWith('+') || numText.StartsWith('-')
            || loText.StartsWith('+') || loText.StartsWith('-')
            || match.Groups["outer"].Success;

        if (!hasExplicitSign)
        {
            string before = segment[..match.Index].TrimEnd();
            bool atLineStart = before.Length == 0;
            bool afterExtraKeyword = before.EndsWith("额外", StringComparison.Ordinal);
            if (!atLineStart && !afterExtraKeyword)
            {
                return false;
            }
        }

        string numberString = match.Groups["hi"].Success ? match.Groups["hi"].Value : numText;
        if (!double.TryParse(numberString, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            || double.IsNaN(value) || double.IsInfinity(value))
        {
            value = 0;
            return false;
        }

        if (match.Groups["outer"].Value == "-")
        {
            value = -Math.Abs(value);
        }

        return true;
    }
}
