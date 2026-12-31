using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Equipment;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.PactSpirits;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 光环效果对光环技能效果数值的加成：
/// 通用「光环效果」与专属「X% 技能名光环效果」按普通提高相加后乘通用额外乘区；
/// 光环技能效果行的数值按实际光环效果 ÷ 100 放大；「不受光环效果影响」/「光环效果」行原样保留；激发技能不享受。
/// </summary>
public class AuraEffectBonusTests
{
    private static BuildAffixList ListOf(params (string Text, string Badge)[] items)
    {
        var group = new BuildAffixGroup(
            SourceTab: "装备",
            SourceBadge: "测试",
            ItemTitle: "测试装备",
            ItemSubtitle: "",
            AccentHex: "#FFFFFF",
            Lines: items
                .Select(i => new BuildAffixLine("词缀", i.Badge, "测试词缀", i.Text, IsEmpty: false))
                .ToList());
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, group.AffixCount, 0);
    }

    [Fact]
    public void ScaleText_ScalesEffectValues_KeepsConditionArguments_AndSkipsImmuneLines()
    {
        Assert.Equal("额外 +68.25% 物理伤害", AuraEffectBonus.ScaleText("额外 +45.5% 物理伤害", 1.5));
        Assert.Equal("近战技能 +91.5% 暴击值", AuraEffectBonus.ScaleText("近战技能 +61% 暴击值", 1.5));
        Assert.Equal("+3300 闪避值", AuraEffectBonus.ScaleText("+2200 闪避值", 1.5));
        Assert.Equal("+3 生命每秒自然回复", AuraEffectBonus.ScaleText("+2 生命每秒自然回复", 1.5));
        Assert.Equal("+45 每秒施加加剧值", AuraEffectBonus.ScaleText("+30 每秒施加加剧值", 1.5));
        Assert.Equal("+7.5 魔力每秒自然回复", AuraEffectBonus.ScaleText("+5 魔力每秒自然回复", 1.5));
        Assert.Equal("额外 -18% 受到的元素伤害", AuraEffectBonus.ScaleText("额外 -12% 受到的元素伤害", 1.5));
        Assert.Equal("10 米内至少有 8 个敌人时，+30% 技能范围", AuraEffectBonus.ScaleText("10 米内至少有 8 个敌人时，+20% 技能范围", 1.5));
        Assert.Equal("自身击败敌人时获得 1 层增益；击中劲敌时 +60% 几率获得 5 层增益",
            AuraEffectBonus.ScaleText("自身击败敌人时获得 1 层增益；击中劲敌时 +40% 几率获得 5 层增益", 1.5));
        Assert.Equal("每秒自然回复 3% 生命", AuraEffectBonus.ScaleText("每秒自然回复 2% 生命", 1.5));

        // 含「不受光环效果影响」或「光环效果」的行原样保留
        Assert.Equal("+25% 召唤物侵略性（不受光环效果影响）",
            AuraEffectBonus.ScaleText("+25% 召唤物侵略性（不受光环效果影响）", 1.5));
        Assert.Equal("每层增益使该技能额外 2.5% 光环效果，持续 4 秒，最多增加 40 次（不受光环效果影响）",
            AuraEffectBonus.ScaleText("每层增益使该技能额外 2.5% 光环效果，持续 4 秒，最多增加 40 次（不受光环效果影响）", 1.5));

        // 系数为 1 时不改写文本
        Assert.Equal("额外 +35% 物理伤害", AuraEffectBonus.ScaleText("额外 +35% 物理伤害", 1.0));
    }

    [Fact]
    public void CollectSpecific_CollectsPerSkillAuraEffect_RangeHigh_TalentMultiplier_AndIgnoresGenericOrConditional()
    {
        BuildAffixList list = ListOf(
            ("+(20-30)% 暴虐光环效果", ""),
            ("+120% 狂猛光环效果", ""),
            ("+25% 狂猛光环效果", "2/2 点"),
            ("+50% 光环效果", ""),
            ("被 (3-4) 个或以上的光环影响时，+(38-45)% 光环效果", ""),
            ("每 +1% 魔力封印补偿, +1% 光环效果", ""),
            ("每层增益使该技能额外 +2.5% 光环效果，持续 4 秒（不受光环效果影响）", ""),
            ("额外 -15% 疾速光环效果", ""));

        IReadOnlyList<AuraEffectModifier> modifiers = AuraEffectBonus.CollectSpecific(list);
        Assert.Equal(4, modifiers.Count);
        Assert.Equal(30, AuraEffectBonus.SumForSkill(modifiers, "暴虐"));      // 区间上限
        Assert.Equal(170, AuraEffectBonus.SumForSkill(modifiers, "狂猛"));     // 120 + 25 × 2 点
        Assert.Equal(-15, AuraEffectBonus.SumForSkill(modifiers, "疾速"));     // 负值保留
        // 精密同名规则：对普通技能生效的专属光环效果词条对其精密版本同样生效
        Assert.Equal(170, AuraEffectBonus.SumForSkill(modifiers, "精密 狂猛"));
        Assert.Equal(0, AuraEffectBonus.SumForSkill(modifiers, "武器增幅"));

        // 通用「光环效果」行仍只统计通用词缀，专属光环效果不计入该行
        BuildAffixList genericOnly = ListOf(("+50% 光环效果", ""), ("+120% 狂猛光环效果", ""), ("+(20-30)% 暴虐光环效果", ""));
        Assert.Equal("50%", AffixStatCalculator.CalculateAuraEffect(genericOnly).ValueText);
    }

    [Fact]
    public void ResolveActualPercent_AddsSpecificToGeneric_ThenMultipliesGenericExtraFactor()
    {
        BuildAffixList list = ListOf(("+50% 光环效果", ""), ("额外 +50% 光环效果", ""));
        StatAffixResult generic = AffixStatCalculator.CalculateAuraEffect(list);
        Assert.Equal(125, generic.ResultValue, 6);   // (100 + 50) × 1.5 − 100
        Assert.Equal(1.5, generic.ExtraFactor, 6);

        // 无专属：实际 225%（×2.25）
        Assert.Equal(225, AuraEffectBonus.ResolveActualPercent(generic, 0), 6);
        Assert.Equal(2.25, AuraEffectBonus.ResolveFactor(generic, 0), 6);

        // 专属 +120%：普通区并入后 (100 + 50 + 120) × 1.5 = 405%（×4.05）
        Assert.Equal(405, AuraEffectBonus.ResolveActualPercent(generic, 120), 6);
        Assert.Equal(4.05, AuraEffectBonus.ResolveFactor(generic, 120), 6);

        // 无任何光环效果词缀：基准 100%（×1）
        StatAffixResult none = AffixStatCalculator.CalculateAuraEffect(ListOf(("+120% 狂猛光环效果", "")));
        Assert.Equal(0, none.ResultValue, 6);
        Assert.Equal(1.0, AuraEffectBonus.ResolveFactor(none, 0), 6);
    }

    [Fact]
    public void SumForSkill_WithEquippedAuraNames_AppliesSameEffectToPreciseAndNormal_AndOnlyAffectsEquippedAura()
    {
        // 精密同名规则（2027-01-01）：精密与非精密同名技能享有同一套效果，「X% AA光环效果」对 AA 与「精密 AA」都生效；
        // 传入已装备集合时仍要求该技能本身已装备（未装备的版本不生效）
        IReadOnlyList<AuraEffectModifier> modifiers = AuraEffectBonus.CollectSpecific(ListOf(
            ("+120% 狂猛光环效果", ""),
            ("+(150-165)% 腐蚀增幅光环效果", ""),
            ("+20% 疾速光环效果", "")));

        // 只装普通狂猛：仅普通狂猛生效；精密 狂猛（未装备）不得
        var normalOnly = new HashSet<string> { "狂猛", "疾速" };
        Assert.Equal(120, AuraEffectBonus.SumForSkill(modifiers, "狂猛", normalOnly));
        Assert.Equal(0, AuraEffectBonus.SumForSkill(modifiers, "精密 狂猛", normalOnly));
        Assert.Equal(20, AuraEffectBonus.SumForSkill(modifiers, "疾速", normalOnly));

        // 只装精密狂猛：精密 狂猛 享有同一套效果；普通狂猛（未装备）不得
        var preciseOnly = new HashSet<string> { "精密 狂猛" };
        Assert.Equal(120, AuraEffectBonus.SumForSkill(modifiers, "精密 狂猛", preciseOnly));
        Assert.Equal(0, AuraEffectBonus.SumForSkill(modifiers, "狂猛", preciseOnly));

        // 普通与精密同时装备：两者都享受同一套效果（不再精密优先）
        var both = new HashSet<string> { "狂猛", "精密 狂猛" };
        Assert.Equal(120, AuraEffectBonus.SumForSkill(modifiers, "狂猛", both));
        Assert.Equal(120, AuraEffectBonus.SumForSkill(modifiers, "精密 狂猛", both));

        // 都未装备：均不生效
        var neither = new HashSet<string> { "疾速" };
        Assert.Equal(0, AuraEffectBonus.SumForSkill(modifiers, "狂猛", neither));
        Assert.Equal(0, AuraEffectBonus.SumForSkill(modifiers, "精密 狂猛", neither));

        // 腐蚀增幅：仅装精密版 → 区间上限 165 作用于精密 腐蚀增幅（普通版未装备不生效）
        var erosionPrecise = new HashSet<string> { "精密 腐蚀增幅" };
        Assert.Equal(165, AuraEffectBonus.SumForSkill(modifiers, "精密 腐蚀增幅", erosionPrecise));
        Assert.Equal(0, AuraEffectBonus.SumForSkill(modifiers, "腐蚀增幅", erosionPrecise));
    }

    [Fact]
    public void Build_SpecificAuraEffect_WithBothNormalAndPreciseEquipped_ScalesBothAuras()
    {
        // 传奇「腐殖恩泽」T1：+(120-140)% 腐蚀增幅光环效果 → 区间上限 140%，实际光环效果 240%
        LegendaryEquipmentDefinition def = LegendaryEquipmentDatabase.Default.Find("decaying-blessing")!;
        Assert.Contains(def.Entries, e => e.Affix is not null && e.Affix.T1.Text.Contains("腐蚀增幅光环效果", StringComparison.Ordinal));

        var baseline = new BuildState();
        baseline.Skills.SetSkill(true, 0, "Erosion_Amplification");
        baseline.Skills.SetSkill(true, 1, "Precise_Erosion_Amplification");
        List<BuildAffixGroup> baselineAuras = BuildAffixListBuilder.Build(baseline).Groups
            .Where(g => g.SourceTab == "技能" && g.SourceBadge == "光环").ToList();
        BuildAffixGroup normalBase = baselineAuras.Single(g => g.ItemTitle == "腐蚀增幅");
        BuildAffixGroup preciseBase = baselineAuras.Single(g => g.ItemTitle == "精密 腐蚀增幅");

        BuildState stateWithItem = new();
        stateWithItem.Skills.SetSkill(true, 0, "Erosion_Amplification");
        stateWithItem.Skills.SetSkill(true, 1, "Precise_Erosion_Amplification");
        EquipmentInstance item = stateWithItem.Equipment.AddLegendary(def);
        Assert.True(stateWithItem.Equipment.EquipAuto(item.InstanceId));

        List<BuildAffixGroup> auras = BuildAffixListBuilder.Build(stateWithItem).Groups
            .Where(g => g.SourceTab == "技能" && g.SourceBadge == "光环").ToList();
        BuildAffixGroup normal = auras.Single(g => g.ItemTitle == "腐蚀增幅");
        BuildAffixGroup precise = auras.Single(g => g.ItemTitle == "精密 腐蚀增幅");

        // 精密同名规则：普通与精密都享受同一套「腐蚀增幅光环效果」词条，分别按自身效果文本放大
        const double expectedFactor = 2.4;
        Assert.Equal(normalBase.Lines.Select(l => AuraEffectBonus.ScaleText(l.Text, expectedFactor)), normal.Lines.Select(l => l.Text));
        Assert.Equal(preciseBase.Lines.Select(l => AuraEffectBonus.ScaleText(l.Text, expectedFactor)), precise.Lines.Select(l => l.Text));
        Assert.Contains("实际光环效果 240%", normal.ItemSubtitle);
        Assert.Contains("实际光环效果 240%", precise.ItemSubtitle);
    }

    [Fact]
    public void Build_SpecificAuraEffect_WithOnlyNormalAura_ScalesNormalAura()
    {
        LegendaryEquipmentDefinition def = LegendaryEquipmentDatabase.Default.Find("decaying-blessing")!;
        var baseline = new BuildState();
        baseline.Skills.SetSkill(true, 0, "Erosion_Amplification");
        BuildAffixGroup normalBase = BuildAffixListBuilder.Build(baseline).Groups
            .Single(g => g.SourceTab == "技能" && g.SourceBadge == "光环");

        BuildState stateWithItem = new();
        stateWithItem.Skills.SetSkill(true, 0, "Erosion_Amplification");
        EquipmentInstance item = stateWithItem.Equipment.AddLegendary(def);
        Assert.True(stateWithItem.Equipment.EquipAuto(item.InstanceId));

        BuildAffixGroup normal = BuildAffixListBuilder.Build(stateWithItem).Groups
            .Single(g => g.SourceTab == "技能" && g.SourceBadge == "光环");
        Assert.Equal(normalBase.Lines.Select(l => AuraEffectBonus.ScaleText(l.Text, 2.4)), normal.Lines.Select(l => l.Text));
        Assert.Contains("实际光环效果 240%", normal.ItemSubtitle);
    }

    [Fact]
    public void Build_AuraSkills_ScaleEffectTextByActualAuraEffect_AndImmuneLinesStayUnchanged()
    {
        var state = new BuildState();
        state.Skills.SetSkill(true, 0, "Weapon_Amplification"); // 光环 Lv.20：额外 +35% 物理伤害
        state.Skills.SetSkill(true, 1, "Radical_Order");        // 光环 Lv.20：额外 +35% 召唤物伤害；+25% 召唤物侵略性（不受光环效果影响）

        // 宿命「小型宿命：光环效果」+(2–3)% 光环效果 → 区间上限 3%，实际光环效果 103%（×1.03）
        state.PactSpiritLoadout.SetBattle(0, PactSpiritDatabase.Default.Battle[0]);
        DestinyDefinition auraDestiny = DestinyDatabase.Default.All.Single(d => d.Id == "Micro_Fate_Aura_Effect");
        PactSpiritSlot slot = state.PactSpiritLoadout.BattleSlots[0];
        PactContractNodeDefinition innerNode = slot.PactSpirit!.GainNodes.First(n => n.IsInnerNode);
        Assert.True(state.PactSpiritLoadout.InstallNodeDestiny(0, innerNode.Index, auraDestiny, out string? reason), reason);

        BuildAffixList list = BuildAffixListBuilder.Build(state);
        Assert.Equal("3%", AffixStatCalculator.Calculate(state, list)[CalcAffixStatRow.AuraEffect].ValueText);

        BuildAffixGroup weaponAmp = list.Groups.Single(g => g.SourceTab == "技能" && g.ItemTitle == "武器增幅");
        Assert.Contains(weaponAmp.Lines, l => l.Text == "额外 +36.05% 物理伤害"); // 35 × 1.03
        Assert.Contains("实际光环效果 103%", weaponAmp.ItemSubtitle);
        Assert.Contains("×1.03", weaponAmp.ItemSubtitle);

        BuildAffixGroup radicalOrder = list.Groups.Single(g => g.SourceTab == "技能" && g.ItemTitle == "激进号令");
        Assert.Contains(radicalOrder.Lines, l => l.Text == "额外 +36.05% 召唤物伤害"); // 35 × 1.03
        Assert.Contains(radicalOrder.Lines, l => l.Text == "+25% 召唤物侵略性（不受光环效果影响）"); // 原样

        // 缩放后的光环技能文本进入后续计算：额外伤害加成的词缀贡献值取放大后的 36.05%
        StatAffixResult extra = AffixStatCalculator.Calculate(state, list)[CalcAffixStatRow.ExtraDamageBonus];
        Assert.Contains(extra.Contributions, c => c.SourceTab == "技能" && c.SlotLabel.StartsWith("效果") && Math.Abs(c.Value - 36.05) < 1e-6);
    }
}
