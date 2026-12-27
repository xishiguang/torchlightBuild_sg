using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 英雄特性文本只用于展示；在专用特性计算器接入前，不得被生命/护盾/抗性/通用词缀等正则解析器当作普通词缀处理。
/// </summary>
public class HeroTraitParsingTests
{
    [Fact]
    public void Anger_Trait_Text_Does_Not_Produce_Generic_Affix_Contributions()
    {
        var state = new BuildState();
        Hero anger = HeroDatabase.Default.Find("Anger")!;
        var selection = new HeroTraitSelection(anger, 90, state.IsMemoryCarried);
        selection.SelectDefaults();
        state.HeroTraits = selection;

        // 确认确实有特性文本进入了词缀总览
        BuildAffixList list = BuildAffixListBuilder.Build(state);
        BuildAffixGroup traitGroup = Assert.Single(list.Groups, g => g.SourceBadge == "特性");
        Assert.Contains(traitGroup.Lines, l => l.Text.Contains("爆裂", StringComparison.Ordinal));
        Assert.All(traitGroup.Lines, l => Assert.False(l.IncludeInCalculation));

        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats =
            AffixStatCalculator.Calculate(state, list);

        // 修复前：怒火/顾此失彼文本被误解析为额外伤害 -63.49%、移动速度 +0.1%
        Assert.Empty(stats[CalcAffixStatRow.ExtraDamageBonus].Contributions);
        Assert.Equal(0, stats[CalcAffixStatRow.ExtraDamageBonus].ResultValue);
        Assert.Empty(stats[CalcAffixStatRow.MoveSpeed].Contributions);
        Assert.Equal(0, stats[CalcAffixStatRow.MoveSpeed].PercentTotal);
        Assert.Empty(stats[CalcAffixStatRow.SkillRange].Contributions);
        Assert.Empty(stats[CalcAffixStatRow.DamageBonus].Contributions);
    }
}
