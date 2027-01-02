using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 2027-01-02 未实现词缀清理（第一批）：
/// 条件类词缀配置开关（生命未满 / 移动 / 法术迸发充能 / 屏障 / 迷踪 / 周围敌人 / 生命或护盾≥50% / 激发 / 聚能层数）、
/// 每秒失去生命护盾、额外施加麻痹层数、连携终结技增幅与返还、引导上限。
/// </summary>
public class ConditionalAffixTests
{
    private static BuildAffixList ListOf(params string[] texts)
    {
        var lines = texts.Select(t => new BuildAffixLine("前缀 1", "T1", "测试", t, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("装备", "武器1", "测试物品", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static readonly Skill Flames = SkillDatabase.Default.Find("Path_of_Flames")!;
    private static readonly Skill FireMagus = SkillDatabase.Default.Find("Summon_Fire_Magus")!;

    private const string DotBaseline = "造成持续伤害时，收割 0.5 秒持续伤害";

    // ---------- 每秒回复：条件开关 ----------

    [Fact]
    public void LifeNotFullRegen_OnlyWhenSwitchedOn()
    {
        BuildAffixList list = ListOf("生命值未满时，每秒自然回复 (10-12)% 生命");
        RecoveryCalculationResult off = RecoveryCalculator.Calculate(list, 1000, 500, 500);
        RecoveryCalculationResult on = RecoveryCalculator.Calculate(list, 1000, 500, 500, isLifeNotFull: true);
        Assert.Equal(0, off.LifeRegenPerSecond.ResultValue, 6);
        Assert.Equal(120, on.LifeRegenPerSecond.ResultValue, 6); // 区间取上限 12% × 1000
    }

    [Fact]
    public void MovingRegen_OnlyWhenMoving()
    {
        BuildAffixList list = ListOf("移动时，每秒自然回复 1% 生命", "移动时，每秒自然回复 126 生命");
        RecoveryCalculationResult still = RecoveryCalculator.Calculate(list, 1000, 500, 500);
        RecoveryCalculationResult moving = RecoveryCalculator.Calculate(list, 1000, 500, 500, isMoving: true);
        Assert.Equal(0, still.LifeRegenPerSecond.ResultValue, 6);
        Assert.Equal(136, moving.LifeRegenPerSecond.ResultValue, 6); // 1% × 1000 + 126
    }

    [Fact]
    public void SpellBurstChargingRegen_OnlyWhenCharging()
    {
        BuildAffixList list = ListOf("法术迸发充能时，每秒自然回复 7% 生命", "法术迸发充能时，每秒回复 7% 护盾");
        RecoveryCalculationResult off = RecoveryCalculator.Calculate(list, 1000, 500, 500);
        RecoveryCalculationResult on = RecoveryCalculator.Calculate(list, 1000, 500, 500, isSpellBurstCharging: true);
        Assert.Equal(0, off.LifeRegenPerSecond.ResultValue, 6);
        Assert.Equal(70, on.LifeRegenPerSecond.ResultValue, 6);
        // 护盾行 = 20% × 500 基础充能 + 7% × 500 = 100 + 35
        Assert.Equal(100, off.ShieldRegenPerSecond.ResultValue, 6);
        Assert.Equal(135, on.ShieldRegenPerSecond.ResultValue, 6);
    }

    [Fact]
    public void TenacityPeriodicRegen_RequiresTenacityBlessing()
    {
        BuildAffixList list = ListOf("拥有坚韧祝福时，每 3 秒回复 25% 最大生命和魔力");
        RecoveryCalculationResult off = RecoveryCalculator.Calculate(list, 900, 600, 500);
        RecoveryCalculationResult on = RecoveryCalculator.Calculate(
            list, 900, 600, 500, blessings: new BlessingSnapshot(false, 0, true, 4, false, 0));
        Assert.Equal(0, off.LifeRegenPerSecond.ResultValue, 6);
        Assert.Equal(25.0 / 3.0 * 900 / 100.0, on.LifeRegenPerSecond.ResultValue, 6);
        // 魔力行 = 基础魔力回复（7 + 1.75% × 600） + 25/3% × 600
        double baseMana = 7 + 600 * 0.0175;
        Assert.Equal(baseMana + 25.0 / 3.0 * 600 / 100.0, on.ManaRegenPerSecond.ResultValue, 6);
    }

    [Fact]
    public void LostPoolRegen_AndLifeShieldLoss_ChangeRows()
    {
        RecoveryCalculationResult lost = RecoveryCalculator.Calculate(
            ListOf("每秒回复 (12-15)% 已损生命和护盾"), 1000, 500, 1000);
        // 默认已损失生命 50%：15% × 50% × 1000 = 75；护盾行 = 20% × 1000 = 200 基础充能 + 15% × 80% × 1000 = 120
        Assert.Equal(75, lost.LifeRegenPerSecond.ResultValue, 6);
        Assert.Equal(200 + 120, lost.ShieldRegenPerSecond.ResultValue, 6);

        RecoveryCalculationResult lost80 = RecoveryCalculator.Calculate(
            ListOf("每秒回复 (12-15)% 已损生命和护盾"), 1000, 500, 1000, lostLifePercent: 80);
        Assert.Equal(120, lost80.LifeRegenPerSecond.ResultValue, 6);
        Assert.Equal(200 + 120, lost80.ShieldRegenPerSecond.ResultValue, 6);

        RecoveryCalculationResult loss = RecoveryCalculator.Calculate(
            ListOf("每秒失去 50 点生命和 80 点护盾"), 1000, 500, 500);
        Assert.Equal(-50, loss.LifeRegenPerSecond.ResultValue, 6);
        Assert.Equal(100 - 80, loss.ShieldRegenPerSecond.ResultValue, 6);

        RecoveryCalculationResult pctLoss = RecoveryCalculator.Calculate(
            ListOf("每秒消耗 5% 当前生命与护盾"), 1000, 500, 500);
        Assert.Equal(-50, pctLoss.LifeRegenPerSecond.ResultValue, 6);
    }

    [Fact]
    public void BarrierShieldRegain_OnlyWhenBarrier()
    {
        BuildAffixList list = ListOf("当你处于屏障状态时， +(11-13)% 护盾返还");
        RecoveryCalculationResult off = RecoveryCalculator.Calculate(list, 1000, 500, 1000);
        RecoveryCalculationResult on = RecoveryCalculator.Calculate(
            list, 1000, 500, 1000, statuses: new StatusConfig(CharacterBarrier: true));
        double baseShield = 20 * 1000 / 100.0; // 200
        Assert.Equal(baseShield, off.ShieldRegenPerSecond.ResultValue, 6);
        // 返还 13% × 1000 × 80% ÷ 0.5 秒 = 208
        Assert.Equal(baseShield + 208, on.ShieldRegenPerSecond.ResultValue, 6);
    }

    [Fact]
    public void RecentCoreSkillUnused_ReducesRegainInterval()
    {
        BuildAffixList list = ListOf("+20% 生命返还", "若最近未使用过核心技能，额外 -30% 生命返还间隔");
        RecoveryCalculationResult unused = RecoveryCalculator.Calculate(list, 1000, 500, 500);
        RecoveryCalculationResult used = RecoveryCalculator.Calculate(list, 1000, 500, 500, recentCoreSkillCast: true);
        // 未使用：12%×1000×80%÷0.5 + 26%×1000×80%÷0.35 → 间隔 0.35 时返还更高
        Assert.True(unused.LifeRegenPerSecond.ResultValue > used.LifeRegenPerSecond.ResultValue);
        Assert.Equal(0.5 * 1.0, used.LifeRegainIntervalSeconds, 6);
        Assert.Equal(Math.Max(0.05, 0.5 * 0.7), unused.LifeRegainIntervalSeconds, 6);
    }

    // ---------- 持续伤害：迷踪 / 屏障 / 周围敌人 / 收割回复速度 ----------

    private static CalculatorComputationResult ComputeDot(BuildAffixList list, StatusConfig? statuses = null,
        int nearbyEnemyCount = 1, IReadOnlyList<string>? extra = null)
        => CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, Flames.Id, 0, Flames, 20, null,
            Statuses: statuses, CalcMode: DamageCalcMode.Dot, NearbyEnemyCount: nearbyEnemyCount));

    [Fact]
    public void BlurPerPointDotDamage_OnlyWhenBlurActive()
    {
        BuildAffixList list = ListOf(DotBaseline, "迷踪获得额外效果：每 1 点迷踪值， +2.5% 持续伤害");
        double without = ComputeDot(list).Dot!.ContinuousDps;
        double with = ComputeDot(list, new StatusConfig(CharacterBlur: true)).Dot!.ContinuousDps;
        Assert.Equal(3.5, with / without, 6); // 100 点 × 2.5% = +250% 普通持续伤害
    }

    [Fact]
    public void BlurPerPointExtraDotDamage_OnlyWhenBlurActive()
    {
        BuildAffixList list = ListOf(DotBaseline, "迷踪获得额外效果：每 1 点迷踪值，额外 +1% 持续伤害");
        double without = ComputeDot(list).Dot!.ContinuousDps;
        double with = ComputeDot(list, new StatusConfig(CharacterBlur: true)).Dot!.ContinuousDps;
        Assert.Equal(2.0, with / without, 6); // 100 点 × 1% 额外 = 独立乘区 ×2
    }

    [Fact]
    public void BlurPerPointAggravation_OnlyWhenBlurActive()
    {
        BuildAffixList list = ListOf(DotBaseline, "迷踪获得额外效果：每 1 点迷踪值，0.7% 加剧效果");
        Assert.Equal(0, ComputeDot(list).Dot!.AggravationEffectNetPercent, 6);
        Assert.Equal(70, ComputeDot(list, new StatusConfig(CharacterBlur: true)).Dot!.AggravationEffectNetPercent, 6);
    }

    [Fact]
    public void BarrierDotDamage_OnlyWhenBarrier()
    {
        BuildAffixList list = ListOf(DotBaseline, "当你处于屏障状态时， +(90-100)% 持续伤害");
        double without = ComputeDot(list).Dot!.ContinuousDps;
        double with = ComputeDot(list, new StatusConfig(CharacterBarrier: true)).Dot!.ContinuousDps;
        Assert.Equal(1.95, with / without, 6); // 区间均值 95%
    }

    [Fact]
    public void NearbyEnemyAggravationEffect_ScalesWithEnemyCountAndCap()
    {
        BuildAffixList list = ListOf(DotBaseline, "周围 20 米内每有一个敌人，+(18–20)% 加剧效果，上限 +120%");
        // 循环区间取均值 19%：5 个敌人 = 95%；20 个敌人封顶 120%
        Assert.Equal(0, ComputeDot(list, nearbyEnemyCount: 0).Dot!.AggravationEffectNetPercent, 6);
        Assert.Equal(95, ComputeDot(list, nearbyEnemyCount: 5).Dot!.AggravationEffectNetPercent, 6);
        Assert.Equal(120, ComputeDot(list, nearbyEnemyCount: 20).Dot!.AggravationEffectNetPercent, 6);
    }

    [Fact]
    public void PerBlessingReapSpeed_AndFixedReapSpeed()
    {
        BuildAffixList perBlessing = ListOf(DotBaseline, "每拥有 1 层任意祝福，+(30-35)% 收割回复速度，上限 12 层");
        // 无祝福：0%；12 层祝福（4/4/4）：12 × 35 = 420%
        Assert.Equal(0, ComputeDot(perBlessing).Dot!.ReapCooldownRecoveryNetPercent, 6);
        var blessings = new BlessingSnapshot(true, 4, true, 4, true, 4) { AutoFocusStacks = false };
        CalculatorComputationResult blessed = CalculatorComputation.Compute(new CalculatorComputationInput(
            perBlessing, 95, 90, 100, 100, 100, Flames.Id, 0, Flames, 20, null,
            Blessings: blessings, CalcMode: DamageCalcMode.Dot));
        // 12 层 × 区间均值 32.5% = 390%
        Assert.Equal(390, blessed.Dot!.ReapCooldownRecoveryNetPercent, 6);

        BuildAffixList fixedSpeed = ListOf(DotBaseline, "收割回复速度固定为默认值的 450%");
        Assert.Equal(350, ComputeDot(fixedSpeed).Dot!.ReapCooldownRecoveryNetPercent, 6);
    }

    // ---------- 召唤物：条件开关 ----------

    [Fact]
    public void SummonLifeOrShieldHalf_ExtraSummonDamage()
    {
        BuildAffixList list = ListOf("生命或护盾大于等于 50% 时，额外 +(24–25)% 召唤物伤害");
        SummonCalculationResult off = SummonDamageCalculator.Calculate(
            list, FireMagus, 20, 100, 100, 100, isLifeOrShieldAtLeastHalf: false)!;
        SummonCalculationResult on = SummonDamageCalculator.Calculate(
            list, FireMagus, 20, 100, 100, 100, isLifeOrShieldAtLeastHalf: true)!;
        Assert.Equal(1.0, off.ExtraDamageFactor, 6);
        Assert.Equal(1.245, on.ExtraDamageFactor, 6); // 区间均值 24.5%
    }

    [Fact]
    public void SummonFocusStacksThreshold_ExtraSummonDamage()
    {
        BuildAffixList list = ListOf("至少拥有 (6-7) 层聚能祝福时，额外 +(130-150)% 召唤物伤害");
        var below = new BlessingSnapshot(true, 6, false, 0, false, 0) { AutoFocusStacks = false };
        var meet = new BlessingSnapshot(true, 7, false, 0, false, 0) { AutoFocusStacks = false };
        SummonCalculationResult off = SummonDamageCalculator.Calculate(
            list, FireMagus, 20, 100, 100, 100, blessings: below)!;
        SummonCalculationResult on = SummonDamageCalculator.Calculate(
            list, FireMagus, 20, 100, 100, 100, blessings: meet)!;
        Assert.Equal(1.0, off.ExtraDamageFactor, 6);
        Assert.Equal(2.4, on.ExtraDamageFactor, 6); // 区间均值 140%
    }

    [Fact]
    public void SummonExcitationSkill_CritValueAndCritDamage()
    {
        BuildAffixList list = ListOf("释放激发技能时，召唤物 +(220-250)% 暴击值和 130% 暴击伤害");
        SummonCalculationResult off = SummonDamageCalculator.Calculate(
            list, FireMagus, 20, 100, 100, 100, recentExcitationSkillCast: false)!;
        SummonCalculationResult on = SummonDamageCalculator.Calculate(
            list, FireMagus, 20, 100, 100, 100, recentExcitationSkillCast: true)!;
        Assert.True(on.CritChancePercent > off.CritChancePercent);
        Assert.Equal(130, on.CritDamagePercent - off.CritDamagePercent, 6);
    }

    // ---------- 配置开关：非满护盾速度 ----------

    [Fact]
    public void NonFullShieldSpeed_OnlyWhenShieldNotFull()
    {
        BuildAffixList list = ListOf("非满护盾时， +20% 攻击、施法和移动速度");
        var weapon = new AttackWeaponSnapshot("武器1",
            new[] { "150 - 150 物理伤害", "1.5 攻击速度", "500 暴击值" }, Array.Empty<WeaponAffixText>());
        var attackSkill = SkillDatabase.Default.Find("Assault") ?? Flames;
        CalculatorComputationResult off = CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, attackSkill.Id, 0, attackSkill, 20, weapon));
        CalculatorComputationResult on = CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, attackSkill.Id, 0, attackSkill, 20, weapon, IsShieldNotFull: true));
        Assert.True(on.StatResults[CalcAffixStatRow.MoveSpeed].ResultValue > off.StatResults[CalcAffixStatRow.MoveSpeed].ResultValue);
        Assert.True(on.StatResults[CalcAffixStatRow.AttackSpeed].ResultValue > off.StatResults[CalcAffixStatRow.AttackSpeed].ResultValue);
    }

    // ---------- 额外施加麻痹层数 / 连携终结技 / 引导上限 ----------

    [Fact]
    public void ExtraParalysisStacks_AddedToConfiguredStacks()
    {
        // 配置 5 层 + 额外施加 2 层 = 7 层（未达上限 10）
        var list = ListOf("额外施加 2 层麻痹");
        Assert.Equal(2, AffixStatCalculator.ResolveExtraParalysisStacks(list));
        var ranged = ListOf("额外施加 (4-5) 层麻痹");
        Assert.Equal(5, AffixStatCalculator.ResolveExtraParalysisStacks(ranged));
    }

    [Fact]
    public void ComboFinisherAmp_AddedToFinisherBoost()
    {
        var list = ListOf("+(70-80)% 连携终结技增幅");
        Assert.Equal(80, AffixStatCalculator.ResolveComboFinisherAmpPercent(list), 6);
    }

    [Fact]
    public void ComboFinisherRegain_AddedToShieldAndLifeRegain()
    {
        BuildAffixList list = ListOf("连携终结技 +(20-25)% 生命返还和护盾返还");
        RecoveryCalculationResult withoutCombo = RecoveryCalculator.Calculate(list, 1000, 500, 1000, isComboSkill: false);
        RecoveryCalculationResult combo = RecoveryCalculator.Calculate(list, 1000, 500, 1000, isComboSkill: true);
        Assert.Equal(0, withoutCombo.LifeRegainPercent, 6);
        // 生命 / 护盾返还上限 30%，25% 未达上限
        Assert.Equal(25, combo.LifeRegainPercent, 6);
        Assert.Equal(25, combo.ShieldRegainPercent, 6);
    }

    [Fact]
    public void GuideUpper_PlusFour_AppliesWithoutGuidePrefix()
    {
        var list = ListOf("+4 引导上限");
        var result = AdditionalStatCalculator.Calculate(list);
        Assert.True(result.ContainsKey(CalcAffixStatRow.GuideLayerUpper));
    }
}
