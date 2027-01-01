using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Items;

namespace TorchlightBuild.Core.Calculation;

/// <summary>生存值计算中的五种伤害元素类型（护甲规则按是否物理区分，抗性按具体类型区分）。</summary>
public enum SurvivalDamageElement
{
    Physical,
    Fire,
    Cold,
    Lightning,
    Erosion,
}

/// <summary>伤害形式：击中 / 持续（承伤转换只换元素类型，保留原形式）。</summary>
public enum SurvivalDamageForm
{
    Hit,
    Dot,
}

/// <summary>十类伤害中某一类的结算结果。</summary>
public sealed record SurvivalDamageTypeResult(
    SurvivalDamageElement Element,
    SurvivalDamageForm Form,
    string Name,
    double DamageTakenFactor,
    double ReductionPercent,
    string CalculationDescription,
    double EffectiveLifePool);

/// <summary>一条归并缩放后的承伤转换关系（源元素 → 目标元素）。</summary>
public sealed record SurvivalConversionInfo(
    SurvivalDamageElement Source,
    SurvivalDamageElement Target,
    double Ratio,
    double RawTotalPercentBeforeScale,
    string SummaryText);

/// <summary>生存值（十类伤害平均减伤率）计算结果。</summary>
public sealed record SurvivalValueResult(
    double ArmorValue,
    double ArmorPhysReductionPercent,
    double ArmorNonPhysReductionPercent,
    IReadOnlyDictionary<SurvivalDamageElement, double> EffectiveResistanceReductionPercent,
    double GeneralReductionFactor,
    double HitReductionFactor,
    double DotReductionFactor,
    IReadOnlyList<SurvivalDamageTypeResult> Types,
    double AverageHitReductionPercent,
    double AverageDotReductionPercent,
    double AverageDamageTakenFactor,
    double SurvivalValuePercent,
    IReadOnlyList<StatAffixContribution> ReductionContributions,
    IReadOnlyList<StatAffixContribution> ConversionContributions,
    IReadOnlyList<SurvivalConversionInfo> Conversions)
{
    /// <summary>
    /// 受到怪物十类伤害的平均值（%）：以怪物对每类伤害各造成 100% 伤害为基准，十类（物理 / 火焰 / 冰霜 / 闪电 / 腐蚀 × 击中 / 持续）
    /// 承伤系数 D1…D10 的均值 × 100%。没有任何减伤时每类都全额承受 = 100%，减伤越多数值越低；等效平均减伤率 = 100% − 该值（<see cref="SurvivalValuePercent"/>）。
    /// </summary>
    public double AverageDamageTakenPercent => AverageDamageTakenFactor * 100.0;

    /// <summary>
    /// 「承伤」行：一次性受到多少伤害时角色会死亡 = 十类伤害（物理 / 火焰 / 冰霜 / 闪电 / 腐蚀 × 击中 / 持续）一击致死线的平均值。
    /// 每类伤害的一击致死线 X_T = 有效生命池（最终生命 + 最终护盾）÷ 该类承伤系数 D_T（即 <see cref="SurvivalDamageTypeResult.EffectiveLifePool"/>）；
    /// 承伤 =（X1 + … + X10）÷ 10。任一类完全免疫（D_T ≤ 0，X_T = +∞）时平均值记为 +∞（界面显示 ∞）。
    /// </summary>
    public double AverageLethalDamage
    {
        get
        {
            if (Types.Count == 0)
            {
                return 0;
            }

            double sum = 0;
            foreach (SurvivalDamageTypeResult t in Types)
            {
                if (double.IsPositiveInfinity(t.EffectiveLifePool))
                {
                    return double.PositiveInfinity;
                }

                sum += t.EffectiveLifePool;
            }

            return sum / Types.Count;
        }
    }

    public SurvivalDamageTypeResult TypeOf(SurvivalDamageElement element, SurvivalDamageForm form)
        => Types.First(t => t.Element == element && t.Form == form);
}

/// <summary>
/// 生存值计算（生存 = 受到怪物十类伤害的平均值% =（D1 + … + D10）÷ 10 × 100%；等效平均减伤率 = 100% − 该值）：
/// <list type="bullet">
///   <item>敌人等级固定取最大 = 90；护甲原始减伤率 = A ÷ (0.9A + 3000 + 300×90) = A ÷ (0.9A + 30000)。</item>
///   <item>物理护甲减伤 = Min(80%, R护甲)；非物理护甲减伤 = Min(80%, 0.6×R护甲)（先乘 60% 再封顶 80%）；击中伤害才计护甲，持续伤害完全不吃护甲。</item>
///   <item>所有非物理伤害计抗性：抗性多少就是减伤多少，最高 90%（负抗性不封底，按实际放大承伤）；物理伤害不计抗性。</item>
///   <item>减少伤害 / 减少击中伤害 / 减少持续伤害各自独立乘算，同类多条词缀也相乘（取负向承伤词缀的减伤百分点）；防御值只影响护甲/闪避/护盾数值，不直接进公式。</item>
///   <item>承伤转换：仅统计带「受到」的「…受到 A 伤害 X% 转化为 B 伤害」词缀（无「受到」属于输出转换，不计入）。源按列表/元素展开，随机元素目标均分给火/冰/电各 1/3；
///   同一源多转换比例直接相加，超过 100% 等比缩放至合计 100%；只转换一次不连锁；转换后保留原击中/持续形式并使用目标类型的减伤（护甲/抗性）。</item>
/// </list>
/// </summary>
public static class SurvivalValueCalculator
{
    /// <summary>生存值护甲公式固定使用的敌人等级（最大敌人等级）。</summary>
    public const int DefaultEnemyLevel = 90;

    /// <summary>抗性减伤上限（百分点）。</summary>
    public const double ResistanceCapPercent = 90.0;

    public const string FormulaHint =
        "承伤（一次性受到多少伤害时角色会死亡）= 十类一击致死线的平均值 =（X1 + … + X10）÷ 10。每类伤害的一击致死线 X_T = 有效生命池（最终生命 + 最终护盾）÷ 该类承伤系数 D_T：怪物一次性造成 X_T 点该类型（减伤前）伤害时，承受 X_T × D_T = 有效生命池，角色死亡；D_T ≤ 0（完全免疫）时 X_T = ∞。十类 = 物理 / 火焰 / 冰霜 / 闪电 / 腐蚀 × 击中 / 持续，D 为经承伤转换分流后的承伤系数：未转换部分按原类型减伤，转换部分按目标元素类型的护甲/抗性减伤（保留原击中/持续形式）。护甲减伤率 = 护甲 ÷ (0.9×护甲 + 30000)（敌人等级 90）：物理击中直接取值并封顶 80%，非物理伤害先乘 60% 再封顶 80%；抗性减伤 = Min(90%, 对应抗性合计)（持续伤害不吃护甲，物理伤害不吃抗性）。减少伤害 / 减少击中伤害 / 减少持续伤害各自按 Π(1 − 减伤词缀%÷100) 独立相乘；格挡近似：物理击中按 1 − 攻击格挡率 × 格挡比例、元素击中按 1 − 法术格挡率 × 格挡比例折算期望承伤，持续伤害不吃格挡。只计带「受到」的承伤转换，同类源转换比例相加（>100% 等比缩放），随机元素均分火/冰/电，转换一次不连锁。等效平均减伤率 = 1 −（D1 + … + D10）÷ 10，受到怪物十类伤害的平均值 =（D1 + … + D10）÷ 10 × 100%。明细上方以两行五列小方块列出十类伤害各自的一击致死线 X_T，下方列表为关联词缀来源。";

    private const string NumAlternation =
        @"(?:\(\s*(?<lo>[+-]?\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>[+-]?\d+(?:\.\d+)?)\s*\)|(?<num>[+-]?\d+(?:\.\d+)?))";

    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    private static readonly Regex TalentPointsBadgePattern = new(
        @"^\s*(?<pts>\d+)\s*/\s*\d+\s*点",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        RegexTimeout);

    private static readonly Regex GeneralReductionPattern = BuildReductionPattern(@"受到的伤害");
    private static readonly Regex HitReductionPattern = BuildReductionPattern(@"受到(?:的)?击中伤害");
    private static readonly Regex DotReductionPattern = BuildReductionPattern(@"受到的持续伤害");

    /// <summary>「来自被诅咒敌人的伤害额外 -N%」：条件承伤词缀（拥有诅咒来源时生效）。</summary>
    private static readonly Regex CursedEnemyDamageTakenRegex = new(
        @"来自被诅咒敌人的伤害额外\s*(?<v>[+-]?\d+(?:\.\d+)?)\s*%",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private const string ElementWords = @"(?:物理|火焰|冰冷|冰霜|闪电|腐蚀|元素)";
    private const string TargetWords = @"(?:随机元素|物理|火焰|冰冷|冰霜|闪电|腐蚀|元素)";

    private static readonly Regex ConversionPattern = new(
        @"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*%\s*受到(?:的)?(?<src>" + ElementWords + @"(?:[和与、]" + ElementWords + @")*)伤害\s*转(?:化|换)为\s*(?<dst>" + TargetWords + @"(?:[和与、]" + TargetWords + @")*)伤害(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        RegexTimeout);

    public static SurvivalValueResult Calculate(
        double armorValue,
        ResistanceCalculationResult resistances,
        BuildAffixList affixList,
        double effectiveLifePool = 0,
        BlessingSnapshot? blessings = null,
        IReadOnlyList<StatAffixContribution>? traitReduction = null,
        BlockStats? block = null,
        StatusDamageProfile? statuses = null,
        LayerStateSnapshot? layerStates = null,
        bool hasCurseSource = false)
    {
        ArgumentNullException.ThrowIfNull(resistances);
        ArgumentNullException.ThrowIfNull(affixList);

        double armor = armorValue > 0 && !double.IsNaN(armorValue) ? armorValue : 0;
        double armorRaw = ArmorFormula.PlayerReduction(armor, DefaultEnemyLevel);
        double armorPhysPct = Math.Min(armorRaw, GameConstants.ArmorDamageReductionCap) * 100.0;
        double armorNonPhysEffectiveness = CoreTalentRules.ArmorNonPhysicalEffectiveness(affixList);
        double armorNonPhysPct = Math.Min(armorRaw * armorNonPhysEffectiveness, GameConstants.ArmorDamageReductionCap) * 100.0;

        var resPct = new Dictionary<SurvivalDamageElement, double>
        {
            [SurvivalDamageElement.Physical] = 0,
            [SurvivalDamageElement.Fire] = ClampResist(resistances.Fire.ValueTotal),
            [SurvivalDamageElement.Cold] = ClampResist(resistances.Cold.ValueTotal),
            [SurvivalDamageElement.Lightning] = ClampResist(resistances.Lightning.ValueTotal),
            [SurvivalDamageElement.Erosion] = ClampResist(resistances.Erosion.ValueTotal),
        };

        double mAll = 1.0;
        double mHit = 1.0;
        double mDot = 1.0;
        var reductionContributions = new List<StatAffixContribution>();
        var conversionContributions = new List<StatAffixContribution>();

        // rawFlows[sourceElement][targetElement] = 缩放前累计转换比例（小数）
        var rawFlows = new Dictionary<SurvivalDamageElement, Dictionary<SurvivalDamageElement, double>>();
        var conversionTexts = new Dictionary<(SurvivalDamageElement Source, SurvivalDamageElement Target), List<string>>();

        foreach (BuildAffixGroup group in affixList.Groups)
        {
            foreach (BuildAffixLine line in group.Lines)
            {
                if (line.IsEmpty || !line.IncludeInCalculation || string.IsNullOrWhiteSpace(line.EffectiveCalculationText))
                {
                    continue;
                }

                int mult = PointsMultiplier(line.TierBadge);
                foreach (string rawLine in line.EffectiveCalculationText.Split('\n'))
                {
                    string segment = rawLine.Trim();
                    if (segment.Length == 0)
                    {
                        continue;
                    }

                    CollectReduction(segment, GeneralReductionPattern, group, line, mult, "减少伤害", reductionContributions,
                        ref mAll, (oldV, add) => oldV * (1 - add / 100.0));
                    CollectReduction(segment, HitReductionPattern, group, line, mult, "减少击中", reductionContributions,
                        ref mHit, (oldV, add) => oldV * (1 - add / 100.0));
                    CollectReduction(segment, DotReductionPattern, group, line, mult, "减少持续", reductionContributions,
                        ref mDot, (oldV, add) => oldV * (1 - add / 100.0));

                    CollectConversions(segment, group, line, mult, conversionContributions, rawFlows, conversionTexts);
                }
            }
        }

        // 构造缩放后的转换分流表与展示摘要（只转换一次，不连锁）
        var flows = new Dictionary<SurvivalDamageElement, List<(SurvivalDamageElement Target, double P)>>();
        var remainRatio = new Dictionary<SurvivalDamageElement, double>();
        var conversionInfos = new List<SurvivalConversionInfo>();
        foreach (SurvivalDamageElement source in Enum.GetValues<SurvivalDamageElement>())
        {
            List<(SurvivalDamageElement Target, double P)> list = new();
            if (rawFlows.TryGetValue(source, out var dict) && dict.Count > 0)
            {
                double sum = dict.Values.Sum();
                double scale = sum > 1.0 ? 1.0 / sum : 1.0;
                foreach ((SurvivalDamageElement target, double p) in dict.OrderBy(kv => (int)kv.Key).Select(kv => (kv.Key, kv.Value)))
                {
                    double scaled = p * scale;
                    if (scaled <= 0)
                    {
                        continue;
                    }
                    list.Add((target, scaled));
                    string srcName = ElementName(source);
                    string dstName = ElementName(target);
                    string sumText = conversionTexts.TryGetValue((source, target), out var tl) ? string.Join("；", tl.Distinct()) : "";
                    string scaleNote = sum > 1.0 ? $"（该源总比例 {Num(sum * 100)}% > 100%，已等比缩放）" : "";
                    conversionInfos.Add(new SurvivalConversionInfo(
                        source, target, scaled, sum * 100.0,
                        $"{srcName} → {dstName}：{Num(scaled * 100)}%{scaleNote}（{sumText}）"));
                }
                double used = list.Sum(x => x.P);
                remainRatio[source] = Math.Max(0.0, 1.0 - used);
            }
            else
            {
                remainRatio[source] = 1.0;
            }
            flows[source] = list;
        }

        // 坚韧祝福基础效果：每层额外 -4% 受到的伤害（叠乘），作为通用减伤乘区独立因子并入 mAll
        if (blessings is { IsTenacityEnabled: true, TenacityStacks: > 0 })
        {
            mAll *= blessings.TenacityDamageTakenFactor;
            reductionContributions.Add(new StatAffixContribution(
                "配置项", "自身祝福", "祝福", "坚韧祝福", $"{blessings.TenacityStacks} 层", "坚韧祝福",
                $"每层额外 -{GameConstants.TenacityBlessingDamageReductionPerStackPercent}% 受到的伤害（叠乘）× {blessings.TenacityStacks} 层，承伤系数 0.96^{blessings.TenacityStacks}",
                StatAffixContributionKind.Reduction, blessings.TenacityDamageReductionPercent, 1, CustomLabel: "祝福"));
        }

        // 英雄特性提供的通用减伤（如药香师「甘草前调 · 韧苔」）：独立乘区并入 mAll
        if (traitReduction is { Count: > 0 })
        {
            foreach (StatAffixContribution c in traitReduction)
            {
                mAll *= Math.Max(0.0, 1.0 - c.TotalValue / 100.0);
            }

            reductionContributions.AddRange(traitReduction);
        }

        // 角色防御类状态（刚猛 -3% 受到伤害、迷踪 25% 几率避免伤害、屏障吸收 50% 击中伤害）：独立承伤乘区
        if (statuses is not null && (Math.Abs(statuses.AllTakenFactor - 1.0) > 1e-9 || Math.Abs(statuses.HitTakenFactor - 1.0) > 1e-9))
        {
            double allReduction = (1.0 - statuses.AllTakenFactor) * 100.0;
            double hitReduction = (1.0 - statuses.HitTakenFactor) * 100.0;
            mAll *= statuses.AllTakenFactor;
            mHit *= statuses.HitTakenFactor;
            if (allReduction > 1e-9)
            {
                reductionContributions.Add(new StatAffixContribution(
                    "配置项", "角色状态", "状态", "刚猛 / 迷踪", "满层", "角色状态减伤",
                    $"刚猛额外 -{GameConstants.FerocityDamageTakenReductionPercent}% 受到伤害与迷踪满值 {GameConstants.BlurAvoidDamagePerPointPercent * GameConstants.BlurMaxPoints}% 几率避免伤害折算承伤系数 ×{statuses.AllTakenFactor.ToString("0.####", CultureInfo.InvariantCulture)}",
                    StatAffixContributionKind.Reduction, allReduction, 1, CustomLabel: "状态"));
            }

            if (hitReduction > 1e-9)
            {
                reductionContributions.Add(new StatAffixContribution(
                    "配置项", "角色状态", "状态", StatusSnapshot.Barrier, "满层", StatusSnapshot.Barrier,
                    $"屏障吸收受到击中伤害（基础 {GameConstants.BarrierHitDamageAbsorptionPercent}% × 实际吸收效果），承伤系数 ×{statuses.HitTakenFactor.ToString("0.####", CultureInfo.InvariantCulture)}",
                    StatAffixContributionKind.Reduction, hitReduction, 1, CustomLabel: "状态"));
            }
        }

        // 新状态（2027-01-01）：入定「额外 -5% 受到伤害/层（加算）」、王权「额外 -1% 受到伤害/层（加算）」并入通用承伤乘区 mAll；
        // 樊笼「额外 -7% 受到的持续伤害/层（叠乘 ×0.93^层数）」并入持续承伤乘区 mDot。
        if (layerStates is not null && layerStates != LayerStateSnapshot.None)
        {
            if (layerStates.MeditationTakenFactor < 1)
            {
                mAll *= layerStates.MeditationTakenFactor;
                reductionContributions.Add(new StatAffixContribution(
                    "配置项", "入定", "状态", $"{layerStates.MeditationEffectiveStacks} 层", $"上限 {LayerStateSnapshot.MeditationCap} 层", "入定",
                    $"每层额外 -{LayerStateSnapshot.MeditationTakenReductionPerStackPercent:0.##}% 受到伤害（加算）× {layerStates.MeditationEffectiveStacks} 层，承伤系数 ×{layerStates.MeditationTakenFactor.ToString("0.####", CultureInfo.InvariantCulture)}",
                    StatAffixContributionKind.Reduction, (1 - layerStates.MeditationTakenFactor) * 100, 1, CustomLabel: "状态"));
            }

            if (layerStates.SovereigntyTakenFactor < 1)
            {
                mAll *= layerStates.SovereigntyTakenFactor;
                reductionContributions.Add(new StatAffixContribution(
                    "配置项", "王权", "状态", $"{layerStates.SovereigntyEffectiveStacks} 层", $"上限 {LayerStateSnapshot.SovereigntyCap} 层", "王权",
                    $"每层额外 -{LayerStateSnapshot.SovereigntyTakenReductionPerStackPercent:0.##}% 受到伤害（加算）× {layerStates.SovereigntyEffectiveStacks} 层，承伤系数 ×{layerStates.SovereigntyTakenFactor.ToString("0.####", CultureInfo.InvariantCulture)}",
                    StatAffixContributionKind.Reduction, (1 - layerStates.SovereigntyTakenFactor) * 100, 1, CustomLabel: "状态"));
            }

            if (layerStates.CageDotTakenFactor < 1)
            {
                mDot *= layerStates.CageDotTakenFactor;
                reductionContributions.Add(new StatAffixContribution(
                    "配置项", "樊笼", "状态", $"{layerStates.CageEffectiveStacks} 层", $"上限 {LayerStateSnapshot.CageCap} 层", "樊笼",
                    $"每层额外 -{LayerStateSnapshot.CageDotTakenReductionPerStackPercent:0.##}% 受到的持续伤害（叠乘）× {layerStates.CageEffectiveStacks} 层，持续承伤系数 ×{layerStates.CageDotTakenFactor.ToString("0.####", CultureInfo.InvariantCulture)}",
                    StatAffixContributionKind.Reduction, (1 - layerStates.CageDotTakenFactor) * 100, 1, CustomLabel: "状态"));
            }
        }

        // 「来自被诅咒敌人的伤害额外 -N%」（2027-01-01，巫神视界）：拥有诅咒来源时作为额外承伤乘区并入 mAll。
        if (hasCurseSource)
        {
            foreach (BuildAffixGroup group in affixList.Groups)
            {
                if (BuildAffixListBuilder.IsHeroTraitGroup(group)) continue;
                foreach (BuildAffixLine line in group.Lines)
                {
                    if (line.IsEmpty || !line.IncludeInCalculation || string.IsNullOrWhiteSpace(line.EffectiveCalculationText)) continue;
                    if (!line.EffectiveCalculationText.Contains("来自被诅咒", StringComparison.Ordinal)) continue;
                    foreach (Match m in CursedEnemyDamageTakenRegex.Matches(line.EffectiveCalculationText))
                    {
                        double val = double.Parse(m.Groups["v"].Value, NumberStyles.Float, CultureInfo.InvariantCulture);
                        if (val >= 0) continue;
                        double reduction = Math.Abs(val) * PointsMultiplier(line.TierBadge);
                        mAll *= Math.Max(0, 1 - reduction / 100.0);
                        reductionContributions.Add(new StatAffixContribution(
                            group.SourceTab, group.ItemTitle, group.SourceBadge, line.SlotLabel, line.TierBadge, line.Name,
                            line.Text, StatAffixContributionKind.Reduction, reduction, 1, "来自被诅咒敌人"));
                    }
                }
            }
        }

        double attackBlockFactor = block?.AttackDamageFactor ?? 1.0;
        double spellBlockFactor = block?.SpellDamageFactor ?? 1.0;
        var results = new List<SurvivalDamageTypeResult>();
        foreach (SurvivalDamageForm form in new[] { SurvivalDamageForm.Hit, SurvivalDamageForm.Dot })
        {
            foreach (SurvivalDamageElement source in Enum.GetValues<SurvivalDamageElement>())
            {
                results.Add(EvaluateType(source, form, remainRatio[source], flows[source],
                    armorPhysPct / 100.0, armorNonPhysPct / 100.0, resPct, mAll, mHit, mDot, effectiveLifePool,
                    attackBlockFactor, spellBlockFactor));
            }
        }

        double avgHit = results.Where(r => r.Form == SurvivalDamageForm.Hit).Average(r => r.ReductionPercent);
        double avgDot = results.Where(r => r.Form == SurvivalDamageForm.Dot).Average(r => r.ReductionPercent);
        double avgTaken = results.Average(r => r.DamageTakenFactor);
        double survivalValue = (1.0 - avgTaken) * 100.0;

        return new SurvivalValueResult(
            armor, armorPhysPct, armorNonPhysPct, resPct, mAll, mHit, mDot,
            results, avgHit, avgDot, avgTaken, survivalValue,
            reductionContributions, conversionContributions, conversionInfos);
    }

    private static SurvivalDamageTypeResult EvaluateType(
        SurvivalDamageElement source,
        SurvivalDamageForm form,
        double remainP,
        List<(SurvivalDamageElement Target, double P)> targets,
        double armorPhys,
        double armorNonPhys,
        Dictionary<SurvivalDamageElement, double> resPct,
        double mAll,
        double mHit,
        double mDot,
        double effectiveLifePool,
        double attackBlockFactor,
        double spellBlockFactor)
    {
        string srcName = FullTypeName(source, form);
        string formName = form == SurvivalDamageForm.Hit ? "击中" : "持续";
        double formFactor = form == SurvivalDamageForm.Hit ? mHit : mDot;

        double UnitFactor(SurvivalDamageElement e)
        {
            double baseFactor = e == SurvivalDamageElement.Physical
                ? (form == SurvivalDamageForm.Hit ? 1.0 - armorPhys : 1.0)
                : (form == SurvivalDamageForm.Hit ? (1.0 - armorNonPhys) * (1.0 - resPct[e] / 100.0) : 1.0 - resPct[e] / 100.0);
            if (form == SurvivalDamageForm.Hit)
            {
                baseFactor *= e == SurvivalDamageElement.Physical ? attackBlockFactor : spellBlockFactor;
            }

            return baseFactor * mAll * formFactor;
        }

        double UnitElementFactor(SurvivalDamageElement e)
        {
            return e == SurvivalDamageElement.Physical
                ? (form == SurvivalDamageForm.Hit ? 1.0 - armorPhys : 1.0)
                : (form == SurvivalDamageForm.Hit ? (1.0 - armorNonPhys) * (1.0 - resPct[e] / 100.0) : 1.0 - resPct[e] / 100.0);
        }

        double d = remainP * UnitFactor(source) + targets.Sum(x => x.P * UnitFactor(x.Target));
        double reductionPct = (1.0 - d) * 100.0;

        string desc;
        if (targets.Count == 0)
        {
            string baseDesc = source == SurvivalDamageElement.Physical
                ? form == SurvivalDamageForm.Hit
                    ? $"物理击中：护甲减伤 {Pct(armorPhys * 100)}%"
                    : "物理持续：不吃护甲与抗性"
                : form == SurvivalDamageForm.Hit
                    ? $"{ElementName(source)}击中：非物理护甲减伤 {Pct(armorNonPhys * 100)}% + {ElementName(source)}抗性减伤 {Num(resPct[source])}%"
                    : $"{ElementName(source)}持续：不吃护甲，{ElementName(source)}抗性减伤 {Num(resPct[source])}%";
            desc = $"{baseDesc}；减少伤害乘区 ×{Factor(mAll)}、减少{formName}乘区 ×{Factor(formFactor)} → 承伤系数 {Factor(d)}，减伤率 {Pct(reductionPct)}%";
        }
        else
        {
            var sb = new StringBuilder();
            sb.Append(srcName).Append("分流（保留").Append(formName).Append("形式）：");
            var parts = new List<string>();
            if (remainP > 1e-9)
            {
                parts.Add($"剩余 {Num(remainP * 100)}% 按{ElementName(source)}结算（承伤 {Factor(UnitElementFactor(source))}）");
            }
            foreach ((SurvivalDamageElement target, double p) in targets)
            {
                parts.Add($"{Num(p * 100)}% 转{ElementName(target)}（用{ElementName(target)}的护甲/抗性减伤，承伤 {Factor(UnitElementFactor(target))}）");
            }
            sb.Append(string.Join(" + ", parts));
            sb.Append("；各分流加总后再统一乘减少伤害乘区 ×").Append(Factor(mAll)).Append("、减少").Append(formName).Append("乘区 ×").Append(Factor(formFactor));
            sb.Append(" → 承伤系数 ").Append(Factor(d)).Append("，减伤率 ").Append(Pct(reductionPct)).Append('%');
            desc = sb.ToString();
        }

        double ehp = d > 1e-9 ? effectiveLifePool / d : double.PositiveInfinity;
        return new SurvivalDamageTypeResult(source, form, srcName, d, reductionPct, desc, ehp);
    }

    private static void CollectReduction(
        string segment,
        Regex regex,
        BuildAffixGroup group,
        BuildAffixLine line,
        int mult,
        string badge,
        List<StatAffixContribution> sink,
        ref double factor,
        Func<double, double, double> combine)
    {
        foreach (Match m in regex.Matches(segment))
        {
            if (!TryGetSignedValue(segment, m, out double raw) || raw >= 0)
            {
                continue;
            }

            if (IsExcludedClause(segment, m, "敌人", "目标", "召唤物", "魔灵", "宠物", "转化", "转换", "转移"))
            {
                continue;
            }

            double pct = -raw;
            double contribution = pct * mult;
            double nextFactor = combine(factor, contribution);
            factor = Math.Max(0.0, nextFactor);
            sink.Add(new StatAffixContribution(
                group.SourceTab, group.ItemTitle, group.SourceBadge, line.SlotLabel, line.TierBadge,
                line.Name, line.Text, StatAffixContributionKind.Reduction, pct, mult, badge));
        }
    }

    private static void CollectConversions(
        string segment,
        BuildAffixGroup group,
        BuildAffixLine line,
        int mult,
        List<StatAffixContribution> sink,
        Dictionary<SurvivalDamageElement, Dictionary<SurvivalDamageElement, double>> rawFlows,
        Dictionary<(SurvivalDamageElement Source, SurvivalDamageElement Target), List<string>> texts)
    {
        foreach (Match m in ConversionPattern.Matches(segment))
        {
            if (IsExcludedClause(segment, m, "该技能", "敌人", "目标", "召唤物", "魔灵", "宠物"))
            {
                continue;
            }

            string numText = m.Groups["num"].Success ? m.Groups["num"].Value : m.Groups["hi"].Value;
            if (!double.TryParse(m.Groups["hi"].Success ? m.Groups["hi"].Value : numText,
                    NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || value <= 0 || double.IsNaN(value))
            {
                continue;
            }

            value *= mult;
            List<SurvivalDamageElement> sources = ExpandElements(m.Groups["src"].Value);
            List<(SurvivalDamageElement Target, double Share)> dstTargets = ExpandTargets(m.Groups["dst"].Value);
            if (sources.Count == 0 || dstTargets.Count == 0)
            {
                continue;
            }

            foreach (SurvivalDamageElement source in sources)
            {
                if (!rawFlows.TryGetValue(source, out var map))
                {
                    map = new Dictionary<SurvivalDamageElement, double>();
                    rawFlows[source] = map;
                }
                foreach ((SurvivalDamageElement target, double share) in dstTargets)
                {
                    map[target] = map.GetValueOrDefault(target) + value / 100.0 * share;
                    var key = (source, target);
                    if (!texts.TryGetValue(key, out var list))
                    {
                        list = new List<string>();
                        texts[key] = list;
                    }
                    list.Add($"{group.ItemTitle}「{segment}」");
                }
            }

            sink.Add(new StatAffixContribution(
                group.SourceTab, group.ItemTitle, group.SourceBadge, line.SlotLabel, line.TierBadge,
                line.Name, line.Text, StatAffixContributionKind.Percent, value, 1, "承伤转换"));
        }
    }

    private static List<SurvivalDamageElement> ExpandElements(string text)
    {
        var list = new List<SurvivalDamageElement>();
        bool elemental = text.Contains("元素", StringComparison.Ordinal);
        if (text.Contains("物理", StringComparison.Ordinal)) list.Add(SurvivalDamageElement.Physical);
        if (elemental || text.Contains("火焰", StringComparison.Ordinal)) list.Add(SurvivalDamageElement.Fire);
        if (elemental || text.Contains("冰冷", StringComparison.Ordinal) || text.Contains("冰霜", StringComparison.Ordinal)) list.Add(SurvivalDamageElement.Cold);
        if (elemental || text.Contains("闪电", StringComparison.Ordinal)) list.Add(SurvivalDamageElement.Lightning);
        if (text.Contains("腐蚀", StringComparison.Ordinal)) list.Add(SurvivalDamageElement.Erosion);
        return list;
    }

    private static List<(SurvivalDamageElement Target, double Share)> ExpandTargets(string text)
    {
        if (text.Contains("随机元素", StringComparison.Ordinal))
        {
            return new List<(SurvivalDamageElement, double)>
            {
                (SurvivalDamageElement.Fire, 1.0 / 3.0),
                (SurvivalDamageElement.Cold, 1.0 / 3.0),
                (SurvivalDamageElement.Lightning, 1.0 / 3.0),
            };
        }

        List<SurvivalDamageElement> elements = ExpandElements(text);
        if (elements.Count == 0)
        {
            return new List<(SurvivalDamageElement, double)>();
        }
        double share = 1.0 / elements.Count;
        return elements.Select(e => (e, share)).ToList();
    }

    private static Regex BuildReductionPattern(string label)
        => new(@"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%)\s*(?<label>" + label + @")(?![\u4e00-\u9fff])",
            RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static double ClampResist(double value)
        => double.IsNaN(value) || double.IsInfinity(value) ? 0 : Math.Min(ResistanceCapPercent, value);

    private static int PointsMultiplier(string tierBadge)
    {
        if (string.IsNullOrEmpty(tierBadge))
        {
            return 1;
        }
        Match match = TalentPointsBadgePattern.Match(tierBadge);
        return match.Success && int.TryParse(match.Groups["pts"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int pts) && pts > 0
            ? pts
            : 1;
    }

    private static bool TryGetSignedValue(string segment, Match match, out double value)
    {
        value = 0;
        string numText = match.Groups["num"].Success ? match.Groups["num"].Value : match.Groups["hi"].Value;
        string loText = match.Groups["lo"].Success ? match.Groups["lo"].Value : numText;
        bool hasExplicitSign = numText.StartsWith('+') || numText.StartsWith('-')
            || loText.StartsWith('+') || loText.StartsWith('-')
            || match.Groups["outer"].Success;

        if (!hasExplicitSign)
        {
            string before = segment[..match.Index].TrimEnd();
            int lastSep = LastSeparatorIndex(before);
            string clauseBefore = (lastSep >= 0 ? before[(lastSep + 1)..] : before).Trim();
            if (clauseBefore.Length != 0 && !clauseBefore.EndsWith("额外", StringComparison.Ordinal))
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

        if (match.Groups["outer"].Value == "-" && !numberString.StartsWith('-'))
        {
            value = -Math.Abs(value);
        }
        return true;
    }

    private static bool IsExcludedClause(string segment, Match? match, params string[] keywords)
    {
        string before = match is null ? segment : segment[..match.Index];
        int sep = LastSeparatorIndex(before);
        string clause = sep >= 0 ? before[(sep + 1)..] : before;
        // match 为 null 时检查整句前缀（用于快速跳过）
        foreach (string kw in keywords)
        {
            if (clause.Contains(kw, StringComparison.Ordinal))
            {
                return true;
            }
        }
        return false;
    }

    private static int LastSeparatorIndex(string text)
        => text.LastIndexOfAny(new[] { '，', ',', '；', ';', '。' });

    public static string ElementName(SurvivalDamageElement element) => element switch
    {
        SurvivalDamageElement.Physical => "物理",
        SurvivalDamageElement.Fire => "火焰",
        SurvivalDamageElement.Cold => "冰霜",
        SurvivalDamageElement.Lightning => "闪电",
        SurvivalDamageElement.Erosion => "腐蚀",
        _ => element.ToString(),
    };

    public static string FullTypeName(SurvivalDamageElement element, SurvivalDamageForm form)
        => ElementName(element) + (form == SurvivalDamageForm.Hit ? "击中伤害" : "持续伤害");

    private static string Num(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    private static string Pct(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    private static string Factor(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);
}
