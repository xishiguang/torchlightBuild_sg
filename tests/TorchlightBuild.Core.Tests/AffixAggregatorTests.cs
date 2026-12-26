using TorchlightBuild.Core;
using TorchlightBuild.Core.Affix;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>校验词条聚合规则：普通词条同名相加、额外词条相乘，以及最终值的套用公式。</summary>
public class AffixAggregatorTests
{
    private static readonly AffixLibrary Library = AffixLibrary.CreateWithSeedData();

    private static AffixDefinition D(string id) => Library.Find(id) ?? throw new InvalidOperationException($"种子词条库缺少 {id}");

    [Fact]
    public void Aggregate_NormalFlatAffixesOnSameStat_AreSummed()
    {
        // 两条“力量”普通词条（同一属性键，即同名）→ 固定值相加
        var affixes = new[]
        {
            new RolledAffix(D("equip.strength"), AffixTier.T0, 25),
            new RolledAffix(D("equip.strength"), AffixTier.T1, 20),
        };

        AffixTotals totals = AffixAggregator.Aggregate(affixes);
        StatTotal strength = totals.For(StatKeys.Strength)!;

        Assert.Equal(45, strength.FlatBonus, 6);
        Assert.Equal(0, strength.IncreasedPercentSum, 6);
        Assert.Equal(1.0, strength.ExtraMultiplier, 6);
        Assert.Equal(2, strength.Contributions.Count);
        Assert.Equal(145, totals.Apply(StatKeys.Strength, 100), 6);
    }

    [Fact]
    public void Aggregate_FlatPercentAndExtra_CombinePerFormula()
    {
        // 最大生命：固定值 150（装备 t0+）；百分比 10（装备 t0）+ 8（天赋 t1）；额外 10%（神格 t0）
        // (1000 + 150) × (1 + 18%) × (1 + 10%) = 1491.7
        var affixes = new[]
        {
            new RolledAffix(D("equip.life.flat"), AffixTier.T0Plus, 150),
            new RolledAffix(D("equip.life.percent"), AffixTier.T0, 10),
            new RolledAffix(D("talent.life.percent"), AffixTier.T1, 8),
            new RolledAffix(D("divinity.extra-life.percent"), AffixTier.T0, 10),
        };

        AffixTotals totals = AffixAggregator.Aggregate(affixes);
        StatTotal life = totals.For(StatKeys.MaxLife)!;

        Assert.Equal(150, life.FlatBonus, 6);
        Assert.Equal(18, life.IncreasedPercentSum, 6);
        Assert.Equal(1.10, life.ExtraMultiplier, 6);
        Assert.Equal((1000 + 150) * 1.18 * 1.10, totals.Apply(StatKeys.MaxLife, 1000), 6);
        Assert.Equal(4, life.Contributions.Count);
    }

    [Fact]
    public void Aggregate_MultipleExtraAffixesOnSameStat_MultiplyTogether()
    {
        // 伤害：普通百分比 16（天赋 t0）；额外 10%（追忆 t0）与额外 12%（追忆 t0+）
        // 额外乘区 = 1.10 × 1.12；最终 = 100 × 1.16 × 1.10 × 1.12
        var affixes = new[]
        {
            new RolledAffix(D("talent.damage.percent"), AffixTier.T0, 16),
            new RolledAffix(D("reminiscence.extra-damage.percent"), AffixTier.T0, 10),
            new RolledAffix(D("reminiscence.extra-damage.percent"), AffixTier.T0Plus, 12),
        };

        AffixTotals totals = AffixAggregator.Aggregate(affixes);
        StatTotal damage = totals.For(StatKeys.Damage)!;

        Assert.Equal(0, damage.FlatBonus, 6);
        Assert.Equal(16, damage.IncreasedPercentSum, 6);
        Assert.Equal(1.10 * 1.12, damage.ExtraMultiplier, 6);
        Assert.Equal(100 * 1.16 * 1.10 * 1.12, totals.Apply(StatKeys.Damage, 100), 6);
    }

    [Fact]
    public void Aggregate_ExtraWithoutNormal_StillAppliesAsMultiplier()
    {
        // 只有额外词条：100 × (1 + 11%) = 111
        var affixes = new[] { new RolledAffix(D("pet.extra-damage.percent"), AffixTier.T0, 11) };

        AffixTotals totals = AffixAggregator.Aggregate(affixes);

        Assert.Equal(111, totals.Apply(StatKeys.PetDamage, 100), 6);
    }

    [Fact]
    public void Aggregate_DifferentStats_AreIndependentBuckets()
    {
        // 宠物伤害：天命（普通 18%）+ 宠物（额外 11%），不影响角色“伤害”
        var affixes = new[]
        {
            new RolledAffix(D("destiny.pet-damage.percent"), AffixTier.T0, 18),
            new RolledAffix(D("pet.extra-damage.percent"), AffixTier.T0, 11),
        };

        AffixTotals totals = AffixAggregator.Aggregate(affixes);

        Assert.Equal(1, totals.StatCount);
        Assert.Equal(100 * 1.18 * 1.11, totals.Apply(StatKeys.PetDamage, 100), 6);
        Assert.Null(totals.For(StatKeys.Damage));
        Assert.Equal(100, totals.Apply(StatKeys.Damage, 100), 6);
    }

    [Fact]
    public void Aggregate_Empty_ReturnsEmptyTotals()
    {
        AffixTotals totals = AffixAggregator.Aggregate(Array.Empty<RolledAffix>());

        Assert.Equal(0, totals.StatCount);
        Assert.Equal(123, totals.Apply(StatKeys.Strength, 123), 6);
        Assert.Empty(totals.ByStat);
    }

    [Fact]
    public void Aggregate_NullInputs_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => AffixAggregator.Aggregate(null!));
        Assert.Throws<ArgumentException>(() => AffixAggregator.Aggregate(new RolledAffix[] { null! }));
    }
}
