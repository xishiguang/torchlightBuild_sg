using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Calculation;

/// <summary>状态归属：角色自身状态 / 怪物身上状态。</summary>
public enum StatusSide
{
    Character,
    Monster,
}

/// <summary>配置项 13 类编年史状态的勾选快照（默认全部关闭，勾选后按满层结算）。</summary>
public sealed record StatusConfig(
    bool MonsterParalysisControl = false,
    bool MonsterFrail = false,
    bool MonsterFireInfiltration = false,
    bool MonsterLightningInfiltration = false,
    bool MonsterColdInfiltration = false,
    bool CharacterSpellAggression = false,
    bool CharacterAttackAggression = false,
    bool CharacterFerocity = false,
    bool CharacterProfane = false,
    bool CharacterTorment = false,
    bool CharacterFightingWill = false,
    bool CharacterBlur = false,
    bool CharacterBarrier = false,
    bool MonsterIgnited = false,
    bool MonsterTrauma = false,
    bool MonsterWithered = false,
    bool MonsterFrozen = false,
    bool CharacterSwift = false)
{
    public static StatusConfig None { get; } = new();
}

/// <summary>单个状态的解析结果：实际效果 = (100% + 通用效果普通提高合计) × Π(1 + 额外效果% ÷ 100)。</summary>
public sealed record StatusEffectValue(
    string Name,
    StatusSide Side,
    bool IsActive,
    int MaxStacks,
    string WikiDescription,
    double EffectPercent,
    IReadOnlyList<StatAffixContribution> Contributions)
{
    /// <summary>实际效果倍率（基础 100% → ×1， +(85-100)% 效果按上限取 +100% → ×2）。</summary>
    public double Factor => Math.Max(0, EffectPercent / 100.0);

    /// <summary>净效果百分点（行值口径：实际效果 − 100%）。</summary>
    public double NetPercent => EffectPercent - 100.0;
}

/// <summary>13 类状态与对应「状态效果」词缀的一次性解析快照（纯函数，可跨线程传递）。</summary>
public sealed record StatusSnapshot(
    StatusConfig Config,
    IReadOnlyDictionary<string, StatusEffectValue> Effects,
    IReadOnlyList<StatAffixContribution> EffectContributions)
{
    public const string SpellAggression = "法术激进";
    public const string AttackAggression = "攻击激进";
    public const string Ferocity = "刚猛";
    public const string ParalysisControl = "瘫痪";
    public const string Frail = "软弱";
    public const string FireInfiltration = "火焰渗透";
    public const string LightningInfiltration = "闪电渗透";
    public const string ColdInfiltration = "冰冷渗透";
    public const string Profane = "邪祟";
    public const string Torment = "折磨";
    public const string FightingWill = "战意";
    public const string Blur = "迷踪";
    public const string Barrier = "屏障";
    public const string Swift = "迅捷";

    public StatusEffectValue Get(string name) => Effects[name];

    public double Factor(string name) => Effects[name].Factor;

    /// <summary>勾选生效时返回该状态的实际效果倍率，否则返回 0。</summary>
    public double ActiveFactor(string name, bool isActive) => isActive ? Factor(name) : 0;
}

/// <summary>
/// 状态对当前技能输出 / 承伤的最终折算结果（元素下标与 <see cref="BasicFlatElements"/> 一致）。
/// <para>
/// 输出侧：速度（法术/攻击激进）、额外增伤（激进 / 刚猛 / 邪祟 / 折磨）、对怪承伤（瘫痪 / 软弱 / 渗透）、暴击值（战意）。
/// 承伤侧：刚猛 -3%、迷踪 25% 避免伤害、屏障吸收击中伤害 50%。
/// </para>
/// </summary>
public sealed record StatusDamageProfile(
    double SpeedFactor,
    double CritValuePercent,
    IReadOnlyList<double> ElementExtraFactors,
    IReadOnlyList<double> ElementTakenFactors,
    double AllTakenFactor,
    double HitTakenFactor,
    bool IsDotSkill,
    IReadOnlyList<StatAffixContribution> Contributions,
    string FormulaSummary)
{
    public static StatusDamageProfile Neutral { get; } = new(
        1.0, 0,
        new[] { 1.0, 1.0, 1.0, 1.0, 1.0 },
        new[] { 1.0, 1.0, 1.0, 1.0, 1.0 },
        1.0, 1.0, false, Array.Empty<StatAffixContribution>(), string.Empty);

}

/// <summary>
/// 编年史 13 类状态与「状态效果」词缀解析器（口径来自 tlidb 帮助手册 / 状态页，2026-12-30 用户确认）。
/// <list type="bullet">
///   <item>怪物状态：瘫痪（受到伤害 +15%，控制类）、软弱（受到法术伤害 +15%）、火焰 / 闪电 / 冰冷渗透（受到对应元素伤害 +13%）。</item>
///   <item>角色状态：法术激进（+7% 施法速度与法术伤害）、攻击激进（+5% 攻击速度与攻击伤害、+10% 移动速度）、
///   刚猛（额外 +10% 物理伤害、额外 -3% 受到伤害）、邪祟（额外 +7% 腐蚀伤害与凋零/恶化持续时间）、
///   折磨（每层 +5% 持续伤害，满层 3 层）、战意（每点 +2% 暴击值，满值 100 点）、
///   迷踪（每点 +0.25% 几率避免伤害，满值 100 点）、屏障（20% 最大生命+护盾防御罩，吸收 50% 击中伤害）。</item>
///   <item>状态效果词缀：「+(85-100)% 攻击激进效果」「+2% 控制类状态效果」「+40% 火焰渗透效果」等按
///   (100% + 普通提高合计) × Π(1 + 额外效果% ÷ 100) 放大对应状态的基础效果；多层状态默认满层。
///   「控制类状态效果 / 控制状态效果」对属于控制类的瘫痪生效。</item>
/// </list>
/// </summary>
public static class StatusEffectResolver
{
    private const string EffectLabels =
        @"(?:施加的瘫痪效果|法术激进效果|攻击激进效果|刚猛效果|瘫痪效果|软弱效果|" +
        @"火焰渗透效果|闪电渗透效果|冰冷渗透效果|邪祟效果|折磨效果|战意效果|迷踪效果|" +
        @"控制类状态效果|控制状态效果|迅捷效果|屏障吸收量|屏障吸收比例)";

    private static readonly Regex EffectRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + AffixStatCalculator.NumAlternation + @"\s*(?<pct>%)\s*(?<![\u4e00-\u9fff])(?<label>" + EffectLabels + @")(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, AffixStatCalculator.RegexTimeout);

    // 条件、触发、归属、几率、上限等文本不视作常驻状态效果加成
    private static readonly string[] ExcludedSegmentKeywords =
    {
        "召唤物", "魔灵", "智械", "幻影", "哨卫", "宠物", "敌人", "受到", "如果", "最近", "每有", "每",
        "几率", "上限", "固定为", "该技能", "被辅助技能", "暴击时", "范围内", "最多", "基础效果",
    };

    private static readonly string[] ExcludedClauseKeywords =
    {
        "召唤物", "魔灵", "智械", "幻影", "哨卫", "宠物", "敌人", "受到", "如果", "最近", "每",
        "几率", "上限", "固定为", "该技能", "被辅助技能", "暴击时", "范围内", "最多", "基础效果",
    };

    /// <summary>解析 13 类状态的实际效果倍率与词缀来源。</summary>
    public static StatusSnapshot Resolve(
        BuildAffixList list,
        StatusConfig config,
        BlessingSnapshot? blessings = null,
        HeroTraitEffects? traitEffects = null,
        double extraSpellAggressionEffectPercent = 0)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(config);

        AffixStatCalculator.SegmentItem[] segments = AffixStatCalculator.MaterializeSegments(list, blessings, traitEffects);
        var byLabel = new Dictionary<string, List<StatAffixContribution>>(StringComparer.Ordinal);
        var allContributions = new List<StatAffixContribution>();

        foreach (AffixStatCalculator.SegmentItem item in segments)
        {
            if (!item.Segment.Contains('%')) continue;
            foreach (Match m in EffectRegex.Matches(item.Segment))
            {
                if (!MatchStatusEffect(item.Segment, m, out double value, out bool isExtra) || value == 0)
                {
                    continue;
                }

                StatAffixContribution contrib = AffixStatCalculator.CreateContribution(
                    item,
                    isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent,
                    value);
                string label = m.Groups["label"].Value;
                if (!byLabel.TryGetValue(label, out List<StatAffixContribution>? bucket))
                {
                    bucket = new List<StatAffixContribution>();
                    byLabel[label] = bucket;
                }

                bucket.Add(contrib);
                allContributions.Add(contrib);
            }
        }

        var effects = new Dictionary<string, StatusEffectValue>(StringComparer.Ordinal)
        {
            [StatusSnapshot.SpellAggression] = Build(
                StatusSnapshot.SpellAggression, StatusSide.Character, config.CharacterSpellAggression, 1,
                "施法速度和法术伤害额外提高7%，位移技能冷却回复速度提高7%", byLabel, "法术激进效果"),
            [StatusSnapshot.AttackAggression] = Build(
                StatusSnapshot.AttackAggression, StatusSide.Character, config.CharacterAttackAggression, 1,
                "攻击速度和攻击伤害额外提高5%，移动速度提高10%", byLabel, "攻击激进效果"),
            [StatusSnapshot.Ferocity] = Build(
                StatusSnapshot.Ferocity, StatusSide.Character, config.CharacterFerocity, 1,
                "额外 +10% 物理伤害，额外 -3% 受到的伤害，物理伤害无法转化为其他类型伤害", byLabel, "刚猛效果"),
            [StatusSnapshot.ParalysisControl] = Build(
                StatusSnapshot.ParalysisControl, StatusSide.Monster, config.MonsterParalysisControl, 1,
                "受到的伤害增加 15%（控制类状态）", byLabel, "瘫痪效果", "施加的瘫痪效果", "控制类状态效果", "控制状态效果"),
            [StatusSnapshot.Frail] = Build(
                StatusSnapshot.Frail, StatusSide.Monster, config.MonsterFrail, 1,
                "受到的法术伤害额外提高15%", byLabel, "软弱效果"),
            [StatusSnapshot.FireInfiltration] = Build(
                StatusSnapshot.FireInfiltration, StatusSide.Monster, config.MonsterFireInfiltration, 1,
                "受到的火焰伤害额外提高13%，技能范围降低8%", byLabel, "火焰渗透效果"),
            [StatusSnapshot.LightningInfiltration] = Build(
                StatusSnapshot.LightningInfiltration, StatusSide.Monster, config.MonsterLightningInfiltration, 1,
                "受到的闪电伤害额外提高13%，攻击速度降低5%", byLabel, "闪电渗透效果"),
            [StatusSnapshot.ColdInfiltration] = Build(
                StatusSnapshot.ColdInfiltration, StatusSide.Monster, config.MonsterColdInfiltration, 1,
                "受到的冰冷伤害额外提高13%，移动速度降低5%", byLabel, "冰冷渗透效果"),
            [StatusSnapshot.Profane] = Build(
                StatusSnapshot.Profane, StatusSide.Character, config.CharacterProfane, 1,
                "凋零和恶化持续时间额外提高7%；腐蚀伤害额外提高7%，持续10秒", byLabel, "邪祟效果"),
            [StatusSnapshot.Torment] = Build(
                StatusSnapshot.Torment, StatusSide.Character, config.CharacterTorment, GameConstants.TormentMaxStacks,
                "每层折磨使造成的持续伤害额外提高5%，持续4秒，最多3层", byLabel, "折磨效果"),
            [StatusSnapshot.FightingWill] = Build(
                StatusSnapshot.FightingWill, StatusSide.Character, config.CharacterFightingWill, GameConstants.FightingWillMaxPoints,
                "每 1 点战意值 +2% 暴击值，战意值上限为100", byLabel, "战意效果"),
            [StatusSnapshot.Blur] = Build(
                StatusSnapshot.Blur, StatusSide.Character, config.CharacterBlur, GameConstants.BlurMaxPoints,
                "获得 100 点迷踪值，每 1 点增加 0.25% 几率避免伤害，上限100", byLabel, "迷踪效果"),
            [StatusSnapshot.Barrier] = Build(
                StatusSnapshot.Barrier, StatusSide.Character, config.CharacterBarrier, 1,
                "获得相当于最大生命和最大护盾之和 20% 的防御罩，吸收受到击中伤害的 50%", byLabel, "屏障吸收量", "屏障吸收比例"),
            [StatusSnapshot.Swift] = Build(
                StatusSnapshot.Swift, StatusSide.Character, config.CharacterSwift, 1,
                "拥有迅捷时，额外提高 8% 攻击、施法和移动速度、位移技能冷却回复时间", byLabel, "迅捷效果"),
        };

        if (segments.Any(s => s.Segment.Contains("敌人拥有软弱", StringComparison.Ordinal))
            && effects.TryGetValue(StatusSnapshot.Frail, out StatusEffectValue? frailValue))
        {
            effects[StatusSnapshot.Frail] = frailValue with { IsActive = true };
        }

        // 「拥有迅捷 / 获得迅捷」文本出现即视为该状态已激活（与「敌人拥有软弱」同口径）。
        if (segments.Any(s => s.Segment.Contains("拥有迅捷", StringComparison.Ordinal)
                || s.Segment.Contains("获得迅捷", StringComparison.Ordinal))
            && effects.TryGetValue(StatusSnapshot.Swift, out StatusEffectValue? swiftValue))
        {
            effects[StatusSnapshot.Swift] = swiftValue with { IsActive = true };
        }

        if (extraSpellAggressionEffectPercent != 0
            && effects.TryGetValue(StatusSnapshot.SpellAggression, out StatusEffectValue? spellAggression))
        {
            effects[StatusSnapshot.SpellAggression] = spellAggression with
            {
                EffectPercent = spellAggression.EffectPercent + extraSpellAggressionEffectPercent,
                IsActive = spellAggression.IsActive || config.CharacterSpellAggression,
            };
        }

        return new StatusSnapshot(config, effects, allContributions);
    }

    /// <summary>把状态快照折算为当前技能的输出 / 承伤系数与明细来源。</summary>
    public static StatusDamageProfile BuildDamageProfile(
        StatusSnapshot snapshot,
        Skill? selectedSkill,
        bool isAttack,
        double extraAvoidDamagePercent = 0)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        StatusConfig cfg = snapshot.Config;
        bool isDot = IsDotSkill(selectedSkill);
        var extras = new double[BasicFlatElements.Count];
        var taken = new double[BasicFlatElements.Count];
        for (int i = 0; i < BasicFlatElements.Count; i++)
        {
            extras[i] = 1.0;
            taken[i] = 1.0;
        }

        var contribs = new List<StatAffixContribution>();
        var notes = new List<string>();

        // ---------- 角色输出状态 ----------
        double speedFactor = 1.0;
        if (cfg.CharacterSpellAggression && !isAttack)
        {
            double f = snapshot.Factor(StatusSnapshot.SpellAggression);
            double pct = GameConstants.SpellAggressionExtraPercent * f;
            speedFactor *= 1 + pct / 100.0;
            extras[BasicFlatElements.Physical] *= 1 + pct / 100.0;
            extras[BasicFlatElements.Fire] *= 1 + pct / 100.0;
            extras[BasicFlatElements.Cold] *= 1 + pct / 100.0;
            extras[BasicFlatElements.Lightning] *= 1 + pct / 100.0;
            extras[BasicFlatElements.Erosion] *= 1 + pct / 100.0;
            AddEffectContributions(contribs, snapshot, StatusSnapshot.SpellAggression);
            AddStatusContribution(contribs, StatusSnapshot.SpellAggression, pct,
                $"施法速度与法术伤害额外提高 {GameConstants.SpellAggressionExtraPercent}% × 实际效果 {Num(f * 100)}% = +{Num(pct)}%");
            notes.Add($"法术激进：施法速度与法术伤害 ×{Num(1 + pct / 100.0)}（效果 {Num(f * 100)}%）");
        }

        if (cfg.CharacterAttackAggression && isAttack)
        {
            double f = snapshot.Factor(StatusSnapshot.AttackAggression);
            double pct = GameConstants.AttackAggressionExtraPercent * f;
            speedFactor *= 1 + pct / 100.0;
            extras[BasicFlatElements.Physical] *= 1 + pct / 100.0;
            extras[BasicFlatElements.Fire] *= 1 + pct / 100.0;
            extras[BasicFlatElements.Cold] *= 1 + pct / 100.0;
            extras[BasicFlatElements.Lightning] *= 1 + pct / 100.0;
            extras[BasicFlatElements.Erosion] *= 1 + pct / 100.0;
            AddEffectContributions(contribs, snapshot, StatusSnapshot.AttackAggression);
            AddStatusContribution(contribs, StatusSnapshot.AttackAggression, pct,
                $"攻击速度与攻击伤害额外提高 {GameConstants.AttackAggressionExtraPercent}% × 实际效果 {Num(f * 100)}% = +{Num(pct)}%");
            notes.Add($"攻击激进：攻击速度与攻击伤害 ×{Num(1 + pct / 100.0)}（效果 {Num(f * 100)}%；移动速度 +{Num(GameConstants.AttackAggressionMoveSpeedPercent * f)}%）");
        }

        if (snapshot.Get(StatusSnapshot.Swift).IsActive)
        {
            // 迅捷的速度加成由 AffixStatCalculator 注入每秒攻击 / 施法速度、移动速度与位移技能冷却回复速度行（避免与 DPS 速度因子重复相乘），
            // 此处仅记录明细与说明；「+N% 迅捷效果」词缀本身按状态效果词缀计入明细。
            double f = snapshot.Factor(StatusSnapshot.Swift);
            double pct = GameConstants.SwiftExtraSpeedPercent * f;
            AddEffectContributions(contribs, snapshot, StatusSnapshot.Swift);
            AddStatusContribution(contribs, StatusSnapshot.Swift, pct,
                $"攻击速度、施法速度、移动速度与位移技能冷却回复速度额外提高 {GameConstants.SwiftExtraSpeedPercent}% × 实际效果 {Num(f * 100)}% = +{Num(pct)}%（已计入对应计算行）");
            notes.Add($"迅捷：攻击 / 施法 / 移动速度与位移技能冷却回复速度 +{Num(pct)}%（效果 {Num(f * 100)}%）");
        }

        if (cfg.CharacterFerocity)
        {
            double f = snapshot.Factor(StatusSnapshot.Ferocity);
            double pct = GameConstants.FerocityPhysicalDamagePercent * f;
            extras[BasicFlatElements.Physical] *= 1 + pct / 100.0;
            AddEffectContributions(contribs, snapshot, StatusSnapshot.Ferocity);
            AddStatusContribution(contribs, StatusSnapshot.Ferocity, pct,
                $"额外 +{GameConstants.FerocityPhysicalDamagePercent}% 物理伤害 × 实际效果 {Num(f * 100)}% = +{Num(pct)}%（仅物理）");
            notes.Add($"刚猛：物理伤害 ×{Num(1 + pct / 100.0)}（效果 {Num(f * 100)}%）");
        }

        if (cfg.CharacterProfane)
        {
            double f = snapshot.Factor(StatusSnapshot.Profane);
            double pct = GameConstants.ProfaneErosionDamagePercent * f;
            extras[BasicFlatElements.Erosion] *= 1 + pct / 100.0;
            AddEffectContributions(contribs, snapshot, StatusSnapshot.Profane);
            AddStatusContribution(contribs, StatusSnapshot.Profane, pct,
                $"额外 +{GameConstants.ProfaneErosionDamagePercent}% 腐蚀伤害 × 实际效果 {Num(f * 100)}% = +{Num(pct)}%（凋零与恶化持续时间亦 +{Num(GameConstants.ProfaneDotDurationPercent * f)}%）");
            notes.Add($"邪祟：腐蚀伤害 ×{Num(1 + pct / 100.0)}（效果 {Num(f * 100)}%）");
        }

        if (cfg.CharacterTorment && isDot)
        {
            double f = snapshot.Factor(StatusSnapshot.Torment);
            double pct = GameConstants.TormentDotDamagePerStackPercent * GameConstants.TormentMaxStacks * f;
            for (int i = 0; i < extras.Length; i++) extras[i] *= 1 + pct / 100.0;
            AddEffectContributions(contribs, snapshot, StatusSnapshot.Torment);
            AddStatusContribution(contribs, StatusSnapshot.Torment, pct,
                $"满层 {GameConstants.TormentMaxStacks} 层 × 每层 {GameConstants.TormentDotDamagePerStackPercent}% × 实际效果 {Num(f * 100)}% = +{Num(pct)}%（仅持续伤害技能）");
            notes.Add($"折磨（满 {GameConstants.TormentMaxStacks} 层）：持续伤害 ×{Num(1 + pct / 100.0)}（效果 {Num(f * 100)}%）");
        }

        // ---------- 角色暴击 / 防御状态 ----------
        double critValuePercent = 0;
        if (cfg.CharacterFightingWill)
        {
            double f = snapshot.Factor(StatusSnapshot.FightingWill);
            critValuePercent = GameConstants.FightingWillCritValuePerPointPercent * GameConstants.FightingWillMaxPoints * f;
            AddEffectContributions(contribs, snapshot, StatusSnapshot.FightingWill);
            AddStatusContribution(contribs, StatusSnapshot.FightingWill, critValuePercent,
                $"满值 {GameConstants.FightingWillMaxPoints} 点 × 每点 +{GameConstants.FightingWillCritValuePerPointPercent}% 暴击值 × 实际效果 {Num(f * 100)}% = +{Num(critValuePercent)}% 暴击值");
            notes.Add($"战意（满 {GameConstants.FightingWillMaxPoints} 点）：+{Num(critValuePercent)}% 暴击值（效果 {Num(f * 100)}%）");
        }

        double allTakenFactor = 1.0;
        double hitTakenFactor = 1.0;
        if (cfg.CharacterFerocity)
        {
            double f = snapshot.Factor(StatusSnapshot.Ferocity);
            double pct = GameConstants.FerocityDamageTakenReductionPercent * f;
            allTakenFactor *= Math.Max(0, 1 - pct / 100.0);
            notes.Add($"刚猛：受到的伤害额外 -{Num(pct)}%");
        }

        double blurAvoidPct = 0;
        if (cfg.CharacterBlur)
        {
            double f = snapshot.Factor(StatusSnapshot.Blur);
            blurAvoidPct = GameConstants.BlurAvoidDamagePerPointPercent * GameConstants.BlurMaxPoints * f;
            AddEffectContributions(contribs, snapshot, StatusSnapshot.Blur);
            AddStatusContribution(contribs, StatusSnapshot.Blur, -blurAvoidPct,
                $"满值 {GameConstants.BlurMaxPoints} 点 × 每点 {GameConstants.BlurAvoidDamagePerPointPercent}% 几率避免伤害 × 实际效果 {Num(f * 100)}% = {Num(blurAvoidPct)}% 避免伤害");
            notes.Add($"迷踪（满 {GameConstants.BlurMaxPoints} 点）：{Num(blurAvoidPct)}% 几率避免伤害（效果 {Num(f * 100)}%）");
        }
        if (extraAvoidDamagePercent > 0)
        {
            AddStatusContribution(contribs, "词缀 · 几率避免伤害", -extraAvoidDamagePercent,
                $"词缀「+N% 几率避免伤害」合计 {Num(extraAvoidDamagePercent)}%");
            notes.Add($"词缀几率避免伤害：{Num(extraAvoidDamagePercent)}%");
        }
        double totalAvoidPct = Math.Min(60.0, Math.Max(0, blurAvoidPct) + Math.Max(0, extraAvoidDamagePercent));
        if (totalAvoidPct > 0)
        {
            // 几率避免伤害只影响五类击中伤害，不影响持续伤害。
            hitTakenFactor *= Math.Max(0, 1 - totalAvoidPct / 100.0);
        }

        if (cfg.CharacterBarrier)
        {
            double f = snapshot.Factor(StatusSnapshot.Barrier);
            double pct = GameConstants.BarrierHitDamageAbsorptionPercent * f;
            hitTakenFactor *= Math.Max(0, 1 - Math.Min(100, pct) / 100.0);
            AddEffectContributions(contribs, snapshot, StatusSnapshot.Barrier);
            AddStatusContribution(contribs, StatusSnapshot.Barrier, -pct,
                $"屏障吸收击中伤害 {GameConstants.BarrierHitDamageAbsorptionPercent}% × 实际吸收效果 {Num(f * 100)}% = 吸收 {Num(Math.Min(100, pct))}%");
            notes.Add($"屏障：吸收击中伤害 {Num(Math.Min(100, pct))}%（防御罩 = 最大生命与护盾之和 {GameConstants.BarrierPoolPercentOfLifeAndShield}% × {Num(f * 100)}%）");
        }

        // ---------- 怪物承伤状态 ----------
        if (cfg.MonsterParalysisControl)
        {
            double f = snapshot.Factor(StatusSnapshot.ParalysisControl);
            double pct = GameConstants.ParalysisControlTakenDamagePercent * f;
            for (int i = 0; i < taken.Length; i++) taken[i] *= 1 + pct / 100.0;
            AddEffectContributions(contribs, snapshot, StatusSnapshot.ParalysisControl);
            AddStatusContribution(contribs, StatusSnapshot.ParalysisControl, pct,
                $"受到的伤害增加 {GameConstants.ParalysisControlTakenDamagePercent}% × 实际效果 {Num(f * 100)}%（含控制类状态效果）= +{Num(pct)}%");
            notes.Add($"瘫痪：受到伤害 ×{Num(1 + pct / 100.0)}（效果 {Num(f * 100)}%）");
        }

        if (cfg.MonsterFrail && !isAttack)
        {
            double f = snapshot.Factor(StatusSnapshot.Frail);
            double pct = GameConstants.FrailSpellDamageTakenPercent * f;
            for (int i = 0; i < taken.Length; i++) taken[i] *= 1 + pct / 100.0;
            AddEffectContributions(contribs, snapshot, StatusSnapshot.Frail);
            AddStatusContribution(contribs, StatusSnapshot.Frail, pct,
                $"受到的法术伤害额外提高 {GameConstants.FrailSpellDamageTakenPercent}% × 实际效果 {Num(f * 100)}% = +{Num(pct)}%（仅法术技能）");
            notes.Add($"软弱：受到法术伤害 ×{Num(1 + pct / 100.0)}（效果 {Num(f * 100)}%）");
        }

        ApplyInfiltration(cfg.MonsterFireInfiltration, StatusSnapshot.FireInfiltration, BasicFlatElements.Fire, "火焰",
            snapshot, contribs, taken, notes);
        ApplyInfiltration(cfg.MonsterLightningInfiltration, StatusSnapshot.LightningInfiltration, BasicFlatElements.Lightning, "闪电",
            snapshot, contribs, taken, notes);
        ApplyInfiltration(cfg.MonsterColdInfiltration, StatusSnapshot.ColdInfiltration, BasicFlatElements.Cold, "冰冷",
            snapshot, contribs, taken, notes);

        return new StatusDamageProfile(
            speedFactor, critValuePercent, extras, taken, allTakenFactor, hitTakenFactor, isDot,
            contribs, notes.Count > 0 ? string.Join("；", notes) : string.Empty);
    }

    /// <summary>按编年史状态页判断技能是否为持续伤害技能（折磨仅对持续伤害生效）。</summary>
    public static bool IsDotSkill(Skill? skill)
        => skill is not null && (skill.HasTag("持续") || skill.HasTag("凋零") || skill.HasTag("点燃") || skill.HasTag("创伤"));

    private static void ApplyInfiltration(
        bool active, string name, int elementIndex, string elementName,
        StatusSnapshot snapshot, List<StatAffixContribution> contribs, double[] taken, List<string> notes)
    {
        if (!active) return;
        double f = snapshot.Factor(name);
        double pct = GameConstants.InfiltrationElementDamageTakenPercent * f;
        taken[elementIndex] *= 1 + pct / 100.0;
        AddEffectContributions(contribs, snapshot, name);
        AddStatusContribution(contribs, name, pct,
            $"受到的{elementName}伤害额外提高 {GameConstants.InfiltrationElementDamageTakenPercent}% × 实际效果 {Num(f * 100)}% = +{Num(pct)}%（仅{elementName}元素）");
        notes.Add($"{name}：受到{elementName}伤害 ×{Num(1 + pct / 100.0)}（效果 {Num(f * 100)}%）");
    }

    private static void AddEffectContributions(
        List<StatAffixContribution> contribs, StatusSnapshot snapshot, string name)
    {
        foreach (StatAffixContribution c in snapshot.Get(name).Contributions)
        {
            if (!contribs.Contains(c)) contribs.Add(c);
        }
    }

    private static void AddStatusContribution(
        List<StatAffixContribution> contribs, string name, double value, string description)
    {
        contribs.Add(new StatAffixContribution(
            "汇总", name, "状态", "满层状态", string.Empty, name,
            description, StatAffixContributionKind.Extra, value, 1, CustomLabel: name));
    }

    private static StatusEffectValue Build(
        string name, StatusSide side, bool isActive, int maxStacks, string wikiDescription,
        Dictionary<string, List<StatAffixContribution>> byLabel, params string[] labels)
    {
        var contributions = new List<StatAffixContribution>();
        double pct = 0;
        double extraFactor = 1.0;
        foreach (string label in labels)
        {
            if (!byLabel.TryGetValue(label, out List<StatAffixContribution>? bucket)) continue;
            contributions.AddRange(bucket);
            AffixStatCalculator.AccumulateKinds(bucket, out _, out double normal, out double extra, out _);
            pct += normal;
            extraFactor *= extra;
        }

        double effect = Math.Max(0, (100 + pct) * extraFactor);
        return new StatusEffectValue(name, side, isActive, maxStacks, wikiDescription, effect, contributions);
    }

    private static bool MatchStatusEffect(string segment, Match m, out double value, out bool isExtra)
    {
        value = 0;
        isExtra = false;
        if (!AffixStatCalculator.MatchGenericOtherStat(segment, m, out value, out isExtra))
        {
            return false;
        }

        foreach (string kw in ExcludedSegmentKeywords)
        {
            if (segment.Contains(kw, StringComparison.Ordinal))
            {
                value = 0;
                isExtra = false;
                return false;
            }
        }

        string clause = AffixStatCalculator.ClauseBefore(segment, m.Index);
        foreach (string kw in ExcludedClauseKeywords)
        {
            if (clause.Contains(kw, StringComparison.Ordinal))
            {
                value = 0;
                isExtra = false;
                return false;
            }
        }

        return true;
    }

    private static string Num(double value)
    {
        if (Math.Abs(value) < 1e-9) value = 0;
        return value.ToString("0.##", CultureInfo.InvariantCulture);
    }

}
