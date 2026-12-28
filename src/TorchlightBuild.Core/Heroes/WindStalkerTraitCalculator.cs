using TorchlightBuild.Core.Calculation;

namespace TorchlightBuild.Core.Heroes;

/// <summary>猫1·疾风追猎的衍生规则数值。</summary>
public sealed record WindStalkerValues(
    bool IsActive,
    int BaseTraitRank,
    bool HasArtificialMoon,
    bool HasMerry,
    int MerryRank,
    bool HasPlay,
    int PlayRank,
    bool HasCatEye,
    int CatEyeRank,
    bool HasCatClaw,
    int CatClawRank,
    bool HasCatBarrage,
    int CatBarrageRank,
    bool HasCatPounce,
    int CatPounceRank,
    bool HasRevival,
    double StalkerLayerCap,
    double StalkerLayers,
    double StalkerDamagePerLayerPercent,
    double BaseAttackDamagePercent,
    double MerryMoveSpeedCoeffPercent,
    double MerryDamageCapPercent,
    double PlayAttackSpeedPercent,
    double CatEyeDamagePercent,
    double CatClawExtraIncrementPercent,
    double CatBarrageExtraDamagePercent,
    double CatPounceChancePerMoveSpeedPercent,
    double HuntingInstinctUptimePercent,
    bool HasArtificialMoonMark,
    double MarkCritDamageTakenPercent,
    double MarkEvasionReductionPercent)
{
    public static WindStalkerValues Inactive { get; } = new(
        false, 1, false, false, 0, false, 0, false, 0, false, 0, false, 0, false, 0, false,
        0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, false, 0, 0);
}

/// <summary>
/// 猫1「疾风追猎」规则量化：基础追猎 / 45 游兴或嬉戏 / 60 猫眼视界或猫爪无影 /
/// 75 猫爪连弹或猫猫俯冲 / 专属追忆复苏「猫咪的彻夜游猎」。
/// 连续攻击本身的几率、最大计数、伤害递增、+20% 攻速由 <see cref="Calculation.MultistrikeCalculator"/> 统一计算；
/// 本类只描述猫1对这些连续攻击规则的增量。
/// </summary>
public static class WindStalkerTraitCalculator
{
    public const string BaseTraitId = "700001";
    public const string MerryId = "700011";
    public const string PlayId = "700012";
    public const string CatEyeId = "700021";
    public const string CatClawId = "700022";
    public const string CatBarrageId = "700031";
    public const string CatPounceId = "700032";
    public const string NightSafariId = "500203100";

    public const double BaseMoveSpeedPercent = 26;
    public const double StalkerDamagePerLayerPercent = 13;
    public const double StalkerInitialCap = 3;
    public const double StalkerCatEyeCapBonus = 3;
    public const double StalkerDurationSeconds = 4;
    public const double HuntStacks = 5;
    public const double HuntStackIntervalSeconds = 1;
    public const double HuntingInstinctDurationSeconds = 30;
    public const double HuntingInstinctMaxAttackDamagePercent = 15;
    public const double MarkCritDamagePercent = 10;
    public const double MarkEvasionReductionPercent = 20;

    private static readonly double[] BaseAttackDamage = { 0, 5, 10, 15, 20 };
    private static readonly double[] MerryCoeff = { 20, 24, 28, 32, 36 };
    private static readonly double[] MerryCap = { 30, 36, 42, 48, 54 };
    private static readonly double[] PlayAttackSpeed = { 2, 6, 12, 18, 24 };
    private static readonly double[] CatEyeDamage = { -4, 2, 8, 14, 20 };
    private static readonly double[] CatClawExtraIncrement = { 27, 34, 41, 48, 55 };
    private static readonly double[] CatBarrageDamage = { -18, -12, -6, 0, 6 };
    private static readonly double[] CatPounceChance = { 0.24, 0.27, 0.3, 0.33, 0.36 };

    public static WindStalkerValues Evaluate(HeroTraitSnapshot? snapshot)
    {
        if (snapshot is null || !snapshot.IsWindStalker || snapshot.BaseTraitRank <= 0)
        {
            return WindStalkerValues.Inactive;
        }

        int baseRank = Math.Clamp(snapshot.BaseTraitRank, 1, 5);
        int merryRank = snapshot.RankOf(MerryId);
        int playRank = snapshot.RankOf(PlayId);
        int catEyeRank = snapshot.RankOf(CatEyeId);
        int catClawRank = snapshot.RankOf(CatClawId);
        int catBarrageRank = snapshot.RankOf(CatBarrageId);
        int catPounceRank = snapshot.RankOf(CatPounceId);
        bool hasMerry = merryRank > 0;
        bool hasPlay = playRank > 0;
        bool hasCatEye = catEyeRank > 0;
        bool hasCatClaw = catClawRank > 0;
        bool hasCatBarrage = catBarrageRank > 0;
        bool hasCatPounce = catPounceRank > 0;
        bool hasRevival = string.Equals(snapshot.SelectedRevivalAffixId, NightSafariId, StringComparison.Ordinal);
        bool hasArtificialMoon = baseRank >= 5;

        double layerCap = StalkerInitialCap + (hasCatEye && baseRank > 0 ? StalkerCatEyeCapBonus : 0);
        double layers = layerCap;
        double markBonus = hasArtificialMoon ? 1.3 : 1.0;

        return new WindStalkerValues(
            IsActive: true,
            BaseTraitRank: baseRank,
            HasArtificialMoon: hasArtificialMoon,
            HasMerry: hasMerry,
            MerryRank: Math.Max(0, merryRank),
            HasPlay: hasPlay,
            PlayRank: Math.Max(0, playRank),
            HasCatEye: hasCatEye,
            CatEyeRank: Math.Max(0, catEyeRank),
            HasCatClaw: hasCatClaw,
            CatClawRank: Math.Max(0, catClawRank),
            HasCatBarrage: hasCatBarrage,
            CatBarrageRank: Math.Max(0, catBarrageRank),
            HasCatPounce: hasCatPounce,
            CatPounceRank: Math.Max(0, catPounceRank),
            HasRevival: hasRevival,
            StalkerLayerCap: layerCap,
            StalkerLayers: layers,
            StalkerDamagePerLayerPercent: StalkerDamagePerLayerPercent,
            BaseAttackDamagePercent: BaseAttackDamage[baseRank - 1],
            MerryMoveSpeedCoeffPercent: hasMerry ? MerryCoeff[Math.Clamp(merryRank, 1, 5) - 1] : 0,
            MerryDamageCapPercent: hasMerry ? MerryCap[Math.Clamp(merryRank, 1, 5) - 1] : 0,
            PlayAttackSpeedPercent: hasPlay ? PlayAttackSpeed[Math.Clamp(playRank, 1, 5) - 1] : 0,
            CatEyeDamagePercent: hasCatEye ? CatEyeDamage[Math.Clamp(catEyeRank, 1, 5) - 1] : 0,
            CatClawExtraIncrementPercent: hasCatClaw ? CatClawExtraIncrement[Math.Clamp(catClawRank, 1, 5) - 1] : 0,
            CatBarrageExtraDamagePercent: hasCatBarrage ? CatBarrageDamage[Math.Clamp(catBarrageRank, 1, 5) - 1] : 0,
            CatPounceChancePerMoveSpeedPercent: hasCatPounce ? CatPounceChance[Math.Clamp(catPounceRank, 1, 5) - 1] : 0,
            HuntingInstinctUptimePercent: hasRevival
                ? HuntingInstinctDurationSeconds / (HuntingInstinctDurationSeconds + HuntStacks * HuntStackIntervalSeconds) * 100.0
                : 0,
            HasArtificialMoonMark: hasArtificialMoon,
            MarkCritDamageTakenPercent: hasArtificialMoon ? MarkCritDamagePercent * markBonus : 0,
            MarkEvasionReductionPercent: hasArtificialMoon ? MarkEvasionReductionPercent * markBonus : 0);
    }

    /// <summary>当前自动估算下达到满层的追猎层数（基础 3，猫眼视界最多 +3）。</summary>
    public static double ResolveStalkerLayers(HeroTraitSnapshot? snapshot)
    {
        WindStalkerValues v = Evaluate(snapshot);
        return v.IsActive ? v.StalkerLayers : 0;
    }

    /// <summary>猫爪连弹：每 3 层追猎 +1 初始连续攻击计数。</summary>
    public static double ResolveInitialCountBonus(HeroTraitSnapshot? snapshot)
    {
        WindStalkerValues v = Evaluate(snapshot);
        return v.IsActive && v.HasCatBarrage ? Math.Floor(v.StalkerLayers / 3.0) : 0;
    }

    /// <summary>猫眼视界 / 猫爪无影 / 猫爪连弹等英雄特性提供的通用计算行贡献（移动速度基础 +26%）。</summary>
    public static Dictionary<CalcAffixStatRow, List<StatAffixContribution>> BuildContributions(HeroTraitSnapshot? snapshot)
    {
        var map = new Dictionary<CalcAffixStatRow, List<StatAffixContribution>>();
        if (snapshot is null || !snapshot.IsWindStalker || snapshot.BaseTraitRank <= 0)
        {
            return map;
        }

        string itemTitle = $"英雄特性 · {snapshot.HeroName} · {snapshot.TraitName}";
        map[CalcAffixStatRow.MoveSpeed] = new List<StatAffixContribution>
        {
            new("角色", itemTitle, "疾风追猎", "基础", $"Lv.{snapshot.BaseTraitRank}", "疾风追猎",
                $"基础特性 +{BaseMoveSpeedPercent:0.##}% 移动速度；每移动 1 米获得一层追猎（持续 4 秒，上限 3 层；猫眼视界最多 +3 层上限）",
                StatAffixContributionKind.Percent, BaseMoveSpeedPercent, 1, "疾风追猎移速"),
        };
        return map;
    }
}
