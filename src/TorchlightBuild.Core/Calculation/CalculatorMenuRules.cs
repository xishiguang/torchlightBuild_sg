using TorchlightBuild.Core.Skills;
using TorchlightBuild.Core.Talents;

namespace TorchlightBuild.Core.Calculation;

/// <summary>计算页左侧菜单（分类）标识，与 <c>docs/计算页设计.md</c> 的 22 个菜单及「贯注」菜单对应；<see cref="Buff"/> 为增益计算模式专用菜单。</summary>
public enum CalculatorMenu
{
    /// <summary>核心。</summary>
    Core = 0,

    /// <summary>攻击。</summary>
    Attack,

    /// <summary>法术。</summary>
    Spell,

    /// <summary>持续。</summary>
    Dot,

    /// <summary>生存。</summary>
    Survival,

    /// <summary>生存状态。</summary>
    SurvivalState,

    /// <summary>其他。</summary>
    Other,

    /// <summary>法术迸发。</summary>
    SpellBurst,

    /// <summary>纠缠。</summary>
    Tangle,

    /// <summary>连携（仅所选技能带「连携」标签时显示）。</summary>
    Combo,

    /// <summary>恶化。</summary>
    Deterioration,

    /// <summary>连续攻击。</summary>
    Multistrike,

    /// <summary>伤害异常。</summary>
    Ailment,

    /// <summary>地面。</summary>
    Ground,

    /// <summary>投射物。</summary>
    Projectile,

    /// <summary>战吼。</summary>
    Warcry,

    /// <summary>光环&amp;魔灵。</summary>
    AuraMagus,

    /// <summary>灵药。</summary>
    Elixir,

    /// <summary>冰结&amp;麻痹。</summary>
    FrostParalysis,

    /// <summary>召唤物。</summary>
    Summon,

    /// <summary>魔灵。</summary>
    Magus,

    /// <summary>免疫。</summary>
    Immune,

    /// <summary>增益（仅增益计算模式显示）。</summary>
    Buff,

    /// <summary>贯注（仅所选技能为贯注技能时显示）。</summary>
    Focus,
}

/// <summary>
/// 计算页菜单显隐上下文（2027-01-01 用户口径，见 <c>docs/计算页设计.md</c>「菜单显示条件」）：
/// 由所选技能标签、计算模式、法术技能模式及两项派生数值（恶化几率、连续攻击几率）构成。
/// </summary>
public readonly record struct CalculatorMenuContext(
    bool IsAttackSkill,
    bool IsSpellSkill,
    bool IsProjectileSkill,
    bool IsGroundSkill,
    bool IsSummonSkill,
    bool IsMagusSkill,
    bool HasWarcrySkill,
    DamageCalcMode CalcMode,
    SpellSkillMode SpellSkillMode,
    bool HasDeteriorationChance,
    bool HasMultistrikeChance,
    bool IsComboSkill = false,
    bool IsFocusSkill = false);

/// <summary>
/// 计算页菜单显示条件（纯规则，界面只做绑定）：
/// <list type="bullet">
///   <item>永远显示：核心 / 生存 / 生存状态 / 其他 / 光环&amp;魔灵 / 灵药 / 冰结&amp;麻痹 / 免疫（增益模式下仅显示「增益」菜单，由界面另行处理）。</item>
///   <item>攻击：仅攻击技能且计算模式为直击。</item>
///   <item>法术：仅法术技能（主动且标签含「法术」）且计算模式为直击。</item>
///   <item>持续：仅计算模式为持续。</item>
///   <item>法术迸发：仅法术技能模式为迸发；纠缠：仅法术技能模式为纠缠；连携：仅所选技能带「连携」标签。</item>
///   <item>恶化：仅计算模式为直击且恶化几率不为 0%。</item>
///   <item>连续攻击：仅攻击技能且连续攻击几率不为 0。</item>
///   <item>伤害异常：仅计算模式为直击或持续。</item>
///   <item>地面：仅所选技能带「地面」标签。</item>
///   <item>投射物：仅所选技能带「投射物」标签。</item>
///   <item>战吼：仅玩家技能（主动 / 被动技能栏）中存在带「战吼」标签的技能。</item>
///   <item>召唤物：仅所选技能带「召唤」标签；魔灵：仅所选技能带「魔灵」标签。</item>
///   <item>贯注：仅所选技能为贯注被动技能（带「贯注」标签，见 <see cref="TalentUnlockRules.IsFocusSkill"/>）时显示，增益计算模式下也与「增益」并列显示。</item>
/// </list>
/// </summary>
public static class CalculatorMenuRules
{
    /// <summary>按技能与当前状态生成菜单显隐上下文（技能标签判定与计算页其它位置保持一致）。</summary>
    public static CalculatorMenuContext CreateContext(
        Skill? skill,
        DamageCalcMode calcMode,
        SpellSkillMode spellSkillMode,
        bool hasDeteriorationChance,
        bool hasMultistrikeChance,
        bool hasWarcrySkill)
        => new(
            IsAttackSkill: skill is not null && OutputRowVisibility.IsAttackSkill(skill),
            IsSpellSkill: SkillModeRules.IsSpellSkill(skill),
            IsProjectileSkill: skill is not null && skill.HasTag("投射物"),
            IsGroundSkill: skill is not null && skill.HasTag("地面"),
            IsSummonSkill: skill is not null && skill.HasTag("召唤"),
            IsMagusSkill: SkillCalcModeRules.IsMagus(skill),
            HasWarcrySkill: hasWarcrySkill,
            CalcMode: calcMode,
            SpellSkillMode: spellSkillMode,
            HasDeteriorationChance: hasDeteriorationChance,
            HasMultistrikeChance: hasMultistrikeChance,
            IsComboSkill: SkillModeRules.IsComboSkill(skill),
            IsFocusSkill: TalentUnlockRules.IsFocusSkill(skill));

    /// <summary>指定菜单在当前上下文下是否显示。</summary>
    public static bool IsVisible(CalculatorMenu menu, CalculatorMenuContext context) => menu switch
    {
        CalculatorMenu.Core
            or CalculatorMenu.Survival
            or CalculatorMenu.SurvivalState
            or CalculatorMenu.Other
            or CalculatorMenu.AuraMagus
            or CalculatorMenu.Elixir
            or CalculatorMenu.FrostParalysis
            or CalculatorMenu.Immune
            or CalculatorMenu.Buff => true,
        CalculatorMenu.Attack => context.IsAttackSkill && context.CalcMode == DamageCalcMode.Hit,
        CalculatorMenu.Spell => context.IsSpellSkill && context.CalcMode == DamageCalcMode.Hit,
        CalculatorMenu.Dot => context.CalcMode == DamageCalcMode.Dot,
        CalculatorMenu.SpellBurst => context.SpellSkillMode == SpellSkillMode.Burst,
        CalculatorMenu.Tangle => context.SpellSkillMode == SpellSkillMode.Tangle,
        CalculatorMenu.Combo => context.IsComboSkill,
        CalculatorMenu.Deterioration => context.CalcMode == DamageCalcMode.Hit && context.HasDeteriorationChance,
        CalculatorMenu.Multistrike => context.IsAttackSkill && context.HasMultistrikeChance,
        CalculatorMenu.Ailment => context.CalcMode is DamageCalcMode.Hit or DamageCalcMode.Dot,
        CalculatorMenu.Ground => context.IsGroundSkill,
        CalculatorMenu.Projectile => context.IsProjectileSkill,
        CalculatorMenu.Warcry => context.HasWarcrySkill,
        CalculatorMenu.Summon => context.IsSummonSkill,
        CalculatorMenu.Magus => context.IsMagusSkill,
        CalculatorMenu.Focus => context.IsFocusSkill,
        _ => true,
    };

    /// <summary>返回当前上下文下应显示的菜单集合（正常计算模式，不含增益菜单）。</summary>
    public static IReadOnlyList<CalculatorMenu> VisibleMenus(CalculatorMenuContext context)
    {
        CalculatorMenu[] all =
        {
            CalculatorMenu.Core, CalculatorMenu.Focus, CalculatorMenu.Attack, CalculatorMenu.Spell, CalculatorMenu.Dot,
            CalculatorMenu.Survival, CalculatorMenu.SurvivalState, CalculatorMenu.Other,
            CalculatorMenu.SpellBurst, CalculatorMenu.Tangle, CalculatorMenu.Combo, CalculatorMenu.Deterioration,
            CalculatorMenu.Multistrike, CalculatorMenu.Ailment, CalculatorMenu.Ground,
            CalculatorMenu.Projectile, CalculatorMenu.Warcry, CalculatorMenu.AuraMagus,
            CalculatorMenu.Elixir, CalculatorMenu.FrostParalysis, CalculatorMenu.Summon,
            CalculatorMenu.Magus, CalculatorMenu.Immune,
        };
        var visible = new List<CalculatorMenu>(all.Length);
        foreach (CalculatorMenu menu in all)
        {
            if (IsVisible(menu, context))
            {
                visible.Add(menu);
            }
        }

        return visible;
    }
}
