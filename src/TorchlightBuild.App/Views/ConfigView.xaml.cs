using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using TorchlightBuild.App.ViewModels;

namespace TorchlightBuild.App.Views;

public partial class ConfigView : UserControl
{
    public ConfigView()
    {
        InitializeComponent();
    }

    private void OnConfigInputLostFocus(object sender, RoutedEventArgs e)
    {
        if (DataContext is ConfigViewModel vm)
        {
            vm.FormatInputTexts();
        }
    }

    /// <summary>
    /// 扩大勾选框点击范围：点击所在行 / 卡片空白或文字标签（如「怪物被冰结」）时切换该区域内唯一的 CheckBox；
    /// 点击 CheckBox 本体、输入框、按钮等交互控件时保持原生行为，不重复切换。
    /// </summary>
    private void OnCheckBoxRowClick(object sender, MouseButtonEventArgs e)
    {
        if (e.Handled || sender is not FrameworkElement row) return;
        if (IsInsideInteractive(e.OriginalSource as DependencyObject)) return;

        CheckBox? checkBox = row.Tag as CheckBox ?? FindVisualChild<CheckBox>(row);
        if (checkBox is null || !checkBox.IsEnabled) return;

        checkBox.IsChecked = !(checkBox.IsChecked == true);
        e.Handled = true;
    }

    private static bool IsInsideInteractive(DependencyObject? source)
    {
        for (DependencyObject? d = source; d is not null; d = GetParent(d))
        {
            if (d is CheckBox or TextBoxBase or ButtonBase)
            {
                return true;
            }
        }

        return false;
    }

    private static DependencyObject? GetParent(DependencyObject d)
        => d is Visual or System.Windows.Media.Media3D.Visual3D
            ? VisualTreeHelper.GetParent(d)
            : LogicalTreeHelper.GetParent(d);

    private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
    {
        int count = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, i);
            if (child is T typed)
            {
                return typed;
            }

            if (FindVisualChild<T>(child) is { } nested)
            {
                return nested;
            }
        }

        return null;
    }
}
