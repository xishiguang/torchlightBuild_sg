using System.Globalization;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Heroes;

/// <summary>枪3·战火狂徒在当前快照下的派生规则数值。</summary>
public sealed record ZealotOfWarValues(
    bool IsActive,
    int BaseTraitRank,
    bool HasArtificialMoon,
    double MagazineCapacity,
    double ExternalProjectileCount,
    double ExternalSplitCount,
    double BaseAmmoDamagePercent,
    bool HasHeat,
    bool HasStopWar,
    int StopWarRank,
    double StopWarExtraDamagePercent,
    bool HasExtremeTemp,
    int ExtremeTempRank,
    double ExtremeTempExtraDamagePercent,
    bool HasEndlessWar,
    int EndlessWarRank,
    double KnockbackDamagePerPercent,
    double KnockbackDistancePercent,
    bool HasEternalFlame,
    int EternalFlameRank,
    double AttackSpeedPerHeatPercent,
    double EternalFlameExtraDamagePercent,
    bool HasRevival,
    double RevivalHeatEffectBonusPercent,
    double RevivalBlockChancePercent,
    double RevivalBlockRatioCapPercent,
    double RevivalResistanceCapPenaltyPercent,
    bool IsStationary)
{
    public static ZealotOfWarValues Inactive { get; } = new(
        false, 1, false, 6, 0, 0, 0,
        false, false, 0, 0, false, 0, 0,
        false, 0, 0, 0,
        false, 0, 0, 0,
        false, 0, 0, 0, 0, false);
}

/// <summary>
/// 枪3「战火狂徒」规则量化：基础 6 发弹匣 + 每投射物/分裂数量 +3、45 焚尽荣光、60 止战之息 / 极端温差、
/// 75 狂战无止 / 战火永燃与专属追忆复苏「自缚枷锁」。
/// 规则依据 tlidb 当前特性、Block/Burning_Red/Overheated 与当前赛季用户确认。
/// </summary>
public static class ZealotOfWarTraitCalculator
{
    public const string BaseTraitId = "620001";
    public const string BurnGloryId = "620011";
    public const string StopWarId = "620021";
    public const string ExtremeTempId = "620022";
    public const string EndlessWarId = "620031";
    public const string EternalFlameId = "620032";
    public const string SelfBindingId = "500203000";

    public const double BaseMagazineCapacity = 6.0;
    public const double MagazinePerProjectileOrSplit = 3.0;
    public const int BaseProjectileCountBonus = 2;
    public const double ReloadBaseSeconds = 0.8;
    public const int HeatMaxEqualsMagazine = 1;
    public const double RedTemperatureDurationSeconds = 10.0;
    public const double RedTemperatureEffectMultiplier = 2.0;
    public const double OverheatDamageTakenPercent = 4.0;
    public const double SelfBindingResistanceCapPenaltyPercent = 60.0;

    private static readonly double[] BaseAmmoDamage = { 20, 26, 32, 38, 38 };
    private static readonly double[] HeatDamagePerStack = { 1.6, 2.0, 2.3, 2.6, 3.0 };
    private static readonly double[] StopWarExtraDamage = { 0, 5, 10, 16, 21 };
    private static readonly double[] ExtremeTempExtraDamage = { 0, 5, 5, 10, 16 };
    private static readonly double[] EndlessWarDamagePerPercent = { 0.2, 0.3, 0.4, 0.5, 0.6 };
    private static readonly double[] EternalFlameExtraDamage = { 0, 5, 10, 16, 21 };

    public static ZealotOfWarValues Evaluate(HeroTraitSnapshot? snapshot, BuildAffixList affixList)
    {
        ArgumentNullException.ThrowIfNull(affixList);
        if (snapshot is null || !snapshot.IsZealotOfWar || snapshot.BaseTraitRank <= 0)
        {
            return ZealotOfWarValues.Inactive;
        }

        int baseRank = Math.Clamp(snapshot.BaseTraitRank, 1, 5);
        int burnRank = snapshot.RankOf(BurnGloryId);
        int stopRank = snapshot.RankOf(StopWarId);
        int extremeRank = snapshot.RankOf(ExtremeTempId);
        int endlessRank = snapshot.RankOf(EndlessWarId);
        int eternalRank = snapshot.RankOf(EternalFlameId);
        bool hasArtificialMoon = baseRank >= 5;
        bool hasHeat = burnRank > 0;
        bool hasStop = stopRank > 0;
        bool hasExtreme = extremeRank > 0;
        bool hasEndless = endlessRank > 0;
        bool hasEternal = eternalRank > 0;
        bool hasRevival = string.Equals(snapshot.SelectedRevivalAffixId, SelfBindingId, StringComparison.Ordinal);
        bool isStationary = snapshot.IsStationary;

        (double externalProjectiles, double externalSplits) = AffixStatCalculator.CalculateMagazineCapacityBonuses(affixList);
        double magazine = BaseMagazineCapacity + MagazinePerProjectileOrSplit
            * (BaseProjectileCountBonus + Math.Max(0, externalProjectiles) + Math.Max(0, externalSplits));

        return new ZealotOfWarValues(
            IsActive: true,
            BaseTraitRank: baseRank,
            HasArtificialMoon: hasArtificialMoon,
            MagazineCapacity: magazine,
            ExternalProjectileCount: externalProjectiles,
            ExternalSplitCount: externalSplits,
            BaseAmmoDamagePercent: BaseAmmoDamage[baseRank - 1],
            HasHeat: hasHeat,
            HasStopWar: hasStop,
            StopWarRank: Math.Max(0, stopRank),
            StopWarExtraDamagePercent: hasStop ? StopWarExtraDamage[Math.Clamp(stopRank, 1, 5) - 1] : 0,
            HasExtremeTemp: hasExtreme,
            ExtremeTempRank: Math.Max(0, extremeRank),
            ExtremeTempExtraDamagePercent: hasExtreme ? ExtremeTempExtraDamage[Math.Clamp(extremeRank, 1, 5) - 1] : 0,
            HasEndlessWar: hasEndless,
            EndlessWarRank: Math.Max(0, endlessRank),
            KnockbackDamagePerPercent: hasEndless ? EndlessWarDamagePerPercent[Math.Clamp(endlessRank, 1, 5) - 1] : 0,
            KnockbackDistancePercent: AffixStatCalculator.CalculateKnockbackDistancePercent(affixList),
            HasEternalFlame: hasEternal,
            EternalFlameRank: Math.Max(0, eternalRank),
            AttackSpeedPerHeatPercent: hasEternal ? 0.4 : 0,
            EternalFlameExtraDamagePercent: hasEternal ? EternalFlameExtraDamage[Math.Clamp(eternalRank, 1, 5) - 1] : 0,
            HasRevival: hasRevival,
            RevivalHeatEffectBonusPercent: hasRevival && isStationary ? 30 : 0,
            RevivalBlockChancePercent: hasRevival && isStationary ? 20 : 0,
            RevivalBlockRatioCapPercent: hasRevival && isStationary ? 20 : 0,
            RevivalResistanceCapPenaltyPercent: hasRevival && !isStationary ? 60 : 0,
            IsStationary: isStationary);
    }

    /// <summary>枪3 的投射物数量与过热承伤贡献。</summary>
    public static Dictionary<CalcAffixStatRow, List<StatAffixContribution>> BuildContributions(HeroTraitSnapshot? snapshot)
    {
        var map = new Dictionary<CalcAffixStatRow, List<StatAffixContribution>>();
        if (snapshot is null || !snapshot.IsZealotOfWar || snapshot.BaseTraitRank <= 0)
        {
            return map;
        }

        string itemTitle = $"英雄特性 · {snapshot.HeroName} · {snapshot.TraitName}";
        map[CalcAffixStatRow.ProjectileCount] = new List<StatAffixContribution>
        {
            new("角色", itemTitle, "战火狂徒", "基础", $"Lv.{snapshot.BaseTraitRank}", "战火狂徒",
                $"基础特性 +{BaseProjectileCountBonus} 投射物数量", StatAffixContributionKind.Flat, BaseProjectileCountBonus, 1, "枪3基础投射物"),
        };

        int stopRank = snapshot.RankOf(StopWarId);
        if (stopRank > 0)
        {
            map[CalcAffixStatRow.DamageReduction] = new List<StatAffixContribution>
            {
                new("角色", itemTitle, "战火狂徒", "60 级", $"Lv.{stopRank}", "止战之息",
                    $"进入过热后可一直维持；过热期间受到的伤害额外 +{OverheatDamageTakenPercent:0.##}%",
                    StatAffixContributionKind.Reduction, -OverheatDamageTakenPercent, 1, "过热承伤"),
            };
        }

        return map;
    }

    public static bool IsProjectileSkill(Skill? skill)
        => skill is not null && skill.HasTag("投射物");

    public static double HeatDamagePercentAtRank(int rank)
        => HeatDamagePerStack[Math.Clamp(rank, 1, 5) - 1];
}
