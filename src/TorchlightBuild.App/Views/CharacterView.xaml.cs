using System.Windows.Controls;
using System.Windows.Input;

namespace TorchlightBuild.App.Views;

/// <summary>
/// 「角色」页：左侧 1/3 角色选择大图（点击头像区可切换 28 个英雄）+ 英雄特性选择；
/// 右侧 2/3 为「追忆选择」占位面板。
/// </summary>
public partial class CharacterView : UserControl
{
    public CharacterView()
    {
        InitializeComponent();
    }

    /// <summary>
    /// 弹层已展开时再次点击「更换角色」：直接收起并吃掉这次点击，
    /// 避免 StaysOpen=False 先关闭弹层、随后 ToggleButton 又被点成选中导致立刻重新展开。
    /// </summary>
    private void OnHeroPickerPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (HeroPopup.IsOpen)
        {
            HeroPopup.IsOpen = false;
            e.Handled = true;
        }
    }
}
