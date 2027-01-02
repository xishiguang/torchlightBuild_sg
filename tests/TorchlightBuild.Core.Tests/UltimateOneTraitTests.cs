using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Memories;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 时空见证者·尤加「最终之人」特性测试：
/// 45 冷却回复 / 持续时间、60 我何须亲自动手 / 我即所有时间的尺度、基础 Lv5 人造月亮（哨卫上限转纠缠上限与发条核心伤害）、
/// 追迹冰矢召还模型（1320011 / 1320021 / 1320024 / 1320025）、非核心技能禁止纠缠化 / 迸发、
/// 追忆复苏「+1 全宇宙尤加存在上限」（额外特性点 + 第四个特性满级）与其余节点机制说明。
/// </summary>
public sealed class UltimateOneTraitTests
{
    private static readonly AttackWeaponSnapshot TestWeapon = new(
        "测试武器", new[] { "100 - 100 物理伤害", "1.5 攻击速度", "500 暴击值" }, Array.Empty<WeaponAffixText>());

    private static BuildState CreateState(params string[] selectedTraits)
    {
        Hero hero = HeroDatabase.Default.Find(UltimateOneTraitCalculator.HeroId)!;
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
        return snap with
        {
            BaseTraitRank = baseRank,
            ActiveTraits = snap.ActiveTraits
                .Select(t => new ActiveHeroTrait(t.Trait, t.Trait.IsBase ? baseRank : traitRank))
                .ToList(),
        };
    }

    private static HeroTraitSnapshot DirectSnapshot(int baseRank, params (string Id, int Rank)[] traits)
    {
        Hero hero = HeroDatabase.Default.Find(UltimateOneTraitCalculator.HeroId)!;
        return new HeroTraitSnapshot("最终之人", traits.Select(t => new ActiveHeroTrait(hero.FindTrait(t.Id)!, t.Rank)).ToArray(), 0, false, 0)
        {
            HeroId = hero.Id,
            BaseTraitRank = baseRank,
        };
    }

    private static BuildAffixList ListOf(params string[] texts)
    {
        var lines = texts.Select(t => new BuildAffixLine("前缀 1", "T1", "测试", t, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("装备", "武器1", "测试物品", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static CalculatorComputationResult Compute(
        HeroTraitSnapshot? snapshot, string skillId, int rowIndex = 0, SpellSkillMode spellMode = SpellSkillMode.Normal,
        BuildAffixList? list = null, double burstTriggersPerSecond = 0)
    {
        Skill skill = SkillDatabase.Default.Find(skillId)!;
        return CalculatorComputation.Compute(new CalculatorComputationInput(
            list ?? BuildAffixList.Empty, 95, 90, 100, 100, 100, skill.Id, rowIndex, skill, 20, TestWeapon,
            SkillHitMode: SkillHitMode.OneProjectile, HeroTraits: snapshot, SpellSkillMode: spellMode,
            SpellBurstTriggersPerSecond: burstTriggersPerSecond));
    }

    [Fact]
    public void FateAndMeetingAndNoHands_FeedAttributeRows()
    {
        // 1320012 我与命运一同降临 Lv5：+28% 冷却回复速度
        HeroTraitSnapshot fateSnap = Snapshot(CreateState("1320012"));
        CalculatorComputationResult fateResult = Compute(fateSnap, "Fire_Burst");
        Assert.Equal(28.0, fateResult.StatResults[CalcAffixStatRow.CooldownRecoverySpeed].ResultValue, 4);
        Assert.Contains(fateResult.StatResults[CalcAffixStatRow.CooldownRecoverySpeed].Contributions, c => c.CustomLabel == "我与命运一同降临");

        // 1320013 我与诸我的会晤 Lv5：+28% 技能效果持续时间
        HeroTraitSnapshot meetingSnap = Snapshot(CreateState("1320013"));
        CalculatorComputationResult meetingResult = Compute(meetingSnap, "Fire_Burst");
        Assert.Equal(28.0, meetingResult.StatResults[CalcAffixStatRow.SkillEffectDuration].ResultValue, 4);
        Assert.Contains(meetingResult.StatResults[CalcAffixStatRow.SkillEffectDuration].Contributions, c => c.CustomLabel == "我与诸我的会晤");

        // 1320025 我何须亲自动手 Lv5：-30% 移动速度
        HeroTraitSnapshot noHandsSnap = Snapshot(CreateState("1320013", "1320025"));
        CalculatorComputationResult noHandsResult = Compute(noHandsSnap, "Fire_Burst");
        Assert.Contains(noHandsResult.StatResults[CalcAffixStatRow.MoveSpeed].Contributions, c => c.CustomLabel == "我何须亲自动手" && Math.Abs(c.TotalValue - (-30)) < 1e-6);
        Assert.Equal(6.5 * 0.70, noHandsResult.StatResults[CalcAffixStatRow.MoveSpeed].ResultValue, 4);
    }

    [Fact]
    public void BaseLv5Moon_ConvertsSentryCapToTangleCapAndClockDamage()
    {
        BuildState state = CreateState();
        HeroTraitSnapshot lv5Snap = Snapshot(state, baseRank: 5);
        HeroTraitSnapshot lv1Snap = Snapshot(state, baseRank: 1);
        BuildAffixList list = ListOf("+2 哨卫数量上限");

        HeroTraitEffects lv5Effects = HeroTraitEffectBuilder.Build(lv5Snap, list, null);
        HeroTraitEffects lv1Effects = HeroTraitEffectBuilder.Build(lv1Snap, list, null);

        // 基础 Lv5 人造月亮：+2 哨卫数量上限 → +2 纠缠数量上限（基础上限 2 → 4 封顶）
        TangleSnapshot lv5Tangle = TangleResolver.Resolve(list, lv5Effects);
        TangleSnapshot lv1Tangle = TangleResolver.Resolve(list, lv1Effects);
        Assert.Equal(2, lv5Tangle.CapBonus);
        Assert.Equal(4, lv5Tangle.Cap);
        Assert.Contains(lv5Tangle.CapContributions, c => c.CustomLabel == "哨卫转换" && Math.Abs(c.TotalValue - 2) < 1e-6);
        Assert.Equal(0, lv1Tangle.CapBonus);

        // 基础 Lv5 人造月亮：每 +1 哨卫数量上限，额外 +20% 发条核心伤害（+2 → +40%）
        var conditions = new FrostBoltConditions(SentryCapDelta: 2, Stored: 0);
        FrostBoltResult lv5Bolt = HomingFrostBolt.Calculate(lv5Snap, conditions, 4, 1.54, 1, 1, 1, 0, 0, 0, 0, 0, false);
        FrostBoltResult lv1Bolt = HomingFrostBolt.Calculate(lv1Snap, conditions, 4, 1.54, 1, 1, 1, 0, 0, 0, 0, 0, false);
        Assert.Equal(40.0, lv5Bolt.ClockBonus, 6);
        Assert.Equal(0.0, lv1Bolt.ClockBonus, 6);
    }

    [Fact]
    public void TimeScale_ExtendsSelvesCooldownAndBoostsEffectByCooldownRecovery()
    {
        // 1320013 + 1320024 Lv5：诸我之我冷却回复速度改为延长冷却；每 +2% 冷却回复速度效果 +8%（上限 +160%）
        HeroTraitSnapshot snap = DirectSnapshot(5, ("1320013", 5), ("1320024", 5));
        Assert.Equal(160.0, UltimateOneTraitCalculator.TimeScaleEffectPercentAt(5, 40), 6);
        Assert.Equal(80.0, UltimateOneTraitCalculator.TimeScaleEffectPercentAt(5, 20), 6);

        // 手动指定诸我之我覆盖率 100%：FrostBonus = 36 × 6 层 × 1 × (1 + 160%) = 561.6
        var conditions = new FrostBoltConditions(SelvesEquipped: true, SelvesUptime: 1, Stored: 6);
        FrostBoltResult result = HomingFrostBolt.Calculate(snap, conditions, 4, 1.54, 1, 1, 1, 0, 40, 0, 0, 0, false);
        Assert.Equal(36 * 6 * 2.6, result.FrostBonus, 4);
        Assert.Equal(1.0, result.SelvesUptime, 6);

        // 不手动指定覆盖率：冷却回复 +40% 使冷却延长（覆盖率下降），持续时间延长（含 1320013 +28%）按 200% 作用
        var auto = new FrostBoltConditions(SelvesEquipped: true, Stored: 6);
        FrostBoltResult autoResult = HomingFrostBolt.Calculate(snap, auto, 4, 1.54, 1, 1, 1, 0, 40, 0, 0, 0, false);
        double expectedCoverage = Math.Min(1.0, 7.0 / 16.0 * (1 + 2 * 28 / 100.0) * (1.0 / 1.4));
        Assert.Equal(expectedCoverage, autoResult.SelvesUptime, 6);

        // 无 1320024 时：冷却回复 +40% 缩短冷却（覆盖率上升）且效果不变
        HeroTraitSnapshot baselineSnap = DirectSnapshot(5, ("1320013", 5));
        FrostBoltResult baseline = HomingFrostBolt.Calculate(baselineSnap, auto, 4, 1.54, 1, 1, 1, 0, 40, 0, 0, 0, false);
        double baselineCoverage = Math.Min(1.0, 7.0 / 16.0 * 1.28 * 1.4);
        Assert.Equal(36 * 6 * baselineCoverage, baseline.FrostBonus, 4);
        Assert.Equal(baselineCoverage, baseline.SelvesUptime, 6);
    }

    [Fact]
    public void NoHands_AddsClockDamageDuringSelves()
    {
        // 1320013 + 1320025 Lv5：诸我之我持续期间及结束后 4 秒内额外 +27% 发条核心伤害（按覆盖率折算）
        HeroTraitSnapshot snap = DirectSnapshot(5, ("1320013", 5), ("1320025", 5));
        HeroTraitSnapshot baselineSnap = DirectSnapshot(5, ("1320013", 5));
        var conditions = new FrostBoltConditions(SelvesEquipped: true, SelvesUptime: 1, Stored: 0);
        FrostBoltResult withNoHands = HomingFrostBolt.Calculate(snap, conditions, 4, 1.54, 1, 1, 1, 0, 0, 0, 0, 0, false);
        FrostBoltResult baseline = HomingFrostBolt.Calculate(baselineSnap, conditions, 4, 1.54, 1, 1, 1, 0, 0, 0, 0, 0, false);
        Assert.Equal(1.27, withNoHands.Outgoing / baseline.Outgoing, 6);
    }

    [Fact]
    public void GraspAndNoHide_ScaleReturnDamageAndReturns()
    {
        // 1320011 Lv5：召还的投射物额外 +28% 伤害；1320021 Lv5：每穿透 +45%（上限 4 次 = 180%），每弹射 +1 最大召还次数（上限 +2）
        HeroTraitSnapshot snap = DirectSnapshot(5, ("1320011", 5), ("1320021", 5), ("1320013", 5));
        var conditions = new FrostBoltConditions(VaultEquipped: true, VaultUptime: 1, ReturnHitChance: 1, Stored: 0);
        FrostBoltResult result = HomingFrostBolt.Calculate(snap, conditions, 4, 1.54, 1, 1, 1, 0, 0, 0, pierce: 4, bounce: 5, barb: false);
        Assert.Equal(3, result.Returns);
        Assert.Equal(1.28 * (1 + 4 * 0.45), result.ReturnFactor, 6);
    }

    [Fact]
    public void NonCoreSkill_CannotBeTangleOrBurst()
    {
        HeroTraitSnapshot snap = Snapshot(CreateState());
        // 非核心技能（主动第 2 行）：纠缠 / 迸发模式与普通模式结果一致
        CalculatorComputationResult normal = Compute(snap, "Chromatic_Shot", rowIndex: 1, spellMode: SpellSkillMode.Normal);
        CalculatorComputationResult tangle = Compute(snap, "Chromatic_Shot", rowIndex: 1, spellMode: SpellSkillMode.Tangle);
        CalculatorComputationResult burst = Compute(snap, "Chromatic_Shot", rowIndex: 1, spellMode: SpellSkillMode.Burst);
        Assert.Equal(normal.Dps!.TotalDps, tangle.Dps!.TotalDps, 6);
        Assert.Equal(normal.Dps.TotalDps, burst.Dps!.TotalDps, 6);
        Assert.DoesNotContain("纠缠模式", tangle.Dps.FormulaHint, StringComparison.Ordinal);
        Assert.DoesNotContain("迸发模式", burst.Dps.FormulaHint, StringComparison.Ordinal);
    }

    [Fact]
    public void CoreSkill_CanUseTangleAndBurstModes_WithoutSpellTangleSupport()
    {
        // 2027-01-02 用户口径：英雄特性为最终之人时，核心主动法术技能无需装备「法术纠缠」辅助即可选「纠缠」；
        // 「迸发」仍需玩家法术迸发层数上限不为 0。
        HeroTraitSnapshot snap = Snapshot(CreateState());
        BuildAffixList list = ListOf("+(40-50)% 纠缠伤害加深", "法术迸发上限 +1");
        CalculatorComputationResult normal = Compute(snap, "Chromatic_Shot", list: list);
        CalculatorComputationResult tangle = Compute(snap, "Chromatic_Shot", spellMode: SpellSkillMode.Tangle, list: list);
        CalculatorComputationResult burst = Compute(snap, "Chromatic_Shot", spellMode: SpellSkillMode.Burst, list: list, burstTriggersPerSecond: 5);

        Assert.Equal(1.5, tangle.Dps!.TotalDps / normal.Dps!.TotalDps, 4);
        Assert.Contains("纠缠模式", tangle.Dps.FormulaHint ?? string.Empty, StringComparison.Ordinal);
        Assert.Equal("迸发频率", burst.Dps!.SpeedKind);
        Assert.Equal(5, burst.Dps.Speed, 9);
    }

    [Fact]
    public void RevivalUniversalYuga_GrantsFourthTraitPointAndMaxRankFourthTrait()
    {
        Hero hero = HeroDatabase.Default.Find(UltimateOneTraitCalculator.HeroId)!;
        var state = new BuildState { Level = 95, SelectedHeroId = hero.Id };
        state.Memories.SetRevivalAffix(MemoryKind.Origin, MemoryRevivalDatabase.Default.Find(UltimateOneTraitCalculator.UniversalYugaRevivalId)!);
        Assert.True(state.IsUniversalYugaExtraSlotEnabled);

        var selection = new HeroTraitSelection(hero, state.Level, state.IsMemoryCarried, state.IsUniversalYugaExtraSlotEnabled);
        Assert.Equal(4, selection.PointsTotal);
        // 前置链：1320011（45）→ 1320021（60）→ 1320031（75），第四个特性选 1320012（45）
        Assert.True(selection.Select("1320011"));
        Assert.True(selection.Select("1320021"));
        Assert.True(selection.Select("1320031"));
        Assert.True(selection.Select("1320012"));
        Assert.Equal(4, selection.PointsUsed);
        Assert.False(selection.Select("1320013")); // 点数已用尽
        Assert.True(selection.IsExtraSlotTrait("1320012"));
        Assert.False(selection.IsExtraSlotTrait("1320011"));

        state.HeroTraits = selection;
        Assert.Equal(5, state.TraitRankFor(hero.FindTrait("1320012")!)); // 第四个特性直接满级
        Assert.True(state.TraitRankFor(hero.FindTrait("1320011")!) < 5);

        // 未携带该复苏词缀：只有 3 点，无法选第 4 个特性
        var plain = new BuildState { Level = 95, SelectedHeroId = hero.Id };
        var plainSelection = new HeroTraitSelection(hero, plain.Level, plain.IsMemoryCarried, plain.IsUniversalYugaExtraSlotEnabled);
        Assert.Equal(3, plainSelection.PointsTotal);
        Assert.True(plainSelection.Select("1320011"));
        Assert.True(plainSelection.Select("1320021"));
        Assert.True(plainSelection.Select("1320031"));
        Assert.False(plainSelection.Select("1320012"));
    }

    [Fact]
    public void RevivalUniversalYuga_RoundTripsThroughBuildDataTransfer()
    {
        Hero hero = HeroDatabase.Default.Find(UltimateOneTraitCalculator.HeroId)!;
        var state = new BuildState { Level = 95, SelectedHeroId = hero.Id };
        state.Memories.SetRevivalAffix(MemoryKind.Origin, MemoryRevivalDatabase.Default.Find(UltimateOneTraitCalculator.UniversalYugaRevivalId)!);
        var selection = new HeroTraitSelection(hero, state.Level, state.IsMemoryCarried, state.IsUniversalYugaExtraSlotEnabled);
        foreach (string id in new[] { "1320011", "1320021", "1320031", "1320012" })
        {
            Assert.True(selection.Select(id));
        }

        state.HeroTraits = selection;
        string json = BuildDataTransfer.Serialize(state, "0.1.0");
        var target = new BuildState();
        BuildImportSummary summary = BuildDataTransfer.ImportJson(target, json);
        Assert.Empty(summary.Warnings);
        Assert.Equal(4, target.HeroTraits!.SelectedTraitIds.Count);
        Assert.Contains("1320012", target.HeroTraits.SelectedTraitIds);
        Assert.True(target.HeroTraits.IsExtraSlotTrait("1320012"));
        Assert.Equal(5, target.TraitRankFor(hero.FindTrait("1320012")!));
    }

    [Fact]
    public void RemainingNodes_AreRegisteredAsMechanicNotes()
    {
        // 60 级因果之线 / 万物服从 / 75 级末日 / 报偿：登记为机制说明（0 值额外贡献），不改变乘区
        HeroTraitSnapshot snap = DirectSnapshot(5, ("1320012", 5), ("1320022", 5), ("1320031", 5));
        UltimateOneTraitEffects effects = UltimateOneTraitCalculator.BuildEffects(snap)!;
        Assert.Contains(effects.SummaryContributions, c => c.CustomLabel == "我将收拢因果之线" && c.TotalValue == 0);
        Assert.Contains(effects.SummaryContributions, c => c.CustomLabel == "我看今日不是末日" && c.TotalValue == 0);

        HeroTraitSnapshot obeySnap = DirectSnapshot(5, ("1320012", 5), ("1320023", 5), ("1320032", 5));
        UltimateOneTraitEffects obey = UltimateOneTraitCalculator.BuildEffects(obeySnap)!;
        Assert.Contains(obey.SummaryContributions, c => c.CustomLabel == "我要万物服从于我" && c.TotalValue == 0);
        Assert.Contains(obey.SummaryContributions, c => c.CustomLabel == "我来收取我的报偿" && c.TotalValue == 0);

        // 追忆复苏「+1 全宇宙尤加存在上限」也登记明细
        BuildState state = CreateState();
        state.Memories.SetRevivalAffix(MemoryKind.Origin, MemoryRevivalDatabase.Default.Find(UltimateOneTraitCalculator.UniversalYugaRevivalId)!);
        HeroTraitSnapshot revivalSnap = Snapshot(state);
        Assert.Contains(UltimateOneTraitCalculator.BuildEffects(revivalSnap)!.SummaryContributions, c => c.CustomLabel == "追忆复苏");
    }
}
