using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Memories;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// T-06「+N 英雄特性等级」词缀口径（2026-12-30 用户确认）：
/// <list type="bullet">
///   <item>机制与追忆 30 / 50 级相同：计入对应特性的特性等级（影响特性档位文本与数值），不跨特性溢出。</item>
///   <item>只对追忆对应的特性生效：本源的追忆 ↔ 45 级特性、守己的追忆 ↔ 60 级特性、奋进的追忆 ↔ 75 级特性；
///   基础特性只吃 0 号槽（基础特性追忆）；非基础追忆的固有「+2 英雄特性等级」不加到基础特性。</item>
///   <item>数据核查：词缀库中「英雄特性等级」只出现在追忆固有词条（本源 / 守己 / 奋进 各 1 条 `+2 英雄特性等级`，
///   即 `memory.{origin|discipline|progress}.inherent.trait-level`），天赋 / 装备 / 传奇 / 高塔 / 追忆复苏均无此文本；
///   因此无需新增通用词缀解析，已由 <see cref="MemoryState.TraitLevelFlat"/> → <see cref="BuildState.TraitRankFor"/> 完整覆盖。</item>
///   <item>追忆固有词条行会出现在角色页词缀列表（BuildAffixList），但不会进入 <see cref="AffixStatCalculator"/> 产生角色属性（不重复 +2）。</item>
/// </list>
/// </summary>
public class HeroTraitLevelAffixTests
{
    private const string OriginTraitLevelId = "memory.origin.inherent.trait-level";
    private const string DisciplineTraitLevelId = "memory.discipline.inherent.trait-level";
    private const string ProgressTraitLevelId = "memory.progress.inherent.trait-level";

    private const string AngerLevel45TraitId = "310011"; // 义愤填膺
    private const string AngerLevel60TraitId = "310021"; // 顾此失彼
    private const string AngerLevel75TraitId = "310031"; // 尽情挥发

    private static readonly MemoryDatabase Db = MemoryDatabase.Default;

    private static MemoryAffixDefinition TraitLevelAffix(string id) => Db.Affixes.Find(id)!;

    /// <summary>狂人·雷恩（非树状）：基础特性 + 45 / 60 / 75 各点亮一个；三个追忆默认携带且为稀有 30 级（各 +1）。</summary>
    private static BuildState NewAngerState()
    {
        var state = new BuildState { SelectedHeroId = "Anger" };
        Hero anger = HeroDatabase.Default.Find("Anger")!;
        var selection = new HeroTraitSelection(anger, 100, state.IsMemoryCarried);
        Assert.True(selection.Select(AngerLevel45TraitId));
        Assert.True(selection.Select(AngerLevel60TraitId));
        Assert.True(selection.Select(AngerLevel75TraitId));
        state.HeroTraits = selection;
        return state;
    }

    private static HeroTrait Trait(BuildState state, string traitId)
        => state.HeroTraits!.Hero.FindTrait(traitId)!;

    [Fact]
    public void OriginInherentTraitLevel_OnlyRaisesTraitBoundToOriginMemory()
    {
        BuildState state = NewAngerState();
        HeroTrait trait45 = Trait(state, AngerLevel45TraitId);
        HeroTrait trait60 = Trait(state, AngerLevel60TraitId);
        HeroTrait trait75 = Trait(state, AngerLevel75TraitId);
        HeroTrait baseTrait = state.HeroTraits!.Hero.BaseTrait!;

        // 基线：默认稀有 30 级（+1）→ 三个非基础特性各 2 级，基础特性 1 级
        Assert.Equal(2, state.TraitRankFor(trait45));
        Assert.Equal(2, state.TraitRankFor(trait60));
        Assert.Equal(2, state.TraitRankFor(trait75));
        Assert.Equal(1, state.TraitRankFor(baseTrait));

        // 本源追忆装一条固有「+2 英雄特性等级」
        state.Memories.Origin.SetInherent(0, TraitLevelAffix(OriginTraitLevelId), 0);

        // 只对本源对应的 45 级特性 +2；守己（60）/ 奋进（75）/ 基础特性不受影响
        Assert.Equal(4, state.TraitRankFor(trait45));
        Assert.Equal(2, state.TraitRankFor(trait60));
        Assert.Equal(2, state.TraitRankFor(trait75));
        Assert.Equal(1, state.TraitRankFor(baseTrait));

        // 计算快照与特性展示同源（HeroTraitSnapshot.Capture → BuildState.TraitRankFor）
        HeroTraitSnapshot snapshot = state.CaptureHeroTraitSnapshot()!;
        Assert.Equal(4, snapshot.RankOf(AngerLevel45TraitId));
        Assert.Equal(2, snapshot.RankOf(AngerLevel60TraitId));
        Assert.Equal(2, snapshot.RankOf(AngerLevel75TraitId));

        // 角色页词缀列表的「英雄特性」分组同样显示 Lv.4 / Lv.2（与计算同口径）
        BuildAffixList list = BuildAffixListBuilder.Build(state);
        BuildAffixGroup traitGroup = list.Groups.Single(g => g.SourceBadge == "特性");
        BuildAffixLine line45 = traitGroup.Lines.Single(l => l.Name == trait45.Name);
        BuildAffixLine line60 = traitGroup.Lines.Single(l => l.Name == trait60.Name);
        Assert.Equal("Lv.4", line45.TierBadge);
        Assert.Equal(string.Join("\n", trait45.LinesAt(4)), line45.Text);
        Assert.Equal("Lv.2", line60.TierBadge);
    }

    [Fact]
    public void OtherMemories_TraitLevelAffix_OnlyAffectTheirOwnTrait()
    {
        BuildState state = NewAngerState();
        HeroTrait trait45 = Trait(state, AngerLevel45TraitId);
        HeroTrait trait60 = Trait(state, AngerLevel60TraitId);
        HeroTrait trait75 = Trait(state, AngerLevel75TraitId);

        state.Memories.Discipline.SetInherent(1, TraitLevelAffix(DisciplineTraitLevelId), 0);
        Assert.Equal(2, state.TraitRankFor(trait45));
        Assert.Equal(4, state.TraitRankFor(trait60));
        Assert.Equal(2, state.TraitRankFor(trait75));

        state.Memories.Progress.SetInherent(0, TraitLevelAffix(ProgressTraitLevelId), 0);
        Assert.Equal(2, state.TraitRankFor(trait45));
        Assert.Equal(4, state.TraitRankFor(trait60));
        Assert.Equal(4, state.TraitRankFor(trait75));

        // 清掉守己固有词条：只有守己对应特性回到 2 级
        state.Memories.Discipline.SetInherent(1, null);
        Assert.Equal(0, state.Memories.Discipline.TraitLevelFlat);
        Assert.Equal(2, state.TraitRankFor(trait60));
        Assert.Equal(4, state.TraitRankFor(trait75));
        Assert.Equal(2, state.TraitRankFor(trait45));
    }

    [Fact]
    public void PinnacleLevelBonus_PlusInherent_StacksToFour_AndRankClampsToMaxTier()
    {
        BuildState state = NewAngerState();
        MemoryState origin = state.Memories.Origin;
        HeroTrait trait45 = Trait(state, AngerLevel45TraitId);

        // 追忆强化到至臻 50 级：30 级 +1、50 级再 +1 → +2 → 特性等级 3
        origin.SetRarity(MemoryRarity.Pinnacle);
        Assert.Equal(50, origin.Level);
        Assert.Equal(2, origin.TraitLevelBonusFromLevel);
        Assert.Equal(2, origin.TraitLevelBonus);
        Assert.Equal(3, state.TraitRankFor(trait45));
        Assert.Equal(3, state.CaptureHeroTraitSnapshot()!.RankOf(AngerLevel45TraitId));

        // 再叠加固有「+2 英雄特性等级」：+2 + 2 = +4 → 基础 1 + 4 = 5 = 该特性 MaxTier
        origin.SetInherent(0, TraitLevelAffix(OriginTraitLevelId), 0);
        Assert.Equal(2, origin.TraitLevelFlat);
        Assert.Equal(4, origin.TraitLevelBonus);
        Assert.Equal(4, state.MemoryTraitLevelBonusFor(MemoryKind.Origin));
        Assert.Equal(5, trait45.MaxTier);
        Assert.Equal(5, state.TraitRankFor(trait45));

        // 超过 MaxTier 的加成被夹取：用 2 档合成特性验证（不改动真实数据）
        var capped = new HeroTrait(
            "test_trait_45",
            "测试特性（2 档）",
            requiredLevel: 45,
            icon: null,
            x: null,
            y: null,
            radius: null,
            tiers: new[]
            {
                new HeroTraitTier(1, new[] { "一档" }),
                new HeroTraitTier(2, new[] { "二档" }),
            });
        Assert.Equal(2, capped.MaxTier);
        Assert.Equal(2, state.TraitRankFor(capped));
    }

    [Fact]
    public void BaseTraitMemory_TraitLevel_OnlyAffectsBaseTrait_AndIsNotPollutedByOriginMemory()
    {
        BuildState state = NewAngerState();
        HeroTrait baseTrait = state.HeroTraits!.Hero.BaseTrait!;
        HeroTrait trait45 = Trait(state, AngerLevel45TraitId);
        HeroTrait trait60 = Trait(state, AngerLevel60TraitId);

        // 本源追忆的固有 +2 不会加到基础特性
        state.Memories.Origin.SetInherent(0, TraitLevelAffix(OriginTraitLevelId), 0);
        Assert.Equal(1, state.TraitRankFor(baseTrait));
        Assert.Equal(4, state.TraitRankFor(trait45));

        // 启用 0 号槽基础特性追忆（默认稀有 30 级 +1 → 基础特性 2 级）
        state.Memories.SetBaseTraitMemoryEnabled(true);
        MemoryState baseMemory = state.Memories.BaseTraitMemory!;
        Assert.Equal(1, baseMemory.TraitLevelBonus);
        Assert.Equal(2, state.TraitRankFor(baseTrait));

        // 基础特性追忆升到至臻 50 级（+2）并装固有「+2 英雄特性等级」→ +4 → 基础特性 5 级（clamp 到 MaxTier）
        baseMemory.SetRarity(MemoryRarity.Pinnacle);
        baseMemory.SetInherent(0, TraitLevelAffix(OriginTraitLevelId), 0);
        Assert.Equal(4, baseMemory.TraitLevelBonus);
        Assert.Equal(4, state.Memories.BaseTraitLevelBonus);
        Assert.Equal(5, baseTrait.MaxTier);
        Assert.Equal(5, state.TraitRankFor(baseTrait));
        Assert.Equal(5, state.CaptureHeroTraitSnapshot()!.BaseTraitRank);

        // 基础特性追忆的加成不会反向污染 45 / 60 级特性（它们仍只吃本源 / 守己追忆）
        Assert.Equal(4, state.TraitRankFor(trait45)); // 1 + 本源 30 级(+1) + 本源固有(+2)
        Assert.Equal(2, state.TraitRankFor(trait60));

        // 关闭基础特性追忆槽：基础特性回到 1 级，其余特性不受影响
        state.Memories.SetBaseTraitMemoryEnabled(false);
        Assert.Null(state.Memories.BaseTraitMemory);
        Assert.Equal(1, state.TraitRankFor(baseTrait));
        Assert.Equal(4, state.TraitRankFor(trait45));
        Assert.Equal(2, state.TraitRankFor(trait60));
    }

    [Fact]
    public void MemoryTraitLevelAffix_IsListedInBuildAffixList_ButAddsNoCharacterStat()
    {
        var baseline = new BuildState();
        var withAffix = new BuildState();
        withAffix.Memories.Origin.SetInherent(0, TraitLevelAffix(OriginTraitLevelId), 0);

        // 追忆固有词条在角色页词缀列表里可见（文本 +2 英雄特性等级）
        BuildAffixList list = BuildAffixListBuilder.Build(withAffix);
        Assert.Contains(
            list.Groups.SelectMany(g => g.Lines),
            l => l.Name == "英雄特性等级" && l.Text == "+2 英雄特性等级");

        // 但它不进入角色属性统计（不重复 +2、不误入任何通用词条正则）
        BuildAffixList baselineList = BuildAffixListBuilder.Build(baseline);
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> before = AffixStatCalculator.Calculate(baseline, baselineList);
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> after = AffixStatCalculator.Calculate(withAffix, list);

        Assert.Equal(before.Count, after.Count);
        foreach ((CalcAffixStatRow row, StatAffixResult result) in before)
        {
            Assert.Equal(result.ResultValue, after[row].ResultValue, 6);
            Assert.DoesNotContain(after[row].Contributions, c => c.AffixName == "英雄特性等级");
        }
    }

    [Fact]
    public void TraitLevelAffix_ExistsOnlyAsThreeMemoryInherentEntries_NoGenericAffixSource()
    {
        IReadOnlyList<AffixCatalogEntry> all = AffixCatalogBuilder.Build();

        // 词缀库 5646 条中只有追忆固有 3 条含「英雄特性等级」；天赋 / 装备 / 传奇 / 高塔 / 追忆复苏均无此文本
        List<AffixCatalogEntry> hits = all
            .Where(e => e.SearchText.Contains("英雄特性等级", StringComparison.Ordinal))
            .OrderBy(e => e.Id, StringComparer.Ordinal)
            .ToList();
        Assert.Equal(
            new[] { DisciplineTraitLevelId, OriginTraitLevelId, ProgressTraitLevelId },
            hits.Select(e => e.Id));
        Assert.All(hits, e => Assert.Equal(AffixCatalogBuilder.MemoryLibraryLabel, e.Library));
        Assert.All(hits, e => Assert.Equal("+2 英雄特性等级", e.EffectText));

        // 追忆词缀库自身也只有这 3 条（若未来新增通用词缀来源，本测试会失败并提醒补通用解析）
        Assert.Equal(3, Db.Affixes.All.Count(a => a.Name == "英雄特性等级"));
        Assert.DoesNotContain(
            all.Where(e => e.Library != AffixCatalogBuilder.MemoryLibraryLabel),
            e => e.SearchText.Contains("英雄特性等级", StringComparison.Ordinal));
    }
}
