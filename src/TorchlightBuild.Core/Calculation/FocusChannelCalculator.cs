using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using TorchlightBuild.Core.Talents;

namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 贯注页建模所需的战斗频率上下文（与所选贯注技能本身无关的外部触发条件）。
/// <list type="bullet">
///   <item><c>ActionRate</c>：通用攻击 / 施法 / 击中频率（次/秒）；由当前结果中的每秒频率或通用施法速度折算，作为「击中 / 使用其他技能」类充能事件的上限。</item>
///   <item><c>MoveSpeedMetersPerSecond</c>：角色移动速度（米/秒），供「雷霆贯注 · 每移动 2 米获得 5 点贯注值」折算。</item>
///   <item><c>IgniteChancePercent</c>：点燃几率（百分点），供「熔火贯注 · 造成点燃时获得贯注值」折算；超过 100% 按 100% 计。</item>
/// </list>
/// </summary>
public sealed record FocusChannelCombatContext(
    double ActionRate = 1.0,
    double MoveSpeedMetersPerSecond = GameConstants.BaseMovementSpeed,
    double IgniteChancePercent = 0.0);

/// <summary>
/// 计算页「贯注」菜单（仅选择贯注技能时显示）的 5 行建模结果：
/// 贯注速度合 / 额外贯注速度乘积 / 额外贯注几率 / 每次贯注值 / 每秒触发次数。
/// </summary>
public sealed record FocusChannelResult(
    IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> Rows,
    double ChannelSpeedSumPercent,
    double ExtraChannelSpeedFactor,
    double ExtraTriggerChancePercent,
    double ChargePerGain,
    double TriggersPerSecond,
    string ModelSummary,
    bool IsFlameFocus = false,
    double BaseTriggersPerSecond = 0);

/// <summary>
/// 「贯注」菜单逐行建模（2027-01-02 用户口径）。
/// <list type="bullet">
///   <item>贯注速度 = Σ「贯注速度」普通提高（含词缀与所选技能有效辅助「被辅助技能 +N% 贯注速度」）。</item>
///   <item>额外贯注速度 = Π(1 + 额外贯注速度% ÷ 100)，即额外贯注速度的乘积。</item>
///   <item>额外贯注几率 = 凡夫的梦「触发贯注技能时有 (30-40)% 几率额外触发一次；对贯注速度加成的 50% 作用于额外触发几率」，
///         按 基础几率 + 实际贯注速度净增益 × 转换比例，封顶 100%（按超凡状态生效口径）。</item>
///   <item>每次贯注值 = 技能描述基础充能 × 贯注速度倍率，封顶 100；超出 100 的溢出值无效。
///         寒冰贯注按技能描述「每 1% 贯注速度 +1% 获得的贯注值，最多 +200%」对充能倍率封顶 3 倍。</item>
///   <item>每秒触发次数 = 有效充能速率 ÷ 每次触发消耗，受技能描述内置间隔 / 触发动作频率 / 凡夫的梦额外触发几率约束。
///         充满 100 点所需充能事件数按 <c>ceil(100 ÷ 每次贯注值)</c> 折算：例如每次 99 点与每次 50 点同为 2 次充能触发一次，溢出值不加速。</item>
/// </list>
/// </summary>
public static class FocusChannelCalculator
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);
    private static readonly RegexOptions Options = RegexOptions.Compiled | RegexOptions.CultureInvariant;
    private const string Num = AffixStatCalculator.NumAlternation;
    // 同一正则中第二个数值使用独立命名组，避免与第一个数值的 hi / num 组冲突
    private const string Num2 =
        @"(?:\(\s*(?<lo2>[+-]?\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi2>[+-]?\d+(?:\.\d+)?)\s*\)|(?<num2>[+-]?\d+(?:\.\d+)?))";
    private const double ChargeCap = 100.0;

    /// <summary>熔火贯注火焰持续秒伤的技能基础秒伤（2027-01-02 用户口径）。</summary>
    public const double FlameFocusBaseDotDps = 492.0;

    // 凡夫的梦传奇项链：超凡状态下，触发贯注技能时有 (30-40)% 几率额外触发一次；对贯注速度加成的 50% 作用于额外触发几率
    private static readonly Regex MortalsReverieRegex = new(
        @"触发贯注技能时有\s*" + Num + @"\s*%\s*几率额外触发一次[^。\n]*?对贯注速度加成的\s*" + Num2 + @"\s*%\s*作用于额外触发几率",
        Options, RegexTimeout);

    private static readonly Regex GainRegex = new(
        @"获得\s*" + Num + @"\s*点贯注值", Options, RegexTimeout);

    private static readonly Regex IntervalRegex = new(
        @"间隔\s*(?<sec>\d+(?:\.\d+)?)\s*秒", Options, RegexTimeout);

    private static readonly Regex ConsumeRegex = new(
        @"消耗\s*(?<consume>\d+(?:\.\d+)?)\s*点贯注值", Options, RegexTimeout);

    private static readonly Regex CorrosionTimerRegex = new(
        @"每隔\s*(?<sec>\d+(?:\.\d+)?)\s*秒[，,]\s*该技能获得", Options, RegexTimeout);

    private static readonly Regex CorrosionExplosionRegex = new(
        @"消耗\s*(?<consume>\d+(?:\.\d+)?)\s*点贯注值[^。\n]*?间隔\s*(?<sec>\d+(?:\.\d+)?)\s*秒", Options, RegexTimeout);

    private static readonly Regex IceStormRegex = new(
        @"每隔\s*(?<sec>\d+(?:\.\d+)?)\s*秒消耗\s*(?<consume>\d+(?:\.\d+)?)\s*点贯注值", Options, RegexTimeout);

    private static readonly Regex IceGainCapRegex = new(
        @"每\s*1\s*%\s*贯注速度\s*\+1\s*%\s*获得的贯注值[，,]\s*最多\s*\+\s*(?<cap>\d+(?:\.\d+)?)\s*%",
        Options, RegexTimeout);

    private static readonly Regex ThunderDistanceRegex = new(
        @"每移动\s*(?<meters>\d+(?:\.\d+)?)\s*米[，,]\s*该技能获得", Options, RegexTimeout);

    private static readonly Regex FlameIgniteLimitRegex = new(
        @"该效果每\s*(?<window>\d+(?:\.\d+)?)\s*秒至多触发\s*(?<times>\d+(?:\.\d+)?)\s*次",
        Options, RegexTimeout);

    private const string FlintSupportId = "Flame_Focus_Flint_Magnificent";

    private enum FocusFamily
    {
        Unknown,
        Acuteness,
        Corrosion,
        Ice,
        Thunder,
        Flame,
    }

    /// <summary>构建「贯注」菜单 5 行。若调用方已结算 <c>ChannelSpeed</c> 行，可直接传入避免重复扫描词缀。</summary>
    public static FocusChannelResult BuildRows(
        BuildAffixList list,
        Skill? focusSkill,
        int focusSkillLevel,
        IReadOnlyList<EffectiveSupport>? effectiveSupports,
        BlessingSnapshot? blessings,
        HeroTraitEffects? traitEffects,
        FocusChannelCombatContext combat,
        StatAffixResult? channelSpeedRow = null)
    {
        ArgumentNullException.ThrowIfNull(list);
        combat ??= new FocusChannelCombatContext();

        channelSpeedRow ??= SpiritSourceChannelCalculator.Calculate(list, effectiveSupports, blessings, traitEffects)
            [CalcAffixStatRow.ChannelSpeed];

        double sumPercent = channelSpeedRow.FlatTotal;
        double extraFactor = Math.Max(0, channelSpeedRow.ExtraFactor);
        double speedMultiplier = Math.Max(0, (100.0 + sumPercent) / 100.0) * extraFactor;
        double netSpeedPercent = speedMultiplier * 100.0 - 100.0;

        // 凡夫的梦：基础额外触发几率 + 实际贯注速度净增益 × 转换比例，封顶 100%
        double mortalsBaseChance = 0;
        double mortalsRatioPercent = 0;
        var mortalsContribs = new List<StatAffixContribution>();
        AffixStatCalculator.SegmentItem[] segments = AffixStatCalculator.MaterializeSegments(list, blessings, traitEffects);
        foreach (AffixStatCalculator.SegmentItem item in segments)
        {
            string segment = item.Segment;
            if (!segment.Contains("作用于额外触发几率", StringComparison.Ordinal)) continue;
            foreach (Match m in MortalsReverieRegex.Matches(segment))
            {
                double baseChance = ReadNum(m);
                double ratio = ReadNum(m, second: true);
                mortalsBaseChance += baseChance;
                mortalsRatioPercent += ratio;
                mortalsContribs.Add(new StatAffixContribution(
                    item.Group.SourceTab, item.Group.ItemTitle, item.Group.SourceBadge, item.Line.SlotLabel, item.Line.TierBadge,
                    item.Line.Name, item.Line.Text, StatAffixContributionKind.Percent, baseChance * item.StackScale, item.Mult,
                    CustomLabel: $"额外触发基础几率 {Format(baseChance)}%"));
            }
        }

        double extraChanceRaw = mortalsRatioPercent > 0
            ? mortalsBaseChance + Math.Max(0, netSpeedPercent) * mortalsRatioPercent / 100.0
            : 0;
        double extraChance = Math.Min(ChargeCap, Math.Max(0, extraChanceRaw));

        FocusModel model = FocusModel.Resolve(focusSkill, focusSkillLevel, effectiveSupports);
        double effectiveSpeedMultiplier = speedMultiplier;
        if (model.GainSpeedCapPercent > 0)
        {
            effectiveSpeedMultiplier = Math.Min(effectiveSpeedMultiplier, 1.0 + model.GainSpeedCapPercent / 100.0);
        }

        double gainRaw = model.BaseGain * effectiveSpeedMultiplier;
        double gain = Math.Min(ChargeCap, gainRaw);
        // 减去极小 epsilon 避免 100 ÷ 49.999999999999995 等浮点边界误进下一次向上取整
        int eventsPerFull = gain > 1e-9 ? Math.Max(1, (int)Math.Ceiling(ChargeCap / gain - 1e-9)) : int.MaxValue;
        double effectiveGainPerEvent = eventsPerFull < int.MaxValue ? ChargeCap / eventsPerFull : 0;

        double eventRate = ResolveEventRate(model, combat);
        double chargeRate = eventRate * effectiveGainPerEvent;
        double baseTriggersPerSecond = model.ConsumePerTrigger > 1e-9
            ? chargeRate / model.ConsumePerTrigger
            : 0;
        if (model.TriggerIntervalSeconds > 1e-9)
        {
            baseTriggersPerSecond = Math.Min(baseTriggersPerSecond, 1.0 / model.TriggerIntervalSeconds);
        }
        baseTriggersPerSecond = Math.Min(baseTriggersPerSecond, Math.Max(0, combat.ActionRate));
        double triggersPerSecond = baseTriggersPerSecond * (1.0 + extraChance / 100.0);

        string modelSummary = model.IsKnown
            ? $"{model.Name}：每次基础 {Format(model.BaseGain)} 点 × 贯注速度倍率 ×{Format(effectiveSpeedMultiplier)} = {Format(gainRaw)} 点（按上限 100 截断为 {Format(gain)} 点，充满 100 需 {eventsPerFull} 次充能）；{model.MechanicNote}"
            : "未选择贯注技能：仅展示贯注速度、额外贯注速度与凡夫的梦转换口径";

        var rows = new Dictionary<CalcAffixStatRow, StatAffixResult>
        {
            [CalcAffixStatRow.FocusChannelSpeedSum] = BuildRow(
                CalcAffixStatRow.FocusChannelSpeedSum, "贯注速度",
                Signed(sumPercent) + "%", sumPercent,
                "基础 0%", "0%", "无贯注速度加成为 0%",
                "普通贯注速度合计", "Σ「+N% 贯注速度」词缀 + 有效辅助「被辅助技能 +N% 贯注速度」", Signed(sumPercent) + "%",
                "额外乘区不计入本行", "额外贯注速度单独见下一行", "×" + Format(extraFactor),
                "贯注速度合计", "行值 = 普通贯注速度百分点之和（不含额外乘区）",
                "公式：贯注速度合 = Σ 词缀「+N% 贯注速度」+ Σ 所选技能有效辅助「被辅助技能 +N% 贯注速度」（区间取上限、天赋按投入点数放大、辅助按有效等级与轮换覆盖率折算）。额外贯注速度见下一行。",
                "当前词缀列表与有效辅助中暂无「贯注速度」来源。",
                channelSpeedRow.Contributions),

            [CalcAffixStatRow.FocusExtraChannelSpeedFactor] = BuildRow(
                CalcAffixStatRow.FocusExtraChannelSpeedFactor, "额外贯注速度",
                "×" + extraFactor.ToString("0.###", CultureInfo.InvariantCulture), extraFactor,
                "乘区基数", "×1", "无额外贯注速度时为 ×1",
                "额外贯注速度乘积", "Π(1 + 额外贯注速度% ÷ 100)", extraFactor.ToString("0.###", CultureInfo.InvariantCulture),
                "折算净增益", "额外乘区 − 1", Signed(netSpeedPercent) + "%",
                "额外贯注速度", "行值 = 各条额外贯注速度因子 (1 + 额外% ÷ 100) 的乘积",
                "公式：额外贯注速度 = Π(1 + 每条「额外 +N% 贯注速度」÷ 100)；包括凡夫的梦「超凡状态下，额外 +(30-40)% 贯注速度」与华贵辅助「被辅助技能额外 +(24-36)% 贯注速度」。实际贯注速度倍率 = (100 + 贯注速度合) ÷ 100 × 额外贯注速度乘积。",
                "当前词缀列表与有效辅助中暂无「额外贯注速度」来源，乘区为 ×1。",
                channelSpeedRow.Contributions),

            [CalcAffixStatRow.FocusExtraTriggerChance] = BuildRow(
                CalcAffixStatRow.FocusExtraTriggerChance, "额外贯注几率",
                Format(extraChance) + "%", extraChance,
                "凡夫的梦基础几率", Signed(mortalsBaseChance) + "%", "传奇项链「触发贯注技能时有 N% 几率额外触发一次」",
                "贯注速度转换", $"实际贯注速度净增益 {Format(netSpeedPercent)}% × {Format(mortalsRatioPercent)}%", Signed(mortalsRatioPercent > 0 ? Math.Max(0, netSpeedPercent) * mortalsRatioPercent / 100.0 : 0) + "%",
                "额外触发几率", "基础几率 + 贯注速度转换，封顶 100%", Format(extraChance) + "%",
                "额外贯注几率", extraChanceRaw > ChargeCap + 1e-9 ? $"已封顶 100%（未封顶 {Format(extraChanceRaw)}%）" : "按超凡状态生效口径",
                "公式：额外贯注几率 = min(100%, 凡夫的梦基础额外触发几率 + 实际贯注速度净增益% × 对贯注速度加成的转换比例%)；转换比例取词条「对贯注速度加成的 50% 作用于额外触发几率」。按超凡状态生效口径，每秒触发次数按 (1 + 额外贯注几率 ÷ 100) 折算期望。",
                "当前装备未激活凡夫的梦「触发贯注技能时有 N% 几率额外触发一次；对贯注速度加成的 M% 作用于额外触发几率」，额外贯注几率为 0%。",
                mortalsContribs.Count > 0 ? mortalsContribs : channelSpeedRow.Contributions),

            [CalcAffixStatRow.FocusChargePerGain] = BuildRow(
                CalcAffixStatRow.FocusChargePerGain, "每次贯注值",
                model.IsKnown ? Format(gain) + " 点" : "--", gain,
                "技能描述基础充能", model.IsKnown ? Format(model.BaseGain) + " 点" : "--",
                model.IsKnown ? $"{model.Name}：{model.MechanicNote}" : "未选择贯注技能",
                "贯注速度缩放", model.IsKnown ? $"基础 × 有效贯注速度倍率 ×{Format(effectiveSpeedMultiplier)}" : "--",
                model.IsKnown ? Format(gainRaw) + " 点" : "--",
                "上限截断", "贯注值最高上限 100，溢出值无效",
                model.IsKnown ? (gainRaw > ChargeCap + 1e-9 ? $"溢出 {Format(gainRaw - ChargeCap)} 点无效" : "未溢出") : "--",
                "每次贯注值", model.IsKnown ? $"充满 100 点需 {eventsPerFull} 次充能（平均有效 {Format(effectiveGainPerEvent)} 点/次）" : "--",
                "公式：每次贯注值 = min(100, 技能描述基础获得贯注值 × 有效贯注速度倍率)；有效贯注速度倍率 = (100 + 贯注速度合) ÷ 100 × 额外贯注速度乘积（寒冰贯注按「每 1% 贯注速度 +1% 获得的贯注值，最多 +200%」封顶 ×3）。超出 100 的溢出值无效，充满 100 点所需充能次数 = ceil(100 ÷ 每次贯注值)。",
                "请先在「选择技能」下拉框中选中贯注技能。",
                channelSpeedRow.Contributions),

            [CalcAffixStatRow.FocusTriggersPerSecond] = BuildRow(
                CalcAffixStatRow.FocusTriggersPerSecond, "每秒触发次数",
                model.IsKnown ? Format(triggersPerSecond) + " 次/秒" : "--", triggersPerSecond,
                "充能事件频率", model.IsKnown ? Format(eventRate) + " 次/秒" : "--",
                model.IsKnown ? $"平均有效 {Format(effectiveGainPerEvent)} 点/次（100 ÷ ceil(100 ÷ 每次贯注值)）" : "--",
                "有效充能速率", "充能事件频率 × 平均有效每次贯注值", model.IsKnown ? Format(chargeRate) + " 点/秒" : "--",
                "每次触发消耗", "受技能描述内置间隔与触发动作频率约束",
                model.IsKnown ? Format(model.ConsumePerTrigger) + " 点" : "--",
                "每秒触发次数", model.IsKnown
                    ? $"基本 {Format(baseTriggersPerSecond)} × (1 + 额外贯注几率 {Format(extraChance)}%) = {Format(triggersPerSecond)} 次/秒"
                    : "--",
                "公式：有效充能速率 = 充能事件频率 × (100 ÷ ceil(100 ÷ 每次贯注值))；基本每秒触发次数 = min(有效充能速率 ÷ 每次触发消耗, 1 ÷ 技能内置间隔, 触发动作频率)；最终 = 基本次数 × (1 + 额外贯注几率 ÷ 100)。贯注值上限 100、溢出值无效，故每次贯注值 99 点与 50 点同为 2 次充能触发 1 次。",
                "请先在「选择技能」下拉框中选中贯注技能。",
                channelSpeedRow.Contributions),
        };

        return new FocusChannelResult(
            rows, sumPercent, extraFactor, extraChance, gain, triggersPerSecond, modelSummary,
            model.Family == FocusFamily.Flame, baseTriggersPerSecond);
    }

    /// <summary>
    /// 熔火贯注专属火焰持续秒伤（仅限熔火贯注 / 精密 熔火贯注，2027-01-02 用户口径）：
    /// 基础秒伤 492 × 每秒触发次数 × (1 + 额外贯注几率) × 技能效果持续时间系数。
    /// 因 <see cref="FocusChannelResult.TriggersPerSecond"/> 已含 (1 + 额外贯注几率 ÷ 100)，
    /// 这里直接取 492 × TriggersPerSecond × (1 + 技能效果持续时间净增益% ÷ 100)，避免额外几率被重复乘算。
    /// </summary>
    public static double CalculateFlameFocusDotDps(FocusChannelResult focus, double skillEffectDurationNetPercent)
    {
        if (focus is null || !focus.IsFlameFocus) return 0;
        double durationFactor = Math.Max(0, 1 + skillEffectDurationNetPercent / 100.0);
        return FlameFocusBaseDotDps * Math.Max(0, focus.TriggersPerSecond) * durationFactor;
    }

    private static double ResolveEventRate(FocusModel model, FocusChannelCombatContext combat)
    {
        double actionRate = Math.Max(0, combat.ActionRate);
        return model.Family switch
        {
            FocusFamily.Corrosion => 1.0 / Math.Max(0.001, model.GainIntervalSeconds),
            FocusFamily.Thunder => Math.Max(0, combat.MoveSpeedMetersPerSecond) / Math.Max(0.001, model.MetersPerGainEvent),
            FocusFamily.Flame => Math.Min(actionRate * Math.Clamp(combat.IgniteChancePercent / 100.0, 0.0, 1.0),
                model.MaxGainEventsPerSecond),
            _ => Math.Min(actionRate, model.MaxGainEventsPerSecond),
        };
    }

    private static double ReadNum(Match m, bool second = false)
    {
        string hi = second ? "hi2" : "hi";
        string num = second ? "num2" : "num";
        string raw = m.Groups[hi].Success ? m.Groups[hi].Value : m.Groups[num].Value;
        return double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : 0;
    }

    private static StatAffixResult BuildRow(
        CalcAffixStatRow row,
        string name,
        string valueText,
        double resultValue,
        string baseLabel,
        string baseValueText,
        string baseFormulaText,
        string flatLabel,
        string flatSubText,
        string flatTotalText,
        string percentLabel,
        string percentSubText,
        string percentTotalText,
        string resultLabel,
        string resultSubText,
        string formulaHint,
        string emptyHint,
        IReadOnlyList<StatAffixContribution> contributions)
        => new(
            row, name, valueText, resultValue, resultValue, resultValue, 1.0,
            baseLabel, baseValueText, baseFormulaText,
            flatLabel, flatSubText, flatTotalText,
            percentLabel, percentSubText, percentTotalText,
            resultLabel, resultSubText, formulaHint, emptyHint,
            contributions);

    private static string Signed(double value)
        => (value > 1e-9 ? "+" : string.Empty) + Format(value);

    private static string Format(double value)
    {
        if (Math.Abs(value) < 1e-9) value = 0;
        return value.ToString("0.##", CultureInfo.InvariantCulture);
    }

    private sealed record FocusModel(
        FocusFamily Family,
        string Name,
        double BaseGain,
        double GainIntervalSeconds,
        double MaxGainEventsPerSecond,
        double MetersPerGainEvent,
        double ConsumePerTrigger,
        double TriggerIntervalSeconds,
        double GainSpeedCapPercent,
        bool IsKnown,
        string MechanicNote)
    {
        public static FocusModel Unknown { get; } = new(
            FocusFamily.Unknown, "未选择贯注技能", 0, 0, 0, 0, 0, 0, 0, false, string.Empty);

        public static FocusModel Resolve(Skill? skill, int level, IReadOnlyList<EffectiveSupport>? effectiveSupports)
        {
            if (skill is null || !TalentUnlockRules.IsFocusSkill(skill))
            {
                return Unknown;
            }

            string id = skill.Id;
            if (id.StartsWith("Precise_", StringComparison.Ordinal))
            {
                id = id["Precise_".Length..];
            }

            FocusFamily family = id switch
            {
                "Acuteness_Focus" => FocusFamily.Acuteness,
                "Corrosion_Focus" => FocusFamily.Corrosion,
                "Ice_Focus" => FocusFamily.Ice,
                "Thunder_Focus" => FocusFamily.Thunder,
                "Flame_Focus" => FocusFamily.Flame,
                _ => FocusFamily.Unknown,
            };
            if (family == FocusFamily.Unknown)
            {
                return Unknown;
            }

            string text = skill.TextAt(level);
            double baseGain = MatchNum(text, GainRegex);
            bool hasFlint = effectiveSupports?.Any(s => string.Equals(s.Support.Id, FlintSupportId, StringComparison.Ordinal)) == true;

            switch (family)
            {
                case FocusFamily.Acuteness:
                {
                    double interval = MatchDouble(text, IntervalRegex, "sec", 0.2);
                    return new FocusModel(
                        family, skill.Name, baseGain,
                        GainIntervalSeconds: interval,
                        MaxGainEventsPerSecond: 1.0 / Math.Max(0.001, interval),
                        MetersPerGainEvent: 0,
                        ConsumePerTrigger: MatchDouble(text, ConsumeRegex, "consume", 100),
                        TriggerIntervalSeconds: 0,
                        GainSpeedCapPercent: 0,
                        IsKnown: true,
                        MechanicNote: "近战击中充能（带内置间隔），贯注值达到 100 后下一次近战击中消耗 100 点触发锐利打击");
                }

                case FocusFamily.Corrosion:
                {
                    double interval = MatchDouble(text, CorrosionTimerRegex, "sec", 0.1);
                    Match explosion = CorrosionExplosionRegex.Match(text);
                    double explosionConsume = explosion.Success && double.TryParse(explosion.Groups["consume"].Value,
                        NumberStyles.Float, CultureInfo.InvariantCulture, out double c) ? c : 50;
                    double explosionInterval = explosion.Success && double.TryParse(explosion.Groups["sec"].Value,
                        NumberStyles.Float, CultureInfo.InvariantCulture, out double s) ? s : 0.15;
                    return new FocusModel(
                        family, skill.Name, baseGain, interval, 1.0 / Math.Max(0.001, interval), 0,
                        ConsumePerTrigger: explosionConsume,
                        TriggerIntervalSeconds: explosionInterval,
                        GainSpeedCapPercent: 0,
                        IsKnown: true,
                        MechanicNote: $"定时充能（每 {Format(interval)} 秒）；首颗侵蚀法球需先充满 100 点，稳态按法球存在时每次消耗 {Format(explosionConsume)} 点、间隔 {Format(explosionInterval)} 秒折算爆炸频率");
                }

                case FocusFamily.Ice:
                {
                    double interval = MatchDouble(text, IntervalRegex, "sec", 0.4);
                    Match storm = IceStormRegex.Match(text);
                    double stormConsume = storm.Success && double.TryParse(storm.Groups["consume"].Value,
                        NumberStyles.Float, CultureInfo.InvariantCulture, out double c) ? c : 45;
                    double stormInterval = storm.Success && double.TryParse(storm.Groups["sec"].Value,
                        NumberStyles.Float, CultureInfo.InvariantCulture, out double s) ? s : 0.5;
                    double gainCap = MatchDouble(text, IceGainCapRegex, "cap", 200);
                    return new FocusModel(
                        family, skill.Name, baseGain, interval, 1.0 / Math.Max(0.001, interval), 0,
                        ConsumePerTrigger: stormConsume,
                        TriggerIntervalSeconds: stormInterval,
                        GainSpeedCapPercent: gainCap,
                        IsKnown: true,
                        MechanicNote: $"对冰结敌人造成伤害充能（间隔 {Format(interval)} 秒，充能倍率封顶 +{Format(gainCap)}%）；先充满 100 点创造寒冰风暴，稳态按风暴内每 {Format(stormInterval)} 秒消耗 {Format(stormConsume)} 点生成尖刺折算");
                }

                case FocusFamily.Thunder:
                {
                    double meters = MatchDouble(text, ThunderDistanceRegex, "meters", 2);
                    return new FocusModel(
                        family, skill.Name, baseGain, 0, 0, meters,
                        ConsumePerTrigger: MatchDouble(text, ConsumeRegex, "consume", 100),
                        TriggerIntervalSeconds: 0,
                        GainSpeedCapPercent: 0,
                        IsKnown: true,
                        MechanicNote: $"每移动 {Format(meters)} 米充能，按当前移动速度折算；达到 100 后使用非位移攻击技能消耗全部贯注值触发雷击");
                }

                case FocusFamily.Flame:
                {
                    Match limit = FlameIgniteLimitRegex.Match(text);
                    double window = limit.Success && double.TryParse(limit.Groups["window"].Value,
                        NumberStyles.Float, CultureInfo.InvariantCulture, out double w) ? w : 0.5;
                    double times = limit.Success && double.TryParse(limit.Groups["times"].Value,
                        NumberStyles.Float, CultureInfo.InvariantCulture, out double t) ? t : 3;
                    double maxRate = times / Math.Max(0.001, window);
                    if (hasFlint)
                    {
                        return new FocusModel(
                            family, skill.Name, baseGain, 0, maxRate, 0,
                            ConsumePerTrigger: 100,
                            TriggerIntervalSeconds: 0,
                            GainSpeedCapPercent: 0,
                            IsKnown: true,
                            MechanicNote: "造成点燃充能（每 0.5 秒至多 3 次）；已装备「熔火贯注：火石（华贵）」，击败敌人不再触发，达到 100 后其他技能击中消耗 100 点触发熔火打击");
                    }

                    return new FocusModel(
                        family, skill.Name, baseGain, 0, maxRate, 0,
                        ConsumePerTrigger: MatchDouble(text, ConsumeRegex, "consume", 40),
                        TriggerIntervalSeconds: 0,
                        GainSpeedCapPercent: 0,
                        IsKnown: true,
                        MechanicNote: "造成点燃充能（每 0.5 秒至多 3 次）；击败敌人时按每次击中击败 1 个敌人的假设消耗 40 点触发爆炸");
                }

                default:
                    return Unknown;
            }
        }

        private static double MatchNum(string text, Regex regex)
        {
            Match m = regex.Match(text);
            if (!m.Success) return 0;
            string raw = m.Groups["hi"].Success ? m.Groups["hi"].Value : m.Groups["num"].Value;
            return double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0;
        }

        private static double MatchDouble(string text, Regex regex, string group, double fallback)
        {
            Match m = regex.Match(text);
            return m.Success && double.TryParse(m.Groups[group].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double v)
                ? v : fallback;
        }
    }
}
