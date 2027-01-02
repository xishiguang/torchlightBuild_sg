using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

public class HomingFrostBoltTests
{
    private static HeroTraitSnapshot Hero()
    {
        var hero = HeroDatabase.Default.Find(HomingFrostBolt.HeroId)!;
        var traits = new[] { "1320011", "1320021", "1320013" }
            .Select(id => new ActiveHeroTrait(hero.FindTrait(id)!, 1)).ToArray();
        return new HeroTraitSnapshot("最终之人", traits, 0, false, 0)
            { HeroId = hero.Id, BaseTraitRank = 1 };
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 2)]
    [InlineData(4, 3)]
    [InlineData(9, 3)]
    public void GeneratedArrows(int bonus, int expected)
        => Assert.Equal(expected, HomingFrostBolt.Count(bonus));

    [Theory]
    [InlineData(0, 1, 1, 0)]
    [InlineData(0.5, 1, 0.75, 1.74)]
    [InlineData(1, 1, 0.5, 3.48)]
    [InlineData(1, 0.5, 0.5, 1.74)]
    [InlineData(1, 0, 0.5, 0)]
    public void VaultWindows(double uptime, double hit, double outward, double back)
    {
        var conditions = new FrostBoltConditions(true, true, uptime, 1, hit, 6);
        var result = HomingFrostBolt.Calculate(Hero(), conditions, 6.76, 1.54, 3, 3, 2,
            .8435, 60, 20, 2, 5, true);
        Assert.Equal(36, result.ClockBonus);
        Assert.Equal(216, result.FrostBonus);
        Assert.Equal(3, result.Returns);
        Assert.Equal(2.32, result.ReturnFactor, 9);
        Assert.Equal(1.36 * 1.24 * outward, result.Outgoing, 9);
        Assert.Equal(1.36 * 1.24 * back, result.Returning, 9);
        Assert.Equal(4.72, FrostbiteSnapshot.Build(true, 100, 156 + result.FrostBonus).Factor, 9);
    }

    [Fact]
    public void NoClockOrNoSkills()
    {
        var settings = new FrostBoltConditions(Stored: 5);
        var result = HomingFrostBolt.Calculate(null, settings, 4, 1.54, 2, 2, 1, 0, 100, 100, 4, 2, true);
        Assert.Equal(1.20, result.Factor, 9);
        var clock = HomingFrostBolt.Calculate(Hero(), settings, 4, 1.54, 2, 2, 1, 0, 10, 20, 4, 2, true);
        Assert.Equal(1.20 * 1.20, clock.Factor, 9);
        Assert.Equal(0, clock.FrostBonus);
        Assert.False(HomingFrostBolt.HasClock(Hero(), HomingFrostBolt.Id, 1, false));
        Assert.False(HomingFrostBolt.HasClock(Hero(), "Chromatic_Shot", 0, false));
    }

    [Fact]
    public void ComputationUsesClockOnceAndReturnsOnlyDuringVault()
    {
        var skill = SkillDatabase.Default.Find(HomingFrostBolt.Id)!;
        var conditions = new FrostBoltConditions(true, false, 1, 0, 0, 6);
        var input = new CalculatorComputationInput(BuildAffixList.Empty, 95, 90, 10, 693, 10,
            skill.Id, 0, skill, 20, null, HeroTraits: Hero(), FrostBolt: conditions);
        var outward = CalculatorComputation.Compute(input);
        var both = CalculatorComputation.Compute(input with { FrostBolt = conditions with { ReturnHitChance = 1 } });
        Assert.True(outward.Dps!.TotalDps > 0);
        Assert.Equal(60, outward.Shot!.DecayPercent);
        Assert.Equal(2, both.Dps!.TotalDps / outward.Dps.TotalDps, 9);
        Assert.Contains("召还", both.Dps.FormulaHint);
    }

    [Fact]
    public void BenchmarkD_FullUptimeReference()
    {
        var hero = Hero();
        hero = hero with
        {
            BaseTraitRank = 2,
            ActiveTraits = hero.ActiveTraits.Select(t => t with { Rank = 2 }).ToArray()
        };
        // TLF r227.3 单次期望已经包含发条核心和未发射加成，复核时先还原。
        const double casts = 7.11572220744;
        var result = HomingFrostBolt.Calculate(hero, new(true, true, 1, 1, 1),
            casts, 1.54, 3, 3, 3, .839144459376, 18, 17, 2, 2, true);
        Assert.Equal(18, result.Stored);
        Assert.Equal(28.8, result.ClockBonus, 8);
        Assert.Equal(2.6108, result.ReturnFactor, 8);
        double raw = 5045506834.161777 / (1.288 * 1.24) * casts * 3 * 1.8;
        Assert.Equal(96936547575d, Math.Round(raw * result.Outgoing));
        Assert.Equal(759245815223d, Math.Round(raw * result.Returning));
    }

    [Fact]
    public void MarksmanPrismRestoresReturnAndPierceNodes()
    {
        var snapshot = new BuildDataSnapshot();
        snapshot.Character.HeroId = HomingFrostBolt.HeroId;
        snapshot.Character.Level = 95;
        var board = new TalentSlotSnapshot { SlotNumber = 4, BoardId = "Marksman", CoreIds = ["c-24-0"] };
        foreach (var id in new[] { "n-0-0", "n-1-0", "n-2-2", "n-3-0", "n-3-1", "n-3-2", "n-5-1" })
            board.Nodes.Add(new TalentNodePointSnapshot { NodeId = id, Points = 3 });
        foreach (var id in new[] { "n-4-0", "n-4-1", "n-6-1", "n-6-2" })
            board.Nodes.Add(new TalentNodePointSnapshot { NodeId = id, Points = 1 });
        snapshot.Talents.Slots.Add(board);
        snapshot.Prisms = [new PrismInstanceSnapshot
        {
            DefinitionId = "ethereal-prism-phantasmagoria", IsInstalled = true,
            BoardSlotNumber = 4, NodeId = "n-2-0", PrismColumn = 2, PrismRow = 0
        }];
        var state = new BuildState();
        var summary = BuildDataTransfer.Import(state, snapshot);
        Assert.DoesNotContain(summary.Warnings, w => w.Contains("神射手"));
        var allocation = state.Talents.GetSlot(4)!;
        Assert.Equal(0, allocation.PointsOf("n-2-0"));
        Assert.Equal(1, allocation.PointsOf("n-6-1"));
        Assert.Equal(1, allocation.PointsOf("n-6-2"));
        snapshot.Prisms.Clear();
        BuildDataTransfer.Import(state, snapshot);
        Assert.Equal(0, state.Talents.GetSlot(4)!.PointsOf("n-3-0"));
    }
}
