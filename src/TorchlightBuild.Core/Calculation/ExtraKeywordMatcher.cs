using System.Text.RegularExpressions;

namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 「额外」百分比统一判定规则（生命、魔力、护盾、属性与 <see cref="AffixStatCalculator"/> 共用，避免各处口径不一致）。
/// 命中以下任一形式即归为「额外」独立乘区：
/// <list type="number">
///   <item>数字/区间前紧接「额外」（如 <c>额外 +20% 最大生命</c>、<c>对生命造成额外 (46-51)% 伤害</c>、<c>被辅助技能额外 16.5% 伤害</c>）；</item>
///   <item>% 后标签以「额外」开头（如 <c>+8% 额外施法速度</c>，需匹配正则的标签组允许「额外」前缀）；</item>
///   <item>同一分句内由「额外 +A% X、+B% Y」并列引出的后续项（共享前面的「额外」前缀，跨逗号/分号/冒号/斜杠不共享）。</item>
/// </list>
/// 注意：「防御值%」由调用方按既定规则强制归入普通百分比，不走本判定结果。
/// </summary>
internal static class ExtraKeywordMatcher
{
    private const string NumAlternation =
        @"(?:\(\s*[+-]?\d+(?:\.\d+)?\s*[-~–—]\s*[+-]?\d+(?:\.\d+)?\s*\)|[+-]?\d+(?:\.\d+)?)";

    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    // 形如「 +40% 伤害、」或「 0.1% 体型、 」的并列桥接段：以数值%开头、以顿号/和/与结尾，且不含逗号分号冒号
    private static readonly Regex SharedExtraBridgePattern = new(
        @"^(?:\s*" + NumAlternation + @"\s*%[^，,；;：:\n]{1,24}?(?:、|和|与)\s*)+$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    public static bool IsExtra(string segment, Match match)
    {
        string before = segment[..match.Index].TrimEnd();
        if (before.EndsWith("额外", StringComparison.Ordinal))
        {
            return true;
        }

        if (match.Groups["label"].Success
            && match.Groups["label"].Value.StartsWith("额外", StringComparison.Ordinal))
        {
            return true;
        }

        int extraIdx = before.LastIndexOf("额外", StringComparison.Ordinal);
        if (extraIdx < 0)
        {
            return false;
        }

        string bridge = before[(extraIdx + 2)..];
        if (bridge.IndexOfAny(new[] { '，', ',', '；', ';', '：', ':', '\n' }) >= 0
            || bridge.Contains(" / ", StringComparison.Ordinal))
        {
            return false;
        }

        return SharedExtraBridgePattern.IsMatch(bridge);
    }
}
