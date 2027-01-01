using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 精密技能同名规则（2027-01-01）：精密与非精密同名技能享有同一套效果，仅词缀数值不同；
/// 对普通技能生效的词条对其精密版本同样生效。
/// </summary>
public class SkillNameRulesTests
{
    private static BuildAffixList ListOf(params string[] texts)
    {
        var lines = texts.Select(t => new BuildAffixLine("前缀 1", "T1", "测试", t, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("天赋", "核心天赋", "测试", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    [Fact]
    public void BaseName_And_IsPrecise_StripOnlyPrecisePrefix()
    {
        Assert.True(SkillNameRules.IsPrecise("精密 狂猛"));
        Assert.False(SkillNameRules.IsPrecise("狂猛"));
        Assert.False(SkillNameRules.IsPrecise("狂猛战吼"));
        Assert.False(SkillNameRules.IsPrecise((string?)null));

        Assert.Equal("狂猛", SkillNameRules.BaseName("精密 狂猛"));
        Assert.Equal("狂猛", SkillNameRules.BaseName("狂猛"));
        Assert.Equal("狂猛战吼", SkillNameRules.BaseName("狂猛战吼"));
        Assert.Equal(string.Empty, SkillNameRules.BaseName((string?)null));
    }

    [Fact]
    public void AreSameSkill_TreatsPreciseAndNormalAsSameSkill()
    {
        Assert.True(SkillNameRules.AreSameSkill("狂猛", "精密 狂猛"));
        Assert.True(SkillNameRules.AreSameSkill("精密 狂猛", "狂猛"));
        Assert.True(SkillNameRules.AreSameSkill("精密 狂猛", "精密 狂猛"));
        Assert.False(SkillNameRules.AreSameSkill("狂猛", "狂猛战吼"));
        Assert.False(SkillNameRules.AreSameSkill("狂猛", "法术增幅"));

        // id 前缀不可靠：普通「精准投射」的 id 是 Precise_Projectiles，精密版是 Precise_Precise_Projectiles，按名称仍为同一技能
        Skill normal = SkillDatabase.Default.Find("Precise_Projectiles")!;
        Skill precise = SkillDatabase.Default.Find("Precise_Precise_Projectiles")!;
        Assert.Equal("精准投射", normal.Name);
        Assert.Equal("精密 精准投射", precise.Name);
        Assert.True(SkillNameRules.AreSameSkill(normal, precise));

        Skill fearless = SkillDatabase.Default.Find("Fearless")!;
        Skill preciseFearless = SkillDatabase.Default.Find("Precise_Fearless")!;
        Assert.True(SkillNameRules.AreSameSkill(fearless, preciseFearless));
        Assert.False(SkillNameRules.AreSameSkill(fearless, SkillDatabase.Default.Find("Spell_Amplification")!));
    }

    [Fact]
    public void LabelReferencesSkill_MatchesPreciseSkillByBaseName()
    {
        Skill normal = SkillDatabase.Default.Find("Spell_Amplification")!;
        Skill precise = SkillDatabase.Default.Find("Precise_Spell_Amplification")!;
        Assert.True(SkillNameRules.LabelReferencesSkill("法术增幅", normal));
        Assert.True(SkillNameRules.LabelReferencesSkill("法术增幅", precise));
        Assert.False(SkillNameRules.LabelReferencesSkill("狂猛", precise));
    }

    [Fact]
    public void DedicatedManaSealCompensation_Affix_AppliesToPrecisePassiveToo()
    {
        // 「+30% 狂猛魔力封印补偿」对普通 狂猛 与 精密 狂猛 同样生效（50% / 1.3）
        BuildAffixList list = ListOf("+30% 狂猛魔力封印补偿");
        var normal = new[] { new PassiveSkillReservationInput("Fearless", 20, Array.Empty<(string, int)>()) };
        var precise = new[] { new PassiveSkillReservationInput("Precise_Fearless", 20, Array.Empty<(string, int)>()) };
        ManaSealResult normalResult = ManaSealCalculator.Calculate(list, normal, maxMana: 1000, maxLife: 2000);
        ManaSealResult preciseResult = ManaSealCalculator.Calculate(list, precise, maxMana: 1000, maxLife: 2000);
        Assert.Equal(1000 * (50.0 / 1.3) / 100.0, normalResult.ReservedMana, 2);
        Assert.Equal(normalResult.ReservedMana, preciseResult.ReservedMana, 6);
    }

    [Fact]
    public void PreciseSupport_SharesSupportCompatibilityWithNormalPassive()
    {
        Skill preciseFearless = SkillDatabase.Default.Find("Precise_Fearless")!;
        Skill sealConversion = SkillDatabase.Default.Find("Seal_Conversion")!;
        Assert.True(SkillSupportRules.CanSupport(preciseFearless, sealConversion));
    }
}
