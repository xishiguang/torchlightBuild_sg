using System.ComponentModel;
using System.Globalization;
using System.Windows.Input;
using System.Windows.Media;
using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 「计算」页：左半边为计算值面板（生命 / 护盾 / 魔力 / 火焰抗性 / 闪电抗性 / 冰霜抗性 / 腐蚀抗性），
/// 右半边为汇总各来源页签物品词缀的三级可折叠列表（来源页签 → 实际物品 → 物品上的词条）。
/// 生命已接入计算：基础生命 = 37 + 等级 × 13，再按词缀列表中的最大生命基础值与百分比值计算；点击生命可查看来源明细。
/// 其余计算值暂为界面占位（<c>--</c>）。
/// </summary>
public sealed class CalculatorViewModel : ObservableObject, IDisposable
{
    private readonly BuildState _state;
    private readonly CalculatorStatValueViewModel _lifeStat;
    private BuildAffixList _affixList = BuildAffixList.Empty;
    private IReadOnlyList<AffixTabViewModel> _tabs = Array.Empty<AffixTabViewModel>();
    private string _summaryText = string.Empty;
    private bool _isLifeDetailOpen;
    private string _lifeBaseValueText = string.Empty;
    private string _lifeBaseFormulaText = string.Empty;
    private string _lifeFlatTotalText = string.Empty;
    private string _lifePercentTotalText = string.Empty;
    private string _lifeResultText = string.Empty;
    private IReadOnlyList<LifeAffixContributionViewModel> _lifeContributions = Array.Empty<LifeAffixContributionViewModel>();

    public CalculatorViewModel(BuildState state)
    {
        _state = state;
        CloseLifeDetailCommand = new RelayCommand(() => IsLifeDetailOpen = false);
        _lifeStat = new CalculatorStatValueViewModel(
            "生命",
            "#E5484D",
            valueText: "--",
            isClickable: true,
            toolTipText: "生命 =（基础生命 + 基础值合计）×（1 + 百分比合计%）；点击查看影响生命的词缀明细",
            onClick: () => IsLifeDetailOpen = true);
        SurvivalValues = new[]
        {
            _lifeStat,
            new CalculatorStatValueViewModel("护盾", "#4CC2FF"),
            new CalculatorStatValueViewModel("魔力", "#7C8CFF"),
            new CalculatorStatValueViewModel("火焰抗性", "#F27A4A"),
            new CalculatorStatValueViewModel("闪电抗性", "#E8C34A"),
            new CalculatorStatValueViewModel("冰霜抗性", "#58C6FF"),
            new CalculatorStatValueViewModel("腐蚀抗性", "#C478F2"),
        };
        _state.PropertyChanged += OnStateChanged;
        Rebuild();
    }

    /// <summary>左半边计算值列表（顺序固定：生命、护盾、魔力、火焰 / 闪电 / 冰霜 / 腐蚀抗性）。</summary>
    public IReadOnlyList<CalculatorStatValueViewModel> SurvivalValues { get; }

    public ICommand CloseLifeDetailCommand { get; }

    /// <summary>生命词缀明细弹窗是否打开。</summary>
    public bool IsLifeDetailOpen
    {
        get => _isLifeDetailOpen;
        set => SetProperty(ref _isLifeDetailOpen, value);
    }

    public string LifeBaseValueText
    {
        get => _lifeBaseValueText;
        private set => SetProperty(ref _lifeBaseValueText, value);
    }

    public string LifeBaseFormulaText
    {
        get => _lifeBaseFormulaText;
        private set => SetProperty(ref _lifeBaseFormulaText, value);
    }

    public string LifeFlatTotalText
    {
        get => _lifeFlatTotalText;
        private set => SetProperty(ref _lifeFlatTotalText, value);
    }

    public string LifePercentTotalText
    {
        get => _lifePercentTotalText;
        private set => SetProperty(ref _lifePercentTotalText, value);
    }

    public string LifeResultText
    {
        get => _lifeResultText;
        private set => SetProperty(ref _lifeResultText, value);
    }

    public IReadOnlyList<LifeAffixContributionViewModel> LifeContributions
    {
        get => _lifeContributions;
        private set
        {
            if (SetProperty(ref _lifeContributions, value))
            {
                OnPropertyChanged(nameof(HasNoLifeContributions));
            }
        }
    }

    public bool HasNoLifeContributions => LifeContributions.Count == 0;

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

        LifeCalculationResult life = LifeCalculator.Calculate(_state.Level, list);
        _lifeStat.ValueText = life.RoundedMaxLife.ToString(CultureInfo.InvariantCulture);
        LifeBaseValueText = FormatNumber(life.BaseLife);
        LifeBaseFormulaText = $"37 + 等级 {life.Level} × 13";
        LifeFlatTotalText = FormatSigned(life.FlatTotal);
        LifePercentTotalText = $"{FormatSigned(life.PercentTotal)}%";
        LifeResultText = life.RoundedMaxLife.ToString(CultureInfo.InvariantCulture);
        LifeContributions = life.Contributions
            .Select(c => new LifeAffixContributionViewModel(c))
            .ToList();
    }

    private static string FormatNumber(double value)
        => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static string FormatSigned(double value)
        => (value > 0 ? "+" : string.Empty) + FormatNumber(value);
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
        _isExpanded = previousTabExpanded.TryGetValue(tab.TabLabel, out bool expanded) ? expanded : true;
        Items = tab.Groups
            .Select(group => new AffixGroupViewModel(
                group,
                previousItemExpanded.TryGetValue((tab.TabLabel, group.ItemTitle), out bool itemIsExpanded) ? itemIsExpanded : true))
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

    public AffixGroupViewModel(BuildAffixGroup group, bool isExpanded = true)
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
/// 生命已接入计算并可通过 <see cref="ClickCommand"/> 打开来源明细；其余项暂为占位文本 <c>--</c>。
/// </summary>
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
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(accentHex)!);
        brush.Freeze();
        AccentBrush = brush;
    }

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
}

/// <summary>生命明细弹窗中的一条来源词缀行。</summary>
public sealed class LifeAffixContributionViewModel
{
    public LifeAffixContributionViewModel(LifeAffixContribution contribution)
    {
        SourceText = $"{contribution.SourceTab} · {contribution.ItemTitle}";
        SlotText = string.IsNullOrEmpty(contribution.TierBadge)
            ? contribution.SlotLabel
            : $"{contribution.SlotLabel} · {contribution.TierBadge}";
        AffixName = contribution.AffixName;
        Text = contribution.Text.Replace("\n", "　");
        KindLabel = contribution.KindLabel;
        KindBrush = ToBrush(contribution.IsPercent ? "#E8C478" : "#58C6FF");
        string unit = contribution.IsPercent ? "%" : string.Empty;
        string signValue = FormatSigned(contribution.Value) + unit;
        ContributionText = contribution.Multiplier > 1
            ? $"{signValue} × {contribution.Multiplier} 点 = {FormatSigned(contribution.TotalValue)}{unit}"
            : signValue;
    }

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
