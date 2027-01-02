using System.Globalization;
using TorchlightBuild.Core.Calculation;

namespace TorchlightBuild.Core.Heroes;

/// <summary>
/// 时空见证者·尤加「最终之人」（<c>The_Ultimate_One</c>）特性效果快照：
/// 1320012 / 1320013 / 1320025 的属性行贡献，其余节点以明细说明登记（发条核心 / 追迹冰矢专属机制由
/// <see cref="Calculation.HomingFrostBolt"/> 结算，哨卫上限转纠缠上限由 <see cref="Calculation.TangleResolver"/> 结算）。
/// </summary>
public sealed record UltimateOneTraitEffects(
    string HeroId,
    IReadOnlyList<StatAffixContribution> CooldownRecoveryContributions,
    IReadOnlyList<StatAffixContribution> SkillEffectDurationContributions,
    IReadOnlyList<StatAffixContribution> MoveSpeedContributions,
    IReadOnlyList<StatAffixContribution> SummaryContributions,
    bool IsBaseLv5);

/// <summary>
/// 最终之人（The_Ultimate_One）特性数值与规则引擎（纯 Core）。
/// <para>
/// 口径：
/// ①发条核心额外伤害（基础特性「对冷却回复速度或者技能效果持续时间加成的 100%~180% 作用于发条核心额外伤害，上限 36%~48%」）、
/// 追迹冰矢冰矢数量 / 冰结效果、静滞天穹 / 诸我之我覆盖率与召还次数 / 召还伤害（1320011 / 1320021）由 <see cref="HomingFrostBolt"/> 结算；
/// ②1320012「我与命运一同降临」+7%~28% 冷却回复速度、1320013「我与诸我的会晤」+7%~28% 技能效果持续时间计入对应属性行（同时被发条核心转换读取）；
/// ③1320025「我何须亲自动手」-30% 移动速度计入移动速度行；诸我之我期间 +7%~27% 发条核心伤害由 HomingFrostBolt 按诸我之我覆盖率折算；
/// ④1320024「我即所有时间的尺度」诸我之我冷却回复速度改为延长冷却、持续时间延长按 200% 作用、每 +2% 冷却回复速度提高其效果（上限 100%~160%）由 HomingFrostBolt 折算；
/// ⑤基础 Lv.5 人造月亮「每拥有 +1 哨卫数量上限，+1 纠缠数量上限 / 额外 +20% 发条核心伤害」分别由 TangleResolver 与 HomingFrostBolt 折算；
/// ⑥1320022 奴役之索 / 1320023 统摄 / 1320031 静滞天穹延迟结算 / 1320032 集权等无法从现有计算行取值的行登记为明细说明（不产生数值）。
/// </para>
/// </summary>
public static class UltimateOneTraitCalculator
{
    public const string HeroId = "The_Ultimate_One";
    public const string BaseTraitId = "1320001";
    public const string GraspId = "1320011";          // 我的掌中之物
    public const string FateId = "1320012";           // 我与命运一同降临
    public const string SelvesMeetingId = "1320013";  // 我与诸我的会晤
    public const string NoHideId = "1320021";         // 我会让你无处可藏
    public const string CausalThreadsId = "1320022";  // 我将收拢因果之线
    public const string AllObeyId = "1320023";        // 我要万物服从于我
    public const string TimeScaleId = "1320024";      // 我即所有时间的尺度
    public const string NoHandsId = "1320025";        // 我何须亲自动手
    public const string NotDoomsdayId = "1320031";    // 我看今日不是末日
    public const string RewardId = "1320032";         // 我来收取我的报偿
    public const string UniversalYugaRevivalId = "500204800"; // 追忆复苏：+1 全宇宙尤加存在上限

    private static readonly double[] FateCooldownRecovery = { 0, 7, 14, 21, 28 };
    private static readonly double[] SelvesMeetingDuration = { 0, 7, 14, 21, 28 };
    private static readonly double[] GraspReturnDamage = { 0, 7, 14, 21, 28 };
    private static readonly double[] NoHandsClockDamage = { 7, 12, 17, 22, 27 };
    public const double NoHandsMoveSpeedPenaltyPercent = -30.0;
    private static readonly double[] TimeScaleEffectPerTwoCdr = { 5, 6, 6.5, 7, 8 };
    private static readonly double[] TimeScaleEffectCap = { 100, 115, 130, 145, 160 };
    public const double TimeScaleDurationEffectPercent = 200.0;
    public const double SentryToTangleRate = 1.0;
    public const double SentryToClockDamagePerPoint = 20.0;

    public static bool IsUltimateOne(HeroTraitSnapshot? snapshot)
        => snapshot is not null && string.Equals(snapshot.HeroId, HeroId, StringComparison.Ordinal);

    public static double NoHandsClockDamageAt(int rank) => ValueAt(NoHandsClockDamage, rank);

    public static double TimeScaleEffectPercentAt(int rank, double cooldownRecoveryPercent)
    {
        if (rank <= 0) return 0;
        int steps = (int)Math.Floor(Math.Max(0, cooldownRecoveryPercent) / 2.0);
        return Math.Min(ValueAt(TimeScaleEffectCap, rank), steps * ValueAt(TimeScaleEffectPerTwoCdr, rank));
    }

    /// <summary>构建最终之人特性效果；非最终之人或未选基础特性返回 <c>null</c>。</summary>
    public static UltimateOneTraitEffects? BuildEffects(HeroTraitSnapshot? snapshot)
    {
        if (snapshot is null || snapshot.BaseTraitRank <= 0 || !IsUltimateOne(snapshot)) return null;
        int baseRank = Math.Clamp(snapshot.BaseTraitRank, 1, 5);
        string itemTitle = $"英雄特性 · {snapshot.HeroName} · {snapshot.TraitName}";
        var cooldown = new List<StatAffixContribution>();
        var duration = new List<StatAffixContribution>();
        var moveSpeed = new List<StatAffixContribution>();
        var summary = new List<StatAffixContribution>();

        void Note(string slot, string tier, string name, string text, string label)
            => summary.Add(new StatAffixContribution("角色", itemTitle, "最终之人", slot, tier, name, text, StatAffixContributionKind.Extra, 0, 1, label));

        // 基础特性 1320001：发条核心转换 / 非核心技能无法纠缠化或法术迸发 / 人造月亮（数值由 HomingFrostBolt / TangleResolver 结算）
        Note("基础", $"Lv.{baseRank}", "我即最终之人",
            $"对冷却回复速度或技能效果持续时间加成的 {Format(100 * (0.8 + 0.2 * baseRank))}% 作用于发条核心额外伤害（上限 {Format(33 + 3 * baseRank)}%）；非核心技能无法纠缠化或激活法术迸发；可纠缠化核心主动法术技能获得发条核心辅助（替代第 2 辅助槽）",
            "机制说明");
        if (baseRank >= 5)
        {
            Note("基础 · 人造月亮", $"Lv.{baseRank}", "人造月亮",
                "每拥有 +1 哨卫数量上限：+1 纠缠数量上限（计入纠缠数量上限行）、额外 +20% 发条核心伤害（计入发条核心额外伤害）",
                "人造月亮");
        }

        // 45 级三选一
        int graspRank = snapshot.RankOf(GraspId);
        if (graspRank > 0)
        {
            double value = ValueAt(GraspReturnDamage, graspRank);
            Note("45 级", $"Lv.{graspRank}", "我的掌中之物",
                value > 0
                    ? $"召还的投射物额外 +{Format(value)}% 伤害（仅作用于追迹冰矢召还投射物）"
                    : "召还的投射物额外 +0% 伤害（Lv.1 无额外伤害）",
                "我的掌中之物");
        }

        int fateRank = snapshot.RankOf(FateId);
        if (fateRank > 0)
        {
            double value = ValueAt(FateCooldownRecovery, fateRank);
            if (value > 0)
            {
                var c = new StatAffixContribution("角色", itemTitle, "最终之人", "45 级", $"Lv.{fateRank}", "我与命运一同降临",
                    $"+{Format(value)}% 冷却回复速度", StatAffixContributionKind.Percent, value, 1, "我与命运一同降临");
                cooldown.Add(c);
                summary.Add(c);
            }
            else
            {
                Note("45 级", $"Lv.{fateRank}", "我与命运一同降临", "+0% 冷却回复速度（Lv.1 无额外冷却回复速度）", "我与命运一同降临");
            }
        }

        int meetingRank = snapshot.RankOf(SelvesMeetingId);
        if (meetingRank > 0)
        {
            double value = ValueAt(SelvesMeetingDuration, meetingRank);
            if (value > 0)
            {
                var c = new StatAffixContribution("角色", itemTitle, "最终之人", "45 级", $"Lv.{meetingRank}", "我与诸我的会晤",
                    $"+{Format(value)}% 技能效果持续时间", StatAffixContributionKind.Percent, value, 1, "我与诸我的会晤");
                duration.Add(c);
                summary.Add(c);
            }
            else
            {
                Note("45 级", $"Lv.{meetingRank}", "我与诸我的会晤", "+0% 技能效果持续时间（Lv.1 无额外持续时间）", "我与诸我的会晤");
            }
        }

        // 60 级五选一
        int noHideRank = snapshot.RankOf(NoHideId);
        if (noHideRank > 0)
        {
            Note("60 级", $"Lv.{noHideRank}", "我会让你无处可藏",
                $"静滞天穹持续期间额外 -50% 发条核心施法速度；召还投射物追踪静滞天穹内敌人；被发条核心辅助的技能每 +1 弹射次数 +1 最大召还次数（上限 +2）；每 +1 穿透次数额外 +{Format(30 + 3 * noHideRank)}% 召还投射物伤害（上限 +{Format(4 * (30 + 3 * noHideRank))}%）（追迹冰矢召还模型已计入）",
                "我会让你无处可藏");
        }

        int causalRank = snapshot.RankOf(CausalThreadsId);
        if (causalRank > 0)
        {
            string transfer = causalRank switch { 1 => "10%", 2 => "13%", 3 => "15%", 4 => "16%", _ => "18%" };
            Note("60 级", $"Lv.{causalRank}", "我将收拢因果之线",
                $"+2 奴役之索最大链接数量；链接数越低于上限冷却减少最多额外 +60%、传递伤害最多额外 +500%；奴役之索传递伤害比例提高至 {transfer}（奴役之索 / 至高降临机制，仅说明）",
                "我将收拢因果之线");
        }

        int obeyRank = snapshot.RankOf(AllObeyId);
        if (obeyRank > 0)
        {
            int stacks = obeyRank switch { 1 => 20, 2 => 24, 3 => 28, 4 => 32, _ => 36 };
            int gain = obeyRank <= 2 ? 1 : 2;
            Note("60 级", $"Lv.{obeyRank}", "我要万物服从于我",
                $"击败奴役之索链接中的敌人或击中链接中的劲敌时获得 {gain} 层统摄（上限 {stacks} 层）；至少 16 层统摄时至高降临对周围 15 米敌人施加绝对统治权（统摄层数 / 绝对统治权机制，仅说明）",
                "我要万物服从于我");
        }

        int timeScaleRank = snapshot.RankOf(TimeScaleId);
        if (timeScaleRank > 0)
        {
            Note("60 级", $"Lv.{timeScaleRank}", "我即所有时间的尺度",
                $"对冷却回复速度的加成与额外加成改为延长诸我之我冷却时间；诸我之我每拥有 +2% 冷却回复速度，其效果 +{Format(ValueAt(TimeScaleEffectPerTwoCdr, timeScaleRank))}%（上限 +{Format(ValueAt(TimeScaleEffectCap, timeScaleRank))}%）；持续时间延长以 200% 作用于诸我之我持续时间（已计入追迹冰矢诸我之我覆盖率 / 效果）",
                "我即所有时间的尺度");
        }

        int noHandsRank = snapshot.RankOf(NoHandsId);
        if (noHandsRank > 0)
        {
            double clockDamage = ValueAt(NoHandsClockDamage, noHandsRank);
            var move = new StatAffixContribution("角色", itemTitle, "最终之人", "60 级", $"Lv.{noHandsRank}", "我何须亲自动手",
                $"-{Format(Math.Abs(NoHandsMoveSpeedPenaltyPercent))}% 移动速度；诸我之我持续期间及结束后 4 秒内额外 +{Format(clockDamage)}% 发条核心伤害（按诸我之我覆盖率折算）",
                StatAffixContributionKind.Percent, NoHandsMoveSpeedPenaltyPercent, 1, "我何须亲自动手");
            moveSpeed.Add(move);
            summary.Add(move);
            Note("60 级", $"Lv.{noHandsRank}", "我何须亲自动手 · 机制",
                "诸我之我持续期间及结束后 4 秒内自动召唤发条核心（间隔 0.1 秒）；击败敌人时回复最大生命、护盾和魔力（机制说明，不产生数值）",
                "机制说明");
        }

        // 75 级二选一
        int doomRank = snapshot.RankOf(NotDoomsdayId);
        if (doomRank > 0)
        {
            double deferred = doomRank switch { 1 => 70, 2 => 65, 3 => 60, 4 => 55, _ => 50 };
            double rewindCd = doomRank switch { 1 => 20, 2 => 19, 3 => 18, 4 => 17, _ => 16 };
            Note("75 级", $"Lv.{doomRank}", "我看今日不是末日",
                $"静滞天穹持续期间受到击中伤害的 70% 延迟 4 秒后按该伤害的 {Format(deferred)}% 结算；受到巨额伤害时发条核心发动时空倒转（冷却 {Format(rewindCd)} 秒）（防御向触发机制，仅说明）",
                "我看今日不是末日");
        }

        int rewardRank = snapshot.RankOf(RewardId);
        if (rewardRank > 0)
        {
            int stacks = rewardRank switch { 1 => 30, 2 => 36, 3 => 42, 4 => 48, _ => 54 };
            int gain = rewardRank <= 2 ? 1 : 2;
            Note("75 级", $"Lv.{rewardRank}", "我来收取我的报偿",
                $"投射物在召还时获得 {gain} 层集权（上限 {stacks} 层）；至少 20 层集权时召还使静滞天穹持续时间延长 1 秒（间隔 0.5 秒）（集权层数机制，仅说明）",
                "我来收取我的报偿");
        }

        // 追忆复苏「+1 全宇宙尤加存在上限」：额外特性点与第四个特性满级由 HeroTraitSelection / BuildState.TraitRankFor 结算
        if (string.Equals(snapshot.SelectedRevivalAffixId, UniversalYugaRevivalId, StringComparison.Ordinal))
        {
            Note("追忆复苏", "复苏词缀", "+1 全宇宙尤加存在上限",
                "追忆复苏：额外支配第四个英雄特性且该特性直接满级（已计入特性点上限与第 4 个特性等级）",
                "追忆复苏");
        }

        return new UltimateOneTraitEffects(
            HeroId,
            cooldown,
            duration,
            moveSpeed,
            summary,
            IsBaseLv5: baseRank >= 5);
    }

    private static double ValueAt(double[] table, int rank)
        => table[Math.Clamp(rank, 1, table.Length) - 1];

    private static string Format(double value)
        => value.ToString(value % 1 == 0 ? "0" : "0.##", CultureInfo.InvariantCulture);
}
