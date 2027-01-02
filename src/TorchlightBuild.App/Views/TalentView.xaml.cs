using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using TorchlightBuild.App.ViewModels;

namespace TorchlightBuild.App.Views;

/// <summary>
/// 「天赋」页：左侧「总览 + 4 个天赋板槽位」；
/// 右侧按当前槽位状态显示 —— 1 号槽位为 6 块「……之神」旗幡选择界面（每块下方 4 枚进阶板徽记），
/// 2 ~ 4 号槽位为 24 块进阶板选择界面，已选定后显示该天赋板的节点树（顶部「重选 / 清空」可清空当前槽位）。
/// 异度棱镜弹窗内提供棱镜搜索与校准词缀库搜索（中文输入法安全：TextChanged 推送，不做 Text 双向绑定）。
/// </summary>
public partial class TalentView : UserControl
{
    private TalentViewModel? _viewModel;

    public TalentView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.PrismConfig.PropertyChanged -= OnPrismConfigPropertyChanged;
        }

        _viewModel = DataContext as TalentViewModel;
        if (_viewModel is not null)
        {
            _viewModel.PrismConfig.PropertyChanged += OnPrismConfigPropertyChanged;
        }
    }

    /// <summary>棱镜弹窗 / 校准面板每次打开时把对应搜索框清空（ViewModel 侧也同步置空关键词）。</summary>
    private void OnPrismConfigPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_viewModel is null)
        {
            return;
        }

        if (e.PropertyName == nameof(PrismConfigViewModel.IsOpen) && _viewModel.PrismConfig.IsOpen
            && PrismQueryBox.Text.Length > 0)
        {
            PrismQueryBox.Text = string.Empty;
        }

        if (e.PropertyName == nameof(PrismConfigViewModel.IsCalibrating) && _viewModel.PrismConfig.IsCalibrating
            && CalibrationQueryBox.Text.Length > 0)
        {
            CalibrationQueryBox.Text = string.Empty;
        }
    }

    /// <summary>
    /// 棱镜搜索框：不能用 Text 双向绑定（WPF + 中文输入法组合期间会被回写打断），
    /// 改为 TextChanged 推送文本到 <see cref="PrismConfigViewModel.SetPrismQuery"/>。
    /// </summary>
    private void OnPrismQueryTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_viewModel is not null && _viewModel.PrismConfig.PrismQuery != PrismQueryBox.Text)
        {
            _viewModel.PrismConfig.SetPrismQuery(PrismQueryBox.Text);
        }
    }

    /// <summary>校准词缀库搜索框：同上，TextChanged 推送文本到 <see cref="PrismConfigViewModel.SetCalibrationQuery"/>。</summary>
    private void OnCalibrationQueryTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_viewModel is not null && _viewModel.PrismConfig.CalibrationQuery != CalibrationQueryBox.Text)
        {
            _viewModel.PrismConfig.SetCalibrationQuery(CalibrationQueryBox.Text);
        }
    }
}
