using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Equipment;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 技能武器要求匹配、武器不符伤害归零与双持主副手轮流攻击规则测试（用户口径 2027-01-02）。
/// </summary>
public class WeaponRestrictionAndDualWieldTests
{
    private static AttackWeaponSnapshot Weapon(string name, string type, string speed, EquipmentCategory category = EquipmentCategory.OneHand)
        => new(name, new[] { "100 - 100 物理伤害", speed, "500 暴击值" }, Array.Empty<WeaponAffixText>(), type, category);

    private static BuildAffixList EmptyList { get; } = new(
        Array.Empty<BuildAffixGroup>(), Array.Empty<BuildAffixTab>(), 1, 1, 0);

    [Fact]
    public void AllowedWeaponTypes_ExpandsGenericWeaponTerms()
    {
        Assert.Contains("单手剑", WeaponRestrictionRules.AllowedWeaponTypes("限定剑、斧、锤"));
        Assert.Contains("双手剑", WeaponRestrictionRules.AllowedWeaponTypes("限定剑、斧、锤"));
        Assert.Contains("双手斧", WeaponRestrictionRules.AllowedWeaponTypes("限定剑、斧、锤"));
        Assert.Contains("空手", WeaponRestrictionRules.AllowedWeaponTypes("限定空手、剑、斧、锤、武杖、锡杖"));
        Assert.Equal(5, WeaponRestrictionRules.AllowedWeaponTypes("限定远程武器").Count);
        Assert.Contains("火枪", WeaponRestrictionRules.AllowedWeaponTypes("限定远程武器"));
        Assert.Contains("手枪", WeaponRestrictionRules.AllowedWeaponTypes("限定远程武器"));
        // 「枪」包含手枪 + 火枪（用户口径 2027-01-02）；「长杖」「杖」为多余分类，不展开
        Assert.Contains("手枪", WeaponRestrictionRules.AllowedWeaponTypes("限定弓、弩、枪、炮"));
        Assert.Contains("火枪", WeaponRestrictionRules.AllowedWeaponTypes("限定弓、弩、枪、炮"));
        Assert.DoesNotContain("武杖", WeaponRestrictionRules.AllowedWeaponTypes("限定法杖、长杖、手杖、魔杖、剑"));
        Assert.DoesNotContain("锡杖", WeaponRestrictionRules.AllowedWeaponTypes("限定法杖、长杖、手杖、魔杖、剑"));
        Assert.Contains("武杖", WeaponRestrictionRules.AllowedWeaponTypes("限定法杖、武杖、手杖、魔杖、剑"));
    }

    [Fact]
    public void Evaluate_GunRestriction_AllowsPistol()
    {
        AttackWeaponSnapshot pistol = Weapon("止战之徒的短枪", "手枪", "1.5 攻击速度");
        Assert.True(WeaponRestrictionRules.Evaluate("限定弓、弩、枪、炮", pistol, null).IsUsable);
        Assert.False(WeaponRestrictionRules.Evaluate("限定弓、弩、枪、炮", pistol, null).IsOfficialError);
    }

    [Fact]
    public void SpellSkill_WeaponRestriction_IsOfficialError_AndNeverBlocksDamage()
    {
        AttackWeaponSnapshot sword = Weapon("测试单手剑", "单手剑", "1.5 攻击速度");
        SkillWeaponRequirementResult result = WeaponRestrictionRules.Evaluate(
            "限定法杖、长杖、手杖、魔杖、剑", sword, null, isSpellSkill: true);
        Assert.True(result.IsUsable);
        Assert.True(result.CanTrigger);
        Assert.True(result.HasDamageTrigger);
        Assert.True(result.IsOfficialError);
        Assert.Contains("官方失误", result.OfficialErrorNote, StringComparison.Ordinal);
        Assert.DoesNotContain("归零", result.FormulaHint, StringComparison.Ordinal);

        // 法术技能无武器要求时不属于官方失误
        SkillWeaponRequirementResult clean = WeaponRestrictionRules.Evaluate(null, sword, null, isSpellSkill: true);
        Assert.True(clean.IsUsable);
        Assert.False(clean.IsOfficialError);
    }

    [Fact]
    public void SkillDatabase_NoSpellSkillHasWeaponRestriction()
    {
        foreach (Skill skill in SkillDatabase.Default.AllSkills)
        {
            if (!skill.IsSpellSkill)
            {
                continue;
            }

            Assert.True(string.IsNullOrWhiteSpace(skill.WeaponRestriction),
                $"官方失误：法术技能「{skill.Name}」({skill.Id}) 不应带有武器类别限制「{skill.WeaponRestriction}」");
        }

        Assert.True(SkillDatabase.Default.Find("Moons_Dawn")!.IsSpellSkill);
    }

    [Fact]
    public void Evaluate_NoRestriction_IsUsable()
    {
        SkillWeaponRequirementResult result = WeaponRestrictionRules.Evaluate(null, null, null);
        Assert.True(result.IsUsable);
        Assert.True(result.CanTrigger);
        Assert.True(result.HasDamageTrigger);
    }

    [Fact]
    public void Evaluate_SingleWeapon_MatchesAllowedType()
    {
        AttackWeaponSnapshot sword = Weapon("测试单手剑", "单手剑", "1.5 攻击速度");
        AttackWeaponSnapshot bow = Weapon("测试弓", "弓", "1.5 攻击速度", EquipmentCategory.TwoHand);

        Assert.True(WeaponRestrictionRules.Evaluate("限定单手剑、爪、匕首", sword, null).IsUsable);
        Assert.False(WeaponRestrictionRules.Evaluate("限定单手剑、爪、匕首", bow, null).IsUsable);
        Assert.True(WeaponRestrictionRules.Evaluate("限定远程武器", bow, null).IsUsable);
        Assert.False(WeaponRestrictionRules.Evaluate("限定远程武器", sword, null).IsUsable);
        Assert.True(WeaponRestrictionRules.Evaluate("限定空手、剑、斧、锤、武杖、锡杖", null, null).IsUsable);
        Assert.False(WeaponRestrictionRules.Evaluate("限定单手剑、爪、匕首", null, null).IsUsable);
    }

    [Fact]
    public void Evaluate_DualWield_RequiresBothWeaponsMatch()
    {
        AttackWeaponSnapshot sword1 = Weapon("主手单手剑", "单手剑", "1.5 攻击速度");
        AttackWeaponSnapshot sword2 = Weapon("副手单手剑", "单手剑", "1.5 攻击速度");
        AttackWeaponSnapshot dagger = Weapon("副手匕首", "匕首", "1.5 攻击速度");
        AttackWeaponSnapshot claw = Weapon("副手爪", "爪", "1.5 攻击速度");
        AttackWeaponSnapshot bow = Weapon("副手弓", "弓", "1.5 攻击速度", EquipmentCategory.TwoHand);

        AttackWeaponSnapshot axe = Weapon("副手单手斧", "单手斧", "1.5 攻击速度");

        Assert.True(WeaponRestrictionRules.Evaluate("限定双持单手剑、爪、匕首", sword1, dagger).IsUsable);
        Assert.True(WeaponRestrictionRules.Evaluate("限定单手剑、爪、匕首", sword1, sword2).IsUsable);
        // 双持时主副手两把武器都必须符合
        Assert.False(WeaponRestrictionRules.Evaluate("限定双持单手剑、爪、匕首", sword1, axe).IsUsable);
        Assert.False(WeaponRestrictionRules.Evaluate("限定单手剑、爪、匕首", sword1, axe).IsUsable);
        Assert.False(WeaponRestrictionRules.Evaluate("限定单手剑、爪、匕首", sword1, bow).IsUsable);
        Assert.True(WeaponRestrictionRules.Evaluate("限定单手剑、爪、匕首", sword1, claw).IsUsable);
        // 「限定双持 …」必须真的装备两把单手武器
        Assert.False(WeaponRestrictionRules.Evaluate("限定双持单手剑、爪、匕首", sword1, null).IsUsable);
        Assert.False(WeaponRestrictionRules.Evaluate("限定双持单手剑、爪、匕首", bow, null).IsUsable);
        Assert.Contains("双持需要两把武器都符合",
            WeaponRestrictionRules.Evaluate("限定单手剑、爪、匕首", sword1, axe).Reason);
    }

    [Fact]
    public void DualWield_AlternatingBaseSpeed_UsesHarmonicMeanTimesTwo()
    {
        Assert.Equal(1.0, DualWieldAttackRules.AlternatingBaseSpeed(1.0, 1.0), 6);
        Assert.Equal(4.0 / 3.0, DualWieldAttackRules.AlternatingBaseSpeed(1.0, 2.0), 6);
        Assert.Equal(1.2, DualWieldAttackRules.AlternatingBaseSpeed(1.5, 1.0), 6);
        Assert.Equal(2.0, DualWieldAttackRules.AlternatingBaseSpeed(2.0, 0), 6);
    }

    [Fact]
    public void AttackSpeedRow_AlternatingDualWield_UsesBothWeaponSpeeds()
    {
        AttackWeaponSnapshot main = Weapon("主手", "单手剑", "1.0 攻击速度");
        AttackWeaponSnapshot offhand = Weapon("副手", "单手斧", "2.0 攻击速度");

        var stats = AffixStatCalculator.Calculate(
            EmptyList, 0, 0, 0, null, 0, null, main, offhandWeapon: offhand);
        Assert.Equal(4.0 / 3.0, stats[CalcAffixStatRow.AttackSpeed].ResultValue, 6);
        Assert.Contains("双持轮流", stats[CalcAffixStatRow.AttackSpeed].BaseFormulaText);
        Assert.Contains("2ab/(a+b)", stats[CalcAffixStatRow.AttackSpeed].FormulaHint);

        // 「合力」生效时副手不参与轮流攻击，攻速只取主手
        var heliGroup = new BuildAffixGroup("核心天赋", "测试", "合力", "", "#FFFFFF", new[]
        {
            new BuildAffixLine("核心天赋", "", "合力", "合力", false),
        });
        var heliList = new BuildAffixList(new[] { heliGroup }, Array.Empty<BuildAffixTab>(), 1, 1, 0);
        var heliStats = AffixStatCalculator.Calculate(
            heliList, 0, 0, 0, null, 0, null, main, offhandWeapon: offhand);
        Assert.Equal(1.0, heliStats[CalcAffixStatRow.AttackSpeed].ResultValue, 6);
    }

    [Fact]
    public void Computation_WeaponMismatch_ZeroesSkillDamage_ButSkillCanStillTrigger()
    {
        Skill slash = SkillDatabase.Default.Find("Focused_Slash")!;
        Assert.Equal("限定剑、斧、锤", slash.WeaponRestriction);

        AttackWeaponSnapshot sword = Weapon("测试单手剑", "单手剑", "1.2 攻击速度");
        AttackWeaponSnapshot bow = Weapon("测试弓", "弓", "1.2 攻击速度", EquipmentCategory.TwoHand);

        CalculatorComputationInput MakeInput(AttackWeaponSnapshot weapon) => new(
            AffixList: EmptyList,
            Level: 100,
            EnemyLevel: 100,
            Strength: 500,
            Intelligence: 500,
            Dexterity: 500,
            SelectedSkillId: slash.Id,
            SelectedSkillRowIndex: 0,
            SelectedSkill: slash,
            SelectedSkillLevel: 20,
            Weapon: weapon);

        CalculatorComputationResult usable = CalculatorComputation.Compute(MakeInput(sword));
        SkillWeaponRequirementResult usableReq = Assert.IsType<SkillWeaponRequirementResult>(usable.SkillWeaponRequirement);
        Assert.True(usableReq.IsUsable);
        DpsResult usableDps = Assert.IsType<DpsResult>(usable.Dps);
        Assert.True(usableDps.TotalDps > 0);
        Assert.True(usableDps.HitDamage > 0);
        Assert.Contains(usable.BasicFlatDamage.Elements, e => e.FinalValue > 0);
        Assert.True(usable.StatResults[CalcAffixStatRow.HitDamage].ResultValue > 0);

        CalculatorComputationResult unusable = CalculatorComputation.Compute(MakeInput(bow));
        SkillWeaponRequirementResult unusableReq = Assert.IsType<SkillWeaponRequirementResult>(unusable.SkillWeaponRequirement);
        Assert.False(unusableReq.IsUsable);
        Assert.True(unusableReq.CanTrigger);
        Assert.False(unusableReq.HasDamageTrigger);
        Assert.Contains("不符合要求", unusableReq.Reason);
        DpsResult unusableDps = Assert.IsType<DpsResult>(unusable.Dps);
        Assert.Equal(0, unusableDps.TotalDps);
        Assert.Equal(0, unusableDps.HitDamage);
        Assert.Equal(0, unusableDps.FrequencyPerSecond);
        Assert.Equal(0, unusable.StatResults[CalcAffixStatRow.HitDamage].ResultValue);
        Assert.Equal("0", unusable.StatResults[CalcAffixStatRow.HitDamage].ValueText);
        Assert.All(unusable.BasicFlatDamage.Elements, e => Assert.Equal(0, e.FinalValue));
        Assert.Contains("伤害归零", unusable.StatResults[CalcAffixStatRow.HitDamage].FormulaHint);
    }

    [Fact]
    public void Computation_DualWield_OneWrongWeapon_ZeroesSkillDamage()
    {
        Skill thrust = SkillDatabase.Default.Find("Double_Thrusts")!;
        Assert.Equal("限定双持单手剑、爪、匕首", thrust.WeaponRestriction);
        AttackWeaponSnapshot sword = Weapon("主手单手剑", "单手剑", "1.2 攻击速度");
        AttackWeaponSnapshot axe = Weapon("副手单手斧", "单手斧", "1.2 攻击速度");
        AttackWeaponSnapshot offhandSword = Weapon("副手单手剑", "单手剑", "1.2 攻击速度");

        CalculatorComputationResult MakeResult(AttackWeaponSnapshot? offhand) => CalculatorComputation.Compute(new(
            AffixList: EmptyList,
            Level: 100,
            EnemyLevel: 100,
            Strength: 500,
            Intelligence: 500,
            Dexterity: 500,
            SelectedSkillId: thrust.Id,
            SelectedSkillRowIndex: 0,
            SelectedSkill: thrust,
            SelectedSkillLevel: 20,
            Weapon: sword,
            OffhandWeapon: offhand));

        Assert.True(Assert.IsType<SkillWeaponRequirementResult>(MakeResult(offhandSword).SkillWeaponRequirement).IsUsable);
        CalculatorComputationResult mismatch = MakeResult(axe);
        SkillWeaponRequirementResult req = Assert.IsType<SkillWeaponRequirementResult>(mismatch.SkillWeaponRequirement);
        Assert.False(req.IsUsable);
        Assert.Contains("双持两把武器都必须符合", req.Reason);
        Assert.Equal(0, Assert.IsType<DpsResult>(mismatch.Dps).TotalDps);
        Assert.Equal(0, mismatch.StatResults[CalcAffixStatRow.HitDamage].ResultValue);
    }
}
