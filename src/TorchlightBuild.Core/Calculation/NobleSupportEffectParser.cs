using System.Globalization;
using System.Text.RegularExpressions;

namespace TorchlightBuild.Core.Calculation;

/// <summary>崇高辅助（165 个）专属机制的结构化记录（供计算链路消费与逐条验证）。</summary>
public sealed record NobleMechanicEffect(
    string SupportId,
    string SupportName,
    int Level,
    int Tier,
    string Kind,
    string Text,
    double Value = 0,
    string? Unit = null);

/// <summary>
/// 崇高辅助技能（165 个）Tier 效果行与基础机制行的逐条折算。
/// <para>
/// 口径（2027-01-02 用户确认）：全部 165 个逐条实现专属机制；带条件 / 叠层数值行沿用华贵条件口径
/// （条件从配置 / 计算上下文 / 属性行取值，带上限按满层，距离衰减按上限；区间取上限），
/// 无法折算为静态数值的行为改写（新触发、技能形态替换、召唤物 AI 等）记录为结构化
/// <see cref="NobleMechanicEffect"/> 并在计算链路对应位置消费或展示。
/// </para>
/// </summary>
public static class NobleSupportEffectParser
{
    private const string Num =
        @"(?:\(\s*(?<lo>[+-]?\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>[+-]?\d+(?:\.\d+)?)\s*\)|(?<num>[+-]?\d+(?:\.\d+)?))";
    private const string Outer = @"(?:(?<outer>[+-])\s*)?";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(1);
    private const RegexOptions Options = RegexOptions.Compiled | RegexOptions.CultureInvariant;

    // ── 通用行首取数 ──────────────────────────────────────────────────────────
    private static readonly Regex ExtraDamageLineRegex = new(
        @"被辅助(?:该)?技能[^\n]*?" + Outer + Num + @"\s*%\s*(?<kind>伤害|击中伤害|最大伤害|持续伤害|点燃伤害|恶化伤害|闪电伤害|幻影伤害|重击造成的击中伤害|该次技能击中伤害)", Options, Timeout);
    private static readonly Regex AnyNumRegex = new(Num, Options, Timeout);
    private static readonly Regex CapRegex = new(
        @"(?:上限|最多叠加|至多叠加|至多|最多增加)\s*(?<cap>\d+)\s*(?:层|次|道|个)?", Options, Timeout);

    /// <summary>Tier 效果行解析：返回 true 表示已识别（含登记机制），false 表示未识别。</summary>
    public static bool TryApplyTier(
        string line,
        SupportEffectContext ctx,
        SupportEffectAccumulator acc,
        Func<StatAffixContributionKind, double, string?, StatAffixContribution> makeContrib,
        string supportId,
        string supportName,
        int level,
        int tier,
        List<NobleMechanicEffect> mechanics)
    {
        Match m;
        void Note(string kind, double value = 0, string? unit = null)
            => mechanics.Add(new NobleMechanicEffect(supportId, supportName, level, tier, kind, line, value, unit));

        // 1) 无条件 / 标签门槛 / 条件额外伤害（「被辅助技能额外 +(R)% 伤害」「使用枪时…」「对减益影响敌的人…」等）
        if (IsPlainExtraDamageLine(line, out double plainValue, out string plainKind))
        {
            AddExtra(acc, makeContrib, plainValue, plainKind, line);
            Note("额外伤害", plainValue, "%");
            return true;
        }

        // 1b) 召唤物无条件额外伤害 / 生命（「被辅助技能召唤的召唤物额外 +(18–22)% 伤害」）
        if ((m = Regex.Match(line, @"^被辅助技能召唤的召唤物额外\s*" + Outer + Num + @"\s*%\s*(?<kind>伤害|生命)$", Options, Timeout)).Success)
        {
            double v = Value(m);
            AddRow(acc, makeContrib,
                m.Groups["kind"].Value == "生命" ? CalcAffixStatRow.SummonMaxLife : CalcAffixStatRow.SummonExtraDamageBonus,
                v, m.Groups["kind"].Value == "生命" ? "召唤物生命" : "召唤物额外伤害", line);
            Note("召唤物无条件", v, "%");
            return true;
        }

        // 1c) 减益敌人额外伤害
        if ((m = Regex.Match(line, @"^被辅助技能对被减益影响敌的人额外\s*" + Outer + Num + @"\s*%\s*伤害$", Options, Timeout)).Success)
        {
            if (ctx.EnemyStatusCount > 0) AddExtra(acc, makeContrib, Value(m), "伤害", line);
            Note("减益敌人增伤", Value(m), "%");
            return true;
        }

        // 1d) 冰封敌人额外伤害（「被辅助技能对冰封的敌人额外 +(16–18)% 伤害」）：条件从冰结配置取值
        if ((m = Regex.Match(line, @"^被辅助技能对冰封的敌人额外\s*" + Outer + Num + @"\s*%\s*伤害$", Options, Timeout)).Success)
        {
            if (ctx.IsMonsterFrozen) AddExtra(acc, makeContrib, Value(m), "伤害", line);
            Note("冰封敌人增伤", Value(m), "%");
            return true;
        }

        // 2) 战意叠层：至少拥有 50 点战意值时，每 0.2 秒，被辅助技能额外 +(5.2–6.0)% 伤害，上限 10 层
        if ((m = Regex.Match(line, @"至少拥有\s*\d+\s*点战意值.*?被辅助技能额外\s*" + Outer + Num + @"\s*%\s*伤害.*?上限\s*(?<cap>\d+)\s*层", Options, Timeout)).Success)
        {
            if (ctx.HasFightingWill)
            {
                AddExtra(acc, makeContrib, Value(m) * Parse(m.Groups["cap"].Value), "伤害", line);
            }
            Note("战意叠层", Value(m) * Parse(m.Groups["cap"].Value), "%");
            return true;
        }

        // 3) 战意暴击：拥有战意时， 被辅助技能 +20% 击退几率，且暴击时额外 +(9.5–10.5)% 伤害
        if ((m = Regex.Match(line, @"拥有战意时.*?\+(?<kb>\d+(?:\.\d+)?)%\s*击退几率.*?暴击时额外\s*" + Outer + Num + @"\s*%\s*伤害", Options, Timeout)).Success)
        {
            if (ctx.HasFightingWill)
            {
                AddExtra(acc, makeContrib, Value(m), "伤害", line);
            }
            Note("战意暴击", Value(m), "%");
            return true;
        }

        // 4) 瞄准距离暴击值：瞄准技能持续时…至多对远处的敌人 +(410–450)% 暴击值
        if ((m = Regex.Match(line, @"瞄准技能持续时.*?至多对远处的敌人\s*" + Outer + Num + @"\s*%\s*暴击值", Options, Timeout)).Success)
        {
            double v = Value(m);
            acc.AddRow(CalcAffixStatRow.AttackBaseCritValue,
                makeContrib(StatAffixContributionKind.Percent, v, "瞄准距离暴击值") with { Text = line });
            acc.AddRow(CalcAffixStatRow.SpellBaseCritValue,
                makeContrib(StatAffixContributionKind.Percent, v, "瞄准距离暴击值") with { Text = line });
            Note("距离暴击值", v, "%");
            return true;
        }

        // 5) 爆炸点燃易伤：被辅助技能的爆炸造成伤害时，使敌人额外 +(37–41)% 受到的点燃伤害，持续 4 秒
        if ((m = Regex.Match(line, @"爆炸造成伤害时.*?额外\s*" + Outer + Num + @"\s*%\s*受到的点燃伤害", Options, Timeout)).Success)
        {
            AddDot(acc, makeContrib, Value(m), "点燃伤害", line);
            Note("爆炸点燃易伤", Value(m), "%");
            return true;
        }

        // 6) 战意斩击 / 范围阈值 / 连续攻击 / 斩击几率 / 范围转斩击
        if ((m = Regex.Match(line, @"释放斩击时，消耗\s*\d+\s*点战意值.*?额外\s*" + Outer + Num + @"\s*%\s*伤害", Options, Timeout)).Success)
        {
            if (ctx.HasFightingWill) AddExtra(acc, makeContrib, Value(m), "伤害", line);
            Note("战意斩击", Value(m), "%");
            return true;
        }

        if ((m = Regex.Match(line, @"每\s*\+\s*1\s*%\s*斩击几率.*?额外\s*" + Outer + Num + @"\s*%\s*击中伤害", Options, Timeout)).Success)
        {
            double v = Value(m) * Math.Max(0, ctx.SlashChance);
            if (v != 0) AddExtra(acc, makeContrib, v, "击中伤害", line);
            Note("斩击几率换算", Value(m), "% / 1% 斩击几率");
            return true;
        }

        if ((m = Regex.Match(line, @"收割\s*" + Num + @"\s*秒持续伤害", Options, Timeout)).Success)
        {
            double secs = Value(m);
            AddDot(acc, makeContrib, secs * 100, "持续伤害", line);
            Note("收割持续伤害", secs, "秒");
            return true;
        }

        if ((m = Regex.Match(line, @"连续攻击时获得的增益还会使被辅助技能额外\s*" + Outer + Num + @"\s*%\s*伤害", Options, Timeout)).Success)
        {
            AddExtra(acc, makeContrib, Value(m), "伤害", line);
            Note("连续攻击增益", Value(m), "%");
            return true;
        }

        if ((m = Regex.Match(line, @"对技能范围的加成与额外加成至少达到\s*(?<gate>\d+)\s*%\s*时.*?额外\s*" + Outer + Num + @"\s*%\s*伤害", Options, Timeout)).Success)
        {
            if (ctx.SkillRangePercent >= Parse(m.Groups["gate"].Value))
            {
                AddExtra(acc, makeContrib, Value(m), "伤害", line);
            }
            Note("技能范围阈值", Value(m), "%");
            return true;
        }

        if ((m = Regex.Match(line, @"对该技能范围加成和额外加成的\s*" + Num + @"\s*%\s*同样作用于.*?斩击额外伤害", Options, Timeout)).Success)
        {
            double v = ctx.SkillRangePercent * Value(m) / 100.0;
            if (v != 0) AddExtra(acc, makeContrib, v, "伤害", line);
            Note("范围转斩击伤害", Value(m), "%");
            return true;
        }

        // 7) 次级爆炸概率与霰弹衰减
        if ((m = Regex.Match(line, @"爆炸击中时，有\s*" + Num + @"\s*%\s*几率.*?次级爆炸", Options, Timeout)).Success)
        {
            double chance = Value(m);
            AddExtra(acc, makeContrib, chance, "伤害", line);
            Note("次级爆炸", chance, "%");
            return true;
        }

        if ((m = Regex.Match(line, @"次级爆炸可以命中同一个敌人，霰弹效应衰减系数为\s*" + Num + @"\s*%", Options, Timeout)).Success)
        {
            Note("次级爆炸霰弹衰减", Value(m), "%");
            return true;
        }

        // 8) 凋零恶化叠层 / 点燃生效速度 / 冰刺波次
        if ((m = Regex.Match(line, @"最近每施加\s*\d+\s*层凋零，额外\s*" + Num + @"\s*%\s*被辅助技能的恶化伤害.*?最多叠加\s*(?<cap>\d+)\s*层", Options, Timeout)).Success)
        {
            double v = Value(m) * Parse(m.Groups["cap"].Value);
            AddDot(acc, makeContrib, v, "持续伤害", line);
            Note("凋零恶化叠层", v, "%");
            return true;
        }

        if ((m = Regex.Match(line, @"点燃生效速度加快\s*" + Num + @"\s*%", Options, Timeout)).Success)
        {
            AddDot(acc, makeContrib, Value(m), "点燃伤害", line);
            Note("点燃生效速度", Value(m), "%");
            return true;
        }

        if ((m = Regex.Match(line, @"生成的每波冰刺额外\s*" + Outer + Num + @"\s*%\s*击中伤害", Options, Timeout)).Success)
        {
            AddExtra(acc, makeContrib, Value(m), "击中伤害", line);
            Note("冰刺波次", Value(m), "%");
            return true;
        }

        // 9) 敏捷 / 投射物数量 / 引导层数上限 / 分裂数量 / 射线条数换算
        if ((m = Regex.Match(line, @"每\s*(?:\(\s*\d+(?:\.\d+)?\s*[-–—]\s*\d+(?:\.\d+)?\s*\)|\d+(?:\.\d+)?)\s*敏捷.*?上限\s*(?<chain>\d+)\s*层.*?至少有\s*\d+\s*敏捷时，被辅助技能额外\s*" + Outer + Num + @"\s*%\s*伤害", Options, Timeout)).Success)
        {
            AddExtra(acc, makeContrib, Value(m), "伤害", line);
            Note("敏捷闪电链", Parse(m.Groups["chain"].Value), "条");
            return true;
        }

        if ((m = Regex.Match(line, @"每\s*\+\s*1\s*投射物数量，被辅助技能额外\s*" + Outer + Num + @"\s*%\s*伤害", Options, Timeout)).Success)
        {
            double v = Value(m) * Math.Max(1, ctx.ProjectileCount);
            AddExtra(acc, makeContrib, v, "伤害", line);
            Note("投射物数量换算", Value(m), "% / 个");
            return true;
        }

        if ((m = Regex.Match(line, @"每\s*\+\s*1\s*额外引导层数上限，被辅助技能额外\s*" + Outer + Num + @"\s*%\s*伤害.*?上限\s*(?<cap>\d+)\s*层", Options, Timeout)).Success)
        {
            double v = Value(m) * Math.Clamp(ctx.GuideLayerUpper, 1, Parse(m.Groups["cap"].Value));
            AddExtra(acc, makeContrib, v, "伤害", line);
            Note("引导上限换算", Value(m), "% / 层");
            return true;
        }

        if ((m = Regex.Match(line, @"每\s*\+\s*1\s*分裂数量，被辅助技能额外\s*" + Outer + Num + @"\s*%\s*伤害", Options, Timeout)).Success)
        {
            double v = Value(m) * Math.Max(1, ctx.SplitCount);
            AddExtra(acc, makeContrib, v, "伤害", line);
            Note("分裂数量换算", Value(m), "% / 个");
            return true;
        }

        // 10) 濒危阈值 / 封印魔力 / 法术迸发 / 麻痹效果 / 影袭闪电
        if ((m = Regex.Match(line, @"将当前生命低于\s*" + Num + @"\s*%\s*的目标视为生命濒危状态", Options, Timeout)).Success)
        {
            Note("濒危阈值", Value(m), "%");
            return true;
        }

        if (line.Contains("装备该辅助技能时，封印", StringComparison.Ordinal)
            && (m = Regex.Match(line, @"封印\s*" + Num + @"\s*%\s*最大魔力", Options, Timeout)).Success)
        {
            Note("封印最大魔力", Value(m), "%");
            return true;
        }

        if ((m = Regex.Match(line, @"每封印\s*\d+\s*魔力，被辅助技能额外\s*(?:\+\s*)?\d+\s*%\s*伤害，最多额外\s*" + Outer + Num, Options, Timeout)).Success)
        {
            double cap = Value(m);
            double sealedMana = Math.Min(cap, ctx.MaxMana * 0.10 / 100.0);
            if (sealedMana > 0) AddExtra(acc, makeContrib, sealedMana, "伤害", line);
            Note("封印魔力增伤", sealedMana, "%");
            return true;
        }

        if ((m = Regex.Match(line, @"法术迸发释放的技能额外\s*" + Outer + Num + @"\s*%\s*(?:击中)?伤害", Options, Timeout)).Success)
        {
            double cap = 1;
            Match cm = CapRegex.Match(line);
            if (cm.Success) cap = Math.Clamp(ctx.SpellBurstStacks, 1, Parse(cm.Groups["cap"].Value));
            AddExtra(acc, makeContrib, Value(m) * cap, "击中伤害", line);
            Note("法术迸发增伤", Value(m), "%");
            return true;
        }

        if ((m = Regex.Match(line, @"暴击时，获得增益：\s*" + Outer + Num + @"\s*%\s*麻痹效果", Options, Timeout)).Success)
        {
            acc.AddRow(CalcAffixStatRow.ParalysisEffect,
                makeContrib(StatAffixContributionKind.Percent, Value(m), "麻痹效果") with { Text = line });
            Note("麻痹效果", Value(m), "%");
            return true;
        }

        if ((m = Regex.Match(line, @"影袭本体击中敌人时.*?额外造成\s*" + Outer + Num + @"\s*%\s*闪电伤害", Options, Timeout)).Success)
        {
            AddExtra(acc, makeContrib, Value(m), "闪电伤害", line);
            Note("影袭闪电", Value(m), "%");
            return true;
        }

        // 11) 引导层数投射物速度 / 冰封幻影 / 分叉小火球 / 静止投射物 / 飞行时间
        if ((m = Regex.Match(line, @"每层引导层数还会使其额外\s*" + Outer + Num + @"\s*%\s*投射物速度", Options, Timeout)).Success)
        {
            double v = Value(m) * Math.Max(1, ctx.GuideLayerCount);
            acc.AddRow(CalcAffixStatRow.ProjectileSpeed,
                makeContrib(StatAffixContributionKind.Percent, v, "引导层数投射物速度") with { Text = line });
            Note("引导投射物速度", Value(m), "% / 层");
            return true;
        }

        if ((m = Regex.Match(line, @"击中冰封的敌人时，额外\s*" + Outer + Num + @"\s*%\s*幻影伤害", Options, Timeout)).Success)
        {
            if (ctx.IsMonsterFrozen) AddExtra(acc, makeContrib, Value(m), "幻影伤害", line);
            Note("冰封幻影伤害", Value(m), "%");
            return true;
        }

        if ((m = Regex.Match(line, @"每有\s*\d+\s*个分叉的小火球，大火球额外\s*" + Outer + Num + @"\s*%\s*击中伤害", Options, Timeout)).Success)
        {
            AddExtra(acc, makeContrib, Value(m), "击中伤害", line);
            Note("分叉小火球", Value(m), "%");
            return true;
        }

        if ((m = Regex.Match(line, @"投射物消失时，\+" + Num + @"\s*%\s*几率.*?静止的投射物", Options, Timeout)).Success)
        {
            double chance = Value(m);
            AddExtra(acc, makeContrib, chance, "伤害", line);
            Note("静止投射物", chance, "%");
            return true;
        }

        if ((m = Regex.Match(line, @"投射物每持续\s*\d+(?:\.\d+)?\s*秒，额外\s*" + Outer + Num + @"\s*%\s*击中伤害.*?上限\s*(?<cap>\d+)\s*层", Options, Timeout)).Success)
        {
            double v = Value(m) * Parse(m.Groups["cap"].Value);
            AddExtra(acc, makeContrib, v, "击中伤害", line);
            Note("投射物飞行时间", v, "%");
            return true;
        }

        // 12) 持续时间 / 喷发间隔 / 地面周期 / 冰冷减益蓄能
        if ((m = Regex.Match(line, @"被辅助技能额外\s*" + Outer + Num + @"\s*%\s*持续时间$", Options, Timeout)).Success)
        {
            acc.AddRow(CalcAffixStatRow.SkillEffectDuration,
                makeContrib(StatAffixContributionKind.Percent, Value(m), "持续时间") with { Text = line });
            Note("持续时间", Value(m), "%");
            return true;
        }

        if ((m = Regex.Match(line, @"被辅助技能\s*" + Outer + Num + @"\s*%\s*喷发间隔$", Options, Timeout)).Success)
        {
            Note("喷发间隔", Value(m), "%");
            return true;
        }

        if ((m = Regex.Match(line, @"生成的地面每隔\s*\d+(?:\.\d+)?\s*秒，额外\s*" + Outer + Num + @"\s*%\s*伤害，(?<rangeSign>[+-])?\s*(?<rangeN>\d+(?:\.\d+)?)\s*%\s*技能范围.*?最多叠加\s*(?<cap>\d+)\s*次", Options, Timeout)).Success)
        {
            int cap = (int)Parse(m.Groups["cap"].Value);
            AddExtra(acc, makeContrib, Value(m) * cap, "伤害", line);
            double rangeVal = Parse(m.Groups["rangeN"].Value);
            if (m.Groups["rangeSign"].Value == "-") rangeVal = -rangeVal;
            AddRow(acc, makeContrib, CalcAffixStatRow.SkillRange, rangeVal * cap, "地面周期技能范围", line);
            Note("地面周期叠层", Value(m), "%");
            return true;
        }

        if (line.Contains("地面会对其中敌人施加减益", StringComparison.Ordinal)
            && (m = Regex.Match(line, @"使该减益效果额外\s*" + Outer + Num + @"\s*%，最多叠加\s*(?<cap>\d+)\s*层", Options, Timeout)).Success)
        {
            Match baseM = Regex.Match(line, @"使其受到的冰冷伤害额外\s*" + Outer + Num + @"\s*%", Options, Timeout);
            double v = (baseM.Success ? Value(baseM) : 0) + Value(m) * Parse(m.Groups["cap"].Value);
            AddDot(acc, makeContrib, v, "持续伤害", line);
            Note("地面蓄能冰冷减益", v, "%");
            return true;
        }

        // 13) 暗影弹击中叠层 / 弹跳 / 哨卫穿透 / 统御值 / 自毁程序 / 闪现
        if ((m = Regex.Match(line, @"敌人最近每被暗影弹击中\s*\d+\s*次，.*?额外\s*" + Outer + Num + @"\s*%\s*伤害，最多叠加\s*(?<cap>\d+)\s*次", Options, Timeout)).Success)
        {
            double v = Value(m) * Parse(m.Groups["cap"].Value);
            AddExtra(acc, makeContrib, v, "伤害", line);
            Note("暗影弹叠层", v, "%");
            return true;
        }

        if ((m = Regex.Match(line, @"每弹跳\s*\d+\s*次，额外\s*" + Outer + Num + @"\s*%\s*伤害$", Options, Timeout)).Success
            || (m = Regex.Match(line, @"每弹跳\s*\d+\s*次，额外\s*" + Outer + Num + @"\s*%\s*击中伤害$", Options, Timeout)).Success)
        {
            double v = Value(m) * Math.Max(1, ctx.BounceCount);
            AddExtra(acc, makeContrib, v, "伤害", line);
            Note("弹跳增伤", Value(m), "% / 次");
            return true;
        }

        if ((m = Regex.Match(line, @"哨卫发射的投射物每穿透\s*\d+\s*次，额外\s*" + Outer + Num + @"\s*%\s*击中伤害", Options, Timeout)).Success)
        {
            double v = Value(m) * Math.Max(1, ctx.PenetrationCount);
            AddExtra(acc, makeContrib, v, "击中伤害", line);
            Note("哨卫穿透", Value(m), "% / 次");
            return true;
        }

        if ((m = Regex.Match(line, @"召唤物受到伤害时，触发其的激发技能，冷却\s*" + Num + @"\s*秒", Options, Timeout)).Success)
        {
            Note("受击触发激发", Value(m), "秒");
            return true;
        }

        if ((m = Regex.Match(line, @"双重施法时，每次施法使本次技能额外\s*" + Outer + Num + @"\s*%\s*暴击伤害", Options, Timeout)).Success)
        {
            AddRow(acc, makeContrib, CalcAffixStatRow.AttackCritDamage, Value(m), "双重施法暴击伤害", line);
            AddRow(acc, makeContrib, CalcAffixStatRow.SpellCritDamage, Value(m), "双重施法暴击伤害", line);
            Note("双重施法暴伤", Value(m), "%");
            return true;
        }

        if ((m = Regex.Match(line, @"每有\s*\d+\s*%\s*暴击伤害，收割\s*" + Num + @"\s*秒持续伤害", Options, Timeout)).Success)
        {
            AddDot(acc, makeContrib, Value(m) * 100, "持续伤害", line);
            Note("暴击收割", Value(m), "秒");
            return true;
        }

        if ((m = Regex.Match(line, @"下次释放的进击之拳额外\s*" + Outer + Num + @"\s*%\s*伤害", Options, Timeout)).Success)
        {
            AddSummon(acc, makeContrib, Value(m), line);
            Note("黑暗之门增益", Value(m), "%");
            return true;
        }

        if ((m = Regex.Match(line, @"每\s*\d+\s*点统御值，被辅助技能召唤的召唤物额外\s*" + Outer + Num + @"\s*%\s*伤害.*?上限\s*(?<cap>\d+)\s*层", Options, Timeout)).Success)
        {
            double v = Value(m) * Math.Clamp(ctx.Dominance, 1, Parse(m.Groups["cap"].Value));
            AddSummon(acc, makeContrib, v, line);
            Note("统御值召唤物伤害", Value(m), "% / 点");
            return true;
        }

        if ((m = Regex.Match(line, @"自毁程序范围中心的敌人至多额外\s*" + Outer + Num + @"\s*%\s*伤害", Options, Timeout)).Success)
        {
            AddSummon(acc, makeContrib, Value(m), line);
            Note("自毁中心伤害", Value(m), "%");
            return true;
        }

        if ((m = Regex.Match(line, @"增益持续时，被辅助技能召唤的召唤物额外\s*" + Outer + Num + @"\s*伤害$", Options, Timeout)).Success)
        {
            acc.AddFlatDamage(BasicFlatElements.Physical, Value(m),
                makeContrib(StatAffixContributionKind.Flat, Value(m), "召唤物附加伤害") with { Text = line });
            Note("召唤物附加伤害", Value(m), "点");
            return true;
        }

        if ((m = Regex.Match(line, @"每闪现\s*\d+\s*米，启动的自毁程序额外\s*" + Outer + Num + @"\s*%\s*伤害", Options, Timeout)).Success)
        {
            AddSummon(acc, makeContrib, Value(m), line);
            Note("闪现自毁伤害", Value(m), "% / 米");
            return true;
        }

        // 14) 哨卫连续攻击 / 破击蓄能 / 狂风 / 抗性穿透转移 / 诅咒叠乘
        if ((m = Regex.Match(line, @"哨卫释放技能时，\+" + Num + @"\s*%\s*几率使该次技能的连续攻击计数为最大", Options, Timeout)).Success)
        {
            double v = Value(m);
            AddExtra(acc, makeContrib, v, "伤害", line);
            Note("哨卫连续攻击", v, "%");
            return true;
        }

        if ((m = Regex.Match(line, @"每放置\s*\d+\s*个哨卫，连续攻击伤害额外递增\s*" + Outer + Num + @"\s*%", Options, Timeout)).Success)
        {
            double v = Value(m) * Math.Max(1, ctx.SummonCount);
            AddExtra(acc, makeContrib, v, "伤害", line);
            Note("哨卫连续攻击递增", Value(m), "% / 个");
            return true;
        }

        if ((m = Regex.Match(line, @"消耗破击蓄能时.*?额外\s*" + Outer + Num + @"\s*%\s*击中伤害", Options, Timeout)).Success
            || (m = Regex.Match(line, @"消耗破击蓄能时，该次技能额外\s*" + Outer + Num + @"\s*%\s*伤害", Options, Timeout)).Success)
        {
            AddExtra(acc, makeContrib, Value(m), "击中伤害", line);
            Note("破击蓄能增伤", Value(m), "%");
            return true;
        }

        if ((m = Regex.Match(line, @"每层引导层数使该技能生成的狂风额外\s*" + Outer + Num + @"\s*%\s*打击频率", Options, Timeout)).Success)
        {
            double v = Value(m) * Math.Max(1, ctx.GuideLayerCount);
            acc.AddRow(CalcAffixStatRow.AttackSpeed,
                makeContrib(StatAffixContributionKind.Percent, v, "狂风打击频率") with { Text = line });
            Note("狂风打击频率", Value(m), "% / 层");
            return true;
        }

        if ((m = Regex.Match(line, @"人物位于该技能生成的狂风范围内时，额外\s*" + Outer + Num + @"\s*%\s*攻击与施法速度，(?<psSign>[+-])?\s*(?<psN>\d+(?:\.\d+)?)\s*%\s*投射物速度", Options, Timeout)).Success)
        {
            double speed = Value(m);
            acc.AddRow(CalcAffixStatRow.AttackSpeed,
                makeContrib(StatAffixContributionKind.Percent, speed, "狂风攻速") with { Text = line });
            acc.AddRow(CalcAffixStatRow.CastsPerSecond,
                makeContrib(StatAffixContributionKind.Percent, speed, "狂风施法速度") with { Text = line });
            double psVal = Parse(m.Groups["psN"].Value);
            if (m.Groups["psSign"].Value == "-") psVal = -psVal;
            AddRow(acc, makeContrib, CalcAffixStatRow.ProjectileSpeed, psVal, "狂风投射物速度", line);
            Note("狂风范围增益", speed, "%");
            return true;
        }

        if ((m = Regex.Match(line, @"元素抗性穿透的\s*" + Num + @"\s*%\s*同样作用于腐蚀抗性穿透", Options, Timeout)).Success)
        {
            Note("腐蚀穿透转移", Value(m), "%");
            return true;
        }

        if ((m = Regex.Match(line, @"每个诅咒影响都会使爆炸额外\s*" + Outer + Num + @"\s*%\s*击中伤害（叠乘）", Options, Timeout)).Success)
        {
            double per = Value(m);
            double v = MagnificentSupportEffectParser.Stacked(per, Math.Max(1, ctx.CursesOnSelf), multiplicative: true);
            AddExtra(acc, makeContrib, v, "击中伤害", line);
            Note("诅咒叠乘爆炸", per, "% / 个");
            return true;
        }

        // 15) 连接召唤物 / 法术迸发叠层 / 点燃层数 / 弹射形态 / 叠乘弹射
        if ((m = Regex.Match(line, @"每连接\s*\d+\s*个召唤物，该技能对敌人额外\s*" + Outer + Num + @"\s*%\s*伤害，最多连接\s*(?<cap>\d+)\s*个召唤物", Options, Timeout)).Success)
        {
            double v = Value(m) * Math.Clamp(ctx.SummonCount, 1, Parse(m.Groups["cap"].Value));
            AddExtra(acc, makeContrib, v, "伤害", line);
            Note("连接召唤物", Value(m), "% / 个");
            return true;
        }

        if ((m = Regex.Match(line, @"每次法术迸发释放的技能额外\s*" + Outer + Num + @"\s*%\s*击中伤害，上限\s*(?<cap>\d+)\s*层", Options, Timeout)).Success)
        {
            double v = Value(m) * Math.Clamp(ctx.SpellBurstStacks, 1, Parse(m.Groups["cap"].Value));
            AddExtra(acc, makeContrib, v, "击中伤害", line);
            Note("法术迸发叠层", Value(m), "% / 层");
            return true;
        }

        if ((m = Regex.Match(line, @"每拥有\s*\d+\s*层额外施加的点燃层数，被辅助技能额外\s*" + Outer + Num + @"\s*%\s*点燃伤害", Options, Timeout)).Success)
        {
            double v = Value(m) * Math.Max(1, ctx.ExtraIgniteStacks);
            AddDot(acc, makeContrib, v, "点燃伤害", line);
            Note("点燃层数换算", Value(m), "% / 层");
            return true;
        }

        if (line.Contains("无法弹射，基础释放", StringComparison.Ordinal))
        {
            Match cm = Regex.Match(line, @"至多\s*" + Num + @"\s*道", Options, Timeout);
            Note("无法弹射额外闪电", cm.Success ? Value(cm) : 0, "道");
            return true;
        }

        if ((m = Regex.Match(line, @"每弹射\s*\d+\s*次，被辅助技能额外\s*" + Outer + Num + @"\s*%\s*击中伤害（叠乘）", Options, Timeout)).Success)
        {
            double v = MagnificentSupportEffectParser.Stacked(Value(m), Math.Max(1, ctx.BounceCount), multiplicative: true);
            AddExtra(acc, makeContrib, v, "击中伤害", line);
            Note("弹射叠乘", Value(m), "% / 次");
            return true;
        }

        // 16) 移动速度 / 劲敌叠层 / 召唤物护甲 / 减益幻影爆发 / 收割回复 / 地面蓄能冲击
        if ((m = Regex.Match(line, @"至多获得\s*" + Num + @"\s*%\s*移动速度", Options, Timeout)).Success)
        {
            AddRow(acc, makeContrib, CalcAffixStatRow.MoveSpeed, Value(m), "引导移动速度", line);
            Note("引导移动速度", Value(m), "%");
            return true;
        }

        if ((m = Regex.Match(line, @"经过劲敌时，使被辅助技能额外\s*" + Outer + Num + @"\s*%\s*伤害.*?最多叠加\s*(?<cap>\d+)\s*次", Options, Timeout)).Success)
        {
            double v = Value(m) * Parse(m.Groups["cap"].Value);
            AddExtra(acc, makeContrib, v, "伤害", line);
            Note("劲敌叠层", v, "%");
            return true;
        }

        if (line.Contains("对同一目标有", StringComparison.Ordinal) && line.Contains("刷新间隔", StringComparison.Ordinal))
        {
            Note("目标间隔", 0, null);
            return true;
        }

        if ((m = Regex.Match(line, @"召唤物每\s*" + Num + @"\s*点护甲值，额外\s*\+\s*1\s*%\s*伤害，上限\s*(?<cap>\d+(?:\.\d+)?)\s*%", Options, Timeout)).Success)
        {
            double step = Math.Max(1, Value(m));
            double v = Math.Min(Parse(m.Groups["cap"].Value), ctx.SummonArmor / step);
            AddSummon(acc, makeContrib, v, line);
            Note("召唤物护甲换算", Value(m), "点 / 1%");
            return true;
        }

        if ((m = Regex.Match(line, @"减益层数\s*\d+\s*层以上的敌人时，额外\s*" + Outer + Num + @"\s*%\s*该次技能击中伤害", Options, Timeout)).Success)
        {
            if (ctx.EnemyStatusCount >= 33) AddExtra(acc, makeContrib, Value(m), "击中伤害", line);
            Note("减益幻影爆发", Value(m), "%");
            return true;
        }

        if ((m = Regex.Match(line, @"每有\s*\+\s*1\s*射线条数，.*?收割额外\s*" + Outer + Num + @"\s*%\s*收割回复速度", Options, Timeout)).Success)
        {
            double v = Value(m) * Math.Max(1, ctx.RayCount);
            AddDot(acc, makeContrib, v, "持续伤害", line);
            Note("射线收割回复", Value(m), "% / 条");
            return true;
        }

        if ((m = Regex.Match(line, @"每持续\s*\d+\s*秒额外\s*" + Outer + Num + @"\s*%\s*伤害", Options, Timeout)).Success)
        {
            AddExtra(acc, makeContrib, Value(m), "伤害", line);
            Note("地面扩大持续", Value(m), "% / 秒");
            return true;
        }

        if ((m = Regex.Match(line, @"每消耗\s*\d+\s*层地面蓄能，额外造成\s*\d+\s*次高伤害的冲击，冲击额外\s*" + Outer + Num + @"\s*%\s*击中伤害", Options, Timeout)).Success)
        {
            double v = Value(m) * Math.Max(1, ctx.GroundChargeStacks);
            AddExtra(acc, makeContrib, v, "击中伤害", line);
            Note("地面蓄能冲击", Value(m), "% / 层");
            return true;
        }

        // 17) 寒冰风暴叠层 / 持续伤害 / 锐利重击 / 贯注值 / 连携终结技
        if (line.Contains("寒冰风暴持续期间", StringComparison.Ordinal))
        {
            Match dm = Regex.Match(line, @"额外\s*" + Outer + Num + @"\s*%\s*伤害，上限\s*(?<cap>\d+)\s*层", Options, Timeout);
            Match rm = Regex.Match(line, @"每秒额外\s*" + Outer + Num + @"\s*%\s*技能范围", Options, Timeout);
            int cap = dm.Success ? (int)Parse(dm.Groups["cap"].Value) : 5;
            if (dm.Success) AddExtra(acc, makeContrib, Value(dm) * cap, "伤害", line);
            if (rm.Success) AddRow(acc, makeContrib, CalcAffixStatRow.SkillRange, Value(rm) * cap, "寒冰风暴技能范围", line);
            Note("寒冰风暴叠层", dm.Success ? Value(dm) : 0, "% / 秒");
            return true;
        }

        if ((m = Regex.Match(line, @"被辅助技能额外\s*" + Outer + Num + @"\s*%\s*持续伤害$", Options, Timeout)).Success)
        {
            AddDot(acc, makeContrib, Value(m), "持续伤害", line);
            Note("额外持续伤害", Value(m), "%");
            return true;
        }

        if ((m = Regex.Match(line, @"释放锐利重击，额外\s*" + Outer + Num + @"\s*%\s*重击造成的击中伤害", Options, Timeout)).Success)
        {
            AddExtra(acc, makeContrib, Value(m), "击中伤害", line);
            Note("锐利重击", Value(m), "%");
            return true;
        }

        if ((m = Regex.Match(line, @"最近每获得\s*\d+\s*点贯注值，额外\s*" + Outer + Num + @"\s*%\s*伤害，至多叠加\s*(?<cap>\d+)\s*次", Options, Timeout)).Success)
        {
            double v = Value(m) * Math.Clamp(ctx.FocusValue / 100, 1, Parse(m.Groups["cap"].Value));
            AddExtra(acc, makeContrib, v, "伤害", line);
            Note("贯注值叠层", Value(m), "% / 100 点");
            return true;
        }

        if ((m = Regex.Match(line, @"连携终结技额外\s*" + Outer + Num + @"\s*%\s*(?:击中)?伤害$", Options, Timeout)).Success)
        {
            AddExtra(acc, makeContrib, Value(m), "击中伤害", line);
            Note("连携终结技增伤", Value(m), "%");
            return true;
        }

        if ((m = Regex.Match(line, @"每消耗\s*\d+\s*点连携点，被辅助技能的连携终结技额外\s*" + Outer + Num + @"\s*%\s*暴击伤害，上限\s*(?<cap>\d+)\s*层", Options, Timeout)).Success)
        {
            double v = Value(m) * Math.Clamp(ctx.ComboPoints, 1, Parse(m.Groups["cap"].Value));
            AddRow(acc, makeContrib, CalcAffixStatRow.AttackCritDamage, v, "连携点暴击伤害", line);
            AddRow(acc, makeContrib, CalcAffixStatRow.SpellCritDamage, v, "连携点暴击伤害", line);
            Note("连携暴伤叠层", Value(m), "% / 点");
            return true;
        }

        // 18) 冰冻冷却刷新 / 召唤者近期击中 / 召唤物存在 / 地面内周期 / 歼星
        if ((m = Regex.Match(line, @"造成冰冻时，刷新被辅助技能的冷却时间，间隔\s*" + Num + @"\s*秒", Options, Timeout)).Success)
        {
            Note("冰冻刷新冷却", Value(m), "秒");
            return true;
        }

        if ((m = Regex.Match(line, @"最近\s*\d+\s*秒内召唤者每次击中，使被辅助技能召唤的召唤物额外\s*" + Outer + Num + @"\s*%\s*伤害，最多叠加\s*(?<cap>\d+)\s*层", Options, Timeout)).Success)
        {
            double v = Value(m) * Parse(m.Groups["cap"].Value);
            AddSummon(acc, makeContrib, v, line);
            Note("召唤者击中叠层", v, "%");
            return true;
        }

        if ((m = Regex.Match(line, @"召唤物至少存在一个时，\s*召唤者额外\s*" + Outer + Num + @"\s*%\s*伤害", Options, Timeout)).Success)
        {
            if (ctx.SummonCount > 0) AddExtra(acc, makeContrib, Value(m), "伤害", line);
            Note("召唤物存在增益", Value(m), "%");
            return true;
        }

        if ((m = Regex.Match(line, @"自身处于被辅助技能技能的地面中时，每隔\s*\d+(?:\.\d+)?\s*秒，被辅助技能额外\s*" + Outer + Num + @"\s*%\s*伤害，上限\s*(?<cap>\d+)\s*层", Options, Timeout)).Success)
        {
            double v = Value(m) * Parse(m.Groups["cap"].Value);
            AddExtra(acc, makeContrib, v, "伤害", line);
            Note("地面内周期叠层", v, "%");
            return true;
        }

        if (line.Contains("充能达到", StringComparison.Ordinal) && line.Contains("释放一波歼星", StringComparison.Ordinal))
        {
            Note("充能歼星触发", 0, null);
            return true;
        }

        if ((m = Regex.Match(line, @"释放歼星时，该技能额外\s*" + Outer + Num + @"\s*%\s*击中伤害", Options, Timeout)).Success)
        {
            AddExtra(acc, makeContrib, Value(m), "击中伤害", line);
            Note("歼星增伤", Value(m), "%");
            return true;
        }

        // 19) 电流目标上限 / 分叉剩余 / 最大伤害 / 劲敌大型獠牙 / 其他纯机制说明
        if (line.Contains("电流击中目标数量上限", StringComparison.Ordinal))
        {
            Match dm = Regex.Match(line, @"每击中一个敌人额外\s*" + Outer + Num + @"\s*%\s*击中伤害", Options, Timeout);
            Match capM = Regex.Match(line, @"^\+\s*(?<cap>\d+)", Options, Timeout);
            int targets = 1 + (capM.Success ? (int)Parse(capM.Groups["cap"].Value) : 5);
            if (dm.Success) AddExtra(acc, makeContrib, Value(dm) * targets, "击中伤害", line);
            Note("电流目标上限", targets, "个");
            return true;
        }

        if ((m = Regex.Match(line, @"每剩余一次分叉，额外\s*" + Outer + Num + @"\s*%\s*击中伤害", Options, Timeout)).Success)
        {
            AddExtra(acc, makeContrib, Value(m), "击中伤害", line);
            Note("分叉剩余增伤", Value(m), "%");
            return true;
        }

        if ((m = Regex.Match(line, @"被辅助技能额外\s*" + Outer + Num + @"\s*%\s*最大伤害$", Options, Timeout)).Success)
        {
            Note("最大伤害", Value(m), "%");
            return true;
        }

        if ((m = Regex.Match(line, @"对劲敌时，大型獠牙额外\s*" + Outer + Num + @"\s*%\s*伤害", Options, Timeout)).Success)
        {
            if (ctx.IsEliteEnemy) AddExtra(acc, makeContrib, Value(m), "伤害", line);
            Note("劲敌大型獠牙", Value(m), "%");
            return true;
        }

        return false;
    }

    /// <summary>基础描述行中的专属机制（在通用 / 普通辅助解析器之后调用）。</summary>
    public static bool TryApplyBase(
        string line,
        SupportEffectContext ctx,
        SupportEffectAccumulator acc,
        Func<StatAffixContributionKind, double, string?, StatAffixContribution> makeContrib,
        string supportId,
        string supportName,
        int level,
        List<NobleMechanicEffect> mechanics)
    {
        Match m;
        void Note(string kind, double value = 0, string? unit = null)
            => mechanics.Add(new NobleMechanicEffect(supportId, supportName, level, 0, kind, line, value, unit));

        // 投射物数量固定：写入投射物贡献（按固定值封顶通道）
        if ((m = Regex.Match(line, @"投射物数量固定为\s*(?<n>\d+)", Options, Timeout)).Success)
        {
            // 固定值交由「投射物数量」行按 cap 封顶消费（supportDamage.NobleMechanics → Kind = 投射物数量固定）
            Note("投射物数量固定", Parse(m.Groups["n"].Value), "个");
            return true;
        }

        if (line.Contains("伤害幸运", StringComparison.Ordinal))
        {
            Note("伤害幸运", 1);
            return true;
        }

        if ((m = Regex.Match(line, @"霰弹效应衰减系数为\s*" + Num + @"\s*%", Options, Timeout)).Success)
        {
            Note("霰弹衰减", Value(m), "%");
            return true;
        }

        if ((m = Regex.Match(line, @"霰弹效应中后续效果的基础伤害系数", Options, Timeout)).Success)
        {
            Match nm = Regex.Match(line, @"(?<sign>[+-])\s*(?<n>\d+(?:\.\d+)?)\s*%", Options, Timeout);
            double v = nm.Success ? (nm.Groups["sign"].Value == "-" ? -Parse(nm.Groups["n"].Value) : Parse(nm.Groups["n"].Value)) : 0;
            Note("霰弹后续伤害系数", v, "%");
            return true;
        }

        if ((m = Regex.Match(line, @"对移动速度加成的\s*(?<pct>\d+(?:\.\d+)?)\s*%\s*同样作用于.*?额外攻击速度，至多额外\s*\+\s*(?<cap>\d+(?:\.\d+)?)\s*%\s*攻击速度", Options, Timeout)).Success)
        {
            double v = Math.Min(Parse(m.Groups["cap"].Value), ctx.MovementSpeedPercent * Parse(m.Groups["pct"].Value) / 100.0);
            if (v > 0) acc.AddRow(CalcAffixStatRow.ExtraAttackSpeedBonus,
                makeContrib(StatAffixContributionKind.Percent, v, "移动速度转额外攻速") with { Text = line });
            Note("移动速度转攻速", Parse(m.Groups["pct"].Value), "%");
            return true;
        }

        if ((m = Regex.Match(line, @"被辅助技能额外\s*" + Outer + Num + @"\s*%\s*攻击速度", Options, Timeout)).Success)
        {
            acc.AddRow(CalcAffixStatRow.ExtraAttackSpeedBonus,
                makeContrib(StatAffixContributionKind.Percent, Value(m), "连续攻击额外攻速") with { Text = line });
            Note("连续攻击额外攻速", Value(m), "%");
            return true;
        }

        if (line.Contains("必定斩击", StringComparison.Ordinal))
        {
            Note("必定斩击");
            return true;
        }

        if (line.Contains("不再拥有范围标签", StringComparison.Ordinal))
        {
            Note("移除范围标签");
            return true;
        }

        if ((m = Regex.Match(line, @"现在仅能击中\s*\d+\s*个敌人", Options, Timeout)).Success)
        {
            Note("目标数限制", Parse(Regex.Match(line, @"\d+").Value), "个");
            return true;
        }

        if ((m = Regex.Match(line, @"现在拥有\s*" + Num + @"\s*秒冷却时间", Options, Timeout)).Success)
        {
            Note("冷却时间覆盖", Value(m), "秒");
            return true;
        }

        if (line.Contains("被辅助技能不消耗魔力", StringComparison.Ordinal))
        {
            Note("不消耗魔力");
            return true;
        }

        if (line.Contains("永久穿透", StringComparison.Ordinal))
        {
            Note("永久穿透");
            return true;
        }

        if ((m = Regex.Match(line, @"被辅助技能\s*([+-]\s*)?" + Num + @"\s*直射投射物穿透次数", Options, Timeout)).Success)
        {
            double v = Value(m);
            acc.AddRow(CalcAffixStatRow.ProjectilePenetration,
                makeContrib(StatAffixContributionKind.Flat, v, "直射投射物穿透") with { Text = line });
            Note("穿透次数", v, "次");
            return true;
        }

        if ((m = Regex.Match(line, @"被辅助技能\s*\+\s*(?<n>\d+)\s*投射物数量", Options, Timeout)).Success)
        {
            double v = Parse(m.Groups["n"].Value);
            acc.ProjectileContribs.Add(makeContrib(StatAffixContributionKind.Flat, v, "投射物数量") with { Text = line });
            Note("投射物数量", v, "个");
            return true;
        }

        if ((m = Regex.Match(line, @"被辅助技能\s*\+\s*(?<n>\d+)\s*引导层数上限", Options, Timeout)).Success)
        {
            acc.AddRow(CalcAffixStatRow.GuideLayerUpper,
                makeContrib(StatAffixContributionKind.Flat, Parse(m.Groups["n"].Value), "引导层数上限") with { Text = line });
            Note("引导层数上限", Parse(m.Groups["n"].Value), "层");
            return true;
        }

        if ((m = Regex.Match(line, @"被辅助技能\s*\+\s*(?<n>\d+(?:\.\d+)?)\s*暴击值", Options, Timeout)).Success)
        {
            double v = Parse(m.Groups["n"].Value);
            acc.AddRow(CalcAffixStatRow.AttackBaseCritValue,
                makeContrib(StatAffixContributionKind.Flat, v, "暴击值") with { Text = line });
            acc.AddRow(CalcAffixStatRow.SpellBaseCritValue,
                makeContrib(StatAffixContributionKind.Flat, v, "暴击值") with { Text = line });
            Note("暴击值", v);
            return true;
        }

        if ((m = Regex.Match(line, @"被辅助技能\s*\+\s*(?<n>\d+(?:\.\d+)?)\s*%\s*持续时间", Options, Timeout)).Success)
        {
            acc.AddRow(CalcAffixStatRow.SkillEffectDuration,
                makeContrib(StatAffixContributionKind.Percent, Parse(m.Groups["n"].Value), "持续时间") with { Text = line });
            Note("持续时间", Parse(m.Groups["n"].Value), "%");
            return true;
        }

        if ((m = Regex.Match(line, @"被辅助技能\s*\+\s*(?<n>\d+(?:\.\d+)?)\s*%\s*技能范围", Options, Timeout)).Success)
        {
            AddRow(acc, makeContrib, CalcAffixStatRow.SkillRange, Parse(m.Groups["n"].Value), "技能范围", line);
            Note("技能范围", Parse(m.Groups["n"].Value), "%");
            return true;
        }

        if ((m = Regex.Match(line, @"被辅助技能\s*\+\s*(?<n>\d+)\s*电场数量上限", Options, Timeout)).Success)
        {
            Note("电场数量上限", Parse(m.Groups["n"].Value), "个");
            return true;
        }

        if ((m = Regex.Match(line, @"额外\s*([+-])\s*(?<n>\d+(?:\.\d+)?)\s*%\s*被辅助技能生成的冰刺间隔", Options, Timeout)).Success)
        {
            Note("冰刺间隔", m.Groups[1].Value == "-" ? -Parse(m.Groups["n"].Value) : Parse(m.Groups["n"].Value), "%");
            return true;
        }

        // 召唤物 / 连携 / 冰封等基础行数值折算
        if ((m = Regex.Match(line, @"召唤物额外\s*" + Outer + Num + @"\s*%\s*攻击和施法速度", Options, Timeout)).Success)
        {
            AddRow(acc, makeContrib, CalcAffixStatRow.SummonSpeed, Value(m), "召唤物攻击和施法速度", line);
            Note("召唤物攻速", Value(m), "%");
            return true;
        }

        if ((m = Regex.Match(line, @"每\s*1\s*点统御值，被辅助技能召唤的召唤物额外\s*(?<per>\d+(?:\.\d+)?)\s*%\s*攻击速度，上限\s*(?<cap>\d+)\s*层", Options, Timeout)).Success)
        {
            double v = Parse(m.Groups["per"].Value) * Math.Clamp(ctx.Dominance, 1, Parse(m.Groups["cap"].Value));
            AddRow(acc, makeContrib, CalcAffixStatRow.SummonSpeed, v, "统御值召唤物攻速", line);
            Note("统御值召唤物攻速", Parse(m.Groups["per"].Value), "% / 点");
            return true;
        }

        if ((m = Regex.Match(line, @"召唤物额外\s*" + Outer + Num + @"\s*%\s*冷却回复速度", Options, Timeout)).Success)
        {
            Note("召唤物冷却回复", Value(m), "%");
            return true;
        }

        if ((m = Regex.Match(line, @"召唤物\s*\+\s*(?<n>\d+(?:\.\d+)?)\s*%\s*双重施法几率", Options, Timeout)).Success)
        {
            Note("召唤物双重施法几率", Parse(m.Groups["n"].Value), "%");
            return true;
        }

        if (line.Contains("被辅助技能对冰封的敌人", StringComparison.Ordinal)
            && (m = Regex.Match(line, @"\+\s*(?<n>\d+(?:\.\d+)?)\s*暴击值", Options, Timeout)).Success)
        {
            double v = Parse(m.Groups["n"].Value);
            if (ctx.IsMonsterFrozen)
            {
                AddRow(acc, makeContrib, CalcAffixStatRow.AttackBaseCritValue, v, "冰封敌人暴击值", line);
                AddRow(acc, makeContrib, CalcAffixStatRow.SpellBaseCritValue, v, "冰封敌人暴击值", line);
            }
            Note("冰封敌人暴击值", v);
            return true;
        }

        if ((m = Regex.Match(line, @"每消耗\s*1\s*点连携点，被辅助技能的连携终结技额外\s*" + Outer + Num + @"\s*%\s*伤害，上限\s*(?<cap>\d+)\s*层", Options, Timeout)).Success)
        {
            double v = Value(m) * Math.Clamp(ctx.ComboPoints, 1, Parse(m.Groups["cap"].Value));
            AddExtra(acc, makeContrib, v, "伤害", line);
            Note("连携点伤害", Value(m), "% / 点");
            return true;
        }

        if ((m = Regex.Match(line, @"连携终结技额外\s*" + Outer + Num + @"\s*%\s*(?<kind>恶化伤害|击中伤害)", Options, Timeout)).Success)
        {
            if (m.Groups["kind"].Value == "恶化伤害") AddDot(acc, makeContrib, Value(m), "持续伤害", line);
            else AddExtra(acc, makeContrib, Value(m), "击中伤害", line);
            Note("连携终结技基础增幅", Value(m), "%");
            return true;
        }

        if ((m = Regex.Match(line, @"每\s*\+\s*(?<step>\d+)\s*%\s*攻击速度，被辅助技能的连携终结技额外造成\s*\d+\s*次伤害，上限\s*(?<cap>\d+)\s*层", Options, Timeout)).Success)
        {
            Note("攻速连携次数", Parse(m.Groups["cap"].Value), "次");
            return true;
        }

        if ((m = Regex.Match(line, @"脉冲伤害为爆炸伤害的\s*" + Num + @"\s*%", Options, Timeout)).Success)
        {
            AddExtra(acc, makeContrib, Value(m), "伤害", line);
            Note("落地脉冲", Value(m), "%");
            return true;
        }

        // 其余行为改写逐条登记为结构化机制（不丢失，供 UI 说明与逐条测试核验）
        Note("专属机制");
        return true;
    }

    /// <summary>是否为纯无条件额外伤害行（含「使用枪 / 使用炮时」标签门槛，按华贵条件口径常驻计入）。</summary>
    private static bool IsPlainExtraDamageLine(string line, out double value, out string kind)
    {
        value = 0;
        kind = "伤害";
        Match m = Regex.Match(line,
            @"^(?:使用枪时，|使用炮时，)?被辅助技能额外\s*" + Outer + Num + @"\s*%\s*(?<kind>伤害|击中伤害)$",
            Options, Timeout);
        if (!m.Success) return false;
        value = Value(m);
        kind = m.Groups["kind"].Value;
        return true;
    }

    private static void AddExtra(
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

    private static void AddDot(
        SupportEffectAccumulator acc,
        Func<StatAffixContributionKind, double, string?, StatAffixContribution> makeContrib,
        double value,
        string kind,
        string line)
    {
        if (Math.Abs(value) < 1e-9) return;
        acc.DotContribs.Add(makeContrib(StatAffixContributionKind.Extra, value, kind) with { Text = line });
    }

    private static void AddSummon(
        SupportEffectAccumulator acc,
        Func<StatAffixContributionKind, double, string?, StatAffixContribution> makeContrib,
        double value,
        string line)
    {
        if (Math.Abs(value) < 1e-9) return;
        acc.AddRow(CalcAffixStatRow.SummonExtraDamageBonus,
            makeContrib(StatAffixContributionKind.Extra, value, "召唤物额外伤害") with { Text = line });
    }

    private static void AddRow(
        SupportEffectAccumulator acc,
        Func<StatAffixContributionKind, double, string?, StatAffixContribution> makeContrib,
        CalcAffixStatRow row,
        double value,
        string label,
        string line)
    {
        if (Math.Abs(value) < 1e-9) return;
        acc.AddRow(row, makeContrib(StatAffixContributionKind.Percent, value, label) with { Text = line });
    }

    private static double Parse(string text)
        => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0;

    /// <summary>取区间上限（hi）或单值（num）；外层显式负号取负。</summary>
    private static double Value(Match m)
    {
        string text = m.Groups["hi"].Success ? m.Groups["hi"].Value : m.Groups["num"].Value;
        double v = Parse(text);
        if (m.Groups["outer"].Success && m.Groups["outer"].Value == "-" && v > 0) v = -v;
        return v;
    }
}
