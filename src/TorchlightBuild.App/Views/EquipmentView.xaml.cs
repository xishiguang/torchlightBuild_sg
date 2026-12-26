using System.Windows.Controls;

namespace TorchlightBuild.App.Views;

/// <summary>「装备」页：左侧已装备下拉框、中间装备库、右侧装备新增（物品库 + 新增按钮）。</summary>
public partial class EquipmentView : UserControl
{
    public EquipmentView()
    {
        InitializeComponent();
    }

    private void OnAffixPickerSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is TextBox box && DataContext is TorchlightBuild.App.ViewModels.EquipmentViewModel vm)
        {
            vm.AffixEditor?.SetSearchQuery(box.Text);
        }
    }
}
