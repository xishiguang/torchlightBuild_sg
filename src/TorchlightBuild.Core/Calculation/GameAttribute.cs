namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 技能的主属性（关联属性）。一个技能可以有多个主属性；按帮助手册，多主属性先叠加点数，再统一计算伤害加成。
/// </summary>
[Flags]
public enum GameAttribute
{
    None = 0,
    Strength = 1,
    Dexterity = 2,
    Intelligence = 4,
    All = Strength | Dexterity | Intelligence,
}

/// <summary>主属性的显示名。</summary>
public static class GameAttributeExtensions
{
    public static string DisplayName(this GameAttribute attribute) => attribute switch
    {
        GameAttribute.Strength => "力量",
        GameAttribute.Dexterity => "敏捷",
        GameAttribute.Intelligence => "智慧",
        _ => "无",
    };

    /// <summary>把主属性集合格式化为「力量 + 智慧」形式。</summary>
    public static string DisplayNames(GameAttribute attributes)
    {
        var names = new List<string>(3);
        if (attributes.HasFlag(GameAttribute.Strength))
        {
            names.Add("力量");
        }

        if (attributes.HasFlag(GameAttribute.Dexterity))
        {
            names.Add("敏捷");
        }

        if (attributes.HasFlag(GameAttribute.Intelligence))
        {
            names.Add("智慧");
        }

        return names.Count == 0 ? "无" : string.Join(" + ", names);
    }
}
