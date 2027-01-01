using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 编年史 13 类状态与「状态效果」词缀口径（tlidb 帮助手册 / 状态页，2026-12-30 用户确认）：
/// <list type="bullet">
///   <item>怪物：瘫痪（受伤 +15%，控制类）、软弱（受法术伤害 +15%）、三渗透（受对应元素伤害 +13%）。</item>
///   <item>角色：法术激进（+7% 施法速度与法术伤害）、攻击激进（+5% 攻击速度与攻击伤害、+10% 移动速度）、
///   刚猛（+10% 物理伤害、-3% 受到伤害）、邪祟（+7% 腐蚀伤害）、折磨（满 3 层、每层 +5% 持续伤害）、
///   战意（满 100 点、每点 +2% 暴击值）、迷踪（满 100 点、每点 0.25% 避免伤害）、屏障（吸收 50% 击中伤害）。</item>
///   <item>状态效果词缀：「+(85-100)% 攻击激进效果」「+2% 控制类状态效果」「+40% 火焰渗透效果」等按
///   (100% + 普通提高合计) × Π(1 + 额外效果% ÷ 100) 放大状态基础效果；多层默认满层。</item>
/// </list>
/// </summary>
public sealed class StatusEffectTests
{
    private static BuildAffixList ListOf(params string[] texts)
    {
        var lines = texts.Select(t => new BuildAffixLine("前缀 1", "T2", "测试", t, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("装备", "武器1", "测试物品", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static readonly Skill SpellSkill = SkillDatabase.Default.Find("Chromatic_Shot")!;
    private static readonly Skill AttackSkill = SkillDatabase.Default.ActiveSkills.First(OutputRowVisibility.IsAttackSkill);

    private static readonly Skill DotSkill = new(
        "test.dot.skill", "测试持续伤害", SkillKind.Active, new[] { "持续", "主动" }, "造成持续伤害", string.Empty);

    private static readonly AttackWeaponSnapshot TestWeapon = new(
        "测试法杖", new[] { "100 - 100 物理伤害", "1.5 攻击速度", "500 暴击值" }, Array.Empty<WeaponAffixText>());

    private static CalculatorComputationResult Compute(
        BuildAffixList list, Skill skill, StatusConfig statuses)
        => CalculatorComputation.Compute(new CalculatorComputationInput(
            list, 95, 90, 100, 100, 100, skill.Id, 0, skill, 20, TestWeapon, Statuses: statuses));

    [Fact]
    public void Resolve_NoStatuses_AllEffectsAreNeutral()
    {
        StatusSnapshot snapshot = StatusEffectResolver.Resolve(BuildAffixList.Empty, StatusConfig.None);

        Assert.Equal(14, snapshot.Effects.Count);
        Assert.All(snapshot.Effects.Values, effect =>
        {
            Assert.False(effect.IsActive);
            Assert.Equal(100.0, effect.EffectPercent, 6);
            Assert.Equal(1.0, effect.Factor, 6);
            Assert.Equal(0.0, effect.NetPercent, 6);
            Assert.False(string.IsNullOrWhiteSpace(effect.WikiDescription));
        });
        Assert.Empty(snapshot.EffectContributions);

        StatusDamageProfile profile = StatusEffectResolver.BuildDamageProfile(snapshot, SpellSkill, isAttack: false);
        Assert.Equal(1.0, profile.SpeedFactor, 6);
        Assert.Equal(0.0, profile.CritValuePercent, 6);
        Assert.All(profile.ElementExtraFactors, f => Assert.Equal(1.0, f, 6));
        Assert.All(profile.ElementTakenFactors, f => Assert.Equal(1.0, f, 6));
        Assert.Equal(1.0, profile.AllTakenFactor, 6);
        Assert.Equal(1.0, profile.HitTakenFactor, 6);
        Assert.Equal(string.Empty, profile.FormulaSummary);
    }

    [Fact]
    public void Resolve_MultiLayerStatuses_DefaultToMaxStacks()
    {
        StatusConfig all = new(
            MonsterParalysisControl: true, MonsterFrail: true,
            MonsterFireInfiltration: true, MonsterLightningInfiltration: true, MonsterColdInfiltration: true,
            CharacterSpellAggression: true, CharacterAttackAggression: true, CharacterFerocity: true,
            CharacterProfane: true, CharacterTorment: true, CharacterFightingWill: true,
            CharacterBlur: true, CharacterBarrier: true, CharacterSwift: true);
        StatusSnapshot snapshot = StatusEffectResolver.Resolve(BuildAffixList.Empty, all);

        Assert.Equal(StatusSide.Monster, snapshot.Get(StatusSnapshot.ParalysisControl).Side);
        Assert.Equal(StatusSide.Monster, snapshot.Get(StatusSnapshot.Frail).Side);
        Assert.Equal(StatusSide.Monster, snapshot.Get(StatusSnapshot.FireInfiltration).Side);
        Assert.Equal(StatusSide.Monster, snapshot.Get(StatusSnapshot.LightningInfiltration).Side);
        Assert.Equal(StatusSide.Monster, snapshot.Get(StatusSnapshot.ColdInfiltration).Side);
        Assert.Equal(StatusSide.Character, snapshot.Get(StatusSnapshot.SpellAggression).Side);
        Assert.Equal(StatusSide.Character, snapshot.Get(StatusSnapshot.AttackAggression).Side);
        Assert.Equal(StatusSide.Character, snapshot.Get(StatusSnapshot.Ferocity).Side);
        Assert.Equal(StatusSide.Character, snapshot.Get(StatusSnapshot.Profane).Side);
        Assert.Equal(StatusSide.Character, snapshot.Get(StatusSnapshot.Torment).Side);
        Assert.Equal(StatusSide.Character, snapshot.Get(StatusSnapshot.FightingWill).Side);
        Assert.Equal(StatusSide.Character, snapshot.Get(StatusSnapshot.Blur).Side);
        Assert.Equal(StatusSide.Character, snapshot.Get(StatusSnapshot.Barrier).Side);
        Assert.Equal(StatusSide.Character, snapshot.Get(StatusSnapshot.Swift).Side);

        // 多层 / 多值状态默认满层
        Assert.Equal(GameConstants.TormentMaxStacks, snapshot.Get(StatusSnapshot.Torment).MaxStacks);
        Assert.Equal(3, snapshot.Get(StatusSnapshot.Torment).MaxStacks);
        Assert.Equal(100, snapshot.Get(StatusSnapshot.FightingWill).MaxStacks);
        Assert.Equal(100, snapshot.Get(StatusSnapshot.Blur).MaxStacks);
        Assert.All(snapshot.Effects.Values, effect => Assert.True(effect.IsActive));
    }

    [Fact]
    public void BuildDamageProfile_BaseWikiValues_CharacterOutputAndDefense()
    {
        // 法术激进：施法速度与法术伤害额外 +7%
        StatusSnapshot spell = StatusEffectResolver.Resolve(BuildAffixList.Empty,
            new StatusConfig(CharacterSpellAggression: true));
        StatusDamageProfile spellProfile = StatusEffectResolver.BuildDamageProfile(spell, SpellSkill, isAttack: false);
        Assert.Equal(1.07, spellProfile.SpeedFactor, 6);
        Assert.All(spellProfile.ElementExtraFactors, f => Assert.Equal(1.07, f, 6));
        // 攻击技能下法术激进不生效
        StatusDamageProfile spellOnAttack = StatusEffectResolver.BuildDamageProfile(spell, AttackSkill, isAttack: true);
        Assert.Equal(1.0, spellOnAttack.SpeedFactor, 6);

        // 攻击激进：攻击速度与攻击伤害额外 +5%（移动速度 +10% 为描述项）
        StatusSnapshot attack = StatusEffectResolver.Resolve(BuildAffixList.Empty,
            new StatusConfig(CharacterAttackAggression: true));
        StatusDamageProfile attackProfile = StatusEffectResolver.BuildDamageProfile(attack, AttackSkill, isAttack: true);
        Assert.Equal(1.05, attackProfile.SpeedFactor, 6);
        Assert.All(attackProfile.ElementExtraFactors, f => Assert.Equal(1.05, f, 6));
        Assert.Contains("移动速度 +10%", attackProfile.FormulaSummary, StringComparison.Ordinal);
        StatusDamageProfile attackOnSpell = StatusEffectResolver.BuildDamageProfile(attack, SpellSkill, isAttack: false);
        Assert.Equal(1.0, attackOnSpell.SpeedFactor, 6);

        // 刚猛：仅物理伤害 +10%，受到伤害 -3%
        StatusSnapshot ferocity = StatusEffectResolver.Resolve(BuildAffixList.Empty,
            new StatusConfig(CharacterFerocity: true));
        StatusDamageProfile ferocityProfile = StatusEffectResolver.BuildDamageProfile(ferocity, SpellSkill, isAttack: false);
        Assert.Equal(1.10, ferocityProfile.ElementExtraFactors[BasicFlatElements.Physical], 6);
        Assert.Equal(1.0, ferocityProfile.ElementExtraFactors[BasicFlatElements.Fire], 6);
        Assert.Equal(0.97, ferocityProfile.AllTakenFactor, 6);
        Assert.Equal(1.0, ferocityProfile.HitTakenFactor, 6);

        // 邪祟：仅腐蚀伤害 +7%
        StatusSnapshot profane = StatusEffectResolver.Resolve(BuildAffixList.Empty,
            new StatusConfig(CharacterProfane: true));
        StatusDamageProfile profaneProfile = StatusEffectResolver.BuildDamageProfile(profane, SpellSkill, isAttack: false);
        Assert.Equal(1.07, profaneProfile.ElementExtraFactors[BasicFlatElements.Erosion], 6);
        Assert.Equal(1.0, profaneProfile.ElementExtraFactors[BasicFlatElements.Physical], 6);

        // 折磨：满 3 层 × 每层 5% = +15%，仅持续伤害技能生效
        StatusSnapshot torment = StatusEffectResolver.Resolve(BuildAffixList.Empty,
            new StatusConfig(CharacterTorment: true));
        StatusDamageProfile tormentDot = StatusEffectResolver.BuildDamageProfile(torment, DotSkill, isAttack: false);
        Assert.True(tormentDot.IsDotSkill);
        Assert.All(tormentDot.ElementExtraFactors, f => Assert.Equal(1.15, f, 6));
        StatusDamageProfile tormentHit = StatusEffectResolver.BuildDamageProfile(torment, SpellSkill, isAttack: false);
        Assert.False(tormentHit.IsDotSkill);
        Assert.All(tormentHit.ElementExtraFactors, f => Assert.Equal(1.0, f, 6));

        // 战意：满 100 点 × 每点 2% = +200% 暴击值
        StatusSnapshot fightingWill = StatusEffectResolver.Resolve(BuildAffixList.Empty,
            new StatusConfig(CharacterFightingWill: true));
        StatusDamageProfile willProfile = StatusEffectResolver.BuildDamageProfile(fightingWill, SpellSkill, isAttack: false);
        Assert.Equal(200.0, willProfile.CritValuePercent, 6);

        // 迷踪：满 100 点 × 每点 0.25% = 25% 避免伤害
        StatusSnapshot blur = StatusEffectResolver.Resolve(BuildAffixList.Empty,
            new StatusConfig(CharacterBlur: true));
        StatusDamageProfile blurProfile = StatusEffectResolver.BuildDamageProfile(blur, SpellSkill, isAttack: false);
        Assert.Equal(1.0, blurProfile.AllTakenFactor, 6);
        Assert.Equal(0.75, blurProfile.HitTakenFactor, 6);

        // 屏障：吸收 50% 击中伤害（仅击中）
        StatusSnapshot barrier = StatusEffectResolver.Resolve(BuildAffixList.Empty,
            new StatusConfig(CharacterBarrier: true));
        StatusDamageProfile barrierProfile = StatusEffectResolver.BuildDamageProfile(barrier, SpellSkill, isAttack: false);
        Assert.Equal(1.0, barrierProfile.AllTakenFactor, 6);
        Assert.Equal(0.5, barrierProfile.HitTakenFactor, 6);
    }

    [Fact]
    public void BuildDamageProfile_BaseWikiValues_MonsterTaken()
    {
        // 瘫痪：受到伤害 +15%（全元素）
        StatusSnapshot paralysis = StatusEffectResolver.Resolve(BuildAffixList.Empty,
            new StatusConfig(MonsterParalysisControl: true));
        StatusDamageProfile paralysisProfile = StatusEffectResolver.BuildDamageProfile(paralysis, SpellSkill, isAttack: true);
        Assert.All(paralysisProfile.ElementTakenFactors, f => Assert.Equal(1.15, f, 6));

        // 软弱：受到法术伤害 +15%，攻击技能下不生效
        StatusSnapshot frail = StatusEffectResolver.Resolve(BuildAffixList.Empty,
            new StatusConfig(MonsterFrail: true));
        StatusDamageProfile frailSpell = StatusEffectResolver.BuildDamageProfile(frail, SpellSkill, isAttack: false);
        Assert.All(frailSpell.ElementTakenFactors, f => Assert.Equal(1.15, f, 6));
        StatusDamageProfile frailAttack = StatusEffectResolver.BuildDamageProfile(frail, AttackSkill, isAttack: true);
        Assert.All(frailAttack.ElementTakenFactors, f => Assert.Equal(1.0, f, 6));

        // 三渗透：各自仅影响对应元素 +13%
        StatusSnapshot infiltrations = StatusEffectResolver.Resolve(BuildAffixList.Empty, new StatusConfig(
            MonsterFireInfiltration: true, MonsterLightningInfiltration: true, MonsterColdInfiltration: true));
        StatusDamageProfile infilProfile = StatusEffectResolver.BuildDamageProfile(infiltrations, SpellSkill, isAttack: false);
        Assert.Equal(1.13, infilProfile.ElementTakenFactors[BasicFlatElements.Fire], 6);
        Assert.Equal(1.13, infilProfile.ElementTakenFactors[BasicFlatElements.Lightning], 6);
        Assert.Equal(1.13, infilProfile.ElementTakenFactors[BasicFlatElements.Cold], 6);
        Assert.Equal(1.0, infilProfile.ElementTakenFactors[BasicFlatElements.Physical], 6);
        Assert.Equal(1.0, infilProfile.ElementTakenFactors[BasicFlatElements.Erosion], 6);
    }

    [Fact]
    public void StatusEffectAffixes_AmplifyStatusByNormalPlusExtraFormula()
    {
        // +(85-100)% 攻击激进效果 → 区间取上限 +100% → 实际效果 ×2 → 攻击伤害/速度 +10%
        StatusSnapshot attack = StatusEffectResolver.Resolve(ListOf("+(85-100)% 攻击激进效果"),
            new StatusConfig(CharacterAttackAggression: true));
        Assert.Equal(200.0, attack.Get(StatusSnapshot.AttackAggression).EffectPercent, 6);
        Assert.Equal(2.0, attack.Get(StatusSnapshot.AttackAggression).Factor, 6);
        Assert.Single(attack.EffectContributions);
        Assert.Equal(100.0, attack.EffectContributions[0].TotalValue, 6);
        StatusDamageProfile attackProfile = StatusEffectResolver.BuildDamageProfile(attack, AttackSkill, isAttack: true);
        Assert.Equal(1.10, attackProfile.SpeedFactor, 6);
        Assert.All(attackProfile.ElementExtraFactors, f => Assert.Equal(1.10, f, 6));
        Assert.Contains("攻击激进", attackProfile.FormulaSummary, StringComparison.Ordinal);

        // +2% 控制类状态效果 → 瘫痪（控制类）从 +15% 放大到 +15.3%
        StatusSnapshot control = StatusEffectResolver.Resolve(ListOf("+2% 控制类状态效果"),
            new StatusConfig(MonsterParalysisControl: true));
        Assert.Equal(102.0, control.Get(StatusSnapshot.ParalysisControl).EffectPercent, 6);
        StatusDamageProfile controlProfile = StatusEffectResolver.BuildDamageProfile(control, SpellSkill, isAttack: false);
        Assert.Equal(1.153, controlProfile.ElementTakenFactors[BasicFlatElements.Physical], 6);

        // 「施加的瘫痪效果」同样生效（怪物瘫痪）
        StatusSnapshot appliedParalysis = StatusEffectResolver.Resolve(ListOf("+10% 施加的瘫痪效果"),
            new StatusConfig(MonsterParalysisControl: true));
        Assert.Equal(110.0, appliedParalysis.Get(StatusSnapshot.ParalysisControl).EffectPercent, 6);
        Assert.Equal(1.165, StatusEffectResolver.BuildDamageProfile(
            appliedParalysis, SpellSkill, isAttack: false).ElementTakenFactors[BasicFlatElements.Fire], 6);

        // +40% 火焰渗透效果 → 火焰渗透 +13% × 1.4 = +18.2%
        StatusSnapshot fire = StatusEffectResolver.Resolve(ListOf("+40% 火焰渗透效果"),
            new StatusConfig(MonsterFireInfiltration: true));
        Assert.Equal(140.0, fire.Get(StatusSnapshot.FireInfiltration).EffectPercent, 6);
        StatusDamageProfile fireProfile = StatusEffectResolver.BuildDamageProfile(fire, SpellSkill, isAttack: false);
        Assert.Equal(1.182, fireProfile.ElementTakenFactors[BasicFlatElements.Fire], 6);
        Assert.Equal(1.0, fireProfile.ElementTakenFactors[BasicFlatElements.Cold], 6);

        // 普通提高相加 × 额外乘区单独相乘：(100 + 20 + 30)% × (1 + 50%) = 225%
        StatusSnapshot mixed = StatusEffectResolver.Resolve(
            ListOf("+20% 法术激进效果", "+30% 法术激进效果", "额外 +50% 法术激进效果"),
            new StatusConfig(CharacterSpellAggression: true));
        Assert.Equal(225.0, mixed.Get(StatusSnapshot.SpellAggression).EffectPercent, 6);
        Assert.Equal(3, mixed.EffectContributions.Count);
        StatusDamageProfile mixedProfile = StatusEffectResolver.BuildDamageProfile(mixed, SpellSkill, isAttack: false);
        Assert.Equal(1 + 0.07 * 2.25, mixedProfile.SpeedFactor, 6);

        // 屏障吸收量 / 屏障吸收比例 → 屏障 50% × 1.4 = 70%
        StatusSnapshot barrier = StatusEffectResolver.Resolve(
            ListOf("+20% 屏障吸收量", "+20% 屏障吸收比例"), new StatusConfig(CharacterBarrier: true));
        Assert.Equal(140.0, barrier.Get(StatusSnapshot.Barrier).EffectPercent, 6);
        Assert.Equal(0.30, StatusEffectResolver.BuildDamageProfile(
            barrier, SpellSkill, isAttack: false).HitTakenFactor, 6);

        // 多层状态效果词缀同样放大满层数值：折磨 3 × 5% × 2 = +30%
        StatusSnapshot torment = StatusEffectResolver.Resolve(ListOf("+100% 折磨效果"),
            new StatusConfig(CharacterTorment: true));
        Assert.All(StatusEffectResolver.BuildDamageProfile(
            torment, DotSkill, isAttack: false).ElementExtraFactors, f => Assert.Equal(1.30, f, 6));
    }

    [Fact]
    public void StatusEffectAffixes_ExcludeConditionalChanceSummonEnemyAndCapText()
    {
        string[] excluded =
        {
            "如果最近使用过药剂，+50% 攻击激进效果",
            "召唤物 +30% 刚猛效果",
            "敌人受到的 +20% 火焰渗透效果",
            "每有 1 层祝福，+10% 战意效果，上限 +100%",
            "+20% 几率获得 50% 迷踪效果",
            "+15% 屏障吸收量上限为 100%",
            "+20% 法术伤害",
            "被辅助技能 +40% 攻击激进效果",
        };
        StatusSnapshot snapshot = StatusEffectResolver.Resolve(ListOf(excluded), new StatusConfig(
            CharacterAttackAggression: true, CharacterFerocity: true, CharacterFightingWill: true,
            CharacterBlur: true, CharacterBarrier: true, MonsterFireInfiltration: true));

        Assert.Empty(snapshot.EffectContributions);
        Assert.All(snapshot.Effects.Values, effect => Assert.Equal(100.0, effect.EffectPercent, 6));

        // 排除文本与有效文本混排时，只计有效文本
        StatusSnapshot mixed = StatusEffectResolver.Resolve(ListOf(
            "召唤物 +30% 刚猛效果", "+20% 刚猛效果", "敌人受到的 +20% 火焰渗透效果"),
            new StatusConfig(CharacterFerocity: true));
        Assert.Single(mixed.EffectContributions);
        Assert.Equal(120.0, mixed.Get(StatusSnapshot.Ferocity).EffectPercent, 6);
        Assert.Equal(1.12, StatusEffectResolver.BuildDamageProfile(
            mixed, SpellSkill, isAttack: false).ElementExtraFactors[BasicFlatElements.Physical], 6);
    }

    [Fact]
    public void Compute_StatusesFlowIntoDpsAndSurvival()
    {
        CalculatorComputationResult baseline = Compute(BuildAffixList.Empty, SpellSkill, StatusConfig.None);
        CalculatorComputationResult withOutputStatuses = Compute(BuildAffixList.Empty, SpellSkill, new StatusConfig(
            CharacterSpellAggression: true, MonsterParalysisControl: true));
        CalculatorComputationResult withFerocity = Compute(BuildAffixList.Empty, SpellSkill,
            new StatusConfig(CharacterFerocity: true));
        CalculatorComputationResult withAffix = Compute(
            ListOf("+2% 控制类状态效果"), SpellSkill, new StatusConfig(MonsterParalysisControl: true));

        Assert.NotNull(baseline.Dps);
        Assert.NotNull(withOutputStatuses.Dps);
        Assert.NotNull(baseline.Statuses);
        Assert.NotNull(withOutputStatuses.Statuses);

        // 法术激进 +7% 施法速度 × +7% 法术伤害 × 瘫痪怪物承伤 +15% 严格放大秒伤
        // 浮点乘法顺序（每次击中 × 每秒频率）带来 1e-16 量级误差，容差 4 位小数
        Assert.Equal(1.07 * 1.07 * 1.15, withOutputStatuses.Dps.TotalDps / baseline.Dps.TotalDps, 4);
        Assert.Contains("编年史状态", withOutputStatuses.Dps.FormulaHint, StringComparison.Ordinal);

        // 状态效果词缀通过秒伤明细与解析快照体现
        Assert.Equal(102.0, withAffix.Statuses!.Get(StatusSnapshot.ParalysisControl).EffectPercent, 6);
        Assert.Contains(withAffix.Dps!.ExtraContributions, c =>
            c.AffixName.Contains("瘫痪", StringComparison.Ordinal)
            && c.Text.Contains("+15.3%", StringComparison.Ordinal));

        // 刚猛 -3% 进入生存承伤乘区
        Assert.Equal(baseline.SurvivalValue.GeneralReductionFactor * 0.97,
            withFerocity.SurvivalValue.GeneralReductionFactor, 6);
    }
}
