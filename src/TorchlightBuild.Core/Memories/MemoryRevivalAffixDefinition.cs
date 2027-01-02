using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Affix;
using TorchlightBuild.Core.Equipment;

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
/// tlidb「追忆复苏 Affix」里的一条词缀（装配后由 <see cref="MemoryRevivalCalculator"/> 参与计算）。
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

    private static readonly Regex IntervalPattern = new(
        @"\(\s*([-+]?\d+(?:\.\d+)?)\s*[-–—~]\s*([-+]?\d+(?:\.\d+)?)\s*\)",
        RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    private IReadOnlyList<EquipmentAffixRange>? _ranges;
    private (int Start, int Length)[]? _rangeSpans;

    /// <summary>
    /// 效果文本中的括号数值区间（按出现顺序），支持 tlidb 的 en-dash 写法如 <c>(98–100)</c>、负数区间 <c>(-60–-55)</c>。
    /// 纯文本 / 固定数值词缀为空列表。
    /// </summary>
    public IReadOnlyList<EquipmentAffixRange> Ranges
    {
        get
        {
            EnsureRangesParsed();
            return _ranges!;
        }
    }

    /// <summary>默认 roll 值（各区间上限，满值）。</summary>
    public IReadOnlyList<double> DefaultRollValues()
        => Ranges.Count == 0 ? Array.Empty<double>() : Ranges.Select(r => r.Max).ToArray();

    /// <summary>
    /// 把一组 roll 值规范化到当前档位区间：数量与 <see cref="Ranges"/> 对齐（对齐固定 / 波动区间），
    /// 未提供或非有限数取上限满值，超出区间的值钳制到 [Min, Max]。
    /// </summary>
    public IReadOnlyList<double> NormalizeRollValues(IReadOnlyList<double>? rollValues)
    {
        IReadOnlyList<EquipmentAffixRange> ranges = Ranges;
        if (ranges.Count == 0)
        {
            return Array.Empty<double>();
        }

        var result = new double[ranges.Count];
        for (int i = 0; i < ranges.Count; i++)
        {
            EquipmentAffixRange range = ranges[i];
            double value = rollValues is not null && i < rollValues.Count && double.IsFinite(rollValues[i])
                ? Math.Clamp(rollValues[i], range.Min, range.Max)
                : range.Max;
            result[i] = value;
        }

        return result;
    }

    /// <summary>
    /// 按各区间 roll 值渲染完整效果文本：把每个 <c>(min–max)</c> 段替换为对应 roll 值（去掉括号区间，保留外部 + / % 等符号），
    /// 未提供或缺位的区间默认取上限满值。例如 <c>+(98–100) 全属性</c> 取 99 → <c>+99 全属性</c>；
    /// <c>数值(-60–-55)%</c> 取 -58 → <c>数值-58%</c>；无数值区间时原样返回 <see cref="EffectText"/>。
    /// </summary>
    public string EffectTextForRolls(IReadOnlyList<double>? rollValues)
    {
        EnsureRangesParsed();
        IReadOnlyList<EquipmentAffixRange> ranges = _ranges!;
        (int Start, int Length)[] spans = _rangeSpans!;
        if (ranges.Count == 0 || spans.Length == 0)
        {
            return EffectText;
        }

        string text = EffectText;
        var sb = new StringBuilder(text.Length + 8);
        int pos = 0;
        for (int i = 0; i < spans.Length; i++)
        {
            (int start, int length) = spans[i];
            sb.Append(text, pos, start - pos);
            EquipmentAffixRange range = ranges[i];
            double value = rollValues is not null && i < rollValues.Count && double.IsFinite(rollValues[i])
                ? Math.Clamp(rollValues[i], range.Min, range.Max)
                : range.Max;
            sb.Append(EquipmentAffixRange.FormatNumber(value));
            pos = start + length;
        }

        sb.Append(text, pos, text.Length - pos);
        return sb.ToString();
    }

    private void EnsureRangesParsed()
    {
        if (_ranges is not null)
        {
            return;
        }

        string text = EffectText;
        var ranges = new List<EquipmentAffixRange>();
        var spans = new List<(int Start, int Length)>();
        foreach (Match m in IntervalPattern.Matches(text))
        {
            if (!double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double min)
                || !double.TryParse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double max))
            {
                continue;
            }

            if (min > max)
            {
                (min, max) = (max, min);
            }

            bool percent = m.Index + m.Length < text.Length && text[m.Index + m.Length] == '%';
            ranges.Add(new EquipmentAffixRange(min, max, percent));
            spans.Add((m.Index, m.Length));
        }

        _ranges = ranges;
        _rangeSpans = spans.ToArray();
    }
}
