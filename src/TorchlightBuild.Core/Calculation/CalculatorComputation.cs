using System.Globalization;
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
    SkillHitMode SkillHitMode = SkillHitMode.OneProjectile,
    IReadOnlyList<(Skill Support, int Level)>? SelectedSkillSupports = null,
    bool IsMonsterFrostbitten = false,
    HeroTraitSnapshot? HeroTraits = null,
    bool IsDamageLuckyEnabled = false,
    bool IsDamageSuperLuckyEnabled = false,
    bool IsMonsterParalyzed = false,
    int MonsterParalysisStacks = GameConstants.DefaultParalysisStacks,
    AttackWeaponSnapshot? OffhandWeapon = null,
    SpecialSkillDefinition? SpecialSkill = null,
    bool IsStationary = false);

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
    DpsResult? Dps = null,
    SkillShotProfile? Shot = null,
    BurstSkillCalculationResult? Burst = null,
    SeethingSpiritCalculationResult? Seething = null,
    RangerOfGloryCalculationResult? Ranger = null,
    LethalFlashCalculationResult? LethalFlash = null,
    ZealotOfWarCalculationResult? Zealot = null,
    MultistrikeResult? Multistrike = null,
    WindStalkerCalculationResult? WindStalker = null,
    BlockStats? Block = null);

/// <summary>组合各专项计算器的一次性纯函数入口（供「计算」页后台任务调用）。</summary>
public static class CalculatorComputation
{
    public static CalculatorComputationResult Compute(CalculatorComputationInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        BuildAffixList list = input.AffixList;
        HeroTraitEffects traitEffects = HeroTraitEffectBuilder.Build(input.HeroTraits, list, input.Blessings);

        // 技能等级：面板等级 + 词缀列表中的「+N XX技能等级」加成；超过 20 级的部分提供额外增伤乘区。
        // 辅助技能同样读取词缀等级加成（辅助技能效果数值随等级提升）。
        IReadOnlyList<SkillLevelBonusSource> levelSources = SkillLevelResolver.CollectSources(list);
        SkillLevelSnapshot? skillLevels = input.SelectedSkill is { } levelSkill
            ? SkillLevelResolver.Resolve(levelSkill, input.SelectedSkillLevel, allSources: levelSources)
            : null;
        int selectedSkillLevel = skillLevels?.EffectiveLevel ?? input.SelectedSkillLevel;

        BlockStats block = BlockCalculator.Calculate(list, input.HeroTraits, input.IsStationary);

        var resolvedSupports = new List<(Skill Support, int Level)>();
        if (input.SelectedSkillSupports is { } inputSupports)
        {
            foreach ((Skill support, int supportLevel) in inputSupports)
            {
                int effective = SkillLevelResolver.Resolve(support, supportLevel, allSources: levelSources).EffectiveLevel;
                resolvedSupports.Add((support, effective));
            }
        }

        MultistrikeResult multistrike = MultistrikeCalculator.Calculate(
            list, input.SelectedSkill, selectedSkillLevel, resolvedSupports, input.HeroTraits);

        // 影袭 · 幻影：初始幻影数量 0；从词缀列表、已挂载辅助技能与所选技能自身文本解析幻影数量 / 额外幻影伤害，
        // 并按同目标第 1 个 100%、其余每个 -70%（×0.30）折算单目标总倍率（概率来源按期望值计）。
        PhantomSnapshot phantoms = PhantomResolver.Resolve(input.SelectedSkill, selectedSkillLevel, list, resolvedSupports);

        // 伤害幸运 / 特别幸运：配置项 + 特性 + 词缀列表 + 当前所选主动技能及其挂载辅助技能文本
        var luckTexts = new List<string>();
        if (input.SelectedSkill is { } selectedSkill)
        {
            luckTexts.Add(selectedSkill.TextAt(selectedSkillLevel));
        }

        foreach ((Skill support, int supportLevel) in resolvedSupports)
        {
            luckTexts.Add(support.TextAt(supportLevel));
        }

        DamageLuckState luck = DamageLuckResolver.Resolve(
            list, traitEffects, input.IsDamageLuckyEnabled, input.IsDamageSuperLuckyEnabled, luckTexts);
        BasicFlatDamageResult basicFlat = BasicFlatDamageCalculator.Calculate(
            list, input.SelectedSkill, selectedSkillLevel, input.Weapon, luck, blessings: input.Blessings, traitEffects: traitEffects);
        LifeCalculationResult life = LifeCalculator.Calculate(input.Level, list, traitEffects);
        ShieldCalculationResult shield = ShieldCalculator.Calculate(input.Level, list, traitEffects);
        ManaCalculationResult mana = ManaCalculator.Calculate(input.Level, list);
        double extraResistanceCap = input.HeroTraits is { IsZealotOfWar: true, IsStationary: false }
            && string.Equals(input.HeroTraits.SelectedRevivalAffixId, ZealotOfWarTraitCalculator.SelfBindingId, StringComparison.Ordinal)
            ? -ZealotOfWarTraitCalculator.SelfBindingResistanceCapPenaltyPercent
            : 0;
        ResistanceCalculationResult resistances = ResistanceCalculator.Calculate(input.Level, list, input.Blessings, extraResistanceCap);
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats = AffixStatCalculator.Calculate(
            list, input.Strength, input.Intelligence, input.Dexterity, input.SelectedSkill, selectedSkillLevel,
            input.Blessings, input.Weapon, traitEffects, luck);
        SurvivalValueResult survival = SurvivalValueCalculator.Calculate(
            stats[CalcAffixStatRow.Armor].ResultValue, resistances, list, life.RoundedMaxLife + shield.RoundedMaxShield,
            input.Blessings, traitEffects.DamageReduction, block);
        MonsterMitigationResult monster = MonsterMitigationCalculator.Calculate(
            list, input.MonsterArmor, input.MonsterResistancePercent, input.Blessings);

        // 格挡生存行：由 BlockCalculator 填充，并参与 SurvivalValue 的击中承伤因子。
        var combinedStats = new Dictionary<CalcAffixStatRow, StatAffixResult>(stats)
        {
            [CalcAffixStatRow.Block] = BlockCalculator.BuildRow(block),
        };
        BurstSkillCalculationResult? burst = null;
        if (input.SpecialSkill is { } specialSkill)
        {
            burst = BurstSkillCalculator.Calculate(
                list, specialSkill, input.HeroTraits, input.Level, input.SelectedSkill,
                input.Weapon, input.OffhandWeapon, stats, luck, input.Blessings);
            var merged = new Dictionary<CalcAffixStatRow, StatAffixResult>(stats);
            foreach ((CalcAffixStatRow row, StatAffixResult value) in burst.Rows)
            {
                merged[row] = value;
            }

            combinedStats = merged;
        }

        // 投射物数量直接取「其他 · 投射物数量」行结算后的实际数量（技能基础 + 技能自身加成 + 通用词缀增量，已按上限 / 固定值封顶）
        StatAffixResult projectileRow = stats[CalcAffixStatRow.ProjectileCount];
        double actualProjectiles = Math.Max(1, projectileRow.ActualValue
            ?? (double.TryParse(projectileRow.BaseValueText, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed)
                ? parsed + projectileRow.ResultValue
                : 1 + projectileRow.ResultValue));
        SkillShotProfile shot = SkillShotProfileResolver.Resolve(
            input.SelectedSkill, selectedSkillLevel, input.SkillHitMode, actualProjectiles, resolvedSupports);

        DpsResult dps = DpsCalculator.Calculate(
            list, input.SelectedSkill, selectedSkillLevel, input.Weapon, basicFlat, stats, monster, input.Blessings, shot,
            FrostbiteSnapshot.Build(
                input.IsMonsterFrostbitten,
                stats[CalcAffixStatRow.FrostbiteValue].ResultValue,
                100 + stats[CalcAffixStatRow.FrostbiteEffect].ResultValue),
            traitEffects,
            ParalysisSnapshot.Build(
                input.IsMonsterParalyzed,
                input.MonsterParalysisStacks,
                100 + stats[CalcAffixStatRow.ParalysisEffect].ResultValue),
            skillLevels,
            phantoms);
        // 连续攻击是通用底层概念：平均额外攻击次数 × 连续攻击计数伤害倍率 × 连续攻击攻速 / 自带辅助等统一折进 DPS。
        dps = dps with { TotalDps = dps.TotalDps * multistrike.DamageMultiplier };

        SeethingSpiritCalculationResult? seething = null;
        RangerOfGloryCalculationResult? ranger = null;
        LethalFlashCalculationResult? lethalFlash = null;
        ZealotOfWarCalculationResult? zealot = null;
        WindStalkerCalculationResult? windStalker = null;
        if (input.HeroTraits?.IsSeethingSilhouette == true)
        {
            seething = SeethingSpiritCalculator.Calculate(
                input.HeroTraits, dps, stats, input.SelectedSkill, selectedSkillLevel,
                input.SkillHitMode, actualProjectiles, resolvedSupports,
                life.RoundedMaxLife, shield.RoundedMaxShield, shot);
            var mergedSeething = new Dictionary<CalcAffixStatRow, StatAffixResult>(combinedStats);
            foreach ((CalcAffixStatRow row, StatAffixResult value) in seething.Rows)
            {
                mergedSeething[row] = value;
            }

            combinedStats = mergedSeething;
        }

        if (input.HeroTraits?.IsRangerOfGlory == true)
        {
            ranger = RangerOfGloryCalculator.Calculate(input.HeroTraits, dps, input.SelectedSkill);
            if (ranger.Rows.Count > 0)
            {
                var mergedRanger = new Dictionary<CalcAffixStatRow, StatAffixResult>(combinedStats);
                foreach ((CalcAffixStatRow row, StatAffixResult value) in ranger.Rows)
                {
                    mergedRanger[row] = value;
                }

                combinedStats = mergedRanger;
            }
        }

        if (input.HeroTraits?.IsLethalFlash == true)
        {
            lethalFlash = LethalFlashCalculator.Calculate(input.HeroTraits, dps, input.SelectedSkill, list);
            if (lethalFlash.Rows.Count > 0)
            {
                var mergedLethal = new Dictionary<CalcAffixStatRow, StatAffixResult>(combinedStats);
                foreach ((CalcAffixStatRow row, StatAffixResult value) in lethalFlash.Rows)
                {
                    mergedLethal[row] = value;
                }

                combinedStats = mergedLethal;
            }
        }

        if (input.HeroTraits?.IsZealotOfWar == true)
        {
            zealot = ZealotOfWarCalculator.Calculate(input.HeroTraits, dps, input.SelectedSkill, list);
            if (zealot.Rows.Count > 0)
            {
                var mergedZealot = new Dictionary<CalcAffixStatRow, StatAffixResult>(combinedStats);
                foreach ((CalcAffixStatRow row, StatAffixResult value) in zealot.Rows)
                {
                    mergedZealot[row] = value;
                }

                combinedStats = mergedZealot;
            }
        }

        if (input.HeroTraits?.IsWindStalker == true)
        {
            windStalker = WindStalkerCalculator.Calculate(input.HeroTraits, dps, stats, multistrike, input.SelectedSkill);
            if (windStalker.Rows.Count > 0)
            {
                var mergedWind = new Dictionary<CalcAffixStatRow, StatAffixResult>(combinedStats);
                foreach ((CalcAffixStatRow row, StatAffixResult value) in windStalker.Rows)
                {
                    mergedWind[row] = value;
                }

                combinedStats = mergedWind;
            }
        }

        if (multistrike.IsEligible)
        {
            var mergedMultistrike = new Dictionary<CalcAffixStatRow, StatAffixResult>(combinedStats)
            {
                [CalcAffixStatRow.Multistrike] = MultistrikeCalculator.BuildRow(multistrike),
            };
            combinedStats = mergedMultistrike;
        }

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
            combinedStats,
            survival,
            input.EnemyLevel,
            monster,
            dps,
            shot,
            burst,
            seething,
            ranger,
            lethalFlash,
            zealot,
            multistrike,
            windStalker,
            block);
    }
}
