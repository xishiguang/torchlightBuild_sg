using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using TorchlightBuild.App.ViewModels;

namespace TorchlightBuild.App.Views;

/// <summary>「计算」页：左半边词缀列表、右半边计算值占位面板，数据来自 <see cref="ViewModels.CalculatorViewModel"/>。</summary>
public partial class CalculatorView : UserControl
{
    public CalculatorView()
    {
        InitializeComponent();
    }

    private void OnHeroConfigInputLostFocus(object sender, RoutedEventArgs e)
    {
        if (DataContext is CalculatorViewModel vm)
        {
            vm.HeroTraitConfig.FormatInputTexts();
        }
    }

    /// <summary>
    /// 扩大英雄特性配置勾选框点击范围：点击所在行 / 卡片空白或文字标签时切换该区域内唯一的 CheckBox；
    /// 点击 CheckBox 本体、输入框、按钮等交互控件时保持原生行为，不重复切换。
    /// </summary>
    private void OnHeroConfigRowClick(object sender, MouseButtonEventArgs e)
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
