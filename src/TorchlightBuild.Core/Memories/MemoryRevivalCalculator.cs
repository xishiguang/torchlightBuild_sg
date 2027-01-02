using System.Globalization;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;

namespace TorchlightBuild.Core.Memories;

/// <summary>追忆复苏词条的计算覆盖等级。</summary>
public enum MemoryRevivalCoverage
{
    /// <summary>未登记（不应出现）。</summary>
    Unknown = 0,

    /// <summary>已由本模块的虚拟词缀 / 专有乘区完全数值化。</summary>
    FullyCalculated = 1,

    /// <summary>可由本模块折算主要数值，但触发型 / 状态型机制仍以说明为准。</summary>
    PartiallyCalculated = 2,

    /// <summary>已由英雄特性 / 追忆槽位 / 特殊技能等既有专用模块结算，避免重复计入。</summary>
    AlreadyHandledElsewhere = 3,

    /// <summary>纯机制改写（无静态可折算数值），登记为机制说明供计算页展示。</summary>
    MechanismOnly = 4,
}

/// <summary>追忆复苏词条对「爆裂 / 爆裂术」的专有修正。</summary>
/// <param name="ExtraTriggersPerCooldown">
/// 每个爆裂基础冷却周期（0.3 秒）额外触发的次数。按用户口径：爆裂 / 爆裂术只看爆裂本身冷却上限，不看击中频率与暴击率；
/// 「震怒高吼」的「额外触发一次爆裂，冷却 0.3 秒」记 1，与爆裂本体同样吃冷却回复加成，
/// 实际额外频率 = 1 ÷ 爆裂有效冷却（而非固定 1 ÷ 0.3）。
/// </param>
/// <param name="DamageFactor">爆裂 / 爆裂术单次伤害乘区（如「额外 -20% 爆裂伤害」→ 0.8）。</param>
/// <param name="Note">明细说明文本。</param>
public sealed record BurstRevivalModifier(
    double ExtraTriggersPerCooldown = 0,
    double DamageFactor = 1.0,
    string Note = "")
{
    /// <summary>无修正。</summary>
    public static BurstRevivalModifier None { get; } = new();

    /// <summary>是否存在数值修正。</summary>
    public bool HasEffect => Math.Abs(ExtraTriggersPerCooldown) > 1e-9 || Math.Abs(DamageFactor - 1.0) > 1e-9;
}

/// <summary>一轮追忆复苏计算所需的上下文（全部为纯值，可在后台线程使用）。</summary>
public sealed record MemoryRevivalContext(
    double Intelligence = 0,
    int NearbyEnemyCount = 1,
    bool IsMonsterFrostbitten = false,
    bool IsMonsterTrauma = false,
    bool IsLifeOrShieldAtLeastHalf = false,
    bool RecentCoreSkillCast = false,
    bool IsSentryOrChannelSkill = false,
    IReadOnlyList<double>? RollValues = null)
{
    /// <summary>默认上下文（按满 roll、周围 1 名敌人、常规条件关闭）。</summary>
    public static MemoryRevivalContext Default { get; } = new();
}

/// <summary>
/// 单条已生效追忆复苏词条的计算结果。
/// <para>
/// <see cref="VirtualAffixLines"/> 为规范化虚拟词缀文本（按满 roll / 当前配置折算），
/// 注入本轮 <see cref="BuildAffixList"/> 副本后由既有属性、伤害、持续、祝福、召唤物等解析器统一结算，
/// 因此来源明细会完整显示「追忆复苏 · 词条名」。
/// </para>
/// </summary>
public sealed record MemoryRevivalEffects(
    string AffixId,
    string Name,
    IReadOnlyList<string> VirtualAffixLines,
    IReadOnlyList<string> MechanismNotes,
    BurstRevivalModifier Burst,
    double DeteriorationFromCorrosionPercent = 0,
    double DeteriorationFromCorrosionCapPercent = 0,
    MemoryRevivalCoverage Coverage = MemoryRevivalCoverage.Unknown)
{
    /// <summary>无生效词条。</summary>
    public static MemoryRevivalEffects Empty { get; } = new(
        string.Empty, string.Empty, Array.Empty<string>(), Array.Empty<string>(),
        BurstRevivalModifier.None, Coverage: MemoryRevivalCoverage.Unknown);

    /// <summary>是否存在会进入计算的值（虚拟词缀、爆裂修正或恶化折算）。</summary>
    public bool HasNumericEffect => VirtualAffixLines.Count > 0
        || Burst.HasEffect
        || Math.Abs(DeteriorationFromCorrosionPercent) > 1e-9;
}

/// <summary>
/// 追忆复苏词条统一计算入口（83 条：36 条通用复苏词缀 + 47 条英雄 / 特殊随机词缀）。
/// <para>
/// 角色最多只生效一条追忆复苏词缀（<see cref="MemoryRevivalRules.MaxActiveAffixes"/>），
/// 且英雄限定词条须通过 <see cref="MemoryRevivalRules.IsUsableBy"/> 校验；该校验在
/// <see cref="HeroTraitSnapshot.SelectedRevivalAffixId"/> 采集时已经完成。
/// </para>
/// <para>
/// 计算口径：数值区间按满 roll（或传入的 <see cref="MemoryRevivalContext.RollValues"/>）；
/// 条件型词缀按计算页对应勾选项（如「生命或护盾 ≥ 50%」「怪物被冰结 / 创伤」「最近释放核心技能」）折算，
/// 与工程其他条件词缀的「常驻生效」口径一致；纯触发 / 改写型机制登记为机制说明。
/// </para>
/// </summary>
public static class MemoryRevivalCalculator
{
    /// <summary>虚拟词缀来源页签。</summary>
    public const string SourceTab = "角色";

    /// <summary>虚拟词缀来源徽标。</summary>
    public const string SourceBadge = "追忆复苏";

    /// <summary>评估当前选中的追忆复苏词条；未装配或不可用时返回 <see cref="MemoryRevivalEffects.Empty"/>。</summary>
    public static MemoryRevivalEffects Evaluate(
        MemoryRevivalAffixDefinition? definition,
        MemoryRevivalContext? context = null)
    {
        if (definition is null)
        {
            return MemoryRevivalEffects.Empty;
        }

        MemoryRevivalContext ctx = context ?? MemoryRevivalContext.Default;
        string id = definition.Id;
        string name = definition.Name;
        IReadOnlyList<double> rolls = definition.NormalizeRollValues(ctx.RollValues);
        double Roll(int index, double fallback)
            => index < rolls.Count ? rolls[index] : fallback;

        // ---------- 通用复苏词缀（36 条，全英雄可用） ----------
        switch (id)
        {
            // -N% 全属性 // +M 全属性（T1/T2/T3）
            case "500100400": return Full(id, name, "-20% 全属性", "+100 全属性");
            case "500100401": return Full(id, name, "-15% 全属性", "+75 全属性");
            case "500100402": return Full(id, name, "-10% 全属性", "+50 全属性");

            // 每秒失去生命与护盾；生命或护盾 ≥ 50% 时额外 +N% 召唤物伤害
            case "500100600": return SummonLifeCost(id, name, ctx, "50", "80", "额外 +25% 召唤物伤害");
            case "500100601": return SummonLifeCost(id, name, ctx, "30", "50", "额外 +20% 召唤物伤害");
            case "500100602": return SummonLifeCost(id, name, ctx, "15", "30", "额外 +15% 召唤物伤害");

            // 核心攻击技能叠层攻速 + 满层周期性必双倍伤害（哨卫 / 引导除外）
            case "500100700": return CoreAttackStacks(id, name, ctx, 12, 25, "每释放第 4 次核心攻击技能必定双倍伤害");
            case "500100701": return CoreAttackStacks(id, name, ctx, 12, 16.6667, "每释放第 6 次核心攻击技能必定双倍伤害");
            case "500100702": return CoreAttackStacks(id, name, ctx, 6, 16.6667, "每释放第 6 次核心攻击技能必定双倍伤害");

            // 折磨额外收割回复速度 + 获得折磨时回复已损生命与护盾
            case "500100800": return TormentHarvest(id, name, 4, "7% 已损生命和护盾，间隔 0.3 秒");
            case "500100801": return TormentHarvest(id, name, 3, "5% 已损生命和护盾，间隔 0.3 秒");
            case "500100802": return TormentHarvest(id, name, 2, "3% 已损生命和护盾，间隔 0.5 秒");

            // 每 1 点智慧 → 法术暴击值（带上限）
            case "500101000": return WisdomSpellCrit(id, name, ctx.Intelligence, 1.4, Math.Max(205, Roll(0, 210)));
            case "500101001": return WisdomSpellCrit(id, name, ctx.Intelligence, 1.0, Math.Max(148, Roll(0, 160)));
            case "500101002": return WisdomSpellCrit(id, name, ctx.Intelligence, 1.0, Math.Max(96, Roll(0, 110)));

            // 每造成 10 次闪电伤害施加麻痹 + 麻痹效果
            case "500101100": return Partial(id, name, "+5% 麻痹效果", "每造成 10 次闪电伤害，对周围 10 米内敌人施加 5 层麻痹，间隔 0.5 秒（触发型机制按说明）");
            case "500101101": return Partial(id, name, "+5% 麻痹效果", "每造成 10 次闪电伤害，对周围 10 米内敌人施加 1 层麻痹，间隔 0.5 秒（触发型机制按说明）");
            case "500101102": return Partial(id, name, "-10% 麻痹效果", "每造成 10 次闪电伤害，对周围 10 米内敌人施加 1 层麻痹，间隔 0.5 秒（触发型机制按说明）");

            // 对冰结敌人 +N 暴击值
            case "500101200": return FrostbittenCrit(id, name, ctx, Roll(0, 150));
            case "500101201": return FrostbittenCrit(id, name, ctx, Roll(0, 110));
            case "500101202": return FrostbittenCrit(id, name, ctx, Roll(0, 75));

            // 周围 20 米内每有一个敌人 → +N% 加剧效果（带上限）
            case "500101300": return NearbyAggravation(id, name, ctx, 20, 120);
            case "500101301": return NearbyAggravation(id, name, ctx, 15, 90);
            case "500101302": return NearbyAggravation(id, name, ctx, 10, 60);

            // 对创伤状态敌人 +N% 护甲减伤穿透
            case "500101400": return TraumaArmorPen(id, name, ctx, Roll(0, 20));
            case "500101401": return TraumaArmorPen(id, name, ctx, Roll(0, 15));
            case "500101402": return TraumaArmorPen(id, name, ctx, Roll(0, 10));

            // 腐蚀伤害加成的 N% 同样作用于恶化伤害（带上限）
            case "500101500": return CorrosionDeterioration(id, name, 20, 40);
            case "500101501": return CorrosionDeterioration(id, name, 15, Math.Max(27, Roll(0, 30)));
            case "500101502": return CorrosionDeterioration(id, name, 10, Math.Max(18, Roll(0, 20)));

            // 0 号基础特性槽位：已由 MemoryLoadout / BuildAffixListBuilder 完整结算
            case "500101600": return BaseTraitSlot(id, name, "卓越及以下品质本源追忆，基础与随机词缀数值 -(55)%（满 roll）");
            case "500101601": return BaseTraitSlot(id, name, "稀有及以下品质本源追忆，基础与随机词缀数值 -(30)%（满 roll）");
            case "500101700": return BaseTraitSlot(id, name, "卓越及以下品质奋进追忆，基础与随机词缀数值 -(55)%（满 roll）");
            case "500101701": return BaseTraitSlot(id, name, "稀有及以下品质奋进追忆，基础与随机词缀数值 -(30)%（满 roll）");
            case "500101800": return BaseTraitSlot(id, name, "卓越及以下品质守己追忆，基础与随机词缀数值 -(55)%（满 roll）");
            case "500101801": return BaseTraitSlot(id, name, "稀有及以下品质守己追忆，基础与随机词缀数值 -(30)%（满 roll）");

            // ---------- 特殊随机词缀（47 条） ----------
            case "500200100":
                return Already(id, name, "爆裂更改为爆裂术并允许激活法术迸发；限定攻击触发改为击中触发；已由 SpecialSkillDatabase.ForHero / CalculatorViewModel 结算");
            case "500200200":
                return Full(id, name, new BurstRevivalModifier(
                    ExtraTriggersPerCooldown: 1,
                    DamageFactor: 0.8,
                    Note: "「震怒高吼」：按爆裂口径不考虑攻击暴击率与击中频率；额外触发一次爆裂（基础冷却 0.3 秒，与爆裂本体同样吃冷却回复加成）按 1 ÷ 爆裂有效冷却叠加；额外 -20% 爆裂伤害（×0.8）"));
            case "500200300":
                return Already(id, name, "护盾返还间隔作用于生命返还间隔、愠怒之灵自伤与承伤加成；已由 RecoveryCalculator / SeethingSpiritCalculator 结算");
            case "500200400":
                return Already(id, name, "愠怒之灵远程投射物、生成 15 点怒气与 +1 投射物 / 弹射 / 穿透；已由 SeethingSilhouetteTraitCalculator 结算");
            case "500200500":
                return Note(id, name, "释放特性技能后获得「向圣光忏悔」，持续 8 秒（状态型机制，按说明）");
            case "500200700":
                return Note(id, name, "施加冰结 / 点燃 / 麻痹时分别获得圣洗：冷漠 / 暴怒 / 怠惰，持续 8 秒（状态型机制，按说明）");
            case "500200800":
                return Partial(id, name, "额外 -20% 法术迸发击中伤害",
                    "时空幻象消耗法术迸发时也会尝试为尤加消耗法术迸发（触发型机制按说明）");
            case "500200900":
                return Partial(id, name, "额外 -99% 法术迸发充能速度", "额外 -20% 法术迸发击中伤害",
                    "使用技能时 100% 几率立即获得 2 层法术迸发充能，间隔 0.03 秒（触发型机制按说明）");
            case "500201000":
                return Already(id, name, "扭曲时空收割 1 秒 / 2 秒回复与释放间隔 1 秒；已由 SpacetimeElapseTraitCalculator 结算");
            case "500201100":
                return Already(id, name, "+200% 扭曲时空范围与 +40% 时空乱流持续时间；已由 SpacetimeElapseTraitCalculator 结算");
            case "500201200":
                return Note(id, name, "新增「人造月亮：本源」特殊追忆槽位（至臻及以下），该槽位基础与随机词缀数值减少 60%，基础特性最高级获得额外词缀");
            case "500201300":
                return Note(id, name, "新增「人造月亮：守己」特殊追忆槽位（至臻及以下），该槽位基础与随机词缀数值减少 60%，基础特性最高级获得额外词缀");
            case "500201400":
                return Note(id, name, "新增「人造月亮：奋进」特殊追忆槽位（至臻及以下），该槽位基础与随机词缀数值减少 60%，基础特性最高级获得额外词缀");
            case "500201500":
                return Note(id, name, "造成伤害时随机施加一种控制类状态（冰封与击退除外），优先施加未施加状态，间隔 1 秒");
            case "500201600":
                return Partial(id, name, "-50% 灵药技能效果", "药香瓶附加未选择的药材效果，已选择的药材及其效果不再生效");
            case "500201700":
                return Note(id, name, "额外 +80% 基础药香瓶附加的药材效果（药材效果按基础药香瓶配置折算）");
            case "500201800":
                return Note(id, name, "守望期间魔灵每使用 2 次强化技能触发终极技能；魔灵无法使用终极技能，额外 -45% 终极技能伤害");
            case "500201900":
                return Note(id, name, "守望期间魔灵每使用 1 次终极技能，+1 暖风层数上限（上限 7 层，持续至进入重聚状态）");
            case "500202000":
                return Note(id, name, "润物可施加给智械召唤物；存在魔灵时每 10 点生长值使智械召唤物额外 +5% 伤害（上限 +300%）；模组化技能冷却降至 0.1 秒");
            case "500202100":
                return Note(id, name, "润物附加五灵额外基础效果（寒冰 / 雷霆 / 火焰 / 磐石 / 腐化之灵）");
            case "500202300":
                return Note(id, name, "击中时额外 +3% 超载效果，最多叠加 30 层（叠乘），释放特性技能时清空层数");
            case "500202400":
                return Note(id, name, "智械召唤物附加玩家 9% 最大生命的基础生命与 6% 最大护盾的基础护盾");
            case "500202500":
                return Already(id, name, "核心技能被 40 级高阶元素冲击辅助；已由 CalculatorComputation 结算");
            case "500202600":
                return Already(id, name, "额外 -50% 冰结效果与每种状态视为 +50 冰结值（上限 350）；已由 GemmaTraitCalculator 结算");
            case "500202700":
                return Already(id, name, "99% 火焰伤害转化为腐蚀伤害与 20 级精密侵蚀贯注 / 腐化之灵增益；已由 GemmaTraitCalculator 结算");
            case "500202800":
                return Already(id, name, "华贵 / 崇高辅助对应的投射物速度与投射物伤害加成；已由 RangerOfGloryTraitCalculator 结算");
            case "500202900":
                return Already(id, name, "+2 偏斜上限、受击不消耗偏斜（持续 3 秒）与拥有偏斜额外 +20% 投射物伤害；已由 LethalFlashTraitCalculator / BlockStats 结算");
            case "500203000":
                return Already(id, name, "停止移动 +30% 升温 / +20% 格挡、移动时 -60% 抗性上限；已由 ZealotOfWarTraitCalculator / CalculatorComputation 结算");
            case "500203100":
                return Already(id, name, "对劲敌造成伤害获得游兴、5 层获得狩猎本能；已由 WindStalkerTraitCalculator 结算");
            case "500203200":
                return Already(id, name, "猫猫灵影可暴击且暴击时 10 秒内麻痹效果额外提高 50%；已由 EricaTraitCalculator 结算");
            case "500203300":
                return Already(id, name, "每释放三次寻仇生成幻影额外释放一次寻仇、额外 +30% 幻影伤害；已由 EricaTraitCalculator 结算");
            case "500203400":
                return Full(id, name, "+2 灵动祝福层数上限");
            case "500203600":
                return Already(id, name, "神域内免疫控制与诅咒、神域外 +1 所有祝福层数上限；已由 OracleTraitCalculator / HeroTraitEffects 结算");
            case "500203700":
                return Already(id, name, "拥有亵渎时额外 +50% 腐蚀伤害；已由 OracleTraitCalculator 结算");
            case "500203800":
                return Note(id, name, "炸弹造成伤害时可额外生成 3 个备用炸弹，生成几率为炸弹暴击率的 35%，额外 -60% 备用炸弹伤害");
            case "500203900":
                return Note(id, name, "+2 奇思爆破投射物数量，+100% 奇思效果，+40% 奇思讯号效果");
            case "500204000":
                return Already(id, name, "吟游状态下视为高歌、高歌不再额外减少移动速度；已由 SelenaTraitCalculator 结算");
            case "500204100":
                return Note(id, name, "对魔灵之源效果最终加成的 40% 同样作用于「暴虐」的光环效果加成");
            case "500204200":
                return Note(id, name, "对魔灵之源效果最终加成的 40% 同样作用于「法术增幅」的光环效果加成");
            case "500204300":
                return Note(id, name, "对魔灵之源效果最终加成的 40% 同样作用于「激进号令」的光环效果加成");
            case "500204400":
                return Note(id, name, "对魔灵之源效果最终加成的 40% 同样作用于「深层苦痛」的光环效果加成");
            case "500204500":
                return Note(id, name, "每拥有 2% 溢出的避免元素异常几率，+0.7% 几率元素抗性上限视为有效抗性 / 使敌人元素抗性反转");
            case "500204600":
                return Note(id, name, "额外 -50% 异常状态持续时间；收割时额外结算 35% 的剩余总持续伤害并移除目标所有持续伤害");
            case "500204700":
                return Already(id, name, "核心地面技能持续期间按移动速度加成自伤与提高范围内敌人承伤；已由 SelenaTraitCalculator 结算");
            case "500204800":
                return Already(id, name, "+1 全宇宙尤加存在上限（额外第四个满级特性）；已由 UltimateOneTraitCalculator / BuildState 结算");
            case "500204900":
                return Full(id, name, "+2 聚能祝福层数上限");
            case "500205000":
                return Full(id, name, "+2 坚韧祝福层数上限");

            default:
                return new MemoryRevivalEffects(
                    id, name, Array.Empty<string>(),
                    new[] { definition.EffectText },
                    BurstRevivalModifier.None, Coverage: MemoryRevivalCoverage.MechanismOnly);
        }
    }

    /// <summary>按追忆复苏词缀库枚举全部词条的评估结果与覆盖统计（供测试与文档校对）。</summary>
    public static IReadOnlyList<MemoryRevivalEffects> EvaluateCatalog(MemoryRevivalContext? context = null)
    {
        var result = new List<MemoryRevivalEffects>();
        foreach (MemoryRevivalAffixDefinition definition in MemoryRevivalDatabase.Default.All)
        {
            result.Add(Evaluate(definition, context));
        }

        return result;
    }

    /// <summary>把追忆复苏计算结果注入本轮词缀列表副本；返回新列表（无数值效果时原样返回）。</summary>
    public static BuildAffixList Inject(BuildAffixList list, MemoryRevivalEffects effects)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(effects);
        if (effects.VirtualAffixLines.Count == 0)
        {
            return list;
        }

        var lines = new List<BuildAffixLine>(effects.VirtualAffixLines.Count);
        foreach (string line in effects.VirtualAffixLines)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            lines.Add(new BuildAffixLine(effects.Coverage == MemoryRevivalCoverage.PartiallyCalculated ? "折算值" : "复苏数值",
                string.Empty, effects.Name, line, IsEmpty: false));
        }

        var group = new BuildAffixGroup(
            SourceTab, SourceBadge, $"追忆复苏 · {effects.Name}",
            $"{effects.AffixId} · 虚拟词缀参与计算",
            "#E8C478", lines);

        var groups = new List<BuildAffixGroup>(list.Groups.Count + 1) { group };
        groups.AddRange(list.Groups);
        return list with { Groups = groups };
    }

    private static MemoryRevivalEffects Full(
        string id, string name, params string[] virtualLines)
        => new(id, name, virtualLines, Array.Empty<string>(), BurstRevivalModifier.None,
            Coverage: MemoryRevivalCoverage.FullyCalculated);

    private static MemoryRevivalEffects Full(
        string id, string name, BurstRevivalModifier burst)
        => new(id, name, Array.Empty<string>(), new[] { burst.Note }, burst,
            Coverage: MemoryRevivalCoverage.FullyCalculated);

    private static MemoryRevivalEffects Partial(
        string id, string name, string virtualLine, string note)
        => new(id, name, Lines(virtualLine), new[] { note }, BurstRevivalModifier.None,
            Coverage: MemoryRevivalCoverage.PartiallyCalculated);

    private static MemoryRevivalEffects Partial(
        string id, string name, string virtualLine1, string virtualLine2, string note)
        => new(id, name, Lines(virtualLine1, virtualLine2), new[] { note }, BurstRevivalModifier.None,
            Coverage: MemoryRevivalCoverage.PartiallyCalculated);

    private static IReadOnlyList<string> Lines(params string[] lines)
        => lines.Where(l => !string.IsNullOrWhiteSpace(l)).ToArray();

    private static MemoryRevivalEffects Note(string id, string name, string note)
        => new(id, name, Array.Empty<string>(), new[] { note }, BurstRevivalModifier.None,
            Coverage: MemoryRevivalCoverage.MechanismOnly);

    private static MemoryRevivalEffects Already(string id, string name, string note)
        => new(id, name, Array.Empty<string>(), new[] { note }, BurstRevivalModifier.None,
            Coverage: MemoryRevivalCoverage.AlreadyHandledElsewhere);

    private static MemoryRevivalEffects SummonLifeCost(
        string id, string name, MemoryRevivalContext ctx, string lifeLoss, string shieldLoss, string summonLine)
    {
        var lines = ctx.IsLifeOrShieldAtLeastHalf ? new[] { summonLine } : Array.Empty<string>();
        return new MemoryRevivalEffects(id, name, lines,
            new[] { $"每秒失去 {lifeLoss} 点生命和 {shieldLoss} 点护盾；生命或护盾 ≥ 50% 时 {summonLine}（按计算页勾选项生效）" },
            BurstRevivalModifier.None,
            Coverage: ctx.IsLifeOrShieldAtLeastHalf ? MemoryRevivalCoverage.FullyCalculated : MemoryRevivalCoverage.PartiallyCalculated);
    }

    private static MemoryRevivalEffects CoreAttackStacks(
        string id, string name, MemoryRevivalContext ctx, double speedPercent, double doubleChancePercent, string periodicNote)
    {
        if (ctx.IsSentryOrChannelSkill)
        {
            return Note(id, name, $"哨卫和引导技能除外，不计入该词缀：{periodicNote}");
        }

        if (!ctx.RecentCoreSkillCast)
        {
            return Partial(id, name, string.Empty, $"{periodicNote}（按计算页「最近释放核心技能」勾选折算；当前未勾选）");
        }

        return Full(id, name,
            $"+{Num(speedPercent)}% 攻击速度",
            $"+{Num(doubleChancePercent)}% 双倍伤害几率");
    }

    private static MemoryRevivalEffects TormentHarvest(string id, string name, double extraSpeedPercent, string healNote)
        => Partial(id, name, $"额外 +{Num(extraSpeedPercent)}% 收割回复速度",
            $"折磨获得额外效果：获得折磨时回复 {healNote}（回复为触发型机制，按说明）");

    private static MemoryRevivalEffects WisdomSpellCrit(string id, string name, double intelligence, double perPoint, double cap)
    {
        double value = Math.Min(cap, Math.Max(0, intelligence) * perPoint);
        return Full(id, name, $"+{Num(value)}% 法术暴击值");
    }

    private static MemoryRevivalEffects FrostbittenCrit(string id, string name, MemoryRevivalContext ctx, double value)
        => ctx.IsMonsterFrostbitten
            ? Full(id, name, $"+{Num(value)} 暴击值")
            : Partial(id, name, string.Empty, $"对冰结的敌人 +{Num(value)} 暴击值（计算页未勾选「怪物被冰结」，当前不计入）");

    private static MemoryRevivalEffects NearbyAggravation(string id, string name, MemoryRevivalContext ctx, double perEnemy, double cap)
    {
        double value = Math.Min(cap, Math.Max(0, ctx.NearbyEnemyCount) * perEnemy);
        return Full(id, name, $"+{Num(value)}% 加剧效果");
    }

    private static MemoryRevivalEffects TraumaArmorPen(string id, string name, MemoryRevivalContext ctx, double value)
        => ctx.IsMonsterTrauma
            ? Full(id, name, $"+{Num(value)}% 护甲减伤穿透")
            : Partial(id, name, string.Empty, $"对创伤状态下的敌人 +{Num(value)}% 护甲减伤穿透（计算页未勾选「怪物处于创伤状态」，当前不计入）");

    private static MemoryRevivalEffects CorrosionDeterioration(string id, string name, double ratio, double cap)
        => new(id, name, Array.Empty<string>(),
            new[] { $"对腐蚀伤害加成的 {Num(ratio)}% 同样作用于恶化伤害，上限 +{Num(cap)}%" },
            BurstRevivalModifier.None,
            DeteriorationFromCorrosionPercent: ratio,
            DeteriorationFromCorrosionCapPercent: cap,
            Coverage: MemoryRevivalCoverage.FullyCalculated);

    private static MemoryRevivalEffects BaseTraitSlot(string id, string name, string note)
        => Already(id, name, $"已由 MemoryLoadout 0 号基础特性槽位结算：{note}");

    private static string Num(double value)
        => Math.Abs(value) < 1e-9 ? "0" : value.ToString("0.##", CultureInfo.InvariantCulture);
}
