using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 一条「+N XX技能等级」词缀来源（来自词缀列表中的一行，如「+1 火焰技能等级」「+(3-4) 主动技能等级」）。
/// <see cref="Multiplier"/> 为天赋节点点数的放大倍数（TierBadge 形如「3/3 点」时取 3）。
/// </summary>
public sealed record SkillLevelBonusSource(
    string SourceTab,
    string ItemTitle,
    string SourceBadge,
    string SlotLabel,
    string TierBadge,
    string AffixName,
    string Text,
    string Category,
    double Value,
    int Multiplier)
{
    /// <summary>该条来源计入的实际等级增量（区间取上限、符号保留，再乘天赋点数）。</summary>
    public double TotalValue => Value * Multiplier;
}

/// <summary>
/// 某个技能按词缀加成后的实际等级与「超 20 级额外增伤」快照。
/// <para>
/// 口径（2026-12-27 用户描述）：击败敌人获取经验最多 20 级；词缀等特殊效果使实际等级超过 20 级后，
/// 技能基础伤害与召唤物基础伤害不再变化（数据取值封顶到该技能收录上限 <see cref="DataLevel"/>），
/// 每超过 1 级该技能及其召唤物额外增伤：
/// 21 ~ 30 级每级 ×1.10（逐级叠乘），31 级及以上每级 ×1.08（逐级叠乘）。
/// </para>
/// </summary>
public sealed record SkillLevelSnapshot(
    string SkillName,
    int BaseLevel,
    int BonusLevel,
    int EffectiveLevel,
    int DataLevel,
    int Tier1Levels,
    int Tier2Levels,
    double ExtraDamageFactor,
    IReadOnlyList<SkillLevelBonusSource> Sources)
{
    /// <summary>是否存在词缀等级加成（正负均算）。</summary>
    public bool HasBonus => BonusLevel != 0;

    /// <summary>是否触发「超过 20 级」额外增伤。</summary>
    public bool HasExtraDamage => ExtraDamageFactor > 1.0 + 1e-12;

    /// <summary>超过 20 级部分折算的额外增伤百分比（如 ×1.21 → +21%）。</summary>
    public double ExtraDamagePercent => (ExtraDamageFactor - 1.0) * 100.0;

    /// <summary>供 UI / 公式提示展示的等级与增伤说明。</summary>
    public string Describe()
    {
        string levelPart = BonusLevel == 0
            ? $"实际 Lv.{EffectiveLevel}（面板 Lv.{BaseLevel}）"
            : $"实际 Lv.{EffectiveLevel}（面板 Lv.{BaseLevel} {(BonusLevel > 0 ? "+" : "-")} 词缀 {Math.Abs(BonusLevel)} 级）";
        if (!HasExtraDamage)
        {
            return levelPart + "，未超过 20 级，无技能等级额外增伤";
        }

        string tierPart = Tier2Levels > 0
            ? $"21~30 级 {Tier1Levels} 级 × 1.10 叠乘 × 31 级及以上 {Tier2Levels} 级 × 1.08 叠乘 = ×{FormatFactor(ExtraDamageFactor)}"
            : $"21~30 级 {Tier1Levels} 级 × 1.10 叠乘 = ×{FormatFactor(ExtraDamageFactor)}";
        return $"{levelPart}；技能等级额外增伤：{tierPart}";
    }

    private static string FormatFactor(double value)
        => value.ToString("0.####", CultureInfo.InvariantCulture);
}

/// <summary>
/// 技能等级加成解析器：从词缀列表扫描「+N XX技能等级」词缀，按技能类型 / 标签匹配后汇总到实际等级，
/// 并计算超过 20 级的额外增伤乘区（该技能与其召唤的召唤物同享，独立叠乘在最终伤害上）。
/// <list type="bullet">
///   <item>整行匹配「数值 + 类别 + 技能等级」，带条件 / 说明的文本行（如「每 +1 法术技能等级，…」「没有护盾时，-5 光环技能等级」）不计入。</item>
///   <item>区间取上限（与项目其他词缀解析一致），保留正负号；天赋节点按已投入点数放大。</item>
///   <item>类别匹配：主动 / 被动 / 辅助按技能类型；攻击 / 法术 / 元素 / 投射物 / 近战等按技能标签；
///     「核心」匹配主动第 1 技能栏技能（官方「核心技能」定义：第 1 个主动技能栏中的主动技能；由调用方通过 <c>isCoreSkill</c> 传入槽位信息）；「召唤召唤物的」匹配含「召唤」标签或有召唤物技能的非辅助技能；
///     「攻击投射物 / 法术投射物 / 直射投射物」为组合标签。</item>
///   <item>「角色 · 英雄特性」分组由 <see cref="HeroTraitEffectBuilder"/> 专属解析，这里跳过。</item>
/// </list>
/// </summary>
public static class SkillLevelResolver
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    /// <summary>「+N 类别技能等级」「+(3-4) 类别技能等级」「(-3--2) 类别技能等级」整行匹配。</summary>
    private static readonly Regex BonusLineRegex = new(
        @"^\s*(?<outer>[+-])?\s*(?:\(\s*(?<lo>[+-]?\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>[+-]?\d+(?:\.\d+)?)\s*\)|(?<num>[+-]?\d+(?:\.\d+)?))\s*(?<category>[^\d，,；;：:()\n/]+?)技能等级\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        RegexTimeout);

    /// <summary>天赋节点点数额度（如「3/3 点」），用于把节点上的技能等级词缀按点数放大。</summary>
    private static readonly Regex TalentPointsBadgePattern = new(
        @"^\s*(?<pts>\d+)\s*/\s*\d+\s*点",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        RegexTimeout);

    /// <summary>直接对应技能标签的类别。</summary>
    private static readonly HashSet<string> TagCategories = new(StringComparer.Ordinal)
    {
        "攻击", "法术", "火焰", "冰冷", "闪电", "物理", "腐蚀", "投射物", "近战",
        "激发", "贯注", "防护", "位移", "持续", "射线", "地面", "光环", "魔灵", "智械", "召唤",
        "触发", "范围", "力量", "敏捷",
    };

    /// <summary>特殊类别（按技能类型 / 复合标签 / 召唤物归属判断）。</summary>
    private static readonly HashSet<string> SpecialCategories = new(StringComparer.Ordinal)
    {
        "全部", "主动", "被动", "辅助", "核心", "召唤召唤物的", "攻击投射物", "法术投射物", "直射投射物",
    };

    /// <summary>当前全部已知类别（未知类别视为说明 / 条件文本，不计入）。</summary>
    public static IReadOnlyCollection<string> KnownCategories { get; } = TagCategories.Concat(SpecialCategories).ToArray();

    /// <summary>从词缀列表扫描所有技能等级加成来源（跳过英雄特性分组，逐行按类别识别）。</summary>
    public static IReadOnlyList<SkillLevelBonusSource> CollectSources(BuildAffixList? list)
    {
        if (list is null)
        {
            return Array.Empty<SkillLevelBonusSource>();
        }

        var result = new List<SkillLevelBonusSource>();
        foreach (BuildAffixGroup group in list.Groups)
        {
            if (BuildAffixListBuilder.IsHeroTraitGroup(group))
            {
                continue;
            }

            foreach (BuildAffixLine line in group.Lines)
            {
                if (line.IsEmpty || string.IsNullOrWhiteSpace(line.EffectiveCalculationText))
                {
                    continue;
                }

                int mult = PointsMultiplier(line.TierBadge);
                foreach (string part in SplitSegments(line.EffectiveCalculationText))
                {
                    if (!TryParseSegment(part, out string category, out double value))
                    {
                        continue;
                    }

                    result.Add(new SkillLevelBonusSource(
                        group.SourceTab,
                        group.ItemTitle,
                        group.SourceBadge,
                        line.SlotLabel,
                        line.TierBadge,
                        line.Name,
                        line.Text,
                        category,
                        value,
                        mult));
                }
            }
        }

        return result;
    }

    /// <summary>
    /// 计算某技能的实际等级与额外增伤：实际等级 = 面板等级 + 匹配该技能的「+N XX技能等级」合计（保留正负号）。
    /// </summary>
    /// <param name="skill">要解析的技能。</param>
    /// <param name="baseLevel">面板基础等级。</param>
    /// <param name="list">词缀列表（allSources 为空时从中收集等级加成）。</param>
    /// <param name="allSources">预先收集的等级加成来源。</param>
    /// <param name="isCoreSkill">该技能是否位于主动第 1 技能栏（核心技能槽位）；缺省 false 时「核心技能等级」词缀不匹配。</param>
    public static SkillLevelSnapshot Resolve(
        Skill skill,
        int baseLevel,
        BuildAffixList? list = null,
        IReadOnlyList<SkillLevelBonusSource>? allSources = null,
        bool isCoreSkill = false)
    {
        ArgumentNullException.ThrowIfNull(skill);
        int baseClamped = Math.Max(1, baseLevel);
        IReadOnlyList<SkillLevelBonusSource> pool = allSources ?? CollectSources(list);

        var matched = new List<SkillLevelBonusSource>();
        double total = 0;
        foreach (SkillLevelBonusSource src in pool)
        {
            if (!Matches(skill, src.Category, isCoreSkill))
            {
                continue;
            }

            matched.Add(src);
            total += src.TotalValue;
        }

        int bonus = (int)Math.Round(total, MidpointRounding.AwayFromZero);
        // 专属辅助（华贵 / 崇高）只有 Lv.1 ~ Lv.5：词缀等级加成同样夹到 1 ~ 5（不会超过 5 级）
        int maxEffective = skill.IsSpecialSupport ? skill.MaxLevel : GameConstants.MaxEffectiveSkillLevel;
        int effective = Math.Clamp(baseClamped + bonus, 1, maxEffective);
        int dataLevel = Math.Clamp(effective, 1, skill.MaxLevel);
        return new SkillLevelSnapshot(
            skill.Name,
            baseClamped,
            bonus,
            effective,
            dataLevel,
            Tier1LevelsFor(effective),
            Tier2LevelsFor(effective),
            ExtraDamageFactorFor(effective),
            matched);
    }

    /// <summary>21 ~ 30 级区间内的级数（每级 ×1.10）。</summary>
    public static int Tier1LevelsFor(int level)
        => level <= GameConstants.SkillLevelBaseCap ? 0 : Math.Min(level, GameConstants.SkillLevelTier1Max) - GameConstants.SkillLevelBaseCap;

    /// <summary>31 级及以上的级数（每级 ×1.08）。</summary>
    public static int Tier2LevelsFor(int level)
        => Math.Max(0, level - GameConstants.SkillLevelTier1Max);

    /// <summary>
    /// 超过 20 级的额外增伤乘区：21 ~ 30 级每级 ×1.10 逐级叠乘，31 级及以上每级 ×1.08 逐级叠乘；
    /// 20 级及以下为 ×1。
    /// </summary>
    public static double ExtraDamageFactorFor(int level)
    {
        int tier1 = Tier1LevelsFor(level);
        int tier2 = Tier2LevelsFor(level);
        if (tier1 == 0 && tier2 == 0)
        {
            return 1.0;
        }

        return Math.Pow(1 + GameConstants.SkillLevelTier1ExtraPerLevel, tier1)
            * Math.Pow(1 + GameConstants.SkillLevelTier2ExtraPerLevel, tier2);
    }

    /// <summary>判断某技能是否匹配「N 类别技能等级」词缀类别。</summary>
    public static bool Matches(Skill skill, string category, bool isCoreSkill = false)
    {
        ArgumentNullException.ThrowIfNull(skill);
        if (string.IsNullOrEmpty(category))
        {
            return false;
        }

        switch (category)
        {
            case "全部":
                return true;
            case "主动":
                return skill.Kind == SkillKind.Active;
            case "被动":
                return skill.Kind == SkillKind.Passive;
            case "辅助":
                return skill.Kind == SkillKind.Support;
            case "核心":
                // 官方定义（tlidb 技能栏位）：第 1 个主动技能栏中装备的主技能称为核心技能（非魔灵三阶段标签）
                return isCoreSkill && skill.Kind == SkillKind.Active;
            case "召唤召唤物的":
                return skill.Kind != SkillKind.Support
                    && (skill.HasTag("召唤") || skill.MinionSkills.Count > 0);
            case "攻击投射物":
                return skill.HasTag("攻击") && skill.HasTag("投射物");
            case "法术投射物":
                return skill.HasTag("法术") && skill.HasTag("投射物");
            case "直射投射物":
                return skill.HasTag("直射") && skill.HasTag("投射物");
            default:
                return TagCategories.Contains(category) && skill.HasTag(category);
        }
    }

    /// <summary>解析单个文本段（一行或「 / 」分隔的一段）是否为「+N 类别技能等级」。</summary>
    public static bool TryParseSegment(string segment, out string category, out double value)
    {
        category = string.Empty;
        value = 0;
        if (string.IsNullOrWhiteSpace(segment))
        {
            return false;
        }

        Match match = BonusLineRegex.Match(segment.Trim());
        if (!match.Success)
        {
            return false;
        }

        string cat = match.Groups["category"].Value.Trim();
        if (!TagCategories.Contains(cat) && !SpecialCategories.Contains(cat))
        {
            return false;
        }

        string numberText = match.Groups["hi"].Success ? match.Groups["hi"].Value : match.Groups["num"].Value;
        if (!double.TryParse(numberText, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed)
            || double.IsNaN(parsed) || double.IsInfinity(parsed))
        {
            return false;
        }

        if (match.Groups["outer"].Value == "-" && !numberText.StartsWith('-'))
        {
            parsed = -Math.Abs(parsed);
        }

        category = cat;
        value = parsed;
        return true;
    }

    private static IEnumerable<string> SplitSegments(string text)
    {
        foreach (string line in text.Split('\n'))
        {
            foreach (string part in line.Split(" / ", StringSplitOptions.None))
            {
                string trimmed = part.Trim();
                if (trimmed.Length > 0)
                {
                    yield return trimmed;
                }
            }
        }
    }

    private static int PointsMultiplier(string tierBadge)
    {
        if (string.IsNullOrEmpty(tierBadge))
        {
            return 1;
        }

        Match match = TalentPointsBadgePattern.Match(tierBadge);
        if (match.Success
            && int.TryParse(match.Groups["pts"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int points)
            && points > 0)
        {
            return points;
        }

        return 1;
    }
}
