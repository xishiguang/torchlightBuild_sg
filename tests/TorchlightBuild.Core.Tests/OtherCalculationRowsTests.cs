using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Divinities;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.PactSpirits;
using TorchlightBuild.Core.Prisms;
using TorchlightBuild.Core.Skills;
using TorchlightBuild.Core.Talents;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>「计算」页「其他」分组五行（含神格 / 契灵 / 宿命 / 异度棱镜接入、专属排除、上限封顶与技能基础投射物数量继承）。</summary>
public class OtherCalculationRowsTests
{
    private static BuildAffixList ListOf(params string[] texts)
    {
        var group = new BuildAffixGroup(
            SourceTab: "装备",
            SourceBadge: "测试",
            ItemTitle: "测试装备",
            ItemSubtitle: "",
            AccentHex: "#FFFFFF",
            Lines: texts
                .Select(t => new BuildAffixLine("词缀", string.Empty, "测试词缀", t, IsEmpty: false))
                .ToList());
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, group.AffixCount, 0);
    }

    private static StatAffixResult One(CalcAffixStatRow row, BuildAffixList list, Skill? skill = null, int level = 0)
        => AffixStatCalculator.Calculate(new BuildState(), list, skill, level)[row];

    [Fact]
    public void OtherPercentRows_ShowNetGainAboveBase_AndMultiplyExtraIndependently()
    {
        BuildAffixList list = ListOf("+50% 光环效果", "额外 +50% 光环效果");

        StatAffixResult aura = One(CalcAffixStatRow.AuraEffect, list);
        Assert.Equal("125%", aura.ValueText); // 实际 (100 + 50) × 1.5 = 225%，行值 225 − 100
        Assert.Equal(125, aura.ResultValue, 6);
        Assert.Equal(2, aura.Contributions.Count);
        Assert.Contains("实际光环效果 − 100%", aura.ResultSubText);
        Assert.Equal("0%", One(CalcAffixStatRow.AuraEffect, BuildAffixList.Empty).ValueText);

        Assert.Equal("10%", One(CalcAffixStatRow.ManaSealCompensation, ListOf("+(5-10)% 魔力封印补偿")).ValueText);
        Assert.Equal("12%", One(CalcAffixStatRow.SkillEffectDuration, ListOf("+12% 技能效果持续时间")).ValueText);
        Assert.Equal("20%", One(CalcAffixStatRow.CooldownRecoverySpeed, ListOf("+20% 冷却回复速度")).ValueText);
    }

    [Fact]
    public void OtherPercentRows_ExcludeExclusiveAndConditionalTexts()
    {
        BuildAffixList list = ListOf(
            "+(20-30)% 暴虐光环效果",
            "+(11-12)% 坚固魔力封印补偿",
            "+(15-20)% 魔灵技能魔力封印补偿",
            "+30% 地面技能持续时间",
            "+15% 战吼技能效果持续时间",
            "+(30-40)% 位移技能冷却回复速度",
            "+10% 战吼技能冷却回复速度",
            "魔灵 +20% 冷却回复速度",
            "召唤物额外 +(20-25)% 冷却回复速度",
            "黑暗之门额外 +50% 冷却回复速度",
            "+25% 召唤物侵略性（不受光环效果影响）");

        Assert.Equal("0%", One(CalcAffixStatRow.AuraEffect, list).ValueText);
        Assert.Equal("0%", One(CalcAffixStatRow.ManaSealCompensation, list).ValueText);
        // 2027-01-01：「地面技能持续时间」与「技能效果持续时间」加算，因此 +30% 地面技能持续时间计入该行
        Assert.Equal("30%", One(CalcAffixStatRow.SkillEffectDuration, list).ValueText);
        Assert.Equal("0%", One(CalcAffixStatRow.CooldownRecoverySpeed, list).ValueText);
        Assert.Empty(One(CalcAffixStatRow.CooldownRecoverySpeed, list).Contributions);
    }

    [Fact]
    public void ProjectileCount_InheritsSkillBase_AndRespectsDeclaredCap()
    {
        var skill = new Skill(
            "test.projectile", "测试投射物", SkillKind.Active,
            new[] { "主动", "投射物" },
            "基础发射 2 个投射物\n该技能 +3 投射物数量",
            "基础发射 2 个投射物\n该技能 +3 投射物数量");
        BuildAffixList list = ListOf(
            "+2 投射物数量",
            "+(1-2) 投射物数量",
            "+2 抛射投射物分裂数量",
            "+1 投射物技能等级",
            "+2 直射投射物穿透次数",
            "释放直射投射物技能时，+30% 几率使该次技能 +2 投射物数量");

        StatAffixResult result = One(CalcAffixStatRow.ProjectileCount, list, skill, 1);
        Assert.Equal("5", result.BaseValueText); // 基础发射 2 + 技能自身「该技能 +3 投射物数量」= 5
        Assert.Equal("9", result.ValueText);     // 5 + 2 + 2 = 9，行值显示实际投射物总数（含技能基础）
        Assert.Equal(9, result.ActualValue);
        Assert.Equal(2, result.Contributions.Count);

        BuildAffixList capped = ListOf(
            "+2 投射物数量", "+2 投射物数量", "+2 投射物数量",
            "投射物数量上限为 5");
        StatAffixResult cappedResult = One(CalcAffixStatRow.ProjectileCount, capped, skill, 1);
        Assert.Equal("5", cappedResult.ValueText);   // 5 + 6 → 封顶 5，行值显示 5
        Assert.Equal(5, cappedResult.ActualValue);

        StatAffixResult fixedResult = One(CalcAffixStatRow.ProjectileCount, ListOf("+2 投射物数量", "投射物数量固定为 1"), skill, 1);
        Assert.Equal("1", fixedResult.ValueText);
        Assert.Equal(1, fixedResult.ActualValue);
    }

    [Fact]
    public void ProjectileCount_CountsRealSkillIntrinsicBonus_AndNoBonusDeclaration()
    {
        // 箭雨 Lv.1：基础发射 1 + 该技能 +14 投射物数量 = 15（无通用词缀时行值也显示 15）
        Skill rain = SkillDatabase.Default.Find("Rain_of_Arrows")!;
        StatAffixResult rainRow = One(CalcAffixStatRow.ProjectileCount, BuildAffixList.Empty, rain, 1);
        Assert.Equal("15", rainRow.BaseValueText);
        Assert.Equal("15", rainRow.ValueText);
        Assert.Equal(15, rainRow.ActualValue);

        // 五彩魔矢 Lv.1：基础发射 1 + 该技能 +2 = 3；通用 +2 后实际 5
        Skill chromatic = SkillDatabase.Default.Find("Chromatic_Shot")!;
        Assert.Equal("3", One(CalcAffixStatRow.ProjectileCount, BuildAffixList.Empty, chromatic, 1).ValueText);
        StatAffixResult chromaticPlus = One(CalcAffixStatRow.ProjectileCount, ListOf("+2 投射物数量"), chromatic, 1);
        Assert.Equal("5", chromaticPlus.ValueText);
        Assert.Equal(5, chromaticPlus.ActualValue);

        // 飞箭英灵：基础发射三个投射物 = 3，且「不受投射物数量加成影响」→ 通用 +2 不生效
        Skill arrows = SkillDatabase.Default.Find("Arrow_Einherjar")!;
        StatAffixResult arrowsRow = One(CalcAffixStatRow.ProjectileCount, ListOf("+2 投射物数量"), arrows, 1);
        Assert.Equal("3", arrowsRow.BaseValueText);
        Assert.Equal("3", arrowsRow.ValueText);
        Assert.Equal(3, arrowsRow.ActualValue);

        // 碎冰刺击：基础发射 2 个投射物，条件 +1 不计入，且「投射物数量不受加成影响」
        Skill frostSpike = SkillDatabase.Default.Find("Frost_Spike")!;
        Assert.Equal(2, One(CalcAffixStatRow.ProjectileCount, ListOf("+2 投射物数量"), frostSpike, 1).ActualValue);
    }

    [Fact]
    public void BuildAffixList_IncludesDivinityPactDestinyPrism_AndFeedsCalculation()
    {
        var state = new BuildState();

        // 神格棋盘：放置石板并选择「一箭三雕」（+2 投射物数量）
        DivinitySlateDatabase slateDb = DivinitySlateDatabase.Default;
        Assert.True(state.DivinitySlates.Board.TryPlace(
            new DivinitySlatePlacementRequest
            {
                Kind = DivinitySlateKind.NonLegendary,
                SlateId = "hunting:L1",
                DisplayName = "狩猎之神的神格",
                Shape = slateDb.FindShape("L1")!,
                CategoryId = "hunting",
            }, 0, 2, out DivinityPlacedSlate? placed, out string? reason), reason);
        DivinitySlateTalentDefinition talent = slateDb.CoreTalents.Single(t => t.Id == "divinity.core.20002200");
        Assert.Contains("+2 投射物数量", talent.Text);
        state.DivinitySlates.SetSelection(placed!.InstanceId, 0, DivinityAffixReference.ForTalent(talent));

        // 契灵与宿命：放置战斗契灵并安装「小型宿命：光环效果」（+(2–3)% 光环效果）
        state.PactSpiritLoadout.SetBattle(0, PactSpiritDatabase.Default.Battle[0]);
        DestinyDefinition auraDestiny = DestinyDatabase.Default.All.Single(d => d.Id == "Micro_Fate_Aura_Effect");
        PactSpiritSlot slot = state.PactSpiritLoadout.BattleSlots[0];
        PactContractNodeDefinition innerNode = slot.PactSpirit!.GainNodes.First(n => n.IsInnerNode);
        Assert.True(state.PactSpiritLoadout.InstallNodeDestiny(0, innerNode.Index, auraDestiny, out reason), reason);

        // 异度棱镜：安装并校准一件异度棱镜
        PrismDatabase prismDb = PrismDatabase.Default;
        PrismInstance prism = state.Prisms.Select(false, prismDb.EtherealPrisms[0]);
        Assert.True(state.Prisms.Install(false, 1, "node", 0, 0));
        state.Prisms.SetAffix(false, PrismAffixSlot.Rare, prismDb.RareAffixes[0]);

        BuildAffixList list = BuildAffixListBuilder.Build(state);
        Assert.Contains(list.Tabs, t => t.TabLabel == "神格");
        Assert.Contains(list.Tabs, t => t.TabLabel == "契灵");
        Assert.Contains(list.Tabs, t => t.TabLabel == "宿命");
        Assert.Contains(list.Tabs, t => t.TabLabel == "异度棱镜");

        Assert.Contains(list.Groups.Single(g => g.SourceTab == "神格").Lines, l => l.Text.Contains("+2 投射物数量"));
        Assert.Contains(list.Groups.Single(g => g.SourceTab == "宿命").Lines, l => l.Text.Contains("光环效果"));
        Assert.NotEmpty(list.Groups.Single(g => g.SourceTab == "契灵").Lines);
        Assert.NotEmpty(list.Groups.Single(g => g.SourceTab == "异度棱镜").Lines);

        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> results = AffixStatCalculator.Calculate(state, list);
        Assert.Equal("3", results[CalcAffixStatRow.ProjectileCount].ValueText); // 默认技能基础 1 + 神格「一箭三雕」2
        Assert.Equal("3%", results[CalcAffixStatRow.AuraEffect].ValueText);     // 宿命区间上限 3%
    }
}
