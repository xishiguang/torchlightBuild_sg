using System.Windows.Controls;

namespace TorchlightBuild.App.Views;

/// <summary>
/// 占位面板视图：装备 / 天赋 / 神格 / 宠物 / 追随者 五个页签共用，
/// 具体文案来自各自 ViewModel（<see cref="ViewModels.PlaceholderTabViewModel"/>）。
/// </summary>
public partial class PlaceholderView : UserControl
{
    public PlaceholderView()
    {
        InitializeComponent();
    }
}
