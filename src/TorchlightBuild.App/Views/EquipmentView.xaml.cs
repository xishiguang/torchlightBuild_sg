using System.Windows.Controls;
using TorchlightBuild.App.ViewModels;

namespace TorchlightBuild.App.Views;

/// <summary>「装备」页：左侧已装备下拉框、中间装备库、右侧「新增打造装备」按钮。</summary>
public partial class EquipmentView : UserControl
{
    public EquipmentView()
    {
        InitializeComponent();
    }

    private void OnAffixPickerSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is TextBox box && DataContext is EquipmentViewModel vm)
        {
            vm.AffixEditor?.SetSearchQuery(box.Text);
        }
    }

    private void OnCraftBaseSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is TextBox box && DataContext is EquipmentViewModel vm)
        {
            vm.SetCraftBaseSearchInput(box.Text);
        }
    }

    private void OnCraftItemLevelTextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is TextBox box && DataContext is EquipmentViewModel vm)
        {
            vm.SetCraftItemLevelInput(box.Text);
        }
    }

    private void OnCraftItemLevelLostFocus(object sender, System.Windows.RoutedEventArgs e)
    {
        if (sender is TextBox box && DataContext is EquipmentViewModel vm)
        {
            box.Text = vm.CommitCraftItemLevelText();
        }
    }

    private void OnEditorItemLevelTextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is TextBox box && DataContext is EquipmentViewModel vm)
        {
            vm.AffixEditor?.SetItemLevelInput(box.Text);
        }
    }

    private void OnEditorItemLevelLostFocus(object sender, System.Windows.RoutedEventArgs e)
    {
        if (sender is TextBox box && DataContext is EquipmentViewModel vm && vm.AffixEditor is not null)
        {
            box.Text = vm.AffixEditor.CommitItemLevelText();
        }
    }
}
