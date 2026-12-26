using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TorchlightBuild.App.ViewModels;

namespace TorchlightBuild.App.Views;

/// <summary>
/// 「技能」页：主动 5 行 + 被动 4 行。左侧六边形点击选主动 / 被动技能，右侧辅助槽点击选辅助技能。
/// </summary>
public partial class SkillView : UserControl
{
    private SkillViewModel? _viewModel;

    public SkillView()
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

        _viewModel = DataContext as SkillViewModel;
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        }
    }

    /// <summary>弹窗每次打开时清空搜索框（ViewModel 在打开前已把 <c>PickerQuery</c> 置空）。</summary>
    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SkillViewModel.IsPickerOpen) && _viewModel?.IsPickerOpen == true)
        {
            PickerQueryBox.Text = string.Empty;
        }
    }

    /// <summary>
    /// 搜索框文本变化时把内容同步回 <see cref="SkillViewModel.PickerQuery"/>。
    /// <para>
    /// 与角色页搜索框同样不使用双向 Text 绑定：中文输入法组合期间双向绑定会回写 / 回读 Text，打断输入法组合，
    /// 改为 TextChanged 事件推送，输入法组合由 TextBox 原生处理（见 AGENTS.md「中文输入法硬性规则」）。
    /// </para>
    /// </summary>
    private void OnPickerQueryTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_viewModel is not null && _viewModel.PickerQuery != PickerQueryBox.Text)
        {
            _viewModel.PickerQuery = PickerQueryBox.Text;
        }
    }

    /// <summary>右键主技能六边形：快速清空该主技能，并连带清空该行全部辅助技能。</summary>
    private void OnMainSkillSlotRightClick(object sender, MouseButtonEventArgs e)
    {
        SkillViewModel? vm = _viewModel ?? DataContext as SkillViewModel;
        if (vm is not null && sender is Button { DataContext: SkillSlotRowViewModel row })
        {
            vm.ClearMainSkillSlot(row);
        }

        e.Handled = true;
    }

    /// <summary>右键辅助技能槽：只清空该辅助技能槽。</summary>
    private void OnSupportSlotRightClick(object sender, MouseButtonEventArgs e)
    {
        SkillViewModel? vm = _viewModel ?? DataContext as SkillViewModel;
        if (vm is not null && sender is Button { DataContext: SkillNodeViewModel node })
        {
            vm.ClearSupportSlot(node);
        }

        e.Handled = true;
    }
}
