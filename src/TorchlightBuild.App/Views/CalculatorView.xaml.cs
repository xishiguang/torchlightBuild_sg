using System.Windows.Controls;

namespace TorchlightBuild.App.Views;

/// <summary>「计算」页：只读展示其他页签物品的词缀列表，数据来自 <see cref="ViewModels.CalculatorViewModel"/>。</summary>
public partial class CalculatorView : UserControl
{
    public CalculatorView()
    {
        InitializeComponent();
    }
}
