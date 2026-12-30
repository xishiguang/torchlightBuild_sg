using TorchlightBuild.Core.Heroes;
using Xunit;

namespace TorchlightBuild.Core.Tests;

public class HeroImplementationTests
{
    [Fact]
    public void Anger_Ranger_LethalFlash_Zealot_WindStalker_Seething_And_WisdomOfTheGods_Are_Marked_Implemented()
    {
        HeroDatabase db = HeroDatabase.Default;

        Assert.Equal(new[] { "Anger", "Lethal_Flash", "Ranger_of_Glory", "Seething_Silhouette", "Spacetime_Elapse", "Wind_Stalker", "Wisdom_of_The_Gods", "Zealot_of_War" }, HeroImplementation.ImplementedHeroIds.OrderBy(id => id, StringComparer.Ordinal));
        foreach (string id in HeroImplementation.ImplementedHeroIds)
        {
            Assert.NotNull(db.Find(id));
        }

        Hero anger = db.Find("Anger")!;
        Assert.True(HeroImplementation.IsImplemented(anger));
        Assert.Equal("已完成", HeroImplementation.LabelFor(anger));

        Hero ranger = db.Find("Ranger_of_Glory")!;
        Assert.True(HeroImplementation.IsImplemented(ranger));
        Assert.Equal("已完成", HeroImplementation.LabelFor(ranger));

        Hero lethal = db.Find("Lethal_Flash")!;
        Assert.True(HeroImplementation.IsImplemented(lethal));
        Assert.Equal("已完成", HeroImplementation.LabelFor(lethal));

        Hero zealot = db.Find("Zealot_of_War")!;
        Assert.True(HeroImplementation.IsImplemented(zealot));
        Assert.Equal("已完成", HeroImplementation.LabelFor(zealot));

        Hero windStalker = db.Find("Wind_Stalker")!;
        Assert.True(HeroImplementation.IsImplemented(windStalker));
        Assert.Equal("已完成", HeroImplementation.LabelFor(windStalker));

        Hero seething = db.Find("Seething_Silhouette")!;
        Assert.True(HeroImplementation.IsImplemented(seething));
        Assert.Equal("已完成", HeroImplementation.LabelFor(seething));

        Hero thea = db.Find("Wisdom_of_The_Gods")!;
        Assert.True(HeroImplementation.IsImplemented(thea));
        Assert.Equal("已完成", HeroImplementation.LabelFor(thea));

        Hero spacetime = db.Find("Spacetime_Elapse")!;
        Assert.True(HeroImplementation.IsImplemented(spacetime));
        Assert.Equal("已完成", HeroImplementation.LabelFor(spacetime));
    }

    [Fact]
    public void Every_Other_Hero_Is_Marked_Unimplemented()
    {
        HeroDatabase db = HeroDatabase.Default;

        List<Hero> others = db.Heroes.Where(h => !HeroImplementation.IsImplemented(h)).ToList();

        Assert.Equal(20, others.Count);
        Assert.DoesNotContain(others, h => h.Id is "Anger" or "Lethal_Flash" or "Ranger_of_Glory" or "Seething_Silhouette" or "Spacetime_Elapse" or "Wind_Stalker" or "Wisdom_of_The_Gods" or "Zealot_of_War");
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
