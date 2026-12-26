namespace TorchlightBuild.App.ViewModels;

/// <summary>「天赋」页（占位）：后续承载天赋树加点与节点效果汇总。</summary>
public sealed class TalentViewModel : PlaceholderTabViewModel
{
    public TalentViewModel()
        : base(
            title: "天赋",
            tagline: "规划为天赋树的加点模拟：勾选节点、统计已投入点数，并把节点效果折算为属性与乘区。",
            glyph: "赋",
            footerNote: "该页目前为占位面板，尚未接入任何数据与计算；下方为规划中的模块划分。",
            new PlannedModule("天赋树画布", "可缩放、可拖拽的天赋树视图，展示节点连线与点亮状态。"),
            new PlannedModule("节点效果库", "每个节点的效果文本、关键词与可计算数值。"),
            new PlannedModule("加点方案", "天赋点分配、剩余点数校验与方案保存 / 导入。"),
            new PlannedModule("联动加成", "把天赋提供的属性、增伤、防御效果注入计算层。"))
    {
    }
}
