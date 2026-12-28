using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 「技能模式」与霰弹衰减：同一次释放下第 1 个投射物 100% 伤害，第 2、3、4… 个投射物各造成
/// (100 − 衰减系数)% 伤害（固定比例，不逐次累乘）；技能有明确衰减声明按声明值，否则投射物技能默认衰减 70%（后续 30%）。
/// 投射物数量直接取计算页「投射物数量」行的实际数量，多次击中次数为默认 1。
/// </summary>
public class SkillShotProfileTests
{
    private static readonly Skill ChromaticShot = SkillDatabase.Default.Find("Chromatic_Shot")!; // 五彩魔矢：霰弹效应衰减系数 80%
    private static readonly Skill IceShot = SkillDatabase.Default.Find("Ice_Shot")!;             // 寒冰射击：投射物，无明确衰减声明
    private static readonly Skill LeapAttack = SkillDatabase.Default.Find("Leap_Attack")!;       // 跃击：非投射物

    private static BuildAffixList ListOf(params (string Item, string Slot, string Text)[] lines)
    {
        var groups = lines
            .GroupBy(l => l.Item)
            .Select(g => new BuildAffixGroup(
                SourceTab: "装备",
                SourceBadge: "测试",
                ItemTitle: g.Key,
                ItemSubtitle: "",
                AccentHex: "#FFFFFF",
                Lines: g.Select(l => new BuildAffixLine(l.Slot, "T0", "测试词缀", l.Text, IsEmpty: false)).ToList()))
            .ToList();
        return new BuildAffixList(groups, Array.Empty<BuildAffixTab>(), groups.Count, groups.Sum(g => g.AffixCount), 0);
    }

    [Fact]
    public void ExplicitDecay_UsesSkillStatement_AndFixedSubsequentFactor()
    {
        // 五彩魔矢 Lv.1 声明衰减系数 80% → 后续每发 20% 伤害；3 发倍率 = 1 + 2 × 0.2 = 1.4
        SkillShotProfile profile = SkillShotProfileResolver.Resolve(ChromaticShot, 1, SkillHitMode.AllProjectiles, 3);

        Assert.True(profile.IsProjectileSkill);
        Assert.True(profile.UsesAllProjectiles);
        Assert.Equal(80, profile.DecayPercent);
        Assert.Equal(0.2, profile.SubsequentDamageFactor, 6);
        Assert.Equal(1.4, profile.EffectiveHitFactor, 6);
        Assert.Contains("80%", profile.DecaySource);
        Assert.Contains("有效命中倍率", profile.FormulaHint);
    }

    [Fact]
    public void NoExplicitDecay_DefaultsTo70PercentDecay_30PercentSubsequent()
    {
        // 投射物技能无明确衰减 → 默认衰减 70%，第 2/3/4 个投射物各 30% 伤害；4 发倍率 = 1 + 3 × 0.3 = 1.9
        SkillShotProfile profile = SkillShotProfileResolver.Resolve(IceShot, 1, SkillHitMode.AllProjectiles, 4);

        Assert.Equal(70, profile.DecayPercent);
        Assert.Equal(0.3, profile.SubsequentDamageFactor, 6);
        Assert.Equal(1.9, profile.EffectiveHitFactor, 6);
        Assert.Contains("默认衰减 70%", profile.DecaySource);
    }

    [Fact]
    public void OneProjectileMode_AlwaysKeepsSingleHitFactor()
    {
        SkillShotProfile profile = SkillShotProfileResolver.Resolve(ChromaticShot, 1, SkillHitMode.OneProjectile, 3);

        Assert.True(profile.IsProjectileSkill);
        Assert.False(profile.UsesAllProjectiles);
        Assert.Equal(1, profile.EffectiveHitFactor, 6);
    }

    [Fact]
    public void NonProjectileSkill_ReturnsNone_WithSingleHitFactor()
    {
        SkillShotProfile profile = SkillShotProfileResolver.Resolve(LeapAttack, 1, SkillHitMode.AllProjectiles, 5);

        Assert.False(profile.IsProjectileSkill);
        Assert.False(profile.UsesAllProjectiles);
        Assert.Equal(1, profile.EffectiveHitFactor, 6);
    }

    [Fact]
    public void DpsCalculator_AllProjectiles_MultipliesDpsByShotFactor_AndKeepsSingleProjectileDps()
    {
        BuildAffixList list = BuildAffixList.Empty;
        AttackWeaponSnapshot weapon = new("测试武器", new[] { "100 - 100 物理伤害", "500 暴击值", "2 攻击速度" }, Array.Empty<WeaponAffixText>());
        BasicFlatDamageResult flat = BasicFlatDamageCalculator.Calculate(list, ChromaticShot, 1, weapon);
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats = AffixStatCalculator.Calculate(list, 0, 0, 0, ChromaticShot, 1, null, weapon);
        MonsterMitigationResult monster = MonsterMitigationCalculator.Calculate(
            list, GameConstants.DefaultMonsterArmor, GameConstants.DefaultMonsterResistancePercent);
        SkillShotProfile shot = SkillShotProfileResolver.Resolve(ChromaticShot, 1, SkillHitMode.AllProjectiles, 3);

        SkillShotProfile singleShot = SkillShotProfileResolver.Resolve(ChromaticShot, 1, SkillHitMode.OneProjectile, 3);
        DpsResult single = DpsCalculator.Calculate(list, ChromaticShot, 1, weapon, flat, stats, monster, null, singleShot);
        DpsResult all = DpsCalculator.Calculate(list, ChromaticShot, 1, weapon, flat, stats, monster, null, shot);

        Assert.Equal(single.TotalDps * 1.4, all.TotalDps, 6);
        foreach (DpsElementResult el in all.Elements)
        {
            Assert.Equal(el.SingleProjectileDps * 1.4, el.Dps, 6);
        }

        Assert.Contains("所有投射物", all.FormulaHint);
        Assert.Contains("有效命中倍率", all.FormulaHint);
    }

    [Fact]
    public void Computation_ReadsProjectileCountRow_AndAppliesSkillMode()
    {
        // 通用「+2 投射物数量」词缀 + 五彩魔矢基础 1 个 + 技能自身 +2 个 = 5 个；明确衰减 80% → 倍率 1 + 4 × 0.2 = 1.8
        BuildAffixList list = ListOf(("戒指", "词缀", "+2 投射物数量"));
        var baseInput = new CalculatorComputationInput(
            list, 1, 1, 0, 0, 0, ChromaticShot.Id, 0, ChromaticShot, 1, null, null,
            GameConstants.DefaultMonsterArmor, GameConstants.DefaultMonsterResistancePercent,
            SkillHitMode.OneProjectile, null);
        var allInput = baseInput with { SkillHitMode = SkillHitMode.AllProjectiles };

        CalculatorComputationResult one = CalculatorComputation.Compute(baseInput);
        CalculatorComputationResult all = CalculatorComputation.Compute(allInput);

        Assert.Equal(5, all.Shot!.ProjectileCount);
        Assert.Equal(80, all.Shot.DecayPercent);
        Assert.Equal(1.8, all.Shot.EffectiveHitFactor, 6);
        Assert.Equal(1, one.Shot!.EffectiveHitFactor, 6);
        Assert.Equal(one.Dps!.TotalDps * 1.8, all.Dps!.TotalDps, 6);
    }

    [Fact]
    public void Computation_CountsSkillIntrinsicProjectiles_SoAllProjectilesChangesDps()
    {
        // 五彩魔矢 Lv.1：基础发射 1 个 + 该技能 +2 投射物数量 = 3，无需通用 +投射物词缀；明确衰减 80% → 倍率 1.4
        var baseInput = new CalculatorComputationInput(
            BuildAffixList.Empty, 1, 1, 0, 0, 0, ChromaticShot.Id, 0, ChromaticShot, 1, null, null,
            GameConstants.DefaultMonsterArmor, GameConstants.DefaultMonsterResistancePercent,
            SkillHitMode.OneProjectile, null);
        var allInput = baseInput with { SkillHitMode = SkillHitMode.AllProjectiles };

        CalculatorComputationResult one = CalculatorComputation.Compute(baseInput);
        CalculatorComputationResult all = CalculatorComputation.Compute(allInput);

        Assert.Equal(3, one.Shot!.ProjectileCount);
        Assert.Equal(3, all.Shot!.ProjectileCount);
        Assert.Equal(1, one.Shot.EffectiveHitFactor, 6);
        Assert.Equal(1.4, all.Shot.EffectiveHitFactor, 6);
        Assert.True(one.Dps!.TotalDps > 0);
        Assert.Equal(one.Dps.TotalDps * 1.4, all.Dps!.TotalDps, 6);
    }
}
