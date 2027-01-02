using TorchlightBuild.Core.Affix;

namespace TorchlightBuild.Core.Memories;

/// <summary>
/// 英雄追忆种类。追忆槽位 0 暂不可选，槽位 1 / 2 / 3 分别对应本源的追忆 / 守己的追忆 / 奋进的追忆。
/// </summary>
public enum MemoryKind
{
    /// <summary>槽位 1：本源的追忆（基础属性：力量 / 敏捷 / 智慧 / 伤害% / 召唤物伤害%）。</summary>
    Origin = 1,

    /// <summary>槽位 2：守己的追忆（基础属性：最大生命 / 最大魔力 / 护甲值 / 闪避值 / 最大护盾）。</summary>
    Discipline = 2,

    /// <summary>槽位 3：奋进的追忆（基础属性：攻击速度 / 施法速度 / 移动速度 / 召唤物攻击速度 / 召唤物施法速度）。</summary>
    Progress = 3,
}

/// <summary>
/// 追忆稀有度：稀有（紫）/ 卓越（金）/ 至臻（红）三档。
/// 追忆等级与稀有度绑定且不可修改：稀有 30 级、卓越 40 级、至臻 50 级。
/// </summary>
public enum MemoryRarity
{
    /// <summary>稀有（紫）：追忆 30 级。</summary>
    Rare = 3,

    /// <summary>卓越（金）：追忆 40 级。</summary>
    Excellent = 4,

    /// <summary>至臻（红）：追忆 50 级。</summary>
    Pinnacle = 5,
}

/// <summary>追忆词条位：1 条基础词条 + 2 条固有词条 + 2 条随机词条（复苏词条暂不纳入）。</summary>
public enum MemoryAffixSlot
{
    /// <summary>基础词条（来自「基础属性」词缀库，共 3 档：稀有 / 卓越 / 至臻，数值随追忆稀有度取值）。</summary>
    Base,

    /// <summary>固有词条（来自「固有词缀」词缀库，档位 T1 ~ T3）。</summary>
    Inherent,

    /// <summary>随机词条（来自「随机词缀」词缀库，档位 T0 ~ T3）。</summary>
    Random,
}

/// <summary>追忆的固定规则常量与派生显示名。</summary>
public static class MemoryRules
{
    /// <summary>追忆的全局最高等级（至臻 50 级）。</summary>
    public const int AbsoluteMaxLevel = 50;

    /// <summary>强化到该等级：追忆提供的特性等级 +1。</summary>
    public const int TraitBonusLevel1 = 30;

    /// <summary>强化到该等级：追忆提供的特性等级再 +1。</summary>
    public const int TraitBonusLevel2 = 50;

    /// <summary>每个追忆的基础词条数量（1 条）。</summary>
    public const int BaseAffixCount = 1;

    /// <summary>每个追忆的固有词条数量（2 条）。</summary>
    public const int InherentAffixCount = 2;

    /// <summary>每个追忆的随机词条数量（2 条）。</summary>
    public const int RandomAffixCount = 2;

    /// <summary>
    /// 追忆复苏时概率获得的额外「基础属性加成」比例（20%）：仅作用于装配了追忆复苏词缀的那件英雄追忆，
    /// 直接按 ×1.2 计入该追忆基础（基底）词条数值与展示。
    /// </summary>
    public const int BaseAttributeBonusPercent = 20;

    /// <summary>可获得「20% 基础属性加成」的追忆稀有度：稀有（30 级）、卓越（40 级）；至臻（50 级）不适用。</summary>
    public static IReadOnlyList<MemoryRarity> BaseAttributeBonusRarities { get; } = new[]
    {
        MemoryRarity.Rare, MemoryRarity.Excellent,
    };

    /// <summary>该稀有度的追忆是否有概率获得「20% 基础属性加成」（至臻不适用）。</summary>
    public static bool CanHaveBaseAttributeBonus(MemoryRarity rarity)
        => rarity is MemoryRarity.Rare or MemoryRarity.Excellent;

    /// <summary>已开放的追忆槽位编号（1 / 2 / 3；0 号槽位为追忆复苏后的基础特性追忆槽）。</summary>
    public static IReadOnlyList<int> OpenSlots { get; } = new[] { 1, 2, 3 };

    /// <summary>[人造月亮] 追忆复苏词条：基础特性追忆槽中基础词条与随机词条数值减少 60%（对应 T1 词缀 -60–-55% 的最差档）。</summary>
    public const double ArtificialMoonValueScale = 0.4;

    /// <summary>「基础特性新增基础特性槽位」T1 词缀区间 (-60–-55)% 的下限档（-60% → ×0.4）；最高可装卓越追忆。</summary>
    public const double BaseTraitSlotT1ValueScale = 0.4;

    /// <summary>「基础特性新增基础特性槽位」T1 词缀默认满值档（-55% → ×0.45）；最高可装卓越追忆。</summary>
    public const double BaseTraitSlotT1DefaultValueScale = 0.45;

    /// <summary>「基础特性新增基础特性槽位」T2 词缀区间 (-35–-30)% 的下限档（-35% → ×0.65）；最高可装稀有追忆。</summary>
    public const double BaseTraitSlotT2ValueScale = 0.65;

    /// <summary>「基础特性新增基础特性槽位」T2 词缀默认满值档（-30% → ×0.70）；最高可装稀有追忆。</summary>
    public const double BaseTraitSlotT2DefaultValueScale = 0.70;

    /// <summary>把「基础属性与随机词缀数值 (-N)%」的 roll 百分比换算为实际数值倍率（如 -60 → 0.4、-55 → 0.45、-30 → 0.7）。</summary>
    public static double ValueScaleFromRollPercent(double rollPercent)
        => Math.Round(1.0 + rollPercent / 100.0, 4);

    /// <summary>追忆强化等级带来的特性等级加成：30 级 +1，50 级再 +1（0 ~ 2）。</summary>
    public static int TraitLevelBonusFromLevel(int level)
    {
        int bonus = 0;
        if (level >= TraitBonusLevel1)
        {
            bonus++;
        }

        if (level >= TraitBonusLevel2)
        {
            bonus++;
        }

        return bonus;
    }

    /// <summary>
    /// 追忆词条（固有 / 随机）按稀有度允许的最佳 T 阶数字：稀有最高 T2、卓越最高 T1、至臻最高 T0。
    /// 档位数字越小越好，故允许的档位为「数字 &gt;= 返回值」的所有档（如稀有可用 T2 / T3，至臻可用 T0 ~ T3）。
    /// </summary>
    public static int BestAllowedTierNumber(MemoryRarity rarity) => rarity switch
    {
        MemoryRarity.Rare => 2,
        MemoryRarity.Excellent => 1,
        MemoryRarity.Pinnacle => 0,
        _ => 2,
    };

    /// <summary>该稀有度允许的最佳 T 阶标签（稀有 T2 / 卓越 T1 / 至臻 T0）。</summary>
    public static string BestAllowedTierLabel(MemoryRarity rarity) => "T" + BestAllowedTierNumber(rarity);

    /// <summary>
    /// 基础属性档位：按追忆稀有度取（至臻 = 第 1 档 = 索引 0 最好，卓越 = 第 2 档，稀有 = 第 3 档最差）。
    /// 基础属性数据固定为 3 档（档位标签：至臻 / 卓越 / 稀有）；若档位数不是 3，按 [0, tierCount - 1] 等比映射兜底。
    /// </summary>
    public static int BaseTierIndexForRarity(MemoryRarity rarity, int tierCount)
    {
        if (tierCount <= 1)
        {
            return 0;
        }

        int rank = rarity switch
        {
            MemoryRarity.Pinnacle => 0,
            MemoryRarity.Excellent => 1,
            MemoryRarity.Rare => 2,
            _ => 2,
        };

        int index = tierCount == 3
            ? rank
            : (int)Math.Round(rank * (tierCount - 1) / 2.0, MidpointRounding.AwayFromZero);
        return Math.Clamp(index, 0, tierCount - 1);
    }
}

/// <summary><see cref="MemoryKind"/> 的显示名与页面信息。</summary>
public static class MemoryKinds
{
    public static IReadOnlyList<MemoryKind> All { get; } = new[]
    {
        MemoryKind.Origin, MemoryKind.Discipline, MemoryKind.Progress,
    };

    public static string DisplayName(this MemoryKind kind) => kind switch
    {
        MemoryKind.Origin => AffixTags.MemoryOrigin,
        MemoryKind.Discipline => AffixTags.MemoryDiscipline,
        MemoryKind.Progress => AffixTags.MemoryProgress,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "未知的追忆种类。"),
    };

    public static string ShortName(this MemoryKind kind) => kind switch
    {
        MemoryKind.Origin => "本源",
        MemoryKind.Discipline => "守己",
        MemoryKind.Progress => "奋进",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "未知的追忆种类。"),
    };

    public static string PageSlug(this MemoryKind kind) => kind switch
    {
        MemoryKind.Origin => "Memory_of_Origin",
        MemoryKind.Discipline => "Memory_of_Discipline",
        MemoryKind.Progress => "Memory_of_Progress",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "未知的追忆种类。"),
    };

    public static int SlotIndex(this MemoryKind kind) => (int)kind;
}

/// <summary><see cref="MemoryRarity"/> 的显示名、颜色与绑定的追忆等级。</summary>
public static class MemoryRarities
{
    /// <summary>三档稀有度：稀有 / 卓越 / 至臻（普通、魔法已删除）。</summary>
    public static IReadOnlyList<MemoryRarity> All { get; } = new[]
    {
        MemoryRarity.Rare, MemoryRarity.Excellent, MemoryRarity.Pinnacle,
    };

    public static string DisplayName(this MemoryRarity rarity) => rarity switch
    {
        MemoryRarity.Rare => "稀有",
        MemoryRarity.Excellent => "卓越",
        MemoryRarity.Pinnacle => "至臻",
        _ => throw new ArgumentOutOfRangeException(nameof(rarity), rarity, "未知的追忆稀有度。"),
    };

    /// <summary>稀有度对应的颜色名：紫 / 金 / 红。</summary>
    public static string ColorName(this MemoryRarity rarity) => rarity switch
    {
        MemoryRarity.Rare => "紫",
        MemoryRarity.Excellent => "金",
        MemoryRarity.Pinnacle => "红",
        _ => throw new ArgumentOutOfRangeException(nameof(rarity), rarity, "未知的追忆稀有度。"),
    };

    /// <summary>界面用稀有度颜色（深色主题上的高亮色）。</summary>
    public static string ColorHex(this MemoryRarity rarity) => rarity switch
    {
        MemoryRarity.Rare => "#B07CFF",
        MemoryRarity.Excellent => "#F0C24B",
        MemoryRarity.Pinnacle => "#FF5A5A",
        _ => throw new ArgumentOutOfRangeException(nameof(rarity), rarity, "未知的追忆稀有度。"),
    };

    /// <summary>该稀有度绑定的追忆等级（不可修改）：稀有 30 / 卓越 40 / 至臻 50。</summary>
    public static int MaxLevel(this MemoryRarity rarity) => rarity switch
    {
        MemoryRarity.Rare => 30,
        MemoryRarity.Excellent => 40,
        MemoryRarity.Pinnacle => 50,
        _ => throw new ArgumentOutOfRangeException(nameof(rarity), rarity, "未知的追忆稀有度。"),
    };
}

/// <summary><see cref="MemoryAffixSlot"/> 的显示名、数量与标签名。</summary>
public static class MemoryAffixSlots
{
    public static IReadOnlyList<MemoryAffixSlot> All { get; } = new[]
    {
        MemoryAffixSlot.Base, MemoryAffixSlot.Inherent, MemoryAffixSlot.Random,
    };

    /// <summary>词条位完整名称：基础词条 / 固有词条 / 随机词条。</summary>
    public static string DisplayName(this MemoryAffixSlot slot) => slot switch
    {
        MemoryAffixSlot.Base => AffixTags.MemoryBaseAffix,
        MemoryAffixSlot.Inherent => AffixTags.MemoryInherentAffix,
        MemoryAffixSlot.Random => AffixTags.MemoryRandomAffix,
        _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, "未知的追忆词条位。"),
    };

    /// <summary>短标签（界面徽标）：基础 / 固有 / 随机。</summary>
    public static string ShortLabel(this MemoryAffixSlot slot) => slot switch
    {
        MemoryAffixSlot.Base => "基础",
        MemoryAffixSlot.Inherent => "固有",
        MemoryAffixSlot.Random => "随机",
        _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, "未知的追忆词条位。"),
    };

    /// <summary>每个追忆里该词条位的数量：基础 1 / 固有 2 / 随机 2。</summary>
    public static int SlotCount(this MemoryAffixSlot slot) => slot switch
    {
        MemoryAffixSlot.Base => MemoryRules.BaseAffixCount,
        MemoryAffixSlot.Inherent => MemoryRules.InherentAffixCount,
        MemoryAffixSlot.Random => MemoryRules.RandomAffixCount,
        _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, "未知的追忆词条位。"),
    };
}
