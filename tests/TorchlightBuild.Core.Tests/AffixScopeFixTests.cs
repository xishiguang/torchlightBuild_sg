using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 2026-12-28「未生效词条报告」修复专项测试：
/// 核心技能槽位判定、普通投射物伤害/投射物暴击、当前主技能辅助增伤与投射物数量、光环增幅、
/// 诅咒来源自动判定与胆怯承伤、投射物速度/穿透/弹射展示行与狂风、配置状态随 JSON 导入导出。
/// </summary>
public sealed class AffixScopeFixTests
{
    private static Skill Skill(string id) => SkillDatabase.Default.Find(id)!;

    private static BuildAffixList ListOf(params string[] texts)
        => ListOfLines(texts.Select(t => new BuildAffixLine("前缀 1", "T1", "测试", t, IsEmpty: false)).ToArray());

    private static BuildAffixList ListOfLines(params BuildAffixLine[] lines)
    {
        var group = new BuildAffixGroup("装备", "武器1", "测试物品", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static CalculatorComputationResult Compute(
        BuildAffixList list,
        Skill skill,
        int level = 20,
        int row = 0,
        SkillHitMode hitMode = SkillHitMode.OneProjectile,
        IReadOnlyList<(Skill Support, int Level)>? supports = null,
        bool isNearEnemy = true,
        bool hasActiveCurseSkill = false)
    {
        return CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, skill.Id, row, skill, level, null,
            SkillHitMode: hitMode, SelectedSkillSupports: supports,
            IsNearEnemyCombat: isNearEnemy, HasActiveCurseSkill: hasActiveCurseSkill));
    }

    // ==================== 1. 核心技能等级（主动第 1 栏） ====================

    [Fact]
    public void CoreSkillLevel_AppliesOnlyToActiveFirstRow()
    {
        Skill chromatic = Skill("Chromatic_Shot");
        BuildAffixList list = ListOf("+3 核心技能等级");

        CalculatorComputationResult firstRow = Compute(list, chromatic, level: 20, row: 0);
        CalculatorComputationResult secondRow = Compute(list, chromatic, level: 20, row: 1);

        Assert.NotNull(firstRow.Dps?.SkillLevel);
        Assert.Equal(23, firstRow.Dps!.SkillLevel!.EffectiveLevel);
        Assert.Equal(20, secondRow.Dps!.SkillLevel!.EffectiveLevel);
        Assert.True(firstRow.Dps.TotalDps > secondRow.Dps.TotalDps * 1.1);
    }

    // ==================== 2. 普通投射物伤害 / 投射物暴击 ====================

    [Fact]
    public void NormalProjectileDamage_AppliesWithTalentMultiplier_AndOnlyForProjectileSkills()
    {
        var talentLine = new BuildAffixLine("小型天赋", "3/3 点", "小型天赋", "+9% 投射物伤害", IsEmpty: false);
        BuildAffixList list = ListOfLines(talentLine);

        Skill projectileSpell = Skill("Chromatic_Shot"); // 法术 + 投射物
        CalculatorComputationResult with = Compute(list, projectileSpell, row: 0);
        CalculatorComputationResult without = Compute(ListOf(), projectileSpell, row: 0);
        Assert.True(with.Dps!.TotalDps > without.Dps!.TotalDps * 1.2);
        Assert.True(with.Dps.GenericIncreasePercent >= 27 - 1e-6);

        // 非投射物法术技能不吃普通投射物伤害
        Skill nonProjSpell = Skill("Secret_Origin_Unleash"); // 法术/持续/激发，非投射物
        Assert.False(nonProjSpell.HasTag("投射物"));
        CalculatorComputationResult nonProjWith = Compute(list, nonProjSpell);
        CalculatorComputationResult nonProjWithout = Compute(ListOf(), nonProjSpell);
        Assert.Equal(nonProjWithout.Dps!.TotalDps, nonProjWith.Dps!.TotalDps, 6);
    }

    [Fact]
    public void NearEnemyConditionalProjectileDamage_ControlledByIsNearEnemyCombatSwitch()
    {
        BuildAffixList list = ListOf("对近处的敌人 +60% 投射物伤害");
        Skill chromatic = Skill("Chromatic_Shot");

        double nearOn = Compute(list, chromatic, isNearEnemy: true).Dps!.TotalDps;
        double nearOff = Compute(list, chromatic, isNearEnemy: false).Dps!.TotalDps;
        double baseline = Compute(ListOf(), chromatic, isNearEnemy: false).Dps!.TotalDps;

        Assert.Equal(baseline, nearOff, 6);
        Assert.True(nearOn > baseline * 1.4);
    }

    [Fact]
    public void ProjectileCrit_MergesIntoMatchingCritRowOnlyForProjectileSkills()
    {
        BuildAffixList list = ListOf("+30% 投射物暴击值", "+15% 投射物暴击伤害");
        Skill projectileSpell = Skill("Chromatic_Shot");
        Skill nonProjSpell = SkillDatabase.Default.ActiveSkills.First(s => !s.HasTag("投射物") && !OutputRowVisibility.IsAttackSkill(s) && !s.HasTag("激发"));

        var projectileResult = Compute(list, projectileSpell);
        var projectileBase = Compute(ListOf(), projectileSpell);
        Assert.True(projectileResult.Dps!.CritChancePercent > projectileBase.Dps!.CritChancePercent);
        Assert.True(projectileResult.Dps.CritDamagePercent > projectileBase.Dps.CritDamagePercent);
        Assert.True(projectileResult.Dps.TotalDps > projectileBase.Dps.TotalDps);

        // 非投射物法术的法术暴击率行不受投射物暴击值影响
        var nonProjResult = Compute(list, nonProjSpell);
        var nonProjBase = Compute(ListOf(), nonProjSpell);
        Assert.Equal(nonProjBase.StatResults[CalcAffixStatRow.SpellCritChance].ResultValue,
            nonProjResult.StatResults[CalcAffixStatRow.SpellCritChance].ResultValue, 6);
    }

    // ==================== 3. 当前主技能辅助增伤与投射物数量 ====================

    [Fact]
    public void SelectedSkillSupports_AddExtraDamage_ScalesWithLevel_AndDoesNotLeakToOtherRows()
    {
        Skill chromatic = Skill("Chromatic_Shot");
        Skill concentration = Skill("Spell_Concentration");
        BuildAffixList empty = ListOf();

        double baseDps = Compute(empty, chromatic, supports: null).Dps!.TotalDps;
        double lv20Dps = Compute(empty, chromatic, supports: new[] { (concentration, 20) }).Dps!.TotalDps;
        double lv1Dps = Compute(empty, chromatic, supports: new[] { (concentration, 1) }).Dps!.TotalDps;

        Assert.True(lv20Dps > baseDps * 1.25, $"Lv.20 法术集中应带来额外增伤：{baseDps} -> {lv20Dps}");
        Assert.True(lv1Dps > baseDps && lv20Dps > lv1Dps);

        // 词缀「+4 辅助技能等级」使辅助实际等级升到 24，增伤高于裸 Lv.20（独辟蹊径辅助等级部分随之生效）
        BuildAffixList withSupportLevel = ListOf("+4 辅助技能等级");
        double lv24ViaAffix = Compute(withSupportLevel, chromatic, supports: new[] { (concentration, 20) }).Dps!.TotalDps;
        Assert.True(lv24ViaAffix > lv20Dps, $"辅助等级 +4 应提升辅助数值：{lv20Dps} -> {lv24ViaAffix}");

        // 多辅助独立额外乘区叠乘
        Skill scatter = Skill("Multiple_Projectiles");
        double multiSupportDps = Compute(empty, chromatic, supports: new[] { (concentration, 20), (scatter, 20) }, hitMode: SkillHitMode.AllProjectiles).Dps!.TotalDps;
        Assert.True(multiSupportDps > lv20Dps * 1.05);
    }

    [Fact]
    public void SupportScatter_AddsProjectileCount_RespectsCap_AndAffectsAllProjectileMode()
    {
        Skill chromatic = Skill("Chromatic_Shot");
        Skill scatter = Skill("Multiple_Projectiles");
        BuildAffixList empty = ListOf();

        var oneProj = Compute(empty, chromatic, supports: new[] { (scatter, 20) }, hitMode: SkillHitMode.OneProjectile);
        var allProj = Compute(empty, chromatic, supports: new[] { (scatter, 20) }, hitMode: SkillHitMode.AllProjectiles);
        var allProjNoSupport = Compute(empty, chromatic, supports: null, hitMode: SkillHitMode.AllProjectiles);

        StatAffixResult projRow = oneProj.StatResults[CalcAffixStatRow.ProjectileCount];
        Assert.Equal(5, projRow.ResultValue, 6); // 行值显示实际总数：五彩魔矢基础 3 + 散射辅助 2 = 5
        Assert.Equal(5, projRow.ActualValue);
        Assert.True(allProj.Shot!.ProjectileCount > allProjNoSupport.Shot!.ProjectileCount);
        Assert.True(allProj.Dps!.TotalDps > allProjNoSupport.Dps!.TotalDps);

        // 技能「投射物数量不受加成影响」或上限声明时封顶
        BuildAffixList capList = ListOf("投射物数量上限为 4");
        var capped = Compute(capList, chromatic, supports: new[] { (scatter, 20) });
        Assert.Equal(4, capped.StatResults[CalcAffixStatRow.ProjectileCount].ActualValue);
    }

    [Fact]
    public void GrudgeCurseCondition_OnlyAppliesWhenCurseSourcePresent()
    {
        Skill chromatic = Skill("Chromatic_Shot");
        Skill grudge = Skill("Grudge");
        BuildAffixList empty = ListOf();

        double withoutCurse = Compute(empty, chromatic, supports: new[] { (grudge, 20) }, hasActiveCurseSkill: false).Dps!.TotalDps;
        double baseline = Compute(empty, chromatic, supports: null, hasActiveCurseSkill: false).Dps!.TotalDps;
        double withCurseFlag = Compute(empty, chromatic, supports: new[] { (grudge, 20) }, hasActiveCurseSkill: true).Dps!.TotalDps;

        Assert.Equal(baseline, withoutCurse, 6);
        Assert.True(withCurseFlag > baseline * 1.1);
    }

    // ==================== 4. 光环辅助（光环增幅） ====================

    [Fact]
    public void AuraAmplificationSupport_ScalesOnlyItsOwnAura()
    {
        BuildState state = new();
        state.Skills.SetSkill(true, 0, "Weapon_Amplification"); // 光环
        string textWithout = BuildAffixListBuilder.Build(state)
            .Groups.Single(g => g.SourceBadge == "光环").Lines.First(l => l.Text.Contains("物理伤害")).Text;

        state.Skills.SetSupport(true, 0, 0, "Aura_Amplification"); // 光环增幅
        BuildAffixList withSupport = BuildAffixListBuilder.Build(state);
        BuildAffixGroup group = withSupport.Groups.Single(g => g.SourceBadge == "光环");
        string textWith = group.Lines.First(l => l.Text.Contains("物理伤害")).Text;

        Assert.NotEqual(textWithout, textWith);
        Assert.Contains("含光环辅助效果", group.ItemSubtitle);

        // 挂到另一行光环时，不影响第 0 行光环
        BuildState state2 = new();
        state2.Skills.SetSkill(true, 0, "Weapon_Amplification");
        state2.Skills.SetSkill(true, 1, "Precise_Projectiles");
        state2.Skills.SetSupport(true, 1, 0, "Aura_Amplification");
        BuildAffixList otherRow = BuildAffixListBuilder.Build(state2);
        string aura0Text = otherRow.Groups.First(g => g.SourceBadge == "光环" && g.ItemTitle.Contains("武器增幅"))
            .Lines.First(l => l.Text.Contains("物理伤害")).Text;
        Assert.Equal(textWithout, aura0Text);
    }

    // ==================== 5. 诅咒来源判定、胆怯入列表与承伤 ====================

    [Fact]
    public void CurseSource_RequiresCurseSkillOrApplyCurseText_NotBenefitTextAlone()
    {
        // 仅幽怨受益文本不算诅咒来源
        Assert.False(CurseDamageResolver.ResolveHasCurseSource(ListOf("被辅助技能对被诅咒的敌人额外 +17% 伤害"), false));
        // 词缀明确施加/触发诅咒算诅咒来源
        Assert.True(CurseDamageResolver.ResolveHasCurseSource(ListOf("对敌人造成伤害时，触发 20 级苦痛纠缠诅咒，冷却时间为 0.2 秒"), false));
        Assert.True(CurseDamageResolver.ResolveHasCurseSource(ListOf("击中时施加元素要害诅咒"), false));
        // 主动栏带诅咒标签技能算诅咒来源
        Assert.True(CurseDamageResolver.ResolveHasCurseSource(BuildAffixList.Empty, hasActiveCurseSkill: true));
    }

    [Fact]
    public void TimidCurse_EntersAffixListAndBoostsDamageTaken_WhenCurseActive()
    {
        BuildState state = new();
        state.Skills.SetSkill(false, 0, "Chromatic_Shot");
        state.Skills.SetSkill(false, 4, "Timid"); // 胆怯（诅咒标签，非激发）
        BuildAffixList list = BuildAffixListBuilder.Build(state);

        BuildAffixGroup curseGroup = Assert.Single(list.Groups, g => g.SourceBadge == "诅咒");
        Assert.Equal("胆怯", curseGroup.ItemTitle);
        Assert.Contains(curseGroup.Lines, l => l.Text.Contains("被诅咒的敌人额外") && l.Text.Contains("受到"));

        Skill chromatic = Skill("Chromatic_Shot");
        double dpsWithTimid = Compute(list, chromatic).Dps!.TotalDps;
        // 移除诅咒分组的承伤行后 DPS 回落
        BuildAffixList withoutCurseDamage = new(
            list.Groups.Where(g => !string.Equals(g.SourceBadge, "诅咒", StringComparison.Ordinal)).ToList(),
            Array.Empty<BuildAffixTab>(), 0, 0, 0);
        double dpsWithoutCurse = Compute(withoutCurseDamage, chromatic).Dps!.TotalDps;
        Assert.True(dpsWithTimid > dpsWithoutCurse * 1.2, $"胆怯诅咒承伤应提升 DPS：{dpsWithoutCurse} -> {dpsWithTimid}");
    }

    // ==================== 6. 投射物速度 / 穿透 / 弹射展示行与狂风 ====================

    [Fact]
    public void ProjectileSpeedPenetrationBounce_RowsAggregateValues()
    {
        BuildAffixList list = ListOf("+30% 投射物速度", "额外 +20% 投射物速度", "+1 弹射次数", "+2 直射投射物穿透次数");
        var result = Compute(list, Skill("Chromatic_Shot"));

        StatAffixResult speedRow = result.StatResults[CalcAffixStatRow.ProjectileSpeed];
        Assert.Equal(1.3 * 1.2 * 100 - 100, speedRow.ResultValue, 6);
        Assert.Equal(1, result.StatResults[CalcAffixStatRow.ProjectileBounce].ResultValue, 6);
        Assert.Equal(2, result.StatResults[CalcAffixStatRow.ProjectilePenetration].ResultValue, 6);
    }

    [Fact]
    public void GaleTalent_ConvertsProjectileSpeedToExtraProjectileDamage()
    {
        Skill chromatic = Skill("Chromatic_Shot");
        BuildAffixList speedOnly = ListOf("+50% 投射物速度");
        BuildAffixList withGale = ListOf("+50% 投射物速度", "对投射物速度加成的 60% 同样作用于对投射物伤害的额外加成");

        double baseDps = Compute(ListOf(), chromatic).Dps!.TotalDps;
        double speedOnlyDps = Compute(speedOnly, chromatic).Dps!.TotalDps;
        double galeDps = Compute(withGale, chromatic).Dps!.TotalDps;

        // 无狂风时投射物速度不直接加伤害
        Assert.Equal(baseDps, speedOnlyDps, 6);
        // 有狂风时：速度 +50% × 60% = 额外 +30% 投射物伤害
        Assert.Equal(speedOnlyDps * 1.30, galeDps, 4);
    }

    [Fact]
    public void GaleTalent_ExcludesExtraAndSupportSpeed_ButKeepsAuraSpeed()
    {
        const string galeText = "对投射物速度加成的 60% 同样作用于对投射物伤害的额外加成";
        Skill chromatic = Skill("Chromatic_Shot");

        // 角色本身普通速度 50 + 光环「精准投射」11.25；额外投射速度 40 与辅助技能速度 30 不计入狂风
        var groups = new[]
        {
            new BuildAffixGroup("装备", "", "武器1", "", "#FFFFFF", new[]
            {
                new BuildAffixLine("前缀 1", "T1", "测试", "+50% 投射物速度", IsEmpty: false),
                new BuildAffixLine("前缀 2", "T1", "测试", "额外 +40% 投射物速度", IsEmpty: false),
                new BuildAffixLine("前缀 3", "T1", "测试", galeText, IsEmpty: false),
            }),
            new BuildAffixGroup("技能", "光环", "精准投射", "", "#FFFFFF", new[]
            {
                new BuildAffixLine("效果 3", "", "精准投射", "+11.25% 投射物速度", IsEmpty: false),
            }),
            new BuildAffixGroup("技能", "辅助", "辅助 · 疾风助力", "", "#FFFFFF", new[]
            {
                new BuildAffixLine("辅助效果", "", "疾风助力", "被辅助技能 +30% 投射物速度", IsEmpty: false),
            }),
        };
        BuildAffixList list = new(groups, Array.Empty<BuildAffixTab>(), 1, 5, 0);

        Assert.Equal(61.25, AffixStatCalculator.CalculateGaleProjectileSpeedPercent(list), 6);
        // 面板速度行仍按净增益展示（含额外速度、排除被辅助技能专属），但狂风只取角色本身普通速度
        CalculatorComputationResult result = Compute(list, chromatic);
        Assert.Equal((100 + 61.25) * 1.4 - 100, result.StatResults[CalcAffixStatRow.ProjectileSpeed].ResultValue, 6);
        BuildAffixList galeOnly = new(
            new[] { groups[0] with { Lines = new[] { groups[0].Lines[2] } } }, Array.Empty<BuildAffixTab>(), 1, 1, 0);
        double baseDps = Compute(galeOnly, chromatic).Dps!.TotalDps;
        Assert.Equal(baseDps * (1 + 61.25 * 0.60 / 100.0), result.Dps!.TotalDps, 4);
    }

    // ==================== 7. 配置状态随 JSON 导入导出 ====================

    [Fact]
    public void ConfigurationSnapshot_RoundTripsThroughJson_AndLegacyJsonKeepsCurrentConfig()
    {
        BuildState source = new()
        {
            IsFocusBlessingEnabled = true,
            FocusBlessingStacks = 5,
            IsAgilityBlessingEnabled = true,
            AgilityBlessingStacks = 3,
            IsDivineGiftEnabled = true,
            DivineGiftConsumedFocusStacks = 4,
            IsMonsterFrostbitten = true,
            IsMonsterParalyzed = true,
            MonsterParalysisStacks = 7,
            MonsterArmor = 30000,
            MonsterResistancePercent = 45,
            IsNearEnemyCombat = false,
        };

        string json = BuildDataTransfer.Serialize(source);
        BuildState restored = new();
        BuildImportSummary summary = BuildDataTransfer.ImportJson(restored, json);
        Assert.Empty(summary.Warnings);

        Assert.True(restored.IsFocusBlessingEnabled);
        Assert.Equal(5, restored.FocusBlessingStacks);
        Assert.True(restored.IsAgilityBlessingEnabled);
        Assert.Equal(3, restored.AgilityBlessingStacks);
        Assert.Equal(4, restored.DivineGiftConsumedFocusStacks);
        Assert.True(restored.IsMonsterFrostbitten);
        Assert.True(restored.IsMonsterParalyzed);
        Assert.Equal(7, restored.MonsterParalysisStacks);
        Assert.Equal(30000, restored.MonsterArmor);
        Assert.Equal(45, restored.MonsterResistancePercent);
        Assert.False(restored.IsNearEnemyCombat);

        // 旧 JSON（不含 Configuration 节点）：导入不覆盖现有配置
        BuildState legacyTarget = new() { IsMonsterFrostbitten = true, IsNearEnemyCombat = false, DivineGiftConsumedFocusStacks = 3 };
        BuildDataTransfer.Import(legacyTarget, new BuildDataSnapshot { Configuration = null });
        Assert.True(legacyTarget.IsMonsterFrostbitten);
        Assert.False(legacyTarget.IsNearEnemyCombat);
        Assert.Equal(3, legacyTarget.DivineGiftConsumedFocusStacks);
    }

    // ==================== 8. 真实模板「法系纠缠（T2）」回归 ====================

    [Fact]
    public void FullT2Template_BrokenAffixesNowTakeEffect()
    {
        string repoRoot = FindRepoRoot();
        string templatePath = Path.Combine(repoRoot, "计算模板", "法系纠缠（T2）.json");
        Assert.True(File.Exists(templatePath), $"模板文件应存在于仓库：{templatePath}");

        BuildState state = new();
        BuildImportSummary summary = BuildDataTransfer.ImportJson(state, File.ReadAllText(templatePath));
        Assert.Empty(summary.Warnings);
        Assert.Equal("Chromatic_Shot", state.Skills.GetSkill(false, 0));
        Assert.Equal("Timid", state.Skills.GetSkill(false, 4));

        BuildAffixList list = BuildAffixListBuilder.Build(state);
        Skill chromatic = Skill("Chromatic_Shot");
        SkillLevelBonusSource[] _ = Array.Empty<SkillLevelBonusSource>();

        // 模拟计算页采集快照：当前主技能 + 该行辅助
        var supports = new List<(Skill Support, int Level)>();
        for (int slot = 0; slot < SkillLoadout.SupportSlotCount; slot++)
        {
            string? supportId = state.Skills.GetSupport(false, 0, slot);
            if (supportId is not null)
            {
                supports.Add((Skill(supportId), state.Skills.GetSupportLevel(false, 0, slot)));
            }
        }
        Assert.Equal(5, supports.Count);

        bool hasCurseSkill = Enumerable.Range(0, SkillLoadout.ActiveRowCount)
            .Any(r => state.Skills.GetSkill(false, r) is { } id && SkillDatabase.Default.Find(id) is { } s && s.HasTag("诅咒"));
        Assert.True(hasCurseSkill); // 第 5 槽胆怯

        var result = Compute(list, chromatic, level: state.Skills.GetSkillLevel(false, 0), row: 0,
            supports: supports, hasActiveCurseSkill: hasCurseSkill);
        // 核心技能等级（主动第 1 栏）+3 生效：面板 20 + 词缀加成达到 30 级
        Assert.NotNull(result.Dps?.SkillLevel);
        Assert.True(result.Dps!.SkillLevel!.EffectiveLevel >= 30, $"五彩魔矢应吃到 +3 核心技能等级：{result.Dps.SkillLevel}");
        // 投射物速度面板行已汇总追忆/鞋子/光环的速度词缀
        Assert.True(result.StatResults[CalcAffixStatRow.ProjectileSpeed].ResultValue > 50);
        // 辅助增伤 + 诅咒承伤 + 核心等级等全部生效后，DPS 显著高于修复前基准 378,571.03
        Assert.True(result.Dps.TotalDps > 378571.03 * 5, $"修复后模板 DPS 应大幅提升：{result.Dps.TotalDps:N0}");

        // 单独验证：全部辅助去掉后 DPS 明显下降（辅助本体已真实生效）
        var noSupportResult = Compute(list, chromatic, level: state.Skills.GetSkillLevel(false, 0), row: 0,
            supports: null, hasActiveCurseSkill: hasCurseSkill);
        Assert.True(result.Dps.TotalDps > noSupportResult.Dps!.TotalDps * 1.8);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "TorchlightBuild.sln"))) return dir.FullName;
            dir = dir.Parent!;
        }
        return Directory.GetCurrentDirectory();
    }
}
