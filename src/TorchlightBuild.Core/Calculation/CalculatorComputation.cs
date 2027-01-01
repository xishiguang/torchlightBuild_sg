using System.Globalization;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using TorchlightBuild.Core.Summons;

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
    bool IsStationary = false,
    bool IsNearEnemyCombat = true,
    bool HasActiveCurseSkill = false,
    IReadOnlyList<ElixirRegenSkillSnapshot>? ElixirSkills = null,
    double SpellBurstTriggersPerSecond = 0,
    StatusConfig? Statuses = null,
    DamageCalcMode CalcMode = DamageCalcMode.Hit,
    bool SelectedSkillIsPassive = false,
    double RecentManaConsumed = 0,
    double SealedMana = 0,
    double SealedLife = 0,
    bool HasBond = false,
    int BondStacks = 0,
    IReadOnlyList<PassiveSkillReservationInput>? PassiveSkills = null,
    double Dominance = 0,
    bool RecentIntelligentConstructSkillCast = false,
    bool RecentMagusSkillCast = false,
    bool HasFortitude = false,
    int FortitudeStacks = 0,
    FrostBoltConditions? FrostBolt = null,
    int ExcitementStacks = 0,
    bool IsMoving = false,
    int SummonCount = 0,
    MagusSkillMode MagusSkillMode = MagusSkillMode.Normal,
    LayerStateSnapshot? LayerStates = null);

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
    BlockStats? Block = null,
    StatusSnapshot? Statuses = null,
    DotCalculationResult? Dot = null,
    DamageCalcMode CalcMode = DamageCalcMode.Hit,
    SummonCalculationResult? Summon = null,
    ManaSealResult? ManaSeal = null);

/// <summary>组合各专项计算器的一次性纯函数入口（供「计算」页后台任务调用）。</summary>
public static class CalculatorComputation
{
    public static CalculatorComputationResult Compute(CalculatorComputationInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        bool clock = HomingFrostBolt.HasClock(input.HeroTraits, input.SelectedSkill?.Id,
            input.SelectedSkillRowIndex, input.SelectedSkillIsPassive);
        BuildAffixList list = input.AffixList.HasClockwork == clock
            ? input.AffixList : input.AffixList with { HasClockwork = clock };
        // 聚能祝福层数默认按有效层数上限计算（基础 4 + 全部「聚能祝福层数上限」词缀，含公正预言上限转移修正）；
        // 手动模式尊重输入的层数，最多取当前有效上限。
        BlessingCaps rawBlessingCaps = BlessingSegmentEvaluator.ComputeCaps(list);
        BlessingCaps effectiveBlessingCaps = HeroTraitEffectBuilder.AdjustBlessingCaps(rawBlessingCaps, input.HeroTraits);
        BlessingSnapshot? blessings = input.Blessings;
        if (blessings is { IsFocusEnabled: true })
        {
            int cap = Math.Max(0, effectiveBlessingCaps.Focus);
            blessings = blessings with { FocusStacks = blessings.AutoFocusStacks ? cap : Math.Clamp(blessings.FocusStacks, 0, cap) };
        }

        HeroTraitEffects traitEffects = HeroTraitEffectBuilder.Build(input.HeroTraits, rawBlessingCaps, blessings);

        // 新状态（入定 / 王权 / 樊笼，2027-01-01）：配置页勾选与层数快照，默认三项均启用且满层。
        LayerStateSnapshot layerStates = input.LayerStates ?? LayerStateSnapshot.None;

        // 移动类词缀（2027-01-01）：配置页勾选「停止移动 / 正在移动」即视为对应触发词缀生效，不计移动距离与触发间隔。
        MovementAffixEffects movement = MovementAffixCalculator.Evaluate(list, input.IsStationary, input.IsMoving, input.SelectedSkill);

        // 技能等级：面板等级 + 词缀列表中的「+N XX技能等级」加成；超过 20 级的部分提供额外增伤乘区。
        // 辅助技能同样读取词缀等级加成（辅助技能效果数值随等级提升）。
        IReadOnlyList<SkillLevelBonusSource> levelSources = SkillLevelResolver.CollectSources(list);
        SkillLevelSnapshot? skillLevels = input.SelectedSkill is { } levelSkill
            ? SkillLevelResolver.Resolve(levelSkill, input.SelectedSkillLevel, allSources: levelSources,
                isCoreSkill: !input.SelectedSkillIsPassive && input.SelectedSkillRowIndex == 0)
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

        // 有效辅助视图（R11 / T-12）：技能页辅助 ∪ 词缀授予辅助（A7 目标范围 / A8 条件与轮换覆盖率 / A9 同名取等级高）。
        // 仅用于计算，不写回 SkillLoadout、不占槽、不影响能量 / 校验 / 导出。
        IReadOnlyList<EffectiveSupport> effectiveSupports = EffectiveSupportResolver.ResolveForSkill(
            list, resolvedSupports, input.SelectedSkill, input.SelectedSkillRowIndex, input.SelectedSkillIsPassive);
        IReadOnlyList<(Skill Support, int Level)> resolvedSupportLevels = EffectiveSupportResolver.ToSupportLevels(effectiveSupports);

        MultistrikeResult multistrike = MultistrikeCalculator.Calculate(
            list, input.SelectedSkill, selectedSkillLevel, effectiveSupports, input.HeroTraits, layerStates);

        // 影袭 · 幻影：初始幻影数量 0；从词缀列表、已挂载辅助技能与所选技能自身文本解析幻影数量 / 额外幻影伤害，
        // 并按同目标第 1 个 100%、其余每个 -70%（×0.30）折算单目标总倍率（概率来源按期望值计）。
        PhantomSnapshot phantoms = PhantomResolver.Resolve(input.SelectedSkill, selectedSkillLevel, list, resolvedSupportLevels);

        // 当前主技能辅助增伤/投射物数量、诅咒来源判定（只作用于当前主技能或全局条件判定，不把辅助文本塞进全局词缀列表）
        bool hasCurseSource = CurseDamageResolver.ResolveHasCurseSource(list, input.HasActiveCurseSkill)
            || CoreTalentRules.HasCoreTalent(list, "在劫难逃");
        TangleSnapshot tangle = TangleResolver.Resolve(list);
        // 纠缠同调：拥有该状态时按（纠缠数量上限 − 敌人最大可附身数量）× 40% 提供额外伤害
        StatAffixContribution? tangleHarmony = TangleResolver.ResolveHarmonyContribution(list, tangle);
        // 被法术纠缠辅助的技能视为纠缠技能（适配所有「纠缠」增伤；伤害按敌人最大附身数量乘算）
        bool isTangleSkill = clock || TangleResolver.IsTangleSkill(input.SelectedSkill, resolvedSupportLevels);
        SupportDamageResult supportDamage = SupportDamageResolver.Resolve(
            effectiveSupports, input.SelectedSkill, hasCurseSource, input.IsNearEnemyCombat, tangle.ActiveCount, isTangleSkill);

        // 伤害幸运 / 特别幸运：配置项 + 特性 + 词缀列表 + 当前所选主动技能及其挂载辅助技能文本
        var luckTexts = new List<string>();
        if (input.SelectedSkill is { } selectedSkill)
        {
            luckTexts.Add(selectedSkill.TextAt(selectedSkillLevel));
        }

        foreach (EffectiveSupport supportEntry in effectiveSupports)
        {
            luckTexts.Add(supportEntry.Support.TextAt(Math.Max(1, supportEntry.Level)));
        }

        DamageLuckState luck = DamageLuckResolver.Resolve(
            list, traitEffects, input.IsDamageLuckyEnabled, input.IsDamageSuperLuckyEnabled, luckTexts);
        double extraResistanceCap = input.HeroTraits is { IsZealotOfWar: true, IsStationary: false }
            && string.Equals(input.HeroTraits.SelectedRevivalAffixId, ZealotOfWarTraitCalculator.SelfBindingId, StringComparison.Ordinal)
            ? -ZealotOfWarTraitCalculator.SelfBindingResistanceCapPenaltyPercent
            : 0;
        ResistanceCalculationResult resistances = ResistanceCalculator.Calculate(input.Level, list, blessings, extraResistanceCap);
        StatusConfig statusConfig = input.Statuses ?? StatusConfig.None;
        bool hotHands = CoreTalentRules.HasCoreTalent(list, "炙手可热");
        StatusConfig effectiveStatusConfig = statusConfig;
        if (hotHands) effectiveStatusConfig = effectiveStatusConfig with { CharacterSpellAggression = true };
        StatusSnapshot statusSnapshot = StatusEffectResolver.Resolve(
            list, effectiveStatusConfig, blessings, traitEffects, hotHands ? 100.0 : 0.0);
        // 角色状态「迅捷」：激活时额外提高 8% × 「迅捷效果」倍率的攻击 / 施法 / 移动速度与位移技能冷却回复速度，
        // 由 AffixStatCalculator 注入对应速度行；未激活时为 0（不注入）。
        double swiftExtraSpeedPercent = statusSnapshot.Get(StatusSnapshot.Swift).IsActive
            ? GameConstants.SwiftExtraSpeedPercent * statusSnapshot.Factor(StatusSnapshot.Swift)
            : 0;
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats = AffixStatCalculator.Calculate(
            list, input.Strength, input.Intelligence, input.Dexterity, input.SelectedSkill, selectedSkillLevel,
            blessings, input.Weapon, traitEffects, luck,
            supportDamage.ProjectileCountBonus, supportDamage.ProjectileCountContributions, supportDamage,
            isTangleSkill, input.SpellBurstTriggersPerSecond, supportDamage.SpeedContributions,
            statuses: statusConfig, hasCurseSource: hasCurseSource,
            isNearEnemy: input.IsNearEnemyCombat, isFrostbitten: input.IsMonsterFrostbitten,
            excitementStacks: input.ExcitementStacks, movement: movement,
            block: block, swiftExtraSpeedPercent: swiftExtraSpeedPercent);
        double finalStrength = stats.TryGetValue(CalcAffixStatRow.Strength, out StatAffixResult? strStat) ? strStat.ResultValue : input.Strength;
        double finalIntelligence = stats.TryGetValue(CalcAffixStatRow.Intelligence, out StatAffixResult? intStat0) ? intStat0.ResultValue : input.Intelligence;
        LifeCalculationResult life = LifeCalculator.Calculate(input.Level, list, traitEffects, finalStrength);
        ManaCalculationResult mana = ManaCalculator.Calculate(
            input.Level, list,
            stats.TryGetValue(CalcAffixStatRow.Intelligence, out StatAffixResult? intelStat) ? intelStat.ResultValue : 0);
        ShieldCalculationResult shield = ShieldCalculator.Calculate(
            input.Level, list, traitEffects, input.RecentManaConsumed, input.SealedMana, input.SealedLife, finalIntelligence, mana.MaxMana, life.MaxLife);
        ManaSealResult manaSeal = ManaSealCalculator.Calculate(
            list, input.PassiveSkills, mana.MaxMana, life.MaxLife, blessings, traitEffects);
        double unreservedLife = Math.Max(0, life.MaxLife - manaSeal.ReservedLife);
        double unreservedMana = Math.Max(0, mana.MaxMana - manaSeal.ReservedMana);
        double focusConvertedPhysicalFlat = 0;
        if (CoreTalentRules.HasCoreTalent(list, "聚气凝神")
            && blessings is { IsFocusEnabled: true, FocusStacks: > 0 })
        {
            focusConvertedPhysicalFlat = mana.MaxMana * 0.01 * blessings.FocusStacks;
        }
        double finalDexterity = stats.TryGetValue(CalcAffixStatRow.Dexterity, out StatAffixResult? dexStat) ? dexStat.ResultValue : input.Dexterity;
        BasicFlatDamageResult basicFlat = BasicFlatDamageCalculator.Calculate(
            list, input.SelectedSkill, selectedSkillLevel, input.Weapon, luck, input.OffhandWeapon,
            blessings: blessings, traitEffects: traitEffects, focusConvertedPhysicalFlat: focusConvertedPhysicalFlat,
            strength: finalStrength, dexterity: finalDexterity, intelligence: finalIntelligence);
        int enemyDamageAilmentCount =
            (statusConfig.MonsterIgnited ? 1 : 0) + (statusConfig.MonsterTrauma ? 1 : 0) + (statusConfig.MonsterWithered ? 1 : 0);
        int enemyStatusCount =
            (input.IsMonsterFrostbitten ? 1 : 0) + (input.IsMonsterParalyzed ? 1 : 0)
            + (statusConfig.MonsterFrozen ? 1 : 0) + (statusConfig.MonsterIgnited ? 1 : 0)
            + (statusConfig.MonsterTrauma ? 1 : 0) + (statusConfig.MonsterWithered ? 1 : 0);
        bool isAttackSkill = basicFlat.IsAttackSkill
            ?? (input.SelectedSkill is not null && OutputRowVisibility.IsAttackSkill(input.SelectedSkill));
        double avoidAffixPercent = AdditionalStatCalculator.CalculateAvoidDamagePercent(list);
        StatusDamageProfile statusProfile = StatusEffectResolver.BuildDamageProfile(
            statusSnapshot, input.SelectedSkill, isAttackSkill, avoidAffixPercent);
        double damageTransferPct = AdditionalStatCalculator.CalculateDamageTransferPercent(list);
        if (damageTransferPct > 0)
        {
            statusProfile = statusProfile with
            {
                AllTakenFactor = statusProfile.AllTakenFactor * Math.Max(0, 1 - Math.Min(100, damageTransferPct) / 100.0),
            };
        }
        int fortitudeStacks = Math.Clamp(
            (input.HasFortitude ? input.FortitudeStacks : 0) + CoreTalentRules.ExtraFortitudeStacks(list),
            0, 20);
        int deflectionStacks = Math.Max(0, input.HeroTraits?.DeflectionStacks ?? 0) + movement.MovingDeflectionStacks;
        // 配置项「角色状态」偏斜 / 强硬：各自减伤封顶 90%（2026-12-31 用户口径，层数可填超过上限，减伤按封顶计），独立乘区与明细行一致。
        double deflectionReductionPercent = Math.Min(
            deflectionStacks * GameConstants.DeflectionDamageReductionPerStackPercent,
            GameConstants.DeflectionFortitudeReductionCapPercent);
        double fortitudeReductionPercent = fortitudeStacks > 0
            ? Math.Min(fortitudeStacks * GameConstants.FortitudeDamageReductionPerStackPercent, GameConstants.DeflectionFortitudeReductionCapPercent)
            : 0;
        // 移动时触发石肤术（2027-01-01）：吸收 70% 受到的伤害 → 承伤系数 ×0.30。
        double statusHitReductionFactor = (1 - deflectionReductionPercent / 100.0) * (1 - fortitudeReductionPercent / 100.0) * movement.StoneskinHitTakenFactor;
        if (statusHitReductionFactor < 1)
        {
            statusProfile = statusProfile with
            {
                HitTakenFactor = statusProfile.HitTakenFactor * Math.Max(0, statusHitReductionFactor),
            };
        }
        double blurAvoidPercent = effectiveStatusConfig.CharacterBlur
            ? GameConstants.BlurAvoidDamagePerPointPercent * GameConstants.BlurMaxPoints * statusSnapshot.Factor(StatusSnapshot.Blur)
            : 0;

        // 持续伤体系：五系技能持续点伤、异常点伤（含武器基础点伤转换与层数）、加剧 / 收割 / 地面蓄能速度与持续秒伤
        StatAffixResult mergedNormalDamageBonus = AffixStatCalculator.BuildMergedNormalDamageBonusRow(
            list, stats, input.SelectedSkill, input.IsNearEnemyCombat, hasCurseSource, isTangleSkill);
        // 时空流逝（时空见证者 尤加）：特性增伤 / 时空乱流持续时间（含基础 2 秒）/ 时空剧变 / 时空切割折磨与减伤 / 追忆复苏。
        // 折磨效果取当前状态快照（基础 100% → ×1；受「折磨效果」词缀放大）；特性增伤本身只在持续模式生效（DotDamageCalculator 内门控）。
        SpacetimeElapseValues spacetime = SpacetimeElapseTraitCalculator.Evaluate(
            input.HeroTraits, statusSnapshot.Factor(StatusSnapshot.Torment));
        // 注意：合并行的普通增伤百分点在 PercentTotal / ResultValue（FlatTotal 为固定值字段，恒为 0）
        DotCalculationResult dot = DotDamageCalculator.Calculate(
            list, input.SelectedSkill, selectedSkillLevel, input.Weapon,
            input.Strength, input.Intelligence, input.Dexterity, stats,
            blessings, traitEffects, luck, mergedNormalDamageBonus.PercentTotal,
            calcMode: input.CalcMode, spacetime: spacetime,
            isBlurActive: statusConfig.CharacterBlur,
            enemyDamageAilmentCount: enemyDamageAilmentCount,
            enemyAggravationCapped: true,
            supportDotContributions: supportDamage.DotContributions,
            movement: movement,
            enemyStatusCount: enemyStatusCount,
            supportAggravationPerSecond: supportDamage.AggravationPerSecond,
            supportAggravationEffectExtraFactor: supportDamage.AggravationEffectExtraFactor,
            supportAggravationContributions: supportDamage.AggravationContributions,
            layerStates: layerStates);

        MonsterMitigationResult monster = MonsterMitigationCalculator.Calculate(
            list, input.MonsterArmor, input.MonsterResistancePercent, blessings,
            statuses: statusConfig, isBombardSkill: input.SelectedSkill?.HasTag("轰炸") == true);

        // 召唤物体系：仅召唤物模式 + 白名单召唤技能时计算；基础点伤读取召唤物编年史（SummonMinionDatabase）。
        // 召唤物模式下怪物承伤使用召唤物穿透词缀（不再使用角色穿透）。
        SummonCalculationResult? summon = null;
        if (input.CalcMode == DamageCalcMode.Summon
            && input.SelectedSkill is { } summonSkill
            && SkillCalcModeRules.IsSummonOnly(summonSkill.Id))
        {
            MonsterMitigationResult summonMonster = MonsterMitigationCalculator.Calculate(
                list, input.MonsterArmor, input.MonsterResistancePercent, blessings, summonMode: true);
            double summonTakenFactor = 1.0;
            if (SummonMinionDatabase.Default.Find(summonSkill.Id) is { DamageTypes.Count: > 0 } summonDef)
            {
                int idx = BasicFlatElements.FromLabel(summonDef.DamageTypes[0]);
                if (idx >= 0) summonTakenFactor = summonMonster.DamageTakenFactors[idx];
            }
            summon = SummonDamageCalculator.Calculate(
                list, summonSkill, selectedSkillLevel,
                input.Strength, input.Intelligence, input.Dexterity,
                blessings, traitEffects, input.HasBond, input.BondStacks, summonTakenFactor, input.Dominance,
                input.RecentIntelligentConstructSkillCast, input.RecentMagusSkillCast, enemyStatusCount,
                input.Weapon, luck, input.MagusSkillMode, input.SummonCount,
                hasBoots: LegendaryAffixResolver.HasEquippedBoots(list));
        }

        SurvivalValueResult survival = SurvivalValueCalculator.Calculate(
            stats[CalcAffixStatRow.Armor].ResultValue, resistances, list, unreservedLife + shield.RoundedMaxShield,
            blessings, traitEffects.DamageReduction, block, statusProfile, layerStates, hasCurseSource);

        // 格挡生存行：由 BlockCalculator 填充，并参与 SurvivalValue 的击中承伤因子。
        var elixirSkillsForRecovery = new List<ElixirRegenSkillSnapshot>();
        if (input.ElixirSkills is { Count: > 0 })
        {
            foreach (ElixirRegenSkillSnapshot candidate in input.ElixirSkills)
            {
                Skill? elixirSkill = SkillDatabase.Default.Find(candidate.SkillId);
                if (elixirSkill is null || !elixirSkill.HasTag("回复"))
                {
                    continue;
                }

                int effectiveLevel = SkillLevelResolver.Resolve(elixirSkill, candidate.Level, allSources: levelSources).EffectiveLevel;
                elixirSkillsForRecovery.Add(candidate with { Level = effectiveLevel, Text = elixirSkill.TextAt(effectiveLevel) });
            }
        }

        RecoveryCalculationResult recovery = RecoveryCalculator.Calculate(
            list, unreservedLife, unreservedMana, shield.RoundedMaxShield,
            blessings, traitEffects, input.HeroTraits, elixirSkillsForRecovery, movement,
            skillEffectDurationNetPct: stats.TryGetValue(CalcAffixStatRow.SkillEffectDuration, out StatAffixResult? sedNetRow)
                ? sedNetRow.ResultValue : 0);

        // 负面状态免疫 / 百分比避免（计算页「免疫」分组 12 行）：仅展示，不参与生存与秒伤计算。
        // 「每有 1% 有效腐蚀抗性 → +1% 几率避免元素异常状态」使用当前有效腐蚀抗性折算。
        ImmunityResult immunity = ImmunityCalculator.Calculate(
            list, resistances.Erosion.EffectiveValue, blessings, traitEffects);

        var combinedStats = new Dictionary<CalcAffixStatRow, StatAffixResult>(stats)
        {
            [CalcAffixStatRow.Block] = BlockCalculator.BuildRow(block),
            [CalcAffixStatRow.SpellBurstChargeSpeed] = SpellBurstCalculator.BuildChargeSpeedRow(
                SpellBurstCalculator.Resolve(list, input.SpellBurstTriggersPerSecond, blessings, traitEffects)),
        };
        foreach ((CalcAffixStatRow key, StatAffixResult value) in ImmunityCalculator.BuildRows(immunity))
        {
            combinedStats[key] = value;
        }
        // 「其他」魔灵之源效果 / 贯注速度：词缀合计 + 当前所选技能有效辅助（技能页辅助 ∪ 词缀授予辅助）的对应效果。
        foreach ((CalcAffixStatRow key, StatAffixResult value) in SpiritSourceChannelCalculator.Calculate(
                     list, effectiveSupports, blessings, traitEffects))
        {
            combinedStats[key] = value;
        }
        // 「其他」恶兆累计效率 / 恶化几率：对应词缀合计（不参与生存与秒伤）。
        foreach ((CalcAffixStatRow key, StatAffixResult value) in OmenDeteriorationCalculator.Calculate(
                     list, blessings, traitEffects, input.CalcMode == DamageCalcMode.Hit))
        {
            combinedStats[key] = value;
        }
        // 其他 / 生存 / 召唤物补充行（击退距离、破击蓄能、斩击几率、诅咒效果、灵药充能、魔力优先抵扣、统御值、强化技能、魔灵终极技能）。
        string? selectedSkillText = input.SelectedSkill?.TextAt(selectedSkillLevel);
        bool isCoreSpellHit = input.CalcMode == DamageCalcMode.Hit
            && input.SelectedSkill is { } coreSpellCandidate
            && coreSpellCandidate.HasTag("法术")
            && !input.SelectedSkillIsPassive
            && input.SelectedSkillRowIndex == 0;
        bool isBombardSkill = input.SelectedSkill?.HasTag("轰炸") == true;
        foreach ((CalcAffixStatRow key, StatAffixResult value) in AdditionalStatCalculator.Calculate(
                     list, blessings, traitEffects, blurAvoidPercent, selectedSkillText, isCoreSpellHit, isBombardSkill, input.SelectedSkill))
        {
            combinedStats[key] = value;
        }
        foreach ((CalcAffixStatRow key, StatAffixResult value) in recovery.ToRowMap())
        {
            combinedStats[key] = value;
        }
        foreach ((CalcAffixStatRow key, StatAffixResult value) in dot.Rows)
        {
            combinedStats[key] = value;
        }
        if (summon is not null)
        {
            foreach ((CalcAffixStatRow key, StatAffixResult value) in summon.Rows)
            {
                combinedStats[key] = value;
            }
            // 召唤物模式下核心技能范围使用召唤物技能范围词缀，不再使用角色技能范围。
            if (summon.Rows.TryGetValue(CalcAffixStatRow.SummonSkillRange, out StatAffixResult? summonRangeRow))
            {
                combinedStats[CalcAffixStatRow.SkillRange] = summonRangeRow with
                {
                    Row = CalcAffixStatRow.SkillRange,
                    Name = "技能范围",
                    FormulaHint = "召唤物模式：技能范围使用「+N% 召唤物技能范围」词缀合计，不再使用角色技能范围词缀。" + summonRangeRow.FormulaHint,
                };
            }
        }
        BurstSkillCalculationResult? burst = null;
        if (input.SpecialSkill is { } specialSkill)
        {
            burst = BurstSkillCalculator.Calculate(
                list, specialSkill, input.HeroTraits, input.Level, input.SelectedSkill,
                input.Weapon, input.OffhandWeapon, stats, luck, blessings);
            var merged = new Dictionary<CalcAffixStatRow, StatAffixResult>(combinedStats);
            foreach ((CalcAffixStatRow row, StatAffixResult value) in burst.Rows)
            {
                merged[row] = value;
            }

            combinedStats = merged;
        }

        // 投射物数量直接取「其他 · 投射物数量」行结算后的实际数量（技能基础 + 技能自身加成 + 辅助技能投射物数量 + 通用词缀增量，已按上限 / 固定值封顶）
        StatAffixResult projectileRow = stats[CalcAffixStatRow.ProjectileCount];
        double actualProjectiles = Math.Max(1, projectileRow.ActualValue ?? projectileRow.ResultValue);
        SkillShotProfile shot = SkillShotProfileResolver.Resolve(
            input.SelectedSkill, selectedSkillLevel, input.SkillHitMode, actualProjectiles, resolvedSupportLevels);

        DpsResult dps = DpsCalculator.Calculate(
            list, input.SelectedSkill, selectedSkillLevel, input.Weapon, basicFlat, stats, monster, blessings, shot,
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
            phantoms,
            input.IsNearEnemyCombat,
            hasCurseSource,
            supportDamage,
            CurseDamageResolver.ResolveCurseTaken(list, hasCurseSource),
            ResolveGaleExtraFactor(list, blessings, traitEffects, input.SelectedSkill,
                stats.TryGetValue(CalcAffixStatRow.SkillRange, out StatAffixResult? galeRangeRow) ? galeRangeRow.PercentTotal : 0,
                out List<StatAffixContribution> galeContribs),
            galeContribs, isTangleSkill, tangle.AttachLimitPerEnemy, tangleHarmony,
            input.SpellBurstTriggersPerSecond, statusProfile,
            dot.AggravationExtraDamagePercent, statusConfig.MonsterIgnited,
            combinedStats.TryGetValue(CalcAffixStatRow.CoreSpellExtraCastChance, out StatAffixResult? coreExtraCastRow)
                ? coreExtraCastRow.ResultValue : 0,
            enemyStatusCount,
            clock ? input.HeroTraits : null, input.FrostBolt,
            resolvedSupportLevels.Any(s => s.Support.Id == HomingFrostBolt.Barb), input.ExcitementStacks, movement,
            layerStates);
        // 连续攻击是通用底层概念：平均额外攻击次数 × 连续攻击计数伤害倍率 × 连续攻击攻速 / 自带辅助等统一折进 DPS。
        // 哨卫技能无法激活连续攻击：不乘连续攻击倍率、不展示连续攻击行。
        bool isSentrySkill = input.SelectedSkill?.HasTag("哨卫") == true;
        dps = dps with { TotalDps = dps.TotalDps * (isSentrySkill ? 1.0 : multistrike.DamageMultiplier) };

        // 恶化秒伤（仅直击模式）：实际腐蚀秒伤 × 0.6 × 恶化概率 × 恶化伤害，并计入核心秒伤。
        double deteriorationDps = 0;
        if (input.CalcMode == DamageCalcMode.Hit
            && combinedStats.TryGetValue(CalcAffixStatRow.DeteriorationChance, out StatAffixResult? detChanceRow)
            && detChanceRow.ResultValue > 0)
        {
            double erosionDps = dps.Elements.FirstOrDefault(e => e.Index == BasicFlatElements.Erosion)?.Dps ?? 0;
            double detChance = Math.Clamp(detChanceRow.ResultValue / 100.0, 0, 1);
            double detFactor = 1.0;
            if (combinedStats.TryGetValue(CalcAffixStatRow.DeteriorationDamage, out StatAffixResult? detDamageRow))
            {
                detFactor = Math.Max(0, (100 + detDamageRow.FlatTotal) / 100.0) * detDamageRow.ExtraFactor;
            }
            deteriorationDps = erosionDps * 0.6 * detChance * detFactor;
            combinedStats[CalcAffixStatRow.DeteriorationDps] = new StatAffixResult(
                CalcAffixStatRow.DeteriorationDps, "恶化秒伤", DpsCalculator.FormatDps(deteriorationDps), deteriorationDps, 0, 0, 1,
                "实际腐蚀秒伤", DpsCalculator.FormatDps(erosionDps), "当前直击模式下的腐蚀元素秒伤",
                "恶化概率", $"{Math.Round(detChance * 100, 2)}%", $"{Math.Round(detChance * 100, 2)}%",
                "恶化伤害", "恶化只受恶化伤害词缀影响", $"×{detFactor:0.###}",
                "恶化秒伤", "恶化秒伤 = 实际腐蚀秒伤 × 0.6 × 恶化概率 × 恶化伤害，已计入核心秒伤",
                "公式：恶化秒伤 = 实际腐蚀秒伤 × 0.6 × 恶化概率（上限 100%）× 恶化伤害乘区；仅直击模式且恶化概率 > 0 时生效。",
                "当前没有恶化概率或未处于直击模式。", Array.Empty<StatAffixContribution>());
            dps = dps with { TotalDps = dps.TotalDps + deteriorationDps };
        }
        else
        {
            combinedStats[CalcAffixStatRow.DeteriorationDps] = new StatAffixResult(
                CalcAffixStatRow.DeteriorationDps, "恶化秒伤", "--", 0, 0, 0, 1,
                "实际腐蚀秒伤", "--", "仅直击模式且恶化概率 > 0 时计算",
                "恶化概率", "0%", "0%",
                "恶化伤害", "--", "×1",
                "恶化秒伤", "仅直击模式且恶化概率 > 0 时计算",
                "公式：恶化秒伤 = 实际腐蚀秒伤 × 0.6 × 恶化概率 × 恶化伤害；仅直击模式且恶化概率 > 0 时生效。",
                "当前没有恶化概率或未处于直击模式。", Array.Empty<StatAffixContribution>());
        }

        SeethingSpiritCalculationResult? seething = null;
        RangerOfGloryCalculationResult? ranger = null;
        LethalFlashCalculationResult? lethalFlash = null;
        ZealotOfWarCalculationResult? zealot = null;
        WindStalkerCalculationResult? windStalker = null;
        if (input.HeroTraits?.IsSeethingSilhouette == true)
        {
            seething = SeethingSpiritCalculator.Calculate(
                input.HeroTraits, dps, stats, input.SelectedSkill, selectedSkillLevel,
                input.SkillHitMode, actualProjectiles, resolvedSupportLevels,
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

        if (multistrike.IsEligible && !isSentrySkill)
        {
            var mergedMultistrike = new Dictionary<CalcAffixStatRow, StatAffixResult>(combinedStats)
            {
                [CalcAffixStatRow.Multistrike] = MultistrikeCalculator.BuildRow(multistrike),
            };
            combinedStats = mergedMultistrike;
        }

        if (input.CalcMode == DamageCalcMode.Buff)
        {
            BuffCalculationResult buff = BuffCalculationCalculator.Calculate(
                list, input.SelectedSkill, selectedSkillLevel,
                effectiveSupports.Select(s => (s.Support, s.Level)).ToList(),
                combinedStats, life.MaxLife, mana.MaxMana);
            foreach ((CalcAffixStatRow key, StatAffixResult value) in buff.ToRows())
            {
                combinedStats[key] = value;
            }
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
            block,
            statusSnapshot,
            dot,
            input.CalcMode,
            summon,
            manaSeal);
    }

    private static readonly System.Text.RegularExpressions.Regex GaleRatioRegex = new(
        @"(?<!于)对投射物速度加成的\s*(?<n>\d+(?:\.\d+)?)\s*%",
        System.Text.RegularExpressions.RegexOptions.Compiled | System.Text.RegularExpressions.RegexOptions.CultureInvariant,
        System.TimeSpan.FromSeconds(1));

    /// <summary>
    /// 核心天赋「狂风」：角色本身投射物速度加成的 N%（词缀 60%）转为对投射物伤害的额外加成。
    /// 仅投射物技能生效；只取角色本身普通投射物速度（含光环提供的速度，排除额外投射物速度与辅助技能带来的速度）
    /// × N% 作为独立额外乘区（1 + 额外% ÷ 100）乘入投射物伤害。
    /// </summary>
    private static double ResolveGaleExtraFactor(
        BuildAffixList list,
        BlessingSnapshot? blessings,
        HeroTraitEffects traitEffects,
        Skill? selectedSkill,
        double skillRangeNormalPct,
        out List<StatAffixContribution> contributions)
    {
        contributions = new List<StatAffixContribution>();
        if (selectedSkill is null || !selectedSkill.HasTag("投射物"))
        {
            return 1.0;
        }

        double ratio = 0;
        BuildAffixLine? sourceLine = null;
        BuildAffixGroup? sourceGroup = null;
        foreach (BuildAffixGroup group in list.Groups)
        {
            if (BuildAffixListBuilder.IsHeroTraitGroup(group)) continue;
            foreach (BuildAffixLine line in group.Lines)
            {
                if (line.IsEmpty || !line.EffectiveCalculationText.Contains("投射物速度加成的", StringComparison.Ordinal)) continue;
                foreach (System.Text.RegularExpressions.Match m in GaleRatioRegex.Matches(line.EffectiveCalculationText))
                {
                    if (double.TryParse(m.Groups["n"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double r) && r > 0)
                    {
                        ratio += r;
                        sourceLine = line;
                        sourceGroup = group;
                    }
                }
            }
        }

        if (ratio <= 0 || sourceLine is null || sourceGroup is null)
        {
            return 1.0;
        }

        double baseSpeedPercent = AffixStatCalculator.CalculateGaleProjectileSpeedPercent(list, blessings, traitEffects, skillRangeNormalPct);
        double extraPercent = baseSpeedPercent * ratio / 100.0;
        if (Math.Abs(extraPercent) < 1e-9) return 1.0;
        double factor = Math.Max(0, 1 + extraPercent / 100.0);
        contributions.Add(new StatAffixContribution(
            sourceGroup.SourceTab, sourceGroup.ItemTitle, sourceGroup.SourceBadge, sourceLine.SlotLabel, sourceLine.TierBadge,
            sourceLine.Name, sourceLine.Text, StatAffixContributionKind.Extra,
            Math.Round(extraPercent, 4, MidpointRounding.AwayFromZero), 1, CustomLabel: $"狂风（角色速度×{ratio:0.#}%）"));
        return factor;
    }
}
