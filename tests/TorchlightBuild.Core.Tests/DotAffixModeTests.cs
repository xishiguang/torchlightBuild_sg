using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// T-08 持续伤害专属词缀口径（2026-12-30 用户确认）：
/// <list type="bullet">
///   <item>「持续伤害」词缀只影响持续模式（<see cref="DamageCalcMode.Dot"/>）下的持续秒伤；直击 / 召唤模式不计入（行值保持 0 / ×1）。</item>
///   <item>普通「+N% 持续伤害」与通用伤害等普通增伤同池相加（+20% 伤害 + +30% 持续伤害 = +50%，不是 ×1.2×1.3）；区间取上限、天赋按投入点数放大。</item>
///   <item>「额外 +N% 持续伤害」为独立乘区 Π(1 + 值% ÷ 100)，与通用额外伤害乘区（ExtraDamageBonus）相乘；不再进入通用额外伤害加成行，避免重复或跨模式泄漏。</item>
///   <item>元素限定「+N% 火焰持续伤害 / 冰冷持续伤害 / 冰霜持续伤害 / 闪电持续伤害 / 腐蚀持续伤害 / 物理持续伤害 / 元素持续伤害」
///   只作用于对应元素持续池：元素持续池 = 该元素技能持续点伤 + 归属异常点伤（创伤→物理、点燃→火焰、凋零→腐蚀）。</item>
///   <item>排除：受到伤害 / 敌人 / 召唤物·魔灵·智械·哨卫·幻影·宠物归属、条件分句（若 / 每 / 当…时）、范围（范围内的…还获得）、
///   占位 #%、描述 / 触发文本（每秒造成 X 持续 Y 伤害、持续 X 秒、扩散 / 随机变化等）。</item>
/// </list>
/// </summary>
public class DotAffixModeTests
{
    private static readonly Skill Flames = SkillDatabase.Default.Find("Path_of_Flames")!; // 烈焰之径：火焰持续点伤 932（Lv.20）
    private static readonly Skill FrostTerra = SkillDatabase.Default.Find("Frost_Terra")!; // 寒霜地面：冰冷持续点伤（Lv.20）
    private static readonly Skill LeapAttack = SkillDatabase.Default.Find("Leap_Attack")!; // 跃击：攻击 / 物理
    private static readonly Skill FireMagus = SkillDatabase.Default.Find("Summon_Fire_Magus")!; // 召唤火焰之灵

    private static readonly AttackWeaponSnapshot Weapon = new(
        "测试武器", new[] { "100 - 100 物理伤害", "500 暴击值", "2 攻击速度" }, Array.Empty<WeaponAffixText>());

    private static BuildAffixList ListOf(params string[] texts) => ListOfLines(texts.Select(t => ("T2", t)).ToArray());

    private static BuildAffixList ListOfLines(params (string Badge, string Text)[] items)
    {
        var lines = items.Select(i => new BuildAffixLine("前缀 1", i.Badge, "测试", i.Text, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("装备", "武器1", "测试物品", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static CalculatorComputationResult Compute(
        BuildAffixList list, Skill? skill = null, DamageCalcMode mode = DamageCalcMode.Dot,
        AttackWeaponSnapshot? weapon = null)
        => CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, skill?.Id, 0, skill, 20, weapon, CalcMode: mode));

    [Fact]
    public void NormalDotDamage_Plus30Percent_MultipliesDotDpsBy1_3_OnlyInDotMode()
    {
        // 烈焰之径 Lv.20 火焰持续点伤 932；收割 0.5 秒 → 持续秒伤 932 × 0.5 = 466
        BuildAffixList baselineList = ListOf("造成持续伤害时，收割 0.5 秒持续伤害");
        CalculatorComputationResult baseline = Compute(baselineList, Flames, DamageCalcMode.Dot);
        Assert.Equal(932, baseline.Dot!.TotalFlatDotDamage, 6);
        Assert.Equal(466, baseline.Dot.ContinuousDps, 6);
        Assert.Equal(0, baseline.Dot.Rows[CalcAffixStatRow.DotDamageBonus].ResultValue, 6);

        BuildAffixList list = ListOf("造成持续伤害时，收割 0.5 秒持续伤害", "+30% 持续伤害");
        CalculatorComputationResult dot = Compute(list, Flames, DamageCalcMode.Dot);

        // 持续模式：普通持续伤害加成 30% → 466 × 1.3 = 605.8
        Assert.Equal(30, dot.Dot!.Rows[CalcAffixStatRow.DotDamageBonus].ResultValue, 6);
        Assert.Equal("+30%", dot.Dot.Rows[CalcAffixStatRow.DotDamageBonus].ValueText);
        Assert.Contains(dot.Dot.Rows[CalcAffixStatRow.DotDamageBonus].Contributions,
            c => c.Text == "+30% 持续伤害" && c.Value == 30 && c.Kind == StatAffixContributionKind.Percent);
        Assert.Equal(466 * 1.3, dot.Dot.ContinuousDps, 6);
        Assert.Equal(466 * 1.3, dot.Dot.Rows[CalcAffixStatRow.ContinuousDps].ResultValue, 6);

        // 直击模式：持续专属词缀不进入计算（行值 0、持续秒伤回到基线）
        CalculatorComputationResult hit = Compute(list, Flames, DamageCalcMode.Hit);
        Assert.Equal(0, hit.Dot!.Rows[CalcAffixStatRow.DotDamageBonus].ResultValue, 6);
        Assert.Equal(466, hit.Dot.ContinuousDps, 6);
    }

    [Fact]
    public void ExtraDotDamage_IsIndependentMultiplier_AndStacksWithNormalDotAndGenericExtra()
    {
        // 额外 +10% 持续伤害：独立乘区 ×1.1 → 466 × 1.1 = 512.6；不进入通用额外伤害加成行
        CalculatorComputationResult extra = Compute(
            ListOf("造成持续伤害时，收割 0.5 秒持续伤害", "额外 +10% 持续伤害"), Flames, DamageCalcMode.Dot);
        Assert.Equal(10, extra.Dot!.Rows[CalcAffixStatRow.DotExtraDamageBonus].ResultValue, 6);
        Assert.Equal(1.1, extra.Dot.Rows[CalcAffixStatRow.DotExtraDamageBonus].ExtraFactor, 6);
        Assert.Contains(extra.Dot.Rows[CalcAffixStatRow.DotExtraDamageBonus].Contributions,
            c => c.Text == "额外 +10% 持续伤害" && c.Kind == StatAffixContributionKind.Extra);
        Assert.Equal(466 * 1.1, extra.Dot.ContinuousDps, 6);
        Assert.Equal(1.0, extra.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);
        Assert.DoesNotContain(extra.StatResults[CalcAffixStatRow.ExtraDamageBonus].Contributions,
            c => c.Text.Contains("持续伤害", StringComparison.Ordinal));

        // 普通持续伤害（加算池）× 额外持续伤害（独立乘区）：466 × 1.3 × 1.1
        CalculatorComputationResult both = Compute(
            ListOf("造成持续伤害时，收割 0.5 秒持续伤害", "+30% 持续伤害", "额外 +10% 持续伤害"), Flames, DamageCalcMode.Dot);
        Assert.Equal(466 * 1.3 * 1.1, both.Dot!.ContinuousDps, 6);

        // 通用「额外 +20% 伤害」进通用额外伤害乘区（×1.2），与额外持续伤害乘区（×1.1）各自独立相乘
        CalculatorComputationResult withGenericExtra = Compute(
            ListOf("造成持续伤害时，收割 0.5 秒持续伤害", "额外 +20% 伤害", "额外 +10% 持续伤害"), Flames, DamageCalcMode.Dot);
        Assert.Equal(1.2, withGenericExtra.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);
        Assert.Equal(1.1, withGenericExtra.Dot!.Rows[CalcAffixStatRow.DotExtraDamageBonus].ExtraFactor, 6);
        Assert.Equal(466 * 1.2 * 1.1, withGenericExtra.Dot.ContinuousDps, 6);
    }

    [Fact]
    public void NormalDotDamage_AndGenericDamage_AreAdditive_NotMultiplicative()
    {
        // +20% 伤害 + +30% 持续伤害 → 同一普通增伤池 +50% → 466 × 1.5 = 699（与单条 +50% 伤害 等价）
        CalculatorComputationResult with50 = Compute(
            ListOf("造成持续伤害时，收割 0.5 秒持续伤害", "+50% 伤害"), Flames, DamageCalcMode.Dot);
        CalculatorComputationResult additive = Compute(
            ListOf("造成持续伤害时，收割 0.5 秒持续伤害", "+20% 伤害", "+30% 持续伤害"), Flames, DamageCalcMode.Dot);

        Assert.Equal(466 * 1.5, with50.Dot!.ContinuousDps, 6);
        Assert.Equal(with50.Dot.ContinuousDps, additive.Dot!.ContinuousDps, 6);
        Assert.Equal(30, additive.Dot.Rows[CalcAffixStatRow.DotDamageBonus].ResultValue, 6);
        Assert.NotEqual(466 * 1.2 * 1.3, additive.Dot.ContinuousDps, 3);
    }

    [Fact]
    public void ElementLimitedDotDamage_OnlyAppliesToMatchingElementPool()
    {
        // 烈焰之径（火焰池 932）+ 附加 100 物理创伤点伤（创伤→物理池 100）+ 收割 0.5 秒
        BuildAffixList baselineList = ListOf(
            "造成持续伤害时，收割 0.5 秒持续伤害",
            "附加 100 - 100 基础创伤伤害");
        CalculatorComputationResult baseline = Compute(baselineList, Flames, DamageCalcMode.Dot);
        Assert.Equal(932, baseline.Dot!.Rows[CalcAffixStatRow.DotFireFlat].ResultValue, 6);
        Assert.Equal(100, baseline.Dot.Rows[CalcAffixStatRow.DotTraumaFlat].ResultValue, 6);
        Assert.Equal((932 + 100) * 0.5, baseline.Dot.ContinuousDps, 6);

        // +50% 火焰持续伤害：只作用于火焰池 → (932 × 1.5 + 100 × 1.0) × 0.5 = 749
        CalculatorComputationResult fire = Compute(
            ListOf("造成持续伤害时，收割 0.5 秒持续伤害", "附加 100 - 100 基础创伤伤害", "+50% 火焰持续伤害"),
            Flames, DamageCalcMode.Dot);
        // 元素持续伤害行按当前持续秒伤类型适配（火焰池 932 × 50% + 物理池 100 × 0%）÷ 1032 = 45.155%
        Assert.Equal((932 * 50 + 100 * 0) / 1032.0, fire.Dot!.Rows[CalcAffixStatRow.DotElementDamageBonus].ResultValue, 6);
        Assert.Contains(fire.Dot.Rows[CalcAffixStatRow.DotElementDamageBonus].Contributions,
            c => c.Text == "+50% 火焰持续伤害" && c.Value == 50);
        Assert.Equal((932 * 1.5 + 100) * 0.5, fire.Dot.ContinuousDps, 6);

        // +50% 冰冷持续伤害：对火焰池 / 物理池均不生效 → 与基线一致，且元素持续伤害行按当前持续秒伤类型适配后显示 0%
        CalculatorComputationResult coldOnFire = Compute(
            ListOf("造成持续伤害时，收割 0.5 秒持续伤害", "附加 100 - 100 基础创伤伤害", "+50% 冰冷持续伤害"),
            Flames, DamageCalcMode.Dot);
        Assert.Equal(baseline.Dot.ContinuousDps, coldOnFire.Dot!.ContinuousDps, 6);
        Assert.Equal(0, coldOnFire.Dot.Rows[CalcAffixStatRow.DotElementDamageBonus].ResultValue, 6);

        // 寒霜地面（冰冷池）：火焰限定不生效；冰冷 / 冰霜（归一化）限定生效
        // 寒霜地面为地面技能，自带「每消耗 1 地面蓄能，该次技能额外 26% 伤害」→ 持续秒伤另乘额外伤害乘区 ×1.26
        const double FrostGroundChargeExtra = 1.26;
        CalculatorComputationResult frostBase = Compute(
            ListOf("造成持续伤害时，收割 0.5 秒持续伤害"), FrostTerra, DamageCalcMode.Dot);
        double coldFlat = frostBase.Dot!.Rows[CalcAffixStatRow.DotColdFlat].ResultValue;
        Assert.True(coldFlat > 0);
        Assert.Equal(1.26, frostBase.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);
        Assert.Equal(coldFlat * 0.5 * FrostGroundChargeExtra, frostBase.Dot.ContinuousDps, 6);

        CalculatorComputationResult frostFire = Compute(
            ListOf("造成持续伤害时，收割 0.5 秒持续伤害", "+50% 火焰持续伤害"), FrostTerra, DamageCalcMode.Dot);
        Assert.Equal(frostBase.Dot.ContinuousDps, frostFire.Dot!.ContinuousDps, 6);
        Assert.Equal(0, frostFire.Dot.Rows[CalcAffixStatRow.DotElementDamageBonus].ResultValue, 6);

        CalculatorComputationResult frostCold = Compute(
            ListOf("造成持续伤害时，收割 0.5 秒持续伤害", "+50% 冰冷持续伤害"), FrostTerra, DamageCalcMode.Dot);
        Assert.Equal(coldFlat * 1.5 * 0.5 * FrostGroundChargeExtra, frostCold.Dot!.ContinuousDps, 6);
        Assert.Equal(50, frostCold.Dot.Rows[CalcAffixStatRow.DotElementDamageBonus].ResultValue, 6);

        CalculatorComputationResult frostColdAlias = Compute(
            ListOf("造成持续伤害时，收割 0.5 秒持续伤害", "+50% 冰霜持续伤害"), FrostTerra, DamageCalcMode.Dot);
        Assert.Equal(coldFlat * 1.5 * 0.5 * FrostGroundChargeExtra, frostColdAlias.Dot!.ContinuousDps, 6);

        // 真实混合行「+9% 火焰持续伤害\n+9% 召唤物火焰伤害」：只取火焰持续伤害 9%（召唤物行不影响角色）
        CalculatorComputationResult mixed = Compute(
            ListOf("造成持续伤害时，收割 0.5 秒持续伤害", "+9% 火焰持续伤害\n+9% 召唤物火焰伤害"), Flames, DamageCalcMode.Dot);
        Assert.Equal(9, mixed.Dot!.Rows[CalcAffixStatRow.DotElementDamageBonus].ResultValue, 6);
        Assert.Equal(932 * 1.09 * 0.5, mixed.Dot.ContinuousDps, 6);
    }

    [Fact]
    public void ConditionalOwnershipAndDescriptionTexts_AreExcluded()
    {
        BuildAffixList list = ListOf(
            "拥有迷踪时，额外 +30% 持续伤害",
            "当你处于屏障状态时， +(70-75)% 持续伤害",
            "迷踪获得额外效果：每 1 点迷踪值， +2% 持续伤害",
            "迷踪获得额外效果：每 1 点迷踪值，额外 +0.75% 持续伤害",
            "新神正在平衡秩序与混乱\n每有 1 点秩序值，额外 0.13% 持续伤害",
            "范围内的所有小型天赋还获得： +6% 持续伤害",
            "范围内的所有中型天赋还获得： 10.5% 持续伤害",
            "额外 #% 持续伤害",
            "受到持续伤害时，每秒自然回复 (9-10)% 生命",
            "额外 -50% 受到的持续伤害",
            "辅助持续或能造成异常状态的技能。\n被辅助技能对加剧值达到上限的敌人额外 +21% 持续伤害",
            "持续伤害有 35% 几率扩散至近处目标",
            "被辅助技能造成的持续伤害改为在 30% - 300% 之间随机变化",
            "该技能造成的持续伤害状态无法扩散（不含异常状态）",
            "对最大伤害加成与额外加成的 90% 同样于持续伤害",
            "召唤物 +30% 持续伤害",
            "造成持续伤害时，收割 0.5 秒持续伤害");

        CalculatorComputationResult result = Compute(list, Flames, DamageCalcMode.Dot);
        Assert.Equal(0, result.Dot!.Rows[CalcAffixStatRow.DotDamageBonus].ResultValue, 6);
        Assert.Empty(result.Dot.Rows[CalcAffixStatRow.DotDamageBonus].Contributions);
        Assert.Equal(0, result.Dot.Rows[CalcAffixStatRow.DotElementDamageBonus].ResultValue, 6);
        Assert.Empty(result.Dot.Rows[CalcAffixStatRow.DotElementDamageBonus].Contributions);
        Assert.Equal(0, result.Dot.Rows[CalcAffixStatRow.DotExtraDamageBonus].ResultValue, 6);
        Assert.Equal(1.0, result.Dot.Rows[CalcAffixStatRow.DotExtraDamageBonus].ExtraFactor, 6);
        Assert.Empty(result.Dot.Rows[CalcAffixStatRow.DotExtraDamageBonus].Contributions);
        Assert.Equal(466, result.Dot.ContinuousDps, 6);
    }

    [Theory]
    [InlineData("+12% 持续伤害", 12, 0)]
    [InlineData("+24% 持续伤害", 24, 0)]
    [InlineData("+(162-183)% 持续伤害", 183, 0)]
    [InlineData("10.5% 持续伤害", 10.5, 0)]
    [InlineData("+18% 火焰持续伤害", 0, 0)]
    [InlineData("额外 +8% 持续伤害", 0, 8)]
    [InlineData("额外 +(6-8)% 持续伤害", 0, 8)]
    [InlineData("额外 36.5% 持续伤害", 0, 36.5)]
    [InlineData("激活光环，自身和一定范围内的所有友军获得增益：\n额外 +16% 持续伤害", 0, 16)]
    [InlineData("范围内的所有中型天赋还获得： +6% 持续伤害", 0, 0)]
    [InlineData("迷踪获得额外效果：每 1 点迷踪值， +2.5% 持续伤害", 0, 0)]
    [InlineData("当你处于屏障状态时， +(90-100)% 持续伤害", 0, 0)]
    [InlineData("拥有迷踪时，额外 +30% 持续伤害", 0, 0)]
    [InlineData("额外 #% 持续伤害", 0, 0)]
    public void RealAffixTextForms_ClassifyNormalExtraOrExcluded(string text, double expectedNormal, double expectedExtra)
    {
        CalculatorComputationResult result = Compute(ListOf(text), Flames, DamageCalcMode.Dot);
        Assert.Equal(expectedNormal, result.Dot!.Rows[CalcAffixStatRow.DotDamageBonus].ResultValue, 6);
        Assert.Equal(expectedExtra, result.Dot.Rows[CalcAffixStatRow.DotExtraDamageBonus].ResultValue, 6);
        double expectedElement = text.Contains("+18% 火焰持续伤害", StringComparison.Ordinal) ? 18 : 0;
        Assert.Equal(expectedElement, result.Dot.Rows[CalcAffixStatRow.DotElementDamageBonus].ResultValue, 6);
    }

    [Fact]
    public void Range_UsesUpperEndpoint_AndTalentPointsScale_AndNegativeExtraUsesClamp()
    {
        // 区间取上限：+(17-22)% 持续伤害 → 22；与 +12% 共 34
        CalculatorComputationResult ranged = Compute(
            ListOf("造成持续伤害时，收割 0.5 秒持续伤害", "+(17-22)% 持续伤害", "+12% 持续伤害"), Flames, DamageCalcMode.Dot);
        Assert.Equal(34, ranged.Dot!.Rows[CalcAffixStatRow.DotDamageBonus].ResultValue, 6);
        Assert.Equal(466 * 1.34, ranged.Dot.ContinuousDps, 6);

        // 天赋 3/3 点：+10% 持续伤害 → 30%；无 + 号且数字前为「额外」的「额外 36.5% 持续伤害」→ 额外乘区 ×1.365
        BuildAffixList talentList = ListOfLines(
            ("3/3 点", "+10% 持续伤害"),
            ("T1", "额外 36.5% 持续伤害"),
            ("T1", "造成持续伤害时，收割 0.5 秒持续伤害"));
        CalculatorComputationResult talent = Compute(talentList, Flames, DamageCalcMode.Dot);
        Assert.Equal(30, talent.Dot!.Rows[CalcAffixStatRow.DotDamageBonus].ResultValue, 6);
        Assert.Equal(1.365, talent.Dot.Rows[CalcAffixStatRow.DotExtraDamageBonus].ExtraFactor, 6);
        Assert.Equal(466 * 1.3 * 1.365, talent.Dot.ContinuousDps, 6);

        // 额外 -99% 持续伤害：乘区 max(0, 1 − 0.99) = 0.01
        CalculatorComputationResult negative = Compute(
            ListOf("造成持续伤害时，收割 0.5 秒持续伤害", "额外 -99% 持续伤害"), Flames, DamageCalcMode.Dot);
        Assert.Equal(0.01, negative.Dot!.Rows[CalcAffixStatRow.DotExtraDamageBonus].ExtraFactor, 9);
        Assert.Equal(466 * 0.01, negative.Dot.ContinuousDps, 6);

        // 多条额外词缀各自独立相乘：额外 +(6-8)%（取上限 8）× 额外 +10% = 1.08 × 1.1
        CalculatorComputationResult extraRange = Compute(
            ListOf("造成持续伤害时，收割 0.5 秒持续伤害", "额外 +(6-8)% 持续伤害", "额外 +10% 持续伤害"),
            Flames, DamageCalcMode.Dot);
        Assert.Equal(1.08 * 1.1, extraRange.Dot!.Rows[CalcAffixStatRow.DotExtraDamageBonus].ExtraFactor, 6);
        Assert.Equal(466 * 1.08 * 1.1, extraRange.Dot.ContinuousDps, 6);
    }

    [Fact]
    public void HitAndSummonModes_AreUnaffected_ByDotDamageAffixes()
    {
        // 直击模式（灰烬之锤，非位移攻击技能）：加入持续伤害专属词缀后角色直击秒伤不变，持续专属行为 0 / ×1
        // （跃击等位移技能不计算 DPS，不作为直击模式样本）
        Skill hitSkill = SkillDatabase.Default.Find("Hammer_of_Ash")!;
        CalculatorComputationResult hitBase = Compute(ListOf("+20% 伤害"), hitSkill, DamageCalcMode.Hit, Weapon);
        CalculatorComputationResult hitWithDot = Compute(
            ListOf("+20% 伤害", "+30% 持续伤害", "额外 +10% 持续伤害", "+50% 火焰持续伤害"),
            hitSkill, DamageCalcMode.Hit, Weapon);
        Assert.True(hitBase.Dps!.TotalDps > 0);
        Assert.Equal(hitBase.Dps.TotalDps, hitWithDot.Dps!.TotalDps, 6);
        Assert.Equal(0, hitWithDot.Dot!.Rows[CalcAffixStatRow.DotDamageBonus].ResultValue, 6);
        Assert.Equal(0, hitWithDot.Dot.Rows[CalcAffixStatRow.DotElementDamageBonus].ResultValue, 6);
        Assert.Equal(1.0, hitWithDot.Dot.Rows[CalcAffixStatRow.DotExtraDamageBonus].ExtraFactor, 6);

        // 召唤模式（召唤火焰之灵）：召唤物秒伤不变，持续专属行为 0 / ×1
        CalculatorComputationResult summonBase = Compute(ListOf(), FireMagus, DamageCalcMode.Summon);
        CalculatorComputationResult summonWithDot = Compute(
            ListOf("+30% 持续伤害", "额外 +10% 持续伤害", "+50% 火焰持续伤害"), FireMagus, DamageCalcMode.Summon);
        Assert.NotNull(summonBase.Summon);
        Assert.NotNull(summonWithDot.Summon);
        Assert.True(summonBase.Summon!.Dps > 0);
        Assert.Equal(summonBase.Summon.Dps, summonWithDot.Summon!.Dps, 6);
        Assert.Equal(0, summonWithDot.Dot!.Rows[CalcAffixStatRow.DotDamageBonus].ResultValue, 6);
        Assert.Equal(0, summonWithDot.Dot.Rows[CalcAffixStatRow.DotElementDamageBonus].ResultValue, 6);
        Assert.Equal(1.0, summonWithDot.Dot.Rows[CalcAffixStatRow.DotExtraDamageBonus].ExtraFactor, 6);

        // 持续模式（烈焰之径）：同一词缀组合在持续模式下生效 → +20% 与 +30% 加算为 +50%，火焰限定 +50% 作用于火焰池，额外 ×1.1
        BuildAffixList dotList = ListOf(
            "造成持续伤害时，收割 0.5 秒持续伤害",
            "+20% 伤害", "+30% 持续伤害", "额外 +10% 持续伤害", "+50% 火焰持续伤害");
        CalculatorComputationResult dot = Compute(dotList, Flames, DamageCalcMode.Dot);
        Assert.Equal(466 * (1 + 0.5 + 0.5) * 1.1, dot.Dot!.ContinuousDps, 6);
        Assert.Equal(30, dot.Dot.Rows[CalcAffixStatRow.DotDamageBonus].ResultValue, 6);
        Assert.Equal(50, dot.Dot.Rows[CalcAffixStatRow.DotElementDamageBonus].ResultValue, 6);
        Assert.Equal(1.1, dot.Dot.Rows[CalcAffixStatRow.DotExtraDamageBonus].ExtraFactor, 6);
    }
}
