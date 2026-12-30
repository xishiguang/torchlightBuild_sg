using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Equipment;
using TorchlightBuild.Core.Items;
using Xunit;

namespace TorchlightBuild.Core.Tests;

public class SlotDefenseAffixTests
{
    private static BuildAffixGroup Group(
        string sourceTab, string badge, EquipmentCategory? category,
        params (string Slot, string Badge, string Text)[] lines)
        => new(
            SourceTab: sourceTab,
            SourceBadge: badge,
            ItemTitle: $"{badge} · 测试",
            ItemSubtitle: category is { } c ? c.DisplayName() : string.Empty,
            AccentHex: "#FFFFFF",
            Lines: lines.Select(l => new BuildAffixLine(l.Slot, l.Badge, "测试词缀", l.Text, IsEmpty: false)).ToList())
        {
            Category = category,
        };

    private static BuildAffixGroup Equip(string badge, EquipmentCategory category, params (string Slot, string Badge, string Text)[] lines)
        => Group("装备", badge, category, lines);

    private static BuildAffixGroup Equip(string badge, params (string Slot, string Badge, string Text)[] lines)
        => Group("装备", badge, null, lines);

    private static BuildAffixGroup Talent(params (string Badge, string Text)[] lines)
        => Group("天赋", "天赋板 1", null, lines.Select((l, i) => ($"天赋 {i + 1}", l.Badge, l.Text)).ToArray());

    private static BuildAffixGroup Talent(string text, string badge = "T1")
        => Talent((badge, text));

    private static BuildAffixList ListOf(params BuildAffixGroup[] groups)
        => new(groups, Array.Empty<BuildAffixTab>(), groups.Length, groups.Sum(g => g.AffixCount), 0);

    private static StatAffixResult Armor(BuildAffixList list)
        => AffixStatCalculator.Calculate(new BuildState(), list)[CalcAffixStatRow.Armor];

    private static StatAffixResult Evasion(BuildAffixList list)
        => AffixStatCalculator.Calculate(new BuildState(), list)[CalcAffixStatRow.Evasion];

    private static ShieldCalculationResult Shield(BuildAffixList list)
        => ShieldCalculator.Calculate(90, list);

    private static BuildAffixGroup ChestWithThreeDefenses()
        => Equip("胸甲", EquipmentCategory.Chest,
            ("固有 1", "", "+200 该装备护甲值"),
            ("固有 2", "", "+100 该装备闪避值"),
            ("固有 3", "", "+50 该装备护盾"));

    [Fact]
    public void DefenseValueFromChest_AppliesToArmorEvasionAndShield_Locally()
    {
        BuildAffixList list = ListOf(ChestWithThreeDefenses(), Talent("+40% 从胸甲获得的防御值"));

        StatAffixResult armor = Armor(list);
        Assert.Equal(280, armor.FlatTotal, 6);       // 200 × 1.40
        Assert.Equal(0, armor.PercentTotal, 6);      // 不进全局百分比
        Assert.Equal("280", armor.ValueText);
        Assert.Contains(armor.Contributions, c => c.CustomLabel == "从胸甲获得" && c.Kind == StatAffixContributionKind.Percent && c.Value == 40);
        Assert.Contains(armor.Contributions, c => c.CustomLabel == "装备基础值" && c.Kind == StatAffixContributionKind.Flat && c.Value == 200);

        StatAffixResult evasion = Evasion(list);
        Assert.Equal(140, evasion.FlatTotal, 6);     // 100 × 1.40
        Assert.Equal(0, evasion.PercentTotal, 6);
        Assert.Contains(evasion.Contributions, c => c.CustomLabel == "从胸甲获得");

        ShieldCalculationResult shield = Shield(list);
        Assert.Equal(70, shield.EquipmentShieldTotal, 6); // 50 × 1.40
        Assert.Equal(0, shield.PercentTotal, 6);
        Assert.Equal(70, shield.MaxShield, 6);
        Assert.Contains(shield.Contributions, c => c.IsLocal && c.CustomLabel == "从胸甲获得" && c.Value == 40);
    }

    [Fact]
    public void ScopedPercent_AddsWithExistingLocalEquipmentPercent()
    {
        var chest = Equip("胸甲", EquipmentCategory.Chest,
            ("固有 1", "", "+200 该装备护甲值"),
            ("前缀 1", "T1", "+100% 该装备护甲值"));
        BuildAffixList list = ListOf(chest, Talent("+40% 从胸甲获得的防御值"));

        StatAffixResult armor = Armor(list);
        Assert.Equal(0, armor.PercentTotal, 6);
        Assert.Equal(480, armor.FlatTotal, 6);       // 200 × (1 + 100% + 40%)
        Assert.Equal("480", armor.ValueText);
        Assert.Contains(armor.Contributions, c => c.CustomLabel == "该装备%" && c.Value == 100);
        Assert.Contains(armor.Contributions, c => c.CustomLabel == "从胸甲获得" && c.Value == 40);
    }

    [Fact]
    public void EvasionFromHelmet_OnlyAffectsHelmetEvasion()
    {
        var helmet = Equip("头盔", EquipmentCategory.Head,
            ("固有 1", "", "+200 该装备护甲值"),
            ("固有 2", "", "+100 该装备闪避值"),
            ("固有 3", "", "+50 该装备护盾"));
        var chest = Equip("胸甲", EquipmentCategory.Chest,
            ("固有 1", "", "+200 该装备护甲值"),
            ("固有 2", "", "+100 该装备闪避值"),
            ("固有 3", "", "+50 该装备护盾"));
        BuildAffixList list = ListOf(helmet, chest, Talent("+50% 从头盔获得的闪避值"));

        Assert.Equal(400, Armor(list).FlatTotal, 6);          // 头盔 200 + 胸甲 200，不被闪避词缀影响
        Assert.Equal(250, Evasion(list).FlatTotal, 6);        // 头盔 100 × 1.5 + 胸甲 100
        Assert.Equal(100, Shield(list).EquipmentShieldTotal, 6); // 50 + 50
        Assert.DoesNotContain(Armor(list).Contributions, c => c.CustomLabel == "从头盔获得");
        Assert.DoesNotContain(Shield(list).Contributions, c => c.CustomLabel == "从头盔获得");
    }

    [Fact]
    public void ShieldValueFromShield_OnlyAffectsShieldSlot()
    {
        var shieldGroup = Equip("武器2", EquipmentCategory.Shield, ("固有 1", "", "+50 该装备护盾"));
        var chest = Equip("胸甲", EquipmentCategory.Chest, ("固有 1", "", "+100 该装备护盾"));
        BuildAffixList list = ListOf(shieldGroup, chest, Talent("+15% 从盾牌获得的护盾值"));

        ShieldCalculationResult shield = Shield(list);
        Assert.Equal(157.5, shield.EquipmentShieldTotal, 6); // 盾牌 50 × 1.15 + 胸甲 100
        Assert.Equal(0, shield.PercentTotal, 6);
        Assert.Equal(157.5, shield.MaxShield, 6);
        Assert.Equal(0, Armor(list).FlatTotal, 6);
        Assert.Equal(0, Evasion(list).FlatTotal, 6);
    }

    [Fact]
    public void DefenseValueFromShield_OnlyAffectsShieldSlot_AndStacksAdditively()
    {
        var shieldGroup = Equip("武器2", EquipmentCategory.Shield,
            ("固有 1", "", "+200 该装备护甲值"),
            ("固有 2", "", "+100 该装备闪避值"),
            ("固有 3", "", "+50 该装备护盾"));
        BuildAffixList list = ListOf(
            shieldGroup,
            Talent("+25% 从盾牌获得的防御值"),
            Talent("+40% 从盾牌获得的防御值"));

        Assert.Equal(0, Armor(list).PercentTotal, 6);
        Assert.Equal(330, Armor(list).FlatTotal, 6);   // 200 × 1.65
        Assert.Equal(165, Evasion(list).FlatTotal, 6); // 100 × 1.65
        ShieldCalculationResult shield = Shield(list);
        Assert.Equal(82.5, shield.EquipmentShieldTotal, 6); // 50 × 1.65
        Assert.Equal(82.5, shield.MaxShield, 6);
        Assert.Equal(0, shield.PercentTotal, 6);
    }

    [Fact]
    public void ExtraScopedDefense_UsesLocalExtraMultiplier_UpperBound_AndMultiplies()
    {
        var shieldGroup = Equip("武器2", EquipmentCategory.Shield,
            ("固有 1", "", "+200 该装备护甲值"),
            ("固有 2", "", "+50 该装备护盾"));
        BuildAffixList list = ListOf(
            shieldGroup,
            Talent("额外 +(46-51)% 从盾牌获得的防御值"),
            Talent("额外 +(46-51)% 从盾牌获得的防御值"));

        StatAffixResult armor = Armor(list);
        Assert.Equal(1.0, armor.ExtraFactor, 6);                 // 不进全局额外乘区
        Assert.Equal(0, armor.PercentTotal, 6);
        Assert.Equal(200 * 1.51 * 1.51, armor.FlatTotal, 6);     // 取上限 51，两条乘算
        Assert.Equal(2, armor.Contributions.Count(c => c.Kind == StatAffixContributionKind.Extra && c.CustomLabel == "从盾牌获得"));

        ShieldCalculationResult shield = Shield(list);
        Assert.Equal(1.0, shield.ExtraFactor, 6);
        Assert.Equal(0, shield.PercentTotal, 6);
        Assert.Equal(50 * 1.51 * 1.51, shield.EquipmentShieldTotal, 6);
        Assert.Equal(50 * 1.51 * 1.51, shield.MaxShield, 6);
    }

    [Fact]
    public void ScopedDefense_WithoutMatchingEquipment_DoesNothing()
    {
        var helmet = Equip("头盔", EquipmentCategory.Head, ("固有 1", "", "+1000 护甲值"));
        BuildAffixList list = ListOf(helmet, Talent("+40% 从胸甲获得的防御值"));

        StatAffixResult armor = Armor(list);
        Assert.Equal(1000, armor.FlatTotal, 6);
        Assert.Equal(0, armor.PercentTotal, 6);
        Assert.Equal(1000, armor.ResultValue, 6);
        Assert.Equal(0, Evasion(list).ResultValue, 6);
        Assert.Equal(0, Shield(list).MaxShield, 6);

        BuildAffixList onlyTalent = ListOf(Talent("+40% 从胸甲获得的防御值"));
        Assert.Equal(0, Armor(onlyTalent).ResultValue, 6);
        Assert.Empty(Armor(onlyTalent).Contributions);
        Assert.Empty(Shield(onlyTalent).Contributions);
    }

    [Fact]
    public void AllArmorDefense_CoversSixArmorSlots_IncludingShield_ExcludesJewelryAndWeapons()
    {
        var groups = new List<BuildAffixGroup>
        {
            Equip("头盔", EquipmentCategory.Head, ("固有 1", "", "+100 该装备护甲值")),
            Equip("胸甲", EquipmentCategory.Chest, ("固有 1", "", "+100 该装备护甲值")),
            Equip("手套", EquipmentCategory.Gloves, ("固有 1", "", "+100 该装备护甲值")),
            Equip("鞋子", EquipmentCategory.Boots, ("固有 1", "", "+100 该装备护甲值")),
            Equip("腰带", EquipmentCategory.Belt, ("固有 1", "", "+100 该装备护甲值")),
            Equip("武器1", EquipmentCategory.Shield, ("固有 1", "", "+100 该装备护甲值")),
            Equip("项链", EquipmentCategory.Necklace, ("固有 1", "", "+100 该装备护甲值")),
            Equip("戒指1", EquipmentCategory.Ring, ("固有 1", "", "+100 该装备护甲值")),
            Equip("戒指2", EquipmentCategory.Ring, ("固有 1", "", "+100 该装备护甲值")),
            Equip("武器2", EquipmentCategory.OneHand, ("固有 1", "", "+100 该装备护甲值")),
            Talent("+(31-35)% 从所有防具获得的防御值"),
        };
        BuildAffixList list = ListOf(groups.ToArray());

        StatAffixResult armor = Armor(list);
        Assert.Equal(6 * 135 + 4 * 100, armor.FlatTotal, 6); // 6 防具部位（含武器1 盾牌）×1.35；项链/戒指1/戒指2/武器2 不变
        Assert.Equal(0, armor.PercentTotal, 6);
        Assert.Equal(6, armor.Contributions.Count(c => c.CustomLabel == "从所有防具获得"));
    }

    [Theory]
    [InlineData("武器1")]
    [InlineData("武器2")]
    public void ShieldScopedAffix_WorksWhicheverWeaponSlotHoldsTheShield(string slotBadge)
    {
        var shieldGroup = Equip(slotBadge, EquipmentCategory.Shield,
            ("固有 1", "", "+200 该装备护甲值"),
            ("固有 2", "", "+50 该装备护盾"));
        BuildAffixList list = ListOf(shieldGroup, Talent("+25% 从盾牌获得的防御值"));

        Assert.Equal(250, Armor(list).FlatTotal, 6);
        Assert.Equal(62.5, Shield(list).EquipmentShieldTotal, 6);
        Assert.Equal(62.5, Shield(list).MaxShield, 6);
    }

    [Fact]
    public void LocalEquipmentPercent_OnlyScalesOwnEquipment_NotGlobalPercentTotal()
    {
        var chest = Equip("胸甲", EquipmentCategory.Chest,
            ("固有 1", "", "+100 该装备护甲值"),
            ("固有 2", "", "+100 该装备闪避值"),
            ("前缀 1", "T1", "+100% 该装备护甲值"),
            ("前缀 2", "T1", "+100% 该装备闪避值"));
        var helmet = Equip("头盔", EquipmentCategory.Head,
            ("固有 1", "", "+100 该装备护甲值"),
            ("固有 2", "", "+100 该装备闪避值"));
        BuildAffixList list = ListOf(chest, helmet);

        StatAffixResult armor = Armor(list);
        Assert.Equal(0, armor.PercentTotal, 6);
        Assert.Equal(300, armor.FlatTotal, 6); // 胸甲 100×2 + 头盔 100
        Assert.Equal("300", armor.ValueText);

        StatAffixResult evasion = Evasion(list);
        Assert.Equal(0, evasion.PercentTotal, 6);
        Assert.Equal(300, evasion.FlatTotal, 6);
    }

    [Fact]
    public void ScopedDefense_RangeUsesUpperBound_AndScalesByTalentPoints()
    {
        var chest = Equip("胸甲", EquipmentCategory.Chest, ("固有 1", "", "+100 该装备护甲值"));
        BuildAffixList list = ListOf(chest, Talent("+(8-10)% 从胸甲获得的防御值", badge: "2/3 点"));

        StatAffixResult armor = Armor(list);
        Assert.Equal(120, armor.FlatTotal, 6); // 10 × 2 点 = 20% → 100 × 1.2
        Assert.Equal(0, armor.PercentTotal, 6);
    }

    [Fact]
    public void RingScopedAffix_TargetsBothRingSlots()
    {
        var ring1 = Equip("戒指1", EquipmentCategory.Ring, ("固有 1", "", "+100 该装备护甲值"));
        var ring2 = Equip("戒指2", EquipmentCategory.Ring, ("固有 1", "", "+100 该装备护甲值"));
        var chest = Equip("胸甲", EquipmentCategory.Chest, ("固有 1", "", "+100 该装备护甲值"));
        BuildAffixList list = ListOf(ring1, ring2, chest, Talent("+20% 从戒指获得的护甲值"));

        Assert.Equal(100 + 120 + 120, Armor(list).FlatTotal, 6);
    }
}
