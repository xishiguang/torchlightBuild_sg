using System.Globalization;
using TorchlightBuild.Core.Calculation;

namespace TorchlightBuild.Core.Heroes;

/// <summary>
/// 猫眼·艾瑞卡两系特性（电光猫影 <c>Lightning_Shadow</c> / 寻仇之刺 <c>Vendettas_Sting</c>）效果快照。
/// </summary>
public sealed record EricaTraitEffects(
    string HeroId,
    bool IsLightningShadow,
    bool IsVendettasSting,
    int ExtraParalysisStacks,
    int WildSparkRank,
    double WildParalysisPerMoveSpeedPercent,
    double WildParalysisCapPercent,
    double RelentlessEffectMultiplier,
    IReadOnlyList<StatAffixContribution> ParalysisEffectContributions,
    IReadOnlyList<StatAffixContribution> MoveSpeedContributions,
    IReadOnlyList<StatAffixContribution> GenericExtraDamageContributions,
    IReadOnlyList<StatAffixContribution> AttackDamageContributions,
    IReadOnlyList<StatAffixContribution> AttackSpeedContributions,
    IReadOnlyList<StatAffixContribution> AttackCritChanceContributions,
    IReadOnlyList<StatAffixContribution> SummaryContributions);

/// <summary>
/// 猫眼·艾瑞卡（电光猫影 / 寻仇之刺）特性数值与规则引擎：纯 Core 实现，不依赖 UI。
/// <para>
/// 口径（2027-01-01）：
/// ①电光猫影：电光层数按满层常驻 = 基础 3 + 710011 电光闪闪上限增量（3~7 层）；猫猫灵影每层电光施加 1 层麻痹，
/// 对单敌人额外麻痹层数 = 电光层数（710032 蓄电方程按持续触发叠满 10 层），直接加入 <see cref="ParalysisSnapshot"/>；
/// 麻痹效果百分比（基础 +18%~68%、710012 +20%~40%、710032 满 10 层 × 3%~5%）进入「麻痹效果」行；
/// 710021 野性电光按「移动速度」行最终总加成 × 0.4%（上限 80%~120%）在属性行结算后注入「麻痹效果」行；
/// 710031 猫驰电掣按 10 层满层折算（+20% 移速、额外 +10%~30% 伤害、猫猫灵影范围仅说明）。
/// ②寻仇之刺：以「寻仇触发核心近战攻击技能」作为常驻输出口径；基础额外 +5%~25% 攻击伤害（Lv.5 人造月亮再 +10%），
/// 受「凌厉效果倍率」缩放（720022 +99%、720032 每灵动祝福 +40% 最多 6~10 层）；
/// 720011 双刃齐下按配置项「双持武器」额外 +10%~30% 攻击伤害；720021 袖手悠游按「角色状态·迅捷」加寻仇攻击速度；
/// 720022 疾影潜踪按「无尽寻仇 + 劲敌」常驻额外 +30%~90% 伤害；720031 猫不可忍按双持武器同类型 / 不同类型分支结算；
/// 720032 命悬一线近身额外受伤、寻仇冷却 / 幻影重复触发等无对应计算行的机制登记为说明（0 值）。
/// </para>
/// </summary>
public static class EricaTraitCalculator
{
    public const string LightningShadowHeroId = "Lightning_Shadow";
    public const string VendettasStingHeroId = "Vendettas_Sting";

    // 电光猫影（710001 ~ 710032）
    public const string LightningBaseId = "710001";
    public const string SparkleId = "710011";           // 电光闪闪
    public const string PlatingId = "710012";           // 电镀狸纹
    public const string WildSparkId = "710021";         // 野性电光
    public const string SprintId = "710031";            // 猫驰电掣
    public const string ChargeEquationId = "710032";    // 蓄电方程
    public const string CatTailChargeRevivalId = "500203200"; // 猫尾充电中

    public const int BaseLightningStackCap = 3;
    public const double ArtificialMoonMoveSpeedPercent = 15.0;
    public const double WildSparkRatioPerMoveSpeedPercent = 0.4;
    public const int SprintMaxStacks = 10;
    public const double SprintMoveSpeedPerStackPercent = 2.0;
    public const int ChargeEquationMaxParalysisStacks = 10;

    private static readonly double[] BaseParalysisEffect = { 18, 30, 43, 55, 68 };
    private static readonly double[] SparkleStackCapBonus = { 2, 2, 3, 3, 4 };
    private static readonly double[] SparkleMoveSpeedPerStack = { 3, 5, 5, 7, 7 };
    private static readonly double[] PlatingParalysisEffect = { 20, 25, 30, 35, 40 };
    private static readonly double[] WildSparkCap = { 80, 90, 100, 110, 120 };
    private static readonly double[] SprintExtraDamagePerStack = { 1, 1.5, 2, 2.5, 3 };
    private static readonly double[] SprintRangePerStack = { 3, 4, 5, 6, 7 };
    private static readonly double[] ChargeEquationEffectPerStack = { 3, 3.5, 4, 4.5, 5 };

    // 寻仇之刺（720001 ~ 720032）
    public const string VendettaBaseId = "720001";
    public const string TwinBladeId = "720011";         // 双刃齐下
    public const string LeisureId = "720021";           // 袖手悠游
    public const string ShadowTraceId = "720022";       // 疾影潜踪
    public const string CatFuryId = "720031";           // 猫不可忍
    public const string BrinkId = "720032";             // 命悬一线
    public const string VengefulPhantomRevivalId = "500203300"; // 复仇夜凶灵

    public const double VendettaArtificialMoonAttackDamagePercent = 10.0;
    public const double VendettaArtificialMoonRangePercent = 20.0;
    public const double ShadowTraceRelentlessEffectPercent = 99.0;
    public const double ShadowTraceRelentlessDurationPercent = 333.0;
    public const double CatFurySameWeaponCritValue = 150.0;
    public const double CatFuryDifferentWeaponCritAttackDamagePercent = 20.0;
    public const double CatFuryOverflowCritStepPercent = 0.6;
    public const double BrinkRelentlessPerAgilityPercent = 40.0;
    public const double BrinkCloseDamageTakenPercent = 5.0;
    public const double VengefulPhantomDamageBonusPercent = 30.0;
    public const int VengefulPhantomEveryNCasts = 3;

    private static readonly double[] VendettaBaseAttackDamage = { 5, 10, 15, 20, 25 };
    private static readonly double[] TwinBladeAttackDamage = { 10, 15, 20, 25, 30 };
    private static readonly double[] LeisureAttackSpeed = { 0, 5, 10, 15, 20 };
    private static readonly double[] ShadowTraceEnemyExtraDamage = { 30, 45, 60, 75, 90 };
    private static readonly double[] CatFuryCritStep = { 5, 4, 3, 2.5, 2 };
    private static readonly double[] BrinkAgilityCap = { 6, 7, 8, 9, 10 };

    public static bool IsLightningShadow(HeroTraitSnapshot? snapshot)
        => snapshot is not null && string.Equals(snapshot.HeroId, LightningShadowHeroId, StringComparison.Ordinal);

    public static bool IsVendettasSting(HeroTraitSnapshot? snapshot)
        => snapshot is not null && string.Equals(snapshot.HeroId, VendettasStingHeroId, StringComparison.Ordinal);

    /// <summary>710011 电光闪闪提供的电光层数上限增量（0 ~ 4）。</summary>
    public static int SparkleStackCapBonusAt(int rank)
        => rank <= 0 ? 0 : (int)Math.Round(ValueAt(SparkleStackCapBonus, rank), MidpointRounding.AwayFromZero);

    /// <summary>猫猫灵影对单敌人施加的额外麻痹层数（满层电光口径；710032 蓄电方程按持续触发叠满 10 层）。</summary>
    public static int ExtraParalysisStacksAt(HeroTraitSnapshot? snapshot)
    {
        if (!IsLightningShadow(snapshot) || snapshot!.BaseTraitRank <= 0) return 0;
        int stacks = BaseLightningStackCap + SparkleStackCapBonusAt(snapshot.RankOf(SparkleId));
        if (snapshot.RankOf(ChargeEquationId) > 0)
        {
            stacks = Math.Max(stacks, ChargeEquationMaxParalysisStacks);
        }
        return Math.Min(GameConstants.MaxParalysisStacks, stacks);
    }

    /// <summary>710021 野性电光按移动速度行最终总加成折算的麻痹效果百分点。</summary>
    public static double WildSparkParalysisBonusAt(int rank, double totalMoveSpeedBonusPercent)
    {
        if (rank <= 0) return 0;
        return Math.Min(ValueAt(WildSparkCap, rank), Math.Max(0, totalMoveSpeedBonusPercent) * WildSparkRatioPerMoveSpeedPercent);
    }

    /// <summary>凌厉效果倍率（720022 +99%，720032 每灵动祝福 +40% 最多 6~10 层）。</summary>
    public static double RelentlessEffectMultiplierAt(HeroTraitSnapshot snapshot, BlessingSnapshot? blessings)
    {
        double factor = 1.0;
        if (snapshot.RankOf(ShadowTraceId) > 0) factor += ShadowTraceRelentlessEffectPercent / 100.0;
        int brinkRank = snapshot.RankOf(BrinkId);
        if (brinkRank > 0)
        {
            int agility = blessings is { IsAgilityEnabled: true } ? Math.Max(0, blessings.AgilityStacks) : 0;
            factor += BrinkRelentlessPerAgilityPercent / 100.0 * Math.Min(ValueAt(BrinkAgilityCap, brinkRank), agility);
        }
        return factor;
    }

    /// <summary>构建艾瑞卡两系特性效果；非艾瑞卡或未选基础特性返回 <c>null</c>。</summary>
    public static EricaTraitEffects? BuildEffects(HeroTraitSnapshot? snapshot, BlessingSnapshot? blessings = null)
    {
        if (snapshot is null || snapshot.BaseTraitRank <= 0) return null;
        bool lightning = IsLightningShadow(snapshot);
        bool vendetta = IsVendettasSting(snapshot);
        if (!lightning && !vendetta) return null;

        int baseRank = Math.Clamp(snapshot.BaseTraitRank, 1, 5);
        string itemTitle = $"英雄特性 · {snapshot.HeroName} · {snapshot.TraitName}";
        string badge = snapshot.TraitName;
        var paralysisEffect = new List<StatAffixContribution>();
        var moveSpeed = new List<StatAffixContribution>();
        var genericExtra = new List<StatAffixContribution>();
        var attackDamage = new List<StatAffixContribution>();
        var attackSpeed = new List<StatAffixContribution>();
        var attackCrit = new List<StatAffixContribution>();
        var summary = new List<StatAffixContribution>();

        void Note(string slot, string tier, string name, string text, string label)
            => summary.Add(new StatAffixContribution("角色", itemTitle, badge, slot, tier, name, text,
                StatAffixContributionKind.Extra, 0, 1, label));

        void AddRow(List<StatAffixContribution> target, string slot, string tier, string name, string text,
            StatAffixContributionKind kind, double value, string label)
        {
            target.Add(new StatAffixContribution("角色", itemTitle, badge, slot, tier, name, text, kind, value, 1, label));
        }

        if (lightning)
        {
            int sparkleRank = snapshot.RankOf(SparkleId);
            int platingRank = snapshot.RankOf(PlatingId);
            int wildRank = snapshot.RankOf(WildSparkId);
            int sprintRank = snapshot.RankOf(SprintId);
            int chargeRank = snapshot.RankOf(ChargeEquationId);
            int lightningStacks = BaseLightningStackCap + SparkleStackCapBonusAt(sparkleRank);
            int extraStacks = ExtraParalysisStacksAt(snapshot);

            Note("基础", $"Lv.{baseRank}", "电光猫影",
                $"电光层数上限 {(baseRank > 0 ? BaseLightningStackCap : 0)} + 电光闪闪（满层 {lightningStacks} 层）；每有 1 层电光猫猫灵影对范围内最多 3 个敌人施加 {Format(lightningStacks)} 层麻痹（冷却 0.4 秒，对单敌人仅触发一次，持续 10 秒受技能效果持续时间影响）",
                "机制说明");

            double baseEffect = ValueAt(BaseParalysisEffect, baseRank);
            if (baseEffect > 0)
            {
                AddRow(paralysisEffect, "基础", $"Lv.{baseRank}", "电光猫影",
                    $"额外 +{Format(baseEffect)}% 麻痹效果", StatAffixContributionKind.Percent, baseEffect, "电光猫影");
            }

            if (baseRank >= 5)
            {
                AddRow(moveSpeed, "基础 · 人造月亮", $"Lv.{baseRank}", "人造月亮",
                    "如果最近施加过麻痹，+15% 移动速度（猫猫灵影持续施加麻痹，按常驻计）",
                    StatAffixContributionKind.Percent, ArtificialMoonMoveSpeedPercent, "人造月亮");
            }

            if (sparkleRank > 0)
            {
                double perStack = ValueAt(SparkleMoveSpeedPerStack, sparkleRank);
                double speed = lightningStacks * perStack;
                AddRow(moveSpeed, "45 级", $"Lv.{sparkleRank}", "电光闪闪",
                    $"+{Format(SparkleStackCapBonusAt(sparkleRank))} 电光层数上限（满层 {lightningStacks} 层）；每层电光 +{Format(perStack)}% 移动速度 = +{Format(speed)}%",
                    StatAffixContributionKind.Percent, speed, "电光闪闪");
            }

            if (platingRank > 0)
            {
                double effect = ValueAt(PlatingParalysisEffect, platingRank);
                AddRow(paralysisEffect, "45 级", $"Lv.{platingRank}", "电镀狸纹",
                    $"额外 +{Format(effect)}% 麻痹效果；猫猫灵影施加的麻痹持续时间翻倍（持续时间仅说明）",
                    StatAffixContributionKind.Percent, effect, "电镀狸纹");
            }

            double wildRatio = wildRank > 0 ? WildSparkRatioPerMoveSpeedPercent : 0;
            double wildCap = wildRank > 0 ? ValueAt(WildSparkCap, wildRank) : 0;
            if (wildRank > 0)
            {
                Note("60 级", $"Lv.{wildRank}", "野性电光",
                    $"每有 +1% 移动速度，额外 0.4% 麻痹效果，上限 +{Format(wildCap)}%（按「移动速度」行最终总加成折算注入麻痹效果行）",
                    "野性电光");
            }

            if (sprintRank > 0)
            {
                double extraDamage = SprintMaxStacks * ValueAt(SprintExtraDamagePerStack, sprintRank);
                double range = SprintMaxStacks * ValueAt(SprintRangePerStack, sprintRank);
                AddRow(moveSpeed, "75 级", $"Lv.{sprintRank}", "猫驰电掣",
                    $"每对敌人施加 4 层麻痹 +2% 移动速度 × {SprintMaxStacks} 层满层 = +{Format(SprintMaxStacks * SprintMoveSpeedPerStackPercent)}%",
                    StatAffixContributionKind.Percent, SprintMaxStacks * SprintMoveSpeedPerStackPercent, "猫驰电掣");
                AddRow(genericExtra, "75 级", $"Lv.{sprintRank}", "猫驰电掣",
                    $"额外 +{Format(ValueAt(SprintExtraDamagePerStack, sprintRank))}% 伤害 × {SprintMaxStacks} 层满层 = 额外 +{Format(extraDamage)}% 伤害",
                    StatAffixContributionKind.Extra, extraDamage, "猫驰电掣");
                Note("75 级", $"Lv.{sprintRank}", "猫驰电掣 · 范围",
                    $"+{Format(ValueAt(SprintRangePerStack, sprintRank))}% 猫猫灵影范围 × {SprintMaxStacks} 层 = +{Format(range)}%（猫猫灵影非所选主技能，仅说明）",
                    "机制说明");
            }

            if (chargeRank > 0)
            {
                double effect = ChargeEquationMaxParalysisStacks * ValueAt(ChargeEquationEffectPerStack, chargeRank);
                AddRow(paralysisEffect, "75 级", $"Lv.{chargeRank}", "蓄电方程",
                    $"猫猫灵影施加麻痹时，敌人每有 1 层麻痹额外 +{Format(ValueAt(ChargeEquationEffectPerStack, chargeRank))}% 麻痹效果 × {ChargeEquationMaxParalysisStacks} 层 = +{Format(effect)}%",
                    StatAffixContributionKind.Percent, effect, "蓄电方程");
                Note("75 级", $"Lv.{chargeRank}", "蓄电方程 · 机制",
                    "猫猫灵影转而在对敌人施加麻痹时触发，对每个敌人有 1 秒冷却；麻痹层数按持续触发叠满 10 层折算",
                    "机制说明");
            }

            if (string.Equals(snapshot.SelectedRevivalAffixId, CatTailChargeRevivalId, StringComparison.Ordinal))
            {
                Note("追忆复苏", "复苏词缀", "猫尾充电中",
                    "猫猫灵影现在可以暴击；猫猫灵影暴击时，在 10 秒内施加的麻痹效果额外提高 50%（猫猫灵影非主技能，暴击率无独立配置，仅说明）",
                    "追忆复苏");
            }

            return new EricaTraitEffects(
                snapshot.HeroId, true, false, extraStacks, wildRank, wildRatio, wildCap, 1.0,
                paralysisEffect, moveSpeed, genericExtra, attackDamage, attackSpeed, attackCrit, summary);
        }

        // 寻仇之刺
        int twinRank = snapshot.RankOf(TwinBladeId);
        int leisureRank = snapshot.RankOf(LeisureId);
        int shadowRank = snapshot.RankOf(ShadowTraceId);
        int furyRank = snapshot.RankOf(CatFuryId);
        int brinkRank = snapshot.RankOf(BrinkId);
        double relentlessFactor = RelentlessEffectMultiplierAt(snapshot, blessings);

        Note("基础", $"Lv.{baseRank}", "寻仇之刺",
            "释放寻仇后获得凌厉；对技能范围加成的 100% 同样作用于寻仇（上限 200%）；第三个技能槽位替换为寻仇；以「被寻仇触发的核心近战攻击技能」作为常驻输出口径",
            "机制说明");

        double baseAttackDamage = ValueAt(VendettaBaseAttackDamage, baseRank);
        if (baseRank >= 5) baseAttackDamage += VendettaArtificialMoonAttackDamagePercent;
        baseAttackDamage *= relentlessFactor;
        if (baseAttackDamage > 0)
        {
            AddRow(attackDamage, "基础", $"Lv.{baseRank}", "寻仇之刺",
                $"被寻仇触发的技能额外 +{Format(ValueAt(VendettaBaseAttackDamage, baseRank))}% 攻击伤害"
                + (baseRank >= 5 ? $" + 人造月亮 +{Format(VendettaArtificialMoonAttackDamagePercent)}%" : "")
                + (Math.Abs(relentlessFactor - 1) > 1e-9 ? $" × 凌厉效果倍率 {Format(relentlessFactor)}" : "")
                + $" = 额外 +{Format(baseAttackDamage)}% 攻击伤害",
                StatAffixContributionKind.Extra, baseAttackDamage, "寻仇之刺");
        }

        if (baseRank >= 5)
        {
            Note("基础 · 人造月亮", $"Lv.{baseRank}", "人造月亮",
                $"+{Format(VendettaArtificialMoonRangePercent)}% 寻仇技能范围（寻仇非所选主技能，仅说明）",
                "人造月亮");
        }

        if (twinRank > 0)
        {
            if (snapshot.IsDualWielding)
            {
                double twinDamage = ValueAt(TwinBladeAttackDamage, twinRank);
                AddRow(attackDamage, "45 级", $"Lv.{twinRank}", "双刃齐下",
                    $"双持时不再提供攻击速度额外加成，额外 +{Format(twinDamage)}% 攻击伤害",
                    StatAffixContributionKind.Extra, twinDamage, "双刃齐下");
            }
            Note("45 级", $"Lv.{twinRank}", "双刃齐下 · 机制",
                "双持时不再提供攻击格挡率加成，将 50% 的生命返还和护盾返还转换为持续回复（格挡 / 返还仅说明）",
                "机制说明");
        }

        if (leisureRank > 0)
        {
            double speed = ValueAt(LeisureAttackSpeed, leisureRank);
            if (snapshot.HasSwift && speed > 0)
            {
                AddRow(attackSpeed, "60 级", $"Lv.{leisureRank}", "袖手悠游",
                    $"拥有迅捷时寻仇无冷却时间，寻仇额外 +{Format(speed)}% 攻击速度",
                    StatAffixContributionKind.Extra, speed, "袖手悠游");
            }
            Note("60 级", $"Lv.{leisureRank}", "袖手悠游 · 机制",
                "凌厉持续期间，手动使用的核心技能额外 -80% 伤害；核心技能无法被触媒辅助（手动核心技能惩罚仅说明，计算按寻仇触发口径）",
                "机制说明");
        }

        if (shadowRank > 0)
        {
            double enemyDamage = ValueAt(ShadowTraceEnemyExtraDamage, shadowRank);
            AddRow(genericExtra, "60 级", $"Lv.{shadowRank}", "疾影潜踪",
                $"无尽寻仇持续期间，对劲敌，寻仇触发的技能额外 +{Format(enemyDamage)}% 伤害（按无尽寻仇 + 劲敌常驻计）",
                StatAffixContributionKind.Extra, enemyDamage, "疾影潜踪");
            Note("60 级", $"Lv.{shadowRank}", "疾影潜踪 · 凌厉",
                $"额外 +{Format(ShadowTraceRelentlessDurationPercent)}% 凌厉持续时间和 +{Format(ShadowTraceRelentlessEffectPercent)}% 凌厉效果（效果倍率已作用于基础攻击伤害）；将寻仇替换为无尽寻仇",
                "机制说明");
        }

        if (furyRank > 0)
        {
            if (snapshot.IsDualWielding && snapshot.IsDualWieldSameType)
            {
                AddRow(attackCrit, "75 级", $"Lv.{furyRank}", "猫不可忍",
                    $"双持相同类型武器时，+{Format(CatFurySameWeaponCritValue)} 攻击暴击值",
                    StatAffixContributionKind.Flat, CatFurySameWeaponCritValue, "猫不可忍");
            }
            if (snapshot.IsDualWielding && !snapshot.IsDualWieldSameType)
            {
                AddRow(attackDamage, "75 级", $"Lv.{furyRank}", "猫不可忍",
                    $"双持不同类型武器时，暴击额外 +{Format(CatFuryDifferentWeaponCritAttackDamagePercent)}% 攻击伤害（按暴击常驻计）",
                    StatAffixContributionKind.Extra, CatFuryDifferentWeaponCritAttackDamagePercent, "猫不可忍");
            }
            double step = ValueAt(CatFuryCritStep, furyRank);
            Note("75 级", $"Lv.{furyRank}", "猫不可忍 · 触发",
                $"每 {Format(step)}% 有效暴击率，寻仇有 1% 概率额外触发 1 次核心近战攻击技能；每 {Format(CatFuryOverflowCritStepPercent)}% 溢出暴击率，寻仇有 1% 概率使其触发的技能额外 +100% 攻击伤害（触发 / 溢出暴击机制，仅说明）",
                "机制说明");
        }

        if (brinkRank > 0)
        {
            int agility = blessings is { IsAgilityEnabled: true } ? Math.Max(0, blessings.AgilityStacks) : 0;
            int effective = Math.Min((int)Math.Round(ValueAt(BrinkAgilityCap, brinkRank), MidpointRounding.AwayFromZero), agility);
            Note("75 级", $"Lv.{brinkRank}", "命悬一线",
                $"每有 1 层灵动祝福 +{Format(BrinkRelentlessPerAgilityPercent)}% 凌厉效果，上限 {Format(ValueAt(BrinkAgilityCap, brinkRank))} 层（当前 {effective} 层 → +{Format(effective * BrinkRelentlessPerAgilityPercent)}%，已计入凌厉效果倍率 {Format(relentlessFactor)}）；凌厉期间 5 米内距离敌人越近受到伤害越高，至多 2 米处额外 +{Format(BrinkCloseDamageTakenPercent)}% 受到的伤害（距离无配置项，仅说明）",
                "命悬一线");
        }

        if (string.Equals(snapshot.SelectedRevivalAffixId, VengefulPhantomRevivalId, StringComparison.Ordinal))
        {
            Note("追忆复苏", "复苏词缀", "复仇夜凶灵",
                $"每释放 {VengefulPhantomEveryNCasts} 次寻仇生成一个幻影额外释放一次寻仇，额外 +{Format(VengefulPhantomDamageBonusPercent)}% 生成幻影的伤害（幻影伤害与寻仇释放频率无独立计算行，仅说明）",
                "追忆复苏");
        }

        return new EricaTraitEffects(
            snapshot.HeroId, false, true, 0, 0, 0, 0, relentlessFactor,
            paralysisEffect, moveSpeed, genericExtra, attackDamage, attackSpeed, attackCrit, summary);
    }

    private static double ValueAt(double[] table, int rank)
        => table[Math.Clamp(rank, 1, table.Length) - 1];

    private static string Format(double value)
        => value.ToString(value % 1 == 0 ? "0" : "0.##", CultureInfo.InvariantCulture);
}
