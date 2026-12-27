using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using Xunit;

namespace TorchlightBuild.Core.Tests;

public class SurvivalValueCalculatorTests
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
                .Select((t, i) => new BuildAffixLine($"后缀 {i + 1}", "T1", "词缀", t, IsEmpty: false))
                .ToList());
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, group.AffixCount, 0);
    }

    private static SurvivalValueResult Calc(double armor = 0, params string[] texts)
    {
        BuildAffixList list = ListOf(texts);
        ResistanceCalculationResult res = ResistanceCalculator.Calculate(90, list);
        return SurvivalValueCalculator.Calculate(armor, res, list);
    }

    [Fact]
    public void EmptyAffixes_ReturnZeroSurvivalValue_AndUnitFactors()
    {
        SurvivalValueResult r = Calc();
        Assert.Equal(0, r.SurvivalValuePercent, 6);
        Assert.Equal(1, r.AverageDamageTakenFactor, 6);
        // 没有任何减伤：受到怪物十类伤害的平均值 = 100%（每类都全额承受）
        Assert.Equal(100, r.AverageDamageTakenPercent, 6);
        Assert.Equal(10, r.Types.Count);
        Assert.All(r.Types, t => Assert.Equal(1.0, t.DamageTakenFactor, 6));
    }

    [Fact]
    public void Armor_UsesEnemy90_NonPhysical60Percent_Before80Cap_AndOnlyHit()
    {
        // 护甲 30000：R = 30000 / (0.9*30000 + 3000 + 300*90) = 30000/57000
        double raw = 30000.0 / 57000.0;
        SurvivalValueResult r = Calc(30000);
        Assert.Equal(raw * 100, r.ArmorPhysReductionPercent, 6);
        Assert.Equal(raw * 0.6 * 100, r.ArmorNonPhysReductionPercent, 6);

        double dPhysHit = 1 - raw;
        double dNonPhysHit = 1 - raw * 0.6;
        Assert.Equal(dPhysHit, r.TypeOf(SurvivalDamageElement.Physical, SurvivalDamageForm.Hit).DamageTakenFactor, 6);
        Assert.Equal(dNonPhysHit, r.TypeOf(SurvivalDamageElement.Fire, SurvivalDamageForm.Hit).DamageTakenFactor, 6);
        // 持续伤害完全不吃护甲
        Assert.Equal(1.0, r.TypeOf(SurvivalDamageElement.Physical, SurvivalDamageForm.Dot).DamageTakenFactor, 6);
        Assert.Equal(1.0, r.TypeOf(SurvivalDamageElement.Cold, SurvivalDamageForm.Dot).DamageTakenFactor, 6);

        double expectedAvgTaken = (dPhysHit + 4 * dNonPhysHit + 5) / 10.0;
        Assert.Equal(expectedAvgTaken, r.AverageDamageTakenFactor, 6);
        Assert.Equal((1 - expectedAvgTaken) * 100, r.SurvivalValuePercent, 6);
        // 生存 = 受到怪物十类伤害的平均值 = 平均承伤系数 × 100%（以怪物每类伤害各为 100% 计）；等效平均减伤率 = 100% − 该值
        Assert.Equal(expectedAvgTaken * 100, r.AverageDamageTakenPercent, 6);
        Assert.Equal(100 - r.AverageDamageTakenPercent, r.SurvivalValuePercent, 6);
        Assert.Equal(r.Types.Average(t => t.DamageTakenFactor) * 100, r.AverageDamageTakenPercent, 6);

        // 极限高护甲：非物理先乘 60%（约 0.6*(1/0.9)=0.6667），若误先封顶 80% 再乘 60% 会得到 0.48
        SurvivalValueResult high = Calc(1_000_000_000);
        double highRaw = high.ArmorValue / (0.9 * high.ArmorValue + 30000);
        Assert.Equal(highRaw * 0.6 * 100, high.ArmorNonPhysReductionPercent, 4);
        Assert.True(high.ArmorPhysReductionPercent <= 80.0 + 1e-9);
    }

    [Fact]
    public void Resistances_ApplyToNonPhysicalOnly_AndCapAt90_IgnoreDefault60Cap()
    {
        SurvivalValueResult r = Calc(0, "+120% 火焰抗性", "+50% 冰霜抗性", "-20% 闪电抗性");
        // 用户规则：抗性最高上限 90%，多少就是减伤多少（不受四抗行默认 60 基础 cap 影响，但受 90 硬上限）
        Assert.Equal(90, r.EffectiveResistanceReductionPercent[SurvivalDamageElement.Fire], 6);
        Assert.Equal(50, r.EffectiveResistanceReductionPercent[SurvivalDamageElement.Cold], 6);
        Assert.Equal(-20, r.EffectiveResistanceReductionPercent[SurvivalDamageElement.Lightning], 6);

        Assert.Equal(1.0, r.TypeOf(SurvivalDamageElement.Physical, SurvivalDamageForm.Hit).DamageTakenFactor, 6);
        Assert.Equal(0.10, r.TypeOf(SurvivalDamageElement.Fire, SurvivalDamageForm.Hit).DamageTakenFactor, 6);
        Assert.Equal(0.50, r.TypeOf(SurvivalDamageElement.Cold, SurvivalDamageForm.Dot).DamageTakenFactor, 6);
        Assert.Equal(1.20, r.TypeOf(SurvivalDamageElement.Lightning, SurvivalDamageForm.Hit).DamageTakenFactor, 6);
    }

    [Fact]
    public void ThreeReductionKinds_MultiplyIndependently_AndSameKindMultiplies()
    {
        SurvivalValueResult r = Calc(0,
            "-20% 受到的伤害", "额外 -10% 受到的伤害",
            "-10% 受到的击中伤害", "额外 -10% 受到击中伤害",
            "-25% 受到的持续伤害",
            "被诅咒的敌人额外 -50% 受到的击中伤害"); // 含「敌人」排除

        Assert.Equal(0.8 * 0.9, r.GeneralReductionFactor, 6);
        Assert.Equal(0.9 * 0.9, r.HitReductionFactor, 6);
        Assert.Equal(0.75, r.DotReductionFactor, 6);

        // 物理持续 = M_all * M_dot（无护甲无抗性）
        Assert.Equal(0.72 * 0.75, r.TypeOf(SurvivalDamageElement.Physical, SurvivalDamageForm.Dot).DamageTakenFactor, 6);
        // 物理击中 = M_all * M_hit
        Assert.Equal(0.72 * 0.81, r.TypeOf(SurvivalDamageElement.Physical, SurvivalDamageForm.Hit).DamageTakenFactor, 6);
    }

    [Fact]
    public void Conversion_UsesTargetMitigation_KeepsForm_AndIgnoresNonShouDaoOrSkillText()
    {
        SurvivalValueResult r = Calc(30000, "40% 受到的物理伤害转化为火焰伤害", "+50% 火焰抗性");
        double raw = 30000.0 / 57000.0;
        double armorPhys = Math.Min(0.8, raw);
        double armorNonPhys = Math.Min(0.8, raw * 0.6);

        // 物理击中：0.6 按物理，0.4 按火焰击中（非物理护甲 60% + 火抗 50%）
        double expectedHit = 0.6 * (1 - armorPhys) + 0.4 * (1 - armorNonPhys) * 0.5;
        Assert.Equal(expectedHit, r.TypeOf(SurvivalDamageElement.Physical, SurvivalDamageForm.Hit).DamageTakenFactor, 6);

        // 物理持续转 40% 火：保留持续形式，持续不吃护甲，只 0.4 部分吃 50% 火抗
        Assert.Equal(0.6 + 0.4 * 0.5, r.TypeOf(SurvivalDamageElement.Physical, SurvivalDamageForm.Dot).DamageTakenFactor, 6);

        // 不带「受到」或「该技能」的输出转换不计入生存
        SurvivalValueResult outConv = Calc(0, "100% 物理伤害转化为火焰伤害", "+50% 火焰抗性", "该技能 100% 物理伤害转化为闪电伤害");
        Assert.Equal(1.0, outConv.TypeOf(SurvivalDamageElement.Physical, SurvivalDamageForm.Hit).DamageTakenFactor, 6);
        Assert.Empty(outConv.Conversions);
    }

    [Fact]
    public void Conversion_Over100_ScalesProportionally_AndDoesNotChain()
    {
        // 物理→火 80% + 物理→冰 40%：总和 120% 等比缩放为 火 2/3、冰 1/3，未转换 0
        SurvivalValueResult scaled = Calc(0, "80% 受到的物理伤害转化为火焰伤害", "40% 受到的物理伤害转化为冰冷伤害",
            "+40% 火焰抗性", "+20% 冰冷抗性");
        // 火承伤 0.6、冰承伤 0.8：D = (2/3)*0.6 + (1/3)*0.8 = 0.666666...
        Assert.Equal((2.0 / 3) * 0.6 + (1.0 / 3) * 0.8, scaled.TypeOf(SurvivalDamageElement.Physical, SurvivalDamageForm.Hit).DamageTakenFactor, 6);

        // 物理→腐蚀 100%，同时腐蚀→火 100%：不连锁，物理全变腐蚀（腐蚀抗性 80% → 0.2），而非变火
        SurvivalValueResult noChain = Calc(0, "100% 受到的物理伤害转化为腐蚀伤害", "100% 受到的腐蚀伤害转化为火焰伤害",
            "+80% 腐蚀抗性", "+50% 火焰抗性");
        Assert.Equal(0.2, noChain.TypeOf(SurvivalDamageElement.Physical, SurvivalDamageForm.Hit).DamageTakenFactor, 6);
        Assert.Equal(0.5, noChain.TypeOf(SurvivalDamageElement.Erosion, SurvivalDamageForm.Hit).DamageTakenFactor, 6);
    }

    [Fact]
    public void Conversion_CompoundSourcesExpand_AndRandomElementSplitsEvenly()
    {
        // 随机元素：30% 物理伤害均分转火/冰/电
        SurvivalValueResult rnd = Calc(0, "30% 受到的物理伤害转化为随机元素伤害",
            "+60% 火焰抗性", "+30% 冰霜抗性"); // 火 K=0.4，冰 K=0.7，电 K=1.0，均值 = 2.1/3 = 0.7
        Assert.Equal(0.7 * 1.0 + 0.3 * 0.7, rnd.TypeOf(SurvivalDamageElement.Physical, SurvivalDamageForm.Hit).DamageTakenFactor, 6);

        // 复合源「物理和元素」= 物理+火+冰+电 四类各转 20% 给腐蚀（腐蚀抗性 40% → K=0.6），不含腐蚀自身
        SurvivalValueResult comp = Calc(0, "20% 受到的物理和元素伤害转化为腐蚀伤害", "+40% 腐蚀抗性", "+20% 火焰抗性");
        Assert.Equal(0.8 * 1.0 + 0.2 * 0.6, comp.TypeOf(SurvivalDamageElement.Physical, SurvivalDamageForm.Hit).DamageTakenFactor, 6);
        Assert.Equal(0.8 * 0.8 + 0.2 * 0.6, comp.TypeOf(SurvivalDamageElement.Fire, SurvivalDamageForm.Hit).DamageTakenFactor, 6);
        // 腐蚀自身未被列为源，保持只吃自身抗性（腐蚀抗 40% → K=0.6，无转走）
        Assert.Equal(0.6, comp.TypeOf(SurvivalDamageElement.Erosion, SurvivalDamageForm.Hit).DamageTakenFactor, 6);
    }

    [Fact]
    public void TalentNodeMultiplier_ScalesReductionPercent()
    {
        BuildAffixList list = new(
            new[]
            {
                new BuildAffixGroup("天赋", "天赋", "天赋树", "", "#FFF",
                    new[] { new BuildAffixLine("小型天赋", "3/3 点", "天赋点", "额外 -5% 受到的伤害", IsEmpty: false) })
            },
            Array.Empty<BuildAffixTab>(), 1, 1, 0);
        SurvivalValueResult r = SurvivalValueCalculator.Calculate(0, ResistanceCalculator.Calculate(90, list), list);
        // 3 点放大：5% * 3 = 15% 减伤 → M_all = 0.85
        Assert.Equal(0.85, r.GeneralReductionFactor, 6);
    }

    [Fact]
    public void EffectiveLifePool_IsPoolDividedByTypeDamageTakenFactor()
    {
        double armor = 30000;
        double armorRaw = armor / (0.9 * armor + 30000);
        double mAll = 0.8; // -20% 受到的伤害
        SurvivalValueResult r = SurvivalValueCalculator.Calculate(
            armor, ResistanceCalculator.Calculate(90, ListOf("+50% 火焰抗性", "-20% 受到的伤害")),
            ListOf("+50% 火焰抗性", "-20% 受到的伤害"), effectiveLifePool: 20000);

        Assert.Equal(10, r.Types.Count);
        foreach (SurvivalDamageTypeResult t in r.Types)
        {
            Assert.Equal(20000 / t.DamageTakenFactor, t.EffectiveLifePool, 6);
        }

        // 承伤 = 十类一击致死线（有效生命池 ÷ 承伤系数）的平均值
        Assert.Equal(r.Types.Average(t => 20000 / t.DamageTakenFactor), r.AverageLethalDamage, 6);

        SurvivalDamageTypeResult fireDot = r.TypeOf(SurvivalDamageElement.Fire, SurvivalDamageForm.Dot);
        Assert.Equal(0.5 * mAll, fireDot.DamageTakenFactor, 6);
        Assert.Equal(50000, fireDot.EffectiveLifePool, 6);

        SurvivalDamageTypeResult fireHit = r.TypeOf(SurvivalDamageElement.Fire, SurvivalDamageForm.Hit);
        double expectedFireHitD = (1 - armorRaw * 0.6) * 0.5 * mAll;
        Assert.Equal(expectedFireHitD, fireHit.DamageTakenFactor, 6);
        Assert.Equal(20000 / expectedFireHitD, fireHit.EffectiveLifePool, 6);
    }

    [Fact]
    public void EffectiveLifePool_UsesPostConversionFactor_AndInfinityWhenFullyReduced()
    {
        BuildAffixList convList = ListOf("40% 受到的物理伤害转化为火焰伤害", "+50% 火焰抗性");
        SurvivalValueResult conv = SurvivalValueCalculator.Calculate(
            0, ResistanceCalculator.Calculate(90, convList), convList, effectiveLifePool: 10000);

        // 物理击中：60% 剩余按物理承伤 0.6，40% 转火焰承伤 0.4*0.5=0.2 → D = 0.8
        Assert.Equal(0.8, conv.TypeOf(SurvivalDamageElement.Physical, SurvivalDamageForm.Hit).DamageTakenFactor, 6);
        Assert.Equal(12500, conv.TypeOf(SurvivalDamageElement.Physical, SurvivalDamageForm.Hit).EffectiveLifePool, 6);

        BuildAffixList immuneList = ListOf("-100% 受到的伤害");
        SurvivalValueResult immune = SurvivalValueCalculator.Calculate(
            0, ResistanceCalculator.Calculate(90, immuneList), immuneList, effectiveLifePool: 10000);
        Assert.All(immune.Types, t =>
        {
            Assert.Equal(0, t.DamageTakenFactor, 9);
            Assert.True(double.IsPositiveInfinity(t.EffectiveLifePool));
        });
        // 任一类完全免疫（致死线 +∞）时，十类平均承伤同样记为 +∞
        Assert.True(double.IsPositiveInfinity(immune.AverageLethalDamage));
    }

    [Fact]
    public void AverageLethalDamage_IsMeanOfTenOneShotThresholds_IncludingDot()
    {
        // 无任何减伤、有效生命池 1000：十类承伤系数均为 1 → 每类一击致死线 1000 → 承伤 = 1000
        SurvivalValueResult plain = SurvivalValueCalculator.Calculate(
            0, ResistanceCalculator.Calculate(90, BuildAffixList.Empty), BuildAffixList.Empty, effectiveLifePool: 1000);
        Assert.Equal(1000, plain.AverageLethalDamage, 6);

        // 护甲 30000 + 50% 火焰抗性、有效生命池 20000：十类一击致死线 X = 20000 ÷ D（含 5 类持续伤害）
        double armor = 30000;
        double raw = armor / (0.9 * armor + 30000);
        BuildAffixList list = ListOf("+50% 火焰抗性");
        SurvivalValueResult r = SurvivalValueCalculator.Calculate(
            armor, ResistanceCalculator.Calculate(90, list), list, effectiveLifePool: 20000);

        double[] expected =
        {
            20000 / (1 - raw),                   // 物理击中：只吃物理护甲减伤
            20000 / ((1 - raw * 0.6) * 0.5),     // 火焰击中：非物理护甲 60% + 50% 火抗
            20000 / (1 - raw * 0.6),             // 冰霜击中
            20000 / (1 - raw * 0.6),             // 闪电击中
            20000 / (1 - raw * 0.6),             // 腐蚀击中
            20000 / 1.0,                         // 物理持续：不吃护甲与抗性
            20000 / 0.5,                         // 火焰持续：只吃 50% 火抗
            20000 / 1.0,                         // 冰霜持续
            20000 / 1.0,                         // 闪电持续
            20000 / 1.0,                         // 腐蚀持续
        };
        Assert.Equal(expected.Average(), r.AverageLethalDamage, 6);
        Assert.Equal(r.Types.Average(t => t.EffectiveLifePool), r.AverageLethalDamage, 6);

        // 持续伤害计入：只按五类击中平均会明显高于十类平均（物理 / 冰霜 / 闪电 / 腐蚀持续不吃护甲，致死线更低）
        double hitOnly = r.Types.Where(t => t.Form == SurvivalDamageForm.Hit).Average(t => t.EffectiveLifePool);
        Assert.True(hitOnly > r.AverageLethalDamage + 1);
    }
}
