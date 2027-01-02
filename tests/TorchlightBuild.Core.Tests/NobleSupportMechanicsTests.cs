using System.Text;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 崇高辅助技能（165 个）逐条机制实现测试：基础描述与 Tier 0/1/2 每行均被数值折算或登记为结构化机制；
/// 投射物数量固定、必定斩击、冷却时间覆盖、霰弹衰减、伤害幸运、魔力封印、条件 / 叠层与召唤物折算在计算链路生效。
/// </summary>
public sealed class NobleSupportMechanicsTests
{
    private static Skill Skill(string id) => SkillDatabase.Default.Find(id)!;

    private static readonly AttackWeaponSnapshot TestWeapon = new(
        "测试武器", new[] { "100 - 100 物理伤害", "1.5 攻击速度", "500 暴击值" }, Array.Empty<WeaponAffixText>());

    private static readonly SupportEffectContext RichContext = new(
        MaxMana: 3000, HasFightingWill: true, IsMoving: true, IsLifeNotFull: true,
        IsMonsterFrozen: true, IsMonsterParalyzed: true, HasCurseSource: true,
        NearbyEnemyCount: 1, GuideLayerCount: 3, SpellBurstStacks: 4, SummonCount: 3,
        Dominance: 40, EnemyStatusCount: 40, CursesOnSelf: 2, IsEliteEnemy: true,
        SkillRangePercent: 130, ProjectileCount: 3, SplitCount: 2, RayCount: 2,
        SlashChance: 20, ExtraIgniteStacks: 4, GroundChargeStacks: 3, ComboPoints: 4,
        GuideLayerUpper: 5, FocusValue: 200, BounceCount: 3, PenetrationCount: 2,
        SummonArmor: 5000, IsUsingGun: true, IsUsingCannon: true, MovementSpeedPercent: 50);

    private static SupportDamageResult Resolve(
        string supportId,
        int tier = 0,
        string? selectedSkillId = null,
        SupportEffectContext? ctx = null)
    {
        Skill support = Skill(supportId);
        Skill? selected = selectedSkillId is not null ? Skill(selectedSkillId)
            : (support.BoundSkillId is not null ? SkillDatabase.Default.Find(support.BoundSkillId) : null)
              ?? Skill("Focused_Slash");
        var eff = new[] { new EffectiveSupport(support, 20, 1.0, false, null, tier) };
        return SupportDamageResolver.Resolve(eff, selected, hasCurseSource: true, isNearEnemy: true, context: ctx ?? RichContext);
    }

    private static CalculatorComputationResult ComputeWithNoble(
        string selectedSkillId,
        string supportId,
        int tier = 0,
        AttackWeaponSnapshot? weapon = null)
    {
        var state = new BuildState();
        state.Skills.SetSkill(false, 0, selectedSkillId);
        state.Skills.SetSupport(false, 0, 4, supportId);
        state.Skills.SetSupportTier(false, 0, 4, tier);
        Skill skill = Skill(selectedSkillId);
        return CalculatorComputation.Compute(new CalculatorComputationInput(
            BuildAffixListBuilder.Build(state), 95, 90, 100, 100, 100,
            skill.Id, 0, skill, 20, weapon ?? TestWeapon,
            SelectedSkillSupports: new[] { (Skill(supportId), 20) },
            SupportTiers: new Dictionary<string, int> { [supportId] = tier },
            Dominance: 40, ActiveCurseSkillCount: 2));
    }

    [Fact]
    public void All_165_NobleSupportSkills_HaveEveryLineClassifiedAndMechanicsRecorded()
    {
        List<Skill> nobles = SkillDatabase.Default.AllSkills.Where(s => s.IsNobleSupport).ToList();
        Assert.Equal(165, nobles.Count);

        foreach (Skill support in nobles)
        {
            Assert.True(support.HasTierTexts);
            Assert.Equal(3, support.TierTexts.Count);
            for (int tier = 0; tier <= 2; tier++)
            {
                SupportDamageResult r = Resolve(support.Id, tier);
                Assert.NotNull(r.NobleMechanics);
                Assert.Contains(r.NobleMechanics!, m => m.Tier == 0 && m.SupportId == support.Id);
                Assert.True(r.NobleMechanics!.Any(m => m.Tier == tier),
            $"{support.Id} tier={tier} tierText={support.TierTextAt(tier)} kinds={string.Join(",", r.NobleMechanics.Select(m => $"{m.Tier}:{m.Kind}"))}");

                var classified = new HashSet<string>(StringComparer.Ordinal);
                void Add(IEnumerable<StatAffixContribution>? cs)
                {
                    if (cs is null) return;
                    foreach (StatAffixContribution c in cs) classified.Add(c.Text.Trim());
                }
                Add(r.ProjectileCountContributions);
                Add(r.SpeedContributions);
                Add(r.DotContributions);
                Add(r.AggravationContributions);
                Add(r.AilmentChanceContributions);
                foreach (var l in r.ElementExtraContributions) Add(l);
                foreach (var l in r.ElementNormalContributions) Add(l);
                foreach (var l in r.AddedFlatContributions ?? Array.Empty<IReadOnlyList<StatAffixContribution>>()) Add(l);
                foreach (var l in r.RowContributions?.Values ?? Array.Empty<IReadOnlyList<StatAffixContribution>>()) Add(l);
                foreach (SupportConversionEntry c in r.Conversions ?? Array.Empty<SupportConversionEntry>()) classified.Add(c.Contribution.Text.Trim());
                foreach (SupportMechanicNote n in r.MechanicNotes ?? Array.Empty<SupportMechanicNote>()) classified.Add(n.Text.Trim());
                foreach (NobleMechanicEffect m in r.NobleMechanics!) classified.Add(m.Text.Trim());

                string fullText = support.EffectTextAt(20, tier);
                foreach (string rawLine in fullText.Split('\n'))
                {
                    string line = rawLine.Trim();
                    if (line.Length == 0) continue;
                    Assert.True(classified.Contains(line), $"未归类行：{support.Id} / Tier {tier} / {line}");
                }
            }
        }
    }

    [Fact]
    public void TierLines_ApplySelectedTierWithDescendingStrength()
    {
        // 专注射击：蓄锐（崇高）战意叠层：Tier 0 +6.0% × 10 = +60%；Tier 2 +4.4% × 10 = +44%（基础 +20% 另乘）
        SupportDamageResult t0 = Resolve("Focused_Shot_Building_Momentum_Noble", 0);
        SupportDamageResult t2 = Resolve("Focused_Shot_Building_Momentum_Noble", 2);
        Assert.Contains(t0.NobleMechanics!, m => m.Kind == "战意叠层" && Math.Abs(m.Value - 60) < 1e-6);
        Assert.Contains(t2.NobleMechanics!, m => m.Kind == "战意叠层" && Math.Abs(m.Value - 44) < 1e-6);
        Assert.True(t0.ElementExtraFactors[0] > t2.ElementExtraFactors[0]);

        // 专注斩：战意（崇高）：基础 +20% × Tier 斩击伤害（Tier 0 +75% > Tier 2 +58%）
        Assert.True(Resolve("Focused_Slash_Fervor_Noble", 0).ElementExtraFactors[0]
            > Resolve("Focused_Slash_Fervor_Noble", 2).ElementExtraFactors[0]);
    }

    [Fact]
    public void ProjectileCountFixed_AndForcedSlash_ApplyToStatRows()
    {
        // 炽炎穿弹：双响（崇高）「投射物数量固定为 1」：投射物数量行按 1 封顶
        CalculatorComputationResult fixedProj = ComputeWithNoble("Blazing_Bullet", "Blazing_Bullet_Dual_Resonance_Noble");
        Assert.Equal(1, fixedProj.StatResults[CalcAffixStatRow.ProjectileCount].ActualValue);
        Assert.Contains("当前投射物数量由辅助固定为",
            fixedProj.StatResults[CalcAffixStatRow.ProjectileCount].FormulaHint, StringComparison.Ordinal);

        // 专注斩：斩首（崇高）「被辅助技能必定斩击」→ 斩击几率行 100%
        CalculatorComputationResult behead = ComputeWithNoble("Focused_Slash", "Focused_Slash_Behead_Noble");
        Assert.True(behead.StatResults.TryGetValue(CalcAffixStatRow.SlashChance, out StatAffixResult? slash));
        Assert.Equal(100, slash!.ResultValue, 6);
    }

    [Fact]
    public void CooldownOverride_ShotgunDecay_AndDamageLucky_ApplyToDps()
    {
        // 燃烧射击：蹈火（崇高）「现在拥有 1 秒冷却时间」→ 每秒频率上限 1
        CalculatorComputationResult throughFire = ComputeWithNoble("Burning_Shot", "Burning_Shot_Through_Fire_Noble");
        Assert.NotNull(throughFire.Dps);
        var st = new BuildState();
        st.Skills.SetSkill(false, 0, "Burning_Shot");
        st.Skills.SetSupport(false, 0, 4, "Burning_Shot_Through_Fire_Noble");
        BuildAffixList lst = BuildAffixListBuilder.Build(st);
        var eff2 = EffectiveSupportResolver.ResolveForSkill(
            new[] { (Skill("Burning_Shot_Through_Fire_Noble"), 20) }, Skill("Burning_Shot"), 0, false,
            GrantedSupportAffixResolver.Resolve(lst).ToList(), new Dictionary<string, int> { ["Burning_Shot_Through_Fire_Noble"] = 0 });
        SupportDamageResult diag = SupportDamageResolver.Resolve(eff2, Skill("Burning_Shot"), true, true, context: RichContext);
        Assert.True(throughFire.Dps!.FrequencyPerSecond <= 1.0 + 1e-6,
            $"freq={throughFire.Dps!.FrequencyPerSecond}; eff2={eff2.Count}; diag kinds={string.Join(",", diag.NobleMechanics?.Select(m => m.Kind) ?? Array.Empty<string>())}; notes={string.Join(",", diag.MechanicNotes?.Select(m => m.Text) ?? Array.Empty<string>())}");

        // 闪电链：合流（崇高）霰弹衰减 80% → 后续投射物 20% 伤害
        CalculatorComputationResult merge = ComputeWithNoble("Chain_Lightning", "Chain_Lightning_Merge_Noble");
        Assert.NotNull(merge.Dps?.Shot);
        Assert.Equal(80, merge.Dps!.Shot!.DecayPercent, 6);

        // 闪电链：幸运（崇高）「被辅助技能伤害幸运」→ 伤害 lucky roll = 2
        CalculatorComputationResult lucky = ComputeWithNoble("Chain_Lightning", "Chain_Lightning_Lucky_Noble");
        Assert.True(lucky.BasicFlatDamage.Luck is { } nobleLuck && nobleLuck.HasAnyLucky);
    }

    [Fact]
    public void ConditionalAndStackedNobleTierEffects_ApplyToCalculation()
    {
        // 分裂射击：协力（崇高）「每 +1 投射物数量，额外 +(4.7–5.2)% 伤害」（按 3 投射物 × 5.2%）
        SupportDamageResult collab = Resolve("Split_Shot_Collaboration_Noble", 0);
        Assert.Contains(collab.ElementExtraContributions[0], c => c.Value > 15 && c.Value < 16);

        // 炽炎穿弹：燃点（崇高）范围 ≥ 120% 门槛触发额外 +52% 伤害
        SupportDamageResult ignition = Resolve("Blazing_Bullet_Ignition_Point_Noble", 0);
        Assert.Contains(ignition.NobleMechanics!, m => m.Kind == "技能范围阈值" && Math.Abs(m.Value - 52) < 1e-6);
        Assert.True(ignition.ElementExtraFactors[0] >= 1.2 * 1.52 - 1e-6);

        // 召唤机械警卫：纪律（崇高）每 1 点统御值 +1% 召唤物伤害，上限 50 层
        SupportDamageResult discipline = Resolve("Summon_Machine_Guard_Discipline_Noble", 0);
        Assert.Contains(discipline.RowContributions![CalcAffixStatRow.SummonExtraDamageBonus],
            c => Math.Abs(c.TotalValue - 40) < 1e-6);

        // 月华斩：月蚀（崇高）封印 10% 最大魔力（3000 → 300 魔力，每 100 魔力 +1% 伤害，上限 67%）
        SupportDamageResult eclipse = Resolve("Moon_Strike_Lunar_Eclipse_Noble", 0);
        Assert.Contains(eclipse.NobleMechanics!, m => m.Kind == "封印最大魔力" && Math.Abs(m.Value - 10) < 1e-6);
        Assert.Contains(eclipse.ElementExtraContributions[0], c => Math.Abs(c.Value - 3) < 1e-6);
    }

    [Fact]
    public void PassivelyGrantedNobleSupports_ResolveForPassiveRow()
    {
        // 模组化召唤物：超导（崇高）绑定被动行（无固定目标主动技能），经被动行辅助生效
        Skill support = Skill("Modularization_Superconductivity_Noble");
        Skill passive = Skill("Summon_Fire_Magus");
        var eff = EffectiveSupportResolver.ResolveForPassiveRow(
            new[] { (support, 20) }, null, 0,
            new Dictionary<string, int> { [support.Id] = 0 });
        Assert.Contains(eff, e => e.Support.Id == support.Id && e.Tier == 0);
        SupportDamageResult r = SupportDamageResolver.Resolve(eff, passive, true, true, context: RichContext);
        Assert.Contains(r.NobleMechanics!, m => m.Kind == "召唤物无条件" && Math.Abs(m.Value - 20) < 1e-6);
        Assert.Contains(r.RowContributions![CalcAffixStatRow.SummonExtraDamageBonus],
            c => Math.Abs(c.TotalValue - 20) < 1e-6);
    }
}
