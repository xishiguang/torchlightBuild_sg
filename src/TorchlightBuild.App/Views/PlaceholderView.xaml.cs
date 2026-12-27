using System.Windows.Controls;

namespace TorchlightBuild.App.Views;

/// <summary>
/// 占位面板视图：除已实现的页面外，契灵 / 追随者等占位页签共用，
/// 具体文案来自各自 ViewModel（<see cref="ViewModels.PlaceholderTabViewModel"/>）。
/// </summary>
public partial class PlaceholderView : UserControl
{
    public PlaceholderView()
    {
        InitializeComponent();
    }
}
