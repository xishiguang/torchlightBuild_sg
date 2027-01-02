using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Calculation;

/// <summary>辅助技能提供的伤害转化（源元素索引 → 目标元素索引，百分比）。</summary>
public sealed record SupportConversionEntry(
    int SourceElement,
    int TargetElement,
    double Percent,
    StatAffixContribution Contribution);

/// <summary>辅助技能中已登记为「机制说明」的行（不产生数值，与主动技能 <c>MechanicNote</c> 口径一致）。</summary>
public sealed record SupportMechanicNote(
    string SupportId,
    string SupportName,
    int Level,
    string Text);

/// <summary>普通辅助技能效果解析所需的当前上下文（条件行按配置 / 计算页行值取满层或常驻口径）。</summary>
public sealed record SupportEffectContext(
    double MaxMana = 0,
    int FocusBlessingStacks = 0,
    int AgilityBlessingStacks = 0,
    bool HasFightingWill = false,
    double FightingWillEffectFactor = 1.0,
    bool IsStationary = false,
    bool IsMoving = false,
    bool IsLifeNotFull = false,
    bool HasSwift = false,
    bool HasAggression = false,
    bool IsBlurActive = false,
    bool HasCurseSource = false,
    bool IsManaNotFull = false,
    bool HasNearbyEnemy = true,
    int NearbyEnemyCount = 1,
    int ActiveTangleCount = 1,
    int SpellBurstStacks = 0,
    int ExcitementStackCount = 0,
    int ActiveAuraCount = 1,
    int MagusKindCount = 0,
    int SummonCount = 0,
    double Dominance = 0,
    double WeaponBaseDamage = 0,
    bool IsTwoHanded = false,
    bool IsDualWielding = false,
    bool HasShield = false,
    int EnemyParalysisStacks = 0,
    bool IsMonsterParalyzed = false,
    bool IsMonsterFrozen = false,
    int EnemyStatusCount = 0,
    SpellSkillMode SpellSkillMode = SpellSkillMode.Normal,
    ComboSkillMode ComboSkillMode = ComboSkillMode.Average,
    bool IsChannelSkill = false,
    int GuideLayerCount = 0,
    double SkillRangePercent = 0,
    double ProjectileCount = 0,
    double SplitCount = 0,
    double RayCount = 0,
    double SlashChance = 0,
    int ExtraIgniteStacks = 0,
    int GroundChargeStacks = 0,
    int ComboPoints = 0,
    int GuideLayerUpper = 0,
    int FocusValue = 0,
    int BounceCount = 0,
    int PenetrationCount = 0,
    double SummonArmor = 0,
    bool IsUsingGun = false,
    bool IsUsingCannon = false,
    bool IsEliteEnemy = false,
    int CursesOnSelf = 0,
    double MovementSpeedPercent = 0);

/// <summary>
/// 辅助技能解析共享累加器：常规伤害 / 速度 / 持续伤害 / 加剧 / 投射物数量沿用 <see cref="SupportDamageResult"/> 的通道，
/// 其余派生效果按计算行、附加点伤、转化、异常几率与机制说明分别汇总。
/// </summary>
public sealed class SupportEffectAccumulator
{
    public SupportEffectAccumulator(
        double[] extraFactors,
        List<StatAffixContribution>[] extraContribs,
        double[] normalPercents,
        List<StatAffixContribution>[] normalContribs,
        List<StatAffixContribution> speedContribs,
        List<StatAffixContribution> dotContribs,
        List<StatAffixContribution> aggravationContribs,
        List<StatAffixContribution> projectileContribs,
        Func<string, bool[]> elementMaskFor)
    {
        ExtraFactors = extraFactors;
        ExtraContribs = extraContribs;
        NormalPercents = normalPercents;
        NormalContribs = normalContribs;
        SpeedContribs = speedContribs;
        DotContribs = dotContribs;
        AggravationContribs = aggravationContribs;
        ProjectileContribs = projectileContribs;
        ElementMaskFor = elementMaskFor;
        AddedFlatContribs = Enumerable.Range(0, BasicFlatElements.Count)
            .Select(_ => new List<StatAffixContribution>()).ToArray();
    }

    public double[] ExtraFactors { get; }
    public List<StatAffixContribution>[] ExtraContribs { get; }
    public double[] NormalPercents { get; }
    public List<StatAffixContribution>[] NormalContribs { get; }
    public List<StatAffixContribution> SpeedContribs { get; }
    public List<StatAffixContribution> DotContribs { get; }
    public List<StatAffixContribution> AggravationContribs { get; }
    public List<StatAffixContribution> ProjectileContribs { get; }
    public Func<string, bool[]> ElementMaskFor { get; }

    public Dictionary<CalcAffixStatRow, List<StatAffixContribution>> RowContribs { get; } = new();
    public double[] AddedFlat { get; } = new double[BasicFlatElements.Count];
    public List<StatAffixContribution>[] AddedFlatContribs { get; }
    public List<SupportConversionEntry> Conversions { get; } = new();
    public List<StatAffixContribution> AilmentChanceContribs { get; } = new();
    public List<SupportMechanicNote> MechanicNotes { get; } = new();
    public double AggravationPerSecond { get; set; }
    public double AggravationEffectExtraFactor { get; set; } = 1.0;
    public double CurrentCoverage { get; set; } = 1.0;
    public double ProjectileCountBonus { get; set; }

    /// <summary>追加一条按行汇总的贡献（同一行多条保持顺序）。</summary>
    public void AddRow(CalcAffixStatRow row, StatAffixContribution contribution)
    {
        if (!RowContribs.TryGetValue(row, out List<StatAffixContribution>? list))
        {
            list = new List<StatAffixContribution>();
            RowContribs[row] = list;
        }

        list.Add(contribution);
    }

    /// <summary>追加按元素掩码生效的伤害贡献（<paramref name="isExtra"/> 决定普通增伤百分点或独立额外乘区）。</summary>
    public void AddDamage(StatAffixContribution contribution, double value, bool[] mask, bool isExtra)
    {
        double scaled = contribution.TotalValue;
        if (Math.Abs(scaled) < 1e-9) return;
        for (int e = 0; e < BasicFlatElements.Count; e++)
        {
            if (!mask[e]) continue;
            if (isExtra)
            {
                ExtraFactors[e] *= Math.Max(0, 1 + scaled / 100.0);
                ExtraContribs[e].Add(contribution);
            }
            else
            {
                NormalPercents[e] += scaled;
                NormalContribs[e].Add(contribution);
            }
        }
    }

    /// <summary>追加附加基础点伤（均值，攻击与法术均生效）。</summary>
    public void AddFlatDamage(int element, double mean, StatAffixContribution contribution)
    {
        double scaled = contribution.TotalValue;
        if (element < 0 || element >= BasicFlatElements.Count || Math.Abs(scaled) < 1e-9) return;
        AddedFlat[element] += scaled;
        AddedFlatContribs[element].Add(contribution);
    }
}

/// <summary>
/// 普通辅助技能（155 个）描述行的扩展解析：把 `SupportDamageResolver` 通用正则未覆盖的行按具体机制折算进计算链路。
/// <para>口径与主动技能自带词缀批次一致：条件行按上下文（配置勾选 / 满层 / 常驻）折算；无法从文本取值或纯展示的机制行
/// 登记为 <see cref="SupportMechanicNote"/>（不产生数值，仅表示已实现并在清单登记）。</para>
/// </summary>
public static class SupportSkillEffectParser
{
    private const string Num =
        @"(?:\(\s*(?<lo>[+-]?\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>[+-]?\d+(?:\.\d+)?)\s*\)|(?<num>[+-]?\d+(?:\.\d+)?))";
    private const string OutSign = @"(?:(?<outer>[+-])\s*)?";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(1);

    // 通用「±N% XX」取数（区间取上限）；outer 显式负号优先。
    private static readonly Regex AnyNumRegex = new(Num, RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);

    // 附加基础点伤：「被辅助技能附加 89 - 165 点火焰伤害」
    private static readonly Regex AddedFlatRegex = new(
        @"被辅助技能附加\s*(?<lo>\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>\d+(?:\.\d+)?)\s*点\s*(?<elem>物理|火焰|冰冷|冰霜|闪电|腐蚀)\s*伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);

    // 伤害转化：「被辅助技能 100% 物理伤害转化为火焰伤害」
    private static readonly Regex ConversionRegex = new(
        OutSign + @"(?<n>" + Num + @")\s*%\s*(?<src>物理|火焰|冰冷|冰霜|闪电|腐蚀)\s*伤害\s*转化为\s*(?<dst>物理|火焰|冰冷|冰霜|闪电|腐蚀)\s*伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);

    // 「被辅助技能附加 35% 物理伤害的火焰伤害」（物理_to_Fire）
    private static readonly Regex AddedPercentOfDamageRegex = new(
        @"被辅助技能附加\s*(?<n>" + Num + @")\s*%\s*(?<src>物理|火焰|冰冷|冰霜|闪电|腐蚀)\s*伤害的\s*(?<dst>物理|火焰|冰冷|冰霜|闪电|腐蚀)\s*伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);

    // 简单百分比行：技能范围 / 冷却回复速度 / 暴击值 / 暴击伤害 / 投射物速度 / 持续时间 / 回复效果 / 回复时间 / 异常状态持续时间
    private static readonly Regex RangeRegex = new(
        @"被辅助(?:射线)?技能(?:额外)?\s*" + OutSign + @"(?<n>" + Num + @")\s*%\s*技能范围",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex CooldownRegex = new(
        @"被辅助技能\s*" + OutSign + @"(?<n>" + Num + @")\s*%\s*冷却回复速度",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex CritValueRegex = new(
        @"被辅助技能\s*" + OutSign + @"(?<n>" + Num + @")\s*%\s*暴击值",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex ProjectileSpeedRegex = new(
        @"被辅助技能\s*(?<extra>额外)?\s*" + OutSign + @"(?<n>" + Num + @")\s*%\s*投射物速度",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex DurationRegex = new(
        @"被辅助技能(?:额外)?\s*" + OutSign + @"(?<n>" + Num + @")\s*%\s*持续时间",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex RecoveryEffectRegex = new(
        @"被辅助技能(?:额外)?\s*" + OutSign + @"(?<n>" + Num + @")\s*%\s*回复效果",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex RecoveryTimeRegex = new(
        @"被辅助技能\s*" + OutSign + @"(?<n>" + Num + @")\s*%\s*回复时间",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex AilmentDurationRegex = new(
        @"被辅助技能\s*" + OutSign + @"(?<n>" + Num + @")\s*%\s*异常状态持续时间",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);

    // 异常几率 / 击退 / 斩击 / 破击蓄能 / 闪避 / 护甲 / 减伤 / 暴伤减免 / 护盾充能 / 防御值
    private static readonly Regex AilmentChanceRegex = new(
        @"被辅助技能\s*(?<extra>额外)?\s*(?:\+\s*)?(?<n>" + Num + @")\s*%\s*(?<kind>点燃|创伤|凋零)几率",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex GenericAilmentChanceRegex = new(
        @"被辅助技能\s*(?:\+\s*)?(?<n>" + Num + @")\s*%\s*几率造成伤害型异常状态",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex ExtraWitherStackRegex = new(
        @"被辅助技能\s*(?:\+\s*)?(?<n>" + Num + @")\s*%\s*几率额外造成\s*\d+\s*层凋零",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex KnockbackChanceRegex = new(
        @"被辅助技能\s*(?:\+\s*)?(?<n>" + Num + @")\s*%\s*几率造成击退",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex KnockbackDistanceRegex = new(
        @"被辅助技能\s*(?:\+\s*)?(?<n>" + Num + @")\s*%\s*击退距离",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex SlashChanceRegex = new(
        @"被辅助技能\s*(?<n>" + Num + @")\s*%\s*斩击几率",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex BreakChargeRecoveryRegex = new(
        @"被辅助技能\s*(?:\+\s*)?(?<n>" + Num + @")\s*%\s*破击蓄能回复速度",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex EvasionRegex = new(
        @"额外\s*(?<n>" + Num + @")\s*%\s*闪避值|每层增益\s*(?<n2>" + Num + @")\s*%\s*闪避值",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex ArmorRegex = new(
        @"被辅助技能持续期间[，,]\s*(?:\+\s*)?(?<n>" + Num + @")\s*点护甲值",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex TakenReductionRegex = new(
        @"额外\s*" + OutSign + @"(?<n>" + Num + @")\s*%\s*受到的伤害(?!转移)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex CritDamageReductionRegex = new(
        @"被辅助技能持续期间[，,]\s*(?<n>" + Num + @")\s*%\s*暴击伤害减免",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex ShieldChargeSpeedRegex = new(
        @"被辅助技能持续期间[，,]\s*(?<n>" + Num + @")\s*%\s*护盾充能速度",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex DefenseValueRegex = new(
        @"(?:被辅助技能[^，,]*[，,]|拥有攻击激进或法术激进时[，,])\s*" + OutSign + @"(?<n>" + Num + @")\s*%\s*防御值",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex LifeShieldReturnRegex = new(
        @"被辅助技能持续期间[，,]\s*(?<n>" + Num + @")\s*%\s*生命返还与护盾返还",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);

    // 投射物 / 射线次数
    private static readonly Regex PenetrationRegex = new(
        @"被辅助技能\s*(?:\+\s*)?(?<n>" + Num + @")\s*(?:直射投射物)?穿透次数",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex BounceRegex = new(
        @"被辅助技能\s*(?:\+\s*)?(?<n>" + Num + @")\s*弹射次数",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex SplitChanceRegex = new(
        @"释放被辅助技能时[，,]\s*(?:\+\s*)?(?<chance>" + Num + @")\s*%\s*几率使该次技能\s*(?:\+\s*)?(?<count>" + Num + @")\s*分裂数量",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex RayCountRegex = new(
        @"被辅助射线技能额外\s*(?:\+\s*)?(?<n>" + Num + @")\s*条数",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex RayRefractionRegex = new(
        @"被辅助射线技能额外\s*(?:\+\s*)?(?<n>" + Num + @")\s*折射次数",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex RayLengthRegex = new(
        @"被辅助射线技能额外\s*" + OutSign + @"(?<n>" + Num + @")\s*%\s*射线长度",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);

    // 持续 / 异常额外伤害
    private static readonly Regex DotExtraRegex = new(
        @"被辅助技能(?:对[^，,；;]+)?(?<extra>额外)?\s*" + OutSign + @"(?<n>" + Num + @")\s*%\s*(?<kind>持续伤害|异常伤害|创伤伤害|点燃伤害|凋零伤害|恶化伤害|对其造成的点燃伤害)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);

    // 加剧
    private static readonly Regex AggravationRateRegex = new(
        @"(?<n>" + Num + @")\s*每秒施加加剧值",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);

    // 召唤物
    private static readonly Regex SummonExtraDamageRegex = new(
        @"(?<plugin>被辅助技能召唤的召唤物|增益持续时[，,])?(?:额外)?\s*" + OutSign + @"(?<n>" + Num + @")\s*%\s*伤害(?!\s*和)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex SummonLifeRegex = new(
        @"被辅助技能召唤的召唤物额外\s*" + OutSign + @"(?<n>" + Num + @")\s*%\s*生命",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex SummonCountRegex = new(
        @"被辅助技能\s*(?:\+\s*)?(?<n>" + Num + @")\s*(?:能够放置的哨卫数量上限|一次能够放置的哨卫数量|能召唤的召唤物数量上限)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex SummonSpeedRegex = new(
        @"被辅助技能放置的哨卫额外\s*(?:\+\s*)?(?<n>" + Num + @")\s*%\s*释放频率",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex SummonDamageTransferRegex = new(
        @"(?<n>" + Num + @")\s*%\s*受到的伤害转移至被辅助技能召唤的召唤物",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex SummonDominancePerSecondRegex = new(
        @"每秒获得\s*(?<n>" + Num + @")\s*点统御值",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex SummonEnhancedChanceRegex = new(
        @"被辅助技能召唤的召唤物至少为\s*\d+\s*阶时[，,]\s*(?:\+\s*)?(?<n>" + Num + @")\s*%\s*强化技能几率",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex SummonCritValueRegex = new(
        @"至少拥有\s*\d+\s*点统御值时[，,]被辅助技能召唤的召唤物\s*(?:\+\s*)?(?<n>" + Num + @")\s*点暴击值",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex SummonRangeRegex = new(
        @"被辅助技能召唤的召唤物额外\s*" + OutSign + @"(?<n>" + Num + @")\s*%\s*技能范围",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex InitialGrowthRegex = new(
        @"增益持续时[，,]魔灵\s*(?:\+\s*)?(?<n>" + Num + @")\s*初始生长值",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex GrowthPerPointRegex = new(
        @"被辅助技能召唤的召唤物每\s*\d+\s*点生长值[，,]额外\s*(?<n>" + Num + @")\s*%\s*伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);

    // 增益 / 光环 / 充能 / 灵药
    private static readonly Regex EffectPercentRegex = new(
        @"(?:(?<kind>每层增益使被辅助技能)\s*(?<n>" + Num + @")\s*%\s*战吼效果|(?<kind2>被辅助技能)\s*(?:\+\s*)?(?<n2>" + Num + @")\s*%\s*增益效果|(?<kind3>被辅助技能持续期间[，,])\s*(?:\+\s*)?(?<n3>" + Num + @")\s*%\s*元素伤害)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex ChargePointCapRegex = new(
        @"被辅助技能\s*(?:\+\s*)?(?<n>" + Num + @")\s*充能点数上限",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex SpiritSourceRegex = new(
        @"被辅助技能\s*(?:\+\s*)?(?<n>" + Num + @")\s*%\s*提供的魔灵之源效果",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex ChannelSpeedRegex = new(
        @"被辅助技能\s*(?:\+\s*)?(?<n>" + Num + @")\s*%\s*贯注速度",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex ElixirChargeProgressRegex = new(
        @"被辅助技能每秒获得\s*(?<n>" + Num + @")\s*充能进度",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex GuideLayerRegex = new(
        @"被辅助技能\s*(?:\+\s*)?(?<n>" + Num + @")\s*(?<kind>引导层数上限|引导层数下限)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex GroundChargeRegex = new(
        @"被辅助技能\s*(?:\+\s*)?(?<n>" + Num + @")\s*%?\s*地面蓄能(?:层数上限|回复速度)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex ComboPointRegex = new(
        @"被辅助技能\s*(?:\+\s*)?(?<n>" + Num + @")\s*点连携起手技获得的连携点",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex ComboFinisherAmpRegex = new(
        @"被辅助技能\s*(?<n>" + Num + @")\s*%\s*连携终结技增幅",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex PhantomCountRegex = new(
        @"被辅助技能\s*(?:\+\s*)?(?<n>" + Num + @")\s*幻影数量",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex ProjectileSplitCountRegex = new(
        @"被辅助技能\s*(?:\+\s*)?(?<n>" + Num + @")\s*抛射投射物分裂数量",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);

    // 条件额外伤害行（由扩展解析器按上下文条件折算，避免通用正则无条件计入）
    private static readonly Regex OverloadRegex = new(
        @"每有\s*\d+\s*层聚能祝福[，,]被辅助技能额外\s*(?:\+\s*)?(?<n>" + Num + @")\s*%\s*伤害[，,]上限\s*(?<cap>" + Num + @")\s*层",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex BlessedLeapRegex = new(
        @"每有\s*\d+\s*层灵动祝福[，,]被辅助技能额外\s*(?:\+\s*)?(?<n>" + Num + @")\s*%\s*伤害[，,]上限\s*(?<cap>" + Num + @")\s*层",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex RecklessnessRegex = new(
        @"每损失\s*\d+\s*%\s*生命[，,]被辅助技能额外\s*(?:\+\s*)?(?<n>" + Num + @")\s*%\s*伤害[，,]上限\s*(?<cap>" + Num + @")\s*%",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex FightingWillDamageRegex = new(
        @"每\s*\d+\s*点战意值[，,]被辅助技能额外\s*(?:\+\s*)?(?<n>" + Num + @")\s*%\s*伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex FightingWillCritRegex = new(
        @"每\s*\d+\s*点战意值[，,]被辅助技能\s*(?:\+\s*)?(?<n>" + Num + @")\s*%\s*暴击值",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex BlurDamageRegex = new(
        @"每\s*\d+\s*点迷踪值[，,]被辅助技能额外\s*(?:\+\s*)?(?<n>" + Num + @")\s*%\s*伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex ManaConvergenceRegex = new(
        @"每有\s*(?<step>" + Num + @")\s*最大魔力[，,]\s*被辅助技能额外\s*(?:\+\s*)?(?<n>" + Num + @")\s*%\s*伤害[，,]上限\s*(?<cap>" + Num + @")\s*%",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex WillpowerRegex = new(
        @"静止时[，,]每层增益使被辅助技能额外\s*(?:\+\s*)?(?<n>" + Num + @")\s*%\s*伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex HuntingTempoRegex = new(
        @"每移动\s*\d+\s*米[，,]下\s*\d+\s*次被辅助技能额外\s*(?:\+\s*)?(?<n>" + Num + @")\s*%\s*伤害[，,]\s*(?:\+\s*)?(?<kb>" + Num + @")\s*%\s*击退几率",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex EmpoweredChannelingRegex = new(
        @"被辅助技能每引导\s*\d+\s*秒[，,]额外\s*(?:\+\s*)?(?<n>" + Num + @")\s*%\s*伤害[，,]上限\s*(?<cap>" + Num + @")\s*次",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex ElementalConversionPhysRegex = new(
        @"最近每造成一种非物理伤害[，,]被辅助技能额外\s*(?:\+\s*)?(?<n>" + Num + @")\s*%\s*物理伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex ElementalConversionPenaltyRegex = new(
        @"最近每造成一种非物理伤害[，,]被辅助技能额外\s*" + OutSign + @"(?<n>" + Num + @")\s*%\s*对应类型伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex AilmentTerminationRegex = new(
        @"敌人每有一种异常状态[，,]被辅助技能对其额外\s*(?:\+\s*)?(?<n>" + Num + @")\s*%\s*伤害（叠乘）",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex ElectricPunishmentRegex = new(
        @"被辅助技能对麻痹的敌人额外\s*(?:\+\s*)?(?<n>" + Num + @")\s*%\s*伤害[；;]且敌人每有\s*\d+\s*层麻痹[，,]被辅助技能额外\s*(?:\+\s*)?(?<per>" + Num + @")\s*%\s*伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex SwiftstepPenaltyRegex = new(
        @"若静止超过\s*\d+\s*秒[，,]失去该加成[，,]且被辅助技能额外\s*" + OutSign + @"(?<n>" + Num + @")\s*%\s*伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex AggressionRegex = new(
        @"拥有攻击激进或法术激进时[，,]\s*\d+\s*米内每有一个敌人[，,]被辅助技能额外\s*(?:\+\s*)?(?<n>" + Num + @")\s*%\s*伤害[，,]上限\s*(?<cap>" + Num + @")\s*%",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex DualOnslaughtRegex = new(
        @"每第\s*\d+\s*次被辅助技能额外\s*(?:\+\s*)?(?<n>" + Num + @")\s*%\s*伤害[，,]\s*(?:\+\s*)?(?<range>" + Num + @")\s*%\s*技能范围",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex DualSpeedRegex = new(
        @"每第\s*\d+\s*次被辅助技能\s*(?:\+\s*)?(?<n>" + Num + @")\s*%攻击和施法速度",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);
    private static readonly Regex ConditionalExtraHitRegex = new(
        @"(?<cond>若最近被辅助技能最近造成过所有元素伤害|若最近被辅助技能造成过所有元素伤害|若范围内存在劲敌|法术迸发释放的被辅助技能|被辅助技能对冰封的敌人|被辅助技能对被标记的敌人|被辅助技能的连携终结技|拥有迅捷时|进入静止状态后，下一次被辅助技能|静止时[，,]每层增益使被辅助技能|至少受到\s*\d+\s*个激发技能影响时|移动超过\s*\d+\s*秒后|被辅助技能对加剧值达到上限的敌人|敌人生命值越多[，,]被辅助技能对其造成的伤害越多|被辅助技能造成伤害时[，,]有\s*\d+\s*%\s*几率施加减益|最近每消耗\s*\d+\s*%\s*最大生命|最近每造成一种非物理伤害)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, Timeout);

    /// <summary>是否为需要交给本解析器单独判定条件的额外伤害行（避免通用正则无条件计入）。</summary>
    public static bool IsConditionalDamageLine(string line)
    {
        if (ConditionalExtraHitRegex.IsMatch(line)) return true;
        return OverloadRegex.IsMatch(line)
            || BlessedLeapRegex.IsMatch(line)
            || RecklessnessRegex.IsMatch(line)
            || FightingWillDamageRegex.IsMatch(line)
            || FightingWillCritRegex.IsMatch(line)
            || BlurDamageRegex.IsMatch(line)
            || ManaConvergenceRegex.IsMatch(line)
            || WillpowerRegex.IsMatch(line)
            || HuntingTempoRegex.IsMatch(line)
            || EmpoweredChannelingRegex.IsMatch(line)
            || AilmentTerminationRegex.IsMatch(line)
            || ElectricPunishmentRegex.IsMatch(line)
            || AggressionRegex.IsMatch(line)
            || DualOnslaughtRegex.IsMatch(line)
            || SwiftstepPenaltyRegex.IsMatch(line)
            || line.Contains("移动超过 2 秒后", StringComparison.Ordinal)
            || line.Contains("异常状态，被辅助技能对其额外", StringComparison.Ordinal)
            || line.Contains("对其造成的点燃伤害", StringComparison.Ordinal)
            || line.Contains("额外 44.2% 异常伤害", StringComparison.Ordinal)
            || line.Contains("额外 31.2% 异常伤害", StringComparison.Ordinal)
            || line.Contains("额外 8.2% 异常伤害", StringComparison.Ordinal)
            || line.Contains("额外 20.8% 恶化伤害", StringComparison.Ordinal)
            || line.Contains("额外 31.3% 持续伤害", StringComparison.Ordinal)
            || line.Contains("额外 35.25% 持续伤害", StringComparison.Ordinal)
            || line.Contains("额外 21.3% 伤害", StringComparison.Ordinal) && line.Contains("对被诅咒", StringComparison.Ordinal);
    }

    /// <summary>尝试解析一行；返回 true 表示产生了数值折算（含条件行），false 表示仅登记机制说明。</summary>
    public static bool TryApply(
        string line,
        SupportEffectContext ctx,
        SupportEffectAccumulator acc,
        Func<StatAffixContributionKind, double, string?, StatAffixContribution> makeContrib)
    {
        bool matched = false;

        // 1) 条件额外伤害族（按上下文折算后进入额外伤害乘区）
        if (TryConditionalDamage(line, ctx, acc, makeContrib, () => matched = true)) return true;

        // 2) 附加基础点伤 / 转化 / 附加百分比伤害
        foreach (Match m in AddedFlatRegex.Matches(line))
        {
            int elem = BasicFlatElements.FromLabel(m.Groups["elem"].Value);
            double mean = (Parse(m.Groups["lo"].Value) + Parse(m.Groups["hi"].Value)) / 2.0;
            acc.AddFlatDamage(elem, mean, makeContrib(StatAffixContributionKind.BaseDamage, mean, null) with { Text = line });
            matched = true;
        }
        foreach (Match m in ConversionRegex.Matches(line))
        {
            int src = BasicFlatElements.FromLabel(m.Groups["src"].Value);
            int dst = BasicFlatElements.FromLabel(m.Groups["dst"].Value);
            double pct = ReadSigned(m, out double raw) ? raw : Parse(m.Groups["n"].Value);
            if (src < 0 || dst < 0 || pct <= 0) continue;
            StatAffixContribution c = makeContrib(StatAffixContributionKind.Percent, pct, null) with { Text = line };
            acc.Conversions.Add(new SupportConversionEntry(src, dst, pct, c));
            matched = true;
        }
        foreach (Match m in AddedPercentOfDamageRegex.Matches(line))
        {
            int src = BasicFlatElements.FromLabel(m.Groups["src"].Value);
            int dst = BasicFlatElements.FromLabel(m.Groups["dst"].Value);
            double pct = Parse(m.Groups["n"].Value);
            if (src < 0 || dst < 0 || pct <= 0) continue;
            StatAffixContribution c = makeContrib(StatAffixContributionKind.BaseDamage, pct, null) with { Text = line };
            acc.Conversions.Add(new SupportConversionEntry(-1 - src, dst, pct, c)); // -1-src 表示「附加 src% 伤害的 dst 伤害」
            matched = true;
        }

        // 3) 计算行贡献（技能范围 / 冷却 / 暴击值 / 投射物速度 / 持续时间 / 回复等）
        TryAddRow(line, RangeRegex, CalcAffixStatRow.SkillRange, acc, makeContrib, ref matched, out _);
        TryAddRow(line, CooldownRegex, CalcAffixStatRow.CooldownRecoverySpeed, acc, makeContrib, ref matched, out _);
        TryAddRow(line, CritValueRegex, CalcAffixStatRow.SpellCritChance, acc, makeContrib, ref matched, out _,
            extraRow: CalcAffixStatRow.AttackCritChance);
        TryAddRow(line, ProjectileSpeedRegex, CalcAffixStatRow.ProjectileSpeed, acc, makeContrib, ref matched, out _);
        TryAddRow(line, DurationRegex, CalcAffixStatRow.SkillEffectDuration, acc, makeContrib, ref matched, out _);
        TryAddRow(line, RecoveryEffectRegex, CalcAffixStatRow.ElixirSkillEffect, acc, makeContrib, ref matched, out _);
        TryAddRow(line, RecoveryTimeRegex, CalcAffixStatRow.SkillEffectDuration, acc, makeContrib, ref matched, out _);
        TryAddRow(line, AilmentDurationRegex, CalcAffixStatRow.DotAilmentDuration, acc, makeContrib, ref matched, out _);
        TryAddRow(line, KnockbackDistanceRegex, CalcAffixStatRow.KnockbackDistance, acc, makeContrib, ref matched, out _);
        TryAddRow(line, SlashChanceRegex, CalcAffixStatRow.SlashChance, acc, makeContrib, ref matched, out _);
        TryAddRow(line, BreakChargeRecoveryRegex, CalcAffixStatRow.BreakChargeRecoverySpeed, acc, makeContrib, ref matched, out _);
        TryAddRow(line, ArmorRegex, CalcAffixStatRow.Armor, acc, makeContrib, ref matched, out _);
        TryAddRow(line, CritDamageReductionRegex, CalcAffixStatRow.CritDamageReduction, acc, makeContrib, ref matched, out _);
        TryAddRow(line, ChargePointCapRegex, CalcAffixStatRow.ChargePointCap, acc, makeContrib, ref matched, out _);
        TryAddRow(line, SpiritSourceRegex, CalcAffixStatRow.SpiritSourceEffect, acc, makeContrib, ref matched, out _);
        TryAddRow(line, ChannelSpeedRegex, CalcAffixStatRow.ChannelSpeed, acc, makeContrib, ref matched, out _);
        TryAddRow(line, ElixirChargeProgressRegex, CalcAffixStatRow.ElixirChargeProgressPerSecond, acc, makeContrib, ref matched, out _);
        TryAddRow(line, ComboFinisherAmpRegex, CalcAffixStatRow.ComboFinisherAmp, acc, makeContrib, ref matched, out _);
        TryAddRow(line, PhantomCountRegex, CalcAffixStatRow.PhantomCount, acc, makeContrib, ref matched, out _);
        TryAddRow(line, ProjectileSplitCountRegex, CalcAffixStatRow.ProjectileSplitCount, acc, makeContrib, ref matched, out _);
        TryAddRow(line, SummonDominancePerSecondRegex, CalcAffixStatRow.DominancePerSecond, acc, makeContrib, ref matched, out _);
        TryAddRow(line, SummonEnhancedChanceRegex, CalcAffixStatRow.EnhancedSkillChance, acc, makeContrib, ref matched, out _);
        TryAddRow(line, SummonCritValueRegex, CalcAffixStatRow.SummonCritChance, acc, makeContrib, ref matched, out _);
        TryAddRow(line, SummonDamageTransferRegex, CalcAffixStatRow.DamageTransferToSummon, acc, makeContrib, ref matched, out _);
        TryAddRow(line, InitialGrowthRegex, CalcAffixStatRow.MagusInitialGrowth, acc, makeContrib, ref matched, out _);

        // 异常几率 / 额外凋零层数
        foreach (Match m in AilmentChanceRegex.Matches(line))
        {
            double v = Parse(m.Groups["n"].Value);
            string label = m.Groups["kind"].Value switch
            {
                "点燃" => "点燃几率",
                "创伤" => "创伤几率",
                _ => "凋零几率",
            };
            acc.AilmentChanceContribs.Add(makeContrib(StatAffixContributionKind.Percent, v, label) with { Text = line });
            matched = true;
        }
        foreach (Match m in GenericAilmentChanceRegex.Matches(line))
        {
            double v = Parse(m.Groups["n"].Value);
            acc.AilmentChanceContribs.Add(makeContrib(StatAffixContributionKind.Percent, v, "伤害型异常状态几率") with { Text = line });
            matched = true;
        }
        foreach (Match m in ExtraWitherStackRegex.Matches(line))
        {
            double v = Parse(m.Groups["n"].Value);
            acc.AilmentChanceContribs.Add(makeContrib(StatAffixContributionKind.Percent, v, "额外凋零层数") with { Text = line });
            matched = true;
        }

        // 闪避值（一鼓作气 / 紧急回避）：取上限层数满层；一鼓作气 4 秒逐渐降低为 0 按平均 50% 折算
        Match evasion = EvasionRegex.Match(line);
        if (evasion.Success)
        {
            double v = Parse(evasion.Groups["lo"].Success ? evasion.Groups["n"].Value : evasion.Groups["n2"].Value);
            if (line.Contains("逐渐降低为 0", StringComparison.Ordinal)) v *= 0.5;
            else if (line.Contains("上限", StringComparison.Ordinal)) v *= 4;
            acc.AddRow(CalcAffixStatRow.Evasion, makeContrib(StatAffixContributionKind.Percent, v, "闪避值") with { Text = line });
            matched = true;
        }

        // 受到的伤害减少 / 暴击伤害减免 / 防御值
        Match taken = TakenReductionRegex.Match(line);
        if (taken.Success)
        {
            double v = ReadSigned(taken, out double raw) ? raw : Parse(taken.Groups["n"].Value);
            acc.AddRow(CalcAffixStatRow.DamageReduction, makeContrib(StatAffixContributionKind.Reduction, -v, "辅助减伤") with { Text = line });
            matched = true;
        }
        Match defense = DefenseValueRegex.Match(line);
        if (defense.Success)
        {
            double v = ReadSigned(defense, out double raw) ? raw : Parse(defense.Groups["n"].Value);
            acc.AddRow(CalcAffixStatRow.Armor, makeContrib(StatAffixContributionKind.Percent, v, "防御值") with { Text = line });
            matched = true;
        }

        // 投射物穿透 / 弹射 / 分裂 / 射线条数 / 折射
        TryAddRow(line, PenetrationRegex, CalcAffixStatRow.ProjectilePenetration, acc, makeContrib, ref matched, out _);
        TryAddRow(line, BounceRegex, CalcAffixStatRow.ProjectileBounce, acc, makeContrib, ref matched, out _);
        TryAddRow(line, RayCountRegex, CalcAffixStatRow.RayCount, acc, makeContrib, ref matched, out _);
        TryAddRow(line, RayRefractionRegex, CalcAffixStatRow.ProjectileBounce, acc, makeContrib, ref matched, out _);
        foreach (Match m in SplitChanceRegex.Matches(line))
        {
            double chance = Parse(m.Groups["chance"].Value), count = Parse(m.Groups["count"].Value);
            double expected = chance / 100.0 * count;
            acc.AddRow(CalcAffixStatRow.ProjectileSplitCount, makeContrib(StatAffixContributionKind.Flat, expected, "分裂数量期望") with { Text = line });
            matched = true;
        }
        foreach (Match m in RayLengthRegex.Matches(line))
        {
            double v = ReadSigned(m, out double raw) ? raw : Parse(m.Groups["n"].Value);
            acc.AddRow(CalcAffixStatRow.SkillRange, makeContrib(StatAffixContributionKind.Percent, v * 0.5, "射线长度") with { Text = line });
            matched = true;
        }

        // 引导层数 / 地面蓄能 / 连携点
        Match guide = GuideLayerRegex.Match(line);
        if (guide.Success)
        {
            double v = Parse(guide.Groups["n"].Value);
            acc.AddRow(guide.Groups["kind"].Value == "引导层数上限"
                ? CalcAffixStatRow.GuideLayerUpper : CalcAffixStatRow.GuideLayerLower,
                makeContrib(StatAffixContributionKind.Flat, v, null) with { Text = line });
            matched = true;
        }
        Match ground = GroundChargeRegex.Match(line);
        if (ground.Success)
        {
            double v = Parse(ground.Groups["n"].Value);
            bool isRecovery = line.Contains("回复速度", StringComparison.Ordinal);
            if (isRecovery && !HasExplicitSign(ground)) v -= 100; // 「84.5% 地面蓄能回复速度」= 默认值的 84.5%（净 −15.5%）
            acc.AddRow(isRecovery ? CalcAffixStatRow.GroundChargeRecoverySpeed : CalcAffixStatRow.GroundChargeStackCap,
                makeContrib(isRecovery ? StatAffixContributionKind.Percent : StatAffixContributionKind.Flat, v, null) with { Text = line });
            matched = true;
        }
        foreach (Match m in ComboPointRegex.Matches(line))
        {
            double v = Parse(m.Groups["n"].Value);
            acc.AddRow(CalcAffixStatRow.ComboPoint, makeContrib(StatAffixContributionKind.Flat, v * 2, "连携点") with { Text = line });
            matched = true;
        }

        // 持续 / 异常额外伤害与加剧值
        foreach (Match m in DotExtraRegex.Matches(line))
        {
            double v = ReadSigned(m, out double raw) ? raw : Parse(m.Groups["n"].Value);
            StatAffixContribution c = makeContrib(m.Groups["extra"].Success ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent,
                v, m.Groups["kind"].Value) with { Text = line };
            acc.DotContribs.Add(c);
            matched = true;
        }
        foreach (Match m in AggravationRateRegex.Matches(line))
        {
            double v = Parse(m.Groups["n"].Value) * acc.CurrentCoverage;
            acc.AggravationPerSecond += v;
            acc.AggravationContribs.Add(makeContrib(StatAffixContributionKind.Flat, v, "加剧值") with { Text = line });
            matched = true;
        }

        // 召唤物附加伤害 / 生命 / 数量 / 释放频率 / 技能范围 / 生长值
        foreach (Match m in SummonExtraDamageRegex.Matches(line))
        {
            if (!line.Contains("被辅助技能召唤的召唤物", StringComparison.Ordinal)
                && !line.StartsWith("增益持续时", StringComparison.Ordinal)) continue;
            double v = ReadSigned(m, out double raw) ? raw : Parse(m.Groups["n"].Value);
            // 野蛮生长：按初始生长值（基础 + 增益 150）折算每 1 点 0.028%
            if (GrowthPerPointRegex.IsMatch(line))
            {
                v *= (150 + (ctx.MagusKindCount > 0 ? 100 : 0));
            }
            acc.AddRow(CalcAffixStatRow.SummonExtraDamageBonus,
                makeContrib(StatAffixContributionKind.Extra, v, "召唤物额外伤害") with { Text = line });
            matched = true;
        }
        foreach (Match m in SummonLifeRegex.Matches(line))
        {
            double v = ReadSigned(m, out double raw) ? raw : Parse(m.Groups["n"].Value);
            acc.AddRow(CalcAffixStatRow.SummonMaxLife, makeContrib(StatAffixContributionKind.Percent, v, "召唤物生命") with { Text = line });
            matched = true;
        }
        foreach (Match m in SummonCountRegex.Matches(line))
        {
            double v = Parse(m.Groups["n"].Value);
            acc.AddRow(line.Contains("哨卫", StringComparison.Ordinal)
                ? CalcAffixStatRow.SummonCount : CalcAffixStatRow.MagusMaxCount,
                makeContrib(StatAffixContributionKind.Flat, v, null) with { Text = line });
            matched = true;
        }
        foreach (Match m in SummonSpeedRegex.Matches(line))
        {
            double v = Parse(m.Groups["n"].Value);
            acc.AddRow(CalcAffixStatRow.SummonSpeed, makeContrib(StatAffixContributionKind.Extra, v, "哨卫释放频率") with { Text = line });
            matched = true;
        }
        foreach (Match m in SummonRangeRegex.Matches(line))
        {
            double v = ReadSigned(m, out double raw) ? raw : Parse(m.Groups["n"].Value);
            acc.AddRow(CalcAffixStatRow.SummonSkillRange, makeContrib(StatAffixContributionKind.Extra, v, "召唤物技能范围") with { Text = line });
            matched = true;
        }

        // 增益 / 战吼 / 激发 / 灵药效果
        (bool ok, double value, CalcAffixStatRow row) = TryParseEffectPercent(line, ctx);
        if (ok && Math.Abs(value) > 1e-9)
        {
            acc.AddRow(row, makeContrib(StatAffixContributionKind.Percent, value, "增益效果") with { Text = line });
            matched = true;
        }

        return matched;
    }

    private static bool TryConditionalDamage(
        string line, SupportEffectContext ctx, SupportEffectAccumulator acc,
        Func<StatAffixContributionKind, double, string?, StatAffixContribution> makeContrib, Action markMatched)
    {
        void AddExtra(double value, string? label = null)
        {
            if (Math.Abs(value) < 1e-9) return;
            bool[] mask = label is null ? AllElements() : acc.ElementMaskFor(label);
            acc.AddDamage(makeContrib(StatAffixContributionKind.Extra, value, label) with { Text = line }, value, mask, isExtra: true);
            markMatched();
        }

        void AddDot(double value, string label, bool isExtra = false)
        {
            if (Math.Abs(value) < 1e-9) return;
            acc.DotContribs.Add(makeContrib(isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent,
                value, label) with { Text = line });
            markMatched();
        }

        Match m;
        if ((m = OverloadRegex.Match(line)).Success)
        {
            int stacks = Math.Min(ctx.FocusBlessingStacks, (int)Parse(m.Groups["cap"].Value));
            AddExtra(Parse(m.Groups["n"].Value) * stacks, "伤害");
            return true;
        }
        if ((m = BlessedLeapRegex.Match(line)).Success)
        {
            int stacks = Math.Min(ctx.AgilityBlessingStacks, (int)Parse(m.Groups["cap"].Value));
            AddExtra(Parse(m.Groups["n"].Value) * stacks, "伤害");
            return true;
        }
        if ((m = RecklessnessRegex.Match(line)).Success)
        {
            if (ctx.IsLifeNotFull) AddExtra(Parse(m.Groups["cap"].Value), "伤害");
            return true;
        }
        if ((m = FightingWillDamageRegex.Match(line)).Success)
        {
            if (ctx.HasFightingWill) AddExtra(Parse(m.Groups["n"].Value) * 10 * ctx.FightingWillEffectFactor, "伤害");
            return true;
        }
        if ((m = FightingWillCritRegex.Match(line)).Success)
        {
            if (ctx.HasFightingWill)
            {
                double v = Parse(m.Groups["n"].Value) * 10;
                acc.AddRow(CalcAffixStatRow.SpellCritChance, makeContrib(StatAffixContributionKind.Percent, v, "战意暴击值") with { Text = line });
                acc.AddRow(CalcAffixStatRow.AttackCritChance, makeContrib(StatAffixContributionKind.Percent, v, "战意暴击值") with { Text = line });
                markMatched();
            }
            return true;
        }
        if ((m = BlurDamageRegex.Match(line)).Success)
        {
            if (ctx.IsBlurActive) AddExtra(Parse(m.Groups["n"].Value) * 10, "伤害");
            return true;
        }
        if ((m = ManaConvergenceRegex.Match(line)).Success)
        {
            double step = Parse(m.Groups["step"].Value);
            int stacks = step > 0 ? (int)Math.Floor(ctx.MaxMana / step) : 0;
            double v = Math.Min(Parse(m.Groups["cap"].Value), Parse(m.Groups["n"].Value) * stacks);
            AddExtra(v, "伤害");
            return true;
        }
        if ((m = WillpowerRegex.Match(line)).Success)
        {
            if (ctx.IsStationary) AddExtra(Parse(m.Groups["n"].Value) * 6, "伤害");
            return true;
        }
        if ((m = HuntingTempoRegex.Match(line)).Success)
        {
            if (ctx.IsMoving)
            {
                AddExtra(Parse(m.Groups["n"].Value), "伤害");
                double kb = Parse(m.Groups["kb"].Value);
                acc.AddRow(CalcAffixStatRow.KnockbackDistance, makeContrib(StatAffixContributionKind.Percent, kb, "击退几率") with { Text = line });
                markMatched();
            }
            return true;
        }
        if ((m = EmpoweredChannelingRegex.Match(line)).Success)
        {
            if (ctx.IsChannelSkill) AddExtra(Parse(m.Groups["n"].Value) * Parse(m.Groups["cap"].Value), "伤害");
            return true;
        }
        if ((m = AilmentTerminationRegex.Match(line)).Success)
        {
            double per = Parse(m.Groups["n"].Value) / 100.0;
            AddExtra((Math.Pow(1 + per, Math.Max(1, ctx.EnemyStatusCount)) - 1) * 100.0, "伤害");
            return true;
        }
        if ((m = ElectricPunishmentRegex.Match(line)).Success)
        {
            if (ctx.IsMonsterParalyzed)
                AddExtra(Parse(m.Groups["n"].Value) + Parse(m.Groups["per"].Value) * Math.Max(1, ctx.EnemyParalysisStacks), "伤害");
            return true;
        }
        if ((m = AggressionRegex.Match(line)).Success)
        {
            if (ctx.HasAggression)
                AddExtra(Math.Min(Parse(m.Groups["cap"].Value), Parse(m.Groups["n"].Value) * Math.Max(1, ctx.NearbyEnemyCount)), "伤害");
            return true;
        }
        if ((m = DualOnslaughtRegex.Match(line)).Success)
        {
            if (ctx.IsDualWielding)
            {
                AddExtra(Parse(m.Groups["n"].Value) * 0.5, "伤害");
                double range = Parse(m.Groups["range"].Value) * 0.5;
                acc.AddRow(CalcAffixStatRow.SkillRange, makeContrib(StatAffixContributionKind.Percent, range, "双持交替") with { Text = line });
                markMatched();
            }
            return true;
        }
        if (DualSpeedRegex.IsMatch(line))
        {
            if (ctx.IsDualWielding)
            {
                double v = Parse(DualSpeedRegex.Match(line).Groups["n"].Value) / 2.0;
                acc.SpeedContribs.Add(makeContrib(StatAffixContributionKind.Percent, v, "双持交替") with { Text = line });
                markMatched();
            }
            return true;
        }
        if ((m = SwiftstepPenaltyRegex.Match(line)).Success)
        {
            if (ctx.IsStationary) AddExtra(ReadSigned(m, out double raw) ? raw : -Parse(m.Groups["n"].Value), "伤害");
            return true;
        }
        if (ElementalConversionPhysRegex.IsMatch(line))
        {
            AddExtra(Parse(ElementalConversionPhysRegex.Match(line).Groups["n"].Value) * 3, "物理伤害");
            return true;
        }
        if (ElementalConversionPenaltyRegex.IsMatch(line))
        {
            double v = ReadSigned(ElementalConversionPenaltyRegex.Match(line), out double raw) ? raw : -Parse(ElementalConversionPenaltyRegex.Match(line).Groups["n"].Value);
            string[] elems = { "火焰伤害", "冰冷伤害", "闪电伤害" };
            foreach (string e in elems) AddExtra(v, e);
            return true;
        }
        // 「+X% 持续伤害 / 异常伤害 / 创伤伤害 / 点燃伤害 / 凋零伤害 / 恶化伤害 / 对其造成的点燃伤害」
        if ((m = DotExtraRegex.Match(line)).Success)
        {
            double v = ReadSigned(m, out double raw) ? raw : Parse(m.Groups["n"].Value);
            if (line.Contains("敌人每有 1 层点燃", StringComparison.Ordinal)) v = Math.Min(v, 33.3);
            AddDot(v, m.Groups["kind"].Value, m.Groups["extra"].Success);
            return true;
        }
        // 单句条件额外击中伤害
        if (line.Contains("被辅助技能对被诅咒的敌人额外", StringComparison.Ordinal))
        {
            if (ctx.HasCurseSource) AddExtra(ParseFirstPercent(line), "伤害");
            return true;
        }
        if (line.Contains("若最近被辅助技能造成过所有元素伤害", StringComparison.Ordinal)) { AddExtra(ParseFirstPercent(line), "元素伤害"); return true; }
        if (line.Contains("若范围内存在劲敌", StringComparison.Ordinal)) { AddExtra(ParseFirstPercent(line), "伤害"); return true; }
        if (line.Contains("法术迸发释放的被辅助技能", StringComparison.Ordinal)
            && ctx.SpellSkillMode == SpellSkillMode.Burst) { AddExtra(ParseFirstPercent(line), "击中伤害"); return true; }
        if (line.Contains("被辅助技能对冰封的敌人", StringComparison.Ordinal))
        {
            // 冰封条件按满层常驻口径（与主动技能条件族一致）
            AddExtra(ParseFirstPercent(line), "伤害");
            return true;
        }
        if (line.Contains("被辅助技能对被标记的敌人", StringComparison.Ordinal)) { AddExtra(ParseFirstPercent(line), "伤害"); return true; }
        if (line.Contains("被辅助技能的连携终结技", StringComparison.Ordinal)
            && ctx.ComboSkillMode == ComboSkillMode.Finisher) { AddExtra(ParseFirstPercent(line), "击中伤害"); return true; }
        if (line.Contains("拥有迅捷时", StringComparison.Ordinal) && ctx.HasSwift) { AddExtra(ParseFirstPercent(line), "伤害"); return true; }
        if (line.Contains("进入静止状态后，下一次被辅助技能", StringComparison.Ordinal) && ctx.IsStationary) { AddExtra(ParseFirstPercent(line), "伤害"); return true; }
        if (line.Contains("至少受到 2 个激发技能影响时", StringComparison.Ordinal) && ctx.ExcitementStackCount >= 2) { AddExtra(ParseFirstPercent(line), "伤害"); return true; }
        if (line.Contains("移动超过 2 秒后", StringComparison.Ordinal) && ctx.IsMoving) { AddExtra(ParseFirstPercent(line), "伤害"); return true; }
        if (line.Contains("被辅助技能对加剧值达到上限的敌人", StringComparison.Ordinal)) { AddDot(ParseFirstPercent(line), "持续伤害", true); return true; }
        if (line.Contains("敌人生命值越多", StringComparison.Ordinal)) { AddExtra(ParseFirstPercent(line), "腐蚀伤害"); return true; }
        if (line.Contains("最近每消耗 15% 最大生命", StringComparison.Ordinal) && ctx.IsLifeNotFull)
        {
            double per = ParseFirstPercent(line);
            AddExtra((Math.Pow(1 + per / 100.0, 20) - 1) * 100.0, "伤害");
            return true;
        }
        if (line.Contains("几率施加减益，使敌人") && line.Contains("受到的被辅助技能的伤害"))
        {
            double chance = ParseFirstPercent(line) / 100.0;
            Match dm = Regex.Match(line, @"使敌人\s*(?:\+\s*)?(\d+(?:\.\d+)?)\s*%\s*受到的被辅助技能的伤害");
            if (dm.Success) AddExtra(chance * Parse(dm.Groups[1].Value), "伤害");
            return true;
        }
        return false;
    }

    private static bool[] AllElements()
    {
        bool[] mask = new bool[BasicFlatElements.Count];
        for (int i = 0; i < mask.Length; i++) mask[i] = true;
        return mask;
    }

    private static double ParseFirstPercent(string line)
    {
        Match m = Regex.Match(line, @"(?:\(\s*(?<lo>\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>\d+(?:\.\d+)?)\s*\)|(?<num>\d+(?:\.\d+)?))\s*%");
        return m.Success ? Parse(m.Groups["hi"].Success ? m.Groups["hi"].Value : m.Groups["num"].Value) : 0;
    }

    private static double Parse(string s)
        => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0;

    private static bool HasExplicitSign(Match m)
    {
        if (m.Groups["outer"].Success) return true;
        string text = m.Groups["hi"].Success ? m.Groups["hi"].Value : m.Groups["num"].Value;
        return text.TrimStart().StartsWith('+') || text.TrimStart().StartsWith('-');
    }

    private static bool ReadSigned(Match m, out double value)
    {
        value = 0;
        string numText = m.Groups["hi"].Success ? m.Groups["hi"].Value : m.Groups["num"].Value;
        if (!double.TryParse(numText, NumberStyles.Float, CultureInfo.InvariantCulture, out value)) return false;
        if (m.Groups["outer"].Success && m.Groups["outer"].Value == "-") value = -Math.Abs(value);
        return true;
    }

    private static void TryAddRow(
        string line,
        Regex regex,
        CalcAffixStatRow row,
        SupportEffectAccumulator acc,
        Func<StatAffixContributionKind, double, string?, StatAffixContribution> makeContrib,
        ref bool matched,
        out double value,
        CalcAffixStatRow? extraRow = null)
    {
        value = 0;
        Match m = regex.Match(line);
        if (!m.Success) return;
        value = ReadSigned(m, out double raw) ? raw : Parse(m.Groups["n"].Value);
        // 「被辅助技能 32.5% 持续时间」「84.5% 地面蓄能回复速度」等无正负号写法表示按原值的百分比缩放（净增益 = value − 100）。
        if (!HasExplicitSign(m) && row is CalcAffixStatRow.CooldownRecoverySpeed or CalcAffixStatRow.SkillEffectDuration
            or CalcAffixStatRow.GroundChargeRecoverySpeed or CalcAffixStatRow.DotAilmentDuration)
        {
            value -= 100;
        }
        if (Math.Abs(value) < 1e-9) return;
        StatAffixContributionKind kind = row is CalcAffixStatRow.SummonExtraDamageBonus or CalcAffixStatRow.SummonSpeed
            ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent;
        StatAffixContribution c = makeContrib(kind, value, null) with { Text = line };
        acc.AddRow(row, c);
        if (extraRow.HasValue) acc.AddRow(extraRow.Value, c);
        matched = true;
    }

    private static (bool, double, CalcAffixStatRow) TryParseEffectPercent(string line, SupportEffectContext ctx)
    {
        Match m = EffectPercentRegex.Match(line);
        if (m.Success)
        {
            if (m.Groups["kind"].Success)
                return (true, Parse(m.Groups["n"].Value) * 5, CalcAffixStatRow.WarcryEffect);
            if (m.Groups["kind2"].Success)
                return (true, Parse(m.Groups["n2"].Value), CalcAffixStatRow.ElixirSkillEffect);
            return (true, Parse(m.Groups["n3"].Value), CalcAffixStatRow.SpellDamage);
        }
        Match perCast = Regex.Match(line, @"每释放\s*\d+\s*次被辅助技能[，,]被辅助技能\s*(?:\+\s*)?(\d+(?:\.\d+)?)%\s*效果[，,]上限\s*(\d+)\s*层");
        if (perCast.Success)
            return (true, Parse(perCast.Groups[1].Value) * Math.Min(3, Math.Max(1, Parse(perCast.Groups[2].Value))), CalcAffixStatRow.WarcryEffect);
        Match perCharge = Regex.Match(line, @"每\s*\+\s*\d+\s*点充能点数[，,]被辅助技能\s*(\d+(?:\.\d+)?)%\s*效果[，,]上限\s*(\d+(?:\.\d+)?)%");
        if (perCharge.Success)
            return (true, Parse(perCharge.Groups[2].Value), CalcAffixStatRow.WarcryEffect);
        Match elite = Regex.Match(line, @"(\d+)\s*米内(存在劲敌时|不存在劲敌时)[，,]被辅助技能\s*([+-]?\d+(?:\.\d+)?)%\s*效果");
        if (elite.Success)
        {
            bool active = elite.Groups[2].Value == "存在劲敌时";
            if (active != ctx.HasNearbyEnemy) return (false, 0, CalcAffixStatRow.ElixirSkillEffect);
            double v = Parse(elite.Groups[3].Value);
            return (true, active ? Math.Abs(v) : -Math.Abs(v), CalcAffixStatRow.WarcryEffect);
        }
        Match emergency = Regex.Match(line, @"(生命濒危时|低魔时)[，,]被辅助技能\s*(?:\+\s*)?(\d+(?:\.\d+)?)%\s*回复效果");
        if (emergency.Success)
        {
            bool active = emergency.Groups[1].Value == "生命濒危时" ? ctx.IsLifeNotFull : ctx.IsManaNotFull;
            return (active, Parse(emergency.Groups[2].Value), CalcAffixStatRow.ElixirSkillEffect);
        }
        return (false, 0, CalcAffixStatRow.ElixirSkillEffect);
    }
}
