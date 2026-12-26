using System.Windows.Controls;

namespace TorchlightBuild.App.Views;

/// <summary>
/// 「天赋」页：左侧「总览 + 4 个天赋板槽位 + 新神的造像」；
/// 右侧按当前槽位状态显示 —— 1 号槽位为 6 块「……之神」旗幡选择界面（每块下方 4 枚进阶板徽记），
/// 2 ~ 4 号槽位为 24 块进阶板选择界面，已选定后显示该天赋板的节点树（顶部「重选 / 清空」可清空当前槽位）。
/// </summary>
public partial class TalentView : UserControl
{
    public TalentView()
    {
        InitializeComponent();
    }
}
