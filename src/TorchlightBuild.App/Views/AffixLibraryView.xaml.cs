using System.Windows.Controls;
using TorchlightBuild.App.ViewModels;

namespace TorchlightBuild.App.Views;

/// <summary>「词缀库」页：只读展示词缀库中登记的全部词缀并支持搜索，数据来自 <see cref="ViewModels.AffixLibraryViewModel"/>。</summary>
public partial class AffixLibraryView : UserControl
{
    public AffixLibraryView()
    {
        InitializeComponent();
    }

    /// <summary>
    /// 搜索框文本变化时把内容推给 <see cref="AffixLibraryViewModel.Query"/>。
    /// 不使用 <c>Text</c> 双向绑定，避免中文输入法组合期间被绑定回写打断（见 AGENTS.md 第 9 节中文输入法硬性规则）。
    /// </summary>
    private void OnQueryTextChanged(object sender, TextChangedEventArgs e)
    {
        if (DataContext is AffixLibraryViewModel viewModel && viewModel.Query != QueryBox.Text)
        {
            viewModel.Query = QueryBox.Text;
        }
    }
}
