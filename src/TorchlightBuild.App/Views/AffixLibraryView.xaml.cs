using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using TorchlightBuild.App.ViewModels;

namespace TorchlightBuild.App.Views;

/// <summary>「词缀库」页：只读展示词缀库中登记的全部词缀并支持搜索，数据来自 <see cref="ViewModels.AffixLibraryViewModel"/>。</summary>
public partial class AffixLibraryView : UserControl
{
    /// <summary>搜索输入防抖间隔：连续输入（含中文输入法组合）时合并为一次过滤，避免每敲一个字都重建整张列表。</summary>
    private static readonly TimeSpan QueryDebounce = TimeSpan.FromMilliseconds(120);

    private readonly DispatcherTimer _queryTimer;

    public AffixLibraryView()
    {
        InitializeComponent();
        _queryTimer = new DispatcherTimer { Interval = QueryDebounce };
        _queryTimer.Tick += OnQueryTimerTick;
        DataContextChanged += OnDataContextChanged;
        Unloaded += OnUnloaded;
    }

    /// <summary>
    /// 搜索框文本变化时把内容推给 <see cref="AffixLibraryViewModel.Query"/>（120ms 防抖）。
    /// 不使用 <c>Text</c> 双向绑定，避免中文输入法组合期间被绑定回写打断（见 AGENTS.md 第 9 节中文输入法硬性规则）。
    /// </summary>
    private void OnQueryTextChanged(object sender, TextChangedEventArgs e)
    {
        _queryTimer.Stop();
        _queryTimer.Start();
    }

    private void OnQueryTimerTick(object? sender, EventArgs e)
    {
        _queryTimer.Stop();
        PushQuery();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        // 切换页签时把还没落地的输入立刻生效，避免丢失刚输入的关键词
        if (_queryTimer.IsEnabled)
        {
            _queryTimer.Stop();
            PushQuery();
        }
    }

    private void PushQuery()
    {
        if (DataContext is AffixLibraryViewModel viewModel && viewModel.Query != QueryBox.Text)
        {
            viewModel.Query = QueryBox.Text;
        }
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is AffixLibraryViewModel oldViewModel)
        {
            oldViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        if (e.NewValue is AffixLibraryViewModel newViewModel)
        {
            newViewModel.PropertyChanged += OnViewModelPropertyChanged;
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(AffixLibraryViewModel.Rows))
        {
            return;
        }

        // 搜索条件变化后回到列表顶部（虚拟化列表只需滚动到第 0 项；等绑定把新列表交给 ListBox 后再滚）
        Dispatcher.BeginInvoke(new Action(ScrollToTop), DispatcherPriority.Background);
    }

    private void ScrollToTop()
    {
        if (RowsList.Items.Count > 0)
        {
            RowsList.ScrollIntoView(RowsList.Items[0]);
        }
    }
}
