using System.Windows;
using System.Windows.Controls;
using TorchlightBuild.App.ViewModels;

namespace TorchlightBuild.App.Views;

/// <summary>「装备」页：左侧已装备下拉框、中间装备库、右侧「新增打造装备」与「新增传奇装备」按钮。</summary>
public partial class EquipmentView : UserControl
{
    public EquipmentView()
    {
        InitializeComponent();
    }

    private void OnRemarkDialogIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is true)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                RemarkInputBox.Focus();
                RemarkInputBox.SelectAll();
            }));
        }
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

    private void OnStitchSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is TextBox box && DataContext is EquipmentViewModel vm)
        {
            vm.AffixEditor?.SetStitchSearchQuery(box.Text);
        }
    }

    private void OnLegendarySearchTextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is TextBox box && DataContext is EquipmentViewModel vm)
        {
            vm.SetLegendarySearchInput(box.Text);
        }
    }
}
