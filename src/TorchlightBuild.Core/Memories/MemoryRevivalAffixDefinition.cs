using System.Text;
using TorchlightBuild.Core.Affix;

namespace TorchlightBuild.Core.Memories;

/// <summary>
/// 追忆复苏词缀的生效规则：这类词条只会作用于英雄追忆；三个英雄追忆中仅一件可装配带复苏词缀的英雄追忆，
/// 且最多只生效一条。与帮助手册「角色最多安装一枚已复苏的英雄追忆」一致。
/// </summary>
public static class MemoryRevivalRules
{
    /// <summary>词条作用范围。</summary>
    public const string TargetScope = "英雄追忆";

    /// <summary>同一角色最多同时生效的追忆复苏词条数量。</summary>
    public const int MaxActiveAffixes = 1;

    /// <summary>角色最多可安装的已复苏英雄追忆数量（帮助手册规则）。</summary>
    public const int MaxInstalledRevivedMemories = 1;

    /// <summary>界面与提示统一使用的规则说明。</summary>
    public const string ScopeAndLimitNote = "仅作用于英雄追忆，三个英雄追忆中仅一件可装配且最多只生效一条";

    /// <summary>英雄专属词缀的限定说明：仅限对应英雄能够生效并使用。</summary>
    public const string HeroLimitedNote = "仅限对应英雄及基础特性生效并使用";

    /// <summary>
    /// 生成该词缀的完整生效规则说明；带「英雄特性限定」的词缀须附加限定条件。
    /// </summary>
    public static string RuleNoteFor(MemoryRevivalAffixDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return definition.IsHeroSpecific
            ? $"{ScopeAndLimitNote}；仅限{definition.HeroLimitation}生效并使用"
            : ScopeAndLimitNote;
    }

    /// <summary>
    /// 判定该追忆复苏词缀在指定英雄与基础特性下是否可生效并使用。
    /// 无「英雄特性限定」时所有英雄均可使用；有限定时须英雄与基础特性同时匹配。
    /// 名称比较忽略空白与间隔号：tlidb 词缀写作「狂人·雷恩」，英雄数据写作「狂人 雷恩」，
    /// 两者视为同一英雄（基础特性名按 <see cref="TorchlightBuild.Core.Heroes.Hero.TraitName"/> 比较，如「最终之人」）。
    /// </summary>
    public static bool IsUsableBy(MemoryRevivalAffixDefinition definition, string? hero, string? baseTrait)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (!definition.IsHeroSpecific)
        {
            return true;
        }

        string limitation = definition.HeroLimitation;
        int separator = limitation.IndexOf('|');
        string requiredHero = separator >= 0 ? limitation[..separator] : limitation;
        string requiredTrait = separator >= 0 ? limitation[(separator + 1)..] : string.Empty;

        return string.Equals(NormalizeName(requiredHero), NormalizeName(hero), StringComparison.Ordinal)
            && (requiredTrait.Length == 0
                || string.Equals(NormalizeName(requiredTrait), NormalizeName(baseTrait), StringComparison.Ordinal));
    }

    /// <summary>名称归一化：去掉空白与间隔号（· / • / ・ / ‧），仅用于英雄与特性名的等值比较。</summary>
    private static string NormalizeName(string? name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(name.Length);
        foreach (char ch in name)
        {
            if (char.IsWhiteSpace(ch) || ch is '·' or '•' or '・' or '‧')
            {
                continue;
            }

            builder.Append(ch);
        }

        return builder.ToString();
    }
}

/// <summary>
/// tlidb「追忆复苏 Affix」里的一条词缀（只读展示，不参与数值计算）。
/// 共 83 条：<c>复苏词缀</c> 36 条 + <c>特殊随机词缀</c> 47 条。
/// </summary>
public sealed record MemoryRevivalAffixDefinition(
    string Id,
    int? Tier,
    string Type,
    string Source,
    IReadOnlyList<string> Lines)
{
    /// <summary>词缀名：特殊随机词缀取 <c>[...]</c> 内的名称，其余取首行文本。</summary>
    public string Name
    {
        get
        {
            if (Lines.Count == 0)
            {
                return Id;
            }

            string first = Lines[0];
            if (TryParseBracketName(first, out string bracketName, out _))
            {
                return bracketName;
            }

            return first;
        }
    }

    /// <summary>完整效果文本（多行用换行拼接；特殊随机词缀仅去掉开头 <c>[名称]</c> 标签，保留同行效果）。</summary>
    public string EffectText => string.Join('\n', EffectLines);

    /// <summary>去掉开头 <c>[名称]</c> 标签后的逐行效果文本（供词缀库展开面板使用）。</summary>
    public IReadOnlyList<string> EffectLines
    {
        get
        {
            if (Lines.Count == 0)
            {
                return Array.Empty<string>();
            }

            var result = new List<string>(Lines.Count);
            string first = StripBracketName(Lines[0]);
            if (first.Length > 0)
            {
                result.Add(first);
            }

            for (int i = 1; i < Lines.Count; i++)
            {
                result.Add(Lines[i]);
            }

            return result;
        }
    }

    /// <summary>解析 <c>[名称] 效果</c> 或 <c>[名称]</c> 形式；返回名称与去掉标签后的剩余文本。</summary>
    public static bool TryParseBracketName(string line, out string name, out string remainder)
    {
        if (line.StartsWith('['))
        {
            int close = line.IndexOf(']');
            if (close > 1)
            {
                name = line[1..close].Trim();
                remainder = line[(close + 1)..].Trim();
                return true;
            }
        }

        name = string.Empty;
        remainder = line;
        return false;
    }

    /// <summary>去掉行首 <c>[名称]</c> 标签，保留同行剩余效果文本；无标签时原样返回。</summary>
    public static string StripBracketName(string line)
        => TryParseBracketName(line, out _, out string remainder) ? remainder : line;

    /// <summary>英雄特性限定文本（如「药香师·赛琪|甘草前调」）；无英雄限定时为空。</summary>
    public string HeroLimitation => Lines
        .Select(line => line.StartsWith("英雄特性限定：", StringComparison.Ordinal)
            ? line["英雄特性限定：".Length..].Trim()
            : string.Empty)
        .FirstOrDefault(text => text.Length > 0) ?? string.Empty;

    /// <summary>是否为英雄专属特殊随机词缀。</summary>
    public bool IsHeroSpecific => HeroLimitation.Length > 0;

    /// <summary>档位标签：T0 ~ T3（特殊随机词缀为 T0）。</summary>
    public string TierLabel => Tier.HasValue ? $"T{Tier.Value}" : "单档";

    /// <summary>是否使用「额外 +N / 额外 N%」写法。</summary>
    public bool IsExtra => AffixTextRules.HasExtraWording(EffectText);
}
