using System.Windows.Controls;

namespace TorchlightBuild.App.Views;

/// <summary>
/// 「天赋」页：左侧天赋板列表（总览 + 知识之神 / 魔导师 / 巫妖 / 督军 + 新神的造像），
/// 右侧顶部为英雄头像、已加点数徽章与「重选 / 清空」，下方为 0~18 横向刻度与节点树（Viewbox 等比缩放）。
/// </summary>
public partial class TalentView : UserControl
{
    public TalentView()
    {
        InitializeComponent();
    }
}
