using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

public class SpellBurstCalculatorTests
{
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

    private static BuildAffixList WithExtraGroup(BuildAffixList baseList, params string[] texts)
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
                    Lines: texts
                        .Select(t => new BuildAffixLine("核心天赋", "", "法术迸发", t, IsEmpty: false))
                        .ToList()),
            }).ToList(),
        };

    [Fact]
    public void BaseCapsAreZero_AndNoBurstGainWithoutCapAffixes()
    {
        BuildAffixList list = ListOf(
            ("词缀", "T1", "充能速度", "+(100-130)% 法术迸发充能速度"),
            ("词缀", "T1", "专有增伤", "法术迸发释放的技能额外 +(140-146)% 击中伤害"));

        SpellBurstCalculator.SpellBurstResult burst = SpellBurstCalculator.Resolve(list, 5);

        Assert.Equal(0, burst.CapStacks);
        Assert.Equal(130, burst.ChargeSpeedPercent, 9);
        Assert.Equal(146, burst.ExtraDamagePercent, 9);
        Assert.Equal(2.46, burst.ExtraFactor, 9);
        Assert.Equal(0, burst.GainPercent, 9);
        Assert.Null(SpellBurstCalculator.BuildGainContribution(burst));
    }

    [Fact]
    public void UserExample_FiveTriggersSixStacks146Percent_Equals7380PercentExtraDamage()
    {
        BuildAffixList list = ListOf(
            ("传奇词缀", "T0", "法术迸发上限", "法术迸发上限 +6"),
            ("传奇词缀", "T0", "迸发伤害", "法术迸发释放的技能额外 +(140-146)% 击中伤害"));

        SpellBurstCalculator.SpellBurstResult burst = SpellBurstCalculator.Resolve(list, 5);

        Assert.Equal(6, burst.CapStacks);
        Assert.Equal(146, burst.ExtraDamagePercent, 9);
        Assert.Equal(2.46, burst.ExtraFactor, 9);
        Assert.Equal(5 * 6 * 2.46 * 100, burst.GainPercent, 9);
        Assert.Equal(7380, burst.GainPercent, 9);

        StatAffixContribution? gain = SpellBurstCalculator.BuildGainContribution(burst);
        Assert.NotNull(gain);
        Assert.Equal(StatAffixContributionKind.Extra, gain!.Kind);
        Assert.Equal(SpellBurstCalculator.CustomLabel, gain.CustomLabel);
        Assert.Equal(7380, gain.TotalValue, 9);
        Assert.Contains("每秒迸发触发 5 次 × 法术迸发上限 6 层", gain.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Resolve_ParsesCombinedSlashLinesAndVariousCapAndChargeSpeedTexts()
    {
        BuildAffixList list = ListOf(
            ("灯塔词缀", "T0", "灯塔上限", "[灯塔] 法术迸发上限 2 / 20% 法术迸发充能速度"),
            ("基础词条", "T1", "上限", "+1 法术迸发上限"),
            ("传奇词缀", "T0", "组合", "法术迸发上限 3 / 法术迸发释放的技能额外 40% 击中伤害"),
            ("天赋", "", "充能", "额外 +30% 法术迸发充能速度"),
            ("天赋", "", "减速", "额外 -33% 法术迸发充能速度"),
            ("追忆", "", "击中", "额外 -5% 法术迸发击中伤害"));

        SpellBurstCalculator.SpellBurstResult burst = SpellBurstCalculator.Resolve(list, 2);

        Assert.Equal(6, burst.CapStacks);
        Assert.Equal(20 + 30 - 33, burst.ChargeSpeedPercent, 9);
        Assert.Equal(40 - 5, burst.ExtraDamagePercent, 9);
        Assert.Equal(2 * 6 * 1.35 * 100, burst.GainPercent, 9);
    }

    [Fact]
    public void Resolve_ExcludesMinionConditionalHalvingAndPerChargeSpeedScaling()
    {
        BuildAffixList list = ListOf(
            ("传奇词缀", "T0", "召唤物上限", "被辅助技能召唤的召唤物的法术迸发上限 +1"),
            ("传奇词缀", "T0", "哨卫", "放置的哨卫额外 -20% 法术迸发充能速度，法术迸发释放的技能额外 +(145-155)% 击中伤害"),
            ("传奇词缀", "T0", "召唤物充能", "最近每使用 1 次引导技能，+20% 召唤物 法术迸发充能速度，上限 300%"),
            ("天命", "", "条件上限", "移动速度不高于基础值的 200% 时，法术迸发上限 +1"),
            ("天命", "", "减半", "法术迸发上限减半"),
            ("天命", "", "增益", "额外 +30% 法术迸发充能速度 / 消耗法术迸发时，失去 1 层聚能祝福"),
            ("传奇词缀", "T0", "按充能缩放", "每 +(30-40)% 法术迸发充能速度，法术迸发释放的技能额外 +(25-30)% 击中伤害，最多 +180%"),
            ("辅助技能", "", "下1次", "释放被辅助技能后，下 1 次激活法术迸发时，法术迸发释放的技能额外 +10% 击中伤害"));

        SpellBurstCalculator.SpellBurstResult burst = SpellBurstCalculator.Resolve(list, 5);

        Assert.Equal(0, burst.CapStacks);
        Assert.Equal(30, burst.ChargeSpeedPercent, 9);
        Assert.Equal(0, burst.ExtraDamagePercent, 9);
        Assert.Equal(0, burst.GainPercent, 9);
    }

    [Fact]
    public void Resolve_ScalesByTalentPointsAndBlessingStacks()
    {
        BuildAffixList list = ListOf(
            ("小型天赋", "3/3 点", "上限", "每有 1 层聚能祝福，法术迸发上限 +1"),
            ("小型天赋", "2/2 点", "专有增伤", "每有 1 层聚能祝福，法术迸发释放的技能额外 +10% 击中伤害"),
            ("小型天赋", "2/2 点", "充能", "每有 1 层聚能祝福，+20% 法术迸发充能速度"));
        BlessingSnapshot blessings = new(true, 2, false, 0, false, 0);

        SpellBurstCalculator.SpellBurstResult burst = SpellBurstCalculator.Resolve(list, 1, blessings);

        Assert.Equal(6, burst.CapStacks); // 1 × 3 点 × 2 层
        Assert.Equal(40, burst.ExtraDamagePercent, 9); // 10 × 2 点 × 2 层
        Assert.Equal(80, burst.ChargeSpeedPercent, 9); // 20 × 2 点 × 2 层
        Assert.Equal(6 * 1.4 * 100, burst.GainPercent, 9);
    }

    [Fact]
    public void AffixStatCalculator_DoesNotInjectBurstGainIntoExtraDamageBonus()
    {
        // 2027-01-01 技能模式口径：旧「任何技能都计入法术迸发理论收益」逻辑已删除；
        // 迸发收益只在法术技能「迸发」模式下计入 DPS 的元素额外乘区（层数 × 专有乘区）。
        BuildAffixList list = ListOf(
            ("传奇词缀", "T0", "上限", "法术迸发上限 +6"),
            ("传奇词缀", "T0", "专有增伤", "法术迸发释放的技能额外 +(140-146)% 击中伤害"),
            ("词缀", "T1", "充能", "+100% 法术迸发充能速度"));

        var stats = AffixStatCalculator.Calculate(list, 0, 0, 0, spellBurstTriggersPerSecond: 5);

        Assert.Equal(0, stats[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 9);
        Assert.Equal(1.0, stats[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 9);
        Assert.DoesNotContain(stats[CalcAffixStatRow.ExtraDamageBonus].Contributions,
            c => c.CustomLabel == SpellBurstCalculator.CustomLabel);
        Assert.DoesNotContain("法术迸发", stats[CalcAffixStatRow.ExtraDamageBonus].FormulaHint, StringComparison.Ordinal);

        // 充能速度行仅展示合计，不参与伤害计算（由 CalculatorComputation 合并进结果）
        StatAffixResult chargeRow = SpellBurstCalculator.BuildChargeSpeedRow(
            SpellBurstCalculator.Resolve(list, 5));
        Assert.Equal("法术迸发充能速度", chargeRow.Name);
        Assert.Equal(100, chargeRow.ResultValue, 9);
        Assert.Contains("不参与伤害计算", chargeRow.FormulaHint, StringComparison.Ordinal);
        Assert.Contains(chargeRow.Contributions, c => c.Text.Contains("+100% 法术迸发充能速度", StringComparison.Ordinal));
    }

    [Fact]
    public void ComputeExtraDamageByElement_DoesNotApplyBurstGain()
    {
        // 旧逻辑（全局迸发理论收益）已删除：元素额外乘区不再包含迸发收益
        BuildAffixList list = ListOf(
            ("传奇词缀", "T0", "上限", "法术迸发上限 +6"),
            ("传奇词缀", "T0", "专有增伤", "法术迸发释放的技能额外 +(140-146)% 击中伤害"));

        AffixStatCalculator.ExtraDamageFilterResult result =
            AffixStatCalculator.ComputeExtraDamageByElement(list, null, spellBurstTriggersPerSecond: 5);

        Assert.Equal(5, result.Factors.Count);
        Assert.All(result.Factors, f => Assert.Equal(1.0, f, 9));
        Assert.DoesNotContain(result.AllContributions, c => c.CustomLabel == SpellBurstCalculator.CustomLabel);
    }

    [Fact]
    public void ChargeSpeedOnly_AffectsNeitherExtraDamageNorDps()
    {
        BuildAffixList baseline = ListOf(("词缀", "T1", "基础", "+10% 伤害"));
        BuildAffixList chargeOnly = ListOf(
            ("词缀", "T1", "基础", "+10% 伤害"),
            ("词缀", "T1", "充能", "+250% 法术迸发充能速度"));

        AffixStatCalculator.ExtraDamageFilterResult baseExtra = AffixStatCalculator.ComputeExtraDamageByElement(baseline, null, spellBurstTriggersPerSecond: 5);
        AffixStatCalculator.ExtraDamageFilterResult chargeExtra = AffixStatCalculator.ComputeExtraDamageByElement(chargeOnly, null, spellBurstTriggersPerSecond: 5);
        Assert.Equal(baseExtra.Factors, chargeExtra.Factors);

        var baseStats = AffixStatCalculator.Calculate(baseline, 0, 0, 0, spellBurstTriggersPerSecond: 5);
        var chargeStats = AffixStatCalculator.Calculate(chargeOnly, 0, 0, 0, spellBurstTriggersPerSecond: 5);
        Assert.Equal(baseStats[CalcAffixStatRow.ExtraDamageBonus].ResultValue,
            chargeStats[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 9);
        Assert.Equal(250, SpellBurstCalculator.BuildChargeSpeedRow(
            SpellBurstCalculator.Resolve(chargeOnly, 5)).ResultValue, 9);
    }

    [Fact]
    public void CalculatorComputation_BurstMode_UsesTriggerRateAndBurstExtraFactor()
    {
        BuildState state = new();
        string templatePath = Path.Combine(FindRepoRoot(), "计算模板", "法系纠缠（T2）.json");
        Assert.Empty(BuildDataTransfer.ImportJson(state, File.ReadAllText(templatePath)).Warnings);

        BuildAffixList baseList = BuildAffixListBuilder.Build(state);
        BuildAffixList burstList = WithExtraGroup(baseList,
            "法术迸发上限 +6",
            "法术迸发释放的技能额外 +(140-146)% 击中伤害");
        string? activeId = state.Skills.GetSkill(isPassive: false, 0);
        Skill? activeSkill = activeId is null ? null : SkillDatabase.Default.Find(activeId);
        int activeLevel = state.Skills.GetSkillLevel(isPassive: false, 0);
        HeroTraitSnapshot? traits = HeroTraitSnapshot.Capture(state);
        BlessingSnapshot? blessings = BlessingSnapshot.Capture(state);

        CalculatorComputationInput common = new(
            baseList, state.Level, state.EnemyLevel,
            state.Strength, state.Intelligence, state.Dexterity,
            activeId, 0, activeSkill, activeLevel, null,
            Blessings: blessings, HeroTraits: traits,
            IsStationary: state.IsStationary, IsNearEnemyCombat: state.IsNearEnemyCombat,
            SpellBurstTriggersPerSecond: 5);
        CalculatorComputationResult baseline = CalculatorComputation.Compute(common);
        // 普通模式（默认）：迸发上限 / 专有增伤不再按旧理论收益计入伤害（旧逻辑已删除）
        CalculatorComputationResult normalWithBurstAffixes = CalculatorComputation.Compute(common with { AffixList = burstList });
        Assert.True(baseline.Dps is { HasSkill: true, TotalDps: > 0 });
        Assert.Equal(baseline.Dps!.TotalDps, normalWithBurstAffixes.Dps!.TotalDps, 8);

        // 法术·迸发模式：速度改用配置页「每秒迸发触发次数」5，元素额外乘区 × 层数 6 × 专有乘区 2.46 = ×14.76
        CalculatorComputationResult burst = CalculatorComputation.Compute(common with
        {
            AffixList = burstList,
            SpellSkillMode = SpellSkillMode.Burst,
        });
        Assert.True(burst.Dps is { HasSkill: true, TotalDps: > 0 });
        Assert.Equal("迸发频率", burst.Dps!.SpeedKind);
        Assert.Equal(5, burst.Dps.Speed, 9);
        const double burstFactor = 6 * 2.46;
        double expectedRatio = burstFactor * 5.0 / normalWithBurstAffixes.Dps.Speed;
        Assert.Equal(expectedRatio, burst.Dps.TotalDps / normalWithBurstAffixes.Dps.TotalDps, 8);

        DpsElementResult burstCold = Assert.Single(burst.Dps.Elements, e => e.HasValue);
        Assert.Contains(burstCold.ExtraContributions,
            c => c.CustomLabel == "法术迸发" && Math.Abs(c.TotalValue - (burstFactor - 1.0) * 100.0) < 1e-6);
        Assert.Single(burst.Dps.SpeedContributions);
        Assert.Equal("迸发频率", burst.Dps.SpeedContributions[0].CustomLabel);
        Assert.True(burst.StatResults.ContainsKey(CalcAffixStatRow.SpellBurstChargeSpeed));
    }

    [Fact]
    public void BuildState_ClampsSpellBurstTriggersPerSecondAndNotifiesConfiguration()
    {
        BuildState state = new();
        Assert.Equal(GameConstants.DefaultSpellBurstTriggersPerSecond, state.SpellBurstTriggersPerSecond);
        Assert.Equal(0.5, state.SpellBurstTriggersPerSecond, 9);

        var events = new List<string?>();
        state.PropertyChanged += (_, e) => events.Add(e.PropertyName);

        state.SpellBurstTriggersPerSecond = 5;
        Assert.Equal(5, state.SpellBurstTriggersPerSecond, 9);
        Assert.Contains(BuildState.ConfigurationPropertyName, events);

        state.SpellBurstTriggersPerSecond = 0.1;
        Assert.Equal(0.5, state.SpellBurstTriggersPerSecond, 9);
        state.SpellBurstTriggersPerSecond = 40;
        Assert.Equal(30, state.SpellBurstTriggersPerSecond, 9);
        state.SpellBurstTriggersPerSecond = double.NaN;
        Assert.Equal(GameConstants.DefaultSpellBurstTriggersPerSecond, state.SpellBurstTriggersPerSecond, 9);
    }

    [Fact]
    public void BuildDataTransfer_RoundTripsSpellBurstTriggersPerSecond()
    {
        BuildState source = new() { SpellBurstTriggersPerSecond = 12.5 };
        string json = BuildDataTransfer.Serialize(source);
        BuildState restored = new();
        Assert.Empty(BuildDataTransfer.ImportJson(restored, json).Warnings);
        Assert.Equal(12.5, restored.SpellBurstTriggersPerSecond, 9);

        BuildState legacy = new();
        BuildDataSnapshot snapshot = BuildDataTransfer.Parse(json);
        snapshot.Configuration!.SpellBurstTriggersPerSecond = null;
        Assert.Empty(BuildDataTransfer.Import(legacy, snapshot).Warnings);
        Assert.Equal(GameConstants.DefaultSpellBurstTriggersPerSecond, legacy.SpellBurstTriggersPerSecond, 9);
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
