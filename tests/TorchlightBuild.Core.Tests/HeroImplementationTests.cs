using TorchlightBuild.Core.Heroes;
using Xunit;

namespace TorchlightBuild.Core.Tests;

public class HeroImplementationTests
{
    [Fact]
    public void Anger_Ranger_LethalFlash_Zealot_WindStalker_Seething_And_WisdomOfTheGods_Are_Marked_Implemented()
    {
        HeroDatabase db = HeroDatabase.Default;

        Assert.Equal(new[] { "Anger", "Blasphemer", "Dance_of_the_Deep", "Flame_of_Pleasure", "Frostbitten_Heart", "Ice-Fire_Fusion", "Incarnation_of_the_Gods", "Lethal_Flash", "Licorice_Note", "Lightning_Shadow", "Ranger_of_Glory", "Seething_Silhouette", "Sing_with_the_Tide", "Spacetime_Elapse", "Spacetime_Illusion", "The_Ultimate_One", "Vendettas_Sting", "Wind_Stalker", "Wisdom_of_The_Gods", "Zealot_of_War" }, HeroImplementation.ImplementedHeroIds.OrderBy(id => id, StringComparer.Ordinal));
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

        Hero illusion = db.Find("Spacetime_Illusion")!;
        Assert.True(HeroImplementation.IsImplemented(illusion));
        Assert.Equal("已完成", HeroImplementation.LabelFor(illusion));

        foreach (string selenaId in new[] { "Sing_with_the_Tide", "Dance_of_the_Deep" })
        {
            Hero selena = db.Find(selenaId)!;
            Assert.True(HeroImplementation.IsImplemented(selena));
            Assert.Equal("已完成", HeroImplementation.LabelFor(selena));
        }

        Hero sage = db.Find("Licorice_Note")!;
        Assert.True(HeroImplementation.IsImplemented(sage));
        Assert.Equal("已完成", HeroImplementation.LabelFor(sage));

        foreach (string gemmaId in new[] { "Flame_of_Pleasure", "Frostbitten_Heart", "Ice-Fire_Fusion" })
        {
            Hero gemma = db.Find(gemmaId)!;
            Assert.True(HeroImplementation.IsImplemented(gemma));
            Assert.Equal("已完成", HeroImplementation.LabelFor(gemma));
        }

        foreach (string oracleId in new[] { "Incarnation_of_the_Gods", "Blasphemer" })
        {
            Hero oracle = db.Find(oracleId)!;
            Assert.True(HeroImplementation.IsImplemented(oracle));
            Assert.Equal("已完成", HeroImplementation.LabelFor(oracle));
        }

        Hero ultimateOne = db.Find("The_Ultimate_One")!;
        Assert.True(HeroImplementation.IsImplemented(ultimateOne));
        Assert.Equal("已完成", HeroImplementation.LabelFor(ultimateOne));

        foreach (string ericaId in new[] { "Lightning_Shadow", "Vendettas_Sting" })
        {
            Hero erica = db.Find(ericaId)!;
            Assert.True(HeroImplementation.IsImplemented(erica));
            Assert.Equal("已完成", HeroImplementation.LabelFor(erica));
        }
    }

    [Fact]
    public void Every_Other_Hero_Is_Marked_Unimplemented()
    {
        HeroDatabase db = HeroDatabase.Default;

        List<Hero> others = db.Heroes.Where(h => !HeroImplementation.IsImplemented(h)).ToList();

        Assert.Equal(8, others.Count);
        Assert.DoesNotContain(others, h => h.Id is "Anger" or "Blasphemer" or "Flame_of_Pleasure" or "Frostbitten_Heart" or "Ice-Fire_Fusion" or "Incarnation_of_the_Gods" or "Lethal_Flash" or "Licorice_Note" or "Lightning_Shadow" or "Ranger_of_Glory" or "Dance_of_the_Deep" or "Seething_Silhouette" or "Sing_with_the_Tide" or "Spacetime_Elapse" or "Spacetime_Illusion" or "The_Ultimate_One" or "Vendettas_Sting" or "Wind_Stalker" or "Wisdom_of_The_Gods" or "Zealot_of_War");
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
