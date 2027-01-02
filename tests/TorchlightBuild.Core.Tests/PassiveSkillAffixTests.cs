using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.PactSpirits;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 被动技能（55 个 = 光环 40 + 贯注 10 + 魔灵 5）数值实现测试：
/// 光环被动数值行（含暴虐叠层按满层折算）与激进号令侵略性行不折算；
/// 贯注被动「激活贯注，获得增益：」数值行接入、机制行仅展示不计入；
/// 魔灵被动「魔灵之源」数值行接入（攻击 / 法术暴击值、生命护盾回复、攻速施法速度与额外伤害、击中 / 持续减伤）并按魔灵之源效果倍率放大。
/// </summary>
public sealed class PassiveSkillAffixTests
{
    private static Skill Skill(string id) => SkillDatabase.Default.Find(id)!;

    private static readonly AttackWeaponSnapshot TestWeapon = new(
        "测试武器", new[] { "100 - 100 物理伤害", "1.5 攻击速度", "500 暴击值" }, Array.Empty<WeaponAffixText>());

    private static BuildState StateWithPassive(string passiveId, int level = 40)
    {
        var state = new BuildState();
        state.Skills.SetSkill(true, 0, passiveId);
        state.Skills.SetSkillLevel(true, 0, level);
        return state;
    }

    private static CalculatorComputationResult Compute(
        BuildState state, string selectedSkillId = "Focused_Slash", DamageCalcMode mode = DamageCalcMode.Hit)
    {
        Skill skill = Skill(selectedSkillId);
        BuildAffixList list = BuildAffixListBuilder.Build(state);
        return CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, skill.Id, 0, skill, 20, TestWeapon, CalcMode: mode));
    }

    private static BuildAffixGroup PassiveGroup(BuildState state, string passiveId, string badge)
    {
        BuildAffixList list = BuildAffixListBuilder.Build(state);
        return list.Groups.Single(g => g.SourceTab == "技能" && g.SourceBadge == badge && g.ItemTitle == Skill(passiveId).Name);
    }

    [Fact]
    public void AuraPassives_NumericEffectsApplyToCalculation()
    {
        // 狂猛 Lv.40：近战技能 90.5% 暴击值、近战技能额外 40.5% 伤害（主技能 Focused_Slash 为近战）
        CalculatorComputationResult fearless = Compute(StateWithPassive("Fearless"));
        Assert.Equal(40.5, fearless.StatResults[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 6);
        Assert.NotNull(fearless.Dps);
        Assert.True(fearless.Dps!.TotalDps > 0);

        // 武器增幅 Lv.40：额外 45.5% 物理伤害
        Assert.Equal(45.5,
            Compute(StateWithPassive("Weapon_Amplification")).StatResults[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 6);

        // 再生 Lv.40：+464 生命每秒自然回复
        Assert.Equal(464,
            Compute(StateWithPassive("Rejuvenation")).StatResults[CalcAffixStatRow.LifeRegenPerSecond].ResultValue, 6);

        // 元素抵抗 Lv.40：11.05% 元素抗性、额外 -12% 受到的元素伤害
        CalculatorComputationResult resistant = Compute(StateWithPassive("Elemental_Resistance"));
        Assert.Equal(12, resistant.StatResults[CalcAffixStatRow.HitDamageReduction].ResultValue, 6);
        Assert.Equal(11.05, resistant.Resistances.Fire.EffectiveValue, 6);

        // 深层苦痛 Lv.40：额外 45.5% 持续伤害（持续模式）
        CalculatorComputationResult deepPain = Compute(StateWithPassive("Deep_Pain"), mode: DamageCalcMode.Dot);
        Assert.Equal(45.5, deepPain.StatResults[CalcAffixStatRow.DotExtraDamageBonus].ResultValue, 6);

        // 异常增幅 Lv.40：额外 29.7% 异常伤害、+10% 几率造成伤害型异常状态、+10% 异常状态持续时间
        CalculatorComputationResult ailment = Compute(StateWithPassive("Ailment_Amplification"), mode: DamageCalcMode.Dot);
        Assert.Equal(10.0, ailment.StatResults[CalcAffixStatRow.BleedChance].ResultValue, 6);
    }

    [Fact]
    public void Cruelty_StackLine_ConvertsAtFullStacks()
    {
        // 暴虐 Lv.40：额外 24.25% 攻击伤害 + 每层增益额外 2.5% 光环效果（最多 40 层，满层额外 +100% 光环效果）
        BuildState state = StateWithPassive("Cruelty");
        BuildAffixGroup group = PassiveGroup(state, "Cruelty", "光环");
        Assert.Contains("叠层按满层折算", group.ItemSubtitle);
        // 叠层行原样保留，不被光环效果放大
        Assert.Contains(group.Lines, l => l.Text.StartsWith("每层增益使该技能额外 2.5% 光环效果", StringComparison.Ordinal));

        CalculatorComputationResult result = Compute(state);
        Assert.Equal(48.5, result.StatResults[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 6);

        // 精密 暴虐 Lv.40：27.25% × 2 = 54.5
        Assert.Equal(54.5,
            Compute(StateWithPassive("Precise_Cruelty")).StatResults[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 6);
    }

    [Fact]
    public void RadicalOrder_AggressionLine_StaysUnconverted()
    {
        // 激进号令 Lv.40：额外 +45.5% 召唤物伤害已折算；「+25% 召唤物侵略性（不受光环效果影响）」无对应计算行，保持原样不放大
        BuildState state = StateWithPassive("Radical_Order");
        BuildAffixGroup group = PassiveGroup(state, "Radical_Order", "光环");
        Assert.Contains(group.Lines, l => l.Text == "+25% 召唤物侵略性（不受光环效果影响）");
        BuildAffixLine summonDamage = group.Lines.Single(l => l.Text.Contains("召唤物伤害", StringComparison.Ordinal));
        Assert.True(summonDamage.IncludeInCalculation);
        Assert.Equal("额外 45.5% 召唤物伤害", summonDamage.Text);

        // 精密 激进号令：额外 +10% 召唤物最大生命已折算（增大召唤物生命），侵略性行不折算
        BuildAffixGroup precise = PassiveGroup(StateWithPassive("Precise_Radical_Order"), "Precise_Radical_Order", "光环");
        Assert.Contains(precise.Lines, l => l.Text == "额外 +10% 召唤物最大生命（不受光环效果影响）" && l.IncludeInCalculation);
    }

    [Fact]
    public void FocusPassives_OnlyNumericGainLinesEnterCalculation()
    {
        var focusPassives = SkillDatabase.Default.PassiveSkills.Where(s => s.HasTag("贯注")).ToList();
        Assert.Equal(10, focusPassives.Count);

        foreach (Skill passive in focusPassives)
        {
            BuildState state = StateWithPassive(passive.Id);
            BuildAffixGroup group = PassiveGroup(state, passive.Id, "贯注");
            List<BuildAffixLine> calculated = group.Lines.Where(l => l.IncludeInCalculation).ToList();
            // 锐利 / 侵蚀 / 熔火贯注（含精密版）3 条数值增益行；寒冰 / 雷霆贯注（含精密版）只有 1 条额外伤害行
            bool singleGain = passive.Id.Contains("Ice_Focus", StringComparison.Ordinal)
                || passive.Id.Contains("Thunder_Focus", StringComparison.Ordinal);
            Assert.Equal(singleGain ? 1 : 3, calculated.Count);
            // 三个数值增益行模式：额外 X% 元素伤害、+N% 异常几率、附加 A - B 基础异常伤害
            Assert.Contains(calculated, l => l.Text.EndsWith("伤害", StringComparison.Ordinal) && l.Text.StartsWith("额外 ", StringComparison.Ordinal));
            if (!singleGain)
            {
                Assert.Contains(calculated, l => l.Text.EndsWith("几率", StringComparison.Ordinal));
                Assert.Contains(calculated, l => l.Text.StartsWith("附加 ", StringComparison.Ordinal) && l.Text.Contains("基础", StringComparison.Ordinal));
            }

            // 贯注值 / 触发机制行只展示、不参与计算
            Assert.Contains(group.Lines, l => !l.IncludeInCalculation && l.Text.Contains("贯注值", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void FocusPassive_Acuteness_AppliesDamageAilmentChanceAndFlat()
    {
        // 锐利贯注 Lv.40：额外 19.5% 物理伤害、+10% 创伤几率、附加 5 - 5 基础创伤伤害
        CalculatorComputationResult result = Compute(StateWithPassive("Acuteness_Focus"));
        Assert.Equal(19.5, result.StatResults[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 6);
        Assert.Equal(10.0, result.StatResults[CalcAffixStatRow.BleedChance].ResultValue, 6);
        Assert.Equal(5.0, result.StatResults[CalcAffixStatRow.DotTraumaFlat].ResultValue, 6);

        // 精密 锐利贯注 Lv.40：额外 23.6% 物理伤害、+15% 创伤几率；「该技能额外 +4% 伤害」属贯注技能自身，不计入
        BuildState preciseState = StateWithPassive("Precise_Acuteness_Focus");
        BuildAffixGroup preciseGroup = PassiveGroup(preciseState, "Precise_Acuteness_Focus", "贯注");
        Assert.Contains(preciseGroup.Lines, l => l.Text == "该技能额外 +4% 伤害" && !l.IncludeInCalculation);
        CalculatorComputationResult precise = Compute(preciseState);
        Assert.Equal(23.6, precise.StatResults[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 6);
        Assert.Equal(15.0, precise.StatResults[CalcAffixStatRow.BleedChance].ResultValue, 6);
    }

    [Fact]
    public void MagusPassives_SourceEffectsApplyAndOnlySourceLineCalculates()
    {
        // 火焰之灵 Lv.40：烈火之源使召唤者 +175 攻击和法术暴击值
        CalculatorComputationResult fire = Compute(StateWithPassive("Summon_Fire_Magus"));
        Assert.Equal(675, fire.StatResults[CalcAffixStatRow.AttackBaseCritValue].ResultValue, 6);
        Assert.Equal(675, fire.StatResults[CalcAffixStatRow.SpellBaseCritValue].ResultValue, 6);

        // 寒冰之灵 Lv.40：寒冰之源使召唤者每秒回复 5.23% 最大生命和最大护盾
        CalculatorComputationResult frost = Compute(StateWithPassive("Summon_Frost_Magus"));
        StatAffixResult frostLifeRegen = frost.StatResults[CalcAffixStatRow.LifeRegenPerSecond];
        Assert.True(frostLifeRegen.ResultValue > 0);
        Assert.Contains(frostLifeRegen.Contributions, c => Math.Abs(c.TotalValue - 5.23) < 1e-6);

        // 雷霆之灵 Lv.40：雷霆之源使召唤者额外 +6% 攻击和施法速度，额外 12.25% 伤害
        CalculatorComputationResult thunder = Compute(StateWithPassive("Summon_Thunder_Magus"));
        Assert.Equal(12.25, thunder.StatResults[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 6);
        Assert.Equal(6.0, thunder.StatResults[CalcAffixStatRow.ExtraAttackSpeedBonus].ResultValue, 6);
        Assert.Equal(1.5 * 1.06, thunder.StatResults[CalcAffixStatRow.AttackSpeed].ResultValue, 6);

        // 磐石之灵 Lv.40：额外 -8.2% 受到的击中伤害
        Assert.Equal(8.2,
            Compute(StateWithPassive("Summon_Rock_Magus")).StatResults[CalcAffixStatRow.HitDamageReduction].ResultValue, 6);

        // 腐化之灵 Lv.40：额外 -9.3% 受到的持续伤害
        Assert.Equal(9.3,
            Compute(StateWithPassive("Summon_Erosion_Magus")).StatResults[CalcAffixStatRow.DotDamageReduction].ResultValue, 6);

        // 每个魔灵被动分组只有「魔灵之源」一行参与计算，且计算文本已去掉来源前缀
        foreach (string id in new[]
                 {
                     "Summon_Fire_Magus", "Summon_Frost_Magus", "Summon_Thunder_Magus",
                     "Summon_Rock_Magus", "Summon_Erosion_Magus",
                 })
        {
            BuildAffixGroup group = PassiveGroup(StateWithPassive(id), id, "魔灵");
            BuildAffixLine sourceLine = Assert.Single(group.Lines, l => l.IncludeInCalculation);
            Assert.DoesNotContain("使召唤者", sourceLine.EffectiveCalculationText, StringComparison.Ordinal);
            Assert.DoesNotContain("之源", sourceLine.EffectiveCalculationText, StringComparison.Ordinal);
            Assert.Contains(group.Lines, l => !l.IncludeInCalculation && l.Text.Contains("魔灵无法被击败", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void MagusPassive_SourceEffect_ScalesWithSpiritSourceEffectBonus()
    {
        // 宿命「小型宿命：魔灵之源」+(7–9)% 魔灵之源效果 → 区间上限 9%，魔灵之源 ×1.09
        BuildState state = StateWithPassive("Summon_Thunder_Magus");
        state.PactSpiritLoadout.SetBattle(0, PactSpiritDatabase.Default.Battle[0]);
        DestinyDefinition spiritDestiny = DestinyDatabase.Default.All.Single(d => d.Id == "Micro_Fate_Origin_of_Spirit_Magus");
        PactSpiritSlot slot = state.PactSpiritLoadout.BattleSlots[0];
        PactContractNodeDefinition innerNode = slot.PactSpirit!.GainNodes.First(n => n.IsInnerNode);
        Assert.True(state.PactSpiritLoadout.InstallNodeDestiny(0, innerNode.Index, spiritDestiny, out string? reason), reason);

        BuildAffixList list = BuildAffixListBuilder.Build(state);
        BuildAffixGroup group = list.Groups.Single(g => g.SourceTab == "技能" && g.SourceBadge == "魔灵" && g.ItemTitle == "召唤雷霆之灵");
        Assert.Contains("魔灵之源效果 ×1.09", group.ItemSubtitle);
        BuildAffixLine sourceLine = Assert.Single(group.Lines, l => l.IncludeInCalculation);
        Assert.Contains("12.25", sourceLine.Text, StringComparison.Ordinal);
        Assert.Contains("13.3525", sourceLine.EffectiveCalculationText, StringComparison.Ordinal);

        CalculatorComputationResult result = Compute(state);
        Assert.Contains(result.StatResults[CalcAffixStatRow.ExtraDamageBonus].Contributions,
            c => Math.Abs(c.Value - 12.25 * 1.09) < 1e-6);
    }

    [Fact]
    public void Fearless_MeleeCritValueAndAttackSpeed_ApplyOnlyToMeleeSkill()
    {
        // 狂猛 Lv.40：「近战技能 90.5% 暴击值」在所选主技能带「近战」标签时计入暴击值（基础 500 × 1.905 = 952.5 → 9.525%）
        CalculatorComputationResult melee = Compute(StateWithPassive("Fearless"));
        Assert.Equal(9.525, melee.StatResults[CalcAffixStatRow.SpellCritChance].ResultValue, 6);
        Assert.Equal(9.525, melee.StatResults[CalcAffixStatRow.AttackCritChance].ResultValue, 6);
        Assert.Contains(melee.StatResults[CalcAffixStatRow.AttackCritChance].Contributions,
            c => c.CustomLabel == "近战技能暴击值" && Math.Abs(c.Value - 90.5) < 1e-6);

        // 精密 狂猛 Lv.40：「+8% 近战攻击速度」仅对近战主技能生效（武器 1.5 × 1.08 = 1.62 次/秒）
        CalculatorComputationResult preciseMelee = Compute(StateWithPassive("Precise_Fearless"));
        Assert.Equal(8.0, preciseMelee.StatResults[CalcAffixStatRow.AttackSpeedBonus].ResultValue, 6);
        Assert.Equal(1.5 * 1.08, preciseMelee.StatResults[CalcAffixStatRow.AttackSpeed].ResultValue, 6);

        // 非近战主技能（裂变火球）不吃「近战技能暴击值」「近战攻击速度」
        CalculatorComputationResult spell = Compute(StateWithPassive("Precise_Fearless"), selectedSkillId: "Split_Firebolt");
        Assert.Equal(5.0, spell.StatResults[CalcAffixStatRow.SpellCritChance].ResultValue, 6);
        Assert.Equal(0.0, spell.StatResults[CalcAffixStatRow.AttackSpeedBonus].ResultValue, 6);
    }

    [Fact]
    public void TaggedAnomalyDamageLines_ApplyBySelectedSkillTags()
    {
        // 「额外 N% 投射物造成的异常伤害」（精准投射）/「额外 N% 范围技能造成的异常伤害」（领域扩张）：按所选技能标签计入异常伤害独立乘区
        Skill projectile = new("Test_ProjectileDot", "测试投射物持续", SkillKind.Active,
            new[] { "主动", "法术", "持续", "火焰", "投射物" }, "每秒造成 1000 持续火焰伤害", "每秒造成 1000 持续火焰伤害");
        Skill area = new("Test_AreaDot", "测试范围持续", SkillKind.Active,
            new[] { "主动", "法术", "持续", "火焰", "范围" }, "每秒造成 1000 持续火焰伤害", "每秒造成 1000 持续火焰伤害");
        Skill plain = new("Test_PlainDot", "测试普通持续", SkillKind.Active,
            new[] { "主动", "法术", "持续", "火焰" }, "每秒造成 1000 持续火焰伤害", "每秒造成 1000 持续火焰伤害");

        const string Reap = "造成持续伤害时，收割 0.5 秒持续伤害";
        const string Ignite = "附加 100 - 100 基础点燃伤害";
        const string ProjectileAnomaly = "额外 45.5% 投射物造成的异常伤害";
        const string AreaAnomaly = "额外 43.5% 范围技能造成的异常伤害";

        // 基线：技能火焰持续 1000 + 点燃异常 100，收割 0.5 秒 → 550；异常伤害只作用点燃池（100 × 1.455）→ (1000 + 145.5) × 0.5
        Assert.Equal(550.0, DotOf(ListOf(Reap, Ignite), projectile).ContinuousDps, 5);
        Assert.Equal((1000 + 100 * 1.455) * 0.5, DotOf(ListOf(Reap, Ignite, ProjectileAnomaly), projectile).ContinuousDps, 5);
        Assert.Equal(550.0, DotOf(ListOf(Reap, Ignite, ProjectileAnomaly), area).ContinuousDps, 5);
        Assert.Equal((1000 + 100 * 1.435) * 0.5, DotOf(ListOf(Reap, Ignite, AreaAnomaly), area).ContinuousDps, 5);
        Assert.Equal(550.0, DotOf(ListOf(Reap, Ignite, AreaAnomaly), plain).ContinuousDps, 5);
    }

    private static BuildAffixList ListOf(params string[] texts)
    {
        var lines = texts.Select(t => new BuildAffixLine("前缀 1", "T1", "测试", t, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("装备", "武器1", "测试物品", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static DotCalculationResult DotOf(BuildAffixList list, Skill skill, int level = 20)
    {
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats = AffixStatCalculator.Calculate(list, 0, 0, 0, skill, level);
        return DotDamageCalculator.Calculate(list, skill, level, null, 0, 0, 0, stats, calcMode: DamageCalcMode.Dot);
    }
}
