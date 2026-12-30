using TorchlightBuild.Core.Calculation;

namespace TorchlightBuild.Core.Heroes;

/// <summary>
/// 时空见证者·尤加「时空流逝」在当前快照下的派生规则数值（纯值，可跨线程传递）。
/// <see cref="TurbulenceDurationFactor"/> = 时空乱流持续时间因子 = 基础 2 秒 ×（1 + 额外持续时间%），已含基础 2 秒。
/// </summary>
public sealed record SpacetimeElapseValues(
    bool IsActive,
    int BaseTraitRank,
    int AccelerateRank,
    int UpheavalRank,
    int CutRank,
    int StagnationRank,
    int ExpansionRank,
    bool HasOtherWorldRevival,
    bool HasPrivateUniverseRevival,
    double BaseRecordPercent,
    double AccelerateRecordPercent,
    double StagnationRecordPercent,
    double TurbulenceDurationFactor,
    double UpheavalDotExtraPercent,
    double CutDamageReductionPercent,
    double OtherWorldReapSecondsPerSecond,
    double TormentDotExtraPercent)
{
    public static SpacetimeElapseValues Inactive { get; } = new(
        false, 1, 0, 0, 0, 0, 0, false, false,
        0, 0, 0, 1.0, 0, 0, 0, 0);

    /// <summary>
    /// 扭曲时空记录比例 X% = 基础特性等级记录比例（30/35/40/45/50）＋ 时空加速 5 层合计 ＋ 时空停滞，
    /// 按用户确认口径「记录伤害提高百分比直接相加」（不在 X% 之外再乘）。
    /// </summary>
    public double RecordPercent => BaseRecordPercent + AccelerateRecordPercent + StagnationRecordPercent;
}

/// <summary>
/// 时空见证者 尤加 · 时空流逝（英雄 id <c>Spacetime_Elapse</c>，基础特性 <c>1310001</c>）规则量化（2026-12-30 用户确认）：
/// <para>
/// 特性增伤倍率 M = (X% × 记录伤害1 + X% × 记录伤害2) × （1 + 技能效果持续时间）× 时空乱流基础持续时间（2 秒）× （1 + 时空乱流额外持续时间），
/// 仅对持续伤害有效（仅 <see cref="DamageCalcMode.Dot"/> 生效）；特性伤害作用为 持续秒伤 ×（1 + M）。
/// </para>
/// <list type="bullet">
///   <item>记录伤害1 = 记录的持续伤害（占持续秒伤比例 = 收割系数 ≥ 1 时为 1 ÷ 收割系数，否则 100%）；</item>
///   <item>记录伤害2 = 记录的收割 / 额外结算伤害（占比 = 1 − 记录伤害1）；</item>
///   <item>X%：基础特性 Lv1~5 = 30/35/40/45/50，时空加速每层 5/6.5/8/9.5/11（默认满 5 层）、时空停滞 60/70/80/90/100 直接相加；</item>
///   <item>技能效果持续时间：直接读取「其他 · 技能效果持续时间」行（通用词缀口径，不含地面 / 战吼等专项）；</item>
///   <item>时空乱流持续时间 = 基础 2 秒 ×（1 + 普通% ÷ 100）× Π(1 + 额外% ÷ 100)（<see cref="TurbulenceBaseDurationSeconds"/> = 2）：
///   私人宇宙 +40%（普通）；人造月亮（基础 Lv5）+25%、时空膨胀 Lv1~5 +50/62/74/86/98%、时空停滞 Lv1~5 -40/43/46/49/50%（额外独立乘区）；</item>
///   <item>时空剧变（45）：扭曲时空持续期间额外 +30/37/44/51/58% 持续伤害，默认扭曲时空常驻 100% 覆盖，独立额外乘区；</item>
///   <item>时空切割（60）：造成持续伤害获得折磨 → 按折磨满 3 层（每层 +5% 持续伤害 × 实际折磨效果）计入持续伤害；
///   扭曲时空期间额外 -10/14/18/21/24% 受到伤害，并入通用减伤（默认扭曲时空常驻）；</item>
///   <item>追忆复苏「致另一个时空的我」(500201000)：收割 1 秒 / 2 秒回复 → 平均每秒 +0.5 秒收割（并入基础每秒收割时间）；</item>
///   <item>追忆复苏「私人宇宙」(500201100)：+40% 时空乱流持续时间（并入上面的普通项）。</item>
/// </list>
/// 时空加速层数、时空剧变 / 时空切割覆盖率均按默认「满层 / 常驻」处理，不提供配置项。
/// </summary>
public static class SpacetimeElapseTraitCalculator
{
    public const string HeroId = "Spacetime_Elapse";
    public const string BaseTraitId = "1310001";
    public const string AccelerateId = "1310011";   // 45 级：时空加速
    public const string UpheavalId = "1310012";     // 45 级：时空剧变
    public const string CutId = "1310021";          // 60 级：时空切割
    public const string StagnationId = "1310031";   // 75 级：时空停滞
    public const string ExpansionId = "1310032";    // 75 级：时空膨胀
    public const string OtherWorldRevivalId = "500201000";      // 追忆复苏：致另一个时空的我
    public const string PrivateUniverseRevivalId = "500201100"; // 追忆复苏：私人宇宙

    /// <summary>时空加速默认满层数（每存在 1 秒 1 层，最多 5 层）。</summary>
    public const int AccelerateMaxStacks = 5;

    /// <summary>时空乱流基础持续时间（秒）：公式中固定乘 2，所有「±N% 时空乱流持续时间」均在该 2 秒基础上折算。</summary>
    public const double TurbulenceBaseDurationSeconds = 2.0;

    /// <summary>人造月亮（基础特性 Lv5）：额外 +25% 时空乱流的持续时间。</summary>
    public const double ArtificialMoonTurbulenceExtraPercent = 25.0;

    /// <summary>追忆复苏「私人宇宙」：+40% 时空乱流的持续时间（普通百分比，无「额外」字样）。</summary>
    public const double PrivateUniverseDurationPercent = 40.0;

    /// <summary>追忆复苏「致另一个时空的我」：收割 1 秒持续伤害，同一目标 2 秒回复时间 → 平均每秒 0.5 秒收割。</summary>
    public const double OtherWorldReapSecondsPerSecond = 0.5;

    private static readonly double[] BaseRecordPercents = { 30, 35, 40, 45, 50 };
    private static readonly double[] AcceleratePerStackPercents = { 5, 6.5, 8, 9.5, 11 };
    private static readonly double[] UpheavalExtraPercents = { 30, 37, 44, 51, 58 };
    private static readonly double[] CutReductionPercents = { 10, 14, 18, 21, 24 };
    private static readonly double[] StagnationTurbulenceExtraPercents = { -40, -43, -46, -49, -50 };
    private static readonly double[] StagnationRecordPercents = { 60, 70, 80, 90, 100 };
    private static readonly double[] ExpansionDurationExtraPercents = { 50, 62, 74, 86, 98 };

    /// <summary>某特性等级对应的基础记录比例（Lv1~5 → 30/35/40/45/50）。</summary>
    public static double BaseRecordPercentAt(int rank) => BaseRecordPercents[Math.Clamp(rank, 1, 5) - 1];

    /// <param name="snapshot">当前英雄特性快照。</param>
    /// <param name="tormentEffectFactor">「折磨效果」实际倍率（基础 100% → 1.0），用于时空切割的折磨折算。</param>
    public static SpacetimeElapseValues Evaluate(HeroTraitSnapshot? snapshot, double tormentEffectFactor = 1.0)
    {
        if (snapshot is null || !snapshot.IsSpacetimeElapse)
        {
            return SpacetimeElapseValues.Inactive;
        }

        int baseRank = Math.Clamp(snapshot.BaseTraitRank, 1, 5);
        int accelerateRank = Math.Clamp(snapshot.RankOf(AccelerateId), 0, 5);
        int upheavalRank = Math.Clamp(snapshot.RankOf(UpheavalId), 0, 5);
        int cutRank = Math.Clamp(snapshot.RankOf(CutId), 0, 5);
        int stagnationRank = Math.Clamp(snapshot.RankOf(StagnationId), 0, 5);
        int expansionRank = Math.Clamp(snapshot.RankOf(ExpansionId), 0, 5);

        double baseRecord = BaseRecordPercents[baseRank - 1];
        double accelerateRecord = accelerateRank > 0 ? AcceleratePerStackPercents[accelerateRank - 1] * AccelerateMaxStacks : 0;
        double stagnationRecord = stagnationRank > 0 ? StagnationRecordPercents[stagnationRank - 1] : 0;

        // 时空乱流持续时间 = 基础 2 秒 ×（1 + 普通% ÷ 100）× Π(1 + 额外% ÷ 100)
        double normalDurationPercent = 0;
        double extraDurationFactor = 1.0;
        if (baseRank >= 5)
        {
            // 人造月亮（基础特性 Lv5）：额外 +25% 时空乱流的持续时间
            extraDurationFactor *= 1 + ArtificialMoonTurbulenceExtraPercent / 100.0;
        }

        if (expansionRank > 0)
        {
            // 时空膨胀：额外 +50/62/74/86/98% 扭曲时空与时空乱流的持续时间
            extraDurationFactor *= 1 + ExpansionDurationExtraPercents[expansionRank - 1] / 100.0;
        }

        if (stagnationRank > 0)
        {
            // 时空停滞：额外 -40/43/46/49/50% 时空乱流的持续时间
            extraDurationFactor *= Math.Max(0, 1 + StagnationTurbulenceExtraPercents[stagnationRank - 1] / 100.0);
        }

        bool hasPrivateUniverse = string.Equals(snapshot.SelectedRevivalAffixId, PrivateUniverseRevivalId, StringComparison.Ordinal);
        if (hasPrivateUniverse)
        {
            // 私人宇宙：+40% 时空乱流的持续时间（普通百分比）
            normalDurationPercent += PrivateUniverseDurationPercent;
        }

        // 时空乱流基础持续 2 秒，按用户口径直接作为乘区 ×2
        double turbulenceFactor = TurbulenceBaseDurationSeconds * (1 + normalDurationPercent / 100.0) * extraDurationFactor;

        bool hasOtherWorld = string.Equals(snapshot.SelectedRevivalAffixId, OtherWorldRevivalId, StringComparison.Ordinal);
        double upheavalExtra = upheavalRank > 0 ? UpheavalExtraPercents[upheavalRank - 1] : 0;
        double cutReduction = cutRank > 0 ? CutReductionPercents[cutRank - 1] : 0;
        double reapSeconds = hasOtherWorld ? OtherWorldReapSecondsPerSecond : 0;
        double tormentExtra = cutRank > 0
            ? GameConstants.TormentDotDamagePerStackPercent * GameConstants.TormentMaxStacks * Math.Max(0, tormentEffectFactor)
            : 0;

        return new SpacetimeElapseValues(
            IsActive: true,
            BaseTraitRank: baseRank,
            AccelerateRank: accelerateRank,
            UpheavalRank: upheavalRank,
            CutRank: cutRank,
            StagnationRank: stagnationRank,
            ExpansionRank: expansionRank,
            HasOtherWorldRevival: hasOtherWorld,
            HasPrivateUniverseRevival: hasPrivateUniverse,
            BaseRecordPercent: baseRecord,
            AccelerateRecordPercent: accelerateRecord,
            StagnationRecordPercent: stagnationRecord,
            TurbulenceDurationFactor: turbulenceFactor,
            UpheavalDotExtraPercent: upheavalExtra,
            CutDamageReductionPercent: cutReduction,
            OtherWorldReapSecondsPerSecond: reapSeconds,
            TormentDotExtraPercent: tormentExtra);
    }

    /// <summary>
    /// 时空切割（60 级）：扭曲时空持续期间额外 -N% 受到的伤害（默认扭曲时空常驻），并入通用减伤行。
    /// </summary>
    public static Dictionary<CalcAffixStatRow, List<StatAffixContribution>> BuildContributions(HeroTraitSnapshot? snapshot)
    {
        var map = new Dictionary<CalcAffixStatRow, List<StatAffixContribution>>();
        if (snapshot is null || !snapshot.IsSpacetimeElapse || snapshot.BaseTraitRank <= 0)
        {
            return map;
        }

        int cutRank = Math.Clamp(snapshot.RankOf(CutId), 0, 5);
        if (cutRank > 0)
        {
            double pct = CutReductionPercents[cutRank - 1];
            string itemTitle = $"英雄特性 · {snapshot.HeroName} · {snapshot.TraitName}";
            map[CalcAffixStatRow.DamageReduction] = new List<StatAffixContribution>
            {
                new("角色", itemTitle, "时空流逝", "60 级", $"Lv.{cutRank}", "时空切割",
                    $"扭曲时空持续期间额外 -{pct:0.##}% 受到的伤害（默认扭曲时空常驻）",
                    StatAffixContributionKind.Reduction, -pct, 1, "时空切割减伤"),
            };
        }

        return map;
    }
}
