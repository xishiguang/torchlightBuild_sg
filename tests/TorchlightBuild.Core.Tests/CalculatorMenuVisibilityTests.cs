using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 计算页菜单显示条件（2027-01-01 用户口径，docs/计算页设计.md「菜单显示条件」）：
/// 核心 / 生存 / 生存状态 / 其他 / 光环&amp;魔灵 / 灵药 / 冰结&amp;麻痹 / 免疫 永远显示；
/// 攻击 / 法术 / 持续 / 法术迸发 / 纠缠 / 连携 / 恶化 / 连续攻击 / 伤害异常 / 地面 / 投射物 / 战吼 / 召唤物 / 魔灵 按技能与模式显示。
/// </summary>
public class CalculatorMenuVisibilityTests
{
    private static readonly CalculatorMenu[] DocOrder =
    {
        CalculatorMenu.Core, CalculatorMenu.Attack, CalculatorMenu.Spell, CalculatorMenu.Dot,
        CalculatorMenu.Survival, CalculatorMenu.SurvivalState, CalculatorMenu.Other,
        CalculatorMenu.SpellBurst, CalculatorMenu.Tangle, CalculatorMenu.Combo, CalculatorMenu.Deterioration,
        CalculatorMenu.Multistrike, CalculatorMenu.Ailment, CalculatorMenu.Ground,
        CalculatorMenu.Projectile, CalculatorMenu.Warcry, CalculatorMenu.AuraMagus,
        CalculatorMenu.Elixir, CalculatorMenu.FrostParalysis, CalculatorMenu.Summon,
        CalculatorMenu.Magus, CalculatorMenu.Immune, CalculatorMenu.Focus,
    };

    private static Skill SkillOf(string id)
        => SkillDatabase.Default.Find(id) ?? throw new InvalidOperationException($"技能不存在：{id}");

    private static CalculatorMenuContext Context(
        Skill? skill = null,
        DamageCalcMode mode = DamageCalcMode.Hit,
        SpellSkillMode spellMode = SpellSkillMode.Normal,
        bool deterioration = false,
        bool multistrike = false,
        bool warcry = false)
        => CalculatorMenuRules.CreateContext(skill, mode, spellMode, deterioration, multistrike, warcry);

    [Fact]
    public void AlwaysVisibleMenus_ShowInEveryScenario()
    {
        CalculatorMenu[] always =
        {
            CalculatorMenu.Core, CalculatorMenu.Survival, CalculatorMenu.SurvivalState, CalculatorMenu.Other,
            CalculatorMenu.AuraMagus, CalculatorMenu.Elixir, CalculatorMenu.FrostParalysis, CalculatorMenu.Immune,
        };
        var contexts = new[]
        {
            Context(),
            Context(SkillOf("Chromatic_Shot"), DamageCalcMode.Hit, SpellSkillMode.Burst, deterioration: true, multistrike: true, warcry: true),
            Context(SkillOf("Leap_Attack"), DamageCalcMode.Dot, deterioration: true, multistrike: true, warcry: true),
            Context(SkillOf("Summon_Machine_Guard"), DamageCalcMode.Summon, warcry: true),
            Context(SkillOf("Summon_Fire_Magus"), DamageCalcMode.Summon, warcry: true),
            Context(SkillOf("Frost_Terra"), DamageCalcMode.Dot),
        };

        foreach (CalculatorMenuContext ctx in contexts)
        {
            foreach (CalculatorMenu menu in always)
            {
                Assert.True(CalculatorMenuRules.IsVisible(menu, ctx), $"{menu} 应永远显示");
            }
        }
    }

    [Fact]
    public void NoSkill_HitMode_ShowsOnlyAlwaysMenusPlusAilment()
    {
        IReadOnlyList<CalculatorMenu> visible = CalculatorMenuRules.VisibleMenus(Context());

        Assert.Equal(
            new[]
            {
                CalculatorMenu.Core, CalculatorMenu.Survival, CalculatorMenu.SurvivalState, CalculatorMenu.Other,
                CalculatorMenu.Ailment, CalculatorMenu.AuraMagus, CalculatorMenu.Elixir, CalculatorMenu.FrostParalysis,
                CalculatorMenu.Immune,
            },
            visible);
    }

    [Fact]
    public void NoSkill_SummonMode_HidesAilment()
    {
        CalculatorMenuContext ctx = Context(mode: DamageCalcMode.Summon);

        Assert.True(CalculatorMenuRules.IsVisible(CalculatorMenu.Core, ctx));
        Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.Ailment, ctx));
        Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.Attack, ctx));
        Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.Spell, ctx));
        Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.Dot, ctx));
    }

    [Fact]
    public void SpellSkill_HitMode_ShowsSpellAndProjectile_HidesAttack()
    {
        // 五彩魔矢：主动法术 + 投射物
        CalculatorMenuContext ctx = Context(SkillOf("Chromatic_Shot"), DamageCalcMode.Hit);

        Assert.True(CalculatorMenuRules.IsVisible(CalculatorMenu.Spell, ctx));
        Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.Attack, ctx));
        Assert.True(CalculatorMenuRules.IsVisible(CalculatorMenu.Projectile, ctx));
        Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.Dot, ctx));
        Assert.True(CalculatorMenuRules.IsVisible(CalculatorMenu.Ailment, ctx));
        Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.Ground, ctx));
        Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.Summon, ctx));
        Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.Magus, ctx));
    }

    [Fact]
    public void SpellSkill_DotMode_HidesSpellMenu()
    {
        CalculatorMenuContext hit = Context(SkillOf("Chromatic_Shot"), DamageCalcMode.Hit);
        CalculatorMenuContext dot = Context(SkillOf("Chromatic_Shot"), DamageCalcMode.Dot);

        Assert.True(CalculatorMenuRules.IsVisible(CalculatorMenu.Spell, hit));
        Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.Spell, dot));
        Assert.True(CalculatorMenuRules.IsVisible(CalculatorMenu.Dot, dot));
        Assert.True(CalculatorMenuRules.IsVisible(CalculatorMenu.Ailment, dot));
    }

    [Fact]
    public void AttackSkill_HitMode_ShowsAttack_HidesSpellAndSummon()
    {
        // 跃击：主动攻击技能
        CalculatorMenuContext ctx = Context(SkillOf("Leap_Attack"), DamageCalcMode.Hit);

        Assert.True(CalculatorMenuRules.IsVisible(CalculatorMenu.Attack, ctx));
        Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.Spell, ctx));
        Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.Summon, ctx));
        Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.Magus, ctx));
        Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.Warcry, ctx));
    }

    [Fact]
    public void AttackSkill_WithoutMultistrikeChance_HidesMultistrikeMenu()
    {
        Skill attack = SkillOf("Leap_Attack");

        CalculatorMenuContext without = Context(attack, DamageCalcMode.Hit, multistrike: false);
        CalculatorMenuContext with = Context(attack, DamageCalcMode.Hit, multistrike: true);

        Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.Multistrike, without));
        Assert.True(CalculatorMenuRules.IsVisible(CalculatorMenu.Multistrike, with));
    }

    [Fact]
    public void NonAttackSkill_WithMultistrikeChance_StillHidesMultistrikeMenu()
    {
        // 法术技能即使配置了连续攻击几率也不显示「连续攻击」菜单
        CalculatorMenuContext ctx = Context(SkillOf("Chromatic_Shot"), DamageCalcMode.Hit, multistrike: true);

        Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.Multistrike, ctx));
    }

    [Fact]
    public void Deterioration_OnlyHitModeAndChanceGreaterThanZero()
    {
        Skill attack = SkillOf("Leap_Attack");

        Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.Deterioration, Context(attack, DamageCalcMode.Hit, deterioration: false)));
        Assert.True(CalculatorMenuRules.IsVisible(CalculatorMenu.Deterioration, Context(attack, DamageCalcMode.Hit, deterioration: true)));
        Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.Deterioration, Context(attack, DamageCalcMode.Dot, deterioration: true)));
    }

    [Fact]
    public void SpellSkillModes_ControlSpellBurstAndTangleMenus()
    {
        Skill spell = SkillOf("Chromatic_Shot");

        CalculatorMenuContext normal = Context(spell, DamageCalcMode.Hit, SpellSkillMode.Normal);
        Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.SpellBurst, normal));
        Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.Tangle, normal));

        CalculatorMenuContext tangle = Context(spell, DamageCalcMode.Hit, SpellSkillMode.Tangle);
        Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.SpellBurst, tangle));
        Assert.True(CalculatorMenuRules.IsVisible(CalculatorMenu.Tangle, tangle));

        CalculatorMenuContext burst = Context(spell, DamageCalcMode.Hit, SpellSkillMode.Burst);
        Assert.True(CalculatorMenuRules.IsVisible(CalculatorMenu.SpellBurst, burst));
        Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.Tangle, burst));

        // 非法术技能（计算页传入的技能模式为 Normal）：两者均不显示
        CalculatorMenuContext attack = Context(SkillOf("Leap_Attack"), DamageCalcMode.Hit, SpellSkillMode.Normal);
        Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.SpellBurst, attack));
        Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.Tangle, attack));
    }

    [Fact]
    public void ComboSkill_ShowsComboMenu_NonComboSkillHidesIt()
    {
        // 连携技能（标签「连携」）：显示「连携」菜单，位置在「纠缠」之后
        CalculatorMenuContext combo = Context(SkillOf("Crescent_Slash"), DamageCalcMode.Hit, deterioration: true);
        Assert.True(CalculatorMenuRules.IsVisible(CalculatorMenu.Combo, combo));
        Assert.True(CalculatorMenuRules.IsVisible(CalculatorMenu.Combo, Context(SkillOf("Serpent_Beam"), DamageCalcMode.Hit)));
        Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.Combo, Context(SkillOf("Chromatic_Shot"), DamageCalcMode.Hit)));
        Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.Combo, Context(SkillOf("Frost_Terra"), DamageCalcMode.Dot)));
        Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.Combo, Context()));

        IReadOnlyList<CalculatorMenu> visible = CalculatorMenuRules.VisibleMenus(combo);
        int tangleIndex = -1;
        int comboIndex = -1;
        int deteriorationIndex = -1;
        for (int i = 0; i < visible.Count; i++)
        {
            if (visible[i] == CalculatorMenu.Tangle) tangleIndex = i;
            if (visible[i] == CalculatorMenu.Combo) comboIndex = i;
            if (visible[i] == CalculatorMenu.Deterioration) deteriorationIndex = i;
        }

        Assert.True(comboIndex > tangleIndex, "连携菜单应排在纠缠之后");
        Assert.True(deteriorationIndex > comboIndex, "连携菜单应排在恶化之前");
    }

    [Fact]
    public void GroundSkill_ShowsGroundMenu_NonGroundSkillHidesIt()
    {
        // 寒霜地面：主动法术 + 地面
        Assert.True(CalculatorMenuRules.IsVisible(CalculatorMenu.Ground, Context(SkillOf("Frost_Terra"), DamageCalcMode.Dot)));
        Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.Ground, Context(SkillOf("Chromatic_Shot"), DamageCalcMode.Hit)));
        Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.Ground, Context()));
        // 地面技能（持续专属）在持续模式下显示「持续」「伤害异常」「地面」「法术」按直击规则隐藏
        CalculatorMenuContext ctx = Context(SkillOf("Frost_Terra"), DamageCalcMode.Dot);
        Assert.True(CalculatorMenuRules.IsVisible(CalculatorMenu.Dot, ctx));
        Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.Spell, ctx));
    }

    [Fact]
    public void SummonSkill_ShowsSummonMenu_MagusSkillAlsoShowsMagusMenu()
    {
        // 召唤机械警卫：主动召唤技能（非魔灵）
        CalculatorMenuContext guard = Context(SkillOf("Summon_Machine_Guard"), DamageCalcMode.Summon);
        Assert.True(CalculatorMenuRules.IsVisible(CalculatorMenu.Summon, guard));
        Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.Magus, guard));
        Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.Spell, guard));

        // 召唤火焰之灵：被动魔灵技能（带「召唤」「魔灵」标签，非主动法术）
        CalculatorMenuContext magus = Context(SkillOf("Summon_Fire_Magus"), DamageCalcMode.Summon);
        Assert.True(CalculatorMenuRules.IsVisible(CalculatorMenu.Summon, magus));
        Assert.True(CalculatorMenuRules.IsVisible(CalculatorMenu.Magus, magus));
        Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.Spell, magus));

        // 普通法术技能不显示召唤物 / 魔灵菜单
        CalculatorMenuContext spell = Context(SkillOf("Chromatic_Shot"), DamageCalcMode.Hit);
        Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.Summon, spell));
        Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.Magus, spell));
    }

    [Fact]
    public void WarcryMenu_DependsOnPlayerSkillsContainingWarcry()
    {
        Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.Warcry, Context(warcry: false)));
        Assert.True(CalculatorMenuRules.IsVisible(CalculatorMenu.Warcry, Context(warcry: true)));
        // 选中战吼技能本身（增益模式由界面单独处理），普通菜单规则仍只看是否装配战吼
        Assert.True(CalculatorMenuRules.IsVisible(CalculatorMenu.Warcry, Context(SkillOf("Flame_Core"), warcry: true)));
    }

    [Fact]
    public void VisibleMenus_KeepDocumentOrder_AndBuffMenuIsAlwaysVisibleInBuffMode()
    {
        CalculatorMenuContext ctx = Context(SkillOf("Chromatic_Shot"), DamageCalcMode.Hit, SpellSkillMode.Burst, deterioration: true, warcry: true);

        IReadOnlyList<CalculatorMenu> visible = CalculatorMenuRules.VisibleMenus(ctx);
        int[] indices = visible.Select(m => Array.IndexOf(DocOrder, m)).ToArray();
        Assert.DoesNotContain(-1, indices);
        Assert.Equal(indices.OrderBy(i => i).ToArray(), indices);
        Assert.Contains(CalculatorMenu.SpellBurst, visible);
        Assert.Contains(CalculatorMenu.Deterioration, visible);
        Assert.Contains(CalculatorMenu.Warcry, visible);
        Assert.Contains(CalculatorMenu.Projectile, visible);
        Assert.DoesNotContain(CalculatorMenu.Tangle, visible);
        Assert.DoesNotContain(CalculatorMenu.Attack, visible);
        Assert.DoesNotContain(CalculatorMenu.Dot, visible);
        Assert.DoesNotContain(CalculatorMenu.Multistrike, visible);
        Assert.DoesNotContain(CalculatorMenu.Ground, visible);
        Assert.DoesNotContain(CalculatorMenu.Summon, visible);
        Assert.DoesNotContain(CalculatorMenu.Magus, visible);
        Assert.DoesNotContain(CalculatorMenu.Focus, visible);
        Assert.True(CalculatorMenuRules.IsVisible(CalculatorMenu.Buff, ctx));
    }
}
