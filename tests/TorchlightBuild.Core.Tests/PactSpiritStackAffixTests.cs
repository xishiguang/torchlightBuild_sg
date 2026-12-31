using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.PactSpirits;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 契灵词缀中的状态层数默认按最大层数结算：
/// 「最多叠加 N 层 / 上限 N 次」按 N 层放大；「最多 +X% / 最多额外 +X%」直接取封顶总值；
/// 「每拥有 1 层 X」按 X 最大层数（基础最大层数 + 同组「+N X层数上限」）放大；
/// 「拥有 X 时 / X 层数达到上限时」条件视为成立；展示原文保持不变。
/// </summary>
public class PactSpiritStackAffixTests
{
    private static readonly PactSpiritDatabase Db = PactSpiritDatabase.Default;
    private static readonly Skill FireSpell = SkillDatabase.Default.Find("Ring_of_Ice")!; // 法术 / 冰冷，含元素标签

    private static BuildState StateWithSpirit(string id, int slot = 0, int level = PactSpiritLevelRules.DefaultLevel)
    {
        var state = new BuildState();
        Assert.True(state.PactSpiritLoadout.SetBattle(slot, Db.Find(id)!, level));
        return state;
    }

    private static void AssertNormalized(BuildAffixLine line, string expectedCalc)
    {
        Assert.NotNull(line.CalculationText);
        Assert.Equal(expectedCalc, line.CalculationText);
        Assert.NotEqual(expectedCalc, line.Text);
    }

    [Fact]
    public void Normalizer_Defaults_Status_Stacks_To_Max_Stacks()
    {
        var lines = new List<BuildAffixLine>
        {
            new("外环", "", "测试", "最多叠加", false),
            new("外环", "", "测试", "最近每造成1次收割，+7% 收割时间，最多叠加 4 层", false),
            new("外环", "", "测试", "最近每次使用元素伤害击中敌人， +3% 元素抗性穿透，最多叠加4层", false),
            new("外环", "", "测试", "周围有劲敌时，每秒+10% 移动速度，最多叠加 +3层", false),
            new("外环", "", "测试", "敌人身上每有1种异常状态，+4% 暴击伤害，最多 +8%", false),
            new("外环", "", "测试", "敌人身上每有1种异常状态，+70 法术暴击值，最多 +140", false),
            new("外环", "", "测试", "周围有劲敌时，每秒 +8% 额外施法速度，最多 +24%", false),
            new("外环", "", "测试", "魔灵每有 20 点生长值，额外 +1% 伤害，最多额外 +10%", false),
            new("外环", "", "测试", "最近每释放一次灵药技能，1.5% 灵药技能效果，上限 12 次", false),
            new("外环", "", "测试", "+2 女武神颂层数上限", false),
            new("外环", "", "测试", "每拥有 1 层女武神颂，+8% 元素伤害", false),
            new("外环", "", "测试", "女武神颂层数达到上限时，+10% 元素抗性穿透", false),
            new("外环", "", "测试", "+3 忏悔层数上限", false),
            new("外环", "", "测试", "每拥有 1 层忏悔，+3% 腐蚀抗性", false),
            new("外环", "", "测试", "拥有镜影时，额外 +8% 地面技能伤害", false),
            new("外环", "", "测试", "引导层数达到上限时，引导技能额外 +12% 伤害，持续 4 秒", false),
            new("外环", "", "测试", "聚气，在自身和结契者周围各形成一个冰狱，每秒对于冰狱中处于冰结状态下的敌人施加减益，使其额外 +13% 受到的冰冷伤害，最多叠加4层，持续6秒。", false),
        };
        lines[0] = new BuildAffixLine("外环", "", "测试", "普通常驻词缀", false);

        List<BuildAffixLine> applied = PactSpiritAffixTextNormalizer.Apply(lines);

        AssertNormalized(applied[1], "+28% 收割时间");
        AssertNormalized(applied[2], "+12% 元素抗性穿透");
        AssertNormalized(applied[3], "每秒+30% 移动速度");
        AssertNormalized(applied[4], "+8% 暴击伤害");
        AssertNormalized(applied[5], "+140 法术暴击值");
        AssertNormalized(applied[6], "每秒 +24% 额外施法速度");
        AssertNormalized(applied[7], "额外 +10% 伤害");
        AssertNormalized(applied[8], "18% 灵药技能效果");
        // 最大层数 = 基础 4 层 + 「+2 女武神颂层数上限」 = 6 层 → 8% × 6 = 48%
        AssertNormalized(applied[10], "+48% 元素伤害");
        Assert.Equal("女武神颂层数达到上限时，+10% 元素抗性穿透", applied[11].Text);
        Assert.Equal("+10% 元素抗性穿透", applied[11].CalculationText);
        // 最大层数 = 基础 4 层 + 「+3 忏悔层数上限」 = 7 层 → 3% × 7 = 21%
        AssertNormalized(applied[13], "+21% 腐蚀抗性");
        AssertNormalized(applied[14], "额外 +8% 地面技能伤害");
        AssertNormalized(applied[15], "额外 +12% 引导技能伤害");
        AssertNormalized(applied[16], "使其额外 +52% 受到的冰冷伤害，持续6秒。");
        Assert.Null(applied[0].CalculationText);
    }

    [Fact]
    public void Capturing_Starcatcher_Counts_Max_Layers_For_Cast_And_Move_Speed()
    {
        BuildState state = StateWithSpirit("Starcatcher");
        BuildAffixList list = BuildAffixListBuilder.Build(state);
        BuildAffixGroup group = list.Groups.Single(g => g.SourceTab == "契灵");

        BuildAffixLine castLine = group.Lines.Single(l => l.Text.Contains("额外施法速度", StringComparison.Ordinal));
        Assert.Equal("周围有劲敌时，每秒 +8% 额外施法速度，最多 +24%", castLine.Text);
        Assert.Equal("每秒 +24% 额外施法速度", castLine.CalculationText);

        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats = AffixStatCalculator.Calculate(state, list);
        Assert.Equal(24, stats[CalcAffixStatRow.ExtraCastSpeedBonus].Contributions.Where(c => c.SourceTab == "契灵").Sum(c => c.TotalValue), 6);
        // 移动速度：每秒 +4% × 满 3 层 = 12%，每秒 +10% × 满 3 层 = 30% → 合计 +42%
        Assert.Equal(42, stats[CalcAffixStatRow.MoveSpeed].Contributions.Where(c => c.SourceTab == "契灵").Sum(c => c.TotalValue), 6);
        Assert.Equal(6.5 * 1.42, stats[CalcAffixStatRow.MoveSpeed].ResultValue, 6);
    }

    [Fact]
    public void Dreamweaver_Penetration_Uses_Max_Stacks()
    {
        BuildState state = StateWithSpirit("Dreamweaver");
        BuildAffixList list = BuildAffixListBuilder.Build(state);
        MonsterMitigationResult mitigation = MonsterMitigationCalculator.Calculate(
            list, GameConstants.DefaultMonsterArmor, GameConstants.DefaultMonsterResistancePercent);

        double[] spiritPen = mitigation.ResistancePenetrationContributions[BasicFlatElements.Cold]
            .Where(c => c.SourceTab == "契灵" && c.Text.Contains("最多叠加", StringComparison.Ordinal))
            .Select(c => c.TotalValue)
            .OrderBy(v => v)
            .ToArray();
        // 外层 1.2% × 满 4 层 = 4.8%；升阶 +3% × 满 4 层 = 12%
        Assert.Equal(new[] { 4.8, 12.0 }, spiritPen);
    }

    [Fact]
    public void Valkyries_And_Portrait_Use_Max_Stacks_For_Element_Damage_And_Resistance()
    {
        BuildState valkyrie = StateWithSpirit("Valkyries_Night_Patrol");
        BuildAffixList valkyrieList = BuildAffixListBuilder.Build(valkyrie);
        BuildAffixLine perStack = valkyrieList.Groups.Single(g => g.SourceTab == "契灵").Lines
            .Single(l => l.Text.Contains("每拥有 1 层女武神颂", StringComparison.Ordinal));
        // 展示保留原文，计算文本按最大 6 层（基础 4 + 上限 +2）放大为 +48% 元素伤害
        Assert.Equal("每拥有 1 层女武神颂，+8% 元素伤害", perStack.Text);
        Assert.Equal("+48% 元素伤害", perStack.CalculationText);

        BasicFlatDamageResult flat = BasicFlatDamageCalculator.Calculate(valkyrie, valkyrieList, FireSpell, 20);
        foreach (int elem in new[] { BasicFlatElements.Fire, BasicFlatElements.Cold, BasicFlatElements.Lightning })
        {
            Assert.Equal(48, flat.Elements[elem].ElementIncreasePercent, 6);
        }

        BuildState portrait = StateWithSpirit("Portrait_of_a_Fallen_Saintess");
        BuildAffixList portraitList = BuildAffixListBuilder.Build(portrait);
        ResistanceCalculationResult resist = ResistanceCalculator.Calculate(90, portraitList);
        // 每拥有 1 层忏悔 +3% 腐蚀抗性，最大 7 层（基础 4 + 上限 +3）→ +21%
        Assert.Equal(21, resist.Erosion.ValueTotal, 6);
    }
}
