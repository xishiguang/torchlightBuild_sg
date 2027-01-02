using TorchlightBuild.Core;
using TorchlightBuild.Core.Equipment;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Memories;
using TorchlightBuild.Core.Skills;
using TorchlightBuild.Core.Talents;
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
        Assert.Equal("T2", critDamage.TierBadge); // 稀有最高 T2：默认 T1 被钳制到 T2
        Assert.Equal("暴击伤害", critDamage.Name);
        // 默认取上限 roll（26）；改 roll 后展示所选数值
        Assert.Equal("+26% 暴击伤害", critDamage.Text);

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

    [Fact]
    public void Build_EquippedItems_ListsOnlyEquippedWithTheirAffixes()
    {
        var state = new BuildState();
        EquipmentLoadout equipment = state.Equipment;
        EquipmentBaseDefinition ringBase = EquipmentBaseDatabase.Default.ByTypeId("ring")
            .First(b => b.RequiredLevel >= EquipmentViewModelMinLevel());
        EquipmentInstance worn = equipment.AddBase(ringBase.Id, itemLevel: 100);
        EquipmentInstance unworn = equipment.AddBase(ringBase.Id, itemLevel: 100);

        EquipmentAffixSet affixSet = worn.AffixSet!;
        EquipmentAffixDefinition prefix = affixSet.Prefixes.First(a => a.DefaultTier.Ranges.Count > 0);
        EquipmentAffixDefinition suffix = affixSet.Suffixes.First(a => a.Id != prefix.Id && a.Template != prefix.Template);
        Assert.True(worn.SetPrefix(0, prefix, prefix.DefaultTier.Tier));
        Assert.True(worn.SetSuffix(1, suffix, suffix.DefaultTier.Tier, suffix.DefaultTier.Ranges.Select(r => (r.Min + r.Max) / 2).ToArray()));
        Assert.True(worn.SetRollValues(EquipmentAffixCategory.Prefix, 0, prefix.DefaultTier.Ranges.Select(r => r.Min).ToArray()));

        Assert.True(equipment.Equip(worn.InstanceId, EquipmentLoadout.Ring1Slot));
        Assert.Null(equipment.GetEquipped(EquipmentLoadout.Ring2Slot));

        BuildAffixList list = BuildAffixListBuilder.Build(state);
        BuildAffixGroup group = Assert.Single(list.Groups, g => g.SourceTab == "装备");

        Assert.Equal("戒指1", group.SourceBadge);
        Assert.Equal($"戒指1 · {worn.DisplayName}", group.ItemTitle);
        Assert.Equal(EquipmentRarity.Crafted.ColorHex(), group.AccentHex);
        Assert.Equal(worn.InherentAffixes.Count + 2 + 3 + 3, group.Lines.Count);
        Assert.DoesNotContain(list.Groups, g => g.ItemTitle.Contains(unworn.InstanceId, StringComparison.Ordinal));

        BuildAffixLine prefixLine = group.Lines.Single(l => l.SlotLabel == "前缀 1");
        Assert.False(prefixLine.IsEmpty);
        Assert.Equal(prefix.DefaultTier.TierLabel, prefixLine.TierBadge);
        Assert.Equal(worn.Prefixes[0]!.DisplayText, prefixLine.Text);
        Assert.Equal(worn.Prefixes[0]!.DisplayText, prefix.DefaultTier.TextForValues(prefix.DefaultTier.Ranges.Select(r => r.Min).ToArray()));

        BuildAffixLine suffixLine = group.Lines.Single(l => l.SlotLabel == "后缀 2");
        Assert.Equal(suffix.DefaultTier.TierLabel, suffixLine.TierBadge);
        Assert.Equal(worn.Suffixes[1]!.DisplayText, suffixLine.Text);

        Assert.True(group.Lines.Single(l => l.SlotLabel == "前缀 2").IsEmpty);
        Assert.True(group.Lines.Single(l => l.SlotLabel == "后缀 1").IsEmpty);

        // 卸下后不再列入计算页
        Assert.NotNull(equipment.Unequip(EquipmentLoadout.Ring1Slot));
        Assert.DoesNotContain(BuildAffixListBuilder.Build(state).Groups, g => g.SourceTab == "装备");
    }

    [Fact]
    public void Build_DualWield_Same_OneHand_ListsTwoSlotGroups_And_DoublesAffixContribution()
    {
        var state = new BuildState { Strength = 0 };
        EquipmentInstance weapon = state.Equipment.Add("claw");
        EquipmentAffixDefinition strPrefix = weapon.AffixSet!.Prefixes.First(a =>
            a.DefaultTier.Ranges.Count == 1 && a.DefaultTier.Text.EndsWith("力量", StringComparison.Ordinal));
        Assert.True(weapon.SetPrefix(0, strPrefix, strPrefix.DefaultTier.Tier));

        Assert.True(state.Equipment.Equip(weapon.InstanceId, EquipmentLoadout.Weapon1Slot));
        TorchlightBuild.Core.Calculation.StatAffixResult single = TorchlightBuild.Core.Calculation.AffixStatCalculator
            .Calculate(state, BuildAffixListBuilder.Build(state))[TorchlightBuild.Core.Calculation.CalcAffixStatRow.Strength];
        Assert.True(single.FlatTotal > 0, "所选力量前缀应被关联计算器识别");

        Assert.True(state.Equipment.Equip(weapon.InstanceId, EquipmentLoadout.Weapon2Slot));
        BuildAffixList list = BuildAffixListBuilder.Build(state);
        BuildAffixGroup[] equipGroups = list.Groups.Where(g => g.SourceTab == "装备").ToArray();
        Assert.Equal(2, equipGroups.Length);
        Assert.Equal("武器1", equipGroups[0].SourceBadge);
        Assert.Equal("武器2", equipGroups[1].SourceBadge);
        Assert.Equal($"武器1 · {weapon.DisplayName}", equipGroups[0].ItemTitle);
        Assert.Equal($"武器2 · {weapon.DisplayName}", equipGroups[1].ItemTitle);
        Assert.Equal(equipGroups[0].Lines.Count(l => !l.IsEmpty), equipGroups[1].Lines.Count(l => !l.IsEmpty));

        TorchlightBuild.Core.Calculation.StatAffixResult dual = TorchlightBuild.Core.Calculation.AffixStatCalculator
            .Calculate(state, list)[TorchlightBuild.Core.Calculation.CalcAffixStatRow.Strength];
        Assert.Equal(single.FlatTotal * 2, dual.FlatTotal, 6);
        Assert.Equal(single.PercentTotal * 2, dual.PercentTotal, 6);

        // 卸下武器2后恢复一份
        Assert.NotNull(state.Equipment.Unequip(EquipmentLoadout.Weapon2Slot));
        TorchlightBuild.Core.Calculation.StatAffixResult backToSingle = TorchlightBuild.Core.Calculation.AffixStatCalculator
            .Calculate(state, BuildAffixListBuilder.Build(state))[TorchlightBuild.Core.Calculation.CalcAffixStatRow.Strength];
        Assert.Equal(single.FlatTotal, backToSingle.FlatTotal, 6);
        Assert.Equal(single.PercentTotal, backToSingle.PercentTotal, 6);
    }

    [Fact]
    public void Legendary_PerAffix_Tier_Changes_UpdateBadges_And_LifeCalculation_When_Equipped()
    {
        var state = new BuildState();
        LegendaryEquipmentDefinition def = LegendaryEquipmentDatabase.Default.Find("boors-iron-crown")!;
        EquipmentInstance inst = state.Equipment.AddLegendary(def);
        Assert.True(state.Equipment.Equip(inst.InstanceId, EquipmentLoadout.HelmetSlot));

        int lifeIdx = def.Entries.ToList().FindIndex(e => e.Affix is not null && e.Affix.T1.Text.Contains("最大生命") && !e.Affix.T1.Text.Contains("%"));
        int otherIdx = Enumerable.Range(0, def.Entries.Count).First(i => i != lifeIdx && def.Entries[i].Affix is not null && def.Entries[i].Affix!.T1.Text != def.Entries[i].Affix!.T0.Text);
        Assert.True(lifeIdx >= 0 && otherIdx >= 0);

        BuildAffixGroup group = BuildAffixListBuilder.Build(state).Groups.Single(g => g.SourceTab == "装备");
        Assert.All(group.Lines, l => Assert.Equal("T1", l.TierBadge));
        double t1LifeFlat = TorchlightBuild.Core.Calculation.LifeCalculator.Calculate(state).FlatTotal;

        // 先只把非生命那条词缀切到 T0：生命不受影响，只有对应词条徽标变 T0
        Assert.True(inst.SetLegendaryEntryTier(otherIdx, LegendaryAffixTier.CorrodedTier));
        group = BuildAffixListBuilder.Build(state).Groups.Single(g => g.SourceTab == "装备");
        Assert.Equal("T0", group.Lines[otherIdx].TierBadge);
        Assert.Equal(def.Entries[otherIdx].Affix!.T0.TextForValues(null), group.Lines[otherIdx].Text);
        Assert.Equal("T1", group.Lines[lifeIdx].TierBadge);
        Assert.Equal(t1LifeFlat, TorchlightBuild.Core.Calculation.LifeCalculator.Calculate(state).FlatTotal, 6);
        Assert.NotEqual("混合档位", group.ItemSubtitle); // 占位副标题不会使用内部枚举串

        // 再把生命词缀切到 T0：词缀文本与生命计算同步更新（T1 区间上限 170 -> T0 固定 250）
        Assert.True(inst.SetLegendaryEntryTier(lifeIdx, LegendaryAffixTier.CorrodedTier));
        group = BuildAffixListBuilder.Build(state).Groups.Single(g => g.SourceTab == "装备");
        Assert.Equal("T0", group.Lines[lifeIdx].TierBadge);
        Assert.Equal(def.Entries[lifeIdx].Affix!.T0.TextForValues(null), group.Lines[lifeIdx].Text);
        Assert.Equal(250, TorchlightBuild.Core.Calculation.LifeCalculator.Calculate(state).FlatTotal - (t1LifeFlat - 170), 6);
    }

    [Fact]
    public void Legendary_Roll_Selection_Updates_BuildAffixList_And_LifeCalculation()
    {
        var state = new BuildState();
        LegendaryEquipmentDefinition def = LegendaryEquipmentDatabase.Default.Find("boors-iron-crown")!;
        EquipmentInstance inst = state.Equipment.AddLegendary(def);
        Assert.True(state.Equipment.Equip(inst.InstanceId, EquipmentLoadout.HelmetSlot));

        int lifeIdx = def.Entries.ToList().FindIndex(e => e.Affix is not null && e.Affix.T1.Text.Contains("最大生命") && !e.Affix.T1.Text.Contains("%"));
        LegendaryAffixTier t1 = def.Entries[lifeIdx].Affix!.T1;
        int rangeIdx = Enumerable.Range(0, t1.Ranges.Count).First(i => t1.Ranges[i].HasRange);
        double maxLife = t1.Ranges[rangeIdx].Max;
        double minLife = t1.Ranges[rangeIdx].RollValues().First();
        Assert.Equal(maxLife, LifeCalculator.Calculate(state).FlatTotal, 6);

        Assert.True(inst.SetLegendaryEntryRoll(lifeIdx, rangeIdx, minLife));

        BuildAffixGroup group = BuildAffixListBuilder.Build(state).Groups.Single(g => g.SourceTab == "装备");
        Assert.Equal(t1.TextForValues(inst.LegendaryEntryRollValuesAt(lifeIdx)), group.Lines[lifeIdx].Text);
        Assert.Equal(minLife, LifeCalculator.Calculate(state).FlatTotal, 6);
    }

    [Fact]
    public void Build_LoneWalkers_AuraChoice_Lists_Concrete_Aura_Line()
    {
        var state = new BuildState();
        LegendaryEquipmentDefinition def = LegendaryEquipmentDatabase.Default.Find("lone-walkers-boots")!;
        EquipmentInstance inst = state.Equipment.AddLegendary(def);
        Assert.True(state.Equipment.EquipAuto(inst.InstanceId));
        Assert.True(inst.SetLegendaryEntryChoice(0, 2));

        BuildAffixGroup group = BuildAffixListBuilder.Build(state).Groups.Single(g => g.SourceTab == "装备");
        Assert.Equal(4, group.Lines.Count);
        Assert.Equal("你拥有 20 级精密 深层苦痛", group.Lines[0].Text);
        Assert.Equal("T1", group.Lines[0].TierBadge);
        Assert.Equal("传奇词缀", group.Lines[0].Name);
        Assert.False(group.Lines[0].IsEmpty);
    }

    [Fact]
    public void Build_EquippedLegendary_ListsFixedTierAffixesWithAccent()
    {
        var state = new BuildState();
        LegendaryEquipmentDefinition legendary = LegendaryEquipmentDatabase.Default.Find("eternal-moon")!;
        EquipmentInstance instance = state.Equipment.AddLegendary(legendary, LegendaryAffixTier.CorrodedTier);
        Assert.True(state.Equipment.EquipAuto(instance.InstanceId));

        BuildAffixGroup group = Assert.Single(BuildAffixListBuilder.Build(state).Groups, g => g.SourceTab == "装备");
        Assert.Equal($"武器1 · {legendary.Name}", group.ItemTitle);
        Assert.Equal(EquipmentRarities.LegendaryColorHex, group.AccentHex);
        Assert.Equal(legendary.Entries.Count, group.Lines.Count);
        Assert.Equal(group.Lines.Count, group.AffixCount);
        Assert.Equal(0, group.EmptySlotCount);
        Assert.All(group.Lines, l => Assert.Equal("T0", l.TierBadge));
        Assert.Equal(legendary.Entries.Select(e => e.Affix is null ? e.Placeholder! : (e.Affix.FindTier("0") ?? e.Affix.T1).TextForValues(null)),
            group.Lines.Select(l => l.Text));
    }

    [Fact]
    public void BuildEquippedEquipmentGroups_MatchesEquippedAffixList_AndSkipsLibraryOnlyItems()
    {
        var state = new BuildState();
        LegendaryEquipmentDefinition moonDef = LegendaryEquipmentDatabase.Default.Find("eternal-moon")!;
        LegendaryEquipmentDefinition bootsDef = LegendaryEquipmentDatabase.Default.Find("lone-walkers-boots")!;
        EquipmentInstance moon = state.Equipment.AddLegendary(moonDef);
        EquipmentInstance boots = state.Equipment.AddLegendary(bootsDef);
        Assert.True(state.Equipment.EquipAutoIfSlotEmpty(moon.InstanceId));
        Assert.True(state.Equipment.EquipAutoIfSlotEmpty(boots.InstanceId));
        EquipmentInstance libraryOnly = state.Equipment.AddLegendary(moonDef);
        Assert.NotEqual(moon.InstanceId, libraryOnly.InstanceId);

        IReadOnlyList<BuildAffixGroup> equipped = BuildAffixListBuilder.BuildEquippedEquipmentGroups(state.Equipment);
        IReadOnlyList<BuildAffixGroup> fromList = BuildAffixListBuilder.Build(state).Groups
            .Where(g => g.SourceTab == "装备")
            .ToList();

        Assert.Equal(2, equipped.Count);
        Assert.Equal(fromList.Select(g => g.ItemTitle), equipped.Select(g => g.ItemTitle));
        Assert.Equal(fromList.Select(g => g.Lines.Count), equipped.Select(g => g.Lines.Count));
        Assert.Equal(1, equipped.Count(g => g.ItemTitle.Contains(moonDef.Name, StringComparison.Ordinal)));
        Assert.Equal(1, equipped.Count(g => g.ItemTitle.Contains(bootsDef.Name, StringComparison.Ordinal)));
        Assert.Equal(1, fromList.Count(g => g.ItemTitle.Contains(moonDef.Name, StringComparison.Ordinal)));
    }

    [Fact]
    public void Build_TalentChoices_ListsAllocatedNodesAndSelectedCores()
    {
        var state = new BuildState();
        TalentBoard godBoard = TalentDatabase.Default.Find("God_of_Might")!;
        TalentBoard advancedBoard = TalentDatabase.Default.Boards.First(b => !b.IsGod);

        // 1 号板：加小型节点到 12 点并选一个核心天赋
        TalentBoardAllocation first = state.Talents.SetBoard(1, godBoard);
        FillSmallNodes(first, targetPoints: 12, state.TalentPoints);
        Assert.True(first.TrySelectCore(godBoard.Tree.CoreNodes.First(c => c.RequiredPoints == 12).Id));

        // 2 号板：装入但未加点 → 不生成天赋分组
        state.Talents.SetBoard(2, advancedBoard);

        BuildAffixList list = BuildAffixListBuilder.Build(state);
        BuildAffixTab talentTab = Assert.Single(list.Tabs, t => t.TabLabel == "天赋");
        BuildAffixGroup group = Assert.Single(talentTab.Groups);

        Assert.Equal("天赋板 1", group.SourceBadge);
        Assert.Equal("天赋板 1 · 巨力之神", group.ItemTitle);
        Assert.StartsWith($"已投入 {first.Spent} 点 ·", group.ItemSubtitle);

        int expectedNodeCount = godBoard.Tree.Nodes.Count(n => first.PointsOf(n.Id) > 0 && !string.IsNullOrWhiteSpace(n.Description));
        int nodeLineCount = group.Lines.Count(l => l.SlotLabel != "核心天赋");
        Assert.Equal(expectedNodeCount, nodeLineCount);

        BuildAffixLine firstNode = group.Lines.First(l => l.SlotLabel != "核心天赋");
        TalentTreeNode node = godBoard.Tree.Nodes.First(n => first.PointsOf(n.Id) > 0 && !string.IsNullOrWhiteSpace(n.Description));
        Assert.Equal($"{first.PointsOf(node.Id)}/{node.MaxPoints} 点", firstNode.TierBadge);
        Assert.Equal(node.Description, firstNode.Text);

        BuildAffixLine coreLine = group.Lines.Single(l => l.SlotLabel == "核心天赋");
        Assert.Equal(godBoard.Tree.CoreNodes.First(c => first.IsCoreSelected(c.Id)).Name, coreLine.Name);

        // 一级页签顺序：角色在前，天赋在后
        Assert.Equal(new[] { "角色", "天赋" }, list.Tabs.Select(t => t.TabLabel));

        // 取消核心与清空加点后核心词缀 / 分组消失
        first.TryDeselectCore(godBoard.Tree.CoreNodes.First(c => first.IsCoreSelected(c.Id)).Id);
        Assert.DoesNotContain(BuildAffixListBuilder.Build(state).Groups.SelectMany(g => g.Lines), l => l.SlotLabel == "核心天赋");
        Assert.Single(BuildAffixListBuilder.Build(state).Groups, g => g.SourceTab == "天赋");

        state.Talents.ResetSlot(1);
        Assert.DoesNotContain(BuildAffixListBuilder.Build(state).Groups, g => g.SourceTab == "天赋");
    }

    [Fact]
    public void BuildState_EquipmentNotify_RaisesEquipmentPropertyChanged()
    {
        var state = new BuildState();
        var changed = new List<string>();
        state.PropertyChanged += (_, e) => changed.Add(e.PropertyName ?? string.Empty);

        state.NotifyEquipmentChanged();
        Assert.Contains(nameof(BuildState.Equipment), changed);
        Assert.Same(state.Equipment, state.Equipment);
    }

    [Fact]
    public void Build_Skills_ListsOnlyEquippedInspirationAndAuraSkills_AtCurrentLevel()
    {
        var state = new BuildState();
        Skill nonInspiration = SkillDatabase.Default.ActiveSkills.First(s => !s.HasTag("激发") && !s.HasTag("诅咒"));
        Skill nonAuraPassive = SkillDatabase.Default.PassiveSkills.First(s => !s.HasTag("光环"));
        // 装备光环增幅（+10% 普通光环效果）：既验证光环辅助不单独列出，也验证其放大本行光环
        Skill auraSupport = SkillDatabase.Default.SupportSkills.First(s => s.Id == "Aura_Amplification");

        state.Skills.SetSkill(false, 0, "Bulls_Rage"); // 公牛之怒：激发
        state.Skills.SetSkillLevel(false, 0, 15);
        state.Skills.SetSkill(false, 1, nonInspiration.Id); // 非激发主动技能不列出

        state.Skills.SetSkill(true, 0, "Weapon_Amplification"); // 武器增幅：光环
        state.Skills.SetSupport(true, 0, 0, auraSupport.Id); // 辅助槽的光环辅助技能不应单独列出
        state.Skills.SetSkill(true, 1, nonAuraPassive.Id); // 魔灵被动：列出「魔灵」分组，仅魔灵之源行参与计算

        BuildAffixList list = BuildAffixListBuilder.Build(state);
        BuildAffixGroup[] skillGroups = list.Groups.Where(g => g.SourceTab == "技能").ToArray();

        Assert.Equal(3, skillGroups.Length);
        Assert.Equal(new[] { "公牛之怒", "武器增幅", "召唤火焰之灵" }, skillGroups.Select(g => g.ItemTitle));
        Assert.Equal(new[] { "激发", "光环", "魔灵" }, skillGroups.Select(g => g.SourceBadge));

        BuildAffixGroup inspiration = skillGroups[0];
        string[] expectedBullsLines = SkillDatabase.Default.Find("Bulls_Rage")!.TextAt(15)
            .Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && !l.EndsWith('：')).ToArray();
        Assert.Equal(expectedBullsLines, inspiration.Lines.Select(l => l.Text));
        Assert.All(inspiration.Lines, l =>
        {
            Assert.False(l.IsEmpty);
            Assert.Equal("公牛之怒", l.Name);
            Assert.Equal("Lv.15", l.TierBadge);
        });
        Assert.Contains("主动栏第 1 槽", inspiration.ItemSubtitle);

        BuildAffixGroup aura = skillGroups[1];
        Assert.Equal("Lv.20", aura.Lines[0].TierBadge);
        Assert.Contains("被动栏第 1 槽", aura.ItemSubtitle);
        Assert.Contains(aura.Lines, l => l.Text.Contains("额外 +38.5% 物理伤害")); // 35% × 1.1（光环增幅 Lv.20 +10% 光环效果）
        Assert.Contains("含光环辅助效果", aura.ItemSubtitle);

        BuildAffixGroup magus = skillGroups[2];
        BuildAffixLine magusSource = Assert.Single(magus.Lines, l => l.IncludeInCalculation);
        Assert.Contains("使召唤者", magusSource.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("使召唤者", magusSource.EffectiveCalculationText, StringComparison.Ordinal);
        Assert.Contains(magus.Lines, l => !l.IncludeInCalculation && l.Text.Contains("魔灵无法被击败", StringComparison.Ordinal));
        Assert.Contains("被动栏第 2 槽", magus.ItemSubtitle);

        BuildAffixTab skillTab = Assert.Single(list.Tabs, t => t.TabLabel == "技能");
        Assert.Equal(3, skillTab.ItemCount);
        Assert.Equal(skillGroups.Sum(g => g.Lines.Count), skillTab.AffixCount);
    }

    [Fact]
    public void Build_SkillAffixLines_FeedMoveSpeedCalculation_And_UpdateOnLevelChange()
    {
        var state = new BuildState();
        state.Skills.SetSkill(true, 0, "Swiftness"); // 疾速光环

        BuildAffixList list = BuildAffixListBuilder.Build(state);
        StatAffixResult speed = AffixStatCalculator.Calculate(state, list, null, 20)[CalcAffixStatRow.MoveSpeed];
        double expected = 6.5 * (1 + 14.5 / 100.0);
        Assert.Equal(expected, speed.ResultValue, 4);
        Assert.Contains(speed.Contributions, c => c.SourceTab == "技能" && c.SlotLabel.Contains("效果"));

        // 调整技能等级后文本与结果同步刷新
        state.Skills.SetSkillLevel(true, 0, 1);
        BuildAffixList listLv1 = BuildAffixListBuilder.Build(state);
        BuildAffixGroup groupLv1 = Assert.Single(listLv1.Groups, g => g.SourceTab == "技能");
        Assert.All(groupLv1.Lines, l => Assert.Equal("Lv.1", l.TierBadge));
        StatAffixResult speedLv1 = AffixStatCalculator.Calculate(state, listLv1, null, 20)[CalcAffixStatRow.MoveSpeed];
        Assert.NotEqual(speed.ResultValue, speedLv1.ResultValue, 4);

        // 卸下后分组消失
        state.Skills.SetSkill(true, 0, null);
        Assert.DoesNotContain(BuildAffixListBuilder.Build(state).Groups, g => g.SourceTab == "技能");
    }

    private static int EquipmentViewModelMinLevel() => 60;

    private static void FillSmallNodes(TalentBoardAllocation allocation, int targetPoints, int budget)
    {
        foreach (TalentTreeNode node in allocation.Tree.Nodes.Where(n => n.Kind == TalentNodeKind.Small))
        {
            for (int i = 0; i < node.MaxPoints && allocation.Spent < targetPoints; i++)
            {
                if (!allocation.TryAllocate(node.Id, budget))
                {
                    break;
                }
            }

            if (allocation.Spent >= targetPoints)
            {
                return;
            }
        }
    }

    [Fact]
    public void ManaBoil_ExciteSkillGroup_ListsSingleNonDuplicatedEffectLine()
    {
        var state = new BuildState();
        state.Skills.SetSkill(isPassive: false, row: 1, skillId: "Mana_Boil");
        state.Skills.SetSkillLevel(isPassive: false, row: 1, level: 20);

        BuildAffixList list = BuildAffixListBuilder.Build(state);
        BuildAffixGroup group = Assert.Single(list.Groups, g => g.SourceTab == "技能" && g.ItemTitle == "魔力沸腾");

        Assert.Equal("激发", group.SourceBadge);
        BuildAffixLine line = Assert.Single(group.Lines);
        Assert.Equal("效果 1", line.SlotLabel);
        Assert.Equal("Lv.20", line.TierBadge);
        Assert.Contains("额外", line.Text);
        Assert.EndsWith("法术伤害", line.Text);
        Assert.DoesNotContain("每秒消耗", line.Text);
    }

    [Fact]
    public void ExciteSkillFromAffixList_ContributesToExtraDamageBonus()
    {
        var state = new BuildState();
        state.Skills.SetSkill(isPassive: false, row: 1, skillId: "Mana_Boil");
        state.Skills.SetSkillLevel(isPassive: false, row: 1, level: 1); // Lv.1 文本为「技能持续时，额外 +10% 法术伤害」

        BuildAffixList list = BuildAffixListBuilder.Build(state);
        var results = AffixStatCalculator.Calculate(state, list);
        StatAffixResult extra = results[CalcAffixStatRow.ExtraDamageBonus];

        StatAffixContribution contribution = Assert.Single(extra.Contributions);
        Assert.Equal("魔力沸腾", contribution.ItemTitle);
        Assert.Equal(10, extra.ResultValue, precision: 4);
        Assert.Equal("+10%", extra.ValueText);
    }
}
