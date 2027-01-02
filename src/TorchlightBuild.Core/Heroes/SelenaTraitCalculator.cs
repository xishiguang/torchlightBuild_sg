using System.Globalization;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;

namespace TorchlightBuild.Core.Heroes;

/// <summary>
/// 汐语·赛琳娜「与海潮同歌」海潮效果与「与深海共舞」赤潮 / 地面技能承伤快照（纯值）。
/// </summary>
public sealed record SelenaTideResult(
    bool IsActive,
    double TideEffectFactor,
    double PlayerExtraDamagePercent,
    double EnemyTakenPercent,
    double GroundSkillDamageExtraPercent,
    string Detail)
{
    public static SelenaTideResult Inactive { get; } = new(false, 1, 0, 0, 0, string.Empty);
}

/// <summary>赛琳娜两系特性注入属性行的合成贡献与机制说明快照。</summary>
public sealed record SelenaTraitEffects(
    string HeroId,
    bool IsTideSong,
    bool IsDeepDance,
    bool IsHighSong,
    double GroundChargeStackCapBonus,
    IReadOnlyList<StatAffixContribution> GroundChargeRecoveryContributions,
    IReadOnlyList<StatAffixContribution> ManaSealCompensationContributions,
    IReadOnlyList<StatAffixContribution> AttackAndCastSpeedContributions,
    IReadOnlyList<StatAffixContribution> MoveSpeedContributions,
    IReadOnlyList<StatAffixContribution> SummaryContributions);

/// <summary>
/// 汐语·赛琳娜（与海潮同歌 <c>Sing_with_the_Tide</c> / 与深海共舞 <c>Dance_of_the_Deep</c>）规则量化：
/// <para>
/// 口径（2027-01-01）：
/// ①与海潮同歌：配置项「高歌状态」决定吟游 / 高歌（默认高歌）；海潮效果倍率 =
/// 1 + 高歌 +80% + 1700011 min(上限, 技能范围净增益%) + 1700021 引导层数上限/下限层数 × 16%~24%（最多 5 次）
/// + 高歌且 1700031 2 秒 × 35%~75% + 吟游且 1700032 +60%~100%。
/// 接触海潮获得海潮效果：玩家额外 +15% 伤害 × 海潮效果倍率；1700022 按满 15 层 × 1%~2.2% 伤害 × 海潮效果倍率；
/// 海潮上的敌人额外（基础 Lv2~5 +5%~20% + 1700012 +10%~22%）× 海潮效果倍率受到伤害。
/// 高歌状态下 -20% 攻击和施法速度、-20% 移动速度。
/// ②与深海共舞：基础 Lv1~5 地面技能伤害 -20%~+1%（仅地面技能）；Lv5 人造月亮每层蓄能加成 32% 由通用特性文本解析读取；
/// 1710011 赤潮敌人额外 +35%~75% 受到伤害、1710031 被诅咒敌人额外 +10%~30% 伤害（按核心地面技能常驻叠加）；
/// 1710012 +50%~150% 地面蓄能回复速度、法术迸发上限增量转地面蓄能层数上限（最多 +2/+3）；
/// 1710021 +1 地面蓄能层数上限与 Lv2~5 +5%~20% 魔力封印补偿；1710022 每封印 3% 生命额外 +1%~1.8% 伤害；
/// 赤影 / 舞步 / 收割 / 不够明确的机制行登记为说明（0 值）。
/// </para>
/// </summary>
public static class SelenaTraitCalculator
{
    public const string TideSongHeroId = "Sing_with_the_Tide";
    public const string DeepDanceHeroId = "Dance_of_the_Deep";

    // 与海潮同歌（1700001 ~ 1700032）
    public const string TideBaseId = "1700001";
    public const string LyricId = "1700011";            // 海面下的抒情曲（45）
    public const string AriaId = "1700012";             // 水波上的咏叹调（45）
    public const string NocturneId = "1700021";         // 海沫的夜曲（60）
    public const string PastoralId = "1700022";         // 海潮的牧歌（60）
    public const string ShipSongId = "1700031";         // 沉没一切的船歌（75）
    public const string FarTideId = "1700032";          // 流向远方的汐语（75）
    public const string EternalTideRevivalId = "500204000"; // 海潮永不息

    public const double TidePlayerExtraPercent = 15.0;
    public const double HighSongSpeedPenaltyPercent = -20.0;
    public const double HighSongMoveSpeedPenaltyPercent = -20.0;
    public const int NocturneMaxStacks = 5;
    public const int ShipSongMaxStacks = 2;
    public const int PastoralMaxStacks = 15;

    private static readonly double[] TideEnemyTakenBase = { 0, 5, 10, 15, 20 };
    private static readonly double[] LyricRangeCap = { 90, 100, 110, 120, 130 };
    private static readonly double[] AriaEnemyExtra = { 10, 13, 16, 19, 22 };
    private static readonly double[] NocturnePerGuide = { 16, 18, 20, 22, 24 };
    private static readonly double[] PastoralPerMeter = { 1, 1.3, 1.6, 1.9, 2.2 };
    private static readonly double[] ShipSongPerSecond = { 35, 45, 55, 65, 75 };
    private static readonly double[] FarTideExtra = { 60, 70, 80, 90, 100 };

    // 与深海共舞（1710001 ~ 1710041）
    public const string DanceBaseId = "1710001";
    public const string RedSpiralId = "1710011";        // 碎梦的螺旋（45）
    public const string DyedSkirtId = "1710012";        // 层染的裙裾（60）
    public const string LonelyDanceId = "1710013";      // 孤独的群舞（75）
    public const string SilentBoneId = "1710021";       // 绝音断骨（45）
    public const string CrimsonEdgeId = "1710022";      // 绯浸裙锋（60）
    public const string CursedParadiseId = "1710031";   // 我所诅咒的乐园（45）
    public const string StruggledCycleId = "1710032";   // 我所抗争的轮回（60）
    public const string EndlessDanceId = "1710041";     // 深红的无尽之舞（45）
    public const string RedShoeRevivalId = "500204700"; // 残忍红舞鞋

    public const double ArtificialMoonPerStackPercent = 32.0;
    public const double SealedLifeDamageStepPercent = 3.0;
    public const int SilentBoneGroundChargeCapBonus = 1;

    private static readonly double[] DanceGroundDamage = { -20, -15, -10, -5, 1 };
    private static readonly double[] RedSpiralTaken = { 35, 45, 55, 65, 75 };
    private static readonly double[] DyedSkirtRecovery = { 50, 75, 100, 125, 150 };
    private static readonly double[] DyedSkirtBurstCapBonus = { 2, 2, 3, 3, 3 };
    private static readonly double[] SilentBoneManaSeal = { 0, 5, 10, 15, 20 };
    private static readonly double[] CrimsonEdgePerSealedLife = { 1, 1.2, 1.4, 1.6, 1.8 };
    private static readonly double[] CursedParadiseTaken = { 10, 15, 20, 25, 30 };

    public static bool IsTideSong(HeroTraitSnapshot? snapshot)
        => snapshot is not null && string.Equals(snapshot.HeroId, TideSongHeroId, StringComparison.Ordinal);

    public static bool IsDeepDance(HeroTraitSnapshot? snapshot)
        => snapshot is not null && string.Equals(snapshot.HeroId, DeepDanceHeroId, StringComparison.Ordinal);

    /// <summary>1710012 法术迸发上限增量转地面蓄能层数上限（最多 +2/+3）。</summary>
    public static double DyedSkirtBurstCapBonusAt(int rank, double spellBurstCapStacks)
        => rank <= 0 ? 0 : Math.Min(ValueAt(DyedSkirtBurstCapBonus, rank), Math.Max(0, spellBurstCapStacks));

    /// <summary>1710022 每封印 3% 生命提供的额外伤害百分点。</summary>
    public static double CrimsonEdgeExtraDamageAt(int rank, double sealedLifePercent)
        => rank <= 0 ? 0 : Math.Floor(Math.Max(0, sealedLifePercent) / SealedLifeDamageStepPercent)
            * ValueAt(CrimsonEdgePerSealedLife, rank);

    /// <summary>构建注入属性行的贡献与机制说明；非赛琳娜两系或未选基础特性返回 <c>null</c>。</summary>
    public static SelenaTraitEffects? BuildEffects(HeroTraitSnapshot? snapshot)
    {
        if (snapshot is null || snapshot.BaseTraitRank <= 0) return null;
        bool tide = IsTideSong(snapshot);
        bool dance = IsDeepDance(snapshot);
        if (!tide && !dance) return null;

        int baseRank = Math.Clamp(snapshot.BaseTraitRank, 1, 5);
        string itemTitle = $"英雄特性 · {snapshot.HeroName} · {snapshot.TraitName}";
        string badge = snapshot.TraitName;
        bool highSong = tide && snapshot.IsHighSongStance;
        bool highSongRevival = tide && string.Equals(snapshot.SelectedRevivalAffixId, EternalTideRevivalId, StringComparison.Ordinal);
        var groundChargeRecovery = new List<StatAffixContribution>();
        var manaSealCompensation = new List<StatAffixContribution>();
        var speed = new List<StatAffixContribution>();
        var moveSpeed = new List<StatAffixContribution>();
        var summary = new List<StatAffixContribution>();
        double groundChargeCapBonus = 0;

        void Note(string slot, string tier, string name, string text, string label)
            => summary.Add(new StatAffixContribution("角色", itemTitle, badge, slot, tier, name, text,
                StatAffixContributionKind.Extra, 0, 1, label));

        void AddRow(List<StatAffixContribution> target, string slot, string tier, string name, string text,
            StatAffixContributionKind kind, double value, string label)
            => target.Add(new StatAffixContribution("角色", itemTitle, badge, slot, tier, name, text, kind, value, 1, label));

        if (tide)
        {
            Note("基础", $"Lv.{baseRank}", "与海潮同歌",
                $"{(snapshot.IsHighSongStance ? "高歌" : "吟游")}状态；海潮持续 6 秒；接触海潮获得海潮效果（无视体积碰撞，额外 +{Format(TidePlayerExtraPercent)}% 伤害，持续 4 秒）"
                + (baseRank >= 2 ? $"；海潮上的敌人额外 +{Format(ValueAt(TideEnemyTakenBase, baseRank))}% 受到的伤害" : string.Empty)
                + "；吟游 / 高歌切换、泡沫与吟游之歌机制仅说明",
                "机制说明");
            if (baseRank >= 5)
            {
                Note("基础 · 人造月亮", $"Lv.{baseRank}", "人造月亮",
                    "在海潮上时，+10% 技能范围、+15% 技能效果持续时间（条件性增益，未折算为常驻行）",
                    "人造月亮");
            }

            if (highSong || highSongRevival)
            {
                string speedText = "高歌状态下，额外 -20% 攻击和施法速度、额外 -20% 移动速度、额外 +80% 海潮效果";
                AddRow(speed, "基础", $"Lv.{baseRank}", "高歌状态", speedText,
                    StatAffixContributionKind.Extra, HighSongSpeedPenaltyPercent, "高歌状态");
                if (!highSongRevival)
                {
                    AddRow(moveSpeed, "基础", $"Lv.{baseRank}", "高歌状态", speedText,
                        StatAffixContributionKind.Extra, HighSongMoveSpeedPenaltyPercent, "高歌状态");
                }
            }

            int lyricRank = snapshot.RankOf(LyricId);
            if (lyricRank > 0)
            {
                Note("45 级", $"Lv.{lyricRank}", "海面下的抒情曲",
                    $"海潮范围不再受技能范围影响；对技能范围增加或减少的 100% 作用于海潮效果，最多 +{Format(ValueAt(LyricRangeCap, lyricRank))}%",
                    "海面下的抒情曲");
            }

            int ariaRank = snapshot.RankOf(AriaId);
            if (ariaRank > 0)
            {
                Note("45 级", $"Lv.{ariaRank}", "水波上的咏叹调",
                    $"海潮提供额外效果：对海潮上的敌人额外 +{Format(ValueAt(AriaEnemyExtra, ariaRank))}% 伤害；吟游状态路径留痕仅说明",
                    "水波上的咏叹调");
            }

            int nocturneRank = snapshot.RankOf(NocturneId);
            if (nocturneRank > 0)
            {
                Note("60 级", $"Lv.{nocturneRank}", "海沫的夜曲",
                    $"每有 +1 引导层数上限或下限，额外 +{Format(ValueAt(NocturnePerGuide, nocturneRank))}% 海潮效果，最多叠加 {NocturneMaxStacks} 次；引导层数下限对吟游之歌生效两次、泡沫飞行速度仅说明",
                    "海沫的夜曲");
            }

            int pastoralRank = snapshot.RankOf(PastoralId);
            if (pastoralRank > 0)
            {
                Note("60 级", $"Lv.{pastoralRank}", "海潮的牧歌",
                    $"每在海潮上移动 1 米，在海潮上时额外 +{Format(ValueAt(PastoralPerMeter, pastoralRank))}% 伤害，最多叠加 {PastoralMaxStacks} 层持续至失去所有海潮（按满层折算）；失去所有海潮自动切换吟游仅说明",
                    "海潮的牧歌");
            }

            int shipRank = snapshot.RankOf(ShipSongId);
            if (shipRank > 0)
            {
                Note("75 级", $"Lv.{shipRank}", "沉没一切的船歌",
                    $"每在高歌状态持续 1 秒，+{Format(ValueAt(ShipSongPerSecond, shipRank))}% 海潮范围与海潮效果，最多叠加 {ShipSongMaxStacks} 次（按持续 ≥2 秒满层折算，仅高歌生效）",
                    "沉没一切的船歌");
            }

            int farRank = snapshot.RankOf(FarTideId);
            if (farRank > 0)
            {
                Note("75 级", $"Lv.{farRank}", "流向远方的汐语",
                    $"吟游状态下，海潮持续时间 {(farRank >= 5 ? "-40%" : "-50%")}，额外 +{Format(ValueAt(FarTideExtra, farRank))}% 海潮效果（仅吟游生效）",
                    "流向远方的汐语");
            }

            if (string.Equals(snapshot.SelectedRevivalAffixId, EternalTideRevivalId, StringComparison.Ordinal))
            {
                Note("追忆复苏", "复苏词缀", "海潮永不息",
                    "吟游状态下视为处于高歌状态；高歌状态下不再额外减少移动速度（已按高歌口径折算，高歌移速惩罚取消）",
                    "追忆复苏");
            }

            return new SelenaTraitEffects(snapshot.HeroId, true, false, highSong, 0,
                groundChargeRecovery, manaSealCompensation, speed, moveSpeed, summary);
        }

        // 与深海共舞
        Note("基础", $"Lv.{baseRank}", "与深海共舞",
            $"额外 {Signed(ValueAt(DanceGroundDamage, baseRank))}% 地面技能伤害；核心地面技能总以玩家为中心释放且跟随移动；非核心地面技能无法造成伤害",
            "机制说明");
        if (baseRank >= 5)
        {
            Note("基础 · 人造月亮", $"Lv.{baseRank}", "人造月亮",
                $"地面技能每消耗 1 地面蓄能提供的伤害加成提高至 {Format(ArtificialMoonPerStackPercent)}%（已由通用技能自带词缀覆盖读取）",
                "人造月亮");
        }

        int spiralRank = snapshot.RankOf(RedSpiralId);
        if (spiralRank > 0)
        {
            Note("45 级", $"Lv.{spiralRank}", "碎梦的螺旋",
                $"核心地面技能持续时生成赤潮；被赤潮影响的敌人额外 +{Format(ValueAt(RedSpiralTaken, spiralRank))}% 受到的伤害（按赤潮常驻计入承伤）",
                "碎梦的螺旋");
        }

        int skirtRank = snapshot.RankOf(DyedSkirtId);
        if (skirtRank > 0)
        {
            AddRow(groundChargeRecovery, "60 级", $"Lv.{skirtRank}", "层染的裙裾",
                $"+{Format(ValueAt(DyedSkirtRecovery, skirtRank))}% 地面蓄能回复速度；法术迸发层数上限增减同样作用于地面蓄能层数上限（最多 +{Format(ValueAt(DyedSkirtBurstCapBonus, skirtRank))}）",
                StatAffixContributionKind.Percent, ValueAt(DyedSkirtRecovery, skirtRank), "层染的裙裾");
        }

        int lonelyRank = snapshot.RankOf(LonelyDanceId);
        if (lonelyRank > 0)
        {
            int caps = lonelyRank switch { 1 => 1, 2 => 1, 3 => 2, 4 => 2, _ => 3 };
            int penalty = lonelyRank <= 2 ? 60 : 50;
            Note("75 级", $"Lv.{lonelyRank}", "孤独的群舞",
                $"释放核心地面技能时每有 1 层法术迸发上限唤来赤影（上限 {caps} 个，间隔 1 秒），赤影释放的地面额外 -{penalty}% 伤害（独立赤影实体，仅说明）",
                "孤独的群舞");
        }

        int boneRank = snapshot.RankOf(SilentBoneId);
        if (boneRank > 0)
        {
            groundChargeCapBonus += SilentBoneGroundChargeCapBonus;
            double manaSeal = ValueAt(SilentBoneManaSeal, boneRank);
            if (manaSeal > 0)
            {
                AddRow(manaSealCompensation, "45 级", $"Lv.{boneRank}", "绝音断骨",
                    $"+{Format(manaSeal)}% 魔力封印补偿；+1 地面蓄能层数上限；核心地面技能被触媒：地面辅助",
                    StatAffixContributionKind.Percent, manaSeal, "绝音断骨");
            }
            else
            {
                Note("45 级", $"Lv.{boneRank}", "绝音断骨",
                    "+1 地面蓄能层数上限；核心地面技能被触媒：地面辅助（仅服务端核心技能无法被其他触媒辅助）",
                    "绝音断骨");
            }
        }

        int edgeRank = snapshot.RankOf(CrimsonEdgeId);
        if (edgeRank > 0)
        {
            Note("60 级", $"Lv.{edgeRank}", "绯浸裙锋",
                $"触媒：地面改为封印生命；每封印 {Format(SealedLifeDamageStepPercent)}% 生命，额外 +{Format(ValueAt(CrimsonEdgePerSealedLife, edgeRank))}% 伤害（按配置项「已封印生命」折算）",
                "绯浸裙锋");
        }

        int paradiseRank = snapshot.RankOf(CursedParadiseId);
        if (paradiseRank > 0)
        {
            Note("45 级", $"Lv.{paradiseRank}", "我所诅咒的乐园",
                $"核心地面技能范围内敌人同时受到 1 级不祥诅咒；对被诅咒敌人的伤害额外 +{Format(ValueAt(CursedParadiseTaken, paradiseRank))}%（按常驻计入承伤）",
                "我所诅咒的乐园");
        }

        int cycleRank = snapshot.RankOf(StruggledCycleId);
        if (cycleRank > 0)
        {
            Note("60 级", $"Lv.{cycleRank}", "我所抗争的轮回",
                $"暴击值增减的 25% 同样作用于地面技能持续时间；释放核心地面技能时若上一次地面技能尚未结束，收割等同于剩余持续时间 {Format(cycleRank * 1 + 5)}% 的持续伤害（持续时间折算与收割仅说明）",
                "我所抗争的轮回");
        }

        int endlessRank = snapshot.RankOf(EndlessDanceId);
        if (endlessRank > 0)
        {
            Note("45 级", $"Lv.{endlessRank}", "深红的无尽之舞",
                $"释放核心地面技能时随机进入一种舞步状态，间隔 {Format(endlessRank <= 2 ? 5 : endlessRank <= 4 ? 4.5 : 4)} 秒、持续 {Format(4 + endlessRank)} 秒（舞步种类无对应数值定义，仅说明）",
                "深红的无尽之舞");
        }

        if (string.Equals(snapshot.SelectedRevivalAffixId, RedShoeRevivalId, StringComparison.Ordinal))
        {
            Note("追忆复苏", "复苏词缀", "残忍红舞鞋",
                "核心地面技能持续期间每秒受到移动速度加成 8%（上限 15%）最大生命和护盾真实伤害；范围内敌人额外提高受到的伤害 = 移动速度加成 38%（上限 75%）（按配置项「移动速度」行折算）",
                "追忆复苏");
        }

        return new SelenaTraitEffects(snapshot.HeroId, false, true, false, groundChargeCapBonus,
            groundChargeRecovery, manaSealCompensation, speed, moveSpeed, summary);
    }

    /// <summary>
    /// 结算海潮效果倍率、玩家 / 敌人承伤加成与地面技能伤害修正；非赛琳娜两系或未选基础特性返回 <see cref="SelenaTideResult.Inactive"/>。
    /// </summary>
    public static SelenaTideResult ResolveTide(
        HeroTraitSnapshot? snapshot,
        double skillRangeNetPercent,
        double guideLayerUpperTotal,
        double sealedLifePercent,
        double spellBurstCapStacks)
    {
        if (snapshot is null || snapshot.BaseTraitRank <= 0) return SelenaTideResult.Inactive;
        int baseRank = Math.Clamp(snapshot.BaseTraitRank, 1, 5);

        if (IsTideSong(snapshot))
        {
            bool highSong = snapshot.IsHighSongStance;
            bool revivalHighSong = highSong || string.Equals(snapshot.SelectedRevivalAffixId, EternalTideRevivalId, StringComparison.Ordinal);
            double factor = 1.0;
            if (revivalHighSong) factor += 0.80;
            int lyricRank = snapshot.RankOf(LyricId);
            if (lyricRank > 0) factor += Math.Min(ValueAt(LyricRangeCap, lyricRank), Math.Max(0, skillRangeNetPercent)) / 100.0;
            int nocturneRank = snapshot.RankOf(NocturneId);
            if (nocturneRank > 0)
            {
                factor += Math.Min(NocturneMaxStacks, Math.Max(0, guideLayerUpperTotal))
                    * ValueAt(NocturnePerGuide, nocturneRank) / 100.0;
            }
            if (highSong && snapshot.RankOf(ShipSongId) > 0)
                factor += ShipSongMaxStacks * ValueAt(ShipSongPerSecond, snapshot.RankOf(ShipSongId)) / 100.0;
            if (!highSong && snapshot.RankOf(FarTideId) > 0)
                factor += ValueAt(FarTideExtra, snapshot.RankOf(FarTideId)) / 100.0;

            double playerExtra = TidePlayerExtraPercent * factor;
            int pastoralRank = snapshot.RankOf(PastoralId);
            if (pastoralRank > 0) playerExtra += PastoralMaxStacks * ValueAt(PastoralPerMeter, pastoralRank) * factor;

            double enemyTaken = ValueAt(TideEnemyTakenBase, baseRank);
            int ariaRank = snapshot.RankOf(AriaId);
            if (ariaRank > 0) enemyTaken += ValueAt(AriaEnemyExtra, ariaRank);
            enemyTaken *= factor;

            string detail = $"海潮效果 ×{Format(factor)}：玩家额外 +{Format(playerExtra)}% 伤害，海潮上敌人额外 +{Format(enemyTaken)}% 受到伤害"
                + (revivalHighSong ? "（追忆复苏「海潮永不息」视为高歌并取消高歌移速惩罚）" : string.Empty);
            return new SelenaTideResult(true, factor, playerExtra, enemyTaken, 0, detail);
        }

        if (IsDeepDance(snapshot))
        {
            double enemyTaken = 0;
            int spiralRank = snapshot.RankOf(RedSpiralId);
            if (spiralRank > 0) enemyTaken += ValueAt(RedSpiralTaken, spiralRank);
            int paradiseRank = snapshot.RankOf(CursedParadiseId);
            if (paradiseRank > 0) enemyTaken += ValueAt(CursedParadiseTaken, paradiseRank);
            double groundDamage = ValueAt(DanceGroundDamage, baseRank);
            int edgeRank = snapshot.RankOf(CrimsonEdgeId);
            if (edgeRank > 0) groundDamage += CrimsonEdgeExtraDamageAt(edgeRank, sealedLifePercent);
            string detail = $"与深海共舞：地面技能伤害 {Signed(groundDamage)}%，赤潮 / 不祥诅咒敌人额外 +{Format(enemyTaken)}% 受到伤害";
            return new SelenaTideResult(true, 1.0, 0, enemyTaken, groundDamage, detail);
        }

        return SelenaTideResult.Inactive;
    }

    private static double ValueAt(double[] table, int rank)
        => table[Math.Clamp(rank, 1, table.Length) - 1];

    private static string Format(double value)
        => value.ToString(value % 1 == 0 ? "0" : "0.##", CultureInfo.InvariantCulture);

    private static string Signed(double value)
        => value >= 0 ? "+" + Format(value) : "-" + Format(Math.Abs(value));
}
