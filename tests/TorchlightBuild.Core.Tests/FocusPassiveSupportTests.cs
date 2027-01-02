using TorchlightBuild.Core.Skills;
using TorchlightBuild.Core.Talents;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 贯注技能在被动栏时的辅助技能候选（2027-01-02 用户口径）：
/// 除贯注专属辅助外，也可选择法术或攻击技能对应的辅助技能（如 过载、附加火焰伤害、连续攻击）。
/// </summary>
public class FocusPassiveSupportTests
{
    private static Skill Find(string id)
        => SkillDatabase.Default.Find(id) ?? throw new InvalidOperationException($"技能不存在：{id}");

    [Theory]
    [InlineData("Flame_Focus", "Overload")]
    [InlineData("Precise_Flame_Focus", "Added_Fire_Damage")]
    [InlineData("Flame_Focus", "Elemental_Impact")]
    [InlineData("Ice_Focus", "Overload")]
    [InlineData("Corrosion_Focus", "Added_Fire_Damage")]
    [InlineData("Acuteness_Focus", "Multistrike")]
    [InlineData("Acuteness_Focus", "Added_Physical_Damage")]
    [InlineData("Thunder_Focus", "Multistrike")]
    public void PassiveFocusSkill_CanUseSpellOrAttackSupports(string focusId, string supportId)
    {
        Skill focus = Find(focusId);
        Skill support = Find(supportId);
        Assert.True(TalentUnlockRules.IsFocusSkill(focus));
        Assert.True(SkillSupportRules.CanSupport(focus, support), $"{focusId} 应可选 {supportId}");
        Assert.True(SkillSupportRules.CanEquipInSlot(focus, support, 0));
    }

    [Fact]
    public void PassiveFocusSkill_StillRespectsBoundAndExclusiveSlotRules()
    {
        Skill flame = Find("Flame_Focus");
        Skill ice = Find("Ice_Focus");
        Skill flint = Find("Flame_Focus_Flint_Magnificent");

        Assert.True(SkillSupportRules.CanSupport(flame, flint));
        Assert.False(SkillSupportRules.CanSupport(ice, flint), "熔火贯注专属辅助不可用于寒冰贯注");
        Assert.False(SkillSupportRules.CanEquipInSlot(flame, flint, 0), "华贵专属辅助仅限第 3 槽");
        Assert.True(SkillSupportRules.CanEquipInSlot(flame, flint, SkillSupportRules.MagnificentSupportSlotIndex));
    }

    [Fact]
    public void SkillLoadout_AcceptsSpellSupportOnPassiveFocusRow()
    {
        var loadout = new SkillLoadout();
        loadout.SetSkill(isPassive: true, row: 0, "Flame_Focus");

        loadout.SetSupport(isPassive: true, row: 0, slot: 0, "Added_Fire_Damage");
        loadout.SetSupport(isPassive: true, row: 0, slot: 1, "Overload");

        Assert.Equal("Added_Fire_Damage", loadout.GetSupport(isPassive: true, row: 0, slot: 0));
        Assert.Equal("Overload", loadout.GetSupport(isPassive: true, row: 0, slot: 1));
    }
}
