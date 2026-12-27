using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using Xunit;

namespace TorchlightBuild.Core.Tests;

public class HeroTraitEffectsTests
{
    private static Hero Thea => HeroDatabase.Default.Find(HeroTraitEffectBuilder.WisdomOfTheGodsHeroId)!;

    private static HeroTraitSnapshot Snap((string Id, int Rank)[] traits, bool divine = true, int consumed = 4, int legendary = 0)
    {
        var active = traits
            .Select(t => new ActiveHeroTrait(Thea.FindTrait(t.Id) ?? throw new ArgumentException($"未知特性 {t.Id}"), t.Rank))
            .ToList();
        return new HeroTraitSnapshot("英雄特性 · 神谕者 希雅 · 众神之伟智", active, legendary, divine, consumed);
    }

    private static HeroTraitEffects Effects(HeroTraitSnapshot snapshot, BlessingSnapshot? blessings = null, BlessingCaps? caps = null)
        => HeroTraitEffectBuilder.Build(snapshot, caps ?? new BlessingCaps(4, 4, 4), blessings);

    private static IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> Calc(
        HeroTraitSnapshot snapshot,
        BlessingSnapshot? blessings = null,
        BlessingCaps? caps = null,
        BuildAffixList? list = null)
    {
        HeroTraitEffects effects = Effects(snapshot, blessings, caps);
        return AffixStatCalculator.Calculate(
            list ?? BuildAffixList.Empty, 0, 0, 0, blessings: blessings, traitEffects: effects);
    }

    private static BuildAffixList ListOf(params string[] texts)
    {
        var group = new BuildAffixGroup(
            "装备", "测试", "测试装备", "", "#FFFFFF",
            texts.Select(t => new BuildAffixLine("测试", "T1", "测试词缀", t, false)).ToList());
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, group.AffixCount, 0);
    }

    private static BlessingSnapshot AllBlessings(int focus, int tenacity, int agility)
        => new(true, focus, true, tenacity, true, agility);

    /// <summary>配置项祝福的基础额外伤害乘区：聚能每层 +5%、灵动每层 +2%（叠乘）。</summary>
    private static double BlessingExtraFactor(int focusStacks, int agilityStacks)
        => (1 + GameConstants.FocusBlessingExtraDamagePerStackPercent * focusStacks / 100.0)
           * (1 + GameConstants.AgilityBlessingExtraDamagePerStackPercent * agilityStacks / 100.0);

    [Fact]
    public void BuildState_DivineGift_DefaultsEnabled_AndNotifiesConfiguration()
    {
        var state = new BuildState();
        Assert.True(state.IsDivineGiftEnabled);
        Assert.Equal(0, state.DivineGiftConsumedFocusStacks);

        var changed = new List<string>();
        state.PropertyChanged += (_, e) => changed.Add(e.PropertyName ?? "");
        state.DivineGiftConsumedFocusStacks = 5;
        Assert.Equal(5, state.DivineGiftConsumedFocusStacks);
        state.DivineGiftConsumedFocusStacks = -2;
        Assert.Equal(0, state.DivineGiftConsumedFocusStacks);
        state.IsDivineGiftEnabled = false;
        Assert.Contains(BuildState.ConfigurationPropertyName, changed);
    }

    [Fact]
    public void DefaultWisdomTraits_DoNotLeakIntoGenericAffixCalculation()
    {
        // 默认选择（众神之伟智 / 真知预言 / 启示预言 / 公正预言），关闭神赐且不勾选祝福：
        // 特性文本不得再被通用正则算成常驻额外伤害（旧口径会误算 +20% / +3% / +6%）
        var state = new BuildState();
        var selection = new HeroTraitSelection(Thea, 90, state.IsMemoryCarried);
        selection.SelectDefaults();
        state.HeroTraits = selection;
        state.IsDivineGiftEnabled = false;

        BuildAffixList list = BuildAffixListBuilder.Build(state);
        Assert.Contains(list.Groups, BuildAffixListBuilder.IsHeroTraitGroup);

        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats = AffixStatCalculator.Calculate(state, list);
        Assert.Equal(0, stats[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 6);
        Assert.Equal(1.0, stats[CalcAffixStatRow.CoreOutput].ResultValue, 6);
        Assert.DoesNotContain(stats[CalcAffixStatRow.ExtraDamageBonus].Contributions, c => c.SourceBadge == "特性");
        // 公正预言的「额外 -N% 神赐冷却回复速度」由专属解析进入新行
        Assert.Contains(stats[CalcAffixStatRow.DivineGiftCooldownRecoverySpeed].Contributions, c => c.SourceBadge == "特性");
        Assert.True(stats[CalcAffixStatRow.DivineGiftCooldownRecoverySpeed].ResultValue < 0);
    }

    [Fact]
    public void Root_FullStackDivineGift_GrantsExtraDamage_OnlyWhenEnabledAndConsumedAtCap()
    {
        var root = Snap(new[] { ("1100001", 1) }, divine: false, consumed: 4);
        Assert.Equal(0, Calc(root)[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 6);

        var notFull = Snap(new[] { ("1100001", 1) }, divine: true, consumed: 3);
        Assert.Equal(0, Calc(notFull)[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 6);

        var full = Snap(new[] { ("1100001", 1) }, divine: true, consumed: 4);
        var stats = Calc(full);
        Assert.Equal(20.0, stats[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 6);
        Assert.Equal(1.2, stats[CalcAffixStatRow.CoreOutput].ResultValue, 6);
        StatAffixContribution contrib = Assert.Single(stats[CalcAffixStatRow.ExtraDamageBonus].Contributions);
        Assert.Equal(StatAffixContributionKind.Extra, contrib.Kind);
        Assert.Equal("神赐", contrib.CustomLabel);
        Assert.Equal("众神之伟智", contrib.AffixName);
    }

    [Fact]
    public void Truth_CountsLegendaryTalents_WithTierCap()
    {
        // Lv.1：每个传奇中型天赋额外 +3% 伤害，上限 8 个
        var five = Snap(new[] { ("1100011", 1) }, legendary: 5);
        Assert.Equal(15.0, Calc(five)[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 6);

        var twelve = Snap(new[] { ("1100011", 1) }, legendary: 12);
        Assert.Equal(24.0, Calc(twelve)[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 6);

        var none = Snap(new[] { ("1100011", 1) }, legendary: 0);
        Assert.Equal(0, Calc(none)[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 6);

        // Lv.5：上限 20 个 → 25 个按 20 封顶 = 60%
        var capped = Snap(new[] { ("1100011", 5) }, legendary: 25);
        Assert.Equal(60.0, Calc(capped)[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 6);
    }

    [Fact]
    public void Revelation_RequiresAllThreeBlessings_AndIgnoresServerOnlyLine()
    {
        var lv2 = Snap(new[] { ("1100012", 2) });
        var all = AllBlessings(4, 4, 4);
        double blessingFactor = BlessingExtraFactor(4, 4); // 1.2 × 1.08 = 1.296
        var allStats = Calc(lv2, all);
        Assert.Contains(allStats[CalcAffixStatRow.ExtraDamageBonus].Contributions,
            c => c.AffixName == "启示预言" && c.Kind == StatAffixContributionKind.Extra && Math.Abs(c.Value - 6) < 1e-9);
        Assert.Equal(1.06 * blessingFactor, allStats[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);

        // 任一祝福未勾选或 0 层：不生效（仅剩基础祝福贡献）
        var noAgility = Calc(lv2, new BlessingSnapshot(true, 4, true, 4, false, 4));
        Assert.DoesNotContain(noAgility[CalcAffixStatRow.ExtraDamageBonus].Contributions, c => c.AffixName == "启示预言");
        Assert.Equal(BlessingExtraFactor(4, 0), noAgility[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);

        var noAgilityStacks = Calc(lv2, new BlessingSnapshot(true, 4, true, 4, true, 0));
        Assert.DoesNotContain(noAgilityStacks[CalcAffixStatRow.ExtraDamageBonus].Contributions, c => c.AffixName == "启示预言");
        Assert.Equal(BlessingExtraFactor(4, 0), noAgilityStacks[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);

        // Lv.1 仅有〔仅服务端〕行：即使三祝福齐全也不产生伤害
        var lv1 = Snap(new[] { ("1100012", 1) });
        var lv1Stats = Calc(lv1, all);
        Assert.DoesNotContain(lv1Stats[CalcAffixStatRow.ExtraDamageBonus].Contributions, c => c.AffixName == "启示预言");
        Assert.Equal(blessingFactor, lv1Stats[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);
    }

    [Fact]
    public void Justice_TransfersMaxBlessingCapBonus_ToFocusCap_AndAddsCooldownPenalty()
    {
        // 聚能 4 / 坚韧 7（+3）/ 灵动 6（+2）→ 聚能上限取最大加成 +3 → 7
        var caps = new BlessingCaps(4, 7, 6);
        HeroTraitSnapshot justice = Snap(new[] { ("1100021", 1) }, divine: true, consumed: 7);
        Assert.Equal(7, HeroTraitEffectBuilder.AdjustBlessingCaps(caps, justice).Focus);

        // 已经是最大加成时不改变
        Assert.Equal(8, HeroTraitEffectBuilder.AdjustBlessingCaps(new BlessingCaps(8, 7, 6), justice).Focus);
        // 未持有公正预言时不改变
        Assert.Equal(4, HeroTraitEffectBuilder.AdjustBlessingCaps(caps, Snap(new[] { ("1100001", 1) })).Focus);

        // 满层判定使用修正后的聚能上限 7：消耗 7 层触发根节点满层额外伤害
        var withRoot = Snap(new[] { ("1100001", 1), ("1100021", 1) }, divine: true, consumed: 7);
        HeroTraitEffects effects = Effects(withRoot, blessings: null, caps: caps);
        Assert.Equal(7, effects.EffectiveCaps.Focus);
        var stats = AffixStatCalculator.Calculate(BuildAffixList.Empty, 0, 0, 0, traitEffects: effects);
        Assert.Equal(20.0, stats[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 6);

        // 公正预言本身：额外 -25% 神赐冷却回复速度（Lv.1）
        var cd = Calc(Snap(new[] { ("1100021", 1) }));
        Assert.Equal(-25.0, cd[CalcAffixStatRow.DivineGiftCooldownRecoverySpeed].ResultValue, 6);
        StatAffixContribution cdContrib = Assert.Single(cd[CalcAffixStatRow.DivineGiftCooldownRecoverySpeed].Contributions);
        Assert.Equal(StatAffixContributionKind.Extra, cdContrib.Kind);
        Assert.Equal(-25, cdContrib.Value, 6);
    }

    [Fact]
    public void Shelter_EqualityCondition_SplitsExtraDefenseIntoArmorEvasionShield()
    {
        var shelter = Snap(new[] { ("1100022", 2) }); // Lv.2：每层额外 +2.6% 防御值

        // 坚韧 4 = 聚能 4 → 2.6 × 4 = 10.4% 额外防御值
        var equal = AllBlessings(4, 4, 4);
        HeroTraitEffects effects = Effects(shelter, equal);
        Assert.Single(effects.DefenseValueExtra);
        Assert.Equal(10.4, effects.DefenseValueExtra[0].Value, 6);
        Assert.Equal(StatAffixContributionKind.Extra, effects.DefenseValueExtra[0].Kind);

        var stats = AffixStatCalculator.Calculate(BuildAffixList.Empty, 0, 0, 0, blessings: equal, traitEffects: effects);
        Assert.Equal(1.104, stats[CalcAffixStatRow.Armor].ExtraFactor, 6);
        Assert.Equal(1.104, stats[CalcAffixStatRow.Evasion].ExtraFactor, 6);
        Assert.Contains(stats[CalcAffixStatRow.Armor].Contributions, c => c.CustomLabel == "防御值" && c.Kind == StatAffixContributionKind.Extra);
        Assert.Contains(stats[CalcAffixStatRow.Evasion].Contributions, c => c.CustomLabel == "防御值" && c.Kind == StatAffixContributionKind.Extra);

        ShieldCalculationResult shield = ShieldCalculator.Calculate(90, BuildAffixList.Empty, effects);
        Assert.Equal(1.104, shield.ExtraFactor, 6);
        Assert.Contains(shield.Contributions, c => c.Kind == ShieldAffixKind.Extra && c.CustomLabel == "防御值");

        // 层数不相等 → 不生效
        var unequal = AllBlessings(4, 3, 4);
        HeroTraitEffects noEffect = Effects(shelter, unequal);
        Assert.Empty(noEffect.DefenseValueExtra);
        var noStats = AffixStatCalculator.Calculate(BuildAffixList.Empty, 0, 0, 0, blessings: unequal, traitEffects: noEffect);
        Assert.Equal(1.0, noStats[CalcAffixStatRow.Armor].ExtraFactor, 6);
        Assert.Equal(1.0, ShieldCalculator.Calculate(90, BuildAffixList.Empty, noEffect).ExtraFactor, 6);
    }

    [Fact]
    public void Punishment_EqualityCondition_GrantsDamageLuckyAndAddsMaxDamageExtra()
    {
        var punishment = Snap(new[] { ("1100023", 1) }); // Lv.1：伤害幸运 + 每层额外 +1% 最大伤害（最多 5 层）
        var equal = AllBlessings(4, 4, 4);
        HeroTraitEffects effects = Effects(punishment, equal);

        // 伤害幸运不再直接折算额外伤害乘区，而是授予幸运状态（基础点伤按 roll 2 次取高期望，由 DamageLuckResolver 统一处理）
        Assert.True(effects.GrantsDamageLucky);
        Assert.False(effects.GrantsDamageSuperLucky);
        Assert.False(string.IsNullOrWhiteSpace(effects.DamageLuckySource));
        DamageLuckState luck = DamageLuckResolver.Resolve(BuildAffixList.Empty, effects, configLucky: false, configSuperLucky: false);
        Assert.True(luck.IsLuckyLocked);
        Assert.True(luck.HasAnyLucky);
        Assert.Equal(2, luck.RollsFor(BasicFlatElements.Physical));
        Assert.Equal(2, luck.RollsFor(BasicFlatElements.Erosion));

        // 额外乘区只剩「最大伤害 1% × 4 层 = 4%」，叠乘在基础祝福额外伤害（1.2 × 1.08）之上
        double blessingFactor = BlessingExtraFactor(4, 4);
        double expectedExtra = blessingFactor * 1.04;
        double expectedValue = (expectedExtra - 1) * 100;

        var stats = AffixStatCalculator.Calculate(BuildAffixList.Empty, 0, 0, 0, blessings: equal, traitEffects: effects);
        Assert.Equal(expectedValue, stats[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 6);
        Assert.DoesNotContain(stats[CalcAffixStatRow.CoreOutput].Contributions, c => c.SourceBadge == "特性"); // 不进通用伤害行
        Assert.DoesNotContain(stats[CalcAffixStatRow.ExtraDamageBonus].Contributions, c => c.CustomLabel == "伤害幸运");
        Assert.Contains(stats[CalcAffixStatRow.ExtraDamageBonus].Contributions, c => c.CustomLabel == "最大伤害" && c.Kind == StatAffixContributionKind.Extra);

        // 秒伤全元素额外乘区同样不再包含伤害幸运折算，仅最大伤害
        AffixStatCalculator.ExtraDamageFilterResult filter =
            AffixStatCalculator.ComputeExtraDamageByElement(BuildAffixList.Empty, null, equal, effects);
        Assert.Equal(expectedExtra, filter.Factors[0], 6);
        Assert.DoesNotContain(filter.AllContributions, c => c.CustomLabel == "伤害幸运");

        // 层数不等 → 不生效
        var unequal = AllBlessings(4, 4, 3);
        HeroTraitEffects none = Effects(punishment, unequal);
        Assert.False(none.GrantsDamageLucky);
        Assert.Empty(none.ExtraDamageOnly);
    }

    [Fact]
    public void CycleAndFarewell_ScaleByConsumedStacks_WithCapsAndFlawlessExtraStack()
    {
        // 轮回预言 Lv.2：+50% 神赐冷却回复速度；每层额外 +6.5% 伤害（最多 5 层）
        // 告别预言 Lv.2：每层 +5% 双倍伤害几率（最多 8 次）
        // 无暇预言 Lv.1：神赐增益额外叠加一次（+1 层上限）、-15% 技能效果持续时间
        var withoutFlawless = Snap(new[] { ("1100031", 2), ("1100032", 2) }, divine: true, consumed: 10);
        var s1 = Calc(withoutFlawless);
        // 轮回 6.5% × 5 = 32.5%；告别 5% × 8 = 40% → 双倍 ×1.4
        Assert.Equal(40.0, s1[CalcAffixStatRow.DoubleDamageChance].ResultValue, 6);
        Assert.Equal(1.325 * 1.40, s1[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);
        Assert.Equal(50.0, s1[CalcAffixStatRow.DivineGiftCooldownRecoverySpeed].ResultValue, 6);
        Assert.Equal(0, s1[CalcAffixStatRow.SkillEffectDuration].ResultValue, 6);

        var withFlawless = Snap(new[] { ("1100031", 2), ("1100032", 2), ("1100033", 1) }, divine: true, consumed: 10);
        var s2 = Calc(withFlawless);
        // 无暇：上限各 +1 → 轮回 6 层 = 39%，告别 9 层 = 45%
        Assert.Equal(45.0, s2[CalcAffixStatRow.DoubleDamageChance].ResultValue, 6);
        Assert.Equal(1.39 * 1.45, s2[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);
        Assert.Equal(-15.0, s2[CalcAffixStatRow.SkillEffectDuration].ResultValue, 6);
        Assert.Contains(s2[CalcAffixStatRow.SkillEffectDuration].Contributions, c => c.AffixName == "无暇预言");

        // 消耗 3 层：按实际消耗层数（不触顶）→ 轮回 19.5%，告别 15%
        var low = Snap(new[] { ("1100031", 2), ("1100032", 2), ("1100033", 1) }, divine: true, consumed: 3);
        var s3 = Calc(low);
        Assert.Equal(15.0, s3[CalcAffixStatRow.DoubleDamageChance].ResultValue, 6);
        Assert.Equal(1.195 * 1.15, s3[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);

        // 关闭神赐：每层叠层伤害 / 双倍不生效，但冷却回复速度与持续时间仍保留
        var divineOff = Snap(new[] { ("1100031", 2), ("1100032", 2), ("1100033", 1) }, divine: false, consumed: 10);
        var s4 = Calc(divineOff);
        Assert.Equal(0, s4[CalcAffixStatRow.DoubleDamageChance].ResultValue, 6);
        Assert.Equal(0, s4[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 6);
        Assert.Equal(50.0, s4[CalcAffixStatRow.DivineGiftCooldownRecoverySpeed].ResultValue, 6);
        Assert.Equal(-15.0, s4[CalcAffixStatRow.SkillEffectDuration].ResultValue, 6);
    }

    [Fact]
    public void Farewell_OverflowDoubleChance_AddsQuadrupleExpectedExtra()
    {
        // 装备提供 +80% 双倍几率；告别预言 Lv.1 消耗 10 层 → +4% × 8 = 32%（无暇未选，上限 8）
        BuildAffixList gear = ListOf("+80% 几率造成双倍伤害");
        var farewell = Snap(new[] { ("1100032", 1) }, divine: true, consumed: 10);
        HeroTraitEffects effects = Effects(farewell);
        var stats = AffixStatCalculator.Calculate(gear, 0, 0, 0, traitEffects: effects);

        // 原始合计 112%：双倍封顶 100%（×2），溢出 12% → 12% 几率转四倍 → 额外乘区 ×(1+0.12)
        Assert.Equal(100.0, stats[CalcAffixStatRow.DoubleDamageChance].ResultValue, 6);
        Assert.Equal(112.0, stats[CalcAffixStatRow.DoubleDamageChance].PercentTotal, 6);
        StatAffixContribution quad = Assert.Single(
            stats[CalcAffixStatRow.ExtraDamageBonus].Contributions, c => c.CustomLabel == "四倍伤害");
        Assert.Equal(12.0, quad.Value, 6);
        Assert.Equal(2.0 * 1.12, stats[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);
        Assert.Equal(124.0, stats[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 6);

        AffixStatCalculator.ExtraDamageFilterResult filter =
            AffixStatCalculator.ComputeExtraDamageByElement(gear, null, null, effects);
        Assert.Equal(2.0 * 1.12, filter.Factors[0], 6);

        // 没有告别预言时即使双倍几率溢出也不产生四倍转化，双倍封顶仍为 ×2（根节点满层神赐另给额外 +20%）
        var noFarewell = Snap(new[] { ("1100001", 1) }, divine: true, consumed: 4);
        HeroTraitEffects noEffect = Effects(noFarewell);
        var noStats = AffixStatCalculator.Calculate(ListOf("+120% 几率造成双倍伤害"), 0, 0, 0, traitEffects: noEffect);
        Assert.DoesNotContain(noStats[CalcAffixStatRow.ExtraDamageBonus].Contributions, c => c.CustomLabel == "四倍伤害");
        Assert.Equal(100.0, noStats[CalcAffixStatRow.DoubleDamageChance].ResultValue, 6);
        Assert.Equal(120.0, noStats[CalcAffixStatRow.DoubleDamageChance].PercentTotal, 6);
        Assert.Equal(2.0 * 1.2, noStats[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);

        // 未溢出（原始 ≤ 100%）时也不产生四倍贡献
        var farewellNoOverflow = Snap(new[] { ("1100032", 1) }, divine: true, consumed: 3); // +4% × 3 = 12%
        HeroTraitEffects lowEffects = Effects(farewellNoOverflow);
        var lowStats = AffixStatCalculator.Calculate(ListOf("+50% 几率造成双倍伤害"), 0, 0, 0, traitEffects: lowEffects);
        Assert.DoesNotContain(lowStats[CalcAffixStatRow.ExtraDamageBonus].Contributions, c => c.CustomLabel == "四倍伤害");
        Assert.Equal(1.62, lowStats[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);
    }

    [Fact]
    public void DivineGiftTraits_ReadActualFocusBlessingStacks()
    {
        var caps = new BlessingCaps(4, 4, 4);
        var root = Snap(new[] { ("1100001", 1) }, divine: true, consumed: 4);

        // 聚能祝福 4 层（= 上限）且配置消耗 4 → 神赐实际消耗满层 → 根节点 +20%
        HeroTraitEffects full = Effects(root, AllBlessings(4, 4, 4), caps);
        StatAffixContribution rootBonus = Assert.Single(full.GenericExtraDamage);
        Assert.Equal(20.0, rootBonus.Value, 6);
        Assert.Contains("4 / 4 层", rootBonus.Text);

        // 聚能祝福只有 3 层（未满）：神赐最多消耗 3 层 → 不满层，不触发根节点
        Assert.Empty(Effects(root, AllBlessings(3, 4, 4), caps).GenericExtraDamage);

        // 未勾选聚能祝福视为 0 层：即使神赐配置消耗 4 层也不触发
        Assert.Empty(Effects(root, new BlessingSnapshot(false, 0, true, 4, true, 4), caps).GenericExtraDamage);

        // 轮回 / 告别按 min(配置消耗, 当前聚能祝福层数) 叠层：聚能 2 层、配置消耗 4 → 只按 2 层
        var cycleFarewell = Snap(new[] { ("1100031", 2), ("1100032", 2) }, divine: true, consumed: 4);
        HeroTraitEffects two = Effects(cycleFarewell, AllBlessings(2, 4, 4), caps);
        StatAffixContribution cycle = Assert.Single(two.GenericExtraDamage);
        Assert.Equal(13.0, cycle.Value, 6); // 轮回 Lv.2：6.5% × 2 层
        Assert.Contains("按当前聚能祝福 2 层计", cycle.Text);
        Assert.Equal(10.0, two.DoubleChanceSum, 6); // 告别 Lv.2：5% × 2 层

        // 当前聚能 5 层但配置消耗 3 层 → 按配置的 3 层（取较小值）
        var consumedThree = Snap(new[] { ("1100031", 2) }, divine: true, consumed: 3);
        HeroTraitEffects three = Effects(consumedThree, AllBlessings(5, 4, 4), new BlessingCaps(5, 4, 4));
        Assert.Equal(19.5, Assert.Single(three.GenericExtraDamage).Value, 6);

        // 惩戒预言的伤害幸运同样要求传入祝福快照（灵动 = 聚能且均勾选）才能读取到层数条件
        var punishment = Snap(new[] { ("1100023", 1) });
        Assert.False(Effects(punishment, blessings: null).GrantsDamageLucky);
        Assert.True(Effects(punishment, AllBlessings(4, 4, 4)).GrantsDamageLucky);
    }

    [Fact]
    public void Root_FullStackExtraDamage_StacksOneMoreTimeWithFlawless()
    {
        // 无暇预言「神赐获得的增益可以额外叠加一次」：满层神赐的额外增伤多叠 1 层，每层数值与众神之伟智基础特性当前档位一致
        var withoutFlawless = Snap(new[] { ("1100001", 1) }, divine: true, consumed: 4);
        Assert.Equal(20.0, Calc(withoutFlawless)[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 6);

        var withFlawless = Snap(new[] { ("1100001", 1), ("1100033", 1) }, divine: true, consumed: 4);
        var stats = Calc(withFlawless);
        // Lv.1：20% × 2 层 = 额外 +40%（同源叠层相加后作为单一额外乘区 → ×1.4，而非 ×1.2×1.2）
        Assert.Equal(40.0, stats[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 6);
        Assert.Equal(1.4, stats[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);
        Assert.Equal(1.4, stats[CalcAffixStatRow.CoreOutput].ResultValue, 6);
        StatAffixContribution root = Assert.Single(stats[CalcAffixStatRow.ExtraDamageBonus].Contributions);
        Assert.Equal("众神之伟智", root.AffixName);
        Assert.Equal("神赐", root.CustomLabel);
        Assert.Equal(40.0, root.Value, 6);
        Assert.Contains("无暇预言", root.Text);

        // Lv.5：52% × 2 层 = 额外 +104%
        var root5 = Snap(new[] { ("1100001", 5), ("1100033", 1) }, divine: true, consumed: 7);
        var stats5 = Calc(root5);
        Assert.Equal(104.0, stats5[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 6);
        Assert.Equal(2.04, stats5[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);

        // 未满层或关闭神赐：不触发满层增益，无暇预言也不额外提供增伤
        var notFull = Snap(new[] { ("1100001", 1), ("1100033", 1) }, divine: true, consumed: 3);
        Assert.Equal(0, Calc(notFull)[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 6);
        var divineOff = Snap(new[] { ("1100001", 1), ("1100033", 1) }, divine: false, consumed: 4);
        Assert.Equal(0, Calc(divineOff)[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 6);
    }

    [Fact]
    public void Root_Level5_CreatesSkillRangeStackBonus()
    {
        // 人造月亮（Lv.5）：神赐每消耗一层聚能祝福 +10% 技能范围，最多 5 次
        var root5 = Snap(new[] { ("1100001", 5) }, divine: true, consumed: 7);
        var stats = Calc(root5);
        Assert.Equal(150.0, stats[CalcAffixStatRow.SkillRange].ResultValue, 6); // 100% × (1 + 50%)
        Assert.Contains(stats[CalcAffixStatRow.SkillRange].Contributions, c => c.CustomLabel == "神赐" && c.Kind == StatAffixContributionKind.Percent);

        // 无暇预言额外叠加一次 → 上限 6 层：额外 +60% → 160%
        var withFlawless = Snap(new[] { ("1100001", 5), ("1100033", 1) }, divine: true, consumed: 7);
        Assert.Equal(160.0, Calc(withFlawless)[CalcAffixStatRow.SkillRange].ResultValue, 6);
    }
}
