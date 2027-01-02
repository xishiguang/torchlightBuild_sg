using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 华贵辅助「熔火贯注：火石（华贵）」（Flame_Focus_Flint_Magnificent）机制实现测试（2027-01-02）：
/// <list type="bullet">
///   <item>携带该辅助后，被动「熔火贯注」（含精密版）视为持续技能：派生技能带「击中 / 持续 / 持续伤害」标签，
///   计算模式只允许「持续」且默认「持续」；未携带火石时保持原样（直击 / 持续）。</item>
///   <item>熔火贯注使用 tlidb「熔火打击」（Melting_Strike）描述：
///   「…对半径 4 米内的敌人造成 20-20 法术火焰伤害，然后对这些敌人每秒造成 498 持续火焰伤害，持续 1 秒」，
///   基础持续火焰伤害 498 计入火焰持续点伤（放宽「敌人」排除词）。</item>
///   <item>火石的基础「被辅助技能额外 +20% 伤害」与所选 Tier 档位「额外 +(T)% 伤害」照常计入额外伤害乘区，
///   并作用于持续秒伤（498 × 1.20 × Tier 系数）。</item>
/// </list>
/// </summary>
public sealed class FlameFocusFlintTests
{
    private static Skill Skill(string id) => SkillDatabase.Default.Find(id)!;

    private static readonly AttackWeaponSnapshot TestWeapon = new(
        "测试武器", new[] { "100 - 100 物理伤害", "1.5 攻击速度", "500 暴击值" }, Array.Empty<WeaponAffixText>());

    private static BuildAffixList ListOf(params string[] texts)
    {
        var lines = texts.Select(t => new BuildAffixLine("前缀 1", "T2", "测试", t, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("装备", "武器1", "测试物品", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static BuildState StateWithFlint(int supportTier = 0, string passiveId = "Flame_Focus")
    {
        var state = new BuildState();
        state.Skills.SetSkill(true, 0, passiveId);
        state.Skills.SetSkillLevel(true, 0, 40);
        state.Skills.SetSupport(true, 0, 2, FlameFocusFlintSkill.FlintSupportId);
        state.Skills.SetSupportLevel(true, 0, 2, 20);
        state.Skills.SetSupportTier(true, 0, 2, supportTier);
        return state;
    }

    private static CalculatorComputationResult Compute(
        BuildAffixList list, Skill? skill, DamageCalcMode mode = DamageCalcMode.Dot,
        IReadOnlyList<(Skill Support, int Level)>? supports = null, int supportTier = 0)
    {
        var tiers = new Dictionary<string, int>(StringComparer.Ordinal);
        if (supports is not null)
        {
            foreach ((Skill support, _) in supports)
            {
                tiers[support.Id] = supportTier;
            }
        }

        return CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, skill?.Id, 0, skill, 20, TestWeapon,
            SelectedSkillSupports: supports, CalcMode: mode, SelectedSkillIsPassive: true,
            SupportTiers: tiers.Count > 0 ? tiers : null));
    }

    [Fact]
    public void DerivedSkill_UsesMeltingStrikeText_AndGrantsHitDotDotDamageTags()
    {
        Skill passive = Skill("Flame_Focus");
        Skill derived = FlameFocusFlintSkill.BuildDerivedSkill(passive);

        // 保留原技能身份（被动 / 熔火贯注 / 原标签），追加火石授予的「击中 / 持续 / 持续伤害」标签
        Assert.Equal("Flame_Focus", derived.Id);
        Assert.Equal(passive.Name, derived.Name);
        Assert.Equal(SkillKind.Passive, derived.Kind);
        Assert.Contains("被动", derived.Tags);
        Assert.Contains("火焰", derived.Tags);
        Assert.Contains("法术", derived.Tags);
        Assert.Contains("范围", derived.Tags);
        Assert.Contains("贯注", derived.Tags);
        Assert.Contains("击中", derived.Tags);
        Assert.Contains("持续", derived.Tags);
        Assert.Contains("持续伤害", derived.Tags);
        Assert.True(FlameFocusFlintSkill.IsDerivedSkill(derived));

        // 描述改为 tlidb 熔火打击原文：命中 20-20 法术火焰伤害 + 对这些敌人每秒 498 持续火焰伤害
        Assert.Equal(FlameFocusFlintSkill.MeltingStrikeDescription, derived.TextAt(20));
        Assert.Equal(498, FlameFocusFlintSkill.BaseDotFireDamage);
        Assert.Contains("20-20 法术火焰伤害", derived.TextAt(20));
        Assert.Contains("每秒造成 498 持续火焰伤害", derived.TextAt(20));
        Assert.Contains("该技能的基础暴击值为 0", derived.TextAt(20));

        // 原被动与其标签不受影响；精密版同样可派生
        Assert.False(FlameFocusFlintSkill.IsDerivedSkill(passive));
        Assert.DoesNotContain("持续伤害", passive.Tags);
        Skill precise = FlameFocusFlintSkill.BuildDerivedSkill(Skill("Precise_Flame_Focus"));
        Assert.True(FlameFocusFlintSkill.IsDerivedSkill(precise));
        Assert.Equal(498, DotDamageCalculator.IsDotSkill(derived, 20) ? FlameFocusFlintSkill.BaseDotFireDamage : 0);
    }

    [Fact]
    public void DerivedSkill_IsDotOnly_DefaultModeDot_WhilePlainPassiveIsBuffOnly()
    {
        Skill passive = Skill("Flame_Focus");
        Skill derived = FlameFocusFlintSkill.BuildDerivedSkill(passive);

        // 携带火石：视为持续技能 → 只允许「持续」，默认「持续」
        Assert.Equal(new[] { DamageCalcMode.Dot }, SkillCalcModeRules.AllowedModes(derived));
        Assert.Equal(DamageCalcMode.Dot, SkillCalcModeRules.DefaultMode(derived));
        Assert.True(SkillCalcModeRules.IsAllowed(derived.Id, DamageCalcMode.Dot, derived));
        Assert.False(SkillCalcModeRules.IsAllowed(derived.Id, DamageCalcMode.Hit, derived));

        // 未携带火石：熔火贯注（被动）为贯注型被动增益技能 → 只允许「增益」（2027-01-02 博闻强识）
        Assert.Equal(new[] { DamageCalcMode.Buff }, SkillCalcModeRules.AllowedModes(passive));
        Assert.Equal(DamageCalcMode.Buff, SkillCalcModeRules.DefaultMode(passive));

        // 派生技能带「持续」标签 → 折磨 / 持续向状态判定生效；原被动不带
        Assert.True(StatusEffectResolver.IsDotSkill(derived));
        Assert.False(StatusEffectResolver.IsDotSkill(passive));
        Assert.True(DotDamageCalculator.IsDotSkill(derived, 20));
    }

    [Fact]
    public void Loadout_FlintSupportInPassiveRow_ProducesDerivedSkill_OnlyForFlameFocus()
    {
        var loadout = new SkillLoadout();
        loadout.SetSkill(true, 0, "Flame_Focus");
        Assert.False(FlameFocusFlintSkill.RowHasFlintSupport(loadout, 0));
        Assert.Null(FlameFocusFlintSkill.TryBuildForPassiveRow(loadout, 0));

        // 火石装在第 3 辅助槽（槽位 2）
        loadout.SetSupport(true, 0, 2, FlameFocusFlintSkill.FlintSupportId);
        Assert.True(FlameFocusFlintSkill.RowHasFlintSupport(loadout, 0));
        Skill? derived = FlameFocusFlintSkill.TryBuildForPassiveRow(loadout, 0);
        Assert.NotNull(derived);
        Assert.Equal("Flame_Focus", derived!.Id);
        Assert.Contains("持续伤害", derived.Tags);

        // 精密 熔火贯注同样适用
        loadout.SetSkill(true, 0, "Precise_Flame_Focus");
        Assert.NotNull(FlameFocusFlintSkill.TryBuildForPassiveRow(loadout, 0));

        // 非熔火贯注被动：即使辅助槽有火石也不派生出熔火打击
        loadout.SetSkill(true, 0, "Deep_Pain");
        Assert.Null(FlameFocusFlintSkill.TryBuildForPassiveRow(loadout, 0));
        Assert.Throws<ArgumentException>(() => FlameFocusFlintSkill.BuildDerivedSkill(Skill("Deep_Pain")));

        // 其他行 / 越界行不产生派生
        Assert.Null(FlameFocusFlintSkill.TryBuildForPassiveRow(loadout, 1));
        Assert.Null(FlameFocusFlintSkill.TryBuildForPassiveRow(loadout, -1));
        Assert.Null(FlameFocusFlintSkill.TryBuildForPassiveRow(loadout, SkillLoadout.PassiveRowCount));
    }

    [Fact]
    public void MeltingStrike_BaseDotFireFlat_Is498_AndEntersContinuousDps()
    {
        Skill derived = FlameFocusFlintSkill.BuildDerivedSkill(Skill("Flame_Focus"));
        // 收割 0.5 秒持续伤害：持续秒伤 = 持续点伤 × 收割系数 0.5
        CalculatorComputationResult result = Compute(ListOf("造成持续伤害时，收割 0.5 秒持续伤害"), derived);

        // 基础持续火焰点伤 498（放宽「对这些敌人每秒造成…」的「敌人」排除词）
        Assert.Equal(498, result.Dot!.Rows[CalcAffixStatRow.DotFireFlat].ResultValue, 6);
        Assert.Equal(498, result.Dot.Rows[CalcAffixStatRow.DotTotalFlat].ResultValue, 6);
        Assert.Equal(498, result.Dot.TotalFlatDotDamage, 6);
        var contribution = Assert.Single(result.Dot.Rows[CalcAffixStatRow.DotFireFlat].Contributions);
        Assert.Equal(498, contribution.Value, 6);
        Assert.Contains("每秒造成 498 持续火焰伤害", contribution.Text);
        Assert.Equal(0, result.Dot.Rows[CalcAffixStatRow.DotPhysicalFlat].ResultValue, 6);

        // 无增伤时持续秒伤 = 498 × 0.5 = 249；命中段 20-20 法术火焰伤害不进入持续点伤池
        Assert.Equal(249, result.Dot.ContinuousDps, 6);
        Assert.Equal(DamageCalcMode.Dot, result.CalcMode);
        Assert.DoesNotContain(result.Dot.Rows[CalcAffixStatRow.DotFireFlat].Contributions, c => c.Value == 20);
    }

    [Fact]
    public void MeltingStrike_WithFlintSupport_AppliesBase20Percent_AndSelectedTier_ToDotDps()
    {
        Skill derived = FlameFocusFlintSkill.BuildDerivedSkill(Skill("Flame_Focus"));
        Skill flint = Skill(FlameFocusFlintSkill.FlintSupportId);
        var supports = new[] { (flint, 20) };
        BuildAffixList list = ListOf("造成持续伤害时，收割 0.5 秒持续伤害");
        const double baseDps = 498 * 0.5;

        // 火石基础「被辅助技能额外 +20% 伤害」→ ×1.2；Tier 0「额外 +(32–36)% 伤害」→ 取上限 ×1.36
        CalculatorComputationResult t0 = Compute(list, derived, supports: supports, supportTier: 0);
        Assert.Equal(498, t0.Dot!.Rows[CalcAffixStatRow.DotFireFlat].ResultValue, 6);
        Assert.Equal(1.2 * 1.36, t0.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);
        Assert.Equal(baseDps * 1.2 * 1.36, t0.Dot.ContinuousDps, 6);

        // Tier 2「额外 +(24–26)% 伤害」→ 取上限 ×1.26 → 498 × 0.5 × 1.2 × 1.26
        CalculatorComputationResult t2 = Compute(list, derived, supports: supports, supportTier: 2);
        Assert.Equal(1.2 * 1.26, t2.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);
        Assert.Equal(baseDps * 1.2 * 1.26, t2.Dot!.ContinuousDps, 6);
        Assert.Equal(baseDps * 1.2 * 1.36, t0.Dot.ContinuousDps, 6);

        // 火石辅助的明细贡献：基础 +20% 与所选档位额外增伤均计入额外伤害乘区
        Assert.Contains(t0.StatResults[CalcAffixStatRow.ExtraDamageBonus].Contributions,
            c => c.Kind == StatAffixContributionKind.Extra && Math.Abs(c.Value - 20) < 1e-9
                && c.Text.Contains("被辅助技能额外 +20% 伤害", StringComparison.Ordinal));
        Assert.Contains(t0.StatResults[CalcAffixStatRow.ExtraDamageBonus].Contributions,
            c => c.Kind == StatAffixContributionKind.Extra && Math.Abs(c.Value - 36) < 1e-9);
        Assert.Contains(t2.StatResults[CalcAffixStatRow.ExtraDamageBonus].Contributions,
            c => c.Kind == StatAffixContributionKind.Extra && Math.Abs(c.Value - 26) < 1e-9);
    }

    [Fact]
    public void EndToEnd_StateWithFlintEquipped_UsesDerivedSkillAndFocusGainLines()
    {
        BuildState state = StateWithFlint(supportTier: 2);
        BuildAffixList list = BuildAffixListBuilder.Build(state);
        Skill derived = FlameFocusFlintSkill.BuildDerivedSkill(Skill("Flame_Focus"));
        Skill flint = Skill(FlameFocusFlintSkill.FlintSupportId);

        // 未携带火石（基线）：同一被动行但无火石辅助 → 无 +20% / Tier 额外乘区
        CalculatorComputationResult baseline = Compute(list, derived);

        // 携带火石（Tier 0，额外 +(32–36)%）：额外乘区在基线基础上再 ×1.2 × 1.36（498 持续火焰点伤不变）
        CalculatorComputationResult withFlint = Compute(list, derived, supports: new[] { (flint, 20) }, supportTier: 0);
        Assert.Equal(498, withFlint.Dot!.Rows[CalcAffixStatRow.DotFireFlat].ResultValue, 6);
        Assert.Equal(baseline.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor * 1.2 * 1.36,
            withFlint.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);
        Assert.Contains(withFlint.StatResults[CalcAffixStatRow.ExtraDamageBonus].Contributions,
            c => c.Kind == StatAffixContributionKind.Extra && Math.Abs(c.Value - 20) < 1e-9);
        Assert.Contains(withFlint.StatResults[CalcAffixStatRow.ExtraDamageBonus].Contributions,
            c => c.Kind == StatAffixContributionKind.Extra && Math.Abs(c.Value - 36) < 1e-9);

        // 被动「熔火贯注」的贯注数值增益行仍照常接入（额外火焰伤害 / 点燃几率 / 基础点燃伤害）
        Assert.Contains(list.Groups, g => g.SourceBadge == "贯注" && g.ItemTitle == "熔火贯注"
            && g.Lines.Any(l => l.IncludeInCalculation && l.Text.Contains("额外", StringComparison.Ordinal)));
        // 附带的基础点燃伤害 2-2 照常进入点燃持续池（总持续点伤 = 498 + 2）
        Assert.Equal(2, withFlint.Dot.Rows[CalcAffixStatRow.DotIgniteFlat].ResultValue, 6);
        Assert.Equal(500, withFlint.Dot.TotalFlatDotDamage, 6);
    }
}
