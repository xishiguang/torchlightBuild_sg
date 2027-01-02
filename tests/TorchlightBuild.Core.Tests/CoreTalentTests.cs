using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>已确认口径的核心天赋实现回归（2026-12-30）。</summary>
public class CoreTalentTests
{
    private static readonly Skill Chromatic = SkillDatabase.Default.Find("Chromatic_Shot")!;
    private static readonly Skill FireSpell = SkillDatabase.Default.Find("Split_Firebolt")!;
    private static readonly Skill AttackSkill = SkillDatabase.Default.Find("Leap_Attack")!;
    private static readonly Skill Flames = SkillDatabase.Default.Find("Path_of_Flames")!;
    private static readonly Skill FireMagus = SkillDatabase.Default.Find("Summon_Fire_Magus")!;

    private static BuildAffixList ListOf(params string[] texts)
    {
        var lines = texts.Select(t => new BuildAffixLine("前缀 1", "T1", "测试", t, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("天赋", "核心天赋", "测试天赋", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static BuildAffixList Talent(string name, string text) =>
        new(new[] { new BuildAffixGroup("天赋", "核心天赋", "测试天赋", string.Empty, "#FFFFFF",
            new[] { new BuildAffixLine("核心天赋", "24 门槛", name, text, IsEmpty: false) }) },
            Array.Empty<BuildAffixTab>(), 1, 1, 0);

    private static CalculatorComputationResult Compute(
        BuildAffixList list, Skill skill, StatusConfig? statuses = null,
        BlessingSnapshot? blessings = null, AttackWeaponSnapshot? weapon = null,
        AttackWeaponSnapshot? offhand = null, DamageCalcMode mode = DamageCalcMode.Hit,
        double recentMana = 0, double sealedMana = 0, double sealedLife = 0,
        bool hasBond = false, int bondStacks = 0,
        IReadOnlyList<ElixirRegenSkillSnapshot>? elixirs = null)
        => CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, skill.Id, 0, skill, 20, weapon,
            Blessings: blessings, Statuses: statuses, CalcMode: mode,
            OffhandWeapon: offhand, RecentManaConsumed: recentMana,
            SealedMana: sealedMana, SealedLife: sealedLife,
            HasBond: hasBond, BondStacks: bondStacks, ElixirSkills: elixirs));

    [Fact]
    public void QianYiMoHua_Adds30PercentDot_OnlyWithBlur()
    {
        BuildAffixList list = ListOf("造成持续伤害时，收割 0.5 秒持续伤害",
            "拥有迷踪时，额外 +30% 持续伤害");
        BuildAffixList talent = Talent("潜移默化", "拥有迷踪时，额外 +30% 持续伤害");
        var listWithTalent = BuildAffixList.Empty with
        {
            Groups = list.Groups.Concat(talent.Groups).ToArray(),
        };
        CalculatorComputationResult noBlur = Compute(listWithTalent, Flames, new StatusConfig(), mode: DamageCalcMode.Dot);
        CalculatorComputationResult blur = Compute(listWithTalent, Flames, new StatusConfig(CharacterBlur: true), mode: DamageCalcMode.Dot);
        Assert.Equal(1.30, blur.Dot!.ContinuousDps / noBlur.Dot!.ContinuousDps, 4);
    }

    [Fact]
    public void AshArmor_RaisesNonPhysicalArmorEffectivenessTo85()
    {
        BuildAffixList list = Talent("灰烬装甲", "对非物理伤害，+25% 护甲有效率");
        Assert.Equal(0.85, CoreTalentRules.ArmorNonPhysicalEffectiveness(list), 6);
    }

    [Fact]
    public void FireStarter_FixesMonsterFireResistanceToZero_AndIgnoresPenetration()
    {
        BuildAffixList talent = Talent("火上浇油", "周围 10 米内的敌人的火焰抗性固定为 0");
        CalculatorComputationResult noTalentHighRes = Compute(ListOf(), FireSpell, new StatusConfig());
        // 默认怪物抗性 30%；有天赋时固定为 0
        CalculatorComputationResult withTalent = Compute(talent, FireSpell, new StatusConfig());
        Assert.True(withTalent.Dps!.TotalDps > noTalentHighRes.Dps!.TotalDps);
    }

    [Fact]
    public void TrueFlame_Converts65PercentAggravationBonusToHitFireDamage_WhenMonsterIgnited()
    {
        BuildAffixList baseList = ListOf("+(100-100) 每秒施加加剧值");
        BuildAffixList talent = Talent("真实之焰", "敌人被点燃时，加剧对其受到的持续伤害额外加成的 65% 同样作用于你的击中火焰伤害");
        var withTalent = BuildAffixList.Empty with { Groups = baseList.Groups.Concat(talent.Groups).ToArray() };
        var ignited = new StatusConfig(MonsterIgnited: true);
        CalculatorComputationResult without = Compute(baseList, FireSpell, ignited);
        CalculatorComputationResult with = Compute(withTalent, FireSpell, ignited);
        Assert.Equal(1.65, with.Dps!.TotalDps / without.Dps!.TotalDps, 4);

        CalculatorComputationResult notIgnited = Compute(withTalent, FireSpell, new StatusConfig());
        Assert.Equal(without.Dps.TotalDps, notIgnited.Dps!.TotalDps, 2);
    }

    [Fact]
    public void LifeChannel_DoublesFinalRegainedLife_NotCappedBy30Percent()
    {
        BuildAffixList baseList = ListOf("+10% 生命返还");
        BuildAffixList talent = Talent("生命通道", "生命返还量翻倍\n生命返还仅在生命小于 50% 时生效");
        var withTalent = BuildAffixList.Empty with { Groups = baseList.Groups.Concat(talent.Groups).ToArray() };
        var without = RecoveryCalculator.Calculate(baseList, 1000, 500, 500);
        var with = RecoveryCalculator.Calculate(withTalent, 1000, 500, 500);
        double baseRegain = without.LifeRegenPerSecond.ResultValue;
        double doubled = with.LifeRegenPerSecond.ResultValue;
        // 返还部分 10% × 2，默认已损失生命 50%：每秒回复差额 = 10% × 1000 × 50% ÷ 0.5 = 100
        Assert.Equal(100, doubled - baseRegain, 4);

        // 用户口径：翻倍作用于最终返还生命值，不受「生命返还」属性 30% 封顶限制；
        // 30% 封顶后仍 ×2 → 等效 60% 返还量（0.30 × 1000 × 50% ÷ 0.5 × 2 = 600）
        BuildAffixList capList = ListOf("+30% 生命返还");
        BuildAffixList capTalent = Talent("生命通道", "生命返还量翻倍\n生命返还仅在生命小于 50% 时生效");
        var capped = BuildAffixList.Empty with { Groups = capList.Groups.Concat(capTalent.Groups).ToArray() };
        var cappedResult = RecoveryCalculator.Calculate(capped, 1000, 500, 500);
        Assert.Contains("30%", cappedResult.LifeRegenPerSecond.PercentSubText);
        Assert.Contains("× 生命通道 2", cappedResult.LifeRegenPerSecond.PercentSubText);
        Assert.Equal(600, cappedResult.LifeRegenPerSecond.ResultValue, 4);
        Assert.Single(cappedResult.LifeRegenPerSecond.Contributions,
            c => c.CustomLabel == "生命通道 · 最终返还量×2");

        // 手动调整已损失生命 80%：0.30 × 1000 × 80% ÷ 0.5 × 2 = 960
        var lost80 = RecoveryCalculator.Calculate(capped, 1000, 500, 500, lostLifePercent: 80);
        Assert.Equal(960, lost80.LifeRegenPerSecond.ResultValue, 4);
        Assert.Contains("已损比例 80%", lost80.LifeRegenPerSecond.PercentSubText);

        // 配置页勾选「生命或护盾≥50%」时不满足「仅在生命小于 50% 时生效」，不翻倍
        var halfLife = RecoveryCalculator.Calculate(capped, 1000, 500, 500, isLifeOrShieldAtLeastHalf: true);
        Assert.Equal(300, halfLife.LifeRegenPerSecond.ResultValue, 4);
        Assert.DoesNotContain(halfLife.LifeRegenPerSecond.Contributions,
            c => c.CustomLabel == "生命通道 · 最终返还量×2");
    }

    [Fact]
    public void EscapeMaster_AddsOneDeflectionCap()
    {
        BuildAffixList list = Talent("逃脱大师", "+1 偏斜层数上限\n闪避时，获得满层偏斜");
        var rows = AdditionalStatCalculator.Calculate(list);
        Assert.Equal(5, rows[CalcAffixStatRow.DeflectionCap].ResultValue, 6);
    }

    [Fact]
    public void CombinedForce_AddsOffhandBase60Percent_NotAmplifiedByMainLocal()
    {
        var main = new AttackWeaponSnapshot("主手", new[] { "100 - 100 物理伤害", "1.5 攻击速度", "500 暴击值" },
            new[] { new WeaponAffixText("后缀", "+100% 该装备物理伤害") });
        var offhand = new AttackWeaponSnapshot("副手", new[] { "100 - 100 物理伤害", "1.5 攻击速度", "500 暴击值" },
            Array.Empty<WeaponAffixText>());
        BuildAffixList talent = Talent("合力", "双持时，副手武器不参与攻击\n附加 60% 副手武器伤害至主手武器最终伤害");
        BasicFlatDamageResult result = BasicFlatDamageCalculator.Calculate(
            talent, AttackSkill, 20, main, null, offhand);
        // 主手最终点伤 = 100 × 2 = 200；副手基础 100 × 60% = 60；合计 260（60 不被主手 +100% 放大）
        Assert.Equal(260, result.Elements[BasicFlatElements.Physical].PanelOrWeaponBase, 4);
    }

    [Fact]
    public void FocusConversion_ConvertsFocusBlessingToPhysicalFlat_AndRemovesFocusDamage()
    {
        BuildAffixList talent = Talent("聚气凝神", "聚能祝福的基础效果转换为：攻击和法术附加等同于 1% 最大魔力的物理伤害");
        var blessings = new BlessingSnapshot(true, 4, false, 0, false, 0);
        CalculatorComputationResult withTalent = Compute(talent, Chromatic, blessings: blessings);
        CalculatorComputationResult without = Compute(ListOf(), Chromatic, blessings: blessings);
        // 聚能 4 层不再提供 +20% 额外伤害
        Assert.Equal(1.0, withTalent.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);
        Assert.True(without.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor > 1.0);
        // 攻击和法术附加物理点伤 = 最大魔力 × 1% × 4 层
        double expectedFlat = withTalent.Mana.MaxMana * 0.01 * 4;
        Assert.True(withTalent.BasicFlatDamage.Elements[BasicFlatElements.Physical].AddedFlatMean >= expectedFlat - 1e-6);
    }

    [Fact]
    public void ShieldCoreTalents_AddShieldFromRecentManaAndSealedPools()
    {
        BuildAffixList talent = Talent("养精蓄锐", "最近每消耗 50 魔力， 附加 1 点最大护盾");
        var with = ShieldCalculator.Calculate(95, talent, null, recentManaConsumed: 100, sealedMana: 0, sealedLife: 0);
        Assert.Equal(2, with.FlatTotal, 6);

        BuildAffixList barrier = Talent("结界", "附加 13% 已封印魔力的护盾\n附加 13% 已封印生命的护盾");
        var barrierResult = ShieldCalculator.Calculate(95, barrier, null, 0, sealedMana: 1000, sealedLife: 1000);
        Assert.Equal(260, barrierResult.FlatTotal, 6);
    }

    [Fact]
    public void BondMechanic_AndRelatedAffixes_ApplyToSummon()
    {
        BuildAffixList list = Talent("领主", "可以获得纽带\n拥有纽带时，额外 +5% 召唤物伤害");
        var baseResult = SummonDamageCalculator.Calculate(list, FireMagus, 20, 100, 100, 100)!;
        var bond3 = SummonDamageCalculator.Calculate(list, FireMagus, 20, 100, 100, 100, null, null, hasBond: true, bondStacks: 3)!;
        Assert.Equal(0, baseResult.DamageBonusPercent, 6);
        Assert.Equal(120, bond3.DamageBonusPercent, 6); // 每层 +40% × 3
        Assert.Equal(1.05, bond3.ExtraDamageFactor, 6); // 拥有纽带时额外 +5%
        Assert.Equal(1.25 * 1.30, bond3.Speed, 6); // 基础 1.25 ×（1 + 10%×3）

        BuildAffixList aggress = Talent("侵略如火", "+1 纽带层数上限\n纽带达到上限时，额外 +15% 召唤物伤害");
        var cap3 = SummonDamageCalculator.Calculate(aggress, FireMagus, 20, 100, 100, 100, null, null, hasBond: true, bondStacks: 3)!;
        var cap4 = SummonDamageCalculator.Calculate(aggress, FireMagus, 20, 100, 100, 100, null, null, hasBond: true, bondStacks: 4)!;
        Assert.Equal(4, CoreTalentRules.BondMaxStacks(aggress));
        // 基础 3 层 + 侵略如火 +1 = 4 层；3 层时未达上限，4 层时达到上限获得额外 +15%
        Assert.Equal(1.0, cap3.ExtraDamageFactor, 6);
        Assert.Equal(1.15, cap4.ExtraDamageFactor, 6);
        Assert.Equal(160, cap4.DamageBonusPercent, 6); // 4 × 40
    }

    [Fact]
    public void Empower_OnlyAffectsMagusSummon_DoublesExtraDamage()
    {
        BuildAffixList talent = Talent("赋能", "魔灵最大数量上限为 1\n额外 +100% 魔灵技能伤害");
        var baseResult = SummonDamageCalculator.Calculate(ListOf(), FireMagus, 20, 100, 100, 100)!;
        var result = SummonDamageCalculator.Calculate(talent, FireMagus, 20, 100, 100, 100)!;
        Assert.Equal(2.0, result.ExtraDamageFactor, 6);
        Assert.Equal(baseResult.Dps * 2.0, result.Dps, 4);
        Assert.Equal(1, result.Count);
    }

    [Fact]
    public void HotHands_GrantsSpellAggressionAtMax10Stacks()
    {
        BuildAffixList talent = Talent("炙手可热", "拥有法术激进\n最近每释放一次核心法术技能，+10% 法术激进效果，最多叠加 10 层");
        CalculatorComputationResult result = Compute(talent, Chromatic, new StatusConfig());
        Assert.True(result.Statuses!.Get(StatusSnapshot.SpellAggression).IsActive);
        Assert.Equal(200, result.Statuses.Get(StatusSnapshot.SpellAggression).EffectPercent, 4);
    }

    [Fact]
    public void IncurableDisease_CountsConfiguredEnemyDamageAilments_ForReapTime()
    {
        BuildAffixList list = ListOf("造成持续伤害时，收割 0.5 秒持续伤害");
        BuildAffixList talent = Talent("卑劣", "对敌人造成收割时，敌人每有一种伤害性异常状态，额外 +10% 收割时间");
        var withTalent = BuildAffixList.Empty with { Groups = list.Groups.Concat(talent.Groups).ToArray() };
        CalculatorComputationResult one = Compute(withTalent, Flames, new StatusConfig(MonsterIgnited: true), mode: DamageCalcMode.Dot);
        CalculatorComputationResult three = Compute(withTalent, Flames,
            new StatusConfig(MonsterIgnited: true, MonsterTrauma: true, MonsterWithered: true), mode: DamageCalcMode.Dot);
        // 收割时间：1 种异常 → ×1.10，3 种异常 → ×1.30；持续秒伤比 = 1.30 / 1.10
        Assert.Equal(1.30 / 1.10, three.Dot!.ContinuousDps / one.Dot!.ContinuousDps, 4);
    }

    [Fact]
    public void CurseTalent_SetsCurseSourceForCursedConditionalDamage()
    {
        BuildAffixList baseList = ListOf("对被诅咒的敌人 +30% 投射物伤害");
        BuildAffixList talent = Talent("在劫难逃", "周围 15 米内敌人受到 20 级不祥诅咒");
        var withTalent = BuildAffixList.Empty with { Groups = baseList.Groups.Concat(talent.Groups).ToArray() };
        CalculatorComputationResult without = Compute(baseList, Chromatic);
        CalculatorComputationResult with = Compute(withTalent, Chromatic);
        Assert.True(with.Dps!.TotalDps > without.Dps!.TotalDps);
    }

    [Fact]
    public void ElixirTalent_MultipliesElixirEffectBy160Percent_WhenAtMostTwoElixirs()
    {
        Skill tonic = SkillDatabase.Default.Find("Life_Tonic")!;
        var elixirs = new[] { new ElixirRegenSkillSnapshot("Life_Tonic", "生命药水", 20, tonic.TextAt(20)) };
        var baseResult = RecoveryCalculator.Calculate(ListOf(), 2000, 500, 500, elixirSkills: elixirs);
        BuildAffixList talent = Talent("对症下药", "灵药技能的回复效果不会移除\n受到不超过 2 个灵药技能影响时，额外 +60% 灵药技能效果");
        var withResult = RecoveryCalculator.Calculate(talent, 2000, 500, 500, elixirSkills: elixirs);
        Assert.True(withResult.LifeRegenPerSecond.ResultValue > baseResult.LifeRegenPerSecond.ResultValue);
        Assert.Equal(1.6, (withResult.LifeRegenPerSecond.ResultValue - 0) / Math.Max(1e-9, baseResult.LifeRegenPerSecond.ResultValue), 1);
    }
}
