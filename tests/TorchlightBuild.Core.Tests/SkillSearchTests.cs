using Xunit;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Tests;

public class SkillSearchTests
{
    private static readonly SkillDatabase Db = SkillDatabase.Default;

    [Fact]
    public void NativeTagCounts_ExcludeKindTags_AndSortByFrequency()
    {
        IReadOnlyList<SkillTagCount> tags = SkillSearch.NativeTagCounts(Db.ActiveSkills);

        Assert.NotEmpty(tags);
        Assert.DoesNotContain(tags, t => t.Tag is "主动" or "辅助" or "被动");
        Assert.DoesNotContain(tags, t => t.Tag is SkillRules.MagnificentTag or SkillRules.NobleTag); // 主动技能无华贵 / 崇高类型标签
        Assert.Equal(tags.Max(t => t.Count), tags[0].Count);
        Assert.Equal("范围", tags[0].Tag); // 主动技能里「范围」最多（144）
        Assert.All(tags, t =>
        {
            Assert.Equal(Db.ActiveSkills.Count(s => s.HasTag(t.Tag)), t.Count);
        });

        IReadOnlyList<SkillTagCount> supportTags = SkillSearch.NativeTagCounts(Db.SupportSkills);
        // 华贵 / 崇高不再作为搜索标签；辅助技能标签只剩原生标签，按数量降序
        Assert.DoesNotContain(supportTags, t => t.Tag is SkillRules.MagnificentTag or SkillRules.NobleTag);
        Assert.Equal(supportTags.Max(t => t.Count), supportTags[0].Count);
        Assert.All(supportTags, t => Assert.True(t.Count >= 1 && Db.SupportSkills.Any(s => s.HasTag(t.Tag))));
    }

    [Fact]
    public void SupportCandidateOrder_PutMagnificentFirstInSlot3_AndNobleFirstInSlot5()
    {
        Skill target = Db.ActiveSkills.First(s => Db.SupportSkills.Any(x => x.IsMagnificentSupport && SkillSupportRules.CanSupport(s, x))
                                                   && Db.SupportSkills.Any(x => x.IsNobleSupport && SkillSupportRules.CanSupport(s, x)));
        List<Skill> candidates = Db.SupportSkills.Where(s => SkillSupportRules.CanSupport(target, s)).ToList();

        IReadOnlyList<Skill> slot2 = SkillSupportRules.OrderCandidatesForSlot(candidates, SkillSupportRules.MagnificentSupportSlotIndex);
        Assert.Equal(candidates.Count, slot2.Count);
        Assert.True(slot2[0].IsMagnificentSupport);
        Assert.Equal(candidates.Count(s => s.IsMagnificentSupport),
            slot2.TakeWhile(s => s.IsMagnificentSupport).Count());
        // 其余候选保持原有相对顺序
        Assert.Equal(candidates.Where(s => !s.IsMagnificentSupport), slot2.SkipWhile(s => s.IsMagnificentSupport));

        IReadOnlyList<Skill> slot4 = SkillSupportRules.OrderCandidatesForSlot(candidates, SkillSupportRules.NobleSupportSlotIndex);
        Assert.True(slot4[0].IsNobleSupport);
        Assert.Equal(candidates.Where(s => !s.IsNobleSupport), slot4.SkipWhile(s => s.IsNobleSupport));

        // 普通槽位或主动技能选择保持原顺序
        Assert.Equal(candidates, SkillSupportRules.OrderCandidatesForSlot(candidates, 0));
        IReadOnlyList<Skill> active = SkillSupportRules.OrderCandidatesForSlot(Db.ActiveSkills, SkillSupportRules.MagnificentSupportSlotIndex);
        Assert.Equal(Db.ActiveSkills, active);
    }

    [Fact]
    public void TypeTagFilter_SelectsMagnificentAndNobleSupports()
    {
        List<Skill> magnificent = Db.SupportSkills
            .Where(s => SkillSearch.Matches(s, "", new[] { SkillRules.MagnificentTag }))
            .ToList();
        Assert.NotEmpty(magnificent);
        Assert.All(magnificent, s => Assert.True(s.IsMagnificentSupport));
        Assert.Equal(Db.SupportSkills.Count(s => s.IsMagnificentSupport), magnificent.Count);

        List<Skill> noble = Db.SupportSkills
            .Where(s => SkillSearch.Matches(s, "", new[] { SkillRules.NobleTag }))
            .ToList();
        Assert.Equal(Db.SupportSkills.Count(s => s.IsNobleSupport), noble.Count);
        Assert.All(noble, s => Assert.True(s.IsNobleSupport));

        // 与原生标签组合（AND）进一步收窄
        string nativeTag = noble[0].Tags.First(t => t is not "辅助" && t is not SkillRules.NobleTag);
        List<Skill> combined = Db.SupportSkills
            .Where(s => SkillSearch.Matches(s, "", new[] { SkillRules.NobleTag, nativeTag }))
            .ToList();
        Assert.All(combined, s => Assert.True(s.IsNobleSupport && s.HasTag(nativeTag)));
        Assert.True(combined.Count < noble.Count);
    }

    [Fact]
    public void KeywordSearch_Matches_Tags_As_Well_As_Names()
    {
        string term = "投射物";
        List<Skill> matched = Db.ActiveSkills
            .Where(s => SkillSearch.Matches(s, term))
            .ToList();

        Assert.True(matched.Count >= Db.ActiveSkills.Count(s => s.HasTag("投射物")));
        Assert.All(matched, s => Assert.True(
            s.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
            || s.Tags.Any(t => t.Contains(term, StringComparison.OrdinalIgnoreCase))));
    }

    [Fact]
    public void SelectedTags_And_Keywords_Are_Combined_With_And()
    {
        string[] tags = { "法术", "范围" };
        List<Skill> byTagsOnly = Db.ActiveSkills.Where(s => SkillSearch.Matches(s, "", tags)).ToList();
        Assert.NotEmpty(byTagsOnly);
        Assert.All(byTagsOnly, s => Assert.True(s.HasTag("法术") && s.HasTag("范围")));

        // 再叠加搜索词（中文全角空格分词）进一步收窄
        string[] terms = SkillSearch.SplitTerms("火焰　范围");
        Assert.Equal(new[] { "火焰", "范围" }, terms);
        List<Skill> combined = Db.ActiveSkills.Where(s => SkillSearch.Matches(s, terms, tags)).ToList();
        Assert.NotEmpty(combined);
        Assert.True(combined.Count < byTagsOnly.Count);
        Assert.All(combined, s => Assert.True(s.HasTag("法术") && s.HasTag("范围") && s.HasTag("火焰")));
    }

    [Fact]
    public void Keyword_And_Tag_Matching_Are_Case_Insensitive_And_Tag_Chips_Are_Exact()
    {
        var skill = new Skill(
            "test", "Fireball", SkillKind.Active,
            new[] { "主动", "Fire" }, "发射火球", "详情");

        Assert.True(SkillSearch.Matches(skill, "fire"));
        Assert.True(SkillSearch.Matches(skill, "FIREBALL"));
        Assert.True(SkillSearch.Matches(skill, "fire", new[] { "Fire" }));
        Assert.False(SkillSearch.Matches(skill, "fire", new[] { "fir" })); // 标签胶囊精确匹配，不做子串
        Assert.False(SkillSearch.Matches(skill, "ice"));
    }
}
