using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 伤害幸运 / 伤害特别幸运 / 暴击幸运：
/// 伤害幸运 = 随机值 roll 两次取较高值（均匀分布区间期望 E = 下限 + 2/3 × (上限 − 下限)）；
/// 伤害特别幸运 = roll 三次取最高值（E = 下限 + 3/4 × (上限 − 下限)），覆盖伤害幸运；
/// 暴击幸运 = 暴击率 p 按 1 − (1 − p)^2 折算；外部来源（特性 / 词缀 / 当前技能文本）授予时配置页对应勾选锁定。
/// </summary>
public class DamageLuckTests
{
    private static readonly Skill ChromaticShot = SkillDatabase.Default.Find("Chromatic_Shot")!; // 五彩魔矢：法术 Lv.20 面板 498-831 物理、倍率 123%
    private static readonly Skill LeapAttack = SkillDatabase.Default.Find("Leap_Attack")!;       // 跃击：攻击 Lv.1 倍率 130%

    private const double PanelLo = 498, PanelHi = 831, PanelMean = 664.5;
    private const double SpellMultiplier = 1.23;

    private static BuildAffixList ListOf(params string[] texts)
    {
        var group = new BuildAffixGroup(
            "装备", "测试", "测试装备", string.Empty, "#FFFFFF",
            texts.Select(t => new BuildAffixLine("测试", "T1", "测试词缀", t, IsEmpty: false)).ToList());
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, group.AffixCount, 0);
    }

    [Fact]
    public void ExpectedMax_AndCritLucky_Formulas()
    {
        // roll 1 次即均值；roll 2 次 = 下限 + 2/3 区间；roll 3 次 = 下限 + 3/4 区间
        Assert.Equal(150.0, DamageLuckResolver.ExpectedMax(100, 200, 1), 6);
        Assert.Equal(100 + 100 * 2.0 / 3.0, DamageLuckResolver.ExpectedMax(100, 200, 2), 6);
        Assert.Equal(175.0, DamageLuckResolver.ExpectedMax(100, 200, 3), 6);
        // 端点顺序颠倒按同一区间处理
        Assert.Equal(DamageLuckResolver.ExpectedMax(100, 200, 2), DamageLuckResolver.ExpectedMax(200, 100, 2), 6);

        // 暴击幸运：p = 20% → 1 − 0.8² = 36%；p = 50% → 75%
        Assert.Equal(36.0, DamageLuckResolver.ApplyCritLuckyPercent(20), 6);
        Assert.Equal(75.0, DamageLuckResolver.ApplyCritLuckyPercent(50), 6);
        Assert.Equal(0.0, DamageLuckResolver.ApplyCritLuckyPercent(0), 6);
        Assert.Equal(100.0, DamageLuckResolver.ApplyCritLuckyPercent(100), 6);
    }

    [Fact]
    public void ConfigFlags_SwitchBasicFlatFromMeanToRoll2OrRoll3Expectation()
    {
        BuildAffixList list = ListOf("法术附加 10 - 30 点闪电伤害");
        DamageLuckState normal = DamageLuckResolver.Resolve(list, null, configLucky: false, configSuperLucky: false);
        DamageLuckState lucky = DamageLuckResolver.Resolve(list, null, configLucky: true, configSuperLucky: false);
        DamageLuckState super = DamageLuckResolver.Resolve(list, null, configLucky: false, configSuperLucky: true);

        Assert.False(normal.HasAnyLucky);
        Assert.False(normal.IsLuckyLocked); // 配置项勾选不算外部来源锁定
        Assert.Equal(BasicFlatElements.Count, normal.ElementRolls.Count);
        Assert.All(normal.ElementRolls, r => Assert.Equal(1, r));

        Assert.True(lucky.HasAnyLucky);
        Assert.False(lucky.HasSuperLucky);
        Assert.False(lucky.IsLuckyLocked);
        Assert.All(lucky.ElementRolls, r => Assert.Equal(2, r));

        Assert.True(super.HasSuperLucky);
        Assert.False(super.IsLuckyLocked);
        Assert.All(super.ElementRolls, r => Assert.Equal(3, r));

        BasicFlatDamageResult r0 = BasicFlatDamageCalculator.Calculate(list, ChromaticShot, 20, null, normal);
        BasicFlatDamageResult r2 = BasicFlatDamageCalculator.Calculate(list, ChromaticShot, 20, null, lucky);
        BasicFlatDamageResult r3 = BasicFlatDamageCalculator.Calculate(list, ChromaticShot, 20, null, super);

        // 面板物理：均值 664.5 → roll2 = 498 + 333 × 2/3 = 720 → roll3 = 498 + 333 × 3/4 = 747.75
        Assert.Equal(PanelMean, r0.Elements[BasicFlatElements.Physical].FinalValue, 6);
        Assert.Equal(720.0, r2.Elements[BasicFlatElements.Physical].FinalValue, 6);
        Assert.Equal(747.75, r3.Elements[BasicFlatElements.Physical].FinalValue, 6);

        // 法术附加 10-30 闪电：均值 20 → roll2 = 23.333… → roll3 = 25，再乘技能倍率 1.23
        Assert.Equal(20.0 * SpellMultiplier, r0.Elements[BasicFlatElements.Lightning].FinalValue, 6);
        Assert.Equal((10 + 20 * 2.0 / 3.0) * SpellMultiplier, r2.Elements[BasicFlatElements.Lightning].FinalValue, 6);
        Assert.Equal(25.0 * SpellMultiplier, r3.Elements[BasicFlatElements.Lightning].FinalValue, 6);

        // 来源行文案区分均值 / 幸运期望
        Assert.Contains(r0.Elements[BasicFlatElements.Physical].SourceRows, s => s.RightText.Contains("均值 = 664.5"));
        Assert.Contains(r2.Elements[BasicFlatElements.Physical].SourceRows, s => s.RightText.Contains("2 次幸运期望 = 720"));
        Assert.Contains(r3.Elements[BasicFlatElements.Physical].SourceRows, s => s.RightText.Contains("3 次幸运期望 = 747.75"));

        // 公式提示说明幸运折算
        string hint = BasicFlatDamageCalculator.BuildFormulaHint(r2);
        Assert.Contains("伤害幸运生效中", hint);
        Assert.Contains("k = 2", hint);
    }

    [Fact]
    public void ElementScopedLucky_OnlyAffectsMatchingElement_AndLocksLucky()
    {
        BuildAffixList list = ListOf(
            "法术附加 100 - 200 点闪电伤害",
            "法术附加 100 - 200 点火焰伤害",
            "火焰伤害幸运");
        DamageLuckState state = DamageLuckResolver.Resolve(list, null, false, false);

        Assert.True(state.IsLuckyLocked);
        Assert.Single(state.LuckySources);
        Assert.Contains("火焰", state.LuckySources[0]);
        Assert.Equal(1, state.RollsFor(BasicFlatElements.Physical));
        Assert.Equal(2, state.RollsFor(BasicFlatElements.Fire));
        Assert.Equal(1, state.RollsFor(BasicFlatElements.Lightning));

        BasicFlatDamageResult result = BasicFlatDamageCalculator.Calculate(list, ChromaticShot, 20, null, state);
        Assert.Equal(PanelMean, result.Elements[BasicFlatElements.Physical].FinalValue, 6); // 面板物理未被限定元素幸运影响
        Assert.Equal(150.0 * SpellMultiplier, result.Elements[BasicFlatElements.Lightning].FinalValue, 6); // 闪电仍取均值
        Assert.Equal((100 + 100 * 2.0 / 3.0) * SpellMultiplier, result.Elements[BasicFlatElements.Fire].FinalValue, 6); // 火焰按 roll 2 次
    }

    [Fact]
    public void SuperLucky_OverridesRegularLucky_AndMinionOnlySourcesAreIgnored()
    {
        BuildAffixList list = ListOf(
            "你与召唤物伤害幸运",
            "你的击中伤害非常幸运",
            "召唤物造成的伤害特别幸运");
        DamageLuckState state = DamageLuckResolver.Resolve(list, null, false, false);

        Assert.True(state.IsLuckyLocked);
        Assert.True(state.IsSuperLuckyLocked);
        Assert.Single(state.LuckySources);
        Assert.Single(state.SuperLuckySources);
        Assert.DoesNotContain(state.SuperLuckySources, s => s.Contains("召唤物", StringComparison.Ordinal));
        Assert.All(state.ElementRolls, r => Assert.Equal(3, r));
        Assert.Equal(3, state.MaxRolls);
    }

    [Fact]
    public void ConditionalSuperLucky_ActivatesOnlyWhenDamageLuckyIsOwned()
    {
        BuildAffixList list = ListOf("拥有伤害幸运时，使你的击中伤害非常幸运");

        DamageLuckState plain = DamageLuckResolver.Resolve(list, null, false, false);
        Assert.False(plain.IsLuckyLocked);
        Assert.False(plain.IsSuperLuckyLocked);
        Assert.False(plain.ConditionalSuperLuckyActive);
        Assert.Single(plain.ConditionalSuperLuckySources);
        Assert.All(plain.ElementRolls, r => Assert.Equal(1, r));

        // 外部来源授予伤害幸运 → 条件型特别幸运生效并锁定特别幸运
        BuildAffixList withLucky = ListOf("拥有伤害幸运时，使你的击中伤害非常幸运", "你与召唤物伤害幸运");
        DamageLuckState external = DamageLuckResolver.Resolve(withLucky, null, false, false);
        Assert.True(external.IsLuckyLocked);
        Assert.True(external.IsSuperLuckyLocked);
        Assert.True(external.ConditionalSuperLuckyActive);
        Assert.All(external.ElementRolls, r => Assert.Equal(3, r));

        // 手动勾选配置项「伤害幸运」同样满足「拥有伤害幸运」→ 特别幸运生效
        DamageLuckState manual = DamageLuckResolver.Resolve(list, null, configLucky: true, configSuperLucky: false);
        Assert.False(manual.IsLuckyLocked);
        Assert.True(manual.IsSuperLuckyLocked);
        Assert.True(manual.ConditionalSuperLuckyActive);
        Assert.All(manual.ElementRolls, r => Assert.Equal(3, r));

        // 仅勾选配置项「伤害特别幸运」→ roll 3 次
        DamageLuckState manualSuper = DamageLuckResolver.Resolve(list, null, configLucky: false, configSuperLucky: true);
        Assert.True(manualSuper.ConditionalSuperLuckyActive);
        Assert.All(manualSuper.ElementRolls, r => Assert.Equal(3, r));
    }

    [Fact]
    public void CritLucky_ConvertsCritChance_AndIsRecognizedFromMultilineText()
    {
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> baseline =
            AffixStatCalculator.Calculate(BuildAffixList.Empty, 0, 0, 0, ChromaticShot, 20);
        double baseChance = baseline[CalcAffixStatRow.SpellCritChance].ResultValue;
        Assert.Equal(5.0, baseChance, 6); // 基础暴击值 500 → 5%

        BuildAffixList multiline = ListOf("暴击幸运\n(-50--40)% 暴击值");
        DamageLuckState multilineState = DamageLuckResolver.Resolve(multiline, null, false, false);
        Assert.True(multilineState.CritLucky);
        Assert.False(multilineState.HasAnyLucky);
        Assert.False(multilineState.IsLuckyLocked); // 暴击幸运不锁定伤害幸运
        Assert.Single(multilineState.CritLuckySources);

        BuildAffixList list = ListOf("暴击幸运");
        DamageLuckState state = DamageLuckResolver.Resolve(list, null, false, false);
        Assert.True(state.CritLucky);

        // 复合行：自身暴击幸运与召唤物暴击幸运 / 暴击值写在同一行，自身仍应生效
        BuildAffixList composite = ListOf("暴击幸运 / 召唤物暴击幸运 / #% 暴击值 / #% 召唤物暴击值");
        DamageLuckState compositeState = DamageLuckResolver.Resolve(composite, null, false, false);
        Assert.True(compositeState.CritLucky);
        Assert.Single(compositeState.CritLuckySources);

        // 仅召唤物暴击幸运行不授予自身暴击幸运
        Assert.False(DamageLuckResolver.Resolve(ListOf("召唤物暴击幸运 / # 召唤物暴击值"), null, false, false).CritLucky);

        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats =
            AffixStatCalculator.Calculate(list, 0, 0, 0, ChromaticShot, 20);
        Assert.Equal(1.0 - 0.95 * 0.95, stats[CalcAffixStatRow.SpellCritChance].ResultValue / 100.0, 6);
        Assert.Contains("暴击幸运", stats[CalcAffixStatRow.SpellCritChance].ResultSubText);
        Assert.Contains("1 − (1 − p)²", stats[CalcAffixStatRow.SpellCritChance].FormulaHint);
        Assert.Equal(baseChance, baseline[CalcAffixStatRow.SpellCritChance].ResultValue, 6);
    }

    [Fact]
    public void WeaponBase_AndAttackAddedFlat_UseLuckExpectation()
    {
        var weapon = new AttackWeaponSnapshot(
            "测试武器",
            new[] { "100 - 200 物理伤害" },
            new[] { new WeaponAffixText("局部词缀", "该装备附加 50 - 100 点火焰伤害") });
        BuildAffixList list = ListOf("攻击附加 10 - 30 点闪电伤害");

        BasicFlatDamageResult normal = BasicFlatDamageCalculator.Calculate(list, LeapAttack, 1, weapon);
        DamageLuckState lucky = DamageLuckResolver.Resolve(list, null, configLucky: true, configSuperLucky: false);
        BasicFlatDamageResult result = BasicFlatDamageCalculator.Calculate(list, LeapAttack, 1, weapon, lucky);

        double mult = result.Multiplier;
        Assert.Equal(1.3, mult, 6);
        Assert.Equal(150.0, normal.Elements[BasicFlatElements.Physical].PanelOrWeaponBase, 6);
        Assert.Equal(75.0, normal.Elements[BasicFlatElements.Fire].PanelOrWeaponBase, 6);

        double physBase = 100 + 100 * 2.0 / 3.0;
        double fireBase = 50 + 50 * 2.0 / 3.0;
        double lightningBase = 10 + 20 * 2.0 / 3.0;
        Assert.Equal(physBase, result.Elements[BasicFlatElements.Physical].PanelOrWeaponBase, 6);
        Assert.Equal(physBase * mult, result.Elements[BasicFlatElements.Physical].FinalValue, 6);
        Assert.Equal(fireBase * mult, result.Elements[BasicFlatElements.Fire].FinalValue, 6);
        Assert.Equal(lightningBase * mult, result.Elements[BasicFlatElements.Lightning].FinalValue, 6);

        Assert.Contains(result.Elements[BasicFlatElements.Physical].SourceRows, s => s.RightText.Contains("2 次幸运期望"));
        Assert.Contains(result.Elements[BasicFlatElements.Fire].SourceRows, s => s.RightText.Contains("2 次幸运期望"));
    }

    [Fact]
    public void ExcludedTexts_DoNotGrantLucky()
    {
        BuildAffixList list = ListOf(
            "每 3 秒随机触发伤害幸运",
            "受到伤害幸运加成时，额外 +10% 伤害",
            "格挡幸运",
            "召唤物暴击幸运",
            "召唤物造成的伤害幸运",
            "不会受到幸运影响",
            "伤害幸运也会影响被辅助技能分叉的投射物数量",
            "该伤害会在 50% - 150% 之间随机变化（受伤害幸运影响）",
            "友军在雷光区域时获得亢奋：伤害幸运，且 +20% 麻痹效果。");
        DamageLuckState state = DamageLuckResolver.Resolve(list, null, false, false);

        Assert.False(state.HasAnyLucky);
        Assert.False(state.CritLucky);
        Assert.False(state.HasSuperLucky);
        Assert.False(state.IsLuckyLocked);
        Assert.False(state.IsSuperLuckyLocked);
        Assert.Empty(state.LuckySources);
        Assert.Empty(state.CritLuckySources);
    }

    [Fact]
    public void Computation_PassesConfigFlagsIntoBasicFlatAndFormulaHint()
    {
        var baseInput = new CalculatorComputationInput(
            BuildAffixList.Empty, 90, 90, 0, 0, 0, ChromaticShot.Id, 0, ChromaticShot, 20, null, null,
            GameConstants.DefaultMonsterArmor, GameConstants.DefaultMonsterResistancePercent,
            SkillHitMode.OneProjectile, null);

        CalculatorComputationResult normal = CalculatorComputation.Compute(baseInput);
        CalculatorComputationResult lucky = CalculatorComputation.Compute(baseInput with { IsDamageLuckyEnabled = true });
        CalculatorComputationResult super = CalculatorComputation.Compute(baseInput with { IsDamageSuperLuckyEnabled = true });

        Assert.Equal(PanelMean, normal.BasicFlatDamage.Elements[BasicFlatElements.Physical].FinalValue, 6);
        Assert.Equal(720.0, lucky.BasicFlatDamage.Elements[BasicFlatElements.Physical].FinalValue, 6);
        Assert.Equal(747.75, super.BasicFlatDamage.Elements[BasicFlatElements.Physical].FinalValue, 6);

        Assert.False(normal.BasicFlatDamage.Luck!.HasAnyLucky);
        Assert.Equal(2, lucky.BasicFlatDamage.Luck!.MaxRolls);
        Assert.Equal(3, super.BasicFlatDamage.Luck!.MaxRolls);
        Assert.Contains("伤害幸运", lucky.Dps!.FormulaHint);
        Assert.Contains("3 次", super.BasicFlatDamage.Luck!.DescribeRolls());
    }

    [Fact]
    public void BuildState_ConfigFlags_DefaultFalse_AndNotifyConfiguration()
    {
        var state = new BuildState();
        Assert.False(state.IsDamageLuckyEnabled);
        Assert.False(state.IsDamageSuperLuckyEnabled);

        var changed = new List<string>();
        state.PropertyChanged += (_, e) => changed.Add(e.PropertyName ?? string.Empty);
        state.IsDamageLuckyEnabled = true;
        state.IsDamageSuperLuckyEnabled = true;

        Assert.True(state.IsDamageLuckyEnabled);
        Assert.True(state.IsDamageSuperLuckyEnabled);
        Assert.Equal(2, changed.Count(n => n == BuildState.ConfigurationPropertyName));
    }
}
