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

        // 修复前：怒火/顾此失彼文本被误解析为额外伤害 -63.49%、移动速度 +0.1%。
        // 现在只应出现 AngerTraitCalculator 的意图贡献（每点怒气 +44% 额外伤害、顾此失彼 -80%、每点怒气 +20% 移速），
        // 不再出现 -63.49% 等旧误解析值；特性和范围行不应有文本误解析贡献。
        Assert.Contains(stats[CalcAffixStatRow.ExtraDamageBonus].Contributions, c => c.CustomLabel == "怒气增伤" && c.Value == 44);
        Assert.Contains(stats[CalcAffixStatRow.ExtraDamageBonus].Contributions, c => c.AffixName == "顾此失彼" && c.Value == -80);
        Assert.DoesNotContain(stats[CalcAffixStatRow.ExtraDamageBonus].Contributions, c => Math.Abs(c.Value + 63.49) < 0.01);
        Assert.Single(stats[CalcAffixStatRow.MoveSpeed].Contributions);
        Assert.Equal(20, stats[CalcAffixStatRow.MoveSpeed].PercentTotal, 6);
        Assert.Empty(stats[CalcAffixStatRow.SkillRange].Contributions);
        Assert.Empty(stats[CalcAffixStatRow.DamageBonus].Contributions);
    }

    [Fact]
    public void SeethingSilhouette_Trait_Text_OnlyUses_Intended_Contributions()
    {
        var state = new BuildState { SelectedHeroId = "Seething_Silhouette", Rage = 50, IsBerserk = true };
        Hero hero = HeroDatabase.Default.Find("Seething_Silhouette")!;
        var selection = new HeroTraitSelection(hero, 90, state.IsMemoryCarried);
        selection.SelectDefaults();
        state.HeroTraits = selection;

        BuildAffixList list = BuildAffixListBuilder.Build(state);
        BuildAffixGroup traitGroup = Assert.Single(list.Groups, g => g.SourceBadge == "特性");
        Assert.Contains(traitGroup.Lines, l => l.Text.Contains("愠怒之灵", StringComparison.Ordinal));
        Assert.All(traitGroup.Lines, l => Assert.False(l.IncludeInCalculation));

        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats =
            AffixStatCalculator.Calculate(state, list);

        // 50 怒气、暴气：有效怒气 100 → 每 5 点 +1% 攻速 = +20%；基础暴气额外 +10%；献身移速 -30%。
        Assert.Contains(stats[CalcAffixStatRow.AttackSpeed].Contributions,
            c => c.CustomLabel == "怒气攻速" && c.Value == 20);
        Assert.Contains(stats[CalcAffixStatRow.CoreOutput].Contributions,
            c => c.CustomLabel == "暴气增伤" && c.Value == 10);
        Assert.Contains(stats[CalcAffixStatRow.MoveSpeed].Contributions,
            c => c.CustomLabel == "献身仪典" && c.Value == -30);
        Assert.DoesNotContain(stats[CalcAffixStatRow.MoveSpeed].Contributions, c => c.Value > 1000);
    }

    [Fact]
    public void RangerOfGlory_Trait_Text_OnlyUses_Intended_Contributions()
    {
        var state = new BuildState { SelectedHeroId = "Ranger_of_Glory" };
        Hero hero = HeroDatabase.Default.Find("Ranger_of_Glory")!;
        var selection = new HeroTraitSelection(hero, 90, state.IsMemoryCarried);
        selection.SelectDefaults();
        state.HeroTraits = selection;

        BuildAffixList list = BuildAffixListBuilder.Build(state);
        BuildAffixGroup traitGroup = Assert.Single(list.Groups, g => g.SourceBadge == "特性");
        Assert.Contains(traitGroup.Lines, l => l.Text.Contains("初始弹匣容量", StringComparison.Ordinal));
        Assert.All(traitGroup.Lines, l => Assert.False(l.IncludeInCalculation));

        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats =
            AffixStatCalculator.Calculate(state, list);

        // 枪1 的特性文本不能被通用正则误算成伤害 / 攻速 / 范围；专项行由 RangerOfGloryCalculator 填充。
        Assert.DoesNotContain(stats[CalcAffixStatRow.DamageBonus].Contributions,
            c => c.ItemTitle.Contains("英雄特性 · 圣枪", StringComparison.Ordinal));
        Assert.DoesNotContain(stats[CalcAffixStatRow.AttackSpeed].Contributions,
            c => c.ItemTitle.Contains("英雄特性 · 圣枪", StringComparison.Ordinal));
        Assert.DoesNotContain(stats[CalcAffixStatRow.SkillRange].Contributions,
            c => c.ItemTitle.Contains("英雄特性 · 圣枪", StringComparison.Ordinal));
    }

    [Fact]
    public void LethalFlash_Trait_Text_OnlyUses_Intended_Contributions()
    {
        var state = new BuildState { SelectedHeroId = "Lethal_Flash" };
        Hero hero = HeroDatabase.Default.Find("Lethal_Flash")!;
        var selection = new HeroTraitSelection(hero, 90, state.IsMemoryCarried);
        selection.SelectDefaults();
        state.HeroTraits = selection;

        BuildAffixList list = BuildAffixListBuilder.Build(state);
        BuildAffixGroup traitGroup = Assert.Single(list.Groups, g => g.SourceBadge == "特性");
        Assert.Contains(traitGroup.Lines, l => l.Text.Contains("初始弹匣容量", StringComparison.Ordinal));
        Assert.All(traitGroup.Lines, l => Assert.False(l.IncludeInCalculation));

        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats =
            AffixStatCalculator.Calculate(state, list);

        Assert.DoesNotContain(stats[CalcAffixStatRow.DamageBonus].Contributions,
            c => c.ItemTitle.Contains("英雄特性 · 圣枪", StringComparison.Ordinal));
        Assert.DoesNotContain(stats[CalcAffixStatRow.AttackSpeed].Contributions,
            c => c.ItemTitle.Contains("英雄特性 · 圣枪", StringComparison.Ordinal));
        Assert.DoesNotContain(stats[CalcAffixStatRow.SkillRange].Contributions,
            c => c.ItemTitle.Contains("英雄特性 · 圣枪", StringComparison.Ordinal));
    }

    [Fact]
    public void ZealotOfWar_Trait_Text_OnlyUses_Intended_Contributions()
    {
        var state = new BuildState { SelectedHeroId = "Zealot_of_War" };
        Hero hero = HeroDatabase.Default.Find("Zealot_of_War")!;
        var selection = new HeroTraitSelection(hero, 90, state.IsMemoryCarried);
        selection.SelectDefaults();
        state.HeroTraits = selection;

        BuildAffixList list = BuildAffixListBuilder.Build(state);
        BuildAffixGroup traitGroup = Assert.Single(list.Groups, g => g.SourceBadge == "特性");
        Assert.Contains(traitGroup.Lines, l => l.Text.Contains("基础装填时间为 0.8 秒", StringComparison.Ordinal));
        Assert.All(traitGroup.Lines, l => Assert.False(l.IncludeInCalculation));

        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats =
            AffixStatCalculator.Calculate(state, list);

        Assert.DoesNotContain(stats[CalcAffixStatRow.DamageBonus].Contributions,
            c => c.ItemTitle.Contains("英雄特性 · 圣枪", StringComparison.Ordinal));
        Assert.DoesNotContain(stats[CalcAffixStatRow.AttackSpeed].Contributions,
            c => c.ItemTitle.Contains("英雄特性 · 圣枪", StringComparison.Ordinal));
    }

    [Fact]
    public void WindStalker_Trait_Text_OnlyUses_Intended_Contributions()
    {
        var state = new BuildState { SelectedHeroId = "Wind_Stalker" };
        Hero hero = HeroDatabase.Default.Find("Wind_Stalker")!;
        var selection = new HeroTraitSelection(hero, 90, state.IsMemoryCarried);
        selection.SelectDefaults();
        state.HeroTraits = selection;

        BuildAffixList list = BuildAffixListBuilder.Build(state);
        BuildAffixGroup traitGroup = Assert.Single(list.Groups, g => g.SourceBadge == "特性");
        Assert.Contains(traitGroup.Lines, l => l.Text.Contains("每移动 1 米，获得一层追猎", StringComparison.Ordinal));
        Assert.All(traitGroup.Lines, l => Assert.False(l.IncludeInCalculation));

        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats =
            AffixStatCalculator.Calculate(state, list);

        Assert.DoesNotContain(stats[CalcAffixStatRow.DamageBonus].Contributions,
            c => c.ItemTitle.Contains("英雄特性 · 猫眼", StringComparison.Ordinal));
        Assert.DoesNotContain(stats[CalcAffixStatRow.AttackSpeed].Contributions,
            c => c.ItemTitle.Contains("英雄特性 · 猫眼", StringComparison.Ordinal));
    }
}
