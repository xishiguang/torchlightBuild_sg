using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using TorchlightBuild.App.ViewModels;

namespace TorchlightBuild.App.Views;

/// <summary>
/// 「角色」页：左侧 1/3 为角色大图（整张图可点击，弹出选择角色弹窗，支持按名称搜索）；
/// 右侧 2/3 上下 1 : 2 —— 上 1/3 为追忆选择（0 ~ 3 四个槽位），下 2/3 为英雄特性选择。
/// </summary>
public partial class CharacterView : UserControl
{
    private CharacterViewModel? _viewModel;

    public CharacterView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _viewModel = DataContext as CharacterViewModel;
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        }
    }

    /// <summary>弹窗每次打开时清空搜索框（ViewModel 在打开前已把 <c>HeroQuery</c> 置空）。</summary>
    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CharacterViewModel.IsHeroPickerOpen) && _viewModel?.IsHeroPickerOpen == true)
        {
            HeroQueryBox.Text = string.Empty;
        }
    }

    /// <summary>
    /// 搜索框文本变化时把内容同步回 <see cref="CharacterViewModel.HeroQuery"/>。
    /// <para>
    /// 这里不能用 <c>Text="{Binding HeroQuery, UpdateSourceTrigger=PropertyChanged}"</c> 双向绑定：
    /// 中文输入法组合期间，双向绑定会在提交部分字符时把 Text 回写 / 回读，打断输入法组合（WPF + 微软拼音已知问题），
    /// 表现为无法输入中文或已输入的中文被吞掉。改为 TextChanged 事件推送、无 Text 绑定，
    /// 输入法组合完全由 TextBox 原生处理，只在字符真正提交后才触发过滤。
    /// </para>
    /// </summary>
    private void OnHeroQueryTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_viewModel is not null && _viewModel.HeroQuery != HeroQueryBox.Text)
        {
            _viewModel.HeroQuery = HeroQueryBox.Text;
        }
    }
}
