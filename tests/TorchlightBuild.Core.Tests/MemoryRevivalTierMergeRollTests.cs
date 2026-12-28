using TorchlightBuild.Core.Equipment;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Memories;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 追忆复苏词缀选择的「同类词条合并 T 阶 + 可选 roll 值」（参考装备词缀选择）核心规则测试：
/// 分组成 60 族（13 组复苏词缀 + 47 组特殊随机词缀）、括号 en-dash 区间解析与 roll 渲染、
/// 存储 / 切 T 阶 / 清空与钳制、专属开关与 BD 导入导出保留所选 T 阶与 roll 值。
/// </summary>
public class MemoryRevivalTierMergeRollTests
{
    private static readonly MemoryRevivalDatabase Revival = MemoryRevivalDatabase.Default;

    [Fact]
    public void Groups_MergeTiersIntoSixtyFamiliesWithoutLosingDefinitions()
    {
        IReadOnlyList<MemoryRevivalAffixGroup> groups = Revival.Groups;
        Assert.Equal(60, groups.Count);
        Assert.Equal(13, groups.Count(g => g.Type == "复苏词缀"));
        Assert.Equal(47, groups.Count(g => g.Type == "特殊随机词缀"));

        var revivalGroups = groups.Where(g => g.Type == "复苏词缀").ToList();
        Assert.Equal(10, revivalGroups.Count(g => g.TierCount == 3));
        Assert.Equal(3, revivalGroups.Count(g => g.TierCount == 2));
        Assert.All(groups.Where(g => g.Type == "特殊随机词缀"), g =>
        {
            Assert.Equal(1, g.TierCount);
            Assert.Equal(0, g.BestTier.Tier);
        });

        // 每个分组的档位由好到差（T1 → T2 → T3 / T1 → T2），同组共享英雄限定且 tier 不重复
        foreach (MemoryRevivalAffixGroup group in groups)
        {
            Assert.Equal(group.TierCount, group.Tiers.Select(t => t.Id).Distinct(StringComparer.Ordinal).Count());
            Assert.Equal(group.Tiers.Select(t => t.Tier), group.Tiers.Select(t => t.Tier).OrderBy(x => x));
            Assert.All(group.Tiers, t =>
            {
                Assert.Equal(group.HeroLimitation, t.HeroLimitation);
                Assert.Equal(group.IsHeroSpecific, t.IsHeroSpecific);
                Assert.Same(t, Revival.Find(t.Id));
            });
        }

        // 83 条定义恰好被全部 60 组覆盖一次
        Assert.Equal(83, groups.Sum(g => g.TierCount));
        Assert.Equal(
            Revival.All.Select(a => a.Id).OrderBy(x => x, StringComparer.Ordinal),
            groups.SelectMany(g => g.Tiers.Select(t => t.Id)).OrderBy(x => x, StringComparer.Ordinal));
    }

    [Fact]
    public void Groups_KeepSpecificTiersAndDoNotMixDifferentMemoriesSlotAffixes()
    {
        MemoryRevivalAffixGroup allAttr = Assert.Single(Revival.Groups, g => g.Tiers.Any(t => t.Id == "500100400"));
        Assert.Equal(new[] { "500100400", "500100401", "500100402" }, allAttr.Tiers.Select(t => t.Id));
        Assert.Equal(new[] { "T1", "T2", "T3" }, allAttr.Tiers.Select(t => t.TierLabel));
        Assert.Equal(3, allAttr.TierCount);
        Assert.Equal(1, allAttr.BestTier.Tier);

        // 本源 / 奋进 / 守己「基础特性新增基础特性槽位」文本模板相近，但必须是三个不同的词缀族
        MemoryRevivalAffixGroup originSlot = Assert.Single(Revival.Groups, g => g.Tiers.Any(t => t.Id == "500101600"));
        MemoryRevivalAffixGroup progressSlot = Assert.Single(Revival.Groups, g => g.Tiers.Any(t => t.Id == "500101700"));
        MemoryRevivalAffixGroup disciplineSlot = Assert.Single(Revival.Groups, g => g.Tiers.Any(t => t.Id == "500101800"));
        Assert.Equal(3, new[] { originSlot.FamilyKey, progressSlot.FamilyKey, disciplineSlot.FamilyKey }.Distinct().Count());
        Assert.Equal(new[] { "500101600", "500101601" }, originSlot.Tiers.Select(t => t.Id));
        Assert.Equal(new[] { "500101700", "500101701" }, progressSlot.Tiers.Select(t => t.Id));
        Assert.Equal(new[] { "500101800", "500101801" }, disciplineSlot.Tiers.Select(t => t.Id));

        // 特殊随机词缀按各自 id 独立成组，保留括号名 Name，并保留各自英雄限定
        MemoryRevivalAffixGroup arsenal = Assert.Single(Revival.Groups, g => g.Tiers.Any(t => t.Id == "500202800"));
        Assert.Equal("皇家军火库", arsenal.Name);
        Assert.True(arsenal.IsHeroSpecific);
        Assert.Equal("圣枪·卡里诺|荣光游侠", arsenal.HeroLimitation);

        MemoryRevivalAffixGroup moon = Assert.Single(Revival.Groups, g => g.Tiers.Any(t => t.Id == "500201200"));
        Assert.Equal("人造月亮：本源", moon.Name);
        Assert.False(moon.IsHeroSpecific);
    }

    [Fact]
    public void GroupsForHero_FiltersHeroLimitedGroupsWithNormalizedHeroName()
    {
        Assert.Equal(60, Revival.GroupsForHero(null, null).Count);
        Assert.Equal(60, Revival.GroupsForHero(string.Empty, string.Empty).Count);

        int unrestrictedGroupCount = Revival.Groups.Count(g => !g.IsHeroSpecific);
        IReadOnlyList<MemoryRevivalAffixGroup> forAnger = Revival.GroupsForHero("狂人 雷恩", "怒火");
        Assert.All(forAnger, g => Assert.True(!g.IsHeroSpecific || MemoryRevivalRules.IsUsableBy(g.BestTier, "狂人 雷恩", "怒火")));

        IReadOnlyList<MemoryRevivalAffixGroup> forSage = Revival.GroupsForHero("药香师·赛琪", "甘草前调");
        Assert.Contains(forSage, g => g.Tiers.Any(t => t.Name == "基础药理学抄本"));
        Assert.Contains(forSage, g => g.Tiers.Any(t => t.Name == "万灵药的副作用"));
        Assert.DoesNotContain(forSage, g => g.IsHeroSpecific && !g.HeroLimitation.StartsWith("药香师·赛琪", StringComparison.Ordinal));
        Assert.DoesNotContain(forAnger, g => g.Tiers.Any(t => t.Name == "万灵药的副作用"));
        Assert.Equal(unrestrictedGroupCount, forSage.Count(g => !g.IsHeroSpecific));

        // 每个英雄可选的组内所有档位都对该英雄可用
        foreach (MemoryRevivalAffixGroup group in forSage)
        {
            Assert.All(group.Tiers, t => Assert.True(MemoryRevivalRules.IsUsableBy(t, "药香师·赛琪", "甘草前调")));
        }
        Assert.True(forSage.Count >= unrestrictedGroupCount);
        Assert.True(forAnger.Count >= unrestrictedGroupCount);
    }

    [Fact]
    public void Ranges_ParseEnDashAndNegativeIntervals_AndRenderRolledText()
    {
        // +(98–100)：1 个区间（-20% 行不在括号内，不计入 roll 区间）
        MemoryRevivalAffixDefinition t1 = Revival.Find("500100400")!;
        Assert.Single(t1.Ranges);
        EquipmentAffixRange range = t1.Ranges[0];
        Assert.Equal(98, range.Min);
        Assert.Equal(100, range.Max);
        Assert.False(range.Percent);
        Assert.Equal(new double[] { 100 }, t1.DefaultRollValues());
        Assert.Equal("-20% 全属性\n+99 全属性", t1.EffectTextForRolls(new double[] { 99 }));
        Assert.Equal("-20% 全属性\n+100 全属性", t1.EffectTextForRolls(null));

        // 百分比区间 +(24–25)%：百分号在括号外，替换后保留 %
        MemoryRevivalAffixDefinition summon = Revival.Find("500100600")!;
        Assert.True(summon.Ranges[0].Percent);
        Assert.Equal(
            "每秒失去 50 点生命和 80 点护盾\n生命或护盾大于等于 50% 时，额外 +24% 召唤物伤害",
            summon.EffectTextForRolls(new double[] { 24 }));

        // 负数区间 (-60–-55)%
        MemoryRevivalAffixDefinition slot = Revival.Find("500101600")!;
        Assert.Single(slot.Ranges);
        Assert.Equal(-60, slot.Ranges[0].Min);
        Assert.Equal(-55, slot.Ranges[0].Max);
        Assert.True(slot.Ranges[0].Percent);
        Assert.EndsWith("其基础属性和随机词缀数值-58%", slot.EffectTextForRolls(new double[] { -58 }));
        Assert.EndsWith("其基础属性和随机词缀数值-55%", slot.EffectTextForRolls(new double[] { -20 })); // 超上限钳到 -55
        Assert.EndsWith("其基础属性和随机词缀数值-60%", slot.EffectTextForRolls(new double[] { -99 })); // 低下限钳到 -60

        // 特殊随机词缀无数值区间：roll 渲染原样返回效果文本
        MemoryRevivalAffixDefinition special = Revival.Find("500202800")!;
        Assert.Empty(special.Ranges);
        Assert.Equal(special.EffectText, special.EffectTextForRolls(new double[] { 123 }));
    }

    [Fact]
    public void MultiRangeText_RendersEachRangeIndependently()
    {
        var multi = new MemoryRevivalAffixDefinition("test.multi", 1, "复苏词缀", "测试", new[]
        {
            "+(2–4)% 暴击值",
            "+(10–20) 力量",
        });
        Assert.Equal("+3% 暴击值\n+20 力量", multi.EffectTextForRolls(new double[] { 3 }));
        Assert.Equal("+4% 暴击值\n+12 力量", multi.EffectTextForRolls(new double[] { 99, 12 }));
        Assert.Equal("+2% 暴击值\n+15 力量", multi.EffectTextForRolls(new double[] { 0, 15, 999 }));
    }

    [Fact]
    public void MemoryState_StoresRollsAdjustsRollAndClearsWithRevival()
    {
        var loadout = new MemoryLoadout();
        MemoryRevivalAffixDefinition t1 = Revival.Find("500100400")!;
        MemoryRevivalAffixDefinition t2 = Revival.Find("500100401")!;

        // 默认满值
        loadout.SetRevivalAffix(MemoryKind.Origin, t1);
        MemoryState origin = loadout.Origin;
        Assert.Equal(new double[] { 100 }, origin.RevivalAffixRollValues);
        Assert.Equal("-20% 全属性\n+100 全属性", origin.RevivalAffixEffectText);
        Assert.Contains("(98–100)", origin.RevivalAffix!.EffectText); // 规范定义仍保留区间原文

        // 指定 roll 值 + 单区间调整 + 越界忽略
        loadout.SetRevivalAffix(MemoryKind.Origin, t1, new double[] { 98 });
        Assert.Equal("-20% 全属性\n+98 全属性", origin.RevivalAffixEffectText);
        origin.SetRevivalAffixRoll(0, 99);
        Assert.Equal(new double[] { 99 }, origin.RevivalAffixRollValues);
        origin.SetRevivalAffixRoll(5, 100); // 越界忽略
        Assert.Equal(new double[] { 99 }, origin.RevivalAffixRollValues);

        // 切到另一档（同族 T2）：设置新定义并按新档区间规范化 roll（旧 99 超出 T2 区间 72~75 → 钳到 75）
        loadout.SetRevivalAffix(MemoryKind.Origin, t2, origin.RevivalAffixRollValues);
        Assert.Equal("500100401", origin.RevivalAffix!.Id);
        Assert.Equal("T2", origin.RevivalAffix.TierLabel);
        Assert.Equal("-15% 全属性\n+75 全属性", origin.RevivalAffixEffectText);

        // 自定义多区间只改其中一项
        var multi = new MemoryRevivalAffixDefinition("test.multi2", 1, "复苏词缀", "测试", new[] { "+(2–4)% 暴击值", "+(10–20) 力量" });
        origin.SetRevivalAffix(multi, new double[] { 2, 10 });
        origin.SetRevivalAffixRoll(1, 14);
        Assert.Equal("+2% 暴击值\n+14 力量", origin.RevivalAffixEffectText);

        // 清空时同时清空 roll 值，且不影响原本 5 个词条位
        Assert.False(origin.HasAnyAffix);
        origin.SetRevivalAffix(null);
        Assert.Null(origin.RevivalAffix);
        Assert.Empty(origin.RevivalAffixRollValues);
        Assert.Equal(string.Empty, origin.RevivalAffixEffectText);
    }

    [Fact]
    public void SelectedTierId_AndBaseSlotMarker_StillDriveExistingMechanics()
    {
        var state = new BuildState { SelectedHeroId = "Anger", Level = 90 };
        Hero anger = HeroDatabase.Default.Find("Anger")!;
        var selection = new HeroTraitSelection(anger, state.Level, state.IsMemoryCarried);
        selection.SelectDefaults();
        state.HeroTraits = selection;

        // 选 T2（500100401）时 SelectedRevivalAffixId 为该档 id
        state.Memories.SetRevivalAffix(MemoryKind.Origin, Revival.Find("500100401")!, new double[] { 73 });
        Assert.Equal("500100401", HeroTraitSnapshot.Capture(state)!.SelectedRevivalAffixId);

        // 基础特性槽解锁词缀在任意 roll 下仍保留标记文本并解锁 0 号槽
        MemoryRevivalAffixDefinition slot = Revival.Find("500101600")!;
        state.Memories.SetRevivalAffix(MemoryKind.Discipline, slot, new double[] { -58 });
        Assert.True(state.Memories.HasBaseTraitSlotRevivalAffix);
        state.Memories.SyncBaseTraitMemory(true);
        Assert.True(state.Memories.HasBaseTraitMemory);
    }

    [Fact]
    public void ImportExport_PreservesChosenTierAndRollValues_AndDefaultsMissingToMax()
    {
        var source = new BuildState { SelectedHeroId = "Anger", Level = 90 };
        Hero anger = HeroDatabase.Default.Find("Anger")!;
        var selection = new HeroTraitSelection(anger, source.Level, source.IsMemoryCarried);
        selection.SelectDefaults();
        source.HeroTraits = selection;
        source.Memories.SetRevivalAffix(MemoryKind.Origin, Revival.Find("500101200")!, new double[] { 147 });

        string json = BuildDataTransfer.Serialize(source);
        Assert.Contains("\"revivalRollValues\"", json);

        var target = new BuildState();
        BuildImportSummary summary = BuildDataTransfer.ImportJson(target, json);
        Assert.DoesNotContain(summary.Warnings, w => w.Contains("复苏词缀", StringComparison.Ordinal));
        Assert.Equal("500101200", target.Memories.Origin.RevivalAffix?.Id);
        Assert.Equal(new double[] { 147 }, target.Memories.Origin.RevivalAffixRollValues);
        Assert.Equal("对冰结的敌人，+147 暴击值", target.Memories.Origin.RevivalAffixEffectText);

        // 缺少 RevivalRollValues 的旧版配置默认按上限满值恢复
        string legacyJson = System.Text.RegularExpressions.Regex.Replace(
            json, "\"revivalRollValues\"\\s*:\\s*\\[[^\\]]*\\]", "\"revivalRollValues\": null");
        Assert.NotEqual(json, legacyJson);
        var legacyTarget = new BuildState();
        BuildDataTransfer.ImportJson(legacyTarget, legacyJson);
        Assert.Equal(new double[] { 150 }, legacyTarget.Memories.Origin.RevivalAffixRollValues);
        Assert.Equal("对冰结的敌人，+150 暴击值", legacyTarget.Memories.Origin.RevivalAffixEffectText);
    }
}
