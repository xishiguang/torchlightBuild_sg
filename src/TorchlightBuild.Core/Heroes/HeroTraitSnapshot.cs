namespace TorchlightBuild.Core.Heroes;

/// <summary>英雄特性的不可变快照（供后台计算线程使用，不访问可变的 HeroTraitSelection）。</summary>
public sealed record HeroTraitSnapshot(
    string HeroId,
    string HeroName,
    string TraitName,
    int CharacterLevel,
    int BaseTraitRank,
    double Rage,
    bool IsBerserk,
    IReadOnlyList<HeroTraitSnapshotEntry> ActiveTraits)
{
    public bool IsAnger => string.Equals(HeroId, "Anger", StringComparison.Ordinal);

    public int RankOf(string traitId)
    {
        foreach (HeroTraitSnapshotEntry entry in ActiveTraits)
        {
            if (string.Equals(entry.Trait.Id, traitId, StringComparison.Ordinal))
            {
                return entry.Rank;
            }
        }

        return 0;
    }

    public bool HasActiveTrait(string traitId) => RankOf(traitId) > 0;
}

public sealed record HeroTraitSnapshotEntry(HeroTrait Trait, int Rank);
