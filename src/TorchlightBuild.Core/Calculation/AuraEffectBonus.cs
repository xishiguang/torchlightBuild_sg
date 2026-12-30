using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Items;

namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 一条只作用于指定光环技能的「专属光环效果」词缀（如「+(20-30)% 暴虐光环效果」「+120% 狂猛光环效果」）。
/// <see cref="Value"/> 已按区间取上限并乘天赋点数（<see cref="AuraEffectBonus.CollectSpecific"/> 内完成）。
/// </summary>
public sealed record AuraEffectModifier(
    string SkillName,
    double Value,
    string SourceTab,
    string ItemTitle,
    string SourceBadge,
    string SlotLabel,
    string TierBadge,
    string AffixName,
    string Text);

/// <summary>
/// 光环技能享受光环效果加成的口径与工具：
/// <list type="bullet">
///   <item>通用「光环效果」= (100% + 通用普通提高% 合计) × Π(1 + 额外光环效果% ÷ 100)，行值 = 实际 − 100
///         （<see cref="AffixStatCalculator.CalculateAuraEffect"/>，仅统计通用词缀，专属光环效果不计入该行）；</item>
///   <item>专属「X% 技能名光环效果」按普通提高并入同名光环技能，再一同乘通用额外乘区：
///         实际 = (100 + 通用普通 + 专属普通) × 通用额外乘区；</item>
///   <item>光环技能效果行中的效果数值按「实际光环效果 ÷ 100」放大后写入词缀列表，后续全部解析（伤害 / 属性 / 来源明细）自动生效；
///         含「光环效果」或「不受光环效果影响」的行原样保留，条件参数（米 / 个 / 秒 / 次 / 层等）不放大。</item>
/// </list>
/// </summary>
public static class AuraEffectBonus
{
    // 与 AffixStatCalculator.NumAlternation 同口径：兼容括号区间与 en-dash，区间取上限
    private const string NumberOrRange =
        @"(?:\(\s*(?<lo>[+-]?\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>[+-]?\d+(?:\.\d+)?)\s*\)|(?<num>[+-]?\d+(?:\.\d+)?))";

    private static readonly Regex SpecificPattern = new(
        @"(?:(?<outer>[+-])\s*)?" + NumberOrRange + @"\s*%\s*(?<label>[\u4e00-\u9fff]+(?:\s[\u4e00-\u9fff]+)?)\s*光环效果",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static readonly Regex TalentPointsBadgePattern = new(
        @"^\s*(?<pts>\d+)\s*/\s*\d+\s*点",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static readonly Regex PercentValuePattern = new(
        @"(?<lead>\s*)(?<sign>[+-])?(?<gap>\s*)(?<num>\d+(?:\.\d+)?)(?<tail>\s*)%",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static readonly Regex FlatValuePattern = new(
        @"(?<lead>\s*)(?<sign>[+-])(?<gap>\s*)(?<num>\d+(?:\.\d+)?)(?=\s*(?:点)?(?:生命每秒自然回复|魔力每秒自然回复|每秒施加加剧值|最大护盾|护甲值|闪避值))",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static readonly string[] ExcludedTokens =
        { "不受", "该技能", "被辅助技能", "几率", "上限", "每", "时，", "时,", "否则" };

    /// <summary>
    /// 从词缀列表中收集「X% 技能名光环效果」形式的专属光环效果词缀（跳过英雄特性分组与条件 / 辅助归属文本）。
    /// 区间取上限；天赋节点（TierBadge 形如「3/3 点」）按投入点数放大。
    /// </summary>
    public static IReadOnlyList<AuraEffectModifier> CollectSpecific(BuildAffixList affixList)
    {
        ArgumentNullException.ThrowIfNull(affixList);
        var result = new List<AuraEffectModifier>();
        foreach (BuildAffixGroup group in affixList.Groups)
        {
            if (BuildAffixListBuilder.IsHeroTraitGroup(group))
            {
                continue;
            }

            foreach (BuildAffixLine line in group.Lines)
            {
                if (line.IsEmpty || string.IsNullOrWhiteSpace(line.Text))
                {
                    continue;
                }

                int multiplier = PointsMultiplier(line.TierBadge);
                foreach (string rawLine in line.Text.Split('\n'))
                {
                    string segment = rawLine.Trim();
                    if (segment.Length == 0 || IsExcludedSegment(segment))
                    {
                        continue;
                    }

                    foreach (Match match in SpecificPattern.Matches(segment))
                    {
                        if (!TryReadValue(match, out double value) || value == 0)
                        {
                            continue;
                        }

                        string skillName = match.Groups["label"].Value.Trim();
                        result.Add(new AuraEffectModifier(
                            skillName,
                            value * multiplier,
                            group.SourceTab,
                            group.ItemTitle,
                            group.SourceBadge,
                            line.SlotLabel,
                            line.TierBadge,
                            line.Name,
                            segment));
                    }
                }
            }
        }

        return result;
    }

    /// <summary>
    /// 某个技能是否享受某条专属光环效果词缀（A5 精密优先）：
    /// <list type="bullet">
    ///   <item><paramref name="equippedAuraNames"/> 为 <c>null</c> 时退回精确同名匹配（仅用于不感知已装备光环的旧调用 / 单测）；</item>
    ///   <item>传入已装备光环名集合时：若已装备「精密 {词缀目标}」→ 只作用于「精密 {词缀目标}」（即使同时装备普通版也仅精密版生效）；</item>
    ///   <item>否则若已装备普通「{词缀目标}」→ 只作用于普通版；</item>
    ///   <item>两者都未装备 → 不生效；其它光环不受影响。</item>
    /// </list>
    /// </summary>
    public static bool MatchesSkillName(
        AuraEffectModifier modifier, string skillName, IReadOnlyCollection<string>? equippedAuraNames = null)
    {
        if (equippedAuraNames is null)
        {
            return string.Equals(modifier.SkillName, skillName, StringComparison.Ordinal);
        }

        string baseName = modifier.SkillName;
        string preciseName = "精密 " + baseName;
        if (equippedAuraNames.Contains(preciseName))
        {
            return string.Equals(skillName, preciseName, StringComparison.Ordinal);
        }

        if (equippedAuraNames.Contains(baseName))
        {
            return string.Equals(skillName, baseName, StringComparison.Ordinal);
        }

        return false;
    }

    /// <summary>某个技能的专属光环效果普通提高合计（%）；传入 <paramref name="equippedAuraNames"/> 时按「同名或精密、精密优先」规则匹配。</summary>
    public static double SumForSkill(
        IReadOnlyList<AuraEffectModifier> modifiers, string skillName, IReadOnlyCollection<string>? equippedAuraNames = null)
    {
        double sum = 0;
        foreach (AuraEffectModifier modifier in modifiers)
        {
            if (MatchesSkillName(modifier, skillName, equippedAuraNames))
            {
                sum += modifier.Value;
            }
        }

        return sum;
    }

    /// <summary>
    /// 某个光环技能的实际光环效果（%，100 为基准）：
    /// (100 + 通用普通提高 + 专属普通提高) × 通用额外乘区 = 通用实际值 + 专属普通提高 × 通用额外乘区。
    /// </summary>
    public static double ResolveActualPercent(StatAffixResult genericAuraEffect, double specificPercent)
    {
        ArgumentNullException.ThrowIfNull(genericAuraEffect);
        double genericActual = genericAuraEffect.ResultValue + 100.0;
        double actual = genericActual + specificPercent * genericAuraEffect.ExtraFactor;
        return Math.Max(0, actual);
    }

    /// <summary>光环技能效果数值的放大倍数（实际光环效果 ÷ 100）。</summary>
    public static double ResolveFactor(StatAffixResult genericAuraEffect, double specificPercent)
        => ResolveActualPercent(genericAuraEffect, specificPercent) / 100.0;

    /// <summary>
    /// 按光环效果倍数放大一行光环技能效果文本中的效果数值：
    /// 百分比数值与带效果标签的固定值（生命 / 魔力每秒自然回复、每秒施加加剧值、最大护盾、护甲值、闪避值）参与缩放，
    /// 保留原符号与最多两位小数；含「光环效果」或「不受光环效果影响」的行原样返回；「10 米 / 8 个 / 4 秒 / 40 次 / 5 层」等条件参数不缩放。
    /// </summary>
    public static string ScaleText(string text, double factor)
    {
        if (string.IsNullOrEmpty(text) || Math.Abs(factor - 1.0) < 1e-9)
        {
            return text;
        }

        if (text.Contains("光环效果", StringComparison.Ordinal))
        {
            return text;
        }

        string scaled = PercentValuePattern.Replace(text, m => ScaleValueMatch(m, factor, "%"));
        return FlatValuePattern.Replace(scaled, m => ScaleValueMatch(m, factor, string.Empty));
    }

    private static string ScaleValueMatch(Match match, double factor, string suffix)
    {
        if (!double.TryParse(match.Groups["num"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
        {
            return match.Value;
        }

        double scaled = Math.Round(value * factor, 2, MidpointRounding.AwayFromZero);
        if (scaled < 0)
        {
            scaled = 0;
        }

        string sign = match.Groups["sign"].Value;
        if (scaled == 0 && sign == "-")
        {
            sign = string.Empty;
        }

        return match.Groups["lead"].Value + sign + match.Groups["gap"].Value
            + scaled.ToString("0.##", CultureInfo.InvariantCulture) + suffix;
    }

    private static bool TryReadValue(Match match, out double value)
    {
        value = 0;
        Group hi = match.Groups["hi"];
        Group num = match.Groups["num"];
        string raw = hi.Success ? hi.Value : num.Success ? num.Value : string.Empty;
        if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
        {
            return false;
        }

        if (match.Groups["outer"].Value == "-")
        {
            parsed = -parsed;
        }

        value = parsed;
        return true;
    }

    private static bool IsExcludedSegment(string segment)
    {
        foreach (string token in ExcludedTokens)
        {
            if (segment.Contains(token, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static int PointsMultiplier(string tierBadge)
    {
        if (string.IsNullOrEmpty(tierBadge))
        {
            return 1;
        }

        Match match = TalentPointsBadgePattern.Match(tierBadge);
        return match.Success
            && int.TryParse(match.Groups["pts"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int points)
            && points > 0
            ? points
            : 1;
    }
}
