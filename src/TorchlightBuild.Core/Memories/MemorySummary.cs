namespace TorchlightBuild.Core.Memories;

/// <summary>
/// 三个追忆槽位汇总后的属性加成（全部为「普通词条同名相加」后的结果，单位与 <see cref="BuildState"/> 一致：
/// 名称以 <c>Percent</c> 结尾的是百分点，其余是固定值）。
/// 未接入计算的追忆属性（召唤物、格挡、技能范围、元素抗性上限等）只保留在词缀文本与词条库中，不进入本汇总。
/// </summary>
public sealed class MemorySummary
{
    /// <summary>空汇总（未装配任何追忆时使用）。</summary>
    public static MemorySummary Empty { get; } = new();

    /// <summary>实际生效的追忆数量（装配了词条或提供了特性等级加成的槽位数）。</summary>
    public int EquippedMemories { get; init; }

    /// <summary>参与汇总的带数值词缀条数。</summary>
    public int NumericAffixCount { get; init; }

    // ---------- 三维 ----------
    public double Strength { get; init; }

    public double Dexterity { get; init; }

    public double Intelligence { get; init; }

    // ---------- 生命 / 护盾 ----------
    public double LifeFlat { get; init; }

    public double LifeIncreasedPercent { get; init; }

    public double EnergyShieldFlat { get; init; }

    public double EnergyShieldIncreasedPercent { get; init; }

    // ---------- 护甲 / 闪避 ----------
    public double ArmorFlat { get; init; }

    public double ArmorIncreasedPercent { get; init; }

    public double EvasionFlat { get; init; }

    public double EvasionIncreasedPercent { get; init; }

    // ---------- 伤害 ----------
    public double DamageIncreasedPercent { get; init; }

    public double AttackDamageIncreasedPercent { get; init; }

    public double SpellDamageIncreasedPercent { get; init; }

    public double DotDamageIncreasedPercent { get; init; }

    // ---------- 速度 ----------
    public double AttackSpeedIncreasedPercent { get; init; }

    public double CastSpeedIncreasedPercent { get; init; }

    public double MovementSpeedIncreasedPercent { get; init; }

    // ---------- 暴击 ----------
    public double CritValueIncreasedPercent { get; init; }

    public double AttackCritValueIncreasedPercent { get; init; }

    public double SpellCritValueIncreasedPercent { get; init; }

    /// <summary>暴击伤害提高（百分点，直接加到 150% 基础上）。</summary>
    public double CritDamageFlatPercent { get; init; }

    public double AttackCritDamageFlatPercent { get; init; }

    public double SpellCritDamageFlatPercent { get; init; }

    // ---------- 英雄特性等级 ----------
    /// <summary>来自词条的「英雄特性等级」固定值合计（如固有词条 +2）。</summary>
    public double TraitLevelFlat { get; init; }

    /// <summary>来自追忆强化等级的「特性等级 +1」（30 级 / 50 级各 +1，三个追忆累加）。</summary>
    public int TraitLevelFromMemoryLevel { get; init; }

    /// <summary>本源的追忆为对应特性（45 级特性）提供的特性等级加成（强化等级 + 词条固定值）。</summary>
    public int OriginTraitLevelBonus { get; init; }

    /// <summary>守己的追忆为对应特性（2 号特性）提供的特性等级加成（强化等级 + 词条固定值）。</summary>
    public int DisciplineTraitLevelBonus { get; init; }

    /// <summary>奋进的追忆为对应特性（3 号特性）提供的特性等级加成（强化等级 + 词条固定值）。</summary>
    public int ProgressTraitLevelBonus { get; init; }

    /// <summary>追忆复苏基础特性追忆（0 号槽）为基础特性提供的特性等级加成；未启用时为 0。</summary>
    public int BaseTraitLevelBonus { get; init; }

    /// <summary>单个追忆为「对应特性」提供的特性等级加成（强化 30 / 50 级 + 词条「英雄特性等级」）。</summary>
    public int TraitLevelBonusFor(MemoryKind kind) => kind switch
    {
        MemoryKind.Origin => OriginTraitLevelBonus,
        MemoryKind.Discipline => DisciplineTraitLevelBonus,
        MemoryKind.Progress => ProgressTraitLevelBonus,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "未知的追忆种类。"),
    };

    /// <summary>单个追忆对应特性的最终等级 = 基础 1 级 + 该追忆提供的加成。</summary>
    public int TraitLevelFor(MemoryKind kind) => 1 + TraitLevelBonusFor(kind);

    /// <summary>追忆提供的特性等级总加成（三个追忆累加）= 词条固定值 + 强化等级加成。</summary>
    public int TraitLevelBonus => (int)Math.Round(TraitLevelFlat, MidpointRounding.AwayFromZero) + TraitLevelFromMemoryLevel;

    /// <summary>是否对任何已接入的属性产生了非零加成。</summary>
    public bool HasAnyEffect => EquippedMemories > 0;
}
