using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 技能自带词缀第五批（2027-01-01）：机制说明行与按行值换算的额外伤害。
/// <list type="bullet">
///   <item>机制说明行（「该技能每 0.5 秒获得一层地面蓄能」「该技能基础地面数量上限为 N」「该技能造成的持续伤害状态无法扩散（不含异常状态）」
///   「该技能基础哨卫数量上限为 N / 该技能最多只能放置 N 个哨卫」「该技能引导时可以移动 / 引导该技能时可以移动」
///   「该技能无法被触媒技能辅助」「该技能和部分位移技能共享冷却时间」「该技能只能生成 N 片地面」「该技能的地面蓄能未回满时，无法消耗地面蓄能」）
///   → 登记为 <see cref="SkillInnateEffect.MechanicNote"/>，数值恒 0，不产生任何数值效果；</item>
///   <item>「每 +1% 攻击速度，该技能额外 N% 伤害」→ 按「攻击速度加成」行的普通攻击速度提高%（不含额外攻速乘区）折算；</item>
///   <item>「该技能每 +1 投射物数量，额外 +N% 伤害」→ 按「投射物数量」行实际总数折算；</item>
///   <item>「该技能每 1 投射物穿透次数，额外 +N% 伤害」→ 按「穿透次数」行合计折算；</item>
///   <item>「每 1 射线条数，该技能额外 N% 伤害」→ 新建「射线条数」行（基础条数 + Σ「+N 射线条数」词缀；技能声明不受加成时按基础条数封顶），按实际条数折算；</item>
///   <item>换算结果均以条目行值为基数同源加算为单一额外伤害乘区（×(1 + 合计% ÷ 100)，不逐点叠乘）。</item>
/// </list>
/// </summary>
public sealed class SkillInnateBatch5Tests
{
    private static Skill Active(string id) => SkillDatabase.Default.Find(id)!;

    private static AttackWeaponSnapshot Weapon()
        => new("测试武器", new[] { "100 - 100 物理伤害", "500 暴击值", "2 攻击速度" }, Array.Empty<WeaponAffixText>());

    private static BuildAffixList PlainList(params string[] texts)
    {
        var lines = texts.Select(t => new BuildAffixLine("效果 1", "Lv.20", "测试", t, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("装备", "测试", "测试", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> Stats(
        BuildAffixList list, Skill skill, int level, SkillInnateAffixResult? innate)
        => AffixStatCalculator.Calculate(list, 0, 0, 0, skill, level, null, Weapon(), skillInnate: innate);

    private static CalculatorComputationResult Compute(
        BuildAffixList list, Skill skill, DamageCalcMode mode = DamageCalcMode.Hit, int level = 21)
        => CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, skill.Id, 0, skill, level, Weapon(), CalcMode: mode));

    private static Skill MakeSkill(string text)
        => new("Test_Batch5", "测试技能", SkillKind.Active, new[] { "主动", "法术" }, text, text);

    // ==================== 1. 机制说明行：登记为已实现、不产生数值 ====================

    [Theory]
    [InlineData("Shadow_Swamp", "该技能每 0.5 秒获得一层地面蓄能")]
    [InlineData("Corrosive_Shot", "该技能每 0.5 秒获得一层地面蓄能")]
    [InlineData("Flame_Jet", "该技能每 0.5 秒获得一层地面蓄能")]
    [InlineData("Frost_Terra", "该技能每 0.5 秒获得一层地面蓄能")]
    [InlineData("Haunting_Abomination", "该技能每 0.5 秒获得一层地面蓄能")]
    [InlineData("Thornfield", "该技能每 0.5 秒获得一层地面蓄能")]
    [InlineData("Tidewell", "该技能每 0.5 秒获得一层地面蓄能")]
    [InlineData("Fallen_Star", "该技能每 0.5 秒获得一层地面蓄能")]
    [InlineData("Storm_Field", "该技能每 0.5 秒获得一层地面蓄能")]
    [InlineData("Nether_Grasp", "该技能每 0.5 秒获得一层地面蓄能")]
    [InlineData("Voltaic_Ripple", "该技能每 0.5 秒获得一层地面蓄能")]
    [InlineData("Corrosive_Shot", "该技能基础地面数量上限为 1")]
    [InlineData("Frost_Terra", "该技能基础地面数量上限为 1")]
    [InlineData("Shadow_Swamp", "该技能只能生成 1 片地面")]
    [InlineData("Corrosive_Shot", "该技能的地面蓄能未回满时，无法消耗地面蓄能")]
    [InlineData("Shadow_Swamp", "该技能造成的持续伤害状态无法扩散（不含异常状态）")]
    [InlineData("Wilting_Beam", "该技能造成的持续伤害状态无法扩散（不含异常状态）")]
    [InlineData("Flame_Core", "该技能基础哨卫数量上限为 1")]
    [InlineData("Ice_Bond", "该技能基础哨卫数量上限为 1")]
    [InlineData("Thunderlight_Bond", "该技能基础哨卫数量上限为 1")]
    [InlineData("Safeguard_Ring", "该技能最多只能放置 1 个哨卫")]
    [InlineData("Whirlwind", "该技能引导时可以移动")]
    [InlineData("Charged_Pummel", "该技能引导时可以移动")]
    [InlineData("Inexhaustible_Barrage", "该技能引导时可以移动")]
    [InlineData("Ring_of_Blades", "该技能引导时可以移动")]
    [InlineData("Harmonious_Field", "引导该技能时可以移动")]
    [InlineData("Gale_Slash", "该技能无法被触媒技能辅助")]
    [InlineData("Blink", "该技能和部分位移技能共享冷却时间")]
    [InlineData("Supreme_Descent", "该技能和部分位移技能共享冷却时间")]
    [InlineData("Ice_Bond", "该技能发射的射线不受射线条数加成影响")]
    [InlineData("Icebound_Beam", "不受射线条数加成和折射次数加成影响")]
    [InlineData("Lightning_Beam", "该技能的射线条数不受数量加成")]
    [InlineData("Serpent_Beam", "该技能的射线数量不受射线条数影响")]
    public void Resolve_MechanicNote_RegisteredWithZeroValue(string id, string line)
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
    public void Resolve_AllActiveSkills_MechanicNotesNeverContributeNumericValue()
    {
        int noteCount = 0;
        foreach (Skill skill in SkillDatabase.Default.ActiveSkills)
        {
            SkillInnateAffixResult r = SkillInnateAffixResolver.Resolve(skill, 21);
            foreach (SkillInnateEffectEntry entry in r.Entries)
            {
                if (entry.Effect != SkillInnateEffect.MechanicNote) continue;
                noteCount++;
                Assert.Equal(0, entry.Contribution.TotalValue, 6);
                Assert.Equal(0, entry.Contribution.Value, 6);
            }

            // 机制说明行不进入任何乘区：即使存在说明条目的技能，额外伤害乘区也只由数值条目决定。
            double expectedExtraFactor = 1.0;
            foreach (SkillInnateEffectEntry entry in r.Entries)
            {
                if (entry.Effect == SkillInnateEffect.ExtraDamage)
                {
                    expectedExtraFactor *= 1 + entry.Contribution.TotalValue / 100.0;
                }
            }

            Assert.Equal(expectedExtraFactor, r.Factor(SkillInnateEffect.ExtraDamage), 6);
        }

        Assert.True(noteCount >= 40, $"机制说明条目合计应覆盖 9 类约 40+ 行，实际 {noteCount}。");
    }

    // ==================== 2. 解析器：按行值换算条目（每单位百分点 = 每步% ÷ step） ====================

    [Theory]
    [InlineData("Towering_Mountains", SkillInnateEffect.ExtraDamagePerAttackSpeed, 0.2, "攻击速度换算增伤", "每 +1% 攻击速度")]
    [InlineData("Gale_Slash", SkillInnateEffect.ExtraDamagePerAttackSpeed, 0.2, "攻击速度换算增伤", "每 +1% 攻击速度")]
    [InlineData("Frost_Spike", SkillInnateEffect.ExtraDamagePerProjectileCount, 8, "投射物数量换算增伤", "每 +1 投射物数量")]
    [InlineData("Thunderlight_Arrow", SkillInnateEffect.ExtraDamagePerProjectileCount, 5, "投射物数量换算增伤", "每 +1 投射物数量")]
    [InlineData("Blazing_Bullet", SkillInnateEffect.ExtraDamagePerPenetration, 7, "穿透次数换算增伤", "每 1 投射物穿透次数")]
    [InlineData("Destructive_Light_Cannon", SkillInnateEffect.ExtraDamagePerRayCount, 21.5, "射线条数换算增伤", "每 1 射线条数")]
    public void Resolve_RowScaledDamage_ParsedAsPerUnitEntry(
        string id, SkillInnateEffect effect, double expectedPerStep, string affixName, string customLabel)
    {
        SkillInnateAffixResult r = SkillInnateAffixResolver.Resolve(Active(id), 21);
        SkillInnateEffectEntry entry = Assert.Single(r.Entries, e => e.Effect == effect);
        Assert.Equal(expectedPerStep, entry.Contribution.TotalValue, 6);
        Assert.Equal(StatAffixContributionKind.Extra, entry.Contribution.Kind);
        Assert.Equal(affixName, entry.Contribution.AffixName);
        Assert.Equal(customLabel, entry.Contribution.CustomLabel);
        Assert.Equal("技能自带", entry.Contribution.SourceBadge);
        // 换算条目尚未折算：不直接进入 ExtraDamage 乘区。
        Assert.DoesNotContain(r.Entries, e => e.Effect == SkillInnateEffect.ExtraDamage && e.Contribution.AffixName == affixName);
    }

    [Fact]
    public void Resolve_NonDamagePerRayLines_AreNotParsedAsDamageConversion()
    {
        // 雷暴射线「每 +1 射线条数，该技能 +1 能够生成的雷球数量上限」与流焰炎蛇引「每 +1 射线条数，该技能的连携起手技额外 +1 折射次数」
        // 都不是「额外 +N% 伤害」，不进入换算增伤。
        Assert.Empty(SkillInnateAffixResolver.Resolve(Active("Lightning_Beam"), 21).ContributionsOf(SkillInnateEffect.ExtraDamagePerRayCount));
        Assert.Empty(SkillInnateAffixResolver.Resolve(Active("Serpent_Beam"), 21).ContributionsOf(SkillInnateEffect.ExtraDamagePerRayCount));
        // 高能光束：第六批起将「射线长度加成转技能范围 / 射线不受射线长度加成影响 / 射线可以命中同一个敌人 / 霰弹衰减系数」
        // 登记为机制说明（数值 0），不产生任何数值条目。
        SkillInnateAffixResult highEnergy = SkillInnateAffixResolver.Resolve(Active("High_Energy_Beam"), 21);
        Assert.All(highEnergy.Entries, e =>
        {
            Assert.Equal(SkillInnateEffect.MechanicNote, e.Effect);
            Assert.Equal(0, e.Contribution.TotalValue, 6);
        });
        // 猎犬獠牙：数据 detailsText 含「该技能每 +1 投射物数量，额外 +8% 伤害」，但 1~21 级成长文本未包含该行，
        // 解析按等级文本（Skill.TextAt）进行，故当前版本不出现换算条目（记录既有数据口径）。
        Assert.Empty(SkillInnateAffixResolver.Resolve(Active("Hounds_Fangs"), 21).ContributionsOf(SkillInnateEffect.ExtraDamagePerProjectileCount));
        Assert.Contains("该技能每 +1 投射物数量，额外 +8% 伤害", Active("Hounds_Fangs").DetailsText);
    }

    [Fact]
    public void Append_EmptyExtra_ReturnsSameInstance_AndAppendsWithoutMutatingOriginal()
    {
        SkillInnateAffixResult original = SkillInnateAffixResolver.Resolve(Active("Towering_Mountains"), 1);
        Assert.Same(original, original.Append(Array.Empty<SkillInnateEffectEntry>()));

        var extra = new[]
        {
            new SkillInnateEffectEntry(SkillInnateEffect.MechanicNote, original.Entries[0].Contribution),
        };
        SkillInnateAffixResult appended = original.Append(extra);
        Assert.NotSame(original, appended);
        Assert.Equal(original.Entries.Count + 1, appended.Entries.Count);
        Assert.Equal(original.Entries.Count, original.Entries.Count);
    }

    // ==================== 3. 射线条数行（AdditionalStatCalculator） ====================

    [Fact]
    public void RayCount_BaseAndAffixBonus_IncludesWeaponSuffixAndRangeUpper()
    {
        Skill cannon = Active("Destructive_Light_Cannon");
        string cannonText = cannon.TextAt(21);

        // 无词缀：未声明「基础发射 N 条射线」默认 1 条。
        Assert.Equal(1, AdditionalStatCalculator.CalculateRayCount(BuildAffixList.Empty, cannonText), 6);
        // 锡杖至臻后缀「+4 射线条数」→ 1 + 4 = 5 条。
        Assert.Equal(5, AdditionalStatCalculator.CalculateRayCount(PlainList("+4 射线条数"), cannonText), 6);
        // 区间词缀 +(1-2) 取上限 → 1 + 2 = 3 条。
        Assert.Equal(3, AdditionalStatCalculator.CalculateRayCount(PlainList("+(1-2) 射线条数"), cannonText), 6);
        // 多条词缀相加：1 + 2 + 1 = 4 条。
        Assert.Equal(4, AdditionalStatCalculator.CalculateRayCount(PlainList("+2 射线条数", "+1 射线条数"), cannonText), 6);

        // 高能光束「基础发射 1 条射线」；「该技能发射的射线不受射线长度加成影响」针对射线长度，不封锁射线条数。
        string hemText = Active("High_Energy_Beam").TextAt(21);
        Assert.Equal(5, AdditionalStatCalculator.CalculateRayCount(PlainList("+4 射线条数"), hemText), 6);

        // 自定义文本「基础发射 3 条射线」→ 3 + 2 = 5。
        Assert.Equal(5, AdditionalStatCalculator.CalculateRayCount(PlainList("+2 射线条数"), "基础发射 3 条射线"), 6);
    }

    [Theory]
    [InlineData("Ice_Bond")]            // 该技能发射的射线不受射线条数加成影响
    [InlineData("Icebound_Beam")]       // 不受射线条数加成和折射次数加成影响
    [InlineData("Lightning_Beam")]      // 该技能的射线条数不受数量加成
    [InlineData("Serpent_Beam")]        // 该技能的射线数量不受射线条数影响
    public void RayCount_BlockedSkills_CapAtBaseCount(string id)
    {
        Skill skill = Active(id);
        string text = skill.TextAt(21);
        Assert.Equal(1, AdditionalStatCalculator.CalculateRayCount(PlainList("+4 射线条数"), text), 6);

        var rows = AdditionalStatCalculator.Calculate(PlainList("+4 射线条数"), selectedSkillText: text, selectedSkill: skill);
        StatAffixResult row = rows[CalcAffixStatRow.RayCount];
        Assert.Equal(1, row.ResultValue, 6);
        Assert.Empty(row.Contributions);
        Assert.Contains("封顶", row.BaseFormulaText);
        Assert.Contains("词缀不生效", row.FlatSubText);
    }

    [Fact]
    public void RayCount_Row_ShowsBaseCountAndAffixContributions()
    {
        Skill cannon = Active("Destructive_Light_Cannon");
        var rows = AdditionalStatCalculator.Calculate(
            PlainList("+4 射线条数"), selectedSkillText: cannon.TextAt(21), selectedSkill: cannon);
        StatAffixResult row = rows[CalcAffixStatRow.RayCount];
        Assert.Equal(5, row.ResultValue, 6);
        Assert.Equal(4, row.FlatTotal, 6);
        Assert.Equal(0, row.PercentTotal, 6);
        Assert.Equal(1, row.ExtraFactor, 6);
        StatAffixContribution contrib = Assert.Single(row.Contributions);
        Assert.Equal(4, contrib.TotalValue, 6);
        Assert.Contains("+4 射线条数", contrib.Text);

        var plain = AdditionalStatCalculator.Calculate(
            BuildAffixList.Empty, selectedSkillText: cannon.TextAt(21), selectedSkill: cannon);
        Assert.Equal(1, plain[CalcAffixStatRow.RayCount].ResultValue, 6);
        Assert.Empty(plain[CalcAffixStatRow.RayCount].Contributions);
    }

    // ==================== 4. AppendRowScaledDamage：按首轮属性行值折算 ====================

    [Fact]
    public void AppendRowScaledDamage_AttackSpeed_ZeroSpeedReturnsSameInstance()
    {
        Skill tower = Active("Towering_Mountains");
        SkillInnateAffixResult innate = SkillInnateAffixResolver.Resolve(tower, 21);
        var stats = Stats(BuildAffixList.Empty, tower, 21, innate);
        Assert.Same(innate, SkillInnateAffixResolver.AppendRowScaledDamage(innate, stats, 1));
    }

    [Fact]
    public void AppendRowScaledDamage_AttackSpeed_UsesNormalAttackSpeedPercentOnly()
    {
        Skill tower = Active("Towering_Mountains");
        SkillInnateAffixResult innate = SkillInnateAffixResolver.Resolve(tower, 21);

        // +100% 攻击速度（普通提高）→ 基数 100 → 100 × 0.2% = 额外 +20% 伤害。
        var withNormal = Stats(PlainList("+100% 攻击速度"), tower, 21, innate);
        Assert.Equal(100, withNormal[CalcAffixStatRow.AttackSpeed].PercentTotal, 6);
        SkillInnateAffixResult scaled = SkillInnateAffixResolver.AppendRowScaledDamage(innate, withNormal, 1);
        Assert.NotSame(innate, scaled);
        SkillInnateEffectEntry entry = Assert.Single(scaled.Entries,
            e => e.Effect == SkillInnateEffect.ExtraDamage && e.Contribution.AffixName == "攻击速度换算增伤");
        Assert.Equal(20, entry.Contribution.TotalValue, 6);
        Assert.Equal("每 +1% 攻击速度", entry.Contribution.CustomLabel);
        Assert.Contains("攻击速度加成 100%", entry.Contribution.Text);
        Assert.Contains("额外 +20% 伤害", entry.Contribution.Text);
        // 同源加算单一额外伤害乘区（原换算条目仍保留为规则，不直接进乘区）。
        Assert.Equal(1.2, scaled.Factor(SkillInnateEffect.ExtraDamage), 6);

        // 额外攻速（额外乘区）不计入基数：普通攻速提高% 仍为 0 → 不折算。
        var withExtraOnly = Stats(PlainList("额外 +50% 攻击速度"), tower, 21, innate);
        Assert.Equal(0, withExtraOnly[CalcAffixStatRow.AttackSpeed].PercentTotal, 6);
        Assert.True(withExtraOnly[CalcAffixStatRow.AttackSpeed].ExtraFactor > 1.0);
        Assert.Same(innate, SkillInnateAffixResolver.AppendRowScaledDamage(innate, withExtraOnly, 1));
    }

    [Fact]
    public void AppendRowScaledDamage_ProjectileAndPenetration_UseRowTotals()
    {
        Skill frost = Active("Frost_Spike");
        SkillInnateAffixResult frostInnate = SkillInnateAffixResolver.Resolve(frost, 21);
        var frostStats = Stats(PlainList("+3 投射物数量"), frost, 21, frostInnate);
        double projectileCount = frostStats[CalcAffixStatRow.ProjectileCount].ActualValue
            ?? frostStats[CalcAffixStatRow.ProjectileCount].ResultValue;
        // 碎冰刺击「该技能投射物数量不受加成影响」→ 保持基础 2 个。
        Assert.Equal(2, projectileCount, 6);
        SkillInnateAffixResult frostScaled = SkillInnateAffixResolver.AppendRowScaledDamage(frostInnate, frostStats, 1);
        SkillInnateEffectEntry projEntry = Assert.Single(frostScaled.Entries, e => e.Effect == SkillInnateEffect.ExtraDamage);
        Assert.Equal(8 * projectileCount, projEntry.Contribution.TotalValue, 6);
        Assert.Contains("投射物数量 2 个", projEntry.Contribution.Text);

        // 炽炎穿弹：技能自带 +2 穿透次数 + 词缀 +2 穿透次数 = 4 次 → 4 × 7% = 28%。
        Skill blazing = Active("Blazing_Bullet");
        SkillInnateAffixResult blazingInnate = SkillInnateAffixResolver.Resolve(blazing, 21);
        var blazingStats = Stats(PlainList("+2 穿透次数"), blazing, 21, blazingInnate);
        Assert.Equal(4, blazingStats[CalcAffixStatRow.ProjectilePenetration].ResultValue, 6);
        SkillInnateAffixResult blazingScaled = SkillInnateAffixResolver.AppendRowScaledDamage(blazingInnate, blazingStats, 1);
        SkillInnateEffectEntry penEntry = Assert.Single(blazingScaled.Entries,
            e => e.Effect == SkillInnateEffect.ExtraDamage && e.Contribution.AffixName == "穿透次数换算增伤");
        Assert.Equal(28, penEntry.Contribution.TotalValue, 6);
        Assert.Contains("穿透次数 4 次", penEntry.Contribution.Text);
        Assert.Equal(1.28, blazingScaled.Factor(SkillInnateEffect.ExtraDamage), 6);
    }

    [Fact]
    public void AppendRowScaledDamage_RayCount_UsesRayCountParameter()
    {
        Skill cannon = Active("Destructive_Light_Cannon");
        SkillInnateAffixResult innate = SkillInnateAffixResolver.Resolve(cannon, 21);
        var stats = Stats(BuildAffixList.Empty, cannon, 21, innate);

        SkillInnateAffixResult oneRay = SkillInnateAffixResolver.AppendRowScaledDamage(innate, stats, 1);
        SkillInnateEffectEntry one = Assert.Single(oneRay.Entries, e => e.Effect == SkillInnateEffect.ExtraDamage);
        Assert.Equal(21.5, one.Contribution.TotalValue, 6);
        Assert.Contains("射线条数 1 条", one.Contribution.Text);
        Assert.Equal(1.215, oneRay.Factor(SkillInnateEffect.ExtraDamage), 6);

        SkillInnateAffixResult fiveRays = SkillInnateAffixResolver.AppendRowScaledDamage(innate, stats, 5);
        SkillInnateEffectEntry five = Assert.Single(fiveRays.Entries, e => e.Effect == SkillInnateEffect.ExtraDamage);
        Assert.Equal(107.5, five.Contribution.TotalValue, 6);
        Assert.Contains("射线条数 5 条", five.Contribution.Text);
        Assert.Contains("额外 +107.5% 伤害", five.Contribution.Text);
        Assert.Equal(2.075, fiveRays.Factor(SkillInnateEffect.ExtraDamage), 6);
    }

    // ==================== 5. 计算页整链（CalculatorComputation） ====================

    [Fact]
    public void Computation_DestructiveLightCannon_RayCountRowFeedsPerRayDamage()
    {
        Skill cannon = Active("Destructive_Light_Cannon");
        CalculatorComputationResult oneRay = Compute(BuildAffixList.Empty, cannon);
        CalculatorComputationResult fiveRays = Compute(PlainList("+4 射线条数"), cannon);

        Assert.Equal(1, oneRay.StatResults[CalcAffixStatRow.RayCount].ResultValue, 6);
        Assert.Equal(5, fiveRays.StatResults[CalcAffixStatRow.RayCount].ResultValue, 6);
        Assert.Equal(4, fiveRays.StatResults[CalcAffixStatRow.RayCount].FlatTotal, 6);

        // 1 条 × 21.5% = 额外 +21.5%；5 条 × 21.5% = 额外 +107.5%。
        double oneExtra = oneRay.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor;
        double fiveExtra = fiveRays.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor;
        Assert.Equal(1.215, oneExtra, 6);
        Assert.Equal(2.075, fiveExtra, 6);
        Assert.Contains(fiveRays.StatResults[CalcAffixStatRow.ExtraDamageBonus].Contributions,
            c => c.AffixName == "射线条数换算增伤" && Math.Abs(c.TotalValue - 107.5) < 1e-6);

        // 直击伤害乘区同样读取 5 条折算值：Dps 的「额外伤害乘区」展示包含该换算贡献（毁灭光炮无武器基础点伤，TotalDps 为 0 属既有口径）。
        Assert.NotNull(fiveRays.Dps);
        Assert.Contains("技能自带额外伤害：该技能额外 +N% 伤害合计 ×2.08", fiveRays.Dps!.FormulaHint);
    }

    [Fact]
    public void Computation_SyntheticAttackSkill_RayCountConversion_MultipliesDps()
    {
        Skill skill = new("Test_Batch5_Attack", "测试攻击技能", SkillKind.Active,
            new[] { "主动", "攻击", "近战" }, "造成 100% 武器攻击伤害\n每 1 射线条数，该技能额外 21.5% 伤害",
            "造成 100% 武器攻击伤害\n每 1 射线条数，该技能额外 21.5% 伤害");
        CalculatorComputationResult oneRay = Compute(BuildAffixList.Empty, skill);
        CalculatorComputationResult fiveRays = Compute(PlainList("+4 射线条数"), skill);
        Assert.Equal(1, oneRay.StatResults[CalcAffixStatRow.RayCount].ResultValue, 6);
        Assert.Equal(5, fiveRays.StatResults[CalcAffixStatRow.RayCount].ResultValue, 6);
        Assert.NotNull(oneRay.Dps);
        Assert.NotNull(fiveRays.Dps);
        Assert.True(oneRay.Dps!.TotalDps > 0);
        Assert.Equal(1.215, oneRay.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);
        Assert.Equal(2.075, fiveRays.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);
        // 除射线条数外无其它变量 → 秒伤比 = 额外伤害乘区比（同源加算，不逐点叠乘）。
        Assert.Equal(2.075 / 1.215, fiveRays.Dps!.TotalDps / oneRay.Dps.TotalDps, 6);
    }

    [Fact]
    public void Computation_ToweringMountains_PerAttackSpeedDamage_UsesAttackSpeedBonusRow()
    {
        Skill tower = Active("Towering_Mountains");
        CalculatorComputationResult baseline = Compute(BuildAffixList.Empty, tower);
        // 无攻速加成：不折算（额外伤害乘区保持基础）。
        Assert.Equal(1.0, baseline.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);
        Assert.DoesNotContain(baseline.StatResults[CalcAffixStatRow.ExtraDamageBonus].Contributions,
            c => c.AffixName == "攻击速度换算增伤");

        // +100% 攻击速度 → 额外 +20% 伤害（同源加算单一乘区 ×1.2）。
        CalculatorComputationResult withSpeed = Compute(PlainList("+100% 攻击速度"), tower);
        StatAffixResult extraRow = withSpeed.StatResults[CalcAffixStatRow.ExtraDamageBonus];
        Assert.Equal(1.2, extraRow.ExtraFactor, 6);
        StatAffixContribution contrib = Assert.Single(extraRow.Contributions, c => c.AffixName == "攻击速度换算增伤");
        Assert.Equal(20, contrib.TotalValue, 6);
        Assert.Contains("攻击速度加成 100%", contrib.Text);

        // 仅额外攻速（额外乘区）不折算：不新增换算条目。
        CalculatorComputationResult extraOnly = Compute(PlainList("额外 +50% 攻击速度"), tower);
        Assert.DoesNotContain(extraOnly.StatResults[CalcAffixStatRow.ExtraDamageBonus].Contributions,
            c => c.AffixName == "攻击速度换算增伤");
    }

    [Fact]
    public void Computation_BlazingBullet_PerPenetrationDamage_IncludesInnateAndAffix()
    {
        Skill blazing = Active("Blazing_Bullet");
        CalculatorComputationResult baseline = Compute(BuildAffixList.Empty, blazing);
        Assert.Equal(2, baseline.StatResults[CalcAffixStatRow.ProjectilePenetration].ResultValue, 6);
        // 技能自带 2 穿透 → 2 × 7% = 14%。
        Assert.Equal(1.14, baseline.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);

        // 词缀 +2 穿透 → 4 穿透 → 4 × 7% = 28%。
        CalculatorComputationResult withAffix = Compute(PlainList("+2 穿透次数"), blazing);
        Assert.Equal(4, withAffix.StatResults[CalcAffixStatRow.ProjectilePenetration].ResultValue, 6);
        Assert.Equal(1.28, withAffix.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);
        Assert.Contains(withAffix.StatResults[CalcAffixStatRow.ExtraDamageBonus].Contributions,
            c => c.AffixName == "穿透次数换算增伤" && Math.Abs(c.TotalValue - 28) < 1e-6);
    }

    [Fact]
    public void Computation_FrostSpike_PerProjectileDamage_UsesActualProjectileCount()
    {
        Skill frost = Active("Frost_Spike");
        CalculatorComputationResult baseline = Compute(BuildAffixList.Empty, frost);
        StatAffixResult countRow = baseline.StatResults[CalcAffixStatRow.ProjectileCount];
        double count = countRow.ActualValue ?? countRow.ResultValue;
        Assert.Equal(2, count, 6);
        Assert.Equal(1 + 8 * count / 100.0, baseline.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);

        // 「该技能投射物数量不受加成影响」→ 词缀不改变投射物数量，折算值不变。
        CalculatorComputationResult withAffix = Compute(PlainList("+3 投射物数量"), frost);
        StatAffixResult countWithAffix = withAffix.StatResults[CalcAffixStatRow.ProjectileCount];
        Assert.Equal(2, countWithAffix.ActualValue ?? countWithAffix.ResultValue, 6);
        Assert.Equal(baseline.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor,
            withAffix.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);
    }

    [Fact]
    public void Computation_GaleSlash_MechanicNoteAndAttackSpeedConversion_DoNotBreakCalculation()
    {
        Skill gale = Active("Gale_Slash");
        CalculatorComputationResult baseline = Compute(BuildAffixList.Empty, gale);
        // 无攻速加成 → 不折算。
        Assert.DoesNotContain(baseline.StatResults[CalcAffixStatRow.ExtraDamageBonus].Contributions,
            c => c.AffixName == "攻击速度换算增伤");

        CalculatorComputationResult withSpeed = Compute(PlainList("+100% 攻击速度"), gale);
        StatAffixContribution contrib = Assert.Single(
            withSpeed.StatResults[CalcAffixStatRow.ExtraDamageBonus].Contributions,
            c => c.AffixName == "攻击速度换算增伤");
        Assert.Equal(20, contrib.TotalValue, 6);
    }
}
