using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;

namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 英雄特性专属解析后的贡献快照（纯值，可跨线程传递）。
/// 当前实现「神谕者 希雅 · 众神之伟智」特性树（1100001 ~ 1100033）、
/// 「狂人·雷恩 · 怒火」与「药香师·赛琪 · 甘草前调」特性数值；
/// 特性文本不再进入通用词缀正则（由 <see cref="AffixStatCalculator.MaterializeSegments"/> 跳过「角色 · 特性」分组），
/// 而由 <see cref="HeroTraitEffectBuilder"/> 按节点与当前特性等级精确折算。
/// </summary>
public sealed class HeroTraitEffects
{
    private readonly Func<double, StatAffixContribution?>? _quadFactory;

    public HeroTraitEffects(
        BlessingCaps effectiveCaps,
        IReadOnlyList<StatAffixContribution> genericExtraDamage,
        IReadOnlyList<StatAffixContribution> extraDamageOnly,
        IReadOnlyList<StatAffixContribution> doubleChance,
        IReadOnlyList<StatAffixContribution> defenseValueExtra,
        IReadOnlyList<StatAffixContribution> skillRangePercent,
        IReadOnlyList<StatAffixContribution> skillEffectDurationPercent,
        IReadOnlyList<StatAffixContribution> divineGiftCooldownRecoveryExtra,
        Func<double, StatAffixContribution?>? quadFactory = null,
        bool grantsDamageLucky = false,
        string? damageLuckySource = null,
        bool grantsDamageSuperLucky = false,
        string? damageSuperLuckySource = null,
        IReadOnlyList<StatAffixContribution>? moveSpeedPercent = null,
        IReadOnlyList<StatAffixContribution>? attackCritChancePercent = null,
        IReadOnlyList<StatAffixContribution>? spellCritChancePercent = null,
        IReadOnlyList<StatAffixContribution>? damageReduction = null,
        IReadOnlyList<StatAffixContribution>? statusHitReduction = null,
        IReadOnlyList<StatAffixContribution>? attackSpeedPercent = null,
        IReadOnlyList<StatAffixContribution>? attackDamageExtra = null,
        IReadOnlyList<StatAffixContribution>? maxLifeExtra = null,
        IReadOnlyList<StatAffixContribution>? projectileCountBonus = null,
        double? groundChargePerStackPercent = null,
        IReadOnlyList<StatAffixContribution>? guideLayerUpperExtra = null,
        GemmaTraitEffects? gemma = null,
        OracleTraitEffects? oracle = null,
        IReadOnlyList<StatAffixContribution>? attackAndCastSpeedPercent = null,
        UltimateOneTraitEffects? ultimateOne = null,
        IReadOnlyList<StatAffixContribution>? cooldownRecoverySpeedPercent = null,
        EricaTraitEffects? erica = null,
        IReadOnlyList<StatAffixContribution>? paralysisEffectContributions = null,
        SpacetimeIllusionTraitEffects? illusion = null,
        SelenaTraitEffects? selena = null,
        IReadOnlyList<StatAffixContribution>? groundChargeRecoverySpeedPercent = null,
        IReadOnlyList<StatAffixContribution>? manaSealCompensationPercent = null)
    {
        EffectiveCaps = effectiveCaps;
        GenericExtraDamage = genericExtraDamage;
        ExtraDamageOnly = extraDamageOnly;
        DoubleChance = doubleChance;
        DefenseValueExtra = defenseValueExtra;
        SkillRangePercent = skillRangePercent;
        SkillEffectDurationPercent = skillEffectDurationPercent;
        DivineGiftCooldownRecoveryExtra = divineGiftCooldownRecoveryExtra;
        _quadFactory = quadFactory;
        GrantsDamageLucky = grantsDamageLucky;
        DamageLuckySource = damageLuckySource;
        GrantsDamageSuperLucky = grantsDamageSuperLucky;
        DamageSuperLuckySource = damageSuperLuckySource;
        MoveSpeedPercent = moveSpeedPercent ?? Array.Empty<StatAffixContribution>();
        AttackCritChancePercent = attackCritChancePercent ?? Array.Empty<StatAffixContribution>();
        SpellCritChancePercent = spellCritChancePercent ?? Array.Empty<StatAffixContribution>();
        DamageReduction = damageReduction ?? Array.Empty<StatAffixContribution>();
        StatusHitReduction = statusHitReduction ?? Array.Empty<StatAffixContribution>();
        AttackSpeedPercent = attackSpeedPercent ?? Array.Empty<StatAffixContribution>();
        AttackDamageExtra = attackDamageExtra ?? Array.Empty<StatAffixContribution>();
        MaxLifeExtra = maxLifeExtra ?? Array.Empty<StatAffixContribution>();
        ProjectileCountBonus = projectileCountBonus ?? Array.Empty<StatAffixContribution>();
        GroundChargePerStackPercent = groundChargePerStackPercent;
        GuideLayerUpperExtra = guideLayerUpperExtra ?? Array.Empty<StatAffixContribution>();
        Gemma = gemma;
        Oracle = oracle;
        AttackAndCastSpeedPercent = attackAndCastSpeedPercent ?? Array.Empty<StatAffixContribution>();
        UltimateOne = ultimateOne;
        CooldownRecoverySpeedPercent = cooldownRecoverySpeedPercent ?? Array.Empty<StatAffixContribution>();
        Erica = erica;
        ParalysisEffectContributions = paralysisEffectContributions ?? Array.Empty<StatAffixContribution>();
        Illusion = illusion;
        Selena = selena;
        GroundChargeRecoverySpeedPercent = groundChargeRecoverySpeedPercent ?? Array.Empty<StatAffixContribution>();
        ManaSealCompensationPercent = manaSealCompensationPercent ?? Array.Empty<StatAffixContribution>();
    }

    /// <summary>冰焰·吉玛三系特性（欢愉之焰 / 冰结之心 / 冰火融合）的跨计算器效果；非冰焰为 <c>null</c>。</summary>
    public GemmaTraitEffects? Gemma { get; }

    /// <summary>神谕者·希雅两系特性（众神之化身 / 渎神）的跨计算器效果；非神谕者对应特性为 <c>null</c>。</summary>
    public OracleTraitEffects? Oracle { get; }

    /// <summary>时空见证者·尤加「最终之人」特性效果；非最终之人或未选基础特性为 <c>null</c>。</summary>
    public UltimateOneTraitEffects? UltimateOne { get; }

    /// <summary>最终之人基础特性 Lv.5（人造月亮：哨卫上限转纠缠上限 / 发条核心伤害）是否生效。</summary>
    public bool IsUltimateOneBaseLv5 => UltimateOne?.IsBaseLv5 == true;

    /// <summary>冷却回复速度（普通百分比）贡献：最终之人「我与命运一同降临」。</summary>
    public IReadOnlyList<StatAffixContribution> CooldownRecoverySpeedPercent { get; }

    /// <summary>攻击和施法速度（额外乘区）贡献：同时作用于攻击速度与施法速度行（众神之化身 / 渎神）。</summary>
    public IReadOnlyList<StatAffixContribution> AttackAndCastSpeedPercent { get; }

    /// <summary>猫眼 艾瑞卡两系特性（电光猫影 / 寻仇之刺）的跨计算器效果；非艾瑞卡对应特性为 <c>null</c>。</summary>
    public EricaTraitEffects? Erica { get; }

    /// <summary>「麻痹效果」行特性贡献（电光猫影）。</summary>
    public IReadOnlyList<StatAffixContribution> ParalysisEffectContributions { get; }

    /// <summary>时空见证者·尤加「时空幻象」的属性行合成贡献与机制说明；非时空幻象为 <c>null</c>。</summary>
    public SpacetimeIllusionTraitEffects? Illusion { get; }

    /// <summary>汐语·赛琳娜两系特性（与海潮同歌 / 与深海共舞）的属性行合成贡献与机制说明；非对应关系为 <c>null</c>。</summary>
    public SelenaTraitEffects? Selena { get; }

    /// <summary>「地面蓄能回复速度」行特性贡献（与深海共舞·层染的裙裾）。</summary>
    public IReadOnlyList<StatAffixContribution> GroundChargeRecoverySpeedPercent { get; }

    /// <summary>「魔力封印补偿」行特性贡献（与深海共舞·绝音断骨）。</summary>
    public IReadOnlyList<StatAffixContribution> ManaSealCompensationPercent { get; }

    /// <summary>考虑「公正预言」后的三种祝福有效层数上限（聚能上限取三种上限加成的最大值）。</summary>
    public BlessingCaps EffectiveCaps { get; }

    /// <summary>通用「额外 +X% 伤害」贡献：进入额外伤害加成、核心输出与秒伤全元素乘区。</summary>
    public IReadOnlyList<StatAffixContribution> GenericExtraDamage { get; }

    /// <summary>仅进入额外伤害乘区的贡献（最大伤害、四倍溢出期望）：进入额外伤害加成与秒伤全元素乘区，不进通用伤害行。</summary>
    public IReadOnlyList<StatAffixContribution> ExtraDamageOnly { get; }

    /// <summary>特性是否授予「伤害幸运」（如惩戒预言满足条件）：由 <see cref="DamageLuckResolver"/> 折算为随机值 roll 2 次取高的期望。</summary>
    public bool GrantsDamageLucky { get; }

    /// <summary>授予伤害幸运时的来源说明（写入配置页锁定提示与基础点伤公式说明）。</summary>
    public string? DamageLuckySource { get; }

    /// <summary>特性是否授予「伤害特别幸运」（roll 3 次取高）。</summary>
    public bool GrantsDamageSuperLucky { get; }

    /// <summary>授予伤害特别幸运时的来源说明。</summary>
    public string? DamageSuperLuckySource { get; }

    /// <summary>双倍伤害几率贡献（告别预言：神赐每消耗一层聚能祝福 +X%，最多叠加 N 次）。</summary>
    public IReadOnlyList<StatAffixContribution> DoubleChance { get; }

    /// <summary>额外防御值贡献（庇护预言）：等价拆分为额外护甲 / 额外护盾 / 额外闪避三个乘区。</summary>
    public IReadOnlyList<StatAffixContribution> DefenseValueExtra { get; }

    /// <summary>移动速度（普通百分比）贡献：狂人·怒火每点怒气提供的移动速度。</summary>
    public IReadOnlyList<StatAffixContribution> MoveSpeedPercent { get; }

    /// <summary>攻击暴击值提高贡献：狂人·怒火 怒不可遏的每点怒气暴击值。</summary>
    public IReadOnlyList<StatAffixContribution> AttackCritChancePercent { get; }

    /// <summary>法术暴击值提高贡献：狂人·怒火 怒不可遏的每点怒气暴击值。</summary>
    public IReadOnlyList<StatAffixContribution> SpellCritChancePercent { get; }

    /// <summary>技能范围（普通百分比）贡献：人造月亮。</summary>
    public IReadOnlyList<StatAffixContribution> SkillRangePercent { get; }

    /// <summary>技能效果持续时间（普通百分比）贡献：无暇预言。</summary>
    public IReadOnlyList<StatAffixContribution> SkillEffectDurationPercent { get; }

    /// <summary>神赐冷却回复速度（额外乘区）贡献：轮回预言 +50%、公正预言 -N%。</summary>
    public IReadOnlyList<StatAffixContribution> DivineGiftCooldownRecoveryExtra { get; }

    /// <summary>通用减伤贡献：药香师「甘草前调 · 韧苔」（存在召唤物时额外减少受到的伤害）。</summary>
    public IReadOnlyList<StatAffixContribution> DamageReduction { get; }

    /// <summary>
    /// 配置项「角色状态」偏斜 / 强硬的击中减伤贡献（仅展示；实际折算由 <see cref="CalculatorComputation"/> 按合计封顶 90% 应用到击中承伤因子）。
    /// </summary>
    public IReadOnlyList<StatAffixContribution> StatusHitReduction { get; }

    /// <summary>攻击速度（普通百分比）贡献：狂人2·怒影基础特性每 5 点有效怒气提供的攻击速度。</summary>
    public IReadOnlyList<StatAffixContribution> AttackSpeedPercent { get; }

    /// <summary>额外攻击伤害（额外乘区）贡献：狂人2·怒影歇斯底里按已损生命提供的攻击伤害。</summary>
    public IReadOnlyList<StatAffixContribution> AttackDamageExtra { get; }

    /// <summary>最大生命额外乘区贡献：狂人2·怒影分裂之形的最大生命增减。</summary>
    public IReadOnlyList<StatAffixContribution> MaxLifeExtra { get; }

    /// <summary>投射物数量固定加成贡献：枪2至暗掠影基础 +2 与人造月亮散射 +2。</summary>
    public IReadOnlyList<StatAffixContribution> ProjectileCountBonus { get; }

    /// <summary>
    /// 英雄特性覆盖「每消耗 1 地面蓄能」每层额外伤害百分比（「与深海共舞」基础特性 Lv.5 人造月亮：
    /// 「地面技能每消耗 1 地面蓄能提供的伤害加成提高至 32%」）；未持有时为 <c>null</c>。
    /// </summary>
    public double? GroundChargePerStackPercent { get; }

    /// <summary>
    /// 英雄特性提供的「+N 引导层数上限」贡献（2027-01-01 第四批补充）：计入计算页「引导层数上限」行的额外增量，
    /// 并供所选技能「每 +1 额外引导层数上限，该技能额外 N% 伤害」折算（按额外增量、不含技能基础层数）。
    /// 只匹配整行本身就是「+N 引导层数上限 / 引导上限」的特性行；「每有 +1 引导层数上限或下限…」等条件文本不计入。
    /// </summary>
    public IReadOnlyList<StatAffixContribution> GuideLayerUpperExtra { get; }

    /// <summary>是否持有「每 1% 溢出的双倍伤害几率，有 1% 几率转而造成四倍伤害」（告别预言）。</summary>
    public bool HasQuadConversion => _quadFactory is not null;

    /// <summary>特性提供的双倍几率合计（百分点）。</summary>
    public double DoubleChanceSum
    {
        get
        {
            double sum = 0;
            for (int i = 0; i < DoubleChance.Count; i++)
            {
                sum += DoubleChance[i].TotalValue;
            }

            return sum;
        }
    }

    /// <summary>
    /// 双倍几率原始合计超过 100% 时，按告别预言的溢出规则生成额外乘区贡献：
    /// 溢出 o% → o% 几率把双倍（×2）转为四倍（×4），相对双倍上限的期望额外乘区为 (1 + o/100)。
    /// 未持有该词条或未溢出时返回 <c>null</c>。
    /// </summary>
    public StatAffixContribution? CreateQuadConversionContribution(double rawDoubleChanceSum)
    {
        if (_quadFactory is null || rawDoubleChanceSum <= 100.0 + 1e-9)
        {
            return null;
        }

        return _quadFactory(rawDoubleChanceSum - 100.0);
    }
}

/// <summary>
/// 英雄特性效果构建器：把 <see cref="HeroTraitSnapshot"/>（当前生效特性 + 等级 + 神赐配置）解析为
/// <see cref="HeroTraitEffects"/>。数值一律从各档位文本解析，不在此处硬编码档位数值。
/// <para>
/// 已实现节点（神谕者 希雅 · 众神之伟智）：
/// 1100001 众神之伟智：神赐消耗满层聚能祝福 → 额外 +N% 伤害；人造月亮（Lv.5）每消耗一层聚能 +10% 技能范围（最多 5 次）。
/// 1100011 真知预言：每分配一个传奇中型天赋额外 +3% 伤害，上限 8/11/14/17/20 个。
/// 1100012 启示预言：同时拥有聚能 / 坚韧 / 灵动祝福时额外 +N% 伤害（〔仅服务端〕行忽略）。
/// 1100021 公正预言：灵动 / 坚韧上限加成的最大值同步作用于聚能上限（<see cref="AdjustBlessingCaps"/>）；额外 -N% 神赐冷却回复速度。
/// 1100022 庇护预言：坚韧层数 = 聚能层数时，每层坚韧额外 +N% 防御值（拆分为额外护甲 / 护盾 / 闪避）。
/// 1100023 惩戒预言：灵动层数 = 聚能层数时，授予伤害幸运（roll 2 次取高，见 <see cref="DamageLuckResolver"/>）+ 每层额外 +N% 最大伤害。
/// 1100031 轮回预言：额外 +50% 神赐冷却回复速度；神赐每消耗一层聚能额外 +N% 伤害（最多叠加 5 层）。
/// 1100032 告别预言：神赐每消耗一层聚能 +N% 双倍伤害几率（最多 8 次）；溢出双倍几率按 1% → 1% 几率转四倍伤害。
/// 1100033 无暇预言：神赐增益额外叠加一次（+1 叠层上限：轮回 / 告别 / 人造月亮叠层上限各 +1，且满层神赐的额外增伤
/// 可多叠 1 层、每层数值与根节点当前档位一致）；技能效果持续时间 ±N%。
/// </para>
/// </summary>
public static class HeroTraitEffectBuilder
{
    public const string WisdomOfTheGodsHeroId = "Wisdom_of_The_Gods";

    /// <summary>神谕者 希雅 · 众神之伟智 特性树节点 id（数据见 Data/heroes.json）。</summary>
    public const string TraitRoot = "1100001";
    public const string TraitTruth = "1100011";
    public const string TraitRevelation = "1100012";
    public const string TraitJustice = "1100021";
    public const string TraitShelter = "1100022";
    public const string TraitPunishment = "1100023";
    public const string TraitCycle = "1100031";
    public const string TraitFarewell = "1100032";
    public const string TraitFlawless = "1100033";

    private const string TraitSourceTab = "角色";
    private const string TraitSourceBadge = "特性";

    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);
    private static readonly IReadOnlyList<StatAffixContribution> None = Array.Empty<StatAffixContribution>();

    /// <summary>
    /// 计算祝福有效层数上限：「公正预言」生效时，聚能祝福的上限加成取 聚能 / 坚韧 / 灵动 三者上限加成的最大值
    /// （即 有效聚能上限 = 基础 4 层 + max(三种加成)）。其余情况返回原上限。
    /// </summary>
    public static BlessingCaps AdjustBlessingCaps(BlessingCaps raw, HeroTraitSnapshot? snapshot)
    {
        if (snapshot is null) return raw;
        int baseStacks = GameConstants.BaseBlessingMaxStacks;
        // 神谕者·众神之化身：神域内灵动上限增减同样作用于坚韧；神域外坚韧上限增减同样作用于灵动；
        // 追忆复苏「迈过神域之槛」：神域外 +1 所有祝福层数上限。
        if (snapshot.IsIncarnationOfTheGods && snapshot.BaseTraitRank > 0)
        {
            int incFocus = raw.Focus, incTenacity = raw.Tenacity, incAgility = raw.Agility;
            if (snapshot.IsInsideDivineRealm)
            {
                incTenacity = Math.Max(0, incTenacity + (incAgility - baseStacks));
            }
            else
            {
                incAgility = Math.Max(0, incAgility + (incTenacity - baseStacks));
                if (string.Equals(snapshot.SelectedRevivalAffixId, OracleTraitCalculator.BeyondDivineThresholdRevivalId, StringComparison.Ordinal))
                {
                    incFocus += 1;
                    incTenacity += 1;
                    incAgility += 1;
                }
            }
            return new BlessingCaps(Math.Max(0, incFocus), Math.Max(0, incTenacity), Math.Max(0, incAgility));
        }
        // 神谕者·渎神：提高祝福层数上限的词缀效果变为降低祝福层数上限（基础 4 − 加成，下限 0）。
        if (snapshot.IsBlasphemer && snapshot.BaseTraitRank > 0)
        {
            int blaFocus = Math.Max(0, baseStacks - Math.Max(0, raw.Focus - baseStacks));
            int blaTenacity = Math.Max(0, baseStacks - Math.Max(0, raw.Tenacity - baseStacks));
            int blaAgility = Math.Max(0, baseStacks - Math.Max(0, raw.Agility - baseStacks));
            return new BlessingCaps(blaFocus, blaTenacity, blaAgility);
        }
        if (!HasActiveTrait(snapshot, TraitJustice))
        {
            return raw;
        }

        int focusBonus = raw.Focus - baseStacks;
        int tenacityBonus = raw.Tenacity - baseStacks;
        int agilityBonus = raw.Agility - baseStacks;
        int bestBonus = Math.Max(focusBonus, Math.Max(tenacityBonus, agilityBonus));
        int focus = Math.Max(0, baseStacks + bestBonus);
        return focus == raw.Focus ? raw : raw with { Focus = focus };
    }

    /// <summary>从词缀列表读取祝福层数上限并按英雄特性（公正预言）修正后构建特性效果。</summary>
    /// <summary>配置项「角色状态」偏斜 / 强硬击中减伤贡献（各自封顶 90%；仅作明细展示，实际折算在 CalculatorComputation）。</summary>
    private static List<StatAffixContribution> BuildStatusHitReduction(HeroTraitSnapshot snapshot)
    {
        var statusHitReduction = new List<StatAffixContribution>();
        if (snapshot.DeflectionStacks > 0)
        {
            double raw = snapshot.DeflectionStacks * GameConstants.DeflectionDamageReductionPerStackPercent;
            double value = Math.Min(raw, GameConstants.DeflectionFortitudeReductionCapPercent);
            string capNote = raw > value ? $"（封顶 -{GameConstants.DeflectionFortitudeReductionCapPercent:0.#}%，按 {value:0.##}% 计）" : string.Empty;
            statusHitReduction.Add(new StatAffixContribution(
                "配置项", "角色状态", "角色状态", "配置项", $"{snapshot.DeflectionStacks} 层", "偏斜",
                $"每层使受到的击中伤害额外 -{GameConstants.DeflectionDamageReductionPerStackPercent:0.##}% × {snapshot.DeflectionStacks} 层 = -{raw:0.##}%{capNote}；受击时消耗全部偏斜层数",
                StatAffixContributionKind.Reduction, value, 1, CustomLabel: "偏斜减伤"));
        }

        if (snapshot.FortitudeStacks > 0)
        {
            double raw = snapshot.FortitudeStacks * GameConstants.FortitudeDamageReductionPerStackPercent;
            double value = Math.Min(raw, GameConstants.DeflectionFortitudeReductionCapPercent);
            string capNote = raw > value ? $"（封顶 -{GameConstants.DeflectionFortitudeReductionCapPercent:0.#}%，按 {value:0.##}% 计）" : string.Empty;
            statusHitReduction.Add(new StatAffixContribution(
                "配置项", "角色状态", "角色状态", "配置项", $"{snapshot.FortitudeStacks} 层", "强硬",
                $"每层使受到的击中伤害额外 -{GameConstants.FortitudeDamageReductionPerStackPercent:0.##}% × {snapshot.FortitudeStacks} 层 = -{raw:0.##}%{capNote}；持续 10 秒",
                StatAffixContributionKind.Reduction, value, 1, CustomLabel: "强硬减伤"));
        }

        return statusHitReduction;
    }

    public static HeroTraitEffects Build(HeroTraitSnapshot? snapshot, BuildAffixList affixList, BlessingSnapshot? blessings = null)
    {
        ArgumentNullException.ThrowIfNull(affixList);
        return Build(snapshot, BlessingSegmentEvaluator.ComputeCaps(affixList), blessings);
    }

    /// <summary>
    /// 按给定的原始祝福上限构建特性效果（先经 <see cref="AdjustBlessingCaps"/> 修正）。
    /// 神赐实际消耗层数 = min(<see cref="HeroTraitSnapshot.DivineGiftConsumedFocusStacks"/>, 当前聚能祝福层数)：
    /// <paramref name="blessings"/> 为 <c>null</c> 时沿用配置的消耗层数；非 <c>null</c> 且未勾选聚能祝福时按 0 层计，
    /// 根节点「满层」与轮回 / 告别 / 人造月亮的叠层均按该实际消耗层数读取。
    /// </summary>
    public static HeroTraitEffects Build(HeroTraitSnapshot? snapshot, BlessingCaps rawCaps, BlessingSnapshot? blessings)
    {
        BlessingCaps caps = AdjustBlessingCaps(rawCaps, snapshot);
        // 注：众神之化身的祝福层数上限转移与渎神的「上限提高变为降低」均在 AdjustBlessingCaps 内完成。
        if (snapshot is null)
        {
            return new HeroTraitEffects(caps, None, None, None, None, None, None, None);
        }

        if (snapshot.ActiveTraits.Count == 0)
        {
            // 未选择英雄 / 特性时仍输出配置项「角色状态」偏斜 / 强硬击中减伤明细（实际折算由 CalculatorComputation 统一处理）
            return new HeroTraitEffects(caps, None, None, None, None, None, None, None,
                statusHitReduction: BuildStatusHitReduction(snapshot));
        }

        var byId = new Dictionary<string, ActiveHeroTrait>(StringComparer.Ordinal);
        foreach (ActiveHeroTrait active in snapshot.ActiveTraits)
        {
            byId[active.Trait.Id] = active;
        }

        var genericExtra = new List<StatAffixContribution>();
        var extraOnly = new List<StatAffixContribution>();
        var doubleChance = new List<StatAffixContribution>();
        var defenseExtra = new List<StatAffixContribution>();
        var skillRange = new List<StatAffixContribution>();
        var duration = new List<StatAffixContribution>();
        var cooldown = new List<StatAffixContribution>();
        var reduction = new List<StatAffixContribution>();
        var statusHitReduction = new List<StatAffixContribution>();
        IReadOnlyList<StatAffixContribution> moveSpeed = None;
        IReadOnlyList<StatAffixContribution> attackCrit = None;
        IReadOnlyList<StatAffixContribution> spellCrit = None;
        IReadOnlyList<StatAffixContribution> attackSpeed = None;
        IReadOnlyList<StatAffixContribution> attackDamageExtra = None;
        IReadOnlyList<StatAffixContribution> maxLifeExtra = None;
        IReadOnlyList<StatAffixContribution> projectileCount = None;
        IReadOnlyList<StatAffixContribution> attackAndCastSpeed = None;
        IReadOnlyList<StatAffixContribution> cooldownRecoverySpeed = None;
        UltimateOneTraitEffects? ultimateOne = null;
        EricaTraitEffects? erica = null;
        IReadOnlyList<StatAffixContribution> paralysisEffect = None;
        SpacetimeIllusionTraitEffects? illusion = null;
        SelenaTraitEffects? selena = null;

        if (snapshot.IsAnger)
        {
            Dictionary<CalcAffixStatRow, List<StatAffixContribution>> angerContributions =
                AngerTraitCalculator.BuildContributions(snapshot);
            if (angerContributions.TryGetValue(CalcAffixStatRow.CoreOutput, out List<StatAffixContribution>? angerDamage))
            {
                genericExtra.AddRange(angerDamage);
            }

            if (angerContributions.TryGetValue(CalcAffixStatRow.MoveSpeed, out List<StatAffixContribution>? angerMove))
            {
                moveSpeed = angerMove;
            }

            if (angerContributions.TryGetValue(CalcAffixStatRow.AttackCritChance, out List<StatAffixContribution>? angerCrit))
            {
                attackCrit = angerCrit;
            }

            if (angerContributions.TryGetValue(CalcAffixStatRow.SpellCritChance, out List<StatAffixContribution>? angerSpellCrit))
            {
                spellCrit = angerSpellCrit;
            }
        }

        if (snapshot.IsSeethingSilhouette)
        {
            Dictionary<CalcAffixStatRow, List<StatAffixContribution>> seethingContributions =
                SeethingSilhouetteTraitCalculator.BuildContributions(snapshot);
            if (seethingContributions.TryGetValue(CalcAffixStatRow.CoreOutput, out List<StatAffixContribution>? seethingDamage))
            {
                genericExtra.AddRange(seethingDamage);
            }

            if (seethingContributions.TryGetValue(CalcAffixStatRow.AttackSpeed, out List<StatAffixContribution>? seethingAttackSpeed))
            {
                attackSpeed = seethingAttackSpeed;
            }

            if (seethingContributions.TryGetValue(CalcAffixStatRow.AttackDamage, out List<StatAffixContribution>? seethingAttackDamage))
            {
                attackDamageExtra = seethingAttackDamage;
            }

            if (seethingContributions.TryGetValue(CalcAffixStatRow.DoubleDamageChance, out List<StatAffixContribution>? seethingDoubleChance))
            {
                doubleChance.AddRange(seethingDoubleChance);
            }

            if (seethingContributions.TryGetValue(CalcAffixStatRow.MoveSpeed, out List<StatAffixContribution>? seethingMoveSpeed))
            {
                moveSpeed = seethingMoveSpeed;
            }

            if (seethingContributions.TryGetValue(CalcAffixStatRow.SkillRange, out List<StatAffixContribution>? seethingSkillRange))
            {
                skillRange.AddRange(seethingSkillRange);
            }

            if (SeethingSilhouetteTraitCalculator.BuildMaxLifeExtraContribution(snapshot) is { } maxLife)
            {
                maxLifeExtra = new[] { maxLife };
            }
        }

        // 配置项「角色状态」：偏斜 / 强硬对任何英雄都提供通用击中减伤；枪2 另按特性 / 追忆复苏判定。
        // 减伤合计封顶 90%（2026-12-31 用户口径）：层数可填超过上限，减伤按封顶计。
        // 贡献仅作明细展示（StatusHitReduction，进计算页「击中减伤」行）；实际折算由 CalculatorComputation 应用到击中承伤因子，避免与其他减伤路径重复叠乘。
        statusHitReduction = BuildStatusHitReduction(snapshot);

        if (snapshot.IsLethalFlash)
        {
            Dictionary<CalcAffixStatRow, List<StatAffixContribution>> lethalContributions =
                LethalFlashTraitCalculator.BuildContributions(snapshot);
            if (lethalContributions.TryGetValue(CalcAffixStatRow.ProjectileCount, out List<StatAffixContribution>? lethalProjectiles))
            {
                projectileCount = lethalProjectiles;
            }

            if (lethalContributions.TryGetValue(CalcAffixStatRow.DamageReduction, out List<StatAffixContribution>? lethalReduction))
            {
                reduction.AddRange(lethalReduction);
            }
        }

        if (snapshot.IsZealotOfWar)
        {
            Dictionary<CalcAffixStatRow, List<StatAffixContribution>> zealotContributions =
                ZealotOfWarTraitCalculator.BuildContributions(snapshot);
            if (zealotContributions.TryGetValue(CalcAffixStatRow.ProjectileCount, out List<StatAffixContribution>? zealotProjectiles))
            {
                projectileCount = zealotProjectiles;
            }

            if (zealotContributions.TryGetValue(CalcAffixStatRow.DamageReduction, out List<StatAffixContribution>? zealotReduction))
            {
                reduction.AddRange(zealotReduction);
            }
        }

        if (snapshot.IsWindStalker)
        {
            Dictionary<CalcAffixStatRow, List<StatAffixContribution>> catContributions =
                WindStalkerTraitCalculator.BuildContributions(snapshot);
            if (catContributions.TryGetValue(CalcAffixStatRow.MoveSpeed, out List<StatAffixContribution>? catMove))
            {
                moveSpeed = catMove;
            }
        }

        // 时空见证者·尤加｜时空流逝：时空切割（60 级）扭曲时空持续期间额外 -N% 受到的伤害 → 并入通用减伤
        if (snapshot.IsSpacetimeElapse)
        {
            Dictionary<CalcAffixStatRow, List<StatAffixContribution>> spacetimeContributions =
                SpacetimeElapseTraitCalculator.BuildContributions(snapshot);
            if (spacetimeContributions.TryGetValue(CalcAffixStatRow.DamageReduction, out List<StatAffixContribution>? spacetimeReduction))
            {
                reduction.AddRange(spacetimeReduction);
            }
        }

        // 药香师｜赛琪：甘草前调药材 / 长生不老药 / 复调甘草酊的数值贡献并入核心输出、额外伤害与通用减伤
        if (snapshot.IsSage)
        {
            Dictionary<CalcAffixStatRow, List<StatAffixContribution>> sageContributions =
                SageTraitCalculator.BuildContributions(snapshot);
            if (sageContributions.TryGetValue(CalcAffixStatRow.CoreOutput, out List<StatAffixContribution>? sageDamage))
            {
                genericExtra.AddRange(sageDamage);
            }

            if (sageContributions.TryGetValue(CalcAffixStatRow.DamageReduction, out List<StatAffixContribution>? sageReduction))
            {
                reduction.AddRange(sageReduction);
            }
        }

        // 无暇预言：神赐获得的增益可以额外叠加一次（叠层上限 +1）；技能效果持续时间 ±N%
        int extraStack = 0;
        if (byId.TryGetValue(TraitFlawless, out ActiveHeroTrait? flawless))
        {
            foreach (string line in LinesOf(flawless))
            {
                if (line.Contains("额外叠加一次", StringComparison.Ordinal))
                {
                    extraStack = 1;
                }

                if (line.Contains("技能效果持续时间", StringComparison.Ordinal))
                {
                    double? value = ExtractNumber(line, @"([+-]?\d+(?:\.\d+)?)\s*%\s*技能效果持续时间");
                    if (value is { } v)
                    {
                        duration.Add(Make(
                            snapshot, flawless,
                            $"特性「无暇预言」：技能效果持续时间 {Signed(v)}%",
                            v, StatAffixContributionKind.Percent));
                    }
                }
            }
        }

        bool divineEnabled = snapshot.IsDivineGiftEnabled;
        int configuredConsumed = Math.Max(0, snapshot.DivineGiftConsumedFocusStacks);

        // 神赐会消耗所有聚能祝福：实际消耗层数 = min(配置的神赐消耗层数, 当前聚能祝福层数)。
        // 聚能祝福未勾选视为 0 层（与启示 / 庇护 / 惩戒预言的「拥有祝福」口径一致）；
        // 未传入祝福快照（blessings == null）时沿用配置的消耗层数（调用方未提供自身祝福配置的场景）。
        int availableFocusStacks = blessings is null
            ? int.MaxValue
            : blessings.IsFocusEnabled ? Math.Max(0, blessings.FocusStacks) : 0;
        int consumed = Math.Min(configuredConsumed, availableFocusStacks);
        string consumedClampNote = consumed == configuredConsumed
            ? string.Empty
            : $"（配置消耗 {configuredConsumed} 层，按当前聚能祝福 {availableFocusStacks} 层计）";

        // 1100001 众神之伟智（根节点，基础特性常驻）
        if (byId.TryGetValue(TraitRoot, out ActiveHeroTrait? root))
        {
            foreach (string line in LinesOf(root))
            {
                if (line.Contains("满层", StringComparison.Ordinal) && line.Contains("伤害", StringComparison.Ordinal))
                {
                    double? per = ExtractNumber(line, @"额外\s*([+-]?\d+(?:\.\d+)?)\s*%\s*伤害");
                    if (per is { } p && divineEnabled && caps.Focus > 0 && consumed >= caps.Focus)
                    {
                        // 无暇预言「神赐获得的增益可以额外叠加一次」：满层神赐的额外增伤属于神赐增益，
                        // 可额外多叠 extraStack 层，每层数值与众神之伟智基础特性当前档位一致（Lv.1 20% ~ Lv.5 52%）。
                        // 同源叠层先相加再作为单一额外乘区（与轮回预言叠层口径一致），而非两个独立乘区。
                        int stacks = 1 + extraStack;
                        double total = p * stacks;
                        string explanation = extraStack > 0
                            ? $"神赐消耗满层聚能祝福（{consumed} / {caps.Focus} 层）→ 每层额外 +{Num(p)}% 伤害 × {stacks} 层（1 层基础 + {extraStack} 层来自无暇预言「神赐增益额外叠加一次」，每层数值与众神之伟智基础特性一致）= 额外 +{Num(total)}%"
                            : $"神赐消耗满层聚能祝福（{consumed} / {caps.Focus} 层）→ 额外 +{Num(p)}% 伤害";
                        genericExtra.Add(Make(
                            snapshot, root,
                            explanation,
                            total, StatAffixContributionKind.Extra, "神赐"));
                    }
                }

                if (line.Contains("技能范围", StringComparison.Ordinal))
                {
                    // 人造月亮（Lv.5）：神赐每消耗一层聚能祝福，+10% 技能范围，最多叠加 5 次
                    double? per = ExtractNumber(line, @"\+?(\d+(?:\.\d+)?)\s*%\s*技能范围");
                    int cap = ExtractInt(line, @"最多叠加\s*(\d+)\s*次") ?? 5;
                    int maxStacks = cap + extraStack;
                    if (per is { } p && divineEnabled && consumed > 0)
                    {
                        int stacks = Math.Min(consumed, maxStacks);
                        skillRange.Add(Make(
                            snapshot, root,
                            $"人造月亮：神赐消耗 {consumed} 层聚能祝福{consumedClampNote} → 每层 +{Num(p)}% 技能范围 × {stacks} 层（最多 {maxStacks} 次）",
                            p * stacks, StatAffixContributionKind.Percent, "神赐"));
                    }
                }
            }
        }

        // 1100011 真知预言：每分配一个传奇中型天赋，额外 +3% 伤害，上限 8/11/14/17/20 个
        if (byId.TryGetValue(TraitTruth, out ActiveHeroTrait? truth))
        {
            string? line = FindLine(truth, "传奇中型天赋");
            if (line is not null && snapshot.LegendaryTalentCount > 0)
            {
                double per = ExtractNumber(line, @"额外\s*([+-]?\d+(?:\.\d+)?)\s*%\s*伤害") ?? 3;
                int cap = ExtractInt(line, @"上限\s*(\d+)\s*个") ?? int.MaxValue;
                int count = Math.Min(snapshot.LegendaryTalentCount, cap);
                if (count > 0)
                {
                    double value = per * count;
                    genericExtra.Add(Make(
                        snapshot, truth,
                        $"已分配 {snapshot.LegendaryTalentCount} 个传奇中型天赋（上限 {cap} 个）→ 每个额外 +{Num(per)}% 伤害 × {count} 个 = 额外 +{Num(value)}%",
                        value, StatAffixContributionKind.Extra, "传奇中型天赋"));
                }
            }
        }

        // 1100012 启示预言：同时拥有坚韧 / 灵动 / 聚能祝福时，额外 +N% 伤害（〔仅服务端〕行忽略）
        if (byId.TryGetValue(TraitRevelation, out ActiveHeroTrait? revelation))
        {
            string? line = FindLine(revelation, "同时拥有");
            bool hasAllThree = blessings is not null
                && blessings.IsFocusEnabled && blessings.IsTenacityEnabled && blessings.IsAgilityEnabled
                && blessings.FocusStacks >= 1 && blessings.TenacityStacks >= 1 && blessings.AgilityStacks >= 1;
            if (line is not null && hasAllThree && blessings is { } b)
            {
                double? value = ExtractNumber(line, @"额外\s*([+-]?\d+(?:\.\d+)?)\s*%\s*伤害");
                if (value is { } v)
                {
                    genericExtra.Add(Make(
                        snapshot, revelation,
                        $"同时拥有聚能 / 坚韧 / 灵动祝福（{b.FocusStacks} / {b.TenacityStacks} / {b.AgilityStacks} 层）→ 额外 +{Num(v)}% 伤害",
                        v, StatAffixContributionKind.Extra, "祝福"));
                }
            }
        }

        // 1100021 公正预言：上限转移已在 AdjustBlessingCaps 处理；此处只取额外 -N% 神赐冷却回复速度
        if (byId.TryGetValue(TraitJustice, out ActiveHeroTrait? justice))
        {
            string? line = FindLine(justice, "神赐冷却回复速度");
            if (line is not null)
            {
                double? value = ExtractNumber(line, @"额外\s*([+-]?\d+(?:\.\d+)?)\s*%\s*神赐冷却回复速度");
                if (value is { } v)
                {
                    cooldown.Add(Make(
                        snapshot, justice,
                        $"特性「公正预言」：额外 {Signed(v)}% 神赐冷却回复速度",
                        v, StatAffixContributionKind.Extra, "神赐"));
                }
            }
        }

        // 1100022 庇护预言：坚韧祝福层数 = 聚能祝福层数时，每有 1 层坚韧祝福，额外 +N% 防御值（额外护甲 / 护盾 / 闪避）
        if (byId.TryGetValue(TraitShelter, out ActiveHeroTrait? shelter))
        {
            string? line = FindLine(shelter, "防御值");
            bool stacksEqual = blessings is not null
                && blessings.IsFocusEnabled && blessings.IsTenacityEnabled
                && blessings.TenacityStacks >= 1 && blessings.TenacityStacks == blessings.FocusStacks;
            if (line is not null && stacksEqual && blessings is { } shelterBlessings)
            {
                double? per = ExtractNumber(line, @"额外\s*\+?(\d+(?:\.\d+)?)\s*%\s*防御值");
                if (per is { } p)
                {
                    int stacks = shelterBlessings.TenacityStacks;
                    double value = p * stacks;
                    defenseExtra.Add(Make(
                        snapshot, shelter,
                        $"坚韧祝福层数 = 聚能祝福层数（{stacks} 层）→ 每层额外 +{Num(p)}% 防御值 × {stacks} 层 = 额外 +{Num(value)}%（等价拆分为额外护甲 / 额外护盾 / 额外闪避）",
                        value, StatAffixContributionKind.Extra, "防御值"));
                }
            }
        }

        // 1100023 惩戒预言：灵动祝福层数 = 聚能祝福层数时，授予伤害幸运 + 每有 1 层灵动祝福额外 +N% 最大伤害
        bool grantsDamageLucky = false;
        string? damageLuckySource = null;
        if (byId.TryGetValue(TraitPunishment, out ActiveHeroTrait? punishment))
        {
            string? line = FindLine(punishment, "伤害幸运");
            bool stacksEqual = blessings is not null
                && blessings.IsFocusEnabled && blessings.IsAgilityEnabled
                && blessings.AgilityStacks >= 1 && blessings.AgilityStacks == blessings.FocusStacks;
            if (line is not null && stacksEqual && blessings is { } punishBlessings)
            {
                int stacks = punishBlessings.AgilityStacks;
                grantsDamageLucky = true;
                damageLuckySource = $"英雄特性「惩戒预言」：灵动祝福层数 = 聚能祝福层数（{stacks} 层）→ 伤害幸运";

                double? per = ExtractNumber(line, @"额外\s*\+?(\d+(?:\.\d+)?)\s*%\s*最大伤害");
                if (per is { } p)
                {
                    double value = p * stacks;
                    extraOnly.Add(Make(
                        snapshot, punishment,
                        $"每有 1 层灵动祝福额外 +{Num(p)}% 最大伤害 × {stacks} 层 = 额外 +{Num(value)}%（按额外伤害计入）",
                        value, StatAffixContributionKind.Extra, "最大伤害"));
                }
            }
        }

        // 1100031 轮回预言：额外 +50% 神赐冷却回复速度；神赐每消耗一层聚能祝福，额外 +N% 伤害，最多叠加 5 层
        if (byId.TryGetValue(TraitCycle, out ActiveHeroTrait? cycle))
        {
            foreach (string line in LinesOf(cycle))
            {
                if (line.Contains("神赐冷却回复速度", StringComparison.Ordinal))
                {
                    double? value = ExtractNumber(line, @"额外\s*([+-]?\d+(?:\.\d+)?)\s*%\s*神赐冷却回复速度");
                    if (value is { } v)
                    {
                        cooldown.Add(Make(
                            snapshot, cycle,
                            $"特性「轮回预言」：额外 {Signed(v)}% 神赐冷却回复速度",
                            v, StatAffixContributionKind.Extra, "神赐"));
                    }
                }
                else if (line.Contains("神赐每消耗一层", StringComparison.Ordinal))
                {
                    double? per = ExtractNumber(line, @"额外\s*([+-]?\d+(?:\.\d+)?)\s*%\s*伤害");
                    int cap = ExtractInt(line, @"最多叠加\s*(\d+)\s*层") ?? 5;
                    int maxStacks = cap + extraStack;
                    if (per is { } p && divineEnabled && consumed > 0)
                    {
                        int stacks = Math.Min(consumed, maxStacks);
                        double value = p * stacks;
                        genericExtra.Add(Make(
                            snapshot, cycle,
                            $"神赐消耗 {consumed} 层聚能祝福{consumedClampNote} → 每层额外 +{Num(p)}% 伤害 × {stacks} 层（最多 {maxStacks} 层）= 额外 +{Num(value)}%",
                            value, StatAffixContributionKind.Extra, "神赐"));
                    }
                }
            }
        }

        // 1100032 告别预言：神赐每消耗一层聚能祝福，+N% 双倍伤害几率（最多叠加 8 次）；溢出双倍几率 1% → 1% 几率转四倍伤害
        bool quadActive = false;
        ActiveHeroTrait? farewellTrait = null;
        if (byId.TryGetValue(TraitFarewell, out ActiveHeroTrait? farewell))
        {
            farewellTrait = farewell;
            foreach (string line in LinesOf(farewell))
            {
                if (line.Contains("双倍伤害几率", StringComparison.Ordinal) && line.Contains("每消耗", StringComparison.Ordinal))
                {
                    double? per = ExtractNumber(line, @"([+-]?\d+(?:\.\d+)?)\s*%\s*双倍伤害几率");
                    int cap = ExtractInt(line, @"最多叠加\s*(\d+)\s*次") ?? 8;
                    int maxStacks = cap + extraStack;
                    if (per is { } p && divineEnabled && consumed > 0)
                    {
                        int stacks = Math.Min(consumed, maxStacks);
                        double value = p * stacks;
                        doubleChance.Add(Make(
                            snapshot, farewell,
                            $"神赐消耗 {consumed} 层聚能祝福{consumedClampNote} → 每层 +{Num(p)}% 双倍伤害几率 × {stacks} 层（最多 {maxStacks} 次）= +{Num(value)}%",
                            value, StatAffixContributionKind.Percent, "神赐"));
                    }
                }

                if (line.Contains("溢出", StringComparison.Ordinal) || line.Contains("四倍", StringComparison.Ordinal))
                {
                    quadActive = true;
                }
            }
        }

        // 「与深海共舞」基础特性 Lv.5 人造月亮：地面技能每消耗 1 地面蓄能提供的伤害加成提高至 32%（覆盖技能描述每层数值）。
        double? groundChargePerStack = null;
        foreach (ActiveHeroTrait activeTrait in snapshot.ActiveTraits)
        {
            foreach (string line in LinesOf(activeTrait))
            {
                Match gcMatch = GroundChargePerStackRegex.Match(line);
                if (gcMatch.Success
                    && double.TryParse(gcMatch.Groups["n"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double gcValue)
                    && gcValue > 0)
                {
                    groundChargePerStack = gcValue;
                }
            }
        }

        // 英雄特性「+N 引导层数上限」（整行）：计入「引导层数上限」行额外增量与技能自带「每 +1 额外引导层数上限」折算。
        var guideLayerUpperExtra = new List<StatAffixContribution>();
        foreach (ActiveHeroTrait activeTrait in snapshot.ActiveTraits)
        {
            foreach (string line in LinesOf(activeTrait))
            {
                string trimmed = line.Trim();
                if (trimmed.Length == 0 || trimmed.StartsWith("每", StringComparison.Ordinal)) continue;
                Match glMatch = GuideLayerUpperTraitRegex.Match(trimmed);
                if (!glMatch.Success) continue;
                string rawNum = glMatch.Groups["n1"].Success ? glMatch.Groups["n1"].Value : glMatch.Groups["n2"].Value;
                string rawSign = glMatch.Groups["sign1"].Success ? glMatch.Groups["sign1"].Value
                    : glMatch.Groups["sign2"].Success ? glMatch.Groups["sign2"].Value : string.Empty;
                if (!double.TryParse(rawNum, NumberStyles.Float, CultureInfo.InvariantCulture, out double glValue) || glValue == 0) continue;
                if (rawSign == "-") glValue = -glValue;
                guideLayerUpperExtra.Add(Make(snapshot, activeTrait, trimmed, glValue, StatAffixContributionKind.Flat, "引导层数上限"));
            }
        }

        Func<double, StatAffixContribution?>? quadFactory = null;
        if (quadActive && farewellTrait is not null)
        {
            ActiveHeroTrait captured = farewellTrait;
            quadFactory = overflow => Make(
                snapshot, captured,
                $"双倍几率溢出 {Num(overflow)}%（双倍几率已达 100% 上限）→ {Num(overflow)}% 几率将双倍（×2）转为四倍（×4），相对双倍上限期望额外 ×(1 + {Num(overflow)} / 100) = 额外 +{Num(overflow)}%",
                overflow, StatAffixContributionKind.Extra, "四倍伤害");
        }

        // 冰焰·吉玛三系特性（欢愉之焰 / 冰结之心 / 冰火融合）：通用额外伤害与移速并入对应字段，
        // 其余跨计算器效果（元素额外伤害 / 敌人承伤 / 穿透 / 冰结值修正 / 转化等）由 HeroTraitEffects.Gemma 提供。
        GemmaTraitEffects? gemma = null;
        if (GemmaTraitCalculator.IsGemmaHero(snapshot) && snapshot.BaseTraitRank > 0)
        {
            gemma = GemmaTraitCalculator.BuildEffects(snapshot);
            if (gemma is not null)
            {
                if (gemma.GenericExtraContributions.Count > 0) genericExtra.AddRange(gemma.GenericExtraContributions);
                if (gemma.MoveSpeedContributions.Count > 0) moveSpeed = gemma.MoveSpeedContributions;
            }
        }

        // 神谕者·希雅两系特性（众神之化身 / 渎神）：通用额外伤害 / 减伤 / 移速 / 攻速施法速并入对应字段，
        // 其余跨计算器效果（按元素额外伤害 / 敌人腐蚀承伤 / 穿透 / 腐蚀抗性 / 免疫等）由 HeroTraitEffects.Oracle 提供。
        OracleTraitEffects? oracle = null;
        if (OracleTraitCalculator.IsOracleHero(snapshot) && snapshot.BaseTraitRank > 0)
        {
            oracle = OracleTraitCalculator.BuildEffects(snapshot, rawCaps, blessings);
            if (oracle is not null)
            {
                if (oracle.GenericExtraContributions.Count > 0) genericExtra.AddRange(oracle.GenericExtraContributions);
                if (oracle.DamageReductionContributions.Count > 0) reduction.AddRange(oracle.DamageReductionContributions);
                if (oracle.MoveSpeedContributions.Count > 0) moveSpeed = oracle.MoveSpeedContributions;
                if (oracle.SpeedContributions.Count > 0) attackAndCastSpeed = oracle.SpeedContributions;
            }
        }

        // 时空见证者·尤加「最终之人」：1320012 冷却回复速度 / 1320013 技能效果持续时间 / 1320025 移动速度计入属性行，
        // 其余节点明细（机制说明 / 追忆复苏）展示到额外伤害加成行；发条核心 / 追迹冰矢专属机制由 HomingFrostBolt 与 TangleResolver 结算。
        if (UltimateOneTraitCalculator.IsUltimateOne(snapshot) && snapshot.BaseTraitRank > 0)
        {
            ultimateOne = UltimateOneTraitCalculator.BuildEffects(snapshot);
            if (ultimateOne is not null)
            {
                if (ultimateOne.CooldownRecoveryContributions.Count > 0) cooldownRecoverySpeed = ultimateOne.CooldownRecoveryContributions;
                if (ultimateOne.SkillEffectDurationContributions.Count > 0) duration.AddRange(ultimateOne.SkillEffectDurationContributions);
                if (ultimateOne.MoveSpeedContributions.Count > 0) moveSpeed = ultimateOne.MoveSpeedContributions;
            }
        }

        // 猫眼 艾瑞卡「电光猫影 / 寻仇之刺」：麻痹效果 / 移动速度 / 攻击伤害 / 攻击速度 / 攻击暴击值 / 额外伤害按各自属性行注入，
        // 其余节点明细登记到额外伤害加成行。
        if ((snapshot.IsLightningShadow || snapshot.IsVendettasSting) && snapshot.BaseTraitRank > 0)
        {
            erica = EricaTraitCalculator.BuildEffects(snapshot, blessings);
            if (erica is not null)
            {
                if (erica.ParalysisEffectContributions.Count > 0) paralysisEffect = erica.ParalysisEffectContributions;
                if (erica.MoveSpeedContributions.Count > 0) moveSpeed = erica.MoveSpeedContributions;
                if (erica.GenericExtraDamageContributions.Count > 0) genericExtra.AddRange(erica.GenericExtraDamageContributions);
                if (erica.AttackDamageContributions.Count > 0) attackDamageExtra = erica.AttackDamageContributions;
                if (erica.AttackSpeedContributions.Count > 0) attackSpeed = erica.AttackSpeedContributions;
                if (erica.AttackCritChanceContributions.Count > 0) attackCrit = erica.AttackCritChanceContributions;
                if (erica.SummaryContributions.Count > 0) extraOnly.AddRange(erica.SummaryContributions);
            }
        }

        // 时空见证者·尤加「时空幻象」：人造月亮冷却回复速度、我成幻象了移动速度、我没蓝了通用额外伤害与机制说明；
        // 幻象施法频率 / 伤害倍率由 SpacetimeIllusionTraitCalculator.Resolve 结算并在 DpsCalculator 中叠加到总 DPS。
        if (SpacetimeIllusionTraitCalculator.IsSpacetimeIllusion(snapshot) && snapshot.BaseTraitRank > 0)
        {
            illusion = SpacetimeIllusionTraitCalculator.BuildEffects(snapshot);
            if (illusion is not null)
            {
                if (illusion.CooldownRecoveryContributions.Count > 0) cooldownRecoverySpeed = illusion.CooldownRecoveryContributions;
                if (illusion.MoveSpeedContributions.Count > 0) moveSpeed = illusion.MoveSpeedContributions;
                if (illusion.GenericExtraDamageContributions.Count > 0) genericExtra.AddRange(illusion.GenericExtraDamageContributions);
                if (illusion.SummaryContributions.Count > 0) extraOnly.AddRange(illusion.SummaryContributions);
            }
        }

        // 汐语·赛琳娜「与海潮同歌 / 与深海共舞」：高歌减速 / 地面蓄能回复速度 / 魔力封印补偿 / 机制说明；
        // 海潮效果倍率与承伤加成由 SelenaTraitCalculator.ResolveTide 在属性行结算后计算并传入 DpsCalculator / DotDamageCalculator。
        IReadOnlyList<StatAffixContribution> selenaGroundRecovery = None;
        IReadOnlyList<StatAffixContribution> selenaManaSeal = None;
        if ((snapshot.IsTideSong || snapshot.IsDeepDance) && snapshot.BaseTraitRank > 0)
        {
            selena = SelenaTraitCalculator.BuildEffects(snapshot);
            if (selena is not null)
            {
                if (selena.GroundChargeRecoveryContributions.Count > 0)
                    selenaGroundRecovery = selena.GroundChargeRecoveryContributions;
                if (selena.ManaSealCompensationContributions.Count > 0)
                    selenaManaSeal = selena.ManaSealCompensationContributions;
                if (selena.AttackAndCastSpeedContributions.Count > 0)
                    attackAndCastSpeed = attackAndCastSpeed.Concat(selena.AttackAndCastSpeedContributions).ToList();
                if (selena.MoveSpeedContributions.Count > 0)
                    moveSpeed = moveSpeed.Concat(selena.MoveSpeedContributions).ToList();
                if (selena.SummaryContributions.Count > 0)
                    extraOnly.AddRange(selena.SummaryContributions);
            }
        }

        return new HeroTraitEffects(
            caps,
            genericExtra,
            extraOnly,
            doubleChance,
            defenseExtra,
            skillRange,
            duration,
            cooldown,
            quadFactory,
            grantsDamageLucky,
            damageLuckySource,
            moveSpeedPercent: moveSpeed,
            attackCritChancePercent: attackCrit,
            spellCritChancePercent: spellCrit,
            damageReduction: reduction,
            statusHitReduction: statusHitReduction,
            attackSpeedPercent: attackSpeed,
            attackDamageExtra: attackDamageExtra,
            maxLifeExtra: maxLifeExtra,
            projectileCountBonus: projectileCount,
            groundChargePerStackPercent: groundChargePerStack,
            guideLayerUpperExtra: guideLayerUpperExtra,
            gemma: gemma,
            oracle: oracle,
            attackAndCastSpeedPercent: attackAndCastSpeed,
            ultimateOne: ultimateOne,
            cooldownRecoverySpeedPercent: cooldownRecoverySpeed,
            erica: erica,
            paralysisEffectContributions: paralysisEffect,
            illusion: illusion,
            selena: selena,
            groundChargeRecoverySpeedPercent: selenaGroundRecovery,
            manaSealCompensationPercent: selenaManaSeal);
    }

    /// <summary>
    /// 英雄特性「+N 引导层数上限 / 引导上限」整行（2027-01-01 第四批补充）：
    /// 支持「+1 引导层数上限」「引导层数上限 +1」两种写法，整行匹配（条件文本「每有 +1 引导层数上限或下限…」不计入）。
    /// </summary>
    private static readonly Regex GuideLayerUpperTraitRegex = new(
        @"^(?:(?<sign1>[+-])?\s*(?<n1>\d+(?:\.\d+)?)\s*引导(?:层数)?上限|引导(?:层数)?上限\s*[：:]?\s*(?<sign2>[+-])?\s*(?<n2>\d+(?:\.\d+)?))\s*[。；;]?$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>「地面技能每消耗 1 地面蓄能提供的伤害加成提高至 N%」（与深海共舞 · 基础特性 Lv.5 人造月亮）。</summary>
    private static readonly Regex GroundChargePerStackRegex = new(
        @"地面技能每消耗\s*1\s*地面蓄能提供的伤害加成提高至\s*(?<n>\d+(?:\.\d+)?)\s*%",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static bool HasActiveTrait(HeroTraitSnapshot snapshot, string traitId)
    {
        foreach (ActiveHeroTrait active in snapshot.ActiveTraits)
        {
            if (active.Trait.Id == traitId)
            {
                return true;
            }
        }

        return false;
    }

    private static IReadOnlyList<string> LinesOf(ActiveHeroTrait active) => active.Trait.LinesAt(active.Rank);

    private static string? FindLine(ActiveHeroTrait active, string keyword)
    {
        foreach (string line in LinesOf(active))
        {
            if (line.Contains(keyword, StringComparison.Ordinal))
            {
                return line;
            }
        }

        return null;
    }

    private static StatAffixContribution Make(
        HeroTraitSnapshot snapshot,
        ActiveHeroTrait active,
        string explanation,
        double value,
        StatAffixContributionKind kind,
        string customLabel = "特性")
        => new(
            TraitSourceTab,
            snapshot.HeroTitle,
            TraitSourceBadge,
            active.Trait.IsBase ? "基础" : $"{active.Trait.RequiredLevel} 级",
            $"Lv.{active.Rank}",
            active.Trait.Name,
            explanation,
            kind,
            value,
            1,
            customLabel);

    private static double? ExtractNumber(string text, string pattern)
    {
        Match match = Regex.Match(text, pattern, RegexOptions.CultureInvariant, RegexTimeout);
        if (!match.Success || !match.Groups[1].Success)
        {
            return null;
        }

        return double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
            ? value
            : null;
    }

    private static int? ExtractInt(string text, string pattern)
    {
        Match match = Regex.Match(text, pattern, RegexOptions.CultureInvariant, RegexTimeout);
        if (!match.Success || !match.Groups[1].Success)
        {
            return null;
        }

        return int.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
            ? value
            : null;
    }

    private static string Num(double value)
        => (Math.Abs(value) < 1e-9 ? 0 : value).ToString("0.##", CultureInfo.InvariantCulture);

    private static string Signed(double value)
        => (value > 1e-9 ? "+" : string.Empty) + Num(value);
}
