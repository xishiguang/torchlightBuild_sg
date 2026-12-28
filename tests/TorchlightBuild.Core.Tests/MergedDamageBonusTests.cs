using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 计算页「伤害加成」合并行（法术伤害 / 攻击伤害等非额外伤害合并进伤害加成）口径测试。
/// </summary>
public class MergedDamageBonusTests
{
    private static BuildAffixList ListOf(params string[] texts)
    {
        var group = new BuildAffixGroup(
            SourceTab: "装备",
            SourceBadge: "测试",
            ItemTitle: "测试装备",
            ItemSubtitle: "",
            AccentHex: "#FFFFFF",
            Lines: texts.Select((t, i) => new BuildAffixLine($"词缀 {i + 1}", "", "测试词缀", t, IsEmpty: false)).ToList());
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, group.AffixCount, 0);
    }

    [Fact]
    public void MergedNormalDamageBonus_CombinesGenericSpellAttackAndSkillTags_WithoutExtraOrElementNormal()
    {
        BuildAffixList list = ListOf(
            "+10% 伤害",
            "+15% 法术伤害",
            "+8% 攻击伤害",
            "额外 +40% 法术伤害",
            "额外 +25% 伤害",
            "+12% 投射物伤害",
            "+9% 近战伤害",
            "+30% 火焰伤害");

        Skill projectileSkill = SkillDatabase.Default.ActiveSkills.First(s => s.HasTag("投射物") && !s.HasTag("激发"));
        var state = new BuildState { Strength = 0 };
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats = AffixStatCalculator.Calculate(state, list, projectileSkill, 20);

        StatAffixResult merged = AffixStatCalculator.BuildMergedNormalDamageBonusRow(
            list, stats, projectileSkill, isNearEnemy: true, hasCurseSource: false);

        // 通用 10 + 法术 15 + 攻击 8 + 投射物标签 12 = 45；排除额外法术/额外伤害、近战标签（技能无近战标签）与火焰元素专项增伤
        Assert.Equal(45.0, merged.ResultValue, 6);
        Assert.Equal("+45%", merged.ValueText);
        Assert.Equal(4, merged.Contributions.Count);
        Assert.All(merged.Contributions, c => Assert.Equal(StatAffixContributionKind.Percent, c.Kind));
        Assert.DoesNotContain(merged.Contributions, c => c.Text.Contains("额外", StringComparison.Ordinal));
        Assert.DoesNotContain(merged.Contributions, c => c.Text.Contains("火焰伤害", StringComparison.Ordinal));
        Assert.DoesNotContain(merged.Contributions, c => c.Text.Contains("近战伤害", StringComparison.Ordinal));

        // 原始行口径保持不变（DamageBonus 仍只算通用「伤害」，SpellDamage 综合增伤仍含额外乘区）
        Assert.Equal(10.0, stats[CalcAffixStatRow.DamageBonus].ResultValue, 6);
        Assert.Equal(15.0, stats[CalcAffixStatRow.SpellDamage].FlatTotal, 6);
        Assert.Equal(8.0, stats[CalcAffixStatRow.AttackDamage].FlatTotal, 6);
    }

    [Fact]
    public void MergedNormalDamageBonus_WithoutSelectedSkill_StillMergesGenericSpellAttack_WithoutTagDamage()
    {
        BuildAffixList list = ListOf("+20% 伤害", "+10% 法术伤害", "+5% 攻击伤害", "额外 +20% 攻击伤害", "+12% 投射物伤害");
        var state = new BuildState { Strength = 0 };
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats = AffixStatCalculator.Calculate(state, list, selectedSkill: null, selectedSkillLevel: 0);

        StatAffixResult merged = AffixStatCalculator.BuildMergedNormalDamageBonusRow(
            list, stats, selectedSkill: null, isNearEnemy: false, hasCurseSource: false);

        Assert.Equal(35.0, merged.ResultValue, 6);
        Assert.Equal(3, merged.Contributions.Count);
        Assert.DoesNotContain(stats[CalcAffixStatRow.DamageBonus].Contributions, c => c.Kind == StatAffixContributionKind.Extra);
    }
}
