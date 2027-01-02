using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 普通辅助技能（155 个）解析与计算链路接入测试：附加点伤、伤害转化、条件增伤、属性行、
/// 异常几率 / 持续伤害、投射物 / 射线 / 召唤物、增益与机制说明登记。
/// </summary>
public sealed class NormalSupportSkillTests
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
        IReadOnlyList<(Skill Support, int Level)>? supports = null,
        DamageCalcMode calcMode = DamageCalcMode.Hit,
        AttackWeaponSnapshot? weapon = null,
        StatusConfig? statuses = null,
        bool isStationary = false,
        bool isMoving = false,
        bool isLifeNotFull = false,
        int nearbyEnemyCount = 1,
        int summonCount = 0,
        double dominance = 0)
        => CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, skill.Id, 0, skill, 20, weapon ?? TestWeapon,
            SkillHitMode: SkillHitMode.OneProjectile, SelectedSkillSupports: supports,
            CalcMode: calcMode, Statuses: statuses, IsStationary: isStationary, IsMoving: isMoving,
            IsLifeNotFull: isLifeNotFull, NearbyEnemyCount: nearbyEnemyCount,
            SummonCount: summonCount, Dominance: dominance));

    private static SupportDamageResult Resolve(
        string supportId,
        Skill? selectedSkill = null,
        SupportEffectContext? ctx = null,
        int level = 40)
    {
        var effective = new List<EffectiveSupport>
        {
            new EffectiveSupport(Skill(supportId), level, 1.0, false, Skill(supportId).Name),
        };
        return SupportDamageResolver.Resolve(effective, selectedSkill ?? Skill("Chromatic_Shot"),
            hasCurseSource: true, isNearEnemy: true, activeTangleCount: 2, isTangleSkill: false, context: ctx);
    }

    [Fact]
    public void All_155_NormalSupportSkills_HaveEveryLineClassifiedAsNumericOrMechanicNote()
    {
        var supports = SkillDatabase.Default.SupportSkills
            .Where(s => s.SupportType == SkillSupportType.Normal).ToList();
        Assert.Equal(155, supports.Count);
        Skill selected = Skill("Chromatic_Shot");

        foreach (Skill support in supports)
        {
            int level = support.Levels.Count > 0 ? support.Levels[^1].Level : 1;
            SupportDamageResult r = Resolve(support.Id, selected, level: level);
            var numeric = new HashSet<string>(StringComparer.Ordinal);
            void Add(IEnumerable<StatAffixContribution>? cs)
            {
                if (cs is null) return;
                foreach (StatAffixContribution c in cs) numeric.Add(c.Text.Trim());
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
            foreach (SupportConversionEntry c in r.Conversions ?? Array.Empty<SupportConversionEntry>()) numeric.Add(c.Contribution.Text.Trim());

            var notes = (r.MechanicNotes ?? Array.Empty<SupportMechanicNote>())
                .Select(n => n.Text.Trim()).ToHashSet(StringComparer.Ordinal);
            string text = support.TextAt(level);
            foreach (string rawLine in text.Split('\n'))
            {
                string line = rawLine.Trim();
                if (line.Length == 0) continue;
                Assert.True(numeric.Contains(line) || notes.Contains(line),
                    $"未归类行：{support.Id} / {line}");
            }
        }
    }

    [Fact]
    public void AddedFlatAndConversionSupports_ApplyToBasicFlatDamage()
    {
        Skill chroma = Skill("Chromatic_Shot"); // 面板 498-831 法术物理伤害
        CalculatorComputationResult baseline = Compute(BuildAffixList.Empty, chroma);
        double basePhys = baseline.BasicFlatDamage.Elements[BasicFlatElements.Physical].FinalValue;

        // 附加火焰伤害 89-165 → 均值 127 火焰点伤（法术技能附加点伤乘技能伤害倍率）
        CalculatorComputationResult fire = Compute(BuildAffixList.Empty, chroma,
            new[] { (Skill("Added_Fire_Damage"), 40) });
        Assert.Equal(127.0 * baseline.BasicFlatDamage.Multiplier,
            fire.BasicFlatDamage.Elements[BasicFlatElements.Fire].FinalValue, 4);
        Assert.Equal(basePhys, fire.BasicFlatDamage.Elements[BasicFlatElements.Physical].FinalValue, 4);

        // 物理转火焰：100% 物理伤害转化为火焰伤害 + 附加 35% 物理伤害的火焰伤害
        CalculatorComputationResult conversion = Compute(BuildAffixList.Empty, chroma,
            new[] { (Skill("Physical_to_Fire"), 40) });
        Assert.Equal(0.0, conversion.BasicFlatDamage.Elements[BasicFlatElements.Physical].FinalValue, 4);
        Assert.Equal(basePhys * 1.35, conversion.BasicFlatDamage.Elements[BasicFlatElements.Fire].FinalValue, 4);

        // 闪电转冰冷：50% 闪电伤害转化为冰冷伤害（不作用于纯物理技能）
        SupportDamageResult lightningToCold = Resolve("Lightning_to_Cold", chroma);
        Assert.NotNull(lightningToCold.Conversions);
        Assert.Contains(lightningToCold.Conversions, c => c.SourceElement == BasicFlatElements.Lightning
            && c.TargetElement == BasicFlatElements.Cold && Math.Abs(c.Percent - 50) < 1e-9);
    }

    [Fact]
    public void RangeCritSpeedAndProjectileSupports_FeedCalcRows()
    {
        Skill chroma = Skill("Chromatic_Shot");
        CalculatorComputationResult result = Compute(BuildAffixList.Empty, chroma, new[]
        {
            (Skill("Increased_Area"), 40),                       // +20% 技能范围，额外 +23.8% 伤害
            (Skill("Critical_Strike_Rating_Increase"), 40),      // +330% 暴击值
            (Skill("Quick_Decision"), 40),                       // 额外 +34.5% 攻击和施法速度
            (Skill("Projectile_Penetration"), 40),               // +5 直射投射物穿透次数，额外 +25% 伤害
            (Skill("Jump"), 40),                                 // +2 弹射次数，额外 +11.8% 伤害
            (Skill("Raging_Slash"), 40),                         // 50.5% 斩击几率
        });

        Assert.Equal(120.0, result.StatResults[CalcAffixStatRow.SkillRange].ResultValue, 4);
        Assert.Contains(result.StatResults[CalcAffixStatRow.SpellCritChance].Contributions,
            c => Math.Abs(c.TotalValue - 330) < 1e-6);
        Assert.Equal(5.0, result.StatResults[CalcAffixStatRow.ProjectilePenetration].ResultValue, 4);
        Assert.Equal(2.0, result.StatResults[CalcAffixStatRow.ProjectileBounce].ResultValue, 4);
        Assert.Equal(50.5, result.StatResults[CalcAffixStatRow.SlashChance].ResultValue, 4);
        Assert.Contains(result.StatResults[CalcAffixStatRow.ExtraCastSpeedBonus].Contributions,
            c => Math.Abs(c.TotalValue - 34.5) < 1e-6);
        // 1.238 × 1.25 × 1.118 ≈ 1.730 → 额外伤害乘区
        Assert.Equal(1.238 * 1.25 * 1.118, result.StatResults[CalcAffixStatRow.ExtraDamageBonus].ExtraFactor, 4);
    }

    [Fact]
    public void ConditionalExtraDamageSupports_RespectContext()
    {
        // 过载：每 1 层聚能祝福额外 +5% 伤害，上限 8 层
        SupportDamageResult noFocus = Resolve("Overload", ctx: new SupportEffectContext(FocusBlessingStacks: 0));
        Assert.Equal(1.0, noFocus.ElementExtraFactors[BasicFlatElements.Physical], 6);
        SupportDamageResult fullFocus = Resolve("Overload", ctx: new SupportEffectContext(FocusBlessingStacks: 8));
        Assert.Equal(1.40, fullFocus.ElementExtraFactors[BasicFlatElements.Physical], 6);
        SupportDamageResult cappedFocus = Resolve("Overload", ctx: new SupportEffectContext(FocusBlessingStacks: 20));
        Assert.Equal(1.40, cappedFocus.ElementExtraFactors[BasicFlatElements.Physical], 6);

        // 狂莽：每损失 1% 生命额外 0.5% 伤害，上限 30.3%
        Assert.Equal(1.0, Resolve("Recklessness", ctx: new SupportEffectContext(IsLifeNotFull: false))
            .ElementExtraFactors[BasicFlatElements.Physical], 6);
        Assert.Equal(1.303, Resolve("Recklessness", ctx: new SupportEffectContext(IsLifeNotFull: true))
            .ElementExtraFactors[BasicFlatElements.Physical], 6);

        // 攻击专注：每 10 点战意值额外 2.78% 伤害 / +3% 暴击值（满值 100 点 = 10 层）
        SupportDamageResult fightingWill = Resolve("Attack_Focus", ctx: new SupportEffectContext(
            HasFightingWill: true, FightingWillEffectFactor: 1.0));
        Assert.Equal(1.278, fightingWill.ElementExtraFactors[BasicFlatElements.Physical], 6);
        Assert.Contains(fightingWill.RowContributions![CalcAffixStatRow.SpellCritChance], c => Math.Abs(c.TotalValue - 30) < 1e-6);

        // 魔力聚效：每 250 最大魔力额外 1.26% 伤害，上限 31.5%
        Assert.Equal(1.0126, Resolve("Mana_Convergence", ctx: new SupportEffectContext(MaxMana: 250))
            .ElementExtraFactors[BasicFlatElements.Physical], 6);
        Assert.Equal(1.315, Resolve("Mana_Convergence", ctx: new SupportEffectContext(MaxMana: 10000))
            .ElementExtraFactors[BasicFlatElements.Physical], 6);

        // 异常终结：敌人每有一种异常状态额外 10.6% 伤害（叠乘），3 种 → 1.106^3
        Assert.Equal(Math.Pow(1.106, 3), Resolve("Ailment_Termination", ctx: new SupportEffectContext(EnemyStatusCount: 3))
            .ElementExtraFactors[BasicFlatElements.Physical], 6);
    }

    [Fact]
    public void AilmentChanceAndDotExtraSupports_EnterDotPipeline()
    {
        Skill chroma = Skill("Chromatic_Shot");
        CalculatorComputationResult result = Compute(BuildAffixList.Empty, chroma, new[]
        {
            (Skill("Deep_Wounds"), 40),        // +15% 创伤几率 + 额外 22.7% 创伤伤害
            (Skill("Improved_Corrosion"), 40), // +15% 凋零几率 + 38.7% 几率额外 1 层凋零
            (Skill("Enhanced_Ailment"), 40),   // +40% 几率造成伤害型异常状态 + 额外 8.2% 异常伤害
        }, calcMode: DamageCalcMode.Dot);

        // 通用「+40% 几率造成伤害型异常状态」加算到三项异常几率
        Assert.Equal(55.0, result.StatResults[CalcAffixStatRow.BleedChance].ResultValue, 4);
        Assert.Equal(55.0, result.StatResults[CalcAffixStatRow.WitherChance].ResultValue, 4);
        Assert.Equal(40.0, result.StatResults[CalcAffixStatRow.IgniteChance].ResultValue, 4);
        Assert.Contains(result.Dot!.Rows[CalcAffixStatRow.ContinuousDps].Contributions,
            c => c.Text.Contains("异常伤害", StringComparison.Ordinal));
    }

    [Fact]
    public void SummonAndBuffSupports_FeedSpecialRows()
    {
        SupportDamageResult summon = Resolve("Servant_Damage", ctx: new SupportEffectContext(SummonCount: 3));
        Assert.Contains(summon.RowContributions![CalcAffixStatRow.SummonExtraDamageBonus], c => Math.Abs(c.TotalValue - 35) < 1e-6);
        SupportDamageResult transfer = Resolve("Protection_Field");
        Assert.Contains(transfer.RowContributions![CalcAffixStatRow.DamageTransferToSummon], c => Math.Abs(c.TotalValue - 6.95) < 1e-6);
        SupportDamageResult spiritSource = Resolve("Friend_of_Spirit_Magi", ctx: new SupportEffectContext(MagusKindCount: 2));
        Assert.Contains(spiritSource.RowContributions![CalcAffixStatRow.SpiritSourceEffect], c => Math.Abs(c.TotalValue - 59) < 1e-6);
        SupportDamageResult elixir = Resolve("Hyper_Metabolism");
        Assert.Contains(elixir.RowContributions![CalcAffixStatRow.ElixirChargeProgressPerSecond], c => Math.Abs(c.TotalValue - 1.475) < 1e-6);
        SupportDamageResult guide = Resolve("Channeled_Depths");
        Assert.Equal(2.0, guide.RowContributions![CalcAffixStatRow.GuideLayerUpper].Sum(c => c.TotalValue), 6);
        SupportDamageResult aura = Resolve("Aura_Amplification");
        (double normal, double _) = SupportDamageResolver.ResolveAuraSupportEffect(
            new[] { new EffectiveSupport(Skill("Aura_Amplification"), 40) });
        Assert.Equal(15.0, normal, 6);
    }

    [Fact]
    public void MultiplierWithoutSign_IsTreatedAsScaleFactor()
    {
        // 持续时间延长：32.5% 持续时间 → 净 −67.5%
        SupportDamageResult extended = Resolve("Extended_Duration");
        Assert.Contains(extended.RowContributions![CalcAffixStatRow.SkillEffectDuration],
            c => Math.Abs(c.TotalValue - (-67.5)) < 1e-6);
        // 持续时间缩短：−6.1% 持续时间 → 净 −6.1%
        SupportDamageResult shortened = Resolve("Shortened_Duration");
        Assert.Contains(shortened.RowContributions![CalcAffixStatRow.SkillEffectDuration],
            c => Math.Abs(c.TotalValue - (-6.1)) < 1e-6);
        // 地面分化：84.5% 地面蓄能回复速度 → 净 −15.5%
        SupportDamageResult divide = Resolve("Ground_Divide");
        Assert.Contains(divide.RowContributions![CalcAffixStatRow.GroundChargeRecoverySpeed],
            c => Math.Abs(c.TotalValue - (-15.5)) < 1e-6);
    }
}
