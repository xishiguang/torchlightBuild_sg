using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Equipment;
using TorchlightBuild.Core.Items;

namespace TorchlightBuild.Core.Calculation;

/// <summary>装备防御三系（护甲 / 闪避 / 护盾），用于「从&lt;部位&gt;获得」类词缀的分派。</summary>
public enum DefenseChannel
{
    Armor,
    Evasion,
    Shield,
}

/// <summary>
/// 一条「从&lt;部位&gt;获得的&lt;护甲值 / 闪避值 / 护盾值 / 防御值&gt;」词缀解析结果：
/// 来源词缀所在分组 / 词缀行，以及它作用的**目标装备分组**（按槽位名或装备分类定位）。
/// <see cref="TotalValue"/> 已乘入天赋点数倍数；区间型取上限。
/// </summary>
public sealed record ScopedDefenseBonus(
    BuildAffixGroup SourceGroup,
    BuildAffixLine SourceLine,
    BuildAffixGroup TargetGroup,
    string TargetName,
    DefenseChannel Channel,
    bool IsExtra,
    double Value,
    int Multiplier)
{
    /// <summary>计入点数倍数后的实际数值（普通为加算百分点，额外为独立乘区百分点）。</summary>
    public double TotalValue => Value * Multiplier;

    /// <summary>明细中的局部来源标签（如「从胸甲获得」）。</summary>
    public string CustomLabel => $"从{TargetName}获得";
}

/// <summary>
/// 部位限定防御词缀解析器（R9 / T-10）：
/// <list type="bullet">
///   <item>匹配 <c>[额外] ±N% 从&lt;部位&gt;获得的&lt;护甲值|闪避值|护盾值|防御值&gt;</c>（区间取上限、天赋按已投入点数放大）。</item>
///   <item>目标装备分组按槽位名（头盔 / 胸甲 / 手套 / 鞋子 / 腰带 / 项链 / 戒指1 / 戒指2 / 武器1 / 武器2）与装备分类
///   （<see cref="BuildAffixGroup.Category"/>）定位；「盾牌」按 <see cref="EquipmentCategory.Shield"/> 判定，
///   盾牌装在 <c>武器1</c> 或 <c>武器2</c> 均命中；「所有防具」= 头盔 / 胸甲 / 手套 / 鞋子 / 腰带 / 盾牌（排除戒指 / 项链 / 武器）。</item>
///   <item>目标槽位没有装备时返回空（不生效）；无该部位装备不会退化为全局百分比。</item>
///   <item>「防御值」同时分派到护甲 / 闪避 / 护盾三系（A1）；「护甲值 / 闪避值 / 护盾值」只分派对应一系。</item>
///   <item>结果只由消费方计入目标装备的**局部**普通百分比或局部额外乘区（A3），不进全局百分比 / 全局额外乘区。</item>
/// </list>
/// </summary>
public static class SlotDefenseAffixes
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    private static readonly Regex ScopedDefensePattern = new(
        @"(?<extra>额外\s*)?(?<outer>[+-])?\s*(?:\(\s*(?<lo>[+-]?\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>[+-]?\d+(?:\.\d+)?)\s*\)|(?<num>[+-]?\d+(?:\.\d+)?))\s*%\s*从\s*(?<target>所有防具|武器|盾牌|头盔|胸甲|手套|鞋子|腰带|项链|戒指)\s*获得的?\s*(?<label>护甲值|闪避值|护盾值|防御值)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        RegexTimeout);

    private static readonly Regex TalentPointsBadgePattern = new(
        @"^\s*(?<pts>\d+)\s*/\s*\d+\s*点",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        RegexTimeout);

    /// <summary>
    /// 从词缀总览解析全部部位限定防御词缀；<paramref name="channelFilter"/> 不为空时只返回该防御通道（护盾计算器只取护盾通道）。
    /// 每条命中按目标分组展开（「所有防具」「戒指」可能对应多个目标装备分组）。
    /// </summary>
    public static IReadOnlyList<ScopedDefenseBonus> Collect(BuildAffixList list, DefenseChannel? channelFilter = null)
    {
        ArgumentNullException.ThrowIfNull(list);

        var result = new List<ScopedDefenseBonus>();
        foreach (BuildAffixGroup group in list.Groups)
        {
            if (BuildAffixListBuilder.IsHeroTraitGroup(group))
            {
                continue;
            }

            foreach (BuildAffixLine line in group.Lines)
            {
                if (line.IsEmpty || !line.IncludeInCalculation || string.IsNullOrWhiteSpace(line.EffectiveCalculationText))
                {
                    continue;
                }

                int multiplier = PointsMultiplier(line.TierBadge);
                foreach (string rawSegment in line.EffectiveCalculationText.Split('\n'))
                {
                    string segment = rawSegment.Trim();
                    if (segment.Length == 0)
                    {
                        continue;
                    }

                    foreach (Match match in ScopedDefensePattern.Matches(segment))
                    {
                        if (!TryReadValue(segment, match, out double value) || value == 0)
                        {
                            continue;
                        }

                        string targetName = match.Groups["target"].Value;
                        string label = match.Groups["label"].Value;
                        bool isExtra = match.Groups["extra"].Success || ExtraKeywordMatcher.IsExtra(segment, match);
                        IReadOnlyList<DefenseChannel> channels = ChannelsFor(label);

                        IReadOnlyList<BuildAffixGroup> targets = ResolveTargetGroups(list, targetName);
                        if (targets.Count == 0)
                        {
                            continue;
                        }

                        foreach (BuildAffixGroup target in targets)
                        {
                            foreach (DefenseChannel channel in channels)
                            {
                                if (channelFilter is { } filter && channel != filter)
                                {
                                    continue;
                                }

                                result.Add(new ScopedDefenseBonus(group, line, target, targetName, channel, isExtra, value, multiplier));
                            }
                        }
                    }
                }
            }
        }

        return result;
    }

    /// <summary>护甲值 / 闪避值 / 护盾值只分派对应一系；防御值三系同时分派（A1）。</summary>
    private static IReadOnlyList<DefenseChannel> ChannelsFor(string label) => label switch
    {
        "护甲值" => new[] { DefenseChannel.Armor },
        "闪避值" => new[] { DefenseChannel.Evasion },
        "护盾值" or "护盾" => new[] { DefenseChannel.Shield },
        _ => new[] { DefenseChannel.Armor, DefenseChannel.Evasion, DefenseChannel.Shield },
    };

    private static bool TryReadValue(string segment, Match match, out double value)
    {
        value = 0;
        string numberText = match.Groups["hi"].Success ? match.Groups["hi"].Value : match.Groups["num"].Value;
        if (!double.TryParse(numberText, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            || double.IsNaN(value) || double.IsInfinity(value))
        {
            value = 0;
            return false;
        }

        if (match.Groups["outer"].Value == "-")
        {
            value = -Math.Abs(value);
        }

        return true;
    }

    private static int PointsMultiplier(string tierBadge)
    {
        if (string.IsNullOrEmpty(tierBadge))
        {
            return 1;
        }

        Match match = TalentPointsBadgePattern.Match(tierBadge);
        if (match.Success && int.TryParse(match.Groups["pts"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int points) && points > 0)
        {
            return points;
        }

        return 1;
    }

    private static IReadOnlyList<BuildAffixGroup> ResolveTargetGroups(BuildAffixList list, string targetName)
    {
        var targets = new List<BuildAffixGroup>();
        foreach (BuildAffixGroup group in list.Groups)
        {
            if (IsTarget(group, targetName))
            {
                targets.Add(group);
            }
        }

        return targets;
    }

    /// <summary>判断一个词缀分组是否为指定部位词缀的目标装备分组。</summary>
    internal static bool IsTarget(BuildAffixGroup group, string targetName)
    {
        if (group.SourceTab != "装备")
        {
            return false;
        }

        bool hasCategory = group.Category is not null;
        string badge = group.SourceBadge;
        return targetName switch
        {
            "所有防具" => IsArmorPiece(group),
            "盾牌" => IsShield(group),
            "头盔" => group.Category == EquipmentCategory.Head || (!hasCategory && badge == "头盔"),
            "胸甲" => group.Category == EquipmentCategory.Chest || (!hasCategory && badge == "胸甲"),
            "手套" => group.Category == EquipmentCategory.Gloves || (!hasCategory && badge == "手套"),
            "鞋子" => group.Category == EquipmentCategory.Boots || (!hasCategory && badge == "鞋子"),
            "腰带" => group.Category == EquipmentCategory.Belt || (!hasCategory && badge == "腰带"),
            "项链" => group.Category == EquipmentCategory.Necklace || (!hasCategory && badge == "项链"),
            "戒指" => group.Category is EquipmentCategory.Ring or EquipmentCategory.SpiritRing
                || (!hasCategory && badge is "戒指1" or "戒指2"),
            "武器" => group.Category is EquipmentCategory.OneHand or EquipmentCategory.TwoHand
                || (!hasCategory && badge is "武器1" or "武器2" && !IsShield(group)),
            _ => false,
        };
    }

    private static bool IsArmorPiece(BuildAffixGroup group)
    {
        if (group.Category is { } category)
        {
            return category is EquipmentCategory.Head or EquipmentCategory.Chest or EquipmentCategory.Gloves
                or EquipmentCategory.Boots or EquipmentCategory.Belt or EquipmentCategory.Shield;
        }

        return group.SourceBadge is "头盔" or "胸甲" or "手套" or "鞋子" or "腰带" || IsShield(group);
    }

    internal static bool IsShield(BuildAffixGroup group)
        => group.Category == EquipmentCategory.Shield
            || group.ItemSubtitle.StartsWith("盾牌", StringComparison.Ordinal)
            || group.SourceBadge == "盾牌";
}
