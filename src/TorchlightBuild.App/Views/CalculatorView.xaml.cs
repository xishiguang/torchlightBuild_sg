using System.Windows.Controls;

namespace TorchlightBuild.App.Views;

/// <summary>「计算」页：左半边词缀列表、右半边计算值占位面板，数据来自 <see cref="ViewModels.CalculatorViewModel"/>。</summary>
public partial class CalculatorView : UserControl
{
    public CalculatorView()
    {
        InitializeComponent();
    }
}
