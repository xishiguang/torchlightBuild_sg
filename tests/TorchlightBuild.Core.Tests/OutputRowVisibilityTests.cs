using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>校验计算页输出伤害行的显示过滤（技能类型 + 基础凋零/点燃/创伤词缀 + 显示无关属性开关）。</summary>
public class OutputRowVisibilityTests
{
    private static BuildAffixList ListWith(params string[] texts)
    {
        var lines = texts
            .Select((t, i) => new BuildAffixLine($"随机 {i + 1}", "", "词缀", t, IsEmpty: false))
            .Concat(new[] { new BuildAffixLine("随机 6", "", "空位", texts.FirstOrDefault() ?? "基础点燃伤害", IsEmpty: true) })
            .ToList();
        var group = new BuildAffixGroup("装备", "装备", "测试装备", "", "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, new[] { new BuildAffixTab("装备", new[] { group }) }, 1, lines.Count - 1, 1);
    }

    [Fact]
    public void Attack_And_Spell_Skills_Are_Classified_By_Tags()
    {
        Skill attack = SkillDatabase.Default.ActiveSkills.First(s => s.Name == "跃击");
        Skill spell = SkillDatabase.Default.ActiveSkills.First(s => s.Name == "暗影弹");
        Skill other = SkillDatabase.Default.ActiveSkills.First(s => s.Name == "复苏战吼");

        Assert.True(OutputRowVisibility.IsAttackSkill(attack));
        Assert.False(OutputRowVisibility.IsAttackSkill(spell));
        Assert.False(OutputRowVisibility.IsAttackSkill(other));
    }

    [Fact]
    public void DetectSpecialDamage_Matches_Base_Damage_Not_Modifiers_Or_Reap()
    {
        SpecialDamagePresence p = OutputRowVisibility.DetectSpecialDamage(ListWith(
            "附加 (120-150) - (200-250) 基础点燃伤害",
            "近处存在劲敌时， 每 0.1 秒获得一层基础伤害为 20 点的 凋零",
            "点燃伤害提高 50%",
            "造成持续伤害时，收割 0.1 秒创伤伤害"));

        Assert.True(p.Wither);
        Assert.True(p.Ignite);
        Assert.False(p.Trauma);

        SpecialDamagePresence summon = OutputRowVisibility.DetectSpecialDamage(ListWith("召唤物附加 100 - 120 基础创伤伤害"));
        Assert.Equal(SpecialDamagePresence.None, summon);
    }

    [Fact]
    public void Damage_Row_Visibility_Follows_Skill_Type_And_Show_Irrelevant_Switch()
    {
        // 攻击技能：仅显示攻击伤害（不勾无关属性时）
        Assert.True(OutputRowVisibility.ShouldShowAttackDamage(true, showIrrelevant: false));
        Assert.False(OutputRowVisibility.ShouldShowSpellDamage(true, showIrrelevant: false));

        // 法术技能：仅显示法术伤害
        Assert.False(OutputRowVisibility.ShouldShowAttackDamage(false, showIrrelevant: false));
        Assert.True(OutputRowVisibility.ShouldShowSpellDamage(false, showIrrelevant: false));

        // 勾选无关属性后全部显示；未选技能时攻击/法术均显示
        Assert.True(OutputRowVisibility.ShouldShowSpellDamage(true, showIrrelevant: true));
        Assert.True(OutputRowVisibility.ShouldShowAttackDamage(false, showIrrelevant: true));
        Assert.True(OutputRowVisibility.ShouldShowAttackDamage(null, showIrrelevant: false));
        Assert.True(OutputRowVisibility.ShouldShowSpellDamage(null, showIrrelevant: false));

        Assert.False(OutputRowVisibility.ShouldShowSpecialDamage(hasBaseDamage: false, showIrrelevant: false));
        Assert.True(OutputRowVisibility.ShouldShowSpecialDamage(hasBaseDamage: false, showIrrelevant: true));
        Assert.True(OutputRowVisibility.ShouldShowSpecialDamage(hasBaseDamage: true, showIrrelevant: false));
    }

    [Fact]
    public void BuildState_Shares_SkillLoadout_And_Notifies_SkillsChanged()
    {
        var state = new BuildState();
        Assert.Same(state.Skills, state.Skills);
        string? notified = null;
        state.PropertyChanged += (_, e) => notified = e.PropertyName;

        Skill attack = SkillDatabase.Default.ActiveSkills.First(s => s.Name == "跃击");
        state.Skills.SetSkill(isPassive: false, row: 0, attack.Id);
        state.NotifySkillsChanged();

        Assert.Equal(nameof(BuildState.Skills), notified);
        Assert.Equal(attack.Id, state.Skills.GetSkill(false, 0));
    }
}
