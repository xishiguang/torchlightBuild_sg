using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 技能自带词缀第六批（2027-01-01）：机制说明补全 + 数值条件族。
/// <list type="bullet">
///   <item>机制说明第二批（效果标题行 / 周期说明 / 召唤上限 / 单句机制说明 / 投射物限制 / 霰弹衰减与同目标命中说明）
///   → 登记为 <see cref="SkillInnateEffect.MechanicNote"/>，数值恒 0；</item>
///   <item>阶数条件行「（该技能持续时，）至少为 N 阶时，…」→ 按用户口径视为始终满足，剥去前缀后按普通行解析，条目文本保留原文整行；</item>
///   <item>「每影响一个敌人，…，上限 N 层」（战吼 / 标记类）→ 按配置项「战吼影响敌人数量」（默认 5）取 min(配置, N) 层折算；</item>
///   <item>其余带上限的层数 / 每 N 单位行（「每层增益…最多叠加 M 层」「每有…上限 +M%」「每 100 点最大魔力…至多 +M%」
///   「每释放一次召唤技能…最多叠加 M 层」「8 米每有一个敌人…上限 K 层」）→ 按上限满层折算（用户口径「剩下的按照满层」）；</item>
///   <item>「每层引导层数使… +N% 范围」→ 按计算页「引导层数上限」行总值（技能基础 + 词缀 + 英雄特性）折算技能范围普通提高%（由 AppendRowScaledDamage 追加 SkillRange 条目）。</item>
/// </list>
/// </summary>
public sealed class SkillInnateBatch6Tests
{
    private static Skill Active(string id) => SkillDatabase.Default.Find(id)!;

    private static AttackWeaponSnapshot Weapon()
        => new("测试武器", new[] { "100 - 100 物理伤害", "500 暴击值", "2 攻击速度" }, Array.Empty<WeaponAffixText>());

    private static BuildAffixList EmptyList()
        => new(Array.Empty<BuildAffixGroup>(), Array.Empty<BuildAffixTab>(), 1, 0, 0);

    // ==================== 1. 机制说明行（第二批）：登记为已实现、不产生数值 ====================

    [Theory]
    [InlineData("Resurrection_Warcry", "释放该技能发出战吼：")]
    [InlineData("Bulls_Rage", "释放该技能获得亢奋：")]
    [InlineData("Swiftness_Dew", "释放该技能获得灵药效果：")]
    [InlineData("Frost_Shield", "释放该技能获得防护：")]
    [InlineData("Obscure", "释放该技能时获得防护：")]
    [InlineData("Timid", "释放该技能诅咒指定范围内的敌人")]
    [InlineData("Life_Tonic", "击败敌人可使该技能获得充能进度，充能进度达到 15 时，补充 1 点充能点数。击败普通/魔法/稀有/首领敌人时，获得 1/3/6/100 充能进度。")]
    [InlineData("Hammer_of_Ash", "该技能每 3 秒获得一次破击蓄能")]
    [InlineData("Lightning_Storm", "每隔 0.5 秒打击一次")]
    [InlineData("Lightning_Storm", "该技能至多召唤 40 个闪电风暴")]
    [InlineData("Summon_Machine_Guard", "该技能最多召唤 4 个召唤物")]
    [InlineData("Savage_Charge", "该技能引导时，能够穿过敌人")]
    [InlineData("Savage_Charge", "该技能引导时强制向前移动")]
    [InlineData("Flickering_Shadow", "该技能无法造成凋零")]
    [InlineData("Spectral_Slash", "该技能仅能击中 1 个敌人")]
    [InlineData("Spectral_Slash", "该技能击中时，对敌人施加印记")]
    [InlineData("Endless_Vendetta", "技能释放期间再次点击该技能可以立即中断释放。")]
    [InlineData("Fixate", "释放该技能时，标记自身十米范围内的敌人")]
    [InlineData("Frost_Impact", "对该技能的破击蓄能回复速度的加成同样作用于冰刺生成间隔")]
    [InlineData("Thunderbolt_Overload", "该技能的分裂数量最大为 3")]
    [InlineData("Black_Hole", "该技能具有反向击退")]
    [InlineData("Thunder_Slash", "该技能无法通过斩击几率获得斩击次数")]
    [InlineData("Hammer_of_Ash", "该技能发射的投射物无法穿透、弹射或返回")]
    [InlineData("Rootsurge", "该技能发射的投射物不受投射物数量加成影响。")]
    [InlineData("Hammer_of_Ash", "该技能的霰弹效应衰减系数为 70%")]
    [InlineData("Hammer_of_Ash", "该技能的猛击和爆炸可以击中同一个敌人")]
    [InlineData("Star_Stalker", "该技能发射的投射物不受穿透、弹射和返回效果影响")]
    [InlineData("Mana_Boil", "每秒消耗 技能持续时，额外 +17% 法术伤害 魔力")]
    public void Resolve_MechanicNoteBatch2_RegisteredWithZeroValue(string id, string line)
    {
        SkillInnateAffixResult r = SkillInnateAffixResolver.Resolve(Active(id), 21);
        SkillInnateEffectEntry entry = Assert.Single(r.Entries,
            e => e.Effect == SkillInnateEffect.MechanicNote && e.Contribution.Text == line);
        Assert.Equal(0, entry.Contribution.TotalValue, 6);
        Assert.Equal(0, entry.Contribution.Value, 6);
        Assert.Equal(StatAffixContributionKind.Flat, entry.Contribution.Kind);
        Assert.Equal("机制说明", entry.Contribution.AffixName);
        Assert.Equal("机制说明", entry.Contribution.CustomLabel);
        Assert.Equal("技能自带", entry.Contribution.SourceBadge);
    }

    [Fact]
    public void Resolve_AllActiveSkills_EntriesWithNoNumericEffectNeverContribute()
    {
        foreach (Skill skill in SkillDatabase.Default.ActiveSkills)
        {
            SkillInnateAffixResult r = SkillInnateAffixResolver.Resolve(skill, 21);
            double expectedExtraFactor = 1.0;
            foreach (SkillInnateEffectEntry entry in r.Entries)
            {
                if (entry.Effect == SkillInnateEffect.MechanicNote)
                {
                    Assert.Equal(0, entry.Contribution.TotalValue, 6);
                    continue;
                }

                if (entry.Effect == SkillInnateEffect.ExtraDamage)
                {
                    expectedExtraFactor *= 1 + entry.Contribution.TotalValue / 100.0;
                }
            }

            Assert.Equal(expectedExtraFactor, r.Factor(SkillInnateEffect.ExtraDamage), 6);
        }
    }

    // ==================== 2. 阶数条件行：视为始终满足 ====================

    [Fact]
    public void Resolve_StagePrefixStripped_KeepsOriginalText()
    {
        // 岩爆：「至少为 3 阶时，8 米每有一个敌人，该技能额外 3.5% 伤害，+3% 技能范围，上限 8 层」→ 满层 8 层：+28% 额外伤害、+24% 技能范围。
        SkillInnateAffixResult rock = SkillInnateAffixResolver.Resolve(Active("Rock_Blast"), 21);
        SkillInnateEffectEntry dmg = Assert.Single(rock.Entries, e => e.Effect == SkillInnateEffect.ExtraDamage);
        Assert.Equal(28, dmg.Contribution.TotalValue, 6);
        Assert.Equal("至少为 3 阶时，8 米每有一个敌人，该技能额外 3.5% 伤害，+3% 技能范围，上限 8 层", dmg.Contribution.Text);
        SkillInnateEffectEntry range = Assert.Single(rock.Entries, e => e.Effect == SkillInnateEffect.SkillRange);
        Assert.Equal(24, range.Contribution.TotalValue, 6);

        // 枯木蔓生：「至少为 3 阶时，该技能 +15% 基础半径」→ 技能范围普通提高 +15%。
        SkillInnateAffixResult bleak = SkillInnateAffixResolver.Resolve(Active("Bleak_Grass"), 21);
        SkillInnateEffectEntry radius = Assert.Single(bleak.Entries, e => e.Effect == SkillInnateEffect.SkillRange);
        Assert.Equal(15, radius.Contribution.TotalValue, 6);
        Assert.Equal("至少为 3 阶时，该技能 +15% 基础半径", radius.Contribution.Text);
        Assert.Equal(StatAffixContributionKind.Percent, radius.Contribution.Kind);

        // 雷暴涌动：「该技能持续时，至少为 4 阶时，额外 +25% 伤害」→ 额外伤害 +25%。
        SkillInnateAffixResult surge = SkillInnateAffixResolver.Resolve(Active("Thundercloud_Surge"), 21);
        SkillInnateEffectEntry surgeDmg = Assert.Single(surge.Entries, e => e.Effect == SkillInnateEffect.ExtraDamage);
        Assert.Equal(25, surgeDmg.Contribution.TotalValue, 6);
        Assert.Equal("该技能持续时，至少为 4 阶时，额外 +25% 伤害", surgeDmg.Contribution.Text);

        // 寒霜施法：「至少为 3 阶时，敌人每有 3 点冰结值，该技能对其额外 +1% 伤害」无法在计算页取到敌方冰结值 → 仅登记机制说明。
        SkillInnateAffixResult permafrost = SkillInnateAffixResolver.Resolve(Active("Permafrost_Cast"), 21);
        SkillInnateEffectEntry frostNote = Assert.Single(permafrost.Entries, e => e.Effect == SkillInnateEffect.MechanicNote
            && e.Contribution.Text.StartsWith("至少为 3 阶时，敌人每有 3 点冰结值", StringComparison.Ordinal));
        Assert.Equal(0, frostNote.Contribution.TotalValue, 6);

        // 枯木蔓生：「该技能释放的地刺 +50% 行进速度」「敌方易伤 / 减速叠乘」阶数行仅登记机制说明，文本保留原文整行。
        Assert.Single(bleak.Entries, e => e.Effect == SkillInnateEffect.MechanicNote
            && e.Contribution.Text == "至少为 3 阶时，该技能释放的地刺 +50% 行进速度");
    }

    // ==================== 3. 战吼 / 标记：按配置项「战吼影响敌人数量」（默认 5） ====================

    [Fact]
    public void Resolve_PerEnemyStack_UsesWarcryEnemyCountWithCap()
    {
        Skill raging = Active("Raging_Warcry"); // 每影响一个敌人，上限 8 层

        // 默认 5 个敌人：词条数值（21 级）逐条 × 5 层。
        SkillInnateAffixResult def = SkillInnateAffixResolver.Resolve(raging, 21);
        Assert.Equal(50, def.Sum(SkillInnateEffect.ExtraDamage), 6); // 5% × 5 × 2 条
        Assert.Equal(20, def.Sum(SkillInnateEffect.BreakChargeRecovery), 6); // 4% × 5
        Assert.Single(def.Entries, e => e.Effect == SkillInnateEffect.MechanicNote
            && e.Contribution.Text == "释放该技能发出战吼：");

        // 配置 3 个敌人 → 3 层。
        SkillInnateAffixResult three = SkillInnateAffixResolver.Resolve(raging, 21, warcryEnemyCount: 3);
        Assert.Equal(30, three.Sum(SkillInnateEffect.ExtraDamage), 6);
        Assert.Equal(12, three.Sum(SkillInnateEffect.BreakChargeRecovery), 6);

        // 配置 12 个敌人 → 封顶 8 层。
        SkillInnateAffixResult capped = SkillInnateAffixResolver.Resolve(raging, 21, warcryEnemyCount: 12);
        Assert.Equal(80, capped.Sum(SkillInnateEffect.ExtraDamage), 6);
        Assert.Equal(32, capped.Sum(SkillInnateEffect.BreakChargeRecovery), 6);

        // 配置 0 个敌人 → 不产生数值条目（仅保留机制说明）。
        SkillInnateAffixResult zero = SkillInnateAffixResolver.Resolve(raging, 21, warcryEnemyCount: 0);
        Assert.Empty(zero.ContributionsOf(SkillInnateEffect.ExtraDamage));
        Assert.Empty(zero.ContributionsOf(SkillInnateEffect.BreakChargeRecovery));
        Assert.All(zero.Entries, e => Assert.Equal(SkillInnateEffect.MechanicNote, e.Effect));
    }

    [Theory]
    [InlineData("Fearless_Warcry", 30, "战吼·挥斩技能伤害")]
    [InlineData("Commanding_Warcry", 30.5, "战吼·召唤物伤害")]
    [InlineData("Shockwave_Warcry", 30.5, "战吼·连携终结技伤害")]
    public void Resolve_WarcryPerEnemy_VariesByEffectKind(string id, double expectedTotal, string affixName)
    {
        SkillInnateAffixResult r = SkillInnateAffixResolver.Resolve(Active(id), 21);
        SkillInnateEffectEntry entry = Assert.Single(r.Entries,
            e => e.Effect == SkillInnateEffect.ExtraDamage && e.Contribution.AffixName == affixName);
        Assert.Equal(expectedTotal, entry.Contribution.TotalValue, 6);
        Assert.Equal(StatAffixContributionKind.Extra, entry.Contribution.Kind);
    }

    [Fact]
    public void Resolve_FixateAndGoldRush_PerEnemyStacksAndEffectRows()
    {
        // 定身：每影响一个敌人，额外 +3.1% 伤害 / +8.1% 标记效果，上限 10 层；默认 5 层。
        SkillInnateAffixResult fixate = SkillInnateAffixResolver.Resolve(Active("Fixate"), 21);
        Assert.Equal(15.5, fixate.Sum(SkillInnateEffect.ExtraDamage), 6);
        Assert.Equal(40.5, fixate.Sum(SkillInnateEffect.MarkEffect), 6);
        Assert.Equal(StatAffixContributionKind.Percent, fixate.Entries.Single(e => e.Effect == SkillInnateEffect.MarkEffect).Contribution.Kind);
        // 配置 99 个敌人 → 封顶 10 层。
        SkillInnateAffixResult fixateMax = SkillInnateAffixResolver.Resolve(Active("Fixate"), 21, warcryEnemyCount: 99);
        Assert.Equal(31, fixateMax.Sum(SkillInnateEffect.ExtraDamage), 6);
        Assert.Equal(81, fixateMax.Sum(SkillInnateEffect.MarkEffect), 6);

        // 夺宝奇兵：额外 +6% 伤害 / 额外 +3% 移动速度，上限 10 层；默认 5 层。
        SkillInnateAffixResult gold = SkillInnateAffixResolver.Resolve(Active("Gold_Rush"), 21);
        Assert.Equal(30, gold.Sum(SkillInnateEffect.ExtraDamage), 6);
        SkillInnateEffectEntry move = Assert.Single(gold.Entries, e => e.Effect == SkillInnateEffect.MoveSpeed);
        Assert.Equal(15, move.Contribution.TotalValue, 6);
        Assert.Equal(StatAffixContributionKind.Extra, move.Contribution.Kind);

        // 复苏战吼：自身受到伤害额外 -2%，上限 8 层；默认 5 层 → 正向减伤 10 点（通用减伤行）。
        SkillInnateAffixResult res = SkillInnateAffixResolver.Resolve(Active("Resurrection_Warcry"), 21);
        SkillInnateEffectEntry reduction = Assert.Single(res.Entries, e => e.Effect == SkillInnateEffect.DamageTakenReduction);
        Assert.Equal(10, reduction.Contribution.TotalValue, 6);
        Assert.Equal(StatAffixContributionKind.Reduction, reduction.Contribution.Kind);
    }

    // ==================== 4. 其余带上限的条件行：按满层折算 ====================

    [Fact]
    public void Resolve_CappedStackLines_TakeFullStacks()
    {
        // 奥术回环：每层增益额外 2.4% 法术伤害；最多叠加 15 层 → 36% 额外伤害。
        SkillInnateAffixResult arcane = SkillInnateAffixResolver.Resolve(Active("Arcane_Circle"), 21);
        SkillInnateEffectEntry arcaneEntry = Assert.Single(arcane.Entries, e => e.Effect == SkillInnateEffect.ExtraDamage);
        Assert.Equal(36, arcaneEntry.Contribution.TotalValue, 6);
        Assert.Equal("每层增益·法术伤害（满层）", arcaneEntry.Contribution.AffixName);
        Assert.Equal(StatAffixContributionKind.Extra, arcaneEntry.Contribution.Kind);

        // 炽焰旋风：每层增益 +14% 暴击伤害，持续 2 秒，最多叠加 15 层 → 210 点通用暴击伤害。
        SkillInnateAffixResult spin = SkillInnateAffixResolver.Resolve(Active("Blazing_Spin"), 21);
        SkillInnateEffectEntry crit = Assert.Single(spin.Entries, e => e.Effect == SkillInnateEffect.CritDamage);
        Assert.Equal(210, crit.Contribution.TotalValue, 6);
        Assert.Equal(StatAffixContributionKind.Percent, crit.Contribution.Kind);

        // 崛起之刃：每释放一次召唤技能，额外 +5.1% 召唤物伤害，最多叠加 5 层 → 25.5%。
        SkillInnateAffixResult rising = SkillInnateAffixResolver.Resolve(Active("Rising_Edge"), 21);
        Assert.Equal(25.5, rising.Sum(SkillInnateEffect.ExtraDamage), 6);
    }

    [Theory]
    [InlineData("Homing_Frost_Bolt", 24, "每有 1 支未发射的冰矢，该技能额外 +4% 伤害，上限 +24%")]
    [InlineData("Moon_Strike", 70, "每 100 点最大魔力，该技能额外 +1% 伤害，至多 +70%")]
    [InlineData("Thornfield", 100, "每有 100 最大生命值， 该技能额外 1.25% 伤害，上限 +100%")]
    public void Resolve_CappedPerUnitDamage_TakesCapValue(string id, double expectedCap, string line)
    {
        SkillInnateAffixResult r = SkillInnateAffixResolver.Resolve(Active(id), 21);
        SkillInnateEffectEntry entry = Assert.Single(r.Entries,
            e => e.Effect == SkillInnateEffect.ExtraDamage && e.Contribution.AffixName == "上限满层增伤");
        Assert.Equal(expectedCap, entry.Contribution.TotalValue, 6);
        Assert.Equal("上限满层", entry.Contribution.CustomLabel);
        Assert.Equal(StatAffixContributionKind.Extra, entry.Contribution.Kind);
        Assert.Equal(line, entry.Contribution.Text);
    }

    // ==================== 5. 引导层数：按「引导层数上限」行总值折算技能范围 ====================

    [Theory]
    [InlineData("Savage_Charge", 12, "每层引导层数使该技能 +12% 范围")]
    [InlineData("Howling_Gale", 10, "每层引导层数使狂风 +10% 技能范围")]
    public void Resolve_PerGuideLayerRange_RegistersPerLayerEntry(string id, double perLayer, string line)
    {
        SkillInnateAffixResult r = SkillInnateAffixResolver.Resolve(Active(id), 21);
        SkillInnateEffectEntry entry = Assert.Single(r.Entries,
            e => e.Effect == SkillInnateEffect.SkillRangePerGuideLayer && e.Contribution.Text == line);
        Assert.Equal(perLayer, entry.Contribution.TotalValue, 6);
        Assert.Equal(StatAffixContributionKind.Percent, entry.Contribution.Kind);
        Assert.Equal("每层引导层数·技能范围", entry.Contribution.AffixName);
    }

    [Fact]
    public void AppendRowScaledDamage_PerGuideLayerRange_ConvertsToSkillRangeByGuideLayerUpperTotal()
    {
        Skill skill = Active("Savage_Charge");
        BuildAffixList list = EmptyList();
        SkillInnateAffixResult innate = SkillInnateAffixResolver.Resolve(skill, 21);
        double guideUpper = AdditionalStatCalculator.CalculateGuideLayerUpperTotal(list, skill.TextAt(21));
        Assert.Equal(5, guideUpper, 6); // 技能描述默认引导层数上限 5 层

        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats =
            AffixStatCalculator.Calculate(list, 0, 0, 0, skill, 21, null, Weapon(), skillInnate: innate);
        Assert.Equal(100, stats[CalcAffixStatRow.SkillRange].ResultValue, 6);

        SkillInnateAffixResult scaled = SkillInnateAffixResolver.AppendRowScaledDamage(innate, stats, 1, guideUpper);
        Assert.NotSame(innate, scaled);
        SkillInnateEffectEntry range = Assert.Single(scaled.Entries, e => e.Effect == SkillInnateEffect.SkillRange);
        Assert.Equal(60, range.Contribution.TotalValue, 6);
        Assert.Equal(StatAffixContributionKind.Percent, range.Contribution.Kind);
        Assert.Contains("引导层数上限 5 层 × 每层 12% = +60% 技能范围", range.Contribution.Text);

        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> statsAfter =
            AffixStatCalculator.Calculate(list, 0, 0, 0, skill, 21, null, Weapon(), skillInnate: scaled);
        Assert.Equal(160, statsAfter[CalcAffixStatRow.SkillRange].ResultValue, 6);

        // 无引导层数（0 层）时不追加范围条目。
        Assert.Same(innate, SkillInnateAffixResolver.AppendRowScaledDamage(innate, stats, 1, 0));
    }

    [Fact]
    public void Compute_SavageCharge_SkillRangeRowIncludesGuideLayerConversion()
    {
        Skill skill = Active("Savage_Charge");
        CalculatorComputationResult result = CalculatorComputation.Compute(new CalculatorComputationInput(
            EmptyList(), 95, 90, 100, 100, 100, skill.Id, 0, skill, 21, Weapon()));
        Assert.Equal(160, result.StatResults[CalcAffixStatRow.SkillRange].ResultValue, 6);
    }

    // ==================== 6. 属性行代入 ====================

    [Fact]
    public void AffixStats_InnateConditionFamilies_FlowIntoRows()
    {
        BuildAffixList list = EmptyList();

        // 炽焰旋风「每层增益 +14% 暴击伤害…最多叠加 15 层」→ 攻击 / 法术暴击伤害行 +210（基础 150 → 360）。
        Skill spin = Active("Blazing_Spin");
        SkillInnateAffixResult spinInnate = SkillInnateAffixResolver.Resolve(spin, 21);
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> spinStats =
            AffixStatCalculator.Calculate(list, 0, 0, 0, spin, 21, null, Weapon(), skillInnate: spinInnate);
        Assert.Equal(360, spinStats[CalcAffixStatRow.SpellCritDamage].ResultValue, 6);
        Assert.Equal(360, spinStats[CalcAffixStatRow.AttackCritDamage].ResultValue, 6);
        Assert.Contains(spinStats[CalcAffixStatRow.SpellCritDamage].Contributions,
            c => c.CustomLabel == "每层增益·暴击伤害（满层）" && Math.Abs(c.TotalValue - 210) < 1e-9);

        // 复苏战吼「自身受到伤害额外 -2% × 5 层」→ 通用减伤行 10%。
        Skill res = Active("Resurrection_Warcry");
        SkillInnateAffixResult resInnate = SkillInnateAffixResolver.Resolve(res, 21);
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> resStats =
            AffixStatCalculator.Calculate(list, 0, 0, 0, res, 21, null, Weapon(), skillInnate: resInnate);
        Assert.Equal(10, resStats[CalcAffixStatRow.DamageReduction].ResultValue, 6);
        Assert.Contains(resStats[CalcAffixStatRow.DamageReduction].Contributions,
            c => c.CustomLabel == "战吼·受伤减少" && Math.Abs(c.TotalValue - 10) < 1e-9);

        // 夺宝奇兵「额外 +3% 移动速度 × 5 层」→ 移动速度行额外乘区（1 + 15%）。
        Skill gold = Active("Gold_Rush");
        SkillInnateAffixResult goldInnate = SkillInnateAffixResolver.Resolve(gold, 21);
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> goldBase =
            AffixStatCalculator.Calculate(list, 0, 0, 0, gold, 21, null, Weapon());
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> goldStats =
            AffixStatCalculator.Calculate(list, 0, 0, 0, gold, 21, null, Weapon(), skillInnate: goldInnate);
        Assert.True(goldStats[CalcAffixStatRow.MoveSpeed].ResultValue > goldBase[CalcAffixStatRow.MoveSpeed].ResultValue);
        Assert.Contains(goldStats[CalcAffixStatRow.MoveSpeed].Contributions,
            c => c.CustomLabel == "战吼·移动速度" && c.Kind == StatAffixContributionKind.Extra && Math.Abs(c.TotalValue - 15) < 1e-9);

        // 裂地重击「该技能消耗破击蓄能时，额外 +10% 技能范围」→ 技能范围额外乘区。
        Skill groundshaker = Active("Groundshaker");
        SkillInnateAffixResult gsInnate = SkillInnateAffixResolver.Resolve(groundshaker, 21);
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> gsStats =
            AffixStatCalculator.Calculate(list, 0, 0, 0, groundshaker, 21, null, Weapon(), skillInnate: gsInnate);
        Assert.Equal(110, gsStats[CalcAffixStatRow.SkillRange].ResultValue, 6);
    }

    [Fact]
    public void AdditionalStat_InnatePerEnemyRows_FlowIntoBreakChargeAndMarkEffect()
    {
        BuildAffixList list = EmptyList();

        // 狂怒战吼：破击蓄能回复速度 +4% × 5 层 = 20%。
        Skill raging = Active("Raging_Warcry");
        SkillInnateAffixResult ragingInnate = SkillInnateAffixResolver.Resolve(raging, 21);
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> ragingRows =
            AdditionalStatCalculator.Calculate(list, skillInnate: ragingInnate);
        Assert.Equal(20, ragingRows[CalcAffixStatRow.BreakChargeRecoverySpeed].ResultValue, 6);
        Assert.Contains(ragingRows[CalcAffixStatRow.BreakChargeRecoverySpeed].Contributions,
            c => c.CustomLabel == "战吼·破击蓄能回复速度");

        // 定身：标记效果 +8.1% × 5 层 = 40.5%。
        Skill fixate = Active("Fixate");
        SkillInnateAffixResult fixateInnate = SkillInnateAffixResolver.Resolve(fixate, 21);
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> fixateRows =
            AdditionalStatCalculator.Calculate(list, skillInnate: fixateInnate);
        Assert.Equal(40.5, fixateRows[CalcAffixStatRow.MarkEffect].ResultValue, 6);
        Assert.Contains(fixateRows[CalcAffixStatRow.MarkEffect].Contributions,
            c => c.CustomLabel == "战吼·标记效果");
    }

    [Fact]
    public void Compute_WarcryEnemyCountConfig_ChangesAdditionalDamage()
    {
        Skill raging = Active("Raging_Warcry");
        CalculatorComputationResult three = CalculatorComputation.Compute(new CalculatorComputationInput(
            EmptyList(), 95, 90, 100, 100, 100, raging.Id, 0, raging, 21, Weapon(), WarcryEnemyCount: 3));
        CalculatorComputationResult eight = CalculatorComputation.Compute(new CalculatorComputationInput(
            EmptyList(), 95, 90, 100, 100, 100, raging.Id, 0, raging, 21, Weapon(), WarcryEnemyCount: 8));
        // 3 层：两条「额外 +5%」（命中 / 异常）各为 15% → 额外伤害乘区 ×1.15 × 1.15；8 层 → ×1.4 × 1.4。
        Assert.Equal(1.15 * 1.15, three.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);
        Assert.Equal(1.4 * 1.4, eight.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);
    }
}
