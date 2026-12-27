using System.Windows.Controls;
using TorchlightBuild.App.ViewModels;

namespace TorchlightBuild.App.Views;

public partial class ConfigView : UserControl
{
    public ConfigView()
    {
        InitializeComponent();
    }

    private void OnConfigInputLostFocus(object sender, System.Windows.RoutedEventArgs e)
    {
        if (DataContext is ConfigViewModel vm)
        {
            vm.FormatInputTexts();
        }
    }
}
