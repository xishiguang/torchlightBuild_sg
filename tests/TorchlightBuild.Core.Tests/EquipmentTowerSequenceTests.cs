using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Equipment;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>武器高塔序列词条选择 & 魔力封印保留基础回归（2026-12-31）。</summary>
public class EquipmentTowerSequenceTests
{
    private static BuildAffixList ListOf(params string[] texts)
    {
        var lines = texts.Select(t => new BuildAffixLine("前缀 1", "T1", "测试", t, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("天赋", "核心天赋", "测试", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    [Fact]
    public void WeaponTowerSequence_FiltersByWeaponType_AndAppearsInAffixList()
    {
        var state = new BuildState();
        EquipmentInstance claw = state.Equipment.Add("claw");
        Assert.True(state.Equipment.Equip(claw.InstanceId, EquipmentLoadout.Weapon1Slot));

        TowerSequenceAffixDefinition matching = TowerSequenceAffixDatabase.Default.AllAffixes
            .First(a => a.Sources.Contains(claw.Definition.Name, StringComparer.Ordinal));
        TowerSequenceAffixDefinition nonMatching = TowerSequenceAffixDatabase.Default.AllAffixes
            .First(a => !a.Sources.Contains(claw.Definition.Name, StringComparer.Ordinal));

        Assert.False(claw.SetTowerSequenceAffix(nonMatching));
        Assert.True(claw.SetTowerSequenceAffix(matching));
        Assert.Same(matching, claw.TowerSequenceAffix);

        BuildAffixList list = BuildAffixListBuilder.Build(state);
        BuildAffixGroup weaponGroup = list.Groups.Single(g => g.SourceBadge == EquipmentLoadout.SlotName(EquipmentLoadout.Weapon1Slot));
        Assert.Contains(weaponGroup.Lines, l => l.SlotLabel == "序列" && l.Text == matching.Text);

        Assert.True(claw.ClearTowerSequenceAffix());
        Assert.Null(claw.TowerSequenceAffix);
    }

    [Fact]
    public void BeltBlendingRitual_OnlyBelt_AndAppearsInAffixList()
    {
        var state = new BuildState();
        EquipmentInstance belt = state.Equipment.Add("belt");
        Assert.True(state.Equipment.Equip(belt.InstanceId, EquipmentLoadout.BeltSlot));
        EquipmentInstance claw = state.Equipment.Add("claw");

        BlendingRitualAffixDefinition affix = BlendingRitualsDatabase.Default.Affixes[0];
        Assert.True(belt.SetBlendingRitualAffix(affix));
        Assert.False(claw.SetBlendingRitualAffix(affix));
        Assert.Same(affix, belt.BlendingRitualAffix);

        BuildAffixList list = BuildAffixListBuilder.Build(state);
        BuildAffixGroup beltGroup = list.Groups.Single(g => g.SourceBadge == EquipmentLoadout.SlotName(EquipmentLoadout.BeltSlot));
        Assert.Contains(beltGroup.Lines, l => l.SlotLabel == "调香" && l.Text == affix.Text);
        Assert.True(belt.ClearBlendingRitualAffix());
        Assert.Null(belt.BlendingRitualAffix);
    }

    [Fact]
    public void ManaSeal_AppliesCompensation_AndConvertsToLifeWithSealConversion()
    {
        var passive = new[] { new PassiveSkillReservationInput("Fearless", 20, Array.Empty<(string, int)>()) };
        BuildAffixList list = ListOf("+50% 魔力封印补偿");
        ManaSealResult result = ManaSealCalculator.Calculate(list, passive, maxMana: 1000, maxLife: 2000);
        // Fearless 固定保留 50% → 50 / 1.5 = 33.333% → 1000 × 33.333% = 333.33
        Assert.Equal(1000 * (50.0 / 1.5) / 100.0, result.ReservedMana, 2);
        Assert.Equal(0, result.ReservedLife, 6);

        var converted = new[]
        {
            new PassiveSkillReservationInput("Fearless", 20, new[] { ("Seal_Conversion", 20) }),
        };
        ManaSealResult life = ManaSealCalculator.Calculate(ListOf(), converted, maxMana: 1000, maxLife: 2000);
        Assert.Equal(0, life.ReservedMana, 6);
        Assert.True(life.ReservedLife > 0);
    }
}
