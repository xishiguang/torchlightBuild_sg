using System.ComponentModel;
using System.Runtime.CompilerServices;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Heroes;

// ==================== 药香师｜赛琪 特性配置与数值计算 ====================
// 数据来源：tlidb.com/cn/Licorice_Note（2026-12-27 核对）；规则以用户确认为准。
//
// 生效与计算约定：
// 1. 基础特性「甘草前调」（1800001）需第二个主动技能栏位（技能页主动第 2 行）配置带「灵药」标签的主动技能，否则整体不生效；
// 2. 甘草前调的伤害药材（锐叶草 / 双棘花 / 弥散孢子）与防御药材（韧苔 / 幽灵花蕊 / 变色藤）各只能选一项、同类互斥；
// 3. 甘草前调选中的伤害与防御药材效果均受「灵药技能效果」加成；Lv.5「人造月亮」额外 +12% 灵药技能效果；
// 4. 辛味通窍盐（1800011）的预备技能加成仅作用于该特性随机预备的那一个激发 / 诅咒技能，同一时间只有一个能受加成；
//    功能药材（荚果壳 / 剑兰叶片 / 风滚草种籽）的充能进度不受灵药技能效果影响；
// 5. 60 级特性「长生不老药」（1800021）与「野心家香氛」（1800022）互斥（由 HeroTraitSelection 同需求等级组互斥保证）；
//    「野心家香氛」的灵药技能效果加成 BUFF 一般视为常驻；
// 6. 不凋花蜜露（1800031）提供「灵药技能效果」加成（最大生命 / 最大魔力加成的百分比折算，有上限）；
// 7. 复调甘草酊（1800032）第三个主动技能栏位视为特殊药香瓶，其特殊药材效果不受灵药技能效果影响。

/// <summary>甘草前调 · 伤害药材（三选一，互斥）。</summary>
public enum SageDamageHerb
{
    /// <summary>未选择。</summary>
    None,

    /// <summary>锐叶草：你和召唤物暴击时，额外 +8~12% 伤害。</summary>
    SharpLeaf,

    /// <summary>双棘花：收割时，+10~14% 概率收割两次。</summary>
    TwinThornFlower,

    /// <summary>弥散孢子：释放该技能时，15 米内敌人额外 +5~9% 受到的伤害，最多 2 层，持续 8 秒。</summary>
    DiffuseSpore,
}

/// <summary>甘草前调 · 防御药材（三选一，互斥）。</summary>
public enum SageDefenseHerb
{
    /// <summary>未选择。</summary>
    None,

    /// <summary>韧苔：存在任意召唤物时，额外 -6~10% 受到的伤害（至多额外 -60%）。</summary>
    ToughMoss,

    /// <summary>幽灵花蕊：6~10% 的伤害优先抵扣魔力。</summary>
    GhostFlowerCore,

    /// <summary>变色藤：6~10% 受到的物理伤害转化为随机元素伤害。</summary>
    ChameleonVine,
}

/// <summary>辛味通窍盐 · 功能药材（充能回复方式，三选一，互斥）。</summary>
public enum SageUtilityHerb
{
    /// <summary>未选择。</summary>
    None,

    /// <summary>荚果壳：暴击时获得充能进度（间隔 0.5 秒）。</summary>
    PodShell,

    /// <summary>剑兰叶片：造成收割时获得充能进度（间隔 0.5 秒）。</summary>
    GladiolusLeaf,

    /// <summary>风滚草种籽：每移动 6 米获得充能进度（间隔 0.5 秒）。</summary>
    TumbleweedSeed,
}

/// <summary>复调甘草酊 · 特殊药材（三选一，互斥）。</summary>
public enum SageSpecialHerb
{
    /// <summary>未选择。</summary>
    None,

    /// <summary>妖精的眼泪：溢出生命回复转化为护盾回复，并按最大护盾增伤。</summary>
    FairyTear,

    /// <summary>雷龙的鳞片：击败敌人时几率爆炸造成真实伤害，Lv.2 起额外增伤。</summary>
    DragonScale,

    /// <summary>石像鬼的犄角：提高格挡几率，格挡成功后承受反噬真实伤害。</summary>
    GargoyleHorn,
}

/// <summary>药香师特性配置：药材三选一（各组内天然互斥）与额外灵药技能效果来源。</summary>
public sealed class SageTraitLoadout : INotifyPropertyChanged
{
    private SageDamageHerb _damageHerb = SageDamageHerb.SharpLeaf;
    private SageDefenseHerb _defenseHerb = SageDefenseHerb.ToughMoss;
    private SageUtilityHerb _utilityHerb = SageUtilityHerb.PodShell;
    private SageSpecialHerb _specialHerb = SageSpecialHerb.FairyTear;
    private double _extraElixirEffectBonusPercent;
    private double _maxManaIncreasedPercent;
    private bool _hasSummon = true;
    private double _temporaryResourcePercent;
    private double _maxShield;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>甘草前调 · 伤害药材（默认锐叶草；同类三选一）。</summary>
    public SageDamageHerb DamageHerb
    {
        get => _damageHerb;
        set => Set(ref _damageHerb, value);
    }

    /// <summary>甘草前调 · 防御药材（默认韧苔；同类三选一）。</summary>
    public SageDefenseHerb DefenseHerb
    {
        get => _defenseHerb;
        set => Set(ref _defenseHerb, value);
    }

    /// <summary>辛味通窍盐 · 功能药材（默认荚果壳；同类三选一）。</summary>
    public SageUtilityHerb UtilityHerb
    {
        get => _utilityHerb;
        set => Set(ref _utilityHerb, value);
    }

    /// <summary>复调甘草酊 · 特殊药材（默认妖精的眼泪；同类三选一）。</summary>
    public SageSpecialHerb SpecialHerb
    {
        get => _specialHerb;
        set => Set(ref _specialHerb, value);
    }

    /// <summary>来自装备 / 天赋 / 词缀等其他来源的「灵药技能效果」加成（百分点，手动补充）。</summary>
    public double ExtraElixirEffectBonusPercent
    {
        get => _extraElixirEffectBonusPercent;
        set => Set(ref _extraElixirEffectBonusPercent, Math.Max(0, value));
    }

    /// <summary>最大魔力提高（百分点），供「不凋花蜜露」与 <see cref="BuildState.LifeIncreasedPercent"/> 取较大值；默认 0。</summary>
    public double MaxManaIncreasedPercent
    {
        get => _maxManaIncreasedPercent;
        set => Set(ref _maxManaIncreasedPercent, Math.Max(0, value));
    }

    /// <summary>是否存在任意召唤物（韧苔生效条件）；默认按存在召唤物计，可在面板取消。</summary>
    public bool HasSummon
    {
        get => _hasSummon;
        set => Set(ref _hasSummon, value);
    }

    /// <summary>临时生命 / 临时魔力相当于基础最大生命 / 魔力的百分比（长生不老药增伤折算输入）；默认 0。</summary>
    public double TemporaryResourcePercent
    {
        get => _temporaryResourcePercent;
        set => Set(ref _temporaryResourcePercent, Math.Max(0, value));
    }

    /// <summary>当前最大护盾值（复调甘草酊 · 妖精的眼泪按每 400 最大护盾折算增伤）；默认 0。</summary>
    public double MaxShield
    {
        get => _maxShield;
        set => Set(ref _maxShield, Math.Max(0, value));
    }

    private void Set<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

/// <summary>药香师特性计算明细的一行（供「计算」页展示）。</summary>
public sealed record SageTraitResultLine(
    string SlotLabel,
    string TraitName,
    int Rank,
    string Category,
    string Name,
    string ValueText,
    string Note,
    bool AffectedByElixirEffect);

/// <summary>药香师特性一次完整计算的结果。</summary>
public sealed record SageTraitResult(
    bool IsSageHero,
    int BaseTraitRank,
    bool BaseTraitActive,
    string StatusText,
    double ElixirEffectBonusPercent,
    IReadOnlyList<string> ElixirBonusSources,
    int PreparableSkillCount,
    IReadOnlyList<SageTraitResultLine> Lines)
{
    /// <summary>无药香师或未计算时的空结果。</summary>
    public static SageTraitResult NotApplicable { get; } = new(
        false, 0, false, string.Empty, 0, Array.Empty<string>(), 0, Array.Empty<SageTraitResultLine>());
}

/// <summary>
/// 药香师特性的不可变输入快照（与 <see cref="HeroTraitSnapshot"/> 一同在 UI 线程采集，供后台计算线程使用）。
/// 包含药材三选一、额外灵药技能效果、最大魔力提高、召唤物 / 临时资源 / 最大护盾等派生输入，以及第二主动技能栏位状态。
/// </summary>
public sealed record SageTraitSnapshot(
    SageDamageHerb DamageHerb,
    SageDefenseHerb DefenseHerb,
    SageUtilityHerb UtilityHerb,
    SageSpecialHerb SpecialHerb,
    double ExtraElixirEffectBonusPercent,
    double MaxManaIncreasedPercent,
    double LifeIncreasedPercent,
    bool HasSummon,
    double TemporaryResourcePercent,
    double MaxShield,
    bool SecondActiveSlotHasElixir,
    int PreparableSkillCount)
{
    /// <summary>从当前共享状态采集快照。</summary>
    public static SageTraitSnapshot Capture(BuildState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        SageTraitLoadout loadout = state.SageTraits;
        return new SageTraitSnapshot(
            loadout.DamageHerb,
            loadout.DefenseHerb,
            loadout.UtilityHerb,
            loadout.SpecialHerb,
            loadout.ExtraElixirEffectBonusPercent,
            loadout.MaxManaIncreasedPercent,
            state.LifeIncreasedPercent,
            loadout.HasSummon,
            loadout.TemporaryResourcePercent,
            loadout.MaxShield,
            SageTraitCalculator.HasElixirSkillInActiveSlot(state.Skills, SageTraitCalculator.SecondActiveSlotRow),
            SageTraitCalculator.CountPreparableSkills(state.Skills));
    }

    /// <summary>无药香师配置时的空快照。</summary>
    public static SageTraitSnapshot NotApplicable { get; } = new(
        SageDamageHerb.None, SageDefenseHerb.None, SageUtilityHerb.None, SageSpecialHerb.None,
        0, 0, 0, false, 0, 0, false, 0);
}

/// <summary>
/// 药香师｜赛琪（<c>Licorice_Note</c>）特性数值与计算规则引擎：纯 Core 实现，不依赖 UI。
/// 所有 1~5 级数值取自 tlidb 中文站，受「灵药技能效果」加成的部分与不受加成的部分严格分流。
/// </summary>
public static class SageTraitCalculator
{
    /// <summary>药香师在 <c>heroes.json</c> 中的 id。</summary>
    public const string HeroId = "Licorice_Note";

    /// <summary>第二主动技能栏位的行号（0 起，即技能页主动第 2 行）：配置灵药技能后甘草前调才生效。</summary>
    public const int SecondActiveSlotRow = 1;

    /// <summary>第三主动技能栏位的行号（0 起）：复调甘草酊视为特殊药香瓶。</summary>
    public const int ThirdActiveSlotRow = 2;

    /// <summary>灵药技能的原生标签。</summary>
    public const string ElixirTag = "灵药";

    // ---------- 1800001 甘草前调 ----------
    private static readonly double[] SharpLeafDamage = { 8, 9, 10, 11, 12 };
    private static readonly double[] TwinThornFlowerChance = { 10, 11, 12, 13, 14 };
    private static readonly double[] DiffuseSporeVulnerability = { 5, 6, 7, 8, 9 };
    private static readonly double[] ToughMossReduction = { 6, 7, 8, 9, 10 };
    private static readonly double[] GhostFlowerCoreMana = { 6, 7, 8, 9, 10 };
    private static readonly double[] ChameleonVineConversion = { 6, 7, 8, 9, 10 };
    private const double ArtificialMoonElixirEffect = 12;

    // ---------- 1800011 辛味通窍盐 ----------
    private static readonly int[] PrepareIntervalSeconds = { 8, 7, 6, 5, 4 };
    private static readonly double[] PrepareEffectRatioPercent = { 200, 230, 260, 290, 320 };
    private static readonly double[] PrepareExposeCap = { 40, 70, 100, 130, 160 };
    private static readonly double[] PrepareCurseCap = { 30, 50, 70, 90, 110 };
    private static readonly int[] PodShellCharge = { 3, 4, 5, 5, 6 };
    private static readonly int[] GladiolusLeafCharge = { 3, 4, 5, 5, 6 };
    private static readonly int[] TumbleweedSeedCharge = { 2, 3, 4, 4, 5 };

    // ---------- 1800021 长生不老药 ----------
    private static readonly double[] ElixirOfLifeCapPercent = { 20, 25, 30, 40, 50 };
    private static readonly double[] ElixirOfLifeDamagePerStep = { 1, 1.5, 2, 2.5, 3 };
    private static readonly double[] ElixirOfLifeDamageCap = { 5, 10, 15, 20, 25 };

    // ---------- 1800022 野心家香氛 ----------
    private static readonly int[] AmbitionCastCount = { 6, 6, 5, 4, 3 };
    private static readonly double[] AmbitionElixirEffect = { 18, 21, 24, 27, 30 };
    private const double AmbitionDurationPenaltyPercent = 30;

    // ---------- 1800031 不凋花蜜露 ----------
    private static readonly double[] ImmortalityDewRatioPercent = { 100, 120, 140, 160, 180 };
    private static readonly double[] ImmortalityDewCap = { 30, 40, 50, 60, 70 };

    // ---------- 1800032 复调甘草酊（不受灵药技能效果影响） ----------
    private static readonly double[] FairyTearShieldRatio = { 80, 90, 100, 110, 120 };
    private static readonly double[] FairyTearDamagePer400 = { 1, 1.2, 1.4, 1.6, 1.8 };
    private static readonly double[] FairyTearDamageCap = { 40, 48, 56, 62, 70 };
    private static readonly double[] DragonScaleExtraDamage = { 0, 5, 10, 15, 20 };
    private static readonly double[] GargoyleHornBlockChance = { 70, 90, 110, 130, 150 };
    private static readonly double[] GargoyleHornBacklash = { 6, 4.5, 3, 1.5, 0 };

    /// <summary>按当前 <see cref="BuildState"/> 计算药香师全部已生效特性的数值明细。</summary>
    public static SageTraitResult Calculate(BuildState state)
        => Calculate(state, state is null ? null : state.TraitRankFor);

    /// <summary>
    /// 按当前 <see cref="BuildState"/> 计算药香师特性数值；<paramref name="rankResolver"/> 可指定各特性等级（默认取 <see cref="BuildState.TraitRankFor"/>）。
    /// </summary>
    public static SageTraitResult Calculate(BuildState state, Func<HeroTrait, int>? rankResolver)
    {
        ArgumentNullException.ThrowIfNull(state);
        rankResolver ??= state.TraitRankFor;
        HeroTraitSelection? selection = state.HeroTraits;
        if (selection is null || !string.Equals(selection.Hero.Id, HeroId, StringComparison.Ordinal))
        {
            return SageTraitResult.NotApplicable;
        }

        return CalculateCore(
            SageTraitSnapshot.Capture(state),
            id =>
            {
                HeroTrait? trait = selection.Hero.FindTrait(id);
                return trait is not null && selection.IsActive(trait) ? rankResolver(trait) : 0;
            });
    }

    /// <summary>
    /// 按不可变特性快照计算药香师数值（供后台计算线程与 <see cref="HeroTraitEffectBuilder"/> 调用，与 UI 面板共用同一套规则）。
    /// </summary>
    public static SageTraitResult CalculateFromSnapshot(HeroTraitSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return snapshot.IsSage && snapshot.Sage is { } sage
            ? CalculateCore(sage, snapshot.RankOf)
            : SageTraitResult.NotApplicable;
    }

    private static SageTraitResult CalculateCore(SageTraitSnapshot sage, Func<string, int> rankOf)
    {
        SageTraitSnapshot loadout = sage;
        int baseRank = rankOf("1800001");
        bool secondSlotHasElixir = sage.SecondActiveSlotHasElixir;
        bool baseActive = baseRank > 0 && secondSlotHasElixir;

        string statusText = baseRank == 0
            ? "未激活「甘草前调」基础特性"
            : secondSlotHasElixir
                ? "第二主动技能栏位已配置灵药技能，「甘草前调」生效"
                : "第二主动技能栏位未配置灵药技能，「甘草前调」及全部药香药材不生效";

        // 1. 汇总「灵药技能效果」加成来源
        var sources = new List<string>();
        double elixirBonus = 0;

        if (baseActive && baseRank >= 5)
        {
            elixirBonus += ArtificialMoonElixirEffect;
            sources.Add($"甘草前调 Lv.{baseRank} · 人造月亮 +{ArtificialMoonElixirEffect}%");
        }

        int ambitionRank = rankOf("1800022");
        if (ambitionRank > 0)
        {
            double amount = ValueAt(AmbitionElixirEffect, ambitionRank);
            elixirBonus += amount;
            sources.Add($"野心家香氛 Lv.{ambitionRank} · 常驻视为 +{Format(amount)}% 灵药技能效果");
        }

        int dewRank = rankOf("1800031");
        if (dewRank > 0)
        {
            double sourcePercent = Math.Max(sage.LifeIncreasedPercent, loadout.MaxManaIncreasedPercent);
            double raw = sourcePercent * ValueAt(ImmortalityDewRatioPercent, dewRank) / 100.0;
            double capped = Math.Min(raw, ValueAt(ImmortalityDewCap, dewRank));
            if (capped > 0)
            {
                elixirBonus += capped;
                sources.Add($"不凋花蜜露 Lv.{dewRank} · 最大生命/魔力加成的 {ValueAt(ImmortalityDewRatioPercent, dewRank)}%（上限 +{ValueAt(ImmortalityDewCap, dewRank)}%）= +{Format(capped)}%");
            }
        }

        if (loadout.ExtraElixirEffectBonusPercent > 0)
        {
            elixirBonus += loadout.ExtraElixirEffectBonusPercent;
            sources.Add($"其他来源（手动补充） +{Format(loadout.ExtraElixirEffectBonusPercent)}%");
        }

        double elixirFactor = 1 + elixirBonus / 100.0;
        int preparable = sage.PreparableSkillCount;
        var lines = new List<SageTraitResultLine>();

        // 2. 甘草前调（1800001）——仅第二主动技能栏配置灵药技能时生效
        if (baseRank > 0)
        {
            const string trait = "甘草前调";
            if (!baseActive)
            {
                lines.Add(new SageTraitResultLine("基础", trait, baseRank, "生效条件", "甘草前调未生效",
                    "不生效", "需在技能页「第 2 主动技能栏」配置带「灵药」标签的主动技能", false));
            }
            else
            {
                lines.Add(new SageTraitResultLine("基础", trait, baseRank, "通用", "基础药香瓶",
                    "第 2 主动技能栏位视为基础药香瓶", "灵药技能的回复效果不会移除；可附加两种药材", false));

                if (loadout.DamageHerb != SageDamageHerb.None)
                {
                    double baseValue = loadout.DamageHerb switch
                    {
                        SageDamageHerb.SharpLeaf => ValueAt(SharpLeafDamage, baseRank),
                        SageDamageHerb.TwinThornFlower => ValueAt(TwinThornFlowerChance, baseRank),
                        SageDamageHerb.DiffuseSpore => ValueAt(DiffuseSporeVulnerability, baseRank),
                        _ => 0,
                    };
                    double finalValue = baseValue * elixirFactor;
                    string name = HerbName(loadout.DamageHerb);
                    string effect = loadout.DamageHerb switch
                    {
                        SageDamageHerb.SharpLeaf => "你和召唤物暴击时额外伤害",
                        SageDamageHerb.TwinThornFlower => "收割时收割两次的概率",
                        SageDamageHerb.DiffuseSpore => "15 米内敌人额外受到的伤害（最多 2 层，持续 8 秒）",
                        _ => string.Empty,
                    };
                    lines.Add(new SageTraitResultLine("基础", trait, baseRank, "伤害药材", name,
                        $"+{Format(baseValue)}% → +{Format(finalValue)}%",
                        $"{effect}；受灵药技能效果 +{Format(elixirBonus)}% 加成", true));
                }

                if (loadout.DefenseHerb != SageDefenseHerb.None)
                {
                    double baseValue = loadout.DefenseHerb switch
                    {
                        SageDefenseHerb.ToughMoss => ValueAt(ToughMossReduction, baseRank),
                        SageDefenseHerb.GhostFlowerCore => ValueAt(GhostFlowerCoreMana, baseRank),
                        SageDefenseHerb.ChameleonVine => ValueAt(ChameleonVineConversion, baseRank),
                        _ => 0,
                    };
                    double finalValue = loadout.DefenseHerb switch
                    {
                        SageDefenseHerb.ToughMoss => Math.Min(60, baseValue * elixirFactor),
                        _ => baseValue * elixirFactor,
                    };
                    string name = HerbName(loadout.DefenseHerb);
                    string effect = loadout.DefenseHerb switch
                    {
                        SageDefenseHerb.ToughMoss => "存在任意召唤物时额外减少受到的伤害（至多额外 -60%）",
                        SageDefenseHerb.GhostFlowerCore => "伤害优先抵扣魔力",
                        SageDefenseHerb.ChameleonVine => "受到的物理伤害转化为随机元素伤害",
                        _ => string.Empty,
                    };
                    string sign = loadout.DefenseHerb == SageDefenseHerb.ToughMoss ? "-" : "+";
                    lines.Add(new SageTraitResultLine("基础", trait, baseRank, "防御药材", name,
                        $"{sign}{Format(baseValue)}% → {sign}{Format(finalValue)}%",
                        $"{effect}；受灵药技能效果 +{Format(elixirBonus)}% 加成", true));
                }

                if (baseRank >= 5)
                {
                    lines.Add(new SageTraitResultLine("基础", trait, baseRank, "Lv.5 额外", "人造月亮",
                        $"+{ArtificialMoonElixirEffect}% 灵药技能效果",
                        "任意药香瓶中的灵药技能额外 +12% 灵药技能效果", false));
                }
            }
        }

        // 3. 辛味通窍盐（1800011）
        int saltRank = rankOf("1800011");
        if (saltRank > 0)
        {
            const string trait = "辛味通窍盐";
            int interval = ValueAt(PrepareIntervalSeconds, saltRank);
            double ratio = ValueAt(PrepareEffectRatioPercent, saltRank);
            double exposeCap = ValueAt(PrepareExposeCap, saltRank);
            double curseCap = ValueAt(PrepareCurseCap, saltRank);
            string uniqueNote = preparable > 1
                ? $"已安装 {preparable} 个带「激发 / 诅咒」标签的技能，同一时间仅 1 个能受该加成（不叠加）"
                : "加成仅作用于该特性随机预备的那一个激发 / 诅咒技能";

            if (baseActive)
            {
                lines.Add(new SageTraitResultLine("45 级", trait, saltRank, "随机预备", "预备间隔与技能加成",
                    $"{interval} 秒 · {Format(ratio)}%（上限：激发 +{Format(exposeCap)}% / 诅咒 +{Format(curseCap)}%）",
                    $"基础药香瓶中的灵药技能持续期间每隔 {interval} 秒随机预备 1 个已安装的激发或诅咒技能；{uniqueNote}", false));
            }
            else
            {
                lines.Add(new SageTraitResultLine("45 级", trait, saltRank, "随机预备", "随基础特性一并不生效",
                    "不生效", "依赖基础药香瓶（需第二主动技能栏位配置灵药技能）", false));
            }

            if (loadout.UtilityHerb != SageUtilityHerb.None)
            {
                int charge = loadout.UtilityHerb switch
                {
                    SageUtilityHerb.PodShell => ValueAt(PodShellCharge, saltRank),
                    SageUtilityHerb.GladiolusLeaf => ValueAt(GladiolusLeafCharge, saltRank),
                    SageUtilityHerb.TumbleweedSeed => ValueAt(TumbleweedSeedCharge, saltRank),
                    _ => 0,
                };
                string trigger = loadout.UtilityHerb switch
                {
                    SageUtilityHerb.PodShell => "暴击时（间隔 0.5 秒）",
                    SageUtilityHerb.GladiolusLeaf => "造成收割时（间隔 0.5 秒）",
                    SageUtilityHerb.TumbleweedSeed => "每移动 6 米（间隔 0.5 秒）",
                    _ => string.Empty,
                };
                lines.Add(new SageTraitResultLine("45 级", trait, saltRank, "功能药材", HerbName(loadout.UtilityHerb),
                    $"充能进度 +{charge}", $"{trigger}；不受灵药技能效果影响", false));
            }
        }

        // 4. 长生不老药（1800021）——与野心家香氛互斥
        int longevityRank = rankOf("1800021");
        if (longevityRank > 0)
        {
            double cap = ValueAt(ElixirOfLifeCapPercent, longevityRank);
            double perStep = ValueAt(ElixirOfLifeDamagePerStep, longevityRank);
            double capDamage = ValueAt(ElixirOfLifeDamageCap, longevityRank);
            lines.Add(new SageTraitResultLine("60 级", "长生不老药", longevityRank, "溢出转化", "临时生命 / 临时魔力",
                $"上限 {Format(cap)}% 基础最大生命 / 魔力",
                "最近每 3 点溢出的生命 / 魔力回复转化为 2 点临时生命 / 临时魔力", false));
            lines.Add(new SageTraitResultLine("60 级", "长生不老药", longevityRank, "增伤", "临时资源增伤",
                $"每 5% 额外 +{Format(perStep)}% 伤害，上限 +{Format(capDamage)}%",
                "每拥有 5% 相当于基础最大生命的临时生命，或相当于基础最大魔力的临时魔力", false));
        }

        // 5. 野心家香氛（1800022）——与长生不老药互斥；BUFF 一般视为常驻
        if (ambitionRank > 0)
        {
            int casts = ValueAt(AmbitionCastCount, ambitionRank);
            double amount = ValueAt(AmbitionElixirEffect, ambitionRank);
            lines.Add(new SageTraitResultLine("60 级", "野心家香氛", ambitionRank, "常驻加成", "灵药技能效果",
                $"+{Format(amount)}% 灵药技能效果（常驻视为）",
                $"释放 {casts} 次灵药技能后触发、持续 4 秒；配装计算按常驻计入，另 -{AmbitionDurationPenaltyPercent}% 灵药技能效果持续时间", false));
        }

        // 6. 不凋花蜜露（1800031）
        if (dewRank > 0)
        {
            double ratio = ValueAt(ImmortalityDewRatioPercent, dewRank);
            double cap = ValueAt(ImmortalityDewCap, dewRank);
            double sourcePercent = Math.Max(sage.LifeIncreasedPercent, loadout.MaxManaIncreasedPercent);
            double actual = Math.Min(sourcePercent * ratio / 100.0, cap);
            lines.Add(new SageTraitResultLine("75 级", "不凋花蜜露", dewRank, "加成来源", "最大生命 / 魔力加成折算",
                $"{Format(ratio)}%（上限 +{Format(cap)}%）→ +{Format(actual)}% 灵药技能效果",
                $"按最大生命提高 {Format(sage.LifeIncreasedPercent)}% / 最大魔力提高 {Format(loadout.MaxManaIncreasedPercent)}% 取较大值折算", false));
        }

        // 7. 复调甘草酊（1800032）——特殊药材不受灵药技能效果影响
        int tinctureRank = rankOf("1800032");
        if (tinctureRank > 0)
        {
            const string trait = "复调甘草酊";
            lines.Add(new SageTraitResultLine("75 级", trait, tinctureRank, "通用", "特殊药香瓶",
                "第 3 主动技能栏位视为特殊药香瓶",
                "可调配灵药技能并附加一种特殊药材；特殊药材效果不受灵药技能效果影响", false));

            if (loadout.SpecialHerb != SageSpecialHerb.None)
            {
                string valueText;
                string note;
                switch (loadout.SpecialHerb)
                {
                    case SageSpecialHerb.FairyTear:
                        valueText = $"溢出生命回复 {Format(ValueAt(FairyTearShieldRatio, tinctureRank))}% → 护盾回复；每 400 最大护盾 +{Format(ValueAt(FairyTearDamagePer400, tinctureRank))}% 伤害（上限 +{Format(ValueAt(FairyTearDamageCap, tinctureRank))}%）";
                        note = "无法充能和返还护盾；不受灵药技能效果影响";
                        break;
                    case SageSpecialHerb.DragonScale:
                        double extra = ValueAt(DragonScaleExtraDamage, tinctureRank);
                        valueText = "30% 几率爆炸，造成被击败敌人最大生命 250% 真实伤害" + (extra > 0 ? $"；额外 +{Format(extra)}% 伤害" : string.Empty);
                        note = "半径 6 米内；你和召唤物的攻击或法术击败敌人时；不受灵药技能效果影响";
                        break;
                    case SageSpecialHerb.GargoyleHorn:
                        valueText = $"格挡几率额外 +{Format(ValueAt(GargoyleHornBlockChance, tinctureRank))}%；格挡成功后每秒受 {Format(ValueAt(GargoyleHornBacklash, tinctureRank))}% 被减免伤害的真实伤害（持续 4 秒）";
                        note = "不受灵药技能效果影响";
                        break;
                    default:
                        valueText = string.Empty;
                        note = string.Empty;
                        break;
                }

                lines.Add(new SageTraitResultLine("75 级", trait, tinctureRank, "特殊药材", HerbName(loadout.SpecialHerb),
                    valueText, note, false));
            }
        }

        return new SageTraitResult(
            IsSageHero: true,
            BaseTraitRank: baseRank,
            BaseTraitActive: baseActive,
            StatusText: statusText,
            ElixirEffectBonusPercent: elixirBonus,
            ElixirBonusSources: sources,
            PreparableSkillCount: preparable,
            Lines: lines);
    }

    /// <summary>
    /// 汇总药香师特性中可落入现有计算模型的数值贡献：
    /// 伤害药材（锐叶草 / 弥散孢子）、长生不老药临时资源增伤、复调甘草酊特殊药材增伤（妖精的眼泪 / 雷龙的鳞片）
    /// 进入「核心 - 输出」与「输出 - 额外伤害加成」；韧苔进入「生存 - 减伤」。
    /// 双棘花（收割概率）、幽灵花蕊 / 变色藤（承伤转化）、辛味通窍盐（预备技能）、石像鬼的犄角（格挡几率）
    /// 属机制型词条，仍在面板展示，不折算进静态属性行。
    /// </summary>
    public static Dictionary<CalcAffixStatRow, List<StatAffixContribution>> BuildContributions(HeroTraitSnapshot snapshot)
    {
        var map = new Dictionary<CalcAffixStatRow, List<StatAffixContribution>>();
        SageTraitResult result = CalculateFromSnapshot(snapshot);
        if (!result.IsSageHero || snapshot.Sage is not { } sage)
        {
            return map;
        }

        string itemTitle = $"英雄特性 · {snapshot.HeroName} · {snapshot.TraitName}";
        double elixirFactor = 1 + result.ElixirEffectBonusPercent / 100.0;
        var damage = new List<StatAffixContribution>();
        var reduction = new List<StatAffixContribution>();

        // 甘草前调 · 伤害 / 防御药材（需第二主动技能栏位配置灵药技能，且受灵药技能效果加成）
        if (result.BaseTraitActive)
        {
            int baseRank = Math.Clamp(result.BaseTraitRank, 1, 5);
            string slot = "基础";
            string tier = $"Lv.{baseRank}";

            if (sage.DamageHerb == SageDamageHerb.SharpLeaf)
            {
                double baseValue = ValueAt(SharpLeafDamage, baseRank);
                double finalValue = baseValue * elixirFactor;
                damage.Add(new StatAffixContribution(
                    "角色", itemTitle, "特性", slot, tier, "甘草前调 · 锐叶草",
                    $"暴击时额外 +{Format(baseValue)}% 伤害 × 灵药技能效果系数 {Format(elixirFactor)}（+{Format(result.ElixirEffectBonusPercent)}%）= 额外 +{Format(finalValue)}%（暴击时）",
                    StatAffixContributionKind.Extra, finalValue, 1, "药香药材"));
            }
            else if (sage.DamageHerb == SageDamageHerb.DiffuseSpore)
            {
                double baseValue = ValueAt(DiffuseSporeVulnerability, baseRank);
                double finalValue = baseValue * elixirFactor;
                damage.Add(new StatAffixContribution(
                    "角色", itemTitle, "特性", slot, tier, "甘草前调 · 弥散孢子",
                    $"敌人额外受到的伤害 +{Format(baseValue)}% × 灵药技能效果系数 {Format(elixirFactor)} = +{Format(finalValue)}%（单层，最多 2 层，持续 8 秒）",
                    StatAffixContributionKind.Extra, finalValue, 1, "药香药材"));
            }

            if (sage.DefenseHerb == SageDefenseHerb.ToughMoss && sage.HasSummon)
            {
                double baseValue = ValueAt(ToughMossReduction, baseRank);
                double finalValue = Math.Min(60, baseValue * elixirFactor);
                reduction.Add(new StatAffixContribution(
                    "角色", itemTitle, "特性", slot, tier, "甘草前调 · 韧苔",
                    $"存在任意召唤物时额外 -{Format(baseValue)}% 受到的伤害 × 灵药技能效果系数 {Format(elixirFactor)} = -{Format(finalValue)}%（上限 -60%）",
                    StatAffixContributionKind.Reduction, finalValue, 1, "韧苔减伤"));
            }
        }

        // 长生不老药（1800021）：每 5% 临时生命 / 魔力额外 +N% 伤害，上限 +M%
        int longevityRank = snapshot.RankOf("1800021");
        if (longevityRank > 0 && sage.TemporaryResourcePercent > 0)
        {
            int steps = (int)Math.Floor(sage.TemporaryResourcePercent / 5.0);
            double perStep = ValueAt(ElixirOfLifeDamagePerStep, longevityRank);
            double cap = ValueAt(ElixirOfLifeDamageCap, longevityRank);
            double value = Math.Min(steps * perStep, cap);
            if (value > 0)
            {
                damage.Add(new StatAffixContribution(
                    "角色", itemTitle, "特性", "60 级", $"Lv.{longevityRank}", "长生不老药 · 临时资源增伤",
                    $"临时生命 / 魔力 {Format(sage.TemporaryResourcePercent)}% → {steps} 个 5% 档 × 每档额外 +{Format(perStep)}% 伤害 = 额外 +{Format(value)}%（上限 +{Format(cap)}%）",
                    StatAffixContributionKind.Extra, value, 1, "临时资源增伤"));
            }
        }

        // 复调甘草酊（1800032）：特殊药材不受灵药技能效果影响
        int tinctureRank = snapshot.RankOf("1800032");
        if (tinctureRank > 0)
        {
            if (sage.SpecialHerb == SageSpecialHerb.FairyTear && sage.MaxShield > 0)
            {
                double per400 = ValueAt(FairyTearDamagePer400, tinctureRank);
                double cap = ValueAt(FairyTearDamageCap, tinctureRank);
                double value = Math.Min(sage.MaxShield / 400.0 * per400, cap);
                if (value > 0)
                {
                    damage.Add(new StatAffixContribution(
                        "角色", itemTitle, "特性", "75 级", $"Lv.{tinctureRank}", "复调甘草酊 · 妖精的眼泪",
                        $"最大护盾 {Format(sage.MaxShield)} ÷ 400 × 每 400 护盾额外 +{Format(per400)}% 伤害 = 额外 +{Format(value)}%（上限 +{Format(cap)}%，不受灵药技能效果影响）",
                        StatAffixContributionKind.Extra, value, 1, "特殊药材"));
                }
            }
            else if (sage.SpecialHerb == SageSpecialHerb.DragonScale)
            {
                double extra = ValueAt(DragonScaleExtraDamage, tinctureRank);
                if (extra > 0)
                {
                    damage.Add(new StatAffixContribution(
                        "角色", itemTitle, "特性", "75 级", $"Lv.{tinctureRank}", "复调甘草酊 · 雷龙的鳞片",
                        $"击败敌人触发爆炸，额外 +{Format(extra)}% 伤害（不受灵药技能效果影响）",
                        StatAffixContributionKind.Extra, extra, 1, "特殊药材"));
                }
            }
        }

        if (damage.Count > 0)
        {
            map[CalcAffixStatRow.CoreOutput] = new List<StatAffixContribution>(damage);
            map[CalcAffixStatRow.ExtraDamageBonus] = new List<StatAffixContribution>(damage);
        }

        if (reduction.Count > 0)
        {
            map[CalcAffixStatRow.DamageReduction] = reduction;
        }

        return map;
    }

    /// <summary>判断指定主动技能栏位是否配置了带「灵药」标签的主动技能。</summary>
    public static bool HasElixirSkillInActiveSlot(SkillLoadout skills, int row)
    {
        ArgumentNullException.ThrowIfNull(skills);
        string? id = skills.GetSkill(isPassive: false, row);
        if (id is null)
        {
            return false;
        }

        Skill? skill = SkillDatabase.Default.Find(id);
        return skill is not null && skill.HasTag(ElixirTag);
    }

    /// <summary>统计当前装配的主动技能中带「激发」或「诅咒」标签的技能数量（决定辛味通窍盐的唯一生效提示）。</summary>
    public static int CountPreparableSkills(SkillLoadout skills)
    {
        ArgumentNullException.ThrowIfNull(skills);
        int count = 0;
        for (int row = 0; row < SkillLoadout.ActiveRowCount; row++)
        {
            string? id = skills.GetSkill(isPassive: false, row);
            if (id is null)
            {
                continue;
            }

            Skill? skill = SkillDatabase.Default.Find(id);
            if (skill is not null && (skill.HasTag("激发") || skill.HasTag("诅咒")))
            {
                count++;
            }
        }

        return count;
    }

    private static int RankOf(Func<HeroTrait, int> rankResolver, HeroTraitSelection selection, string traitId)
    {
        HeroTrait? trait = selection.Hero.FindTrait(traitId);
        return trait is not null && selection.IsActive(trait) ? rankResolver(trait) : 0;
    }

    private static double ValueAt(double[] table, int rank)
        => table[Math.Clamp(rank, 1, table.Length) - 1];

    private static int ValueAt(int[] table, int rank)
        => table[Math.Clamp(rank, 1, table.Length) - 1];

    private static string HerbName(SageDamageHerb herb) => herb switch
    {
        SageDamageHerb.SharpLeaf => "锐叶草",
        SageDamageHerb.TwinThornFlower => "双棘花",
        SageDamageHerb.DiffuseSpore => "弥散孢子",
        _ => "未选择",
    };

    private static string HerbName(SageDefenseHerb herb) => herb switch
    {
        SageDefenseHerb.ToughMoss => "韧苔",
        SageDefenseHerb.GhostFlowerCore => "幽灵花蕊",
        SageDefenseHerb.ChameleonVine => "变色藤",
        _ => "未选择",
    };

    private static string HerbName(SageUtilityHerb herb) => herb switch
    {
        SageUtilityHerb.PodShell => "荚果壳",
        SageUtilityHerb.GladiolusLeaf => "剑兰叶片",
        SageUtilityHerb.TumbleweedSeed => "风滚草种籽",
        _ => "未选择",
    };

    private static string HerbName(SageSpecialHerb herb) => herb switch
    {
        SageSpecialHerb.FairyTear => "妖精的眼泪",
        SageSpecialHerb.DragonScale => "雷龙的鳞片",
        SageSpecialHerb.GargoyleHorn => "石像鬼的犄角",
        _ => "未选择",
    };

    private static string Format(double value)
        => value.ToString(value % 1 == 0 ? "0" : "0.##", System.Globalization.CultureInfo.InvariantCulture);
}
