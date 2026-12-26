namespace TorchlightBuild.App.ViewModels;

/// <summary>「装备」页（占位）：后续承载装备槽、传奇装备与词缀，把加成汇入 BuildState。</summary>
public sealed class EquipmentViewModel : PlaceholderTabViewModel
{
    public EquipmentViewModel()
        : base(
            title: "装备",
            tagline: "规划为 BD 的装备来源：选择装备与词缀，把生命、护盾、护甲、抗性及伤害词缀汇总进计算。",
            glyph: "装",
            footerNote: "该页目前为占位面板，尚未接入任何数据与计算；下方为规划中的模块划分。",
            new PlannedModule("装备槽位", "武器、副手、防具与饰品的槽位管理，展示当前穿戴总览。"),
            new PlannedModule("传奇装备库", "按部位检索传奇装备，记录其专属特效与可参与计算的词条。"),
            new PlannedModule("词缀与基底", "随机词缀、基底属性与数值区间的录入和筛选。"),
            new PlannedModule("加成汇总", "把装备提供的属性、增伤、防御词缀汇总后注入计算层。"))
    {
    }
}
