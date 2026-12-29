using System.Globalization;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Calculation;

/// <summary>枪3·战火狂徒的最终伤害、弹匣 / 温度循环与专属复苏结果。</summary>
public sealed record ZealotOfWarCalculationResult
{
    public bool IsActive { get; init; }
    public bool IsProjectileSkill { get; init; }
    public double BaseDps { get; init; }
    public double FinalDps { get; init; }
    public double DamageMultiplier { get; init; } = 1;
    public double MagazineCapacity { get; init; }
    public double HeatMaxStacks { get; init; }
    public double EffectiveHeatStacks { get; init; }
    public double HeatDamagePerStackPercent { get; init; }
    public double HeatAttackSpeedPerStackPercent { get; init; }
    public double RedTemperatureUptimePercent { get; init; }
    public double FireUptimePercent { get; init; }
    public double ReloadTimeSeconds { get; init; }
    public double CycleSeconds { get; init; }
    public double KnockbackDistancePercent { get; init; }
    public double KnockbackDamagePercent { get; init; }
    public double BaseAmmoDamagePercent { get; init; }
    public bool HasHeat { get; init; }
    public bool HasStopWar { get; init; }
    public bool HasExtremeTemp { get; init; }
    public bool HasEndlessWar { get; init; }
    public bool HasEternalFlame { get; init; }
    public bool HasRevival { get; init; }
    public bool IsStationary { get; init; }
    public bool HasOverheat { get; init; }
    public bool HasRedTemperature { get; init; }
    public IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> Rows { get; init; }
        = new Dictionary<CalcAffixStatRow, StatAffixResult>();
    public static ZealotOfWarCalculationResult Inactive { get; } = new();
}

/// <summary>
/// 枪3 计算器：基础特性 / 45 焚尽荣光 / 60 止战之息·极端温差 / 75 狂战无止·战火永燃 / 自缚枷锁。
/// 温度循环按长期自动循环估算：升温满层 = 当前弹匣容量；极端温差按满层进入红温 10 秒（升温效果 ×2，结束后装填）；
/// 止战之息按满层升温 + 持续过热；不模拟逐次装填打断时间轴。
/// </summary>
public static class ZealotOfWarCalculator
{
    public static ZealotOfWarCalculationResult Calculate(
        HeroTraitSnapshot snapshot,
        DpsResult? bodyDps,
        Skill? selectedSkill,
        BuildAffixList affixList)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(affixList);
        ZealotOfWarValues values = ZealotOfWarTraitCalculator.Evaluate(snapshot, affixList);
        if (!values.IsActive)
        {
            return ZealotOfWarCalculationResult.Inactive;
        }

        double baseDps = bodyDps is { HasSkill: true } ? Math.Max(0, bodyDps.TotalDps) : 0;
        if (!ZealotOfWarTraitCalculator.IsProjectileSkill(selectedSkill))
        {
            return new ZealotOfWarCalculationResult
            {
                IsActive = true,
                IsProjectileSkill = false,
                BaseDps = baseDps,
                FinalDps = baseDps,
                DamageMultiplier = 1,
                Rows = new Dictionary<CalcAffixStatRow, StatAffixResult>(),
            };
        }

        double attackSpeed = bodyDps is { HasSkill: true } ? Math.Max(0, bodyDps.Speed) : 0;
        double heatMax = values.MagazineCapacity;
        double baseHeatMultiplier = (values.HasArtificialMoon ? 1.5 : 1.0)
            * (values.HasRevival && values.IsStationary ? 1.3 : 1.0);

        double redUptime = 0;
        double fireUptime = 1;
        double reloadTime = ZealotOfWarTraitCalculator.ReloadBaseSeconds;
        double cycle = 0;
        double effectiveHeat = 0;
        bool hasRed = values.HasHeat && values.HasExtremeTemp;
        bool hasOverheat = values.HasHeat && values.HasStopWar;

        if (values.HasHeat && values.HasStopWar)
        {
            // 止战之息：满层升温 + 过热持续，不强制装填。
            effectiveHeat = heatMax * baseHeatMultiplier;
            fireUptime = 1;
        }
        else if (values.HasHeat && values.HasExtremeTemp)
        {
            // 极端温差：满层进入红温 10 秒，红温升温效果 ×2；结束后立即装填。
            double rampTime = attackSpeed > 1e-9 ? heatMax / attackSpeed : 0;
            double redTime = ZealotOfWarTraitCalculator.RedTemperatureDurationSeconds;
            double reload = ZealotOfWarTraitCalculator.ReloadBaseSeconds;
            cycle = rampTime + redTime + reload;
            if (cycle > 1e-9)
            {
                redUptime = redTime / cycle;
                fireUptime = (rampTime + redTime) / cycle;
                double rampHeat = (heatMax / 2.0) * baseHeatMultiplier;
                double redHeat = heatMax * baseHeatMultiplier * ZealotOfWarTraitCalculator.RedTemperatureEffectMultiplier;
                effectiveHeat = (rampTime * rampHeat + redTime * redHeat) / cycle;
            }
            else
            {
                fireUptime = 0;
            }

            reloadTime = reload;
        }
        else if (values.HasHeat)
        {
            // 未点 60 级：升温满层后按过热 10 秒 + 强制装填估算。
            double rampTime = attackSpeed > 1e-9 ? heatMax / attackSpeed : 0;
            double overheatTime = 10.0;
            double reload = ZealotOfWarTraitCalculator.ReloadBaseSeconds;
            cycle = rampTime + overheatTime + reload;
            if (cycle > 1e-9)
            {
                fireUptime = (rampTime + overheatTime) / cycle;
                double rampHeat = (heatMax / 2.0) * baseHeatMultiplier;
                double overheatHeat = heatMax * baseHeatMultiplier;
                effectiveHeat = (rampTime * rampHeat + overheatTime * overheatHeat) / cycle;
            }
            else
            {
                fireUptime = 0;
            }

            reloadTime = reload;
            hasOverheat = true;
        }

        if (snapshot.UseManualHeat)
        {
            // 英雄独立变量：手动有效升温层数覆盖自动循环（不改变温度循环 / 覆盖率）。
            effectiveHeat = Math.Max(0, snapshot.ManualHeatStacks);
        }

        double heatDamagePerStack = values.HasHeat
            ? ZealotOfWarTraitCalculator.HeatDamagePercentAtRank(snapshot.RankOf(ZealotOfWarTraitCalculator.BurnGloryId))
            : 0;
        double baseAmmoFactor = 1.0 + values.BaseAmmoDamagePercent / 100.0;
        double heatDamageFactor = 1.0 + heatDamagePerStack * effectiveHeat / 100.0;
        double heatAttackSpeedFactor = 1.0 + values.AttackSpeedPerHeatPercent * effectiveHeat / 100.0;
        double stopOrExtremeFactor = values.HasStopWar
            ? 1.0 + values.StopWarExtraDamagePercent / 100.0
            : 1.0 + values.ExtremeTempExtraDamagePercent / 100.0;
        double eternalExtraFactor = 1.0 + values.EternalFlameExtraDamagePercent / 100.0;
        double knockbackBonus = values.HasEndlessWar
            ? Math.Min(100.0, Math.Max(0, values.KnockbackDistancePercent)) * values.KnockbackDamagePerPercent
            : 0;
        double knockbackFactor = 1.0 + knockbackBonus / 100.0;
        double multiplier = baseAmmoFactor * stopOrExtremeFactor * heatDamageFactor
            * heatAttackSpeedFactor * eternalExtraFactor * knockbackFactor * fireUptime;
        double finalDps = baseDps * multiplier;

        string itemTitle = $"英雄特性 · {snapshot.HeroName} · {snapshot.TraitName}";
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> rows = BuildRows(
            values, snapshot, itemTitle, baseDps, finalDps, multiplier,
            heatMax, effectiveHeat, heatDamagePerStack, values.AttackSpeedPerHeatPercent,
            redUptime, fireUptime, reloadTime, cycle,
            baseAmmoFactor, heatDamageFactor, heatAttackSpeedFactor,
            stopOrExtremeFactor, eternalExtraFactor, knockbackBonus, knockbackFactor,
            hasRed, hasOverheat, baseHeatMultiplier);

        return new ZealotOfWarCalculationResult
        {
            IsActive = true,
            IsProjectileSkill = true,
            BaseDps = baseDps,
            FinalDps = finalDps,
            DamageMultiplier = multiplier,
            MagazineCapacity = values.MagazineCapacity,
            HeatMaxStacks = heatMax,
            EffectiveHeatStacks = effectiveHeat,
            HeatDamagePerStackPercent = heatDamagePerStack,
            HeatAttackSpeedPerStackPercent = values.AttackSpeedPerHeatPercent,
            RedTemperatureUptimePercent = redUptime * 100.0,
            FireUptimePercent = fireUptime * 100.0,
            ReloadTimeSeconds = reloadTime,
            CycleSeconds = cycle,
            KnockbackDistancePercent = values.KnockbackDistancePercent,
            KnockbackDamagePercent = knockbackBonus,
            BaseAmmoDamagePercent = values.BaseAmmoDamagePercent,
            HasHeat = values.HasHeat,
            HasStopWar = values.HasStopWar,
            HasExtremeTemp = values.HasExtremeTemp,
            HasEndlessWar = values.HasEndlessWar,
            HasEternalFlame = values.HasEternalFlame,
            HasRevival = values.HasRevival,
            IsStationary = values.IsStationary,
            HasOverheat = hasOverheat,
            HasRedTemperature = hasRed,
            Rows = rows,
        };
    }

    private static IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> BuildRows(
        ZealotOfWarValues values, HeroTraitSnapshot snapshot, string itemTitle,
        double baseDps, double finalDps, double multiplier,
        double heatMax, double effectiveHeat, double heatDamagePerStack, double attackSpeedPerHeat,
        double redUptime, double fireUptime, double reloadTime, double cycle,
        double baseAmmoFactor, double heatDamageFactor, double heatAttackSpeedFactor,
        double stopOrExtremeFactor, double eternalExtraFactor, double knockbackBonus, double knockbackFactor,
        bool hasRed, bool hasOverheat, double baseHeatMultiplier)
    {
        string finalText = DpsCalculator.FormatDps(finalDps);
        string baseText = DpsCalculator.FormatDps(baseDps);
        string multiplierText = "×" + Num(multiplier);
        string magazineText = Num(values.MagazineCapacity) + " 发";
        string heatText = values.HasHeat
            ? $"有效 {Num(effectiveHeat)} 层{(snapshot.UseManualHeat ? "（手动）" : string.Empty)} / 上限 {Num(heatMax)} 层{(hasRed ? $" / 红温覆盖 {Num(redUptime * 100)}%" : hasOverheat ? " / 过热" : string.Empty)}"
            : "无升温";
        string fireText = Num(fireUptime * 100.0) + "%";
        string knockbackText = Signed(values.KnockbackDistancePercent) + "% → 伤害 +" + Num(knockbackBonus) + "%";
        string revivalText = values.HasRevival
            ? (values.IsStationary
                ? $"停止移动：升温效果 +{Num(values.RevivalHeatEffectBonusPercent)}%；攻击 / 法术格挡率 +{Num(values.RevivalBlockChancePercent)}%、格挡比例上限 +{Num(values.RevivalBlockRatioCapPercent)}%"
                : $"移动：元素 / 腐蚀抗性上限 -{Num(values.RevivalResistanceCapPenaltyPercent)}%；停止移动后可获得升温效果与格挡加成")
            : "未选择专属复苏词缀";

        var finalContribs = new List<StatAffixContribution>
        {
            Make(itemTitle, "合计", "—", "战火狂徒",
                $"基础秒伤 {baseText} × 弹药 {Num(baseAmmoFactor)} × 45 升温 {Num(heatDamageFactor)} × 60 温度 {Num(stopOrExtremeFactor)} × 75 攻速 {Num(heatAttackSpeedFactor)} × 75 额外 {Num(eternalExtraFactor)} × 击退 {Num(knockbackFactor)} × 射击 {Num(fireUptime)} = {finalText}",
                StatAffixContributionKind.Flat, finalDps, "枪3最终秒伤"),
        };
        var multiplierContribs = new List<StatAffixContribution>
        {
            Make(itemTitle, "基础", $"Lv.{values.BaseTraitRank}", "战火狂徒",
                $"额外 +{Num(values.BaseAmmoDamagePercent)}% 伤害（×{Num(baseAmmoFactor)}）；+2 投射物数量；弹匣每 +1 投射物 / 分裂 +3 容量",
                StatAffixContributionKind.Percent, values.BaseAmmoDamagePercent, "基础增伤"),
            Make(itemTitle, "60 级", $"Lv.{Math.Max(values.StopWarRank, values.ExtremeTempRank)}",
                values.HasStopWar ? "止战之息" : "极端温差",
                values.HasStopWar
                    ? $"满层升温 + 持续过热；额外 +{Num(values.StopWarExtraDamagePercent)}% 伤害"
                    : $"满层进入红温，升温效果 ×2；额外 +{Num(values.ExtremeTempExtraDamagePercent)}% 伤害",
                StatAffixContributionKind.Percent,
                values.HasStopWar ? values.StopWarExtraDamagePercent : values.ExtremeTempExtraDamagePercent,
                values.HasStopWar ? "止战之息" : "极端温差"),
            Make(itemTitle, "75 级", $"Lv.{Math.Max(values.EndlessWarRank, values.EternalFlameRank)}",
                values.HasEndlessWar ? "狂战无止" : "战火永燃",
                values.HasEndlessWar
                    ? $"每 1% 击退距离 +{Num(values.KnockbackDamagePerPercent)}% 伤害（最多 100 层）；当前击退距离 {Signed(values.KnockbackDistancePercent)}% → +{Num(knockbackBonus)}%"
                    : $"每层升温 +{Num(values.AttackSpeedPerHeatPercent)}% 攻击和施法速度；额外 +{Num(values.EternalFlameExtraDamagePercent)}% 伤害",
                StatAffixContributionKind.Percent,
                values.HasEndlessWar ? knockbackBonus : values.EternalFlameExtraDamagePercent,
                values.HasEndlessWar ? "狂战无止" : "战火永燃"),
        };
        if (values.HasArtificialMoon)
        {
            multiplierContribs.Add(Make(itemTitle, "基础", $"Lv.{values.BaseTraitRank}", "人造月亮",
                "+50% 升温效果", StatAffixContributionKind.Percent, 50, "人造月亮"));
        }

        var heatContribs = new List<StatAffixContribution>
        {
            Make(itemTitle, "45 级", $"Lv.{snapshot.RankOf(ZealotOfWarTraitCalculator.BurnGloryId)}", "焚尽荣光",
                values.HasHeat
                    ? $"每层升温额外 +{Num(heatDamagePerStack)}% 投射物伤害、0.1 投射物最大偏转角；有效升温 {Num(effectiveHeat)} 层 → 伤害 ×{Num(heatDamageFactor)}"
                    : "未点选 45 级特性",
                StatAffixContributionKind.Percent, heatDamageFactor, "焚尽荣光"),
        };
        if (values.HasEternalFlame)
        {
            heatContribs.Add(Make(itemTitle, "75 级", $"Lv.{values.EternalFlameRank}", "战火永燃",
                $"每层升温额外 +{Num(values.AttackSpeedPerHeatPercent)}% 攻击和施法速度；有效升温 {Num(effectiveHeat)} 层 → ×{Num(heatAttackSpeedFactor)}",
                StatAffixContributionKind.Percent, heatAttackSpeedFactor, "战火永燃攻速"));
        }

        if (values.HasRevival)
        {
            heatContribs.Add(Make(itemTitle, "复苏", "自缚枷锁", "战火狂徒",
                values.IsStationary
                    ? $"+{Num(values.RevivalHeatEffectBonusPercent)}% 升温效果（当前停止移动）"
                    : "当前移动中，未获得停止移动后的升温效果与格挡加成",
                StatAffixContributionKind.Percent, values.RevivalHeatEffectBonusPercent, "自缚枷锁"));
        }

        var magazineContribs = new List<StatAffixContribution>
        {
            Make(itemTitle, "基础", $"Lv.{values.BaseTraitRank}", "战火狂徒",
                $"基础 +6 初始弹匣；+2 基础投射物 + 外部投射物 {Num(values.ExternalProjectileCount)} + 分裂 {Num(values.ExternalSplitCount)}，每点 +3 弹匣 → {Num(values.MagazineCapacity)} 发",
                StatAffixContributionKind.Flat, values.MagazineCapacity, "弹匣容量"),
        };

        var fireContribs = new List<StatAffixContribution>
        {
            Make(itemTitle, "温度循环", "—", "战火狂徒",
                values.HasStopWar
                    ? "止战之息：满层升温 + 持续过热，不强制装填，射击覆盖 100%"
                    : values.HasExtremeTemp
                        ? $"极端温差自动循环：满层升温后红温 10 秒（升温效果 ×2），结束后装填 {Num(reloadTime)} 秒；周期 {Num(cycle)} 秒"
                        : $"自动装填循环：装填 {Num(reloadTime)} 秒；当前有效射击 {Num(fireUptime * 100)}%",
                StatAffixContributionKind.Percent, fireUptime * 100.0, "温度循环"),
        };
        var knockbackContribs = new List<StatAffixContribution>
        {
            Make(itemTitle, "75 级", $"Lv.{values.EndlessWarRank}", "狂战无止",
                $"击退距离词缀净增益 {Signed(values.KnockbackDistancePercent)}% × {Num(values.KnockbackDamagePerPercent)}% = +{Num(knockbackBonus)}% 伤害（最多 100 层）；每 1% 击退距离 -0.1 投射物最大偏转角",
                StatAffixContributionKind.Percent, knockbackBonus, "狂战无止"),
        };
        var revivalContribs = new List<StatAffixContribution>
        {
            Make(itemTitle, "复苏", "自缚枷锁", "战火狂徒",
                values.HasRevival
                    ? (values.IsStationary
                        ? "停止移动后 8 秒：升温效果 +30%、+20% 攻击和法术格挡率、+20% 格挡比例上限；移动时 -60% 元素和腐蚀抗性上限"
                        : "移动中：-60% 元素和腐蚀抗性上限；停止移动后获得升温效果 +30%、+20% 攻击和法术格挡率、+20% 格挡比例上限")
                    : "未装配专属追忆复苏词缀「自缚枷锁」",
                StatAffixContributionKind.Percent, values.HasRevival && values.IsStationary ? 30 : 0, "自缚枷锁"),
        };

        return new Dictionary<CalcAffixStatRow, StatAffixResult>
        {
            [CalcAffixStatRow.ZealotFinalDps] = CreateRow(CalcAffixStatRow.ZealotFinalDps, "枪3·最终秒伤", finalText, finalDps,
                "基础秒伤 × 特性倍率", $"基础秒伤 {baseText} × 总倍率 {multiplierText}", finalContribs,
                "枪3最终秒伤 = 本体基础秒伤 × 基础额外伤害 × 温度效果（45 升温 / 60 温度 / 75 攻速与额外）× 狂战无止 × 有效射击覆盖率。"),
            [CalcAffixStatRow.ZealotDamageMultiplier] = CreateRow(CalcAffixStatRow.ZealotDamageMultiplier, "枪3·特性倍率", multiplierText, multiplier,
                "基础 / 45 / 60 / 75 / 温度循环", $"各特性倍率乘积 = {multiplierText}", multiplierContribs,
                "枪3总倍率 = 额外伤害、升温效果、红温 / 过热（若适用）、战火永燃攻速、狂战无止击退伤害与有效射击覆盖率的乘积。"),
            [CalcAffixStatRow.ZealotMagazineCapacity] = CreateRow(CalcAffixStatRow.ZealotMagazineCapacity, "弹匣容量", magazineText, values.MagazineCapacity,
                "6 + 每投射物 / 分裂 +3", $"6 + 3 ×（2 基础投射物 + {Num(values.ExternalProjectileCount)} 外部投射物 + {Num(values.ExternalSplitCount)} 分裂） = {Num(values.MagazineCapacity)} 发",
                magazineContribs,
                "枪3弹匣容量 = 6 + 3 ×（基础 +2 投射物数量 + 词缀列表非技能来源的投射物数量与分裂数量）；技能自身与所连辅助提供的数量不计入。"),
            [CalcAffixStatRow.ZealotHeat] = CreateRow(CalcAffixStatRow.ZealotHeat, "升温与红温", heatText, effectiveHeat,
                "满层 = 当前弹匣容量", $"上限 {Num(heatMax)} 层；有效 {Num(effectiveHeat)} 层；{(hasRed ? $"红温覆盖 {Num(redUptime * 100)}%（红温升温效果 ×2）" : hasOverheat ? "止战之息维持过热" : "无红温 / 过热")}",
                heatContribs,
                "升温满层按当前弹匣容量计；每层升温按 45 级数值提供额外投射物伤害，战火永燃按层提供攻击和施法速度；Lv.5 人造月亮 +50% 升温效果；红温期间升温效果 ×2；自缚枷锁停止移动后 +30% 升温效果。"),
            [CalcAffixStatRow.ZealotFireUptime] = CreateRow(CalcAffixStatRow.ZealotFireUptime, "有效射击覆盖率", fireText, fireUptime * 100.0,
                "温度循环 / 装填", $"{(values.HasStopWar ? "止战之息 100%" : $"红温覆盖 {Num(redUptime * 100)}%；装填 {Num(reloadTime)} 秒；周期 {Num(cycle)} 秒")}",
                fireContribs,
                "止战之息维持满层升温与过热，不强制装填；极端温差按满层红温 10 秒后装填的长期循环估算；未点 60 时按过热 10 秒后强制装填估算。"),
            [CalcAffixStatRow.ZealotKnockback] = CreateRow(CalcAffixStatRow.ZealotKnockback, "击退距离与狂战无止", knockbackText, knockbackBonus,
                "词缀列表击退距离", $"击退距离净增益 {Signed(values.KnockbackDistancePercent)}%；每 1% 击退距离 +{Num(values.KnockbackDamagePerPercent)}% 伤害，最多 100 层",
                knockbackContribs,
                "击退距离从装备 / 天赋 / 神格 / 追忆等词缀列表解析；狂战无止每 1% 击退距离额外提高伤害并降低 0.1 投射物最大偏转角，上限 100 层。"),
            [CalcAffixStatRow.ZealotRevival] = CreateRow(CalcAffixStatRow.ZealotRevival, "追忆复苏·自缚枷锁", values.HasRevival ? (values.IsStationary ? "静止生效" : "移动中") : "—",
                values.HasRevival && values.IsStationary ? 30 : 0,
                "停止移动后", "停止移动后 8 秒：额外 +30% 升温效果、+20% 攻击和法术格挡率、+20% 格挡比例上限；移动时 -60% 元素和腐蚀抗性上限",
                revivalContribs,
                "自缚枷锁的停止移动条件按配置项角色状态「停止移动」判定；格挡率 / 格挡比例上限已进入 BlockCalculator 与格挡生存行；移动时 -60% 元素 / 腐蚀抗性上限已并入抗性上限计算。"),
        };
    }

    private static StatAffixContribution Make(string itemTitle, string slot, string tierBadge, string affixName, string text,
        StatAffixContributionKind kind, double value, string label)
        => new("角色", itemTitle, "战火狂徒", slot, tierBadge, affixName, text, kind, value, 1, CustomLabel: label);

    private static StatAffixResult CreateRow(CalcAffixStatRow row, string name, string valueText, double resultValue,
        string baseLabel, string baseFormulaText, IReadOnlyList<StatAffixContribution> contributions, string formulaHint)
        => new(row, name, valueText, resultValue, resultValue, resultValue, 1.0,
            baseLabel, valueText, baseFormulaText, "英雄特性", formulaHint, string.Empty,
            "当前结果", string.Empty, string.Empty, name, baseFormulaText, formulaHint,
            "当前英雄特性未启用时该行不显示。", contributions);

    private static string Num(double value) => Math.Abs(value) < 1e-9 ? "0" : value.ToString("0.##", CultureInfo.InvariantCulture);
    private static string Signed(double value) => (value >= 0 ? "+" : string.Empty) + Num(value);
}
