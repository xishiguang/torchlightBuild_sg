using System.Windows.Controls;

namespace TorchlightBuild.App.Views;

/// <summary>「词缀库」页：只读展示词缀库中登记的全部词缀并支持搜索，数据来自 <see cref="ViewModels.AffixLibraryViewModel"/>。</summary>
public partial class AffixLibraryView : UserControl
{
    public AffixLibraryView()
    {
        InitializeComponent();
    }
}
