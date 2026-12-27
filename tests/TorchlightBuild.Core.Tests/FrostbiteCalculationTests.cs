using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 冰结效果 / 冰结值与冰结增伤：
/// 被冰结的敌人基础拥有 10 点冰结值，每 1 点冰结值额外 +1% 受到冰冷伤害；冰结值可通过「+N 冰结值上限」增加，
/// 最大上限默认 120（「冰结值可以突破最大上限，最高 200 点」时 200）；超过 100 点触发冰封。
/// 冰结增伤 = 冰结值 ÷ 100 × 实际冰结效果（基础 100% × 普通与额外乘区），作为独立额外乘区仅作用于冰霜元素。
/// </summary>
public class FrostbiteCalculationTests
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

    private static StatAffixResult Row(CalcAffixStatRow row, BuildAffixList list)
        => AffixStatCalculator.Calculate(new BuildState(), list)[row];

    [Fact]
    public void FrostbiteValue_Base10_PlusCapAffixes_CappedAt120()
    {
        // 空列表：基础 10 点，行值直接显示最终值
        StatAffixResult empty = Row(CalcAffixStatRow.FrostbiteValue, BuildAffixList.Empty);
        Assert.Equal("10", empty.ValueText);
        Assert.Equal(10, empty.ResultValue, 6);
        Assert.Equal("10", empty.BaseValueText);
        Assert.Equal("120", empty.PercentTotalText);

        // +50 → 60 点
        StatAffixResult one = Row(CalcAffixStatRow.FrostbiteValue, ListOf("+50 冰结值上限"));
        Assert.Equal("60", one.ValueText);
        Assert.Single(one.Contributions);
        Assert.Contains("最终冰结值", one.ResultSubText);

        // 区间取上限：+(53-57) → 10 + 57 = 67
        Assert.Equal("67", Row(CalcAffixStatRow.FrostbiteValue, ListOf("+(53-57) 冰结值上限")).ValueText);

        // 10 + 50 + 80 = 140 → 默认封顶 120
        StatAffixResult capped = Row(CalcAffixStatRow.FrostbiteValue, ListOf("+50 冰结值上限", "+80 冰结值上限"));
        Assert.Equal("120", capped.ValueText);
        Assert.Contains("已封顶", capped.ResultSubText);
        Assert.Contains("已超过 100 点，敌人被冰封", capped.ResultSubText);
    }

    [Fact]
    public void FrostbiteValue_BreakthroughAffix_RaisesCapTo200()
    {
        BuildAffixList list = ListOf(
            "+50 冰结值上限",
            "+80 冰结值上限",
            "冰结值可以突破最大上限，最高 200 点");
        StatAffixResult result = Row(CalcAffixStatRow.FrostbiteValue, list);
        Assert.Equal("140", result.ValueText); // 10 + 130，不再被 120 封顶
        Assert.Equal("200", result.PercentTotalText);

        // 超过 200 时仍按 200 封顶
        StatAffixResult over = Row(CalcAffixStatRow.FrostbiteValue, ListOf(
            "+200 冰结值上限", "冰结值可以突破最大上限，最高 200 点"));
        Assert.Equal("200", over.ValueText);
        Assert.Contains("已封顶", over.ResultSubText);
    }

    [Fact]
    public void FrostbiteValue_ExcludesConditionalMinionAndNameTexts()
    {
        BuildAffixList list = ListOf(
            "每有 1 层聚能祝福上限， +4 冰结值上限，最多叠加 18 层",
            "每 +1 冰结值上限，该技能召唤的召唤物 +1 冰结值上限",
            "该技能召唤的召唤物使召唤者 +30 冰结值上限",
            "冰结值上限Ⅰ");
        StatAffixResult result = Row(CalcAffixStatRow.FrostbiteValue, list);
        Assert.Equal("10", result.ValueText);
        Assert.Empty(result.Contributions);
    }

    [Fact]
    public void FrostbiteEffect_RowShowsNetGain_AndMultipliesExtra()
    {
        StatAffixResult one = Row(CalcAffixStatRow.FrostbiteEffect, ListOf("+40% 冰结效果"));
        Assert.Equal("40%", one.ValueText);
        Assert.Equal(40, one.ResultValue, 6);

        // (100 + 40) × 1.2 = 168 → 行值净增益 68%
        StatAffixResult mixed = Row(CalcAffixStatRow.FrostbiteEffect, ListOf("+40% 冰结效果", "额外 +20% 冰结效果"));
        Assert.Equal("68%", mixed.ValueText);
        Assert.Equal(2, mixed.Contributions.Count);

        // 周围友军 / 条件归属 / 施加的冰结值 等文本不计入
        BuildAffixList excluded = ListOf(
            "该技能斩击时，周围友军 +40% 冰结效果，持续 4 秒",
            "该技能最近每挥击一次，周围友军 -5% 冰结效果，至多 4 层",
            "每有 1 点混乱值，0.08% 施加的冰结值");
        Assert.Equal("0%", Row(CalcAffixStatRow.FrostbiteEffect, excluded).ValueText);
        Assert.Empty(Row(CalcAffixStatRow.FrostbiteEffect, excluded).Contributions);
    }

    [Fact]
    public void FrostbiteSnapshot_Formula_IsValueOver100TimesActualEffect()
    {
        // 冰结值 60 点、实际冰结效果 140%（对应 +40% 冰结效果）→ 60 ÷ 100 × 140% = 额外 +84% → 乘区 1.84
        FrostbiteSnapshot active = FrostbiteSnapshot.Build(isActive: true, value: 60, effectPercent: 140);
        Assert.True(active.IsActive);
        Assert.Equal(60, active.Value, 6);
        Assert.Equal(140, active.EffectPercent, 6);
        Assert.Equal(84, active.ExtraDamagePercent, 6);
        Assert.Equal(1.84, active.Factor, 6);

        // 未勾选「怪物被冰结」：不生效，乘区 ×1
        FrostbiteSnapshot off = FrostbiteSnapshot.Build(isActive: false, value: 60, effectPercent: 140);
        Assert.False(off.IsActive);
        Assert.Equal(0, off.Value, 6);
        Assert.Equal(0, off.ExtraDamagePercent, 6);
        Assert.Equal(1, off.Factor, 6);
    }

    [Fact]
    public void Computation_FrostbiteBoost_AppliesOnlyToColdElement_AndToggleControlsIt()
    {
        Skill iceShot = SkillDatabase.Default.Find("Ice_Shot")!; // 100% 物理伤害转化为冰冷伤害
        AttackWeaponSnapshot weapon = new(
            "测试武器",
            new[] { "100 - 100 物理伤害", "500 暴击值", "2 攻击速度" },
            Array.Empty<WeaponAffixText>());
        BuildAffixList list = ListOf("+50 冰结值上限", "+40% 冰结效果"); // 冰结值 60、实际冰结效果 140% → ×1.84

        var baseInput = new CalculatorComputationInput(
            list, 1, 1, 0, 0, 0, iceShot.Id, 0, iceShot, 1, weapon, null,
            GameConstants.DefaultMonsterArmor, GameConstants.DefaultMonsterResistancePercent);
        CalculatorComputationResult off = CalculatorComputation.Compute(baseInput);
        CalculatorComputationResult on = CalculatorComputation.Compute(baseInput with { IsMonsterFrostbitten = true });

        Assert.Equal("60", on.StatResults[CalcAffixStatRow.FrostbiteValue].ValueText);
        Assert.Equal("40%", on.StatResults[CalcAffixStatRow.FrostbiteEffect].ValueText);

        DpsElementResult coldOff = off.Dps!.Elements.Single(e => e.Index == BasicFlatElements.Cold);
        DpsElementResult coldOn = on.Dps!.Elements.Single(e => e.Index == BasicFlatElements.Cold);
        Assert.True(coldOff.Dps > 0);
        Assert.Equal(1, coldOff.FrostbiteFactor, 6);
        Assert.Equal(1.84, coldOn.FrostbiteFactor, 6);
        Assert.Equal(coldOff.Dps * 1.84, coldOn.Dps, 6);

        // 其他元素不受冰结增伤影响
        foreach (DpsElementResult el in on.Dps.Elements.Where(e => e.Index != BasicFlatElements.Cold))
        {
            Assert.Equal(1, el.FrostbiteFactor, 6);
            DpsElementResult? before = off.Dps.Elements.FirstOrDefault(e => e.Index == el.Index);
            if (before is not null)
            {
                Assert.Equal(before.Dps, el.Dps, 6);
            }
        }

        // 关闭时不生效（无冰结增伤字段值 ×1）
        Assert.False(off.Dps.Frostbite!.IsActive);
        Assert.Equal(1, off.Dps.Frostbite.Factor, 6);
        Assert.True(on.Dps.Frostbite!.IsActive);
        Assert.Contains("冰结增伤", on.Dps.FormulaHint);
    }

    [Fact]
    public void Computation_FrostbiteBoost_StacksWithShotgunEffect()
    {
        Skill iceShot = SkillDatabase.Default.Find("Ice_Shot")!;
        AttackWeaponSnapshot weapon = new(
            "测试武器",
            new[] { "100 - 100 物理伤害", "500 暴击值", "2 攻击速度" },
            Array.Empty<WeaponAffixText>());
        // +2 投射物数量（基础 1 → 3），冰结值 10 + 50 = 60、冰结效果 +40% → ×1.84
        BuildAffixList list = ListOf("+50 冰结值上限", "+40% 冰结效果", "+2 投射物数量");

        var singleInput = new CalculatorComputationInput(
            list, 1, 1, 0, 0, 0, iceShot.Id, 0, iceShot, 1, weapon, null,
            GameConstants.DefaultMonsterArmor, GameConstants.DefaultMonsterResistancePercent,
            SkillHitMode.OneProjectile, null, IsMonsterFrostbitten: true);
        CalculatorComputationResult single = CalculatorComputation.Compute(singleInput);
        CalculatorComputationResult all = CalculatorComputation.Compute(singleInput with { SkillHitMode = SkillHitMode.AllProjectiles });

        Assert.True(all.Shot!.UsesAllProjectiles);
        double shotFactor = all.Shot.EffectiveHitFactor;
        DpsElementResult coldSingle = single.Dps!.Elements.Single(e => e.Index == BasicFlatElements.Cold);
        DpsElementResult coldAll = all.Dps!.Elements.Single(e => e.Index == BasicFlatElements.Cold);
        Assert.Equal(coldSingle.Dps * shotFactor, coldAll.Dps, 6);
    }
}
