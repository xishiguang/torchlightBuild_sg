using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 影袭 · 幻影：
/// 初始幻影数量 0；每个幻影与玩家使用相同攻击技能、伤害与玩家一样；本体始终计 1 次完整伤害；
/// 多个幻影同时击中同一目标时，第 1 个幻影 100%，其余每个额外 -70%（×0.30），固定比例不逐次累乘；
/// 「额外 ±X% 幻影伤害」独立相乘，仅作用于幻影；概率来源（渎影项链 33% 几率 +3/+4）按期望值折算；
/// 凋零刺击默认按满 5 层增益（+1 幻影数量与每层 +3% 腐蚀伤害叠乘）。
/// </summary>
public class PhantomTests
{
    private static readonly Skill ThunderSpike = SkillDatabase.Default.Find("Thunder_Spike")!;   // 主动 / 攻击 / 近战 / 闪电 / 影袭
    private static readonly Skill WiltSpike = SkillDatabase.Default.Find("Wilt_Spike")!;         // 主动 / 攻击 / 近战 / 腐蚀 / 影袭
    private static readonly Skill LeapAttack = SkillDatabase.Default.Find("Leap_Attack")!;       // 非影袭：位移 / 攻击 / 近战 / 物理
    private static readonly Skill ChromaticShot = SkillDatabase.Default.Find("Chromatic_Shot")!; // 非影袭：法术 / 投射物
    private static readonly Skill Haunt = SkillDatabase.Default.Find("Haunt")!;                  // 辅助：影袭 · 被辅助技能 +2 幻影数量

    private static AttackWeaponSnapshot Weapon()
        => new("测试武器", new[] { "100 - 100 物理伤害", "500 暴击值", "2 攻击速度" }, Array.Empty<WeaponAffixText>());

    private static BuildAffixList ListOf(params string[] texts)
    {
        var group = new BuildAffixGroup(
            "装备", "测试", "测试装备", string.Empty, "#FFFFFF",
            texts.Select(t => new BuildAffixLine("测试", "T1", "测试词缀", t, IsEmpty: false)).ToList());
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, group.AffixCount, 0);
    }

    private static CalculatorComputationResult Compute(Skill skill, BuildAffixList list, IReadOnlyList<(Skill Support, int Level)>? supports = null)
        => CalculatorComputation.Compute(new CalculatorComputationInput(
            AffixList: list,
            Level: 90,
            EnemyLevel: 90,
            Strength: 0,
            Intelligence: 0,
            Dexterity: 0,
            SelectedSkillId: skill.Id,
            SelectedSkillRowIndex: 0,
            SelectedSkill: skill,
            SelectedSkillLevel: 20,
            Weapon: Weapon(),
            SelectedSkillSupports: supports));

    [Fact]
    public void Resolve_ZeroPhantom_IsBodyOnly_AndNonPhantomSkillReturnsNone()
    {
        PhantomSnapshot zero = PhantomResolver.Resolve(ThunderSpike, 20);
        Assert.True(zero.IsPhantomSkill);
        Assert.Equal(GameConstants.PhantomInitialCount, zero.DeterministicPhantomCount);
        Assert.Equal(0, zero.ExpectedProcPhantomCount, 9);
        Assert.Equal(0, zero.ExpectedPhantomCount, 9);
        Assert.Equal(0, zero.EffectivePhantomHits, 9);
        Assert.Equal(1.0, zero.PhantomDamageFactor, 9);
        Assert.Equal(1.0, zero.SingleTargetFactor, 9); // 仅本体 1 次
        Assert.False(zero.HasAnyEffect);
        Assert.Empty(zero.Sources);

        // 非影袭技能即使有「+2 幻影数量」也不适用幻影
        PhantomSnapshot none = PhantomResolver.Resolve(ChromaticShot, 20, ListOf("+2 幻影数量"));
        Assert.False(none.IsPhantomSkill);
        Assert.Equal(PhantomSnapshot.None, none);
        Assert.Equal(1.0, none.SingleTargetFactor, 9);
        Assert.Empty(none.Sources);
    }

    [Fact]
    public void Resolve_SumsFixedCount_MultipliesExtraDamage_AndAppliesSameTargetPenalty()
    {
        BuildAffixList list = ListOf(
            "+1 幻影数量",
            "+2 幻影数量\n额外 +40% 幻影伤害",
            "+1  幻影数量",
            "额外 -5% 幻影伤害",
            "范围内的所有传奇中型天赋还获得： 额外 +6% 幻影伤害",
            "增益层数达到上限时，+1 幻影数量",
            "幻影击中敌人时， 10% 几率 +30% 攻击速度，持续 2 秒",
            "+(100-150)% 幻影索敌范围");

        PhantomSnapshot snap = PhantomResolver.Resolve(ThunderSpike, 20, list);

        Assert.Equal(4, snap.DeterministicPhantomCount);
        Assert.Equal(0, snap.ExpectedProcPhantomCount, 9);
        Assert.Equal(4, snap.ExpectedPhantomCount, 9);
        Assert.Equal(1.33, snap.PhantomDamageFactor, 9); // 1.40 × 0.95
        Assert.Equal(33, snap.PhantomDamagePercent, 9);
        Assert.Equal(1 + 0.30 * 3, snap.EffectivePhantomHits, 9); // 第 1 个 100%，其余 3 个各 30%
        Assert.Equal(1 + 1.33 * 1.9, snap.SingleTargetFactor, 9);

        Assert.Equal(3, snap.Sources.Count(s => s.Kind == PhantomSourceKind.Count));
        Assert.Equal(2, snap.Sources.Count(s => s.Kind == PhantomSourceKind.ExtraDamage));
        Assert.DoesNotContain(snap.Sources, s => s.Text.Contains("范围内", StringComparison.Ordinal));
        Assert.DoesNotContain(snap.Sources, s => s.Text.Contains("攻击速度", StringComparison.Ordinal));
        Assert.DoesNotContain(snap.Sources, s => s.Text.Contains("索敌范围", StringComparison.Ordinal));
        Assert.DoesNotContain(snap.Sources, s => s.Text.Contains("增益层数达到上限", StringComparison.Ordinal));
        Assert.Contains("同目标等效命中", snap.Describe());
    }

    [Fact]
    public void Resolve_ProbabilisticProc_UsesExpectedValue_IncludingZeroBaseBranch()
    {
        // 仅概率来源：33% 几率 +3 → 期望数量 0.99；未触发时无幻影（非线性），E[g] = 0.33 × (1 + 0.30×2) = 0.528
        PhantomSnapshot procOnly = PhantomResolver.Resolve(
            ThunderSpike, 20, ListOf("使用影袭技能时，有 33% 几率 +3 幻影数量"));
        Assert.Equal(0, procOnly.DeterministicPhantomCount);
        Assert.Equal(0.99, procOnly.ExpectedProcPhantomCount, 9);
        Assert.Equal(0.99, procOnly.ExpectedPhantomCount, 9);
        Assert.Equal(0.33 * 1.6, procOnly.EffectivePhantomHits, 9);
        Assert.Equal(1 + 0.528, procOnly.SingleTargetFactor, 9);
        Assert.Single(procOnly.Sources);
        Assert.True(procOnly.Sources[0].IsProbabilistic);

        // 固定 2 个 + 33% 几率 +4（期望 1.32）：固定幻影 ≥ 1 时为线性，g(2 + 1.32) = 1 + 0.30 × 2.32
        PhantomSnapshot withBase = PhantomResolver.Resolve(
            ThunderSpike, 20, ListOf("+2 幻影数量", "使用影袭技能时，有 33% 几率 +4 幻影数量"));
        Assert.Equal(2, withBase.DeterministicPhantomCount);
        Assert.Equal(1.32, withBase.ExpectedProcPhantomCount, 9);
        Assert.Equal(3.32, withBase.ExpectedPhantomCount, 9);
        Assert.Equal(1 + 0.30 * 2.32, withBase.EffectivePhantomHits, 9);
        Assert.Equal(1 + (1 + 0.30 * 2.32), withBase.SingleTargetFactor, 9);
    }

    [Fact]
    public void Resolve_SupportHaunt_AddsTwoPhantoms_AndWiltSpikeFullStacksAddsOneWithCorrosionBuff()
    {
        // 辅助「惑影重重」：被辅助技能 +2 幻影数量 → 2 个幻影：本体 1 + 幻影 (1 + 0.30×1) = ×2.3
        PhantomSnapshot haunt = PhantomResolver.Resolve(ThunderSpike, 20, null, new[] { (Haunt, 20) });
        Assert.Equal(2, haunt.DeterministicPhantomCount);
        Assert.Equal(1 + 1.3, haunt.SingleTargetFactor, 9);
        PhantomSource supportSource = Assert.Single(haunt.Sources);
        Assert.Equal(PhantomSourceKind.Count, supportSource.Kind);
        Assert.Equal("辅助技能", supportSource.SourceBadge);
        Assert.Equal(2, supportSource.CountContribution, 9);

        // 凋零刺击满 5 层：+1 幻影数量（单目标 ×2）且每层 +3% 腐蚀伤害（叠乘 1.03^5）
        PhantomSnapshot wilt = PhantomResolver.Resolve(WiltSpike, 20);
        Assert.Equal(1, wilt.DeterministicPhantomCount);
        Assert.Equal(2.0, wilt.SingleTargetFactor, 9);
        Assert.Equal(5, wilt.SelfBuffStacks);
        Assert.Equal(3, wilt.SelfBuffCorrosionExtraPercentPerStack, 9);
        Assert.Equal(Math.Pow(1.03, 5), wilt.SelfBuffCorrosionFactor, 9);
        Assert.Contains(wilt.Sources, s => s.Kind == PhantomSourceKind.Count && s.SourceBadge == "技能自身");
        Assert.Contains("满 5 层", wilt.Describe());

        // 非影袭技能挂载惑影重重也不适用幻影
        PhantomSnapshot nonPhantom = PhantomResolver.Resolve(ChromaticShot, 20, null, new[] { (Haunt, 20) });
        Assert.False(nonPhantom.IsPhantomSkill);
        Assert.Equal(1.0, nonPhantom.SingleTargetFactor, 9);
    }

    [Fact]
    public void Computation_PhantomCountAndDamage_ScaleDps_ForPhantomSkillsOnly()
    {
        // 雷光刺击（影袭）：无幻影来源 → 仅本体 ×1
        CalculatorComputationResult plain = Compute(ThunderSpike, BuildAffixList.Empty);
        Assert.True(plain.Dps!.Phantom!.IsPhantomSkill);
        Assert.False(plain.Dps.Phantom.HasAnyEffect);
        Assert.Equal(1.0, plain.Dps.Phantom.SingleTargetFactor, 9);
        Assert.Equal(1.0, plain.Dps.Elements.Single().PhantomFactor, 9);

        // +2 幻影数量 / 额外 +40% 幻影伤害：同目标 g(2) = 1.3，D = 1.4 → 总倍率 1 + 1.4×1.3 = 2.82
        BuildAffixList phantomList = ListOf("+2 幻影数量\n额外 +40% 幻影伤害");
        CalculatorComputationResult boosted = Compute(ThunderSpike, phantomList);
        PhantomSnapshot snap = boosted.Dps!.Phantom!;
        Assert.Equal(2, snap.DeterministicPhantomCount);
        Assert.Equal(1.4, snap.PhantomDamageFactor, 9);
        Assert.Equal(2.82, snap.SingleTargetFactor, 9);
        Assert.Equal(plain.Dps.TotalDps * 2.82, boosted.Dps.TotalDps, 4);
        foreach (DpsElementResult el in boosted.Dps.Elements)
        {
            DpsElementResult baseline = plain.Dps.Elements.Single(e => e.Index == el.Index);
            Assert.Equal(2.82, el.PhantomFactor, 9);
            Assert.Equal(baseline.Dps * 2.82, el.Dps, 4);
        }

        Assert.Contains("影袭幻影", boosted.Dps.FormulaHint);
        Assert.Contains("同目标等效命中", boosted.Dps.FormulaHint);

        // 非影袭技能（灰烬之锤）带相同词缀不获得幻影收益
        Skill nonPhantom = SkillDatabase.Default.Find("Hammer_of_Ash")!;
        CalculatorComputationResult leapPlain = Compute(nonPhantom, BuildAffixList.Empty);
        CalculatorComputationResult leapWithList = Compute(nonPhantom, phantomList);
        Assert.False(leapWithList.Dps!.Phantom!.IsPhantomSkill);
        Assert.Equal(1.0, leapWithList.Dps.Phantom.SingleTargetFactor, 9);
        Assert.Equal(leapPlain.Dps!.TotalDps, leapWithList.Dps.TotalDps, 6);
    }

    [Fact]
    public void Computation_WiltSpikeFullStacks_AppliesPhantomToAllElements_AndCorrosionBuffOnlyToCorrosion()
    {
        CalculatorComputationResult result = Compute(WiltSpike, BuildAffixList.Empty);
        PhantomSnapshot snap = result.Dps!.Phantom!;
        Assert.True(snap.IsPhantomSkill);
        Assert.Equal(1, snap.DeterministicPhantomCount);
        Assert.Equal(2.0, snap.SingleTargetFactor, 9);
        Assert.Equal(Math.Pow(1.03, 5), snap.SelfBuffCorrosionFactor, 9);
        Assert.NotEmpty(result.Dps.Elements);

        foreach (DpsElementResult el in result.Dps.Elements)
        {
            Assert.Equal(2.0, el.PhantomFactor, 9);
            Assert.Equal(
                el.Index == BasicFlatElements.Erosion ? Math.Pow(1.03, 5) : 1.0,
                el.SelfBuffFactor,
                9);
        }

        // 凋零刺击 100% 物理伤害转化为腐蚀伤害：腐蚀元素吃到满层增益，其他元素不受影响
        Assert.Contains(result.Dps.Elements, e => e.Index == BasicFlatElements.Erosion && e.SelfBuffFactor > 1.0);
        Assert.Contains("凋零刺击", result.Dps.FormulaHint);
        Assert.Contains("影袭幻影", result.Dps.FormulaHint);
    }
}
