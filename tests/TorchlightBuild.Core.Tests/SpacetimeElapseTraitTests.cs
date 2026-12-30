using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Memories;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 时空见证者 尤加 · 时空流逝（2026-12-30 用户确认口径）：
/// <list type="bullet">
///   <item>特性增伤倍率 M = (X% × 记录伤害1 + X% × 记录伤害2) ×（1 + 技能效果持续时间）× 时空乱流基础持续时间 2 秒 ×（1 + 时空乱流额外持续时间），仅对持续伤害有效；
///   持续秒伤 = 原持续秒伤 ×（1 + M），再乘时空剧变与时空切割的折磨。</item>
///   <item>记录伤害1 = 记录的持续伤害（占持续秒伤比例：收割系数 ≥ 1 时 1 ÷ 收割系数，否则 100%）；记录伤害2 = 记录的收割 / 额外结算伤害（1 − 记录伤害1）。</item>
///   <item>X% = 基础特性 Lv1~5（30/35/40/45/50%）+ 时空加速 5 层（每层 5/6.5/8/9.5/11%）+ 时空停滞（60/70/80/90/100%），百分比直接相加。</item>
///   <item>技能效果持续时间直接取「其他 · 技能效果持续时间」行；时空乱流持续时间 = 基础 2 秒 ×（1 + 私人宇宙 40%）×（1 + 人造月亮 25%）×（1 + 时空膨胀 50~98% 或 时空停滞 -40~-50%）。</item>
///   <item>直击 / 召唤物模式、其他英雄：倍率恒为 1，行显示 "--"。</item>
/// </list>
/// 测试只携带指定追忆（不携默认三条）：追忆同时决定 45 / 60 / 75 组是否激活及「60 级唯一候选 → 时空切割强制选中」。
/// </summary>
public class SpacetimeElapseTraitTests
{
    private const string HeroId = "Spacetime_Elapse";
    private const string AccelerateId = "1310011";   // 45 时空加速
    private const string UpheavalId = "1310012";     // 45 时空剧变
    private const string CutId = "1310021";          // 60 时空切割（该组唯一候选，携带守己追忆即强制选中）
    private const string StagnationId = "1310031";   // 75 时空停滞
    private const string ExpansionId = "1310032";    // 75 时空膨胀
    private const string OtherWorldId = "500201000"; // 追忆复苏：致另一个时空的我
    private const string PrivateUniverseId = "500201100"; // 追忆复苏：私人宇宙

    private static readonly Skill Flames = SkillDatabase.Default.Find("Path_of_Flames")!; // 烈焰之径：火焰持续点伤 932（Lv.20）
    private const string ReapHalf = "造成持续伤害时，收割 0.5 秒持续伤害";

    /// <summary>
    /// 构造测试用 BuildState：只携带 <paramref name="carried"/> 指定的那一条追忆（null 表示不携带任何追忆），
    /// 不调用 SelectDefaults，避免默认追忆自动点亮 45 / 60 / 75 节点；随后按 <paramref name="selectedTraitIds"/> 显式点选。
    /// </summary>
    private static BuildState NewState(MemoryKind? carried = null, params string[] selectedTraitIds)
    {
        var state = new BuildState { SelectedHeroId = HeroId, Level = 90 };
        Hero hero = HeroDatabase.Default.Find(HeroId)!;
        Func<MemoryKind, bool> isCarried = carried is null ? _ => false : kind => kind == carried.Value;
        var selection = new HeroTraitSelection(hero, state.Level, isCarried);
        state.HeroTraits = selection;
        foreach (string id in selectedTraitIds)
        {
            Assert.True(selection.Select(id));
        }

        return state;
    }

    private static BuildAffixList ListOf(params string[] texts)
    {
        var lines = texts.Select(t => new BuildAffixLine("前缀 1", "T2", "测试", t, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("装备", "武器1", "测试物品", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static HeroTraitSnapshot WithRank(HeroTraitSnapshot snapshot, string traitId, int rank)
        => snapshot with
        {
            ActiveTraits = snapshot.ActiveTraits
                .Select(t => string.Equals(t.Trait.Id, traitId, StringComparison.Ordinal) ? t with { Rank = rank } : t)
                .ToList(),
        };

    private static CalculatorComputationResult Compute(
        BuildState state, BuildAffixList list, DamageCalcMode mode = DamageCalcMode.Dot, HeroTraitSnapshot? traitOverride = null)
        => CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, Flames.Id, 0, Flames, 20, null,
            HeroTraits: traitOverride ?? HeroTraitSnapshot.Capture(state), CalcMode: mode));

    [Fact]
    public void BaseTraitLevel1_BaseTurbulenceTwoSeconds_OnlyInDotMode_AndNotForHitOrSummon()
    {
        BuildState state = NewState();
        BuildAffixList list = ListOf(ReapHalf);
        CalculatorComputationResult dot = Compute(state, list, DamageCalcMode.Dot);

        // 烈焰之径 932 × 收割 0.5 = 466；特性 Lv.1 记录 30% × 时空乱流基础 2 秒 = 60% → 466 × 1.6 = 745.6
        Assert.Equal(745.6, dot.Dot!.ContinuousDps, 6);
        StatAffixResult row = dot.Dot.Rows[CalcAffixStatRow.SpacetimeElapseBonus];
        Assert.Equal(60, row.ResultValue, 6);
        Assert.Equal("+60%", row.ValueText);
        Assert.Equal(1.6, row.ExtraFactor, 6);
        Assert.Contains("记录伤害1", row.ResultSubText);
        Assert.Contains("时空乱流基础持续时间 2 秒", row.ResultSubText + row.FormulaHint);

        // 直击 / 召唤物模式：特性增伤不生效（行 "--"、持续秒伤回到 466）
        foreach (DamageCalcMode mode in new[] { DamageCalcMode.Hit, DamageCalcMode.Summon })
        {
            CalculatorComputationResult other = Compute(state, list, mode);
            Assert.Equal("--", other.Dot!.Rows[CalcAffixStatRow.SpacetimeElapseBonus].ValueText);
            Assert.Equal(466, other.Dot.ContinuousDps, 6);
        }
    }

    [Fact]
    public void BaseTraitRank_UsesThirtyToFiftyPercentTable()
    {
        BuildState state = NewState();
        BuildAffixList list = ListOf(ReapHalf);
        HeroTraitSnapshot snapshot = HeroTraitSnapshot.Capture(state)!;

        // Lv1~4：记录比例 30/35/40/45%，无 人造月亮，乱流 2 秒；Lv5：记录 50% + 人造月亮（额外 +25% 乱流持续时间）→ 乱流 2 × 1.25 = 2.5 秒
        double[] recordPct = { 30, 35, 40, 45, 50 };
        for (int rank = 1; rank <= 5; rank++)
        {
            HeroTraitSnapshot ranked = snapshot with { BaseTraitRank = rank };
            CalculatorComputationResult result = Compute(state, list, DamageCalcMode.Dot, ranked);
            double turbulence = rank >= 5 ? 2.0 * 1.25 : 2.0;
            double factor = 1 + recordPct[rank - 1] / 100.0 * turbulence;
            Assert.Equal(recordPct[rank - 1], SpacetimeElapseTraitCalculator.Evaluate(ranked).RecordPercent, 6);
            Assert.Equal((factor - 1) * 100, result.Dot!.Rows[CalcAffixStatRow.SpacetimeElapseBonus].ResultValue, 6);
            Assert.Equal(466 * factor, result.Dot.ContinuousDps, 6);
        }

        // 超过 5 级按 5 级封顶（含 人造月亮）：50% × 2 × 1.25 = 125%
        CalculatorComputationResult capped = Compute(state, list, DamageCalcMode.Dot, snapshot with { BaseTraitRank = 7 });
        Assert.Equal(125, capped.Dot!.Rows[CalcAffixStatRow.SpacetimeElapseBonus].ResultValue, 6);
    }

    [Fact]
    public void SkillEffectDurationRow_MultipliesRecordBonus()
    {
        BuildState state = NewState();
        // +30% 技能效果持续时间 → 行值 30% →（1 + 0.3 × 1.3 × 2）= 1.78 → 466 × 1.78 = 829.48
        BuildAffixList list = ListOf(ReapHalf, "+30% 技能效果持续时间");
        CalculatorComputationResult result = Compute(state, list);

        Assert.Equal(30, result.StatResults[CalcAffixStatRow.SkillEffectDuration].ResultValue, 6);
        Assert.Equal(829.48, result.Dot!.ContinuousDps, 6);
        Assert.Equal(78, result.Dot.Rows[CalcAffixStatRow.SpacetimeElapseBonus].ResultValue, 6);
        Assert.Equal("+78%", result.Dot.Rows[CalcAffixStatRow.SpacetimeElapseBonus].ValueText);
    }

    [Fact]
    public void ArtificialMoon_AndExpansion_IncreaseTurbulenceDuration()
    {
        BuildState state = NewState(MemoryKind.Progress, ExpansionId);
        BuildAffixList list = ListOf(ReapHalf);
        HeroTraitSnapshot snapshot = WithRank(HeroTraitSnapshot.Capture(state)!, ExpansionId, 5);

        // 基础 Lv.5（人造月亮 +25% 时空乱流持续时间）× X 50%：乱流 2 × 1.25 = 2.5 秒 → 1 + 0.5 × 2.5 = 2.25 → 466 × 2.25 = 1048.5
        HeroTraitSnapshot moonOnly = snapshot with
        {
            BaseTraitRank = 5,
            ActiveTraits = snapshot.ActiveTraits.Where(t => t.Trait.Id != ExpansionId).ToList(),
        };
        CalculatorComputationResult moon = Compute(state, list, DamageCalcMode.Dot, moonOnly);
        Assert.Equal(2.25, moon.Dot!.Rows[CalcAffixStatRow.SpacetimeElapseBonus].ExtraFactor, 6);
        Assert.Equal(1048.5, moon.Dot.ContinuousDps, 6);

        // 时空膨胀 Lv.5：额外 +98% → 乱流 2 × 1.25 × 1.98 = 4.95 秒 → 1 + 0.5 × 4.95 = 3.475
        CalculatorComputationResult expansion = Compute(state, list, DamageCalcMode.Dot, snapshot with { BaseTraitRank = 5 });
        Assert.Equal(3.475, expansion.Dot!.Rows[CalcAffixStatRow.SpacetimeElapseBonus].ExtraFactor, 6);
        Assert.Equal(466 * 3.475, expansion.Dot.ContinuousDps, 6);
    }

    [Fact]
    public void Stagnation_ReducesTurbulenceDuration_AndAddsRecordPercent()
    {
        // 时空停滞 Lv.5：额外 -50% 乱流持续时间、+100% 记录 → X = 50 + 100 = 150；乱流 2 × 1.25 × 0.5 = 1.25 秒
        // 特性倍率 1 + 1.5 × 1.25 = 2.875 → 466 × 2.875 = 1339.75
        BuildState state = NewState(MemoryKind.Progress, StagnationId);
        HeroTraitSnapshot snapshot = WithRank(HeroTraitSnapshot.Capture(state)!, StagnationId, 5) with { BaseTraitRank = 5 };
        CalculatorComputationResult result = Compute(state, ListOf(ReapHalf), DamageCalcMode.Dot, snapshot);

        Assert.Equal(2.875, result.Dot!.Rows[CalcAffixStatRow.SpacetimeElapseBonus].ExtraFactor, 6);
        Assert.Equal(150, SpacetimeElapseTraitCalculator.Evaluate(snapshot).RecordPercent, 6);
        Assert.Equal(187.5, result.Dot.Rows[CalcAffixStatRow.SpacetimeElapseBonus].ResultValue, 6);
        Assert.Equal(466 * 2.875, result.Dot.ContinuousDps, 6);
    }

    [Fact]
    public void Accelerate_AddsRecordPercent_Upheaval_AddsIndependentExtraFactor()
    {
        BuildAffixList list = ListOf(ReapHalf);

        // 时空加速 Lv.5：每层 +11% × 5 层 = +55%，与基础 30% 直接相加 → X = 85% → 85% × 2 秒 = 170% → 466 × 2.7 = 1258.2
        BuildState accelerateState = NewState(MemoryKind.Origin, AccelerateId);
        HeroTraitSnapshot accelerate = WithRank(HeroTraitSnapshot.Capture(accelerateState)!, AccelerateId, 5);
        CalculatorComputationResult acc = Compute(accelerateState, list, DamageCalcMode.Dot, accelerate);
        Assert.Equal(170, acc.Dot!.Rows[CalcAffixStatRow.SpacetimeElapseBonus].ResultValue, 6);
        Assert.Equal(466 * 2.7, acc.Dot.ContinuousDps, 6);

        // 时空剧变 Lv.5：扭曲时空持续期间额外 +58% 持续伤害（独立额外乘区）→ 1.6 × 1.58 = 2.528
        BuildState upheavalState = NewState(MemoryKind.Origin, UpheavalId);
        HeroTraitSnapshot upheaval = WithRank(HeroTraitSnapshot.Capture(upheavalState)!, UpheavalId, 5);
        CalculatorComputationResult up = Compute(upheavalState, list, DamageCalcMode.Dot, upheaval);
        Assert.Equal(2.528, up.Dot!.Rows[CalcAffixStatRow.SpacetimeElapseBonus].ExtraFactor, 6);
        Assert.Equal(466 * 2.528, up.Dot.ContinuousDps, 6);
    }

    [Fact]
    public void Cut_AddsTormentFullStacks_AndDamageReduction()
    {
        // 携带守己追忆时 60 级组唯一候选「时空切割」强制选中
        BuildState state = NewState(MemoryKind.Discipline);
        HeroTraitSnapshot snapshot = WithRank(HeroTraitSnapshot.Capture(state)!, CutId, 5);
        Assert.Contains(snapshot.ActiveTraits, t => t.Trait.Id == CutId);

        // 时空切割 Lv.5：折磨满 3 层 × 每层 5% = +15%（独立额外乘区）→ 1.6 × 1.15 = 1.84
        CalculatorComputationResult result = Compute(state, ListOf(ReapHalf), DamageCalcMode.Dot, snapshot);
        Assert.Equal(1.84, result.Dot!.Rows[CalcAffixStatRow.SpacetimeElapseBonus].ExtraFactor, 6);
        Assert.Equal(466 * 1.84, result.Dot.ContinuousDps, 6);

        // 扭曲时空持续期间额外 -24% 受到的伤害 → 并入通用减伤行
        StatAffixResult reduction = result.StatResults[CalcAffixStatRow.DamageReduction];
        Assert.Contains(reduction.Contributions, c => c.CustomLabel == "时空切割减伤" && Math.Abs(c.Value + 24) < 1e-9);

        // +80% 折磨效果：折磨实际效果 ×1.8 → 15% × 1.8 = 27% → 1.6 × 1.27 = 2.032
        CalculatorComputationResult boosted = Compute(state, ListOf(ReapHalf, "+80% 折磨效果"), DamageCalcMode.Dot, snapshot);
        Assert.Equal(2.032, boosted.Dot!.Rows[CalcAffixStatRow.SpacetimeElapseBonus].ExtraFactor, 6);
        Assert.Equal(466 * 2.032, boosted.Dot.ContinuousDps, 6);
    }

    [Fact]
    public void OtherWorldRevival_AddsHalfSecondReapPerSecond_AndPrivateUniverseAddsTurbulenceDuration()
    {
        // 致另一个时空的我：收割 1 秒 / 2 秒回复 → 平均每秒 +0.5 秒收割 → 基础收割 1.0，DPS = 932 × 1.0 × 1.6 = 1491.2
        BuildState otherWorldState = NewState();
        MemoryRevivalAffixDefinition? otherWorld = MemoryRevivalDatabase.Default.Find(OtherWorldId);
        Assert.NotNull(otherWorld);
        otherWorldState.Memories.SetRevivalAffix(MemoryKind.Origin, otherWorld!);
        CalculatorComputationResult otherWorldResult = Compute(otherWorldState, ListOf(ReapHalf));
        Assert.Equal(1.0, otherWorldResult.Dot!.BaseReapSecondsPerSecond, 6);
        Assert.Contains(otherWorldResult.Dot.Rows[CalcAffixStatRow.DotBaseReapSecondsPerSecond].Contributions,
            c => c.CustomLabel == "致另一个时空的我" && Math.Abs(c.Value - 0.5) < 1e-9);
        Assert.Equal(932 * 1.0 * 1.6, otherWorldResult.Dot.ContinuousDps, 6);

        // 私人宇宙：+40% 时空乱流持续时间（普通）→ 乱流 2 × 1.4 = 2.8 秒 → 1 + 0.3 × 2.8 = 1.84 → 466 × 1.84 = 857.44
        BuildState privateUniverseState = NewState();
        MemoryRevivalAffixDefinition? privateUniverse = MemoryRevivalDatabase.Default.Find(PrivateUniverseId);
        Assert.NotNull(privateUniverse);
        privateUniverseState.Memories.SetRevivalAffix(MemoryKind.Origin, privateUniverse!);
        CalculatorComputationResult privateUniverseResult = Compute(privateUniverseState, ListOf(ReapHalf));
        Assert.Equal(1.84, privateUniverseResult.Dot!.Rows[CalcAffixStatRow.SpacetimeElapseBonus].ExtraFactor, 6);
        Assert.Equal(466 * 1.84, privateUniverseResult.Dot.ContinuousDps, 6);
    }

    [Fact]
    public void RecordShares_SplitBetweenDotAndHarvest_AndSumToOne()
    {
        // 收割 2 秒 → 收割系数 2.0 ≥ 1：记录伤害1 = 1 ÷ 2 = 50%，记录伤害2 = 50% → 30% × 2 秒 = 60% → 932 × 2.0 × 1.6
        CalculatorComputationResult result = Compute(NewState(), ListOf("造成持续伤害时，收割 2 秒持续伤害"));
        Assert.Equal(2.0, result.Dot!.ReapCoefficient, 6);
        StatAffixResult row = result.Dot.Rows[CalcAffixStatRow.SpacetimeElapseBonus];
        Assert.Contains("记录伤害1（持续伤害占比）50%", row.ResultSubText);
        Assert.Contains("记录伤害2（收割与额外结算占比）50%", row.ResultSubText);
        Assert.Equal(1.6, row.ExtraFactor, 6);
        Assert.Equal(932 * 2.0 * 1.6, result.Dot.ContinuousDps, 6);
    }

    [Fact]
    public void OtherHero_IsNotAffected_AndRowStaysPlaceholder()
    {
        var state = new BuildState { SelectedHeroId = "Anger", Level = 90 };
        Hero hero = HeroDatabase.Default.Find("Anger")!;
        var selection = new HeroTraitSelection(hero, state.Level, _ => false);
        state.HeroTraits = selection;

        BuildAffixList list = ListOf(ReapHalf);
        CalculatorComputationResult result = Compute(state, list);
        Assert.Equal("--", result.Dot!.Rows[CalcAffixStatRow.SpacetimeElapseBonus].ValueText);
        Assert.Equal(0, result.Dot.Rows[CalcAffixStatRow.SpacetimeElapseBonus].ResultValue, 6);
        Assert.Equal(1.0, result.Dot.Rows[CalcAffixStatRow.SpacetimeElapseBonus].ExtraFactor, 6);
        // 非时空流逝英雄的持续秒伤不乘时空流逝倍率（仅受其自身英雄特性影响）
        Assert.DoesNotContain("时空流逝·特性增伤 ×", result.Dot.Rows[CalcAffixStatRow.ContinuousDps].ResultSubText);
    }

    [Fact]
    public void Evaluate_UsesConfirmedFormulaAndAdditiveRecordPercent()
    {
        BuildState state = NewState(MemoryKind.Origin, AccelerateId);
        HeroTraitSnapshot snapshot = WithRank(HeroTraitSnapshot.Capture(state)!, AccelerateId, 5);
        SpacetimeElapseValues values = SpacetimeElapseTraitCalculator.Evaluate(snapshot);

        Assert.True(values.IsActive);
        Assert.Equal(30, values.BaseRecordPercent, 6);
        Assert.Equal(55, values.AccelerateRecordPercent, 6);
        Assert.Equal(0, values.StagnationRecordPercent, 6);
        Assert.Equal(85, values.RecordPercent, 6);
        Assert.Equal(2.0, values.TurbulenceDurationFactor, 6);
        Assert.Equal(0, values.UpheavalDotExtraPercent, 6);
        Assert.False(values.HasOtherWorldRevival);
        Assert.False(values.HasPrivateUniverseRevival);

        // 非时空流逝英雄 → Inactive
        Assert.False(SpacetimeElapseTraitCalculator.Evaluate(null).IsActive);
    }

    [Fact]
    public void TurbulenceBaseDuration_IsTwoSeconds_AndMultipliesRecordBonus()
    {
        // 时空乱流基础持续 2 秒：公式固定 ×2（用户口径 2026-12-30 补充）
        Assert.Equal(2.0, SpacetimeElapseTraitCalculator.TurbulenceBaseDurationSeconds, 6);

        BuildState state = NewState();
        HeroTraitSnapshot snapshot = HeroTraitSnapshot.Capture(state)!;
        SpacetimeElapseValues values = SpacetimeElapseTraitCalculator.Evaluate(snapshot);
        Assert.Equal(2.0, values.TurbulenceDurationFactor, 6);

        // 基础 Lv.1 记录 30% × 乱流 2 秒 = M 60% → 466 × 1.6 = 745.6，行内乘区 ×1.6
        CalculatorComputationResult result = Compute(state, ListOf(ReapHalf));
        StatAffixResult row = result.Dot!.Rows[CalcAffixStatRow.SpacetimeElapseBonus];
        Assert.Equal(1.6, row.ExtraFactor, 6);
        Assert.Equal(60, row.ResultValue, 6);
        Assert.Equal(745.6, result.Dot.ContinuousDps, 6);
        Assert.Contains("时空乱流持续时间 ×2", row.ResultSubText);

        // 叠加私人宇宙 +40%：基础 2 秒 × 1.4 = 2.8 秒（2 秒作为基数参与所有额外持续时间折算）
        MemoryRevivalAffixDefinition? privateUniverse = MemoryRevivalDatabase.Default.Find(PrivateUniverseId);
        Assert.NotNull(privateUniverse);
        state.Memories.SetRevivalAffix(MemoryKind.Origin, privateUniverse!);
        SpacetimeElapseValues boosted = SpacetimeElapseTraitCalculator.Evaluate(HeroTraitSnapshot.Capture(state)!);
        Assert.Equal(2.8, boosted.TurbulenceDurationFactor, 6);
    }
}
