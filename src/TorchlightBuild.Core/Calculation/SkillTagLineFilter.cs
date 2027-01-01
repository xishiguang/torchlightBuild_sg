using System.Text.RegularExpressions;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 激发技能效果行的标签限定过滤（2027-01-01 第四批补充）：激发技能（主动技能带「激发」标签）的效果行中，
/// 以技能标签限定的行（如「近战技能额外 27.5% 伤害」「投射物和射线技能额外 +36% 伤害」「20.5% 攻击投射物技能的攻击速度」
/// 「终极技能额外 +50% 伤害」）仅当所选主动技能带对应标签时才计入；不带标签限定的行（如「技能持续时，额外 +17% 法术伤害」）
/// 维持常驻口径。
/// <para>
/// 识别规则：限定词由已知技能标签词组成，以「技能」结尾（「近战技能」「投射物和射线技能」「攻击投射物技能」「终极技能」），
/// 且其后紧跟效果（「额外」「的」、数值或正负号）；「和 / 与 / 及 / 、」分隔为「任一」，「直接相连」为「全部满足」。
/// 条件 / 触发文本（如「触发一次基础或强化技能，取决于…」「每释放一次召唤技能，额外…」）后不紧跟效果，不做过滤。
/// </para>
/// </summary>
public static class SkillTagLineFilter
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    /// <summary>可识别的技能标签词（按长度降序，供贪心切分；「终极 / 强化 / 基础」映射为对应的「…技能」标签）。</summary>
    private static readonly string[] TagTokens = new[]
    {
        "投射物", "近战", "远程", "射线", "法术", "攻击", "召唤", "哨卫", "持续", "引导",
        "连锁", "范围", "挥斩", "破击", "战吼", "灵药", "地面", "位移", "智械", "影袭",
        "轰炸", "坠落", "连携", "抛射", "直射", "终极", "强化", "基础",
    }.OrderByDescending(t => t.Length).ToArray();

    private static readonly string TokenAlternation = string.Join("|", TagTokens.Select(Regex.Escape));

    /// <summary>标签限定短语：一个或多个标签词（可连写为「全部满足」），或多个短语以「和 / 与 / 及 / 、」分隔（「任一满足」），以「技能」结尾。</summary>
    private static readonly Regex QualifiedRegex = new(
        $@"(?<!非)(?<!其他)(?<!所有)(?<!每个)(?<!该)(?<q>(?:{TokenAlternation})(?:{TokenAlternation})*(?:[和与及、](?:{TokenAlternation})+)*技能)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>限定词后紧跟效果（「额外」「的」、正负号或数值）才视为标签限定行。</summary>
    private static readonly Regex EffectFollowRegex = new(
        @"^(?:额外|的|[+\-＋]|\d|[（(])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>
    /// 该效果行对所选主动技能是否适用：不含标签限定短语时恒为 <c>true</c>；
    /// 含标签限定短语时要求至少一组命中（组内标签全部具备）；未选择技能时不做过滤（返回 <c>true</c>）。
    /// </summary>
    public static bool IsApplicable(string? line, Skill? selectedSkill)
    {
        if (string.IsNullOrWhiteSpace(line) || selectedSkill is null)
        {
            return true;
        }

        foreach (Match m in QualifiedRegex.Matches(line))
        {
            string rest = line[(m.Index + m.Length)..].TrimStart();
            if (!EffectFollowRegex.IsMatch(rest))
            {
                continue;
            }

            if (!TryParseQualifier(m.Groups["q"].Value, out List<string[]> groups))
            {
                continue;
            }

            bool matched = false;
            foreach (string[] group in groups)
            {
                bool all = true;
                foreach (string tag in group)
                {
                    if (!selectedSkill.HasTag(tag))
                    {
                        all = false;
                        break;
                    }
                }

                if (all)
                {
                    matched = true;
                    break;
                }
            }

            if (!matched)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>把「投射物和射线技能」「攻击投射物技能」解析为标签组（组间「任一」、组内「全部」）。</summary>
    private static bool TryParseQualifier(string qualifier, out List<string[]> groups)
    {
        groups = new List<string[]>();
        string body = qualifier.EndsWith("技能", StringComparison.Ordinal)
            ? qualifier[..^"技能".Length]
            : qualifier;
        if (body.Length == 0)
        {
            return false;
        }

        foreach (string rawGroup in body.Split('和', '与', '及', '、'))
        {
            string group = rawGroup.Trim();
            if (group.Length == 0)
            {
                return false;
            }

            var tags = new List<string>();
            int index = 0;
            while (index < group.Length)
            {
                string? hit = null;
                foreach (string token in TagTokens)
                {
                    if (group.AsSpan(index).StartsWith(token, StringComparison.Ordinal))
                    {
                        hit = token;
                        break;
                    }
                }

                if (hit is null)
                {
                    return false;
                }

                tags.Add(MapTag(hit));
                index += hit.Length;
            }

            groups.Add(tags.ToArray());
        }

        return groups.Count > 0;
    }

    private static string MapTag(string token) => token switch
    {
        "终极" => "终极技能",
        "强化" => "强化技能",
        "基础" => "基础技能",
        _ => token,
    };
}
