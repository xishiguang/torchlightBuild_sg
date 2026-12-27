using TorchlightBuild.Core.Heroes;
using Xunit;

namespace TorchlightBuild.Core.Tests;

public class HeroImplementationTests
{
    [Fact]
    public void Only_Anger_And_WisdomOfTheGods_Are_Marked_Implemented()
    {
        HeroDatabase db = HeroDatabase.Default;

        Assert.Equal(new[] { "Anger", "Wisdom_of_The_Gods" }, HeroImplementation.ImplementedHeroIds.OrderBy(id => id, StringComparer.Ordinal));
        foreach (string id in HeroImplementation.ImplementedHeroIds)
        {
            Assert.NotNull(db.Find(id));
        }

        Hero anger = db.Find("Anger")!;
        Assert.True(HeroImplementation.IsImplemented(anger));
        Assert.Equal("已完成", HeroImplementation.LabelFor(anger));

        Hero thea = db.Find("Wisdom_of_The_Gods")!;
        Assert.True(HeroImplementation.IsImplemented(thea));
        Assert.Equal("已完成", HeroImplementation.LabelFor(thea));
    }

    [Fact]
    public void Every_Other_Hero_Is_Marked_Unimplemented()
    {
        HeroDatabase db = HeroDatabase.Default;

        List<Hero> others = db.Heroes.Where(h => !HeroImplementation.IsImplemented(h)).ToList();

        Assert.Equal(26, others.Count);
        Assert.DoesNotContain(others, h => h.Id is "Anger" or "Wisdom_of_The_Gods");
        Assert.All(others, h => Assert.Equal("未实现", HeroImplementation.LabelFor(h)));
    }

    [Fact]
    public void Unknown_Or_Empty_Hero_Id_Is_Unimplemented()
    {
        Assert.False(HeroImplementation.IsImplemented((string?)null));
        Assert.False(HeroImplementation.IsImplemented(string.Empty));
        Assert.False(HeroImplementation.IsImplemented("Not_A_Hero"));
        Assert.False(HeroImplementation.IsImplemented("anger")); // 仅按精确 id 匹配，大小写不敏感不算
    }
}
