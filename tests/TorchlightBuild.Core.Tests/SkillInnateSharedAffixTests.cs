using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 技能自带词缀第三批（2027-01-01）：主动技能描述里的同名词缀共用实现。
/// <list type="bullet">
///   <item>「该技能 +N 穿透次数」（6 个技能同名）→ 穿透次数行；</item>
///   <item>「该技能 +N 弹射次数」（3 个技能同名）→ 弹射次数行；</item>
///   <item>「该技能发射的投射物永久穿透」（7 个技能同名）→ 穿透次数行显示「永久穿透」；</item>
///   <item>「该技能引导时， -N% 移动速度」（3 个技能同名）→ 移动速度行普通百分比（负值）；</item>
///   <item>「每 +1 额外引导层数上限，该技能额外 N% 伤害」（4 个技能同名）→ 按计算页「引导层数上限」行的额外增量（词缀 + 英雄特性，不含技能基础层数）折算为一个额外伤害乘区（多层同源加算，不叠乘）。</item>
/// </list>
/// </summary>
public sealed class SkillInnateSharedAffixTests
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

    private static BuildAffixList Combine(params BuildAffixList[] lists)
        => new(
            lists.SelectMany(l => l.Groups).ToList(),
            Array.Empty<BuildAffixTab>(),
            lists.Sum(l => l.ItemCount),
            lists.Sum(l => l.AffixCount),
            0);

    private static IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> Stats(
        BuildAffixList list, Skill skill, int level, SkillInnateAffixResult? innate)
        => AffixStatCalculator.Calculate(list, 0, 0, 0, skill, level, null, Weapon(), skillInnate: innate);

    private static CalculatorComputationResult Compute(
        BuildAffixList list, Skill skill, DamageCalcMode mode = DamageCalcMode.Hit, int level = 21,
        HeroTraitSnapshot? heroTraits = null, BlessingSnapshot? blessings = null)
        => CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, skill.Id, 0, skill, level, Weapon(),
            CalcMode: mode, HeroTraits: heroTraits, Blessings: blessings));

    // ==================== 1. 解析器：同名词缀整行匹配 ====================

    [Theory]
    [InlineData("Blazing_Bullet", 2)]
    [InlineData("Frost_Core", 2)]
    [InlineData("Aimed_Shot", 2)]
    [InlineData("Aember_Rain", 2)]
    [InlineData("Undercurrent", 2)]
    [InlineData("Forking_Thunder", 4)]
    public void Resolve_PenetrationCount_ParsedForAllSixSkills(string id, double expected)
    {
        SkillInnateAffixResult r = SkillInnateAffixResolver.Resolve(Active(id), 21);
        SkillInnateEffectEntry entry = Assert.Single(r.Entries, e => e.Effect == SkillInnateEffect.ProjectilePenetration);
        Assert.Equal(expected, entry.Contribution.TotalValue, 6);
        Assert.Equal(StatAffixContributionKind.Flat, entry.Contribution.Kind);
        Assert.Equal("技能自带", entry.Contribution.CustomLabel);
        Assert.Equal("穿透次数", entry.Contribution.AffixName);
        Assert.Empty(r.ContributionsOf(SkillInnateEffect.ProjectileBounce));
    }

    [Theory]
    [InlineData("Thundercloud", 1)]
    [InlineData("Chain_Lightning", 2)]
    [InlineData("Ice_Lances", 1)]
    public void Resolve_BounceCount_ParsedForAllThreeSkills(string id, double expected)
    {
        SkillInnateAffixResult r = SkillInnateAffixResolver.Resolve(Active(id), 21);
        SkillInnateEffectEntry entry = Assert.Single(r.Entries, e => e.Effect == SkillInnateEffect.ProjectileBounce);
        Assert.Equal(expected, entry.Contribution.TotalValue, 6);
        Assert.Equal(StatAffixContributionKind.Flat, entry.Contribution.Kind);
        Assert.Equal("弹射次数", entry.Contribution.AffixName);
        Assert.Empty(r.ContributionsOf(SkillInnateEffect.ProjectilePenetration));
    }

    [Theory]
    [InlineData("Electrifying_Shot")]
    [InlineData("Blink_Arrow")]
    [InlineData("Thunderlight_Arrow")]
    [InlineData("Lightning_Surge")]
    [InlineData("Whirlwind_Blade")]
    [InlineData("Spikeburst")]
    [InlineData("Moons_Dawn")]
    public void Resolve_PermanentPenetration_ParsedForAllSevenSkills(string id)
    {
        SkillInnateAffixResult r = SkillInnateAffixResolver.Resolve(Active(id), 21);
        SkillInnateEffectEntry entry = Assert.Single(r.Entries, e => e.Effect == SkillInnateEffect.PermanentPenetration);
        Assert.Equal(0, entry.Contribution.TotalValue, 6);
        Assert.Equal("永久穿透", entry.Contribution.AffixName);
        Assert.Equal("永久穿透", entry.Contribution.CustomLabel);
    }

    [Theory]
    [InlineData("Whirlwind")]
    [InlineData("Mind_Control")]
    [InlineData("Ring_of_Blades")]
    public void Resolve_ChannelMoveSpeed_ParsedForAllThreeSkills(string id)
    {
        SkillInnateAffixResult r = SkillInnateAffixResolver.Resolve(Active(id), 21);
        SkillInnateEffectEntry entry = Assert.Single(r.Entries, e => e.Effect == SkillInnateEffect.ChannelMoveSpeed);
        Assert.Equal(-30, entry.Contribution.TotalValue, 6);
        Assert.Equal(StatAffixContributionKind.Percent, entry.Contribution.Kind);
        Assert.Equal("引导时移动速度", entry.Contribution.AffixName);
    }

    [Fact]
    public void Resolve_ChannelMoveSpeed_NotParsedForNonChannelLine()
    {
        // 没有「该技能引导时， -N% 移动速度」的技能不会产生该条目。
        SkillInnateAffixResult r = SkillInnateAffixResolver.Resolve(Active("Chromatic_Shot"), 21);
        Assert.Empty(r.ContributionsOf(SkillInnateEffect.ChannelMoveSpeed));
    }

    // ==================== 2. 「每 +1 额外引导层数上限，该技能额外 N% 伤害」 ====================

    [Fact]
    public void Resolve_ExtraGuideStackDamage_ScalesWithExtraStacks()
    {
        Skill flames = Active("Path_of_Flames"); // 每 +1 额外引导层数上限，该技能额外 21.5% 伤害

        // 无额外引导层数上限：不产生额外伤害条目。
        SkillInnateAffixResult zero = SkillInnateAffixResolver.Resolve(flames, 21);
        Assert.Empty(zero.ContributionsOf(SkillInnateEffect.ExtraDamage));

        // +1 层 → +21.5% 额外伤害（单一额外乘区 ×1.215）。
        SkillInnateAffixResult one = SkillInnateAffixResolver.Resolve(flames, 21, extraGuideStacks: 1);
        SkillInnateEffectEntry e1 = Assert.Single(one.Entries, e => e.Effect == SkillInnateEffect.ExtraDamage);
        Assert.Equal(21.5, e1.Contribution.TotalValue, 6);
        Assert.Equal(StatAffixContributionKind.Extra, e1.Contribution.Kind);
        Assert.Equal("额外引导层数上限", e1.Contribution.CustomLabel);
        Assert.Equal(1.215, one.Factor(SkillInnateEffect.ExtraDamage), 6);

        // +2 层 → 同源加算：+43% → ×1.43（不是 1.215²）。
        SkillInnateAffixResult two = SkillInnateAffixResolver.Resolve(flames, 21, extraGuideStacks: 2);
        Assert.Equal(43, two.Sum(SkillInnateEffect.ExtraDamage), 6);
        Assert.Equal(1.43, two.Factor(SkillInnateEffect.ExtraDamage), 6);

        // 4 个同名技能均可解析该行。
        foreach (string id in new[] { "Path_of_Flames", "Mind_Control", "Ring_of_Blades", "Howling_Gale" })
        {
            SkillInnateAffixResult r = SkillInnateAffixResolver.Resolve(Active(id), 21, extraGuideStacks: 3);
            Assert.Equal(64.5, r.Sum(SkillInnateEffect.ExtraDamage), 6);
            Assert.Equal(1.645, r.Factor(SkillInnateEffect.ExtraDamage), 6);
        }
    }

    [Fact]
    public void Computation_ExtraGuideStackAffix_ConvertsToExtraDamageFactor()
    {
        Skill flames = Active("Path_of_Flames");
        BuildAffixList baseList = PlainList("造成持续伤害时，收割 0.5 秒持续伤害");
        BuildAffixList withGuide = Combine(baseList, PlainList("+1 引导层数上限"));

        CalculatorComputationResult without = Compute(baseList, flames, DamageCalcMode.Dot);
        CalculatorComputationResult with = Compute(withGuide, flames, DamageCalcMode.Dot);

        // 引导层数上限行：技能基础 5 层 + 词缀 +1 = 6 层（额外层数 1）。
        Assert.Equal(6, with.StatResults[CalcAffixStatRow.GuideLayerUpper].ResultValue, 6);
        // 额外伤害加成行：+21.5% 单一额外乘区。
        StatAffixResult extra = with.StatResults[CalcAffixStatRow.ExtraDamageBonus];
        Assert.Equal(1.215, extra.ExtraFactor, 6);
        Assert.Contains(extra.Contributions, c => c.CustomLabel == "额外引导层数上限" && Math.Abs(c.TotalValue - 21.5) < 1e-6);
        Assert.Equal(1.0, without.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);

        // 持续秒伤按 ×1.215 放大。
        double before = without.Dot!.ContinuousDps;
        double after = with.Dot!.ContinuousDps;
        Assert.True(before > 0);
        Assert.Equal(before * 1.215, after, 4);
    }

    [Fact]
    public void Computation_ExtraGuideStack_IgnoresSkillBaseLayers()
    {
        // 未选带额外引导层数上限词缀 / 特性时：行基础 5 层，但技能自带「每 +1 额外引导层数上限」按额外增量计，不生效。
        Skill flames = Active("Path_of_Flames");
        CalculatorComputationResult result = Compute(BuildAffixList.Empty, flames, DamageCalcMode.Dot);
        Assert.Equal(5, result.StatResults[CalcAffixStatRow.GuideLayerUpper].ResultValue, 6);
        Assert.Equal(0, result.StatResults[CalcAffixStatRow.GuideLayerUpper].FlatTotal, 6);
        Assert.Equal(1.0, result.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);
    }

    [Fact]
    public void Computation_HeroTraitGuideLayerUpper_CountsInRowAndInnateDamage()
    {
        // 英雄特性提供「+1 引导层数上限」：计入「引导层数上限」行的额外增量（基础 5 + 特性 1 = 6 层），
        // 同时参与技能自带「每 +1 额外引导层数上限，该技能额外 21.5% 伤害」折算（按增量 1 层 → ×1.215）。
        HeroTrait trait = new("test_guide_upper", "测试引导特性", 1, null, null, null, null,
            new[] { new HeroTraitTier(1, new[] { "+1 引导层数上限" }) });
        var snapshot = new HeroTraitSnapshot("测试英雄", new[] { new ActiveHeroTrait(trait, 1) }, 0, false, 0);
        Skill flames = Active("Path_of_Flames");

        HeroTraitEffects effects = HeroTraitEffectBuilder.Build(snapshot, BuildAffixList.Empty);
        StatAffixContribution traitContribution = Assert.Single(effects.GuideLayerUpperExtra);
        Assert.Equal(1, traitContribution.TotalValue, 6);
        Assert.Equal("引导层数上限", traitContribution.CustomLabel);

        CalculatorComputationResult result = Compute(BuildAffixList.Empty, flames, DamageCalcMode.Dot, heroTraits: snapshot);
        StatAffixResult guideRow = result.StatResults[CalcAffixStatRow.GuideLayerUpper];
        Assert.Equal(6, guideRow.ResultValue, 6);
        Assert.Equal("6", guideRow.ValueText);
        Assert.Equal(1, guideRow.FlatTotal, 6);
        Assert.Contains(guideRow.Contributions, c => c.CustomLabel == "引导层数上限" && Math.Abs(c.TotalValue - 1) < 1e-6);

        StatAffixResult extra = result.StatResults[CalcAffixStatRow.ExtraDamageBonus];
        Assert.Equal(1.215, extra.ExtraFactor, 6);
        Assert.Contains(extra.Contributions, c => c.CustomLabel == "额外引导层数上限" && Math.Abs(c.TotalValue - 21.5) < 1e-6);
    }

    [Fact]
    public void AdditionalStatCalculator_GuideLayerBonus_AddsAffixAndTraitAndExcludesBase()
    {
        HeroTrait trait = new("test_guide_upper", "测试引导特性", 1, null, null, null, null,
            new[] { new HeroTraitTier(1, new[] { "引导层数上限 +2" }) });
        var snapshot = new HeroTraitSnapshot("测试英雄", new[] { new ActiveHeroTrait(trait, 1) }, 0, false, 0);
        HeroTraitEffects effects = HeroTraitEffectBuilder.Build(snapshot, BuildAffixList.Empty);
        BuildAffixList list = PlainList("+1 引导层数上限");

        Assert.Equal(3, AdditionalStatCalculator.CalculateGuideLayerUpperBonus(list, null, effects), 6);
        Assert.Equal(1, AdditionalStatCalculator.CalculateGuideLayerUpperBonus(list), 6);
        Assert.Equal(0, AdditionalStatCalculator.CalculateGuideLayerUpperBonus(BuildAffixList.Empty, null, effects) - 2, 6);
    }

    [Fact]
    public void HeroTrait_GuideLayerUpper_ConditionalPerLayerTextNotCounted()
    {
        // 汐语 赛琳娜 · 海沫的夜曲「每有 +1 引导层数上限或下限，+12% 泡沫飞行速度…」是每层条件加成，不提供引导层数上限 +N。
        Hero hero = HeroDatabase.Default.Find("Sing_with_the_Tide")!;
        HeroTrait trait = hero.FindTrait("1700021")!;
        var snapshot = new HeroTraitSnapshot("汐语 赛琳娜 · 海沫的夜曲",
            new[] { new ActiveHeroTrait(trait, 5) }, 0, false, 0)
        {
            HeroId = hero.Id,
            BaseTraitRank = 1,
        };

        HeroTraitEffects effects = HeroTraitEffectBuilder.Build(snapshot, BuildAffixList.Empty);
        Assert.Empty(effects.GuideLayerUpperExtra);
    }

    // ==================== 3. 穿透 / 弹射 / 永久穿透 属性行 ====================

    [Fact]
    public void ProjectilePenetrationRow_AddsInnateAndAffixCounts()
    {
        Skill blazing = Active("Blazing_Bullet"); // 该技能 +2 穿透次数
        SkillInnateAffixResult innate = SkillInnateAffixResolver.Resolve(blazing, 21);

        StatAffixResult row = Stats(PlainList("+2 穿透次数"), blazing, 21, innate)[CalcAffixStatRow.ProjectilePenetration];
        // 词缀列表 +2 + 技能自带 +2 = 4；技能自带「该技能 +N 穿透次数」不再被「该技能」排除规则丢弃。
        Assert.Equal(4, row.ResultValue, 6);
        Assert.Equal("4", row.ValueText);
        StatAffixContribution innateContrib = Assert.Single(row.Contributions, c => c.Text == "该技能 +2 穿透次数");
        Assert.Equal(2, innateContrib.TotalValue, 6);
        Assert.Equal(StatAffixContributionKind.Flat, innateContrib.Kind);

        // 仅技能自带（无词缀）：+2。
        StatAffixResult onlyInnate = Stats(BuildAffixList.Empty, blazing, 21, innate)[CalcAffixStatRow.ProjectilePenetration];
        Assert.Equal(2, onlyInnate.ResultValue, 6);

        // 未代入技能自带词缀：仅词缀 +2。
        StatAffixResult noInnate = Stats(PlainList("+2 穿透次数"), blazing, 21, null)[CalcAffixStatRow.ProjectilePenetration];
        Assert.Equal(2, noInnate.ResultValue, 6);
    }

    [Fact]
    public void ProjectileBounceRow_UsesInnateBounceCount()
    {
        Skill chain = Active("Chain_Lightning"); // 该技能 +2 弹射次数
        SkillInnateAffixResult innate = SkillInnateAffixResolver.Resolve(chain, 21);
        StatAffixResult row = Stats(BuildAffixList.Empty, chain, 21, innate)[CalcAffixStatRow.ProjectileBounce];
        Assert.Equal(2, row.ResultValue, 6);
        Assert.Equal("2", row.ValueText);
        Assert.Equal(0, Stats(BuildAffixList.Empty, chain, 21, null)[CalcAffixStatRow.ProjectileBounce].ResultValue, 6);
    }

    [Theory]
    [InlineData("Electrifying_Shot")]
    [InlineData("Spikeburst")]
    [InlineData("Whirlwind_Blade")]
    public void ProjectilePenetrationRow_PermanentPenetration_ShowsPermanentText(string id)
    {
        Skill skill = Active(id);
        SkillInnateAffixResult innate = SkillInnateAffixResolver.Resolve(skill, 21);
        StatAffixResult row = Stats(BuildAffixList.Empty, skill, 21, innate)[CalcAffixStatRow.ProjectilePenetration];
        Assert.Equal("永久穿透", row.ValueText);
        Assert.Contains(row.Contributions, c => c.CustomLabel == "永久穿透" && c.Text == "该技能发射的投射物永久穿透");
        Assert.Contains("永久穿透", row.FormulaHint);
        // 弹射次数不受影响。
        Assert.Equal(0, Stats(BuildAffixList.Empty, skill, 21, innate)[CalcAffixStatRow.ProjectileBounce].ResultValue, 6);
    }

    // ==================== 4. 引导时移动速度 ====================

    [Fact]
    public void MoveSpeedRow_ChannelPenalty_FromInnate()
    {
        Skill whirlwind = Active("Whirlwind"); // 该技能引导时， -30% 移动速度
        SkillInnateAffixResult innate = SkillInnateAffixResolver.Resolve(whirlwind, 21);

        StatAffixResult without = Stats(BuildAffixList.Empty, whirlwind, 21, null)[CalcAffixStatRow.MoveSpeed];
        StatAffixResult with = Stats(BuildAffixList.Empty, whirlwind, 21, innate)[CalcAffixStatRow.MoveSpeed];
        Assert.Equal(GameConstants.BaseMovementSpeed, without.ResultValue, 6);
        Assert.Equal(GameConstants.BaseMovementSpeed * 0.7, with.ResultValue, 6);
        Assert.Equal(-30, with.PercentTotal, 6);
        StatAffixContribution contrib = Assert.Single(with.Contributions, c => c.CustomLabel == "技能自带" && c.AffixName == "引导时移动速度");
        Assert.Equal(-30, contrib.TotalValue, 6);
        Assert.Equal(StatAffixContributionKind.Percent, contrib.Kind);
    }

    [Theory]
    [InlineData("Whirlwind")]
    [InlineData("Mind_Control")]
    [InlineData("Ring_of_Blades")]
    public void MoveSpeedRow_ChannelPenalty_AppliesToAllThreeChannelSkills(string id)
    {
        Skill skill = Active(id);
        CalculatorComputationResult result = Compute(BuildAffixList.Empty, skill, DamageCalcMode.Hit, 21);
        Assert.Equal(GameConstants.BaseMovementSpeed * 0.7, result.StatResults[CalcAffixStatRow.MoveSpeed].ResultValue, 6);
    }

    [Fact]
    public void MoveSpeedRow_ChannelPenalty_StacksWithAffixMoveSpeed()
    {
        Skill whirlwind = Active("Whirlwind");
        SkillInnateAffixResult innate = SkillInnateAffixResolver.Resolve(whirlwind, 21);
        // +40% 移动速度词缀 − 引导时 -30% = 普通百分比 +10% → 6.5 × 1.10。
        StatAffixResult row = Stats(PlainList("+40% 移动速度"), whirlwind, 21, innate)[CalcAffixStatRow.MoveSpeed];
        Assert.Equal(10, row.PercentTotal, 6);
        Assert.Equal(GameConstants.BaseMovementSpeed * 1.10, row.ResultValue, 6);
    }
}
