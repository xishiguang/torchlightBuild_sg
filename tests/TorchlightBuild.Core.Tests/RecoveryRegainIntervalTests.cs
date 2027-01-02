using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>「额外 -N% 生命/护盾返还间隔」多条叠乘与明细贡献分类测试（用户口径 2027-01-02）。</summary>
public class RecoveryRegainIntervalTests
{
    [Fact]
    public void Extra_RegainInterval_Modifiers_Multiply_And_AreMarkedExtra()
    {
        var group = new BuildAffixGroup("天赋", "天赋板 3 · 德鲁伊", "德鲁伊", "", "#C478F2", new[]
        {
            new BuildAffixLine("传奇中型天赋", "1/1 点", "额外 -16% 返还间隔", "额外 -16% 返还间隔", false),
            new BuildAffixLine("核心天赋", "24 门槛", "额外 -50% 返还间隔", "额外 -50% 返还间隔", false),
            new BuildAffixLine("基础", "", "30% 生命返还", "30% 生命返还", false),
        });
        var list = new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, 1, 0);

        RecoveryCalculationResult result = RecoveryCalculator.Calculate(list, 2099.31, 0, 0);
        StatAffixResult life = result.LifeRegenPerSecond;

        // 0.5 × (1 − 16%) × (1 − 50%) = 0.21 秒（不是 0.5 × (1 − 66%) = 0.17 秒）
        Assert.Equal(0.21, result.LifeRegainIntervalSeconds, 6);
        Assert.Contains("间隔 0.21 秒", life.PercentSubText);
        Assert.Equal(0.21, ExtractDouble(life.PercentSubText), 6);
        // 默认已损失生命 50%（未封印生命 × 50%）
        double expectedRegainPerSecond = 0.30 * 2099.31 * 0.50 / 0.21;
        Assert.Equal(expectedRegainPerSecond, life.ResultValue, 2);
        Assert.Contains("已损比例 50%", life.PercentSubText);
        Assert.Contains("未封印生命", life.PercentSubText);

        // 手动调整已损失生命 80%
        var configured = RecoveryCalculator.Calculate(list, 2099.31, 0, 0, lostLifePercent: 80);
        Assert.Equal(0.30 * 2099.31 * 0.80 / 0.21, configured.LifeRegenPerSecond.ResultValue, 2);
        Assert.Contains("已损比例 80%", configured.LifeRegenPerSecond.PercentSubText);

        var intervalContribs = life.Contributions.Where(c => c.CustomLabel == "生命返还间隔").ToList();
        Assert.Equal(2, intervalContribs.Count);
        Assert.All(intervalContribs, c => Assert.Equal(StatAffixContributionKind.Extra, c.Kind));

        // 等效叠乘百分比 = (0.84 × 0.5 − 1) × 100% = −58%，而非百分点加算 −66%
        double factor = intervalContribs.Aggregate(1.0, (acc, c) => acc * (1.0 + c.TotalValue / 100.0));
        Assert.Equal(0.42, factor, 6);
        Assert.Equal(-58.0, (factor - 1.0) * 100.0, 6);
        Assert.Contains("叠乘", life.FormulaHint);
    }

    [Fact]
    public void AncientHatred_ConvertedInterval_BelongsToLifeRegainIntervalGroup()
    {
        // 「先古憎恶」把护盾返还间隔的额外 -8% 同步到生命返还间隔：属于「生命返还间隔」子类，
        // 与 -16% / -50% 一起叠乘（0.84 × 0.5 × 0.92 = 0.3864 → 间隔 0.1932 秒，等效 -61.36%），
        // 不另起「先古憎恶·生命返还间隔」分组。
        var group = new BuildAffixGroup("天赋", "天赋板 3 · 德鲁伊", "德鲁伊", "", "#C478F2", new[]
        {
            new BuildAffixLine("传奇中型天赋", "1/1 点", "额外 -16% 返还间隔", "额外 -16% 返还间隔", false),
            new BuildAffixLine("核心天赋", "24 门槛", "额外 -50% 返还间隔", "额外 -50% 返还间隔", false),
            new BuildAffixLine("先古憎恶", "", "额外 -8% 护盾返还间隔", "额外 -8% 护盾返还间隔", false),
        });
        var list = new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, 1, 0);
        HeroTraitSnapshot ancientHatred = new("", Array.Empty<ActiveHeroTrait>(), 0, false, 0)
        {
            HeroId = "Seething_Silhouette",
            SelectedRevivalAffixId = SeethingSilhouetteTraitCalculator.AncientHatredId,
        };

        RecoveryCalculationResult result = RecoveryCalculator.Calculate(list, 2099.31, 0, 0, heroTraits: ancientHatred);
        var intervalContribs = result.LifeRegenPerSecond.Contributions
            .Where(c => c.CustomLabel == "生命返还间隔").ToList();

        Assert.Equal(3, intervalContribs.Count);
        Assert.All(intervalContribs, c => Assert.Equal(StatAffixContributionKind.Extra, c.Kind));
        Assert.Contains(intervalContribs, c => c.Text.Contains("先古憎恶", StringComparison.Ordinal));
        Assert.DoesNotContain(result.LifeRegenPerSecond.Contributions,
            c => c.CustomLabel == "先古憎恶·生命返还间隔");
        Assert.Equal(0.5 * 0.84 * 0.5 * 0.92, result.LifeRegainIntervalSeconds, 6);
    }

    private static double ExtractDouble(string text)
    {
        var match = System.Text.RegularExpressions.Regex.Match(text, @"间隔\s*([\d.]+)\s*秒");
        return match.Success && double.TryParse(match.Groups[1].Value,
            System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double v)
            ? v : 0;
    }
}
