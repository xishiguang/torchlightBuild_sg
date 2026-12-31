using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 技能库：主动 214（1 ~ 21 级）/ 辅助 468（普通 155 + 华贵 148 + 崇高 165，1 ~ 40 级）/ 被动 55（1 ~ 40 级），
/// 每个技能带页面原生标签 + 类型标签（主动 / 辅助 / 被动）；辅助另有 TLI 兼容规则。
/// </summary>
public class SkillDatabaseTests
{
    private static readonly SkillDatabase Db = SkillDatabase.Default;

    [Fact]
    public void Embedded_Counts_AreExpected()
    {
        Assert.Equal(766, Db.Count);
        Assert.Equal(214, Db.ActiveCount);
        Assert.Equal(468, Db.SupportCount);
        Assert.Equal(55, Db.PassiveCount);
        Assert.Equal(29, Db.ActivationMediumCount);
        Assert.Equal(214, Db.ActiveSkills.Count);
        Assert.Equal(468, Db.SupportSkills.Count);
        Assert.Equal(55, Db.PassiveSkills.Count);
        Assert.Equal(29, Db.ActivationMediumSkills.Count);
        Assert.Equal(29, Db.ActivationMediumSkills.Count(s => s.SupportType == SkillSupportType.ActivationMedium));
        Assert.Equal(155, Db.SupportSkills.Count(s => s.SupportType == SkillSupportType.Normal));
        Assert.Equal(148, Db.SupportSkills.Count(s => s.SupportType == SkillSupportType.Magnificent));
        Assert.Equal(165, Db.SupportSkills.Count(s => s.SupportType == SkillSupportType.Noble));
        Assert.Equal(
            Db.Count,
            Db.ActiveSkills.Count + Db.SupportSkills.Count + Db.PassiveSkills.Count + Db.ActivationMediumSkills.Count);
        Assert.Equal(Db.Count, Db.AllSkills.Select(s => s.Id).Distinct().Count());
    }

    [Fact]
    public void Sources_AreTheThreeTlidbSkillPages()
    {
        Assert.Equal("https://tlidb.com/cn/Active_Skill", Db.ActiveSource);
        Assert.Equal("https://tlidb.com/cn/Support_Skill", Db.SupportSource);
        Assert.Equal("https://tlidb.com/cn/Passive_Skill", Db.PassiveSource);
        Assert.Equal("https://tlidb.com/cn/Magnificent_Support_Skill", Db.MagnificentSupportSource);
        Assert.Equal("https://tlidb.com/cn/Noble_Support_Skill", Db.NobleSupportSource);
        Assert.Equal("https://tlidb.com/cn/Activation_Medium_Skill", Db.ActivationMediumSource);
        Assert.NotEmpty(Db.FetchedAt);
        Assert.NotEmpty(Db.Note);
    }

    [Fact]
    public void EverySkill_HasItsKindTag_ExactlyOnce_AndTagsAreDistinct()
    {
        foreach (Skill skill in Db.AllSkills)
        {
            Assert.NotEmpty(skill.Tags);
            Assert.Equal(skill.Tags.Count, skill.Tags.Distinct().Count());
            Assert.Equal(1, skill.Tags.Count(t => t == SkillRules.TagName(skill.Kind)));
            Assert.True(skill.HasTag(skill.KindTag));

            string expected = skill.Kind switch
            {
                SkillKind.Active => "主动",
                SkillKind.Support => "辅助",
                SkillKind.Passive => "被动",
                _ => throw new InvalidOperationException(),
            };
            Assert.Equal(expected, skill.KindTag);
        }
    }

    [Fact]
    public void EverySkill_HasName_SimpleText_IconUrl_AndStatsAreWellFormed()
    {
        Assert.All(Db.AllSkills, s =>
        {
            Assert.False(string.IsNullOrWhiteSpace(s.Id));
            Assert.False(string.IsNullOrWhiteSpace(s.Name));
            Assert.False(string.IsNullOrWhiteSpace(s.SimpleText));
            Assert.StartsWith("https://cdn.tlidb.com/", s.IconUrl);
            Assert.All(s.Stats, stat =>
            {
                Assert.False(string.IsNullOrWhiteSpace(stat.Label));
                Assert.False(string.IsNullOrWhiteSpace(stat.Value));
            });
        });
    }

    [Fact]
    public void Tags_AreNativeTagsPlusKindTag()
    {
        // 主动：页面原生标签（位移 / 攻击 / … / 力量）+ 主动
        Skill leap = Assert.IsType<Skill>(Db.Find("Leap_Attack"));
        Assert.Equal(
            new[] { "位移", "攻击", "近战", "物理", "破击", "范围", "力量", "主动" },
            leap.Tags);

        // 辅助：页面原生标签已含「辅助」，不重复追加
        Skill support = Assert.IsType<Skill>(Db.Find("Multiple_Projectiles"));
        Assert.Equal(new[] { "投射物", "辅助" }, support.Tags);

        // 被动：页面原生标签不含「被动」，追加在末尾
        Skill passive = Assert.IsType<Skill>(Db.Find("Fearless"));
        Assert.Equal(new[] { "光环", "范围", "近战", "被动" }, passive.Tags);
    }

    [Fact]
    public void AllSkills_UseOnlyKindTagFromActiveSupportPassiveAsTypeTags()
    {
        // 页面原生标签与类型标签合并后共 46 种；主动 / 辅助 / 被动 三个标签只由类型追加产生
        IReadOnlyList<Skill> actives = Db.FindByTag("主动");
        IReadOnlyList<Skill> supports = Db.FindByTag("辅助");
        IReadOnlyList<Skill> passives = Db.FindByTag("被动");

        Assert.Equal(Db.ActiveCount, actives.Count);
        Assert.Equal(Db.SupportCount + Db.ActivationMediumCount, supports.Count);
        Assert.Equal(Db.PassiveCount, passives.Count);
        Assert.All(actives, s => Assert.Equal(SkillKind.Active, s.Kind));
        Assert.All(supports, s => Assert.Equal(SkillKind.Support, s.Kind));
        Assert.All(passives, s => Assert.Equal(SkillKind.Passive, s.Kind));
    }

    [Fact]
    public void LevelRanges_AreActive20_SupportAndPassive40_OrFixedDescriptions()
    {
        foreach (Skill skill in Db.ActiveSkills)
        {
            if (!skill.HasLevels)
            {
                continue;
            }

            Assert.Equal(21, skill.Levels.Count);
            Assert.Equal(Enumerable.Range(1, 21), skill.Levels.Select(l => l.Level));
            Assert.Equal(SkillRules.ActiveMaxLevel, skill.MaxLevel);
        }

        foreach (Skill skill in Db.SupportSkills.Concat(Db.PassiveSkills))
        {
            if (!skill.HasLevels)
            {
                continue;
            }

            Assert.Equal(40, skill.Levels.Count);
            Assert.Equal(Enumerable.Range(1, 40), skill.Levels.Select(l => l.Level));
            Assert.Equal(SkillRules.SupportMaxLevel, skill.MaxLevel);
        }

        // 页面没有「成长」表的固定描述技能（华贵 / 崇高辅助的 Tier/name 成长表不映射为等级）
        Assert.Equal(11, Db.ActiveSkills.Count(s => !s.HasLevels));
        Assert.Equal(316, Db.SupportSkills.Count(s => !s.HasLevels));
        Assert.Equal(0, Db.PassiveSkills.Count(s => !s.HasLevels));
    }

    [Fact]
    public void ActiveSkills_ContainLevelsUpTo21_AndNothingAbove21()
    {
        Assert.All(Db.ActiveSkills, s =>
        {
            Assert.All(s.Levels, l => Assert.InRange(l.Level, 1, 21));
            if (s.HasLevels)
            {
                Assert.NotNull(s.LevelAt(21));
            }

            Assert.Null(s.LevelAt(22));
        });
    }

    [Fact]
    public void Leap_Attack_MatchesTlidbPage()
    {
        Skill leap = Assert.IsType<Skill>(Db.Find("Leap_Attack"));
        Assert.Equal("跃击", leap.Name);
        Assert.Equal(SkillKind.Active, leap.Kind);

        Assert.Equal("力量", leap.Stat("主属性"));
        Assert.Equal(new[] { "力量" }, leap.PrimaryAttributes);
        Assert.Equal("2", leap.Stat("魔力消耗"));
        Assert.Equal("1", leap.Stat("施法速度"));
        Assert.Equal("228%", leap.Stat("伤害倍率"));
        Assert.Null(leap.Stat("冷却时间"));
        Assert.Null(leap.Stat("不存在"));
        Assert.Equal("限定空手、剑、斧、锤、武杖、锡杖", leap.WeaponRestriction);

        Assert.Equal(21, leap.Levels.Count);
        Assert.Contains("造成 130% 武器攻击伤害", leap.TextAt(1));
        Assert.Equal("伤害倍率 130%", leap.DamageSummaryAt(1));
        Assert.Contains("造成 228% 武器攻击伤害", leap.TextAt(20));
        Assert.Equal("伤害倍率 228%", leap.DamageSummaryAt(20));
        Assert.Equal(leap.Levels[19].Text, leap.TextAt(20));
        // 21 级可选：成长文本为 21 级独立数值（20.5%），无 damage_effective 栏时倍率摘要回退 20 级
        Assert.Contains("每次加成使该技能 20.5% 伤害", leap.TextAt(21));
        Assert.Equal("伤害倍率 228%", leap.DamageSummaryAt(21));
        Assert.Equal(leap.Levels[20].Text, leap.TextAt(21));
        // 越界自动夹到 1 ~ 21
        Assert.Equal(leap.Levels[20].Text, leap.TextAt(99));
        Assert.Equal(leap.Levels[0].Text, leap.TextAt(0));
    }

    [Fact]
    public void Multiple_Projectiles_SupportLevels1To40()
    {
        Skill support = Assert.IsType<Skill>(Db.Find("Multiple_Projectiles"));
        Assert.Equal("散射", support.Name);
        Assert.Equal(SkillKind.Support, support.Kind);
        Assert.Equal(new[] { "投射物", "辅助" }, support.Tags);
        Assert.Equal("110.0%", support.Stat("魔力消耗倍率"));
        Assert.True(support.HasLevels);
        Assert.Equal(40, support.Levels.Count);
        Assert.Contains("7.4%", support.TextAt(1));
        Assert.Contains("+23%", support.TextAt(40));
        Assert.Contains("被辅助技能", support.SimpleText);
        Assert.Equal(string.Empty, support.DetailsText);
        Assert.False(support.Levels[0].HasDamageSummary);
        Assert.Null(support.DamageSummaryAt(1));
    }

    [Fact]
    public void Fearless_PassiveLevels1To40_WithPassiveTag()
    {
        Skill passive = Assert.IsType<Skill>(Db.Find("Fearless"));
        Assert.Equal("狂猛", passive.Name);
        Assert.Equal(SkillKind.Passive, passive.Kind);
        Assert.Equal(new[] { "光环", "范围", "近战", "被动" }, passive.Tags);
        Assert.Equal("50%", passive.Stat("魔力封印"));
        Assert.Equal("1", passive.Stat("施法速度"));
        Assert.Equal(40, passive.Levels.Count);
        Assert.Contains("+61%", passive.TextAt(1));
        Assert.Contains("90.5%", passive.TextAt(40));
        Assert.Contains("+11%", passive.TextAt(1));
        Assert.Contains("40.5%", passive.TextAt(40));
    }

    [Fact]
    public void PrimaryAttributes_AreSplitFromStatsRow()
    {
        Skill chromatic = Assert.IsType<Skill>(Db.Find("Chromatic_Shot"));
        Assert.Equal(new[] { "力量", "敏捷", "智慧" }, chromatic.PrimaryAttributes);

        Skill summon = Assert.IsType<Skill>(Db.Find("Summon_Machine_Guard"));
        Assert.Equal(new[] { "力量", "智慧" }, summon.PrimaryAttributes);

        // 没有「主属性」行的技能为空
        Skill leap = Assert.IsType<Skill>(Db.Find("Defensive_Buffer"));
        Assert.Null(leap.Stat("主属性"));
        Assert.Empty(leap.PrimaryAttributes);
    }

    [Theory]
    [InlineData("Defensive_Buffer", SkillKind.Active)]
    [InlineData("Vendetta", SkillKind.Active)]
    [InlineData("Summon_Grim_Phantom", SkillKind.Active)]
    [InlineData("Cost_Conversion", SkillKind.Support)]
    [InlineData("Resilient", SkillKind.Support)]
    [InlineData("Thrive_in_Adversity", SkillKind.Support)]
    public void FixedSkills_HaveNoLevels_AndTextAtFallsBackToDetailsOrSimple(string id, SkillKind kind)
    {
        Skill skill = Assert.IsType<Skill>(Db.Find(id));
        Assert.Equal(kind, skill.Kind);
        Assert.False(skill.HasLevels);
        Assert.Empty(skill.Levels);
        Assert.Null(skill.LevelAt(1));
        Assert.Null(skill.DamageSummaryAt(1));

        string expected = string.IsNullOrWhiteSpace(skill.DetailsText) ? skill.SimpleText : skill.DetailsText;
        Assert.Equal(expected, skill.TextAt(1));
        Assert.Equal(expected, skill.TextAt(40));
        Assert.False(string.IsNullOrWhiteSpace(expected));
    }

    [Fact]
    public void FixedSkill_Descriptions_ArePreserved()
    {
        Skill buffer = Assert.IsType<Skill>(Db.Find("Defensive_Buffer"));
        Assert.Contains("额外 -12% 自身受到的物理和元素伤害", buffer.SimpleText);
        Assert.Contains("技能持续时，额外 -12% 受到的物理伤害", buffer.DetailsText);
        Assert.Equal("6 秒", buffer.Stat("冷却时间"));

        Skill conversion = Assert.IsType<Skill>(Db.Find("Cost_Conversion"));
        Assert.Contains("被辅助技能的魔力消耗被替代为生命消耗", conversion.SimpleText);
        Assert.Equal("250.0%", conversion.Stat("魔力消耗倍率"));
    }

    [Fact]
    public void SummonSkills_ExposeMinionSkills()
    {
        Skill guard = Assert.IsType<Skill>(Db.Find("Summon_Machine_Guard"));
        Assert.Equal(new[] { "压制重击", "进击之拳" }, guard.MinionSkills);
        Assert.Contains("召唤 1 个机械警卫", guard.TextAt(1));

        Skill magus = Assert.IsType<Skill>(Db.Find("Summon_Fire_Magus"));
        Assert.Equal(new[] { "烈焰挥舞", "烈焰飞旋", "烈焰暴燃", "熔火升腾" }, magus.MinionSkills);

        Assert.Empty(Assert.IsType<Skill>(Db.Find("Leap_Attack")).MinionSkills);
    }

    [Fact]
    public void AllTexts_ArePlainText_WithoutHtmlMarkup()
    {
        Assert.All(Db.AllSkills, s =>
        {
            Assert.DoesNotContain("&nbsp;", s.SimpleText);
            Assert.DoesNotContain("<", s.SimpleText);
            Assert.DoesNotContain("&nbsp;", s.DetailsText);
            Assert.DoesNotContain("<", s.DetailsText);
            Assert.All(s.Levels, l =>
            {
                Assert.NotEmpty(l.Text);
                Assert.DoesNotContain("&nbsp;", l.Text);
                Assert.DoesNotContain("<", l.Text);
                if (l.DamageSummary is not null)
                {
                    Assert.DoesNotContain("<", l.DamageSummary);
                }
            });
        });
    }

    [Fact]
    public void Find_ReturnsSkillById_AndNullForUnknown()
    {
        Assert.Equal("跃击", Db.Find("Leap_Attack")?.Name);
        Assert.Equal("散射", Db.Find("Multiple_Projectiles")?.Name);
        Assert.Equal("狂猛", Db.Find("Fearless")?.Name);
        Assert.Null(Db.Find("Nope"));
        Assert.Null(Db.Find(null!));
    }

    [Fact]
    public void FindByTag_ReturnsAllMatchingSkillsInLibraryOrder()
    {
        Assert.Equal(214, Db.FindByTag("主动").Count);
        Assert.Equal(497, Db.FindByTag("辅助").Count);
        Assert.Equal(29, Db.FindByTag("触媒").Count);
        Assert.Equal(55, Db.FindByTag("被动").Count);
        Assert.Equal(147, Db.FindByTag("法术").Count);
        Assert.Equal(31, Db.FindByTag("召唤").Count);
        Assert.Equal(63, Db.FindByTag("投射物").Count);
        Assert.Equal(48, Db.FindByTag("光环").Count);
        Assert.Empty(Db.FindByTag(""));
        Assert.Empty(Db.FindByTag("不存在的标签"));

        IReadOnlyList<Skill> magic = Db.FindByTag("法术");
        Assert.All(magic, s => Assert.True(s.HasTag("法术")));
        // 顺序：主动 → 辅助 → 被动
        int lastKind = -1;
        foreach (Skill skill in magic)
        {
            int order = skill.Kind switch { SkillKind.Active => 0, SkillKind.Support => 1, _ => 2 };
            Assert.True(order >= lastKind);
            lastKind = order;
        }
    }

    [Fact]
    public void ByKind_ReturnsTheThreeLibraries()
    {
        Assert.Same(Db.ActiveSkills, Db.ByKind(SkillKind.Active));
        Assert.Same(Db.SupportSkills, Db.ByKind(SkillKind.Support));
        Assert.Same(Db.PassiveSkills, Db.ByKind(SkillKind.Passive));
        Assert.Throws<ArgumentOutOfRangeException>(() => Db.ByKind((SkillKind)99));
    }

    [Fact]
    public void SkillRules_MaxLevelsAndTags()
    {
        Assert.Equal(21, SkillRules.MaxLevel(SkillKind.Active));
        Assert.Equal(40, SkillRules.MaxLevel(SkillKind.Support));
        Assert.Equal(40, SkillRules.MaxLevel(SkillKind.Passive));
        Assert.Equal("主动", SkillRules.TagName(SkillKind.Active));
        Assert.Equal("辅助", SkillRules.TagName(SkillKind.Support));
        Assert.Equal("被动", SkillRules.TagName(SkillKind.Passive));
        Assert.Throws<ArgumentOutOfRangeException>(() => SkillRules.MaxLevel((SkillKind)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => SkillRules.TagName((SkillKind)99));
    }

    [Fact]
    public void Skill_Constructor_EnforcesKindTag_UniqueTags_AndLevelShape()
    {
        // 缺少类型标签
        Assert.Throws<ArgumentException>(() => new Skill("X", "测试", SkillKind.Active, new[] { "法术" }, "说明", ""));
        // 标签重复
        Assert.Throws<ArgumentException>(() => new Skill("X", "测试", SkillKind.Active, new[] { "主动", "主动" }, "说明", ""));
        // 主动技能等级必须 1 ~ 21 完整 21 条
        Assert.Throws<ArgumentException>(() => new Skill(
            "X", "测试", SkillKind.Active, new[] { "主动" }, "说明", "",
            levels: new[] { new SkillLevel(1, "一级") }));
        // 等级必须从 1 开始连续
        Assert.Throws<ArgumentException>(() => new Skill(
            "X", "测试", SkillKind.Active, new[] { "主动" }, "说明", "",
            levels: Enumerable.Range(2, 21).Select(i => new SkillLevel(i, "说明")).ToArray()));
        // 缺 Simple 描述
        Assert.Throws<ArgumentException>(() => new Skill("X", "测试", SkillKind.Active, new[] { "主动" }, " ", ""));
    }

    [Fact]
    public void FromJson_RejectsMalformedPayloads()
    {
        Assert.Throws<InvalidDataException>(() => SkillDatabase.FromJson("""{ "active": [] }"""));
        // kind 与所在数组不一致
        const string mismatch = """
        {
          "active": [ { "id": "X", "name": "错位", "kind": "Passive", "tags": ["被动"], "simpleText": "说明" } ],
          "support": [],
          "passive": []
        }
        """;
        Assert.Throws<InvalidDataException>(() => SkillDatabase.FromJson(mismatch));
        // 跨数组 id 重复
        const string duplicate = """
        {
          "active": [ { "id": "X", "name": "甲", "kind": "Active", "tags": ["主动"], "simpleText": "说明" } ],
          "support": [ { "id": "X", "name": "乙", "kind": "Support", "tags": ["辅助"], "simpleText": "说明" } ],
          "passive": []
        }
        """;
        Assert.Throws<ArgumentException>(() => SkillDatabase.FromJson(duplicate));
    }

    [Fact]
    public void FromJson_BuildsDatabaseFromMinimalPayload()
    {
        const string json = """
        {
          "sources": { "active": "a", "support": "s", "passive": "p" },
          "fetchedAt": "2026-01-01",
          "note": "test",
          "active": [
            {
              "id": "Demo", "name": "演示", "kind": "Active",
              "tags": ["法术", "主动"],
              "simpleText": "简单说明",
              "detailsText": "详细说明",
              "stats": [ { "label": "伤害倍率", "value": "100%" } ],
              "levels": [ { "level": 1, "text": "一级" } ]
            }
          ],
          "support": [],
          "passive": []
        }
        """;
        // 主动技能只给 1 级数据不完整 → 拒绝
        Assert.Throws<ArgumentException>(() => SkillDatabase.FromJson(json));

        string full = json.Replace(
            """[ { "level": 1, "text": "一级" } ]""",
            "[" + string.Join(", ", Enumerable.Range(1, 21).Select(i => $$"""{ "level": {{i}}, "text": "{{i}} 级" }""")) + "]");
        SkillDatabase db = SkillDatabase.FromJson(full);
        Assert.Equal(1, db.Count);
        Assert.Equal("a", db.ActiveSource);
        Assert.Equal("演示", db.Find("Demo")?.Name);
        Assert.Equal("100%", db.Find("Demo")?.Stat("伤害倍率"));
        Assert.Equal("20 级", db.Find("Demo")?.TextAt(20));
        Assert.Equal("21 级", db.Find("Demo")?.TextAt(21));
    }
}
