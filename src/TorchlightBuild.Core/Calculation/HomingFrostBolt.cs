using TorchlightBuild.Core.Heroes;

namespace TorchlightBuild.Core.Calculation;

/// <summary>发条核心战斗条件。覆盖率和召还命中率均为 0 到 1 的比例，留空时采用稳态估计。</summary>
public sealed record FrostBoltConditions(
    bool VaultEquipped = false, bool SelvesEquipped = false,
    double? VaultUptime = null, double? SelvesUptime = null,
    double? ReturnHitChance = null, int? Stored = null,
    double VaultRecovery = 0, double SelvesRecovery = 0,
    double VaultDuration = 0, double SelvesDuration = 0,
    int SentryCapDelta = 0);

public sealed record FrostBoltResult(int Stored, double ClockBonus, double FrostBonus,
    double VaultUptime, double SelvesUptime, int Returns, double ReturnFactor,
    double Outgoing, double Returning)
{
    public double Factor => Outgoing + Returning;
    public string Detail => $"追迹冰矢 · 未发射 {Stored} 支，发条核心 +{ClockBonus:0.##}%，" +
        $"天穹 {VaultUptime:P1}，诸我 {SelvesUptime:P1}，冰结效果 +{FrostBonus:0.##}%，" +
        $"最多召还 {Returns} 次，单次 ×{ReturnFactor:0.###}，往程 ×{Outgoing:0.###} + 召还 ×{Returning:0.###}（稳态估算）";
}

/// <summary>仅处理追迹冰矢。基础点伤、纠缠数量、暴击期望、霰弹及冰结承伤由公共计算链各结算一次。</summary>
public static class HomingFrostBolt
{
    public const string Id = "Homing_Frost_Bolt";
    public const string HeroId = "The_Ultimate_One";
    public const string Barb = "Homing_Frost_Bolt_Frost_Barb_Magnificent";
    public const string Vault = "Stasis_Vault";
    public const string Selves = "Selves_of_All_Realms";

    public static bool HasClock(HeroTraitSnapshot? hero, string? id, int row, bool passive)
        => id == Id && row == 0 && !passive && hero is { HeroId: HomingFrostBolt.HeroId, BaseTraitRank: > 0 };

    public static int Count(double bonus) => 1 + (int)Math.Clamp(Math.Floor(bonus / 2), 0, 2);

    public static FrostBoltResult Calculate(HeroTraitSnapshot? clock, FrostBoltConditions conditions,
        double casts, double baseCasts, double projectiles, double hits, int copies,
        double critChance, double recovery, double duration, double pierce, double bounce, bool barb)
    {
        int Rank(string id) => Math.Clamp(clock?.RankOf(id) ?? 0, 0, 5);
        int level = Math.Clamp(clock?.BaseTraitRank ?? 0, 0, 5);
        int vaultRank = Rank("1320011");
        bool sky = level > 0 && vaultRank > 0 && conditions.VaultEquipped;
        bool selves = level > 0 && Rank("1320013") > 0 && conditions.SelvesEquipped;
        int chase = sky ? Rank("1320021") : 0;
        recovery += 7 * Math.Max(0, Rank("1320012") - 1);
        duration += 7 * Math.Max(0, Rank("1320013") - 1);
        double bonus = level == 0 ? 0 : Math.Clamp(Math.Max(recovery, duration) * (.8 + .2 * level), 0, 33 + 3 * level);
        // 基础 Lv.5 人造月亮：每拥有 +1 哨卫数量上限，额外 +20% 发条核心伤害（不受上限限制）。
        if (level >= 5 && conditions.SentryCapDelta > 0)
        {
            bonus += UltimateOneTraitCalculator.SentryToClockDamagePerPoint * conditions.SentryCapDelta;
        }
        double speed = chase > 0 ? .5 : 1;
        int timeScaleRank = Rank("1320024");
        int noHandsRank = Rank("1320025");
        // 暴击回冷最多每 0.2 秒一次。两个技能的局部辅助分别结算。
        double advance = .1 * Math.Min(5, casts * speed * copies * hits * critChance);
        double Coverage(double seconds, double cd, double dur, double? manual, bool selvesTimeScale = false)
        {
            if (manual is double m) return Math.Clamp(m, 0, 1);
            if (selvesTimeScale)
            {
                // 1320024：对冷却回复速度的加成改为延长诸我之我冷却时间；持续时间延长以 200% 作用于诸我之我持续时间。
                double cooldownFactor = 1.0 / Math.Max(0.05, 1 + (recovery + cd) / 100.0);
                double durFactor = Math.Max(0, 1 + 2 * (duration + dur) / 100.0);
                return Math.Clamp(seconds / 16 * durFactor * (cooldownFactor + advance), 0, 1);
            }
            return Math.Clamp(manual ?? (seconds / 16 * Math.Max(0, 1 + (duration + dur) / 100)
                * Math.Max(0, 1 + (recovery + cd) / 100 + advance)), 0, 1);
        }
        double vault = sky ? Coverage(8, conditions.VaultRecovery, conditions.VaultDuration, conditions.VaultUptime) : 0;
        bool selvesTimeScale = selves && timeScaleRank > 0;
        double self = selves ? Coverage(7, conditions.SelvesRecovery, conditions.SelvesDuration, conditions.SelvesUptime, selvesTimeScale) : 0;
        double forward = 1 - vault + speed * vault;
        double rate = casts * forward;
        double charge = 1 + .55 * (rate / (baseCasts > 0 ? baseCasts : 1.54) - 1);
        int stored = Math.Clamp(conditions.Stored ?? (int)Math.Floor(projectiles * copies * rate / charge), 0, 60);
        int stacks = Math.Min(6, stored);
        double common = (1 + bonus / 100) * (1 + .04 * stacks);
        // 1320025：诸我之我持续期间及结束后 4 秒内，额外 +7%~27% 发条核心伤害（按诸我之我覆盖率折算）。
        if (selves && noHandsRank > 0)
        {
            double noHandsPct = UltimateOneTraitCalculator.NoHandsClockDamageAt(noHandsRank);
            common *= 1 + noHandsPct * self / 100.0;
        }
        // 1320024：诸我之我每拥有 +2% 冷却回复速度，其效果 +5%~8%（上限 +100%~160%）。
        double selvesEffectFactor = 1.0;
        if (selves && timeScaleRank > 0)
        {
            double effectPct = UltimateOneTraitCalculator.TimeScaleEffectPercentAt(timeScaleRank, recovery);
            selvesEffectFactor = 1 + effectPct / 100.0;
        }
        int returns = !sky ? 0 : chase == 0 ? 1 : 1 + (int)Math.Clamp(bounce, 0, 2);
        double hit = Math.Clamp(conditions.ReturnHitChance ?? (chase > 0 ? 1d : 0d), 0, 1);
        if (barb && stored >= 6) pierce += 2;
        double returnFactor = (1 + .07 * Math.Max(0, vaultRank - 1))
            * (chase > 0 ? 1 + Math.Clamp(pierce, 0, 4) * (30 + 3 * chase) / 100 : 1);
        return new(stored, bonus, 36 * stacks * self * selvesEffectFactor, vault, self, returns, returnFactor,
            common * forward, common * speed * vault * returns * hit * returnFactor);
    }
}
