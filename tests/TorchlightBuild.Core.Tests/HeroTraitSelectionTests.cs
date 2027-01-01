using TorchlightBuild.Core;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Memories;
using Xunit;

namespace TorchlightBuild.Core.Tests;

public class HeroDatabaseTests
{
    [Fact]
    public void Default_Loads_28_Heroes_With_Unique_Ids()
    {
        HeroDatabase db = HeroDatabase.Default;

        Assert.Equal(28, db.Count);
        Assert.Equal(28, db.Heroes.Select(h => h.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.NotEmpty(db.Source);
        Assert.Matches(@"^\d{4}-\d{2}-\d{2}$", db.FetchedAt);
    }

    [Fact]
    public void Default_Marks_Exactly_The_Three_Special_Heroes_As_Trees()
    {
        HeroDatabase db = HeroDatabase.Default;

        string[] treeIds = db.TreeHeroes.Select(h => h.Id).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        Assert.Equal(
            new[] { "Dance_of_the_Deep", "The_Ultimate_One", "Wisdom_of_The_Gods" },
            treeIds);

        // 赛琳娜有两套特性：与海潮同歌为普通三组互斥，与深海共舞才是树状
        Assert.False(db.Find("Sing_with_the_Tide")!.IsTree);
        Assert.True(db.Find("Dance_of_the_Deep")!.IsTree);
    }

    [Fact]
    public void Every_Hero_Has_Base_Trait_And_Complete_Tier_Data()
    {
        foreach (Hero hero in HeroDatabase.Default.Heroes)
        {
            HeroTrait? baseTrait = hero.BaseTrait;
            Assert.NotNull(baseTrait);
            Assert.Equal(1, baseTrait!.RequiredLevel);
            Assert.NotEmpty(baseTrait.Tiers);

            foreach (HeroTrait trait in hero.Traits)
            {
                Assert.NotEmpty(trait.Name);
                Assert.NotEmpty(trait.Tiers);

                // 档位等级连续（1..N），且每档都有文本
                int[] levels = trait.Tiers.Select(t => t.Level).ToArray();
                Assert.Equal(Enumerable.Range(1, levels.Length), levels);
                Assert.All(trait.Tiers, tier => Assert.NotEmpty(tier.Lines));
            }
        }
    }

    [Fact]
    public void Normal_Heroes_Have_Groups_At_45_60_75_Without_Duplicate_Choice()
    {
        foreach (Hero hero in HeroDatabase.Default.Heroes.Where(h => !h.IsTree))
        {
            int[] levels = hero.ChoiceGroups.Select(g => g.RequiredLevel).Distinct().ToArray();
            Assert.Equal(new[] { 45, 60, 75 }, levels);
            Assert.All(hero.ChoiceGroups, g => Assert.InRange(g.Traits.Count, 1, 5));
            Assert.Equal(hero.Traits.Count(t => !t.IsBase), hero.ChoiceGroups.Sum(g => g.Traits.Count));

            // 普通英雄每个需求等级 1 组；创想鬼才同等级拆为大特性 / 小特性两组（共 6 组）
            if (hero.HasTraitCategories)
            {
                Assert.Equal(6, hero.ChoiceGroups.Count);
                Assert.Equal(2, hero.ChoiceGroups.Count(g => g.RequiredLevel == 45));
                Assert.Equal(2, hero.ChoiceGroups.Count(g => g.RequiredLevel == 60));
                Assert.Equal(2, hero.ChoiceGroups.Count(g => g.RequiredLevel == 75));
            }
            else
            {
                Assert.Equal(3, hero.ChoiceGroups.Count);
                Assert.All(hero.ChoiceGroups, g => Assert.False(g.IsCategorized));
            }
        }
    }

    [Fact]
    public void Tree_Heroes_Have_Coordinates_And_Valid_Prerequisites()
    {
        foreach (Hero hero in HeroDatabase.Default.TreeHeroes)
        {
            Assert.NotNull(hero.TreeViewBox);
            Assert.Equal(4, hero.TreeViewBox!.Count);
            Assert.NotEmpty(hero.TreeEdges);

            foreach (HeroTrait trait in hero.Traits)
            {
                Assert.NotNull(trait.X);
                Assert.NotNull(trait.Y);
                Assert.NotNull(trait.Radius);
                Assert.True(trait.Radius > 0);
            }

            // 每个非基础节点至少有一条入边（有前置），且无环（从根做 BFS 可遍历全部节点）
            HeroTrait root = hero.BaseTrait!;
            foreach (HeroTrait trait in hero.Traits.Where(t => !t.IsBase))
            {
                Assert.NotEmpty(hero.ParentsOf(trait.Id));
            }

            var visited = new HashSet<string>(StringComparer.Ordinal) { root.Id };
            var queue = new Queue<string>();
            queue.Enqueue(root.Id);
            while (queue.Count > 0)
            {
                foreach (HeroTrait child in hero.ChildrenOf(queue.Dequeue()))
                {
                    if (visited.Add(child.Id))
                    {
                        queue.Enqueue(child.Id);
                    }
                }
            }

            Assert.Equal(hero.Traits.Count, visited.Count);
        }
    }

    [Fact]
    public void Creative_Genius_Splits_Traits_Into_Major_And_Minor_Groups()
    {
        Hero hero = HeroDatabase.Default.Find("Creative_Genius")!;

        // 基础特性 + 4 大特性 + 8 小特性 = 13；原 75 级「灵光跃迁」不在大 / 小特性清单内，已移除
        Assert.Equal(13, hero.Traits.Count);
        Assert.True(hero.HasTraitCategories);
        Assert.Null(hero.FindTrait("820032"));
        Assert.Equal(6, hero.MaxTier);
        Assert.Equal(5, hero.BaseTrait!.MaxTier);

        AssertGroup(hero, 45, HeroTraitCategory.Major, ("820011", "灵感狂潮"));
        AssertGroup(hero, 45, HeroTraitCategory.Minor, ("820041", "超音速协议"), ("820042", "超防护模组"));
        AssertGroup(hero, 60, HeroTraitCategory.Major, ("820021", "思维领域"), ("820022", "危机创造"));
        AssertGroup(hero, 60, HeroTraitCategory.Minor, ("820051", "妙手巧得定律"), ("820052", "妙想熵增法则"), ("820053", "妙想自动程式"));
        AssertGroup(hero, 75, HeroTraitCategory.Major, ("820031", "思想风暴"));
        AssertGroup(hero, 75, HeroTraitCategory.Minor, ("820061", "多元耦合方程"), ("820062", "超载共鸣猜想"), ("820063", "应急灵感投递"));

        // 分组顺序：按需求等级升序，同等级大特性在前、小特性在后
        Assert.Equal(
            new[] { "45:major", "45:minor", "60:major", "60:minor", "75:major", "75:minor" },
            hero.ChoiceGroups.Select(g => $"{g.RequiredLevel}:{g.Category.Key()}").ToArray());

        // 基础特性不参与分类
        Assert.Equal(HeroTraitCategory.None, hero.BaseTrait!.Category);

        HeroTrait branch = hero.FindTrait("820011")!;
        Assert.Equal(HeroTraitCategory.Major, branch.Category);
        Assert.Equal(6, branch.MaxTier);
        Assert.Contains("35", string.Join(" ", branch.LinesAt(6)));
        Assert.Contains("30", string.Join(" ", branch.LinesAt(5)));
    }

    private static void AssertGroup(Hero hero, int requiredLevel, HeroTraitCategory category, params (string Id, string Name)[] expected)
    {
        HeroTraitGroup group = hero.ChoiceGroups.Single(g => g.RequiredLevel == requiredLevel && g.Category == category);
        Assert.Equal(expected.Select(e => e.Id), group.Traits.Select(t => t.Id).ToArray());
        Assert.Equal(expected.Select(e => e.Name), group.Traits.Select(t => t.Name).ToArray());
        Assert.All(group.Traits, t => Assert.Equal(category, t.Category));
        Assert.Equal(expected.Length == 1, group.IsForced);
    }

    [Fact]
    public void FromJson_Rejects_Payload_Without_Heroes()
    {
        Assert.Throws<InvalidDataException>(() => HeroDatabase.FromJson("{}"));
    }

    [Fact]
    public void Trait_Memory_Mapping_Follows_Required_Level_For_All_Heroes()
    {
        // 树状与非树状共用同一映射：45 ↔ 本源、60 ↔ 守己、75 ↔ 奋进；基础特性（需求等级 1）不对应追忆
        foreach (Hero hero in HeroDatabase.Default.Heroes)
        {
            Assert.Null(hero.MemoryKindForTrait(hero.BaseTrait!));

            foreach (HeroTrait trait in hero.Traits.Where(t => !t.IsBase))
            {
                MemoryKind? expected = trait.RequiredLevel switch
                {
                    45 => MemoryKind.Origin,
                    60 => MemoryKind.Discipline,
                    75 => MemoryKind.Progress,
                    _ => null,
                };

                Assert.NotNull(expected);
                Assert.Equal(expected, hero.MemoryKindForTrait(trait));
            }
        }
    }
}

public class HeroTraitSelectionTests
{
    private static Hero Hero(string id) => HeroDatabase.Default.Find(id) ?? throw new InvalidOperationException(id);

    [Fact]
    public void NormalHero_Base_Trait_Is_Always_Active_And_Free()
    {
        Hero anger = Hero("Anger");
        var selection = new HeroTraitSelection(anger, 1);

        HeroTrait baseTrait = anger.BaseTrait!;
        Assert.Equal(HeroTraitState.Base, selection.GetState(baseTrait));
        Assert.True(selection.IsActive(baseTrait));
        Assert.Equal(0, selection.PointsUsed);
        Assert.Equal(3, selection.PointsTotal);
        Assert.Equal(4, selection.ChoiceCount);     // 需求等级 1 / 45 / 60 / 75 四个互斥选择
        Assert.Equal(1, selection.ActivatedCount);  // 需求等级 1 的基础特性默认激活
        Assert.Single(selection.ActiveTraits);

        // 基础特性不能被“选中/取消”（不占特性点）
        Assert.False(selection.Select(baseTrait.Id));
        Assert.False(selection.Deselect(baseTrait.Id));
    }

    [Fact]
    public void NormalHero_Groups_Are_Mutually_Exclusive_And_Use_Three_Points()
    {
        Hero anger = Hero("Anger");
        var selection = new HeroTraitSelection(anger, 90);

        // 60 级组只有「顾此失彼」一个候选 → 自动选中（必选项，占 1 点）
        Assert.Equal(new[] { "310021" }, selection.SelectedTraitIds.ToArray());
        Assert.Equal(1, selection.PointsUsed);
        Assert.False(selection.Deselect("310021"));

        // 怒气：45 级二选一（义愤填膺 / 怒不可遏）
        Assert.True(selection.Select("310011"));
        Assert.Equal(2, selection.PointsUsed);
        Assert.True(selection.IsSelected("310011"));

        // 同组再选另一个 → 替换，不增加点数
        Assert.True(selection.Select("310012"));
        Assert.False(selection.IsSelected("310011"));
        Assert.True(selection.IsSelected("310012"));
        Assert.Equal(2, selection.PointsUsed);

        // 75 级二选一：补齐后正好 3 点
        Assert.True(selection.Select("310031"));
        Assert.Equal(3, selection.PointsUsed);
        Assert.Equal(0, selection.PointsRemaining);

        // 75 组内仍可替换（不超点数）
        Assert.True(selection.Select("310032"));
        Assert.Equal(3, selection.PointsUsed);
        Assert.Equal(new[] { "310001", "310012", "310021", "310032" }, selection.ActiveTraits.Select(t => t.Id).ToArray());

        // 取消 75 级组的选择 → 回到 2 点，可重新选择
        Assert.True(selection.Deselect("310032"));
        Assert.Equal(2, selection.PointsUsed);
        Assert.Equal(HeroTraitState.Available, selection.GetState(anger.FindTrait("310031")!));
    }

    [Fact]
    public void NormalHero_Level_Gates_Groups_And_AutoSelects_Single_Option_Group()
    {
        Hero ranger = Hero("Ranger_of_Glory"); // 45 组只有 1 个候选，60 / 75 各 2 个
        HeroTraitGroup forcedGroup = ranger.ChoiceGroups.Single(g => g.RequiredLevel == 45);
        Assert.True(forcedGroup.IsForced);
        string forcedId = forcedGroup.Traits[0].Id;

        // 44 级：45 级组尚未解锁，也不应被自动选中
        var low = new HeroTraitSelection(ranger, 44);
        Assert.Equal(0, low.PointsUsed);
        Assert.False(low.IsSelected(forcedId));
        Assert.Equal(HeroTraitState.LevelLocked, low.GetState(forcedGroup.Traits[0]));
        Assert.False(low.Select(forcedId));

        // 45 级：唯一候选自动选中，且不可取消
        low.SetCharacterLevel(45);
        Assert.True(low.IsSelected(forcedId));
        Assert.Equal(1, low.PointsUsed);
        Assert.False(low.Deselect(forcedId));

        // 降级到 44 → 自动清理失效选择
        low.SetCharacterLevel(44);
        Assert.False(low.IsSelected(forcedId));
        Assert.Equal(0, low.PointsUsed);

        // 升到 90 → 唯一候选重新自动选中，其余两组手动选
        low.SetCharacterLevel(90);
        Assert.True(low.IsSelected(forcedId));
        Assert.Equal(1, low.PointsUsed);
    }

    [Fact]
    public void NormalHero_Cannot_Select_Trait_Above_Character_Level()
    {
        Hero anger = Hero("Anger");
        var selection = new HeroTraitSelection(anger, 50);

        Assert.False(selection.Select("310021")); // 需求 60
        Assert.Equal(HeroTraitState.LevelLocked, selection.GetState(anger.FindTrait("310021")!));
        Assert.True(selection.Select("310011"));  // 需求 45

        // 同组替换在 50 级依然可行
        Assert.True(selection.Select("310012"));
        Assert.Equal(1, selection.PointsUsed);
        Assert.True(selection.IsSelected("310012"));
    }

    [Fact]
    public void NormalHero_Groups_Map_To_Memories_By_Required_Level()
    {
        // 45 级组 ↔ 本源的追忆、60 级组 ↔ 守己的追忆、75 级组 ↔ 奋进的追忆
        Hero anger = Hero("Anger");
        var selection = new HeroTraitSelection(anger, 90);

        HeroTraitGroup g45 = anger.ChoiceGroups.Single(g => g.RequiredLevel == 45);
        HeroTraitGroup g60 = anger.ChoiceGroups.Single(g => g.RequiredLevel == 60);
        HeroTraitGroup g75 = anger.ChoiceGroups.Single(g => g.RequiredLevel == 75);
        Assert.Equal(MemoryKind.Origin, anger.MemoryKindForTrait(g45.Traits[0]));
        Assert.Equal(MemoryKind.Discipline, anger.MemoryKindForTrait(g60.Traits[0]));
        Assert.Equal(MemoryKind.Progress, anger.MemoryKindForTrait(g75.Traits[0]));

        // 四个互斥选择：基础特性默认激活 + 60 级唯一候选自动激活 → 已激活 2 / 4
        Assert.Equal(4, selection.ChoiceCount);
        Assert.Equal(2, selection.ActivatedCount);
    }

    [Fact]
    public void NormalHero_Groups_Are_Activated_By_Corresponding_Memory()
    {
        Hero ranger = Hero("Ranger_of_Glory"); // 45 组唯一候选（受本源追忆激活）；60 / 75 各 2 个
        HeroTraitGroup g45 = ranger.ChoiceGroups.Single(g => g.RequiredLevel == 45);
        HeroTraitGroup g60 = ranger.ChoiceGroups.Single(g => g.RequiredLevel == 60);
        HeroTraitGroup g75 = ranger.ChoiceGroups.Single(g => g.RequiredLevel == 75);

        var carried = new HashSet<MemoryKind> { MemoryKind.Origin };
        var selection = new HeroTraitSelection(ranger, 90, carried.Contains);

        // 仅携带本源追忆：45 组激活（唯一候选自动选中且不可取消）；60 / 75 组未激活
        Assert.True(selection.IsSelected(g45.Traits[0].Id));
        Assert.Equal(HeroTraitState.MemoryLocked, selection.GetState(g60.Traits[0]));
        Assert.Equal(HeroTraitState.MemoryLocked, selection.GetState(g75.Traits[0]));
        Assert.False(selection.Select(g60.Traits[0].Id));
        Assert.False(selection.Select(g75.Traits[0].Id));
        Assert.Equal(1, selection.PointsUsed);
        Assert.Equal(1, selection.PointsTotal);
        Assert.Equal(1, selection.CarriedMemoryCount);
        Assert.Equal(2, selection.ActivatedCount);

        // 携带全部追忆后刷新：45 组已选保留；60 / 75 组变为可选（2 选 1）
        carried.Add(MemoryKind.Discipline);
        carried.Add(MemoryKind.Progress);
        selection.RefreshMemories();
        Assert.Equal(3, selection.PointsTotal);
        Assert.Equal(1, selection.PointsUsed);
        Assert.True(selection.IsSelected(g45.Traits[0].Id));
        Assert.Equal(HeroTraitState.Available, selection.GetState(g60.Traits[0]));
        Assert.Equal(HeroTraitState.Available, selection.GetState(g75.Traits[0]));
        Assert.True(selection.Select(g60.Traits[0].Id));
        Assert.True(selection.Select(g75.Traits[0].Id));
        Assert.Equal(3, selection.PointsUsed);
        Assert.Equal(4, selection.ActivatedCount);
        Assert.Equal(4, selection.ActiveTraits.Count); // 基础 + 45 + 60 + 75

        // 卸下奋进追忆 → 75 组已选特性被清理，其余组保留
        carried.Remove(MemoryKind.Progress);
        selection.RefreshMemories();
        Assert.Equal(2, selection.PointsUsed);
        Assert.False(selection.IsSelected(g75.Traits[0].Id));
        Assert.Equal(HeroTraitState.MemoryLocked, selection.GetState(g75.Traits[0]));
        Assert.True(selection.IsSelected(g45.Traits[0].Id));
        Assert.True(selection.IsSelected(g60.Traits[0].Id));
    }

    [Fact]
    public void NormalHero_Single_Option_Group_Is_Not_AutoSelected_Without_Its_Memory()
    {
        Hero anger = Hero("Anger"); // 60 组唯一候选：顾此失彼（守己的追忆激活）
        var carried = new HashSet<MemoryKind> { MemoryKind.Origin, MemoryKind.Progress };
        var selection = new HeroTraitSelection(anger, 90, carried.Contains);

        Assert.False(selection.IsSelected("310021"));
        Assert.Equal(HeroTraitState.MemoryLocked, selection.GetState(anger.FindTrait("310021")!));
        Assert.Equal(0, selection.PointsUsed);

        carried.Add(MemoryKind.Discipline);
        selection.RefreshMemories();
        Assert.True(selection.IsSelected("310021"));
        Assert.False(selection.Deselect("310021"));
        Assert.Equal(1, selection.PointsUsed);
    }

    [Fact]
    public void TreeHero_Requires_Prerequisite_And_Three_Points()
    {
        Hero youga = Hero("The_Ultimate_One");
        var selection = new HeroTraitSelection(youga, 90);

        // 根节点（基础特性）常驻
        Assert.Equal(HeroTraitState.Base, selection.GetState(youga.FindTrait("1320001")!));

        // 1320021 的前置是 1320011：前置未点亮时不可选
        Assert.Equal(new[] { "1320011" }, youga.ParentsOf("1320021").Select(t => t.Id).ToArray());
        Assert.Equal(HeroTraitState.PrerequisiteLocked, selection.GetState(youga.FindTrait("1320021")!));
        Assert.False(selection.Select("1320021"));

        // 先点亮前置，再点亮后续 → 2 点
        Assert.True(selection.Select("1320011"));
        Assert.Equal(HeroTraitState.Available, selection.GetState(youga.FindTrait("1320021")!));
        Assert.True(selection.Select("1320021"));
        Assert.Equal(2, selection.PointsUsed);

        // 第 3 点：1320031 需要 1320021（已点亮）
        Assert.True(selection.Select("1320031"));
        Assert.Equal(3, selection.PointsUsed);
        Assert.Equal(0, selection.PointsRemaining);

        // 点数用尽：其他前置已满足的节点（1320032 依赖 1320021）变为 PointsExhausted
        Assert.Equal(HeroTraitState.PointsExhausted, selection.GetState(youga.FindTrait("1320032")!));
        Assert.False(selection.Select("1320032"));

        // 取消 1320011 → 级联取消 1320021 与 1320031
        Assert.True(selection.Deselect("1320011"));
        Assert.Equal(0, selection.PointsUsed);
        Assert.Equal(new[] { "1320001" }, selection.ActiveTraits.Select(t => t.Id).ToArray());
    }

    [Fact]
    public void TreeHero_Node_Level_Still_Gates_Selection()
    {
        Hero selena = Hero("Dance_of_the_Deep");
        var selection = new HeroTraitSelection(selena, 50);

        // 1710011 需求 45 可选；1710012 需求 60，即使前置已点亮也受等级限制
        Assert.True(selection.Select("1710011"));
        Assert.Equal(HeroTraitState.LevelLocked, selection.GetState(selena.FindTrait("1710012")!));
        Assert.False(selection.Select("1710012"));

        selection.SetCharacterLevel(60);
        Assert.True(selection.Select("1710012"));
        Assert.Equal(2, selection.PointsUsed);

        // 降级到 59：1710012（60 级）失效，1710011 保留
        selection.SetCharacterLevel(59);
        Assert.Equal(new[] { "1710011" }, selection.SelectedTraitIds.ToArray());

        // 降级到 40：全部失效
        selection.SetCharacterLevel(40);
        Assert.Empty(selection.SelectedTraitIds);
    }

    [Fact]
    public void TreeHero_TraitPoints_Come_From_Carried_Memories()
    {
        Hero youga = Hero("The_Ultimate_One");
        var carried = new HashSet<MemoryKind> { MemoryKind.Origin };
        var selection = new HeroTraitSelection(youga, 90, carried.Contains);

        // 每携带一个追忆，特性天赋点 +1：只携带本源追忆 → 1 点
        Assert.Equal(1, selection.PointsTotal);
        Assert.Equal(0, selection.PointsUsed);
        Assert.True(selection.Select("1320011")); // 45 级节点，前置为根（默认激活）
        Assert.Equal(1, selection.PointsUsed);

        // 点数用尽：同为根的子节点（等级足够）与后续节点都不可再点亮
        Assert.Equal(HeroTraitState.PointsExhausted, selection.GetState(youga.FindTrait("1320012")!));
        Assert.False(selection.Select("1320012"));
        Assert.False(selection.Select("1320021"));

        // 再携带守己追忆 → 2 点，已选节点保留，可继续点亮后续节点
        carried.Add(MemoryKind.Discipline);
        selection.RefreshMemories();
        Assert.Equal(2, selection.PointsTotal);
        Assert.Equal(1, selection.PointsUsed);
        Assert.True(selection.Select("1320021"));
        Assert.Equal(2, selection.PointsUsed);

        // 携带奋进追忆 → 3 点，点亮 75 级节点
        carried.Add(MemoryKind.Progress);
        selection.RefreshMemories();
        Assert.Equal(3, selection.PointsTotal);
        Assert.True(selection.Select("1320031"));
        Assert.Equal(3, selection.PointsUsed);
        Assert.Equal(0, selection.PointsRemaining);

        // 卸下守己追忆：点数降为 2 → 从最深的叶子开始裁剪（1320031 被移除，前置链 1320011 → 1320021 保留）
        carried.Remove(MemoryKind.Discipline);
        selection.RefreshMemories();
        Assert.Equal(2, selection.PointsTotal);
        Assert.Equal(2, selection.PointsUsed);
        Assert.True(selection.IsSelected("1320011"));
        Assert.True(selection.IsSelected("1320021"));
        Assert.False(selection.IsSelected("1320031"));
    }

    [Fact]
    public void TreeHero_Each_Required_Level_Maps_To_Its_Own_Memory()
    {
        Hero thea = Hero("Wisdom_of_The_Gods");

        // 本源的追忆只影响 45 级节点、守己的追忆只影响 60 级节点、奋进的追忆只影响 75 级节点
        Assert.Equal(MemoryKind.Origin, thea.MemoryKindForTrait(thea.FindTrait("1100011")!));     // 真知预言 45
        Assert.Equal(MemoryKind.Discipline, thea.MemoryKindForTrait(thea.FindTrait("1100012")!)); // 启示预言 60
        Assert.Equal(MemoryKind.Progress, thea.MemoryKindForTrait(thea.FindTrait("1100033")!));   // 无暇预言 75
        Assert.Null(thea.MemoryKindForTrait(thea.FindTrait("1100001")!));                         // 根节点（基础特性）

        // 同为 45 级的不同分支节点也同属本源追忆
        Assert.Equal(MemoryKind.Origin, thea.MemoryKindForTrait(thea.FindTrait("1100021")!));
        Assert.Equal(MemoryKind.Origin, thea.MemoryKindForTrait(thea.FindTrait("1100031")!));
    }

    [Fact]
    public void MemoryLoadout_Always_Carries_One_Memory_Per_Open_Slot()
    {
        var loadout = new MemoryLoadout();
        Assert.Equal(3, loadout.CarriedCount);
        Assert.All(MemoryKinds.All, kind => Assert.True(loadout.IsCarried(kind)));

        // BuildState 默认（纯计算场景）同样携带 1 / 2 / 3 三件追忆 → 3 点特性点
        var state = new BuildState();
        Assert.Equal(3, state.CarriedMemoryCount);
        Assert.True(state.IsMemoryCarried(MemoryKind.Origin));
        var selection = new HeroTraitSelection(Hero("The_Ultimate_One"), 90, state.IsMemoryCarried);
        Assert.Equal(3, selection.PointsTotal);
    }

    [Fact]
    public void Wisdom_Of_The_Gods_Tree_Selects_Chain_Of_Three()
    {
        Hero thea = Hero("Wisdom_of_The_Gods");
        var selection = new HeroTraitSelection(thea, 90);

        // 沿着一条链点亮 3 个节点：轮回预言(45) → 告别预言(60) → 无暇预言(75)
        Assert.True(selection.Select("1100031"));
        Assert.True(selection.Select("1100032"));
        Assert.True(selection.Select("1100033"));
        Assert.Equal(3, selection.PointsUsed);

        // 另一分支的节点：前置未点亮，且点数已满 → 仍判为前置未满足（前置优先于点数）
        Assert.Equal(HeroTraitState.PrerequisiteLocked, selection.GetState(thea.FindTrait("1100012")!));
        Assert.False(selection.Select("1100012"));

        // 取消链中间节点 1100032 → 1100033 被级联取消
        Assert.True(selection.Deselect("1100032"));
        Assert.Equal(new[] { "1100001", "1100031" }, selection.ActiveTraits.Select(t => t.Id).ToArray());
        Assert.Equal(1, selection.PointsUsed);
    }

    [Fact]
    public void SelectDefaults_Picks_First_Trait_Of_Each_Group_For_Normal_Hero()
    {
        Hero anger = Hero("Anger");
        var selection = new HeroTraitSelection(anger, 90);

        selection.SelectDefaults();

        // 基础特性 + 45 / 60 / 75 各第一个：怒火 / 义愤填膺 / 顾此失彼 / 尽情挥发
        Assert.Equal(
            new[] { "310001", "310011", "310021", "310031" },
            selection.ActiveTraits.Select(t => t.Id).ToArray());
        Assert.Equal(3, selection.PointsUsed);
        Assert.Equal(4, selection.ActivatedCount);
    }

    [Fact]
    public void SelectDefaults_Skips_Groups_Above_Character_Level()
    {
        Hero anger = Hero("Anger");
        var selection = new HeroTraitSelection(anger, 40);

        selection.SelectDefaults();

        // 90 级默认 3 个候选都未解锁（60 级唯一候选也需等级达标）→ 只有基础特性激活
        Assert.Empty(selection.SelectedTraits);
        Assert.Equal(1, selection.ActivatedCount);
        Assert.Single(selection.ActiveTraits);
    }

    [Fact]
    public void SelectDefaults_For_Tree_Hero_Fills_Points_In_Definition_Order()
    {
        Hero thea = Hero("Wisdom_of_The_Gods");
        var selection = new HeroTraitSelection(thea, 90);

        selection.SelectDefaults();

        // 根节点 + 按定义顺序点亮前 3 个可点亮节点：真知预言(45) → 启示预言(60) → 公正预言(45)
        Assert.Equal(
            new[] { "1100001", "1100011", "1100012", "1100021" },
            selection.ActiveTraits.Select(t => t.Id).ToArray());
        Assert.Equal(3, selection.PointsUsed);
    }

    [Fact]
    public void Toggle_Switches_Selected_State_And_Reset_Clears()
    {
        Hero anger = Hero("Anger");
        var selection = new HeroTraitSelection(anger, 90);

        Assert.True(selection.Toggle("310011"));
        Assert.True(selection.IsSelected("310011"));
        Assert.False(selection.Toggle("310011"));
        Assert.False(selection.IsSelected("310011"));

        Assert.True(selection.Select("310021"));
        selection.Reset();
        // Reset 后只剩必选的 60 级组（顾此失彼）
        Assert.Equal(new[] { "310021" }, selection.SelectedTraitIds.ToArray());
        Assert.True(selection.IsActive(anger.BaseTrait!));
    }

    [Fact]
    public void BuildState_DefaultHero_Is_WisdomOfTheGods()
    {
        var state = new BuildState();
        Hero hero = HeroDatabase.Default.Find(state.SelectedHeroId)!;

        Assert.Equal("Wisdom_of_The_Gods", BuildState.DefaultHeroId);
        Assert.Equal(BuildState.DefaultHeroId, state.SelectedHeroId);
        Assert.NotNull(hero);
        Assert.Equal("众神之伟智", hero.TraitName);
    }

    [Fact]
    public void TierAt_Clamps_To_Available_Range()
    {
        Hero anger = Hero("Anger");
        HeroTrait baseTrait = anger.BaseTrait!;

        Assert.Equal(1, baseTrait.TierAt(0)!.Level);
        Assert.Equal(1, baseTrait.TierAt(1)!.Level);
        Assert.Equal(5, baseTrait.TierAt(5)!.Level);
        Assert.Equal(5, baseTrait.TierAt(9)!.Level);

        // 创想鬼才：分支特性最高 6 档，基础特性只有 5 档
        Hero genius = Hero("Creative_Genius");
        Assert.Equal(6, genius.FindTrait("820011")!.TierAt(6)!.Level);
        Assert.Equal(5, genius.BaseTrait!.TierAt(6)!.Level);
    }

    [Fact]
    public void CreativeGenius_Selects_One_Major_And_One_Minor_Per_Level()
    {
        Hero genius = Hero("Creative_Genius");
        var selection = new HeroTraitSelection(genius, 90);

        // 基础 + 6 个可选组（3 个等级 × 大 / 小特性各 1 组）→ 已激活 X / 7
        Assert.Equal(7, selection.ChoiceCount);
        Assert.Equal(6, selection.PointsTotal);

        // 唯一候选的大特性组（45 灵感狂潮、75 思想风暴）自动选中且不可取消
        Assert.Equal(new[] { "820011", "820031" }, selection.SelectedTraitIds.OrderBy(x => x, StringComparer.Ordinal).ToArray());
        Assert.Equal(2, selection.PointsUsed);
        Assert.False(selection.Deselect("820011"));
        Assert.False(selection.Deselect("820031"));

        // 默认选择：其余组各取第一个可激活特性 → 6 个非基础特性全部选满
        selection.SelectDefaults();
        Assert.Equal(
            new[] { "820001", "820011", "820021", "820031", "820041", "820051", "820061" },
            selection.ActiveTraits.Select(t => t.Id).OrderBy(x => x, StringComparer.Ordinal).ToArray());
        Assert.Equal(6, selection.PointsUsed);
        Assert.Equal(0, selection.PointsRemaining);
        Assert.Equal(7, selection.ActivatedCount);

        // 同等级大特性组内互斥：60 大特性改选危机创造，不影响 60 小特性
        Assert.True(selection.Select("820022"));
        Assert.True(selection.IsSelected("820022"));
        Assert.False(selection.IsSelected("820021"));
        Assert.True(selection.IsSelected("820051"));
        Assert.True(selection.IsSelected("820041"));

        // 同等级小特性组内互斥：60 小特性改选妙想自动程式（同为大特性 / 小特性各自 1 个）
        Assert.True(selection.Select("820053"));
        Assert.True(selection.IsSelected("820053"));
        Assert.False(selection.IsSelected("820051"));
        Assert.True(selection.IsSelected("820022"));
        Assert.Equal(6, selection.PointsUsed);

        // 同等级大特性与小特性可同时选中（45：灵感狂潮 + 超音速协议；75：思想风暴 + 多元耦合方程）
        Assert.True(selection.Select("820042")); // 45 小特性替换
        Assert.True(selection.IsSelected("820042"));
        Assert.False(selection.IsSelected("820041"));
        Assert.True(selection.IsSelected("820011"));
        Assert.True(selection.Select("820063")); // 75 小特性替换
        Assert.True(selection.IsSelected("820063"));
        Assert.False(selection.IsSelected("820061"));
        Assert.True(selection.IsSelected("820031"));
        Assert.Equal(6, selection.PointsUsed);

        // 6 组已满：未选的同组仍是替换；取消可取消组后该组才为空
        Assert.True(selection.Deselect("820022"));
        Assert.Equal(5, selection.PointsUsed);
        Assert.True(selection.Select("820021"));
        Assert.Equal(6, selection.PointsUsed);
        Assert.Equal(
            new[] { "820001", "820011", "820021", "820031", "820042", "820053", "820063" },
            selection.ActiveTraits.Select(t => t.Id).OrderBy(x => x, StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public void CreativeGenius_Memory_And_Level_Gate_Major_And_Minor_Groups()
    {
        Hero genius = Hero("Creative_Genius");
        var carried = new HashSet<MemoryKind> { MemoryKind.Origin };
        var selection = new HeroTraitSelection(genius, 90, carried.Contains);

        // 仅携带本源追忆：45 级的 2 组（大 + 小）激活，60 / 75 共 4 组锁定
        Assert.Equal(2, selection.PointsTotal);
        Assert.Equal(1, selection.PointsUsed); // 45 大特性灵感狂潮（唯一候选）自动选中
        Assert.True(selection.IsSelected("820011"));
        Assert.Equal(HeroTraitState.Available, selection.GetState(genius.FindTrait("820041")!));
        Assert.Equal(HeroTraitState.MemoryLocked, selection.GetState(genius.FindTrait("820021")!));
        Assert.Equal(HeroTraitState.MemoryLocked, selection.GetState(genius.FindTrait("820051")!));
        Assert.Equal(HeroTraitState.MemoryLocked, selection.GetState(genius.FindTrait("820031")!));
        Assert.False(selection.Select("820021"));
        Assert.True(selection.Select("820041"));
        Assert.Equal(2, selection.PointsUsed);

        // 携带守己追忆：60 级大 / 小两组激活（各可选 1 个）
        carried.Add(MemoryKind.Discipline);
        selection.RefreshMemories();
        Assert.Equal(4, selection.PointsTotal);
        Assert.True(selection.IsSelected("820011"));
        Assert.True(selection.IsSelected("820041"));
        Assert.True(selection.Select("820022"));
        Assert.True(selection.Select("820053"));
        Assert.Equal(4, selection.PointsUsed);
        Assert.Equal(HeroTraitState.Available, selection.GetState(genius.FindTrait("820021")!));
        Assert.Equal(HeroTraitState.Available, selection.GetState(genius.FindTrait("820051")!));

        // 携带奋进追忆：75 级两组激活；75 大特性思想风暴自动选中，再选 75 小特性 → 6 个
        carried.Add(MemoryKind.Progress);
        selection.RefreshMemories();
        Assert.Equal(6, selection.PointsTotal);
        Assert.True(selection.IsSelected("820031"));
        Assert.True(selection.Select("820063"));
        Assert.Equal(6, selection.PointsUsed);
        Assert.Equal(7, selection.ActivatedCount);

        // 卸下奋进追忆 → 75 级大 / 小特性选择一起清理，45 / 60 保留
        carried.Remove(MemoryKind.Progress);
        selection.RefreshMemories();
        Assert.Equal(4, selection.PointsTotal);
        Assert.False(selection.IsSelected("820031"));
        Assert.False(selection.IsSelected("820063"));
        Assert.Equal(HeroTraitState.MemoryLocked, selection.GetState(genius.FindTrait("820031")!));
        Assert.True(selection.IsSelected("820011"));
        Assert.True(selection.IsSelected("820041"));
        Assert.True(selection.IsSelected("820022"));
        Assert.True(selection.IsSelected("820053"));

        // 等级门槛：50 级时 60 / 75 的大 / 小特性都不可选
        var low = new HeroTraitSelection(genius, 50);
        Assert.Equal(HeroTraitState.LevelLocked, low.GetState(genius.FindTrait("820021")!));
        Assert.Equal(HeroTraitState.LevelLocked, low.GetState(genius.FindTrait("820051")!));
        Assert.Equal(HeroTraitState.LevelLocked, low.GetState(genius.FindTrait("820031")!));
        Assert.False(low.Select("820021"));
        Assert.False(low.Select("820051"));
        Assert.True(low.IsSelected("820011")); // 45 大特性（唯一候选）已自动选中
        Assert.True(low.Select("820041"));     // 45 小特性可选
        Assert.Equal(2, low.PointsUsed);
        low.SetCharacterLevel(60);
        Assert.True(low.Select("820022"));
        Assert.True(low.Select("820053"));
        Assert.Equal(4, low.PointsUsed);
    }

    [Fact]
    public void CreativeGenius_Six_Trait_Selection_RoundTrips_Through_Json()
    {
        Hero genius = Hero("Creative_Genius");
        var source = new BuildState { SelectedHeroId = genius.Id, Level = 90 };
        var selection = new HeroTraitSelection(genius, source.Level, source.IsMemoryCarried);
        selection.SelectDefaults();
        source.HeroTraits = selection;
        string[] expected = selection.SelectedTraitIds.OrderBy(x => x, StringComparer.Ordinal).ToArray();
        Assert.Equal(6, expected.Length);

        string json = BuildDataTransfer.Serialize(source);
        var target = new BuildState();
        BuildDataTransfer.ImportJson(target, json);

        Assert.Equal("Creative_Genius", target.SelectedHeroId);
        Assert.Equal(expected, target.HeroTraits!.SelectedTraitIds.OrderBy(x => x, StringComparer.Ordinal).ToArray());
        Assert.Equal(6, target.HeroTraits.PointsUsed);
        Assert.Equal(2, target.HeroTraits.ActiveTraits.Count(t => t.RequiredLevel == 45 && !t.IsBase));
        Assert.Equal(2, target.HeroTraits.ActiveTraits.Count(t => t.RequiredLevel == 60 && !t.IsBase));
        Assert.Equal(2, target.HeroTraits.ActiveTraits.Count(t => t.RequiredLevel == 75 && !t.IsBase));
        Assert.Single(target.HeroTraits.ActiveTraits, t => t.Category == HeroTraitCategory.Major && t.RequiredLevel == 45);
        Assert.Single(target.HeroTraits.ActiveTraits, t => t.Category == HeroTraitCategory.Minor && t.RequiredLevel == 60);
    }
}
