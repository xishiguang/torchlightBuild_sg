using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 所选主动技能「技能自带词缀」的效果类别（见 <see cref="SkillInnateAffixResolver"/>）。
/// 每个类别对应一条或多条技能文本中的自指修饰行（如「该技能额外 +100% 攻击速度」）。
/// </summary>
public enum SkillInnateEffect
{
    /// <summary>「该技能 +N% 伤害」：普通增伤（与通用 / 技能类型普通增伤同池加算）。</summary>
    NormalDamage,

    /// <summary>「该技能额外 +N% 伤害」：额外增伤（每行独立乘区，全部元素）。</summary>
    ExtraDamage,

    /// <summary>「该技能 +N% 攻击速度」：普通攻击速度提高。</summary>
    NormalAttackSpeed,

    /// <summary>「该技能额外 +N% 攻击速度」：额外攻击速度（每行独立乘区）。</summary>
    ExtraAttackSpeed,

    /// <summary>「该技能 +N% 施法速度」：普通施法速度提高。</summary>
    NormalCastSpeed,

    /// <summary>「该技能额外 +N% 施法速度」：额外施法速度（每行独立乘区）。</summary>
    ExtraCastSpeed,

    /// <summary>「该技能额外 +N% 冷却回复速度」：该技能冷却回复速度提高。</summary>
    CooldownRecovery,

    /// <summary>「该技能 +N% 技能范围」：所选技能技能范围提高。</summary>
    SkillRange,

    /// <summary>「该技能额外 +N% 持续时间」：所选技能持续时间提高。</summary>
    SkillEffectDuration,

    /// <summary>「该技能 +N% 创伤几率」。</summary>
    TraumaChance,

    /// <summary>「该技能 +N% 点燃几率」。</summary>
    IgniteChance,

    /// <summary>「该技能 +N% 凋零几率」。</summary>
    WitherChance,

    /// <summary>「该技能附加 X - Y 基础创伤伤害」（取区间均值）。</summary>
    AddedTraumaFlat,

    /// <summary>「该技能附加 X - Y 基础点燃伤害」（取区间均值）。</summary>
    AddedIgniteFlat,

    /// <summary>「该技能附加 X - Y 基础凋零伤害」（取区间均值）。</summary>
    AddedWitherFlat,

    /// <summary>「该技能额外 +N% 创伤伤害」：仅作用于创伤异常池的额外乘区。</summary>
    TraumaExtraDamage,

    /// <summary>「该技能额外 +N% 点燃伤害」：仅作用于点燃异常池的额外乘区。</summary>
    IgniteExtraDamage,

    /// <summary>「该技能额外 +N% 凋零伤害」：仅作用于凋零异常池的额外乘区。</summary>
    WitherExtraDamage,

    /// <summary>「该技能 +N 穿透次数」（2027-01-01 第三批，6 个技能同名共用）：投射物穿透次数（展示行「穿透次数」）。</summary>
    ProjectilePenetration,

    /// <summary>「该技能 +N 弹射次数」（2027-01-01 第三批，3 个技能同名共用）：投射物弹射次数（展示行「弹射次数」）。</summary>
    ProjectileBounce,

    /// <summary>「该技能发射的投射物永久穿透」（2027-01-01 第三批，7 个技能同名共用）：穿透次数行显示「永久穿透」（不参与数值合计）。</summary>
    PermanentPenetration,

    /// <summary>「该技能引导时， -N% 移动速度」（2027-01-01 第三批，3 个技能同名共用）：引导时移动速度普通百分比（负值）。</summary>
    ChannelMoveSpeed,

    /// <summary>
    /// 「每消耗 1 层地面蓄能，沼泽地面每次移动时的加成获得额外效果：额外 +N% 持续伤害（不对异常伤害生效）」
    /// （2027-01-01 第四批补充，暗影之沼）：按满层地面蓄能折算的持续伤害额外乘区，仅作用于该技能自身的元素持续池，
    /// 不作用于创伤 / 点燃 / 凋零异常伤害。
    /// </summary>
    DotExtraDamage,

    /// <summary>
    /// 机制说明行（2027-01-01 第五批，用户口径「登记为已实现，不产生数值」）：如「该技能引导时可以移动」「该技能基础哨卫数量上限为 1」
    /// 「该技能每 0.5 秒获得一层地面蓄能」「该技能基础地面数量上限为 1」「该技能造成的持续伤害状态无法扩散（不含异常状态）」
    /// 「该技能无法被触媒技能辅助」「该技能和部分位移技能共享冷却时间」。仅登记解析结果，数值恒 0，不进入任何属性行 / 乘区。
    /// </summary>
    MechanicNote,

    /// <summary>
    /// 「每 +1% 攻击速度，该技能额外 N% 伤害」（2027-01-01 第五批，2 个技能同名）：
    /// 按计算页「攻击速度加成」行普通攻速提高% 折算额外伤害（Value = 每 1% 攻速对应的伤害百分点，同源加算）。
    /// </summary>
    ExtraDamagePerAttackSpeed,

    /// <summary>
    /// 「该技能每 +1 投射物数量，额外 +N% 伤害」（第五批，2 个技能同名）：
    /// 按「投射物数量」行实际投射物总数折算额外伤害（Value = 每 1 个投射物的伤害百分点，同源加算）。
    /// </summary>
    ExtraDamagePerProjectileCount,

    /// <summary>
    /// 「该技能每 1 投射物穿透次数，额外 +N% 伤害」（第五批，炽炎穿弹）：
    /// 按「穿透次数」行合计折算额外伤害（Value = 每 1 次穿透的伤害百分点，同源加算）。
    /// </summary>
    ExtraDamagePerPenetration,

    /// <summary>
    /// 「每 1 射线条数，该技能额外 +N% 伤害」（第五批，毁灭光炮）：
    /// 按「射线条数」行实际条数折算额外伤害（Value = 每 1 条射线的伤害百分点，同源加算）。
    /// </summary>
    ExtraDamagePerRayCount,

    /// <summary>
    /// 「每层引导层数使该技能 +N% 范围 / 使狂风 +N% 技能范围」（第六批，野蛮冲锋 / 呼啸烈风）：
    /// 按计算页「引导层数上限」行总值（技能基础 + 词缀 + 英雄特性）折算技能范围普通提高%（Value = 每层范围百分点）。
    /// </summary>
    SkillRangePerGuideLayer,

    /// <summary>
    /// 「每层增益 +N% 暴击伤害…最多叠加 M 层」（第六批，炽焰旋风）：按满层折算通用暴击伤害百分点（作用于攻击与法术暴击伤害行）。
    /// </summary>
    CritDamage,

    /// <summary>
    /// 「每影响一个敌人，+N% 破击蓄能回复速度，上限 M 层」（第六批，狂怒战吼）：按战吼影响敌人数量（配置项，默认 5，封顶 M）折算破击蓄能回复速度 %。
    /// </summary>
    BreakChargeRecovery,

    /// <summary>
    /// 「每影响一个敌人，+N% 标记效果，上限 M 层」（第六批，定身）：按战吼影响敌人数量（配置项，默认 5，封顶 M）折算标记效果 %。
    /// </summary>
    MarkEffect,

    /// <summary>
    /// 「每影响一个敌人，额外 +N% 移动速度，上限 M 层」（第六批，夺宝奇兵）：按战吼影响敌人数量（配置项，默认 5，封顶 M）折算移动速度（额外乘区）。
    /// </summary>
    MoveSpeed,

    /// <summary>
    /// 「每影响一个敌人，自身受到伤害额外 -N%，上限 M 层」（第六批，复苏战吼）：按战吼影响敌人数量（配置项，默认 5，封顶 M）折算受到的伤害减少百分点（通用减伤行）。
    /// </summary>
    DamageTakenReduction,

    /// <summary>
    /// 「投射物每 N 秒打击一次 / 投射物持续 M 秒」（第七批，电火花）：每次施放命中次数 = floor(M ÷ N)（如 0.25 秒 / 1.5 秒 → 6 次），由 DpsCalculator 乘入每次施放伤害。
    /// </summary>
    RepeatingHitCount,

    /// <summary>
    /// 「每 +1% 斩击几率，该技能连续攻击伤害额外递增 N%」（第七批，雷霆斩）：每 1% 斩击几率提供 N% 额外递增，由 MultistrikeCalculator 按计算页「斩击几率」行总值折算。
    /// </summary>
    ExtraIncrementPerSlashChance,

    /// <summary>
    /// 「连续攻击中，每攻击一次，该技能 +N% 攻击速度」（第七批，雷霆斩）：按连续攻击最大计数折算连续攻击攻速加成（与默认 +20% 连续攻击攻速同池），由 MultistrikeCalculator 折算。
    /// </summary>
    AttackSpeedPerContinuousAttack,

    /// <summary>
    /// 「每召唤 N 个…该技能召唤的召唤物额外 +X% 伤害」「每 M 点统御值，该技能召唤的召唤物额外 +X% 伤害」「每有一个召唤物，所有召唤物额外 +X% 伤害」（第七批，召唤系技能）：
    /// 按计算页「统御值」「召唤物数量」折算为召唤物额外伤害乘区，由 SummonDamageCalculator 计入召唤物计算。
    /// </summary>
    SummonExtraDamage,

    /// <summary>
    /// 「每 N 点统御值，该技能召唤的召唤物 +X% 技能范围」（第七批，召唤系技能）：折算为召唤物技能范围普通提高%，由 SummonDamageCalculator 计入「召唤物技能范围」行。
    /// </summary>
    SummonSkillRange,

    /// <summary>
    /// 「每有一个召唤物，所有召唤物额外 +N% 移动速度」（第七批，机械军团）：按配置项「召唤物数量」折算为召唤物移动速度%，由 SummonDamageCalculator 计入「召唤物移动速度」行。
    /// </summary>
    SummonMoveSpeed,
}

/// <summary>一条技能自带词缀效果（效果类别 + 统一明细贡献）。</summary>
public sealed record SkillInnateEffectEntry(SkillInnateEffect Effect, StatAffixContribution Contribution);

/// <summary>
/// 所选主动技能「技能自带词缀」解析结果（纯值、不可变，可跨线程传递）。
/// <para>
/// 只解析主动技能描述中的**无条件自指修饰行**（整行匹配，如「该技能额外 +100% 攻击速度」）；
/// 带条件 / 层数 / 每点 / 触发前提的行（如「每层引导层数使该技能 +12% 范围」「该技能引导时， -30% 移动速度」）
/// 不在此解析，保持未实现；技能自带的伤害转化、投射物数量、霰弹衰减、破击蓄能增伤、连携终结技增幅、
/// 连续攻击几率、幻影 / 凋零刺击叠层等由各自既有解析器负责。
/// </para>
/// </summary>
public sealed record SkillInnateAffixResult(
    bool HasSkill,
    string SkillId,
    string SkillName,
    int Level,
    IReadOnlyList<SkillInnateEffectEntry> Entries,
    double MoveSpeedConversionRatioPercent,
    double MoveSpeedConversionCapPercent)
{
    /// <summary>未选择技能（或所选技能不是主动技能）时的空结果。</summary>
    public static SkillInnateAffixResult None { get; } = new(
        false, string.Empty, string.Empty, 0, Array.Empty<SkillInnateEffectEntry>(), 0, 0);

    /// <summary>是否解析到任意技能自带词缀（含移速 → 额外攻击速度换算）。</summary>
    public bool HasAnyEffect => Entries.Count > 0 || MoveSpeedConversionRatioPercent > 0;

    /// <summary>是否存在「对移动速度加成的 N% 同样作用于该技能的额外攻击速度，至多额外 +M% 攻击速度」。</summary>
    public bool HasMoveSpeedConversion => MoveSpeedConversionRatioPercent > 0 && MoveSpeedConversionCapPercent > 0;

    /// <summary>取某一效果类别的全部明细贡献（无则返回空列表）。</summary>
    public IReadOnlyList<StatAffixContribution> ContributionsOf(SkillInnateEffect effect)
    {
        List<StatAffixContribution>? list = null;
        foreach (SkillInnateEffectEntry entry in Entries)
        {
            if (entry.Effect != effect) continue;
            list ??= new List<StatAffixContribution>();
            list.Add(entry.Contribution);
        }

        return (IReadOnlyList<StatAffixContribution>?)list ?? Array.Empty<StatAffixContribution>();
    }

    /// <summary>取若干效果类别的明细贡献（按 Entries 原顺序）。</summary>
    public IReadOnlyList<StatAffixContribution> ContributionsOf(params SkillInnateEffect[] effects)
    {
        var list = new List<StatAffixContribution>();
        foreach (SkillInnateEffectEntry entry in Entries)
        {
            foreach (SkillInnateEffect effect in effects)
            {
                if (entry.Effect == effect)
                {
                    list.Add(entry.Contribution);
                    break;
                }
            }
        }

        return list;
    }

    /// <summary>某一效果类别的数值合计（百分点 / 固定值 / 点伤均值直接相加）。</summary>
    public double Sum(SkillInnateEffect effect)
    {
        double total = 0;
        foreach (SkillInnateEffectEntry entry in Entries)
        {
            if (entry.Effect == effect) total += entry.Contribution.TotalValue;
        }

        return total;
    }

    /// <summary>某一效果类别的乘区系数：Π(1 + 每条数值 ÷ 100)（每条独立相乘，负值为降低）。</summary>
    public double Factor(SkillInnateEffect effect)
    {
        double factor = 1.0;
        foreach (SkillInnateEffectEntry entry in Entries)
        {
            if (entry.Effect != effect) continue;
            factor *= Math.Max(0.0, 1.0 + entry.Contribution.TotalValue / 100.0);
        }

        return factor;
    }

    /// <summary>
    /// 追加条目并返回新结果（不修改原对象）；追加列表为空时返回原对象。
    /// 第五批（2027-01-01）：由 <see cref="SkillInnateAffixResolver.AppendRowScaledDamage"/> 在首轮属性行结算后追加按行值换算的额外伤害。
    /// </summary>
    public SkillInnateAffixResult Append(IReadOnlyList<SkillInnateEffectEntry> extra)
    {
        if (extra.Count == 0) return this;
        var list = new List<SkillInnateEffectEntry>(Entries.Count + extra.Count);
        list.AddRange(Entries);
        list.AddRange(extra);
        return this with { Entries = list };
    }
}

/// <summary>
/// 技能自带词缀解析器（2027-01-01）：把所选主动技能描述里以「该技能」开头的无条件修饰行解析为结构化效果，
/// 供计算页各计算器代入（攻速 / 施法速度 / 冷却回复 / 伤害 / 异常伤害 / 异常几率 / 附加异常点伤 / 技能范围 / 持续时间等）。
/// <para>
/// 整行匹配规则（去首尾空白后）：
/// <list type="bullet">
///   <item>「该技能[额外] ±N% 攻击速度 / 施法速度」→ 普通或额外攻击 / 施法速度（负值为降低，额外按独立乘区）；</item>
///   <item>「该技能额外 +N% 冷却回复速度」→ 冷却回复速度额外乘区；</item>
///   <item>「该技能[额外] ±N% 伤害」→ 普通增伤（加算）或额外增伤（独立乘区）；</item>
///   <item>「该技能[额外] ±N% 点燃 / 凋零 / 创伤伤害」→ 仅对应异常持续池的额外乘区；</item>
///   <item>「该技能 +N% 点燃 / 创伤 / 凋零几率[，且附加 X - Y 基础 Z 伤害]」→ 对应异常几率与附加基础点伤；</item>
///   <item>「该技能附加 X - Y 基础 创伤 / 点燃 / 凋零伤害」→ 异常基础点伤（区间均值）；</item>
///   <item>「该技能[额外] ±N% 技能范围」→ 技能范围普通提高；</item>
///   <item>「该技能[额外] ±N% 持续时间」→ 技能效果持续时间；</item>
///   <item>「该技能 +N 穿透次数 / 弹射次数」→ 投射物穿透 / 弹射次数（展示行）；</item>
///   <item>「该技能发射的投射物永久穿透」→ 穿透次数行显示「永久穿透」；</item>
///   <item>「该技能引导时， -N% 移动速度」→ 引导时移动速度普通百分比（负值，计入移动速度行）；</item>
///   <item>「每 +M 额外引导层数上限，该技能额外 +N% 伤害」→ 按计算页「引导层数上限」行的额外增量（词缀 / 英雄特性等合计，不含技能基础层数）折算为一个额外伤害乘区（同源加算 ×(1 + 总百分点 ÷ 100)，多层不叠乘）；</item>
///   <item>「每消耗 1 地面蓄能，该次技能额外 +N% 伤害」/「每消耗 1 层地面蓄能，地面内的敌人额外 +N% 受到的该技能伤害」→ 地面蓄能每层额外伤害按**满层**地面蓄能（计算页「地面蓄能层数」行）折算后计入额外伤害乘区（可用英雄特性「人造月亮」覆盖每层数值为 32%，第四批）；</item>
///   <item>「每消耗 1 层地面蓄能，沼泽地面每次移动时的加成获得额外效果：额外 +N% 持续伤害（不对异常伤害生效）」→ 同样按满层地面蓄能折算，仅作用于技能自身元素持续池，不作用于异常伤害（第四批补充，暗影之沼）；</item>
///   <item>「该技能每 0.5 秒获得一层地面蓄能 / 该技能基础地面数量上限为 N / 该技能的地面蓄能未回满时，无法消耗地面蓄能 / 该技能只能生成 N 片地面 / 该技能造成的持续伤害状态无法扩散（不含异常状态）」「该技能基础哨卫数量上限为 N / 该技能最多只能放置 N 个哨卫」「该技能引导时可以移动 / 引导该技能时可以移动」「该技能无法被触媒技能辅助」「该技能和部分位移技能共享冷却时间」「该技能发射的射线不受射线条数加成影响 / 不受射线条数加成和折射次数加成影响 / 该技能的射线条数不受数量加成 / 该技能的射线数量不受射线条数影响」→ 机制说明行，登记为 <see cref="SkillInnateEffect.MechanicNote"/>（数值恒 0，不进入任何属性行 / 乘区；第五批）；</item>
///   <item>「每 +1% 攻击速度，该技能额外 N% 伤害」（基数 = 「攻击速度加成」行普通攻速提高%）「该技能每 +1 投射物数量，额外 +N% 伤害」（基数 = 「投射物数量」行实际总数）「该技能每 1 投射物穿透次数，额外 +N% 伤害」（基数 = 「穿透次数」行合计）「每 1 射线条数，该技能额外 +N% 伤害」（基数 = 「射线条数」行实际条数）→ 第五批按行值换算的额外伤害（同源加算单一额外乘区，不逐点叠乘；由 <see cref="AppendRowScaledDamage"/> 在首轮属性行结算后追加为 <see cref="SkillInnateEffect.ExtraDamage"/> 条目）；</item>
///   <item>「对移动速度加成的 N% 同样作用于该技能的额外攻击速度，至多额外 +M% 攻击速度」→ 由移速加成的 N% 换算为该技能额外攻击速度（至多 M%）；</item>
///   <item>第六批：机制说明第二批（效果标题行 / 周期说明 / 召唤上限 / 单句机制说明 / 投射物限制 / 同目标命中与霰弹衰减说明）→ <see cref="SkillInnateEffect.MechanicNote"/>（数值 0）；</item>
///   <item>第六批：阶数条件行「（该技能持续时，）至少为 N 阶时，…」视为始终满足（<see cref="StagePrefixRegex"/> 剥前缀，条目文本保留原文整行）；「每影响一个敌人，…，上限 N 层」按配置项「战吼影响敌人数量」（默认 5）与上限取小折算；其余带上限层数 / 每 N 单位行按上限满层折算；「每层引导层数使… +N% 范围」登记为 <see cref="SkillInnateEffect.SkillRangePerGuideLayer"/>，由 <see cref="AppendRowScaledDamage"/> 按「引导层数上限」行总值折算为 <see cref="SkillInnateEffect.SkillRange"/>。</item>
///   <item>第八批（2027-01-01，剩余 24 个「造成 N% 基础伤害的 X 伤害」召唤物技能）：detailsText 补充行（烈焰暴燃「如果该技能最近有暴击，额外 +10% 伤害」最近暴击视为满足 → <see cref="SkillInnateEffect.ExtraDamage"/>；「每层增益 +15% 技能范围…上限 15 层」按满层 → <see cref="SkillInnateEffect.SkillRange"/> +225%；「至少为 3 阶时，该技能额外 +30% 伤害」阶数前缀剥离 → ExtraDamage +30）；simpleText 只写明的区域 / 投射物 / 位移 / 击退说明登记 <see cref="SkillInnateEffect.MechanicNote"/>（数值 0）；双刃斩「打击…两次，每次造成…」→ <see cref="SkillInnateEffect.RepeatingHitCount"/> 2（按 2 次命中，由 DpsCalculator 乘入每次施放伤害）。</item>
/// </list>
/// </para>
/// 数值支持单项或 (下限 - 上限) 区间（区间取上限）；只解析 <see cref="SkillKind.Active"/> 主动技能。
/// </summary>
public static class SkillInnateAffixResolver
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    /// <summary>数值 token：区间「(下限 - 上限)」取上限，或单项数值。</summary>
    private const string NumToken =
        @"(?:\(\s*(?<lo>[+-]?\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>[+-]?\d+(?:\.\d+)?)\s*\)|(?<num>[+-]?\d+(?:\.\d+)?))";

    private const RegexOptions Options = RegexOptions.Compiled | RegexOptions.CultureInvariant;

    /// <summary>「该技能[额外] ±N% 攻击速度 / 施法速度 / 冷却回复速度」。</summary>
    private static readonly Regex SpeedRegex = new(
        @"^该技能\s*(?<extra>额外\s*)?(?<sign>[+-])?\s*" + NumToken + @"\s*%\s*(?<stat>攻击速度|施法速度|冷却回复速度)\s*$",
        Options, RegexTimeout);

    /// <summary>「该技能[额外] ±N% 持续时间」。</summary>
    private static readonly Regex DurationRegex = new(
        @"^该技能\s*(?<extra>额外\s*)?(?<sign>[+-])?\s*" + NumToken + @"\s*%\s*持续时间\s*$",
        Options, RegexTimeout);

    /// <summary>「该技能[额外] ±N% 伤害」（不含元素 / 异常限定，如「该技能额外 +30% 点燃伤害」不匹配本行）。</summary>
    private static readonly Regex DamageRegex = new(
        @"^该技能\s*(?<extra>额外\s*)?(?<sign>[+-])?\s*" + NumToken + @"\s*%\s*伤害\s*$",
        Options, RegexTimeout);

    /// <summary>「该技能[额外] ±N% 点燃 / 凋零 / 创伤伤害」。</summary>
    private static readonly Regex AilmentDamageRegex = new(
        @"^该技能\s*(?<extra>额外\s*)?(?<sign>[+-])?\s*" + NumToken + @"\s*%\s*(?<anom>创伤|点燃|凋零)伤害\s*$",
        Options, RegexTimeout);

    /// <summary>「该技能 ±N% 点燃 / 创伤 / 凋零几率」+ 可选尾注「，且附加 X - Y 基础 Z 伤害」。</summary>
    private static readonly Regex AilmentChanceRegex = new(
        @"^该技能\s*(?<sign>[+-])?\s*" + NumToken + @"\s*%\s*(?<anom>创伤|点燃|凋零)几率(?<tail>.*)$",
        Options, RegexTimeout);

    /// <summary>异常几率行尾注：「，且附加 5 - 5 基础凋零伤害」。</summary>
    private static readonly Regex ChanceTailFlatRegex = new(
        @"^[，,]\s*且附加\s*(?<lo>\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>\d+(?:\.\d+)?)\s*基础\s*(?<anom2>创伤|点燃|凋零)伤害\s*$",
        Options, RegexTimeout);

    /// <summary>「该技能附加 X - Y 基础创伤 / 点燃 / 凋零伤害」。</summary>
    private static readonly Regex AddedFlatRegex = new(
        @"^该技能\s*附加\s*(?<lo>\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>\d+(?:\.\d+)?)\s*基础\s*(?<anom>创伤|点燃|凋零)伤害\s*$",
        Options, RegexTimeout);

    /// <summary>「该技能 ±N% 技能范围」。</summary>
    private static readonly Regex RangeRegex = new(
        @"^该技能\s*(?<sign>[+-])?\s*" + NumToken + @"\s*%\s*技能范围\s*$",
        Options, RegexTimeout);

    /// <summary>「对移动速度加成的 N% 同样作用于该技能的额外攻击速度，至多额外 +M% 攻击速度」。</summary>
    private static readonly Regex MoveSpeedConversionRegex = new(
        @"^对移动速度加成的\s*(?<ratio>\d+(?:\.\d+)?)\s*%\s*同样作用于该技能的额外攻击速度\s*[，,]\s*至多额外\s*\+?\s*(?<cap>\d+(?:\.\d+)?)\s*%\s*攻击速度\s*$",
        Options, RegexTimeout);

    /// <summary>「该技能 +N 穿透次数」/「该技能 +N 弹射次数」（整行匹配，排除「该技能分裂出的小火球 +1 穿透次数」等子段行）。</summary>
    private static readonly Regex ProjectileStackRegex = new(
        @"^该技能\s*[+＋]\s*(?<n>\d+)\s*(?<kind>穿透次数|弹射次数)\s*[。；;]?\s*$",
        Options, RegexTimeout);

    /// <summary>「该技能发射的投射物永久穿透」。</summary>
    private static readonly Regex PermanentPenetrationRegex = new(
        @"^该技能发射的投射物永久穿透\s*[。；;]?\s*$",
        Options, RegexTimeout);

    /// <summary>「该技能引导时， -N% 移动速度」。</summary>
    private static readonly Regex ChannelMoveSpeedRegex = new(
        @"^该技能引导时\s*[，,]\s*(?<sign>[+-])?\s*(?<num>\d+(?:\.\d+)?)\s*%\s*移动速度\s*$",
        Options, RegexTimeout);

    /// <summary>「每 +1 额外引导层数上限，该技能额外 N% 伤害」。</summary>
    private static readonly Regex ExtraGuideStackDamageRegex = new(
        @"^每\s*[+＋]\s*(?<step>\d+)\s*额外引导层数上限\s*[，,]\s*该技能额外\s*(?<sign>[+-])?\s*(?<num>\d+(?:\.\d+)?)\s*%\s*伤害\s*$",
        Options, RegexTimeout);

    /// <summary>「每消耗 1 地面蓄能，该次技能额外 +N% 伤害」（第四批：9 个地面技能同名共用；+ 号可缺省）。</summary>
    private static readonly Regex GroundChargeExtraDamageRegex = new(
        @"^每消耗\s*(?<step>\d+)\s*(?:层\s*)?地面蓄能\s*[，,]\s*该次技能额外\s*(?<sign>[+-])?\s*(?<num>\d+(?:\.\d+)?)\s*%\s*伤害\s*$",
        Options, RegexTimeout);

    /// <summary>「每消耗 1 层地面蓄能，地面内的敌人额外 +N% 受到的该技能伤害」（第四批：侵蚀弹变体）。</summary>
    private static readonly Regex GroundChargeTakenDamageRegex = new(
        @"^每消耗\s*(?<step>\d+)\s*(?:层\s*)?地面蓄能\s*[，,]\s*地面内的敌人额外\s*(?<sign>[+-])?\s*(?<num>\d+(?:\.\d+)?)\s*%\s*受到(?:的)?该技能伤害\s*$",
        Options, RegexTimeout);

    /// <summary>
    /// 「每消耗 1 层地面蓄能，沼泽地面每次移动时的加成获得额外效果：额外 +N% 持续伤害（不对异常伤害生效）」
    /// （第四批补充：暗影之沼，按满层地面蓄能折算，仅作用于技能自身元素持续池）。
    /// </summary>
    private static readonly Regex GroundChargeDotExtraDamageRegex = new(
        @"^每消耗\s*(?<step>\d+)\s*(?:层\s*)?地面蓄能\s*[，,].*?额外\s*(?<sign>[+-])?\s*(?<num>\d+(?:\.\d+)?)\s*%\s*持续伤害\s*[（(]\s*不对异常伤害生效\s*[）)]\s*$",
        Options, RegexTimeout);

    // ===== 2027-01-01 第五批：机制说明行（登记为已实现，不产生数值） =====

    /// <summary>「该技能每 0.5 秒获得一层地面蓄能」（地面技能 11 个同名）：回复速度机制说明，不产生数值（默认按满层地面蓄能计算）。</summary>
    private static readonly Regex GroundChargeGainRegex = new(
        @"^该技能每\s*(?<sec>\d+(?:\.\d+)?)\s*秒获得一层地面蓄能\s*$",
        Options, RegexTimeout);

    /// <summary>「该技能基础地面数量上限为 N」（地面技能 10 个同名）：地面数量机制说明，不产生数值。</summary>
    private static readonly Regex GroundCountCapRegex = new(
        @"^该技能基础地面数量上限为\s*(?<n>\d+)\s*$",
        Options, RegexTimeout);

    /// <summary>「该技能的地面蓄能未回满时，无法消耗地面蓄能」（侵蚀弹）：机制说明，不产生数值（默认按满层计算）。</summary>
    private static readonly Regex GroundChargeNotFullRegex = new(
        @"^该技能的地面蓄能未回满时\s*[，,]\s*无法消耗地面蓄能\s*$",
        Options, RegexTimeout);

    /// <summary>「该技能只能生成 N 片地面」（暗影之沼）：机制说明，不产生数值。</summary>
    private static readonly Regex GroundPieceLimitRegex = new(
        @"^该技能只能生成\s*(?<n>\d+)\s*片地面\s*$",
        Options, RegexTimeout);

    /// <summary>「该技能造成的持续伤害状态无法扩散（不含异常状态）」（7 个技能同名）：机制说明，不产生数值。</summary>
    private static readonly Regex DotNoSpreadRegex = new(
        @"^该技能造成的持续伤害状态无法扩散\s*[（(]\s*不含异常状态\s*[）)]\s*$",
        Options, RegexTimeout);

    /// <summary>「该技能基础哨卫数量上限为 N」/「该技能最多只能放置 N 个哨卫」（哨卫技能 9 个同名）：机制说明，不产生数值。</summary>
    private static readonly Regex SentryCapRegex = new(
        @"^(?:该技能基础哨卫数量上限为\s*(?<n>\d+)|该技能最多只能放置\s*(?<n2>\d+)\s*个哨卫)\s*$",
        Options, RegexTimeout);

    /// <summary>「该技能引导时可以移动」/「引导该技能时可以移动」（引导技能 5 个同名）：机制说明，不产生数值。</summary>
    private static readonly Regex ChannelMoveAllowedRegex = new(
        @"^(?:该技能引导时可以移动|引导该技能时可以移动)\s*$",
        Options, RegexTimeout);

    /// <summary>「该技能无法被触媒技能辅助」（可带句号）：机制说明，不产生数值。</summary>
    private static readonly Regex NoTriggerSupportRegex = new(
        @"^该技能无法被触媒技能辅助\s*[。.]?\s*$",
        Options, RegexTimeout);

    /// <summary>「该技能和部分位移技能共享冷却时间」（可带句号）：机制说明，不产生数值。</summary>
    private static readonly Regex SharedCooldownRegex = new(
        @"^该技能和部分位移技能共享冷却时间\s*[。.]?\s*$",
        Options, RegexTimeout);

    /// <summary>
    /// 射线条数不受加成影响的机制说明（不产生数值；「射线条数」行按基础条数封顶由 AdditionalStatCalculator 的同一口径处理）：
    /// 「该技能发射的射线不受射线条数加成影响」（冰霜羁绊）/「不受射线条数加成和折射次数加成影响」（冰魄射线）/
    /// 「该技能的射线条数不受数量加成」（雷暴射线）/「该技能的射线数量不受射线条数影响」（流焰炎蛇引）。
    /// </summary>
    private static readonly Regex RayCountImmunityRegex = new(
        @"^(?:该技能发射的射线不受射线条数加成影响|不受射线条数加成(?:和折射次数加成)?影响|该技能的射线条数不受数量加成|该技能的射线数量不受射线条数影响)\s*$",
        Options, RegexTimeout);

    // ===== 2027-01-01 第五批：按行值换算的额外伤害（每 X → 该技能额外 N% 伤害） =====

    /// <summary>「每 +1% 攻击速度，该技能额外 N% 伤害」（群峰压顶 / 疾风裂地斩）：基数 = 「攻击速度加成」行普通攻速提高%。</summary>
    private static readonly Regex PerAttackSpeedDamageRegex = new(
        @"^每\s*[+＋]?\s*(?<step>\d+(?:\.\d+)?)\s*%\s*攻击速度\s*[，,]\s*该技能额外\s*(?<sign>[+-])?\s*(?<num>\d+(?:\.\d+)?)\s*%\s*伤害\s*$",
        Options, RegexTimeout);

    /// <summary>「该技能每 +1 投射物数量，额外 +N% 伤害」（碎冰刺击 / 雷光飞矢）：基数 = 「投射物数量」行实际总数。</summary>
    private static readonly Regex PerProjectileCountDamageRegex = new(
        @"^该技能每\s*[+＋]?\s*(?<step>\d+)\s*投射物数量\s*[，,]\s*额外\s*(?<sign>[+-])?\s*(?<num>\d+(?:\.\d+)?)\s*%\s*伤害\s*$",
        Options, RegexTimeout);

    /// <summary>「该技能每 1 投射物穿透次数， 额外 +N% 伤害」（炽炎穿弹；原文逗号后含多余空格）：基数 = 「穿透次数」行合计。</summary>
    private static readonly Regex PerPenetrationDamageRegex = new(
        @"^该技能每\s*(?<step>\d+)\s*投射物穿透次数\s*[，,]\s*额外\s*(?<sign>[+-])?\s*(?<num>\d+(?:\.\d+)?)\s*%\s*伤害\s*$",
        Options, RegexTimeout);

    /// <summary>「每 1 射线条数，该技能额外 +N% 伤害」（毁灭光炮）：基数 = 「射线条数」行实际条数。</summary>
    private static readonly Regex PerRayCountDamageRegex = new(
        @"^每\s*(?<step>\d+)\s*射线条数\s*[，,]\s*该技能额外\s*(?<sign>[+-])?\s*(?<num>\d+(?:\.\d+)?)\s*%\s*伤害\s*$",
        Options, RegexTimeout);

    // ===== 2027-01-01 第六批：机制说明行（第二批，登记为已实现、不产生数值） =====

    /// <summary>效果区标题行（可带内容，如「释放该技能获得回复：4秒内回复1160生命」）：「释放该技能获得亢奋 / 灵药效果 / 防护 / 回复 / 增益：」「释放该技能时获得防护 / 增益：」「释放该技能发出战吼：」「释放该技能嘲讽…并获得亢奋：」。</summary>
    private static readonly Regex BuffHeaderRegex = new(
        @"^(?:释放该技能(?:嘲讽[^：:\n]*?[，,]?\s*并)?获得(?:亢奋|灵药效果|防护|回复|增益)|释放该技能时获得(?:防护|增益)|释放该技能发出战吼)\s*[：:].*$",
        Options, RegexTimeout);

    /// <summary>「释放该技能诅咒指定范围内的敌人」（7 个诅咒技能同名）。</summary>
    private static readonly Regex CurseHeaderRegex = new(
        @"^释放该技能诅咒指定范围内的敌人\s*$",
        Options, RegexTimeout);

    /// <summary>「击败敌人可使该技能获得充能进度，充能进度达到 15 时，补充 1 点充能点数。…」（药剂 / 凝萃 18 个技能同名）。</summary>
    private static readonly Regex ChargeProgressRegex = new(
        @"^击败敌人可使该技能获得充能进度.*$",
        Options, RegexTimeout);

    /// <summary>周期说明行：「该技能每 N 秒获得一次破击蓄能」「该技能每间隔 N 秒自动召唤一次召唤物」「每隔 N 秒…」。</summary>
    private static readonly Regex PeriodicMechanicRegex = new(
        @"^(?:该技能每\s*\d+(?:\.\d+)?\s*秒获得一次破击蓄能|该技能每间隔\s*\d+(?:\.\d+)?\s*秒自动召唤一次召唤物|每隔\s*\d+(?:\.\d+)?\s*秒.*)$",
        Options, RegexTimeout);

    /// <summary>召唤数量上限：「该技能最多召唤 N 个召唤物」（含 Lv 成长列表）「该技能至多召唤 N 个闪电风暴」「该技能最多能够生成 N 个雷球」。</summary>
    private static readonly Regex SummonCapNoteRegex = new(
        @"^(?:该技能(?:最多|至多)召唤\s*\d+\s*个(?:召唤物|闪电风暴)(?:\s*\(Lv.*\))?|该技能最多能够生成\s*\d+\s*个雷球)\s*$",
        Options, RegexTimeout);

    /// <summary>单句机制说明：移动 / 击退 / 判定限制 / 光环影响说明等（不产生数值）。</summary>
    private static readonly Regex MechanicSentenceRegex = new(
        @"^(?:该技能的回复效果和时间也受灵药效果和时间影响"
        + @"|该技能具有反向击退"
        + @"|该技能无法造成凋零"
        + @"|该技能无法通过斩击几率获得斩击次数"
        + @"|该技能仅能击中 1 个敌人"
        + @"|该技能引导时[，,]能够穿过敌人"
        + @"|该技能引导时强制向前移动"
        + @"|该技能不受投射物尺寸影响"
        + @"|该技能不受折射次数影响"
        + @"|该技能的下落速度受施法速度加成，至多 \+100%，且下落速度不会低于基础值"
        + @"|该技能的分裂数量最大为 \d+"
        + @"|该技能发射的射线不受(?:射线长度|任何)加成影响"
        + @"|该技能造成击中冰冷伤害时，施加冰结"
        + @"|该技能造成持续伤害时，对敌人施加 \d+ 点加剧值，该效果冷却时间为 \d+ 秒"
        + @"|该技能影袭本体击中时，对该次命中的敌人 \d+ 距离内的敌人施加 \d+ 层麻痹，该效果具有 \d+ 秒间隔"
        + @"|该技能击中时，对敌人施加印记"
        + @"|该技能击中时，扩散敌人的印记状态至 \d+ 米内的其他敌人[（(]受技能范围属性影响[）)]"
        + @"|该技能击败敌人时，直接扩散敌人的印记状态至 \d+ 米内的其他敌人"
        + @"|该技能击败敌人时，.*再次触发该技能.*"
        + @"|该技能持续时，受到伤害时对敌人触发一次基础或强化技能.*"
        + @"|技能持续时，.*刷新该技能持续时间"
        + @"|技能释放期间再次点击该技能可以立即中断释放[。.]?"
        + @"|该技能击中时将已存在的暗影之沼移动至击中位置，该效果有 \d+(?:\.\d+)? 秒间隔时间"
        + @"|使用该技能时，如果\s*\d+\s*米内存在聚焰之核，则在 \d+ 秒后再次触发该技能"
        + @"|该技能击中时，收割 \d+(?:\.\d+)? 秒的持续伤害"
        + @"|任意情况下造成冰封时，若该技能没有破击蓄能，则立刻获得破击蓄能，该效果有 \d+ 秒间隔时间"
        + @"|对该技能的?破击蓄能回复速度的加成同样作用于(?:冰刺生成间隔|地裂扩散速度)"
        + @"|该技能击中时，获得战意"
        + @"|该技能技能击中时，获得 \d+ 点战意值"
        + @"|释放该技能时，标记自身十米范围内的敌人"
        + @"|释放该技能时将所有召唤物传送至角色自身身边"
        + @"|释放该技能将所有魔灵传送至指定地点"
        + @"|释放该技能创造一个跟随自身的区域，持续 \d+ 秒"
        + @"|释放该技能时，刷新自身已有的屏障"
        + @"|该技能释放时，如果拥有至少 \d+ 层坚韧祝福，则失去 \d+ 层坚韧祝福，获得额外防护\s*[:：]"
        + @"|每释放 \d+ 次其他技能，触发该技能"
        + @"|技能持续时，击中被该技能影响的敌人时获得 \d+ 层增益，间隔 \d+(?:\.\d+)? 秒"
        + @"|强化技能 \+\d+ 释放的地刺数量"
        // ===== 第六批（2027-01-01）机制说明补全 =====
        + @"|该技能释放的地刺\s*[+-]?\d+(?:\.\d+)?%\s*行进速度"
        + @"|敌人每有\s*\d+\s*点冰结值[，,]\s*该技能对其额外\s*[+-]?\d+(?:\.\d+)?%\s*伤害"
        + @"|如果\s*\d+\s*米内有首领敌人[，,]\s*该技能额外\s*[+-]?\d+(?:\.\d+)?%\s*激发效果"
        + @"|该技能击中时使敌人在\s*\d+(?:\.\d+)?\s*秒内额外\s*[+-]?\d+(?:\.\d+)?%\s*(?:受到的腐蚀伤害|移动速度)\s*[（(]叠乘[）)]\s*[，,]\s*上限\s*\d+\s*层"
        + @"|该技能的魔力消耗被替代为生命消耗"
        + @"|该技能击中时[，,]\s*[+-]?\d+(?:\.\d+)?%\s*几率造成减速"
        + @"|该技能释放时[，,]\s*\d+(?:\.\d+)?%\s*迷踪值上限的迷踪值"
        + @"|每秒消耗\s+技能持续时.*魔力"
        + @"|释放该技能后[，,]\s*使下一次爆裂锤额外\s*[+-]?\d+(?:\.\d+)?%\s*伤害"
        + @"|释放该技能时[，,]\s*如果召唤者拥有坚韧祝福[，,]\s*则消耗召唤者\s*\d+\s*层坚韧祝福[，,]\s*该次技能额外\s*[+-]?\d+(?:\.\d+)?%\s*伤害"
        + @"|该技能击中凋零的敌人时[，,]\s*移除\s*\d+\s*层凋零[，,]\s*并使该次技能额外\s*[+-]?\d+(?:\.\d+)?%\s*伤害"
        + @"|该技能被触发时[，,]\s*额外\s*[+-]?\d+(?:\.\d+)?%\s*伤害"
        // 同目标命中 / 霰弹衰减说明（数值由 SkillShotProfileResolver 解析，此处仅登记机制说明）
        + @"|该技能[^，,：:]*?可以(?:命中|击中)同一个敌人"
        + @"|该技能的霰弹效应衰减系数为\s*\d+(?:\.\d+)?%"
        // 范围 / 长度换算说明（各转换规则尚未纳入数值计算，仅登记机制说明）
        + @"|对该技能射线长度加成与额外加成的\s*\d+(?:\.\d+)?%\s*同样作用于该技能范围"
        + @"|对技能范围加成的\s*\d+(?:\.\d+)?%\s*作用于该技能的范围\s*[，,]\s*上限\s*\d+(?:\.\d+)?%"
        + @"|对技能范围的增加或减少的\s*\d+(?:\.\d+)?%\s*同样作用于该技能的幻影索敌范围\s*[，,]\s*上限\s*\d+(?:\.\d+)?%"
        // ===== 第七批（2027-01-01）机制说明补全 =====
        + @"|该技能分裂出的小火球\s*\+\d+\s*穿透次数"
        + @"|该技能的投射物分裂后\s*[，,]\s*分裂后的效果额外\s*-\d+(?:\.\d+)?%\s*伤害"
        + @"|该技能的分裂数量超过\s*\d+\s*后\s*[，,]\s*每超过\s*\d+\s*次\s*[，,]\s*额外\s*[+-]?\d+(?:\.\d+)?%\s*伤害.*"
        + @"|每波冰刺额外\s*\+?\d+(?:\.\d+)?%\s*击中伤害\s*[（(]叠乘[）)]"
        + @"|投射物持续\s*\d+(?:\.\d+)?\s*秒"
        + @"|技能持续时\s*[，,]\s*下\s*\d+\s*次其他非引导技能额外\s*\+?\d+(?:\.\d+)?%\s*击中伤害.*"
        + @"|该技能持续时\s*[，,]\s*\+?\d+(?:\.\d+)?%\s*冰冷抗性穿透"
        + @"|持续\s*\d+(?:\.\d+)?\s*秒(?:[，,].*)?"
        + @"|上限\s*\d+\s*层"
        + @"|多层技能效果叠乘生效"
        + @"|额外\s*\+\d+(?:\.\d+)?%\s*腐蚀伤害"
        + @"|最多增加\s*\d+\s*次"
        + @"|该技能\s*\+?\d+(?:\.\d+)?%\s*连续攻击几率"
        + @"|该技能\s*\d+(?:\.\d+)?%\s*物理伤害转化为(?:火焰|冰冷|冰霜|闪电|腐蚀)伤害"
        + @"|该技能召唤的召唤物\s*100%\s*物理伤害转化为(?:火焰|冰冷|冰霜|闪电|腐蚀)伤害"
        + @"|至少拥有\s*\d+\s*点统御值时\s*[，,]\s*该技能召唤的召唤物.*"
        + @"|该技能召唤的召唤物发射的投射物数量最大为\s*\d+"
        + @"|该技能\s*\+?\d+(?:\.\d+)?%\s*连携终结技增幅"
        + @"|每\s*1\s*点连携点\s*[，,]\s*该技能的连携起手技\s*\+?\d+(?:\.\d+)?%\s*技能范围"
        + @"|每消耗\s*1\s*点连携点\s*[，,]\s*该技能的连携终结技\s*\+?\d+(?:\.\d+)?%\s*技能范围"
        + @"|该技能的连携(?:起手技[12]?|终结技)额外\s*[+-]?\d+(?:\.\d+)?%\s*攻击速度"
        + @"|该技能的连携起手技击中时\s*[，,]\s*获得\s*\d+\s*层月晕"
        + @"|每消耗\s*1\s*点连携点\s*[，,]\s*额外造成一次伤害\s*[，,]\s*至多额外造成\s*\d+\s*次"
        + @"|每消耗\s*1\s*点连携点\s*[，,]\s*额外生成一个分身\s*[，,]\s*上限\s*\d+\s*个"
        + @"|分身的霰弹效应衰减系数为\s*\d+(?:\.\d+)?%"
        + @"|技能结束后移除敌人的印记"
        + @"|挥击时\s*[，,]\s*每进行\s*\d+\s*次连续攻击\s*[，,]\s*获得\s*\d+\s*次斩击次数"
        + @"|爆炸会移除锁链击中敌人的所有诅咒效果[。.]?"
        + @"|传送至\s*\d+(?:\.\d+)?\s*米内的随机敌人身边.*"
        + @"|仅限装备非引导、非位移、核心近战攻击技能时使用[。.]?"
        + @"|产生\s*\d+\s*次爆炸\s*[，,]\s*每次爆炸造成\s*\d+\s*-\s*\d+\s*法术.*伤害.*"
        + @"|撕咬蓄势上限\s*\d+\s*层"
        + @"|冷却时间无法增加到\s*\d+\s*秒以上"
        + @"|持续期间\s*[，,]\s*被发条核心辅助的技能获得来自异时空尤加的独特效果"
        // ===== 第八批（2027-01-01）机制说明补全 =====
        + @"|该技能暴击时获得\s*\d+\s*层增益\s*[，,]\s*间隔\s*\d+(?:\.\d+)?\s*秒"
        + @")\s*$",
        Options, RegexTimeout);

    /// <summary>投射物限制说明：「无法穿透 / 弹射 / 返回 / 召还」「不受穿透、弹射和返回效果影响」「不受投射物数量加成影响」「达到最大飞行距离后返回自身」等。</summary>
    private static readonly Regex ProjectileRestrictionRegex = new(
        @"^(?:该技能发射的投射物无法穿透、弹射(?:、返回)?或(?:召还|返回)"
        + @"|该技能发射的投射物无法弹射或无法穿透"
        + @"|该技能发射的投射物无法返回[。.]?"
        + @"|该技能发射的的(?:次级投射物|次级月刃|小型火球)无法返回，无法召还"
        + @"|该技能的投射物无法穿透、弹射、返回或召还"
        + @"|该技能发射的投射物不受穿透、弹射和返回效果影响"
        + @"|该技能发射的投射物不受投射物数量加成影响[。.]?"
        + @"|该技能发射的投射物数量不受投射物数量加成影响"
        + @"|该技能投射物数量不受加成影响"
        + @"|该技能发射的投射物达到最大飞行距离后，会返回自身)\s*$",
        Options, RegexTimeout);

    // ===== 第七批（2027-01-01）条件族 / 重复命中 / 召唤物条件 =====

    /// <summary>「投射物每 0.25 秒打击一次」（电火花）：与「投射物持续 1.5 秒」合并计算每次施放命中次数。</summary>
    private static readonly Regex SparkleIntervalRegex = new(
        @"^投射物每\s*(?<sec>\d+(?:\.\d+)?)\s*秒打击一次\s*$",
        Options, RegexTimeout);

    /// <summary>「投射物持续 1.5 秒」（电火花）：用于计算每次施放命中次数（floor(持续 ÷ 间隔)）。</summary>
    private static readonly Regex SparkleDurationRegex = new(
        @"^投射物持续\s*(?<sec>\d+(?:\.\d+)?)\s*秒\s*$",
        Options | RegexOptions.Multiline, RegexTimeout);

    /// <summary>「拥有战意时，该技能 +2 投射物穿透次数」（专注射击）：复用配置项「拥有战意」勾选。</summary>
    private static readonly Regex FocusedShotWillPenetrationRegex = new(
        @"^拥有战意时\s*[，,]\s*该技能\s*(?<sign>[+-])?\s*(?<n>\d+(?:\.\d+)?)\s*投射物穿透次数\s*$",
        Options, RegexTimeout);

    /// <summary>「每 10 点战意值使该技能对敌人的伤害根据与其的距离额外增加，至多对远处的敌人额外 +4% 伤害；该效果受到战意效果影响」（专注射击）：满值 100 点 × 战意效果。</summary>
    private static readonly Regex FocusedShotWillDistanceRegex = new(
        @"^每\s*10\s*点战意值使该技能对敌人的伤害根据与其的距离额外增加\s*[，,]\s*至多对远处的敌人额外\s*\+?\s*(?<n>\d+(?:\.\d+)?)\s*%\s*伤害(?:[；;]该效果受到战意效果影响)?\s*$",
        Options, RegexTimeout);

    /// <summary>「每波冰刺额外 +20% 技能范围」（霜陨冲击）：破击模式 1 基础 + 额外 N 波（默认 4 波）累加计入技能范围。</summary>
    private static readonly Regex PerWaveRangeRegex = new(
        @"^每波冰刺额外\s*\+?\s*(?<n>\d+(?:\.\d+)?)\s*%\s*技能范围\s*$",
        Options, RegexTimeout);

    /// <summary>「每 +1% 斩击几率，该技能连续攻击伤害额外递增 2%」（雷霆斩）：每 1% 斩击几率对应 N% 额外递增，由 MultistrikeCalculator 按「斩击几率」行折算。</summary>
    private static readonly Regex PerSlashChanceExtraIncrementRegex = new(
        @"^每\s*\+?\s*1\s*%\s*斩击几率\s*[，,]\s*该技能连续攻击伤害额外递增\s*(?<n>\d+(?:\.\d+)?)\s*%\s*$",
        Options, RegexTimeout);

    /// <summary>「连续攻击中，每攻击一次，该技能 +6% 攻击速度」（雷霆斩）：按连续攻击最大计数层数折算，由 MultistrikeCalculator 计入连续攻击攻速。</summary>
    private static readonly Regex PerContinuousAttackSpeedRegex = new(
        @"^连续攻击中\s*[，,]\s*每攻击一次\s*[，,]\s*该技能\s*\+\s*(?<n>\d+(?:\.\d+)?)\s*%\s*攻击速度\s*$",
        Options, RegexTimeout);

    /// <summary>「每 1 点统御值，该技能召唤的召唤物 0.5% 技能范围」/「每 20 点统御值，该技能召唤的召唤物 +10% 技能范围」（召唤物统御值 → 召唤物技能范围）。</summary>
    private static readonly Regex SummonDominanceRangeRegex = new(
        @"^每\s*(?<step>\d+(?:\.\d+)?)\s*点统御值\s*[，,]\s*该技能召唤的召唤物\s*(?<sign>[+-])?\s*(?<n>\d+(?:\.\d+)?)\s*%\s*技能范围\s*$",
        Options, RegexTimeout);

    /// <summary>「每 20 点统御值，该技能召唤的召唤物额外 +5% 伤害」（召唤物统御值 → 召唤物额外伤害）。</summary>
    private static readonly Regex SummonDominanceExtraDamageRegex = new(
        @"^每\s*(?<step>\d+(?:\.\d+)?)\s*点统御值\s*[，,]\s*该技能召唤的召唤物额外\s*(?<sign>[+-])?\s*(?<n>\d+(?:\.\d+)?)\s*%\s*伤害\s*$",
        Options, RegexTimeout);

    /// <summary>「每召唤 1 个蜘蛛坦克，该技能召唤的蜘蛛坦克额外 +3% 伤害」（召唤蜘蛛坦克）：按配置项「召唤物数量」（封顶技能上限 4）折算。</summary>
    private static readonly Regex SummonPerSummonExtraDamageRegex = new(
        @"^每召唤\s*1\s*个蜘蛛坦克\s*[，,]\s*该技能召唤的蜘蛛坦克额外\s*(?<sign>[+-])?\s*(?<n>\d+(?:\.\d+)?)\s*%\s*伤害\s*$",
        Options, RegexTimeout);

    /// <summary>「每有一个召唤物，所有召唤物额外 +4.5% 伤害」（机械军团）：按配置项「召唤物数量」折算。</summary>
    private static readonly Regex PerSummonAllExtraDamageRegex = new(
        @"^每有一个召唤物\s*[，,]\s*所有召唤物额外\s*(?<sign>[+-])?\s*(?<n>\d+(?:\.\d+)?)\s*%\s*伤害\s*$",
        Options, RegexTimeout);

    /// <summary>「每有一个召唤物，所有召唤物额外 +4% 移动速度」（机械军团）：按配置项「召唤物数量」折算。</summary>
    private static readonly Regex PerSummonAllMoveSpeedRegex = new(
        @"^每有一个召唤物\s*[，,]\s*所有召唤物额外\s*(?<sign>[+-])?\s*(?<n>\d+(?:\.\d+)?)\s*%\s*移动速度\s*$",
        Options, RegexTimeout);

    /// <summary>「锁链击中的敌人每受到 1 个诅咒效果影响，爆炸额外 25% 击中伤害（叠乘）」（恶意锁链）：按已启用诅咒技能数逐层叠乘。</summary>
    private static readonly Regex ShacklesPerCurseDamageRegex = new(
        @"^锁链击中的敌人每受到\s*1\s*个诅咒效果影响\s*[，,]\s*爆炸额外\s*(?<n>\d+(?:\.\d+)?)\s*%\s*击中伤害\s*[（(]叠乘[）)]\s*[。.]?\s*$",
        Options, RegexTimeout);

    /// <summary>「该技能发射的投射物每击中 1 个敌人，获得 1 层增益：附加 10% 冰冷伤害的火焰伤害，最多叠加 8 次，持续 4 秒」（炎鸟）：满层折算额外伤害。</summary>
    private static readonly Regex FirebirdStackRegex = new(
        @"^该技能发射的投射物每击中\s*1\s*个敌人\s*[，,]\s*获得\s*1\s*层增益\s*[：:]\s*附加\s*(?<n>\d+(?:\.\d+)?)\s*%\s*冰冷伤害的火焰伤害\s*[，,]\s*最多叠加\s*(?<cap>\d+)\s*次\s*[，,]\s*持续\s*\d+(?:\.\d+)?\s*秒\s*$",
        Options, RegexTimeout);

    /// <summary>霜陨冲击额外波数文本：「额外产生三波冰刺」。</summary>
    private static readonly Regex FrostImpactExtraWavesRegex = new(
        @"额外产生\s*(?<w>[一二三四五六七八九十\d]+)\s*波冰刺",
        Options, RegexTimeout);

    /// <summary>「至少为 3 / 4 阶时，…」阶数条件前缀（第六批口径：视为始终满足，剥去前缀后按普通行解析）。</summary>
    private static readonly Regex StagePrefixRegex = new(
        @"^(?:(?:该技能|技能)持续时\s*[，,]\s*)?至少为\s*\d+\s*阶时\s*[，,]\s*(?<rest>.+)$",
        Options, RegexTimeout);

    /// <summary>
    /// 「每有 N 支未发射的冰矢，该技能额外 +X% 伤害，上限 +M%」（追迹冰矢）/
    /// 「每有 100 最大生命值，该技能额外 X% 伤害，上限 +M%」（荆棘之域）/
    /// 「每 100 点最大魔力，该技能额外 +X% 伤害，至多 +M%」（月华斩）：
    /// 第六批口径「带上限的层数行按上限满层计」→ 直接取上限值 M% 作为额外伤害。
    /// </summary>
    private static readonly Regex CappedPerUnitDamageRegex = new(
        @"^每(?:有)?\s*(?<step>\d+(?:\.\d+)?)\s*(?<unit>[^，,]+?)\s*[，,]\s*该技能额外\s*(?<sign>[+-])?\s*(?<num>\d+(?:\.\d+)?)\s*%\s*伤害\s*[，,]\s*(?:上限|至多)\s*\+?\s*(?<cap>\d+(?:\.\d+)?)\s*%\s*$",
        Options, RegexTimeout);

    /// <summary>「每层引导层数使该技能 +N% 范围 / 每层引导层数使狂风 +N% 技能范围」（野蛮冲锋 / 呼啸烈风）：基数 = 「引导层数上限」行总值。</summary>
    private static readonly Regex PerGuideLayerRangeRegex = new(
        @"^每层引导层数使[^，,]*?\s*[+＋]?\s*(?<n>\d+(?:\.\d+)?)\s*%\s*(?:技能)?范围\s*$",
        Options, RegexTimeout);

    /// <summary>「每影响一个敌人，…，上限 N 层」（战吼 / 标记类）：按配置项「战吼影响敌人数量」（默认 5）取 min(配置, N) 层折算。</summary>
    private static readonly Regex PerEnemyStackRegex = new(
        @"^每影响一个敌人\s*[，,]\s*(?<effect>.+?)\s*[，,]\s*上限\s*(?<cap>\d+)\s*层\s*$",
        Options, RegexTimeout);

    /// <summary>「每层增益额外 N% 法术伤害；最多叠加 M 层」（奥术回环）：按满层 M 折算额外伤害。</summary>
    private static readonly Regex PerBuffLayerSpellDamageRegex = new(
        @"^每层增益额外\s*(?<sign>[+-])?\s*(?<n>\d+(?:\.\d+)?)\s*%\s*法术伤害\s*[；;]\s*最多叠加\s*(?<cap>\d+)\s*层\s*$",
        Options, RegexTimeout);

    /// <summary>「每层增益 +N% 暴击伤害，持续 X 秒，最多叠加 M 层」（炽焰旋风）：按满层 M 折算通用暴击伤害百分点。</summary>
    private static readonly Regex PerBuffLayerCritDamageRegex = new(
        @"^每层增益\s*(?<sign>[+-])?\s*(?<n>\d+(?:\.\d+)?)\s*%\s*暴击伤害\s*[，,]\s*持续\s*\d+(?:\.\d+)?\s*秒\s*[，,]\s*最多叠加\s*(?<cap>\d+)\s*层\s*$",
        Options, RegexTimeout);

    /// <summary>「每释放一次召唤技能，额外 +N% 召唤物伤害，最多叠加 M 层」（崛起之刃）：按满层 M 折算额外伤害。</summary>
    private static readonly Regex SummonerStackRegex = new(
        @"^每释放一次召唤技能\s*[，,]\s*额外\s*(?<sign>[+-])?\s*(?<n>\d+(?:\.\d+)?)\s*%\s*召唤物伤害\s*[，,]\s*最多叠加\s*(?<cap>\d+)\s*层\s*$",
        Options, RegexTimeout);

    // ===== 第八批（2027-01-01）：剩余 24 个「造成 N% 基础伤害的 X 伤害」召唤物技能 =====

    /// <summary>「如果该技能最近有暴击，额外 +10% 伤害」（烈焰暴燃 detailsText）：用户口径「最近暴击视为满足」→ 额外伤害 +10%。</summary>
    private static readonly Regex RecentCritExtraDamageRegex = new(
        @"^如果该技能最近有暴击\s*[，,]\s*额外\s*(?<sign>[+-])?\s*(?<n>\d+(?:\.\d+)?)\s*%\s*伤害\s*$",
        Options, RegexTimeout);

    /// <summary>「每层增益 +15% 技能范围，持续 2 秒，上限 15 层」（烈焰暴燃 detailsText）：按满层 15 层折算技能范围 +225%。</summary>
    private static readonly Regex PerBuffLayerSkillRangeRegex = new(
        @"^每层增益\s*(?<sign>[+-])?\s*(?<n>\d+(?:\.\d+)?)\s*%\s*技能范围\s*[，,]\s*持续\s*\d+(?:\.\d+)?\s*秒\s*[，,]\s*上限\s*(?<cap>\d+)\s*层\s*$",
        Options, RegexTimeout);

    /// <summary>「打击前方扇形区域两次，每次造成23% 基础伤害的攻击物理伤害」（双刃斩 simpleText）：每次施放命中 2 次。</summary>
    private static readonly Regex MultiStrikeHitsRegex = new(
        @"打击[^，,。]*?(?<hits>[一二两三四五六七八九十\d]+)\s*次\s*[，,]\s*每次造成",
        Options, RegexTimeout);

    /// <summary>第八批剩余 24 个召唤物技能（魔灵基础 / 强化 / 终极技能 + 模组召唤物技能）。</summary>
    private static readonly HashSet<string> Batch8SummonSkillIds = new(StringComparer.Ordinal)
    {
        "Overpower", "Onslaught_Punch", "Blazing_Dance", "Blazing_Incineration", "Molten_Rising",
        "Glacier_Ripples", "Lightning_Star", "Shattered_Stone", "Scattered_Mud", "Earthshatter",
        "Molten_Barrage", "All-Out_Volley", "Rockfall", "Kinetic_Thrust", "Overstrike", "Sweep",
        "Firebomb", "Pyromania", "Blade_of_Glory", "Ravaging_Slash", "Auric_Shot", "Javelin_of_Judgment",
        "Tailsweep", "Twinstrike",
    };

    /// <summary>
    /// 第八批：只写在 simpleText 中的区域 / 投射物 / 位移 / 击退等机制说明（用户口径「其余描述 → 全部仅机制说明」），
    /// 登记为 <see cref="SkillInnateEffect.MechanicNote"/>，数值恒 0，不进入任何属性行 / 乘区。
    /// </summary>
    private static readonly IReadOnlyDictionary<string, string[]> Batch8MechanicNotes = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["Overpower"] = new[] { "释放该技能猛击前方地面" },
        ["Onslaught_Punch"] = new[] { "向指定敌人冲刺，冲刺敌人身前时停止，并攻击前方矩形区域" },
        ["Blazing_Dance"] = new[] { "打击前方扇形区域" },
        ["Blazing_Incineration"] = new[] { "打击前方圆形区域" },
        ["Molten_Rising"] = new[] { "在前方连续生成四波火柱" },
        ["Glacier_Ripples"] = new[] { "打击前方扇形区域" },
        ["Lightning_Star"] = new[] { "向前发射 1 个投射物" },
        ["Shattered_Stone"] = new[] { "重击前方矩形区域" },
        ["Scattered_Mud"] = new[] { "打击前方圆形区域" },
        ["Earthshatter"] = new[] { "打击前方扇形区域" },
        ["Molten_Barrage"] = new[] { "在 1 秒内向周围螺旋发射 12 个投射物", "该技能发射的投射物不受投射物数量加成影响" },
        ["All-Out_Volley"] = new[] { "向前方发射 3 个投射物" },
        ["Rockfall"] = new[] { "在指定位置落下一波巨石，打击圆形区域" },
        ["Kinetic_Thrust"] = new[] { "打击前方扇形区域" },
        ["Overstrike"] = new[] { "打击前方矩形区域" },
        ["Sweep"] = new[] { "打击前方扇形区域" },
        ["Firebomb"] = new[] { "召唤无人机投掷炸弹，打击多个圆形区域" },
        ["Pyromania"] = new[] { "在前方矩形区域生成燃烧地面" },
        ["Blade_of_Glory"] = new[] { "打击前方扇形区域" },
        ["Ravaging_Slash"] = new[] { "打击前方矩形区域" },
        ["Auric_Shot"] = new[] { "向前方连续发射 3 个投射物" },
        ["Javelin_of_Judgment"] = new[] { "向前发射 1 个永久穿透的标枪投射物", "该技能发射的投射物不受投射物数量加成影响" },
        ["Tailsweep"] = new[] { "打击并击退前方扇形区域内的敌人" },
        ["Twinstrike"] = new[] { "打击前方扇形区域两次" },
    };

    /// <summary>「N 米每有一个敌人，该技能额外 X% 伤害，+Y% 技能范围，上限 K 层」（岩爆，阶数前缀剥离后）：按满层 K 折算额外伤害 + 技能范围。</summary>
    private static readonly Regex NearbyEnemyFullStackRegex = new(
        @"^(?<radius>\d+)\s*米每有一个敌人\s*[，,]\s*该技能额外\s*(?<dmg>[+-]?\d+(?:\.\d+)?)\s*%\s*伤害\s*[，,]\s*(?<rsign>[+-])?\s*(?<range>\d+(?:\.\d+)?)\s*%\s*技能范围\s*[，,]\s*上限\s*(?<cap>\d+)\s*层\s*$",
        Options, RegexTimeout);

    /// <summary>阶数前缀剥离后的裸增伤行：「额外 ±N% 伤害」/「终极技能额外 ±N% 伤害」（仅在剥离阶数前缀后尝试）。</summary>
    private static readonly Regex BareExtraDamageRegex = new(
        @"^(?:终极技能)?额外\s*(?<sign>[+-])?\s*(?<num>\d+(?:\.\d+)?)\s*%\s*伤害\s*$",
        Options, RegexTimeout);

    /// <summary>「该技能 ±N% 基础半径」（枯木蔓生，阶数前缀剥离后）：按技能范围普通提高计。</summary>
    private static readonly Regex BaseRadiusRegex = new(
        @"^该技能\s*(?<sign>[+-])?\s*(?<num>\d+(?:\.\d+)?)\s*%\s*基础半径\s*$",
        Options, RegexTimeout);

    /// <summary>「该技能消耗破击蓄能时，额外 +N% 技能范围」（裂地重击）：额外技能范围提高。</summary>
    private static readonly Regex BreakChargeRangeRegex = new(
        @"^该技能消耗破击蓄能时\s*[，,]\s*额外\s*(?<sign>[+-])?\s*(?<num>\d+(?:\.\d+)?)\s*%\s*技能范围\s*$",
        Options, RegexTimeout);

    /// <summary>从效果片段中提取带符号百分比（如「额外 +6% 召唤物伤害」→ +6，「自身受到伤害额外 -2%」→ -2）。</summary>
    private static readonly Regex PercentInTextRegex = new(
        @"(?<sign>[+-])?\s*(?<num>\d+(?:\.\d+)?)\s*%",
        Options, RegexTimeout);

    /// <summary>解析所选技能的自带词缀；非主动技能或未选择技能返回 <see cref="SkillInnateAffixResult.None"/>。</summary>
    /// <param name="skill">当前所选主动技能。</param>
    /// <param name="level">当前有效技能等级。</param>
    /// <param name="extraGuideStacks">
    /// 「额外引导层数上限」合计（计算页「引导层数上限」行的额外增量：词缀 + 英雄特性等，不含技能自身基础引导层数），
    /// 供「每 +1 额外引导层数上限，该技能额外 N% 伤害」按层数折算为额外伤害（多层同源加算、不叠乘）；默认 0。
    /// </param>
    /// <param name="groundChargePerStackOverridePercent">
    /// 英雄特性覆盖的「每消耗 1 地面蓄能」每层额外伤害百分比（如「与深海共舞」基础特性 Lv.5 人造月亮：26% → 32%）；默认 0 表示不覆盖。
    /// </param>
    /// <param name="groundChargeStacks">
    /// 满层地面蓄能层数（计算页「地面蓄能层数」行的总值：技能描述基础层数或默认 1 层 + Σ「+N 地面蓄能层数上限」），
    /// 供「每消耗 1 地面蓄能…额外 +N% 伤害」及其变体按满层折算；默认 1 层（即每层数值本身）。
    /// </param>
    /// <param name="warcryEnemyCount">
    /// 配置项「战吼影响敌人数量」（默认 5）：供「每影响一个敌人，…，上限 N 层」按 min(该值, N) 层折算；≤0 时不产生条目。
    /// </param>
    /// <param name="hasFightingWill">计算页是否勾选「拥有战意」（专注射击等条件行按此判定）。</param>
    /// <param name="fightingWillEffectFactor">「战意效果」倍率（战意满值 100 点得到的增伤再乘此倍率，默认 1.0）。</param>
    /// <param name="activeCurseSkillCount">已启用（已装配）的诅咒技能数量（恶意锁链「每个诅咒效果」按此折算）。</param>
    /// <param name="dominance">计算页「统御值」（召唤物统御条件行按此折算）。</param>
    /// <param name="summonCount">计算页「召唤物数量」（每召唤物/每蜘蛛坦克条件行按此折算）。</param>
    public static SkillInnateAffixResult Resolve(
        Skill? skill, int level, double extraGuideStacks = 0, double groundChargePerStackOverridePercent = 0,
        double groundChargeStacks = 1, int warcryEnemyCount = 5,
        bool hasFightingWill = false, double fightingWillEffectFactor = 1.0,
        int activeCurseSkillCount = 0, double dominance = 0, int summonCount = 0)
    {
        if (skill is null || skill.Kind != SkillKind.Active)
        {
            return SkillInnateAffixResult.None;
        }

        int effectiveLevel = Math.Max(1, level);
        string text = skill.TextAt(effectiveLevel);
        if (string.IsNullOrWhiteSpace(text))
        {
            return new SkillInnateAffixResult(true, skill.Id, skill.Name, effectiveLevel, Array.Empty<SkillInnateEffectEntry>(), 0, 0);
        }

        var entries = new List<SkillInnateEffectEntry>();
        var seenLines = new HashSet<string>(StringComparer.Ordinal);
        double moveRatio = 0;
        double moveCap = 0;
        foreach (string rawLine in text.Split('\n'))
        {
            string line = rawLine.Trim();
            if (line.Length == 0) continue;
            // 第七批（2027-01-01）：部分技能数据（如召唤幽浮魅影、碎月弧光斩）会整段重复同一批效果行，按原文去重避免重复计入。
            if (!seenLines.Add(line)) continue;
            if (!line.Contains("该技能", StringComparison.Ordinal)
                    && !line.StartsWith("对移动速度加成的", StringComparison.Ordinal)
                    && !line.StartsWith("对技能范围", StringComparison.Ordinal)
                    && !line.StartsWith("对该技能射线长度加成的", StringComparison.Ordinal)
                    && !line.StartsWith("每", StringComparison.Ordinal)
                    && !line.StartsWith("不受射线条数加成", StringComparison.Ordinal)
                    && !line.StartsWith("释放该技能", StringComparison.Ordinal)
                    && !line.StartsWith("技能持续时", StringComparison.Ordinal)
                    && !line.StartsWith("击败敌人", StringComparison.Ordinal)
                    && !line.StartsWith("每隔", StringComparison.Ordinal)
                    && !line.StartsWith("使用该技能", StringComparison.Ordinal)
                    && !line.StartsWith("任意情况下", StringComparison.Ordinal)
                    && !line.StartsWith("拥有战意时", StringComparison.Ordinal)
                    && !line.StartsWith("每秒消耗", StringComparison.Ordinal)
                    // 第七批（2027-01-01）：新增行的起始前缀（投射物重复命中 / 持续与上限说明 / 连携 / 召唤物 / 诅咒等）
                    && !line.StartsWith("投射物", StringComparison.Ordinal)
                    && !line.StartsWith("最多", StringComparison.Ordinal)
                    && !line.StartsWith("持续", StringComparison.Ordinal)
                    && !line.StartsWith("挥击时", StringComparison.Ordinal)
                    && !line.StartsWith("上限", StringComparison.Ordinal)
                    && !line.StartsWith("多层", StringComparison.Ordinal)
                    && !line.StartsWith("爆炸会移除", StringComparison.Ordinal)
                    && !line.StartsWith("锁链击中的敌人", StringComparison.Ordinal)
                    && !line.StartsWith("额外", StringComparison.Ordinal)
                    && !line.StartsWith("分身的", StringComparison.Ordinal)
                    && !line.StartsWith("技能结束后", StringComparison.Ordinal)
                    && !line.StartsWith("传送至", StringComparison.Ordinal)
                    && !line.StartsWith("仅限装备", StringComparison.Ordinal)
                    && !line.StartsWith("产生", StringComparison.Ordinal)
                    && !line.StartsWith("撕咬蓄势上限", StringComparison.Ordinal)
                    && !line.StartsWith("冷却时间", StringComparison.Ordinal))
            {
                continue;
            }

            // 第六批（2027-01-01）：阶数条件前缀「（该技能持续时，）至少为 N 阶时，…」按用户口径视为始终满足，
            // 剥去前缀后按普通行解析；解析结果条目的 Text 仍保留原文整行。
            Match stage = StagePrefixRegex.Match(line);
            string parseLine = stage.Success ? stage.Groups["rest"].Value.Trim() : line;
            int before = entries.Count;
            TryParseLine(skill, effectiveLevel, parseLine, entries, ref moveRatio, ref moveCap, extraGuideStacks, groundChargePerStackOverridePercent, groundChargeStacks, warcryEnemyCount, stage.Success,
                hasFightingWill, fightingWillEffectFactor, activeCurseSkillCount, dominance, summonCount);
            if (stage.Success && entries.Count > before)
            {
                for (int i = before; i < entries.Count; i++)
                {
                    entries[i] = entries[i] with { Contribution = entries[i].Contribution with { Text = line } };
                }
            }
        }

        // 第八批（2027-01-01）：剩余 24 个「造成 N% 基础伤害的 X 伤害」召唤物技能（魔灵 / 模组召唤物）。
        // 1) detailsText 中未出现在等级文本里的词缀行（烈焰暴燃：最近暴击 +10% / 每层增益满层技能范围 +225% / 阶数额外 +30%）；
        //    detailsText 中换行以字面「\n」转义存储（如「…间隔 0.01秒\n每层增益 +15% 技能范围…」），先还原为真实换行。
        // 2) simpleText 只写明的区域 / 投射物 / 位移 / 击退等机制说明（仅登记 MechanicNote，不产生数值）；
        // 3) simpleText 的重复打击（双刃斩「打击…两次，每次造成…」）→ 每次施放命中 2 次（RepeatingHitCount）。
        if (Batch8SummonSkillIds.Contains(skill.Id))
        {
            string details = (skill.DetailsText ?? string.Empty).Replace("\\n", "\n");
            foreach (string rawLine in details.Split('\n'))
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || !seenLines.Add(line)) continue;
                Match detailStage = StagePrefixRegex.Match(line);
                string parseLine = detailStage.Success ? detailStage.Groups["rest"].Value.Trim() : line;
                int beforeDetail = entries.Count;
                TryParseLine(skill, effectiveLevel, parseLine, entries, ref moveRatio, ref moveCap, extraGuideStacks,
                    groundChargePerStackOverridePercent, groundChargeStacks, warcryEnemyCount, detailStage.Success,
                    hasFightingWill, fightingWillEffectFactor, activeCurseSkillCount, dominance, summonCount);
                if (detailStage.Success && entries.Count > beforeDetail)
                {
                    for (int i = beforeDetail; i < entries.Count; i++)
                    {
                        entries[i] = entries[i] with { Contribution = entries[i].Contribution with { Text = line } };
                    }
                }
            }

            if (Batch8MechanicNotes.TryGetValue(skill.Id, out string[]? notes))
            {
                foreach (string note in notes)
                {
                    if (!seenLines.Add(note)) continue;
                    entries.Add(MakeEntry(SkillInnateEffect.MechanicNote, skill, effectiveLevel, "机制说明", note,
                        StatAffixContributionKind.Flat, 0, "机制说明"));
                }
            }

            string simpleText = skill.SimpleText ?? string.Empty;
            Match strike = MultiStrikeHitsRegex.Match(simpleText);
            if (strike.Success)
            {
                int hits = ParseSimpleChineseNumber(strike.Groups["hits"].Value);
                if (hits > 1)
                {
                    string sentence = simpleText.Split(new[] { '。', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                        .Select(s => s.Trim()).FirstOrDefault(s => s.Contains(strike.Value, StringComparison.Ordinal)) ?? strike.Value;
                    entries.Add(MakeEntry(SkillInnateEffect.RepeatingHitCount, skill, effectiveLevel, "重复打击",
                        sentence, StatAffixContributionKind.Flat, hits, "重复命中次数"));
                }
            }
        }

        return new SkillInnateAffixResult(
            true, skill.Id, skill.Name, effectiveLevel, entries, moveRatio, moveCap);
    }

    private static void TryParseLine(
        Skill skill, int level, string line, List<SkillInnateEffectEntry> entries,
        ref double moveRatio, ref double moveCap, double extraGuideStacks, double groundChargePerStackOverridePercent,
        double groundChargeStacks, int warcryEnemyCount, bool stageStripped,
        bool hasFightingWill, double fightingWillEffectFactor, int activeCurseSkillCount, double dominance, int summonCount)
    {
        Match m = MoveSpeedConversionRegex.Match(line);
        if (m.Success)
        {
            if (double.TryParse(m.Groups["ratio"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double ratio)
                && double.TryParse(m.Groups["cap"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double cap)
                && ratio > 0 && cap > 0)
            {
                // 同一技能重复声明时取首个有效声明。
                if (moveRatio <= 0)
                {
                    moveRatio = ratio;
                    moveCap = cap;
                }
            }

            return;
        }

        // 第五批（2027-01-01）：机制说明行 → 仅登记为 MechanicNote（数值 0），不进入任何属性行 / 乘区。
        // 第六批（2027-01-01）：补全第二批机制说明行（效果标题行 / 周期说明 / 召唤上限 / 单句机制说明 / 投射物限制等）。
        if (GroundChargeGainRegex.IsMatch(line)
            || GroundCountCapRegex.IsMatch(line)
            || GroundChargeNotFullRegex.IsMatch(line)
            || GroundPieceLimitRegex.IsMatch(line)
            || DotNoSpreadRegex.IsMatch(line)
            || SentryCapRegex.IsMatch(line)
            || ChannelMoveAllowedRegex.IsMatch(line)
            || NoTriggerSupportRegex.IsMatch(line)
            || SharedCooldownRegex.IsMatch(line)
            || RayCountImmunityRegex.IsMatch(line)
            || BuffHeaderRegex.IsMatch(line)
            || CurseHeaderRegex.IsMatch(line)
            || ChargeProgressRegex.IsMatch(line)
            || PeriodicMechanicRegex.IsMatch(line)
            || SummonCapNoteRegex.IsMatch(line)
            || MechanicSentenceRegex.IsMatch(line)
            || ProjectileRestrictionRegex.IsMatch(line))
        {
            entries.Add(MakeEntry(SkillInnateEffect.MechanicNote, skill, level, "机制说明", line,
                StatAffixContributionKind.Flat, 0, "机制说明"));
            return;
        }

        // 第八批（2027-01-01）：烈焰暴燃 detailsText 条件行（用户口径「全部折算」）：
        // 最近暴击视为满足 → 额外 +10%；每层增益 +15% 技能范围（上限 15 层）按满层 → 技能范围 +225%。
        m = RecentCritExtraDamageRegex.Match(line);
        if (m.Success)
        {
            if (!TryReadSignedDouble(m, out double recentCritDamage) || recentCritDamage == 0)
            {
                return;
            }

            entries.Add(MakeEntry(SkillInnateEffect.ExtraDamage, skill, level, "最近暴击·额外伤害", line,
                StatAffixContributionKind.Extra, recentCritDamage, "最近暴击增伤"));
            return;
        }

        m = PerBuffLayerSkillRangeRegex.Match(line);
        if (m.Success)
        {
            if (!TryParseFullStackValue(m, out double buffLayerRange))
            {
                return;
            }

            entries.Add(MakeEntry(SkillInnateEffect.SkillRange, skill, level, "每层增益·技能范围（满层）", line,
                StatAffixContributionKind.Percent, buffLayerRange, "每层增益·技能范围（满层）"));
            return;
        }

        // 第七批（2027-01-01）：条件族 / 重复命中 / 召唤物统御与召唤数量 / 诅咒数量 / 每波冰刺范围 / 战意 / 斩击转化等。
        if (TryParseBatch7Line(skill, level, line, entries, hasFightingWill, fightingWillEffectFactor,
                activeCurseSkillCount, dominance, summonCount))
        {
            return;
        }

        // 第六批（2027-01-01）：阶数条件前缀剥离后的裸增伤 / 基础半径行（「额外 +25% 伤害」「该技能 +15% 基础半径」等）。
        if (stageStripped)
        {
            m = BareExtraDamageRegex.Match(line);
            if (m.Success)
            {
                if (line.StartsWith("终极技能", StringComparison.Ordinal) && !skill.HasTag("终极技能"))
                {
                    // 第七批（2027-01-01，腐蚀还击）：所选技能没有「终极技能」标签时该行仅登记机制说明（用户口径）。
                    entries.Add(MakeEntry(SkillInnateEffect.MechanicNote, skill, level, "机制说明", line,
                        StatAffixContributionKind.Flat, 0, "机制说明"));
                    return;
                }

                if (!TryReadSignedValue(m, out double bareDamage) || bareDamage == 0) return;
                entries.Add(MakeEntry(SkillInnateEffect.ExtraDamage, skill, level, "额外伤害", line,
                    StatAffixContributionKind.Extra, bareDamage));
                return;
            }
        }

        // 第六批（2027-01-01）：「每层引导层数使… +N% 范围」→ 登记每层百分点，由 AppendRowScaledDamage 按「引导层数上限」行总值折算。
        m = PerGuideLayerRangeRegex.Match(line);
        if (m.Success)
        {
            if (!double.TryParse(m.Groups["n"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double perLayerRange) || perLayerRange == 0)
            {
                return;
            }

            entries.Add(MakeEntry(SkillInnateEffect.SkillRangePerGuideLayer, skill, level, "每层引导层数·技能范围", line,
                StatAffixContributionKind.Percent, perLayerRange, "每层引导层数·技能范围"));
            return;
        }

        // 第六批（2027-01-01）：「每影响一个敌人，…，上限 N 层」→ 按配置项「战吼影响敌人数量」（默认 5）取 min(配置, N) 层折算。
        m = PerEnemyStackRegex.Match(line);
        if (m.Success)
        {
            TryParsePerEnemyStack(skill, level, line, m, warcryEnemyCount, entries);
            return;
        }

        // 第六批（2027-01-01）：带上限的增益 / 召唤 / 每 N 单位行按满层上限折算（用户口径「剩下的按照满层」）。
        m = PerBuffLayerSpellDamageRegex.Match(line);
        if (m.Success)
        {
            if (!TryParseFullStackValue(m, out double buffedSpell))
            {
                return;
            }

            entries.Add(MakeEntry(SkillInnateEffect.ExtraDamage, skill, level, "每层增益·法术伤害（满层）", line,
                StatAffixContributionKind.Extra, buffedSpell, "每层增益·法术伤害（满层）"));
            return;
        }

        m = PerBuffLayerCritDamageRegex.Match(line);
        if (m.Success)
        {
            if (!TryParseFullStackValue(m, out double critDamageTotal))
            {
                return;
            }

            entries.Add(MakeEntry(SkillInnateEffect.CritDamage, skill, level, "每层增益·暴击伤害（满层）", line,
                StatAffixContributionKind.Percent, critDamageTotal, "每层增益·暴击伤害（满层）"));
            return;
        }

        m = SummonerStackRegex.Match(line);
        if (m.Success)
        {
            if (!TryParseFullStackValue(m, out double summonerTotal))
            {
                return;
            }

            entries.Add(MakeEntry(SkillInnateEffect.ExtraDamage, skill, level, "每层召唤物增伤（满层）", line,
                StatAffixContributionKind.Extra, summonerTotal, "每层召唤物增伤（满层）"));
            return;
        }

        m = CappedPerUnitDamageRegex.Match(line);
        if (m.Success)
        {
            if (!double.TryParse(m.Groups["cap"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double capValue) || capValue <= 0)
            {
                return;
            }

            if (!double.TryParse(m.Groups["num"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double perUnitValue) || perUnitValue == 0)
            {
                return;
            }

            bool negative = m.Groups["sign"].Value == "-" || perUnitValue < 0;
            double cappedTotal = negative ? -capValue : capValue;
            entries.Add(MakeEntry(SkillInnateEffect.ExtraDamage, skill, level, "上限满层增伤", line,
                StatAffixContributionKind.Extra, cappedTotal, "上限满层"));
            return;
        }

        m = NearbyEnemyFullStackRegex.Match(line);
        if (m.Success)
        {
            if (!int.TryParse(m.Groups["cap"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int nearbyCap) || nearbyCap <= 0)
            {
                return;
            }

            if (!double.TryParse(m.Groups["dmg"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double perEnemyDmg)
                || !double.TryParse(m.Groups["range"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double perEnemyRange))
            {
                return;
            }

            if (Math.Abs(perEnemyDmg) > 1e-9)
            {
                entries.Add(MakeEntry(SkillInnateEffect.ExtraDamage, skill, level, "每敌人增伤（满层）", line,
                    StatAffixContributionKind.Extra, perEnemyDmg * nearbyCap, "每敌人增伤（满层）"));
            }

            double signedRange = m.Groups["rsign"].Value == "-" ? -perEnemyRange : perEnemyRange;
            if (Math.Abs(signedRange) > 1e-9)
            {
                entries.Add(MakeEntry(SkillInnateEffect.SkillRange, skill, level, "每敌人技能范围（满层）", line,
                    StatAffixContributionKind.Percent, signedRange * nearbyCap, "每敌人技能范围（满层）"));
            }

            return;
        }

        m = BaseRadiusRegex.Match(line);
        if (m.Success)
        {
            if (!TryReadSignedValue(m, out double radiusValue) || radiusValue == 0) return;
            entries.Add(MakeEntry(SkillInnateEffect.SkillRange, skill, level, "基础半径", line,
                StatAffixContributionKind.Percent, radiusValue));
            return;
        }

        m = BreakChargeRangeRegex.Match(line);
        if (m.Success)
        {
            if (!TryReadSignedValue(m, out double breakRange) || breakRange == 0) return;
            entries.Add(MakeEntry(SkillInnateEffect.SkillRange, skill, level, "破击蓄能·技能范围", line,
                StatAffixContributionKind.Extra, breakRange, "破击蓄能·技能范围"));
            return;
        }

        // 第五批（2027-01-01）：按行值换算的额外伤害（每 +1% 攻击速度 / 每 +1 投射物数量 / 每 1 穿透次数 / 每 1 射线条数）。
        // 解析阶段登记「每 1 单位对应 N% 伤害」（Value = 每单位百分点 = 数值 ÷ step），由 CalculatorComputation 在首轮属性行结算后
        // 调用 AppendRowScaledDamage 折算为 ExtraDamage 条目。
        if (TryParseRowScaledDamage(skill, level, line, entries))
        {
            return;
        }

        // 「每 +1 额外引导层数上限，该技能额外 N% 伤害」：按词缀「引导层数上限」合计（额外层数）折成一个额外伤害乘区。
        m = ExtraGuideStackDamageRegex.Match(line);
        if (m.Success)
        {
            if (!int.TryParse(m.Groups["step"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int step) || step <= 0)
            {
                return;
            }

            if (!TryReadSignedValue(m, out double perStep) || perStep == 0)
            {
                return;
            }

            double stacks = Math.Max(0, extraGuideStacks);
            double steps = Math.Floor(stacks / step + 1e-9);
            double total = steps * perStep;
            if (Math.Abs(total) < 1e-9)
            {
                return;
            }

            // 同源多次加算为一个额外乘区 ×(1 + 总百分点 ÷ 100)（与祝福「每层额外 +X% 伤害」口径一致）。
            entries.Add(MakeEntry(
                SkillInnateEffect.ExtraDamage, skill, level, "额外引导层数上限", line,
                StatAffixContributionKind.Extra, total, "额外引导层数上限"));
            return;
        }

        // 「该技能 +N 穿透次数 / 弹射次数」「该技能发射的投射物永久穿透」：同名共用词缀，进入「穿透次数 / 弹射次数」行。
        m = ProjectileStackRegex.Match(line);
        if (m.Success)
        {
            if (!double.TryParse(m.Groups["n"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double count) || count <= 0)
            {
                return;
            }

            string kind = m.Groups["kind"].Value;
            SkillInnateEffect effect = kind == "穿透次数" ? SkillInnateEffect.ProjectilePenetration : SkillInnateEffect.ProjectileBounce;
            entries.Add(MakeEntry(effect, skill, level, kind, line, StatAffixContributionKind.Flat, count));
            return;
        }

        if (PermanentPenetrationRegex.IsMatch(line))
        {
            entries.Add(MakeEntry(SkillInnateEffect.PermanentPenetration, skill, level, "永久穿透", line,
                StatAffixContributionKind.Flat, 0, "永久穿透"));
            return;
        }

        // 「该技能引导时， -N% 移动速度」：引导时移动速度普通百分比（负值）。
        m = ChannelMoveSpeedRegex.Match(line);
        if (m.Success)
        {
            if (!TryReadSignedValue(m, out double speed) || speed == 0)
            {
                return;
            }

            entries.Add(MakeEntry(SkillInnateEffect.ChannelMoveSpeed, skill, level, "引导时移动速度", line,
                StatAffixContributionKind.Percent, speed));
            return;
        }

        // 「每消耗 1 层地面蓄能，沼泽地面每次移动时的加成获得额外效果：额外 +N% 持续伤害（不对异常伤害生效）」（暗影之沼）：
        // 按满层地面蓄能折算，仅作用于该技能自身元素持续池，不作用于异常伤害。
        m = GroundChargeDotExtraDamageRegex.Match(line);
        if (m.Success)
        {
            if (!int.TryParse(m.Groups["step"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int dotStep) || dotStep <= 0)
            {
                return;
            }

            if (!TryReadSignedValue(m, out double perStackDot) || perStackDot == 0)
            {
                return;
            }

            bool dotOverridden = groundChargePerStackOverridePercent > 0;
            double perLayerDot = dotOverridden ? groundChargePerStackOverridePercent : perStackDot;
            double totalDot = perLayerDot * Math.Max(1, groundChargeStacks);
            entries.Add(MakeEntry(SkillInnateEffect.DotExtraDamage, skill, level,
                dotOverridden ? "地面蓄能持续伤害（特性提高）" : "地面蓄能持续伤害", line,
                StatAffixContributionKind.Extra, totalDot, "地面蓄能·持续伤害"));
            return;
        }

        // 「每消耗 1 地面蓄能，该次技能额外 +N% 伤害」及其「地面内的敌人额外 +N% 受到的该技能伤害」变体（第四批，地面技能同名共用）：
        // 按满层地面蓄能折算为额外伤害乘区（满层 = 计算页「地面蓄能层数」行）；英雄特性「人造月亮」可将每层数值提高至 32%。
        m = GroundChargeExtraDamageRegex.Match(line);
        if (!m.Success)
        {
            m = GroundChargeTakenDamageRegex.Match(line);
        }

        if (m.Success)
        {
            if (!int.TryParse(m.Groups["step"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int step) || step <= 0)
            {
                return;
            }

            if (!TryReadSignedValue(m, out double perStack) || perStack == 0)
            {
                return;
            }

            bool overridden = groundChargePerStackOverridePercent > 0;
            double perLayer = overridden ? groundChargePerStackOverridePercent : perStack;
            double total = perLayer * Math.Max(1, groundChargeStacks);
            entries.Add(MakeEntry(SkillInnateEffect.ExtraDamage, skill, level,
                overridden ? "地面蓄能（特性提高）" : "地面蓄能", line,
                StatAffixContributionKind.Extra, total, "地面蓄能"));
            return;
        }

        m = SpeedRegex.Match(line);
        if (m.Success)
        {
            if (!TryReadSignedValue(m, out double value) || value == 0) return;
            bool isExtra = m.Groups["extra"].Success;
            string stat = m.Groups["stat"].Value;
            SkillInnateEffect effect = stat switch
            {
                "攻击速度" => isExtra ? SkillInnateEffect.ExtraAttackSpeed : SkillInnateEffect.NormalAttackSpeed,
                "施法速度" => isExtra ? SkillInnateEffect.ExtraCastSpeed : SkillInnateEffect.NormalCastSpeed,
                _ => SkillInnateEffect.CooldownRecovery,
            };
            StatAffixContributionKind kind = isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent;
            string affixName = stat == "冷却回复速度" ? "冷却回复速度" : isExtra ? $"额外{stat}" : stat;
            entries.Add(MakeEntry(effect, skill, level, affixName, line, kind, value));
            return;
        }

        m = DurationRegex.Match(line);
        if (m.Success)
        {
            if (!TryReadSignedValue(m, out double value) || value == 0) return;
            bool isExtra = m.Groups["extra"].Success;
            entries.Add(MakeEntry(SkillInnateEffect.SkillEffectDuration, skill, level,
                isExtra ? "额外持续时间" : "持续时间", line,
                isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value));
            return;
        }

        m = DamageRegex.Match(line);
        if (m.Success)
        {
            if (!TryReadSignedValue(m, out double value) || value == 0) return;
            bool isExtra = m.Groups["extra"].Success;
            entries.Add(MakeEntry(
                isExtra ? SkillInnateEffect.ExtraDamage : SkillInnateEffect.NormalDamage,
                skill, level, isExtra ? "额外伤害" : "伤害", line,
                isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value));
            return;
        }

        m = AilmentDamageRegex.Match(line);
        if (m.Success)
        {
            if (!TryReadSignedValue(m, out double value) || value == 0) return;
            bool isExtra = m.Groups["extra"].Success;
            string anom = m.Groups["anom"].Value;
            SkillInnateEffect effect = anom switch
            {
                "创伤" => SkillInnateEffect.TraumaExtraDamage,
                "点燃" => SkillInnateEffect.IgniteExtraDamage,
                _ => SkillInnateEffect.WitherExtraDamage,
            };
            entries.Add(MakeEntry(effect, skill, level,
                isExtra ? $"额外{anom}伤害" : $"{anom}伤害", line,
                isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value));
            return;
        }

        m = AilmentChanceRegex.Match(line);
        if (m.Success)
        {
            string tail = m.Groups["tail"].Value.Trim();
            string anom = m.Groups["anom"].Value;
            Match? tailMatch = null;
            if (tail.Length > 0)
            {
                tailMatch = ChanceTailFlatRegex.Match(tail);
                if (!tailMatch.Success || tailMatch.Groups["anom2"].Value != anom)
                {
                    // 带其他条件 / 后缀的几率行（如「，持续 4 秒」等）不按无条件自带词缀计入。
                    return;
                }
            }

            if (!TryReadSignedValue(m, out double chance) || chance == 0) return;
            double flat = 0;
            if (tail.Length > 0 && !TryReadMean(tailMatch!, out flat)) return;
            SkillInnateEffect chanceEffect = anom switch
            {
                "创伤" => SkillInnateEffect.TraumaChance,
                "点燃" => SkillInnateEffect.IgniteChance,
                _ => SkillInnateEffect.WitherChance,
            };
            entries.Add(MakeEntry(chanceEffect, skill, level, $"{anom}几率", line, StatAffixContributionKind.Percent, chance));
            if (tailMatch is not null)
            {
                SkillInnateEffect flatEffect = anom switch
                {
                    "创伤" => SkillInnateEffect.AddedTraumaFlat,
                    "点燃" => SkillInnateEffect.AddedIgniteFlat,
                    _ => SkillInnateEffect.AddedWitherFlat,
                };
                entries.Add(MakeEntry(flatEffect, skill, level, $"附加基础{anom}伤害", line, StatAffixContributionKind.BaseDamage, flat));
            }

            return;
        }

        m = AddedFlatRegex.Match(line);
        if (m.Success)
        {
            if (!TryReadMean(m, out double flat) || flat <= 0) return;
            string anom = m.Groups["anom"].Value;
            SkillInnateEffect effect = anom switch
            {
                "创伤" => SkillInnateEffect.AddedTraumaFlat,
                "点燃" => SkillInnateEffect.AddedIgniteFlat,
                _ => SkillInnateEffect.AddedWitherFlat,
            };
            entries.Add(MakeEntry(effect, skill, level, $"附加基础{anom}伤害", line, StatAffixContributionKind.BaseDamage, flat));
            return;
        }

        m = RangeRegex.Match(line);
        if (m.Success)
        {
            if (!TryReadSignedValue(m, out double value) || value == 0) return;
            entries.Add(MakeEntry(SkillInnateEffect.SkillRange, skill, level, "技能范围", line, StatAffixContributionKind.Percent, value));
        }
    }

    /// <summary>
    /// 第六批（2027-01-01）：解析「每影响一个敌人，…，上限 N 层」行（战吼 / 标记类）。
    /// 层数 = min(max(配置项「战吼影响敌人数量」, 0), 上限 N)；按效果片段分类映射到额外伤害 / 移动速度 / 破击蓄能回复速度 / 标记效果 / 受到的伤害减少。
    /// </summary>
    /// <summary>
    /// 第七批（2027-01-01）内置条件行解析：按用户逐项确认口径折算。
    /// </summary>
    private static bool TryParseBatch7Line(
        Skill skill, int level, string line, List<SkillInnateEffectEntry> entries,
        bool hasFightingWill, double fightingWillEffectFactor, int activeCurseSkillCount,
        double dominance, int summonCount)
    {
        // 电火花：「投射物每 0.25 秒打击一次」+「投射物持续 1.5 秒」→ 每次施放命中 6 次（floor(持续 ÷ 间隔)）。
        Match m = SparkleIntervalRegex.Match(line);
        if (m.Success)
        {
            if (!double.TryParse(m.Groups["sec"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double interval)
                || interval <= 0)
            {
                return true;
            }

            Match dm = SparkleDurationRegex.Match(skill.TextAt(level) ?? string.Empty);
            double duration = dm.Success
                && double.TryParse(dm.Groups["sec"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double d)
                ? d : 0;
            if (duration <= 0)
            {
                return true;
            }

            int hits = Math.Max(1, (int)Math.Floor(duration / interval + 1e-9));
            entries.Add(MakeEntry(SkillInnateEffect.RepeatingHitCount, skill, level, "投射物重复命中", line,
                StatAffixContributionKind.Flat, hits, "重复命中次数"));
            return true;
        }

        // 专注射击：「拥有战意时，该技能 +2 投射物穿透次数」→ 勾选「拥有战意」时 +2；未勾选记 0。
        m = FocusedShotWillPenetrationRegex.Match(line);
        if (m.Success)
        {
            TryReadSignedDouble(m, out double pen);
            entries.Add(MakeEntry(SkillInnateEffect.ProjectilePenetration, skill, level, "战意·投射物穿透", line,
                StatAffixContributionKind.Flat, hasFightingWill ? pen : 0, "战意投射物穿透"));
            return true;
        }

        // 专注射击：「每 10 点战意值…至多对远处的敌人额外 +4% 伤害；该效果受到战意效果影响」
        // → 满值 100 点（10 层）+ 战意效果倍率；未勾选「拥有战意」记 0。
        m = FocusedShotWillDistanceRegex.Match(line);
        if (m.Success)
        {
            TryReadSignedDouble(m, out double perTen);
            double total = hasFightingWill
                ? Math.Max(0, perTen) * (GameConstants.FightingWillMaxPoints / 10.0) * Math.Max(0, fightingWillEffectFactor)
                : 0;
            entries.Add(MakeEntry(SkillInnateEffect.ExtraDamage, skill, level, "战意·距离增伤", line,
                StatAffixContributionKind.Extra, total, "战意距离增伤"));
            return true;
        }

        // 霜陨冲击：「每波冰刺额外 +20% 技能范围」→ 4 波（基础 1 + 额外 3）累加 +80% 普通技能范围。
        m = PerWaveRangeRegex.Match(line);
        if (m.Success)
        {
            if (!double.TryParse(m.Groups["n"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double perWave))
            {
                return true;
            }

            int extraWaves = 0;
            Match wm = FrostImpactExtraWavesRegex.Match(skill.SimpleText ?? string.Empty);
            if (wm.Success) extraWaves = ParseSimpleChineseNumber(wm.Groups["w"].Value);
            if (extraWaves <= 0) extraWaves = 3;
            int waves = 1 + extraWaves;
            entries.Add(MakeEntry(SkillInnateEffect.SkillRange, skill, level, "每波冰刺·技能范围", line,
                StatAffixContributionKind.Percent, perWave * waves, "每波冰刺·技能范围"));
            return true;
        }

        // 雷霆斩：「每 +1% 斩击几率，该技能连续攻击伤害额外递增 2%」→ 每 1% 的速率，由 MultistrikeCalculator 按「斩击几率」行折算。
        m = PerSlashChanceExtraIncrementRegex.Match(line);
        if (m.Success)
        {
            if (!double.TryParse(m.Groups["n"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double perSlash)
                || perSlash == 0)
            {
                return true;
            }

            entries.Add(MakeEntry(SkillInnateEffect.ExtraIncrementPerSlashChance, skill, level, "斩击几率·连续攻击额外递增", line,
                StatAffixContributionKind.Percent, perSlash, "斩击几率转额外递增"));
            return true;
        }

        // 雷霆斩：「连续攻击中，每攻击一次，该技能 +6% 攻击速度」→ 每层速率，由 MultistrikeCalculator 按最大连续攻击计数折算。
        m = PerContinuousAttackSpeedRegex.Match(line);
        if (m.Success)
        {
            if (!double.TryParse(m.Groups["n"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double perAttack)
                || perAttack == 0)
            {
                return true;
            }

            entries.Add(MakeEntry(SkillInnateEffect.AttackSpeedPerContinuousAttack, skill, level, "连续攻击·攻速", line,
                StatAffixContributionKind.Percent, perAttack, "连续攻击每击攻速"));
            return true;
        }

        // 召唤物：每 N 点统御值 → 召唤物技能范围 / 额外伤害。
        m = SummonDominanceRangeRegex.Match(line);
        if (m.Success)
        {
            if (double.TryParse(m.Groups["step"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double step) && step > 0
                && TryReadSignedDouble(m, out double perStep))
            {
                double layers = Math.Max(0, Math.Floor(Math.Max(0, dominance) / step + 1e-9));
                entries.Add(MakeEntry(SkillInnateEffect.SummonSkillRange, skill, level, "统御值·召唤物技能范围", line,
                    StatAffixContributionKind.Percent, perStep * layers, "统御值召唤物技能范围"));
            }

            return true;
        }

        m = SummonDominanceExtraDamageRegex.Match(line);
        if (m.Success)
        {
            if (double.TryParse(m.Groups["step"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double step) && step > 0
                && TryReadSignedDouble(m, out double perStep))
            {
                double layers = Math.Max(0, Math.Floor(Math.Max(0, dominance) / step + 1e-9));
                entries.Add(MakeEntry(SkillInnateEffect.SummonExtraDamage, skill, level, "统御值·召唤物额外伤害", line,
                    StatAffixContributionKind.Extra, perStep * layers, "统御值召唤物增伤"));
            }

            return true;
        }

        // 召唤蜘蛛坦克：每召唤 1 个蜘蛛坦克 → +3% 召唤物额外伤害，按「召唤物数量」配置（封顶技能上限 4）。
        m = SummonPerSummonExtraDamageRegex.Match(line);
        if (m.Success)
        {
            if (TryReadSignedDouble(m, out double perSummon))
            {
                double layers = Math.Min(Math.Max(0, summonCount), 4);
                entries.Add(MakeEntry(SkillInnateEffect.SummonExtraDamage, skill, level, "每召唤蜘蛛坦克·额外伤害", line,
                    StatAffixContributionKind.Extra, perSummon * layers, "每召唤蜘蛛坦克增伤"));
            }

            return true;
        }

        // 机械军团：每有一个召唤物 → 所有召唤物额外伤害 / 额外移动速度，按「召唤物数量」配置折算。
        m = PerSummonAllExtraDamageRegex.Match(line);
        if (m.Success)
        {
            if (TryReadSignedDouble(m, out double perSummonDmg))
            {
                entries.Add(MakeEntry(SkillInnateEffect.SummonExtraDamage, skill, level, "每召唤物·所有召唤物额外伤害", line,
                    StatAffixContributionKind.Extra, perSummonDmg * Math.Max(0, summonCount), "每召唤物增伤"));
            }

            return true;
        }

        m = PerSummonAllMoveSpeedRegex.Match(line);
        if (m.Success)
        {
            if (TryReadSignedDouble(m, out double perSummonMove))
            {
                entries.Add(MakeEntry(SkillInnateEffect.SummonMoveSpeed, skill, level, "每召唤物·所有召唤物移动速度", line,
                    StatAffixContributionKind.Percent, perSummonMove * Math.Max(0, summonCount), "每召唤物移动速度"));
            }

            return true;
        }

        // 恶意锁链：锁链击中的敌人每受到 1 个诅咒效果影响，爆炸额外 25% 击中伤害（叠乘）→ 按已启用诅咒技能数逐层叠乘。
        m = ShacklesPerCurseDamageRegex.Match(line);
        if (m.Success)
        {
            if (!double.TryParse(m.Groups["n"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double perCurse)
                || perCurse <= 0)
            {
                return true;
            }

            int curses = Math.Max(0, activeCurseSkillCount);
            double factor = Math.Pow(1 + perCurse / 100.0, curses);
            double extraPercent = Math.Max(0, (factor - 1.0) * 100.0);
            entries.Add(MakeEntry(SkillInnateEffect.ExtraDamage, skill, level, "诅咒数量·爆炸额外伤害", line,
                StatAffixContributionKind.Extra, extraPercent, "诅咒数量增伤"));
            return true;
        }

        // 炎鸟：每击中 1 个敌人获得 1 层增益（附加 10% 冰冷伤害的火焰伤害），最多 8 层 → 满层 +80% 伤害。
        m = FirebirdStackRegex.Match(line);
        if (m.Success)
        {
            if (double.TryParse(m.Groups["n"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double perLayer)
                && int.TryParse(m.Groups["cap"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int cap)
                && cap > 0)
            {
                entries.Add(MakeEntry(SkillInnateEffect.ExtraDamage, skill, level, "每层增益·火焰伤害（满层）", line,
                    StatAffixContributionKind.Extra, perLayer * cap, "满层增伤"));
            }

            return true;
        }

        return false;
    }

    private static bool TryReadSignedDouble(Match m, out double value)
    {
        value = 0;
        if (!double.TryParse(m.Groups["n"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double raw))
        {
            return false;
        }

        string sign = m.Groups["sign"].Success ? m.Groups["sign"].Value : string.Empty;
        value = sign == "-" ? -Math.Abs(raw) : Math.Abs(raw);
        return true;
    }

    private static int ParseSimpleChineseNumber(string raw)
    {
        if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n))
        {
            return n;
        }

        return raw switch
        {
            "一" => 1,
            "二" or "两" => 2,
            "三" => 3,
            "四" => 4,
            "五" => 5,
            "六" => 6,
            "七" => 7,
            "八" => 8,
            "九" => 9,
            "十" => 10,
            _ => 0,
        };
    }

    private static void TryParsePerEnemyStack(
        Skill skill, int level, string line, Match m, int warcryEnemyCount, List<SkillInnateEffectEntry> entries)
    {
        if (!int.TryParse(m.Groups["cap"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int cap) || cap <= 0)
        {
            return;
        }

        int layers = Math.Min(Math.Max(0, warcryEnemyCount), cap);
        if (layers <= 0)
        {
            return;
        }

        string effectText = m.Groups["effect"].Value.Trim();
        Match pm = PercentInTextRegex.Match(effectText);
        if (!pm.Success
            || !double.TryParse(pm.Groups["num"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double perLayer)
            || perLayer == 0)
        {
            return;
        }

        bool negative = pm.Groups["sign"].Value == "-" || perLayer < 0;
        double signedPerLayer = negative ? -Math.Abs(perLayer) : Math.Abs(perLayer);

        if (effectText.Contains("受到伤害", StringComparison.Ordinal))
        {
            double reduction = Math.Abs(signedPerLayer) * layers;
            entries.Add(MakeEntry(SkillInnateEffect.DamageTakenReduction, skill, level, "战吼·受伤减少", line,
                StatAffixContributionKind.Reduction, reduction, "战吼·受伤减少"));
            return;
        }

        if (effectText.Contains("破击蓄能回复速度", StringComparison.Ordinal))
        {
            entries.Add(MakeEntry(SkillInnateEffect.BreakChargeRecovery, skill, level, "战吼·破击蓄能回复速度", line,
                StatAffixContributionKind.Percent, signedPerLayer * layers, "战吼·破击蓄能回复速度"));
            return;
        }

        if (effectText.Contains("标记效果", StringComparison.Ordinal))
        {
            entries.Add(MakeEntry(SkillInnateEffect.MarkEffect, skill, level, "战吼·标记效果", line,
                StatAffixContributionKind.Percent, signedPerLayer * layers, "战吼·标记效果"));
            return;
        }

        if (effectText.Contains("移动速度", StringComparison.Ordinal))
        {
            entries.Add(MakeEntry(SkillInnateEffect.MoveSpeed, skill, level, "战吼·移动速度", line,
                StatAffixContributionKind.Extra, signedPerLayer * layers, "战吼·移动速度"));
            return;
        }

        string label;
        if (effectText.Contains("连携终结技", StringComparison.Ordinal))
        {
            label = "战吼·连携终结技伤害";
        }
        else if (effectText.Contains("异常伤害", StringComparison.Ordinal))
        {
            label = effectText.Contains("破击", StringComparison.Ordinal) ? "战吼·破击异常伤害"
                : effectText.Contains("挥斩", StringComparison.Ordinal) ? "战吼·挥斩异常伤害"
                : "战吼·异常伤害";
        }
        else if (effectText.Contains("破击技能伤害", StringComparison.Ordinal))
        {
            label = "战吼·破击技能伤害";
        }
        else if (effectText.Contains("挥斩技能伤害", StringComparison.Ordinal))
        {
            label = "战吼·挥斩技能伤害";
        }
        else if (effectText.Contains("召唤物伤害", StringComparison.Ordinal))
        {
            label = "战吼·召唤物伤害";
        }
        else
        {
            label = "战吼·伤害";
        }

        entries.Add(MakeEntry(SkillInnateEffect.ExtraDamage, skill, level, label, line,
            StatAffixContributionKind.Extra, signedPerLayer * layers, label));
    }

    /// <summary>读取「每层 N% × 最多叠加 M 层」的满层折算值（带符号）。</summary>
    private static bool TryParseFullStackValue(Match m, out double total)
    {
        total = 0;
        if (!int.TryParse(m.Groups["cap"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int cap) || cap <= 0)
        {
            return false;
        }

        if (!double.TryParse(m.Groups["n"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double perLayer) || perLayer == 0)
        {
            return false;
        }

        bool negative = m.Groups["sign"].Value == "-" || perLayer < 0;
        total = (negative ? -Math.Abs(perLayer) : Math.Abs(perLayer)) * cap;
        return Math.Abs(total) > 1e-9;
    }

    /// <summary>
    /// 第五批：识别「每 X → 该技能额外 N% 伤害」换算行，登记为对应换算效果（Value = 每单位伤害百分点 = 数值 ÷ step）。
    /// 不匹配返回 false。
    /// </summary>
    private static bool TryParseRowScaledDamage(Skill skill, int level, string line, List<SkillInnateEffectEntry> entries)
    {
        Match m;
        SkillInnateEffect effect;
        string affixName;
        string label;
        if ((m = PerAttackSpeedDamageRegex.Match(line)).Success)
        {
            effect = SkillInnateEffect.ExtraDamagePerAttackSpeed;
            affixName = "攻击速度换算增伤";
            label = "每 +1% 攻击速度";
        }
        else if ((m = PerProjectileCountDamageRegex.Match(line)).Success)
        {
            effect = SkillInnateEffect.ExtraDamagePerProjectileCount;
            affixName = "投射物数量换算增伤";
            label = "每 +1 投射物数量";
        }
        else if ((m = PerPenetrationDamageRegex.Match(line)).Success)
        {
            effect = SkillInnateEffect.ExtraDamagePerPenetration;
            affixName = "穿透次数换算增伤";
            label = "每 1 投射物穿透次数";
        }
        else if ((m = PerRayCountDamageRegex.Match(line)).Success)
        {
            effect = SkillInnateEffect.ExtraDamagePerRayCount;
            affixName = "射线条数换算增伤";
            label = "每 1 射线条数";
        }
        else
        {
            return false;
        }

        if (!double.TryParse(m.Groups["step"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double step) || step <= 0)
        {
            return true;
        }

        if (!TryReadSignedValue(m, out double perStep) || perStep == 0)
        {
            return true;
        }

        entries.Add(MakeEntry(effect, skill, level, affixName, line, StatAffixContributionKind.Extra, perStep / step, label));
        return true;
    }

    /// <summary>
    /// 第五批（2027-01-01）：把「每 X → 该技能额外 N% 伤害」类技能自带词缀按首轮属性行结算值折算为额外伤害条目并追加。
    /// 用户确认口径（均同源加算为单一额外伤害乘区 ×(1 + 合计% ÷ 100)，不逐点叠乘）：
    /// <list type="bullet">
    ///   <item>「每 +1% 攻击速度，该技能额外 N% 伤害」：基数 = 计算页「攻击速度加成」行的普通攻击速度提高%（不含额外攻速乘区；负值按 0 计）；</item>
    ///   <item>「该技能每 +1 投射物数量，额外 +N% 伤害」：基数 = 计算页「投射物数量」行的实际投射物总数；</item>
    ///   <item>「该技能每 1 投射物穿透次数，额外 +N% 伤害」：基数 = 计算页「穿透次数」行合计；</item>
    ///   <item>「每 1 射线条数，该技能额外 +N% 伤害」：基数 = 计算页「射线条数」行实际条数（由 <paramref name="rayCount"/> 传入）。</item>
    /// </list>
    /// 无此类词缀、或折算值均为 0 时返回原结果对象（同一引用，调用方可据此跳过属性行重算）。
    /// </summary>
    /// <param name="innate">首轮解析结果（含换算规则条目）。</param>
    /// <param name="stats">首轮 <c>AffixStatCalculator.Calculate</c> 结算后的属性行。</param>
    /// <param name="rayCount">「射线条数」行实际条数（<see cref="AdditionalStatCalculator.CalculateRayCount"/>）。</param>
    /// <param name="guideLayerUpper">计算页「引导层数上限」行的总值（技能基础 + 词缀 + 英雄特性；默认 0），供「每层引导层数使… +N% 范围」折算。</param>
    public static SkillInnateAffixResult AppendRowScaledDamage(
        SkillInnateAffixResult innate,
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats,
        double rayCount,
        double guideLayerUpper = 0)
    {
        if (!innate.HasSkill || innate.Entries.Count == 0)
        {
            return innate;
        }

        bool hasScaled = false;
        foreach (SkillInnateEffectEntry entry in innate.Entries)
        {
            if (entry.Effect is SkillInnateEffect.ExtraDamagePerAttackSpeed
                or SkillInnateEffect.ExtraDamagePerProjectileCount
                or SkillInnateEffect.ExtraDamagePerPenetration
                or SkillInnateEffect.ExtraDamagePerRayCount
                or SkillInnateEffect.SkillRangePerGuideLayer)
            {
                hasScaled = true;
                break;
            }
        }

        if (!hasScaled)
        {
            return innate;
        }

        double attackSpeedBonus = stats.TryGetValue(CalcAffixStatRow.AttackSpeed, out StatAffixResult? attackSpeedRow)
            ? Math.Max(0, attackSpeedRow.PercentTotal) : 0;
        double projectileCount = stats.TryGetValue(CalcAffixStatRow.ProjectileCount, out StatAffixResult? projectileRow)
            ? Math.Max(1, projectileRow.ActualValue ?? projectileRow.ResultValue) : 1;
        double penetrationCount = stats.TryGetValue(CalcAffixStatRow.ProjectilePenetration, out StatAffixResult? penetrationRow)
            ? Math.Max(0, penetrationRow.ResultValue) : 0;

        List<SkillInnateEffectEntry>? added = null;
        foreach (SkillInnateEffectEntry entry in innate.Entries)
        {
            double baseValue;
            string unitLabel;
            string unitSuffix;
            SkillInnateEffect resultEffect = SkillInnateEffect.ExtraDamage;
            StatAffixContributionKind resultKind = StatAffixContributionKind.Extra;
            bool isRangeConversion = false;
            switch (entry.Effect)
            {
                case SkillInnateEffect.ExtraDamagePerAttackSpeed:
                    baseValue = attackSpeedBonus;
                    unitLabel = "攻击速度加成";
                    unitSuffix = "%";
                    break;
                case SkillInnateEffect.ExtraDamagePerProjectileCount:
                    baseValue = projectileCount;
                    unitLabel = "投射物数量";
                    unitSuffix = " 个";
                    break;
                case SkillInnateEffect.ExtraDamagePerPenetration:
                    baseValue = penetrationCount;
                    unitLabel = "穿透次数";
                    unitSuffix = " 次";
                    break;
                case SkillInnateEffect.ExtraDamagePerRayCount:
                    baseValue = Math.Max(1, rayCount);
                    unitLabel = "射线条数";
                    unitSuffix = " 条";
                    break;
                case SkillInnateEffect.SkillRangePerGuideLayer:
                    baseValue = Math.Max(0, guideLayerUpper);
                    unitLabel = "引导层数上限";
                    unitSuffix = " 层";
                    resultEffect = SkillInnateEffect.SkillRange;
                    resultKind = StatAffixContributionKind.Percent;
                    isRangeConversion = true;
                    break;
                default:
                    continue;
            }

            double perUnit = entry.Contribution.TotalValue;
            double total = perUnit * baseValue;
            if (baseValue <= 0 || Math.Abs(total) < 1e-9)
            {
                continue;
            }

            added ??= new List<SkillInnateEffectEntry>();
            string detail = isRangeConversion
                ? $"（{unitLabel} {FormatNum(baseValue)}{unitSuffix} × 每层 {FormatNum(perUnit)}% = +{FormatNum(total)}% 技能范围）"
                : $"（{unitLabel} {FormatNum(baseValue)}{unitSuffix} × 每单位 {FormatNum(perUnit)}% = 额外 +{FormatNum(total)}% 伤害）";
            added.Add(new SkillInnateEffectEntry(
                resultEffect,
                new StatAffixContribution(
                    SourceTab: "技能",
                    ItemTitle: innate.SkillName,
                    SourceBadge: "技能自带",
                    SlotLabel: "技能描述",
                    TierBadge: $"Lv.{innate.Level}",
                    AffixName: entry.Contribution.AffixName,
                    Text: $"{entry.Contribution.Text}{detail}",
                    Kind: resultKind,
                    Value: total,
                    Multiplier: 1,
                    CustomLabel: entry.Contribution.CustomLabel)));
        }

        return added is null ? innate : innate.Append(added);
    }

    private static string FormatNum(double value)
        => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static SkillInnateEffectEntry MakeEntry(
        SkillInnateEffect effect, Skill skill, int level, string affixName, string line,
        StatAffixContributionKind kind, double value, string customLabel = "技能自带")
    {
        var contribution = new StatAffixContribution(
            SourceTab: "技能",
            ItemTitle: skill.Name,
            SourceBadge: "技能自带",
            SlotLabel: "技能描述",
            TierBadge: $"Lv.{level}",
            AffixName: affixName,
            Text: line,
            Kind: kind,
            Value: value,
            Multiplier: 1,
            CustomLabel: customLabel);
        return new SkillInnateEffectEntry(effect, contribution);
    }

    /// <summary>读取带符号数值：区间取上限；前缀 +/- 决定符号（数值本身带符号时为绝对值基准）。</summary>
    private static bool TryReadSignedValue(Match m, out double value)
    {
        string raw = m.Groups["hi"].Success ? m.Groups["hi"].Value : m.Groups["num"].Value;
        if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
        {
            return false;
        }

        string sign = m.Groups["sign"].Success ? m.Groups["sign"].Value : string.Empty;
        if (sign == "-")
        {
            value = -Math.Abs(value);
        }
        else if (sign == "+")
        {
            value = Math.Abs(value);
        }

        return true;
    }

    /// <summary>读取区间均值（附加 X - Y 基础伤害 → (X + Y) ÷ 2）。</summary>
    private static bool TryReadMean(Match m, out double value)
    {
        value = 0;
        if (!double.TryParse(m.Groups["lo"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double lo)
            || !double.TryParse(m.Groups["hi"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double hi))
        {
            return false;
        }

        value = (lo + hi) / 2.0;
        return true;
    }
}
