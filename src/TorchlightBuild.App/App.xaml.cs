using System.Windows;
using System.Windows.Controls;

namespace TorchlightBuild.App;

/// <summary>应用入口。</summary>
public partial class App : Application
{
    /// <summary>全局 ToolTip 悬浮多久后弹出（毫秒）；WPF 默认 1000。</summary>
    public const int ToolTipInitialShowDelayMs = 500;

    public App()
    {
        // WPF 的 ToolTipService.InitialShowDelay 是附加属性，弹出延迟取自「挂着 ToolTip 的元素」自身
        // （PopupControlService.BeginShowToolTip → GetInitialShowDelay(owner)），在 ToolTip 样式里设置无效。
        // 这里覆盖 FrameworkElement 上的元数据默认值，让所有未显式设置的提示统一为 500ms；
        // 局部显式写在元素上的值（如天赋页 180 / 200 / 250ms）仍优先生效。
        ToolTipService.InitialShowDelayProperty.OverrideMetadata(
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(ToolTipInitialShowDelayMs));
    }
}
