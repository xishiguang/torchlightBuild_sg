using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 2027-01-01 需求：魔灵技能模式（普通 / 强化 / 终极）、统御值阈值增伤、召唤物数量词缀、
/// 强硬层数上限行、移动类词缀（静止时 / 开始移动时 / 移动时 / 每移动，勾选配置即生效、忽略移动距离）。
/// </summary>
public class MagusModeAndMovementAffixTests
{
    private static BuildAffixList ListOf(params string[] texts)
    {
        var lines = texts.Select(t => new BuildAffixLine("前缀 1", "T2", "测试", t, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("装备", "武器1", "测试物品", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static readonly Skill FireMagus = SkillDatabase.Default.Find("Summon_Fire_Magus")!;
    private static readonly Skill FrostMagus = SkillDatabase.Default.Find("Summon_Frost_Magus")!;
    private static readonly Skill MachineGuard = SkillDatabase.Default.Find("Summon_Machine_Guard")!;
    private static readonly Skill Chromatic = SkillDatabase.Default.Find("Chromatic_Shot")!;
    private static readonly Skill Flames = SkillDatabase.Default.Find("Path_of_Flames")!;

    // ---------- 魔灵技能模式 ----------

    [Fact]
    public void MagusSkillMode_SelectsModeSkillMultiplierAndSpeed()
    {
        SummonCalculationResult normal = SummonDamageCalculator.Calculate(
            ListOf(), FireMagus, 20, 100, 100, 100, magusMode: MagusSkillMode.Normal)!;
        Assert.Equal(110, normal.SkillMultiplierPercent, 6);
        Assert.Equal(1.25, normal.Speed, 6);

        // 强化技能「烈焰暴燃」未标注伤害倍率 → 回退基础技能倍率，速度取强化技能自身 1.25
        SummonCalculationResult enhanced = SummonDamageCalculator.Calculate(
            ListOf(), FireMagus, 20, 100, 100, 100, magusMode: MagusSkillMode.Enhanced)!;
        Assert.Equal(110, enhanced.SkillMultiplierPercent, 6);
        Assert.Equal(1.25, enhanced.Speed, 6);

        // 终极技能「熔火升腾」637% / 0.67
        SummonCalculationResult ultimate = SummonDamageCalculator.Calculate(
            ListOf(), FireMagus, 20, 100, 100, 100, magusMode: MagusSkillMode.Ultimate)!;
        Assert.Equal(637, ultimate.SkillMultiplierPercent, 6);
        Assert.Equal(0.67, ultimate.Speed, 6);

        // 寒冰之灵：普通 110% / 强化 300% / 终极 2064%
        Assert.Equal(110, SummonDamageCalculator.Calculate(
            ListOf(), FrostMagus, 20, 100, 100, 100, magusMode: MagusSkillMode.Normal)!.SkillMultiplierPercent, 6);
        Assert.Equal(300, SummonDamageCalculator.Calculate(
            ListOf(), FrostMagus, 20, 100, 100, 100, magusMode: MagusSkillMode.Enhanced)!.SkillMultiplierPercent, 6);
        Assert.Equal(2064, SummonDamageCalculator.Calculate(
            ListOf(), FrostMagus, 20, 100, 100, 100, magusMode: MagusSkillMode.Ultimate)!.SkillMultiplierPercent, 6);
    }

    [Fact]
    public void MagusEnhancedAndUltimateAffixes_OnlyApplyInMatchingMode()
    {
        BuildAffixList list = ListOf(
            "+100% 魔灵强化技能伤害和强化技能造成的异常伤害",
            "额外 +50% 魔灵终极技能伤害和终极技能造成的异常伤害");

        SummonCalculationResult normal = SummonDamageCalculator.Calculate(
            list, FrostMagus, 20, 100, 100, 100, magusMode: MagusSkillMode.Normal)!;
        Assert.Equal(0, normal.DamageBonusPercent, 6);
        Assert.Equal(1.0, normal.ExtraDamageFactor, 6);

        // 强化模式：+100%（普通增伤）计入强化技能词缀，终极额外词缀不计入
        SummonCalculationResult enhanced = SummonDamageCalculator.Calculate(
            list, FrostMagus, 20, 100, 100, 100, magusMode: MagusSkillMode.Enhanced)!;
        Assert.Equal(100, enhanced.DamageBonusPercent, 6);
        Assert.Equal(1.0, enhanced.ExtraDamageFactor, 6);

        // 终极模式：额外 +50% 计入额外乘区，强化词缀不计入
        SummonCalculationResult ultimate = SummonDamageCalculator.Calculate(
            list, FrostMagus, 20, 100, 100, 100, magusMode: MagusSkillMode.Ultimate)!;
        Assert.Equal(0, ultimate.DamageBonusPercent, 6);
        Assert.Equal(1.5, ultimate.ExtraDamageFactor, 6);

        // 非魔灵召唤物不吃魔灵强化 / 终极技能词缀
        SummonCalculationResult guard = SummonDamageCalculator.Calculate(
            list, MachineGuard, 20, 100, 100, 100, magusMode: MagusSkillMode.Ultimate)!;
        Assert.Equal(0, guard.DamageBonusPercent, 6);
        Assert.Equal(1.0, guard.ExtraDamageFactor, 6);
    }

    // ---------- 统御值阈值增伤 ----------

    [Fact]
    public void DominanceThreshold_AffectsConstructOrAllSummons()
    {
        BuildAffixList construct = ListOf("至少拥有 40 点统御值时，智械召唤物额外 +(53-59)% 伤害");
        // 39 点未达门槛：只有基础统御增伤（1 + 0.03 × 统御值）
        SummonCalculationResult below = SummonDamageCalculator.Calculate(
            construct, MachineGuard, 20, 100, 100, 100, dominance: 39)!;
        Assert.Equal(1 + 0.03 * 39, below.ExtraDamageFactor, 6);
        // 达到 40 点：区间 (53-59) 取上限 59%，乘入额外乘区
        SummonCalculationResult at = SummonDamageCalculator.Calculate(
            construct, MachineGuard, 20, 100, 100, 100, dominance: 40)!;
        Assert.Equal((1 + 0.03 * 40) * 1.59, at.ExtraDamageFactor, 6);
        Assert.Contains(at.Rows[CalcAffixStatRow.SummonExtraDamageBonus].Contributions,
            c => c.CustomLabel == "统御值智械增伤");
        // 魔灵不是智械，不生效
        SummonCalculationResult fire = SummonDamageCalculator.Calculate(
            construct, FireMagus, 20, 100, 100, 100, dominance: 80)!;
        Assert.Equal(1.0, fire.ExtraDamageFactor, 6);

        BuildAffixList all = ListOf("至少拥有 (70-80) 点统御值时，召唤物额外 +(45-50)% 伤害");
        SummonCalculationResult allBelow = SummonDamageCalculator.Calculate(
            all, FireMagus, 20, 100, 100, 100, dominance: 79)!;
        Assert.Equal(1.0, allBelow.ExtraDamageFactor, 6);
        SummonCalculationResult allAt = SummonDamageCalculator.Calculate(
            all, FireMagus, 20, 100, 100, 100, dominance: 80)!;
        Assert.Equal(1.5, allAt.ExtraDamageFactor, 6);
        Assert.Contains(allAt.Rows[CalcAffixStatRow.SummonExtraDamageBonus].Contributions,
            c => c.CustomLabel == "统御值召唤物增伤");
    }

    // ---------- 召唤物数量词缀 ----------

    [Fact]
    public void SummonCountThreshold_AndPerSummonAffixes()
    {
        BuildAffixList countList = ListOf("具有 (1-8) 个召唤物时，额外 +(35-36)% 召唤物伤害");
        SummonCalculationResult zero = SummonDamageCalculator.Calculate(
            countList, FireMagus, 20, 100, 100, 100, summonCount: 0)!;
        Assert.Equal(1.0, zero.ExtraDamageFactor, 6);
        // 区间 (1-8) 要求数量取上限 8
        SummonCalculationResult below = SummonDamageCalculator.Calculate(
            countList, FireMagus, 20, 100, 100, 100, summonCount: 7)!;
        Assert.Equal(1.0, below.ExtraDamageFactor, 6);
        SummonCalculationResult at = SummonDamageCalculator.Calculate(
            countList, FireMagus, 20, 100, 100, 100, summonCount: 8)!;
        Assert.Equal(1.36, at.ExtraDamageFactor, 6);
        Assert.Contains(at.Rows[CalcAffixStatRow.SummonExtraDamageBonus].Contributions,
            c => c.CustomLabel == "召唤物数量");

        BuildAffixList perSummon = ListOf("每拥有一个召唤物，额外 +20% 召唤物伤害，最多 6 层");
        SummonCalculationResult three = SummonDamageCalculator.Calculate(
            perSummon, FireMagus, 20, 100, 100, 100, summonCount: 3)!;
        Assert.Equal(1.0 + 0.20 * 3, three.ExtraDamageFactor, 6);
        SummonCalculationResult nine = SummonDamageCalculator.Calculate(
            perSummon, FireMagus, 20, 100, 100, 100, summonCount: 9)!;
        Assert.Equal(1.0 + 0.20 * 6, nine.ExtraDamageFactor, 6);
        Assert.Contains(nine.Rows[CalcAffixStatRow.SummonExtraDamageBonus].Contributions,
            c => c.CustomLabel == "召唤物数量 ×6 层");
    }

    [Fact]
    public void SummonCount_ClampsAndRoundTripsThroughTransfer()
    {
        var state = new BuildState();
        state.SummonCount = 5;
        Assert.Equal(5, state.SummonCount);
        state.SummonCount = -3;
        Assert.Equal(0, state.SummonCount);
        state.SummonCount = 200;
        Assert.Equal(99, state.SummonCount);

        var source = new BuildState { SummonCount = 7 };
        string json = BuildDataTransfer.Serialize(source);
        var copy = new BuildState();
        Assert.Empty(BuildDataTransfer.ImportJson(copy, json).Warnings);
        Assert.Equal(7, copy.SummonCount);
    }

    // ---------- 强硬层数上限 ----------

    [Fact]
    public void FortitudeCapRow_BasePlusAffix()
    {
        var empty = AdditionalStatCalculator.Calculate(ListOf());
        Assert.Equal(3, empty[CalcAffixStatRow.FortitudeCap].ResultValue, 6);

        var rows = AdditionalStatCalculator.Calculate(ListOf("+(2-3) 强硬层数上限"));
        Assert.Equal(6, rows[CalcAffixStatRow.FortitudeCap].ResultValue, 6);
        Assert.Contains(rows[CalcAffixStatRow.FortitudeCap].Contributions,
            c => c.Text.Contains("强硬层数上限", StringComparison.Ordinal));
    }

    // ---------- 移动类词缀 ----------

    [Fact]
    public void MovementAffixes_RespectStationaryAndMovingToggles()
    {
        // 未勾选「停止移动 / 正在移动」→ 任何移动类词缀都不生效
        MovementAffixEffects none = MovementAffixCalculator.Evaluate(
            ListOf("静止时， 触发 (23-30) 级瞄准，间隔 1 秒", "每移动 4 米，获得 1 层偏斜"),
            isStationary: false, isMoving: false, Chromatic);
        Assert.False(none.HasAny);
        Assert.False(none.AimActive);
        Assert.Equal(1.0, none.AimDamageFactor, 6);
        Assert.Equal(0, none.MovingDeflectionStacks);

        // 勾选「停止移动」→ 瞄准生效（区间等级取上限 30，按瞄准技能文本结算为 21 级数值），忽略间隔限制
        MovementAffixEffects stationary = MovementAffixCalculator.Evaluate(
            ListOf("静止时， 触发 (23-30) 级瞄准，间隔 1 秒"),
            isStationary: true, isMoving: false, Chromatic);
        Assert.True(stationary.AimActive);
        Assert.Equal(30, stationary.AimLevel);
        Assert.Equal(36, stationary.AimExtraDamagePercent, 6);
        Assert.Equal(36, stationary.AimExtraAilmentPercent, 6);
        Assert.Equal(16, stationary.AimSpeedPenaltyPercent, 6);
        Assert.Equal(1.36, stationary.AimDamageFactor, 6);
        Assert.Equal(1.36, stationary.AimAilmentFactor, 6);
        Assert.Equal(0, stationary.MovingDeflectionStacks);

        // 非投射物 / 射线技能：瞄准只保留攻速惩罚，不提供增伤
        MovementAffixEffects nonProjectile = MovementAffixCalculator.Evaluate(
            ListOf("静止时， 触发 (23-30) 级瞄准，间隔 1 秒"),
            isStationary: true, isMoving: false, Flames);
        Assert.True(nonProjectile.AimActive);
        Assert.Equal(1.0, nonProjectile.AimDamageFactor, 6);
        Assert.Equal(16, nonProjectile.AimSpeedPenaltyPercent, 6);
    }

    [Fact]
    public void MovingAffixes_DeflectionBriskWindStoneskinAndShieldRecover()
    {
        BuildAffixList list = ListOf(
            "每移动 4 米，获得 1 层偏斜",
            "开始移动时， 触发 (23-30) 级迅疾之风，间隔 1 秒",
            "移动时，触发 20 级石肤术，间隔 2 秒",
            "移动时，每秒回复 5% 护盾");

        // 勾选「停止移动」不触发移动类词缀
        MovementAffixEffects stationary = MovementAffixCalculator.Evaluate(list, isStationary: true, isMoving: false, Chromatic);
        Assert.Equal(0, stationary.MovingDeflectionStacks);
        Assert.False(stationary.BriskWindActive);
        Assert.False(stationary.StoneskinActive);
        Assert.Equal(0, stationary.MovingShieldRecoverPercent, 6);
        Assert.Equal(1.0, stationary.StoneskinHitTakenFactor, 6);

        // 勾选「正在移动」即生效，忽略移动距离条件
        MovementAffixEffects moving = MovementAffixCalculator.Evaluate(list, isStationary: false, isMoving: true, Chromatic);
        Assert.Equal(1, moving.MovingDeflectionStacks);
        // 未配置静止时词缀，勾选「正在移动」不会激活瞄准
        Assert.Equal(0, moving.AimLevel);
        Assert.False(moving.AimActive);

        Assert.True(moving.BriskWindActive);
        Assert.Equal(30, moving.BriskWindLevel);
        Assert.Equal(2780, moving.BriskWindEvasion, 6); // 迅疾之风 21 级文本 +2780 闪避值
        Assert.Equal(24, moving.BriskWindMoveSpeedPercent, 6); // +8% × 上限 3 层

        Assert.True(moving.StoneskinActive);
        Assert.Equal(20, moving.StoneskinLevel);
        Assert.Equal(70, moving.StoneskinAbsorbPercent, 6);
        Assert.Equal(1500, moving.StoneskinAbsorbPool);
        Assert.Equal(0.30, moving.StoneskinHitTakenFactor, 6); // 吸收 70% → 承伤 ×0.30

        Assert.Equal(5, moving.MovingShieldRecoverPercent, 6);
    }

    [Fact]
    public void MovementAffixes_FlowIntoComputation()
    {
        // 静止瞄准：投射物技能秒伤提高；勾选「正在移动」不生效
        double baseline = CalculatorComputation.Compute(new CalculatorComputationInput(
            ListOf(), 95, 90, 100, 100, 100, Chromatic.Id, 0, Chromatic, 20, null, IsStationary: true)).Dps!.TotalDps;
        BuildAffixList aim = ListOf("静止时， 触发 (23-30) 级瞄准，间隔 1 秒");
        double withAim = CalculatorComputation.Compute(new CalculatorComputationInput(
            aim, 95, 90, 100, 100, 100, Chromatic.Id, 0, Chromatic, 20, null, IsStationary: true)).Dps!.TotalDps;
        Assert.True(withAim > baseline, $"withAim={withAim} baseline={baseline}");
        double noToggle = CalculatorComputation.Compute(new CalculatorComputationInput(
            aim, 95, 90, 100, 100, 100, Chromatic.Id, 0, Chromatic, 20, null)).Dps!.TotalDps;
        Assert.Equal(baseline, noToggle, 6);

        // 移动时每秒回复 5% 护盾：计入每秒护盾回复
        CalculatorComputationResult recoveryBase = CalculatorComputation.Compute(new CalculatorComputationInput(
            ListOf(), 95, 90, 100, 100, 100, Chromatic.Id, 0, Chromatic, 20, null, IsMoving: true));
        CalculatorComputationResult recoveryMoving = CalculatorComputation.Compute(new CalculatorComputationInput(
            ListOf("移动时，每秒回复 5% 护盾"), 95, 90, 100, 100, 100, Chromatic.Id, 0, Chromatic, 20, null, IsMoving: true));
        double baseShieldRegen = recoveryBase.StatResults[CalcAffixStatRow.ShieldRegenPerSecond].ResultValue;
        double movingShieldRegen = recoveryMoving.StatResults[CalcAffixStatRow.ShieldRegenPerSecond].ResultValue;
        Assert.Equal(recoveryBase.Shield.RoundedMaxShield * 0.05, movingShieldRegen - baseShieldRegen, 4);

        // 移动时石肤术：承伤下降
        CalculatorComputationResult survivalBase = CalculatorComputation.Compute(new CalculatorComputationInput(
            ListOf(), 95, 90, 100, 100, 100, Chromatic.Id, 0, Chromatic, 20, null, IsMoving: true));
        CalculatorComputationResult survivalMoving = CalculatorComputation.Compute(new CalculatorComputationInput(
            ListOf("移动时，触发 20 级石肤术，间隔 2 秒"), 95, 90, 100, 100, 100, Chromatic.Id, 0, Chromatic, 20, null, IsMoving: true));
        Assert.True(survivalMoving.SurvivalValue.AverageDamageTakenPercent < survivalBase.SurvivalValue.AverageDamageTakenPercent);
    }
}
