using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Heroes;

/// <summary>狂人2·雷恩「怒影」在当前快照下的全部派生规则数值（只读；不依赖界面）。</summary>
public sealed record SeethingSilhouetteValues(
    bool IsActive,
    int BaseTraitRank,
    double RawRage,
    bool IsBerserk,
    double EffectiveRage,
    double AttackSpeedPercent,
    double DoubleDamageChancePercent,
    double BerserkMoveSpeedPercent,
    double BerserkSkillRangePercent,
    double BerserkExtraDamagePercent,
    bool HasOffering,
    int OfferingRank,
    bool SpiritAlwaysActive,
    bool PlayerDisarmed,
    double OfferingSpiritDamagePercent,
    double OfferingSelfDamagePercentPerTick,
    double OfferingSelfDamageTickSeconds,
    double OfferingMoveSpeedPenaltyPercent,
    bool HasOnslaught,
    int OnslaughtRank,
    double SpiritDurationSeconds,
    double SpiritAttackSpeedPenaltyPercent,
    bool NoNaturalRageDrain,
    double MeleeRageCostFactor,
    double OnslaughtPlayerDamagePercent,
    bool HasHysteria,
    int HysteriaRank,
    double MissingLifeAttackDamagePercent,
    bool HasGrowingAnger,
    int GrowingAngerRank,
    double RagePerSpiritSkill,
    double GrowingAngerIntervalSeconds,
    double GrowingAngerDoubleDamageMultiplier,
    bool HasSplitForm,
    int SplitFormRank,
    double MaxLifeExtraPercent,
    double RageGainPercentPer40Life,
    bool LifeRecoupNoHit,
    bool HasRageInfusion,
    int RageInfusionRank,
    double RageInfusionStacks,
    double RageInfusionDamagePercent,
    double RageInfusionMaxStacks,
    double RageInfusionDisarmRemovalSeconds,
    double RageGainBonusPercent,
    bool RageInfusionFiveSecondActive,
    bool HasStarfallWasteland,
    bool HasAncientHatred)
{
    public static SeethingSilhouetteValues Inactive { get; } = new(
        false, 1, 0, false, 0, 0, 0, 0, 0, 0,
        false, 0, false, false, 0, 0, 0.2, 0,
        false, 0, 0, 0, false, 1, 0,
        false, 0, 0,
        false, 0, 0, 0.03, 2,
        false, 0, 0, 0, false,
        false, 0, 0, 0, 0, 5, 0, false,
        false, false);
}

/// <summary>
/// 狂人2·怒影特性计算器：基础怒气 / 暴气、45 / 60 / 75 六条特性及愠怒之灵适用条件。
/// 该计算器只负责把规则量化为数值；玩家与灵体的最终 DPS、灵体覆盖率由
/// <see cref="SeethingSpiritCalculator"/> 结合本体 DPS 与技能信息计算。
/// </summary>
public static class SeethingSilhouetteTraitCalculator
{
    public const string BaseTraitId = "320001";
    public const string OfferingId = "320011";
    public const string OnslaughtId = "320012";
    public const string HysteriaId = "320021";
    public const string GrowingAngerId = "320022";
    public const string SplitFormId = "320031";
    public const string RageInfusionId = "320032";

    public const string StarfallWastelandId = "Starfall_Wasteland";
    public const string AncientHatredId = "Ancient_Hatred";

    /// <summary>“最近”在本规则库中的统一时间窗口（秒）。</summary>
    public const double RecentWindowSeconds = 4.0;

    private static readonly double[] BaseBerserkExtraDamage = { 10, 15, 21, 27, 34 };
    private static readonly double[] OfferingSpiritDamage = { 20, 25, 30, 35, 40 };
    private static readonly double[] OnslaughtSpiritDuration = { 1.0, 1.5, 2.0, 2.0, 2.0 };
    private static readonly double[] OnslaughtPlayerDamage = { 40, 47, 54, 61, 68 };
    private static readonly double[] HysteriaMissingLifeAttackDamage = { 0.3, 0.4, 0.5, 0.6, 0.7 };
    private static readonly double[] GrowingAngerRagePerSkill = { 9, 10, 11, 12, 13 };
    private static readonly double[] SplitFormMaxLife = { -15, -10, -5, 0, 5 };
    private static readonly double[] SplitFormRageGainPer40Life = { 1, 1, 2, 2, 2 };
    private static readonly double[] RageInfusionMaxStacks = { 4, 5, 6, 7, 8 };

    /// <summary>按快照计算怒影的派生规则值；非怒影英雄返回 <see cref="SeethingSilhouetteValues.Inactive"/>。</summary>
    public static SeethingSilhouetteValues Evaluate(HeroTraitSnapshot? snapshot)
    {
        if (snapshot is null || !snapshot.IsSeethingSilhouette || snapshot.BaseTraitRank <= 0)
        {
            return SeethingSilhouetteValues.Inactive;
        }

        int baseRank = Math.Clamp(snapshot.BaseTraitRank, 1, 5);
        double rage = Math.Clamp(snapshot.Rage, 0, BuildState.BaseMaxRage);
        double effectiveRage = snapshot.IsBerserk ? rage * 2.0 : rage;

        int offeringRank = snapshot.RankOf(OfferingId);
        int onslaughtRank = snapshot.RankOf(OnslaughtId);
        int hysteriaRank = snapshot.RankOf(HysteriaId);
        int growingAngerRank = snapshot.RankOf(GrowingAngerId);
        int splitFormRank = snapshot.RankOf(SplitFormId);
        int rageInfusionRank = snapshot.RankOf(RageInfusionId);

        bool hasOffering = offeringRank > 0;
        bool hasOnslaught = onslaughtRank > 0;
        bool hasHysteria = hysteriaRank > 0;
        bool hasGrowingAnger = growingAngerRank > 0;
        bool hasSplitForm = splitFormRank > 0;
        bool hasRageInfusion = rageInfusionRank > 0;

        int rageInfusionStacks = 0;
        double rageInfusionDamage = 0;
        double rageInfusionMaxStacks = 0;
        if (hasRageInfusion)
        {
            int rank = Math.Clamp(rageInfusionRank, 1, 5);
            rageInfusionMaxStacks = RageInfusionMaxStacks[rank - 1];
            rageInfusionStacks = (int)Math.Min(
                rageInfusionMaxStacks,
                Math.Floor(Math.Max(0, snapshot.RecentRageGained) / 25.0));
            rageInfusionDamage = rageInfusionStacks * 5.0;
        }

        bool rageInfusionFiveSecondActive = hasRageInfusion
            && snapshot.IsBerserk
            && snapshot.BerserkElapsedSeconds >= 5.0;

        int baseIndex = baseRank - 1;
        int offeringIndex = Math.Clamp(offeringRank, 0, 5) - 1;
        int onslaughtIndex = Math.Clamp(onslaughtRank, 0, 5) - 1;
        int hysteriaIndex = Math.Clamp(hysteriaRank, 0, 5) - 1;
        int growingAngerIndex = Math.Clamp(growingAngerRank, 0, 5) - 1;
        int splitFormIndex = Math.Clamp(splitFormRank, 0, 5) - 1;

        bool playerDisarmed = snapshot.IsBerserk && hasOffering && !rageInfusionFiveSecondActive;
        double missingLifePercent = Math.Clamp(snapshot.MissingLifePercent, 0, 100);
        double hysteriaAttackDamage = hasHysteria
            ? missingLifePercent * HysteriaMissingLifeAttackDamage[hysteriaIndex]
            : 0;

        return new SeethingSilhouetteValues(
            IsActive: true,
            BaseTraitRank: baseRank,
            RawRage: rage,
            IsBerserk: snapshot.IsBerserk,
            EffectiveRage: effectiveRage,
            // “每 5 点怒气 +1%”：按满 5 点怒气取整（与当前其他“每 N 点”规则的取整口径一致）。
            AttackSpeedPercent: Math.Floor(effectiveRage / 5.0),
            DoubleDamageChancePercent: baseRank >= 5 ? Math.Floor(effectiveRage / 5.0) : 0,
            BerserkMoveSpeedPercent: snapshot.IsBerserk ? 20 : 0,
            BerserkSkillRangePercent: snapshot.IsBerserk ? 45 : 0,
            BerserkExtraDamagePercent: snapshot.IsBerserk ? BaseBerserkExtraDamage[baseIndex] : 0,
            HasOffering: hasOffering,
            OfferingRank: Math.Max(0, offeringRank),
            SpiritAlwaysActive: snapshot.IsBerserk && hasOffering,
            PlayerDisarmed: playerDisarmed,
            OfferingSpiritDamagePercent: hasOffering ? OfferingSpiritDamage[offeringIndex] : 0,
            OfferingSelfDamagePercentPerTick: hasOffering ? 1.0 : 0,
            OfferingSelfDamageTickSeconds: 0.2,
            OfferingMoveSpeedPenaltyPercent: hasOffering ? -30 : 0,
            HasOnslaught: hasOnslaught,
            OnslaughtRank: Math.Max(0, onslaughtRank),
            SpiritDurationSeconds: hasOnslaught ? OnslaughtSpiritDuration[onslaughtIndex] : 0,
            SpiritAttackSpeedPenaltyPercent: hasOnslaught ? -30 : 0,
            NoNaturalRageDrain: hasOnslaught,
            MeleeRageCostFactor: hasOnslaught ? 0.5 : 1.0,
            OnslaughtPlayerDamagePercent: hasOnslaught && snapshot.IsBerserk ? OnslaughtPlayerDamage[onslaughtIndex] : 0,
            HasHysteria: hasHysteria,
            HysteriaRank: Math.Max(0, hysteriaRank),
            MissingLifeAttackDamagePercent: hysteriaAttackDamage,
            HasGrowingAnger: hasGrowingAnger,
            GrowingAngerRank: Math.Max(0, growingAngerRank),
            RagePerSpiritSkill: hasGrowingAnger ? GrowingAngerRagePerSkill[growingAngerIndex] : 0,
            GrowingAngerIntervalSeconds: 0.03,
            GrowingAngerDoubleDamageMultiplier: 2,
            HasSplitForm: hasSplitForm,
            SplitFormRank: Math.Max(0, splitFormRank),
            MaxLifeExtraPercent: hasSplitForm ? SplitFormMaxLife[splitFormIndex] : 0,
            RageGainPercentPer40Life: hasSplitForm ? SplitFormRageGainPer40Life[splitFormIndex] : 0,
            LifeRecoupNoHit: hasSplitForm,
            HasRageInfusion: hasRageInfusion,
            RageInfusionRank: Math.Max(0, rageInfusionRank),
            RageInfusionStacks: rageInfusionStacks,
            RageInfusionDamagePercent: rageInfusionDamage,
            RageInfusionMaxStacks: rageInfusionMaxStacks,
            RageInfusionDisarmRemovalSeconds: 5.0,
            RageGainBonusPercent: rageInfusionFiveSecondActive ? 40 : 0,
            RageInfusionFiveSecondActive: rageInfusionFiveSecondActive,
            HasStarfallWasteland: string.Equals(snapshot.SelectedRevivalAffixId, StarfallWastelandId, StringComparison.Ordinal),
            HasAncientHatred: string.Equals(snapshot.SelectedRevivalAffixId, AncientHatredId, StringComparison.Ordinal));
    }

    /// <summary>
    /// 把需要并入现有通用计算行的怒影贡献汇总：攻击速度、额外伤害、移动速度、技能范围、
    /// 额外攻击伤害与双倍伤害几率。最终生命乘区（分裂之形）由 <see cref="BuildMaxLifeExtraContribution"/> 单独提供。
    /// </summary>
    public static Dictionary<CalcAffixStatRow, List<StatAffixContribution>> BuildContributions(HeroTraitSnapshot? snapshot)
    {
        var map = new Dictionary<CalcAffixStatRow, List<StatAffixContribution>>();
        SeethingSilhouetteValues values = Evaluate(snapshot);
        if (!values.IsActive || snapshot is null)
        {
            return map;
        }

        string itemTitle = $"英雄特性 · {snapshot.HeroName} · {snapshot.TraitName}";
        int baseRank = values.BaseTraitRank;

        if (values.AttackSpeedPercent > 0)
        {
            Add(map, CalcAffixStatRow.AttackSpeed, new StatAffixContribution(
                "角色", itemTitle, "怒影", "基础", $"Lv.{baseRank}", "怒影",
                $"每 5 点怒气 +1% 攻击速度 × 有效怒气 {values.EffectiveRage:0.##}（每 5 点取整） = +{values.AttackSpeedPercent:0.##}%",
                StatAffixContributionKind.Percent, values.AttackSpeedPercent, 1, CustomLabel: "怒气攻速"));
        }

        if (values.BerserkExtraDamagePercent > 0)
        {
            Add(map, CalcAffixStatRow.CoreOutput, new StatAffixContribution(
                "角色", itemTitle, "怒影", "基础", $"Lv.{baseRank}", "怒影",
                $"暴气状态下额外 +{values.BerserkExtraDamagePercent:0.##}% 伤害",
                StatAffixContributionKind.Extra, values.BerserkExtraDamagePercent, 1, CustomLabel: "暴气增伤"));
        }

        if (values.RageInfusionDamagePercent > 0)
        {
            Add(map, CalcAffixStatRow.CoreOutput, new StatAffixContribution(
                "角色", itemTitle, "怒影", "75 级", $"Lv.{values.RageInfusionRank}", "斗气化形",
                $"最近 {RecentWindowSeconds:0} 秒每获得 25 点怒气 +5% 伤害：{values.RageInfusionStacks} 层 = +{values.RageInfusionDamagePercent:0.##}%",
                StatAffixContributionKind.Extra, values.RageInfusionDamagePercent, 1, CustomLabel: "斗气化形"));
        }

        if (values.DoubleDamageChancePercent > 0)
        {
            Add(map, CalcAffixStatRow.DoubleDamageChance, new StatAffixContribution(
                "角色", itemTitle, "怒影", "基础·人造月亮", $"Lv.{baseRank}", "怒影",
                $"每 5 点怒气 +1% 双倍伤害几率 × 有效怒气 {values.EffectiveRage:0.##}（每 5 点取整） = +{values.DoubleDamageChancePercent:0.##}%",
                StatAffixContributionKind.Percent, values.DoubleDamageChancePercent, 1, CustomLabel: "人造月亮"));
        }

        if (values.MissingLifeAttackDamagePercent > 0)
        {
            Add(map, CalcAffixStatRow.AttackDamage, new StatAffixContribution(
                "角色", itemTitle, "怒影", "60 级", $"Lv.{values.HysteriaRank}", "歇斯底里",
                $"每 1% 已损生命额外 +0.3%~0.7% 攻击伤害：已损 {snapshot.MissingLifePercent:0.##}% = +{values.MissingLifeAttackDamagePercent:0.##}%",
                StatAffixContributionKind.Extra, values.MissingLifeAttackDamagePercent, 1, CustomLabel: "歇斯底里"));
        }

        if (values.BerserkMoveSpeedPercent != 0)
        {
            Add(map, CalcAffixStatRow.MoveSpeed, new StatAffixContribution(
                "角色", itemTitle, "怒影", "基础", $"Lv.{baseRank}", "怒影",
                "暴气状态下 +20% 移动速度",
                StatAffixContributionKind.Percent, values.BerserkMoveSpeedPercent, 1, CustomLabel: "暴气移速"));
        }

        if (values.OfferingMoveSpeedPenaltyPercent != 0)
        {
            Add(map, CalcAffixStatRow.MoveSpeed, new StatAffixContribution(
                "角色", itemTitle, "怒影", "45 级", $"Lv.{values.OfferingRank}", "献身仪典",
                "-30% 移动速度",
                StatAffixContributionKind.Percent, values.OfferingMoveSpeedPenaltyPercent, 1, CustomLabel: "献身仪典"));
        }

        if (values.BerserkSkillRangePercent != 0)
        {
            Add(map, CalcAffixStatRow.SkillRange, new StatAffixContribution(
                "角色", itemTitle, "怒影", "基础", $"Lv.{baseRank}", "怒影",
                "暴气状态下 +45% 技能范围",
                StatAffixContributionKind.Percent, values.BerserkSkillRangePercent, 1, CustomLabel: "暴气范围"));
        }

        return map;
    }

    /// <summary>分裂之形的最大生命额外乘区贡献（由 LifeCalculator 应用，独立于常规词缀）。</summary>
    public static StatAffixContribution? BuildMaxLifeExtraContribution(HeroTraitSnapshot? snapshot)
    {
        SeethingSilhouetteValues values = Evaluate(snapshot);
        if (!values.IsActive || snapshot is null || !values.HasSplitForm || values.MaxLifeExtraPercent == 0)
        {
            return null;
        }

        return new StatAffixContribution(
            "角色", $"英雄特性 · {snapshot.HeroName} · {snapshot.TraitName}", "怒影", "75 级", $"Lv.{values.SplitFormRank}", "分裂之形",
            $"额外 {values.MaxLifeExtraPercent:+0;-0}% 最大生命",
            StatAffixContributionKind.Extra, values.MaxLifeExtraPercent, 1, CustomLabel: "分裂之形");
    }

    /// <summary>
    /// 判断所选主技能能否被愠怒之灵使用。默认只接受非位移、非引导的近战攻击技能；
    /// [目击星坠的荒原] 时改为非位移、非引导、非抛射的远程攻击投射物技能。
    /// </summary>
    public static bool IsSpiritSkillEligible(Skill? skill, bool starfallWasteland)
    {
        if (skill is null || skill.Kind != SkillKind.Active)
        {
            return false;
        }

        if (skill.HasTag("引导") || skill.HasTag("位移"))
        {
            return false;
        }

        if (starfallWasteland)
        {
            return skill.HasTag("攻击") && skill.HasTag("投射物") && skill.HasTag("远程") && !skill.HasTag("抛射");
        }

        return skill.HasTag("攻击") && skill.HasTag("近战");
    }

    /// <summary>斗气化形的“最近 4 秒获得怒气”折算层数（供提示与测试复用）。</summary>
    public static int RageInfusionStacksFor(double recentRageGained, int rank)
    {
        int clampedRank = Math.Clamp(rank, 1, 5);
        int maxStacks = (int)RageInfusionMaxStacks[clampedRank - 1];
        return (int)Math.Min(maxStacks, Math.Floor(Math.Max(0, recentRageGained) / 25.0));
    }

    private static void Add(Dictionary<CalcAffixStatRow, List<StatAffixContribution>> map, CalcAffixStatRow row, StatAffixContribution contribution)
    {
        if (!map.TryGetValue(row, out List<StatAffixContribution>? list))
        {
            list = new List<StatAffixContribution>();
            map[row] = list;
        }

        list.Add(contribution);
    }
}
