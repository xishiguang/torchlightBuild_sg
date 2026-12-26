namespace TorchlightBuild.App.ViewModels;

/// <summary>「追随者」页（占位）：后续承载追随者选择、技能与加成汇总。</summary>
public sealed class FollowerViewModel : PlaceholderTabViewModel
{
    public FollowerViewModel()
        : base(
            title: "追随者",
            tagline: "规划为追随者系统的配置：选择追随者、配置其技能与装备，并把提供的增益计入角色面板。",
            glyph: "随",
            footerNote: "该页目前为占位面板，尚未接入任何数据与计算；下方为规划中的模块划分。",
            new PlannedModule("追随者选择", "可用追随者列表、定位与出战配置。"),
            new PlannedModule("技能与天赋", "追随者技能等级、效果与加点录入。"),
            new PlannedModule("追随者装备", "追随者专属装备与词缀配置。"),
            new PlannedModule("加成汇总", "把追随者提供的增益注入计算层。"))
    {
    }
}
