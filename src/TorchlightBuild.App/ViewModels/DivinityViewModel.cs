namespace TorchlightBuild.App.ViewModels;

/// <summary>「神格」页（占位）：后续承载神格石板 / 插槽与词缀组合。</summary>
public sealed class DivinityViewModel : PlaceholderTabViewModel
{
    public DivinityViewModel()
        : base(
            title: "神格",
            tagline: "规划为神格系统的模拟：配置石板与插槽、录入词缀，并把神格提供的加成汇总进计算。",
            glyph: "格",
            footerNote: "该页目前为占位面板，尚未接入任何数据与计算；下方为规划中的模块划分。",
            new PlannedModule("神格石板", "石板与插槽的配置界面，展示已镶嵌内容。"),
            new PlannedModule("石板词缀池", "词缀条目、数值区间与生效条件的维护。"),
            new PlannedModule("神性效果", "石板组合带来的特殊效果与关键词说明。"),
            new PlannedModule("组合加成", "把神格提供的属性与乘区注入计算层。"))
    {
    }
}
