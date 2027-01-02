using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 华贵辅助技能（148 个）Tier 档位与数值折算测试：
/// Tier 文本入库 / 档位辅助方法、装配层档位存储与夹取、EffectiveSupport 透传、
/// Tier 效果行解析（无条件 / 条件 / 满层叠层 / 冷却与贯注速度行 / 召唤物 / 爆炸次数）、
/// 机制行只登记 MechanicNotes、魔力封印补偿 Tier 行、导出与导入保留档位、计算入口端到端按档位生效。
/// </summary>
public sealed class MagnificentSupportAffixTests
{
    private static Skill Skill(string id) => SkillDatabase.Default.Find(id)!;

    private static readonly AttackWeaponSnapshot TestWeapon = new(
        "测试武器", new[] { "100 - 100 物理伤害", "1.5 攻击速度", "500 暴击值" }, Array.Empty<WeaponAffixText>());

    private static SupportDamageResult Resolve(
        string supportId,
        int tier = 0,
        SupportEffectContext? ctx = null,
        Skill? selectedSkill = null)
    {
        Skill support = Skill(supportId);
        var effective = new[] { new EffectiveSupport(support, 20, 1.0, false, null, tier) };
        return SupportDamageResolver.Resolve(
            effective, selectedSkill ?? Skill("Focused_Slash"),
            hasCurseSource: true, isNearEnemy: true, context: ctx ?? new SupportEffectContext());
    }

    [Fact]
    public void TierTexts_AreLoaded_AndTierHelpersClamp()
    {
        Skill duel = Skill("Focused_Slash_Duel_Magnificent");
        Assert.True(duel.HasTierTexts);
        Assert.Equal(3, duel.TierTexts.Count);
        Assert.Equal(0, duel.DefaultTier);
        Assert.Equal(2, duel.MaxTier);
        Assert.Contains("(75–85)%", duel.TierTextAt(0));
        Assert.Contains("(55–60)%", duel.TierTextAt(2));
        // 越界档位回退到最接近的已有序号
        Assert.Equal(duel.TierTextAt(2), duel.TierTextAt(99));
        Assert.Equal(duel.TierTextAt(0), duel.TierTextAt(-3));
        // 组合文本 = 基础描述 + 所选档位效果（不影响 TextAt 本身）
        string t0 = duel.EffectTextAt(20, 0);
        Assert.Contains("被辅助技能额外 +20% 伤害", t0);
        Assert.Contains("(75–85)%", t0);
        Assert.DoesNotContain("(55–60)%", t0);
        Assert.DoesNotContain("Tier", duel.TextAt(20));

        // 普通辅助没有 Tier 文本：TierTextAt 为 null，EffectTextAt 等同 TextAt
        Skill normal = Skill("Added_Fire_Damage");
        Assert.False(normal.HasTierTexts);
        Assert.Null(normal.TierTextAt(0));
        Assert.Equal(normal.TextAt(20), normal.EffectTextAt(20, 0));

        // 全部华贵辅助均有 3 档 Tier 文本
        var magnificent = SkillDatabase.Default.SupportSkills.Where(s => s.IsMagnificentSupport).ToList();
        Assert.Equal(148, magnificent.Count);
        Assert.All(magnificent, s =>
        {
            Assert.True(s.HasTierTexts);
            Assert.Equal(3, s.TierTexts.Count);
            Assert.Equal(new[] { 0, 1, 2 }, s.TierTexts.Select(t => t.Tier).ToArray());
        });
    }

    [Fact]
    public void Loadout_TierDefaults_ClampsAndResets()
    {
        var loadout = new SkillLoadout();
        loadout.SetSkill(false, 0, "Focused_Slash");
        loadout.SetSupport(false, 0, 2, "Focused_Slash_Duel_Magnificent");
        Assert.Equal(0, loadout.GetSupportTier(false, 0, 2));

        loadout.SetSupportTier(false, 0, 2, 2);
        Assert.Equal(2, loadout.GetSupportTier(false, 0, 2));
        loadout.SetSupportTier(false, 0, 2, 99);
        Assert.Equal(2, loadout.GetSupportTier(false, 0, 2));
        loadout.SetSupportTier(false, 0, 2, -5);
        Assert.Equal(0, loadout.GetSupportTier(false, 0, 2));

        // 普通辅助无 Tier 文本：档位始终为 0
        loadout.SetSupport(false, 0, 1, "Added_Fire_Damage");
        loadout.SetSupportTier(false, 0, 1, 2);
        Assert.Equal(0, loadout.GetSupportTier(false, 0, 1));

        // 重新放入 / 清空辅助都会重置档位
        loadout.SetSupportTier(false, 0, 2, 1);
        loadout.SetSupport(false, 0, 2, null);
        Assert.Equal(0, loadout.GetSupportTier(false, 0, 2));
        loadout.SetSupport(false, 0, 2, "Focused_Slash_Duel_Magnificent");
        Assert.Equal(0, loadout.GetSupportTier(false, 0, 2));

        // 空槽位设置档位抛异常
        Assert.Throws<InvalidOperationException>(() => loadout.SetSupportTier(false, 1, 0, 1));
    }

    [Fact]
    public void EffectiveSupportResolver_PassesTierPerSupport()
    {
        var supports = new[] { (Skill("Focused_Slash_Duel_Magnificent"), 20) };
        IReadOnlyList<EffectiveSupport> resolved = EffectiveSupportResolver.ResolveForSkill(
            supports, Skill("Focused_Slash"), 0, false, Array.Empty<GrantedSupportGrant>(),
            new Dictionary<string, int> { ["Focused_Slash_Duel_Magnificent"] = 2 });
        Assert.Single(resolved);
        Assert.Equal(2, resolved[0].Tier);

        // 未提供档位时按 Tier 0
        IReadOnlyList<EffectiveSupport> defaulted = EffectiveSupportResolver.ResolveForSkill(
            supports, Skill("Focused_Slash"), 0, false, Array.Empty<GrantedSupportGrant>());
        Assert.Equal(0, defaulted[0].Tier);
    }

    [Fact]
    public void UnconditionalAndConditionalTierLines_ScaleByTierAndContext()
    {
        // 专注斩：决斗（华贵）Tier 0 +(75–85)% → 取上限 85；基础 +20% 伤害也计入
        SupportDamageResult t0 = Resolve("Focused_Slash_Duel_Magnificent", tier: 0, ctx: new SupportEffectContext(NearbyEnemyCount: 1));
        SupportDamageResult t2 = Resolve("Focused_Slash_Duel_Magnificent", tier: 2, ctx: new SupportEffectContext(NearbyEnemyCount: 1));
        Assert.Equal(1.2 * 1.85, t0.ElementExtraFactors[BasicFlatElements.Physical], 6);
        Assert.Equal(1.2 * 1.60, t2.ElementExtraFactors[BasicFlatElements.Physical], 6);
        Assert.Contains(t0.ElementExtraContributions[BasicFlatElements.Physical],
            c => c.Text.Contains("(75–85)%", StringComparison.Ordinal) && c.TierBadge.Contains("Tier 0", StringComparison.Ordinal));
        // 周围有 2 个敌人：条件不满足，只剩基础 +20% 伤害
        SupportDamageResult multi = Resolve("Focused_Slash_Duel_Magnificent", tier: 0, ctx: new SupportEffectContext(NearbyEnemyCount: 2));
        Assert.Equal(1.2, multi.ElementExtraFactors[BasicFlatElements.Physical], 6);

        // 烈焰斩：近患（华贵）距离衰减按上限计入
        SupportDamageResult closer = Resolve("Flame_Slash_Immediate_Threat_Magnificent", tier: 0, selectedSkill: Skill("Flame_Slash"));
        Assert.Equal(1.2 * 1.47, closer.ElementExtraFactors[BasicFlatElements.Fire], 6);

        // 寒霜地面：霜冻（华贵）需「怪物·冰封」勾选
        SupportDamageResult notFrozen = Resolve("Frost_Terra_Rime_Magnificent", tier: 0, ctx: new SupportEffectContext(IsMonsterFrozen: false));
        SupportDamageResult frozen = Resolve("Frost_Terra_Rime_Magnificent", tier: 0, ctx: new SupportEffectContext(IsMonsterFrozen: true));
        Assert.Equal(1.2, notFrozen.ElementExtraFactors[BasicFlatElements.Cold], 6);
        Assert.Equal(1.2 * 1.36, frozen.ElementExtraFactors[BasicFlatElements.Cold], 6);

        // 暴走巨刃：亡命（华贵）已损生命满上限 45%（Tier 0）
        SupportDamageResult fullLife = Resolve("Berserking_Blade_Desperation_Magnificent", tier: 0, ctx: new SupportEffectContext(IsLifeNotFull: false), selectedSkill: Skill("Berserking_Blade"));
        SupportDamageResult lostLife = Resolve("Berserking_Blade_Desperation_Magnificent", tier: 0, ctx: new SupportEffectContext(IsLifeNotFull: true), selectedSkill: Skill("Berserking_Blade"));
        Assert.Equal(1.2, fullLife.ElementExtraFactors[BasicFlatElements.Physical], 6);
        Assert.Equal(1.2 * 1.45, lostLife.ElementExtraFactors[BasicFlatElements.Physical], 6);
    }

    [Fact]
    public void StackingAndGuideLayerTierLines_UseCapAndContextValues()
    {
        // 雷暴射线：凌厉（华贵）2 秒内每使用一次 +3.4–3.8%，最多叠加 10 次 → 满层 38%（Tier 0）
        SupportDamageResult cast = Resolve("Lightning_Beam_Relentless_Magnificent", tier: 0, selectedSkill: Skill("Lightning_Beam"));
        Assert.Equal(1.2 * 1.38, cast.ElementExtraFactors[BasicFlatElements.Lightning], 6);

        // 雷霆贯注：捷足（华贵）移动叠乘：每层 6.8%（Tier 0），上限 5 层 → 1.068^5
        SupportDamageResult stationary = Resolve("Thunder_Focus_Quickstep_Magnificent", tier: 0, ctx: new SupportEffectContext(IsMoving: false), selectedSkill: Skill("Thunder_Focus"));
        SupportDamageResult moving = Resolve("Thunder_Focus_Quickstep_Magnificent", tier: 0, ctx: new SupportEffectContext(IsMoving: true), selectedSkill: Skill("Thunder_Focus"));
        Assert.Equal(1.2, stationary.ElementExtraFactors[BasicFlatElements.Physical], 6);
        Assert.Equal(1.2 * Math.Pow(1.068, 5), moving.ElementExtraFactors[BasicFlatElements.Physical], 6);

        // 灼热射线：增压（华贵）每层引导层数 +7.6%（Tier 0），引导 3 层 → 22.8%
        SupportDamageResult noGuide = Resolve("Scorching_Beam_Supercharge_Magnificent", tier: 0, ctx: new SupportEffectContext(GuideLayerCount: 0), selectedSkill: Skill("Scorching_Beam"));
        SupportDamageResult guided = Resolve("Scorching_Beam_Supercharge_Magnificent", tier: 0, ctx: new SupportEffectContext(GuideLayerCount: 3), selectedSkill: Skill("Scorching_Beam"));
        Assert.Equal(1.2, noGuide.ElementExtraFactors[BasicFlatElements.Fire], 6);
        Assert.Equal(1.2 * 1.228, guided.ElementExtraFactors[BasicFlatElements.Fire], 6);

        // 灼热射线：震波（华贵）最近每产生 1 次爆炸 +2% 技能范围、额外 +(1.4–1.6)% 伤害，最多增加 20 次
        SupportDamageResult explosion = Resolve("Scorching_Beam_Shockwave_Magnificent", tier: 0, selectedSkill: Skill("Scorching_Beam"));
        Assert.Equal(1.2 * 1.32, explosion.ElementExtraFactors[BasicFlatElements.Fire], 6);
        Assert.NotNull(explosion.RowContributions);
        Assert.Contains(explosion.RowContributions![CalcAffixStatRow.SkillRange], c => Math.Abs(c.TotalValue - 40) < 1e-6);
    }

    [Fact]
    public void TierStatAndSummonRows_FeedExpectedChannels()
    {
        // 锐利贯注：砥砺（华贵）贯注速度行：Tier 0 上限 36%，Tier 2 上限 26%
        SupportDamageResult t0 = Resolve("Acuteness_Focus_Sharpening_Magnificent", tier: 0, selectedSkill: Skill("Acuteness_Focus"));
        SupportDamageResult t2 = Resolve("Acuteness_Focus_Sharpening_Magnificent", tier: 2, selectedSkill: Skill("Acuteness_Focus"));
        Assert.Contains(t0.RowContributions![CalcAffixStatRow.ChannelSpeed], c => Math.Abs(c.TotalValue - 36) < 1e-6);
        Assert.Contains(t2.RowContributions![CalcAffixStatRow.ChannelSpeed], c => Math.Abs(c.TotalValue - 26) < 1e-6);

        // 召唤寒冰之灵：冷冽（华贵）冰封敌人 → 召唤物额外伤害行：基础 +20%，Tier 0 再 +60%
        SupportDamageResult summon = Resolve("Summon_Frost_Magus_Piercing_Cold_Magnificent", tier: 0,
            ctx: new SupportEffectContext(IsMonsterFrozen: true), selectedSkill: Skill("Summon_Frost_Magus"));
        Assert.Equal(80.0, summon.RowContributions![CalcAffixStatRow.SummonExtraDamageBonus].Sum(c => c.TotalValue), 6);
        SupportDamageResult summonUnfrozen = Resolve("Summon_Frost_Magus_Piercing_Cold_Magnificent", tier: 0,
            ctx: new SupportEffectContext(IsMonsterFrozen: false), selectedSkill: Skill("Summon_Frost_Magus"));
        Assert.Equal(20.0, summonUnfrozen.RowContributions![CalcAffixStatRow.SummonExtraDamageBonus].Sum(c => c.TotalValue), 6);
    }

    [Fact]
    public void UnconvertibleTierMechanicLines_OnlyRegisterMechanicNotes()
    {
        // 召唤雷霆之灵：辟雷（华贵）Tier 0：
        // 「获得的被辅助技能提供的魔灵之源获得额外效果：+(1.8–2)% 闪电抗性上限」与「被辅助技能 -50% 魔力封印补偿」
        // 均无法在直击解析器里折算 → 只登记机制说明，不产生数值贡献
        SupportDamageResult result = Resolve("Summon_Thunder_Magus_Lightning_Ward_Magnificent", tier: 0,
            selectedSkill: Skill("Summon_Thunder_Magus"));
        Assert.NotNull(result.MechanicNotes);
        Assert.Contains(result.MechanicNotes!, n => n.Text.Contains("闪电抗性上限", StringComparison.Ordinal));
        Assert.Contains(result.MechanicNotes!, n => n.Text.Contains("魔力封印补偿", StringComparison.Ordinal));
        Assert.DoesNotContain(result.ElementExtraContributions.SelectMany(l => l), c => c.Text.Contains("闪电抗性上限", StringComparison.Ordinal));
    }

    [Fact]
    public void ManaSealCalculator_AppliesTierSealCompensationLine()
    {
        // 辟雷（华贵）Tier 0：「被辅助技能 -50% 魔力封印补偿」→ 狂猛 50% 固定保留 ÷ (1 − 50%) = 100%
        var tiers = new Dictionary<string, int> { ["Summon_Thunder_Magus_Lightning_Ward_Magnificent"] = 0 };
        var passives = new[]
        {
            new PassiveSkillReservationInput(
                "Fearless", 20,
                new[] { ("Summon_Thunder_Magus_Lightning_Ward_Magnificent", 20) },
                0, tiers),
        };
        ManaSealResult result = ManaSealCalculator.Calculate(BuildAffixList.Empty, passives, maxMana: 1000, maxLife: 2000);
        Assert.Equal(1000.0, result.ReservedMana, 2);
        Assert.Equal(0.0, result.ReservedLife, 2);
        Assert.Contains(result.Contributions,
            c => c.CustomLabel == "魔力封印补偿" && Math.Abs(c.TotalValue - (-50)) < 1e-6
                && c.TierBadge.Contains("Tier 0", StringComparison.Ordinal));
    }

    [Fact]
    public void CalculatorComputation_AppliesSelectedTierEndToEnd()
    {
        Skill focusedSlash = Skill("Focused_Slash");
        Skill support = Skill("Focused_Slash_Duel_Magnificent");
        CalculatorComputationResult Compute(int tier)
            => CalculatorComputation.Compute(new CalculatorComputationInput(
                BuildAffixList.Empty, 95, 90, 100, 100, 100, focusedSlash.Id, 0, focusedSlash, 20,
                TestWeapon, SelectedSkillSupports: new[] { (support, 20) },
                NearbyEnemyCount: 1, SupportTiers: new Dictionary<string, int> { [support.Id] = tier }));

        CalculatorComputationResult tier0 = Compute(0);
        CalculatorComputationResult tier2 = Compute(2);
        Assert.NotNull(tier0.Dps);
        Assert.True(tier0.Dps!.TotalDps > tier2.Dps!.TotalDps,
            $"Tier 0 总 DPS（{tier0.Dps.TotalDps}）应高于 Tier 2（{tier2.Dps.TotalDps}）");
        Assert.Contains(tier0.Dps.ExtraContributions, c => c.Text.Contains("(75–85)%", StringComparison.Ordinal));
        Assert.Contains(tier2.Dps.ExtraContributions, c => c.Text.Contains("(55–60)%", StringComparison.Ordinal));
    }

    [Fact]
    public void DataTransfer_ExportsAndImportsSupportTier_OldSnapshotDefaultsToTier0()
    {
        var source = new BuildState();
        source.Skills.SetSkill(false, 0, "Focused_Slash");
        source.Skills.SetSupport(false, 0, 2, "Focused_Slash_Duel_Magnificent");
        source.Skills.SetSupportTier(false, 0, 2, 2);
        string json = BuildDataTransfer.Serialize(source, "0.1.0");

        var node = System.Text.Json.Nodes.JsonNode.Parse(json)!;
        Assert.Equal(2, node["skills"]!["rows"]![0]!["supports"]![2]!["tier"]!.GetValue<int>());

        var target = new BuildState();
        BuildDataTransfer.ImportJson(target, json);
        Assert.Equal("Focused_Slash_Duel_Magnificent", target.Skills.GetSupport(false, 0, 2));
        Assert.Equal(2, target.Skills.GetSupportTier(false, 0, 2));

        // 旧快照（无 tier 字段）导入后按默认 Tier 0
        var legacyNode = System.Text.Json.Nodes.JsonNode.Parse(json)!;
        legacyNode["skills"]!["rows"]![0]!["supports"]![2]!.AsObject().Remove("tier");
        var legacyTarget = new BuildState();
        BuildDataTransfer.ImportJson(legacyTarget, legacyNode.ToJsonString());
        Assert.Equal("Focused_Slash_Duel_Magnificent", legacyTarget.Skills.GetSupport(false, 0, 2));
        Assert.Equal(0, legacyTarget.Skills.GetSupportTier(false, 0, 2));
    }
}
