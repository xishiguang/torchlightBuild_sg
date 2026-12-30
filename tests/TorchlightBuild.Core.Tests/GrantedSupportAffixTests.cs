using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Equipment;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// T-12（R11）「核心 / 主动（破击、战吼）/ 被动技能被 N 级 XX 辅助」词缀：
/// 解析（目标范围 / 区间上限 / A 和 B / 精密名称 / 条件 / 轮换覆盖率）、有效辅助视图（同名取等级高者、不写回技能页）、
/// 消费点（SupportDamageResolver 数值与投射物数量、纠缠判定、被动光环效果放大）与猫1 旧路径回归。
/// </summary>
public class GrantedSupportAffixTests
{
    private static readonly Skill ChromaticShot = SkillDatabase.Default.Find("Chromatic_Shot")!;
    private static readonly Skill FrostImpact = SkillDatabase.Default.Find("Frost_Impact")!;
    private static readonly Skill FlameSlash = SkillDatabase.Default.Find("Flame_Slash")!;
    private static readonly Skill FearlessWarcry = SkillDatabase.Default.Find("Fearless_Warcry")!;

    private static readonly AttackWeaponSnapshot TestWeapon = new(
        "测试武器", new[] { "100 - 100 物理伤害", "1.5 攻击速度", "500 暴击值" }, Array.Empty<WeaponAffixText>());

    private static Skill Support(string name)
        => SkillDatabase.Default.SupportSkills.First(s => string.Equals(s.Name, name, StringComparison.Ordinal));

    private static BuildAffixLine Line(string text, string badge = "T1")
        => new("词缀 1", badge, "测试词缀", text, IsEmpty: false);

    private static BuildAffixList ListOf(params string[] texts)
    {
        var lines = texts.Select(t => Line(t)).ToArray();
        var group = new BuildAffixGroup("装备", "武器1", "测试物品", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static BuildAffixGroup EquipGroup(string badge, EquipmentCategory? category, params string[] texts)
    {
        var lines = texts.Select(t => Line(t)).ToArray();
        return new BuildAffixGroup("装备", badge, $"{badge} · 测试物品", string.Empty, "#FFFFFF", lines)
        {
            Category = category,
        };
    }

    private static BuildAffixList ListOfGroups(params BuildAffixGroup[] groups)
        => new(groups, Array.Empty<BuildAffixTab>(), groups.Length, groups.Sum(g => g.AffixCount), 0);

    private static CalculatorComputationResult Compute(
        BuildAffixList list,
        Skill skill,
        int rowIndex = 0,
        bool isPassive = false,
        IReadOnlyList<(Skill Support, int Level)>? pageSupports = null)
        => CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, skill.Id, rowIndex, skill, 20, TestWeapon,
            SelectedSkillSupports: pageSupports, SelectedSkillIsPassive: isPassive));

    [Fact]
    public void ResolveTexts_MapsTargets_LevelsRanges_AndPreciseNames()
    {
        string[] texts =
        {
            "核心技能被 10 级的速决辅助",
            "核心技能被 (8-10) 级附加火焰伤害辅助",
            "破击技能被 (30-35) 级快速回气辅助",
            "战吼技能被 (16-20) 级角斗怒吼辅助",
            "所有被动技能栏被 30 级的精密 节流辅助",
            "前两个被动技能栏被 (31-40) 级的精密 节流辅助",
            "后两个被动技能栏被 (31-40) 级的精密 全神贯注辅助",
            "每隔 0.6 秒，触发一次核心主动技能",
        };

        IReadOnlyList<GrantedSupportGrant> grants = GrantedSupportAffixResolver.ResolveTexts(texts);

        GrantedSupportGrant core = grants.Single(g => g.Support.Id == Support("速决").Id);
        Assert.Equal(10, core.Level);
        Assert.Equal(GrantedSupportTargetKind.CoreActive, core.TargetKind);
        Assert.Equal(1.0, core.Coverage, 6);
        Assert.False(core.RequiresSingleRing);

        GrantedSupportGrant fire = grants.Single(g => g.Support.Id == Support("附加火焰伤害").Id);
        Assert.Equal(10, fire.Level); // 区间 (8-10) 取上限 10（A：区间取上限）
        Assert.Equal(GrantedSupportTargetKind.CoreActive, fire.TargetKind);

        GrantedSupportGrant breakGrant = grants.Single(g => g.Support.Id == Support("快速回气").Id);
        Assert.Equal(35, breakGrant.Level); // (30-35) 取上限
        Assert.Equal(GrantedSupportTargetKind.ActiveSkillTag, breakGrant.TargetKind);
        Assert.Equal("破击", breakGrant.RequiredTag);

        GrantedSupportGrant warcry = grants.Single(g => g.Support.Id == Support("角斗怒吼").Id);
        Assert.Equal(20, warcry.Level); // (16-20) 取上限
        Assert.Equal(GrantedSupportTargetKind.ActiveSkillTag, warcry.TargetKind);
        Assert.Equal("战吼", warcry.RequiredTag);

        GrantedSupportGrant allPassive = grants.Single(g => g.Support.Id == Support("精密 节流").Id && g.Level == 30);
        Assert.Equal(GrantedSupportTargetKind.PassiveRows, allPassive.TargetKind);
        Assert.Equal(new[] { 0, 1, 2, 3 }, allPassive.PassiveRows);

        GrantedSupportGrant frontTwo = grants.Single(g => g.Support.Id == Support("精密 节流").Id && g.Level == 40);
        Assert.Equal(GrantedSupportTargetKind.PassiveRows, frontTwo.TargetKind);
        Assert.Equal(new[] { 0, 1 }, frontTwo.PassiveRows);

        GrantedSupportGrant backTwo = grants.Single(g => g.Support.Id == Support("精密 全神贯注").Id);
        Assert.Equal(40, backTwo.Level);
        Assert.Equal(GrantedSupportTargetKind.PassiveRows, backTwo.TargetKind);
        Assert.Equal(new[] { 2, 3 }, backTwo.PassiveRows);

        // 「每隔 0.6 秒，触发一次核心主动技能」不属于授予辅助
        Assert.Equal(7, grants.Count);
    }

    [Fact]
    public void ResolveTexts_RotationAndCombinedSupports_UseCoverageAndSplitByName()
    {
        string[] texts =
        {
            "核心技能被 25 级致盲和疾风投射辅助",
            "核心技能被 25 级范围扩大和慢速投射辅助",
            "间隔 10 秒，轮流获得以下效果：核心技能被 (20-35) 级致盲和疾风投射辅助；核心技能被 (20-35) 级范围扩大和慢速投射辅助",
        };

        IReadOnlyList<GrantedSupportGrant> normal = GrantedSupportAffixResolver.ResolveTexts(texts.Take(2));
        Assert.Equal(4, normal.Count);
        Assert.Contains(normal, g => g.Support.Id == Support("致盲").Id && g.Level == 25 && g.Coverage == 1.0);
        Assert.Contains(normal, g => g.Support.Id == Support("疾风投射").Id && g.Level == 25 && g.Coverage == 1.0);
        Assert.Contains(normal, g => g.Support.Id == Support("范围扩大").Id && g.Level == 25 && g.Coverage == 1.0);
        Assert.Contains(normal, g => g.Support.Id == Support("慢速投射").Id && g.Level == 25 && g.Coverage == 1.0);

        IReadOnlyList<GrantedSupportGrant> rotation = GrantedSupportAffixResolver.ResolveTexts(new[] { texts[2] });
        Assert.Equal(4, rotation.Count);
        Assert.All(rotation, g =>
        {
            Assert.Equal(35, g.Level); // 区间 (20-35) 取上限
            Assert.Equal(0.5, g.Coverage, 6); // 2 组轮流 → 每组 50% 覆盖率
        });
        Assert.Contains(rotation, g => g.Support.Id == Support("致盲").Id);
        Assert.Contains(rotation, g => g.Support.Id == Support("疾风投射").Id);
        Assert.Contains(rotation, g => g.Support.Id == Support("范围扩大").Id);
        Assert.Contains(rotation, g => g.Support.Id == Support("慢速投射").Id);
    }

    [Fact]
    public void SingleRingCondition_AppliesOnlyWithExactlyOneRingEquipped()
    {
        const string text = "如果只装备了一个戒指，则核心技能被 (8-10) 级附加火焰伤害辅助";
        Skill fire = Support("附加火焰伤害");

        // 0 枚戒指：不生效
        BuildAffixList zeroRings = ListOfGroups(
            EquipGroup("头盔", EquipmentCategory.Head, "如果只装备了一个戒指，则核心技能被 (8-10) 级附加火焰伤害辅助"));
        Assert.DoesNotContain(GrantedSupportAffixResolver.Resolve(zeroRings), g => g.Support.Id == fire.Id);
        Assert.Empty(EffectiveSupportResolver.ResolveForSkill(zeroRings, null, ChromaticShot, 0, false));

        // 1 枚戒指：生效（词缀挂在戒指1 上，另加一个头盔对照）
        BuildAffixList oneRing = ListOfGroups(
            EquipGroup("戒指1", EquipmentCategory.Ring, text),
            EquipGroup("头盔", EquipmentCategory.Head, "+100 最大生命"));
        IReadOnlyList<GrantedSupportGrant> oneGrants = GrantedSupportAffixResolver.Resolve(oneRing);
        GrantedSupportGrant ringGrant = Assert.Single(oneGrants, g => g.Support.Id == fire.Id);
        Assert.Equal(10, ringGrant.Level);
        Assert.True(ringGrant.RequiresSingleRing);
        IReadOnlyList<EffectiveSupport> oneEffective = EffectiveSupportResolver.ResolveForSkill(oneRing, null, ChromaticShot, 0, false);
        EffectiveSupport applied = Assert.Single(oneEffective);
        Assert.Equal(fire.Id, applied.Support.Id);
        Assert.True(applied.IsGranted);

        // 2 枚戒指：不生效
        BuildAffixList twoRings = ListOfGroups(
            EquipGroup("戒指1", EquipmentCategory.Ring, text),
            EquipGroup("戒指2", EquipmentCategory.Ring, "+50 最大生命"));
        Assert.DoesNotContain(GrantedSupportAffixResolver.Resolve(twoRings), g => g.Support.Id == fire.Id);
        Assert.Empty(EffectiveSupportResolver.ResolveForSkill(twoRings, null, ChromaticShot, 0, false));

        // 仅靠槽位名（未设置 Category）也能识别戒指枚数
        BuildAffixList byBadge = ListOfGroups(
            new BuildAffixGroup("装备", "戒指1", "戒指", string.Empty, "#FFFFFF", new[] { Line(text) }));
        Assert.Single(GrantedSupportAffixResolver.Resolve(byBadge), g => g.Support.Id == fire.Id);
    }

    [Fact]
    public void CoreTarget_OnlyAppliesToFirstActiveRow_AndTagTargetsMatchSkillTags()
    {
        BuildAffixList coreList = ListOf("核心技能被 10 级的速决辅助");
        Skill quick = Support("速决");

        IReadOnlyList<EffectiveSupport> core = EffectiveSupportResolver.ResolveForSkill(coreList, null, ChromaticShot, 0, false);
        Assert.Contains(core, e => e.Support.Id == quick.Id && e.Level == 10 && e.IsGranted && e.Coverage == 1.0);
        // 非核心技能（主动第 2 行起 / 被动行）不受「核心技能」授予影响
        Assert.Empty(EffectiveSupportResolver.ResolveForSkill(coreList, null, ChromaticShot, 1, false));
        Assert.Empty(EffectiveSupportResolver.ResolveForSkill(coreList, null, ChromaticShot, 0, true));

        BuildAffixList breakList = ListOf("破击技能被 (30-35) 级快速回气辅助");
        Skill quickReturn = Support("快速回气");
        Assert.Contains(EffectiveSupportResolver.ResolveForSkill(breakList, null, FrostImpact, 1, false),
            e => e.Support.Id == quickReturn.Id && e.Level == 35);
        Assert.Empty(EffectiveSupportResolver.ResolveForSkill(breakList, null, FlameSlash, 0, false));

        BuildAffixList warcryList = ListOf("战吼技能被 (16-20) 级角斗怒吼辅助");
        Skill roar = Support("角斗怒吼");
        Assert.Contains(EffectiveSupportResolver.ResolveForSkill(warcryList, null, FearlessWarcry, 2, false),
            e => e.Support.Id == roar.Id && e.Level == 20);
        Assert.Empty(EffectiveSupportResolver.ResolveForSkill(warcryList, null, FrostImpact, 0, false));
    }

    [Fact]
    public void SameSupport_MergesByHigherLevel_AndNeverStacksTwice()
    {
        Skill scatter = Support("散射");
        BuildAffixList grant10 = ListOf("核心技能被 10 级的散射辅助");
        BuildAffixList grant30 = ListOf("核心技能被 30 级的散射辅助");

        // 词缀 Lv10 vs 技能页 Lv20 → 保留技能页 Lv20（A9）
        IReadOnlyList<EffectiveSupport> pageWins = EffectiveSupportResolver.ResolveForSkill(
            grant10, new[] { (scatter, 20) }, ChromaticShot, 0, false);
        EffectiveSupport single = Assert.Single(pageWins);
        Assert.Equal(20, single.Level);
        Assert.False(single.IsGranted);
        Assert.Equal(1.0, single.Coverage, 6);

        // 词缀 Lv30 vs 技能页 Lv20 → 保留词缀 Lv30（A9）
        IReadOnlyList<EffectiveSupport> grantWins = EffectiveSupportResolver.ResolveForSkill(
            grant30, new[] { (scatter, 20) }, ChromaticShot, 0, false);
        EffectiveSupport grantedSingle = Assert.Single(grantWins);
        Assert.Equal(30, grantedSingle.Level);
        Assert.True(grantedSingle.IsGranted);

        // 技能页辅助 Lv20 生效时额外伤害 +15%（Lv10 词缀被淘汰 → 不是 +11%，也不会叠加）
        CalculatorComputationResult pageHigher = Compute(grant10, ChromaticShot, pageSupports: new[] { (scatter, 20) });
        Assert.Equal(15.0, pageHigher.StatResults[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 4);
        Assert.DoesNotContain(pageHigher.StatResults[CalcAffixStatRow.ExtraDamageBonus].Contributions,
            c => c.ItemTitle.StartsWith("词缀授予", StringComparison.Ordinal));

        // 词缀 Lv30 生效时（逐级数值高于 Lv20），且只计一次
        CalculatorComputationResult grantHigher = Compute(grant30, ChromaticShot, pageSupports: new[] { (scatter, 20) });
        double grantHigherExtra = grantHigher.StatResults[CalcAffixStatRow.ExtraDamageBonus].ResultValue;
        Assert.True(grantHigherExtra > 15.0 + 1e-6);
        Assert.Single(grantHigher.StatResults[CalcAffixStatRow.ExtraDamageBonus].Contributions,
            c => c.ItemTitle == "词缀授予 · 散射");
    }

    [Fact]
    public void GrantedSupport_ChangesComputation_WithoutWritingBackToSkillLoadout()
    {
        var state = new BuildState();
        state.Skills.SetSkill(isPassive: false, 0, ChromaticShot.Id);
        int energyBefore = state.Skills.EnergyUsed;
        Assert.Equal(0, energyBefore);

        BuildAffixList baseline = BuildAffixList.Empty;
        CalculatorComputationResult withoutGrant = Compute(baseline, ChromaticShot);
        CalculatorComputationResult withGrant = Compute(
            ListOf("核心技能被 10 级的散射辅助"), ChromaticShot);

        StatAffixResult baselineCount = withoutGrant.StatResults[CalcAffixStatRow.ProjectileCount];
        StatAffixResult grantedCount = withGrant.StatResults[CalcAffixStatRow.ProjectileCount];
        Assert.Equal(baselineCount.ResultValue + 2, grantedCount.ResultValue, 6); // 散射 Lv10：+2 投射物数量
        Assert.Contains(grantedCount.Contributions, c => c.ItemTitle == "词缀授予 · 散射");
        Assert.True(withGrant.Dps!.TotalDps > withoutGrant.Dps!.TotalDps);
        Assert.Contains(withGrant.StatResults[CalcAffixStatRow.ExtraDamageBonus].Contributions,
            c => c.ItemTitle == "词缀授予 · 散射" && Math.Abs(c.TotalValue - 11.0) < 1e-6); // Lv10 额外 +11% 伤害

        // 不写回技能页：辅助槽仍为空、能量不变（不占槽、不影响校验 / 导出）
        for (int slot = 0; slot < SkillLoadout.SupportSlotCount; slot++)
        {
            Assert.Null(state.Skills.GetSupport(isPassive: false, 0, slot));
        }

        Assert.Equal(energyBefore, state.Skills.EnergyUsed);
        Assert.Equal(0, state.Skills.EnergyUsed);
    }

    [Fact]
    public void RotationSupports_ScaleDamageByFiftyPercentCoverage()
    {
        BuildAffixList list = ListOf(
            "间隔 10 秒，轮流获得以下效果：核心技能被 25 级致盲和疾风投射辅助；核心技能被 25 级范围扩大和慢速投射辅助");
        IReadOnlyList<EffectiveSupport> effective = EffectiveSupportResolver.ResolveForSkill(list, null, ChromaticShot, 0, false);
        Assert.Equal(4, effective.Count);
        Assert.All(effective, e =>
        {
            Assert.True(e.IsGranted);
            Assert.Equal(0.5, e.Coverage, 6);
            Assert.True(e.IsRotational);
            Assert.Contains("轮换 50% 覆盖率", e.LevelBadge);
        });

        SupportDamageResult rotated = SupportDamageResolver.Resolve(effective, ChromaticShot, hasCurseSource: false, isNearEnemy: true);

        // 疾风投射 Lv25 额外 27.5% × 0.5 = 13.75；范围扩大 20.8% × 0.5 = 10.4；慢速投射 29.5% × 0.5 = 14.75
        IReadOnlyList<StatAffixContribution> contribs = rotated.ElementExtraContributions[BasicFlatElements.Physical];
        Assert.Contains(contribs, c => c.ItemTitle == "词缀授予 · 疾风投射" && Math.Abs(c.Value - 13.75) < 1e-6
            && c.TierBadge.Contains("轮换 50% 覆盖率"));
        Assert.Contains(contribs, c => c.ItemTitle == "词缀授予 · 范围扩大" && Math.Abs(c.Value - 10.4) < 1e-6);
        Assert.Contains(contribs, c => c.ItemTitle == "词缀授予 · 慢速投射" && Math.Abs(c.Value - 14.75) < 1e-6);

        double expectedFactor = 1.1375 * 1.104 * 1.1475;
        Assert.Equal(expectedFactor, rotated.ElementExtraFactors[BasicFlatElements.Physical], 6);

        // 常驻词缀（无覆盖率折算）对照：同等级单条疾风投射应为其原始 27.5%
        IReadOnlyList<EffectiveSupport> steady = EffectiveSupportResolver.ResolveForSkill(
            ListOf("核心技能被 25 级疾风投射辅助"), null, ChromaticShot, 0, false);
        SupportDamageResult steadyResult = SupportDamageResolver.Resolve(steady, ChromaticShot, hasCurseSource: false, isNearEnemy: true);
        Assert.Equal(1.275, steadyResult.ElementExtraFactors[BasicFlatElements.Physical], 6);
        Assert.Contains(steadyResult.ElementExtraContributions[BasicFlatElements.Physical],
            c => c.ItemTitle == "词缀授予 · 疾风投射" && Math.Abs(c.Value - 27.5) < 1e-6);
    }

    [Fact]
    public void GrantedTangleSupport_MarksSelectedSkillAsTangleSkill()
    {
        BuildAffixList list = ListOf("核心技能被 20 级法术纠缠辅助");
        IReadOnlyList<EffectiveSupport> effective = EffectiveSupportResolver.ResolveForSkill(list, null, ChromaticShot, 0, false);
        Assert.Contains(effective, e => TangleResolver.IsSpellTangleSupportId(e.Support.Id));

        Assert.True(TangleResolver.IsTangleSkill(ChromaticShot, EffectiveSupportResolver.ToSupportLevels(effective)));
        Assert.False(TangleResolver.IsTangleSkill(ChromaticShot, null));

        // 非核心行不触发（目标范围仍生效）
        IReadOnlyList<EffectiveSupport> row2 = EffectiveSupportResolver.ResolveForSkill(list, null, ChromaticShot, 2, false);
        Assert.False(TangleResolver.IsTangleSkill(ChromaticShot, EffectiveSupportResolver.ToSupportLevels(row2)));
    }

    [Fact]
    public void PassiveBarGrants_OnlyAffectMatchingPassiveRows_AndScaleAuraEffect()
    {
        Skill restrain = Support("精密 节流");
        Skill concentrated = Support("精密 全神贯注");
        IReadOnlyList<GrantedSupportGrant> grants = GrantedSupportAffixResolver.ResolveTexts(new[]
        {
            "前两个被动技能栏被 40 级的精密 节流辅助",
            "后两个被动技能栏被 40 级的精密 全神贯注辅助",
        });

        // 前两个被动栏（0/1）只拿到 精密 节流，且没有「光环效果」词条 → 光环效果不变
        foreach (int row in new[] { 0, 1 })
        {
            IReadOnlyList<EffectiveSupport> effective = EffectiveSupportResolver.ResolveForPassiveRow(null, grants, row);
            Assert.Contains(effective, e => e.Support.Id == restrain.Id && e.IsGranted);
            Assert.DoesNotContain(effective, e => e.Support.Id == concentrated.Id);
            (double normal, double extra) = SupportDamageResolver.ResolveAuraSupportEffect(effective);
            Assert.Equal(0, normal, 6);
            Assert.Equal(1.0, extra, 6);
        }

        // 后两个被动栏（2/3）只拿到 精密 全神贯注 Lv40（+45% 光环效果）
        foreach (int row in new[] { 2, 3 })
        {
            IReadOnlyList<EffectiveSupport> effective = EffectiveSupportResolver.ResolveForPassiveRow(null, grants, row);
            Assert.Contains(effective, e => e.Support.Id == concentrated.Id && e.Level == 40 && e.IsGranted);
            Assert.DoesNotContain(effective, e => e.Support.Id == restrain.Id);
            (double normal, double extra) = SupportDamageResolver.ResolveAuraSupportEffect(effective);
            Assert.Equal(45.0, normal, 6);
            Assert.Equal(1.0, extra, 6);
        }
    }

    [Fact]
    public void Build_LegendaryHeadlessCrown_GrantsPreciseConcentrationToBackPassiveRows()
    {
        // 传奇「无首之冕」：前两个被动技能栏被 N 级精密 节流辅助 / 后两个被动技能栏被 N 级精密 全神贯注辅助
        LegendaryEquipmentDefinition def = LegendaryEquipmentDatabase.Default.Find("headless-crown")!;
        BuildAffixGroup baselineFront = BuildAffixListBuilder.Build(AuraState()).Groups
            .Single(g => g.SourceTab == "技能" && g.SourceBadge == "光环" && g.ItemTitle == "武器增幅");
        BuildAffixGroup baselineBack;
        {
            BuildState state = AuraState();
            state.Skills.SetSkill(isPassive: true, 2, "Elemental_Resistance");
            baselineBack = BuildAffixListBuilder.Build(state).Groups
                .Single(g => g.SourceTab == "技能" && g.SourceBadge == "光环" && g.ItemTitle == "元素抵抗");
        }

        BuildState equipped = AuraState();
        equipped.Skills.SetSkill(isPassive: true, 2, "Elemental_Resistance");
        EquipmentInstance item = equipped.Equipment.AddLegendary(def);
        Assert.True(equipped.Equipment.EquipAuto(item.InstanceId));
        List<BuildAffixGroup> auras = BuildAffixListBuilder.Build(equipped).Groups
            .Where(g => g.SourceTab == "技能" && g.SourceBadge == "光环").ToList();

        // 前两个被动栏（第 1 行）：只有 精密 节流（不放大光环效果），数值与基线一致
        BuildAffixGroup front = auras.Single(g => g.ItemTitle == "武器增幅");
        Assert.Equal(baselineFront.Lines.Select(l => l.Text), front.Lines.Select(l => l.Text));
        Assert.DoesNotContain("含光环辅助效果", front.ItemSubtitle);

        // 后两个被动栏（第 3 行）：精密 全神贯注放大该光环效果
        BuildAffixGroup back = auras.Single(g => g.ItemTitle == "元素抵抗");
        Assert.NotEqual(baselineBack.Lines.Select(l => l.Text), back.Lines.Select(l => l.Text));
        Assert.Contains("含光环辅助效果", back.ItemSubtitle);

        // 词缀授予辅助不写入技能页：lib 辅助槽仍为空
        for (int slot = 0; slot < SkillLoadout.SupportSlotCount; slot++)
        {
            Assert.Null(equipped.Skills.GetSupport(isPassive: true, 0, slot));
            Assert.Null(equipped.Skills.GetSupport(isPassive: true, 2, slot));
        }
    }

    private static BuildState AuraState()
    {
        var state = new BuildState();
        state.Skills.SetSkill(isPassive: true, 0, "Weapon_Amplification");
        return state;
    }

    [Fact]
    public void LegacyCat1Path_ResolveFromHeroTraits_StillFindsLevelTenMultistrike()
    {
        var state = new BuildState { SelectedHeroId = "Wind_Stalker", Level = 90 };
        var selection = new HeroTraitSelection(HeroDatabase.Default.Find("Wind_Stalker")!, state.Level, state.IsMemoryCarried);
        selection.SelectDefaults();
        Assert.True(selection.Select("700012")); // 嬉戏
        state.HeroTraits = selection;

        IReadOnlyList<GrantedSupport> legacy = GrantedSupportResolver.ResolveFromHeroTraits(HeroTraitSnapshot.Capture(state));
        Assert.Contains(legacy, g => g.Support.Id == "Multistrike" && g.Level == 10);

        // 新解析入口同样能从词缀列表（含英雄特性分组）解析出 猫1 的 10 级连续攻击辅助
        BuildAffixList list = BuildAffixListBuilder.Build(state);
        IReadOnlyList<GrantedSupportGrant> grants = GrantedSupportAffixResolver.Resolve(list);
        Assert.Contains(grants, g => g.Support.Id == "Multistrike" && g.Level == 10
            && g.TargetKind == GrantedSupportTargetKind.CoreActive);

        IReadOnlyList<EffectiveSupport> effective = EffectiveSupportResolver.ResolveForSkill(list, null, FlameSlash, 0, false);
        Assert.Contains(effective, e => e.Support.Id == "Multistrike" && e.Level == 10 && e.IsGranted);

        CalculatorComputationResult result = Compute(list, FlameSlash);
        Assert.Equal(110, result.Multistrike!.ChancePercent, 6);
        Assert.Equal(27, result.Multistrike.DamageIncrementPercent, 6);
    }
}
