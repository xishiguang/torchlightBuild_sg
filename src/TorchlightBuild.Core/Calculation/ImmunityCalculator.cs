using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Items;

namespace TorchlightBuild.Core.Calculation;

/// <summary>角色负面状态免疫条目（按计算页「免疫」分组显示顺序）。</summary>
public enum NegativeStatusKind
{
    Frostbite,
    Freeze,
    Stun,
    Knockback,
    Weakness,
    Slow,
    Taunt,
    Blind,
    Ignite,
    Paralysis,
    Wither,
    Trauma,
    Curse,
}

/// <summary>单项负面状态的免疫结果：完全免疫（布尔）与百分比避免合计。</summary>
public sealed record ImmunityStatusValue(
    NegativeStatusKind Kind,
    string Name,
    bool FullImmune,
    double AvoidPercent,
    IReadOnlyList<StatAffixContribution> Contributions)
{
    public bool IsImmune => FullImmune || AvoidPercent >= 100.0 - 1e-9;

    public string ValueText => IsImmune ? "免疫" : Math.Max(0, AvoidPercent).ToString("0.##", CultureInfo.InvariantCulture) + "%";

    public double ResultValue => IsImmune ? 100.0 : Math.Max(0, AvoidPercent);
}

/// <summary>十二项负面状态免疫结果。</summary>
public sealed record ImmunityResult(IReadOnlyDictionary<NegativeStatusKind, ImmunityStatusValue> Statuses)
{
    public ImmunityStatusValue this[NegativeStatusKind kind] => Statuses[kind];
}

/// <summary>
/// 角色负面状态免疫 / 百分比避免解析器（2026-12-30 需求）。
/// <list type="bullet">
///   <item>行：冰结、冰封、瘫痪、击退、虚弱、减速、嘲讽、致盲、点燃、麻痹、凋零、创伤（共 12 行）。</item>
///   <item>元素异常 = 点燃 / 冰结 / 冰封 / 麻痹；控制类状态 = 冰结 / 冰封 / 瘫痪 / 击退 / 虚弱 / 减速 / 嘲讽 / 致盲；
///   「免疫异常状态」= 元素异常 + 凋零 + 创伤；「免疫负面状态」= 全部 12 项。</item>
///   <item>显示：完全免疫或百分比避免合计 ≥ 100% → 行值显示「免疫」；否则显示百分比数值（如 26%）；无来源显示 0%。</item>
///   <item>不计入生存 / 秒伤；召唤物 / 魔灵 / 敌人归属的免疫条款不计入角色（「你和召唤物免疫…」按角色计入）。</item>
///   <item>「每有 1% 有效腐蚀抗性，+1% 几率避免元素异常状态」按当前有效腐蚀抗性折算（需要传入有效腐蚀抗性）。</item>
/// </list>
/// </summary>
public static class ImmunityCalculator
{
    private const string NumberOrRange =
        @"(?:\(\s*(?<lo>[+-]?\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>[+-]?\d+(?:\.\d+)?)\s*\)|(?<num>[+-]?\d+(?:\.\d+)?))";

    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    private static readonly Regex AvoidElementalAilmentRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + NumberOrRange + @"\s*%\s*(?:几率|概率)?\s*避免元素异常(?:状态)?",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「(-60--40)% 受到诅咒效果」「-95% 受到诅咒效果」：负数表示降低受到诅咒效果，按最大降幅计入诅咒行。
    private static readonly Regex CurseEffectTakenRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + NumberOrRange + @"\s*%\s*受到诅咒效果",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly (NegativeStatusKind Kind, string Name, CalcAffixStatRow Row)[] Definitions =
    {
        (NegativeStatusKind.Frostbite, "冰结", CalcAffixStatRow.ImmuneFrostbite),
        (NegativeStatusKind.Freeze, "冰封", CalcAffixStatRow.ImmuneFreeze),
        (NegativeStatusKind.Stun, "瘫痪", CalcAffixStatRow.ImmuneStun),
        (NegativeStatusKind.Knockback, "击退", CalcAffixStatRow.ImmuneKnockback),
        (NegativeStatusKind.Weakness, "虚弱", CalcAffixStatRow.ImmuneWeakness),
        (NegativeStatusKind.Slow, "减速", CalcAffixStatRow.ImmuneSlow),
        (NegativeStatusKind.Taunt, "嘲讽", CalcAffixStatRow.ImmuneTaunt),
        (NegativeStatusKind.Blind, "致盲", CalcAffixStatRow.ImmuneBlind),
        (NegativeStatusKind.Ignite, "点燃", CalcAffixStatRow.ImmuneIgnite),
        (NegativeStatusKind.Paralysis, "麻痹", CalcAffixStatRow.ImmuneParalysis),
        (NegativeStatusKind.Wither, "凋零", CalcAffixStatRow.ImmuneWither),
        (NegativeStatusKind.Trauma, "创伤", CalcAffixStatRow.ImmuneTrauma),
        (NegativeStatusKind.Curse, "诅咒", CalcAffixStatRow.ImmuneCurse),
    };

    private static readonly NegativeStatusKind[] ElementAilments =
    {
        NegativeStatusKind.Ignite, NegativeStatusKind.Frostbite, NegativeStatusKind.Freeze, NegativeStatusKind.Paralysis,
    };

    private static readonly NegativeStatusKind[] ControlStatuses =
    {
        NegativeStatusKind.Frostbite, NegativeStatusKind.Freeze, NegativeStatusKind.Stun, NegativeStatusKind.Knockback,
        NegativeStatusKind.Weakness, NegativeStatusKind.Slow, NegativeStatusKind.Taunt, NegativeStatusKind.Blind,
    };

    private static readonly NegativeStatusKind[] AllAilments =
    {
        NegativeStatusKind.Ignite, NegativeStatusKind.Frostbite, NegativeStatusKind.Freeze,
        NegativeStatusKind.Paralysis, NegativeStatusKind.Wither, NegativeStatusKind.Trauma,
    };

    private static readonly NegativeStatusKind[] AllStatuses =
        Definitions.Select(d => d.Kind).ToArray();

    public static ImmunityResult Calculate(
        BuildAffixList list,
        double effectiveErosionResistancePercent = 0,
        BlessingSnapshot? blessings = null,
        HeroTraitEffects? traitEffects = null)
    {
        ArgumentNullException.ThrowIfNull(list);

        var full = new bool[Definitions.Length];
        var avoid = new double[Definitions.Length];
        var contribs = new List<StatAffixContribution>[Definitions.Length];
        for (int i = 0; i < contribs.Length; i++) contribs[i] = new List<StatAffixContribution>();

        AffixStatCalculator.SegmentItem[] segments = AffixStatCalculator.MaterializeSegments(list, blessings, traitEffects);
        foreach (AffixStatCalculator.SegmentItem item in segments)
        {
            string segment = item.Segment;
            if (string.IsNullOrWhiteSpace(segment)) continue;

            // 1. 完全免疫：逐处「免疫」解析后续子句；跳过召唤物 / 魔灵 / 敌人归属（「你和召唤物」保留角色）。
            int search = 0;
            while (true)
            {
                int idx = segment.IndexOf("免疫", search, StringComparison.Ordinal);
                if (idx < 0) break;
                search = idx + 2;

                string prefix = AffixStatCalculator.ClauseBefore(segment, idx);
                if (IsOwnedBySummonOrEnemy(prefix)) continue;

                int tailStart = idx + 2;
                int tailEnd = FindClauseEnd(segment, tailStart);
                string tail = segment[tailStart..tailEnd];
                if (tail.Length == 0) continue;

                foreach (NegativeStatusKind kind in ParseFullTargets(tail))
                {
                    int i = (int)kind;
                    full[i] = true;
                    StatAffixContribution c = AffixStatCalculator.CreateContribution(
                        item, StatAffixContributionKind.Percent, 100.0) with { CustomLabel = "完全免疫" };
                    contribs[i].Add(c);
                }
            }

            // 2. 百分比避免元素异常状态：+N% / +(a-b)% 几率避免元素异常状态
            if (segment.Contains("避免元素异常", StringComparison.Ordinal))
            {
                bool resistanceConversion = segment.Contains("每有", StringComparison.Ordinal)
                    && segment.Contains("有效腐蚀抗性", StringComparison.Ordinal);
                if (resistanceConversion)
                {
                    double val = Math.Max(0, effectiveErosionResistancePercent);
                    if (val > 0)
                    {
                        StatAffixContribution c = AffixStatCalculator.CreateContribution(
                            item, StatAffixContributionKind.Percent, val) with { CustomLabel = "有效腐蚀抗性折算" };
                        foreach (NegativeStatusKind kind in ElementAilments)
                        {
                            int i = (int)kind;
                            avoid[i] += c.TotalValue;
                            contribs[i].Add(c);
                        }
                    }
                }
                else
                {
                    foreach (Match m in AvoidElementalAilmentRegex.Matches(segment))
                    {
                        if (!TryReadValue(m, out double value) || value <= 0) continue;
                        StatAffixContribution c = AffixStatCalculator.CreateContribution(
                            item, StatAffixContributionKind.Percent, value);
                        foreach (NegativeStatusKind kind in ElementAilments)
                        {
                            int i = (int)kind;
                            avoid[i] += c.TotalValue;
                            contribs[i].Add(c);
                        }
                    }
                }
            }

            // 3. 受到诅咒效果降低：(-60--40)% / -95% 等负数词缀 → 计入诅咒行降幅百分比（区间取最大降幅）。
            if (segment.Contains("受到诅咒效果", StringComparison.Ordinal))
            {
                foreach (Match m in CurseEffectTakenRegex.Matches(segment))
                {
                    if (!TryReadCurseReduction(m, out double reduction) || reduction <= 0) continue;
                    StatAffixContribution c = AffixStatCalculator.CreateContribution(
                        item, StatAffixContributionKind.Percent, reduction);
                    int ci = (int)NegativeStatusKind.Curse;
                    avoid[ci] += c.TotalValue;
                    contribs[ci].Add(c);
                }
            }
        }

        // 神谕者·众神之化身 追忆复苏「迈过神域之槛」：在神域内时完全免疫控制类状态和诅咒。
        if (traitEffects?.Oracle is { ImmuneControlAndCurse: true })
        {
            var oracleContrib = new StatAffixContribution(
                "角色", "追忆复苏 · 迈过神域之槛", "追忆复苏", "复苏词缀", "追忆复苏", "迈过神域之槛",
                "在神域内时，免疫控制类状态和诅咒", StatAffixContributionKind.Percent, 100.0, 1, "完全免疫");
            foreach (NegativeStatusKind kind in ControlStatuses.Concat(new[] { NegativeStatusKind.Curse }))
            {
                int i = (int)kind;
                full[i] = true;
                contribs[i].Add(oracleContrib);
            }
        }

        var statuses = new Dictionary<NegativeStatusKind, ImmunityStatusValue>();
        foreach ((NegativeStatusKind kind, string name, _) in Definitions)
        {
            int i = (int)kind;
            statuses[kind] = new ImmunityStatusValue(kind, name, full[i], avoid[i], contribs[i].ToArray());
        }

        return new ImmunityResult(statuses);
    }

    /// <summary>生成计算页「免疫」分组 12 行（直接并入 CalculatorComputation.StatResults，不参与生存 / 秒伤）。</summary>
    public static IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> BuildRows(ImmunityResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        var rows = new Dictionary<CalcAffixStatRow, StatAffixResult>();
        foreach ((NegativeStatusKind kind, string name, CalcAffixStatRow row) in Definitions)
        {
            ImmunityStatusValue value = result[kind];
            string valueText = value.ValueText;
            string resultSubText = value.FullImmune
                ? "完全免疫"
                : value.AvoidPercent >= 100.0 - 1e-9
                    ? "百分比避免合计 ≥ 100%，显示为免疫"
                    : value.AvoidPercent > 0
                        ? $"当前避免几率 {Num(value.AvoidPercent)}%"
                        : "当前未免疫";

            rows[row] = new StatAffixResult(
                row, name, valueText, value.ResultValue, value.FullImmune ? 100.0 : 0.0, value.AvoidPercent, 1.0,
                "基础效果", "0%", "角色默认不免疫任何负面状态",
                "完全免疫", "「免疫X / 免疫元素异常状态 / 免疫控制类状态 / 免疫异常状态 / 免疫负面状态」等完整免疫词缀（召唤物 / 敌人归属不计入）",
                value.FullImmune ? "免疫" : "无",
                "百分比避免合计", "「+N% 几率避免元素异常状态」合计（区间取上限、天赋按已投入点数放大；每有 1% 有效腐蚀抗性 → +1% 避免元素异常状态按当前有效腐蚀抗性折算）",
                Num(Math.Max(0, value.AvoidPercent)) + "%",
                $"是否免疫{name}", resultSubText,
                "公式：负面状态免疫 = 完全免疫（存在对应「免疫…」词缀）或百分比避免合计 ≥ 100%；否则行值显示百分比避免数值（如 26%）；无来源显示 0%。" +
                "元素异常 = 点燃 / 冰结 / 冰封 / 麻痹；控制类状态 = 冰结 / 冰封 / 瘫痪 / 击退 / 虚弱 / 减速 / 嘲讽 / 致盲；" +
                "「免疫异常状态」计入点燃 / 冰结 / 冰封 / 麻痹 / 凋零 / 创伤；「免疫负面状态」计入全部 13 项（含诅咒）；" +
                "诅咒行：完全免疫「免疫诅咒」或「(-60--40)% / -N% 受到诅咒效果」按最大降幅合计，合计 ≥ 100% 显示「免疫」，否则显示降幅百分比；" +
                "本免疫仅作计算页展示，不计入生存与秒伤；条件型免疫按词面计入；召唤物 / 魔灵 / 敌人归属不计入角色（「你和召唤物免疫…」按角色计入）。",
                $"当前词缀列表中暂无影响「{name}」免疫的词缀。",
                value.Contributions);
        }

        return rows;
    }

    private static bool IsOwnedBySummonOrEnemy(string prefix)
    {
        bool hasOwner = prefix.Contains("召唤物", StringComparison.Ordinal)
            || prefix.Contains("魔灵", StringComparison.Ordinal)
            || prefix.Contains("智械", StringComparison.Ordinal)
            || prefix.Contains("幻影", StringComparison.Ordinal)
            || prefix.Contains("哨卫", StringComparison.Ordinal)
            || prefix.Contains("宠物", StringComparison.Ordinal)
            || prefix.Contains("敌人", StringComparison.Ordinal);
        if (!hasOwner) return false;

        // 「你和召唤物免疫…」同时包含玩家，按角色计入。
        return !(prefix.Contains("你", StringComparison.Ordinal)
            || prefix.Contains("角色", StringComparison.Ordinal)
            || prefix.Contains("玩家", StringComparison.Ordinal));
    }

    private static int FindClauseEnd(string text, int start)
    {
        int end = text.Length;
        for (int i = start; i < text.Length; i++)
        {
            char c = text[i];
            if (c is '，' or ',' or '；' or ';' or '。' or '\n' or '/' or '／')
            {
                end = i;
                break;
            }
        }

        return end;
    }

    private static IEnumerable<NegativeStatusKind> ParseFullTargets(string tail)
    {
        var targets = new HashSet<NegativeStatusKind>();
        bool isElementGeneric = tail.Contains("元素异常", StringComparison.Ordinal);
        bool isControlGeneric = tail.Contains("控制类状态", StringComparison.Ordinal)
            || tail.Contains("控制状态", StringComparison.Ordinal);
        bool isNegativeGeneric = tail.Contains("负面状态", StringComparison.Ordinal)
            || tail.Contains("负面", StringComparison.Ordinal);
        bool isAilmentGeneric = !isElementGeneric
            && (tail.Contains("异常状态", StringComparison.Ordinal) || tail.Contains("异常", StringComparison.Ordinal));

        if (isNegativeGeneric)
        {
            foreach (NegativeStatusKind k in AllStatuses) targets.Add(k);
        }

        if (isElementGeneric)
        {
            foreach (NegativeStatusKind k in ElementAilments) targets.Add(k);
        }

        if (isControlGeneric)
        {
            foreach (NegativeStatusKind k in ControlStatuses) targets.Add(k);
        }

        if (isAilmentGeneric)
        {
            foreach (NegativeStatusKind k in AllAilments) targets.Add(k);
        }

        foreach ((NegativeStatusKind kind, string name, _) in Definitions)
        {
            if (tail.Contains(name, StringComparison.Ordinal))
            {
                targets.Add(kind);
            }
        }

        return targets;
    }

    private static bool TryReadCurseReduction(Match match, out double reduction)
    {
        reduction = 0;
        double signed;
        if (match.Groups["lo"].Success && match.Groups["hi"].Success)
        {
            double lo = ParseSignedNumber(match.Groups["lo"].Value);
            double hi = ParseSignedNumber(match.Groups["hi"].Value);
            signed = Math.Min(lo, hi); // 取最大降幅（最负值）
        }
        else
        {
            string raw = match.Groups["num"].Value;
            if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out signed)
                || double.IsNaN(signed) || double.IsInfinity(signed))
            {
                return false;
            }
        }

        if (match.Groups["outer"].Value == "-" && signed > 0)
        {
            signed = -signed;
        }

        if (signed >= 0) return false;
        reduction = -signed;
        return true;
    }

    private static double ParseSignedNumber(string text)
        => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0;

    private static bool TryReadValue(Match match, out double value)
    {
        value = 0;
        string raw = match.Groups["hi"].Success ? match.Groups["hi"].Value : match.Groups["num"].Value;
        if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            || double.IsNaN(value) || double.IsInfinity(value))
        {
            value = 0;
            return false;
        }

        if (match.Groups["outer"].Value == "-" && value > 0)
        {
            value = -value;
        }

        return true;
    }

    private static string Num(double value)
    {
        if (Math.Abs(value) < 1e-9) value = 0;
        return value.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
