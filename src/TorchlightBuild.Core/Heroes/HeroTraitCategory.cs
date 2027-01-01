namespace TorchlightBuild.Core.Heroes;

/// <summary>
/// 英雄特性分类：普通英雄的非基础特性不分类；创想鬼才（宾 2）按「大特性 / 小特性」分组，
/// 同一需求等级下大特性与小特性各选 1 个（如 60 级大特性 2 选 1、60 级小特性 3 选 1）。
/// </summary>
public enum HeroTraitCategory
{
    /// <summary>未分类：按需求等级归为一组（普通英雄）。</summary>
    None = 0,

    /// <summary>大特性（与同等级小特性互不排斥，各自选 1 个）。</summary>
    Major = 1,

    /// <summary>小特性（与同等级大特性互不排斥，各自选 1 个）。</summary>
    Minor = 2,
}

public static class HeroTraitCategoryRules
{
    /// <summary>界面显示名：大特性 / 小特性；未分类返回空字符串。</summary>
    public static string DisplayName(this HeroTraitCategory category) => category switch
    {
        HeroTraitCategory.Major => "大特性",
        HeroTraitCategory.Minor => "小特性",
        _ => string.Empty,
    };

    /// <summary>用于连线 / 分组键的英文标识：major / minor；未分类返回空字符串。</summary>
    public static string Key(this HeroTraitCategory category) => category switch
    {
        HeroTraitCategory.Major => "major",
        HeroTraitCategory.Minor => "minor",
        _ => string.Empty,
    };

    /// <summary>从 JSON 字段值解析分类：major / minor（忽略大小写与空白），其余为未分类。</summary>
    public static HeroTraitCategory Parse(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "major" => HeroTraitCategory.Major,
        "minor" => HeroTraitCategory.Minor,
        _ => HeroTraitCategory.None,
    };
}
