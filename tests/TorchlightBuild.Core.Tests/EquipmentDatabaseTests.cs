using TorchlightBuild.Core.Equipment;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 装备物品库：38 种装备类型的基础装备（11 个分类）与 785 条基础词条（tlidb Craft 页 类型 = 基础词缀）。
/// 校验数据完整性、基础词条文本 / 数值解析、查询接口与 JSON 校验。
/// </summary>
public class EquipmentDatabaseTests
{
    private static readonly EquipmentDatabase Db = EquipmentDatabase.Default;

    private static EquipmentBaseAffix Affix(string equipmentId, string modifierId)
        => Db.Find(equipmentId)!.FindBaseAffix(modifierId)!;

    // ---------- 数据完整性 ----------

    [Fact]
    public void Database_LoadsAllRequestedEquipmentTypes()
    {
        Assert.Equal(38, Db.Count);
        Assert.Equal(785, Db.BaseAffixCount);
        Assert.Equal(785, Db.AllBaseAffixes.Count);
        Assert.Equal(38, Db.Equipments.Select(e => e.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(38, Db.Equipments.Select(e => e.Name).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(785, Db.AllBaseAffixes.Select(a => a.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(785, Db.AllBaseAffixes.Select(a => a.ModifierId).Distinct(StringComparer.Ordinal).Count());

        Assert.Equal("https://tlidb.com/cn/Craft", Db.Source);
        Assert.NotEmpty(Db.FetchedAt);
        Assert.NotEmpty(Db.Note);

        Assert.All(Db.Equipments, equipment =>
        {
            Assert.False(string.IsNullOrWhiteSpace(equipment.Id));
            Assert.False(string.IsNullOrWhiteSpace(equipment.Name));
            Assert.False(string.IsNullOrWhiteSpace(equipment.EnglishName));
            Assert.NotEmpty(equipment.BaseAffixes);
            Assert.Equal(equipment.BaseAffixes.Count, equipment.BaseAffixCount);
            Assert.Equal(equipment.Category.DisplayName(), equipment.CategoryName);
            Assert.All(equipment.BaseAffixes, affix =>
            {
                Assert.False(string.IsNullOrWhiteSpace(affix.Text));
                Assert.StartsWith($"equipment.{equipment.Id}.base.", affix.Id);
                Assert.EndsWith("." + affix.ModifierId, affix.Id);
                Assert.InRange(affix.Tier, 0, 2);
            });
        });
    }

    [Fact]
    public void Equipments_AreOrderedByRequestedCategoryAndTypeList()
    {
        Assert.Equal(
            new[]
            {
                "单手", "双手", "头部", "胸甲", "手套", "鞋子", "盾牌", "项链", "戒指", "灵戒", "腰带",
            },
            Db.Categories.Select(c => c.DisplayName()));

        Assert.Equal(
            new[]
            {
                // 单手
                "爪", "匕首", "单手剑", "单手锤", "单手斧", "法杖", "灵杖", "魔杖", "手杖", "手枪",
                // 双手
                "双手剑", "双手锤", "双手斧", "锡杖", "武杖", "弓", "弩", "火枪", "火炮",
                // 头部 / 胸甲 / 手套 / 鞋子 / 盾牌
                "力量头部", "敏捷头部", "智慧头部",
                "力量胸甲", "敏捷胸甲", "智慧胸甲",
                "力量手套", "敏捷手套", "智慧手套",
                "力量鞋子", "敏捷鞋子", "智慧鞋子",
                "力量盾牌", "敏捷盾牌", "智慧盾牌",
                // 首饰 / 腰带
                "项链", "戒指", "灵戒", "腰带",
            },
            Db.Equipments.Select(e => e.Name));
    }

    [Fact]
    public void CategoryCounts_MatchTlidbCraftTable()
    {
        Assert.Equal(10, Db.ByCategory(EquipmentCategory.OneHand).Count);
        Assert.Equal(9, Db.ByCategory(EquipmentCategory.TwoHand).Count);
        Assert.Equal(3, Db.ByCategory(EquipmentCategory.Head).Count);
        Assert.Equal(3, Db.ByCategory(EquipmentCategory.Chest).Count);
        Assert.Equal(3, Db.ByCategory(EquipmentCategory.Gloves).Count);
        Assert.Equal(3, Db.ByCategory(EquipmentCategory.Boots).Count);
        Assert.Equal(3, Db.ByCategory(EquipmentCategory.Shield).Count);
        Assert.Single(Db.ByCategory(EquipmentCategory.Necklace));
        Assert.Single(Db.ByCategory(EquipmentCategory.Ring));
        Assert.Single(Db.ByCategory(EquipmentCategory.SpiritRing));
        Assert.Single(Db.ByCategory(EquipmentCategory.Belt));

        Assert.All(Db.ByCategory(EquipmentCategory.TwoHand), e => Assert.Equal(EquipmentCategory.TwoHand, e.Category));
        Assert.Equal("力量头部", Db.ByCategory(EquipmentCategory.Head)[0].Name);
        Assert.Equal("智慧盾牌", Db.ByCategory(EquipmentCategory.Shield)[2].Name);
    }

    [Fact]
    public void BaseAffixCounts_PerEquipment_MatchTlidbCraftTable()
    {
        // tlidb Craft 页主表各装备类型的「基础词缀」行数（按装备库顺序）
        var expected = new (string Id, int Count)[]
        {
            ("claw", 20), ("dagger", 20), ("one-handed-sword", 20), ("one-handed-hammer", 20), ("one-handed-axe", 20),
            ("wand", 19), ("rod", 18), ("scepter", 18), ("cane", 19), ("pistol", 19),
            ("two-handed-sword", 23), ("two-handed-hammer", 24), ("two-handed-axe", 23), ("tin-staff", 21),
            ("cudgel", 23), ("bow", 23), ("crossbow", 22), ("musket", 22), ("fire-cannon", 23),
            ("str-helmet", 22), ("dex-helmet", 24), ("int-helmet", 21),
            ("str-chest-armor", 20), ("dex-chest-armor", 22), ("int-chest-armor", 20),
            ("str-gloves", 18), ("dex-gloves", 21), ("int-gloves", 18),
            ("str-boots", 18), ("dex-boots", 21), ("int-boots", 18),
            ("str-shield", 17), ("dex-shield", 17), ("int-shield", 17),
            ("necklace", 25), ("ring", 28), ("spirit-ring", 24), ("belt", 17),
        };

        Assert.Equal(expected.Length, Db.Count);
        foreach ((string id, int count) in expected)
        {
            Assert.NotNull(Db.Find(id));
            Assert.Equal(count, Db.Find(id)!.BaseAffixCount);
        }

        Assert.Equal(expected.Sum(x => x.Count), Db.BaseAffixCount);
    }

    // ---------- 基础词条：档位 / 文本 / 数值 ----------

    [Fact]
    public void BaseAffix_Tiers_AreTlidbOriginalT0ToT2()
    {
        // tlidb 原始档位分布：tier2 404 · tier1 193 · tier0 188
        Assert.Equal(188, Db.AllBaseAffixes.Count(a => a.Tier == 0));
        Assert.Equal(193, Db.AllBaseAffixes.Count(a => a.Tier == 1));
        Assert.Equal(404, Db.AllBaseAffixes.Count(a => a.Tier == 2));

        EquipmentBaseAffix tier2 = Affix("claw", "1500100");
        EquipmentBaseAffix tier1 = Affix("claw", "1500110");
        EquipmentBaseAffix tier0 = Affix("claw", "1500114");
        Assert.Equal(2, tier2.Tier);
        Assert.Equal("T2", tier2.TierLabel);
        Assert.Equal("T1", tier1.TierLabel);
        Assert.Equal("T0", tier0.TierLabel);
    }

    [Fact]
    public void BaseAffix_Text_IsPlainTextWithAsciiDashes()
    {
        Assert.All(Db.AllBaseAffixes, affix =>
        {
            Assert.DoesNotContain("<", affix.Text);
            Assert.DoesNotContain(">", affix.Text);
            Assert.DoesNotContain("\u2013", affix.Text); // 短横线统一为 ASCII -
            Assert.DoesNotContain("\xa0", affix.Text);
            Assert.All(affix.Lines, line => Assert.Equal(line, line.Trim()));
            Assert.Equal(affix.Lines.Count, affix.Text.Split('\n').Length);
        });

        // 单行词条
        Assert.Equal(new[] { "+(54-74) 最大生命" }, Affix("str-helmet", "1507000").Lines);

        // 多行词条（tlidb <br/> 换行）：暴击幸运 / (-50--40)% 暴击值
        EquipmentBaseAffix multi = Affix("two-handed-sword", "1501019");
        Assert.Equal(new[] { "暴击幸运", "(-50--40)% 暴击值" }, multi.Lines);
        Assert.Equal("暴击幸运\n(-50--40)% 暴击值", multi.Text);

        // 词条文本里链接（<e>）只保留文字
        EquipmentBaseAffix phantom = Affix("claw", "1500110");
        Assert.Equal("+1 幻影数量", phantom.Text);

        // 全库共 56 条多行词条
        Assert.Equal(56, Db.AllBaseAffixes.Count(a => a.Lines.Count > 1));
    }

    [Fact]
    public void BaseAffix_Ranges_ParseMinMaxAndPercent()
    {
        // 攻击附加 (10-13) - (14-19) 点物理伤害：两个固定值区间，均非百分比
        EquipmentBaseAffix physical = Affix("claw", "1500100");
        Assert.True(physical.HasNumeric);
        Assert.True(physical.HasRange);
        Assert.Equal(2, physical.Ranges.Count);
        Assert.Equal(10, physical.Ranges[0].Min);
        Assert.Equal(13, physical.Ranges[0].Max);
        Assert.False(physical.Ranges[0].Percent);
        Assert.Equal(14, physical.Ranges[1].Min);
        Assert.Equal(19, physical.Ranges[1].Max);
        Assert.False(physical.Ranges[1].Percent);

        // +(54-74) 最大生命：固定值区间（非百分比）
        EquipmentBaseAffix life = Affix("str-helmet", "1507000");
        Assert.Single(life.Ranges);
        Assert.Equal(54, life.Ranges[0].Min);
        Assert.Equal(74, life.Ranges[0].Max);
        Assert.False(life.Ranges[0].Percent);

        // +(5-10)% 火焰抗性：百分比区间
        EquipmentBaseAffix fireRes = Affix("str-helmet", "1507002");
        Assert.Single(fireRes.Ranges);
        Assert.Equal(5, fireRes.Ranges[0].Min);
        Assert.Equal(10, fireRes.Ranges[0].Max);
        Assert.True(fireRes.Ranges[0].Percent);

        // 负区间：暴击幸运 (-50--40)% 暴击值
        EquipmentBaseAffix lucky = Affix("two-handed-sword", "1501019");
        Assert.Single(lucky.Ranges);
        Assert.Equal(-50, lucky.Ranges[0].Min);
        Assert.Equal(-40, lucky.Ranges[0].Max);
        Assert.True(lucky.Ranges[0].Percent);
        Assert.True(lucky.Ranges[0].HasRange);

        // 固定值：+1 幻影数量 → min = max = 1，非百分比，不构成区间
        EquipmentBaseAffix phantom = Affix("claw", "1500110");
        Assert.True(phantom.HasNumeric);
        Assert.False(phantom.HasRange);
        Assert.Equal(1, phantom.Ranges.Single().Min);
        Assert.Equal(1, phantom.Ranges.Single().Max);
        Assert.False(phantom.Ranges.Single().Percent);
        Assert.False(phantom.Ranges.Single().HasRange);

        // 固定百分比：每 27 点属性， +1% 伤害 → 两个固定值（27 非百分比、1 百分比）
        EquipmentBaseAffix perStat = Affix("necklace", "1502013");
        Assert.Equal(2, perStat.Ranges.Count);
        Assert.Equal((27, 27, false), (perStat.Ranges[0].Min, perStat.Ranges[0].Max, perStat.Ranges[0].Percent));
        Assert.Equal((1, 1, true), (perStat.Ranges[1].Min, perStat.Ranges[1].Max, perStat.Ranges[1].Percent));

        // 纯文本词条：无数值项
        EquipmentBaseAffix immune = Affix("necklace", "1502023");
        Assert.Equal("免疫冰结", immune.Text);
        Assert.Empty(immune.Ranges);
        Assert.False(immune.HasNumeric);
        Assert.False(immune.HasRange);

        // 全库统计：29 条纯文本词条；923 个数值项（其中 457 个百分比、726 个波动区间）
        Assert.Equal(29, Db.AllBaseAffixes.Count(a => !a.HasNumeric));
        Assert.Equal(923, Db.AllBaseAffixes.Sum(a => a.Ranges.Count));
        Assert.Equal(457, Db.AllBaseAffixes.Sum(a => a.Ranges.Count(r => r.Percent)));
        Assert.Equal(726, Db.AllBaseAffixes.Sum(a => a.Ranges.Count(r => r.HasRange)));
    }

    // ---------- 查询接口 ----------

    [Fact]
    public void Find_And_FindByName_And_FindBaseAffix()
    {
        EquipmentDefinition claw = Db.Find("claw")!;
        Assert.Equal("爪", claw.Name);
        Assert.Equal("Claw", claw.EnglishName);
        Assert.Equal(EquipmentCategory.OneHand, claw.Category);
        Assert.Equal("单手", claw.CategoryName);

        EquipmentDefinition strHelmet = Db.Find("str-helmet")!;
        Assert.Equal("力量头部", strHelmet.Name);
        Assert.Equal("STR Helmet", strHelmet.EnglishName);
        Assert.Equal(EquipmentCategory.Head, strHelmet.Category);

        Assert.Same(claw, Db.FindByName("爪"));
        Assert.Same(strHelmet, Db.FindByName("力量头部"));
        Assert.Equal("spirit-ring", Db.FindByName("灵戒")!.Id);
        Assert.Equal("spirit-ring", Db.Find("spirit-ring")!.Id);
        Assert.Equal("Spirit Ring", Db.Find("spirit-ring")!.EnglishName);

        Assert.Null(Db.Find("不存在"));
        Assert.Null(Db.Find(string.Empty));
        Assert.Null(Db.FindByName("不存在"));
        Assert.Null(Db.FindBaseAffix("equipment.claw.base.nope"));
        Assert.Null(Db.FindBaseAffixByModifierId("nope"));

        EquipmentBaseAffix byId = Db.FindBaseAffix("equipment.claw.base.1500100")!;
        EquipmentBaseAffix byModifier = Db.FindBaseAffixByModifierId("1500100")!;
        Assert.Same(byId, byModifier);
        Assert.Same(byId, claw.FindBaseAffix("1500100"));
        Assert.Null(claw.FindBaseAffix("1507000")); // 属于力量头部，不属于爪
        Assert.Null(claw.FindBaseAffix(string.Empty));

        Assert.Equal("equipment.claw.base.1500100", Db.FindBaseAffixByModifierId("1500100")!.Id);
        Assert.Equal("1509000", Db.Find("spirit-ring")!.BaseAffixes[0].ModifierId);
    }

    [Fact]
    public void EquipmentCategories_DisplayNamesAndParse()
    {
        Assert.Equal(
            new[] { "单手", "双手", "头部", "胸甲", "手套", "鞋子", "盾牌", "项链", "戒指", "灵戒", "腰带" },
            EquipmentCategories.All.Select(c => c.DisplayName()));

        foreach (EquipmentCategory category in EquipmentCategories.All)
        {
            Assert.True(EquipmentCategories.TryParse(category.DisplayName(), out EquipmentCategory parsed));
            Assert.Equal(category, parsed);
        }

        Assert.True(EquipmentCategories.TryParse(" 单手 ", out EquipmentCategory trimmed));
        Assert.Equal(EquipmentCategory.OneHand, trimmed);
        Assert.False(EquipmentCategories.TryParse("武器", out _));
        Assert.False(EquipmentCategories.TryParse(null, out _));
        Assert.False(EquipmentCategories.TryParse("   ", out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => ((EquipmentCategory)999).DisplayName());
    }

    // ---------- 数值项辅助 ----------

    [Fact]
    public void AffixRange_ValueAt_And_Format()
    {
        var range = new EquipmentAffixRange(10, 20, percent: true);
        Assert.True(range.HasRange);
        Assert.Equal(10, range.ValueAt(0));
        Assert.Equal(15, range.ValueAt(0.5));
        Assert.Equal(20, range.ValueAt(1));
        Assert.Equal(10, range.ValueAt(-5)); // 越界钳制到下限
        Assert.Equal(20, range.ValueAt(99)); // 越界钳制到上限
        Assert.Equal("10-20%", range.ToString());

        var fixedRange = new EquipmentAffixRange(5, 5, percent: false);
        Assert.False(fixedRange.HasRange);
        Assert.Equal(5, fixedRange.ValueAt(0));
        Assert.Equal(5, fixedRange.ValueAt(1));
        Assert.Equal("5", fixedRange.ToString());

        Assert.Equal("-50--40%", new EquipmentAffixRange(-50, -40, percent: true).ToString());
        Assert.Equal("1.5", EquipmentAffixRange.FormatNumber(1.5));
        Assert.Equal("2", EquipmentAffixRange.FormatNumber(2.0));

        Assert.Throws<ArgumentException>(() => new EquipmentAffixRange(10, 5, percent: false));
        Assert.Throws<ArgumentException>(() => new EquipmentAffixRange(double.NaN, 5, percent: false));
        Assert.Throws<ArgumentException>(() => new EquipmentAffixRange(1, double.PositiveInfinity, percent: false));
    }

    [Fact]
    public void EquipmentBaseAffix_ValidatesArguments()
    {
        Assert.Throws<ArgumentException>(() => new EquipmentBaseAffix("", "1", 0, "文本"));
        Assert.Throws<ArgumentException>(() => new EquipmentBaseAffix("id", "", 0, "文本"));
        Assert.Throws<ArgumentOutOfRangeException>(() => new EquipmentBaseAffix("id", "1", 3, "文本"));
        Assert.Throws<ArgumentOutOfRangeException>(() => new EquipmentBaseAffix("id", "1", -1, "文本"));
        Assert.Throws<ArgumentException>(() => new EquipmentBaseAffix("id", "1", 0, "  "));
    }

    // ---------- JSON 校验 ----------

    [Fact]
    public void FromJson_ParsesMinimalValidPayload()
    {
        const string json = """
        {
          "source": "https://tlidb.com/cn/Craft",
          "fetchedAt": "2026-12-26",
          "note": "测试",
          "categories": ["单手"],
          "equipments": [
            {
              "id": "claw", "name": "爪", "englishName": "Claw", "category": "单手",
              "baseAffixes": [
                { "id": "equipment.claw.base.1", "modifierId": "1", "tier": 2,
                  "text": "+(20-24)% 物理伤害",
                  "ranges": [ { "min": 20, "max": 24, "percent": true } ] },
                { "id": "equipment.claw.base.2", "modifierId": "2", "tier": 0,
                  "text": "免疫冰结" }
              ]
            }
          ]
        }
        """;

        EquipmentDatabase db = EquipmentDatabase.FromJson(json);
        Assert.Equal(1, db.Count);
        Assert.Equal(2, db.BaseAffixCount);
        Assert.Equal(new[] { EquipmentCategory.OneHand }, db.Categories);
        Assert.Equal("测试", db.Note);
        Assert.Equal(20, db.FindBaseAffixByModifierId("1")!.Ranges[0].Min);
        Assert.Empty(db.FindBaseAffixByModifierId("2")!.Ranges);
    }

    [Theory]
    [InlineData("{}", "缺少 equipments")]
    [InlineData("""{ "equipments": [] }""", "缺少 equipments")]
    [InlineData("""{ "categories": ["单手"], "equipments": [] }""", "缺少 equipments")]
    [InlineData("""{ "equipments": [ { "id": "x", "name": "X", "category": "单手", "baseAffixes": [] } ] }""", "缺少 categories")]
    [InlineData("""{ "categories": ["武器"], "equipments": [ { "id": "x", "name": "X", "category": "武器", "baseAffixes": [] } ] }""", "未知的分类")]
    [InlineData("""{ "categories": ["单手", "单手"], "equipments": [ { "id": "x", "name": "X", "category": "单手", "baseAffixes": [ { "id": "a", "modifierId": "1", "tier": 0, "text": "文本" } ] } ] }""", "分类「单手」重复")]
    public void FromJson_RejectsInvalidPayload(string json, string expectedMessage)
    {
        InvalidDataException ex = Assert.Throws<InvalidDataException>(() => EquipmentDatabase.FromJson(json));
        Assert.Contains(expectedMessage, ex.Message);
    }

    [Theory]
    [InlineData("""{ "categories": ["单手"], "equipments": [ { "name": "X", "category": "单手", "baseAffixes": [] } ] }""", "缺少 id")]
    [InlineData("""{ "categories": ["单手"], "equipments": [ { "id": "x", "category": "单手", "baseAffixes": [] } ] }""", "缺少名称")]
    [InlineData("""{ "categories": ["单手"], "equipments": [ { "id": "x", "name": "X", "category": "双手", "baseAffixes": [] } ] }""", "不在 categories 列表中")]
    [InlineData("""{ "categories": ["单手"], "equipments": [ { "id": "x", "name": "X", "category": "单手", "baseAffixes": [] } ] }""", "缺少基础词条")]
    public void FromJson_RejectsInvalidEquipment(string json, string expectedMessage)
    {
        InvalidDataException ex = Assert.Throws<InvalidDataException>(() => EquipmentDatabase.FromJson(json));
        Assert.Contains(expectedMessage, ex.Message);
    }

    [Theory]
    [InlineData("""{ "id": "a", "modifierId": "1", "tier": 3, "text": "文本" }""", "只能是 0 / 1 / 2")]
    [InlineData("""{ "id": "a", "modifierId": "1", "tier": 0, "text": "" }""", "缺少文本")]
    [InlineData("""{ "id": "a", "modifierId": "1", "tier": 0, "text": "文本", "ranges": [ { "min": 10, "max": 5 } ] }""", "大于上限")]
    [InlineData("""{ "id": "a", "modifierId": "1", "tier": 0, "text": "文本", "ranges": [ { "min": 10 } ] }""", "缺少 min 或 max")]
    [InlineData("""{ "id": "", "modifierId": "1", "tier": 0, "text": "文本" }""", "缺少 id")]
    [InlineData("""{ "id": "a", "tier": 0, "text": "文本" }""", "缺少 modifierId")]
    public void FromJson_RejectsInvalidBaseAffix(string affixJson, string expectedMessage)
    {
        string json = $$"""
        {
          "categories": ["单手"],
          "equipments": [
            { "id": "x", "name": "X", "category": "单手", "baseAffixes": [ {{affixJson}} ] }
          ]
        }
        """;
        InvalidDataException ex = Assert.Throws<InvalidDataException>(() => EquipmentDatabase.FromJson(json));
        Assert.Contains(expectedMessage, ex.Message);
    }

    [Fact]
    public void FromJson_RejectsDuplicateIdsAndModifierIds()
    {
        const string affix = """{ "id": "a", "modifierId": "1", "tier": 0, "text": "文本" }""";
        string duplicateAffixId = $$"""
        {
          "categories": ["单手"],
          "equipments": [
            { "id": "x", "name": "X", "category": "单手", "baseAffixes": [ {{affix}}, { "id": "a", "modifierId": "2", "tier": 0, "text": "文本" } ] }
          ]
        }
        """;
        Assert.Contains("基础词条 id 重复", Assert.Throws<ArgumentException>(() => EquipmentDatabase.FromJson(duplicateAffixId)).Message);

        string duplicateModifierId = $$"""
        {
          "categories": ["单手"],
          "equipments": [
            { "id": "x", "name": "X", "category": "单手", "baseAffixes": [ {{affix}}, { "id": "b", "modifierId": "1", "tier": 0, "text": "文本" } ] }
          ]
        }
        """;
        Assert.Contains("modifierId 重复", Assert.Throws<ArgumentException>(() => EquipmentDatabase.FromJson(duplicateModifierId)).Message);

        string duplicateEquipmentId = $$"""
        {
          "categories": ["单手"],
          "equipments": [
            { "id": "x", "name": "X", "category": "单手", "baseAffixes": [ {{affix}} ] },
            { "id": "x", "name": "Y", "category": "单手", "baseAffixes": [ { "id": "b", "modifierId": "2", "tier": 0, "text": "文本" } ] }
          ]
        }
        """;
        Assert.Contains("装备 id 重复", Assert.Throws<ArgumentException>(() => EquipmentDatabase.FromJson(duplicateEquipmentId)).Message);

        string duplicateEquipmentName = $$"""
        {
          "categories": ["单手"],
          "equipments": [
            { "id": "x", "name": "X", "category": "单手", "baseAffixes": [ {{affix}} ] },
            { "id": "y", "name": "X", "category": "单手", "baseAffixes": [ { "id": "b", "modifierId": "2", "tier": 0, "text": "文本" } ] }
          ]
        }
        """;
        Assert.Contains("装备名称重复", Assert.Throws<ArgumentException>(() => EquipmentDatabase.FromJson(duplicateEquipmentName)).Message);
    }
}
