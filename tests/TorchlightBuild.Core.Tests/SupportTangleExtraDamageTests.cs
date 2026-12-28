using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 计算页「额外伤害加成」并入当前主技能辅助词条（法术集中、散射、法术纠缠、多重纠缠、纠缠聚势），
/// 以及纠缠数量上限 / 额外附着 / 激活纠缠数解析与「每有 1 个激活纠缠」按数量放大的回归测试。
/// </summary>
public sealed class SupportTangleExtraDamageTests
{
    private static Skill Skill(string id) => SkillDatabase.Default.Find(id)!;

    private static readonly AttackWeaponSnapshot TestWeapon = new(
        "测试武器", new[] { "100 - 100 物理伤害", "1.5 攻击速度", "500 暴击值" }, Array.Empty<WeaponAffixText>());

    private static BuildAffixList ListOf(params string[] texts)
    {
        var lines = texts.Select(t => new BuildAffixLine("前缀 1", "T1", "测试", t, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("装备", "武器1", "测试物品", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static CalculatorComputationResult Compute(
        BuildAffixList list,
        Skill skill,
        IReadOnlyList<(Skill Support, int Level)>? supports = null)
        => CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, skill.Id, 0, skill, 20, TestWeapon,
            SkillHitMode: SkillHitMode.OneProjectile, SelectedSkillSupports: supports));

    [Fact]
    public void ExtraDamageBonusRow_IncludesSupportExtraDamage_WithoutDoubleCountingInDps()
    {
        Skill chromatic = Skill("Chromatic_Shot");
        var supports = new (string Id, int Lv)[]
        {
            ("Spell_Concentration", 20), // 法术集中：被辅助技能额外 +30% 伤害
            ("Multiple_Projectiles", 20), // 散射：+2 投射物 + 被辅助技能额外 +15% 伤害
            ("Spell_Tangle", 20), // 法术纠缠：被辅助技能额外 +25% 伤害
            ("Manifold_Entanglement", 20), // 多重纠缠：被辅助技能额外 +20% 伤害
        }.Select(x => (Skill(x.Id), x.Lv)).ToList();

        CalculatorComputationResult baseline = Compute(BuildAffixList.Empty, chromatic);
        Assert.Equal(0.0, baseline.StatResults[CalcAffixStatRow.ExtraDamageBonus].ResultValue, 6);

        CalculatorComputationResult withSupports = Compute(BuildAffixList.Empty, chromatic, supports);
        StatAffixResult row = withSupports.StatResults[CalcAffixStatRow.ExtraDamageBonus];

        foreach (string title in new[] { "辅助 · 法术集中", "辅助 · 散射", "辅助 · 法术纠缠", "辅助 · 多重纠缠" })
        {
            Assert.Contains(row.Contributions, c => c.ItemTitle == title);
        }

        // 1.30 × 1.15 × 1.25 × 1.20 = 2.2425 → 折算额外伤害加成 +124.25%
        Assert.Equal(124.25, row.ResultValue, 4);
        Assert.Contains("辅助技能", row.FormulaHint);

        // DPS 仍只叠乘一次辅助额外乘区（不因 ExtraDamageBonus 行合并而重复计算）
        Assert.Equal(2.2425, withSupports.Dps!.TotalDps / baseline.Dps!.TotalDps, 5);
    }

    [Fact]
    public void TangleSnapshot_ComputesCapAndActiveCount_AndScalesPerActiveTangleAffixes()
    {
        BuildAffixList list = ListOf(
            "+2 纠缠数量上限",
            "你可以对敌人附着 1 个额外纠缠\n额外 -30% 纠缠持续时间",
            "你可以对敌人附着 1 个额外纠缠",
            "每有 1 个激活纠缠，+(150-180) 法术暴击值，暴击时额外 +(18-23)% 伤害");

        TangleSnapshot snap = TangleResolver.Resolve(list);
        Assert.Equal(4, snap.Cap); // 2 + 2 = 4（最大上限 4）
        Assert.Equal(2, snap.ExtraAttachBonus);
        Assert.Equal(3, snap.AttachLimitPerEnemy); // 基础 1 + 额外 2 = 3
        Assert.Equal(3, snap.ActiveCount); // min(4, 3) = 3

        Skill chromatic = Skill("Chromatic_Shot");
        CalculatorComputationResult result = Compute(list, chromatic);

        // 「其他 · 纠缠数量」行直接显示激活纠缠数量
        Assert.Equal(3.0, result.StatResults[CalcAffixStatRow.TangleCount].ResultValue, 6);

        // 「每有 1 个激活纠缠，暴击时额外 +23% 伤害」×3 = 69% 作为一个独立乘区进入额外伤害加成
        StatAffixResult extraRow = result.StatResults[CalcAffixStatRow.ExtraDamageBonus];
        Assert.Contains(extraRow.Contributions, c => c.Kind == StatAffixContributionKind.Extra && Math.Abs(c.TotalValue - 69.0) < 1e-6);
        Assert.Equal(1.69, extraRow.ExtraFactor, 5);

        // 同行法术暴击值 +(150-180) 也按 3 个激活纠缠放大：180 × 3 = 540
        Assert.Contains(result.StatResults[CalcAffixStatRow.SpellCritChance].Contributions,
            c => c.Kind == StatAffixContributionKind.Flat && Math.Abs(c.TotalValue - 540.0) < 1e-6);

        // 数量上限最大封顶 4：再堆 +2 上限也不会超过 4
        TangleSnapshot capped = TangleResolver.Resolve(ListOf("+2 纠缠数量上限", "+2 纠缠数量上限", "你可以对敌人附着 1 个额外纠缠"));
        Assert.Equal(4, capped.Cap);

        // 「每拥有 +1 哨卫数量上限」转换行不被误当固定 +1，只按实际哨卫上限增量转换
        Assert.Equal(0, TangleResolver.Resolve(ListOf("每拥有 +1 哨卫数量上限，+1 纠缠数量上限")).CapBonus);
        Assert.Equal(1, TangleResolver.Resolve(ListOf("+1 哨卫数量上限\n每拥有 +1 哨卫数量上限，+1 纠缠数量上限")).CapBonus);
    }

    [Fact]
    public void TangleSurgeSupport_MultipliesByActiveTangles_InRowAndSupportResult()
    {
        Skill chromatic = Skill("Chromatic_Shot");
        BuildAffixList list = ListOf(
            "+2 纠缠数量上限",
            "你可以对敌人附着 1 个额外纠缠",
            "你可以对敌人附着 1 个额外纠缠"); // cap 4, attach 3 → active 3
        var surge = new (Skill Support, int Level)[] { (Skill("Tangle_Surge"), 20) };

        SupportDamageResult sd = SupportDamageResolver.Resolve(surge, chromatic, hasCurseSource: false, isNearEnemy: true, activeTangleCount: 3);
        Assert.Contains(sd.ElementExtraContributions.SelectMany(x => x),
            c => c.ItemTitle == "辅助 · 纠缠聚势" && Math.Abs(c.Value - 30.0) < 1e-6 && c.TierBadge.Contains("3 个纠缠"));

        CalculatorComputationResult result = Compute(list, chromatic, surge);
        StatAffixResult extraRow = result.StatResults[CalcAffixStatRow.ExtraDamageBonus];
        Assert.Contains(extraRow.Contributions, c => c.ItemTitle == "辅助 · 纠缠聚势" && Math.Abs(c.TotalValue - 30.0) < 1e-6);
        Assert.Equal(30.0, extraRow.ResultValue, 5);
        Assert.Equal(3.0, result.StatResults[CalcAffixStatRow.TangleCount].ResultValue, 6);
    }
}
