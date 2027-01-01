using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 技能模式（2027-01-01 需求，用户确认口径）：
/// 1. 连携技能：平均（起手1 + 起手2 + 终结三段全中倍率取平均）/ 终结（仅终结段全中），全中累加（起手2 次数 ×、终结额外次数 ×、分身按衰减累加、终结增幅 ×(1+N%)）；
/// 2. 破击技能：普通（面板倍率）/ 破击（消耗破击蓄能增益 + 满层全中，按技能逐条解析）；
/// 3. 法术主动技能：普通（不计纠缠 / 迸发词缀）/ 纠缠（视为纠缠法术）/ 迸发（速度改用配置页每秒迸发触发次数、额外乘区 × 层数 × 专有乘区、施法速度不计入）。
/// 旧逻辑已删除：仅装备「法术纠缠」辅助不再自动视为纠缠；任何技能不再按旧「法术迸发理论收益」计入伤害。
/// </summary>
public sealed class SkillModeTests
{
    private static Skill Skill(string id) => SkillDatabase.Default.Find(id)!;

    private static readonly AttackWeaponSnapshot TestWeapon = new(
        "测试法杖", new[] { "100 - 100 物理伤害", "1.5 攻击速度", "500 暴击值" }, Array.Empty<WeaponAffixText>());

    private static BuildAffixList ListOf(params string[] texts)
    {
        var lines = texts.Select(t => new BuildAffixLine("前缀 1", "T2", "测试", t, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("装备", "武器1", "测试物品", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static CalculatorComputationResult Compute(
        BuildAffixList list, Skill skill,
        ComboSkillMode comboMode = ComboSkillMode.Average,
        BreakSkillMode breakMode = BreakSkillMode.Normal,
        SpellSkillMode spellMode = SpellSkillMode.Normal,
        double burstTriggersPerSecond = 5)
        => CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, skill.Id, 0, skill, 20, TestWeapon,
            SkillHitMode: SkillHitMode.OneProjectile,
            SpellBurstTriggersPerSecond: burstTriggersPerSecond,
            ComboSkillMode: comboMode,
            BreakSkillMode: breakMode,
            SpellSkillMode: spellMode));

    [Fact]
    public void SkillModeRules_ClassifiesByTags()
    {
        string[] comboIds = { "Crescent_Slash", "Serpent_Beam", "Gale_Slash", "Spectral_Slash" };
        string[] breakIds = { "Leap_Attack", "Hammer_of_Ash", "Frost_Impact", "Charged_Pummel", "Savage_Charge", "Groundshaker" };

        foreach (string id in comboIds)
        {
            Assert.True(SkillModeRules.IsComboSkill(Skill(id)), id);
            Assert.False(SkillModeRules.IsBreakSkill(Skill(id)), id);
        }

        foreach (string id in breakIds)
        {
            Assert.True(SkillModeRules.IsBreakSkill(Skill(id)), id);
            Assert.False(SkillModeRules.IsComboSkill(Skill(id)), id);
        }

        Skill chromatic = Skill("Chromatic_Shot"); // 法术 + 投射物 主动技能
        Assert.True(SkillModeRules.IsSpellSkill(chromatic));
        Assert.False(SkillModeRules.IsComboSkill(chromatic));
        Assert.False(SkillModeRules.IsBreakSkill(chromatic));

        // 魔灵被动带「法术」标签但不是主动技能 → 不适用法术技能模式
        Assert.False(SkillModeRules.IsSpellSkill(Skill("Summon_Fire_Magus")));
        Assert.False(SkillModeRules.IsSpellSkill(Skill("Leap_Attack")));
        Assert.False(SkillModeRules.IsSpellSkill(null));

        Assert.Equal("平均", SkillModeRules.DisplayName(ComboSkillMode.Average));
        Assert.Equal("终结", SkillModeRules.DisplayName(ComboSkillMode.Finisher));
        Assert.Equal("普通", SkillModeRules.DisplayName(BreakSkillMode.Normal));
        Assert.Equal("破击", SkillModeRules.DisplayName(BreakSkillMode.Break));
        Assert.Equal("普通", SkillModeRules.DisplayName(SpellSkillMode.Normal));
        Assert.Equal("纠缠", SkillModeRules.DisplayName(SpellSkillMode.Tangle));
        Assert.Equal("迸发", SkillModeRules.DisplayName(SpellSkillMode.Burst));
    }

    // ---- 连携技能（Lv20 倍率表） ----
    [Theory]
    [InlineData("Crescent_Slash", 5.50, 6.50)]     // 碎月弧光斩：502 / 83×6=498 / 100×5×1.3=650
    [InlineData("Serpent_Beam", 1.10, 1.30)]       // 流焰炎蛇引：100 / 100 / 100×1.3=130（固定点伤按 100%）
    [InlineData("Gale_Slash", 4.477, 5.291)]       // 疾风裂地斩：407 / 407 / 407×1.3=529.1
    [InlineData("Spectral_Slash", 3.9174, 3.6322)] // 分身灵爆斩：406 / 406 / 127×(1+4×0.3)×1.3=363.22
    public void ComboSkillResolver_MatchesApprovedTable_AndReplacesPanelMultiplier(
        string id, double expectedAverage, double expectedFinisher)
    {
        Skill skill = Skill(id);
        ComboSkillProfile profile = ComboSkillResolver.Resolve(skill, 20, ComboSkillMode.Average);
        Assert.Equal(expectedAverage, profile.AverageFactor, 4);
        Assert.Equal(expectedFinisher, profile.FinisherFactor, 4);
        Assert.Equal(expectedAverage, ComboSkillResolver.MultiplierFactor(skill, 20, ComboSkillMode.Average), 4);
        Assert.Equal(expectedFinisher, ComboSkillResolver.MultiplierFactor(skill, 20, ComboSkillMode.Finisher), 4);

        // 计算链路：最终基础点伤倍率 = 等效绝对倍率（不再与面板倍率重复相乘）
        CalculatorComputationResult average = Compute(BuildAffixList.Empty, skill, comboMode: ComboSkillMode.Average);
        CalculatorComputationResult finisher = Compute(BuildAffixList.Empty, skill, comboMode: ComboSkillMode.Finisher);
        Assert.Equal(expectedAverage, average.BasicFlatDamage.Multiplier, 3);
        Assert.Equal(expectedFinisher, finisher.BasicFlatDamage.Multiplier, 3);
        Assert.Contains("连携", average.BasicFlatDamage.ModeNote ?? string.Empty, StringComparison.Ordinal);
    }

    [Fact]
    public void ComboSkillMode_AverageVersusFinisher_ScalesDpsByMultiplierRatio()
    {
        Skill gale = Skill("Gale_Slash");
        CalculatorComputationResult average = Compute(BuildAffixList.Empty, gale, comboMode: ComboSkillMode.Average);
        CalculatorComputationResult finisher = Compute(BuildAffixList.Empty, gale, comboMode: ComboSkillMode.Finisher);
        Assert.Equal(5.291 / 4.477, finisher.Dps!.TotalDps / average.Dps!.TotalDps, 4);
    }

    // ---- 破击技能（Lv20 倍率表：普通 = 面板倍率；破击 = 消耗蓄能 + 满层全中） ----
    [Theory]
    [InlineData("Leap_Attack", 1.0, 400.0, 2.28)]                        // 跃击：每次 +20% × 最多 20 次 = +400% 技能增伤（普通增伤池）
    [InlineData("Hammer_of_Ash", 17.64, 0.0, 65.0916)]                   // 灰烬之锤：6509.16% / 369%
    [InlineData("Frost_Impact", 6.187, 0.0, 16.33368)]                   // 寒霜破击：4 波叠乘 1+1.3+1.69+2.197=6.187
    [InlineData("Charged_Pummel", 2191.0 / 438.0, 0.0, 21.91)]           // 充能猛击：2191% / 438%
    [InlineData("Savage_Charge", 19.0, 0.0, 10.83)]                      // 野蛮冲锋：570%×1.9=1083% / 57%
    [InlineData("Groundshaker", 6.0, 0.0, 13.62)]                        // 震撼大地：227%+1135%=1362% / 227%
    public void BreakSkillResolver_MatchesApprovedTable_AndReplacesPanelMultiplier(
        string id, double expectedFactor, double expectedNormalPct, double expectedMultiplier)
    {
        Skill skill = Skill(id);

        // 普通模式：中性结果，基础点伤倍率 = 面板倍率
        BreakSkillProfile normalProfile = BreakSkillResolver.Resolve(skill, 20, BreakSkillMode.Normal);
        Assert.Equal(1.0, normalProfile.MultiplierFactor, 9);
        Assert.Equal(0.0, normalProfile.NormalDamagePct, 9);
        CalculatorComputationResult normal = Compute(BuildAffixList.Empty, skill, breakMode: BreakSkillMode.Normal);
        Assert.Equal(expectedMultiplier / expectedFactor, normal.BasicFlatDamage.Multiplier, 4);

        // 破击模式
        BreakSkillProfile breakProfile = BreakSkillResolver.Resolve(skill, 20, BreakSkillMode.Break);
        Assert.Equal(expectedFactor, breakProfile.MultiplierFactor, 4);
        Assert.Equal(expectedNormalPct, breakProfile.NormalDamagePct, 4);

        CalculatorComputationResult breakResult = Compute(BuildAffixList.Empty, skill, breakMode: BreakSkillMode.Break);
        Assert.Equal(expectedMultiplier, breakResult.BasicFlatDamage.Multiplier, 3);
        Assert.Contains("破击模式", breakResult.BasicFlatDamage.ModeNote ?? string.Empty, StringComparison.Ordinal);
    }

    [Fact]
    public void BreakSkillMode_MultiplierAndNormalDamagePct_AffectDps()
    {
        // 灰烬之锤：倍率因子直接线性放大 DPS
        Skill hammer = Skill("Hammer_of_Ash");
        CalculatorComputationResult normal = Compute(BuildAffixList.Empty, hammer, breakMode: BreakSkillMode.Normal);
        CalculatorComputationResult breakResult = Compute(BuildAffixList.Empty, hammer, breakMode: BreakSkillMode.Break);
        Assert.Equal(6509.16 / 369.0, breakResult.Dps!.TotalDps / normal.Dps!.TotalDps, 4);

        // 跃击：破击模式 = 普通增伤池 +400%
        Skill leap = Skill("Leap_Attack");
        CalculatorComputationResult leapNormal = Compute(BuildAffixList.Empty, leap, breakMode: BreakSkillMode.Normal);
        CalculatorComputationResult leapBreak = Compute(BuildAffixList.Empty, leap, breakMode: BreakSkillMode.Break);
        Assert.Equal(400.0, leapBreak.Dps!.GenericIncreasePercent - leapNormal.Dps!.GenericIncreasePercent, 6);
        Assert.Contains(leapBreak.Dps.GenericContributions, c => c.CustomLabel == "技能模式");
        double expectedRatio = (100.0 + leapBreak.Dps.GenericIncreasePercent) / (100.0 + leapNormal.Dps.GenericIncreasePercent);
        Assert.Equal(expectedRatio, leapBreak.Dps.TotalDps / leapNormal.Dps.TotalDps, 4);
    }

    // ---- 法术技能三种模式 ----
    [Fact]
    public void SpellMode_Normal_IgnoresTangleAndBurstAffixes()
    {
        Skill chromatic = Skill("Chromatic_Shot");
        BuildAffixList tangleAndBurst = ListOf(
            "+9% 纠缠伤害", "+(40-50)% 纠缠伤害加深",
            "法术迸发上限 +6", "法术迸发释放的技能额外 +(140-146)% 击中伤害");

        CalculatorComputationResult baseline = Compute(BuildAffixList.Empty, chromatic);
        CalculatorComputationResult normal = Compute(tangleAndBurst, chromatic, spellMode: SpellSkillMode.Normal);
        Assert.Equal(baseline.Dps!.TotalDps, normal.Dps!.TotalDps, 4);
        Assert.Equal(baseline.Dps.GenericIncreasePercent, normal.Dps.GenericIncreasePercent, 6);
        Assert.Equal(1.0, normal.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);
        Assert.Equal("施法速度", normal.Dps.SpeedKind);
    }

    [Fact]
    public void SpellMode_Tangle_AppliesTangleAffixes_ButNotBurstAffixes()
    {
        Skill chromatic = Skill("Chromatic_Shot");
        BuildAffixList deepenOnly = ListOf("+(40-50)% 纠缠伤害加深");
        BuildAffixList deepenAndBurst = ListOf(
            "+(40-50)% 纠缠伤害加深",
            "法术迸发上限 +6", "法术迸发释放的技能额外 +(140-146)% 击中伤害");

        CalculatorComputationResult baseline = Compute(BuildAffixList.Empty, chromatic);
        CalculatorComputationResult normal = Compute(deepenOnly, chromatic, spellMode: SpellSkillMode.Normal);
        CalculatorComputationResult tangle = Compute(deepenOnly, chromatic, spellMode: SpellSkillMode.Tangle);
        CalculatorComputationResult tangleWithBurst = Compute(deepenAndBurst, chromatic, spellMode: SpellSkillMode.Tangle);

        // 纠缠模式：纠缠伤害加深进入额外乘区 ×1.5，普通模式不计入
        Assert.Equal(baseline.Dps!.TotalDps, normal.Dps!.TotalDps, 4);
        Assert.Equal("施法速度", tangle.Dps!.SpeedKind);
        Assert.Equal(1.5, tangle.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor
            / normal.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 5);
        Assert.Equal(1.5, tangle.Dps.TotalDps / normal.Dps.TotalDps, 4);

        // 纠缠模式不计入迸发词缀
        Assert.Equal(tangle.Dps.TotalDps, tangleWithBurst.Dps!.TotalDps, 4);
    }

    [Fact]
    public void SpellMode_Burst_UsesTriggerRateAndBurstExtraFactor_IgnoresCastSpeed()
    {
        Skill chromatic = Skill("Chromatic_Shot");
        BuildAffixList burstList = ListOf(
            "法术迸发上限 +6", "法术迸发释放的技能额外 +(140-146)% 击中伤害");
        BuildAffixList burstAndCastSpeed = ListOf(
            "法术迸发上限 +6", "法术迸发释放的技能额外 +(140-146)% 击中伤害", "+100% 施法速度");

        CalculatorComputationResult normal = Compute(BuildAffixList.Empty, chromatic);
        CalculatorComputationResult burstNormal = Compute(burstList, chromatic, spellMode: SpellSkillMode.Normal);
        // 普通模式：迸发词缀不生效
        Assert.Equal(normal.Dps!.TotalDps, burstNormal.Dps!.TotalDps, 4);

        // 迸发模式：速度 = 配置页每秒迸发触发次数（5），额外乘区 × 层数 6 × 专有乘区 2.46 = ×14.76
        CalculatorComputationResult burst = Compute(burstList, chromatic, spellMode: SpellSkillMode.Burst);
        Assert.Equal("迸发频率", burst.Dps!.SpeedKind);
        Assert.Equal(5, burst.Dps.Speed, 9);
        const double burstFactor = 6 * 2.46;
        Assert.Equal(burstFactor * 5.0 / normal.Dps.Speed, burst.Dps.TotalDps / normal.Dps.TotalDps, 4);

        // 迸发模式：施法速度不计入
        CalculatorComputationResult normalWithCastSpeed = Compute(burstAndCastSpeed, chromatic, spellMode: SpellSkillMode.Normal);
        CalculatorComputationResult burstWithCastSpeed = Compute(burstAndCastSpeed, chromatic, spellMode: SpellSkillMode.Burst);
        Assert.True(normalWithCastSpeed.Dps!.TotalDps > burstNormal.Dps.TotalDps); // 普通模式施法速度生效
        Assert.Equal(burst.Dps.TotalDps, burstWithCastSpeed.Dps!.TotalDps, 4);

        // 迸发模式不视为纠缠：纠缠词缀不计入
        BuildAffixList burstAndTangle = ListOf(
            "法术迸发上限 +6", "法术迸发释放的技能额外 +(140-146)% 击中伤害",
            "+(40-50)% 纠缠伤害加深");
        CalculatorComputationResult burstTangle = Compute(burstAndTangle, chromatic, spellMode: SpellSkillMode.Burst);
        Assert.Equal(burst.Dps.TotalDps, burstTangle.Dps!.TotalDps, 4);
    }

    [Fact]
    public void SpellMode_IsIgnoredForNonSpellSkills()
    {
        Skill leap = Skill("Leap_Attack");
        CalculatorComputationResult normal = Compute(BuildAffixList.Empty, leap, spellMode: SpellSkillMode.Normal);
        CalculatorComputationResult burst = Compute(BuildAffixList.Empty, leap, spellMode: SpellSkillMode.Burst);
        Assert.Equal(normal.Dps!.TotalDps, burst.Dps!.TotalDps, 6);
        Assert.Equal("攻击速度", burst.Dps.SpeedKind);
    }
}
