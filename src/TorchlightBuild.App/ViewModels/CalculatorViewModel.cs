using System.ComponentModel;
using System.Windows.Media;
using TorchlightBuild.Core;
using TorchlightBuild.Core.Items;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 「计算」页：左半边为汇总各来源页签物品词缀的三级可折叠列表（来源页签 → 实际物品 → 物品上的词条）；
/// 右半边为计算值面板（生命 / 护盾 / 魔力 / 火焰抗性 / 闪电抗性 / 冰霜抗性 / 腐蚀抗性）。
/// 当前计算值仅做界面占位展示，尚未接入实际计算逻辑。
/// </summary>
public sealed class CalculatorViewModel : ObservableObject, IDisposable
{
    private readonly BuildState _state;
    private BuildAffixList _affixList = BuildAffixList.Empty;
    private IReadOnlyList<AffixTabViewModel> _tabs = Array.Empty<AffixTabViewModel>();
    private string _summaryText = string.Empty;

    public CalculatorViewModel(BuildState state)
    {
        _state = state;
        SurvivalValues = new[]
        {
            new CalculatorStatValueViewModel("生命", "#E5484D"),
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

    /// <summary>右半边计算值列表（顺序固定：生命、护盾、魔力、火焰 / 闪电 / 冰霜 / 腐蚀抗性；当前为占位值）。</summary>
    public IReadOnlyList<CalculatorStatValueViewModel> SurvivalValues { get; }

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
            or nameof(BuildState.Talents))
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
/// 计算页右半边「计算值」单项（名称 + 数值 + 左侧色条）。
/// 当前数值固定为占位文本 <c>--</c>，不接入实际计算逻辑，后续接入公式后替换 <see cref="ValueText"/>。
/// </summary>
public sealed class CalculatorStatValueViewModel
{
    public CalculatorStatValueViewModel(string name, string accentHex, string valueText = "--")
    {
        Name = name;
        ValueText = valueText;
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(accentHex)!);
        brush.Freeze();
        AccentBrush = brush;
    }

    public string Name { get; }

    public string ValueText { get; }

    public Brush AccentBrush { get; }

    public string ToolTipText => $"{Name}：当前仅展示界面占位，尚未接入实际计算逻辑";
}
