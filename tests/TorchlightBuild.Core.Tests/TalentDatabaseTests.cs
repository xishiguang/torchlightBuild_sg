using TorchlightBuild.Core.Talents;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>天赋板数据库与槽位规则：30 块板（6 块「……之神」+ 24 块进阶板，排除新神 / 冥王）。</summary>
public class TalentDatabaseTests
{
    private static readonly TalentDatabase Db = TalentDatabase.Default;

    [Fact]
    public void Embedded_Boards_AreThirty()
    {
        Assert.Equal(30, Db.Count);
        Assert.Equal(6, Db.Gods.Count);
        Assert.Equal(24, Db.AdvancedBoards.Count);
        Assert.Equal(30, Db.Gods.Count + Db.AdvancedBoards.Count);
    }

    [Fact]
    public void Gods_AreAllNamedXXOfGod()
    {
        Assert.All(Db.Gods, g =>
        {
            Assert.True(g.IsGod);
            Assert.EndsWith("之神", g.Name);
            Assert.Equal(g.Id, g.GodId);
            Assert.Equal(g.Name, g.GodName);
        });

        Assert.Equal(
            new[] { "巨力之神", "狩猎之神", "知识之神", "征战之神", "欺诈之神", "机械之神" },
            Db.Gods.Select(g => g.Name).ToArray());
    }

    [Fact]
    public void AdvancedBoards_ExcludeNewGodAndUnderworldKing()
    {
        Assert.All(Db.AdvancedBoards, b =>
        {
            Assert.False(b.IsGod);
            Assert.DoesNotContain("之神", b.Name);
            Assert.NotEqual("新神", b.Name);
            Assert.NotEqual("冥王", b.Name);
            Assert.Contains(b.Relation, new[] { "传承", "侍者" });
        });

        Assert.DoesNotContain(Db.Boards, b => b.Name == "新神" || b.Name == "冥王");
    }

    [Fact]
    public void EveryGod_HasFourAdvancedBoards()
    {
        foreach (TalentBoard god in Db.Gods)
        {
            IReadOnlyList<TalentBoard> children = Db.ChildrenOf(god.Id);
            Assert.Equal(TalentRules.AdvancedPerGod, children.Count);
            Assert.All(children, c =>
            {
                Assert.True(c.IsAdvanced);
                Assert.Equal(god.Id, c.GodId);
                Assert.Equal(god.Name, c.GodName);
                Assert.StartsWith(god.Name, c.Summary);
            });
        }

        // 24 块进阶板恰好被 6 块「……之神」各分 4 块，不重不漏
        Assert.Equal(
            Db.AdvancedBoards.Select(b => b.Id).OrderBy(id => id),
            Db.Gods.SelectMany(g => Db.ChildrenOf(g.Id)).Select(b => b.Id).OrderBy(id => id));
    }

    [Fact]
    public void GodOfMight_FourAdvancedBoards_AreInPageOrder()
    {
        Assert.Equal(
            new[] { "勇者", "猛袭者", "督军", "斗士" },
            Db.ChildrenOf("God_of_Might").Select(b => b.Name).ToArray());
    }

    [Fact]
    public void SlotOne_OnlyAllowsGodBoards()
    {
        IReadOnlyList<TalentBoard> pool = Db.BoardsForSlot(1);
        Assert.Equal(6, pool.Count);
        Assert.All(pool, b => Assert.True(b.IsGod));
        Assert.All(pool, b => Assert.EndsWith("之神", b.Name));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void OtherSlots_AllowTheTwentyFourAdvancedBoards(int slot)
    {
        IReadOnlyList<TalentBoard> pool = Db.BoardsForSlot(slot);
        Assert.Equal(24, pool.Count);
        Assert.All(pool, b => Assert.True(b.IsAdvanced));
        Assert.DoesNotContain(pool, b => b.IsGod);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(-1)]
    public void BoardsForSlot_OutOfRange_Throws(int slot)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Db.BoardsForSlot(slot));
    }

    [Fact]
    public void SlotRules_AreFourSlotsWithFirstGodOnly()
    {
        Assert.Equal(4, TalentRules.SlotCount);
        Assert.True(TalentRules.IsGodSlot(1));
        Assert.False(TalentRules.IsGodSlot(2));
        Assert.False(TalentRules.IsGodSlot(3));
        Assert.False(TalentRules.IsGodSlot(4));
        Assert.False(TalentRules.IsValidSlot(0));
        Assert.False(TalentRules.IsValidSlot(5));
    }

    [Fact]
    public void Themes_AreDistinctPerGod_AndAdvancedInheritGodTheme()
    {
        Assert.Equal(6, Db.Gods.Select(g => g.Theme).Distinct().Count());
        foreach (TalentBoard god in Db.Gods)
        {
            Assert.All(Db.ChildrenOf(god.Id), c => Assert.Equal(god.Theme, c.Theme));
        }
    }

    [Fact]
    public void EveryBoard_HasAvatarAndTagsAndFlavor()
    {
        Assert.All(Db.Boards, b =>
        {
            Assert.EndsWith(".png", b.Avatar);
            Assert.NotEmpty(b.Flavor);
            Assert.NotEmpty(b.Tags);
        });
    }

    [Fact]
    public void Find_ReturnsBoardById_AndNullForUnknown()
    {
        Assert.Equal("巨力之神", Db.Find("God_of_Might")?.Name);
        Assert.Equal("勇者", Db.Find("The_Brave")?.Name);
        Assert.Null(Db.Find("New_God"));
        Assert.Empty(Db.ChildrenOf("The_Brave"));
    }

    [Fact]
    public void FromJson_RejectsAdvancedBoardWithUnknownGod()
    {
        const string json = """
        {
          "boards": [
            {
              "id": "X", "name": "无主者", "isGod": false, "godId": "Nope",
              "tree": {
                "nodes": [
                  { "id": "n-0-0", "name": "小型天赋", "kind": "small", "maxPoints": 3, "column": 0, "row": 0,
                    "requiredPoints": 0, "icon": "x.png", "description": "+1", "prerequisiteId": null }
                ],
                "edges": []
              }
            }
          ]
        }
        """;
        Assert.Throws<ArgumentException>(() => TalentDatabase.FromJson(json));
    }
}
