using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 哨卫技能词缀计算（2026-12-30 用户口径）：
/// - 技能标签含「哨卫」时计入「哨卫伤害」「哨卫技能释放频率」；
/// - 哨卫速度由释放频率控制，不再直接吃攻击/施法速度；
/// - 拥有核心天赋「同频共振」时，攻击哨卫计入攻击速度、法术哨卫计入施法速度，并额外 +25% 哨卫伤害；
/// - 哨卫无法激活法术迸发或连续攻击。
/// </summary>
public class SentrySkillAffixTests
{
    private static readonly Skill FlameCore = SkillDatabase.Default.Find("Flame_Core")!;       // 法术哨卫
    private static readonly Skill GhostBlade = SkillDatabase.Default.Find("Ghost_Blade_Einherjar")!; // 攻击哨卫
    private static readonly Skill Chromatic = SkillDatabase.Default.Find("Chromatic_Shot")!;

    private static readonly AttackWeaponSnapshot TestWeapon = new(
        "测试法杖", new[] { "100 - 100 物理伤害", "1.5 攻击速度", "500 暴击值" }, Array.Empty<WeaponAffixText>());

    private const string ResonanceText =
        "额外 +25% 哨卫伤害\n" +
        "对于攻击速度的加成和额外加成的 100% 同样作用于攻击哨卫的释放频率\n" +
        "对于施法速度的加成和额外加成的 100% 同样作用于法术哨卫的释放频率";

    private static BuildAffixList ListOf(params string[] texts)
    {
        var lines = texts.Select(t => new BuildAffixLine("前缀 1", "T1", "测试", t, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("装备", "武器1", "测试物品", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static CalculatorComputationResult Compute(BuildAffixList list, Skill skill, double spellBurstTriggers = 0)
        => CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, skill.Id, 0, skill, 20, TestWeapon,
            SpellBurstTriggersPerSecond: spellBurstTriggers));

    [Fact]
    public void SentryDamageAffixes_ApplyOnlyToSentrySkill()
    {
        BuildAffixList list = ListOf("+30% 哨卫伤害", "额外 +25% 哨卫伤害");
        CalculatorComputationResult sentryBase = Compute(ListOf(), FlameCore);
        CalculatorComputationResult sentry = Compute(list, FlameCore);
        Assert.Equal(sentryBase.Dps!.GenericIncreasePercent + 30, sentry.Dps!.GenericIncreasePercent, 5);
        Assert.Equal(1.25, sentry.Dps.TotalDps / sentryBase.Dps.TotalDps / ((100 + sentry.Dps.GenericIncreasePercent) / (100 + sentryBase.Dps.GenericIncreasePercent)), 4);
        Assert.Contains(sentry.Dps.ExtraContributions, c => c.Text.Contains("哨卫伤害", StringComparison.Ordinal));

        // 非哨卫技能不吃「哨卫伤害」
        CalculatorComputationResult nonSentryBase = Compute(ListOf(), Chromatic);
        CalculatorComputationResult nonSentry = Compute(list, Chromatic);
        Assert.Equal(nonSentryBase.Dps!.TotalDps, nonSentry.Dps!.TotalDps, 4);
    }

    [Fact]
    public void SentryReleaseFrequency_ControlsSpellSentrySpeed_InsteadOfCastSpeed()
    {
        // 仅「+50% 施法速度」：哨卫速度不变（仍为基础 1.25）
        CalculatorComputationResult castOnly = Compute(ListOf("+50% 施法速度"), FlameCore);
        Assert.Equal(1.25, castOnly.StatResults[CalcAffixStatRow.CastsPerSecond].ResultValue, 5);

        // 「+50% 哨卫技能释放频率」：释放频率 = 1.25 × 1.5 = 1.875
        CalculatorComputationResult release = Compute(ListOf("+50% 哨卫技能释放频率"), FlameCore);
        Assert.Equal(1.25 * 1.5, release.StatResults[CalcAffixStatRow.CastsPerSecond].ResultValue, 5);
        Assert.Equal(1.25 * 1.5, release.Dps!.Speed, 5);

        // 同频共振：法术哨卫计入施法速度词缀，同时额外 +25% 哨卫伤害
        CalculatorComputationResult resonanceCast = Compute(ListOf(ResonanceText, "+50% 施法速度"), FlameCore);
        Assert.Equal(1.25 * 1.5, resonanceCast.StatResults[CalcAffixStatRow.CastsPerSecond].ResultValue, 5);
        CalculatorComputationResult resonanceOnly = Compute(ListOf(ResonanceText), FlameCore);
        Assert.Equal(1.25, resonanceOnly.StatResults[CalcAffixStatRow.CastsPerSecond].ResultValue, 5);
        Assert.Contains(resonanceOnly.Dps!.ExtraContributions, c => c.Text.Contains("哨卫伤害", StringComparison.Ordinal));
    }

    [Fact]
    public void Resonance_ConvertsAttackSpeedForAttackSentry()
    {
        // 攻击哨卫：未拥有同频共振时，攻击速度词缀不计入释放频率
        CalculatorComputationResult attackSpeedOnly = Compute(ListOf("+50% 攻击速度"), GhostBlade);
        Assert.Equal(1.5, attackSpeedOnly.StatResults[CalcAffixStatRow.AttackSpeed].ResultValue, 5);

        // 拥有同频共振：攻击速度词缀计入攻击哨卫释放频率
        CalculatorComputationResult resonance = Compute(ListOf(ResonanceText, "+50% 攻击速度"), GhostBlade);
        Assert.Equal(1.5 * 1.5, resonance.StatResults[CalcAffixStatRow.AttackSpeed].ResultValue, 5);

        // 哨卫技能释放频率同样生效
        CalculatorComputationResult release = Compute(ListOf("+50% 哨卫技能释放频率"), GhostBlade);
        Assert.Equal(1.5 * 1.5, release.StatResults[CalcAffixStatRow.AttackSpeed].ResultValue, 5);
    }

    [Fact]
    public void SentryCritValueAndCritDamage_ApplyOnlyToSentrySkill()
    {
        BuildAffixList list = ListOf("+30% 哨卫技能暴击值", "+15% 哨卫技能暴击伤害");

        // 法术哨卫：暴击值 500 × 1.3 = 650 → 暴击率 6.5%；暴伤 150 + 15 = 165%
        CalculatorComputationResult fire = Compute(list, FlameCore);
        Assert.Equal(6.5, fire.StatResults[CalcAffixStatRow.SpellCritChance].ResultValue, 4);
        Assert.Equal(165, fire.StatResults[CalcAffixStatRow.SpellCritDamage].ResultValue, 4);
        Assert.Contains(fire.StatResults[CalcAffixStatRow.SpellCritChance].Contributions,
            c => c.Text.Contains("哨卫技能暴击值", StringComparison.Ordinal));
        Assert.Contains(fire.StatResults[CalcAffixStatRow.SpellCritDamage].Contributions,
            c => c.Text.Contains("哨卫技能暴击伤害", StringComparison.Ordinal));

        // 攻击哨卫：同样计入攻击暴击率 / 攻击暴击伤害
        CalculatorComputationResult attack = Compute(list, GhostBlade);
        Assert.Equal(6.5, attack.StatResults[CalcAffixStatRow.AttackCritChance].ResultValue, 4);
        Assert.Equal(165, attack.StatResults[CalcAffixStatRow.AttackCritDamage].ResultValue, 4);

        // 非哨卫技能不吃哨卫暴击词缀
        CalculatorComputationResult nonSentryBase = Compute(ListOf(), Chromatic);
        CalculatorComputationResult nonSentry = Compute(list, Chromatic);
        Assert.Equal(nonSentryBase.Dps!.TotalDps, nonSentry.Dps!.TotalDps, 4);
        Assert.Equal(nonSentryBase.StatResults[CalcAffixStatRow.SpellCritChance].ResultValue,
            nonSentry.StatResults[CalcAffixStatRow.SpellCritChance].ResultValue, 4);
        Assert.Equal(nonSentryBase.StatResults[CalcAffixStatRow.SpellCritDamage].ResultValue,
            nonSentry.StatResults[CalcAffixStatRow.SpellCritDamage].ResultValue, 4);
    }

    [Fact]
    public void SentrySkill_CannotActivateSpellBurst_OrMultistrike()
    {
        // 法术迸发：哨卫技能不获得法术迸发额外伤害
        BuildAffixList burstList = ListOf("法术迸发上限 +6", "法术迸发释放的技能额外 +50% 击中伤害");
        CalculatorComputationResult sentryNoBurst = Compute(ListOf(), FlameCore, 5);
        CalculatorComputationResult sentryBurst = Compute(burstList, FlameCore, 5);
        Assert.Equal(sentryNoBurst.Dps!.TotalDps, sentryBurst.Dps!.TotalDps, 4);
        Assert.Equal(sentryNoBurst.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor,
            sentryBurst.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);

        // 连续攻击：攻击哨卫不乘连续攻击倍率，也不产出连续攻击行
        BuildAffixList multiList = ListOf("+40% 连续攻击几率", "连续攻击伤害递增 (8–10)%", "连续攻击伤害额外递增 50%");
        CalculatorComputationResult sentryNoMulti = Compute(ListOf(), GhostBlade);
        CalculatorComputationResult sentryMulti = Compute(multiList, GhostBlade);
        Assert.Equal(sentryNoMulti.Dps!.TotalDps, sentryMulti.Dps!.TotalDps, 4);
        Assert.False(sentryMulti.StatResults.ContainsKey(CalcAffixStatRow.Multistrike));
    }
}
