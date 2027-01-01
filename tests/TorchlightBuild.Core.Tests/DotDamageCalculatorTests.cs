using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 持续伤体系口径（2026-12-30 用户确认）：
/// <list type="bullet">
///   <item>五系持续点伤仅来自所选技能「每秒造成 X 持续 Y 伤害」的当前有效等级文本（如烈焰之径 Lv.20 火焰持续点伤 932）。</item>
///   <item>创伤 / 点燃 / 凋零点伤 =（「附加 X - Y 基础Z伤害」均值 + 武器一基础点伤（经该装备局部加成）×「获得附加点伤 A% - B% 的基础Z伤害」均值）× 对应层数上限；
///   点燃默认 1 层、凋零默认 30 层、创伤默认 1 层；「额外造成 N 层点燃」不影响点伤与上限。</item>
///   <item>基础每秒收割时间 = Σ「收割 X 秒持续伤害」；收割系数 = 基础每秒收割时间 × (1 + 收割时间) × (1 + 收割冷却速度)。</item>
///   <item>加剧：每点加剧值 +1% 额外持续伤害（每秒加剧值封顶 100），加剧效果与额外加剧效果放大该加成。</item>
///   <item>持续秒伤 = 持续点伤 × 伤害提升 × 额外伤害提升 × 收割系数 × 加剧额外增伤。</item>
/// </list>
/// </summary>
public sealed class DotDamageCalculatorTests
{
    private static BuildAffixList ListOf(params string[] texts)
    {
        var lines = texts.Select(t => new BuildAffixLine("前缀 1", "T2", "测试", t, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("装备", "武器1", "测试物品", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static readonly Skill Flames = SkillDatabase.Default.Find("Path_of_Flames")!;
    private static readonly Skill Chromatic = SkillDatabase.Default.Find("Chromatic_Shot")!;

    private static readonly AttackWeaponSnapshot ConversionWeapon = new(
        "武器1",
        new[] { "150 - 150 物理伤害", "1.5 攻击速度", "500 暴击值" },
        new[]
        {
            new WeaponAffixText("前缀", "该装备附加 100 - 120 点火焰伤害"),
            new WeaponAffixText("后缀", "+90% 该装备物理伤害"),
        });

    private static CalculatorComputationResult Compute(
        BuildAffixList list, Skill? skill = null, AttackWeaponSnapshot? weapon = null)
        => CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, skill?.Id, 0, skill, 20, weapon));

    [Fact]
    public void IsDotSkill_RecognizesPathOfFlames_AndElementFlatComesFromSkillText()
    {
        Assert.True(DotDamageCalculator.IsDotSkill(Flames, 20));
        Assert.False(DotDamageCalculator.IsDotSkill(Chromatic, 20));
        Assert.False(DotDamageCalculator.IsDotSkill(null, 20));

        CalculatorComputationResult flames = Compute(ListOf(), Flames);
        Assert.NotNull(flames.Dot);
        Assert.Equal(932, flames.Dot.Rows[CalcAffixStatRow.DotFireFlat].ResultValue, 6);
        Assert.Equal("932", flames.Dot.Rows[CalcAffixStatRow.DotFireFlat].ValueText);
        Assert.Equal(0, flames.Dot.Rows[CalcAffixStatRow.DotPhysicalFlat].ResultValue, 6);
        Assert.Equal(0, flames.Dot.Rows[CalcAffixStatRow.DotColdFlat].ResultValue, 6);
        Assert.Equal(0, flames.Dot.Rows[CalcAffixStatRow.DotLightningFlat].ResultValue, 6);
        Assert.Equal(0, flames.Dot.Rows[CalcAffixStatRow.DotErosionFlat].ResultValue, 6);
        Assert.Equal(932, flames.Dot.TotalFlatDotDamage, 6);
        Assert.Contains(flames.Dot.Rows[CalcAffixStatRow.DotFireFlat].Contributions,
            c => c.ItemTitle == "烈焰之径" && c.TotalValue == 932);

        // 非法术持续技能的其它技能不产生元素持续点伤
        CalculatorComputationResult chromatic = Compute(ListOf(), Chromatic);
        Assert.Equal(0, chromatic.Dot!.TotalFlatDotDamage, 6);
    }

    [Fact]
    public void AnomalyDirectFlat_IsMeanTimesStackCap_AndExtraIgniteDoesNotAffectFlat()
    {
        // 附加 125 - 230 基础点燃伤害 → 均值 177.5；点燃默认 1 层 → 点燃点伤 177.5
        CalculatorComputationResult baseline = Compute(ListOf("附加 125 - 230 基础点燃伤害"), Flames);
        Assert.Equal(1, baseline.Dot!.IgniteStackCap);
        Assert.Equal(177.5, baseline.Dot.Rows[CalcAffixStatRow.DotIgniteFlat].ResultValue, 6);
        Assert.Equal(932 + 177.5, baseline.Dot.TotalFlatDotDamage, 6);

        // 「+2 点燃上限」提升到 3 层并乘算；「额外造成 1 层点燃」是独立词缀，不影响点伤与上限
        CalculatorComputationResult withCap = Compute(
            ListOf("附加 125 - 230 基础点燃伤害", "+2 点燃上限", "额外造成 1 层点燃"), Flames);
        Assert.Equal(3, withCap.Dot!.IgniteStackCap);
        // 2027-01-01 口径：行值只显示基础点伤（不乘层数上限），层数上限仍在持续秒伤内部乘算
        Assert.Equal(177.5, withCap.Dot.Rows[CalcAffixStatRow.DotIgniteFlat].ResultValue, 6);
        Assert.Equal(932 + 177.5 * 3, withCap.Dot.TotalFlatDotDamage, 6);

        // 仅有「额外造成 1 层点燃」时上限仍为 1 层、点伤不变
        CalculatorComputationResult extraOnly = Compute(
            ListOf("附加 125 - 230 基础点燃伤害", "额外造成 1 层点燃"), Flames);
        Assert.Equal(1, extraOnly.Dot!.IgniteStackCap);
        Assert.Equal(177.5, extraOnly.Dot.Rows[CalcAffixStatRow.DotIgniteFlat].ResultValue, 6);
    }

    [Fact]
    public void WeaponConversion_ConvertsLocalWeaponBaseFlat_AndMultipliesByDefaultWitherStacks()
    {
        // 武器例：150-150 基础物理 × (1 + 90%) + 100-120 火焰 = 285 + 110 = 395 基础点伤
        // 「获得附加点伤 100% - 120% 的基础凋零伤害」→ 395 × 110% = 434.5；凋零默认 30 层 → 434.5 × 30 = 13035
        CalculatorComputationResult result = Compute(
            ListOf("获得附加点伤 100% - 120% 的基础凋零伤害"),
            Flames,
            ConversionWeapon);

        Assert.Equal(30, result.Dot!.WitherStackCap);
        Assert.Equal(434.5, result.Dot.Rows[CalcAffixStatRow.DotWitherFlat].FlatTotal, 6);
        // 2027-01-01 口径：行值只显示基础点伤；层数上限（30 层 → 13035）仅继续用于持续秒伤内部乘算
        Assert.Equal(434.5, result.Dot.Rows[CalcAffixStatRow.DotWitherFlat].ResultValue, 6);
        Assert.Equal(932 + 13035, result.Dot.TotalFlatDotDamage, 6);
        Assert.Contains(result.Dot.Rows[CalcAffixStatRow.DotWitherFlat].Contributions,
            c => c.TotalValue == 434.5);

        // 无武器基础点伤时转换不产生点伤
        CalculatorComputationResult noWeapon = Compute(
            ListOf("获得附加点伤 100% - 120% 的基础凋零伤害"), Flames);
        Assert.Equal(0, noWeapon.Dot!.Rows[CalcAffixStatRow.DotWitherFlat].ResultValue, 6);
    }

    [Fact]
    public void Aggravation_RowsAndExtraDamageFormula()
    {
        // +30 每秒施加加剧值；+15% 加剧效果；额外 +30% 加剧效果
        // 加剧效果倍率 = (1 + 15%) × (1 + 30%) = 1.495 → 加剧额外增伤 = 30 × 1.495% = +44.85%
        CalculatorComputationResult result = Compute(
            ListOf("+30 每秒施加加剧值", "+15% 加剧效果", "额外 +30% 加剧效果"), Flames);

        Assert.Equal(30, result.Dot!.AggravationPerSecond, 6);
        // 加剧效果行值 = 实际 (100% + 15%) × (1 + 30%) − 100% = +49.5%
        Assert.Equal(49.5, result.Dot.Rows[CalcAffixStatRow.DotAggravationEffect].ResultValue, 6);
        Assert.Equal(30, result.Dot.Rows[CalcAffixStatRow.DotExtraAggravationEffect].ResultValue, 6);
        Assert.Equal(44.85, result.Dot.AggravationExtraDamagePercent, 6);
        Assert.Equal(1.4485, result.Dot.Rows[CalcAffixStatRow.DotAggravationExtraDamage].ExtraFactor, 6);
        Assert.Equal("+44.85%", result.Dot.Rows[CalcAffixStatRow.DotAggravationExtraDamage].ValueText);

        // 「每 +4% 加剧效果，+1 每秒施加加剧值」：+40% 加剧效果 → floor(40 / 4) × 1 = 10 点（不重复计入直接 +1）
        CalculatorComputationResult perEffect = Compute(
            ListOf("+40% 加剧效果", "每 +4% 加剧效果，+1 每秒施加加剧值"), Flames);
        Assert.Equal(10, perEffect.Dot!.AggravationPerSecond, 6);
        Assert.Equal(40, perEffect.Dot.AggravationEffectNetPercent, 6);
        Assert.Equal(14, perEffect.Dot.AggravationExtraDamagePercent, 6);

        // 每秒加剧值封顶 100
        CalculatorComputationResult capped = Compute(ListOf("+150 每秒施加加剧值"), Flames);
        Assert.Equal(100, capped.Dot!.AggravationPerSecond, 6);
        Assert.Equal(100, capped.Dot.AggravationExtraDamagePercent, 6);
    }

    [Fact]
    public void Reap_RowsAndCoefficientFormula()
    {
        // 收割 (0.28-0.3) 秒 → 均值 0.29；收割系数 = 0.29 × (1 + 20%) × (1 + 30%) = 0.4524
        CalculatorComputationResult result = Compute(
            ListOf(
                "造成持续伤害时，收割 (0.28-0.3) 秒持续伤害，该效果对同一目标有 1 秒回复时间",
                "+20% 收割时间",
                "+30% 收割回复速度"),
            Flames);

        Assert.Equal(0.29, result.Dot!.BaseReapSecondsPerSecond, 6);
        Assert.Equal(20, result.Dot.ReapTimeNetPercent, 6);
        Assert.Equal(30, result.Dot.ReapCooldownRecoveryNetPercent, 6);
        Assert.Equal(0.4524, result.Dot.ReapCoefficient, 6);
        Assert.Equal(0.4524, result.Dot.Rows[CalcAffixStatRow.DotReapCoefficient].ResultValue, 6);

        // 多来源收割秒数合并相加
        CalculatorComputationResult summed = Compute(
            ListOf(
                "造成持续伤害时，收割 0.3 秒创伤伤害，该效果对同一目标有 1 秒回复时间",
                "造成点燃时，收割 0.2 秒持续伤害，该效果对同一目标有 1 秒回复时间"),
            Flames);
        Assert.Equal(0.5, summed.Dot!.BaseReapSecondsPerSecond, 6);
        Assert.Equal(0.5, summed.Dot.ReapCoefficient, 6);
    }

    [Fact]
    public void ContinuousDps_MatchesSpecifiedFormula()
    {
        // 持续秒伤 = 持续点伤 × 伤害提升 × 额外伤害提升 × 收割系数 × 加剧额外增伤
        // 932 × 1 × 1 × 0.5 × (1 + 30%) = 605.8
        CalculatorComputationResult result = Compute(
            ListOf("造成持续伤害时，收割 0.5 秒持续伤害", "+30 每秒施加加剧值"),
            Flames);

        Assert.Equal(932, result.Dot!.TotalFlatDotDamage, 6);
        Assert.Equal(0.5, result.Dot.ReapCoefficient, 6);
        Assert.Equal(1.3, result.Dot.Rows[CalcAffixStatRow.DotAggravationExtraDamage].ExtraFactor, 6);
        Assert.Equal(605.8, result.Dot.ContinuousDps, 6);
        Assert.Equal(605.8, result.Dot.Rows[CalcAffixStatRow.ContinuousDps].ResultValue, 6);

        // 与伤害提升 / 额外伤害提升行一致（随普通增伤词缀放大）
        CalculatorComputationResult withBonus = Compute(
            ListOf("造成持续伤害时，收割 0.5 秒持续伤害", "+30 每秒施加加剧值", "+40% 伤害"), Flames);
        double normal = withBonus.StatResults[CalcAffixStatRow.DamageBonus].PercentTotal;
        Assert.Equal(40, normal, 6);
        double extraFactor = withBonus.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor;
        Assert.Equal(932 * (1 + normal / 100.0) * extraFactor * 0.5 * 1.3,
            withBonus.Dot!.ContinuousDps, 6);
    }

    [Fact]
    public void GroundChargeRecoverySpeed_IsCollectedIntoItsRow()
    {
        CalculatorComputationResult result = Compute(
            ListOf("+50% 地面蓄能回复速度", "额外 +20% 地面蓄能回复速度"), Flames);

        // (100 + 50) × (1 + 20%) - 100 = 80
        Assert.Equal(80, result.Dot!.GroundChargeRecoveryNetPercent, 6);
        Assert.Equal(80, result.Dot.Rows[CalcAffixStatRow.GroundChargeRecoverySpeed].ResultValue, 6);
        Assert.Equal("+80%", result.Dot.Rows[CalcAffixStatRow.GroundChargeRecoverySpeed].ValueText);
    }

    [Fact]
    public void ConditionalAffixes_AreExcluded_ButDotTriggersAreCounted()
    {
        // 条件 / 触发前提下的数值不计入：生命健康时 / 每有 X 层坚韧祝福 / 对麻痹的敌人 / 最近每造成 X 次收割 / 触发恶兆后 / 敌人加剧值达到上限时
        CalculatorComputationResult conditional = Compute(
            ListOf(
                "生命健康时，+8 每秒施加加剧值",
                "若最近被辅助技能造成了伤害，+8 每秒施加加剧值",
                "每有 1 层坚韧祝福，+10 每秒施加加剧值，最多叠加 18 层",
                "对麻痹的敌人，+1 点燃上限",
                "最近每造成4次收割，+12% 收割时间，最多叠加 5 层",
                "触发恶兆后，额外 +15% 收割时间，持续 2 秒",
                "周围 10 米内敌人加剧值达到上限时，收割其具有的 1.3 秒持续伤害，该效果对同一目标有 1 秒回复时间"),
            Flames);

        Assert.Equal(0, conditional.Dot!.AggravationPerSecond, 6);
        Assert.Equal(0, conditional.Dot.ReapTimeNetPercent, 6);
        Assert.Equal(0, conditional.Dot.BaseReapSecondsPerSecond, 6);
        Assert.Equal(1, conditional.Dot.IgniteStackCap);

        // 无条件词缀与「造成持续伤害时，收割 X 秒」触发型词缀正常计入
        CalculatorComputationResult active = Compute(
            ListOf(
                "+(70–80) 每秒施加加剧值",
                "造成持续伤害时，收割 0.3 秒持续伤害，该效果对同一目标有 1 秒回复时间",
                "+(10–13)% 收割时间",
                "+15% 收割回复速度",
                "+1 点燃上限"),
            Flames);

        Assert.Equal(75, active.Dot!.AggravationPerSecond, 6);
        Assert.Equal(0.3, active.Dot.BaseReapSecondsPerSecond, 6);
        Assert.Equal(13, active.Dot.ReapTimeNetPercent, 6);
        Assert.Equal(15, active.Dot.ReapCooldownRecoveryNetPercent, 6);
        Assert.Equal(0.3 * 1.13 * 1.15, active.Dot.ReapCoefficient, 6);
        Assert.Equal(2, active.Dot.IgniteStackCap);
    }
}
