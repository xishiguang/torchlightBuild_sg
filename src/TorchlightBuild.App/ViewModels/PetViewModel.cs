namespace TorchlightBuild.App.ViewModels;

/// <summary>「宠物」页（占位）：后续承载契灵选择、技能与加成汇总。</summary>
public sealed class PetViewModel : PlaceholderTabViewModel
{
    public PetViewModel()
        : base(
            title: "宠物",
            tagline: "规划为契灵（宠物）的配置：选择出战契灵与技能，把其提供的增益与伤害计入结果。",
            glyph: "宠",
            footerNote: "该页目前为占位面板，尚未接入任何数据与计算；下方为规划中的模块划分。",
            new PlannedModule("契灵列表", "契灵图鉴、稀有度与出战位选择。"),
            new PlannedModule("契灵技能", "主动 / 被动技能的等级与效果录入。"),
            new PlannedModule("增益与光环", "契灵提供的属性增益、增伤与防御效果。"),
            new PlannedModule("加成汇总", "把出战契灵的加成注入计算层。"))
    {
    }
}
