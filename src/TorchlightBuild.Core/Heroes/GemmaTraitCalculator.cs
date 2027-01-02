using System.Globalization;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Heroes;

/// <summary>冰焰特性提供的输出转化（源元素 → 目标元素，百分比）。</summary>
public sealed record GemmaConversion(int SourceElement, int TargetElement, double Percent, StatAffixContribution Contribution);

/// <summary>冰焰特性提供的「附加 N% A 伤害的 B 伤害」（如刺骨灼心：附加冰冷伤害 30%~54% 的火焰伤害）。</summary>
public sealed record GemmaAddedPercentDamage(int SourceElement, int TargetElement, double Percent, string Text);

/// <summary>
/// 冰焰·吉玛（欢愉之焰 / 冰结之心 / 冰火融合）特性跨计算器效果快照：
/// 元素额外伤害、敌人承伤、元素穿透、抗性固定 / 加成、冰结值 / 冰结效果修正、输出转化与附加百分比伤害、
/// 凝冰 / 冰火暴走 / 炼狱等派生数值。由 <see cref="GemmaTraitCalculator.BuildEffects"/> 按当前特性快照构建。
/// </summary>
public sealed record GemmaTraitEffects(
    string HeroId,
    IReadOnlyList<StatAffixContribution> GenericExtraContributions,
    IReadOnlyList<StatAffixContribution>[] PlayerElementExtra,
    IReadOnlyList<StatAffixContribution>[] SummonElementExtra,
    double EnemyGeneralTakenPercent,
    double[] EnemyElementTakenPercent,
    IReadOnlyList<StatAffixContribution> EnemyTakenContributions,
    double[] ElementPenetrationPercent,
    IReadOnlyList<StatAffixContribution>[] ElementPenetrationContributions,
    double? FrostbiteFireResistanceFixedPercent,
    double FrostbiteValueFlatBonus,
    double FrostbiteEffectPercentBonus,
    double? FrostbiteCapOverride,
    double FireResistancePercent,
    double ColdResistancePercent,
    IReadOnlyList<StatAffixContribution> SummonExtraDamageContributions,
    IReadOnlyList<StatAffixContribution> MoveSpeedContributions,
    IReadOnlyList<GemmaConversion> Conversions,
    IReadOnlyList<GemmaAddedPercentDamage> AddedPercentDamages,
    bool HasCondensedFrost,
    double CondensedFrostEffectPercent,
    double LifeManaRegenPerSecondPercent,
    double WitherChancePercent,
    double AddedWitherFlatMean,
    IReadOnlyList<StatAffixContribution> DotReductionContributions,
    IReadOnlyList<StatAffixContribution> ExtraDamageRowContributions,
    IReadOnlyList<StatAffixContribution> FrostbiteEffectContributions,
    IReadOnlyList<StatAffixContribution> WitherChanceContributions,
    double PurgatoryDurationSeconds,
    double PurgatoryTakenPercent,
    double IceFireBurstUptimePercent)
{
    /// <summary>按元素索引取玩家额外伤害乘区（Π(1 + 每条% ÷ 100)）。</summary>
    public double PlayerElementExtraFactor(int element)
    {
        double factor = 1.0;
        if (element < 0 || element >= PlayerElementExtra.Length) return factor;
        foreach (StatAffixContribution c in PlayerElementExtra[element])
        {
            factor *= Math.Max(0, 1 + c.TotalValue / 100.0);
        }
        return factor;
    }

    /// <summary>按元素索引取召唤物额外伤害乘区（Π(1 + 每条% ÷ 100)）。</summary>
    public double SummonElementExtraFactor(int element)
    {
        double factor = 1.0;
        if (element < 0 || element >= SummonElementExtra.Length) return factor;
        foreach (StatAffixContribution c in SummonElementExtra[element])
        {
            factor *= Math.Max(0, 1 + c.TotalValue / 100.0);
        }
        return factor;
    }
}

/// <summary>
/// 冰焰·吉玛三系特性（欢愉之焰 <c>Flame_of_Pleasure</c> / 冰结之心 <c>Frostbitten_Heart</c> / 冰火融合 <c>Ice-Fire_Fusion</c>）
/// 数值与规则引擎：纯 Core 实现，不依赖 UI。
/// <para>
/// 口径（与项目既有特性批次一致）：
/// ①条件类增益按常驻 / 满层折算：冰结之心「冰霜脉冲击中后 +X% 冰冷伤害（6 秒）」在脉冲间隔（4 秒 / 霜染舞步 2 秒）内常驻；
/// 霜染舞步「最近每被冰霜脉冲击中 1 次 +X% 受到冰冷伤害，最多 4 层」按满 4 层；冰火相拥「最近造成过火焰 / 冰冷伤害」按两者同时满足；
/// ②冰火暴走按持续时间 / 冷却（含冷却回复速度）折算期望覆盖率，伤害与穿透 / 移速按覆盖率加权；
/// ③炼狱按常驻（跟随玩家、自动释放）折算，狱火沉沦按炼狱满持续时间（基础 5 秒 + 绝望回声持续时间加成）叠满；
/// ④凝冰：冰结值超过 120 的部分每点 +0.35% 受到冰冷伤害（至多 +28%），受凝冰效果加成（上限与每点数值同乘）；
/// ⑤机制说明类行（脉冲范围 / 额外释放脉冲 / 炼狱充能 / 额外诅咒 / 防御向转化 / 周围敌人减伤等）仅作为明细说明，不产生数值。
/// </para>
/// </summary>
public static class GemmaTraitCalculator
{
    public const string FlameOfPleasureId = "Flame_of_Pleasure";
    public const string FrostbittenHeartId = "Frostbitten_Heart";
    public const string IceFireFusionId = "Ice-Fire_Fusion";

    // 追忆复苏（英雄特性限定：冰焰·吉玛）
    public const string SweetPainRevivalId = "500202700";       // 甜痛（欢愉之焰）
    public const string FirstSnowRevivalId = "500202600";       // 第一片畸雪飘落时（冰结之心）
    public const string ThreeMindsRevivalId = "500202500";      // 三窍的心相（冰火融合）

    // ---------- 欢愉之焰（Flame_of_Pleasure） ----------
    public const string FlameBaseId = "900001";
    public const string DespairEchoId = "900011";
    public const string EndlessTormentId = "900021";
    public const string InfernalDamnationId = "900022";
    public const string BanquetOfBlissId = "900031";
    public const string SubjectOfSkirtId = "900032";
    private static readonly double[] PurgatoryTakenPercent = { 45, 52, 60, 68, 76 };
    private static readonly double[] PurgatoryDurationBonus = { 1.0, 1.25, 1.5, 1.75, 2.0 };
    private static readonly double[] EndlessTormentThreshold = { 6, 7, 8, 9, 10 };
    private static readonly double[] EndlessTormentHealPercent = { 1, 1.25, 1.5, 1.75, 2 };
    private static readonly double[] InfernalDamnationPerSecond = { 6, 7, 8, 9, 10 };
    private static readonly int[] BanquetScorchLevel = { 10, 15, 20, 30, 40 };
    private static readonly double[] SubjectTakenExtra = { 30, 35, 40, 45, 50 };
    public const double PurgatoryBaseDurationSeconds = 5.0;
    public const double PurgatoryBaseCooldownSeconds = 8.0;
    public const double SubjectFireTakenExtraPercent = 30.0;

    // ---------- 冰结之心（Frostbitten_Heart） ----------
    public const string FrostBaseId = "910001";
    public const string SnowUponSnowId = "910011";
    public const string ColdNightIceId = "910021";
    public const string FrostDanceId = "910022";
    public const string BitterColdId = "910031";
    public const string IceBlossomId = "910032";
    private static readonly double[] FrostPulseColdExtraPercent = { 20, 26, 32, 38, 44 };
    private static readonly double[] SnowFrostbiteEffectPercent = { 25, 40, 55, 65, 80 };
    private static readonly double[] SnowFrostbiteCap = { 150, 150, 200, 200, 200 };
    private static readonly double[] CondensedFrostEffectPercent = { 0, 25, 50, 75, 100 };
    private static readonly double[] FrostDanceColdTakenPerStack = { 8, 10, 12, 15, 18 };
    private static readonly double[] BitterColdResistancePenalty = { 20, 25, 35, 40, 45 };
    private static readonly double[] IceBlossomFrostbiteValue = { 35, 45, 55, 65, 75 };
    public const double ArtificialMoonFrostbiteValue = 10;
    public const double CondensedFrostThreshold = 120;
    public const double CondensedFrostPercentPerPoint = 0.35;
    public const double CondensedFrostCapPercent = 28;
    public const double RevivalSnowFrostbitePerStatus = 50;
    public const double RevivalSnowFrostbiteCap = 350;
    public const double RevivalSnowFrostbiteEffectPenalty = -50;

    // ---------- 冰火融合（Ice-Fire_Fusion） ----------
    public const string FusionBaseId = "920001";
    public const string EmbraceId = "920011";
    public const string RestlessId = "920021";
    public const string RadiantId = "920022";
    public const string PiercingHeartId = "920031";
    public const string BurnIceId = "920032";
    private static readonly double[] FusionBurstExtraPercent = { 20, 23, 26, 30, 33 };
    private static readonly double[] EmbraceExtraPercent = { 10, 13, 16, 19, 22 };
    private static readonly double[] RestlessPenetrationPercent = { 12, 15, 18, 21, 24 };
    private static readonly double[] RestlessCooldownRecoveryPercent = { 20, 30, 40, 50, 60 };
    private static readonly double[] RadiantAfterBurstExtraPercent = { 60, 70, 80, 90, 100 };
    private static readonly double[] PiercingHeartFirePercent = { 30, 36, 42, 48, 54 };
    private static readonly double[] BurnIceFireResistanceFixed = { 15, 10, 5, 0, -5 };
    public const double FusionBurstBaseDurationSeconds = 5.0;
    public const double FusionBurstBaseCooldownSeconds = 10.0;
    public const double ArtificialMoonBurstCooldownRecoveryPercent = 100.0;
    public const double RestlessBurstMoveSpeedPercent = 20.0;
    public const double EmbraceResistancePercent = 10.0;
    public const double RadiantDurationPenaltyPercent = -50.0;
    public const double RadiantRegenPercentPerSecond = 10.0;
    public const double RadiantDecaySeconds = 3.0;
    public const double BurnIceColdToFireConversionPercent = 99.0;
    public const double SweetPainFireToErosionPercent = 99.0;

    // 甜痛（追忆复苏）：拥有 20 级精密 侵蚀贯注增益
    public const int SweetPainCorrosionFocusLevel = 20;
    // 甜痛：拥有 20 级腐化之灵的魔灵之源效果
    public const int SweetPainErosionMagusLevel = 20;

    public static bool IsGemmaHero(HeroTraitSnapshot? snapshot)
        => snapshot is not null && (snapshot.IsFlameOfPleasure || snapshot.IsFrostbittenHeart || snapshot.IsIceFireFusion);

    /// <summary>冰结之心：按当前冰结值与凝冰效果折算「敌人额外受到冰冷伤害%」（仅寒夜凝冰激活且冰结值超过 120 时生效）。</summary>
    public static double ResolveCondensedFrostColdTakenPercent(HeroTraitSnapshot? snapshot, double frostbiteValue)
    {
        if (snapshot is null || !snapshot.IsFrostbittenHeart || snapshot.BaseTraitRank <= 0) return 0;
        int coldNightRank = snapshot.RankOf(ColdNightIceId);
        if (coldNightRank <= 0) return 0;
        double effect = ValueAt(CondensedFrostEffectPercent, coldNightRank) / 100.0;
        double over = Math.Max(0, frostbiteValue - CondensedFrostThreshold);
        double perPoint = CondensedFrostPercentPerPoint * (1 + effect);
        double cap = CondensedFrostCapPercent * (1 + effect);
        return Math.Min(cap, over * perPoint);
    }

    /// <summary>构建当前冰焰特性快照的跨计算器效果；非冰焰或未选基础特性返回 <c>null</c>。</summary>
    public static GemmaTraitEffects? BuildEffects(HeroTraitSnapshot? snapshot)
    {
        if (snapshot is null || snapshot.BaseTraitRank <= 0 || !IsGemmaHero(snapshot)) return null;
        return snapshot.IsFlameOfPleasure ? BuildFlameOfPleasure(snapshot)
            : snapshot.IsFrostbittenHeart ? BuildFrostbittenHeart(snapshot)
            : BuildIceFireFusion(snapshot);
    }

    // ==================== 欢愉之焰 ====================

    private static GemmaTraitEffects BuildFlameOfPleasure(HeroTraitSnapshot snapshot)
    {
        int baseRank = Math.Clamp(snapshot.BaseTraitRank, 1, 5);
        string itemTitle = $"英雄特性 · {snapshot.HeroName} · {snapshot.TraitName}";
        var genericExtra = new List<StatAffixContribution>();
        var extraRow = new List<StatAffixContribution>();
        var summonExtra = new List<StatAffixContribution>();
        var enemyTakenContribs = new List<StatAffixContribution>();

        double purgatoryTaken = ValueAt(PurgatoryTakenPercent, baseRank);
        double purgatoryDuration = PurgatoryBaseDurationSeconds;
        int echoRank = snapshot.RankOf(DespairEchoId);
        if (echoRank > 0)
        {
            purgatoryDuration += ValueAt(PurgatoryDurationBonus, echoRank);
            extraRow.Add(new StatAffixContribution("角色", itemTitle, "欢愉之焰", "45 级", $"Lv.{echoRank}", "绝望回声",
                $"+1 炼狱充能点数上限、+{Format(ValueAt(PurgatoryDurationBonus, echoRank))} 秒炼狱持续时间、+{Format(EchoRangePercent(echoRank))}% 炼狱技能范围（机制说明：仅影响炼狱自身持续时间 / 范围，不进入属性行）",
                StatAffixContributionKind.Extra, 0, 1, "炼狱持续时间"));
        }

        // 炼狱范围内的敌人额外 +45%~76% 受到的伤害（常驻口径）
        enemyTakenContribs.Add(new StatAffixContribution("角色", itemTitle, "欢愉之焰", "基础", $"Lv.{baseRank}", "炼狱",
            $"炼狱范围内的敌人额外 +{Format(purgatoryTaken)}% 受到的伤害（常驻：炼狱持续 {Format(purgatoryDuration)} 秒、跟随玩家、自动释放）",
            StatAffixContributionKind.Extra, purgatoryTaken, 1, "炼狱承伤"));
        double enemyGeneralTaken = purgatoryTaken;

        // 60 级：无尽极刑（淘汰 / 击败回复）或 狱火沉沦（每秒额外伤害和召唤物伤害）
        int tormentRank = snapshot.RankOf(EndlessTormentId);
        if (tormentRank > 0)
        {
            double threshold = ValueAt(EndlessTormentThreshold, tormentRank);
            double gain = EliminationCalculator.GainPercentForThreshold(threshold);
            if (gain > 0)
            {
                var c = new StatAffixContribution("角色", itemTitle, "欢愉之焰", "60 级", $"Lv.{tormentRank}", "无尽极刑",
                    $"淘汰炼狱范围内生命低于 {Format(threshold)}% 的敌人 → 理论收益 100 / (100 − {Format(threshold)}) − 1 = 额外 +{Format(gain)}% 伤害",
                    StatAffixContributionKind.Extra, gain, 1, EliminationCalculator.CustomLabel);
                genericExtra.Add(c);
                extraRow.Add(c);
            }
            extraRow.Add(new StatAffixContribution("角色", itemTitle, "欢愉之焰", "60 级", $"Lv.{tormentRank}", "无尽极刑 · 击败回复",
                $"击败炼狱范围内的敌人时回复 {Format(ValueAt(EndlessTormentHealPercent, tormentRank))}% 最大生命和护盾（机制说明：按击杀触发，不折算每秒回复）",
                StatAffixContributionKind.Extra, 0, 1, "击败回复"));
        }

        int damnationRank = snapshot.RankOf(InfernalDamnationId);
        if (damnationRank > 0)
        {
            double perSecond = ValueAt(InfernalDamnationPerSecond, damnationRank);
            double total = perSecond * purgatoryDuration;
            var c = new StatAffixContribution("角色", itemTitle, "欢愉之焰", "60 级", $"Lv.{damnationRank}", "狱火沉沦",
                $"炼狱每持续 1 秒额外 +{Format(perSecond)}% 伤害和召唤物伤害，按满持续时间 {Format(purgatoryDuration)} 秒叠满：额外 +{Format(total)}% 伤害与召唤物伤害",
                StatAffixContributionKind.Extra, total, 1, "狱火沉沦");
            genericExtra.Add(c);
            extraRow.Add(c);
            summonExtra.Add(c);
        }

        // 75 级：极乐狂宴 或 裙下之臣
        double fireTakenExtra = 0;
        int banquetRank = snapshot.RankOf(BanquetOfBlissId);
        if (banquetRank > 0)
        {
            double scorchLevel = ValueAt(BanquetScorchLevel, banquetRank);
            double scorchPercent = LegendaryAffixResolver.ResolveCurseTakenPercent("Scorch", scorchLevel);
            fireTakenExtra += scorchPercent;
            enemyTakenContribs.Add(new StatAffixContribution("角色", itemTitle, "欢愉之焰", "75 级", $"Lv.{banquetRank}", "极乐狂宴",
                $"炼狱范围内的敌人受到 {Format(scorchLevel)} 级炽热诅咒影响：被诅咒的敌人额外 +{Format(scorchPercent)}% 受到的火焰伤害（按炽热诅咒等级文本折算，等级上限 21 级）",
                StatAffixContributionKind.Extra, scorchPercent, 1, "炽热诅咒"));
            extraRow.Add(new StatAffixContribution("角色", itemTitle, "欢愉之焰", "75 级", $"Lv.{banquetRank}", "极乐狂宴 · 机制",
                "周围 1~4 米内的敌人额外 -30% 受到的伤害（对自身输出不利的近身惩罚，不产生数值）；你可以施加 1 个额外诅咒（机制说明）",
                StatAffixContributionKind.Extra, 0, 1, "机制说明"));
        }

        int subjectRank = snapshot.RankOf(SubjectOfSkirtId);
        if (subjectRank > 0)
        {
            double extra = ValueAt(SubjectTakenExtra, subjectRank);
            enemyGeneralTaken += extra;
            fireTakenExtra += SubjectFireTakenExtraPercent;
            enemyTakenContribs.Add(new StatAffixContribution("角色", itemTitle, "欢愉之焰", "75 级", $"Lv.{subjectRank}", "裙下之臣",
                $"炼狱范围内的敌人额外 +{Format(extra)}% 受到的伤害、额外 +{Format(SubjectFireTakenExtraPercent)}% 火焰伤害",
                StatAffixContributionKind.Extra, extra, 1, "裙下之臣承伤"));
            extraRow.Add(new StatAffixContribution("角色", itemTitle, "欢愉之焰", "75 级", $"Lv.{subjectRank}", "裙下之臣 · 机制",
                $"20% 受到的物理伤害转化为火焰伤害、炼狱范围内的敌人 100% 受到的物理伤害转化为火焰伤害（防御 / 敌方伤害类型转化，不产生数值）",
                StatAffixContributionKind.Extra, 0, 1, "机制说明"));
        }

        var enemyElementTaken = new double[BasicFlatElements.Count];
        enemyElementTaken[BasicFlatElements.Fire] = fireTakenExtra;
        // 人造月亮（Lv.5）：30% 受到的冰冷和闪电伤害转化为火焰伤害（防御向转化，仅说明）
        if (baseRank >= 5)
        {
            extraRow.Add(new StatAffixContribution("角色", itemTitle, "欢愉之焰", "基础 · 人造月亮", $"Lv.{baseRank}", "人造月亮",
                "30% 受到的冰冷和闪电伤害转化为火焰伤害（防御向伤害转化，不产生输出数值）",
                StatAffixContributionKind.Extra, 0, 1, "机制说明"));
        }

        // 追忆复苏 甜痛（500202700）：99% 火焰伤害转化为腐蚀伤害 + 拥有 20 级精密侵蚀贯注增益 + 20 级腐化之灵魔灵之源效果
        var conversions = new List<GemmaConversion>();
        var playerElementExtra = CreateEmptyElementLists();
        var playerElementRow = new List<StatAffixContribution>();
        var dotReduction = new List<StatAffixContribution>();
        var witherChanceContribs = new List<StatAffixContribution>();
        double witherChance = 0, addedWitherFlat = 0;
        if (string.Equals(snapshot.SelectedRevivalAffixId, SweetPainRevivalId, StringComparison.Ordinal))
        {
            var convContrib = new StatAffixContribution("角色", "追忆复苏 · 甜痛", "追忆复苏", "复苏词缀", "追忆复苏", "甜痛",
                "99% 火焰伤害转化为腐蚀伤害（追忆复苏）", StatAffixContributionKind.Percent, SweetPainFireToErosionPercent, 1, "甜痛转化");
            conversions.Add(new GemmaConversion(BasicFlatElements.Fire, BasicFlatElements.Erosion, SweetPainFireToErosionPercent, convContrib));
            extraRow.Add(new StatAffixContribution("角色", "追忆复苏 · 甜痛", "追忆复苏", "复苏词缀", "追忆复苏", "甜痛",
                "99% 火焰伤害转化为腐蚀伤害（追忆复苏，仅作用于输出转化，不计入额外伤害乘区）",
                StatAffixContributionKind.Extra, 0, 1, "甜痛转化"));

            // 拥有 20 级精密 侵蚀贯注增益：额外 X% 腐蚀伤害 / +Y% 凋零几率 / 附加 A-B 基础凋零伤害
            if (SkillDatabase.Default.Find("Precise_Corrosion_Focus") is { } focus)
            {
                string text = focus.TextAt(SweetPainCorrosionFocusLevel);
                foreach (string rawLine in text.Split('\n'))
                {
                    string line = rawLine.Trim();
                    var extraMatch = System.Text.RegularExpressions.Regex.Match(line, @"额外\s*(?<n>\d+(?:\.\d+)?)\s*%\s*腐蚀伤害");
                    if (extraMatch.Success && double.TryParse(extraMatch.Groups["n"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double erosionExtra))
                    {
                        var c = new StatAffixContribution("角色", "追忆复苏 · 甜痛", "追忆复苏", "复苏词缀", $"Lv.{SweetPainCorrosionFocusLevel}", "精密 侵蚀贯注增益",
                            $"拥有 20 级精密 侵蚀贯注增益：额外 +{Format(erosionExtra)}% 腐蚀伤害", StatAffixContributionKind.Extra, erosionExtra, 1, "侵蚀贯注增益");
                        playerElementExtra[BasicFlatElements.Erosion].Add(c);
                        playerElementRow.Add(c);
                    }
                    var chanceMatch = System.Text.RegularExpressions.Regex.Match(line, @"\+\s*(?<n>\d+(?:\.\d+)?)\s*%\s*凋零几率");
                    if (chanceMatch.Success && double.TryParse(chanceMatch.Groups["n"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double witherChanceValue))
                    {
                        witherChance += witherChanceValue;
                        witherChanceContribs.Add(new StatAffixContribution("角色", "追忆复苏 · 甜痛", "追忆复苏", "复苏词缀", $"Lv.{SweetPainCorrosionFocusLevel}", "精密 侵蚀贯注增益",
                            $"拥有 20 级精密 侵蚀贯注增益：+{Format(witherChanceValue)}% 凋零几率", StatAffixContributionKind.Percent, witherChanceValue, 1, "侵蚀贯注增益"));
                    }
                    var flatMatch = System.Text.RegularExpressions.Regex.Match(line, @"附加\s*(?<lo>\d+(?:\.\d+)?)\s*-\s*(?<hi>\d+(?:\.\d+)?)\s*基础凋零伤害");
                    if (flatMatch.Success
                        && double.TryParse(flatMatch.Groups["lo"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double lo)
                        && double.TryParse(flatMatch.Groups["hi"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double hi))
                    {
                        addedWitherFlat += (lo + hi) / 2.0;
                    }
                }
            }

            // 拥有 20 级腐化之灵的魔灵之源效果：额外 -X% 受到的持续伤害
            if (SkillDatabase.Default.Find("Summon_Erosion_Magus") is { } magus)
            {
                string text = magus.TextAt(SweetPainErosionMagusLevel);
                var dotRedMatch = System.Text.RegularExpressions.Regex.Match(text, @"额外\s*-?(?<n>\d+(?:\.\d+)?)\s*%\s*受到的持续伤害");
                if (dotRedMatch.Success && double.TryParse(dotRedMatch.Groups["n"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double dotRed))
                {
                    dotReduction.Add(new StatAffixContribution("角色", "追忆复苏 · 甜痛", "追忆复苏", "复苏词缀", $"Lv.{SweetPainErosionMagusLevel}", "腐化之灵的魔灵之源效果",
                        $"拥有 20 级腐化之灵的魔灵之源效果：额外 -{Format(dotRed)}% 受到的持续伤害",
                        StatAffixContributionKind.Reduction, dotRed, 1, "魔灵之源"));
                }
            }
        }

        return new GemmaTraitEffects(
            HeroId: FlameOfPleasureId,
            GenericExtraContributions: genericExtra,
            PlayerElementExtra: playerElementExtra,
            SummonElementExtra: CreateEmptyElementLists(),
            EnemyGeneralTakenPercent: enemyGeneralTaken,
            EnemyElementTakenPercent: enemyElementTaken,
            EnemyTakenContributions: enemyTakenContribs,
            ElementPenetrationPercent: new double[BasicFlatElements.Count],
            ElementPenetrationContributions: CreateEmptyElementLists(),
            FrostbiteFireResistanceFixedPercent: null,
            FrostbiteValueFlatBonus: 0,
            FrostbiteEffectPercentBonus: 0,
            FrostbiteCapOverride: null,
            FireResistancePercent: 0,
            ColdResistancePercent: 0,
            SummonExtraDamageContributions: summonExtra,
            MoveSpeedContributions: Array.Empty<StatAffixContribution>(),
            Conversions: conversions,
            AddedPercentDamages: Array.Empty<GemmaAddedPercentDamage>(),
            HasCondensedFrost: false,
            CondensedFrostEffectPercent: 0,
            LifeManaRegenPerSecondPercent: 0,
            WitherChancePercent: witherChance,
            AddedWitherFlatMean: addedWitherFlat,
            DotReductionContributions: dotReduction,
            ExtraDamageRowContributions: extraRow.Concat(playerElementRow).ToList(),
            FrostbiteEffectContributions: Array.Empty<StatAffixContribution>(),
            WitherChanceContributions: witherChanceContribs,
            PurgatoryDurationSeconds: purgatoryDuration,
            PurgatoryTakenPercent: purgatoryTaken,
            IceFireBurstUptimePercent: 0);
    }

    private static double EchoRangePercent(int rank) => rank switch { 1 => 40, 2 => 55, 3 => 70, 4 => 85, _ => 100 };

    // ==================== 冰结之心 ====================

    private static GemmaTraitEffects BuildFrostbittenHeart(HeroTraitSnapshot snapshot)
    {
        int baseRank = Math.Clamp(snapshot.BaseTraitRank, 1, 5);
        string itemTitle = $"英雄特性 · {snapshot.HeroName} · {snapshot.TraitName}";
        var genericExtra = new List<StatAffixContribution>();
        var extraRow = new List<StatAffixContribution>();
        var playerElementExtra = CreateEmptyElementLists();
        var summonElementExtra = CreateEmptyElementLists();
        var enemyElementTaken = new double[BasicFlatElements.Count];
        var enemyTakenContribs = new List<StatAffixContribution>();
        var penetration = new double[BasicFlatElements.Count];
        var penetrationContribs = CreateEmptyElementLists();
        var frostbiteEffectContribs = new List<StatAffixContribution>();

        double frostbiteFlat = 0;
        double frostbiteEffect = 0;
        double? frostbiteCapOverride = null;

        // 基础特性：冰霜脉冲击中敌人时，你和召唤物额外 +20%~44% 冰冷伤害（6 秒，脉冲间隔 4 秒 / 霜染舞步 2 秒 → 常驻）
        double pulseCold = ValueAt(FrostPulseColdExtraPercent, baseRank);
        var pulseContrib = new StatAffixContribution("角色", itemTitle, "冰结之心", "基础", $"Lv.{baseRank}", "冰霜脉冲",
            $"冰霜脉冲击中敌人时，你和召唤物额外 +{Format(pulseCold)}% 冰冷伤害，持续 6 秒（脉冲间隔内常驻）",
            StatAffixContributionKind.Extra, pulseCold, 1, "冰霜脉冲");
        playerElementExtra[BasicFlatElements.Cold].Add(pulseContrib);
        summonElementExtra[BasicFlatElements.Cold].Add(pulseContrib);
        extraRow.Add(pulseContrib);
        if (baseRank >= 5)
        {
            frostbiteFlat += ArtificialMoonFrostbiteValue;
            extraRow.Add(new StatAffixContribution("角色", itemTitle, "冰结之心", "基础 · 人造月亮", $"Lv.{baseRank}", "人造月亮",
                $"+{Format(ArtificialMoonFrostbiteValue)} 冰结值上限；额外 +50% 冰霜脉冲技能范围（机制说明）",
                StatAffixContributionKind.Flat, ArtificialMoonFrostbiteValue, 1, "人造月亮"));
        }

        // 45 雪上加霜：冰结值突破上限 150/200、冰结效果 +25%~80%、你和召唤物额外 +10% 冰冷伤害
        int snowRank = snapshot.RankOf(SnowUponSnowId);
        if (snowRank > 0)
        {
            frostbiteCapOverride = ValueAt(SnowFrostbiteCap, snowRank);
            double effectPct = ValueAt(SnowFrostbiteEffectPercent, snowRank);
            frostbiteEffect += effectPct;
            frostbiteEffectContribs.Add(new StatAffixContribution("角色", itemTitle, "冰结之心", "45 级", $"Lv.{snowRank}", "雪上加霜",
                $"冰结值可突破最大上限，最高 {Format(frostbiteCapOverride.Value)} 点；+{Format(effectPct)}% 冰结效果",
                StatAffixContributionKind.Percent, effectPct, 1, "雪上加霜"));
            var coldContrib = new StatAffixContribution("角色", itemTitle, "冰结之心", "45 级", $"Lv.{snowRank}", "雪上加霜",
                "你和召唤物额外 +10% 冰冷伤害", StatAffixContributionKind.Extra, 10, 1, "雪上加霜");
            playerElementExtra[BasicFlatElements.Cold].Add(coldContrib);
            summonElementExtra[BasicFlatElements.Cold].Add(coldContrib);
            extraRow.Add(coldContrib);
        }

        // 60 寒夜凝冰：敌人获得凝冰，凝冰效果 +0/25/50/75/100%
        bool hasCondensedFrost = false;
        double condensedFrostEffect = 0;
        int coldNightRank = snapshot.RankOf(ColdNightIceId);
        if (coldNightRank > 0)
        {
            hasCondensedFrost = true;
            condensedFrostEffect = ValueAt(CondensedFrostEffectPercent, coldNightRank);
            extraRow.Add(new StatAffixContribution("角色", itemTitle, "冰结之心", "60 级", $"Lv.{coldNightRank}", "寒夜凝冰",
                $"敌人获得凝冰：冰结值超过 120 的部分每 1 点额外 +0.35% 受到的冰冷伤害（至多 +28%），凝冰效果 +{Format(condensedFrostEffect)}%（上限与每点数值同乘）；额外 -10% 敌人的攻击和施法速度（不受凝冰效果影响，机制说明）",
                StatAffixContributionKind.Extra, 0, 1, "凝冰"));
        }

        // 60 霜染舞步：-2 秒脉冲间隔；敌人最近每被冰霜脉冲击中 1 次额外 +8%~18% 受到的冰冷伤害（最多 4 层，满层）
        int danceRank = snapshot.RankOf(FrostDanceId);
        if (danceRank > 0)
        {
            double perStack = ValueAt(FrostDanceColdTakenPerStack, danceRank);
            double total = perStack * 4;
            enemyElementTaken[BasicFlatElements.Cold] += total;
            enemyTakenContribs.Add(new StatAffixContribution("角色", itemTitle, "冰结之心", "60 级", $"Lv.{danceRank}", "霜染舞步",
                $"冰霜脉冲释放间隔 -2 秒；敌人最近每被冰霜脉冲击中 1 次额外 +{Format(perStack)}% 受到的冰冷伤害（持续 8 秒，最多 4 层，按满 4 层）：+{Format(total)}%",
                StatAffixContributionKind.Extra, total, 1, "霜染舞步承伤"));
        }

        // 75 苦寒浸染：敌人被冰霜脉冲击中时 -20%~45% 冰冷抗性（6 秒）；脉冲范围 +100%（机制说明）
        int bitterRank = snapshot.RankOf(BitterColdId);
        if (bitterRank > 0)
        {
            double pen = ValueAt(BitterColdResistancePenalty, bitterRank);
            penetration[BasicFlatElements.Cold] += pen;
            penetrationContribs[BasicFlatElements.Cold].Add(new StatAffixContribution("角色", itemTitle, "冰结之心", "75 级", $"Lv.{bitterRank}", "苦寒浸染",
                $"敌人被冰霜脉冲击中时 -{Format(pen)}% 冰冷抗性，持续 6 秒（计入冰冷抗性穿透）", StatAffixContributionKind.Percent, pen, 1, "苦寒浸染穿透"));
            extraRow.Add(new StatAffixContribution("角色", itemTitle, "冰结之心", "75 级", $"Lv.{bitterRank}", "苦寒浸染 · 机制",
                "额外 +100% 冰霜脉冲技能范围（机制说明）", StatAffixContributionKind.Extra, 0, 1, "机制说明"));
        }

        // 75 冰花盛放：造成冰结时额外释放一次冰霜脉冲（同一目标 2 秒间隔）；+35~75 冰结值上限
        int blossomRank = snapshot.RankOf(IceBlossomId);
        if (blossomRank > 0)
        {
            double flat = ValueAt(IceBlossomFrostbiteValue, blossomRank);
            frostbiteFlat += flat;
            extraRow.Add(new StatAffixContribution("角色", itemTitle, "冰结之心", "75 级", $"Lv.{blossomRank}", "冰花盛放",
                $"造成冰结时在被冰结的目标处额外释放一次冰霜脉冲（同一目标 2 秒间隔，机制说明）；+{Format(flat)} 冰结值上限",
                StatAffixContributionKind.Flat, flat, 1, "冰花盛放"));
        }

        // 追忆复苏 第一片畸雪飘落时（500202600）：额外 -50% 冰结效果；敌人身上每种控制类 / 异常状态 / 诅咒视为额外拥有 50 点冰结值（上限 350）
        if (string.Equals(snapshot.SelectedRevivalAffixId, FirstSnowRevivalId, StringComparison.Ordinal))
        {
            frostbiteEffect += RevivalSnowFrostbiteEffectPenalty;
            frostbiteEffectContribs.Add(new StatAffixContribution("角色", "追忆复苏 · 第一片畸雪飘落时", "追忆复苏", "复苏词缀", "追忆复苏", "第一片畸雪飘落时",
                "额外 -50% 冰结效果", StatAffixContributionKind.Percent, RevivalSnowFrostbiteEffectPenalty, 1, "畸雪"));
            int statusCount = Math.Max(0, snapshot.EnemyControlAilmentCurseCount);
            double statusFlat = Math.Min(RevivalSnowFrostbiteCap, statusCount * RevivalSnowFrostbitePerStatus);
            if (statusFlat > 0)
            {
                frostbiteFlat += statusFlat;
                extraRow.Add(new StatAffixContribution("角色", "追忆复苏 · 第一片畸雪飘落时", "追忆复苏", "复苏词缀", $"{statusCount} 种状态", "第一片畸雪飘落时",
                    $"敌人身上每种控制类状态、异常状态和诅咒都视为额外拥有 {Format(RevivalSnowFrostbitePerStatus)} 点冰结值（当前 {statusCount} 种，上限 {Format(RevivalSnowFrostbiteCap)}）：+{Format(statusFlat)} 冰结值上限",
                    StatAffixContributionKind.Flat, statusFlat, 1, "畸雪冰结值"));
            }
        }

        return new GemmaTraitEffects(
            HeroId: FrostbittenHeartId,
            GenericExtraContributions: genericExtra,
            PlayerElementExtra: playerElementExtra,
            SummonElementExtra: summonElementExtra,
            EnemyGeneralTakenPercent: 0,
            EnemyElementTakenPercent: enemyElementTaken,
            EnemyTakenContributions: enemyTakenContribs,
            ElementPenetrationPercent: penetration,
            ElementPenetrationContributions: penetrationContribs,
            FrostbiteFireResistanceFixedPercent: null,
            FrostbiteValueFlatBonus: frostbiteFlat,
            FrostbiteEffectPercentBonus: frostbiteEffect,
            FrostbiteCapOverride: frostbiteCapOverride,
            FireResistancePercent: 0,
            ColdResistancePercent: 0,
            SummonExtraDamageContributions: Array.Empty<StatAffixContribution>(),
            MoveSpeedContributions: Array.Empty<StatAffixContribution>(),
            Conversions: Array.Empty<GemmaConversion>(),
            AddedPercentDamages: Array.Empty<GemmaAddedPercentDamage>(),
            HasCondensedFrost: hasCondensedFrost,
            CondensedFrostEffectPercent: condensedFrostEffect,
            LifeManaRegenPerSecondPercent: 0,
            WitherChancePercent: 0,
            AddedWitherFlatMean: 0,
            DotReductionContributions: Array.Empty<StatAffixContribution>(),
            ExtraDamageRowContributions: extraRow,
            FrostbiteEffectContributions: frostbiteEffectContribs,
            WitherChanceContributions: Array.Empty<StatAffixContribution>(),
            PurgatoryDurationSeconds: 0,
            PurgatoryTakenPercent: 0,
            IceFireBurstUptimePercent: 0);
    }

    // ==================== 冰火融合 ====================

    private static GemmaTraitEffects BuildIceFireFusion(HeroTraitSnapshot snapshot)
    {
        int baseRank = Math.Clamp(snapshot.BaseTraitRank, 1, 5);
        string itemTitle = $"英雄特性 · {snapshot.HeroName} · {snapshot.TraitName}";
        var genericExtra = new List<StatAffixContribution>();
        var extraRow = new List<StatAffixContribution>();
        var playerElementExtra = CreateEmptyElementLists();
        var enemyElementTaken = new double[BasicFlatElements.Count];
        var penetration = new double[BasicFlatElements.Count];
        var penetrationContribs = CreateEmptyElementLists();
        var moveSpeed = new List<StatAffixContribution>();
        var conversions = new List<GemmaConversion>();
        var addedPercent = new List<GemmaAddedPercentDamage>();

        // 冰火暴走：持续时间 5 秒（冰火辉映 -50%），冷却 10 秒；冷却回复速度来自人造月亮（Lv.5 +100%）与躁动冰火（+20%~60%）
        int restlessRank = snapshot.RankOf(RestlessId);
        int radiantRank = snapshot.RankOf(RadiantId);
        double burstDuration = FusionBurstBaseDurationSeconds * (radiantRank > 0 ? 1 + RadiantDurationPenaltyPercent / 100.0 : 1.0);
        double cdr = baseRank >= 5 ? ArtificialMoonBurstCooldownRecoveryPercent : 0;
        if (restlessRank > 0) cdr += ValueAt(RestlessCooldownRecoveryPercent, restlessRank);
        double cooldown = FusionBurstBaseCooldownSeconds / (1 + cdr / 100.0);
        double cycle = Math.Max(burstDuration, cooldown);
        double uptime = cycle > 1e-9 ? Math.Min(1.0, burstDuration / cycle) : 0;
        double burstExtra = ValueAt(FusionBurstExtraPercent, baseRank);
        double expectedBurstExtra = burstExtra * uptime;
        if (expectedBurstExtra > 0)
        {
            var burstContrib = new StatAffixContribution("角色", itemTitle, "冰火融合", "基础", $"Lv.{baseRank}", "冰火暴走",
                $"累计释放 5 次火焰或冰冷技能进入冰火暴走（持续 {Format(burstDuration)} 秒、冷却 {Format(cooldown)} 秒 → 期望覆盖率 {Format(uptime * 100)}%）；暴走时额外 +{Format(burstExtra)}% 火焰与冰冷伤害 → 期望额外 +{Format(expectedBurstExtra)}%",
                StatAffixContributionKind.Extra, expectedBurstExtra, 1, "冰火暴走");
            playerElementExtra[BasicFlatElements.Fire].Add(burstContrib);
            playerElementExtra[BasicFlatElements.Cold].Add(burstContrib);
            extraRow.Add(burstContrib);
        }

        // 45 冰火相拥：最近造成过火焰 / 冰冷伤害时互加额外伤害（按两者常驻）；+10% 火焰和冰冷抗性
        int embraceRank = snapshot.RankOf(EmbraceId);
        if (embraceRank > 0)
        {
            double extra = ValueAt(EmbraceExtraPercent, embraceRank);
            var fireContrib = new StatAffixContribution("角色", itemTitle, "冰火融合", "45 级", $"Lv.{embraceRank}", "冰火相拥",
                $"如果最近造成过冰冷伤害，额外 +{Format(extra)}% 火焰伤害", StatAffixContributionKind.Extra, extra, 1, "冰火相拥");
            var coldContrib = new StatAffixContribution("角色", itemTitle, "冰火融合", "45 级", $"Lv.{embraceRank}", "冰火相拥",
                $"如果最近造成过火焰伤害，额外 +{Format(extra)}% 冰冷伤害", StatAffixContributionKind.Extra, extra, 1, "冰火相拥");
            playerElementExtra[BasicFlatElements.Fire].Add(fireContrib);
            playerElementExtra[BasicFlatElements.Cold].Add(coldContrib);
            extraRow.Add(fireContrib);
            extraRow.Add(coldContrib);
        }

        // 60 躁动冰火：冰火暴走时 +12%~24% 元素穿透、+20% 移动速度（按覆盖率加权）；+20%~60% 冷却回复速度（已计入 uptime）
        if (restlessRank > 0)
        {
            double pen = ValueAt(RestlessPenetrationPercent, restlessRank);
            double expectedPen = pen * uptime;
            if (expectedPen > 0)
            {
                foreach (int idx in new[] { BasicFlatElements.Fire, BasicFlatElements.Cold, BasicFlatElements.Lightning })
                {
                    penetration[idx] += expectedPen;
                    penetrationContribs[idx].Add(new StatAffixContribution("角色", itemTitle, "冰火融合", "60 级", $"Lv.{restlessRank}", "躁动冰火",
                        $"冰火暴走时 +{Format(pen)}% 元素穿透 → 期望 +{Format(expectedPen)}%（覆盖率 {Format(uptime * 100)}%）",
                        StatAffixContributionKind.Percent, expectedPen, 1, "躁动冰火穿透"));
                }
            }
            double moveExpected = RestlessBurstMoveSpeedPercent * uptime;
            if (moveExpected > 0)
            {
                moveSpeed.Add(new StatAffixContribution("角色", itemTitle, "冰火融合", "60 级", $"Lv.{restlessRank}", "躁动冰火",
                    $"冰火暴走时 +{Format(RestlessBurstMoveSpeedPercent)}% 移动速度 → 期望 +{Format(moveExpected)}%（覆盖率 {Format(uptime * 100)}%）",
                    StatAffixContributionKind.Percent, moveExpected, 1, "躁动冰火移速"));
            }
        }

        // 60 冰火辉映：-50% 暴走持续时间（已计入 uptime）；进入暴走时每秒自然回复 10% 生命和魔力（3 秒内衰减至 0）；
        // 失去暴走时额外 +60%~100% 火焰与冰冷伤害（3 秒内衰减至 0）
        double lifeManaRegen = 0;
        if (radiantRank > 0)
        {
            double regenPerBurst = RadiantRegenPercentPerSecond * RadiantDecaySeconds / 2.0; // 3 秒线性衰减：10% × 3 ÷ 2 = 15% 最大生命 / 魔力
            lifeManaRegen = cycle > 1e-9 ? regenPerBurst / cycle : 0;
            double maxExtra = ValueAt(RadiantAfterBurstExtraPercent, radiantRank);
            double avgAfter = maxExtra / 2.0; // 3 秒内线性衰减至 0 的平均值
            double expectedAfter = avgAfter * RadiantDecaySeconds / cycle;
            if (expectedAfter > 0)
            {
                var afterContrib = new StatAffixContribution("角色", itemTitle, "冰火融合", "60 级", $"Lv.{radiantRank}", "冰火辉映",
                    $"失去冰火暴走时额外 +{Format(maxExtra)}% 火焰与冰冷伤害（3 秒内衰减至 0，平均 +{Format(avgAfter)}%）；每 {Format(cycle)} 秒循环一次 → 期望额外 +{Format(expectedAfter)}%",
                    StatAffixContributionKind.Extra, expectedAfter, 1, "冰火辉映");
                playerElementExtra[BasicFlatElements.Fire].Add(afterContrib);
                playerElementExtra[BasicFlatElements.Cold].Add(afterContrib);
                extraRow.Add(afterContrib);
            }
            extraRow.Add(new StatAffixContribution("角色", itemTitle, "冰火融合", "60 级", $"Lv.{radiantRank}", "冰火辉映 · 回复",
                $"进入冰火暴走时每秒自然回复 {Format(RadiantRegenPercentPerSecond)}% 生命和魔力（3 秒内衰减至 0）→ 每次暴走回复 15% 最大生命 / 魔力，期望每秒 {Format(lifeManaRegen)}%",
                StatAffixContributionKind.Percent, lifeManaRegen, 1, "冰火辉映回复"));
        }

        // 75 刺骨灼心：附加冰冷伤害 30%~54% 的火焰伤害
        int piercingRank = snapshot.RankOf(PiercingHeartId);
        if (piercingRank > 0)
        {
            double pct = ValueAt(PiercingHeartFirePercent, piercingRank);
            addedPercent.Add(new GemmaAddedPercentDamage(BasicFlatElements.Cold, BasicFlatElements.Fire, pct,
                $"刺骨灼心：附加冰冷伤害 {Format(pct)}% 的火焰伤害"));
            extraRow.Add(new StatAffixContribution("角色", itemTitle, "冰火融合", "75 级", $"Lv.{piercingRank}", "刺骨灼心",
                $"附加冰冷伤害 {Format(pct)}% 的火焰伤害（按冰冷基础点伤生成对应火焰点伤）",
                StatAffixContributionKind.BaseDamage, pct, 1, "刺骨灼心"));
        }

        // 75 焚冰继火：99% 冰冷伤害转化为火焰伤害；被冰结的敌人火焰抗性固定为 15/10/5/0/-5%
        double? fireResFixed = null;
        int burnIceRank = snapshot.RankOf(BurnIceId);
        if (burnIceRank > 0)
        {
            fireResFixed = ValueAt(BurnIceFireResistanceFixed, burnIceRank);
            var convContrib = new StatAffixContribution("角色", itemTitle, "冰火融合", "75 级", $"Lv.{burnIceRank}", "焚冰继火",
                "99% 冰冷伤害转化为火焰伤害", StatAffixContributionKind.Percent, BurnIceColdToFireConversionPercent, 1, "焚冰继火转化");
            conversions.Add(new GemmaConversion(BasicFlatElements.Cold, BasicFlatElements.Fire, BurnIceColdToFireConversionPercent, convContrib));
            extraRow.Add(new StatAffixContribution("角色", itemTitle, "冰火融合", "75 级", $"Lv.{burnIceRank}", "焚冰继火",
                "99% 冰冷伤害转化为火焰伤害（仅作用于输出转化，不计入额外伤害乘区）",
                StatAffixContributionKind.Extra, 0, 1, "焚冰继火转化"));
            extraRow.Add(new StatAffixContribution("角色", itemTitle, "冰火融合", "75 级", $"Lv.{burnIceRank}", "焚冰继火 · 抗性固定",
                $"被冰结的敌人火焰抗性固定为 {Format(fireResFixed.Value)}%（覆盖怪物火焰抗性与火焰穿透）",
                StatAffixContributionKind.Percent, fireResFixed.Value, 1, "焚冰继火"));
        }

        return new GemmaTraitEffects(
            HeroId: IceFireFusionId,
            GenericExtraContributions: genericExtra,
            PlayerElementExtra: playerElementExtra,
            SummonElementExtra: CreateEmptyElementLists(),
            EnemyGeneralTakenPercent: 0,
            EnemyElementTakenPercent: enemyElementTaken,
            EnemyTakenContributions: Array.Empty<StatAffixContribution>(),
            ElementPenetrationPercent: penetration,
            ElementPenetrationContributions: penetrationContribs,
            FrostbiteFireResistanceFixedPercent: fireResFixed,
            FrostbiteValueFlatBonus: 0,
            FrostbiteEffectPercentBonus: 0,
            FrostbiteCapOverride: null,
            FireResistancePercent: embraceRank > 0 ? EmbraceResistancePercent : 0,
            ColdResistancePercent: embraceRank > 0 ? EmbraceResistancePercent : 0,
            SummonExtraDamageContributions: Array.Empty<StatAffixContribution>(),
            MoveSpeedContributions: moveSpeed,
            Conversions: conversions,
            AddedPercentDamages: addedPercent,
            HasCondensedFrost: false,
            CondensedFrostEffectPercent: 0,
            LifeManaRegenPerSecondPercent: lifeManaRegen,
            WitherChancePercent: 0,
            AddedWitherFlatMean: 0,
            DotReductionContributions: Array.Empty<StatAffixContribution>(),
            ExtraDamageRowContributions: extraRow,
            FrostbiteEffectContributions: Array.Empty<StatAffixContribution>(),
            WitherChanceContributions: Array.Empty<StatAffixContribution>(),
            PurgatoryDurationSeconds: 0,
            PurgatoryTakenPercent: 0,
            IceFireBurstUptimePercent: uptime * 100.0);
    }

    private static List<StatAffixContribution>[] CreateEmptyElementLists()
        => Enumerable.Range(0, BasicFlatElements.Count).Select(_ => new List<StatAffixContribution>()).ToArray();

    private static double ValueAt(double[] table, int rank)
        => table[Math.Clamp(rank, 1, table.Length) - 1];

    private static int ValueAt(int[] table, int rank)
        => table[Math.Clamp(rank, 1, table.Length) - 1];

    private static string Format(double value)
        => value.ToString(value % 1 == 0 ? "0" : "0.##", CultureInfo.InvariantCulture);
}
