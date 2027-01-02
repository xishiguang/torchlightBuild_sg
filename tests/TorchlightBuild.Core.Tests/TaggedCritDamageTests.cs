using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Memories;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// T-07 标签限定「XX技能暴击伤害」词缀口径（2026-12-30 用户确认）：
/// <list type="bullet">
///   <item>出现「+(N)% XX技能暴击伤害」时，只对拥有对应 tag 的技能有效（<see cref="Skill.HasTag"/> 只看 tags，与技能实际造成的伤害类型无关）。</item>
///   <item>数据扫描（全部 Data/*.json）：X 仅有 物理 / 火焰 / 冰冷 / 闪电 / 腐蚀（追忆随机词缀，每系 3 条共 15 条）与归属类 哨卫（天赋 / 神格 3 条）；无「冰霜」写法但也做 冰霜→冰冷 归一化。</item>
///   <item>归属类标签（哨卫 / 魔灵 / 智械等）不进角色暴击伤害；通用暴击伤害 / 攻击暴击伤害 / 法术暴击伤害 与标签暴击伤害加算进同一百分点。</item>
///   <item>区间取上限（与现有 BuildPercentRow / TryGetSignedValue 口径一致）；条件分句（若…时 / 每…）不计入；存在「额外」前缀时进额外乘区。</item>
/// </list>
/// </summary>
public class TaggedCritDamageTests
{
    private static readonly Skill LeapAttack = SkillDatabase.Default.Find("Leap_Attack")!;          // 攻击 / 物理
    private static readonly Skill ChromaticShot = SkillDatabase.Default.Find("Chromatic_Shot")!;    // 法术 / 物理
    private static readonly Skill HammerOfAsh = SkillDatabase.Default.Find("Hammer_of_Ash")!;       // 攻击 / 火焰（全部物理伤害转化为火焰伤害）
    private static readonly Skill LightningStar = SkillDatabase.Default.Find("Lightning_Star")!;    // 攻击 / 闪电（文本为攻击物理伤害，无物理 tag）
    private static readonly Skill IceShot = SkillDatabase.Default.Find("Ice_Shot")!;                // 攻击 / 冰冷
    private static readonly Skill LightningShot = SkillDatabase.Default.Find("Lightning_Shot")!;    // 攻击 / 闪电
    private static readonly Skill CorrosiveShot = SkillDatabase.Default.Find("Corrosive_Shot")!;    // 攻击 / 腐蚀
    private static readonly Skill SplitFirebolt = SkillDatabase.Default.Find("Split_Firebolt")!;    // 法术 / 火焰
    private static readonly Skill FrostShield = SkillDatabase.Default.Find("Frost_Shield")!;        // 法术 / 冰冷
    private static readonly Skill Thundercloud = SkillDatabase.Default.Find("Thundercloud")!;       // 法术 / 闪电
    private static readonly Skill ShadowShot = SkillDatabase.Default.Find("Shadow_Shot")!;          // 法术 / 腐蚀
    private static readonly Skill GhostBlade = SkillDatabase.Default.Find("Ghost_Blade_Einherjar")!; // 攻击 / 腐蚀 / 哨卫

    private static BuildAffixList ListOf(params string[] texts)
    {
        var lines = texts.Select(t => new BuildAffixLine("前缀 1", "T2", "测试", t, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("装备", "武器1", "测试物品", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> Stats(BuildAffixList list, Skill? skill)
        => AffixStatCalculator.Calculate(list, 0, 0, 0, skill, 20);

    private static StatAffixResult AttackCrit(IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats)
        => stats[CalcAffixStatRow.AttackCritDamage];

    private static StatAffixResult SpellCrit(IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats)
        => stats[CalcAffixStatRow.SpellCritDamage];

    private static DpsResult ComputeDps(BuildAffixList list, Skill skill)
    {
        var weapon = new AttackWeaponSnapshot(
            "测试武器", new[] { "100 - 100 物理伤害", "500 暴击值", "2 攻击速度" }, Array.Empty<WeaponAffixText>());
        BasicFlatDamageResult flat = BasicFlatDamageCalculator.Calculate(list, skill, 20, weapon);
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats = AffixStatCalculator.Calculate(list, 0, 0, 0, skill, 20, null, weapon);
        MonsterMitigationResult mitigation = MonsterMitigationCalculator.Calculate(
            list, GameConstants.DefaultMonsterArmor, GameConstants.DefaultMonsterResistancePercent);
        return DpsCalculator.Calculate(list, skill, 20, weapon, flat, stats, mitigation);
    }

    [Fact]
    public void PhysicalTaggedCritDamage_OnAttackSkill_AddsToAttackRow_AndRaisesDps()
    {
        // 跃击（攻击 / 物理）：+50% 物理技能暴击伤害 → 攻击暴击伤害 150 + 50 = 200；法术暴击伤害行不受影响（仍 150）
        BuildAffixList list = ListOf("+50% 物理技能暴击伤害");
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats = Stats(list, LeapAttack);
        Assert.Equal(200, AttackCrit(stats).ResultValue, 6);
        Assert.Equal(150, SpellCrit(stats).ResultValue, 6);
        Assert.Contains(AttackCrit(stats).Contributions, c => c.Text == "+50% 物理技能暴击伤害" && c.Value == 50);
        Assert.Empty(SpellCrit(stats).Contributions);

        // 秒伤链路：500 暴击值 = 5% 暴击率；暴击期望 1 + 0.05 × (暴伤 − 1)
        DpsResult baseline = ComputeDps(ListOf(), LeapAttack);
        DpsResult withTagged = ComputeDps(list, LeapAttack);
        Assert.Equal(baseline.TotalDps * (1.05 / 1.025), withTagged.TotalDps, 6);
    }

    [Fact]
    public void PhysicalTaggedCritDamage_OnSpellSkill_AddsToSpellRow_NotAttackRow()
    {
        // 五彩魔矢（法术 / 物理）：+50% 物理技能暴击伤害 → 法术暴击伤害 200；攻击暴击伤害行不受影响
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats = Stats(ListOf("+50% 物理技能暴击伤害"), ChromaticShot);
        Assert.Equal(200, SpellCrit(stats).ResultValue, 6);
        Assert.Equal(150, AttackCrit(stats).ResultValue, 6);
        Assert.Contains(SpellCrit(stats).Contributions, c => c.Value == 50);
        Assert.Empty(AttackCrit(stats).Contributions);
    }

    [Theory]
    [InlineData("+50% 物理技能暴击伤害", "Leap_Attack", CalcAffixStatRow.AttackCritDamage)]
    [InlineData("+50% 火焰技能暴击伤害", "Hammer_of_Ash", CalcAffixStatRow.AttackCritDamage)]
    [InlineData("+50% 冰冷技能暴击伤害", "Ice_Shot", CalcAffixStatRow.AttackCritDamage)]
    [InlineData("+50% 闪电技能暴击伤害", "Lightning_Shot", CalcAffixStatRow.AttackCritDamage)]
    [InlineData("+50% 腐蚀技能暴击伤害", "Corrosive_Shot", CalcAffixStatRow.AttackCritDamage)]
    [InlineData("+50% 物理技能暴击伤害", "Chromatic_Shot", CalcAffixStatRow.SpellCritDamage)]
    [InlineData("+50% 火焰技能暴击伤害", "Split_Firebolt", CalcAffixStatRow.SpellCritDamage)]
    [InlineData("+50% 冰冷技能暴击伤害", "Frost_Shield", CalcAffixStatRow.SpellCritDamage)]
    [InlineData("+50% 闪电技能暴击伤害", "Thundercloud", CalcAffixStatRow.SpellCritDamage)]
    [InlineData("+50% 腐蚀技能暴击伤害", "Shadow_Shot", CalcAffixStatRow.SpellCritDamage)]
    public void FiveElementTags_MatchOnlySkillsCarryingThatTag(string affixText, string skillId, CalcAffixStatRow expectedRow)
    {
        Skill skill = SkillDatabase.Default.Find(skillId)!;
        string tag = affixText[affixText.IndexOf('%')..].TrimStart('%', ' ');
        tag = tag[..tag.IndexOf("技能暴击伤害", StringComparison.Ordinal)];
        Assert.True(skill.HasTag(tag), $"测试前提：{skillId} 应带「{tag}」tag");

        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats = Stats(ListOf(affixText), skill);
        Assert.Equal(200, stats[expectedRow].ResultValue, 6);
        CalcAffixStatRow otherRow = expectedRow == CalcAffixStatRow.AttackCritDamage
            ? CalcAffixStatRow.SpellCritDamage
            : CalcAffixStatRow.AttackCritDamage;
        Assert.Equal(150, stats[otherRow].ResultValue, 6);
        Assert.Contains(stats[expectedRow].Contributions, c => c.Value == 50);
        Assert.Empty(stats[otherRow].Contributions);
    }

    [Fact]
    public void TaggedCritDamage_MatchesTagOnly_NotActualDamageType()
    {
        // 灰烬之锤：攻击 / 火焰（文本「该技能全部物理伤害转化为火焰伤害」，无「物理」tag）
        // → 物理技能暴击伤害不匹配；火焰技能暴击伤害匹配
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> hammerPhys = Stats(ListOf("+50% 物理技能暴击伤害"), HammerOfAsh);
        Assert.Equal(150, AttackCrit(hammerPhys).ResultValue, 6);
        Assert.Empty(AttackCrit(hammerPhys).Contributions);

        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> hammerFire = Stats(ListOf("+50% 火焰技能暴击伤害"), HammerOfAsh);
        Assert.Equal(200, AttackCrit(hammerFire).ResultValue, 6);

        // 闪电流星：攻击 / 闪电（文本「造成 232% 基础伤害的攻击物理伤害」，无「物理」tag）
        // → 物理技能暴击伤害不匹配；闪电技能暴击伤害匹配
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> starPhys = Stats(ListOf("+50% 物理技能暴击伤害"), LightningStar);
        Assert.Equal(150, AttackCrit(starPhys).ResultValue, 6);
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> starLightning = Stats(ListOf("+50% 闪电技能暴击伤害"), LightningStar);
        Assert.Equal(200, AttackCrit(starLightning).ResultValue, 6);
    }

    [Fact]
    public void FrostTag_WrittenAsBingShuang_IsNormalizedToBingLeng()
    {
        // 数据里只有「冰冷技能暴击伤害」，但按口径把「冰霜」归一化为「冰冷」
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> cold = Stats(ListOf("+40% 冰霜技能暴击伤害"), IceShot);
        Assert.Equal(190, AttackCrit(cold).ResultValue, 6);
        Assert.Contains(AttackCrit(cold).Contributions, c => c.Value == 40);

        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> notCold = Stats(ListOf("+40% 冰霜技能暴击伤害"), LeapAttack);
        Assert.Equal(150, AttackCrit(notCold).ResultValue, 6);
        Assert.Empty(AttackCrit(notCold).Contributions);
    }

    [Fact]
    public void TaggedCritDamage_StacksWithGenericAndTypeCritDamage()
    {
        // +50% 物理技能暴击伤害 + 30% 攻击暴击伤害 + 20% 暴击伤害 → 攻击行 150 + 50 + 30 + 20 = 250
        BuildAffixList list = ListOf("+50% 物理技能暴击伤害", "+30% 攻击暴击伤害", "+20% 暴击伤害");
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> attackStats = Stats(list, LeapAttack);
        Assert.Equal(250, AttackCrit(attackStats).ResultValue, 6);
        Assert.Equal(3, AttackCrit(attackStats).Contributions.Count);
        // 法术行只吃通用「暴击伤害」+20% 与物理标签（五彩魔矢带物理 tag）→ 150 + 50 + 20 = 220
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> spellStats = Stats(list, ChromaticShot);
        Assert.Equal(220, SpellCrit(spellStats).ResultValue, 6);
        Assert.Contains(SpellCrit(spellStats).Contributions, c => c.Text == "+50% 物理技能暴击伤害" && c.Value == 50);
        Assert.DoesNotContain(SpellCrit(spellStats).Contributions, c => c.Text == "+30% 攻击暴击伤害");
    }

    [Fact]
    public void TaggedCritDamage_Range_UsesUpperEndpoint_AndPointsScanPerTalentPoint()
    {
        // 区间 (55-65) 取上限 65（与现有百分比行 TryGetSignedValue 口径一致）
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> ranged = Stats(ListOf("+(55-65)% 物理技能暴击伤害"), LeapAttack);
        Assert.Equal(215, AttackCrit(ranged).ResultValue, 6);
        Assert.Contains(AttackCrit(ranged).Contributions, c => c.Value == 65);

        // 天赋点数放大（档位「3/3 点」→ 取投入点数 3 → ×3）
        var line = new BuildAffixLine("天赋", "3/3 点", "测试", "+10% 物理技能暴击伤害", IsEmpty: false);
        var group = new BuildAffixGroup("天赋", "测试", "测试节点", string.Empty, "#FFFFFF", new[] { line });
        var talents = new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, 1, 0);
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> scaled = Stats(talents, LeapAttack);
        Assert.Equal(180, AttackCrit(scaled).ResultValue, 6); // 150 + 10 × 3
    }

    [Fact]
    public void TaggedCritDamage_ExtraPrefix_EntersExtraCritMultiplier()
    {
        // 数据中不存在「额外 …技能暴击伤害」文本；若出现则按现有额外暴击伤害口径进额外乘区：(150 + 0) × 1.10 = 165
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats = Stats(ListOf("额外 +10% 物理技能暴击伤害"), LeapAttack);
        Assert.Equal(165, AttackCrit(stats).ResultValue, 6);
        Assert.Contains(AttackCrit(stats).Contributions, c => c.Kind == StatAffixContributionKind.Extra && c.Value == 10);
    }

    [Theory]
    [InlineData("若敌人处于点燃状态时，+50% 物理技能暴击伤害")]
    [InlineData("当拥有护盾时 +50% 物理技能暴击伤害")]
    [InlineData("每有 1 层坚韧祝福，+10% 物理技能暴击伤害")]
    [InlineData("周围存在敌人时，+50% 物理技能暴击伤害")]
    public void ConditionalTaggedCritDamage_IsNotCounted(string text)
    {
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats = Stats(ListOf(text), LeapAttack);
        Assert.Equal(150, AttackCrit(stats).ResultValue, 6);
        Assert.Empty(AttackCrit(stats).Contributions);
    }

    [Fact]
    public void SentinelCritAffixes_ApplyOnlyWhenSelectedSkillHasSentryTag()
    {
        // 「哨卫」是归属类标签：仅当所选技能带哨卫 tag 时计入该哨卫技能的暴击伤害 / 暴击值
        BuildAffixList list = ListOf("+15% 哨卫技能暴击伤害");
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> sentinel = Stats(list, GhostBlade);
        Assert.Equal(165, AttackCrit(sentinel).ResultValue, 6);
        Assert.NotEmpty(AttackCrit(sentinel).Contributions);

        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> leap = Stats(list, LeapAttack);
        Assert.Equal(150, AttackCrit(leap).ResultValue, 6);
        Assert.Empty(AttackCrit(leap).Contributions);

        // 混合行（哨卫暴击值 + 哨卫暴击伤害）：哨卫技能计入，非哨卫技能不计入
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> mixed = Stats(ListOf("+20% 哨卫技能暴击值\n+5% 哨卫技能暴击伤害"), GhostBlade);
        Assert.Equal(155, AttackCrit(mixed).ResultValue, 6);
        Assert.NotEmpty(AttackCrit(mixed).Contributions);
    }

    [Fact]
    public void NoSkillOrUnmatchedTag_NoContribution()
    {
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> none = Stats(ListOf("+50% 物理技能暴击伤害"), null);
        Assert.Equal(150, AttackCrit(none).ResultValue, 6);
        Assert.Empty(AttackCrit(none).Contributions);

        // 跃击（物理）不吃火焰标签
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> fire = Stats(ListOf("+50% 火焰技能暴击伤害"), LeapAttack);
        Assert.Equal(150, AttackCrit(fire).ResultValue, 6);
        Assert.Empty(AttackCrit(fire).Contributions);
    }

    [Fact]
    public void MemoryRandomAffix_RealData_PhysicalSkillCritDamage_IsParsedIntoAttackCritDamage()
    {
        // 真实词缀数据：本源的追忆 · 随机 · 物理技能暴击伤害（T0 文本 +(55-65)%；卓越最高 T1 → 选中 T0 被钳制为 T1 +(43-53)%，默认满 roll 显示 +53%）
        var state = new BuildState();
        MemoryAffixDefinition affix = MemoryDatabase.Default.Affixes.Find("memory.origin.random.physical-skill-crit-damage")!;
        state.Memories.Origin.SetRarity(MemoryRarity.Excellent); // 卓越最高 T1：随机 T0 超出上限被钳制为 T1
        state.Memories.Origin.SetRandom(0, affix, 0);

        BuildAffixList list = BuildAffixListBuilder.Build(state);
        Assert.Contains(list.Groups.SelectMany(g => g.Lines), l => l.Text == "+53% 物理技能暴击伤害");

        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> leap = AffixStatCalculator.Calculate(state, list, LeapAttack, 20);
        Assert.Equal(203, leap[CalcAffixStatRow.AttackCritDamage].ResultValue, 6); // 150 + 53

        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> hammer = AffixStatCalculator.Calculate(state, list, HammerOfAsh, 20);
        Assert.Equal(150, hammer[CalcAffixStatRow.AttackCritDamage].ResultValue, 6); // 灰烬之锤无物理 tag
    }

    [Fact]
    public void TaggedCritDamage_DoesNotAffectDotOrSummonModeDamage()
    {
        // 持续伤害不暴击（当前 Dot 模型不读取 攻击/法术 暴击伤害行）：持续模式下的持续秒伤与基线一致
        Skill flames = SkillDatabase.Default.Find("Path_of_Flames")!;
        Skill summon = SkillDatabase.Default.Find("Summon_Fire_Magus")!;

        static CalculatorComputationResult Compute(BuildAffixList list, Skill skill, DamageCalcMode mode)
            => CalculatorComputation.Compute(new CalculatorComputationInput(
                list, 95, 90, 100, 100, 100, skill.Id, 0, skill, 20, null, CalcMode: mode));

        CalculatorComputationResult dotBefore = Compute(ListOf(), flames, DamageCalcMode.Dot);
        CalculatorComputationResult dotAfter = Compute(ListOf("+50% 火焰技能暴击伤害"), flames, DamageCalcMode.Dot);
        Assert.NotNull(dotBefore.Dot);
        Assert.NotNull(dotAfter.Dot);
        Assert.Equal(dotBefore.Dot!.ContinuousDps, dotAfter.Dot!.ContinuousDps, 6);

        CalculatorComputationResult summonBefore = Compute(ListOf(), summon, DamageCalcMode.Summon);
        CalculatorComputationResult summonAfter = Compute(ListOf("+50% 火焰技能暴击伤害"), summon, DamageCalcMode.Summon);
        Assert.NotNull(summonBefore.Summon);
        Assert.NotNull(summonAfter.Summon);
        Assert.Equal(summonBefore.Summon!.Dps, summonAfter.Summon!.Dps, 6);
    }
}
