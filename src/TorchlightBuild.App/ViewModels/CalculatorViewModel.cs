using System.Collections.Concurrent;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Input;
using System.Windows.Media;
using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 「计算」页：左半边为「计算」层级树（计算 → 核心 / 生存 / 输出 → 各计算项），
/// 右半边为汇总各来源页签物品词缀的三级可折叠列表（来源页签 → 实际物品 → 物品上的词条）。
/// 全部计算行均已关联词缀列表中的相关词缀并计算数值，点击任意行可查看影响该行的词缀来源明细。
/// </summary>
public sealed class CalculatorViewModel : ObservableObject, IDisposable
{
    private const string LifeAccentHex = "#E5484D";
    private const string ShieldAccentHex = "#4CC2FF";
    private const string ManaAccentHex = "#7C8CFF";

    private readonly BuildState _state;
    private readonly CalculatorStatValueViewModel _lifeStat;
    private readonly CalculatorStatValueViewModel _shieldStat;
    private readonly CalculatorStatValueViewModel _manaStat;
    private readonly CalculatorStatValueViewModel[] _resistanceStats;
    private LifeCalculationResult? _lastLife;
    private ShieldCalculationResult? _lastShield;
    private ManaCalculationResult? _lastMana;
    private ResistanceCalculationResult? _lastResistances;
    private SurvivalValueResult? _lastSurvivalValue;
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
    private BuildAffixList _affixList = BuildAffixList.Empty;
    private IReadOnlyList<AffixTabViewModel> _tabs = Array.Empty<AffixTabViewModel>();
    private string _summaryText = string.Empty;
    private bool _isCalcRootExpanded = true;
    private readonly CalculatorStatValueViewModel _attackDamageStat;
    private readonly CalculatorStatValueViewModel _spellDamageStat;
    private readonly CalculatorStatValueViewModel _witherDamageStat;
    private readonly CalculatorStatValueViewModel _igniteDamageStat;
    private readonly CalculatorStatValueViewModel _traumaDamageStat;
    private readonly CalculatorStatValueViewModel[] _baseFlatDamageStats;
    private static readonly DetailStatKind[] BaseFlatDamageKinds =
    {
        DetailStatKind.BasePhysicalDamage, DetailStatKind.BaseFireDamage, DetailStatKind.BaseColdDamage,
        DetailStatKind.BaseLightningDamage, DetailStatKind.BaseErosionDamage,
    };
    private BasicFlatDamageResult? _lastBasicFlatDamage;
    private MonsterMitigationResult? _lastMonsterMitigation;
    private readonly CalculatorStatValueViewModel _monsterArmorReductionStat;
    private readonly CalculatorStatValueViewModel _monsterResistanceStat;
    private BuildAffixList _lastAffixList = BuildAffixList.Empty;
    private readonly IReadOnlyList<CalculatorStatValueViewModel> _otherOutputStats;
    private readonly IReadOnlyList<CalculatorStatValueViewModel> _attackOutputStats;
    private readonly IReadOnlyList<CalculatorStatValueViewModel> _burstOutputStats;
    private readonly Dictionary<DetailStatKind, CalculatorStatValueViewModel> _linkedStatVms = new();
    private IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> _statResults = new Dictionary<CalcAffixStatRow, StatAffixResult>();

    private static readonly IReadOnlyDictionary<DetailStatKind, CalcAffixStatRow> LinkedCalcRowMap = new Dictionary<DetailStatKind, CalcAffixStatRow>
    {
        [DetailStatKind.CoreOutput] = CalcAffixStatRow.CoreOutput,
        [DetailStatKind.MoveSpeed] = CalcAffixStatRow.MoveSpeed,
        [DetailStatKind.SkillRange] = CalcAffixStatRow.SkillRange,
        [DetailStatKind.Armor] = CalcAffixStatRow.Armor,
        [DetailStatKind.Evasion] = CalcAffixStatRow.Evasion,
        [DetailStatKind.DamageReduction] = CalcAffixStatRow.DamageReduction,
        [DetailStatKind.HitDamageReduction] = CalcAffixStatRow.HitDamageReduction,
        [DetailStatKind.DotDamageReduction] = CalcAffixStatRow.DotDamageReduction,
        [DetailStatKind.SpellDamage] = CalcAffixStatRow.SpellDamage,
        [DetailStatKind.AttackDamage] = CalcAffixStatRow.AttackDamage,
        [DetailStatKind.WitherDamage] = CalcAffixStatRow.WitherDamage,
        [DetailStatKind.IgniteDamage] = CalcAffixStatRow.IgniteDamage,
        [DetailStatKind.TraumaDamage] = CalcAffixStatRow.TraumaDamage,
        [DetailStatKind.Strength] = CalcAffixStatRow.Strength,
        [DetailStatKind.Intelligence] = CalcAffixStatRow.Intelligence,
        [DetailStatKind.Dexterity] = CalcAffixStatRow.Dexterity,
        [DetailStatKind.DamageBonus] = CalcAffixStatRow.DamageBonus,
        [DetailStatKind.ExtraDamageBonus] = CalcAffixStatRow.ExtraDamageBonus,
        [DetailStatKind.DoubleDamageChance] = CalcAffixStatRow.DoubleDamageChance,
        [DetailStatKind.AttacksPerSecond] = CalcAffixStatRow.AttacksPerSecond,
        [DetailStatKind.AttackSpeedBonus] = CalcAffixStatRow.AttackSpeedBonus,
        [DetailStatKind.ExtraAttackSpeedBonus] = CalcAffixStatRow.ExtraAttackSpeedBonus,
        [DetailStatKind.CastsPerSecond] = CalcAffixStatRow.CastsPerSecond,
        [DetailStatKind.CastSpeedBonus] = CalcAffixStatRow.CastSpeedBonus,
        [DetailStatKind.ExtraCastSpeedBonus] = CalcAffixStatRow.ExtraCastSpeedBonus,
        [DetailStatKind.AttackCritChance] = CalcAffixStatRow.AttackCritChance,
        [DetailStatKind.AttackCritDamage] = CalcAffixStatRow.AttackCritDamage,
        [DetailStatKind.SpellCritChance] = CalcAffixStatRow.SpellCritChance,
        [DetailStatKind.SpellCritDamage] = CalcAffixStatRow.SpellCritDamage,
        [DetailStatKind.BurstSkillLevel] = CalcAffixStatRow.BurstSkillLevel,
        [DetailStatKind.BurstDamage] = CalcAffixStatRow.BurstDamage,
        [DetailStatKind.BurstCooldown] = CalcAffixStatRow.BurstCooldown,
        [DetailStatKind.BurstTriggerRate] = CalcAffixStatRow.BurstTriggerRate,
        [DetailStatKind.BurstDps] = CalcAffixStatRow.BurstDps,
        [DetailStatKind.BurstArea] = CalcAffixStatRow.BurstArea,
        [DetailStatKind.BurstRageFlow] = CalcAffixStatRow.BurstRageFlow,
    };
    private IReadOnlyList<CalculatorSkillOptionViewModel> _skillOptions = Array.Empty<CalculatorSkillOptionViewModel>();
    private CalculatorSkillOptionViewModel? _selectedSkill;
    private BurstSkillCalculationResult? _lastBurst;
    private bool _isShowingIrrelevantStats;
    private CalcModeOption _selectedCalcMode = new("直击");
    private string _skillSelectionHint = string.Empty;
    private SpecialDamagePresence _specialDamage = SpecialDamagePresence.None;
    private IReadOnlyList<CalculatorStatGroupViewModel> _calculationGroups = Array.Empty<CalculatorStatGroupViewModel>();

    public CalculatorViewModel(BuildState state)
    {
        _state = state;
        var specialOptions = new List<CalculatorSpecialSkillOptionViewModel>
        {
            new(null, "无", null),
        };
        foreach (SpecialSkillDefinition special in SpecialSkillDatabase.All)
        {
            specialOptions.Add(new CalculatorSpecialSkillOptionViewModel(special.Id, special.Name, special));
        }

        SpecialSkillOptions = specialOptions;
        _detailAccentBrush = ToBrush(LifeAccentHex);
        CloseDetailCommand = new RelayCommand(() => IsDetailOpen = false);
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
        for (int i = 0; i < 4; i++)
        {
            var kind = resKinds[i];
            _resistanceStats[i] = new CalculatorStatValueViewModel(
                resDefs[i].Name,
                resDefs[i].Accent,
                valueText: "--",
                isClickable: true,
                toolTipText: $"{resDefs[i].TipName}：基础抗性 0，默认上限 60%（抗性上限词缀最高提升至 90%）；数值为「有效抗性 / 当前上限」，点击查看明细",
                onClick: () => OpenDetail(kind));
        }

        CalculationGroups = new[]
        {
            new CalculatorStatGroupViewModel(
                "核心",
                "#C478F2",
                new[]
                {
                    LinkedStat(DetailStatKind.CoreOutput, "输出", "#F27A4A", "综合输出倍率 =（1 + 通用增伤%）× 额外通用伤害乘区"),
                    LinkedStat(DetailStatKind.SurvivalValue, "生存", "#58D6A4", "生存 = 生存值 = 十类伤害（物理/火焰/冰霜/闪电/腐蚀 × 击中/持续）的平均减伤率；计入护甲（非物理 60%、上限 80%）、抗性（上限 90%）、三类减伤乘区与承伤转换，点击查看明细"),
                    LinkedStat(DetailStatKind.MoveSpeed, "移动速度", "#58C6FF", "移动速度 = 6.5 ×（1 + 移动速度提高%）× 额外乘区（米/秒）"),
                    LinkedStat(DetailStatKind.SkillRange, "技能范围", "#E8C478", "技能范围 = 100% ×（1 + 技能范围提高%）× 额外乘区"),
                }),
            new CalculatorStatGroupViewModel(
                "生存",
                "#58D6A4",
                new[]
                {
                    _lifeStat,
                    _shieldStat,
                    _manaStat,
                    LinkedStat(DetailStatKind.Armor, "护甲", "#D6A85A", "护甲：基础值 0，计入护甲值、该装备护甲值、护甲和闪避值与防御值词缀"),
                    LinkedStat(DetailStatKind.Evasion, "闪避", "#58D6A4", "闪避：基础值 0，计入闪避值、该装备闪避值、护甲和闪避值与防御值词缀"),
                    LinkedStat(DetailStatKind.DamageReduction, "减伤", "#58D6A4", "减伤：通用「受到的伤害」负向词缀按乘区折算"),
                    LinkedStat(DetailStatKind.HitDamageReduction, "击中减伤", "#58C6FF", "击中减伤：受到的元素/物理/攻击/法术等类型伤害负向词缀按乘区折算"),
                    LinkedStat(DetailStatKind.DotDamageReduction, "持续减伤", "#58C6FF", "持续减伤：「受到的持续伤害」负向词缀按乘区折算"),
                    _resistanceStats[0],
                    _resistanceStats[1],
                    _resistanceStats[2],
                    _resistanceStats[3],
                }),
        };

        _attackDamageStat = LinkedStat(DetailStatKind.AttackDamage, "攻击伤害", "#F27A4A", "攻击伤害：按「攻击伤害」普通与额外增伤词缀汇总综合增益（由所选技能类型决定是否显示）");
        _spellDamageStat = LinkedStat(DetailStatKind.SpellDamage, "法术伤害", "#7C8CFF", "法术伤害：按「法术伤害」普通与额外增伤词缀汇总综合增益（由所选技能类型决定是否显示）");
        _witherDamageStat = LinkedStat(DetailStatKind.WitherDamage, "凋零伤害", "#C478F2", "凋零伤害：汇总「凋零伤害」增伤并关联基础凋零点伤词缀（身上具备基础凋零伤害词缀时显示，或勾选无关属性）");
        _igniteDamageStat = LinkedStat(DetailStatKind.IgniteDamage, "点燃伤害", "#FF7A45", "点燃伤害：汇总「点燃伤害」增伤并关联基础点燃点伤词缀（身上具备基础点燃伤害词缀时显示，或勾选无关属性）");
        _traumaDamageStat = LinkedStat(DetailStatKind.TraumaDamage, "创伤伤害", "#D64545", "创伤伤害：汇总「创伤伤害」增伤并关联基础创伤点伤词缀（身上具备基础创伤伤害词缀时显示，或勾选无关属性）");
        _baseFlatDamageStats = new CalculatorStatValueViewModel[BasicFlatElements.Count];
        for (int i = 0; i < BasicFlatElements.Count; i++)
        {
            DetailStatKind kind = BaseFlatDamageKinds[i];
            _baseFlatDamageStats[i] = new CalculatorStatValueViewModel(
                BasicFlatElements.RowNames[i],
                BasicFlatElements.AccentHexes[i],
                valueText: "--",
                isClickable: true,
                toolTipText: $"{BasicFlatElements.RowNames[i]}：为 0 时不显示；点击查看基础点伤来源与伤害转化明细",
                onClick: () => OpenDetail(kind));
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
        _otherOutputStats = new[]
        {
            LinkedStat(DetailStatKind.Strength, "力量", "#E5484D", "力量：基础力量 + 固定力量词缀后乘百分比提高"),
            LinkedStat(DetailStatKind.Intelligence, "智慧", "#58C6FF", "智慧：基础智慧 + 固定智慧词缀后乘百分比提高"),
            LinkedStat(DetailStatKind.Dexterity, "敏捷", "#58D6A4", "敏捷：基础敏捷 + 固定敏捷词缀后乘百分比提高"),
            LinkedStat(DetailStatKind.DamageBonus, "伤害加成", "#E8C478", "伤害加成：通用「伤害」非额外百分比词缀合计"),
            LinkedStat(DetailStatKind.ExtraDamageBonus, "额外伤害加成", "#E8C478", "额外伤害加成：通用与各类型（法术/攻击/腐蚀等）「额外伤害」词缀独立相乘，并计入双倍几率独立乘区（双倍几率上限 100%，折算增益最多 +100%）"),
            LinkedStat(DetailStatKind.DoubleDamageChance, "双倍几率", "#E8C478", "双倍几率：双倍伤害几率词缀百分点相加、上限 100%；伤害独立乘区 = 1 + 双倍几率 ÷ 100（最高 ×2），同时计入额外伤害加成"),
            LinkedStat(DetailStatKind.CastsPerSecond, "每秒施法速度", "#7C8CFF", "每秒施法速度 = 所选技能基础施法速度 ×（1 + 提高%）× 额外乘区"),
            LinkedStat(DetailStatKind.CastSpeedBonus, "施法速度加成", "#7C8CFF", "施法速度加成：非额外施法速度与攻击与施法速度百分比合计"),
            LinkedStat(DetailStatKind.ExtraCastSpeedBonus, "额外施法速度加成", "#7C8CFF", "额外施法速度加成：额外施法速度词缀独立相乘折算总增益"),
            LinkedStat(DetailStatKind.SpellCritChance, "法术暴击率", "#F2C94C", "法术暴击率：由（基础 500 + 固定暴击值）×（1+暴击值提高%）÷ 100 换算（上限 100%）"),
            LinkedStat(DetailStatKind.SpellCritDamage, "法术暴击伤害", "#F2994A", "法术暴击伤害：基础 150% + 法术/通用暴击伤害词缀百分点"),
        };

        _attackOutputStats = new[]
        {
            LinkedStat(DetailStatKind.AttacksPerSecond, "每秒攻击速度", "#F2C94C", "每秒攻击速度 = 所选技能基础速度 ×（1 + 攻击速度提高%）× 额外乘区"),
            LinkedStat(DetailStatKind.AttackSpeedBonus, "攻击速度加成", "#F2C94C", "攻击速度加成：非额外攻击速度与攻击与施法速度百分比合计"),
            LinkedStat(DetailStatKind.ExtraAttackSpeedBonus, "额外攻击速度加成", "#F2C94C", "额外攻击速度加成：额外攻击速度词缀独立相乘折算总增益"),
            LinkedStat(DetailStatKind.AttackCritChance, "攻击暴击率", "#F2C94C", "攻击暴击率：由（基础 500 + 固定攻击/通用暴击值）×（1+暴击值提高%）÷ 100 换算（上限 100%）；含怒火每点怒气暴击值"),
            LinkedStat(DetailStatKind.AttackCritDamage, "攻击暴击伤害", "#F2994A", "攻击暴击伤害：基础 150% + 攻击/通用暴击伤害词缀百分点"),
        };

        _burstOutputStats = new[]
        {
            LinkedStat(DetailStatKind.BurstSkillLevel, "爆裂技能等级", "#E8A33D", "爆裂技能等级：基础 20 + 全部/攻击/近战/物理等技能等级加成"),
            LinkedStat(DetailStatKind.BurstDamage, "爆裂单次期望伤害", "#F27A4A", "爆裂单次期望伤害：340% 武器伤害、双持平均、技能等级 ×1.1、属性、增伤与暴击期望"),
            LinkedStat(DetailStatKind.BurstCooldown, "爆裂冷却", "#58C6FF", "爆裂冷却：0.3 秒 ÷（1 + 尽情挥发 / 人造月亮等冷却回复速度 ÷ 100）"),
            LinkedStat(DetailStatKind.BurstTriggerRate, "爆裂触发频率", "#7C8CFF", "爆裂触发频率：min(攻击技能每秒攻击速度, 1 ÷ 爆裂冷却)，仅暴气状态触发"),
            LinkedStat(DetailStatKind.BurstDps, "爆裂 DPS", "#F5BE55", "爆裂 DPS = 爆裂单次期望伤害 × 触发频率"),
            LinkedStat(DetailStatKind.BurstArea, "爆裂范围加成", "#58C6FF", "爆裂基础范围 3 米；暴怒原罪额外 +200% 爆裂范围"),
            LinkedStat(DetailStatKind.BurstRageFlow, "爆裂怒气收支", "#E8A33D", "暴气状态下怒气自然消耗 / 义愤填膺回怒与每次爆裂怒气消耗"),
        };

        // 性能优化：不在构造时全量计算词缀，等首次切换到「计算」页签时再按需计算
        _state.PropertyChanged += OnStateChanged;
    }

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
    public string LoadingSubText => "正在汇总角色、装备、技能与天赋的最新词缀并刷新计算数据";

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
            (IReadOnlyList<CalculatorSkillOptionViewModel> options, CalculatorSkillOptionViewModel? selected) = ResolveSkillSelection();
            Skill? skill = selected is not null ? SkillDatabase.Default.Find(selected.SkillId) : null;
            int skillLevel = skill is not null ? _state.Skills.GetSkillLevel(false, selected!.RowIndex) : 0;
            BuildAffixList list = BuildAffixListBuilder.Build(_state);
            (AttackWeaponSnapshot? weapon, AttackWeaponSnapshot? offhandWeapon) = AttackWeaponSnapshot.CaptureDualWield(_state.Equipment);
            HeroTraitSnapshot? heroTraits = _state.CaptureHeroTraitSnapshot();
            SpecialSkillDefinition? specialSkill = SpecialSkillDatabase.Find(_state.SelectedSpecialSkillId);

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
                HeroTraits: heroTraits,
                SpecialSkill: specialSkill,
                OffhandWeapon: offhandWeapon);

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

    private CalculatorStatValueViewModel LinkedStat(DetailStatKind kind, string name, string accentHex, string toolTip)
    {
        var vm = new CalculatorStatValueViewModel(
            name, accentHex, valueText: "--", isClickable: true,
            toolTipText: toolTip + "；点击查看关联的词缀明细",
            onClick: () => OpenDetail(kind));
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

    /// <summary>「计算」下的三大分类：核心 / 生存 / 输出（输出分类内容随技能选择与无关属性开关变化）。</summary>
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
                OnPropertyChanged(nameof(HasSelectedSkill));
                UpdateOutputGroupVisibility();
                if (IsDetailOpen && (TryGetBaseFlatIndex(_openDetailKind, out _) || _openDetailKind == DetailStatKind.CastsPerSecond))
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

    /// <summary>特殊技能选项（不占技能栏位；当前包含「无」与「爆裂」）。</summary>
    public IReadOnlyList<CalculatorSpecialSkillOptionViewModel> SpecialSkillOptions { get; }

    /// <summary>当前选择的特殊技能；与 <see cref="BuildState.SelectedSpecialSkillId"/> 双向同步。</summary>
    public CalculatorSpecialSkillOptionViewModel? SelectedSpecialSkill
    {
        get
        {
            string id = _state.SelectedSpecialSkillId;
            return SpecialSkillOptions.FirstOrDefault(o => string.Equals(o.SkillId ?? string.Empty, id, StringComparison.Ordinal))
                ?? SpecialSkillOptions[0];
        }
        set
        {
            string next = value?.SkillId ?? string.Empty;
            if (string.Equals(_state.SelectedSpecialSkillId, next, StringComparison.Ordinal))
            {
                return;
            }

            _state.SelectedSpecialSkillId = next;
            OnPropertyChanged();
        }
    }

    /// <summary>「计算模式」下拉选项：直击 / 持续 / 召唤物（目前仅界面样式与本地选择状态，不影响计算）。</summary>
    public IReadOnlyList<CalcModeOption> CalcModeOptions { get; } = new CalcModeOption[]
    {
        new("直击"),
        new("持续"),
        new("召唤物"),
    };

    /// <summary>当前选中的计算模式（默认直击；仅更新本地选择并通知 UI，不标脏、不触发重算）。</summary>
    public CalcModeOption SelectedCalcMode
    {
        get => _selectedCalcMode;
        set => SetProperty(ref _selectedCalcMode, value ?? new CalcModeOption("直击"));
    }

    /// <summary>是否显示无关属性（勾选后显示另一类型的攻击/法术伤害行，以及无基础词缀的凋零/点燃/创伤伤害行；仅做显示过滤，不重算数值）。</summary>
    public bool IsShowingIrrelevantStats
    {
        get => _isShowingIrrelevantStats;
        set
        {
            if (SetProperty(ref _isShowingIrrelevantStats, value))
            {
                UpdateOutputGroupVisibility();
            }
        }
    }

    public string SkillSelectionHint
    {
        get => _skillSelectionHint;
        private set => SetProperty(ref _skillSelectionHint, value);
    }

    private (IReadOnlyList<CalculatorSkillOptionViewModel> Options, CalculatorSkillOptionViewModel? Selected) ResolveSkillSelection()
    {
        string? prevId = SelectedSkill?.SkillId;
        int? prevRow = SelectedSkill?.RowIndex;

        var db = SkillDatabase.Default;
        var list = new List<CalculatorSkillOptionViewModel>();
        for (int row = 0; row < SkillLoadout.ActiveRowCount; row++)
        {
            string? id = _state.Skills.GetSkill(isPassive: false, row);
            if (id is null) continue;
            Skill? skill = db.Find(id);
            if (skill is null) continue;
            bool isAttack = OutputRowVisibility.IsAttackSkill(skill);
            string kindText = isAttack ? "攻击" : skill.HasTag("法术") ? "法术" : "其他";
            int level = _state.Skills.GetSkillLevel(isPassive: false, row);
            list.Add(new CalculatorSkillOptionViewModel(id, row, skill.Name, level, isAttack, kindText));
        }

        CalculatorSkillOptionViewModel? next =
            (prevId is not null ? list.FirstOrDefault(o => o.SkillId == prevId && o.RowIndex == prevRow) ?? list.FirstOrDefault(o => o.SkillId == prevId) : null)
            ?? list.FirstOrDefault();
        return (list, next);
    }

    private void ApplyBasicFlatToOutputRows()
    {
        if (_lastBasicFlatDamage is null)
        {
            return;
        }

        for (int i = 0; i < BasicFlatElements.Count; i++)
        {
            BasicFlatElementResult el = _lastBasicFlatDamage.Elements[i];
            var vm = _baseFlatDamageStats[i];
            vm.ValueText = FormatNumber(el.FinalValue);
            vm.ToolTipText = $"{el.RowName} = {FormatNumber(el.FinalValue)}（{(_lastBasicFlatDamage.IsAttackSkill == true ? "攻击技能：（武器基础伤害 + 攻击附加点伤）× 伤害倍率" : "法术技能：技能面板基础点伤 + 法术附加点伤 × 伤害倍率")}，转换后点伤；点击查看明细）";
        }
    }

    private void UpdateOutputGroupVisibility()
    {
        ApplyBasicFlatToOutputRows();

        bool showIrrelevant = IsShowingIrrelevantStats;
        bool? isAttack = SelectedSkill?.IsAttack;
        bool showAttack = OutputRowVisibility.ShouldShowAttackDamage(isAttack, showIrrelevant);
        bool showSpell = OutputRowVisibility.ShouldShowSpellDamage(isAttack, showIrrelevant);
        bool showWither = OutputRowVisibility.ShouldShowSpecialDamage(_specialDamage.Wither, showIrrelevant);
        bool showIgnite = OutputRowVisibility.ShouldShowSpecialDamage(_specialDamage.Ignite, showIrrelevant);
        bool showTrauma = OutputRowVisibility.ShouldShowSpecialDamage(_specialDamage.Trauma, showIrrelevant);

        var items = new List<CalculatorStatValueViewModel>(20);
        if (_lastBasicFlatDamage is { } bfd)
        {
            for (int i = 0; i < BasicFlatElements.Count; i++)
            {
                if (bfd.Elements[i].HasValue)
                {
                    items.Add(_baseFlatDamageStats[i]);
                }
            }
        }

        if (showSpell) items.Add(_spellDamageStat);
        if (showAttack) items.Add(_attackDamageStat);
        if (showWither) items.Add(_witherDamageStat);
        if (showIgnite) items.Add(_igniteDamageStat);
        if (showTrauma) items.Add(_traumaDamageStat);
        items.Add(_monsterArmorReductionStat);
        items.Add(_monsterResistanceStat);
        items.AddRange(_otherOutputStats);
        if (showAttack)
        {
            items.AddRange(_attackOutputStats);
        }

        if (_lastBurst is not null)
        {
            items.AddRange(_burstOutputStats);
        }

        SkillSelectionHint = SelectedSkill is { } sel
            ? $"当前技能：{sel.Name}（{sel.KindText}）→ {(sel.IsAttack ? "显示攻击伤害行" : "显示法术伤害行")}{(showIrrelevant ? "；已显示全部无关属性" : string.Empty)}"
            : SkillOptions.Count == 0
                ? "技能栏暂无主动技能（可先在「技能」页配置）；未选择技能时显示攻击与法术伤害行"
                : "未选择技能，显示攻击与法术伤害行";

        // 复用已有的核心 / 生存 / 输出分组实例，仅更新「输出」组的子项列表，避免整棵左树容器反复重建与折叠状态丢失
        var groups = CalculationGroups.ToList();
        CalculatorStatGroupViewModel? outputGroup = groups.FirstOrDefault(g => g.Name == "输出");
        if (outputGroup is null)
        {
            groups.Add(new CalculatorStatGroupViewModel("输出", "#F27A4A", items));
            CalculationGroups = groups;
        }
        else
        {
            outputGroup.UpdateItems(items);
        }

        CalcRootSummary = $"{CalculationGroups.Count} 个分类 · {CalculationGroups.Sum(g => g.Items.Count)} 项指标";
    }

    public ICommand CloseDetailCommand { get; }

    /// <summary>生命 / 魔力来源明细弹窗是否打开。</summary>
    public bool IsDetailOpen
    {
        get => _isDetailOpen;
        set
        {
            if (SetProperty(ref _isDetailOpen, value) && value)
            {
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
        CoreOutput,
        MoveSpeed,
        SkillRange,
        SurvivalValue,
        Armor,
        Evasion,
        DamageReduction,
        HitDamageReduction,
        DotDamageReduction,
        SpellDamage,
        AttackDamage,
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
        AttackCritChance,
        AttackCritDamage,
        AttackSpeedBonus,
        ExtraAttackSpeedBonus,
        AttacksPerSecond,
        SpellCritChance,
        SpellCritDamage,
        BurstSkillLevel,
        BurstDamage,
        BurstCooldown,
        BurstTriggerRate,
        BurstDps,
        BurstArea,
        BurstRageFlow,
        BasePhysicalDamage,
        BaseFireDamage,
        BaseColdDamage,
        BaseLightningDamage,
        BaseErosionDamage,
        MonsterArmorReduction,
        MonsterResistance,
    }

    private static bool TryGetBaseFlatIndex(DetailStatKind kind, out int index)
    {
        for (int i = 0; i < BaseFlatDamageKinds.Length; i++)
        {
            if (BaseFlatDamageKinds[i] == kind)
            {
                index = i;
                return true;
            }
        }

        index = -1;
        return false;
    }

    private DetailStatKind _openDetailKind = DetailStatKind.Life;

    private void OpenDetail(DetailStatKind kind)
    {
        _openDetailKind = kind;
        if (!IsDetailOpen)
        {
            IsDetailOpen = true; // IsDetailOpen setter 在打开时执行一次 RefreshDetailContent
        }
        else
        {
            RefreshDetailContent();
        }
    }

    private void OnStateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(BuildState.Memories)
            or nameof(BuildState.HeroTraits)
            or nameof(BuildState.Rage)
            or nameof(BuildState.IsBerserk)
            or nameof(BuildState.SelectedSpecialSkillId)
            or nameof(BuildState.Equipment)
            or nameof(BuildState.Talents)
            or nameof(BuildState.Level)
            or nameof(BuildState.Skills)
            or BuildState.ConfigurationPropertyName)
        {
            if (e.PropertyName == nameof(BuildState.SelectedSpecialSkillId))
            {
                OnPropertyChanged(nameof(SelectedSpecialSkill));
            }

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
                    || SkillOptions[i].Level != options[i].Level)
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
                : SkillOptions.FirstOrDefault(o => o.SkillId == selected.SkillId && o.RowIndex == selected.RowIndex) ?? SkillOptions.FirstOrDefault();
        }
        else
        {
            SkillOptions = options;
        }

        if (!ReferenceEquals(_selectedSkill, effectiveSelected))
        {
            _selectedSkill = effectiveSelected;
            OnPropertyChanged(nameof(SelectedSkill));
            OnPropertyChanged(nameof(HasSelectedSkill));
        }

        BuildAffixList list = result.AffixList;
        _lastAffixList = list;
        _lastBasicFlatDamage = result.BasicFlatDamage;
        _lastLife = result.Life;
        _lastShield = result.Shield;
        _lastMana = result.Mana;
        _lastResistances = result.Resistances;
        _lastSurvivalValue = result.SurvivalValue;
        _lastMonsterMitigation = result.MonsterMitigation;
        _statResults = result.StatResults;
        _lastBurst = result.Burst;
        _specialDamage = result.SpecialDamage;

        AffixList = list;
        Tabs = list.Tabs
            .Select(tab => new AffixTabViewModel(tab, tabExpanded, itemExpanded))
            .ToList();
        SummaryText = $"物品 {list.ItemCount} · 已选词缀 {list.AffixCount} · 空位 {list.EmptySlotCount}";
        OnPropertyChanged(nameof(IsEmpty));

        _lifeStat.ValueText = result.Life.RoundedMaxLife.ToString(CultureInfo.InvariantCulture);
        _shieldStat.ValueText = result.Shield.RoundedMaxShield.ToString(CultureInfo.InvariantCulture);
        _manaStat.ValueText = result.Mana.RoundedMaxMana.ToString(CultureInfo.InvariantCulture);

        for (int i = 0; i < 4; i++)
        {
            ResistanceItemResult r = result.Resistances.Items[i];
            _resistanceStats[i].ValueText = $"{FormatNumber(r.EffectiveValue)}% / {FormatNumber(r.Cap)}%";
        }

        foreach ((DetailStatKind kind, CalcAffixStatRow calcRow) in LinkedCalcRowMap)
        {
            if (_statResults.TryGetValue(calcRow, out StatAffixResult? rowResult))
            {
                _linkedStatVms[kind].ValueText = rowResult.ValueText;
            }
        }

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
            result.SurvivalValue.SurvivalValuePercent.ToString("0.##", CultureInfo.InvariantCulture) + "%";

        ApplyMonsterMitigationRows(result.MonsterMitigation);
        UpdateOutputGroupVisibility();

        if (IsDetailOpen)
        {
            RefreshDetailContent();
        }
    }

    private void RefreshDetailContent()
    {
        if (_openDetailKind != DetailStatKind.SurvivalValue && SurvivalEhpTiles.Count > 0)
        {
            SurvivalEhpTiles = Array.Empty<SurvivalEhpTileViewModel>();
        }

        DetailFlatLabel = "基础值合计";
        DetailFlatSubText = "所有固定值相加";
        DetailPercentLabel = "百分比合计";
        DetailPercentSubText = "所有百分比相加";
        DetailResultSubText = "四舍五入取整";

        if (_openDetailKind == DetailStatKind.Life && _lastLife is { } life)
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
            DetailContributions = life.Contributions.Select(AffixContributionDetailViewModel.FromLife).ToList();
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
            DetailContributions = shield.Contributions.Select(AffixContributionDetailViewModel.FromShield).ToList();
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
            DetailContributions = mana.Contributions.Select(AffixContributionDetailViewModel.FromMana).ToList();
        }
        else if (_openDetailKind == DetailStatKind.SurvivalValue && _lastSurvivalValue is { } sv)
        {
            ApplySurvivalValueDetail(sv);
        }
        else if (TryGetBaseFlatIndex(_openDetailKind, out int flatIdx) && _lastBasicFlatDamage is { } bfd)
        {
            ApplyBasicFlatDamageDetail(bfd, bfd.Elements[flatIdx]);
        }
        else if ((_openDetailKind == DetailStatKind.MonsterArmorReduction || _openDetailKind == DetailStatKind.MonsterResistance)
                 && _lastMonsterMitigation is { } mm)
        {
            ApplyMonsterMitigationDetail(mm, armorRow: _openDetailKind == DetailStatKind.MonsterArmorReduction);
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
        DetailResultSubText = "受当前抗性上限限制";
        DetailFormulaHint = "公式：抗性上限 = min(60% + 抗性上限词缀合计, 90%)；有效抗性 = min(基础抗性 0 + 词缀抗性合计, 当前抗性上限)。标有「上限」徽标的词缀仅提高上限。";
        DetailEmptyHint = $"当前词缀列表中暂无影响{res.Name}的词缀（如「+20% 火焰抗性」「+15% 元素抗性」「+2% 抗性上限」）。";
        DetailContributions = res.Contributions.Select(AffixContributionDetailViewModel.FromResistance).ToList();
    }


    private void ApplySurvivalValueDetail(SurvivalValueResult sv)
    {
        DetailTitle = "生存值 · 十类伤害有效生命池明细";
        DetailAccentBrush = ToBrush("#58D6A4");
        DetailBaseLabel = "平均承伤系数";
        DetailBaseValueText = sv.AverageDamageTakenFactor.ToString("0.####", CultureInfo.InvariantCulture);
        DetailBaseFormulaText = "十类承伤系数 D1…D10 之和 ÷ 10";
        DetailFlatLabel = "击中平均减伤";
        DetailFlatSubText = "物理/火/冰/电/腐蚀五类击中减伤率均值";
        DetailFlatTotalText = $"{FormatNumber(sv.AverageHitReductionPercent)}%";
        DetailPercentLabel = "持续平均减伤";
        DetailPercentSubText = "物理/火/冰/电/腐蚀五类持续减伤率均值";
        DetailPercentTotalText = $"{FormatNumber(sv.AverageDotReductionPercent)}%";
        DetailResultLabel = "生存值（平均减伤率）";
        DetailResultText = $"{FormatNumber(sv.SurvivalValuePercent)}%";
        long pool = (_lastLife?.RoundedMaxLife ?? 0) + (_lastShield?.RoundedMaxShield ?? 0);
        DetailResultSubText = $"有效生命池 {pool}（生命+护盾） · 敌人等级 {SurvivalValueCalculator.DefaultEnemyLevel} · 护甲 {FormatNumber(sv.ArmorValue)}";
        DetailFormulaHint = "公式：" + SurvivalValueCalculator.FormulaHint;
        DetailEmptyHint = "暂无关联的护甲、抗性、减伤或承伤转换词缀。";

        // 十类伤害有效生命池：两行五列小方块（sv.Types 顺序为 5 类击中 + 5 类持续），方块内仅显示有效生命值
        var tiles = new List<SurvivalEhpTileViewModel>();
        foreach (SurvivalDamageTypeResult t in sv.Types)
        {
            string ehpText = FormatEffectiveLifePool(t.EffectiveLifePool);
            tiles.Add(new SurvivalEhpTileViewModel(
                t.Name,
                ehpText,
                t.Form == SurvivalDamageForm.Hit ? "#58C6FF" : "#C478F2",
                $"{t.CalculationDescription}\n有效生命池 {pool} ÷ 承伤系数 {t.DamageTakenFactor.ToString("0.####", CultureInfo.InvariantCulture)} = {ehpText}"));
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

        DetailContributions = items;
    }

    private void ApplyBasicFlatDamageDetail(BasicFlatDamageResult res, BasicFlatElementResult el)
    {
        bool isAttack = res.IsAttackSkill == true;
        DetailTitle = $"{el.RowName} · 基础点伤明细（{(isAttack ? "攻击技能" : "法术技能")}）";
        DetailAccentBrush = ToBrush(el.AccentHex);
        DetailBaseLabel = isAttack ? "武器基础伤害（该元素）" : "技能面板基础点伤（该元素）";
        DetailBaseValueText = FormatNumber(el.PanelOrWeaponBase);
        DetailBaseFormulaText = isAttack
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
        DetailContributions = items;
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

        DetailContributions = items;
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

    private void ApplyStatAffixDetail(StatAffixResult res, string accentHex)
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
        DetailFormulaHint = res.FormulaHint;
        DetailEmptyHint = res.EmptyHint;
        DetailContributions = res.Contributions.Select(c => AffixContributionDetailViewModel.FromStatAffix(c)).ToList();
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
public sealed record CalcModeOption(string DisplayName)
{
    public override string ToString() => DisplayName;
}

public sealed class CalculatorSkillOptionViewModel
{
    public CalculatorSkillOptionViewModel(string skillId, int rowIndex, string name, int level, bool isAttack, string kindText)
    {
        SkillId = skillId;
        RowIndex = rowIndex;
        Name = name;
        Level = level;
        IsAttack = isAttack;
        KindText = kindText;
        DisplayName = $"{name}（{kindText} · Lv.{level} · {rowIndex + 1}号位）";
    }

    public string SkillId { get; }

    public int RowIndex { get; }

    public string Name { get; }

    public int Level { get; }

    public bool IsAttack { get; }

    public string KindText { get; }

    public string DisplayName { get; }

    public override string ToString() => DisplayName;
}

/// <summary>计算页「特殊技能」下拉选项。</summary>
public sealed class CalculatorSpecialSkillOptionViewModel
{
    public CalculatorSpecialSkillOptionViewModel(string? skillId, string name, SpecialSkillDefinition? definition)
    {
        SkillId = skillId;
        Name = name;
        Definition = definition;
    }

    public string? SkillId { get; }

    public string Name { get; }

    public string DisplayName => Name;

    public SpecialSkillDefinition? Definition { get; }

    public override string ToString() => Name;
}

/// <summary>「计算」树的一级分类节点（核心 / 生存 / 输出），默认展开。</summary>
public sealed class CalculatorStatGroupViewModel : ObservableObject
{
    private bool _isExpanded = true;

    public CalculatorStatGroupViewModel(string name, string accentHex, IReadOnlyList<CalculatorStatValueViewModel> items)
    {
        Name = name;
        AccentHexValue = accentHex;
        AccentBrush = ToBrush(accentHex);
        Items = items;
    }

    public string Name { get; }

    public string AccentHexValue { get; }

    public Brush AccentBrush { get; }

    public IReadOnlyList<CalculatorStatValueViewModel> Items { get; private set; }

    public string SummaryText => $"{Items.Count} 项";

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
    }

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

    public string Name { get; }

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
        string? kindBrushHex = null)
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
    }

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
            brushHexOverride ?? c.KindBrushHex);

    public static AffixContributionDetailViewModel ForSurvivalRow(
        string sourceTab, string itemTitle, string slotText, string tagText,
        string kindBrushHex, string description, string rightText, string kindLabel = "减伤率")
    {
        var vm = new AffixContributionDetailViewModel(sourceTab, itemTitle, slotText, tagText,
            itemTitle, description, kindLabel, isPercent: true, value: 0, totalValue: 0, multiplier: 1, kindBrushHex);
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
