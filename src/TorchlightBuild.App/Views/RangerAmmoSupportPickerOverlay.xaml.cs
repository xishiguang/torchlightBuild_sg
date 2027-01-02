using System.Windows.Controls;
using TorchlightBuild.App.ViewModels;

namespace TorchlightBuild.App.Views;

/// <summary>枪1 特殊弹药辅助槽的辅助选择弹窗 + 专属辅助配置弹窗（交互与技能页一致，候选库不同）。</summary>
public partial class RangerAmmoSupportPickerOverlay : UserControl
{
    public RangerAmmoSupportPickerOverlay()
    {
        InitializeComponent();
    }

    private void OnPickerQueryTextChanged(object sender, TextChangedEventArgs e)
    {
        if (DataContext is RangerAmmoSupportPickerViewModel picker
            && sender is TextBox box)
        {
            picker.Query = box.Text;
        }
    }
}
