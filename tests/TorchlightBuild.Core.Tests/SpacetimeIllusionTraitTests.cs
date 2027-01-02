using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Memories;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 时空见证者·尤加「时空幻象」特性测试：
/// 人造月亮冷却回复、咱俩真棒施法频率（含额外冷却权重）、搞快点搞快点施法速度转幻象伤害、
/// 去码头整点蓝条改用核心技能频率与频率转伤害、我成幻象了双幻象与本体禁核心技能、
/// 我没蓝了通用额外伤害、两条专属追忆复苏说明。
/// </summary>
public sealed class SpacetimeIllusionTraitTests
{
    private static readonly AttackWeaponSnapshot TestWeapon = new(
        "测试武器", new[] { "100 - 100 物理伤害", "1.5 攻击速度", "500 暴击值" }, Array.Empty<WeaponAffixText>());

    private static BuildState CreateState(params string[] selectedTraits)
    {
        Hero hero = HeroDatabase.Default.Find(SpacetimeIllusionTraitCalculator.HeroId)!;
        var state = new BuildState { Level = 95, SelectedHeroId = hero.Id };
        state.HeroTraits = new HeroTraitSelection(hero, state.Level);
        foreach (string id in selectedTraits)
        {
            Assert.True(state.HeroTraits.Select(id), $"选择特性失败：{id}");
        }

        return state;
    }

    private static HeroTraitSnapshot Snapshot(BuildState state, int baseRank = 5, int traitRank = 5)
    {
        HeroTraitSnapshot snap = HeroTraitSnapshot.Capture(state)!;
        var selected = new HashSet<string>(state.HeroTraits!.SelectedTraitIds, StringComparer.Ordinal);
        return snap with
        {
            BaseTraitRank = baseRank,
            ActiveTraits = snap.ActiveTraits
                .Where(t => t.Trait.IsBase || selected.Contains(t.Trait.Id))
                .Select(t => new ActiveHeroTrait(t.Trait, t.Trait.IsBase ? baseRank : traitRank))
                .ToList(),
        };
    }

    private static BuildAffixList ListOf(params string[] texts)
    {
        var lines = texts.Select(t => new BuildAffixLine("前缀 1", "T1", "测试", t, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("装备", "武器1", "测试物品", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static CalculatorComputationResult Compute(
        HeroTraitSnapshot snapshot, string skillId, BuildAffixList? list = null)
    {
        Skill skill = SkillDatabase.Default.Find(skillId)!;
        return CalculatorComputation.Compute(new CalculatorComputationInput(
            list ?? BuildAffixList.Empty, 95, 90, 100, 100, 100, skill.Id, 0, skill, 20, TestWeapon,
            HeroTraits: snapshot));
    }

    [Fact]
    public void BaseLv5_ArtificialMoonCdr_AndSpellDamageExtra()
    {
        HeroTraitSnapshot lv5 = Snapshot(CreateState(), baseRank: 5);
        HeroTraitSnapshot lv1 = Snapshot(CreateState(), baseRank: 1);
        CalculatorComputationResult r5 = Compute(lv5, "Fire_Burst");
        CalculatorComputationResult r1 = Compute(lv1, "Fire_Burst");

        Assert.Equal(15, r5.StatResults[CalcAffixStatRow.CooldownRecoverySpeed].ResultValue, 4);
        Assert.Contains(r5.StatResults[CalcAffixStatRow.CooldownRecoverySpeed].Contributions,
            c => c.CustomLabel == "人造月亮" && Math.Abs(c.TotalValue - 15) < 1e-6);
        Assert.Equal(0, r1.StatResults[CalcAffixStatRow.CooldownRecoverySpeed].ResultValue, 4);

        SpacetimeIllusionResult illusion = r5.Dps!.Illusion!;
        Assert.True(illusion.IsActive);
        Assert.Equal(1, illusion.IllusionCount);
        // 45 级「咱俩真棒」为唯一候选强制激活：15% 冷却回复 → 3 档 × 13% + 60% = +99%
        Assert.Equal(2.0 / 3.0 * 1.99, illusion.FrequencyPerSecond, 6);
        Assert.Equal(1.0, illusion.IllusionDamageFactor, 6);
        Assert.Equal(1.20, illusion.SpellDamageExtraFactor, 6);
        // 法术额外 +20% 作用于本体与幻象；本体频率取同口径 Lv1 结果
        Assert.Equal(r1.Dps!.HitDamage * 1.20 * (r1.Dps.FrequencyPerSecond + illusion.FrequencyPerSecond),
            r5.Dps.TotalDps, 6);
    }

    [Fact]
    public void Teamwork_CdrFeedsCastFrequency_WithExtraCdrDoubleWeight()
    {
        HeroTraitSnapshot snap = Snapshot(CreateState(SpacetimeIllusionTraitCalculator.TeamworkId));
        // 人造月亮 +15% → 3 档 × 13% = +39% + 60% = +99%
        Assert.Equal(39, SpacetimeIllusionTraitCalculator.TeamworkFrequencyBonusFromCooldown(5, 15, 0), 6);
        CalculatorComputationResult result = Compute(snap, "Fire_Burst");
        SpacetimeIllusionResult illusion = result.Dps!.Illusion!;
        Assert.Equal(2.0 / 3.0 * 1.99, illusion.FrequencyPerSecond, 6);

        // 普通 +20% 冷却回复 → 总 35% → 7 档 × 13% = +91% + 60% = +151%
        CalculatorComputationResult normalCdr = Compute(snap, "Fire_Burst", ListOf("+20% 冷却回复速度"));
        Assert.Equal(2.0 / 3.0 * 2.51, normalCdr.Dps!.Illusion!.FrequencyPerSecond, 6);

        // 额外 +10% 冷却回复按 2 倍折算（等效普通 +20%）→ 与上面一致
        CalculatorComputationResult extraCdr = Compute(snap, "Fire_Burst", ListOf("额外 +10% 冷却回复速度"));
        Assert.Equal(2.0 / 3.0 * 2.51, extraCdr.Dps!.Illusion!.FrequencyPerSecond, 6);
    }

    [Fact]
    public void Hurry_CastSpeedBonusScalesIllusionDamage_CappedAt300Percent()
    {
        HeroTraitSnapshot snap = Snapshot(CreateState(SpacetimeIllusionTraitCalculator.HurryId));

        CalculatorComputationResult r40 = Compute(snap, "Fire_Burst", ListOf("+40% 攻击和施法速度"));
        // 施法速度加成 40% × 70% = +28%
        Assert.Equal(1.28, r40.Dps!.Illusion!.IllusionDamageFactor, 6);

        CalculatorComputationResult capped = Compute(snap, "Fire_Burst", ListOf("+500% 施法速度"));
        Assert.Equal(4.0, capped.Dps!.Illusion!.IllusionDamageFactor, 6);
    }

    [Fact]
    public void Mana_UsesPlayerFrequency_AndFrequencyBonusScalesIllusionDamage()
    {
        HeroTraitSnapshot snap = Snapshot(CreateState(
            SpacetimeIllusionTraitCalculator.TeamworkId, SpacetimeIllusionTraitCalculator.ManaId));
        CalculatorComputationResult result = Compute(snap, "Fire_Burst");
        SpacetimeIllusionResult illusion = result.Dps!.Illusion!;

        Assert.True(illusion.UsePlayerFrequency);
        // 频率加成 99% → floor(99 / 4) = 24 档 × 1.6% = +38.4%
        Assert.Equal(1.384, illusion.IllusionDamageFactor, 6);
        Assert.Contains(result.StatResults[CalcAffixStatRow.ExtraDamageBonus].Contributions,
            c => c.CustomLabel == "去码头整点蓝条");

        // 幻象改用核心技能频率：总 DPS = 每次击中伤害 × 本体频率 × (1 + 幻象伤害倍率)
        Assert.Equal(result.Dps.HitDamage * result.Dps.FrequencyPerSecond * (1 + illusion.IllusionDamageFactor),
            result.Dps.TotalDps, 6);
    }

    [Fact]
    public void BecameIllusion_TwoIllusions_NoPlayerCoreCast_AndMoveSpeedPenalty()
    {
        HeroTraitSnapshot snap = Snapshot(CreateState(SpacetimeIllusionTraitCalculator.BecameIllusionId));
        CalculatorComputationResult result = Compute(snap, "Fire_Burst");
        SpacetimeIllusionResult illusion = result.Dps!.Illusion!;

        Assert.Equal(2, illusion.IllusionCount);
        Assert.Equal(0, illusion.PlayerFrequencyFactor);
        Assert.Equal(1.11, illusion.IllusionDamageFactor, 6);
        Assert.Equal(6.5 * 0.70, result.StatResults[CalcAffixStatRow.MoveSpeed].ResultValue, 4);

        // 本体核心技能无法释放：仅 2 个幻象 × 2/3 次/秒 × 1.11
        Assert.Equal(result.Dps.HitDamage * (illusion.FrequencyPerSecond * 2 * illusion.IllusionDamageFactor),
            result.Dps.TotalDps, 6);
    }

    [Fact]
    public void NoMana_GenericExtraDamageForPlayerAndIllusion()
    {
        HeroTraitSnapshot snap = Snapshot(CreateState(SpacetimeIllusionTraitCalculator.NoManaId));
        CalculatorComputationResult result = Compute(snap, "Fire_Burst");
        Assert.Contains(result.StatResults[CalcAffixStatRow.ExtraDamageBonus].Contributions,
            c => c.CustomLabel == "我没蓝了" && Math.Abs(c.TotalValue - 100) < 1e-6);
        Assert.Equal(100, result.StatResults[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 4);
    }

    [Fact]
    public void RevivalAffixes_AreRegisteredAsMechanicNotes()
    {
        foreach (string revivalId in new[]
                 {
                     SpacetimeIllusionTraitCalculator.GuidedBurstRevivalId,
                     SpacetimeIllusionTraitCalculator.FifthCosmicSpeedRevivalId,
                 })
        {
            BuildState state = CreateState();
            state.Memories.SetRevivalAffix(MemoryKind.Origin, MemoryRevivalDatabase.Default.Find(revivalId)!);
            HeroTraitSnapshot snap = Snapshot(state);
            Assert.Contains(SpacetimeIllusionTraitCalculator.BuildEffects(snap)!.SummaryContributions,
                c => c.CustomLabel == "追忆复苏");
        }
    }
}
