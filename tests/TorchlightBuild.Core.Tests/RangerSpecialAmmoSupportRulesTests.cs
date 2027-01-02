using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 枪1（荣光游侠）特殊弹药辅助槽：候选库、槽位类型限制、等级 / Tier / roll 配置与去重。
/// </summary>
public class RangerSpecialAmmoSupportRulesTests
{
    private static readonly SkillDatabase Db = SkillDatabase.Default;

    [Fact]
    public void Candidates_Are_Filtered_By_Projectile_Compatibility_And_Slot_Kind()
    {
        IReadOnlyList<Skill> normal = RangerSpecialAmmoSupportRules.CandidatesFor(0, Db);
        IReadOnlyList<Skill> normalSlot2 = RangerSpecialAmmoSupportRules.CandidatesFor(1, Db);
        IReadOnlyList<Skill> specialAllowed = RangerSpecialAmmoSupportRules.CandidatesFor(2, Db);

        Assert.NotEmpty(normal);
        Assert.Equal(normal.Select(s => s.Id), normalSlot2.Select(s => s.Id));
        Assert.NotEmpty(specialAllowed);
        Assert.True(specialAllowed.Count > normal.Count);

        Assert.All(normal, s => Assert.False(s.IsSpecialSupport));
        Assert.All(normal, s => Assert.True(RangerSpecialAmmoSupportRules.CanSupportSomeProjectileSkill(s, Db)));
        Assert.All(specialAllowed, s => Assert.True(RangerSpecialAmmoSupportRules.CanSupportSomeProjectileSkill(s, Db)));
        Assert.Contains(specialAllowed, s => s.IsMagnificentSupport);
        Assert.Contains(specialAllowed, s => s.IsNobleSupport);

        // 不能辅助任何投射物技能的专属辅助不得进入候选库
        Skill nonProjectileSpecial = Db.SupportSkills.First(s =>
            s.IsSpecialSupport && !RangerSpecialAmmoSupportRules.CanSupportSomeProjectileSkill(s, Db));
        Assert.DoesNotContain(specialAllowed, s => s.Id == nonProjectileSpecial.Id);
    }

    [Fact]
    public void IsEligible_Rejects_Wrong_Slot_Kind_And_Non_Support()
    {
        Skill normalSupport = RangerSpecialAmmoSupportRules.CandidatesFor(0, Db)[0];
        Skill specialSupport = RangerSpecialAmmoSupportRules.CandidatesFor(2, Db).First(s => s.IsSpecialSupport);
        Skill active = Db.ActiveSkills[0];

        Assert.True(RangerSpecialAmmoSupportRules.IsEligible(0, normalSupport, Db));
        Assert.True(RangerSpecialAmmoSupportRules.IsEligible(2, normalSupport, Db));
        Assert.True(RangerSpecialAmmoSupportRules.IsEligible(2, specialSupport, Db));
        Assert.False(RangerSpecialAmmoSupportRules.IsEligible(0, specialSupport, Db));
        Assert.False(RangerSpecialAmmoSupportRules.IsEligible(1, specialSupport, Db));
        Assert.False(RangerSpecialAmmoSupportRules.IsEligible(-1, normalSupport, Db));
        Assert.False(RangerSpecialAmmoSupportRules.IsEligible(3, normalSupport, Db));
        Assert.False(RangerSpecialAmmoSupportRules.IsEligible(2, active, Db));
    }

    [Fact]
    public void Loadout_Enforces_Eligibility_Duplicates_And_Resets_Per_Slot_Config()
    {
        var loadout = new SkillLoadout(Db);
        IReadOnlyList<Skill> normal = RangerSpecialAmmoSupportRules.CandidatesFor(0, Db);
        IReadOnlyList<Skill> specialAllowed = RangerSpecialAmmoSupportRules.CandidatesFor(2, Db);
        Skill first = normal[0];
        Skill second = normal.Count > 1 ? normal[1] : normal[0];
        Skill special = specialAllowed.First(s => s.IsSpecialSupport);

        loadout.SetRangerAmmoSupport(0, first.Id);
        loadout.SetRangerAmmoSupportLevel(0, 12);
        Assert.Equal(first.Id, loadout.GetRangerAmmoSupport(0));
        Assert.Equal(12, loadout.GetRangerAmmoSupportLevel(0));

        Assert.Throws<ArgumentException>(() => loadout.SetRangerAmmoSupport(0, special.Id));
        Assert.Throws<ArgumentException>(() => loadout.SetRangerAmmoSupport(1, first.Id));
        Assert.Throws<ArgumentException>(() => loadout.SetRangerAmmoSupport(2, "Leap_Attack"));

        loadout.SetRangerAmmoSupport(2, special.Id);
        Assert.Equal(special.Id, loadout.GetRangerAmmoSupport(2));
        Assert.Equal(SkillLoadout.DefaultLevelFor(special), loadout.GetRangerAmmoSupportLevel(2));
        Assert.Equal(special.DefaultTier, loadout.GetRangerAmmoSupportTier(2));
        Assert.True(loadout.IsRangerAmmoSupportUsed(1, special.Id));
        Assert.False(loadout.IsRangerAmmoSupportUsed(2, special.Id));

        loadout.SetRangerAmmoSupportTier(2, special.MaxTier);
        loadout.SetRangerAmmoSupportRolls(2, new[] { 0.5 });
        Assert.Equal(new[] { 0.5 }, loadout.GetRangerAmmoSupportRolls(2));

        // 重新装配同一槽会重置等级 / Tier / roll
        loadout.SetRangerAmmoSupport(2, second.Id);
        Assert.Equal(second.Id, loadout.GetRangerAmmoSupport(2));
        Assert.Equal(SkillLoadout.DefaultSupportTier, loadout.GetRangerAmmoSupportTier(2));
        Assert.Empty(loadout.GetRangerAmmoSupportRolls(2));

        loadout.SetRangerAmmoSupport(0, null);
        Assert.Null(loadout.GetRangerAmmoSupport(0));
        loadout.ClearRangerAmmoSupports();
        Assert.All(Enumerable.Range(0, RangerSpecialAmmoSupportRules.TotalSlotCount),
            slot => Assert.Null(loadout.GetRangerAmmoSupport(slot)));
    }
}
