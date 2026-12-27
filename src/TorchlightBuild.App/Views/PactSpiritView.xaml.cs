using System.Windows.Controls;
using TorchlightBuild.App.ViewModels;

namespace TorchlightBuild.App.Views;

/// <summary>「契灵」页视图：战斗契灵配置、游戏内三区域契约盘、命运与未定宿命、掉落契灵数据。</summary>
public partial class PactSpiritView : UserControl
{
    public PactSpiritView()
    {
        InitializeComponent();
    }

    private PactSpiritViewModel? ViewModel => DataContext as PactSpiritViewModel;
}
