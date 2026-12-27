using TorchlightBuild.Core.Calculation;

namespace TorchlightBuild.Core.Heroes;

/// <summary>狂人·雷恩「怒火」在当前快照下的全部派生规则数值（只读；不依赖界面）。</summary>
public sealed record AngerTraitValues(
    bool IsActive,
    int BaseTraitRank,
    double RawRage,
    double EffectiveRage,
    bool IsBerserk,
    bool HasRighteousFury,
    bool HasFrenzyFurious,
    bool HasTunnelVision,
    bool HasRampaging,
    bool HasUncontrolledAnger,
    double RageDamageExtraPercent,
    double RageMoveSpeedPercent,
    double RageCritValuePercent,
    double NonBurstDamageExtraPercent,
    double BurstExtraDamagePercent,
    double BurstBasePerLevelPercent,
    double BurstAreaExtraPercent,
    double BurstAreaDamageCapPercent,
    double BurstCooldownRatioPercent,
    double RagePerSecond,
    double BurstRageCost,
    double ArtificialMoonCooldownPerTenRagePercent)
{
    public static AngerTraitValues Inactive { get; } = new(
        false, 1, 0, 0, false, false, false, false, false, false,
        0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
}

/// <summary>
/// 狂人1·怒火英雄特性计算器：把当前生效的怒火特性与怒气 / 暴气状态解析为可参与计算的数值。
/// 只处理怒火的 6 个特性节点；不碰其它英雄特性。
/// </summary>
public static class AngerTraitCalculator
{
    public const string BaseTraitId = "310001";
    public const string RighteousFuryId = "310011";
    public const string FrenzyFuriousId = "310012";
    public const string TunnelVisionId = "310021";
    public const string RampagingId = "310031";
    public const string UncontrolledAngerId = "310032";

    private static readonly double[] BaseBurstPerLevel = { 2.9, 3.1, 3.3, 3.5, 3.7 };
    private static readonly double[] RighteousRagePerSecond = { 18, 23, 28, 33, 40 };
    private static readonly double[] RighteousBurstCost = { 8, 7, 6, 5, 4 };
    private static readonly double[] FrenzyCritValuePerRage = { 0.3, 0.5, 0.7, 0.9, 1.1 };
    private static readonly double[] TunnelBurstExtra = { 66, 77, 88, 99, 110 };
    private static readonly double[] RampagingCooldownRatio = { 70, 80, 90, 100, 110 };
    private static readonly double[] UncontrolledAreaDamageCap = { 40, 51, 63, 76, 90 };

    /// <summary>按快照中的怒火特性与怒气 / 暴气状态计算；非怒火英雄或未激活基础特性时返回 <see cref="AngerTraitValues.Inactive"/>。</summary>
    public static AngerTraitValues Evaluate(HeroTraitSnapshot? snapshot)
    {
        if (snapshot is null || !snapshot.IsAnger || snapshot.BaseTraitRank <= 0)
        {
            return AngerTraitValues.Inactive;
        }

        int baseRank = Math.Clamp(snapshot.BaseTraitRank, 1, 5);
        double rawRage = Math.Clamp(snapshot.Rage, 0, BuildState.BaseMaxRage);
        double effectiveRage = rawRage * (snapshot.IsBerserk ? 2.0 : 1.0);

        int righteousRank = snapshot.RankOf(RighteousFuryId);
        int frenzyRank = snapshot.RankOf(FrenzyFuriousId);
        int tunnelRank = snapshot.RankOf(TunnelVisionId);
        int rampagingRank = snapshot.RankOf(RampagingId);
        int uncontrolledRank = snapshot.RankOf(UncontrolledAngerId);

        bool hasRighteous = righteousRank > 0;
        bool hasFrenzy = frenzyRank > 0;
        bool hasTunnel = tunnelRank > 0;
        bool hasRampaging = rampagingRank > 0;
        bool hasUncontrolled = uncontrolledRank > 0;

        double rageDamage = 0.22 * effectiveRage;
        double rageMove = 0.1 * effectiveRage;
        double critValue = hasFrenzy ? FrenzyCritValuePerRage[Math.Clamp(frenzyRank, 1, 5) - 1] * effectiveRage : 0;

        return new AngerTraitValues(
            IsActive: true,
            BaseTraitRank: baseRank,
            RawRage: rawRage,
            EffectiveRage: effectiveRage,
            IsBerserk: snapshot.IsBerserk,
            HasRighteousFury: hasRighteous,
            HasFrenzyFurious: hasFrenzy,
            HasTunnelVision: hasTunnel,
            HasRampaging: hasRampaging,
            HasUncontrolledAnger: hasUncontrolled,
            RageDamageExtraPercent: rageDamage,
            RageMoveSpeedPercent: rageMove,
            RageCritValuePercent: critValue,
            NonBurstDamageExtraPercent: hasTunnel ? -80 : 0,
            BurstExtraDamagePercent: hasTunnel ? TunnelBurstExtra[Math.Clamp(tunnelRank, 1, 5) - 1] : 0,
            BurstBasePerLevelPercent: BaseBurstPerLevel[baseRank - 1],
            BurstAreaExtraPercent: hasUncontrolled ? 200 : 0,
            BurstAreaDamageCapPercent: hasUncontrolled ? UncontrolledAreaDamageCap[Math.Clamp(uncontrolledRank, 1, 5) - 1] : 0,
            BurstCooldownRatioPercent: hasRampaging ? RampagingCooldownRatio[Math.Clamp(rampagingRank, 1, 5) - 1] : 0,
            RagePerSecond: !snapshot.IsBerserk
                ? 0
                : hasRighteous
                    ? RighteousRagePerSecond[Math.Clamp(righteousRank, 1, 5) - 1]
                    : -15,
            BurstRageCost: hasRighteous ? RighteousBurstCost[Math.Clamp(righteousRank, 1, 5) - 1] : 0,
            ArtificialMoonCooldownPerTenRagePercent: baseRank >= 5 ? 1.5 : 0);
    }

    /// <summary>
    /// 汇总需要并入现有通用词缀行的怒火贡献：
    /// 额外伤害（每点怒气 / 顾此失彼非爆裂 -80%）、移动速度（每点怒气）、
    /// 攻击 / 法术暴击值提高（怒不可遏每点怒气）。
    /// </summary>
    public static Dictionary<CalcAffixStatRow, List<StatAffixContribution>> BuildContributions(HeroTraitSnapshot? snapshot)
    {
        var map = new Dictionary<CalcAffixStatRow, List<StatAffixContribution>>();
        AngerTraitValues values = Evaluate(snapshot);
        if (!values.IsActive || snapshot is null)
        {
            return map;
        }

        string itemTitle = $"英雄特性 · {snapshot.HeroName} · {snapshot.TraitName}";
        string rageText = values.IsBerserk
            ? $"每拥有 1 点怒气，额外 0.22% 伤害 × {values.RawRage:0.##} 怒气 × 暴气 2 倍 = +{values.RageDamageExtraPercent:0.##}%"
            : $"每拥有 1 点怒气，额外 0.22% 伤害 × {values.RawRage:0.##} 怒气 = +{values.RageDamageExtraPercent:0.##}%";

        if (values.RageDamageExtraPercent != 0)
        {
            var contribution = new StatAffixContribution(
                "角色", itemTitle, "怒火", "基础", $"Lv.{values.BaseTraitRank}", "怒火",
                rageText, StatAffixContributionKind.Extra, values.RageDamageExtraPercent, 1, CustomLabel: "怒气增伤");
            map[CalcAffixStatRow.CoreOutput] = new List<StatAffixContribution> { contribution };
            map[CalcAffixStatRow.ExtraDamageBonus] = new List<StatAffixContribution> { contribution };
        }

        if (values.HasTunnelVision && values.NonBurstDamageExtraPercent != 0)
        {
            var penalty = new StatAffixContribution(
                "角色", itemTitle, "怒火", "60 级", "Lv.5", "顾此失彼",
                "非爆裂技能额外 -80% 伤害（按独立额外乘区计算）",
                StatAffixContributionKind.Extra, values.NonBurstDamageExtraPercent, 1, CustomLabel: "特性");
            Add(map, CalcAffixStatRow.CoreOutput, penalty);
            Add(map, CalcAffixStatRow.ExtraDamageBonus, penalty);
        }

        if (values.RageMoveSpeedPercent != 0)
        {
            string text = values.IsBerserk
                ? $"每拥有 1 点怒气，0.1% 移动速度 × {values.RawRage:0.##} 怒气 × 暴气 2 倍 = +{values.RageMoveSpeedPercent:0.##}%"
                : $"每拥有 1 点怒气，0.1% 移动速度 × {values.RawRage:0.##} 怒气 = +{values.RageMoveSpeedPercent:0.##}%";
            Add(map, CalcAffixStatRow.MoveSpeed, new StatAffixContribution(
                "角色", itemTitle, "怒火", "基础", $"Lv.{values.BaseTraitRank}", "怒火",
                text, StatAffixContributionKind.Percent, values.RageMoveSpeedPercent, 1, CustomLabel: "怒气移速"));
        }

        if (values.RageCritValuePercent != 0)
        {
            var crit = new StatAffixContribution(
                "角色", itemTitle, "怒火", "45 级", "Lv.5", "怒不可遏",
                $"每拥有 1 点怒气，0.3%~1.1% 暴击值 × {values.RawRage:0.##} 怒气 × 暴气 2 倍 = +{values.RageCritValuePercent:0.##}% 暴击值",
                StatAffixContributionKind.Percent, values.RageCritValuePercent, 1, CustomLabel: "怒气暴击值");
            Add(map, CalcAffixStatRow.AttackCritChance, crit);
            Add(map, CalcAffixStatRow.SpellCritChance, crit);
        }

        return map;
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
