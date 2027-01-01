using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 技能自带词缀（2027-01-01）：所选主动技能描述中「该技能 …」无条件自指修饰行（该技能额外 +N% 攻击速度 /
/// 该技能 +N% 伤害 / 该技能额外 +N% 凋零伤害 / 该技能 +N% 凋零几率 / 该技能附加 X-Y 基础凋零伤害 /
/// 该技能 +N% 技能范围 / 该技能额外 +N% 持续时间 / 移速换算额外攻速 / 该技能 +N% 斩击几率）由
/// <see cref="SkillInnateAffixResolver"/> 解析，并在计算页代入属性行、直击伤害与持续伤害。
/// 带条件前缀（每次加成使 / 消耗破击蓄能时 / 每层增益 / 每 N 秒 等）的行不按无条件自带词缀计入；
/// 第三批（2027-01-01）起同名词缀「该技能引导时， -N% 移动速度」与「每 +1 额外引导层数上限，该技能额外 N% 伤害」按固定口径解析。
/// </summary>
public class SkillInnateAffixTests
{
    private static Skill Active(string id) => SkillDatabase.Default.Find(id)!;

    private static AttackWeaponSnapshot Weapon()
        => new("测试武器", new[] { "100 - 100 物理伤害", "500 暴击值", "2 攻击速度" }, Array.Empty<WeaponAffixText>());

    private static BuildAffixList ListOf(params (string Slot, string Badge, string Text)[] lines)
    {
        var group = new BuildAffixGroup(
            SourceTab: "装备",
            SourceBadge: "测试",
            ItemTitle: "测试装备",
            ItemSubtitle: "",
            AccentHex: "#FFFFFF",
            Lines: lines.Select(l => new BuildAffixLine(l.Slot, l.Badge, "测试词缀", l.Text, IsEmpty: false)).ToList());
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, group.AffixCount, 0);
    }

    private static Skill MakeSkill(string text, params string[] tags)
        => new("Test_Innate", "测试技能", SkillKind.Active,
            new[] { "主动" }.Concat(tags).ToArray(), text, text);

    private static IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> Stats(
        BuildAffixList list, Skill? skill, int level, AttackWeaponSnapshot? weapon = null,
        SkillInnateAffixResult? skillInnate = null)
        => AffixStatCalculator.Calculate(list, 0, 0, 0, skill, level, null, weapon, skillInnate: skillInnate);

    private static DotCalculationResult Dot(
        BuildAffixList list, Skill skill, int level,
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult>? stats = null,
        SkillInnateAffixResult? skillInnate = null, DamageCalcMode mode = DamageCalcMode.Dot)
        => DotDamageCalculator.Calculate(list, skill, level, null, 0, 0, 0,
            stats ?? Stats(list, skill, level, null, null), calcMode: mode, skillInnate: skillInnate);

    private static double Dps(
        BuildAffixList list, Skill skill, int level, AttackWeaponSnapshot weapon,
        SkillInnateAffixResult? skillInnate)
    {
        BasicFlatDamageResult flat = BasicFlatDamageCalculator.Calculate(list, skill, level, weapon);
        var stats = Stats(list, skill, level, weapon, skillInnate);
        MonsterMitigationResult mitigation = MonsterMitigationCalculator.Calculate(
            list, GameConstants.DefaultMonsterArmor, GameConstants.DefaultMonsterResistancePercent);
        return DpsCalculator.Calculate(list, skill, level, weapon, flat, stats, mitigation, skillInnate: skillInnate).TotalDps;
    }

    // ---------- 解析器 ----------

    [Fact]
    public void Resolve_NullOrNonActiveSkill_ReturnsNone()
    {
        SkillInnateAffixResult none = SkillInnateAffixResolver.Resolve(null, 1);
        Assert.False(none.HasSkill);
        Assert.False(none.HasAnyEffect);
        Assert.Empty(none.Entries);

        Skill support = SkillDatabase.Default.ByKind(SkillKind.Support)[0];
        Skill passive = SkillDatabase.Default.ByKind(SkillKind.Passive)[0];
        Assert.False(SkillInnateAffixResolver.Resolve(support, 1).HasSkill);
        Assert.False(SkillInnateAffixResolver.Resolve(passive, 1).HasSkill);
        Assert.False(SkillInnateAffixResolver.Resolve(passive, 1).HasAnyEffect);
    }

    [Fact]
    public void Resolve_Whirlwind_ExtraAttackSpeedAndChannelMoveSpeed_IgnoreOtherConditionalLines()
    {
        SkillInnateAffixResult result = SkillInnateAffixResolver.Resolve(Active("Whirlwind"), 1);
        // 无条件自带词缀 + 第三批同名词缀「该技能引导时， -N% 移动速度」+ 第五批机制说明「该技能引导时可以移动」共 3 条。
        Assert.Equal(3, result.Entries.Count);
        SkillInnateEffectEntry mechanic = Assert.Single(result.Entries, e => e.Effect == SkillInnateEffect.MechanicNote);
        Assert.Equal("该技能引导时可以移动", mechanic.Contribution.Text);
        Assert.Equal(0, mechanic.Contribution.TotalValue, 6);
        SkillInnateEffectEntry entry = Assert.Single(result.Entries, e => e.Effect == SkillInnateEffect.ExtraAttackSpeed);
        Assert.Equal(100, entry.Contribution.TotalValue, 6);
        Assert.Equal(StatAffixContributionKind.Extra, entry.Contribution.Kind);
        Assert.Equal("技能", entry.Contribution.SourceTab);
        Assert.Equal("技能自带", entry.Contribution.CustomLabel);
        Assert.Equal(2.0, result.Factor(SkillInnateEffect.ExtraAttackSpeed), 6);
        Assert.False(result.HasMoveSpeedConversion);
        // 「该技能引导时， -30% 移动速度」（2027-01-01 第三批，与摄念夺识 / 环绕飞刃同名共用）→ 移动速度普通百分比 -30。
        SkillInnateEffectEntry channel = Assert.Single(result.Entries, e => e.Effect == SkillInnateEffect.ChannelMoveSpeed);
        Assert.Equal(-30, channel.Contribution.TotalValue, 6);
        Assert.Equal(StatAffixContributionKind.Percent, channel.Contribution.Kind);
        // 其余条件行（引导层数相关 / 引导达到上限触发等）仍不解析为无条件自带词缀。
        Assert.Empty(result.ContributionsOf(SkillInnateEffect.NormalAttackSpeed));
        Assert.Empty(result.ContributionsOf(SkillInnateEffect.NormalDamage));
        Assert.Empty(result.ContributionsOf(SkillInnateEffect.ExtraDamage));
    }

    [Fact]
    public void Resolve_Blink_CooldownRecoveryExtra_ScalesWithLevel()
    {
        Skill blink = Active("Blink");
        SkillInnateAffixResult lv1 = SkillInnateAffixResolver.Resolve(blink, 1);
        // 第五批机制说明「该技能和部分位移技能共享冷却时间」不产生数值。
        SkillInnateEffectEntry shared = Assert.Single(lv1.Entries, e => e.Effect == SkillInnateEffect.MechanicNote);
        Assert.Equal("该技能和部分位移技能共享冷却时间", shared.Contribution.Text);
        Assert.Equal(0, shared.Contribution.TotalValue, 6);
        SkillInnateEffectEntry e1 = Assert.Single(lv1.Entries, e => e.Effect == SkillInnateEffect.CooldownRecovery);
        Assert.Equal(SkillInnateEffect.CooldownRecovery, e1.Effect);
        Assert.Equal(StatAffixContributionKind.Extra, e1.Contribution.Kind);
        Assert.Equal(5, e1.Contribution.TotalValue, 6);
        Assert.Equal(1.05, lv1.Factor(SkillInnateEffect.CooldownRecovery), 6);

        SkillInnateAffixResult lv21 = SkillInnateAffixResolver.Resolve(blink, 21);
        SkillInnateEffectEntry e21 = Assert.Single(lv21.Entries, e => e.Effect == SkillInnateEffect.CooldownRecovery);
        Assert.Equal(25, e21.Contribution.TotalValue, 6);
        Assert.Equal(1.25, lv21.Factor(SkillInnateEffect.CooldownRecovery), 6);
    }

    [Fact]
    public void Resolve_LeapAttack_NegativeExtraSpeedAndMoveSpeedConversion_ParsedSeparatelyFromConditionalBonus()
    {
        SkillInnateAffixResult result = SkillInnateAffixResolver.Resolve(Active("Leap_Attack"), 1);
        SkillInnateEffectEntry entry = Assert.Single(result.Entries, e => e.Effect != SkillInnateEffect.MechanicNote);
        Assert.Equal(SkillInnateEffect.ExtraAttackSpeed, entry.Effect);
        Assert.Equal(-40, entry.Contribution.TotalValue, 6);
        Assert.Equal(0.6, result.Factor(SkillInnateEffect.ExtraAttackSpeed), 6);

        Assert.True(result.HasMoveSpeedConversion);
        Assert.Equal(75, result.MoveSpeedConversionRatioPercent, 6);
        Assert.Equal(60, result.MoveSpeedConversionCapPercent, 6);

        // 「每次加成使该技能 +20% 伤害 / +10% 技能范围」等条件行不计入；
        // 「该技能每 4 秒获得一次破击蓄能」第六批起登记为机制说明（数值 0）。
        Assert.Empty(result.ContributionsOf(SkillInnateEffect.NormalDamage));
        Assert.Empty(result.ContributionsOf(SkillInnateEffect.SkillRange));
        Assert.Single(result.Entries, e => e.Effect == SkillInnateEffect.MechanicNote
            && e.Contribution.Text == "该技能每 4 秒获得一次破击蓄能");
    }

    [Fact]
    public void Resolve_AilmentChance_WithFlatTail_AndStandaloneFlat()
    {
        SkillInnateAffixResult sin = SkillInnateAffixResolver.Resolve(Active("Sin_of_the_Fallen"), 1);
        Assert.Equal(2, sin.Entries.Count);
        Assert.Equal(100, sin.Sum(SkillInnateEffect.WitherChance), 6);
        Assert.Equal(5, sin.Sum(SkillInnateEffect.AddedWitherFlat), 6);
        SkillInnateEffectEntry chance = sin.Entries.Single(e => e.Effect == SkillInnateEffect.WitherChance);
        SkillInnateEffectEntry flat = sin.Entries.Single(e => e.Effect == SkillInnateEffect.AddedWitherFlat);
        Assert.Equal(StatAffixContributionKind.Percent, chance.Contribution.Kind);
        Assert.Equal(StatAffixContributionKind.BaseDamage, flat.Contribution.Kind);
        Assert.Equal("技能自带", chance.Contribution.CustomLabel);
        Assert.Equal("技能自带", flat.Contribution.CustomLabel);

        // 凋零刺击：「该技能 +20% 凋零几率」+「该技能附加 5-5 基础凋零伤害」；条件增益行（每层增益使该技能额外 +3% 腐蚀伤害）不计入。
        SkillInnateAffixResult wilt = SkillInnateAffixResolver.Resolve(Active("Wilt_Spike"), 1);
        Assert.Equal(2, wilt.Entries.Count(e => e.Effect != SkillInnateEffect.MechanicNote));
        Assert.Equal(20, wilt.Sum(SkillInnateEffect.WitherChance), 6);
        Assert.Equal(5, wilt.Sum(SkillInnateEffect.AddedWitherFlat), 6);

        // 侵蚀弹：「该技能 +30% 凋零几率」「该技能额外 +30% 凋零伤害」。
        SkillInnateAffixResult corrosive = SkillInnateAffixResolver.Resolve(Active("Corrosive_Shot"), 1);
        Assert.Equal(30, corrosive.Sum(SkillInnateEffect.WitherChance), 6);
        Assert.Equal(30, corrosive.Sum(SkillInnateEffect.WitherExtraDamage), 6);
        Assert.Equal(1.3, corrosive.Factor(SkillInnateEffect.WitherExtraDamage), 6);

        // 燃烧射击：「该技能额外 +30% 点燃伤害」「该技能 +25% 点燃几率」。
        SkillInnateAffixResult burning = SkillInnateAffixResolver.Resolve(Active("Burning_Shot"), 1);
        Assert.Equal(30, burning.Sum(SkillInnateEffect.IgniteExtraDamage), 6);
        Assert.Equal(25, burning.Sum(SkillInnateEffect.IgniteChance), 6);

        // 双重突刺：「该技能 +20% 创伤几率」。
        SkillInnateAffixResult thrusts = SkillInnateAffixResolver.Resolve(Active("Double_Thrusts"), 1);
        Assert.Equal(20, thrusts.Sum(SkillInnateEffect.TraumaChance), 6);

        // 火箭跳：「该技能 +20% 点燃几率」+ 移速换算攻速。
        SkillInnateAffixResult rocket = SkillInnateAffixResolver.Resolve(Active("Rocket_Jump"), 1);
        Assert.Equal(20, rocket.Sum(SkillInnateEffect.IgniteChance), 6);
        Assert.True(rocket.HasMoveSpeedConversion);
        Assert.Equal(75, rocket.MoveSpeedConversionRatioPercent, 6);
        Assert.Equal(60, rocket.MoveSpeedConversionCapPercent, 6);
    }

    [Fact]
    public void Resolve_Ominous_RangeAndExtraDuration_ScaleWithLevel()
    {
        Skill ominous = Active("Ominous");
        SkillInnateAffixResult lv1 = SkillInnateAffixResolver.Resolve(ominous, 1);
        Assert.Equal(21, lv1.Sum(SkillInnateEffect.SkillRange), 6);
        Assert.Equal(21, lv1.Sum(SkillInnateEffect.SkillEffectDuration), 6);
        SkillInnateEffectEntry duration = lv1.Entries.Single(e => e.Effect == SkillInnateEffect.SkillEffectDuration);
        Assert.Equal(StatAffixContributionKind.Extra, duration.Contribution.Kind);
        Assert.Equal(1.21, lv1.Factor(SkillInnateEffect.SkillEffectDuration), 6);

        SkillInnateAffixResult lv21 = SkillInnateAffixResolver.Resolve(ominous, 21);
        Assert.Equal(41, lv21.Sum(SkillInnateEffect.SkillRange), 6);
        Assert.Equal(41, lv21.Sum(SkillInnateEffect.SkillEffectDuration), 6);
        Assert.Equal(1.41, lv21.Factor(SkillInnateEffect.SkillEffectDuration), 6);
    }

    [Fact]
    public void Resolve_GenericSelfLines_NormalAndExtraDamage_CastSpeed_Duration_AndFlat()
    {
        Skill skill = MakeSkill(string.Join("\n",
            "该技能 +50% 伤害",
            "该技能额外 +20% 伤害",
            "该技能 +40% 施法速度",
            "该技能额外 +10% 施法速度",
            "该技能 -15% 持续时间",
            "该技能附加 7 - 9 基础创伤伤害",
            "该技能额外 +25% 创伤伤害",
            "该技能 +30% 创伤几率",
            "该技能消耗破击蓄能时，+100% 伤害",
            "每次加成使该技能 +20% 伤害",
            "该技能每 4 秒获得一次破击蓄能"));
        SkillInnateAffixResult result = SkillInnateAffixResolver.Resolve(skill, 1);

        Assert.Equal(50, result.Sum(SkillInnateEffect.NormalDamage), 6);
        Assert.Equal(1.2, result.Factor(SkillInnateEffect.ExtraDamage), 6);
        Assert.Equal(40, result.Sum(SkillInnateEffect.NormalCastSpeed), 6);
        Assert.Equal(1.1, result.Factor(SkillInnateEffect.ExtraCastSpeed), 6);
        Assert.Equal(-15, result.Sum(SkillInnateEffect.SkillEffectDuration), 6);
        Assert.Equal(StatAffixContributionKind.Percent, result.Entries.Single(e => e.Effect == SkillInnateEffect.SkillEffectDuration).Contribution.Kind);
        Assert.Equal(8, result.Sum(SkillInnateEffect.AddedTraumaFlat), 6); // (7 + 9) / 2
        Assert.Equal(1.25, result.Factor(SkillInnateEffect.TraumaExtraDamage), 6);
        Assert.Equal(30, result.Sum(SkillInnateEffect.TraumaChance), 6);
        // 条件行不产生数值条目：合计 8 条无条件词缀 + 1 条机制说明（「该技能每 4 秒获得一次破击蓄能」，第六批登记，数值 0）。
        Assert.Equal(9, result.Entries.Count);
        SkillInnateEffectEntry note = Assert.Single(result.Entries, e => e.Effect == SkillInnateEffect.MechanicNote);
        Assert.Equal(0, note.Contribution.TotalValue, 6);
    }

    // ---------- 属性行代入 ----------

    [Fact]
    public void AffixStats_Whirlwind_ExtraAttackSpeed_DoublesWeaponAttackSpeed()
    {
        Skill whirlwind = Active("Whirlwind");
        AttackWeaponSnapshot weapon = Weapon();
        SkillInnateAffixResult innate = SkillInnateAffixResolver.Resolve(whirlwind, 1);

        StatAffixResult without = Stats(BuildAffixList.Empty, whirlwind, 1, weapon, null)[CalcAffixStatRow.AttackSpeed];
        StatAffixResult with = Stats(BuildAffixList.Empty, whirlwind, 1, weapon, innate)[CalcAffixStatRow.AttackSpeed];

        Assert.Equal(2.0, with.ExtraFactor, 6);
        Assert.Equal(without.ResultValue * 2.0, with.ResultValue, 6);
        Assert.Contains(with.Contributions, c => c.CustomLabel == "技能自带" && c.Kind == StatAffixContributionKind.Extra && c.TotalValue == 100);
    }

    [Fact]
    public void AffixStats_CastSpeed_NormalAndExtra_FromInnateText()
    {
        Skill normal = new("Test_Cast", "测试技能", SkillKind.Active,
            new[] { "主动", "法术" }, "该技能 +50% 施法速度", "该技能 +50% 施法速度",
            stats: new[] { new SkillStat("施法速度", "1") });
        SkillInnateAffixResult normalInnate = SkillInnateAffixResolver.Resolve(normal, 1);
        StatAffixResult normalRow = AffixStatCalculator.Calculate(
            BuildAffixList.Empty, 0, 0, 0, normal, 1, skillInnate: normalInnate)[CalcAffixStatRow.CastsPerSecond];
        Assert.Equal(1.5, normalRow.ResultValue, 6);
        Assert.Equal(50, normalRow.PercentTotal, 6);
        Assert.Equal(1.0, normalRow.ExtraFactor, 6);

        Skill extra = new("Test_CastExtra", "测试技能", SkillKind.Active,
            new[] { "主动", "法术" }, "该技能额外 +50% 施法速度", "该技能额外 +50% 施法速度",
            stats: new[] { new SkillStat("施法速度", "1") });
        SkillInnateAffixResult extraInnate = SkillInnateAffixResolver.Resolve(extra, 1);
        StatAffixResult extraRow = AffixStatCalculator.Calculate(
            BuildAffixList.Empty, 0, 0, 0, extra, 1, skillInnate: extraInnate)[CalcAffixStatRow.CastsPerSecond];
        Assert.Equal(1.5, extraRow.ResultValue, 6);
        Assert.Equal(0, extraRow.PercentTotal, 6);
        Assert.Equal(1.5, extraRow.ExtraFactor, 6);
        Assert.Contains(extraRow.Contributions, c => c.CustomLabel == "技能自带" && c.Kind == StatAffixContributionKind.Extra);
    }

    [Fact]
    public void AffixStats_MoveSpeedConversion_LeapAttack_ConvertsWithRatioAndCap()
    {
        Skill leap = Active("Leap_Attack");
        SkillInnateAffixResult innate = SkillInnateAffixResolver.Resolve(leap, 1);
        AttackWeaponSnapshot weapon = Weapon();

        // 无移动速度加成：仅技能自带「额外 -40% 攻击速度」→ 额外乘区 0.6。
        StatAffixResult baseRow = Stats(BuildAffixList.Empty, leap, 1, weapon, innate)[CalcAffixStatRow.AttackSpeed];
        Assert.Equal(0.6, baseRow.ExtraFactor, 6);

        // +40% 移动速度 → 40% × 75% = 额外 +30% 攻击速度 → 0.6 × 1.3 = 0.78。
        BuildAffixList move40 = ListOf(("后缀 1", "T1", "+40% 移动速度"));
        StatAffixResult move40Row = Stats(move40, leap, 1, weapon, innate)[CalcAffixStatRow.AttackSpeed];
        Assert.Equal(0.6 * 1.3, move40Row.ExtraFactor, 6);
        StatAffixContribution conv40 = Assert.Single(move40Row.Contributions, c => c.CustomLabel == "移速转换攻速");
        Assert.Equal(30, conv40.TotalValue, 6);
        Assert.Equal(StatAffixContributionKind.Extra, conv40.Kind);

        // +100% 移动速度 → 100% × 75% = 75，但封顶 +60% → 0.6 × 1.6 = 0.96。
        BuildAffixList move100 = ListOf(("后缀 1", "T1", "+100% 移动速度"));
        StatAffixResult move100Row = Stats(move100, leap, 1, weapon, innate)[CalcAffixStatRow.AttackSpeed];
        Assert.Equal(0.6 * 1.6, move100Row.ExtraFactor, 6);
        StatAffixContribution conv100 = Assert.Single(move100Row.Contributions, c => c.CustomLabel == "移速转换攻速");
        Assert.Equal(60, conv100.TotalValue, 6);

        // 未选择带移速换算的技能时，不注入转换贡献。
        StatAffixResult withoutConversion = Stats(move100, Active("Chromatic_Shot"), 1, weapon, null)[CalcAffixStatRow.AttackSpeed];
        Assert.DoesNotContain(withoutConversion.Contributions, c => c.CustomLabel == "移速转换攻速");
    }

    [Fact]
    public void AffixStats_DamageRangeAndDuration_FromInnateText()
    {
        Skill skill = MakeSkill(string.Join("\n",
            "该技能 +50% 伤害",
            "该技能额外 +20% 伤害",
            "该技能 +40% 技能范围",
            "该技能额外 +30% 持续时间"));
        SkillInnateAffixResult innate = SkillInnateAffixResolver.Resolve(skill, 1);
        var stats = AffixStatCalculator.Calculate(BuildAffixList.Empty, 0, 0, 0, skill, 1, skillInnate: innate);

        StatAffixResult damage = stats[CalcAffixStatRow.DamageBonus];
        Assert.Equal(50, damage.PercentTotal, 6);
        Assert.Contains(damage.Contributions, c => c.CustomLabel == "技能自带" && c.Kind == StatAffixContributionKind.Percent && c.TotalValue == 50);
        Assert.Contains("已并入所选技能自带", damage.FormulaHint);

        StatAffixResult extra = stats[CalcAffixStatRow.ExtraDamageBonus];
        Assert.Equal(1.2, extra.ExtraFactor, 6);
        Assert.Contains(extra.Contributions, c => c.CustomLabel == "技能自带" && c.Kind == StatAffixContributionKind.Extra && c.TotalValue == 20);

        StatAffixResult range = stats[CalcAffixStatRow.SkillRange];
        Assert.Equal(40, range.PercentTotal, 6);
        Assert.Contains(range.Contributions, c => c.CustomLabel == "技能自带" && c.TotalValue == 40);

        StatAffixResult duration = stats[CalcAffixStatRow.SkillEffectDuration];
        Assert.Equal(1.3, duration.ExtraFactor, 6);
        Assert.NotEqual(0, duration.ResultValue);
    }

    [Fact]
    public void Ominous_RangeAndDurationRows_FromInnateText()
    {
        Skill ominous = Active("Ominous");
        SkillInnateAffixResult innate = SkillInnateAffixResolver.Resolve(ominous, 21);
        var stats = AffixStatCalculator.Calculate(BuildAffixList.Empty, 0, 0, 0, ominous, 21, skillInnate: innate);
        Assert.Equal(41, stats[CalcAffixStatRow.SkillRange].PercentTotal, 6);
        Assert.Equal(1.41, stats[CalcAffixStatRow.SkillEffectDuration].ExtraFactor, 6);
    }

    [Fact]
    public void AdditionalStats_Whirlwind_SlashChance_FromInnateText()
    {
        Skill whirlwind = Active("Whirlwind");
        var rows = AdditionalStatCalculator.Calculate(
            BuildAffixList.Empty, selectedSkillText: whirlwind.TextAt(1), selectedSkill: whirlwind);
        StatAffixResult slash = rows[CalcAffixStatRow.SlashChance];
        Assert.Equal(20, slash.ResultValue, 6);
        Assert.Contains(slash.Contributions, c => c.CustomLabel == "技能自带" && c.TotalValue == 20 && c.AffixName == "斩击几率");

        // 无该行文本的技能（跃击）不注入斩击几率。
        Skill leap = Active("Leap_Attack");
        var leapRows = AdditionalStatCalculator.Calculate(
            BuildAffixList.Empty, selectedSkillText: leap.TextAt(1), selectedSkill: leap);
        Assert.Equal(0, leapRows[CalcAffixStatRow.SlashChance].ResultValue, 6);
    }

    // ---------- 直击 / 持续伤害代入 ----------

    [Fact]
    public void Dps_ExtraDamageInnate_MultipliesTotalDps()
    {
        Skill skill = MakeSkill("造成 100% 武器攻击伤害\n该技能额外 +30% 伤害", "攻击", "近战");
        AttackWeaponSnapshot weapon = Weapon();
        SkillInnateAffixResult innate = SkillInnateAffixResolver.Resolve(skill, 1);

        double without = Dps(BuildAffixList.Empty, skill, 1, weapon, null);
        double with = Dps(BuildAffixList.Empty, skill, 1, weapon, innate);

        Assert.True(without > 0);
        Assert.Equal(without * 1.3, with, 6);
    }

    [Fact]
    public void Dps_LeapAttack_NegativeExtraAttackSpeed_ScalesDpsAndAppearsInExtraContributions()
    {
        Skill leap = Active("Leap_Attack");
        AttackWeaponSnapshot weapon = Weapon();
        SkillInnateAffixResult innate = SkillInnateAffixResolver.Resolve(leap, 1);

        double without = Dps(BuildAffixList.Empty, leap, 1, weapon, null);
        double with = Dps(BuildAffixList.Empty, leap, 1, weapon, innate);

        Assert.True(without > 0);
        Assert.Equal(without * 0.6, with, 6);
    }

    [Fact]
    public void Dot_WiltSpike_AddsWitherFlatAndChance()
    {
        Skill wilt = Active("Wilt_Spike");
        SkillInnateAffixResult innate = SkillInnateAffixResolver.Resolve(wilt, 1);

        DotCalculationResult with = Dot(BuildAffixList.Empty, wilt, 1, skillInnate: innate);
        Assert.Equal(5, with.Rows[CalcAffixStatRow.DotWitherFlat].ResultValue, 6);
        Assert.Contains(with.Rows[CalcAffixStatRow.DotWitherFlat].Contributions, c => c.CustomLabel == "技能自带" && c.TotalValue == 5);
        Assert.Equal(20, with.Rows[CalcAffixStatRow.WitherChance].ResultValue, 6);
        Assert.Contains(with.Rows[CalcAffixStatRow.WitherChance].Contributions, c => c.CustomLabel == "技能自带" && c.TotalValue == 20);
        Assert.Equal(0, with.Rows[CalcAffixStatRow.IgniteChance].ResultValue, 6);
        Assert.Equal(0, with.Rows[CalcAffixStatRow.BleedChance].ResultValue, 6);

        // 未代入技能自带词缀时，基础凋零点伤与凋零几率均为 0。
        DotCalculationResult without = Dot(BuildAffixList.Empty, wilt, 1, skillInnate: null);
        Assert.Equal(0, without.Rows[CalcAffixStatRow.DotWitherFlat].ResultValue, 6);
        Assert.Equal(0, without.Rows[CalcAffixStatRow.WitherChance].ResultValue, 6);
    }

    [Fact]
    public void Dot_SinOfTheFallen_ChanceAndFlat_FromSingleLine()
    {
        Skill sin = Active("Sin_of_the_Fallen");
        SkillInnateAffixResult innate = SkillInnateAffixResolver.Resolve(sin, 1);
        DotCalculationResult with = Dot(BuildAffixList.Empty, sin, 1, skillInnate: innate);
        Assert.Equal(5, with.Rows[CalcAffixStatRow.DotWitherFlat].ResultValue, 6);
        Assert.Equal(100, with.Rows[CalcAffixStatRow.WitherChance].ResultValue, 6);
    }

    [Fact]
    public void Dot_CorrosiveShot_WitherExtraDamage_AppliesOnlyInDotMode()
    {
        Skill corrosive = Active("Corrosive_Shot");
        SkillInnateAffixResult innate = SkillInnateAffixResolver.Resolve(corrosive, 1);
        BuildAffixList list = ListOf(
            ("后缀 1", "T1", "附加 10 - 10 基础凋零伤害"),
            ("后缀 2", "T1", "造成持续伤害时，收割 0.5 秒持续伤害"));

        // 「该技能额外 +30% 凋零几率」：概率行（侵蚀弹本身另有技能持续点伤，故额外伤害用纯异常池技能校验）。
        DotCalculationResult corrosiveWith = Dot(list, corrosive, 1, skillInnate: innate);
        Assert.Equal(30, corrosiveWith.Rows[CalcAffixStatRow.WitherChance].ResultValue, 6);

        Skill synthetic = MakeSkill("该技能额外 +30% 凋零伤害", "法术");
        SkillInnateAffixResult syntheticInnate = SkillInnateAffixResolver.Resolve(synthetic, 1);
        DotCalculationResult without = Dot(list, synthetic, 1, skillInnate: null);
        DotCalculationResult with = Dot(list, synthetic, 1, skillInnate: syntheticInnate);
        Assert.True(without.ContinuousDps > 0);
        Assert.Equal(without.ContinuousDps * 1.3, with.ContinuousDps, 6);

        // 直击模式不代入「该技能额外 +N% 凋零伤害」（持续伤害专属词缀只在持续模式生效）。
        DotCalculationResult hitWithout = Dot(list, synthetic, 1, skillInnate: null, mode: DamageCalcMode.Hit);
        DotCalculationResult hitWith = Dot(list, synthetic, 1, skillInnate: syntheticInnate, mode: DamageCalcMode.Hit);
        Assert.Equal(hitWithout.ContinuousDps, hitWith.ContinuousDps, 6);
    }

    [Fact]
    public void Dot_BurningShot_IgniteExtraDamage_AppliesToIgnitePool()
    {
        Skill burning = Active("Burning_Shot");
        SkillInnateAffixResult innate = SkillInnateAffixResolver.Resolve(burning, 1);
        BuildAffixList list = ListOf(
            ("后缀 1", "T1", "附加 10 - 10 基础点燃伤害"),
            ("后缀 2", "T1", "造成持续伤害时，收割 0.5 秒持续伤害"));

        DotCalculationResult without = Dot(list, burning, 1, skillInnate: null);
        DotCalculationResult with = Dot(list, burning, 1, skillInnate: innate);
        Assert.True(without.ContinuousDps > 0);
        Assert.Equal(without.ContinuousDps * 1.3, with.ContinuousDps, 6);
        Assert.Equal(25, with.Rows[CalcAffixStatRow.IgniteChance].ResultValue, 6);
    }

    // ---------- 计算页整链（CalculatorComputation） ----------

    [Fact]
    public void Computation_SelectedSkillInnate_FlowsThroughCalculation()
    {
        Skill whirlwind = Active("Whirlwind");
        var input = new CalculatorComputationInput(
            BuildAffixList.Empty, 95, 90, 100, 100, 100,
            whirlwind.Id, 0, whirlwind, 1, Weapon());
        CalculatorComputationResult result = CalculatorComputation.Compute(input);

        // 旋风斩自带「该技能额外 +100% 攻击速度」→ 每秒攻击速度行的额外乘区 ×2。
        StatAffixResult attackSpeed = result.StatResults[CalcAffixStatRow.AttackSpeed];
        Assert.Equal(2.0, attackSpeed.ExtraFactor, 6);
        Assert.Contains(attackSpeed.Contributions, c => c.CustomLabel == "技能自带");
        // 「该技能 +20% 斩击几率」。
        Assert.Equal(20, result.StatResults[CalcAffixStatRow.SlashChance].ResultValue, 6);
        Assert.True(result.Dps is { HasValue: true, TotalDps: > 0 });
    }

    [Fact]
    public void Computation_WiltSpike_InnateWither_ShowsInDotRows()
    {
        Skill wilt = Active("Wilt_Spike");
        var input = new CalculatorComputationInput(
            BuildAffixList.Empty, 95, 90, 100, 100, 100,
            wilt.Id, 0, wilt, 1, Weapon(), CalcMode: DamageCalcMode.Dot);
        CalculatorComputationResult result = CalculatorComputation.Compute(input);

        Assert.Equal(5, result.StatResults[CalcAffixStatRow.DotWitherFlat].ResultValue, 6);
        Assert.Equal(20, result.StatResults[CalcAffixStatRow.WitherChance].ResultValue, 6);
    }
}
