using TorchlightBuild.Core.Affix;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Memories;
using TorchlightBuild.Core.Talents;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>校验「词缀库」页的词缀总览：三个词缀库（追忆 / 通用 / 天赋）全部登记、字段映射与关键词搜索。</summary>
public class AffixCatalogTests
{
    private static readonly MemoryDatabase Db = MemoryDatabase.Default;
    private static readonly AffixLibrary General = AffixLibrary.CreateWithSeedData();
    private static readonly TalentAffixLibrary Talent = TalentAffixLibrary.Default;
    private static readonly IReadOnlyList<AffixCatalogEntry> All = AffixCatalogBuilder.Build();

    private static AffixCatalogEntry ById(string id) => All.Single(e => e.Id == id);

    [Fact]
    public void Build_ListsEveryAffixFromAllLibraries()
    {
        // 追忆词缀库 234 条 + 通用词条库 13 条 + 天赋词缀库 1014 条
        Assert.Equal(Db.Affixes.Count + General.Count + Talent.Count, All.Count);
        Assert.Equal(247 + 1014, All.Count);
        Assert.Equal(1261, All.Count);

        Assert.Equal(Db.Affixes.Count, All.Count(e => e.Library == AffixCatalogBuilder.MemoryLibraryLabel));
        Assert.Equal(General.Count, All.Count(e => e.Library == AffixCatalogBuilder.GeneralLibraryLabel));
        Assert.Equal(Talent.Count, All.Count(e => e.Library == AffixCatalogBuilder.TalentLibraryLabel));
        Assert.Equal(234, All.Count(e => e.Library == AffixCatalogBuilder.MemoryLibraryLabel));
        Assert.Equal(13, All.Count(e => e.Library == AffixCatalogBuilder.GeneralLibraryLabel));
        Assert.Equal(1014, All.Count(e => e.Library == AffixCatalogBuilder.TalentLibraryLabel));

        // 全部条目 id 唯一、展示字段不为空
        Assert.Equal(All.Count, All.Select(e => e.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.All(All, entry =>
        {
            Assert.False(string.IsNullOrWhiteSpace(entry.Name));
            Assert.False(string.IsNullOrWhiteSpace(entry.Category));
            Assert.False(string.IsNullOrWhiteSpace(entry.EffectText));
            Assert.False(string.IsNullOrWhiteSpace(entry.TierText));
            Assert.NotEmpty(entry.Tags);
            Assert.False(string.IsNullOrWhiteSpace(entry.TierPanelTitle));
        });
    }

    [Fact]
    public void Build_AppendsTalentAffixesAfterMemoryAndGeneral()
    {
        // 前 247 条 = 追忆 234 + 通用 13；之后 1014 条为天赋词缀（与天赋词缀库同顺序）
        Assert.Equal(
            Talent.All.Select(a => a.Id),
            All.Skip(247).Select(e => e.Id));
        Assert.All(All.Skip(247), e => Assert.Equal(AffixCatalogBuilder.TalentLibraryLabel, e.Library));
    }

    [Fact]
    public void Build_MapsTalentAffixFields()
    {
        // 天赋树节点（多行效果）：巨力之神 n-2-0
        AffixCatalogEntry node = ById("talent.God_of_Might.n-2-0");
        Assert.Equal("小型天赋", node.Name);
        Assert.Equal(AffixCatalogBuilder.TalentLibraryLabel, node.Library);
        Assert.Equal("巨力之神 · 小型天赋", node.Category);
        Assert.False(node.IsExtra);
        Assert.Equal("+10% 攻击暴击值\n+3% 暴击伤害", node.EffectText);
        Assert.Equal("上限 3 点", node.TierText);
        Assert.Equal(new[] { "天赋", "巨力之神", "小型天赋" }, node.Tags);
        Assert.Equal(new[] { "词条 1", "词条 2" }, node.Tiers.Select(t => t.Label));
        Assert.Equal(new[] { "+10% 攻击暴击值", "+3% 暴击伤害" }, node.Tiers.Select(t => t.Text));
        Assert.Equal(AffixCatalogBuilder.TalentTierPanelTitle, node.TierPanelTitle);
        Assert.Equal("效果词条", node.TierPanelTitle);
        Assert.NotEqual(AffixCatalogBuilder.DefaultTierPanelTitle, node.TierPanelTitle);

        // 单行效果：巨力之神 n-0-2 → 单条效果标「效果」
        AffixCatalogEntry single = ById("talent.God_of_Might.n-0-2");
        Assert.Equal("+9% 伤害", single.EffectText);
        Assert.Equal("上限 3 点", single.TierText);
        AffixCatalogTier only = Assert.Single(single.Tiers);
        Assert.Equal("效果", only.Label);
        Assert.Equal("+9% 伤害", only.Text);

        // 传奇中型天赋：上限 1 点；备注行不进入展开的效果词条
        AffixCatalogEntry legendary = ById("talent.God_of_Might.n-5-2");
        Assert.Equal("传奇中型天赋", legendary.Name);
        Assert.Equal("巨力之神 · 传奇中型天赋", legendary.Category);
        Assert.Equal("上限 1 点", legendary.TierText);
        Assert.Equal("+1 坚韧祝福层数上限\n（神格生效上限：1）", legendary.EffectText);
        AffixCatalogTier legendaryTier = Assert.Single(legendary.Tiers);
        Assert.Equal("效果", legendaryTier.Label);
        Assert.Equal("+1 坚韧祝福层数上限", legendaryTier.Text);

        // 核心天赋：名称 = 核心专名，档位 = N 点核心
        AffixCatalogEntry core = ById("talent.God_of_Might.c-12-0");
        Assert.Equal("淘汰", core.Name);
        Assert.Equal("巨力之神 · 核心天赋", core.Category);
        Assert.Equal("12 点核心", core.TierText);
        Assert.False(core.IsExtra);
        Assert.Equal("攻击击中时，淘汰生命值低于 18% 的敌人\n（神格生效上限：1）", core.EffectText);
        AffixCatalogTier coreTier = Assert.Single(core.Tiers);
        Assert.Equal("效果", coreTier.Label);
        Assert.Equal("攻击击中时，淘汰生命值低于 18% 的敌人", coreTier.Text);

        // 核心天赋（多行 + 额外词条）：势大力沉
        AffixCatalogEntry heavy = ById("talent.God_of_Might.c-24-0");
        Assert.Equal("势大力沉", heavy.Name);
        Assert.Equal("24 点核心", heavy.TierText);
        Assert.True(heavy.IsExtra);
        Assert.Equal("额外", heavy.KindLabel);
        Assert.Equal(new[] { "词条 1", "词条 2", "词条 3" }, heavy.Tiers.Select(t => t.Label));
        Assert.Equal(new[] { "-10% 攻击速度", "额外 +30% 攻击伤害", "额外 +30% 攻击造成的异常伤害" }, heavy.Tiers.Select(t => t.Text));

        // 追忆 / 通用词条的展开面板标题保持「档位数值（由好到差）」
        Assert.Equal(AffixCatalogBuilder.DefaultTierPanelTitle, ById("memory.origin.base.strength").TierPanelTitle);
        Assert.Equal(AffixCatalogBuilder.DefaultTierPanelTitle, ById("equip.strength").TierPanelTitle);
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
    public void Filter_ByTalentKeywords_MatchesLibraryBoardKindAndCoreName()
    {
        // 词缀库名「天赋词缀」：全部 1014 条天赋词缀
        IReadOnlyList<AffixCatalogEntry> talent = AffixCatalogBuilder.Filter(All, "天赋词缀");
        Assert.Equal(Talent.Count, talent.Count);
        Assert.All(talent, e => Assert.Equal(AffixCatalogBuilder.TalentLibraryLabel, e.Library));

        // 「天赋」命中全部 1014 条天赋词缀 + 通用词条库中标签为「天赋」的 2 条占位示例词条
        IReadOnlyList<AffixCatalogEntry> talentKeyword = AffixCatalogBuilder.Filter(All, "天赋");
        Assert.Equal(Talent.Count + 2, talentKeyword.Count);
        Assert.Equal(Talent.Count, talentKeyword.Count(e => e.Library == AffixCatalogBuilder.TalentLibraryLabel));
        Assert.Equal(2, talentKeyword.Count(e => e.Library == AffixCatalogBuilder.GeneralLibraryLabel));

        // 天赋板名：巨力之神 26 节点 + 6 核心 = 32 条
        IReadOnlyList<AffixCatalogEntry> might = AffixCatalogBuilder.Filter(All, "巨力之神");
        Assert.Equal(32, might.Count);
        Assert.All(might, e => Assert.StartsWith("巨力之神 · ", e.Category));

        // 节点类型：核心天赋 132 条；小型天赋 395 条（「中型天赋」还会命中「传奇中型天赋」，共 487 条）
        Assert.Equal(132, AffixCatalogBuilder.Filter(All, "核心天赋").Count);
        Assert.Equal(395, AffixCatalogBuilder.Filter(All, "小型天赋").Count);
        Assert.Equal(285 + 202, AffixCatalogBuilder.Filter(All, "中型天赋").Count);

        // 核心天赋名：淘汰（巨力之神 c-12-0 与游侠 n-3-3 两条）
        IReadOnlyList<AffixCatalogEntry> eliminate = AffixCatalogBuilder.Filter(All, "淘汰");
        Assert.Equal(2, eliminate.Count);
        Assert.Contains(eliminate, e => e.Id == "talent.God_of_Might.c-12-0" && e.Name == "淘汰");
        Assert.All(eliminate, e => Assert.Equal(AffixCatalogBuilder.TalentLibraryLabel, e.Library));

        // 多关键词组合：天赋板 + 效果词
        IReadOnlyList<AffixCatalogEntry> mightCrit = AffixCatalogBuilder.Filter(All, "巨力之神 暴击");
        Assert.NotEmpty(mightCrit);
        Assert.True(mightCrit.Count < might.Count);
        Assert.All(mightCrit, e =>
        {
            Assert.Equal(AffixCatalogBuilder.TalentLibraryLabel, e.Library);
            Assert.Contains("巨力之神", e.Category);
            Assert.Contains("暴击", e.SearchText);
        });

        // 搜索不受其它词缀库干扰：「本源」只命中追忆词缀，不命中天赋词缀
        Assert.DoesNotContain(AffixCatalogBuilder.Filter(All, "本源"), e => e.Library == AffixCatalogBuilder.TalentLibraryLabel);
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
