using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Memories;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 汐语·赛琳娜「与海潮同歌」「与深海共舞」特性测试：
/// 海潮效果倍率（高歌 / 吟游 / 技能范围 / 引导层数 / 船歌 / 汐语 / 追忆复苏）、海潮承伤与牧歌满层、
/// 高歌减速、赤潮 / 诅咒承伤、地面蓄能回复速度与层数上限、人造月亮 32% 与绯浸裙锋。
/// </summary>
public sealed class SelenaTraitTests
{
    private static readonly AttackWeaponSnapshot TestWeapon = new(
        "测试武器", new[] { "100 - 100 物理伤害", "1.5 攻击速度", "500 暴击值" }, Array.Empty<WeaponAffixText>());

    private static BuildState CreateState(string heroId, params string[] selectedTraits)
    {
        Hero hero = HeroDatabase.Default.Find(heroId)!;
        var state = new BuildState { Level = 95, SelectedHeroId = hero.Id };
        state.HeroTraits = new HeroTraitSelection(hero, state.Level);
        foreach (string id in selectedTraits)
        {
            Assert.True(state.HeroTraits.Select(id), $"选择特性失败：{id}");
        }

        return state;
    }

    private static HeroTraitSnapshot Snapshot(BuildState state, int baseRank = 5, int traitRank = 5)
    {
        HeroTraitSnapshot snap = HeroTraitSnapshot.Capture(state)!;
        var selected = new HashSet<string>(state.HeroTraits!.SelectedTraitIds, StringComparer.Ordinal);
        return snap with
        {
            BaseTraitRank = baseRank,
            ActiveTraits = snap.ActiveTraits
                .Where(t => t.Trait.IsBase || selected.Contains(t.Trait.Id))
                .Select(t => new ActiveHeroTrait(t.Trait, t.Trait.IsBase ? baseRank : traitRank))
                .ToList(),
        };
    }

    /// <summary>树状特性直接构造激活快照（跳过前置点数约束，仅用于纯计算器单测）。</summary>
    private static HeroTraitSnapshot DirectSnapshot(string heroId, params string[] traitIds)
    {
        Hero hero = HeroDatabase.Default.Find(heroId)!;
        var state = new BuildState { Level = 95, SelectedHeroId = heroId };
        state.HeroTraits = new HeroTraitSelection(hero, 95);
        var traits = new List<ActiveHeroTrait> { new(hero.BaseTrait ?? throw new InvalidOperationException("缺少基础特性"), 5) };
        foreach (string id in traitIds)
        {
            traits.Add(new ActiveHeroTrait(hero.FindTrait(id) ?? throw new InvalidOperationException($"未知特性：{id}"), 5));
        }

        return HeroTraitSnapshot.Capture(state)! with { BaseTraitRank = 5, ActiveTraits = traits };
    }

    private static BuildAffixList ListOf(params string[] texts)
    {
        var lines = texts.Select((t, i) => new BuildAffixLine($"前缀 {i + 1}", "T1", "测试", t, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("装备", "武器1", "测试物品", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static CalculatorComputationResult Compute(
        HeroTraitSnapshot snapshot, string skillId = "Fire_Burst", BuildAffixList? list = null,
        double sealedLife = 0, int spellBurstTriggersPerSecond = 0)
    {
        Skill skill = SkillDatabase.Default.Find(skillId)!;
        return CalculatorComputation.Compute(new CalculatorComputationInput(
            list ?? BuildAffixList.Empty, 95, 90, 100, 100, 100, skill.Id, 0, skill, 20, TestWeapon,
            HeroTraits: snapshot, SealedLife: sealedLife, SpellBurstTriggersPerSecond: spellBurstTriggersPerSecond));
    }

    // ---------- 与海潮同歌 ----------

    [Fact]
    public void TideSong_HighSong_SpeedPenaltiesAndTideEffectFactor()
    {
        HeroTraitSnapshot snap = DirectSnapshot(
            SelenaTraitCalculator.TideSongHeroId,
            SelenaTraitCalculator.LyricId, SelenaTraitCalculator.AriaId,
            SelenaTraitCalculator.NocturneId, SelenaTraitCalculator.ShipSongId);
        BuildAffixList list = ListOf("+50% 技能范围", "+2 引导层数上限");

        CalculatorComputationResult result = Compute(snap, list: list);
        SelenaTideResult tide = result.Dps!.Tide!;
        // 1 + 高歌 80% + 技能范围净增益 50% + 引导 2 × 24% = 48% + 船歌 2 × 75% = 150% → 4.28
        Assert.Equal(4.28, tide.TideEffectFactor, 6);
        Assert.Equal(15 * 4.28, tide.PlayerExtraDamagePercent, 6);
        Assert.Equal((20 + 22) * 4.28, tide.EnemyTakenPercent, 6);

        // 高歌 -20% 额外攻击/施法速度、-20% 额外移动速度
        Assert.Equal(6.5 * 0.8, result.StatResults[CalcAffixStatRow.MoveSpeed].ResultValue, 4);
        Assert.Contains(result.StatResults[CalcAffixStatRow.AttackSpeed].Contributions,
            c => c.CustomLabel == "高歌状态" && Math.Abs(c.TotalValue - (-20)) < 1e-6);
        Assert.Equal(result.Dps.HitDamage * result.Dps.FrequencyPerSecond, result.Dps.TotalDps, 6);
    }

    [Fact]
    public void TideSong_YodelStance_FarTideAndPastoralFullStacks()
    {
        BuildState state = CreateState(
            SelenaTraitCalculator.TideSongHeroId,
            SelenaTraitCalculator.PastoralId, SelenaTraitCalculator.FarTideId);
        HeroTraitSnapshot snap = Snapshot(state) with { IsHighSongStance = false };

        CalculatorComputationResult result = Compute(snap);
        SelenaTideResult tide = result.Dps!.Tide!;
        // 吟游：1 + 汐语 100% = 2.0；玩家 (15 + 15 × 2.2) × 2 = 96%；敌人 20 × 2 = 40%
        Assert.Equal(2.0, tide.TideEffectFactor, 6);
        Assert.Equal(96, tide.PlayerExtraDamagePercent, 6);
        Assert.Equal(40, tide.EnemyTakenPercent, 6);
        Assert.DoesNotContain(result.StatResults[CalcAffixStatRow.MoveSpeed].Contributions,
            c => c.CustomLabel == "高歌状态");
    }

    [Fact]
    public void TideSong_RevivalEternalTide_TreatsYodelAsHighSongWithoutMovePenalty()
    {
        BuildState state = CreateState(SelenaTraitCalculator.TideSongHeroId);
        state.Memories.SetRevivalAffix(MemoryKind.Origin,
            MemoryRevivalDatabase.Default.Find(SelenaTraitCalculator.EternalTideRevivalId)!);
        HeroTraitSnapshot snap = Snapshot(state) with { IsHighSongStance = false };

        CalculatorComputationResult result = Compute(snap);
        Assert.Equal(1.80, result.Dps!.Tide!.TideEffectFactor, 6);
        Assert.Contains("海潮永不息", result.Dps.Tide.Detail);
        Assert.DoesNotContain(result.StatResults[CalcAffixStatRow.MoveSpeed].Contributions,
            c => c.CustomLabel == "高歌状态");
        Assert.Contains(result.StatResults[CalcAffixStatRow.AttackSpeed].Contributions,
            c => c.CustomLabel == "高歌状态" && Math.Abs(c.TotalValue - (-20)) < 1e-6);
    }

    [Fact]
    public void TideSong_ConfigRoundTripsThroughBuildDataTransfer()
    {
        BuildState state = CreateState(SelenaTraitCalculator.TideSongHeroId);
        state.IsHighSongStance = false;
        string json = BuildDataTransfer.Serialize(state, "0.1.0");
        var target = new BuildState();
        BuildDataTransfer.ImportJson(target, json);
        Assert.False(target.IsHighSongStance);
    }

    // ---------- 与深海共舞 ----------

    [Fact]
    public void DeepDance_RedTideCurseGroundChargeAndManaSeal()
    {
        HeroTraitSnapshot snap = DirectSnapshot(
            SelenaTraitCalculator.DeepDanceHeroId,
            SelenaTraitCalculator.RedSpiralId, SelenaTraitCalculator.CursedParadiseId,
            SelenaTraitCalculator.SilentBoneId, SelenaTraitCalculator.DyedSkirtId);

        CalculatorComputationResult result = Compute(snap, "Frost_Terra");
        SelenaTideResult tide = result.Dps!.Tide!;
        Assert.Equal(75 + 30, tide.EnemyTakenPercent, 6);
        Assert.Equal(1, tide.GroundSkillDamageExtraPercent, 6);

        // 层染的裙裾 Lv5 +150% 地面蓄能回复速度；绝音断骨 Lv5 +1 地面蓄能层数上限与 +20% 魔力封印补偿
        Assert.Equal(150, result.StatResults[CalcAffixStatRow.GroundChargeRecoverySpeed].ResultValue, 4);
        Assert.Equal(20, result.StatResults[CalcAffixStatRow.ManaSealCompensation].ResultValue, 4);
        Assert.Equal(2, result.StatResults[CalcAffixStatRow.GroundChargeStackCap].ResultValue, 4);
        // 人造月亮 Lv5：每消耗 1 地面蓄能加成提高至 32%，按满 2 层 = 额外 +64%
        Assert.Contains(result.StatResults[CalcAffixStatRow.ExtraDamageBonus].Contributions,
            c => c.CustomLabel == "地面蓄能" && Math.Abs(c.TotalValue - 64) < 1e-6);
        Assert.Equal(32, HeroTraitEffectBuilder.Build(snap, BuildAffixList.Empty, null).GroundChargePerStackPercent);
    }

    [Fact]
    public void DeepDance_DyedSkirtTransfersSpellBurstCapToGroundChargeStacks()
    {
        HeroTraitSnapshot snap = DirectSnapshot(SelenaTraitCalculator.DeepDanceHeroId, SelenaTraitCalculator.DyedSkirtId);
        BuildAffixList list = ListOf("+2 法术迸发上限");
        CalculatorComputationResult result = Compute(snap, "Frost_Terra", list);
        // 基础 1 + 法术迸发上限增量 2（Lv5 最多 +3）= 3 层
        Assert.Equal(3, result.StatResults[CalcAffixStatRow.GroundChargeStackCap].ResultValue, 4);
    }

    [Fact]
    public void DeepDance_CrimsonEdgeUsesSealedLifeConfig()
    {
        HeroTraitSnapshot snap = DirectSnapshot(SelenaTraitCalculator.DeepDanceHeroId, SelenaTraitCalculator.CrimsonEdgeId);
        // 已封印 30% 生命 ÷ 3 × 1.8% = +18% 地面技能伤害
        Assert.Equal(18, SelenaTraitCalculator.CrimsonEdgeExtraDamageAt(5, 30), 6);
        CalculatorComputationResult result = Compute(snap, "Frost_Terra", sealedLife: 30);
        Assert.Equal(1 + 18, result.Dps!.Tide!.GroundSkillDamageExtraPercent, 6);
    }

    [Fact]
    public void DeepDance_RevivalAndMechanicNotes_AreRegistered()
    {
        HeroTraitSnapshot snap = DirectSnapshot(
            SelenaTraitCalculator.DeepDanceHeroId,
            SelenaTraitCalculator.LonelyDanceId, SelenaTraitCalculator.StruggledCycleId,
            SelenaTraitCalculator.EndlessDanceId) with
        {
            SelectedRevivalAffixId = SelenaTraitCalculator.RedShoeRevivalId,
        };
        var notes = SelenaTraitCalculator.BuildEffects(snap)!.SummaryContributions;
        Assert.Contains(notes, c => c.CustomLabel == "孤独的群舞");
        Assert.Contains(notes, c => c.CustomLabel == "我所抗争的轮回");
        Assert.Contains(notes, c => c.CustomLabel == "深红的无尽之舞");
        Assert.Contains(notes, c => c.CustomLabel == "追忆复苏");
    }
}
