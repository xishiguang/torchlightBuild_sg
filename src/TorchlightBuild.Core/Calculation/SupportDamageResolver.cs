using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 当前所选主技能挂载辅助技能的增伤与投射物数量快照（仅作用于当前主技能，不进入全局词缀列表，避免其他技能行辅助污染或被光环二次放大）。
/// </summary>
public sealed record SupportDamageResult(
    double[] ElementExtraFactors,
    IReadOnlyList<IReadOnlyList<StatAffixContribution>> ElementExtraContributions,
    double[] ElementNormalPercents,
    IReadOnlyList<IReadOnlyList<StatAffixContribution>> ElementNormalContributions,
    double ProjectileCountBonus,
    IReadOnlyList<StatAffixContribution> ProjectileCountContributions,
    IReadOnlyList<StatAffixContribution>? SpeedContributions = null,
    IReadOnlyList<StatAffixContribution>? DotContributions = null,
    double AggravationPerSecond = 0,
    double AggravationEffectExtraFactor = 1.0,
    IReadOnlyList<StatAffixContribution>? AggravationContributions = null,
    IReadOnlyDictionary<CalcAffixStatRow, IReadOnlyList<StatAffixContribution>>? RowContributions = null,
    double[]? AddedFlatDamage = null,
    IReadOnlyList<IReadOnlyList<StatAffixContribution>>? AddedFlatContributions = null,
    IReadOnlyList<SupportConversionEntry>? Conversions = null,
    IReadOnlyList<StatAffixContribution>? AilmentChanceContributions = null,
    IReadOnlyList<SupportMechanicNote>? MechanicNotes = null,
    IReadOnlyList<NobleMechanicEffect>? NobleMechanics = null)
{
    public static SupportDamageResult Empty { get; } = CreateEmpty();

    private static SupportDamageResult CreateEmpty()
        => new(
            new[] { 1.0, 1.0, 1.0, 1.0, 1.0 },
            new IReadOnlyList<StatAffixContribution>[5].Select(_ => (IReadOnlyList<StatAffixContribution>)Array.Empty<StatAffixContribution>()).ToArray(),
            new double[5],
            new IReadOnlyList<StatAffixContribution>[5].Select(_ => (IReadOnlyList<StatAffixContribution>)Array.Empty<StatAffixContribution>()).ToArray(),
            0,
            Array.Empty<StatAffixContribution>(),
            Array.Empty<StatAffixContribution>(),
            Array.Empty<StatAffixContribution>());
}

/// <summary>
/// 当前选中主技能挂载辅助技能的效果解析（辅助列表已在外层按辅助实际等级经 SkillLevelResolver 解析，TextAt 读取对应等级数值）：
/// <list type="bullet">
///   <item>「被辅助技能额外 +X% 伤害」（含 Lv.21+ 无加号写法「额外 30.5% 伤害」与带标签如「法术伤害 / 投射物伤害」）按辅助各自独立额外乘区叠乘，
///         并复用标签适用性判定只作用于当前主技能适用的元素。</item>
///   <item>辅助的非额外伤害提高计入对应元素普通增伤百分点。</item>
///   <item>「被辅助技能 +N 投射物数量」（如散射 +2）解析为投射物数量固定增量，交由投射物数量行统一做上限/固定值封顶。</item>
///   <item>条件分句：含「对被诅咒」需参数 hasCurseSource 为 true 才计入；含「近处」需参数 isNearEnemy 为 true。
///         形态说明（「以法术纠缠的形式释放」）、无法辅助列表、安装位置限制等说明行不折算为数值。</item>
/// </list>
/// </summary>
public static class SupportDamageResolver
{
    private const string NumAlternation =
        @"(?:\(\s*(?<lo>[+-]?\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>[+-]?\d+(?:\.\d+)?)\s*\)|(?<num>[+-]?\d+(?:\.\d+)?))";

    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    private static readonly Regex SupportDamagePercentRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%)\s*(?<label>[\u4e00-\u9fff]*伤害)(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex SupportProjectileCountRegex = new(
        @"(?:(?<outer>[+-])\s*)?(?<n>\d+)\s*投射物数量",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex SupportSpeedRegex = new(
        @"被辅助技能\s*(?<extra>额外\s*)?(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*%\s*(?<label>攻击和施法速度|攻击与施法速度|攻击速度|施法速度)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex SupportDotExtraRegex = new(
        @"被辅助技能[^\n]*?(?<extra>额外\s*)?(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*%\s*持续伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 催化剂辅助：「被辅助技能造成持续伤害时，对敌人施加 8 点加剧值，该效果冷却时间为 1 秒」→ 每秒施加 8 ÷ 1 = 8 点加剧值
    private static readonly Regex SupportAggravationPerSecondRegex = new(
        @"对敌人施加\s*(?<n>" + NumAlternation + @")\s*点加剧值[^\n]*?冷却时间为\s*(?<sec>\d+(?:\.\d+)?)\s*秒",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 催化剂辅助：「加剧对被辅助技能额外 +36% 效果」→ 额外加剧效果独立乘区
    private static readonly Regex SupportAggravationEffectRegex = new(
        @"加剧对被辅助技能\s*(?<extra>额外\s*)?(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*%\s*效果",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    public static SupportDamageResult Resolve(
        IReadOnlyList<(Skill Support, int Level)>? supports,
        Skill? selectedSkill,
        bool hasCurseSource,
        bool isNearEnemy,
        int activeTangleCount = 1,
        bool isTangleSkill = false,
        SupportEffectContext? context = null)
    {
        IReadOnlyList<EffectiveSupport>? effective = supports?
            .Select(s => new EffectiveSupport(s.Support, s.Level))
            .ToList();
        return Resolve(effective, selectedSkill, hasCurseSource, isNearEnemy, activeTangleCount, isTangleSkill, context);
    }

    /// <summary>
    /// 有效辅助重载（含词缀授予辅助与轮换覆盖率）：数值效果按 <see cref="EffectiveSupport.EffectiveCoverage"/> 折算期望值
    /// （额外乘区 = 1 + 数值 × 覆盖率 ÷ 100，普通增伤 / 投射物数量同样乘以覆盖率）。
    /// </summary>
    public static SupportDamageResult Resolve(
        IReadOnlyList<EffectiveSupport>? supports,
        Skill? selectedSkill,
        bool hasCurseSource,
        bool isNearEnemy,
        int activeTangleCount = 1,
        bool isTangleSkill = false,
        SupportEffectContext? context = null)
    {
        if (supports is null || supports.Count == 0 || selectedSkill is null)
        {
            return SupportDamageResult.Empty;
        }

        SupportEffectContext ctx = context ?? new SupportEffectContext();
        bool isAttack = OutputRowVisibility.IsAttackSkill(selectedSkill);
        var extraFactors = new[] { 1.0, 1.0, 1.0, 1.0, 1.0 };
        var extraContribs = new List<StatAffixContribution>[BasicFlatElements.Count];
        var normalPercents = new double[BasicFlatElements.Count];
        var normalContribs = new List<StatAffixContribution>[BasicFlatElements.Count];
        for (int e = 0; e < BasicFlatElements.Count; e++)
        {
            extraContribs[e] = new List<StatAffixContribution>();
            normalContribs[e] = new List<StatAffixContribution>();
        }

        double projectileCountBonus = 0;
        var projectileContribs = new List<StatAffixContribution>();
        var speedContribs = new List<StatAffixContribution>();
        var dotContribs = new List<StatAffixContribution>();
        var aggravationContribs = new List<StatAffixContribution>();
        double aggravationPerSecond = 0;
        double aggravationEffectExtraFactor = 1.0;
        var nobleMechanics = new List<NobleMechanicEffect>();
        var accumulator = new SupportEffectAccumulator(
            extraFactors, extraContribs, normalPercents, normalContribs,
            speedContribs, dotContribs, aggravationContribs, projectileContribs,
            label => AffixStatCalculator.ExtraDamageLabelApplies(label, selectedSkill, isAttack, out bool[] mask, isTangleSkill)
                ? mask : new bool[BasicFlatElements.Count]);

        foreach (EffectiveSupport entry in supports)
        {
            Skill support = entry.Support;
            int safeLevel = Math.Max(1, entry.Level);
            double coverage = entry.EffectiveCoverage;
            accumulator.CurrentCoverage = coverage;
            string text = support.TextAt(safeLevel);
            // 特别分支（2027-01-02）：专属辅助（华贵 / 崇高）的 Tier 档位效果行只由专属解析器处理：
            // 能数值折算的计入对应通道；无法折算的登记为机制说明（不视为已实现，继续留在未实现技能库）。
            string? tierText = support.HasTierTexts ? support.TierTextAt(entry.Tier, entry.RollRatios) : null;
            if (!string.IsNullOrWhiteSpace(tierText))
            {
                string tierBadge = $"{entry.LevelBadge} · Tier {entry.Tier}";
                foreach (string rawTierLine in tierText.Split('\n'))
                {
                    string tierLine = rawTierLine.Trim();
                    if (tierLine.Length == 0) continue;
                    StatAffixContribution MakeTierContribution(StatAffixContributionKind kind, double value, string? customLabel = null)
                        => new(
                            "技能", entry.DisplayTitle, entry.SourceBadge, "辅助效果",
                            tierBadge,
                            support.Name, tierLine, kind, value * coverage, 1, customLabel);
                    bool tierHandled = support.IsNobleSupport
                        && NobleSupportEffectParser.TryApplyTier(
                            tierLine, ctx, accumulator, MakeTierContribution,
                            support.Id, support.Name, safeLevel, entry.Tier, nobleMechanics);
                    if (!tierHandled && !MagnificentSupportEffectParser.TryApply(tierLine, ctx, accumulator, MakeTierContribution))
                    {
                        accumulator.MechanicNotes.Add(new SupportMechanicNote(support.Id, support.Name, safeLevel, tierLine));
                    }
                }
            }

            foreach (string rawLine in text.Split('\n'))
            {
                string line = rawLine.Trim();
                if (line.Length > 0 && (line.EndsWith('：') || line.EndsWith(':')
                    || line.Contains("无法辅助", StringComparison.Ordinal)
                    || line.Contains("该技能只能", StringComparison.Ordinal)
                    || line.Contains("被辅助技能以", StringComparison.Ordinal)
                    || line.Contains("失去该", StringComparison.Ordinal)))
                {
                    accumulator.MechanicNotes.Add(new SupportMechanicNote(support.Id, support.Name, safeLevel, line));
                    continue;
                }
                if (line.Length == 0) continue;

                if ((line.Contains("对被诅咒", StringComparison.Ordinal) && !hasCurseSource)
                    || (line.Contains("近处", StringComparison.Ordinal) && !isNearEnemy))
                {
                    accumulator.MechanicNotes.Add(new SupportMechanicNote(support.Id, support.Name, safeLevel, line));
                    continue;
                }

                bool perActiveTangle = TangleResolver.IsPerActiveTangleSegment(line);
                if (perActiveTangle && activeTangleCount <= 0)
                {
                    accumulator.MechanicNotes.Add(new SupportMechanicNote(support.Id, support.Name, safeLevel, line));
                    continue;
                }

                string badge = perActiveTangle ? $"Lv.{safeLevel} · {activeTangleCount} 个纠缠" : $"Lv.{safeLevel}";
                if (entry.IsRotational)
                {
                    badge += $" · 轮换 {Math.Round(coverage * 100, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture)}% 覆盖率";
                }

                int CountContribs() => extraContribs.Sum(l => l.Count) + normalContribs.Sum(l => l.Count)
                    + speedContribs.Count + dotContribs.Count + aggravationContribs.Count + projectileContribs.Count
                    + accumulator.RowContribs.Values.Sum(l => l.Count)
                    + accumulator.AddedFlatContribs.Sum(l => l.Count)
                    + accumulator.AilmentChanceContribs.Count + accumulator.Conversions.Count;
                int contributionsBefore = CountContribs();

                StatAffixContribution MakeContribution(StatAffixContributionKind kind, double value, string? customLabel = null)
                    => new(
                        "技能", entry.DisplayTitle, "辅助", "辅助效果",
                        badge,
                        support.Name, line, kind, value, 1, customLabel);

                StatAffixContribution MakeExtendedContribution(StatAffixContributionKind kind, double value, string? customLabel = null)
                    => MakeContribution(kind, value * coverage, customLabel);

                // 召唤物归属行（「被辅助技能召唤的召唤物…」）由扩展解析器按召唤物通道处理，
                // 不进入当前主技能的通用额外伤害乘区。
                if (line.Contains("被辅助技能召唤的召唤物", StringComparison.Ordinal)
                    || SupportSkillEffectParser.IsConditionalDamageLine(line))
                {
                    SupportSkillEffectParser.TryApply(line, ctx, accumulator, MakeExtendedContribution);
                    bool nobleHandled = false;
                    if (CountContribs() == contributionsBefore && support.IsNobleSupport)
                    {
                        nobleHandled = NobleSupportEffectParser.TryApplyBase(
                            line, ctx, accumulator, MakeExtendedContribution,
                            support.Id, support.Name, safeLevel, nobleMechanics);
                    }

                    if (CountContribs() == contributionsBefore && !nobleHandled)
                    {
                        accumulator.MechanicNotes.Add(new SupportMechanicNote(support.Id, support.Name, safeLevel, line));
                    }
                    continue;
                }

                foreach (Match m in SupportDamagePercentRegex.Matches(line))
                {
                    string label = m.Groups["label"].Value;
                    if (label.Contains("暴击伤害", StringComparison.Ordinal)
                        || label.Contains("双倍伤害", StringComparison.Ordinal)
                        || label.Contains("召唤物", StringComparison.Ordinal)
                        || label.Contains("魔灵", StringComparison.Ordinal)
                        || label.Contains("持续", StringComparison.Ordinal)
                        || label.Contains("受到", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    string numText = m.Groups["hi"].Success ? m.Groups["hi"].Value : m.Groups["num"].Value;
                    if (!double.TryParse(numText, NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
                    {
                        continue;
                    }

                    if (m.Groups["outer"].Value == "-") value = -Math.Abs(value);
                    if (perActiveTangle) value *= activeTangleCount;
                    value *= coverage;
                    if (value == 0) continue;

                    if (!AffixStatCalculator.ExtraDamageLabelApplies(label, selectedSkill, isAttack, out bool[] elementMask, isTangleSkill))
                    {
                        continue;
                    }

                    bool isExtra = ExtraKeywordMatcher.IsExtra(line, m);
                    for (int e = 0; e < BasicFlatElements.Count; e++)
                    {
                        if (!elementMask[e]) continue;
                        if (isExtra)
                        {
                            extraFactors[e] *= Math.Max(0, 1 + value / 100.0);
                            extraContribs[e].Add(MakeContribution(StatAffixContributionKind.Extra, value));
                        }
                        else
                        {
                            normalPercents[e] += value;
                            normalContribs[e].Add(MakeContribution(StatAffixContributionKind.Percent, value));
                        }
                    }
                }

                // 辅助技能提供的攻击/施法速度（如速决辅助「被辅助技能额外 +X% 攻击和施法速度」）
                foreach (Match sm in SupportSpeedRegex.Matches(line))
                {
                    string numText = sm.Groups["hi"].Success ? sm.Groups["hi"].Value : sm.Groups["num"].Value;
                    if (!double.TryParse(numText, NumberStyles.Float, CultureInfo.InvariantCulture, out double speedValue)) continue;
                    if (sm.Groups["outer"].Value == "-" && speedValue > 0) speedValue = -speedValue;
                    string slabel = sm.Groups["label"].Value;
                    bool speedApplies = slabel switch
                    {
                        "攻击速度" => isAttack,
                        "施法速度" => !isAttack,
                        _ => true,
                    };
                    if (!speedApplies) continue;
                    speedValue *= coverage;
                    if (speedValue == 0) continue;
                    bool speedExtra = sm.Groups["extra"].Success || ExtraKeywordMatcher.IsExtra(line, sm);
                    speedContribs.Add(MakeContribution(speedExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, speedValue));
                }

                // 辅助技能提供的持续伤害（如痛楚加剧辅助「对加剧值达到上限的敌人额外 +X% 持续伤害」）
                foreach (Match dm in SupportDotExtraRegex.Matches(line))
                {
                    string numText = dm.Groups["hi"].Success ? dm.Groups["hi"].Value : dm.Groups["num"].Value;
                    if (!double.TryParse(numText, NumberStyles.Float, CultureInfo.InvariantCulture, out double dotValue)) continue;
                    if (dm.Groups["outer"].Value == "-" && dotValue > 0) dotValue = -dotValue;
                    dotValue *= coverage;
                    if (dotValue == 0) continue;
                    bool dotExtra = dm.Groups["extra"].Success || ExtraKeywordMatcher.IsExtra(line, dm);
                    dotContribs.Add(MakeContribution(dotExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, dotValue));
                }

                // 辅助技能提供的加剧值 / 加剧效果（如催化剂辅助「对敌人施加 8 点加剧值，冷却 1 秒」「加剧对被辅助技能额外 +36% 效果」）
                foreach (Match am in SupportAggravationPerSecondRegex.Matches(line))
                {
                    string nText = am.Groups["hi"].Success ? am.Groups["hi"].Value : am.Groups["num"].Value;
                    if (!double.TryParse(nText, NumberStyles.Float, CultureInfo.InvariantCulture, out double points)
                        || !double.TryParse(am.Groups["sec"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds)
                        || points <= 0 || seconds <= 0)
                    {
                        continue;
                    }

                    double rate = points / seconds * coverage;
                    aggravationPerSecond += rate;
                    aggravationContribs.Add(MakeContribution(StatAffixContributionKind.Flat, rate));
                }

                foreach (Match em in SupportAggravationEffectRegex.Matches(line))
                {
                    string numText = em.Groups["hi"].Success ? em.Groups["hi"].Value : em.Groups["num"].Value;
                    if (!double.TryParse(numText, NumberStyles.Float, CultureInfo.InvariantCulture, out double aggravationPct)) continue;
                    if (em.Groups["outer"].Value == "-" && aggravationPct > 0) aggravationPct = -aggravationPct;
                    aggravationPct *= coverage;
                    if (aggravationPct == 0) continue;
                    aggravationEffectExtraFactor *= Math.Max(0, 1 + aggravationPct / 100.0);
                    aggravationContribs.Add(MakeContribution(StatAffixContributionKind.Extra, aggravationPct));
                }

                if (line.Contains("投射物数量", StringComparison.Ordinal)
                    && line.Contains("被辅助技能", StringComparison.Ordinal)
                    && !line.Contains("穿透", StringComparison.Ordinal)
                    && !line.Contains("分裂", StringComparison.Ordinal)
                    && !line.Contains("上限", StringComparison.Ordinal)
                    && !line.Contains("固定", StringComparison.Ordinal)
                    && !line.Contains("不受", StringComparison.Ordinal))
                {
                    Match pm = SupportProjectileCountRegex.Match(line);
                    if (pm.Success
                        && double.TryParse(pm.Groups["n"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double count)
                        && count != 0)
                    {
                        if (pm.Groups["outer"].Value == "-") count = -Math.Abs(count);
                        count *= coverage;
                        projectileCountBonus += count;
                        accumulator.ProjectileCountBonus += count;
                        projectileContribs.Add(MakeContribution(StatAffixContributionKind.Flat, count));
                    }
                }

                if (CountContribs() == contributionsBefore)
                {
                    bool baseHandled = SupportSkillEffectParser.TryApply(line, ctx, accumulator, MakeExtendedContribution);
                    bool nobleHandled = false;
                    if (support.IsNobleSupport)
                    {
                        nobleHandled = NobleSupportEffectParser.TryApplyBase(
                            line, ctx, accumulator, MakeExtendedContribution,
                            support.Id, support.Name, safeLevel, nobleMechanics);
                    }

                    if (!baseHandled && !nobleHandled)
                    {
                        accumulator.MechanicNotes.Add(new SupportMechanicNote(support.Id, support.Name, safeLevel, line));
                    }
                }
            }
        }

        aggravationPerSecond += accumulator.AggravationPerSecond;
        aggravationEffectExtraFactor *= accumulator.AggravationEffectExtraFactor;

        var factorsReadOnly = new IReadOnlyList<StatAffixContribution>[BasicFlatElements.Count];
        var normalReadOnly = new IReadOnlyList<StatAffixContribution>[BasicFlatElements.Count];
        for (int e = 0; e < BasicFlatElements.Count; e++)
        {
            factorsReadOnly[e] = extraContribs[e];
            normalReadOnly[e] = normalContribs[e];
            if (double.IsNaN(extraFactors[e]) || double.IsInfinity(extraFactors[e])) extraFactors[e] = 1.0;
        }

        Dictionary<CalcAffixStatRow, IReadOnlyList<StatAffixContribution>>? rowsReadOnly = null;
        if (accumulator.RowContribs.Count > 0)
        {
            rowsReadOnly = accumulator.RowContribs.ToDictionary(
                kv => kv.Key, kv => (IReadOnlyList<StatAffixContribution>)kv.Value);
        }

        IReadOnlyList<IReadOnlyList<StatAffixContribution>>? addedFlatContribs = accumulator.AddedFlat.Any(v => Math.Abs(v) > 1e-9)
            ? accumulator.AddedFlatContribs.Select(l => (IReadOnlyList<StatAffixContribution>)l).ToArray()
            : null;

        return new SupportDamageResult(
            extraFactors, factorsReadOnly, normalPercents, normalReadOnly, projectileCountBonus, projectileContribs,
            speedContribs, dotContribs, aggravationPerSecond, aggravationEffectExtraFactor, aggravationContribs,
            rowsReadOnly, accumulator.AddedFlat.Any(v => Math.Abs(v) > 1e-9) ? accumulator.AddedFlat : null,
            addedFlatContribs, accumulator.Conversions.Count > 0 ? accumulator.Conversions : null,
            accumulator.AilmentChanceContribs.Count > 0 ? accumulator.AilmentChanceContribs : null,
            accumulator.MechanicNotes.Count > 0 ? accumulator.MechanicNotes : null,
            nobleMechanics.Count > 0 ? nobleMechanics : null);
    }

    /// <summary>
    /// 光环行挂载辅助对「光环效果」的提升：「被辅助技能 ±X% 光环效果」普通提高合计与普通额外乘区。
    /// 供光环分组在构建时并入专属光环效果放大（只作用于该光环，不影响其他光环）。
    /// </summary>
    public static (double NormalPercent, double ExtraFactor) ResolveAuraSupportEffect(
        SkillLoadout loadout, int passiveRow, IReadOnlyList<SkillLevelBonusSource> levelSources)
    {
        ArgumentNullException.ThrowIfNull(loadout);
        var supports = new List<EffectiveSupport>();
        for (int slot = 0; slot < SkillLoadout.SupportSlotCount; slot++)
        {
            string? supportId = loadout.GetSupport(isPassive: true, passiveRow, slot);
            if (supportId is null || SkillDatabase.Default.Find(supportId) is not { } support)
            {
                continue;
            }

            int baseLevel = loadout.GetSupportLevel(isPassive: true, passiveRow, slot);
            int level = SkillLevelResolver.Resolve(support, baseLevel, allSources: levelSources).EffectiveLevel;
            int tier = loadout.GetSupportTier(isPassive: true, passiveRow, slot);
            IReadOnlyList<double> rolls = loadout.GetSupportRolls(isPassive: true, passiveRow, slot);
            supports.Add(new EffectiveSupport(support, level, 1.0, false, null, tier, rolls.Count > 0 ? rolls : null));
        }

        return ResolveAuraSupportEffect(supports);
    }

    /// <summary>
    /// 有效辅助重载（含词缀授予辅助与轮换覆盖率）：供被动光环行按「技能页辅助 ∪ 词缀授予辅助」放大光环效果，
    /// 数值按覆盖率折算期望值。
    /// </summary>
    public static (double NormalPercent, double ExtraFactor) ResolveAuraSupportEffect(
        IReadOnlyList<EffectiveSupport>? supports)
    {
        double normal = 0;
        double extra = 1.0;
        if (supports is null || supports.Count == 0)
        {
            return (normal, extra);
        }

        string fullTextPattern = @"被辅助技能[^，,。；;\n]{0,12}?%?\s*(?<num>[+-]?\d+(?:\.\d+)?)\s*%\s*光环效果";
        var regex = new Regex(fullTextPattern, RegexOptions.CultureInvariant, RegexTimeout);

        foreach (EffectiveSupport entry in supports)
        {
            Skill support = entry.Support;
            int level = Math.Max(1, entry.Level);
            double coverage = entry.EffectiveCoverage;
            // 专属辅助（华贵 / 崇高）：基础描述 + 所选 Tier 档位效果行（按 roll 比例折算）一并参与「光环效果」扫描
            string auraText = support.EffectTextAt(level, entry.Tier, entry.RollRatios);
            foreach (string rawLine in auraText.Split('\n'))
            {
                string line = rawLine.Trim();
                if (!line.Contains("光环效果", StringComparison.Ordinal) || !line.Contains("被辅助技能", StringComparison.Ordinal))
                {
                    continue;
                }

                Match m = regex.Match(line);
                if (!m.Success || !double.TryParse(m.Groups["num"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || value == 0)
                {
                    continue;
                }

                value *= coverage;

                // 判断「额外」：单行光环效果分句中出现「额外」即归入额外乘区（「被辅助技能额外 +10% 光环效果」）
                bool isExtra = line.Contains("额外", StringComparison.Ordinal);

                if (isExtra)
                {
                    extra *= Math.Max(0, 1 + value / 100.0);
                }
                else
                {
                    normal += value;
                }
            }
        }

        return (normal, extra);
    }
}
