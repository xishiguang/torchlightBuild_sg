using System.Globalization;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 圣枪·卡里诺「荣光游侠」（枪1）的最终伤害与机制覆盖率结果。
/// 只量化英雄特性自身与专属追忆复苏「皇家军火库」；特殊弹药辅助技能的效果仍由现有技能 / 辅助体系决定。
/// </summary>
public sealed record RangerOfGloryCalculationResult
{
    public bool IsActive { get; init; }

    public bool IsProjectileSkill { get; init; }

    public double BaseDps { get; init; }

    public double FinalDps { get; init; }

    public double DamageMultiplier { get; init; } = 1;

    public double MagazineCapacity { get; init; } = RangerOfGloryTraitCalculator.MagazineCapacity;

    public double ReloadTimeSeconds { get; init; }

    public double FireUptimePercent { get; init; }

    public double MagicShotUptimePercent { get; init; }

    public double MagicShotDurationSeconds { get; init; }

    public double SpecialAmmoChancePercent { get; init; }

    public double SpecialAmmoPerShot { get; init; }

    public int SpecialAmmoSlots { get; init; }

    public double BaseAmmoDamagePercent { get; init; }

    public double BaseAmmoFactor { get; init; } = 1;

    public double SpecialAmmoDamageFactor { get; init; } = 1;

    public double CleaveDamageFactor { get; init; } = 1;

    public double RoyalArsenalProjectileSpeedPercent { get; init; }

    public double RoyalArsenalProjectileDamagePercent { get; init; }

    public double SpeedBonusPercent { get; init; }

    public double InsideShotFractionPercent { get; init; }

    public bool HasArtificialMoon { get; init; }

    public bool HasAmmoExpert { get; init; }

    public bool HasCleave { get; init; }

    public bool HasRapidTrigger { get; init; }

    public bool HasEternal { get; init; }

    public bool HasPreparedness { get; init; }

    public bool HasRoyalArsenal { get; init; }

    public IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> Rows { get; init; }
        = new Dictionary<CalcAffixStatRow, StatAffixResult>();

    public static RangerOfGloryCalculationResult Inactive { get; } = new();
}

/// <summary>
/// 枪1「荣光游侠」计算器：把英雄特性与「皇家军火库」折算成相对本体 DPS 的期望倍率，
/// 并提供装填、魔术射击覆盖率、特殊弹药装填几率与每发特殊弹药消耗的明细行。
/// </summary>
public static class RangerOfGloryCalculator
{
    public static RangerOfGloryCalculationResult Calculate(
        HeroTraitSnapshot snapshot,
        DpsResult? bodyDps,
        Skill? selectedSkill)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        RangerOfGloryValues values = RangerOfGloryTraitCalculator.Evaluate(snapshot);
        if (!values.IsActive)
        {
            return RangerOfGloryCalculationResult.Inactive;
        }

        double baseDps = bodyDps is { HasSkill: true } ? Math.Max(0, bodyDps.TotalDps) : 0;
        if (!RangerOfGloryTraitCalculator.IsProjectileSkill(selectedSkill))
        {
            // 枪1的弹药 / 特殊弹药 / 装填规则只对投射物技能生效；不把非投射物技能的结果写进专项行。
            return new RangerOfGloryCalculationResult
            {
                IsActive = true,
                IsProjectileSkill = false,
                BaseDps = baseDps,
                FinalDps = baseDps,
                DamageMultiplier = 1,
                Rows = new Dictionary<CalcAffixStatRow, StatAffixResult>(),
            };
        }

        double speed = bodyDps is { HasSkill: true } ? Math.Max(0, bodyDps.Speed) : 0;
        double speedBase = bodyDps is { HasSkill: true } ? Math.Max(0, bodyDps.SpeedBase) : 0;
        double speedBonusFraction = speedBase > 1e-9 ? speed / speedBase - 1.0 : 0;
        double speedBonusPercent = speedBonusFraction * 100.0;

        // 基础特性：0.6 秒基础装填；攻击 / 施法速度加成的最大值的 150% 作用于装填速度。
        double reloadSpeedFactor = Math.Max(0.05, 1.0 + 1.5 * speedBonusFraction);
        double reloadTime = RangerOfGloryTraitCalculator.ReloadBaseSeconds / reloadSpeedFactor;
        double capacity = values.MagazineCapacity;
        double firingTime = speed > 1e-9 ? capacity / speed : 0;
        double fireFractionOutside = firingTime > 0 ? firingTime / (firingTime + reloadTime) : 0;

        // 特殊弹药装填几率：45 级 +30%，基础 Lv.5 人造月亮 +20%，裂风扳机：攻击 / 施法速度加成的 15~31%。
        double specialChance = 0;
        if (values.HasAmmoExpert)
        {
            specialChance = 0.30;
            if (values.HasArtificialMoon)
            {
                specialChance += RangerOfGloryTraitCalculator.ArtificialMoonSpecialAmmoChancePercent / 100.0;
            }

            if (values.HasRapidTrigger)
            {
                specialChance += values.RapidTriggerSpeedPercent / 100.0 * speedBonusFraction;
            }

            specialChance = Math.Clamp(specialChance, 0, 1);
        }

        // 魔术射击：消耗特殊弹药 50% 触发，间隔 8 秒，持续 4 秒（Lv.5 人造月亮 +20%）；永不停歇每枚特殊弹药延长。
        bool hasMagicShot = values.HasAmmoExpert;
        double ammoPerShotInside = values.HasCleave ? capacity : RangerOfGloryTraitCalculator.MagicShotAmmoPerShot;
        double baseMagicDuration = RangerOfGloryTraitCalculator.MagicShotBaseDurationSeconds
            * (1.0 + (values.HasArtificialMoon ? RangerOfGloryTraitCalculator.ArtificialMoonMagicShotDurationPercent / 100.0 : 0));
        double extensionPerSpecial = values.HasEternal ? values.EternalExtensionSeconds : 0;
        double extensionRateInside = hasMagicShot
            ? speed * (ammoPerShotInside * specialChance) * extensionPerSpecial
            : 0;
        double effectiveMagicDuration = extensionRateInside >= 1.0
            ? double.PositiveInfinity
            : baseMagicDuration / Math.Max(1e-9, 1.0 - extensionRateInside);

        double magicUptime = 0;
        if (hasMagicShot && specialChance > 0 && speed > 1e-9)
        {
            if (double.IsPositiveInfinity(effectiveMagicDuration) || effectiveMagicDuration >= RangerOfGloryTraitCalculator.MagicShotIntervalSeconds)
            {
                magicUptime = 1.0;
            }
            else
            {
                double specialRateOutside = speed * specialChance * fireFractionOutside;
                if (specialRateOutside > 1e-9)
                {
                    double waitAfterInterval = 1.0 / (RangerOfGloryTraitCalculator.MagicShotTriggerChance * specialRateOutside);
                    magicUptime = Math.Clamp(
                        effectiveMagicDuration / (RangerOfGloryTraitCalculator.MagicShotIntervalSeconds + waitAfterInterval),
                        0, 1);
                }
            }
        }

        double fireUptime = Math.Clamp((1.0 - magicUptime) * fireFractionOutside + magicUptime, 0, 1);
        double shotsInside = magicUptime * speed;
        double shotsOutside = (1.0 - magicUptime) * speed * fireFractionOutside;
        double totalShotWeight = shotsInside + shotsOutside;
        double insideShotFraction = totalShotWeight > 1e-9 ? shotsInside / totalShotWeight : 0;
        double weightedAmmo = (1.0 - magicUptime) * fireFractionOutside * RangerOfGloryTraitCalculator.NormalAmmoPerShot
            + magicUptime * ammoPerShotInside;
        double averageSpecialPerShot = weightedAmmo > 1e-9
            ? specialChance * weightedAmmo / ((1.0 - magicUptime) * fireFractionOutside + magicUptime)
            : 0;

        // 额外伤害：45（弹药专家）与 75（有备无患）来自不同特性，各自独立叠乘；同一特性内每枚特殊弹药也独立叠乘。
        double perSpecialFactor = 1.0;
        if (values.HasAmmoExpert)
        {
            perSpecialFactor *= 1.0 + values.AmmoExpertDamagePercent / 100.0;
        }

        if (values.HasPreparedness)
        {
            perSpecialFactor *= 1.0 + values.PreparednessDamagePercent / 100.0;
        }

        double specialFactorForAmmo(double ammo)
            => perSpecialFactor <= 1.0000001
                ? 1.0
                : Math.Pow(1.0 + specialChance * (perSpecialFactor - 1.0), Math.Max(0, ammo));

        double specialFactorOutside = specialFactorForAmmo(RangerOfGloryTraitCalculator.NormalAmmoPerShot);
        double specialFactorInside = specialFactorForAmmo(ammoPerShotInside);
        double cleaveFactorInside = values.HasCleave && specialChance > 0
            ? Math.Pow(1.0 + specialChance * (values.CleaveDamagePercent / 100.0), Math.Max(0, ammoPerShotInside))
            : 1.0;
        double specialCleaveFactor = (1.0 - insideShotFraction) * specialFactorOutside
            + insideShotFraction * specialFactorInside * cleaveFactorInside;

        double baseAmmoFactor = 1.0 + values.BaseAmmoDamagePercent / 100.0;
        double royalDamageFactor = 1.0 + values.RoyalArsenalProjectileDamagePercent / 100.0;
        double multiplier = baseAmmoFactor * royalDamageFactor * fireUptime * specialCleaveFactor;
        double finalDps = baseDps * multiplier;

        string itemTitle = $"英雄特性 · {snapshot.HeroName} · {snapshot.TraitName}";
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> rows = BuildRows(
            values, snapshot, itemTitle, baseDps, finalDps, multiplier,
            reloadTime, fireUptime, magicUptime, effectiveMagicDuration,
            specialChance, averageSpecialPerShot, baseAmmoFactor,
            specialFactorOutside, specialFactorInside, cleaveFactorInside,
            specialCleaveFactor, royalDamageFactor,
            speedBonusPercent, insideShotFraction, ammoPerShotInside,
            fireFractionOutside, extensionRateInside);

        return new RangerOfGloryCalculationResult
        {
            IsActive = true,
            IsProjectileSkill = true,
            BaseDps = baseDps,
            FinalDps = finalDps,
            DamageMultiplier = multiplier,
            MagazineCapacity = capacity,
            ReloadTimeSeconds = reloadTime,
            FireUptimePercent = fireUptime * 100.0,
            MagicShotUptimePercent = magicUptime * 100.0,
            MagicShotDurationSeconds = effectiveMagicDuration,
            SpecialAmmoChancePercent = specialChance * 100.0,
            SpecialAmmoPerShot = averageSpecialPerShot,
            SpecialAmmoSlots = values.SpecialAmmoSlots,
            BaseAmmoDamagePercent = values.BaseAmmoDamagePercent,
            BaseAmmoFactor = baseAmmoFactor,
            SpecialAmmoDamageFactor = specialCleaveFactor,
            CleaveDamageFactor = cleaveFactorInside,
            RoyalArsenalProjectileSpeedPercent = values.RoyalArsenalProjectileSpeedPercent,
            RoyalArsenalProjectileDamagePercent = values.RoyalArsenalProjectileDamagePercent,
            SpeedBonusPercent = speedBonusPercent,
            InsideShotFractionPercent = insideShotFraction * 100.0,
            HasArtificialMoon = values.HasArtificialMoon,
            HasAmmoExpert = values.HasAmmoExpert,
            HasCleave = values.HasCleave,
            HasRapidTrigger = values.HasRapidTrigger,
            HasEternal = values.HasEternal,
            HasPreparedness = values.HasPreparedness,
            HasRoyalArsenal = values.HasRoyalArsenal,
            Rows = rows,
        };
    }

    private static IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> BuildRows(
        RangerOfGloryValues values,
        HeroTraitSnapshot snapshot,
        string itemTitle,
        double baseDps,
        double finalDps,
        double multiplier,
        double reloadTime,
        double fireUptime,
        double magicUptime,
        double magicDuration,
        double specialChance,
        double specialPerShot,
        double baseAmmoFactor,
        double specialFactorOutside,
        double specialFactorInside,
        double cleaveFactorInside,
        double specialCleaveFactor,
        double royalDamageFactor,
        double speedBonusPercent,
        double insideShotFraction,
        double ammoPerShotInside,
        double fireFractionOutside,
        double extensionRateInside)
    {
        string ranger = snapshot.TraitName;
        string baseText = DpsCalculator.FormatDps(baseDps);
        string finalText = DpsCalculator.FormatDps(finalDps);
        string multiplierText = "×" + Num(multiplier);
        string chanceText = Num(specialChance * 100.0) + "%";
        string magicUptimeText = Num(magicUptime * 100.0) + "%";
        string magicDurationText = double.IsPositiveInfinity(magicDuration) ? "∞" : Num(magicDuration);
        string reloadText = Num(reloadTime) + " 秒";
        string fireUptimeText = Num(fireUptime * 100.0) + "%";
        string specialPerShotText = Num(specialPerShot) + " 枚/发";
        string revivalText = values.HasRoyalArsenal
            ? $"投射物速度 +{Num(values.RoyalArsenalProjectileSpeedPercent)}% / 额外投射物伤害 +{Num(values.RoyalArsenalProjectileDamagePercent)}%"
            : "未选择专属复苏词缀";

        var finalContribs = new List<StatAffixContribution>
        {
            Make(itemTitle, "基础", $"Lv.{values.BaseTraitRank}", ranger,
                $"基础秒伤 {baseText} × 弹药增伤 {Num(baseAmmoFactor)} × 特殊弹药 {Num(specialCleaveFactor)} × 皇家军火库 {Num(royalDamageFactor)} × 有效射击 {Num(fireUptime)}",
                StatAffixContributionKind.Flat, finalDps, "枪1最终秒伤"),
        };
        var multiplierContribs = new List<StatAffixContribution>
        {
            Make(itemTitle, "基础", $"Lv.{values.BaseTraitRank}", "荣光游侠",
                $"消耗弹药时额外 +{Num(values.BaseAmmoDamagePercent)}% 投射物伤害（×{Num(baseAmmoFactor)}）",
                StatAffixContributionKind.Percent, values.BaseAmmoDamagePercent, "基础弹药增伤"),
            Make(itemTitle, "45 级", $"Lv.{values.AmmoExpertRank}", "弹药专家",
                values.HasAmmoExpert
                    ? $"消耗特殊弹药额外 +{Num(values.AmmoExpertDamagePercent)}%（每枚独立叠乘）"
                    : "未点选 45 级特性",
                StatAffixContributionKind.Percent, values.AmmoExpertDamagePercent, "弹药专家"),
            Make(itemTitle, "60 级", $"Lv.{Math.Max(values.CleaveRank, values.RapidTriggerRank)}",
                values.HasCleave ? "倾泻" : "裂风扳机",
                values.HasCleave
                    ? $"魔术射击每次消耗全部 {Num(values.MagazineCapacity)} 发弹药；每枚特殊弹药额外 +{Num(values.CleaveDamagePercent)}% 伤害（×{Num(cleaveFactorInside)}）"
                    : $"攻击 / 施法速度加成的 {Num(values.RapidTriggerSpeedPercent)}% 作用于特殊弹药装填几率",
                StatAffixContributionKind.Percent,
                values.HasCleave ? values.CleaveDamagePercent : values.RapidTriggerSpeedPercent,
                values.HasCleave ? "倾泻" : "裂风扳机"),
            Make(itemTitle, "75 级", $"Lv.{Math.Max(values.EternalRank, values.PreparednessRank)}",
                values.HasEternal ? "永不停歇" : "有备无患",
                values.HasEternal
                    ? $"每枚特殊弹药延长魔术射击 {Num(values.EternalExtensionSeconds)} 秒（当前延长速率 {Num(extensionRateInside)} 秒/秒）"
                    : values.HasPreparedness
                        ? $"+1 特殊弹药槽位；消耗特殊弹药额外 +{Num(values.PreparednessDamagePercent)}%（每枚独立叠乘）"
                        : "未点选 75 级特性",
                StatAffixContributionKind.Percent,
                values.HasEternal ? values.EternalExtensionSeconds * 100.0 : values.PreparednessDamagePercent,
                values.HasEternal ? "永不停歇" : "有备无患"),
        };
        if (values.HasRoyalArsenal)
        {
            multiplierContribs.Add(Make(itemTitle, "复苏", "皇家军火库", "荣光游侠",
                $"华贵辅助 {snapshot.MagnificentSupportCount} 个 → 投射物速度 +{Num(values.RoyalArsenalProjectileSpeedPercent)}%（上限 150%）；崇高辅助 {snapshot.NobleSupportCount} 个 → 额外投射物伤害 +{Num(values.RoyalArsenalProjectileDamagePercent)}%（上限 30%）",
                StatAffixContributionKind.Percent, values.RoyalArsenalProjectileDamagePercent, "皇家军火库"));
        }

        multiplierContribs.Add(Make(itemTitle, "合计", "—", "荣光游侠",
            $"弹药增伤 {Num(baseAmmoFactor)} × 特殊弹药 {Num(specialCleaveFactor)} × 皇家军火库 {Num(royalDamageFactor)} × 有效射击 {Num(fireUptime)} = {multiplierText}",
            StatAffixContributionKind.Flat, multiplier, "枪1总倍率"));

        var chanceContribs = new List<StatAffixContribution>
        {
            Make(itemTitle, "45 级", $"Lv.{values.AmmoExpertRank}", "弹药专家",
                values.HasAmmoExpert ? "基础 +30% 特殊弹药装填几率" : "未点选 45 级特性",
                StatAffixContributionKind.Percent, values.HasAmmoExpert ? 30 : 0, "基础特殊弹药几率"),
        };
        if (values.HasArtificialMoon)
        {
            chanceContribs.Add(Make(itemTitle, "基础", $"Lv.{values.BaseTraitRank}", "人造月亮",
                "+20% 特殊弹药装填几率", StatAffixContributionKind.Percent, 20, "人造月亮"));
        }

        if (values.HasRapidTrigger)
        {
            chanceContribs.Add(Make(itemTitle, "60 级", $"Lv.{values.RapidTriggerRank}", "裂风扳机",
                $"攻击 / 施法速度加成 {Num(speedBonusPercent)}% × {Num(values.RapidTriggerSpeedPercent)}% = +{Num(values.RapidTriggerSpeedPercent * speedBonusPercent / 100.0)}% 特殊弹药装填几率",
                StatAffixContributionKind.Percent, values.RapidTriggerSpeedPercent * speedBonusPercent / 100.0, "裂风扳机"));
        }

        var magicContribs = new List<StatAffixContribution>
        {
            Make(itemTitle, "45 级", $"Lv.{values.AmmoExpertRank}", "弹药专家",
                values.HasAmmoExpert
                    ? $"消耗特殊弹药 50% 获得魔术射击，持续 {Num(4.0 * (1 + (values.HasArtificialMoon ? 0.2 : 0)))} 秒，间隔 8 秒；当前期望覆盖率 {Num(magicUptime * 100)}%"
                    : "未点选 45 级特性",
                StatAffixContributionKind.Percent, magicUptime * 100.0, "魔术射击"),
        };
        if (values.HasEternal)
        {
            magicContribs.Add(Make(itemTitle, "75 级", $"Lv.{values.EternalRank}", "永不停歇",
                $"每枚特殊弹药延长 {Num(values.EternalExtensionSeconds)} 秒；当前有效持续时间 {magicDurationText} 秒",
                StatAffixContributionKind.Percent, extensionRateInside * 100.0, "永不停歇"));
        }

        var reloadContribs = new List<StatAffixContribution>
        {
            Make(itemTitle, "基础", $"Lv.{values.BaseTraitRank}", "荣光游侠",
                $"基础装填 0.6 秒 ÷（1 + 攻击 / 施法速度加成 {Num(speedBonusPercent)}% × 150%） = {Num(reloadTime)} 秒",
                StatAffixContributionKind.Flat, reloadTime, "装填时间"),
        };
        var fireContribs = new List<StatAffixContribution>
        {
            Make(itemTitle, "基础", $"Lv.{values.BaseTraitRank}", "荣光游侠",
                $"弹匣容量 {Num(values.MagazineCapacity)} 发；普通射击装填停顿 {Num((1 - fireFractionOutside) * 100)}%；魔术射击覆盖率 {Num(magicUptime * 100)}%（魔术射击期间装填立即完成）",
                StatAffixContributionKind.Percent, fireUptime * 100.0, "有效射击覆盖率"),
        };
        var specialPerShotContribs = new List<StatAffixContribution>
        {
            Make(itemTitle, "45 级", $"Lv.{values.AmmoExpertRank}", "弹药专家",
                $"普通射击每发 {Num(specialChance)} 枚；魔术射击每发 {Num(ammoPerShotInside * specialChance)} 枚；当前加权期望 {Num(specialPerShot)} 枚/发",
                StatAffixContributionKind.Flat, specialPerShot, "每发特殊弹药"),
        };
        var revivalContribs = new List<StatAffixContribution>();
        if (values.HasRoyalArsenal)
        {
            revivalContribs.Add(Make(itemTitle, "复苏", "皇家军火库", "荣光游侠",
                $"华贵辅助 {snapshot.MagnificentSupportCount} 个：+50% 投射物速度/个（上限 150%）→ +{Num(values.RoyalArsenalProjectileSpeedPercent)}%；崇高辅助 {snapshot.NobleSupportCount} 个：额外 +10% 投射物伤害/个（上限 30%）→ +{Num(values.RoyalArsenalProjectileDamagePercent)}%",
                StatAffixContributionKind.Percent, values.RoyalArsenalProjectileDamagePercent, "皇家军火库"));
        }
        else
        {
            revivalContribs.Add(Make(itemTitle, "复苏", "—", "荣光游侠",
                "未装配专属追忆复苏词缀「皇家军火库」；可在追忆编辑弹窗选择",
                StatAffixContributionKind.Percent, 0, "皇家军火库"));
        }

        return new Dictionary<CalcAffixStatRow, StatAffixResult>
        {
            [CalcAffixStatRow.RangerFinalDps] = CreateRow(
                CalcAffixStatRow.RangerFinalDps, "枪1·最终秒伤", finalText, finalDps,
                "基础秒伤 × 特性倍率", $"基础秒伤 {baseText} × 总倍率 {multiplierText}（弹药增伤 {Num(baseAmmoFactor)} × 特殊弹药 {Num(specialCleaveFactor)} × 皇家军火库 {Num(royalDamageFactor)} × 有效射击 {Num(fireUptime)}）",
                finalContribs,
                "枪1最终秒伤 = 本体基础秒伤 × 消耗弹药额外伤害 × 特殊弹药额外伤害 × 追忆复苏「皇家军火库」额外伤害 × 有效射击覆盖率。"),
            [CalcAffixStatRow.RangerDamageMultiplier] = CreateRow(
                CalcAffixStatRow.RangerDamageMultiplier, "枪1·特性倍率", multiplierText, multiplier,
                "基础弹药 / 特殊弹药 / 皇家军火库 / 有效射击", $"弹药增伤 {Num(baseAmmoFactor)} × 特殊弹药 {Num(specialCleaveFactor)} × 皇家军火库 {Num(royalDamageFactor)} × 有效射击 {Num(fireUptime)} = {multiplierText}",
                multiplierContribs,
                "枪1总倍率 = 消耗弹药额外投射物伤害 ×（特殊弹药额外伤害 × 倾泻额外伤害）× 皇家军火库额外伤害 × 有效射击覆盖率；45 与 75 的特殊弹药额外伤害按不同特性独立叠乘，同一特性内每枚特殊弹药也独立叠乘。"),
            [CalcAffixStatRow.RangerSpecialAmmoChance] = CreateRow(
                CalcAffixStatRow.RangerSpecialAmmoChance, "特殊弹药装填几率", chanceText, specialChance * 100.0,
                "45 级 + 人造月亮 + 裂风扳机", "45 级 +30%；基础 Lv.5 人造月亮 +20%；裂风扳机按攻击 / 施法速度加成的 15~31% 折算；上限 100%",
                chanceContribs,
                "特殊弹药装填几率由 45 级弹药专家 +30%、基础 Lv.5 人造月亮 +20%、裂风扳机按攻击 / 施法速度加成折算；按每个弹药独立概率处理，超过 100% 封顶。"),
            [CalcAffixStatRow.RangerMagicShotUptime] = CreateRow(
                CalcAffixStatRow.RangerMagicShotUptime, "魔术射击覆盖率", magicUptimeText, magicUptime * 100.0,
                "45 级 50% 触发 / 8 秒间隔 / 4 秒持续", $"基础持续 4 秒（Lv.5 人造月亮 +20%）；消耗特殊弹药 50% 触发，间隔 8 秒；永不停歇每枚延长 {Num(values.EternalExtensionSeconds)} 秒；有效持续 {magicDurationText} 秒",
                magicContribs,
                "魔术射击期望覆盖率按 45 级消耗特殊弹药 50% 触发、8 秒间隔与 4 秒持续（Lv.5 人造月亮 +20%）计算；永不停歇每消耗一枚特殊弹药延长持续时间。覆盖率为期望模型，不模拟逐次触发时间轴。"),
            [CalcAffixStatRow.RangerReloadTime] = CreateRow(
                CalcAffixStatRow.RangerReloadTime, "装填时间", reloadText, reloadTime,
                "基础 0.6 秒", $"0.6 ÷（1 + 攻击 / 施法速度加成 {Num(speedBonusPercent)}% × 150%）；装填期间无法使用投射物技能，魔术射击期间装填立即完成",
                reloadContribs,
                "枪1基础装填时间 0.6 秒；对攻击速度或施法速度加成的最大值的 150% 作用于装填速度；装填过程中无法使用投射物技能、+45% 移动速度；弹匣容量 6 发；魔术射击期间装填立即完成。"),
            [CalcAffixStatRow.RangerFireUptime] = CreateRow(
                CalcAffixStatRow.RangerFireUptime, "有效射击覆盖率", fireUptimeText, fireUptime * 100.0,
                "含装填停顿与魔术射击", $"普通射击 {Num(fireFractionOutside * 100)}% × 非魔术射击时间 + 魔术射击 100%（装填立即完成）→ {Num(fireUptime * 100)}%",
                fireContribs,
                "有效射击覆盖率 =（1 − 魔术射击覆盖率）× 普通射击装填后的可射击比例 + 魔术射击覆盖率 × 100%；魔术射击期间装填立即完成，不产生装填停顿。"),
            [CalcAffixStatRow.RangerSpecialAmmoPerShot] = CreateRow(
                CalcAffixStatRow.RangerSpecialAmmoPerShot, "每发特殊弹药期望", specialPerShotText, specialPerShot,
                "普通 1 发 / 魔术射击 3 发或全部弹匣", $"普通射击 1 发/次 × {Num(specialChance)}；魔术射击 {Num(ammoPerShotInside)} 发/次 × {Num(specialChance)}；按射击次数加权",
                specialPerShotContribs,
                "普通射击每次消耗 1 枚弹药；魔术射击每次消耗 3 枚弹药，点选 60 级倾泻时消耗全部弹匣（6 枚）；每枚弹药独立按特殊弹药装填几率判定。"),
            [CalcAffixStatRow.RangerRevival] = CreateRow(
                CalcAffixStatRow.RangerRevival, "追忆复苏·皇家军火库", values.HasRoyalArsenal ? $"速 +{Num(values.RoyalArsenalProjectileSpeedPercent)}% / 伤 +{Num(values.RoyalArsenalProjectileDamagePercent)}%" : "—", values.HasRoyalArsenal ? values.RoyalArsenalProjectileDamagePercent : 0,
                "专属追忆复苏", "每激活一个华贵辅助 +50% 投射物速度（上限 150%）；每激活一个崇高辅助额外 +10% 投射物伤害（上限 30%）",
                revivalContribs,
                "统计全部技能栏已装配的华贵 / 崇高辅助；三个英雄追忆中最多一件装配且最多生效一条。"),
        };
    }

    private static StatAffixContribution Make(
        string itemTitle, string slot, string tierBadge, string affixName, string text,
        StatAffixContributionKind kind, double value, string label)
        => new("角色", itemTitle, "荣光游侠", slot, tierBadge, affixName, text, kind, value, 1, CustomLabel: label);

    private static StatAffixResult CreateRow(
        CalcAffixStatRow row, string name, string valueText, double resultValue, string baseLabel, string baseFormulaText,
        IReadOnlyList<StatAffixContribution> contributions, string formulaHint)
    {
        return new StatAffixResult(
            row, name, valueText, resultValue, resultValue, resultValue, 1.0,
            baseLabel, valueText, baseFormulaText,
            "英雄特性", formulaHint, string.Empty,
            "当前结果", string.Empty, string.Empty,
            name, baseFormulaText,
            formulaHint,
            "当前英雄特性未启用时该行不显示。",
            contributions);
    }

    private static string Num(double value)
    {
        if (Math.Abs(value) < 1e-9) return "0";
        return value.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
