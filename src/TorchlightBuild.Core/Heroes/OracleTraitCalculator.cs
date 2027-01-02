using System.Globalization;
using TorchlightBuild.Core.Calculation;

namespace TorchlightBuild.Core.Heroes;

/// <summary>
/// 神谕者·希雅两系特性（众神之化身 <c>Incarnation_of_the_Gods</c> / 渎神 <c>Blasphemer</c>）跨计算器效果快照。
/// </summary>
public sealed record OracleTraitEffects(
    string HeroId,
    bool IsIncarnation,
    bool IsBlasphemer,
    IReadOnlyList<StatAffixContribution> GenericExtraContributions,
    IReadOnlyList<StatAffixContribution>[] ElementExtra,
    IReadOnlyList<StatAffixContribution> DamageReductionContributions,
    IReadOnlyList<StatAffixContribution> MoveSpeedContributions,
    IReadOnlyList<StatAffixContribution> SpeedContributions,
    double EnemyErosionTakenPercent,
    IReadOnlyList<StatAffixContribution> EnemyTakenContributions,
    double ErosionResistancePenetrationPercent,
    IReadOnlyList<StatAffixContribution> PenetrationContributions,
    double ErosionResistancePercent,
    double ErosionResistanceCapPercent,
    bool ImmuneControlAndCurse,
    int DesecrationStacks,
    double EnemyNearDeathUptimePercent,
    IReadOnlyList<StatAffixContribution> ExtraDamageRowContributions)
{
    /// <summary>按元素索引取额外伤害乘区（Π(1 + 每条% ÷ 100)）。</summary>
    public double ElementExtraFactor(int element)
    {
        double factor = 1.0;
        if (element < 0 || element >= ElementExtra.Length) return factor;
        foreach (StatAffixContribution c in ElementExtra[element])
        {
            factor *= Math.Max(0, 1 + c.TotalValue / 100.0);
        }
        return factor;
    }
}

/// <summary>
/// 神谕者·希雅（众神之化身 / 渎神）特性数值与规则引擎：纯 Core 实现，不依赖 UI。
/// <para>
/// 口径：
/// ①众神之化身：神域持续 8 秒 / 冷却 8 秒，按常驻（始终处于神域内或神域外由配置项「在神域范围内」决定）；
/// 神域内所有灵动祝福转化为坚韧祝福（坚韧有效层数 = 坚韧 + 灵动、灵动 = 0），神域外所有坚韧祝福转化为灵动祝福（灵动 = 坚韧 + 灵动、坚韧 = 0）；
/// 每有一层祝福（聚能 + 坚韧 + 灵动已勾选层数合计）按神域 / 神力流转 / 人造月亮折算；
/// 生命濒危按配置项「生命未满」口径折算；对生命濒危的敌人按化身降身提供的视为濒危时间 ÷ 10 秒冷却折算覆盖率。
/// ②渎神：提高祝福层数上限的词缀改为降低对应祝福上限（基础 4 层），同时按每种祝福最多 4 层提高亵渎层数上限；
/// 亵渎基础上限 3 层，每层使敌人额外 +15% 受到的腐蚀伤害（叠乘）；75 级亵渎已极在三种祝福上限均为 0 时把超出 4 层的上限增量继续转为亵渎层数上限（至多 25 层）；
/// 亵渎层数按满层常驻折算；弃子（亵渎目标 6 米内无其他敌人）按配置项「周围敌人数量 ≤ 1」判定；如山罪愆按亵渎目标拥有控制类状态常驻计腐蚀抗性 -20%。
/// </para>
/// </summary>
public static class OracleTraitCalculator
{
    public const string IncarnationHeroId = "Incarnation_of_the_Gods";
    public const string BlasphemerHeroId = "Blasphemer";

    // 追忆复苏（英雄特性限定：神谕者·希雅）
    public const string BeyondDivineThresholdRevivalId = "500203600"; // 迈过神域之槛（众神之化身）
    public const string InvertedShrineRevivalId = "500203700";        // 倒置神龛（渎神）

    // ---------- 众神之化身 ----------
    public const string IncarnationBaseId = "1110001";
    public const string DivineAuthorityId = "1110011";
    public const string DivineEtherealId = "1110012";
    public const string DivineFlowId = "1110021";
    public const string DivineRealmMightId = "1110022";
    public const string IncarnationDescentId = "1110031";
    public const string SaintTravelId = "1110032";
    private static readonly double[] RealmDamagePerBlessing = { 3, 3.8, 4.5, 5.3, 6 };
    private const int RealmDamageLayerCap = 8;
    public const double ArtificialMoonDamagePerStack = 1.0;
    public const double ArtificialMoonDamageCap = 15.0;
    private static readonly double[] AuthorityDamageThreshold6 = { 20, 26, 32, 35, 38 };
    private static readonly double[] AuthorityNearDeathPerStack = { 7, 8, 9, 10, 11 };
    public const int AuthorityStackThreshold6 = 6;
    public const int AuthorityStackThreshold10 = 10;
    public const double AuthorityNearDeathStackCap = 17;
    private static readonly double[] EtherealSpeed = { 18, 24, 28, 31, 34 };
    private static readonly double[] EtherealNearDeathPerStack = { 1.8, 2.3, 2.8, 3.4, 4 };
    public const double EtherealNearDeathStackCap = 17;
    private static readonly double[] FlowOutsideDamagePerStack = { 0.5, 0.8, 1.1, 1.4, 1.7 };
    private static readonly double[] FlowOutsideDamageCap = { 10, 16, 22, 28, 34 };
    private const double FlowOutsideSpeedPerStack = 0.75;
    private const double FlowOutsideSpeedCap = 15;
    private static readonly double[] FlowInsideReductionPerStack = { 1.0, 1.2, 1.4, 1.6, 1.8 };
    private static readonly double[] FlowInsideReductionCap = { 20, 24, 28, 32, 38 };
    private static readonly double[] MightInsideDamage = { 20, 26, 32, 38, 45 };
    private static readonly double[] MightOutsideSpeed = { 29, 40, 52, 58, 65 };
    public const double MightOutsideMoveSpeedPerKill = 1.0;
    public const int MightOutsideMoveSpeedKillCap = 20;
    private static readonly double[] DescentNearDeathSeconds = { 4.5, 5, 5.5, 6, 6.5 };
    public const double DescentNearDeathCooldownSeconds = 10.0;
    private static readonly double[] DescentInsideDamage = { 13, 15, 17, 20, 25 };
    private static readonly double[] SaintMissingLifeDamagePerStep = { 1.8, 1.9, 2.0, 2.15, 2.3 };
    private static readonly double[] SaintMissingLifeTakenPerStep = { 1.0, 0.9, 0.8, 0.7, 0.6 };
    public const double SaintMissingLifeStepPercent = 3.0;

    // ---------- 渎神 ----------
    public const string BlasphemerBaseId = "1120001";
    public const string TaintBaptismId = "1120011";
    public const string DisgracedLoneId = "1120021";
    public const string SagesDisgracedId = "1120022";
    public const string FallOriginId = "1120031";
    public const string BlasphemyExtremeId = "1120032";
    private static readonly double[] BlasphemerBaseErosionExtra = { 0, 5, 10, 15, 20 };
    private static readonly double[] TaintBaptismErosionExtra = { 5, 10, 15, 20, 25 };
    private static readonly double[] DisgracedErosionResistance = { 10, 15, 20, 25, 30 };
    private static readonly double[] DisgracedErosionResistanceCap = { 3, 4, 4, 5, 5 };
    private static readonly double[] SagesSpeedExtra = { 20, 30, 40, 50, 60 };
    private static readonly double[] ExtremeErosionTakenPerStep = { 0.2, 0.25, 0.3, 0.35, 0.4 };
    public const double ExtremeEnemyMissingLifeStepPercent = 5.0;
    public const int ExtremeDesecrationStackCap = 25;
    public const double DesecrationErosionTakenPerStackPercent = 15.0;
    public const int DesecrationBaseStackCap = 3;
    public const int DesecrationCapPerBlessingType = 4;
    public const double SacrificialPawnErosionTakenPercent = 10.0;
    public const double MountainOfSinsErosionResistancePenaltyPercent = 20.0;
    public const double InvertedShrineErosionExtraPercent = 50.0;

    public static bool IsOracleHero(HeroTraitSnapshot? snapshot)
        => snapshot is not null && (snapshot.IsIncarnationOfTheGods || snapshot.IsBlasphemer);

    /// <summary>构建当前神谕者两系特性快照的跨计算器效果；非神谕者或未选基础特性返回 <c>null</c>。</summary>
    public static OracleTraitEffects? BuildEffects(HeroTraitSnapshot? snapshot, BlessingCaps rawCaps, BlessingSnapshot? blessings)
    {
        if (snapshot is null || snapshot.BaseTraitRank <= 0 || !IsOracleHero(snapshot)) return null;
        return snapshot.IsIncarnationOfTheGods
            ? BuildIncarnation(snapshot, blessings)
            : BuildBlasphemer(snapshot, rawCaps);
    }

    // ==================== 众神之化身 ====================

    private static OracleTraitEffects BuildIncarnation(HeroTraitSnapshot snapshot, BlessingSnapshot? blessings)
    {
        int baseRank = Math.Clamp(snapshot.BaseTraitRank, 1, 5);
        string itemTitle = $"英雄特性 · {snapshot.HeroName} · {snapshot.TraitName}";
        bool inside = snapshot.IsInsideDivineRealm;
        var genericExtra = new List<StatAffixContribution>();
        var extraRow = new List<StatAffixContribution>();
        var reduction = new List<StatAffixContribution>();
        var speed = new List<StatAffixContribution>();
        var moveSpeed = new List<StatAffixContribution>();

        int focusStacks = blessings is { IsFocusEnabled: true } ? Math.Max(0, blessings.FocusStacks) : 0;
        int tenacityStacks = blessings is { IsTenacityEnabled: true } ? Math.Max(0, blessings.TenacityStacks) : 0;
        int agilityStacks = blessings is { IsAgilityEnabled: true } ? Math.Max(0, blessings.AgilityStacks) : 0;
        int totalStacks = focusStacks + tenacityStacks + agilityStacks;
        // 神域内：所有灵动祝福转化为坚韧祝福（坚韧 = 坚韧 + 灵动、灵动 = 0）；
        // 神域外：所有坚韧祝福转化为灵动祝福（灵动 = 坚韧 + 灵动、坚韧 = 0）。
        int tenacityEffective = inside ? tenacityStacks + agilityStacks : 0;
        int agilityEffective = inside ? 0 : tenacityStacks + agilityStacks;
        string realmNote = inside ? "神域内（灵动→坚韧）" : "神域外（坚韧→灵动）";

        // 基础：神域持续期间，每有一层祝福，额外 +3%/3.8%/4.5%/5.3%/6% 伤害，上限 8 层
        int realmLayers = Math.Min(RealmDamageLayerCap, totalStacks);
        if (realmLayers > 0)
        {
            double per = ValueAt(RealmDamagePerBlessing, baseRank);
            double value = realmLayers * per;
            var c = new StatAffixContribution("角色", itemTitle, "众神之化身", "基础", $"Lv.{baseRank}", "众神之化身 · 神域",
                $"神域持续期间每有一层祝福额外 +{Format(per)}% 伤害（上限 8 层）；当前祝福 {totalStacks} 层 → {realmLayers} 层 × {Format(per)}% = 额外 +{Format(value)}%（{realmNote}）",
                StatAffixContributionKind.Extra, value, 1, "神域祝福增伤");
            genericExtra.Add(c);
            extraRow.Add(c);
        }

        // Lv.5 人造月亮：每拥有 1 层坚韧祝福或灵动祝福，额外 +1% 伤害，上限 15%
        if (baseRank >= 5)
        {
            int stackSum = tenacityEffective + agilityEffective;
            double value = Math.Min(ArtificialMoonDamageCap, stackSum * ArtificialMoonDamagePerStack);
            if (value > 0)
            {
                var c = new StatAffixContribution("角色", itemTitle, "众神之化身", "基础 · 人造月亮", $"Lv.{baseRank}", "人造月亮",
                    $"每拥有 1 层坚韧祝福或灵动祝福额外 +{Format(ArtificialMoonDamagePerStack)}% 伤害（上限 15%）；当前 {stackSum} 层 → 额外 +{Format(value)}%",
                    StatAffixContributionKind.Extra, value, 1, "人造月亮增伤");
                genericExtra.Add(c);
                extraRow.Add(c);
            }
        }

        // 75 化身降身：造成伤害时视敌人为生命濒危（4.5~6.5 秒 / 10 秒冷却 → 覆盖率）；对神域内敌人额外 +13%~25% 伤害
        int descentRank = snapshot.RankOf(IncarnationDescentId);
        double nearDeathUptime = 0;
        if (descentRank > 0)
        {
            double seconds = ValueAt(DescentNearDeathSeconds, descentRank);
            nearDeathUptime = seconds / DescentNearDeathCooldownSeconds * 100.0;
            if (inside)
            {
                double dmg = ValueAt(DescentInsideDamage, descentRank);
                var c = new StatAffixContribution("角色", itemTitle, "众神之化身", "75 级", $"Lv.{descentRank}", "化身降身",
                    $"对神域内的敌人额外 +{Format(dmg)}% 伤害（神域内常驻）",
                    StatAffixContributionKind.Extra, dmg, 1, "化身降身");
                genericExtra.Add(c);
                extraRow.Add(c);
            }
            extraRow.Add(new StatAffixContribution("角色", itemTitle, "众神之化身", "75 级", $"Lv.{descentRank}", "化身降身 · 濒危",
                $"造成伤害时在 {Format(seconds)} 秒内视该敌人处于生命濒危（对同一敌人 10 秒冷却）→ 视为濒危覆盖率 {Format(nearDeathUptime)}%",
                StatAffixContributionKind.Extra, 0, 1, "机制说明"));
        }

        // 45 神权稳固 或 神性空灵
        int authorityRank = snapshot.RankOf(DivineAuthorityId);
        if (authorityRank > 0)
        {
            if (tenacityEffective >= AuthorityStackThreshold10)
            {
                double per = ValueAt(AuthorityNearDeathPerStack, authorityRank);
                int layers = Math.Min((int)AuthorityNearDeathStackCap, tenacityEffective);
                double full = layers * per;
                double value = full * nearDeathUptime / 100.0;
                if (value > 0)
                {
                    var c = new StatAffixContribution("角色", itemTitle, "众神之化身", "45 级", $"Lv.{authorityRank}", "神权稳固",
                        $"坚韧祝福 ≥10 层（当前有效 {tenacityEffective} 层）：每层对生命濒危敌人额外 +{Format(per)}% 伤害（上限 17 层 → +{Format(full)}%），按化身降身视为濒危覆盖率 {Format(nearDeathUptime)}% 折算 = 额外 +{Format(value)}%",
                        StatAffixContributionKind.Extra, value, 1, "神权稳固");
                    genericExtra.Add(c);
                    extraRow.Add(c);
                }
            }
            else if (tenacityEffective >= AuthorityStackThreshold6)
            {
                double dmg = ValueAt(AuthorityDamageThreshold6, authorityRank);
                var c = new StatAffixContribution("角色", itemTitle, "众神之化身", "45 级", $"Lv.{authorityRank}", "神权稳固",
                    $"至少拥有 6 层坚韧祝福（当前有效 {tenacityEffective} 层）：额外 +{Format(dmg)}% 伤害",
                    StatAffixContributionKind.Extra, dmg, 1, "神权稳固");
                genericExtra.Add(c);
                extraRow.Add(c);
            }
            extraRow.Add(new StatAffixContribution("角色", itemTitle, "众神之化身", "45 级", $"Lv.{authorityRank}", "神权稳固 · 机制",
                "每 +1 任意祝福层数上限额外 +16% 神域技能范围（上限 6 层）；每隔 0.4 秒预备神域并优先向更近的敌人触发（机制说明，不进入属性行）",
                StatAffixContributionKind.Extra, 0, 1, "机制说明"));
        }

        int etherealRank = snapshot.RankOf(DivineEtherealId);
        if (etherealRank > 0)
        {
            if (agilityEffective >= AuthorityStackThreshold10)
            {
                if (snapshot.IsLifeNotFull)
                {
                    double per = ValueAt(EtherealNearDeathPerStack, etherealRank);
                    int layers = Math.Min((int)EtherealNearDeathStackCap, agilityEffective);
                    double value = layers * per;
                    var c = new StatAffixContribution("角色", itemTitle, "众神之化身", "45 级", $"Lv.{etherealRank}", "神性空灵",
                        $"灵动祝福 ≥10 层（当前有效 {agilityEffective} 层）且生命濒危（配置项生命未满）：每层额外 +{Format(per)}% 伤害（上限 17 层）→ 额外 +{Format(value)}%",
                        StatAffixContributionKind.Extra, value, 1, "神性空灵");
                    genericExtra.Add(c);
                    extraRow.Add(c);
                }
            }
            else if (agilityEffective >= AuthorityStackThreshold6)
            {
                double speedValue = ValueAt(EtherealSpeed, etherealRank);
                var c = new StatAffixContribution("角色", itemTitle, "众神之化身", "45 级", $"Lv.{etherealRank}", "神性空灵",
                    $"至少拥有 6 层灵动祝福（当前有效 {agilityEffective} 层）：额外 +{Format(speedValue)}% 攻击和施法速度",
                    StatAffixContributionKind.Extra, speedValue, 1, "神性空灵");
                speed.Add(c);
                extraRow.Add(c);
            }
            extraRow.Add(new StatAffixContribution("角色", itemTitle, "众神之化身", "45 级", $"Lv.{etherealRank}", "神性空灵 · 机制",
                "每 +1 任意祝福层数上限额外 -16% 神域技能范围（上限 6 层）；每隔 8 秒预备神域并优先向更远的敌人触发（机制说明，不进入属性行）",
                StatAffixContributionKind.Extra, 0, 1, "机制说明"));
        }

        // 60 神力流转 或 神域威能
        int flowRank = snapshot.RankOf(DivineFlowId);
        if (flowRank > 0)
        {
            if (inside)
            {
                double per = ValueAt(FlowInsideReductionPerStack, flowRank);
                double cap = ValueAt(FlowInsideReductionCap, flowRank);
                double value = Math.Min(cap, totalStacks * per);
                if (value > 0)
                {
                    var c = new StatAffixContribution("角色", itemTitle, "众神之化身", "60 级", $"Lv.{flowRank}", "神力流转",
                        $"神域内：每拥有一层任意祝福额外 -{Format(per)}% 受到的伤害（上限 -{Format(cap)}%）；当前 {totalStacks} 层 → -{Format(value)}%",
                        StatAffixContributionKind.Reduction, value, 1, "神力流转减伤");
                    reduction.Add(c);
                    extraRow.Add(c);
                }
            }
            else
            {
                double speedValue = Math.Min(FlowOutsideSpeedCap, totalStacks * FlowOutsideSpeedPerStack);
                if (speedValue > 0)
                {
                    var c = new StatAffixContribution("角色", itemTitle, "众神之化身", "60 级", $"Lv.{flowRank}", "神力流转",
                        $"神域外：每拥有一层任意祝福额外 +{Format(FlowOutsideSpeedPerStack)}% 攻击和施法速度（上限 +15%）；当前 {totalStacks} 层 → +{Format(speedValue)}%",
                        StatAffixContributionKind.Extra, speedValue, 1, "神力流转速度");
                    speed.Add(c);
                    extraRow.Add(c);
                }
                double per = ValueAt(FlowOutsideDamagePerStack, flowRank);
                double cap = ValueAt(FlowOutsideDamageCap, flowRank);
                double dmg = Math.Min(cap, totalStacks * per);
                if (dmg > 0)
                {
                    var c = new StatAffixContribution("角色", itemTitle, "众神之化身", "60 级", $"Lv.{flowRank}", "神力流转",
                        $"神域外：每拥有一层任意祝福额外 +{Format(per)}% 伤害（上限 +{Format(cap)}%）；当前 {totalStacks} 层 → 额外 +{Format(dmg)}%",
                        StatAffixContributionKind.Extra, dmg, 1, "神力流转增伤");
                    genericExtra.Add(c);
                    extraRow.Add(c);
                }
            }
        }

        int mightRank = snapshot.RankOf(DivineRealmMightId);
        if (mightRank > 0)
        {
            if (inside)
            {
                double dmg = ValueAt(MightInsideDamage, mightRank);
                var c = new StatAffixContribution("角色", itemTitle, "众神之化身", "60 级", $"Lv.{mightRank}", "神域威能",
                    $"神域内：对神域内的敌人额外 +{Format(dmg)}% 伤害",
                    StatAffixContributionKind.Extra, dmg, 1, "神域威能增伤");
                genericExtra.Add(c);
                extraRow.Add(c);
            }
            else
            {
                double speedValue = ValueAt(MightOutsideSpeed, mightRank);
                var c = new StatAffixContribution("角色", itemTitle, "众神之化身", "60 级", $"Lv.{mightRank}", "神域威能",
                    $"神域外且神域持续时：+{Format(speedValue)}% 攻击和施法速度",
                    StatAffixContributionKind.Extra, speedValue, 1, "神域威能速度");
                speed.Add(c);
                extraRow.Add(c);
                double moveValue = MightOutsideMoveSpeedPerKill * MightOutsideMoveSpeedKillCap;
                moveSpeed.Add(new StatAffixContribution("角色", itemTitle, "众神之化身", "60 级", $"Lv.{mightRank}", "神域威能",
                    $"神域外且神域持续时：击败敌人 +{Format(MightOutsideMoveSpeedPerKill)}% 移动速度，持续 30 秒，上限 {MightOutsideMoveSpeedKillCap} 层（按满层）→ +{Format(moveValue)}% 移动速度",
                    StatAffixContributionKind.Percent, moveValue, 1, "神域威能移速"));
            }
            extraRow.Add(new StatAffixContribution("角色", itemTitle, "众神之化身", "60 级", $"Lv.{mightRank}", "神域威能 · 机制",
                "神域中不存在敌人时刷新神域冷却时间（机制说明，不产生数值）",
                StatAffixContributionKind.Extra, 0, 1, "机制说明"));
        }

        // 75 圣者神行：神域外，每 3% 已损生命额外 +1.8%~2.3% 伤害，同时额外 +1%~0.6% 受到的伤害
        int saintRank = snapshot.RankOf(SaintTravelId);
        if (saintRank > 0 && !inside)
        {
            int steps = (int)Math.Floor(Math.Max(0, snapshot.MissingLifePercent) / SaintMissingLifeStepPercent);
            if (steps > 0)
            {
                double dmgPer = ValueAt(SaintMissingLifeDamagePerStep, saintRank);
                double dmg = steps * dmgPer;
                var c = new StatAffixContribution("角色", itemTitle, "众神之化身", "75 级", $"Lv.{saintRank}", "圣者神行",
                    $"神域外：每 3% 已损生命额外 +{Format(dmgPer)}% 伤害；已损生命 {Format(snapshot.MissingLifePercent)}% → {steps} 档 × {Format(dmgPer)}% = 额外 +{Format(dmg)}%",
                    StatAffixContributionKind.Extra, dmg, 1, "圣者神行增伤");
                genericExtra.Add(c);
                extraRow.Add(c);
                double takenPer = ValueAt(SaintMissingLifeTakenPerStep, saintRank);
                double taken = steps * takenPer;
                var t = new StatAffixContribution("角色", itemTitle, "众神之化身", "75 级", $"Lv.{saintRank}", "圣者神行",
                    $"神域外：每 3% 已损生命额外 +{Format(takenPer)}% 受到的伤害；已损生命 {Format(snapshot.MissingLifePercent)}% → {steps} 档 × {Format(takenPer)}% = 受到的伤害 +{Format(taken)}%（减伤记为 -{Format(taken)}%）",
                    StatAffixContributionKind.Reduction, -taken, 1, "圣者神行承伤");
                reduction.Add(t);
                extraRow.Add(t);
            }
        }

        // 追忆复苏 迈过神域之槛（500203600）：神域内免疫控制类状态和诅咒；神域外 +1 所有祝福层数上限（上限修正在 AdjustBlessingCaps 中）
        bool immune = false;
        if (string.Equals(snapshot.SelectedRevivalAffixId, BeyondDivineThresholdRevivalId, StringComparison.Ordinal))
        {
            if (inside)
            {
                immune = true;
                extraRow.Add(new StatAffixContribution("角色", "追忆复苏 · 迈过神域之槛", "追忆复苏", "复苏词缀", "追忆复苏", "迈过神域之槛",
                    "在神域内时免疫控制类状态和诅咒（计入免疫分组）", StatAffixContributionKind.Extra, 0, 1, "迈过神域之槛"));
            }
            else
            {
                extraRow.Add(new StatAffixContribution("角色", "追忆复苏 · 迈过神域之槛", "追忆复苏", "复苏词缀", "追忆复苏", "迈过神域之槛",
                    "在神域外时 +1 所有祝福层数上限（已计入祝福层数上限行）", StatAffixContributionKind.Extra, 0, 1, "迈过神域之槛"));
            }
        }

        return new OracleTraitEffects(
            HeroId: IncarnationHeroId,
            IsIncarnation: true,
            IsBlasphemer: false,
            GenericExtraContributions: genericExtra,
            ElementExtra: CreateEmptyElementLists(),
            DamageReductionContributions: reduction,
            MoveSpeedContributions: moveSpeed,
            SpeedContributions: speed,
            EnemyErosionTakenPercent: 0,
            EnemyTakenContributions: Array.Empty<StatAffixContribution>(),
            ErosionResistancePenetrationPercent: 0,
            PenetrationContributions: Array.Empty<StatAffixContribution>(),
            ErosionResistancePercent: 0,
            ErosionResistanceCapPercent: 0,
            ImmuneControlAndCurse: immune,
            DesecrationStacks: 0,
            EnemyNearDeathUptimePercent: nearDeathUptime,
            ExtraDamageRowContributions: extraRow);
    }

    // ==================== 渎神 ====================

    private static OracleTraitEffects BuildBlasphemer(HeroTraitSnapshot snapshot, BlessingCaps rawCaps)
    {
        int baseRank = Math.Clamp(snapshot.BaseTraitRank, 1, 5);
        string itemTitle = $"英雄特性 · {snapshot.HeroName} · {snapshot.TraitName}";
        var genericExtra = new List<StatAffixContribution>();
        var extraRow = new List<StatAffixContribution>();
        var elementExtra = CreateEmptyElementLists();
        var enemyTaken = new List<StatAffixContribution>();
        var penetration = new List<StatAffixContribution>();
        var speed = new List<StatAffixContribution>();

        int baseStacks = GameConstants.BaseBlessingMaxStacks;
        int focusBonus = Math.Max(0, rawCaps.Focus - baseStacks);
        int tenacityBonus = Math.Max(0, rawCaps.Tenacity - baseStacks);
        int agilityBonus = Math.Max(0, rawCaps.Agility - baseStacks);
        int convertedPerType = Math.Min(focusBonus, DesecrationCapPerBlessingType)
            + Math.Min(tenacityBonus, DesecrationCapPerBlessingType)
            + Math.Min(agilityBonus, DesecrationCapPerBlessingType);
        int desecrationCap = DesecrationBaseStackCap + convertedPerType;
        int extremeRank = snapshot.RankOf(BlasphemyExtremeId);
        bool allBlessingCapsZero = baseStacks - focusBonus <= 0 && baseStacks - tenacityBonus <= 0 && baseStacks - agilityBonus <= 0;
        if (extremeRank > 0 && allBlessingCapsZero)
        {
            int excess = Math.Max(0, focusBonus - DesecrationCapPerBlessingType)
                + Math.Max(0, tenacityBonus - DesecrationCapPerBlessingType)
                + Math.Max(0, agilityBonus - DesecrationCapPerBlessingType);
            desecrationCap = Math.Min(ExtremeDesecrationStackCap, desecrationCap + excess);
        }
        desecrationCap = Math.Max(0, desecrationCap);
        double desecrationFactor = Math.Pow(1 + DesecrationErosionTakenPerStackPercent / 100.0, desecrationCap);
        double desecrationTakenPercent = (desecrationFactor - 1) * 100.0;
        if (desecrationTakenPercent > 0)
        {
            enemyTaken.Add(new StatAffixContribution("角色", itemTitle, "渎神", "基础", $"Lv.{baseRank}", "亵渎",
                $"每层亵渎额外 +15% 受到的腐蚀伤害（叠乘）；当前亵渎层数上限 {desecrationCap} 层（基础 3 + 祝福上限转化 {convertedPerType}{(extremeRank > 0 && allBlessingCapsZero ? " + 亵渎已极转化" : string.Empty)}，按满层）→ ×1.15^{desecrationCap} = 额外 +{Format(desecrationTakenPercent)}% 受到的腐蚀伤害",
                StatAffixContributionKind.Extra, desecrationTakenPercent, 1, "亵渎承伤"));
        }

        // 基础 Lv2-5：额外 +5%/10%/15%/20% 腐蚀伤害
        double baseErosion = ValueAt(BlasphemerBaseErosionExtra, baseRank);
        if (baseErosion > 0)
        {
            var c = new StatAffixContribution("角色", itemTitle, "渎神", "基础", $"Lv.{baseRank}", "渎神",
                $"额外 +{Format(baseErosion)}% 腐蚀伤害", StatAffixContributionKind.Extra, baseErosion, 1, "渎神腐蚀增伤");
            elementExtra[BasicFlatElements.Erosion].Add(c);
            extraRow.Add(c);
        }
        if (baseRank >= 5)
        {
            extraRow.Add(new StatAffixContribution("角色", itemTitle, "渎神", "基础 · 人造月亮", $"Lv.{baseRank}", "人造月亮",
                "30% 受到的物理伤害转化为腐蚀伤害（防御向伤害转化，不产生输出数值）",
                StatAffixContributionKind.Extra, 0, 1, "机制说明"));
        }

        // 45 污秽洗礼：额外 +5%~25% 腐蚀伤害；击败亵渎目标 6 米内敌人概率爆炸（机制说明）
        int baptismRank = snapshot.RankOf(TaintBaptismId);
        if (baptismRank > 0)
        {
            double erosion = ValueAt(TaintBaptismErosionExtra, baptismRank);
            var c = new StatAffixContribution("角色", itemTitle, "渎神", "45 级", $"Lv.{baptismRank}", "污秽洗礼",
                $"额外 +{Format(erosion)}% 腐蚀伤害", StatAffixContributionKind.Extra, erosion, 1, "污秽洗礼");
            elementExtra[BasicFlatElements.Erosion].Add(c);
            extraRow.Add(c);
            extraRow.Add(new StatAffixContribution("角色", itemTitle, "渎神", "45 级", $"Lv.{baptismRank}", "污秽洗礼 · 机制",
                "亵渎目标 6 米内的敌人被击败时 10%~30% 几率爆炸，对半径 3~5 米内敌人造成被击败敌人最大生命 125% 的真实伤害（击败触发，机制说明）",
                StatAffixContributionKind.Extra, 0, 1, "机制说明"));
        }

        // 60 玷辱孤臣 或 群贤蒙垢
        int disgracedRank = snapshot.RankOf(DisgracedLoneId);
        double erosionRes = 0, erosionResCap = 0;
        double enemyErosionTaken = desecrationTakenPercent;
        if (disgracedRank > 0)
        {
            erosionRes = ValueAt(DisgracedErosionResistance, disgracedRank);
            erosionResCap = ValueAt(DisgracedErosionResistanceCap, disgracedRank);
            extraRow.Add(new StatAffixContribution("角色", itemTitle, "渎神", "60 级", $"Lv.{disgracedRank}", "玷辱孤臣",
                $"+{Format(erosionRes)}% 腐蚀抗性、+{Format(erosionResCap)}% 腐蚀抗性上限（已计入抗性行）；亵渎只能影响劲敌（机制说明）",
                StatAffixContributionKind.Percent, erosionRes, 1, "玷辱孤臣"));
            // 弃子：亵渎目标 6 米内不存在其他敌人时，目标额外 +10% 受到的腐蚀伤害（配置项「周围敌人数量 ≤ 1」）
            if (snapshot.NearbyEnemyCount <= 1)
            {
                enemyErosionTaken += SacrificialPawnErosionTakenPercent;
                enemyTaken.Add(new StatAffixContribution("角色", itemTitle, "渎神", "60 级", $"Lv.{disgracedRank}", "弃子",
                    $"亵渎目标 6 米内无其他敌人（周围敌人数量 {snapshot.NearbyEnemyCount}）→ 目标获得弃子：额外 +{Format(SacrificialPawnErosionTakenPercent)}% 受到的腐蚀伤害（弃子额外 -10% 造成伤害与视为控制类状态仅说明）",
                    StatAffixContributionKind.Extra, SacrificialPawnErosionTakenPercent, 1, "弃子承伤"));
            }
        }

        int sagesRank = snapshot.RankOf(SagesDisgracedId);
        if (sagesRank > 0)
        {
            double speedValue = ValueAt(SagesSpeedExtra, sagesRank);
            var c = new StatAffixContribution("角色", itemTitle, "渎神", "60 级", $"Lv.{sagesRank}", "群贤蒙垢",
                $"对亵渎目标造成伤害时 +{Format(speedValue)}% 攻击和施法速度（持续 5 秒，不可叠加，按常驻）",
                StatAffixContributionKind.Extra, speedValue, 1, "群贤蒙垢速度");
            speed.Add(c);
            extraRow.Add(c);
            extraRow.Add(new StatAffixContribution("角色", itemTitle, "渎神", "60 级", $"Lv.{sagesRank}", "群贤蒙垢 · 机制",
                "亵渎目标 6 米内的劲敌也会受到亵渎（上限 2 个）；击败亵渎目标时立即回复 5%~9% 最大生命、护盾和魔力（击败触发，机制说明）",
                StatAffixContributionKind.Extra, 0, 1, "机制说明"));
        }

        // 75 堕落之始 或 亵渎已极
        int fallRank = snapshot.RankOf(FallOriginId);
        if (fallRank > 0)
        {
            double trueDamage = fallRank switch { 1 => 6, 2 => 8, 3 => 10, 4 => 12, _ => 15 };
            extraRow.Add(new StatAffixContribution("角色", itemTitle, "渎神", "75 级", $"Lv.{fallRank}", "堕落之始 · 机制",
                $"对劲敌首次施加亵渎时对其造成 {Format(trueDamage)}% 最大生命的真实伤害（首次施加触发，机制说明）",
                StatAffixContributionKind.Extra, 0, 1, "机制说明"));
            penetration.Add(new StatAffixContribution("角色", itemTitle, "渎神", "75 级", $"Lv.{fallRank}", "如山罪愆",
                $"亵渎目标拥有控制类状态时获得如山罪愆（腐蚀抗性降低 {Format(MountainOfSinsErosionResistancePenaltyPercent)}%）→ 计入腐蚀抗性穿透 +{Format(MountainOfSinsErosionResistancePenaltyPercent)}%",
                StatAffixContributionKind.Percent, MountainOfSinsErosionResistancePenaltyPercent, 1, "如山罪愆穿透"));
        }

        if (extremeRank > 0)
        {
            extraRow.Add(new StatAffixContribution("角色", itemTitle, "渎神", "75 级", $"Lv.{extremeRank}", "亵渎已极 · 机制",
                $"所有祝福层数上限均为 0 时，再次提高祝福层数上限的词缀效果转为提高亵渎层数上限（最多 25 层）；当前亵渎层数上限 {desecrationCap} 层",
                StatAffixContributionKind.Extra, 0, 1, "机制说明"));
            int steps = (int)Math.Floor(Math.Max(0, snapshot.EnemyMissingLifePercent) / ExtremeEnemyMissingLifeStepPercent);
            if (steps > 0)
            {
                double per = ValueAt(ExtremeErosionTakenPerStep, extremeRank);
                double extra = steps * per;
                enemyErosionTaken += extra;
                enemyTaken.Add(new StatAffixContribution("角色", itemTitle, "渎神", "75 级", $"Lv.{extremeRank}", "亵渎已极",
                    $"亵渎额外基础效果：目标每损失 5% 生命额外 +{Format(per)}% 受到的腐蚀伤害；目标已损生命 {Format(snapshot.EnemyMissingLifePercent)}% → {steps} 档 × {Format(per)}% = +{Format(extra)}%",
                    StatAffixContributionKind.Extra, extra, 1, "亵渎已极承伤"));
            }
        }

        // 追忆复苏 倒置神龛（500203700）：拥有亵渎时额外 +50% 腐蚀伤害（自身同时受到亵渎的承伤副作用仅说明）
        if (string.Equals(snapshot.SelectedRevivalAffixId, InvertedShrineRevivalId, StringComparison.Ordinal))
        {
            var c = new StatAffixContribution("角色", "追忆复苏 · 倒置神龛", "追忆复苏", "复苏词缀", "追忆复苏", "倒置神龛",
                $"对敌人施加亵渎时同时对自己施加亵渎；拥有亵渎时额外 +{Format(InvertedShrineErosionExtraPercent)}% 腐蚀伤害",
                StatAffixContributionKind.Extra, InvertedShrineErosionExtraPercent, 1, "倒置神龛");
            elementExtra[BasicFlatElements.Erosion].Add(c);
            extraRow.Add(c);
            extraRow.Add(new StatAffixContribution("角色", "追忆复苏 · 倒置神龛", "追忆复苏", "复苏词缀", "追忆复苏", "倒置神龛 · 机制",
                "对自己施加亵渎（自身承受额外腐蚀伤害，防御向副作用，不产生输出数值）",
                StatAffixContributionKind.Extra, 0, 1, "机制说明"));
        }

        return new OracleTraitEffects(
            HeroId: BlasphemerHeroId,
            IsIncarnation: false,
            IsBlasphemer: true,
            GenericExtraContributions: genericExtra,
            ElementExtra: elementExtra,
            DamageReductionContributions: Array.Empty<StatAffixContribution>(),
            MoveSpeedContributions: Array.Empty<StatAffixContribution>(),
            SpeedContributions: speed,
            EnemyErosionTakenPercent: enemyErosionTaken,
            EnemyTakenContributions: enemyTaken,
            ErosionResistancePenetrationPercent: penetration.Count > 0 ? MountainOfSinsErosionResistancePenaltyPercent : 0,
            PenetrationContributions: penetration,
            ErosionResistancePercent: erosionRes,
            ErosionResistanceCapPercent: erosionResCap,
            ImmuneControlAndCurse: false,
            DesecrationStacks: desecrationCap,
            EnemyNearDeathUptimePercent: 0,
            ExtraDamageRowContributions: extraRow);
    }

    private static List<StatAffixContribution>[] CreateEmptyElementLists()
        => Enumerable.Range(0, BasicFlatElements.Count).Select(_ => new List<StatAffixContribution>()).ToArray();

    private static double ValueAt(double[] table, int rank)
        => table[Math.Clamp(rank, 1, table.Length) - 1];

    private static string Format(double value)
        => value.ToString(value % 1 == 0 ? "0" : "0.##", CultureInfo.InvariantCulture);
}
