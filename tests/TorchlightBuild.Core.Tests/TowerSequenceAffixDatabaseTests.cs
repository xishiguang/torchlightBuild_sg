using TorchlightBuild.Core.Equipment;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 武器高塔序列词缀库（tlidb 高塔序列页 TOWER_Sequence）：24 条序列（中阶 10 + 高阶 14）与 111 条序列词缀。
/// 校验数量 / 等阶、顺序、字段映射（模板 / 效果文本 / 适用武器）、查询、来源合法性与 JSON 校验。
/// </summary>
public class TowerSequenceAffixDatabaseTests
{
    private static readonly TowerSequenceAffixDatabase Db = TowerSequenceAffixDatabase.Default;
    private static readonly EquipmentDatabase EquipmentDb = EquipmentDatabase.Default;

    private static TowerSequenceAffixDefinition Affix(string modifierId) => Db.FindByModifierId(modifierId)!;

    // ---------- 数据完整性 ----------

    [Fact]
    public void Database_LoadsAllSequencesAndAffixes()
    {
        // 24 条序列（中阶 10 / 高阶 14）、111 条序列词缀（中阶 51 / 高阶 60）
        Assert.Equal(24, Db.Count);
        Assert.Equal(111, Db.AffixCount);
        Assert.Equal(111, Db.AllAffixes.Count);
        Assert.Equal(24, Db.Sequences.Select(s => s.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(111, Db.AllAffixes.Select(a => a.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(111, Db.AllAffixes.Select(a => a.ModifierId).Distinct(StringComparer.Ordinal).Count());

        Assert.Equal(10, Db.ByKind(TowerSequenceKind.Mid).Count);
        Assert.Equal(14, Db.ByKind(TowerSequenceKind.High).Count);
        Assert.Equal(51, Db.AllAffixes.Count(a => a.Kind == TowerSequenceKind.Mid));
        Assert.Equal(60, Db.AllAffixes.Count(a => a.Kind == TowerSequenceKind.High));

        Assert.StartsWith("https://tlidb.com/cn/", Db.Source);
        Assert.NotEmpty(Db.FetchedAt);
        Assert.NotEmpty(Db.Note);

        Assert.All(Db.Sequences, sequence =>
        {
            Assert.NotEmpty(sequence.Affixes);
            Assert.Equal(sequence.Affixes.Count, sequence.AffixCount);
            Assert.Equal(sequence.Kind.ChipCount(), sequence.Chips.Count);
            Assert.Equal(sequence.Kind.DisplayName(), sequence.KindName);
            Assert.Equal(string.Join("|", sequence.Chips), sequence.ChipText);
            Assert.Equal($"{sequence.Kind.Slug()}-{string.Join("-", sequence.Chips)}", sequence.Id);
            Assert.All(sequence.Affixes, affix =>
            {
                Assert.Equal(sequence.Kind, affix.Kind);
                Assert.Equal(sequence.Id, affix.SequenceId);
                Assert.Equal(sequence.Name, affix.SequenceName);
                Assert.Equal(sequence.Chips, affix.Chips);
                Assert.StartsWith($"tower-sequence.{sequence.Id}.", affix.Id);
                Assert.EndsWith("." + affix.ModifierId, affix.Id);
                Assert.NotEmpty(affix.Sources);
                Assert.NotEmpty(affix.Lines);
                Assert.NotEmpty(affix.Template);
            });
        });
    }

    [Fact]
    public void Sequences_AreOrderedMidThenHigh_InPageFirstAppearanceOrder()
    {
        Assert.Equal(
            new[]
            {
                // 中阶序列（3 枚芯片，基础研发）
                "mid-1-2-6", "mid-2-3-4", "mid-3-4-7", "mid-4-5-6", "mid-1-3-5",
                "mid-5-6-7", "mid-3-6-7", "mid-1-4-7", "mid-1-2-5", "mid-1-2-3",
                // 高阶序列（4 枚芯片，深度研发）
                "high-1-4-5-7", "high-1-1-1-5", "high-6-6-6-7", "high-2-2-2-3", "high-3-3-6-7",
                "high-4-4-5-6", "high-1-3-5-7", "high-4-5-5-7", "high-1-2-3-4", "high-2-2-2-4",
                "high-5-5-6-6", "high-2-3-5-6", "high-1-4-6-7", "high-2-5-6-7",
            },
            Db.Sequences.Select(s => s.Id));

        Assert.Equal(
            new[]
            {
                "中阶序列 1|2|6", "中阶序列 2|3|4", "中阶序列 3|4|7", "中阶序列 4|5|6", "中阶序列 1|3|5",
                "中阶序列 5|6|7", "中阶序列 3|6|7", "中阶序列 1|4|7", "中阶序列 1|2|5", "中阶序列 1|2|3",
                "高阶序列 1|4|5|7", "高阶序列 1|1|1|5", "高阶序列 6|6|6|7", "高阶序列 2|2|2|3", "高阶序列 3|3|6|7",
                "高阶序列 4|4|5|6", "高阶序列 1|3|5|7", "高阶序列 4|5|5|7", "高阶序列 1|2|3|4", "高阶序列 2|2|2|4",
                "高阶序列 5|5|6|6", "高阶序列 2|3|5|6", "高阶序列 1|4|6|7", "高阶序列 2|5|6|7",
            },
            Db.Sequences.Select(s => s.Name));

        // 每条序列的词缀数（与 tlidb 高塔序列表格一致）
        var expectedCounts = new (string Id, int Count)[]
        {
            ("mid-1-2-6", 7), ("mid-2-3-4", 5), ("mid-3-4-7", 5), ("mid-4-5-6", 5), ("mid-1-3-5", 4),
            ("mid-5-6-7", 5), ("mid-3-6-7", 6), ("mid-1-4-7", 6), ("mid-1-2-5", 5), ("mid-1-2-3", 3),
            ("high-1-4-5-7", 2), ("high-1-1-1-5", 7), ("high-6-6-6-7", 2), ("high-2-2-2-3", 4), ("high-3-3-6-7", 8),
            ("high-4-4-5-6", 9), ("high-1-3-5-7", 7), ("high-4-5-5-7", 3), ("high-1-2-3-4", 2), ("high-2-2-2-4", 5),
            ("high-5-5-6-6", 4), ("high-2-3-5-6", 4), ("high-1-4-6-7", 2), ("high-2-5-6-7", 1),
        };
        Assert.Equal(expectedCounts.Length, Db.Count);
        foreach ((string id, int count) in expectedCounts)
        {
            Assert.NotNull(Db.Find(id));
            Assert.Equal(count, Db.Find(id)!.AffixCount);
        }

        // AllAffixes 顺序 = 序列顺序拼接
        Assert.Equal(
            Db.Sequences.SelectMany(s => s.Affixes.Select(a => a.Id)),
            Db.AllAffixes.Select(a => a.Id));
        Assert.Equal("tower-sequence.mid-1-2-6.160401001", Db.AllAffixes[0].Id);
        Assert.Equal("tower-sequence.high-2-5-6-7.160587080", Db.AllAffixes[^1].Id);
    }

    // ---------- 字段映射 ----------

    [Fact]
    public void Affix_MapsFields_SpotCheck()
    {
        // 中阶序列 1|2|6 · 单手武器组：额外 +8% 主手武器伤害
        TowerSequenceAffixDefinition claw = Affix("160401001");
        Assert.Equal("tower-sequence.mid-1-2-6.160401001", claw.Id);
        Assert.Equal("160401001", claw.ModifierId);
        Assert.Equal(TowerSequenceKind.Mid, claw.Kind);
        Assert.Equal("中阶序列", claw.KindName);
        Assert.Equal(new[] { 1, 2, 6 }, claw.Chips);
        Assert.Equal("1|2|6", claw.ChipText);
        Assert.Equal("mid-1-2-6", claw.SequenceId);
        Assert.Equal("中阶序列 1|2|6", claw.SequenceName);
        Assert.Equal("额外 #% 主手武器伤害", claw.Template);
        Assert.Equal("额外 +8% 主手武器伤害", claw.Text);
        Assert.Equal(new[] { "额外 +8% 主手武器伤害" }, claw.Lines);
        Assert.Equal(new[] { "爪", "手杖", "单手锤", "单手剑", "单手斧", "匕首", "手枪" }, claw.Sources);
        Assert.Equal("爪 / 手杖 / 单手锤 / 单手剑 / 单手斧 / 匕首 / 手枪", claw.SourceText);
        Assert.Equal(7, claw.WeaponCount);
        Assert.True(claw.IsExtra);
        Assert.True(claw.AppliesTo("爪"));
        Assert.False(claw.AppliesTo("法杖"));
        Assert.False(claw.AppliesTo(string.Empty));
        Assert.Equal("中阶序列 1|2|6 · 额外 #% 主手武器伤害", claw.ToString());

        // 同一序列在不同武器类型上效果不同：法杖「额外 +8% 法术伤害」、盾牌「+8% 元素抗性」
        Assert.Equal("额外 +8% 法术伤害", Affix("160421032").Text);
        Assert.Equal(new[] { "法杖" }, Affix("160421032").Sources);
        Assert.Equal("+8% 元素抗性", Affix("160461080").Text);
        Assert.Equal(new[] { "力量盾牌", "敏捷盾牌", "智慧盾牌" }, Affix("160461080").Sources);
        Assert.False(Affix("160461080").IsExtra);

        // 高阶序列 4|4|5|6 · 法杖：多行效果（<br/> → \n；模板多行用 / 连接）
        TowerSequenceAffixDefinition multi = Affix("160546032");
        Assert.Equal(TowerSequenceKind.High, multi.Kind);
        Assert.Equal("高阶序列 4|4|5|6", multi.SequenceName);
        Assert.Equal(new[] { 4, 4, 5, 6 }, multi.Chips);
        Assert.Equal("额外 #% 伤害 / 额外 #% 施法速度", multi.Template);
        Assert.Equal("额外 +35% 伤害\n额外 -10% 施法速度", multi.Text);
        Assert.Equal(new[] { "额外 +35% 伤害", "额外 -10% 施法速度" }, multi.Lines);
        Assert.Equal(new[] { "法杖" }, multi.Sources);
        Assert.True(multi.IsExtra);

        // 纯文本词条（没有数值项）：高阶序列 3|3|6|7 · 盾牌「免疫控制类状态」
        TowerSequenceAffixDefinition immune = Affix("160583080");
        Assert.Equal("免疫控制类状态", immune.Template);
        Assert.Equal("免疫控制类状态", immune.Text);
        Assert.False(immune.IsExtra);
        Assert.Equal(new[] { "力量盾牌", "敏捷盾牌", "智慧盾牌" }, immune.Sources);

        // 数值项：「每 10 点敏捷，攻击附加 1 - 3 点闪电伤害」→ 模板把每个数值替换为 #
        TowerSequenceAffixDefinition dex = Affix("160502001");
        Assert.Equal("每 # 点敏捷，攻击附加 # - # 点闪电伤害", dex.Template);
        Assert.Equal("每 10 点敏捷，攻击附加 1 - 3 点闪电伤害", dex.Text);
        Assert.Equal("至少有 # 点智慧时，法术附加 # - # 点冰冷伤害", Affix("160543032").Template);
        Assert.Equal("至少有 800 点智慧时，法术附加 200 - 220 点冰冷伤害", Affix("160543032").Text);

        // 页面里「0 %距离」的写法保留（text-mod 后带空格的 % 不进模板的 % 捕获）
        TowerSequenceAffixDefinition proj = Affix("160535009");
        Assert.Equal(
            "投射物达到最大飞行距离后，会返回自身并再飞行 0 %距离，且可以再次击中路径上的敌人\n额外 -20% 投射物伤害",
            proj.Text);
        Assert.Equal(
            "投射物达到最大飞行距离后，会返回自身并再飞行 # %距离，且可以再次击中路径上的敌人 / 额外 #% 投射物伤害",
            proj.Template);
        Assert.Equal(2, proj.Lines.Count);

        // 三行效果：高阶序列 2|3|5|6 · 法杖
        TowerSequenceAffixDefinition three = Affix("160548032");
        Assert.Equal("-1 坚韧祝福层数上限\n+1 聚能祝福层数上限\n+1 灵动祝福层数上限", three.Text);
        Assert.Equal("# 坚韧祝福层数上限 / # 聚能祝福层数上限 / # 灵动祝福层数上限", three.Template);
        Assert.Equal(3, three.Lines.Count);
    }

    [Fact]
    public void Affixes_TextStats()
    {
        // 33 条多行效果、86 种文本模板、29 条带「额外」词条写法（额外 +N / 额外 N%）
        Assert.Equal(33, Db.AllAffixes.Count(a => a.Lines.Count > 1));
        Assert.Equal(86, Db.AllAffixes.Select(a => a.Template).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(29, Db.AllAffixes.Count(a => a.IsExtra));
        Assert.Equal(31, Db.AllAffixes.Count(a => a.Text.Contains("额外", StringComparison.Ordinal)));

        Assert.All(Db.AllAffixes, affix =>
        {
            Assert.DoesNotContain("<", affix.Text);
            Assert.DoesNotContain(">", affix.Text);
            Assert.DoesNotContain("\u2013", affix.Text); // 短横线统一为 ASCII -
            Assert.Equal(affix.Lines.Count, affix.Text.Split('\n').Length);
        });

        // 「额外造成 1 层」这类普通用法不算额外词条：如 高阶序列 2|2|2|4 · 灵杖「召唤物可以施加 1 个额外诅咒」
        TowerSequenceAffixDefinition curse = Affix("160573033");
        Assert.Contains("额外诅咒", curse.Text);
        Assert.False(curse.IsExtra);
    }

    [Fact]
    public void Sources_AreKnownWeaponEquipmentTypes()
    {
        // 22 种适用武器类型（单手 10 + 双手 9 + 盾牌 3），全部是装备物品库里的装备类型名
        var expected = new HashSet<string>(StringComparer.Ordinal)
        {
            "爪", "匕首", "单手剑", "单手锤", "单手斧", "法杖", "灵杖", "魔杖", "手杖", "手枪",
            "双手剑", "双手锤", "双手斧", "锡杖", "武杖", "弓", "弩", "火枪", "火炮",
            "力量盾牌", "敏捷盾牌", "智慧盾牌",
        };

        var allSources = new HashSet<string>(StringComparer.Ordinal);
        foreach (TowerSequenceAffixDefinition affix in Db.AllAffixes)
        {
            foreach (string source in affix.Sources)
            {
                allSources.Add(source);
                EquipmentDefinition? equipment = EquipmentDb.FindByName(source);
                Assert.NotNull(equipment);
                Assert.Contains(equipment!.Category, new[] { EquipmentCategory.OneHand, EquipmentCategory.TwoHand, EquipmentCategory.Shield });
            }
        }

        Assert.Equal(expected, allSources);
        Assert.Equal(22, allSources.Count);

        // 每种武器类型适用的序列词缀数（单手 / 双手各 19 条，法杖 / 锡杖 / 魔杖 / 灵杖 18 条，盾牌 17 条）
        Assert.Equal(19, Db.AffixesFor("爪").Count);
        Assert.Equal(19, Db.AffixesFor("双手剑").Count);
        Assert.Equal(18, Db.AffixesFor("法杖").Count);
        Assert.Equal(18, Db.AffixesFor("锡杖").Count);
        Assert.Equal(18, Db.AffixesFor("魔杖").Count);
        Assert.Equal(18, Db.AffixesFor("灵杖").Count);
        Assert.Equal(17, Db.AffixesFor("力量盾牌").Count);
        Assert.Equal(17, Db.AffixesFor("敏捷盾牌").Count);
        Assert.Equal(17, Db.AffixesFor("智慧盾牌").Count);
        Assert.Equal(408, Db.AllAffixes.Sum(a => a.WeaponCount));
        Assert.All(Db.AffixesFor("法杖"), a => Assert.True(a.AppliesTo("法杖")));
    }

    // ---------- 查询与枚举 ----------

    [Fact]
    public void Queries_Find_FindAffix_FindByModifierId_ByKind_AffixesFor()
    {
        TowerSequenceDefinition sequence = Db.Find("mid-1-2-6")!;
        Assert.Equal("中阶序列 1|2|6", sequence.Name);
        Assert.Equal(TowerSequenceKind.Mid, sequence.Kind);
        Assert.Equal(new[] { 1, 2, 6 }, sequence.Chips);
        Assert.Equal(7, sequence.AffixCount);
        Assert.Equal("中阶序列 1|2|6", sequence.ToString());

        Assert.Null(Db.Find("mid-1-2-6-9"));
        Assert.Null(Db.Find(string.Empty));

        TowerSequenceAffixDefinition affix = Db.FindAffix("tower-sequence.mid-1-2-6.160401001")!;
        Assert.Same(sequence.Affixes[0], affix);
        Assert.Same(affix, Db.FindByModifierId("160401001"));
        Assert.Null(Db.FindAffix("tower-sequence.mid-1-2-6.nope"));
        Assert.Null(Db.FindAffix(string.Empty));
        Assert.Null(Db.FindByModifierId("nope"));
        Assert.Null(Db.FindByModifierId(string.Empty));

        Assert.Equal(10, Db.ByKind(TowerSequenceKind.Mid).Count);
        Assert.Equal(14, Db.ByKind(TowerSequenceKind.High).Count);
        Assert.All(Db.ByKind(TowerSequenceKind.Mid), s => Assert.Equal(3, s.Chips.Count));
        Assert.All(Db.ByKind(TowerSequenceKind.High), s => Assert.Equal(4, s.Chips.Count));

        Assert.Empty(Db.AffixesFor("不存在"));
        Assert.Empty(Db.AffixesFor(string.Empty));
        Assert.Equal(Db.AllAffixes.Where(a => a.AppliesTo("法杖")).Select(a => a.Id), Db.AffixesFor("法杖").Select(a => a.Id));
    }

    [Fact]
    public void TowerSequenceKinds_DisplayNamesSlugAndParse()
    {
        Assert.Equal(new[] { TowerSequenceKind.Mid, TowerSequenceKind.High }, TowerSequenceKinds.All);
        Assert.Equal("中阶序列", TowerSequenceKind.Mid.DisplayName());
        Assert.Equal("高阶序列", TowerSequenceKind.High.DisplayName());
        Assert.Equal("mid", TowerSequenceKind.Mid.Slug());
        Assert.Equal("high", TowerSequenceKind.High.Slug());
        Assert.Equal(3, TowerSequenceKind.Mid.ChipCount());
        Assert.Equal(4, TowerSequenceKind.High.ChipCount());

        Assert.True(TowerSequenceKinds.TryParse(" 中阶序列 ", out TowerSequenceKind mid));
        Assert.Equal(TowerSequenceKind.Mid, mid);
        Assert.True(TowerSequenceKinds.TryParse("高阶序列", out TowerSequenceKind high));
        Assert.Equal(TowerSequenceKind.High, high);
        Assert.False(TowerSequenceKinds.TryParse("至臻序列", out _));
        Assert.False(TowerSequenceKinds.TryParse(null, out _));
        Assert.False(TowerSequenceKinds.TryParse(string.Empty, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => ((TowerSequenceKind)99).DisplayName());
        Assert.Throws<ArgumentOutOfRangeException>(() => ((TowerSequenceKind)99).Slug());
        Assert.Throws<ArgumentOutOfRangeException>(() => ((TowerSequenceKind)99).ChipCount());
    }

    // ---------- 模型校验 ----------

    [Fact]
    public void Model_ValidatesArguments()
    {
        TowerSequenceAffixDefinition Create(
            string id = "tower-sequence.mid-1-2-6.1", string modifierId = "1", TowerSequenceKind kind = TowerSequenceKind.Mid,
            int[]? chips = null, string sequenceId = "mid-1-2-6", string sequenceName = "中阶序列 1|2|6",
            string template = "#% 伤害", string text = "+8% 伤害", string[]? sources = null)
            => new(id, modifierId, kind, chips ?? new[] { 1, 2, 6 }, sequenceId, sequenceName, template, text, sources ?? new[] { "法杖" });

        Assert.Equal("tower-sequence.mid-1-2-6.1", Create().Id);
        Assert.Equal("中阶序列 1|2|6 · #% 伤害", Create().ToString());

        Assert.Throws<ArgumentException>(() => Create(id: " "));
        Assert.Throws<ArgumentException>(() => Create(modifierId: ""));
        Assert.Throws<ArgumentException>(() => Create(chips: new[] { 1, 2 }));          // 中阶需要 3 枚
        Assert.Throws<ArgumentException>(() => Create(chips: new[] { 1, 2, 0 }));       // 芯片颜色必须为正
        Assert.Throws<ArgumentException>(() => Create(sequenceId: ""));
        Assert.Throws<ArgumentException>(() => Create(sequenceName: ""));
        Assert.Throws<ArgumentException>(() => Create(template: " "));
        Assert.Throws<ArgumentException>(() => Create(text: " "));
        Assert.Throws<ArgumentException>(() => Create(sources: Array.Empty<string>()));
        Assert.Throws<ArgumentException>(() => Create(sources: new[] { "法杖", " " }));

        // 高阶需要 4 枚芯片
        Assert.Equal(new[] { 4, 4, 5, 6 }, Create(kind: TowerSequenceKind.High, chips: new[] { 4, 4, 5, 6 }, sequenceId: "high-4-4-5-6", sequenceName: "高阶序列 4|4|5|6").Chips);
        Assert.Throws<ArgumentException>(() => Create(kind: TowerSequenceKind.High, chips: new[] { 1, 2, 6 }));

        // 序列：词缀的等阶 / 序列 id 必须与序列一致
        TowerSequenceAffixDefinition affix = Create();
        Assert.Throws<ArgumentException>(() => new TowerSequenceDefinition("", "中阶序列 1|2|6", TowerSequenceKind.Mid, new[] { 1, 2, 6 }, new[] { affix }));
        Assert.Throws<ArgumentException>(() => new TowerSequenceDefinition("mid-1-2-6", " ", TowerSequenceKind.Mid, new[] { 1, 2, 6 }, new[] { affix }));
        Assert.Throws<ArgumentException>(() => new TowerSequenceDefinition("mid-1-2-6", "中阶序列 1|2|6", TowerSequenceKind.Mid, new[] { 1, 2 }, new[] { affix }));
        Assert.Throws<ArgumentException>(() => new TowerSequenceDefinition("mid-1-2-6", "中阶序列 1|2|6", TowerSequenceKind.Mid, new[] { 1, 2, 6 }, Array.Empty<TowerSequenceAffixDefinition>()));
        Assert.Throws<ArgumentException>(() => new TowerSequenceDefinition("mid-1-2-6", "中阶序列 1|2|6", TowerSequenceKind.Mid, new[] { 1, 2, 6 }, new TowerSequenceAffixDefinition[] { null! }));
        Assert.Throws<ArgumentException>(() => new TowerSequenceDefinition("mid-9-9-9", "中阶序列 9|9|9", TowerSequenceKind.Mid, new[] { 9, 9, 9 }, new[] { affix }));
        Assert.Throws<ArgumentException>(() => new TowerSequenceDefinition("mid-1-2-6", "中阶序列 1|2|6", TowerSequenceKind.High, new[] { 1, 2, 6 }, new[] { affix }));
    }

    // ---------- JSON 校验 ----------

    private const string MinimalValidJson = """
    {
      "source": "https://tlidb.com/cn/TOWER_Sequence",
      "fetchedAt": "2026-12-27",
      "note": "测试",
      "sequences": [
        {
          "id": "mid-1-2-6", "name": "中阶序列 1|2|6", "kind": "中阶序列", "chips": [1, 2, 6],
          "affixes": [
            { "id": "tower-sequence.mid-1-2-6.1", "modifierId": "1", "template": "额外 #% 主手武器伤害",
              "text": "额外 +8% 主手武器伤害", "sources": ["爪", "匕首"] }
          ]
        }
      ]
    }
    """;

    [Fact]
    public void FromJson_ParsesMinimalValidPayload()
    {
        TowerSequenceAffixDatabase db = TowerSequenceAffixDatabase.FromJson(MinimalValidJson);
        Assert.Equal(1, db.Count);
        Assert.Equal(1, db.AffixCount);
        Assert.Equal("测试", db.Note);

        TowerSequenceDefinition sequence = db.Find("mid-1-2-6")!;
        Assert.Equal("中阶序列 1|2|6", sequence.Name);
        Assert.Equal(TowerSequenceKind.Mid, sequence.Kind);
        Assert.Equal(new[] { 1, 2, 6 }, sequence.Chips);
        Assert.Equal("1|2|6", sequence.ChipText);
        TowerSequenceAffixDefinition affix = Assert.Single(sequence.Affixes);
        Assert.Equal("tower-sequence.mid-1-2-6.1", affix.Id);
        Assert.Equal("额外 #% 主手武器伤害", affix.Template);
        Assert.Equal("额外 +8% 主手武器伤害", affix.Text);
        Assert.Equal(new[] { "爪", "匕首" }, affix.Sources);
        Assert.True(affix.IsExtra);
        Assert.Equal(new[] { 1, 2, 6 }, affix.Chips);
        Assert.Equal("中阶序列 1|2|6", affix.SequenceName);
        Assert.Equal(TowerSequenceKind.Mid, affix.Kind);
    }

    [Theory]
    [InlineData("{}", "缺少 sequences")]
    [InlineData("""{ "sequences": [] }""", "缺少 sequences")]
    [InlineData("""{ "sequences": [ { "name": "中阶序列 1|2|6", "kind": "中阶序列", "chips": [1,2,6], "affixes": [] } ] }""", "缺少 id")]
    [InlineData("""{ "sequences": [ { "id": "mid-1-2-6", "kind": "中阶序列", "chips": [1,2,6], "affixes": [] } ] }""", "缺少名称")]
    [InlineData("""{ "sequences": [ { "id": "mid-1-2-6", "name": "X", "kind": "至臻序列", "chips": [1,2,6], "affixes": [] } ] }""", "未知")]
    [InlineData("""{ "sequences": [ { "id": "mid-1-2-6", "name": "X", "kind": "中阶序列", "chips": [1,2], "affixes": [] } ] }""", "应有 3 枚芯片")]
    [InlineData("""{ "sequences": [ { "id": "mid-1-2-6", "name": "X", "kind": "中阶序列", "chips": [1,2,6], "affixes": [] } ] }""", "缺少词缀")]
    public void FromJson_RejectsInvalidSequence(string json, string expectedMessage)
    {
        InvalidDataException ex = Assert.Throws<InvalidDataException>(() => TowerSequenceAffixDatabase.FromJson(json));
        Assert.Contains(expectedMessage, ex.Message);
    }

    [Theory]
    [InlineData("""{ "modifierId": "1", "template": "#", "text": "t", "sources": ["爪"] }""", "缺少 id")]
    [InlineData("""{ "id": "a", "template": "#", "text": "t", "sources": ["爪"] }""", "缺少 modifierId")]
    [InlineData("""{ "id": "a", "modifierId": "1", "text": "t", "sources": ["爪"] }""", "缺少文本模板")]
    [InlineData("""{ "id": "a", "modifierId": "1", "template": "#", "sources": ["爪"] }""", "缺少效果文本")]
    [InlineData("""{ "id": "a", "modifierId": "1", "template": "#", "text": "t" }""", "缺少适用武器类型")]
    [InlineData("""{ "id": "a", "modifierId": "1", "template": "#", "text": "t", "sources": [] }""", "缺少适用武器类型")]
    [InlineData("""{ "id": "a", "modifierId": "1", "template": "#", "text": "t", "sources": ["爪", " "] }""", "不能为空")]
    public void FromJson_RejectsInvalidAffix(string affixJson, string expectedMessage)
    {
        string json = $$"""
        { "sequences": [ { "id": "mid-1-2-6", "name": "中阶序列 1|2|6", "kind": "中阶序列", "chips": [1, 2, 6], "affixes": [ {{affixJson}} ] } ] }
        """;
        InvalidDataException ex = Assert.Throws<InvalidDataException>(() => TowerSequenceAffixDatabase.FromJson(json));
        Assert.Contains(expectedMessage, ex.Message);
    }

    [Fact]
    public void FromJson_RejectsDuplicateIdsAndModifierIds()
    {
        const string affixA = """{ "id": "a", "modifierId": "1", "template": "#", "text": "t", "sources": ["爪"] }""";
        const string affixB = """{ "id": "b", "modifierId": "2", "template": "#", "text": "t", "sources": ["爪"] }""";

        string duplicateAffixId = $$"""
        { "sequences": [ { "id": "mid-1-2-6", "name": "中阶序列 1|2|6", "kind": "中阶序列", "chips": [1, 2, 6], "affixes": [ {{affixA}}, { "id": "a", "modifierId": "2", "template": "#", "text": "t", "sources": ["爪"] } ] } ] }
        """;
        Assert.Contains("高塔序列词缀 id 重复", Assert.Throws<ArgumentException>(() => TowerSequenceAffixDatabase.FromJson(duplicateAffixId)).Message);

        string duplicateModifierId = $$"""
        { "sequences": [ { "id": "mid-1-2-6", "name": "中阶序列 1|2|6", "kind": "中阶序列", "chips": [1, 2, 6], "affixes": [ {{affixA}}, { "id": "b", "modifierId": "1", "template": "#", "text": "t", "sources": ["爪"] } ] } ] }
        """;
        Assert.Contains("modifierId 重复", Assert.Throws<ArgumentException>(() => TowerSequenceAffixDatabase.FromJson(duplicateModifierId)).Message);

        string duplicateSequenceId = $$"""
        { "sequences": [
            { "id": "mid-1-2-6", "name": "中阶序列 1|2|6", "kind": "中阶序列", "chips": [1, 2, 6], "affixes": [ {{affixA}} ] },
            { "id": "mid-1-2-6", "name": "中阶序列 1|2|6", "kind": "中阶序列", "chips": [1, 2, 6], "affixes": [ {{affixB}} ] } ] }
        """;
        Assert.Contains("高塔序列 id 重复", Assert.Throws<ArgumentException>(() => TowerSequenceAffixDatabase.FromJson(duplicateSequenceId)).Message);
    }
}
