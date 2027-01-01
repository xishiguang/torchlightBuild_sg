using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 2027-01-01 计算页菜单配置（docs/计算页设计.md）新增行与口径：
/// 每次击中伤害、护甲/抗性穿透、攻击速度加成与额外攻击速度加成、攻击/法术基础暴击值、
/// 法术迸发层数上限与额外增伤、纠缠三行、连续攻击五行、每层麻痹额外增伤、幻影数量、两行未实现占位，
/// 以及攻击/法术双口径基础点伤。
/// </summary>
public class MenuConfigRowsTests
{
    private static readonly Skill FlameSlash = SkillDatabase.Default.Find("Flame_Slash")!;     // 攻击技能（可连续攻击）
    private static readonly Skill ChromaticShot = SkillDatabase.Default.Find("Chromatic_Shot")!; // 法术技能
    private static readonly Skill ThunderSpike = SkillDatabase.Default.Find("Thunder_Spike")!; // 影袭技能

    private static AttackWeaponSnapshot Weapon(params WeaponAffixText[] local)
        => new("测试武器", new[] { "100 - 100 物理伤害", "500 暴击值", "2 攻击速度" }, local);

    private static BuildAffixList ListOf(params string[] texts)
    {
        if (texts.Length == 0)
        {
            return BuildAffixList.Empty;
        }

        var group = new BuildAffixGroup(
            "装备", "测试", "测试装备", string.Empty, "#FFFFFF",
            texts.Select(t => new BuildAffixLine("测试", "T1", "测试词缀", t, IsEmpty: false)).ToList());
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, group.AffixCount, 0);
    }

    private static CalculatorComputationResult Compute(
        BuildAffixList list,
        Skill? skill,
        DamageCalcMode mode = DamageCalcMode.Hit,
        AttackWeaponSnapshot? weapon = null,
        IReadOnlyList<(Skill Support, int Level)>? supports = null,
        bool isMonsterParalyzed = false,
        int paralysisStacks = 10,
        double spellBurstTriggersPerSecond = 0)
        => CalculatorComputation.Compute(new CalculatorComputationInput(
            AffixList: list,
            Level: 90,
            EnemyLevel: 90,
            Strength: 0,
            Intelligence: 0,
            Dexterity: 0,
            SelectedSkillId: skill?.Id,
            SelectedSkillRowIndex: 0,
            SelectedSkill: skill,
            SelectedSkillLevel: 20,
            Weapon: weapon,
            SelectedSkillSupports: supports,
            IsMonsterParalyzed: isMonsterParalyzed,
            MonsterParalysisStacks: paralysisStacks,
            SpellBurstTriggersPerSecond: spellBurstTriggersPerSecond,
            CalcMode: mode));

    [Fact]
    public void HitDamage_IsPerHitDamage_AndDpsIsHitTimesFrequency_AndDashWhenNoSkill()
    {
        CalculatorComputationResult result = Compute(ListOf(), FlameSlash, weapon: Weapon());
        DpsResult dps = result.Dps!;
        StatAffixResult row = result.StatResults[CalcAffixStatRow.HitDamage];
        Assert.True(dps.Speed > 0);
        Assert.True(dps.FrequencyPerSecond > 0);
        Assert.Equal(dps.HitDamage, row.ResultValue, 6);
        Assert.Equal(dps.TotalDps, dps.HitDamage * dps.FrequencyPerSecond, 6);
        Assert.Equal("每次击中伤害", row.Name);
        Assert.Equal(DpsCalculator.FormatDps(dps.HitDamage), row.ValueText);

        CalculatorComputationResult noSkill = Compute(ListOf(), null, weapon: Weapon());
        Assert.Equal("--", noSkill.StatResults[CalcAffixStatRow.HitDamage].ValueText);
        Assert.Equal(0, noSkill.StatResults[CalcAffixStatRow.HitDamage].ResultValue, 6);
    }

    [Fact]
    public void HitDamage_ExcludesFrequencyAndDeterioration_WhileDpsMultipliesFrequency()
    {
        // 连续攻击拆入：每击倍率计入「每次击中」、频率倍率计入「每秒频率」；恶化秒伤不计入每秒击中伤害。
        BuildAffixList list = ListOf("+50% 恶化几率", "+100% 恶化伤害", "攻击和法术附加 100 - 100 点腐蚀伤害");
        CalculatorComputationResult result = Compute(list, FlameSlash, weapon: Weapon());
        DpsResult dps = result.Dps!;
        Assert.Equal(dps.HitDamage * dps.FrequencyPerSecond, dps.TotalDps, 6);
        Assert.True(result.StatResults[CalcAffixStatRow.DeteriorationDps].ResultValue > 0);
    }

    [Fact]
    public void ArmorAndResistancePenetration_ReflectMonsterMitigation()
    {
        BuildAffixList list = ListOf("+50% 护甲减伤穿透", "30% 火焰抗性穿透", "10% 元素抗性穿透");
        CalculatorComputationResult result = Compute(list, FlameSlash, weapon: Weapon());

        MonsterMitigationResult mm = result.MonsterMitigation!;
        StatAffixResult armor = result.StatResults[CalcAffixStatRow.ArmorPenetration];
        Assert.Equal("护甲穿透", armor.Name);
        Assert.Equal(mm.ArmorPenetrationPercent, armor.ResultValue, 6);
        Assert.Equal((mm.ArmorPenetrationPercent >= 0 ? "+" : string.Empty) + mm.ArmorPenetrationPercent.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "%", armor.ValueText);
        Assert.NotEmpty(armor.Contributions);

        StatAffixResult res = result.StatResults[CalcAffixStatRow.ResistancePenetration];
        Assert.Equal("抗性穿透", res.Name);
        // 火 = 30（火）+ 10（元素）= 40；冰 / 电 = 10（元素）；腐 = 0
        Assert.Equal(40, mm.ResistancePenetrationPercents[1], 6);
        Assert.Equal(10, mm.ResistancePenetrationPercents[2], 6);
        Assert.Equal(10, mm.ResistancePenetrationPercents[3], 6);
        Assert.Equal(0, mm.ResistancePenetrationPercents[4], 6);
        Assert.Equal("火 40% / 冰 10% / 电 10% / 腐 0%", res.ValueText);
        Assert.NotEmpty(res.Contributions);
    }

    [Fact]
    public void DerivedAttackSpeedAndBaseCritValueRows()
    {
        BuildAffixList list = ListOf("+40% 攻击速度", "额外 +20% 攻击速度", "+100 攻击暴击值", "额外 +50% 暴击值", "+15% 法术暴击值");
        CalculatorComputationResult result = Compute(list, FlameSlash, weapon: Weapon());

        StatAffixResult attackSpeed = result.StatResults[CalcAffixStatRow.AttackSpeed];
        StatAffixResult speedBonus = result.StatResults[CalcAffixStatRow.AttackSpeedBonus];
        Assert.Equal("攻击速度加成", speedBonus.Name);
        Assert.Equal(attackSpeed.PercentTotal, speedBonus.ResultValue, 6);
        Assert.Equal(40, speedBonus.ResultValue, 6);
        Assert.Equal("+40%", speedBonus.ValueText);
        Assert.All(speedBonus.Contributions, c => Assert.Equal(StatAffixContributionKind.Percent, c.Kind));

        StatAffixResult extraSpeed = result.StatResults[CalcAffixStatRow.ExtraAttackSpeedBonus];
        Assert.Equal("额外攻击速度加成", extraSpeed.Name);
        Assert.Equal(20, extraSpeed.ResultValue, 6);
        Assert.Equal("+20%", extraSpeed.ValueText);
        Assert.Equal(attackSpeed.ExtraFactor, extraSpeed.ExtraFactor, 6);

        // 攻击基础暴击值 = 武器固有 500 + 固定攻击暴击值 100 = 600（暴击值提高前）
        StatAffixResult attackBase = result.StatResults[CalcAffixStatRow.AttackBaseCritValue];
        Assert.Equal("基础暴击值", attackBase.Name);
        Assert.Equal(600, attackBase.ResultValue, 6);
        Assert.Equal("600", attackBase.ValueText);
        Assert.Equal(result.StatResults[CalcAffixStatRow.AttackCritChance].Contributions.Count, attackBase.Contributions.Count);

        // 法术基础暴击值 = 默认 500（法术暴击值提高与额外乘区不计入本行）
        StatAffixResult spellBase = result.StatResults[CalcAffixStatRow.SpellBaseCritValue];
        Assert.Equal(500, spellBase.ResultValue, 6);
        Assert.Equal("500", spellBase.ValueText);
    }

    [Fact]
    public void BasicFlatAttackAndSpell_BothPresent_WithOwnCaliber()
    {
        BuildAffixList list = ListOf("攻击附加 100 - 100 点火焰伤害", "法术附加 50 - 50 点冰冷伤害");
        CalculatorComputationResult result = Compute(list, ChromaticShot, weapon: Weapon());

        Assert.NotNull(result.BasicFlatAttack);
        Assert.NotNull(result.BasicFlatSpell);
        Assert.True(result.BasicFlatAttack!.IsAttackSkill);
        Assert.False(result.BasicFlatSpell!.IsAttackSkill);
        // 攻击口径：武器基础物理 100 × 1.23 + 攻击附加火焰 100 × 1.23
        Assert.Equal(123, result.BasicFlatAttack.Elements[BasicFlatElements.Physical].FinalValue, 6);
        Assert.Equal(123, result.BasicFlatAttack.Elements[BasicFlatElements.Fire].FinalValue, 6);
        Assert.Equal(0, result.BasicFlatAttack.Elements[BasicFlatElements.Cold].FinalValue, 6);
        // 法术口径：技能面板物理 664.5 × 1.23 + 法术附加冰冷 50 × 1.23（攻击附加火焰不计入）
        Assert.Equal(664.5, result.BasicFlatSpell.Elements[BasicFlatElements.Physical].FinalValue, 6);
        Assert.Equal(50 * 1.23, result.BasicFlatSpell.Elements[BasicFlatElements.Cold].FinalValue, 6);
        Assert.Equal(0, result.BasicFlatSpell.Elements[BasicFlatElements.Fire].FinalValue, 6);

        // 强制口径参数与技能类型无关
        BasicFlatDamageResult forcedAttack = BasicFlatDamageCalculator.Calculate(
            list, ChromaticShot, 20, Weapon(), forceIsAttack: true);
        BasicFlatDamageResult forcedSpell = BasicFlatDamageCalculator.Calculate(
            list, ChromaticShot, 20, Weapon(), forceIsAttack: false);
        Assert.True(forcedAttack.IsAttackSkill);
        Assert.False(forcedSpell.IsAttackSkill);
        Assert.Equal(result.BasicFlatAttack.Elements[BasicFlatElements.Fire].FinalValue,
            forcedAttack.Elements[BasicFlatElements.Fire].FinalValue, 6);
        Assert.Equal(result.BasicFlatSpell.Elements[BasicFlatElements.Cold].FinalValue,
            forcedSpell.Elements[BasicFlatElements.Cold].FinalValue, 6);
    }

    [Fact]
    public void SpellBurstRows_CapStacksAndExtraDamage()
    {
        BuildAffixList list = ListOf("法术迸发上限 +6", "法术迸发释放的技能额外 +50% 击中伤害");
        CalculatorComputationResult result = Compute(list, ChromaticShot, weapon: Weapon(), spellBurstTriggersPerSecond: 5);

        StatAffixResult cap = result.StatResults[CalcAffixStatRow.SpellBurstCapStacks];
        Assert.Equal("法术迸发层数上限", cap.Name);
        Assert.Equal(6, cap.ResultValue, 6);
        Assert.Equal("6 层", cap.ValueText);
        Assert.NotEmpty(cap.Contributions);

        StatAffixResult extra = result.StatResults[CalcAffixStatRow.SpellBurstExtraDamage];
        Assert.Equal("法术迸发额外增伤", extra.Name);
        Assert.Equal(50, extra.ResultValue, 6);
        Assert.Equal("+50%", extra.ValueText);
        Assert.NotEmpty(extra.Contributions);

        // 默认无词缀：0 层 / +0%
        CalculatorComputationResult empty = Compute(ListOf(), ChromaticShot, weapon: Weapon());
        Assert.Equal("0 层", empty.StatResults[CalcAffixStatRow.SpellBurstCapStacks].ValueText);
        Assert.Equal("+0%", empty.StatResults[CalcAffixStatRow.SpellBurstExtraDamage].ValueText);
    }

    [Fact]
    public void TangleRows_AttachCountMaxCountAndExtraDamage()
    {
        CalculatorComputationResult baseline = Compute(ListOf(), FlameSlash, weapon: Weapon());
        Assert.Equal("1 个", baseline.StatResults[CalcAffixStatRow.TangleAttachCount].ValueText);
        Assert.Equal("2 个", baseline.StatResults[CalcAffixStatRow.TangleMaxCount].ValueText);
        Assert.Equal("+0%", baseline.StatResults[CalcAffixStatRow.TangleExtraDamage].ValueText);

        // 奇幻莫测（额外附着 1）+ 数量上限 +2 + 纠缠同调：上限 4、附身 2 → 同调 (4 − 2) × 40% = 80%
        const string miracleText = "你可以对敌人附着 1 个额外纠缠\n额外 -30% 纠缠持续时间\n（神格生效上限：1）";
        BuildAffixList list = ListOf(miracleText, "+2 纠缠数量上限", "拥有纠缠同调", "+30% 纠缠伤害加深");
        CalculatorComputationResult boosted = Compute(list, FlameSlash, weapon: Weapon());

        StatAffixResult attach = boosted.StatResults[CalcAffixStatRow.TangleAttachCount];
        Assert.Equal("纠缠附身数量", attach.Name);
        Assert.Equal("2 个", attach.ValueText);
        Assert.Equal(2, attach.ResultValue, 6);

        StatAffixResult cap = boosted.StatResults[CalcAffixStatRow.TangleMaxCount];
        Assert.Equal("纠缠数量最大上限", cap.Name);
        Assert.Equal("4 个", cap.ValueText);
        Assert.Equal(4, cap.ResultValue, 6);

        StatAffixResult extra = boosted.StatResults[CalcAffixStatRow.TangleExtraDamage];
        Assert.Equal("纠缠额外增伤", extra.Name);
        // [(1 + 30%) × (1 + 80%) − 1] × 100% = 134%
        Assert.Equal(134, extra.ResultValue, 4);
        Assert.Equal("+134%", extra.ValueText);
        Assert.Equal(2, extra.Contributions.Count);
    }

    [Fact]
    public void MultistrikeRows_FiveRows_AndDashForNonAttackSkill()
    {
        Skill support = SkillDatabase.Default.Find("Multistrike")!;
        var supports = new[] { (support, 20) };
        CalculatorComputationResult result = Compute(ListOf(), FlameSlash, weapon: Weapon(), supports: supports);
        MultistrikeResult ms = result.Multistrike!;

        StatAffixResult chance = result.StatResults[CalcAffixStatRow.MultistrikeChance];
        Assert.Equal("连续攻击几率", chance.Name);
        Assert.Equal(ms.ChancePercent, chance.ResultValue, 6);
        Assert.Equal("120%", chance.ValueText);

        Assert.Equal(ms.DamageIncrementPercent, result.StatResults[CalcAffixStatRow.MultistrikeDamageIncrement].ResultValue, 6);
        Assert.Equal(ms.ExtraIncrementPercent, result.StatResults[CalcAffixStatRow.MultistrikeExtraIncrement].ResultValue, 6);
        Assert.Equal(ms.MaxCount, result.StatResults[CalcAffixStatRow.MultistrikeCount].ResultValue, 6);
        Assert.Equal("连续攻击计数", result.StatResults[CalcAffixStatRow.MultistrikeCount].Name);

        double expectedDamagePct = (ms.DamageMultiplier - 1.0) * 100.0;
        StatAffixResult damage = result.StatResults[CalcAffixStatRow.MultistrikeDamage];
        Assert.Equal("连续攻击增伤", damage.Name);
        Assert.Equal(expectedDamagePct, damage.ResultValue, 4);
        Assert.StartsWith("+", damage.ValueText);

        // 法术技能 / 未选技能：五行均显示 --
        CalculatorComputationResult spell = Compute(ListOf(), ChromaticShot, weapon: Weapon());
        foreach (CalcAffixStatRow row in new[]
                 {
                     CalcAffixStatRow.MultistrikeChance, CalcAffixStatRow.MultistrikeDamageIncrement,
                     CalcAffixStatRow.MultistrikeExtraIncrement, CalcAffixStatRow.MultistrikeCount,
                     CalcAffixStatRow.MultistrikeDamage,
                 })
        {
            Assert.Equal("--", spell.StatResults[row].ValueText);
            Assert.Equal(0, spell.StatResults[row].ResultValue, 6);
        }
    }

    [Fact]
    public void ParalysisPerStackExtra_UsesActualParalysisEffect()
    {
        // 无麻痹效果词缀：每层 5%
        CalculatorComputationResult baseline = Compute(ListOf(), ChromaticShot, weapon: Weapon());
        StatAffixResult row = baseline.StatResults[CalcAffixStatRow.ParalysisPerStackExtra];
        Assert.Equal("每层麻痹额外增伤", row.Name);
        Assert.Equal(5, row.ResultValue, 6);
        Assert.Equal("5%", row.ValueText);

        // +20% 麻痹效果 + 额外 +50% → 实际 180% → 每层 5% × 1.8 = 9%
        CalculatorComputationResult boosted = Compute(
            ListOf("+20% 麻痹效果", "额外 +50% 麻痹效果"), ChromaticShot, weapon: Weapon());
        StatAffixResult boostedRow = boosted.StatResults[CalcAffixStatRow.ParalysisPerStackExtra];
        Assert.Equal(9, boostedRow.ResultValue, 6);
        Assert.Equal("9%", boostedRow.ValueText);
        Assert.Equal(2, boostedRow.Contributions.Count);
    }

    [Fact]
    public void PhantomCount_FixedPlusExpectedProbability()
    {
        // 影袭技能 + 辅助「影袭」（被辅助技能 +2 幻影数量）→ 固定 2 个
        Skill haunt = SkillDatabase.Default.Find("Haunt")!;
        var supports = new[] { (haunt, 20) };
        CalculatorComputationResult result = Compute(ListOf(), ThunderSpike, weapon: Weapon(), supports: supports);
        StatAffixResult row = result.StatResults[CalcAffixStatRow.PhantomCount];
        Assert.Equal("幻影数量", row.Name);
        Assert.Equal(result.Dps!.Phantom!.ExpectedPhantomCount, row.ResultValue, 6);
        Assert.Equal(2, row.ResultValue, 6);

        // 非影袭技能固定显示 0
        CalculatorComputationResult nonPhantom = Compute(ListOf("+2 幻影数量"), ChromaticShot, weapon: Weapon());
        Assert.Equal(0, nonPhantom.StatResults[CalcAffixStatRow.PhantomCount].ResultValue, 6);
        Assert.Equal("0", nonPhantom.StatResults[CalcAffixStatRow.PhantomCount].ValueText);
    }

    [Fact]
    public void PlaceholderRows_ShowNotImplemented()
    {
        CalculatorComputationResult result = Compute(ListOf(), FlameSlash, weapon: Weapon());

        // 2027-01-01 第四批：「每层蓄能额外伤害」已实现（地面技能「每消耗 1 地面蓄能，该次技能额外 +N% 伤害」），
        // 非地面技能显示 --。
        StatAffixResult groundCharge = result.StatResults[CalcAffixStatRow.GroundChargePerStackExtra];
        Assert.Equal("每层蓄能额外伤害", groundCharge.Name);
        Assert.Equal("--", groundCharge.ValueText);
        Assert.Equal(0, groundCharge.ResultValue, 6);
        Assert.Empty(groundCharge.Contributions);

        // 仅「灵药技能持续时间」仍为未实现占位行。
        StatAffixResult elixir = result.StatResults[CalcAffixStatRow.ElixirSkillDuration];
        Assert.Equal("未实现", elixir.ValueText);
        Assert.Equal(0, elixir.ResultValue, 6);
        Assert.Empty(elixir.Contributions);
        Assert.Equal("灵药技能持续时间", elixir.Name);
    }
}
