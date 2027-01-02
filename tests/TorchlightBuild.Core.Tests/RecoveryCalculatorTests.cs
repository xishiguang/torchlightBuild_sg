using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

public class RecoveryCalculatorTests
{
    private static BuildAffixList ListOf(params (string Slot, string Badge, string Name, string Text)[] lines)
    {
        var group = new BuildAffixGroup(
            SourceTab: "装备",
            SourceBadge: "胸甲",
            ItemTitle: "胸甲 · 测试胸甲",
            ItemSubtitle: "",
            AccentHex: "#FFFFFF",
            Lines: lines
                .Select(l => new BuildAffixLine(l.Slot, l.Badge, l.Name, l.Text, IsEmpty: false))
                .ToList());
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, group.AffixCount, 0);
    }

    private static BuildAffixList TalentListOf(params (string Slot, string Badge, string Name, string Text)[] lines)
    {
        var group = new BuildAffixGroup(
            SourceTab: "天赋",
            SourceBadge: "天赋板 1",
            ItemTitle: "天赋板 1 · 巨力之神",
            ItemSubtitle: "",
            AccentHex: "#B38CFF",
            Lines: lines
                .Select(l => new BuildAffixLine(l.Slot, l.Badge, l.Name, l.Text, IsEmpty: false))
                .ToList());
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, group.AffixCount, 0);
    }

    [Fact]
    public void EmptyAffixes_UseGameBaseValues()
    {
        RecoveryCalculationResult r = RecoveryCalculator.Calculate(BuildAffixList.Empty, 1000, 500, 400);

        Assert.Equal(0, r.LifeRegenPerSecond.ResultValue, 6);
        // 7 + 1.75% × 500 = 15.75
        Assert.Equal(15.75, r.ManaRegenPerSecond.ResultValue, 6);
        // 20% × 400 = 80
        Assert.Equal(80, r.ShieldRegenPerSecond.ResultValue, 6);
        Assert.Equal(0, r.LifeRegainPercent, 6);
        Assert.Equal(0.5, r.LifeRegainIntervalSeconds, 6);
        Assert.Equal(0, r.ShieldRegainPercent, 6);
        Assert.Equal(0.5, r.ShieldRegainIntervalSeconds, 6);
        Assert.Equal(3, r.ToRowMap().Count);
    }

    [Fact]
    public void NaturalRegen_FlatPercentAuraAndTalentPoints()
    {
        BuildAffixList list = ListOf(
            ("后缀 1", "T0+", "每秒自然回复", "每秒自然回复 (100-120) 生命"),
            ("后缀 2", "T0+", "每秒百分比回复", "每秒自然回复 10% 生命"),
            ("光环", "", "生命光环", "激活光环，自身和一定范围内的所有友军获得增益： / +109 生命每秒自然回复"),
            ("前缀 1", "T1", "魔力回复", "每秒自然回复 4 魔力"),
            ("前缀 2", "T1", "魔力百分比回复", "每秒自然回复 0.6% 魔力"),
            ("前缀 3", "T1", "魔力速度", "+20% 魔力自然回复速度"));
        BuildAffixList talents = TalentListOf(
            ("小型天赋", "3/3 点", "小型天赋", "每秒自然回复 0.75% 生命"));
        RecoveryCalculationResult r = RecoveryCalculator.Calculate(list, 1000, 500, 400);
        // 生命：120 + 10% × 1000 + 109 = 329
        Assert.Equal(329, r.LifeRegenPerSecond.ResultValue, 6);
        // 魔力：(7 + 1.75%×500 + 4 + 0.6%×500) × (1 + 20%) = (7 + 8.75 + 4 + 3) × 1.2 = 27.3
        Assert.Equal(27.3, r.ManaRegenPerSecond.ResultValue, 6);

        RecoveryCalculationResult withTalent = RecoveryCalculator.Calculate(talents, 1000, 500, 400);
        // 3/3 点：0.75% × 3 × 1000 = 22.5
        Assert.Equal(22.5, withTalent.LifeRegenPerSecond.ResultValue, 6);
    }

    [Fact]
    public void ConditionalAndMinionRegen_AreIgnored_ExceptBlessingConditions()
    {
        BuildAffixList list = ListOf(
            ("召唤", "", "召唤物", "召唤物每秒自然回复 3% 生命"),
            ("移动", "", "移动时", "移动时，每秒自然回复 1% 生命"),
            ("持续", "", "受击", "受到持续伤害时，每秒自然回复 12% 生命"),
            ("魔灵", "", "魔灵", "魔灵重聚时，每秒自然回复 20% 生命"),
            ("条件", "", "爆发", "击败处于至少三种控制类状态下的敌人时，每秒自然回复 15% 最大生命和最大魔力，持续 4 秒"),
            ("祝福", "", "聚能", "拥有聚能祝福时，每秒自然回复 0.4% 魔力"),
            ("坚韧", "", "坚韧", "每有 1 层坚韧祝福，每秒自然回复 25 生命"));
        RecoveryCalculationResult withoutBlessings = RecoveryCalculator.Calculate(list, 1000, 500, 0);
        Assert.Equal(0, withoutBlessings.LifeRegenPerSecond.ResultValue, 6);
        Assert.Equal(15.75, withoutBlessings.ManaRegenPerSecond.ResultValue, 6);

        BlessingSnapshot blessings = new(true, 5, true, 4, true, 4);
        RecoveryCalculationResult withBlessings = RecoveryCalculator.Calculate(list, 1000, 500, 0, blessings);
        // 坚韧 4 层 × 25 = 100 生命/秒；聚能祝福开启：0.4% × 500 = 2 魔力/秒
        Assert.Equal(100, withBlessings.LifeRegenPerSecond.ResultValue, 6);
        Assert.Equal(17.75, withBlessings.ManaRegenPerSecond.ResultValue, 6);
    }

    [Fact]
    public void Regain_CapsAt30Percent_UsesConfigurableLostLifePercent_AndDefaultOrModifiedInterval()
    {
        BuildAffixList overCap = ListOf(
            ("后缀 1", "T0+", "生命返还", "+(23-25)% 生命返还"),
            ("后缀 2", "T0+", "生命返还", "+25% 生命返还"),
            ("基础", "", "返还", "+8% 生命返还与护盾返还"));
        RecoveryCalculationResult r1 = RecoveryCalculator.Calculate(overCap, 1000, 500, 400);
        Assert.Equal(30, r1.LifeRegainPercent, 6);
        Assert.Equal(8, r1.ShieldRegainPercent, 6);
        // 默认已损失生命 50%：30% × 1000 × 50% × (1 / 0.5) = 300
        Assert.Equal(300, r1.LifeRegenPerSecond.ResultValue, 6);
        // 20% × 400 基础护盾充能 + 8% × 400 × 80% × (1 / 0.5) = 80 + 51.2 = 131.2
        Assert.Equal(80 + 51.2, r1.ShieldRegenPerSecond.ResultValue, 6);
        // 手动调整「已损失生命百分比」为 80%：30% × 1000 × 80% × (1 / 0.5) = 480
        RecoveryCalculationResult r1Lost80 = RecoveryCalculator.Calculate(overCap, 1000, 500, 400, lostLifePercent: 80);
        Assert.Equal(480, r1Lost80.LifeRegenPerSecond.ResultValue, 6);
        Assert.Equal(r1.ShieldRegenPerSecond.ResultValue, r1Lost80.ShieldRegenPerSecond.ResultValue, 6);

        BuildAffixList withInterval = ListOf(
            ("后缀 1", "T0+", "生命返还", "+25% 生命返还"),
            ("核心", "", "脱胎换骨", "50% 生命返还与护盾返还转换为持续回复 / 额外 -50% 返还间隔"),
            ("传奇", "", "魔导师", "额外 -8% 护盾返还间隔 / +7% 护盾返还"));
        RecoveryCalculationResult r2 = RecoveryCalculator.Calculate(withInterval, 1000, 500, 400);
        Assert.Equal(0.25, r2.LifeRegainIntervalSeconds, 6);
        // 通用「额外 -50% 返还间隔」对生命与护盾同时生效；「额外 -8% 护盾返还间隔」再乘 0.92 → 0.5 × 0.5 × 0.92 = 0.23
        Assert.Equal(0.23, r2.ShieldRegainIntervalSeconds, 6);
        // 25% × 1000 × 0.5 / 0.25 = 500
        Assert.Equal(500, r2.LifeRegenPerSecond.ResultValue, 6);
        // 20% × 400 + 7% × 400 × 0.8 / 0.23
        Assert.Equal(80 + 7.0 / 100.0 * 400 * 0.8 / 0.23, r2.ShieldRegenPerSecond.ResultValue, 6);
    }

    [Fact]
    public void LostLifePercent_DefaultsTo50_Clamps0To100_AndRoundTripsThroughBuildData()
    {
        var state = new BuildState();
        Assert.Equal(GameConstants.DefaultLostLifePercent, state.LostLifePercent);
        Assert.Equal(50, state.LostLifePercent);

        state.LostLifePercent = 80;
        Assert.Equal(80, state.LostLifePercent);
        string json = BuildDataTransfer.Serialize(state);
        var restored = new BuildState { LostLifePercent = 12 };
        BuildDataTransfer.ImportJson(restored, json);
        Assert.Equal(80, restored.LostLifePercent);

        state.LostLifePercent = 130;
        Assert.Equal(100, state.LostLifePercent);
        state.LostLifePercent = -10;
        Assert.Equal(0, state.LostLifePercent);
        state.LostLifePercent = double.NaN;
        Assert.Equal(GameConstants.DefaultLostLifePercent, state.LostLifePercent);
    }

    [Fact]
    public void ShieldChargeSpeed_ExtraAndChargeInterval_MultiplyBaseRecharge()
    {
        BuildAffixList list = ListOf(
            ("前缀 1", "T0+", "护盾充能速度", "+30% 护盾充能速度"),
            ("后缀 1", "T0+", "护盾充能间隔", "额外 -10% 护盾充能间隔"));
        RecoveryCalculationResult r = RecoveryCalculator.Calculate(list, 1000, 500, 400);

        // 20% × 400 × 1.3 ÷ 0.9 ≈ 115.555556
        Assert.Equal(80 * 1.3 / 0.9, r.ShieldRegenPerSecond.ResultValue, 6);
        Assert.Equal(30, r.ShieldChargeSpeedPercent, 6);
    }

    [Fact]
    public void ElixirSkills_ConvertDurationToPerSecond_WithSageEffectBonus()
    {
        var skills = new[]
        {
            new ElixirRegenSkillSnapshot(
                "Compound_Tonic", "复合药水", 20,
                "释放该技能获得回复：\n在 2 秒内回复 48.5% 最大生命\n在 2 秒内回复 732 魔力\n该技能的回复效果和时间也受灵药效果和时间影响"),
        };

        RecoveryCalculationResult plain = RecoveryCalculator.Calculate(
            BuildAffixList.Empty, 1000, 500, 0, elixirSkills: skills);
        // 48.5% × 1000 ÷ 2 = 242.5；732 ÷ 2 = 366；再加角色基础魔力 15.75
        Assert.Equal(242.5, plain.LifeRegenPerSecond.ResultValue, 6);
        Assert.Equal(366 + 15.75, plain.ManaRegenPerSecond.ResultValue, 6);

        HeroTraitSnapshot sage = new("英雄特性 · 药香师", Array.Empty<ActiveHeroTrait>(), 0, false, 0)
        {
            HeroId = SageTraitCalculator.HeroId,
            Sage = SageTraitSnapshot.NotApplicable with { ExtraElixirEffectBonusPercent = 12 },
        };
        RecoveryCalculationResult boosted = RecoveryCalculator.Calculate(
            BuildAffixList.Empty, 1000, 500, 0, heroTraits: sage, elixirSkills: skills);
        Assert.Equal(242.5 * 1.12, boosted.LifeRegenPerSecond.ResultValue, 6);
        Assert.Equal(366 * 1.12 + 15.75, boosted.ManaRegenPerSecond.ResultValue, 6);
        Assert.Contains(boosted.LifeRegenPerSecond.Contributions, c => c.CustomLabel == "灵药技能/秒");
    }

    [Fact]
    public void StandardTemplate_ComputesThreeSurvivalRows()
    {
        string repoRoot = FindRepoRoot();
        string templatePath = Path.Combine(repoRoot, "计算模板", "法系纠缠（T2）.json");
        Assert.True(File.Exists(templatePath), $"模板文件应存在于仓库：{templatePath}");

        BuildState state = new();
        BuildImportSummary summary = BuildDataTransfer.ImportJson(state, File.ReadAllText(templatePath));
        Assert.Empty(summary.Warnings);

        BuildAffixList list = BuildAffixListBuilder.Build(state);
        HeroTraitSnapshot? traits = HeroTraitSnapshot.Capture(state);
        BlessingSnapshot? blessings = BlessingSnapshot.Capture(state);
        RecoveryCalculationResult r = RecoveryCalculator.Calculate(
            list,
            LifeCalculator.Calculate(state.Level, list).RoundedMaxLife,
            ManaCalculator.Calculate(state.Level, list).RoundedMaxMana,
            ShieldCalculator.Calculate(state.Level, list).RoundedMaxShield,
            blessings,
            HeroTraitEffectBuilder.Build(traits, BlessingSegmentEvaluator.ComputeCaps(list), blessings),
            traits);

        // 模板默认聚能祝福已勾选，含「拥有聚能祝福时，每秒自然回复 0.4% 魔力」
        Assert.True(r.ManaRegenPerSecond.ResultValue > 0);
        Assert.Contains(r.ManaRegenPerSecond.Contributions, c => c.Text.Contains("拥有聚能祝福时", StringComparison.Ordinal));
        Assert.True(double.IsFinite(r.LifeRegenPerSecond.ResultValue));
        Assert.True(double.IsFinite(r.ShieldRegenPerSecond.ResultValue));
        Assert.Equal(CalcAffixStatRow.LifeRegenPerSecond, r.LifeRegenPerSecond.Row);
        Assert.Equal(CalcAffixStatRow.ManaRegenPerSecond, r.ManaRegenPerSecond.Row);
        Assert.Equal(CalcAffixStatRow.ShieldRegenPerSecond, r.ShieldRegenPerSecond.Row);
    }

    [Fact]
    public void CalculatorComputation_MergesThreeRecoveryRowsIntoStatResults()
    {
        string templatePath = Path.Combine(FindRepoRoot(), "计算模板", "法系纠缠（T2）.json");
        BuildState state = new();
        Assert.Empty(BuildDataTransfer.ImportJson(state, File.ReadAllText(templatePath)).Warnings);

        BuildAffixList list = BuildAffixListBuilder.Build(state);
        HeroTraitSnapshot? traits = HeroTraitSnapshot.Capture(state);
        BlessingSnapshot? blessings = BlessingSnapshot.Capture(state);
        string? activeId = state.Skills.GetSkill(isPassive: false, 0);
        Skill? activeSkill = activeId is null ? null : SkillDatabase.Default.Find(activeId);
        int activeLevel = state.Skills.GetSkillLevel(isPassive: false, 0);

        var elixirSkills = new List<ElixirRegenSkillSnapshot>();
        for (int row = 0; row < SkillLoadout.ActiveRowCount; row++)
        {
            string? id = state.Skills.GetSkill(isPassive: false, row);
            if (id is null) continue;
            if (SkillDatabase.Default.Find(id) is { } skill
                && skill.HasTag(SageTraitCalculator.ElixirTag)
                && skill.HasTag("回复"))
            {
                int level = state.Skills.GetSkillLevel(isPassive: false, row);
                elixirSkills.Add(new ElixirRegenSkillSnapshot(skill.Id, skill.Name, level, skill.TextAt(level)));
            }
        }

        CalculatorComputationResult computed = CalculatorComputation.Compute(new CalculatorComputationInput(
            list, state.Level, state.EnemyLevel,
            state.Strength, state.Intelligence, state.Dexterity,
            activeId, 0, activeSkill, activeLevel, null,
            Blessings: blessings, HeroTraits: traits,
            IsStationary: state.IsStationary, IsNearEnemyCombat: state.IsNearEnemyCombat,
            ElixirSkills: elixirSkills));

        Assert.True(computed.StatResults.ContainsKey(CalcAffixStatRow.LifeRegenPerSecond));
        Assert.True(computed.StatResults.ContainsKey(CalcAffixStatRow.ManaRegenPerSecond));
        Assert.True(computed.StatResults.ContainsKey(CalcAffixStatRow.ShieldRegenPerSecond));

        RecoveryCalculationResult expected = RecoveryCalculator.Calculate(
            list, computed.Life.RoundedMaxLife, computed.Mana.RoundedMaxMana, computed.Shield.RoundedMaxShield,
            blessings, HeroTraitEffectBuilder.Build(traits, BlessingSegmentEvaluator.ComputeCaps(list), blessings),
            traits, elixirSkills);
        Assert.Equal("生命回复", computed.StatResults[CalcAffixStatRow.LifeRegenPerSecond].Name);
        Assert.Equal("魔力回复", computed.StatResults[CalcAffixStatRow.ManaRegenPerSecond].Name);
        Assert.Equal("护盾回复", computed.StatResults[CalcAffixStatRow.ShieldRegenPerSecond].Name);
        // 标准模板基线（命 1959 / 魔 510 / 盾 6289）：仅聚能祝福 0.4% 魔力自然回复与 20% 基础护盾充能生效
        Assert.Equal(0, computed.StatResults[CalcAffixStatRow.LifeRegenPerSecond].ResultValue, 6);
        Assert.Equal(17.965, computed.StatResults[CalcAffixStatRow.ManaRegenPerSecond].ResultValue, 6);
        Assert.Equal(1257.8, computed.StatResults[CalcAffixStatRow.ShieldRegenPerSecond].ResultValue, 6);
        Assert.Equal(expected.LifeRegenPerSecond.ResultValue, computed.StatResults[CalcAffixStatRow.LifeRegenPerSecond].ResultValue, 6);
        Assert.Equal(expected.ManaRegenPerSecond.ResultValue, computed.StatResults[CalcAffixStatRow.ManaRegenPerSecond].ResultValue, 6);
        Assert.Equal(expected.ShieldRegenPerSecond.ResultValue, computed.StatResults[CalcAffixStatRow.ShieldRegenPerSecond].ResultValue, 6);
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
