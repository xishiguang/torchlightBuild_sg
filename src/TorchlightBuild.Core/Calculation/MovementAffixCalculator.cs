using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 移动类词缀（静止时 / 开始移动时 / 移动时 / 每移动）的一次性计算结果（2027-01-01 需求）。
/// 用户口径：只要配置页勾选「停止移动」或「正在移动」即视为对应触发类词缀生效，不再计入移动距离 / 触发间隔条件。
/// </summary>
public sealed record MovementAffixEffects(
    bool AimActive,
    int AimLevel,
    double AimExtraDamagePercent,
    double AimExtraAilmentPercent,
    double AimSpeedPenaltyPercent,
    double AimDamageFactor,
    double AimAilmentFactor,
    IReadOnlyList<StatAffixContribution> SpeedContributions,
    IReadOnlyList<StatAffixContribution> DamageContributions,
    IReadOnlyList<StatAffixContribution> AilmentContributions,
    bool BriskWindActive,
    int BriskWindLevel,
    double BriskWindEvasion,
    IReadOnlyList<StatAffixContribution> EvasionContributions,
    double BriskWindMoveSpeedPercent,
    IReadOnlyList<StatAffixContribution> MoveSpeedContributions,
    bool StoneskinActive,
    int StoneskinLevel,
    double StoneskinAbsorbPercent,
    int StoneskinAbsorbPool,
    double StoneskinHitTakenFactor,
    int MovingDeflectionStacks,
    double MovingShieldRecoverPercent,
    IReadOnlyList<StatAffixContribution> ShieldRecoverContributions)
{
    public static MovementAffixEffects None { get; } = new(
        false, 0, 0, 0, 0, 1, 1,
        Array.Empty<StatAffixContribution>(), Array.Empty<StatAffixContribution>(), Array.Empty<StatAffixContribution>(),
        false, 0, 0, Array.Empty<StatAffixContribution>(), 0, Array.Empty<StatAffixContribution>(),
        false, 0, 0, 0, 1, 0, 0, Array.Empty<StatAffixContribution>());

    public bool HasAny => AimActive || BriskWindActive || StoneskinActive || MovingDeflectionStacks > 0 || MovingShieldRecoverPercent > 0;
}

/// <summary>
/// 移动类词缀计算器（纯函数）：
/// <list type="bullet">
///   <item>静止时触发瞄准（Aim）：按触发等级读取瞄准技能文本 → 投射物和射线技能额外 +X% 伤害与异常伤害、-16% 攻击和施法速度。</item>
///   <item>开始移动时触发迅疾之风（Brisk_Wind）：按触发等级读取技能文本 → +N 闪避值、+8% 移动速度（上限 3 层，按满层计）。</item>
///   <item>移动时触发石肤术（Stoneskin）：按触发等级读取技能文本 → 吸收 70% 受到的伤害（按承伤系数 ×0.30 折算）。</item>
///   <item>每移动 4 米，获得 1 层偏斜：勾选「正在移动」时直接获得 1 层偏斜（忽略移动距离）。</item>
///   <item>移动时，每秒回复 5% 护盾：勾选「正在移动」时计入护盾回复。</item>
/// </list>
/// 触发等级为区间（如 (23-30) 级）时取上限；超过技能数据最高等级（主动技能 21 级）时按最高等级文本取值。
/// </summary>
public static class MovementAffixCalculator
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    // 「静止时， 触发 (23-30) 级瞄准」/「静止时， 触发 30 级瞄准」
    private static readonly Regex TriggerLevelPattern = new(
        @"(?:\(|（)?\s*(?<lo>\d+)\s*[-~–—]\s*(?<hi>\d+)\s*(?:\)|）)?\s*级",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex TriggerFixedLevelPattern = new(
        @"触发\s*(?<lv>\d+)\s*级",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「每移动 4 米，获得 1 层偏斜」
    private static readonly Regex MovingDeflectionRegex = new(
        @"每移动\s*\d+(?:\.\d+)?\s*米[，,\s]*获得\s*(?<n>\d+)\s*层偏斜",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「移动时，每秒回复 5% 护盾」
    private static readonly Regex MovingShieldRecoverRegex = new(
        @"移动时[，,\s]*每秒回复\s*(?<n>\d+(?:\.\d+)?)\s*%\s*护盾",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex AimDamageRegex = new(
        @"投射物和射线技能额外\s*\+\s*(?<n>\d+(?:\.\d+)?)\s*%\s*伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex AimAilmentRegex = new(
        @"投射物和射线技能额外\s*\+\s*(?<n>\d+(?:\.\d+)?)\s*%\s*异常伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex AimSpeedPenaltyRegex = new(
        @"-\s*(?<n>\d+(?:\.\d+)?)\s*%\s*攻击和施法速度",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex BriskWindEvasionRegex = new(
        @"\+\s*(?<n>\d+(?:\.\d+)?)\s*闪避值",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex BriskWindMoveSpeedRegex = new(
        @"\+\s*(?<n>\d+(?:\.\d+)?)\s*%\s*移动速度",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex BriskWindStackCapRegex = new(
        @"上限\s*(?<n>\d+)\s*层",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 技能文本实际写法为「吸收 吸收70%受到的伤害」，允许重复的「吸收」前缀。
    private static readonly Regex StoneskinAbsorbRegex = new(
        @"吸收\s*(?:吸收\s*)?(?<n>\d+(?:\.\d+)?)\s*%\s*受到的伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex StoneskinPoolRegex = new(
        @"共吸收\s*(?<n>\d+)\s*点伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    public static MovementAffixEffects Evaluate(BuildAffixList? list, bool isStationary, bool isMoving, Skill? selectedSkill)
    {
        if (list is null || (!isStationary && !isMoving))
        {
            return MovementAffixEffects.None;
        }

        AffixStatCalculator.SegmentItem[] segments = AffixStatCalculator.MaterializeSegments(list);

        // ---------- 静止时触发瞄准 ----------
        int aimLevel = 0;
        var aimItems = new List<AffixStatCalculator.SegmentItem>();
        // ---------- 开始移动时触发迅疾之风 ----------
        int briskLevel = 0;
        var briskItems = new List<AffixStatCalculator.SegmentItem>();
        // ---------- 移动时触发石肤术 ----------
        int stoneskinLevel = 0;
        var stoneskinItems = new List<AffixStatCalculator.SegmentItem>();
        // ---------- 每移动 N 米获得偏斜 / 移动时每秒回复护盾 ----------
        int movingDeflection = 0;
        double movingShieldRecoverPct = 0;
        var shieldRecoverItems = new List<(AffixStatCalculator.SegmentItem Item, double Value)>();

        foreach (AffixStatCalculator.SegmentItem item in segments)
        {
            string seg = item.Segment;
            if (isStationary && seg.Contains("瞄准", StringComparison.Ordinal) && seg.Contains("静止时", StringComparison.Ordinal))
            {
                int lv = ReadTriggerLevel(seg, "瞄准");
                if (lv > 0)
                {
                    aimLevel = Math.Max(aimLevel, lv);
                    aimItems.Add(item);
                }
            }

            if (isMoving && seg.Contains("迅疾之风", StringComparison.Ordinal) && seg.Contains("开始移动时", StringComparison.Ordinal))
            {
                int lv = ReadTriggerLevel(seg, "迅疾之风");
                if (lv > 0)
                {
                    briskLevel = Math.Max(briskLevel, lv);
                    briskItems.Add(item);
                }
            }

            if (isMoving && seg.Contains("石肤术", StringComparison.Ordinal) && seg.Contains("移动时", StringComparison.Ordinal))
            {
                int lv = ReadTriggerLevel(seg, "石肤术");
                if (lv > 0)
                {
                    stoneskinLevel = Math.Max(stoneskinLevel, lv);
                    stoneskinItems.Add(item);
                }
            }

            if (isMoving && seg.Contains("偏斜", StringComparison.Ordinal) && seg.Contains("每移动", StringComparison.Ordinal))
            {
                foreach (Match m in MovingDeflectionRegex.Matches(seg))
                {
                    if (int.TryParse(m.Groups["n"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n > 0)
                    {
                        movingDeflection += n;
                    }
                }
            }

            if (isMoving && seg.Contains("护盾", StringComparison.Ordinal) && seg.Contains("移动时", StringComparison.Ordinal))
            {
                foreach (Match m in MovingShieldRecoverRegex.Matches(seg))
                {
                    if (double.TryParse(m.Groups["n"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && v > 0)
                    {
                        movingShieldRecoverPct += v;
                        shieldRecoverItems.Add((item, v));
                    }
                }
            }
        }

        bool projOrBeam = selectedSkill is not null && (selectedSkill.HasTag("投射物") || selectedSkill.HasTag("射线"));

        // ---------- 瞄准（Aim）文本解析 ----------
        double aimDamagePct = 0, aimAilmentPct = 0, aimSpeedPenaltyPct = 0;
        var speedContribs = new List<StatAffixContribution>();
        var damageContribs = new List<StatAffixContribution>();
        var ailmentContribs = new List<StatAffixContribution>();
        bool aimActive = aimLevel > 0;
        if (aimActive)
        {
            Skill? aimSkill = SkillDatabase.Default.Find("Aim");
            if (aimSkill is not null)
            {
                string text = aimSkill.TextAt(aimLevel);
                Match dm = AimDamageRegex.Match(text);
                if (dm.Success) aimDamagePct = ParseDouble(dm.Groups["n"].Value);
                Match am = AimAilmentRegex.Match(text);
                if (am.Success) aimAilmentPct = ParseDouble(am.Groups["n"].Value);
                Match sm = AimSpeedPenaltyRegex.Match(text);
                if (sm.Success) aimSpeedPenaltyPct = ParseDouble(sm.Groups["n"].Value);
            }

            foreach (AffixStatCalculator.SegmentItem item in aimItems)
            {
                if (aimSpeedPenaltyPct > 0)
                {
                    speedContribs.Add(new StatAffixContribution(
                        item.Group.SourceTab, item.Group.ItemTitle, item.Group.SourceBadge, item.Line.SlotLabel, item.Line.TierBadge,
                        item.Line.Name, item.Line.Text, StatAffixContributionKind.Percent, -aimSpeedPenaltyPct * item.StackScale, item.Mult,
                        $"瞄准 Lv.{aimLevel} 亢奋"));
                }

                if (projOrBeam && aimDamagePct > 0)
                {
                    damageContribs.Add(new StatAffixContribution(
                        item.Group.SourceTab, item.Group.ItemTitle, item.Group.SourceBadge, item.Line.SlotLabel, item.Line.TierBadge,
                        item.Line.Name, item.Line.Text, StatAffixContributionKind.Extra, aimDamagePct * item.StackScale, item.Mult,
                        $"瞄准 Lv.{aimLevel} 亢奋"));
                }

                if (projOrBeam && aimAilmentPct > 0)
                {
                    ailmentContribs.Add(new StatAffixContribution(
                        item.Group.SourceTab, item.Group.ItemTitle, item.Group.SourceBadge, item.Line.SlotLabel, item.Line.TierBadge,
                        item.Line.Name, item.Line.Text, StatAffixContributionKind.Extra, aimAilmentPct * item.StackScale, item.Mult,
                        $"瞄准 Lv.{aimLevel} 亢奋"));
                }
            }
        }

        double aimDamageFactor = projOrBeam && aimActive && aimDamagePct > 0 ? 1 + aimDamagePct / 100.0 : 1.0;
        double aimAilmentFactor = projOrBeam && aimActive && aimAilmentPct > 0 ? 1 + aimAilmentPct / 100.0 : 1.0;

        // ---------- 迅疾之风（Brisk_Wind）文本解析 ----------
        double briskEvasion = 0, briskMoveSpeedPct = 0;
        int briskStacks = 0;
        var evasionContribs = new List<StatAffixContribution>();
        var moveSpeedContribs = new List<StatAffixContribution>();
        bool briskActive = briskLevel > 0;
        if (briskActive)
        {
            Skill? briskSkill = SkillDatabase.Default.Find("Brisk_Wind");
            if (briskSkill is not null)
            {
                string text = briskSkill.TextAt(briskLevel);
                Match em = BriskWindEvasionRegex.Match(text);
                if (em.Success) briskEvasion = ParseDouble(em.Groups["n"].Value);
                Match mm = BriskWindMoveSpeedRegex.Match(text);
                if (mm.Success) briskMoveSpeedPct = ParseDouble(mm.Groups["n"].Value);
                Match cm = BriskWindStackCapRegex.Match(text);
                if (cm.Success && int.TryParse(cm.Groups["n"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int cap) && cap > 0)
                {
                    briskStacks = cap;
                }
            }

            double moveSpeedTotal = briskMoveSpeedPct * briskStacks;
            foreach (AffixStatCalculator.SegmentItem item in briskItems)
            {
                if (briskEvasion > 0)
                {
                    evasionContribs.Add(new StatAffixContribution(
                        item.Group.SourceTab, item.Group.ItemTitle, item.Group.SourceBadge, item.Line.SlotLabel, item.Line.TierBadge,
                        item.Line.Name, item.Line.Text, StatAffixContributionKind.Flat, briskEvasion * item.StackScale, item.Mult,
                        $"迅疾之风 Lv.{briskLevel}"));
                }

                if (moveSpeedTotal > 0)
                {
                    moveSpeedContribs.Add(new StatAffixContribution(
                        item.Group.SourceTab, item.Group.ItemTitle, item.Group.SourceBadge, item.Line.SlotLabel, item.Line.TierBadge,
                        item.Line.Name, item.Line.Text, StatAffixContributionKind.Percent, moveSpeedTotal * item.StackScale, item.Mult,
                        $"迅疾之风 Lv.{briskLevel} 增益满 {briskStacks} 层"));
                }
            }
        }

        // ---------- 石肤术（Stoneskin）文本解析 ----------
        double stoneskinAbsorbPct = 0;
        int stoneskinPool = 0;
        bool stoneskinActive = stoneskinLevel > 0;
        if (stoneskinActive)
        {
            Skill? stoneskinSkill = SkillDatabase.Default.Find("Stoneskin");
            if (stoneskinSkill is not null)
            {
                string text = stoneskinSkill.TextAt(stoneskinLevel);
                Match am = StoneskinAbsorbRegex.Match(text);
                if (am.Success) stoneskinAbsorbPct = ParseDouble(am.Groups["n"].Value);
                Match pm = StoneskinPoolRegex.Match(text);
                if (pm.Success && int.TryParse(pm.Groups["n"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int pool))
                {
                    stoneskinPool = pool;
                }
            }
        }

        double stoneskinHitTakenFactor = stoneskinActive && stoneskinAbsorbPct > 0
            ? Math.Max(0, 1 - stoneskinAbsorbPct / 100.0)
            : 1.0;

        var shieldRecoverContribs = new List<StatAffixContribution>();
        foreach ((AffixStatCalculator.SegmentItem item, double value) in shieldRecoverItems)
        {
            shieldRecoverContribs.Add(new StatAffixContribution(
                item.Group.SourceTab, item.Group.ItemTitle, item.Group.SourceBadge, item.Line.SlotLabel, item.Line.TierBadge,
                item.Line.Name, item.Line.Text, StatAffixContributionKind.Percent, value * item.StackScale, item.Mult,
                "移动时护盾回复"));
        }

        return new MovementAffixEffects(
            aimActive, aimLevel, aimDamagePct, aimAilmentPct, aimSpeedPenaltyPct,
            aimDamageFactor, aimAilmentFactor, speedContribs, damageContribs, ailmentContribs,
            briskActive, briskLevel, briskEvasion, evasionContribs, briskMoveSpeedPct * briskStacks, moveSpeedContribs,
            stoneskinActive, stoneskinLevel, stoneskinAbsorbPct, stoneskinPool, stoneskinHitTakenFactor,
            movingDeflection, movingShieldRecoverPct, shieldRecoverContribs);
    }

    private static int ReadTriggerLevel(string segment, string skillName)
    {
        int nameIndex = segment.IndexOf(skillName, StringComparison.Ordinal);
        if (nameIndex <= 0)
        {
            return 0;
        }

        // 取技能名之前最近的「触发 … 级」片段（如「静止时， 触发 (23-30) 级瞄准」）
        int triggerIndex = segment.LastIndexOf("触发", nameIndex, StringComparison.Ordinal);
        if (triggerIndex < 0)
        {
            return 0;
        }

        string slice = segment[triggerIndex..nameIndex];
        Match fixedMatch = TriggerFixedLevelPattern.Match(slice);
        if (fixedMatch.Success
            && int.TryParse(fixedMatch.Groups["lv"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int fixedLv)
            && fixedLv > 0)
        {
            return fixedLv;
        }

        Match rangeMatch = TriggerLevelPattern.Match(slice);
        if (rangeMatch.Success)
        {
            string raw = rangeMatch.Groups["hi"].Success ? rangeMatch.Groups["hi"].Value : rangeMatch.Groups["lo"].Value;
            if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int lv) && lv > 0)
            {
                return lv;
            }
        }

        return 0;
    }

    private static double ParseDouble(string text)
        => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0;
}
