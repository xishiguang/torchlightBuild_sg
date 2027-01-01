using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Items;

namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 契灵词缀中的状态层数按最大层数结算：把「最多叠加 N 层 / 上限 N 次」「最多 +X% / 最多额外 +X%」、
/// 「每拥有 1 层 X」「拥有 X 时 / X 层数达到上限时」等文本改写为满层等效的计算文本（仅用于计算，展示仍保留原文）。
/// <para>
/// 状态基础最大层数来自游戏状态说明（女武神颂 4、忏悔 4、兰心 5、镜影 3、猫用兴奋剂 3、夜羽纠缠 2、鱿型大爆发 1），
/// 再加上同组契灵词缀中的「+N X层数上限」。
/// </para>
/// </summary>
public static class PactSpiritAffixTextNormalizer
{
    private const string StatusPattern = "女武神颂|忏悔|兰心|镜影|猫用兴奋剂|夜羽纠缠|鱿型大爆发";

    private static readonly Dictionary<string, int> BaseMaxStacks = new(StringComparer.Ordinal)
    {
        ["女武神颂"] = 4,
        ["忏悔"] = 4,
        ["兰心"] = 5,
        ["镜影"] = 3,
        ["猫用兴奋剂"] = 3,
        ["夜羽纠缠"] = 2,
        ["鱿型大爆发"] = 1,
    };

    private static readonly Regex CapBonusRegex = new(
        @"(?<sign>[+-])?\s*(?<n>\d+)\s*(?<status>" + StatusPattern + @")\s*层数上限",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static readonly Regex MaxStackRegex = new(
        @"^(?<effect>.+?)\s*[，,]\s*最多叠加\s*\+?\s*(?<cap>\d+)\s*(?:层|次)\s*(?<tail>[，,].*)?$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static readonly Regex MaxTimesRegex = new(
        @"^(?<effect>.+?)\s*[，,]\s*上限\s*(?<cap>\d+)\s*次\s*(?<tail>[，,].*)?$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static readonly Regex MaxValueRegex = new(
        @"^(?<effect>.+?)\s*[，,]\s*(?:最多额外|最多)\s*\+?\s*(?<cap>\d+(?:\.\d+)?)\s*(?<pct>%?)\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static readonly Regex PerStackRegex = new(
        @"^(?:每\s*(?:拥有|有)?\s*(?:1|一)?\s*层\s*(?<status>" + StatusPattern + @"))\s*[，,]\s*(?<effect>.+)$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static readonly Regex CapReachedPrefixRegex = new(
        @"^(?<status>" + StatusPattern + @")层数(?:达到|到达)上限时\s*[，,]\s*(?<effect>.+)$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static readonly Regex PossessPrefixRegex = new(
        @"^拥有(?<status>" + StatusPattern + @")时\s*[，,]\s*(?<effect>.+)$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static readonly Regex GuideCapReachedRegex = new(
        @"^引导层数(?:达到|到达)上限时\s*[，,]\s*引导技能额外\s*(?<sign>[+-])?\s*(?<num>\d+(?:\.\d+)?)\s*%\s*伤害(?:[，,].*)?$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static readonly Regex NumberRegex = new(
        @"(?<sign>[+-])?\s*(?<num>\d+(?:\.\d+)?)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static readonly char[] ClauseSeparators = { '，', ',' };

    /// <summary>对一只契灵的词缀行集合生成计算用文本（原文保留在 <see cref="BuildAffixLine.Text"/>）。</summary>
    public static List<BuildAffixLine> Apply(IReadOnlyList<BuildAffixLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);

        Dictionary<string, int> maxStacks = ResolveMaxStacks(lines);
        var result = new List<BuildAffixLine>(lines.Count);
        foreach (BuildAffixLine line in lines)
        {
            if (line.IsEmpty || string.IsNullOrWhiteSpace(line.EffectiveCalculationText))
            {
                result.Add(line);
                continue;
            }

            string original = line.EffectiveCalculationText;
            var parts = original.Split('\n');
            bool changed = false;
            for (int i = 0; i < parts.Length; i++)
            {
                string normalized = NormalizeSegment(parts[i].Trim(), maxStacks);
                if (!string.Equals(normalized, parts[i], StringComparison.Ordinal))
                {
                    parts[i] = normalized;
                    changed = true;
                }
            }

            result.Add(changed
                ? line with { Text = original, CalculationText = string.Join("\n", parts) }
                : line);
        }

        return result;
    }

    /// <summary>计算一只契灵各状态的最大层数：基础最大层数 + 同组「+N 状态层数上限」合计。</summary>
    public static Dictionary<string, int> ResolveMaxStacks(IReadOnlyList<BuildAffixLine> lines)
    {
        var map = new Dictionary<string, int>(BaseMaxStacks, StringComparer.Ordinal);
        foreach (BuildAffixLine line in lines)
        {
            if (line.IsEmpty || string.IsNullOrWhiteSpace(line.EffectiveCalculationText))
            {
                continue;
            }

            foreach (string raw in line.EffectiveCalculationText.Split('\n'))
            {
                foreach (Match m in CapBonusRegex.Matches(raw))
                {
                    string status = m.Groups["status"].Value;
                    if (!map.ContainsKey(status) || !int.TryParse(m.Groups["n"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int bonus))
                    {
                        continue;
                    }

                    if (m.Groups["sign"].Value == "-")
                    {
                        bonus = -bonus;
                    }

                    map[status] = Math.Max(1, map[status] + bonus);
                }
            }
        }

        return map;
    }

    /// <summary>规范化单条词缀文本（单行）。</summary>
    public static string NormalizeSegment(string segment, IReadOnlyDictionary<string, int>? maxStacks = null)
    {
        if (string.IsNullOrWhiteSpace(segment))
        {
            return segment ?? string.Empty;
        }

        string text = segment.Trim();

        // 1) 最多叠加 N 层 / 上限 N 次：按满层 N 放大
        Match stackMatch = MaxStackRegex.Match(text);
        if (!stackMatch.Success)
        {
            stackMatch = MaxTimesRegex.Match(text);
        }

        if (stackMatch.Success && int.TryParse(stackMatch.Groups["cap"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int capStacks) && capStacks > 0)
        {
            string effectClause = LastClause(stackMatch.Groups["effect"].Value);
            string? scaled = ScaleFirstNumber(effectClause, capStacks);
            if (scaled is not null)
            {
                return scaled + stackMatch.Groups["tail"].Value;
            }
        }

        // 2) 最多 +X% / 最多额外 +X%：直接取封顶总值
        Match maxValueMatch = MaxValueRegex.Match(text);
        if (maxValueMatch.Success
            && double.TryParse(maxValueMatch.Groups["cap"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double capValue))
        {
            string effectClause = LastClause(maxValueMatch.Groups["effect"].Value);
            string? replaced = ReplaceFirstNumber(effectClause, capValue);
            if (replaced is not null)
            {
                return replaced;
            }
        }

        // 3) 每拥有 1 层 X：按 X 的最大层数放大
        Match perStack = PerStackRegex.Match(text);
        if (perStack.Success)
        {
            string status = perStack.Groups["status"].Value;
            int max = maxStacks is not null && maxStacks.TryGetValue(status, out int resolved)
                ? resolved
                : BaseMaxStacks[status];
            string? scaled = ScaleFirstNumber(perStack.Groups["effect"].Value.Trim(), max);
            if (scaled is not null)
            {
                return scaled;
            }
        }

        // 4) 状态条件前缀（默认满层 → 条件成立）：去掉条件前缀，只保留效果
        Match capReached = CapReachedPrefixRegex.Match(text);
        if (capReached.Success)
        {
            return capReached.Groups["effect"].Value.Trim();
        }

        Match possess = PossessPrefixRegex.Match(text);
        if (possess.Success)
        {
            return possess.Groups["effect"].Value.Trim();
        }

        // 5) 引导层数达到上限：引导技能额外 +X% 伤害 → 额外 +X% 引导技能伤害
        Match guide = GuideCapReachedRegex.Match(text);
        if (guide.Success)
        {
            string sign = guide.Groups["sign"].Value == "-" ? "-" : "+";
            return $"额外 {sign}{guide.Groups["num"].Value}% 引导技能伤害";
        }

        return text;
    }

    private static string LastClause(string text)
    {
        string[] parts = text.Split(ClauseSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Length > 0 ? parts[^1] : text.Trim();
    }

    private static string? ScaleFirstNumber(string text, int multiplier)
    {
        Match m = NumberRegex.Match(text);
        if (!m.Success || !double.TryParse(m.Groups["num"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
        {
            return null;
        }

        double scaled = value * multiplier;
        string formatted = FormatNumber(scaled);
        return text[..m.Index] + (m.Groups["sign"].Success ? m.Groups["sign"].Value : string.Empty) + formatted + text[(m.Index + m.Length)..];
    }

    private static string? ReplaceFirstNumber(string text, double newValue)
    {
        Match m = NumberRegex.Match(text);
        if (!m.Success)
        {
            return null;
        }

        string formatted = FormatNumber(newValue);
        return text[..m.Index] + (m.Groups["sign"].Success ? m.Groups["sign"].Value : string.Empty) + formatted + text[(m.Index + m.Length)..];
    }

    private static string FormatNumber(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);
}
