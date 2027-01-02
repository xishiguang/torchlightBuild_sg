using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Memories;
using TorchlightBuild.Core.Skills;
using TorchlightBuild.Core.Summons;
using TorchlightBuild.Core.Talents;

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
    LayerStateSnapshot? LayerStates = null,
    ComboSkillMode ComboSkillMode = ComboSkillMode.Average,
    BreakSkillMode BreakSkillMode = BreakSkillMode.Normal,
    SpellSkillMode SpellSkillMode = SpellSkillMode.Normal,
    bool IsLifeNotFull = false,
    bool IsManaNotFull = false,
    bool IsShieldNotFull = false,
    bool IsSpellBurstCharging = false,
    bool RecentExcitationSkillCast = false,
    bool IsLifeOrShieldAtLeastHalf = false,
    bool RecentCoreSkillCast = false,
    int NearbyEnemyCount = 1,
    int WarcryEnemyCount = 5,
    int ActiveCurseSkillCount = 0,
    IReadOnlyDictionary<string, int>? SupportTiers = null,
    IReadOnlyDictionary<string, IReadOnlyList<double>>? SupportRolls = null,
    // 枪1 特殊弹药辅助槽快照（顺序装填并按期望覆盖率加入有效辅助计算）。
    IReadOnlyList<RangerSpecialAmmoSupportSnapshot?>? RangerAmmoSupports = null,
    // LostLifePercent：已损失生命百分比（0~100，默认 50），按未封印生命的该比例折算生命返还。
    double LostLifePercent = GameConstants.DefaultLostLifePercent);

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
    ManaSealResult? ManaSeal = null,
    BasicFlatDamageResult? BasicFlatAttack = null,
    BasicFlatDamageResult? BasicFlatSpell = null,
    // SkillWeaponRequirement：所选技能的武器要求判定结果（不符合时技能仍可触发，但伤害归零）。
    SkillWeaponRequirementResult? SkillWeaponRequirement = null,
    // 熔火贯注专属火焰持续秒伤（已并入持续伤害秒伤与主秒伤，见 FocusChannelCalculator.CalculateFlameFocusDotDps）。
    double FlameFocusDotDps = 0);

/// <summary>组合各专项计算器的一次性纯函数入口（供「计算」页后台任务调用）。</summary>
public static class CalculatorComputation
{
    public static CalculatorComputationResult Compute(CalculatorComputationInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        // 技能武器要求（用户口径 2027-01-02）：按 Skill.WeaponRestriction 匹配主 / 副手武器类型；
        // 双持需要两把武器都符合。不符合时技能仍可触发（不从可选列表移除），但没有可用的伤害触发机制，伤害归零。
        SkillWeaponRequirementResult weaponRequirement = WeaponRestrictionRules.Evaluate(
            input.SelectedSkill?.WeaponRestriction, input.Weapon, input.OffhandWeapon,
            isSpellSkill: input.SelectedSkill?.IsSpellSkill ?? false);
        // 位移技能本就不计算 DPS（保留「位移技能不计算每秒伤害」口径），武器要求归零仅作用于输出技能。
        bool skillUnusableByWeapon = !weaponRequirement.IsUsable
            && !(input.SelectedSkill is not null && SkillCalcModeRules.IsMovementSkill(input.SelectedSkill));

        bool clock = HomingFrostBolt.HasClock(input.HeroTraits, input.SelectedSkill?.Id,
            input.SelectedSkillRowIndex, input.SelectedSkillIsPassive);
        BuildAffixList list = input.AffixList.HasClockwork == clock
            ? input.AffixList : input.AffixList with { HasClockwork = clock };
        StatusConfig statusConfig = input.Statuses ?? StatusConfig.None;
        // 追忆复苏词条（最多生效一条，英雄限定已由 HeroTraitSnapshot 校验）：
        // 把可折算为静态数值的复苏词条作为虚拟词缀注入本轮词缀列表，使属性 / 伤害 / 持续 / 祝福 / 召唤物等
        // 既有解析器统一结算并保留「追忆复苏 · 词条名」来源明细；爆裂与恶化等专有乘区另行带入。
        MemoryRevivalEffects revivalEffects = MemoryRevivalCalculator.Evaluate(
            MemoryRevivalDatabase.Default.Find(input.HeroTraits?.SelectedRevivalAffixId ?? string.Empty),
            new MemoryRevivalContext(
                Intelligence: input.Intelligence,
                NearbyEnemyCount: input.NearbyEnemyCount,
                IsMonsterFrostbitten: input.IsMonsterFrostbitten,
                IsMonsterTrauma: statusConfig.MonsterTrauma,
                IsLifeOrShieldAtLeastHalf: input.IsLifeOrShieldAtLeastHalf,
                RecentCoreSkillCast: input.RecentCoreSkillCast,
                IsSentryOrChannelSkill: input.SelectedSkill?.HasTag("哨卫") == true
                    || input.SelectedSkill?.HasTag("引导") == true));
        list = MemoryRevivalCalculator.Inject(list, revivalEffects);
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

        // 技能自带词缀（2027-01-01）：解析所选主动技能描述中的无条件自指修饰行（「该技能额外 +N% 攻击速度」「该技能 +N% 伤害」
        // 「该技能额外 +N% 凋零伤害」「该技能 +N% 凋零几率」「该技能附加 X-Y 基础凋零伤害」等），
        // 分别代入属性行（AffixStatCalculator）、直击伤害（DpsCalculator）与持续伤害（DotDamageCalculator）。
        // 第三批（2027-01-01）：新增同名词缀「该技能 +N 穿透次数 / 弹射次数」「该技能发射的投射物永久穿透」「该技能引导时， -N% 移动速度」，
        // 以及「每 +1 额外引导层数上限，该技能额外 N% 伤害」（按词缀列表「引导层数上限」合计折算额外伤害）。
        // 第四批（2027-01-01）：新增地面蓄能同名族「每消耗 1 地面蓄能，该次技能额外 +N% 伤害」及其「地面内的敌人额外 +N% 受到的该技能伤害」变体
        // （每层数值可由英雄特性「与深海共舞」基础特性 Lv.5 人造月亮覆盖为 32%），按计算页「地面蓄能层数」行满层折算；
        // 暗影之沼变体「额外 +N% 持续伤害（不对异常伤害生效）」同样按满层折算，仅作用于技能自身持续池。
        // 额外引导层数上限取「引导层数上限」行的额外增量（词缀 + 英雄特性，不含技能基础层数）。
        double extraGuideStacks = AdditionalStatCalculator.CalculateGuideLayerUpperBonus(list, blessings, traitEffects);
        double groundChargeStacks = AdditionalStatCalculator.CalculateGroundChargeStacks(
            list, input.SelectedSkill?.TextAt(selectedSkillLevel), blessings, traitEffects);
        // 角色状态快照（原位于本方法后段）提前解析：选中技能自带条件行（第七批：专注射击「拥有战意」、
        // 「每 10 点战意值…受到战意效果影响」等）解析时需要战意勾选与「战意效果」倍率。
        bool hotHands = CoreTalentRules.HasCoreTalent(list, "炙手可热");
        StatusConfig effectiveStatusConfig = statusConfig;
        if (hotHands) effectiveStatusConfig = effectiveStatusConfig with { CharacterSpellAggression = true };
        StatusSnapshot statusSnapshot = StatusEffectResolver.Resolve(
            list, effectiveStatusConfig, blessings, traitEffects, hotHands ? 100.0 : 0.0);
        // 第七批（2027-01-01）：技能自带条件行按计算页配置项 / 已启用诅咒技能数 / 统御值 / 召唤物数量折算。
        bool hasFightingWill = statusConfig.CharacterFightingWill;
        double fightingWillEffectFactor = statusSnapshot.Factor(StatusSnapshot.FightingWill);
        int activeCurseSkillCount = input.ActiveCurseSkillCount > 0
            ? input.ActiveCurseSkillCount
            : (input.HasActiveCurseSkill ? 1 : 0);
        SkillInnateAffixResult skillInnate = SkillInnateAffixResolver.Resolve(
            input.SelectedSkill, selectedSkillLevel, extraGuideStacks,
            groundChargePerStackOverridePercent: traitEffects.GroundChargePerStackPercent ?? 0,
            groundChargeStacks: groundChargeStacks,
            warcryEnemyCount: input.WarcryEnemyCount,
            hasFightingWill: hasFightingWill,
            fightingWillEffectFactor: fightingWillEffectFactor,
            activeCurseSkillCount: activeCurseSkillCount,
            dominance: input.Dominance,
            summonCount: input.SummonCount);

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
        // 冰焰·冰火融合专属追忆复苏「三窍的心相」（500202500）：核心技能被 40 级高阶元素冲击辅助（不占辅助槽）。
        IReadOnlyList<EffectiveSupport> effectiveSupports;
        if (input.HeroTraits is { IsIceFireFusion: true } fusionTraits
            && string.Equals(fusionTraits.SelectedRevivalAffixId, GemmaTraitCalculator.ThreeMindsRevivalId, StringComparison.Ordinal)
            && !input.SelectedSkillIsPassive && input.SelectedSkillRowIndex == 0
            && SkillDatabase.Default.Find("Elemental_Impact") is { } elementalImpact)
        {
            List<GrantedSupportGrant> grants = GrantedSupportAffixResolver.Resolve(list).ToList();
            grants.Add(new GrantedSupportGrant(elementalImpact, 40, GrantedSupportTargetKind.CoreActive, null,
                Array.Empty<int>(), 1.0, false, "追忆复苏 · 三窍的心相"));
            effectiveSupports = EffectiveSupportResolver.ResolveForSkill(
                resolvedSupports, input.SelectedSkill, input.SelectedSkillRowIndex, input.SelectedSkillIsPassive, grants,
                input.SupportTiers, input.SupportRolls);
        }
        else
        {
            effectiveSupports = EffectiveSupportResolver.ResolveForSkill(
                list, resolvedSupports, input.SelectedSkill, input.SelectedSkillRowIndex, input.SelectedSkillIsPassive,
                input.SupportTiers, input.SupportRolls);
        }
        IReadOnlyList<(Skill Support, int Level)> resolvedSupportLevels = EffectiveSupportResolver.ToSupportLevels(effectiveSupports);

        // 枪1 特殊弹药辅助槽（2027-01-02）：按弹匣 / 装填 / 魔术射击 / 顺序装填期望模型折算各槽覆盖率，
        // 作为有效辅助纳入全链路计算（期望值）。先以基础属性行估算攻速以定装填间隔，再与英雄特性明细共用同一模型。
        RangerSpecialAmmoModel? rangerAmmoModel = null;
        if (input.HeroTraits?.IsRangerOfGlory == true
            && RangerOfGloryTraitCalculator.IsProjectileSkill(input.SelectedSkill)
            && input.RangerAmmoSupports is { Count: > 0 } ammoSupports
            && ammoSupports.Any(s => s is not null))
        {
            IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> preStats = AffixStatCalculator.Calculate(
                list, input.Strength, input.Intelligence, input.Dexterity, input.SelectedSkill, selectedSkillLevel,
                blessings, input.Weapon, traitEffects, skillInnate: skillInnate);
            bool preIsAttackSkill = OutputRowVisibility.IsAttackSkill(input.SelectedSkill!);
            StatAffixResult speedRow = preStats[preIsAttackSkill ? CalcAffixStatRow.AttackSpeed : CalcAffixStatRow.CastsPerSecond];
            double preSpeed = Math.Max(0, speedRow.ResultValue);
            double preSpeedBase = double.TryParse(speedRow.BaseValueText, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsedBase)
                ? parsedBase : 0;
            double preSpeedBonusFraction = preSpeedBase > 1e-9 ? preSpeed / preSpeedBase - 1.0 : 0;
            rangerAmmoModel = RangerSpecialAmmoModel.Evaluate(
                input.HeroTraits, ammoSupports, input.SelectedSkill, preSpeed, preSpeedBonusFraction);
            IReadOnlyList<EffectiveSupport> ammoEffective = rangerAmmoModel.ToEffectiveSupports();
            if (ammoEffective.Count > 0)
            {
                effectiveSupports = effectiveSupports.Concat(ammoEffective).ToList();
                resolvedSupportLevels = EffectiveSupportResolver.ToSupportLevels(effectiveSupports);
            }
        }

        // 技能模式（2027-01-01 需求；2027-01-01 连携说明重算）：连携（平均 / 终结）、破击（普通 / 破击）、法术（普通 / 纠缠 / 迸发）。
        // 连携 / 破击决定基础点伤的等效倍率与技能普通增伤；法术模式决定是否视为纠缠 / 迸发。
        // 连携终结段读取「连携」菜单两行：「连携点」（基础 2 + Σ「+N 点连携起手技获得的连携点」）与「连携终结技增幅」
        // （词缀 / 辅助「调息」外部增幅；技能自带「该技能 +N% 连携终结技增幅」由 ComboSkillResolver 从技能文本解析）。
        Skill? modeSkill = input.SelectedSkill;
        bool isComboSkill = SkillModeRules.IsComboSkill(modeSkill);
        bool isBreakSkill = SkillModeRules.IsBreakSkill(modeSkill);
        bool isSpellSkill = SkillModeRules.IsSpellSkill(modeSkill);
        double comboPointTotal = AdditionalStatCalculator.CalculateComboPointTotal(list, effectiveSupports);
        double comboFinisherAmpExternal = isComboSkill
            ? AdditionalStatCalculator.CalculateComboFinisherAmpTotal(
                list, blessings, traitEffects, selectedSkillText: null, selectedSkill: null, effectiveSupports)
            : 0;
        ComboSkillProfile comboProfile = isComboSkill
            ? ComboSkillResolver.Resolve(modeSkill, selectedSkillLevel, input.ComboSkillMode,
                comboFinisherAmpExternal, comboPointTotal)
            : ComboSkillProfile.Neutral;
        BreakSkillProfile breakProfile = isBreakSkill
            ? BreakSkillResolver.Resolve(modeSkill, selectedSkillLevel, input.BreakSkillMode)
            : BreakSkillProfile.Neutral;
        // 连携倍率解析结果是「等效绝对倍率」（相对武器攻击伤害，如 550%），需换算为相对面板倍率（如 502%）的因子再乘入，
        // 否则会与面板倍率重复相乘；破击模式 MultiplierFactor 本身已是相对面板的因子。
        double comboAbsoluteFactor = isComboSkill
            ? Math.Max(0.0, input.ComboSkillMode == ComboSkillMode.Finisher ? comboProfile.FinisherFactor : comboProfile.AverageFactor)
            : 1.0;
        double comboPanelFactor = isComboSkill && modeSkill is not null
            ? BasicFlatDamageCalculator.ParseMultiplier(modeSkill, selectedSkillLevel)
            : 1.0;
        double comboMultiplierFactor = !isComboSkill
            ? 1.0
            : comboPanelFactor > 1e-9 ? comboAbsoluteFactor / comboPanelFactor : comboAbsoluteFactor;
        double skillModeMultiplier = comboMultiplierFactor * Math.Max(0.0, breakProfile.MultiplierFactor);
        // 最终之人基础特性：非核心技能（主动第 1 行以外的技能 / 被动）无法纠缠化或激活法术迸发。
        bool isCoreActiveSkill = !input.SelectedSkillIsPassive && input.SelectedSkillRowIndex == 0;
        bool ultimateOneNonCoreBlock = input.HeroTraits is { IsTheUltimateOne: true } && !isCoreActiveSkill;
        // 法术迸发解析提前：技能模式「迸发」可选性依赖法术迸发层数上限不为 0。
        SpellBurstCalculator.SpellBurstResult spellBurst = SpellBurstCalculator.Resolve(list, input.SpellBurstTriggersPerSecond, blessings, traitEffects);
        // 法术技能模式门槛（2027-01-02 用户口径）：纠缠需已装备「法术纠缠」辅助技能或英雄特性为最终之人；
        // 迸发需玩家法术迸发层数上限不为 0；不满足时即使传入该模式也回落为「普通」。
        (bool tangleModeAllowed, bool burstModeAllowed) = SkillModeRules.AllowedSpellModes(
            input.SelectedSkill, TangleResolver.HasSpellTangleSupport(resolvedSupportLevels),
            input.HeroTraits is { IsTheUltimateOne: true }, isCoreActiveSkill, spellBurst.CapStacks);
        SpellSkillMode effectiveSpellMode = input.SpellSkillMode switch
        {
            SpellSkillMode.Tangle when tangleModeAllowed => SpellSkillMode.Tangle,
            SpellSkillMode.Burst when burstModeAllowed => SpellSkillMode.Burst,
            _ => SpellSkillMode.Normal,
        };
        string spellModeNote = effectiveSpellMode switch
        {
            SpellSkillMode.Tangle => "法术·纠缠模式：视为纠缠法术，计入纠缠词条与附身数量增伤",
            SpellSkillMode.Burst => "法术·迸发模式：速度改用配置项每秒迸发触发次数，额外乘区乘入法术迸发层数 × 迸发专有增伤，施法速度不再计入",
            _ => string.Empty,
        };
        string skillModeNote = string.Join("；", new[] { comboProfile.Note, breakProfile.Note, spellModeNote }
            .Where(n => !string.IsNullOrWhiteSpace(n)));


        MultistrikeResult multistrike = MultistrikeCalculator.Calculate(
            list, input.SelectedSkill, selectedSkillLevel, effectiveSupports, input.HeroTraits, layerStates,
            skillInnate,
            AdditionalStatCalculator.CalculateSlashChanceTotal(
                list, input.SelectedSkill?.TextAt(selectedSkillLevel)));

        // 影袭 · 幻影：初始幻影数量 0；从词缀列表、已挂载辅助技能与所选技能自身文本解析幻影数量 / 额外幻影伤害，
        // 并按同目标第 1 个 100%、其余每个 -70%（×0.30）折算单目标总倍率（概率来源按期望值计）。
        PhantomSnapshot phantoms = PhantomResolver.Resolve(input.SelectedSkill, selectedSkillLevel, list, resolvedSupportLevels);

        // 当前主技能辅助增伤/投射物数量、诅咒来源判定（只作用于当前主技能或全局条件判定，不把辅助文本塞进全局词缀列表）
        bool hasCurseSource = CurseDamageResolver.ResolveHasCurseSource(list, input.HasActiveCurseSkill)
            || CoreTalentRules.HasCoreTalent(list, "在劫难逃");
        // 诅咒承伤（按伤害类型分乘区）：直击伤害（DpsCalculator）与持续秒伤（DotDamageCalculator）共用同一解析结果。
        CurseDamageTakenResult curseTaken = CurseDamageResolver.ResolveCurseTaken(list, hasCurseSource);
        TangleSnapshot tangle = TangleResolver.Resolve(list, traitEffects);
        // 纠缠同调：拥有该状态时按（纠缠数量上限 − 敌人最大可附身数量）× 40% 提供额外伤害
        StatAffixContribution? tangleHarmony = TangleResolver.ResolveHarmonyContribution(list, tangle);
        // 纠缠技能判定（2027-01-01 技能模式改版）：仅「法术技能 + 技能模式 = 纠缠」时视为纠缠技能
        // （适配纠缠伤害加深、纠缠同调与附身数量乘算）；时钟机制保留；旧「被法术纠缠辅助即视为纠缠」逻辑已删除。
        bool isTangleSkill = !ultimateOneNonCoreBlock && (clock || (isSpellSkill && effectiveSpellMode == SpellSkillMode.Tangle));
        int supportEnemyStatusCount =
            (input.IsMonsterFrostbitten ? 1 : 0) + (input.IsMonsterParalyzed ? 1 : 0)
            + (statusConfig.MonsterFrozen ? 1 : 0) + (statusConfig.MonsterIgnited ? 1 : 0)
            + (statusConfig.MonsterTrauma ? 1 : 0) + (statusConfig.MonsterWithered ? 1 : 0);
        var supportCtx = new SupportEffectContext(
            MaxMana: ManaCalculator.Calculate(input.Level, list, input.Intelligence).MaxMana,
            FocusBlessingStacks: blessings is { IsFocusEnabled: true } ? blessings.FocusStacks : 0,
            AgilityBlessingStacks: blessings is { IsAgilityEnabled: true } ? blessings.AgilityStacks : 0,
            HasFightingWill: hasFightingWill,
            FightingWillEffectFactor: fightingWillEffectFactor,
            IsStationary: input.IsStationary,
            IsMoving: input.IsMoving,
            IsLifeNotFull: input.IsLifeNotFull,
            IsManaNotFull: input.IsManaNotFull,
            HasSwift: statusSnapshot.Get(StatusSnapshot.Swift).IsActive,
            HasAggression: statusSnapshot.Get(StatusSnapshot.AttackAggression).IsActive
                || statusSnapshot.Get(StatusSnapshot.SpellAggression).IsActive,
            IsBlurActive: statusConfig.CharacterBlur,
            HasCurseSource: hasCurseSource,
            HasNearbyEnemy: input.IsNearEnemyCombat,
            NearbyEnemyCount: Math.Max(1, input.NearbyEnemyCount),
            ActiveTangleCount: tangle.ActiveCount,
            SpellBurstStacks: (int)spellBurst.CapStacks,
            ExcitementStackCount: input.ExcitementStacks,
            SummonCount: input.SummonCount,
            Dominance: input.Dominance,
            WeaponBaseDamage: EstimateWeaponBaseMean(input.Weapon),
            IsTwoHanded: input.Weapon is null && input.OffhandWeapon is null,
            IsDualWielding: input.Weapon is not null && input.OffhandWeapon is not null,
            HasShield: input.Weapon is null,
            EnemyParalysisStacks: input.MonsterParalysisStacks,
            IsMonsterParalyzed: input.IsMonsterParalyzed,
            IsMonsterFrozen: statusConfig.MonsterFrozen,
            EnemyStatusCount: supportEnemyStatusCount,
            SpellSkillMode: effectiveSpellMode,
            ComboSkillMode: input.ComboSkillMode,
            IsChannelSkill: input.SelectedSkill?.HasTag("引导") == true,
            GuideLayerCount: (int)Math.Round(AdditionalStatCalculator.CalculateGuideLayerUpperTotal(
                list, input.SelectedSkill?.TextAt(selectedSkillLevel), blessings, traitEffects)));
        // 崇高辅助（165 个）的条件行与属性行换算需要当前基础属性上下文（技能范围、投射物 / 分裂 / 射线 / 斩击几率等）。
        SupportEffectContext nobleSupportCtx = EnrichNobleSupportContext(
            supportCtx, list, input.SelectedSkill, input.SelectedSkill?.TextAt(selectedSkillLevel),
            input.Weapon, groundChargeStacks, comboPointTotal, input.ActiveCurseSkillCount,
            input.Blessings, traitEffects, effectiveSupports);
        SupportDamageResult supportDamage = SupportDamageResolver.Resolve(
            effectiveSupports, input.SelectedSkill, hasCurseSource, input.IsNearEnemyCombat, tangle.ActiveCount, isTangleSkill, nobleSupportCtx);
        // 普通辅助技能（155 个）的派生行贡献按归属拆分：非专项行由 AffixStatCalculator 合成，专项行由
        // AdditionalStatCalculator / DotDamageCalculator 结算，附加点伤与转化由 BasicFlatDamageCalculator 结算。
        var supportNonSpecialRows = new Dictionary<CalcAffixStatRow, IReadOnlyList<StatAffixContribution>>();
        var supportSpecialRows = new Dictionary<CalcAffixStatRow, IReadOnlyList<StatAffixContribution>>();
        if (supportDamage.RowContributions is { Count: > 0 })
        {
            // 增益模式由 BuffCalculationCalculator 统一读取辅助充能点数 / 持续时间 / 冷却回复 / 回复效果，
            // 此处剔除对应行贡献避免重复计入；其余模式仍由属性行展示辅助的对应修正。
            HashSet<CalcAffixStatRow>? buffHandled = input.CalcMode == DamageCalcMode.Buff
                ? new HashSet<CalcAffixStatRow>
                {
                    CalcAffixStatRow.ChargePointCap, CalcAffixStatRow.CooldownRecoverySpeed,
                    CalcAffixStatRow.SkillEffectDuration, CalcAffixStatRow.ElixirSkillEffect,
                }
                : null;
            foreach ((CalcAffixStatRow row, IReadOnlyList<StatAffixContribution> contribs) in supportDamage.RowContributions)
            {
                if (buffHandled is not null && buffHandled.Contains(row)) continue;
                if (AffixStatCalculator.IsSpecialStatRow(row)) supportSpecialRows[row] = contribs;
                else supportNonSpecialRows[row] = contribs;
            }
        }

        // 伤害幸运 / 特别幸运：配置项 + 特性 + 词缀列表 + 当前所选主动技能及其挂载辅助技能文本
        var luckTexts = new List<string>();
        if (input.SelectedSkill is { } selectedSkill)
        {
            luckTexts.Add(selectedSkill.TextAt(selectedSkillLevel));
        }

        foreach (EffectiveSupport supportEntry in effectiveSupports)
        {
            luckTexts.Add(supportEntry.Support.EffectTextAt(Math.Max(1, supportEntry.Level), supportEntry.Tier, supportEntry.RollRatios));
        }

        DamageLuckState luck = DamageLuckResolver.Resolve(
            list, traitEffects, input.IsDamageLuckyEnabled, input.IsDamageSuperLuckyEnabled, luckTexts);
        double extraResistanceCap = input.HeroTraits is { IsZealotOfWar: true, IsStationary: false }
            && string.Equals(input.HeroTraits.SelectedRevivalAffixId, ZealotOfWarTraitCalculator.SelfBindingId, StringComparison.Ordinal)
            ? -ZealotOfWarTraitCalculator.SelfBindingResistanceCapPenaltyPercent
            : 0;
        ResistanceCalculationResult resistances = ResistanceCalculator.Calculate(input.Level, list, blessings, extraResistanceCap, traitEffects);
        // 角色状态「迅捷」：激活时额外提高 8% × 「迅捷效果」倍率的攻击 / 施法 / 移动速度与位移技能冷却回复速度，
        // 由 AffixStatCalculator 注入对应速度行；未激活时为 0（不注入）。
        double swiftExtraSpeedPercent = statusSnapshot.Get(StatusSnapshot.Swift).IsActive
            ? GameConstants.SwiftExtraSpeedPercent * statusSnapshot.Factor(StatusSnapshot.Swift)
            : 0;
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> CalculateStats(SkillInnateAffixResult innate)
            => AffixStatCalculator.Calculate(
                list, input.Strength, input.Intelligence, input.Dexterity, input.SelectedSkill, selectedSkillLevel,
                blessings, input.Weapon, traitEffects, luck,
                supportDamage.ProjectileCountBonus, supportDamage.ProjectileCountContributions, supportDamage,
                isTangleSkill, input.SpellBurstTriggersPerSecond, supportDamage.SpeedContributions,
                statuses: statusConfig, hasCurseSource: hasCurseSource,
                isNearEnemy: input.IsNearEnemyCombat, isFrostbitten: input.IsMonsterFrostbitten,
                excitementStacks: input.ExcitementStacks, movement: movement,
                block: block, swiftExtraSpeedPercent: swiftExtraSpeedPercent,
                multistrikeAttackSpeedPercent: multistrike.AttackSpeedPercent,
                isShieldNotFull: input.IsShieldNotFull, skillInnate: innate,
                comboPointTotal: comboPointTotal, supportRowContributions: supportNonSpecialRows,
                offhandWeapon: input.OffhandWeapon);
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats = CalculateStats(skillInnate);
        // 第五批（2027-01-01）：按属性行值换算的额外伤害（每 +1% 攻击速度 / 每 +1 投射物数量 / 每 1 穿透次数 / 每 1 射线条数 → 该技能额外 +N% 伤害）：
        // 首轮属性行结算后取基数（「攻击速度加成」普通攻速提高% / 「投射物数量」实际总数 / 「穿透次数」合计 / 「射线条数」实际条数），
        // 折算为单一额外伤害乘区并追加 ExtraDamage 条目（同源加算不叠乘）；仅所选技能带此类词缀时重算属性行（「额外伤害加成」行同步计入该乘区）。
        SkillInnateAffixResult rowScaledInnate = SkillInnateAffixResolver.AppendRowScaledDamage(
            skillInnate, stats,
            AdditionalStatCalculator.CalculateRayCount(list, input.SelectedSkill?.TextAt(selectedSkillLevel), blessings, traitEffects),
            AdditionalStatCalculator.CalculateGuideLayerUpperTotal(list, input.SelectedSkill?.TextAt(selectedSkillLevel), blessings, traitEffects));
        if (!ReferenceEquals(rowScaledInnate, skillInnate))
        {
            skillInnate = rowScaledInnate;
            stats = CalculateStats(skillInnate);
        }
        // 汐语·赛琳娜两系：按已结算的「技能范围」行净增益与引导层数上限折算海潮效果倍率；
        // 「与深海共舞·层染的裙裾」另将法术迸发上限增量转入地面蓄能层数上限。
        groundChargeStacks += SelenaTraitCalculator.DyedSkirtBurstCapBonusAt(
            input.HeroTraits?.RankOf(SelenaTraitCalculator.DyedSkirtId) ?? 0, spellBurst.CapStacks);
        SelenaTideResult tide = SelenaTraitCalculator.ResolveTide(
            input.HeroTraits,
            stats.TryGetValue(CalcAffixStatRow.SkillRange, out StatAffixResult? selenaRangeRow) ? selenaRangeRow.PercentTotal : 0,
            AdditionalStatCalculator.CalculateGuideLayerUpperTotal(list, input.SelectedSkill?.TextAt(selectedSkillLevel), blessings, traitEffects),
            input.SealedLife,
            spellBurst.CapStacks);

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
            strength: finalStrength, dexterity: finalDexterity, intelligence: finalIntelligence,
            modeMultiplier: skillModeMultiplier, modeNote: skillModeNote,
            supportAddedFlat: supportDamage.AddedFlatDamage,
            supportAddedContributions: supportDamage.AddedFlatContributions,
            supportConversions: supportDamage.Conversions);
        // 2027-01-01 计算页菜单重构：攻击 / 法术菜单的「基础五系伤害」按菜单口径各自独立计算（不看所选技能类型）：
        // 攻击口径 =（武器基础伤害 + 攻击附加点伤）× 伤害倍率；法术口径 = 技能面板基础点伤 + 法术附加点伤 × 伤害倍率；均含输出转化。
        BasicFlatDamageResult basicFlatAttack = BasicFlatDamageCalculator.Calculate(
            list, input.SelectedSkill, selectedSkillLevel, input.Weapon, luck, input.OffhandWeapon,
            blessings: blessings, traitEffects: traitEffects, focusConvertedPhysicalFlat: focusConvertedPhysicalFlat,
            strength: finalStrength, dexterity: finalDexterity, intelligence: finalIntelligence, forceIsAttack: true,
            modeMultiplier: skillModeMultiplier, modeNote: skillModeNote,
            supportAddedFlat: supportDamage.AddedFlatDamage,
            supportAddedContributions: supportDamage.AddedFlatContributions,
            supportConversions: supportDamage.Conversions);
        BasicFlatDamageResult basicFlatSpell = BasicFlatDamageCalculator.Calculate(
            list, input.SelectedSkill, selectedSkillLevel, input.Weapon, luck, input.OffhandWeapon,
            blessings: blessings, traitEffects: traitEffects, focusConvertedPhysicalFlat: focusConvertedPhysicalFlat,
            strength: finalStrength, dexterity: finalDexterity, intelligence: finalIntelligence, forceIsAttack: false,
            modeMultiplier: skillModeMultiplier, modeNote: skillModeNote,
            supportAddedFlat: supportDamage.AddedFlatDamage,
            supportAddedContributions: supportDamage.AddedFlatContributions,
            supportConversions: supportDamage.Conversions);
        if (skillUnusableByWeapon)
        {
            // 武器不符合技能要求：技能仍可触发，但没有可用的伤害触发机制，所选技能基础点伤归零。
            basicFlat = ZeroBasicFlat(basicFlat, weaponRequirement.Reason);
        }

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
            layerStates: layerStates,
            nearbyEnemyCount: input.NearbyEnemyCount,
            hasBarrier: effectiveStatusConfig.CharacterBarrier,
            skillInnate: skillInnate,
            curseDotTakenFactor: curseTaken.DotTakenFactor,
            supportRowContributions: supportSpecialRows,
            supportAilmentChanceContributions: supportDamage.AilmentChanceContributions,
            tide: tide);

        MonsterMitigationResult monster = MonsterMitigationCalculator.Calculate(
            list, input.MonsterArmor, input.MonsterResistancePercent, blessings,
            statuses: statusConfig, isBombardSkill: input.SelectedSkill?.HasTag("轰炸") == true,
            traitEffects: traitEffects, isMonsterFrostbitten: input.IsMonsterFrostbitten);

        // 召唤物体系：仅召唤物模式 + 白名单召唤技能时计算；基础点伤读取召唤物编年史（SummonMinionDatabase）。
        // 召唤物模式下怪物承伤使用召唤物穿透词缀（不再使用角色穿透）。
        SummonCalculationResult? summon = null;
        if (input.CalcMode == DamageCalcMode.Summon
            && input.SelectedSkill is { } summonSkill
            && SkillCalcModeRules.IsSummonOnly(summonSkill.Id))
        {
            MonsterMitigationResult summonMonster = MonsterMitigationCalculator.Calculate(
                list, input.MonsterArmor, input.MonsterResistancePercent, blessings, summonMode: true,
                traitEffects: traitEffects, isMonsterFrostbitten: input.IsMonsterFrostbitten);
            double summonTakenFactor = 1.0;
            int summonElement = -1;
            if (SummonMinionDatabase.Default.Find(summonSkill.Id) is { DamageTypes.Count: > 0 } summonDef)
            {
                int idx = BasicFlatElements.FromLabel(summonDef.DamageTypes[0]);
                summonElement = idx;
                if (idx >= 0) summonTakenFactor = summonMonster.DamageTakenFactors[idx];
            }
            // 冰焰特性：敌人额外受到伤害（炼狱 / 裙下之臣通用 + 按元素）+ 寒夜凝冰（冰冷）。
            if (traitEffects?.Gemma is { } summonGemma)
            {
                summonTakenFactor *= 1 + summonGemma.EnemyGeneralTakenPercent / 100.0;
                if (summonElement >= 0 && summonElement < summonGemma.EnemyElementTakenPercent.Length)
                {
                    summonTakenFactor *= 1 + summonGemma.EnemyElementTakenPercent[summonElement] / 100.0;
                }
                if (summonElement == BasicFlatElements.Cold && summonGemma.HasCondensedFrost && input.IsMonsterFrostbitten)
                {
                    double condensed = GemmaTraitCalculator.ResolveCondensedFrostColdTakenPercent(input.HeroTraits,
                        stats[CalcAffixStatRow.FrostbiteValue].ResultValue);
                    summonTakenFactor *= 1 + condensed / 100.0;
                }
            }
            // 赛琳娜：海潮 / 赤潮 / 不祥诅咒敌人额外受到伤害（召唤物同样受益）。
            if (tide.IsActive && tide.EnemyTakenPercent != 0)
            {
                summonTakenFactor *= Math.Max(0, 1 + tide.EnemyTakenPercent / 100.0);
            }
            // 神谕者·渎神：亵渎 / 弃子 / 亵渎已极使敌人额外受到腐蚀伤害（腐蚀召唤物同样受益）。
            if (traitEffects?.Oracle is { EnemyErosionTakenPercent: not 0 } summonOracle && summonElement == BasicFlatElements.Erosion)
            {
                summonTakenFactor *= Math.Max(0, 1 + summonOracle.EnemyErosionTakenPercent / 100.0);
            }
            summon = SummonDamageCalculator.Calculate(
                list, summonSkill, selectedSkillLevel,
                input.Strength, input.Intelligence, input.Dexterity,
                blessings, traitEffects, input.HasBond, input.BondStacks, summonTakenFactor, input.Dominance,
                input.RecentIntelligentConstructSkillCast, input.RecentMagusSkillCast, enemyStatusCount,
                input.Weapon, luck, input.MagusSkillMode, input.SummonCount,
                hasBoots: LegendaryAffixResolver.HasEquippedBoots(list),
                isLifeOrShieldAtLeastHalf: input.IsLifeOrShieldAtLeastHalf,
                recentExcitationSkillCast: input.RecentExcitationSkillCast,
                skillInnate: skillInnate);
        }

        SurvivalValueResult survival = SurvivalValueCalculator.Calculate(
            stats[CalcAffixStatRow.Armor].ResultValue, resistances, list, unreservedLife + shield.RoundedMaxShield,
            blessings, traitEffects!.DamageReduction, block, statusProfile, layerStates, hasCurseSource);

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
                ? sedNetRow.ResultValue : 0,
            isComboSkill: isComboSkill,
            isLifeNotFull: input.IsLifeNotFull,
            isSpellBurstCharging: input.IsSpellBurstCharging,
            isMoving: input.IsMoving,
            recentCoreSkillCast: input.RecentCoreSkillCast,
            statuses: statusConfig,
            isLifeOrShieldAtLeastHalf: input.IsLifeOrShieldAtLeastHalf,
            lostLifePercent: input.LostLifePercent);

        // 负面状态免疫 / 百分比避免（计算页「免疫」分组 12 行）：仅展示，不参与生存与秒伤计算。
        // 「每有 1% 有效腐蚀抗性 → +1% 几率避免元素异常状态」使用当前有效腐蚀抗性折算。
        ImmunityResult immunity = ImmunityCalculator.Calculate(
            list, resistances.Erosion.EffectiveValue, blessings, traitEffects);

        var combinedStats = new Dictionary<CalcAffixStatRow, StatAffixResult>(stats)
        {
            [CalcAffixStatRow.Block] = BlockCalculator.BuildRow(block),
            [CalcAffixStatRow.SpellBurstChargeSpeed] = SpellBurstCalculator.BuildChargeSpeedRow(spellBurst),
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
                     list, blessings, traitEffects, blurAvoidPercent, selectedSkillText, isCoreSpellHit, isBombardSkill, input.SelectedSkill,
                     skillInnate, effectiveSupports, supportSpecialRows,
                     (traitEffects?.Selena?.GroundChargeStackCapBonus ?? 0)
                     + SelenaTraitCalculator.DyedSkirtBurstCapBonusAt(
                         input.HeroTraits?.RankOf(SelenaTraitCalculator.DyedSkirtId) ?? 0, spellBurst.CapStacks)))
        {
            combinedStats[key] = value;
        }
        // 崇高辅助「被辅助技能必定斩击」（专注斩：斩首）：斩击几率行按 100% 生效
        if (supportDamage.NobleMechanics is { Count: > 0 } nobleSlashMechanics
            && nobleSlashMechanics.Any(m => string.Equals(m.Kind, "必定斩击", StringComparison.Ordinal))
            && combinedStats.TryGetValue(CalcAffixStatRow.SlashChance, out StatAffixResult? nobleSlashRow))
        {
            combinedStats[CalcAffixStatRow.SlashChance] = nobleSlashRow with
            {
                ValueText = "100%",
                ResultValue = 100,
                PercentTotal = 100,
                FormulaHint = "崇高辅助「被辅助技能必定斩击」：斩击几率按 100% 生效。" + nobleSlashRow.FormulaHint,
            };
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
        else if (skillInnate.HasAnyEffect)
        {
            // 第七批（2027-01-01）：非召唤物模式 / 非仅召唤技能（如激发技能「机械行军」：每有一个召唤物，
            // 所有召唤物额外 +4.5% 伤害 / +4% 移动速度）的自带召唤物条件行，汇总为召唤物专属行展示（同召唤物模式行名）。
            // 这些增益作用于召唤物自身，不改变所选非召唤技能自身伤害；在召唤物模式计算召唤物秒伤时已由 SummonDamageCalculator 计入。
            foreach ((CalcAffixStatRow row, IReadOnlyList<StatAffixContribution> contribs) in new[]
                     {
                         (CalcAffixStatRow.SummonExtraDamageBonus, skillInnate.ContributionsOf(SkillInnateEffect.SummonExtraDamage)),
                         (CalcAffixStatRow.SummonSkillRange, skillInnate.ContributionsOf(SkillInnateEffect.SummonSkillRange)),
                         (CalcAffixStatRow.SummonMoveSpeed, skillInnate.ContributionsOf(SkillInnateEffect.SummonMoveSpeed)),
                     })
            {
                if (contribs.Count == 0)
                {
                    continue;
                }

                double sum = contribs.Sum(c => c.TotalValue);
                double extraFactor = row == CalcAffixStatRow.SummonExtraDamageBonus
                    ? contribs.Aggregate(1.0, (acc, c) => acc * Math.Max(0, 1 + c.TotalValue / 100.0))
                    : 1.0;
                string rowName = row switch
                {
                    CalcAffixStatRow.SummonExtraDamageBonus => "额外召唤物伤害",
                    CalcAffixStatRow.SummonSkillRange => "召唤物技能范围",
                    _ => "召唤物移动速度",
                };
                combinedStats[row] = new StatAffixResult(
                    row, rowName, MenuSigned(sum) + "%", sum, row == CalcAffixStatRow.SummonExtraDamageBonus ? sum : 0,
                    row == CalcAffixStatRow.SummonExtraDamageBonus ? 0 : sum, extraFactor,
                    "技能自带", $"{skillInnate.SkillName} Lv.{skillInnate.Level}", "技能自带条件行按统御值 / 召唤物数量折算",
                    row == CalcAffixStatRow.SummonExtraDamageBonus ? "固定/合计" : "词缀合计",
                    "技能自带条件行折算值", MenuSigned(sum) + "%",
                    "额外乘区", "各条独立相乘", row == CalcAffixStatRow.SummonExtraDamageBonus ? "×" + MenuFmt(extraFactor) : "×1",
                    rowName, "作用于召唤物的增益（非所选技能自身直接伤害）",
                    "公式：技能自带召唤物条件行按当前统御值 / 召唤物数量折算（详见来源明细）。" + (row == CalcAffixStatRow.SummonExtraDamageBonus
                        ? "额外召唤物伤害乘区 = Π(1 + 每条折算值 ÷ 100)，计入召唤物秒伤。"
                        : "该行在召唤物模式下替代角色「技能范围 / 移动速度」对应词缀。"),
                    "当前技能没有自带召唤物条件行。", contribs);
            }
        }
        BurstSkillCalculationResult? burst = null;
        if (input.SpecialSkill is { } specialSkill)
        {
            burst = BurstSkillCalculator.Calculate(
                list, specialSkill, input.HeroTraits, input.Level, input.SelectedSkill,
                input.Weapon, input.OffhandWeapon, stats, luck, blessings, spellBurst, revivalEffects.Burst);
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
            input.SelectedSkill, selectedSkillLevel, input.SkillHitMode, actualProjectiles, effectiveSupports);

        // 连续攻击倍率（哨卫技能无法激活连续攻击，倍率恒为 1）：
        //   连续攻击不提供频率倍率；综合倍率 = 平均每轮攻击次数 × 平均计数伤害倍率，全部计入「每次击中伤害」的每击倍率。
        //   连续攻击默认 +20% 攻击速度以普通提高注入「每秒攻击速度」行，频率本身不再额外乘区。
        bool isSentrySkill = input.SelectedSkill?.HasTag("哨卫") == true;
        double multistrikeHitFactor = isSentrySkill ? 1.0 : multistrike.DamageMultiplier;
        double multistrikeFrequencyFactor = 1.0;

        // 时空见证者·尤加「时空幻象」：按「冷却回复速度」与「施法速度加成 / 额外施法速度加成」行折算幻象施法频率与伤害倍率，
        // 在 DpsCalculator 中与本体每次击中伤害共同结算总 DPS。
        SpacetimeIllusionResult? illusion = SpacetimeIllusionTraitCalculator.Resolve(
            input.HeroTraits,
            stats.TryGetValue(CalcAffixStatRow.CooldownRecoverySpeed, out StatAffixResult? illusionCdrRow)
                ? illusionCdrRow.FlatTotal : 0,
            illusionCdrRow is not null ? (illusionCdrRow.ExtraFactor - 1.0) * 100.0 : 0,
            (stats.TryGetValue(CalcAffixStatRow.CastSpeedBonus, out StatAffixResult? illusionCastSpeedRow)
                ? illusionCastSpeedRow.ResultValue : 0)
            + (stats.TryGetValue(CalcAffixStatRow.ExtraCastSpeedBonus, out StatAffixResult? illusionExtraSpeedRow)
                ? illusionExtraSpeedRow.ResultValue : 0));

        DpsResult dps = skillUnusableByWeapon && input.SelectedSkill is { } restrictedSkill
            ? DpsCalculator.NoDpsForWeaponRestriction(restrictedSkill, weaponRequirement.Reason)
            : SkillCalcModeRules.IsMovementSkill(input.SelectedSkill)
            ? DpsCalculator.NoDpsForMovement(input.SelectedSkill!)
            : DpsCalculator.Calculate(
            list, input.SelectedSkill, selectedSkillLevel, input.Weapon, basicFlat, stats, monster, blessings, shot,
            FrostbiteSnapshot.Build(
                input.IsMonsterFrostbitten,
                stats[CalcAffixStatRow.FrostbiteValue].ResultValue,
                100 + stats[CalcAffixStatRow.FrostbiteEffect].ResultValue),
            traitEffects,
            ParalysisSnapshot.Build(
                input.IsMonsterParalyzed,
                input.MonsterParalysisStacks + AffixStatCalculator.ResolveExtraParalysisStacks(list, blessings, traitEffects),
                100 + stats[CalcAffixStatRow.ParalysisEffect].ResultValue),
            skillLevels,
            phantoms,
            input.IsNearEnemyCombat,
            hasCurseSource,
            supportDamage,
            curseTaken,
            ResolveGaleExtraFactor(list, blessings, traitEffects!, input.SelectedSkill,
                stats.TryGetValue(CalcAffixStatRow.SkillRange, out StatAffixResult? galeRangeRow) ? galeRangeRow.PercentTotal : 0,
                out List<StatAffixContribution> galeContribs),
            galeContribs, isTangleSkill, tangle.AttachLimitPerEnemy, tangleHarmony,
            input.SpellBurstTriggersPerSecond, statusProfile,
            dot.AggravationExtraDamagePercent, statusConfig.MonsterIgnited,
            combinedStats.TryGetValue(CalcAffixStatRow.CoreSpellExtraCastChance, out StatAffixResult? coreExtraCastRow)
                ? coreExtraCastRow.ResultValue : 0,
            enemyStatusCount,
            clock ? input.HeroTraits : null,
            input.FrostBolt is { } frostBoltInput
                ? frostBoltInput with { SentryCapDelta = TangleResolver.ComputeSentryCapDelta(list) }
                : new FrostBoltConditions(SentryCapDelta: TangleResolver.ComputeSentryCapDelta(list)),
            resolvedSupportLevels.Any(s => s.Support.Id == HomingFrostBolt.Barb), input.ExcitementStacks, movement,
            layerStates,
            spellSkillMode: effectiveSpellMode,
            spellBurstCapStacks: spellBurst.CapStacks,
            spellBurstExtraFactor: spellBurst.ExtraFactor,
            skillModeNormalDamagePct: breakProfile.NormalDamagePct,
            skillModeNote: skillModeNote,
            multistrikeHitFactor: multistrikeHitFactor,
            multistrikeFrequencyFactor: multistrikeFrequencyFactor,
            skillInnate: skillInnate,
            illusion: illusion,
            tide: tide);
        // 连续攻击是通用底层概念：综合倍率 = 平均每轮攻击次数 × 平均计数伤害倍率，全部计入「每次击中伤害」；
        // 连续攻击默认 +20% 攻击速度为普通提高，已注入「每秒攻击速度」行，不提供频率倍率。
        // 哨卫技能无法激活连续攻击：不乘连续攻击倍率、不展示连续攻击行。
        // 恶化秒伤（仅直击模式）：实际腐蚀秒伤 × 0.6 × 恶化概率 × 恶化伤害；非击中伤害，不计入「每次 / 每秒击中伤害」，单独展示。
        double deteriorationDps = 0;
        if (!skillUnusableByWeapon
            && input.CalcMode == DamageCalcMode.Hit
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
            // 追忆复苏「对腐蚀伤害加成的 N% 同样作用于恶化伤害」（500101500/501/502，带上限）
            if (revivalEffects.DeteriorationFromCorrosionPercent > 0)
            {
                double corrosionBonusPercent = dps.GenericIncreasePercent
                    + (dps.Elements.FirstOrDefault(e => e.Index == BasicFlatElements.Erosion)?.ElementBonusPercent ?? 0);
                double shared = Math.Min(revivalEffects.DeteriorationFromCorrosionCapPercent,
                    Math.Max(0, corrosionBonusPercent) * revivalEffects.DeteriorationFromCorrosionPercent / 100.0);
                detFactor *= 1.0 + shared / 100.0;
            }
            deteriorationDps = erosionDps * 0.6 * detChance * detFactor;
            combinedStats[CalcAffixStatRow.DeteriorationDps] = new StatAffixResult(
                CalcAffixStatRow.DeteriorationDps, "恶化秒伤", DpsCalculator.FormatDps(deteriorationDps), deteriorationDps, 0, 0, 1,
                "实际腐蚀秒伤", DpsCalculator.FormatDps(erosionDps), "当前直击模式下的腐蚀元素秒伤",
                "恶化概率", $"{Math.Round(detChance * 100, 2)}%", $"{Math.Round(detChance * 100, 2)}%",
                "恶化伤害", "恶化只受恶化伤害词缀影响", $"×{detFactor:0.###}",
                "恶化秒伤", "恶化秒伤 = 实际腐蚀秒伤 × 0.6 × 恶化概率 × 恶化伤害；恶化属持续伤害，单独列示，不计入核心每秒击中伤害",
                "公式：恶化秒伤 = 实际腐蚀秒伤 × 0.6 × 恶化概率（上限 100%）× 恶化伤害乘区；仅直击模式且恶化概率 > 0 时生效；不计入每次 / 每秒击中伤害。",
                "当前没有恶化概率或未处于直击模式。", Array.Empty<StatAffixContribution>());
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
            ranger = RangerOfGloryCalculator.Calculate(
                input.HeroTraits, dps, input.SelectedSkill, input.RangerAmmoSupports, rangerAmmoModel);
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

        // 2027-01-01 计算页菜单重构：新增行（口径见 docs/计算页设计.md 第四、五节），在全部专项结果合并之后填充。
        AddMenuConfigRows(combinedStats, input, list, stats, dps, monster, multistrike, isSentrySkill, spellBurst,
            tangle, tangleHarmony, phantoms, skillInnate, burst, weaponRequirement);

        // 2027-01-02「贯注」菜单 5 行：仅选择贯注技能时由界面显示，Core 始终按所选贯注技能建模。
        double flameFocusDps = 0;
        if (TalentUnlockRules.IsFocusSkill(input.SelectedSkill))
        {
            double speedBonus = stats.TryGetValue(CalcAffixStatRow.CastSpeedBonus, out StatAffixResult? castBonusRow)
                ? castBonusRow.ResultValue : 0;
            double extraSpeedNet = stats.TryGetValue(CalcAffixStatRow.ExtraCastSpeedBonus, out StatAffixResult? extraSpeedRow)
                ? extraSpeedRow.ResultValue : 0;
            double genericSpeedFactor = (100.0 + speedBonus) / 100.0 * (1.0 + extraSpeedNet / 100.0);
            double actionRate = dps.FrequencyPerSecond > 1e-9 ? dps.FrequencyPerSecond : Math.Max(0, genericSpeedFactor);
            double moveSpeed = stats.TryGetValue(CalcAffixStatRow.MoveSpeed, out StatAffixResult? moveSpeedRow)
                && moveSpeedRow.ResultValue > 1e-9 ? moveSpeedRow.ResultValue : GameConstants.BaseMovementSpeed;
            double igniteChance = combinedStats.TryGetValue(CalcAffixStatRow.IgniteChance, out StatAffixResult? igniteRow)
                ? igniteRow.ResultValue : 0;
            combinedStats.TryGetValue(CalcAffixStatRow.ChannelSpeed, out StatAffixResult? channelSpeedRow);
            FocusChannelResult focus = FocusChannelCalculator.BuildRows(
                list, input.SelectedSkill, selectedSkillLevel, effectiveSupports, blessings, traitEffects,
                new FocusChannelCombatContext(actionRate, moveSpeed, igniteChance), channelSpeedRow);
            foreach ((CalcAffixStatRow key, StatAffixResult value) in focus.Rows)
            {
                combinedStats[key] = value;
            }

            // 熔火贯注专属：492 × 每秒触发次数（已含 1 + 额外贯注几率）× 技能效果持续时间系数，
            // 直接并入「持续伤害秒伤」行与 Dot 结果（主秒伤由界面按同一数值合并展示，避免重复乘算额外几率）。
            double durationNetPct = combinedStats.TryGetValue(CalcAffixStatRow.SkillEffectDuration, out StatAffixResult? sedRow)
                ? sedRow.ResultValue : 0;
            double flameFocusDotDps = FocusChannelCalculator.CalculateFlameFocusDotDps(focus, durationNetPct);
            if (flameFocusDotDps > 1e-9)
            {
                string formula = $"熔火贯注专属：{FocusChannelCalculator.FlameFocusBaseDotDps:0.##} × 每秒触发次数 "
                    + $"{focus.TriggersPerSecond:0.###}（基本 {focus.BaseTriggersPerSecond:0.###} × (1 + 额外贯注几率 {focus.ExtraTriggerChancePercent:0.##}%))"
                    + $" × 技能效果持续时间系数 {(100 + durationNetPct) / 100.0:0.###} = {DpsCalculator.FormatDps(flameFocusDotDps)}；"
                    + "已并入本行持续伤害秒伤与主秒伤，额外贯注几率不重复乘算。";
                if (combinedStats.TryGetValue(CalcAffixStatRow.ContinuousDps, out StatAffixResult? continuousRow))
                {
                    double mergedDps = continuousRow.ResultValue + flameFocusDotDps;
                    combinedStats[CalcAffixStatRow.ContinuousDps] = continuousRow with
                    {
                        ValueText = DpsCalculator.FormatDps(mergedDps),
                        ResultValue = mergedDps,
                        ResultSubText = string.IsNullOrWhiteSpace(continuousRow.ResultSubText)
                            ? formula : continuousRow.ResultSubText + "；" + formula,
                        FormulaHint = continuousRow.FormulaHint + "；" + formula,
                    };
                }

                var dotRows = new Dictionary<CalcAffixStatRow, StatAffixResult>(dot.Rows)
                {
                    [CalcAffixStatRow.ContinuousDps] = dot.Rows[CalcAffixStatRow.ContinuousDps] with
                    {
                        ValueText = DpsCalculator.FormatDps(dot.ContinuousDps + flameFocusDotDps),
                        ResultValue = dot.ContinuousDps + flameFocusDotDps,
                        FormulaHint = dot.Rows[CalcAffixStatRow.ContinuousDps].FormulaHint + "；" + formula,
                    },
                };
                dot = dot with { ContinuousDps = dot.ContinuousDps + flameFocusDotDps, Rows = dotRows };
                flameFocusDps = flameFocusDotDps;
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
            manaSeal,
            basicFlatAttack,
            basicFlatSpell,
            weaponRequirement,
            flameFocusDps);
    }

    private static BasicFlatDamageResult ZeroBasicFlat(BasicFlatDamageResult source, string reason)
    {
        var zeroed = new List<BasicFlatElementResult>(source.Elements.Count);
        foreach (BasicFlatElementResult e in source.Elements)
        {
            zeroed.Add(e with
            {
                PanelOrWeaponBase = 0,
                AddedFlatMean = 0,
                PreConversionValue = 0,
                ConversionIn = 0,
                ConversionOut = 0,
                FinalValue = 0,
                FromPhysicalConverted = 0,
                BonusAppliedReferenceValue = 0,
                SourceRows = Array.Empty<BasicFlatSourceRow>(),
                Contributions = Array.Empty<StatAffixContribution>(),
            });
        }

        return source with
        {
            Elements = zeroed,
            ModeNote = (string.IsNullOrEmpty(source.ModeNote) ? string.Empty : source.ModeNote + " ") + reason,
        };
    }

    private static string MenuFmt(double value) => Math.Round(value, 2).ToString("0.##", CultureInfo.InvariantCulture);

    private static string MenuSigned(double value) => (value >= 0 ? "+" : string.Empty) + MenuFmt(value);

    /// <summary>构造菜单新增行（通用 4 卡明细：基础 / 固定或合计 / 百分比或乘区 / 结果）。</summary>
    private static StatAffixResult MenuRow(
        CalcAffixStatRow row, string name, string valueText, double resultValue,
        string baseLabel, string baseText, string baseFormula,
        string flatLabel, string flatText,
        string percentLabel, string percentText,
        string resultLabel, string resultSub,
        string formulaHint, string emptyHint,
        IReadOnlyList<StatAffixContribution> contributions,
        double flatTotal = 0, double percentTotal = 0, double extraFactor = 1,
        string? flatSub = null, string? percentSub = null)
        => new(row, name, valueText, resultValue, flatTotal, percentTotal, extraFactor,
            baseLabel, baseText, baseFormula,
            flatLabel, flatSub ?? flatLabel, flatText,
            percentLabel, percentSub ?? percentLabel, percentText,
            resultLabel, resultSub, formulaHint, emptyHint, contributions);

    /// <summary>菜单占位行（暂未实现）：行值固定显示「未实现」。</summary>
    private static StatAffixResult PlaceholderMenuRow(CalcAffixStatRow row, string name, string note)
        => new(row, name, "未实现", 0, 0, 0, 1,
            "状态", "未实现", note,
            "固定值", "未实现", "未实现",
            "百分比", "未实现", "未实现",
            name, "后续实现",
            "该行暂未实现，仅占位显示「未实现」。" + note,
            "该行暂未实现。", Array.Empty<StatAffixContribution>());

    private static string FormatFourResPen(double[] four)
    {
        if (four.All(v => Math.Abs(v - four[0]) < 1e-9))
        {
            return MenuFmt(four[0]) + "%";
        }

        return $"火 {MenuFmt(four[0])}% / 冰 {MenuFmt(four[1])}% / 电 {MenuFmt(four[2])}% / 腐 {MenuFmt(four[3])}%";
    }

    /// <summary>
    /// 2027-01-01 计算页菜单重构：填充新增行（每次击中伤害、护甲穿透、抗性穿透、法术迸发层数上限 / 额外增伤、
    /// 纠缠三行、连续攻击五行、每层麻痹额外增伤、幻影数量、两行「未实现」占位）。
    /// </summary>
    private static void AddMenuConfigRows(
        Dictionary<CalcAffixStatRow, StatAffixResult> target,
        CalculatorComputationInput input,
        BuildAffixList list,
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats,
        DpsResult dps,
        MonsterMitigationResult monster,
        MultistrikeResult multistrike,
        bool isSentrySkill,
        SpellBurstCalculator.SpellBurstResult spellBurst,
        TangleSnapshot tangle,
        StatAffixContribution? tangleHarmony,
        PhantomSnapshot phantoms,
        SkillInnateAffixResult skillInnate,
        BurstSkillCalculationResult? burst = null,
        SkillWeaponRequirementResult? weaponRequirement = null)
    {
        // 攻击速度加成 / 额外攻击速度加成 / 攻击与法术基础暴击值（由通用行派生，属专项行）
        foreach ((CalcAffixStatRow derivedRow, StatAffixResult derivedResult) in AffixStatCalculator.BuildMenuDerivedRows(stats))
        {
            target[derivedRow] = derivedResult;
        }

        // 1) 核心 · 每次击中伤害 = 基础点伤 × 全部每击适配倍率（不含每秒频率、不含恶化秒伤）；
        //    每秒击中伤害 = 每次击中伤害 × 每秒频率（速度；连续攻击 +20% 攻速已计入速度本身）；未选技能或召唤物模式显示 --。
        bool hitAvailable = dps.HasSkill && input.CalcMode != DamageCalcMode.Summon;
        // 选中「爆裂」/「爆裂术」特殊技能时，核心「每次 / 每秒击中伤害」与右侧英雄独立算法保持同一口径：
        // 每次 = 爆裂单次期望伤害，每秒 = 爆裂 DPS = 单次 × 触发频率；避免核心行沿用通用直击单次伤害导致两行不匹配。
        bool useBurst = burst is not null;
        bool unusableByWeapon = weaponRequirement is { IsUsable: false };
        double perHit = unusableByWeapon ? 0 : useBurst ? burst!.ExpectedHit : (hitAvailable ? dps.HitDamage : 0);
        double hitDps = unusableByWeapon ? 0 : useBurst ? burst!.ExpectedDps : (hitAvailable ? dps.TotalDps : 0);
        double hitFrequency = unusableByWeapon ? 0 : useBurst ? burst!.TriggerRate : (hitAvailable ? dps.FrequencyPerSecond : 0);
        string burstName = burst?.SkillName ?? "爆裂";
        string officialErrorSuffix = weaponRequirement is { IsOfficialError: true }
            ? " " + weaponRequirement.OfficialErrorNote : string.Empty;
        target[CalcAffixStatRow.HitDamage] = MenuRow(
            CalcAffixStatRow.HitDamage, "每次击中伤害",
            unusableByWeapon ? "0" : hitAvailable || useBurst ? DpsCalculator.FormatDps(perHit) : "--", perHit,
            "每秒击中伤害", unusableByWeapon ? "0" : hitAvailable || useBurst ? DpsCalculator.FormatDps(hitDps) : "--",
            useBurst
                ? $"{burstName} DPS = {burstName}单次期望伤害 × {burstName}触发频率（与英雄独立算法一致）"
                : "每秒击中伤害 = 每次击中伤害 × 每秒频率（已含暴击期望、霰弹有效命中倍率、承伤系数与连续攻击倍率；不含恶化秒伤）",
            "每秒频率", unusableByWeapon
                ? "0 次/秒（武器不符合技能要求，伤害归零）"
                : hitAvailable || useBurst
                ? useBurst
                    ? $"{MenuFmt(hitFrequency)} 次/秒（{burstName}冷却 {MenuFmt(burst!.CooldownSeconds)} 秒，暴气状态击中触发）"
                    : $"{MenuFmt(hitFrequency)} 次/秒（{dps.SpeedKind}）"
                : "--",
            "计算口径", unusableByWeapon
                ? "武器要求不满足，伤害归零（技能仍可触发）"
                : useBurst ? $"{burstName}单次期望伤害" : "每次击中伤害 = 基础点伤 × 全部每击适配倍率",
            "每次击中伤害", "行值显示单次击中平均伤害（不含每秒频率）",
            unusableByWeapon
                ? weaponRequirement!.FormulaHint
                : useBurst
                ? $"选中「{burstName}」特殊技能：每次击中伤害 = {burstName}单次期望伤害（与英雄独立算法同值）；每秒击中伤害 = {burstName}单次期望伤害 × {burstName}触发频率 = {burstName} DPS。"
                : "公式：每次击中伤害 = Σ 各元素 [ 基础点伤 ×（1 + 普通增伤% ÷ 100）× 额外乘区 × 承伤系数 × 暴击期望 × 霰弹有效命中倍率 × … ]；每秒击中伤害 = 每次击中伤害 × 每秒频率；未选择技能或召唤物模式显示 --。" + officialErrorSuffix,
            unusableByWeapon ? weaponRequirement!.FormulaHint : "未选择技能或召唤物模式。" + officialErrorSuffix, Array.Empty<StatAffixContribution>());

        // 2) 攻击 / 法术 · 护甲穿透 = 怪物护甲减伤穿透合计
        target[CalcAffixStatRow.ArmorPenetration] = MenuRow(
            CalcAffixStatRow.ArmorPenetration, "护甲穿透", MenuSigned(monster.ArmorPenetrationPercent) + "%", monster.ArmorPenetrationPercent,
            "怪物护甲", MenuFmt(monster.MonsterArmor), "配置项怪物护甲",
            "护甲减伤穿透合计", MenuSigned(monster.ArmorPenetrationPercent) + "%",
            "原始护甲减伤", MenuFmt(monster.RawArmorReductionPercent) + "%",
            "护甲穿透", "护甲减伤穿透百分点合计（从护甲减伤比例中扣除）",
            "公式：护甲穿透 = Σ 护甲减伤穿透词缀百分点（区间取上限、天赋按投入点数放大、排除召唤物等归属）；穿透后物理减伤 = 原始护甲减伤 − 护甲穿透（可扣到负值）。",
            "当前词缀列表中暂无护甲减伤穿透词缀。", monster.ArmorPenetrationContributions);

        // 3) 攻击 / 法术 / 持续 · 抗性穿透（四系：火 / 冰 / 电 / 腐）
        double[] resPen = new double[4];
        for (int i = 0; i < 4; i++)
        {
            resPen[i] = i + 1 < monster.ResistancePenetrationPercents.Count ? monster.ResistancePenetrationPercents[i + 1] : 0;
        }

        var resPenContribs = new List<StatAffixContribution>();
        var resPenSeen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 1; i <= 4 && i < monster.ResistancePenetrationContributions.Count; i++)
        {
            foreach (StatAffixContribution c in monster.ResistancePenetrationContributions[i])
            {
                string key = string.Join("|", c.SourceTab, c.ItemTitle, c.Text, c.TotalValue.ToString(CultureInfo.InvariantCulture));
                if (resPenSeen.Add(key))
                {
                    resPenContribs.Add(c);
                }
            }
        }

        target[CalcAffixStatRow.ResistancePenetration] = MenuRow(
            CalcAffixStatRow.ResistancePenetration, "抗性穿透", FormatFourResPen(resPen), resPen.Average(),
            "怪物抗性（配置项）", MenuFmt(monster.MonsterResistancePercent) + "%", "火 / 冰 / 电 / 腐四系共用基准抗性",
            "抗性穿透（火 / 冰 / 电 / 腐）", string.Join(" / ", resPen.Select(v => MenuSigned(v) + "%")),
            "穿透后抗性（火 / 冰 / 电 / 腐）",
            string.Join(" / ", new[] { 1, 2, 3, 4 }.Select(i => i < monster.EffectiveResistancePercents.Count
                ? MenuFmt(monster.EffectiveResistancePercents[i]) + "%" : "--")),
            "抗性穿透", "四系抗性穿透合计（顺序：火 / 冰 / 电 / 腐）",
            "公式：抗性穿透 = Σ 对应元素 / 元素（火冰电）/ 腐蚀抗性穿透与「伤害穿透 N% 元素抗性」词缀百分点（区间取上限、天赋按投入点数放大、排除召唤物等归属）；穿透后抗性 = 配置项怪物抗性 − 该系抗性穿透（可降到负抗性）。",
            "当前词缀列表中暂无抗性穿透词缀。", resPenContribs);

        // 4) 法术迸发 · 层数上限 / 额外增伤
        double capSum = spellBurst.CapContributions.Sum(c => c.TotalValue);
        target[CalcAffixStatRow.SpellBurstCapStacks] = MenuRow(
            CalcAffixStatRow.SpellBurstCapStacks, "法术迸发层数上限", $"{spellBurst.CapStacks} 层", spellBurst.CapStacks,
            "基础层数", "0 层", "迸发基础 0 层，仅由「法术迸发上限」词缀获得层数",
            "法术迸发上限词缀合计", $"+{MenuFmt(capSum)} 层",
            "最终层数上限", $"{spellBurst.CapStacks} 层",
            "法术迸发层数上限", "行值直接显示层数上限",
            "公式：法术迸发层数上限 = 基础 0 层 + Σ「法术迸发上限 +N / +N 法术迸发上限」；实际迸发频率取配置项「每秒迸发触发次数」。",
            "当前词缀列表中暂无「法术迸发上限」词缀（迸发层数为 0）。", spellBurst.CapContributions);

        target[CalcAffixStatRow.SpellBurstExtraDamage] = MenuRow(
            CalcAffixStatRow.SpellBurstExtraDamage, "法术迸发额外增伤",
            MenuSigned(spellBurst.ExtraDamagePercent) + "%", spellBurst.ExtraDamagePercent,
            "迸发专有增伤乘区", "×" + MenuFmt(spellBurst.ExtraFactor),
            "1 + Σ「法术迸发释放的技能额外 N% 击中伤害」÷ 100（含「每 N% 法术迸发充能速度 → 额外 M% 击中伤害」换算，封顶按「最多」）",
            "迸发层数上限", $"{spellBurst.CapStacks} 层",
            "每秒迸发触发次数", MenuFmt(spellBurst.TriggersPerSecond) + " 次/秒",
            "法术迸发额外增伤", "行值显示迸发专有增伤合计百分点",
            "公式：法术迸发额外增伤 = Σ「法术迸发释放的技能额外 N% 击中伤害」（含充能速度换算，封顶按「最多」）；仅法术技能「迸发」模式以 层数 × 该乘区 计入额外乘区（速度改用配置项「每秒迸发触发次数」）。",
            "当前词缀列表中暂无「法术迸发释放的技能额外 +N% 击中伤害」词缀。", spellBurst.ExtraDamageContributions,
            flatSub: "见「法术迸发层数上限」", percentSub: "配置项「每秒迸发触发次数」");

        // 5) 纠缠 · 附身数量 / 数量最大上限 / 额外增伤
        target[CalcAffixStatRow.TangleAttachCount] = MenuRow(
            CalcAffixStatRow.TangleAttachCount, "纠缠附身数量", $"{tangle.AttachLimitPerEnemy} 个", tangle.AttachLimitPerEnemy,
            "基础附身数量", "1 个", "默认对单个敌人附着 1 个纠缠",
            "额外附着合计", $"{MenuSigned(tangle.ExtraAttachBonus)} 个",
            "附身数量", $"{tangle.AttachLimitPerEnemy} 个",
            "纠缠附身数量", "纠缠技能伤害按该数量乘算",
            "公式：纠缠附身数量 = 基础 1 + Σ「附着 N 个额外纠缠」；纠缠技能伤害按该数量乘算，「每有 1 个激活纠缠」类词缀按该数量放大。",
            "当前词缀列表中暂无额外附着纠缠词缀（默认 1 个）。", tangle.AttachContributions,
            flatSub: "「你可以对敌人附着 N 个额外纠缠」合计（如奇幻莫测）",
            percentSub: "敌人最大可附身 / 激活纠缠数量 = 1 + 额外附着合计");

        target[CalcAffixStatRow.TangleMaxCount] = MenuRow(
            CalcAffixStatRow.TangleMaxCount, "纠缠数量最大上限", $"{tangle.Cap} 个", tangle.Cap,
            "基础数量上限", "2 个", "官方机制基础纠缠数量上限为 2",
            "上限增量", $"{MenuSigned(tangle.CapBonus)} 个",
            "有效范围", "0 ~ 4 个",
            "纠缠数量最大上限", "仅参与「纠缠同调」空余附身位增伤，不截断附身数量",
            "公式：纠缠数量最大上限 = clamp(基础 2 + Σ「+N 纠缠数量上限」, 0, 4)；拥有「纠缠同调」时按（上限 − 附身数量）× 40% 提供额外伤害。",
            "当前词缀列表中暂无「+N 纠缠数量上限」词缀（默认上限 2）。", tangle.CapContributions,
            flatSub: "「+N 纠缠数量上限」与哨卫数量上限转换合计",
            percentSub: "clamp(基础 2 + 上限增量, 0, 4)");

        List<StatAffixContribution> tangleDeepen = AffixStatCalculator.CollectTangleDeepenContributions(list);
        double deepenSum = tangleDeepen.Sum(c => c.TotalValue);
        double harmonyPct = tangleHarmony?.TotalValue ?? 0;
        double deepenFactor = 1 + deepenSum / 100.0;
        double harmonyFactor = 1 + harmonyPct / 100.0;
        double tangleExtraPct = ((deepenFactor * harmonyFactor) - 1.0) * 100.0;
        var tangleExtraContribs = new List<StatAffixContribution>(tangleDeepen);
        if (tangleHarmony is not null)
        {
            tangleExtraContribs.Add(tangleHarmony);
        }

        target[CalcAffixStatRow.TangleExtraDamage] = MenuRow(
            CalcAffixStatRow.TangleExtraDamage, "纠缠额外增伤", MenuSigned(tangleExtraPct) + "%", tangleExtraPct,
            "纠缠伤害加深合计", MenuSigned(deepenSum) + "%", "「+N% 纠缠伤害加深」同类相加后作为一个独立乘区",
            "纠缠同调", MenuSigned(harmonyPct) + "%",
            "额外乘区", "×" + MenuFmt(deepenFactor * harmonyFactor),
            "纠缠额外增伤", "两个独立乘区合并折算：(1 + 加深%) × (1 + 同调%) − 1",
            "公式：纠缠额外增伤 = [（1 + 纠缠伤害加深合计% ÷ 100）×（1 + 纠缠同调% ÷ 100）− 1] × 100%；纠缠伤害加深为同类相加的一个乘区，纠缠同调 =（上限 − 附身数量）× 40% 为另一个独立乘区。",
            "当前词缀列表中没有纠缠伤害加深或纠缠同调。", tangleExtraContribs,
            percentTotal: tangleExtraPct, extraFactor: deepenFactor * harmonyFactor,
            flatSub: "（纠缠数量上限 − 附身数量）× 40%，拥有「纠缠同调」时生效",
            percentSub: "（1 + 加深% ÷ 100）×（1 + 同调% ÷ 100）");

        // 6) 连续攻击 · 五行（非攻击 / 不可连续攻击技能显示 --）
        bool msAvailable = !isSentrySkill && multistrike.IsEligible;
        string msEmpty = "当前技能不可连续攻击（位移 / 引导 / 哨卫技能或未选择攻击技能）。";
        IReadOnlyList<StatAffixContribution> msContribs = msAvailable ? multistrike.Contributions : Array.Empty<StatAffixContribution>();
        target[CalcAffixStatRow.MultistrikeChance] = MenuRow(
            CalcAffixStatRow.MultistrikeChance, "连续攻击几率",
            msAvailable ? MenuFmt(multistrike.ChancePercent) + "%" : "--", msAvailable ? multistrike.ChancePercent : 0,
            "连续攻击几率", msAvailable ? MenuFmt(multistrike.ChancePercent) + "%" : "--",
            "技能 / 辅助 / 词缀 / 特性提供几率之和；超过 100% 每 100% 多一次额外攻击，不足 100% 按几率折算",
            "平均每轮攻击次数", msAvailable ? MenuFmt(multistrike.AverageAttacksPerUse) + " 次" : "--",
            "最大连续攻击计数", msAvailable ? MenuFmt(multistrike.MaxCount) : "--",
            "连续攻击几率", "行值直接显示几率百分点",
            "公式：连续攻击几率 = Σ 技能 / 辅助 / 词缀 / 英雄特性「+N% 连续攻击几率」；平均每轮攻击次数 = 1 + 几率 ÷ 100，最大计数 = ceil(几率 ÷ 100) + 1 + 最大计数上限加成。",
            msEmpty, msContribs,
            flatSub: "1 + 几率 ÷ 100", percentSub: "ceil(几率 ÷ 100) + 1 + 上限加成");

        target[CalcAffixStatRow.MultistrikeDamageIncrement] = MenuRow(
            CalcAffixStatRow.MultistrikeDamageIncrement, "连续攻击伤害递增",
            msAvailable ? MenuFmt(multistrike.DamageIncrementPercent) + "%" : "--", msAvailable ? multistrike.DamageIncrementPercent : 0,
            "基础伤害递增", msAvailable ? MenuFmt(multistrike.DamageIncrementPercent) + "%" : "--",
            "连续攻击时第 N 次攻击享受 (N−1) 次递增值",
            "额外递增", msAvailable ? MenuFmt(multistrike.ExtraIncrementPercent) + "%" : "--",
            "有效递增", msAvailable ? MenuFmt(multistrike.EffectiveIncrementPercent) + "%" : "--",
            "连续攻击伤害递增", "行值显示基础递增百分点",
            "公式：连续攻击伤害递增 = Σ「连续攻击伤害递增 N%」；第 N 次攻击的伤害倍率 = 1 + (N−1) × 有效递增% ÷ 100。",
            msEmpty, msContribs,
            flatSub: "见「连续攻击伤害额外递增」", percentSub: "基础递增 ×（1 + 额外递增% ÷ 100）");

        target[CalcAffixStatRow.MultistrikeExtraIncrement] = MenuRow(
            CalcAffixStatRow.MultistrikeExtraIncrement, "连续攻击伤害额外递增",
            msAvailable ? MenuFmt(multistrike.ExtraIncrementPercent) + "%" : "--", msAvailable ? multistrike.ExtraIncrementPercent : 0,
            "额外递增", msAvailable ? MenuFmt(multistrike.ExtraIncrementPercent) + "%" : "--",
            "「连续攻击伤害额外递增 N%」合计",
            "基础递增", msAvailable ? MenuFmt(multistrike.DamageIncrementPercent) + "%" : "--",
            "有效递增", msAvailable ? MenuFmt(multistrike.EffectiveIncrementPercent) + "%" : "--",
            "连续攻击伤害额外递增", "行值显示额外递增百分点",
            "公式：连续攻击伤害额外递增 = Σ「连续攻击伤害额外递增 N%」；有效递增% = 基础递增% ×（1 + 额外递增% ÷ 100）。",
            msEmpty, msContribs,
            flatSub: "见「连续攻击伤害递增」", percentSub: "基础递增 ×（1 + 额外递增% ÷ 100）");

        target[CalcAffixStatRow.MultistrikeCount] = MenuRow(
            CalcAffixStatRow.MultistrikeCount, "连续攻击计数",
            msAvailable ? MenuFmt(multistrike.MaxCount) : "--", msAvailable ? multistrike.MaxCount : 0,
            "最大连续攻击计数", msAvailable ? MenuFmt(multistrike.MaxCount) : "--",
            "ceil(几率 ÷ 100) + 1 + 连续攻击最大计数上限加成",
            "初始计数", msAvailable ? MenuFmt(multistrike.InitialCount) : "--",
            "最大计数倍率", msAvailable ? "×" + MenuFmt(multistrike.MaxCountFactor) : "--",
            "连续攻击计数", "行值显示最大连续攻击计数",
            "公式：连续攻击计数（最大）= ceil(连续攻击几率 ÷ 100) + 1 + Σ「+N 连续攻击最大计数上限」；初始计数默认 1 + 初始计数加成，夹到最大计数。",
            msEmpty, msContribs,
            flatSub: "默认 1 + 初始连续攻击计数加成（不超过最大计数）",
            percentSub: "计数达到最大时的伤害（递增 ×（MaxCount − 1））");

        double msDamagePct = msAvailable ? (multistrike.DamageMultiplier - 1.0) * 100.0 : 0;
        target[CalcAffixStatRow.MultistrikeDamage] = MenuRow(
            CalcAffixStatRow.MultistrikeDamage, "连续攻击增伤",
            msAvailable ? MenuSigned(msDamagePct) + "%" : "--", msDamagePct,
            "平均伤害倍数", msAvailable ? "×" + MenuFmt(multistrike.DamageMultiplier) : "--",
            "平均每轮攻击次数 × 平均计数伤害倍率（不提供频率倍率）",
            "平均每轮攻击次数", msAvailable ? MenuFmt(multistrike.AverageAttacksPerUse) + " 次" : "--",
            "连续攻击攻速", msAvailable ? MenuSigned(multistrike.AttackSpeedPercent) + "%" : "--",
            "连续攻击增伤", "行值 =（平均伤害倍数 − 1）× 100%",
            "公式：连续攻击增伤 =（连续攻击综合倍率 − 1）× 100%；综合倍率 = 平均每轮攻击次数 × 平均计数伤害倍率，已乘入核心每次击中伤害；连续攻击默认 +20% 攻击速度为普通提高，计入「每秒攻击速度」行，不再作为独立频率乘区。",
            msEmpty, msContribs,
            percentTotal: msAvailable ? multistrike.DamageMultiplier : 1, extraFactor: msAvailable ? multistrike.DamageMultiplier : 1,
            flatTotal: msAvailable ? 1 : 0,
            flatSub: "见「连续攻击几率」", percentSub: "连续攻击时默认 +20% 攻击速度（普通提高，计入「攻击速度加成」）");

        // 7) 冰结&麻痹 · 每层麻痹额外增伤 = 5% × 实际麻痹效果（100% + 麻痹效果净增益%）
        double paraEffectPercent = 100 + (stats.TryGetValue(CalcAffixStatRow.ParalysisEffect, out StatAffixResult? paraRow) ? paraRow.ResultValue : 0);
        double paraPerStack = ParalysisSnapshot.Build(isActive: true, stacks: 1, effectPercent: paraEffectPercent).PerStackPercent;
        IReadOnlyList<StatAffixContribution> paraContribs = stats.TryGetValue(CalcAffixStatRow.ParalysisEffect, out StatAffixResult? paraEffectRow)
            ? paraEffectRow.Contributions : Array.Empty<StatAffixContribution>();
        target[CalcAffixStatRow.ParalysisPerStackExtra] = MenuRow(
            CalcAffixStatRow.ParalysisPerStackExtra, "每层麻痹额外增伤", MenuFmt(paraPerStack) + "%", paraPerStack,
            "每层基础增伤", "5%", "游戏基础：每层麻痹使敌人受到的闪电伤害提高 5%",
            "实际麻痹效果", MenuFmt(paraEffectPercent) + "%",
            "每层麻痹额外增伤", MenuFmt(paraPerStack) + "%",
            "每层麻痹额外增伤", "5% × 实际麻痹效果% ÷ 100",
            "公式：每层麻痹额外增伤 = 5% ×（100% + 麻痹效果净增益%）÷ 100；麻痹总增伤 = 每层麻痹额外增伤 × 麻痹层数（仅闪电元素，见「麻痹效果」行与配置项「怪物是否被麻痹 / 层数」）。",
            "当前词缀列表中没有麻痹效果词缀（按基础 5% 计）。", paraContribs,
            flatSub: "100% + 麻痹效果净增益%",
            percentSub: "基础 5% 随实际麻痹效果放大");

        // 8) 其他 · 幻影数量（固定 + 概率期望）
        double phantomCount = phantoms.ExpectedPhantomCount;
        target[CalcAffixStatRow.PhantomCount] = MenuRow(
            CalcAffixStatRow.PhantomCount, "幻影数量",
            phantoms.IsPhantomSkill ? MenuFmt(phantomCount) : "0", phantoms.IsPhantomSkill ? phantomCount : 0,
            "固定幻影数量", MenuFmt(phantoms.DeterministicPhantomCount),
            phantoms.IsPhantomSkill ? "幻影数量来源（技能 / 辅助 / 词缀）固定提供部分" : "非影袭技能（不适用幻影）",
            "概率期望幻影数量", MenuFmt(phantoms.ExpectedProcPhantomCount),
            "期望幻影数量", MenuFmt(phantomCount) + " 个",
            "幻影数量", "仅影袭类技能适用",
            "公式：幻影数量 = 固定幻影数量 + Σ（概率来源 × 期望）；仅影袭类技能适用，非影袭技能为 0；单目标总倍率按第 1 个幻影 100%、其余每个 30% 折算。",
            "当前技能不是影袭技能或没有幻影数量来源。", Array.Empty<StatAffixContribution>(),
            flatSub: "概率触发来源按期望折算", percentSub: "固定 + 概率期望");

        // 9) 其他 · 每层蓄能额外伤害（2027-01-01 第四批，原未实现占位行）：地面技能「每消耗 1 地面蓄能，该次技能额外 +N% 伤害」
        //    按计算页「地面蓄能层数」行满层折算（每层% × 层数，同源加算单一额外乘区）；暗影之沼变体「额外 +N% 持续伤害（不对异常伤害生效）」
        //    仅作用于技能自身持续池，该行仅作展示说明。
        IReadOnlyList<StatAffixContribution> groundChargeContribs =
            stats.TryGetValue(CalcAffixStatRow.ExtraDamageBonus, out StatAffixResult? groundChargeExtraRow)
                ? groundChargeExtraRow.Contributions
                    .Where(c => string.Equals(c.CustomLabel, "地面蓄能", StringComparison.Ordinal))
                    .ToList()
                : Array.Empty<StatAffixContribution>();
        bool groundChargeDotOnly = groundChargeContribs.Count == 0;
        if (groundChargeDotOnly)
        {
            groundChargeContribs = skillInnate.ContributionsOf(SkillInnateEffect.DotExtraDamage);
        }

        double groundChargeTotal = groundChargeContribs.Sum(c => c.TotalValue);
        double groundChargeStacks = target.TryGetValue(CalcAffixStatRow.GroundChargeStackCap, out StatAffixResult? groundChargeStackRow)
            ? Math.Max(1, groundChargeStackRow.ResultValue)
            : stats.TryGetValue(CalcAffixStatRow.GroundChargeStackCap, out StatAffixResult? groundChargeStackFallback)
                ? Math.Max(1, groundChargeStackFallback.ResultValue)
                : 1;
        if (Math.Abs(groundChargeTotal) > 1e-9)
        {
            double groundChargePerStack = groundChargeTotal / groundChargeStacks;
            double groundChargeFactor = Math.Max(0.0, 1.0 + groundChargeTotal / 100.0);
            string perLabel = groundChargeDotOnly ? "每层持续伤害（不对异常伤害生效）" : "每层额外伤害";
            string descFormula = groundChargeDotOnly
                ? "技能自带「每消耗 1 层地面蓄能，沼泽地面每次移动时的加成获得额外效果：额外 +N% 持续伤害（不对异常伤害生效）」（暗影之沼）；启用「与深海共舞」基础特性 Lv.5 人造月亮时每层数值提高至 32%"
                : "技能自带「每消耗 1 地面蓄能，该次技能额外 +N% 伤害」或「每消耗 1 层地面蓄能，地面内的敌人额外 +N% 受到的该技能伤害」；启用「与深海共舞」基础特性 Lv.5 人造月亮时每层数值提高至 32%";
            string targetText = groundChargeDotOnly
                ? "仅作用于该技能自身持续伤害池（不作用于创伤 / 点燃 / 凋零异常伤害），已计入持续伤害秒伤"
                : "同时作用于直击与持续";
            target[CalcAffixStatRow.GroundChargePerStackExtra] = MenuRow(
                CalcAffixStatRow.GroundChargePerStackExtra, "每层蓄能额外伤害",
                MenuSigned(groundChargeTotal) + "%", groundChargeTotal,
                perLabel, MenuSigned(groundChargePerStack) + "%", descFormula,
                "满层地面蓄能层数", MenuFmt(groundChargeStacks) + " 层（计算页「地面蓄能层数」行）",
                "额外乘区", "×" + MenuFmt(groundChargeFactor) + "（= 1 + 每层 " + MenuSigned(groundChargePerStack) + "% × " + MenuFmt(groundChargeStacks) + " 层 ÷ 100）",
                "每层蓄能额外伤害", MenuSigned(groundChargeTotal) + "%（×" + MenuFmt(groundChargeFactor) + "）",
                "公式：每层蓄能额外伤害合计 = 技能描述每层 N%（启用「与深海共舞」基础特性 Lv.5 人造月亮时每层提高至 32%）× 计算页「地面蓄能层数」行满层层数（默认按满层计算，同源加算不叠乘），计入额外伤害乘区 ×(1 + 合计% ÷ 100) 并" + targetText + "；无该描述的技能显示 --。",
                "当前所选技能没有「每消耗 1 地面蓄能…额外伤害」描述。", groundChargeContribs,
                flatTotal: groundChargeStacks, percentTotal: groundChargeTotal, extraFactor: groundChargeFactor,
                flatSub: "满层地面蓄能层数（「地面蓄能层数」行）", percentSub: "×(1 + 合计% ÷ 100)");
        }
        else
        {
            target[CalcAffixStatRow.GroundChargePerStackExtra] = MenuRow(
                CalcAffixStatRow.GroundChargePerStackExtra, "每层蓄能额外伤害", "--", 0,
                "每层额外伤害", "--", "仅地面技能描述「每消耗 1 地面蓄能，该次技能额外 +N% 伤害」时生效",
                "满层地面蓄能层数", "--",
                "额外乘区", "×1",
                "每层蓄能额外伤害", "--",
                "公式：每层蓄能额外伤害合计 = 每层 N% × 计算页「地面蓄能层数」行满层层数，计入额外伤害乘区；无该描述的技能显示 --。",
                "当前所选技能没有「每消耗 1 地面蓄能…额外伤害」描述。", Array.Empty<StatAffixContribution>());
        }

        // 10) 未实现占位行
        target[CalcAffixStatRow.ElixirSkillDuration] = PlaceholderMenuRow(
            CalcAffixStatRow.ElixirSkillDuration, "灵药技能持续时间",
            "存在词缀「额外 ±N% 灵药技能效果持续时间」，尚未解析；后续按 (100% + 普通提高%) × 额外乘区 − 100% 实现。");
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

    /// <summary>估算武器固有基础点伤均值（供「砥砺锋刃」持双手武器时每 45 点基础伤害 +9% 暴击值折算）。</summary>
    /// <summary>
    /// 为崇高辅助（165 个）的条件行与属性行换算补齐基础上下文：从词缀片段与所选技能文本取
    /// 技能范围 / 移动速度 / 护甲 / 投射物与分裂数量 / 弹射与穿透次数 / 额外点燃层数等净增益。
    /// 口径与华贵一致：区间取上限、带层数按满层、无明确数值的条件按常驻。
    /// </summary>
    private static SupportEffectContext EnrichNobleSupportContext(
        SupportEffectContext ctx,
        BuildAffixList list,
        Skill? selectedSkill,
        string? selectedSkillText,
        AttackWeaponSnapshot? weapon,
        double groundChargeStacks,
        double comboPointTotal,
        int activeCurseSkillCount,
        BlessingSnapshot? blessings,
        HeroTraitEffects? traitEffects,
        IReadOnlyList<EffectiveSupport>? effectiveSupports = null)
    {
        const RegexOptions opts = RegexOptions.Compiled | RegexOptions.CultureInvariant;
        var pctRegex = new Regex(@"(?<sign>[+-])?\s*(?<n>\d+(?:\.\d+)?)\s*%", opts);
        var flatRegex = new Regex(@"(?<sign>[+-])?\s*(?<n>\d+(?:\.\d+)?)", opts);
        double skillRange = 100, moveSpeed = 0, armor = 0, projectileDelta = 0, splitDelta = 0, extraIgnite = 0;
        foreach (AffixStatCalculator.SegmentItem item in AffixStatCalculator.MaterializeSegments(list))
        {
            string s = item.Segment;
            int mult = item.Mult * item.StackScale;
            if (s.Contains("技能范围", StringComparison.Ordinal)
                && !s.Contains("范围技能造成", StringComparison.Ordinal)
                && !s.Contains("不受", StringComparison.Ordinal))
            {
                Match m = pctRegex.Match(s);
                if (m.Success) skillRange += Signed(m) * mult;
            }
            else if (s.Contains("移动速度", StringComparison.Ordinal))
            {
                Match m = pctRegex.Match(s);
                if (m.Success) moveSpeed += Signed(m) * mult;
            }
            else if (s.Contains("护甲值", StringComparison.Ordinal)
                && !s.Contains("护甲值提高", StringComparison.Ordinal))
            {
                Match m = flatRegex.Match(s);
                if (m.Success) armor += Signed(m) * mult;
            }
            else if (s.Contains("投射物数量", StringComparison.Ordinal)
                && !s.Contains("上限", StringComparison.Ordinal) && !s.Contains("固定", StringComparison.Ordinal)
                && !s.Contains("穿透", StringComparison.Ordinal) && !s.Contains("分裂", StringComparison.Ordinal))
            {
                Match m = flatRegex.Match(s);
                if (m.Success) projectileDelta += Signed(m) * mult;
            }
            else if (s.Contains("分裂数量", StringComparison.Ordinal))
            {
                Match m = flatRegex.Match(s);
                if (m.Success) splitDelta += Signed(m) * mult;
            }
            else if (s.Contains("额外施加", StringComparison.Ordinal) && s.Contains("点燃", StringComparison.Ordinal))
            {
                Match m = flatRegex.Match(s);
                if (m.Success) extraIgnite += Math.Abs(Signed(m)) * mult;
            }
        }

        int guideUpper = (int)Math.Round(AdditionalStatCalculator.CalculateGuideLayerUpperTotal(
            list, selectedSkillText, blessings, traitEffects));
        double rayCount = Math.Max(1, AdditionalStatCalculator.CalculateRayCount(list, selectedSkillText));
        double slashChance = AdditionalStatCalculator.CalculateSlashChanceTotal(list, selectedSkillText);
        if (effectiveSupports is not null)
        {
            foreach (EffectiveSupport entry in effectiveSupports)
            {
                if (entry.Support.EffectTextAt(Math.Max(1, entry.Level), entry.Tier, entry.RollRatios)
                    .Contains("被辅助技能必定斩击", StringComparison.Ordinal))
                {
                    slashChance = 100; // 专注斩：斩首（崇高）必定斩击 → 斩击形态数值行满值生效
                    break;
                }
            }
        }
        int bounce = 1, penetration = 1;
        if (!string.IsNullOrWhiteSpace(selectedSkillText))
        {
            Match bm = Regex.Match(selectedSkillText, @"弹射次数\s*(?<n>\d+)", opts);
            if (bm.Success) bounce = Math.Max(1, int.Parse(bm.Groups["n"].Value, CultureInfo.InvariantCulture));
            Match pm = Regex.Match(selectedSkillText, @"穿透次数\s*(?<n>\d+)", opts);
            if (pm.Success) penetration = Math.Max(1, int.Parse(pm.Groups["n"].Value, CultureInfo.InvariantCulture));
        }

        string weaponName = weapon?.WeaponName ?? string.Empty;
        bool isGun = weaponName.Contains("枪", StringComparison.Ordinal)
            || (!string.IsNullOrWhiteSpace(weaponName) && !weaponName.Contains("炮", StringComparison.Ordinal));
        bool isCannon = weaponName.Contains("炮", StringComparison.Ordinal);

        return ctx with
        {
            SkillRangePercent = skillRange,
            ProjectileCount = Math.Max(1, 1 + projectileDelta),
            SplitCount = Math.Max(1, 1 + splitDelta),
            RayCount = (int)Math.Round(rayCount),
            SlashChance = slashChance,
            ExtraIgniteStacks = Math.Max(1, (int)Math.Round(extraIgnite)),
            GroundChargeStacks = Math.Max(1, (int)Math.Round(groundChargeStacks)),
            ComboPoints = Math.Max(1, (int)Math.Round(comboPointTotal)),
            GuideLayerUpper = Math.Max(1, guideUpper),
            FocusValue = 100,
            BounceCount = bounce,
            PenetrationCount = penetration,
            SummonArmor = Math.Max(0, armor),
            IsUsingGun = isGun,
            IsUsingCannon = isCannon,
            IsEliteEnemy = true,
            CursesOnSelf = activeCurseSkillCount,
            MovementSpeedPercent = moveSpeed,
        };
    }

    private static double Signed(Match m)
    {
        double v = double.Parse(m.Groups["n"].Value, NumberStyles.Float, CultureInfo.InvariantCulture);
        return m.Groups["sign"].Value == "-" ? -v : v;
    }

    private static double EstimateWeaponBaseMean(AttackWeaponSnapshot? weapon)
    {
        if (weapon is null) return 0;
        double sum = 0;
        foreach (string text in weapon.InherentTexts)
        {
            System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(
                text, @"(\d+(?:\.\d+)?)\s*[-~–—]\s*(\d+(?:\.\d+)?)\s*物理伤害");
            if (!m.Success) continue;
            double lo = double.Parse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture);
            double hi = double.Parse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture);
            sum += (lo + hi) / 2.0;
        }
        return sum;
    }
}
