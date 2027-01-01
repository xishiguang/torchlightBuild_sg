using System.Globalization;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Heroes;

/// <summary>
/// 圣枪·卡里诺「至暗掠影」（枪2）在当前快照下的全部派生规则数值（只读；不依赖界面）。
/// 规则依据 tlidb 当前特性文本、Deflection / Fortitude 帮助页与 2026-12-28 用户确认：
/// 弹匣总容量 12 发；投射物返回可对单体来回各命中一次；自动装填按 0.6 秒 / 2 发循环；
/// 偏斜与强硬属于配置项「角色状态」。
/// </summary>
public sealed record LethalFlashValues(
    bool IsActive,
    int BaseTraitRank,
    double MagazineCapacity,
    double BaseAmmoDamagePercent,
    bool HasArtificialMoon,
    int BaseProjectileCountBonus,
    int ScatteringExtraProjectileCount,
    double ScatteringExtraDamagePercent,
    bool HasOuroboros,
    int OuroborosRank,
    double OuroborosDamagePenaltyPercent,
    double OuroborosReturnDistancePercent,
    bool HasDesperateClose,
    int DesperateCloseRank,
    double DesperateCloseRangePenaltyPercent,
    double DesperateCloseDamagePercent,
    bool HasShadowMagazine,
    int ShadowMagazineRank,
    double ShadowMagazineReloadSpeedPerProjectileSpeedPercent,
    double ShadowMagazineReloadCountPer70,
    double ShadowMagazineAmmoDamagePercent,
    bool HasSilentBounce,
    int SilentBounceRank,
    double SilentBounceDamagePercent,
    int SilentBounceExtraBounceCount,
    bool HasBornOfShadow,
    int BornOfShadowRank,
    double BornOfShadowDeflectionDamagePercent,
    double BornOfShadowNoDeflectionDamageReductionPercent,
    bool HasHiddenNight,
    double HiddenNightProjectileDamagePercent,
    int DeflectionStacks,
    int FortitudeStacks,
    bool HasDeflection,
    double DeflectionDamageReductionPercent,
    double FortitudeDamageReductionPercent,
    int DeflectionMaxStacks)
{
    public static LethalFlashValues Inactive { get; } = new(
        false, 1, 12, 0, false, 0, 0, 0,
        false, 0, 0, 0,
        false, 0, 0, 0,
        false, 0, 0, 0, 0,
        false, 0, 0, 0,
        false, 0, 0, 0,
        false, 0,
        0, 0, false, 0, 0, 4);
}

/// <summary>
/// 枪2「至暗掠影」特性规则量化：基础弹药 / 装填、45 级衔尾恶蛇 / 绝境迫近、
/// 60 级掠影弹匣、75 级掷地无声 / 向影而生与专属追忆复苏「潜入夜色」。
/// </summary>
public static class LethalFlashTraitCalculator
{
    public const string BaseTraitId = "610001";
    public const string OuroborosId = "610011";
    public const string DesperateCloseId = "610012";
    public const string ShadowMagazineId = "610021";
    public const string SilentBounceId = "610031";
    public const string BornOfShadowId = "610032";

    /// <summary>专属追忆复苏词缀：潜入夜色。</summary>
    public const string HiddenNightId = "500202900";

    /// <summary>弹匣总容量：用户确认 12 发（基础 0 + 特性 +12）。</summary>
    public const double MagazineCapacity = 12.0;

    /// <summary>基础装填时间（秒）。</summary>
    public const double ReloadBaseSeconds = 0.6;

    /// <summary>每次基础装填的弹药数量。</summary>
    public const int ReloadBaseCount = 2;

    /// <summary>基础特性：每个弹匣容量 / 基础额外伤害档位。</summary>
    public const int BaseProjectileCountBonus = 2;
    public const int ScatteringProjectileCountBonus = 2;
    public const double ScatteringExtraDamagePercent = 7.4; // 1 级散射辅助：+2 投射物数量、额外 +7.4% 伤害

    public const double OuroborosReturnDistancePercent = 75.0;
    public const double DesperateCloseRangePenaltyPercent = -70.0;

    private static readonly double[] BaseAmmoDamage = { 50, 57, 65, 73, 82 };
    private static readonly double[] OuroborosPenalty = { 40, 37.5, 35, 32.5, 30 };
    private static readonly double[] DesperateCloseDamage = { 46, 53, 60, 69, 77 };
    private static readonly double[] ShadowMagazineReloadPerProjectileSpeed = { 2, 2.5, 3, 3.5, 4 };
    private static readonly double[] ShadowMagazineAmmoDamage = { 5, 10, 16, 21, 27 };
    private static readonly double[] SilentBounceDamage = { 28, 34, 40, 47, 55 };
    private static readonly double[] BornOfShadowDeflectionDamage = { 32, 38, 44, 50, 56 };
    private static readonly double[] BornOfShadowNoDeflectionReduction = { 24, 28, 31, 34, 37 };

    public static LethalFlashValues Evaluate(HeroTraitSnapshot? snapshot)
    {
        if (snapshot is null || !snapshot.IsLethalFlash || snapshot.BaseTraitRank <= 0)
        {
            return LethalFlashValues.Inactive;
        }

        int baseRank = Math.Clamp(snapshot.BaseTraitRank, 1, 5);
        int ouroborosRank = snapshot.RankOf(OuroborosId);
        int desperateRank = snapshot.RankOf(DesperateCloseId);
        int shadowRank = snapshot.RankOf(ShadowMagazineId);
        int silentRank = snapshot.RankOf(SilentBounceId);
        int bornRank = snapshot.RankOf(BornOfShadowId);

        bool hasOuroboros = ouroborosRank > 0;
        bool hasDesperate = desperateRank > 0;
        bool hasShadow = shadowRank > 0;
        bool hasSilent = silentRank > 0;
        bool hasBorn = bornRank > 0;
        bool hasArtificialMoon = baseRank >= 5;
        bool hasHiddenNight = string.Equals(snapshot.SelectedRevivalAffixId, HiddenNightId, StringComparison.Ordinal);
        int deflectionStacks = Math.Clamp(snapshot.DeflectionStacks, 0, 99);
        int fortitudeStacks = Math.Clamp(snapshot.FortitudeStacks, 0, 20);
        bool hasDeflection = deflectionStacks > 0;
        // 偏斜 / 强硬减伤封顶 90%（与通用角色状态口径一致，2026-12-31 用户确认）。
        double deflectionReduction = Math.Min(
            deflectionStacks * GameConstants.DeflectionDamageReductionPerStackPercent,
            GameConstants.DeflectionFortitudeReductionCapPercent);
        double fortitudeReduction = Math.Min(
            fortitudeStacks * GameConstants.FortitudeDamageReductionPerStackPercent,
            GameConstants.DeflectionFortitudeReductionCapPercent);

        return new LethalFlashValues(
            IsActive: true,
            BaseTraitRank: baseRank,
            MagazineCapacity: MagazineCapacity,
            BaseAmmoDamagePercent: BaseAmmoDamage[baseRank - 1],
            HasArtificialMoon: hasArtificialMoon,
            BaseProjectileCountBonus: BaseProjectileCountBonus,
            ScatteringExtraProjectileCount: hasArtificialMoon ? ScatteringProjectileCountBonus : 0,
            ScatteringExtraDamagePercent: hasArtificialMoon ? ScatteringExtraDamagePercent : 0,
            HasOuroboros: hasOuroboros,
            OuroborosRank: Math.Max(0, ouroborosRank),
            OuroborosDamagePenaltyPercent: hasOuroboros ? OuroborosPenalty[Math.Clamp(ouroborosRank, 1, 5) - 1] : 0,
            OuroborosReturnDistancePercent: hasOuroboros ? OuroborosReturnDistancePercent : 0,
            HasDesperateClose: hasDesperate,
            DesperateCloseRank: Math.Max(0, desperateRank),
            DesperateCloseRangePenaltyPercent: hasDesperate ? DesperateCloseRangePenaltyPercent : 0,
            DesperateCloseDamagePercent: hasDesperate ? DesperateCloseDamage[Math.Clamp(desperateRank, 1, 5) - 1] : 0,
            HasShadowMagazine: hasShadow,
            ShadowMagazineRank: Math.Max(0, shadowRank),
            ShadowMagazineReloadSpeedPerProjectileSpeedPercent: hasShadow
                ? ShadowMagazineReloadPerProjectileSpeed[Math.Clamp(shadowRank, 1, 5) - 1] : 0,
            ShadowMagazineReloadCountPer70: hasShadow ? 1 : 0,
            ShadowMagazineAmmoDamagePercent: hasShadow ? ShadowMagazineAmmoDamage[Math.Clamp(shadowRank, 1, 5) - 1] : 0,
            HasSilentBounce: hasSilent,
            SilentBounceRank: Math.Max(0, silentRank),
            SilentBounceDamagePercent: hasSilent ? SilentBounceDamage[Math.Clamp(silentRank, 1, 5) - 1] : 0,
            SilentBounceExtraBounceCount: hasSilent ? 1 : 0,
            HasBornOfShadow: hasBorn,
            BornOfShadowRank: Math.Max(0, bornRank),
            BornOfShadowDeflectionDamagePercent: hasBorn
                ? BornOfShadowDeflectionDamage[Math.Clamp(bornRank, 1, 5) - 1] : 0,
            BornOfShadowNoDeflectionDamageReductionPercent: hasBorn
                ? BornOfShadowNoDeflectionReduction[Math.Clamp(bornRank, 1, 5) - 1] : 0,
            HasHiddenNight: hasHiddenNight,
            HiddenNightProjectileDamagePercent: hasHiddenNight ? 20 : 0,
            DeflectionStacks: deflectionStacks,
            FortitudeStacks: fortitudeStacks,
            HasDeflection: hasDeflection,
            DeflectionDamageReductionPercent: deflectionReduction,
            FortitudeDamageReductionPercent: fortitudeReduction,
            DeflectionMaxStacks: GameConstants.DeflectionBaseMaxStacks + (hasHiddenNight ? 2 : 0));
    }

    /// <summary>枪2 的投射物数量与防御贡献（供 HeroTraitEffects 合并到通用行）。</summary>
    public static Dictionary<CalcAffixStatRow, List<StatAffixContribution>> BuildContributions(HeroTraitSnapshot? snapshot)
    {
        var map = new Dictionary<CalcAffixStatRow, List<StatAffixContribution>>();
        LethalFlashValues values = Evaluate(snapshot);
        if (!values.IsActive || snapshot is null)
        {
            return map;
        }

        string itemTitle = $"英雄特性 · {snapshot.HeroName} · {snapshot.TraitName}";

        var projectileCount = new List<StatAffixContribution>
        {
            new("角色", itemTitle, "至暗掠影", "基础", $"Lv.{values.BaseTraitRank}", "至暗掠影",
                $"基础特性 +{values.BaseProjectileCountBonus} 投射物数量",
                StatAffixContributionKind.Flat, values.BaseProjectileCountBonus, 1, "枪2基础投射物"),
        };
        if (values.ScatteringExtraProjectileCount > 0)
        {
            projectileCount.Add(new("角色", itemTitle, "至暗掠影", "基础", $"Lv.{values.BaseTraitRank}", "人造月亮 · 散射",
                $"核心技能被 1 级散射辅助：+{values.ScatteringExtraProjectileCount} 投射物数量、额外 +{Num(values.ScatteringExtraDamagePercent)}% 伤害",
                StatAffixContributionKind.Flat, values.ScatteringExtraProjectileCount, 1, "人造月亮散射"));
        }

        map[CalcAffixStatRow.ProjectileCount] = projectileCount;

        if (values.HasBornOfShadow && !values.HasDeflection && values.BornOfShadowNoDeflectionDamageReductionPercent > 0)
        {
            map[CalcAffixStatRow.DamageReduction] = new List<StatAffixContribution>
            {
                new("角色", itemTitle, "至暗掠影", "75 级", $"Lv.{values.BornOfShadowRank}", "向影而生",
                    $"没有偏斜时，额外 -{Num(values.BornOfShadowNoDeflectionDamageReductionPercent)}% 受到的伤害",
                    StatAffixContributionKind.Reduction, values.BornOfShadowNoDeflectionDamageReductionPercent, 1, "向影而生减伤"),
            };
        }

        return map;
    }

    public static bool IsProjectileSkill(Skill? skill)
        => skill is not null && skill.HasTag("投射物");

    public static bool IsRangedAttackHorizontalProjectile(Skill? skill)
        => skill is not null
            && skill.HasTag("攻击")
            && skill.HasTag("远程")
            && skill.HasTag("直射")
            && skill.HasTag("投射物");

    private static string Num(double value)
        => Math.Abs(value) < 1e-9 ? "0" : value.ToString("0.##", CultureInfo.InvariantCulture);
}
