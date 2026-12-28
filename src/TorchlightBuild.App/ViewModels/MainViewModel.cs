using System.ComponentModel;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using TorchlightBuild.Core;
using TorchlightBuild.Core.Heroes;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 主窗口 ViewModel：持有共享的 <see cref="BuildState"/>，组装左侧 8 个页签与右侧固定的「词缀库」「计算」页签，
/// 并维护唯一选中项，以及右上角「导出 / 导入」BD 配置功能。
/// </summary>
public sealed class MainViewModel : ObservableObject
{
    private readonly BuildState _state = new();
    private readonly HeroDatabase _heroDb = HeroDatabase.Default;
    private readonly CharacterViewModel _characterViewModel;
    private readonly EquipmentViewModel _equipmentViewModel;
    private readonly SkillViewModel _skillViewModel;
    private readonly TalentViewModel _talentViewModel;
    private readonly DivinitySlatesViewModel _divinitySlatesViewModel;
    private readonly PactSpiritViewModel _pactSpiritViewModel;
    private readonly CalculatorViewModel _calculatorViewModel;
    private TabViewModel _selectedTab;

    public MainViewModel()
    {
        _characterViewModel = new CharacterViewModel(_state, _heroDb);
        _equipmentViewModel = new EquipmentViewModel(_state);
        _skillViewModel = new SkillViewModel(_state);
        _talentViewModel = new TalentViewModel(_state);
        _divinitySlatesViewModel = new DivinitySlatesViewModel(_state);
        _pactSpiritViewModel = new PactSpiritViewModel(_state);

        LeftTabs = new List<TabViewModel>
        {
            CreateTab("character", "角色", _characterViewModel),
            CreateTab("equipment", "装备", _equipmentViewModel),
            CreateTab("skill", "技能", _skillViewModel),
            CreateTab("talent", "天赋", _talentViewModel),
            CreateTab("divinity", "神格", _divinitySlatesViewModel),
            CreateTab("pact-spirit", "契灵", _pactSpiritViewModel),
            CreateTab("follower", "追随者", new FollowerViewModel()),
            CreateTab("config", "配置项", new ConfigViewModel(_state)),
        };

        AffixLibraryTab = CreateTab("affix-library", "词缀库", new AffixLibraryViewModel());
        _calculatorViewModel = new CalculatorViewModel(_state);
        CalculatorTab = CreateTab("calculator", "计算", _calculatorViewModel);
        CalculatorTab.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(TabViewModel.IsSelected))
            {
                _calculatorViewModel.SetTabActive(CalculatorTab.IsSelected);
            }
        };

        ExportCommand = new RelayCommand(ExportWithDialog);
        ImportCommand = new RelayCommand(ImportWithDialog);

        _selectedTab = LeftTabs[0];
        SyncSelection();
    }

    /// <summary>右上角「导出」按钮命令。</summary>
    public RelayCommand ExportCommand { get; }

    /// <summary>右上角「导入」按钮命令。</summary>
    public RelayCommand ImportCommand { get; }

    private static string? DefaultDirectory()
    {
        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        return Directory.Exists(desktop) ? desktop : null;
    }

    private void ExportWithDialog()
    {
        var dialog = new SaveFileDialog
        {
            Title = "导出 BD 配置",
            FileName = $"TorchlightBuild_BD_{DateTime.Now:yyyyMMdd_HHmmss}.json",
            Filter = "BD 配置文件 (*.json)|*.json|所有文件 (*.*)|*.*",
            DefaultExt = ".json",
            AddExtension = true,
            OverwritePrompt = true,
            InitialDirectory = DefaultDirectory(),
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            ExportToFile(dialog.FileName);
            MessageBox.Show(
                $"导出成功！\n\n已导出角色（英雄 / 等级 / 特性 / 追忆）、装备、技能、天赋配置到：\n{dialog.FileName}",
                "导出配置",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            MessageBox.Show($"导出失败：{ex.Message}", "导出配置", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ImportWithDialog()
    {
        var dialog = new OpenFileDialog
        {
            Title = "导入 BD 配置",
            Filter = "BD 配置文件 (*.json)|*.json|所有文件 (*.*)|*.*",
            DefaultExt = ".json",
            CheckFileExists = true,
            InitialDirectory = DefaultDirectory(),
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            string json = File.ReadAllText(dialog.FileName);
            // 先解析校验格式，再让用户确认清空原有数据（坏文件不影响当前配置）
            BuildDataSnapshot snapshot = BuildDataTransfer.Parse(json);
            MessageBoxResult confirm = MessageBox.Show(
                $"导入将先清空当前已配置的角色、装备、技能、天赋数据，再替换为所选文件中的配置。\n\n文件：{dialog.FileName}\n是否继续导入？",
                "导入确认（将清空原有数据）",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }

            BuildImportSummary summary = ImportSnapshot(snapshot);
            string warningText = summary.Warnings.Count > 0
                ? $"\n\n注意（{summary.Warnings.Count} 条跳过/提示）：\n" + string.Join("\n", summary.Warnings.Take(6))
                : string.Empty;
            MessageBox.Show(
                $"导入完成！原有角色、装备、技能、天赋配置已清空并替换。\n\n" +
                $"英雄：{summary.Hero.Name}（Lv.{summary.Level}）\n" +
                $"装备：装备库 {summary.LibraryEquipmentCount} 件，已穿戴 {summary.EquippedCount} 个槽位\n" +
                $"技能：已配置 {summary.SkillRowsWithMain} 行主技能\n" +
                $"天赋：已装配 {summary.TalentBoardCount} 块天赋板" + warningText,
                "导入配置",
                MessageBoxButton.OK,
                summary.Warnings.Count > 0 ? MessageBoxImage.Warning : MessageBoxImage.Information);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            MessageBox.Show($"导入失败：{ex.Message}", "导入配置", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    /// <summary>把当前角色、装备、技能、天赋配置导出写入指定 JSON 文件（供命令与自动化测试调用）。</summary>
    public void ExportToFile(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        string json = BuildDataTransfer.Serialize(_state);
        File.WriteAllText(filePath, json, new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    /// <summary>从指定 JSON 文件导入（先解析校验并原地清空四类数据后应用；格式错误抛异常且不修改当前状态）。</summary>
    public BuildImportSummary ImportFromFile(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        return ImportFromJson(File.ReadAllText(filePath));
    }

    /// <summary>从 JSON 文本导入：先 <see cref="BuildDataTransfer.Parse"/> 校验格式，通过后清空原有四类数据并应用。</summary>
    public BuildImportSummary ImportFromJson(string json)
    {
        BuildDataSnapshot snapshot = BuildDataTransfer.Parse(json);
        return ImportSnapshot(snapshot);
    }

    private BuildImportSummary ImportSnapshot(BuildDataSnapshot snapshot)
    {
        bool calculatorWasActive = CalculatorTab.IsSelected;
        // 导入期间暂停计算页自动重算，避免几十次状态通知触发几十次全量词缀计算
        _calculatorViewModel.SetTabActive(false);
        BuildImportSummary summary;
        try
        {
            summary = BuildDataTransfer.Import(_state, snapshot);
        }
        finally
        {
            _characterViewModel.ReloadFromState();
            _equipmentViewModel.ReloadFromState();
            _skillViewModel.ReloadFromState();
            _talentViewModel.ReloadFromState();
            _divinitySlatesViewModel.ReloadFromState();
            _pactSpiritViewModel.ReloadFromState();
            _calculatorViewModel.SetTabActive(calculatorWasActive);
        }

        return summary;
    }

    /// <summary>左侧按顺序排列的页签：角色、装备、技能、天赋、神格、契灵、追随者、配置项。</summary>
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
