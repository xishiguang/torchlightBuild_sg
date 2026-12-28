using TorchlightBuild.Core.Equipment;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 传奇装备库（tlidb 38 个装备类型详情页的「传奇装备」「传奇装备已侵蚀」页签，及 24 件含占位文本传奇装备的详情页候选词缀池）：
/// 338 件传奇装备（35 个装备类型）、1437 条固定传奇词缀（每条含 T1 普通 + T0 侵蚀两档，共 2874 个 modifierId）、
/// 47 行占位文本（每行均带候选词缀池，去重后 233 条候选传奇词缀，共 466 个 modifierId）。
/// 校验数量 / 顺序、字段映射、T1 ↔ T0 配对（侵蚀词缀即对应的 T0 档）、同名多形态、占位文本与候选池、查询、JSON 校验。
/// </summary>
public class LegendaryEquipmentDatabaseTests
{
    private static readonly LegendaryEquipmentDatabase Db = LegendaryEquipmentDatabase.Default;
    private static readonly EquipmentDatabase EquipmentDb = EquipmentDatabase.Default;
    private static readonly EquipmentBaseDatabase BaseDb = EquipmentBaseDatabase.Default;

    private static LegendaryEquipmentDefinition Item(string id) => Db.Find(id)!;

    private static LegendaryAffixDefinition Affix(string modifierId) => Db.FindAffixByModifierId(modifierId)!;

    // ---------- 数据完整性 ----------

    [Fact]
    public void Database_LoadsAllLegendaryItemsAndAffixes()
    {
        // 338 件传奇装备（35 个装备类型；灵杖 / 武杖 / 火炮 没有传奇装备）、1437 条固定词缀（每条两档）、47 行占位文本
        // 占位文本候选池去重后 233 条候选传奇词缀（每条两档，466 个 modifierId）
        Assert.Equal(338, Db.Count);
        Assert.Equal(338, Db.Items.Count);
        Assert.Equal(35, Db.TypeCount);
        Assert.Equal(1437, Db.AffixCount);
        Assert.Equal(1437, Db.AllAffixes.Count);
        Assert.Equal(47, Db.PlaceholderCount);
        Assert.Equal(233, Db.ChoiceAffixCount);
        Assert.Equal(233, Db.AllChoiceAffixes.Count);

        Assert.Equal(338, Db.Items.Select(i => i.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(1437, Db.AllAffixes.Select(a => a.Id).Distinct(StringComparer.Ordinal).Count());
        // T1（普通）与 T0（侵蚀）的 modifierId 全库唯一：1437 × 2 = 2874；候选 233 × 2 = 466
        Assert.Equal(2874, Db.AllAffixes.SelectMany(a => new[] { a.T1.ModifierId, a.T0.ModifierId }).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(1437, Db.AllAffixes.Select(a => a.T1.ModifierId).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(1437, Db.AllAffixes.Select(a => a.T0.ModifierId).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(466, Db.AllChoiceAffixes.SelectMany(a => new[] { a.T1.ModifierId, a.T0.ModifierId }).Distinct(StringComparer.Ordinal).Count());
        // 固定词缀与候选词缀的 id / modifierId 互不重叠
        Assert.Empty(Db.AllChoiceAffixes.Select(a => a.Id).Intersect(Db.AllAffixes.Select(a => a.Id), StringComparer.Ordinal));
        Assert.Empty(Db.AllChoiceAffixes.SelectMany(a => new[] { a.T1.ModifierId, a.T0.ModifierId })
            .Intersect(Db.AllAffixes.SelectMany(a => new[] { a.T1.ModifierId, a.T0.ModifierId }), StringComparer.Ordinal));

        Assert.StartsWith("https://tlidb.com/cn/", Db.Source);
        Assert.NotEmpty(Db.FetchedAt);
        Assert.NotEmpty(Db.Note);

        Assert.All(Db.Items, item =>
        {
            Assert.NotEmpty(item.Entries);
            Assert.Equal(item.AffixCount, item.Affixes.Count);
            Assert.Equal(item.PlaceholderCount, item.Placeholders.Count);
            Assert.Equal(item.Entries.Count, item.AffixCount + item.PlaceholderCount);
            Assert.Equal(item.Affixes.Select(a => a.Id), item.Entries.Where(e => !e.IsPlaceholder).Select(e => e.Affix!.Id));
            Assert.Equal(item.Placeholders, item.Entries.Where(e => e.IsPlaceholder).Select(e => e.Placeholder!));

            // 类型链接：装备物品库的 38 个装备类型之一，名称 / 分类一致；图标与来源地址完整
            EquipmentDefinition? type = EquipmentDb.Find(item.TypeId);
            Assert.NotNull(type);
            Assert.Equal(type!.Name, item.TypeName);
            Assert.Equal(type.Category, item.Category);
            Assert.Equal(type.CategoryName, item.CategoryName);
            Assert.NotEmpty(BaseDb.ByTypeId(item.TypeId));
            Assert.True(item.RequiredLevel >= 1);
            Assert.StartsWith("https://cdn.tlidb.com/", item.IconUrl);
            Assert.StartsWith("https://tlidb.com/cn/", item.SourceUrl);
            Assert.EndsWith("#传奇装备", item.SourceUrl);

            Assert.All(item.Affixes, affix =>
            {
                Assert.Equal(item.Id, affix.ItemId);
                Assert.Equal($"legendary.{item.Id}.{affix.T1.ModifierId}", affix.Id);
                Assert.Equal("T1", affix.T1.TierLabel);
                Assert.Equal("T0", affix.T0.TierLabel);
                Assert.False(affix.T1.IsCorroded);
                Assert.True(affix.T0.IsCorroded);
                Assert.Same(affix.T0, affix.BestTier);
                Assert.Same(affix.T1, affix.Normal);
                Assert.Same(affix.T0, affix.Corroded);
                Assert.Equal(new[] { affix.T0, affix.T1 }, affix.Tiers);
                Assert.Equal(affix.T1.ModifierId, affix.ModifierId);
                Assert.Equal(affix.T0.ModifierId, affix.CorrodedModifierId);
                Assert.Equal(affix.T0.Template, affix.Template);
                Assert.Equal(affix.T0.Text, affix.Text);
                Assert.True(affix.MatchesModifierId(affix.T1.ModifierId));
                Assert.True(affix.MatchesModifierId(affix.T0.ModifierId));
                Assert.Same(affix.T0, affix.FindTier("0"));
                Assert.Same(affix.T1, affix.FindTier("1"));
                Assert.Null(affix.FindTier("2"));
                Assert.Same(affix, Db.FindAffix(affix.Id));
                Assert.Same(affix, Db.FindAffixByModifierId(affix.T1.ModifierId));
                Assert.Same(affix, Db.FindAffixByModifierId(affix.T0.ModifierId));
            });

            Assert.All(item.Placeholders, placeholder =>
            {
                Assert.StartsWith("<", placeholder);
                Assert.EndsWith(">", placeholder);
            });

            // 占位文本行全部带候选词缀池；候选词缀归属本装备、id 格式同固定词缀、两档齐全、可被数据库查询，
            // 且 ChoiceAffixes 是全部候选按首次出现顺序去重（多行共享同一候选池只算一次）
            Assert.All(item.Entries.Where(e => e.IsPlaceholder), e =>
            {
                Assert.True(e.HasChoiceOptions);
                Assert.Equal(e.ChoiceOptions.Count, e.ChoiceOptions.Select(c => c.Id).Distinct(StringComparer.Ordinal).Count());
                Assert.All(e.ChoiceOptions, c => Assert.Contains(c, item.ChoiceAffixes));
            });
            Assert.Equal(
                item.Entries.Where(e => e.IsPlaceholder).SelectMany(e => e.ChoiceOptions).Select(c => c.Id).Distinct(StringComparer.Ordinal),
                item.ChoiceAffixes.Select(c => c.Id));
            Assert.Equal(item.ChoiceAffixes.Count, item.ChoiceAffixCount);

            Assert.All(item.ChoiceAffixes, choice =>
            {
                Assert.Equal(item.Id, choice.ItemId);
                Assert.Equal($"legendary.{item.Id}.{choice.T1.ModifierId}", choice.Id);
                Assert.Equal("T1", choice.T1.TierLabel);
                Assert.Equal("T0", choice.T0.TierLabel);
                Assert.False(choice.T1.IsCorroded);
                Assert.True(choice.T0.IsCorroded);
                Assert.Same(choice.T0, choice.BestTier);
                Assert.Equal(new[] { choice.T0, choice.T1 }, choice.Tiers);
                Assert.Same(choice, Db.FindAffix(choice.Id));
                Assert.Same(choice, Db.FindAffixByModifierId(choice.T1.ModifierId));
                Assert.Same(choice, Db.FindAffixByModifierId(choice.T0.ModifierId));
            });
        });
    }

    [Fact]
    public void Items_AreOrderedByEquipmentTypeThenPageOrder()
    {
        // 38 个装备类型顺序（灵杖 / 武杖 / 火炮 没有传奇装备），每个类型的传奇装备数量与 tlidb 页面卡片数一致
        var expected = new (string TypeId, string TypeName, int Count)[]
        {
            ("claw", "爪", 4), ("dagger", "匕首", 4), ("one-handed-sword", "单手剑", 4), ("one-handed-hammer", "单手锤", 5),
            ("one-handed-axe", "单手斧", 2), ("wand", "法杖", 8), ("scepter", "魔杖", 2), ("cane", "手杖", 1), ("pistol", "手枪", 4),
            ("two-handed-sword", "双手剑", 6), ("two-handed-hammer", "双手锤", 1), ("two-handed-axe", "双手斧", 3),
            ("tin-staff", "锡杖", 2), ("bow", "弓", 5), ("crossbow", "弩", 3), ("musket", "火枪", 2),
            ("str-helmet", "力量头部", 16), ("dex-helmet", "敏捷头部", 10), ("int-helmet", "智慧头部", 13),
            ("str-chest-armor", "力量胸甲", 18), ("dex-chest-armor", "敏捷胸甲", 9), ("int-chest-armor", "智慧胸甲", 21),
            ("str-gloves", "力量手套", 15), ("dex-gloves", "敏捷手套", 15), ("int-gloves", "智慧手套", 13),
            ("str-boots", "力量鞋子", 9), ("dex-boots", "敏捷鞋子", 15), ("int-boots", "智慧鞋子", 12),
            ("str-shield", "力量盾牌", 4), ("dex-shield", "敏捷盾牌", 3), ("int-shield", "智慧盾牌", 3),
            ("necklace", "项链", 46), ("ring", "戒指", 27), ("spirit-ring", "灵戒", 2), ("belt", "腰带", 31),
        };
        Assert.Equal(35, expected.Length);
        Assert.Equal(338, expected.Sum(e => e.Count));

        // 类型出现顺序（相邻同类型归为一组）
        var actualOrder = new List<(string TypeId, string TypeName, int Count)>();
        foreach (LegendaryEquipmentDefinition item in Db.Items)
        {
            if (actualOrder.Count == 0 || actualOrder[^1].TypeId != item.TypeId)
            {
                actualOrder.Add((item.TypeId, item.TypeName, 0));
            }

            (string typeId, string typeName, int count) = actualOrder[^1];
            actualOrder[^1] = (typeId, typeName, count + 1);
        }

        Assert.Equal(expected, actualOrder);
        foreach ((string typeId, string typeName, int count) in expected)
        {
            IReadOnlyList<LegendaryEquipmentDefinition> items = Db.ByTypeId(typeId);
            Assert.Equal(count, items.Count);
            Assert.All(items, i => Assert.Equal(typeName, i.TypeName));
        }

        // 灵杖 / 武杖 / 火炮 三个类型没有传奇装备
        Assert.Empty(Db.ByTypeId("rod"));
        Assert.Empty(Db.ByTypeId("cudgel"));
        Assert.Empty(Db.ByTypeId("fire-cannon"));
        Assert.Empty(Db.ByTypeId("不存在"));
        Assert.Empty(Db.ByTypeId(null));
        Assert.Empty(Db.ByTypeId(string.Empty));

        // 第一件 = 爪「不落之月」，最后一件 = 腰带「悼神」（其最后一行是占位文本）
        LegendaryEquipmentDefinition first = Db.Items[0];
        Assert.Equal("eternal-moon", first.Id);
        Assert.Equal("不落之月", first.Name);
        Assert.Equal("claw", first.TypeId);
        Assert.Equal("Eternal_Moon", first.Slug);
        Assert.Equal(10, first.RequiredLevel);
        Assert.Equal("legendary.eternal-moon.51270311", first.Affixes[0].Id);

        LegendaryEquipmentDefinition last = Db.Items[^1];
        Assert.Equal("pantheons-elegy", last.Id);
        Assert.Equal("悼神", last.Name);
        Assert.Equal("belt", last.TypeId);
        Assert.Equal(66, last.RequiredLevel);
        Assert.Equal("legendary.pantheons-elegy.51534331", last.Affixes[^1].Id);
        Assert.True(last.Entries[^1].IsPlaceholder);
        Assert.Equal("<随机六神及次级神明的悼言>", last.Entries[^1].Placeholder);

        // AllAffixes 顺序 = 装备顺序拼接
        Assert.Equal(Db.Items.SelectMany(i => i.Affixes.Select(a => a.Id)), Db.AllAffixes.Select(a => a.Id));
        Assert.Equal("legendary.eternal-moon.51270311", Db.AllAffixes[0].Id);
        Assert.Equal("legendary.pantheons-elegy.51534331", Db.AllAffixes[^1].Id);

        // 11 个大类的传奇装备数量
        Assert.Equal(34, Db.ByCategory(EquipmentCategory.OneHand).Count);
        Assert.Equal(22, Db.ByCategory(EquipmentCategory.TwoHand).Count);
        Assert.Equal(39, Db.ByCategory(EquipmentCategory.Head).Count);
        Assert.Equal(48, Db.ByCategory(EquipmentCategory.Chest).Count);
        Assert.Equal(43, Db.ByCategory(EquipmentCategory.Gloves).Count);
        Assert.Equal(36, Db.ByCategory(EquipmentCategory.Boots).Count);
        Assert.Equal(10, Db.ByCategory(EquipmentCategory.Shield).Count);
        Assert.Equal(46, Db.ByCategory(EquipmentCategory.Necklace).Count);
        Assert.Equal(27, Db.ByCategory(EquipmentCategory.Ring).Count);
        Assert.Equal(2, Db.ByCategory(EquipmentCategory.SpiritRing).Count);
        Assert.Equal(31, Db.ByCategory(EquipmentCategory.Belt).Count);
        Assert.Equal(338, EquipmentCategories.All.Sum(c => Db.ByCategory(c).Count));
    }

    // ---------- 字段映射 ----------

    [Fact]
    public void Item_MapsFields_SpotCheck()
    {
        // 匕首「求告匕首」：5 条词缀，每条含 T1（普通）+ T0（侵蚀）
        LegendaryEquipmentDefinition dagger = Item("imploration-dagger");
        Assert.Equal("求告匕首", dagger.Name);
        Assert.Equal("Imploration_Dagger", dagger.Slug);
        Assert.Equal("dagger", dagger.TypeId);
        Assert.Equal("匕首", dagger.TypeName);
        Assert.Equal(EquipmentCategory.OneHand, dagger.Category);
        Assert.Equal("单手", dagger.CategoryName);
        Assert.Equal(30, dagger.RequiredLevel);
        Assert.Equal("需求等级 30", dagger.RequiredLevelText);
        Assert.Equal("https://tlidb.com/cn/Dagger#传奇装备", dagger.SourceUrl);
        Assert.StartsWith("https://cdn.tlidb.com/", dagger.IconUrl);
        Assert.Equal(5, dagger.AffixCount);
        Assert.Equal(0, dagger.PlaceholderCount);
        Assert.Equal("求告匕首（匕首 · Lv.30）", dagger.ToString());

        LegendaryAffixDefinition first = dagger.Affixes[0];
        Assert.Equal("legendary.imploration-dagger.51280411", first.Id);
        Assert.Equal("imploration-dagger", first.ItemId);
        Assert.Equal("51280411", first.T1.ModifierId);
        Assert.Equal("51280410", first.T0.ModifierId);
        Assert.Equal("#% 该装备物理伤害", first.Template);
        Assert.Equal("+(110-150)% 该装备物理伤害", first.Text);
        Assert.Equal("T0 +(110-150)% 该装备物理伤害", first.T0.ToString());
        Assert.Equal("T1 +(90-100)% 该装备物理伤害", first.T1.ToString());
        Assert.Equal("#% 该装备物理伤害（legendary.imploration-dagger.51280411）", first.ToString());
        Assert.Equal("+(90-100)% 该装备物理伤害", first.T1.Text);
        Assert.Equal("#% 该装备物理伤害", first.T1.Template);
        Assert.Equal("+(110-150)% 该装备物理伤害", first.T0.Text);
        Assert.False(first.WordingChanged);
        Assert.False(first.IsExtra);

        // 数值项：+(90-100)% → 百分比波动区间；T0 区间更高
        EquipmentAffixRange t1Range = Assert.Single(first.T1.Ranges);
        Assert.Equal(90, t1Range.Min);
        Assert.Equal(100, t1Range.Max);
        Assert.True(t1Range.Percent);
        Assert.True(t1Range.HasRange);
        Assert.True(first.T1.HasNumeric);
        Assert.True(first.T1.HasRange);
        EquipmentAffixRange t0Range = Assert.Single(first.T0.Ranges);
        Assert.Equal(110, t0Range.Min);
        Assert.Equal(150, t0Range.Max);
        Assert.True(t0Range.Percent);

        // 两个数值项（非百分比）：附加 (18-20) - (22-25) 基础凋零伤害
        LegendaryAffixDefinition wither = dagger.Affixes[4];
        Assert.Equal("legendary.imploration-dagger.51280451", wither.Id);
        Assert.Equal("附加 # - # 基础凋零伤害", wither.Template);
        Assert.Equal("附加 (30-35) - (40-45) 基础凋零伤害", wither.T0.Text);
        Assert.Equal("附加 (18-20) - (22-25) 基础凋零伤害", wither.T1.Text);
        Assert.Equal(2, wither.T0.Ranges.Count);
        Assert.Equal((30d, 35d, false), (wither.T0.Ranges[0].Min, wither.T0.Ranges[0].Max, wither.T0.Ranges[0].Percent));
        Assert.Equal((40d, 45d, false), (wither.T0.Ranges[1].Min, wither.T0.Ranges[1].Max, wither.T0.Ranges[1].Percent));

        // 力量盾牌「裁决之盾」：护盾类传奇装备挂在力量盾牌类型下
        LegendaryEquipmentDefinition shield = Item("shield-of-judgment");
        Assert.Equal("裁决之盾", shield.Name);
        Assert.Equal("力量盾牌", shield.TypeName);
        Assert.Equal(EquipmentCategory.Shield, shield.Category);
        Assert.Equal("legendary.shield-of-judgment.51450311", shield.Affixes[0].Id);
        Assert.Equal("+(10-13)% 攻击格挡率", shield.Affixes[0].T1.Text);
        Assert.Equal("+(26-30)% 攻击格挡率", shield.Affixes[0].T0.Text);
    }

    [Fact]
    public void Affix_PairsNormalT1WithCorrodedT0_ByPosition()
    {
        // 常规情形：普通档 modifierId 末位为 1，侵蚀档为同一编号末位换成 0
        LegendaryAffixDefinition imploration = Affix("51280411");
        Assert.Same(Item("imploration-dagger").Affixes[0], imploration);
        Assert.Equal("51280411", imploration.T1.ModifierId);
        Assert.Equal("51280410", imploration.T0.ModifierId);

        // 页面编号不规整：智慧胸甲「恶劫」的第 3 条词缀 T1 = 89035311，T0 = 80935310（前段不同）
        // 按位置配对（同卡片第 3 行），而不是按编号配对
        LegendaryEquipmentDefinition blight = Item("blight");
        Assert.Equal("恶劫", blight.Name);
        Assert.Equal("int-chest-armor", blight.TypeId);
        Assert.Equal("智慧胸甲", blight.TypeName);
        Assert.Equal("胸甲", blight.CategoryName);
        Assert.Equal(58, blight.RequiredLevel);
        Assert.Equal(4, blight.AffixCount);
        LegendaryAffixDefinition deterioration = blight.Affixes[2];
        Assert.Equal("legendary.blight.89035311", deterioration.Id);
        Assert.Equal("89035311", deterioration.T1.ModifierId);
        Assert.Equal("80935310", deterioration.T0.ModifierId);
        Assert.Equal("敌人每拥有一层恶化，额外 +(8-10)% 受到的恶化伤害，上限 8 层", deterioration.T1.Text);
        Assert.Equal("敌人每拥有一层恶化，额外 +(12-15)% 受到的恶化伤害，上限 8 层", deterioration.T0.Text);
        Assert.False(deterioration.WordingChanged);
        Assert.True(deterioration.IsExtra);
        Assert.Same(deterioration, Db.FindAffixByModifierId("89035311"));
        Assert.Same(deterioration, Db.FindAffixByModifierId("80935310"));
        Assert.Null(Db.FindAffixByModifierId("89035310"));
        Assert.Null(Db.FindAffix("legendary.blight.89035310"));

        // 全库只有这一对编号前段不同；其余 1436 对的 T1 末位都是 1、T0 末位都是 0 且前段相同
        var prefixDiffs = Db.AllAffixes
            .Where(a => a.T1.ModifierId[..^1] != a.T0.ModifierId[..^1])
            .Select(a => (a.T1.ModifierId, a.T0.ModifierId))
            .ToList();
        Assert.Equal(new[] { ("89035311", "80935310") }, prefixDiffs);
        Assert.All(Db.AllAffixes, a =>
        {
            Assert.EndsWith("1", a.T1.ModifierId);
            Assert.EndsWith("0", a.T0.ModifierId);
        });

        // 侵蚀后文案变化：恶劫第 4 条 T1「额外 -25% 恶化持续时间」→ T0 多出一行「+(15-30)% 恶化伤害」
        LegendaryAffixDefinition duration = blight.Affixes[3];
        Assert.Equal("80935301", duration.T1.ModifierId);
        Assert.Equal("80935300", duration.T0.ModifierId);
        Assert.Equal("额外 -25% 恶化持续时间", duration.T1.Text);
        Assert.Equal("额外 -25% 恶化持续时间\n+(15-30)% 恶化伤害", duration.T0.Text);
        Assert.Equal(new[] { "额外 -25% 恶化持续时间", "+(15-30)% 恶化伤害" }, duration.T0.Lines);
        Assert.Equal("额外 #% 恶化持续时间 / #% 恶化伤害", duration.Template);
        Assert.True(duration.WordingChanged);
        Assert.True(duration.IsExtra);

        // 侵蚀后数值变高（同一文案）：恶劫第 2 条 T1 +(40-50)% → T0 +77%（固定值，无波动区间）
        LegendaryAffixDefinition speed = blight.Affixes[1];
        Assert.Equal("+(40-50)% 攻击与施法速度", speed.T1.Text);
        Assert.Equal("+77% 攻击与施法速度", speed.T0.Text);
        Assert.Equal("#% 攻击与施法速度", speed.T0.Template);
        EquipmentAffixRange fixedRange = Assert.Single(speed.T0.Ranges);
        Assert.Equal(77, fixedRange.Min);
        Assert.Equal(77, fixedRange.Max);
        Assert.False(fixedRange.HasRange);
        Assert.False(speed.T0.HasRange);
        Assert.True(speed.T1.HasRange);
    }

    [Fact]
    public void Items_WithSameNameOnSamePage_BecomeSeparateVariants()
    {
        // 戒指页有 3 张同名卡片「污秽祝祷」（灵动 / 聚能 / 坚韧祝福），id 依次追加 -2 / -3
        LegendaryEquipmentDefinition[] variants = Db.ByTypeId("ring")
            .Where(i => i.Slug == "Unholy_Prayer")
            .ToArray();
        Assert.Equal(3, variants.Length);
        Assert.Equal(new[] { "unholy-prayer", "unholy-prayer-2", "unholy-prayer-3" }, variants.Select(v => v.Id));
        Assert.All(variants, v =>
        {
            Assert.Equal("污秽祝祷", v.Name);
            Assert.Equal("戒指", v.TypeName);
            Assert.Equal(30, v.RequiredLevel);
            Assert.Equal(2, v.AffixCount);
            Assert.Equal("ring", v.TypeId);
        });

        // 三个形态的词缀各不相同（祝福种类不同）：灵动 / 聚能 / 坚韧
        Assert.Equal(new[] { "54526501", "54526531" }, variants[0].Affixes.Select(a => a.T1.ModifierId));
        Assert.Equal(new[] { "54526581", "54526591" }, variants[1].Affixes.Select(a => a.T1.ModifierId));
        Assert.Equal(new[] { "54526541", "54526571" }, variants[2].Affixes.Select(a => a.T1.ModifierId));

        // 灵动祝福：T1「+1 灵动祝福层数上限」→ T0 多一行「额外 +10% 伤害」
        LegendaryAffixDefinition agility = variants[0].Affixes[0];
        Assert.Equal("legendary.unholy-prayer.54526501", agility.Id);
        Assert.Equal("54526500", agility.T0.ModifierId);
        Assert.Equal("+1 灵动祝福层数上限", agility.T1.Text);
        Assert.Equal("+1 灵动祝福层数上限\n额外 +10% 伤害", agility.T0.Text);
        Assert.Equal("# 灵动祝福层数上限 / 额外 #% 伤害", agility.Template);
        Assert.True(agility.WordingChanged);
        Assert.True(agility.IsExtra);
        // 间隔 1 秒 → 0.5 秒（文案相同，数值变化）
        LegendaryAffixDefinition interval = variants[0].Affixes[1];
        Assert.Equal("造成伤害时，获得一层 灵动祝福，间隔 1 秒", interval.T1.Text);
        Assert.Equal("造成伤害时，获得一层 灵动祝福，间隔 0.5 秒", interval.T0.Text);
        Assert.False(interval.WordingChanged);
        Assert.Equal("造成伤害时，获得一层 灵动祝福，间隔 # 秒", interval.Template);

        // 聚能 / 坚韧形态的 T0 词缀也能按 modifierId 查到
        Assert.Equal("+1 聚能祝福层数上限\n额外 +10% 伤害", Affix("54526580").T0.Text);
        Assert.Equal("+1 坚韧祝福层数上限\n额外 +10% 伤害", Affix("54526540").T0.Text);
        Assert.Same(variants[2].Affixes[0], Affix("54526540"));

        // 按名称 / slug 查找只返回第一张卡片；按 id 才能精确取到 -2 / -3
        Assert.Same(variants[0], Db.FindByName("污秽祝祷"));
        Assert.Same(variants[0], Db.FindBySlug("Unholy_Prayer"));
        Assert.Same(variants[1], Db.Find("unholy-prayer-2"));
        Assert.Same(variants[2], Db.Find("unholy-prayer-3"));
        Assert.Equal(336, Db.Items.Select(i => i.Slug).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void Placeholders_AreKeptInPageOrder_AndNotTreatedAsAffixes()
    {
        // 项链「五芒星盘」：5 行全是占位文本（随机一条攻击或法术 xx 点伤），没有真实词缀
        LegendaryEquipmentDefinition pentagram = Item("pentagram-astrolabe");
        Assert.Equal("五芒星盘", pentagram.Name);
        Assert.Equal("项链", pentagram.TypeName);
        Assert.Equal(12, pentagram.RequiredLevel);
        Assert.Equal(0, pentagram.AffixCount);
        Assert.Empty(pentagram.Affixes);
        Assert.Equal(5, pentagram.PlaceholderCount);
        Assert.Equal(
            new[]
            {
                "<随机一条攻击或法术物理点伤>", "<随机一条攻击或法术火焰点伤>", "<随机一条攻击或法术冰冷点伤>",
                "<随机一条攻击或法术闪电点伤>", "<随机一条攻击或法术腐蚀点伤>",
            },
            pentagram.Placeholders);
        Assert.All(pentagram.Entries, e =>
        {
            Assert.True(e.IsPlaceholder);
            Assert.Null(e.Affix);
            Assert.NotNull(e.Placeholder);
            Assert.Equal(e.Placeholder, e.ToString());
        });

        // 智慧鞋子「森罗行迹」：3 行占位文本在前、1 条真实词缀在后（保持页面顺序）
        LegendaryEquipmentDefinition verdant = Item("verdant-steps");
        Assert.Equal("森罗行迹", verdant.Name);
        Assert.Equal("智慧鞋子", verdant.TypeName);
        Assert.Equal(58, verdant.RequiredLevel);
        Assert.Equal(4, verdant.Entries.Count);
        Assert.Equal(new[] { true, true, true, false }, verdant.Entries.Select(e => e.IsPlaceholder));
        Assert.Equal(3, verdant.PlaceholderCount);
        Assert.Equal(1, verdant.AffixCount);
        Assert.Equal("legendary.verdant-steps.514439111", verdant.Affixes[0].Id);
        Assert.Equal("自身每受 1 个魔灵之源影响，+(10-12)% 移动速度", verdant.Affixes[0].T1.Text);
        Assert.Equal("自身每受 1 个魔灵之源影响，+(12-15)% 移动速度", verdant.Affixes[0].T0.Text);
        Assert.Equal(new[] { "<随机一条魔灵之源词缀>" }, verdant.Placeholders.Distinct());

        // 项链「我即是真理」：词缀在中间（第 1 行），后面跟 2 行占位文本
        LegendaryEquipmentDefinition truth = Item("i-am-truth");
        Assert.Equal("我即是真理", truth.Name);
        Assert.Equal(new[] { false, true, true }, truth.Entries.Select(e => e.IsPlaceholder));
        Assert.Equal(new[] { "<随机一条属性词缀>", "<冷却回复速度或持续时间加成>" }, truth.Placeholders);
        Assert.Equal("+(7-8) 全部技能等级", truth.Affixes[0].T0.Text);

        // 腰带「泛泛倾心」：1 条真实词缀 + 4 行占位文本；T1「(-3--2) 核心技能等级」→ T0「-1 核心技能等级」
        LegendaryEquipmentDefinition enamor = Item("enamor");
        Assert.Equal("泛泛倾心", enamor.Name);
        Assert.Equal(1, enamor.RequiredLevel);
        Assert.Equal(new[] { false, true, true, true, true }, enamor.Entries.Select(e => e.IsPlaceholder));
        LegendaryAffixDefinition coreSkill = enamor.Affixes[0];
        Assert.Equal("(-3--2) 核心技能等级", coreSkill.T1.Text);
        Assert.Equal("-1 核心技能等级", coreSkill.T0.Text);
        Assert.Equal("# 核心技能等级", coreSkill.Template);
        Assert.Equal(-3, coreSkill.T1.Ranges[0].Min);
        Assert.Equal(-2, coreSkill.T1.Ranges[0].Max);
        Assert.Equal(-1, coreSkill.T0.Ranges[0].Min);
        Assert.Equal(-1, coreSkill.T0.Ranges[0].Max);
        Assert.False(coreSkill.WordingChanged);
        Assert.Equal(4, enamor.Placeholders.Count(p => p == "<随机一条技能栏位相关词缀>"));

        // 全库：24 件传奇装备带占位文本，共 47 行，30 种不同占位文本；47 行全部带候选词缀池
        Assert.Equal(24, Db.Items.Count(i => i.PlaceholderCount > 0));
        Assert.Equal(47, Db.Items.Sum(i => i.PlaceholderCount));
        Assert.Equal(30, Db.Items.SelectMany(i => i.Placeholders).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(338 - 24, Db.Items.Count(i => i.PlaceholderCount == 0));
        Assert.Equal(47, Db.Items.Sum(i => i.Entries.Count(e => e.IsPlaceholder && e.HasChoiceOptions)));
        Assert.Equal(24, Db.Items.Count(i => i.Entries.Any(e => e.IsPlaceholder && e.HasChoiceOptions)));

        // 五芒星盘的 5 行占位文本各带 2 条候选（攻击 / 法术点伤），10 条候选全部入库
        Assert.Equal(10, pentagram.ChoiceAffixCount);
        Assert.All(pentagram.Entries, e => Assert.Equal(2, e.ChoiceOptions.Count));
        Assert.Equal(
            new[] { "legendary.pentagram-astrolabe.51521401", "legendary.pentagram-astrolabe.51521411" },
            pentagram.Entries[0].ChoiceOptions.Select(c => c.Id));
        Assert.Equal("攻击附加 (5-7) - (7-9) 点物理伤害", pentagram.Entries[0].ChoiceOptions[0].T1.Text);
        Assert.Equal("攻击附加 (11-13) - (13-15) 点物理伤害", pentagram.Entries[0].ChoiceOptions[0].T0.Text);
        Assert.Equal("法术附加 (5-7) - (7-9) 点物理伤害", pentagram.Entries[0].ChoiceOptions[1].T1.Text);
        Assert.Equal("legendary.pentagram-astrolabe.51521421", pentagram.Entries[1].ChoiceOptions[0].Id);
        Assert.Same(pentagram.Entries[0].ChoiceOptions[0], Db.FindAffix("legendary.pentagram-astrolabe.51521401"));
        Assert.Same(pentagram.Entries[0].ChoiceOptions[0], Db.FindAffixByModifierId("51521401"));

        // 多行相同占位文本共享同一候选池：候选定义在数据库内复用同一实例，去重后只计一次
        LegendaryEquipmentDefinition chimera = Item("illusory-chimera");
        Assert.Equal(3, chimera.PlaceholderCount);
        Assert.Equal(3, chimera.AffixCount);
        Assert.Equal(65, chimera.ChoiceAffixCount);
        LegendaryEquipmentEntry chimeraFirst = chimera.Entries.First(e => e.IsPlaceholder);
        Assert.All(chimera.Entries.Where(e => e.IsPlaceholder), e =>
        {
            Assert.Equal(65, e.ChoiceOptions.Count);
            Assert.Same(chimeraFirst.ChoiceOptions[0], e.ChoiceOptions[0]);
            Assert.Same(chimeraFirst.ChoiceOptions[64], e.ChoiceOptions[64]);
        });

        // 森罗行迹：3 行相同占位文本 + 1 条固定词缀；详情页 3 张同标题候选卡片按行配对，分别为 2 / 3 / 5 条候选（去重后 10 条）
        Assert.Equal(10, verdant.ChoiceAffixCount);
        Assert.Equal(2, verdant.Entries[0].ChoiceOptions.Count);
        Assert.Equal(3, verdant.Entries[1].ChoiceOptions.Count);
        Assert.Equal(5, verdant.Entries[2].ChoiceOptions.Count);
        Assert.Equal(10, verdant.Entries.Take(3).SelectMany(e => e.ChoiceOptions).Select(c => c.Id).Distinct(StringComparer.Ordinal).Count());

        // 泛泛倾心：4 行相同占位文本共享 29 条候选；伪神之蜕：4 行共享 6 条候选
        Assert.Equal(29, enamor.ChoiceAffixCount);
        Assert.All(enamor.Entries.Where(e => e.IsPlaceholder), e => Assert.Equal(29, e.ChoiceOptions.Count));
        LegendaryEquipmentDefinition falseGods = Item("false-gods-skin");
        Assert.Equal(4, falseGods.PlaceholderCount);
        Assert.Equal(6, falseGods.ChoiceAffixCount);
        Assert.All(falseGods.Entries.Where(e => e.IsPlaceholder), e => Assert.Equal(6, e.ChoiceOptions.Count));

        // 悼神：2 组候选池（六神的悼言 6 条、六神及次级神明的悼言 24 条，24 条含前 6 条共享），
        // 第 3 行「六神的悼言」与第 4 / 5 行「六神及次级神明的悼言」共享同一批候选定义，去重后 24 条
        LegendaryEquipmentDefinition elegy = Item("pantheons-elegy");
        Assert.Equal(3, elegy.PlaceholderCount);
        Assert.Equal(24, elegy.ChoiceAffixCount);
        Assert.Equal(6, elegy.Entries[3].ChoiceOptions.Count);
        Assert.Equal(24, elegy.Entries[4].ChoiceOptions.Count);
        Assert.Equal(24, elegy.Entries[5].ChoiceOptions.Count);
        Assert.Same(elegy.Entries[3].ChoiceOptions[0], elegy.Entries[4].ChoiceOptions[0]);
        Assert.Same(elegy.Entries[4].ChoiceOptions[0], elegy.Entries[5].ChoiceOptions[0]);
        Assert.Same(elegy.Entries[3].ChoiceOptions[5], elegy.Entries[4].ChoiceOptions[5]);
        Assert.NotSame(elegy.Entries[4].ChoiceOptions[0], elegy.Entries[4].ChoiceOptions[23]);
        Assert.Equal(24, elegy.Entries[4].ChoiceOptions.Select(c => c.Id).Distinct(StringComparer.Ordinal).Count());

        // 多组不同占位文本的装备：我即是真理 2 组（3 + 2 = 5 条）；前人未抵之境 2 组（7 + 3 = 10 条，其中第 1 组重复 2 行）
        Assert.Equal(5, truth.ChoiceAffixCount);
        Assert.Equal(3, truth.Entries[1].ChoiceOptions.Count);
        Assert.Equal(2, truth.Entries[2].ChoiceOptions.Count);
        LegendaryEquipmentDefinition reach = Item("realm-beyond-reach");
        Assert.Equal(10, reach.ChoiceAffixCount);
        Assert.Equal(7, reach.Entries[1].ChoiceOptions.Count);
        Assert.Equal(7, reach.Entries[2].ChoiceOptions.Count);
        Assert.Equal(3, reach.Entries[3].ChoiceOptions.Count);
        Assert.Same(reach.Entries[1].ChoiceOptions[0], reach.Entries[2].ChoiceOptions[0]);
    }

    [Fact]
    public void Affixes_TextStats()
    {
        // 文本统计：多行 142 条（T0 139 / T1 46）、纯文本（两档都没有数值项）29 条
        Assert.Equal(142, Db.AllAffixes.Count(a => a.T0.Lines.Count > 1 || a.T1.Lines.Count > 1));
        Assert.Equal(139, Db.AllAffixes.Count(a => a.T0.Lines.Count > 1));
        Assert.Equal(46, Db.AllAffixes.Count(a => a.T1.Lines.Count > 1));
        Assert.Equal(29, Db.AllAffixes.Count(a => !a.T0.HasNumeric && !a.T1.HasNumeric));
        Assert.Equal(34, Db.AllAffixes.Count(a => !a.T0.HasNumeric));
        Assert.Equal(89, Db.AllAffixes.Count(a => !a.T1.HasNumeric));
        Assert.Equal(1826, Db.AllAffixes.Sum(a => a.T0.Ranges.Count));
        Assert.Equal(1711, Db.AllAffixes.Sum(a => a.T1.Ranges.Count));
        Assert.Equal(1063, Db.AllAffixes.Sum(a => a.T0.Ranges.Count(r => r.Percent)));
        Assert.Equal(1108, Db.AllAffixes.Sum(a => a.T0.Ranges.Count(r => r.HasRange)));

        // 文本模板：T0 857 种、T1 850 种（合计 1033 种，674 种两档相同）；侵蚀后文案变化（模板不同）225 条
        Assert.Equal(857, Db.AllAffixes.Select(a => a.T0.Template).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(850, Db.AllAffixes.Select(a => a.T1.Template).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(1033, Db.AllAffixes.SelectMany(a => new[] { a.T0.Template, a.T1.Template }).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(225, Db.AllAffixes.Count(a => a.WordingChanged));
        Assert.Equal(1437 - 225, Db.AllAffixes.Count(a => !a.WordingChanged));

        // 额外词条写法（额外 +N / 额外 N%）：任一档命中 220 条（T0 215 / T1 165）
        Assert.Equal(220, Db.AllAffixes.Count(a => a.IsExtra));
        Assert.Equal(215, Db.AllAffixes.Count(a => TorchlightBuild.Core.Affix.AffixTextRules.HasExtraWording(a.T0.Text)));
        Assert.Equal(165, Db.AllAffixes.Count(a => TorchlightBuild.Core.Affix.AffixTextRules.HasExtraWording(a.T1.Text)));

        Assert.All(Db.AllAffixes, affix =>
        {
            Assert.All(new[] { affix.T1, affix.T0 }, tier =>
            {
                Assert.NotEmpty(tier.Template);
                Assert.NotEmpty(tier.Text);
                Assert.NotEmpty(tier.Lines);
                Assert.Equal(tier.Lines.Count, tier.Text.Split('\n').Length);
                Assert.DoesNotContain("<", tier.Text);
                Assert.DoesNotContain(">", tier.Text);
                Assert.DoesNotContain("\u2013", tier.Text); // 短横线统一为 ASCII -
                Assert.DoesNotContain("\u2014", tier.Text);
                Assert.All(tier.Lines, line => Assert.False(string.IsNullOrWhiteSpace(line)));
            });
        });

        // 最多 5 行：项链「鼠王的百面骰」T1 / T0 都是 5 行
        LegendaryAffixDefinition dice = Affix("51526041");
        Assert.Equal("鼠王的百面骰", Db.Find(dice.ItemId)!.Name);
        Assert.Equal(
            "每过 5 秒随机触发一个如下效果，持续 5 秒\n暴击幸运\n伤害不幸\n伤害幸运\n暴击不幸",
            dice.T1.Text);
        Assert.Equal(
            "每过 3 秒随机触发一个如下效果，持续 3 秒\n暴击幸运\n伤害不幸\n伤害幸运\n暴击不幸",
            dice.T0.Text);
        Assert.Equal(5, dice.T1.Lines.Count);
        Assert.Equal(5, dice.T0.Lines.Count);
        Assert.Equal(5, Db.AllAffixes.Max(a => Math.Max(a.T0.Lines.Count, a.T1.Lines.Count)));

        // 纯文本词缀：两档都没有数值项，模板 = 文本
        LegendaryAffixDefinition immune = Affix("51421351");
        Assert.Equal("海妖面甲", Db.Find(immune.ItemId)!.Name);
        Assert.Equal("免疫冰结", immune.T1.Text);
        Assert.Equal("免疫冰封", immune.T0.Text);
        Assert.False(immune.T1.HasNumeric);
        Assert.False(immune.T0.HasNumeric);
        Assert.True(immune.WordingChanged);
        Assert.Equal("免疫冰封", immune.Template);

        // 侵蚀后整句改写：力量头部「冥河潮汐」T1「无法充能护盾」→ T0「无法自然回复魔力」
        LegendaryAffixDefinition st = Affix("51421761");
        Assert.Equal("冥河潮汐", Db.Find(st.ItemId)!.Name);
        Assert.Equal("无法充能护盾", st.T1.Text);
        Assert.Equal("无法自然回复魔力", st.T0.Text);
        Assert.True(st.WordingChanged);

        // 侵蚀后两档模板相同、仅数值变化：+(280-330) 最大生命 → +(500-550) 最大生命
        LegendaryAffixDefinition life = Affix("51421711");
        Assert.Equal("# 最大生命", life.Template);
        Assert.Equal("+(280-330) 最大生命", life.T1.Text);
        Assert.Equal("+(500-550) 最大生命", life.T0.Text);
        Assert.False(life.WordingChanged);

        // 额外词条的判定：「额外 +N / 额外 N%」才算（「额外造成 1 层」「额外诅咒」「额外施加」「额外递增」不算）
        LegendaryAffixDefinition extra = Affix("51240961");
        Assert.Equal("立誓", Db.Find(extra.ItemId)!.Name);
        Assert.True(extra.IsExtra);
        Assert.Equal("攻击技能额外 +20% 元素伤害", extra.T1.Text);
        Assert.Equal("攻击技能额外 +32% 元素伤害", extra.T0.Text);
        Assert.False(Affix("51421931").IsExtra);   // 额外造成 (1-2) 层点燃
        Assert.Contains("额外造成", Affix("51421931").T0.Text);
        Assert.False(Affix("52431641").IsExtra);   // 你可以施加 1 个额外诅咒
        Assert.Contains("额外诅咒", Affix("52431641").T1.Text);
        Assert.False(Affix("51431541").IsExtra);   // 额外施加 (4-5) 层麻痹
        Assert.False(Affix("51341081").IsExtra);   // 暴击无法造成额外伤害
        Assert.Equal(19, Db.AllAffixes.Count(a => (a.T0.Text.Contains("额外", StringComparison.Ordinal) || a.T1.Text.Contains("额外", StringComparison.Ordinal)) && !a.IsExtra));

        // 只有 T1 档带「额外」写法（侵蚀后文案改掉）：仍算额外词条
        LegendaryAffixDefinition severed = Affix("51320161");
        Assert.True(severed.IsExtra);
        Assert.Equal("额外 +(20-35)% 主手武器伤害", severed.T1.Text);
        Assert.StartsWith("[合力]", severed.T0.Text);
        Assert.Equal(5, Db.AllAffixes.Count(a =>
            TorchlightBuild.Core.Affix.AffixTextRules.HasExtraWording(a.T1.Text)
            && !TorchlightBuild.Core.Affix.AffixTextRules.HasExtraWording(a.T0.Text)));
    }

    // ---------- 查询与枚举 ----------

    [Fact]
    public void Queries_Find_FindByName_FindBySlug_FindAffix_FindAffixByModifierId()
    {
        LegendaryEquipmentDefinition dagger = Db.Find("imploration-dagger")!;
        Assert.Equal("求告匕首", dagger.Name);
        Assert.Same(dagger, Db.FindByName("求告匕首"));
        Assert.Same(dagger, Db.FindBySlug("Imploration_Dagger"));
        Assert.Null(Db.Find("nope"));
        Assert.Null(Db.Find(string.Empty));
        Assert.Null(Db.Find(null));
        Assert.Null(Db.FindByName("不存在"));
        Assert.Null(Db.FindByName(null));
        Assert.Null(Db.FindBySlug("nope"));
        Assert.Null(Db.FindBySlug(null));

        // 装备上的查找
        Assert.Same(dagger.Affixes[0], dagger.FindAffix("legendary.imploration-dagger.51280411"));
        Assert.Same(dagger.Affixes[1], dagger.FindAffixByModifierId("51280421"));
        Assert.Same(dagger.Affixes[1], dagger.FindAffixByModifierId("51280420"));
        Assert.Null(dagger.FindAffix("legendary.blight.80935331"));
        Assert.Null(dagger.FindAffix(string.Empty));
        Assert.Null(dagger.FindAffixByModifierId("80935331"));
        Assert.Null(dagger.FindAffixByModifierId(null));

        // 全库查找：T1 编号与 T0 编号都能找到同一条词缀
        LegendaryAffixDefinition shield = Db.FindAffix("legendary.shield-of-judgment.51450311")!;
        Assert.Same(shield, Db.FindAffixByModifierId("51450311"));
        Assert.Same(shield, Db.FindAffixByModifierId("51450310"));
        Assert.Null(Db.FindAffix("legendary.shield-of-judgment.nope"));
        Assert.Null(Db.FindAffix(""));
        Assert.Null(Db.FindAffixByModifierId("nope"));
        Assert.Null(Db.FindAffixByModifierId(""));

        // 与装备物品库的类型 id 一一对应：每种有传奇装备的类型都能查到
        Assert.Equal(35, EquipmentDb.Equipments.Count(e => Db.ByTypeId(e.Id).Count > 0));
        Assert.Equal(3, EquipmentDb.Equipments.Count(e => Db.ByTypeId(e.Id).Count == 0));
    }

    // ---------- 模型校验 ----------

    [Fact]
    public void Model_ValidatesArguments()
    {
        var range = new EquipmentAffixRange(10, 20, true);
        LegendaryAffixTier CreateTier(string tier = "1", string modifierId = "1", string template = "#% 伤害", string text = "+10-20% 伤害")
            => new(tier, modifierId, template, text, new[] { range });

        // 档位标签：T1（普通）/ T0（侵蚀）
        Assert.Equal("T1", CreateTier().TierLabel);
        Assert.False(CreateTier().IsCorroded);
        Assert.Equal("T0", CreateTier(tier: "0").TierLabel);
        Assert.True(CreateTier(tier: "0").IsCorroded);
        Assert.Equal("T1 +10-20% 伤害", CreateTier().ToString());
        Assert.Equal(new[] { "多行 1", "多行 2" }, CreateTier(text: "多行 1\n多行 2").Lines);
        Assert.Throws<ArgumentException>(() => CreateTier(tier: "2"));
        Assert.Throws<ArgumentException>(() => CreateTier(tier: "T1"));
        Assert.Throws<ArgumentException>(() => CreateTier(tier: ""));
        Assert.Throws<ArgumentException>(() => CreateTier(modifierId: " "));
        Assert.Throws<ArgumentException>(() => CreateTier(template: " "));
        Assert.Throws<ArgumentException>(() => CreateTier(text: " "));
        Assert.Throws<ArgumentException>(() => new LegendaryAffixTier("1", "1", "#", "t", new EquipmentAffixRange[] { null! }));

        // 词缀：普通档必须是 T1、侵蚀档必须是 T0
        LegendaryAffixTier t1 = CreateTier();
        LegendaryAffixTier t0 = CreateTier(tier: "0", modifierId: "0", text: "+20-30% 伤害");
        var affix = new LegendaryAffixDefinition("legendary.x.1", "x", t1, t0);
        Assert.Equal("legendary.x.1", affix.Id);
        Assert.Equal("x", affix.ItemId);
        Assert.Same(t1, affix.T1);
        Assert.Same(t0, affix.T0);
        Assert.Equal(new[] { t0, t1 }, affix.Tiers);
        Assert.Equal("1", affix.ModifierId);
        Assert.Equal("0", affix.CorrodedModifierId);
        Assert.Equal("#% 伤害", affix.Template);
        Assert.Equal("+20-30% 伤害", affix.Text);
        Assert.False(affix.WordingChanged);
        Assert.True(new LegendaryAffixDefinition("legendary.x.1", "x", t1, CreateTier(tier: "0", modifierId: "0", template: "#% 伤害 / 额外 #% 伤害", text: "+20-30% 伤害\n额外 +5% 伤害")).WordingChanged);
        Assert.True(new LegendaryAffixDefinition("legendary.x.1", "x", CreateTier(text: "额外 +10% 伤害"), CreateTier(tier: "0", modifierId: "0", text: "+20% 伤害")).IsExtra);
        Assert.True(new LegendaryAffixDefinition("legendary.x.1", "x", t1, CreateTier(tier: "0", modifierId: "0", text: "额外 +10% 伤害")).IsExtra);
        Assert.False(affix.IsExtra);
        Assert.False(affix.MatchesModifierId("2"));
        Assert.False(affix.MatchesModifierId(null));
        Assert.Throws<ArgumentException>(() => new LegendaryAffixDefinition(" ", "x", t1, t0));
        Assert.Throws<ArgumentException>(() => new LegendaryAffixDefinition("legendary.x.1", "", t1, t0));
        Assert.Throws<ArgumentNullException>(() => new LegendaryAffixDefinition("legendary.x.1", "x", null!, t0));
        Assert.Throws<ArgumentNullException>(() => new LegendaryAffixDefinition("legendary.x.1", "x", t1, null!));
        Assert.Throws<ArgumentException>(() => new LegendaryAffixDefinition("legendary.x.1", "x", t0, t1)); // 普通档必须是 T1
        Assert.Throws<ArgumentException>(() => new LegendaryAffixDefinition("legendary.x.1", "x", t1, t1)); // 侵蚀档必须是 T0
        Assert.Throws<ArgumentException>(() => new LegendaryAffixDefinition("legendary.x.1", "x", t0, t0));

        // 条目：真实词缀或占位文本
        var affixEntry = new LegendaryEquipmentEntry(affix);
        Assert.False(affixEntry.IsPlaceholder);
        Assert.Same(affix, affixEntry.Affix);
        Assert.Null(affixEntry.Placeholder);
        Assert.Equal(affix.ToString(), affixEntry.ToString());
        var placeholderEntry = new LegendaryEquipmentEntry("<随机一条属性词缀>");
        Assert.True(placeholderEntry.IsPlaceholder);
        Assert.Null(placeholderEntry.Affix);
        Assert.Equal("<随机一条属性词缀>", placeholderEntry.Placeholder);
        Assert.Equal("<随机一条属性词缀>", placeholderEntry.ToString());
        Assert.Throws<ArgumentNullException>(() => new LegendaryEquipmentEntry((LegendaryAffixDefinition)null!));
        Assert.Throws<ArgumentException>(() => new LegendaryEquipmentEntry(" "));
        Assert.Throws<ArgumentException>(() => new LegendaryEquipmentEntry(string.Empty));

        // 传奇装备
        var item = new LegendaryEquipmentDefinition(
            "x", "测试装备", "Test_Item", "dagger", "匕首", EquipmentCategory.OneHand, 30, "icon", "https://tlidb.com/cn/Dagger#传奇装备",
            new LegendaryEquipmentEntry[] { affixEntry, placeholderEntry });
        Assert.Equal("x", item.Id);
        Assert.Equal("测试装备", item.Name);
        Assert.Equal("Test_Item", item.Slug);
        Assert.Equal("dagger", item.TypeId);
        Assert.Equal("匕首", item.TypeName);
        Assert.Equal(EquipmentCategory.OneHand, item.Category);
        Assert.Equal("单手", item.CategoryName);
        Assert.Equal(30, item.RequiredLevel);
        Assert.Equal("需求等级 30", item.RequiredLevelText);
        Assert.Equal(new[] { affixEntry, placeholderEntry }, item.Entries);
        Assert.Equal(new[] { affix }, item.Affixes);
        Assert.Equal(new[] { "<随机一条属性词缀>" }, item.Placeholders);
        Assert.Equal(1, item.AffixCount);
        Assert.Equal(1, item.PlaceholderCount);
        Assert.Equal("测试装备（匕首 · Lv.30）", item.ToString());

        // typeName 为空时退回 typeId
        var fallback = new LegendaryEquipmentDefinition("x", "测试装备", null!, "dagger", "", EquipmentCategory.OneHand, 0, null!, null!, new[] { affixEntry });
        Assert.Equal("dagger", fallback.TypeName);
        Assert.Equal(string.Empty, fallback.Slug);
        Assert.Equal(string.Empty, fallback.IconUrl);
        Assert.Equal(string.Empty, fallback.SourceUrl);

        LegendaryEquipmentEntry OtherAffix() => new(new LegendaryAffixDefinition("legendary.y.1", "y", t1, t0));
        Assert.Throws<ArgumentException>(() => new LegendaryEquipmentDefinition(" ", "n", "s", "dagger", "匕首", EquipmentCategory.OneHand, 0, "", "", new[] { affixEntry }));
        Assert.Throws<ArgumentException>(() => new LegendaryEquipmentDefinition("x", " ", "s", "dagger", "匕首", EquipmentCategory.OneHand, 0, "", "", new[] { affixEntry }));
        Assert.Throws<ArgumentException>(() => new LegendaryEquipmentDefinition("x", "n", "s", "", "匕首", EquipmentCategory.OneHand, 0, "", "", new[] { affixEntry }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LegendaryEquipmentDefinition("x", "n", "s", "dagger", "匕首", EquipmentCategory.OneHand, -1, "", "", new[] { affixEntry }));
        Assert.Throws<ArgumentException>(() => new LegendaryEquipmentDefinition("x", "n", "s", "dagger", "匕首", EquipmentCategory.OneHand, 0, "", "", Array.Empty<LegendaryEquipmentEntry>()));
        Assert.Throws<ArgumentException>(() => new LegendaryEquipmentDefinition("x", "n", "s", "dagger", "匕首", EquipmentCategory.OneHand, 0, "", "", new LegendaryEquipmentEntry[] { null! }));
        Assert.Throws<ArgumentException>(() => new LegendaryEquipmentDefinition("x", "n", "s", "dagger", "匕首", EquipmentCategory.OneHand, 0, "", "", new[] { OtherAffix() }));
    }

    // ---------- JSON 校验 ----------

    private const string MinimalValidJson = """
    {
      "source": "https://tlidb.com/cn/ 测试",
      "fetchedAt": "2026-12-27",
      "note": "测试",
      "items": [
        {
          "id": "imploration-dagger", "name": "求告匕首", "slug": "Imploration_Dagger",
          "typeId": "dagger", "typeName": "匕首", "category": "单手", "requiredLevel": 30,
          "iconUrl": "https://cdn.tlidb.com/icon.webp", "sourceUrl": "https://tlidb.com/cn/Dagger#传奇装备",
          "entries": [
            { "placeholder": "<随机一条属性词缀>" },
            { "id": "legendary.imploration-dagger.51280411",
              "t1": { "modifierId": "51280411", "template": "#% 该装备物理伤害", "text": "+(90-100)% 该装备物理伤害",
                      "ranges": [ { "min": 90, "max": 100, "percent": true } ] },
              "t0": { "modifierId": "51280410", "template": "#% 该装备物理伤害", "text": "+(110-150)% 该装备物理伤害",
                      "ranges": [ { "min": 110, "max": 150, "percent": true } ] } }
          ]
        }
      ]
    }
    """;

    [Fact]
    public void FromJson_ParsesMinimalValidPayload()
    {
        LegendaryEquipmentDatabase db = LegendaryEquipmentDatabase.FromJson(MinimalValidJson);
        Assert.Equal(1, db.Count);
        Assert.Equal(1, db.TypeCount);
        Assert.Equal(1, db.AffixCount);
        Assert.Equal(1, db.PlaceholderCount);
        Assert.Equal("测试", db.Note);
        Assert.Equal("https://tlidb.com/cn/ 测试", db.Source);
        Assert.Equal("2026-12-27", db.FetchedAt);

        LegendaryEquipmentDefinition item = db.Find("imploration-dagger")!;
        Assert.Equal("求告匕首", item.Name);
        Assert.Equal("Imploration_Dagger", item.Slug);
        Assert.Equal("dagger", item.TypeId);
        Assert.Equal("匕首", item.TypeName);
        Assert.Equal(EquipmentCategory.OneHand, item.Category);
        Assert.Equal(30, item.RequiredLevel);
        Assert.Equal("https://cdn.tlidb.com/icon.webp", item.IconUrl);
        Assert.Equal("https://tlidb.com/cn/Dagger#传奇装备", item.SourceUrl);
        Assert.Equal(2, item.Entries.Count);
        Assert.True(item.Entries[0].IsPlaceholder);
        Assert.Equal("<随机一条属性词缀>", item.Entries[0].Placeholder);

        LegendaryAffixDefinition affix = Assert.Single(item.Affixes);
        Assert.Equal("legendary.imploration-dagger.51280411", affix.Id);
        Assert.Equal("imploration-dagger", affix.ItemId);
        Assert.Equal("51280411", affix.T1.ModifierId);
        Assert.Equal("+(90-100)% 该装备物理伤害", affix.T1.Text);
        Assert.Equal("51280410", affix.T0.ModifierId);
        Assert.Equal("+(110-150)% 该装备物理伤害", affix.T0.Text);
        Assert.Equal(90, affix.T1.Ranges[0].Min);
        Assert.Equal(150, affix.T0.Ranges[0].Max);
        Assert.True(affix.T0.Ranges[0].Percent);
        Assert.False(affix.WordingChanged);
        Assert.False(affix.IsExtra);
        Assert.Same(affix, db.FindAffixByModifierId("51280410"));
        Assert.Same(affix, db.FindAffixByModifierId("51280411"));
    }

    [Theory]
    [InlineData("{}", "缺少 items")]
    [InlineData("""{ "items": [] }""", "缺少 items")]
    [InlineData("""{ "items": [ { "name": "求告匕首", "typeId": "dagger", "category": "单手", "requiredLevel": 30, "entries": [ { "placeholder": "<随机一条属性词缀>" } ] } ] }""", "装备缺少 id")]
    [InlineData("""{ "items": [ { "id": "x", "typeId": "dagger", "category": "单手", "requiredLevel": 30, "entries": [ { "placeholder": "<随机一条属性词缀>" } ] } ] }""", "缺少名称")]
    [InlineData("""{ "items": [ { "id": "x", "name": "求告匕首", "category": "单手", "requiredLevel": 30, "entries": [ { "placeholder": "<随机一条属性词缀>" } ] } ] }""", "缺少装备类型 id")]
    [InlineData("""{ "items": [ { "id": "x", "name": "求告匕首", "typeId": "dagger", "category": "武器", "requiredLevel": 30, "entries": [ { "placeholder": "<随机一条属性词缀>" } ] } ] }""", "未知")]
    [InlineData("""{ "items": [ { "id": "x", "name": "求告匕首", "typeId": "dagger", "category": "单手", "requiredLevel": -1, "entries": [ { "placeholder": "<随机一条属性词缀>" } ] } ] }""", "需求等级")]
    [InlineData("""{ "items": [ { "id": "x", "name": "求告匕首", "typeId": "dagger", "category": "单手", "requiredLevel": 30 } ] }""", "缺少词缀条目")]
    [InlineData("""{ "items": [ { "id": "x", "name": "求告匕首", "typeId": "dagger", "category": "单手", "requiredLevel": 30, "entries": [] } ] }""", "缺少词缀条目")]
    [InlineData("""{ "items": [ { "id": "x", "name": "求告匕首", "typeId": "dagger", "category": "单手", "requiredLevel": 30, "entries": [ { "t1": {}, "t0": {} } ] } ] }""", "词缀条目缺少 id")]
    public void FromJson_RejectsInvalidItem(string json, string expectedMessage)
    {
        InvalidDataException ex = Assert.Throws<InvalidDataException>(() => LegendaryEquipmentDatabase.FromJson(json));
        Assert.Contains(expectedMessage, ex.Message);
    }

    [Theory]
    [InlineData("""{ "id": "legendary.x.1", "t1": { "modifierId": "1", "template": "#", "text": "t" } }""", "缺少 t0（侵蚀档）")]
    [InlineData("""{ "id": "legendary.x.1", "t0": { "modifierId": "0", "template": "#", "text": "t" } }""", "缺少 t1（普通档）")]
    [InlineData("""{ "id": "legendary.x.1", "t1": { "template": "#", "text": "t" }, "t0": { "modifierId": "0", "template": "#", "text": "t" } }""", "缺少 modifierId")]
    [InlineData("""{ "id": "legendary.x.1", "t1": { "modifierId": "1", "text": "t" }, "t0": { "modifierId": "0", "template": "#", "text": "t" } }""", "缺少文本模板")]
    [InlineData("""{ "id": "legendary.x.1", "t1": { "modifierId": "1", "template": "#" }, "t0": { "modifierId": "0", "template": "#", "text": "t" } }""", "缺少文本")]
    [InlineData("""{ "id": "legendary.x.1", "t1": { "modifierId": "1", "template": "#", "text": "t" }, "t0": { "template": "#", "text": "t" } }""", "缺少 modifierId")]
    [InlineData("""{ "id": "legendary.x.1", "t1": { "modifierId": "1", "template": "#", "text": "t" }, "t0": { "modifierId": "0", "template": "#" } }""", "缺少文本")]
    [InlineData("""{ "id": "legendary.x.1", "t1": { "modifierId": "1", "template": "#", "text": "t", "ranges": [ { "min": 10, "max": 5, "percent": false } ] }, "t0": { "modifierId": "0", "template": "#", "text": "t" } }""", "数值区间不合法")]
    [InlineData("""{ "id": "legendary.x.1", "t1": { "modifierId": "1", "template": "#", "text": "t" }, "t0": { "modifierId": "0", "template": "#", "text": "t", "ranges": [ { "min": 5, "percent": false } ] } }""", "数值区间不合法")]
    public void FromJson_RejectsInvalidAffix(string entryJson, string expectedMessage)
    {
        string json = $$"""
        { "items": [ { "id": "x", "name": "测试装备", "slug": "X", "typeId": "dagger", "typeName": "匕首", "category": "单手", "requiredLevel": 30,
            "entries": [ {{entryJson}} ] } ] }
        """;
        InvalidDataException ex = Assert.Throws<InvalidDataException>(() => LegendaryEquipmentDatabase.FromJson(json));
        Assert.Contains(expectedMessage, ex.Message);
    }

    [Fact]
    public void FromJson_RejectsDuplicateIdsAndModifierIds()
    {
        const string affixA = """{ "id": "legendary.x.1", "t1": { "modifierId": "1", "template": "#", "text": "t" }, "t0": { "modifierId": "0", "template": "#", "text": "t" } }""";
        const string affixB = """{ "id": "legendary.x.2", "t1": { "modifierId": "2", "template": "#", "text": "t" }, "t0": { "modifierId": "3", "template": "#", "text": "t" } }""";
        string Item(string entries) => $$"""{ "id": "x", "name": "测试装备", "slug": "X", "typeId": "dagger", "typeName": "匕首", "category": "单手", "requiredLevel": 30, "entries": [ {{entries}} ] }""";

        // 词缀 id 重复
        string duplicateAffixId = $$"""{ "items": [ {{Item(affixA + ", " + affixA)}} ] }""";
        Assert.Contains("传奇装备词缀 id 重复", Assert.Throws<ArgumentException>(() => LegendaryEquipmentDatabase.FromJson(duplicateAffixId)).Message);

        // modifierId 重复：T1 与 T1、T1 与另一条的 T0、T0 与 T0
        string duplicateT1 = $$"""{ "items": [ {{Item(affixA + """, { "id": "legendary.x.2", "t1": { "modifierId": "1", "template": "#", "text": "t" }, "t0": { "modifierId": "2", "template": "#", "text": "t" } }""")}} ] }""";
        Assert.Contains("modifierId 重复", Assert.Throws<ArgumentException>(() => LegendaryEquipmentDatabase.FromJson(duplicateT1)).Message);

        string duplicateCrossTier = $$"""{ "items": [ {{Item(affixA + """, { "id": "legendary.x.2", "t1": { "modifierId": "2", "template": "#", "text": "t" }, "t0": { "modifierId": "1", "template": "#", "text": "t" } }""")}} ] }""";
        Assert.Contains("modifierId 重复", Assert.Throws<ArgumentException>(() => LegendaryEquipmentDatabase.FromJson(duplicateCrossTier)).Message);

        string duplicateT0 = $$"""{ "items": [ {{Item(affixA + """, { "id": "legendary.x.2", "t1": { "modifierId": "2", "template": "#", "text": "t" }, "t0": { "modifierId": "0", "template": "#", "text": "t" } }""")}} ] }""";
        Assert.Contains("modifierId 重复", Assert.Throws<ArgumentException>(() => LegendaryEquipmentDatabase.FromJson(duplicateT0)).Message);

        // 不同装备之间 modifierId 也不得重复
        string duplicateAcrossItems = $$"""{ "items": [ {{Item(affixA)}}, { "id": "y", "name": "另一件", "slug": "Y", "typeId": "dagger", "typeName": "匕首", "category": "单手", "requiredLevel": 30, "entries": [ {{affixB}}, { "id": "legendary.y.9", "t1": { "modifierId": "9", "template": "#", "text": "t" }, "t0": { "modifierId": "0", "template": "#", "text": "t" } } ] } ] }""";
        Assert.Contains("modifierId 重复", Assert.Throws<ArgumentException>(() => LegendaryEquipmentDatabase.FromJson(duplicateAcrossItems)).Message);

        // 装备 id 重复
        string duplicateItemId = $$"""{ "items": [ {{Item(affixA)}}, { "id": "x", "name": "另一件", "slug": "Y", "typeId": "dagger", "typeName": "匕首", "category": "单手", "requiredLevel": 30, "entries": [ {{affixB}} ] } ] }""";
        Assert.Contains("传奇装备 id 重复", Assert.Throws<ArgumentException>(() => LegendaryEquipmentDatabase.FromJson(duplicateItemId)).Message);
    }

    [Fact]
    public void FromJson_ParsesChoiceOptions_AndSharesIdenticalChoices()
    {
        const string choice = """{ "id": "legendary.x.9001", "t1": { "modifierId": "9001", "template": "攻击附加 # - # 点物理伤害", "text": "攻击附加 (5-7) - (7-9) 点物理伤害", "ranges": [ { "min": 5, "max": 7, "percent": false }, { "min": 7, "max": 9, "percent": false } ] }, "t0": { "modifierId": "9000", "template": "攻击附加 # - # 点物理伤害", "text": "攻击附加 (11-13) - (13-15) 点物理伤害", "ranges": [ { "min": 11, "max": 13, "percent": false }, { "min": 13, "max": 15, "percent": false } ] } }""";
        string json = $$"""
        { "items": [ { "id": "x", "name": "测试装备", "slug": "X", "typeId": "dagger", "typeName": "匕首", "category": "单手", "requiredLevel": 12,
            "entries": [
              { "placeholder": "<随机一条攻击或法术物理点伤>" },
              { "placeholder": "<随机一条攻击或法术物理点伤>", "choices": [ {{choice}} ] },
              { "placeholder": "<随机一条攻击或法术物理点伤>", "choices": [ {{choice}} ] }
            ] } ] }
        """;

        LegendaryEquipmentDatabase db = LegendaryEquipmentDatabase.FromJson(json);
        LegendaryEquipmentDefinition item = db.Find("x")!;
        Assert.Equal(3, item.PlaceholderCount);
        Assert.Equal(0, item.AffixCount);
        Assert.Equal(1, item.ChoiceAffixCount);
        Assert.Equal(1, db.ChoiceAffixCount);
        Assert.Equal(0, db.AffixCount);
        Assert.Equal(3, db.PlaceholderCount); // 占位文本行数计入所有占位文本行（含无候选的纯占位行）

        // 第 1 行无候选（纯占位文本），第 2 / 3 行共享同一条候选定义（相同 id 且内容一致 → 复用同一实例）
        Assert.False(item.Entries[0].HasChoiceOptions);
        Assert.Empty(item.Entries[0].ChoiceOptions);
        Assert.True(item.Entries[0].IsPlaceholder);
        Assert.True(item.Entries[1].HasChoiceOptions);
        Assert.True(item.Entries[1].IsPlaceholder);
        Assert.Equal("<随机一条攻击或法术物理点伤>", item.Entries[1].Placeholder);
        LegendaryAffixDefinition choiceDef = Assert.Single(item.Entries[1].ChoiceOptions);
        Assert.Same(choiceDef, item.Entries[2].ChoiceOptions[0]);
        Assert.Same(choiceDef, Assert.Single(item.ChoiceAffixes));
        Assert.Same(choiceDef, Assert.Single(db.AllChoiceAffixes));
        Assert.Same(choiceDef, db.FindAffix("legendary.x.9001"));
        Assert.Same(choiceDef, db.FindAffixByModifierId("9001"));
        Assert.Same(choiceDef, db.FindAffixByModifierId("9000"));
        Assert.Equal("x", choiceDef.ItemId);
        Assert.Equal("9001", choiceDef.T1.ModifierId);
        Assert.Equal("9000", choiceDef.T0.ModifierId);
        Assert.Equal(5, choiceDef.T1.Ranges[0].Min);
        Assert.Equal(9, choiceDef.T1.Ranges[1].Max);
        Assert.Equal(15, choiceDef.T0.Ranges[1].Max);
    }

    [Theory]
    [InlineData("""{ "placeholder": "<随机一条属性词缀>", "choices": [ { "t1": { "modifierId": "1", "template": "#", "text": "t" }, "t0": { "modifierId": "0", "template": "#", "text": "t" } } ] }""", "候选词缀缺少 id")]
    [InlineData("""{ "placeholder": "<随机一条属性词缀>", "choices": [ { "id": "legendary.x.1", "t1": { "modifierId": "1", "template": "#", "text": "t" } } ] }""", "缺少 choices.t0（侵蚀档）")]
    [InlineData("""{ "placeholder": "<随机一条属性词缀>", "choices": [ { "id": "legendary.x.1", "t0": { "modifierId": "0", "template": "#", "text": "t" } } ] }""", "缺少 choices.t1（普通档）")]
    [InlineData("""{ "placeholder": "<随机一条属性词缀>", "choices": [ { "id": "legendary.x.1", "t1": { "template": "#", "text": "t" }, "t0": { "modifierId": "0", "template": "#", "text": "t" } } ] }""", "choices.t1（普通档）")]
    [InlineData("""{ "placeholder": "<随机一条属性词缀>", "choices": [ { "id": "legendary.x.1", "t1": { "modifierId": "1", "template": "#", "text": "t" }, "t0": { "template": "#", "text": "t" } } ] }""", "choices.t0（侵蚀档）")]
    [InlineData("""{ "placeholder": "<随机一条属性词缀>", "choices": [ { "id": "legendary.x.1", "t1": { "modifierId": "1", "template": "#", "text": "t", "ranges": [ { "min": 10, "max": 5, "percent": false } ] }, "t0": { "modifierId": "0", "template": "#", "text": "t" } } ] }""", "数值区间不合法")]
    public void FromJson_RejectsInvalidChoice(string entryJson, string expectedMessage)
    {
        string json = $$"""
        { "items": [ { "id": "x", "name": "测试装备", "slug": "X", "typeId": "dagger", "typeName": "匕首", "category": "单手", "requiredLevel": 30,
            "entries": [ {{entryJson}} ] } ] }
        """;
        InvalidDataException ex = Assert.Throws<InvalidDataException>(() => LegendaryEquipmentDatabase.FromJson(json));
        Assert.Contains(expectedMessage, ex.Message);
    }

    [Fact]
    public void FromJson_RejectsConflictingChoiceDefinitions_AndModifierIdCollisions()
    {
        string Item(string entries) => $$"""{ "items": [ { "id": "x", "name": "测试装备", "slug": "X", "typeId": "dagger", "typeName": "匕首", "category": "单手", "requiredLevel": 30, "entries": [ {{entries}} ] } ] }""";
        const string choiceA = """{ "id": "legendary.x.9001", "t1": { "modifierId": "9001", "template": "#", "text": "t" }, "t0": { "modifierId": "9000", "template": "#", "text": "t" } }""";

        // 相同候选 id 在同一装备的占位行 / 候选池中重复出现但内容不一致 → 拒绝
        string conflictText = choiceA.Replace("\"text\": \"t\"", "\"text\": \"t2\"", StringComparison.Ordinal);
        string conflicting = Item($$"""{ "placeholder": "<随机一条属性词缀>", "choices": [ {{choiceA}} ] }, { "placeholder": "<随机一条属性词缀>", "choices": [ {{conflictText}} ] }""");
        Assert.Contains("重复定义且内容不一致", Assert.Throws<InvalidDataException>(() => LegendaryEquipmentDatabase.FromJson(conflicting)).Message);

        // 候选词缀与固定词缀 modifierId 冲突
        string fixedAffix = """{ "id": "legendary.x.1", "t1": { "modifierId": "1", "template": "#", "text": "t" }, "t0": { "modifierId": "2", "template": "#", "text": "t" } }""";
        string collideT1 = """{ "id": "legendary.x.9001", "t1": { "modifierId": "1", "template": "#", "text": "t" }, "t0": { "modifierId": "9000", "template": "#", "text": "t" } }""";
        string collideT0 = """{ "id": "legendary.x.9001", "t1": { "modifierId": "9001", "template": "#", "text": "t" }, "t0": { "modifierId": "2", "template": "#", "text": "t" } }""";
        foreach (string choice in new[] { collideT1, collideT0 })
        {
            string json = Item($$"""{{fixedAffix}}, { "placeholder": "<随机一条属性词缀>", "choices": [ {{choice}} ] }""");
            Assert.Contains("modifierId 重复", Assert.Throws<ArgumentException>(() => LegendaryEquipmentDatabase.FromJson(json)).Message);
        }

        // 不同候选 id 之间 modifierId 冲突（同一 T1）
        string choiceB = """{ "id": "legendary.x.9002", "t1": { "modifierId": "9001", "template": "#", "text": "t" }, "t0": { "modifierId": "9100", "template": "#", "text": "t" } }""";
        string crossChoices = Item($$"""{ "placeholder": "<随机一条属性词缀>", "choices": [ {{choiceA}} ] }, { "placeholder": "<随机一条属性词缀>", "choices": [ {{choiceB}} ] }""");
        Assert.Contains("modifierId 重复", Assert.Throws<ArgumentException>(() => LegendaryEquipmentDatabase.FromJson(crossChoices)).Message);
    }
}
