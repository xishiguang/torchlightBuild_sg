using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 未实现技能库复核（2027-01-01）：
/// <list type="bullet">
///   <item>位移技能（带「位移」标签，11 个）：不计算每秒伤害（DPS），计算入口返回 HasSkill=false / 秒伤 0；
///         技能自带词缀（属性行）仍计入。</item>
///   <item>防护技能（带「防护」标签，11 个）：进入词缀列表（徽标「防护」）；「额外 -N% 受到的…伤害」只进减伤行，
///         不再误入「额外伤害加成」（否则会反向削减输出）。</item>
///   <item>诅咒技能（带「诅咒」标签，8 个）：承伤按伤害类型（通用 / 击中 / 物理 / 火焰 / 冰冷 / 闪电 / 腐蚀 / 元素 / 持续）分乘区，
///         持续承伤仅作用于持续模式；易伤 / 炽热 / 邪恶侵蚀的「被击中时 +10% 几率创伤 / 被点燃 / 凋零」进入异常几率。</item>
/// </list>
/// </summary>
public sealed class SkillLibraryAuditTests
{
    private static Skill SkillById(string id) => SkillDatabase.Default.Find(id)!;

    private static readonly string[] MovementSkillIds =
    {
        "Leap_Attack", "Blink", "Shadow_Dash", "Rocket_Jump", "Frigid_Transmission", "Centralized_Loading",
        "Blink_Arrow", "Swift_Shadow_Raid", "Spiral_Strike", "Speed_Phantom", "Supreme_Descent",
    };

    private static BuildAffixList ListOfLines(string sourceTab, string sourceBadge, params string[] texts)
    {
        var lines = texts.Select(t => new BuildAffixLine("效果 1", "Lv.20", "测试", t, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup(sourceTab, sourceBadge, "测试", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static BuildAffixList PlainList(params string[] texts) => ListOfLines("装备", "测试", texts);

    private static BuildAffixList Combine(params BuildAffixList[] lists)
        => new(
            lists.SelectMany(l => l.Groups).ToList(),
            Array.Empty<BuildAffixTab>(),
            lists.Sum(l => l.ItemCount),
            lists.Sum(l => l.AffixCount),
            0);

    private static CalculatorComputationResult Compute(
        BuildAffixList list, Skill? skill, DamageCalcMode mode = DamageCalcMode.Hit, int level = 20)
        => CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, skill?.Id, 0, skill, level, null, CalcMode: mode));

    // ==================== 1. 位移技能：不计算 DPS ====================

    [Fact]
    public void MovementTagSkills_MatchWhitelist()
    {
        string[] tagged = SkillDatabase.Default.ActiveSkills
            .Where(s => s.HasTag("位移"))
            .Select(s => s.Id)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(MovementSkillIds.OrderBy(id => id, StringComparer.Ordinal).ToArray(), tagged);

        foreach (string id in MovementSkillIds)
        {
            Assert.True(SkillCalcModeRules.IsMovementSkill(SkillById(id)), id);
            Assert.True(SkillCalcModeRules.IsMovementSkillById(id), id);
        }

        Assert.False(SkillCalcModeRules.IsMovementSkill(null));
        Assert.False(SkillCalcModeRules.IsMovementSkillById(null));
        Assert.False(SkillCalcModeRules.IsMovementSkillById("Not_A_Skill"));
        Assert.False(SkillCalcModeRules.IsMovementSkill(SkillById("Chromatic_Shot")));
        Assert.False(SkillCalcModeRules.IsMovementSkill(SkillById("Hammer_of_Ash")));
    }

    [Theory]
    [InlineData("Leap_Attack")]
    [InlineData("Blink")]
    [InlineData("Shadow_Dash")]
    [InlineData("Rocket_Jump")]
    [InlineData("Frigid_Transmission")]
    [InlineData("Centralized_Loading")]
    [InlineData("Blink_Arrow")]
    [InlineData("Swift_Shadow_Raid")]
    [InlineData("Spiral_Strike")]
    [InlineData("Speed_Phantom")]
    [InlineData("Supreme_Descent")]
    public void MovementSkills_DoNotComputeDps(string id)
    {
        Skill skill = SkillById(id);
        CalculatorComputationResult result = Compute(BuildAffixList.Empty, skill);
        Assert.NotNull(result.Dps);
        Assert.False(result.Dps!.HasSkill);
        Assert.Equal(0, result.Dps.TotalDps);
        Assert.Contains("位移", result.Dps.EmptyHint);
        Assert.Contains("位移", result.Dps.FormulaHint);
    }

    [Fact]
    public void MovementSkill_StillAppliesInnateAffixRows()
    {
        // 闪现 21 级：该技能额外 +25% 冷却回复速度 → 仍进入冷却回复速度行（位移只跳过 DPS）
        Skill blink = SkillById("Blink");
        CalculatorComputationResult result = Compute(BuildAffixList.Empty, blink, level: 21);
        Assert.False(result.Dps!.HasSkill);
        Assert.Equal(25, result.StatResults[CalcAffixStatRow.CooldownRecoverySpeed].ResultValue, 4);
    }

    // ==================== 2. 防护技能：进入词缀列表 + 减伤不算额外增伤 ====================

    [Fact]
    public void ProtectionSkill_EntersAffixList_WithProtectionBadge_AndFeedsReductionRows()
    {
        BuildState state = new();
        state.Skills.SetSkill(false, 0, "Chromatic_Shot");
        state.Skills.SetSkill(false, 4, "Frost_Shield"); // 寒冰盾：防护
        BuildAffixList list = BuildAffixListBuilder.Build(state);

        BuildAffixGroup group = Assert.Single(list.Groups, g => g.SourceBadge == "防护");
        Assert.Equal("技能", group.SourceTab);
        Assert.Equal("寒冰盾", group.ItemTitle);
        Assert.Equal("Lv.20", group.Lines[0].TierBadge);
        Assert.Contains(group.Lines, l => l.Text.Contains("额外 -29% 受到的物理伤害", StringComparison.Ordinal));
        Assert.Contains(group.Lines, l => l.Text.Contains("额外 -29% 受到的火焰伤害", StringComparison.Ordinal));

        CalculatorComputationResult result = Compute(list, SkillById("Chromatic_Shot"));
        // 两条元素减伤进入「击中减伤」行：1 − 0.71 × 0.71
        StatAffixResult hitReduction = result.StatResults[CalcAffixStatRow.HitDamageReduction];
        Assert.Equal((1 - 0.71 * 0.71) * 100, hitReduction.ResultValue, 4);
        Assert.Equal(2, hitReduction.Contributions.Count);
        // 「受到的…伤害」不得进入「额外伤害加成」
        Assert.DoesNotContain(result.StatResults[CalcAffixStatRow.ExtraDamageBonus].Contributions,
            c => c.Text.Contains("受到", StringComparison.Ordinal));
    }

    [Fact]
    public void ProtectionTagSkills_BuildGroupsForAllEquippedRows()
    {
        foreach (string id in new[]
        {
            "Frost_Shield", "Obscure", "Forced_Start", "Aegis_of_Fire", "Delayed_Pain",
            "Defensive_Buffer", "Brisk_Wind", "Prayer", "Reform", "Safeguard_Ring",
        })
        {
            BuildState state = new();
            state.Skills.SetSkill(false, 0, "Chromatic_Shot");
            state.Skills.SetSkill(false, 4, id);
            BuildAffixList list = BuildAffixListBuilder.Build(state);
            BuildAffixGroup group = Assert.Single(list.Groups, g => g.SourceBadge == "防护");
            Assert.Equal(SkillById(id).Name, group.ItemTitle);
            Assert.NotEmpty(group.Lines);
        }
    }

    [Fact]
    public void DamageTakenReduction_DoesNotEnterExtraDamageBonus_AndDoesNotChangeDps()
    {
        Skill fireBurst = SkillById("Fire_Burst");
        BuildAffixList protection = PlainList(
            "技能持续时，额外 -29% 受到的物理伤害",
            "技能持续时，额外 -29% 受到的火焰伤害");

        CalculatorComputationResult with = Compute(protection, fireBurst);
        CalculatorComputationResult without = Compute(PlainList(), fireBurst);

        Assert.Equal(0, with.StatResults[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 6);
        Assert.Equal(1.0, with.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);
        Assert.Equal(without.Dps!.TotalDps, with.Dps!.TotalDps, 6);

        // 正向「受到的火焰伤害」同样不得进入额外伤害加成
        BuildAffixList cursed = PlainList("被诅咒的敌人额外 +39% 受到的火焰伤害");
        Assert.Equal(0, Compute(cursed, fireBurst).StatResults[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 6);
    }

    // ==================== 3. 诅咒技能：按伤害类型分承伤乘区 ====================

    private static void AssertOnlyFactor(CurseDamageTakenResult r, string kind, double expected)
    {
        Assert.True(r.HasCurseSource);
        Assert.Equal(kind == "General" ? expected : 1.0, r.TakenFactor, 6);
        Assert.Equal(kind == "Hit" ? expected : 1.0, r.HitTakenFactor, 6);
        Assert.Equal(kind == "Physical" ? expected : 1.0, r.PhysicalTakenFactor, 6);
        Assert.Equal(kind == "Fire" || kind == "Element" ? expected : 1.0, r.FireTakenFactor, 6);
        Assert.Equal(kind == "Cold" || kind == "Element" ? expected : 1.0, r.ColdTakenFactor, 6);
        Assert.Equal(kind == "Lightning" || kind == "Element" ? expected : 1.0, r.LightningTakenFactor, 6);
        Assert.Equal(kind == "Erosion" ? expected : 1.0, r.ErosionTakenFactor, 6);
        Assert.Equal(kind == "Dot" ? expected : 1.0, r.DotTakenFactor, 6);
    }

    [Theory]
    [InlineData("被诅咒的敌人额外 +30% 受到的伤害", "General", 1.30)]
    [InlineData("被诅咒的敌人额外 +39% 受到的击中伤害", "Hit", 1.39)]
    [InlineData("被诅咒的敌人额外 +39% 受到的物理伤害", "Physical", 1.39)]
    [InlineData("被诅咒的敌人额外 +39% 受到的火焰伤害", "Fire", 1.39)]
    [InlineData("被诅咒的敌人额外 +39% 受到的冰冷伤害", "Cold", 1.39)]
    [InlineData("被诅咒的敌人额外 +39% 受到的闪电伤害", "Lightning", 1.39)]
    [InlineData("被诅咒的敌人额外 +39% 受到的腐蚀伤害", "Erosion", 1.39)]
    [InlineData("被诅咒的敌人额外 +39% 受到的持续伤害", "Dot", 1.39)]
    [InlineData("被诅咒的敌人额外 -12% 受到的物理和元素伤害", "Physical+Element", 0.88)]
    public void CurseTakenFactor_IsSplitByDamageType(string line, string kind, double expected)
    {
        BuildAffixList list = ListOfLines("技能", "诅咒", line);
        CurseDamageTakenResult r = CurseDamageResolver.ResolveCurseTaken(list, hasCurseSource: true);

        if (kind == "Physical+Element")
        {
            // 「物理和元素伤害」同句：物理 ×0.88 且火 / 冰 / 电 ×0.88
            Assert.Equal(expected, r.PhysicalTakenFactor, 6);
            Assert.Equal(expected, r.FireTakenFactor, 6);
            Assert.Equal(expected, r.ColdTakenFactor, 6);
            Assert.Equal(expected, r.LightningTakenFactor, 6);
            Assert.Equal(1.0, r.HitTakenFactor, 6);
            Assert.Equal(1.0, r.DotTakenFactor, 6);
            Assert.Equal(1.0, r.TakenFactor, 6);
        }
        else
        {
            AssertOnlyFactor(r, kind, expected);
        }

        // 无诅咒来源时全部保持 ×1
        CurseDamageTakenResult off = CurseDamageResolver.ResolveCurseTaken(list, hasCurseSource: false);
        Assert.False(off.HasCurseSource);
        Assert.Equal(1.0, off.TakenFactor, 6);
        Assert.Equal(1.0, off.FireTakenFactor, 6);
        Assert.Equal(1.0, off.HitTakenFactor, 6);
        Assert.Equal(1.0, off.DotTakenFactor, 6);
    }

    [Theory]
    [InlineData("Timid", "Hit")]
    [InlineData("Scorch", "Fire")]
    [InlineData("Biting_Cold", "Cold")]
    [InlineData("Electrocute", "Lightning")]
    [InlineData("Vulnerability", "Physical")]
    [InlineData("Corruption", "Erosion")]
    [InlineData("Entangled_Pain", "Dot")]
    public void CurseSkills_EnterAffixList_AndApplyTypedTakenFactor(string skillId, string kind)
    {
        BuildState state = new();
        state.Skills.SetSkill(false, 0, "Chromatic_Shot");
        state.Skills.SetSkill(false, 4, skillId);
        BuildAffixList list = BuildAffixListBuilder.Build(state);

        BuildAffixGroup group = Assert.Single(list.Groups, g => g.SourceBadge == "诅咒");
        Assert.Equal(SkillById(skillId).Name, group.ItemTitle);

        bool hasSource = CurseDamageResolver.ResolveHasCurseSource(list, hasActiveCurseSkill: false);
        CurseDamageTakenResult r = CurseDamageResolver.ResolveCurseTaken(list, hasSource);
        AssertOnlyFactor(r, kind, 1.39);
    }

    [Fact]
    public void CurseSkills_BoostOnlyMatchingDamageType_AndDotCurseOnlyAppliesInDotMode()
    {
        Skill fireBurst = SkillById("Fire_Burst");      // 法术 / 火焰
        Skill chromatic = SkillById("Chromatic_Shot");  // 法术 / 物理
        Skill flames = SkillById("Path_of_Flames");     // 持续 / 火焰

        BuildAffixList scorch = ListOfLines("技能", "诅咒", "被诅咒的敌人额外 +39% 受到的火焰伤害");
        double fireBase = Compute(PlainList(), fireBurst).Dps!.TotalDps;
        Assert.Equal(fireBase * 1.39, Compute(scorch, fireBurst).Dps!.TotalDps, 3);
        // 物理技能不吃火焰诅咒
        double physBase = Compute(PlainList(), chromatic).Dps!.TotalDps;
        Assert.Equal(physBase, Compute(scorch, chromatic).Dps!.TotalDps, 6);

        BuildAffixList timid = ListOfLines("技能", "诅咒", "被诅咒的敌人额外 +39% 受到的击中伤害");
        Assert.Equal(physBase * 1.39, Compute(timid, chromatic).Dps!.TotalDps, 3);

        // 苦痛纠缠（持续承伤）：只作用于持续模式的持续秒伤；直击模式不受影响
        BuildAffixList dotBase = PlainList("造成持续伤害时，收割 0.5 秒持续伤害");
        BuildAffixList entangled = ListOfLines("技能", "诅咒", "被诅咒的敌人额外 +39% 受到的持续伤害");
        double dotWithout = Compute(dotBase, flames, DamageCalcMode.Dot).Dot!.ContinuousDps;
        double dotWith = Compute(Combine(dotBase, entangled), flames, DamageCalcMode.Dot).Dot!.ContinuousDps;
        Assert.Equal(dotWithout * 1.39, dotWith, 3);

        double hitWithout = Compute(dotBase, flames, DamageCalcMode.Hit).Dot!.ContinuousDps;
        double hitWith = Compute(Combine(dotBase, entangled), flames, DamageCalcMode.Hit).Dot!.ContinuousDps;
        Assert.Equal(hitWithout, hitWith, 6);
    }

    [Theory]
    [InlineData("Vulnerability", 0, 10, 0, 0, 10, 0)]
    [InlineData("Scorch", 10, 0, 0, 10, 0, 0)]
    [InlineData("Corruption", 0, 0, 10, 0, 0, 10)]
    [InlineData("Timid", 0, 0, 0, 0, 0, 0)]
    [InlineData("Entangled_Pain", 0, 0, 0, 0, 0, 0)]
    [InlineData("Biting_Cold", 0, 0, 0, 0, 0, 0)]
    [InlineData("Electrocute", 0, 0, 0, 0, 0, 0)]
    public void CurseSkills_GrantAilmentChance_ForVulnerabilityScorchCorruption(
        string skillId, int specificIgnite, int specificBleed, int specificWither,
        int totalIgnite, int totalBleed, int totalWither)
    {
        BuildState state = new();
        state.Skills.SetSkill(false, 0, "Chromatic_Shot");
        state.Skills.SetSkill(false, 4, skillId);
        BuildAffixList list = BuildAffixListBuilder.Build(state);

        AilmentChanceResult chance = AilmentChanceCalculator.Calculate(list);
        Assert.Equal(specificIgnite, chance.Role.Ignite.SpecificPercent, 6);
        Assert.Equal(specificBleed, chance.Role.Bleed.SpecificPercent, 6);
        Assert.Equal(specificWither, chance.Role.Wither.SpecificPercent, 6);
        Assert.Equal(totalIgnite, chance.Role.Ignite.TotalPercent, 6);
        Assert.Equal(totalBleed, chance.Role.Bleed.TotalPercent, 6);
        Assert.Equal(totalWither, chance.Role.Wither.TotalPercent, 6);
        Assert.Equal(0, chance.Summon.TotalPercent, 6);
    }
}
