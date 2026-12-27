namespace TorchlightBuild.App.ViewModels;

/// <summary>「契灵」页（占位）：后续承载契灵图鉴、出战位、技能与加成汇总（Torchlight: Infinite 的 Pactspirit）。</summary>
public sealed class PactSpiritViewModel : PlaceholderTabViewModel
{
    public PactSpiritViewModel()
        : base(
            title: "契灵",
            tagline: "规划为契灵（Pactspirit）的配置：选择出战契灵与技能，把其提供的增益与伤害计入结果。",
            glyph: "契",
            footerNote: "该页目前为契灵占位面板，尚未接入契灵图鉴、技能与计算；下方为规划中的模块划分。",
            new PlannedModule("契灵列表", "契灵图鉴、稀有度与出战位选择。"),
            new PlannedModule("契灵技能", "主动 / 被动技能的等级与效果录入。"),
            new PlannedModule("增益与光环", "契灵提供的属性增益、增伤与防御效果。"),
            new PlannedModule("加成汇总", "把出战契灵的加成注入计算层。"))
    {
    }
}
