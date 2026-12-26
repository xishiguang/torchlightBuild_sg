using System.Windows;
using System.Windows.Controls;
using TorchlightBuild.App.ViewModels;

namespace TorchlightBuild.App.Views;

/// <summary>「计算」页：指标卡 + 明细列表。数据全部来自 <see cref="CalculatorViewModel"/> 的绑定。</summary>
public partial class CalculatorView : UserControl
{
    public CalculatorView()
    {
        InitializeComponent();
    }

    private void OnRecalculateClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is CalculatorViewModel viewModel)
        {
            viewModel.Recalculate();
        }
    }
}
