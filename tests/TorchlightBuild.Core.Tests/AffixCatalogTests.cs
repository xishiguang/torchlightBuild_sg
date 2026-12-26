using TorchlightBuild.Core.Affix;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Memories;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>校验「词缀库」页的词缀总览：两个词缀库全部登记、字段映射与关键词搜索。</summary>
public class AffixCatalogTests
{
    private static readonly MemoryDatabase Db = MemoryDatabase.Default;
    private static readonly AffixLibrary General = AffixLibrary.CreateWithSeedData();
    private static readonly IReadOnlyList<AffixCatalogEntry> All = AffixCatalogBuilder.Build();

    private static AffixCatalogEntry ById(string id) => All.Single(e => e.Id == id);

    [Fact]
    public void Build_ListsEveryAffixFromBothLibraries()
    {
        // 追忆词缀库 234 条 + 通用词条库 13 条
        Assert.Equal(Db.Affixes.Count + General.Count, All.Count);
        Assert.Equal(247, All.Count);

        Assert.Equal(Db.Affixes.Count, All.Count(e => e.Library == AffixCatalogBuilder.MemoryLibraryLabel));
        Assert.Equal(General.Count, All.Count(e => e.Library == AffixCatalogBuilder.GeneralLibraryLabel));

        // 全部条目 id 唯一、展示字段不为空
        Assert.Equal(All.Count, All.Select(e => e.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.All(All, entry =>
        {
            Assert.False(string.IsNullOrWhiteSpace(entry.Name));
            Assert.False(string.IsNullOrWhiteSpace(entry.Category));
            Assert.False(string.IsNullOrWhiteSpace(entry.EffectText));
            Assert.False(string.IsNullOrWhiteSpace(entry.TierText));
            Assert.NotEmpty(entry.Tags);
        });
    }

    [Fact]
    public void Build_OrdersMemoryAffixesByMemoryThenSlot()
    {
        // 前 78 条为本源的追忆（基础 5 → 固有 37 → 随机 36），随后守己、奋进
        Assert.All(All.Take(78), e => Assert.StartsWith("本源的追忆 · ", e.Category));
        Assert.All(All.Skip(78).Take(78), e => Assert.StartsWith("守己的追忆 · ", e.Category));
        Assert.All(All.Skip(156).Take(78), e => Assert.StartsWith("奋进的追忆 · ", e.Category));
    }

    [Fact]
    public void Build_MapsMemoryAffixFields()
    {
        // 基础词缀：3 档（至臻 / 卓越 / 稀有），至臻最好，效果取最好档文本
        MemoryAffixDefinition strength = Db[MemoryKind.Origin].PoolOf(MemoryAffixSlot.Base).First(a => a.Name == "力量");
        AffixCatalogEntry baseEntry = ById("memory.origin.base.strength");
        Assert.Equal("力量", baseEntry.Name);
        Assert.Equal(AffixCatalogBuilder.MemoryLibraryLabel, baseEntry.Library);
        Assert.Equal("本源的追忆 · 基础词条", baseEntry.Category);
        Assert.False(baseEntry.IsExtra);
        Assert.Equal(strength.TextAt(0), baseEntry.EffectText);
        Assert.Equal("3 档（至臻 最好）", baseEntry.TierText);
        Assert.Equal(new[] { "追忆", "本源的追忆", "基础词条" }, baseEntry.Tags);

        // 固有词缀：3 档（T1~T3）；随机词缀：4 档（T0~T3）
        MemoryAffixDefinition inherent = Db[MemoryKind.Origin].PoolOf(MemoryAffixSlot.Inherent).First(a => a.Name == "暴击伤害");
        AffixCatalogEntry inherentEntry = ById(inherent.Id);
        Assert.Equal("本源的追忆 · 固有词条", inherentEntry.Category);
        Assert.Equal(inherent.TextAt(0), inherentEntry.EffectText);
        Assert.Equal($"{inherent.TierCount} 档（1 最好）", inherentEntry.TierText);
        Assert.Equal(3, inherent.TierCount);

        MemoryAffixDefinition random = Db[MemoryKind.Progress].PoolOf(MemoryAffixSlot.Random).First(a => a.Name == "攻击与施法速度");
        AffixCatalogEntry randomEntry = ById(random.Id);
        Assert.Equal("奋进的追忆 · 随机词条", randomEntry.Category);
        Assert.Equal(random.TextAt(0), randomEntry.EffectText);
        Assert.Equal("4 档（0 最好）", randomEntry.TierText);
        Assert.All(Db.Affixes.All.Where(a => a.Slot == MemoryAffixSlot.Random), a => Assert.Equal(4, a.TierCount));
    }

    [Fact]
    public void Build_MapsGeneralAffixFields()
    {
        // 固定值：t0+ 区间 30-34 力量
        AffixCatalogEntry strength = ById("equip.strength");
        Assert.Equal("力量", strength.Name);
        Assert.Equal(AffixCatalogBuilder.GeneralLibraryLabel, strength.Library);
        Assert.Equal("装备", strength.Category);
        Assert.False(strength.IsExtra);
        Assert.Equal("+30-34 力量", strength.EffectText);
        Assert.Equal("5 阶（t0+ 最好）", strength.TierText);

        // 百分比 + 装备位置标签
        AffixCatalogEntry staff = ById("equip.staff.spell-damage.percent");
        Assert.Equal("装备 · 法杖", staff.Category);
        Assert.Equal("+26-30% 法术伤害", staff.EffectText);

        // 额外词条带「额外」前缀并标记 IsExtra
        AffixCatalogEntry extra = ById("reminiscence.extra-damage.percent");
        Assert.True(extra.IsExtra);
        Assert.Equal("额外", extra.KindLabel);
        Assert.Equal("追忆", extra.Category);
        Assert.Equal("额外 +12-14% 伤害", extra.EffectText);
        Assert.Equal("普通", strength.KindLabel);
    }

    [Fact]
    public void Filter_EmptyQuery_ReturnsAllEntries()
    {
        Assert.Equal(All.Count, AffixCatalogBuilder.Filter(All, null).Count);
        Assert.Equal(All.Count, AffixCatalogBuilder.Filter(All, string.Empty).Count);
        Assert.Equal(All.Count, AffixCatalogBuilder.Filter(All, "   ").Count);
    }

    [Fact]
    public void Filter_ByKeyword_MatchesNameEffectCategoryIdAndTags()
    {
        // 名称 + 效果文本命中
        IReadOnlyList<AffixCatalogEntry> critDamage = AffixCatalogBuilder.Filter(All, "暴击伤害");
        Assert.Contains(critDamage, e => e.Id == "memory.origin.inherent.crit-damage");
        Assert.Contains(critDamage, e => e.Name == "冰冷技能暴击伤害");
        Assert.All(critDamage, e => Assert.Contains("暴击伤害", e.SearchText));
        Assert.DoesNotContain(critDamage, e => e.Id == "memory.origin.base.strength");

        // 来源（标签）命中：本源的追忆 5 + 37 + 36 = 78 条
        IReadOnlyList<AffixCatalogEntry> origin = AffixCatalogBuilder.Filter(All, "本源的追忆");
        Assert.Equal(78, origin.Count);
        Assert.All(origin, e => Assert.StartsWith("本源的追忆 · ", e.Category));

        // 档位文本命中：t0+ 仅通用词条库
        IReadOnlyList<AffixCatalogEntry> t0Plus = AffixCatalogBuilder.Filter(All, "t0+");
        Assert.Equal(General.Count, t0Plus.Count);
        Assert.All(t0Plus, e => Assert.Equal(AffixCatalogBuilder.GeneralLibraryLabel, e.Library));

        // 词缀库名命中：通用词条 13 条
        Assert.Equal(General.Count, AffixCatalogBuilder.Filter(All, "通用词条").Count);
    }

    [Fact]
    public void Filter_MultipleTokens_RequiresAllTokens()
    {
        IReadOnlyList<AffixCatalogEntry> result = AffixCatalogBuilder.Filter(All, "本源 暴击");
        Assert.NotEmpty(result);
        Assert.All(result, e =>
        {
            Assert.StartsWith("本源的追忆 · ", e.Category);
            Assert.Contains("暴击", e.SearchText);
        });
        Assert.True(result.Count < All.Count(e => e.Category.StartsWith("本源的追忆 · ", StringComparison.Ordinal)));

        // 去掉多余空格 / 换行符等价
        Assert.Equal(result.Count, AffixCatalogBuilder.Filter(All, "  本源    暴击  ").Count);
    }

    [Fact]
    public void Filter_IsCaseInsensitive_AndReturnsEmptyWhenNothingMatches()
    {
        // id 为小写，查询用大写仍能命中 本源的追忆 基础词条 5 条
        IReadOnlyList<AffixCatalogEntry> ids = AffixCatalogBuilder.Filter(All, "MEMORY.ORIGIN.BASE");
        Assert.Equal(5, ids.Count);
        Assert.All(ids, e => Assert.StartsWith("memory.origin.base.", e.Id));

        Assert.Empty(AffixCatalogBuilder.Filter(All, "不存在的词缀xyz"));
    }

    [Fact]
    public void Build_IncludesEveryTierForEachAffix()
    {
        // 追忆：基础 3 档（至臻 / 卓越 / 稀有）、固有 3 档（T1~T3，单档为 T1）、随机 4 档（T0~T3）；通用：5 阶（t0+ ~ t3）
        Assert.All(All, entry =>
        {
            Assert.NotEmpty(entry.Tiers);
            Assert.All(entry.Tiers, tier =>
            {
                Assert.False(string.IsNullOrWhiteSpace(tier.Label));
                Assert.False(string.IsNullOrWhiteSpace(tier.Text));
            });
        });

        AffixCatalogEntry strength = ById("memory.origin.base.strength");
        Assert.Equal(3, strength.Tiers.Count);
        Assert.Equal(new[] { "至臻", "卓越", "稀有" }, strength.Tiers.Select(t => t.Label));
        Assert.Equal(new[] { "+110 力量", "+90 力量", "+70 力量" }, strength.Tiers.Select(t => t.Text));

        MemoryAffixDefinition multiInherent = Db.Affixes.All.First(a => a.Slot == MemoryAffixSlot.Inherent && a.TierCount == 3);
        AffixCatalogEntry inherent = ById(multiInherent.Id);
        Assert.Equal(3, inherent.Tiers.Count);
        Assert.Equal(new[] { "T1", "T2", "T3" }, inherent.Tiers.Select(t => t.Label));
        Assert.Equal(multiInherent.Tiers.Select(t => t.Text), inherent.Tiers.Select(t => t.Text));

        MemoryAffixDefinition singleInherent = Db.Affixes.All.First(a => a.Slot == MemoryAffixSlot.Inherent && a.TierCount == 1);
        Assert.Equal("T1", ById(singleInherent.Id).Tiers.Single().Label);

        AffixCatalogEntry random = ById("memory.origin.random.skill-area");
        Assert.Equal(4, random.Tiers.Count);
        Assert.Equal(new[] { "T0", "T1", "T2", "T3" }, random.Tiers.Select(t => t.Label));
        Assert.Equal("+(39-45)% 技能范围", random.Tiers[0].Text);
    }

    [Fact]
    public void Build_GeneralAffixTiersUseEachTierRange()
    {
        AffixDefinition definition = General.All.Single(a => a.Id == "equip.strength");
        AffixCatalogEntry entry = ById("equip.strength");

        Assert.Equal(5, entry.Tiers.Count);
        Assert.Equal(new[] { "t0+", "t0", "t1", "t2", "t3" }, entry.Tiers.Select(t => t.Label));
        Assert.Equal(entry.EffectText, entry.Tiers[0].Text);
        Assert.Equal("+30-34 力量", entry.Tiers[0].Text);

        for (int i = 0; i < AffixTiers.All.Count; i++)
        {
            AffixRange range = definition.RangeOf(AffixTiers.All[i]);
            Assert.Equal($"+{range.Min}-{range.Max} 力量", entry.Tiers[i].Text);
        }

        // 额外词条每档都带「额外」前缀与百分比单位
        AffixCatalogEntry extra = ById("reminiscence.extra-damage.percent");
        AffixRange extraRange = General.All.Single(a => a.Id == "reminiscence.extra-damage.percent").RangeOf(AffixTier.T3);
        Assert.Equal($"额外 +{extraRange.Min}-{extraRange.Max}% 伤害", extra.Tiers[^1].Text);
    }

    [Fact]
    public void Filter_DoesNotModifySourceList()
    {
        var entries = All.ToList();
        IReadOnlyList<AffixCatalogEntry> filtered = AffixCatalogBuilder.Filter(entries, "装备");
        Assert.NotEmpty(filtered);
        Assert.True(filtered.Count < entries.Count);
        Assert.Equal(All.Count, entries.Count);
    }
}
