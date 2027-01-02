using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

public class EliminationCalculatorTests
{
    private const double Gain18 = (100.0 / 82.0 - 1.0) * 100.0;

    private static BuildAffixList ListOf(params (string Slot, string Badge, string Name, string Text)[] lines)
    {
        var group = new BuildAffixGroup(
            SourceTab: "装备",
            SourceBadge: "武器1",
            ItemTitle: "武器1 · 测试武器",
            ItemSubtitle: "",
            AccentHex: "#FFFFFF",
            Lines: lines
                .Select(l => new BuildAffixLine(l.Slot, l.Badge, l.Name, l.Text, IsEmpty: false))
                .ToList());
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, group.AffixCount, 0);
    }

    private static BuildAffixList WithExtraGroup(BuildAffixList baseList, string text)
        => baseList with
        {
            Groups = baseList.Groups.Concat(new[]
            {
                new BuildAffixGroup(
                    SourceTab: "天赋",
                    SourceBadge: "天赋板 1",
                    ItemTitle: "天赋板 1 · 巨力之神",
                    ItemSubtitle: "",
                    AccentHex: "#B38CFF",
                    Lines: new List<BuildAffixLine>
                    {
                        new("核心天赋", "", "淘汰", text, IsEmpty: false),
                    }),
            }).ToList(),
        };

    [Fact]
    public void GainPercentForThreshold_UsesExpectedTheoreticalFormula()
    {
        Assert.Equal(21.951219512195124, EliminationCalculator.GainPercentForThreshold(18), 9);
        Assert.Equal(100.0 / 82.0 - 1.0, EliminationCalculator.GainPercentForThreshold(18) / 100.0, 12);
        Assert.Equal((100.0 / 92.0 - 1.0) * 100.0, EliminationCalculator.GainPercentForThreshold(8), 9);
        Assert.Equal(0, EliminationCalculator.GainPercentForThreshold(0), 9);
        Assert.Equal(0, EliminationCalculator.GainPercentForThreshold(100), 9);
        Assert.Equal(0, EliminationCalculator.GainPercentForThreshold(-5), 9);
    }

    [Fact]
    public void CollectContributions_ParsesCoreTalentEquipmentRangeAndHitPhrases()
    {
        BuildAffixList list = ListOf(
            ("核心天赋", "", "淘汰", "攻击击中时，淘汰生命值低于 18% 的敌人\n（神格生效上限：1）"),
            ("基础词条", "T1", "造成伤害时淘汰", "造成伤害时，淘汰生命值低于 (5-7)% 的敌人"),
            ("传奇词缀", "T0", "击中时淘汰", "击中时，淘汰生命低于 12% 的敌人"));

        List<StatAffixContribution> contribs = EliminationCalculator.CollectContributions(list);

        Assert.Equal(3, contribs.Count);
        Assert.All(contribs, c =>
        {
            Assert.Equal(StatAffixContributionKind.Extra, c.Kind);
            Assert.Equal(EliminationCalculator.CustomLabel, c.CustomLabel);
        });
        Assert.Equal(Gain18, contribs[0].TotalValue, 9);
        // 区间取上限 7% → 100/93 − 1
        Assert.Equal((100.0 / 93.0 - 1.0) * 100.0, contribs[1].TotalValue, 9);
        Assert.Equal((100.0 / 88.0 - 1.0) * 100.0, contribs[2].TotalValue, 9);
    }

    [Fact]
    public void CollectContributions_ExcludesMinionAttributionAndNonThresholdMechanics()
    {
        BuildAffixList list = ListOf(
            ("传奇词缀", "T0", "智械召唤物淘汰", "智械召唤物造成伤害时，淘汰生命值低于 (18-22)% 的敌人"),
            ("传奇词缀", "T0", "概率淘汰", "击败劲敌时，有 75% 概率淘汰 10 米内非劲敌"),
            ("神赐", "", "负面效果", "淘汰劲敌时，失去 1% 最大生命和最大护盾，间隔 0.03 秒"),
            ("天赋", "", "淘汰名称", "淘汰"));

        Assert.Empty(EliminationCalculator.CollectContributions(list));
    }

    [Fact]
    public void CollectContributions_ScalesByTalentPointsAndBlessingStacks()
    {
        BuildAffixList list = ListOf(
            ("小型天赋", "3/3 点", "淘汰天赋", "每有 1 层聚能祝福，淘汰生命值低于 18% 的敌人"));
        BlessingSnapshot blessings = new(true, 2, false, 0, false, 0);

        List<StatAffixContribution> contribs = EliminationCalculator.CollectContributions(list, blessings);

        Assert.Single(contribs);
        Assert.Equal(Gain18 * 3 * 2, contribs[0].TotalValue, 9);
    }

    [Fact]
    public void AffixStatCalculator_ExtraDamageBonusAndCoreOutput_IncludeEliminationGain()
    {
        BuildAffixList baseline = ListOf();
        BuildAffixList withElimination = ListOf(("核心天赋", "", "淘汰", "攻击击中时，淘汰生命值低于 18% 的敌人"));

        var baseStats = AffixStatCalculator.Calculate(baseline, 0, 0, 0);
        var elimStats = AffixStatCalculator.Calculate(withElimination, 0, 0, 0);

        Assert.Equal(100 * (1 + Gain18 / 100.0) - 100, elimStats[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 9);
        Assert.Equal(1 + Gain18 / 100.0, elimStats[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 9);
        Assert.Equal(1 + Gain18 / 100.0, elimStats[CalcAffixStatRow.CoreOutput].ResultValue, 9);
        Assert.Contains(elimStats[CalcAffixStatRow.ExtraDamageBonus].Contributions,
            c => c.CustomLabel == EliminationCalculator.CustomLabel && Math.Abs(c.TotalValue - Gain18) < 1e-9);
        Assert.Contains("淘汰", elimStats[CalcAffixStatRow.ExtraDamageBonus].FormulaHint, StringComparison.Ordinal);
        Assert.Equal(0, baseStats[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 9);
    }

    [Fact]
    public void MultipleEliminationSources_MultiplyAsIndependentExtraBuckets()
    {
        BuildAffixList list = ListOf(
            ("核心天赋", "", "淘汰", "攻击击中时，淘汰生命值低于 18% 的敌人"),
            ("传奇词缀", "T1", "击中时淘汰", "击中时，淘汰生命低于 8% 的敌人"));

        var stats = AffixStatCalculator.Calculate(list, 0, 0, 0);
        double expected = (1 + Gain18 / 100.0) * (1 + (100.0 / 92.0 - 1.0));
        Assert.Equal(expected, stats[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 9);
    }

    [Fact]
    public void ComputeExtraDamageByElement_AppliesEliminationToAllFiveElements()
    {
        BuildAffixList withElimination = ListOf(("核心天赋", "", "淘汰", "攻击击中时，淘汰生命值低于 18% 的敌人"));
        AffixStatCalculator.ExtraDamageFilterResult result =
            AffixStatCalculator.ComputeExtraDamageByElement(withElimination, null);

        Assert.Equal(5, result.Factors.Count);
        Assert.All(result.Factors, f => Assert.Equal(1 + Gain18 / 100.0, f, 9));
        Assert.Contains(result.AllContributions, c => c.CustomLabel == EliminationCalculator.CustomLabel);
    }

    [Fact]
    public void CalculatorComputation_EndToEnd_DpsScalesByEliminationGain()
    {
        BuildState state = new();
        string templatePath = Path.Combine(FindRepoRoot(), "计算模板", "法系纠缠（T2）.json");
        Assert.Empty(BuildDataTransfer.ImportJson(state, File.ReadAllText(templatePath)).Warnings);

        BuildAffixList baseList = BuildAffixListBuilder.Build(state);
        BuildAffixList eliminationList = WithExtraGroup(baseList, "攻击击中时，淘汰生命值低于 18% 的敌人");
        string? activeId = state.Skills.GetSkill(isPassive: false, 0);
        Skill? activeSkill = activeId is null ? null : SkillDatabase.Default.Find(activeId);
        int activeLevel = state.Skills.GetSkillLevel(isPassive: false, 0);
        HeroTraitSnapshot? traits = HeroTraitSnapshot.Capture(state);
        BlessingSnapshot? blessings = BlessingSnapshot.Capture(state);

        CalculatorComputationResult baseline = CalculatorComputation.Compute(new CalculatorComputationInput(
            baseList, state.Level, state.EnemyLevel,
            state.Strength, state.Intelligence, state.Dexterity,
            activeId, 0, activeSkill, activeLevel, null,
            Blessings: blessings, HeroTraits: traits,
            IsStationary: state.IsStationary, IsNearEnemyCombat: state.IsNearEnemyCombat));
        CalculatorComputationResult withElimination = CalculatorComputation.Compute(new CalculatorComputationInput(
            eliminationList, state.Level, state.EnemyLevel,
            state.Strength, state.Intelligence, state.Dexterity,
            activeId, 0, activeSkill, activeLevel, null,
            Blessings: blessings, HeroTraits: traits,
            IsStationary: state.IsStationary, IsNearEnemyCombat: state.IsNearEnemyCombat));

        Assert.True(baseline.Dps is { HasSkill: true, TotalDps: > 0 });
        Assert.Equal(1 + Gain18 / 100.0,
            withElimination.Dps!.TotalDps / baseline.Dps!.TotalDps, 9);
        Assert.Equal(1 + Gain18 / 100.0,
            withElimination.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor
            / baseline.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 9);
    }

    private static string FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "AGENTS.md")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("未找到仓库根目录（AGENTS.md）。");
    }
}
