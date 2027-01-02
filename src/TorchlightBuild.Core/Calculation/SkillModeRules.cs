using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Calculation;

/// <summary>连携技能模式（2027-01-01 需求）：平均 / 终结。</summary>
public enum ComboSkillMode
{
    /// <summary>平均：连携起手1 + 连携起手2 + 连携终结三段全中倍率取平均作为每次伤害。</summary>
    Average = 0,

    /// <summary>终结：只按「连携终结」段全中倍率计算。</summary>
    Finisher = 1,
}

/// <summary>破击技能模式（2027-01-01 需求）：普通 / 破击。</summary>
public enum BreakSkillMode
{
    /// <summary>普通：技能基础面板倍率，不消耗破击蓄能。</summary>
    Normal = 0,

    /// <summary>破击：按「消耗破击蓄能时」的增益与满层全中计算。</summary>
    Break = 1,
}

/// <summary>法术技能模式（2027-01-01 需求）：普通 / 纠缠 / 迸发。</summary>
public enum SpellSkillMode
{
    /// <summary>普通：正常结算，不计入纠缠 / 迸发词缀。</summary>
    Normal = 0,

    /// <summary>纠缠：视为纠缠法术，计入纠缠词条与纠缠数量增伤。</summary>
    Tangle = 1,

    /// <summary>迸发：视为迸发，计入迸发额外增伤与配置页迸发频率，施法速度不再计入。</summary>
    Burst = 2,
}

/// <summary>技能模式判定（按技能标签）。</summary>
public static class SkillModeRules
{
    public const string ComboTag = "连携";
    public const string BreakTag = "破击";
    public const string SpellTag = "法术";

    /// <summary>是否连携技能（标签含「连携」）。</summary>
    public static bool IsComboSkill(Skill? skill) => skill is not null && skill.HasTag(ComboTag);

    /// <summary>是否破击技能（标签含「破击」）。</summary>
    public static bool IsBreakSkill(Skill? skill) => skill is not null && skill.HasTag(BreakTag);

    /// <summary>是否法术技能（主动技能且标签含「法术」；被动 / 辅助不适用技能模式）。</summary>
    public static bool IsSpellSkill(Skill? skill)
        => skill is not null && skill.Kind == SkillKind.Active && skill.HasTag(SpellTag);

    public static string DisplayName(ComboSkillMode mode) => mode == ComboSkillMode.Finisher ? "终结" : "平均";

    public static string DisplayName(BreakSkillMode mode) => mode == BreakSkillMode.Break ? "破击" : "普通";

    public static string DisplayName(SpellSkillMode mode) => mode switch
    {
        SpellSkillMode.Tangle => "纠缠",
        SpellSkillMode.Burst => "迸发",
        _ => "普通",
    };

    /// <summary>
    /// 法术技能模式可选性（2027-01-02 用户口径）：
    /// 纠缠——选中法术主动技能必须已装备「法术纠缠」辅助技能，或英雄特性为「最终之人」
    /// （最终之人基础特性仍禁止非核心技能纠缠化 / 激活法术迸发）；
    /// 迸发——玩家法术迸发层数上限不为 0（基础 0 层，仅由「法术迸发上限」词缀获得层数）。
    /// 非法术主动技能两项恒为不可选。UI 下拉选项过滤与计算回落共用此判定。
    /// </summary>
    public static (bool Tangle, bool Burst) AllowedSpellModes(
        Skill? skill, bool hasSpellTangleSupport, bool isUltimateOne, bool isCoreActiveSkill, double spellBurstCapStacks)
    {
        if (!IsSpellSkill(skill))
        {
            return (false, false);
        }

        if (isUltimateOne && !isCoreActiveSkill)
        {
            return (false, false);
        }

        return (isUltimateOne || hasSpellTangleSupport, spellBurstCapStacks > 0);
    }
}

/// <summary>连携技能三段倍率解析结果（相对技能面板倍率的等效倍率）。</summary>
public sealed record ComboSkillProfile(double AverageFactor, double FinisherFactor, string Note)
{
    public static ComboSkillProfile Neutral { get; } = new(1.0, 1.0, string.Empty);
}

/// <summary>破击技能模式解析结果（倍率因子 + 技能普通增伤%）。</summary>
public sealed record BreakSkillProfile(double MultiplierFactor, double NormalDamagePct, string Note)
{
    public static BreakSkillProfile Neutral { get; } = new(1.0, 0, string.Empty);
}

/// <summary>
/// 连携技能模式解析（2027-01-01 口径，2027-01-01 按游戏内连携说明重算终结段）：
/// 存「连携起手1 / 连携起手2 / 连携终结」三段，各段按当前等级技能文本解析：
/// 起手2 若写明「总共造成 N 次伤害」乘 N；
/// 连携终结点消耗：连携点数量 = 计算页「连携点」行（默认基础 2 点 = 起手1 + 起手2 各 1 点，可被「+N 点连携起手技获得的连携点」放大）；
/// 终结段「每消耗 1 点连携点额外造成一次伤害，至多额外造成 M 次」按 min(连携点, M) 次额外伤害；
/// 「每消耗 1 点连携点额外生成一个分身，上限 M 个」按 min(连携点, M) 个分身，每个分身按「霰弹效应衰减系数 D%」（每个 1 − D%）累加；
/// 连携终结技增幅（技能自带「该技能 +N% 连携终结技增幅」+ 词缀 / 辅助「调息」等额外增幅）：
/// 终结段 ×（1 + 连携点数量 × 连携终结技增幅% ÷ 100）（即终结技伤害 = 基础伤害 ×（1 + 连携点数量 × 连携终结技增幅））。
/// 平均 =（起手1 + 起手2 + 终结）÷ 3；终结 = 终结段全中倍率。固定点伤技能（无法术倍率）各段按 100% 计。
/// </summary>
public static class ComboSkillResolver
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    private static readonly Regex PctDamage = new(
        @"造成\s*(?<v>\d+(?:\.\d+)?)\s*%\s*武器攻击伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex MultiHit = new(
        @"总共造成\s*(?<n>\d+)\s*次伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex ExtraFinisherHits = new(
        @"每消耗\s*1\s*点连携点[，,]\s*额外造成一次伤害[，,]\s*至多额外造成\s*(?<n>\d+)\s*次",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex ExtraClones = new(
        @"每消耗\s*1\s*点连携点[，,]\s*额外生成一个分身[，,]\s*上限\s*(?<n>\d+)\s*个",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex CloneDecay = new(
        @"分身的霰弹效应衰减系数为\s*(?<d>\d+(?:\.\d+)?)\s*%",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex FinisherBoost = new(
        @"该技能\s*\+?\s*(?<p>\d+(?:\.\d+)?)\s*%\s*连携终结技增幅",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    public static ComboSkillProfile Resolve(
        Skill? skill, int level, ComboSkillMode mode = ComboSkillMode.Average,
        double extraFinisherAmpPercent = 0, double comboPointTotal = 2)
    {
        if (skill is null || !SkillModeRules.IsComboSkill(skill))
        {
            return ComboSkillProfile.Neutral;
        }

        string text = skill.TextAt(level) ?? string.Empty;
        string seg1 = Slice(text, "连携起手1", "连携起手2");
        string seg2 = Slice(text, "连携起手2", "连携终结");
        string seg3 = Slice(text, "连携终结", null);

        double first = ParsePctDamage(seg1);
        double second = ParsePctDamage(seg2);
        int multiHit = MatchInt(MultiHit, seg2);
        if (multiHit > 0)
        {
            second *= multiHit;
        }

        double points = Math.Max(0, comboPointTotal);
        int wholePoints = (int)Math.Floor(points + 1e-9);

        double finisher = ParsePctDamage(seg3);
        int extraHitCap = MatchInt(ExtraFinisherHits, seg3);
        int extraHits = extraHitCap > 0 ? Math.Min(extraHitCap, wholePoints) : 0;
        if (extraHits > 0)
        {
            finisher *= 1 + extraHits;
        }

        int cloneCap = MatchInt(ExtraClones, seg3);
        int clones = cloneCap > 0 ? Math.Min(cloneCap, wholePoints) : 0;
        if (clones > 0)
        {
            double decayPercent = MatchDouble(CloneDecay, text, "d");
            double perClone = Math.Clamp(1.0 - decayPercent / 100.0, 0.0, 1.0);
            finisher *= 1 + clones * perClone;
        }

        double boostPercent = MatchDouble(FinisherBoost, text, "p");
        if (extraFinisherAmpPercent != 0)
        {
            // 全技能「+N% 连携终结技增幅」词缀（如项链 · 无相禅心）与辅助「调息」等额外增幅与技能自带增幅在同一百分比池相加。
            boostPercent += extraFinisherAmpPercent;
        }

        // 连携终结技伤害 = 基础伤害 ×（1 + 连携点数量 × 连携终结技增幅）：增幅按每条连携点生效，连携点来自「连携」菜单「连携点」行。
        double ampFactor = boostPercent != 0 ? Math.Max(0.0, 1 + points * boostPercent / 100.0) : 1.0;
        if (ampFactor != 1.0)
        {
            finisher *= ampFactor;
        }

        double average = (first + second + finisher) / 3.0;
        string note = $"连携{(mode == ComboSkillMode.Finisher ? "终结" : "平均")}：起手1 {Pct(first)} + 起手2 {Pct(second)} + 终结 {Pct(finisher)}"
            + $"（连携点 {points.ToString("0.##", CultureInfo.InvariantCulture)} 点"
            + (extraHits > 0 ? $"，每点额外伤害 → +{extraHits} 次" : string.Empty)
            + (clones > 0 ? $"，每点分身 → +{clones} 个" : string.Empty)
            + (boostPercent != 0 ? $"，连携终结技增幅 {boostPercent.ToString("0.##", CultureInfo.InvariantCulture)}% × 连携点 {points.ToString("0.##", CultureInfo.InvariantCulture)} 点 = ×{ampFactor.ToString("0.###", CultureInfo.InvariantCulture)}" : string.Empty)
            + "）"
            + (mode == ComboSkillMode.Finisher ? $" → 终结段 {Pct(finisher)}" : $" → 三段平均 {Pct(average)}");
        return new ComboSkillProfile(average, finisher, note);
    }

    /// <summary>连携技能当前模式下相对面板倍率的倍率因子。</summary>
    public static double MultiplierFactor(
        Skill? skill, int level, ComboSkillMode mode, double extraFinisherAmpPercent = 0, double comboPointTotal = 2)
    {
        if (skill is null || !SkillModeRules.IsComboSkill(skill))
        {
            return 1.0;
        }

        ComboSkillProfile profile = Resolve(skill, level, mode, extraFinisherAmpPercent, comboPointTotal);
        return Math.Max(0.0, mode == ComboSkillMode.Finisher ? profile.FinisherFactor : profile.AverageFactor);
    }

    private static string Slice(string text, string start, string? end)
    {
        int startIndex = text.IndexOf(start + "：", StringComparison.Ordinal);
        if (startIndex < 0)
        {
            startIndex = text.IndexOf(start, StringComparison.Ordinal);
        }

        if (startIndex < 0)
        {
            return string.Empty;
        }

        int from = startIndex + start.Length;
        if (end is null)
        {
            return text[from..];
        }

        int endIndex = text.IndexOf(end + "：", from, StringComparison.Ordinal);
        if (endIndex < 0)
        {
            endIndex = text.IndexOf(end, from, StringComparison.Ordinal);
        }

        return endIndex < 0 ? text[from..] : text[from..endIndex];
    }

    internal static double ParsePctDamage(string segment)
    {
        Match m = PctDamage.Match(segment);
        return m.Success && double.TryParse(m.Groups["v"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double v)
            ? Math.Max(0.0, v / 100.0)
            : 1.0;
    }

    internal static int MatchInt(Regex regex, string text)
    {
        Match m = regex.Match(text);
        return m.Success && int.TryParse(m.Groups["n"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : 0;
    }

    internal static double MatchDouble(Regex regex, string text, string group, double fallback = 0)
    {
        Match m = regex.Match(text);
        return m.Success && double.TryParse(m.Groups[group].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : fallback;
    }

    internal static string Pct(double factor) => (factor * 100.0).ToString("0.##", CultureInfo.InvariantCulture) + "%";
}

/// <summary>
/// 破击技能模式解析（2027-01-01 用户口径：普通 = 面板倍率；破击 = 消耗蓄能增益 + 满层全中），按技能 ID 逐技能解析当前等级文本：
/// <list type="bullet">
///   <item>跃击：每次加成 +N% 伤害 × 最多 M 次 → 技能普通增伤 N×M（按普通增伤池加算），倍率因子 1。</item>
///   <item>灰烬之锤：猛击 + 投射物 N 发（霰弹衰减 D%：后续每发 1 − D%）+ 爆炸 N 次；再乘「消耗破击蓄能时额外 +E% 击中伤害」。</item>
///   <item>寒霜破击：基础 1 波 + 额外 M 波冰刺，每波「额外 +K% 击中伤害（叠乘）」→ Σ(1+K%)^i。</item>
///   <item>充能猛击：猛击 ×（1 + 引导层数上限 × 每层 +K%）+ 电场（持续 2 + 层数 × 0.2 秒，每 0.3 秒一跳，全额命中）。</item>
///   <item>野蛮冲锋：野蛮打击倍率 ×（1 + 消耗蓄能额外 +E% 击中伤害）。</item>
///   <item>震撼大地：地裂 + 地裂二次伤害（消耗蓄能地裂扩散至最大时触发）。</item>
/// </list>
/// 其余未识别破击技能破击模式视为与普通相同（倍率因子 1）。
/// </summary>
public static class BreakSkillResolver
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    private static readonly Regex BaseMultiplier = new(
        @"(?<v>\d+(?:\.\d+)?)\s*%",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex LeapPerStack = new(
        @"每次加成使该技能\s*\+?\s*(?<v>\d+(?:\.\d+)?)\s*%\s*伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex LeapMaxStacks = new(
        @"最多\s*(?<n>\d+)\s*次",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex ExtraHitDamage = new(
        @"消耗破击蓄能时[，,]?\s*(?:该技能)?额外\s*\+?\s*(?<v>\d+(?:\.\d+)?)\s*%\s*击中伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex ProjectileCount = new(
        @"该技能\s*\+\s*(?<n>\d+)\s*投射物数量",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex ShotgunDecay = new(
        @"霰弹效应衰减系数为\s*(?<v>\d+(?:\.\d+)?)\s*%",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex WavePerHit = new(
        @"每波冰刺额外\s*\+?\s*(?<v>\d+(?:\.\d+)?)\s*%\s*击中伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex ExtraWaves = new(
        @"额外产生\s*(?<w>[一二三四五六七八九十\d]+)\s*波冰刺",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex PummelPerStack = new(
        @"每层引导层数使猛击额外\s*\+?\s*(?<v>\d+(?:\.\d+)?)\s*%\s*击中伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex MaxStacks = new(
        @"引导层数最多\s*(?<n>\d+)\s*层",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex FieldDuration = new(
        @"电场持续\s*(?<v>\d+(?:\.\d+)?)\s*秒",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex FieldPerStackDuration = new(
        @"每层引导层数使电场\s*\+\s*(?<v>\d+(?:\.\d+)?)\s*秒持续时间",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex FieldInterval = new(
        @"电场每\s*(?<v>\d+(?:\.\d+)?)\s*秒造成一次伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>破击技能模式解析（非破击技能或普通模式返回中性结果）。</summary>
    public static BreakSkillProfile Resolve(Skill? skill, int level, BreakSkillMode mode)
    {
        if (skill is null || mode != BreakSkillMode.Break || !SkillModeRules.IsBreakSkill(skill))
        {
            return BreakSkillProfile.Neutral;
        }

        string text = skill.TextAt(level) ?? string.Empty;
        double basePct = ParseBaseMultiplier(skill, level) * 100.0;

        switch (skill.Id)
        {
            case "Leap_Attack":
            {
                double perStack = MatchDouble(LeapPerStack, text, "v");
                int maxStacks = MatchInt(LeapMaxStacks, text);
                double normalPct = perStack > 0 && maxStacks > 0 ? perStack * maxStacks : 0;
                return normalPct > 0
                    ? new BreakSkillProfile(1.0, normalPct,
                        $"破击模式：每次加成 +{perStack.ToString("0.##", CultureInfo.InvariantCulture)}% 伤害 × 最多 {maxStacks} 次 = +{normalPct.ToString("0.##", CultureInfo.InvariantCulture)}% 技能增伤（按普通增伤池加算）")
                    : BreakSkillProfile.Neutral;
            }

            case "Hammer_of_Ash":
            {
                double smash = MatchPct(text, @"猛击：\s*造成\s*(?<v>\d+(?:\.\d+)?)\s*%\s*武器攻击伤害");
                double projectile = MatchPct(text, @"灰烬投射物：\s*造成\s*(?<v>\d+(?:\.\d+)?)\s*%\s*武器攻击伤害");
                double explosion = MatchPct(text, @"爆炸：\s*造成\s*(?<v>\d+(?:\.\d+)?)\s*%\s*武器攻击伤害");
                int count = 1 + MatchInt(ProjectileCount, text);
                double decay = MatchDouble(ShotgunDecay, text, "v");
                double extra = MatchDouble(ExtraHitDamage, text, "v");
                if (smash <= 0 || projectile <= 0 || explosion <= 0 || basePct <= 0)
                {
                    return BreakSkillProfile.Neutral;
                }

                double perProjectileTotal = 1 + Math.Max(0, count - 1) * Math.Clamp(1.0 - decay / 100.0, 0.0, 1.0);
                double absolute = smash + projectile * perProjectileTotal + explosion * count;
                double factor = absolute / basePct * (1 + extra / 100.0);
                return new BreakSkillProfile(
                    factor,
                    0,
                    $"破击模式：猛击 {ComboSkillResolver.Pct(smash / 100)} + 投射物 {count} 发（衰减 {decay.ToString("0.##", CultureInfo.InvariantCulture)}% → {ComboSkillResolver.Pct(projectile / 100 * perProjectileTotal)}）+ 爆炸 {count} 次 {ComboSkillResolver.Pct(explosion / 100 * count)}"
                    + (extra > 0 ? $" × 消耗蓄能额外 +{extra.ToString("0.##", CultureInfo.InvariantCulture)}% 击中伤害" : string.Empty)
                    + $" = 等效面板倍率 {ComboSkillResolver.Pct(factor)}（面板 {ComboSkillResolver.Pct(basePct / 100)}）");
            }

            case "Frost_Impact":
            {
                double perWave = MatchDouble(WavePerHit, text, "v");
                string simple = skill.SimpleText;
                int extraWaves = 0;
                Match wm = ExtraWaves.Match(simple);
                if (wm.Success)
                {
                    extraWaves = ParseChineseNumber(wm.Groups["w"].Value);
                }

                if (extraWaves <= 0)
                {
                    extraWaves = 3;
                }

                if (perWave <= 0)
                {
                    return BreakSkillProfile.Neutral;
                }

                int waves = 1 + extraWaves;
                double perWaveFactor = 1 + perWave / 100.0;
                double sum = 0;
                double current = 1.0;
                for (int i = 0; i < waves; i++)
                {
                    sum += current;
                    current *= perWaveFactor;
                }

                return new BreakSkillProfile(
                    sum,
                    0,
                    $"破击模式：{waves} 波冰刺（基础 1 + 额外 {extraWaves} 波），每波 +{perWave.ToString("0.##", CultureInfo.InvariantCulture)}% 击中伤害（叠乘）→ 等效面板倍率 {ComboSkillResolver.Pct(sum)}（面板 {ComboSkillResolver.Pct(basePct / 100)}）");
            }

            case "Charged_Pummel":
            {
                double smash = MatchPct(text, @"猛击：\s*造成\s*(?<v>\d+(?:\.\d+)?)\s*%\s*武器攻击伤害");
                double perLayer = MatchDouble(PummelPerStack, text, "v");
                int maxStacks = MatchInt(MaxStacks, text);
                double field = MatchPct(text, @"电场：\s*造成\s*(?<v>\d+(?:\.\d+)?)\s*%\s*武器攻击伤害");
                double duration = MatchDouble(FieldDuration, text, "v", 2);
                double perStackDuration = MatchDouble(FieldPerStackDuration, text, "v");
                double interval = MatchDouble(FieldInterval, text, "v", 0.3);
                if (smash <= 0 || basePct <= 0)
                {
                    return BreakSkillProfile.Neutral;
                }

                double smashFactor = 1 + Math.Max(0, maxStacks) * perLayer / 100.0;
                int hits = interval > 1e-9
                    ? (int)Math.Floor((duration + maxStacks * perStackDuration) / interval + 1e-9)
                    : 0;
                double absolute = smash * smashFactor + field * Math.Max(0, hits);
                double factor = absolute / basePct;
                return new BreakSkillProfile(
                    factor,
                    0,
                    $"破击模式：猛击 {ComboSkillResolver.Pct(smash / 100)} ×（1 + {maxStacks} 层 × {perLayer.ToString("0.##", CultureInfo.InvariantCulture)}%）= {ComboSkillResolver.Pct(smash / 100 * smashFactor)}"
                    + (field > 0 && hits > 0
                        ? $" + 电场 {hits} 跳 × {ComboSkillResolver.Pct(field / 100)} = {ComboSkillResolver.Pct(field / 100 * hits)}"
                        : string.Empty)
                    + $" → 等效面板倍率 {ComboSkillResolver.Pct(factor)}（面板 {ComboSkillResolver.Pct(basePct / 100)}）");
            }

            case "Savage_Charge":
            {
                double strike = MatchPct(text, @"野蛮打击：\s*造成\s*(?<v>\d+(?:\.\d+)?)\s*%\s*武器攻击伤害");
                double extra = MatchDouble(ExtraHitDamage, text, "v");
                if (strike <= 0 || basePct <= 0)
                {
                    return BreakSkillProfile.Neutral;
                }

                double factor = strike / basePct * (1 + extra / 100.0);
                return new BreakSkillProfile(
                    factor,
                    0,
                    $"破击模式：满引导野蛮打击 {ComboSkillResolver.Pct(strike / 100)}"
                    + (extra > 0 ? $" × 消耗蓄能额外 +{extra.ToString("0.##", CultureInfo.InvariantCulture)}% 击中伤害" : string.Empty)
                    + $" = 等效面板倍率 {ComboSkillResolver.Pct(factor)}（面板 {ComboSkillResolver.Pct(basePct / 100)}）");
            }

            case "Groundshaker":
            {
                double second = MatchPct(text, @"地裂二次伤害：\s*造成\s*(?<v>\d+(?:\.\d+)?)\s*%\s*武器攻击伤害");
                if (second <= 0 || basePct <= 0)
                {
                    return BreakSkillProfile.Neutral;
                }

                double factor = (basePct + second) / basePct;
                return new BreakSkillProfile(
                    factor,
                    0,
                    $"破击模式：地裂 {ComboSkillResolver.Pct(basePct / 100)} + 地裂二次伤害 {ComboSkillResolver.Pct(second / 100)} = 等效面板倍率 {ComboSkillResolver.Pct(factor)}（面板 {ComboSkillResolver.Pct(basePct / 100)}）");
            }

            default:
                return BreakSkillProfile.Neutral;
        }
    }

    private static double ParseBaseMultiplier(Skill skill, int level)
    {
        string? raw = skill.DamageSummaryAt(level) ?? skill.Stat("伤害倍率");
        if (raw is null)
        {
            return 1.0;
        }

        Match m = BaseMultiplier.Match(raw);
        return m.Success && double.TryParse(m.Groups["v"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double pct)
            ? Math.Max(0.0, pct / 100.0)
            : 1.0;
    }

    private static double MatchPct(string text, string pattern)
    {
        Match m = Regex.Match(text, pattern, RegexOptions.CultureInvariant, RegexTimeout);
        return m.Success && double.TryParse(m.Groups["v"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0;
    }

    private static int MatchInt(Regex regex, string text)
    {
        Match m = regex.Match(text);
        return m.Success && int.TryParse(m.Groups["n"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : 0;
    }

    private static double MatchDouble(Regex regex, string text, string group, double fallback = 0)
    {
        Match m = regex.Match(text);
        return m.Success && double.TryParse(m.Groups[group].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : fallback;
    }

    private static int ParseChineseNumber(string value)
    {
        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n))
        {
            return n;
        }

        return value switch
        {
            "一" => 1,
            "二" => 2,
            "两" => 2,
            "三" => 3,
            "四" => 4,
            "五" => 5,
            "六" => 6,
            "七" => 7,
            "八" => 8,
            "九" => 9,
            "十" => 10,
            _ => 0,
        };
    }
}
