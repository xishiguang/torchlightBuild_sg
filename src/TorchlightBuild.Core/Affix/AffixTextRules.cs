using System.Text.RegularExpressions;

namespace TorchlightBuild.Core.Affix;

/// <summary>
/// 词条文本的通用判定（天赋词缀、装备词缀、词缀库页共用）。
/// </summary>
public static class AffixTextRules
{
    // 「额外」词条写法：额外 +30% / 额外 +(45-50)% / 额外 -90% / 额外 8% 等；
    // 排除「额外造成 1 层」「额外诅咒」「额外降低」等普通用法。
    private static readonly Regex ExtraWordingPattern = new(@"额外\s*[+-]?\s*\(?\s*[+-]?\s*\d", RegexOptions.Compiled);

    /// <summary>文本是否含「额外」词条写法（额外 +N / 额外 N% 等）。</summary>
    public static bool HasExtraWording(string? text)
        => !string.IsNullOrEmpty(text) && ExtraWordingPattern.IsMatch(text);
}
