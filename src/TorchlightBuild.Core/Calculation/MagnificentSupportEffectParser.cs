using System.Globalization;
using System.Text.RegularExpressions;

namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 专属辅助（华贵 / 崇高，带 <c>TierTexts</c> 的辅助）Tier 档位效果行的数值解析。
/// <para>
/// 口径（2027-01-02 用户确认）：只做能直接折算为数值的行；无法折算的机制行（替换技能、触发新效果、
/// 伤害对象限定为爆炸 / 幻影 / 连携起手技等）不进入计算也不登记为「已实现」，继续留在未实现清单。
/// </para>
/// <para>
/// 条件行口径与普通辅助一致：条件可取自配置 / 状态上下文（冰封敌人、周围敌人数量、已损生命、移动、引导层数），
/// 带上限层数的叠层行按满层折算（明确写明「叠乘」的按叠乘，其余按加算）；「至多额外 +N%」类距离衰减行按上限折算。
/// </para>
/// </summary>
public static class MagnificentSupportEffectParser
{
    private const string Num =
        @"(?:\(\s*(?<lo>[+-]?\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>[+-]?\d+(?:\.\d+)?)\s*\)|(?<num>[+-]?\d+(?:\.\d+)?))";
    private const string Outer = @"(?:(?<outer>[+-])\s*)?";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(1);
    private const RegexOptions Options = RegexOptions.Compiled | RegexOptions.CultureInvariant;

    // 无条件额外伤害：被辅助技能额外 +(6.5–7.0)% 伤害 / (-8–-6)% 伤害 / 击中伤害
    private static readonly Regex UnconditionalExtraDamageRegex = new(
        @"^被辅助技能额外\s*" + Outer + Num + @"\s*%\s*(?<kind>击中伤害|伤害)$", Options, Timeout);

    // 无条件属性行：被辅助技能额外 +(10–14)% 冷却回复速度 / 贯注速度 / 技能范围 / 投射物速度
    private static readonly Regex UnconditionalStatRegex = new(
        @"^被辅助技能额外\s*" + Outer + Num + @"\s*%\s*(?<kind>冷却回复速度|贯注速度|技能范围|投射物速度)$", Options, Timeout);

    // 召唤物无条件：被辅助技能召唤的召唤物额外 (-19.0–-17.5)% 伤害 / +N% 生命
    private static readonly Regex SummonUnconditionalRegex = new(
        @"^被辅助技能召唤的召唤物额外\s*" + Outer + Num + @"\s*%\s*(?<kind>伤害|生命)$", Options, Timeout);

    // 条件：被辅助技能（召唤物）对冰封的敌人额外 +N% 伤害
    private static readonly Regex FrozenExtraDamageRegex = new(
        @"^(?<summon>被辅助技能召唤的召唤物|被辅助技能)对冰封的敌人额外\s*" + Outer + Num + @"\s*%\s*(?<kind>伤害)$", Options, Timeout);

    // 条件：周围只有一个敌人时，被辅助技能额外 +N% 伤害
    private static readonly Regex SingleEnemyRegex = new(
        @"^周围只有一个敌人时，被辅助技能额外\s*" + Outer + Num + @"\s*%\s*(?<kind>伤害)$", Options, Timeout);

    // 距离衰减（按上限）：被辅助技能对范围中心的敌人至多额外 +N% 伤害
    private static readonly Regex CenterMaxRegex = new(
        @"^被辅助技能对范围中心的敌人至多额外\s*" + Outer + Num + @"\s*%\s*(?<kind>伤害)$", Options, Timeout);

    // 距离衰减（按上限）：被辅助技能对 8 米内越近的敌人造成的伤害越高，最多对 3 米内的敌人额外 +N% 伤害
    private static readonly Regex CloserMaxRegex = new(
        @"^被辅助技能对\s*\d+\s*米内越近的敌人造成的伤害越高，最多对\s*\d+\s*米内的敌人额外\s*" + Outer + Num + @"\s*%\s*(?<kind>伤害)$", Options, Timeout);

    // 叠层（叠乘）：最近每移动 N 米，被辅助技能额外 +N% 伤害（叠乘），上限 N 层
    private static readonly Regex MovingStackRegex = new(
        @"^最近每移动\s*\d+\s*米，被辅助技能额外\s*" + Outer + Num + @"\s*%\s*(?<kind>伤害)（叠乘），上限\s*(?<cap>\d+)\s*层$", Options, Timeout);

    // 叠层（加算）：最近每释放一次被辅助技能，被辅助技能额外 +N% 伤害，上限 N 次
    private static readonly Regex RecentCastStackRegex = new(
        @"^最近每释放一次被辅助技能，被辅助技能额外\s*" + Outer + Num + @"\s*%\s*(?<kind>伤害)，上限\s*(?<cap>\d+)\s*次$", Options, Timeout);

    // 叠层（加算）：N 秒内每使用一次被辅助技能，被辅助技能额外 +N% 伤害，最多叠加 N 次
    private static readonly Regex WindowCastStackRegex = new(
        @"^\d+\s*秒内每使用一次被辅助技能，被辅助技能额外\s*" + Outer + Num + @"\s*%\s*(?<kind>伤害)，最多叠加\s*(?<cap>\d+)\s*次$", Options, Timeout);

    // 已损生命（满上限）：每损失 N% 生命，被辅助技能额外 +N% 伤害，最多额外 +N% 伤害
    private static readonly Regex LifeLostCapRegex = new(
        @"^每损失\s*\d+\s*%\s*生命，被辅助技能额外\s*" + Outer + Num + @"\s*%\s*(?<kind>伤害)，最多额外\s*(?<capOuter>[+-])?\s*(?<capVal>\d+(?:\.\d+)?)\s*%\s*伤害$", Options, Timeout);

    // 引导层数：每层引导层数使被辅助技能额外 +N% 伤害
    private static readonly Regex GuideLayerExtraRegex = new(
        @"^每层引导层数使被辅助技能额外\s*" + Outer + Num + @"\s*%\s*(?<kind>伤害)$", Options, Timeout);

    // 爆炸次数（满上限）：被辅助技能最近每产生 N 次爆炸，额外 +N% 技能范围，额外+N% 伤害，最多增加 N 次
    private static readonly Regex RecentExplosionHeaderRegex = new(
        @"^被辅助技能最近每产生\s*\d+\s*次爆炸，额外.+最多增加\s*(?<cap>\d+)\s*次$", Options, Timeout);
    private static readonly Regex RecentExplosionRangeRegex = new(
        @"额外\s*" + Outer + Num + @"\s*%\s*技能范围", Options, Timeout);
    private static readonly Regex RecentExplosionDamageRegex = new(
        @"额外\s*" + Outer + Num + @"\s*%\s*(?<kind>伤害)", Options, Timeout);

    /// <summary>是否为专属辅助的 Tier 效果行可尝试解析（仅用于调用方分流，不保证可折算）。</summary>
    public static bool TryApply(
        string line,
        SupportEffectContext ctx,
        SupportEffectAccumulator acc,
        Func<StatAffixContributionKind, double, string?, StatAffixContribution> makeContrib)
    {
        SupportEffectContext context = ctx;
        Match m;

        // 1) 无条件额外伤害
        if ((m = UnconditionalExtraDamageRegex.Match(line)).Success)
        {
            double value = ReadValue(m);
            AddExtraDamage(acc, makeContrib, value, m.Groups["kind"].Value, line);
            return true;
        }

        // 2) 无条件属性行
        if ((m = UnconditionalStatRegex.Match(line)).Success)
        {
            double value = ReadValue(m);
            CalcAffixStatRow? row = m.Groups["kind"].Value switch
            {
                "冷却回复速度" => CalcAffixStatRow.CooldownRecoverySpeed,
                "贯注速度" => CalcAffixStatRow.ChannelSpeed,
                "技能范围" => CalcAffixStatRow.SkillRange,
                "投射物速度" => CalcAffixStatRow.ProjectileSpeed,
                _ => null,
            };
            if (row is null) return false;
            acc.AddRow(row.Value, makeContrib(StatAffixContributionKind.Percent, value, m.Groups["kind"].Value) with { Text = line });
            return true;
        }

        // 3) 召唤物无条件（伤害 / 生命）
        if ((m = SummonUnconditionalRegex.Match(line)).Success)
        {
            double value = ReadValue(m);
            if (m.Groups["kind"].Value == "生命")
            {
                acc.AddRow(CalcAffixStatRow.SummonMaxLife, makeContrib(StatAffixContributionKind.Percent, value, "召唤物生命") with { Text = line });
            }
            else
            {
                acc.AddRow(CalcAffixStatRow.SummonExtraDamageBonus, makeContrib(StatAffixContributionKind.Extra, value, "召唤物额外伤害") with { Text = line });
            }

            return true;
        }

        // 4) 对冰封的敌人额外伤害（按配置项「怪物·冰封」是否勾选）
        if ((m = FrozenExtraDamageRegex.Match(line)).Success)
        {
            if (context.IsMonsterFrozen)
            {
                double value = ReadValue(m);
                if (m.Groups["summon"].Value.StartsWith("被辅助技能召唤", StringComparison.Ordinal))
                {
                    acc.AddRow(CalcAffixStatRow.SummonExtraDamageBonus, makeContrib(StatAffixContributionKind.Extra, value, "召唤物额外伤害") with { Text = line });
                }
                else
                {
                    AddExtraDamage(acc, makeContrib, value, m.Groups["kind"].Value, line);
                }
            }

            return true;
        }

        // 5) 周围只有一个敌人
        if ((m = SingleEnemyRegex.Match(line)).Success)
        {
            if (context.NearbyEnemyCount == 1)
            {
                AddExtraDamage(acc, makeContrib, ReadValue(m), m.Groups["kind"].Value, line);
            }

            return true;
        }

        // 6) 距离衰减按上限：范围中心 / 越近越高
        if ((m = CenterMaxRegex.Match(line)).Success || (m = CloserMaxRegex.Match(line)).Success)
        {
            AddExtraDamage(acc, makeContrib, ReadValue(m), m.Groups["kind"].Value, line);
            return true;
        }

        // 7) 叠层类（满层）：叠乘 / 加算
        if ((m = MovingStackRegex.Match(line)).Success)
        {
            if (context.IsMoving)
            {
                int cap = (int)Parse(m.Groups["cap"].Value);
                double per = ReadValue(m);
                AddExtraDamage(acc, makeContrib, Stacked(per, cap, multiplicative: true), m.Groups["kind"].Value, line);
            }

            return true;
        }

        if ((m = RecentCastStackRegex.Match(line)).Success || (m = WindowCastStackRegex.Match(line)).Success)
        {
            int cap = (int)Parse(m.Groups["cap"].Value);
            AddExtraDamage(acc, makeContrib, ReadValue(m) * cap, m.Groups["kind"].Value, line);
            return true;
        }

        if ((m = LifeLostCapRegex.Match(line)).Success)
        {
            if (context.IsLifeNotFull)
            {
                double cap = Parse(m.Groups["capVal"].Value);
                if (m.Groups["capOuter"].Value == "-") cap = -cap;
                AddExtraDamage(acc, makeContrib, cap, m.Groups["kind"].Value, line);
            }

            return true;
        }

        if ((m = GuideLayerExtraRegex.Match(line)).Success)
        {
            if (context.GuideLayerCount > 0)
            {
                AddExtraDamage(acc, makeContrib, ReadValue(m) * context.GuideLayerCount, m.Groups["kind"].Value, line);
            }

            return true;
        }

        // 8) 爆炸次数叠层（满上限）：技能范围与额外伤害按每层 × 上限次数加算
        if ((m = RecentExplosionHeaderRegex.Match(line)).Success)
        {
            int cap = (int)Parse(m.Groups["cap"].Value);
            Match rangeMatch = RecentExplosionRangeRegex.Match(line);
            if (rangeMatch.Success)
            {
                double rangeValue = ReadValue(rangeMatch) * cap;
                if (Math.Abs(rangeValue) > 1e-9)
                {
                    acc.AddRow(CalcAffixStatRow.SkillRange,
                        makeContrib(StatAffixContributionKind.Percent, rangeValue, "爆炸次数叠层") with { Text = line });
                }
            }

            Match damageMatch = RecentExplosionDamageRegex.Match(line);
            if (damageMatch.Success)
            {
                AddExtraDamage(acc, makeContrib, ReadValue(damageMatch) * cap, damageMatch.Groups["kind"].Value, line);
            }

            return true;
        }

        return false;
    }

    private static void AddExtraDamage(
        SupportEffectAccumulator acc,
        Func<StatAffixContributionKind, double, string?, StatAffixContribution> makeContrib,
        double value,
        string kind,
        string line)
    {
        if (Math.Abs(value) < 1e-9) return;
        bool[] mask = acc.ElementMaskFor(kind);
        StatAffixContribution c = makeContrib(StatAffixContributionKind.Extra, value, kind) with { Text = line };
        acc.AddDamage(c, value, mask, isExtra: true);
    }

    /// <summary>满层数值：加算 = 每层 × 层数；叠乘 = (1 + 每层% ÷ 100)^层数 − 1（换算为百分点）。</summary>
    public static double Stacked(double perStack, int stacks, bool multiplicative)
    {
        if (stacks <= 0 || Math.Abs(perStack) < 1e-9) return 0;
        if (!multiplicative) return perStack * stacks;
        double factor = Math.Pow(Math.Max(0, 1 + perStack / 100.0), stacks);
        return (factor - 1) * 100.0;
    }

    private static double Parse(string text)
        => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0;

    /// <summary>取数值：区间取上限（hi），非区间取 num；外层负号（outer = "-"）取负。</summary>
    private static double ReadValue(Match m)
    {
        string text = m.Groups["hi"].Success ? m.Groups["hi"].Value : m.Groups["num"].Value;
        double value = Parse(text);
        if (m.Groups["outer"].Value == "-" && value > 0) value = -value;
        return value;
    }
}
