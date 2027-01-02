using System.Globalization;
using TorchlightBuild.Core.Calculation;

namespace TorchlightBuild.Core.Heroes;

/// <summary>
/// 时空见证者·尤加「时空幻象」的 DPS 结算快照（纯值）。
/// 幻象每 1.5 秒使用一次玩家的核心技能，施法视为玩家自身施法；
/// 故幻象每次施放的伤害与玩家当前所选技能每次击中伤害 <c>hitDamageTotal</c> 相同，额外按
/// <see cref="IllusionDamageFactor"/> 缩放，并按 <see cref="IllusionCount"/> 个幻象的频率叠加到总 DPS。
/// </summary>
public sealed record SpacetimeIllusionResult(
    bool IsActive,
    int IllusionCount,
    double FrequencyPerSecond,
    bool UsePlayerFrequency,
    double PlayerFrequencyFactor,
    double IllusionDamageFactor,
    double SpellDamageExtraFactor,
    string Detail)
{
    public static SpacetimeIllusionResult Inactive { get; } = new(
        false, 0, 0, false, 1, 1, 1, string.Empty);

    /// <summary>幻象对总 DPS 的等效频率贡献（每次施放伤害按 <see cref="IllusionDamageFactor"/> 缩放）。</summary>
    public double EquivalentFrequency(double playerFrequency)
        => !IsActive ? 0 : IllusionCount * (UsePlayerFrequency ? playerFrequency : FrequencyPerSecond) * IllusionDamageFactor;
}

/// <summary>
/// 时空幻象（1300001 ~ 1300032）注入属性行的合成贡献与机制说明快照。
/// </summary>
public sealed record SpacetimeIllusionTraitEffects(
    string HeroId,
    IReadOnlyList<StatAffixContribution> CooldownRecoveryContributions,
    IReadOnlyList<StatAffixContribution> MoveSpeedContributions,
    IReadOnlyList<StatAffixContribution> GenericExtraDamageContributions,
    IReadOnlyList<StatAffixContribution> SummaryContributions);

/// <summary>
/// 时空见证者 尤加 · 时空幻象（<c>Spacetime_Illusion</c>，基础特性 <c>1300001</c>）规则量化：
/// <para>
/// 口径（2027-01-01）：
/// ①基础 1300001：幻象基础每 1.5 秒施放一次核心技能（视为玩家自身施法，按当前所选核心技能每次击中伤害结算）；
/// Lv2~5 额外 +5%/10%/15%/20% 法术伤害（仅法术技能生效）；Lv5 人造月亮「每次施法 +1.5% 冷却回复速度，持续 8 秒上限 10 层」按满 10 层 = +15% 冷却回复速度计入属性行。
/// ②45 级 1300011 咱俩真棒：施法频率 = (1 + 60% + floor((普通冷却回复% + 2 × 额外冷却回复%) ÷ 5) × 每 5% 对应的 5%/7%/9%/11%/13%)；
/// 额外冷却回复按「额外 2.5% ≡ 普通 5%」折算权重 ×2。
/// ③60 级 1300021 搞快点搞快点：施法速度加成（普通 + 额外净增益%）的 50%~70%（上限 300%）作为幻象额外伤害乘区。
/// ④60 级 1300022 去码头整点蓝条：封印 25% 最大魔力（仅说明），幻象不再受 1.5 秒施法频率限制（改用玩家核心技能每秒施法频率），
/// 且每 +4% 时空幻象施法频率额外 +1%/1.15%/1.3%/1.45%/1.6% 幻象伤害。
/// ⑤75 级 1300031 我成幻象了：无法释放核心技能（本体频率因子 0）、+1 幻象上限（共 2 个）、幻象伤害额外 -5%/-1%/+3%/+7%/+11%、-30% 移动速度。
/// ⑥75 级 1300032 我没蓝了：幻象施法消耗玩家魔力（仅说明），最近每次消耗魔力额外 +5%/6.3%/7.5%/8.8%/+10% 你和幻象伤害，满 10 次（+50%~100%）计入通用额外伤害。
/// ⑦两条专属追忆复苏（意念制导专家 500200800 / 第五宇宙速度 500200900）登记为机制说明（0 值）。
/// </para>
/// </summary>
public static class SpacetimeIllusionTraitCalculator
{
    public const string HeroId = "Spacetime_Illusion";
    public const string BaseTraitId = "1300001";
    public const string TeamworkId = "1300011";   // 咱俩真棒（45）
    public const string HurryId = "1300021";      // 搞快点搞快点（60）
    public const string ManaId = "1300022";       // 去码头整点蓝条（60）
    public const string BecameIllusionId = "1300031"; // 我成幻象了（75）
    public const string NoManaId = "1300032";     // 我没蓝了（75）
    public const string GuidedBurstRevivalId = "500200800";     // 意念制导专家
    public const string FifthCosmicSpeedRevivalId = "500200900"; // 第五宇宙速度

    public const double BaseCastIntervalSeconds = 1.5;
    public const double BaseCastRatePerSecond = 1.0 / BaseCastIntervalSeconds;
    public const double TeamworkBaseFrequencyBonusPercent = 60.0;
    public const double CooldownStepPercent = 5.0;
    public const double ExtraCooldownWeight = 2.0; // 额外 2.5% ≡ 普通 5%
    public const double HurryCastSpeedRatioCapPercent = 300.0;
    public const double ManaFrequencyStepPercent = 4.0;
    public const double ManaSealPercent = 25.0;
    public const double ArtificialMoonCooldownRecoveryPerCastPercent = 1.5;
    public const int ArtificialMoonMaxStacks = 10;
    public const double ArtificialMoonDurationSeconds = 8.0;
    public const double BecameMoveSpeedPenaltyPercent = -30.0;
    public const int NoManaMaxStacks = 10;

    private static readonly double[] BaseSpellDamageExtra = { 0, 5, 10, 15, 20 };
    private static readonly double[] TeamworkPerStep = { 5, 7, 9, 11, 13 };
    private static readonly double[] HurryCastSpeedRatio = { 50, 55, 60, 65, 70 };
    private static readonly double[] ManaDamagePerStep = { 1, 1.15, 1.3, 1.45, 1.6 };
    private static readonly double[] BecameIllusionDamageExtra = { -5, -1, 3, 7, 11 };
    private static readonly double[] NoManaDamagePerCast = { 5, 6.3, 7.5, 8.8, 10 };

    public static bool IsSpacetimeIllusion(HeroTraitSnapshot? snapshot)
        => snapshot is not null && string.Equals(snapshot.HeroId, HeroId, StringComparison.Ordinal);

    /// <summary>基础 Lv5 人造月亮按满 10 层折算的冷却回复速度百分点。</summary>
    public static double ArtificialMoonCooldownRecoveryPercentAt(int baseRank)
        => baseRank >= 5 ? ArtificialMoonCooldownRecoveryPerCastPercent * ArtificialMoonMaxStacks : 0;

    /// <summary>1300011 咱俩真棒按冷却回复速度折算的时空幻象施法频率额外百分点（不含基础 +60%）。</summary>
    public static double TeamworkFrequencyBonusFromCooldown(int rank, double normalCdrPercent, double extraCdrPercent)
    {
        if (rank <= 0) return 0;
        double weighted = Math.Max(0, normalCdrPercent) + ExtraCooldownWeight * Math.Max(0, extraCdrPercent);
        return Math.Floor(weighted / CooldownStepPercent) * ValueAt(TeamworkPerStep, rank);
    }

    /// <summary>计算时空幻象 DPS 结算快照；非时空幻象或未选基础特性返回 <c>null</c>。</summary>
    public static SpacetimeIllusionResult? Resolve(
        HeroTraitSnapshot? snapshot,
        double normalCdrPercent,
        double extraCdrPercent,
        double totalCastSpeedBonusPercent)
    {
        if (!IsSpacetimeIllusion(snapshot) || snapshot!.BaseTraitRank <= 0) return null;

        int baseRank = Math.Clamp(snapshot.BaseTraitRank, 1, 5);
        int teamworkRank = Math.Clamp(snapshot.RankOf(TeamworkId), 0, 5);
        int hurryRank = Math.Clamp(snapshot.RankOf(HurryId), 0, 5);
        int manaRank = Math.Clamp(snapshot.RankOf(ManaId), 0, 5);
        int becameRank = Math.Clamp(snapshot.RankOf(BecameIllusionId), 0, 5);
        int noManaRank = Math.Clamp(snapshot.RankOf(NoManaId), 0, 5);

        double teamworkFromCdr = TeamworkFrequencyBonusFromCooldown(teamworkRank, normalCdrPercent, extraCdrPercent);
        double castFrequencyBonusPercent = teamworkRank > 0
            ? TeamworkBaseFrequencyBonusPercent + teamworkFromCdr
            : 0;
        double frequency = BaseCastRatePerSecond * (1 + castFrequencyBonusPercent / 100.0);

        double illusionExtraPercent = 0;
        if (hurryRank > 0)
        {
            illusionExtraPercent += Math.Min(HurryCastSpeedRatioCapPercent,
                Math.Max(0, totalCastSpeedBonusPercent) * ValueAt(HurryCastSpeedRatio, hurryRank) / 100.0);
        }
        if (manaRank > 0)
        {
            illusionExtraPercent += Math.Floor(Math.Max(0, castFrequencyBonusPercent) / ManaFrequencyStepPercent)
                * ValueAt(ManaDamagePerStep, manaRank);
        }
        if (becameRank > 0)
        {
            illusionExtraPercent += ValueAt(BecameIllusionDamageExtra, becameRank);
        }

        int count = becameRank > 0 ? 2 : 1;
        double damageFactor = Math.Max(0, 1 + illusionExtraPercent / 100.0);
        double spellFactor = 1 + ValueAt(BaseSpellDamageExtra, baseRank) / 100.0;
        string detail = $"时空幻象 ×{count}，每幻象 {Format(frequency)} 次/秒"
            + (manaRank > 0 ? "（不再有施法频率限制，按核心技能每秒施法频率）" : string.Empty)
            + $"，幻象伤害 ×{Format(damageFactor)}"
            + (becameRank > 0 ? "，本体无法释放核心技能" : string.Empty);

        return new SpacetimeIllusionResult(
            true, count, frequency, manaRank > 0, becameRank > 0 ? 0 : 1,
            damageFactor, spellFactor, detail);
    }

    /// <summary>构建注入属性行的贡献与机制说明；非时空幻象或未选基础特性返回 <c>null</c>。</summary>
    public static SpacetimeIllusionTraitEffects? BuildEffects(HeroTraitSnapshot? snapshot)
    {
        if (!IsSpacetimeIllusion(snapshot) || snapshot!.BaseTraitRank <= 0) return null;

        int baseRank = Math.Clamp(snapshot.BaseTraitRank, 1, 5);
        int teamworkRank = snapshot.RankOf(TeamworkId);
        int hurryRank = snapshot.RankOf(HurryId);
        int manaRank = snapshot.RankOf(ManaId);
        int becameRank = snapshot.RankOf(BecameIllusionId);
        int noManaRank = snapshot.RankOf(NoManaId);
        string itemTitle = $"英雄特性 · {snapshot.HeroName} · {snapshot.TraitName}";
        string badge = snapshot.TraitName;
        var cooldown = new List<StatAffixContribution>();
        var moveSpeed = new List<StatAffixContribution>();
        var genericExtra = new List<StatAffixContribution>();
        var summary = new List<StatAffixContribution>();

        void Note(string slot, string tier, string name, string text, string label)
            => summary.Add(new StatAffixContribution("角色", itemTitle, badge, slot, tier, name, text,
                StatAffixContributionKind.Extra, 0, 1, label));

        void AddRow(List<StatAffixContribution> target, string slot, string tier, string name, string text,
            double value, string label)
        {
            target.Add(new StatAffixContribution("角色", itemTitle, badge, slot, tier, name, text,
                StatAffixContributionKind.Percent, value, 1, label));
        }

        double spellDamage = ValueAt(BaseSpellDamageExtra, baseRank);
        Note("基础", $"Lv.{baseRank}", "时空幻象",
            $"拥有时空幻象；每 {Format(BaseCastIntervalSeconds)} 秒使用一次核心技能（视为玩家自身施法；点击特性技能可召回）"
            + (spellDamage > 0 ? $"；额外 +{Format(spellDamage)}% 法术伤害（仅法术技能生效）" : string.Empty),
            "机制说明");

        double moonCdr = ArtificialMoonCooldownRecoveryPercentAt(baseRank);
        if (moonCdr > 0)
        {
            AddRow(cooldown, "基础 · 人造月亮", $"Lv.{baseRank}", "人造月亮",
                $"你和时空幻象每次施法 +{Format(ArtificialMoonCooldownRecoveryPerCastPercent)}% 冷却回复速度，持续 {Format(ArtificialMoonDurationSeconds)} 秒上限 {ArtificialMoonMaxStacks} 层 → 按满层 +{Format(moonCdr)}% 冷却回复速度",
                moonCdr, "人造月亮");
        }

        if (teamworkRank > 0)
        {
            Note("45 级", $"Lv.{teamworkRank}", "咱俩真棒",
                $"+{Format(TeamworkBaseFrequencyBonusPercent)}% 时空幻象施法频率；每有 +5% 冷却回复速度或额外 2.5% 冷却回复速度，+{Format(ValueAt(TeamworkPerStep, teamworkRank))}% 时空幻象施法频率（按「冷却回复速度」行折算，额外冷却权重 ×2）",
                "咱俩真棒");
        }

        if (hurryRank > 0)
        {
            Note("60 级", $"Lv.{hurryRank}", "搞快点搞快点",
                $"时空幻象不再有施法动作，只受施法频率限制；对于施法速度加成的 {Format(ValueAt(HurryCastSpeedRatio, hurryRank))}% 同样作用于时空幻象的额外伤害，上限 +{Format(HurryCastSpeedRatioCapPercent)}%（按「施法速度加成」+「额外施法速度加成」行折算）",
                "搞快点搞快点");
        }

        if (manaRank > 0)
        {
            Note("60 级", $"Lv.{manaRank}", "去码头整点蓝条",
                $"封印 {Format(ManaSealPercent)}% 最大魔力，时空幻象不再有施法频率限制（改用核心技能施法频率）；每有 +{Format(ManaFrequencyStepPercent)}% 时空幻象施法频率，额外 +{Format(ValueAt(ManaDamagePerStep, manaRank))}% 时空幻象伤害",
                "去码头整点蓝条");
        }

        if (becameRank > 0)
        {
            AddRow(moveSpeed, "75 级", $"Lv.{becameRank}", "我成幻象了",
                $"无法释放核心技能（本体核心技能频率按 0 计）；+1 时空幻象上限（共 2 个）；额外 {Signed(ValueAt(BecameIllusionDamageExtra, becameRank))}% 时空幻象伤害；{Format(BecameMoveSpeedPenaltyPercent)}% 移动速度",
                BecameMoveSpeedPenaltyPercent, "我成幻象了");
        }

        if (noManaRank > 0)
        {
            double perCast = ValueAt(NoManaDamagePerCast, noManaRank);
            double total = perCast * NoManaMaxStacks;
            var c = new StatAffixContribution("角色", itemTitle, badge, "75 级", $"Lv.{noManaRank}", "我没蓝了",
                $"最近时空幻象每次消耗魔力，额外 +{Format(perCast)}% 你和时空幻象伤害 × {NoManaMaxStacks} 次 = 额外 +{Format(total)}% 伤害（幻象施法消耗玩家魔力仅说明）",
                StatAffixContributionKind.Extra, total, 1, "我没蓝了");
            genericExtra.Add(c);
        }

        if (string.Equals(snapshot.SelectedRevivalAffixId, GuidedBurstRevivalId, StringComparison.Ordinal))
        {
            Note("追忆复苏", "复苏词缀", "意念制导专家",
                "时空幻象消耗法术迸发时，也会尝试为尤加消耗法术迸发；额外 -20% 法术迸发击中伤害（幻象不单独模拟法术迸发，仅说明）",
                "追忆复苏");
        }

        if (string.Equals(snapshot.SelectedRevivalAffixId, FifthCosmicSpeedRevivalId, StringComparison.Ordinal))
        {
            Note("追忆复苏", "复苏词缀", "第五宇宙速度",
                "额外 -99% 法术迸发充能速度；使用技能时 100% 几率立即获得 2 层法术迸发充能（间隔 0.03 秒）；额外 -20% 法术迸发击中伤害（无独立技能时间轴，仅说明）",
                "追忆复苏");
        }

        return new SpacetimeIllusionTraitEffects(snapshot.HeroId, cooldown, moveSpeed, genericExtra, summary);
    }

    private static double ValueAt(double[] table, int rank)
        => table[Math.Clamp(rank, 1, table.Length) - 1];

    private static string Format(double value)
        => value.ToString(value % 1 == 0 ? "0" : "0.##", CultureInfo.InvariantCulture);

    private static string Signed(double value)
        => value >= 0 ? "+" + Format(value) : "-" + Format(Math.Abs(value));
}
