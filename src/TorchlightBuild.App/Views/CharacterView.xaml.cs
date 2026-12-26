using System.Windows.Controls;

namespace TorchlightBuild.App.Views;

/// <summary>
/// 「角色」页：左侧 1/3 为角色大图（整张图可点击，弹出选择角色弹窗，支持按名称搜索）；
/// 右侧 2/3 上下 1 : 2 —— 上 1/3 为追忆选择（0 ~ 3 四个槽位），下 2/3 为英雄特性选择。
/// </summary>
public partial class CharacterView : UserControl
{
    public CharacterView()
    {
        InitializeComponent();
    }
}
