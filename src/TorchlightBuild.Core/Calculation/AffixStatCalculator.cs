using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Calculation;

/// <summary>「计算」树中由 <see cref="AffixStatCalculator"/> 统一关联词缀的行（不含已由专项计算器处理的生命/护盾/魔力/四抗与生命池组合行）。</summary>
public enum CalcAffixStatRow
{
    /// <summary>核心 - 输出（综合输出倍率 = (1 + 通用增伤%) × 额外通用伤害乘区）。</summary>
    CoreOutput,

    /// <summary>核心 - 移动速度（6.5 × (1 + 提高%) × 额外乘区，米/秒）。</summary>
    MoveSpeed,

    /// <summary>核心 - 技能范围（基础 100% × (1 + 提高%) × 额外乘区）。</summary>
    SkillRange,

    /// <summary>生存 - 护甲（基础 0，含护甲值 / 该装备护甲值 / 护甲和闪避值）。</summary>
    Armor,

    /// <summary>生存 - 闪避（基础 0，含闪避值 / 该装备闪避值 / 护甲和闪避值）。</summary>
    Evasion,

    /// <summary>生存 - 减伤（通用「受到的伤害」负向词缀按乘区折算）。</summary>
    DamageReduction,

    /// <summary>生存 - 击中减伤（受到的元素/物理/攻击/法术等类型伤害负向词缀按乘区折算）。</summary>
    HitDamageReduction,

    /// <summary>生存 - 持续减伤（受到的持续伤害负向词缀按乘区折算）。</summary>
    DotDamageReduction,

    /// <summary>输出 - 法术伤害（「法术伤害」普通 + 额外增伤的综合增益%）。</summary>
    SpellDamage,

    /// <summary>输出 - 攻击伤害（「攻击伤害」普通 + 额外增伤的综合增益%）。</summary>
    AttackDamage,

    /// <summary>输出 - 凋零伤害（「凋零伤害」综合增伤%，并关联基础凋零点伤词缀）。</summary>
    WitherDamage,

    /// <summary>输出 - 点燃伤害（「点燃伤害」综合增伤%，并关联基础点燃点伤词缀）。</summary>
    IgniteDamage,

    /// <summary>输出 - 创伤伤害（「创伤伤害」综合增伤%，并关联基础创伤点伤词缀）。</summary>
    TraumaDamage,

    /// <summary>输出 - 力量。</summary>
    Strength,

    /// <summary>输出 - 智慧。</summary>
    Intelligence,

    /// <summary>输出 - 敏捷。</summary>
    Dexterity,

    /// <summary>输出 - 伤害加成（通用「伤害」非额外提高% 合计）。</summary>
    DamageBonus,

    /// <summary>输出 - 额外伤害加成（通用「伤害」额外词缀与双倍几率独立乘区相乘折算总增益%，双倍几率上限 100%）。</summary>
    ExtraDamageBonus,

    /// <summary>输出 - 双倍几率（双倍伤害几率百分点相加，上限 100%，独立乘区 1 + 几率/100）。</summary>
    DoubleDamageChance,

    /// <summary>输出 - 每秒攻击速度（攻击技能基础速度 × (1 + 攻击速度提高%) × 额外乘区）。</summary>
    AttacksPerSecond,

    /// <summary>输出 - 攻击速度加成（含攻击与施法速度的非额外提高% 合计）。</summary>
    AttackSpeedBonus,

    /// <summary>输出 - 额外攻击速度加成（含攻击与施法速度的额外词缀相乘折算总增益%）。</summary>
    ExtraAttackSpeedBonus,

    /// <summary>输出 - 每秒施法速度（所选技能基础施法速度 × (1 + 提高%) × 额外乘区）。</summary>
    CastsPerSecond,

    /// <summary>输出 - 施法速度加成（含攻击与施法速度的非额外提高% 合计）。</summary>
    CastSpeedBonus,

    /// <summary>输出 - 额外施法速度加成（含攻击与施法速度的额外词缀相乘折算总增益%）。</summary>
    ExtraCastSpeedBonus,

    /// <summary>输出 - 攻击暴击率（由攻击暴击值换算：暴击率% = clamp(最终暴击值 ÷ 100, 0, 100)）。</summary>
    AttackCritChance,

    /// <summary>输出 - 攻击暴击伤害（基础 150% + 攻击 / 通用暴击伤害词缀百分点）。</summary>
    AttackCritDamage,

    /// <summary>输出 - 法术暴击率（由法术暴击值换算：暴击率% = clamp(最终暴击值 ÷ 100, 0, 100)）。</summary>
    SpellCritChance,

    /// <summary>输出 - 法术暴击伤害（基础 150% + 法术/通用暴击伤害词缀百分点）。</summary>
    SpellCritDamage,

    /// <summary>输出 - 爆裂技能等级（基础 20 + 适用的技能等级加成；由 BurstSkillCalculator 填充）。</summary>
    BurstSkillLevel,

    /// <summary>输出 - 爆裂基础伤害（340% 武器伤害、双持平均，含技能等级 / 属性 / 增伤 / 暴击期望后的单次伤害；由 BurstSkillCalculator 填充）。</summary>
    BurstDamage,

    /// <summary>输出 - 爆裂冷却时间（秒；由 BurstSkillCalculator 填充）。</summary>
    BurstCooldown,

    /// <summary>输出 - 爆裂每秒触发次数（由主技能速度与冷却共同限制；由 BurstSkillCalculator 填充）。</summary>
    BurstTriggerRate,

    /// <summary>输出 - 爆裂 DPS（由 BurstSkillCalculator 填充）。</summary>
    BurstDps,

    /// <summary>输出 - 爆裂范围加成（由 BurstSkillCalculator 填充；暴怒原罪额外 +200%）。</summary>
    BurstArea,

    /// <summary>输出 - 爆裂怒气收支（暴气每秒怒气变化 + 每次触发消耗；由 BurstSkillCalculator 填充）。</summary>
    BurstRageFlow,
}

/// <summary>统一词缀明细的加成类型（决定弹窗徽标文案、颜色与数值单位）。</summary>
public enum StatAffixContributionKind
{
    /// <summary>固定基础值（如 +450 护甲值、+16 力量）。</summary>
    Flat,

    /// <summary>普通百分比提高（如 +12% 护甲值、+9% 伤害）。</summary>
    Percent,

    /// <summary>「额外」加成（如 额外 +30% 伤害），按独立乘区相乘。 </summary>
    Extra,

    /// <summary>基础点伤均值（如 附加 125 - 230 基础点燃伤害 的均值），非百分比。 </summary>
    BaseDamage,

    /// <summary>减伤词缀（取「受到的伤害 -N%」的正向减伤百分点），按乘区折算。 </summary>
    Reduction,
}

/// <summary>一条关联到某计算行的词缀来源明细。</summary>
public sealed record StatAffixContribution(
    string SourceTab,
    string ItemTitle,
    string SourceBadge,
    string SlotLabel,
    string TierBadge,
    string AffixName,
    string Text,
    StatAffixContributionKind Kind,
    double Value,
    int Multiplier,
    string? CustomLabel = null)
{
    public double TotalValue => Value * Multiplier;

    public bool IsPercent => Kind != StatAffixContributionKind.Flat && Kind != StatAffixContributionKind.BaseDamage;

    public string KindLabel => CustomLabel ?? Kind switch
    {
        StatAffixContributionKind.Flat => "固定值",
        StatAffixContributionKind.Percent => "百分比",
        StatAffixContributionKind.Extra => "额外",
        StatAffixContributionKind.BaseDamage => "点伤",
        StatAffixContributionKind.Reduction => "减伤",
        _ => "词缀",
    };

    public string KindBrushHex => Kind switch
    {
        StatAffixContributionKind.Flat => "#58C6FF",
        StatAffixContributionKind.Percent => "#E8C478",
        StatAffixContributionKind.Extra => "#C478F2",
        StatAffixContributionKind.BaseDamage => "#58D6A4",
        StatAffixContributionKind.Reduction => "#58D6A4",
        _ => "#58C6FF",
    };
}

/// <summary>单个计算行的词缀关联计算结果（同时包含行展示文本与明细弹窗四个卡片文本）。
/// 注意：FlatTotal / PercentTotal 为通用数值槽位（在增伤类行中 FlatTotal 存普通增伤加总、PercentTotal 存折算总增益%），界面展示以 *Text 文本字段为准。</summary>
public sealed record StatAffixResult(
    CalcAffixStatRow Row,
    string Name,
    string ValueText,
    double ResultValue,
    double FlatTotal,
    double PercentTotal,
    double ExtraFactor,
    string BaseLabel,
    string BaseValueText,
    string BaseFormulaText,
    string FlatLabel,
    string FlatSubText,
    string FlatTotalText,
    string PercentLabel,
    string PercentSubText,
    string PercentTotalText,
    string ResultLabel,
    string ResultSubText,
    string FormulaHint,
    string EmptyHint,
    IReadOnlyList<StatAffixContribution> Contributions);

/// <summary>
/// 计算页词缀关联计算器：为计算树中其余各行匹配「词缀列表」（<see cref="BuildAffixList"/>）中的相关词条，
/// 按统一的（基础值 + 固定值）×（1 + 普通提高%）×（额外乘区 Π(1+额外%/100)）模型计算，并保留每条来源明细供点击查看。
/// <list type="bullet">
///   <item>天赋树节点（徽标形如 <c>3/3 点</c>）按已投入点数放大词缀数值；区间型 roll 取区间上限（基础点伤区间取均值）。</item>
///   <item>词缀只从词缀列表解析一次，不再叠加 <c>MemoryCalculator</c>（追忆词条已在词缀列表中，避免重复计入）。</item>
///   <item>伤害减免类词缀（受到的伤害 -N%）取负值词缀并转为正向减伤百分点，多个减伤词缀按独立乘区折算：减伤率 = [1 − Π(1 − 减伤i/100)] × 100%。</item>
///   <item>匹配数值后紧跟目标属性名的词缀文本（如「+12% 护甲值」「+8 力量」），排除召唤物/魔灵等归属词缀及穿透、转化、减免等机制文本。</item>
/// </list>
/// </summary>
public static class AffixStatCalculator
{
    private const string NumAlternation =
        @"(?:\(\s*(?<lo>[+-]?\d+(?:\.\d+)?)\s*[-~]\s*(?<hi>[+-]?\d+(?:\.\d+)?)\s*\)|(?<num>[+-]?\d+(?:\.\d+)?))";

    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    private static readonly Regex TalentPointsBadgePattern = new(
        @"^\s*(?<pts>\d+)\s*/\s*\d+\s*点",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        RegexTimeout);

    public static IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> Calculate(
        BuildState state,
        BuildAffixList affixList,
        Skill? selectedSkill = null,
        int selectedSkillLevel = 0,
        HeroTraitSnapshot? heroTraits = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        return Calculate(affixList, state.Strength, state.Intelligence, state.Dexterity, selectedSkill, selectedSkillLevel, BlessingSnapshot.Capture(state), heroTraits);
    }

    /// <summary>不依赖可变 <see cref="BuildState"/> 的重载：全部输入为纯值与不可变对象，可在后台线程并行/异步执行。</summary>
    public static IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> Calculate(
        BuildAffixList affixList,
        double strength,
        double intelligence,
        double dexterity,
        Skill? selectedSkill = null,
        int selectedSkillLevel = 0,
        BlessingSnapshot? blessings = null,
        HeroTraitSnapshot? heroTraits = null)
    {
        ArgumentNullException.ThrowIfNull(affixList);

        SegmentItem[] segments = MaterializeSegments(affixList, blessings);
        List<StatAffixContribution> doubleChanceContribs = CollectDoubleDamageChance(segments, out double doubleRawSum);
        Dictionary<CalcAffixStatRow, List<StatAffixContribution>> synthetic = BuildBlessingBaseContributions(blessings);
        MergeSyntheticContributions(synthetic, AngerTraitCalculator.BuildContributions(heroTraits));

        var result = new Dictionary<CalcAffixStatRow, StatAffixResult>();
        foreach (CalcAffixStatRow row in Enum.GetValues<CalcAffixStatRow>())
        {
            if (IsBurstStatRow(row))
            {
                continue;
            }

            synthetic.TryGetValue(row, out List<StatAffixContribution>? additional);
            StatAffixResult computed = CalculateRow(
                row, segments, strength, intelligence, dexterity,
                selectedSkill, selectedSkillLevel, doubleChanceContribs, doubleRawSum, additional);
            if (additional is { Count: > 0 })
            {
                computed = computed with
                {
                    FormulaHint = computed.FormulaHint + " 已叠加配置项勾选祝福的基础效果（聚能每层额外 +5% 伤害；灵动每层 +4% 攻击和施法速度、额外 +2% 伤害；坚韧每层额外 -4% 受到的伤害按 0.96^层数 叠乘）。",
                };
            }

            result[row] = computed;
        }

        return result;
    }

    /// <summary>爆裂专用行由 <see cref="BurstSkillCalculator"/> 填充，不在通用词缀计算循环里生成。</summary>
    public static bool IsBurstStatRow(CalcAffixStatRow row)
        => row is CalcAffixStatRow.BurstSkillLevel
            or CalcAffixStatRow.BurstDamage
            or CalcAffixStatRow.BurstCooldown
            or CalcAffixStatRow.BurstTriggerRate
            or CalcAffixStatRow.BurstDps
            or CalcAffixStatRow.BurstArea
            or CalcAffixStatRow.BurstRageFlow;

    private static void MergeSyntheticContributions(
        Dictionary<CalcAffixStatRow, List<StatAffixContribution>> target,
        Dictionary<CalcAffixStatRow, List<StatAffixContribution>> source)
    {
        foreach (KeyValuePair<CalcAffixStatRow, List<StatAffixContribution>> pair in source)
        {
            if (pair.Value.Count == 0)
            {
                continue;
            }

            if (!target.TryGetValue(pair.Key, out List<StatAffixContribution>? list))
            {
                list = new List<StatAffixContribution>();
                target[pair.Key] = list;
            }

            list.AddRange(pair.Value);
        }
    }

    /// <summary>构造已勾选祝福的基础效果合成贡献（供对应计算行并入普通百分比 / 额外乘区 / 减伤乘区）。</summary>
    private static Dictionary<CalcAffixStatRow, List<StatAffixContribution>> BuildBlessingBaseContributions(BlessingSnapshot? blessings)
    {
        var map = new Dictionary<CalcAffixStatRow, List<StatAffixContribution>>();
        if (blessings is null)
        {
            return map;
        }

        var extraDamage = new List<StatAffixContribution>();
        if (blessings.IsFocusEnabled && blessings.FocusStacks > 0)
        {
            double val = GameConstants.FocusBlessingExtraDamagePerStackPercent * blessings.FocusStacks;
            extraDamage.Add(new StatAffixContribution(
                "配置项", "自身祝福", "祝福", "聚能祝福", $"{blessings.FocusStacks} 层", "聚能祝福",
                $"每层额外 +{Num(GameConstants.FocusBlessingExtraDamagePerStackPercent)}% 伤害 × {blessings.FocusStacks} 层",
                StatAffixContributionKind.Extra, val, 1, CustomLabel: "祝福"));
        }

        if (blessings.IsAgilityEnabled && blessings.AgilityStacks > 0)
        {
            double val = GameConstants.AgilityBlessingExtraDamagePerStackPercent * blessings.AgilityStacks;
            extraDamage.Add(new StatAffixContribution(
                "配置项", "自身祝福", "祝福", "灵动祝福", $"{blessings.AgilityStacks} 层", "灵动祝福",
                $"每层额外 +{Num(GameConstants.AgilityBlessingExtraDamagePerStackPercent)}% 伤害 × {blessings.AgilityStacks} 层",
                StatAffixContributionKind.Extra, val, 1, CustomLabel: "祝福"));
        }

        if (extraDamage.Count > 0)
        {
            map[CalcAffixStatRow.ExtraDamageBonus] = new List<StatAffixContribution>(extraDamage);
            map[CalcAffixStatRow.CoreOutput] = new List<StatAffixContribution>(extraDamage);
        }

        if (blessings.IsAgilityEnabled && blessings.AgilityStacks > 0)
        {
            double speed = GameConstants.AgilityBlessingSpeedPerStackPercent * blessings.AgilityStacks;
            var speedContribution = new StatAffixContribution(
                "配置项", "自身祝福", "祝福", "灵动祝福", $"{blessings.AgilityStacks} 层", "灵动祝福",
                $"每层 +{Num(GameConstants.AgilityBlessingSpeedPerStackPercent)}% 攻击和施法速度 × {blessings.AgilityStacks} 层",
                StatAffixContributionKind.Percent, speed, 1, CustomLabel: "祝福");
            map[CalcAffixStatRow.CastSpeedBonus] = new List<StatAffixContribution> { speedContribution };
            map[CalcAffixStatRow.CastsPerSecond] = new List<StatAffixContribution>(map[CalcAffixStatRow.CastSpeedBonus]);
        }

        if (blessings.IsTenacityEnabled && blessings.TenacityStacks > 0)
        {
            map[CalcAffixStatRow.DamageReduction] = new List<StatAffixContribution>
            {
                new StatAffixContribution(
                    "配置项", "自身祝福", "祝福", "坚韧祝福", $"{blessings.TenacityStacks} 层", "坚韧祝福",
                    $"每层额外 -{Num(GameConstants.TenacityBlessingDamageReductionPerStackPercent)}% 受到的伤害（叠乘）× {blessings.TenacityStacks} 层，承伤系数 0.96^{blessings.TenacityStacks} = {blessings.TenacityDamageTakenFactor.ToString("0.####", CultureInfo.InvariantCulture)}",
                    StatAffixContributionKind.Reduction, blessings.TenacityDamageReductionPercent, 1, CustomLabel: "祝福"),
            };
        }

        return map;
    }

    /// <summary>计算树「核心 - 生存」行使用的有效生命池词缀明细（把生命与护盾专项计算器的明细合并并标注归属）。</summary>
    public static IReadOnlyList<StatAffixContribution> CombinePoolContributions(
        LifeCalculationResult life,
        ShieldCalculationResult shield)
    {
        ArgumentNullException.ThrowIfNull(life);
        ArgumentNullException.ThrowIfNull(shield);

        var list = new List<StatAffixContribution>(life.Contributions.Count + shield.Contributions.Count);
        foreach (LifeAffixContribution c in life.Contributions)
        {
            list.Add(new StatAffixContribution(
                c.SourceTab, c.ItemTitle, c.SourceBadge, c.SlotLabel, c.TierBadge, c.AffixName, c.Text,
                c.Kind == LifeAffixKind.Extra ? StatAffixContributionKind.Extra
                    : c.Kind == LifeAffixKind.Percent ? StatAffixContributionKind.Percent
                    : StatAffixContributionKind.Flat,
                c.Value, c.Multiplier, CustomLabel: "生命"));
        }

        foreach (ShieldAffixContribution c in shield.Contributions)
        {
            list.Add(new StatAffixContribution(
                c.SourceTab, c.ItemTitle, c.SourceBadge, c.SlotLabel, c.TierBadge, c.AffixName, c.Text,
                c.Kind == ShieldAffixKind.Extra ? StatAffixContributionKind.Extra
                    : c.Kind == ShieldAffixKind.Percent ? StatAffixContributionKind.Percent
                    : StatAffixContributionKind.Flat,
                c.Value, c.Multiplier, CustomLabel: "护盾"));
        }

        return list;
    }

    private static StatAffixResult CalculateRow(
        CalcAffixStatRow row,
        SegmentItem[] segments,
        double strength,
        double intelligence,
        double dexterity,
        Skill? selectedSkill,
        int selectedSkillLevel,
        List<StatAffixContribution> doubleChanceContribs,
        double doubleRawSum,
        IReadOnlyList<StatAffixContribution>? additional)
    {
        return row switch
        {
            CalcAffixStatRow.CoreOutput => CalcCoreOutput(segments, additional),
            CalcAffixStatRow.MoveSpeed => CalcFlatPercentRow(
                row, "移动速度", "%", segments, MatchMoveSpeed, HasMoveSpeedText,
                baseValue: GameConstants.BaseMovementSpeed, baseLabel: "基础移动速度", baseFormula: "角色基础移动速度 6.5 米/秒",
                resultUnit: " 米/秒", roundResult: false,
                additional: additional,
                formulaHint: "公式：最终移动速度 = 基础值合计（米/秒）×（1 + 百分比合计 ÷ 100）×（1 + 额外合计 ÷ 100）。基础值合计为角色基础移动速度 6.5 米/秒；百分比合计为普通移动速度提高% 相加；额外词缀独立相乘。含条件触发词缀，天赋节点按点数放大。",
                unifiedSummaryCards: true, resultLabelOverride: "最终移动速度",
                summaryBaseFormula: $"基础移动速度 {Num(GameConstants.BaseMovementSpeed)} 米/秒",
                summaryPercentSubText: "普通移动速度提高% 相加"),
            CalcAffixStatRow.SkillRange => CalcFlatPercentRow(
                row, "技能范围", "%", segments, MatchSkillRange, HasSkillRangeText,
                baseValue: 100, baseLabel: "基础技能范围", baseFormula: "基础技能范围视为 100%",
                resultUnit: "%", roundResult: false,
                formulaHint: "公式：技能范围 = 100% ×（1 + 技能范围提高% ÷ 100）× Π（1 + 额外技能范围% ÷ 100）；仅匹配通用「技能范围」标签（不含特定技能类型专属范围）。"),
            CalcAffixStatRow.Armor => CalcFlatPercentRow(
                row, "护甲", string.Empty, segments, MatchArmor, HasArmorText,
                baseValue: 0, baseLabel: "基础护甲", baseFormula: "玩家基础护甲为 0（按当前口径不随等级自动增加）",
                resultUnit: string.Empty, roundResult: true,
                formulaHint: "公式：最终护甲值 = 基础值合计 ×（1 + 百分比合计 ÷ 100）×（1 + 额外合计 ÷ 100）。基础值合计 = 基础护甲 0 + 固定护甲词缀合计；百分比合计计入护甲值%、「防御值%」（与其他护甲百分比加算）等普通百分比；额外词缀独立相乘。不含护甲减伤穿透与护甲有效率。",
                unifiedSummaryCards: true, resultLabelOverride: "最终护甲值"),
            CalcAffixStatRow.Evasion => CalcFlatPercentRow(
                row, "闪避", string.Empty, segments, MatchEvasion, HasEvasionText,
                baseValue: 0, baseLabel: "基础闪避", baseFormula: "闪避基础值为 0（沿用当前面板设定）",
                resultUnit: string.Empty, roundResult: true,
                formulaHint: "公式：最终闪避值 = 基础值合计 ×（1 + 百分比合计 ÷ 100）×（1 + 额外合计 ÷ 100）。基础值合计 = 基础闪避 0 + 固定闪避词缀合计；百分比合计计入闪避值%、「防御值%」（与其他闪避百分比加算）等普通百分比；额外词缀独立相乘。不含闪避上限。",
                unifiedSummaryCards: true, resultLabelOverride: "最终闪避值"),
            CalcAffixStatRow.DamageReduction => CalcReductionRow(
                row, "减伤", segments, MatchGeneralDamageReduction, s => s.Contains("受到的伤害", StringComparison.Ordinal),
                "受到的伤害（无类型限定）",
                "公式：有效减伤率 = [1 − Π（1 − 减伤词缀百分点 ÷ 100）] × 100%。统计通用「受到的伤害」为负值的词缀（转为正向减伤百分点），各减伤词缀独立乘区折算。",
                additional),
            CalcAffixStatRow.HitDamageReduction => CalcReductionRow(
                row, "击中减伤", segments, MatchHitDamageReduction, s => s.Contains("受到", StringComparison.Ordinal),
                "受到的物理 / 元素 / 攻击 / 法术等类型伤害",
                "公式：有效减伤率 = [1 − Π（1 − 减伤词缀百分点 ÷ 100）] × 100%。统计「受到的物理/元素/火焰/冰冷/闪电/腐蚀/攻击/法术伤害」负向词缀（排除持续伤害专属与伤害转化/转移）；通用「受到的伤害」见「减伤」行。"),
            CalcAffixStatRow.DotDamageReduction => CalcReductionRow(
                row, "持续减伤", segments, MatchDotDamageReduction, s => s.Contains("受到的持续伤害", StringComparison.Ordinal),
                "受到的持续伤害",
                "公式：有效减伤率 = [1 − Π（1 − 减伤词缀百分点 ÷ 100）] × 100%。统计「受到的持续伤害」为负值的词缀（如「额外 -15% 受到的持续伤害」）。"),

            CalcAffixStatRow.SpellDamage => CalcDamageBonusRow(
                row, "法术伤害", segments, MatchCommonPercent, HasSpellDamageText,
                includeBaseKeyword: null,
                formulaHint: "公式：综合增伤% = [(1 + 普通增伤% ÷ 100) × Π（1 + 额外增伤% ÷ 100） − 1] × 100%。仅统计标签为「法术伤害」的词缀（元素/属性专项增伤与通用伤害加成不含在内）。"),
            CalcAffixStatRow.AttackDamage => CalcDamageBonusRow(
                row, "攻击伤害", segments, MatchCommonPercent, HasAttackDamageText,
                includeBaseKeyword: null,
                formulaHint: "公式：综合增伤% = [(1 + 普通增伤% ÷ 100) × Π（1 + 额外增伤% ÷ 100） − 1] × 100%。仅统计标签为「攻击伤害」的词缀。"),
            CalcAffixStatRow.WitherDamage => CalcDamageBonusRow(
                row, "凋零伤害", segments, MatchCommonPercent, HasWitherText,
                includeBaseKeyword: "凋零",
                formulaHint: "公式：综合增伤% = [(1 + 普通增伤% ÷ 100) × Π（1 + 额外增伤% ÷ 100） − 1] × 100%，统计「凋零伤害」增伤词缀；同时关联「基础凋零伤害」点伤词缀（均值合计显示在左上卡片，不计入增伤% 加法）。"),
            CalcAffixStatRow.IgniteDamage => CalcDamageBonusRow(
                row, "点燃伤害", segments, MatchCommonPercent, HasIgniteText,
                includeBaseKeyword: "点燃",
                formulaHint: "公式：综合增伤% = [(1 + 普通增伤% ÷ 100) × Π（1 + 额外增伤% ÷ 100） − 1] × 100%，统计「点燃伤害」增伤词缀；同时关联「基础点燃伤害」点伤词缀（均值合计显示在左上卡片，不计入增伤% 加法）。"),
            CalcAffixStatRow.TraumaDamage => CalcDamageBonusRow(
                row, "创伤伤害", segments, MatchCommonPercent, HasTraumaText,
                includeBaseKeyword: "创伤",
                formulaHint: "公式：综合增伤% = [(1 + 普通增伤% ÷ 100) × Π（1 + 额外增伤% ÷ 100） − 1] × 100%，统计「创伤伤害」增伤词缀；同时关联「基础创伤伤害」点伤词缀（均值合计显示在左上卡片，不计入增伤% 加法）。"),

            CalcAffixStatRow.Strength => CalcAttributeRow(CalcAffixStatRow.Strength, "力量", Math.Max(0, strength), segments),
            CalcAffixStatRow.Intelligence => CalcAttributeRow(CalcAffixStatRow.Intelligence, "智慧", Math.Max(0, intelligence), segments),
            CalcAffixStatRow.Dexterity => CalcAttributeRow(CalcAffixStatRow.Dexterity, "敏捷", Math.Max(0, dexterity), segments),

            CalcAffixStatRow.DamageBonus => CalcAdditivePercentRow(
                row, "伤害加成", segments, MatchCommonPercent, HasPercentDamageText,
                includeExtra: false, resultName: "总伤害加成",
                formulaHint: "公式：伤害加成 = 所有通用「伤害」非额外百分比词缀的百分点之和（如「+9% 伤害」「+18% 伤害」，不含特定伤害类型或带「额外」前缀的词缀）。"),
            CalcAffixStatRow.ExtraDamageBonus => CalcExtraDamageBonusRow(segments, doubleChanceContribs, doubleRawSum, additional),
            CalcAffixStatRow.DoubleDamageChance => CalcDoubleDamageChance(doubleChanceContribs, doubleRawSum),

            CalcAffixStatRow.AttacksPerSecond => CalcAttacksPerSecond(segments, selectedSkill, selectedSkillLevel, additional),
            CalcAffixStatRow.AttackSpeedBonus => CalcAdditivePercentRow(
                row, "攻击速度加成", segments, MatchAttackSpeed, HasAttackSpeedText,
                includeExtra: false, resultName: "攻击速度加成合计",
                formulaHint: "公式：攻击速度加成 = 非「额外」的「攻击速度」「攻击与施法速度」百分比词缀百分点之和（不含额外乘区与固定次数）。",
                additional),
            CalcAffixStatRow.ExtraAttackSpeedBonus => CalcExtraOnlyRow(
                row, "额外攻击速度加成", segments, MatchAttackSpeed, HasAttackSpeedText,
                formulaHint: "公式：额外攻击速度总加成 = [Π（1 + 各额外词缀% ÷ 100） − 1] × 100%。统计带「额外」的攻击速度 / 攻击与施法速度词缀，各自独立相乘。"),
            CalcAffixStatRow.CastsPerSecond => CalcCastsPerSecond(segments, selectedSkill, selectedSkillLevel, additional),
            CalcAffixStatRow.CastSpeedBonus => CalcAdditivePercentRow(
                row, "施法速度加成", segments, MatchCastSpeed, HasCastSpeedText,
                includeExtra: false, resultName: "施法速度加成合计",
                formulaHint: "公式：施法速度加成 = 非「额外」的「施法速度」「攻击与施法速度」百分比词缀百分点之和（不含额外乘区与固定次数）。",
                additional),
            CalcAffixStatRow.ExtraCastSpeedBonus => CalcExtraOnlyRow(
                row, "额外施法速度加成", segments, MatchCastSpeed, HasCastSpeedText,
                formulaHint: "公式：额外施法速度总加成 = [Π（1 + 各额外词缀% ÷ 100） − 1] × 100%。统计带「额外」的施法速度 / 攻击与施法速度词缀（含「额外 +N% 施法速度」与「+N% 额外施法速度」写法），各自独立相乘。"),

            CalcAffixStatRow.AttackCritChance => CalcAttackCritChance(segments, additional),
            CalcAffixStatRow.AttackCritDamage => CalcAttackCritDamage(segments),
            CalcAffixStatRow.SpellCritChance => CalcSpellCritChance(segments, additional),
            CalcAffixStatRow.SpellCritDamage => CalcSpellCritDamage(segments),

            _ => throw new ArgumentOutOfRangeException(nameof(row), row, "未知词缀关联行。"),
        };
    }

    // ==================== 各口径实现 ====================

    private static StatAffixResult CalcCoreOutput(SegmentItem[] segments, IReadOnlyList<StatAffixContribution>? additional)
    {
        var contributions = new List<StatAffixContribution>();
        foreach (SegmentItem item in segments)
        {
            if (!HasPercentDamageText(item.Segment)) continue;
            foreach (Match m in GeneralDamagePercentRegex.Matches(item.Segment))
            {
                if (!TryGetSignedValue(item.Segment, m, out double value) || value == 0 || IsExcludedClause(item.Segment, m, "召唤物", "魔灵"))
                {
                    continue;
                }

                bool isExtra = IsExtraMatch(item.Segment, m);
                contributions.Add(CreateContribution(item, isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value));
            }
        }

        if (additional is { Count: > 0 }) contributions.AddRange(additional);

        AccumulateKinds(contributions, out _, out double incSum, out double extraFactor, out _);
        double mult = (1 + incSum / 100.0) * extraFactor;
        if (double.IsNaN(mult) || mult < 0) mult = 0;
        string multText = mult.ToString("0.00", CultureInfo.InvariantCulture);

        return new StatAffixResult(
            CalcAffixStatRow.CoreOutput, "输出", multText + " 倍", mult, incSum, 0, extraFactor,
            "基础伤害倍率", "1", "无增伤词缀时基础伤害倍率为 1",
            "普通增伤合计", "通用「伤害」非额外词缀相加", Signed(incSum) + "%",
            "额外伤害乘区", "额外「伤害」词缀各自相乘", "×" + extraFactor.ToString("0.###", CultureInfo.InvariantCulture),
            "综合输出倍率", "增伤乘区 × 额外乘区",
            "公式：综合输出倍率 =（1 + 通用伤害提高% ÷ 100）× Π（1 + 额外通用伤害% ÷ 100）。统计标签为「伤害」的普通与额外词缀；特定伤害类型、攻速/暴击等专项收益见「输出」分类各行。",
            "当前词缀列表中暂无通用「伤害」或「额外 …伤害」词缀（如「+18% 伤害」「额外 +30% 伤害」）。",
            contributions);
    }

    private delegate bool SegmentMatcher(string segment, Match match, out double value, out bool isExtra);

    private static StatAffixResult CalcFlatPercentRow(
        CalcAffixStatRow row, string name, string flatUnit, SegmentItem[] segments, SegmentMatcher matcher, Func<string, bool> prefilter,
        double baseValue, string baseLabel, string baseFormula, string resultUnit, bool roundResult, string formulaHint,
        string? baseValueText = null, bool unifiedSummaryCards = false, string? resultLabelOverride = null,
        string? summaryBaseFormula = null, string? summaryPercentSubText = null,
        IReadOnlyList<StatAffixContribution>? additional = null)
    {
        var contributions = new List<StatAffixContribution>();
        Regex regex = MatcherRegexFor(row);
        foreach (SegmentItem item in segments)
        {
            if (!prefilter(item.Segment)) continue;
            foreach (Match m in regex.Matches(item.Segment))
            {
                if (!matcher(item.Segment, m, out double value, out bool isExtra) || value == 0)
                {
                    continue;
                }

                // 「防御值%」统一作为普通百分比加算（不当作额外乘区）
                if (m.Groups["label"].Success && m.Groups["label"].Value == "防御值")
                {
                    isExtra = false;
                }

                StatAffixContributionKind kind = isExtra
                    ? StatAffixContributionKind.Extra
                    : m.Groups["pct"].Value == "%" ? StatAffixContributionKind.Percent : StatAffixContributionKind.Flat;
                contributions.Add(CreateContribution(item, kind, value));
            }
        }

        if (additional is { Count: > 0 }) contributions.AddRange(additional);
        AccumulateKinds(contributions, out double flat, out double pct, out double extraFactor, out int extraCount);
        double result = (baseValue + flat) * (1 + pct / 100.0) * extraFactor;
        if (double.IsNaN(result) || result < 0) result = 0;
        double shownResult = roundResult ? Math.Round(result + 1e-7, MidpointRounding.AwayFromZero) : result;
        string resultText = Num(shownResult) + resultUnit;

        if (unifiedSummaryCards)
        {
            // 四块统一为：基础值合计 / 百分比合计 / 额外合计 / 最终属性值（ResultValue 公式不变）
            double extraGain = (extraFactor - 1) * 100;
            return new StatAffixResult(
                row, name, resultText, result, flat, pct, extraFactor,
                "基础值合计", Num(baseValue + flat), summaryBaseFormula ?? $"基础 {Num(baseValue)} + 固定值合计 {Signed(flat)}",
                "百分比合计", summaryPercentSubText ?? "普通百分比提高相加（含防御值%）", Signed(pct) + "%",
                "额外合计", extraCount == 0 ? "无额外词缀时乘区为 ×1" : $"各额外词缀独立相乘的净增益（共 {extraCount} 条，乘区 ×{extraFactor.ToString("0.###", CultureInfo.InvariantCulture)}）",
                Signed(extraGain) + "%",
                resultLabelOverride ?? ("最终" + name), roundResult ? "四舍五入取整" : "按词缀加成折算",
                formulaHint,
                $"当前词缀列表中暂无影响{name}的词缀。",
                contributions);
        }

        return new StatAffixResult(
            row, name, resultText, result, flat, pct, extraFactor,
            baseLabel, baseValueText ?? Num(baseValue), baseFormula,
            "基础值合计", "固定值词缀相加（含复合词缀对应部分）", Signed(flat) + flatUnit,
            "百分比合计", extraCount > 0 ? "普通提高相加（额外词缀另按乘区折算）" : "所有百分比提高相加",
            Signed(pct) + "%",
            resultLabelOverride ?? name, roundResult ? "四舍五入取整" : "按词缀加成折算",
            formulaHint,
            $"当前词缀列表中暂无影响{name}的词缀。",
            contributions);
    }

    private static StatAffixResult CalcReductionRow(
        CalcAffixStatRow row, string name, SegmentItem[] segments, Func<string, Match, double?> matcher, Func<string, bool> prefilter,
        string scopeDescription, string formulaHint, IReadOnlyList<StatAffixContribution>? additional = null)
    {
        var contributions = new List<StatAffixContribution>();
        Regex regex = MatcherRegexFor(row);
        foreach (SegmentItem item in segments)
        {
            if (!prefilter(item.Segment)) continue;
            foreach (Match m in regex.Matches(item.Segment))
            {
                if (matcher(item.Segment, m) is not { } value || value == 0)
                {
                    continue;
                }

                contributions.Add(CreateContribution(item, StatAffixContributionKind.Reduction, value));
            }
        }

        if (additional is { Count: > 0 }) contributions.AddRange(additional);

        double rawSum = 0;
        double remainFactor = 1.0;
        foreach (StatAffixContribution c in contributions)
        {
            rawSum += c.TotalValue;
            remainFactor *= Math.Max(0.0, 1.0 - c.TotalValue / 100.0);
        }

        double rate = (1.0 - remainFactor) * 100.0;
        rate = Math.Clamp(rate, 0, 100);
        string rateText = Num(rate) + "%";

        return new StatAffixResult(
            row, name, rateText, rate, rawSum, rate, 1 - remainFactor,
            "基础" + name, "0%", "无词缀时基础减伤为 0%",
            "原始加总", scopeDescription + "百分点之和（未乘算）", Signed(rawSum) + "%",
            "乘区折算减伤", "各减伤词缀独立相乘后的有效减伤", rateText,
            "有效" + name, rate == 0 ? "暂无减伤词缀" : "受减伤乘区限制，小于 100%",
            formulaHint,
            $"当前词缀列表中暂无减少{name}相关承受伤害的词缀（如「额外 -15% 受到的伤害」形式的负值词缀）。",
            contributions);
    }

    private static StatAffixResult CalcDamageBonusRow(
        CalcAffixStatRow row, string name, SegmentItem[] segments, SegmentMatcher matcher, Func<string, bool> prefilter,
        string? includeBaseKeyword, string formulaHint)
    {
        var contributions = new List<StatAffixContribution>();
        double baseMeanSum = 0;
        Regex regex = MatcherRegexFor(row);

        foreach (SegmentItem item in segments)
        {
            if (!prefilter(item.Segment)) continue;
            foreach (Match m in regex.Matches(item.Segment))
            {
                if (m.Groups["baseLo"].Success)
                {
                    if (includeBaseKeyword is null || IsExcludedClause(item.Segment, m, "召唤物", "魔灵"))
                    {
                        continue;
                    }

                    double lo = ParseDouble(m.Groups["baseLo"].Value);
                    double hi = ParseDouble(m.Groups["baseHi"].Value);
                    double mean = (lo + hi) / 2.0;
                    baseMeanSum += mean * item.Mult * item.StackScale;
                    contributions.Add(CreateContribution(item, StatAffixContributionKind.BaseDamage, mean));
                    continue;
                }

                if (!matcher(item.Segment, m, out double value, out bool isExtra) || value == 0)
                {
                    continue;
                }

                if (IsExcludedClause(item.Segment, m, "召唤物", "魔灵"))
                {
                    continue;
                }

                contributions.Add(CreateContribution(item, isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value));
            }
        }

        AccumulateKinds(contributions, out _, out double incSum, out double extraFactor, out int extraCount);
        double extraGain = (extraFactor - 1) * 100;
        double totalBonus = ((1 + incSum / 100.0) * extraFactor - 1) * 100;
        if (double.IsNaN(totalBonus)) totalBonus = 0;
        string totalText = Signed(totalBonus) + "%";

        return new StatAffixResult(
            row, name, totalText, totalBonus, incSum, totalBonus, extraFactor,
            includeBaseKeyword is null ? "基础伤害增益" : "基础点伤均值合计",
            includeBaseKeyword is null ? "0%" : Num(baseMeanSum),
            includeBaseKeyword is null ? "无词缀时基础增伤为 0%" : $"已关联基础{includeBaseKeyword}点伤词缀均值之和（不并入增伤%）",
            includeBaseKeyword is null ? "普通增伤合计" : "普通增伤合计",
            "「" + name + "」普通百分比词缀加总", Signed(incSum) + "%",
            "额外乘区增益", "额外词缀独立相乘后的增益（共 " + extraCount + " 条）", Signed(extraGain) + "%",
            "综合" + name + "增益", "增伤乘区与额外乘区合并",
            formulaHint,
            $"当前词缀列表中暂无匹配{name}的增伤或基础点伤词缀。",
            contributions);
    }

    private static StatAffixResult CalcAttributeRow(CalcAffixStatRow row, string attrName, double baseValue, SegmentItem[] segments)
    {
        var contributions = new List<StatAffixContribution>();
        foreach (SegmentItem item in segments)
        {
            string seg = item.Segment;
            if (attrName switch
            {
                "力量" => seg.Contains("力量", StringComparison.Ordinal),
                "智慧" => seg.Contains("智慧", StringComparison.Ordinal),
                _ => seg.Contains("敏捷", StringComparison.Ordinal),
            } == false)
            {
                continue;
            }

            foreach (Match m in AttributePattern.Matches(seg))
            {
                string label = m.Groups["label"].Value;
                string[] parts = label.Split(new[] { '与', '和', '、' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (!parts.Contains(attrName, StringComparer.Ordinal))
                {
                    continue;
                }

                if (!TryGetSignedValue(item.Segment, m, out double value) || value == 0 || IsExcludedClause(item.Segment, m, "召唤物", "魔灵"))
                {
                    continue;
                }

                bool isPct = m.Groups["pct"].Value == "%";
                StatAffixContributionKind kind = !isPct
                    ? StatAffixContributionKind.Flat
                    : IsExtraMatch(item.Segment, m) ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent;
                contributions.Add(CreateContribution(item, kind, value));
            }
        }

        AccumulateKinds(contributions, out double flat, out double pct, out double extraFactor, out _);
        double result = (baseValue + flat) * (1 + pct / 100.0) * extraFactor;
        if (double.IsNaN(result) || result < 0) result = 0;
        long rounded = (long)Math.Round(result + 1e-7, MidpointRounding.AwayFromZero);

        return new StatAffixResult(
            row, attrName, rounded.ToString(CultureInfo.InvariantCulture), result, flat, pct, extraFactor,
            "基础" + attrName, Num(baseValue), "角色基础属性字段（BuildState 输入值；追忆词条已由词缀列表计入，不重复叠加）",
            "固定值合计", "固定属性点词缀相加（含力量与智慧等复合词缀）", Signed(flat),
            "百分比合计", "属性百分比提高词缀相加", Signed(pct) + "%",
            "最终" + attrName, "四舍五入取整",
            $"公式：最终{attrName} =（基础{attrName} + 固定值合计）×（1 + 百分比合计 ÷ 100）× Π（1 + 额外% ÷ 100）。计入「+8 力量」「+16% 力量」及「+85 点力量与智慧」等复合词缀；不计入「每 24 点敏捷」等换算条件分母。",
            $"当前词缀列表中暂无影响{attrName}的词缀（如「+16 力量」「+8% {attrName}」）。",
            contributions);
    }

    private static StatAffixResult CalcAdditivePercentRow(
        CalcAffixStatRow row, string name, SegmentItem[] segments, SegmentMatcher matcher, Func<string, bool> prefilter,
        bool includeExtra, string resultName, string formulaHint,
        IReadOnlyList<StatAffixContribution>? additional = null)
    {
        var contributions = new List<StatAffixContribution>();
        Regex regex = MatcherRegexFor(row);
        foreach (SegmentItem item in segments)
        {
            if (!prefilter(item.Segment)) continue;
            foreach (Match m in regex.Matches(item.Segment))
            {
                if (!matcher(item.Segment, m, out double value, out bool isExtra) || value == 0 || isExtra != includeExtra)
                {
                    continue;
                }

                if (IsExcludedClause(item.Segment, m, "召唤物", "魔灵"))
                {
                    continue;
                }

                contributions.Add(CreateContribution(item, StatAffixContributionKind.Percent, value));
            }
        }

        if (additional is { Count: > 0 }) contributions.AddRange(additional);

        double pct = contributions.Sum(c => c.TotalValue);
        string text = Signed(pct) + "%";
        return new StatAffixResult(
            row, name, text, pct, 0, pct, 1,
            "基础加成", "0%", "无词缀时基础加成为 0%",
            "词缀条数", "匹配的已选词缀条数（含天赋按点数放大前条数）", contributions.Count + " 条",
            "百分比合计", "所有匹配词缀百分点相加", text,
            resultName, "普通百分比直接相加",
            formulaHint,
            $"当前词缀列表中暂无匹配{name}的词缀。",
            contributions);
    }

    private static StatAffixResult CalcExtraOnlyRow(
        CalcAffixStatRow row, string name, SegmentItem[] segments, SegmentMatcher matcher, Func<string, bool> prefilter, string formulaHint)
    {
        var contributions = new List<StatAffixContribution>();
        Regex regex = MatcherRegexFor(row);
        foreach (SegmentItem item in segments)
        {
            if (!prefilter(item.Segment)) continue;
            foreach (Match m in regex.Matches(item.Segment))
            {
                if (!matcher(item.Segment, m, out double value, out bool isExtra) || !isExtra || value == 0)
                {
                    continue;
                }

                if (IsExcludedClause(item.Segment, m, "召唤物", "魔灵"))
                {
                    continue;
                }

                contributions.Add(CreateContribution(item, StatAffixContributionKind.Extra, value));
            }
        }

        double factor = ProductFactor(contributions);
        double bonus = (factor - 1) * 100;
        if (double.IsNaN(bonus)) bonus = 0;
        string text = Signed(bonus) + "%";
        return new StatAffixResult(
            row, name, text, bonus, 0, bonus, factor,
            "基础乘区", "×1", "无额外词缀时乘区为 1",
            "词缀条数", "匹配到的「额外」词缀条数", contributions.Count + " 条",
            "乘区总增益", "各额外词缀独立相乘后的净增益", text,
            "合计" + name, "相乘折算而非简单相加",
            formulaHint,
            $"当前词缀列表中暂无带「额外」的对应词缀（如「额外 +30% …」）。",
            contributions);
    }

    private static List<StatAffixContribution> CollectDoubleDamageChance(SegmentItem[] segments, out double rawSum)
    {
        var contributions = new List<StatAffixContribution>();
        rawSum = 0;
        foreach (SegmentItem item in segments)
        {
            if (!item.Segment.Contains("双倍伤害", StringComparison.Ordinal)) continue;
            foreach (Match m in DoubleChancePattern.Matches(item.Segment))
            {
                if (!TryGetSignedValue(item.Segment, m, out double value) || value <= 0)
                {
                    continue;
                }

                if (IsExcludedClause(item.Segment, m, "召唤物", "魔灵", "智械"))
                {
                    continue;
                }

                // 排除「每 N 点力量…上限 N%」等带转化率上限的分句及四倍伤害溢出换算分句
                if (item.Segment.Contains("上限", StringComparison.Ordinal) || item.Segment.Contains("四倍", StringComparison.Ordinal))
                {
                    continue;
                }

                contributions.Add(CreateContribution(item, StatAffixContributionKind.Percent, value));
                rawSum += value * item.StackScale * item.Mult;
            }
        }

        return contributions;
    }

    private static StatAffixResult CalcDoubleDamageChance(List<StatAffixContribution> contributions, double rawSum)
    {
        double chance = Math.Clamp(rawSum, 0, 100);
        double factor = 1 + chance / 100.0;
        string text = Num(chance) + "%";

        return new StatAffixResult(
            CalcAffixStatRow.DoubleDamageChance, "双倍几率", text, chance, 0, rawSum, factor,
            "基础几率", "0%", "基础双倍伤害几率为 0%",
            "词缀合计", "双倍几率词缀百分点相加（未封顶）", Signed(rawSum) + "%",
            "当前上限", "双倍几率最大值 100%，超出不计", "100%",
            "最终双倍几率", $"独立伤害乘区 ×{Num(factor)}（1 + 双倍几率 ÷ 100）",
            "公式：双倍几率 = min(100%, 所有双倍几率词缀百分点之和)（如「+30% 几率造成双倍伤害」「+8% 双倍伤害几率」，区间取上限并乘天赋投入点数，排除召唤物/魔灵/智械与四倍换算）。伤害独立乘区 = 1 + 双倍几率 ÷ 100（最高 ×2）；该乘区同时计入「额外伤害加成」（双倍几率折算增益最大 +100%）。",
            "当前词缀列表中暂无双倍伤害几率词缀（如「+30% 几率造成双倍伤害」「+8% 双倍伤害几率」）。",
            contributions);
    }

    private static StatAffixResult CalcExtraDamageBonusRow(
        SegmentItem[] segments, List<StatAffixContribution> doubleChanceContribs, double doubleRawSum,
        IReadOnlyList<StatAffixContribution>? additional = null)
    {
        var contributions = new List<StatAffixContribution>();
        Regex regex = ExtraDamageBonusRegex;
        foreach (SegmentItem item in segments)
        {
            if (!HasPercentDamageText(item.Segment)) continue;
            foreach (Match m in regex.Matches(item.Segment))
            {
                if (!MatchExtraDamageBonus(item.Segment, m, out double value, out bool isExtra) || !isExtra || value == 0)
                {
                    continue;
                }

                if (IsExcludedClause(item.Segment, m, "召唤物", "魔灵"))
                {
                    continue;
                }

                contributions.Add(CreateContribution(item, StatAffixContributionKind.Extra, value));
            }
        }

        if (additional is { Count: > 0 }) contributions.AddRange(additional);
        int extraCount = contributions.Count;
        double extraFactor = ProductFactor(contributions);
        double doubleChance = Math.Clamp(doubleRawSum, 0, 100);
        double doubleFactor = 1 + doubleChance / 100.0;
        if (doubleChance > 0)
        {
            contributions.Add(new StatAffixContribution(
                SourceTab: "汇总", SourceBadge: "独立乘区", ItemTitle: "双倍几率",
                SlotLabel: "双倍几率", TierBadge: doubleRawSum > 100 ? $"合计 {Num(doubleRawSum)}%（已封顶）" : $"合计 {Num(doubleRawSum)}%",
                AffixName: "双倍几率",
                Text: $"双倍几率独立乘区 ×{doubleFactor.ToString("0.##", CultureInfo.InvariantCulture)}（折算增益最多 +100%）",
                Kind: StatAffixContributionKind.Extra, Value: doubleChance, Multiplier: 1, CustomLabel: "双倍几率"));
        }

        double totalFactor = extraFactor * doubleFactor;
        double bonus = (totalFactor - 1) * 100;
        if (double.IsNaN(bonus)) bonus = 0;
        string text = Signed(bonus) + "%";

        return new StatAffixResult(
            CalcAffixStatRow.ExtraDamageBonus, "额外伤害加成", text, bonus, 0, bonus, totalFactor,
            "基础乘区", "×1", "无额外词缀与双倍几率时乘区为 ×1",
            "额外词缀条数", "匹配到的「额外」伤害词缀条数（不含下方双倍几率汇总项）", extraCount + " 条",
            "乘区总增益", $"额外词缀乘区 ×{Num(extraFactor)} × 双倍几率乘区 ×{Num(doubleFactor)}", text,
            "合计额外伤害加成", "额外词缀与双倍几率独立相乘折算",
            "公式：总额外伤害加成 = [Π（1 + 各额外词缀% ÷ 100） ×（1 + 有效双倍几率% ÷ 100） − 1] × 100%。统计带「额外」的伤害词缀（含激发/光环技能与普通词缀中的通用/类型「额外 …伤害」，不含暴击伤害、双倍几率词缀本身与召唤物/魔灵词缀）以及「双倍几率」独立乘区（双倍几率百分点相加并封顶 100%，故双倍几率带来的折算增益最大为 +100%）。",
            "当前词缀列表中暂无带「额外」的伤害词缀或双倍几率词缀。",
            contributions);
    }

    private static StatAffixResult CalcAttacksPerSecond(
        SegmentItem[] segments, Skill? selectedSkill, int selectedSkillLevel, IReadOnlyList<StatAffixContribution>? additional = null)
    {
        double baseSpeed = 0;
        if (selectedSkill is not null && double.TryParse(selectedSkill.Stat("施法速度"), NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
        {
            baseSpeed = Math.Max(0, parsed);
        }

        return CalcFlatPercentRow(
            CalcAffixStatRow.AttacksPerSecond, "每秒攻击速度", "%", segments, MatchAttackSpeed, HasAttackSpeedText,
            baseValue: baseSpeed, baseLabel: "技能基础攻击速度",
            baseFormula: selectedSkill is null
                ? "未选择主动技能时基础攻击速度按 0 计（可在上方选择技能栏中的主动技能）"
                : $"{selectedSkill.Name}（Lv.{Math.Max(1, selectedSkillLevel)}）面板速度 {Num(baseSpeed)} 次/秒",
            resultUnit: " 次/秒", roundResult: false,
            formulaHint: "公式：每秒攻击速度 = 技能基础速度 ×（1 + 攻击速度提高% ÷ 100）× Π（1 + 额外攻击速度% ÷ 100）。计入「攻击速度」「攻击与施法速度 / 攻击和施法速度」词缀；未选技能时基础速度为 0。",
            additional: additional);
    }

    private static StatAffixResult CalcCastsPerSecond(
        SegmentItem[] segments, Skill? selectedSkill, int selectedSkillLevel, IReadOnlyList<StatAffixContribution>? additional = null)
    {
        double baseSpeed = 0;
        if (selectedSkill is not null && double.TryParse(selectedSkill.Stat("施法速度"), NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
        {
            baseSpeed = Math.Max(0, parsed);
        }

        StatAffixResult core = CalcFlatPercentRow(
            CalcAffixStatRow.CastsPerSecond, "每秒施法速度", "%", segments, MatchCastSpeed, HasCastSpeedText,
            baseValue: baseSpeed, baseLabel: "技能基础施法速度",
            baseFormula: selectedSkill is null
                ? "未选择主动技能时基础施法速度按 0 计（可在上方选择技能栏中的主动技能）"
                : $"{selectedSkill.Name}（Lv.{Math.Max(1, selectedSkillLevel)}）面板施法速度 {Num(baseSpeed)} 次/秒",
            resultUnit: " 次/秒", roundResult: false,
            formulaHint: "公式：每秒施法速度 = 技能基础施法速度 ×（1 + 施法速度提高% ÷ 100）× Π（1 + 额外施法速度% ÷ 100）。计入「施法速度」「攻击与施法速度 / 攻击和施法速度」词缀（含条件触发词缀，未选技能时基础速度为 0）。",
            additional: additional);

        return core;
    }

    private static StatAffixResult CalcAttackCritChance(SegmentItem[] segments, IReadOnlyList<StatAffixContribution>? additional = null)
    {
        var contributions = new List<StatAffixContribution>();
        foreach (SegmentItem item in segments)
        {
            if (!item.Segment.Contains("暴击值", StringComparison.Ordinal)) continue;
            foreach (Match m in AttackCritValuePattern.Matches(item.Segment))
            {
                if (!TryGetSignedValue(item.Segment, m, out double value) || value == 0 || IsExcludedClause(item.Segment, m, "召唤物", "魔灵"))
                {
                    continue;
                }

                // 「法术暴击值」不应计入攻击暴击值；但「攻击和法术暴击值」同时作用于攻击与法术。
                string clause = item.Segment;
                if (clause.Contains("法术暴击值", StringComparison.Ordinal)
                    && !clause.Contains("攻击和法术暴击值", StringComparison.Ordinal)
                    && !clause.Contains("攻击与法术暴击值", StringComparison.Ordinal))
                {
                    continue;
                }

                bool isPct = m.Groups["pct"].Value == "%";
                StatAffixContributionKind kind = !isPct
                    ? StatAffixContributionKind.Flat
                    : IsExtraMatch(item.Segment, m) ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent;
                contributions.Add(CreateContribution(item, kind, value));
            }
        }

        if (additional is { Count: > 0 }) contributions.AddRange(additional);
        AccumulateKinds(contributions, out double flat, out double pct, out double extraFactor, out _);
        double finalCritValue = Math.Max(0, (GameConstants.DefaultBaseCritValue + flat) * (1 + pct / 100.0) * extraFactor);
        double chance = Math.Clamp(finalCritValue / 100.0, 0, 100); // 10000 暴击值 = 100% → 100 暴击值 = 1%

        return new StatAffixResult(
            CalcAffixStatRow.AttackCritChance, "攻击暴击率", Num(chance) + "%", chance, flat, pct, extraFactor,
            "基础暴击值", Num(GameConstants.DefaultBaseCritValue), "默认基础暴击值 500（100 暴击值 = 1% 暴击率）",
            "固定暴击值合计", "「+N 攻击/通用暴击值」固定值相加", Signed(flat),
            "暴击值提高%", "「+N% 攻击/通用暴击值」百分比相加", Signed(pct) + "%",
            "攻击暴击率", $"最终暴击值 {Num(finalCritValue)} ÷ 100，上限 100%",
            "公式：最终暴击值 =（基础暴击值 500 + 固定攻击/通用暴击值合计）×（1 + 暴击值提高% ÷ 100）× 额外乘区；攻击暴击率 = clamp(最终暴击值 ÷ 100, 0%, 100%)。排除法术暴击值与召唤物/魔灵暴击值。基础 500 + 固定值 / 百分比 / 额外与附加特性贡献共同生效。",
            "当前词缀列表中暂无影响攻击暴击值的词缀（如「+15% 攻击暴击值」「+100 暴击值」）。",
            contributions);
    }

    private static StatAffixResult CalcAttackCritDamage(SegmentItem[] segments)
    {
        var contributions = new List<StatAffixContribution>();
        foreach (SegmentItem item in segments)
        {
            if (!item.Segment.Contains("暴击伤害", StringComparison.Ordinal)) continue;
            foreach (Match m in AttackCritDamagePattern.Matches(item.Segment))
            {
                if (m.Groups["pct"].Value != "%" || !TryGetSignedValue(item.Segment, m, out double value) || value == 0)
                {
                    continue;
                }

                if (IsExcludedClause(item.Segment, m, "召唤物", "魔灵") || item.Segment.Contains("减免", StringComparison.Ordinal))
                {
                    continue;
                }

                if (item.Segment.Contains("法术暴击伤害", StringComparison.Ordinal)
                    && !item.Segment.Contains("攻击和法术暴击伤害", StringComparison.Ordinal)
                    && !item.Segment.Contains("攻击与法术暴击伤害", StringComparison.Ordinal))
                {
                    continue;
                }

                bool isExtra = IsExtraMatch(item.Segment, m);
                contributions.Add(CreateContribution(item, isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value));
            }
        }

        AccumulateKinds(contributions, out _, out double pct, out double extraFactor, out _);
        double result = (GameConstants.DefaultCritDamagePercent + pct) * extraFactor;
        if (double.IsNaN(result) || result < 100) result = Math.Max(0, result);
        string text = Num(result) + "%";

        return new StatAffixResult(
            CalcAffixStatRow.AttackCritDamage, "攻击暴击伤害", text, result, 0, pct, extraFactor,
            "基础暴击伤害", GameConstants.DefaultCritDamagePercent.ToString("0.#", CultureInfo.InvariantCulture) + "%", "游戏基础暴击伤害为 150%",
            "词缀条数", "匹配的暴击伤害词缀条数", contributions.Count + " 条",
            "暴击伤害加成合计", "攻击暴击伤害与通用暴击伤害百分点相加", Signed(pct) + "%",
            "攻击暴击伤害", "基础 150% + 加成合计（额外词缀另乘）",
            "公式：攻击暴击伤害 =（基础暴击伤害 150% + 攻击/通用暴击伤害加成合计）× Π（1 + 额外暴击伤害% ÷ 100）。排除法术暴击伤害、减免与召唤物/魔灵暴击伤害。",
            "当前词缀列表中暂无影响攻击暴击伤害的词缀（如「+20% 攻击暴击伤害」「+15% 暴击伤害」）。",
            contributions);
    }

    private static StatAffixResult CalcSpellCritChance(SegmentItem[] segments, IReadOnlyList<StatAffixContribution>? additional = null)
    {
        var contributions = new List<StatAffixContribution>();
        foreach (SegmentItem item in segments)
        {
            if (!item.Segment.Contains("暴击值", StringComparison.Ordinal)) continue;
            foreach (Match m in CritValuePattern.Matches(item.Segment))
            {
                if (!TryGetSignedValue(item.Segment, m, out double value) || value == 0 || IsExcludedClause(item.Segment, m, "召唤物", "魔灵"))
                {
                    continue;
                }

                bool isPct = m.Groups["pct"].Value == "%";
                StatAffixContributionKind kind = !isPct
                    ? StatAffixContributionKind.Flat
                    : IsExtraMatch(item.Segment, m) ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent;
                contributions.Add(CreateContribution(item, kind, value));
            }
        }

        if (additional is { Count: > 0 }) contributions.AddRange(additional);
        AccumulateKinds(contributions, out double flat, out double pct, out double extraFactor, out _);
        double finalCritValue = Math.Max(0, (GameConstants.DefaultBaseCritValue + flat) * (1 + pct / 100.0) * extraFactor);
        double chance = Math.Clamp(finalCritValue / 100.0, 0, 100); // 10000 暴击值 = 100% → 100 暴击值 = 1%
        string chanceText = Num(chance) + "%";

        return new StatAffixResult(
            CalcAffixStatRow.SpellCritChance, "法术暴击率", chanceText, chance, flat, pct, extraFactor,
            "基础暴击值", Num(GameConstants.DefaultBaseCritValue), "默认基础暴击值 500（100 暴击值 = 1% 暴击率）",
            "固定暴击值合计", "「+N 法术/通用暴击值」固定值相加", Signed(flat),
            "暴击值提高%", "「+N% 法术/通用暴击值」百分比相加", Signed(pct) + "%",
            "法术暴击率", $"最终暴击值 {Num(finalCritValue)} ÷ 100，上限 100%",
            "公式：最终暴击值 =（基础暴击值 500 + 固定暴击值合计）×（1 + 暴击值提高% ÷ 100）× 额外乘区；法术暴击率 = clamp(最终暴击值 ÷ 10000 × 100%, 0%, 100%)。计入法术暴击值与通用暴击值（含固定与百分比），排除攻击暴击值。",
            "当前词缀列表中暂无影响法术暴击值的词缀（如「+15% 法术暴击值」「+100 暴击值」）。",
            contributions);
    }

    private static StatAffixResult CalcSpellCritDamage(SegmentItem[] segments)
    {
        var contributions = new List<StatAffixContribution>();
        foreach (SegmentItem item in segments)
        {
            if (!item.Segment.Contains("暴击伤害", StringComparison.Ordinal)) continue;
            foreach (Match m in CritDamagePattern.Matches(item.Segment))
            {
                if (m.Groups["pct"].Value != "%" || !TryGetSignedValue(item.Segment, m, out double value) || value == 0)
                {
                    continue;
                }

                if (IsExcludedClause(item.Segment, m, "召唤物", "魔灵") || item.Segment.Contains("减免", StringComparison.Ordinal))
                {
                    continue;
                }

                bool isExtra = IsExtraMatch(item.Segment, m);
                contributions.Add(CreateContribution(item, isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value));
            }
        }

        AccumulateKinds(contributions, out _, out double pct, out double extraFactor, out _);
        double result = (GameConstants.DefaultCritDamagePercent + pct) * extraFactor;
        if (double.IsNaN(result) || result < 100) result = Math.Max(0, result);
        string text = Num(result) + "%";

        return new StatAffixResult(
            CalcAffixStatRow.SpellCritDamage, "法术暴击伤害", text, result, 0, pct, extraFactor,
            "基础暴击伤害", GameConstants.DefaultCritDamagePercent.ToString("0.#", CultureInfo.InvariantCulture) + "%", "游戏基础暴击伤害为 150%",
            "词缀条数", "匹配的暴击伤害词缀条数", contributions.Count + " 条",
            "暴击伤害加成合计", "法术暴击伤害与通用暴击伤害百分点相加", Signed(pct) + "%",
            "法术暴击伤害", "基础 150% + 加成合计（额外词缀另乘）",
            "公式：法术暴击伤害 =（基础暴击伤害 150% + 暴击伤害加成合计）× Π（1 + 额外暴击伤害% ÷ 100）。计入「法术暴击伤害」「暴击伤害」「攻击与法术暴击伤害」百分比词缀，排除「暴击伤害减免」与攻击专属暴击伤害。",
            "当前词缀列表中暂无影响法术暴击伤害的词缀（如「+20% 法术暴击伤害」「+15% 暴击伤害」）。",
            contributions);
    }

    // ==================== 文本匹配器与正则 ====================

    // 全部正则静态缓存一次，绝不在分句/匹配循环里 new Regex（尤其禁止循环内 RegexOptions.Compiled）
    private static readonly Regex MoveSpeedRegex = BuildPercentRegex("移动速度");
    private static readonly Regex SkillRangeRegex = BuildPercentRegex("技能范围");
    private static readonly Regex ArmorRegex = BuildArmorRegex();
    private static readonly Regex EvasionRegex = BuildEvasionRegex();
    private static readonly Regex GeneralDamageReductionRegex = BuildPercentRegex("受到的伤害");
    private static readonly Regex HitDamageReductionRegex = BuildPercentRegex(HitTakenLabel);
    private static readonly Regex DotDamageReductionRegex = BuildPercentRegex("受到的持续伤害");
    private static readonly Regex SpellDamageRegex = BuildPercentRegex("法术伤害");
    private static readonly Regex AttackDamageRegex = BuildPercentRegex("攻击伤害");
    private static readonly Regex WitherDamageRegex = BuildDamageRowRegex("凋零伤害", "凋零");
    private static readonly Regex IgniteDamageRegex = BuildDamageRowRegex("点燃伤害", "点燃");
    private static readonly Regex TraumaDamageRegex = BuildDamageRowRegex("创伤伤害", "创伤");
    private static readonly Regex GeneralDamagePercentRegex = BuildPercentRegex("伤害");
    private static readonly Regex ExtraDamageBonusRegex = BuildExtraDamageBonusRegex();
    private static readonly Regex CastSpeedPercentRegex = BuildPercentRegex("(?:额外)?" + CastSpeedLabel);
    private static readonly Regex AttackSpeedPercentRegex = BuildPercentRegex("(?:额外)?" + AttackSpeedLabel);

    private static Regex MatcherRegexFor(CalcAffixStatRow row)
    {
        return row switch
        {
            CalcAffixStatRow.MoveSpeed => MoveSpeedRegex,
            CalcAffixStatRow.SkillRange => SkillRangeRegex,
            CalcAffixStatRow.Armor => ArmorRegex,
            CalcAffixStatRow.Evasion => EvasionRegex,
            CalcAffixStatRow.DamageReduction => GeneralDamageReductionRegex,
            CalcAffixStatRow.HitDamageReduction => HitDamageReductionRegex,
            CalcAffixStatRow.DotDamageReduction => DotDamageReductionRegex,
            CalcAffixStatRow.SpellDamage => SpellDamageRegex,
            CalcAffixStatRow.AttackDamage => AttackDamageRegex,
            CalcAffixStatRow.WitherDamage => WitherDamageRegex,
            CalcAffixStatRow.IgniteDamage => IgniteDamageRegex,
            CalcAffixStatRow.TraumaDamage => TraumaDamageRegex,
            CalcAffixStatRow.DamageBonus or CalcAffixStatRow.CoreOutput => GeneralDamagePercentRegex,
            CalcAffixStatRow.ExtraDamageBonus => ExtraDamageBonusRegex,
            CalcAffixStatRow.DoubleDamageChance => DoubleChancePattern,
            CalcAffixStatRow.CastSpeedBonus or CalcAffixStatRow.ExtraCastSpeedBonus or CalcAffixStatRow.CastsPerSecond
                => CastSpeedPercentRegex,
            CalcAffixStatRow.AttackSpeedBonus or CalcAffixStatRow.ExtraAttackSpeedBonus or CalcAffixStatRow.AttacksPerSecond
                => AttackSpeedPercentRegex,
            _ => throw new ArgumentOutOfRangeException(nameof(row), row, "该行不使用通用匹配正则。"),
        };
    }

    // 廉价字面量预筛：全部候选正则的必要条件（不含目标字面量时分句绝不可能命中正则）
    private static bool HasMoveSpeedText(string s) => s.Contains("移动速度", StringComparison.Ordinal);
    private static bool HasSkillRangeText(string s) => s.Contains("技能范围", StringComparison.Ordinal);
    private static bool HasArmorText(string s) => s.Contains("护甲", StringComparison.Ordinal) || s.Contains("防御值", StringComparison.Ordinal);
    private static bool HasEvasionText(string s) => s.Contains("闪避", StringComparison.Ordinal) || s.Contains("防御值", StringComparison.Ordinal);
    private static bool HasCastSpeedText(string s) => s.Contains("施法速度", StringComparison.Ordinal);
    private static bool HasAttackSpeedText(string s)
        => s.Contains("攻击速度", StringComparison.Ordinal) || s.Contains("攻击与施法速度", StringComparison.Ordinal) || s.Contains("攻击和施法速度", StringComparison.Ordinal);
    private static bool HasSpellDamageText(string s) => s.Contains("法术伤害", StringComparison.Ordinal);
    private static bool HasAttackDamageText(string s) => s.Contains("攻击伤害", StringComparison.Ordinal);
    private static bool HasWitherText(string s) => s.Contains("凋零", StringComparison.Ordinal);
    private static bool HasIgniteText(string s) => s.Contains("点燃", StringComparison.Ordinal);
    private static bool HasTraumaText(string s) => s.Contains("创伤", StringComparison.Ordinal);
    private static bool HasPercentDamageText(string s)
        => s.Contains('%') && s.Contains("伤害", StringComparison.Ordinal);

    private const string CastSpeedLabel = @"(?:攻击[与和]施法速度|施法速度)";
    private const string AttackSpeedLabel = @"(?:攻击[与和]施法速度|攻击速度)";

    private const string HitTakenLabel =
        @"受到的(?:物理|元素|火焰|冰冷|冰霜|闪电|腐蚀|攻击|法术)(?:[与和、](?:物理|元素|火焰|冰冷|冰霜|闪电|腐蚀))*伤害";

    private static Regex BuildPercentRegex(string label)
        => new(@"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%)\s*(?<label>" + label + @")(?![\u4e00-\u9fff])",
            RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 额外伤害加成同时收录「额外 …% 伤害」与「额外 …% 法术/攻击/腐蚀/元素等伤害」（排除暴击伤害由匹配器负责）
    private static Regex BuildExtraDamageBonusRegex()
        => new(@"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%)\s*(?<label>[\u4e00-\u9fff]*伤害)(?![\u4e00-\u9fff])",
            RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex DoubleChancePattern = new(
        @"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%)\s*(?<label>几率造成双倍伤害|双倍伤害几率)(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static Regex BuildArmorRegex()
        => new(@"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%?)\s*(?<label>(?:该装备)?护甲值|(?:点)?(?:护甲和闪避值|护甲与闪避值)|防御值)(?![\u4e00-\u9fff])",
            RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static Regex BuildEvasionRegex()
        => new(@"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%?)\s*(?<label>(?:该装备)?闪避值|(?:点)?(?:护甲和闪避值|护甲与闪避值)|防御值)(?![\u4e00-\u9fff])",
            RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex AttributePattern = new(
        @"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%?)\s*点?(?<label>(?:力量|敏捷|智慧)(?:[与和、](?:力量|敏捷|智慧))*)(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex CritValuePattern = new(
        @"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%?)\s*点?(?<label>法术暴击值|攻击[与和]法术暴击值|暴击值)(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex CritDamagePattern = new(
        @"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%?)\s*(?<label>法术暴击伤害|攻击[与和]法术暴击伤害|暴击伤害)(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex AttackCritValuePattern = new(
        @"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%?)\s*点?(?<label>远程攻击暴击值|该装备攻击暴击值|攻击暴击值|攻击[与和]法术暴击值|暴击值)(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex AttackCritDamagePattern = new(
        @"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%?)\s*(?<label>攻击暴击伤害|攻击[与和]法术暴击伤害|暴击伤害)(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static Regex BuildDamageRowRegex(string label, string baseKeyword)
        => new(
            @"(?:(?<outer>[+-])\s*)?(?:(?<baseLo>\d+(?:\.\d+)?)\s*[-~]\s*(?<baseHi>\d+(?:\.\d+)?)\s*基础" + baseKeyword + @"伤害|" + NumAlternation + @"\s*(?<pct>%)\s*(?<label>" + label + @"))(?![\u4e00-\u9fff])",
            RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static bool MatchMoveSpeed(string segment, Match m, out double value, out bool isExtra)
        => MatchCommonPercent(segment, m, out value, out isExtra);

    private static bool MatchSkillRange(string segment, Match m, out double value, out bool isExtra)
        => MatchCommonPercent(segment, m, out value, out isExtra);

    private static bool MatchAttackSpeed(string segment, Match m, out double value, out bool isExtra)
        => MatchCommonPercent(segment, m, out value, out isExtra);

    private static bool MatchCastSpeed(string segment, Match m, out double value, out bool isExtra)
        => MatchCommonPercent(segment, m, out value, out isExtra);

    private static bool MatchArmor(string segment, Match m, out double value, out bool isExtra)
    {
        value = 0;
        isExtra = false;
        if (!TryGetSignedValue(segment, m, out value) || IsExcludedClause(segment, m, "召唤物", "魔灵"))
        {
            value = 0;
            return false;
        }

        string clause = ClauseAround(segment, m);
        if (clause.Contains("穿透", StringComparison.Ordinal)
            || clause.Contains("有效率", StringComparison.Ordinal)
            || clause.Contains("护甲减伤", StringComparison.Ordinal))
        {
            value = 0;
            return false;
        }

        isExtra = m.Groups["pct"].Value == "%" && IsExtraMatch(segment, m);
        return true;
    }

    private static bool MatchEvasion(string segment, Match m, out double value, out bool isExtra)
    {
        value = 0;
        isExtra = false;
        if (!TryGetSignedValue(segment, m, out value) || IsExcludedClause(segment, m, "召唤物", "魔灵"))
        {
            value = 0;
            return false;
        }

        string clause = ClauseAround(segment, m);
        if (clause.Contains("上限", StringComparison.Ordinal) || clause.Contains("无法闪避", StringComparison.Ordinal))
        {
            value = 0;
            return false;
        }

        isExtra = m.Groups["pct"].Value == "%" && IsExtraMatch(segment, m);
        return true;
    }

    private static bool MatchExtraDamageBonus(string segment, Match m, out double value, out bool isExtra)
    {
        value = 0;
        isExtra = false;
        if (m.Groups["label"].Value.Contains("暴击伤害", StringComparison.Ordinal))
        {
            return false;
        }

        // 双倍几率词缀由双倍几率独立乘区统一折算（上限 100%），避免在此重复计入
        if (m.Groups["label"].Value.Contains("双倍伤害", StringComparison.Ordinal))
        {
            return false;
        }

        // 「召唤物」可能出现在数字前（召唤物额外…）或数字后标签里（额外…召唤物伤害），按当前分句排除
        string clause = ClauseAround(segment, m);
        if (clause.Contains("召唤物", StringComparison.Ordinal) || clause.Contains("魔灵", StringComparison.Ordinal))
        {
            return false;
        }

        return MatchCommonPercent(segment, m, out value, out isExtra);
    }

    private static bool MatchLabeledPercent(string segment, Match m, string label, out double value, out bool isExtra)
        => MatchCommonPercent(segment, m, out value, out isExtra);

    private static bool MatchCommonPercent(string segment, Match m, out double value, out bool isExtra)
    {
        value = 0;
        isExtra = false;
        if (m.Groups["pct"].Value != "%" || !TryGetSignedValue(segment, m, out value) || IsExcludedClause(segment, m, "召唤物", "魔灵"))
        {
            value = 0;
            return false;
        }

        isExtra = IsExtraMatch(segment, m);
        return true;
    }

    private static double? MatchGeneralDamageReduction(string segment, Match m)
        => MatchReductionCommon(segment, m);

    private static double? MatchHitDamageReduction(string segment, Match m)
        => MatchReductionCommon(segment, m);

    private static double? MatchDotDamageReduction(string segment, Match m)
        => MatchReductionCommon(segment, m);

    private static double? MatchReductionCommon(string segment, Match m)
    {
        if (m.Groups["pct"].Value != "%")
        {
            return null;
        }

        if (!TryGetSignedValue(segment, m, out double raw) || raw >= 0)
        {
            return null; // 只收负向承伤（= 减伤），排除正向承伤增加
        }

        if (IsExcludedClause(segment, m, "敌人", "召唤物", "魔灵", "宠物", "转化", "转移"))
        {
            return null;
        }

        return -raw; // 转为正向减伤百分点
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
            bool atLineOrClauseStart = clauseBefore.Length == 0;
            bool afterExtraKeyword = clauseBefore.EndsWith("额外", StringComparison.Ordinal);
            if (!atLineOrClauseStart && !afterExtraKeyword)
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

    private static bool IsExtraMatch(string segment, Match match)
        => ExtraKeywordMatcher.IsExtra(segment, match);

    /// <summary>只检查当前分句（逗号 / 分号 / 斜杠之前的片段）中的排除关键字，避免同一行其他分句误伤。</summary>
    private static bool IsExcludedClause(string segment, Match match, params string[] keywords)
    {
        string clause = ClauseBefore(segment, match.Index);
        foreach (string kw in keywords)
        {
            if (clause.Contains(kw, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static string ClauseBefore(string segment, int matchIndex)
    {
        string before = segment[..matchIndex];
        int sep = LastSeparatorIndex(before);
        return sep >= 0 ? before[(sep + 1)..] : before;
    }

    private static string ClauseAround(string segment, Match match)
    {
        string before = ClauseBefore(segment, match.Index);
        string after = segment[(match.Index + match.Length)..];
        int endSep = after.IndexOfAny(ClauseEndSeparators);
        if (endSep >= 0)
        {
            after = after[..endSep];
        }

        return before + segment[match.Index..(match.Index + match.Length)] + after;
    }

    private static readonly char[] ClauseSeparators = { '，', ',', '；', ';', '\n' };
    private static readonly char[] ClauseEndSeparators = { '，', ',', '；', ';' };

    private static int LastSeparatorIndex(string text)
    {
        int best = -1;
        foreach (char c in ClauseSeparators)
        {
            int idx = text.LastIndexOf(c);
            if (idx > best) best = idx;
        }

        // 处理「 / 」复合分隔
        int slash = text.LastIndexOf(" / ", StringComparison.Ordinal);
        return slash > best ? slash + 2 : best;
    }

    private static double ParseDouble(string s)
        => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0;

    private static double ProductFactor(IEnumerable<StatAffixContribution> extras)
    {
        double factor = 1.0;
        foreach (StatAffixContribution c in extras)
        {
            factor *= Math.Max(0.0, 1.0 + c.TotalValue / 100.0);
        }

        return factor;
    }

    private static void AccumulateKinds(
        IReadOnlyList<StatAffixContribution> items,
        out double flat, out double pct, out double extraFactor, out int extraCount)
    {
        double f = 0, p = 0, ef = 1.0;
        int ec = 0;
        for (int i = 0; i < items.Count; i++)
        {
            StatAffixContribution c = items[i];
            double total = c.TotalValue;
            switch (c.Kind)
            {
                case StatAffixContributionKind.Flat:
                    f += total;
                    break;
                case StatAffixContributionKind.Percent:
                    p += total;
                    break;
                case StatAffixContributionKind.Extra:
                    ef *= Math.Max(0.0, 1.0 + total / 100.0);
                    ec++;
                    break;
            }
        }

        flat = f;
        pct = p;
        extraFactor = ef;
        extraCount = ec;
    }

    private sealed class SegmentItem
    {
        public required string Segment { get; init; }
        public required BuildAffixGroup Group { get; init; }
        public required BuildAffixLine Line { get; init; }
        public required int Mult { get; init; }
        public int StackScale { get; init; } = 1;
    }

    /// <summary>一次把词缀列表拆成扁平分段数组并预计算天赋点数放大倍数，供全部计算行复用；勾选祝福时按层数判定条件并放大每层词缀。</summary>
    private static SegmentItem[] MaterializeSegments(BuildAffixList list, BlessingSnapshot? blessings = null)
    {
        BlessingCaps? caps = blessings is { HasAnyEnabled: true } ? BlessingSegmentEvaluator.ComputeCaps(list) : null;
        var result = new List<SegmentItem>();
        foreach (BuildAffixGroup group in list.Groups)
        {
            foreach (BuildAffixLine line in group.Lines)
            {
                if (line.IsEmpty || !line.IncludeInCalculation || string.IsNullOrWhiteSpace(line.Text))
                {
                    continue;
                }

                int mult = PointsMultiplier(line.TierBadge);
                foreach (string rawSegment in line.Text.Split('\n'))
                {
                    string segment = rawSegment.Trim();
                    if (segment.Length > 0)
                    {
                        int stackScale = 1;
                        if (caps is not null && !BlessingSegmentEvaluator.TryEvaluate(segment, blessings!, caps, out stackScale))
                        {
                            continue;
                        }

                        result.Add(new SegmentItem { Segment = segment, Group = group, Line = line, Mult = mult, StackScale = stackScale });
                    }
                }
            }
        }

        return result.ToArray();
    }

    private static StatAffixContribution CreateContribution(
        SegmentItem item,
        StatAffixContributionKind kind, double value)
        => new(
            item.Group.SourceTab, item.Group.ItemTitle, item.Group.SourceBadge, item.Line.SlotLabel, item.Line.TierBadge,
            item.Line.Name, item.Line.Text, kind, value * item.StackScale, item.Mult);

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

    private static string Num(double value)
    {
        if (Math.Abs(value) < 1e-9) value = 0;
        return value.ToString("0.##", CultureInfo.InvariantCulture);
    }

    private static string Signed(double value)
        => (value > 1e-9 ? "+" : string.Empty) + Num(value);
}
