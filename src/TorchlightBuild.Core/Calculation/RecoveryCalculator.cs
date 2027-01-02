using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;

namespace TorchlightBuild.Core.Calculation;

/// <summary>一条参与「灵药技能每秒回复」折算的已装配主动灵药技能快照（不可变，供后台计算线程使用）。</summary>
public sealed record ElixirRegenSkillSnapshot(
    string SkillId,
    string SkillName,
    int Level,
    string Text);

/// <summary>
/// 生命 / 魔力 / 护盾每秒自然回复的一次计算结果。三行均以 <see cref="StatAffixResult"/> 形式回填到计算页词缀关联结果，
/// 因此点击任意行都可查看四卡与逐条词缀来源明细。
/// </summary>
public sealed record RecoveryCalculationResult(
    StatAffixResult LifeRegenPerSecond,
    StatAffixResult ManaRegenPerSecond,
    StatAffixResult ShieldRegenPerSecond,
    double LifeRegainPercent,
    double LifeRegainIntervalSeconds,
    double ShieldRegainPercent,
    double ShieldRegainIntervalSeconds,
    double ManaNaturalRegenSpeedPercent,
    double ShieldChargeSpeedPercent)
{
    /// <summary>按计算行键取结果（供 <c>CalculatorComputation</c> 合并）。</summary>
    public IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> ToRowMap() => new Dictionary<CalcAffixStatRow, StatAffixResult>
    {
        [CalcAffixStatRow.LifeRegenPerSecond] = LifeRegenPerSecond,
        [CalcAffixStatRow.ManaRegenPerSecond] = ManaRegenPerSecond,
        [CalcAffixStatRow.ShieldRegenPerSecond] = ShieldRegenPerSecond,
    };
}

/// <summary>
/// 生命 / 魔力 / 护盾每秒回复计算（计算页「生存」分组三行，2026-12-30 用户口径）：
/// <list type="bullet">
///   <item>每秒生命回复 = 所有每秒自然回复（基础）+ 所有每秒自然回复百分比 × 未封印生命
///     + min(生命返还合计, 30%) × 未封印生命 × 50% × (1 ÷ 生命返还间隔) × 生命通道 + 灵药技能每秒生命回复。</item>
///   <item>每秒魔力回复 =（角色基础魔力回复（7 + 1.75% × 最大魔力）+ 所有每秒自然回复魔力词条）× (1 + 魔力自然回复速度)
///     + 灵药技能每秒魔力回复；每秒自然回复魔力词条含固定值与百分比（百分比按最大魔力折算）。</item>
///   <item>每秒护盾回复 = 20% 基础护盾充能 × (1 + 护盾充能速度)
///     + min(护盾返还合计, 30%) × 护盾最大值 × 80% × (1 ÷ 护盾返还间隔)。</item>
///   <item>返还基础 0%、上限 30%、基础间隔 0.5 秒（生命 / 护盾独立）；已损失生命按未封印生命的 50% 估算（2027-01-02 用户口径），已损失护盾按最大护盾的 80% 估算。</item>
///   <item>只统计无条件数值行与可由配置项判定的祝福条件行；召唤物 / 触发 / 移动 / 受击等条件型回复暂不计入。</item>
/// </list>
/// </summary>
public static class RecoveryCalculator
{
    private const string NumAlternation =
        @"(?:\(\s*(?<lo>[+-]?\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>[+-]?\d+(?:\.\d+)?)\s*\)|(?<num>[+-]?\d+(?:\.\d+)?))";

    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    private static readonly Regex NaturalRegenRegex = new(
        @"每秒自然回复\s*" + NumAlternation + @"\s*(?<pct>%?)\s*(?<target>最大生命和最大魔力|生命和魔力|最大生命|最大魔力|生命|魔力)(?!值|回复|速度|返还)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex AuraNaturalRegenRegex = new(
        @"(?<num>\d+(?:\.\d+)?)\s*(?<target>生命|魔力)每秒自然回复",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「使召唤者每秒回复 3.825% 最大生命和最大护盾」（魔灵·寒冰之源，2027-01-02）：同时计入生命与护盾的每秒回复。
    private static readonly Regex LifeShieldRegenRegex = new(
        @"每秒回复\s*" + NumAlternation + @"\s*(?<pct>%?)\s*(?<target>最大生命和最大护盾|最大生命和护盾|生命和护盾)(?!值|回复|速度|返还)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex RegainRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*%\s*(?<target>生命返还(?:与|和)护盾返还|生命返还|护盾返还)(?!间隔|量|转换)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex RegainIntervalRegex = new(
        @"额外\s*" + NumAlternation + @"\s*%\s*(?<scope>生命返还间隔|护盾返还间隔|返还间隔)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex RegenSpeedRegex = new(
        NumAlternation + @"\s*%\s*(?<label>生命自然回复速度|魔力自然回复速度|护盾充能速度)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex ShieldChargeIntervalRegex = new(
        @"额外\s*" + NumAlternation + @"\s*%\s*护盾充能间隔",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex ElixirEffectAffixRegex = new(
        @"(?<extra>额外\s*)?(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*%\s*灵药技能效果",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex ElixirRegenRegex = new(
        @"在?\s*(?<sec>\d+(?:\.\d+)?)\s*秒内回复\s*" + NumAlternation + @"\s*(?<pct>%?)\s*(?<target>最大生命和最大魔力|生命和魔力|最大生命|最大魔力|生命|魔力)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「拥有坚韧祝福时，每 3 秒回复 25% 最大生命和魔力」（2027-01-02）：按秒折算入每秒百分比回复。
    private static readonly Regex PeriodicRegenRegex = new(
        @"每\s*(?<sec>\d+(?:\.\d+)?)\s*秒回复\s*" + NumAlternation + @"\s*(?<pct>%?)\s*(?<target>最大生命和最大魔力|最大生命和魔力|生命和魔力|最大生命|最大魔力|生命|魔力)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「每秒回复 (12-15)% 已损生命和护盾」（2027-01-02）：已损生命按未封印生命的 50%、已损护盾按最大护盾的 80% 估算（与各自返还口径一致）。
    private static readonly Regex LostPoolRegenRegex = new(
        @"每秒回复\s*" + NumAlternation + @"\s*%\s*已损生命(?:和|与)护盾",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「每秒失去 50 点生命和 80 点护盾」（2027-01-02）：固定值流失，从每秒回复中扣除。
    private static readonly Regex LossFlatLifeShieldRegex = new(
        @"每秒(?:失去|消耗)\s*(?<life>\d+(?:\.\d+)?)\s*点生命和\s*(?<shield>\d+(?:\.\d+)?)\s*点护盾",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「每秒消耗 5% 当前生命与护盾」（2027-01-02）：按最大生命 / 最大护盾百分比折算流失，从每秒回复中扣除。
    private static readonly Regex LossPercentLifeShieldRegex = new(
        @"每秒(?:失去|消耗)\s*" + NumAlternation + @"\s*%\s*当前生命(?:与|和)护盾",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「当你处于屏障状态时，+(11-13)% 护盾返还」（2027-01-02）。
    private static readonly Regex BarrierRegainRegex = new(
        @"当你处于屏障状态时，?\s*(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*%\s*护盾返还",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「法术迸发充能时，每秒回复 7% 护盾」（2027-01-02）。
    private static readonly Regex SpellBurstShieldRegenRegex = new(
        @"每秒回复\s*" + NumAlternation + @"\s*%\s*护盾",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>条件类词缀的判定输入（2027-01-02 新增，均为配置页开关）。</summary>
    private readonly record struct RegenContext(
        bool IsLifeNotFull,
        bool IsSpellBurstCharging,
        bool IsMoving,
        bool RecentCoreSkillCast,
        bool HasBarrier,
        bool HasFightingWill,
        double LostLifeRatio = GameConstants.LifeLostPoolRatio);

    private static readonly string[] ConditionalMarkers =
    {
        "时，", "时,", "如果", "若", "至少", "拥有", "每有", "只装备", "最近", "连携", "[领主]", "击败", "受到", "移动时", "释放", "进入", "生命值未满",
    };

    /// <summary>按不可变输入计算三行每秒回复（供 <see cref="CalculatorComputation"/> 调用）。</summary>
    public static RecoveryCalculationResult Calculate(
        BuildAffixList affixList,
        double maxLife,
        double maxMana,
        double maxShield,
        BlessingSnapshot? blessings = null,
        HeroTraitEffects? traitEffects = null,
        HeroTraitSnapshot? heroTraits = null,
        IReadOnlyList<ElixirRegenSkillSnapshot>? elixirSkills = null,
        MovementAffixEffects? movement = null,
        double skillEffectDurationNetPct = 0,
        bool isComboSkill = false,
        bool isLifeNotFull = false,
        bool isSpellBurstCharging = false,
        bool isMoving = false,
        bool recentCoreSkillCast = false,
        StatusConfig? statuses = null,
        bool isLifeOrShieldAtLeastHalf = false,
        double lostLifePercent = GameConstants.DefaultLostLifePercent)
    {
        ArgumentNullException.ThrowIfNull(affixList);
        maxLife = NonNegative(maxLife);
        maxMana = NonNegative(maxMana);
        maxShield = NonNegative(maxShield);
        double lostLifeRatio = double.IsNaN(lostLifePercent) || double.IsInfinity(lostLifePercent)
            ? GameConstants.LifeLostPoolRatio : Math.Clamp(lostLifePercent, 0, 100) / 100.0;

        var collect = new Collected();
        var regenContext = new RegenContext(
            isLifeNotFull, isSpellBurstCharging, isMoving, recentCoreSkillCast,
            HasBarrier: statuses?.CharacterBarrier ?? false,
            HasFightingWill: statuses?.CharacterFightingWill ?? false,
            LostLifeRatio: lostLifeRatio);
        AffixStatCalculator.SegmentItem[] segments = AffixStatCalculator.MaterializeSegments(affixList, blessings, traitEffects);
        bool ancientHatred = heroTraits?.IsSeethingSilhouette == true
            && string.Equals(heroTraits.SelectedRevivalAffixId, SeethingSilhouetteTraitCalculator.AncientHatredId, StringComparison.Ordinal);

        foreach (AffixStatCalculator.SegmentItem item in segments)
        {
            foreach (string sub in SplitSubSegments(item.Segment))
            {
                CollectNaturalRegen(sub, item, blessings, collect, regenContext);
                CollectRegain(sub, item, collect, isComboSkill, regenContext);
                CollectRegainInterval(sub, item, ancientHatred, collect, regenContext);
                CollectSpeed(sub, item, collect);
                CollectShieldChargeInterval(sub, item, collect);
            }
        }

        CollectElixirSkills(elixirSkills, heroTraits, maxLife, maxMana, collect, affixList, skillEffectDurationNetPct);

        // 冰焰·冰火融合 60 级「冰火辉映」：进入冰火暴走时每秒自然回复 10% 生命和魔力（3 秒内逐渐衰减至 0），
        // 按冰火暴走循环折算为期望每秒百分比回复。
        if (heroTraits is not null && GemmaTraitCalculator.IsGemmaHero(heroTraits)
            && GemmaTraitCalculator.BuildEffects(heroTraits) is { LifeManaRegenPerSecondPercent: > 0 } gemmaRegen)
        {
            collect.LifeExtraPercentRegen += gemmaRegen.LifeManaRegenPerSecondPercent;
            collect.ManaExtraPercentRegen += gemmaRegen.LifeManaRegenPerSecondPercent;
            var gemmaRegenContrib = new StatAffixContribution(
                "角色", "英雄特性 · 冰焰·吉玛 · 冰火融合", "冰火辉映", "60 级", "冰火暴走循环", "冰火辉映",
                $"进入冰火暴走时每秒自然回复 {GemmaTraitCalculator.RadiantRegenPercentPerSecond:0.##}% 生命和魔力（3 秒内衰减至 0）→ 期望每秒回复 {gemmaRegen.LifeManaRegenPerSecondPercent:0.##}% 最大生命 / 魔力",
                StatAffixContributionKind.Percent, gemmaRegen.LifeManaRegenPerSecondPercent, 1, "冰火辉映回复");
            collect.LifeContributions.Add(gemmaRegenContrib);
            collect.ManaContributions.Add(gemmaRegenContrib);
        }

        // ---------- 每秒生命回复 ----------
        double lifeFlatPerSecond = collect.LifeFlatRegen;
        double lifePercentPerSecond = collect.LifePercentRegen / 100.0 * maxLife;
        // 条件 / 周期回复（2027-01-02）：坚韧祝福每 3 秒回复、已损生命回复，以及每秒失去 / 消耗生命。
        double lifeExtraPercentPerSecond = collect.LifeExtraPercentRegen / 100.0 * maxLife;
        double lifeLossPerSecond = collect.LifeLossFlat + collect.LifeLossPercent / 100.0 * maxLife;
        // 「生命通道」（核心天赋 · 24 点）：生命返还量翻倍指的是**最终返还的生命值 ×2**，
        // 不是「生命返还」属性数值翻倍，因此不受「生命返还」属性 30% 封顶限制；
        // 仅在生命小于 50% 时生效（配置页勾选「生命或护盾≥50%」时不生效）；明细中作为单独项列示。
        double lifeRegainPercent = Math.Min(collect.LifeRegainRawPercent, GameConstants.RegainCapRatio * 100.0);
        bool lifeChannelActive = CoreTalentRules.HasCoreTalent(affixList, "生命通道")
            && !isLifeOrShieldAtLeastHalf;
        double lifeChannelFactor = lifeChannelActive ? 2.0 : 1.0;
        double lifeInterval = ResolveInterval(collect.LifeRegainIntervalFactor, ancientHatred);
        double lifeRegainPerSecond = lifeRegainPercent / 100.0 * maxLife
            * lostLifeRatio * (1.0 / lifeInterval) * lifeChannelFactor;
        if (lifeChannelActive)
        {
            collect.LifeContributions.Add(new StatAffixContribution(
                "核心天赋", "生命通道", "核心天赋 · 24 点", "核心天赋", "", "生命通道",
                "生命返还量翻倍：最终返还生命值 ×2（独立于「生命返还」属性 30% 封顶）；仅在生命小于 50% 时生效",
                StatAffixContributionKind.Extra, 100, 1, "生命通道 · 最终返还量×2"));
        }

        double lifeTotal = lifeFlatPerSecond + lifePercentPerSecond + lifeExtraPercentPerSecond
            + lifeRegainPerSecond + collect.ElixirLifePerSecond - lifeLossPerSecond;

        StatAffixResult lifeRow = new(
            Row: CalcAffixStatRow.LifeRegenPerSecond,
            Name: "生命回复",
            ValueText: Num(lifeTotal) + "/秒",
            ResultValue: lifeTotal,
            FlatTotal: lifeFlatPerSecond,
            PercentTotal: collect.LifePercentRegen,
            ExtraFactor: 1,
            BaseLabel: "每秒基础回复",
            BaseValueText: Num(lifeFlatPerSecond),
            BaseFormulaText: "词缀「每秒自然回复 N 生命」合计（基础生命自然回复为 0）",
            FlatLabel: "每秒百分比回复",
            FlatSubText: $"每秒自然回复百分比合计 {Signed(collect.LifePercentRegen)}% × 生命最大值 {Num(maxLife)}",
            FlatTotalText: Num(lifePercentPerSecond),
            PercentLabel: "生命返还折算",
            PercentSubText: $"返还 {Num(lifeRegainPercent)}%（封顶 30%、基础 0%）× 已损比例 {Num(lostLifePercent)}% × 未封印生命 {Num(maxLife)} ÷ 间隔 {Num(lifeInterval)} 秒"
                + (lifeChannelActive ? " × 生命通道 2" : string.Empty),
            PercentTotalText: Num(lifeRegainPerSecond),
            ResultLabel: "每秒生命回复",
            ResultSubText: $"含灵药技能每秒生命回复 {Num(collect.ElixirLifePerSecond)}/秒",
            FormulaHint: "公式：每秒生命回复 = 所有每秒自然回复 + 所有每秒自然回复百分比 × 未封印生命 + (生命返还(封顶 30%) × 未封印生命 × 已损失生命% × 1 ÷ 生命返还间隔 × 生命通道) + 灵药技能每秒生命回复。返还基础 0%、基础间隔 0.5 秒；「额外 -N% 生命/返还间隔」多条之间按叠乘结算（间隔 = 0.5 × Π(1 + 额外% ÷ 100)，含「先古憎恶」从护盾返还间隔同步的子类条目），等效百分比按 (乘区 − 1) × 100% 展示，不与普通百分点相加；「生命通道」核心天赋对最终返还生命值 ×2，不参与「生命返还」属性 30% 封顶，仅在生命小于 50% 时生效，明细中单独列示；已损失生命百分比默认 50%（可在配置页手动调整），按未封印生命的对应比例估算；「生命自然回复速度」按当前口径未乘入。",
            EmptyHint: "当前词缀列表中暂无每秒自然回复生命、生命返还或灵药技能生命回复（基础生命自然回复为 0，返还基础 0%）。",
            Contributions: collect.LifeContributions);

        // ---------- 每秒魔力回复 ----------
        double baseManaPerSecond = GameConstants.BaseManaRegenPerSecond
            + maxMana * GameConstants.BaseManaRegenPercentPerSecond / 100.0;
        double manaFlatPerSecond = collect.ManaFlatRegen;
        double manaPercentPerSecond = collect.ManaPercentRegen / 100.0 * maxMana;
        double manaNaturalPerSecond = manaFlatPerSecond + manaPercentPerSecond;
        double manaExtraPercentPerSecond = collect.ManaExtraPercentRegen / 100.0 * maxMana;
        double manaSpeedFactor = ResolveSpeedFactor(collect.ManaNaturalSpeedNormalPercent, collect.ManaNaturalSpeedExtraFactor);
        double manaTotal = (baseManaPerSecond + manaNaturalPerSecond) * manaSpeedFactor
            + collect.ElixirManaPerSecond + manaExtraPercentPerSecond;

        StatAffixResult manaRow = new(
            Row: CalcAffixStatRow.ManaRegenPerSecond,
            Name: "魔力回复",
            ValueText: Num(manaTotal) + "/秒",
            ResultValue: manaTotal,
            FlatTotal: baseManaPerSecond,
            PercentTotal: manaNaturalPerSecond,
            ExtraFactor: manaSpeedFactor,
            BaseLabel: "角色基础魔力回复",
            BaseValueText: Num(baseManaPerSecond),
            BaseFormulaText: $"7 + 1.75% × 最大魔力 {Num(maxMana)}（帮助手册口径）",
            FlatLabel: "每秒自然回复魔力词条",
            FlatSubText: $"固定值 {Num(manaFlatPerSecond)} + 百分比 {Signed(collect.ManaPercentRegen)}% × 最大魔力 {Num(maxMana)}",
            FlatTotalText: Num(manaNaturalPerSecond),
            PercentLabel: "魔力自然回复速度乘区",
            PercentSubText: $"普通 {Signed(collect.ManaNaturalSpeedNormalPercent)}% + 额外乘区 ×{Num(collect.ManaNaturalSpeedExtraFactor)}；灵药技能每秒魔力回复 {Num(collect.ElixirManaPerSecond)}/秒",
            PercentTotalText: "×" + Num(manaSpeedFactor),
            ResultLabel: "每秒魔力回复",
            ResultSubText: "(角色基础魔力回复 + 每秒自然回复魔力词条) × (1 + 魔力自然回复速度) + 灵药技能每秒魔力回复",
            FormulaHint: "公式：每秒魔力回复 = (人物角色基础魔力回复速度 + 所有每秒自然回复魔力词条) × (1 + 魔力自然回复速度) + 灵药技能每秒魔力回复。角色基础魔力回复速度 = 7 魔力/秒 + 1.75% 最大魔力/秒；每秒自然回复魔力词条同时计入固定值与百分比（按最大魔力折算）。",
            EmptyHint: "角色基础魔力回复恒生效（7 + 1.75% 最大魔力）；当前暂无额外回复词条。",
            Contributions: collect.ManaContributions);

        // ---------- 每秒护盾回复 ----------
        double baseShieldCharge = maxShield * GameConstants.ShieldRechargePercentPerSecond / 100.0;
        double shieldChargeIntervalFactor = ResolveInterval(collect.ShieldChargeIntervalFactor, ancientHatred: false);
        double shieldChargeFactor = ResolveSpeedFactor(collect.ShieldChargeSpeedNormalPercent, collect.ShieldChargeSpeedExtraFactor)
            / Math.Max(0.05, shieldChargeIntervalFactor / GameConstants.RegainIntervalSeconds);
        double shieldChargePerSecond = baseShieldCharge * shieldChargeFactor;
        double shieldRegainPercent = Math.Min(collect.ShieldRegainRawPercent, GameConstants.RegainCapRatio * 100.0);
        double shieldInterval = ResolveInterval(collect.ShieldRegainIntervalFactor, ancientHatred: false);
        double shieldRegainPerSecond = shieldRegainPercent / 100.0 * maxShield
            * GameConstants.ShieldLostPoolRatio * (1.0 / shieldInterval);
        // 移动类词缀（2027-01-01）：「移动时，每秒回复 5% 护盾」→ 勾选「正在移动」时按最大护盾百分比直接加上。
        double movingShieldPerSecond = maxShield * (movement?.MovingShieldRecoverPercent ?? 0) / 100.0;
        if (movement is { ShieldRecoverContributions.Count: > 0 })
        {
            collect.ShieldContributions.AddRange(movement.ShieldRecoverContributions);
        }
        double shieldTotal = shieldChargePerSecond + shieldRegainPerSecond + movingShieldPerSecond
            + collect.ShieldExtraPercentRegen / 100.0 * maxShield + collect.ShieldFlatRegen
            - (collect.ShieldLossFlat + collect.ShieldLossPercent / 100.0 * maxShield);

        StatAffixResult shieldRow = new(
            Row: CalcAffixStatRow.ShieldRegenPerSecond,
            Name: "护盾回复",
            ValueText: Num(shieldTotal) + "/秒",
            ResultValue: shieldTotal,
            FlatTotal: baseShieldCharge,
            PercentTotal: collect.ShieldChargeSpeedNormalPercent,
            ExtraFactor: shieldChargeFactor,
            BaseLabel: "基础护盾充能",
            BaseValueText: Num(baseShieldCharge),
            BaseFormulaText: $"20% × 最大护盾 {Num(maxShield)}（未受伤害 2 秒后开始充能）",
            FlatLabel: "护盾充能速度",
            FlatSubText: $"普通 {Signed(collect.ShieldChargeSpeedNormalPercent)}% / 额外乘区 ×{Num(collect.ShieldChargeSpeedExtraFactor)} / 充能间隔系数 ×{Num(shieldChargeIntervalFactor / GameConstants.RegainIntervalSeconds)}",
            FlatTotalText: "×" + Num(shieldChargeFactor),
            PercentLabel: "护盾返还折算",
            PercentSubText: $"返还 {Num(shieldRegainPercent)}%（封顶 30%、基础 0%）× 已损比例 80% × 护盾最大值 {Num(maxShield)} ÷ 间隔 {Num(shieldInterval)} 秒"
                + (movingShieldPerSecond > 0 ? $" + 移动时每秒回复 {Num(movement!.MovingShieldRecoverPercent)}% 护盾 {Num(movingShieldPerSecond)}/秒" : string.Empty),
            PercentTotalText: Num(shieldRegainPerSecond + movingShieldPerSecond),
            ResultLabel: "每秒护盾回复",
            ResultSubText: "20% 基础护盾充能 × (1 + 护盾充能速度) + 护盾返还折算 + 移动时每秒回复护盾；最大护盾为 0 时无法充能",
            FormulaHint: "公式：每秒护盾回复 = 20% 基础护盾充能 × (1 + 护盾充能速度) + (护盾返还(封顶 30%) × 护盾最大值 × 80% × 1 ÷ 护盾返还间隔) + 移动时每秒回复护盾%（勾选「正在移动」时按最大护盾折算）。「额外 +N% 护盾充能速度」独立相乘，「额外 -N% 护盾充能间隔」按间隔缩短比例提高每秒充能；「额外 -N% 护盾/返还间隔」多条之间按叠乘结算（间隔 = 0.5 × Π(1 + 额外% ÷ 100)），等效百分比按 (乘区 − 1) × 100% 展示；返还基础 0%、基础间隔 0.5 秒，已损失护盾按最大护盾的 80% 估算。",
            EmptyHint: "当前最大护盾为 0 且无护盾充能速度 / 护盾返还词缀；最大护盾为 0 时无法获得护盾充能。",
            Contributions: collect.ShieldContributions);

        return new RecoveryCalculationResult(
            lifeRow, manaRow, shieldRow,
            lifeRegainPercent, lifeInterval,
            shieldRegainPercent, shieldInterval,
            collect.ManaNaturalSpeedNormalPercent,
            collect.ShieldChargeSpeedNormalPercent);
    }

    private static IEnumerable<string> SplitSubSegments(string segment)
        => segment.Split(new[] { " / " }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static void CollectNaturalRegen(
        string sub,
        AffixStatCalculator.SegmentItem item,
        BlessingSnapshot? blessings,
        Collected collect,
        RegenContext ctx)
    {
        // ---------- 条件 / 周期类回复（2027-01-02 新增） ----------
        if (CollectConditionalRegen(sub, item, blessings, collect, ctx))
        {
            return;
        }

        int scale = NaturalRegenSegmentScale(sub, blessings, ctx);
        if (scale <= 0)
        {
            return;
        }

        void Add(string target, double value, bool isPercent, string label)
        {
            double total = value * item.Mult * item.StackScale * scale;
            if (Math.Abs(total) < 1e-9)
            {
                return;
            }

            bool affectsLife = target.Contains("生命", StringComparison.Ordinal);
            bool affectsMana = target.Contains("魔力", StringComparison.Ordinal);
            if (affectsLife)
            {
                if (isPercent) collect.LifePercentRegen += total; else collect.LifeFlatRegen += total;
                collect.LifeContributions.Add(Make(item, isPercent ? StatAffixContributionKind.Percent : StatAffixContributionKind.Flat, value * scale, label));
            }

            if (affectsMana)
            {
                if (isPercent) collect.ManaPercentRegen += total; else collect.ManaFlatRegen += total;
                collect.ManaContributions.Add(Make(item, isPercent ? StatAffixContributionKind.Percent : StatAffixContributionKind.Flat, value * scale, label));
            }
        }

        foreach (Match m in NaturalRegenRegex.Matches(sub))
        {
            if (!TryReadValue(m, out double value))
            {
                continue;
            }

            Add(m.Groups["target"].Value, value, m.Groups["pct"].Value == "%", m.Groups["pct"].Value == "%" ? "每秒百分比回复" : "每秒基础回复");
        }

        foreach (Match m in AuraNaturalRegenRegex.Matches(sub))
        {
            if (double.TryParse(m.Groups["num"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
            {
                Add(m.Groups["target"].Value, value, isPercent: false, "每秒基础回复");
            }
        }

        // 「每秒回复 N% 最大生命和最大护盾」：生命百分比回复 + 护盾百分比回复（护盾按最大护盾折算）。
        foreach (Match m in LifeShieldRegenRegex.Matches(sub))
        {
            if (!TryReadValue(m, out double value))
            {
                continue;
            }

            double total = value * item.Mult * item.StackScale * scale;
            if (Math.Abs(total) < 1e-9)
            {
                continue;
            }

            if (m.Groups["pct"].Value == "%")
            {
                collect.LifePercentRegen += total;
                collect.ShieldExtraPercentRegen += total;
                collect.LifeContributions.Add(Make(item, StatAffixContributionKind.Percent, value * scale, "每秒百分比回复"));
                collect.ShieldContributions.Add(Make(item, StatAffixContributionKind.Percent, value * scale, "每秒百分比回复"));
            }
            else
            {
                collect.LifeFlatRegen += total;
                collect.ShieldFlatRegen += total;
                collect.LifeContributions.Add(Make(item, StatAffixContributionKind.Flat, value * scale, "每秒基础回复"));
                collect.ShieldContributions.Add(Make(item, StatAffixContributionKind.Flat, value * scale, "每秒基础回复"));
            }
        }
    }

    /// <summary>
    /// 条件 / 周期 / 流失类回复（2027-01-02 新增）：处理完返回 true，避免被后续正则重复计入。
    /// 覆盖：拥有坚韧祝福时每 N 秒回复、每秒回复 N% 已损生命和护盾、每秒失去 / 消耗生命护盾、法术迸发充能时每秒回复护盾。
    /// </summary>
    private static bool CollectConditionalRegen(
        string sub,
        AffixStatCalculator.SegmentItem item,
        BlessingSnapshot? blessings,
        Collected collect,
        RegenContext ctx)
    {
        double scale = item.Mult * item.StackScale;

        // 「拥有坚韧祝福时，每 3 秒回复 25% 最大生命和魔力」：拥有坚韧祝福时按秒折算为百分比回复。
        if (sub.Contains("拥有坚韧祝福时", StringComparison.Ordinal)
            && sub.Contains("秒回复", StringComparison.Ordinal))
        {
            if (blessings is not { IsTenacityEnabled: true })
            {
                return true;
            }

            foreach (Match m in PeriodicRegenRegex.Matches(sub))
            {
                if (!TryReadValue(m, out double value)) continue;
                double sec = double.TryParse(m.Groups["sec"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsedSec)
                    ? Math.Max(0.05, parsedSec) : 1.0;
                double perSecond = value / sec;
                string target = m.Groups["target"].Value;
                string label = $"每 {Num(sec)} 秒回复 {Num(value)}%（折合每秒 {Num(perSecond)}%）";
                if (target.Contains("生命", StringComparison.Ordinal))
                {
                    collect.LifeExtraPercentRegen += perSecond * scale;
                    collect.LifeContributions.Add(Make(item, StatAffixContributionKind.Percent, perSecond, label));
                }

                if (target.Contains("魔力", StringComparison.Ordinal))
                {
                    collect.ManaExtraPercentRegen += perSecond * scale;
                    collect.ManaContributions.Add(Make(item, StatAffixContributionKind.Percent, perSecond, label));
                }
            }

            return true;
        }

        // 「每秒回复 (12-15)% 已损生命和护盾」：已损生命按配置页「已损失生命百分比」（默认 50%）、已损护盾按最大护盾的 80% 估算。
        if (sub.Contains("已损生命", StringComparison.Ordinal))
        {
            foreach (Match m in LostPoolRegenRegex.Matches(sub))
            {
                if (!TryReadValue(m, out double value)) continue;
                double lifePct = value * ctx.LostLifeRatio;
                double shieldPct = value * GameConstants.ShieldLostPoolRatio;
                collect.LifeExtraPercentRegen += lifePct * scale;
                collect.LifeContributions.Add(Make(item, StatAffixContributionKind.Percent, lifePct,
                    $"每秒回复已损生命（已损按 {Num(ctx.LostLifeRatio * 100)}% 估算）"));
                collect.ShieldExtraPercentRegen += shieldPct * scale;
                collect.ShieldContributions.Add(Make(item, StatAffixContributionKind.Percent, shieldPct,
                    "每秒回复已损护盾（已损按 80% 估算）"));
            }

            return true;
        }

        // 「法术迸发充能时，每秒回复 7% 护盾」：按配置开关「法术迸发充能中」判定。
        if (sub.Contains("法术迸发充能时", StringComparison.Ordinal) && !sub.Contains("自然回复", StringComparison.Ordinal))
        {
            foreach (Match m in SpellBurstShieldRegenRegex.Matches(sub))
            {
                if (!ctx.IsSpellBurstCharging || !TryReadValue(m, out double value)) continue;
                collect.ShieldExtraPercentRegen += value * scale;
                collect.ShieldContributions.Add(Make(item, StatAffixContributionKind.Percent, value, "法术迸发充能时每秒回复护盾"));
            }

            return true;
        }

        // 「每秒失去 50 点生命和 80 点护盾」「每秒消耗 5% 当前生命与护盾」：流失从每秒回复中扣除。
        if (sub.Contains("每秒失去", StringComparison.Ordinal) || sub.Contains("每秒消耗", StringComparison.Ordinal))
        {
            bool any = false;
            foreach (Match m in LossFlatLifeShieldRegex.Matches(sub))
            {
                any = true;
                double life = double.TryParse(m.Groups["life"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double l) ? l : 0;
                double shield = double.TryParse(m.Groups["shield"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double s) ? s : 0;
                collect.LifeLossFlat += life * scale;
                collect.ShieldLossFlat += shield * scale;
                collect.LifeContributions.Add(Make(item, StatAffixContributionKind.Flat, -life, "每秒失去生命"));
                collect.ShieldContributions.Add(Make(item, StatAffixContributionKind.Flat, -shield, "每秒失去护盾"));
            }

            foreach (Match m in LossPercentLifeShieldRegex.Matches(sub))
            {
                if (!TryReadValue(m, out double value)) continue;
                any = true;
                // 「拥有战意时，每秒消耗 N% 当前生命与护盾」需要配置页勾选「战意」。
                if (sub.Contains("拥有战意时", StringComparison.Ordinal) && !ctx.HasFightingWill) continue;
                collect.LifeLossPercent += value * scale;
                collect.ShieldLossPercent += value * scale;
                collect.LifeContributions.Add(Make(item, StatAffixContributionKind.Percent, -value, "每秒消耗当前生命（按最大值折算）"));
                collect.ShieldContributions.Add(Make(item, StatAffixContributionKind.Percent, -value, "每秒消耗当前护盾（按最大值折算）"));
            }

            if (any)
            {
                return true;
            }
        }

        return false;
    }

    private static int NaturalRegenSegmentScale(string sub, BlessingSnapshot? blessings, RegenContext ctx)
    {
        if (sub.StartsWith("每秒自然回复", StringComparison.Ordinal) || AuraNaturalRegenRegex.IsMatch(sub)
            || LifeShieldRegenRegex.IsMatch(sub))
        {
            return 1;
        }

        // 条件类（2027-01-02）：严格按配置页开关判定，不勾选则不生效。
        if (sub.StartsWith("生命值未满时，每秒自然回复", StringComparison.Ordinal))
        {
            return ctx.IsLifeNotFull ? 1 : 0;
        }

        if (sub.StartsWith("移动时，每秒自然回复", StringComparison.Ordinal))
        {
            return ctx.IsMoving ? 1 : 0;
        }

        if (sub.StartsWith("法术迸发充能时，每秒自然回复", StringComparison.Ordinal))
        {
            return ctx.IsSpellBurstCharging ? 1 : 0;
        }

        // 祝福层数条件由 BlessingSegmentEvaluator 在 MaterializeSegments 中统一判定并按层数放大（StackScale），这里只做开关放行
        if (sub.StartsWith("拥有聚能祝福时，每秒自然回复", StringComparison.Ordinal))
        {
            return blessings is { IsFocusEnabled: true } ? 1 : 0;
        }

        if (sub.StartsWith("每有 1 层坚韧祝福，每秒自然回复", StringComparison.Ordinal))
        {
            return blessings is { IsTenacityEnabled: true } ? 1 : 0;
        }

        return 0;
    }

    // 「连携终结技 +(20-25)% 生命返还和护盾返还」（2027-01-01）：仅所选技能为连携技能时生效。
    private static readonly Regex ComboFinisherRegainRegex = new(
        @"连携终结技\s*(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*%\s*生命返还(?:和|与)护盾返还",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static void CollectRegain(string sub, AffixStatCalculator.SegmentItem item, Collected collect, bool isComboSkill = false, RegenContext ctx = default)
    {
        // 「当你处于屏障状态时，+(11-13)% 护盾返还」（2027-01-02）：仅配置页勾选「屏障」时生效。
        if (sub.Contains("当你处于屏障状态时", StringComparison.Ordinal))
        {
            if (ctx.HasBarrier)
            {
                foreach (Match m in BarrierRegainRegex.Matches(sub))
                {
                    if (!TryReadValue(m, out double barrierValue))
                    {
                        continue;
                    }

                    if (m.Groups["outer"].Value == "-")
                    {
                        barrierValue = -Math.Abs(barrierValue);
                    }

                    double barrierTotal = barrierValue * item.Mult * item.StackScale;
                    collect.ShieldRegainRawPercent += barrierTotal;
                    collect.ShieldContributions.Add(Make(item, StatAffixContributionKind.Percent, barrierValue, "屏障状态护盾返还"));
                }
            }

            return;
        }

        // 「连携终结技 +N% 生命返还和护盾返还」：条件由所选技能是否为连携技能判定，同时计入生命返还与护盾返还。
        if (sub.Contains("连携终结技", StringComparison.Ordinal))
        {
            if (isComboSkill)
            {
                foreach (Match m in ComboFinisherRegainRegex.Matches(sub))
                {
                    if (!TryReadValue(m, out double comboValue))
                    {
                        continue;
                    }

                    if (m.Groups["outer"].Value == "-")
                    {
                        comboValue = -Math.Abs(comboValue);
                    }

                    double comboTotal = comboValue * item.Mult * item.StackScale;
                    collect.LifeRegainRawPercent += comboTotal;
                    collect.LifeContributions.Add(Make(item, StatAffixContributionKind.Percent, comboValue, "连携终结技生命返还"));
                    collect.ShieldRegainRawPercent += comboTotal;
                    collect.ShieldContributions.Add(Make(item, StatAffixContributionKind.Percent, comboValue, "连携终结技护盾返还"));
                }
            }

            return;
        }

        // 「生命返还与护盾返还转换为持续回复」属于机制转换描述，不能当作返还比例计入
        if (IsConditional(sub)
            || sub.Contains("召唤物", StringComparison.Ordinal)
            || sub.Contains("转换为持续回复", StringComparison.Ordinal))
        {
            return;
        }

        foreach (Match m in RegainRegex.Matches(sub))
        {
            if (!TryReadValue(m, out double value))
            {
                continue;
            }

            string before = sub[..m.Index].TrimEnd();
            if (before.EndsWith("召唤物", StringComparison.Ordinal) || before.EndsWith("召唤物的", StringComparison.Ordinal))
            {
                continue;
            }

            if (m.Groups["outer"].Value == "-")
            {
                value = -Math.Abs(value);
            }

            double total = value * item.Mult * item.StackScale;
            string target = m.Groups["target"].Value;
            if (target.StartsWith("生命返还", StringComparison.Ordinal))
            {
                collect.LifeRegainRawPercent += total;
                collect.LifeContributions.Add(Make(item, StatAffixContributionKind.Percent, value, "生命返还"));
            }

            if (target.Contains("护盾返还", StringComparison.Ordinal))
            {
                collect.ShieldRegainRawPercent += total;
                collect.ShieldContributions.Add(Make(item, StatAffixContributionKind.Percent, value, "护盾返还"));
            }
        }
    }

    private static void CollectRegainInterval(
        string sub,
        AffixStatCalculator.SegmentItem item,
        bool ancientHatred,
        Collected collect,
        RegenContext ctx = default)
    {
        // 「若最近未使用过核心技能，额外 -30% 生命返还间隔」（2027-01-02）：按配置页「最近释放核心」开关取反判定。
        bool recentCoreSkillUnused = sub.Contains("最近未使用过核心技能", StringComparison.Ordinal);
        if (recentCoreSkillUnused && ctx.RecentCoreSkillCast)
        {
            return;
        }

        if (!recentCoreSkillUnused && IsConditional(sub))
        {
            return;
        }

        foreach (Match m in RegainIntervalRegex.Matches(sub))
        {
            if (!TryReadValue(m, out double value))
            {
                continue;
            }

            if (recentCoreSkillUnused && !(m.Groups["scope"].Value is "返还间隔" or "生命返还间隔"))
            {
                continue;
            }

            // 「额外 -N% 生命/护盾返还间隔」多条之间按叠乘结算（LifeRegainIntervalFactor *= factor），
            // 明细贡献须标为 Extra，否则同类合并会按百分点相加显示错误的合计（如 -16% 与 -50% 显示 -66%，实际叠乘等效 -58%）。
            double factor = Math.Max(0.05, 1.0 + value / 100.0);
            string scope = m.Groups["scope"].Value;
            bool affectsLife = scope is "返还间隔" or "生命返还间隔";
            bool affectsShield = scope is "返还间隔" or "护盾返还间隔";
            if (affectsLife)
            {
                collect.LifeRegainIntervalFactor *= factor;
                collect.LifeContributions.Add(Make(item, StatAffixContributionKind.Extra, value, "生命返还间隔"));
            }

            if (affectsShield)
            {
                collect.ShieldRegainIntervalFactor *= factor;
                collect.ShieldContributions.Add(Make(item, StatAffixContributionKind.Extra, value, "护盾返还间隔"));
            }

            // 「先古憎恶」：对护盾返还间隔的额外加成同步作用于生命返还间隔（上限 -65%）。
            // 属于「生命返还间隔」的子类来源，明细分组归入「生命返还间隔」一起叠乘，不另起一组。
            if (ancientHatred && scope == "护盾返还间隔")
            {
                collect.LifeRegainIntervalFactor *= factor;
                StatAffixContribution converted = Make(item, StatAffixContributionKind.Extra, value, "生命返还间隔");
                collect.LifeContributions.Add(converted with
                {
                    Text = "先古憎恶（护盾返还间隔同步至生命返还间隔）：" + converted.Text,
                });
            }
        }
    }

    private static void CollectSpeed(string sub, AffixStatCalculator.SegmentItem item, Collected collect)
    {
        foreach (Match m in RegenSpeedRegex.Matches(sub))
        {
            string before = sub[..m.Index].TrimEnd();
            if (before.EndsWith("召唤物", StringComparison.Ordinal)
                || before.EndsWith("召唤物的", StringComparison.Ordinal)
                || before.EndsWith("魔灵", StringComparison.Ordinal))
            {
                continue;
            }

            if (!TryReadValue(m, out double value))
            {
                continue;
            }

            double total = value * item.Mult * item.StackScale;
            bool isExtra = ExtraKeywordMatcher.IsExtra(sub, m);
            string label = m.Groups["label"].Value;
            switch (label)
            {
                case "生命自然回复速度":
                    // 按用户给定公式，生命自然回复速度不乘入三行数值；仅保留在明细中便于核对
                    collect.LifeContributions.Add(Make(item,
                        isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent,
                        value, "生命自然回复速度（当前口径未乘入）"));
                    break;
                case "魔力自然回复速度":
                    if (isExtra) collect.ManaNaturalSpeedExtraFactor *= Math.Max(0, 1.0 + total / 100.0);
                    else collect.ManaNaturalSpeedNormalPercent += total;
                    collect.ManaContributions.Add(Make(item,
                        isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent,
                        value, "魔力自然回复速度"));
                    break;
                case "护盾充能速度":
                    if (isExtra) collect.ShieldChargeSpeedExtraFactor *= Math.Max(0, 1.0 + total / 100.0);
                    else collect.ShieldChargeSpeedNormalPercent += total;
                    collect.ShieldContributions.Add(Make(item,
                        isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent,
                        value, "护盾充能速度"));
                    break;
            }
        }
    }

    private static void CollectShieldChargeInterval(string sub, AffixStatCalculator.SegmentItem item, Collected collect)
    {
        if (IsConditional(sub))
        {
            return;
        }

        foreach (Match m in ShieldChargeIntervalRegex.Matches(sub))
        {
            if (!TryReadValue(m, out double value))
            {
                continue;
            }

            collect.ShieldChargeIntervalFactor *= Math.Max(0.05, 1.0 + value / 100.0);
            collect.ShieldContributions.Add(Make(item, StatAffixContributionKind.Percent, value, "护盾充能间隔"));
        }
    }

    private static void CollectElixirSkills(
        IReadOnlyList<ElixirRegenSkillSnapshot>? elixirSkills,
        HeroTraitSnapshot? heroTraits,
        double maxLife,
        double maxMana,
        Collected collect,
        BuildAffixList affixList,
        double skillEffectDurationNetPct = 0)
    {
        if (elixirSkills is null || elixirSkills.Count == 0)
        {
            return;
        }

        // 「回复技能 ±N% 回复效果 / 回复时间」：回复技能类比灵药技能，回复效果与灵药技能效果加算；回复时间与技能效果持续时间加算。
        ReplySkillAffixValues replyAffix = ReplySkillAffixResolver.Resolve(affixList, applies: true);

        double elixirFactor = 1.0;
        // 核心天赋「对症下药」：受到不超过 2 个灵药技能影响时，额外 +60% 灵药技能效果。
        if (CoreTalentRules.HasCoreTalent(affixList, "对症下药") && elixirSkills.Count <= 2)
        {
            elixirFactor *= 1.60;
        }

        // 通用「灵药技能效果」词缀（对症下药的条件额外效果已在上方单独处理，此处跳过避免重复）。
        double elixirNormalPct = 0;
        double elixirExtraFactor = 1.0;
        foreach (BuildAffixGroup group in affixList.Groups)
        {
            if (BuildAffixListBuilder.IsHeroTraitGroup(group)) continue;
            foreach (BuildAffixLine line in group.Lines)
            {
                if (line.IsEmpty || !line.IncludeInCalculation || string.IsNullOrWhiteSpace(line.EffectiveCalculationText)) continue;
                if (!line.EffectiveCalculationText.Contains("灵药技能效果", StringComparison.Ordinal)) continue;
                if (line.EffectiveCalculationText.Contains("受到不超过 2 个灵药技能影响时", StringComparison.Ordinal)) continue;
                int mult = PointsMultiplier(line.TierBadge);
                foreach (Match m in ElixirEffectAffixRegex.Matches(line.EffectiveCalculationText))
                {
                    string raw = m.Groups["hi"].Success ? m.Groups["hi"].Value : m.Groups["num"].Value;
                    if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) || v == 0) continue;
                    if (m.Groups["outer"].Value == "-" && v > 0) v = -v;
                    bool isExtra = m.Groups["extra"].Success || ExtraKeywordMatcher.IsExtra(line.EffectiveCalculationText, m);
                    if (isExtra) elixirExtraFactor *= Math.Max(0, 1 + v * mult / 100.0);
                    else elixirNormalPct += v * mult;
                }
            }
        }
        elixirFactor *= Math.Max(0, 1 + (elixirNormalPct + replyAffix.EffectPercent) / 100.0) * elixirExtraFactor;
        if (heroTraits?.IsSage == true)
        {
            elixirFactor += SageTraitCalculator.CalculateFromSnapshot(heroTraits).ElixirEffectBonusPercent / 100.0;
        }

        foreach (ElixirRegenSkillSnapshot skill in elixirSkills)
        {
            foreach (string rawLine in skill.Text.Split('\n'))
            {
                string line = rawLine.Trim();
                foreach (Match m in ElixirRegenRegex.Matches(line))
                {
                    if (!double.TryParse(m.Groups["sec"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds)
                        || seconds <= 0 || !TryReadValue(m, out double value))
                    {
                        continue;
                    }

                    bool isPercent = m.Groups["pct"].Value == "%";
                    string target = m.Groups["target"].Value;
                    bool affectsLife = target.Contains("生命", StringComparison.Ordinal);
                    bool affectsMana = target.Contains("魔力", StringComparison.Ordinal);
                    // 回复技能「回复时间」与「技能效果持续时间」词缀加算：按 (1 + 合计% ÷ 100) 缩放持续时间（每秒回复反向变化）。
                    double durationFactor = Math.Max(0.05, 1 + (skillEffectDurationNetPct + replyAffix.TimePercent) / 100.0);
                    double perSecond = value / (seconds * durationFactor) * elixirFactor;
                    string effectText = line + (heroTraits?.IsSage == true
                        ? $"（灵药技能效果系数 ×{Num(elixirFactor)}）"
                        : string.Empty);

                    if (affectsLife)
                    {
                        double lifePerSecond = perSecond * (isPercent ? maxLife / 100.0 : 1.0);
                        collect.ElixirLifePerSecond += lifePerSecond;
                        collect.LifeContributions.Add(new StatAffixContribution(
                            "技能", $"主动技能 · {skill.SkillName}", "灵药", "回复效果", $"Lv.{skill.Level}",
                            skill.SkillName, effectText, StatAffixContributionKind.Flat, lifePerSecond, 1, "灵药技能/秒"));
                    }

                    if (affectsMana)
                    {
                        double manaPerSecond = perSecond * (isPercent ? maxMana / 100.0 : 1.0);
                        collect.ElixirManaPerSecond += manaPerSecond;
                        collect.ManaContributions.Add(new StatAffixContribution(
                            "技能", $"主动技能 · {skill.SkillName}", "灵药", "回复效果", $"Lv.{skill.Level}",
                            skill.SkillName, effectText, StatAffixContributionKind.Flat, manaPerSecond, 1, "灵药技能/秒"));
                    }
                }
            }
        }
    }

    private static StatAffixContribution Make(
        AffixStatCalculator.SegmentItem item,
        StatAffixContributionKind kind,
        double value,
        string label)
        => new(
            item.Group.SourceTab, item.Group.ItemTitle, item.Group.SourceBadge,
            item.Line.SlotLabel, item.Line.TierBadge, item.Line.Name, item.Line.Text,
            kind, value, item.Mult * item.StackScale, label);

    private static bool IsConditional(string sub)
    {
        foreach (string marker in ConditionalMarkers)
        {
            if (sub.Contains(marker, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryReadValue(Match m, out double value)
    {
        string text = m.Groups["hi"].Success ? m.Groups["hi"].Value
            : m.Groups["num"].Success ? m.Groups["num"].Value : string.Empty;
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            && !double.IsNaN(value) && !double.IsInfinity(value))
        {
            return true;
        }

        value = 0;
        return false;
    }

    private static double ResolveInterval(double factor, bool ancientHatred)
    {
        double minFactor = ancientHatred
            ? 1.0 - GameConstants.AncientHatredLifeRegainIntervalReductionCapPercent / 100.0
            : GameConstants.MinRegainIntervalSeconds / GameConstants.RegainIntervalSeconds;
        double effectiveFactor = Math.Max(minFactor, factor);
        return Math.Max(GameConstants.MinRegainIntervalSeconds, GameConstants.RegainIntervalSeconds * effectiveFactor);
    }

    private static int PointsMultiplier(string tierBadge)
    {
        if (string.IsNullOrEmpty(tierBadge)) return 1;
        Match m = Regex.Match(tierBadge, @"^\s*(?<pts>\d+)\s*/\s*\d+\s*点");
        return m.Success && int.TryParse(m.Groups["pts"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int pts) && pts > 0 ? pts : 1;
    }

    private static double ResolveSpeedFactor(double normalPercent, double extraFactor)
        => Math.Max(0, 1.0 + normalPercent / 100.0) * Math.Max(0, extraFactor);

    private static double NonNegative(double value) => double.IsNaN(value) || value < 0 ? 0 : value;

    private static string Num(double value)
    {
        if (Math.Abs(value) < 1e-9) value = 0;
        return value.ToString("0.##", CultureInfo.InvariantCulture);
    }

    private static string Signed(double value) => (value > 1e-9 ? "+" : string.Empty) + Num(value);

    private sealed class Collected
    {
        public double LifeFlatRegen;
        public double LifePercentRegen;
        public double ManaFlatRegen;
        public double ManaPercentRegen;
        public double LifeRegainRawPercent;
        public double ShieldRegainRawPercent;
        public double LifeRegainIntervalFactor = 1.0;
        public double ShieldRegainIntervalFactor = 1.0;
        public double ManaNaturalSpeedNormalPercent;
        public double ManaNaturalSpeedExtraFactor = 1.0;
        public double ShieldChargeSpeedNormalPercent;
        public double ShieldChargeSpeedExtraFactor = 1.0;
        public double ShieldChargeIntervalFactor = 1.0;
        public double ElixirLifePerSecond;
        public double ElixirManaPerSecond;
        public double LifeExtraPercentRegen;
        public double ManaExtraPercentRegen;
        public double ShieldExtraPercentRegen;
        public double ShieldFlatRegen;
        public double LifeLossFlat;
        public double LifeLossPercent;
        public double ShieldLossFlat;
        public double ShieldLossPercent;
        public List<StatAffixContribution> LifeContributions { get; } = new();
        public List<StatAffixContribution> ManaContributions { get; } = new();
        public List<StatAffixContribution> ShieldContributions { get; } = new();
    }
}
