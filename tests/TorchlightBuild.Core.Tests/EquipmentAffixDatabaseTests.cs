using TorchlightBuild.Core.Equipment;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 装备词缀库：38 种装备类型「打造」页签的全部词缀（前缀 / 后缀全 T 阶 + 基础词缀 + 侵蚀基底）。
/// 校验数据完整性、词缀库 / T 阶分组、文本与数值解析、查询接口、与装备物品库基础词条的一致性及 JSON 校验。
/// </summary>
public class EquipmentAffixDatabaseTests
{
    private static readonly EquipmentAffixDatabase Db = EquipmentAffixDatabase.Default;
    private static readonly EquipmentDatabase EquipmentDb = EquipmentDatabase.Default;

    private static EquipmentAffixSet Set(string equipmentId) => Db.Find(equipmentId)!;

    // ---------- 数据完整性 ----------

    [Fact]
    public void Database_LoadsAllEquipmentAffixPools()
    {
        Assert.Equal(38, Db.Count);
        Assert.Equal(2534, Db.AffixCount);
        Assert.Equal(10868, Db.TierCount);
        Assert.Equal(2534, Db.AllAffixes.Count);
        Assert.Equal(2534, Db.AllAffixes.Select(a => a.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(10868, Db.AllAffixes.SelectMany(a => a.Tiers).Select(t => t.ModifierId).Distinct(StringComparer.Ordinal).Count());

        // 四类词缀：前缀 713 / 后缀 684 / 基础词缀 785 / 侵蚀基底 352
        Assert.Equal(713, Db.ByCategory(EquipmentAffixCategory.Prefix).Count);
        Assert.Equal(684, Db.ByCategory(EquipmentAffixCategory.Suffix).Count);
        Assert.Equal(785, Db.ByCategory(EquipmentAffixCategory.Base).Count);
        Assert.Equal(352, Db.ByCategory(EquipmentAffixCategory.CorrosionBase).Count);
        Assert.Equal(713, Db.AllAffixes.Count(a => a.Category == EquipmentAffixCategory.Prefix));
        Assert.Equal(5049, Db.AllAffixes.Where(a => a.Category == EquipmentAffixCategory.Prefix).Sum(a => a.TierCount));
        Assert.Equal(4682, Db.AllAffixes.Where(a => a.Category == EquipmentAffixCategory.Suffix).Sum(a => a.TierCount));
        Assert.Equal(785, Db.AllAffixes.Where(a => a.Category == EquipmentAffixCategory.Base).Sum(a => a.TierCount));
        Assert.Equal(352, Db.AllAffixes.Where(a => a.Category == EquipmentAffixCategory.CorrosionBase).Sum(a => a.TierCount));

        Assert.StartsWith("https://tlidb.com/cn/", Db.Source);
        Assert.NotEmpty(Db.FetchedAt);
        Assert.NotEmpty(Db.Note);
    }

    [Fact]
    public void Equipments_MatchEquipmentDatabaseOrderAndMeta()
    {
        Assert.Equal(EquipmentDb.Count, Db.Count);
        Assert.Equal(EquipmentDb.Equipments.Select(e => e.Id), Db.Equipments.Select(e => e.Id));
        Assert.Equal(EquipmentDb.Equipments.Select(e => e.Name), Db.Equipments.Select(e => e.Name));
        Assert.Equal(EquipmentDb.Equipments.Select(e => e.Category), Db.Equipments.Select(e => e.Category));

        Assert.All(Db.Equipments, set =>
        {
            Assert.False(string.IsNullOrWhiteSpace(set.Slug));
            Assert.Equal("https://tlidb.com/cn/" + set.Slug, set.SourceUrl);
            Assert.Equal(set.Slug.Replace('_', ' '), EquipmentDb.Find(set.Id)!.EnglishName);
            Assert.NotEmpty(set.Prefixes);
            Assert.NotEmpty(set.Suffixes);
            Assert.NotEmpty(set.BaseAffixes);
            Assert.NotEmpty(set.CorrosionBaseAffixes);
            Assert.Equal(set.Prefixes.Count + set.Suffixes.Count + set.BaseAffixes.Count + set.CorrosionBaseAffixes.Count, set.AffixCount);
            Assert.Equal(set.AllAffixes.Sum(a => a.TierCount), set.TierCount);
            Assert.Equal(set.Category.DisplayName(), set.CategoryName);
        });
    }

    [Fact]
    public void PerEquipmentAffixCounts_MatchTlidbCraftingPages()
    {
        // (装备 id, 前缀族数, 后缀族数, 基础词缀数, 侵蚀基底数) —— 基础词缀 / 侵蚀基底与 equipments.json 的 785 条一致
        var expected = new (string Id, int Prefixes, int Suffixes, int Base, int Corrosion)[]
        {
            ("claw", 18, 17, 20, 9), ("dagger", 18, 17, 20, 8), ("one-handed-sword", 18, 19, 20, 9),
            ("one-handed-hammer", 14, 17, 20, 9), ("one-handed-axe", 17, 18, 20, 9),
            ("wand", 21, 23, 19, 9), ("rod", 16, 14, 18, 9), ("scepter", 18, 20, 18, 9), ("cane", 14, 13, 19, 9), ("pistol", 19, 16, 19, 9),
            ("two-handed-sword", 19, 19, 23, 9), ("two-handed-hammer", 15, 18, 24, 9), ("two-handed-axe", 18, 18, 23, 9),
            ("tin-staff", 19, 22, 21, 9), ("cudgel", 15, 18, 23, 9), ("bow", 16, 16, 23, 9), ("crossbow", 19, 15, 22, 9),
            ("musket", 19, 15, 22, 9), ("fire-cannon", 19, 15, 23, 9),
            ("str-helmet", 20, 19, 22, 9), ("dex-helmet", 20, 19, 24, 9), ("int-helmet", 21, 19, 21, 9),
            ("str-chest-armor", 20, 20, 20, 8), ("dex-chest-armor", 20, 20, 22, 8), ("int-chest-armor", 20, 19, 20, 8),
            ("str-gloves", 18, 15, 18, 13), ("dex-gloves", 19, 15, 21, 13), ("int-gloves", 19, 14, 18, 13),
            ("str-boots", 23, 19, 18, 10), ("dex-boots", 23, 19, 21, 10), ("int-boots", 24, 20, 18, 10),
            ("str-shield", 13, 20, 17, 9), ("dex-shield", 13, 20, 17, 9), ("int-shield", 13, 21, 17, 9),
            ("necklace", 27, 17, 25, 7), ("ring", 25, 22, 28, 9), ("spirit-ring", 23, 17, 24, 9), ("belt", 20, 19, 17, 10),
        };

        Assert.Equal(expected.Length, Db.Count);
        foreach ((string id, int prefixes, int suffixes, int baseCount, int corrosion) in expected)
        {
            EquipmentAffixSet set = Set(id);
            Assert.Equal(prefixes, set.Prefixes.Count);
            Assert.Equal(suffixes, set.Suffixes.Count);
            Assert.Equal(baseCount, set.BaseAffixes.Count);
            Assert.Equal(corrosion, set.CorrosionBaseAffixes.Count);
        }
    }

    [Fact]
    public void AffixIds_FollowConvention_AndAreUnique()
    {
        string[] slugs = { "prefix", "suffix", "base", "corrosion" };
        foreach (EquipmentAffixSet set in Db.Equipments)
        {
            (EquipmentAffixCategory Category, string Slug, IReadOnlyList<EquipmentAffixDefinition> Affixes)[] pools =
            {
                (EquipmentAffixCategory.Prefix, "prefix", set.Prefixes),
                (EquipmentAffixCategory.Suffix, "suffix", set.Suffixes),
                (EquipmentAffixCategory.Base, "base", set.BaseAffixes),
                (EquipmentAffixCategory.CorrosionBase, "corrosion", set.CorrosionBaseAffixes),
            };

            foreach ((EquipmentAffixCategory category, string slug, IReadOnlyList<EquipmentAffixDefinition> affixes) in pools)
            {
                Assert.Contains(slug, slugs);
                Assert.All(affixes, affix =>
                {
                    Assert.Equal(category, affix.Category);
                    Assert.Equal($"equipment.{set.Id}.{slug}.{affix.BestTier.ModifierId}", affix.Id);
                    Assert.Equal(category.IsCraftable(), affix.HasLibrary);
                });
            }
        }

        // 全部 modifierId 在全库唯一（跨装备、跨类别）
        Assert.Equal(10868, Db.AllAffixes.SelectMany(a => a.Tiers).Select(t => t.ModifierId).Distinct(StringComparer.Ordinal).Count());
    }

    // ---------- 词缀库与 T 阶 ----------

    [Fact]
    public void Libraries_MatchTlidbLibraryColumn()
    {
        // 词缀库：初阶 520 条（4351 阶）· 进阶 455 条（3336 阶）· 至臻 422 条（2044 阶）
        Assert.Equal(520, Db.ByLibrary(EquipmentAffixLibraryKind.Basic).Count);
        Assert.Equal(455, Db.ByLibrary(EquipmentAffixLibraryKind.Advanced).Count);
        Assert.Equal(422, Db.ByLibrary(EquipmentAffixLibraryKind.Pinnacle).Count);
        Assert.Equal(4351, Db.ByLibrary(EquipmentAffixLibraryKind.Basic).Sum(a => a.TierCount));
        Assert.Equal(3336, Db.ByLibrary(EquipmentAffixLibraryKind.Advanced).Sum(a => a.TierCount));
        Assert.Equal(2044, Db.ByLibrary(EquipmentAffixLibraryKind.Pinnacle).Sum(a => a.TierCount));
        Assert.Equal(713 + 684, Db.ByLibrary(EquipmentAffixLibraryKind.Basic).Count
            + Db.ByLibrary(EquipmentAffixLibraryKind.Advanced).Count + Db.ByLibrary(EquipmentAffixLibraryKind.Pinnacle).Count);

        // 力量盾牌：前缀 13 族（初阶 5 / 进阶 5 / 至臻 3），后缀 20 族（初阶 7 / 进阶 6 / 至臻 7）
        EquipmentAffixSet shield = Set("str-shield");
        Assert.Equal(5, shield.PoolOf(EquipmentAffixCategory.Prefix, EquipmentAffixLibraryKind.Basic).Count);
        Assert.Equal(5, shield.PoolOf(EquipmentAffixCategory.Prefix, EquipmentAffixLibraryKind.Advanced).Count);
        Assert.Equal(3, shield.PoolOf(EquipmentAffixCategory.Prefix, EquipmentAffixLibraryKind.Pinnacle).Count);
        Assert.Equal(7, shield.PoolOf(EquipmentAffixCategory.Suffix, EquipmentAffixLibraryKind.Basic).Count);
        Assert.Equal(6, shield.PoolOf(EquipmentAffixCategory.Suffix, EquipmentAffixLibraryKind.Advanced).Count);
        Assert.Equal(7, shield.PoolOf(EquipmentAffixCategory.Suffix, EquipmentAffixLibraryKind.Pinnacle).Count);
        Assert.Equal(13, shield.Prefixes.Count);
        Assert.Equal(20, shield.Suffixes.Count);

        // 词缀库在表内按 初阶 → 进阶 → 至臻 排列
        static int LibraryOrder(EquipmentAffixDefinition affix) => affix.Library switch
        {
            EquipmentAffixLibraryKind.Basic => 0,
            EquipmentAffixLibraryKind.Advanced => 1,
            EquipmentAffixLibraryKind.Pinnacle => 2,
            _ => -1,
        };
        Assert.All(Db.Equipments, set =>
        {
            Assert.Equal(set.Prefixes.Select(LibraryOrder).OrderBy(x => x), set.Prefixes.Select(LibraryOrder));
            Assert.Equal(set.Suffixes.Select(LibraryOrder).OrderBy(x => x), set.Suffixes.Select(LibraryOrder));
        });

        // 基础词缀与侵蚀基底没有词缀库
        Assert.All(Db.ByCategory(EquipmentAffixCategory.Base), a => Assert.Null(a.Library));
        Assert.All(Db.ByCategory(EquipmentAffixCategory.CorrosionBase), a => Assert.Null(a.Library));
    }

    [Fact]
    public void PrefixAndSuffix_Tiers_AreFullLaddersBestToWorst()
    {
        string[] order = { "0+", "0", "1", "2", "3", "4", "5", "6", "7" };
        var tierCountHistogram = new Dictionary<int, int>
        {
            [1] = 1, [2] = 7, [3] = 103, [4] = 241, [5] = 177, [6] = 65, [8] = 59, [9] = 744,
        };
        var labelCounts = new Dictionary<string, int>
        {
            ["0+"] = 1396, ["0"] = 1396, ["1"] = 1389, ["2"] = 1286, ["3"] = 1044, ["4"] = 868, ["5"] = 804, ["6"] = 803, ["7"] = 745,
        };

        List<EquipmentAffixDefinition> craftAffixes = Db.AllAffixes.Where(a => a.Category.IsCraftable()).ToList();
        Assert.Equal(1397, craftAffixes.Count);
        Assert.Equal(tierCountHistogram, craftAffixes.GroupBy(a => a.TierCount).ToDictionary(g => g.Key, g => g.Count()));
        Assert.Equal(labelCounts, craftAffixes.SelectMany(a => a.Tiers).GroupBy(t => t.Tier).ToDictionary(g => g.Key, g => g.Count()));

        foreach (EquipmentAffixDefinition affix in craftAffixes)
        {
            // T 阶由好到差、不重复、都在 0+ ~ 7 内
            List<int> indices = affix.Tiers.Select(t => Array.IndexOf(order, t.Tier)).ToList();
            Assert.DoesNotContain(-1, indices);
            Assert.Equal(indices.OrderBy(x => x), indices);
            Assert.Equal(indices.Count, indices.Distinct().Count());
            Assert.Equal(affix.Tiers[0], affix.BestTier);
            Assert.Equal("T" + affix.BestTier.Tier, affix.BestTier.TierLabel);
            Assert.All(affix.Tiers, t =>
            {
                Assert.False(string.IsNullOrWhiteSpace(t.ModifierId));
                Assert.False(string.IsNullOrWhiteSpace(t.Text));
                Assert.False(string.IsNullOrWhiteSpace(affix.Template));
            });
        }

        // 几乎全部词缀族以 T0+ 开头；唯一例外：力量手套 初阶前缀「最大魔力」只有 T0 ~ T7（tlidb 原始数据）
        List<EquipmentAffixDefinition> withoutBest = craftAffixes.Where(a => a.Tiers[0].Tier != "0+").ToList();
        EquipmentAffixDefinition strGlovesMana = Assert.Single(withoutBest);
        Assert.Equal("equipment.str-gloves.prefix.140722900", strGlovesMana.Id);
        Assert.Equal("# 最大魔力", strGlovesMana.Template);
        Assert.Equal(new[] { "0", "1", "2", "3", "4", "5", "6", "7" }, strGlovesMana.Tiers.Select(t => t.Tier));

        // 只有 1 个档位的前缀 / 后缀词缀族仅 1 条：敏捷手套 初阶前缀「最大魔力」的 T0+ 重复行（见 SpecialGroupingCases）
        EquipmentAffixDefinition single = Assert.Single(craftAffixes, a => a.TierCount == 1);
        Assert.Equal("0+", single.Tiers[0].Tier);
        Assert.Equal("equipment.dex-gloves.prefix.140722980", single.Id);
    }

    [Fact]
    public void StrShield_Prefix_FirstFamily_SpotCheck()
    {
        EquipmentAffixSet shield = Set("str-shield");
        EquipmentAffixDefinition life = shield.Prefixes[0];

        Assert.Equal("equipment.str-shield.prefix.104800080", life.Id);
        Assert.Equal(EquipmentAffixCategory.Prefix, life.Category);
        Assert.Equal(EquipmentAffixLibraryKind.Basic, life.Library);
        Assert.Equal("# 最大生命", life.Template);
        Assert.Equal(9, life.TierCount);
        Assert.Equal(new[] { "0+", "0", "1", "2", "3", "4", "5", "6", "7" }, life.Tiers.Select(t => t.Tier));

        EquipmentAffixTier best = life.BestTier;
        Assert.Equal("104800080", best.ModifierId);
        Assert.Equal("T0+", best.TierLabel);
        Assert.Equal("+(494-558) 最大生命", best.Text);
        Assert.Equal(100, best.Level);
        Assert.Equal(0, best.Weight);
        EquipmentAffixRange range = Assert.Single(best.Ranges);
        Assert.Equal(494, range.Min);
        Assert.Equal(558, range.Max);
        Assert.False(range.Percent);
        Assert.True(best.HasRange);

        EquipmentAffixTier t1 = life.FindTier("1")!;
        Assert.Equal("104800001", t1.ModifierId);
        Assert.Equal("+(232-330) 最大生命", t1.Text);
        Assert.Equal(86, t1.Level);
        Assert.Equal(100, t1.Weight);

        EquipmentAffixTier t7 = life.TierAt(8);
        Assert.Equal("104800007", t7.ModifierId);
        Assert.Equal("+(51-66) 最大生命", t7.Text);
        Assert.Equal(1, t7.Level);
        Assert.Equal(6250, t7.Weight);
        Assert.Null(life.FindTier("0++"));
        Assert.Null(life.FindTier(string.Empty));
        Assert.Equal(life.Tiers[0], life.TierAt(-3));
        Assert.Equal(life.Tiers[^1], life.TierAt(99));

        // 百分比词条：+(29-32)% 攻击与法术格挡率（T0+，Lv 100 / Wt 0）
        EquipmentAffixDefinition block = shield.Prefixes.Single(a => a.Id == "equipment.str-shield.prefix.105800280");
        Assert.Equal("#% 攻击与法术格挡率", block.Template);
        Assert.Equal(new[] { "0+", "0", "1", "2", "3" }, block.Tiers.Select(t => t.Tier));
        Assert.Equal("+(29-32)% 攻击与法术格挡率", block.BestTier.Text);
        Assert.True(block.BestTier.Ranges[0].Percent);
        Assert.Equal("+(9-10)% 攻击与法术格挡率", block.FindTier("3")!.Text);
        Assert.Equal(800, block.FindTier("3")!.Weight);
    }

    [Fact]
    public void SpecialGroupingCases_ModifierIdAndTemplateDifferAcrossTiers()
    {
        // 1) 0+ 与 T0~T3 的 modifierId 前缀不同（tlidb 原始编号）：按文本模板仍归为同一词缀族
        EquipmentAffixDefinition shieldRegain = Set("dagger").Suffixes.Single(a => a.Id == "equipment.dagger.suffix.140081780");
        Assert.Equal("#% 护盾返还", shieldRegain.Template);
        Assert.Equal(EquipmentAffixLibraryKind.Basic, shieldRegain.Library);
        Assert.Equal(
            new[] { "140081780", "140080904", "140080905", "140080906", "140080907" },
            shieldRegain.Tiers.Select(t => t.ModifierId));
        Assert.Equal(new[] { "0+", "0", "1", "2", "3" }, shieldRegain.Tiers.Select(t => t.Tier));
        Assert.Equal("+(23-25)% 护盾返还", shieldRegain.BestTier.Text);
        Assert.Equal("+(7-8)% 护盾返还", shieldRegain.FindTier("3")!.Text);

        // 2) 低 T 阶文本少了「额外 +X% 伤害」一行（modifierId 同族）：按 modifierId 前缀仍归为同一词缀族
        EquipmentAffixDefinition tenacity = Set("ring").Prefixes.Single(a => a.Id == "equipment.ring.prefix.115210880");
        Assert.Equal(EquipmentAffixLibraryKind.Pinnacle, tenacity.Library);
        Assert.Equal("# 坚韧祝福层数上限 / 额外 #% 伤害", tenacity.Template);
        Assert.Equal(new[] { "0+", "0", "1" }, tenacity.Tiers.Select(t => t.Tier));
        Assert.Equal(new[] { "115210880", "115210800", "115210801" }, tenacity.Tiers.Select(t => t.ModifierId));
        Assert.Equal("+1 坚韧祝福层数上限\n额外 +13% 伤害", tenacity.BestTier.Text);
        Assert.Equal(new[] { "+1 坚韧祝福层数上限", "额外 +13% 伤害" }, tenacity.BestTier.Lines);
        Assert.Equal(new[] { 1d, 13d }, tenacity.BestTier.Ranges.Select(r => r.Min));
        Assert.Equal(new[] { false, true }, tenacity.BestTier.Ranges.Select(r => r.Percent));
        Assert.Equal("+1 坚韧祝福层数上限", tenacity.FindTier("1")!.Text);
        Assert.Equal(100, tenacity.FindTier("1")!.Weight);
        Assert.Single(tenacity.FindTier("1")!.Ranges);

        // 3) 只有 T0+ / T0 两档的词缀（tlidb 原始数据没有 T1）：对冰封的敌人额外 #% 伤害
        EquipmentAffixDefinition frozen = Set("ring").Suffixes.Single(a => a.Id == "equipment.ring.suffix.140211180");
        Assert.Equal("对冰封的敌人额外 #% 伤害", frozen.Template);
        Assert.Equal(new[] { "0+", "0" }, frozen.Tiers.Select(t => t.Tier));
        Assert.Null(frozen.FindTier("1"));

        // 4) tlidb 页面上同模板重复列出的词缀族：按页面原样保留为两条（id 用各自首档 modifierId 区分）
        List<EquipmentAffixDefinition> chestSuffixes = Set("str-chest-armor").Suffixes
            .Where(a => a.Template == "#% 生命返还与护盾返还").ToList();
        Assert.Equal(2, chestSuffixes.Count);
        Assert.Equal("equipment.str-chest-armor.suffix.140903580", chestSuffixes[0].Id);
        Assert.Equal(new[] { "0+", "0", "1", "2", "3" }, chestSuffixes[0].Tiers.Select(t => t.Tier));
        Assert.Equal("equipment.str-chest-armor.suffix.140903880", chestSuffixes[1].Id);
        Assert.Equal(new[] { "0+", "0" }, chestSuffixes[1].Tiers.Select(t => t.Tier));

        List<EquipmentAffixDefinition> glovesPrefixes = Set("dex-gloves").Prefixes
            .Where(a => a.Template == "# 最大魔力").ToList();
        Assert.Equal(2, glovesPrefixes.Count);
        Assert.Equal(new[] { "0+" }, glovesPrefixes[0].Tiers.Select(t => t.Tier));
        Assert.Equal(new[] { "0+", "0", "1", "2", "3", "4", "5", "6", "7" }, glovesPrefixes[1].Tiers.Select(t => t.Tier));

        // 同装备同类别同词缀库下，模板重复的词缀族共 7 组
        int duplicateGroups = Db.Equipments
            .SelectMany(e => new[] { e.Prefixes, e.Suffixes })
            .SelectMany(pool => pool.GroupBy(a => (a.Library, a.Template)))
            .Count(g => g.Count() > 1);
        Assert.Equal(7, duplicateGroups);
    }

    // ---------- 基础词缀 / 侵蚀基底 ----------

    [Fact]
    public void BaseAffixes_MatchEquipmentDatabase()
    {
        foreach (EquipmentAffixSet set in Db.Equipments)
        {
            EquipmentDefinition equipment = EquipmentDb.Find(set.Id)!;
            Assert.Equal(equipment.BaseAffixCount, set.BaseAffixes.Count);

            for (int i = 0; i < equipment.BaseAffixes.Count; i++)
            {
                EquipmentBaseAffix source = equipment.BaseAffixes[i];
                EquipmentAffixDefinition affix = set.BaseAffixes[i];
                EquipmentAffixTier tier = Assert.Single(affix.Tiers);

                Assert.Equal(EquipmentAffixCategory.Base, affix.Category);
                Assert.Null(affix.Library);
                Assert.Equal(source.Id, affix.Id);
                Assert.Equal(source.ModifierId, tier.ModifierId);
                Assert.Equal(source.Tier.ToString(), tier.Tier);
                Assert.Equal(source.TierLabel, tier.TierLabel);
                Assert.Equal(source.Text, tier.Text);
                Assert.Equal(source.Lines, tier.Lines);
                Assert.Equal(source.Ranges.Select(r => (r.Min, r.Max, r.Percent)), tier.Ranges.Select(r => (r.Min, r.Max, r.Percent)));
                Assert.Equal(0, tier.Level);
                Assert.Equal(0, tier.Weight);
            }
        }

        // 基础词缀档位分布与 equipments.json 一致：T0 188 · T1 193 · T2 404
        Assert.Equal(188, Db.ByCategory(EquipmentAffixCategory.Base).Count(a => a.BestTier.Tier == "0"));
        Assert.Equal(193, Db.ByCategory(EquipmentAffixCategory.Base).Count(a => a.BestTier.Tier == "1"));
        Assert.Equal(404, Db.ByCategory(EquipmentAffixCategory.Base).Count(a => a.BestTier.Tier == "2"));

        EquipmentAffixDefinition life = Set("str-shield").BaseAffixes.Single(a => a.Id == "equipment.str-shield.base.1508000");
        Assert.Equal("# 最大生命", life.Template);
        Assert.Equal("T2", life.BestTier.TierLabel);
        Assert.Equal("+(54-74) 最大生命", life.BestTier.Text);
    }

    [Fact]
    public void CorrosionBaseAffixes_AreSingleTierWithoutLibrary()
    {
        Assert.All(Db.ByCategory(EquipmentAffixCategory.CorrosionBase), affix =>
        {
            Assert.Equal(EquipmentAffixCategory.CorrosionBase, affix.Category);
            Assert.Null(affix.Library);
            EquipmentAffixTier tier = Assert.Single(affix.Tiers);
            Assert.Equal("0", tier.Tier);
            Assert.Equal("T0", tier.TierLabel);
            Assert.Equal(0, tier.Level);
            Assert.Equal(0, tier.Weight);
            Assert.StartsWith("equipment.", affix.Id);
            Assert.Contains(".corrosion.", affix.Id);
        });

        EquipmentAffixDefinition fireCap = Set("str-shield").CorrosionBaseAffixes.Single(a => a.Id == "equipment.str-shield.corrosion.60068001");
        Assert.Equal("#% 火焰抗性上限", fireCap.Template);
        Assert.Equal("+(1-2)% 火焰抗性上限", fireCap.BestTier.Text);
        Assert.Equal("60068001", fireCap.BestTier.ModifierId);
        EquipmentAffixRange range = Assert.Single(fireCap.BestTier.Ranges);
        Assert.Equal(1, range.Min);
        Assert.Equal(2, range.Max);
        Assert.True(range.Percent);

        EquipmentAffixDefinition life = Set("str-shield").CorrosionBaseAffixes.Single(a => a.Id == "equipment.str-shield.corrosion.60068009");
        Assert.Equal("+(3-5)% 最大生命", life.BestTier.Text);
    }

    // ---------- 文本与数值 ----------

    [Fact]
    public void Texts_ArePlainTextWithAsciiDashes()
    {
        Assert.All(Db.AllAffixes.SelectMany(a => a.Tiers), tier =>
        {
            Assert.DoesNotContain("<", tier.Text);
            Assert.DoesNotContain(">", tier.Text);
            Assert.DoesNotContain("\u2013", tier.Text); // 短横线统一为 ASCII -
            Assert.DoesNotContain("\xa0", tier.Text);
            Assert.All(tier.Lines, line => Assert.Equal(line, line.Trim()));
            Assert.Equal(tier.Lines.Count, tier.Text.Split('\n').Length);
            Assert.Equal(tier.Ranges.Count > 0, tier.HasNumeric);
            Assert.Equal(tier.Ranges.Any(r => r.HasRange), tier.HasRange);
            if (tier.Ranges.Count > 0)
            {
                Assert.Equal(tier.Text.Contains('%'), tier.Ranges.Any(r => r.Percent));
            }
        });

        // 多行词条（tlidb <br/> → \n）：例如项链「伤害 / 召唤物伤害」
        EquipmentAffixDefinition necklaceDamage = Db.FindAffix("equipment.necklace.base.1502010")!;
        Assert.Equal("+(20-24)% 伤害\n+(20-24)% 召唤物伤害", necklaceDamage.BestTier.Text);
        Assert.Equal(new[] { "+(20-24)% 伤害", "+(20-24)% 召唤物伤害" }, necklaceDamage.BestTier.Lines);
        Assert.Equal("#% 伤害 / #% 召唤物伤害", necklaceDamage.Template);
        Assert.Equal(2, necklaceDamage.BestTier.Ranges.Count);

        // 负区间：额外 (-18--17)% 受到的物理伤害
        EquipmentAffixDefinition physicalTaken = Db.FindAffix("equipment.str-shield.prefix.115800280")!;
        Assert.Equal("额外 (-18--17)% 受到的物理伤害", physicalTaken.BestTier.Text);
        EquipmentAffixRange negative = Assert.Single(physicalTaken.BestTier.Ranges);
        Assert.Equal(-18, negative.Min);
        Assert.Equal(-17, negative.Max);
        Assert.True(negative.Percent);
        Assert.True(negative.HasRange);

        // 纯文本词条（没有 text-mod）：如 基础词缀「拥有邪祟；召唤物拥有邪祟」
        EquipmentAffixDefinition evil = Set("str-helmet").BaseAffixes.Single(a => a.BestTier.Text == "拥有邪祟；召唤物拥有邪祟");
        Assert.False(evil.BestTier.HasNumeric);
        Assert.Empty(evil.BestTier.Ranges);
        Assert.Equal("拥有邪祟；召唤物拥有邪祟", evil.Template);

        // 全库：纯文本 T 阶 53 条（基础词缀 29 · 侵蚀基底 22 · 前缀 1「拥有战意」· 后缀 1「可以获得纽带」）；
        // 数值项共 13367 个（其中百分比 7945 个、波动区间 11393 个）
        Assert.Equal(53, Db.AllAffixes.SelectMany(a => a.Tiers).Count(t => !t.HasNumeric));
        Assert.Equal(29, Db.ByCategory(EquipmentAffixCategory.Base).SelectMany(a => a.Tiers).Count(t => !t.HasNumeric));
        Assert.Equal(22, Db.ByCategory(EquipmentAffixCategory.CorrosionBase).SelectMany(a => a.Tiers).Count(t => !t.HasNumeric));
        Assert.Equal(1, Db.ByCategory(EquipmentAffixCategory.Prefix).SelectMany(a => a.Tiers).Count(t => !t.HasNumeric));
        Assert.Equal(1, Db.ByCategory(EquipmentAffixCategory.Suffix).SelectMany(a => a.Tiers).Count(t => !t.HasNumeric));
        Assert.All(Db.AllAffixes.SelectMany(a => a.Tiers).Where(t => !t.HasNumeric), t => Assert.Empty(t.Ranges));
        Assert.Equal(13367, Db.AllAffixes.SelectMany(a => a.Tiers).Sum(t => t.Ranges.Count));
        Assert.Equal(7945, Db.AllAffixes.SelectMany(a => a.Tiers).Sum(t => t.Ranges.Count(r => r.Percent)));
        Assert.Equal(11393, Db.AllAffixes.SelectMany(a => a.Tiers).Sum(t => t.Ranges.Count(r => r.HasRange)));
    }

    [Fact]
    public void CraftAffixes_HaveLevelAndWeight_BaseAndCorrosionDoNot()
    {
        List<EquipmentAffixTier> craftTiers = Db.AllAffixes.Where(a => a.Category.IsCraftable()).SelectMany(a => a.Tiers).ToList();
        Assert.Equal(9731, craftTiers.Count);
        Assert.All(craftTiers, tier =>
        {
            Assert.InRange(tier.Level, 1, 1000);
            Assert.InRange(tier.Weight, 0, 6250);
        });

        // T0+ 的权重总是 0；需求等级通常 100，仅 3 条「加剧效果」至臻后缀为 1000（tlidb 原始数据）
        List<EquipmentAffixTier> bestTiers = craftTiers.Where(t => t.Tier == "0+").ToList();
        Assert.Equal(1396, bestTiers.Count);
        Assert.All(bestTiers, tier => Assert.Equal(0, tier.Weight));
        Assert.Equal(3, bestTiers.Count(t => t.Level == 1000));
        Assert.Equal(
            new[] { "equipment.claw.suffix.140010380", "equipment.cudgel.suffix.140140380", "equipment.bow.suffix.140090080" },
            Db.AllAffixes.Where(a => a.BestTier.Level == 1000).Select(a => a.Id).ToArray());
        Assert.Equal("+(113-127)% 加剧效果", Db.FindAffix("equipment.claw.suffix.140010380")!.BestTier.Text);
        Assert.Equal(1000, Db.FindAffix("equipment.claw.suffix.140010380")!.BestTier.Level);
        Assert.Equal(1393, bestTiers.Count(t => t.Level == 100));

        // T7 多数为 1 级（688 条），也有 100 级（56 条）与 27 级（1 条）
        List<EquipmentAffixTier> worstTiers = craftTiers.Where(t => t.Tier == "7").ToList();
        Assert.Equal(745, worstTiers.Count);
        Assert.Equal(688, worstTiers.Count(t => t.Level == 1));
        Assert.Equal(56, worstTiers.Count(t => t.Level == 100));
        Assert.Equal(1, worstTiers.Count(t => t.Level == 27));

        Assert.All(Db.AllAffixes.Where(a => !a.Category.IsCraftable()).SelectMany(a => a.Tiers), tier =>
        {
            Assert.Equal(0, tier.Level);
            Assert.Equal(0, tier.Weight);
        });
    }

    // ---------- 查询接口 ----------

    [Fact]
    public void Find_And_FindByName_And_FindAffix_And_FindByModifierId()
    {
        EquipmentAffixSet shield = Db.Find("str-shield")!;
        Assert.Equal("力量盾牌", shield.Name);
        Assert.Equal(EquipmentCategory.Shield, shield.Category);
        Assert.Equal("STR_Shield", shield.Slug);
        Assert.Equal("https://tlidb.com/cn/STR_Shield", shield.SourceUrl);
        Assert.Same(shield, Db.FindByName("力量盾牌"));
        Assert.Same(Db.Find("claw"), Db.FindByName("爪"));
        Assert.Null(Db.Find("不存在"));
        Assert.Null(Db.Find(string.Empty));
        Assert.Null(Db.FindByName("不存在"));

        EquipmentAffixDefinition life = Db.FindAffix("equipment.str-shield.prefix.104800080")!;
        Assert.Same(shield.Prefixes[0], life);
        Assert.Same(life.BestTier, Db.FindByModifierId("104800080"));
        Assert.Same(life.FindTier("1"), Db.FindByModifierId("104800001"));
        Assert.Same(Db.FindAffix("equipment.str-shield.base.1508000")!.BestTier, Db.FindByModifierId("1508000"));
        Assert.Same(Db.FindAffix("equipment.str-shield.corrosion.60068001")!.BestTier, Db.FindByModifierId("60068001"));
        Assert.Null(Db.FindAffix("equipment.str-shield.prefix.nope"));
        Assert.Null(Db.FindAffix(string.Empty));
        Assert.Null(Db.FindByModifierId("nope"));
        Assert.Null(Db.FindByModifierId(string.Empty));
    }

    [Fact]
    public void SetQueries_FilterByCategoryAndLibrary()
    {
        EquipmentAffixSet shield = Set("str-shield");
        Assert.Same(shield.Prefixes, shield.ByCategory(EquipmentAffixCategory.Prefix));
        Assert.Same(shield.Suffixes, shield.ByCategory(EquipmentAffixCategory.Suffix));
        Assert.Same(shield.BaseAffixes, shield.ByCategory(EquipmentAffixCategory.Base));
        Assert.Same(shield.CorrosionBaseAffixes, shield.ByCategory(EquipmentAffixCategory.CorrosionBase));

        // AllAffixes 顺序：前缀 → 后缀 → 基础词缀 → 侵蚀基底
        Assert.Equal(
            shield.Prefixes.Concat(shield.Suffixes).Concat(shield.BaseAffixes).Concat(shield.CorrosionBaseAffixes),
            shield.AllAffixes);

        IReadOnlyList<EquipmentAffixDefinition> basic = shield.ByLibrary(EquipmentAffixLibraryKind.Basic);
        Assert.Equal(5 + 7, basic.Count);
        Assert.All(basic, a => Assert.Equal(EquipmentAffixLibraryKind.Basic, a.Library));
        Assert.Equal(5, shield.PoolOf(EquipmentAffixCategory.Prefix, EquipmentAffixLibraryKind.Basic).Count);
        Assert.Empty(shield.PoolOf(EquipmentAffixCategory.Base, EquipmentAffixLibraryKind.Basic));
        Assert.Empty(shield.PoolOf(EquipmentAffixCategory.CorrosionBase, EquipmentAffixLibraryKind.Basic));

        // 全库查询：ByCategory / ByLibrary 保持装备顺序
        IReadOnlyList<EquipmentAffixDefinition> allPrefixes = Db.ByCategory(EquipmentAffixCategory.Prefix);
        Assert.Equal(Db.Equipments.SelectMany(e => e.Prefixes), allPrefixes);
        IReadOnlyList<EquipmentAffixDefinition> allPinnacle = Db.ByLibrary(EquipmentAffixLibraryKind.Pinnacle);
        Assert.Equal(Db.Equipments.SelectMany(e => e.Prefixes.Concat(e.Suffixes).Where(a => a.Library == EquipmentAffixLibraryKind.Pinnacle)), allPinnacle);
        Assert.All(allPinnacle, a => Assert.True(a.Category.IsCraftable()));
    }

    [Fact]
    public void Enums_DisplayNamesAndParse()
    {
        Assert.Equal(
            new[] { "前缀", "后缀", "基础词缀", "侵蚀基底" },
            EquipmentAffixCategories.All.Select(c => c.DisplayName()));
        foreach (EquipmentAffixCategory category in EquipmentAffixCategories.All)
        {
            Assert.True(EquipmentAffixCategories.TryParse(category.DisplayName(), out EquipmentAffixCategory parsed));
            Assert.Equal(category, parsed);
            Assert.Equal(category is EquipmentAffixCategory.Prefix or EquipmentAffixCategory.Suffix, category.IsCraftable());
        }

        Assert.False(EquipmentAffixCategories.TryParse("其他", out _));
        Assert.False(EquipmentAffixCategories.TryParse(null, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => ((EquipmentAffixCategory)99).DisplayName());

        Assert.Equal(
            new[] { "初阶词缀", "进阶词缀", "至臻词缀" },
            EquipmentAffixLibraryKinds.All.Select(l => l.DisplayName()));
        foreach (EquipmentAffixLibraryKind library in EquipmentAffixLibraryKinds.All)
        {
            Assert.True(EquipmentAffixLibraryKinds.TryParse(" " + library.DisplayName() + " ", out EquipmentAffixLibraryKind parsed));
            Assert.Equal(library, parsed);
        }

        Assert.False(EquipmentAffixLibraryKinds.TryParse("传奇词缀", out _));
        Assert.False(EquipmentAffixLibraryKinds.TryParse("", out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => ((EquipmentAffixLibraryKind)99).DisplayName());
    }

    // ---------- 模型校验 ----------

    [Fact]
    public void Model_ValidatesArguments()
    {
        var range = new EquipmentAffixRange(1, 2, percent: false);
        var tier = new EquipmentAffixTier("0+", "1", "文本", new[] { range }, 100, 0);

        Assert.Equal("T0+", tier.TierLabel);
        Assert.Equal("T0+ 文本", tier.ToString());

        Assert.Throws<ArgumentException>(() => new EquipmentAffixTier("", "1", "文本"));
        Assert.Throws<ArgumentException>(() => new EquipmentAffixTier("0+", "", "文本"));
        Assert.Throws<ArgumentException>(() => new EquipmentAffixTier("0+", "1", "  "));
        Assert.Throws<ArgumentOutOfRangeException>(() => new EquipmentAffixTier("0+", "1", "文本", level: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new EquipmentAffixTier("0+", "1", "文本", weight: -1));
        Assert.Throws<ArgumentException>(() => new EquipmentAffixTier("0+", "1", "文本", new EquipmentAffixRange[] { null! }));

        // 前缀 / 后缀必须带词缀库；基础词缀 / 侵蚀基底不能带词缀库且只能单档
        Assert.Throws<ArgumentException>(() => new EquipmentAffixDefinition("x", EquipmentAffixCategory.Prefix, null, "#", new[] { tier }));
        Assert.Throws<ArgumentException>(() => new EquipmentAffixDefinition("x", EquipmentAffixCategory.Base, EquipmentAffixLibraryKind.Basic, "#", new[] { tier }));
        Assert.Throws<ArgumentException>(() => new EquipmentAffixDefinition("x", EquipmentAffixCategory.CorrosionBase, EquipmentAffixLibraryKind.Pinnacle, "#", new[] { tier }));
        Assert.Throws<ArgumentException>(() => new EquipmentAffixDefinition("x", EquipmentAffixCategory.Base, null, "#", new[] { tier, new EquipmentAffixTier("1", "2", "文本") }));
        Assert.Throws<ArgumentException>(() => new EquipmentAffixDefinition("", EquipmentAffixCategory.Prefix, EquipmentAffixLibraryKind.Basic, "#", new[] { tier }));
        Assert.Throws<ArgumentException>(() => new EquipmentAffixDefinition("x", EquipmentAffixCategory.Prefix, EquipmentAffixLibraryKind.Basic, " ", new[] { tier }));
        Assert.Throws<ArgumentException>(() => new EquipmentAffixDefinition("x", EquipmentAffixCategory.Prefix, EquipmentAffixLibraryKind.Basic, "#", Array.Empty<EquipmentAffixTier>()));
        Assert.Throws<ArgumentException>(() => new EquipmentAffixDefinition("x", EquipmentAffixCategory.Prefix, EquipmentAffixLibraryKind.Basic, "#", new[] { tier, new EquipmentAffixTier("0+", "2", "文本") }));
        Assert.Throws<ArgumentException>(() => new EquipmentAffixDefinition("x", EquipmentAffixCategory.Prefix, EquipmentAffixLibraryKind.Basic, "#", new EquipmentAffixTier[] { null! }));

        var prefixAffix = new EquipmentAffixDefinition("equipment.x.prefix.1", EquipmentAffixCategory.Prefix, EquipmentAffixLibraryKind.Basic, "#", new[] { tier });
        var suffixAffix = new EquipmentAffixDefinition("equipment.x.suffix.2", EquipmentAffixCategory.Suffix, EquipmentAffixLibraryKind.Basic, "#", new[] { tier });
        Assert.Equal("前缀", prefixAffix.CategoryName);
        Assert.Contains("equipment.x.prefix.1", prefixAffix.ToString());

        // 词缀池类别必须与列表一致
        Assert.Throws<ArgumentException>(() => new EquipmentAffixSet("x", "X", EquipmentCategory.OneHand, "X", "url",
            new[] { suffixAffix }, new[] { suffixAffix }, Array.Empty<EquipmentAffixDefinition>(), Array.Empty<EquipmentAffixDefinition>()));
        Assert.Throws<ArgumentNullException>(() => new EquipmentAffixSet("x", "X", EquipmentCategory.OneHand, "X", "url",
            null!, Array.Empty<EquipmentAffixDefinition>(), Array.Empty<EquipmentAffixDefinition>(), Array.Empty<EquipmentAffixDefinition>()));
        Assert.Throws<ArgumentException>(() => new EquipmentAffixSet("", "X", EquipmentCategory.OneHand, "X", "url",
            new[] { prefixAffix }, Array.Empty<EquipmentAffixDefinition>(), Array.Empty<EquipmentAffixDefinition>(), Array.Empty<EquipmentAffixDefinition>()));
        Assert.Throws<ArgumentException>(() => new EquipmentAffixSet("x", "", EquipmentCategory.OneHand, "X", "url",
            new[] { prefixAffix }, Array.Empty<EquipmentAffixDefinition>(), Array.Empty<EquipmentAffixDefinition>(), Array.Empty<EquipmentAffixDefinition>()));
    }

    // ---------- JSON 校验 ----------

    private const string MinimalValidJson = """
    {
      "source": "https://tlidb.com/cn/Craft",
      "fetchedAt": "2026-12-27",
      "note": "测试",
      "equipments": [
        {
          "id": "claw", "name": "爪", "category": "单手", "slug": "Claw", "sourceUrl": "https://tlidb.com/cn/Claw",
          "prefixes": [
            { "id": "equipment.claw.prefix.10", "library": "初阶词缀", "template": "# 最大生命",
              "tiers": [
                { "tier": "0+", "modifierId": "10", "level": 100, "weight": 0, "text": "+(20-24) 最大生命",
                  "ranges": [ { "min": 20, "max": 24, "percent": false } ] },
                { "tier": "1", "modifierId": "11", "level": 86, "weight": 100, "text": "+(10-14) 最大生命",
                  "ranges": [ { "min": 10, "max": 14, "percent": false } ] }
              ] }
          ],
          "suffixes": [],
          "baseAffixes": [
            { "id": "equipment.claw.base.20", "library": null, "template": "# 最大生命",
              "tiers": [ { "tier": "2", "modifierId": "20", "level": 0, "weight": 0, "text": "+(54-74) 最大生命",
                           "ranges": [ { "min": 54, "max": 74, "percent": false } ] } ] }
          ],
          "corrosionBaseAffixes": [
            { "id": "equipment.claw.corrosion.30", "library": null, "template": "#% 最大生命",
              "tiers": [ { "tier": "0", "modifierId": "30", "level": 0, "weight": 0, "text": "+(3-5)% 最大生命",
                           "ranges": [ { "min": 3, "max": 5, "percent": true } ] } ] }
          ]
        }
      ]
    }
    """;

    [Fact]
    public void FromJson_ParsesMinimalValidPayload()
    {
        EquipmentAffixDatabase db = EquipmentAffixDatabase.FromJson(MinimalValidJson);
        Assert.Equal(1, db.Count);
        Assert.Equal(3, db.AffixCount);
        Assert.Equal(4, db.TierCount);
        Assert.Equal("测试", db.Note);

        EquipmentAffixSet claw = db.Find("claw")!;
        Assert.Equal(EquipmentCategory.OneHand, claw.Category);
        Assert.Equal("Claw", claw.Slug);
        Assert.Single(claw.Prefixes);
        Assert.Empty(claw.Suffixes);
        Assert.Equal(2, claw.Prefixes[0].TierCount);
        Assert.Equal(EquipmentAffixLibraryKind.Basic, claw.Prefixes[0].Library);
        Assert.Equal("+(20-24) 最大生命", claw.Prefixes[0].BestTier.Text);
        Assert.Equal("10", claw.Prefixes[0].BestTier.ModifierId);
        Assert.Null(claw.BaseAffixes[0].Library);
        Assert.Equal("T2", claw.BaseAffixes[0].BestTier.TierLabel);
        Assert.True(claw.CorrosionBaseAffixes[0].BestTier.Ranges[0].Percent);
    }

    [Theory]
    [InlineData("{}", "缺少 equipments")]
    [InlineData("""{ "equipments": [] }""", "缺少 equipments")]
    [InlineData("""{ "equipments": [ { "name": "爪", "category": "单手" } ] }""", "缺少 id")]
    [InlineData("""{ "equipments": [ { "id": "x", "category": "单手" } ] }""", "缺少名称")]
    [InlineData("""{ "equipments": [ { "id": "x", "name": "X", "category": "武器" } ] }""", "未知")]
    [InlineData("""{ "equipments": [ { "id": "x", "name": "X", "category": "单手" } ] }""", "没有任何词缀")]
    public void FromJson_RejectsInvalidEquipment(string json, string expectedMessage)
    {
        InvalidDataException ex = Assert.Throws<InvalidDataException>(() => EquipmentAffixDatabase.FromJson(json));
        Assert.Contains(expectedMessage, ex.Message);
    }

    [Theory]
    [InlineData("""{ "id": "a", "library": null, "template": "#", "tiers": [ { "tier": "0+", "modifierId": "1", "text": "t" } ] }""", "词缀库")]
    [InlineData("""{ "id": "a", "library": "传奇词缀", "template": "#", "tiers": [ { "tier": "0+", "modifierId": "1", "text": "t" } ] }""", "词缀库")]
    [InlineData("""{ "id": "a", "library": "初阶词缀", "template": "", "tiers": [ { "tier": "0+", "modifierId": "1", "text": "t" } ] }""", "缺少文本模板")]
    [InlineData("""{ "id": "a", "library": "初阶词缀", "template": "#", "tiers": [] }""", "缺少 T 阶")]
    [InlineData("""{ "id": "", "library": "初阶词缀", "template": "#", "tiers": [ { "tier": "0+", "modifierId": "1", "text": "t" } ] }""", "缺少词缀 id")]
    [InlineData("""{ "id": "a", "library": "初阶词缀", "template": "#", "tiers": [ { "tier": "", "modifierId": "1", "text": "t" } ] }""", "缺少 tier 标签")]
    [InlineData("""{ "id": "a", "library": "初阶词缀", "template": "#", "tiers": [ { "tier": "0+", "text": "t" } ] }""", "缺少 modifierId")]
    [InlineData("""{ "id": "a", "library": "初阶词缀", "template": "#", "tiers": [ { "tier": "0+", "modifierId": "1", "text": "" } ] }""", "缺少文本")]
    [InlineData("""{ "id": "a", "library": "初阶词缀", "template": "#", "tiers": [ { "tier": "0+", "modifierId": "1", "text": "t", "ranges": [ { "min": 10, "max": 5 } ] } ] }""", "大于上限")]
    [InlineData("""{ "id": "a", "library": "初阶词缀", "template": "#", "tiers": [ { "tier": "0+", "modifierId": "1", "text": "t", "ranges": [ { "min": 10 } ] } ] }""", "缺少 min 或 max")]
    [InlineData("""{ "id": "a", "library": "初阶词缀", "template": "#", "tiers": [ { "tier": "0+", "modifierId": "1", "text": "t", "level": -1 } ] }""", "不能为负")]
    [InlineData("""{ "id": "a", "library": "初阶词缀", "template": "#", "tiers": [ { "tier": "0+", "modifierId": "1", "text": "t" }, { "tier": "0+", "modifierId": "2", "text": "t" } ] }""", "重复")]
    public void FromJson_RejectsInvalidPrefixAffix(string affixJson, string expectedMessage)
    {
        string json = $$"""
        {
          "equipments": [
            { "id": "x", "name": "X", "category": "单手", "prefixes": [ {{affixJson}} ] }
          ]
        }
        """;
        InvalidDataException ex = Assert.Throws<InvalidDataException>(() => EquipmentAffixDatabase.FromJson(json));
        Assert.Contains(expectedMessage, ex.Message);
    }

    [Fact]
    public void FromJson_RejectsBaseAffixWithLibrary_AndDuplicateIds()
    {
        const string baseWithLibrary = """
        { "id": "equipment.x.base.1", "library": "初阶词缀", "template": "#", "tiers": [ { "tier": "2", "modifierId": "1", "text": "t" } ] }
        """;
        string json = $$"""
        { "equipments": [ { "id": "x", "name": "X", "category": "单手", "baseAffixes": [ {{baseWithLibrary}} ] } ] }
        """;
        Assert.Contains("不应带词缀库", Assert.Throws<InvalidDataException>(() => EquipmentAffixDatabase.FromJson(json)).Message);

        const string baseTwoTiers = """
        { "id": "equipment.x.base.1", "library": null, "template": "#", "tiers": [ { "tier": "0", "modifierId": "1", "text": "t" }, { "tier": "1", "modifierId": "2", "text": "t" } ] }
        """;
        string jsonTwoTiers = $$"""
        { "equipments": [ { "id": "x", "name": "X", "category": "单手", "baseAffixes": [ {{baseTwoTiers}} ] } ] }
        """;
        Assert.Throws<ArgumentException>(() => EquipmentAffixDatabase.FromJson(jsonTwoTiers));

        const string affixA = """{ "id": "a", "library": "初阶词缀", "template": "#", "tiers": [ { "tier": "0+", "modifierId": "1", "text": "t" } ] }""";
        string duplicateAffixId = $$"""
        { "equipments": [ { "id": "x", "name": "X", "category": "单手", "prefixes": [ {{affixA}}, { "id": "a", "library": "初阶词缀", "template": "#", "tiers": [ { "tier": "0+", "modifierId": "2", "text": "t" } ] } ] } ] }
        """;
        Assert.Contains("词缀 id 重复", Assert.Throws<ArgumentException>(() => EquipmentAffixDatabase.FromJson(duplicateAffixId)).Message);

        string duplicateModifierId = $$"""
        { "equipments": [ { "id": "x", "name": "X", "category": "单手", "prefixes": [ {{affixA}}, { "id": "b", "library": "初阶词缀", "template": "#", "tiers": [ { "tier": "0+", "modifierId": "1", "text": "t" } ] } ] } ] }
        """;
        Assert.Contains("modifierId 重复", Assert.Throws<ArgumentException>(() => EquipmentAffixDatabase.FromJson(duplicateModifierId)).Message);

        string duplicateEquipmentId = $$"""
        { "equipments": [
            { "id": "x", "name": "X", "category": "单手", "prefixes": [ {{affixA}} ] },
            { "id": "x", "name": "Y", "category": "单手", "prefixes": [ { "id": "b", "library": "初阶词缀", "template": "#", "tiers": [ { "tier": "0+", "modifierId": "2", "text": "t" } ] } ] } ] }
        """;
        Assert.Contains("装备 id 重复", Assert.Throws<ArgumentException>(() => EquipmentAffixDatabase.FromJson(duplicateEquipmentId)).Message);

        string duplicateEquipmentName = $$"""
        { "equipments": [
            { "id": "x", "name": "X", "category": "单手", "prefixes": [ {{affixA}} ] },
            { "id": "y", "name": "X", "category": "单手", "prefixes": [ { "id": "b", "library": "初阶词缀", "template": "#", "tiers": [ { "tier": "0+", "modifierId": "2", "text": "t" } ] } ] } ] }
        """;
        Assert.Contains("装备名称重复", Assert.Throws<ArgumentException>(() => EquipmentAffixDatabase.FromJson(duplicateEquipmentName)).Message);
    }
}
