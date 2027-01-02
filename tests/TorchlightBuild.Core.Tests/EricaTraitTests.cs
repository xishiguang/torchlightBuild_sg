using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Equipment;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Memories;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 猫眼·艾瑞卡「电光猫影」与「寻仇之刺」特性测试：
/// 麻痹效果行 / 猫猫灵影额外麻痹层数 / 野性电光移速换算 / 人造月亮 / 凌厉效果倍率 / 双持分支 / 追忆复苏与机制说明。
/// </summary>
public sealed class EricaTraitTests
{
    private static readonly AttackWeaponSnapshot TestWeapon = new(
        "测试武器", new[] { "100 - 100 物理伤害", "1.5 攻击速度", "500 暴击值" }, Array.Empty<WeaponAffixText>());

    private static BuildState CreateState(string heroId, params string[] selectedTraits)
    {
        Hero hero = HeroDatabase.Default.Find(heroId)!;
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
        return snap with
        {
            BaseTraitRank = baseRank,
            ActiveTraits = snap.ActiveTraits
                .Select(t => new ActiveHeroTrait(t.Trait, t.Trait.IsBase ? baseRank : traitRank))
                .ToList(),
        };
    }

    private static CalculatorComputationResult Compute(
        HeroTraitSnapshot snapshot, string skillId, bool isMonsterParalyzed = false, int paralysisStacks = 0,
        AttackWeaponSnapshot? weapon = null, AttackWeaponSnapshot? offhand = null, bool hasSwift = false)
    {
        Skill skill = SkillDatabase.Default.Find(skillId)!;
        return CalculatorComputation.Compute(new CalculatorComputationInput(
            BuildAffixList.Empty, 95, 90, 100, 100, 100, skill.Id, 0, skill, 20, weapon ?? TestWeapon,
            HeroTraits: snapshot, IsMonsterParalyzed: isMonsterParalyzed,
            MonsterParalysisStacks: paralysisStacks, OffhandWeapon: offhand,
            Statuses: hasSwift ? new StatusConfig(CharacterSwift: true) : null));
    }

    // ---------- 电光猫影 ----------

    [Fact]
    public void LightningShadow_BaseParalysisEffectAndArtificialMoon()
    {
        BuildState state = CreateState(EricaTraitCalculator.LightningShadowHeroId, EricaTraitCalculator.PlatingId);
        HeroTraitSnapshot snap = Snapshot(state, baseRank: 5);

        EricaTraitEffects effects = EricaTraitCalculator.BuildEffects(snap)!;
        Assert.True(effects.IsLightningShadow);
        Assert.Equal(3, effects.ExtraParalysisStacks);
        Assert.Contains(effects.SummaryContributions, c => c.CustomLabel == "机制说明");

        CalculatorComputationResult result = Compute(snap, "Electrifying_Shot");
        // 基础 Lv5 +68%，电镀狸纹 Lv5 +40%，野性电光（60 级唯一候选，强制激活）15% 移速 × 0.4% = +6% → +114%
        Assert.Equal(114, result.StatResults[CalcAffixStatRow.ParalysisEffect].ResultValue, 4);
        Assert.Contains(result.StatResults[CalcAffixStatRow.ParalysisEffect].Contributions,
            c => c.CustomLabel == "野性电光" && Math.Abs(c.TotalValue - 6) < 1e-6);
        Assert.Contains(result.StatResults[CalcAffixStatRow.ParalysisEffect].Contributions,
            c => c.CustomLabel == "电光猫影" && Math.Abs(c.TotalValue - 68) < 1e-6);
        Assert.Contains(result.StatResults[CalcAffixStatRow.ParalysisEffect].Contributions,
            c => c.CustomLabel == "电镀狸纹" && Math.Abs(c.TotalValue - 40) < 1e-6);
        // 人造月亮 Lv5：最近施加过麻痹 → +15% 移速
        Assert.Equal(6.5 * 1.15, result.StatResults[CalcAffixStatRow.MoveSpeed].ResultValue, 4);
    }

    [Fact]
    public void LightningShadow_SparkleWildSprint_FeedParalysisMoveSpeedAndExtraDamage()
    {
        BuildState state = CreateState(
            EricaTraitCalculator.LightningShadowHeroId,
            EricaTraitCalculator.SparkleId, EricaTraitCalculator.WildSparkId, EricaTraitCalculator.SprintId);
        HeroTraitSnapshot snap = Snapshot(state);

        // 电光层数 3 + 4 = 7；每层 7% 移速 = 49%，人造月亮 +15%，猫驰电掣 10 层 ×2% = +20% → 合计 +84%
        Assert.Equal(7, EricaTraitCalculator.ExtraParalysisStacksAt(snap));
        CalculatorComputationResult result = Compute(snap, "Electrifying_Shot");
        Assert.Equal(6.5 * 1.84, result.StatResults[CalcAffixStatRow.MoveSpeed].ResultValue, 4);
        // 基础 +68%，野性电光 84 × 0.4 = +33.6%（上限 120）→ +101.6%
        Assert.Equal(68 + 33.6, result.StatResults[CalcAffixStatRow.ParalysisEffect].ResultValue, 4);
        Assert.Contains(result.StatResults[CalcAffixStatRow.ParalysisEffect].Contributions,
            c => c.CustomLabel == "野性电光" && Math.Abs(c.TotalValue - 33.6) < 1e-6);
        // 猫驰电掣 10 层 × 3% = 额外 +30% 伤害
        Assert.Contains(result.StatResults[CalcAffixStatRow.ExtraDamageBonus].Contributions,
            c => c.CustomLabel == "猫驰电掣" && Math.Abs(c.TotalValue - 30) < 1e-6);
    }

    [Fact]
    public void LightningShadow_WildSparkCap_And_ChargeEquationStacks()
    {
        BuildState state = CreateState(
            EricaTraitCalculator.LightningShadowHeroId,
            EricaTraitCalculator.WildSparkId, EricaTraitCalculator.ChargeEquationId);
        HeroTraitSnapshot snap = Snapshot(state);

        // 710032 蓄电方程：猫猫灵影持续触发，麻痹层数叠满 10 层
        Assert.Equal(10, EricaTraitCalculator.ExtraParalysisStacksAt(snap));
        Assert.Equal(10, AffixStatCalculator.ResolveExtraParalysisStacks(BuildAffixList.Empty, null,
            HeroTraitEffectBuilder.Build(snap, BuildAffixList.Empty, null)));

        // 野性电光上限 120%：移动速度总加成需达到 300%
        Assert.Equal(120, EricaTraitCalculator.WildSparkParalysisBonusAt(5, 500), 6);
        Assert.Equal(0, EricaTraitCalculator.WildSparkParalysisBonusAt(0, 500), 6);

        CalculatorComputationResult result = Compute(snap, "Electrifying_Shot");
        // 基础 +68% + 蓄电方程 10 × 5% = +50% + 野性电光 15 × 0.4 = +6% → +124%
        Assert.Equal(68 + 50 + 6, result.StatResults[CalcAffixStatRow.ParalysisEffect].ResultValue, 4);
    }

    [Fact]
    public void LightningShadow_ExtraParalysisStacks_IncreaseLightningDps()
    {
        BuildState state = CreateState(EricaTraitCalculator.LightningShadowHeroId);
        HeroTraitSnapshot snap = Snapshot(state);
        CalculatorComputationResult result = Compute(snap, "Electrifying_Shot", isMonsterParalyzed: true);
        double effect = result.StatResults[CalcAffixStatRow.ParalysisEffect].ResultValue;
        Assert.Equal(74, effect, 4);
        Assert.Equal(5 * (1 + effect / 100.0) * 3, result.Dps!.Paralysis?.ExtraDamagePercent ?? 0, 6);
    }

    [Fact]
    public void LightningShadow_RevivalNote_IsRegistered()
    {
        BuildState state = CreateState(EricaTraitCalculator.LightningShadowHeroId);
        state.Memories.SetRevivalAffix(MemoryKind.Origin,
            MemoryRevivalDatabase.Default.Find(EricaTraitCalculator.CatTailChargeRevivalId)!);
        HeroTraitSnapshot snap = Snapshot(state);
        Assert.Contains(EricaTraitCalculator.BuildEffects(snap)!.SummaryContributions,
            c => c.CustomLabel == "追忆复苏");
    }

    // ---------- 寻仇之刺 ----------

    [Fact]
    public void VendettasSting_BaseAttackDamage_And_RelentlessMultiplier()
    {
        BuildState state = CreateState(EricaTraitCalculator.VendettasStingHeroId);
        HeroTraitSnapshot baseSnap = Snapshot(state, baseRank: 5);
        // 基础 Lv5 +25% + 人造月亮 +10% = +35% 额外攻击伤害
        CalculatorComputationResult baseResult = Compute(baseSnap, "Crescent_Slash");
        Assert.Contains(baseResult.StatResults[CalcAffixStatRow.AttackDamage].Contributions,
            c => c.CustomLabel == "寻仇之刺" && Math.Abs(c.TotalValue - 35) < 1e-6);

        BuildState traceState = CreateState(EricaTraitCalculator.VendettasStingHeroId, EricaTraitCalculator.ShadowTraceId);
        HeroTraitSnapshot traceSnap = Snapshot(traceState);
        EricaTraitEffects traceEffects = EricaTraitCalculator.BuildEffects(traceSnap)!;
        Assert.True(traceEffects.IsVendettasSting);
        Assert.Equal(1.99, traceEffects.RelentlessEffectMultiplier, 6);
        CalculatorComputationResult traceResult = Compute(traceSnap, "Crescent_Slash");
        Assert.Contains(traceResult.StatResults[CalcAffixStatRow.AttackDamage].Contributions,
            c => c.CustomLabel == "寻仇之刺" && Math.Abs(c.TotalValue - 35 * 1.99) < 1e-6);
        // 疾影潜踪 Lv5：无尽寻仇期间对劲敌额外 +90% 伤害
        Assert.Contains(traceResult.StatResults[CalcAffixStatRow.ExtraDamageBonus].Contributions,
            c => c.CustomLabel == "疾影潜踪" && Math.Abs(c.TotalValue - 90) < 1e-6);
    }

    [Fact]
    public void VendettasSting_Brink_AgilityBlessingsScaleRelentlessEffect()
    {
        BuildState state = CreateState(EricaTraitCalculator.VendettasStingHeroId, EricaTraitCalculator.BrinkId);
        HeroTraitSnapshot snap = Snapshot(state);
        var blessings = new BlessingSnapshot(false, 0, false, 0, true, 4);
        // 灵动 4 层 × 40% = 160% 凌厉效果 → 倍率 2.6
        Assert.Equal(2.6, EricaTraitCalculator.RelentlessEffectMultiplierAt(snap, blessings), 6);
        EricaTraitEffects effects = EricaTraitCalculator.BuildEffects(snap, blessings)!;
        Assert.Equal(35 * 2.6, effects.AttackDamageContributions[0].TotalValue, 6);
        Assert.Contains(effects.SummaryContributions, c => c.CustomLabel == "命悬一线");
    }

    [Fact]
    public void VendettasSting_DualWieldSameAndDifferentWeaponTypes()
    {
        BuildState state = CreateState(
            EricaTraitCalculator.VendettasStingHeroId,
            EricaTraitCalculator.TwinBladeId, EricaTraitCalculator.CatFuryId);
        List<EquipmentDefinition> oneHanded = EquipmentDatabase.Default.Equipments
            .Where(e => e.Category == EquipmentCategory.OneHand)
            .DistinctBy(e => e.Id).ToList();
        Assert.True(oneHanded.Count >= 2);
        EquipmentInstance w1 = state.Equipment.Add(oneHanded[0].Id, 100,
            EquipmentBaseDatabase.Default.ByTypeId(oneHanded[0].Id).First().Id);
        EquipmentInstance w2 = state.Equipment.Add(oneHanded[1].Id, 100,
            EquipmentBaseDatabase.Default.ByTypeId(oneHanded[1].Id).First().Id);
        Assert.True(state.Equipment.Equip(w1.InstanceId, EquipmentLoadout.Weapon1Slot));
        Assert.True(state.Equipment.Equip(w2.InstanceId, EquipmentLoadout.Weapon2Slot));

        HeroTraitSnapshot different = Snapshot(state);
        Assert.True(different.IsDualWielding);
        Assert.False(different.IsDualWieldSameType);
        CalculatorComputationResult diffResult = Compute(different, "Crescent_Slash");
        Assert.Contains(diffResult.StatResults[CalcAffixStatRow.AttackDamage].Contributions,
            c => c.CustomLabel == "双刃齐下" && Math.Abs(c.TotalValue - 30) < 1e-6);
        Assert.Contains(diffResult.StatResults[CalcAffixStatRow.AttackDamage].Contributions,
            c => c.CustomLabel == "猫不可忍" && Math.Abs(c.TotalValue - 20) < 1e-6);

        Assert.True(state.Equipment.Equip(w1.InstanceId, EquipmentLoadout.Weapon2Slot));
        HeroTraitSnapshot same = Snapshot(state);
        Assert.True(same.IsDualWieldSameType);
        CalculatorComputationResult sameResult = Compute(same, "Crescent_Slash");
        Assert.Contains(sameResult.StatResults[CalcAffixStatRow.AttackCritChance].Contributions,
            c => c.CustomLabel == "猫不可忍" && Math.Abs(c.TotalValue - 150) < 1e-6);
        Assert.DoesNotContain(sameResult.StatResults[CalcAffixStatRow.AttackDamage].Contributions,
            c => c.CustomLabel == "猫不可忍");
    }

    [Fact]
    public void VendettasSting_Leisure_SwiftAttackSpeed_And_RevivalNote()
    {
        BuildState state = CreateState(EricaTraitCalculator.VendettasStingHeroId, EricaTraitCalculator.LeisureId);
        state.Memories.SetRevivalAffix(MemoryKind.Origin,
            MemoryRevivalDatabase.Default.Find(EricaTraitCalculator.VengefulPhantomRevivalId)!);
        HeroTraitSnapshot snap = Snapshot(state) with { HasSwift = true };

        EricaTraitEffects effects = EricaTraitCalculator.BuildEffects(snap)!;
        Assert.Single(effects.AttackSpeedContributions);
        Assert.Equal(20, effects.AttackSpeedContributions[0].TotalValue, 6);
        Assert.Contains(effects.SummaryContributions, c => c.CustomLabel == "追忆复苏");

        HeroTraitSnapshot noSwift = snap with { HasSwift = false };
        Assert.Empty(EricaTraitCalculator.BuildEffects(noSwift)!.AttackSpeedContributions);
    }
}
