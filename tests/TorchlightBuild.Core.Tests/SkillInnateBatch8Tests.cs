using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 技能自带词缀第八批（2027-01-01）：剩余 24 个「造成 N% 基础伤害的 X 伤害」召唤物技能（魔灵 / 模组召唤物）。
/// <list type="bullet">
///   <item>基础点伤改取召唤物基础伤害（Minion 表 damage 列，Lv.1 = 10 → Lv.20/21 = 300；模组召唤物用同一张表），
///   法术类 = 召唤物基础 × N% ，攻击类 = （召唤物基础 + 攻击附加）× N%，不再使用角色武器基础伤害；</item>
///   <item>烈焰暴燃 detailsText 3 条全部折算（最近暴击 +10%、满 15 层每层 +15% 技能范围 = +225%、至少 3 阶 +30%），
///   以及「该技能暴击时获得 1 层增益，间隔 0.01秒」登记机制说明；</item>
///   <item>纵火按持续技能处理（归入持续专属白名单，持续点伤 = 召唤物基础 × 68%）；</item>
///   <item>双刃斩「打击前方扇形区域两次，每次造成 23% 基础伤害」→ 每次施放命中 2 次（RepeatingHitCount）；</item>
///   <item>其余投射物数量 / 冲刺 / 击退 / 火柱等 simpleText 机制仅登记机制说明（数值 0）。</item>
/// </list>
/// </summary>
public sealed class SkillInnateBatch8Tests
{
    private static Skill Active(string id) => SkillDatabase.Default.Find(id)!;

    private static AttackWeaponSnapshot Weapon()
        => new("测试武器", new[] { "100 - 100 物理伤害", "500 暴击值", "2 攻击速度" }, Array.Empty<WeaponAffixText>());

    private static BuildAffixList EmptyList()
        => new(Array.Empty<BuildAffixGroup>(), Array.Empty<BuildAffixTab>(), 1, 0, 0);

    private static CalculatorComputationResult Compute(
        string skillId, DamageCalcMode mode = DamageCalcMode.Hit, BuildAffixList? list = null)
        => CalculatorComputation.Compute(new CalculatorComputationInput(
            list ?? EmptyList(), 95, 90, 100, 100, 100, skillId, 0, Active(skillId), 21, Weapon(),
            CalcMode: mode));

    // ==================== 1. SummonSkillDamageResolver ====================

    [Theory]
    [InlineData("Blazing_Dance", "法术", "火焰", 110, 330)]
    [InlineData("Blazing_Incineration", "法术", "火焰", 278, 834)]
    [InlineData("Molten_Rising", "法术", "火焰", 637, 1911)]
    [InlineData("Glacier_Ripples", "法术", "冰霜", 110, 330)]
    [InlineData("Scattered_Mud", "法术", "腐蚀", 100, 300)]
    [InlineData("Rockfall", "法术", "物理", 34, 102)]
    [InlineData("Sweep", "法术", "腐蚀", 56, 168)]
    [InlineData("Firebomb", "法术", "火焰", 73, 219)]
    [InlineData("Javelin_of_Judgment", "法术", "闪电", 62, 186)]
    [InlineData("Overpower", "攻击", "物理", 54, 162)]
    [InlineData("Onslaught_Punch", "攻击", "物理", 83, 249)]
    [InlineData("Lightning_Star", "攻击", "物理", 232, 696)]
    [InlineData("Shattered_Stone", "攻击", "物理", 107, 321)]
    [InlineData("Earthshatter", "攻击", "物理", 63, 189)]
    [InlineData("Molten_Barrage", "攻击", "物理", 104, 312)]
    [InlineData("All-Out_Volley", "攻击", "物理", 87, 261)]
    [InlineData("Kinetic_Thrust", "攻击", "物理", 47, 141)]
    [InlineData("Overstrike", "攻击", "物理", 54, 162)]
    [InlineData("Blade_of_Glory", "攻击", "物理", 37, 111)]
    [InlineData("Ravaging_Slash", "攻击", "物理", 74, 222)]
    [InlineData("Auric_Shot", "攻击", "物理", 41, 123)]
    [InlineData("Tailsweep", "攻击", "物理", 73, 219)]
    [InlineData("Twinstrike", "攻击", "物理", 23, 69)]
    public void Resolve_SummonMinionSkills_UsesSummonBaseTimesPercent(
        string id, string kind, string elemLabel, double percent, double value)
    {
        Skill skill = Active(id);
        Assert.True(SummonSkillDamageResolver.IsSummonMinionSkill(skill, 21));
        SummonSkillDamageInfo? info = SummonSkillDamageResolver.Resolve(skill, 21, kind);
        Assert.NotNull(info);
        Assert.Equal(kind, info!.Kind);
        Assert.Equal(BasicFlatElements.FromLabel(elemLabel), info.Element);
        Assert.Equal(percent, info.Percent, 6);
        Assert.Equal(300, info.BaseDamage, 6); // Lv.21 = 300
        Assert.Equal(value, info.Value, 6);
        Assert.Contains($"造成", info.Line);
        Assert.Contains("基础伤害", info.Line);
    }

    [Fact]
    public void Resolve_MinionOwnerAndLevelScale()
    {
        // 魔灵页签召唤物技能归属对应魔灵；模组召唤物无 Minion 页签，仍取同一张召唤物伤害表（Lv.1 = 10 → Lv.21 = 300）
        SummonSkillDamageInfo dance = SummonSkillDamageResolver.Resolve(Active("Blazing_Dance"), 21, "法术")!;
        Assert.Equal("召唤火焰之灵", dance.SummonName);
        SummonSkillDamageInfo punch = SummonSkillDamageResolver.Resolve(Active("Overpower"), 21, "攻击")!;
        Assert.Equal("召唤机械警卫", punch.SummonName);
        SummonSkillDamageInfo rockfall = SummonSkillDamageResolver.Resolve(Active("Rockfall"), 21, "法术")!;
        Assert.Equal("模组召唤物", rockfall.SummonName);

        // 召唤物基础伤害随技能等级查表（Lv.1 = 10 → Lv.20/21 = 300），技能描述的 N% 也随等级成长：
        // 烈焰挥舞 Lv.1 = 73%（10 × 73% = 7.3）；Lv.20 110%（300 × 110% = 330）与 Lv.21 相同
        Assert.Equal(73, SummonSkillDamageResolver.Resolve(Active("Blazing_Dance"), 1, "法术")!.Percent, 6);
        Assert.Equal(7.3, SummonSkillDamageResolver.Resolve(Active("Blazing_Dance"), 1, "法术")!.Value, 6);
        Assert.Equal(330, SummonSkillDamageResolver.Resolve(Active("Blazing_Dance"), 20, "法术")!.Value, 6);
        Assert.Equal(10, SummonSkillDamageResolver.BaseDamageAt(Active("Rockfall"), 1), 6);
        Assert.Equal(300, SummonSkillDamageResolver.BaseDamageAt(Active("Rockfall"), 21), 6);
    }

    [Fact]
    public void Resolve_KindMismatchAndNonMinionSkills_ReturnNull()
    {
        // 类型不符（法术技能行的技能查攻击行）
        Assert.Null(SummonSkillDamageResolver.Resolve(Active("Blazing_Dance"), 21, "攻击"));
        Assert.Null(SummonSkillDamageResolver.Resolve(Active("Overpower"), 21, "法术"));
        // 固定区间法术（爆炎术）不属于召唤物基础伤害家族
        Assert.False(SummonSkillDamageResolver.IsSummonMinionSkill(Active("Fire_Burst"), 21));
        Assert.Null(SummonSkillDamageResolver.Resolve(Active("Fire_Burst"), 21, "法术"));
        // 激发类增益技能（烈焰旋弹）正文引用召唤物技能行，不作为角色技能伤害
        Assert.False(SummonSkillDamageResolver.IsSummonMinionSkill(Active("Blazing_Spin"), 21));
        Assert.Null(SummonSkillDamageResolver.Resolve(Active("Blazing_Spin"), 21, "法术"));
        // 非主动技能
        Assert.False(SummonSkillDamageResolver.IsSummonMinionSkill(null, 21));
        Assert.Null(SummonSkillDamageResolver.Resolve(null, 21, "法术"));
    }

    [Fact]
    public void Resolve_Pyromania_DotKindOnly()
    {
        Skill pyro = Active("Pyromania");
        Assert.Null(SummonSkillDamageResolver.Resolve(pyro, 21, SummonSkillDamageResolver.SpellKind));
        Assert.Null(SummonSkillDamageResolver.Resolve(pyro, 21, SummonSkillDamageResolver.AttackKind));
        SummonSkillDamageInfo dot = SummonSkillDamageResolver.Resolve(pyro, 21, SummonSkillDamageResolver.DotKind)!;
        Assert.Equal(BasicFlatElements.Fire, dot.Element);
        Assert.Equal(68, dot.Percent, 6);
        Assert.Equal(204, dot.Value, 6);
        Assert.Contains("造成68% 基础伤害的持续火焰伤害", dot.Line);
    }

    // ==================== 2. BasicFlatDamageCalculator：召唤物基础伤害通道 ====================

    [Fact]
    public void BasicFlat_SpellSummonSkill_UsesSummonBaseTimesPercent()
    {
        Skill dance = Active("Blazing_Dance");
        BasicFlatDamageResult res = BasicFlatDamageCalculator.Calculate(new BuildState(), EmptyList(), dance, 21);

        Assert.Equal(false, res.IsAttackSkill);
        Assert.True(res.UsesSummonBase);
        Assert.Equal(1.1, res.Multiplier, 6);
        BasicFlatElementResult fire = res.Elements[BasicFlatElements.Fire];
        Assert.Equal(330, fire.PanelOrWeaponBase, 6);
        Assert.Equal(330, fire.FinalValue, 6);
        Assert.Contains("110% 基础伤害", res.PanelSourceLine);
        Assert.Contains("召唤火焰之灵", res.SummonBaseNote ?? string.Empty);
        Assert.Contains("召唤物基础伤害", BasicFlatDamageCalculator.BuildFormulaHint(res));
        // 来源明细：召唤物基础伤害行（含召唤物基础 300 × 110%）
        Assert.Contains(fire.SourceRows, r => r.KindLabel == "召唤物基础伤害" && r.RightText.Contains("300"));
    }

    [Fact]
    public void BasicFlat_AttackSummonSkill_UsesSummonBaseAndIgnoresWeaponBase()
    {
        Skill overpower = Active("Overpower"); // 攻击类：300 × 54% = 162
        BasicFlatDamageResult noWeapon = BasicFlatDamageCalculator.Calculate(
            EmptyList(), overpower, 21, weaponSnapshot: null);
        BasicFlatDamageResult withWeapon = BasicFlatDamageCalculator.Calculate(
            EmptyList(), overpower, 21, Weapon());

        Assert.Equal(true, withWeapon.IsAttackSkill);
        Assert.True(withWeapon.UsesSummonBase);
        Assert.Equal(0.54, withWeapon.Multiplier, 6);
        // 武器基础伤害（100 物理）不再参与：有无武器结果相同（仅召唤物基础 300 × 54% = 162）
        Assert.Equal(162, withWeapon.Elements[BasicFlatElements.Physical].FinalValue, 6);
        Assert.Equal(162, noWeapon.Elements[BasicFlatElements.Physical].FinalValue, 6);
        Assert.Equal(300, withWeapon.Elements[BasicFlatElements.Physical].PanelOrWeaponBase, 6);
        Assert.Contains("召唤机械警卫", withWeapon.SummonBaseNote ?? string.Empty);
        Assert.Contains("召唤物基础伤害", BasicFlatDamageCalculator.BuildFormulaHint(withWeapon));
        Assert.Contains(withWeapon.Elements[BasicFlatElements.Physical].SourceRows,
            r => r.KindLabel == "召唤物基础伤害");
    }

    [Fact]
    public void BasicFlat_AttackSummonSkill_AddedAttackStillTimesPercent()
    {
        var line = new BuildAffixLine("前缀 1", "T1", "测试", "攻击附加 100 - 100 点物理伤害", IsEmpty: false);
        var group = new BuildAffixGroup("装备", "武器1", "测试物品", string.Empty, "#FFFFFF", new[] { line });
        var list = new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, 1, 0);

        BasicFlatDamageResult res = BasicFlatDamageCalculator.Calculate(list, Active("Overpower"), 21, Weapon());
        Assert.Equal(100, res.Elements[BasicFlatElements.Physical].AddedFlatMean, 6);
        // （召唤物基础 300 + 攻击附加 100）× 54% = 216
        Assert.Equal(216, res.Elements[BasicFlatElements.Physical].FinalValue, 6);
    }

    [Theory]
    [InlineData("Molten_Rising", BasicFlatElements.Fire, 1911)]
    [InlineData("Glacier_Ripples", BasicFlatElements.Cold, 330)]
    [InlineData("Scattered_Mud", BasicFlatElements.Erosion, 300)]
    [InlineData("Rockfall", BasicFlatElements.Physical, 102)]
    [InlineData("Sweep", BasicFlatElements.Erosion, 168)]
    [InlineData("Firebomb", BasicFlatElements.Fire, 219)]
    [InlineData("Javelin_of_Judgment", BasicFlatElements.Lightning, 186)]
    public void BasicFlat_AllSpellSummonSkills_BaseEqualsSummonTableValue(string id, int element, double expected)
    {
        BasicFlatDamageResult res = BasicFlatDamageCalculator.Calculate(new BuildState(), EmptyList(), Active(id), 21);
        Assert.True(res.UsesSummonBase);
        Assert.Equal(expected, res.Elements[element].FinalValue, 6);
    }

    [Theory]
    [InlineData("Onslaught_Punch", 249)]
    [InlineData("Lightning_Star", 696)]
    [InlineData("Shattered_Stone", 321)]
    [InlineData("Earthshatter", 189)]
    [InlineData("Molten_Barrage", 312)]
    [InlineData("All-Out_Volley", 261)]
    [InlineData("Kinetic_Thrust", 141)]
    [InlineData("Overstrike", 162)]
    [InlineData("Blade_of_Glory", 111)]
    [InlineData("Ravaging_Slash", 222)]
    [InlineData("Auric_Shot", 123)]
    [InlineData("Tailsweep", 219)]
    [InlineData("Twinstrike", 69)]
    public void BasicFlat_AllAttackSummonSkills_BaseEqualsSummonTableValue(string id, double expected)
    {
        // 即使装备武器（100 物理），攻击类召唤物技能的基础点伤仍取召唤物基础伤害 × N%
        BasicFlatDamageResult res = BasicFlatDamageCalculator.Calculate(EmptyList(), Active(id), 21, Weapon());
        Assert.True(res.UsesSummonBase);
        Assert.Equal(expected, res.Elements[BasicFlatElements.Physical].FinalValue, 6);
    }

    [Fact]
    public void BasicFlat_BlazingIncineration_ReadsPercentFromTextWhenNoDamageSummary()
    {
        // 烈焰暴燃无「伤害倍率」属性 / damageSummary，倍率从描述行「造成 278% 基础伤害的法术火焰伤害」回退解析
        Skill incin = Active("Blazing_Incineration");
        Assert.False(incin.HasLevels ? incin.DamageSummaryAt(21) is not null : false);
        BasicFlatDamageResult res = BasicFlatDamageCalculator.Calculate(new BuildState(), EmptyList(), incin, 21);
        Assert.Equal(2.78, res.Multiplier, 6);
        Assert.Equal(834, res.Elements[BasicFlatElements.Fire].FinalValue, 6);
        Assert.True(res.UsesSummonBase);
    }

    [Fact]
    public void Compute_SummonSkills_FeedBasicFlatAndDps()
    {
        CalculatorComputationResult dance = Compute("Blazing_Dance");
        Assert.NotNull(dance.BasicFlatSpell);
        Assert.True(dance.BasicFlatSpell!.UsesSummonBase);
        Assert.Equal(330, dance.BasicFlatSpell.Elements[BasicFlatElements.Fire].FinalValue, 6);
        Assert.True(dance.Dps!.TotalDps > 0);

        CalculatorComputationResult punch = Compute("Overpower");
        Assert.NotNull(punch.BasicFlatAttack);
        Assert.True(punch.BasicFlatAttack!.UsesSummonBase);
        Assert.Equal(162, punch.BasicFlatAttack.Elements[BasicFlatElements.Physical].FinalValue, 6);
        Assert.True(punch.Dps!.TotalDps > 0);
    }

    // ==================== 3. 纵火：持续技能 ====================

    [Fact]
    public void Pyromania_IsDotOnlySkill_AndDotFlatUsesSummonBase()
    {
        Skill pyro = Active("Pyromania");
        Assert.True(DotDamageCalculator.IsDotSkill(pyro, 21));
        Assert.True(SkillCalcModeRules.IsDotOnly("Pyromania"));
        Assert.Equal(new[] { DamageCalcMode.Dot }, SkillCalcModeRules.AllowedModes(pyro));
        Assert.Equal(DamageCalcMode.Dot, SkillCalcModeRules.DefaultMode(pyro));

        CalculatorComputationResult comp = Compute("Pyromania", DamageCalcMode.Dot);
        Assert.Equal(DamageCalcMode.Dot, comp.CalcMode);
        Assert.NotNull(comp.Dot);
        StatAffixResult flat = comp.Dot!.Rows[CalcAffixStatRow.DotFireFlat];
        Assert.Equal(204, flat.ResultValue, 6); // 300 × 68%
        Assert.Equal(204, comp.Dot.Rows[CalcAffixStatRow.DotTotalFlat].ResultValue, 6);
        Assert.Contains(flat.Contributions, c => c.CustomLabel == "召唤物基础持续伤害" && Math.Abs(c.TotalValue - 204) < 1e-6);
        Assert.DoesNotContain(comp.Dot.Rows[CalcAffixStatRow.DotPhysicalFlat].Contributions,
            c => c.CustomLabel == "召唤物基础持续伤害");
    }

    [Fact]
    public void Pyromania_DotLevelOne_ScalesWithSummonTable()
    {
        Skill pyro = Active("Pyromania");
        var input = new CalculatorComputationInput(
            EmptyList(), 95, 90, 100, 100, 100, "Pyromania", 0, pyro, 1, Weapon(), CalcMode: DamageCalcMode.Dot);
        CalculatorComputationResult comp = CalculatorComputation.Compute(input);
        Assert.Equal(4.5, comp.Dot!.Rows[CalcAffixStatRow.DotFireFlat].ResultValue, 6); // Lv.1：10 × 45%（纵火 Lv.1 描述 45%，Lv.21 为 68%）
    }

    // ==================== 4. 烈焰暴燃 detailsText 全部折算 ====================

    [Fact]
    public void Resolve_BlazingIncineration_ConvertsRecentCritPerLayerRangeAndStageBonus()
    {
        SkillInnateAffixResult r = SkillInnateAffixResolver.Resolve(Active("Blazing_Incineration"), 21);

        SkillInnateEffectEntry[] extra = r.Entries.Where(e => e.Effect == SkillInnateEffect.ExtraDamage).ToArray();
        Assert.Equal(2, extra.Length);
        Assert.Equal(10, extra[0].Contribution.TotalValue, 6);
        Assert.Equal("最近暴击增伤", extra[0].Contribution.CustomLabel);
        Assert.Equal(StatAffixContributionKind.Extra, extra[0].Contribution.Kind);
        Assert.Equal("如果该技能最近有暴击，额外 +10% 伤害", extra[0].Contribution.Text);
        Assert.Equal(30, extra[1].Contribution.TotalValue, 6);
        Assert.Equal(StatAffixContributionKind.Extra, extra[1].Contribution.Kind);
        // 阶数条件原文保留（至少为 3 阶时，该技能额外 +30% 伤害）
        Assert.Equal("至少为 3 阶时，该技能额外 +30% 伤害", extra[1].Contribution.Text);

        // 每层增益 +15% 技能范围 × 上限 15 层 = 满层 +225%
        SkillInnateEffectEntry range = Assert.Single(r.Entries, e => e.Effect == SkillInnateEffect.SkillRange);
        Assert.Equal(225, range.Contribution.TotalValue, 6);
        Assert.Equal(StatAffixContributionKind.Percent, range.Contribution.Kind);
        Assert.Equal("每层增益·技能范围（满层）", range.Contribution.CustomLabel);
        Assert.Equal("每层增益 +15% 技能范围，持续 2 秒，上限 15 层", range.Contribution.Text);

        // 增益层数获取行（0.01秒 间隔）与命中区域只登记机制说明
        Assert.Contains(r.Entries, e => e.Effect == SkillInnateEffect.MechanicNote
            && e.Contribution.Text == "至少为 3 阶时，该技能暴击时获得 1 层增益，间隔 0.01秒");
        Assert.Contains(r.Entries, e => e.Effect == SkillInnateEffect.MechanicNote
            && e.Contribution.Text == "打击前方圆形区域");
        // 字面 \n 已被拆分为独立行：不出现「间隔 0.01秒\n每层增益」
        Assert.DoesNotContain(r.Entries, e => e.Contribution.Text.Contains("\\n"));
    }

    [Fact]
    public void Compute_BlazingIncineration_ExtraDamageAndRangeFeedRows()
    {
        CalculatorComputationResult comp = Compute("Blazing_Incineration");
        StatAffixResult extra = comp.StatResults[CalcAffixStatRow.ExtraDamageBonus];
        // 两条「额外 +N% 伤害」各自独立相乘：×1.10 × 1.30 = ×1.43（与技能自带额外伤害乘区 Factor 的口径一致）
        Assert.Equal(1.43, extra.ExtraFactor, 6);
        Assert.Contains(extra.Contributions, c => c.CustomLabel == "最近暴击增伤" && Math.Abs(c.TotalValue - 10) < 1e-6);
        // 技能范围行基准 100% + 满层 +225% = 325%
        Assert.Equal(325, comp.StatResults[CalcAffixStatRow.SkillRange].ResultValue, 6);
        Assert.Contains(comp.StatResults[CalcAffixStatRow.SkillRange].Contributions,
            c => c.CustomLabel == "每层增益·技能范围（满层）" && Math.Abs(c.TotalValue - 225) < 1e-6);
    }

    // ==================== 5. 双刃斩：重复命中 2 次 ====================

    [Fact]
    public void Resolve_Twinstrike_RepeatingHitCountIsTwo()
    {
        SkillInnateAffixResult r = SkillInnateAffixResolver.Resolve(Active("Twinstrike"), 21);
        SkillInnateEffectEntry hit = Assert.Single(r.Entries, e => e.Effect == SkillInnateEffect.RepeatingHitCount);
        Assert.Equal(2, hit.Contribution.TotalValue, 6);
        Assert.Equal(StatAffixContributionKind.Flat, hit.Contribution.Kind);
        Assert.Equal("重复打击", hit.Contribution.AffixName);
        Assert.Equal("重复命中次数", hit.Contribution.CustomLabel);
        Assert.Contains("每次造成23% 基础伤害", hit.Contribution.Text);
        Assert.Single(r.Entries, e => e.Effect == SkillInnateEffect.MechanicNote && e.Contribution.Text == "打击前方扇形区域两次");
    }

    [Fact]
    public void Compute_Twinstrike_CountsTwoHitsPerCast()
    {
        CalculatorComputationResult comp = Compute("Twinstrike");
        double sumElemHit = comp.Dps!.Elements.Sum(e => e.HitDamage);
        Assert.True(sumElemHit > 0);
        Assert.Equal(sumElemHit * 2, comp.Dps.HitDamage, 6);
        Assert.Equal(comp.Dps.HitDamage * comp.Dps.Speed, comp.Dps.TotalDps, 6);
        Assert.Contains("技能自带重复命中", comp.Dps.FormulaHint);
        Assert.Contains("技能描述打击次数", comp.Dps.FormulaHint);
    }

    // ==================== 6. simpleText 机制说明 ====================

    [Theory]
    [InlineData("Blazing_Dance", "打击前方扇形区域")]
    [InlineData("Molten_Rising", "在前方连续生成四波火柱")]
    [InlineData("Molten_Barrage", "在 1 秒内向周围螺旋发射 12 个投射物")]
    [InlineData("Molten_Barrage", "该技能发射的投射物不受投射物数量加成影响")]
    [InlineData("All-Out_Volley", "向前方发射 3 个投射物")]
    [InlineData("Auric_Shot", "向前方连续发射 3 个投射物")]
    [InlineData("Javelin_of_Judgment", "向前发射 1 个永久穿透的标枪投射物")]
    [InlineData("Javelin_of_Judgment", "该技能发射的投射物不受投射物数量加成影响")]
    [InlineData("Rockfall", "在指定位置落下一波巨石，打击圆形区域")]
    [InlineData("Firebomb", "召唤无人机投掷炸弹，打击多个圆形区域")]
    [InlineData("Onslaught_Punch", "向指定敌人冲刺，冲刺敌人身前时停止，并攻击前方矩形区域")]
    [InlineData("Tailsweep", "打击并击退前方扇形区域内的敌人")]
    [InlineData("Pyromania", "在前方矩形区域生成燃烧地面")]
    [InlineData("Overpower", "释放该技能猛击前方地面")]
    [InlineData("Shattered_Stone", "重击前方矩形区域")]
    [InlineData("Lightning_Star", "向前发射 1 个投射物")]
    [InlineData("Scattered_Mud", "打击前方圆形区域")]
    [InlineData("Earthshatter", "打击前方扇形区域")]
    [InlineData("Kinetic_Thrust", "打击前方扇形区域")]
    [InlineData("Overstrike", "打击前方矩形区域")]
    [InlineData("Sweep", "打击前方扇形区域")]
    [InlineData("Glacier_Ripples", "打击前方扇形区域")]
    [InlineData("Blade_of_Glory", "打击前方扇形区域")]
    [InlineData("Ravaging_Slash", "打击前方矩形区域")]
    public void Resolve_Batch8MechanicNotes_RegisteredWithZeroValue(string id, string note)
    {
        SkillInnateAffixResult r = SkillInnateAffixResolver.Resolve(Active(id), 21);
        SkillInnateEffectEntry entry = Assert.Single(r.Entries,
            e => e.Effect == SkillInnateEffect.MechanicNote && e.Contribution.Text == note);
        Assert.Equal(0, entry.Contribution.TotalValue, 6);
        Assert.Equal(0, entry.Contribution.Value, 6);
    }

    [Fact]
    public void Resolve_Batch8Skills_OnlyMechanicNotesHaveZeroValue()
    {
        string[] ids =
        {
            "Overpower", "Onslaught_Punch", "Blazing_Dance", "Blazing_Incineration", "Molten_Rising",
            "Glacier_Ripples", "Lightning_Star", "Shattered_Stone", "Scattered_Mud", "Earthshatter",
            "Molten_Barrage", "All-Out_Volley", "Rockfall", "Kinetic_Thrust", "Overstrike", "Sweep",
            "Firebomb", "Pyromania", "Blade_of_Glory", "Ravaging_Slash", "Auric_Shot", "Javelin_of_Judgment",
            "Tailsweep", "Twinstrike",
        };
        foreach (string id in ids)
        {
            SkillInnateAffixResult r = SkillInnateAffixResolver.Resolve(Active(id), 21);
            Assert.NotEmpty(r.Entries);
            foreach (SkillInnateEffectEntry e in r.Entries)
            {
                if (e.Effect == SkillInnateEffect.MechanicNote)
                {
                    Assert.Equal(0, e.Contribution.TotalValue, 6);
                }
                else
                {
                    Assert.True(e.Contribution.TotalValue > 0, $"{id} {e.Effect} 应为正数值");
                }
            }
        }
    }
}
