using TorchlightBuild.Core.Heroes;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 「选择英雄特性」弹窗里的一行：左侧一个角色（如「圣枪 卡里诺」），右侧该角色的全部特性卡片
/// （枪 I / 枪 II / 枪 III，副标题为特性流派名）。
/// </summary>
public sealed class HeroPickRowViewModel : ObservableObject
{
    public HeroPickRowViewModel(string characterName, IReadOnlyList<HeroOptionViewModel> options)
    {
        CharacterName = characterName;
        Options = options;
    }

    /// <summary>角色名，如「圣枪 卡里诺」。</summary>
    public string CharacterName { get; }

    /// <summary>该角色的特性卡片（按官方序号 I / II / III 排列）。</summary>
    public IReadOnlyList<HeroOptionViewModel> Options { get; }
}

/// <summary>
/// 选择英雄特性弹窗的分组元数据：每个角色的卡片简称（「枪 I / 冰 II」里的「枪 / 冰」）
/// 与特性的官方排列顺序（决定 I / II / III 编号，如冰焰 吉玛的「冰 I」是冰火融合）。
/// </summary>
internal static class HeroPickCatalog
{
    private static readonly string[] RomanNumerals = { "I", "II", "III", "IV", "V", "VI" };

    private static readonly Dictionary<string, (string Short, string[] Order)> Meta = new(StringComparer.Ordinal)
    {
        ["狂人 雷恩"] = ("狂", new[] { "Anger", "Seething_Silhouette" }),
        ["圣枪 卡里诺"] = ("枪", new[] { "Ranger_of_Glory", "Lethal_Flash", "Zealot_of_War" }),
        ["猫眼 艾瑞卡"] = ("猫", new[] { "Wind_Stalker", "Lightning_Shadow", "Vendettas_Sting" }),
        ["逃脱者 宾"] = ("宾", new[] { "Blast_Nova", "Creative_Genius" }),
        ["冰焰 吉玛"] = ("冰", new[] { "Ice-Fire_Fusion", "Frostbitten_Heart", "Flame_of_Pleasure" }),
        ["神谕者 希雅"] = ("月", new[] { "Wisdom_of_The_Gods", "Incarnation_of_the_Gods", "Blasphemer" }),
        ["时空见证者 尤加"] = ("尤", new[] { "Spacetime_Illusion", "Spacetime_Elapse", "The_Ultimate_One" }),
        ["指挥官 莫托"] = ("莫托", new[] { "Order_Calling", "Charge_Calling" }),
        ["光曜 罗莎"] = ("罗莎", new[] { "High_Court_Chariot", "Unsullied_Blade" }),
        ["遗世魔灵 伊瑞斯"] = ("伊瑞斯", new[] { "Growing_Breeze", "Vigilant_Breeze" }),
        ["汐语 赛琳娜"] = ("赛琳娜", new[] { "Sing_with_the_Tide", "Dance_of_the_Deep" }),
        ["药香师 赛琪"] = ("药", new[] { "Licorice_Note" }),
    };

    /// <summary>
    /// 把扁平的英雄列表按角色名分组为弹窗行（保持角色首次出现的顺序），并按官方顺序写入每张卡片的
    /// 标题（如「枪 II」）。没有元数据的角色退化为：取角色名首字、按数据原顺序编号。
    /// </summary>
    public static IReadOnlyList<HeroPickRowViewModel> Group(IReadOnlyList<HeroOptionViewModel> options)
    {
        var rows = new List<HeroPickRowViewModel>();
        foreach (IGrouping<string, HeroOptionViewModel> group in options.GroupBy(o => o.Hero.Name))
        {
            IReadOnlyList<HeroOptionViewModel> ordered = Order(group.Key, group.ToList());
            for (int i = 0; i < ordered.Count; i++)
            {
                string roman = i < RomanNumerals.Length ? RomanNumerals[i] : (i + 1).ToString();
                ordered[i].CardTitle = $"{ShortName(group.Key)} {roman}";
            }

            rows.Add(new HeroPickRowViewModel(group.Key, ordered));
        }

        return rows;
    }

    private static IReadOnlyList<HeroOptionViewModel> Order(string characterName, IReadOnlyList<HeroOptionViewModel> options)
    {
        if (!Meta.TryGetValue(characterName, out (string Short, string[] Order) meta) || meta.Order.Length == 0)
        {
            return options;
        }

        var byId = options.ToDictionary(o => o.Hero.Id, StringComparer.Ordinal);
        var ordered = new List<HeroOptionViewModel>(options.Count);
        foreach (string id in meta.Order)
        {
            if (byId.Remove(id, out HeroOptionViewModel? match))
            {
                ordered.Add(match);
            }
        }

        // 元数据没列到的英雄追加在末尾，保证不丢项
        ordered.AddRange(options.Where(o => byId.ContainsKey(o.Hero.Id)));
        return ordered;
    }

    private static string ShortName(string characterName)
    {
        if (Meta.TryGetValue(characterName, out (string Short, string[] Order) meta))
        {
            return meta.Short;
        }

        return string.IsNullOrEmpty(characterName) ? characterName : characterName[..1];
    }
}
