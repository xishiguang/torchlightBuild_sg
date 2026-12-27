using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 「计算」页一轮全量计算的不可变输入快照。全部字段在 UI 线程采集（其中词缀列表已是不可变文本快照，
/// 武器局部文本与技能引用也已固化为快照/只读库对象），后台线程执行计算时不再访问任何可变 Loadout / BuildState 集合。
/// </summary>
public sealed record CalculatorComputationInput(
    BuildAffixList AffixList,
    int Level,
    int EnemyLevel,
    double Strength,
    double Intelligence,
    double Dexterity,
    string? SelectedSkillId,
    int SelectedSkillRowIndex,
    Skill? SelectedSkill,
    int SelectedSkillLevel,
    AttackWeaponSnapshot? Weapon,
    BlessingSnapshot? Blessings = null,
    double MonsterArmor = GameConstants.DefaultMonsterArmor,
    double MonsterResistancePercent = GameConstants.DefaultMonsterResistancePercent,
    HeroTraitSnapshot? HeroTraits = null,
    SpecialSkillDefinition? SpecialSkill = null,
    AttackWeaponSnapshot? OffhandWeapon = null);

/// <summary>「计算」页一轮全量计算的纯结果包（不含任何 WPF 对象，可安全跨线程传递）。</summary>
public sealed record CalculatorComputationResult(
    BuildAffixList AffixList,
    SpecialDamagePresence SpecialDamage,
    string? SelectedSkillId,
    int SelectedSkillRowIndex,
    BasicFlatDamageResult BasicFlatDamage,
    LifeCalculationResult Life,
    ShieldCalculationResult Shield,
    ManaCalculationResult Mana,
    ResistanceCalculationResult Resistances,
    IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> StatResults,
    SurvivalValueResult SurvivalValue,
    int EnemyLevel,
    MonsterMitigationResult? MonsterMitigation = null,
    BurstSkillCalculationResult? Burst = null);

/// <summary>组合各专项计算器的一次性纯函数入口（供「计算」页后台任务调用）。</summary>
public static class CalculatorComputation
{
    public static CalculatorComputationResult Compute(CalculatorComputationInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        BuildAffixList list = input.AffixList;
        BasicFlatDamageResult basicFlat = BasicFlatDamageCalculator.Calculate(
            list, input.SelectedSkill, input.SelectedSkillLevel, input.Weapon);
        LifeCalculationResult life = LifeCalculator.Calculate(input.Level, list);
        ShieldCalculationResult shield = ShieldCalculator.Calculate(input.Level, list);
        ManaCalculationResult mana = ManaCalculator.Calculate(input.Level, list);
        ResistanceCalculationResult resistances = ResistanceCalculator.Calculate(input.Level, list);
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> baseStats = AffixStatCalculator.Calculate(
            list, input.Strength, input.Intelligence, input.Dexterity, input.SelectedSkill, input.SelectedSkillLevel, input.Blessings, input.HeroTraits);
        var stats = new Dictionary<CalcAffixStatRow, StatAffixResult>(baseStats);
        BurstSkillCalculationResult? burst = null;
        if (input.SpecialSkill is { } specialSkill)
        {
            burst = BurstSkillCalculator.Calculate(
                list, specialSkill, input.HeroTraits, input.Level, input.SelectedSkill, input.Weapon, input.OffhandWeapon, stats);
            foreach (KeyValuePair<CalcAffixStatRow, StatAffixResult> row in burst.Rows)
            {
                stats[row.Key] = row.Value;
            }
        }

        SurvivalValueResult survival = SurvivalValueCalculator.Calculate(
            stats[CalcAffixStatRow.Armor].ResultValue, resistances, list, life.RoundedMaxLife + shield.RoundedMaxShield, input.Blessings);
        MonsterMitigationResult monster = MonsterMitigationCalculator.Calculate(list, input.MonsterArmor, input.MonsterResistancePercent);

        return new CalculatorComputationResult(
            list,
            OutputRowVisibility.DetectSpecialDamage(list),
            input.SelectedSkillId,
            input.SelectedSkillRowIndex,
            basicFlat,
            life,
            shield,
            mana,
            resistances,
            stats,
            survival,
            input.EnemyLevel,
            monster,
            burst);
    }
}
