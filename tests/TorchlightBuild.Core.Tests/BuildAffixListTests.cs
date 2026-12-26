using TorchlightBuild.Core;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Memories;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>校验「计算」页的词缀总览收集器：追忆 1 / 2 / 3 的 5 个词条位（含空位）、文本与统计。</summary>
public class BuildAffixListTests
{
    private static readonly MemoryDatabase Db = MemoryDatabase.Default;

    private static MemoryAffixDefinition Affix(MemoryKind kind, MemoryAffixSlot slot, string name)
        => Db[kind].PoolOf(slot).First(a => a.Name == name);

    private static Hero Hero(string id) => HeroDatabase.Default.Find(id) ?? throw new InvalidOperationException(id);

    [Fact]
    public void Build_EmptyMemories_ListsThreeMemoriesWithFiveEmptySlotsEach()
    {
        var state = new BuildState();

        BuildAffixList list = BuildAffixListBuilder.Build(state);

        Assert.Equal(3, list.ItemCount);
        Assert.Equal(0, list.AffixCount);
        Assert.Equal(15, list.EmptySlotCount);
        Assert.Equal(3, list.Groups.Count);

        Assert.Equal(
            new[] { "角色", "角色", "角色" },
            list.Groups.Select(g => g.SourceTab));
        Assert.Equal(
            new[] { "追忆 1 · 本源的追忆", "追忆 2 · 守己的追忆", "追忆 3 · 奋进的追忆" },
            list.Groups.Select(g => g.ItemTitle));

        foreach (BuildAffixGroup group in list.Groups)
        {
            Assert.Equal("追忆", group.SourceBadge);
            Assert.Equal(5, group.Lines.Count);
            Assert.All(group.Lines, line => Assert.True(line.IsEmpty));
            Assert.Equal(new[] { "基础", "固有 1", "固有 2", "随机 1", "随机 2" }, group.Lines.Select(l => l.SlotLabel));
            Assert.Equal(0, group.AffixCount);
            Assert.Equal(5, group.EmptySlotCount);
        }
    }

    [Fact]
    public void Build_FilledMemories_ListsSlotTierNameAndText()
    {
        var state = new BuildState();
        MemoryState origin = state.Memories.Origin;
        origin.SetRarity(MemoryRarity.Rare);
        origin.SetBaseAffix(Affix(MemoryKind.Origin, MemoryAffixSlot.Base, "力量"));
        origin.SetInherent(0, Affix(MemoryKind.Origin, MemoryAffixSlot.Inherent, "暴击伤害"), 0);
        origin.SetInherent(1, Affix(MemoryKind.Origin, MemoryAffixSlot.Inherent, "英雄特性等级"), 0);
        origin.SetRandom(0, Affix(MemoryKind.Origin, MemoryAffixSlot.Random, "攻击暴击值"), 2);

        BuildAffixList list = BuildAffixListBuilder.Build(state);
        BuildAffixGroup group = list.Groups[0];

        Assert.Equal(4, group.AffixCount);
        Assert.Equal(1, group.EmptySlotCount);
        Assert.Equal(4, list.AffixCount);
        Assert.Equal(11, list.EmptySlotCount);
        Assert.Equal("稀有（紫）· 30 级 · 特性等级 +3", group.ItemSubtitle); // 30 级 +1 + 固有「+2 英雄特性等级」
        Assert.Equal(MemoryRarities.ColorHex(MemoryRarity.Rare), group.AccentHex);

        BuildAffixLine baseLine = group.Lines[0];
        Assert.False(baseLine.IsEmpty);
        Assert.Equal("基础", baseLine.SlotLabel);
        Assert.Equal("稀有", baseLine.TierBadge);
        Assert.Equal("力量", baseLine.Name);
        Assert.Equal("+70 力量", baseLine.Text);

        BuildAffixLine critDamage = group.Lines[1];
        Assert.Equal("固有 1", critDamage.SlotLabel);
        Assert.Equal("T1", critDamage.TierBadge);
        Assert.Equal("暴击伤害", critDamage.Name);
        // 默认取上限 roll（42）；改 roll 后展示所选数值
        Assert.Equal("+42% 暴击伤害", critDamage.Text);

        BuildAffixLine traitLevel = group.Lines[2];
        Assert.Equal("固有 2", traitLevel.SlotLabel);
        Assert.Equal("T1", traitLevel.TierBadge);
        Assert.Equal("英雄特性等级", traitLevel.Name);
        Assert.Equal("+2 英雄特性等级", traitLevel.Text);

        BuildAffixLine critValue = group.Lines[3];
        Assert.Equal("随机 1", critValue.SlotLabel);
        Assert.Equal("T2", critValue.TierBadge);
        Assert.Equal("攻击暴击值", critValue.Name);
        Assert.Equal("+60% 攻击暴击值", critValue.Text);

        // 未选的第 5 个词条位保持空位占位
        Assert.True(group.Lines[4].IsEmpty);
        Assert.Equal("随机 2", group.Lines[4].SlotLabel);
    }

    [Fact]
    public void Build_BaseAffixLine_FollowsMemoryLevelAndRarity()
    {
        var state = new BuildState();
        MemoryState origin = state.Memories.Origin;
        origin.SetBaseAffix(Affix(MemoryKind.Origin, MemoryAffixSlot.Base, "力量"));

        MemoryAffixDefinition strength = Affix(MemoryKind.Origin, MemoryAffixSlot.Base, "力量");

        // 默认稀有 30 级：档位「稀有」（+70 力量），特性等级 +1
        BuildAffixGroup group = BuildAffixListBuilder.Build(state).Groups[0];
        Assert.Equal("稀有", group.Lines[0].TierBadge);
        Assert.Equal("+70 力量", group.Lines[0].Text);
        Assert.Equal("稀有（紫）· 30 级 · 特性等级 +1", group.ItemSubtitle);

        // 卓越 40 级：稀有度改为卓越 → 档位「卓越」（+90 力量），特性等级仍 +1
        origin.SetRarity(MemoryRarity.Excellent);
        group = BuildAffixListBuilder.Build(state).Groups[0];
        Assert.Equal(40, origin.Level);
        Assert.Equal("卓越", group.Lines[0].TierBadge);
        Assert.Equal($"+{strength.ValueForRarity(MemoryRarity.Excellent)} 力量", group.Lines[0].Text);
        Assert.Equal("+90 力量", group.Lines[0].Text);
        Assert.Equal("卓越（金）· 40 级 · 特性等级 +1", group.ItemSubtitle);

        // 至臻 50 级：档位「至臻」（+110 力量），特性等级 +2
        origin.SetRarity(MemoryRarity.Pinnacle);
        group = BuildAffixListBuilder.Build(state).Groups[0];
        Assert.Equal("至臻", group.Lines[0].TierBadge);
        Assert.Equal("+110 力量", group.Lines[0].Text);
        Assert.Equal("至臻（红）· 50 级 · 特性等级 +2", group.ItemSubtitle);
    }

    [Fact]
    public void Build_TabsGroupItemsBySourceTab_ThreeLevelHierarchy()
    {
        var state = new BuildState();
        MemoryState origin = state.Memories.Origin;
        origin.SetRarity(MemoryRarity.Rare);
        origin.SetBaseAffix(Affix(MemoryKind.Origin, MemoryAffixSlot.Base, "力量"));
        origin.SetInherent(0, Affix(MemoryKind.Origin, MemoryAffixSlot.Inherent, "暴击伤害"), 0);
        state.Memories.Discipline.SetBaseAffix(Affix(MemoryKind.Discipline, MemoryAffixSlot.Base, "最大生命"));

        BuildAffixList list = BuildAffixListBuilder.Build(state);

        // 第一级：来源页签（当前仅接入角色页）
        BuildAffixTab tab = Assert.Single(list.Tabs);
        Assert.Equal("角色", tab.TabLabel);

        // 第二级：页签下的实际物品，顺序与 Groups 一致
        Assert.Equal(
            list.Groups.Select(g => g.ItemTitle),
            tab.Groups.Select(g => g.ItemTitle));
        Assert.Equal(new[] { "追忆 1 · 本源的追忆", "追忆 2 · 守己的追忆", "追忆 3 · 奋进的追忆" },
            tab.Groups.Select(g => g.ItemTitle));

        // 第三级：物品上的词条（每件 5 个词条位）
        Assert.All(tab.Groups, g => Assert.Equal(5, g.Lines.Count));

        // 页签统计与总览一致
        Assert.Equal(3, tab.ItemCount);
        Assert.Equal(3, tab.AffixCount);
        Assert.Equal(12, tab.EmptySlotCount);
        Assert.Equal(list.ItemCount, tab.ItemCount);
        Assert.Equal(list.AffixCount, tab.AffixCount);
        Assert.Equal(list.EmptySlotCount, tab.EmptySlotCount);

        // 空列表没有页签
        Assert.Empty(BuildAffixList.Empty.Tabs);
    }

    [Fact]
    public void Build_SlotZeroIsNotListed_AndDoesNotAffectCounts()
    {
        var state = new BuildState();
        state.Memories.Discipline.SetRarity(MemoryRarity.Excellent);
        state.Memories.Discipline.SetBaseAffix(Affix(MemoryKind.Discipline, MemoryAffixSlot.Base, "最大生命"));
        state.Memories.Discipline.SetInherent(0, Affix(MemoryKind.Discipline, MemoryAffixSlot.Inherent, "最大生命"), 0);

        BuildAffixList list = BuildAffixListBuilder.Build(state);

        Assert.DoesNotContain(list.Groups, g => g.ItemTitle.StartsWith("追忆 0", StringComparison.Ordinal));
        Assert.Equal(new[] { 1, 2, 3 }, list.Groups.Select(g => g.ItemTitle[3] - '0'));
        Assert.Equal(3, list.ItemCount);

        BuildAffixGroup discipline = list.Groups[1];
        Assert.Equal("追忆 2 · 守己的追忆", discipline.ItemTitle);
        Assert.Equal("卓越（金）· 40 级 · 特性等级 +1", discipline.ItemSubtitle);
        Assert.Equal("+330 最大生命", discipline.Lines[0].Text);
        Assert.Equal("卓越", discipline.Lines[0].TierBadge);
        Assert.Equal(2, discipline.AffixCount);
        Assert.Equal(2, list.AffixCount);
        Assert.Equal(13, list.EmptySlotCount);
    }

    [Fact]
    public void Build_SelectedHeroTraits_AreListedAsAffixLinesUnderCharacterTab()
    {
        var state = new BuildState();
        Hero anger = Hero("Anger");
        var selection = new HeroTraitSelection(anger, 90, state.IsMemoryCarried);
        state.HeroTraits = selection;

        HeroTraitGroup group45 = anger.ChoiceGroups.Single(g => g.RequiredLevel == 45);
        HeroTrait chosen45 = group45.Traits[0];
        Assert.True(selection.Select(chosen45.Id));

        BuildAffixList list = BuildAffixListBuilder.Build(state);
        BuildAffixGroup traitGroup = list.Groups[0];

        Assert.Equal("角色", traitGroup.SourceTab);
        Assert.Equal("特性", traitGroup.SourceBadge);
        Assert.Equal($"英雄特性 · {anger.DisplayName}", traitGroup.ItemTitle);
        Assert.Contains("四选一特性", traitGroup.ItemSubtitle);
        Assert.Contains("基础特性 + 已点亮 2 个", traitGroup.ItemSubtitle); // 基础 + 45 级所选 + 60 级唯一候选（自动）

        IReadOnlyList<HeroTrait> active = selection.ActiveTraits;
        Assert.Equal(active.Count, traitGroup.Lines.Count);
        Assert.Equal(active.Count, traitGroup.AffixCount);
        Assert.Equal(0, traitGroup.EmptySlotCount);
        Assert.Equal(active.Select(t => t.Name), traitGroup.Lines.Select(l => l.Name));
        Assert.All(traitGroup.Lines, l => Assert.False(l.IsEmpty));

        // 基础特性固定 1 级
        BuildAffixLine baseLine = traitGroup.Lines.Single(l => l.Name == anger.BaseTrait!.Name);
        Assert.Equal("基础", baseLine.SlotLabel);
        Assert.Equal("Lv.1", baseLine.TierBadge);
        Assert.Equal(string.Join("\n", anger.BaseTrait!.LinesAt(1)), baseLine.Text);

        // 45 级所选特性：等级 = 基础 1 + 本源追忆加成（默认稀有 30 级 +1 → Lv.2），文本取对应档位
        BuildAffixLine line45 = traitGroup.Lines.Single(l => l.Name == chosen45.Name);
        Assert.Equal("45 级", line45.SlotLabel);
        Assert.Equal(2, state.TraitRankFor(chosen45));
        Assert.Equal("Lv.2", line45.TierBadge);
        Assert.Equal(string.Join("\n", chosen45.LinesAt(2)), line45.Text);

        // 追忆升到至臻 50 级（+2）→ 特性等级 3
        state.Memories.Origin.SetRarity(MemoryRarity.Pinnacle);
        BuildAffixLine upgraded = BuildAffixListBuilder.Build(state).Groups[0]
            .Lines.Single(l => l.Name == chosen45.Name);
        Assert.Equal(3, state.TraitRankFor(chosen45));
        Assert.Equal("Lv.3", upgraded.TierBadge);
        Assert.Equal(string.Join("\n", chosen45.LinesAt(3)), upgraded.Text);

        // 特性仍归在「角色」页签下，位于追忆之前
        BuildAffixTab tab = Assert.Single(list.Tabs);
        Assert.Equal("角色", tab.TabLabel);
        Assert.Equal(4, tab.ItemCount);
        Assert.StartsWith("英雄特性", tab.Groups[0].ItemTitle);
    }

    [Fact]
    public void Build_TreeHeroTraits_ListBaseAndSelectedNodesOnly()
    {
        var state = new BuildState();
        Hero thea = Hero("The_Ultimate_One");
        var selection = new HeroTraitSelection(thea, 90, state.IsMemoryCarried);
        state.HeroTraits = selection;

        HeroTrait available = thea.Traits.First(t => !t.IsBase && selection.GetState(t) == HeroTraitState.Available);
        Assert.True(selection.Select(available.Id));

        BuildAffixGroup traitGroup = BuildAffixListBuilder.Build(state).Groups[0];

        Assert.Contains("树状特性", traitGroup.ItemSubtitle);
        Assert.Equal(2, traitGroup.Lines.Count); // 基础特性 + 1 个已点亮节点
        BuildAffixLine nodeLine = traitGroup.Lines.Single(l => l.Name == available.Name);
        Assert.Equal($"{available.RequiredLevel} 级", nodeLine.SlotLabel);
        Assert.Equal($"Lv.{state.TraitRankFor(available)}", nodeLine.TierBadge);
        Assert.Equal(string.Join("\n", available.LinesAt(state.TraitRankFor(available))), nodeLine.Text);

        // 未点亮的节点不会列入
        HeroTrait unselected = thea.Traits.First(t => !t.IsBase && !selection.IsActive(t));
        Assert.DoesNotContain(traitGroup.Lines, l => l.Name == unselected.Name);
    }

    [Fact]
    public void Build_WithoutHeroTraits_HasNoTraitGroup()
    {
        var state = new BuildState();
        BuildAffixList list = BuildAffixListBuilder.Build(state);

        Assert.DoesNotContain(list.Groups, g => g.SourceBadge == "特性");
        Assert.Equal(3, list.ItemCount);
    }
}
