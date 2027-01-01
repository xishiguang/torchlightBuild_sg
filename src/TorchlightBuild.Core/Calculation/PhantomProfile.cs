using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Calculation;

/// <summary>幻影相关词缀来源的类别。</summary>
public enum PhantomSourceKind
{
    /// <summary>固定 +N 幻影数量（相加）。</summary>
    Count,

    /// <summary>「使用影袭技能时，有 P% 几率 +N 幻影数量」：按期望值折算（P% × N）。</summary>
    ProcCount,

    /// <summary>「额外 ±X% 幻影伤害」：独立相乘，仅作用于幻影、不影响本体。</summary>
    ExtraDamage,
}

/// <summary>
/// 一条影袭 / 幻影来源（来自词缀列表的一行、已挂载辅助技能或所选技能自身文本）。
/// <see cref="Value"/>：Count 为数量增量、ProcCount 为触发时增加的数量、ExtraDamage 为额外伤害百分比；
/// <see cref="ProbabilityPercent"/> 仅 ProcCount 使用（其余为 100）；
/// <see cref="Multiplier"/> 为天赋节点点数（TierBadge「N/M 点」）放大倍数。
/// </summary>
public sealed record PhantomSource(
    string SourceTab,
    string ItemTitle,
    string SourceBadge,
    string SlotLabel,
    string TierBadge,
    string AffixName,
    string Text,
    PhantomSourceKind Kind,
    double Value,
    double ProbabilityPercent,
    int Multiplier)
{
    /// <summary>是否概率触发来源（按期望值折算）。</summary>
    public bool IsProbabilistic => Kind == PhantomSourceKind.ProcCount;

    /// <summary>该来源对幻影数量的贡献（Count 为固定数量；ProcCount 为期望数量；ExtraDamage 为 0）。</summary>
    public double CountContribution => Kind switch
    {
        PhantomSourceKind.Count => Value * Multiplier,
        PhantomSourceKind.ProcCount => Value * Multiplier * ProbabilityPercent / 100.0,
        _ => 0,
    };

    /// <summary>该来源的额外幻影伤害百分比（仅 ExtraDamage）。</summary>
    public double ExtraDamagePercent => Kind == PhantomSourceKind.ExtraDamage ? Value * Multiplier : 0;
}

/// <summary>
/// 影袭 · 幻影快照。
/// <para>
/// 口径（2026-12-27 用户描述与确认）：
/// 影袭技能释放时本体正常造成 1 次完整伤害，并召唤 N 个幻影同时攻击（每个幻影攻击索敌范围内一个敌人 1 次，
/// 与玩家使用相同攻击技能、伤害与玩家一样）；初始幻影数量为 0，由词缀 / 辅助等「+N 幻影数量」增加。
/// 多个幻影同时击中同一敌人时，第 1 个幻影 100% 伤害，其余每个幻影额外 -70%（×0.30），固定比例不逐次累乘。
/// 「额外 ±X% 幻影伤害」为独立乘区，仅作用于幻影部分、不影响本体。「33% 几率 +3/+4 幻影数量」按期望值折算。
/// </para>
/// <para>
/// 单目标总倍率 = 1（本体）+ 幻影伤害倍率 D × 同目标等效幻影命中次数 E：
/// 固定 N 个幻影时 E = N ≥ 1 ? 1 + 0.30 × (N − 1) : 0；含概率来源时对未来分布求期望（未触发且无固定幻影时该分支无幻影部分）。
/// </para>
/// </summary>
public sealed record PhantomSnapshot(
    bool IsPhantomSkill,
    string SkillName,
    int DeterministicPhantomCount,
    double ExpectedProcPhantomCount,
    double ExpectedPhantomCount,
    double EffectivePhantomHits,
    double PhantomDamagePercent,
    double PhantomDamageFactor,
    double SingleTargetFactor,
    IReadOnlyList<PhantomSource> Sources,
    int SelfBuffStacks = 0,
    double SelfBuffCorrosionExtraPercentPerStack = 0,
    double SelfBuffCorrosionFactor = 1)
{
    /// <summary>非影袭技能（或未选择技能）的空快照：不适用幻影，单目标倍率恒为 1。</summary>
    public static PhantomSnapshot None { get; } = new(
        false, string.Empty, 0, 0, 0, 0, 0, 1, 1, Array.Empty<PhantomSource>());

    /// <summary>是否有幻影命中（期望等效命中次数大于 0）。</summary>
    public bool HasPhantom => EffectivePhantomHits > 1e-9;

    /// <summary>是否存在幻影数量来源（固定或概率期望）。</summary>
    public bool HasCount => DeterministicPhantomCount > 0 || ExpectedProcPhantomCount > 1e-9;

    /// <summary>是否存在「额外幻影伤害」加成（正负均算）。</summary>
    public bool HasExtraDamage => Math.Abs(PhantomDamageFactor - 1.0) > 1e-12;

    /// <summary>是否自带满层增益（当前为凋零刺击 5 层增益）。</summary>
    public bool HasSelfBuff => SelfBuffStacks > 0 && SelfBuffCorrosionFactor > 1 + 1e-12;

    /// <summary>是否存在任何会影响秒伤的幻影 / 满层增益效果。</summary>
    public bool HasAnyEffect => HasPhantom || HasExtraDamage || HasSelfBuff;

    /// <summary>供 ToolTip 使用的紧凑说明。</summary>
    public string DescribeShort()
    {
        if (!IsPhantomSkill)
        {
            return "非影袭技能，不适用幻影";
        }

        string countText = !HasCount
            ? "无幻影（初始 0，仅本体）"
            : ExpectedProcPhantomCount > 1e-9
                ? $"期望 {FormatNum(ExpectedPhantomCount)} 个（固定 {DeterministicPhantomCount} + 概率期望 {FormatNum(ExpectedProcPhantomCount)}）"
                : $"{DeterministicPhantomCount} 个";
        string factorText = $"等效命中 {FormatNum3(EffectivePhantomHits)} 次，幻影伤害 ×{FormatNum4(PhantomDamageFactor)}，总倍率 ×{FormatNum4(SingleTargetFactor)}";
        string buff = HasSelfBuff
            ? $"；凋零刺击满 {SelfBuffStacks} 层增益 腐蚀 ×{FormatNum4(SelfBuffCorrosionFactor)}"
            : string.Empty;
        return $"{countText}，{factorText}{buff}";
    }

    /// <summary>供公式提示 / 明细卡展示的完整说明。</summary>
    public string Describe()
    {
        if (!IsPhantomSkill)
        {
            return "非影袭技能，不适用幻影";
        }

        var parts = new List<string>();
        if (!HasCount)
        {
            parts.Add("初始幻影数量 0（无幻影来源，仅本体 1 次完整伤害）");
            if (HasExtraDamage)
            {
                parts.Add($"额外幻影伤害 {FormatSigned(PhantomDamagePercent)}%（无幻影时不生效）");
            }
        }
        else
        {
            string countText = ExpectedProcPhantomCount > 1e-9
                ? $"幻影数量期望 {FormatNum(ExpectedPhantomCount)} 个（固定 {DeterministicPhantomCount} + 概率期望 {FormatNum(ExpectedProcPhantomCount)}）"
                : $"幻影数量 {DeterministicPhantomCount} 个";
            parts.Add(countText + $"；同目标等效命中 {FormatNum3(EffectivePhantomHits)} 次（第 1 个幻影 100%，其余每个 ×{FormatNum2(GameConstants.PhantomSubsequentDamageFactor)}）");
            parts.Add(HasExtraDamage
                ? $"幻影伤害 ×{FormatNum4(PhantomDamageFactor)}（额外 {FormatSigned(PhantomDamagePercent)}%）"
                : "幻影伤害 ×1（无额外幻影伤害词缀）");
            parts.Add($"单目标总倍率 = 本体 1 + 幻影 {FormatNum4(PhantomDamageFactor)} × {FormatNum3(EffectivePhantomHits)} = ×{FormatNum4(SingleTargetFactor)}");
        }

        if (HasSelfBuff)
        {
            parts.Add($"凋零刺击默认按满 {SelfBuffStacks} 层增益：每层该技能腐蚀伤害额外 +{FormatNum(SelfBuffCorrosionExtraPercentPerStack)}%（叠乘）×{FormatNum4(SelfBuffCorrosionFactor)}，仅作用于腐蚀元素");
        }

        return string.Join("；", parts);
    }

    private static string FormatSigned(double value)
        => (value > 1e-9 ? "+" : string.Empty) + value.ToString("0.##", CultureInfo.InvariantCulture);

    private static string FormatNum(double value)
        => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static string FormatNum2(double value)
        => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static string FormatNum3(double value)
        => value.ToString("0.###", CultureInfo.InvariantCulture);

    private static string FormatNum4(double value)
        => value.ToString("0.####", CultureInfo.InvariantCulture);
}

/// <summary>
/// 影袭 · 幻影解析器（纯函数）：
/// 从词缀列表逐行识别「+N 幻影数量」「使用影袭技能时，有 P% 几率 +N 幻影数量」「额外 ±X% 幻影伤害」，
/// 从已挂载辅助技能文本识别「被辅助技能 +N 幻影数量」，从所选技能自身文本识别「增益层数达到上限时，+N 幻影数量」
/// 及每层腐蚀额外伤害（默认按满层），最后按期望值折算同目标单目标总倍率。
/// </summary>
public static class PhantomResolver
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    /// <summary>「+N 幻影数量」整行匹配（允许多余空格、正负号）。(兼容「+N 幻影数量」这种两空格排版)</summary>
    private static readonly Regex CountLineRegex = new(
        @"^\s*(?<sign>[+-])?\s*(?<n>\d+(?:\.\d+)?)\s*幻影数量\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        RegexTimeout);

    /// <summary>「使用影袭技能时，有 33% 几率 +3 幻影数量」（概率触发）。</summary>
    private static readonly Regex ProcLineRegex = new(
        @"^\s*使用影袭技能时[，,]\s*有\s*(?<p>\d+(?:\.\d+)?)\s*%\s*几率\s*(?<sign>[+-])?\s*(?<n>\d+(?:\.\d+)?)\s*幻影数量\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        RegexTimeout);

    /// <summary>「额外 ±X% 幻影伤害」整行匹配（区间取上限；带「范围内的…还获得：」前缀的条件行不匹配）。</summary>
    private static readonly Regex ExtraDamageLineRegex = new(
        @"^\s*额外\s*(?<sign>[+-])?\s*(?:\(\s*(?<lo>[+-]?\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>[+-]?\d+(?:\.\d+)?)\s*\)|(?<num>[+-]?\d+(?:\.\d+)?))\s*%\s*幻影伤害\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        RegexTimeout);

    /// <summary>辅助技能文本「被辅助技能 +N 幻影数量」整行匹配。</summary>
    private static readonly Regex SupportCountLineRegex = new(
        @"^\s*被辅助技能\s*(?<sign>[+-])?\s*(?<n>\d+(?:\.\d+)?)\s*幻影数量\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        RegexTimeout);

    /// <summary>技能自身文本「增益层数达到上限时，+1 幻影数量」。</summary>
    private static readonly Regex FullStackPhantomRegex = new(
        @"增益层数达到上限时[，,]\s*(?<sign>[+-])?\s*(?<n>\d+(?:\.\d+)?)\s*幻影数量",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        RegexTimeout);

    /// <summary>技能自身文本「最多叠加N层」。</summary>
    private static readonly Regex MaxStacksRegex = new(
        @"最多叠加\s*(?<n>\d+)\s*层",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        RegexTimeout);

    /// <summary>技能自身文本「每层增益使该技能额外 +3% 腐蚀伤害（叠乘）」。</summary>
    private static readonly Regex PerStackCorrosionRegex = new(
        @"每层增益使该技能额外\s*\+\s*(?<n>\d+(?:\.\d+)?)\s*%\s*腐蚀伤害（叠乘）",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        RegexTimeout);

    /// <summary>天赋节点点数额度（如「3/3 点」），用于按投入点数放大。</summary>
    private static readonly Regex TalentPointsBadgePattern = new(
        @"^\s*(?<pts>\d+)\s*/\s*\d+\s*点",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        RegexTimeout);

    /// <summary>
    /// 解析所选影袭技能的幻影快照；非影袭技能（或未选择技能）返回 <see cref="PhantomSnapshot.None"/>。
    /// </summary>
    /// <param name="skill">所选主动技能。</param>
    /// <param name="skillLevel">所选技能的实际等级（用于读取技能自身文本）。</param>
    /// <param name="list">词缀列表（装备 / 天赋 / 神格等；跳过英雄特性分组）。</param>
    /// <param name="supports">所选技能已挂载的辅助技能及其实效等级。</param>
    public static PhantomSnapshot Resolve(
        Skill? skill,
        int skillLevel,
        BuildAffixList? list = null,
        IReadOnlyList<(Skill Support, int Level)>? supports = null)
    {
        if (skill is null || !skill.HasTag("影袭"))
        {
            return PhantomSnapshot.None;
        }

        var sources = new List<PhantomSource>();
        CollectFromList(list, sources);
        CollectFromSupports(supports, sources);
        SelfBuffInfo selfBuff = CollectFromSkillText(skill, Math.Max(1, skillLevel), sources);
        return Build(skill.Name, sources, selfBuff);
    }

    /// <summary>只从词缀列表收集来源（便于测试与复用）。</summary>
    public static IReadOnlyList<PhantomSource> CollectSources(BuildAffixList? list)
    {
        var sources = new List<PhantomSource>();
        CollectFromList(list, sources);
        return sources;
    }

    private static void CollectFromList(BuildAffixList? list, List<PhantomSource> sources)
    {
        if (list is null)
        {
            return;
        }

        foreach (BuildAffixGroup group in list.Groups)
        {
            if (BuildAffixListBuilder.IsHeroTraitGroup(group))
            {
                continue;
            }

            foreach (BuildAffixLine line in group.Lines)
            {
                if (line.IsEmpty || string.IsNullOrWhiteSpace(line.EffectiveCalculationText))
                {
                    continue;
                }

                int mult = PointsMultiplier(line.TierBadge);
                foreach (string part in SplitSegments(line.EffectiveCalculationText))
                {
                    if (TryParseCount(part, out double count))
                    {
                        sources.Add(new PhantomSource(
                            group.SourceTab, group.ItemTitle, group.SourceBadge, line.SlotLabel, line.TierBadge,
                            line.Name, line.Text, PhantomSourceKind.Count, count, 100, mult));
                        continue;
                    }

                    if (TryParseProc(part, out double procCount, out double probability))
                    {
                        sources.Add(new PhantomSource(
                            group.SourceTab, group.ItemTitle, group.SourceBadge, line.SlotLabel, line.TierBadge,
                            line.Name, line.Text, PhantomSourceKind.ProcCount, procCount, probability, mult));
                        continue;
                    }

                    if (TryParseExtraDamage(part, out double extraPercent))
                    {
                        sources.Add(new PhantomSource(
                            group.SourceTab, group.ItemTitle, group.SourceBadge, line.SlotLabel, line.TierBadge,
                            line.Name, line.Text, PhantomSourceKind.ExtraDamage, extraPercent, 100, mult));
                    }
                }
            }
        }
    }

    private static void CollectFromSupports(
        IReadOnlyList<(Skill Support, int Level)>? supports,
        List<PhantomSource> sources)
    {
        if (supports is null)
        {
            return;
        }

        foreach ((Skill support, int level) in supports)
        {
            int effectiveLevel = Math.Max(1, level);
            foreach (string raw in support.TextAt(effectiveLevel).Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0)
                {
                    continue;
                }

                Match match = SupportCountLineRegex.Match(line);
                if (!match.Success || !TryParseNumber(match.Groups["n"].Value, out double count))
                {
                    continue;
                }

                if (match.Groups["sign"].Value == "-")
                {
                    count = -Math.Abs(count);
                }

                sources.Add(new PhantomSource(
                    "技能", $"辅助 · {support.Name}", "辅助技能", "辅助", $"Lv.{effectiveLevel}",
                    support.Name, line, PhantomSourceKind.Count, count, 100, 1));
            }
        }
    }

    private static SelfBuffInfo CollectFromSkillText(Skill skill, int level, List<PhantomSource> sources)
    {
        string text = skill.TextAt(level);
        int maxStacks = 0;
        double perStackCorrosion = 0;
        Match? countMatch = null;
        string countLine = string.Empty;

        foreach (string raw in text.Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            if (maxStacks == 0)
            {
                Match stacksMatch = MaxStacksRegex.Match(line);
                if (stacksMatch.Success
                    && int.TryParse(stacksMatch.Groups["n"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedStacks)
                    && parsedStacks > 0)
                {
                    maxStacks = parsedStacks;
                }
            }

            if (perStackCorrosion == 0)
            {
                Match corrosionMatch = PerStackCorrosionRegex.Match(line);
                if (corrosionMatch.Success && TryParseNumber(corrosionMatch.Groups["n"].Value, out double parsedPercent))
                {
                    perStackCorrosion = Math.Abs(parsedPercent);
                }
            }

            if (countMatch is null)
            {
                Match m = FullStackPhantomRegex.Match(line);
                if (m.Success && TryParseNumber(m.Groups["n"].Value, out _))
                {
                    countMatch = m;
                    countLine = line;
                }
            }
        }

        if (maxStacks <= 0)
        {
            // 没有「最多叠加 N 层」时不视为满层增益技能（不额外添加幻影 / 腐蚀乘区）
            return SelfBuffInfo.None;
        }

        if (countMatch is not null && TryParseNumber(countMatch.Groups["n"].Value, out double fullStackCount))
        {
            if (countMatch.Groups["sign"].Value == "-")
            {
                fullStackCount = -Math.Abs(fullStackCount);
            }

            sources.Add(new PhantomSource(
                "技能", $"技能 · {skill.Name}", "技能自身", "技能效果", $"Lv.{level}",
                skill.Name, countLine, PhantomSourceKind.Count, fullStackCount, 100, 1));
        }

        double factor = perStackCorrosion > 0
            ? Math.Pow(1 + perStackCorrosion / 100.0, maxStacks)
            : 1.0;
        return new SelfBuffInfo(maxStacks, perStackCorrosion, factor);
    }

    private static PhantomSnapshot Build(string skillName, List<PhantomSource> sources, SelfBuffInfo selfBuff)
    {
        int deterministic = (int)Math.Round(
            sources.Where(s => s.Kind == PhantomSourceKind.Count).Sum(s => s.CountContribution),
            MidpointRounding.AwayFromZero);
        deterministic = Math.Max(0, deterministic);

        double expectedProc = sources.Where(s => s.Kind == PhantomSourceKind.ProcCount).Sum(s => s.CountContribution);
        expectedProc = Math.Max(0, expectedProc);
        double expectedTotal = deterministic + expectedProc;

        double damageFactor = 1.0;
        foreach (PhantomSource src in sources)
        {
            if (src.Kind == PhantomSourceKind.ExtraDamage)
            {
                damageFactor *= Math.Max(0, 1 + src.ExtraDamagePercent / 100.0);
            }
        }

        // 概率来源的期望：对「触发 / 未触发」的未来分布求 E[g(N)]（N 为总幻影数，g(0)=0，g(N)=1+0.3(N−1)）；
        // 仅当固定幻影为 0 时才会出现「未触发 → 无幻影」与期望数量代入公式不同的非线性情况。
        var procs = sources
            .Where(s => s.Kind == PhantomSourceKind.ProcCount)
            .Select(s => (Count: (int)Math.Round(s.Value * s.Multiplier, MidpointRounding.AwayFromZero), Probability: Math.Clamp(s.ProbabilityPercent / 100.0, 0, 1)))
            .Where(p => p.Count != 0 && p.Probability > 0)
            .ToList();

        var distribution = new Dictionary<int, double> { [0] = 1.0 };
        foreach ((int count, double probability) in procs)
        {
            var next = new Dictionary<int, double>();
            foreach ((int current, double weight) in distribution)
            {
                AddWeight(next, current, weight * (1 - probability));
                AddWeight(next, current + count, weight * probability);
            }

            distribution = next;
        }

        double effectiveHits = 0;
        foreach ((int procCount, double weight) in distribution)
        {
            int total = deterministic + procCount;
            double hits = total >= 1
                ? 1 + GameConstants.PhantomSubsequentDamageFactor * (total - 1)
                : 0;
            effectiveHits += weight * hits;
        }

        double singleTargetFactor = 1 + damageFactor * effectiveHits;
        return new PhantomSnapshot(
            true,
            skillName,
            deterministic,
            expectedProc,
            expectedTotal,
            effectiveHits,
            (damageFactor - 1.0) * 100.0,
            damageFactor,
            singleTargetFactor,
            sources,
            selfBuff.Stacks,
            selfBuff.CorrosionPercentPerStack,
            selfBuff.CorrosionFactor);
    }

    private static void AddWeight(Dictionary<int, double> dist, int key, double weight)
    {
        if (weight <= 0)
        {
            return;
        }

        dist[key] = dist.TryGetValue(key, out double existing) ? existing + weight : weight;
    }

    private static bool TryParseCount(string segment, out double count)
    {
        count = 0;
        Match m = CountLineRegex.Match(segment);
        if (!m.Success || !TryParseNumber(m.Groups["n"].Value, out double parsed))
        {
            return false;
        }

        if (m.Groups["sign"].Value == "-")
        {
            parsed = -Math.Abs(parsed);
        }

        count = parsed;
        return true;
    }

    private static bool TryParseProc(string segment, out double count, out double probability)
    {
        count = 0;
        probability = 0;
        Match m = ProcLineRegex.Match(segment);
        if (!m.Success
            || !TryParseNumber(m.Groups["n"].Value, out double parsedCount)
            || !TryParseNumber(m.Groups["p"].Value, out double parsedProbability))
        {
            return false;
        }

        if (m.Groups["sign"].Value == "-")
        {
            parsedCount = -Math.Abs(parsedCount);
        }

        count = parsedCount;
        probability = parsedProbability;
        return true;
    }

    private static bool TryParseExtraDamage(string segment, out double percent)
    {
        percent = 0;
        Match m = ExtraDamageLineRegex.Match(segment);
        if (!m.Success)
        {
            return false;
        }

        string numberText = m.Groups["hi"].Success ? m.Groups["hi"].Value : m.Groups["num"].Value;
        if (!TryParseNumber(numberText, out double parsed))
        {
            return false;
        }

        if (m.Groups["sign"].Value == "-")
        {
            parsed = -Math.Abs(parsed);
        }

        percent = parsed;
        return true;
    }

    private static bool TryParseNumber(string text, out double value)
        => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
           && !double.IsNaN(value) && !double.IsInfinity(value);

    private static IEnumerable<string> SplitSegments(string text)
    {
        foreach (string line in text.Split('\n'))
        {
            foreach (string part in line.Split(" / ", StringSplitOptions.None))
            {
                string trimmed = part.Trim();
                if (trimmed.Length > 0)
                {
                    yield return trimmed;
                }
            }
        }
    }

    private static int PointsMultiplier(string tierBadge)
    {
        if (string.IsNullOrEmpty(tierBadge))
        {
            return 1;
        }

        Match match = TalentPointsBadgePattern.Match(tierBadge);
        if (match.Success
            && int.TryParse(match.Groups["pts"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int points)
            && points > 0)
        {
            return points;
        }

        return 1;
    }

    private readonly record struct SelfBuffInfo(int Stacks, double CorrosionPercentPerStack, double CorrosionFactor)
    {
        public static SelfBuffInfo None => new(0, 0, 1);
    }
}
