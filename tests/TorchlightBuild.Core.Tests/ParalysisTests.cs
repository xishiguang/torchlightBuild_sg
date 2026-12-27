using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 麻痹机制：
/// 怪物被麻痹（配置项，默认不勾选，层数 1–10 默认 10）+ 词缀「麻痹效果」；
/// 每层使敌人受到的闪电伤害额外 +5% × 实际麻痹效果（基础 100% + 麻痹效果% 折算），
/// 层数线性相加，上限 10 层；为独立额外乘区且仅作用于闪电元素。
/// </summary>
public class ParalysisTests
{
    private static readonly Skill ChromaticShot = SkillDatabase.Default.Find("Chromatic_Shot")!; // 五彩魔矢：法术，面板 498-831 物理、倍率 123%

    private static BuildAffixList ListOf(params string[] texts)
    {
        var group = new BuildAffixGroup(
            "装备", "测试", "测试装备", string.Empty, "#FFFFFF",
            texts.Select(t => new BuildAffixLine("测试", "T1", "测试词缀", t, IsEmpty: false)).ToList());
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, group.AffixCount, 0);
    }

    private static StatAffixResult Row(CalcAffixStatRow row, BuildAffixList list)
        => AffixStatCalculator.Calculate(list, 0, 0, 0)[row];

    [Fact]
    public void Snapshot_Formula_ScalesWithStacksAndEffect_AndClampsAt10()
    {
        // 无麻痹效果加成：每层 5%，10 层额外 +50% → ×1.5
        ParalysisSnapshot ten = ParalysisSnapshot.Build(isActive: true, stacks: 10, effectPercent: 100);
        Assert.True(ten.IsActive);
        Assert.Equal(10, ten.Stacks);
        Assert.Equal(100, ten.EffectPercent, 6);
        Assert.Equal(5, ten.PerStackPercent, 6);
        Assert.Equal(50, ten.ExtraDamagePercent, 6);
        Assert.Equal(1.5, ten.Factor, 6);

        // 1 层 → +5% ×1.05；5 层 → +25% ×1.25
        Assert.Equal(1.05, ParalysisSnapshot.Build(true, 1, 100).Factor, 6);
        Assert.Equal(1.25, ParalysisSnapshot.Build(true, 5, 100).Factor, 6);

        // 实际麻痹效果 180%（+20% 与额外 +50%）：每层 9%，10 层额外 +90% → ×1.9
        ParalysisSnapshot boosted = ParalysisSnapshot.Build(true, 10, 180);
        Assert.Equal(9, boosted.PerStackPercent, 6);
        Assert.Equal(90, boosted.ExtraDamagePercent, 6);
        Assert.Equal(1.9, boosted.Factor, 6);

        // 层数超过上限按 10 封顶
        Assert.Equal(10, ParalysisSnapshot.Build(true, 25, 100).Stacks);
        Assert.Equal(1.5, ParalysisSnapshot.Build(true, 25, 100).Factor, 6);

        // 未勾选：不生效，层数归 0、乘区 ×1
        ParalysisSnapshot off = ParalysisSnapshot.Build(false, 10, 180);
        Assert.False(off.IsActive);
        Assert.Equal(0, off.Stacks);
        Assert.Equal(0, off.ExtraDamagePercent, 6);
        Assert.Equal(1, off.Factor, 6);
    }

    [Fact]
    public void ParalysisEffectRow_NetGain_AndMultipliesExtra()
    {
        StatAffixResult one = Row(CalcAffixStatRow.ParalysisEffect, ListOf("+20% 麻痹效果"));
        Assert.Equal("20%", one.ValueText);
        Assert.Equal(20, one.ResultValue, 6);
        Assert.Single(one.Contributions);

        // 区间取上限：(11-14)% → 14%
        Assert.Equal("14%", Row(CalcAffixStatRow.ParalysisEffect, ListOf("+(11-14)% 麻痹效果")).ValueText);

        // (100 + 20) × (1 + 50%) = 180 → 净增益 80%
        StatAffixResult mixed = Row(CalcAffixStatRow.ParalysisEffect, ListOf("+20% 麻痹效果", "额外 +50% 麻痹效果"));
        Assert.Equal("80%", mixed.ValueText);
        Assert.Equal(80, mixed.ResultValue, 6);
        Assert.Equal(1.5, mixed.ExtraFactor, 6);
        Assert.Equal(2, mixed.Contributions.Count);
    }

    [Fact]
    public void ParalysisEffectRow_ExcludesConditionalSkillAndAuraTexts()
    {
        BuildAffixList excluded = ListOf(
            "(-55–-45)% 受到麻痹效果",
            "如果最近消耗过灵动祝福，+50% 麻痹效果",
            "闪电伤害暴击时，额外 +(20-30)% 麻痹效果，持续 2 秒",
            "猫猫灵影施加麻痹时，敌人每有一层麻痹，艾瑞卡额外 +5% 麻痹效果，最多叠加 10 层，再次施放猫猫灵影时刷新",
            "范围内的所有传奇中型天赋还获得： +15% 麻痹效果",
            "每有 +1% 移动速度，额外 0.4% 麻痹效果，最多 +80%",
            "麻痹基础效果转换为：额外 +11% 受到的闪电伤害");
        StatAffixResult result = Row(CalcAffixStatRow.ParalysisEffect, excluded);
        Assert.Equal("0%", result.ValueText);
        Assert.Empty(result.Contributions);
    }

    [Fact]
    public void Computation_ParalysisBoost_AppliesOnlyToLightning_AndUsesEffectScaling()
    {
        // 五彩魔矢面板物理 + 法术附加 10-30 闪电（均值 20）：同时存在物理与闪电元素
        BuildAffixList list = ListOf("法术附加 10 - 30 点闪电伤害", "+20% 麻痹效果", "额外 +50% 麻痹效果");
        var baseInput = new CalculatorComputationInput(
            list, 90, 90, 0, 0, 0, ChromaticShot.Id, 0, ChromaticShot, 20, null, null,
            GameConstants.DefaultMonsterArmor, GameConstants.DefaultMonsterResistancePercent,
            SkillHitMode.OneProjectile, null);

        CalculatorComputationResult off = CalculatorComputation.Compute(baseInput);
        CalculatorComputationResult on10 = CalculatorComputation.Compute(baseInput with
        {
            IsMonsterParalyzed = true,
            MonsterParalysisStacks = 10,
        });
        CalculatorComputationResult on3 = CalculatorComputation.Compute(baseInput with
        {
            IsMonsterParalyzed = true,
            MonsterParalysisStacks = 3,
        });

        // 麻痹效果行：(100 + 20) × 1.5 = 180 → 行值净增益 80%
        Assert.Equal("80%", on10.StatResults[CalcAffixStatRow.ParalysisEffect].ValueText);

        DpsElementResult lightningOff = off.Dps!.Elements.Single(e => e.Index == BasicFlatElements.Lightning);
        DpsElementResult lightningOn10 = on10.Dps!.Elements.Single(e => e.Index == BasicFlatElements.Lightning);
        DpsElementResult lightningOn3 = on3.Dps!.Elements.Single(e => e.Index == BasicFlatElements.Lightning);
        DpsElementResult physicalOff = off.Dps.Elements.Single(e => e.Index == BasicFlatElements.Physical);
        DpsElementResult physicalOn10 = on10.Dps.Elements.Single(e => e.Index == BasicFlatElements.Physical);

        Assert.True(lightningOff.Dps > 0);
        Assert.Equal(1, lightningOff.ParalysisFactor, 6);
        // 实际麻痹效果 180% → 每层 9%：10 层 ×1.9；3 层 +27% ×1.27
        Assert.Equal(1.9, lightningOn10.ParalysisFactor, 6);
        Assert.Equal(1.27, lightningOn3.ParalysisFactor, 6);
        Assert.Equal(lightningOff.Dps * 1.9, lightningOn10.Dps, 6);
        Assert.Equal(lightningOff.Dps * 1.27, lightningOn3.Dps, 6);

        // 物理元素不受影响
        Assert.Equal(1, physicalOn10.ParalysisFactor, 6);
        Assert.Equal(physicalOff.Dps, physicalOn10.Dps, 6);

        // 总秒伤只增加闪电元素的增量
        Assert.Equal(off.Dps.TotalDps + (lightningOn10.Dps - lightningOff.Dps), on10.Dps.TotalDps, 6);

        // 逐元素仅闪电记录因子；公式提示与状态快照反映麻痹口径
        Assert.All(on10.Dps.Elements.Where(e => e.Index != BasicFlatElements.Lightning),
            e => Assert.Equal(1, e.ParalysisFactor, 6));
        Assert.True(on10.Dps.Paralysis!.IsActive);
        Assert.Equal(10, on10.Dps.Paralysis.Stacks);
        Assert.Equal(180, on10.Dps.Paralysis.EffectPercent, 6);
        Assert.Equal(1.9, on10.Dps.Paralysis.Factor, 6);
        Assert.Contains("麻痹增伤", on10.Dps.FormulaHint);
        Assert.Contains("10 层", on10.Dps.FormulaHint);

        // 关闭时乘区 ×1，快照不生效
        Assert.False(off.Dps.Paralysis!.IsActive);
        Assert.Equal(1, off.Dps.Paralysis.Factor, 6);
    }

    [Fact]
    public void BuildState_ParalysisDefaultsAndClamp_RaiseConfigurationNotification()
    {
        var state = new BuildState();
        Assert.False(state.IsMonsterParalyzed);
        Assert.Equal(GameConstants.DefaultParalysisStacks, state.MonsterParalysisStacks);
        Assert.Equal(10, state.MonsterParalysisStacks);

        var changed = new List<string?>();
        state.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        state.MonsterParalysisStacks = 15;
        Assert.Equal(10, state.MonsterParalysisStacks);
        state.MonsterParalysisStacks = 0;
        Assert.Equal(1, state.MonsterParalysisStacks);
        state.MonsterParalysisStacks = 6;
        Assert.Equal(6, state.MonsterParalysisStacks);
        state.IsMonsterParalyzed = true;

        Assert.Contains(BuildState.ConfigurationPropertyName, changed);
        Assert.Contains(nameof(BuildState.MonsterParalysisStacks), changed);
        Assert.Contains(nameof(BuildState.IsMonsterParalyzed), changed);
    }
}
