using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 计算页「贯注」菜单（2027-01-02 用户口径）：
/// 仅选择贯注技能时显示；贯注速度合 / 额外贯注速度乘积 / 凡夫的梦额外贯注几率（封顶 100%）/
/// 每次贯注值（上限 100、溢出无效）/ 每秒触发次数按技能描述建模。
/// </summary>
public class FocusChannelCalculatorTests
{
    private static readonly Skill FlameFocus = SkillDatabase.Default.Find("Precise_Flame_Focus")!;
    private static readonly Skill IceFocus = SkillDatabase.Default.Find("Ice_Focus")!;
    private static readonly Skill AcutenessFocus = SkillDatabase.Default.Find("Acuteness_Focus")!;
    private static readonly Skill CorrosionFocus = SkillDatabase.Default.Find("Corrosion_Focus")!;
    private static readonly Skill ThunderFocus = SkillDatabase.Default.Find("Thunder_Focus")!;
    private static readonly Skill FlintSupport = SkillDatabase.Default.Find("Flame_Focus_Flint_Magnificent")!;
    private static readonly Skill FocusAcceleration = SkillDatabase.Default.Find("Focus_Acceleration")!;

    private static readonly string[] AllFocusSkillIds =
    {
        "Acuteness_Focus", "Corrosion_Focus", "Ice_Focus", "Thunder_Focus", "Flame_Focus",
        "Precise_Acuteness_Focus", "Precise_Corrosion_Focus", "Precise_Ice_Focus",
        "Precise_Thunder_Focus", "Precise_Flame_Focus",
    };

    private const string MortalsReverieLine =
        "超凡状态下，触发贯注技能时有 40% 几率额外触发一次；对贯注速度加成的 50% 作用于额外触发几率";

    private static BuildAffixList ListOf(params string[] texts)
    {
        var lines = texts.Select(t => new BuildAffixLine("词缀 1", "T1", "测试词缀", t, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("装备", "项链", "凡夫的梦", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static FocusChannelCombatContext Combat(double actionRate = 2.0, double moveSpeed = 6.5, double igniteChance = 100.0)
        => new(actionRate, moveSpeed, igniteChance);

    [Fact]
    public void FocusMenu_VisibleOnlyForFocusSkills_AndFollowsCoreInOrder()
    {
        foreach (string id in AllFocusSkillIds)
        {
            Skill skill = SkillDatabase.Default.Find(id)
                ?? throw new InvalidOperationException($"贯注技能不存在：{id}");
            CalculatorMenuContext ctx = CalculatorMenuRules.CreateContext(
                skill, DamageCalcMode.Buff, SpellSkillMode.Normal, false, false, false);
            Assert.True(CalculatorMenuRules.IsVisible(CalculatorMenu.Focus, ctx), $"{id} 应显示「贯注」菜单");
        }

        foreach (string id in new[] { "Flame_Jet", "Chromatic_Shot", "Flame_Focus_Flint_Magnificent", "Flame_Focus_Blast_Noble", "Fearless" })
        {
            Skill skill = SkillDatabase.Default.Find(id)
                ?? throw new InvalidOperationException($"技能不存在：{id}");
            CalculatorMenuContext ctx = CalculatorMenuRules.CreateContext(
                skill, DamageCalcMode.Hit, SpellSkillMode.Normal, false, false, false);
            Assert.False(CalculatorMenuRules.IsVisible(CalculatorMenu.Focus, ctx), $"{id} 不应显示「贯注」菜单");
        }

        IReadOnlyList<CalculatorMenu> visible = CalculatorMenuRules.VisibleMenus(
            CalculatorMenuRules.CreateContext(FlameFocus, DamageCalcMode.Buff, SpellSkillMode.Normal, false, false, false));
        Assert.Equal(CalculatorMenu.Focus, visible[1]);
        Assert.Equal(CalculatorMenu.Core, visible[0]);
    }

    [Fact]
    public void ChannelSpeedSum_ExtraProduct_AndMortalsChanceCap100()
    {
        BuildAffixList list = ListOf(
            "+100% 贯注速度",
            "额外 +40% 贯注速度",
            "额外 +50% 贯注速度",
            MortalsReverieLine);

        FocusChannelResult result = FocusChannelCalculator.BuildRows(
            list, FlameFocus, 20, new[] { new EffectiveSupport(FlintSupport, 5) }, null, null,
            Combat(actionRate: 2.0, igniteChance: 30.0));

        // 贯注速度合 100；额外贯注速度乘积 1.4 × 1.5 = 2.1；实际贯注速度净增益 = 200 × 2.1 − 100 = 320%
        Assert.Equal(100, result.ChannelSpeedSumPercent, 6);
        Assert.Equal(2.1, result.ExtraChannelSpeedFactor, 6);
        Assert.Equal("×2.1", result.Rows[CalcAffixStatRow.FocusExtraChannelSpeedFactor].ValueText);
        // 凡夫的梦：40 + 320 × 50% = 200% → 封顶 100%
        Assert.Equal(100, result.ExtraTriggerChancePercent, 6);
        Assert.Equal("100%", result.Rows[CalcAffixStatRow.FocusExtraTriggerChance].ValueText);
        // 熔火贯注（火石）：15 × (2 × 2.1) = 63 点，2 次充能触发一次（平均有效 50）
        Assert.Equal(63, result.ChargePerGain, 6);
        // 点燃事件频率 = min(2 × 30%, 6) = 0.6/s；有效充能 30/s；基本触发 0.3/s；额外触发 ×2 → 0.6/s
        Assert.Equal(0.6, result.TriggersPerSecond, 6);
    }

    [Fact]
    public void OverflowCap_99And50_YieldSameTriggerRate_AndRawOver100IsClamped()
    {
        var flint = new[] { new EffectiveSupport(FlintSupport, 5) };
        // 熔火贯注基础 15 点：+560% → ×6.6 → 99 点；+233.3333% → ×10/3 → 50 点
        FocusChannelResult at99 = FocusChannelCalculator.BuildRows(
            ListOf("+560% 贯注速度"), FlameFocus, 20, flint, null, null, Combat());
        FocusChannelResult at50 = FocusChannelCalculator.BuildRows(
            ListOf("+233.3333333333333% 贯注速度"), FlameFocus, 20, flint, null, null, Combat());
        FocusChannelResult overflow = FocusChannelCalculator.BuildRows(
            ListOf("+1000% 贯注速度"), FlameFocus, 20, flint, null, null, Combat());

        Assert.Equal(99, at99.ChargePerGain, 6);
        Assert.Equal(50, at50.ChargePerGain, 3);
        // 均为 2 次充能触发一次（平均有效 50 点），每秒触发次数完全一致
        Assert.Equal(at50.TriggersPerSecond, at99.TriggersPerSecond, 6);
        Assert.Equal(100, overflow.ChargePerGain, 6);
        Assert.True(overflow.TriggersPerSecond > at99.TriggersPerSecond);
    }

    [Fact]
    public void IceFocus_GainSpeedBonusCappedAt200Percent_AndStormConsumption45()
    {
        // 寒冰贯注基础 30 点 / 间隔 0.4 秒 / 每 1% 贯注速度 +1% 获得贯注值最多 +200%（倍率封顶 3）
        FocusChannelResult result = FocusChannelCalculator.BuildRows(
            ListOf("+500% 贯注速度"), IceFocus, 20, null, null, null, Combat(actionRate: 2.0));

        Assert.Equal(90, result.ChargePerGain, 6);          // 30 × 3（不是 180，也不按 100 截断）
        // 事件频率 min(2, 2.5) = 2/s；ceil(100/90)=2 → 平均有效 50 → 100 点/秒；100 ÷ 45 = 2.222… 但受风暴间隔 0.5 秒封顶 2 次/秒
        Assert.Equal(2.0, result.TriggersPerSecond, 6);
    }

    [Fact]
    public void OtherFocusFamilies_ResolveParametersFromSkillDescription()
    {
        var empty = ListOf();

        // 锐利贯注：25 点、0.2 秒间隔（最多 5 次/秒）、消耗 100
        FocusChannelResult acuteness = FocusChannelCalculator.BuildRows(
            empty, AcutenessFocus, 20, null, null, null, Combat(actionRate: 10.0));
        Assert.Equal(25, acuteness.ChargePerGain, 6);
        // 5 次/秒 × 25 = 125 点/秒 ÷ 100 = 1.25 次/秒
        Assert.Equal(1.25, acuteness.TriggersPerSecond, 6);

        // 侵蚀贯注：每 0.1 秒 6.5 点（10 次/秒）、法球爆炸消耗 50、间隔 0.15 秒
        FocusChannelResult corrosion = FocusChannelCalculator.BuildRows(
            empty, CorrosionFocus, 20, null, null, null, Combat(actionRate: 10.0));
        Assert.Equal(6.5, corrosion.ChargePerGain, 6);
        // 每次 6.5 点充满 100 需 ceil(100/6.5)=16 次（末次溢出 4 点无效），平均有效 6.25 点/次 → 62.5 ÷ 50 = 1.25 次/秒
        Assert.Equal(1.25, corrosion.TriggersPerSecond, 6);

        // 雷霆贯注：每移动 2 米 5 点，移动速度 13 米/秒 → 6.5 次/秒 × 5 = 32.5 点/秒 ÷ 100
        FocusChannelResult thunder = FocusChannelCalculator.BuildRows(
            empty, ThunderFocus, 20, null, null, null, Combat(actionRate: 10.0, moveSpeed: 13.0));
        Assert.Equal(5, thunder.ChargePerGain, 6);
        Assert.Equal(0.325, thunder.TriggersPerSecond, 6);
    }

    [Fact]
    public void Supports_AreIncludedInChannelSpeedSum_AndExtraProduct()
    {
        BuildAffixList list = ListOf("+20% 贯注速度");
        var supports = new[] { new EffectiveSupport(FocusAcceleration, 20) };

        FocusChannelResult result = FocusChannelCalculator.BuildRows(
            list, FlameFocus, 20, supports, null, null, Combat());

        // 20 + 贯注强化 75 = 95（辅助普通提高并入「贯注速度合」）
        Assert.Equal(95, result.ChannelSpeedSumPercent, 6);
        Assert.Equal(1, result.ExtraChannelSpeedFactor, 6);
        Assert.Equal(29.25, result.ChargePerGain, 6); // 15 × 1.95
    }

    [Fact]
    public void Computation_FillsAllFiveFocusRows_WhenFocusSkillSelected()
    {
        // 熔火贯注自带「+15% 点燃几率」已折算进词缀列表（点燃几率行）
        BuildAffixList list = ListOf("+100% 贯注速度", "额外 +25% 贯注速度", MortalsReverieLine, "+15% 点燃几率");
        CalculatorComputationResult result = CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, FlameFocus.Id, 2, FlameFocus, 20, null,
            SelectedSkillSupports: new[] { (FlintSupport, 5) },
            CalcMode: DamageCalcMode.Buff));

        Assert.Equal(100, result.StatResults[CalcAffixStatRow.FocusChannelSpeedSum].ResultValue, 6);
        Assert.Equal(1.25, result.StatResults[CalcAffixStatRow.FocusExtraChannelSpeedFactor].ResultValue, 6);
        // 实际净增益 = 200 × 1.25 − 100 = 150%；额外几率 = 40 + 150 × 50% = 115% → 封顶 100%
        Assert.Equal(100, result.StatResults[CalcAffixStatRow.FocusExtraTriggerChance].ResultValue, 6);
        Assert.Equal(37.5, result.StatResults[CalcAffixStatRow.FocusChargePerGain].ResultValue, 6);
        Assert.True(result.StatResults[CalcAffixStatRow.FocusTriggersPerSecond].ResultValue > 0);
    }

    [Fact]
    public void FlameFocusDotDps_Uses492_TimesTriggers_TimesDuration_WithoutDoubleCountingExtraChance()
    {
        BuildAffixList list = ListOf(
            "+100% 贯注速度", "额外 +40% 贯注速度", MortalsReverieLine,
            "+15% 点燃几率", "+50% 技能效果持续时间");
        FocusChannelResult focus = FocusChannelCalculator.BuildRows(
            list, FlameFocus, 20, new[] { new EffectiveSupport(FlintSupport, 5) }, null, null,
            Combat(actionRate: 2.0, igniteChance: 30.0));

        // 额外贯注几率封顶 100%，TriggersPerSecond 已含 ×(1+100%)=×2，不可再乘一次
        Assert.Equal(100, focus.ExtraTriggerChancePercent, 6);
        // 速度倍率 (100+100)% × 1.4 = 2.8；每次贯注值 15 × 2.8 = 42 → ceil(100/42)=3 次 → 平均有效 33.333 点/次
        // 点燃事件频率 2 × 30% = 0.6/s → 有效充能 20 点/秒 → 基本触发 0.2/s → 额外几率封顶 100% → 0.4/s
        Assert.Equal(0.4, focus.TriggersPerSecond, 6);
        Assert.Equal(0.2, focus.BaseTriggersPerSecond, 6);
        // 492 × 0.4 × (1 + 50%) = 295.2（额外几率不重复乘算）
        Assert.Equal(295.2, FocusChannelCalculator.CalculateFlameFocusDotDps(focus, 50), 6);
        // 无技能效果持续时间词缀：492 × 0.4 × 1 = 196.8
        Assert.Equal(196.8, FocusChannelCalculator.CalculateFlameFocusDotDps(focus, 0), 6);

        FocusChannelResult ice = FocusChannelCalculator.BuildRows(
            list, IceFocus, 20, null, null, null, Combat());
        Assert.Equal(0, FocusChannelCalculator.CalculateFlameFocusDotDps(ice, 50), 6);
    }

    [Fact]
    public void Computation_MergesFlameFocusDotDpsIntoContinuousDps_AndMainResult()
    {
        BuildAffixList list = ListOf("+100% 贯注速度", "额外 +25% 贯注速度", MortalsReverieLine, "+15% 点燃几率");
        CalculatorComputationResult result = CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, FlameFocus.Id, 2, FlameFocus, 20, null,
            SelectedSkillSupports: new[] { (FlintSupport, 5) },
            CalcMode: DamageCalcMode.Buff));

        double triggers = result.StatResults[CalcAffixStatRow.FocusTriggersPerSecond].ResultValue;
        double expected = FocusChannelCalculator.FlameFocusBaseDotDps * triggers;
        Assert.True(expected > 0);
        Assert.Equal(expected, result.FlameFocusDotDps, 6);
        Assert.Contains("熔火贯注专属", result.StatResults[CalcAffixStatRow.ContinuousDps].FormulaHint, StringComparison.Ordinal);
        Assert.Contains("熔火贯注专属", result.Dot!.Rows[CalcAffixStatRow.ContinuousDps].FormulaHint, StringComparison.Ordinal);
    }
}
