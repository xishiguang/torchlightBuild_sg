using TorchlightBuild.Core.Memories;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 校验追忆上的两个独立可选栏（追忆复苏词缀、稀有/至臻 +20% 基础属性加成）：
/// 不占用原本 5 个词条位、单条复苏词缀、仅稀有/至臻可获得 20% 加成、英雄限定词条仅对应英雄可用。
/// </summary>
public class MemoryOptionalSlotsTests
{
    private static readonly MemoryDatabase Db = MemoryDatabase.Default;
    private static readonly MemoryRevivalDatabase Revival = MemoryRevivalDatabase.Default;

    [Fact]
    public void OptionalSlots_DoNotConsumeOriginalAffixSlotsOrSummary()
    {
        var loadout = new MemoryLoadout();
        MemoryState origin = loadout[MemoryKind.Origin];
        MemoryAffixDefinition baseAffix = Db[MemoryKind.Origin].BaseAffixes[0];
        origin.SetBaseAffix(baseAffix);

        MemorySummary before = MemoryCalculator.Summarize(loadout);
        Assert.Single(origin.AllAffixes);
        Assert.True(origin.HasAnyAffix);

        MemoryRevivalAffixDefinition sideEffect = Revival.All.First(a => a.Name == "万灵药的副作用");
        origin.SetRevivalAffix(sideEffect);
        origin.SetBaseAttributeBonus20(true);

        Assert.Single(origin.AllAffixes);
        Assert.Equal(baseAffix, origin.BaseAffix?.Definition);
        Assert.Null(origin.InherentAffixes[0]);
        Assert.Null(origin.InherentAffixes[1]);
        Assert.Null(origin.RandomAffixes[0]);
        Assert.Null(origin.RandomAffixes[1]);
        Assert.Equal(sideEffect, origin.RevivalAffix);
        Assert.True(origin.HasBaseAttributeBonus20);
        Assert.Equal(before.Strength, MemoryCalculator.Summarize(loadout).Strength);
        Assert.Equal(before.NumericAffixCount, MemoryCalculator.Summarize(loadout).NumericAffixCount);
        Assert.Single(loadout.SelectedRevivalAffixes);
        Assert.Equal(1, loadout.BaseAttributeBonusCount);

        origin.ClearAffixes();
        Assert.Empty(origin.AllAffixes);
        Assert.False(origin.HasAnyAffix);
        Assert.Equal(sideEffect, origin.RevivalAffix);
        Assert.True(origin.HasBaseAttributeBonus20);

        origin.SetRevivalAffix(null);
        origin.SetBaseAttributeBonus20(false);
        Assert.Null(origin.RevivalAffix);
        Assert.False(origin.HasBaseAttributeBonus20);
        Assert.Empty(loadout.SelectedRevivalAffixes);
        Assert.Equal(0, loadout.BaseAttributeBonusCount);
    }

    [Fact]
    public void RevivalAffix_IsSingleSelectableAndHeroLimited()
    {
        var origin = new MemoryState(MemoryKind.Origin);
        MemoryRevivalAffixDefinition sideEffect = Revival.All.First(a => a.Name == "万灵药的副作用");
        MemoryRevivalAffixDefinition copybook = Revival.All.First(a => a.Name == "基础药理学抄本");

        origin.SetRevivalAffix(sideEffect);
        Assert.Equal(sideEffect, origin.RevivalAffix);
        origin.SetRevivalAffix(copybook);
        Assert.Equal(copybook, origin.RevivalAffix);

        Assert.True(MemoryRevivalRules.IsUsableBy(copybook, "药香师·赛琪", "甘草前调"));
        Assert.False(MemoryRevivalRules.IsUsableBy(copybook, "狂人·雷恩", "怒火"));
        Assert.Equal(1, MemoryRevivalRules.MaxActiveAffixes);
    }

    [Fact]
    public void OnlyOneOfThreeHeroMemories_CanInstallRevivalAffix()
    {
        var loadout = new MemoryLoadout();
        MemoryRevivalAffixDefinition sideEffect = Revival.All.First(a => a.Name == "万灵药的副作用");
        MemoryRevivalAffixDefinition copybook = Revival.All.First(a => a.Name == "基础药理学抄本");

        Assert.Null(loadout.RevivedMemory);
        Assert.True(loadout.CanSetRevivalAffix(MemoryKind.Origin, sideEffect));
        Assert.True(loadout.CanSetRevivalAffix(MemoryKind.Discipline, sideEffect));

        loadout.SetRevivalAffix(MemoryKind.Origin, sideEffect);
        Assert.Same(loadout.Origin, loadout.RevivedMemory);
        Assert.Single(loadout.SelectedRevivalAffixes);
        Assert.True(loadout.CanSetRevivalAffix(MemoryKind.Origin, copybook));
        Assert.False(loadout.CanSetRevivalAffix(MemoryKind.Discipline, sideEffect));
        Assert.False(loadout.CanSetRevivalAffix(MemoryKind.Progress, copybook));

        // 换到守己的追忆时，本源的复苏词缀自动清空，保证三个英雄追忆中仅一件装配
        loadout.SetRevivalAffix(MemoryKind.Discipline, copybook);
        Assert.Null(loadout.Origin.RevivalAffix);
        Assert.Equal(copybook, loadout.Discipline.RevivalAffix);
        Assert.Null(loadout.Progress.RevivalAffix);
        Assert.Same(loadout.Discipline, loadout.RevivedMemory);
        Assert.Single(loadout.SelectedRevivalAffixes);

        loadout.SetRevivalAffix(MemoryKind.Discipline, null);
        Assert.Null(loadout.RevivedMemory);
        Assert.Empty(loadout.SelectedRevivalAffixes);
        Assert.True(loadout.CanSetRevivalAffix(MemoryKind.Progress, sideEffect));
    }

    [Fact]
    public void BaseTraitMemorySlot_RequiresBaseTraitSlotRevivalAffix()
    {
        var loadout = new MemoryLoadout();
        MemoryRevivalAffixDefinition baseSlotAffix = Revival.All.First(a => a.Id == "500101600");
        MemoryRevivalAffixDefinition artificialMoon = Revival.All.First(a => a.Id == "500201200");
        MemoryRevivalAffixDefinition sideEffect = Revival.All.First(a => a.Name == "万灵药的副作用");

        Assert.False(loadout.HasBaseTraitSlotRevivalAffix);
        Assert.False(loadout.CanEnableBaseTraitMemory);
        loadout.SyncBaseTraitMemory(true);
        Assert.False(loadout.HasBaseTraitMemory);

        // 普通复苏词缀与人造月亮「基础特性新增特殊追忆槽位」都不解锁「基础特性新增基础特性槽位」
        loadout.SetRevivalAffix(MemoryKind.Origin, sideEffect);
        Assert.False(loadout.HasBaseTraitSlotRevivalAffix);
        loadout.SetRevivalAffix(MemoryKind.Origin, artificialMoon);
        Assert.False(loadout.HasBaseTraitSlotRevivalAffix);
        loadout.SyncBaseTraitMemory(true);
        Assert.False(loadout.HasBaseTraitMemory);

        // 三个英雄追忆之一带有「基础特性新增基础特性槽位」→ 解锁 0 号基础特性槽位
        loadout.SetRevivalAffix(MemoryKind.Discipline, baseSlotAffix);
        Assert.True(loadout.HasBaseTraitSlotRevivalAffix);
        Assert.True(loadout.CanEnableBaseTraitMemory);
        Assert.Same(loadout.Discipline, loadout.BaseTraitSlotRevivalSource);
        loadout.SyncBaseTraitMemory(true);
        Assert.True(loadout.HasBaseTraitMemory);
        Assert.Equal(MemoryRules.ArtificialMoonValueScale, loadout.BaseTraitMemory!.BaseAndRandomValueScale);

        // 清除该词缀后自动关闭 0 号槽，基础特性回到默认 1 级
        loadout.SetRevivalAffix(MemoryKind.Discipline, null);
        Assert.False(loadout.HasBaseTraitSlotRevivalAffix);
        loadout.SyncBaseTraitMemory(true);
        Assert.False(loadout.HasBaseTraitMemory);
        Assert.Equal(0, loadout.BaseTraitLevelBonus);
    }

    [Fact]
    public void BaseTraitSlotRarityAndKind_FollowRevivalAffixTierDescription()
    {
        var loadout = new MemoryLoadout();

        // T1（卓越及以下品质）：允许 稀有 / 卓越，不显示至臻；本源追忆，数值 -60%
        MemoryRevivalAffixDefinition t1 = Revival.All.First(a => a.Id == "500101600");
        loadout.SetRevivalAffix(MemoryKind.Origin, t1);
        Assert.Equal(MemoryRarity.Excellent, loadout.BaseTraitSlotMaxRarity);
        Assert.Equal(MemoryKind.Origin, loadout.BaseTraitSlotKind);
        Assert.Equal(MemoryRules.BaseTraitSlotT1ValueScale, loadout.BaseTraitSlotValueScale);
        Assert.Equal(new[] { MemoryRarity.Rare, MemoryRarity.Excellent }, loadout.AllowedRaritiesForBaseTraitSlot);
        loadout.SyncBaseTraitMemory(true);
        Assert.Equal(MemoryKind.Origin, loadout.BaseTraitMemory!.Kind);
        Assert.Equal(MemoryRules.BaseTraitSlotT1ValueScale, loadout.BaseTraitMemory.BaseAndRandomValueScale);
        loadout.BaseTraitMemory.SetRarity(MemoryRarity.Excellent);
        Assert.Equal(40, loadout.BaseTraitMemory.Level);

        // T2（稀有及以下品质）：仅允许 稀有；不显示卓越 / 至臻；守己追忆，数值 -35%
        MemoryRevivalAffixDefinition t2 = Revival.All.First(a => a.Id == "500101801");
        loadout.SetRevivalAffix(MemoryKind.Discipline, t2);
        Assert.Equal(MemoryRarity.Rare, loadout.BaseTraitSlotMaxRarity);
        Assert.Equal(MemoryKind.Discipline, loadout.BaseTraitSlotKind);
        Assert.Equal(MemoryRules.BaseTraitSlotT2ValueScale, loadout.BaseTraitSlotValueScale);
        Assert.Equal(new[] { MemoryRarity.Rare }, loadout.AllowedRaritiesForBaseTraitSlot);

        // 切换到 T2 时自动将 0 号槽钳制为稀有、切换为守己并更新数值倍率
        loadout.SyncBaseTraitMemory(true);
        Assert.Equal(MemoryKind.Discipline, loadout.BaseTraitMemory!.Kind);
        Assert.Equal(MemoryRarity.Rare, loadout.BaseTraitMemory.Rarity);
        Assert.Equal(30, loadout.BaseTraitMemory.Level);
        Assert.Equal(MemoryRules.BaseTraitSlotT2ValueScale, loadout.BaseTraitMemory.BaseAndRandomValueScale);

        // 奋进 T2 同理
        MemoryRevivalAffixDefinition progressT2 = Revival.All.First(a => a.Id == "500101701");
        loadout.SetRevivalAffix(MemoryKind.Progress, progressT2);
        Assert.Equal(MemoryRarity.Rare, loadout.BaseTraitSlotMaxRarity);
        Assert.Equal(MemoryKind.Progress, loadout.BaseTraitSlotKind);
    }

    [Fact]
    public void BaseAttributeBonus20_OnlyAvailableForRareAndPinnacle()
    {
        Assert.True(MemoryRules.CanHaveBaseAttributeBonus(MemoryRarity.Rare));
        Assert.False(MemoryRules.CanHaveBaseAttributeBonus(MemoryRarity.Excellent));
        Assert.True(MemoryRules.CanHaveBaseAttributeBonus(MemoryRarity.Pinnacle));
        Assert.Equal(20, MemoryRules.BaseAttributeBonusPercent);

        var memory = new MemoryState(MemoryKind.Origin);
        memory.SetRarity(MemoryRarity.Pinnacle);
        memory.SetBaseAttributeBonus20(true);
        Assert.True(memory.HasBaseAttributeBonus20);

        // 切换至卓越（不可获得该加成）时自动清除
        memory.SetRarity(MemoryRarity.Excellent);
        Assert.False(memory.HasBaseAttributeBonus20);
        Assert.Throws<InvalidOperationException>(() => memory.SetBaseAttributeBonus20(true));

        memory.SetRarity(MemoryRarity.Rare);
        memory.SetBaseAttributeBonus20(true);
        Assert.True(memory.HasBaseAttributeBonus20);
    }
}
