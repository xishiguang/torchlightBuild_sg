using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 技能自带词缀第七批（2027-01-01）：剩余自带词缀技能的条件族数值折算 + 机制说明补全 + 新增计算页「其他 · 连携点」行。
/// <list type="bullet">
///   <item>连携点 = 2（连携起手1 + 连携起手2 各基础 1 点）+ 2 × Σ「+N 点连携起手技获得的连携点」（词缀 / 辅助），不封顶；
///   「若最近释放的连携终结技至少消耗了 N 点连携点，+X% 连携伤害加深」仅当连携点 ≥ N 时生效；</item>
///   <item>电火花「投射物每 0.25 秒打击一次 / 投射物持续 1.5 秒」→ 每次施放命中 6 次（floor(持续 ÷ 间隔)），乘入每次施放伤害；</item>
///   <item>专注射击：勾选「角色 · 战意」时 +2 投射物穿透次数、满值 100 点战意 = 额外 +40% 再乘「战意效果」倍率；</item>
///   <item>霜陨冲击 4 波累加 → 技能范围 +80%；雷影斩按「斩击几率」行折算连续攻击伤害额外递增、按最大连续攻击计数折算连续攻击攻速；</item>
///   <item>炎鸟满 8 层 → 额外 +80%；恶意锁链按已启用诅咒技能数逐层叠乘（1 → +25%，2 → +56.25%）；</item>
///   <item>召唤机械警卫 / 蜘蛛坦克 / 幽浮魅影 / 机械行军：按计算页「统御值」「召唤物数量」折算召唤物技能范围 / 额外伤害 / 移动速度；</item>
///   <item>其余无法取值的行登记 <see cref="SkillInnateEffect.MechanicNote"/>（数值 0）；整段重复的效果行按原文去重。</item>
/// </list>
/// </summary>
public sealed class SkillInnateBatch7Tests
{
    private static Skill Active(string id) => SkillDatabase.Default.Find(id)!;

    private static AttackWeaponSnapshot Weapon()
        => new("测试武器", new[] { "100 - 100 物理伤害", "500 暴击值", "2 攻击速度" }, Array.Empty<WeaponAffixText>());

    private static BuildAffixList EmptyList()
        => new(Array.Empty<BuildAffixGroup>(), Array.Empty<BuildAffixTab>(), 1, 0, 0);

    private static BuildAffixList ListOf(params string[] texts)
    {
        var lines = texts.Select(t => new BuildAffixLine("前缀 1", "T1", "测试", t, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("装备", "武器1", "测试物品", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static CalculatorComputationResult Compute(
        string skillId, BuildAffixList? list = null, bool hasFightingWill = false, int activeCurseSkillCount = 0,
        double dominance = 0, int summonCount = 0, DamageCalcMode mode = DamageCalcMode.Hit,
        IReadOnlyList<(Skill Support, int Level)>? supports = null)
        => CalculatorComputation.Compute(new CalculatorComputationInput(
            list ?? EmptyList(), 95, 90, 100, 100, 100, skillId, 0, Active(skillId), 21, Weapon(),
            SelectedSkillSupports: supports,
            CalcMode: mode,
            Statuses: new StatusConfig(CharacterFightingWill: hasFightingWill),
            Dominance: dominance,
            SummonCount: summonCount,
            ActiveCurseSkillCount: activeCurseSkillCount));

    // ==================== 1. Resolve：条件族数值折算 ====================

    [Fact]
    public void Resolve_Sparkle_RepeatingHitCountIsSix()
    {
        SkillInnateAffixResult r = SkillInnateAffixResolver.Resolve(Active("Sparkle"), 21);
        SkillInnateEffectEntry hit = Assert.Single(r.Entries, e => e.Effect == SkillInnateEffect.RepeatingHitCount);
        Assert.Equal(6, hit.Contribution.TotalValue, 6);
        Assert.Equal(StatAffixContributionKind.Flat, hit.Contribution.Kind);
        Assert.Equal("投射物重复命中", hit.Contribution.AffixName);
        Assert.Equal("重复命中次数", hit.Contribution.CustomLabel);
        // 「投射物持续 1.5 秒」仅登记机制说明
        Assert.Single(r.Entries, e => e.Effect == SkillInnateEffect.MechanicNote && e.Contribution.Text == "投射物持续 1.5 秒");
    }

    [Fact]
    public void Resolve_FocusedShot_RequiresFightingWillAndAppliesWillEffectFactor()
    {
        SkillInnateAffixResult off = SkillInnateAffixResolver.Resolve(Active("Focused_Shot"), 21);
        Assert.Equal(0, off.Sum(SkillInnateEffect.ProjectilePenetration), 6);
        Assert.Equal(0, off.Sum(SkillInnateEffect.ExtraDamage), 6);

        SkillInnateAffixResult on = SkillInnateAffixResolver.Resolve(Active("Focused_Shot"), 21, hasFightingWill: true);
        Assert.Equal(2, on.Sum(SkillInnateEffect.ProjectilePenetration), 6);
        // 满值 100 点战意 = 10 层 × 每 10 点 +4% = 额外 +40%（战意效果倍率默认 1.0）
        Assert.Equal(40, on.Sum(SkillInnateEffect.ExtraDamage), 6);

        SkillInnateAffixResult boosted = SkillInnateAffixResolver.Resolve(
            Active("Focused_Shot"), 21, hasFightingWill: true, fightingWillEffectFactor: 1.25);
        Assert.Equal(50, boosted.Sum(SkillInnateEffect.ExtraDamage), 6);
        SkillInnateEffectEntry dmg = Assert.Single(boosted.Entries, e => e.Effect == SkillInnateEffect.ExtraDamage);
        Assert.Equal(StatAffixContributionKind.Extra, dmg.Contribution.Kind);
        Assert.Equal("战意距离增伤", dmg.Contribution.CustomLabel);
    }

    [Fact]
    public void Resolve_FrostImpact_PerWaveRangeAccumulatesFourWaves_AndHitDamageNoteStaysNote()
    {
        SkillInnateAffixResult r = SkillInnateAffixResolver.Resolve(Active("Frost_Impact"), 21);
        SkillInnateEffectEntry range = Assert.Single(r.Entries, e => e.Effect == SkillInnateEffect.SkillRange);
        Assert.Equal(80, range.Contribution.TotalValue, 6); // 每波 +20% × 4 波
        Assert.Equal(StatAffixContributionKind.Percent, range.Contribution.Kind);
        Assert.DoesNotContain(r.Entries, e => e.Effect == SkillInnateEffect.ExtraDamage);
        SkillInnateEffectEntry note = Assert.Single(r.Entries,
            e => e.Effect == SkillInnateEffect.MechanicNote && e.Contribution.Text == "每波冰刺额外 +30% 击中伤害（叠乘）");
        Assert.Equal(0, note.Contribution.TotalValue, 6);
    }

    [Fact]
    public void Resolve_ThunderSlash_PerSlashChanceIncrementAndPerContinuousAttackSpeedScales()
    {
        SkillInnateAffixResult r = SkillInnateAffixResolver.Resolve(Active("Thunder_Slash"), 21);
        SkillInnateEffectEntry inc = Assert.Single(r.Entries, e => e.Effect == SkillInnateEffect.ExtraIncrementPerSlashChance);
        Assert.Equal(2, inc.Contribution.TotalValue, 6); // 每 +1% 斩击几率 → 额外递增 2%
        SkillInnateEffectEntry spd = Assert.Single(r.Entries, e => e.Effect == SkillInnateEffect.AttackSpeedPerContinuousAttack);
        Assert.Equal(6, spd.Contribution.TotalValue, 6); // 每攻击一次 +6% 攻速
        // 斩击次数规则、转化伤害、连续攻击几率行均为机制说明（连续攻击几率由 MultistrikeCalculator 解析技能文本计入）
        Assert.Single(r.Entries, e => e.Effect == SkillInnateEffect.MechanicNote
            && e.Contribution.Text == "挥击时，每进行 2 次连续攻击，获得1次斩击次数");
        Assert.Single(r.Entries, e => e.Effect == SkillInnateEffect.MechanicNote
            && e.Contribution.Text == "该技能 +20% 连续攻击几率");
    }

    [Fact]
    public void Resolve_SummonMachineGuard_DominanceScalesSummonSkillRange()
    {
        Assert.Equal(0, SkillInnateAffixResolver.Resolve(Active("Summon_Machine_Guard"), 21)
            .Sum(SkillInnateEffect.SummonSkillRange), 6);

        SkillInnateAffixResult d10 = SkillInnateAffixResolver.Resolve(Active("Summon_Machine_Guard"), 21, dominance: 10);
        SkillInnateEffectEntry range = Assert.Single(d10.Entries, e => e.Effect == SkillInnateEffect.SummonSkillRange);
        Assert.Equal(5, range.Contribution.TotalValue, 6); // 每 1 点统御值 0.5% 技能范围 × 10
        Assert.Equal(StatAffixContributionKind.Percent, range.Contribution.Kind);

        Assert.Equal(50, SkillInnateAffixResolver.Resolve(Active("Summon_Machine_Guard"), 21, dominance: 100)
            .Sum(SkillInnateEffect.SummonSkillRange), 6);
        // 「该技能最多召唤 4 个召唤物」仅机制说明
        Assert.Single(d10.Entries, e => e.Effect == SkillInnateEffect.MechanicNote
            && e.Contribution.Text == "该技能最多召唤 4 个召唤物");
    }

    [Fact]
    public void Resolve_SummonSpiderTank_SummonCountScalesExtraDamageCappedAtFour()
    {
        Assert.Equal(0, SkillInnateAffixResolver.Resolve(Active("Summon_Spider_Tank"), 21)
            .Sum(SkillInnateEffect.SummonExtraDamage), 6);

        SkillInnateAffixResult c4 = SkillInnateAffixResolver.Resolve(Active("Summon_Spider_Tank"), 21, summonCount: 4);
        SkillInnateEffectEntry dmg = Assert.Single(c4.Entries, e => e.Effect == SkillInnateEffect.SummonExtraDamage);
        Assert.Equal(12, dmg.Contribution.TotalValue, 6); // 每召唤 1 个 +3% × 4（上限 4 个）
        Assert.Equal(StatAffixContributionKind.Extra, dmg.Contribution.Kind);
        Assert.Equal("每召唤蜘蛛坦克增伤", dmg.Contribution.CustomLabel);

        // 超过 4 个按 4 个封顶
        Assert.Equal(12, SkillInnateAffixResolver.Resolve(Active("Summon_Spider_Tank"), 21, summonCount: 10)
            .Sum(SkillInnateEffect.SummonExtraDamage), 6);
        // 统御阈值行与投射物上限行仅机制说明
        Assert.Single(c4.Entries, e => e.Effect == SkillInnateEffect.MechanicNote
            && e.Contribution.Text == "至少拥有 30 点统御值时，该技能召唤的召唤物发射的投射物永久穿透");
        Assert.Single(c4.Entries, e => e.Effect == SkillInnateEffect.MechanicNote
            && e.Contribution.Text == "该技能召唤的召唤物发射的投射物数量最大为 5");
    }

    [Fact]
    public void Resolve_SummonGrimPhantom_DeduplicatesRepeatedLinesAndScalesWithDominance()
    {
        // 该技能 detailsText 整段重复两遍，按原文去重后只产生一条条目。
        SkillInnateAffixResult r = SkillInnateAffixResolver.Resolve(
            Active("Summon_Grim_Phantom"), 21, dominance: 40, summonCount: 4);
        SkillInnateEffectEntry dmg = Assert.Single(r.Entries, e => e.Effect == SkillInnateEffect.SummonExtraDamage);
        Assert.Equal(10, dmg.Contribution.TotalValue, 6); // floor(40 / 20) = 2 层 × 5%
        SkillInnateEffectEntry range = Assert.Single(r.Entries, e => e.Effect == SkillInnateEffect.SummonSkillRange);
        Assert.Equal(20, range.Contribution.TotalValue, 6); // 2 层 × 10%
        Assert.Equal(r.Entries.Count, r.Entries.Select(e => e.Contribution.Text).Distinct().Count());

        // 每 20 点不足一层向下取整：19 点 → 0
        Assert.Equal(0, SkillInnateAffixResolver.Resolve(Active("Summon_Grim_Phantom"), 21, dominance: 19)
            .Sum(SkillInnateEffect.SummonExtraDamage), 6);
    }

    [Fact]
    public void Resolve_MachineArmy_SummonCountScalesExtraDamageAndMoveSpeed()
    {
        Assert.Equal(0, SkillInnateAffixResolver.Resolve(Active("Machine_Army"), 21)
            .Sum(SkillInnateEffect.SummonExtraDamage), 6);

        SkillInnateAffixResult r = SkillInnateAffixResolver.Resolve(Active("Machine_Army"), 21, summonCount: 3);
        // 3 × 4.5 = 13.5（额外伤害，逐条叠乘）；3 × 4 = 12（移动速度）
        Assert.Equal(13.5, r.Sum(SkillInnateEffect.SummonExtraDamage), 6);
        Assert.Equal(12, r.Sum(SkillInnateEffect.SummonMoveSpeed), 6);
        SkillInnateEffectEntry ms = Assert.Single(r.Entries, e => e.Effect == SkillInnateEffect.SummonMoveSpeed);
        Assert.Equal(StatAffixContributionKind.Percent, ms.Contribution.Kind);
    }

    [Fact]
    public void Resolve_ShacklesOfMalice_MultipliesPerActiveCurseSkill()
    {
        Assert.Equal(0, SkillInnateAffixResolver.Resolve(Active("Shackles_of_Malice"), 21)
            .Sum(SkillInnateEffect.ExtraDamage), 6);
        Assert.Equal(25, SkillInnateAffixResolver.Resolve(Active("Shackles_of_Malice"), 21, activeCurseSkillCount: 1)
            .Sum(SkillInnateEffect.ExtraDamage), 6);
        SkillInnateAffixResult two = SkillInnateAffixResolver.Resolve(Active("Shackles_of_Malice"), 21, activeCurseSkillCount: 2);
        SkillInnateEffectEntry dmg = Assert.Single(two.Entries, e => e.Effect == SkillInnateEffect.ExtraDamage);
        Assert.Equal(56.25, dmg.Contribution.TotalValue, 6); // 1.25² − 1 = 56.25%（叠乘）
        Assert.Equal(StatAffixContributionKind.Extra, dmg.Contribution.Kind);
        Assert.Single(two.Entries, e => e.Effect == SkillInnateEffect.MechanicNote
            && e.Contribution.Text == "爆炸会移除锁链击中敌人的所有诅咒效果。");
    }

    [Fact]
    public void Resolve_Firebird_FullStacksGrantEightyExtraDamage()
    {
        SkillInnateAffixResult r = SkillInnateAffixResolver.Resolve(Active("Firebird"), 21);
        SkillInnateEffectEntry dmg = Assert.Single(r.Entries, e => e.Effect == SkillInnateEffect.ExtraDamage);
        Assert.Equal(80, dmg.Contribution.TotalValue, 6); // 10% × 8 层
        Assert.Equal(StatAffixContributionKind.Extra, dmg.Contribution.Kind);
        Assert.Equal("满层增伤", dmg.Contribution.CustomLabel);
    }

    // ==================== 2. Resolve：机制说明补全与去重 ====================

    [Theory]
    [InlineData("Bombard", "该技能的投射物分裂后，分裂后的效果额外 -50% 伤害")]
    [InlineData("Bombard", "该技能 100% 物理伤害转化为火焰伤害")]
    [InlineData("Gravelshot", "该技能的投射物分裂后，分裂后的效果额外 -50% 伤害")]
    [InlineData("Split_Firebolt", "该技能分裂出的小火球 +1 穿透次数")]
    [InlineData("Thunderbolt_Overload", "该技能的分裂数量超过 3 后，每超过 1 次，额外 +30% 伤害（该效果不计算辅助技能提供的分裂数量）")]
    [InlineData("Frost_Release", "技能持续时，下 5 次其他非引导技能额外 +81% 击中伤害；释放其他技能后，该加成值 -15%")]
    [InlineData("Frost_Release", "该技能持续时，+15% 冰冷抗性穿透")]
    [InlineData("Withering_Payback", "额外 +20% 腐蚀伤害")]
    [InlineData("Withering_Payback", "该技能持续时，至少为 4 阶时，终极技能额外 +50% 伤害")]
    [InlineData("Crescent_Slash", "每 1 点连携点，该技能的连携起手技 +3% 技能范围")]
    [InlineData("Crescent_Slash", "该技能的连携起手技2额外 -40% 攻击速度")]
    [InlineData("Crescent_Slash", "每消耗 1 点连携点，该技能的连携终结技 +5% 技能范围")]
    [InlineData("Crescent_Slash", "该技能被触发时，额外 -25% 伤害")]
    [InlineData("Spectral_Slash", "每消耗 1 点连携点，额外生成一个分身，上限 4 个")]
    [InlineData("Spectral_Slash", "分身的霰弹效应衰减系数为 70%")]
    [InlineData("Spectral_Slash", "技能结束后移除敌人的印记")]
    [InlineData("Vendetta", "仅限装备非引导、非位移、核心近战攻击技能时使用。")]
    [InlineData("Hounds_Fangs", "撕咬蓄势上限 15 层")]
    [InlineData("Blazing_Meteor", "产生 1 次爆炸，每次爆炸造成 431-646 法术火焰伤害，被击中 1 次后消失")]
    [InlineData("Selves_of_All_Realms", "冷却时间无法增加到 24 秒以上")]
    public void Resolve_Batch7MechanicNotes_RegisteredWithZeroValue(string id, string line)
    {
        SkillInnateAffixResult r = SkillInnateAffixResolver.Resolve(Active(id), Active(id).MaxLevel);
        SkillInnateEffectEntry entry = Assert.Single(r.Entries,
            e => e.Effect == SkillInnateEffect.MechanicNote && e.Contribution.Text == line);
        Assert.Equal(0, entry.Contribution.TotalValue, 6);
        Assert.Equal("机制说明", entry.Contribution.AffixName);
        Assert.Equal("机制说明", entry.Contribution.CustomLabel);
    }

    [Fact]
    public void Resolve_Batch7Skills_DuplicateLinesDeduplicated()
    {
        Skill crescent = Active("Crescent_Slash");
        string crescentText = crescent.TextAt(crescent.MaxLevel);
        int uniqueCrescent = crescentText.Split('\n').Select(l => l.Trim())
            .Where(l => l.Length > 0).Distinct(StringComparer.Ordinal).Count();
        SkillInnateAffixResult cr = SkillInnateAffixResolver.Resolve(crescent, crescent.MaxLevel);
        // 碎月弧光斩的 detailsText 会把连携起手 / 终结的效果行重复一遍：「该技能 +30% 连携终结技增幅」等只登记一次。
        Assert.Equal(8, cr.Entries.Count);
        Assert.Single(cr.Entries, e => e.Contribution.Text == "该技能 +30% 连携终结技增幅");
        Assert.Single(cr.Entries, e => e.Contribution.Text == "该技能的连携终结技额外 -40% 攻击速度");
        Assert.True(cr.Entries.Count <= uniqueCrescent);

        SkillInnateAffixResult sr = SkillInnateAffixResolver.Resolve(Active("Spectral_Slash"), Active("Spectral_Slash").MaxLevel);
        Assert.Equal(10, sr.Entries.Count);
        Assert.Single(sr.Entries, e => e.Contribution.Text == "该技能 +30% 连携终结技增幅");
    }

    [Fact]
    public void Resolve_AllActiveSkills_Batch7MechanicNotesNeverContribute()
    {
        foreach (Skill skill in SkillDatabase.Default.ActiveSkills)
        {
            SkillInnateAffixResult r = SkillInnateAffixResolver.Resolve(skill, skill.MaxLevel);
            foreach (SkillInnateEffectEntry entry in r.Entries)
            {
                if (entry.Effect == SkillInnateEffect.MechanicNote)
                {
                    Assert.Equal(0, entry.Contribution.TotalValue, 6);
                    Assert.Equal(0, entry.Contribution.Value, 6);
                }
            }
        }
    }

    // ==================== 3. 连携点行与连携伤害加深门槛 ====================

    [Fact]
    public void ComboPoint_BaseTwoPlusTwicePerAffixAndSupportContributions()
    {
        Assert.Equal(2, AdditionalStatCalculator.CalculateComboPointTotal(EmptyList(), null), 6);

        BuildAffixList one = ListOf("+1 点连携起手技获得的连携点");
        Assert.Equal(4, AdditionalStatCalculator.CalculateComboPointTotal(one, null), 6);

        // 辅助技能「调息」：「被辅助技能 +1 点连携起手技获得的连携点」（起手1 + 起手2 共 +2 点）
        Skill recuperation = SkillDatabase.Default.Find("Recuperation")!;
        var support = new EffectiveSupport(recuperation, 40, 1.0, false);
        Assert.Equal(4, AdditionalStatCalculator.CalculateComboPointTotal(EmptyList(), new[] { support }), 6);
        Assert.Equal(6, AdditionalStatCalculator.CalculateComboPointTotal(one, new[] { support }), 6);

        // 计算页「连携点」行：基础 2 + 词缀 / 辅助贡献
        var rows = AdditionalStatCalculator.Calculate(one, null, null, 0, null, false, false, null, null, new[] { support });
        StatAffixResult row = rows[CalcAffixStatRow.ComboPoint];
        Assert.Equal(6, row.ResultValue, 6);
        Assert.Equal("6", row.ValueText);
        Assert.Equal(4, row.FlatTotal, 6);
        Assert.Equal("连携点", row.Name);
        Assert.Equal(2, row.Contributions.Count);
        Assert.Contains(row.Contributions, c => c.SourceTab == "装备" && c.TotalValue == 2 && c.CustomLabel == "连携点");
        Assert.Contains(row.Contributions, c => c.SourceTab == "技能" && c.SourceBadge == "辅助" && c.TotalValue == 2);
    }

    [Fact]
    public void ComboDeepenThreshold_OnlyAppliesWhenComboPointTotalAtLeastRequired()
    {
        BuildAffixList list = ListOf(
            "若最近释放的连携终结技至少消耗了 8 点连携点，+(25-170)% 连携伤害加深",
            "+1 点连携起手技获得的连携点");
        Skill crescent = Active("Crescent_Slash");

        // 连携点 4 < 8：加深词缀不生效
        var below = AffixStatCalculator.Calculate(list, 100, 100, 100, crescent, 21, comboPointTotal: 4);
        Assert.Equal(0, below[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 6);

        // 连携点 8 ≥ 8：生效（区间取上限 170%）
        var meet = AffixStatCalculator.Calculate(list, 100, 100, 100, crescent, 21, comboPointTotal: 8);
        Assert.Equal(170, meet[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 6);

        // 无门槛的同族加深词缀不受连携点影响（既有行为）
        var plain = AffixStatCalculator.Calculate(ListOf("+(50-50)% 连携伤害加深"), 100, 100, 100, crescent, 21, comboPointTotal: 0);
        Assert.Equal(50, plain[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 6);
    }

    // ==================== 4. 连续攻击：斩击几率转额外递增 / 每击攻速 ====================

    [Fact]
    public void Multistrike_ThunderSlash_ConvertsSlashChanceToExtraIncrementAndMaxCountToAttackSpeed()
    {
        Skill thunder = Active("Thunder_Slash");
        SkillInnateAffixResult innate = SkillInnateAffixResolver.Resolve(thunder, 21);

        // 无斩击几率：额外递增为 0（不按固定 +2% 计入）；最大连续攻击计数 = ceil(20/100)+1 = 2 → +12% 攻速
        double slash0 = AdditionalStatCalculator.CalculateSlashChanceTotal(EmptyList(), thunder.TextAt(21));
        Assert.Equal(0, slash0, 6);
        MultistrikeResult noSlash = MultistrikeCalculator.Calculate(
            EmptyList(), thunder, 21, Array.Empty<EffectiveSupport>(), null, null, innate, slash0);
        Assert.Equal(20, noSlash.ChancePercent, 6);
        Assert.Equal(2, noSlash.MaxCount, 6);
        Assert.Equal(0, noSlash.ExtraIncrementPercent, 6);
        Assert.Equal(32, noSlash.AttackSpeedPercent, 6); // 20（连续攻击默认）+ 6 × 2

        // 斩击几率 30%：「每 +1% 斩击几率，连续攻击伤害额外递增 2%」→ 额外递增 +60%
        BuildAffixList slashList = ListOf("+30% 斩击几率");
        double slash30 = AdditionalStatCalculator.CalculateSlashChanceTotal(slashList, thunder.TextAt(21));
        Assert.Equal(30, slash30, 6);
        MultistrikeResult withSlash = MultistrikeCalculator.Calculate(
            slashList, thunder, 21, Array.Empty<EffectiveSupport>(), null, null, innate, slash30);
        Assert.Equal(60, withSlash.ExtraIncrementPercent, 6);
        Assert.Contains(withSlash.Contributions, c => c.AffixName == "斩击几率转额外递增" && c.TotalValue == 60);
        Assert.Contains(withSlash.Contributions, c => c.AffixName == "连续攻击每击攻速" && c.TotalValue == 12);
        // 技能文本不按固定值重复计入「连续攻击伤害额外递增 2%」
        Assert.DoesNotContain(withSlash.Contributions, c => c.AffixName == "连续攻击伤害额外递增");
    }

    // ==================== 5. 端到端：CalculatorComputation ====================

    [Fact]
    public void Compute_Sparkle_MultipliesSixHitsPerCast()
    {
        CalculatorComputationResult comp = Compute("Sparkle");
        double sumElemHit = comp.Dps!.Elements.Sum(e => e.HitDamage);
        Assert.True(sumElemHit > 0);
        Assert.Equal(sumElemHit * 6, comp.Dps.HitDamage, 6);
        Assert.Equal(comp.Dps.HitDamage * comp.Dps.Speed, comp.Dps.TotalDps, 6);
        Assert.Contains("技能自带重复命中", comp.Dps.FormulaHint);
    }

    [Fact]
    public void Compute_FocusedShot_FightingWillAddsPenetrationAndDistanceDamage()
    {
        CalculatorComputationResult off = Compute("Focused_Shot", hasFightingWill: false);
        Assert.Equal(0, off.StatResults[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 6);
        Assert.Equal(0, off.StatResults[CalcAffixStatRow.ProjectilePenetration].ResultValue, 6);

        CalculatorComputationResult on = Compute("Focused_Shot", hasFightingWill: true);
        Assert.Equal(40, on.StatResults[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 6);
        Assert.Equal(2, on.StatResults[CalcAffixStatRow.ProjectilePenetration].ResultValue, 6);
    }

    [Fact]
    public void Compute_ShacklesOfMalice_ScalesWithActiveCurseSkillCount()
    {
        CalculatorComputationResult none = Compute("Shackles_of_Malice", activeCurseSkillCount: 0);
        CalculatorComputationResult one = Compute("Shackles_of_Malice", activeCurseSkillCount: 1);
        CalculatorComputationResult two = Compute("Shackles_of_Malice", activeCurseSkillCount: 2);
        Assert.Equal(0, none.StatResults[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 6);
        Assert.Equal(25, one.StatResults[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 6);
        Assert.Equal(56.25, two.StatResults[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 6);
        Assert.Equal(none.Dps!.TotalDps * 1.25, one.Dps!.TotalDps, 6);
        Assert.Equal(none.Dps.TotalDps * 1.5625, two.Dps!.TotalDps, 6);
    }

    [Fact]
    public void Compute_ComboPointRow_DefaultsToTwoAndGrowsWithAffixes()
    {
        Assert.Equal(2, Compute("Crescent_Slash").StatResults[CalcAffixStatRow.ComboPoint].ResultValue, 6);
        CalculatorComputationResult withAffix = Compute("Crescent_Slash", ListOf("+1 点连携起手技获得的连携点"));
        Assert.Equal(4, withAffix.StatResults[CalcAffixStatRow.ComboPoint].ResultValue, 6);
    }

    [Fact]
    public void Compute_SummonSkills_DominanceAndSummonCountFeedSummonRows()
    {
        // 召唤机械警卫：统御值 100 → 召唤物技能范围 +50%（召唤物模式下替代核心技能范围）
        CalculatorComputationResult guard0 = Compute("Summon_Machine_Guard", mode: DamageCalcMode.Summon, dominance: 0);
        CalculatorComputationResult guard100 = Compute("Summon_Machine_Guard", mode: DamageCalcMode.Summon, dominance: 100);
        Assert.Equal(0, guard0.StatResults[CalcAffixStatRow.SummonSkillRange].ResultValue, 6);
        Assert.Equal(50, guard100.StatResults[CalcAffixStatRow.SummonSkillRange].ResultValue, 6);
        Assert.Equal(50, guard100.StatResults[CalcAffixStatRow.SkillRange].ResultValue, 6);

        // 召唤蜘蛛坦克：召唤物数量 4 → 额外召唤物伤害 ×1.12
        CalculatorComputationResult tank0 = Compute("Summon_Spider_Tank", mode: DamageCalcMode.Summon, summonCount: 0);
        CalculatorComputationResult tank4 = Compute("Summon_Spider_Tank", mode: DamageCalcMode.Summon, summonCount: 4);
        Assert.Equal(12, tank4.StatResults[CalcAffixStatRow.SummonExtraDamageBonus].ExtraFactor * 100 - 100, 6);
        Assert.Equal(tank0.Summon!.Dps * 1.12, tank4.Summon!.Dps, 4);

        // 召唤幽浮魅影：统御值 40 → 召唤物额外伤害 ×1.10、技能范围 +20%
        CalculatorComputationResult phantom = Compute(
            "Summon_Grim_Phantom", mode: DamageCalcMode.Summon, dominance: 40, summonCount: 4);
        StatAffixResult phantomExtra = phantom.StatResults[CalcAffixStatRow.SummonExtraDamageBonus];
        Assert.Contains(phantomExtra.Contributions,
            c => c.CustomLabel == "统御值召唤物增伤" && c.TotalValue == 10);
        Assert.Equal(20, phantom.StatResults[CalcAffixStatRow.SummonSkillRange].ResultValue, 6);
        Assert.Contains(phantom.StatResults[CalcAffixStatRow.SummonSkillRange].Contributions,
            c => c.CustomLabel == "统御值召唤物技能范围" && c.TotalValue == 20);
    }

    [Fact]
    public void Compute_MachineArmy_ShowsSummonRowsFromInnateConditionsOutsideSummonMode()
    {
        CalculatorComputationResult comp = Compute("Machine_Army", summonCount: 3);
        Assert.Equal(13.5, comp.StatResults[CalcAffixStatRow.SummonExtraDamageBonus].ResultValue, 6);
        Assert.Equal(12, comp.StatResults[CalcAffixStatRow.SummonMoveSpeed].ResultValue, 6);
        // 非召唤物模式不产生召唤物秒伤（不影响所选激发技能自身）
        Assert.Null(comp.Summon);

        CalculatorComputationResult none = Compute("Machine_Army", summonCount: 0);
        Assert.Equal(0, none.StatResults[CalcAffixStatRow.SummonExtraDamageBonus].ResultValue, 6);
        Assert.Equal(0, none.StatResults[CalcAffixStatRow.SummonMoveSpeed].ResultValue, 6);
    }

    [Fact]
    public void Compute_FrostImpact_PerWaveRangeFeedsSkillRangeRow()
    {
        CalculatorComputationResult comp = Compute("Frost_Impact");
        StatAffixResult range = comp.StatResults[CalcAffixStatRow.SkillRange];
        Assert.Equal(180, range.ResultValue, 6); // 基础 100% + 4 波 × 20%
        Assert.Equal(80, range.PercentTotal, 6);
    }

    [Fact]
    public void Compute_ThunderSlash_MultistrikeUsesSlashChanceRow()
    {
        CalculatorComputationResult comp = Compute("Thunder_Slash", ListOf("+30% 斩击几率"));
        Assert.NotNull(comp.Multistrike);
        Assert.Equal(60, comp.Multistrike!.ExtraIncrementPercent, 6);
        Assert.Equal(32, comp.Multistrike.AttackSpeedPercent, 6);
    }
}
