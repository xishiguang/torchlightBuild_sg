using System.ComponentModel;
using TorchlightBuild.Core;
using TorchlightBuild.Core.Heroes;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 主窗口 ViewModel：持有共享的 <see cref="BuildState"/>，组装左侧 7 个页签与右侧固定的「词缀库」「计算」页签，
/// 并维护唯一选中项。
/// </summary>
public sealed class MainViewModel : ObservableObject
{
    private readonly BuildState _state = new();
    private readonly HeroDatabase _heroDb = HeroDatabase.Default;
    private TabViewModel _selectedTab;

    public MainViewModel()
    {
        LeftTabs = new List<TabViewModel>
        {
            CreateTab("character", "角色", new CharacterViewModel(_state, _heroDb)),
            CreateTab("equipment", "装备", new EquipmentViewModel(_state)),
            CreateTab("skill", "技能", new SkillViewModel(_state)),
            CreateTab("talent", "天赋", new TalentViewModel(_state)),
            CreateTab("divinity", "神格", new DivinityViewModel(_state)),
            CreateTab("pact-spirit", "契灵", new PactSpiritViewModel()),
            CreateTab("follower", "追随者", new FollowerViewModel()),
        };

        AffixLibraryTab = CreateTab("affix-library", "词缀库", new AffixLibraryViewModel());
        var calculatorViewModel = new CalculatorViewModel(_state);
        CalculatorTab = CreateTab("calculator", "计算", calculatorViewModel);
        CalculatorTab.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(TabViewModel.IsSelected))
            {
                calculatorViewModel.SetTabActive(CalculatorTab.IsSelected);
            }
        };

        _selectedTab = LeftTabs[0];
        SyncSelection();
    }

    /// <summary>左侧按顺序排列的页签：角色、装备、技能、天赋、神格、契灵、追随者。</summary>
    public IReadOnlyList<TabViewModel> LeftTabs { get; }

    /// <summary>固定在顶栏右侧、位于「计算」左侧的「词缀库」页签。</summary>
    public TabViewModel AffixLibraryTab { get; }

    /// <summary>固定在顶栏右侧的「计算」页签。</summary>
    public TabViewModel CalculatorTab { get; }

    /// <summary>当前选中的页签（只能是 LeftTabs 之一、AffixLibraryTab 或 CalculatorTab）。</summary>
    public TabViewModel SelectedTab
    {
        get => _selectedTab;
        set
        {
            if (value is null || ReferenceEquals(_selectedTab, value))
            {
                return;
            }

            _selectedTab = value;
            SyncSelection();
            OnPropertyChanged();
            OnPropertyChanged(nameof(ActiveTabTitle));
        }
    }

    /// <summary>状态栏显示的当前页名。</summary>
    public string ActiveTabTitle => _selectedTab.Title;

    private TabViewModel CreateTab(string key, string title, object content)
    {
        var tab = new TabViewModel(key, title, content);
        tab.PropertyChanged += OnTabPropertyChanged;
        return tab;
    }

    private void OnTabPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // 用户在界面上点选某个 Tab 时，RadioButton 会把对应 Tab 的 IsSelected 置为 true，这里同步选中项。
        if (e.PropertyName == nameof(TabViewModel.IsSelected) && sender is TabViewModel { IsSelected: true } tab)
        {
            SelectedTab = tab;
        }
    }

    private void SyncSelection()
    {
        foreach (TabViewModel tab in LeftTabs)
        {
            tab.IsSelected = ReferenceEquals(tab, _selectedTab);
        }

        AffixLibraryTab.IsSelected = ReferenceEquals(AffixLibraryTab, _selectedTab);
        CalculatorTab.IsSelected = ReferenceEquals(CalculatorTab, _selectedTab);
    }
}
