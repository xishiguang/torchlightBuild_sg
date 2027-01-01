using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 纠缠体系增伤核心口径（2027-01-01 技能模式口径调整）：
/// 1. 技能模式「纠缠」（法术主动技能）才视为纠缠法术，适配所有「纠缠」增伤；仅装备「法术纠缠」（Spell_Tangle）辅助不再自动视为纠缠（旧逻辑已删除，2026-12-29 旧口径）；
/// 2. 敌人最大附身纠缠数量默认 1，核心天赋「奇幻莫测」后 2；纠缠技能伤害按该数量乘算（点奇幻莫测后翻倍）；
/// 3. 激活纠缠数量 = 敌人最大附身数量（数量上限不截断附身数量，但参与「纠缠同调」(上限 − 可附身) × 40% 增伤）；
/// 4. 「纠缠伤害加深」为纠缠专属独立乘区（同类加深百分点相加后乘一次），并进入额外伤害加成明细与 DPS。
/// </summary>
public sealed class TangleSystemDamageTests
{
    private static Skill Skill(string id) => SkillDatabase.Default.Find(id)!;

    private static readonly AttackWeaponSnapshot TestWeapon = new(
        "测试法杖", new[] { "100 - 100 物理伤害", "1.5 攻击速度", "500 暴击值" }, Array.Empty<WeaponAffixText>());

    private static BuildAffixList ListOf(params string[] texts)
    {
        var lines = texts.Select(t => new BuildAffixLine("前缀 1", "T2", "测试", t, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("装备", "武器1", "测试物品", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static CalculatorComputationResult Compute(
        BuildAffixList list, Skill skill, IReadOnlyList<(Skill Support, int Level)>? supports = null,
        SpellSkillMode spellMode = SpellSkillMode.Normal)
        => CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, skill.Id, 0, skill, 20, TestWeapon,
            SkillHitMode: SkillHitMode.OneProjectile, SelectedSkillSupports: supports,
            SpellSkillMode: spellMode));

    [Fact]
    public void TangleMode_EnablesTangleBonuses_AndSpellTangleSupportAloneNoLongerDoes()
    {
        Skill chromatic = Skill("Chromatic_Shot"); // 自带标签不含「纠缠」
        Assert.False(chromatic.HasTag("纠缠"));
        BuildAffixList list = ListOf("+9% 纠缠伤害", "+5% 纠缠持续时间");

        Assert.False(TangleResolver.IsTangleSkill(chromatic, null));
        var tangleSupports = new (Skill, int)[] { (Skill("Spell_Tangle"), 20) };
        // Resolver 仍能识别「法术纠缠」辅助，但计算链路只认技能模式
        Assert.True(TangleResolver.IsTangleSkill(chromatic, tangleSupports));

        // 普通模式（即使装了法术纠缠辅助）：不再视为纠缠，+9% 纠缠伤害不生效（旧逻辑已删除）
        CalculatorComputationResult normalWithSupport = Compute(list, chromatic, tangleSupports);
        CalculatorComputationResult normalBaseline = Compute(BuildAffixList.Empty, chromatic, tangleSupports);
        Assert.Equal(normalBaseline.Dps!.GenericIncreasePercent, normalWithSupport.Dps!.GenericIncreasePercent, 6);
        Assert.Equal(normalBaseline.Dps.TotalDps, normalWithSupport.Dps.TotalDps, 4);

        // 直接调用 AffixStatCalculator：isTangleSkill: true 时纠缠伤害进入普通增伤池与合并行
        var statsDict = AffixStatCalculator.Calculate(list, 100, 100, 100, chromatic, 20, isTangleSkill: true);
        StatAffixResult merged = AffixStatCalculator.BuildMergedNormalDamageBonusRow(
            list, statsDict, chromatic, isNearEnemy: true, hasCurseSource: false, isTangleSkill: true);
        Assert.Contains(merged.Contributions, c => c.Kind == StatAffixContributionKind.Percent && Math.Abs(c.TotalValue - 9.0) < 1e-6);

        // 技能模式「纠缠」：视为纠缠法术，+9% 纠缠伤害进入普通增伤池与 DPS
        CalculatorComputationResult tangle = Compute(list, chromatic, tangleSupports, SpellSkillMode.Tangle);
        Assert.Contains(tangle.Dps!.GenericContributions, c => c.Text.Contains("纠缠伤害", StringComparison.Ordinal));
        // 相比同样带 Spell_Tangle 但无 +9% 纠缠伤害的版本，普通增伤多出 9 个百分点，DPS 严格按普通增伤池放大
        CalculatorComputationResult tangleBaseline = Compute(BuildAffixList.Empty, chromatic, tangleSupports, SpellSkillMode.Tangle);
        double expectedRatio = (100.0 + tangleBaseline.Dps!.GenericIncreasePercent + 9.0)
            / (100.0 + tangleBaseline.Dps.GenericIncreasePercent);
        Assert.Equal(expectedRatio, tangle.Dps.TotalDps / tangleBaseline.Dps.TotalDps, 5);
    }

    [Fact]
    public void ActiveTangleCount_EqualsEnemyMaxAttachCount_CapOnlyAffectsHarmony()
    {
        // 默认：怪物附身 1、可附身 1、激活纠缠 1
        TangleSnapshot empty = TangleResolver.Resolve(BuildAffixList.Empty);
        Assert.Equal(1, empty.AttachLimitPerEnemy);
        Assert.Equal(1, empty.ActiveCount);

        const string miracleText = "你可以对敌人附着 1 个额外纠缠\n额外 -30% 纠缠持续时间\n（神格生效上限：1）";
        // 点出奇幻莫测：+1 额外附着 → 对单可附着 2、激活纠缠 2
        TangleSnapshot withMiracle = TangleResolver.Resolve(ListOf(miracleText));
        Assert.Equal(1, withMiracle.ExtraAttachBonus);
        Assert.Equal(2, withMiracle.AttachLimitPerEnemy);
        Assert.Equal(2, withMiracle.ActiveCount);
        Assert.Equal(2, withMiracle.Cap); // 基础数量上限 2（用于纠缠同调空位计算）

        // 数量上限加得再高或压到 0 都不改变敌人最大附身数与激活数（上限仅参与纠缠同调增伤）
        BuildAffixList highCapList = ListOf(miracleText, "+2 纠缠数量上限");
        BuildAffixList lowCapList = ListOf(miracleText, "-2 纠缠数量上限");
        TangleSnapshot highCap = TangleResolver.Resolve(highCapList);
        TangleSnapshot lowCap = TangleResolver.Resolve(lowCapList);
        Assert.Equal(4, highCap.Cap);
        Assert.Equal(0, lowCap.Cap);
        Assert.Equal(2, highCap.ActiveCount);
        Assert.Equal(2, lowCap.ActiveCount);

        Skill chromatic = Skill("Chromatic_Shot");
        BuildAffixList damageA = ListOf(miracleText, "+2 纠缠数量上限", "每有 1 个激活纠缠，额外 +10% 伤害");
        BuildAffixList damageB = ListOf(miracleText, "-2 纠缠数量上限", "每有 1 个激活纠缠，额外 +10% 伤害");
        CalculatorComputationResult resA = Compute(damageA, chromatic);
        CalculatorComputationResult resB = Compute(damageB, chromatic);
        // 2 个激活纠缠 → 「每有 1 个激活纠缠，额外 +10% 伤害」折算为 +20%（而非按上限 4 放大成 +40%）
        Assert.Equal(2.0, resA.StatResults[CalcAffixStatRow.TangleCount].ResultValue, 6);
        Assert.Equal(20.0, resA.StatResults[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 5);
        Assert.Equal(resB.Dps!.TotalDps, resA.Dps!.TotalDps, 4);

        // 未点奇幻莫测（激活 1）时点出奇幻莫测（激活 2）：「每有 1 个激活纠缠，额外 +10% 伤害」从 +10% 变 +20%
        CalculatorComputationResult oneActive = Compute(ListOf("每有 1 个激活纠缠，额外 +10% 伤害"), chromatic);
        Assert.Equal(1.0, oneActive.StatResults[CalcAffixStatRow.TangleCount].ResultValue, 6);
        Assert.Equal(10.0, oneActive.StatResults[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 5);
    }

    [Fact]
    public void TangleDamageDeepen_IsSingleAdditiveMultiplier_ForTangleSkillOnly_InRowDetailAndDps()
    {
        Skill chromatic = Skill("Chromatic_Shot");
        var tangleSupports = new (Skill, int)[] { (Skill("Spell_Tangle"), 20) };
        BuildAffixList deepenList = ListOf("+(40-50)% 纠缠伤害加深", "+20% 纠缠伤害加深"); // 区间取上限 50 + 20 = 70

        // 收集来源：2 条来源，TotalValue 合计 70
        List<StatAffixContribution> sources = AffixStatCalculator.CollectTangleDeepenContributions(deepenList);
        Assert.Equal(2, sources.Count);
        Assert.Equal(70.0, sources.Sum(c => c.TotalValue), 6);
        Assert.All(sources, c => Assert.Equal(AffixStatCalculator.TangleDeepenCustomLabel, c.CustomLabel));

        // 非纠缠技能：不享受纠缠伤害加深，额外伤害加成行不含加深
        CalculatorComputationResult nonTangleWith = Compute(deepenList, chromatic);
        CalculatorComputationResult nonTangleWithout = Compute(BuildAffixList.Empty, chromatic);
        Assert.Equal(nonTangleWithout.Dps!.TotalDps, nonTangleWith.Dps!.TotalDps, 4);
        Assert.Equal(nonTangleWithout.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor,
            nonTangleWith.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 6);

        // 纠缠技能（技能模式「纠缠」）：加深合并为一个乘区 ×1.70（不是逐条相乘 ×1.5×1.2），计入额外伤害加成行与 DPS，且不进普通增伤池
        CalculatorComputationResult tangleWith = Compute(deepenList, chromatic, tangleSupports, SpellSkillMode.Tangle);
        CalculatorComputationResult tangleWithout = Compute(BuildAffixList.Empty, chromatic, tangleSupports, SpellSkillMode.Tangle);

        StatAffixResult extraRow = tangleWith.StatResults[CalcAffixStatRow.ExtraDamageBonus];
        Assert.Equal(tangleWithout.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor * 1.70,
            extraRow.ExtraFactor, 5);
        Assert.Contains(extraRow.Contributions, c => c.CustomLabel == AffixStatCalculator.TangleDeepenCustomLabel && Math.Abs(c.TotalValue - 50) < 1e-6);
        Assert.Contains(extraRow.Contributions, c => c.CustomLabel == AffixStatCalculator.TangleDeepenCustomLabel && Math.Abs(c.TotalValue - 20) < 1e-6);
        // 两个来源在明细合并里对应的数值之和 = 70%（与 ×1.70 乘区一致）
        Assert.Equal(70.0, extraRow.Contributions
            .Where(c => c.CustomLabel == AffixStatCalculator.TangleDeepenCustomLabel).Sum(c => c.TotalValue), 6);

        // DPS 放大严格等于加深乘区 1.70 倍（基础点伤、速度、普通增伤均未变）
        Assert.Equal(1.70, tangleWith.Dps!.TotalDps / tangleWithout.Dps!.TotalDps, 5);
        Assert.Equal(tangleWithout.Dps.GenericIncreasePercent, tangleWith.Dps.GenericIncreasePercent, 6);

        // ComputeExtraDamageByElement 直接调用同样按 isTangleSkill 生效且只乘一次
        double factorNonTangle = AffixStatCalculator.ComputeExtraDamageByElement(deepenList, chromatic, isTangleSkill: false).Factors[0];
        double factorTangle = AffixStatCalculator.ComputeExtraDamageByElement(deepenList, chromatic, isTangleSkill: true).Factors[0];
        Assert.Equal(1.0, factorNonTangle, 6);
        Assert.Equal(1.70, factorTangle, 6);
    }

    [Fact]
    public void ExtraTangleDamageLabel_MatchesSpellTangleSupportedSkill()
    {
        Skill chromatic = Skill("Chromatic_Shot");
        bool isAttack = OutputRowVisibility.IsAttackSkill(chromatic);
        Assert.True(AffixStatCalculator.ExtraDamageLabelApplies("纠缠伤害", chromatic, isAttack, out bool[] allMask, isTangleSkill: true));
        Assert.All(allMask, m => Assert.True(m));
        Assert.False(AffixStatCalculator.ExtraDamageLabelApplies("纠缠伤害", chromatic, isAttack, out _, isTangleSkill: false));
    }

    [Fact]
    public void TangleSkillDamage_MultipliesByEnemyMaxAttachCount_FantasticFableDoublesDamage()
    {
        Skill chromatic = Skill("Chromatic_Shot");
        var tangleSupports = new (Skill, int)[] { (Skill("Spell_Tangle"), 20) };
        const string miracleText = "你可以对敌人附着 1 个额外纠缠\n额外 -30% 纠缠持续时间\n（神格生效上限：1）";

        CalculatorComputationResult oneAttach = Compute(BuildAffixList.Empty, chromatic, tangleSupports, SpellSkillMode.Tangle);
        CalculatorComputationResult twoAttach = Compute(ListOf(miracleText), chromatic, tangleSupports, SpellSkillMode.Tangle);
        Assert.Equal(1.0, oneAttach.StatResults[CalcAffixStatRow.TangleCount].ResultValue, 6);
        Assert.Equal(2.0, twoAttach.StatResults[CalcAffixStatRow.TangleCount].ResultValue, 6);
        // 默认敌人最大附身 1 → ×1；点出奇幻莫测后最大附身 2 → 纠缠技能伤害翻倍
        Assert.Equal(2.0, twoAttach.Dps!.TotalDps / oneAttach.Dps!.TotalDps, 5);

        // 非纠缠技能不受附身数量乘算影响
        CalculatorComputationResult nonTangleOne = Compute(BuildAffixList.Empty, chromatic);
        CalculatorComputationResult nonTangleTwo = Compute(ListOf(miracleText), chromatic);
        Assert.Equal(nonTangleOne.Dps!.TotalDps, nonTangleTwo.Dps!.TotalDps, 4);

        // 上限增减不改变敌人最大附身数量与附身乘算；每激活纠缠词缀与附身乘算独立叠乘
        CalculatorComputationResult highCap = Compute(
            ListOf(miracleText, "+2 纠缠数量上限", "每有 1 个激活纠缠，额外 +10% 伤害"), chromatic, tangleSupports, SpellSkillMode.Tangle);
        CalculatorComputationResult lowCap = Compute(
            ListOf(miracleText, "-2 纠缠数量上限", "每有 1 个激活纠缠，额外 +10% 伤害"), chromatic, tangleSupports, SpellSkillMode.Tangle);
        Assert.Equal(highCap.Dps!.TotalDps, lowCap.Dps!.TotalDps, 4);
        Assert.Equal(1.20 * 2.0, highCap.Dps.TotalDps / oneAttach.Dps!.TotalDps, 5);
    }

    [Fact]
    public void TangleHarmony_GrantsFortyPercentPerUnusedAttachSlot_IndependentMultiplier()
    {
        Skill chromatic = Skill("Chromatic_Shot");
        var tangleSupports = new (Skill, int)[] { (Skill("Spell_Tangle"), 20) };
        const string harmonyText = "拥有纠缠同调\n额外 +25% 法术伤害";
        const string extraOnlyText = "额外 +25% 法术伤害";
        const string miracleText = "你可以对敌人附着 1 个额外纠缠\n额外 -30% 纠缠持续时间\n（神格生效上限：1）";

        Assert.True(TangleResolver.HasTangleHarmony(ListOf(harmonyText)));
        Assert.False(TangleResolver.HasTangleHarmony(ListOf(extraOnlyText)));

        // 默认上限 2、可附身 1 → 同调额外 (2 − 1) × 40% = +40%（独立于 +25% 法术伤害）
        CalculatorComputationResult harmony = Compute(ListOf(harmonyText), chromatic, tangleSupports, SpellSkillMode.Tangle);
        CalculatorComputationResult extraOnly = Compute(ListOf(extraOnlyText), chromatic, tangleSupports, SpellSkillMode.Tangle);
        Assert.Equal(1.40, harmony.Dps!.TotalDps / extraOnly.Dps!.TotalDps, 5);
        Assert.Equal(extraOnly.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor * 1.40,
            harmony.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 5);
        Assert.Contains(harmony.StatResults[CalcAffixStatRow.ExtraDamageBonus].Contributions,
            c => c.CustomLabel == "纠缠同调" && Math.Abs(c.TotalValue - 40) < 1e-6);

        // 点出奇幻莫测：可附身 2 = 上限 2 → 无空余位，同调额外 0%（两边均按附身 2 乘算，比值回到 1）
        CalculatorComputationResult harmonyMiracle = Compute(ListOf(harmonyText, miracleText), chromatic, tangleSupports, SpellSkillMode.Tangle);
        CalculatorComputationResult extraMiracle = Compute(ListOf(extraOnlyText, miracleText), chromatic, tangleSupports, SpellSkillMode.Tangle);
        Assert.Equal(1.0, harmonyMiracle.Dps!.TotalDps / extraMiracle.Dps!.TotalDps, 5);
        Assert.DoesNotContain(harmonyMiracle.StatResults[CalcAffixStatRow.ExtraDamageBonus].Contributions,
            c => c.CustomLabel == "纠缠同调");

        // 上限 +2 提高到 4、可附身仍 1 → 同调额外 (4 − 1) × 40% = +120%
        CalculatorComputationResult harmonyHighCap = Compute(ListOf(harmonyText, "+2 纠缠数量上限"), chromatic, tangleSupports, SpellSkillMode.Tangle);
        CalculatorComputationResult extraHighCap = Compute(ListOf(extraOnlyText, "+2 纠缠数量上限"), chromatic, tangleSupports, SpellSkillMode.Tangle);
        Assert.Equal(2.20, harmonyHighCap.Dps!.TotalDps / extraHighCap.Dps!.TotalDps, 5);
    }

    [Fact]
    public void TangleNecklaceDoubleLine_GrantsExtraAttachAndDeepenTogether()
    {
        // 项链至臻词缀同一条两行文本：第一行额外附着 +1，第二行纠缠伤害加深
        BuildAffixList list = ListOf("你可以对敌人附着 1 个额外纠缠\n+(20-25)% 纠缠伤害加深", "+2 纠缠数量上限");
        TangleSnapshot snap = TangleResolver.Resolve(list);
        Assert.Equal(1, snap.ExtraAttachBonus);
        Assert.Equal(2, snap.AttachLimitPerEnemy); // 1 + 1 = 2（奇幻莫测同理；若再点奇幻莫测则为 3）
        Assert.Equal(2, snap.ActiveCount);         // 上限 4 不截断也不放大

        BuildAffixList twoAttach = ListOf(
            "你可以对敌人附着 1 个额外纠缠\n+(20-25)% 纠缠伤害加深",
            "你可以对敌人附着 1 个额外纠缠\n额外 -30% 纠缠持续时间",
            "+4 纠缠数量上限");
        TangleSnapshot snap2 = TangleResolver.Resolve(twoAttach);
        Assert.Equal(4, snap2.Cap); // 数量上限 clamp(2+4, 0, 4) = 4（用于纠缠同调空位计算）
        Assert.Equal(2, snap2.ExtraAttachBonus); // 2 条额外附着各 +1 → +2
        Assert.Equal(3, snap2.ActiveCount); // 怪物可附身 = 1 + 2 = 3，激活数 = 3（不受上限截断）
    }
}
