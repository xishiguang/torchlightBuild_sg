using System.Globalization;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Calculation;

/// <summary>枪2·至暗掠影的最终伤害、装填循环与防御状态结果。</summary>
public sealed record LethalFlashCalculationResult
{
    public bool IsActive { get; init; }

    public bool IsProjectileSkill { get; init; }

    public double BaseDps { get; init; }

    public double FinalDps { get; init; }

    public double DamageMultiplier { get; init; } = 1;

    public double MagazineCapacity { get; init; } = LethalFlashTraitCalculator.MagazineCapacity;

    public double AttackSpeed { get; init; }

    public double ProjectileSpeedPercent { get; init; }

    public double ReloadSpeedPercent { get; init; }

    public double ReloadTimeSeconds { get; init; }

    public int ReloadCount { get; init; } = LethalFlashTraitCalculator.ReloadBaseCount;

    public double FireUptimePercent { get; init; }

    public double BaseAmmoDamagePercent { get; init; }

    public double BaseAmmoFactor { get; init; } = 1;

    public double ShadowMagazineAmmoFactor { get; init; } = 1;

    public double OuroborosFactor { get; init; } = 1;

    public double DesperateCloseDamagePercent { get; init; }

    public bool DesperateCloseApplies { get; init; }

    public double SilentBounceDamagePercent { get; init; }

    public double BornOfShadowProjectileDamagePercent { get; init; }

    public double HiddenNightProjectileDamagePercent { get; init; }

    public double ScatteringExtraDamagePercent { get; init; }

    public int BaseProjectileCountBonus { get; init; }

    public int ScatteringExtraProjectileCount { get; init; }

    public double DeflectionStacks { get; init; }

    public double FortitudeStacks { get; init; }

    public bool HasDeflection { get; init; }

    public bool HasHiddenNight { get; init; }

    public double DeflectionDamageReductionPercent { get; init; }

    public double FortitudeDamageReductionPercent { get; init; }

    public double BornOfShadowNoDeflectionDamageReductionPercent { get; init; }

    public double TotalDefenseDamageReductionPercent { get; init; }

    public int DeflectionMaxStacks { get; init; } = GameConstants.DeflectionBaseMaxStacks;

    public IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> Rows { get; init; }
        = new Dictionary<CalcAffixStatRow, StatAffixResult>();

    public static LethalFlashCalculationResult Inactive { get; } = new();
}

/// <summary>
/// 枪2·至暗掠影计算器：输出自动装填循环、投射物速度换算、特性倍率与偏斜 / 强硬防御结果。
/// 特殊弹药、辅助效果与手动装填不在此展开；按用户确认，装填完全按自动循环计算。
/// </summary>
public static class LethalFlashCalculator
{
    public static LethalFlashCalculationResult Calculate(
        HeroTraitSnapshot snapshot,
        DpsResult? bodyDps,
        Skill? selectedSkill,
        BuildAffixList affixList)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(affixList);
        LethalFlashValues values = LethalFlashTraitCalculator.Evaluate(snapshot);
        if (!values.IsActive)
        {
            return LethalFlashCalculationResult.Inactive;
        }

        double baseDps = bodyDps is { HasSkill: true } ? Math.Max(0, bodyDps.TotalDps) : 0;
        if (!LethalFlashTraitCalculator.IsProjectileSkill(selectedSkill))
        {
            return new LethalFlashCalculationResult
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
        double projectileSpeedPercent = AffixStatCalculator.CalculateProjectileSpeedPercent(affixList);
        double reloadSpeedPercent = values.HasShadowMagazine
            ? projectileSpeedPercent * values.ShadowMagazineReloadSpeedPerProjectileSpeedPercent
            : 0;
        double reloadSpeedFactor = Math.Max(0.05, 1.0 + reloadSpeedPercent / 100.0);
        double reloadTime = LethalFlashTraitCalculator.ReloadBaseSeconds / reloadSpeedFactor;
        int reloadCount = LethalFlashTraitCalculator.ReloadBaseCount;
        if (values.HasShadowMagazine && values.ShadowMagazineReloadCountPer70 > 0)
        {
            reloadCount += Math.Max(0, (int)Math.Floor(Math.Max(0, projectileSpeedPercent) / 70.0));
        }

        // 自动装填循环：若攻击间隔 >= 装填时间，装填可跟上；否则弹匣打空后按“装填 + 该批弹药射击”循环。
        double fireUptime = 0;
        if (attackSpeed > 1e-9)
        {
            fireUptime = attackSpeed * reloadTime <= 1.0 + 1e-9
                ? 1.0
                : reloadCount / (reloadCount + reloadTime * attackSpeed);
        }

        double baseAmmoFactor = 1.0 + values.BaseAmmoDamagePercent / 100.0;
        double shadowAmmoFactor = 1.0 + values.ShadowMagazineAmmoDamagePercent / 100.0;
        double ouroborosFactor = values.HasOuroboros
            ? 2.0 * (1.0 - values.OuroborosDamagePenaltyPercent / 100.0)
            : 1.0;

        bool desperateApplies = values.HasDesperateClose
            && LethalFlashTraitCalculator.IsRangedAttackHorizontalProjectile(selectedSkill);
        double desperateFactor = desperateApplies ? 1.0 + values.DesperateCloseDamagePercent / 100.0 : 1.0;
        double silentFactor = values.HasSilentBounce ? 1.0 + values.SilentBounceDamagePercent / 100.0 : 1.0;
        double bornFactor = values.HasBornOfShadow && values.HasDeflection
            ? 1.0 + values.BornOfShadowDeflectionDamagePercent / 100.0
            : 1.0;
        double hiddenFactor = values.HasHiddenNight && values.HasDeflection
            ? 1.0 + values.HiddenNightProjectileDamagePercent / 100.0
            : 1.0;
        double scatteringFactor = 1.0 + values.ScatteringExtraDamagePercent / 100.0;

        double bornNoDeflectionReduction = values.HasBornOfShadow && !values.HasDeflection
            ? values.BornOfShadowNoDeflectionDamageReductionPercent
            : 0;
        double defenseFactor = (1.0 - values.DeflectionDamageReductionPercent / 100.0)
            * (1.0 - values.FortitudeDamageReductionPercent / 100.0)
            * (1.0 - bornNoDeflectionReduction / 100.0);
        double totalDefenseReduction = (1.0 - defenseFactor) * 100.0;

        double multiplier = baseAmmoFactor * shadowAmmoFactor * ouroborosFactor * desperateFactor
            * silentFactor * bornFactor * hiddenFactor * scatteringFactor * fireUptime;
        double finalDps = baseDps * multiplier;

        string itemTitle = $"英雄特性 · {snapshot.HeroName} · {snapshot.TraitName}";
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> rows = BuildRows(
            values, snapshot, itemTitle, baseDps, finalDps, multiplier,
            attackSpeed, projectileSpeedPercent, reloadSpeedPercent, reloadTime, reloadCount, fireUptime,
            baseAmmoFactor, shadowAmmoFactor, ouroborosFactor,
            desperateApplies, desperateFactor, silentFactor, bornFactor, hiddenFactor, scatteringFactor,
            bornNoDeflectionReduction, totalDefenseReduction);

        return new LethalFlashCalculationResult
        {
            IsActive = true,
            IsProjectileSkill = true,
            BaseDps = baseDps,
            FinalDps = finalDps,
            DamageMultiplier = multiplier,
            MagazineCapacity = values.MagazineCapacity,
            AttackSpeed = attackSpeed,
            ProjectileSpeedPercent = projectileSpeedPercent,
            ReloadSpeedPercent = reloadSpeedPercent,
            ReloadTimeSeconds = reloadTime,
            ReloadCount = reloadCount,
            FireUptimePercent = fireUptime * 100.0,
            BaseAmmoDamagePercent = values.BaseAmmoDamagePercent,
            BaseAmmoFactor = baseAmmoFactor,
            ShadowMagazineAmmoFactor = shadowAmmoFactor,
            OuroborosFactor = ouroborosFactor,
            DesperateCloseDamagePercent = desperateApplies ? values.DesperateCloseDamagePercent : 0,
            DesperateCloseApplies = desperateApplies,
            SilentBounceDamagePercent = values.SilentBounceDamagePercent,
            BornOfShadowProjectileDamagePercent = values.HasBornOfShadow && values.HasDeflection
                ? values.BornOfShadowDeflectionDamagePercent : 0,
            HiddenNightProjectileDamagePercent = values.HasHiddenNight && values.HasDeflection
                ? values.HiddenNightProjectileDamagePercent : 0,
            ScatteringExtraDamagePercent = values.ScatteringExtraDamagePercent,
            BaseProjectileCountBonus = values.BaseProjectileCountBonus,
            ScatteringExtraProjectileCount = values.ScatteringExtraProjectileCount,
            DeflectionStacks = values.DeflectionStacks,
            FortitudeStacks = values.FortitudeStacks,
            HasDeflection = values.HasDeflection,
            HasHiddenNight = values.HasHiddenNight,
            DeflectionDamageReductionPercent = values.DeflectionDamageReductionPercent,
            FortitudeDamageReductionPercent = values.FortitudeDamageReductionPercent,
            BornOfShadowNoDeflectionDamageReductionPercent = bornNoDeflectionReduction,
            TotalDefenseDamageReductionPercent = totalDefenseReduction,
            DeflectionMaxStacks = values.DeflectionMaxStacks,
            Rows = rows,
        };
    }

    private static IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> BuildRows(
        LethalFlashValues values,
        HeroTraitSnapshot snapshot,
        string itemTitle,
        double baseDps,
        double finalDps,
        double multiplier,
        double attackSpeed,
        double projectileSpeedPercent,
        double reloadSpeedPercent,
        double reloadTime,
        int reloadCount,
        double fireUptime,
        double baseAmmoFactor,
        double shadowAmmoFactor,
        double ouroborosFactor,
        bool desperateApplies,
        double desperateFactor,
        double silentFactor,
        double bornFactor,
        double hiddenFactor,
        double scatteringFactor,
        double bornNoDeflectionReduction,
        double totalDefenseReduction)
    {
        string ranger = snapshot.TraitName;
        string baseText = DpsCalculator.FormatDps(baseDps);
        string finalText = DpsCalculator.FormatDps(finalDps);
        string multiplierText = "×" + Num(multiplier);
        string reloadTimeText = Num(reloadTime) + " 秒";
        string reloadCountText = reloadCount + " 发";
        string fireUptimeText = Num(fireUptime * 100.0) + "%";
        string projectileSpeedText = Signed(projectileSpeedPercent) + "%";
        string defenseText = values.HasDeflection
            ? $"偏斜 {values.DeflectionStacks:0.##} 层 / 强硬 {values.FortitudeStacks:0.##} 层"
            : values.FortitudeStacks > 0
                ? $"偏斜 0 层 / 强硬 {values.FortitudeStacks:0.##} 层"
                : "无偏斜 / 无强硬";
        string revivalText = values.HasHiddenNight
            ? $"偏斜上限 +2（当前上限 {values.DeflectionMaxStacks}） / 触及偏斜时额外 +{Num(values.HiddenNightProjectileDamagePercent)}% 投射物伤害"
            : "未选择专属复苏词缀";

        var finalContribs = new List<StatAffixContribution>
        {
            Make(itemTitle, "基础", $"Lv.{values.BaseTraitRank}", ranger,
                $"基础秒伤 {baseText} × 弹药增伤 {Num(baseAmmoFactor)} × 掠影弹匣 {Num(shadowAmmoFactor)} × 衔尾恶蛇 {Num(ouroborosFactor)} × 绝境迫近 {Num(desperateFactor)} × 掷地无声 {Num(silentFactor)} × 向影而生 {Num(bornFactor)} × 潜入夜色 {Num(hiddenFactor)} × 散射 {Num(scatteringFactor)} × 有效射击 {Num(fireUptime)}",
                StatAffixContributionKind.Flat, finalDps, "枪2最终秒伤"),
        };
        var multiplierContribs = new List<StatAffixContribution>
        {
            Make(itemTitle, "基础", $"Lv.{values.BaseTraitRank}", "至暗掠影",
                $"消耗弹药时额外 +{Num(values.BaseAmmoDamagePercent)}% 伤害（×{Num(baseAmmoFactor)}）；+2 投射物数量",
                StatAffixContributionKind.Percent, values.BaseAmmoDamagePercent, "基础弹药增伤"),
            Make(itemTitle, "45 级", $"Lv.{Math.Max(values.OuroborosRank, values.DesperateCloseRank)}",
                values.HasOuroboros ? "衔尾恶蛇" : "绝境迫近",
                values.HasOuroboros
                    ? $"投射物返回再飞 {Num(values.OuroborosReturnDistancePercent)}% 距离，单体来回 2 次命中；每次额外 -{Num(values.OuroborosDamagePenaltyPercent)}% 投射物伤害 → ×{Num(ouroborosFactor)}"
                    : values.HasDesperateClose
                        ? $"射程 -70%；远程攻击直射投射物额外 +{Num(values.DesperateCloseDamagePercent)}% 伤害（当前技能{(desperateApplies ? "适用" : "不适用")}）；释放投射物技能获得 1 层强硬"
                        : "未点选 45 级特性",
                StatAffixContributionKind.Percent,
                values.HasOuroboros ? values.OuroborosDamagePenaltyPercent : (desperateApplies ? values.DesperateCloseDamagePercent : 0),
                values.HasOuroboros ? "衔尾恶蛇" : "绝境迫近"),
            Make(itemTitle, "60 级", $"Lv.{values.ShadowMagazineRank}", "掠影弹匣",
                values.HasShadowMagazine
                    ? $"每 1% 投射物速度 +{Num(values.ShadowMagazineReloadSpeedPerProjectileSpeedPercent)}% 装填速度；每 70% +1 装填数量；消耗弹药额外 +{Num(values.ShadowMagazineAmmoDamagePercent)}% 伤害"
                    : "未点选 60 级特性",
                StatAffixContributionKind.Percent, values.ShadowMagazineAmmoDamagePercent, "掠影弹匣"),
            Make(itemTitle, "75 级", $"Lv.{Math.Max(values.SilentBounceRank, values.BornOfShadowRank)}",
                values.HasSilentBounce ? "掷地无声" : "向影而生",
                values.HasSilentBounce
                    ? $"投射物可向地面弹射（不能再次命中已击中敌人）+{values.SilentBounceExtraBounceCount} 弹射次数；额外 +{Num(values.SilentBounceDamagePercent)}% 投射物伤害"
                    : values.HasBornOfShadow
                        ? $"拥有偏斜时额外 +{Num(values.BornOfShadowDeflectionDamagePercent)}% 投射物伤害（当前{(values.HasDeflection ? "有" : "无")}偏斜）；没有偏斜时额外 -{Num(values.BornOfShadowNoDeflectionDamageReductionPercent)}% 受到的伤害"
                        : "未点选 75 级特性",
                StatAffixContributionKind.Percent,
                values.HasSilentBounce ? values.SilentBounceDamagePercent : (values.HasDeflection ? values.BornOfShadowDeflectionDamagePercent : 0),
                values.HasSilentBounce ? "掷地无声" : "向影而生"),
        };
        if (values.HasArtificialMoon)
        {
            multiplierContribs.Add(Make(itemTitle, "基础", $"Lv.{values.BaseTraitRank}", "人造月亮 · 散射",
                $"核心技能被 1 级散射辅助：+{values.ScatteringExtraProjectileCount} 投射物数量、额外 +{Num(values.ScatteringExtraDamagePercent)}% 伤害",
                StatAffixContributionKind.Percent, values.ScatteringExtraDamagePercent, "人造月亮散射"));
        }

        var reloadContribs = new List<StatAffixContribution>
        {
            Make(itemTitle, "基础", $"Lv.{values.BaseTraitRank}", "至暗掠影",
                $"基础装填 0.6 秒 / 每次 2 发；当前装填时间 {Num(reloadTime)} 秒、每次 {reloadCount} 发（投射物速度 {Signed(projectileSpeedPercent)}% × 掠影弹匣系数 {Num(values.ShadowMagazineReloadSpeedPerProjectileSpeedPercent)}% = +{Num(reloadSpeedPercent)}% 装填速度）",
                StatAffixContributionKind.Flat, reloadTime, "装填时间"),
        };
        var reloadCountContribs = new List<StatAffixContribution>
        {
            Make(itemTitle, "基础", $"Lv.{values.BaseTraitRank}", "至暗掠影",
                $"基础每次装填 2 发；掠影弹匣每 70% 投射物速度 +1 发 → 当前 {reloadCount} 发",
                StatAffixContributionKind.Flat, reloadCount, "装填数量"),
        };
        var fireContribs = new List<StatAffixContribution>
        {
            Make(itemTitle, "基础", $"Lv.{values.BaseTraitRank}", "至暗掠影",
                $"自动装填循环：攻速 {Num(attackSpeed)} 次/秒；装填 {Num(reloadTime)} 秒 / {reloadCount} 发；若攻击间隔 ≥ 装填时间则有效射击 100%，否则按 装填数量 ÷（装填数量 + 装填时间 × 攻速）折算",
                StatAffixContributionKind.Percent, fireUptime * 100.0, "自动装填循环"),
        };
        var projectileSpeedContribs = new List<StatAffixContribution>
        {
            Make(itemTitle, "词汇列表", "—", "投射物速度",
                $"词缀列表投射物速度净增益 {Signed(projectileSpeedPercent)}%（含普通与额外乘区）",
                StatAffixContributionKind.Percent, projectileSpeedPercent, "投射物速度"),
        };
        var defenseContribs = new List<StatAffixContribution>();
        if (values.HasDeflection)
        {
            defenseContribs.Add(Make(itemTitle, "配置项", "角色状态", "偏斜",
                $"当前偏斜 {values.DeflectionStacks} 层 × 每层 -{Num(GameConstants.DeflectionDamageReductionPerStackPercent)}% 击中伤害 = -{Num(values.DeflectionDamageReductionPercent)}%；受击消耗全部层数",
                StatAffixContributionKind.Reduction, values.DeflectionDamageReductionPercent, "偏斜减伤"));
        }

        if (values.FortitudeStacks > 0)
        {
            defenseContribs.Add(Make(itemTitle, "配置项", "角色状态", "强硬",
                $"当前强硬 {values.FortitudeStacks} 层 × 每层 -{Num(GameConstants.FortitudeDamageReductionPerStackPercent)}% 击中伤害（持续 10 秒）= -{Num(values.FortitudeDamageReductionPercent)}%",
                StatAffixContributionKind.Reduction, values.FortitudeDamageReductionPercent, "强硬减伤"));
        }

        if (bornNoDeflectionReduction > 0)
        {
            defenseContribs.Add(Make(itemTitle, "75 级", $"Lv.{values.BornOfShadowRank}", "向影而生",
                $"没有偏斜时，额外 -{Num(bornNoDeflectionReduction)}% 受到的伤害",
                StatAffixContributionKind.Reduction, bornNoDeflectionReduction, "向影而生减伤"));
        }

        if (defenseContribs.Count == 0)
        {
            defenseContribs.Add(Make(itemTitle, "配置项", "角色状态", "防御",
                "当前没有偏斜 / 强硬，且未触发向影而生无偏斜减伤",
                StatAffixContributionKind.Reduction, 0, "防御状态"));
        }

        var revivalContribs = new List<StatAffixContribution>
        {
            Make(itemTitle, "复苏", "潜入夜色", ranger,
                values.HasHiddenNight
                    ? $"偏斜上限 +2（当前上限 {values.DeflectionMaxStacks}）；受击时不再消耗偏斜，但偏斜只持续 3 秒；拥有偏斜时额外 +{Num(values.HiddenNightProjectileDamagePercent)}% 投射物伤害（当前{(values.HasDeflection ? "有" : "无")}偏斜）"
                    : "未装配专属追忆复苏词缀「潜入夜色」；可在追忆编辑弹窗选择",
                StatAffixContributionKind.Percent, values.HasHiddenNight ? values.HiddenNightProjectileDamagePercent : 0, "潜入夜色"),
        };

        return new Dictionary<CalcAffixStatRow, StatAffixResult>
        {
            [CalcAffixStatRow.LethalFlashFinalDps] = CreateRow(
                CalcAffixStatRow.LethalFlashFinalDps, "枪2·最终秒伤", finalText, finalDps,
                "基础秒伤 × 特性倍率", $"基础秒伤 {baseText} × 总倍率 {multiplierText}",
                finalContribs,
                "枪2最终秒伤 = 本体基础秒伤 × 弹药与各特性额外伤害 × 有效射击覆盖率；单体按衔尾恶蛇来回各 1 次命中。"),
            [CalcAffixStatRow.LethalFlashDamageMultiplier] = CreateRow(
                CalcAffixStatRow.LethalFlashDamageMultiplier, "枪2·特性倍率", multiplierText, multiplier,
                "基础弹药 / 45 / 60 / 75 / 人造月亮", $"各特性额外伤害 × 有效射击覆盖 = {multiplierText}",
                multiplierContribs,
                "枪2总倍率 = 消耗弹药额外伤害 × 掠影弹匣额外伤害 × 衔尾恶蛇（2 次命中 × 惩罚）或绝境迫近 × 掷地无声或向影而生 × 潜入夜色 × 人造月亮散射 × 有效射击覆盖率。"),
            [CalcAffixStatRow.LethalFlashReloadTime] = CreateRow(
                CalcAffixStatRow.LethalFlashReloadTime, "装填时间", reloadTimeText, reloadTime,
                "0.6 秒 / 2 发", $"0.6 ÷（1 + 装填速度 +{Num(reloadSpeedPercent)}%）；当前每次装填 {reloadCount} 发；自动装填，射击会打断装填",
                reloadContribs,
                "枪2基础自动装填 0.6 秒、每次 2 发；掠影弹匣按投射物速度提高装填速度并增加每次装填数量。"),
            [CalcAffixStatRow.LethalFlashReloadCount] = CreateRow(
                CalcAffixStatRow.LethalFlashReloadCount, "每次装填数量", reloadCountText, reloadCount,
                "基础 2 发", $"2 + 掠影弹匣每 70% 投射物速度 +1 发；当前投射物速度 {Signed(projectileSpeedPercent)}% → {reloadCount} 发",
                reloadCountContribs,
                "每次装填数量 = 2 + floor(投射物速度净增益 ÷ 70)（需点选 60 级掠影弹匣）。"),
            [CalcAffixStatRow.LethalFlashFireUptime] = CreateRow(
                CalcAffixStatRow.LethalFlashFireUptime, "有效射击覆盖率", fireUptimeText, fireUptime * 100.0,
                "自动装填循环", $"攻速 {Num(attackSpeed)} 次/秒；装填 {Num(reloadTime)} 秒 / {reloadCount} 发；攻击间隔不足以完成装填时按 装填数量 ÷（装填数量 + 装填时间 × 攻速）折算",
                fireContribs,
                "若攻击间隔 ≥ 装填时间，装填可在射击间隙完成，有效射击 100%；否则弹匣打空后按“装填时间 + 该批弹药射击时间”循环。始终自动装填，射击会打断装填。"),
            [CalcAffixStatRow.LethalFlashProjectileSpeed] = CreateRow(
                CalcAffixStatRow.LethalFlashProjectileSpeed, "投射物速度", projectileSpeedText, projectileSpeedPercent,
                "词缀列表净增益", $"普通与额外投射物速度词缀折算为 {Signed(projectileSpeedPercent)}%；供掠影弹匣换算装填速度 / 装填数量",
                projectileSpeedContribs,
                "投射物速度净增益 = (100 + 普通提高%) × Π(1 + 额外提高%) − 100；仅作为掠影弹匣换算输入，不新增通用词缀行。"),
            [CalcAffixStatRow.LethalFlashDefense] = CreateRow(
                CalcAffixStatRow.LethalFlashDefense, "偏斜·强硬防御", defenseText, totalDefenseReduction,
                "配置项 · 角色状态", $"偏斜 -{Num(values.DeflectionDamageReductionPercent)}% / 强硬 -{Num(values.FortitudeDamageReductionPercent)}% / 向影而生无偏斜 -{Num(bornNoDeflectionReduction)}% → 合计额外减伤 {Num(totalDefenseReduction)}%",
                defenseContribs,
                "偏斜每层使受到的击中伤害额外降低 6%（上限 10 层，受击消耗全部）；强硬每层额外降低 5%、持续 10 秒（基础上限 3 层）；向影而生在无偏斜时额外 -X% 受到的伤害。"),
            [CalcAffixStatRow.LethalFlashRevival] = CreateRow(
                CalcAffixStatRow.LethalFlashRevival, "追忆复苏·潜入夜色", values.HasHiddenNight ? "已装配" : "—",
                values.HasHiddenNight ? values.HiddenNightProjectileDamagePercent : 0,
                "专属追忆复苏", "偏斜上限 +2；受击时不再消耗偏斜，但偏斜只持续 3 秒；拥有偏斜时额外 +20% 投射物伤害",
                revivalContribs,
                "统计当前偏斜层数是否 >0；未模拟 3 秒持续时间与受击不消耗的逐次时间轴。"),
        };
    }

    private static StatAffixContribution Make(
        string itemTitle, string slot, string tierBadge, string affixName, string text,
        StatAffixContributionKind kind, double value, string label)
        => new("角色", itemTitle, "至暗掠影", slot, tierBadge, affixName, text, kind, value, 1, CustomLabel: label);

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

    private static string Signed(double value)
        => (value >= 0 ? "+" : string.Empty) + Num(value);
}
