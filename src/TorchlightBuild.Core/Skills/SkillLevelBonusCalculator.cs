using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Items;

namespace TorchlightBuild.Core.Skills;

/// <summary>一条来自词缀列表的技能等级加成（用于计算页明细）。</summary>
public sealed record SkillLevelBonusContribution(
    string SourceTab,
    string ItemTitle,
    string SourceBadge,
    string SlotLabel,
    string TierBadge,
    string AffixName,
    string Text,
    string Label,
    int Value);

/// <summary>
/// 汇总词缀列表中对某个技能生效的技能等级加成：
/// <list type="bullet">
/// <item>「全部技能等级」对所有技能生效；</item>
/// <item>「{技能标签}技能等级」按技能标签精确匹配（爆裂：攻击 / 近战 / 物理 / 触发 / 范围 / 力量 / 敏捷）；</item>
/// <item>只识别独立成行的「+N …技能等级」词条，条件句（以“每 / 如果 / 最近”等开头）不在此处计入。</item>
/// </list>
/// </summary>
public static class SkillLevelBonusCalculator
{
    private static readonly Regex LevelPattern = new(
        @"^\s*(?<sign>[+-])?\s*(?:\(\s*(?<lo>[+-]?\d+)\s*[-~]\s*(?<hi>[+-]?\d+)\s*\)|(?<num>[+-]?\d+))\s*(?<label>[\u4e00-\u9fff]+技能等级)\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    public static IReadOnlyList<SkillLevelBonusContribution> Contributions(
        SpecialSkillDefinition definition,
        BuildAffixList list)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(list);

        var result = new List<SkillLevelBonusContribution>();
        foreach (BuildAffixGroup group in list.Groups)
        {
            foreach (BuildAffixLine line in group.Lines)
            {
                if (string.IsNullOrWhiteSpace(line.Text))
                {
                    continue;
                }

                foreach (string raw in line.Text.Split('\n'))
                {
                    string segment = raw.Trim();
                    Match match = LevelPattern.Match(segment);
                    if (!match.Success)
                    {
                        continue;
                    }

                    string label = match.Groups["label"].Value;
                    if (!Applies(label, definition.Tags))
                    {
                        continue;
                    }

                    int value = ParseValue(match);
                    if (value == 0)
                    {
                        continue;
                    }

                    result.Add(new SkillLevelBonusContribution(
                        group.SourceTab, group.ItemTitle, group.SourceBadge,
                        line.SlotLabel, line.TierBadge, line.Name, segment, label, value));
                }
            }
        }

        return result;
    }

    /// <summary>技能最终等级 = 特殊技能基础等级 + 所有匹配的技能等级加成（下限 1，暂不设硬上限）。</summary>
    public static int LevelFor(SpecialSkillDefinition definition, BuildAffixList list)
    {
        int total = Contributions(definition, list).Sum(c => c.Value);
        return Math.Max(1, definition.BaseLevel + total);
    }

    private static bool Applies(string label, IReadOnlyList<string> tags)
    {
        if (string.Equals(label, "全部技能等级", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (string tag in tags)
        {
            if (string.Equals(label, tag + "技能等级", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static int ParseValue(Match match)
    {
        int value;
        if (match.Groups["lo"].Success)
        {
            int lo = int.Parse(match.Groups["lo"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture);
            int hi = int.Parse(match.Groups["hi"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture);
            value = Math.Max(lo, hi);
        }
        else
        {
            value = int.Parse(match.Groups["num"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture);
        }

        if (match.Groups["sign"].Value == "-" && value > 0)
        {
            value = -value;
        }

        return value;
    }
}
