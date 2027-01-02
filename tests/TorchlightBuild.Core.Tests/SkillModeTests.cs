using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 技能模式（2027-01-01 需求，用户确认口径）：
/// 1. 连携技能：平均（起手1 + 起手2 + 终结三段全中倍率取平均）/ 终结（仅终结段全中），全中累加（起手2 次数 ×、终结额外次数按 min(连携点, 上限) ×、分身按 min(连携点, 上限) 与衰减累加、终结增幅 ×(1 + 连携点数量 × 增幅%)）；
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
        double burstTriggersPerSecond = 5,
        IReadOnlyList<(Skill Support, int Level)>? supports = null,
        int rowIndex = 0)
        => CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, skill.Id, rowIndex, skill, 20, TestWeapon,
            SkillHitMode: SkillHitMode.OneProjectile,
            SelectedSkillSupports: supports,
            SpellBurstTriggersPerSecond: burstTriggersPerSecond,
            ComboSkillMode: comboMode,
            BreakSkillMode: breakMode,
            SpellSkillMode: spellMode));

    private static readonly (Skill Support, int Level)[] SpellTangleSupports =
        { (Skill("Spell_Tangle"), 20) };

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
    [InlineData("Crescent_Slash", 4.933333, 4.80)]   // 碎月弧光斩：502 / 83×6=498 / 100×(1+min(2,4))×(1+2×0.3)=480
    [InlineData("Serpent_Beam", 1.20, 1.60)]         // 流焰炎蛇引：100 / 100 / 100×(1+2×0.3)=160（固定点伤按 100%）
    [InlineData("Gale_Slash", 4.884, 6.512)]         // 疾风裂地斩：407 / 407 / 407×(1+2×0.3)=651.2
    [InlineData("Spectral_Slash", 3.7904, 3.2512)]   // 分身灵爆斩：406 / 406 / 127×(1+min(2,4)×0.3)×(1+2×0.3)=325.12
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
        Assert.Equal(6.512 / 4.884, finisher.Dps!.TotalDps / average.Dps!.TotalDps, 4);
    }

    [Fact]
    public void ComboSkillMode_ComboPointsScaleExtraHitsClonesAndFinisherAmp()
    {
        // 碎月弧光斩：连携点 +1（词缀「+1 点连携起手技获得的连携点」→ 4 点）→ 终结额外伤害 4 次（达上限）、增幅 ×（1 + 4 × 0.3）
        Skill crescent = Skill("Crescent_Slash");
        BuildAffixList extraPoint = ListOf("+1 点连携起手技获得的连携点");
        ComboSkillProfile baseProfile = ComboSkillResolver.Resolve(crescent, 20, ComboSkillMode.Average);
        ComboSkillProfile fourPoints = ComboSkillResolver.Resolve(crescent, 20, ComboSkillMode.Average, 0, 4);
        Assert.Equal(4.80, baseProfile.FinisherFactor, 4);
        Assert.Equal(11.0, fourPoints.FinisherFactor, 4); // 100% × (1+4) × (1+4×0.3) = 1100%
        Assert.Equal((5.02 + 4.98 + 11.0) / 3.0, fourPoints.AverageFactor, 4);

        // 计算链路：连携点行 4 点 → 终结模式倍率 11.0
        CalculatorComputationResult finisher = Compute(extraPoint, crescent, comboMode: ComboSkillMode.Finisher);
        Assert.Equal(11.0, finisher.BasicFlatDamage.Multiplier, 3);
        Assert.Equal(4, finisher.StatResults[CalcAffixStatRow.ComboPoint].ResultValue, 6);

        // 分身灵爆斩：4 点连携点 → 分身 4 个（达上限），终结 127% ×（1 + 4×0.3）×（1 + 4×0.3）= 127% × 2.2 × 2.2 = 614.68%
        Skill spectral = Skill("Spectral_Slash");
        ComboSkillProfile spectral4 = ComboSkillResolver.Resolve(spectral, 20, ComboSkillMode.Finisher, 0, 4);
        Assert.Equal(6.1468, spectral4.FinisherFactor, 4);
    }

    [Fact]
    public void ComboFinisherAmp_AffixSupportAndInnate_FoldIntoFinisherDamage()
    {
        Skill gale = Skill("Gale_Slash");

        // 技能自带 +30%：默认 2 点连携点 → 终结段 407% ×（1 + 2 × 0.30）
        CalculatorComputationResult baseline = Compute(BuildAffixList.Empty, gale, comboMode: ComboSkillMode.Finisher);
        Assert.Equal(30, baseline.StatResults[CalcAffixStatRow.ComboFinisherAmp].ResultValue, 6);
        Assert.Equal(6.512, baseline.BasicFlatDamage.Multiplier, 3);

        // 词缀「+(70-80)% 连携终结技增幅」（区间取上限 80%）→ 行 110%，终结段 ×（1 + 2 × 1.10）= ×3.2
        BuildAffixList amp = ListOf("+(70-80)% 连携终结技增幅");
        CalculatorComputationResult withAffix = Compute(amp, gale, comboMode: ComboSkillMode.Finisher);
        StatAffixResult row = withAffix.StatResults[CalcAffixStatRow.ComboFinisherAmp];
        Assert.Equal(110, row.ResultValue, 6);
        Assert.Equal("110%", row.ValueText);
        Assert.Contains(row.Contributions, c => c.SourceTab == "装备" && c.CustomLabel == "连携终结技增幅" && Math.Abs(c.TotalValue - 80) < 1e-6);
        Assert.Equal(4.07 * (1 + 2 * 1.10), withAffix.BasicFlatDamage.Multiplier, 3);

        // 辅助「调息」Lv.20：被辅助技能 +1 点连携起手技获得的连携点、+13% 连携终结技增幅（与技能自带 +30% 合计 43%，连携点 2 + 2 = 4 点）
        Skill recuperation = Skill("Recuperation");
        CalculatorComputationResult withSupport = CalculatorComputation.Compute(new CalculatorComputationInput(
            BuildAffixList.Empty, 95, 90, 100, 100, 100, gale.Id, 0, gale, 20, TestWeapon,
            SelectedSkillSupports: new[] { (recuperation, 20) }, ComboSkillMode: ComboSkillMode.Finisher));
        StatAffixResult supportRow = withSupport.StatResults[CalcAffixStatRow.ComboFinisherAmp];
        Assert.Equal(43, supportRow.ResultValue, 6);
        Assert.Contains(supportRow.Contributions, c => c.SourceBadge == "辅助" && Math.Abs(c.TotalValue - 13) < 1e-6);
        // 连携点 2（基础）+ 2（调息 +1 点 × 两次起手）= 4 点 → 终结段 407% ×（1 + 4 × 0.43）
        Assert.Equal(4, withSupport.StatResults[CalcAffixStatRow.ComboPoint].ResultValue, 6);
        Assert.Equal(4.07 * (1 + 4 * 0.43), withSupport.BasicFlatDamage.Multiplier, 3);

        // 非连携技能不读取「该技能 +N% 连携终结技增幅」之外的文本，行值为 0%
        Skill leap = Skill("Leap_Attack");
        CalculatorComputationResult nonCombo = Compute(BuildAffixList.Empty, leap, comboMode: ComboSkillMode.Average);
        Assert.Equal(0, nonCombo.StatResults[CalcAffixStatRow.ComboFinisherAmp].ResultValue, 6);
        Assert.Equal("0%", nonCombo.StatResults[CalcAffixStatRow.ComboFinisherAmp].ValueText);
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

        // 跃击（位移技能）：计算入口不计算 DPS；破击模式普通增伤 +400% 仍由 BreakSkillResolver 给出（按普通增伤池加算）
        Skill leap = Skill("Leap_Attack");
        BreakSkillProfile leapBreak = BreakSkillResolver.Resolve(leap, 20, BreakSkillMode.Break);
        Assert.Equal(400.0, leapBreak.NormalDamagePct, 6);
        Assert.Contains("破击模式", leapBreak.Note, StringComparison.Ordinal);
        CalculatorComputationResult leapResult = Compute(BuildAffixList.Empty, leap, breakMode: BreakSkillMode.Break);
        Assert.False(leapResult.Dps!.HasSkill);
        Assert.Equal(0, leapResult.Dps.TotalDps, 6);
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
        // 普通模式同样装备「法术纠缠」（辅助自带额外 +25% 伤害，但不算纠缠技能）：用于剥离辅助本身的增伤
        CalculatorComputationResult normalWithSupport = Compute(deepenOnly, chromatic, spellMode: SpellSkillMode.Normal, supports: SpellTangleSupports);
        CalculatorComputationResult tangle = Compute(deepenOnly, chromatic, spellMode: SpellSkillMode.Tangle, supports: SpellTangleSupports);
        CalculatorComputationResult tangleWithBurst = Compute(deepenAndBurst, chromatic, spellMode: SpellSkillMode.Tangle, supports: SpellTangleSupports);

        // 纠缠模式：纠缠伤害加深进入额外乘区 ×1.5，普通模式不计入
        Assert.Equal(baseline.Dps!.TotalDps, normal.Dps!.TotalDps, 4);
        Assert.Equal("施法速度", tangle.Dps!.SpeedKind);
        Assert.Equal(1.5, tangle.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor
            / normalWithSupport.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 5);
        Assert.Equal(1.5, tangle.Dps.TotalDps / normalWithSupport.Dps!.TotalDps, 4);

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
        Skill hammer = Skill("Hammer_of_Ash");
        CalculatorComputationResult normal = Compute(BuildAffixList.Empty, hammer, spellMode: SpellSkillMode.Normal);
        CalculatorComputationResult burst = Compute(BuildAffixList.Empty, hammer, spellMode: SpellSkillMode.Burst);
        Assert.Equal(normal.Dps!.TotalDps, burst.Dps!.TotalDps, 6);
        Assert.Equal("攻击速度", burst.Dps.SpeedKind);
    }

    // ---- 法术技能模式门槛（2027-01-02 用户口径） ----
    [Fact]
    public void SpellModeRules_AllowedSpellModes_TangleNeedsSupportOrUltimateOne_BurstNeedsNonZeroCap()
    {
        Skill chromatic = Skill("Chromatic_Shot");
        Skill hammer = Skill("Hammer_of_Ash");

        // 非法术主动技能两项均不可选
        Assert.Equal((false, false), SkillModeRules.AllowedSpellModes(null, true, true, true, 3));
        Assert.Equal((false, false), SkillModeRules.AllowedSpellModes(hammer, true, true, true, 3));

        // 普通英雄：纠缠必须已装备「法术纠缠」辅助；迸发必须法术迸发层数上限不为 0
        Assert.Equal((false, false), SkillModeRules.AllowedSpellModes(chromatic, false, false, true, 0));
        Assert.Equal((true, false), SkillModeRules.AllowedSpellModes(chromatic, true, false, true, 0));
        Assert.Equal((false, true), SkillModeRules.AllowedSpellModes(chromatic, false, false, true, 2));
        Assert.Equal((true, true), SkillModeRules.AllowedSpellModes(chromatic, true, false, true, 2));

        // 最终之人：核心主动法术技能无需法术纠缠辅助即可纠缠；非核心技能被基础特性禁止纠缠化与迸发
        Assert.Equal((true, false), SkillModeRules.AllowedSpellModes(chromatic, false, true, true, 0));
        Assert.Equal((false, false), SkillModeRules.AllowedSpellModes(chromatic, false, true, false, 3));
        Assert.Equal((false, false), SkillModeRules.AllowedSpellModes(chromatic, true, true, false, 3));
    }

    [Fact]
    public void SpellMode_Tangle_RequiresSpellTangleSupportOrUltimateOne()
    {
        Skill chromatic = Skill("Chromatic_Shot");
        BuildAffixList deepen = ListOf("+(40-50)% 纠缠伤害加深");
        CalculatorComputationResult normal = Compute(deepen, chromatic);

        // 未装备「法术纠缠」辅助且英雄特性不是最终之人：「纠缠」模式回落为普通模式
        CalculatorComputationResult tangleWithoutSupport = Compute(deepen, chromatic, spellMode: SpellSkillMode.Tangle);
        Assert.Equal(normal.Dps!.TotalDps, tangleWithoutSupport.Dps!.TotalDps, 6);
        Assert.Equal("施法速度", tangleWithoutSupport.Dps.SpeedKind);
        Assert.DoesNotContain("纠缠模式", tangleWithoutSupport.Dps.FormulaHint ?? string.Empty, StringComparison.Ordinal);

        // 装备「法术纠缠」辅助后「纠缠」模式生效（与同样装备该辅助的普通模式相比：纠缠伤害加深 ×1.5）
        CalculatorComputationResult normalWithSupport = Compute(deepen, chromatic, spellMode: SpellSkillMode.Normal, supports: SpellTangleSupports);
        CalculatorComputationResult tangleWithSupport = Compute(deepen, chromatic, spellMode: SpellSkillMode.Tangle, supports: SpellTangleSupports);
        Assert.Equal(1.5, tangleWithSupport.Dps!.TotalDps / normalWithSupport.Dps!.TotalDps, 4);
        Assert.Contains("纠缠模式", tangleWithSupport.Dps.FormulaHint ?? string.Empty, StringComparison.Ordinal);
    }

    [Fact]
    public void SpellMode_Burst_RequiresNonZeroSpellBurstCapStacks()
    {
        Skill chromatic = Skill("Chromatic_Shot");
        BuildAffixList extraOnly = ListOf("法术迸发释放的技能额外 +(140-146)% 击中伤害");
        CalculatorComputationResult normal = Compute(extraOnly, chromatic);

        // 法术迸发层数上限为 0（仅迸发专有增伤词缀）：「迸发」模式回落为普通模式
        CalculatorComputationResult burstWithoutCap = Compute(extraOnly, chromatic, spellMode: SpellSkillMode.Burst);
        Assert.Equal(normal.Dps!.TotalDps, burstWithoutCap.Dps!.TotalDps, 6);
        Assert.Equal("施法速度", burstWithoutCap.Dps.SpeedKind);
        Assert.DoesNotContain("迸发模式", burstWithoutCap.Dps.FormulaHint ?? string.Empty, StringComparison.Ordinal);

        // 法术迸发层数上限不为 0（+1 层）：「迸发」模式生效，速度改用每秒迸发触发次数
        CalculatorComputationResult burstWithCap = Compute(ListOf("法术迸发上限 +1"), chromatic, spellMode: SpellSkillMode.Burst);
        Assert.Equal("迸发频率", burstWithCap.Dps!.SpeedKind);
        Assert.Equal(5, burstWithCap.Dps.Speed, 9);
    }
}
