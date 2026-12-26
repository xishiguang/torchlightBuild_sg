using TorchlightBuild.Core;
using TorchlightBuild.Core.Affix;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>测试用词条构造辅助。</summary>
internal static class AffixTestData
{
    /// <summary>标准 5 档区间：t0+ [30,34]、t0 [24,28]、t1 [18,22]、t2 [14,16]、t3 [10,12]。</summary>
    public static IReadOnlyDictionary<AffixTier, AffixRange> FullTiers() => new Dictionary<AffixTier, AffixRange>
    {
        [AffixTier.T0Plus] = new(30, 34),
        [AffixTier.T0] = new(24, 28),
        [AffixTier.T1] = new(18, 22),
        [AffixTier.T2] = new(14, 16),
        [AffixTier.T3] = new(10, 12),
    };

    public static AffixDefinition Def(
        string id = "test.str",
        string name = "力量",
        string stat = StatKeys.Strength,
        AffixKind kind = AffixKind.Normal,
        AffixValueType valueType = AffixValueType.Flat,
        IEnumerable<string>? tags = null)
        => new(id, name, stat, kind, valueType, tags ?? new[] { AffixTags.Equipment }, FullTiers());
}

public class AffixDefinitionTests
{
    [Fact]
    public void Ctor_MissingTier_ThrowsWithMissingTierName()
    {
        Dictionary<AffixTier, AffixRange> tiers = AffixTestData.FullTiers().ToDictionary(kv => kv.Key, kv => kv.Value);
        tiers.Remove(AffixTier.T2);

        ArgumentException ex = Assert.Throws<ArgumentException>(() =>
            new AffixDefinition("x", "力量", StatKeys.Strength, AffixKind.Normal, AffixValueType.Flat, new[] { AffixTags.Equipment }, tiers));

        Assert.Contains("t2", ex.Message);
    }

    [Fact]
    public void Ctor_ExtraAffixMustBePercent()
    {
        ArgumentException ex = Assert.Throws<ArgumentException>(() =>
            AffixTestData.Def(kind: AffixKind.Extra, valueType: AffixValueType.Flat));

        Assert.Contains("额外词条", ex.Message);
    }

    [Fact]
    public void Ctor_UnknownTag_Throws()
    {
        ArgumentException ex = Assert.Throws<ArgumentException>(() =>
            AffixTestData.Def(tags: new[] { "不存在的标签" }));

        Assert.Contains("不存在的标签", ex.Message);
    }

    [Fact]
    public void Ctor_NoTags_Throws()
    {
        Assert.Throws<ArgumentException>(() => AffixTestData.Def(tags: Array.Empty<string>()));
    }

    [Fact]
    public void Ctor_EmptyIdOrStat_Throws()
    {
        Assert.Throws<ArgumentException>(() => AffixTestData.Def(id: " "));
        Assert.Throws<ArgumentException>(() => AffixTestData.Def(stat: ""));
    }

    [Fact]
    public void TierDisplayNames_AreLowercaseLabelsInQualityOrder()
    {
        string[] names = AffixTiers.All.Select(t => t.DisplayName()).ToArray();

        Assert.Equal(new[] { "t0+", "t0", "t1", "t2", "t3" }, names);
    }

    [Fact]
    public void RollAt_MapsRatioZeroToOneOntoRangeEndpoints()
    {
        AffixDefinition def = AffixTestData.Def();

        Assert.Equal(30, def.RollAt(AffixTier.T0Plus, 0).Value, 6);
        Assert.Equal(34, def.RollAt(AffixTier.T0Plus, 1).Value, 6);
        Assert.Equal(32, def.RollAt(AffixTier.T0Plus, 0.5).Value, 6);
        Assert.Equal(10, def.RollAt(AffixTier.T3, 0).Value, 6);
    }

    [Fact]
    public void Roll_RandomValues_AlwaysStayWithinTierRange()
    {
        AffixDefinition def = AffixTestData.Def();
        var random = new Random(20261226);

        for (int i = 0; i < 200; i++)
        {
            RolledAffix rolled = def.Roll(AffixTier.T1, random);

            Assert.Equal(AffixTier.T1, rolled.Tier);
            Assert.InRange(rolled.Value, 18, 22);
            Assert.Equal(StatKeys.Strength, rolled.Stat);
            Assert.Equal(AffixKind.Normal, rolled.Kind);
        }
    }

    [Fact]
    public void RolledAffix_ValueOutsideTierRange_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RolledAffix(AffixTestData.Def(), AffixTier.T3, 99));
    }

    [Fact]
    public void SeedLibrary_HigherTierNeverRollsLowerThanLowerTier()
    {
        AffixLibrary library = AffixLibrary.CreateWithSeedData();

        foreach (AffixDefinition def in library.All)
        {
            for (int i = 0; i + 1 < AffixTiers.All.Count; i++)
            {
                AffixRange better = def.RangeOf(AffixTiers.All[i]);
                AffixRange worse = def.RangeOf(AffixTiers.All[i + 1]);

                Assert.True(
                    better.Min >= worse.Min && better.Max >= worse.Max,
                    $"{def.Id}：{AffixTiers.All[i].DisplayName()} 的区间应不低于 {AffixTiers.All[i + 1].DisplayName()}");
            }
        }
    }
}

public class AffixLibraryTests
{
    private static readonly AffixLibrary Seed = AffixLibrary.CreateWithSeedData();

    [Fact]
    public void SeedLibrary_EveryAffixHasAllFiveTiers_AndCoversEveryTier()
    {
        Assert.NotEmpty(Seed.All);
        Assert.All(Seed.All, d => Assert.Equal(5, d.TierRanges.Count));

        foreach (AffixTier tier in AffixTiers.All)
        {
            Assert.Contains(Seed.All, d => d.TierRanges.ContainsKey(tier));
        }
    }

    [Fact]
    public void SeedLibrary_CoversEverySourceTag()
    {
        foreach (string tag in new[]
                 {
                     AffixTags.Reminiscence, AffixTags.Equipment, AffixTags.Talent,
                     AffixTags.Divinity, AffixTags.Destiny, AffixTags.Pet,
                 })
        {
            Assert.NotEmpty(Seed.FindByTag(tag));
        }

        // 装备位置标签示例：匕首、法杖
        Assert.NotEmpty(Seed.FindByTag(AffixTags.Dagger));
        Assert.NotEmpty(Seed.FindByTag(AffixTags.Staff));
    }

    [Fact]
    public void FindEligible_StaffItem_ShowsGenericAndStaffAffixes_Only()
    {
        IReadOnlyList<AffixDefinition> eligible = Seed.FindEligible(new[] { AffixTags.Equipment, AffixTags.Staff });
        List<string> ids = eligible.Select(d => d.Id).ToList();

        Assert.Contains("equip.strength", ids);                       // 通用装备词条
        Assert.Contains("equip.staff.spell-damage.percent", ids);     // 法杖专属
        Assert.DoesNotContain("equip.dagger.crit-chance", ids);       // 匕首专属不应出现
        Assert.DoesNotContain("talent.damage.percent", ids);          // 天赋来源不应出现
        Assert.DoesNotContain("reminiscence.extra-damage.percent", ids);
        Assert.DoesNotContain("pet.extra-damage.percent", ids);
    }

    [Fact]
    public void FindEligible_DaggerItem_ShowsDaggerAffix_NotStaffAffix()
    {
        List<string> ids = Seed.FindEligible(new[] { AffixTags.Equipment, AffixTags.Dagger })
            .Select(d => d.Id)
            .ToList();

        Assert.Contains("equip.dagger.crit-chance", ids);
        Assert.DoesNotContain("equip.staff.spell-damage.percent", ids);
    }

    [Fact]
    public void FindEligible_EachSourceContainer_OnlyGetsAffixesCarryingThatSourceTag()
    {
        foreach (string source in new[]
                 {
                     AffixTags.Reminiscence, AffixTags.Talent, AffixTags.Divinity,
                     AffixTags.Destiny, AffixTags.Pet,
                 })
        {
            IReadOnlyList<AffixDefinition> eligible = Seed.FindEligible(new[] { source });

            Assert.NotEmpty(eligible);
            Assert.All(eligible, d => Assert.Contains(source, d.Tags));
        }
    }

    [Fact]
    public void FindEligible_UnknownContainerTag_Throws()
    {
        Assert.Throws<ArgumentException>(() => Seed.FindEligible(new[] { "不存在的标签" }));
    }

    [Fact]
    public void MultiTagAffix_OnlyMatchesContainersOfEveryDeclaredGroup()
    {
        // 同时带来源标签（追忆）与位置标签（法杖）的词条：只能进入“法杖”容器，不能进入通用装备容器
        var multiTag = new AffixDefinition(
            "test.multi",
            "追忆·法杖专属",
            StatKeys.Damage,
            AffixKind.Normal,
            AffixValueType.Percent,
            new[] { AffixTags.Reminiscence, AffixTags.Staff },
            AffixTestData.FullTiers());

        Assert.True(multiTag.IsEligibleFor(new[] { AffixTags.Reminiscence }));
        Assert.True(multiTag.IsEligibleFor(new[] { AffixTags.Reminiscence, AffixTags.Staff }));
        Assert.False(multiTag.IsEligibleFor(new[] { AffixTags.Equipment, AffixTags.Staff }));
        Assert.False(multiTag.IsEligibleFor(new[] { AffixTags.Equipment, AffixTags.Dagger }));
    }

    [Fact]
    public void Import_DuplicateId_Throws_AndWritesNothingFromTheBatch()
    {
        var library = new AffixLibrary();
        library.Add(AffixTestData.Def(id: "dup"));

        Assert.Throws<InvalidOperationException>(() =>
            library.Import(new[] { AffixTestData.Def(id: "ok"), AffixTestData.Def(id: "dup") }));

        Assert.Equal(1, library.Count);
        Assert.Null(library.Find("ok"));
    }

    [Fact]
    public void Find_ByStatAndKind_ReturnsExpectedAffixes()
    {
        Assert.All(Seed.FindByStat(StatKeys.PetDamage), d => Assert.Equal(StatKeys.PetDamage, d.Stat));
        Assert.Contains(Seed.FindByKind(AffixKind.Extra), d => d.Id == "reminiscence.extra-damage.percent");
        Assert.All(Seed.FindByKind(AffixKind.Extra), d => Assert.Equal(AffixValueType.Percent, d.ValueType));
        Assert.Null(Seed.Find("does.not.exist"));
    }
}
