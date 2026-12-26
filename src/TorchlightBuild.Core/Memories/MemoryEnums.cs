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

/// <summary>追忆稀有度：普通（白）/ 魔法（蓝）/ 稀有（紫）/ 卓越（金）/ 至臻（红）。</summary>
public enum MemoryRarity
{
    Common,
    Magic,
    Rare,
    Excellent,
    Pinnacle,
}

/// <summary>追忆词条位：1 条基础词条 + 2 条固有词条 + 2 条随机词条（复苏词条暂不纳入）。</summary>
public enum MemoryAffixSlot
{
    /// <summary>基础词条（来自「基础属性」词缀库，数值随追忆强化等级提升，共 40 档）。</summary>
    Base,

    /// <summary>固有词条（来自「固有词缀」词缀库，档位 T1 ~ T3）。</summary>
    Inherent,

    /// <summary>随机词条（来自「随机词缀」词缀库，档位 T0 ~ T3）。</summary>
    Random,
}

/// <summary>追忆的固定规则常量与派生显示名。</summary>
public static class MemoryRules
{
    /// <summary>追忆的全局最高强化等级（至臻）。</summary>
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

    /// <summary>已开放的追忆槽位编号（1 / 2 / 3；0 号槽位暂不可选）。</summary>
    public static IReadOnlyList<int> OpenSlots { get; } = new[] { 1, 2, 3 };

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
    /// 基础属性档位：tlidb 给出 40 档（档 1 = 最好 = 追忆 50 级，档 40 = 最差 = 追忆 1 级）。
    /// 这里按强化等级 1..50 线性映射到 [0, tierCount - 1]（0 = 最好档）。
    /// <para>tlidb 未公开逐级门槛，线性映射为占位假设，待游戏内实测校准。</para>
    /// </summary>
    public static int BaseTierIndexForLevel(int level, int tierCount)
    {
        if (tierCount <= 1)
        {
            return 0;
        }

        int clamped = Math.Clamp(level, 1, AbsoluteMaxLevel);
        double ratio = (AbsoluteMaxLevel - clamped) / (double)(AbsoluteMaxLevel - 1);
        int index = (int)Math.Round(ratio * (tierCount - 1), MidpointRounding.AwayFromZero);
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

/// <summary><see cref="MemoryRarity"/> 的显示名、颜色与最大追忆等级。</summary>
public static class MemoryRarities
{
    public static IReadOnlyList<MemoryRarity> All { get; } = new[]
    {
        MemoryRarity.Common, MemoryRarity.Magic, MemoryRarity.Rare, MemoryRarity.Excellent, MemoryRarity.Pinnacle,
    };

    public static string DisplayName(this MemoryRarity rarity) => rarity switch
    {
        MemoryRarity.Common => "普通",
        MemoryRarity.Magic => "魔法",
        MemoryRarity.Rare => "稀有",
        MemoryRarity.Excellent => "卓越",
        MemoryRarity.Pinnacle => "至臻",
        _ => throw new ArgumentOutOfRangeException(nameof(rarity), rarity, "未知的追忆稀有度。"),
    };

    /// <summary>稀有度对应的颜色名：白 / 蓝 / 紫 / 金 / 红。</summary>
    public static string ColorName(this MemoryRarity rarity) => rarity switch
    {
        MemoryRarity.Common => "白",
        MemoryRarity.Magic => "蓝",
        MemoryRarity.Rare => "紫",
        MemoryRarity.Excellent => "金",
        MemoryRarity.Pinnacle => "红",
        _ => throw new ArgumentOutOfRangeException(nameof(rarity), rarity, "未知的追忆稀有度。"),
    };

    /// <summary>界面用稀有度颜色（深色主题上的高亮色）。</summary>
    public static string ColorHex(this MemoryRarity rarity) => rarity switch
    {
        MemoryRarity.Common => "#E6E9F0",
        MemoryRarity.Magic => "#5AA9FF",
        MemoryRarity.Rare => "#B07CFF",
        MemoryRarity.Excellent => "#F0C24B",
        MemoryRarity.Pinnacle => "#FF5A5A",
        _ => throw new ArgumentOutOfRangeException(nameof(rarity), rarity, "未知的追忆稀有度。"),
    };

    /// <summary>该稀有度的最大追忆等级：普通 10 / 魔法 20 / 稀有 30 / 卓越 40 / 至臻 50。</summary>
    public static int MaxLevel(this MemoryRarity rarity) => rarity switch
    {
        MemoryRarity.Common => 10,
        MemoryRarity.Magic => 20,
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
