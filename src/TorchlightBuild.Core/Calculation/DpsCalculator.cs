using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 配置项「怪物是否被冰结」驱动的冰结值增伤快照。
/// 口径（帮助手册）：被冰结的敌人基础拥有 10 点冰结值，每 1 点冰结值额外 +1% 受到冰冷伤害，冰结值上限默认 120（突破词缀 200）。
/// 冰结增伤 = 冰结值 ÷ 100 × 实际冰结效果（基础 100% + 普通% × 额外乘区），为独立额外乘区（仅作用于冰霜元素）。
/// </summary>
public sealed record FrostbiteSnapshot(
    bool IsActive,
    double Value,
    double EffectPercent,
    double ExtraDamagePercent,
    double Factor)
{
    public static FrostbiteSnapshot Build(bool isActive, double value, double effectPercent)
    {
        double v = isActive ? Math.Max(0, value) : 0;
        double effect = Math.Max(0, effectPercent);
        double extraPercent = v * GameConstants.FrostbiteExtraColdDamagePercentPerPoint * (effect / 100.0);
        double factor = 1 + extraPercent / 100.0;
        return new FrostbiteSnapshot(isActive, v, effect, extraPercent, factor);
    }
}

/// <summary>秒伤的单个元素结果（物理 / 火焰 / 冰霜 / 闪电 / 腐蚀）。</summary>
public sealed record DpsElementResult(
    int Index,
    string Name,
    string AccentHex,
    double BaseFlat,
    double BaseFlatWithElementBonus,
    double ElementBonusPercent,
    double ExtraFactor,
    double TakenFactor,
    double Dps,
    IReadOnlyList<StatAffixContribution> ExtraContributions,
    double DpsBeforeShot = 0,
    double FrostbiteFactor = 1,
    double ParalysisFactor = 1,
    double PhantomFactor = 1,
    double SelfBuffFactor = 1,
    double HitDamage = 0)
{
    /// <summary>含转化加权、技能及通用普通增伤的合计倍率。</summary>
    public double NormalFactor { get; init; } = 1;

    /// <summary>该元素基础点伤非 0（为 0 的元素不参与秒伤求和）。</summary>

    public bool HasValue => BaseFlat > 1e-9;

    /// <summary>未应用霰弹有效命中倍率前的单投射物元素秒伤（未提供时回退到 <see cref="Dps"/>）。</summary>
    public double SingleProjectileDps => DpsBeforeShot > 0 ? DpsBeforeShot : Dps;
}

/// <summary>
/// 「核心 · 秒伤」行结果：按元素逐项求和的每秒伤害。
/// <para>
/// 公式：秒伤 = Σ 各元素 [ 基础点伤 × 速度 ×（1 + 普通增伤% ÷ 100）× 额外乘区 × 承伤系数 × 暴击期望 ]。
/// </para>
/// <list type="bullet">
///   <item>基础点伤：各元素基础点伤（<see cref="BasicFlatDamageResult"/>，已含技能面板伤害倍率、武器 / 面板基础点伤 + 附加点伤与一次输出伤害转化）；元素专项普通增伤（如「+30% 火焰伤害」）与通用普通增伤加算（<see cref="DpsElementResult.BaseFlatWithElementBonus"/>）。</item>
///   <item>速度：攻击技能 = 每秒攻击速度（武器基础攻击速度 × 攻击速度提高% × 额外乘区）；法术技能 = 每秒施法速度（技能面板施法速度 × 施法速度提高% × 额外乘区）。</item>
///   <item>普通增伤%：通用「伤害」普通% + 对应技能类型（攻击伤害 / 法术伤害）普通增伤合计；不含额外词缀（额外在额外乘区）。</item>
///   <item>额外乘区：按技能类型与元素筛选后的「额外 …伤害」词缀（通用 + 对应技能类型 + 对应元素 + 标签类）× 双倍几率独立乘区（上限 100%）。</item>
///   <item>承伤系数：物理 = max(0, 1 − 穿透后物理护甲减伤% ÷ 100)；火 / 冰 / 电 / 腐 = max(0, (1 − 穿透后非物理护甲减伤% ÷ 100) × (1 − 穿透后该系抗性% ÷ 100))。</item>
///   <item>暴击期望 = 1 + 暴击率 ×（暴击伤害% ÷ 100 − 1）；攻击技能取攻击暴击率 / 攻击暴击伤害，法术技能取法术暴击率 / 法术暴击伤害。</item>
/// </list>
/// </summary>
public sealed record DpsResult(
    bool HasSkill,
    bool? IsAttackSkill,
    string? SkillName,
    double Speed,
    string SpeedKind,
    double SpeedBase,
    double SpeedIncreasePercent,
    double SpeedExtraFactor,
    double GenericIncreasePercent,
    double CritChancePercent,
    double CritDamagePercent,
    double CritExpectation,
    double TotalDps,
    IReadOnlyList<DpsElementResult> Elements,
    IReadOnlyList<StatAffixContribution> SpeedContributions,
    IReadOnlyList<StatAffixContribution> GenericContributions,
    IReadOnlyList<StatAffixContribution> CritContributions,
    IReadOnlyList<StatAffixContribution> ExtraContributions,
    IReadOnlyList<StatAffixContribution> PenetrationContributions,
    string FormulaHint,
    string EmptyHint,
    SkillShotProfile? Shot = null,
    FrostbiteSnapshot? Frostbite = null,
    ParalysisSnapshot? Paralysis = null,
    SkillLevelSnapshot? SkillLevel = null,
    PhantomSnapshot? Phantom = null,
    TorchlightBuild.Core.Heroes.SpacetimeIllusionResult? Illusion = null,
    TorchlightBuild.Core.Heroes.SelenaTideResult? Tide = null)
{
    /// <summary>是否已选择技能（未选择技能时秒伤行显示 "--"）。</summary>
    public bool HasValue => HasSkill;

    /// <summary>
    /// 每次击中伤害：基础点伤 × 全部每击适配倍率（普通增伤、额外乘区、承伤系数、暴击期望、技能等级、幻影、冰结 / 麻痹、
    /// 霰弹有效命中倍率、连续攻击伤害递增等），不含每秒频率与恶化秒伤。与 <see cref="FrequencyPerSecond"/> 相乘即 <see cref="TotalDps"/>。
    /// </summary>
    public double HitDamage { get; init; }

    /// <summary>
    /// 每秒频率（次/秒）：攻击 / 施法速度（或迸发频率）；连续攻击不提供频率倍率，其 +20% 攻速作为普通提高计入「每秒攻击速度」行。
    /// </summary>
    public double FrequencyPerSecond { get; init; }

    /// <summary>各元素基础点伤合计（未乘元素专项增伤）。</summary>
    public double BaseFlatTotal => Elements.Sum(e => e.BaseFlat);

    /// <summary>各元素含元素专项增伤的等效基础点伤合计。</summary>
    public double BaseFlatWithElementBonusTotal => Elements.Sum(e => e.BaseFlatWithElementBonus);
}

/// <summary>
/// 「核心 · 秒伤」计算器（纯函数，可在后台线程执行）：
/// 秒伤 = Σ 各元素 [ 基础点伤（含元素专项普通增伤）× 速度 ×（1 + 普通增伤% ÷ 100）× 额外乘区 × 承伤系数 × 暴击期望 ]。
/// 输入全部来自同一次计算的其他结果（基础点伤、词缀关联行、对怪减伤）与不可变词缀列表，不访问 BuildState。
/// </summary>
public static class DpsCalculator
{
    /// <summary>技能描述的弹射次数（如闪电链「闪电链可以弹射 2 次」），供崇高同目标衰减折算多次命中倍率。</summary>
    private static readonly Regex NobleChainBounceRegex = new(
        @"弹射次数\s*(?<n>\d+)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private const string FormulaBase =
        "公式：每秒击中伤害 = 每次击中伤害 × 每秒频率；每次击中伤害 = Σ 各元素 [ 基础点伤 ×（1 + 普通增伤% ÷ 100）× 额外乘区 × 承伤系数 × 暴击期望 × 霰弹有效命中倍率 ]。"
        + "基础点伤 = 各元素基础点伤（已含技能面板伤害倍率、武器 / 面板基础点伤 + 附加点伤与一次输出伤害转化；元素专项普通增伤与通用、技能及辅助普通增伤加算）。"
        + "每秒频率 = 速度（攻击速度 / 施法速度 / 迸发频率）；连续攻击不提供频率倍率，其综合倍率（平均每轮攻击次数 × 平均计数伤害倍率）计入每次击中伤害，默认 +20% 攻击速度为普通提高计入「每秒攻击速度」行。"
        + "速度：攻击技能 = 每秒攻击速度（武器基础攻击速度 × 攻击速度提高% × 额外乘区）；法术技能 = 每秒施法速度（技能面板施法速度 × 施法速度提高% × 额外乘区）。"
        + " " + DualWieldAttackRules.AlternatingFormulaNote
        + " 武器要求：所选技能带「限定…」武器要求时，当前武器须符合（双持需两把都符合）；不符合时技能仍可触发，但没有可用的伤害触发机制，伤害归零。"
        + "普通增伤% = 元素及转化加成 + 辅助普通增伤 + 通用「伤害」普通% + 对应技能类型（攻击伤害 / 法术伤害）普通增伤合计；额外乘区 = 按技能类型与元素筛选后的「额外 …伤害」词缀（通用 + 对应技能类型 + 对应元素 + 标签类）× 双倍几率独立乘区（上限 100%）。"
        + "承伤系数：物理 = max(0, 1 − 穿透后物理护甲减伤% ÷ 100)；火 / 冰 / 电 / 腐 = max(0, (1 − 穿透后非物理护甲减伤% ÷ 100) × (1 − 穿透后该系抗性% ÷ 100))。"
        + "暴击期望 = 1 + 暴击率 ×（暴击伤害% ÷ 100 − 1）；攻击技能取攻击暴击率 / 攻击暴击伤害，法术技能取法术暴击率 / 法术暴击伤害。";

    /// <summary>
    /// 位移技能不计算每秒伤害（DPS）时的占位结果：<see cref="DpsResult.HasSkill"/> = false、秒伤 0；
    /// 由计算入口 <see cref="CalculatorComputation"/> 对带「位移」标签的所选技能调用（技能自带词缀仍计入属性行）。
    /// </summary>
    public static DpsResult NoDpsForMovement(Skill skill, string hint = "位移技能不计算每秒伤害（DPS）：位移技能仅用于移动，不参与 DPS 统计；技能自带词缀仍计入属性行。")
    {
        ArgumentNullException.ThrowIfNull(skill);
        return CreateEmptyResult(
            isAttackSkill: null,
            skillName: skill.Name,
            formulaHint: FormulaBase + " " + hint,
            emptyHint: "位移技能不计算每秒伤害（DPS）。");
    }

    /// <summary>
    /// 当前武器不符合所选技能的 <see cref="Skill.WeaponRestriction"/> 时的零伤害占位结果：
    /// 技能仍可触发（不从可选列表移除），但当前没有可用的伤害触发机制，因此每次击中伤害 / 每秒击中伤害 / 秒伤全部归零。
    /// </summary>
    public static DpsResult NoDpsForWeaponRestriction(Skill skill, string reason)
    {
        ArgumentNullException.ThrowIfNull(skill);
        string hint = reason + " 技能仍可触发，但当前没有可用的伤害触发机制，伤害归零。";
        return CreateEmptyResult(
            isAttackSkill: OutputRowVisibility.IsAttackSkill(skill),
            skillName: skill.Name,
            formulaHint: FormulaBase + " " + hint,
            emptyHint: hint);
    }

    private static DpsResult CreateEmptyResult(bool? isAttackSkill, string? skillName, string formulaHint, string emptyHint)
        => new(
            HasSkill: false,
            IsAttackSkill: isAttackSkill,
            SkillName: skillName,
            Speed: 0,
            SpeedKind: string.Empty,
            SpeedBase: 0,
            SpeedIncreasePercent: 0,
            SpeedExtraFactor: 1,
            GenericIncreasePercent: 0,
            CritChancePercent: 0,
            CritDamagePercent: GameConstants.DefaultCritDamagePercent,
            CritExpectation: 1,
            TotalDps: 0,
            Elements: Array.Empty<DpsElementResult>(),
            SpeedContributions: Array.Empty<StatAffixContribution>(),
            GenericContributions: Array.Empty<StatAffixContribution>(),
            CritContributions: Array.Empty<StatAffixContribution>(),
            ExtraContributions: Array.Empty<StatAffixContribution>(),
            PenetrationContributions: Array.Empty<StatAffixContribution>(),
            FormulaHint: formulaHint,
            EmptyHint: emptyHint);

    /// <summary>计算秒伤；未选择技能时返回 <see cref="DpsResult.HasSkill"/> = false、秒伤 0。</summary>
    public static DpsResult Calculate(
        BuildAffixList list,
        Skill? selectedSkill,
        int skillLevel,
        AttackWeaponSnapshot? weapon,
        BasicFlatDamageResult basicFlat,
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats,
        MonsterMitigationResult? monster,
        BlessingSnapshot? blessings = null,
        SkillShotProfile? shot = null,
        FrostbiteSnapshot? frostbite = null,
        HeroTraitEffects? traitEffects = null,
        ParalysisSnapshot? paralysis = null,
        SkillLevelSnapshot? skillLevels = null,
        PhantomSnapshot? phantoms = null,
        bool isNearEnemy = true,
        bool hasCurseSource = false,
        SupportDamageResult? supportDamage = null,
        CurseDamageTakenResult? curseTaken = null,
        double galeExtraFactor = 1.0,
        IReadOnlyList<StatAffixContribution>? galeContributions = null,
        bool isTangleSkill = false,
        int tangleAttachCount = 1,
        StatAffixContribution? tangleHarmonyContribution = null,
        double spellBurstTriggersPerSecond = 0,
        StatusDamageProfile? statuses = null,
        double aggravationExtraPercent = 0,
        bool isMonsterIgnited = false,
        double coreSpellExtraCastChance = 0,
        int enemyStatusCount = 0,
        TorchlightBuild.Core.Heroes.HeroTraitSnapshot? clock = null,
        FrostBoltConditions? frostBolt = null,
        bool hasFrostBarb = false,
        int excitementStacks = 0,
        MovementAffixEffects? movement = null,
        LayerStateSnapshot? layerStates = null,
        SpellSkillMode spellSkillMode = SpellSkillMode.Normal,
        double spellBurstCapStacks = 0,
        double spellBurstExtraFactor = 1.0,
        double skillModeNormalDamagePct = 0,
        string? skillModeNote = null,
        double multistrikeHitFactor = 1.0,
        double multistrikeFrequencyFactor = 1.0,
        SkillInnateAffixResult? skillInnate = null,
        TorchlightBuild.Core.Heroes.SpacetimeIllusionResult? illusion = null,
        TorchlightBuild.Core.Heroes.SelenaTideResult? tide = null)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(basicFlat);
        ArgumentNullException.ThrowIfNull(stats);

        const string formulaBase = FormulaBase;

        if (selectedSkill is null)
        {
            return CreateEmptyResult(
                isAttackSkill: null,
                skillName: null,
                formulaHint: formulaBase + " 当前未选择技能：请在上方「选择技能」中选择技能栏已配置的主动技能（基础点伤、速度与暴击均取决于所选技能）。",
                emptyHint: "未选择技能：秒伤需要所选主动技能提供基础点伤（技能面板 / 武器）、速度与暴击数据。");
        }

        double effectiveHit = shot?.EffectiveHitFactor ?? 1;
        bool isAttack = basicFlat.IsAttackSkill ?? OutputRowVisibility.IsAttackSkill(selectedSkill);

        // 技能模式「迸发」（2027-01-01）：速度改用配置页「每秒迸发触发次数」，施法速度不再计入；
        // 层数 × 迸发专有增伤乘区在元素额外乘区中计入（不再叠加旧的迸发理论收益）。
        bool spellBurstMode = spellSkillMode == SpellSkillMode.Burst && SkillModeRules.IsSpellSkill(selectedSkill);

        // 速度：攻击技能取「每秒攻击速度」行（武器基础攻速），法术技能取「每秒施法速度」行（技能面板施法速度）；
        // 法术迸发模式改用配置项每秒迸发触发次数。
        StatAffixResult speedRow = stats[isAttack ? CalcAffixStatRow.AttackSpeed : CalcAffixStatRow.CastsPerSecond];
        double speed;
        double speedBase;
        double speedPct;
        double speedExtra;
        if (spellBurstMode)
        {
            speed = Math.Max(0, spellBurstTriggersPerSecond);
            speedBase = speed;
            speedPct = 0;
            speedExtra = 1.0;
        }
        else
        {
            speed = Math.Max(0, speedRow.ResultValue) * (statuses?.SpeedFactor ?? 1.0);
            speedBase = double.TryParse(speedRow.BaseValueText, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsedBase) ? parsedBase : 0;
            speedPct = speedRow.PercentTotal;
            speedExtra = speedRow.ExtraFactor;
        }

        // 普通增伤% = 元素及转化加成 + 辅助普通增伤 + 通用「伤害」普通%（伤害加成行）+ 技能类型普通增伤合计（攻击伤害 / 法术伤害行的普通增伤合计）
        // + 按所选技能标签匹配的普通标签伤害（如投射物技能的普通「投射物伤害」）
        StatAffixResult genericRow = stats[CalcAffixStatRow.DamageBonus];
        StatAffixResult typeRow = stats[isAttack ? CalcAffixStatRow.AttackDamage : CalcAffixStatRow.SpellDamage];
        List<StatAffixContribution> taggedNormalContribs = AffixStatCalculator.CollectTaggedNormalDamageContributions(
            list, selectedSkill, isNearEnemy, hasCurseSource, isTangleSkill);
        double taggedNormalSum = taggedNormalContribs.Sum(c => c.TotalValue);
        double genericPct = genericRow.ResultValue + typeRow.FlatTotal + taggedNormalSum + Math.Max(0, skillModeNormalDamagePct);
        var genericContribs = new List<StatAffixContribution>();
        genericContribs.AddRange(genericRow.Contributions.Where(c => c.Kind == StatAffixContributionKind.Percent));
        genericContribs.AddRange(typeRow.Contributions.Where(c => c.Kind == StatAffixContributionKind.Percent));
        genericContribs.AddRange(taggedNormalContribs);
        if (skillModeNormalDamagePct > 0)
        {
            genericContribs.Add(new StatAffixContribution(
                "汇总", "技能模式", "技能模式", "破击蓄能增益", $"+{FormatNum(skillModeNormalDamagePct)}%",
                "破击模式增伤",
                $"破击模式（消耗破击蓄能、满层满覆盖）：该技能 +{FormatNum(skillModeNormalDamagePct)}% 伤害（普通增伤池加算）",
                StatAffixContributionKind.Percent, skillModeNormalDamagePct, 1, "技能模式"));
        }

        // 「对于投射物速度的加成的 N% 同样作用于投射物伤害」（2027-01-01）：取值口径与核心天赋「狂风」一致
        // （角色本身普通投射物速度提高，含「技能范围 → 投射物速度」转换），但加的是普通伤害（计入普通增伤池，不是额外乘区）。
        if (selectedSkill.HasTag("投射物"))
        {
            double projToDamageRatio = LegendaryAffixResolver.ResolveProjectileSpeedToDamageRatio(list);
            if (projToDamageRatio > 0)
            {
                double skillRangeNormalPct = stats.TryGetValue(CalcAffixStatRow.SkillRange, out StatAffixResult? rangeRowForConvert)
                    ? rangeRowForConvert.PercentTotal
                    : 0;
                double baseSpeedPct = AffixStatCalculator.CalculateGaleProjectileSpeedPercent(list, blessings, traitEffects, skillRangeNormalPct);
                double convertedNormalPct = baseSpeedPct * projToDamageRatio / 100.0;
                if (Math.Abs(convertedNormalPct) > 1e-9)
                {
                    genericPct += convertedNormalPct;
                    genericContribs.Add(new StatAffixContribution(
                        "汇总", "投射物速度转普通伤害", "词缀转换", "投射物速度", $"{projToDamageRatio:0.##}%",
                        "投射物速度转普通伤害",
                        $"角色普通投射物速度提高 {baseSpeedPct.ToString("0.##", CultureInfo.InvariantCulture)}% × {projToDamageRatio.ToString("0.##", CultureInfo.InvariantCulture)}% = +{convertedNormalPct.ToString("0.##", CultureInfo.InvariantCulture)}% 普通伤害",
                        StatAffixContributionKind.Percent, convertedNormalPct, 1, CustomLabel: "投射物速度转普通伤害"));
                }
            }
        }

        // 暴击：攻击技能取攻击暴击率 / 攻击暴击伤害；法术技能取法术暴击率 / 法术暴击伤害
        StatAffixResult critChanceRow = stats[isAttack ? CalcAffixStatRow.AttackCritChance : CalcAffixStatRow.SpellCritChance];
        StatAffixResult critDamageRow = stats[isAttack ? CalcAffixStatRow.AttackCritDamage : CalcAffixStatRow.SpellCritDamage];
        double critChance = Math.Clamp(critChanceRow.ResultValue, 0, 100);
        if (statuses is { CritValuePercent: > 0 })
        {
            double baseCritValue = double.TryParse(critChanceRow.BaseValueText, NumberStyles.Float, CultureInfo.InvariantCulture, out double bc)
                ? bc
                : isAttack ? 0 : GameConstants.DefaultBaseCritValue;
            double finalCritValueWithStatus = Math.Max(0,
                (baseCritValue + critChanceRow.FlatTotal)
                * (1 + (critChanceRow.PercentTotal + statuses.CritValuePercent) / 100.0)
                * critChanceRow.ExtraFactor);
            double baseChanceWithStatus = Math.Clamp(finalCritValueWithStatus / 100.0, 0, 100);
            critChance = basicFlat.Luck is { CritLucky: true }
                ? DamageLuckResolver.ApplyCritLuckyPercent(baseChanceWithStatus)
                : baseChanceWithStatus;
        }

        double critDamage = critDamageRow.ResultValue;
        double critExpectation = 1 + (critChance / 100.0) * Math.Max(0, critDamage / 100.0 - 1);

        // 额外乘区：按技能类型与元素筛选（含双倍几率、祝福通用额外伤害与英雄特性贡献）
        AffixStatCalculator.ExtraDamageFilterResult extra = AffixStatCalculator.ComputeExtraDamageByElement(
            list, selectedSkill, blessings, traitEffects, isTangleSkill, spellBurstTriggersPerSecond,
            isNearEnemy, frostbite is { IsActive: true, Value: >= GameConstants.FreezeThresholdFrostbiteValue }, excitementStacks);

        // 技能等级额外增伤：实际等级超过 20 级时按 21~30 级每级 ×1.10、31 级及以上每级 ×1.08 叠乘（该技能与其召唤物同享）
        // 主属性点转化为额外伤害：技能标签包含力量 / 敏捷 / 智慧时，对应属性行最终值每点提供 +0.5% 额外伤害（独立乘入额外乘区）
        double attrStrength = stats.TryGetValue(CalcAffixStatRow.Strength, out StatAffixResult? strStat) ? Math.Max(0, strStat.ResultValue) : 0;
        double attrDexterity = stats.TryGetValue(CalcAffixStatRow.Dexterity, out StatAffixResult? dexStat) ? Math.Max(0, dexStat.ResultValue) : 0;
        double attrIntelligence = stats.TryGetValue(CalcAffixStatRow.Intelligence, out StatAffixResult? intStat) ? Math.Max(0, intStat.ResultValue) : 0;
        double mainAttrPoints = 0;
        var mainAttrParts = new List<string>();
        if (selectedSkill.HasTag("力量") && attrStrength > 0)
        {
            mainAttrPoints += attrStrength;
            mainAttrParts.Add($"力量 {FormatNum(attrStrength)}");
        }

        if (selectedSkill.HasTag("敏捷") && attrDexterity > 0)
        {
            mainAttrPoints += attrDexterity;
            mainAttrParts.Add($"敏捷 {FormatNum(attrDexterity)}");
        }

        if (selectedSkill.HasTag("智慧") && attrIntelligence > 0)
        {
            mainAttrPoints += attrIntelligence;
            mainAttrParts.Add($"智慧 {FormatNum(attrIntelligence)}");
        }

        double attributeExtraFactor = 1.0 + GameConstants.DamageBonusPerAttributePoint * mainAttrPoints;
        double attributeExtraPercent = (attributeExtraFactor - 1.0) * 100.0;
        var attributeContrib = attributeExtraFactor > 1.0
            ? new StatAffixContribution(
                "汇总", "主属性点转化", "属性", "额外伤害", string.Empty, "主属性额外伤害",
                $"技能主属性（{string.Join(" + ", mainAttrParts)}）合计 {FormatNum(mainAttrPoints)} 点 × 0.5%",
                StatAffixContributionKind.Extra, attributeExtraPercent, 1, "主属性额外")
            : null;

        double skillLevelFactor = skillLevels?.ExtraDamageFactor ?? 1.0;
        // 技能自带「该技能额外 +N% 伤害」（2027-01-01）：每条独立乘区、作用于全部元素。额外伤害加成行已由
        // AffixStatCalculator 的合成贡献并入同一数值（仅展示与持续伤害读取），直击伤害在此逐元素乘入，避免与 ComputeExtraDamageByElement 重复。
        double innateExtraFactor = skillInnate is { HasAnyEffect: true } innateForExtra
            ? innateForExtra.Factor(SkillInnateEffect.ExtraDamage)
            : 1.0;
        IReadOnlyList<StatAffixContribution> innateExtraContribs = skillInnate is { HasAnyEffect: true } innateExtraSource
            ? innateExtraSource.ContributionsOf(SkillInnateEffect.ExtraDamage)
            : Array.Empty<StatAffixContribution>();
        // 影袭 · 幻影：本体 1 次 + 幻影部分（同目标第 1 个 100%、其余 ×0.30，幻影伤害额外乘区）；对全部元素生效。
        // 凋零刺击满层增益仅作用于该技能的腐蚀元素。
        double phantomFactor = phantoms?.SingleTargetFactor ?? 1.0;

        // 纠缠附身数量：仅纠缠技能生效，按敌人最大附身数量乘算伤害（默认 1，核心天赋「奇幻莫测」后 2 → 翻倍）
        double tangleAttachFactor = isTangleSkill ? Math.Max(1, tangleAttachCount) : 1.0;
        FrostBoltResult? bolt = null;
        if (selectedSkill.Id == HomingFrostBolt.Id)
        {
            double Value(CalcAffixStatRow row) => stats.TryGetValue(row, out var stat) ? stat.ResultValue : 0;
            double count = shot?.ProjectileCount ?? Math.Max(1, Value(CalcAffixStatRow.ProjectileCount));
            bolt = HomingFrostBolt.Calculate(clock, frostBolt ?? new(), speed, speedBase, count,
                shot?.UsesAllProjectiles == true ? count : 1, (int)tangleAttachFactor, critChance / 100,
                Value(CalcAffixStatRow.CooldownRecoverySpeed), Value(CalcAffixStatRow.SkillEffectDuration),
                Value(CalcAffixStatRow.ProjectilePenetration), Value(CalcAffixStatRow.ProjectileBounce), hasFrostBarb);
            if (frostbite is { IsActive: true } && bolt.FrostBonus > 0)
                frostbite = FrostbiteSnapshot.Build(true, frostbite.Value, frostbite.EffectPercent + bolt.FrostBonus);
        }
        StatAffixContribution? tangleAttachContrib = tangleAttachFactor > 1.0
            ? new StatAffixContribution(
                SourceTab: "汇总", ItemTitle: "纠缠附身数量", SourceBadge: "纠缠",
                SlotLabel: "敌人最大附身数量", TierBadge: $"{tangleAttachCount} 个",
                AffixName: "纠缠附身数量",
                Text: $"纠缠技能伤害 × 敌人最大附身数量 {tangleAttachCount} = ×{FormatNum(tangleAttachFactor)}",
                Kind: StatAffixContributionKind.Extra, Value: (tangleAttachFactor - 1.0) * 100.0, Multiplier: 1,
                CustomLabel: "纠缠附身数量")
            : null;

        // 纠缠同调：拥有「纠缠同调」时按 (纠缠数量上限 − 可附身纠缠数量) × 40% 提供独立额外伤害乘区
        double harmonyFactor = tangleHarmonyContribution is { TotalValue: > 0 }
            ? Math.Max(0, 1 + tangleHarmonyContribution.TotalValue / 100.0)
            : 1.0;

        bool hasPerAilmentHitDamageAffix = false;
        if (list is not null)
        {
            foreach (BuildAffixGroup group in list.Groups)
            {
                foreach (BuildAffixLine line in group.Lines)
                {
                    if (line.IsEmpty) continue;
                    if (line.EffectiveCalculationText.Contains("造成伤害时", StringComparison.Ordinal)
                        && !line.EffectiveCalculationText.Contains("召唤物造成伤害时", StringComparison.Ordinal)
                        && line.EffectiveCalculationText.Contains("敌人每有一种异常状态", StringComparison.Ordinal)
                        && line.EffectiveCalculationText.Contains("击中伤害", StringComparison.Ordinal))
                    {
                        hasPerAilmentHitDamageAffix = true;
                        break;
                    }
                }
                if (hasPerAilmentHitDamageAffix) break;
            }
        }

        // 法术迸发模式额外乘区 = 法术迸发层数上限 × 迸发专有增伤乘区（层数或专有增伤为 0 时伤害为 0）。
        double burstElementFactor = spellBurstMode
            ? Math.Max(0, spellBurstCapStacks) * Math.Max(0, spellBurstExtraFactor)
            : 1.0;
        StatAffixContribution? burstElementContrib = spellBurstMode
            ? new StatAffixContribution(
                "汇总", "法术迸发", "迸发模式", "层数 × 专有乘区",
                $"{FormatNum(spellBurstCapStacks)} 层 × {FormatNum(spellBurstExtraFactor)}",
                "法术迸发",
                $"迸发模式：法术迸发层数上限 {FormatNum(spellBurstCapStacks)} 层 ×（1 + 迸发专有增伤）= ×{FormatNum(burstElementFactor)}；速度改用每秒迸发触发次数 {FormatNum(spellBurstTriggersPerSecond)} 次/秒（施法速度不计入）",
                StatAffixContributionKind.Extra, Math.Max(0, (burstElementFactor - 1.0) * 100.0), 1, "法术迸发")
            : null;

        var elements = new List<DpsElementResult>(BasicFlatElements.Count);
        GemmaTraitEffects? gemma = traitEffects?.Gemma;
        OracleTraitEffects? oracle = traitEffects?.Oracle;
        LayerStateSnapshot layerStatesEffective = layerStates ?? LayerStateSnapshot.None;
        double sovereigntyChannelFactor = layerStatesEffective.SovereigntyChannelDamageFactor(LayerStateSnapshot.IsChanneledSkill(selectedSkill));
        double cageColdFactor = layerStatesEffective.CageColdExtraFactor;
        for (int i = 0; i < basicFlat.Elements.Count; i++)
        {
            BasicFlatElementResult el = basicFlat.Elements[i];
            if (!el.HasValue)
            {
                continue;
            }

            double supportExtra = supportDamage is not null && i < supportDamage.ElementExtraFactors.Length
                ? supportDamage.ElementExtraFactors[i]
                : 1.0;
            double supportNormalPct = supportDamage is not null && i < supportDamage.ElementNormalPercents.Length
                ? supportDamage.ElementNormalPercents[i]
                : 0.0;
            double statusExtra = statuses is not null && i < statuses.ElementExtraFactors.Count ? statuses.ElementExtraFactors[i] : 1.0;
            double statusTaken = statuses is not null && i < statuses.ElementTakenFactors.Count ? statuses.ElementTakenFactors[i] : 1.0;
            // 新状态（2027-01-01）：王权「每层额外 +1% 引导技能伤害」（仅引导技能）与樊笼「每层额外 +14% 冰冷伤害」（叠乘，冰冷元素）。
            double layerElementExtra = sovereigntyChannelFactor * (i == BasicFlatElements.Cold ? cageColdFactor : 1.0);
            double gemmaElementExtraFactor = gemma is not null ? gemma.PlayerElementExtraFactor(i) : 1.0;
            double oracleElementExtraFactor = oracle is not null ? oracle.ElementExtraFactor(i) : 1.0;
            double extraFactor = (i < extra.Factors.Count ? extra.Factors[i] : 1.0) * supportExtra * galeExtraFactor * harmonyFactor * attributeExtraFactor * statusExtra * (bolt?.Factor ?? 1) * (movement?.AimDamageFactor ?? 1.0) * layerElementExtra * burstElementFactor * innateExtraFactor * gemmaElementExtraFactor * oracleElementExtraFactor;
            if (i == BasicFlatElements.Fire && isMonsterIgnited && aggravationExtraPercent > 0
                && CoreTalentRules.HasCoreTalent(list, "真实之焰"))
            {
                // 核心天赋「真实之焰」：敌人被点燃时，加剧对其持续伤害额外加成的 65% 同样作用于击中火焰伤害。
                extraFactor *= 1 + aggravationExtraPercent * 0.65 / 100.0;
            }
            if (CoreTalentRules.HasCoreTalent(list, "近在眉睫"))
            {
                // 核心天赋「近在眉睫」：按满 5 层估算，敌人受到的来自你的伤害额外 +30%。
                extraFactor *= 1.30;
            }
            if (coreSpellExtraCastChance > 0)
            {
                extraFactor *= 1 + Math.Min(100, coreSpellExtraCastChance) / 100.0;
            }
            if (enemyStatusCount > 0 && hasPerAilmentHitDamageAffix)
            {
                extraFactor *= 1 + 15.0 * enemyStatusCount / 100.0;
            }
            // 诅咒 / 等级型诅咒承伤：按诅咒文本的伤害类型分元素生效（物理 / 火焰 / 冰冷 / 闪电 / 腐蚀 / 通用 / 击中）；
            // 「受到的持续伤害」类诅咒（如苦痛纠缠）只作用于持续秒伤，不计入直击。
            double curseElementTaken = i switch
            {
                BasicFlatElements.Physical => curseTaken?.PhysicalTakenFactor ?? 1.0,
                BasicFlatElements.Fire => curseTaken?.FireTakenFactor ?? 1.0,
                BasicFlatElements.Cold => curseTaken?.ColdTakenFactor ?? 1.0,
                BasicFlatElements.Lightning => curseTaken?.LightningTakenFactor ?? 1.0,
                BasicFlatElements.Erosion => curseTaken?.ErosionTakenFactor ?? 1.0,
                _ => 1.0,
            };
            double curseHitTaken = curseTaken?.HitTakenFactor ?? 1.0;
            // 冰焰特性：敌人额外受到伤害（炼狱 / 裙下之臣通用、裙下之臣 / 极乐狂宴火焰、霜染舞步冰冷）+ 寒夜凝冰（冰结值超过 120 的部分）。
            double gemmaGeneralTaken = gemma is not null ? 1 + gemma.EnemyGeneralTakenPercent / 100.0 : 1.0;
            double gemmaElementTaken = gemma is not null && i < gemma.EnemyElementTakenPercent.Length
                ? 1 + gemma.EnemyElementTakenPercent[i] / 100.0 : 1.0;
            double condensedFrostTaken = 1.0;
            if (gemma is { HasCondensedFrost: true } && i == BasicFlatElements.Cold && frostbite is { IsActive: true })
            {
                double over = Math.Max(0, frostbite.Value - GemmaTraitCalculator.CondensedFrostThreshold);
                double effect = 1 + gemma.CondensedFrostEffectPercent / 100.0;
                double condensedPercent = Math.Min(GemmaTraitCalculator.CondensedFrostCapPercent * effect, over * GemmaTraitCalculator.CondensedFrostPercentPerPoint * effect);
                condensedFrostTaken = 1 + condensedPercent / 100.0;
            }
            // 神谕者·渎神：亵渎 / 弃子 / 亵渎已极 使敌人额外受到腐蚀伤害（仅腐蚀元素）。
            double oracleErosionTaken = oracle is not null && i == BasicFlatElements.Erosion
                ? Math.Max(0, 1 + oracle.EnemyErosionTakenPercent / 100.0) : 1.0;
            double tideEnemyTaken = tide is { IsActive: true } ? Math.Max(0, 1 + tide.EnemyTakenPercent / 100.0) : 1.0;
            double takenFactor = (monster is not null && i < monster.DamageTakenFactors.Count
                ? Math.Max(0, monster.DamageTakenFactors[i])
                : 1.0) * (curseTaken?.TakenFactor ?? 1.0) * curseElementTaken * statusTaken * curseHitTaken * gemmaGeneralTaken * gemmaElementTaken * condensedFrostTaken * oracleErosionTaken * tideEnemyTaken;
            double baseWithElementBonus = Math.Max(0, el.BonusAppliedReferenceValue);
            double frostbiteFactor = el.Index == BasicFlatElements.Cold && frostbite is { IsActive: true }
                ? frostbite.Factor
                : 1.0;
            double paralysisFactor = el.Index == BasicFlatElements.Lightning && paralysis is { IsActive: true }
                ? paralysis.Factor
                : 1.0;
            double selfBuffFactor = el.Index == BasicFlatElements.Erosion && phantoms is { HasSelfBuff: true }
                ? phantoms.SelfBuffCorrosionFactor
                : 1.0;
            // 转化后的参考点伤已含各来源元素加成；通用增伤只乘未加成点伤，避免交叉乘项。
            double normalFlat = Math.Max(0, baseWithElementBonus + el.FinalValue * (genericPct + supportNormalPct) / 100.0);
            // 每次击中伤害（单元素）= 基础点伤 × 全部每击适配倍率（不含每秒频率、不含恶化秒伤）；霰弹有效命中倍率属每击倍率。
            double spellIllusionFactor = !isAttack && illusion is { IsActive: true } ? illusion.SpellDamageExtraFactor : 1.0;
            double tidePlayerFactor = tide is { IsActive: true } ? Math.Max(0, 1 + (tide.PlayerExtraDamagePercent + (selectedSkill.HasTag("地面") ? tide.GroundSkillDamageExtraPercent : 0)) / 100.0) : 1.0;
            double perHitSingle = normalFlat * extraFactor * takenFactor * frostbiteFactor * paralysisFactor * critExpectation * skillLevelFactor * phantomFactor * selfBuffFactor * tangleAttachFactor * spellIllusionFactor * tidePlayerFactor;
            if (double.IsNaN(perHitSingle) || double.IsInfinity(perHitSingle) || perHitSingle < 0)
            {
                perHitSingle = 0;
            }

            double hitSingle = perHitSingle * effectiveHit;
            // 每秒（单元素）= 每次击中 × 速度（未计连续攻击；连续攻击在下方汇总时按每击倍率 × 频率倍率拆入）
            double dpsSingle = perHitSingle * speed;
            double dps = dpsSingle * effectiveHit;
            var elementExtraList = new List<StatAffixContribution>(i < extra.ElementContributions.Count
                ? extra.ElementContributions[i]
                : Array.Empty<StatAffixContribution>());
            if (supportDamage is not null)
            {
                if (i < supportDamage.ElementExtraContributions.Count)
                {
                    elementExtraList.AddRange(supportDamage.ElementExtraContributions[i]);
                }
                if (i < supportDamage.ElementNormalContributions.Count)
                {
                    elementExtraList.AddRange(supportDamage.ElementNormalContributions[i]);
                }
            }
            if (Math.Abs(galeExtraFactor - 1.0) > 1e-9 && galeContributions is { Count: > 0 })
            {
                elementExtraList.AddRange(galeContributions);
            }
            if (movement is { DamageContributions.Count: > 0 })
            {
                elementExtraList.AddRange(movement.DamageContributions);
            }
            if (attributeContrib is not null)
            {
                elementExtraList.Add(attributeContrib);
            }
            if (bolt is not null)
                elementExtraList.Add(new StatAffixContribution(
                    SourceTab: "技能", ItemTitle: "追迹冰矢", SourceBadge: "冰矢",
                    SlotLabel: "往程与召还", TierBadge: "估算", AffixName: "追迹冰矢",
                    Text: bolt.Detail, Kind: StatAffixContributionKind.Extra,
                    Value: (bolt.Factor - 1) * 100, Multiplier: 1, CustomLabel: "追迹冰矢"));
            if (tangleAttachContrib is not null)
            {
                elementExtraList.Add(tangleAttachContrib);
            }
            if (tangleHarmonyContribution is not null)
            {
                elementExtraList.Add(tangleHarmonyContribution);
            }

            if (burstElementContrib is not null)
            {
                elementExtraList.Add(burstElementContrib);
            }

            // 技能自带「该技能额外 +N% 伤害」：作为本技能全部元素的额外乘区来源列出。
            if (innateExtraContribs.Count > 0)
            {
                elementExtraList.AddRange(innateExtraContribs);
            }

            // 冰焰特性：本元素额外伤害贡献 + 敌人额外受到伤害说明。
            if (gemma is not null)
            {
                if (i < gemma.PlayerElementExtra.Length) elementExtraList.AddRange(gemma.PlayerElementExtra[i]);
                foreach (StatAffixContribution c in gemma.EnemyTakenContributions)
                {
                    if (i == BasicFlatElements.Fire && c.CustomLabel == "炽热诅咒") elementExtraList.Add(c);
                    else if (i == BasicFlatElements.Cold && c.CustomLabel == "霜染舞步承伤") elementExtraList.Add(c);
                    else if (c.CustomLabel is "炼狱承伤" or "裙下之臣承伤") elementExtraList.Add(c);
                }
            }

            // 神谕者特性：本元素额外伤害贡献（渎神腐蚀增伤）+ 亵渎 / 弃子 / 亵渎已极 腐蚀承伤说明。
            if (oracle is not null)
            {
                if (i < oracle.ElementExtra.Length) elementExtraList.AddRange(oracle.ElementExtra[i]);
                if (i == BasicFlatElements.Erosion) elementExtraList.AddRange(oracle.EnemyTakenContributions);
            }

            IReadOnlyList<StatAffixContribution> elementExtras = elementExtraList;
            elements.Add(new DpsElementResult(
                el.Index,
                el.Name,
                el.AccentHex,
                el.FinalValue,
                baseWithElementBonus,
                el.ElementIncreasePercent,
                extraFactor,
                takenFactor,
                dps,
                elementExtras,
                dpsSingle,
                frostbiteFactor,
                paralysisFactor,
                phantomFactor,
                selfBuffFactor,
                hitSingle) { NormalFactor = el.FinalValue > 0 ? normalFlat / el.FinalValue : 1 });
        }

        // 每次击中伤害合计 = Σ 各元素每次击中 × 连续攻击每击倍率（平均每轮攻击次数 × 平均计数伤害倍率）× 技能自带重复命中次数。
        // 每秒击中伤害 = 每次击中伤害 × 每秒频率（速度；连续攻击 +20% 攻击速度以普通提高计入「每秒攻击速度」行，不提供频率倍率）。
        // 第七批（2027-01-01）：电火花「投射物每 0.25 秒打击一次 / 投射物持续 1.5 秒」等重复命中技能，
        // 按 floor(持续 ÷ 间隔) 折算的命中次数（SkillInnateEffect.RepeatingHitCount）乘入每次施放伤害。
        double innateRepeatHits = skillInnate is { HasAnyEffect: true } repeatInnate
            ? repeatInnate.Sum(SkillInnateEffect.RepeatingHitCount)
            : 0;
        double repeatHitFactor = innateRepeatHits >= 1 ? innateRepeatHits : 1.0;
        // 第八批：重复命中的来源既可能是「持续 ÷ 打击间隔」（电火花类），也可能是技能描述直接写明的打击次数（双刃斩两次）。
        bool repeatFromStrikeCount = skillInnate is { HasAnyEffect: true } repeatSourceInnate
            && repeatSourceInnate.Entries.Any(e => e.Effect == SkillInnateEffect.RepeatingHitCount
                && e.Contribution.AffixName == "重复打击");
        string repeatHitSourceNote = repeatFromStrikeCount
            ? "技能描述打击次数"
            : "持续 ÷ 打击间隔";
        double hitDamageTotal = elements.Sum(e => e.HitDamage) * multistrikeHitFactor * repeatHitFactor;
        // 崇高辅助「被辅助技能释放的多条闪电链会以同一个敌人为目标…霰弹效应衰减系数为 N%」（闪电链：合流）：
        // 弹射全部命中同一目标，每次施放命中倍率 = 1 + 弹射次数 ×（1 − 衰减%），乘入每次施放伤害（投射物技能由霰弹快照折算，不重复乘算）。
        double nobleChainHitFactor = 1.0;
        int nobleChainBounces = 0;
        if (supportDamage?.NobleMechanics is { Count: > 0 } nobleChainMechanics && !selectedSkill.HasTag("投射物"))
        {
            foreach (NobleMechanicEffect mech in nobleChainMechanics)
            {
                if (!string.Equals(mech.Kind, "霰弹衰减", StringComparison.Ordinal) || mech.Value <= 0) continue;
                if (!mech.Text.Contains("以同一个敌人为目标", StringComparison.Ordinal)) continue;
                Match bounceMatch = NobleChainBounceRegex.Match(selectedSkill.TextAt(Math.Max(1, skillLevel)));
                if (!bounceMatch.Success) continue;
                int bounces = int.Parse(bounceMatch.Groups["n"].Value, CultureInfo.InvariantCulture);
                double factor = 1 + bounces * Math.Clamp(1 - mech.Value / 100.0, 0, 1);
                if (factor > nobleChainHitFactor)
                {
                    nobleChainHitFactor = factor;
                    nobleChainBounces = bounces;
                }
            }
        }

        if (nobleChainHitFactor > 1.0) hitDamageTotal *= nobleChainHitFactor;
        double frequency = speed * multistrikeFrequencyFactor;
        // 崇高辅助「被辅助技能现在拥有 N 秒冷却时间」（燃烧射击：蹈火）：限制技能每秒释放频率上限
        double nobleCooldownOverride = supportDamage?.NobleMechanics?
            .Where(m => string.Equals(m.Kind, "冷却时间覆盖", StringComparison.Ordinal) && m.Value > 0)
            .Select(m => m.Value)
            .DefaultIfEmpty(0)
            .Max() ?? 0;
        if (nobleCooldownOverride > 0) frequency = Math.Min(frequency, 1.0 / nobleCooldownOverride);
        double playerFrequencyFactor = illusion is { IsActive: true } ? illusion.PlayerFrequencyFactor : 1.0;
        double illusionCasts = illusion?.EquivalentFrequency(frequency) ?? 0;
        double totalDps = hitDamageTotal * (playerFrequencyFactor * frequency + illusionCasts);

        // 额外乘区来源：只列适用于当前有基础点伤元素的「额外 …伤害」词缀（同一词缀作用于多个元素时只列一次）
        var presentExtras = new List<StatAffixContribution>();
        var seenExtras = new HashSet<StatAffixContribution>(ReferenceEqualityComparer.Instance);
        foreach (DpsElementResult e in elements)
        {
            foreach (StatAffixContribution c in e.ExtraContributions)
            {
                if (seenExtras.Add(c))
                {
                    presentExtras.Add(c);
                }
            }
        }

        if (statuses is { Contributions.Count: > 0 })
        {
            foreach (StatAffixContribution c in statuses.Contributions)
            {
                if (seenExtras.Add(c))
                {
                    presentExtras.Add(c);
                }
            }
        }

        // 穿透来源（护甲减伤穿透 + 四系抗性穿透）
        var penetration = new List<StatAffixContribution>();
        if (monster is not null)
        {
            penetration.AddRange(monster.ArmorPenetrationContributions);
            foreach (IReadOnlyList<StatAffixContribution> listPen in monster.ResistancePenetrationContributions)
            {
                penetration.AddRange(listPen);
            }
        }
        if (curseTaken is { HasCurseSource: true, Contributions.Count: > 0 })
        {
            penetration.AddRange(curseTaken.Contributions);
        }

        string kindText = isAttack ? "攻击技能" : "法术技能";
        string speedText = FormatNum(speed);
        string speedLabel = spellBurstMode ? "迸发频率（配置项每秒迸发触发次数）" : speedRow.Name;
        string critText = critChance <= 0
            ? "暴击率 0%（暴击期望 ×1）"
            : $"暴击率 {FormatNum(critChance)}% ×（暴击伤害 {FormatNum(critDamage)}% − 1）→ 暴击期望 ×{critExpectation.ToString("0.###", CultureInfo.InvariantCulture)}";
        string formulaHint = formulaBase
            + $" 当前：{selectedSkill.Name}（{kindText} · Lv.{Math.Max(1, skillLevel)}），{speedLabel} = {speedText} 次/秒"
            + (Math.Abs(multistrikeHitFactor - 1.0) > 1e-9 || Math.Abs(multistrikeFrequencyFactor - 1.0) > 1e-9
                ? $"，连续攻击：每击倍率 ×{FormatNum(multistrikeHitFactor)}、频率倍率 ×{FormatNum(multistrikeFrequencyFactor)} → 每秒频率 {FormatNum(frequency)} 次/秒（连续攻击 +20% 攻速已计入「每秒攻击速度」行）"
                : string.Empty)
            + $"，普通增伤 {FormatSigned(genericPct)}%，{critText}"
            + (spellBurstMode
                ? $"，法术迸发模式：额外乘区 × 法术迸发层数 {FormatNum(spellBurstCapStacks)} × 迸发专有增伤 {FormatNum(spellBurstExtraFactor)}（施法速度不再计入）"
                : string.Empty)
            + (string.IsNullOrEmpty(skillModeNote) ? string.Empty : $"，技能模式：{skillModeNote}")
            + (shot is { UsesAllProjectiles: true }
                ? $"，技能模式「所有投射物」：有效命中倍率 ×{FormatNum(effectiveHit)}（{FormatNum(shot.ProjectileCount)} 个投射物、衰减 {FormatNum(shot.DecayPercent)}%、后续每发 {FormatNum(shot.SubsequentDamageFactor * 100)}% 伤害）"
                : string.Empty)
            + (frostbite is { IsActive: true }
                ? $"，冰结增伤：冰结值 {FormatNum(frostbite.Value)} 点 ÷ 100 × 实际冰结效果 {FormatNum(frostbite.EffectPercent)}% = 额外 +{FormatNum(frostbite.ExtraDamagePercent)}% 受到冰冷伤害（仅冰霜元素 ×{FormatNum(frostbite.Factor)}）"
                : string.Empty)
            + (paralysis is { IsActive: true }
                ? $"，麻痹增伤：{paralysis.Stacks} 层 × 每层 {FormatNum(paralysis.PerStackPercent)}%（基础 {FormatNum(GameConstants.ParalysisExtraLightningDamagePercentPerStack)}% × 实际麻痹效果 {FormatNum(paralysis.EffectPercent)}%）= 额外 +{FormatNum(paralysis.ExtraDamagePercent)}% 受到闪电伤害（仅闪电元素 ×{FormatNum(paralysis.Factor)}）"
                : string.Empty)
            + (basicFlat.Luck is { HasAnyLucky: true } luck && basicFlat.Luck.CritLucky
                ? $"，伤害幸运：基础点伤按 roll 次数取高期望（{luck.DescribeRolls()}）；暴击幸运：暴击率 {FormatNum(critChance)}% 已按 1 − (1 − p)² 折算"
                : basicFlat.Luck is { HasAnyLucky: true } luckOnly
                    ? $"，伤害幸运：基础点伤按 roll 次数取高期望（{luckOnly.DescribeRolls()}）"
                    : basicFlat.Luck is { CritLucky: true }
                        ? $"，暴击幸运：暴击率 {FormatNum(critChance)}% 已按 1 − (1 − p)² 折算"
                        : string.Empty)
            + (skillLevels is { } sl && (sl.HasBonus || sl.HasExtraDamage)
                ? $"，技能等级：{sl.Describe()}"
                : string.Empty)
            + (phantoms is { IsPhantomSkill: true, HasAnyEffect: true } ph
                ? $"，影袭幻影：{ph.Describe()}"
                : string.Empty)
            + (illusion is { IsActive: true } il
                ? $"，{il.Detail}（等效频率 ×{FormatNum(il.EquivalentFrequency(frequency) / (frequency > 0 ? frequency : 1))}）"
                : string.Empty)
            + (tide is { IsActive: true } td ? $"，{td.Detail}" : string.Empty)
            + (Math.Abs(taggedNormalSum) > 1e-9
                ? $"，标签普通增伤（投射物伤害等）合计 {FormatSigned(taggedNormalSum)}% 已计入普通增伤"
                : string.Empty)
            + (supportDamage is not null && supportDamage.ElementExtraContributions.Any(l => l.Count > 0)
                ? $"，已计入当前主技能辅助额外增伤乘区（各辅助独立相乘，逐元素见来源明细）"
                : string.Empty)
            + (curseTaken is { HasCurseSource: true } ct
                ? $"，敌人已被诅咒（自带诅咒来源）：诅咒承伤额外乘区 {DescribeCurseTaken(ct)}"
                : string.Empty)
            + (Math.Abs(galeExtraFactor - 1.0) > 1e-9
                ? $"，狂风：角色本身普通投射物速度（含光环，不计额外投射速度与被辅助技能带来的速度）按 60% 转为投射物额外伤害乘区 ×{FormatNum(galeExtraFactor)}"
                : string.Empty)
            + (attributeContrib is not null
                ? $"，主属性额外伤害：技能主属性合计 {FormatNum(mainAttrPoints)} 点 × 0.5% = 额外 +{FormatNum(attributeExtraPercent)}%（独立乘区 ×{FormatNum(attributeExtraFactor)}）"
                : string.Empty)
            + (Math.Abs(innateExtraFactor - 1.0) > 1e-9
                ? $"，技能自带额外伤害：该技能额外 +N% 伤害合计 ×{FormatNum(innateExtraFactor)}（作用于全部元素）"
                : string.Empty)
            + (repeatHitFactor > 1.0 + 1e-9
                ? $"，技能自带重复命中：每次施放按命中 {FormatNum(repeatHitFactor)} 次计（{repeatHitSourceNote}），每次施放伤害 ×{FormatNum(repeatHitFactor)}"
                : string.Empty)
            + (nobleChainHitFactor > 1.0 + 1e-9
                ? $"，崇高辅助「多条闪电链以同一个敌人为目标」：弹射 {nobleChainBounces} 次全部命中同一敌人，每次施放伤害 ×{FormatNum(nobleChainHitFactor)}（首击 100%，后续每击按霰弹衰减系数折算）"
                : string.Empty)
            + (tangleAttachFactor > 1.0
                ? $"，纠缠附身数量：纠缠技能伤害按敌人最大附身数量 {tangleAttachCount} 乘算 ×{FormatNum(tangleAttachFactor)}"
                : string.Empty)
            + (harmonyFactor > 1.0 && tangleHarmonyContribution is not null
                ? $"，纠缠同调：{tangleHarmonyContribution.Text}（独立额外乘区 ×{FormatNum(harmonyFactor)}）"
                : string.Empty)
            + (statuses is not null && !string.IsNullOrEmpty(statuses.FormulaSummary)
                ? $"，编年史状态：{statuses.FormulaSummary}"
                : string.Empty)
            + (bolt is null ? "" : $"，{bolt.Detail}，往程 {FormatDps(totalDps * bolt.Outgoing / bolt.Factor)}，召还 {FormatDps(totalDps * bolt.Returning / bolt.Factor)}")
            + $"，每次击中伤害 = {FormatDps(hitDamageTotal)}，每秒击中伤害 = {FormatDps(totalDps)}。";

        return new DpsResult(
            HasSkill: true,
            IsAttackSkill: isAttack,
            SkillName: selectedSkill.Name,
            Speed: speed,
            SpeedKind: spellBurstMode ? "迸发频率" : isAttack ? "攻击速度" : "施法速度",
            SpeedBase: speedBase,
            SpeedIncreasePercent: speedPct,
            SpeedExtraFactor: speedExtra,
            GenericIncreasePercent: genericPct,
            CritChancePercent: critChance,
            CritDamagePercent: critDamage,
            CritExpectation: critExpectation,
            TotalDps: totalDps,
            Elements: elements,
            SpeedContributions: spellBurstMode
                ? new[]
                {
                    new StatAffixContribution(
                        "汇总", "法术迸发", "迸发模式", "每秒迸发触发次数", $"{FormatNum(spellBurstTriggersPerSecond)} 次/秒",
                        "法术迸发", $"迸发模式：速度改用配置项「每秒迸发触发次数」{FormatNum(spellBurstTriggersPerSecond)} 次/秒，施法速度不再计入",
                        StatAffixContributionKind.Percent, 0, 1, "迸发频率"),
                }
                : speedRow.Contributions,
            GenericContributions: genericContribs,
            CritContributions: critChanceRow.Contributions.Concat(critDamageRow.Contributions).ToList(),
            ExtraContributions: presentExtras,
            PenetrationContributions: penetration,
            FormulaHint: formulaHint,
            EmptyHint: isAttack && speed <= 0
                ? "当前攻击技能没有速度：请先在「装备」页为武器1（或武器2）装备一把武器（每秒攻击速度取武器固有「攻击速度」），或所选技能没有基础点伤。"
                : "当前所选技能没有基础点伤（如未装备武器且无附加点伤词缀），秒伤为 0。",
            Shot: shot,
            Frostbite: frostbite,
            Paralysis: paralysis,
            SkillLevel: skillLevels,
            Phantom: phantoms,
            Illusion: illusion,
            Tide: tide)
        {
            HitDamage = hitDamageTotal,
            FrequencyPerSecond = frequency,
        };
    }

    /// <summary>
    /// 秒伤数值的展示格式（计算页「秒伤」行、秒伤明细与逐元素 DPS 共用）：
    /// 小于 10 万（100,000）显示带千分位的整数（如 <c>12,345</c>）；
    /// 10 万及以上显示 <c>X.XX万</c>（如 <c>12.35万</c>）；1 亿及以上显示 <c>X.XX亿</c>（如 <c>1.23亿</c>）；
    /// 1 万亿（10<sup>12</sup>）及以上显示 <c>X.XX万亿</c>（如 <c>1.23万亿</c>）。万 / 亿 / 万亿均四舍五入保留两位小数，
    /// 且进位到 10000.00 时自动改用更大的单位（如 99,999,999 → <c>1.00亿</c>，999,999,999,999 → <c>1.00万亿</c>）。
    /// </summary>
    public static string FormatDps(double value)
    {
        if (double.IsNaN(value) || value <= 0)
        {
            return "0";
        }

        if (double.IsPositiveInfinity(value))
        {
            return "∞";
        }

        if (value >= 1e12)
        {
            return FormatUnit(value / 1e12, "万亿");
        }

        if (value >= 1e8)
        {
            double yi = value / 1e8;
            return Math.Round(yi, 2, MidpointRounding.AwayFromZero) >= 10000
                ? FormatUnit(value / 1e12, "万亿")
                : FormatUnit(yi, "亿");
        }

        if (value >= 1e5)
        {
            double wan = value / 1e4;
            return Math.Round(wan, 2, MidpointRounding.AwayFromZero) >= 10000
                ? FormatUnit(value / 1e8, "亿")
                : FormatUnit(wan, "万");
        }

        return value.ToString("N0", CultureInfo.InvariantCulture);
    }

    private static string FormatUnit(double value, string unit)
        => value.ToString("0.00", CultureInfo.InvariantCulture) + unit;

    /// <summary>诅咒承伤提示：列出当前生效的通用 / 击中 / 分元素承伤乘区。</summary>
    private static string DescribeCurseTaken(CurseDamageTakenResult ct)
    {
        var parts = new List<string>();
        void Add(string label, double factor)
        {
            if (Math.Abs(factor - 1.0) > 1e-9)
            {
                parts.Add($"{label} ×{FormatNum(factor)}");
            }
        }

        Add("通用", ct.TakenFactor);
        Add("击中", ct.HitTakenFactor);
        Add("物理", ct.PhysicalTakenFactor);
        Add("火焰", ct.FireTakenFactor);
        Add("冰冷", ct.ColdTakenFactor);
        Add("闪电", ct.LightningTakenFactor);
        Add("腐蚀", ct.ErosionTakenFactor);
        return parts.Count == 0 ? "无（当前诅咒无承伤效果）" : string.Join("、", parts);
    }

    private static string FormatNum(double value)
    {
        if (Math.Abs(value) < 1e-9) value = 0;
        return value.ToString("0.##", CultureInfo.InvariantCulture);
    }

    private static string FormatSigned(double value)
        => (value > 1e-9 ? "+" : string.Empty) + FormatNum(value);
}
