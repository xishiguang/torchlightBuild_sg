using System.Globalization;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Calculation;

/// <summary>猫1·疾风追猎最终伤害、追猎 / 游兴 / 60·75 特性与专属追忆复苏结果。</summary>
public sealed record WindStalkerCalculationResult
{
    public bool IsActive { get; init; }
    public bool IsAttackSkill { get; init; }
    public double BaseDps { get; init; }
    public double FinalDps { get; init; }
    public double DamageMultiplier { get; init; } = 1;
    public double MoveSpeedPercent { get; init; }
    public double StalkerLayers { get; init; }
    public double StalkerDamageBonusPercent { get; init; }
    public double MerryDamageBonusPercent { get; init; }
    public double CatEyeDamagePercent { get; init; }
    public double CatBarrageDamagePercent { get; init; }
    public double CatPounceChancePercent { get; init; }
    public double CatPounceFactor { get; init; } = 1;
    public double MarkCritDamageTakenPercent { get; init; }
    public double MarkEvasionReductionPercent { get; init; }
    public double MarkDamageFactor { get; init; } = 1;
    public double HuntingInstinctUptimePercent { get; init; }
    public IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> Rows { get; init; }
        = new Dictionary<CalcAffixStatRow, StatAffixResult>();
    public static WindStalkerCalculationResult Inactive { get; } = new();
}

/// <summary>
/// 猫1 计算器：角色基础秒伤已由通用连续攻击计算器换算连续攻击期望与 +20% 攻速 / 自带辅助 / 追猎计数；
/// 本计算器继续处理猫1 的移动速度、追猎、游兴 / 嬉戏、猫眼视界 / 猫爪无影、猫爪连弹 / 猫猫俯冲、
/// 人造月亮标记与「猫咪的彻夜游猎」狩猎本能循环。
/// </summary>
public static class WindStalkerCalculator
{
    public static WindStalkerCalculationResult Calculate(
        HeroTraitSnapshot snapshot,
        DpsResult? bodyDps,
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats,
        MultistrikeResult multistrike,
        Skill? selectedSkill)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(stats);
        ArgumentNullException.ThrowIfNull(multistrike);
        WindStalkerValues values = WindStalkerTraitCalculator.Evaluate(snapshot);
        if (!values.IsActive)
        {
            return WindStalkerCalculationResult.Inactive;
        }

        double baseDps = bodyDps is { HasSkill: true } ? Math.Max(0, bodyDps.TotalDps) : 0;
        if (!multistrike.IsEligible || selectedSkill is null)
        {
            return new WindStalkerCalculationResult
            {
                IsActive = true,
                IsAttackSkill = false,
                BaseDps = baseDps,
                FinalDps = baseDps,
                DamageMultiplier = 1,
                Rows = new Dictionary<CalcAffixStatRow, StatAffixResult>(),
            };
        }

        double moveSpeedValue = stats.TryGetValue(CalcAffixStatRow.MoveSpeed, out StatAffixResult? moveRow)
            ? moveRow.ResultValue
            : GameConstants.BaseMovementSpeed;
        double moveSpeedPercent = GameConstants.BaseMovementSpeed > 0
            ? (moveSpeedValue / GameConstants.BaseMovementSpeed - 1.0) * 100.0
            : 0;

        double merryBonus = values.HasMerry
            ? Math.Min(values.MerryDamageCapPercent, moveSpeedPercent * values.MerryMoveSpeedCoeffPercent / 100.0)
            : 0;
        double stalkerBonus = multistrike.HasContinuousAttack
            ? values.StalkerLayers * values.StalkerDamagePerLayerPercent
            : 0;
        double pounceChancePercent = 0;
        double pounceFactor = 1;
        if (values.HasCatPounce && multistrike.HasContinuousAttack)
        {
            pounceChancePercent = Math.Clamp(moveSpeedPercent * values.CatPounceChancePerMoveSpeedPercent, 0, 100);
            if (multistrike.AverageCountFactor > 1e-9)
            {
                pounceFactor = 1 + pounceChancePercent / 100.0
                    * (multistrike.MaxCountFactor / multistrike.AverageCountFactor - 1);
            }
        }

        double markFactor = 1;
        if (values.HasArtificialMoonMark && bodyDps is { HasSkill: true })
        {
            double critChance = bodyDps.CritChancePercent / 100.0;
            double critMultiplier = bodyDps.CritDamagePercent / 100.0;
            double oldCrit = 1 + critChance * (critMultiplier - 1);
            double newCrit = 1 + critChance * (critMultiplier * (1 + values.MarkCritDamageTakenPercent / 100.0) - 1);
            if (critChance > 0 && critMultiplier > 0)
            {
                markFactor = oldCrit > 1e-9 ? newCrit / oldCrit : 1;
            }
        }

        double baseExtra = 1 + values.BaseAttackDamagePercent / 100.0;
        double merryFactor = 1 + merryBonus / 100.0;
        double stalkerFactor = 1 + stalkerBonus / 100.0;
        double catEyeFactor = 1 + values.CatEyeDamagePercent / 100.0;
        double catBarrageFactor = 1 + values.CatBarrageExtraDamagePercent / 100.0;
        double multiplier = baseExtra * merryFactor * stalkerFactor * catEyeFactor * catBarrageFactor
            * pounceFactor * markFactor;
        double finalDps = baseDps * multiplier;

        string itemTitle = $"英雄特性 · {snapshot.HeroName} · {snapshot.TraitName}";
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> rows = BuildRows(
            values, snapshot, itemTitle, baseDps, finalDps, multiplier, moveSpeedPercent,
            stalkerBonus, merryBonus, pounceChancePercent, pounceFactor, markFactor,
            multistrike, baseExtra, catEyeFactor, catBarrageFactor);

        return new WindStalkerCalculationResult
        {
            IsActive = true,
            IsAttackSkill = true,
            BaseDps = baseDps,
            FinalDps = finalDps,
            DamageMultiplier = multiplier,
            MoveSpeedPercent = moveSpeedPercent,
            StalkerLayers = values.StalkerLayers,
            StalkerDamageBonusPercent = stalkerBonus,
            MerryDamageBonusPercent = merryBonus,
            CatEyeDamagePercent = values.CatEyeDamagePercent,
            CatBarrageDamagePercent = values.CatBarrageExtraDamagePercent,
            CatPounceChancePercent = pounceChancePercent,
            CatPounceFactor = pounceFactor,
            MarkCritDamageTakenPercent = values.HasArtificialMoonMark ? values.MarkCritDamageTakenPercent : 0,
            MarkEvasionReductionPercent = values.HasArtificialMoonMark ? values.MarkEvasionReductionPercent : 0,
            MarkDamageFactor = markFactor,
            HuntingInstinctUptimePercent = values.HuntingInstinctUptimePercent,
            Rows = rows,
        };
    }

    private static IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> BuildRows(
        WindStalkerValues values, HeroTraitSnapshot snapshot, string itemTitle,
        double baseDps, double finalDps, double multiplier, double moveSpeedPercent,
        double stalkerBonus, double merryBonus, double pounceChancePercent, double pounceFactor,
        double markFactor, MultistrikeResult multistrike, double baseExtra, double catEyeFactor,
        double catBarrageFactor)
    {
        string finalText = DpsCalculator.FormatDps(finalDps);
        string baseText = DpsCalculator.FormatDps(baseDps);
        string stalkerText = $"满层 {Num(values.StalkerLayers)} / 上限 {Num(values.StalkerLayerCap)} 层（每层 +{Num(values.StalkerDamagePerLayerPercent)}% → +{Num(stalkerBonus)}%）";
        string merryText = values.HasMerry
            ? $"移速 {Signed(moveSpeedPercent)}% × {Num(values.MerryMoveSpeedCoeffPercent)}% → 额外攻击伤害 +{Num(merryBonus)}%（上限 +{Num(values.MerryDamageCapPercent)}%）"
            : $"嬉戏：自带 10 级连续攻击辅助；额外 +{Num(values.PlayAttackSpeedPercent)}% 攻击速度";
        string eyeText = values.HasCatEye
            ? $"猫眼视界：+{Num(values.CatEyeDamagePercent)}% 伤害；追猎上限 +3（当前 {Num(values.StalkerLayerCap)} 层）"
            : $"猫爪无影：连续攻击伤害额外递增 +{Num(values.CatClawExtraIncrementPercent)}%";
        string clawText = values.HasCatBarrage
            ? $"猫爪连弹：+{Num(values.CatBarrageExtraDamagePercent)}% 伤害；每 3 层追猎 +1 初始连续攻击计数（当前 +{Num(WindStalkerTraitCalculator.ResolveInitialCountBonus(snapshot))}）"
            : $"猫猫俯冲：移速 {Signed(moveSpeedPercent)}% → {Num(pounceChancePercent)}% 概率使该次攻击按最大连续攻击计数结算（×{Num(pounceFactor)}）";
        string revivalText = values.HasRevival
            ? $"猫咪的彻夜游猎：狩猎本能覆盖率 {Num(values.HuntingInstinctUptimePercent)}%（5 层游兴 + 30 秒循环）；+1 初始与最大连续攻击计数；最大计数攻击额外 +15% 攻击伤害"
            : "未选择专属复苏词缀";

        var finalContribs = new List<StatAffixContribution>
        {
            Make(itemTitle, "合计", "—", "疾风追猎",
                $"连续攻击后基础秒伤 {baseText} × 基础 {Num(baseExtra)} × 游兴 {Num(1 + merryBonus / 100)} × 追猎 {Num(1 + stalkerBonus / 100)} × 60 {Num(catEyeFactor)} × 75 {Num(catBarrageFactor)} × 俯冲 {Num(pounceFactor)} × 标记 {Num(markFactor)} = {finalText}",
                StatAffixContributionKind.Flat, finalDps, "猫1最终秒伤"),
        };
        var multiplierContribs = new List<StatAffixContribution>
        {
            Make(itemTitle, "基础", $"Lv.{values.BaseTraitRank}", "疾风追猎",
                $"额外 +{Num(values.BaseAttackDamagePercent)}% 攻击伤害；+26% 移动速度；每移动 1 米获得一层追猎；追猎期间连续攻击计数不中断",
                StatAffixContributionKind.Percent, values.BaseAttackDamagePercent, "基础攻击伤害"),
            Make(itemTitle, "45 级", $"Lv.{Math.Max(values.MerryRank, values.PlayRank)}",
                values.HasMerry ? "游兴" : "嬉戏",
                values.HasMerry
                    ? $"移动速度增减的 {Num(values.MerryMoveSpeedCoeffPercent)}% 作用于额外攻击伤害，最多 +{Num(values.MerryDamageCapPercent)}%"
                    : $"核心技能被 10 级连续攻击辅助（同名手动辅助无效）；额外 +{Num(values.PlayAttackSpeedPercent)}% 攻击速度",
                StatAffixContributionKind.Percent,
                values.HasMerry ? merryBonus : values.PlayAttackSpeedPercent,
                values.HasMerry ? "游兴" : "嬉戏"),
            Make(itemTitle, "60 级", $"Lv.{Math.Max(values.CatEyeRank, values.CatClawRank)}",
                values.HasCatEye ? "猫眼视界" : "猫爪无影",
                values.HasCatEye
                    ? $"达到最大连续攻击计数时 +1 追猎层数上限（最多 +3）；额外 {Signed(values.CatEyeDamagePercent)}% 伤害"
                    : $"达到最大连续攻击计数后 4 秒内，连续攻击伤害额外递增 +{Num(values.CatClawExtraIncrementPercent)}%",
                StatAffixContributionKind.Percent,
                values.HasCatEye ? values.CatEyeDamagePercent : values.CatClawExtraIncrementPercent,
                values.HasCatEye ? "猫眼视界" : "猫爪无影"),
            Make(itemTitle, "75 级", $"Lv.{Math.Max(values.CatBarrageRank, values.CatPounceRank)}",
                values.HasCatBarrage ? "猫爪连弹" : "猫猫俯冲",
                values.HasCatBarrage
                    ? $"达到最大连续攻击计数时获得一层追猎；每 3 层追猎 +1 初始连续攻击计数；额外 {Signed(values.CatBarrageExtraDamagePercent)}% 伤害"
                    : $"连续攻击时每有 +1% 移动速度，{Num(values.CatPounceChancePerMoveSpeedPercent)}% 概率使该次攻击按最大连续攻击计数结算",
                StatAffixContributionKind.Percent,
                values.HasCatBarrage ? values.CatBarrageExtraDamagePercent : pounceChancePercent,
                values.HasCatBarrage ? "猫爪连弹" : "猫猫俯冲"),
        };
        if (values.HasArtificialMoonMark)
        {
            multiplierContribs.Add(Make(itemTitle, "基础", $"Lv.{values.BaseTraitRank}", "人造月亮",
                $"追猎持续期间标记 8 米内所有敌人；标记效果 +30%：目标闪避 -{Num(values.MarkEvasionReductionPercent)}%、受到暴击伤害 +{Num(values.MarkCritDamageTakenPercent)}%",
                StatAffixContributionKind.Percent, values.MarkCritDamageTakenPercent, "人造月亮标记"));
        }

        var stalkerContribs = new List<StatAffixContribution>
        {
            Make(itemTitle, "追猎", "4 秒", "疾风追猎",
                $"每层追猎连续攻击时额外 +13% 伤害；自动按满层 {Num(values.StalkerLayers)} 层（上限 {Num(values.StalkerLayerCap)}）估算 → +{Num(stalkerBonus)}%",
                StatAffixContributionKind.Percent, stalkerBonus, "追猎"),
        };
        var merryContribs = new List<StatAffixContribution>
        {
            Make(itemTitle, "45 级", $"Lv.{Math.Max(values.MerryRank, values.PlayRank)}",
                values.HasMerry ? "游兴" : "嬉戏",
                values.HasMerry
                    ? $"当前移速净增减 {Signed(moveSpeedPercent)}%；每 1% 移速的 {Num(values.MerryMoveSpeedCoeffPercent)}% 作用于额外攻击伤害，封顶 +{Num(values.MerryDamageCapPercent)}% → +{Num(merryBonus)}%"
                    : $"核心技能被 10 级连续攻击辅助；额外 +{Num(values.PlayAttackSpeedPercent)}% 攻击速度",
                StatAffixContributionKind.Percent,
                values.HasMerry ? merryBonus : values.PlayAttackSpeedPercent,
                values.HasMerry ? "游兴" : "嬉戏"),
        };
        var eyeContribs = new List<StatAffixContribution>
        {
            Make(itemTitle, "60 级", $"Lv.{Math.Max(values.CatEyeRank, values.CatClawRank)}",
                values.HasCatEye ? "猫眼视界" : "猫爪无影",
                values.HasCatEye
                    ? $"达到最大连续攻击计数时 +1 追猎层数上限（最多 +3），追猎上限 → {Num(values.StalkerLayerCap)}；额外 {Signed(values.CatEyeDamagePercent)}% 伤害"
                    : $"达到最大连续攻击计数后 4 秒内，连续攻击伤害额外递增 +{Num(values.CatClawExtraIncrementPercent)}%",
                StatAffixContributionKind.Percent,
                values.HasCatEye ? values.CatEyeDamagePercent : values.CatClawExtraIncrementPercent,
                values.HasCatEye ? "猫眼视界" : "猫爪无影"),
        };
        var clawContribs = new List<StatAffixContribution>
        {
            Make(itemTitle, "75 级", $"Lv.{Math.Max(values.CatBarrageRank, values.CatPounceRank)}",
                values.HasCatBarrage ? "猫爪连弹" : "猫猫俯冲",
                values.HasCatBarrage
                    ? $"达到最大连续攻击计数时获得一层追猎；每 3 层追猎 +1 初始连续攻击计数（当前 +{Num(WindStalkerTraitCalculator.ResolveInitialCountBonus(snapshot))}）；额外 {Signed(values.CatBarrageExtraDamagePercent)}% 伤害"
                    : $"连续攻击时每有 +1% 移动速度，{Num(values.CatPounceChancePerMoveSpeedPercent)}% 概率使该次攻击造成相当于最大连续攻击计数的伤害；当前概率 {Num(pounceChancePercent)}%，期望倍率 ×{Num(pounceFactor)}",
                StatAffixContributionKind.Percent,
                values.HasCatBarrage ? values.CatBarrageExtraDamagePercent : pounceChancePercent,
                values.HasCatBarrage ? "猫爪连弹" : "猫猫俯冲"),
        };
        var revivalContribs = new List<StatAffixContribution>
        {
            Make(itemTitle, "复苏", "猫咪的彻夜游猎", "疾风追猎",
                values.HasRevival
                    ? $"对劲敌造成伤害时获得一层游兴，间隔 1 秒；5 层游兴获得狩猎本能 30 秒；循环覆盖率 {Num(values.HuntingInstinctUptimePercent)}%；狩猎本能期间无法获得游兴"
                    : "未装配专属追忆复苏词缀「猫咪的彻夜游猎」",
                StatAffixContributionKind.Percent, values.HuntingInstinctUptimePercent, "猫咪的彻夜游猎"),
        };

        return new Dictionary<CalcAffixStatRow, StatAffixResult>
        {
            [CalcAffixStatRow.WindStalkerFinalDps] = CreateRow(CalcAffixStatRow.WindStalkerFinalDps, "猫1·最终秒伤", finalText, finalDps,
                "连续攻击后基础秒伤 × 猫1特性倍率", $"连续攻击后基础秒伤 {baseText} × 总倍率 ×{Num(multiplier)}", finalContribs,
                "猫1最终秒伤 = 已含通用连续攻击期望（几率 / 最大计数 / 伤害递增 / 攻速 / 自带辅助 / 追猎计数）的基础秒伤 × 猫1 特性倍率。"),
            [CalcAffixStatRow.WindStalkerDamageMultiplier] = CreateRow(CalcAffixStatRow.WindStalkerDamageMultiplier, "猫1·特性倍率", "×" + Num(multiplier), multiplier,
                "基础 / 45 / 60 / 75 / 标记", $"各特性倍率乘积 = ×{Num(multiplier)}", multiplierContribs,
                "猫1特性倍率 = 基础攻击伤害 × 游兴 / 嬉戏 × 追猎 × 猫眼视界 / 猫爪无影 × 猫爪连弹 / 猫猫俯冲 × 人造月亮标记。"),
            [CalcAffixStatRow.WindStalkerStalker] = CreateRow(CalcAffixStatRow.WindStalkerStalker, "追猎", stalkerText, stalkerBonus,
                "追猎满层自动估算", $"追猎层数 {Num(values.StalkerLayers)} / 上限 {Num(values.StalkerLayerCap)}；每层 +13% 连续攻击伤害", stalkerContribs,
                "追猎持续 4 秒，初始上限 3 层；猫眼视界达到最大连续攻击计数时最多 +3 层上限。自动按满层估算；每层在连续攻击时额外 +13% 伤害。"),
            [CalcAffixStatRow.WindStalkerMerry] = CreateRow(CalcAffixStatRow.WindStalkerMerry, "游兴 / 嬉戏", merryText,
                values.HasMerry ? merryBonus : values.PlayAttackSpeedPercent,
                "45 级二选一", values.HasMerry ? $"游兴：移速净增减 {Signed(moveSpeedPercent)}% → {Num(values.MerryMoveSpeedCoeffPercent)}% → +{Num(merryBonus)}% 攻击伤害" : $"嬉戏：10 级连续攻击辅助（手动同名辅助无效）+{Num(values.PlayAttackSpeedPercent)}% 攻速", merryContribs,
                "游兴：移动速度增加或减少的 X% 同时作用于额外攻击伤害，最多 +cap%；嬉戏：核心技能被 10 级连续攻击辅助，额外攻速提高。"),
            [CalcAffixStatRow.WindStalkerEye] = CreateRow(CalcAffixStatRow.WindStalkerEye, "60 级特性", eyeText,
                values.HasCatEye ? values.CatEyeDamagePercent : values.CatClawExtraIncrementPercent,
                "猫眼视界 / 猫爪无影", values.HasCatEye ? "达到最大连续攻击计数时追猎层数上限最多 +3；额外伤害" : "达到最大连续攻击计数后 4 秒内连续攻击伤害额外递增", eyeContribs,
                "猫眼视界提供追猎层数上限；猫爪无影提供连续攻击伤害额外递增；均按自动满层 / 达到最大计数估算。"),
            [CalcAffixStatRow.WindStalkerClaw] = CreateRow(CalcAffixStatRow.WindStalkerClaw, "75 级特性", clawText,
                values.HasCatBarrage ? values.CatBarrageExtraDamagePercent : pounceChancePercent,
                "猫爪连弹 / 猫猫俯冲", values.HasCatBarrage ? "达到最大计数获得追猎；每 3 层追猎 +1 初始连续攻击计数" : "按移动速度概率使攻击按最大连续攻击计数结算", clawContribs,
                "猫爪连弹把追猎换算为初始连续攻击计数；猫猫俯冲把移动速度换算为按最大计数结算的概率，并按通用连续攻击平均计数 / 最大计数伤害因子折算 DPS 期望。"),
            [CalcAffixStatRow.WindStalkerRevival] = CreateRow(CalcAffixStatRow.WindStalkerRevival, "追忆复苏·猫咪的彻夜游猎", values.HasRevival ? "狩猎本能" : "—",
                values.HuntingInstinctUptimePercent,
                "5 层游兴 → 30 秒狩猎本能", values.HasRevival ? $"狩猎本能覆盖率 {Num(values.HuntingInstinctUptimePercent)}%；+1 初始与最大连续攻击计数；最大计数攻击额外 +15% 攻击伤害" : "未装配专属追忆复苏", revivalContribs,
                "对劲敌造成伤害获得游兴（间隔 1 秒），5 层获得狩猎本能 30 秒；期间无法获得游兴。自动按 5 秒启动 + 30 秒持续循环计算覆盖率，并与连续攻击最大计数 / 初始计数效果按覆盖率加权。"),
        };
    }

    private static StatAffixContribution Make(string itemTitle, string slot, string tierBadge, string affixName, string text,
        StatAffixContributionKind kind, double value, string label)
        => new("角色", itemTitle, "疾风追猎", slot, tierBadge, affixName, text, kind, value, 1, CustomLabel: label);

    private static StatAffixResult CreateRow(CalcAffixStatRow row, string name, string valueText, double resultValue,
        string baseLabel, string baseFormulaText, IReadOnlyList<StatAffixContribution> contributions, string formulaHint)
        => new(row, name, valueText, resultValue, resultValue, resultValue, 1.0,
            baseLabel, valueText, baseFormulaText, "猫1特性", formulaHint, string.Empty,
            "当前结果", string.Empty, string.Empty, name, baseFormulaText, formulaHint,
            "当前英雄特性未启用时该行不显示。", contributions);

    private static string Num(double value) => Math.Abs(value) < 1e-9 ? "0" : value.ToString("0.##", CultureInfo.InvariantCulture);
    private static string Signed(double value) => (value >= 0 ? "+" : string.Empty) + Num(value);
}
