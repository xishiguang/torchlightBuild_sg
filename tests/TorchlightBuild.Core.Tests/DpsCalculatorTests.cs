using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 「核心 · 秒伤」与秒伤新增行（每秒攻击速度 / 攻击暴击率 / 攻击暴击伤害）：
/// 秒伤 = Σ 各元素 [ 基础点伤 × 速度 ×（1 + 普通增伤% ÷ 100）× 额外乘区 × 承伤系数 × 暴击期望 ]，
/// 其中额外乘区按技能类型与元素筛选，元素专项普通增伤乘入对应元素，承伤系数取逐元素对怪减伤，暴击期望 = 1 + 暴击率 ×（暴击伤害 − 1）。
/// </summary>
public class DpsCalculatorTests
{
    private static readonly Skill AttackSkill = SkillDatabase.Default.Find("Leap_Attack")!;      // 跃击：攻击 / 近战 / 范围 / 物理 / 破击 / 位移
    private static readonly Skill SpellSkill = SkillDatabase.Default.Find("Chromatic_Shot")!;    // 五彩魔矢：法术 / 投射物 / 范围 / 物理 / 直射

    private static BuildAffixList ListOf(params (string Item, string Slot, string Badge, string Text)[] lines)
    {
        var groups = lines
            .GroupBy(l => l.Item)
            .Select(g => new BuildAffixGroup(
                SourceTab: "装备",
                SourceBadge: "测试",
                ItemTitle: g.Key,
                ItemSubtitle: "",
                AccentHex: "#FFFFFF",
                Lines: g.Select(l => new BuildAffixLine(l.Slot, l.Badge, "测试词缀", l.Text, IsEmpty: false)).ToList()))
            .ToList();
        return new BuildAffixList(groups, Array.Empty<BuildAffixTab>(), groups.Count, groups.Sum(g => g.AffixCount), 0);
    }

    private static AttackWeaponSnapshot Weapon(
        string name = "测试武器", string phys = "100 - 100 物理伤害", string crit = "500 暴击值", string speed = "2 攻击速度",
        params WeaponAffixText[] local)
        => new(name, new[] { phys, crit, speed }, local);

    private static DpsResult Compute(
        BuildAffixList list, Skill? skill, AttackWeaponSnapshot? weapon, int level = 1, MonsterMitigationResult? monster = null)
    {
        BasicFlatDamageResult flat = BasicFlatDamageCalculator.Calculate(list, skill, level, weapon);
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats = AffixStatCalculator.Calculate(list, 0, 0, 0, skill, level, null, weapon);
        MonsterMitigationResult mitigation = monster
            ?? MonsterMitigationCalculator.Calculate(list, GameConstants.DefaultMonsterArmor, GameConstants.DefaultMonsterResistancePercent);
        return DpsCalculator.Calculate(list, skill, level, weapon, flat, stats, mitigation);
    }

    private static StatAffixResult Row(CalcAffixStatRow row, BuildAffixList list, AttackWeaponSnapshot? weapon)
        => AffixStatCalculator.Calculate(list, 0, 0, 0, null, 0, null, weapon)[row];

    // ---------- 秒伤主公式 ----------

    [Fact]
    public void NoSkill_ReturnsZero_AndNoElements()
    {
        DpsResult dps = Compute(BuildAffixList.Empty, null, Weapon());

        Assert.False(dps.HasSkill);
        Assert.False(dps.HasValue);
        Assert.Equal(0, dps.TotalDps);
        Assert.Empty(dps.Elements);
        Assert.Equal(0, dps.Speed);
        Assert.Contains("未选择技能", dps.FormulaHint);
        Assert.Contains("未选择技能", dps.EmptyHint);
    }

    [Fact]
    public void AttackSkill_UsesWeaponAttackSpeed_AttackCrit_AndFiltersExtraByTypeAndElement()
    {
        // 跃击 Lv.1：攻击 / 近战 / 范围 / 物理，面板伤害倍率 130%；武器 100 物理伤害、500 暴击值、2.0 攻击速度
        AttackWeaponSnapshot weapon = Weapon();
        BuildAffixList list = ListOf(
            ("武器1 · 测试武器", "前缀 1", "T1", "+50% 攻击速度"),                 // 全局攻击速度提高 +50%
            ("武器1 · 测试武器", "前缀 2", "T1", "额外 +20% 攻击伤害"),              // 攻击类型额外伤害 → 适用
            ("武器1 · 测试武器", "后缀 1", "T1", "额外 +30% 火焰伤害"),              // 火焰元素额外 → 不适用于物理
            ("武器1 · 测试武器", "后缀 2", "T1", "额外 +40% 法术伤害"),              // 法术类型额外 → 不适用于攻击技能
            ("武器1 · 测试武器", "后缀 3", "T1", "额外 +25% 元素伤害"),              // 元素 → 只适用于火 / 冰 / 电
            ("武器1 · 测试武器", "前缀 3", "T1", "额外 +10% 物理伤害"),              // 物理元素额外 → 适用
            ("武器1 · 测试武器", "前缀 4", "T1", "额外 +50% 近战伤害"),              // 标签类：跃击带「近战」标签 → 适用
            ("武器1 · 测试武器", "后缀 4", "T1", "额外 +60% 投射物伤害"),            // 标签类：跃击没有「投射物」标签 → 不适用
            ("武器1 · 测试武器", "后缀 5", "T1", "额外 +15% 持续伤害"),              // 非击中伤害 → 不适用
            ("武器1 · 测试武器", "后缀 6", "T1", "额外 +20% 召唤物伤害"),            // 召唤物归属 → 不适用
            ("武器1 · 测试武器", "前缀 5", "T1", "+15% 伤害"),                       // 通用「伤害」普通%
            ("武器1 · 测试武器", "前缀 6", "T1", "+(10-20)% 攻击伤害"),              // 攻击伤害普通%（区间取上限 20）
            ("武器1 · 测试武器", "后缀 7", "T1", "+15% 攻击暴击值"),                 // 攻击暴击值提高 +15%
            ("武器1 · 测试武器", "后缀 8", "T1", "+20% 暴击伤害"),                  // 通用暴击伤害 +20%
            ("武器1 · 测试武器", "后缀 9", "T1", "+30% 法术暴击值"),                 // 法术暴击值 → 不影响攻击暴击
            ("武器1 · 测试武器", "后缀 10", "T1", "+40% 法术暴击伤害"));            // 法术暴击伤害 → 不影响攻击暴击伤害

        DpsResult dps = Compute(list, AttackSkill, weapon);

        Assert.True(dps.HasSkill);
        Assert.True(dps.IsAttackSkill);
        Assert.Equal("跃击", dps.SkillName);
        Assert.Equal("攻击速度", dps.SpeedKind);
        Assert.Equal(2.0, dps.SpeedBase, 6);              // 武器固有「2 攻击速度」
        Assert.Equal(50, dps.SpeedIncreasePercent, 6);    // +50% 攻击速度
        Assert.Equal(1.0, dps.SpeedExtraFactor, 6);
        Assert.Equal(3.0, dps.Speed, 6);                  // 2.0 × (1 + 50%)
        Assert.Equal(35, dps.GenericIncreasePercent, 6);  // 通用「伤害」15% + 攻击伤害普通 20%
        Assert.Equal(5.75, dps.CritChancePercent, 6);     // (500 + 0) × (1 + 15%) ÷ 100 = 5.75%
        Assert.Equal(170, dps.CritDamagePercent, 6);      // 150% + 20%
        Assert.Equal(1 + 0.0575 * 0.7, dps.CritExpectation, 6);

        // 只有物理元素有基础点伤：100 物理伤害 × 130% 倍率 = 130
        DpsElementResult physical = Assert.Single(dps.Elements);
        Assert.Equal("物理", physical.Name);
        Assert.Equal(130, physical.BaseFlat, 6);
        Assert.Equal(130, physical.BaseFlatWithElementBonus, 6); // 物理没有元素专项增伤
        Assert.Equal(0, physical.ElementBonusPercent, 6);
        // 额外乘区：额外攻击伤害 1.2 × 额外物理伤害 1.1 × 额外近战伤害 1.5 = 1.98（火焰 / 法术 / 元素 / 投射物 / 持续 / 召唤物均不计入）
        Assert.Equal(1.2 * 1.1 * 1.5, physical.ExtraFactor, 6);
        // 承伤系数：默认怪物护甲 27273 → 原始护甲减伤 ≈ 50%，无穿透 → 物理承伤 ≈ 0.5（取对怪减伤结果的精确值）
        MonsterMitigationResult monster = MonsterMitigationCalculator.Calculate(
            list, GameConstants.DefaultMonsterArmor, GameConstants.DefaultMonsterResistancePercent);
        Assert.Equal(monster.DamageTakenFactors[BasicFlatElements.Physical], physical.TakenFactor, 9);
        Assert.Equal(0.5, physical.TakenFactor, 2);
        double expected = 130 * 3.0 * 1.35 * (1.2 * 1.1 * 1.5) * physical.TakenFactor * (1 + 0.0575 * 0.7);
        Assert.Equal(expected, physical.Dps, 6);
        Assert.Equal(expected, dps.TotalDps, 6);

        // 来源明细：不适用当前技能 / 元素的额外伤害词缀不进入额外乘区来源
        string[] extraTexts = dps.ExtraContributions.Select(c => c.Text).ToArray();
        Assert.Equal(3, extraTexts.Length);
        Assert.Contains(extraTexts, t => t.Contains("额外 +20% 攻击伤害"));
        Assert.Contains(extraTexts, t => t.Contains("额外 +10% 物理伤害"));
        Assert.Contains(extraTexts, t => t.Contains("额外 +50% 近战伤害"));
        Assert.DoesNotContain(extraTexts, t => t.Contains("法术伤害"));
        Assert.DoesNotContain(extraTexts, t => t.Contains("火焰伤害"));
        Assert.DoesNotContain(extraTexts, t => t.Contains("投射物伤害"));
        Assert.DoesNotContain(extraTexts, t => t.Contains("持续伤害"));
        Assert.DoesNotContain(extraTexts, t => t.Contains("召唤物伤害"));
        Assert.Contains("每秒击中伤害 =", dps.FormulaHint);
        Assert.Contains("每次击中伤害 =", dps.FormulaHint);
        Assert.Contains("跃击", dps.FormulaHint);
        Assert.Equal(dps.TotalDps, dps.HitDamage * dps.FrequencyPerSecond, 6);
    }

    [Fact]
    public void SpellSkill_UsesCastSpeed_SpellCrit_AndIgnoresAttackCritAffixes()
    {
        // 五彩魔矢 Lv.1：法术 / 投射物 / 范围 / 物理，面板「造成 6-11 法术物理伤害」（均值 8.5），施法速度 1.54
        AttackWeaponSnapshot weapon = Weapon();
        BuildAffixList list = ListOf(
            ("项链", "前缀 1", "T1", "+100% 施法速度"),
            ("项链", "前缀 2", "T1", "+200% 攻击速度"),                   // 攻击速度 → 不影响法术施法速度
            ("项链", "前缀 3", "T1", "额外 +20% 法术伤害"),               // 法术类型额外 → 适用
            ("项链", "后缀 1", "T1", "额外 +30% 物理伤害"),               // 物理元素额外 → 适用（五彩魔矢为物理点伤）
            ("项链", "后缀 2", "T1", "额外 +10% 元素伤害"),               // 元素 → 不适用于物理
            ("项链", "后缀 3", "T1", "额外 +40% 攻击伤害"),               // 攻击类型额外 → 不适用于法术
            ("项链", "后缀 4", "T1", "额外 +25% 投射物伤害"),             // 标签类：五彩魔矢带「投射物」→ 适用
            ("项链", "前缀 4", "T1", "+10% 法术伤害"),                    // 法术伤害普通%
            ("项链", "前缀 5", "T1", "+50% 法术暴击值"),                  // 法术暴击值提高 +50%
            ("项链", "后缀 5", "T1", "+30% 法术暴击伤害"),                // 法术暴击伤害 +30%
            ("项链", "后缀 6", "T1", "+100% 攻击暴击值"),                 // 攻击暴击值 → 不影响法术暴击
            ("项链", "后缀 7", "T1", "+25% 攻击暴击伤害"));               // 攻击暴击伤害 → 不影响法术暴击伤害

        DpsResult dps = Compute(list, SpellSkill, weapon);

        Assert.True(dps.HasSkill);
        Assert.False(dps.IsAttackSkill);
        Assert.Equal("施法速度", dps.SpeedKind);
        Assert.Equal(1.54, dps.SpeedBase, 6);            // 技能面板施法速度（攻击武器固有攻速不参与）
        Assert.Equal(100, dps.SpeedIncreasePercent, 6);  // 只计「施法速度」+100%，「攻击速度」+200% 不计
        Assert.Equal(1.54 * 2.0, dps.Speed, 6);
        Assert.Equal(10, dps.GenericIncreasePercent, 6); // 法术伤害普通 10%（通用「伤害」为 0）
        Assert.Equal(7.5, dps.CritChancePercent, 6);     // 法术：(500 + 0) × (1 + 50%) ÷ 100 = 7.5%
        Assert.Equal(180, dps.CritDamagePercent, 6);     // 150% + 30%
        Assert.Equal(1 + 0.075 * 0.8, dps.CritExpectation, 6);

        DpsElementResult physical = Assert.Single(dps.Elements);
        Assert.Equal("物理", physical.Name);
        Assert.Equal(8.5, physical.BaseFlat, 6);
        Assert.Equal(8.5, physical.BaseFlatWithElementBonus, 6);
        // 额外乘区：额外法术伤害 1.2 × 额外物理伤害 1.3 × 额外投射物伤害 1.25 = 1.95
        Assert.Equal(1.2 * 1.3 * 1.25, physical.ExtraFactor, 6);
        Assert.Equal(0.5, physical.TakenFactor, 2);
        double expected = 8.5 * 3.08 * 1.1 * (1.2 * 1.3 * 1.25) * physical.TakenFactor * (1 + 0.075 * 0.8);
        Assert.Equal(expected, dps.TotalDps, 6);
        Assert.Equal(expected, physical.Dps, 6);
    }

    [Fact]
    public void ElementBonus_IsAppliedPerElement_AndConversionCountsBothElements()
    {
        // 武器：100 物理；词缀「+30% 物理伤害」「+50% 火焰伤害」普通元素增伤；100% 物理转化为火焰
        AttackWeaponSnapshot weapon = Weapon();
        BuildAffixList list = ListOf(
            ("武器1 · 测试武器", "前缀 1", "T1", "+30% 物理伤害"),
            ("武器1 · 测试武器", "前缀 2", "T1", "+50% 火焰伤害"),
            ("武器1 · 测试武器", "前缀 3", "T1", "100% 物理伤害转化为火焰伤害"));

        DpsResult dps = Compute(list, AttackSkill, weapon);

        // 130 物理全部转化为 130 火焰；转化后的点伤同时享受物理 +30% 与火焰 +50% 元素增伤 → 130 × 1.8 = 234
        DpsElementResult fire = Assert.Single(dps.Elements);
        Assert.Equal("火焰", fire.Name);
        Assert.Equal(130, fire.BaseFlat, 6);
        Assert.Equal(130 * (1 + 0.30 + 0.50), fire.BaseFlatWithElementBonus, 6);
        Assert.Equal(50, fire.ElementBonusPercent, 6);
        Assert.Equal(1.0, fire.ExtraFactor, 6);
        Assert.Equal(0.70 * 0.70, fire.TakenFactor, 2); // 非物理护甲 50%×60%=30% → 0.70；火抗 30% → 0.70；承伤 ≈ 0.49
        // 暴击期望：武器固有 500 暴击值 → 5%，暴击伤害 150% → 1 + 0.05 × 0.5 = 1.025
        Assert.Equal(1.025, dps.CritExpectation, 6);
        Assert.Equal(234 * 2.0 * fire.TakenFactor * 1.025, dps.TotalDps, 6);
    }

    [Fact]
    public void MonsterMitigation_IsAppliedPerElement()
    {
        // 武器：100 物理 + 局部附加 50 火焰 / 40 冰冷 / 30 闪电 / 20 腐蚀；穿透：护甲减伤 20%、火焰抗性 30%、元素抗性 10%
        AttackWeaponSnapshot weapon = Weapon(local: new[]
        {
            new WeaponAffixText("前缀 1", "该装备附加 50 - 50 点火焰伤害"),
            new WeaponAffixText("前缀 2", "该装备附加 40 - 40 点冰冷伤害"),
            new WeaponAffixText("前缀 3", "该装备附加 30 - 30 点闪电伤害"),
            new WeaponAffixText("前缀 4", "该装备附加 20 - 20 点腐蚀伤害"),
        });
        BuildAffixList list = ListOf(
            ("项链", "前缀 1", "T1", "20% 护甲减伤穿透"),
            ("项链", "前缀 2", "T1", "30% 火焰抗性穿透"),
            ("项链", "前缀 3", "T1", "10% 元素抗性穿透"));

        MonsterMitigationResult monster = MonsterMitigationCalculator.Calculate(
            list, GameConstants.DefaultMonsterArmor, GameConstants.DefaultMonsterResistancePercent);
        // 原始护甲减伤 ≈ 50%：物理 50% − 20% = 30%；非物理 50% × 60% − 20% = 10%
        Assert.Equal(30, monster.PhysicalArmorReductionPercent, 2);
        Assert.Equal(10, monster.NonPhysicalArmorReductionPercent, 2);
        // 穿透后抗性：火焰 30 − (30 + 10) = −10%；冰冷 / 闪电 30 − 10 = 20%；腐蚀 30%
        Assert.Equal(-10, monster.EffectiveResistancePercents[BasicFlatElements.Fire], 2);
        Assert.Equal(20, monster.EffectiveResistancePercents[BasicFlatElements.Cold], 2);
        Assert.Equal(20, monster.EffectiveResistancePercents[BasicFlatElements.Lightning], 2);
        Assert.Equal(30, monster.EffectiveResistancePercents[BasicFlatElements.Erosion], 2);

        DpsResult dps = Compute(list, AttackSkill, weapon, monster: monster);

        Assert.Equal(5, dps.Elements.Count);
        Assert.Equal(monster.DamageTakenFactors[BasicFlatElements.Physical], dps.Elements[BasicFlatElements.Physical].TakenFactor, 9);
        Assert.Equal(monster.DamageTakenFactors[BasicFlatElements.Fire], dps.Elements[BasicFlatElements.Fire].TakenFactor, 9);
        Assert.Equal(monster.DamageTakenFactors[BasicFlatElements.Cold], dps.Elements[BasicFlatElements.Cold].TakenFactor, 9);
        Assert.Equal(monster.DamageTakenFactors[BasicFlatElements.Lightning], dps.Elements[BasicFlatElements.Lightning].TakenFactor, 9);
        Assert.Equal(monster.DamageTakenFactors[BasicFlatElements.Erosion], dps.Elements[BasicFlatElements.Erosion].TakenFactor, 9);
        Assert.Equal(0.70, dps.Elements[BasicFlatElements.Physical].TakenFactor, 2);        // 1 − 30%
        Assert.Equal(0.90 * 1.10, dps.Elements[BasicFlatElements.Fire].TakenFactor, 2);    // 非物理 10% × 负抗性 −10%
        Assert.Equal(0.90 * 0.80, dps.Elements[BasicFlatElements.Cold].TakenFactor, 2);
        Assert.Equal(0.90 * 0.80, dps.Elements[BasicFlatElements.Lightning].TakenFactor, 2);
        Assert.Equal(0.90 * 0.70, dps.Elements[BasicFlatElements.Erosion].TakenFactor, 2);

        // 各元素基础点伤 = 武器基础 × 130% 倍率
        Assert.Equal(130, dps.Elements[BasicFlatElements.Physical].BaseFlat, 6);
        Assert.Equal(65, dps.Elements[BasicFlatElements.Fire].BaseFlat, 6);
        Assert.Equal(52, dps.Elements[BasicFlatElements.Cold].BaseFlat, 6);
        Assert.Equal(39, dps.Elements[BasicFlatElements.Lightning].BaseFlat, 6);
        Assert.Equal(26, dps.Elements[BasicFlatElements.Erosion].BaseFlat, 6);
        // 秒伤 = Σ 各元素 基础点伤 × 速度 2.0 × 承伤系数 × 暴击期望 1.025
        double expected = dps.Elements.Sum(e => e.BaseFlat * e.TakenFactor) * 2.0 * 1.025;
        Assert.Equal(expected, dps.TotalDps, 6);
    }

    [Fact]
    public void ExtraDamage_FiltersBySkillTypeElementAndSkillTags()
    {
        BuildAffixList list = ListOf(
            ("测试", "1", "T1", "额外 +30% 伤害"),
            ("测试", "2", "T1", "额外 +20% 攻击伤害"),
            ("测试", "3", "T1", "额外 +40% 法术伤害"),
            ("测试", "4", "T1", "额外 +25% 元素伤害"),
            ("测试", "5", "T1", "额外 +50% 火焰伤害"),
            ("测试", "6", "T1", "额外 +60% 物理伤害"),
            ("测试", "7", "T1", "额外 +70% 腐蚀伤害"),
            ("测试", "8", "T1", "额外 +80% 冰冷伤害"),
            ("测试", "9", "T1", "额外 +90% 闪电伤害"),
            ("测试", "10", "T1", "额外 +15% 近战伤害"),
            ("测试", "11", "T1", "额外 +35% 投射物伤害"),
            ("测试", "12", "T1", "额外 +45% 持续伤害"),
            ("测试", "13", "T1", "额外 +55% 点燃伤害"),
            ("测试", "14", "T1", "额外 +65% 召唤物伤害"),
            ("测试", "15", "T1", "额外 +5% 击中伤害"));

        // 跃击（攻击 / 近战 / 范围 / 物理）：带「近战」不带「投射物」
        AffixStatCalculator.ExtraDamageFilterResult attack = AffixStatCalculator.ComputeExtraDamageByElement(list, AttackSkill);
        Assert.Equal(1.30 * 1.20 * 1.60 * 1.15 * 1.05, attack.Factors[BasicFlatElements.Physical], 6);
        Assert.Equal(1.30 * 1.20 * 1.25 * 1.50 * 1.15 * 1.05, attack.Factors[BasicFlatElements.Fire], 6);
        Assert.Equal(1.30 * 1.20 * 1.25 * 1.80 * 1.15 * 1.05, attack.Factors[BasicFlatElements.Cold], 6);
        Assert.Equal(1.30 * 1.20 * 1.25 * 1.90 * 1.15 * 1.05, attack.Factors[BasicFlatElements.Lightning], 6);
        Assert.Equal(1.30 * 1.20 * 1.70 * 1.15 * 1.05, attack.Factors[BasicFlatElements.Erosion], 6);
        Assert.Equal(0, attack.DoubleChancePercent, 6);
        Assert.Equal(1.0, attack.DoubleFactor, 6);

        // 五彩魔矢（法术 / 投射物 / 范围 / 物理）：带「投射物」不带「近战」，法术伤害生效、攻击伤害不生效
        AffixStatCalculator.ExtraDamageFilterResult spell = AffixStatCalculator.ComputeExtraDamageByElement(list, SpellSkill);
        Assert.Equal(1.30 * 1.40 * 1.60 * 1.35 * 1.05, spell.Factors[BasicFlatElements.Physical], 6);
        Assert.Equal(1.30 * 1.40 * 1.25 * 1.50 * 1.35 * 1.05, spell.Factors[BasicFlatElements.Fire], 6);
        Assert.Equal(1.30 * 1.40 * 1.70 * 1.35 * 1.05, spell.Factors[BasicFlatElements.Erosion], 6);

        // 双倍几率独立乘区：+50% 几率造成双倍伤害 → 各元素额外乘区再 ×1.5
        BuildAffixList withDouble = ListOf(
            ("测试", "1", "T1", "额外 +30% 伤害"),
            ("测试", "2", "T1", "+50% 几率造成双倍伤害"));
        AffixStatCalculator.ExtraDamageFilterResult doubled = AffixStatCalculator.ComputeExtraDamageByElement(withDouble, AttackSkill);
        Assert.Equal(50, doubled.DoubleChancePercent, 6);
        Assert.Equal(1.5, doubled.DoubleFactor, 6);
        Assert.All(doubled.Factors, f => Assert.Equal(1.30 * 1.5, f, 6));
        // 双倍几率超过 100% 封顶：×2
        BuildAffixList overDouble = ListOf(("测试", "1", "T1", "+80% 双倍伤害几率"), ("测试", "2", "T1", "+70% 双倍伤害几率"));
        Assert.Equal(2.0, AffixStatCalculator.ComputeExtraDamageByElement(overDouble, AttackSkill).DoubleFactor, 6);
    }

    [Fact]
    public void DoubleDamageChance_IsIncludedInDpsExtraFactor()
    {
        AttackWeaponSnapshot weapon = Weapon();
        BuildAffixList list = ListOf(
            ("武器1 · 测试武器", "前缀 1", "T1", "额外 +20% 攻击伤害"),
            ("武器1 · 测试武器", "前缀 2", "T1", "+50% 几率造成双倍伤害"));

        DpsResult dps = Compute(list, AttackSkill, weapon);
        DpsElementResult physical = Assert.Single(dps.Elements);
        Assert.Equal(1.2 * 1.5, physical.ExtraFactor, 6);
        Assert.Equal(130 * 2.0 * 1.2 * 1.5 * physical.TakenFactor * 1.025, dps.TotalDps, 6);
    }

    // ---------- 秒伤数字格式 ----------

    [Theory]
    [InlineData(0, "0")]
    [InlineData(1207, "1,207")]
    [InlineData(99999, "99,999")]
    [InlineData(100000, "10.00万")]
    [InlineData(123456, "12.35万")]
    [InlineData(99999999, "1.00亿")]          // 9999.9999万 四舍五入进位到 10000.00万 → 改用「亿」
    [InlineData(100000000, "1.00亿")]
    [InlineData(123456789, "1.23亿")]
    [InlineData(999999999999, "1.00万亿")]    // 9999.99999999亿 四舍五入进位到 10000.00亿 → 改用「万亿」
    [InlineData(1000000000000, "1.00万亿")]
    [InlineData(1234567890123, "1.23万亿")]
    public void FormatDps_UsesWanYiAndWanyiUnitsWithTwoDecimals(double value, string expected)
    {
        Assert.Equal(expected, DpsCalculator.FormatDps(value));
    }

    [Fact]
    public void FormatDps_HandlesNonPositiveAndInfinity()
    {
        Assert.Equal("0", DpsCalculator.FormatDps(-5));
        Assert.Equal("0", DpsCalculator.FormatDps(double.NaN));
        Assert.Equal("∞", DpsCalculator.FormatDps(double.PositiveInfinity));
    }

    // ---------- 新增行：每秒攻击速度 / 攻击暴击率 / 攻击暴击伤害 ----------

    [Fact]
    public void AttackSpeedRow_UsesSelectedWeaponInherentLocalAndGlobalAffixes()
    {
        AttackWeaponSnapshot weapon = Weapon(speed: "2 攻击速度");
        BuildAffixList list = ListOf(
            ("武器1 · 测试武器", "前缀 1", "T1", "+50% 该装备攻击速度"),      // 武器局部 → 只作用于所选武器基础攻速
            ("武器1 · 测试武器", "前缀 2", "T1", "+30% 攻击速度"),            // 全局普通提高
            ("武器1 · 测试武器", "后缀 1", "T1", "+20% 攻击与施法速度"),      // 全局普通提高（攻击与施法速度）
            ("武器1 · 测试武器", "后缀 2", "T1", "额外 +25% 攻击速度"),        // 额外乘区
            ("武器2 · 其他武器", "前缀 1", "T1", "+100% 该装备攻击速度"));    // 另一把武器的局部攻速 → 不计入

        StatAffixResult row = Row(CalcAffixStatRow.AttackSpeed, list, weapon);
        Assert.Equal("武器基础攻击速度", row.BaseLabel);
        Assert.Equal("2", row.BaseValueText);          // 固有「2 攻击速度」
        Assert.Equal("+50%", row.FlatTotalText);       // 该装备攻击速度（局部）
        Assert.Equal("+50%", row.PercentTotalText);    // 全局普通提高 30 + 20
        Assert.Equal(1.25, row.ExtraFactor, 6);
        Assert.Equal(2.0 * 1.5 * 1.5 * 1.25, row.ResultValue, 6); // 3.0 × 1.5 × 1.25 = 5.625
        Assert.EndsWith(" 次/秒", row.ValueText);
        Assert.StartsWith("5.6", row.ValueText);
        Assert.Equal(4, row.Contributions.Count); // 该装备攻击速度 + 攻击速度 + 攻击与施法速度 + 额外攻击速度
        Assert.Contains(row.Contributions, c => c.Text.Contains("该装备攻击速度") && c.CustomLabel == "该装备攻击速度");
        Assert.DoesNotContain(row.Contributions, c => c.Text.Contains("+100% 该装备攻击速度"));

        // 未装备武器：基础攻击速度按 0 计（全局攻击速度词缀仍被匹配，但结果为 0；武器局部「该装备攻击速度」不适用）
        StatAffixResult noWeapon = Row(CalcAffixStatRow.AttackSpeed, list, weapon: null);
        Assert.Equal(0, noWeapon.ResultValue, 6);
        Assert.Equal("0 次/秒", noWeapon.ValueText);
        Assert.Equal(3, noWeapon.Contributions.Count);
        Assert.DoesNotContain(noWeapon.Contributions, c => c.CustomLabel == "该装备攻击速度");
        Assert.Contains("未装备武器", noWeapon.BaseFormulaText);
    }

    [Fact]
    public void AttackCritRows_UseWeaponInherentCrit_AndAttackLabelsOnly()
    {
        AttackWeaponSnapshot weapon = Weapon(crit: "500 暴击值");
        var weaponGroup = new BuildAffixGroup(
            "装备", "武器1", "武器1 · 测试武器", "", "#FFFFFF",
            new[]
            {
                new BuildAffixLine("固有 1", "", "固有词条", "500 暴击值", IsEmpty: false), // 武器固有暴击值 → 计入基础暴击值，不重复当固定词缀
                new BuildAffixLine("前缀 1", "T1", "测试词缀", "+100 攻击暴击值", IsEmpty: false),
                new BuildAffixLine("前缀 2", "T1", "测试词缀", "+20% 攻击暴击值", IsEmpty: false),
                new BuildAffixLine("前缀 3", "T1", "测试词缀", "额外 +50% 暴击值", IsEmpty: false),
                new BuildAffixLine("前缀 4", "T1", "测试词缀", "+15% 法术暴击值", IsEmpty: false),
                new BuildAffixLine("前缀 5", "T1", "测试词缀", "+30% 暴击伤害", IsEmpty: false),
                new BuildAffixLine("前缀 6", "T1", "测试词缀", "+20% 攻击暴击伤害", IsEmpty: false),
                new BuildAffixLine("前缀 7", "T1", "测试词缀", "+10% 法术暴击伤害", IsEmpty: false),
            });
        var list = new BuildAffixList(new[] { weaponGroup }, Array.Empty<BuildAffixTab>(), 1, weaponGroup.AffixCount, 0);

        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats = AffixStatCalculator.Calculate(list, 0, 0, 0, null, 0, null, weapon);

        StatAffixResult chance = stats[CalcAffixStatRow.AttackCritChance];
        Assert.Equal("武器基础暴击值", chance.BaseLabel);
        Assert.Equal("500", chance.BaseValueText);
        Assert.Equal("+100", chance.FlatTotalText);      // 只含「+100 攻击暴击值」；固有「500 暴击值」不重复计入
        Assert.Equal("+20%", chance.PercentTotalText);   // 只含「+20% 攻击暴击值」；「+15% 法术暴击值」不计入
        Assert.Equal(1.5, chance.ExtraFactor, 6);        // 额外 +50% 暴击值
        // 最终暴击值 = (500 + 100) × (1 + 20%) × 1.5 = 1080 → 暴击率 10.8%
        Assert.Equal(10.8, chance.ResultValue, 6);
        Assert.Equal("10.8%", chance.ValueText);

        StatAffixResult damage = stats[CalcAffixStatRow.AttackCritDamage];
        Assert.Equal("基础暴击伤害", damage.BaseLabel);
        Assert.Equal("150%", damage.BaseValueText);
        Assert.Equal("+50%", damage.PercentTotalText);   // +30% 暴击伤害 + 20% 攻击暴击伤害；法术暴击伤害不计入
        Assert.Equal(200, damage.ResultValue, 6);
        Assert.Equal("200%", damage.ValueText);

        // 未装备武器：基础暴击值 0 → (0 + 100) × 1.2 × 1.5 = 180 → 1.8%
        StatAffixResult noWeapon = AffixStatCalculator.Calculate(list, 0, 0, 0, null, 0, null, weapon: null)[CalcAffixStatRow.AttackCritChance];
        Assert.Equal("0", noWeapon.BaseValueText);
        Assert.Equal(1.8, noWeapon.ResultValue, 6);
        Assert.Contains("未装备武器", noWeapon.BaseFormulaText);

        // 法术暴击率：武器固有「500 暴击值」与「+100 攻击暴击值」都不计入；通用「额外 +50% 暴击值」计入 → (500 + 0) × (1 + 15%) × 1.5 = 862.5 → 8.625%
        StatAffixResult spellChance = stats[CalcAffixStatRow.SpellCritChance];
        Assert.Equal("0", spellChance.FlatTotalText);
        Assert.Equal("+15%", spellChance.PercentTotalText);
        Assert.Equal(1.5, spellChance.ExtraFactor, 6);
        Assert.Equal(8.625, spellChance.ResultValue, 6);
        Assert.Equal("8.63%", spellChance.ValueText);
        // 法术暴击伤害计通用「+30% 暴击伤害」+「+10% 法术暴击伤害」（排除攻击暴击伤害）→ 150% + 30% + 10% = 190%
        Assert.Equal(190, stats[CalcAffixStatRow.SpellCritDamage].ResultValue, 6);
    }

    [Fact]
    public void Multistrike_SplitsIntoHitFactorAndFrequencyFactor()
    {
        AttackWeaponSnapshot weapon = Weapon();
        BuildAffixList list = ListOf();
        BasicFlatDamageResult flat = BasicFlatDamageCalculator.Calculate(list, AttackSkill, 1, weapon);
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats = AffixStatCalculator.Calculate(list, 0, 0, 0, AttackSkill, 1, null, weapon);
        MonsterMitigationResult mm = MonsterMitigationCalculator.Calculate(list, GameConstants.DefaultMonsterArmor, GameConstants.DefaultMonsterResistancePercent);

        DpsResult baseline = DpsCalculator.Calculate(list, AttackSkill, 1, weapon, flat, stats, mm);
        DpsResult boosted = DpsCalculator.Calculate(list, AttackSkill, 1, weapon, flat, stats, mm,
            multistrikeHitFactor: 1.25, multistrikeFrequencyFactor: 1.8);

        // 每次击中 × 每击倍率；每秒频率 × 频率倍率；每秒击中 = 每次击中 × 每秒频率
        Assert.Equal(baseline.HitDamage * 1.25, boosted.HitDamage, 6);
        Assert.Equal(baseline.Speed * 1.8, boosted.FrequencyPerSecond, 6);
        Assert.Equal(baseline.TotalDps * 1.25 * 1.8, boosted.TotalDps, 6);
        Assert.Equal(boosted.TotalDps, boosted.HitDamage * boosted.FrequencyPerSecond, 6);
    }
}
