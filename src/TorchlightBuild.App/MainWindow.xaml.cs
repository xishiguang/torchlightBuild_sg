using System.Windows;
using TorchlightBuild.App.ViewModels;

namespace TorchlightBuild.App;

/// <summary>主窗口：仅负责挂载 <see cref="MainViewModel"/>，界面逻辑全部在 XAML 绑定中完成。</summary>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContext = new MainViewModel();
    }
}
