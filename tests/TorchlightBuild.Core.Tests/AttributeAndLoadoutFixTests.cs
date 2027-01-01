using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Divinities;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.PactSpirits;
using TorchlightBuild.Core.Prisms;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 2026-12-28 第二轮词条口径确认回归测试：
/// 主属性点转额外伤害（按技能主属性标签）、魔力封印/异常伤害/穿透弹射不加击中 DPS、烈焰充能火伤对纯物理验证、
/// 聚能祝福默认最大层数与多条层数上限、辅助增伤精确倍率、宠物（契灵）词条去重计入与 JSON 持久化（含神格棋盘、宿命与棱镜）。
/// </summary>
public sealed class AttributeAndLoadoutFixTests
{
    private static Skill Skill(string id) => SkillDatabase.Default.Find(id)!;

    private static readonly AttackWeaponSnapshot TestWeapon = new(
        "测试武器", new[] { "100 - 100 物理伤害", "1.5 攻击速度", "500 暴击值" }, Array.Empty<WeaponAffixText>());

    private static BuildAffixList ListOf(params string[] texts)
    {
        var lines = texts.Select(t => new BuildAffixLine("前缀 1", "T1", "测试", t, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("装备", "武器1", "测试物品", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static CalculatorComputationResult Compute(
        BuildAffixList list,
        Skill skill,
        double strength = 100,
        double intelligence = 100,
        double dexterity = 100,
        IReadOnlyList<(Skill Support, int Level)>? supports = null,
        BlessingSnapshot? blessings = null,
        bool hasActiveCurseSkill = false)
        => CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, strength, intelligence, dexterity, skill.Id, 0, skill, 20, TestWeapon,
            Blessings: blessings, SkillHitMode: SkillHitMode.OneProjectile,
            SelectedSkillSupports: supports, HasActiveCurseSkill: hasActiveCurseSkill));

    // ==================== 1. 主属性点转额外伤害 ====================

    [Fact]
    public void MainAttributePoints_ConvertToExtraDamageFactor_InDps()
    {
        Skill chromatic = Skill("Chromatic_Shot"); // 标签含 力量 / 敏捷 / 智慧

        double dpsZero = Compute(BuildAffixList.Empty, chromatic, 0, 0, 0).Dps!.TotalDps;
        // 50 力 + 100 智 + 50 敏 = 200 点主属性 → 额外 +100% 伤害 → ×2.0
        CalculatorComputationResult boosted = Compute(BuildAffixList.Empty, chromatic, 50, 100, 50);
        double dpsBoosted = boosted.Dps!.TotalDps;

        Assert.Equal(2.0, dpsBoosted / dpsZero, 6);
        Assert.Contains(boosted.Dps!.ExtraContributions, c => c.ItemTitle == "主属性点转化" && Math.Abs(c.Value - 100.0) < 1e-6);
        Assert.Contains("主属性额外伤害", boosted.Dps.FormulaHint);

        // 词缀 +100 智慧计入属性行最终值后再转化：主属性点 200 → 300 → 因子 ×2.5
        double dpsWithAffix = Compute(ListOf("+100 智慧"), chromatic, 50, 100, 50).Dps!.TotalDps;
        Assert.Equal(2.5, dpsWithAffix / dpsZero, 6);
    }

    [Fact]
    public void AttributePoints_OnlyCountedForSkillMainAttributeTags()
    {
        // 灰烬之锤只有「力量」主属性标签（无智慧/敏捷）：只加智慧和敏捷不应改变其 DPS
        // （位移技能如跃击不计算 DPS，见 SkillCalcModeRulesTests.MovementSkills_AreDetected_AndDoNotComputeDps）
        Skill hammer = Skill("Hammer_of_Ash");
        double baseDps = Compute(BuildAffixList.Empty, hammer, 100, 50, 50).Dps!.TotalDps;
        double otherAttrDps = Compute(BuildAffixList.Empty, hammer, 100, 999, 888).Dps!.TotalDps;
        double strDps = Compute(BuildAffixList.Empty, hammer, 150, 50, 50).Dps!.TotalDps;

        Assert.True(baseDps > 0);
        Assert.Equal(baseDps, otherAttrDps, 4);
        Assert.Equal(baseDps * 1.75 / 1.5, strDps, 4);
    }

    // ==================== 2~5. 魔力封印 / 异常伤害 / 穿透弹射 / 烈焰充能验证 ====================

    [Fact]
    public void ManaSealCompensation_And_AilmentDamage_DoNotAffectHitDps()
    {
        Skill chromatic = Skill("Chromatic_Shot");
        double baseDps = Compute(BuildAffixList.Empty, chromatic).Dps!.TotalDps;
        CalculatorComputationResult r = Compute(ListOf("+20% 魔力封印补偿", "投射物和射线技能额外 +36% 异常伤害"), chromatic);

        Assert.Equal(baseDps, r.Dps!.TotalDps, 4);
        Assert.True(r.StatResults[CalcAffixStatRow.ManaSealCompensation].ResultValue > 0, "魔力封印补偿只做面板显示，应正常汇总显示");
    }

    [Fact]
    public void PenetrationAndBounce_AreDisplayOnly_NotAddedToSingleTargetDps()
    {
        Skill chromatic = Skill("Chromatic_Shot");
        double baseDps = Compute(BuildAffixList.Empty, chromatic).Dps!.TotalDps;
        CalculatorComputationResult r = Compute(ListOf("+3 弹射次数", "+2 直射投射物穿透次数"), chromatic);

        Assert.Equal(baseDps, r.Dps!.TotalDps, 4);
        Assert.Equal(3.0, r.StatResults[CalcAffixStatRow.ProjectileBounce].ResultValue, 6);
        Assert.Equal(2.0, r.StatResults[CalcAffixStatRow.ProjectilePenetration].ResultValue, 6);
    }

    [Fact]
    public void FlameAuraFireExtra_DoesNotBoostPurePhysicalChromaticShot_ButBoostsFireSpell()
    {
        Skill chromatic = Skill("Chromatic_Shot");
        BuildAffixList fireExtra = ListOf("额外 +50% 火焰伤害");

        // 五彩魔矢造成纯法术物理伤害且无物理转火：火焰额外伤害面板生效但 DPS 不变（正常机制）
        CalculatorComputationResult phys = Compute(fireExtra, chromatic);
        Assert.Equal(Compute(BuildAffixList.Empty, chromatic).Dps!.TotalDps, phys.Dps!.TotalDps, 4);

        // 火焰法术（裂变火球）正常吃到火焰额外伤害
        Skill fireSpell = Skill("Split_Firebolt");
        Assert.True(Compute(fireExtra, fireSpell).Dps!.TotalDps > Compute(BuildAffixList.Empty, fireSpell).Dps!.TotalDps * 1.4);
    }

    // ==================== 6. 聚能祝福默认最大层数与多条上限 ====================

    [Fact]
    public void FocusBlessing_DefaultsToEffectiveMaxStacks_AndCountsThreeCapAffixes()
    {
        BuildAffixList list = ListOf("+1 聚能祝福层数上限", "+1 聚能祝福层数上限", "+1 聚能祝福层数上限");
        BlessingCaps caps = BlessingSegmentEvaluator.ComputeCaps(list);
        Assert.Equal(7, caps.Focus); // 基础 4 + 3 条上限

        // 快照中即使写的是 2 层，计算时也按最大层数 7 层（7 × 5% = 35% 额外伤害）
        var snapshot = new BlessingSnapshot(IsFocusEnabled: true, FocusStacks: 2, IsTenacityEnabled: false, TenacityStacks: 0, IsAgilityEnabled: false, AgilityStacks: 0);
        CalculatorComputationResult r = Compute(list, Skill("Chromatic_Shot"), blessings: snapshot);
        Assert.Equal(35.0, r.StatResults[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 4);
    }

    [Fact]
    public void AllBlessingCapAffix_AddsCapToEachBlessing()
    {
        BlessingCaps caps = BlessingSegmentEvaluator.ComputeCaps(ListOf("+1 所有祝福层数上限"));
        Assert.Equal(5, caps.Focus);
        Assert.Equal(5, caps.Tenacity);
        Assert.Equal(5, caps.Agility);
    }

    // ==================== 7. 辅助技能对被辅助技能的增伤精确验证 ====================

    [Fact]
    public void MainSkillSupports_ApplyIndependentExtraMultipliers_AndCurseGate()
    {
        Skill chromatic = Skill("Chromatic_Shot");
        var supports = new (string Id, int Lv)[]
        {
            ("Spell_Concentration", 20), ("Multiple_Projectiles", 20), ("Grudge", 20),
            ("Manifold_Entanglement", 20), ("Spell_Tangle", 20),
        }.Select(x => (Skill(x.Id), x.Lv)).ToList();

        // 无诅咒来源时幽怨（对被诅咒额外 17%）不计入：1.3 × 1.15 × 1.2 × 1.25 = 2.2425
        double dpsNoSupport = Compute(BuildAffixList.Empty, chromatic).Dps!.TotalDps;
        double dpsNoCurse = Compute(BuildAffixList.Empty, chromatic, supports: supports, hasActiveCurseSkill: false).Dps!.TotalDps;
        Assert.Equal(2.2425, dpsNoCurse / dpsNoSupport, 6);

        // 有诅咒来源（携带胆怯等诅咒技能）时 5 个辅助全部生效：再 ×1.17 = 2.623725
        double dpsCurse = Compute(BuildAffixList.Empty, chromatic, supports: supports, hasActiveCurseSkill: true).Dps!.TotalDps;
        Assert.Equal(2.623725, dpsCurse / dpsNoSupport, 5);

        // 辅助投射物数量并入投射物数量行
        SupportDamageResult sd = SupportDamageResolver.Resolve(supports, chromatic, hasCurseSource: true, isNearEnemy: true);
        Assert.Equal(2.0, sd.ProjectileCountBonus, 6);
    }

    // ==================== 8. 宠物（契灵）词条计入计算与导入导出 ====================

    private static PactSpiritDefinition TestPet()
        => PactSpiritDatabase.Default.All.First(p => p.Name.Contains("闲游小鼬-浅海"));

    private static double ComputeStateMainDps(BuildState state)
    {
        Skill skill = Skill("Focused_Slash"); // 专注斩：攻击/物理，力量敏捷主属性
        BuildAffixList list = BuildAffixListBuilder.Build(state);
        (AttackWeaponSnapshot? mainW, AttackWeaponSnapshot? offW) = AttackWeaponSnapshot.CaptureDualWield(state.Equipment);
        int row = 0;
        var input = new CalculatorComputationInput(
            list, state.Level, state.EnemyLevel, state.Strength, state.Intelligence, state.Dexterity,
            skill.Id, row, skill, 20, mainW ?? TestWeapon,
            BlessingSnapshot.Capture(state), state.MonsterArmor, state.MonsterResistancePercent,
            SkillHitMode.OneProjectile, OffhandWeapon: offW, IsNearEnemyCombat: state.IsNearEnemyCombat);
        return CalculatorComputation.Compute(input).Dps!.TotalDps;
    }

    [Fact]
    public void PactSpiritAffixes_EnterAffixListOnceWithoutDuplication_AndBoostDps()
    {
        var state = new BuildState();
        double baseDps = ComputeStateMainDps(state);

        PactSpiritDefinition pet = TestPet();
        state.PactSpiritLoadout.SetBattle(0, pet);
        BuildAffixList list = BuildAffixListBuilder.Build(state);
        BuildAffixGroup petGroup = list.Groups.First(g => g.SourceTab == "契灵");

        // 默认 6 级：外环按等级取累计属性，只出现 1 次 +7%，不再叠加低等级 +5%，同时包含 6 级的额外奖励 +4%
        Assert.Equal(1, petGroup.Lines.Count(l => l.Text.Contains("额外 +7% 伤害")));
        Assert.DoesNotContain(petGroup.Lines, l => l.Text.Contains("额外 +5% 伤害"));
        Assert.Contains(petGroup.Lines, l => l.Text.Contains("额外 +4% 伤害"));
        Assert.DoesNotContain(petGroup.Lines, l => l.Text == pet.Overview);

        double petDps = ComputeStateMainDps(state);
        Assert.True(petDps > baseDps * 1.2, $"宠物词条应显著提升攻击 DPS：base={baseDps}, pet={petDps}");

        // 切换为 1 级：回到基础外环 +5%（仍只 1 次）且不带 6 级额外奖励
        state.PactSpiritLoadout.BattleSlots[0].Level = 1;
        BuildAffixGroup baseGroup = BuildAffixListBuilder.Build(state).Groups.First(g => g.SourceTab == "契灵");
        Assert.Equal(1, baseGroup.Lines.Count(l => l.Text.Contains("额外 +5% 伤害")));
        Assert.DoesNotContain(baseGroup.Lines, l => l.Text.Contains("额外 +7% 伤害"));
        Assert.DoesNotContain(baseGroup.Lines, l => l.Text.Contains("额外 +4% 伤害"));
    }

    [Fact]
    public void PactSpiritAndDestiny_RoundTripThroughJson_PreservesAffixesAndDps()
    {
        var state = new BuildState();
        PactSpiritDefinition pet = TestPet();
        state.PactSpiritLoadout.SetBattle(0, pet);
        state.PactSpiritLoadout.BattleSlots[0].Level = 3;

        int innerNodeIndex = pet.GainNodes.First(n => n.IsInnerNode).Index;
        DestinyDefinition small = DestinyDatabase.Default.Small.First();
        Assert.True(state.PactSpiritLoadout.InstallNodeDestiny(0, innerNodeIndex, small, out _));

        DestinyDefinition undetermined = DestinyDatabase.Default.Undetermined.First();
        Assert.True(state.PactSpiritLoadout.InstallUndeterminedFate(0, undetermined, out _));
        DestinyDefinition extraSmall = DestinyDatabase.Default.Small.Skip(1).First();
        Assert.True(state.PactSpiritLoadout.InstallExtraDestiny(0, 0, extraSmall, out _));

        double expectedDps = ComputeStateMainDps(state);
        string json = BuildDataTransfer.Serialize(state);

        var restored = new BuildState();
        BuildDataTransfer.ImportJson(restored, json);

        PactSpiritSlot slot = restored.PactSpiritLoadout.BattleSlots[0];
        Assert.Equal(pet.Id, slot.PactSpirit?.Id);
        Assert.Equal(3, slot.Level);
        Assert.Equal(small.Id, slot.GetNodeDestiny(innerNodeIndex)?.Id);
        Assert.Equal(undetermined.Id, slot.UndeterminedFate?.Id);
        Assert.Equal(extraSmall.Id, slot.ExtraFateSlots[0]?.Id);
        Assert.Contains(BuildAffixListBuilder.Build(restored).Groups, g => g.SourceTab == "宿命");
        Assert.Equal(expectedDps, ComputeStateMainDps(restored), 4);
    }

    [Fact]
    public void ThreeFocusCapSlates_SurviveJsonRoundTrip_AndDivinityAndPrismRestore()
    {
        var db = DivinitySlateDatabase.Default;
        DivinitySlateTalentDefinition focusTalent = db.NonLegendaryTalents.First(t => t.Text == "+1 聚能祝福层数上限");
        DivinitySlateTypeDefinition nlt = db.NonLegendaryTypes.First(t => t.Shapes.Count > 0);
        DivinitySlateShape shape = db.Shapes.First(s => s.Id == nlt.Shapes[0].ShapeId);

        var state = new BuildState();
        foreach ((int r, int c) in new[] { (2, 0), (2, 3), (0, 2) })
        {
            var req = new DivinitySlatePlacementRequest
            {
                Kind = DivinitySlateKind.NonLegendary,
                SlateId = nlt.Id,
                DisplayName = nlt.Name,
                Icon = nlt.Icon,
                Shape = shape,
                EffectLines = new List<string> { "测试石板" },
                CategoryId = nlt.Id,
            };
            Assert.True(state.DivinitySlates.Board.TryPlace(req, r, c, out DivinityPlacedSlate? placed, out _), $"放置失败 {r},{c}");
            state.DivinitySlates.SetSelection(placed!.InstanceId, 0, DivinityAffixReference.ForTalent(focusTalent));
        }

        Assert.Equal(7, BlessingSegmentEvaluator.ComputeCaps(BuildAffixListBuilder.Build(state)).Focus);

        // 同时放入一枚异度棱镜并安装到校准位置
        PrismDefinition prismDef = PrismDatabase.Default.EtherealPrisms.First();
        state.Prisms.Select(false, prismDef);
        PrismAffixDefinition rangeAffix = PrismDatabase.Default.RangeAffixes.First();
        state.Prisms.SetAffix(false, PrismAffixSlot.Range, rangeAffix);
        Assert.True(state.Prisms.Install(false, 1, "n-test-prism", 1, 1));

        string json = BuildDataTransfer.Serialize(state);
        var restored = new BuildState();
        BuildDataTransfer.ImportJson(restored, json);

        Assert.Equal(3, restored.DivinitySlates.Board.PlacementCount);
        Assert.Equal(7, BlessingSegmentEvaluator.ComputeCaps(BuildAffixListBuilder.Build(restored)).Focus);

        PrismInstance? restoredPrism = restored.Prisms.Get(false);
        Assert.NotNull(restoredPrism);
        Assert.Equal(prismDef.Id, restoredPrism!.Definition.Id);
        Assert.Equal(rangeAffix.Id, restoredPrism.AffixSlots[(int)PrismAffixSlot.Range]?.Id);
        Assert.Equal(1, restoredPrism.BoardSlotNumber);
        Assert.Equal("n-test-prism", restoredPrism.NodeId);
    }
}
