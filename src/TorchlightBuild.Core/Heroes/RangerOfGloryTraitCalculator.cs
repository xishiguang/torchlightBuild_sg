using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Heroes;

/// <summary>
/// 圣枪·卡里诺「荣光游侠」（枪1）在当前快照下的全部派生规则数值（只读；不依赖界面）。
/// 规则依据 tlidb 当前特性文本与 Magic_Shot / Special_Ammo 帮助页：
/// 投射物技能消耗弹药、+6 初始弹匣容量、基础装填 0.6 秒；45 级弹药专家开启特殊弹药与魔术射击；
/// 60 级倾泻 / 裂风扳机二选一；75 级永不停歇 / 有备无患二选一。
/// </summary>
public sealed record RangerOfGloryValues(
    bool IsActive,
    int BaseTraitRank,
    double MagazineCapacity,
    double BaseAmmoDamagePercent,
    bool HasArtificialMoon,
    bool HasAmmoExpert,
    int AmmoExpertRank,
    double AmmoExpertDamagePercent,
    int SpecialAmmoSlots,
    bool HasCleave,
    int CleaveRank,
    double CleaveDamagePercent,
    bool HasRapidTrigger,
    int RapidTriggerRank,
    double RapidTriggerSpeedPercent,
    bool HasEternal,
    int EternalRank,
    double EternalExtensionSeconds,
    bool HasPreparedness,
    int PreparednessRank,
    double PreparednessDamagePercent,
    bool HasRoyalArsenal,
    double RoyalArsenalProjectileSpeedPercent,
    double RoyalArsenalProjectileDamagePercent)
{
    public static RangerOfGloryValues Inactive { get; } = new(
        false, 1, 6, 0, false,
        false, 0, 0, 0,
        false, 0, 0,
        false, 0, 0,
        false, 0, 0,
        false, 0, 0,
        false, 0, 0);
}

/// <summary>
/// 枪1「荣光游侠」特性规则量化为数值：只处理英雄特性自身、专属追忆复苏与技能栏辅助计数；
/// 具体伤害倍率、装填 / 魔术射击覆盖率与特殊弹药消耗由 <see cref="RangerOfGloryCalculator"/> 结合所选技能与本体 DPS 计算。
/// </summary>
public static class RangerOfGloryTraitCalculator
{
    public const string BaseTraitId = "600001";
    public const string AmmoExpertId = "600011";
    public const string CleaveId = "600021";
    public const string RapidTriggerId = "600022";
    public const string EternalId = "600031";
    public const string PreparednessId = "600032";

    /// <summary>狂人 / 圣枪专属追忆复苏词缀：皇家军火库。</summary>
    public const string RoyalArsenalId = "500202800";

    /// <summary>枪1 基础弹匣容量：用户确认当前特性 +6 初始弹匣容量即全部容量，基础为 0。</summary>
    public const double MagazineCapacity = 6.0;

    /// <summary>基础装填时间（秒）。</summary>
    public const double ReloadBaseSeconds = 0.6;

    /// <summary>非魔术射击期间，每次使用 / 触发投射物技能消耗 1 枚弹药。</summary>
    public const double NormalAmmoPerShot = 1.0;

    /// <summary>魔术射击期间，每次使用 / 触发投射物技能消耗 3 枚弹药。</summary>
    public const double MagicShotAmmoPerShot = 3.0;

    /// <summary>45 级弹药专家：消耗特殊弹药时获得魔术射击的触发几率。</summary>
    public const double MagicShotTriggerChance = 0.5;

    /// <summary>45 级弹药专家：获得魔术射击的间隔（秒）。</summary>
    public const double MagicShotIntervalSeconds = 8.0;

    /// <summary>45 级弹药专家：魔术射击基础持续时间（秒）。</summary>
    public const double MagicShotBaseDurationSeconds = 4.0;

    /// <summary>基础特性 Lv.5 人造月亮：+20% 几率装填特殊弹药、+20% 魔术射击持续时间。</summary>
    public const double ArtificialMoonSpecialAmmoChancePercent = 20.0;
    public const double ArtificialMoonMagicShotDurationPercent = 20.0;

    /// <summary>追忆复苏「皇家军火库」每激活一个华贵辅助 / 崇高辅助的数值与上限。</summary>
    public const double RoyalArsenalProjectileSpeedPerMagnificent = 50.0;
    public const double RoyalArsenalProjectileSpeedCap = 150.0;
    public const double RoyalArsenalProjectileDamagePerNoble = 10.0;
    public const double RoyalArsenalProjectileDamageCap = 30.0;

    private static readonly double[] BaseAmmoDamage = { 35, 42, 49, 56, 63 };
    private static readonly double[] AmmoExpertDamage = { 15, 23, 31, 39, 47 };
    private static readonly double[] CleaveDamagePerSpecial = { 5, 8, 11, 14, 17 };
    private static readonly double[] RapidTriggerSpeedPercent = { 15, 19, 23, 27, 31 };
    private static readonly double[] EternalExtensionSeconds = { 0.04, 0.05, 0.06, 0.08, 0.10 };
    private static readonly double[] PreparednessDamage = { 15, 20, 25, 30, 35 };

    /// <summary>按快照计算枪1的规则值；非枪1英雄返回 <see cref="RangerOfGloryValues.Inactive"/>。</summary>
    public static RangerOfGloryValues Evaluate(HeroTraitSnapshot? snapshot)
    {
        if (snapshot is null || !snapshot.IsRangerOfGlory || snapshot.BaseTraitRank <= 0)
        {
            return RangerOfGloryValues.Inactive;
        }

        int baseRank = Math.Clamp(snapshot.BaseTraitRank, 1, 5);
        int ammoExpertRank = snapshot.RankOf(AmmoExpertId);
        int cleaveRank = snapshot.RankOf(CleaveId);
        int rapidTriggerRank = snapshot.RankOf(RapidTriggerId);
        int eternalRank = snapshot.RankOf(EternalId);
        int preparednessRank = snapshot.RankOf(PreparednessId);

        bool hasAmmoExpert = ammoExpertRank > 0;
        bool hasCleave = cleaveRank > 0;
        bool hasRapidTrigger = rapidTriggerRank > 0;
        bool hasEternal = eternalRank > 0;
        bool hasPreparedness = preparednessRank > 0;
        bool hasRoyalArsenal = string.Equals(snapshot.SelectedRevivalAffixId, RoyalArsenalId, StringComparison.Ordinal);

        int specialAmmoSlots = (hasAmmoExpert ? 2 : 0) + (hasPreparedness ? 1 : 0);
        double royalSpeed = hasRoyalArsenal
            ? Math.Min(RoyalArsenalProjectileSpeedCap, snapshot.MagnificentSupportCount * RoyalArsenalProjectileSpeedPerMagnificent)
            : 0;
        double royalDamage = hasRoyalArsenal
            ? Math.Min(RoyalArsenalProjectileDamageCap, snapshot.NobleSupportCount * RoyalArsenalProjectileDamagePerNoble)
            : 0;

        return new RangerOfGloryValues(
            IsActive: true,
            BaseTraitRank: baseRank,
            MagazineCapacity: MagazineCapacity,
            BaseAmmoDamagePercent: BaseAmmoDamage[baseRank - 1],
            HasArtificialMoon: baseRank >= 5,
            HasAmmoExpert: hasAmmoExpert,
            AmmoExpertRank: Math.Max(0, ammoExpertRank),
            AmmoExpertDamagePercent: hasAmmoExpert ? AmmoExpertDamage[Math.Clamp(ammoExpertRank, 1, 5) - 1] : 0,
            SpecialAmmoSlots: specialAmmoSlots,
            HasCleave: hasCleave,
            CleaveRank: Math.Max(0, cleaveRank),
            CleaveDamagePercent: hasCleave ? CleaveDamagePerSpecial[Math.Clamp(cleaveRank, 1, 5) - 1] : 0,
            HasRapidTrigger: hasRapidTrigger,
            RapidTriggerRank: Math.Max(0, rapidTriggerRank),
            RapidTriggerSpeedPercent: hasRapidTrigger ? RapidTriggerSpeedPercent[Math.Clamp(rapidTriggerRank, 1, 5) - 1] : 0,
            HasEternal: hasEternal,
            EternalRank: Math.Max(0, eternalRank),
            EternalExtensionSeconds: hasEternal ? EternalExtensionSeconds[Math.Clamp(eternalRank, 1, 5) - 1] : 0,
            HasPreparedness: hasPreparedness,
            PreparednessRank: Math.Max(0, preparednessRank),
            PreparednessDamagePercent: hasPreparedness ? PreparednessDamage[Math.Clamp(preparednessRank, 1, 5) - 1] : 0,
            HasRoyalArsenal: hasRoyalArsenal,
            RoyalArsenalProjectileSpeedPercent: royalSpeed,
            RoyalArsenalProjectileDamagePercent: royalDamage);
    }

    /// <summary>该技能是否属于枪1弹药机制可触发的投射物技能。</summary>
    public static bool IsProjectileSkill(Skill? skill)
        => skill is not null && skill.HasTag("投射物");
}
