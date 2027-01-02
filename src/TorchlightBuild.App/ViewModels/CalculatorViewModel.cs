using System.Collections.Concurrent;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Export;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using TorchlightBuild.Core.Summons;
using TorchlightBuild.Core.Talents;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 「计算」页：左半边为「计算」层级树（计算 → 22 个常驻/场景分类（核心 / 攻击 / 法术 / 持续 / … / 免疫）与「贯注」分类 → 各计算项，配置基线见 docs/计算页设计.md），
/// 右半边为汇总各来源页签物品词缀的三级可折叠列表（来源页签 → 实际物品 → 物品上的词条）。
/// 各分类计算行已关联词缀列表中的相关词缀并计算数值，点击任意行可查看影响该行的词缀来源明细；
/// 持续 25 行已接入（含时空流逝·特性增伤）；其他 7 行（光环效果 / 魔力封印补偿 / 技能效果持续时间 / 冷却回复速度 / 投射物数量 / 冰结效果 / 冰结值）已接入计算。
/// 核心「秒伤」= Σ 各元素 [ 基础点伤 × 速度 × 普通增伤乘区 × 额外乘区 × 承伤系数 × 冰结增伤（仅冰霜，配置项勾选「怪物是否被冰结」时生效）× 暴击期望 ] × 霰弹有效命中倍率（投射物技能选「所有投射物」时按衰减折算，见 <see cref="DpsCalculator"/> 与 <see cref="SkillShotProfileResolver"/>）。
/// </summary>
public sealed class CalculatorViewModel : ObservableObject, IDisposable
{
    private const string LifeAccentHex = "#E5484D";
    private const string ShieldAccentHex = "#4CC2FF";
    private const string ManaAccentHex = "#7C8CFF";
    private const string DpsAccentHex = "#F27A4A";
    private const string MoveSpeedToolTip = "移动速度 = 基础 6.5 米/秒 ×（1 + 移动速度提高%）× 额外乘区；行值显示为「移动速度最终百分比（米/秒）」：百分比 = 最终速度 ÷ 6.5 × 100% − 100%（0% 即基础速度 6.5 米/秒，正数为加速、负数为减速）";

    private readonly BuildState _state;
    public SageTraitPanelViewModel SagePanel { get; }

    /// <summary>「英雄特性配置」卡片（原「配置项」页的英雄独立变量：神赐 / 枪3 手动热量 / 神域 / 渎神 / 高歌；后续英雄特性配置统一登记于此）。</summary>
    public HeroTraitConfigViewModel HeroTraitConfig { get; }
    private readonly CalculatorStatValueViewModel _lifeStat;
    private readonly CalculatorStatValueViewModel _shieldStat;
    private readonly CalculatorStatValueViewModel _manaStat;
    private readonly CalculatorStatValueViewModel[] _resistanceStats;
    private readonly string[] _resistanceTipNames;
    private LifeCalculationResult? _lastLife;
    private ShieldCalculationResult? _lastShield;
    private ManaCalculationResult? _lastMana;
    private ResistanceCalculationResult? _lastResistances;
    private SurvivalValueResult? _lastSurvivalValue;
    private DpsResult? _lastDps;
    private double _flameFocusDotDps;
    private BurstSkillCalculationResult? _lastBurst;
    private const string HitDamageGenericToolTip = "每次击中伤害 = 基础点伤 × 全部每击适配倍率（普通增伤、额外乘区、承伤系数、暴击期望、技能等级、幻影、冰结 / 麻痹、霰弹有效命中倍率、连续攻击综合倍率等），不含每秒频率与恶化秒伤；每秒击中伤害 = 每次击中伤害 × 每秒频率（连续攻击 +20% 攻速以普通提高计入「攻击速度加成」）；未选择技能或召唤物模式显示 --";
    private SeethingSpiritCalculationResult? _lastSeething;
    private RangerOfGloryCalculationResult? _lastRanger;
    private LethalFlashCalculationResult? _lastLethalFlash;
    private ZealotOfWarCalculationResult? _lastZealot;
    private MultistrikeResult? _lastMultistrike;
    private WindStalkerCalculationResult? _lastWindStalker;
    private bool _isDetailOpen;
    private string _detailTitle = string.Empty;
    private Brush _detailAccentBrush = new SolidColorBrush(Colors.Transparent);
    private string _detailBaseLabel = string.Empty;
    private string _detailBaseValueText = string.Empty;
    private string _detailBaseFormulaText = string.Empty;
    private string _detailFlatLabel = "基础值合计";
    private string _detailFlatSubText = "所有固定值相加";
    private string _detailFlatTotalText = string.Empty;
    private string _detailPercentLabel = "百分比合计";
    private string _detailPercentSubText = "所有百分比相加";
    private string _detailPercentTotalText = string.Empty;
    private string _detailResultLabel = string.Empty;
    private string _detailResultText = string.Empty;
    private string _detailResultSubText = "四舍五入取整";
    private string _detailEmptyHint = string.Empty;
    private IReadOnlyList<AffixContributionDetailViewModel> _detailContributions = Array.Empty<AffixContributionDetailViewModel>();
    private IReadOnlyList<DetailContributionGroupViewModel> _detailContributionGroups = Array.Empty<DetailContributionGroupViewModel>();
    private IReadOnlyList<DpsElementRowViewModel> _dpsElementRows = Array.Empty<DpsElementRowViewModel>();
    private BuildAffixList _affixList = BuildAffixList.Empty;
    private IReadOnlyList<AffixTabViewModel> _tabs = Array.Empty<AffixTabViewModel>();
    private string _summaryText = string.Empty;
    private bool _isCalcRootExpanded = true;
    private readonly CalculatorStatValueViewModel _dpsStat;
    private readonly CalculatorStatValueViewModel _dotDpsStat;
    private readonly CalculatorStatGroupViewModel _coreGroup;
    private readonly CalculatorStatGroupViewModel _buffGroup;
    private readonly CalculatorStatGroupViewModel _focusGroup;
    private readonly IReadOnlyList<CalculatorStatGroupViewModel> _normalCalculationGroups;
    private readonly CalculatorStatValueViewModel[] _coreStatItems;
    private readonly CalculatorStatValueViewModel _witherDamageStat;
    private readonly CalculatorStatValueViewModel _igniteDamageStat;
    private readonly CalculatorStatValueViewModel _traumaDamageStat;
    private readonly CalculatorStatValueViewModel _attackSpeedStat;
    private readonly CalculatorStatValueViewModel _attackCritChanceStat;
    private readonly CalculatorStatValueViewModel _attackCritDamageStat;
    private readonly CalculatorStatValueViewModel _spellCritChanceStat;
    private readonly CalculatorStatValueViewModel _spellCritDamageStat;
    private readonly CalculatorStatValueViewModel[] _attackBaseFlatStats;
    private readonly CalculatorStatValueViewModel[] _spellBaseFlatStats;
    private readonly CalculatorStatValueViewModel[] _dotBaseFlatStats;
    private readonly CalculatorStatGroupViewModel _attackGroup;
    private readonly CalculatorStatGroupViewModel _spellGroup;
    private readonly CalculatorStatGroupViewModel _dotGroup;
    private readonly IReadOnlyList<CalculatorStatValueViewModel> _attackGroupItems;
    private readonly IReadOnlyList<CalculatorStatValueViewModel> _spellGroupItems;
    private readonly IReadOnlyList<CalculatorStatValueViewModel> _dotGroupItems;
    /// <summary>持续菜单 8 行基础点伤（顺序与菜单一致：五系持续伤害 + 基础创伤 / 点燃 / 凋零伤害）。</summary>
    private static readonly CalcAffixStatRow[] DotBaseFlatRows =
    {
        CalcAffixStatRow.DotPhysicalFlat, CalcAffixStatRow.DotFireFlat, CalcAffixStatRow.DotColdFlat,
        CalcAffixStatRow.DotLightningFlat, CalcAffixStatRow.DotErosionFlat,
        CalcAffixStatRow.DotTraumaFlat, CalcAffixStatRow.DotIgniteFlat, CalcAffixStatRow.DotWitherFlat,
    };
    private static readonly DetailStatKind[] AttackBaseFlatKinds =
    {
        DetailStatKind.BasePhysicalDamage, DetailStatKind.BaseFireDamage, DetailStatKind.BaseColdDamage,
        DetailStatKind.BaseLightningDamage, DetailStatKind.BaseErosionDamage,
    };

    private static readonly DetailStatKind[] SpellBaseFlatKinds =
    {
        DetailStatKind.SpellBasePhysicalDamage, DetailStatKind.SpellBaseFireDamage, DetailStatKind.SpellBaseColdDamage,
        DetailStatKind.SpellBaseLightningDamage, DetailStatKind.SpellBaseErosionDamage,
    };

    private static readonly DetailStatKind[] SummonStatKinds =
    {
        DetailStatKind.SummonBaseFlat, DetailStatKind.SummonSkillMultiplier, DetailStatKind.SummonSpeed,
        DetailStatKind.SummonDamageBonus, DetailStatKind.SummonExtraDamageBonus, DetailStatKind.SummonCritChance,
        DetailStatKind.SummonCritDamage, DetailStatKind.SummonCount, DetailStatKind.SummonDps,
    };
    private BasicFlatDamageResult? _lastBasicFlatDamage;
    private BasicFlatDamageResult? _lastBasicFlatAttack;
    private BasicFlatDamageResult? _lastBasicFlatSpell;
    private MonsterMitigationResult? _lastMonsterMitigation;
    private readonly CalculatorStatValueViewModel _monsterArmorReductionStat;
    private readonly CalculatorStatValueViewModel _monsterResistanceStat;
    private BuildAffixList _lastAffixList = BuildAffixList.Empty;
    /// <summary>最近一次计算得到的「法术迸发层数上限」（技能模式「迸发」可选性判定：不为 0 才可选）。</summary>
    private double _lastSpellBurstCapStacks;
    private readonly List<CalculatorStatValueViewModel> _burstStats = new();
    private readonly List<CalculatorStatValueViewModel> _seethingStats = new();
    private readonly List<CalculatorStatValueViewModel> _rangerStats = new();
    private readonly List<CalculatorStatValueViewModel> _lethalFlashStats = new();
    private readonly List<CalculatorStatValueViewModel> _zealotStats = new();
    private readonly List<CalculatorStatValueViewModel> _windStalkerStats = new();
    private readonly List<CalculatorStatValueViewModel> _wisdomStats = new();
    private CalculatorStatValueViewModel? _multistrikeStat;
    private IReadOnlyList<CalculatorStatValueViewModel> _heroAlgorithmStats = Array.Empty<CalculatorStatValueViewModel>();
    private readonly Dictionary<DetailStatKind, CalculatorStatValueViewModel> _linkedStatVms = new();
    private IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> _statResults = new Dictionary<CalcAffixStatRow, StatAffixResult>();

    private static readonly IReadOnlyDictionary<DetailStatKind, CalcAffixStatRow> LinkedCalcRowMap = new Dictionary<DetailStatKind, CalcAffixStatRow>
    {
        [DetailStatKind.MoveSpeed] = CalcAffixStatRow.MoveSpeed,
        [DetailStatKind.SkillRange] = CalcAffixStatRow.SkillRange,
        [DetailStatKind.Armor] = CalcAffixStatRow.Armor,
        [DetailStatKind.Evasion] = CalcAffixStatRow.Evasion,
        [DetailStatKind.Block] = CalcAffixStatRow.Block,
        [DetailStatKind.DamageReduction] = CalcAffixStatRow.DamageReduction,
        [DetailStatKind.HitDamageReduction] = CalcAffixStatRow.HitDamageReduction,
        [DetailStatKind.DotDamageReduction] = CalcAffixStatRow.DotDamageReduction,
        [DetailStatKind.LifeRegenPerSecond] = CalcAffixStatRow.LifeRegenPerSecond,
        [DetailStatKind.ManaRegenPerSecond] = CalcAffixStatRow.ManaRegenPerSecond,
        [DetailStatKind.ShieldRegenPerSecond] = CalcAffixStatRow.ShieldRegenPerSecond,
        [DetailStatKind.WitherDamage] = CalcAffixStatRow.WitherDamage,
        [DetailStatKind.IgniteDamage] = CalcAffixStatRow.IgniteDamage,
        [DetailStatKind.TraumaDamage] = CalcAffixStatRow.TraumaDamage,
        [DetailStatKind.Strength] = CalcAffixStatRow.Strength,
        [DetailStatKind.Intelligence] = CalcAffixStatRow.Intelligence,
        [DetailStatKind.Dexterity] = CalcAffixStatRow.Dexterity,
        [DetailStatKind.DamageBonus] = CalcAffixStatRow.DamageBonus,
        [DetailStatKind.ExtraDamageBonus] = CalcAffixStatRow.ExtraDamageBonus,
        [DetailStatKind.DoubleDamageChance] = CalcAffixStatRow.DoubleDamageChance,
        [DetailStatKind.CastsPerSecond] = CalcAffixStatRow.CastsPerSecond,
        [DetailStatKind.CastSpeedBonus] = CalcAffixStatRow.CastSpeedBonus,
        [DetailStatKind.ExtraCastSpeedBonus] = CalcAffixStatRow.ExtraCastSpeedBonus,
        [DetailStatKind.SpellCritChance] = CalcAffixStatRow.SpellCritChance,
        [DetailStatKind.SpellCritDamage] = CalcAffixStatRow.SpellCritDamage,
        [DetailStatKind.AttackSpeed] = CalcAffixStatRow.AttackSpeed,
        [DetailStatKind.AttackCritChance] = CalcAffixStatRow.AttackCritChance,
        [DetailStatKind.AttackCritDamage] = CalcAffixStatRow.AttackCritDamage,
        [DetailStatKind.AuraEffect] = CalcAffixStatRow.AuraEffect,
        [DetailStatKind.ManaSealCompensation] = CalcAffixStatRow.ManaSealCompensation,
        [DetailStatKind.SkillEffectDuration] = CalcAffixStatRow.SkillEffectDuration,
        [DetailStatKind.CooldownRecoverySpeed] = CalcAffixStatRow.CooldownRecoverySpeed,
        [DetailStatKind.DivineGiftCooldownRecoverySpeed] = CalcAffixStatRow.DivineGiftCooldownRecoverySpeed,
        [DetailStatKind.ProjectileCount] = CalcAffixStatRow.ProjectileCount,
        [DetailStatKind.ProjectileSpeed] = CalcAffixStatRow.ProjectileSpeed,
        [DetailStatKind.ProjectilePenetration] = CalcAffixStatRow.ProjectilePenetration,
        [DetailStatKind.ProjectileBounce] = CalcAffixStatRow.ProjectileBounce,
        [DetailStatKind.RayCount] = CalcAffixStatRow.RayCount,
        [DetailStatKind.TangleCount] = CalcAffixStatRow.TangleCount,
        [DetailStatKind.FrostbiteEffect] = CalcAffixStatRow.FrostbiteEffect,
        [DetailStatKind.FrostbiteValue] = CalcAffixStatRow.FrostbiteValue,
        [DetailStatKind.ParalysisEffect] = CalcAffixStatRow.ParalysisEffect,
        [DetailStatKind.WarcryCooldownRecoverySpeed] = CalcAffixStatRow.WarcryCooldownRecoverySpeed,
        [DetailStatKind.WarcryEffect] = CalcAffixStatRow.WarcryEffect,
        [DetailStatKind.WarcryMinEnemyCount] = CalcAffixStatRow.WarcryMinEnemyCount,
        [DetailStatKind.ImmuneFrostbite] = CalcAffixStatRow.ImmuneFrostbite,
        [DetailStatKind.ImmuneFreeze] = CalcAffixStatRow.ImmuneFreeze,
        [DetailStatKind.ImmuneStun] = CalcAffixStatRow.ImmuneStun,
        [DetailStatKind.ImmuneKnockback] = CalcAffixStatRow.ImmuneKnockback,
        [DetailStatKind.ImmuneWeakness] = CalcAffixStatRow.ImmuneWeakness,
        [DetailStatKind.ImmuneSlow] = CalcAffixStatRow.ImmuneSlow,
        [DetailStatKind.ImmuneTaunt] = CalcAffixStatRow.ImmuneTaunt,
        [DetailStatKind.ImmuneBlind] = CalcAffixStatRow.ImmuneBlind,
        [DetailStatKind.ImmuneIgnite] = CalcAffixStatRow.ImmuneIgnite,
        [DetailStatKind.ImmuneParalysis] = CalcAffixStatRow.ImmuneParalysis,
        [DetailStatKind.ImmuneWither] = CalcAffixStatRow.ImmuneWither,
        [DetailStatKind.ImmuneTrauma] = CalcAffixStatRow.ImmuneTrauma,
        [DetailStatKind.ImmuneCurse] = CalcAffixStatRow.ImmuneCurse,
        [DetailStatKind.SpiritSourceEffect] = CalcAffixStatRow.SpiritSourceEffect,
        [DetailStatKind.ChannelSpeed] = CalcAffixStatRow.ChannelSpeed,
        [DetailStatKind.OmenAccumulationEfficiency] = CalcAffixStatRow.OmenAccumulationEfficiency,
        [DetailStatKind.DeteriorationChance] = CalcAffixStatRow.DeteriorationChance,
        [DetailStatKind.DeteriorationDamage] = CalcAffixStatRow.DeteriorationDamage,
        [DetailStatKind.DeteriorationDuration] = CalcAffixStatRow.DeteriorationDuration,
        [DetailStatKind.DeteriorationDps] = CalcAffixStatRow.DeteriorationDps,
        [DetailStatKind.KnockbackDistance] = CalcAffixStatRow.KnockbackDistance,
        [DetailStatKind.BreakChargeRecoverySpeed] = CalcAffixStatRow.BreakChargeRecoverySpeed,
        [DetailStatKind.SlashChance] = CalcAffixStatRow.SlashChance,
        [DetailStatKind.ComboPoint] = CalcAffixStatRow.ComboPoint,
        [DetailStatKind.ComboFinisherAmp] = CalcAffixStatRow.ComboFinisherAmp,
        [DetailStatKind.CurseEffect] = CalcAffixStatRow.CurseEffect,
        [DetailStatKind.ElixirChargeProgressPerSecond] = CalcAffixStatRow.ElixirChargeProgressPerSecond,
        [DetailStatKind.ManaDamagePriority] = CalcAffixStatRow.ManaDamagePriority,
        [DetailStatKind.DominancePerSecond] = CalcAffixStatRow.DominancePerSecond,
        [DetailStatKind.EnhancedSkillChance] = CalcAffixStatRow.EnhancedSkillChance,
        [DetailStatKind.UltimateSkillCooldownRecoverySpeed] = CalcAffixStatRow.UltimateSkillCooldownRecoverySpeed,
        [DetailStatKind.UltimateSkillDamage] = CalcAffixStatRow.UltimateSkillDamage,
        [DetailStatKind.UltimateSkillAilmentDamage] = CalcAffixStatRow.UltimateSkillAilmentDamage,
        [DetailStatKind.DeflectionCap] = CalcAffixStatRow.DeflectionCap,
        [DetailStatKind.FortitudeCap] = CalcAffixStatRow.FortitudeCap,
        [DetailStatKind.DamageTransferToSummon] = CalcAffixStatRow.DamageTransferToSummon,
        [DetailStatKind.MagusMaxCount] = CalcAffixStatRow.MagusMaxCount,
        [DetailStatKind.BombardmentWaves] = CalcAffixStatRow.BombardmentWaves,
        [DetailStatKind.ChargePointCap] = CalcAffixStatRow.ChargePointCap,
        [DetailStatKind.DamageBuffer] = CalcAffixStatRow.DamageBuffer,
        [DetailStatKind.AvoidDamageChance] = CalcAffixStatRow.AvoidDamageChance,
        [DetailStatKind.CritDamageReduction] = CalcAffixStatRow.CritDamageReduction,
        [DetailStatKind.MarkEffect] = CalcAffixStatRow.MarkEffect,
        [DetailStatKind.ElixirSkillEffect] = CalcAffixStatRow.ElixirSkillEffect,
        [DetailStatKind.ProjectileSplitCount] = CalcAffixStatRow.ProjectileSplitCount,
        [DetailStatKind.CoreSpellExtraCastChance] = CalcAffixStatRow.CoreSpellExtraCastChance,
        [DetailStatKind.GuideLayerUpper] = CalcAffixStatRow.GuideLayerUpper,
        [DetailStatKind.GuideLayerLower] = CalcAffixStatRow.GuideLayerLower,
        [DetailStatKind.SpellBurstChargeSpeed] = CalcAffixStatRow.SpellBurstChargeSpeed,
        [DetailStatKind.DotPhysicalFlat] = CalcAffixStatRow.DotPhysicalFlat,
        [DetailStatKind.DotFireFlat] = CalcAffixStatRow.DotFireFlat,
        [DetailStatKind.DotColdFlat] = CalcAffixStatRow.DotColdFlat,
        [DetailStatKind.DotLightningFlat] = CalcAffixStatRow.DotLightningFlat,
        [DetailStatKind.DotErosionFlat] = CalcAffixStatRow.DotErosionFlat,
        [DetailStatKind.DotTraumaFlat] = CalcAffixStatRow.DotTraumaFlat,
        [DetailStatKind.DotIgniteFlat] = CalcAffixStatRow.DotIgniteFlat,
        [DetailStatKind.DotWitherFlat] = CalcAffixStatRow.DotWitherFlat,
        [DetailStatKind.DotTotalFlat] = CalcAffixStatRow.DotTotalFlat,
        [DetailStatKind.DotAggravationPerSecond] = CalcAffixStatRow.DotAggravationPerSecond,
        [DetailStatKind.DotAggravationEffect] = CalcAffixStatRow.DotAggravationEffect,
        [DetailStatKind.DotExtraAggravationEffect] = CalcAffixStatRow.DotExtraAggravationEffect,
        [DetailStatKind.DotAggravationExtraDamage] = CalcAffixStatRow.DotAggravationExtraDamage,
        [DetailStatKind.DotBaseReapSecondsPerSecond] = CalcAffixStatRow.DotBaseReapSecondsPerSecond,
        [DetailStatKind.DotReapTime] = CalcAffixStatRow.DotReapTime,
        [DetailStatKind.DotReapCooldownRecovery] = CalcAffixStatRow.DotReapCooldownRecovery,
        [DetailStatKind.DotReapCoefficient] = CalcAffixStatRow.DotReapCoefficient,
        [DetailStatKind.DotTraumaStackCap] = CalcAffixStatRow.DotTraumaStackCap,
        [DetailStatKind.DotIgniteStackCap] = CalcAffixStatRow.DotIgniteStackCap,
        [DetailStatKind.DotWitherStackCap] = CalcAffixStatRow.DotWitherStackCap,
        [DetailStatKind.DotIgniteDuration] = CalcAffixStatRow.DotIgniteDuration,
        [DetailStatKind.DotTraumaDuration] = CalcAffixStatRow.DotTraumaDuration,
        [DetailStatKind.DotWitherDuration] = CalcAffixStatRow.DotWitherDuration,
        [DetailStatKind.DotAilmentDuration] = CalcAffixStatRow.DotAilmentDuration,
        [DetailStatKind.GroundChargeRecoverySpeed] = CalcAffixStatRow.GroundChargeRecoverySpeed,
        [DetailStatKind.GroundChargeStackCap] = CalcAffixStatRow.GroundChargeStackCap,
        [DetailStatKind.DotDamageBonus] = CalcAffixStatRow.DotDamageBonus,
        [DetailStatKind.DotElementDamageBonus] = CalcAffixStatRow.DotElementDamageBonus,
        [DetailStatKind.DotExtraDamageBonus] = CalcAffixStatRow.DotExtraDamageBonus,
        [DetailStatKind.SpacetimeElapseBonus] = CalcAffixStatRow.SpacetimeElapseBonus,
        [DetailStatKind.IgniteChance] = CalcAffixStatRow.IgniteChance,
        [DetailStatKind.BleedChance] = CalcAffixStatRow.BleedChance,
        [DetailStatKind.WitherChance] = CalcAffixStatRow.WitherChance,
        [DetailStatKind.ContinuousDps] = CalcAffixStatRow.ContinuousDps,
        [DetailStatKind.SummonBaseFlat] = CalcAffixStatRow.SummonBaseFlat,
        [DetailStatKind.SummonSkillMultiplier] = CalcAffixStatRow.SummonSkillMultiplier,
        [DetailStatKind.SummonSpeed] = CalcAffixStatRow.SummonSpeed,
        [DetailStatKind.SummonDamageBonus] = CalcAffixStatRow.SummonDamageBonus,
        [DetailStatKind.SummonExtraDamageBonus] = CalcAffixStatRow.SummonExtraDamageBonus,
        [DetailStatKind.SummonCritChance] = CalcAffixStatRow.SummonCritChance,
        [DetailStatKind.SummonCritDamage] = CalcAffixStatRow.SummonCritDamage,
        [DetailStatKind.SummonCount] = CalcAffixStatRow.SummonCount,
        [DetailStatKind.SummonDps] = CalcAffixStatRow.SummonDps,
        [DetailStatKind.SummonMaxLife] = CalcAffixStatRow.SummonMaxLife,
        [DetailStatKind.SummonMoveSpeed] = CalcAffixStatRow.SummonMoveSpeed,
        [DetailStatKind.SummonSkillRange] = CalcAffixStatRow.SummonSkillRange,
        [DetailStatKind.MagusInitialGrowth] = CalcAffixStatRow.MagusInitialGrowth,
        [DetailStatKind.BurstSkillLevel] = CalcAffixStatRow.BurstSkillLevel,
        [DetailStatKind.BurstDamage] = CalcAffixStatRow.BurstDamage,
        [DetailStatKind.BurstCooldown] = CalcAffixStatRow.BurstCooldown,
        [DetailStatKind.BurstTriggerRate] = CalcAffixStatRow.BurstTriggerRate,
        [DetailStatKind.BurstDps] = CalcAffixStatRow.BurstDps,
        [DetailStatKind.BurstArea] = CalcAffixStatRow.BurstArea,
        [DetailStatKind.BurstRageFlow] = CalcAffixStatRow.BurstRageFlow,
        [DetailStatKind.SeethingPlayerDps] = CalcAffixStatRow.SeethingPlayerDps,
        [DetailStatKind.SeethingSpiritDps] = CalcAffixStatRow.SeethingSpiritDps,
        [DetailStatKind.SeethingTotalDps] = CalcAffixStatRow.SeethingTotalDps,
        [DetailStatKind.SeethingSpiritUptime] = CalcAffixStatRow.SeethingSpiritUptime,
        [DetailStatKind.SeethingSpiritAttackSpeed] = CalcAffixStatRow.SeethingSpiritAttackSpeed,
        [DetailStatKind.SeethingRageFlow] = CalcAffixStatRow.SeethingRageFlow,
        [DetailStatKind.RangerFinalDps] = CalcAffixStatRow.RangerFinalDps,
        [DetailStatKind.RangerDamageMultiplier] = CalcAffixStatRow.RangerDamageMultiplier,
        [DetailStatKind.RangerSpecialAmmoChance] = CalcAffixStatRow.RangerSpecialAmmoChance,
        [DetailStatKind.RangerMagicShotUptime] = CalcAffixStatRow.RangerMagicShotUptime,
        [DetailStatKind.RangerReloadTime] = CalcAffixStatRow.RangerReloadTime,
        [DetailStatKind.RangerFireUptime] = CalcAffixStatRow.RangerFireUptime,
        [DetailStatKind.RangerSpecialAmmoPerShot] = CalcAffixStatRow.RangerSpecialAmmoPerShot,
        [DetailStatKind.RangerRevival] = CalcAffixStatRow.RangerRevival,
        [DetailStatKind.LethalFlashFinalDps] = CalcAffixStatRow.LethalFlashFinalDps,
        [DetailStatKind.LethalFlashDamageMultiplier] = CalcAffixStatRow.LethalFlashDamageMultiplier,
        [DetailStatKind.LethalFlashReloadTime] = CalcAffixStatRow.LethalFlashReloadTime,
        [DetailStatKind.LethalFlashReloadCount] = CalcAffixStatRow.LethalFlashReloadCount,
        [DetailStatKind.LethalFlashFireUptime] = CalcAffixStatRow.LethalFlashFireUptime,
        [DetailStatKind.LethalFlashProjectileSpeed] = CalcAffixStatRow.LethalFlashProjectileSpeed,
        [DetailStatKind.LethalFlashDefense] = CalcAffixStatRow.LethalFlashDefense,
        [DetailStatKind.LethalFlashRevival] = CalcAffixStatRow.LethalFlashRevival,
        [DetailStatKind.ZealotFinalDps] = CalcAffixStatRow.ZealotFinalDps,
        [DetailStatKind.ZealotDamageMultiplier] = CalcAffixStatRow.ZealotDamageMultiplier,
        [DetailStatKind.ZealotMagazineCapacity] = CalcAffixStatRow.ZealotMagazineCapacity,
        [DetailStatKind.ZealotHeat] = CalcAffixStatRow.ZealotHeat,
        [DetailStatKind.ZealotFireUptime] = CalcAffixStatRow.ZealotFireUptime,
        [DetailStatKind.ZealotKnockback] = CalcAffixStatRow.ZealotKnockback,
        [DetailStatKind.ZealotRevival] = CalcAffixStatRow.ZealotRevival,
        [DetailStatKind.Multistrike] = CalcAffixStatRow.Multistrike,
        [DetailStatKind.WindStalkerFinalDps] = CalcAffixStatRow.WindStalkerFinalDps,
        [DetailStatKind.WindStalkerDamageMultiplier] = CalcAffixStatRow.WindStalkerDamageMultiplier,
        [DetailStatKind.WindStalkerStalker] = CalcAffixStatRow.WindStalkerStalker,
        [DetailStatKind.WindStalkerMerry] = CalcAffixStatRow.WindStalkerMerry,
        [DetailStatKind.WindStalkerEye] = CalcAffixStatRow.WindStalkerEye,
        [DetailStatKind.WindStalkerClaw] = CalcAffixStatRow.WindStalkerClaw,
        [DetailStatKind.WindStalkerRevival] = CalcAffixStatRow.WindStalkerRevival,
        [DetailStatKind.BuffChargePoints] = CalcAffixStatRow.BuffChargePoints,
        [DetailStatKind.BuffDuration] = CalcAffixStatRow.BuffDuration,
        [DetailStatKind.BuffCooldown] = CalcAffixStatRow.BuffCooldown,
        [DetailStatKind.BuffLifeRegenPerSecond] = CalcAffixStatRow.BuffLifeRegenPerSecond,
        [DetailStatKind.BuffManaRegenPerSecond] = CalcAffixStatRow.BuffManaRegenPerSecond,
        // 2027-01-01 菜单重构新增行
        [DetailStatKind.HitDamage] = CalcAffixStatRow.HitDamage,
        [DetailStatKind.ArmorPenetration] = CalcAffixStatRow.ArmorPenetration,
        [DetailStatKind.ResistancePenetration] = CalcAffixStatRow.ResistancePenetration,
        [DetailStatKind.MonsterResistancePenetration] = CalcAffixStatRow.ResistancePenetration,
        [DetailStatKind.AttackSpeedBonus] = CalcAffixStatRow.AttackSpeedBonus,
        [DetailStatKind.ExtraAttackSpeedBonus] = CalcAffixStatRow.ExtraAttackSpeedBonus,
        [DetailStatKind.AttackBaseCritValue] = CalcAffixStatRow.AttackBaseCritValue,
        [DetailStatKind.SpellBaseCritValue] = CalcAffixStatRow.SpellBaseCritValue,
        [DetailStatKind.SpellBurstCapStacks] = CalcAffixStatRow.SpellBurstCapStacks,
        [DetailStatKind.SpellBurstExtraDamage] = CalcAffixStatRow.SpellBurstExtraDamage,
        [DetailStatKind.TangleAttachCount] = CalcAffixStatRow.TangleAttachCount,
        [DetailStatKind.TangleMaxCount] = CalcAffixStatRow.TangleMaxCount,
        [DetailStatKind.TangleExtraDamage] = CalcAffixStatRow.TangleExtraDamage,
        [DetailStatKind.MultistrikeChance] = CalcAffixStatRow.MultistrikeChance,
        [DetailStatKind.MultistrikeDamageIncrement] = CalcAffixStatRow.MultistrikeDamageIncrement,
        [DetailStatKind.MultistrikeExtraIncrement] = CalcAffixStatRow.MultistrikeExtraIncrement,
        [DetailStatKind.MultistrikeCount] = CalcAffixStatRow.MultistrikeCount,
        [DetailStatKind.MultistrikeDamage] = CalcAffixStatRow.MultistrikeDamage,
        [DetailStatKind.ParalysisPerStackExtra] = CalcAffixStatRow.ParalysisPerStackExtra,
        [DetailStatKind.PhantomCount] = CalcAffixStatRow.PhantomCount,
        [DetailStatKind.GroundChargePerStackExtra] = CalcAffixStatRow.GroundChargePerStackExtra,
        [DetailStatKind.ElixirSkillDuration] = CalcAffixStatRow.ElixirSkillDuration,
        // 2027-01-02「贯注」菜单 5 行
        [DetailStatKind.FocusChannelSpeedSum] = CalcAffixStatRow.FocusChannelSpeedSum,
        [DetailStatKind.FocusExtraChannelSpeedFactor] = CalcAffixStatRow.FocusExtraChannelSpeedFactor,
        [DetailStatKind.FocusExtraTriggerChance] = CalcAffixStatRow.FocusExtraTriggerChance,
        [DetailStatKind.FocusChargePerGain] = CalcAffixStatRow.FocusChargePerGain,
        [DetailStatKind.FocusTriggersPerSecond] = CalcAffixStatRow.FocusTriggersPerSecond,
    };
    private IReadOnlyList<CalculatorSkillOptionViewModel> _skillOptions = Array.Empty<CalculatorSkillOptionViewModel>();
    private CalculatorSkillOptionViewModel? _selectedSkill;
    private CalcModeOption _selectedCalcMode = CalcModeOption.Hit;
    private IReadOnlyList<CalcModeOption> _calcModeOptions = CalcModeOption.DefaultOptions;
    private SkillModeOption _selectedSkillMode = SkillModeOption.OneProjectileOption;
    private IReadOnlyList<SkillModeOption> _skillModeOptions = SkillModeOption.ProjectileOptions;
    private bool _isProjectileSkill;
    private bool _isMagusSkill;
    private bool _isComboSkill;
    private bool _isBreakSkill;
    private bool _isSpellSkill;
    private string _skillSelectionHint = string.Empty;
    private IReadOnlyList<CalculatorStatGroupViewModel> _calculationGroups = Array.Empty<CalculatorStatGroupViewModel>();

    public CalculatorViewModel(BuildState state)
    {
        _state = state;
        _detailAccentBrush = ToBrush(LifeAccentHex);
        CloseDetailCommand = new RelayCommand(() => IsDetailOpen = false);
        ExportEffectiveAffixesCommand = new RelayCommand(ExportEffectiveAffixes);
        _lifeStat = new CalculatorStatValueViewModel(
            "生命",
            LifeAccentHex,
            valueText: "--",
            isClickable: true,
            toolTipText: "生命 =（37 + 等级 × 13 + 基础值合计）×（1 + 百分比合计%）；点击查看影响生命的词缀明细",
            onClick: () => OpenDetail(DetailStatKind.Life));
        _shieldStat = new CalculatorStatValueViewModel(
            "护盾",
            ShieldAccentHex,
            valueText: "--",
            isClickable: true,
            toolTipText: "护盾 =（基础值合计）×（1 + 百分比合计%）×（1 + 额外合计%）；点击查看影响护盾的词缀明细",
            onClick: () => OpenDetail(DetailStatKind.Shield));
        _manaStat = new CalculatorStatValueViewModel(
            "魔力",
            ManaAccentHex,
            valueText: "--",
            isClickable: true,
            toolTipText: "魔力 =（35 + 等级 × 5 + 基础值合计）×（1 + 百分比合计%）；点击查看影响魔力的词缀明细",
            onClick: () => OpenDetail(DetailStatKind.Mana));
        (string Name, string Accent, string TipName)[] resDefs =
        {
            ("火焰抗性", "#F27A4A", "火焰抗性"),
            ("闪电抗性", "#E8C34A", "闪电抗性"),
            ("冰霜抗性", "#58C6FF", "冰冷（冰霜）抗性"),
            ("腐蚀抗性", "#C478F2", "腐蚀抗性"),
        };
        DetailStatKind[] resKinds = { DetailStatKind.FireResistance, DetailStatKind.LightningResistance, DetailStatKind.ColdResistance, DetailStatKind.ErosionResistance };
        _resistanceStats = new CalculatorStatValueViewModel[4];
        _resistanceTipNames = resDefs.Select(d => d.TipName).ToArray();
        for (int i = 0; i < 4; i++)
        {
            var kind = resKinds[i];
            _resistanceStats[i] = new CalculatorStatValueViewModel(
                resDefs[i].Name,
                resDefs[i].Accent,
                valueText: "--",
                isClickable: true,
                toolTipText: $"{resDefs[i].TipName}：基础抗性 0，默认上限 60%（抗性上限词缀最高提升至 90%）；数值为「有效抗性 / 当前上限」，超过当前上限时追加显示「溢出 +N%」（溢出部分不生效），点击查看明细",
                onClick: () => OpenDetail(kind));
        }

        _dpsStat = new CalculatorStatValueViewModel(
            "每秒击中伤害",
            DpsAccentHex,
            valueText: "--",
            isClickable: true,
            toolTipText: "每秒击中伤害 = 每次击中伤害 × 每秒频率；每次击中伤害 = Σ 各元素 [ 基础点伤 ×（1 + 普通增伤% ÷ 100）× 额外乘区 × 承伤系数 × 暴击期望 × 霰弹有效命中倍率 × 连续攻击综合倍率 ]；每秒频率 = 速度（攻击 / 施法 / 迸发；连续攻击 +20% 攻速已计入攻击速度加成）；点击查看明细",
            onClick: () => OpenDetail(DetailStatKind.Dps));
        _dotDpsStat = LinkedStat(DetailStatKind.ContinuousDps, "持续伤害秒伤", "#E8C478",
            "持续伤害秒伤 = 持续点伤 × 伤害提升 × 额外伤害提升 × 收割系数 × 加剧额外增伤 ×（1 + 时空流逝·特性增伤）；仅「计算模式」选择持续时显示");

        // 旧「击中」菜单行：本次菜单重构后不再展示（保留计算与明细逻辑）
        _witherDamageStat = LinkedStat(DetailStatKind.WitherDamage, "凋零伤害", "#C478F2", "凋零伤害：汇总「凋零伤害」增伤并关联基础凋零点伤词缀（已从菜单移除展示）");
        _igniteDamageStat = LinkedStat(DetailStatKind.IgniteDamage, "点燃伤害", "#FF7A45", "点燃伤害：汇总「点燃伤害」增伤并关联基础点燃点伤词缀（已从菜单移除展示）");
        _traumaDamageStat = LinkedStat(DetailStatKind.TraumaDamage, "创伤伤害", "#D64545", "创伤伤害：汇总「创伤伤害」增伤并关联基础创伤点伤词缀（已从菜单移除展示）");
        _attackBaseFlatStats = new CalculatorStatValueViewModel[BasicFlatElements.Count];
        _spellBaseFlatStats = new CalculatorStatValueViewModel[BasicFlatElements.Count];
        for (int i = 0; i < BasicFlatElements.Count; i++)
        {
            string rowName = $"基础{BasicFlatElements.Names[i]}伤害";
            DetailStatKind attackKind = AttackBaseFlatKinds[i];
            DetailStatKind spellKind = SpellBaseFlatKinds[i];
            _attackBaseFlatStats[i] = new CalculatorStatValueViewModel(
                rowName,
                BasicFlatElements.AccentHexes[i],
                valueText: "--",
                isClickable: true,
                toolTipText: $"{rowName}（攻击）：（武器基础伤害 + 攻击附加点伤）× 技能倍率，转换后点伤；点击查看基础点伤来源与伤害转化明细",
                onClick: () => OpenDetail(attackKind));
            _spellBaseFlatStats[i] = new CalculatorStatValueViewModel(
                rowName,
                BasicFlatElements.AccentHexes[i],
                valueText: "--",
                isClickable: true,
                toolTipText: $"{rowName}（法术）：技能面板基础点伤 + 法术附加点伤 × 技能倍率，转换后点伤；点击查看基础点伤来源与伤害转化明细",
                onClick: () => OpenDetail(spellKind));
        }

        _monsterArmorReductionStat = new CalculatorStatValueViewModel(
            "怪物护甲减伤",
            "#D6A85A",
            valueText: "--",
            isClickable: true,
            toolTipText: "穿透后的怪物物理 / 非物理护甲减伤（配置项怪物护甲 + 词缀护甲减伤穿透）；点击查看明细",
            onClick: () => OpenDetail(DetailStatKind.MonsterArmorReduction));
        _monsterResistanceStat = new CalculatorStatValueViewModel(
            "怪物抗性（穿透后）",
            "#C478F2",
            valueText: "--",
            isClickable: true,
            toolTipText: "扣除抗性穿透后的怪物抗性（四系共用配置项基准抗性；不同时按 火/冰/电/腐 顺序列出）；点击查看明细",
            onClick: () => OpenDetail(DetailStatKind.MonsterResistance));
        _burstStats.Add(LinkedStat(DetailStatKind.BurstSkillLevel, "爆裂技能等级", "#F5BE55", "爆裂技能等级 = 基础 20 + 适用于爆裂的技能等级加成；每超过 20 级提供额外增伤"));
        _burstStats.Add(LinkedStat(DetailStatKind.BurstDamage, "爆裂单次期望伤害", "#F27A4A", "爆裂单次期望伤害 = 340% 武器伤害（双持平均）× 属性 × 通用增伤 × 攻击增伤 × 怒火特性 × 技能等级额外增伤（不计暴击期望）"));
        _burstStats.Add(LinkedStat(DetailStatKind.BurstCooldown, "爆裂冷却", "#58C6FF", "爆裂冷却 = 0.3 秒 ÷（1 + 冷却回复速度%）；尽情挥发将攻击速度加成按比例转为冷却回复，基础特性 Lv.5 人造月亮每 10 点怒气提供 1.5% 冷却回复"));
        _burstStats.Add(LinkedStat(DetailStatKind.BurstTriggerRate, "爆裂触发频率", "#7C8CFF", "暴气状态下按爆裂冷却上限触发（1 ÷ 有效冷却），不考虑击中频率与暴击率；追忆复苏「震怒高吼」额外触发同吃冷却回复"));
        _burstStats.Add(LinkedStat(DetailStatKind.BurstDps, "爆裂 DPS", "#F5BE55", "爆裂 DPS = 爆裂单次期望伤害 × 爆裂触发频率"));
        _burstStats.Add(LinkedStat(DetailStatKind.BurstArea, "爆裂范围加成", "#58C6FF", "爆裂基础范围 3 米；暴怒原罪额外 +200% 爆裂范围"));
        _burstStats.Add(LinkedStat(DetailStatKind.BurstRageFlow, "爆裂怒气收支", "#E8A33D", "暴气状态下基础特性每秒消耗 15 点怒气；义愤填膺改为每秒生成 18~40 点怒气，同时爆裂每次消耗 8~4 点怒气"));
        _seethingStats.Add(LinkedStat(DetailStatKind.SeethingPlayerDps, "怒影·玩家秒伤", "#F27A4A", "怒影玩家本体最终 DPS（含盛怒玩家增伤 / 献身缴械 / 斗气化形解除缴械）"));
        _seethingStats.Add(LinkedStat(DetailStatKind.SeethingSpiritDps, "愠怒之灵秒伤", "#E8A33D", "愠怒之灵复制玩家本体后的最终 DPS（含献身灵体增伤 / 盛怒灵体攻速与覆盖率）"));
        _seethingStats.Add(LinkedStat(DetailStatKind.SeethingTotalDps, "怒影·合计秒伤", "#F5BE55", "玩家自身 DPS + 愠怒之灵 DPS"));
        _seethingStats.Add(LinkedStat(DetailStatKind.SeethingSpiritUptime, "愠怒之灵覆盖率", "#58D6A4", "献身仪典暴气期间 100%；盛怒之下按灵体持续时间与主技能攻速折算"));
        _seethingStats.Add(LinkedStat(DetailStatKind.SeethingSpiritAttackSpeed, "愠怒之灵攻速", "#7C8CFF", "完全继承玩家本体攻击速度；盛怒之下额外 -30%"));
        _seethingStats.Add(LinkedStat(DetailStatKind.SeethingRageFlow, "怒影怒气收支", "#E8A33D", "按当前快照估算的怒气获得 / 消耗 / 净值；不模拟暴气进入退出时间轴"));
        _rangerStats.Add(LinkedStat(DetailStatKind.RangerFinalDps, "枪1·最终秒伤", "#F27A4A", "枪1最终秒伤：本体基础秒伤 × 弹药增伤 × 特殊弹药增伤 × 皇家军火库 × 有效射击覆盖率"));
        _rangerStats.Add(LinkedStat(DetailStatKind.RangerDamageMultiplier, "枪1·特性倍率", "#F5BE55", "弹药基础额外伤害、45/75 特殊弹药额外伤害、60 倾泻每枚特殊弹药额外伤害、皇家军火库与有效射击覆盖率的乘积"));
        _rangerStats.Add(LinkedStat(DetailStatKind.RangerSpecialAmmoChance, "特殊弹药装填几率", "#58D6A4", "45 级 +30%、Lv.5 人造月亮 +20%、裂风扳机按攻击 / 施法速度加成的 15~31% 折算；上限 100%"));
        _rangerStats.Add(LinkedStat(DetailStatKind.RangerMagicShotUptime, "魔术射击覆盖率", "#58D6A4", "45 级消耗特殊弹药 50% 触发，间隔 8 秒，持续 4 秒（Lv.5 人造月亮 +20%）；永不停歇每枚特殊弹药延长"));
        _rangerStats.Add(LinkedStat(DetailStatKind.RangerReloadTime, "装填时间", "#58C6FF", "整匣 0.6 秒 ÷（1 + 攻击 / 施法速度加成 × 150%）；每次装填 1 颗，魔术射击期间每颗 1/30 秒（1 帧）"));
        _rangerStats.Add(LinkedStat(DetailStatKind.RangerFireUptime, "有效射击覆盖率", "#7C8CFF", "装填间隔 ≤ 攻击间隔（魔术射击按每发 3 枚消耗折算）时可一直持续攻击，否则弹匣打空后须等整匣装填完成"));
        _rangerStats.Add(LinkedStat(DetailStatKind.RangerSpecialAmmoPerShot, "每发特殊弹药期望", "#E8A33D", "普通射击 1 枚弹药/次、魔术射击 3 枚/次（倾泻时全部弹匣 6 枚）；特殊弹药按已配置槽位顺序循环，其辅助加成按期望覆盖计入计算"));
        _rangerStats.Add(LinkedStat(DetailStatKind.RangerRevival, "追忆复苏·皇家军火库", "#F5BE55", "每激活一个华贵辅助 +50% 投射物速度（上限 150%），每激活一个崇高辅助额外 +10% 投射物伤害（上限 30%）"));
        _lethalFlashStats.Add(LinkedStat(DetailStatKind.LethalFlashFinalDps, "枪2·最终秒伤", "#F27A4A", "枪2最终秒伤：本体基础秒伤 × 特性倍率 × 自动装填循环有效射击覆盖率"));
        _lethalFlashStats.Add(LinkedStat(DetailStatKind.LethalFlashDamageMultiplier, "枪2·特性倍率", "#F5BE55", "消耗弹药、掠影弹匣、衔尾恶蛇 / 绝境迫近、掷地无声 / 向影而生、潜入夜色与 Lv5 散射的乘区"));
        _lethalFlashStats.Add(LinkedStat(DetailStatKind.LethalFlashReloadTime, "装填时间", "#58C6FF", "0.6 秒 ÷（1 + 掠影弹匣按投射物速度换算的装填速度）；射击会打断装填，始终自动装填"));
        _lethalFlashStats.Add(LinkedStat(DetailStatKind.LethalFlashReloadCount, "每次装填数量", "#7C8CFF", "基础 2 发 + 掠影弹匣每 70% 投射物速度 +1 发"));
        _lethalFlashStats.Add(LinkedStat(DetailStatKind.LethalFlashFireUptime, "有效射击覆盖率", "#58D6A4", "自动装填循环：攻击间隔足够则 100%，否则按 装填数量 ÷（装填数量 + 装填时间 × 攻速）折算"));
        _lethalFlashStats.Add(LinkedStat(DetailStatKind.LethalFlashProjectileSpeed, "投射物速度", "#58D6A4", "词缀列表投射物速度净增益（含普通与额外乘区），供掠影弹匣换算"));
        _lethalFlashStats.Add(LinkedStat(DetailStatKind.LethalFlashDefense, "偏斜·强硬防御", "#58C6FF", "偏斜每层 -6% 击中伤害、强硬每层 -5% 持续 10 秒，向影而生无偏斜时额外 -X% 受到伤害"));
        _lethalFlashStats.Add(LinkedStat(DetailStatKind.LethalFlashRevival, "追忆复苏·潜入夜色", "#F5BE55", "偏斜上限 +2；受击不再消耗偏斜但只持续 3 秒；拥有偏斜时额外 +20% 投射物伤害"));
        _zealotStats.Add(LinkedStat(DetailStatKind.ZealotFinalDps, "枪3·最终秒伤", "#F27A4A", "枪3最终秒伤：本体基础秒伤 × 特性倍率（弹匣容量 / 升温 / 温度循环 / 击退 / 自缚枷锁）"));
        _zealotStats.Add(LinkedStat(DetailStatKind.ZealotDamageMultiplier, "枪3·特性倍率", "#F5BE55", "基础额外伤害、45 升温、60 止战之息 / 极端温差、75 狂战无止 / 战火永燃、红温 / 过热与有效射击覆盖率的乘积"));
        _zealotStats.Add(LinkedStat(DetailStatKind.ZealotMagazineCapacity, "弹匣容量", "#58C6FF", "6 + 3 ×（基础 +2 投射物 + 词缀列表非技能来源的投射物与分裂数量）；技能自身及所连辅助不计入"));
        _zealotStats.Add(LinkedStat(DetailStatKind.ZealotHeat, "升温与红温", "#F27A4A", "升温满层 = 当前弹匣容量；45 每层升温按数值提供投射物伤害；Lv.5 人造月亮与自缚枷锁提高升温效果；极端温差红温期间升温效果 ×2"));
        _zealotStats.Add(LinkedStat(DetailStatKind.ZealotFireUptime, "有效射击覆盖率", "#58D6A4", "止战之息 100%；极端温差按满层红温 10 秒 → 装填 0.8 秒的长期循环估算"));
        _zealotStats.Add(LinkedStat(DetailStatKind.ZealotKnockback, "击退距离与狂战无止", "#58D6A4", "击退距离从装备 / 天赋 / 神格 / 追忆词缀解析；每 1% 击退距离 +0.2~0.6% 伤害（最多 100 层）"));
        _zealotStats.Add(LinkedStat(DetailStatKind.ZealotRevival, "追忆复苏·自缚枷锁", "#F5BE55", "停止移动后 8 秒：额外 +30% 升温效果、+20% 攻击和法术格挡率、+20% 格挡比例上限；移动时 -60% 元素和腐蚀抗性上限"));
        _multistrikeStat = LinkedStat(DetailStatKind.Multistrike, "连续攻击", "#F27A4A", "连续攻击是所有攻击技能 / 辅助 / 词缀 / 英雄特性共用的底层概念：几率、最大计数、伤害递增与额外递增、连续攻击时默认 +20% 攻速；自带辅助与手动同名辅助不叠加");
        _wisdomStats.Add(LinkedStat(DetailStatKind.DivineGiftCooldownRecoverySpeed, "神赐冷却回复速度", "#58C6FF", "月1「众神之伟智」独立算法：神赐冷却回复速度 = (100% + 普通提高%) × 额外乘区；来自英雄特性「轮回预言」（额外 +50%）与「公正预言」（额外 -25% ~ -5%），神赐默认常驻、不按冷却折算覆盖率"));
        _windStalkerStats.Add(LinkedStat(DetailStatKind.WindStalkerFinalDps, "猫1·最终秒伤", "#F27A4A", "猫1最终秒伤：已含连续攻击期望的基础秒伤 × 猫1 特性倍率"));
        _windStalkerStats.Add(LinkedStat(DetailStatKind.WindStalkerDamageMultiplier, "猫1·特性倍率", "#F5BE55", "基础攻击伤害、游兴 / 嬉戏、追猎、猫眼视界 / 猫爪无影、猫爪连弹 / 猫猫俯冲与人造月亮标记的乘积"));
        _windStalkerStats.Add(LinkedStat(DetailStatKind.WindStalkerStalker, "追猎", "#58D6A4", "每层追猎连续攻击时额外 +13% 伤害；持续 4 秒，基础上限 3 层，猫眼视界最多 +3；自动按满层估算"));
        _windStalkerStats.Add(LinkedStat(DetailStatKind.WindStalkerMerry, "游兴 / 嬉戏", "#58C6FF", "游兴把移动速度净增减按比例转为额外攻击伤害（上限）；嬉戏自带 10 级连续攻击辅助并额外增加攻速"));
        _windStalkerStats.Add(LinkedStat(DetailStatKind.WindStalkerEye, "60 级特性", "#F5BE55", "猫眼视界：达到最大连续攻击计数时追猎上限最多 +3；猫爪无影：达到最大计数后 4 秒内连续攻击伤害额外递增"));
        _windStalkerStats.Add(LinkedStat(DetailStatKind.WindStalkerClaw, "75 级特性", "#F5BE55", "猫爪连弹：每 3 层追猎 +1 初始连续攻击计数；猫猫俯冲：按移动速度概率使该次攻击按最大连续攻击计数结算"));
        _windStalkerStats.Add(LinkedStat(DetailStatKind.WindStalkerRevival, "追忆复苏·猫咪的彻夜游猎", "#F5BE55", "对劲敌造成伤害获得游兴（间隔 1 秒），5 层获得 30 秒狩猎本能：+1 初始与最大连续攻击计数，最大计数攻击额外 +15% 攻击伤害"));
        _attackSpeedStat = LinkedStat(DetailStatKind.AttackSpeed, "每秒攻击速度", "#7C8CFF", "每秒攻击速度 = 武器基础攻击速度（武器1 固有「攻击速度」，为空取武器2）×（1 + 攻击速度提高%）× 额外乘区（攻击技能用）");
        _attackCritChanceStat = LinkedStat(DetailStatKind.AttackCritChance, "暴击率", "#F2C94C", "攻击暴击率：由（武器固有暴击值 + 固定攻击/通用暴击值）×（1+暴击值提高%）÷ 100 换算（上限 100%）");
        _attackCritDamageStat = LinkedStat(DetailStatKind.AttackCritDamage, "暴击伤害", "#F2994A", "攻击暴击伤害：基础 150% + 攻击/通用暴击伤害词缀百分点；行值按原始口径显示（基础 150% 显示为 150%，不扣除基础 100%）");
        _spellCritChanceStat = LinkedStat(DetailStatKind.SpellCritChance, "暴击率", "#F2C94C", "法术暴击率：由（基础 500 + 固定暴击值）×（1+暴击值提高%）÷ 100 换算（上限 100%）");
        _spellCritDamageStat = LinkedStat(DetailStatKind.SpellCritDamage, "暴击伤害", "#F2994A", "法术暴击伤害：基础 150% + 法术/通用暴击伤害词缀百分点；行值按原始口径显示（基础 150% 显示为 150%，不扣除基础 100%）");

        // 2027-01-01 计算页菜单配置（docs/计算页设计.md）：22 个分类、175 个行位。
        // 同名行跨菜单复用同一 VM 实例；攻击 / 法术的「基础五系伤害、基础暴击值、暴击率、暴击伤害」按菜单口径各自独立。
        var hitDamageStat = LinkedStat(DetailStatKind.HitDamage, "每次击中伤害", DpsAccentHex, HitDamageGenericToolTip);
        var playerSurvivalStat = LinkedStat(DetailStatKind.SurvivalValue, "玩家承伤", "#58D6A4",
            "承伤 = 一次性受到多少伤害时角色会死亡 = 十类伤害（物理/火焰/冰霜/闪电/腐蚀 × 击中/持续）一击致死线的平均值 =（X1 + … + X10）÷ 10；每类一击致死线 X = 有效生命池（最终生命 + 最终护盾）÷ 该类承伤系数 D（计入护甲（非物理 60%、上限 80%）、抗性（上限 90%）、三类减伤乘区与承伤转换）；数值越大越耐打");
        var moveSpeedStat = LinkedStat(DetailStatKind.MoveSpeed, "移动速度", "#58C6FF", MoveSpeedToolTip);
        var skillRangeStat = LinkedStat(DetailStatKind.SkillRange, "技能范围", "#E8C478", "技能范围 = 100% ×（1 + 技能范围提高%）× 额外乘区；行值已去掉最基础的 100%（最终值 − 100%，如 154% 显示 54%）");
        var strengthStat = LinkedStat(DetailStatKind.Strength, "力量", "#E5484D", "力量：基础力量 + 固定力量词缀后乘百分比提高");
        var intelligenceStat = LinkedStat(DetailStatKind.Intelligence, "智慧", "#58C6FF", "智慧：基础智慧 + 固定智慧词缀后乘百分比提高");
        var dexterityStat = LinkedStat(DetailStatKind.Dexterity, "敏捷", "#58D6A4", "敏捷：基础敏捷 + 固定敏捷词缀后乘百分比提高");
        _coreStatItems = new[]
        {
            hitDamageStat,
            _dpsStat,
            _dotDpsStat,
            playerSurvivalStat,
            moveSpeedStat,
            skillRangeStat,
            strengthStat,
            intelligenceStat,
            dexterityStat,
        };
        _coreGroup = new CalculatorStatGroupViewModel("核心", "#C478F2", _coreStatItems)
        {
            // 默认展开状态：仅「核心」菜单默认展开，其余菜单默认收起（减少首屏信息量）
            IsExpanded = true,
        };

        // 跨菜单共用的同名行实例（同一 VM：值、明细、刷新逻辑完全一致）
        var damageBonusStat = LinkedStat(DetailStatKind.DamageBonus, "伤害加成", "#E8C478", MergedDamageBonusToolTip);
        var extraDamageBonusStat = LinkedStat(DetailStatKind.ExtraDamageBonus, "额外伤害加成", "#E8C478",
            "额外伤害加成：通用与各类型（法术/攻击/腐蚀等）「额外伤害」词缀独立相乘，并计入当前主技能辅助技能（如法术集中、散射、法术纠缠、纠缠聚势）的额外伤害词条、双倍几率独立乘区（双倍几率上限 100%，折算增益最多 +100%）、纠缠技能的「纠缠伤害加深」独立乘区（同类加深百分点相加后作为一个乘区，展开「纠缠伤害加深」分组查看来源）以及「纠缠同调」按（纠缠数量上限 − 可附身纠缠数量）× 40% 提供的独立额外乘区、「淘汰」理论收益（法术技能仅「纠缠」模式计入纠缠词条与附身数量增伤，「迸发」模式改用每秒迸发触发次数并乘入层数 × 迸发专有增伤乘区）");
        var doubleDamageChanceStat = LinkedStat(DetailStatKind.DoubleDamageChance, "双倍几率", "#E8C478",
            "双倍几率：双倍伤害几率词缀百分点相加、上限 100%；伤害独立乘区 = 1 + 双倍几率 ÷ 100（最高 ×2），同时计入额外伤害加成");
        var armorPenetrationStat = LinkedStat(DetailStatKind.ArmorPenetration, "护甲穿透", "#D6A85A",
            "护甲穿透 = Σ 护甲减伤穿透词缀百分点（区间取上限、天赋按投入点数放大、排除召唤物等归属）；穿透后物理减伤 = 原始护甲减伤 − 护甲穿透（可扣到负值）；点击查看明细");
        var resistancePenetrationStat = LinkedStat(DetailStatKind.ResistancePenetration, "抗性穿透", "#C478F2",
            "抗性穿透 = Σ 火 / 冰 / 电 / 腐 四系抗性穿透词缀百分点（区间取上限、天赋按投入点数放大、排除召唤物等归属）；穿透后抗性 = 配置项怪物抗性 − 该系抗性穿透（可降到负抗性）；点击查看明细");
        var monsterResistancePenetrationStat = LinkedStat(DetailStatKind.MonsterResistancePenetration, "怪物抗性穿透", "#C478F2",
            "怪物抗性穿透：与攻击 / 法术菜单「抗性穿透」同数据源（四系抗性穿透：火 / 冰 / 电 / 腐）；点击查看明细");
        var projectileSpeedStat = LinkedStat(DetailStatKind.ProjectileSpeed, "投射物速度", "#58D6A4",
            "投射物速度净增益 = (100 + 通用普通投射物速度提高%) × 额外乘区 − 100；投射物速度本身不直接提升伤害，核心天赋「狂风」把角色本身普通投射物速度（含光环，不计额外投射速度与被辅助技能带来的速度）的 60% 转为投射物额外伤害，枪1/枪2 另有专属转换");
        var magusMaxCountStat = LinkedStat(DetailStatKind.MagusMaxCount, "魔灵数量上限", "#7C8CFF",
            "魔灵数量上限 = 默认 2 + Σ「+N 魔灵最大数量上限」；「魔灵最大数量上限为 N」直接按 N 计；点击查看明细");
        var spiritSourceEffectStat = LinkedStat(DetailStatKind.SpiritSourceEffect, "魔灵之源效果", "#7C8CFF",
            "魔灵之源效果 = (100% + 词缀「+N% 魔灵之源效果」普通提高 + 所选技能有效辅助「被辅助技能 +N% 提供的魔灵之源效果」) × 额外乘区，行值显示扣除基础 100% 后的净增益；辅助按有效等级与轮换覆盖率折算；点击查看明细");
        var auraEffectStat = LinkedStat(DetailStatKind.AuraEffect, "光环效果", "#F2C94C",
            "光环效果 = (100% + 通用光环效果提高%) × 额外乘区，行值显示扣除基础 100% 后的净增益（如 +50% 与额外 +50% → 实际 225%，行值 125%）；仅统计通用词缀，专属光环效果不计入，有上限声明时封顶");
        var manaSealCompensationStat = LinkedStat(DetailStatKind.ManaSealCompensation, "魔力封印补偿", "#7C8CFF",
            "魔力封印补偿 = (100% + 通用魔力封印补偿提高%) × 额外乘区，行值显示扣除基础 100% 后的净增益；仅统计通用词缀，专属技能 / 光环封印补偿不计入");
        var elixirSkillEffectStat = LinkedStat(DetailStatKind.ElixirSkillEffect, "灵药技能效果", "#58D6A4",
            "灵药技能效果 = (100% + 普通「+N% 灵药技能效果」合计) × 额外乘区，行值显示净增益；「对症下药」条件额外效果不重复计入；点击查看明细");

        // 1) 攻击（16 行）
        var attackSpeedBonusStat = LinkedStat(DetailStatKind.AttackSpeedBonus, "攻击速度加成", "#7C8CFF",
            "攻击速度加成 = 「每秒攻击速度」行的普通提高%合计（不含该装备局部攻速与额外乘区）；点击查看明细");
        var extraAttackSpeedBonusStat = LinkedStat(DetailStatKind.ExtraAttackSpeedBonus, "额外攻击速度加成", "#7C8CFF",
            "额外攻击速度加成 = 「每秒攻击速度」行额外乘区折算：Π(1 + 额外%) − 1（不含该装备局部攻速）；点击查看明细");
        var attackBaseCritValueStat = LinkedStat(DetailStatKind.AttackBaseCritValue, "基础暴击值", "#F2C94C",
            "基础暴击值（攻击）= 武器固有暴击值（含武器局部暴击值）+ 固定攻击 / 通用暴击值（暴击值提高前）；点击查看明细");
        var spellBaseCritValueStat = LinkedStat(DetailStatKind.SpellBaseCritValue, "基础暴击值", "#F2C94C",
            "基础暴击值（法术）= 基础 500 + 固定法术 / 通用暴击值（暴击值提高前）；点击查看明细");

        var attackItems = new CalculatorStatValueViewModel[]
        {
            _attackBaseFlatStats[0], _attackBaseFlatStats[1], _attackBaseFlatStats[2], _attackBaseFlatStats[3], _attackBaseFlatStats[4],
            armorPenetrationStat,
            resistancePenetrationStat,
            damageBonusStat,
            extraDamageBonusStat,
            doubleDamageChanceStat,
            _attackSpeedStat,
            attackSpeedBonusStat,
            extraAttackSpeedBonusStat,
            attackBaseCritValueStat,
            _attackCritChanceStat,
            _attackCritDamageStat,
        };
        _attackGroupItems = attackItems;
        _attackGroup = new CalculatorStatGroupViewModel("攻击", "#F27A4A", attackItems);

        // 2) 法术（16 行）
        var castsPerSecondStat = LinkedStat(DetailStatKind.CastsPerSecond, "每秒施法速度", "#7C8CFF", "每秒施法速度 = 所选技能基础施法速度 ×（1 + 提高%）× 额外乘区");
        var castSpeedBonusStat = LinkedStat(DetailStatKind.CastSpeedBonus, "施法速度加成", "#7C8CFF", "施法速度加成：非额外施法速度与攻击与施法速度百分比合计");
        var extraCastSpeedBonusStat = LinkedStat(DetailStatKind.ExtraCastSpeedBonus, "额外施法速度加成", "#7C8CFF", "额外施法速度加成：额外施法速度词缀独立相乘折算总增益");
        var spellItems = new CalculatorStatValueViewModel[]
        {
            _spellBaseFlatStats[0], _spellBaseFlatStats[1], _spellBaseFlatStats[2], _spellBaseFlatStats[3], _spellBaseFlatStats[4],
            armorPenetrationStat,
            resistancePenetrationStat,
            damageBonusStat,
            extraDamageBonusStat,
            doubleDamageChanceStat,
            castsPerSecondStat,
            castSpeedBonusStat,
            extraCastSpeedBonusStat,
            spellBaseCritValueStat,
            _spellCritChanceStat,
            _spellCritDamageStat,
        };
        _spellGroupItems = spellItems;
        _spellGroup = new CalculatorStatGroupViewModel("法术", "#7C8CFF", spellItems);

        // 3) 持续（19 行）
        var dotPhysicalFlatStat = LinkedStat(DetailStatKind.DotPhysicalFlat, "物理持续伤害", "#D6A85A", "物理持续伤害：仅来自所选技能词缀「每秒造成 X 持续物理伤害」，直接取当前等级技能描述中的秒伤");
        var dotFireFlatStat = LinkedStat(DetailStatKind.DotFireFlat, "火焰持续伤害", "#FF7A45", "火焰持续伤害：仅来自所选技能词缀「每秒造成 X 持续火焰伤害」，直接取当前等级技能描述中的秒伤（如烈焰之径）");
        var dotColdFlatStat = LinkedStat(DetailStatKind.DotColdFlat, "冰霜持续伤害", "#58C6FF", "冰霜持续伤害：仅来自所选技能词缀「每秒造成 X 持续冰冷伤害」，直接取当前等级技能描述中的秒伤");
        var dotLightningFlatStat = LinkedStat(DetailStatKind.DotLightningFlat, "闪电持续伤害", "#F2C94C", "闪电持续伤害：仅来自所选技能词缀「每秒造成 X 持续闪电伤害」，直接取当前等级技能描述中的秒伤");
        var dotErosionFlatStat = LinkedStat(DetailStatKind.DotErosionFlat, "腐蚀持续伤害", "#C478F2", "腐蚀持续伤害：仅来自所选技能词缀「每秒造成 X 持续腐蚀伤害」，直接取当前等级技能描述中的秒伤");
        var dotTraumaFlatStat = LinkedStat(DetailStatKind.DotTraumaFlat, "基础创伤伤害", "#D64545", "基础创伤伤害 = 基础创伤点伤（不乘创伤层数上限；层数上限仅在持续伤害秒伤内部乘算）；来源为「附加 X - Y 基础创伤伤害」或「获得附加点伤 A% - B% 的基础创伤伤害」");
        var dotIgniteFlatStat = LinkedStat(DetailStatKind.DotIgniteFlat, "基础点燃伤害", "#FF7A45", "基础点燃伤害 = 基础点燃点伤（不乘点燃层数上限；层数上限仅在持续伤害秒伤内部乘算）；来源为「附加 X - Y 基础点燃伤害」或「获得附加点伤 A% - B% 的基础点燃伤害」");
        var dotWitherFlatStat = LinkedStat(DetailStatKind.DotWitherFlat, "基础凋零伤害", "#C478F2", "基础凋零伤害 = 基础凋零点伤（不乘凋零层数上限；层数上限仅在持续伤害秒伤内部乘算）；来源为「附加 X - Y 基础凋零伤害」或「获得附加点伤 A% - B% 的基础凋零伤害」");
        var continuousDps = _dotDpsStat;
        _dotBaseFlatStats = new[]
        {
            dotPhysicalFlatStat,
            dotFireFlatStat,
            dotColdFlatStat,
            dotLightningFlatStat,
            dotErosionFlatStat,
            dotTraumaFlatStat,
            dotIgniteFlatStat,
            dotWitherFlatStat,
        };
        var dotItems = new CalculatorStatValueViewModel[]
        {
            dotPhysicalFlatStat,
            dotFireFlatStat,
            dotColdFlatStat,
            dotLightningFlatStat,
            dotErosionFlatStat,
            dotTraumaFlatStat,
            dotIgniteFlatStat,
            dotWitherFlatStat,
            damageBonusStat,
            extraDamageBonusStat,
            LinkedStat(DetailStatKind.DotAggravationPerSecond, "每秒加剧值", "#F27A4A", "每秒加剧值 = min(100, Σ「每秒施加加剧值」+「每 +N% 加剧效果，+M 每秒施加加剧值」折算)；每点加剧值提供 1% 额外持续伤害"),
            LinkedStat(DetailStatKind.DotAggravationEffect, "加剧效果", "#F2994A", "加剧效果 = (100% + 通用加剧效果普通提高%) × Π(1 + 额外加剧效果% ÷ 100)，行值显示扣除基础 100% 后的净增益；提升每点加剧值的 1% 加成"),
            LinkedStat(DetailStatKind.DotExtraAggravationEffect, "额外加剧效果", "#F5BE55", "额外加剧效果 = [Π（1 + 额外「加剧效果」% ÷ 100）− 1] × 100%，与加剧效果普通提高共同提升加剧额外增伤"),
            LinkedStat(DetailStatKind.DotBaseReapSecondsPerSecond, "基础每秒收割", "#E5484D", "基础每秒收割 = Σ 词缀「造成持续伤害时，收割 0.XX 秒（持续 / 创伤 / 凋零 / 点燃）伤害」中的秒数"),
            LinkedStat(DetailStatKind.DotReapTime, "收割时间", "#E8C478", "收割时间 = (100% + 通用收割时间提高%) × Π(1 + 额外收割时间% ÷ 100)，行值显示扣除基础 100% 后的净增益"),
            LinkedStat(DetailStatKind.DotReapCooldownRecovery, "收割冷却速度", "#58C6FF", "收割冷却速度（数据中为「收割回复速度」）= (100% + 普通提高%) × Π(1 + 额外% ÷ 100)，行值显示扣除基础 100% 后的净增益；独立于一般冷却回复速度"),
            LinkedStat(DetailStatKind.DotReapCoefficient, "收割系数", "#58D6A4", "收割系数 = 基础每秒收割时间 × (1 + 收割时间) × (1 + 收割冷却速度)"),
            monsterResistancePenetrationStat,
            LinkedStat(DetailStatKind.OmenAccumulationEfficiency, "恶兆累计效率", "#C478F2", "恶兆累计效率 = (100% + Σ「+N% 恶兆累计效率」普通提高) × 额外乘区，行值显示扣除基础 100% 后的净增益；区间取上限、天赋按投入点数放大；点击查看明细"),
        };
        _dotGroupItems = dotItems;
        _dotGroup = new CalculatorStatGroupViewModel("持续", "#E8C478", dotItems);

        // 4) 生存（17 行）
        var lifeRegenStat = LinkedStat(DetailStatKind.LifeRegenPerSecond, "生命回复", LifeAccentHex,
            "生命回复 = 所有每秒自然回复 + 所有每秒自然回复百分比 × 未封印生命 + (生命返还(封顶 30%) × 未封印生命 × 已损失生命% × 1 ÷ 生命返还间隔 × 生命通道) + 灵药技能每秒生命回复；返还基础 0%、间隔 0.5 秒，已损失生命默认 50%（配置页可调整）；点击查看明细");
        var manaRegenStat = LinkedStat(DetailStatKind.ManaRegenPerSecond, "魔力回复", ManaAccentHex,
            "魔力回复 = (角色基础魔力回复 7 + 1.75% 最大魔力 + 所有每秒自然回复魔力词条) × (1 + 魔力自然回复速度) + 灵药技能每秒魔力回复；点击查看明细");
        var shieldRegenStat = LinkedStat(DetailStatKind.ShieldRegenPerSecond, "护盾回复", ShieldAccentHex,
            "护盾回复 = 20% 基础护盾充能 × (1 + 护盾充能速度) + (护盾返还(封顶 30%) × 护盾最大值 × 80% × 1 ÷ 护盾返还间隔)；点击查看明细");
        var survivalGroup = new CalculatorStatGroupViewModel("生存", "#58D6A4", new[]
        {
            _lifeStat,
            _shieldStat,
            _manaStat,
            lifeRegenStat,
            manaRegenStat,
            shieldRegenStat,
            LinkedStat(DetailStatKind.Armor, "护甲", "#D6A85A", "护甲：基础值 0，计入护甲值、该装备护甲值、护甲和闪避值与防御值词缀"),
            LinkedStat(DetailStatKind.Evasion, "闪避", "#58D6A4", "闪避：基础值 0，计入闪避值、该装备闪避值、护甲和闪避值与防御值词缀"),
            LinkedStat(DetailStatKind.Block, "格挡", "#58C6FF", "格挡：攻击 / 法术格挡率分别判定，格挡率上限 100%；格挡比例默认 30%，上限默认 60%、最高 80%；按格挡率 × 格挡比例折算击中承伤（持续伤害不受格挡影响）"),
            LinkedStat(DetailStatKind.DamageReduction, "额外减伤", "#58D6A4", "减伤：通用「受到的伤害」负向词缀按乘区折算"),
            LinkedStat(DetailStatKind.HitDamageReduction, "击中减伤", "#58C6FF", "击中减伤：受到的元素/物理/攻击/法术等类型伤害负向词缀按乘区折算"),
            LinkedStat(DetailStatKind.DotDamageReduction, "持续减伤", "#58C6FF", "持续减伤：「受到的持续伤害」负向词缀按乘区折算"),
            LinkedStat(DetailStatKind.ManaDamagePriority, "伤害抵扣魔力", "#7C8CFF",
                "伤害抵扣魔力 = Σ「N% 的伤害优先抵扣魔力」百分点（区间取上限、天赋按投入点数放大，上限 100%）；点击查看明细"),
            _resistanceStats[0],
            _resistanceStats[1],
            _resistanceStats[2],
            _resistanceStats[3],
        });

        // 5) 生存状态（5 行）
        var survivalStateGroup = new CalculatorStatGroupViewModel("生存状态", "#58C6FF", new[]
        {
            LinkedStat(DetailStatKind.DeflectionCap, "偏斜层数上限", "#58C6FF", "偏斜层数上限 = min(基础 4 + Σ「+N 偏斜层数上限」, 绝对上限 10)；逃脱大师等提供 +1；点击查看明细"),
            LinkedStat(DetailStatKind.FortitudeCap, "强硬层数上限", "#58C6FF", "强硬层数上限 = 基础 3 + Σ「+N 强硬层数上限」（区间取上限、天赋按投入点数放大）；与配置页强硬上限口径一致；点击查看明细"),
            LinkedStat(DetailStatKind.DamageTransferToSummon, "伤害转移至召唤物", "#D6A85A", "伤害转移至召唤物 = Σ「N% 受到的伤害转移至随机召唤物」百分比合计，按减伤计入生存承伤；点击查看明细"),
            LinkedStat(DetailStatKind.DamageBuffer, "受伤缓冲", "#58D6A4", "受伤缓冲 = Σ「+N% 受伤缓冲」百分比合计（区间取上限、天赋按投入点数放大）；排除敌人受伤缓冲与最近条件词缀；点击查看明细"),
            LinkedStat(DetailStatKind.AvoidDamageChance, "几率避免伤害", "#58C6FF", "几率避免伤害 = Σ「+N% 几率避免伤害」百分比合计 + 迷踪（100 点 × 0.25% × 迷踪效果）；上限 100%；参与承伤 / EHP 避免伤害乘区；点击查看明细"),
        });

        // 6) 其他（11 行）
        var phantomCountStat = LinkedStat(DetailStatKind.PhantomCount, "幻影数量", "#B38CFF",
            "幻影数量 = 固定幻影数量（技能 / 辅助 / 词缀）+ 概率期望幻影数量；仅影袭类技能适用，非影袭技能为 0；单目标总倍率按第 1 个幻影 100%、其余每个 30% 折算；点击查看明细");
        var otherGroup = new CalculatorStatGroupViewModel("其他", "#58C6FF", new[]
        {
            phantomCountStat,
            LinkedStat(DetailStatKind.ChannelSpeed, "贯注速度", "#58C6FF", "贯注速度 = (100% + 词缀「+N% 贯注速度」普通提高 + 所选技能有效辅助「被辅助技能 +N% 贯注速度」) × 额外乘区，行值显示扣除基础 100% 后的净增益；辅助按有效等级与轮换覆盖率折算；点击查看明细"),
            LinkedStat(DetailStatKind.KnockbackDistance, "击退距离", "#D6A85A", "击退距离 = (100% + 普通「+N% 击退距离」合计) × 额外乘区，行值显示净增益；排除每 / 转化 / 受到文本；点击查看明细"),
            LinkedStat(DetailStatKind.BreakChargeRecoverySpeed, "破击蓄能回复速度", "#58C6FF", "破击蓄能回复速度 = (100% + 普通「+N% 破击蓄能回复速度」合计) × 额外乘区，行值显示净增益；点击查看明细"),
            LinkedStat(DetailStatKind.SlashChance, "斩击几率", "#E8C478", "斩击几率 = Σ「+N% 斩击几率」百分点合计（区间取上限、天赋按投入点数放大，不封顶）；点击查看明细"),
            LinkedStat(DetailStatKind.CurseEffect, "诅咒效果", "#C478F2", "诅咒效果 = (100% + 普通「+N% 诅咒效果」合计) × 额外乘区，行值显示净增益；排除「受到诅咒效果」与条件 / 归属文本；点击查看明细"),
            LinkedStat(DetailStatKind.CoreSpellExtraCastChance, "核心法术额外触发几率", "#F27A4A", "核心法术额外触发几率 = Σ「使用核心法术技能时，+N% 几率额外触发一次」，仅核心法术技能直击模式生效，上限 100%（超出显示溢出）；期望乘区 = 1 + 几率 ÷ 100"),
            LinkedStat(DetailStatKind.GuideLayerUpper, "引导层数上限", "#7C8CFF", "引导层数上限 = 技能描述「引导层数最多 N 层」+ Σ「+N 引导层数上限」；技能无引导说明时不生效；点击查看明细"),
            LinkedStat(DetailStatKind.GuideLayerLower, "引导层数下限", "#7C8CFF", "引导层数下限 = 基础 0 + Σ「+N 引导层数下限」；点击查看明细"),
            LinkedStat(DetailStatKind.BombardmentWaves, "轰炸技能总波次", "#F27A4A", "轰炸技能总波次 = 技能描述基础波次 + Σ（「释放轰炸技能时，有 +N% 几率该次轰炸技能总波次 +1」÷ 100）；仅轰炸技能生效，允许溢出与小数；点击查看明细"),
            projectileSpeedStat,
        });

        // 7) 法术迸发（3 行）
        var spellBurstGroup = new CalculatorStatGroupViewModel("法术迸发", "#7C8CFF", new[]
        {
            LinkedStat(DetailStatKind.SpellBurstChargeSpeed, "法术迸发充能速度", "#7C8CFF", "法术迸发充能速度：所有「法术迸发充能速度」词缀百分点合计，仅展示不参与伤害计算；实际迸发频率直接使用配置项「每秒迸发触发次数」，点击查看明细"),
            LinkedStat(DetailStatKind.SpellBurstCapStacks, "法术迸发层数上限", "#7C8CFF", "法术迸发层数上限 = 基础 0 层 + Σ「法术迸发上限 +N」；仅法术技能「迸发」模式以层数计入额外乘区（速度改用配置项「每秒迸发触发次数」）；点击查看明细"),
            LinkedStat(DetailStatKind.SpellBurstExtraDamage, "法术迸发额外增伤", "#E8C478", "法术迸发额外增伤 = Σ「法术迸发释放的技能额外 N% 击中伤害」（含「每 N% 法术迸发充能速度 → 额外 M% 击中伤害」换算，封顶按「最多」）；仅法术技能「迸发」模式乘入层数 × 该乘区；点击查看明细"),
        });

        // 8) 纠缠（3 行）
        var tangleGroup = new CalculatorStatGroupViewModel("纠缠", "#58C6FF", new[]
        {
            LinkedStat(DetailStatKind.TangleAttachCount, "纠缠附身数量", "#58C6FF", "纠缠附身数量 = 基础 1 + Σ「附着 N 个额外纠缠」（如奇幻莫测）；敌人最大可附身 / 激活纠缠数量，纠缠技能伤害按该数量乘算；点击查看明细"),
            LinkedStat(DetailStatKind.TangleMaxCount, "纠缠数量最大上限", "#58C6FF", "纠缠数量最大上限 = clamp(基础 2 + Σ「+N 纠缠数量上限」, 0, 4)；仅参与「纠缠同调」空余附身位增伤，不截断附身数量；点击查看明细"),
            LinkedStat(DetailStatKind.TangleExtraDamage, "纠缠额外增伤", "#E8C478", "纠缠额外增伤 = [（1 + 纠缠伤害加深合计% ÷ 100）×（1 + 纠缠同调% ÷ 100）− 1] × 100%；交织伤害加深为同类相加的一个乘区，纠缠同调 =（数量上限 − 附身数量）× 40% 为另一个独立乘区；点击查看明细"),
        });

        // 9) 连携（2 行；仅所选技能带「连携」标签时显示）
        var comboPointStat = LinkedStat(DetailStatKind.ComboPoint, "连携点", "#E8C478",
            "连携点 = 2（连携起手1 + 连携起手2 各基础 1 点）+ 2 × Σ「+N 点连携起手技获得的连携点」（装备 / 天赋 / 辅助「调息」，按等级与轮换覆盖率折算），不封顶；释放连携起手技获得连携点，释放连携终结技消耗全部连携点，终结技击中伤害额外增加 = 消耗的连携点数量 × 连携终结技增幅；「若最近释放的连携终结技至少消耗了 N 点连携点」的连携伤害加深仅当连携点 ≥ N 时生效；点击查看明细");
        var comboGroup = new CalculatorStatGroupViewModel("连携", "#E8C478", new[]
        {
            comboPointStat,
            LinkedStat(DetailStatKind.ComboFinisherAmp, "连携终结技增幅", "#F2994A",
                "连携终结技增幅 = Σ「+N% 连携终结技增幅」词缀（装备 / 天赋，区间取上限、投入点数放大）+ 辅助「调息」「被辅助技能 +N% 连携终结技增幅」+ 技能自带「该技能 +N% 连携终结技增幅」；连携终结技伤害 = 基础伤害 ×（1 + 连携点数量 × 连携终结技增幅）；点击查看明细"),
        });

        // 10) 恶化（4 行）
        var deteriorationGroup = new CalculatorStatGroupViewModel("恶化", "#58D6A4", new[]
        {
            LinkedStat(DetailStatKind.DeteriorationDps, "恶化秒伤", "#58D6A4", "恶化秒伤 = 实际腐蚀秒伤 × 0.6 × 恶化概率 × 恶化伤害；仅直击模式且恶化概率 > 0 时生效；恶化属持续伤害，单独列示，不计入每秒击中伤害"),
            LinkedStat(DetailStatKind.DeteriorationChance, "恶化几率", "#E5484D", "恶化几率 = 基础 0% + Σ「+N% 恶化几率」百分点合计（区间取上限、天赋按投入点数放大），上限 100%，超出显示溢出值；排除「额外造成 1 层恶化」「恶化伤害」「恶化持续时间」等文本；点击查看明细"),
            LinkedStat(DetailStatKind.DeteriorationDamage, "恶化伤害", "#E8C478", "恶化伤害 = (100% + Σ「+N% 恶化伤害」) × 额外乘区，行值显示净增益；仅拥有恶化概率且直击模式显示；点击查看明细"),
            LinkedStat(DetailStatKind.DeteriorationDuration, "恶化持续时间", "#58C6FF", "恶化持续时间 = 1 秒 ×（1 + Σ「+N% 恶化持续时间」÷ 100）× 额外乘区，保留两位小数；仅拥有恶化概率且直击模式显示；点击查看明细"),
        });

        // 11) 连续攻击（5 行）
        var multistrikeGroup = new CalculatorStatGroupViewModel("连续攻击", "#F27A4A", new[]
        {
            LinkedStat(DetailStatKind.MultistrikeChance, "连续攻击几率", "#F27A4A", "连续攻击几率 = Σ 技能 / 辅助 / 词缀 / 英雄特性「+N% 连续攻击几率」；平均每轮攻击次数 = 1 + 几率 ÷ 100，最大计数 = ceil(几率 ÷ 100) + 1 + 最大计数上限加成；不可连续攻击技能显示 --；点击查看明细"),
            LinkedStat(DetailStatKind.MultistrikeDamageIncrement, "连续攻击伤害递增", "#F2994A", "连续攻击伤害递增 = Σ「连续攻击伤害递增 N%」；第 N 次攻击的伤害倍率 = 1 + (N−1) × 有效递增% ÷ 100；点击查看明细"),
            LinkedStat(DetailStatKind.MultistrikeExtraIncrement, "连续攻击伤害额外递增", "#F5BE55", "连续攻击伤害额外递增 = Σ「连续攻击伤害额外递增 N%」；有效递增% = 基础递增% ×（1 + 额外递增% ÷ 100）；点击查看明细"),
            LinkedStat(DetailStatKind.MultistrikeCount, "连续攻击计数", "#E8C478", "连续攻击计数（最大）= ceil(连续攻击几率 ÷ 100) + 1 + Σ「+N 连续攻击最大计数上限」；初始计数默认 1 + 初始计数加成，夹到最大计数；点击查看明细"),
            LinkedStat(DetailStatKind.MultistrikeDamage, "连续攻击增伤", "#E5484D", "连续攻击增伤 =（连续攻击综合倍率 − 1）× 100%；综合倍率 = 平均每轮攻击次数 × 平均计数伤害倍率 ×（1 + 连续攻击攻速%）× 英雄特性倍率，已乘入核心每秒击中伤害；点击查看明细"),
        });

        // 12) 伤害异常（10 行）
        var ailmentGroup = new CalculatorStatGroupViewModel("伤害异常", "#FF7A45", new[]
        {
            LinkedStat(DetailStatKind.IgniteChance, "点燃", "#FF7A45", "点燃概率 = 基础 0 + Σ「+N% 点燃几率」（专属）+ Σ「+N% 几率造成伤害型异常状态 / 攻击造成伤害型异常状态的几率」（异常通用，同时计入创伤 / 凋零）；普通百分点相加、不封顶（可超过 100%）；区间取上限、天赋按已投入点数放大；直击 / 持续显示角色条款，召唤物模式只显示「召唤物 +N% …」召唤物条款合计（不叠加角色概率）；点击查看明细"),
            LinkedStat(DetailStatKind.BleedChance, "创伤", "#D64545", "创伤概率 = 基础 0 + Σ「+N% 创伤几率」（专属）+ Σ「+N% 几率造成伤害型异常状态 / 攻击造成伤害型异常状态的几率」（异常通用，同时计入点燃 / 凋零）；普通百分点相加、不封顶（可超过 100%）；区间取上限、天赋按已投入点数放大；直击 / 持续显示角色条款，召唤物模式只显示「召唤物 +N% …」召唤物条款合计（不叠加角色概率）；点击查看明细"),
            LinkedStat(DetailStatKind.WitherChance, "凋零", "#C478F2", "凋零概率 = 基础 0 + Σ「+N% 凋零几率」（专属）+ Σ「+N% 几率造成伤害型异常状态 / 攻击造成伤害型异常状态的几率」（异常通用，同时计入点燃 / 创伤）；普通百分点相加、不封顶（可超过 100%）；区间取上限、天赋按已投入点数放大；直击 / 持续显示角色条款，召唤物模式只显示「召唤物 +N% …」召唤物条款合计（不叠加角色概率）；点击查看明细"),
            LinkedStat(DetailStatKind.DotTraumaStackCap, "创伤", "#D64545", "创伤层数上限 = 默认 1 层 +「+N 创伤上限」合计；点击查看明细"),
            LinkedStat(DetailStatKind.DotIgniteStackCap, "点燃", "#FF7A45", "点燃层数上限 = 默认 1 层 +「+N 点燃上限」合计；「额外造成 1 层点燃」是独立词缀，不计入上限、不影响点伤；点击查看明细"),
            LinkedStat(DetailStatKind.DotWitherStackCap, "凋零", "#C478F2", "凋零层数上限默认满层 30 层；点击查看明细"),
            LinkedStat(DetailStatKind.DotIgniteDuration, "点燃", "#FF7A45", "点燃持续时间 = 基础 4 秒 ×（1 +（点燃持续时间% + 异常状态持续时间%）÷ 100）× 额外乘区；点击查看明细"),
            LinkedStat(DetailStatKind.DotTraumaDuration, "创伤", "#D64545", "创伤持续时间 = 基础 4 秒 ×（1 +（创伤持续时间% + 异常状态持续时间%）÷ 100）× 额外乘区；点击查看明细"),
            LinkedStat(DetailStatKind.DotWitherDuration, "凋零", "#C478F2", "凋零持续时间 = 基础 1.5 秒 ×（1 +（凋零持续时间% + 异常状态持续时间%）÷ 100）× 额外乘区；点击查看明细"),
            LinkedStat(DetailStatKind.DotAilmentDuration, "异常状态", "#E8C478", "通用异常状态持续时间词缀合计，作用于点燃 / 创伤 / 凋零持续时间；点击查看明细"),
        });

        // 13) 地面（3 行，末行为未实现占位）
        var groundChargeExtraStat = PlaceholderLinkedStat(DetailStatKind.GroundChargePerStackExtra, "每层蓄能额外伤害", "#58C6FF",
            "每层蓄能额外伤害：暂未实现（数据中仅有技能描述「每消耗 1 地面蓄能，该次技能额外 +N% 伤害」与英雄特性「地面技能每消耗 1 地面蓄能提供的伤害加成提高至 32%」，尚未解析与计算，后续实现）");
        var groundGroup = new CalculatorStatGroupViewModel("地面", "#58C6FF", new[]
        {
            LinkedStat(DetailStatKind.GroundChargeRecoverySpeed, "地面蓄能速度", "#58C6FF", "地面蓄能速度 = (100% + 通用「地面蓄能回复速度」提高%) × Π(1 + 额外% ÷ 100)，行值显示扣除基础 100% 后的净增益"),
            LinkedStat(DetailStatKind.GroundChargeStackCap, "地面蓄能层数", "#58C6FF", "地面蓄能层数 = 默认 1 层 + Σ「+N 地面蓄能层数上限」（区间取上限、天赋按投入点数放大）；点击查看明细"),
            groundChargeExtraStat,
        });

        // 14) 投射物（6 行）
        var projectileGroup = new CalculatorStatGroupViewModel("投射物", "#58D6A4", new[]
        {
            LinkedStat(DetailStatKind.ProjectileCount, "投射物数量", "#E8C478",
                "投射物数量 = 所选技能基础投射物数量（含技能自身「该技能 +N 投射物数量」）+ 通用「+N 投射物数量」词缀 + 当前主技能辅助（如散射）「被辅助技能 +N 投射物数量」合计（有上限 / 固定为声明时封顶）；行值显示实际投射物总数，包含技能与辅助技能本身的数量"),
            projectileSpeedStat,
            LinkedStat(DetailStatKind.ProjectilePenetration, "穿透次数", "#58C6FF",
                "穿透次数：词缀中通用「穿透次数 / 直射投射物穿透次数」合计（天赋按点数放大）+ 技能自带「该技能 +N 穿透次数 / 永久穿透」；对单目标通常只命中一次，此处展示词缀增量、不额外折算单体多次命中"),
            LinkedStat(DetailStatKind.ProjectileBounce, "弹射次数", "#B38CFF",
                "弹射次数：词缀中通用「弹射次数」合计（天赋按点数放大）+ 技能自带「该技能 +N 弹射次数」；弹射目标受游戏机制限制，此处展示词缀增量、不额外折算单体多次命中"),
            LinkedStat(DetailStatKind.RayCount, "射线条数", "#58C6FF",
                "射线条数 = 所选技能「基础发射 N 条射线」（未声明默认 1 条）+ Σ「+N 射线条数」词缀（区间取上限、天赋按投入点数放大）；技能声明射线条数不受加成影响时按基础条数封顶；技能自带「每 1 射线条数，该技能额外 +N% 伤害」按本行实际条数折算；点击查看明细"),
            LinkedStat(DetailStatKind.ProjectileSplitCount, "抛射投射物分裂数量", "#58C6FF", "抛射投射物分裂数量 = 默认 0 + Σ「+N 抛射投射物分裂数量」固定值；点击查看明细"),
        });

        // 15) 战吼（3 行）
        var warcryGroup = new CalculatorStatGroupViewModel("战吼", "#F2C94C", new[]
        {
            LinkedStat(DetailStatKind.WarcryCooldownRecoverySpeed, "战吼技能冷却回复速度", "#58C6FF",
                "战吼技能冷却回复速度 = (100% + 「+N% 战吼技能冷却回复速度」普通提高% 合计) × Π(1 + 额外「战吼技能冷却回复速度」% ÷ 100)，行值显示扣除基础 100% 后的净增益；区间取上限、天赋按已投入点数放大；点击查看明细"),
            LinkedStat(DetailStatKind.WarcryEffect, "战吼技能的效果", "#E8C478",
                "战吼技能的效果 = (100% + 「+N% 战吼技能的效果」普通提高% 合计) × Π(1 + 额外「战吼技能的效果」% ÷ 100)，行值显示扣除基础 100% 后的净增益；区间取上限、天赋按已投入点数放大；点击查看明细"),
            LinkedStat(DetailStatKind.WarcryMinEnemyCount, "战吼至少影响的敌人数量", "#F27A4A",
                "战吼至少影响的敌人数量 = Σ「+N 战吼至少影响的敌人数量」固定加值（区间取上限、天赋按已投入点数放大）；战吼技能影响上限默认 8，核心天赋「大象无形」（战吼技能的影响上限变为 2 倍）使上限翻倍为 16；合计超过上限时不截断，行内显示「已超过上限」；点击查看明细"),
        });

        // 16) 光环&魔灵（4 行）
        var auraMagusGroup = new CalculatorStatGroupViewModel("光环&魔灵", "#7C8CFF", new[]
        {
            auraEffectStat,
            manaSealCompensationStat,
            spiritSourceEffectStat,
            magusMaxCountStat,
        });

        // 17) 灵药（3 行，末行为未实现占位）
        var elixirDurationStat = PlaceholderLinkedStat(DetailStatKind.ElixirSkillDuration, "灵药技能持续时间", "#58D6A4",
            "灵药技能持续时间：暂未实现（存在词缀「额外 ±N% 灵药技能效果持续时间」，尚未解析；后续按 (100% + 普通提高%) × 额外乘区 − 100% 实现）");
        var elixirGroup = new CalculatorStatGroupViewModel("灵药", "#58D6A4", new[]
        {
            LinkedStat(DetailStatKind.ElixirChargeProgressPerSecond, "灵药每秒充能进度", "#58D6A4", "灵药每秒充能进度 = Σ「灵药技能每秒获得 N 充能进度」固定值（区间取上限、天赋按投入点数放大）；点击查看明细"),
            elixirSkillEffectStat,
            elixirDurationStat,
        });

        // 18) 冰结&麻痹（4 行）
        var frostParalysisGroup = new CalculatorStatGroupViewModel("冰结&麻痹", "#58C6FF", new[]
        {
            LinkedStat(DetailStatKind.FrostbiteEffect, "冰结效果", "#58C6FF",
                "冰结效果 = (100% + 通用冰结效果提高%) × 额外乘区，行值显示扣除基础 100% 后的净增益；仅统计通用「冰结效果」词缀，周围友军 / 条件归属文本不计入；实际冰结效果参与冰结增伤乘区（冰结值 ÷ 100 × 实际冰结效果）"),
            LinkedStat(DetailStatKind.FrostbiteValue, "冰结值", "#4CC2FF",
                "冰结值 = min(基础 10 + 通用「+N 冰结值上限」词缀合计, 冰结值上限)；上限默认 120，持有「冰结值可以突破最大上限，最高 200 点」时提高到 200；行值直接显示最终冰结值；达到 100 点时敌人被冰封"),
            LinkedStat(DetailStatKind.ParalysisEffect, "麻痹效果", "#E8C34A",
                "麻痹效果 = (100% + 通用麻痹效果提高%) × 额外乘区，行值显示扣除基础 100% 后的净增益；仅统计通用「麻痹效果」词缀，条件触发 / 技能专属 / 范围光环文本不计入；实际麻痹效果参与麻痹增伤（每层 5% × 实际麻痹效果 ÷ 100 × 层数，仅闪电元素）"),
            LinkedStat(DetailStatKind.ParalysisPerStackExtra, "每层麻痹额外增伤", "#F2C94C",
                "每层麻痹额外增伤 = 5% ×（100% + 麻痹效果净增益%）÷ 100；麻痹总增伤 = 每层麻痹额外增伤 × 麻痹层数（仅闪电元素）；点击查看明细"),
        });

        // 19) 召唤物（13 行）
        var summonGroup = new CalculatorStatGroupViewModel("召唤物", "#7C8CFF", new[]
        {
            LinkedStat(DetailStatKind.SummonBaseFlat, "召唤物基础点伤", "#7C8CFF",
                "召唤物基础点伤：读取 tlidb 编年史 Minion /60 页签的 damage 列，按所选召唤技能等级取值（不读取角色武器与角色技能面板）"),
            LinkedStat(DetailStatKind.SummonSkillMultiplier, "召唤物技能倍率", "#58C6FF",
                "召唤物技能倍率：Minion 数据中召唤物基础技能（MinionSkills[0]，如烈焰挥舞）的伤害倍率%"),
            LinkedStat(DetailStatKind.SummonSpeed, "召唤物速度", "#7C8CFF",
                "召唤物速度 = 基础速度（召唤物基础技能施法/攻击速度）× (1 + 召唤物速度提高%) × 额外乘区"),
            LinkedStat(DetailStatKind.SummonDamageBonus, "召唤物伤害提高", "#E8C478",
                "召唤物伤害提高：仅统计含「召唤物」文本的普通伤害词缀（含匹配召唤物伤害类型的元素/腐蚀伤害词缀）"),
            LinkedStat(DetailStatKind.SummonExtraDamageBonus, "额外召唤物伤害", "#F2994A",
                "额外召唤物伤害：含「召唤物」文本的额外伤害词缀独立相乘后的折算净增益"),
            LinkedStat(DetailStatKind.SummonCritChance, "召唤物暴击率", "#F2C94C",
                "召唤物暴击率 = clamp((Minion 暴击值 + 固定召唤物暴击值) × (1 + 召唤物暴击值提高%) × 额外乘区 ÷ 100, 0, 100)"),
            LinkedStat(DetailStatKind.SummonCritDamage, "召唤物暴击伤害", "#F2994A",
                "召唤物暴击伤害 = Minion 基础暴击伤害 150% + 「召唤物暴击伤害」词缀百分点（额外词缀另乘）；行值按原始口径显示（基础 150% 显示为 150%，不扣除基础 100%）"),
            LinkedStat(DetailStatKind.SummonCount, "召唤物数量", "#58D6A4",
                "召唤物数量 = 技能描述最大召唤数 + 「+N 召唤物数量上限」；召唤物总秒伤按数量乘算"),
            LinkedStat(DetailStatKind.SummonDps, "召唤物秒伤", "#F27A4A",
                "召唤物秒伤 = 基础点伤 × 技能倍率% × 速度 × (1 + 召唤物伤害提高%) × 额外召唤物伤害乘区 × 暴击期望 × 召唤物数量；仅「计算模式」为召唤物时计入"),
            LinkedStat(DetailStatKind.SummonMaxLife, "召唤物生命", "#58D6A4", "召唤物生命 = Minion 表 hp ×（1 + 召唤物最大生命%）；点击查看明细"),
            LinkedStat(DetailStatKind.SummonMoveSpeed, "召唤物移动速度", "#58C6FF", "召唤物移动速度 = Σ「+N% 召唤物移动速度」（默认 0%）；点击查看明细"),
            LinkedStat(DetailStatKind.SummonSkillRange, "召唤物技能范围", "#E8C478", "召唤物技能范围 = Σ「+N% 召唤物技能范围」；仅召唤物模式下核心技能范围使用该类词缀，不再使用角色词缀；点击查看明细"),
            LinkedStat(DetailStatKind.DominancePerSecond, "每秒统御值", "#58C6FF",
                "每秒统御值 = Σ「每秒统御值增加 N 点」固定值（区间取上限、天赋按投入点数放大）；点击查看明细"),
        });

        // 20) 魔灵（6 行）
        var magusGroup = new CalculatorStatGroupViewModel("魔灵", "#7C8CFF", new[]
        {
            LinkedStat(DetailStatKind.MagusInitialGrowth, "魔灵初始生长值", "#7C8CFF", "魔灵初始生长值 = Σ「魔灵 +N 初始生长值」固定值；点击查看明细"),
            magusMaxCountStat,
            LinkedStat(DetailStatKind.EnhancedSkillChance, "强化技能使用几率", "#E8C478",
                "强化技能使用几率 = Σ「魔灵 +N% 强化技能使用几率」百分点（区间取上限、天赋按投入点数放大，不封顶）；点击查看明细"),
            LinkedStat(DetailStatKind.UltimateSkillCooldownRecoverySpeed, "魔灵终极技能冷却回复速度", "#58C6FF",
                "魔灵终极技能冷却回复速度 = (100% + 普通「+N% 魔灵终极技能冷却回复速度」合计) × 额外乘区，行值显示净增益；点击查看明细"),
            LinkedStat(DetailStatKind.UltimateSkillDamage, "魔灵终极技能伤害", "#F27A4A",
                "魔灵终极技能伤害 = (100% + 普通「+N% 魔灵终极技能伤害和终极技能造成的异常伤害」合计) × 额外乘区，行值显示净增益；点击查看明细"),
            spiritSourceEffectStat,
        });

        // 21) 免疫（13 行；原「击退」免疫行已从菜单移除、计算保留）
        var immuneGroup = new CalculatorStatGroupViewModel("免疫", "#7C8CFF", new[]
        {
            LinkedStat(DetailStatKind.ImmuneFrostbite, "冰结", "#58C6FF", ImmuneToolTip("冰结")),
            LinkedStat(DetailStatKind.ImmuneFreeze, "冰封", "#4CC2FF", ImmuneToolTip("冰封")),
            LinkedStat(DetailStatKind.ImmuneStun, "瘫痪", "#E8C478", ImmuneToolTip("瘫痪")),
            LinkedStat(DetailStatKind.ImmuneWeakness, "虚弱", "#B38CFF", ImmuneToolTip("虚弱")),
            LinkedStat(DetailStatKind.ImmuneSlow, "减速", "#58D6A4", ImmuneToolTip("减速")),
            LinkedStat(DetailStatKind.ImmuneTaunt, "嘲讽", "#F27A4A", ImmuneToolTip("嘲讽")),
            LinkedStat(DetailStatKind.ImmuneBlind, "致盲", "#7C8CFF", ImmuneToolTip("致盲")),
            LinkedStat(DetailStatKind.ImmuneIgnite, "点燃", "#FF7A45", ImmuneToolTip("点燃")),
            LinkedStat(DetailStatKind.ImmuneParalysis, "麻痹", "#F2C94C", ImmuneToolTip("麻痹")),
            LinkedStat(DetailStatKind.ImmuneWither, "凋零", "#C478F2", ImmuneToolTip("凋零")),
            LinkedStat(DetailStatKind.ImmuneTrauma, "创伤", "#D64545", ImmuneToolTip("创伤")),
            LinkedStat(DetailStatKind.ImmuneCurse, "诅咒", "#C478F2", ImmuneToolTip("诅咒")),
            LinkedStat(DetailStatKind.CritDamageReduction, "暴击伤害减免", "#D64545", "暴击伤害减免 = Σ「+N% 暴击伤害减免」百分比合计（区间取上限、天赋按投入点数放大）；点击查看明细"),
        });

        // 登记各菜单标识：计算页按所选技能 / 计算模式 / 技能模式 / 派生数值判定菜单显隐（规则见 CalculatorMenuRules）
        _coreGroup.SetMenu(CalculatorMenu.Core);
        _attackGroup.SetMenu(CalculatorMenu.Attack);
        _spellGroup.SetMenu(CalculatorMenu.Spell);
        _dotGroup.SetMenu(CalculatorMenu.Dot);
        survivalGroup.SetMenu(CalculatorMenu.Survival);
        survivalStateGroup.SetMenu(CalculatorMenu.SurvivalState);
        otherGroup.SetMenu(CalculatorMenu.Other);
        spellBurstGroup.SetMenu(CalculatorMenu.SpellBurst);
        tangleGroup.SetMenu(CalculatorMenu.Tangle);
        comboGroup.SetMenu(CalculatorMenu.Combo);
        deteriorationGroup.SetMenu(CalculatorMenu.Deterioration);
        multistrikeGroup.SetMenu(CalculatorMenu.Multistrike);
        ailmentGroup.SetMenu(CalculatorMenu.Ailment);
        groundGroup.SetMenu(CalculatorMenu.Ground);
        projectileGroup.SetMenu(CalculatorMenu.Projectile);
        warcryGroup.SetMenu(CalculatorMenu.Warcry);
        auraMagusGroup.SetMenu(CalculatorMenu.AuraMagus);
        elixirGroup.SetMenu(CalculatorMenu.Elixir);
        frostParalysisGroup.SetMenu(CalculatorMenu.FrostParalysis);
        summonGroup.SetMenu(CalculatorMenu.Summon);
        magusGroup.SetMenu(CalculatorMenu.Magus);
        immuneGroup.SetMenu(CalculatorMenu.Immune);

        // 2027-01-02「贯注」菜单：仅选择贯注技能时显示；与普通菜单及增益模式并存，复用同一实例保留折叠状态
        _focusGroup = new CalculatorStatGroupViewModel("贯注", "#58C6FF", new[]
        {
            LinkedStat(DetailStatKind.FocusChannelSpeedSum, "贯注速度", "#58C6FF",
                "贯注速度 = Σ 词缀「+N% 贯注速度」+ 所选技能有效辅助「被辅助技能 +N% 贯注速度」；行值为普通提高合计百分点，不含额外乘区；点击查看明细"),
            LinkedStat(DetailStatKind.FocusExtraChannelSpeedFactor, "额外贯注速度", "#C478F2",
                "额外贯注速度 = Π(1 + 每条「额外 +N% 贯注速度」÷ 100) 的乘积；与「贯注速度合」共同决定实际贯注速度倍率；点击查看明细"),
            LinkedStat(DetailStatKind.FocusExtraTriggerChance, "额外贯注几率", "#E8C478",
                "额外贯注几率 = 凡夫的梦「触发贯注技能时有 N% 几率额外触发一次；对贯注速度加成的 M% 作用于额外触发几率」按实际贯注速度净增益换算，封顶 100%；点击查看明细"),
            LinkedStat(DetailStatKind.FocusChargePerGain, "每次贯注值", "#F27A4A",
                "每次贯注值 = min(100, 技能描述基础获得贯注值 × 有效贯注速度倍率)；贯注值上限 100，溢出值无效；寒冰贯注充能倍率最多 +200%；点击查看明细"),
            LinkedStat(DetailStatKind.FocusTriggersPerSecond, "每秒触发次数", "#58D6A4",
                "每秒触发次数按技能描述建模：充满 100 点所需充能次数 = ceil(100 ÷ 每次贯注值)，有效充能速率 = 充能事件频率 × (100 ÷ 所需次数)，再按消耗 / 内置间隔 / 凡夫的梦额外触发几率折算；点击查看明细"),
        })
        {
            IsExpanded = true,
        };
        _focusGroup.SetMenu(CalculatorMenu.Focus);

        CalculationGroups = new[]
        {
            _coreGroup,
            _focusGroup,
            _attackGroup,
            _spellGroup,
            _dotGroup,
            survivalGroup,
            survivalStateGroup,
            otherGroup,
            spellBurstGroup,
            tangleGroup,
            comboGroup,
            deteriorationGroup,
            multistrikeGroup,
            ailmentGroup,
            groundGroup,
            projectileGroup,
            warcryGroup,
            auraMagusGroup,
            elixirGroup,
            frostParalysisGroup,
            summonGroup,
            magusGroup,
            immuneGroup,
        };

        // 旧菜单行 / 仅增益模式行：本次不常驻普通菜单，但仍建立 VM 以承接 LinkedCalcRowMap 的结果与明细弹窗。
        _ = LinkedStat(DetailStatKind.DotTotalFlat, "持续点伤", "#E8C478", "持续点伤 = 五系技能持续点伤 + 创伤点伤 + 点燃点伤 + 凋零点伤，作为持续伤害秒伤的基础点伤（已从菜单移除展示）");
        _ = LinkedStat(DetailStatKind.DotDamageBonus, "持续伤害加成", "#E8C478", "持续伤害加成 = Σ「+N% 持续伤害」非额外词缀（区间取上限、天赋按投入点数放大），与通用「伤害」等普通增伤同池相加；仅「计算模式」为持续时生效（已从菜单移除展示）");
        _ = LinkedStat(DetailStatKind.DotElementDamageBonus, "元素持续伤害加成", "#FF7A45", "元素持续伤害加成 = Σ「+N% 火焰持续伤害」等元素限定词缀，仅作用于对应元素的持续池（已从菜单移除展示）");
        _ = LinkedStat(DetailStatKind.DotExtraDamageBonus, "额外持续伤害加成", "#F27A4A", "额外持续伤害加成 = Π(1 + 每条「额外 …% 持续伤害」% ÷ 100) − 1；独立乘区，与通用额外伤害乘区相乘后作用于持续伤害秒伤；仅「计算模式」为持续时生效（已从菜单移除展示）");
        _ = LinkedStat(DetailStatKind.DotAggravationExtraDamage, "加剧额外增伤", "#E5484D", "加剧额外增伤 = 每秒加剧值 ÷ 100 × (1 + 加剧效果) × Π(1 + 额外加剧效果)，以额外持续伤害百分点展示（已从菜单移除展示）");
        _ = LinkedStat(DetailStatKind.SpacetimeElapseBonus, "时空流逝·特性增伤", "#F5BE55", "时空流逝·特性增伤（已从菜单移除展示）");
        _ = LinkedStat(DetailStatKind.TangleCount, "纠缠数量", "#58C6FF", "纠缠数量（旧综合行，已拆分为「纠缠」菜单 3 行，不再展示）");
        _ = LinkedStat(DetailStatKind.MarkEffect, "标记效果", "#E8C478", "标记效果（已从菜单移除展示）");
        _ = LinkedStat(DetailStatKind.UltimateSkillAilmentDamage, "魔灵终极技能异常伤害", "#C478F2", "魔灵终极技能异常伤害（已从菜单移除展示）");
        _ = LinkedStat(DetailStatKind.ImmuneKnockback, "击退", "#D6A85A", ImmuneToolTip("击退"));
        // 仅增益模式「增益」菜单使用（普通菜单不展示）
        _ = LinkedStat(DetailStatKind.SkillEffectDuration, "技能效果持续时间", "#58D6A4",
            "技能效果持续时间 = (100% + 通用技能效果持续时间提高%) × 额外乘区，行值显示扣除基础 100% 后的净增益；仅统计通用词缀，地面 / 战吼 / 异常状态等专项持续时间不计入；位于「增益」菜单");
        _ = LinkedStat(DetailStatKind.CooldownRecoverySpeed, "冷却回复速度", "#58C6FF",
            "冷却回复速度 = (100% + 通用冷却回复速度提高%) × 额外乘区，行值显示扣除基础 100% 后的净增益；仅统计通用词缀，位移 / 战吼 / 召唤物等专项冷却回复速度不计入；位于「增益」菜单");
        _ = LinkedStat(DetailStatKind.ChargePointCap, "充能点数上限", "#58C6FF",
            "充能点数上限 = 默认 1 + 通用「+N 充能点数上限」+ 所选技能标签匹配的「+N 战吼/回复/位移技能充能点数上限」；位于「增益」菜单；点击查看明细");
        // 增益模式「增益」菜单基础 5 行（普通菜单不展示）：必须先登记 VM，供 ApplyComputationResult 按 LinkedCalcRowMap 回填数值
        _ = LinkedStat(DetailStatKind.BuffChargePoints, "充能点数", "#58C6FF",
            "增益模式充能点数 = 技能基础充能点数 + 通用「+N 充能点数上限」+ 匹配标签的充能点数上限 + 所选技能有效辅助「被辅助技能 +N 充能点数上限」；位于「增益」菜单；点击查看明细");
        _ = LinkedStat(DetailStatKind.BuffDuration, "持续时间", "#58D6A4",
            "增益模式持续时间 = 技能描述基础持续时间 ×（1 + 持续时间提高%）× 额外乘区；位于「增益」菜单；点击查看明细");
        _ = LinkedStat(DetailStatKind.BuffCooldown, "冷却时间", "#58C6FF",
            "增益模式冷却时间 = 技能描述基础冷却时间 ÷（1 + 冷却回复速度%）×（1 + 额外冷却回复速度%）；位于「增益」菜单；点击查看明细");
        _ = LinkedStat(DetailStatKind.BuffLifeRegenPerSecond, "每秒恢复生命", LifeAccentHex,
            "增益模式每秒恢复生命：技能「在 N 秒内回复 X% 最大生命 / X 生命」按持续时间折算为每秒回复量；位于「增益」菜单；点击查看明细");
        _ = LinkedStat(DetailStatKind.BuffManaRegenPerSecond, "每秒魔力回复", ManaAccentHex,
            "增益模式每秒魔力回复：技能「在 N 秒内回复 X% 最大魔力 / X 魔力」按持续时间折算为每秒回复量；位于「增益」菜单；点击查看明细");

        _normalCalculationGroups = CalculationGroups;
        _buffGroup = new CalculatorStatGroupViewModel("增益", "#E8C478", Array.Empty<CalculatorStatValueViewModel>())
        {
            // 增益模式仅显示「增益」一个菜单，默认展开（否则页面无可见内容）
            IsExpanded = true,
        };
        _buffGroup.SetMenu(CalculatorMenu.Buff);
        CalcRootSummary = $"{CalculationGroups.Count} 个分类 · {CalculationGroups.Sum(g => g.Items.Count)} 项指标";

        // 药香师特性数值与计算规则面板（仅在当期英雄为药香师时显示）
        SagePanel = new SageTraitPanelViewModel(_state);
        _state.SageTraits.PropertyChanged += OnSageTraitsChanged;
        HeroTraitConfig = new HeroTraitConfigViewModel(_state);

        // 性能优化：不在构造时全量计算词缀，等首次切换到「计算」页签时再按需计算
        _state.PropertyChanged += OnStateChanged;
    }

    private static string ImmuneToolTip(string statusName)
        => $"是否免疫「{statusName}」：完全免疫或百分比避免合计 ≥ 100% 时显示「免疫」，否则显示百分比数值（如 26%）；" +
           "元素异常 = 点燃 / 冰结 / 冰封 / 麻痹；控制类状态 = 冰结 / 冰封 / 瘫痪 / 击退 / 虚弱 / 减速 / 嘲讽 / 致盲；" +
           "「免疫异常状态」计入点燃 / 冰结 / 冰封 / 麻痹 / 凋零 / 创伤；本免疫仅展示，不计入生存与秒伤；点击查看明细";

    /// <summary>占位计算行（持续 / 其他 分组）：只展示名称与 "--"，不可点击、不参与计算（默认 ToolTip 说明「当前仅展示界面占位，尚未接入实际计算逻辑」）。</summary>
    private static CalculatorStatValueViewModel PlaceholderStat(string name, string accentHex)
        => new(name, accentHex);

    private bool _isTabActive;
    private bool _isDirty = true;
    private bool _isLoading;
    private bool _hasComputedOnce;
    private int _refreshVersion;
    private CancellationTokenSource? _refreshCts;

    private static readonly TimeSpan TabSwitchDelay = TimeSpan.FromMilliseconds(30);
    private static readonly TimeSpan DebounceDelay = TimeSpan.FromMilliseconds(120);

    /// <summary>「计算」页签当前是否处于选中可见状态（非选中时不做后台词缀计算）。</summary>
    public bool IsTabActive => _isTabActive;

    /// <summary>切回「计算」页且存在其他页签变更时，Loading 遮罩是否显示中。</summary>
    public bool IsLoading
    {
        get => _isLoading;
        private set
        {
            if (SetProperty(ref _isLoading, value))
            {
                OnPropertyChanged(nameof(IsNotLoading));
            }
        }
    }

    /// <summary>供界面绑定「非 Loading」状态使用。</summary>
    public bool IsNotLoading => !IsLoading;

    /// <summary>Loading 遮罩主提示文案。</summary>
    public string LoadingText => "正在计算其他页面的变更，请稍候…";

    /// <summary>Loading 遮罩副提示文案。</summary>
    public string LoadingSubText => "正在汇总角色、装备、技能、天赋、神格、契灵、宿命与异度棱镜的最新词缀并刷新计算数据";

    /// <summary>是否有尚未反映到计算页的变更（供状态检查与测试使用）。</summary>
    public bool HasPendingChanges => _isDirty;

    /// <summary>已完成并应用到界面的全量词缀计算次数（性能诊断用）。</summary>
    public int CalculationCount { get; private set; }

    /// <summary>最近一次后台计算异常（仅诊断/测试观测用，正常为 null）。</summary>
    public Exception? LastBackgroundError { get; private set; }

    /// <summary>
    /// 由主窗口页签选中状态驱动：切到「计算」页且有未应用变更时显示 Loading 并在后台线程计算；
    /// 无变更则直接切换、不重算也不弹 Loading。切离「计算」页立即取消/作废未完成后台任务、收起 Loading 并关闭明细弹窗。
    /// </summary>
    public void SetTabActive(bool isActive)
    {
        if (_isTabActive == isActive)
        {
            return;
        }

        _isTabActive = isActive;
        if (isActive)
        {
            if (_isDirty || !_hasComputedOnce)
            {
                ScheduleRefresh(TabSwitchDelay, showLoading: true);
            }
        }
        else
        {
            CancelPendingRefresh();
            IsLoading = false;
            if (IsDetailOpen)
            {
                IsDetailOpen = false;
            }
        }
    }

    private void CancelPendingRefresh()
    {
        _refreshVersion++;
        _refreshCts?.Cancel();
        _refreshCts = null;
    }

    private void ScheduleRefresh(TimeSpan delay, bool showLoading)
    {
        int version = ++_refreshVersion;
        _refreshCts?.Cancel();
        var cts = new CancellationTokenSource();
        _refreshCts = cts;
        if (showLoading || IsLoading)
        {
            IsLoading = true;
        }

        _ = RunRefreshAsync(version, cts, delay);
    }

    private async Task RunRefreshAsync(int version, CancellationTokenSource cts, TimeSpan delay)
    {
        try
        {
            // 1. 去抖等待：连续多次状态变更合并为一轮；同时让出 UI 线程先渲染 Loading 遮罩与旋转动画
            if (delay > TimeSpan.Zero)
            {
                await Task.Delay(delay, cts.Token).ConfigureAwait(true);
            }

            if (cts.IsCancellationRequested || version != _refreshVersion || !_isTabActive)
            {
                return;
            }

            // 2. 在 UI 线程采集不可变快照（只读文本/数值，不跑正则扫描；BuildAffixListBuilder 为纯字符串汇总）
            BuildAffixList list = BuildAffixListBuilder.Build(_state);
            HeroTraitSnapshot? heroTraits = HeroTraitSnapshot.Capture(_state);
            (IReadOnlyList<CalculatorSkillOptionViewModel> options, CalculatorSkillOptionViewModel? selected) =
                ResolveSkillSelection(list, heroTraits?.HeroId ?? _state.SelectedHeroId, heroTraits?.SelectedRevivalAffixId);
            // 记录当前所选技能，供幸运来源识别（当前技能及其挂载辅助技能文本）与配置页锁定刷新
            _state.SetSelectedCalculatorSkill(selected?.SkillId, selected?.RowIndex ?? -1, selected?.IsPassive ?? false);
            SpecialSkillDefinition? specialSkill = selected?.SpecialSkill;
            Skill? skill = selected is null
                ? null
                : specialSkill is not null ? specialSkill.ToSkillView()
                : selected.DerivedSkill ?? SkillDatabase.Default.Find(selected.SkillId);
            bool skillIsPassive = selected?.IsPassive ?? false;
            int skillLevel = selected is null
                ? 0
                : specialSkill is not null ? specialSkill.BaseLevel : _state.Skills.GetSkillLevel(skillIsPassive, selected.RowIndex);
            (AttackWeaponSnapshot? weapon, AttackWeaponSnapshot? offhandWeapon) = AttackWeaponSnapshot.CaptureDualWield(_state.Equipment);

            var supports = new List<(Skill Support, int Level)>();
            // 专属辅助（华贵 / 崇高）所选 Tier 档位与 roll 比例：SkillId -> Tier / 各区间比例（按所选技能的技能页辅助槽采集）
            var supportTiers = new Dictionary<string, int>(StringComparer.Ordinal);
            var supportRolls = new Dictionary<string, IReadOnlyList<double>>(StringComparer.Ordinal);
            if (selected is not null && specialSkill is null)
            {
                for (int slot = 0; slot < SkillLoadout.SupportSlotCount; slot++)
                {
                    // 发条核心占用第二辅助槽，保留存档原值，以便切换英雄后恢复。
                    if (slot == 1 && HomingFrostBolt.HasClock(heroTraits, skill?.Id, selected.RowIndex, skillIsPassive))
                        continue;
                    string? supportId = _state.Skills.GetSupport(skillIsPassive, selected.RowIndex, slot);
                    if (supportId is not null && SkillDatabase.Default.Find(supportId) is { } support)
                    {
                        supports.Add((support, _state.Skills.GetSupportLevel(skillIsPassive, selected.RowIndex, slot)));
                        supportTiers[support.Id] = _state.Skills.GetSupportTier(skillIsPassive, selected.RowIndex, slot);
                        IReadOnlyList<double> rolls = _state.Skills.GetSupportRolls(skillIsPassive, selected.RowIndex, slot);
                        if (rolls.Count > 0)
                        {
                            supportRolls[support.Id] = rolls;
                        }
                    }
                }
            }

            var bolt = new FrostBoltConditions();
            var elixirSkills = new List<ElixirRegenSkillSnapshot>();
            for (int row = 0; row < SkillLoadout.ActiveRowCount; row++)
            {
                string? elixirId = _state.Skills.GetSkill(isPassive: false, row);
                if (elixirId is null)
                {
                    continue;
                }

                if (elixirId is HomingFrostBolt.Vault or HomingFrostBolt.Selves
                    && HomingFrostBolt.HasClock(heroTraits, skill?.Id, selected?.RowIndex ?? -1, skillIsPassive))
                {
                    double LocalBonus(string id, string stat)
                    {
                        for (int i = 0; i < SkillLoadout.SupportSlotCount; i++)
                        {
                            if (_state.Skills.GetSupport(false, row, i) != id
                                || SkillDatabase.Default.Find(id) is not { } gem) continue;
                            int level = _state.Skills.GetSupportLevel(false, row, i);
                            var match = System.Text.RegularExpressions.Regex.Match(gem.TextAt(level),
                                @"([0-9.]+)%\s*" + stat);
                            if (double.TryParse(match.Groups[1].Value, System.Globalization.NumberStyles.Float,
                                System.Globalization.CultureInfo.InvariantCulture, out double value)) return value;
                        }
                        return 0;
                    }
                    double cd = LocalBonus("Cooldown_Reduction", "冷却回复速度");
                    double dur = LocalBonus("Extended_Duration", "持续时间");
                    bolt = elixirId == HomingFrostBolt.Vault
                        ? bolt with { VaultEquipped = true, VaultRecovery = cd, VaultDuration = dur }
                        : bolt with { SelvesEquipped = true, SelvesRecovery = cd, SelvesDuration = dur };
                }

                if (SkillDatabase.Default.Find(elixirId) is { } activeSkill
                    && activeSkill.HasTag(SageTraitCalculator.ElixirTag)
                    && activeSkill.HasTag("回复"))
                {
                    elixirSkills.Add(new ElixirRegenSkillSnapshot(
                        activeSkill.Id, activeSkill.Name,
                        _state.Skills.GetSkillLevel(isPassive: false, row),
                        activeSkill.TextAt(_state.Skills.GetSkillLevel(isPassive: false, row))));
                }
            }

        var passiveReservationInputs = new List<PassiveSkillReservationInput>();
        IReadOnlyList<SkillLevelBonusSource> levelSources = SkillLevelResolver.CollectSources(list);
        PassiveSkillReservationInput? BuildReservationInput(bool isPassiveRow, int row, bool isActiveSlot)
        {
            string? rowSkillId = _state.Skills.GetSkill(isPassiveRow, row);
            if (string.IsNullOrEmpty(rowSkillId)) return null;
            Skill? rowSkill = SkillDatabase.Default.Find(rowSkillId);
            if (rowSkill is null) return null;
            int rowLevel = SkillLevelResolver.Resolve(
                rowSkill, _state.Skills.GetSkillLevel(isPassiveRow, row),
                allSources: levelSources, isCoreSkill: !isPassiveRow && row == 0).EffectiveLevel;
            var rowSupports = new List<(string SupportId, int Level)>();
            var rowSupportTiers = new Dictionary<string, int>(StringComparer.Ordinal);
            var rowSupportRolls = new Dictionary<string, IReadOnlyList<double>>(StringComparer.Ordinal);
            for (int slot = 0; slot < SkillLoadout.SupportSlotCount; slot++)
            {
                string? supportId = _state.Skills.GetSupport(isPassiveRow, row, slot);
                if (!string.IsNullOrEmpty(supportId)
                    && SkillDatabase.Default.Find(supportId) is { } supportSkill)
                {
                    int supportLevel = SkillLevelResolver.Resolve(
                        supportSkill, _state.Skills.GetSupportLevel(isPassiveRow, row, slot),
                        allSources: levelSources).EffectiveLevel;
                    rowSupports.Add((supportId, supportLevel));
                    rowSupportTiers[supportId] = _state.Skills.GetSupportTier(isPassiveRow, row, slot);
                    IReadOnlyList<double> rolls = _state.Skills.GetSupportRolls(isPassiveRow, row, slot);
                    if (rolls.Count > 0)
                    {
                        rowSupportRolls[supportId] = rolls;
                    }
                }
            }

            return new PassiveSkillReservationInput(
                rowSkillId, rowLevel, rowSupports, row, rowSupportTiers, rowSupportRolls, isActiveSlot);
        }

        for (int passiveRow = 0; passiveRow < SkillLoadout.PassiveRowCount; passiveRow++)
        {
            if (BuildReservationInput(isPassiveRow: true, passiveRow, isActiveSlot: false) is { } passiveInput)
            {
                passiveReservationInputs.Add(passiveInput);
            }
        }

        // 2027-01-02 博闻强识：主动技能槽（含核心技能位）装备的贯注被动同样保留 20% 魔力封印，
        // 并受「+50% 贯注技能魔力封印补偿」影响；不参与指向被动技能栏的词缀授予辅助（IsActiveSlot）。
        for (int activeRow = 0; activeRow < SkillLoadout.ActiveRowCount; activeRow++)
        {
            string? activeSkillId = _state.Skills.GetSkill(isPassive: false, activeRow);
            if (string.IsNullOrEmpty(activeSkillId)
                || SkillDatabase.Default.Find(activeSkillId) is not { } activeSlotSkill
                || !TalentUnlockRules.IsFocusSkill(activeSlotSkill))
            {
                continue;
            }

            if (BuildReservationInput(isPassiveRow: false, activeRow, isActiveSlot: true) is { } activeInput)
            {
                passiveReservationInputs.Add(activeInput);
            }
        }

            var input = new CalculatorComputationInput(
                list,
                _state.Level,
                _state.EnemyLevel,
                _state.Strength,
                _state.Intelligence,
                _state.Dexterity,
                selected?.SkillId,
                selected?.RowIndex ?? -1,
                skill,
                skillLevel,
                weapon,
                BlessingSnapshot.Capture(_state),
                _state.MonsterArmor,
                _state.MonsterResistancePercent,
                _selectedSkillMode.Mode,
                supports,
                _state.IsMonsterFrostbitten,
                heroTraits,
                _state.IsDamageLuckyEnabled,
                _state.IsDamageSuperLuckyEnabled,
                _state.IsMonsterParalyzed,
                _state.MonsterParalysisStacks,
                OffhandWeapon: offhandWeapon,
                SpecialSkill: specialSkill,
                IsStationary: _state.IsStationary,
                IsNearEnemyCombat: _state.IsNearEnemyCombat,
                HasActiveCurseSkill: HasActiveCurseSkillInRows(),
                ActiveCurseSkillCount: ActiveCurseSkillCountInRows(),
                ElixirSkills: elixirSkills,
                SpellBurstTriggersPerSecond: _state.SpellBurstTriggersPerSecond,
                Statuses: new StatusConfig(
                    MonsterParalysisControl: _state.IsMonsterParalysisControl,
                    MonsterFrail: _state.IsMonsterFrail,
                    MonsterFireInfiltration: _state.IsMonsterFireInfiltration,
                    MonsterLightningInfiltration: _state.IsMonsterLightningInfiltration,
                    MonsterColdInfiltration: _state.IsMonsterColdInfiltration,
                    CharacterSpellAggression: _state.IsCharacterSpellAggression,
                    CharacterAttackAggression: _state.IsCharacterAttackAggression,
                    CharacterFerocity: _state.IsCharacterFerocity,
                    CharacterProfane: _state.IsCharacterProfane,
                    CharacterTorment: _state.IsCharacterTorment,
                    CharacterFightingWill: _state.IsCharacterFightingWill,
                    CharacterBlur: _state.IsCharacterBlur,
                    CharacterBarrier: _state.IsCharacterBarrier,
                    CharacterSwift: _state.IsCharacterSwift,
                    MonsterIgnited: _state.IsMonsterIgnited,
                    MonsterTrauma: _state.IsMonsterTrauma,
                    MonsterWithered: _state.IsMonsterWithered,
                    MonsterFrozen: _state.IsMonsterFrozen),
                CalcMode: _selectedCalcMode.Mode,
                SelectedSkillIsPassive: skillIsPassive,
                Dominance: _state.Dominance,
                RecentManaConsumed: _state.RecentManaConsumed,
                SealedMana: _state.SealedMana,
                SealedLife: _state.SealedLife,
                HasBond: _state.HasBond,
                BondStacks: _state.BondStacks,
                RecentIntelligentConstructSkillCast: _state.RecentIntelligentConstructSkillCast,
                RecentMagusSkillCast: _state.RecentMagusSkillCast,
                HasFortitude: _state.HasFortitude,
                FortitudeStacks: _state.FortitudeStacks,
                PassiveSkills: passiveReservationInputs,
                FrostBolt: bolt,
                ExcitementStacks: _state.ExcitementStacks,
                IsMoving: _state.IsMoving,
                SummonCount: _state.SummonCount,
                MagusSkillMode: _isMagusSkill ? _selectedSkillMode.MagusMode : MagusSkillMode.Normal,
                ComboSkillMode: _isComboSkill ? _selectedSkillMode.ComboMode : ComboSkillMode.Average,
                BreakSkillMode: _isBreakSkill ? _selectedSkillMode.BreakMode : BreakSkillMode.Normal,
                SpellSkillMode: _isSpellSkill ? _selectedSkillMode.SpellMode : SpellSkillMode.Normal,
                // 新状态（入定 / 王权 / 樊笼，2027-01-01）：配置页勾选与层数直接生效
                LayerStates: new LayerStateSnapshot(
                    _state.IsMeditationEnabled, _state.MeditationStacks,
                    _state.IsSovereigntyEnabled, _state.SovereigntyStacks,
                    _state.IsCageEnabled, _state.CageStacks),
                // 条件类词缀开关（2027-01-02）
                IsLifeNotFull: _state.IsLifeNotFull,
                IsManaNotFull: _state.IsManaNotFull,
                IsShieldNotFull: _state.IsShieldNotFull,
                IsSpellBurstCharging: _state.IsSpellBurstCharging,
                RecentExcitationSkillCast: _state.RecentExcitationSkillCast,
                IsLifeOrShieldAtLeastHalf: _state.IsLifeOrShieldAtLeastHalf,
                RecentCoreSkillCast: _state.RecentCoreSkillCast,
                NearbyEnemyCount: _state.NearbyEnemyCount,
                WarcryEnemyCount: _state.WarcryEnemyCount,
                SupportTiers: supportTiers,
                SupportRolls: supportRolls,
                RangerAmmoSupports: RangerSpecialAmmoSupportSnapshot.Capture(_state.Skills),
                LostLifePercent: _state.LostLifePercent);

            // 3. 后台线程执行纯函数计算（不触碰 BuildState / Loadout 等可变对象），UI 线程保持响应
            CalculatorComputationResult result = await Task.Run(() => CalculatorComputation.Compute(input), cts.Token).ConfigureAwait(true);

            if (cts.IsCancellationRequested || version != _refreshVersion || !_isTabActive)
            {
                return;
            }

            // 4. 回到 UI 线程一次性应用最新结果
            ApplyComputationResult(result, options, selected);
            _isDirty = false;
            _hasComputedOnce = true;
            CalculationCount++;
            OnPropertyChanged(nameof(HasPendingChanges));
        }
        catch (OperationCanceledException)
        {
            // 被更新一轮刷新或切离页签取消：直接丢弃
        }
        catch (Exception ex)
        {
            LastBackgroundError = ex;
            System.Diagnostics.Debug.WriteLine(ex);
        }
        finally
        {
            if (ReferenceEquals(_refreshCts, cts))
            {
                _refreshCts = null;
            }

            cts.Dispose();
            if (version == _refreshVersion)
            {
                IsLoading = false;
            }
        }
    }

    /// <summary>5 个主动技能栏中是否装配了带「诅咒」标签的技能（如胆怯），用于诅咒来源自动判定（在 UI 线程采集快照时调用）。</summary>
    private bool HasActiveCurseSkillInRows() => ActiveCurseSkillCountInRows() > 0;

    /// <summary>5 个主动技能栏中装配的带「诅咒」标签的技能数量（第七批：恶意锁链「锁链击中的敌人每受到 1 个诅咒效果影响」按此折算）。</summary>
    private int ActiveCurseSkillCountInRows()
    {
        int count = 0;
        for (int row = 0; row < SkillLoadout.ActiveRowCount; row++)
        {
            string? skillId = _state.Skills.GetSkill(isPassive: false, row);
            if (skillId is not null
                && SkillDatabase.Default.Find(skillId) is { } skill
                && skill.HasTag("诅咒"))
            {
                count++;
            }
        }

        return count;
    }

    private CalculatorStatValueViewModel LinkedStat(DetailStatKind kind, string name, string accentHex, string toolTip)
    {
        var vm = new CalculatorStatValueViewModel(
            name, accentHex, valueText: "--", isClickable: true,
            toolTipText: toolTip + "；点击查看关联的词缀明细",
            onClick: () => OpenDetail(kind));
        _linkedStatVms[kind] = vm;
        return vm;
    }

    /// <summary>注册一个不可点击的占位行（行值显示「未实现」，仍承接 LinkedCalcRowMap 的结果回填）。</summary>
    private CalculatorStatValueViewModel PlaceholderLinkedStat(DetailStatKind kind, string name, string accentHex, string toolTip)
    {
        var vm = new CalculatorStatValueViewModel(name, accentHex, valueText: "未实现", isClickable: false, toolTipText: toolTip);
        _linkedStatVms[kind] = vm;
        return vm;
    }

    /// <summary>「计算」根节点标题。</summary>
    public string CalcRootTitle => "计算";

    private string _calcRootSummary = string.Empty;

    /// <summary>「计算」根节点汇总文案（分类数与指标总数）。</summary>
    public string CalcRootSummary
    {
        get => _calcRootSummary;
        private set => SetProperty(ref _calcRootSummary, value);
    }

    /// <summary>「计算」根节点是否展开（默认展开）。</summary>
    public bool IsCalcRootExpanded
    {
        get => _isCalcRootExpanded;
        set => SetProperty(ref _isCalcRootExpanded, value);
    }

    /// <summary>「计算」下的 22 个平级分类（顺序与行配置见 docs/计算页设计.md；增益模式下仅显示「增益」分组）。</summary>
    public IReadOnlyList<CalculatorStatGroupViewModel> CalculationGroups
    {
        get => _calculationGroups;
        private set => SetProperty(ref _calculationGroups, value);
    }

    /// <summary>技能栏中已配置的主动技能选项（来自 <see cref="BuildState.Skills"/>）。</summary>
    public IReadOnlyList<CalculatorSkillOptionViewModel> SkillOptions
    {
        get => _skillOptions;
        private set => SetProperty(ref _skillOptions, value);
    }

    /// <summary>当前选择的技能（用于决定显示攻击伤害还是法术伤害）。</summary>
    public CalculatorSkillOptionViewModel? SelectedSkill
    {
        get => _selectedSkill;
        set
        {
            // 忽略下拉框在 ItemsSource 刷新瞬间的瞬态 null 回写（防止 TwoWay 绑定误触二次重算）
            if (value is null && SkillOptions.Count > 0)
            {
                return;
            }

            if (SetProperty(ref _selectedSkill, value))
            {
                _state.SetSelectedCalculatorSkill(value?.SkillId, value?.RowIndex ?? -1, value?.IsPassive ?? false);
                ApplySkillModeKind(value);
                OnPropertyChanged(nameof(HasSelectedSkill));
                ApplyModeRulesForSkill(ResolveSkillForMode(value));
                UpdateOutputGroupVisibility();
                if (IsDetailOpen && (TryGetBaseFlatTarget(_openDetailKind, out _, out _)
                    || _openDetailKind is DetailStatKind.CastsPerSecond or DetailStatKind.AttackSpeed or DetailStatKind.Dps
                        or DetailStatKind.AttackCritChance or DetailStatKind.AttackCritDamage
                        or DetailStatKind.SpellCritChance or DetailStatKind.SpellCritDamage))
                {
                    RefreshDetailContent();
                }

                // 切换技能同时影响「基础点伤」和「每秒施法速度」（基础施法速度），在后台合并重算后一起刷新
                if (_isTabActive)
                {
                    ScheduleRefresh(TabSwitchDelay, showLoading: false);
                }
            }
        }
    }

    public bool HasSelectedSkill => SelectedSkill is not null;

    /// <summary>
    /// 「计算模式」下拉选项（随所选技能变化）：持续专属技能只有「持续」、召唤专属技能只有「召唤物」、
    /// 其他技能为「直击 / 持续」；具体规则见 <see cref="SkillCalcModeRules"/>。
    /// </summary>
    public IReadOnlyList<CalcModeOption> CalcModeOptions
    {
        get => _calcModeOptions;
        private set => SetProperty(ref _calcModeOptions, value);
    }

    /// <summary>当前选中的计算模式（按技能白名单约束；持续模式下核心显示「持续秒伤」行）。</summary>
    public CalcModeOption SelectedCalcMode
    {
        get => _selectedCalcMode;
        set
        {
            CalcModeOption? next = value is null ? null : CalcModeOptions.FirstOrDefault(o => o.Mode == value.Mode);
            if (next is null)
            {
                return;
            }

            if (SetProperty(ref _selectedCalcMode, next))
            {
                OnPropertyChanged(nameof(ShowSkillModeSelector));
                UpdateOutputGroupVisibility();
                if (IsDetailOpen && _openDetailKind == DetailStatKind.ContinuousDps)
                {
                    RefreshDetailContent();
                }

                if (_isTabActive)
                {
                    ScheduleRefresh(TabSwitchDelay, showLoading: false);
                }
            }
        }
    }

    /// <summary>
    /// 按所选技能收敛「计算模式」可选集合与当前值：保留仍合法的模式，否则回退到该技能默认模式
    /// （持续专属 → 持续；召唤专属 → 召唤物；其他 → 直击）。不触发重算，由调用方刷新/调度。
    /// </summary>
    private void ApplyModeRulesForSkill(Skill? skill)
    {
        IReadOnlyList<DamageCalcMode> allowed = SkillCalcModeRules.AllowedModes(skill);
        CalcModeOption[] options = allowed.Select(CalcModeOption.FromMode).ToArray();
        if (!_calcModeOptions.SequenceEqual(options))
        {
            _calcModeOptions = options;
            OnPropertyChanged(nameof(CalcModeOptions));
        }

        CalcModeOption target = options.FirstOrDefault(o => o.Mode == _selectedCalcMode.Mode)
            ?? CalcModeOption.FromMode(SkillCalcModeRules.DefaultMode(skill));
        if (!ReferenceEquals(_selectedCalcMode, target))
        {
            _selectedCalcMode = target;
            OnPropertyChanged(nameof(SelectedCalcMode));
            OnPropertyChanged(nameof(ShowSkillModeSelector));
        }
    }

    private static Skill? ResolveSkillForMode(CalculatorSkillOptionViewModel? option)
    {
        if (option is null)
        {
            return null;
        }

        return option.SpecialSkill is { } special
            ? special.ToSkillView()
            : option.DerivedSkill ?? SkillDatabase.Default.Find(option.SkillId);
    }

    /// <summary>
    /// 「技能模式」下拉选项：投射物技能为「1 个投射物 / 所有投射物」；魔灵技能为「普通 / 强化 / 终极」
    /// （分别对应 MinionSkills 的基础技能 / 强化技能 / 终极技能）；其他技能隐藏该下拉。
    /// </summary>
    public IReadOnlyList<SkillModeOption> SkillModeOptions
    {
        get => _skillModeOptions;
        private set => SetProperty(ref _skillModeOptions, value);
    }

    /// <summary>当前技能模式（投射物技能取命中模式；魔灵技能取魔灵技能模式；切换后触发重算）。</summary>
    public SkillModeOption SelectedSkillMode
    {
        get => _selectedSkillMode;
        set
        {
            if (!SetProperty(ref _selectedSkillMode, value ?? _skillModeOptions[0]))
            {
                return;
            }

            // 技能模式（法术 · 普通 / 纠缠 / 迸发）决定「法术迸发」「纠缠」菜单显隐
            UpdateOutputGroupVisibility();
            if (IsDetailOpen)
            {
                RefreshDetailContent();
            }

            if (_isTabActive)
            {
                ScheduleRefresh(TabSwitchDelay, showLoading: false);
            }
        }
    }

    /// <summary>当前所选主动技能是否为投射物技能（控制「技能模式」下拉的投射物选项与霰弹命中倍率）。</summary>
    public bool IsProjectileSkill
    {
        get => _isProjectileSkill;
        private set => SetProperty(ref _isProjectileSkill, value);
    }

    /// <summary>当前所选主动技能是否为魔灵技能（控制「技能模式」下拉显示 普通 / 强化 / 终极）。</summary>
    public bool IsMagusSkill
    {
        get => _isMagusSkill;
        private set => SetProperty(ref _isMagusSkill, value);
    }

    /// <summary>当前所选技能是否为连携技能（标签「连携」）。</summary>
    public bool IsComboSkill
    {
        get => _isComboSkill;
        private set => SetProperty(ref _isComboSkill, value);
    }

    /// <summary>当前所选技能是否为破击技能（标签「破击」）。</summary>
    public bool IsBreakSkill
    {
        get => _isBreakSkill;
        private set => SetProperty(ref _isBreakSkill, value);
    }

    /// <summary>当前所选技能是否为法术主动技能（标签「法术」）。</summary>
    public bool IsSpellSkill
    {
        get => _isSpellSkill;
        private set => SetProperty(ref _isSpellSkill, value);
    }

    /// <summary>是否显示「技能模式」下拉：投射物 / 魔灵 / 连携 / 破击 / 法术 任一适用时显示；增益计算模式下不显示。</summary>
    public bool ShowSkillModeSelector
        => (IsProjectileSkill || IsMagusSkill || IsComboSkill || IsBreakSkill || IsSpellSkill)
            && _selectedCalcMode.Mode != DamageCalcMode.Buff;

    /// <summary>
    /// 按所选技能切换「技能模式」下拉选项并收敛当前模式（2027-01-01；2027-01-02 增加法术模式门槛）：
    /// 投射物（1 个投射物 / 所有投射物）、魔灵（普通 / 强化 / 终极）、连携（平均 / 终结）、破击（普通 / 破击）、
    /// 法术（普通 / 纠缠 / 迸发）；多标签技能合并为一个下拉，选项为各模式组合（如「所有投射物 · 纠缠」）。
    /// 法术模式门槛：纠缠——选中技能已装备「法术纠缠」辅助，或英雄特性为最终之人（非核心技能仍被特性禁止）；
    /// 迸发——玩家法术迸发层数上限不为 0。不满足的模式从下拉选项移除，当前模式失效时回退（保留其他维度，优先回落「普通」）。
    /// </summary>
    private void ApplySkillModeKind(CalculatorSkillOptionViewModel? option)
    {
        Skill? skill = ResolveSkillForMode(option);
        IsProjectileSkill = skill is not null && skill.HasTag("投射物");
        IsMagusSkill = skill is not null && SummonMinionDatabase.Default.Find(skill.Id)?.IsMagus == true;
        IsComboSkill = SkillModeRules.IsComboSkill(skill);
        IsBreakSkill = SkillModeRules.IsBreakSkill(skill);
        IsSpellSkill = SkillModeRules.IsSpellSkill(skill);

        bool isUltimateOne = HeroTraitSnapshot.Capture(_state)?.IsTheUltimateOne == true;
        bool isCoreActiveSkill = option is not null && !option.IsPassive && option.RowIndex == 0;
        bool hasSpellTangle = HasSpellTangleSupportEquipped(option);
        (bool allowTangle, bool allowBurst) = SkillModeRules.AllowedSpellModes(
            skill, hasSpellTangle, isUltimateOne, isCoreActiveSkill, _lastSpellBurstCapStacks);
        IReadOnlyList<SkillModeOption> options = SkillModeOption.Build(
            IsProjectileSkill, IsMagusSkill, IsComboSkill, IsBreakSkill, IsSpellSkill, allowTangle, allowBurst);
        if (!_skillModeOptions.SequenceEqual(options))
        {
            _skillModeOptions = options;
            OnPropertyChanged(nameof(SkillModeOptions));
        }

        if (options.Count > 0 && !options.Contains(_selectedSkillMode))
        {
            // 当前模式失效：优先保留其他维度（投射物 / 魔灵 / 连携 / 破击）并回落法术「普通」，找不到再取首个选项
            _selectedSkillMode = options.FirstOrDefault(o =>
                    o.Mode == _selectedSkillMode.Mode
                    && o.MagusMode == _selectedSkillMode.MagusMode
                    && o.ComboMode == _selectedSkillMode.ComboMode
                    && o.BreakMode == _selectedSkillMode.BreakMode
                    && o.SpellMode == SpellSkillMode.Normal)
                ?? options[0];
            OnPropertyChanged(nameof(SelectedSkillMode));
        }

        OnPropertyChanged(nameof(ShowSkillModeSelector));
    }

    /// <summary>选中技能的辅助槽是否装备了「法术纠缠」辅助技能（Spell_Tangle）。</summary>
    private bool HasSpellTangleSupportEquipped(CalculatorSkillOptionViewModel? option)
    {
        if (option is null || option.IsSpecialSkill || option.RowIndex < 0)
        {
            return false;
        }

        for (int slot = 0; slot < SkillLoadout.SupportSlotCount; slot++)
        {
            if (TangleResolver.IsSpellTangleSupportId(_state.Skills.GetSupport(option.IsPassive, option.RowIndex, slot)))
            {
                return true;
            }
        }

        return false;
    }

    public string SkillSelectionHint
    {
        get => _skillSelectionHint;
        private set => SetProperty(ref _skillSelectionHint, value);
    }

    private (IReadOnlyList<CalculatorSkillOptionViewModel> Options, CalculatorSkillOptionViewModel? Selected) ResolveSkillSelection(
        BuildAffixList affixList, string? heroId, string? revivalAffixId = null)
    {
        string? prevId = SelectedSkill?.SkillId;
        int? prevRow = SelectedSkill?.RowIndex;
        // 2027-01-02 博闻强识：主动槽可同时出现「熔火贯注」（增益）与携带火石后的「熔火打击」派生（持续）选项，
        // 两者 SkillId / RowIndex 相同，保留选择时必须同时比对 IsFlintDerived。
        bool prevDerived = SelectedSkill?.IsFlintDerived ?? false;

        var db = SkillDatabase.Default;
        IReadOnlyList<SkillLevelBonusSource> levelSources = SkillLevelResolver.CollectSources(affixList);
        var list = new List<CalculatorSkillOptionViewModel>();
        for (int row = 0; row < SkillLoadout.ActiveRowCount; row++)
        {
            string? id = _state.Skills.GetSkill(isPassive: false, row);
            if (id is null) continue;
            Skill? skill = db.Find(id);
            if (skill is null) continue;
            // 2027-01-02 博闻强识：主动技能槽（含核心技能位）可装备贯注被动技能，按「被动 · 增益」口径显示与计算
            bool isFocusPassive = TalentUnlockRules.IsFocusSkill(skill);
            bool isAttack = !isFocusPassive && OutputRowVisibility.IsAttackSkill(skill);
            string kindText = isFocusPassive ? "被动" : isAttack ? "攻击" : skill.HasTag("法术") ? "法术" : "其他";
            int baseLevel = _state.Skills.GetSkillLevel(isPassive: false, row);
            SkillLevelSnapshot levelInfo = SkillLevelResolver.Resolve(skill, baseLevel, allSources: levelSources, isCoreSkill: row == 0);
            list.Add(new CalculatorSkillOptionViewModel(
                id, row, skill.Name, levelInfo.EffectiveLevel, isAttack, kindText, levelInfo.BaseLevel, levelInfo.BonusLevel,
                isPassive: false));
            // 主动技能槽中的「熔火贯注 / 精密 熔火贯注」辅助槽携带「熔火贯注：火石（华贵）」时，追加熔火打击派生选项
            if (isFocusPassive
                && FlameFocusFlintSkill.TryBuildForRow(_state.Skills, isPassive: false, row) is { } derived)
            {
                list.Add(new CalculatorSkillOptionViewModel(
                    id, row, skill.Name, levelInfo.EffectiveLevel, isAttack: false, kindText: "被动",
                    levelInfo.BaseLevel, levelInfo.BonusLevel, isPassive: false, derivedSkill: derived));
            }
        }

        // 被动技能栏中的召唤物技能（召唤火焰之灵 / 雷霆 / 寒冰 / 磐石 / 腐化之灵，kind=Passive）同样需要可在计算页选中；
        // 仅纳入召唤白名单内的被动技能，其他被动技能不进入计算页技能下拉。
        // 2027-01-02：被动「熔火贯注 / 精密 熔火贯注」所在行的辅助槽携带「熔火贯注：火石（华贵）」时，
        // 追加由熔火打击描述构造的派生选项（视为持续技能，仅可选「持续」模式）。
        for (int row = 0; row < SkillLoadout.PassiveRowCount; row++)
        {
            string? id = _state.Skills.GetSkill(isPassive: true, row);
            if (id is null) continue;
            Skill? skill = db.Find(id);
            if (skill is null) continue;
            int baseLevel = _state.Skills.GetSkillLevel(isPassive: true, row);
            SkillLevelSnapshot levelInfo = SkillLevelResolver.Resolve(skill, baseLevel, allSources: levelSources, isCoreSkill: false);
            if (SkillCalcModeRules.IsBuffModeById(id))
            {
                list.Add(new CalculatorSkillOptionViewModel(
                    id, row, skill.Name, levelInfo.EffectiveLevel, isAttack: false, kindText: "被动",
                    levelInfo.BaseLevel, levelInfo.BonusLevel, isPassive: true));
            }

            if (FlameFocusFlintSkill.RowHasFlintSupport(_state.Skills, row)
                && FlameFocusFlintSkill.IsFlameFocusPassive(skill))
            {
                list.Add(new CalculatorSkillOptionViewModel(
                    id, row, skill.Name, levelInfo.EffectiveLevel, isAttack: false, kindText: "被动",
                    levelInfo.BaseLevel, levelInfo.BonusLevel, isPassive: true,
                    derivedSkill: FlameFocusFlintSkill.BuildDerivedSkill(skill)));
            }
        }

        // 爆裂 / 爆裂术等英雄特性特殊技能：选择狂人1（Anger）时默认并入「选择技能」选项，不再单独列「特殊技能」下拉。
        // 装配追忆复苏「英雄的多谋」（500200100）时「爆裂」替换为「爆裂术」。
        foreach (SpecialSkillDefinition special in SpecialSkillDatabase.ForHero(heroId, revivalAffixId))
        {
            Skill view = special.ToSkillView();
            SkillLevelSnapshot levelInfo = SkillLevelResolver.Resolve(view, special.BaseLevel, allSources: levelSources);
            list.Add(new CalculatorSkillOptionViewModel(
                special.Id, -1, special.Name, levelInfo.EffectiveLevel, OutputRowVisibility.IsAttackSkill(view),
                "特殊技能", levelInfo.BaseLevel, levelInfo.BonusLevel, special));
        }

        // 追忆复苏装配 / 卸下「英雄的多谋」后，若原选中的是「爆裂」/「爆裂术」，自动切换到替换后的特殊技能。
        string? mappedPrevId = prevId switch
        {
            SpecialSkillDatabase.BurstId when list.Any(o => o.SkillId == SpecialSkillDatabase.BurstSpellId) => SpecialSkillDatabase.BurstSpellId,
            SpecialSkillDatabase.BurstSpellId when list.Any(o => o.SkillId == SpecialSkillDatabase.BurstId) => SpecialSkillDatabase.BurstId,
            _ => prevId,
        };
        CalculatorSkillOptionViewModel? next =
            (mappedPrevId is not null
                ? list.FirstOrDefault(o => o.SkillId == mappedPrevId && o.RowIndex == prevRow && o.IsFlintDerived == prevDerived)
                    ?? list.FirstOrDefault(o => o.SkillId == mappedPrevId && o.IsFlintDerived == prevDerived)
                    ?? list.FirstOrDefault(o => o.SkillId == mappedPrevId && o.RowIndex == prevRow)
                    ?? list.FirstOrDefault(o => o.SkillId == mappedPrevId)
                : null)
            ?? list.FirstOrDefault();
        return (list, next);
    }

    private void ApplyBasicFlatToOutputRows()
    {
        ApplyBasicFlatSet(_lastBasicFlatAttack, _attackBaseFlatStats, isAttack: true);
        ApplyBasicFlatSet(_lastBasicFlatSpell, _spellBaseFlatStats, isAttack: false);
    }

    private void ApplyBasicFlatSet(BasicFlatDamageResult? res, CalculatorStatValueViewModel[] stats, bool isAttack)
    {
        if (res is null)
        {
            return;
        }

        for (int i = 0; i < BasicFlatElements.Count; i++)
        {
            BasicFlatElementResult el = res.Elements[i];
            var vm = stats[i];
            vm.ValueText = FormatNumber(el.FinalValue);
            string formula = isAttack
                ? "攻击口径：（武器基础伤害 + 攻击附加点伤）× 伤害倍率"
                : "法术口径：技能面板基础点伤 + 法术附加点伤 × 伤害倍率";
            vm.ToolTipText = $"{el.RowName} = {FormatNumber(el.FinalValue)}（{formula}，转换后点伤；点击查看明细）";
        }
    }

    /// <summary>
    /// 「击中」分组的子项列表：所有行默认显示（已删除「是否显示无关属性」开关）：
    /// 基础点伤 5 行（非 0 才显示）→ 凋零 / 点燃 / 创伤伤害 → 怪物护甲减伤 / 怪物抗性 → 力量 / 智慧 / 敏捷 / 伤害加成（已合并法术/攻击伤害等非额外增伤） / 额外伤害加成 / 双倍几率
    /// → 每秒施法速度 → 每秒攻击速度 → 攻击暴击率 / 攻击暴击伤害 → 法术暴击率 / 法术暴击伤害 → 连续攻击（满足条件时）。
    /// </summary>
    /// <summary>右侧「英雄独立算法」区的行（仅当前英雄专属）。</summary>
    public IReadOnlyList<CalculatorStatValueViewModel> HeroAlgorithmStats
    {
        get => _heroAlgorithmStats;
        private set
        {
            if (ReferenceEquals(_heroAlgorithmStats, value))
            {
                return;
            }

            _heroAlgorithmStats = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasHeroAlgorithm));
        }
    }

    /// <summary>当前英雄是否有右侧独立算法行。</summary>
    public bool HasHeroAlgorithm => _heroAlgorithmStats.Count > 0;

    /// <summary>右侧英雄独立算法区标题。</summary>
    public string HeroAlgorithmTitle => _state.HeroTraits is { } selection
        ? $"英雄独立算法 · {selection.Hero.Name} · {selection.Hero.TraitName}"
        : "英雄独立算法";

    /// <summary>构建右侧英雄专属算法行；常规词缀 / 通用计算仍留在左侧。</summary>
    private IReadOnlyList<CalculatorStatValueViewModel> BuildHeroAlgorithmStats()
    {
        var items = new List<CalculatorStatValueViewModel>();
        if (_lastBurst is not null) items.AddRange(_burstStats);
        if (_lastSeething is not null) items.AddRange(_seethingStats);
        if (_lastRanger is { IsProjectileSkill: true }) items.AddRange(_rangerStats);
        if (_lastLethalFlash is { IsProjectileSkill: true }) items.AddRange(_lethalFlashStats);
        if (_lastZealot is { IsProjectileSkill: true }) items.AddRange(_zealotStats);
        if (_lastWindStalker is { IsAttackSkill: true }) items.AddRange(_windStalkerStats);
        if (string.Equals(_state.HeroTraits?.Hero.Id, "Wisdom_of_The_Gods", StringComparison.Ordinal))
        {
            items.AddRange(_wisdomStats);
        }

        return items;
    }

    /// <summary>
    /// 增益模式下的「增益」菜单行：基础 5 行 +
    /// 从「其他」分组移入的 6 行（光环效果 / 魔力封印补偿 / 技能效果持续时间 / 冷却回复速度 / 灵药技能效果 / 充能点数上限）；
    /// 魔灵之源效果仅魔灵显示。
    /// </summary>
    private IReadOnlyList<CalculatorStatValueViewModel> BuildBuffItems()
    {
        Skill? skill = ResolveSkillForMode(SelectedSkill);
        var items = new List<CalculatorStatValueViewModel>
        {
            _linkedStatVms[DetailStatKind.BuffChargePoints],
            _linkedStatVms[DetailStatKind.BuffDuration],
            _linkedStatVms[DetailStatKind.BuffCooldown],
            _linkedStatVms[DetailStatKind.BuffLifeRegenPerSecond],
            _linkedStatVms[DetailStatKind.BuffManaRegenPerSecond],
            _linkedStatVms[DetailStatKind.AuraEffect],
            _linkedStatVms[DetailStatKind.ManaSealCompensation],
            _linkedStatVms[DetailStatKind.SkillEffectDuration],
            _linkedStatVms[DetailStatKind.CooldownRecoverySpeed],
            _linkedStatVms[DetailStatKind.ElixirSkillEffect],
            _linkedStatVms[DetailStatKind.ChargePointCap],
        };
        if (skill is not null && skill.HasTag("魔灵"))
        {
            items.Add(_linkedStatVms[DetailStatKind.SpiritSourceEffect]);
        }
        return items;
    }

    private void UpdateOutputGroupVisibility()
    {
        ApplyBasicFlatToOutputRows();

        if (SelectedCalcMode.Mode == DamageCalcMode.Buff)
        {
            _buffGroup.UpdateItems(BuildBuffItems());
            bool isFocus = SelectedSkill is { } buffFocusSel
                && TalentUnlockRules.IsFocusSkill(SkillDatabase.Default.Find(buffFocusSel.SkillId));
            IReadOnlyList<CalculatorStatGroupViewModel> buffVisible = isFocus
                ? new[] { _focusGroup, _buffGroup }
                : new[] { _buffGroup };
            if (!_calculationGroups.SequenceEqual(buffVisible))
            {
                CalculationGroups = buffVisible;
            }
            SkillSelectionHint = SelectedSkill is { } buffSel
                ? isFocus
                    ? $"当前技能：{buffSel.Name}（贯注技能增益模式，显示「贯注」与「增益」菜单）"
                    : $"当前技能：{buffSel.Name}（增益计算模式，仅显示增益菜单）"
                : "未选择技能（增益计算模式，仅显示增益菜单）";
            CalcRootSummary = $"{CalculationGroups.Count} 个分类 · {CalculationGroups.Sum(g => g.Items.Count)} 项指标";
            return;
        }

        // 2027-01-01 菜单显示条件（docs/计算页设计.md「菜单显示条件」）：
        // 按所选技能标签、计算模式、法术技能模式、恶化几率、连续攻击几率与玩家技能中是否有战吼过滤菜单；
        // 仅替换可见集合（分组实例复用，展开/折叠状态保留），集合未变化时不触发界面重建。
        CalculatorMenuContext menuContext = BuildCalculationMenuContext();
        var visibleGroups = new List<CalculatorStatGroupViewModel>(_normalCalculationGroups.Count);
        foreach (CalculatorStatGroupViewModel group in _normalCalculationGroups)
        {
            if (CalculatorMenuRules.IsVisible(group.Menu, menuContext))
            {
                visibleGroups.Add(group);
            }
        }

        if (!_calculationGroups.SequenceEqual(visibleGroups))
        {
            CalculationGroups = visibleGroups;
        }

        // 复用已有的分组实例，仅原地更新「核心」组的子项列表（持续伤害秒伤仅持续模式显示），避免整棵左树容器反复重建与折叠状态丢失
        bool isDotMode = SelectedCalcMode.Mode == DamageCalcMode.Dot;
        _coreGroup.UpdateItems(_coreStatItems.Where(item => item != _dotDpsStat || isDotMode).ToList());

        // 基础伤害行显隐：0 值且同菜单存在其他非 0 基础伤害行时隐藏（攻击 / 法术 5 行、持续 8 行）
        ApplyBaseDamageRowVisibility();

        SkillSelectionHint = SelectedSkill is { } sel
            ? SkillCalcModeRules.IsMovementSkill(ResolveSkillForMode(sel))
                ? $"当前技能：{sel.Name}（位移技能 → 不计算每秒伤害 DPS；技能自带词缀仍计入属性行）"
                : $"当前技能：{sel.Name}（{sel.KindText}）→ 法术 / 攻击等非额外伤害已合并进伤害加成；菜单按技能类型与计算/技能模式显示"
            : SkillOptions.Count == 0
                ? "技能栏暂无主动技能（可先在「技能」页配置）；法术 / 攻击等非额外伤害已合并进伤害加成"
                : "未选择技能（法术 / 攻击等非额外伤害已合并进伤害加成）";

        CalcRootSummary = $"{CalculationGroups.Count} 个分类 · {CalculationGroups.Sum(g => g.Items.Count)} 项指标";
    }

    /// <summary>
    /// 2027-01-01 基础伤害行显隐（docs/计算页设计.md「基础伤害行显隐」）：
    /// 同一菜单下的基础伤害行中，若某行基础伤害为 0 且该菜单存在其他不为 0 的基础伤害行，则隐藏该 0 值行；
    /// 同菜单所有基础伤害行均为 0 或尚未选技能（无结果）时全部显示。
    /// 覆盖：攻击 5 行（基础物理 / 火焰 / 冰霜 / 闪电 / 腐蚀伤害）、法术 5 行（同左）、
    /// 持续 8 行（五系持续伤害 + 基础创伤 / 点燃 / 凋零伤害）。
    /// </summary>
    private void ApplyBaseDamageRowVisibility()
    {
        ApplyBaseDamageRowVisibilityToGroup(_attackGroup, _attackGroupItems, _attackBaseFlatStats, ReadBasicFlatValues(_lastBasicFlatAttack));
        ApplyBaseDamageRowVisibilityToGroup(_spellGroup, _spellGroupItems, _spellBaseFlatStats, ReadBasicFlatValues(_lastBasicFlatSpell));

        double[] dotValues = new double[DotBaseFlatRows.Length];
        for (int i = 0; i < DotBaseFlatRows.Length; i++)
        {
            dotValues[i] = _statResults.TryGetValue(DotBaseFlatRows[i], out StatAffixResult? row) ? row.ResultValue : 0;
        }

        ApplyBaseDamageRowVisibilityToGroup(_dotGroup, _dotGroupItems, _dotBaseFlatStats, dotValues);
    }

    /// <summary>读取攻击 / 法术口径基础点伤五系结果（未选技能 / 无结果为全 0，按规则全部显示）。</summary>
    private static double[] ReadBasicFlatValues(BasicFlatDamageResult? res)
    {
        var values = new double[BasicFlatElements.Count];
        if (res is null)
        {
            return values;
        }

        for (int i = 0; i < values.Length && i < res.Elements.Count; i++)
        {
            values[i] = res.Elements[i].FinalValue;
        }

        return values;
    }

    /// <summary>按基础伤害显隐规则过滤一个菜单的子项列表；可见集合未变化时不触发 Items 通知（避免界面重建）。</summary>
    private static void ApplyBaseDamageRowVisibilityToGroup(
        CalculatorStatGroupViewModel group,
        IReadOnlyList<CalculatorStatValueViewModel> allItems,
        CalculatorStatValueViewModel[] baseRows,
        double[] baseValues)
    {
        bool[] visibleFlags = CalculatorBaseDamageRules.VisibleFlags(baseValues);
        var hiddenRows = new HashSet<CalculatorStatValueViewModel>();
        for (int i = 0; i < baseRows.Length && i < visibleFlags.Length; i++)
        {
            if (!visibleFlags[i])
            {
                hiddenRows.Add(baseRows[i]);
            }
        }

        IReadOnlyList<CalculatorStatValueViewModel> nextItems = hiddenRows.Count == 0
            ? allItems
            : allItems.Where(item => !hiddenRows.Contains(item)).ToList();
        if (group.Items.SequenceEqual(nextItems))
        {
            return;
        }

        group.UpdateItems(nextItems);
    }

    /// <summary>构建计算页菜单显隐上下文（技能标签 / 计算模式 / 法术技能模式 / 恶化几率 / 连续攻击几率 / 玩家技能中的战吼）。</summary>
    private CalculatorMenuContext BuildCalculationMenuContext()
    {
        Skill? skill = ResolveSkillForMode(SelectedSkill);
        bool hasDeteriorationChance = _statResults.TryGetValue(CalcAffixStatRow.DeteriorationChance, out StatAffixResult? chanceRow)
            && chanceRow.ResultValue > 1e-9;
        bool hasMultistrikeChance = _lastMultistrike is { ChancePercent: > 1e-9 };
        SpellSkillMode spellSkillMode = _isSpellSkill ? _selectedSkillMode.SpellMode : SpellSkillMode.Normal;
        return CalculatorMenuRules.CreateContext(
            skill,
            _selectedCalcMode.Mode,
            spellSkillMode,
            hasDeteriorationChance,
            hasMultistrikeChance,
            HasWarcrySkillInRows());
    }

    /// <summary>玩家技能栏（主动 5 行 + 被动 4 行）中是否装配了带「战吼」标签的技能，用于「战吼」菜单显隐。</summary>
    private bool HasWarcrySkillInRows()
    {
        for (int row = 0; row < SkillLoadout.ActiveRowCount; row++)
        {
            if (IsWarcrySkill(_state.Skills.GetSkill(isPassive: false, row)))
            {
                return true;
            }
        }

        for (int row = 0; row < SkillLoadout.PassiveRowCount; row++)
        {
            if (IsWarcrySkill(_state.Skills.GetSkill(isPassive: true, row)))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsWarcrySkill(string? skillId)
        => !string.IsNullOrEmpty(skillId)
           && SkillDatabase.Default.Find(skillId) is { } skill
           && skill.HasTag("战吼");

    public ICommand CloseDetailCommand { get; }

    /// <summary>「词缀列表」右上角「导出 Excel」按钮：导出本次模拟所有词条（含不生效词条，含选择 / 默认分类与生效状态列）。</summary>
    public ICommand ExportEffectiveAffixesCommand { get; }

    /// <summary>把当前模拟的全部词条（含不生效）写入指定 .xlsx 文件（供按钮与自动化调用）。</summary>
    public EffectiveAffixExportSummary ExportEffectiveAffixesToFile(string filePath)
        => EffectiveAffixExporter.WriteToFile(_state, filePath, SelectedSkillMode.DisplayName);

    private void ExportEffectiveAffixes()
    {
        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var dialog = new SaveFileDialog
        {
            Title = "导出所有词条（含不生效词条）（Excel）",
            FileName = $"全部词条_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx",
            Filter = "Excel 工作簿 (*.xlsx)|*.xlsx|所有文件 (*.*)|*.*",
            DefaultExt = ".xlsx",
            AddExtension = true,
            OverwritePrompt = true,
            InitialDirectory = Directory.Exists(desktop) ? desktop : null,
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            EffectiveAffixExportSummary summary = ExportEffectiveAffixesToFile(dialog.FileName);
            MessageBox.Show(
                $"导出成功！\n\n共导出 {summary.AllCount} 条词条（生效 {summary.EffectiveCount} 条、不生效 {summary.IneffectiveCount} 条；其中选择词条 {summary.SelectedCount} 条、默认词条 {summary.DefaultCount} 条）。\n可在 Excel「生效状态」列筛选，并附「配置与技能选择」表。\n\n文件：{dialog.FileName}",
                "导出词条 Excel",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            MessageBox.Show($"导出失败：{ex.Message}", "导出词条 Excel", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    /// <summary>生命 / 魔力来源明细弹窗是否打开。</summary>
    public bool IsDetailOpen
    {
        get => _isDetailOpen;
        set
        {
            if (SetProperty(ref _isDetailOpen, value) && value)
            {
                _detailContributionGroups = Array.Empty<DetailContributionGroupViewModel>();
                RefreshDetailContent();
            }
        }
    }

    public string DetailTitle
    {
        get => _detailTitle;
        private set => SetProperty(ref _detailTitle, value);
    }

    public Brush DetailAccentBrush
    {
        get => _detailAccentBrush;
        private set => SetProperty(ref _detailAccentBrush, value);
    }

    public string DetailBaseLabel
    {
        get => _detailBaseLabel;
        private set => SetProperty(ref _detailBaseLabel, value);
    }

    public string DetailBaseValueText
    {
        get => _detailBaseValueText;
        private set => SetProperty(ref _detailBaseValueText, value);
    }

    public string DetailBaseFormulaText
    {
        get => _detailBaseFormulaText;
        private set => SetProperty(ref _detailBaseFormulaText, value);
    }

    public string DetailFlatLabel
    {
        get => _detailFlatLabel;
        private set => SetProperty(ref _detailFlatLabel, value);
    }

    public string DetailFlatSubText
    {
        get => _detailFlatSubText;
        private set => SetProperty(ref _detailFlatSubText, value);
    }

    public string DetailPercentLabel
    {
        get => _detailPercentLabel;
        private set => SetProperty(ref _detailPercentLabel, value);
    }

    public string DetailPercentSubText
    {
        get => _detailPercentSubText;
        private set => SetProperty(ref _detailPercentSubText, value);
    }

    public string DetailFlatTotalText
    {
        get => _detailFlatTotalText;
        private set => SetProperty(ref _detailFlatTotalText, value);
    }

    public string DetailPercentTotalText
    {
        get => _detailPercentTotalText;
        private set => SetProperty(ref _detailPercentTotalText, value);
    }

    public string DetailResultLabel
    {
        get => _detailResultLabel;
        private set => SetProperty(ref _detailResultLabel, value);
    }

    public string DetailResultText
    {
        get => _detailResultText;
        private set => SetProperty(ref _detailResultText, value);
    }

    public string DetailResultSubText
    {
        get => _detailResultSubText;
        private set => SetProperty(ref _detailResultSubText, value);
    }

    public string DetailEmptyHint
    {
        get => _detailEmptyHint;
        private set => SetProperty(ref _detailEmptyHint, value);
    }

    private string _detailFormulaHint = string.Empty;

    public string DetailFormulaHint
    {
        get => _detailFormulaHint;
        private set => SetProperty(ref _detailFormulaHint, value);
    }

    public IReadOnlyList<AffixContributionDetailViewModel> DetailContributions
    {
        get => _detailContributions;
        private set
        {
            if (SetProperty(ref _detailContributions, value))
            {
                OnPropertyChanged(nameof(HasNoDetailContributions));
            }
        }
    }

    public bool HasNoDetailContributions => DetailContributions.Count == 0;

    /// <summary>计算明细底部列表：按同类（KindLabel）合并后的分组行，每组显示合并数值并支持点击展开来源明细。</summary>
    public IReadOnlyList<DetailContributionGroupViewModel> DetailContributionGroups
    {
        get => _detailContributionGroups;
        private set
        {
            if (SetProperty(ref _detailContributionGroups, value))
            {
                OnPropertyChanged(nameof(HasDetailContributionGroups));
            }
        }
    }

    public bool HasDetailContributionGroups => DetailContributionGroups.Count > 0;

    /// <summary>把平铺的来源词条按类别（KindLabel）合并为分组行；保留刷新前已展开的分组键。</summary>
    private void SetDetailContributions(
        IEnumerable<AffixContributionDetailViewModel> source,
        string? overrideGroupLabel = null,
        IReadOnlyDictionary<string, (string ValueText, string Hint)>? groupSummaryOverrides = null)
    {
        var items = source.ToList();
        DetailContributions = items;
        var expandedKeys = new HashSet<string>(
            _detailContributionGroups.Where(g => g.IsExpanded).Select(g => g.GroupKey),
            StringComparer.Ordinal);

        var groups = items
            .GroupBy(i => overrideGroupLabel
                ?? (string.IsNullOrWhiteSpace(i.KindLabel) ? "词缀" : i.KindLabel), StringComparer.Ordinal)
            .Select(g => new DetailContributionGroupViewModel(
                g.Key,
                g.First().KindBrush,
                g.ToList(),
                initialExpanded: expandedKeys.Contains(g.Key),
                summaryOverrides: groupSummaryOverrides))
            .ToList();
        DetailContributionGroups = groups;
    }

    /// <summary>秒伤明细专属：逐元素秒伤行（元素 / 基础点伤 / 元素增伤 / 额外乘区 / 承伤系数 / 秒伤）；仅打开「秒伤」明细时非空。</summary>
    public IReadOnlyList<DpsElementRowViewModel> DpsElementRows
    {
        get => _dpsElementRows;
        private set
        {
            if (SetProperty(ref _dpsElementRows, value))
            {
                OnPropertyChanged(nameof(HasDpsElementRows));
            }
        }
    }

    public bool HasDpsElementRows => DpsElementRows.Count > 0;

    private IReadOnlyList<SurvivalEhpTileViewModel> _survivalEhpTiles = Array.Empty<SurvivalEhpTileViewModel>();

    /// <summary>生存值明细专属：十类伤害的有效生命池小方块（两行五列，仅展示有效生命值）。</summary>
    public IReadOnlyList<SurvivalEhpTileViewModel> SurvivalEhpTiles
    {
        get => _survivalEhpTiles;
        private set
        {
            if (SetProperty(ref _survivalEhpTiles, value))
            {
                OnPropertyChanged(nameof(HasSurvivalEhpTiles));
            }
        }
    }

    public bool HasSurvivalEhpTiles => SurvivalEhpTiles.Count > 0;

    /// <summary>最近一次汇总结果（数据来自 <see cref="BuildAffixListBuilder"/>）。</summary>
    public BuildAffixList AffixList
    {
        get => _affixList;
        private set => SetProperty(ref _affixList, value);
    }

    /// <summary>第一级：按来源页签分组的树形列表（界面直接绑定）。</summary>
    public IReadOnlyList<AffixTabViewModel> Tabs
    {
        get => _tabs;
        private set => SetProperty(ref _tabs, value);
    }

    /// <summary>顶部统计文案：物品数 · 已选词缀数 · 空位数。</summary>
    public string SummaryText
    {
        get => _summaryText;
        private set => SetProperty(ref _summaryText, value);
    }

    /// <summary>当前是否有任何词缀被列出（用于空状态提示）。</summary>
    public bool IsEmpty => AffixList.AffixCount == 0;

    public string EmptyHint => "当前没有列出任何词缀：请在「角色」「装备」「天赋」页配置英雄特性、追忆、携带装备或天赋。";

    public void Dispose()
    {
        _state.PropertyChanged -= OnStateChanged;
        _state.SageTraits.PropertyChanged -= OnSageTraitsChanged;
        HeroTraitConfig.Dispose();
        _isTabActive = false;
        CancelPendingRefresh();
    }

    private enum DetailStatKind
    {
        Life,
        Shield,
        Mana,
        FireResistance,
        LightningResistance,
        ColdResistance,
        ErosionResistance,
        Dps,
        MoveSpeed,
        SkillRange,
        SurvivalValue,
        Armor,
        Evasion,
        Block,
        DamageReduction,
        HitDamageReduction,
        DotDamageReduction,
        LifeRegenPerSecond,
        ManaRegenPerSecond,
        ShieldRegenPerSecond,
        WitherDamage,
        IgniteDamage,
        TraumaDamage,
        Strength,
        Intelligence,
        Dexterity,
        DamageBonus,
        ExtraDamageBonus,
        DoubleDamageChance,
        CastsPerSecond,
        CastSpeedBonus,
        ExtraCastSpeedBonus,
        SpellCritChance,
        SpellCritDamage,
        AttackSpeed,
        AttackCritChance,
        AttackCritDamage,
        BasePhysicalDamage,
        BaseFireDamage,
        BaseColdDamage,
        BaseLightningDamage,
        BaseErosionDamage,
        MonsterArmorReduction,
        MonsterResistance,
        SpellBurstChargeSpeed,
        AuraEffect,
        ManaSealCompensation,
        SkillEffectDuration,
        CooldownRecoverySpeed,
        DivineGiftCooldownRecoverySpeed,
        ProjectileCount,
        ProjectileSpeed,
        ProjectilePenetration,
        ProjectileBounce,
        RayCount,
        FrostbiteEffect,
        FrostbiteValue,
        ParalysisEffect,
        WarcryCooldownRecoverySpeed,
        WarcryEffect,
        WarcryMinEnemyCount,
        ImmuneFrostbite,
        ImmuneFreeze,
        ImmuneStun,
        ImmuneKnockback,
        ImmuneWeakness,
        ImmuneSlow,
        ImmuneTaunt,
        ImmuneBlind,
        ImmuneIgnite,
        ImmuneParalysis,
        ImmuneWither,
        ImmuneTrauma,
        ImmuneCurse,
        FortitudeCap,
        SpiritSourceEffect,
        ChannelSpeed,
        OmenAccumulationEfficiency,
        DeteriorationChance,
        DeteriorationDamage,
        DeteriorationDuration,
        DeteriorationDps,
        KnockbackDistance,
        BreakChargeRecoverySpeed,
        SlashChance,
        ComboPoint,
        ComboFinisherAmp,
        CurseEffect,
        ElixirChargeProgressPerSecond,
        ManaDamagePriority,
        DominancePerSecond,
        EnhancedSkillChance,
        UltimateSkillCooldownRecoverySpeed,
        UltimateSkillDamage,
        UltimateSkillAilmentDamage,
        DeflectionCap,
        DamageTransferToSummon,
        MagusMaxCount,
        BombardmentWaves,
        ChargePointCap,
        DamageBuffer,
        AvoidDamageChance,
        CritDamageReduction,
        MarkEffect,
        ElixirSkillEffect,
        ProjectileSplitCount,
        CoreSpellExtraCastChance,
        GuideLayerUpper,
        GuideLayerLower,
        BurstSkillLevel,
        BurstDamage,
        BurstCooldown,
        BurstTriggerRate,
        BurstDps,
        BurstArea,
        BurstRageFlow,
        SeethingPlayerDps,
        SeethingSpiritDps,
        SeethingTotalDps,
        SeethingSpiritUptime,
        SeethingSpiritAttackSpeed,
        SeethingRageFlow,
        RangerFinalDps,
        RangerDamageMultiplier,
        RangerSpecialAmmoChance,
        RangerMagicShotUptime,
        RangerReloadTime,
        RangerFireUptime,
        RangerSpecialAmmoPerShot,
        RangerRevival,
        LethalFlashFinalDps,
        LethalFlashDamageMultiplier,
        LethalFlashReloadTime,
        LethalFlashReloadCount,
        LethalFlashFireUptime,
        LethalFlashProjectileSpeed,
        LethalFlashDefense,
        LethalFlashRevival,
        ZealotFinalDps,
        ZealotDamageMultiplier,
        ZealotMagazineCapacity,
        ZealotHeat,
        ZealotFireUptime,
        ZealotKnockback,
        ZealotRevival,
        Multistrike,
        WindStalkerFinalDps,
        WindStalkerDamageMultiplier,
        WindStalkerStalker,
        WindStalkerMerry,
        WindStalkerEye,
        WindStalkerClaw,
        WindStalkerRevival,
        TangleCount,
        DotPhysicalFlat,
        DotFireFlat,
        DotColdFlat,
        DotLightningFlat,
        DotErosionFlat,
        DotTraumaFlat,
        DotIgniteFlat,
        DotWitherFlat,
        DotTotalFlat,
        DotAggravationPerSecond,
        DotAggravationEffect,
        DotExtraAggravationEffect,
        DotAggravationExtraDamage,
        DotBaseReapSecondsPerSecond,
        DotReapTime,
        DotReapCooldownRecovery,
        DotReapCoefficient,
        DotTraumaStackCap,
        DotIgniteStackCap,
        DotWitherStackCap,
        DotIgniteDuration,
        DotTraumaDuration,
        DotWitherDuration,
        DotAilmentDuration,
        GroundChargeRecoverySpeed,
        GroundChargeStackCap,
        DotDamageBonus,
        DotElementDamageBonus,
        DotExtraDamageBonus,
        SpacetimeElapseBonus,
        IgniteChance,
        BleedChance,
        WitherChance,
        ContinuousDps,
        SummonBaseFlat,
        SummonSkillMultiplier,
        SummonSpeed,
        SummonDamageBonus,
        SummonExtraDamageBonus,
        SummonCritChance,
        SummonCritDamage,
        SummonCount,
        SummonDps,
        SummonMaxLife,
        SummonMoveSpeed,
        SummonSkillRange,
        MagusInitialGrowth,
        BuffChargePoints,
        BuffDuration,
        BuffCooldown,
        BuffLifeRegenPerSecond,
        BuffManaRegenPerSecond,
        // 2027-01-01 菜单重构新增行
        HitDamage,
        ArmorPenetration,
        ResistancePenetration,
        MonsterResistancePenetration,
        AttackSpeedBonus,
        ExtraAttackSpeedBonus,
        AttackBaseCritValue,
        SpellBaseCritValue,
        SpellBurstCapStacks,
        SpellBurstExtraDamage,
        TangleAttachCount,
        TangleMaxCount,
        TangleExtraDamage,
        MultistrikeChance,
        MultistrikeDamageIncrement,
        MultistrikeExtraIncrement,
        MultistrikeCount,
        MultistrikeDamage,
        ParalysisPerStackExtra,
        PhantomCount,
        GroundChargePerStackExtra,
        ElixirSkillDuration,
        SpellBasePhysicalDamage,
        SpellBaseFireDamage,
        SpellBaseColdDamage,
        SpellBaseLightningDamage,
        SpellBaseErosionDamage,
        // 2027-01-02「贯注」菜单 5 行
        FocusChannelSpeedSum,
        FocusExtraChannelSpeedFactor,
        FocusExtraTriggerChance,
        FocusChargePerGain,
        FocusTriggersPerSecond,
    }

    private static bool TryGetBaseFlatTarget(DetailStatKind kind, out bool isAttackBase, out int index)
    {
        for (int i = 0; i < AttackBaseFlatKinds.Length; i++)
        {
            if (AttackBaseFlatKinds[i] == kind)
            {
                isAttackBase = true;
                index = i;
                return true;
            }
        }

        for (int i = 0; i < SpellBaseFlatKinds.Length; i++)
        {
            if (SpellBaseFlatKinds[i] == kind)
            {
                isAttackBase = false;
                index = i;
                return true;
            }
        }

        isAttackBase = false;
        index = -1;
        return false;
    }

    private DetailStatKind _openDetailKind = DetailStatKind.Life;

    private void OpenDetail(DetailStatKind kind)
    {
        _openDetailKind = kind;
        if (!IsDetailOpen)
        {
            IsDetailOpen = true; // IsDetailOpen setter 在打开时执行一次 RefreshDetailContent（默认全收起）
        }
        else
        {
            _detailContributionGroups = Array.Empty<DetailContributionGroupViewModel>();
            RefreshDetailContent();
        }
    }

    private void OnSageTraitsChanged(object? sender, PropertyChangedEventArgs e)
    {
        SagePanel.Refresh();
    }

    private void OnStateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(BuildState.Memories)
            or nameof(BuildState.HeroTraits)
            or nameof(BuildState.Rage)
            or nameof(BuildState.IsBerserk)
            or nameof(BuildState.MissingLifePercent)
            or nameof(BuildState.BerserkElapsedSeconds)
            or nameof(BuildState.RecentRageGained)
            or nameof(BuildState.Equipment)
            or nameof(BuildState.Talents)
            or nameof(BuildState.Level)
            or nameof(BuildState.Skills)
            or nameof(BuildState.SageTraits)
            or nameof(BuildState.DivinitySlates)
            or nameof(BuildState.PactSpiritLoadout)
            or nameof(BuildState.Prisms)
            or BuildState.ConfigurationPropertyName)
        {
            SagePanel.Refresh();
            // 始终先记脏；在计算页时按去抖合并调度后台重算，不在计算页则等切回时统一算一次
            _isDirty = true;
            OnPropertyChanged(nameof(HasPendingChanges));
            if (_isTabActive)
            {
                ScheduleRefresh(DebounceDelay, showLoading: true);
            }
        }
    }

    private void ApplyComputationResult(
        CalculatorComputationResult result,
        IReadOnlyList<CalculatorSkillOptionViewModel> options,
        CalculatorSkillOptionViewModel? selected)
    {
        // 刷新前记下当前展开 / 折叠状态，刷新后按页签 + 物品恢复，避免编辑词缀时节点弹回
        Dictionary<string, bool> tabExpanded = new();
        Dictionary<(string Tab, string Item), bool> itemExpanded = new();
        foreach (AffixTabViewModel tab in Tabs)
        {
            tabExpanded[tab.TabLabel] = tab.IsExpanded;
            foreach (AffixGroupViewModel item in tab.Items)
            {
                itemExpanded[(tab.TabLabel, item.ItemTitle)] = item.IsExpanded;
            }
        }

        // 技能下拉选项：内容未变化时复用原列表与原实例，避免 ComboBox 因 ItemsSource 重置反复回写 SelectedItem 造成循环重算
        bool sameOptions = SkillOptions.Count == options.Count;
        if (sameOptions)
        {
            for (int i = 0; i < options.Count; i++)
            {
                if (SkillOptions[i].SkillId != options[i].SkillId
                    || SkillOptions[i].RowIndex != options[i].RowIndex
                    || SkillOptions[i].IsPassive != options[i].IsPassive
                    || SkillOptions[i].Level != options[i].Level
                    || SkillOptions[i].IsFlintDerived != options[i].IsFlintDerived)
                {
                    sameOptions = false;
                    break;
                }
            }
        }

        CalculatorSkillOptionViewModel? effectiveSelected = selected;
        if (sameOptions)
        {
            effectiveSelected = selected is null
                ? null
                : SkillOptions.FirstOrDefault(o => o.SkillId == selected.SkillId && o.RowIndex == selected.RowIndex
                    && o.IsFlintDerived == selected.IsFlintDerived) ?? SkillOptions.FirstOrDefault();
        }
        else
        {
            SkillOptions = options;
        }

        bool skillChanged = !ReferenceEquals(_selectedSkill, effectiveSelected);
        if (skillChanged)
        {
            _selectedSkill = effectiveSelected;
            _state.SetSelectedCalculatorSkill(effectiveSelected?.SkillId, effectiveSelected?.RowIndex ?? -1, effectiveSelected?.IsPassive ?? false);
            OnPropertyChanged(nameof(SelectedSkill));
            OnPropertyChanged(nameof(HasSelectedSkill));
        }

        // 法术迸发层数上限（本轮计算结果）→ 技能模式「迸发」可选性；与所选技能 / 已装备辅助 / 英雄特性一并收敛技能模式选项。
        _lastSpellBurstCapStacks = result.StatResults.TryGetValue(CalcAffixStatRow.SpellBurstCapStacks, out StatAffixResult? spellBurstCapRow)
            ? spellBurstCapRow.ResultValue
            : 0;
        SpellSkillMode spellModeBefore = _selectedSkillMode.SpellMode;
        ApplySkillModeKind(effectiveSelected);
        bool spellModeReset = _selectedSkillMode.SpellMode != spellModeBefore;
        if (skillChanged || spellModeReset)
        {
            UpdateOutputGroupVisibility();
            if (spellModeReset && _isTabActive)
            {
                // 当前模式因条件不再满足（卸下法术纠缠 / 切换英雄 / 迸发层数上限归零）回退为「普通」，
                // 本轮结果仍按旧模式计算，需按新模式补算一次。
                ScheduleRefresh(TabSwitchDelay, showLoading: false);
            }
        }

        DamageCalcMode modeBeforeRules = _selectedCalcMode.Mode;
        ApplyModeRulesForSkill(ResolveSkillForMode(effectiveSelected));
        if (_selectedCalcMode.Mode != modeBeforeRules && _isTabActive)
        {
            // 技能切换（经技能页 / 状态通知）导致计算模式被规则改写时，本轮结果仍按旧模式计算，
            // 需按新模式补算一次，避免「模式显示已切换但行值仍是旧模式」。
            ScheduleRefresh(TabSwitchDelay, showLoading: false);
        }

        BuildAffixList list = result.AffixList;
        _lastAffixList = list;
        _lastBasicFlatDamage = result.BasicFlatDamage;
        _lastBasicFlatAttack = result.BasicFlatAttack;
        _lastBasicFlatSpell = result.BasicFlatSpell;
        _lastLife = result.Life;
        _lastShield = result.Shield;
        _lastMana = result.Mana;
        _lastResistances = result.Resistances;
        _lastSurvivalValue = result.SurvivalValue;
        _lastMonsterMitigation = result.MonsterMitigation;
        _lastDps = result.Dps;
        _flameFocusDotDps = result.FlameFocusDotDps;
        _lastBurst = result.Burst;
        UpdateBurstStatLabels(result.Burst?.IsSpell == true);
        _lastSeething = result.Seething;
        _lastRanger = result.Ranger;
        _lastLethalFlash = result.LethalFlash;
        _lastZealot = result.Zealot;
        _lastMultistrike = result.Multistrike;
        _lastWindStalker = result.WindStalker;
        bool hasHeroAlgorithm = result.Seething is not null || result.Ranger is { IsProjectileSkill: true }
            || result.LethalFlash is { IsProjectileSkill: true } || result.Zealot is { IsProjectileSkill: true }
            || result.WindStalker is { IsAttackSkill: true };
        _dpsStat.SetName(hasHeroAlgorithm ? "本体基础秒伤" : "每秒击中伤害");
        _statResults = result.StatResults;
        HeroAlgorithmStats = BuildHeroAlgorithmStats();
        OnPropertyChanged(nameof(HeroAlgorithmTitle));

        AffixList = list;
        Tabs = list.Tabs
            .Select(tab => new AffixTabViewModel(tab, tabExpanded, itemExpanded))
            .ToList();
        SummaryText = $"物品 {list.ItemCount} · 已选词缀 {list.AffixCount} · 空位 {list.EmptySlotCount}";
        OnPropertyChanged(nameof(IsEmpty));

        double reservedLife = result.ManaSeal?.ReservedLife ?? 0;
        double reservedMana = result.ManaSeal?.ReservedMana ?? 0;
        _lifeStat.ValueText = reservedLife > 1e-9
            ? $"{FormatNumber(result.Life.RoundedMaxLife - reservedLife)}({FormatNumber(reservedLife)})"
            : result.Life.RoundedMaxLife.ToString(CultureInfo.InvariantCulture);
        _shieldStat.ValueText = result.Shield.RoundedMaxShield.ToString(CultureInfo.InvariantCulture);
        _manaStat.ValueText = reservedMana > 1e-9
            ? $"{FormatNumber(result.Mana.RoundedMaxMana - reservedMana)}({FormatNumber(reservedMana)})"
            : result.Mana.RoundedMaxMana.ToString(CultureInfo.InvariantCulture);

        for (int i = 0; i < 4; i++)
        {
            ResistanceItemResult r = result.Resistances.Items[i];
            bool hasOverflow = r.OverflowValue > 1e-6;
            _resistanceStats[i].ValueText = hasOverflow
                ? $"{FormatNumber(r.EffectiveValue)}% / {FormatNumber(r.Cap)}%（溢出 +{FormatNumber(r.OverflowValue)}%）"
                : $"{FormatNumber(r.EffectiveValue)}% / {FormatNumber(r.Cap)}%";
            _resistanceStats[i].ToolTipText = hasOverflow
                ? $"{_resistanceTipNames[i]}：未封顶抗性合计 {FormatNumber(r.BaseValue + r.ValueTotal)}%，当前上限 {FormatNumber(r.Cap)}%，有效抗性被封顶，已溢出 +{FormatNumber(r.OverflowValue)}%（溢出部分不提供额外减伤）；点击查看明细"
                : $"{_resistanceTipNames[i]}：基础抗性 0，默认上限 60%（抗性上限词缀最高提升至 90%）；数值为「有效抗性 / 当前上限」，点击查看明细";
        }

        foreach ((DetailStatKind kind, CalcAffixStatRow calcRow) in LinkedCalcRowMap)
        {
            if (_statResults.TryGetValue(calcRow, out StatAffixResult? rowResult))
            {
                // 百分比行去掉最基础的 100%（仅技能范围），与移动速度同为净百分比口径；暴击伤害保留基础 150% 原样显示
                _linkedStatVms[kind].ValueText = CalculatorPercentDisplay.FormatValueText(rowResult);
            }
        }

        // 「伤害加成」行：合并通用「伤害」、法术伤害、攻击伤害及匹配当前技能标签的非额外普通伤害，直接显示合计百分点
        StatAffixResult mergedDamageBonus = BuildMergedDamageBonusResult();
        var damageBonusVm = _linkedStatVms[DetailStatKind.DamageBonus];
        damageBonusVm.ValueText = mergedDamageBonus.ValueText;
        damageBonusVm.ToolTipText = MergedDamageBonusToolTip + "；当前合计 " + mergedDamageBonus.ValueText + "，点击查看各来源词缀明细";

        int enemyLevel = result.EnemyLevel;

        // 护甲 / 闪避行：数值外附带减伤 / 闪避几率，格式 数值（左%/右%）
        double armorRowValue = _statResults[CalcAffixStatRow.Armor].ResultValue;
        double armorRawReduction = ArmorFormula.PlayerReduction(armorRowValue, enemyLevel);
        double armorPhysPct = Math.Min(armorRawReduction, GameConstants.ArmorDamageReductionCap) * 100.0;
        double armorNonPhysPct = Math.Min(armorRawReduction * GameConstants.ArmorNonPhysicalEffectiveness, GameConstants.ArmorDamageReductionCap) * 100.0;
        var armorVm = _linkedStatVms[DetailStatKind.Armor];
        armorVm.ValueText = $"{_statResults[CalcAffixStatRow.Armor].ValueText}（{FormatNumber(armorPhysPct)}%/{FormatNumber(armorNonPhysPct)}%）";
        armorVm.ToolTipText = $"显示格式：护甲值（物理减伤% / 非物理减伤%）；非物理减伤 = 物理原始减伤 × 60%（物理与非物理均封顶 80%），敌人等级 Lv.{Math.Clamp(enemyLevel, 1, GameConstants.ArmorFormulaEnemyLevelCap)}；点击查看关联词缀明细";

        double evasionRowValue = _statResults[CalcAffixStatRow.Evasion].ResultValue;
        double rowEnemyHit = EnemyTable.HitRatingAt(enemyLevel);
        double dodgeAttackPct = EvasionFormula.Chance(evasionRowValue, rowEnemyHit) * 100.0;
        double dodgeSpellPct = EvasionFormula.Chance(evasionRowValue * (1.0 - GameConstants.EvasionSpellPenalty), rowEnemyHit) * 100.0;
        var evasionVm = _linkedStatVms[DetailStatKind.Evasion];
        evasionVm.ValueText = $"{_statResults[CalcAffixStatRow.Evasion].ValueText}（{FormatNumber(dodgeAttackPct)}%/{FormatNumber(dodgeSpellPct)}%）";
        evasionVm.ToolTipText = $"显示格式：闪避值（攻击闪避率% / 对法术闪避率%）；对法术闪避值降低 40%，闪避率上限 75%，敌人等级 Lv.{Math.Clamp(enemyLevel, 1, EnemyTable.MaxEnemyLevel)}（命中 {FormatNumber(rowEnemyHit)}）；点击查看关联词缀明细";

        _linkedStatVms[DetailStatKind.SurvivalValue].ValueText =
            FormatEffectiveLifePool(result.SurvivalValue.AverageLethalDamage);

        // 移动速度行显示为「移动速度最终百分比（X.X米/秒）」：百分比 = 最终速度 ÷ 基础 6.5 米/秒 × 100% − 100%
        StatAffixResult moveSpeedRow = _statResults[CalcAffixStatRow.MoveSpeed];
        var moveSpeedVm = _linkedStatVms[DetailStatKind.MoveSpeed];
        moveSpeedVm.ValueText = FormatMoveSpeedDisplay(moveSpeedRow);
        moveSpeedVm.ToolTipText = MoveSpeedToolTip + "；点击查看关联的词缀明细";

        ApplyDpsRow(result.Dps);
        if (result.Dot is { } dot)
        {
            string flameFocusNote = result.FlameFocusDotDps > 1e-9
                ? $"；另含熔火贯注专属火焰持续秒伤 {FormatNumber(result.FlameFocusDotDps)}（492 × 每秒触发次数 × 技能效果持续时间系数，额外贯注几率不重复乘算）"
                : string.Empty;
            _linkedStatVms[DetailStatKind.ContinuousDps].ToolTipText =
                $"持续伤害秒伤 = Σ_元素 元素持续池（持续点伤 {FormatNumber(dot.TotalFlatDotDamage)}）×（1 +（通用普通增伤 + 持续伤害加成 + 该元素持续伤害）÷ 100）× 通用额外伤害乘区 × 额外持续伤害乘区 × 收割系数 {dot.ReapCoefficient.ToString("0.###", CultureInfo.InvariantCulture)} × 加剧额外增伤 ×{(1 + dot.AggravationExtraDamagePercent / 100.0).ToString("0.###", CultureInfo.InvariantCulture)}（加剧值 {FormatNumber(dot.AggravationPerSecond)} 点、加剧效果 +{FormatNumber(dot.AggravationEffectNetPercent)}%、额外加剧效果 +{FormatNumber(dot.ExtraAggravationEffectNetPercent)}%）× 时空流逝·特性增伤 ×{(dot.Rows.TryGetValue(CalcAffixStatRow.SpacetimeElapseBonus, out StatAffixResult? spacetimeRow) ? spacetimeRow.ExtraFactor.ToString("0.###", CultureInfo.InvariantCulture) : "1")}（仅时空流逝·持续模式）{flameFocusNote}；「持续伤害」专属词缀仅在计算模式为持续时生效，仅「计算模式」选择持续时显示；点击查看明细";
        }

        if (result.Summon is { } summon)
        {
            _dpsStat.ValueText = DpsCalculator.FormatDps(summon.Dps);
            _dpsStat.ToolTipText = $"召唤物秒伤 = 召唤物基础点伤 {FormatNumber(summon.BaseFlat)} × 技能倍率 {FormatNumber(summon.SkillMultiplierPercent)}% × 速度 {summon.Speed.ToString("0.###", CultureInfo.InvariantCulture)} × 召唤物伤害提高（+{FormatNumber(summon.DamageBonusPercent)}%）× 额外召唤物伤害（×{summon.ExtraDamageFactor.ToString("0.###", CultureInfo.InvariantCulture)}）× 暴击期望（暴击率 {FormatNumber(summon.CritChancePercent)}% / 暴伤 {FormatNumber(summon.CritDamagePercent)}%）× 数量 {summon.Count}；仅「计算模式」为召唤物时生效";
        }
        else
        {
            foreach (DetailStatKind summonKind in SummonStatKinds)
            {
                _linkedStatVms[summonKind].ValueText = "--";
            }
        }

        ApplyMonsterMitigationRows(result.MonsterMitigation);
        UpdateOutputGroupVisibility();

        if (IsDetailOpen)
        {
            RefreshDetailContent();
        }
    }

    /// <summary>核心「每秒击中伤害」行：已选择技能时显示四舍五入整数（如 12,345），未选择技能时显示 "--"。</summary>
    private void ApplyDpsRow(DpsResult? dps)
    {
        // 爆裂并入「选择技能」后：选中爆裂时主「秒伤」显示爆裂 DPS（单次期望伤害 × 触发频率），
        // 不再使用通用直接攻击 DPS（通用 DpsCalculator 仍为爆裂计算基础点伤 / 技能等级等）。
        if (SelectedSkill?.IsSpecialSkill == true && _lastBurst is { } burstSelected)
        {
            string name = burstSelected.SkillName;
            string revivalRateText = burstSelected.RevivalExtraTriggerRate > 0
                ? $"，追忆复苏额外触发 +{FormatNumber(burstSelected.RevivalExtraTriggerRate)} 次/秒"
                : string.Empty;
            string triggerText = $"仅暴气状态下按冷却上限触发，不考虑击中频率与暴击率{revivalRateText}";
            _dpsStat.ValueText = DpsCalculator.FormatDps(burstSelected.ExpectedDps);
            _dpsStat.ToolTipText = $"{name} DPS = {name}单次期望伤害 {FormatNumber(burstSelected.ExpectedHit)} × 触发频率 {FormatNumber(burstSelected.TriggerRate)} 次/秒（{name}冷却 {FormatNumber(burstSelected.CooldownSeconds)} 秒，{triggerText}）；点击查看明细";
            if (_linkedStatVms.TryGetValue(DetailStatKind.HitDamage, out var burstHitStat))
            {
                burstHitStat.ToolTipText = $"选中「{name}」特殊技能：每次击中伤害 = {name}单次期望伤害 {FormatNumber(burstSelected.ExpectedHit)}（与英雄独立算法一致）；每秒击中伤害 = {name} DPS = {FormatNumber(burstSelected.ExpectedHit)} × {FormatNumber(burstSelected.TriggerRate)} 次/秒 = {FormatNumber(burstSelected.ExpectedDps)}；点击查看明细";
            }
            return;
        }

        if (_linkedStatVms.TryGetValue(DetailStatKind.HitDamage, out var genericHitStat))
        {
            genericHitStat.ToolTipText = HitDamageGenericToolTip;
        }

        // 熔火贯注专属火焰持续秒伤（492 × 每秒触发次数（含 1 + 额外贯注几率）× 技能效果持续时间系数）
        // 并入主秒伤：贯注被动通常为「增益」模式、通用击中 DPS 为 0，故直接展示该专属秒伤；
        // 携带火石的持续派生若仍有击中 DPS，则两者相加（该数值同时已并入「持续伤害秒伤」行）。
        if (_flameFocusDotDps > 1e-9)
        {
            double hitPart = dps is { HasSkill: true } ? Math.Max(0, dps.TotalDps) : 0;
            double total = hitPart + _flameFocusDotDps;
            _dpsStat.ValueText = DpsCalculator.FormatDps(total);
            string flameNote = $"熔火贯注火焰持续秒伤 = 492 × 每秒触发次数（已含 1 + 额外贯注几率）× 技能效果持续时间系数 = {FormatNumber(_flameFocusDotDps)}";
            _dpsStat.ToolTipText = hitPart > 1e-9
                ? $"每秒伤害 = 每秒击中伤害 {FormatNumber(hitPart)} + {flameNote} = {FormatNumber(total)}；该火焰持续秒伤同时已计入「持续伤害秒伤」，额外贯注几率不重复乘算；点击查看明细"
                : $"{flameNote} = {FormatNumber(total)}；该火焰持续秒伤同时已计入「持续伤害秒伤」，额外贯注几率不重复乘算；点击查看明细";
            return;
        }

        if (dps is null || !dps.HasSkill)
        {
            _dpsStat.ValueText = "--";
            _dpsStat.ToolTipText = SkillCalcModeRules.IsMovementSkill(ResolveSkillForMode(SelectedSkill))
                ? "位移技能不计算每秒伤害（DPS）；技能自带词缀仍计入属性行；点击查看明细"
                : "每秒击中伤害 = 每次击中伤害 × 每秒频率；每次击中伤害 = Σ 各元素 [ 基础点伤 ×（1 + 普通增伤% ÷ 100）× 额外乘区 × 承伤系数 × 暴击期望 × 霰弹有效命中倍率 ]；未选择技能时显示 --；点击查看明细";
            return;
        }

        _dpsStat.ValueText = DpsCalculator.FormatDps(dps.TotalDps);
        string kind = dps.IsAttackSkill == true ? "攻击技能" : "法术技能";
        string shotNote = dps.Shot is { UsesAllProjectiles: true } shot
            ? $" × 有效命中倍率 {shot.EffectiveHitFactor.ToString("0.###", CultureInfo.InvariantCulture)}（{FormatNumber(shot.ProjectileCount)} 个投射物、霰弹衰减 {FormatNumber(shot.DecayPercent)}%、后续每发 {FormatNumber(shot.SubsequentDamageFactor * 100)}% 伤害）"
            : string.Empty;
        string frostbiteNote = dps.Frostbite is { IsActive: true } frost
            ? $" × 冰结增伤（冰霜元素 ×{FormatNumber(frost.Factor)}：冰结值 {FormatNumber(frost.Value)} 点 ÷ 100 × 实际冰结效果 {FormatNumber(frost.EffectPercent)}% = 额外 +{FormatNumber(frost.ExtraDamagePercent)}% 受到冰冷伤害）"
            : string.Empty;
        string paralysisNote = dps.Paralysis is { IsActive: true } para
            ? $" × 麻痹增伤（闪电元素 ×{FormatNumber(para.Factor)}：{para.Stacks} 层 × 每层 {FormatNumber(para.PerStackPercent)}%（5% × 实际麻痹效果 {FormatNumber(para.EffectPercent)}%）= 额外 +{FormatNumber(para.ExtraDamagePercent)}% 受到闪电伤害）"
            : string.Empty;
        string skillLevelNote = dps.SkillLevel is { } sl && (sl.HasBonus || sl.HasExtraDamage)
            ? $" × 技能等级额外增伤（{sl.Describe()}）"
            : string.Empty;
        string phantomNote = dps.Phantom is { IsPhantomSkill: true, HasAnyEffect: true } ph
            ? $" × 影袭幻影（{ph.DescribeShort()}）"
            : string.Empty;
        string heroBaseNote = _lastSeething is not null || _lastRanger is { IsProjectileSkill: true }
            || _lastLethalFlash is { IsProjectileSkill: true } || _lastZealot is { IsProjectileSkill: true }
            || _lastWindStalker is { IsAttackSkill: true }
            ? "；本行为未计入英雄特性专属倍率的「本体基础秒伤」，右栏英雄算法行在此基础上叠加缴械 / 盛怒增伤 / 灵体复制等特性口径"
            : string.Empty;
        _dpsStat.ToolTipText = $"每秒击中伤害 = 每次击中伤害 {FormatNumber(dps.HitDamage)} × 每秒频率 {dps.FrequencyPerSecond.ToString("0.###", CultureInfo.InvariantCulture)} 次/秒（{dps.SpeedKind} {FormatNumber(dps.Speed)}；连续攻击不提供频率倍率，+20% 攻速已计入「攻击速度加成」）；每次击中伤害 = Σ 各元素 [ 基础点伤 ×（1 + 普通增伤 {FormatSigned(dps.GenericIncreasePercent)}% ÷ 100）× 额外乘区 × 承伤系数 × 暴击期望 ×{dps.CritExpectation.ToString("0.###", CultureInfo.InvariantCulture)} ]{shotNote}{frostbiteNote}{paralysisNote}{skillLevelNote}{phantomNote}（{dps.SkillName} · {kind}）{heroBaseNote}；点击查看明细";
    }

    /// <summary>狂人1追忆复苏「英雄的多谋」装配后，爆裂专属输出行同步改名为「爆裂术」并更新口径提示。</summary>
    private void UpdateBurstStatLabels(bool isSpell)
    {
        string name = isSpell ? "爆裂术" : "爆裂";
        string typeLabel = isSpell ? "法术" : "攻击";
        string baseText = isSpell
            ? "1166-1944 点法术物理伤害（均值 1555，伤害效用 288%）"
            : "340% 武器伤害（双持平均）";
        string triggerText = isSpell
            ? "「英雄的多谋」：暴气状态下按爆裂术冷却上限触发（1 ÷ 有效冷却），不考虑击中频率与暴击率；追忆复苏「震怒高吼」额外触发一次爆裂（基础冷却 0.3 秒，同吃冷却回复加成）按同一个有效冷却叠加"
            : "暴气状态下按爆裂冷却上限触发（1 ÷ 有效冷却），不考虑击中频率与暴击率；追忆复苏「震怒高吼」额外触发一次爆裂（基础冷却 0.3 秒，同吃冷却回复加成）按同一个有效冷却叠加";
        _burstStats[0].SetName($"{name}技能等级");
        _burstStats[0].ToolTipText = $"{name}技能等级 = 基础 20 + 适用于{name}的技能等级加成；每超过 20 级提供额外增伤";
        _burstStats[1].SetName($"{name}单次期望伤害");
        _burstStats[1].ToolTipText = $"{name}单次期望伤害 = {baseText} × 属性 × 通用增伤 × {typeLabel}增伤 × 怒火特性 × 技能等级额外增伤（不计暴击期望）" + (isSpell ? " × 法术迸发层数 × 迸发专有增伤" : string.Empty);
        _burstStats[2].SetName($"{name}冷却");
        _burstStats[2].ToolTipText = $"{name}冷却 = 0.3 秒 ÷（1 + 冷却回复速度%）；尽情挥发将攻击速度加成按比例转为冷却回复，基础特性 Lv.5 人造月亮每 10 点怒气提供 1.5% 冷却回复";
        _burstStats[3].SetName($"{name}触发频率");
        _burstStats[3].ToolTipText = triggerText;
        _burstStats[4].SetName($"{name} DPS");
        _burstStats[4].ToolTipText = $"{name} DPS = {name}单次期望伤害 × {name}触发频率";
        _burstStats[5].SetName($"{name}范围加成");
        _burstStats[5].ToolTipText = $"{name}基础范围 3 米；暴怒原罪额外 +200% {name}范围";
        _burstStats[6].SetName($"{name}怒气收支");
        _burstStats[6].ToolTipText = $"暴气状态下基础特性每秒消耗 15 点怒气；义愤填膺改为每秒生成 18~40 点怒气，同时{name}每次消耗 8~4 点怒气";
    }

    /// <summary>选中爆裂 / 爆裂术（狂人1 特殊技能）时的秒伤明细：四卡 = 基础伤害 / 触发频率 / 单次伤害乘区 / 秒伤。</summary>
    private void ApplyBurstDpsDetail(BurstSkillCalculationResult burst)
    {
        string name = burst.SkillName;
        DetailTitle = $"每秒击中伤害 · 计算明细（{name} · 特殊技能）";
        DetailBaseLabel = $"{name}基础伤害";
        DetailBaseValueText = FormatNumber(burst.BaseFlatDamage);
        DetailBaseFormulaText = string.Empty;
        DetailFlatLabel = "触发频率";
        DetailFlatTotalText = $"{FormatNumber(burst.TriggerRate)} 次/秒";
        DetailFlatSubText = string.Empty;
        double totalMultiplier = burst.BaseFlatDamage > 1e-9 ? burst.ExpectedHit / burst.BaseFlatDamage : 0;
        DetailPercentLabel = "单次伤害乘区";
        DetailPercentTotalText = totalMultiplier > 0
            ? "×" + totalMultiplier.ToString("0.###", CultureInfo.InvariantCulture)
            : "×1";
        DetailPercentSubText = string.Empty;
        DetailResultLabel = "每秒击中伤害";
        DetailResultText = DpsCalculator.FormatDps(burst.ExpectedDps);
        DetailResultSubText = string.Empty;
        DetailFormulaHint = $"公式：{name} DPS = {name}单次期望伤害 × 触发频率；触发频率只看冷却上限（1 ÷ 冷却）与追忆复苏额外触发，不考虑击中频率与暴击率。" + (burst.RevivalNote.Length > 0 ? $" {burst.RevivalNote}" : string.Empty);
        DetailEmptyHint = burst.TriggerRate <= 0
            ? $"当前{name}触发频率为 0（未暴气）；{name}需要在「角色」页勾选暴气。"
            : $"{name}当前可触发：DPS = 单次期望伤害 × 触发频率。";
        DpsElementRows = Array.Empty<DpsElementRowViewModel>();

        var items = new List<AffixContributionDetailViewModel>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        CalcAffixStatRow[] rows =
        {
            CalcAffixStatRow.BurstSkillLevel, CalcAffixStatRow.BurstDamage, CalcAffixStatRow.BurstCooldown,
            CalcAffixStatRow.BurstArea, CalcAffixStatRow.BurstRageFlow,
        };
        foreach (CalcAffixStatRow row in rows)
        {
            if (!_statResults.TryGetValue(row, out StatAffixResult? rowResult))
            {
                continue;
            }

            foreach (StatAffixContribution contribution in rowResult.Contributions)
            {
                AffixContributionDetailViewModel vm = AffixContributionDetailViewModel.FromStatAffix(contribution);
                string key = vm.SourceText + "|" + vm.SlotText + "|" + vm.AffixName + "|" + vm.Text + "|" + vm.ContributionText;
                if (seen.Add(key))
                {
                    items.Add(vm);
                }
            }
        }

        SetDetailContributions(items);
    }

    /// <summary>
    /// 「秒伤」明细弹窗：四卡为 基础点伤合计 / 速度 / 普通增伤乘区 / 秒伤；下方逐元素列出 元素 / 基础点伤 / 元素增伤 / 额外乘区 / 承伤系数 / 秒伤，
    /// 来源列表汇总普通增伤、元素专项增伤、额外乘区、双倍几率、速度、暴击与穿透词缀。
    /// </summary>
    private void ApplyDpsDetail(DpsResult? dps)
    {
        DetailAccentBrush = ToBrush(DpsAccentHex);

        // 爆裂（特殊技能）选中时：秒伤明细按爆裂口径（单次期望伤害 × 触发频率）展示。
        if (SelectedSkill?.IsSpecialSkill == true && _lastBurst is { } burstSelected)
        {
            ApplyBurstDpsDetail(burstSelected);
            return;
        }

        if (dps is null || !dps.HasSkill)
        {
            DetailTitle = "每秒击中伤害 · 计算明细";
            DetailBaseLabel = "基础点伤合计";
            DetailBaseValueText = "0";
            DetailBaseFormulaText = string.Empty;
            DetailFlatLabel = "每秒频率";
            DetailFlatTotalText = "0 次/秒";
            DetailFlatSubText = string.Empty;
            DetailPercentLabel = "共用普通增伤（元素另加）";
            DetailPercentTotalText = "×1";
            DetailPercentSubText = string.Empty;
            DetailResultLabel = "每秒击中伤害";
            DetailResultText = "--";
            DetailResultSubText = string.Empty;
            DetailFormulaHint = "公式：每秒击中伤害 = 每次击中伤害 × 每秒频率；每次击中伤害 = Σ 各元素 [ 基础点伤 ×（1 + 普通增伤% ÷ 100）× 额外乘区 × 承伤系数 × 暴击期望 × 霰弹有效命中倍率 ]。";
            DetailEmptyHint = dps?.EmptyHint ?? "未选择技能：请在上方「选择技能」中选择技能栏已配置的主动技能。";
            DpsElementRows = Array.Empty<DpsElementRowViewModel>();
            SetDetailContributions(Array.Empty<AffixContributionDetailViewModel>());
            return;
        }

        bool isAttack = dps.IsAttackSkill == true;
        double genericMultiplier = 1 + dps.GenericIncreasePercent / 100.0;
        string genericMultText = "×" + genericMultiplier.ToString("0.###", CultureInfo.InvariantCulture);
        string critMultText = "×" + dps.CritExpectation.ToString("0.###", CultureInfo.InvariantCulture);

        string modeSuffix = dps.Shot is { UsesAllProjectiles: true } ? " · 所有投射物" : string.Empty;
        DetailTitle = $"每秒击中伤害 · 计算明细（{dps.SkillName} · {(isAttack ? "攻击技能" : "法术技能")}{modeSuffix}）";
        DetailBaseLabel = "基础点伤合计";
        DetailBaseValueText = FormatNumber(dps.BaseFlatTotal);

        DetailFlatLabel = "每秒频率";
        DetailFlatTotalText = $"{FormatNumber(dps.FrequencyPerSecond)} 次/秒";

        DetailPercentLabel = "共用普通增伤（元素另加）";
        DetailPercentTotalText = genericMultText;
        // 秒伤明细：四卡只显示指标名与数值，不再显示下方说明文案（2026-12-27 用户要求删除）
        DetailBaseFormulaText = string.Empty;
        DetailFlatSubText = string.Empty;
        DetailPercentSubText = string.Empty;
        DetailResultSubText = string.Empty;

        DetailResultLabel = "每秒击中伤害";
        DetailResultText = DpsCalculator.FormatDps(dps.TotalDps);
        // 公式只保留一行总式，具体加成看下方来源列表（2026-12-28 用户要求：公式简化、只写来源）
        DetailFormulaHint = "公式：每秒击中伤害 = 每次击中伤害 × 每秒频率；每次击中伤害 = Σ 各元素 [ 基础点伤 ×（1 + 普通增伤% ÷ 100）× 额外乘区 × 承伤系数 × 暴击期望 × 霰弹有效命中倍率 × 连续攻击综合倍率 ]；每秒频率 = 速度（连续攻击 +20% 攻速已计入「攻击速度加成」，不提供频率倍率）。";
        DetailEmptyHint = dps.EmptyHint;

        string shotFactorText = dps.Shot is { UsesAllProjectiles: true }
            ? $" × 有效命中倍率 {dps.Shot.EffectiveHitFactor.ToString("0.###", CultureInfo.InvariantCulture)}"
            : string.Empty;
        var rows = new List<DpsElementRowViewModel>(dps.Elements.Count);
        foreach (DpsElementResult el in dps.Elements)
        {
            string extraText = "×" + el.ExtraFactor.ToString("0.###", CultureInfo.InvariantCulture);
            string takenText = "×" + el.TakenFactor.ToString("0.###", CultureInfo.InvariantCulture);
            string frostbiteText = el.FrostbiteFactor != 1
                ? $" × 冰结增伤 {el.FrostbiteFactor.ToString("0.###", CultureInfo.InvariantCulture)}"
                : string.Empty;
            string paralysisText = el.ParalysisFactor != 1
                ? $" × 麻痹增伤 {el.ParalysisFactor.ToString("0.###", CultureInfo.InvariantCulture)}"
                : string.Empty;
            string skillLevelFactorText = dps.SkillLevel is { HasExtraDamage: true } levelSnap
                ? $" × 技能等级额外增伤 {levelSnap.ExtraDamageFactor.ToString("0.####", CultureInfo.InvariantCulture)}"
                : string.Empty;
            string phantomFactorText = el.PhantomFactor != 1
                ? $" × 影袭幻影倍率 {el.PhantomFactor.ToString("0.####", CultureInfo.InvariantCulture)}（本体 1 次 + 幻影同目标等效命中）"
                : string.Empty;
            string selfBuffFactorText = el.SelfBuffFactor != 1
                ? $" × 凋零刺击满层增益 {el.SelfBuffFactor.ToString("0.####", CultureInfo.InvariantCulture)}（仅腐蚀元素）"
                : string.Empty;
            string tip = $"{el.Name}：每次击中 {FormatNumber(el.HitDamage)} = 基础点伤 {FormatNumber(el.BaseFlat)} × 普通增伤合计 {el.NormalFactor:0.####}（元素及转化、通用、技能、辅助加算）× 额外乘区 {extraText} × 承伤系数 {takenText}{frostbiteText}{paralysisText} × 暴击期望 {critMultText}{shotFactorText}{skillLevelFactorText}{phantomFactorText}{selfBuffFactorText}；每秒 {DpsCalculator.FormatDps(el.Dps)} = 每次击中 × 速度 {FormatNumber(dps.Speed)} 次/秒（含连续攻击后整体每秒击中伤害 {DpsCalculator.FormatDps(dps.TotalDps)}）"
                + (dps.Shot is { UsesAllProjectiles: true } ? $"（单投射物 {DpsCalculator.FormatDps(el.SingleProjectileDps)}）" : string.Empty);
            rows.Add(new DpsElementRowViewModel(
                el.Name,
                el.AccentHex,
                FormatNumber(el.BaseFlat),
                FormatSigned(el.ElementBonusPercent) + "%",
                extraText,
                takenText,
                DpsCalculator.FormatDps(el.Dps),
                tip));
        }

        DpsElementRows = rows;

        // 来源词缀列表：普通增伤 / 元素专项增伤 / 额外乘区 / 双倍几率 / 速度 / 暴击 / 穿透 / 配置项怪物护甲与抗性
        var items = new List<AffixContributionDetailViewModel>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        void Add(AffixContributionDetailViewModel vm)
        {
            string key = vm.SourceText + "|" + vm.SlotText + "|" + vm.AffixName + "|" + vm.Text + "|" + vm.ContributionText;
            if (seen.Add(key))
            {
                items.Add(vm);
            }
        }

        foreach (StatAffixContribution c in dps.GenericContributions)
        {
            Add(AffixContributionDetailViewModel.FromStatAffix(c with { CustomLabel = "普通增伤" }, brushHexOverride: "#E8C478"));
        }

        if (_lastBasicFlatDamage is { } bfd)
        {
            foreach (BasicFlatElementResult el in bfd.Elements)
            {
                foreach (StatAffixContribution c in el.Contributions)
                {
                    if (c.Kind == StatAffixContributionKind.Percent
                        && c.CustomLabel is { } label
                        && label.Contains("伤害加成", StringComparison.Ordinal))
                    {
                        Add(AffixContributionDetailViewModel.FromStatAffix(c with { CustomLabel = "元素增伤" }, brushHexOverride: "#FF7A45"));
                    }
                }
            }
        }

        // 同类合并分组标签（2026-12-29 用户指定合并口径）：
        // 双倍几率 + 技能等级 → 额外乘区；原「百分比」（暴击来源）→ 暴击（合并行显示暴击增伤）；
        // 承伤 + 穿透 → 对怪物额外；冰结增伤 + 冰结值 → 冰结增伤；普通/额外速度 → 施法速度（合并行显示最终速度）。
        const string extraGroupLabel = "额外乘区";
        const string critGroupLabel = "暴击";
        const string monsterGroupLabel = "对怪物额外";
        const string frostbiteGroupLabel = "冰结增伤";
        string speedGroupLabel = dps.SpeedKind;
        var summaryOverrides = new Dictionary<string, (string ValueText, string Hint)>(StringComparer.Ordinal);

        foreach (StatAffixContribution c in dps.ExtraContributions)
        {
            Add(AffixContributionDetailViewModel.FromStatAffix(c with { CustomLabel = extraGroupLabel }, brushHexOverride: "#C478F2"));
        }

        double doubleChanceFactor = 1.0;
        if (_statResults.TryGetValue(CalcAffixStatRow.DoubleDamageChance, out StatAffixResult? doubleRow))
        {
            if (doubleRow.ResultValue > 0)
            {
                doubleChanceFactor = 1 + Math.Clamp(doubleRow.ResultValue, 0, 100) / 100.0;
                foreach (StatAffixContribution c in doubleRow.Contributions)
                {
                    Add(AffixContributionDetailViewModel.FromStatAffix(c with { CustomLabel = extraGroupLabel }, brushHexOverride: "#C478F2"));
                }
            }
        }

        foreach (StatAffixContribution c in dps.SpeedContributions)
        {
            Add(AffixContributionDetailViewModel.FromStatAffix(c with { CustomLabel = speedGroupLabel }, brushHexOverride: "#7C8CFF"));
        }

        foreach (StatAffixContribution c in dps.CritContributions)
        {
            Add(AffixContributionDetailViewModel.FromStatAffix(c with { CustomLabel = critGroupLabel }, brushHexOverride: "#F2C94C"));
        }

        foreach (StatAffixContribution c in dps.PenetrationContributions)
        {
            Add(AffixContributionDetailViewModel.FromStatAffix(c with { CustomLabel = monsterGroupLabel }, brushHexOverride: "#58C6FF"));
        }

        if (_lastMonsterMitigation is { } mm)
        {
            items.Add(AffixContributionDetailViewModel.ForSurvivalRow(
                "配置项", "怪物护甲", $"护甲 {FormatNumber(mm.MonsterArmor)}", "配置", "#D6A85A",
                "配置项怪物护甲",
                $"物理 ×{mm.PhysicalTakenFactor.ToString("0.###", CultureInfo.InvariantCulture)} / 非物理 ×{Math.Max(0, 1 - mm.NonPhysicalArmorReductionPercent / 100.0).ToString("0.###", CultureInfo.InvariantCulture)}", monsterGroupLabel));
            items.Add(AffixContributionDetailViewModel.ForSurvivalRow(
                "配置项", "怪物抗性", $"抗性 {FormatNumber(mm.MonsterResistancePercent)}%", "配置", "#C478F2",
                "配置项怪物抗性（四系共用）",
                FormatFourPercent(mm.EffectiveResistancePercents), monsterGroupLabel));
        }

        if (dps.Shot is { UsesAllProjectiles: true } shotProfile)
        {
            items.Add(AffixContributionDetailViewModel.ForSurvivalRow(
                "技能模式", "霰弹效应", $"{FormatNumber(shotProfile.ProjectileCount)} 个投射物",
                $"衰减 {FormatNumber(shotProfile.DecayPercent)}%", "#F27A4A",
                shotProfile.DecaySource,
                $"×{shotProfile.EffectiveHitFactor.ToString("0.###", CultureInfo.InvariantCulture)}", "霰弹衰减"));
        }

        string? frostbiteSummaryText = null;
        string? frostbiteSummaryHint = null;
        if (dps.Frostbite is { IsActive: true } frostbite)
        {
            items.Add(AffixContributionDetailViewModel.ForSurvivalRow(
                "配置项", "冰结增伤", $"冰结值 {FormatNumber(frostbite.Value)} 点",
                $"额外 +{FormatNumber(frostbite.ExtraDamagePercent)}%", "#4CC2FF",
                "配置项勾选「怪物被冰结」",
                $"×{FormatNumber(frostbite.Factor)}", frostbiteGroupLabel));
            frostbiteSummaryText = "×" + FormatNumber(frostbite.Factor);
            frostbiteSummaryHint = $"冰结增伤与冰结值已合并：冰结值 {FormatNumber(frostbite.Value)} 点 ÷ 100 × 实际冰结效果 {FormatNumber(frostbite.EffectPercent)}% = 额外 +{FormatNumber(frostbite.ExtraDamagePercent)}% 受到冰冷伤害（乘区 ×{FormatNumber(frostbite.Factor)}，仅冰霜元素；点击展开查看冰结值来源）";

            if (_statResults.TryGetValue(CalcAffixStatRow.FrostbiteValue, out StatAffixResult? frostbiteValueRow))
            {
                foreach (StatAffixContribution c in frostbiteValueRow.Contributions)
                {
                    Add(AffixContributionDetailViewModel.FromStatAffix(c with { CustomLabel = frostbiteGroupLabel }, brushHexOverride: "#4CC2FF"));
                }
            }

            if (_statResults.TryGetValue(CalcAffixStatRow.FrostbiteEffect, out StatAffixResult? frostbiteEffectRow))
            {
                foreach (StatAffixContribution c in frostbiteEffectRow.Contributions)
                {
                    Add(AffixContributionDetailViewModel.FromStatAffix(c with { CustomLabel = frostbiteGroupLabel }, brushHexOverride: "#58C6FF"));
                }
            }
        }

        if (dps.Paralysis is { IsActive: true } paralysis)
        {
            items.Add(AffixContributionDetailViewModel.ForSurvivalRow(
                "配置项", "麻痹增伤", $"麻痹 {paralysis.Stacks} 层",
                $"额外 +{FormatNumber(paralysis.ExtraDamagePercent)}%", "#E8C34A",
                "配置项勾选「怪物被麻痹」",
                $"×{FormatNumber(paralysis.Factor)}", "麻痹增伤"));
            if (_statResults.TryGetValue(CalcAffixStatRow.ParalysisEffect, out StatAffixResult? paralysisEffectRow))
            {
                foreach (StatAffixContribution c in paralysisEffectRow.Contributions)
                {
                    Add(AffixContributionDetailViewModel.FromStatAffix(c with { CustomLabel = "麻痹效果" }, brushHexOverride: "#E8C34A"));
                }
            }
        }

        if (dps.SkillLevel is { } skillLevel)
        {
            foreach (SkillLevelBonusSource src in skillLevel.Sources)
            {
                items.Add(AffixContributionDetailViewModel.ForSurvivalRow(
                    src.SourceTab,
                    src.ItemTitle,
                    src.SlotLabel,
                    src.TierBadge,
                    "#7C8CFF",
                    src.Text,
                    $"{FormatSigned(src.TotalValue)} 级",
                    extraGroupLabel));
            }

            if (skillLevel.HasBonus || skillLevel.HasExtraDamage)
            {
                string factorText = "×" + skillLevel.ExtraDamageFactor.ToString("0.####", CultureInfo.InvariantCulture);
                items.Add(AffixContributionDetailViewModel.ForSurvivalRow(
                    "技能等级",
                    "技能等级加成汇总",
                    $"实际 Lv.{skillLevel.EffectiveLevel}",
                    $"面板 Lv.{skillLevel.BaseLevel}（数据按 Lv.{skillLevel.DataLevel} 取）",
                    "#7C8CFF",
                    "上方技能等级来源汇总（等级提升带来的额外增伤）",
                    factorText,
                    extraGroupLabel));
            }
        }

        if (dps.Phantom is { IsPhantomSkill: true } phantom)
        {
            foreach (PhantomSource src in phantom.Sources)
            {
                string rightText;
                string kindLabel;
                if (src.Kind == PhantomSourceKind.ProcCount)
                {
                    rightText = $"期望 +{FormatNumber(src.CountContribution)} 个";
                    kindLabel = "幻影数量期望";
                }
                else if (src.Kind == PhantomSourceKind.ExtraDamage)
                {
                    double srcFactor = 1 + src.ExtraDamagePercent / 100.0;
                    rightText = "×" + srcFactor.ToString("0.####", CultureInfo.InvariantCulture);
                    kindLabel = "额外幻影伤害";
                }
                else
                {
                    rightText = $"{FormatSigned(src.CountContribution)} 个";
                    kindLabel = "幻影数量";
                }

                items.Add(AffixContributionDetailViewModel.ForSurvivalRow(
                    src.SourceTab,
                    src.ItemTitle,
                    src.SlotLabel,
                    src.TierBadge,
                    "#A78BFA",
                    src.Text,
                    rightText,
                    kindLabel));
            }

            if (phantom.HasAnyEffect)
            {
                string countText = phantom.ExpectedProcPhantomCount > 1e-9
                    ? $"幻影期望 {FormatNumber(phantom.ExpectedPhantomCount)} 个（固定 {phantom.DeterministicPhantomCount} + 概率期望 {FormatNumber(phantom.ExpectedProcPhantomCount)}）"
                    : $"幻影 {phantom.DeterministicPhantomCount} 个";
                items.Add(AffixContributionDetailViewModel.ForSurvivalRow(
                    "影袭",
                    "影袭幻影倍率",
                    countText,
                    $"同目标等效命中 {phantom.EffectivePhantomHits.ToString("0.###", CultureInfo.InvariantCulture)} 次",
                    "#A78BFA",
                    "上方幻影来源汇总",
                    "×" + phantom.SingleTargetFactor.ToString("0.####", CultureInfo.InvariantCulture),
                    "影袭幻影"));
            }
            else
            {
                items.Add(AffixContributionDetailViewModel.ForSurvivalRow(
                    "影袭",
                    "影袭幻影",
                    "幻影数量 0",
                    "初始 0",
                    "#A78BFA",
                    "技能「影袭」（未附加幻影来源）",
                    "×1",
                    "影袭幻影"));
            }

            if (phantom.HasSelfBuff)
            {
                items.Add(AffixContributionDetailViewModel.ForSurvivalRow(
                    "技能",
                    "凋零刺击",
                    $"满 {phantom.SelfBuffStacks} 层",
                    $"每层 +{FormatNumber(phantom.SelfBuffCorrosionExtraPercentPerStack)}%",
                    "#A78BFA",
                    "技能「凋零刺击」满层增益（默认满层）",
                    "×" + phantom.SelfBuffCorrosionFactor.ToString("0.####", CultureInfo.InvariantCulture),
                    "满层增益"));
            }
        }

        // 各合并分组行右侧汇总值（按用户口径显示参考乘积 / 暴击增伤 / 怪物承伤系数 / 冰结乘区 / 最终速度）
        double extraRefFactor = dps.ExtraContributions
            .Aggregate(1.0, (acc, c) => acc * (1 + c.TotalValue / 100.0));
        double skillLevelFactor = dps.SkillLevel is { HasExtraDamage: true } slExtra ? slExtra.ExtraDamageFactor : 1.0;
        double mergedExtraRefFactor = extraRefFactor * doubleChanceFactor * skillLevelFactor;
        summaryOverrides[extraGroupLabel] = (
            "×" + mergedExtraRefFactor.ToString("0.###", CultureInfo.InvariantCulture),
            $"额外乘区参考乘积（已并入双倍几率乘区 ×{doubleChanceFactor.ToString("0.###", CultureInfo.InvariantCulture)} 与技能等级额外增伤 ×{skillLevelFactor.ToString("0.####", CultureInfo.InvariantCulture)}；各元素实际按适用乘区结算，点击展开查看每条来源）");

        double critBonusPercent = (dps.CritExpectation - 1.0) * 100.0;
        summaryOverrides[critGroupLabel] = (
            FormatSigned(critBonusPercent) + "%",
            $"暴击合并增伤：暴击率 {FormatNumber(dps.CritChancePercent)}%、暴击伤害 {FormatNumber(dps.CritDamagePercent)}% → 暴击期望 ×{dps.CritExpectation.ToString("0.###", CultureInfo.InvariantCulture)}，相对不暴击提升 {FormatSigned(critBonusPercent)}% 伤害（不再把暴击值%与暴击伤害%直接相加）");

        if (dps.Elements.Count > 0)
        {
            double minTaken = dps.Elements.Min(e => e.TakenFactor);
            double maxTaken = dps.Elements.Max(e => e.TakenFactor);
            string takenText = Math.Abs(maxTaken - minTaken) < 1e-6
                ? "×" + minTaken.ToString("0.###", CultureInfo.InvariantCulture)
                : $"×{minTaken.ToString("0.###", CultureInfo.InvariantCulture)}~{maxTaken.ToString("0.###", CultureInfo.InvariantCulture)}";
            string perEl = string.Join("，", dps.Elements.Select(e => $"{e.Name} ×{e.TakenFactor.ToString("0.###", CultureInfo.InvariantCulture)}"));
            summaryOverrides[monsterGroupLabel] = (
                "对怪承伤 " + takenText,
                $"承伤与穿透已合并：穿透抗性与护甲降低怪物减伤，与怪物承伤/护甲/抗性共同决定对各元素怪物的伤害收益。当前各元素承伤系数：{perEl}（点击展开查看穿透词缀与护甲/抗性来源）");
        }

        if (frostbiteSummaryText is not null && frostbiteSummaryHint is not null)
        {
            summaryOverrides[frostbiteGroupLabel] = (frostbiteSummaryText, frostbiteSummaryHint);
        }

        summaryOverrides[speedGroupLabel] = dps.SpeedKind == "迸发频率"
            ? ($"{FormatNumber(dps.Speed)} 次/秒",
                $"法术·迸发模式：速度改用配置项「每秒迸发触发次数」{FormatNumber(dps.Speed)} 次/秒，施法速度不再计入（点击展开查看来源）")
            : ($"{FormatNumber(dps.Speed)} 次/秒",
                $"最终{dps.SpeedKind}（已合并普通与额外速度词缀）：基础 {FormatNumber(dps.SpeedBase)} ×（1 + 普通提高 {FormatNumber(dps.SpeedIncreasePercent)}% ÷ 100）× 额外乘区 {dps.SpeedExtraFactor.ToString("0.###", CultureInfo.InvariantCulture)} = {FormatNumber(dps.Speed)} 次/秒（点击展开查看每条速度词缀）");

        SetDetailContributions(items, groupSummaryOverrides: summaryOverrides);
    }

    /// <summary>打开 / 刷新明细前清空上一次弹窗的标题与数值，避免任何分支未命中时残留旧界面。</summary>
    private void ResetDetailDisplay()
    {
        DetailTitle = "词缀影响明细";
        DetailAccentBrush = ToBrush(DpsAccentHex);
        DetailBaseLabel = "基础值合计";
        DetailBaseValueText = "--";
        DetailBaseFormulaText = string.Empty;
        DetailFlatLabel = "基础值合计";
        DetailFlatSubText = "所有固定值相加";
        DetailFlatTotalText = "--";
        DetailPercentLabel = "百分比合计";
        DetailPercentSubText = "所有百分比相加";
        DetailPercentTotalText = "--";
        DetailResultLabel = "最终结果";
        DetailResultText = "--";
        DetailResultSubText = "四舍五入取整";
        DetailFormulaHint = string.Empty;
        DetailEmptyHint = "当前行暂无可展示的明细数据。";
        DetailContributions = Array.Empty<AffixContributionDetailViewModel>();
        DetailContributionGroups = Array.Empty<DetailContributionGroupViewModel>();
    }

    private void RefreshDetailContent()
    {
        if (_openDetailKind != DetailStatKind.SurvivalValue && SurvivalEhpTiles.Count > 0)
        {
            SurvivalEhpTiles = Array.Empty<SurvivalEhpTileViewModel>();
        }

        if (_openDetailKind != DetailStatKind.Dps && DpsElementRows.Count > 0)
        {
            DpsElementRows = Array.Empty<DpsElementRowViewModel>();
        }

        ResetDetailDisplay();

        if (_openDetailKind == DetailStatKind.Dps)
        {
            ApplyDpsDetail(_lastDps);
        }
        else if (_openDetailKind == DetailStatKind.Life && _lastLife is { } life)
        {
            DetailTitle = "生命 · 词缀影响明细";
            DetailAccentBrush = ToBrush(LifeAccentHex);
            DetailBaseLabel = "基础值合计";
            DetailBaseValueText = FormatNumber(life.BaseSum);
            DetailBaseFormulaText = $"基础生命 {FormatNumber(life.BaseLife)}（37 + 等级 {life.Level} × 13）+ 固定值 {FormatSigned(life.FlatTotal)}";
            DetailFlatLabel = "百分比合计";
            DetailFlatSubText = "普通最大生命提高% 相加";
            DetailFlatTotalText = $"{FormatSigned(life.PercentTotal)}%";
            DetailPercentLabel = "额外合计";
            DetailPercentSubText = ExtraSummarySubText(life.Contributions.Count(c => c.Kind == LifeAffixKind.Extra), life.ExtraFactor);
            DetailPercentTotalText = FormatExtraGain(life.ExtraGainPercent);
            DetailResultLabel = "最终生命";
            DetailResultText = life.RoundedMaxLife.ToString(CultureInfo.InvariantCulture);
            DetailFormulaHint = "公式：最终生命 = 基础值合计 ×（1 + 百分比合计 ÷ 100）×（1 + 额外合计 ÷ 100）。基础值合计 = 基础生命 + 固定生命词缀；普通最大生命% 相加，「额外 +N% 最大生命」独立相乘；天赋树节点按已投入点数放大。";
            DetailEmptyHint = "当前词缀列表中暂无影响最大生命的词缀（如「+257 最大生命」「+8% 最大生命」）。";
            SetDetailContributions(life.Contributions.Select(AffixContributionDetailViewModel.FromLife));
        }
        else if (_openDetailKind == DetailStatKind.Shield && _lastShield is { } shield)
        {
            DetailTitle = "护盾 · 词缀影响明细";
            DetailAccentBrush = ToBrush(ShieldAccentHex);
            DetailBaseLabel = "基础值合计";
            DetailBaseValueText = FormatNumber(shield.BaseSum);
            DetailBaseFormulaText = $"固定 {FormatNumber(shield.FlatTotal)} + 装备 {FormatNumber(shield.EquipmentShieldTotal)}";
            DetailFlatLabel = "百分比合计";
            DetailFlatSubText = "最大护盾%与防御值%相加（不含该装备护盾%）";
            DetailFlatTotalText = $"{FormatSigned(shield.PercentTotal)}%";
            DetailPercentLabel = "额外合计";
            DetailPercentTotalText = FormatExtraGain(shield.ExtraGainPercent);
            DetailPercentSubText = ExtraSummarySubText(shield.Contributions.Count(c => c.Kind == ShieldAffixKind.Extra), shield.ExtraFactor);
            DetailResultLabel = "最终护盾";
            DetailResultText = shield.RoundedMaxShield.ToString(CultureInfo.InvariantCulture);
            DetailResultSubText = "四舍五入取整";
            DetailFormulaHint = "公式：最终护盾 = 基础值合计 ×（1 + 百分比合计 ÷ 100）×（1 + 额外合计 ÷ 100）。基础值合计 = 基础护盾 0 + 全局固定护盾 + 各装备自身护盾（每件装备先按自身「该装备护盾」固定值与百分比结算）；百分比合计计入普通最大护盾% 与防御值%，「该装备护盾%」只作用于当前装备基础值、不进入百分比合计；「额外 +N% 最大护盾」计入额外合计独立相乘。";
            DetailEmptyHint = "当前词缀列表中暂无影响护盾的词缀（如「+180 最大护盾」「+8% 最大护盾」「+50 该装备护盾」「+10% 防御值」）。";
            SetDetailContributions(shield.Contributions.Select(AffixContributionDetailViewModel.FromShield));
        }
        else if (_openDetailKind == DetailStatKind.Mana && _lastMana is { } mana)
        {
            DetailTitle = "魔力 · 词缀影响明细";
            DetailAccentBrush = ToBrush(ManaAccentHex);
            DetailBaseLabel = "基础值合计";
            DetailBaseValueText = FormatNumber(mana.BaseSum);
            DetailBaseFormulaText = $"基础魔力 {FormatNumber(mana.BaseMana)}（35 + 等级 {mana.Level} × 5）+ 固定值 {FormatSigned(mana.FlatTotal)}";
            DetailFlatLabel = "百分比合计";
            DetailFlatSubText = "普通最大魔力提高% 相加";
            DetailFlatTotalText = $"{FormatSigned(mana.PercentTotal)}%";
            DetailPercentLabel = "额外合计";
            DetailPercentSubText = ExtraSummarySubText(mana.Contributions.Count(c => c.Kind == ManaAffixKind.Extra), mana.ExtraFactor);
            DetailPercentTotalText = FormatExtraGain(mana.ExtraGainPercent);
            DetailResultLabel = "最终魔力";
            DetailResultText = mana.RoundedMaxMana.ToString(CultureInfo.InvariantCulture);
            DetailFormulaHint = "公式：最终魔力 = 基础值合计 ×（1 + 百分比合计 ÷ 100）×（1 + 额外合计 ÷ 100）。基础值合计 = 基础魔力 + 固定魔力词缀；普通最大魔力% 相加，「额外 +N% 最大魔力」独立相乘；天赋树节点按已投入点数放大。";
            DetailEmptyHint = "当前词缀列表中暂无影响最大魔力的词缀（如「+180 最大魔力」「+8% 最大魔力」）。";
            SetDetailContributions(mana.Contributions.Select(AffixContributionDetailViewModel.FromMana));
        }
        else if (_openDetailKind == DetailStatKind.SurvivalValue && _lastSurvivalValue is { } sv)
        {
            ApplySurvivalValueDetail(sv);
        }
        else if (TryGetBaseFlatTarget(_openDetailKind, out bool isAttackBase, out int flatIdx))
        {
            BasicFlatDamageResult? bfd = isAttackBase ? _lastBasicFlatAttack : _lastBasicFlatSpell;
            if (bfd is not null)
            {
                ApplyBasicFlatDamageDetail(bfd, bfd.Elements[flatIdx]);
            }
        }
        else if ((_openDetailKind == DetailStatKind.MonsterArmorReduction || _openDetailKind == DetailStatKind.MonsterResistance)
                 && _lastMonsterMitigation is { } mm)
        {
            ApplyMonsterMitigationDetail(mm, armorRow: _openDetailKind == DetailStatKind.MonsterArmorReduction);
        }
        else if (_openDetailKind == DetailStatKind.DamageBonus)
        {
            ApplyStatAffixDetail(BuildMergedDamageBonusResult(), _linkedStatVms[_openDetailKind].AccentHexValue, groupLabelOverride: "普通增伤");
        }
        else if (LinkedCalcRowMap.TryGetValue(_openDetailKind, out CalcAffixStatRow calcRow)
            && _statResults.TryGetValue(calcRow, out StatAffixResult? statResult))
        {
            ApplyStatAffixDetail(statResult, _linkedStatVms[_openDetailKind].AccentHexValue);
        }
        else if (_lastResistances is not null)
        {
            ResistanceItemResult? res = _openDetailKind switch
            {
                DetailStatKind.FireResistance => _lastResistances.Fire,
                DetailStatKind.LightningResistance => _lastResistances.Lightning,
                DetailStatKind.ColdResistance => _lastResistances.Cold,
                DetailStatKind.ErosionResistance => _lastResistances.Erosion,
                _ => null,
            };
            if (res is not null)
            {
                ApplyResistanceDetail(res);
            }
        }
        else
        {
            DetailTitle = $"{_linkedStatVms[_openDetailKind].Name} · 词缀影响明细";
            DetailAccentBrush = ToBrush(_linkedStatVms[_openDetailKind].AccentHexValue);
            DetailResultText = _linkedStatVms[_openDetailKind].ValueText;
        }
    }

    private void ApplyResistanceDetail(ResistanceItemResult res)
    {
        DetailTitle = $"{res.Name} · 词缀影响明细";
        DetailAccentBrush = ToBrush(_resistanceStats[(int)res.Element].AccentHexValue);
        DetailBaseLabel = $"基础{res.Name}";
        DetailBaseValueText = $"{FormatNumber(res.BaseValue)}%";
        DetailBaseFormulaText = "默认基础抗性为 0";
        DetailFlatLabel = "词缀抗性合计";
        DetailFlatTotalText = $"{FormatSigned(res.ValueTotal)}%";
        DetailFlatSubText = "所有抗性词缀相加（未封顶）";
        DetailPercentLabel = "当前抗性上限";
        DetailPercentTotalText = $"{FormatNumber(res.Cap)}%";
        DetailPercentSubText = $"基础 60% {(res.CapBonus >= 0 ? "+" : string.Empty)}{FormatNumber(res.CapBonus)}%（最高 90%）";
        DetailResultLabel = $"有效{res.Name}";
        DetailResultText = $"{FormatNumber(res.EffectiveValue)}%";
        DetailResultSubText = res.OverflowValue > 1e-6
            ? $"未封顶合计 {FormatNumber(res.BaseValue + res.ValueTotal)}%，已溢出上限 +{FormatNumber(res.OverflowValue)}%（溢出部分不生效）"
            : "受当前抗性上限限制";
        DetailFormulaHint = "公式：抗性上限 = min(60% + 抗性上限词缀合计, 90%)；有效抗性 = min(基础抗性 0 + 词缀抗性合计, 当前抗性上限)。标有「上限」徽标的词缀仅提高上限。";
        DetailEmptyHint = $"当前词缀列表中暂无影响{res.Name}的词缀（如「+20% 火焰抗性」「+15% 元素抗性」「+2% 抗性上限」）。";
        SetDetailContributions(res.Contributions.Select(AffixContributionDetailViewModel.FromResistance));
    }


    private void ApplySurvivalValueDetail(SurvivalValueResult sv)
    {
        long pool = (_lastLife?.RoundedMaxLife ?? 0) + (_lastShield?.RoundedMaxShield ?? 0);
        DetailTitle = "承伤 · 一次性致死伤害明细（十类一击致死线平均）";
        DetailAccentBrush = ToBrush("#58D6A4");
        DetailBaseLabel = "有效生命池";
        DetailBaseValueText = pool.ToString(CultureInfo.InvariantCulture);
        DetailBaseFormulaText = $"最终生命 {_lastLife?.RoundedMaxLife ?? 0} + 最终护盾 {_lastShield?.RoundedMaxShield ?? 0}（护盾先扣，生命归零即死亡）";
        DetailFlatLabel = "平均承伤系数";
        DetailFlatSubText = "十类承伤系数 D1…D10 之和 ÷ 10";
        DetailFlatTotalText = sv.AverageDamageTakenFactor.ToString("0.####", CultureInfo.InvariantCulture);
        DetailPercentLabel = "平均减伤率";
        DetailPercentSubText = $"击中平均减伤 {FormatNumber(sv.AverageHitReductionPercent)}% · 持续平均减伤 {FormatNumber(sv.AverageDotReductionPercent)}%";
        DetailPercentTotalText = $"{FormatNumber(sv.SurvivalValuePercent)}%";
        DetailResultLabel = "承伤（一次性致死伤害）";
        DetailResultText = FormatEffectiveLifePool(sv.AverageLethalDamage);
        DetailResultSubText = "一次性受到这么多点伤害时角色会死亡 = 十类伤害（物理 / 火焰 / 冰霜 / 闪电 / 腐蚀 × 击中 / 持续）一击致死线 X = 有效生命池 ÷ 承伤系数 D 的平均值（X1 + … + X10）÷ 10；数值越大越耐打 · 敌人等级 " + SurvivalValueCalculator.DefaultEnemyLevel + " · 护甲 " + FormatNumber(sv.ArmorValue);
        DetailFormulaHint = "公式：" + SurvivalValueCalculator.FormulaHint;
        DetailEmptyHint = "暂无关联的护甲、抗性、减伤或承伤转换词缀。";

        // 十类伤害一击致死线：两行五列小方块（sv.Types 顺序为 5 类击中 + 5 类持续），方块内仅显示该类型的一击致死伤害
        var tiles = new List<SurvivalEhpTileViewModel>();
        foreach (SurvivalDamageTypeResult t in sv.Types)
        {
            string lethalText = FormatEffectiveLifePool(t.EffectiveLifePool);
            tiles.Add(new SurvivalEhpTileViewModel(
                t.Name,
                lethalText,
                t.Form == SurvivalDamageForm.Hit ? "#58C6FF" : "#C478F2",
                $"{t.CalculationDescription}\n一击致死线 = 有效生命池 {pool} ÷ 承伤系数 {t.DamageTakenFactor.ToString("0.####", CultureInfo.InvariantCulture)} = {lethalText}"));
        }
        SurvivalEhpTiles = tiles;

        // 下方列表仅列关联词缀来源（护甲 / 四抗 / 三类减伤 / 承伤转换），十类伤害已用上方小方块展示
        var items = new List<AffixContributionDetailViewModel>();

        // 追加去重后的关联词缀来源（护甲 / 四抗 / 三类减伤 / 承伤转换），方便核对词缀出处
        var seen = new HashSet<string>(StringComparer.Ordinal);
        void AddOnce(AffixContributionDetailViewModel vm)
        {
            string key = vm.SourceText + "|" + vm.SlotText + "|" + vm.AffixName + "|" + vm.Text;
            if (seen.Add(key))
            {
                items.Add(vm);
            }
        }
        foreach (StatAffixContribution c in _statResults[CalcAffixStatRow.Armor].Contributions)
        {
            AddOnce(AffixContributionDetailViewModel.FromStatAffix(c with { CustomLabel = "护甲" }, brushHexOverride: "#D6A85A"));
        }
        if (_lastResistances is { } res)
        {
            foreach (ResistanceItemResult item in res.Items)
            {
                foreach (ResistanceContribution c in item.Contributions.Where(c => !c.IsCap))
                {
                    AddOnce(AffixContributionDetailViewModel.FromResistance(c));
                }
            }
        }
        foreach (StatAffixContribution c in sv.ReductionContributions)
        {
            AddOnce(AffixContributionDetailViewModel.FromStatAffix(c));
        }
        foreach (StatAffixContribution c in sv.ConversionContributions)
        {
            AddOnce(AffixContributionDetailViewModel.FromStatAffix(c, brushHexOverride: "#E8C478"));
        }

        SetDetailContributions(items);
    }

    private void ApplyBasicFlatDamageDetail(BasicFlatDamageResult res, BasicFlatElementResult el)
    {
        bool isAttack = res.IsAttackSkill == true;
        bool isSummonBase = res.UsesSummonBase;
        DetailTitle = $"{el.RowName} · 基础点伤明细（{(isSummonBase ? "召唤物技能" : isAttack ? "攻击技能" : "法术技能")}）";
        DetailAccentBrush = ToBrush(el.AccentHex);
        DetailBaseLabel = isSummonBase ? "召唤物基础伤害（该元素）" : isAttack ? "武器基础伤害（该元素）" : "技能面板基础点伤（该元素）";
        DetailBaseValueText = FormatNumber(el.PanelOrWeaponBase);
        DetailBaseFormulaText = isSummonBase
            ? (string.IsNullOrEmpty(res.SummonBaseNote) ? $"召唤物技能：{res.SkillName} Lv.{res.SkillLevel}" : res.SummonBaseNote!)
            : isAttack
                ? (string.IsNullOrEmpty(res.WeaponName) ? "未装备武器（武器基础伤害按 0 计）" : $"武器：{res.WeaponName}（含基底物理、局部物理%与局部附加）")
                : (string.IsNullOrEmpty(res.PanelSourceLine) ? $"技能：{res.SkillName} Lv.{res.SkillLevel}（描述中未解析到该元素的固定数值点伤）" : $"技能：{res.SkillName} Lv.{res.SkillLevel} · {res.PanelSourceLine}");
        DetailFlatLabel = isAttack ? "攻击附加点伤均值" : "法术附加点伤均值";
        DetailFlatTotalText = FormatNumber(el.AddedFlatMean);
        DetailFlatSubText = isAttack
            ? "「攻击附加」+「攻击和法术附加」词缀区间均值合计（未乘倍率）"
            : "「法术附加」+「攻击和法术附加」词缀区间均值合计（未乘倍率）";
        DetailPercentLabel = "技能面板伤害倍率";
        DetailPercentTotalText = FormatNumber(res.Multiplier * 100.0) + "%";
        DetailPercentSubText = $"转换前 {FormatNumber(el.PreConversionValue)} → 转换后 {FormatNumber(el.FinalValue)}（转换流入 +{FormatNumber(el.ConversionIn)} / 转换流出 {FormatNumber(el.ConversionOut)}）";
        DetailResultLabel = el.RowName;
        DetailResultText = FormatNumber(el.FinalValue);
        DetailResultSubText = el.IncomingBonusNotes.Count > 0
            ? string.Join("；", el.IncomingBonusNotes) + $"；加成后参考伤害 {FormatNumber(el.BonusAppliedReferenceValue)}"
            : $"本元素普通增伤 {FormatNumber(el.ElementIncreasePercent)}%，加成后参考点伤 {FormatNumber(el.BonusAppliedReferenceValue)}（行值为基础点伤未乘增伤）";
        DetailFormulaHint = BasicFlatDamageCalculator.BuildFormulaHint(res);
        if (_lastMonsterMitigation is { } mm)
        {
            double takenFactor = mm.DamageTakenFactors[el.Index];
            DetailFormulaHint += $" 对怪承伤参考（基础点伤 × 怪物承伤倍率 ×{takenFactor.ToString("0.###", CultureInfo.InvariantCulture)}，含配置项怪物护甲/抗性与穿透，未乘角色增伤）≈ {FormatNumber(el.FinalValue * takenFactor)}。";
        }
        DetailEmptyHint = "暂无关联的附加点伤、输出伤害转化或元素伤害加成词缀（点伤来源也可来自上方技能描述或武器局部词缀）。";

        var items = new List<AffixContributionDetailViewModel>();
        foreach (BasicFlatSourceRow row in el.SourceRows)
        {
            items.Add(AffixContributionDetailViewModel.ForSurvivalRow(
                row.SourceTab, row.ItemTitle, row.SlotLabel, "来源", el.AccentHex, row.Text, row.RightText, row.KindLabel));
        }
        items.AddRange(el.Contributions.Select(c => AffixContributionDetailViewModel.FromStatAffix(c)));
        SetDetailContributions(items);
    }

    private void ApplyMonsterMitigationRows(MonsterMitigationResult? mm)
    {
        if (mm is null)
        {
            return;
        }

        _monsterArmorReductionStat.ValueText =
            $"{FormatNumber(mm.PhysicalArmorReductionPercent)}% / {FormatNumber(mm.NonPhysicalArmorReductionPercent)}%";
        _monsterArmorReductionStat.ToolTipText =
            $"怪物护甲 {FormatNumber(mm.MonsterArmor)} → 原始护甲减伤 {FormatNumber(mm.RawArmorReductionPercent)}%，扣除护甲减伤穿透 {FormatNumber(mm.ArmorPenetrationPercent)}% 后：物理 / 非物理减伤（非物理按原始 60% 扣穿透；穿透可降到负减伤）；点击查看明细";

        _monsterResistanceStat.ValueText = FormatFourPercent(mm.EffectiveResistancePercents);
        _monsterResistanceStat.ToolTipText =
            $"配置项怪物抗性 {FormatNumber(mm.MonsterResistancePercent)}% 扣除抗性穿透后（四系顺序：火 / 冰 / 电 / 腐）；点击查看抗性穿透词缀明细";
    }

    private void ApplyMonsterMitigationDetail(MonsterMitigationResult mm, bool armorRow)
    {
        var items = new List<AffixContributionDetailViewModel>();
        if (armorRow)
        {
            DetailTitle = "怪物护甲减伤 · 对怪承伤明细";
            DetailAccentBrush = ToBrush("#D6A85A");
            DetailBaseLabel = "原始护甲减伤";
            DetailBaseValueText = $"{FormatNumber(mm.RawArmorReductionPercent)}%";
            DetailBaseFormulaText = $"怪物护甲 {FormatNumber(mm.MonsterArmor)} ÷（0.9×护甲 + 30000），上限 80%";
            DetailFlatLabel = "护甲减伤穿透";
            DetailFlatSubText = "关联词缀穿透百分点合计（从减伤比例中扣除）";
            DetailFlatTotalText = FormatSigned(mm.ArmorPenetrationPercent) + "%";
            DetailPercentLabel = "穿透后护甲减伤（物理/非物理）";
            DetailPercentSubText = "非物理 = 原始护甲减伤 × 60% − 护甲减伤穿透";
            DetailPercentTotalText = $"{FormatNumber(mm.PhysicalArmorReductionPercent)}% / {FormatNumber(mm.NonPhysicalArmorReductionPercent)}%";
            DetailResultLabel = "对怪承伤倍率（物理/非物理）";
            DetailResultText = $"×{mm.PhysicalTakenFactor.ToString("0.###", CultureInfo.InvariantCulture)} / ×{NonPhysArmorOnlyFactor(mm).ToString("0.###", CultureInfo.InvariantCulture)}";
            DetailResultSubText = "物理 / 非物理（不含抗性）护甲减伤后的承伤倍率";
            DetailFormulaHint = "公式：怪物原始护甲减伤 = min(80%, 护甲 ÷ (0.9×护甲 + 30000))；穿透后物理减伤 = 原始减伤 − 护甲减伤穿透（可扣到负值），非物理减伤 = 原始减伤 × 60% − 护甲减伤穿透。非物理承伤还需再乘（1 − 穿透后抗性% ÷ 100）。护甲减伤穿透与抗性穿透均来自词缀列表，区间取上限并乘天赋点数、排除召唤物/魔灵等归属。";
            DetailEmptyHint = "当前词缀列表中暂无护甲减伤穿透词缀（仍按配置项怪物护甲计算原始减伤）。";

            items.Add(AffixContributionDetailViewModel.ForSurvivalRow(
                "配置项", "怪物护甲", $"护甲 {FormatNumber(mm.MonsterArmor)}", "配置", "#D6A85A",
                "配置项怪物护甲产生的原始护甲减伤（上限 80%）", $"{FormatNumber(mm.RawArmorReductionPercent)}%", "基础减伤"));
            items.AddRange(mm.ArmorPenetrationContributions.Select(c => AffixContributionDetailViewModel.FromStatAffix(c)));
        }
        else
        {
            DetailTitle = "怪物抗性（穿透后） · 对怪承伤明细";
            DetailAccentBrush = ToBrush("#C478F2");
            DetailBaseLabel = "怪物配置抗性";
            DetailBaseValueText = $"{FormatNumber(mm.MonsterResistancePercent)}%";
            DetailBaseFormulaText = "配置项怪物抗性（火焰/冰霜/闪电/腐蚀四系共用基准）";
            DetailFlatLabel = "抗性穿透（火/冰/电/腐）";
            DetailFlatSubText = "四系穿透合计（顺序：火 / 冰 / 电 / 腐）";
            DetailFlatTotalText = FormatFourSignedPercent(mm.ResistancePenetrationPercents);
            DetailPercentLabel = "穿透后抗性（火/冰/电/腐）";
            DetailPercentSubText = "配置抗性 − 对应穿透（负抗性放大承伤）";
            DetailPercentTotalText = FormatFourPercent(mm.EffectiveResistancePercents);
            DetailResultLabel = "非物理承伤倍率（火/冰/电/腐）";
            DetailResultText = FormatFourFactors(mm, out string factorSub);
            DetailResultSubText = string.IsNullOrEmpty(factorSub) ? "含非物理护甲减伤与穿透后抗性" : factorSub;
            DetailFormulaHint = "公式：穿透后某系抗性 = 配置项怪物抗性 − 该系抗性穿透（区间取上限、乘天赋点数）；非物理承伤倍率 = max(0, (1 − 穿透后非物理护甲减伤% ÷ 100) × (1 − 穿透后抗性% ÷ 100))。元素和腐蚀抗性穿透作用于四系，元素穿透作用于火/冰/电，「伤害穿透 N% 元素抗性」作用于火/冰/电。下方列表合并展示各系关联的穿透词缀。";
            DetailEmptyHint = "当前词缀列表中暂无抗性穿透词缀（四系均按配置项怪物抗性计算）。";

            items.Add(AffixContributionDetailViewModel.ForSurvivalRow(
                "配置项", "怪物抗性", $"抗性 {FormatNumber(mm.MonsterResistancePercent)}%", "配置", "#C478F2",
                "配置项怪物抗性（四系基准值，扣除穿透前）", $"{FormatNumber(mm.MonsterResistancePercent)}%", "基础抗性"));
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (IReadOnlyList<StatAffixContribution> list in mm.ResistancePenetrationContributions)
            {
                foreach (StatAffixContribution c in list)
                {
                    string key = c.SourceTab + "|" + c.ItemTitle + "|" + c.Text + "|" + c.TotalValue.ToString("0.###", CultureInfo.InvariantCulture);
                    if (seen.Add(key))
                    {
                        items.Add(AffixContributionDetailViewModel.FromStatAffix(c));
                    }
                }
            }
        }

        SetDetailContributions(items);
    }

    private static double NonPhysArmorOnlyFactor(MonsterMitigationResult mm)
        => Math.Max(0, 1.0 - mm.NonPhysicalArmorReductionPercent / 100.0);

    private static string FormatFourPercent(IReadOnlyList<double> values)
    {
        bool allEqual = values.Skip(1).All(v => Math.Abs(v - values[1]) < 1e-9);
        return allEqual
            ? $"{FormatNumber(values[1])}%"
            : string.Join("/", values.Skip(1).Select(FormatNumber)) + "%";
    }

    private static string FormatFourSignedPercent(IReadOnlyList<double> values)
    {
        bool allEqual = values.Skip(1).All(v => Math.Abs(v - values[1]) < 1e-9);
        return allEqual
            ? FormatSigned(values[1]) + "%"
            : string.Join("/", values.Skip(1).Select(FormatSigned)) + "%";
    }

    private static string FormatFourFactors(MonsterMitigationResult mm, out string subText)
    {
        double[] four =
        {
            mm.DamageTakenFactors[BasicFlatElements.Fire],
            mm.DamageTakenFactors[BasicFlatElements.Cold],
            mm.DamageTakenFactors[BasicFlatElements.Lightning],
            mm.DamageTakenFactors[BasicFlatElements.Erosion],
        };
        bool allEqual = four.All(v => Math.Abs(v - four[0]) < 1e-9);
        if (allEqual)
        {
            subText = $"火/冰/电/腐均为 ×{four[0].ToString("0.###", CultureInfo.InvariantCulture)}（含非物理护甲与抗性）";
            return $"×{four[0].ToString("0.###", CultureInfo.InvariantCulture)}";
        }

        subText = "火 / 冰 / 电 / 腐 各自的非物理承伤倍率（含非物理护甲减伤与抗性）";
        return string.Join("/", four.Select(v => v.ToString("0.##", CultureInfo.InvariantCulture)));
    }

    private const string MergedDamageBonusToolTip =
        "伤害加成（已合并法术伤害 / 攻击伤害等非额外增伤）：通用「伤害」非额外% + 法术伤害非额外% + 攻击伤害非额外% + 匹配当前技能标签的普通伤害（如投射物 / 近战伤害；被法术纠缠辅助的纠缠技能还包含「纠缠伤害」）非额外%，百分点直接相加；不含「额外」伤害词缀与「伤害加深」（见「额外伤害加成」），元素专项普通增伤在基础点伤加成后点伤中结算";

    private StatAffixResult BuildMergedDamageBonusResult()
    {
        Skill? selectedSkill = SelectedSkill is { } sel ? SkillDatabase.Default.Find(sel.SkillId) : null;
        bool hasCurseSource = CurseDamageResolver.ResolveHasCurseSource(_lastAffixList, HasActiveCurseSkillInRows());
        // 纠缠技能判定（2027-01-01 技能模式改版）：仅「法术主动技能 + 技能模式 = 纠缠」时视为纠缠技能；
        // 时钟机制保留；旧「法术纠缠辅助即视为纠缠」逻辑已删除。
        bool isTangleSkill = false;
        if (selectedSkill is not null && SelectedSkill is { } selVm)
        {
            isTangleSkill = (SkillModeRules.IsSpellSkill(selectedSkill) && _selectedSkillMode.SpellMode == SpellSkillMode.Tangle)
                || HomingFrostBolt.HasClock(HeroTraitSnapshot.Capture(_state), selectedSkill.Id, selVm.RowIndex, selVm.IsPassive);
        }

        return AffixStatCalculator.BuildMergedNormalDamageBonusRow(
            _lastAffixList, _statResults, selectedSkill, _state.IsNearEnemyCombat, hasCurseSource, isTangleSkill);
    }

    private void ApplyStatAffixDetail(StatAffixResult res, string accentHex, string? groupLabelOverride = null)
    {
        DetailTitle = $"{res.Name} · 词缀影响明细";
        DetailAccentBrush = ToBrush(accentHex);
        DetailBaseLabel = res.BaseLabel;
        DetailBaseValueText = res.BaseValueText;
        DetailBaseFormulaText = res.BaseFormulaText;
        DetailFlatLabel = res.FlatLabel;
        DetailFlatSubText = res.FlatSubText;
        DetailFlatTotalText = res.FlatTotalText;
        DetailPercentLabel = res.PercentLabel;
        DetailPercentSubText = res.PercentSubText;
        DetailPercentTotalText = res.PercentTotalText;
        DetailResultLabel = res.ResultLabel;
        DetailResultText = res.ValueText;
        DetailResultSubText = res.ResultSubText;
        if (res.Row == CalcAffixStatRow.MoveSpeed)
        {
            // 移动速度明细的结果卡与行值一致：移动速度最终百分比（X.X米/秒）
            DetailResultText = FormatMoveSpeedDisplay(res);
            DetailResultSubText = res.ResultSubText + "（百分比 = 最终速度 ÷ 基础 6.5 米/秒 × 100% − 100%，0% 即基础速度）";
        }
        else if (CalculatorPercentDisplay.TryGetNetPercent(res, out double netPercent))
        {
            // 技能范围：结果卡与行值一致，去掉最基础的 100%，显示净百分比（暴击伤害不适用，保留基础 150%）
            DetailResultText = CalculatorPercentDisplay.FormatValueText(res);
            DetailResultSubText = res.ResultSubText + $"（结果 = 最终值 {res.ValueText} − 基础 100% = {FormatNumber(netPercent)}%，与移动速度同为去掉最基础 100% 的净百分比口径）";
        }

        DetailFormulaHint = res.FormulaHint;
        DetailEmptyHint = res.EmptyHint;
        SetDetailContributions(res.Contributions.Select(c => AffixContributionDetailViewModel.FromStatAffix(c)), groupLabelOverride);
    }

    /// <summary>移动速度行 / 明细结果卡的显示格式：移动速度最终百分比（X.X米/秒），如 <c>0%（6.5米/秒）</c>、<c>20%（7.8米/秒）</c>；百分比 = 最终速度 ÷ 基础 6.5 米/秒 × 100% − 100%（最终百分比减去基础 100%）。</summary>
    private static string FormatMoveSpeedDisplay(StatAffixResult moveSpeedRow)
    {
        double speed = Math.Max(0, moveSpeedRow.ResultValue);
        double percent = GameConstants.BaseMovementSpeed > 0 ? speed / GameConstants.BaseMovementSpeed * 100.0 - 100.0 : 0;
        return $"{FormatNumber(percent)}%（{speed.ToString("0.0", CultureInfo.InvariantCulture)}米/秒）";
    }

    private static string FormatNumber(double value)
        => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static string FormatEffectiveLifePool(double value)
        => double.IsInfinity(value) || double.IsNaN(value)
            ? "∞"
            : FormatNumber(Math.Round(value, MidpointRounding.AwayFromZero));

    private static string FormatExtraGain(double extraGainPercent)
        => $"{FormatSigned(Math.Round(extraGainPercent, 4, MidpointRounding.AwayFromZero))}%";

    private static string ExtraSummarySubText(int extraCount, double extraFactor)
        => extraCount == 0
            ? "无额外词缀时乘区为 ×1"
            : $"各额外词缀独立相乘的净增益（共 {extraCount} 条，乘区 ×{extraFactor.ToString("0.###", CultureInfo.InvariantCulture)}）";

    private static string FormatSigned(double value)
        => (value > 0 ? "+" : string.Empty) + FormatNumber(value);

    private static Brush ToBrush(string hex) => SharedBrushCache.Get(hex);
}

/// <summary>
/// 计算页第一级：来源页签（角色 / 装备 …），包含该页签下的全部实际物品。
/// </summary>
public sealed class AffixTabViewModel : ObservableObject
{
    private bool _isExpanded;

    public AffixTabViewModel(
        BuildAffixTab tab,
        IReadOnlyDictionary<string, bool> previousTabExpanded,
        IReadOnlyDictionary<(string Tab, string Item), bool> previousItemExpanded)
    {
        TabLabel = tab.TabLabel;
        _isExpanded = previousTabExpanded.TryGetValue(tab.TabLabel, out bool expanded) && expanded;
        Items = tab.Groups
            .Select(group => new AffixGroupViewModel(
                group,
                previousItemExpanded.TryGetValue((tab.TabLabel, group.ItemTitle), out bool itemIsExpanded) && itemIsExpanded))
            .ToList();
        SummaryText = $"物品 {tab.ItemCount} · 已选词缀 {tab.AffixCount} · 空位 {tab.EmptySlotCount}";
    }

    /// <summary>来源页签名称（角色 / 装备 …）。</summary>
    public string TabLabel { get; }

    /// <summary>一级节点是否展开（默认展开；折叠状态在刷新后保留）。</summary>
    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetProperty(ref _isExpanded, value);
    }

    /// <summary>第二级：该页签下的实际物品。</summary>
    public IReadOnlyList<AffixGroupViewModel> Items { get; }

    /// <summary>右侧统计文案：物品数 · 已选词缀数 · 空位数。</summary>
    public string SummaryText { get; }
}

/// <summary>计算页第二级：一个实际物品（物品标题、稀有度色条与全部词条位行）。</summary>
public sealed class AffixGroupViewModel : ObservableObject
{
    private bool _isExpanded;

    public AffixGroupViewModel(BuildAffixGroup group, bool isExpanded = false)
    {
        SourceBadge = group.SourceBadge;
        ItemTitle = group.ItemTitle;
        ItemSubtitle = group.ItemSubtitle;
        AccentBrush = ToBrush(group.AccentHex);
        Lines = group.Lines;
        AffixCountText = $"{group.AffixCount} / {group.Lines.Count} 词缀";
        _isExpanded = isExpanded;
    }

    /// <summary>二级节点是否展开（默认展开；折叠状态在刷新后保留）。</summary>
    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetProperty(ref _isExpanded, value);
    }

    public string SourceBadge { get; }

    public string ItemTitle { get; }

    public string ItemSubtitle { get; }

    /// <summary>稀有度颜色（与角色页追忆稀有度一致）。</summary>
    public Brush AccentBrush { get; }

    /// <summary>第三级：该物品的全部词条位（含未选择的空位）。</summary>
    public IReadOnlyList<BuildAffixLine> Lines { get; }

    public string AffixCountText { get; }

    private static Brush ToBrush(string hex) => SharedBrushCache.Get(hex);
}

/// <summary>「计算」页「选择技能」下拉框的一项：技能栏中已配置的一个主动技能。</summary>
/// <summary>「计算模式」下拉选项项（复用 CalcSkillComboBoxStyle 的 DisplayName 模板绑定）。</summary>
public sealed record CalcModeOption(string DisplayName, DamageCalcMode Mode)
{
    public static CalcModeOption Hit { get; } = new(SkillCalcModeRules.DisplayName(DamageCalcMode.Hit), DamageCalcMode.Hit);

    public static CalcModeOption Dot { get; } = new(SkillCalcModeRules.DisplayName(DamageCalcMode.Dot), DamageCalcMode.Dot);

    public static CalcModeOption Summon { get; } = new(SkillCalcModeRules.DisplayName(DamageCalcMode.Summon), DamageCalcMode.Summon);

    public static CalcModeOption Buff { get; } = new(SkillCalcModeRules.DisplayName(DamageCalcMode.Buff), DamageCalcMode.Buff);

    /// <summary>未选择技能时的默认可选集合：直击 / 持续。</summary>
    public static IReadOnlyList<CalcModeOption> DefaultOptions { get; } = new[] { Hit, Dot };

    public static CalcModeOption FromMode(DamageCalcMode mode) => mode switch
    {
        DamageCalcMode.Dot => Dot,
        DamageCalcMode.Summon => Summon,
        DamageCalcMode.Buff => Buff,
        _ => Hit,
    };

    public override string ToString() => DisplayName;
}

/// <summary>
/// 「技能模式」下拉选项（2027-01-01）：按所选技能标签适用多个模式维度——
/// 投射物（1 个投射物 / 所有投射物）、魔灵（普通 / 强化 / 终极）、连携（平均 / 终结）、破击（普通 / 破击）、
/// 法术（普通 / 纠缠 / 迸发）；多标签技能合并为一个下拉，选项为各维度组合（显示名用「 · 」连接）。
/// </summary>
public sealed record SkillModeOption(
    string DisplayName,
    SkillHitMode Mode = SkillHitMode.OneProjectile,
    MagusSkillMode MagusMode = MagusSkillMode.Normal,
    ComboSkillMode ComboMode = ComboSkillMode.Average,
    BreakSkillMode BreakMode = BreakSkillMode.Normal,
    SpellSkillMode SpellMode = SpellSkillMode.Normal)
{
    public static SkillModeOption OneProjectileOption { get; } = new("1 个投射物", SkillHitMode.OneProjectile);

    public static SkillModeOption AllProjectilesOption { get; } = new("所有投射物", SkillHitMode.AllProjectiles);

    public static SkillModeOption MagusNormalOption { get; } = new("普通", SkillHitMode.OneProjectile, MagusSkillMode.Normal);

    public static SkillModeOption MagusEnhancedOption { get; } = new("强化", SkillHitMode.OneProjectile, MagusSkillMode.Enhanced);

    public static SkillModeOption MagusUltimateOption { get; } = new("终极", SkillHitMode.OneProjectile, MagusSkillMode.Ultimate);

    public static SkillModeOption ComboAverageOption { get; } = new("平均", ComboMode: ComboSkillMode.Average);

    public static SkillModeOption ComboFinisherOption { get; } = new("终结", ComboMode: ComboSkillMode.Finisher);

    public static SkillModeOption BreakNormalOption { get; } = new("普通", BreakMode: BreakSkillMode.Normal);

    public static SkillModeOption BreakBreakOption { get; } = new("破击", BreakMode: BreakSkillMode.Break);

    public static SkillModeOption SpellNormalOption { get; } = new("普通", SpellMode: SpellSkillMode.Normal);

    public static SkillModeOption SpellTangleOption { get; } = new("纠缠", SpellMode: SpellSkillMode.Tangle);

    public static SkillModeOption SpellBurstOption { get; } = new("迸发", SpellMode: SpellSkillMode.Burst);

    public static IReadOnlyList<SkillModeOption> ProjectileOptions { get; } = new[]
    {
        OneProjectileOption,
        AllProjectilesOption,
    };

    public static IReadOnlyList<SkillModeOption> MagusOptions { get; } = new[]
    {
        MagusNormalOption,
        MagusEnhancedOption,
        MagusUltimateOption,
    };

    public static IReadOnlyList<SkillModeOption> ComboOptions { get; } = new[]
    {
        ComboAverageOption,
        ComboFinisherOption,
    };

    public static IReadOnlyList<SkillModeOption> BreakOptions { get; } = new[]
    {
        BreakNormalOption,
        BreakBreakOption,
    };

    public static IReadOnlyList<SkillModeOption> SpellOptions { get; } = new[]
    {
        SpellNormalOption,
        SpellTangleOption,
        SpellBurstOption,
    };

    /// <summary>
    /// 法术模式选项（2027-01-02 门槛）：always 含「普通」；「纠缠」「迸发」仅在允许时出现
    /// （纠缠 = 已装备法术纠缠辅助或英雄特性为最终之人；迸发 = 法术迸发层数上限不为 0）。
    /// </summary>
    public static IReadOnlyList<SkillModeOption> BuildSpellOptions(bool allowTangle, bool allowBurst)
    {
        if (allowTangle && allowBurst)
        {
            return SpellOptions;
        }

        var options = new List<SkillModeOption>(3) { SpellNormalOption };
        if (allowTangle)
        {
            options.Add(SpellTangleOption);
        }

        if (allowBurst)
        {
            options.Add(SpellBurstOption);
        }

        return options;
    }

    /// <summary>
    /// 按技能适用维度生成技能模式选项：单维度直接返回该维度选项（保持原显示名）；多维度返回笛卡尔积组合，
    /// 显示名用「 · 」连接（如「所有投射物 · 纠缠」「平均 · 迸发」）。无适用维度返回空列表（下拉隐藏）。
    /// </summary>
    public static IReadOnlyList<SkillModeOption> Build(
        bool projectile, bool magus, bool combo, bool breakSkill, bool spell,
        bool allowTangle = true, bool allowBurst = true)
    {
        var dims = new List<(int Kind, IReadOnlyList<SkillModeOption> Options)>();
        if (projectile) dims.Add((0, ProjectileOptions));
        if (magus) dims.Add((1, MagusOptions));
        if (combo) dims.Add((2, ComboOptions));
        if (breakSkill) dims.Add((3, BreakOptions));
        if (spell) dims.Add((4, BuildSpellOptions(allowTangle, allowBurst)));
        if (dims.Count == 0)
        {
            return Array.Empty<SkillModeOption>();
        }

        if (dims.Count == 1)
        {
            return dims[0].Options;
        }

        var result = new List<SkillModeOption>();
        void Walk(int index, string label, SkillModeOption current)
        {
            if (index == dims.Count)
            {
                result.Add(current with { DisplayName = label });
                return;
            }

            foreach (SkillModeOption option in dims[index].Options)
            {
                SkillModeOption merged = dims[index].Kind switch
                {
                    0 => current with { Mode = option.Mode },
                    1 => current with { MagusMode = option.MagusMode },
                    2 => current with { ComboMode = option.ComboMode },
                    3 => current with { BreakMode = option.BreakMode },
                    _ => current with { SpellMode = option.SpellMode },
                };
                Walk(index + 1, label.Length == 0 ? option.DisplayName : $"{label} · {option.DisplayName}", merged);
            }
        }

        Walk(0, string.Empty, new SkillModeOption(string.Empty));
        return result;
    }

    public override string ToString() => DisplayName;
}

public sealed class CalculatorSkillOptionViewModel
{
    public CalculatorSkillOptionViewModel(
        string skillId, int rowIndex, string name, int level, bool isAttack, string kindText,
        int baseLevel = 0, int bonusLevel = 0, SpecialSkillDefinition? specialSkill = null, bool isPassive = false,
        Skill? derivedSkill = null)
    {
        SkillId = skillId;
        RowIndex = rowIndex;
        Name = name;
        Level = level;
        BaseLevel = baseLevel > 0 ? baseLevel : level;
        BonusLevel = bonusLevel;
        IsAttack = isAttack;
        IsPassive = isPassive;
        KindText = kindText;
        SpecialSkill = specialSkill;
        DerivedSkill = derivedSkill;
        string position = specialSkill is not null ? "怒火" : isPassive ? $"被动{rowIndex + 1}号位" : $"{rowIndex + 1}号位";
        if (derivedSkill is not null)
        {
            position += " · 熔火打击";
        }

        DisplayName = bonusLevel != 0
            ? $"{name}（{kindText} · 实际 Lv.{level} = 面板 Lv.{BaseLevel} {(bonusLevel > 0 ? "+" : "-")} {Math.Abs(bonusLevel)} · {position}）"
            : $"{name}（{kindText} · Lv.{level} · {position}）";
    }

    public string SkillId { get; }

    /// <summary>主动 / 被动技能行号；特殊技能（爆裂）为 -1（不占技能栏位）。</summary>
    public int RowIndex { get; }

    /// <summary>是否来自被动技能栏（如召唤火焰之灵等魔灵技能）。</summary>
    public bool IsPassive { get; }

    public string Name { get; }

    /// <summary>技能实际等级（面板等级 + 词缀「+N XX技能等级」加成）。</summary>
    public int Level { get; }

    /// <summary>技能面板等级（技能页所选等级；爆裂为 20）。</summary>
    public int BaseLevel { get; }

    /// <summary>词缀提供的技能等级加成合计（可正可负）。</summary>
    public int BonusLevel { get; }

    public bool IsAttack { get; }

    public string KindText { get; }

    /// <summary>英雄特性特殊技能定义（爆裂）；普通技能为 null。</summary>
    public SpecialSkillDefinition? SpecialSkill { get; }

    public bool IsSpecialSkill => SpecialSkill is not null;

    /// <summary>
    /// 火石派生技能视图（「熔火贯注：火石（华贵）」改写的熔火打击，见 <see cref="FlameFocusFlintSkill"/>）；
    /// 非派生选项为 null。
    /// </summary>
    public Skill? DerivedSkill { get; }

    /// <summary>是否为「熔火贯注：火石（华贵）」派生选项（熔火打击）。</summary>
    public bool IsFlintDerived => DerivedSkill is not null;

    public string DisplayName { get; }

    public override string ToString() => DisplayName;
}

/// <summary>「计算」树的一级分类节点（22 个分类，见 docs/计算页设计.md），默认展开。</summary>
public sealed class CalculatorStatGroupViewModel : ObservableObject
{
    // 计算页菜单默认收起，仅「核心」菜单默认展开（由 CalculatorViewModel 构造时显式设置）
    private bool _isExpanded;

    public CalculatorStatGroupViewModel(string name, string accentHex, IReadOnlyList<CalculatorStatValueViewModel> items)
    {
        Name = name;
        AccentHexValue = accentHex;
        AccentBrush = ToBrush(accentHex);
        Items = items;
    }

    public string Name { get; }

    /// <summary>菜单标识（按 <see cref="CalculatorMenuRules"/> 判定显隐；增益模式“增益”菜单为 <see cref="CalculatorMenu.Buff"/>）。</summary>
    public CalculatorMenu Menu { get; private set; }

    /// <summary>登记菜单标识（构造完成后由计算页统一设置）。</summary>
    public void SetMenu(CalculatorMenu menu) => Menu = menu;

    public string AccentHexValue { get; }

    public Brush AccentBrush { get; }

    public IReadOnlyList<CalculatorStatValueViewModel> Items { get; private set; }

    public string SummaryText => $"{Items.Count} 项";

    /// <summary>分组是否没有任何指标（如「召唤物」当前暂为空），展开时显示占位提示。</summary>
    public bool HasNoItems => Items.Count == 0;

    /// <summary>分组为空时展开区域显示的占位提示文案。</summary>
    public string EmptyHint => "暂无指标（占位，尚未接入计算）";

    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetProperty(ref _isExpanded, value);
    }

    /// <summary>原地更新分组子项列表（保留分组容器与其展开/折叠状态）。</summary>
    public void UpdateItems(IReadOnlyList<CalculatorStatValueViewModel> items)
    {
        Items = items;
        OnPropertyChanged(nameof(Items));
        OnPropertyChanged(nameof(SummaryText));
        OnPropertyChanged(nameof(HasNoItems));
    }

    private static Brush ToBrush(string hex) => SharedBrushCache.Get(hex);
}

/// <summary>「秒伤」明细弹窗中的逐元素一行：元素 / 基础点伤 / 元素增伤 / 额外乘区 / 承伤系数 / 秒伤（ToolTip 给出完整连乘式）。</summary>
public sealed class DpsElementRowViewModel
{
    public DpsElementRowViewModel(
        string elementTitle,
        string accentHex,
        string baseFlatText,
        string elementBonusText,
        string extraFactorText,
        string takenFactorText,
        string dpsText,
        string toolTip)
    {
        ElementTitle = elementTitle;
        AccentBrush = ToBrush(accentHex);
        BaseFlatText = baseFlatText;
        ElementBonusText = elementBonusText;
        ExtraFactorText = extraFactorText;
        TakenFactorText = takenFactorText;
        DpsText = dpsText;
        ToolTip = toolTip;
    }

    /// <summary>元素名（物理 / 火焰 / 冰霜 / 闪电 / 腐蚀）。</summary>
    public string ElementTitle { get; }

    public Brush AccentBrush { get; }

    /// <summary>基础点伤（该元素，已含技能倍率与转化）。</summary>
    public string BaseFlatText { get; }

    /// <summary>元素专项普通增伤%（如 +30%）。</summary>
    public string ElementBonusText { get; }

    /// <summary>额外乘区（×1.23）。</summary>
    public string ExtraFactorText { get; }

    /// <summary>承伤系数（×0.65）。</summary>
    public string TakenFactorText { get; }

    /// <summary>该元素秒伤（四舍五入整数）。</summary>
    public string DpsText { get; }

    public string ToolTip { get; }

    private static Brush ToBrush(string hex) => SharedBrushCache.Get(hex);
}

public sealed class CalculatorStatValueViewModel : ObservableObject
{
    private string _valueText;
    private string _toolTipText;

    public CalculatorStatValueViewModel(
        string name,
        string accentHex,
        string valueText = "--",
        bool isClickable = false,
        string? toolTipText = null,
        Action? onClick = null)
    {
        Name = name;
        _valueText = valueText;
        IsClickable = isClickable;
        _toolTipText = toolTipText ?? $"{name}：当前仅展示界面占位，尚未接入实际计算逻辑";
        ClickCommand = onClick is null ? null : new RelayCommand(onClick);
        AccentHexValue = accentHex;
        AccentBrush = ToBrush(accentHex);
    }

    public string AccentHexValue { get; }

    public string Name { get; private set; }

    /// <summary>动态修改行名（怒影生效时把通用「秒伤」标为「基础秒伤」，避免与玩家 / 灵体 / 合计行混淆）。</summary>
    public void SetName(string name)
    {
        if (string.Equals(Name, name, StringComparison.Ordinal))
        {
            return;
        }

        Name = name;
        OnPropertyChanged(nameof(Name));
    }

    public string ValueText
    {
        get => _valueText;
        set => SetProperty(ref _valueText, value);
    }

    public Brush AccentBrush { get; }

    public bool IsClickable { get; }

    public ICommand? ClickCommand { get; }

    public string ToolTipText
    {
        get => _toolTipText;
        set => SetProperty(ref _toolTipText, value);
    }

    private static Brush ToBrush(string hex) => SharedBrushCache.Get(hex);
}

/// <summary>生命 / 魔力来源明细弹窗中的一条来源词缀行。</summary>
public sealed class SurvivalEhpTileViewModel
{
    public SurvivalEhpTileViewModel(string title, string valueText, string accentHex, string toolTip)
    {
        Title = title;
        ValueText = valueText;
        AccentBrush = ToBrush(accentHex);
        ToolTip = toolTip;
    }

    public string Title { get; }

    public string ValueText { get; }

    public Brush AccentBrush { get; }

    public string ToolTip { get; }

    private static Brush ToBrush(string hex) => SharedBrushCache.Get(hex);
}

public sealed class AffixContributionDetailViewModel
{
    private AffixContributionDetailViewModel(
        string sourceTab,
        string itemTitle,
        string slotLabel,
        string tierBadge,
        string affixName,
        string text,
        string kindLabel,
        bool isPercent,
        double value,
        double totalValue,
        int multiplier,
        string? kindBrushHex = null,
        bool hasNumericTotal = true,
        bool isMultiplicative = false)
    {
        SourceText = $"{sourceTab} · {itemTitle}";
        SlotText = string.IsNullOrEmpty(tierBadge) ? slotLabel : $"{slotLabel} · {tierBadge}";
        AffixName = affixName;
        Text = text.Replace("\n", "　");
        KindLabel = kindLabel;
        KindBrush = ToBrush(kindBrushHex ?? (isPercent ? "#E8C478" : "#58C6FF"));
        string unit = isPercent ? "%" : string.Empty;
        string signValue = FormatSigned(value) + unit;
        ContributionText = multiplier > 1
            ? $"{signValue} × {multiplier} 点 = {FormatSigned(totalValue)}{unit}"
            : signValue;
        NumericTotalValue = totalValue;
        ValueUnit = isPercent ? "%" : string.Empty;
        HasNumericTotal = hasNumericTotal;
        IsMultiplicativeValue = isMultiplicative;
    }

    public double NumericTotalValue { get; }

    public string ValueUnit { get; }

    public bool HasNumericTotal { get; }

    public bool IsMultiplicativeValue { get; }

    public static AffixContributionDetailViewModel FromLife(LifeAffixContribution c)
        => new(c.SourceTab, c.ItemTitle, c.SlotLabel, c.TierBadge, c.AffixName, c.Text,
            c.KindLabel, c.IsPercent, c.Value, c.TotalValue, c.Multiplier,
            c.Kind == LifeAffixKind.Extra ? "#C478F2" : null);

    public static AffixContributionDetailViewModel FromMana(ManaAffixContribution c)
        => new(c.SourceTab, c.ItemTitle, c.SlotLabel, c.TierBadge, c.AffixName, c.Text,
            c.KindLabel, c.IsPercent, c.Value, c.TotalValue, c.Multiplier,
            c.Kind == ManaAffixKind.Extra ? "#C478F2" : null);

    public static AffixContributionDetailViewModel FromShield(ShieldAffixContribution c)
        => new(c.SourceTab, c.ItemTitle, c.SlotLabel, c.TierBadge, c.AffixName, c.Text,
            c.KindLabel, c.IsPercent, c.Value, c.TotalValue, c.Multiplier,
            c.Kind == ShieldAffixKind.Extra ? "#C478F2" : null);

    public static AffixContributionDetailViewModel FromStatAffix(StatAffixContribution c, string? brushHexOverride = null)
        => new(c.SourceTab, c.ItemTitle, c.SlotLabel, c.TierBadge, c.AffixName, c.Text,
            c.KindLabel, c.IsPercent, c.Value, c.TotalValue, c.Multiplier,
            brushHexOverride ?? c.KindBrushHex, hasNumericTotal: true,
            isMultiplicative: c.Kind == StatAffixContributionKind.Extra
                || string.Equals(c.CustomLabel, "额外乘区", StringComparison.Ordinal));

    public static AffixContributionDetailViewModel ForSurvivalRow(
        string sourceTab, string itemTitle, string slotText, string tagText,
        string kindBrushHex, string description, string rightText, string kindLabel = "减伤率")
    {
        var vm = new AffixContributionDetailViewModel(sourceTab, itemTitle, slotText, tagText,
            itemTitle, description, kindLabel, isPercent: true, value: 0, totalValue: 0, multiplier: 1, kindBrushHex,
            hasNumericTotal: false);
        vm.OverrideTexts(rightText);
        return vm;
    }

    public static AffixContributionDetailViewModel FromResistance(ResistanceContribution c)
        => new(c.SourceTab, c.ItemTitle, c.SlotLabel, c.TierBadge, c.AffixName, c.Text,
            c.KindLabel, isPercent: true, c.Value, c.TotalValue, c.Multiplier,
            c.IsCap ? "#C478F2" : "#58C6FF");

    public string SourceText { get; }

    public string SlotText { get; }

    public string AffixName { get; }

    public string Text { get; }

    public string KindLabel { get; }

    public Brush KindBrush { get; }

    public string ContributionText { get; private set; }

    private void OverrideTexts(string contributionText) => ContributionText = contributionText;

    private static string FormatSigned(double value)
        => (value > 0 ? "+" : string.Empty) + value.ToString("0.##", CultureInfo.InvariantCulture);

    private static Brush ToBrush(string hex) => SharedBrushCache.Get(hex);
}

/// <summary>计算明细中的同类词缀合并分组：默认收起，显示合并最终数值；点击后展开查看该类别下每一条来源词缀。</summary>
public sealed class DetailContributionGroupViewModel : ObservableObject
{
    private bool _isExpanded;

    public DetailContributionGroupViewModel(
        string kindLabel,
        Brush kindBrush,
        IReadOnlyList<AffixContributionDetailViewModel> items,
        bool initialExpanded = false,
        IReadOnlyDictionary<string, (string ValueText, string Hint)>? summaryOverrides = null)
    {
        GroupKey = kindLabel;
        KindLabel = kindLabel;
        KindBrush = kindBrush;
        Items = items;
        _isExpanded = initialExpanded;
        ToggleCommand = new RelayCommand(() => IsExpanded = !IsExpanded);

        CountText = $"共 {items.Count} 条来源";
        if (summaryOverrides is not null && summaryOverrides.TryGetValue(kindLabel, out var summaryOverride))
        {
            SummaryValueText = summaryOverride.ValueText;
            SummaryHint = summaryOverride.Hint;
        }
        else if (items.Count > 0 && items.All(i => i.HasNumericTotal))
        {
            if (items.All(i => i.IsMultiplicativeValue) && items.All(i => i.NumericTotalValue > -100))
            {
                double factor = items.Aggregate(1.0, (acc, i) => acc * (1.0 + i.NumericTotalValue / 100.0));
                string factorText = "×" + factor.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
                if (items.All(i => i.ValueUnit == "%"))
                {
                    // 额外加成按叠乘合并：显示等效百分比（如 -16% 与 -50% → 0.84 × 0.5 = ×0.42 → -58%），不再加算成 -66%。
                    double equivalentPercent = (factor - 1.0) * 100.0;
                    SummaryValueText = (equivalentPercent > 0 ? "+" : string.Empty)
                        + equivalentPercent.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "%";
                    string factors = string.Join(" × ", items.Select(i =>
                        (1.0 + i.NumericTotalValue / 100.0).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)));
                    SummaryHint = $"额外加成叠乘合并：{factors} = {factorText}，等效 {SummaryValueText}（点击展开查看每条来源）";
                }
                else
                {
                    SummaryValueText = factorText;
                    SummaryHint = "合并额外乘区参考积（各元素按实际适用乘区结算；点击展开查看来源）";
                }
            }
            else
            {
                double sum = items.Sum(i => i.NumericTotalValue);
                string unit = items.All(i => i.ValueUnit == "%") ? "%" : string.Empty;
                string formatted = (sum > 0 ? "+" : string.Empty) + sum.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + unit;
                SummaryValueText = formatted;
                SummaryHint = kindLabel == "元素增伤"
                    ? "各元素增伤百分点合计（实际按对应元素分别加成；点击展开查看来源）"
                    : kindLabel == AffixStatCalculator.TangleDeepenCustomLabel
                        ? "纠缠伤害加深独立乘区：各来源百分点相加后作为一个乘区 ×(1 + 合计% ÷ 100)，仅对纠缠技能生效（点击展开查看每条来源）"
                        : "同类词缀合计最终数值（点击展开查看每条来源）";
            }
        }
        else if (items.Count == 1)
        {
            SummaryValueText = items[0].ContributionText;
            SummaryHint = "点击展开查看该项说明与数值";
        }
        else
        {
            SummaryValueText = $"{items.Count} 项";
            SummaryHint = "点击展开查看各项来源与数值";
        }
    }

    public string GroupKey { get; }

    public string KindLabel { get; }

    public Brush KindBrush { get; }

    public IReadOnlyList<AffixContributionDetailViewModel> Items { get; }

    public string CountText { get; }

    public string SummaryValueText { get; }

    public string SummaryHint { get; }

    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            if (SetProperty(ref _isExpanded, value))
            {
                OnPropertyChanged(nameof(ExpandArrowText));
                OnPropertyChanged(nameof(ActionHintText));
            }
        }
    }

    public string ExpandArrowText => IsExpanded ? "▾" : "▸";

    public string ActionHintText => IsExpanded ? "点击收起明细" : "点击展开明细";

    public RelayCommand ToggleCommand { get; }
}

internal static class SharedBrushCache
{
    private static readonly ConcurrentDictionary<string, Brush> Brushes = new(StringComparer.OrdinalIgnoreCase);

    public static Brush Get(string hex)
        => Brushes.GetOrAdd(hex, static h =>
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(h)!);
            brush.Freeze();
            return brush;
        });
}
