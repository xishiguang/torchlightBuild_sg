using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 技能等级额外增伤：
/// 技能实际等级 = 面板等级（技能页所选）+ 词缀列表「+N XX技能等级」匹配加成；
/// 超过 20 级后基础伤害 / 召唤物基础伤害不再变化（数据取值封顶到收录上限），
/// 每超过 1 级该技能及其召唤物额外增伤：21~30 级每级 ×1.10、31 级及以上每级 ×1.08（逐级叠乘）。
/// </summary>
public class SkillLevelBonusTests
{
    private static readonly Skill ChromaticShot = SkillDatabase.Default.Find("Chromatic_Shot")!; // 法术 / 投射物 / 物理；20 与 21 级面板相同
    private static readonly Skill LeapAttack = SkillDatabase.Default.Find("Leap_Attack")!;       // 位移 / 攻击 / 近战 / 物理
    private static readonly Skill BlazingDance = SkillDatabase.Default.Find("Blazing_Dance")!;   // 基础技能 / 法术 / 火焰
    private static readonly Skill Fearless = SkillDatabase.Default.Find("Fearless")!;            // 被动 / 光环 / 近战

    private static BuildAffixList ListOf(params string[] texts)
    {
        var group = new BuildAffixGroup(
            "装备", "测试", "测试装备", string.Empty, "#FFFFFF",
            texts.Select(t => new BuildAffixLine("测试", "T1", "测试词缀", t, IsEmpty: false)).ToList());
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, group.AffixCount, 0);
    }

    [Fact]
    public void ExtraDamageFactor_CompoundPerLevel_AcrossTwoTiers()
    {
        // 20 级及以下无额外增伤
        Assert.Equal(1.0, SkillLevelResolver.ExtraDamageFactorFor(1), 9);
        Assert.Equal(1.0, SkillLevelResolver.ExtraDamageFactorFor(20), 9);
        Assert.False(SkillLevelResolver.ExtraDamageFactorFor(20) > 1.0);

        // 21 级：+10% → ×1.10；25 级：×1.10^5；30 级：×1.10^10
        Assert.Equal(0, SkillLevelResolver.Tier1LevelsFor(20));
        Assert.Equal(10, SkillLevelResolver.Tier1LevelsFor(30));
        Assert.Equal(0, SkillLevelResolver.Tier2LevelsFor(30));
        Assert.Equal(1.10, SkillLevelResolver.ExtraDamageFactorFor(21), 9);
        Assert.Equal(Math.Pow(1.10, 5), SkillLevelResolver.ExtraDamageFactorFor(25), 9);
        Assert.Equal(Math.Pow(1.10, 10), SkillLevelResolver.ExtraDamageFactorFor(30), 9);

        // 31 级起每级 ×1.08 叠乘：31 = 1.10^10 × 1.08；35 = 1.10^10 × 1.08^5
        Assert.Equal(10, SkillLevelResolver.Tier1LevelsFor(31));
        Assert.Equal(1, SkillLevelResolver.Tier2LevelsFor(31));
        Assert.Equal(Math.Pow(1.10, 10) * 1.08, SkillLevelResolver.ExtraDamageFactorFor(31), 9);
        Assert.Equal(Math.Pow(1.10, 10) * Math.Pow(1.08, 5), SkillLevelResolver.ExtraDamageFactorFor(35), 9);
    }

    [Fact]
    public void Resolve_MatchesSkillTags_AppliesRangeHigh_AndSumsSources()
    {
        BuildAffixList list = ListOf(
            "+2 主动技能等级",
            "+3 法术技能等级",
            "+1 火焰技能等级",
            "+4 攻击技能等级",
            "+(3-4) 近战技能等级",
            "+1 全部技能等级",
            "+2 核心技能等级",
            "+3 防护技能等级",
            "+3 召唤召唤物的技能等级",
            "-2 被动技能等级");

        // 跃击（主动 / 攻击 / 近战 / 物理）：主动 +2、攻击 +4、近战区间取高 +4、全部 +1 = +11 → 实际 31 级
        SkillLevelSnapshot leap = SkillLevelResolver.Resolve(LeapAttack, 20, list);
        Assert.Equal(11, leap.BonusLevel);
        Assert.Equal(31, leap.EffectiveLevel);
        Assert.Equal(21, leap.DataLevel); // 主动技能收录上限 21 级，基础伤害数据按 21 级取
        Assert.Equal(10, leap.Tier1Levels);
        Assert.Equal(1, leap.Tier2Levels);
        Assert.Equal(Math.Pow(1.10, 10) * 1.08, leap.ExtraDamageFactor, 9);
        Assert.Equal(4, leap.Sources.Count);
        Assert.Equal(4, leap.Sources.Single(s => s.Category == "近战").TotalValue, 9);

        // 核心技能 = 主动第 1 栏槽位（官方定义），与魔灵「基础技能」标签无关：
        // 烈焰挥舞（基础技能标签但非核心槽位）：主动 +2、法术 +3、火焰 +1、全部 +1 = +7 → 27 级，核心 +2 不计入
        SkillLevelSnapshot blaze = SkillLevelResolver.Resolve(BlazingDance, 20, list);
        Assert.Equal(7, blaze.BonusLevel);
        Assert.Equal(27, blaze.EffectiveLevel);
        Assert.Equal(7, blaze.Tier1Levels);
        Assert.Equal(0, blaze.Tier2Levels);
        Assert.Equal(Math.Pow(1.10, 7), blaze.ExtraDamageFactor, 9);
        Assert.DoesNotContain(blaze.Sources, s => s.Category == "核心");
        Assert.DoesNotContain(blaze.Sources, s => s.Category == "攻击");

        // 位于主动第 1 栏（isCoreSkill: true）的主动技能才吃「+N 核心技能等级」
        SkillLevelSnapshot blazeCore = SkillLevelResolver.Resolve(BlazingDance, 20, list, isCoreSkill: true);
        Assert.Equal(9, blazeCore.BonusLevel);
        Assert.Equal(29, blazeCore.EffectiveLevel);
        Assert.Contains(blazeCore.Sources, s => s.Category == "核心");
        SkillLevelSnapshot leapCore = SkillLevelResolver.Resolve(LeapAttack, 20, list, isCoreSkill: true);
        Assert.Equal(13, leapCore.BonusLevel);
        Assert.Equal(33, leapCore.EffectiveLevel);

        // 光环被动「狂猛」（被动 / 光环 / 近战）：全部 +1、近战区间取高 +4、被动 -2 = +3 → 23 级
        SkillLevelSnapshot fearless = SkillLevelResolver.Resolve(Fearless, 20, list);
        Assert.Equal(3, fearless.BonusLevel);
        Assert.Equal(23, fearless.EffectiveLevel);
        Assert.Equal(3, fearless.Tier1Levels);
        Assert.Equal(Math.Pow(1.10, 3), fearless.ExtraDamageFactor, 9);
    }

    [Fact]
    public void Resolve_AppliesTalentPoints_AndIgnoresConditionalTexts()
    {
        var lines = new List<BuildAffixLine>
        {
            new("天赋", "3/3 点", "攻击节点", "+1 攻击技能等级", IsEmpty: false),
            new("天赋", "T1", "条件节点", "每 +1 法术技能等级，+5 法术暴击值，最多叠加 10 层", IsEmpty: false),
            new("天赋", "T1", "条件节点", "没有护盾时，-5 光环技能等级，+30% 魔力封印补偿", IsEmpty: false),
            new("天赋", "T1", "条件节点", "如果最近造成过火焰伤害，+1 闪电技能等级", IsEmpty: false),
            new("天赋", "T1", "条件节点", "每 #% 的火焰抗性，+1 地面技能等级，最多 3", IsEmpty: false),
            new("天赋", "T1", "条件节点", "+1 对应元素的技能等级", IsEmpty: false),
            new("天赋", "T1", "火焰词缀", "+1 火焰技能等级", IsEmpty: false),
            new("天赋", "T1", "复合词缀", "+4 辅助技能等级 / 辅助技能魔力倍率固定为 95%", IsEmpty: false),
        };
        var group = new BuildAffixGroup("天赋", "天赋板 1", "天赋板 1", string.Empty, "#B38CFF", lines);
        var list = new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Count, 0);

        // 跃击：攻击节点按 3 点放大 +3（条件文本均不计入）
        SkillLevelSnapshot leap = SkillLevelResolver.Resolve(LeapAttack, 20, list);
        Assert.Equal(3, leap.BonusLevel);
        Assert.Equal(23, leap.EffectiveLevel);
        Assert.Single(leap.Sources);
        Assert.Equal(3, leap.Sources[0].TotalValue, 9);

        // 烈焰挥舞：火焰 +1（复合词缀里的「+4 辅助技能等级」不影响主动技能）
        SkillLevelSnapshot blaze = SkillLevelResolver.Resolve(BlazingDance, 20, list);
        Assert.Equal(1, blaze.BonusLevel);
        Assert.Single(blaze.Sources);

        // 辅助技能吃复合词缀的「+4 辅助技能等级」
        Skill support = SkillDatabase.Default.SupportSkills[0];
        SkillLevelSnapshot supportLevel = SkillLevelResolver.Resolve(support, 20, list);
        Assert.Contains(supportLevel.Sources, s => s.Text.Contains("辅助技能等级", StringComparison.Ordinal));
    }

    [Fact]
    public void Resolve_NegativeBonus_ReducesLevel_AndClampsEffectiveRange()
    {
        SkillLevelSnapshot down = SkillLevelResolver.Resolve(LeapAttack, 20, ListOf("-5 全部技能等级"));
        Assert.Equal(-5, down.BonusLevel);
        Assert.Equal(15, down.EffectiveLevel);
        Assert.False(down.HasExtraDamage);
        Assert.Equal(1.0, down.ExtraDamageFactor, 9);

        // 负到低于 1 级按 1 级夹取
        SkillLevelSnapshot floor = SkillLevelResolver.Resolve(LeapAttack, 20, ListOf("-50 全部技能等级"));
        Assert.Equal(1, floor.EffectiveLevel);

        // 极端正加成按保护上限 100 级夹取
        SkillLevelSnapshot huge = SkillLevelResolver.Resolve(LeapAttack, 20, ListOf("+150 全部技能等级"));
        Assert.Equal(GameConstants.MaxEffectiveSkillLevel, huge.EffectiveLevel);
        Assert.Equal(21, huge.DataLevel);
    }

    [Fact]
    public void Computation_SkillLevelBonus_ScalesDps_AndBaseDamageCapsAtDataMaxLevel()
    {
        BuildAffixList noLevel = ListOf();
        BuildAffixList boostedList = ListOf("+2 全部技能等级", "+3 法术技能等级"); // 五彩魔矢：主动+法术 → +5

        var baseInput = new CalculatorComputationInput(
            AffixList: noLevel,
            Level: 90,
            EnemyLevel: 90,
            Strength: 0,
            Intelligence: 0,
            Dexterity: 0,
            SelectedSkillId: ChromaticShot.Id,
            SelectedSkillRowIndex: 0,
            SelectedSkill: ChromaticShot,
            SelectedSkillLevel: 20,
            Weapon: null);

        CalculatorComputationResult lv20 = CalculatorComputation.Compute(baseInput);
        CalculatorComputationResult lv21 = CalculatorComputation.Compute(baseInput with { SelectedSkillLevel = 21 });
        CalculatorComputationResult boosted = CalculatorComputation.Compute(baseInput with { AffixList = boostedList });

        // 20 级（无词缀）无额外增伤；21 级（面板）已超 20 → ×1.10
        Assert.False(lv20.Dps!.SkillLevel!.HasBonus);
        Assert.Equal(0, lv20.Dps.SkillLevel.ExtraDamagePercent, 9);
        Assert.Equal(1.10, lv21.Dps!.SkillLevel!.ExtraDamageFactor, 9);

        // 面板 20 + 词缀 +5 → 实际 25 级，数据按 21 级取（基础点伤与 21 级相同）
        SkillLevelSnapshot skillLevel = boosted.Dps!.SkillLevel!;
        Assert.Equal(25, skillLevel.EffectiveLevel);
        Assert.Equal(20, skillLevel.BaseLevel);
        Assert.Equal(5, skillLevel.BonusLevel);
        Assert.Equal(21, skillLevel.DataLevel);
        Assert.Equal(Math.Pow(1.10, 5), skillLevel.ExtraDamageFactor, 9);
        Assert.Equal(2, skillLevel.Sources.Count);
        Assert.Equal(21, boosted.BasicFlatDamage.SkillLevel);
        Assert.Equal(
            lv21.BasicFlatDamage.Elements.Select(e => e.FinalValue).ToArray(),
            boosted.BasicFlatDamage.Elements.Select(e => e.FinalValue).ToArray());

        // 超出数据上限的等级不再影响基础伤害，只按等级额外增伤叠乘：25 级 / 21 级 = 1.10^5 / 1.10 = 1.10^4
        Assert.Equal(lv21.Dps.TotalDps * Math.Pow(1.10, 4), boosted.Dps.TotalDps, 4);
        Assert.True(boosted.Dps.TotalDps > 0);
        foreach (DpsElementResult el in boosted.Dps.Elements)
        {
            DpsElementResult baseline = lv21.Dps.Elements.Single(e => e.Index == el.Index);
            Assert.Equal(baseline.Dps * Math.Pow(1.10, 4), el.Dps, 4);
        }

        // 公式提示与快照说明
        Assert.Contains("技能等级", boosted.Dps.FormulaHint);
        Assert.Contains("Lv.25", boosted.Dps.FormulaHint);
        Assert.Contains("21~30 级 5 级 × 1.10 叠乘", skillLevel.Describe());
    }

    [Fact]
    public void Resolve_PassiveAuraSkill_UsesEffectiveLevel_ForLevelText()
    {
        // 狂猛（被动 / 光环）：20 级「近战技能额外 +30% 伤害」，25 级「+33%」
        SkillLevelSnapshot level25 = SkillLevelResolver.Resolve(Fearless, 20, ListOf("+5 光环技能等级"));
        Assert.Equal(25, level25.EffectiveLevel);
        Assert.Equal(25, level25.DataLevel);
        Assert.Contains("+33% 伤害", Fearless.TextAt(level25.EffectiveLevel));
        Assert.DoesNotContain("+33% 伤害", Fearless.TextAt(20));
    }
}
