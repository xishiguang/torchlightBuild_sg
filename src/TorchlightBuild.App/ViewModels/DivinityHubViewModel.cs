using TorchlightBuild.Core;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 「神格」页外壳：神格摆放（新神格石板棋盘）/ 神格分类（图鉴）/ 冥王神格（既有 3 孔位配置）。
/// </summary>
public sealed class DivinityHubViewModel : ObservableObject
{
    private readonly List<DivinityTabOptionViewModel> _tabs;
    private DivinityTabOptionViewModel _selectedTab;

    public DivinityHubViewModel(BuildState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        _tabs = new List<DivinityTabOptionViewModel>
        {
            new("slates", "神格摆放", SelectTab),
            new("library", "神格分类", SelectTab),
            new("nether", "冥王神格", SelectTab),
        };
        _selectedTab = _tabs[0];
        _selectedTab.IsSelected = true;

        Slates = new DivinitySlatesViewModel();
        Library = new DivinityLibraryViewModel();
        NetherKing = new DivinityViewModel(state);
    }

    public IReadOnlyList<DivinityTabOptionViewModel> Tabs => _tabs;

    public DivinitySlatesViewModel Slates { get; }

    public DivinityLibraryViewModel Library { get; }

    public DivinityViewModel NetherKing { get; }

    public bool IsSlatesTab => _selectedTab.Key == "slates";

    public bool IsLibraryTab => _selectedTab.Key == "library";

    public bool IsNetherTab => _selectedTab.Key == "nether";

    public string HeaderSummaryText =>
        "神格石板 · 非传奇 6 类 / 传奇 7 种 / 核心 163 条 / 冥王 3 种";

    private void SelectTab(DivinityTabOptionViewModel tab)
    {
        if (ReferenceEquals(_selectedTab, tab))
        {
            return;
        }

        _selectedTab.IsSelected = false;
        _selectedTab = tab;
        _selectedTab.IsSelected = true;
        OnPropertyChanged(nameof(IsSlatesTab));
        OnPropertyChanged(nameof(IsLibraryTab));
        OnPropertyChanged(nameof(IsNetherTab));
    }
}
