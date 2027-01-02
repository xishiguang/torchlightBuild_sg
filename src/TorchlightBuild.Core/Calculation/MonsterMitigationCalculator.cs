using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Items;

namespace TorchlightBuild.Core.Calculation;

/// <summary>怪物属性（配置项）与穿透词缀结算后的对怪减伤结果。五元素索引沿用 <see cref="BasicFlatElements"/>（0 物理、1 火、2 冰、3 电、4 腐蚀）。</summary>
public sealed record MonsterMitigationResult(
    double MonsterArmor,
    double RawArmorReductionPercent,
    double ArmorPenetrationPercent,
    double PhysicalArmorReductionPercent,
    double NonPhysicalArmorReductionPercent,
    double MonsterResistancePercent,
    IReadOnlyList<double> ResistancePenetrationPercents,
    IReadOnlyList<double> EffectiveResistancePercents,
    IReadOnlyList<double> DamageTakenFactors,
    IReadOnlyList<StatAffixContribution> ArmorPenetrationContributions,
    IReadOnlyList<IReadOnlyList<StatAffixContribution>> ResistancePenetrationContributions)
{
    public double PhysicalTakenFactor => DamageTakenFactors[BasicFlatElements.Physical];

    public double PhysicalEffectiveArmorReductionPercent => PhysicalArmorReductionPercent;

    public double NonPhysicalEffectiveArmorReductionPercent => NonPhysicalArmorReductionPercent;
}

/// <summary>
/// 对怪减伤结算（配置项怪物护甲 / 抗性 + 角色词缀中的护甲减伤穿透与抗性穿透）：
/// <list type="bullet">
///   <item>怪物原始护甲减伤 = min(80%, 怪物护甲 ÷ (0.9×怪物护甲 + 30000))（默认 27273 → 50%）；非物理伤害原始减伤先乘 60% 再扣护甲减伤穿透。</item>
///   <item>护甲减伤穿透（百分点相加，乘天赋点数）直接从护甲减伤比例扣除，<b>可扣到负值</b>（负减伤放大承伤）。</item>
///   <item>抗性穿透从怪物配置抗性中扣除对应元素点数（元素和腐蚀穿透作用于火/冰/电/腐蚀，元素穿透作用于火/冰/电，火/冰/电/腐蚀各自穿透只作用于对应系；区间取上限、乘天赋点数、排除召唤物等归属），可降到负抗性。</item>
///   <item>承伤倍率（击中口径）：物理 = max(0, 1 − 穿透后物理护甲减伤%)；非物理 = max(0, (1 − 穿透后非物理护甲减伤%) × (1 − 穿透后抗性%/100))。</item>
/// </list>
/// </summary>
public static class MonsterMitigationCalculator
{
    private const string NumAlternation =
        @"(?:\(\s*(?<lo>[+-]?\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>[+-]?\d+(?:\.\d+)?)\s*\)|(?<num>[+-]?\d+(?:\.\d+)?))";

    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    private static readonly Regex TalentPointsBadgePattern = new(
        @"^\s*(?<pts>\d+)\s*/\s*\d+\s*点",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex PenAfterPercentPattern = new(
        @"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*%\s*(?<label>元素和腐蚀抗性穿透|元素抗性穿透|元素穿透|火焰抗性穿透|火焰穿透|冰冷抗性穿透|冰冷穿透|冰霜穿透|闪电抗性穿透|闪电穿透|腐蚀抗性穿透|腐蚀穿透|护甲减伤穿透)(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>「12 米内敌人元素抗性 +(10-15)%」「敌人所有抗性 +N%」等直接改写敌人抗性的词缀。</summary>
    private static readonly Regex EnemyResistanceBonusRegex = new(
        @"敌人(?<label>元素和腐蚀|元素|火焰|冰冷|冰霜|闪电|腐蚀|所有)抗性\s*(?<sign>[+-])?\s*" + NumAlternation + @"\s*%",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>「敌人加剧值达到上限时，-10% 所有抗性」：默认敌人加剧值满，按减少所有元素抗性计入（负值放大承伤）。</summary>
    private static readonly Regex EnemyAllResistancePenaltyRegex = new(
        @"敌人加剧值达到上限时\s*[，,]\s*(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*%\s*所有抗性",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>「被点燃的敌人额外提高 N% 火焰抗性」（2027-01-01）：敌人被点燃时提高其火焰抗性。</summary>
    private static readonly Regex IgnitedEnemyFireResistanceRegex = new(
        @"被点燃的敌人额外提高\s*(?<outer>[+-])?\s*" + NumAlternation + @"\s*%\s*火焰抗性",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>「轰炸技能击中时，使敌人 -N% 元素抗性，上限 K 层，持续 S 秒」（2027-01-01）：持有时默认满层。</summary>
    private static readonly Regex BombardElementResistanceRegex = new(
        @"轰炸技能击中时[，,]\s*使敌人\s*(?<sign>[+-])?\s*(?<num>\d+(?:\.\d+)?)\s*%\s*元素抗性[，,]\s*上限\s*(?<cap>(?:\(\s*(?<capLo>\d+)\s*[-~–—]\s*(?<capHi>\d+)\s*\)|(?<capNum>\d+)))\s*层",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex PenBeforePercentPattern = new(
        @"伤害穿透\s*(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*%\s*(?<label>元素和腐蚀|元素|火焰|冰冷|冰霜|闪电|腐蚀)\s*抗性",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly char[] ClauseSeparators = { '，', ',', '；', ';', '\n' };

    public static MonsterMitigationResult Calculate(
        BuildAffixList list, double monsterArmor, double monsterResistancePercent, BlessingSnapshot? blessings = null, bool summonMode = false,
        StatusConfig? statuses = null, bool isBombardSkill = false,
        HeroTraitEffects? traitEffects = null, bool isMonsterFrostbitten = false)
    {
        ArgumentNullException.ThrowIfNull(list);

        BlessingCaps? blessingCaps = BlessingSegmentEvaluator.ResolveCaps(list, blessings);

        double armor = double.IsNaN(monsterArmor) || double.IsInfinity(monsterArmor) ? GameConstants.DefaultMonsterArmor : Math.Max(0, monsterArmor);
        double baseRes = double.IsNaN(monsterResistancePercent) || double.IsInfinity(monsterResistancePercent)
            ? GameConstants.DefaultMonsterResistancePercent
            : monsterResistancePercent;

        var armorPenContribs = new List<StatAffixContribution>();
        var resPenContribs = new List<StatAffixContribution>[BasicFlatElements.Count];
        for (int i = 0; i < resPenContribs.Length; i++)
        {
            resPenContribs[i] = new List<StatAffixContribution>();
        }

        foreach (BuildAffixGroup group in list.Groups)
        {
            if (BuildAffixListBuilder.IsHeroTraitGroup(group))
            {
                continue;
            }

            foreach (BuildAffixLine line in group.Lines)
            {
                if (line.IsEmpty || !line.IncludeInCalculation || string.IsNullOrWhiteSpace(line.EffectiveCalculationText) || !line.EffectiveCalculationText.Contains("穿透", StringComparison.Ordinal))
                {
                    continue;
                }

                int points = PointsMultiplier(line.TierBadge);
                foreach (string rawLine in line.EffectiveCalculationText.Split('\n'))
                {
                    string segment = rawLine.Trim();
                    if (!segment.Contains('%') || !segment.Contains("穿透", StringComparison.Ordinal))
                    {
                        continue;
                    }
                    bool hasSummon = segment.Contains("召唤物", StringComparison.Ordinal);
                    if (summonMode != hasSummon) continue;

                    // 祝福层数条件：「每有 1 层 X 祝福」穿透按当前层数放大（带上限取 min(层数, 上限)），0 层 / 阈值不满足整段跳过
                    int stackScale = 1;
                    if (blessingCaps is not null
                        && !BlessingSegmentEvaluator.TryEvaluate(segment, blessings!, blessingCaps, out stackScale))
                    {
                        continue;
                    }

                    foreach (Match m in PenAfterPercentPattern.Matches(segment))
                    {
                        if (IsExcludedSegment(segment, m.Index, summonMode) || !TryReadPercentValue(segment, m, out double value))
                        {
                            continue;
                        }

                        value *= stackScale;
                        string label = m.Groups["label"].Value;
                        if (label == "护甲减伤穿透")
                        {
                            armorPenContribs.Add(CreateContribution(group, line, value, points, label));
                            continue;
                        }

                        int[] targets = TargetsForLabel(label);
                        var c = CreateContribution(group, line, value, points, label);
                        foreach (int idx in targets)
                        {
                            resPenContribs[idx].Add(c);
                        }
                    }

                    foreach (Match m in PenBeforePercentPattern.Matches(segment))
                    {
                        if (IsExcludedSegment(segment, m.Index, summonMode) || !TryReadPercentValue(segment, m, out double value))
                        {
                            continue;
                        }

                        value *= stackScale;
                        int[] targets = TargetsForLabel(m.Groups["label"].Value);
                        var c = CreateContribution(group, line, value, points, "伤害穿透抗性");
                        foreach (int idx in targets)
                        {
                            resPenContribs[idx].Add(c);
                        }
                    }
                }
            }
        }

        double armorPenPercent = Sum(armorPenContribs);
        double rawArmorReductionPercent = Math.Min(
            GameConstants.ArmorDamageReductionCap * 100.0,
            ArmorFormula.MonsterReduction(armor) * 100.0);
        double physArmorRed = Math.Min(GameConstants.ArmorDamageReductionCap * 100.0, rawArmorReductionPercent - armorPenPercent);
        double nonPhysEffectiveness = CoreTalentRules.ArmorNonPhysicalEffectiveness(list);
        double nonPhysArmorRed = Math.Min(GameConstants.ArmorDamageReductionCap * 100.0, rawArmorReductionPercent * nonPhysEffectiveness - armorPenPercent);

        var resPenValues = new double[BasicFlatElements.Count];
        var effRes = new double[BasicFlatElements.Count];
        var taken = new double[BasicFlatElements.Count];
        var resPenLists = new IReadOnlyList<StatAffixContribution>[BasicFlatElements.Count];
        var enemyResBonus = new double[BasicFlatElements.Count];

        foreach (BuildAffixGroup group in list.Groups)
        {
            if (BuildAffixListBuilder.IsHeroTraitGroup(group)) continue;
            foreach (BuildAffixLine line in group.Lines)
            {
                if (line.IsEmpty || !line.IncludeInCalculation || string.IsNullOrWhiteSpace(line.EffectiveCalculationText)
                    || !line.EffectiveCalculationText.Contains("敌人", StringComparison.Ordinal) || !line.EffectiveCalculationText.Contains("抗性", StringComparison.Ordinal)) continue;
                int mult = PointsMultiplier(line.TierBadge);
                foreach (string rawLine in line.EffectiveCalculationText.Split('\n'))
                {
                    foreach (Match m in EnemyResistanceBonusRegex.Matches(rawLine.Trim()))
                    {
                        if (!TryReadPercentValue(rawLine.Trim(), m, out double val)) continue;
                        if (m.Groups["sign"].Value == "-") val = -Math.Abs(val);
                        else val = Math.Abs(val);
                        foreach (int idx in TargetsForLabel(m.Groups["label"].Value))
                        {
                            enemyResBonus[idx] += val * mult;
                        }
                    }

                    // 「敌人加剧值达到上限时，-N% 所有抗性」：默认敌人加剧值已满，减少所有元素抗性（负值 → 降低抗性，放大承伤）。
                    if (rawLine.Contains("敌人加剧值达到上限时", StringComparison.Ordinal))
                    {
                        foreach (Match m in EnemyAllResistancePenaltyRegex.Matches(rawLine.Trim()))
                        {
                            if (!TryReadPercentValue(rawLine.Trim(), m, out double val)) continue;
                            foreach (int idx in TargetsForLabel("所有"))
                            {
                                enemyResBonus[idx] += val * mult;
                            }
                        }
                    }

                    // 「被点燃的敌人额外提高 N% 火焰抗性」（2027-01-01）：敌人被点燃时提高其火焰抗性（正值为提高抗性 → 降低承伤）。
                    if (statuses?.MonsterIgnited == true && rawLine.Contains("被点燃的敌人", StringComparison.Ordinal))
                    {
                        foreach (Match m in IgnitedEnemyFireResistanceRegex.Matches(rawLine.Trim()))
                        {
                            if (!TryReadPercentValue(rawLine.Trim(), m, out double val)) continue;
                            val = Math.Abs(val);
                            enemyResBonus[BasicFlatElements.Fire] += val * mult;
                        }
                    }

                    // 「轰炸技能击中时，使敌人 -N% 元素抗性，上限 K 层，持续 S 秒」（2027-01-01）：仅所选技能带「轰炸」标签时生效，持有时默认满层（K 层）。
                    if (isBombardSkill && rawLine.Contains("轰炸技能击中时", StringComparison.Ordinal))
                    {
                        foreach (Match m in BombardElementResistanceRegex.Matches(rawLine.Trim()))
                        {
                            double per = double.Parse(m.Groups["num"].Value, NumberStyles.Float, CultureInfo.InvariantCulture);
                            if (m.Groups["sign"].Value == "-") per = -per;
                            double cap = m.Groups["capHi"].Success
                                ? double.Parse(m.Groups["capHi"].Value, NumberStyles.Float, CultureInfo.InvariantCulture)
                                : m.Groups["capNum"].Success
                                    ? double.Parse(m.Groups["capNum"].Value, NumberStyles.Float, CultureInfo.InvariantCulture)
                                    : double.Parse(m.Groups["capLo"].Value, NumberStyles.Float, CultureInfo.InvariantCulture);
                            double total = per * cap * mult;
                            foreach (int idx in TargetsForLabel("元素"))
                            {
                                enemyResBonus[idx] += total;
                            }
                        }
                    }
                }
            }
        }

        // 「击中时，施加火焰渗透 / 施加的点燃替换为烧灼」（2027-01-01）：实际效果为被点燃的敌人抗性 -30%。
        bool hasFireInfiltrationAffix = false;
        foreach (BuildAffixGroup group in list.Groups)
        {
            if (BuildAffixListBuilder.IsHeroTraitGroup(group)) continue;
            foreach (BuildAffixLine line in group.Lines)
            {
                if (line.IsEmpty || !line.IncludeInCalculation || string.IsNullOrWhiteSpace(line.EffectiveCalculationText)) continue;
                if (line.EffectiveCalculationText.Contains("施加火焰渗透", StringComparison.Ordinal)
                    || line.EffectiveCalculationText.Contains("施加的点燃替换为烧灼", StringComparison.Ordinal))
                {
                    hasFireInfiltrationAffix = true;
                    break;
                }
            }
            if (hasFireInfiltrationAffix) break;
        }
        if (hasFireInfiltrationAffix && statuses?.MonsterIgnited == true)
        {
            foreach (int idx in TargetsForLabel("所有"))
            {
                enemyResBonus[idx] -= 30.0;
            }
        }

        // 冰焰特性：元素穿透（冰火融合·躁动冰火按覆盖率加权的元素穿透、冰结之心·苦寒浸染冰冷抗性降低）。
        if (traitEffects?.Gemma is { } gemma)
        {
            for (int i = 0; i < BasicFlatElements.Count; i++)
            {
                if (i >= gemma.ElementPenetrationPercent.Length || Math.Abs(gemma.ElementPenetrationPercent[i]) < 1e-9) continue;
                resPenContribs[i].AddRange(gemma.ElementPenetrationContributions[i]);
            }
        }

        // 神谕者·渎神：如山罪愆（亵渎目标拥有控制类状态时腐蚀抗性降低 20%）→ 计入腐蚀抗性穿透。
        if (traitEffects?.Oracle is { ErosionResistancePenetrationPercent: not 0 } oracle)
        {
            resPenContribs[BasicFlatElements.Erosion].AddRange(oracle.PenetrationContributions);
        }

        bool fireResistanceFixedZero = CoreTalentRules.HasCoreTalent(list, "火上浇油");
        double? gemmaFixedFireResistance = traitEffects?.Gemma?.FrostbiteFireResistanceFixedPercent;
        for (int i = 0; i < BasicFlatElements.Count; i++)
        {
            resPenLists[i] = resPenContribs[i];
            resPenValues[i] = i == BasicFlatElements.Physical ? 0 : Sum(resPenContribs[i]);
            effRes[i] = i == BasicFlatElements.Physical ? 0 : baseRes - resPenValues[i] + enemyResBonus[i];
            if (fireResistanceFixedZero && i == BasicFlatElements.Fire)
            {
                // 核心天赋「火上浇油」：周围 10 米内敌人火焰抗性固定为 0，不再承受抗性下降 / 穿透词缀。
                resPenValues[i] = 0;
                effRes[i] = 0;
            }
            if (gemmaFixedFireResistance is double fixedFire && isMonsterFrostbitten && i == BasicFlatElements.Fire)
            {
                // 冰火融合·焚冰继火：被冰结的敌人火焰抗性固定为 N%，不再承受火焰穿透 / 抗性下降。
                resPenValues[i] = 0;
                effRes[i] = fixedFire;
            }
            if (i == BasicFlatElements.Physical)
            {
                taken[i] = Math.Max(0, 1.0 - physArmorRed / 100.0);
            }
            else
            {
                taken[i] = Math.Max(0, (1.0 - nonPhysArmorRed / 100.0) * (1.0 - effRes[i] / 100.0));
            }
        }

        return new MonsterMitigationResult(
            armor, rawArmorReductionPercent, armorPenPercent, physArmorRed, nonPhysArmorRed,
            baseRes, resPenValues, effRes, taken, armorPenContribs, resPenLists);
    }

    private static int[] TargetsForLabel(string label)
    {
        switch (label)
        {
            case "元素和腐蚀抗性穿透":
            case "元素和腐蚀":
            case "所有":
                return new[] { BasicFlatElements.Fire, BasicFlatElements.Cold, BasicFlatElements.Lightning, BasicFlatElements.Erosion };
            case "元素抗性穿透":
            case "元素穿透":
            case "元素":
                return new[] { BasicFlatElements.Fire, BasicFlatElements.Cold, BasicFlatElements.Lightning };
            case "火焰穿透":
            case "火焰抗性穿透":
            case "火焰":
                return new[] { BasicFlatElements.Fire };
            case "冰冷穿透":
            case "冰冷抗性穿透":
            case "冰霜穿透":
            case "冰冷":
            case "冰霜":
                return new[] { BasicFlatElements.Cold };
            case "闪电穿透":
            case "闪电抗性穿透":
            case "闪电":
                return new[] { BasicFlatElements.Lightning };
            default:
                return new[] { BasicFlatElements.Erosion };
        }
    }

    private static bool TryReadPercentValue(string segment, Match m, out double value)
    {
        value = 0;
        string numText = m.Groups["num"].Success ? m.Groups["num"].Value : m.Groups["hi"].Value;
        if (!double.TryParse(numText, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed)
            || double.IsNaN(parsed) || double.IsInfinity(parsed))
        {
            return false;
        }

        if (m.Groups["outer"].Value == "-")
        {
            parsed = -Math.Abs(parsed);
        }
        else if (m.Groups["outer"].Value == "+")
        {
            parsed = Math.Abs(parsed);
        }

        value = parsed;
        return true;
    }

    private static bool IsExcludedSegment(string segment, int matchIndex, bool summonMode = false)
    {
        string before = segment[..matchIndex];
        int lastSep = -1;
        foreach (char c in ClauseSeparators)
        {
            int idx = before.LastIndexOf(c);
            if (idx > lastSep)
            {
                lastSep = idx;
            }
        }

        string clause = lastSep >= 0 ? before[(lastSep + 1)..] : before;
        if (summonMode)
        {
            return clause.Contains("魔灵", StringComparison.Ordinal)
                   || clause.Contains("智械", StringComparison.Ordinal)
                   || clause.Contains("宠物", StringComparison.Ordinal)
                   || clause.Contains("投射物穿透", StringComparison.Ordinal)
                   || clause.Contains("受到", StringComparison.Ordinal);
        }

        return clause.Contains("召唤物", StringComparison.Ordinal)
               || clause.Contains("魔灵", StringComparison.Ordinal)
               || clause.Contains("智械", StringComparison.Ordinal)
               || clause.Contains("宠物", StringComparison.Ordinal)
               || clause.Contains("投射物穿透", StringComparison.Ordinal);
    }

    private static StatAffixContribution CreateContribution(
        BuildAffixGroup group, BuildAffixLine line, double value, int points, string label)
        => new(
            group.SourceTab, group.ItemTitle, group.SourceBadge, line.SlotLabel, line.TierBadge,
            line.Name, line.Text, StatAffixContributionKind.Percent, value, points, CustomLabel: label);

    private static double Sum(IEnumerable<StatAffixContribution> items)
    {
        double sum = 0;
        foreach (StatAffixContribution c in items)
        {
            sum += c.TotalValue;
        }

        return sum;
    }

    private static int PointsMultiplier(string tierBadge)
    {
        if (string.IsNullOrEmpty(tierBadge))
        {
            return 1;
        }

        Match match = TalentPointsBadgePattern.Match(tierBadge);
        return match.Success && int.TryParse(match.Groups["pts"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int points) && points > 0
            ? points
            : 1;
    }
}
