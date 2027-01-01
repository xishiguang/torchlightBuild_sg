using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Equipment;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 单条传奇词缀的专用解析（2027-01-01 需求）：诅咒等级换算、战吼光环等级换算、投射物速度 / 技能范围互相转换、
/// 灼热 / 烈焰充能等「拥有 N 级技能」型词缀。
/// <para>
/// 统一口径：
/// <list type="bullet">
///   <item>技能等级区间一律取上限（<c>(16-25) 级</c> → 25 级），技能效果从 <see cref="SkillDatabase"/> 对应技能文本读取，不硬编码数值。</item>
///   <item>诅咒等级按「被诅咒的敌人额外 +X% 受到…伤害」读取诅咒技能文本；诅咒效果按常驻计算，不做覆盖率折减。</item>
///   <item>「触发 N 级狂猛战吼」默认常驻：按上限 8 层（满层 8 个敌人）折算挥斩技能伤害与挥斩技能异常伤害的额外增伤。</item>
/// </list>
/// </para>
/// </summary>
public static class LegendaryAffixResolver
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    private const string LevelToken =
        @"(?:\(\s*(?<lo>\d+)\s*[-~–—]\s*(?<hi>\d+)\s*\)|(?<n>\d+))";

    // 「你受到 (25-30) 级炽热诅咒」「周围 10 米内敌人受到 (16-20) 级蚀骨之寒诅咒」「哨卫周围 8 米的敌人受到 40 级胆怯诅咒」
    private static readonly Regex CurseLevelRegex = new(
        @"受到\s*" + LevelToken + @"\s*级\s*(?<curse>炽热|蚀骨之寒|胆怯)诅咒",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「你拥有 (21-30) 级烈焰充能」
    private static readonly Regex ChargedFlamesLevelRegex = new(
        @"你拥有\s*" + LevelToken + @"\s*级\s*烈焰充能",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「击中敌人时，触发 (16-25) 级狂猛战吼，间隔 8 秒」
    private static readonly Regex WarcryLevelRegex = new(
        @"触发\s*" + LevelToken + @"\s*级\s*狂猛战吼",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「对于投射物速度的加成的 (80-95)% 同样作用于投射物伤害」
    private static readonly Regex ProjectileSpeedToDamageRegex = new(
        @"对于?投射物速度的加成的\s*(?:\(\s*(?<lo>\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>\d+(?:\.\d+)?)\s*\)|(?<n>\d+(?:\.\d+)?))\s*%\s*同样作用于投射物伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「技能范围的增加和减少的 (20-25)% 同样作用于投射物速度」
    private static readonly Regex SkillRangeToProjectileSpeedRegex = new(
        @"技能范围的增加和减少的\s*(?:\(\s*(?<lo>\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>\d+(?:\.\d+)?)\s*\)|(?<n>\d+(?:\.\d+)?))\s*%\s*同样作用于投射物速度",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex ExtraTakenPercentRegex = new(
        @"额外\s*\+?\s*(?<v>\d+(?:\.\d+)?)\s*%\s*受到的",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex WarcryHitRegex = new(
        @"每影响一个敌人[，,]?\s*额外\s*\+?\s*(?<per>\d+(?:\.\d+)?)\s*%\s*挥斩技能伤害[，,]\s*上限\s*(?<cap>\d+)\s*层",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex WarcryAilmentRegex = new(
        @"每影响一个敌人[，,]?\s*额外\s*\+?\s*(?<per>\d+(?:\.\d+)?)\s*%\s*挥斩技能造成的异常伤害[，,]?\s*上限\s*(?<cap>\d+)\s*层",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex ExtraFireDamageRegex = new(
        @"额外\s*\+?\s*(?<v>\d+(?:\.\d+)?)\s*%\s*火焰伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「如果装备了鞋子，额外 N% 伤害和召唤物伤害」（2027-01-01）
    private static readonly Regex BootsDamageExtraRegex = new(
        @"如果装备了鞋子[，,]?\s*额外\s*(?<sign>[+-])?\s*(?:\(\s*(?<lo>\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>\d+(?:\.\d+)?)\s*\)|(?<num>\d+(?:\.\d+)?))\s*%\s*伤害和召唤物伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「灵药技能持续期间，额外 N% 伤害和召唤物伤害」（2027-01-01）：与鞋子同族的「伤害和召唤物伤害」共享短语。
    private static readonly Regex ElixirSharedDamageExtraRegex = new(
        @"灵药技能持续期间[，,]?\s*额外\s*(?<sign>[+-])?\s*(?:\(\s*(?<lo>\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>\d+(?:\.\d+)?)\s*\)|(?<num>\d+(?:\.\d+)?))\s*%\s*伤害和召唤物伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>是否装备了鞋子（装备分组分类为鞋子 / 徽标为鞋子且存在有效词缀行）。</summary>
    public static bool HasEquippedBoots(BuildAffixList list)
    {
        ArgumentNullException.ThrowIfNull(list);
        foreach (BuildAffixGroup group in list.Groups)
        {
            if (group.Category != EquipmentCategory.Boots
                && !string.Equals(group.SourceBadge, "鞋子", StringComparison.Ordinal))
            {
                continue;
            }

            foreach (BuildAffixLine line in group.Lines)
            {
                if (!line.IsEmpty && !string.IsNullOrWhiteSpace(line.Text))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>「如果装备了鞋子，额外 N% 伤害和召唤物伤害」的额外伤害% 合计（未装备鞋子时为 0）。</summary>
    public static double ResolveBootsDamageExtraPercent(BuildAffixList list)
    {
        ArgumentNullException.ThrowIfNull(list);
        if (!HasEquippedBoots(list)) return 0;
        double sum = 0;
        foreach ((_, _, string text) in EnumerateAffixTexts(list))
        {
            foreach (Match m in BootsDamageExtraRegex.Matches(text))
            {
                double v = m.Groups["hi"].Success ? ParseDouble(m.Groups["hi"].Value) : ParseDouble(m.Groups["num"].Value);
                if (m.Groups["sign"].Value == "-") v = -v;
                sum += v;
            }
        }

        return sum;
    }

    /// <summary>「灵药技能持续期间，额外 N% 伤害和召唤物伤害」的额外伤害% 合计（无则 0）。</summary>
    public static double ResolveElixirDamageAndSummonExtraPercent(BuildAffixList list)
    {
        ArgumentNullException.ThrowIfNull(list);
        double sum = 0;
        foreach ((_, _, string text) in EnumerateAffixTexts(list))
        {
            foreach (Match m in ElixirSharedDamageExtraRegex.Matches(text))
            {
                double v = m.Groups["hi"].Success ? ParseDouble(m.Groups["hi"].Value) : ParseDouble(m.Groups["num"].Value);
                if (m.Groups["sign"].Value == "-") v = -v;
                sum += v;
            }
        }

        return sum;
    }

    /// <summary>诅咒等级词缀解析结果（换算后的承伤提高%）。</summary>
    public sealed record CurseAffixTaken(
        bool IsSelfScorch,
        double FireTakenPercent,
        double ColdTakenPercent,
        double HitTakenPercent,
        IReadOnlyList<(string Source, double Percent)> Sources);

    /// <summary>常驻狂猛战吼折算的额外增伤（挥斩技能伤害 / 挥斩技能造成的异常伤害）。</summary>
    public sealed record WarcryExtra(double HitExtraPercent, double AilmentExtraPercent, double Level);

    /// <summary>
    /// 解析词缀列表中的等级型诅咒（炽热 / 蚀骨之寒 / 胆怯）并换算为承伤提高%。
    /// 炽热诅咒视为自身承受火焰伤害提高（计入火焰承伤）；蚀骨之寒使敌人受到冰冷伤害提高；胆怯使敌人受到击中伤害提高。
    /// </summary>
    public static CurseAffixTaken ResolveCurseTaken(BuildAffixList list)
    {
        ArgumentNullException.ThrowIfNull(list);
        double fire = 0, cold = 0, hit = 0;
        var sources = new List<(string, double)>();
        foreach ((BuildAffixGroup group, BuildAffixLine line, string text) in EnumerateAffixTexts(list))
        {
            foreach (Match m in CurseLevelRegex.Matches(text))
            {
                string curse = m.Groups["curse"].Value;
                double level = ReadLevel(m);
                if (level <= 0) continue;
                switch (curse)
                {
                    case "炽热":
                        fire += ResolveCurseTakenPercent("Scorch", level);
                        sources.Add((line.Name, ResolveCurseTakenPercent("Scorch", level)));
                        break;
                    case "蚀骨之寒":
                        cold += ResolveCurseTakenPercent("Biting_Cold", level);
                        sources.Add((line.Name, ResolveCurseTakenPercent("Biting_Cold", level)));
                        break;
                    case "胆怯":
                        hit += ResolveCurseTakenPercent("Timid", level);
                        sources.Add((line.Name, ResolveCurseTakenPercent("Timid", level)));
                        break;
                }
            }
        }

        return new CurseAffixTaken(fire > 0, fire, cold, hit, sources);
    }

    /// <summary>读取诅咒技能（Scorch / Biting_Cold / Timid）在指定等级的「被诅咒的敌人额外 +X% 受到…伤害」数值。</summary>
    public static double ResolveCurseTakenPercent(string curseSkillId, double level)
    {
        Skill? skill = SkillDatabase.Default.Find(curseSkillId);
        if (skill is null) return 0;
        int lv = Math.Clamp((int)Math.Round(level, MidpointRounding.AwayFromZero), 1, 21);
        string text = skill.TextAt(lv);
        Match m = ExtraTakenPercentRegex.Match(text);
        return m.Success && double.TryParse(m.Groups["v"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0;
    }

    /// <summary>「你拥有 N 级烈焰充能」换算的额外火焰伤害%（读取光环技能文本，区间取上限）。</summary>
    public static double ResolveChargedFlamesExtraFirePercent(BuildAffixList list)
    {
        ArgumentNullException.ThrowIfNull(list);
        foreach ((_, _, string text) in EnumerateAffixTexts(list))
        {
            Match m = ChargedFlamesLevelRegex.Match(text);
            if (!m.Success) continue;
            double level = ReadLevel(m);
            Skill? skill = SkillDatabase.Default.Find("Charged_Flames");
            if (skill is null) return 0;
            int lv = Math.Clamp((int)Math.Round(level, MidpointRounding.AwayFromZero), 1, 40);
            Match v = ExtraFireDamageRegex.Match(skill.TextAt(lv));
            if (v.Success && double.TryParse(v.Groups["v"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double pct))
            {
                return pct;
            }
        }

        return 0;
    }

    /// <summary>「击中敌人时，触发 N 级狂猛战吼」常驻满层折算：挥斩技能伤害 / 挥斩技能异常伤害额外增伤%。</summary>
    public static WarcryExtra ResolveWarcry(BuildAffixList list)
    {
        ArgumentNullException.ThrowIfNull(list);
        foreach ((_, _, string text) in EnumerateAffixTexts(list))
        {
            Match m = WarcryLevelRegex.Match(text);
            if (!m.Success) continue;
            double level = ReadLevel(m);
            Skill? skill = SkillDatabase.Default.Find("Fearless_Warcry");
            if (skill is null) return new WarcryExtra(0, 0, level);
            int lv = Math.Clamp((int)Math.Round(level, MidpointRounding.AwayFromZero), 1, 21);
            string skillText = skill.TextAt(lv);
            double hit = 0, ailment = 0;
            Match hitMatch = WarcryHitRegex.Match(skillText);
            if (hitMatch.Success)
            {
                hit = ParseDouble(hitMatch.Groups["per"].Value) * ParseDouble(hitMatch.Groups["cap"].Value);
            }

            Match ailmentMatch = WarcryAilmentRegex.Match(skillText);
            if (ailmentMatch.Success)
            {
                ailment = ParseDouble(ailmentMatch.Groups["per"].Value) * ParseDouble(ailmentMatch.Groups["cap"].Value);
            }

            return new WarcryExtra(hit, ailment, level);
        }

        return new WarcryExtra(0, 0, 0);
    }

    /// <summary>「对于投射物速度的加成的 N% 同样作用于投射物伤害」的转换比例合计%（无则 0）。</summary>
    public static double ResolveProjectileSpeedToDamageRatio(BuildAffixList list)
    {
        ArgumentNullException.ThrowIfNull(list);
        double sum = 0;
        foreach ((_, _, string text) in EnumerateAffixTexts(list))
        {
            foreach (Match m in ProjectileSpeedToDamageRegex.Matches(text))
            {
                sum += ReadRangeUpper(m);
            }
        }

        return sum;
    }

    /// <summary>「技能范围的增加和减少的 N% 同样作用于投射物速度」的转换比例合计%（无则 0）。</summary>
    public static double ResolveSkillRangeToProjectileSpeedRatio(BuildAffixList list)
    {
        ArgumentNullException.ThrowIfNull(list);
        double sum = 0;
        foreach ((_, _, string text) in EnumerateAffixTexts(list))
        {
            foreach (Match m in SkillRangeToProjectileSpeedRegex.Matches(text))
            {
                sum += ReadRangeUpper(m);
            }
        }

        return sum;
    }

    private static IEnumerable<(BuildAffixGroup Group, BuildAffixLine Line, string Text)> EnumerateAffixTexts(BuildAffixList list)
    {
        foreach (BuildAffixGroup group in list.Groups)
        {
            if (BuildAffixListBuilder.IsHeroTraitGroup(group)) continue;
            foreach (BuildAffixLine line in group.Lines)
            {
                if (line.IsEmpty || !line.IncludeInCalculation || string.IsNullOrWhiteSpace(line.EffectiveCalculationText)) continue;
                yield return (group, line, line.EffectiveCalculationText);
            }
        }
    }

    private static double ReadLevel(Match m)
    {
        if (m.Groups["hi"].Success) return ParseDouble(m.Groups["hi"].Value);
        return ParseDouble(m.Groups["n"].Value);
    }

    private static double ReadRangeUpper(Match m)
    {
        if (m.Groups["hi"].Success) return ParseDouble(m.Groups["hi"].Value);
        return ParseDouble(m.Groups["n"].Value);
    }

    private static double ParseDouble(string s)
        => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0;
}
