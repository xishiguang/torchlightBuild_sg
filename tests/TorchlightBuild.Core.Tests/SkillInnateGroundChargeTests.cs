using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 技能自带词缀第四批（2027-01-01）：同名词缀共用实现——地面蓄能家族。
/// <list type="bullet">
///   <item>「每消耗 1 地面蓄能，该次技能额外 +N% 伤害」（9 个地面技能同名）→ 额外伤害乘区（每层 26%，满层常驻，每次释放 1 层）；</item>
///   <item>「每消耗 1 层地面蓄能，地面内的敌人额外 +N% 受到的该技能伤害」（侵蚀弹变体）→ 同上；</item>
///   <item>「每消耗 1 层地面蓄能，沼泽地面每次移动时的加成获得额外效果：额外 +N% 持续伤害（不对异常伤害生效）」（暗影之沼变体）→ 仅作用于技能自身持续池；</item>
///   <item>均按计算页「地面蓄能层数」行的**满层**层数折算（每层% × 层数，同源加算单一额外乘区）；</item>
///   <item>英雄特性「与深海共舞」基础特性 Lv.5 人造月亮：地面技能每消耗 1 地面蓄能提供的伤害加成提高至 32% → 覆盖每层数值；</item>
///   <item>「该技能的地面蓄能层数上限为 N」（11 个地面技能同名）→ 作为「地面蓄能层数」行的基础层数。</item>
/// </list>
/// </summary>
public sealed class SkillInnateGroundChargeTests
{
    private static Skill Active(string id) => SkillDatabase.Default.Find(id)!;

    private static AttackWeaponSnapshot Weapon()
        => new("测试武器", new[] { "100 - 100 物理伤害", "500 暴击值", "2 攻击速度" }, Array.Empty<WeaponAffixText>());

    private static BuildAffixList PlainList(params string[] texts)
    {
        var lines = texts.Select(t => new BuildAffixLine("效果 1", "Lv.20", "测试", t, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("装备", "测试", "测试", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> Stats(
        BuildAffixList list, Skill skill, int level, SkillInnateAffixResult? innate)
        => AffixStatCalculator.Calculate(list, 0, 0, 0, skill, level, null, Weapon(), skillInnate: innate);

    private static CalculatorComputationResult Compute(
        BuildAffixList list, Skill skill, DamageCalcMode mode = DamageCalcMode.Hit,
        HeroTraitSnapshot? heroTraits = null, int level = 21)
        => CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, skill.Id, 0, skill, level, Weapon(),
            CalcMode: mode, HeroTraits: heroTraits));

    // ==================== 1. 解析器：每消耗 1 地面蓄能 → 额外伤害 ====================

    [Theory]
    [InlineData("Flame_Jet")]
    [InlineData("Frost_Terra")] // 文本无「+」号：该次技能额外 26% 伤害
    [InlineData("Haunting_Abomination")]
    [InlineData("Thornfield")]
    [InlineData("Tidewell")]
    [InlineData("Fallen_Star")]
    [InlineData("Storm_Field")]
    [InlineData("Nether_Grasp")]
    [InlineData("Voltaic_Ripple")]
    public void Resolve_GroundChargeExtraDamage_ParsedForAllNineSkills(string id)
    {
        SkillInnateAffixResult r = SkillInnateAffixResolver.Resolve(Active(id), 21);
        SkillInnateEffectEntry entry = Assert.Single(r.Entries,
            e => e.Effect == SkillInnateEffect.ExtraDamage && e.Contribution.CustomLabel == "地面蓄能");
        Assert.Equal(26, entry.Contribution.TotalValue, 6);
        Assert.Equal(StatAffixContributionKind.Extra, entry.Contribution.Kind);
        Assert.Equal("地面蓄能", entry.Contribution.AffixName);
        Assert.Contains("每消耗 1 地面蓄能", entry.Contribution.Text);
    }

    [Fact]
    public void Resolve_GroundChargeTakenDamage_ParsedForCorrosiveShot()
    {
        SkillInnateAffixResult r = SkillInnateAffixResolver.Resolve(Active("Corrosive_Shot"), 21);
        SkillInnateEffectEntry entry = Assert.Single(r.Entries,
            e => e.Effect == SkillInnateEffect.ExtraDamage && e.Contribution.CustomLabel == "地面蓄能");
        Assert.Equal(26, entry.Contribution.TotalValue, 6);
        Assert.Contains("受到的该技能伤害", entry.Contribution.Text);
    }

    [Fact]
    public void Resolve_ShadowSwampDotVariant_ParsedAsDotExtraDamageOnly()
    {
        // 暗影之沼：「每消耗 1 层地面蓄能，沼泽地面每次移动时的加成获得额外效果：额外 +26% 持续伤害（不对异常伤害生效）」
        // → 单独解析为 DotExtraDamage（仅作用于技能自身元素持续池，不进入通用额外伤害乘区）。
        SkillInnateAffixResult r = SkillInnateAffixResolver.Resolve(Active("Shadow_Swamp"), 21);
        Assert.DoesNotContain(r.Entries, e => e.Contribution.CustomLabel == "地面蓄能"
            && e.Effect == SkillInnateEffect.ExtraDamage);
        SkillInnateEffectEntry entry = Assert.Single(r.Entries, e => e.Effect == SkillInnateEffect.DotExtraDamage);
        Assert.Equal(26, entry.Contribution.TotalValue, 6);
        Assert.Equal(StatAffixContributionKind.Extra, entry.Contribution.Kind);
        Assert.Equal("地面蓄能持续伤害", entry.Contribution.AffixName);
        Assert.Equal("地面蓄能·持续伤害", entry.Contribution.CustomLabel);
        Assert.Contains("不对异常伤害生效", entry.Contribution.Text);
    }

    [Fact]
    public void Resolve_TraitOverride_ReplacesPerStackValue()
    {
        SkillInnateAffixResult r = SkillInnateAffixResolver.Resolve(Active("Flame_Jet"), 21, 0, 32);
        SkillInnateEffectEntry entry = Assert.Single(r.Entries,
            e => e.Effect == SkillInnateEffect.ExtraDamage && e.Contribution.CustomLabel == "地面蓄能");
        Assert.Equal(32, entry.Contribution.TotalValue, 6);
        Assert.Equal("地面蓄能（特性提高）", entry.Contribution.AffixName);
        Assert.Contains("该次技能额外 +26% 伤害", entry.Contribution.Text);
    }

    // ==================== 2. 英雄特性：与深海共舞 · 人造月亮 → 32% ====================

    private static HeroTraitSnapshot DeepSeaHero(int baseRank)
    {
        Hero hero = HeroDatabase.Default.Find("Dance_of_the_Deep")!;
        HeroTrait baseTrait = hero.FindTrait("1710001")!;
        return new HeroTraitSnapshot("汐语 赛琳娜 · 与深海共舞",
            new[] { new ActiveHeroTrait(baseTrait, baseRank) }, 0, false, 0)
        {
            HeroId = hero.Id,
            BaseTraitRank = baseRank,
        };
    }

    [Fact]
    public void HeroTrait_DeepSeaRank5_OverridesGroundChargePerStackTo32()
    {
        HeroTraitEffects effects = HeroTraitEffectBuilder.Build(DeepSeaHero(5), BuildAffixList.Empty);
        Assert.Equal(32, effects.GroundChargePerStackPercent);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void HeroTrait_DeepSeaBelowRank5_DoesNotOverride(int rank)
    {
        HeroTraitEffects effects = HeroTraitEffectBuilder.Build(DeepSeaHero(rank), BuildAffixList.Empty);
        Assert.Null(effects.GroundChargePerStackPercent);
    }

    // ==================== 3. 属性行 / 计算入口 ====================

    [Fact]
    public void ExtraDamageBonusRow_IncludesGroundChargeMultiplier()
    {
        Skill skill = Active("Flame_Jet");
        SkillInnateAffixResult innate = SkillInnateAffixResolver.Resolve(skill, 21);
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats = Stats(BuildAffixList.Empty, skill, 21, innate);

        StatAffixResult extra = stats[CalcAffixStatRow.ExtraDamageBonus];
        Assert.Equal(1.26, extra.ExtraFactor, 6);
        Assert.Contains(extra.Contributions, c => c.CustomLabel == "地面蓄能" && Math.Abs(c.TotalValue - 26) < 1e-9);
    }

    [Fact]
    public void Computation_GroundChargeRow_ShowsPerStackValue_NotPlaceholder()
    {
        CalculatorComputationResult result = Compute(BuildAffixList.Empty, Active("Flame_Jet"));
        StatAffixResult row = result.StatResults[CalcAffixStatRow.GroundChargePerStackExtra];

        Assert.NotEqual("未实现", row.ValueText);
        Assert.Equal(26, row.ResultValue, 6);
        Assert.Equal("+26%", row.ValueText);
        Assert.Equal(1.26, row.ExtraFactor, 6);
        Assert.Single(row.Contributions, c => c.CustomLabel == "地面蓄能");
        StatAffixResult extra = result.StatResults[CalcAffixStatRow.ExtraDamageBonus];
        Assert.Equal(1.26, extra.ExtraFactor, 6);
    }

    [Fact]
    public void Computation_TraitDeepSeaRank5_ChangesGroundChargeRowTo32()
    {
        CalculatorComputationResult result = Compute(BuildAffixList.Empty, Active("Flame_Jet"), heroTraits: DeepSeaHero(5));
        StatAffixResult row = result.StatResults[CalcAffixStatRow.GroundChargePerStackExtra];

        Assert.Equal(32, row.ResultValue, 6);
        Assert.Equal("+32%", row.ValueText);
        Assert.Equal(1.32, row.ExtraFactor, 6);
    }

    [Fact]
    public void Computation_NonGroundSkill_RowShowsDash()
    {
        CalculatorComputationResult result = Compute(BuildAffixList.Empty, Active("Hammer_of_Ash"));
        StatAffixResult row = result.StatResults[CalcAffixStatRow.GroundChargePerStackExtra];

        Assert.Equal("--", row.ValueText);
        Assert.Empty(row.Contributions);
    }

    // ==================== 4. 地面蓄能层数上限（技能描述为基础层数） ====================

    [Fact]
    public void GroundChargeStackCapRow_UsesSkillStatementAsBase()
    {
        Skill skill = Active("Nether_Grasp");
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> rows =
            AdditionalStatCalculator.Calculate(BuildAffixList.Empty, selectedSkillText: skill.TextAt(21));
        StatAffixResult row = rows[CalcAffixStatRow.GroundChargeStackCap];

        Assert.Equal(1, row.ResultValue, 6);
        Assert.Equal("1", row.BaseValueText);
        Assert.Contains("技能描述", row.BaseFormulaText);
        Assert.Contains("地面蓄能层数上限", row.BaseFormulaText);
    }

    [Fact]
    public void GroundChargeStackCapRow_SumsAffixBonusOnTopOfSkillBase()
    {
        Skill skill = Active("Flame_Jet");
        BuildAffixList list = PlainList("+2 地面蓄能层数上限");
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> rows =
            AdditionalStatCalculator.Calculate(list, selectedSkillText: skill.TextAt(21));
        StatAffixResult row = rows[CalcAffixStatRow.GroundChargeStackCap];

        Assert.Equal(3, row.ResultValue, 6);
        Assert.Equal("3", row.ValueText);
        Assert.Equal("+2", row.FlatTotalText);
    }

    [Fact]
    public void GroundChargeStackCapRow_DefaultsToOneWithoutSkillStatement()
    {
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> rows =
            AdditionalStatCalculator.Calculate(BuildAffixList.Empty);
        StatAffixResult row = rows[CalcAffixStatRow.GroundChargeStackCap];

        Assert.Equal(1, row.ResultValue, 6);
        Assert.Equal("默认地面蓄能层数为 1 层", row.BaseFormulaText);
    }
    // ==================== 5. 满层地面蓄能折算（第四批补充） ====================

    [Fact]
    public void Resolve_GroundChargeExtraDamage_ScalesWithFullStacks()
    {
        Skill flames = Active("Flame_Jet");
        Assert.Equal(26, SkillInnateAffixResolver.Resolve(flames, 21).Sum(SkillInnateEffect.ExtraDamage), 6);
        Assert.Equal(52, SkillInnateAffixResolver.Resolve(flames, 21, groundChargeStacks: 2).Sum(SkillInnateEffect.ExtraDamage), 6);
        Assert.Equal(78, SkillInnateAffixResolver.Resolve(flames, 21, groundChargeStacks: 3).Sum(SkillInnateEffect.ExtraDamage), 6);

        // 特性覆盖每层 32% × 满层 2 层 = 64%（同源加算单一额外乘区 ×1.64）。
        SkillInnateAffixResult overridden = SkillInnateAffixResolver.Resolve(flames, 21, 0, 32, groundChargeStacks: 2);
        SkillInnateEffectEntry entry = Assert.Single(overridden.Entries, e => e.Effect == SkillInnateEffect.ExtraDamage);
        Assert.Equal(64, entry.Contribution.TotalValue, 6);
        Assert.Equal(1.64, overridden.Factor(SkillInnateEffect.ExtraDamage), 6);
        Assert.Equal("地面蓄能（特性提高）", entry.Contribution.AffixName);
    }

    [Fact]
    public void Resolve_ShadowSwampDotVariant_ScalesWithFullStacksAndOverride()
    {
        Skill swamp = Active("Shadow_Swamp");
        Assert.Equal(52, SkillInnateAffixResolver.Resolve(swamp, 21, groundChargeStacks: 2).Sum(SkillInnateEffect.DotExtraDamage), 6);

        SkillInnateAffixResult overridden = SkillInnateAffixResolver.Resolve(swamp, 21, 0, 32, groundChargeStacks: 2);
        SkillInnateEffectEntry entry = Assert.Single(overridden.Entries, e => e.Effect == SkillInnateEffect.DotExtraDamage);
        Assert.Equal(64, entry.Contribution.TotalValue, 6);
        Assert.Equal("地面蓄能持续伤害（特性提高）", entry.Contribution.AffixName);
    }

    [Fact]
    public void Computation_GroundChargeAffix_FullStacksScaleExtraDamageFactor()
    {
        // 烈焰释放：地面蓄能层数上限 1 + 词缀「+1 地面蓄能层数上限」= 满层 2 层 → 26% × 2 = +52%（×1.52）。
        Skill skill = Active("Flame_Jet");
        BuildAffixList list = PlainList("+1 地面蓄能层数上限");
        CalculatorComputationResult result = Compute(list, skill);

        StatAffixResult stacks = result.StatResults[CalcAffixStatRow.GroundChargeStackCap];
        Assert.Equal(2, stacks.ResultValue, 6);
        StatAffixResult extra = result.StatResults[CalcAffixStatRow.ExtraDamageBonus];
        Assert.Equal(1.52, extra.ExtraFactor, 6);
        Assert.Contains(extra.Contributions, c => c.CustomLabel == "地面蓄能" && Math.Abs(c.TotalValue - 52) < 1e-6);

        StatAffixResult row = result.StatResults[CalcAffixStatRow.GroundChargePerStackExtra];
        Assert.Equal(52, row.ResultValue, 6);
        Assert.Equal("+52%", row.ValueText);
        Assert.Equal(1.52, row.ExtraFactor, 6);
        Assert.Equal("满层地面蓄能层数", row.FlatLabel);
        Assert.Contains("2 层", row.FlatTotalText);
    }

    [Fact]
    public void Computation_ShadowSwampDotVariant_OnlyAffectsOwnContinuousPool()
    {
        // 暗影之沼：不进入通用额外伤害乘区；持续伤害按满层 ×1.26 / ×1.52 放大。
        Skill swamp = Active("Shadow_Swamp");
        BuildAffixList reap = PlainList("造成持续伤害时，收割 0.5 秒持续伤害");
        BuildAffixList reapWithStack = PlainList("造成持续伤害时，收割 0.5 秒持续伤害", "+1 地面蓄能层数上限");
        CalculatorComputationResult baseline = Compute(reap, swamp, DamageCalcMode.Dot);
        CalculatorComputationResult withStack = Compute(reapWithStack, swamp, DamageCalcMode.Dot);

        Assert.Equal(1.0, baseline.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);
        Assert.Equal(1.0, withStack.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);
        Assert.Equal(1, baseline.StatResults[CalcAffixStatRow.GroundChargeStackCap].ResultValue, 6);
        Assert.Equal(2, withStack.StatResults[CalcAffixStatRow.GroundChargeStackCap].ResultValue, 6);

        StatAffixResult row = baseline.StatResults[CalcAffixStatRow.GroundChargePerStackExtra];
        Assert.Equal(26, row.ResultValue, 6);
        Assert.Contains(row.Contributions, c => c.CustomLabel == "地面蓄能·持续伤害");
        Assert.Equal(52, withStack.StatResults[CalcAffixStatRow.GroundChargePerStackExtra].ResultValue, 6);

        double before = baseline.Dot!.ContinuousDps;
        double after = withStack.Dot!.ContinuousDps;
        Assert.True(before > 0);
        // 满层 1 层 ×1.26、2 层 ×1.52 → 比值 1.52 / 1.26。
        Assert.Equal(before * 1.52 / 1.26, after, 4);
    }
}
