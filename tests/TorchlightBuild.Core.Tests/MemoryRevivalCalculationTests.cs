using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Memories;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>追忆复苏词条参与计算的覆盖与数值口径测试。</summary>
public sealed class MemoryRevivalCalculationTests
{
    [Fact]
    public void EvaluateCatalog_CoversAll83RevivalAffixes()
    {
        IReadOnlyList<MemoryRevivalEffects> effects = MemoryRevivalCalculator.EvaluateCatalog(
            new MemoryRevivalContext(
                Intelligence: 150,
                NearbyEnemyCount: 6,
                IsMonsterFrostbitten: true,
                IsMonsterTrauma: true,
                IsLifeOrShieldAtLeastHalf: true,
                RecentCoreSkillCast: true));
        Assert.Equal(83, effects.Count);
        Assert.Equal(MemoryRevivalDatabase.Default.All.Count, effects.Count);
        Assert.All(effects, e => Assert.NotEqual(MemoryRevivalCoverage.Unknown, e.Coverage));
        Assert.All(effects, e => Assert.Equal(MemoryRevivalDatabase.Default.Find(e.AffixId)!.Name, e.Name));

        int fully = effects.Count(e => e.Coverage == MemoryRevivalCoverage.FullyCalculated);
        int partial = effects.Count(e => e.Coverage == MemoryRevivalCoverage.PartiallyCalculated);
        int already = effects.Count(e => e.Coverage == MemoryRevivalCoverage.AlreadyHandledElsewhere);
        int mechanism = effects.Count(e => e.Coverage == MemoryRevivalCoverage.MechanismOnly);
        Assert.Equal(83, fully + partial + already + mechanism);
        Assert.True(fully >= 25, $"完全数值化词条过少：{fully}");
        Assert.True(already >= 20, $"既有模块已结算词条过少：{already}");
    }

    [Fact]
    public void UniversalRevivalAffixes_ProduceCanonicalVirtualAffixLines()
    {
        MemoryRevivalContext ctx = new(
            Intelligence: 100,
            NearbyEnemyCount: 6,
            IsMonsterFrostbitten: true,
            IsMonsterTrauma: true,
            IsLifeOrShieldAtLeastHalf: true,
            RecentCoreSkillCast: true);

        string Lines(string id)
            => string.Join('\n', MemoryRevivalCalculator.Evaluate(
                MemoryRevivalDatabase.Default.Find(id), ctx).VirtualAffixLines);

        Assert.Contains("-20% 全属性", Lines("500100400"));
        Assert.Contains("+100 全属性", Lines("500100400"));
        Assert.Contains("额外 +25% 召唤物伤害", Lines("500100600"));
        Assert.Contains("+12% 攻击速度", Lines("500100700"));
        Assert.Contains("+25% 双倍伤害几率", Lines("500100700"));
        Assert.Contains("额外 +4% 收割回复速度", Lines("500100800"));
        Assert.Contains("+140% 法术暴击值", Lines("500101000")); // 100 × 1.4，未超上限 210
        Assert.Contains("+5% 麻痹效果", Lines("500101100"));
        Assert.Contains("+150 暴击值", Lines("500101200"));
        Assert.Contains("+120% 加剧效果", Lines("500101300")); // 6 × 20 = 120，封顶
        Assert.Contains("+20% 护甲减伤穿透", Lines("500101400"));
        Assert.Equal(20, MemoryRevivalCalculator.Evaluate(MemoryRevivalDatabase.Default.Find("500101500")).DeteriorationFromCorrosionPercent);
        Assert.Equal(40, MemoryRevivalCalculator.Evaluate(MemoryRevivalDatabase.Default.Find("500101500")).DeteriorationFromCorrosionCapPercent);
    }

    [Fact]
    public void ConditionalUniversalRevivalAffixes_RespectContextSwitches()
    {
        MemoryRevivalAffixDefinition trauma = MemoryRevivalDatabase.Default.Find("500101400")!;
        Assert.Empty(MemoryRevivalCalculator.Evaluate(trauma, MemoryRevivalContext.Default).VirtualAffixLines);
        Assert.Contains("+20% 护甲减伤穿透",
            MemoryRevivalCalculator.Evaluate(trauma, new MemoryRevivalContext(IsMonsterTrauma: true)).VirtualAffixLines);

        MemoryRevivalAffixDefinition frost = MemoryRevivalDatabase.Default.Find("500101200")!;
        Assert.Empty(MemoryRevivalCalculator.Evaluate(frost, MemoryRevivalContext.Default).VirtualAffixLines);
        Assert.Contains("+150 暴击值",
            MemoryRevivalCalculator.Evaluate(frost, new MemoryRevivalContext(IsMonsterFrostbitten: true)).VirtualAffixLines);

        MemoryRevivalAffixDefinition stacks = MemoryRevivalDatabase.Default.Find("500100700")!;
        Assert.Empty(MemoryRevivalCalculator.Evaluate(stacks, new MemoryRevivalContext(IsSentryOrChannelSkill: true, RecentCoreSkillCast: true)).VirtualAffixLines);
        Assert.Empty(MemoryRevivalCalculator.Evaluate(stacks, new MemoryRevivalContext()).VirtualAffixLines);
    }

    [Fact]
    public void HeroSpecificRevival_SpellBurstAndBlessingCaps_InjectVirtualLines()
    {
        MemoryRevivalAffixDefinition guided = MemoryRevivalDatabase.Default.Find("500200800")!;
        Assert.Contains("额外 -20% 法术迸发击中伤害",
            MemoryRevivalCalculator.Evaluate(guided).VirtualAffixLines);

        MemoryRevivalAffixDefinition fifthSpeed = MemoryRevivalDatabase.Default.Find("500200900")!;
        Assert.Contains("额外 -99% 法术迸发充能速度",
            MemoryRevivalCalculator.Evaluate(fifthSpeed).VirtualAffixLines);
        Assert.Contains("额外 -20% 法术迸发击中伤害",
            MemoryRevivalCalculator.Evaluate(fifthSpeed).VirtualAffixLines);

        Assert.Contains("+2 灵动祝福层数上限",
            MemoryRevivalCalculator.Evaluate(MemoryRevivalDatabase.Default.Find("500203400")).VirtualAffixLines);
        Assert.Contains("+2 聚能祝福层数上限",
            MemoryRevivalCalculator.Evaluate(MemoryRevivalDatabase.Default.Find("500204900")).VirtualAffixLines);
        Assert.Contains("+2 坚韧祝福层数上限",
            MemoryRevivalCalculator.Evaluate(MemoryRevivalDatabase.Default.Find("500205000")).VirtualAffixLines);
    }

    private static BuildState NewState()
    {
        var state = new BuildState { SelectedHeroId = BuildState.DefaultHeroId };
        Hero hero = HeroDatabase.Default.Find(state.SelectedHeroId)!;
        var selection = new HeroTraitSelection(hero, state.Level, state.IsMemoryCarried);
        selection.SelectDefaults();
        state.HeroTraits = selection;
        return state;
    }

    [Fact]
    public void CalculatorComputation_WithAllAttributeRevival_AppliesThroughVirtualAffixes()
    {
        BuildState state = NewState();
        MemoryRevivalAffixDefinition revival = MemoryRevivalDatabase.Default.Find("500100400")!;
        state.Memories.SetRevivalAffix(MemoryKind.Origin, revival, new double[] { 100 });
        HeroTraitSnapshot snapshot = HeroTraitSnapshot.Capture(state)!;

        var list = new BuildAffixList(Array.Empty<BuildAffixGroup>(), Array.Empty<BuildAffixTab>(), 1, 0, 0);
        var input = new CalculatorComputationInput(
            AffixList: list,
            Level: state.Level,
            EnemyLevel: state.EnemyLevel,
            Strength: state.Strength,
            Intelligence: state.Intelligence,
            Dexterity: state.Dexterity,
            SelectedSkillId: null,
            SelectedSkillRowIndex: -1,
            SelectedSkill: null,
            SelectedSkillLevel: 20,
            Weapon: null,
            HeroTraits: snapshot);

        CalculatorComputationResult result = CalculatorComputation.Compute(input);
        StatAffixResult strength = result.StatResults[CalcAffixStatRow.Strength];
        Assert.Contains(strength.Contributions, c => c.ItemTitle == "追忆复苏 · -20% 全属性" || c.ItemTitle == "追忆复苏 · +(98–100) 全属性"
            || c.ItemTitle.StartsWith("追忆复苏", StringComparison.Ordinal));
        double expected = (state.Strength + 100) * 0.8;
        Assert.Equal(expected, strength.ResultValue, 4);
    }

    [Fact]
    public void CalculatorComputation_WithWisdomSpellCritRevival_AppliesToSpellCritRow()
    {
        BuildState state = NewState();
        MemoryRevivalAffixDefinition revival = MemoryRevivalDatabase.Default.Find("500101000")!;
        state.Memories.SetRevivalAffix(MemoryKind.Origin, revival, new double[] { 210 });
        HeroTraitSnapshot snapshot = HeroTraitSnapshot.Capture(state)!;

        var list = new BuildAffixList(Array.Empty<BuildAffixGroup>(), Array.Empty<BuildAffixTab>(), 1, 0, 0);
        var input = new CalculatorComputationInput(
            AffixList: list,
            Level: state.Level,
            EnemyLevel: state.EnemyLevel,
            Strength: state.Strength,
            Intelligence: 100,
            Dexterity: state.Dexterity,
            SelectedSkillId: null,
            SelectedSkillRowIndex: -1,
            SelectedSkill: null,
            SelectedSkillLevel: 20,
            Weapon: null,
            HeroTraits: snapshot);

        CalculatorComputationResult result = CalculatorComputation.Compute(input);
        StatAffixResult crit = result.StatResults[CalcAffixStatRow.SpellCritChance];
        Assert.Contains(crit.Contributions, c => c.AffixName == "每 1 点智慧， 1.4% 法术暴击值，上限 +(205–210)%");
        // +140% 法术暴击值作用于基础暴击值 500 → 1200 ÷ 100 = 12%
        Assert.Equal(12, crit.ResultValue, 4);
    }
}
