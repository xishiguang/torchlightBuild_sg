using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Equipment;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 2027-01-01 新状态（入定 / 王权 / 樊笼）与新增词缀、未实现清单同义统一逻辑的回归测试。
/// </summary>
public sealed class NewStateAndAffixTests
{
    private static Skill Skill(string id) => SkillDatabase.Default.Find(id)!;

    private static BuildAffixList ListOf(params string[] texts)
    {
        BuildAffixLine[] lines = texts
            .Select(t => new BuildAffixLine("词缀", "T1", "测试词缀", t, IsEmpty: false))
            .ToArray();
        var group = new BuildAffixGroup("装备", "武器1", "测试装备", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static CalculatorComputationResult Compute(
        BuildAffixList list, Skill skill, StatusConfig? statuses = null,
        LayerStateSnapshot? layerStates = null, DamageCalcMode calcMode = DamageCalcMode.Hit,
        double sealedMana = 0, double sealedLife = 0, bool isMoving = false, bool isStationary = false)
        => CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, skill.Id, 0, skill, 20, null,
            Statuses: statuses, CalcMode: calcMode, SealedMana: sealedMana, SealedLife: sealedLife,
            LayerStates: layerStates, IsMoving: isMoving, IsStationary: isStationary));

    // ==================== 1. 新状态：入定 / 王权 / 樊笼 ====================

    [Fact]
    public void LayerStates_DefaultSnapshot_AndFactorFormulas_MatchSpecification()
    {
        LayerStateSnapshot d = LayerStateSnapshot.Default;
        Assert.Equal(5, d.MeditationEffectiveStacks);
        Assert.Equal(10, d.SovereigntyEffectiveStacks);
        Assert.Equal(4, d.CageEffectiveStacks);

        Assert.Equal(50, d.MeditationMultistrikeIncrementPercent, 6);
        Assert.Equal(0.75, d.MeditationTakenFactor, 6);
        Assert.Equal(0.90, d.SovereigntyTakenFactor, 6);
        Assert.Equal(1.10, d.SovereigntyChannelDamageFactor(true), 6);
        Assert.Equal(1.0, d.SovereigntyChannelDamageFactor(false), 6);
        Assert.Equal(Math.Pow(1.14, 4), d.CageColdExtraFactor, 6); // 叠乘
        Assert.Equal(Math.Pow(0.93, 4), d.CageDotTakenFactor, 6);  // 叠乘

        // 关闭勾选或超出上限时按有效层数折算
        var disabled = new LayerStateSnapshot(MeditationEnabled: false, MeditationStacks: 5);
        Assert.Equal(0, disabled.MeditationEffectiveStacks);
        Assert.Equal(1.0, disabled.MeditationTakenFactor, 6);
        var overCap = new LayerStateSnapshot(MeditationStacks: 99, CageStacks: 99);
        Assert.Equal(LayerStateSnapshot.MeditationCap, overCap.MeditationEffectiveStacks);
        Assert.Equal(LayerStateSnapshot.CageCap, overCap.CageEffectiveStacks);
        Assert.Equal(1.0, LayerStateSnapshot.None.CageColdExtraFactor, 6);
        Assert.Equal(1.0, LayerStateSnapshot.None.CageDotTakenFactor, 6);

        Assert.True(LayerStateSnapshot.IsChanneledSkill(Skill("Path_of_Flames")));
        Assert.False(LayerStateSnapshot.IsChanneledSkill(Skill("Ring_of_Ice")));
    }

    [Fact]
    public void LayerStates_Integration_SovereigntyOnlyChanneled_CageOnlyCold_AndTakenReduction()
    {
        Skill channeledFire = Skill("Path_of_Flames"); // 法术 / 火焰 / 引导（非冰冷）
        Skill coldSpell = Skill("Ring_of_Ice");        // 法术 / 冰冷（非引导）
        BuildAffixList empty = ListOf();

        CalculatorComputationResult fireNone = Compute(empty, channeledFire, layerStates: LayerStateSnapshot.None);
        CalculatorComputationResult fireFull = Compute(empty, channeledFire, layerStates: LayerStateSnapshot.Default);
        // 引导火焰技能：仅王权 +10% 引导技能伤害生效，樊笼只作用于冰冷
        Assert.Equal(fireNone.Dps!.TotalDps * 1.10, fireFull.Dps!.TotalDps, 2);

        CalculatorComputationResult coldNone = Compute(empty, coldSpell, layerStates: LayerStateSnapshot.None);
        CalculatorComputationResult coldFull = Compute(empty, coldSpell, layerStates: LayerStateSnapshot.Default);
        // 非引导冰冷技能：仅樊笼 ×1.14^4 生效，王权不作用于非引导技能
        Assert.Equal(coldNone.Dps!.TotalDps * Math.Pow(1.14, 4), coldFull.Dps!.TotalDps, 2);

        // 承伤：入定 -25%、王权 -10%（加算后并入通用承伤乘区），樊笼持续伤害 ×0.93^4
        Assert.True(fireFull.SurvivalValue.AverageDamageTakenFactor < fireNone.SurvivalValue.AverageDamageTakenFactor);
        Assert.Contains(fireFull.SurvivalValue.ReductionContributions, c => c.ItemTitle == "入定");
        Assert.Contains(fireFull.SurvivalValue.ReductionContributions, c => c.ItemTitle == "王权");
        Assert.Contains(fireFull.SurvivalValue.ReductionContributions, c => c.ItemTitle == "樊笼");
        Assert.DoesNotContain(fireNone.SurvivalValue.ReductionContributions, c => c.ItemTitle == "入定");
    }

    // ==================== 2. 新增词缀 ====================

    [Fact]
    public void CurseLevelAffixes_ConvertFromCurseSkillText()
    {
        double scorch20 = LegendaryAffixResolver.ResolveCurseTakenPercent("Scorch", 20);
        Assert.True(scorch20 > 0);
        LegendaryAffixResolver.CurseAffixTaken scorch = LegendaryAffixResolver.ResolveCurseTaken(ListOf("你受到 20 级炽热诅咒"));
        Assert.True(scorch.IsSelfScorch);
        Assert.Equal(scorch20, scorch.FireTakenPercent, 6);
        Assert.Equal(0, scorch.ColdTakenPercent, 6);

        LegendaryAffixResolver.CurseAffixTaken biting = LegendaryAffixResolver.ResolveCurseTaken(ListOf("周围 10 米内敌人受到 20 级蚀骨之寒诅咒"));
        Assert.Equal(LegendaryAffixResolver.ResolveCurseTakenPercent("Biting_Cold", 20), biting.ColdTakenPercent, 6);

        LegendaryAffixResolver.CurseAffixTaken timid = LegendaryAffixResolver.ResolveCurseTaken(ListOf("哨卫周围 8 米的敌人受到 40 级胆怯诅咒"));
        Assert.Equal(LegendaryAffixResolver.ResolveCurseTakenPercent("Timid", 21), timid.HitTakenPercent, 6); // 等级夹到 21

        // 诅咒源判定：词缀自带范围诅咒视为敌人已被诅咒
        Assert.True(CurseDamageResolver.ResolveHasCurseSource(ListOf("周围 10 米内敌人受到 20 级蚀骨之寒诅咒")));
        Assert.True(CurseDamageResolver.ResolveHasCurseSource(ListOf("哨卫周围 8 米的敌人受到 40 级胆怯诅咒")));
    }

    [Fact]
    public void WarcryAffix_AppliesToSlashSkillsOnly_AndConvertedFromSkillText()
    {
        BuildAffixList list = ListOf("击中敌人时，触发 20 级狂猛战吼，间隔 8 秒");
        LegendaryAffixResolver.WarcryExtra warcry = LegendaryAffixResolver.ResolveWarcry(list);
        Assert.True(warcry.HitExtraPercent > 0);
        Assert.Equal(warcry.HitExtraPercent, warcry.AilmentExtraPercent, 6);

        Skill slash = Skill("Flame_Slash");        // 挥斩
        Skill nonSlash = Skill("Fire_Burst");      // 非挥斩
        AffixStatCalculator.ExtraDamageFilterResult slashExtra =
            AffixStatCalculator.ComputeExtraDamageByElement(list, slash);
        var warcryContribs = slashExtra.AllContributions.Where(c => c.CustomLabel == "狂猛战吼").ToList();
        Assert.NotEmpty(warcryContribs);
        Assert.Equal(warcry.HitExtraPercent, warcryContribs[0].TotalValue, 6);

        AffixStatCalculator.ExtraDamageFilterResult nonSlashExtra =
            AffixStatCalculator.ComputeExtraDamageByElement(list, nonSlash);
        Assert.DoesNotContain(nonSlashExtra.AllContributions, c => c.CustomLabel == "狂猛战吼");
    }

    [Fact]
    public void ChargedFlamesAffix_AddsExtraFireDamageFromSkillText()
    {
        BuildAffixList list = ListOf("你拥有 30 级烈焰充能");
        double pct = LegendaryAffixResolver.ResolveChargedFlamesExtraFirePercent(list);
        Assert.True(pct > 0);

        Skill fire = Skill("Fire_Burst");
        CalculatorComputationResult with = Compute(list, fire);
        CalculatorComputationResult without = Compute(ListOf(), fire);
        Assert.True(with.Dps!.TotalDps > without.Dps!.TotalDps * (1 + pct / 100.0) * 0.99);
    }

    [Fact]
    public void FireInfiltrationAffix_ReducesAllResistancesBy30_WhenMonsterIgnited()
    {
        Skill fire = Skill("Fire_Burst");
        BuildAffixList list = ListOf("击中时，施加火焰渗透");
        var ignited = new StatusConfig(MonsterIgnited: true);
        MonsterMitigationResult with = Compute(list, fire, statuses: ignited).MonsterMitigation!;
        MonsterMitigationResult without = Compute(ListOf(), fire, statuses: ignited).MonsterMitigation!;
        foreach (int idx in new[] { BasicFlatElements.Fire, BasicFlatElements.Cold, BasicFlatElements.Lightning, BasicFlatElements.Erosion })
        {
            Assert.Equal(without.EffectiveResistancePercents[idx] - 30.0, with.EffectiveResistancePercents[idx], 6);
        }

        // 未被点燃时不生效
        MonsterMitigationResult notIgnited = Compute(list, fire).MonsterMitigation!;
        MonsterMitigationResult baselineNotIgnited = Compute(ListOf(), fire).MonsterMitigation!;
        Assert.Equal(baselineNotIgnited.EffectiveResistancePercents[BasicFlatElements.Fire], notIgnited.EffectiveResistancePercents[BasicFlatElements.Fire], 6);
    }

    [Fact]
    public void ConstructSummon_EliminationAffix_ConvertsToIndependentExtraFactor()
    {
        Skill construct = Skill("Summon_Machine_Guard");
        SummonCalculationResult baseline = SummonDamageCalculator.Calculate(ListOf(), construct, 20, 100, 100, 100)!;
        SummonCalculationResult with = SummonDamageCalculator.Calculate(
            ListOf("智械召唤物造成伤害时，淘汰生命值低于 20% 的敌人"), construct, 20, 100, 100, 100)!;
        Assert.Equal(baseline.ExtraDamageFactor * 1.25, with.ExtraDamageFactor, 6); // 100/(100-20) = 1.25
        Assert.Contains(with.Rows[CalcAffixStatRow.SummonExtraDamageBonus].Contributions, c => c.CustomLabel == "智械淘汰");
    }

    [Fact]
    public void BootsAndElixir_SharedPhrase_AppliesToPlayerAndSummon()
    {
        const string text = "如果装备了鞋子，额外 +30% 伤害和召唤物伤害";
        var bootsLines = new[] { new BuildAffixLine("词缀", "T1", "测试词缀", text, IsEmpty: false) };
        var bootsGroup = new BuildAffixGroup("装备", "鞋子", "测试鞋子", string.Empty, "#FFFFFF", bootsLines) { Category = EquipmentCategory.Boots };
        var bootsList = new BuildAffixList(new[] { bootsGroup }, Array.Empty<BuildAffixTab>(), 1, 1, 0);
        Assert.True(LegendaryAffixResolver.HasEquippedBoots(bootsList));
        Assert.Equal(30, LegendaryAffixResolver.ResolveBootsDamageExtraPercent(bootsList), 6);
        Assert.Equal(0, LegendaryAffixResolver.ResolveBootsDamageExtraPercent(ListOf(text)), 6); // 未装备鞋子不生效

        Skill construct = Skill("Summon_Machine_Guard");
        SummonCalculationResult baseSummon = SummonDamageCalculator.Calculate(ListOf(), construct, 20, 100, 100, 100)!;
        SummonCalculationResult withBootsSummon = SummonDamageCalculator.Calculate(ListOf(text), construct, 20, 100, 100, 100, hasBoots: true)!;
        Assert.Equal(baseSummon.ExtraDamageFactor * 1.30, withBootsSummon.ExtraDamageFactor, 6);

        // 灵药技能持续期间，额外 N% 伤害和召唤物伤害：角色侧与召唤物侧均计入（同「伤害和召唤物伤害」共享短语）
        const string elixir = "灵药技能持续期间，额外 +(27-32)% 伤害和召唤物伤害";
        Assert.Equal(32, LegendaryAffixResolver.ResolveElixirDamageAndSummonExtraPercent(ListOf(elixir)), 6);
        Skill fire = Skill("Fire_Burst");
        CalculatorComputationResult withElixir = Compute(ListOf(elixir), fire);
        CalculatorComputationResult withoutElixir = Compute(ListOf(), fire);
        Assert.Equal(1.0, withoutElixir.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);
        Assert.Equal(1.32, withElixir.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);
        var elixirContrib = withElixir.StatResults[CalcAffixStatRow.ExtraDamageBonus].Contributions.Where(c => c.CustomLabel == "灵药技能").ToList();
        Assert.NotEmpty(elixirContrib);
        Assert.Equal(32, elixirContrib.Sum(c => c.TotalValue), 6);

        SummonCalculationResult withElixirSummon = SummonDamageCalculator.Calculate(ListOf(elixir), construct, 20, 100, 100, 100)!;
        Assert.Equal(baseSummon.ExtraDamageFactor * 1.32, withElixirSummon.ExtraDamageFactor, 6);
    }

    [Fact]
    public void GroundSkillDuration_AddsToSkillEffectDuration_AndAllyMoveSpeed_CountsForSelf()
    {
        var state = new BuildState();
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> rows =
            AffixStatCalculator.Calculate(state, ListOf("+(30-50)% 地面技能持续时间"), null, 0);
        Assert.Equal(50, rows[CalcAffixStatRow.SkillEffectDuration].PercentTotal, 6);

        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> moveRows =
            AffixStatCalculator.Calculate(state, ListOf("+(45-50)% 你和周围友军移动速度"), null, 0);
        Assert.Equal(50, moveRows[CalcAffixStatRow.MoveSpeed].PercentTotal, 6);
    }

    [Fact]
    public void EvasionThresholdCritValue_AddsFlatCritValueToBothCritRows()
    {
        BuildAffixList list = ListOf("+120000 闪避值", "至少拥有 100000 点闪避值时，暴击值增加 700");
        CalculatorComputationResult with = Compute(list, Skill("Fire_Burst"));
        CalculatorComputationResult without = Compute(ListOf("+120000 闪避值"), Skill("Fire_Burst"));
        Assert.True(with.StatResults[CalcAffixStatRow.SpellCritChance].FlatTotal >= 700 - 1e-6);
        Assert.True(with.StatResults[CalcAffixStatRow.AttackCritChance].FlatTotal >= 700 - 1e-6);
        Assert.Equal(700, with.StatResults[CalcAffixStatRow.SpellCritChance].FlatTotal - without.StatResults[CalcAffixStatRow.SpellCritChance].FlatTotal, 6);

        // 闪避值不达标时不生效
        CalculatorComputationResult low = Compute(ListOf("至少拥有 100000 点闪避值时，暴击值增加 700"), Skill("Fire_Burst"));
        Assert.Equal(0, low.StatResults[CalcAffixStatRow.SpellCritChance].FlatTotal, 6);
    }

    [Fact]
    public void BarrierAbsenceArmor_AppliesOnlyWithoutBarrier()
    {
        BuildAffixList list = ListOf("未拥有屏障时，额外 +40% 护甲");
        CalculatorComputationResult noBarrier = Compute(list, Skill("Fire_Burst"), statuses: new StatusConfig(CharacterBarrier: false));
        CalculatorComputationResult barrier = Compute(list, Skill("Fire_Burst"), statuses: new StatusConfig(CharacterBarrier: true));
        Assert.Equal(noBarrier.StatResults[CalcAffixStatRow.Armor].ExtraFactor, barrier.StatResults[CalcAffixStatRow.Armor].ExtraFactor * 1.40, 6);
    }

    [Fact]
    public void SpellBurstChargeConversion_AddsExtraHitDamageByChargeSpeed()
    {
        BuildAffixList list = ListOf(
            "+200% 法术迸发充能速度", "+2 法术迸发上限",
            "每 +10% 法术迸发充能速度，法术迸发释放的技能额外 +5% 击中伤害，最多 +60%");
        SpellBurstCalculator.SpellBurstResult burst = SpellBurstCalculator.Resolve(list, triggersPerSecond: 5);
        Assert.Equal(200, burst.ChargeSpeedPercent, 6);
        Assert.Equal(60, burst.ExtraDamagePercent, 6); // min(floor(200/10)*5, 60) = 60
        Assert.Equal(1.60, burst.ExtraFactor, 6);
    }

    [Fact]
    public void ProjectileSpeedAndRangeConversions_UnifyWithGale()
    {
        // 技能范围 → 投射物速度（40% 范围 × 25% = 10% 投射物速度），狂风按 60% 转额外投射物伤害
        BuildAffixList list = ListOf(
            "+40% 技能范围",
            "技能范围的增加和减少的 25% 同样作用于投射物速度",
            "对投射物速度加成的 60% 同样作用于对投射物伤害的额外加成");
        double galeSpeedPct = AffixStatCalculator.CalculateGaleProjectileSpeedPercent(list, null, null, 40);
        Assert.Equal(10, galeSpeedPct, 6);

        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> rows = AffixStatCalculator.Calculate(new BuildState(), list, null, 0);
        Assert.Equal(10, rows[CalcAffixStatRow.ProjectileSpeed].PercentTotal, 6);

        // 投射物速度加成 → 普通伤害（取值口径与狂风一致，但加的是普通增伤而非额外乘区）
        Skill proj = Skill("Chromatic_Shot");
        BuildAffixList speedToDamage = ListOf("+100% 投射物速度", "对于投射物速度的加成的 50% 同样作用于投射物伤害");
        CalculatorComputationResult with = Compute(speedToDamage, proj);
        CalculatorComputationResult without = Compute(ListOf("+100% 投射物速度"), proj);
        Assert.Equal(50, with.Dps!.GenericIncreasePercent - without.Dps!.GenericIncreasePercent, 4);
        Assert.Contains(with.Dps.GenericContributions, c => c.CustomLabel == "投射物速度转普通伤害");
    }

    [Fact]
    public void AttributeThresholdAddedFlatDamage_IsEnforced_ForBothSpellAndGenericScopes()
    {
        Skill fire = Skill("Fire_Burst");
        BuildAffixList generic = ListOf("至少有 600 点智慧时，附加 100 - 100 点冰冷伤害", "+600 智慧");
        BuildAffixList spell = ListOf("至少有 800 点智慧时，法术附加 200 - 200 点冰冷伤害", "+900 智慧");
        BuildAffixList lowGeneric = ListOf("至少有 600 点智慧时，附加 100 - 100 点冰冷伤害");
        BuildAffixList lowSpell = ListOf("至少有 800 点智慧时，法术附加 200 - 200 点冰冷伤害");

        Assert.Equal(100, Compute(generic, fire).BasicFlatDamage.Elements[BasicFlatElements.Cold].AddedFlatMean, 6);
        Assert.Equal(200, Compute(spell, fire).BasicFlatDamage.Elements[BasicFlatElements.Cold].AddedFlatMean, 6);
        Assert.Equal(0, Compute(lowGeneric, fire).BasicFlatDamage.Elements[BasicFlatElements.Cold].AddedFlatMean, 6);
        Assert.Equal(0, Compute(lowSpell, fire).BasicFlatDamage.Elements[BasicFlatElements.Cold].AddedFlatMean, 6);
    }

    [Fact]
    public void CritValueAndCritDamagePhrase_AppliesToBothRows()
    {
        Skill fire = Skill("Fire_Burst");
        CalculatorComputationResult r = Compute(ListOf("+(50-60)% 暴击值和暴击伤害"), fire);
        Assert.Equal(60, r.StatResults[CalcAffixStatRow.SpellCritChance].PercentTotal, 6);
        Assert.Equal(150 + 60, r.StatResults[CalcAffixStatRow.SpellCritDamage].ResultValue, 6);

        // 与「每 N% 攻击格挡，+X% 暴击值和暴击伤害」共存时不重复计入（仅按格挡换算 floor(30/5)×6 = 36% 计一次）
        CalculatorComputationResult block = Compute(ListOf("每 5% 攻击格挡，+6% 暴击值和暴击伤害", "+30% 攻击格挡率"), fire);
        Assert.Equal(36, block.StatResults[CalcAffixStatRow.SpellCritChance].PercentTotal, 6);
        Assert.Equal(150 + 36, block.StatResults[CalcAffixStatRow.SpellCritDamage].ResultValue, 6);
    }

    [Fact]
    public void SealedPoolShield_ParsesFromAffixText_ForLegendaryBarrierAffix()
    {
        ShieldCalculationResult result = ShieldCalculator.Calculate(
            95, ListOf("[结界] 附加 13% 已封印魔力的护盾 / 附加 13% 已封印生命的护盾"), null,
            recentManaConsumed: 0, sealedMana: 1000, sealedLife: 1000);
        Assert.Equal(260, result.FlatTotal, 6);
    }

    [Fact]
    public void PainEntanglementCurseAffix_CountsAsCurseSource()
    {
        BuildAffixList list = ListOf("周围 20 米内敌人受到 40 级苦痛纠缠诅咒");
        Assert.True(CurseDamageResolver.ResolveHasCurseSource(list));
        Skill fire = Skill("Fire_Burst");
        // 拥有诅咒源时「对被诅咒敌人的伤害额外 +N%」生效
        BuildAffixList cursed = ListOf("周围 20 米内敌人受到 40 级苦痛纠缠诅咒", "对被诅咒敌人的伤害额外 +30%");
        CalculatorComputationResult with = Compute(cursed, fire);
        Assert.Contains(with.StatResults[CalcAffixStatRow.ExtraDamageBonus].Contributions, c => c.CustomLabel != null && c.CustomLabel.Contains("被诅咒"));
    }
}
