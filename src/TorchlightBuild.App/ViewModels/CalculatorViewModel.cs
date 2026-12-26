using System.ComponentModel;
using System.Windows.Media;
using TorchlightBuild.Core;
using TorchlightBuild.Core.Items;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 「计算」页：汇总其他页签物品上的全部词缀并只读展示。
/// 当前只列出词缀列表，不展示也不计算实际输出与生存（规则后续填充）。
/// </summary>
public sealed class CalculatorViewModel : ObservableObject, IDisposable
{
    private readonly BuildState _state;
    private BuildAffixList _affixList = BuildAffixList.Empty;
    private IReadOnlyList<AffixGroupViewModel> _groups = Array.Empty<AffixGroupViewModel>();
    private string _summaryText = string.Empty;

    public CalculatorViewModel(BuildState state)
    {
        _state = state;
        _state.PropertyChanged += OnStateChanged;
        Rebuild();
    }

    /// <summary>最近一次汇总结果（数据来自 <see cref="BuildAffixListBuilder"/>）。</summary>
    public BuildAffixList AffixList
    {
        get => _affixList;
        private set => SetProperty(ref _affixList, value);
    }

    /// <summary>按物品分组的词缀列表（界面直接绑定）。</summary>
    public IReadOnlyList<AffixGroupViewModel> Groups
    {
        get => _groups;
        private set => SetProperty(ref _groups, value);
    }

    /// <summary>顶部统计文案：物品数 · 已选词缀数 · 空位数。</summary>
    public string SummaryText
    {
        get => _summaryText;
        private set => SetProperty(ref _summaryText, value);
    }

    /// <summary>当前是否有任何词缀被列出（用于空状态提示）。</summary>
    public bool IsEmpty => AffixList.AffixCount == 0;

    public string EmptyHint => "当前没有列出任何词缀：请在「角色」页为追忆选择词条。";

    public void Dispose() => _state.PropertyChanged -= OnStateChanged;

    private void OnStateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(BuildState.Memories))
        {
            Rebuild();
        }
    }

    private void Rebuild()
    {
        BuildAffixList list = BuildAffixListBuilder.Build(_state);
        AffixList = list;
        Groups = list.Groups.Select(group => new AffixGroupViewModel(group)).ToList();
        SummaryText = $"物品 {list.ItemCount} · 已选词缀 {list.AffixCount} · 空位 {list.EmptySlotCount}";
        OnPropertyChanged(nameof(IsEmpty));
    }
}

/// <summary>计算页的一个物品分组：物品标题、稀有度色条与全部词条位行。</summary>
public sealed class AffixGroupViewModel
{
    public AffixGroupViewModel(BuildAffixGroup group)
    {
        SourceBadge = group.SourceBadge;
        ItemTitle = group.ItemTitle;
        ItemSubtitle = group.ItemSubtitle;
        AccentBrush = ToBrush(group.AccentHex);
        Lines = group.Lines;
        AffixCountText = $"{group.AffixCount} / {group.Lines.Count} 词缀";
    }

    public string SourceBadge { get; }

    public string ItemTitle { get; }

    public string ItemSubtitle { get; }

    /// <summary>稀有度颜色（与角色页追忆稀有度一致）。</summary>
    public Brush AccentBrush { get; }

    /// <summary>该物品的全部词条位（含未选择的空位）。</summary>
    public IReadOnlyList<BuildAffixLine> Lines { get; }

    public string AffixCountText { get; }

    private static Brush ToBrush(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)!);
        brush.Freeze();
        return brush;
    }
}
