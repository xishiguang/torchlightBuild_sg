using System.ComponentModel;
using System.Globalization;
using System.Windows.Input;
using System.Windows.Media;
using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 「计算」页：左半边为「计算」层级树（计算 → 核心 / 生存 / 输出 → 各计算项），
/// 右半边为汇总各来源页签物品词缀的三级可折叠列表（来源页签 → 实际物品 → 物品上的词条）。
/// 生命、护盾、魔力与四种抗性已接入词缀列表计算，点击可查看来源明细；护甲与闪避基础值为 0；其余项暂为占位（<c>--</c>）。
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

    public CalculatorViewModel(BuildState state)
    {
        _state = state;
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
            toolTipText: "护盾 =（0 + 基础值合计）×（1 + 百分比合计%）；点击查看影响护盾的词缀明细",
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
                    Placeholder("输出", "#F27A4A"),
                    Placeholder("生存", "#58D6A4"),
                    Placeholder("移动速度", "#58C6FF"),
                    Placeholder("技能范围", "#E8C478"),
                }),
            new CalculatorStatGroupViewModel(
                "生存",
                "#58D6A4",
                new[]
                {
                    Placeholder("一击线", "#FF6B6D"),
                    _lifeStat,
                    _shieldStat,
                    _manaStat,
                    new CalculatorStatValueViewModel("护甲", "#D6A85A", valueText: "0",
                        toolTipText: "护甲：基础值为 0，词缀计算逻辑待接入"),
                    new CalculatorStatValueViewModel("闪避", "#58D6A4", valueText: "0",
                        toolTipText: "闪避：基础值为 0，词缀计算逻辑待接入"),
                    Placeholder("减伤", "#58D6A4"),
                    Placeholder("击中减伤", "#58C6FF"),
                    Placeholder("持续减伤", "#58C6FF"),
                    _resistanceStats[0],
                    _resistanceStats[1],
                    _resistanceStats[2],
                    _resistanceStats[3],
                }),
            new CalculatorStatGroupViewModel(
                "输出",
                "#F27A4A",
                new[]
                {
                    Placeholder("每秒法术伤害", "#7C8CFF"),
                    Placeholder("每秒攻击伤害", "#F27A4A"),
                    Placeholder("每秒凋零伤害", "#C478F2"),
                    Placeholder("每秒点燃伤害", "#FF7A45"),
                    Placeholder("每秒创伤伤害", "#D64545"),
                    Placeholder("力量", "#E5484D"),
                    Placeholder("智慧", "#58C6FF"),
                    Placeholder("敏捷", "#58D6A4"),
                    Placeholder("伤害加成", "#E8C478"),
                    Placeholder("额外伤害加成", "#E8C478"),
                    Placeholder("每秒施法速度", "#7C8CFF"),
                    Placeholder("施法速度加成", "#7C8CFF"),
                    Placeholder("额外施法速度加成", "#7C8CFF"),
                    Placeholder("法术暴击率", "#F2C94C"),
                    Placeholder("法术暴击伤害", "#F2994A"),
                }),
        };
        _calcRootSummary = $"{CalculationGroups.Count} 个分类 · {CalculationGroups.Sum(g => g.Items.Count)} 项指标";
        _state.PropertyChanged += OnStateChanged;
        Rebuild();
    }

    private static CalculatorStatValueViewModel Placeholder(string name, string accentHex)
        => new(name, accentHex);

    /// <summary>「计算」根节点标题。</summary>
    public string CalcRootTitle => "计算";

    private string _calcRootSummary;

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

    /// <summary>「计算」下的三大分类：核心 / 生存 / 输出。</summary>
    public IReadOnlyList<CalculatorStatGroupViewModel> CalculationGroups { get; }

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

    public void Dispose() => _state.PropertyChanged -= OnStateChanged;

    private enum DetailStatKind
    {
        Life,
        Shield,
        Mana,
        FireResistance,
        LightningResistance,
        ColdResistance,
        ErosionResistance,
    }

    private DetailStatKind _openDetailKind = DetailStatKind.Life;

    private void OpenDetail(DetailStatKind kind)
    {
        _openDetailKind = kind;
        IsDetailOpen = true;
        RefreshDetailContent();
    }

    private void OnStateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(BuildState.Memories)
            or nameof(BuildState.HeroTraits)
            or nameof(BuildState.Equipment)
            or nameof(BuildState.Talents)
            or nameof(BuildState.Level))
        {
            Rebuild();
        }
    }

    private void Rebuild()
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

        BuildAffixList list = BuildAffixListBuilder.Build(_state);
        AffixList = list;
        Tabs = list.Tabs
            .Select(tab => new AffixTabViewModel(tab, tabExpanded, itemExpanded))
            .ToList();
        SummaryText = $"物品 {list.ItemCount} · 已选词缀 {list.AffixCount} · 空位 {list.EmptySlotCount}";
        OnPropertyChanged(nameof(IsEmpty));

        _lastLife = LifeCalculator.Calculate(_state.Level, list);
        _lifeStat.ValueText = _lastLife.RoundedMaxLife.ToString(CultureInfo.InvariantCulture);

        _lastShield = ShieldCalculator.Calculate(_state.Level, list);
        _shieldStat.ValueText = _lastShield.RoundedMaxShield.ToString(CultureInfo.InvariantCulture);

        _lastMana = ManaCalculator.Calculate(_state.Level, list);
        _manaStat.ValueText = _lastMana.RoundedMaxMana.ToString(CultureInfo.InvariantCulture);

        _lastResistances = ResistanceCalculator.Calculate(_state.Level, list);
        for (int i = 0; i < 4; i++)
        {
            ResistanceItemResult r = _lastResistances.Items[i];
            _resistanceStats[i].ValueText = $"{FormatNumber(r.EffectiveValue)}% / {FormatNumber(r.Cap)}%";
        }

        if (IsDetailOpen)
        {
            RefreshDetailContent();
        }
    }

    private void RefreshDetailContent()
    {
        DetailFlatLabel = "基础值合计";
        DetailFlatSubText = "所有固定值相加";
        DetailPercentLabel = "百分比合计";
        DetailPercentSubText = "所有百分比相加";
        DetailResultSubText = "四舍五入取整";

        if (_openDetailKind == DetailStatKind.Life && _lastLife is { } life)
        {
            DetailTitle = "生命 · 词缀影响明细";
            DetailAccentBrush = ToBrush(LifeAccentHex);
            DetailBaseLabel = "基础生命";
            DetailBaseValueText = FormatNumber(life.BaseLife);
            DetailBaseFormulaText = $"37 + 等级 {life.Level} × 13";
            DetailFlatTotalText = FormatSigned(life.FlatTotal);
            DetailPercentTotalText = $"{FormatSigned(life.PercentTotal)}%";
            DetailResultLabel = "最终生命";
            DetailResultText = life.RoundedMaxLife.ToString(CultureInfo.InvariantCulture);
            DetailFormulaHint = "公式：最终生命 =（基础生命 + 基础值合计）×（1 + 百分比合计 ÷ 100）；天赋树节点按已投入点数放大。";
            DetailEmptyHint = "当前词缀列表中暂无影响最大生命的词缀（如「+257 最大生命」「+8% 最大生命」）。";
            DetailContributions = life.Contributions.Select(AffixContributionDetailViewModel.FromLife).ToList();
        }
        else if (_openDetailKind == DetailStatKind.Shield && _lastShield is { } shield)
        {
            DetailTitle = "护盾 · 词缀影响明细";
            DetailAccentBrush = ToBrush(ShieldAccentHex);
            DetailBaseLabel = "基础护盾";
            DetailBaseValueText = FormatNumber(shield.BaseShield);
            DetailBaseFormulaText = "玩家基础护盾为 0（不随等级变化）";
            DetailFlatTotalText = FormatSigned(shield.FlatTotal);
            DetailPercentTotalText = $"{FormatSigned(shield.PercentTotal)}%";
            DetailResultLabel = "最终护盾";
            DetailResultText = shield.RoundedMaxShield.ToString(CultureInfo.InvariantCulture);
            DetailFormulaHint = "公式：最终护盾 =（基础护盾 0 + 基础值合计）×（1 + 百分比合计 ÷ 100）；计入最大护盾与该装备护盾，天赋树节点按已投入点数放大。";
            DetailEmptyHint = "当前词缀列表中暂无影响护盾的词缀（如「+180 最大护盾」「+8% 最大护盾」「+50 该装备护盾」）。";
            DetailContributions = shield.Contributions.Select(AffixContributionDetailViewModel.FromShield).ToList();
        }
        else if (_openDetailKind == DetailStatKind.Mana && _lastMana is { } mana)
        {
            DetailTitle = "魔力 · 词缀影响明细";
            DetailAccentBrush = ToBrush(ManaAccentHex);
            DetailBaseLabel = "基础魔力";
            DetailBaseValueText = FormatNumber(mana.BaseMana);
            DetailBaseFormulaText = $"35 + 等级 {mana.Level} × 5";
            DetailFlatTotalText = FormatSigned(mana.FlatTotal);
            DetailPercentTotalText = $"{FormatSigned(mana.PercentTotal)}%";
            DetailResultLabel = "最终魔力";
            DetailResultText = mana.RoundedMaxMana.ToString(CultureInfo.InvariantCulture);
            DetailFormulaHint = "公式：最终魔力 =（基础魔力 + 基础值合计）×（1 + 百分比合计 ÷ 100）；天赋树节点按已投入点数放大。";
            DetailEmptyHint = "当前词缀列表中暂无影响最大魔力的词缀（如「+180 最大魔力」「+8% 最大魔力」）。";
            DetailContributions = mana.Contributions.Select(AffixContributionDetailViewModel.FromMana).ToList();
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

    private static string FormatNumber(double value)
        => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static string FormatSigned(double value)
        => (value > 0 ? "+" : string.Empty) + FormatNumber(value);

    private static Brush ToBrush(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)!);
        brush.Freeze();
        return brush;
    }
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

    private static Brush ToBrush(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)!);
        brush.Freeze();
        return brush;
    }
}

/// <summary>
/// 计算页左半边「计算值」单项（名称 + 数值 + 左侧色条）。
/// 生命、护盾与魔力已接入计算并可通过 <see cref="ClickCommand"/> 打开来源明细；护甲 / 闪避显示基础值 0，四抗暂为占位文本 <c>--</c>。
/// </summary>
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
        SummaryText = $"{items.Count} 项";
    }

    public string Name { get; }

    public string AccentHexValue { get; }

    public Brush AccentBrush { get; }

    public IReadOnlyList<CalculatorStatValueViewModel> Items { get; }

    public string SummaryText { get; }

    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetProperty(ref _isExpanded, value);
    }

    private static Brush ToBrush(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)!);
        brush.Freeze();
        return brush;
    }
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

    private static Brush ToBrush(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)!);
        brush.Freeze();
        return brush;
    }
}

/// <summary>生命 / 魔力来源明细弹窗中的一条来源词缀行。</summary>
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
            c.KindLabel, c.IsPercent, c.Value, c.TotalValue, c.Multiplier);

    public static AffixContributionDetailViewModel FromMana(ManaAffixContribution c)
        => new(c.SourceTab, c.ItemTitle, c.SlotLabel, c.TierBadge, c.AffixName, c.Text,
            c.KindLabel, c.IsPercent, c.Value, c.TotalValue, c.Multiplier);

    public static AffixContributionDetailViewModel FromShield(ShieldAffixContribution c)
        => new(c.SourceTab, c.ItemTitle, c.SlotLabel, c.TierBadge, c.AffixName, c.Text,
            c.KindLabel, c.IsPercent, c.Value, c.TotalValue, c.Multiplier);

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

    public string ContributionText { get; }

    private static string FormatSigned(double value)
        => (value > 0 ? "+" : string.Empty) + value.ToString("0.##", CultureInfo.InvariantCulture);

    private static Brush ToBrush(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)!);
        brush.Freeze();
        return brush;
    }
}
