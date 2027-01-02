using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Equipment;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Memories;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 校验追忆上的两个独立可选栏（追忆复苏词缀、+20% 基础属性加成）：
/// 不占用原本 5 个词条位、单条复苏词缀、+20% 仅作用于带有追忆复苏词缀的稀有/卓越英雄追忆（至臻不适用）、
/// 英雄限定词条仅对应英雄可用。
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
        // 复苏词缀本身只是可选状态，不新增词条、不改变数值
        Assert.Equal(before.Strength, MemoryCalculator.Summarize(loadout).Strength);
        origin.SetBaseAttributeBonus20(true);

        Assert.Single(origin.AllAffixes);
        Assert.Equal(baseAffix, origin.BaseAffix?.Definition);
        Assert.Null(origin.InherentAffixes[0]);
        Assert.Null(origin.InherentAffixes[1]);
        Assert.Null(origin.RandomAffixes[0]);
        Assert.Null(origin.RandomAffixes[1]);
        Assert.Equal(sideEffect, origin.RevivalAffix);
        Assert.True(origin.HasBaseAttributeBonus20);
        // +20% 直接计入基底词条：不新增词条位，但 Strength ×1.2
        Assert.Equal(before.Strength * 1.2, MemoryCalculator.Summarize(loadout).Strength, 6);
        Assert.Equal(before.NumericAffixCount, MemoryCalculator.Summarize(loadout).NumericAffixCount);
        Assert.Single(loadout.SelectedRevivalAffixes);
        Assert.Equal(1, loadout.BaseAttributeBonusCount);

        origin.ClearAffixes();
        Assert.Empty(origin.AllAffixes);
        Assert.False(origin.HasAnyAffix);
        Assert.Equal(sideEffect, origin.RevivalAffix);
        Assert.True(origin.HasBaseAttributeBonus20);

        origin.SetRevivalAffix(null);
        Assert.Null(origin.RevivalAffix);
        Assert.False(origin.HasBaseAttributeBonus20); // 失去复苏词缀时自动清除 +20% 加成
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
        // 默认取词缀区间上限满值（-55% → ×0.45），与装备页 roll 默认满值一致
        Assert.Equal(-55, loadout.BaseTraitSlotRollValue);
        Assert.Equal(MemoryRules.BaseTraitSlotT1DefaultValueScale, loadout.BaseTraitMemory!.BaseAndRandomValueScale);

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

        // T1（卓越及以下品质）：允许 稀有 / 卓越，不显示至臻；本源追忆，默认满值 -55% → ×0.45
        MemoryRevivalAffixDefinition t1 = Revival.All.First(a => a.Id == "500101600");
        loadout.SetRevivalAffix(MemoryKind.Origin, t1);
        Assert.Equal(MemoryRarity.Excellent, loadout.BaseTraitSlotMaxRarity);
        Assert.Equal(MemoryKind.Origin, loadout.BaseTraitSlotKind);
        Assert.Equal(MemoryRules.BaseTraitSlotT1DefaultValueScale, loadout.BaseTraitSlotValueScale);
        Assert.Equal(new[] { MemoryRarity.Rare, MemoryRarity.Excellent }, loadout.AllowedRaritiesForBaseTraitSlot);
        loadout.SyncBaseTraitMemory(true);
        Assert.Equal(MemoryKind.Origin, loadout.BaseTraitMemory!.Kind);
        Assert.Equal(MemoryRules.BaseTraitSlotT1DefaultValueScale, loadout.BaseTraitMemory.BaseAndRandomValueScale);
        loadout.BaseTraitMemory.SetRarity(MemoryRarity.Excellent);
        Assert.Equal(40, loadout.BaseTraitMemory.Level);

        // T2（稀有及以下品质）：仅允许 稀有；不显示卓越 / 至臻；守己追忆，默认满值 -30% → ×0.70
        MemoryRevivalAffixDefinition t2 = Revival.All.First(a => a.Id == "500101801");
        loadout.SetRevivalAffix(MemoryKind.Discipline, t2);
        Assert.Equal(MemoryRarity.Rare, loadout.BaseTraitSlotMaxRarity);
        Assert.Equal(MemoryKind.Discipline, loadout.BaseTraitSlotKind);
        Assert.Equal(MemoryRules.BaseTraitSlotT2DefaultValueScale, loadout.BaseTraitSlotValueScale);
        Assert.Equal(new[] { MemoryRarity.Rare }, loadout.AllowedRaritiesForBaseTraitSlot);

        // 切换到 T2 时自动将 0 号槽钳制为稀有、切换为守己并更新数值倍率
        loadout.SyncBaseTraitMemory(true);
        Assert.Equal(MemoryKind.Discipline, loadout.BaseTraitMemory!.Kind);
        Assert.Equal(MemoryRarity.Rare, loadout.BaseTraitMemory.Rarity);
        Assert.Equal(30, loadout.BaseTraitMemory.Level);
        Assert.Equal(MemoryRules.BaseTraitSlotT2DefaultValueScale, loadout.BaseTraitMemory.BaseAndRandomValueScale);

        // 奋进 T2 同理
        MemoryRevivalAffixDefinition progressT2 = Revival.All.First(a => a.Id == "500101701");
        loadout.SetRevivalAffix(MemoryKind.Progress, progressT2);
        Assert.Equal(MemoryRarity.Rare, loadout.BaseTraitSlotMaxRarity);
        Assert.Equal(MemoryKind.Progress, loadout.BaseTraitSlotKind);
    }

    [Fact]
    public void BaseAttributeBonus20_OnlyAvailableForRareOrExcellentWithRevivalAffix()
    {
        Assert.True(MemoryRules.CanHaveBaseAttributeBonus(MemoryRarity.Rare));
        Assert.True(MemoryRules.CanHaveBaseAttributeBonus(MemoryRarity.Excellent));
        Assert.False(MemoryRules.CanHaveBaseAttributeBonus(MemoryRarity.Pinnacle));
        Assert.Equal(20, MemoryRules.BaseAttributeBonusPercent);

        var memory = new MemoryState(MemoryKind.Origin);
        MemoryRevivalAffixDefinition sideEffect = Revival.All.First(a => a.Name == "万灵药的副作用");

        // 未装配追忆复苏词缀：不可获得 +20% 加成
        Assert.False(memory.CanHaveBaseAttributeBonus);
        Assert.Throws<InvalidOperationException>(() => memory.SetBaseAttributeBonus20(true));

        // 稀有（30 级）+ 复苏词缀：可获得
        memory.SetRevivalAffix(sideEffect);
        Assert.True(memory.CanHaveBaseAttributeBonus);
        memory.SetBaseAttributeBonus20(true);
        Assert.True(memory.HasBaseAttributeBonus20);

        // 切换至至臻（50 级，不可获得该加成）时自动清除
        memory.SetRarity(MemoryRarity.Pinnacle);
        Assert.False(memory.HasBaseAttributeBonus20);
        Assert.Throws<InvalidOperationException>(() => memory.SetBaseAttributeBonus20(true));

        // 卓越（40 级）+ 复苏词缀：可获得
        memory.SetRarity(MemoryRarity.Excellent);
        Assert.True(memory.CanHaveBaseAttributeBonus);
        memory.SetBaseAttributeBonus20(true);
        Assert.True(memory.HasBaseAttributeBonus20);

        // 清除复苏词缀时自动清除该加成
        memory.SetRevivalAffix(null);
        Assert.False(memory.HasBaseAttributeBonus20);
        Assert.False(memory.CanHaveBaseAttributeBonus);
        Assert.Throws<InvalidOperationException>(() => memory.SetBaseAttributeBonus20(true));
    }

    [Fact]
    public void BaseAttributeBonus20_OnlyFollowsRevivedHeroMemory()
    {
        var loadout = new MemoryLoadout();
        MemoryState origin = loadout[MemoryKind.Origin];
        MemoryState discipline = loadout[MemoryKind.Discipline];
        MemoryRevivalAffixDefinition sideEffect = Revival.All.First(a => a.Name == "万灵药的副作用");
        origin.SetBaseAffix(Db[MemoryKind.Origin].BaseAffixes[0]);
        discipline.SetBaseAffix(Db[MemoryKind.Discipline].BaseAffixes[0]);

        loadout.SetRevivalAffix(MemoryKind.Origin, sideEffect);
        origin.SetBaseAttributeBonus20(true);
        Assert.Equal(1, loadout.BaseAttributeBonusCount);
        Assert.False(discipline.CanHaveBaseAttributeBonus);
        Assert.Throws<InvalidOperationException>(() => discipline.SetBaseAttributeBonus20(true));

        // 复苏词缀转移到守己：本源的 +20% 自动清除，仅守己可获得
        loadout.SetRevivalAffix(MemoryKind.Discipline, sideEffect);
        Assert.False(origin.HasBaseAttributeBonus20);
        Assert.Null(origin.RevivalAffix);
        Assert.True(discipline.CanHaveBaseAttributeBonus);
        discipline.SetBaseAttributeBonus20(true);
        Assert.Equal(1, loadout.BaseAttributeBonusCount);
        Assert.Equal(1.2, discipline.BaseAttributeBonusScale, 6);
        Assert.Equal(1.0, origin.BaseAttributeBonusScale, 6);

        // 0 号基础特性槽不是装配追忆复苏词缀的英雄追忆，不继承该加成
        loadout.SetBaseTraitMemoryEnabled(true);
        Assert.False(loadout.BaseTraitMemory!.HasBaseAttributeBonus20);
        Assert.False(loadout.BaseTraitMemory.CanHaveBaseAttributeBonus);
    }

    [Fact]
    public void HeroLimitedRevivalAffixes_MatchRealHeroNames()
    {
        // 词缀限定写作「药香师·赛琪|甘草前调」，英雄数据写作「药香师 赛琪」：空白与间隔号视为等价
        MemoryRevivalAffixDefinition sideEffect = Revival.All.First(a => a.Name == "万灵药的副作用");
        Assert.True(MemoryRevivalRules.IsUsableBy(sideEffect, "药香师 赛琪", "甘草前调"));
        Assert.True(MemoryRevivalRules.IsUsableBy(sideEffect, "药香师·赛琪", "甘草前调"));
        Assert.False(MemoryRevivalRules.IsUsableBy(sideEffect, "药香师 赛琪", "冰结之心"));
        Assert.False(MemoryRevivalRules.IsUsableBy(sideEffect, "狂人 雷恩", "怒火"));

        // 37 条英雄限定词缀：每条都能匹配到唯一一个真实英雄形态（按 Hero.Name + Hero.TraitName），
        // 且 28 个英雄形态每个至少有 1 条专属词缀（不会因为名称写法差异被全部过滤）
        IReadOnlyList<MemoryRevivalAffixDefinition> restricted = Revival.All.Where(a => a.IsHeroSpecific).ToList();
        Assert.Equal(37, restricted.Count);

        int matched = 0;
        foreach (Hero hero in HeroDatabase.Default.Heroes)
        {
            IReadOnlyList<MemoryRevivalAffixDefinition> usable = restricted
                .Where(a => MemoryRevivalRules.IsUsableBy(a, hero.Name, hero.TraitName))
                .ToList();
            Assert.True(usable.Count > 0, $"{hero.Name} · {hero.TraitName} 没有可用的英雄限定词缀");
            string expectedLimitation = $"{hero.Name}|{hero.TraitName}".Replace(" ", "·");
            Assert.All(usable, a => Assert.Equal(expectedLimitation, a.HeroLimitation));
            matched += usable.Count;
        }

        Assert.Equal(restricted.Count, matched);
    }

    [Fact]
    public void SwitchingHero_RemovesRevivalAffixThatOnlyWorksForOtherHero()
    {
        var loadout = new MemoryLoadout();
        MemoryRevivalAffixDefinition sideEffect = Revival.All.First(a => a.Name == "万灵药的副作用");
        loadout.SetRevivalAffix(MemoryKind.Origin, sideEffect);

        Assert.True(loadout.CanSetRevivalAffix(MemoryKind.Origin, sideEffect, "药香师 赛琪", "甘草前调"));
        Assert.False(loadout.CanSetRevivalAffix(MemoryKind.Discipline, sideEffect, "药香师 赛琪", "甘草前调")); // 仅一件可装配
        Assert.False(loadout.CanSetRevivalAffix(MemoryKind.Discipline, sideEffect, "狂人 雷恩", "怒火")); // 英雄不匹配

        // 当前英雄可用：保留
        Assert.Empty(loadout.RemoveUnusableRevivalAffixes("药香师 赛琪", "甘草前调"));
        Assert.Same(sideEffect, loadout.Origin.RevivalAffix);

        // 换到其他英雄：移除并返回被移除的词缀
        IReadOnlyList<MemoryRevivalAffixDefinition> removed = loadout.RemoveUnusableRevivalAffixes("狂人 雷恩", "怒火");
        Assert.Equal(new[] { sideEffect }, removed);
        Assert.Null(loadout.Origin.RevivalAffix);
        Assert.Null(loadout.RevivedMemory);
        Assert.Empty(loadout.SelectedRevivalAffixes);
    }

    [Fact]
    public void HeroTraitSnapshot_OnlyExposesRevivalAffixUsableByCurrentHero()
    {
        MemoryRevivalAffixDefinition sideEffect = Revival.All.First(a => a.Name == "万灵药的副作用");
        var state = new BuildState { SelectedHeroId = "Anger", Level = 90 };
        Hero anger = HeroDatabase.Default.Find("Anger")!;
        var selection = new HeroTraitSelection(anger, state.Level, state.IsMemoryCarried);
        selection.SelectDefaults();
        state.HeroTraits = selection;
        state.Memories.SetRevivalAffix(MemoryKind.Origin, sideEffect);

        // 药香师专属词缀对狂人·怒火不生效
        Assert.Equal(string.Empty, HeroTraitSnapshot.Capture(state)!.SelectedRevivalAffixId);

        // 切到药香师·甘草前调后可生效
        Hero sage = HeroDatabase.Default.Find("Licorice_Note")!;
        state.SelectedHeroId = sage.Id;
        var sageSelection = new HeroTraitSelection(sage, state.Level, state.IsMemoryCarried);
        sageSelection.SelectDefaults();
        state.HeroTraits = sageSelection;
        Assert.Equal(sideEffect.Id, HeroTraitSnapshot.Capture(state)!.SelectedRevivalAffixId);
    }

    [Fact]
    public void ImportJson_RemovesRevivalAffixNotUsableByImportedHero()
    {
        MemoryRevivalAffixDefinition sideEffect = Revival.All.First(a => a.Name == "万灵药的副作用");
        var source = new BuildState { SelectedHeroId = "Anger", Level = 90 };
        Hero anger = HeroDatabase.Default.Find("Anger")!;
        var selection = new HeroTraitSelection(anger, source.Level, source.IsMemoryCarried);
        selection.SelectDefaults();
        source.HeroTraits = selection;
        source.Memories.SetRevivalAffix(MemoryKind.Origin, sideEffect);

        string json = BuildDataTransfer.Serialize(source);

        var target = new BuildState();
        BuildImportSummary summary = BuildDataTransfer.ImportJson(target, json);

        Assert.Null(target.Memories.Origin.RevivalAffix);
        Assert.Null(target.Memories.RevivedMemory);
        Assert.Contains(summary.Warnings, w => w.Contains("万灵药的副作用", StringComparison.Ordinal)
            && w.Contains("不可用", StringComparison.Ordinal)
            && w.Contains("已移除", StringComparison.Ordinal));

        // 英雄匹配时保留该词缀
        source.SelectedHeroId = "Licorice_Note";
        Hero sage = HeroDatabase.Default.Find("Licorice_Note")!;
        var sageSelection = new HeroTraitSelection(sage, source.Level, source.IsMemoryCarried);
        sageSelection.SelectDefaults();
        source.HeroTraits = sageSelection;
        json = BuildDataTransfer.Serialize(source);

        var compatible = new BuildState();
        BuildImportSummary compatibleSummary = BuildDataTransfer.ImportJson(compatible, json);
        Assert.Same(sideEffect, compatible.Memories.Origin.RevivalAffix);
        Assert.DoesNotContain(compatibleSummary.Warnings, w => w.Contains("万灵药的副作用", StringComparison.Ordinal));
    }

    [Fact]
    public void BaseTraitSlotRoll_RangeOptionsAndDefaultFollowAffixTier()
    {
        MemoryRevivalAffixDefinition t1 = Revival.All.First(a => a.Id == "500101600");
        MemoryRevivalAffixDefinition t2 = Revival.All.First(a => a.Id == "500101801");
        MemoryRevivalAffixDefinition artificialMoon = Revival.All.First(a => a.Id == "500201200");

        // 与装备页 roll 下拉一致：列出词缀区间内全部整数值，默认取上限满值
        Assert.Equal(new double[] { -60, -59, -58, -57, -56, -55 }, MemoryLoadout.RollRangeForBaseTraitSlotAffix(t1)!.RollValues());
        Assert.Equal(new double[] { -35, -34, -33, -32, -31, -30 }, MemoryLoadout.RollRangeForBaseTraitSlotAffix(t2)!.RollValues());
        Assert.Null(MemoryLoadout.RollRangeForBaseTraitSlotAffix(artificialMoon)); // 固定 -60%，无 roll 区间

        var loadout = new MemoryLoadout();
        loadout.SetRevivalAffix(MemoryKind.Origin, t1, new[] { -58.0 });
        Assert.Equal(-58, loadout.BaseTraitSlotRollValue);
        Assert.Equal(0.42, loadout.BaseTraitSlotValueScale, 6);
        loadout.SyncBaseTraitMemory(true);
        Assert.Equal(0.42, loadout.BaseTraitMemory!.BaseAndRandomValueScale, 6);

        // 切换至 T2（区间 -35 ~ -30）：默认上限满值 -30 → ×0.70
        loadout.SetRevivalAffix(MemoryKind.Discipline, t2);
        Assert.Equal(-30, loadout.BaseTraitSlotRollValue);
        Assert.Equal(MemoryRules.BaseTraitSlotT2DefaultValueScale, loadout.BaseTraitSlotValueScale, 6);
        loadout.SetBaseTraitSlotRollValue(-100); // 越界钳制到下限 -35
        Assert.Equal(-35, loadout.BaseTraitSlotRollValue);
        Assert.Equal(MemoryRules.BaseTraitSlotT2ValueScale, loadout.BaseTraitSlotValueScale, 6);
        Assert.Equal(MemoryRules.BaseTraitSlotT2ValueScale, loadout.BaseTraitMemory!.BaseAndRandomValueScale, 6);
    }

    [Fact]
    public void BaseTraitSlotRoll_DirectlyScalesSlot0DisplayAndCalculation()
    {
        var loadout = new MemoryLoadout();
        MemoryRevivalAffixDefinition t1 = Revival.All.First(a => a.Id == "500101600");
        loadout.SetRevivalAffix(MemoryKind.Origin, t1, new[] { -60.0 });
        loadout.SyncBaseTraitMemory(true);
        MemoryState slot0 = loadout.BaseTraitMemory!;

        MemoryAffixDefinition baseAffix = Db[MemoryKind.Origin].BaseAffixes[0];
        slot0.SetBaseAffix(baseAffix);
        double full = baseAffix.ValueAt(baseAffix.TierIndexForRarity(slot0.Rarity), 1.0);

        // roll -60% → ×0.40，展示文本、属性汇总与数值汇总同步缩放
        Assert.Equal(0.40, slot0.BaseAndRandomValueScale, 6);
        Assert.Equal(full * 0.40, slot0.BaseAffixValue, 6);
        Assert.Equal(baseAffix.TierAt(baseAffix.TierIndexForRarity(slot0.Rarity)).TextForScaledValue(full * 0.40), slot0.BaseAffixText);
        Assert.Equal(full * 0.40, MemoryCalculator.Summarize(loadout).Strength, 6);
        Assert.Contains(MemoryAttributeListBuilder.Build(loadout),
            l => l.ValueText == $"+{EquipmentAffixRange.FormatNumber(full * 0.40)}");

        // 调整 roll 到 -55% → ×0.45，保留已装配词条与各自 roll，仅数值倍率随 roll 变化
        loadout.SetBaseTraitSlotRollValue(-55);
        Assert.Equal(-55, loadout.BaseTraitSlotRollValue);
        Assert.Equal(0.45, slot0.BaseAndRandomValueScale, 6);
        Assert.Equal(baseAffix, slot0.BaseAffix?.Definition);
        Assert.Equal(full * 0.45, slot0.BaseAffixValue, 6);
        Assert.Equal(baseAffix.TierAt(baseAffix.TierIndexForRarity(slot0.Rarity)).TextForScaledValue(full * 0.45), slot0.BaseAffixText);
        Assert.Equal(full * 0.45, MemoryCalculator.Summarize(loadout).Strength, 6);
        Assert.Contains(MemoryAttributeListBuilder.Build(loadout),
            l => l.ValueText == $"+{EquipmentAffixRange.FormatNumber(full * 0.45)}");
    }

    [Fact]
    public void BuildDataTransfer_RoundTripsBaseTraitSlotRoll()
    {
        var source = new BuildState();
        MemoryLoadout sourceLoadout = source.Memories;
        sourceLoadout.SetRevivalAffix(MemoryKind.Origin, Revival.All.First(a => a.Id == "500101600"), new[] { -57.0 });
        sourceLoadout.SyncBaseTraitMemory(true);
        MemoryAffixDefinition baseAffix = Db[MemoryKind.Origin].BaseAffixes[0];
        sourceLoadout.BaseTraitMemory!.SetBaseAffix(baseAffix);

        string json = BuildDataTransfer.Serialize(source);
        var target = new BuildState();
        BuildDataTransfer.ImportJson(target, json);

        Assert.Equal(-57, target.Memories.BaseTraitSlotRollValue);
        Assert.Equal(0.43, target.Memories.BaseTraitSlotValueScale, 6);
        Assert.Equal(0.43, target.Memories.BaseTraitMemory!.BaseAndRandomValueScale, 6);
        Assert.Equal(sourceLoadout.BaseTraitMemory.BaseAffixValue, target.Memories.BaseTraitMemory.BaseAffixValue, 6);
    }

    [Fact]
    public void BaseAttributeBonus20_DirectlyScalesBaseAffixDisplayAndCalculation()
    {
        var state = new BuildState();
        MemoryLoadout loadout = state.Memories;
        MemoryState origin = loadout[MemoryKind.Origin];
        origin.SetRarity(MemoryRarity.Excellent); // 卓越 40 级
        MemoryRevivalAffixDefinition sideEffect = Revival.All.First(a => a.Name == "万灵药的副作用");
        origin.SetRevivalAffix(sideEffect);
        MemoryAffixDefinition baseAffix = Db[MemoryKind.Origin].BaseAffixes[0]; // 卓越档 +90 力量
        MemoryAffixDefinition randomAffix = Db[MemoryKind.Origin].RandomAffixes.First(a => a.Numeric);
        origin.SetBaseAffix(baseAffix);
        origin.SetRandom(0, randomAffix);
        // 卓越品质下随机词条受稀有度 T 阶上限约束（最高 T1），按实际档位取基准值
        int randomTierIndex = origin.RandomAffixes[0]!.TierIndex;
        double randomValue = randomAffix.ValueAt(randomTierIndex, MemoryAffixRef.DefaultRatio);

        Assert.Equal(1.0, origin.BaseAttributeBonusScale, 6);
        Assert.Equal("+90 力量", origin.BaseAffixText);
        Assert.Equal(90, origin.BaseAffixValue, 6);
        Assert.Equal(90, MemoryCalculator.Summarize(loadout).Strength, 6);

        origin.SetBaseAttributeBonus20(true);
        Assert.Equal(1.2, origin.BaseAttributeBonusScale, 6);
        Assert.Equal(1.2, origin.ValueScaleFor(MemoryAffixSlot.Base), 6);
        Assert.Equal(1.0, origin.ValueScaleFor(MemoryAffixSlot.Inherent), 6);
        Assert.Equal(1.0, origin.ValueScaleFor(MemoryAffixSlot.Random), 6);
        Assert.Equal("+108 力量", origin.BaseAffixText);
        Assert.Equal(108, origin.BaseAffixValue, 6);
        Assert.Equal(randomValue, origin.EffectiveAffixValue(origin.RandomAffixes[0]!), 6);
        Assert.Equal(108, MemoryCalculator.Summarize(loadout).Strength, 6);
        Assert.Contains(MemoryAttributeListBuilder.Build(loadout), l => l.Name == "力量" && l.ValueText == "+108");

        // 计算页词缀列表：基础词条文本与分组副标题同步体现加成
        BuildAffixList affixList = BuildAffixListBuilder.Build(state);
        BuildAffixGroup originGroup = affixList.Tabs
            .SelectMany(t => t.Groups)
            .First(g => g.ItemTitle.Contains("本源的追忆", StringComparison.Ordinal));
        Assert.Contains("基础属性 +20%", originGroup.ItemSubtitle);
        Assert.Equal("+108 力量", originGroup.Lines[0].Text);

        // 与 0 号槽复苏减免叠加：×0.4 ×1.2 = ×0.48；随机词条仅受 ×0.4 影响
        origin.BaseAndRandomValueScale = 0.4;
        Assert.Equal(0.48, origin.ValueScaleFor(MemoryAffixSlot.Base), 6);
        Assert.Equal(43.2, origin.BaseAffixValue, 6);
        Assert.Equal("+43.2 力量", origin.BaseAffixText);
        Assert.Equal(randomValue * 0.4, origin.EffectiveAffixValue(origin.RandomAffixes[0]!), 6);

        // 关闭后恢复原值
        origin.SetBaseAttributeBonus20(false);
        Assert.Equal(0.4, origin.ValueScaleFor(MemoryAffixSlot.Base), 6);
        Assert.Equal(36, origin.BaseAffixValue, 6);
        Assert.Equal("+36 力量", origin.BaseAffixText);

        // 清除复苏词缀同样自动清除加成与倍率
        origin.SetBaseAttributeBonus20(true);
        origin.SetRevivalAffix(null);
        Assert.False(origin.HasBaseAttributeBonus20);
        Assert.Equal(0.4, origin.ValueScaleFor(MemoryAffixSlot.Base), 6);
    }

    [Fact]
    public void BuildDataTransfer_RoundTripsBaseAttributeBonus20()
    {
        var source = new BuildState();
        MemoryState origin = source.Memories[MemoryKind.Origin];
        origin.SetRarity(MemoryRarity.Excellent);
        origin.SetRevivalAffix(Revival.All.First(a => !a.IsHeroSpecific));
        origin.SetBaseAffix(Db[MemoryKind.Origin].BaseAffixes[0]);
        origin.SetBaseAttributeBonus20(true);

        string json = BuildDataTransfer.Serialize(source);
        var target = new BuildState();
        BuildImportSummary summary = BuildDataTransfer.ImportJson(target, json);

        Assert.True(target.Memories[MemoryKind.Origin].HasBaseAttributeBonus20);
        Assert.Equal(108, target.Memories[MemoryKind.Origin].BaseAffixValue, 6);
        Assert.Equal(108, MemoryCalculator.Summarize(target.Memories).Strength, 6);
        Assert.DoesNotContain(summary.Warnings, w => w.Contains("基础属性加成", StringComparison.Ordinal));

        // 至臻追忆即使存档带有该标记，导入时也应忽略并给出警告
        BuildDataSnapshot snapshot = BuildDataTransfer.Parse(json);
        MemorySlotSnapshot? slot = snapshot.Character.Memories.FirstOrDefault(m => m.Kind == (int)MemoryKind.Origin);
        Assert.NotNull(slot);
        slot!.Rarity = MemoryRarity.Pinnacle.ToString();
        var pinnacleTarget = new BuildState();
        BuildImportSummary pinnacleSummary = BuildDataTransfer.Import(pinnacleTarget, snapshot);
        Assert.False(pinnacleTarget.Memories[MemoryKind.Origin].HasBaseAttributeBonus20);
        Assert.Contains(pinnacleSummary.Warnings, w => w.Contains("基础属性加成", StringComparison.Ordinal));

        // 未装配追忆复苏词缀的追忆即使存档带有该标记，导入时也应忽略并给出警告
        slot.Rarity = MemoryRarity.Excellent.ToString();
        slot.RevivalAffixId = null;
        var noRevivalTarget = new BuildState();
        BuildImportSummary noRevivalSummary = BuildDataTransfer.Import(noRevivalTarget, snapshot);
        Assert.False(noRevivalTarget.Memories[MemoryKind.Origin].HasBaseAttributeBonus20);
        Assert.Contains(noRevivalSummary.Warnings, w => w.Contains("未装配追忆复苏词缀", StringComparison.Ordinal));
    }
}
