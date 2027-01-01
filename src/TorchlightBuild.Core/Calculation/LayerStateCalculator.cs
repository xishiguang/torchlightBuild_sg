namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 配置项「入定 / 王权 / 樊笼」三个新状态（2027-01-01 需求）的勾选与层数快照。
/// <para>
/// 口径（用户确认）：
/// <list type="bullet">
///   <item>入定：每层「连续攻击伤害递增 +10%」（与「连续攻击伤害递增」词缀同池相加），每层额外 -5% 受到伤害（加算：1 − 0.05 × 层数），上限 5 层，持续 10 秒。</item>
///   <item>王权：每层额外 +1% 引导技能伤害（加算：1 + 0.01 × 层数，仅所选技能带「引导」标签时生效），每层额外 -1% 受到伤害（1 − 0.01 × 层数），上限 10 层，持续 4 秒。</item>
///   <item>樊笼：每层「叠乘」—— 额外 +14% 冰冷伤害（×1.14^层数，叠乘），额外 -7% 受到的持续伤害（×0.93^层数，叠乘），上限 4 层，持续 5 秒。</item>
/// </list>
/// 三个状态默认勾选并位于层数上限（满层）。
/// </para>
/// </summary>
public sealed record LayerStateSnapshot(
    bool MeditationEnabled = true,
    int MeditationStacks = LayerStateSnapshot.MeditationCap,
    bool SovereigntyEnabled = true,
    int SovereigntyStacks = LayerStateSnapshot.SovereigntyCap,
    bool CageEnabled = true,
    int CageStacks = LayerStateSnapshot.CageCap)
{
    /// <summary>入定层数上限。</summary>
    public const int MeditationCap = 5;

    /// <summary>王权层数上限。</summary>
    public const int SovereigntyCap = 10;

    /// <summary>樊笼层数上限。</summary>
    public const int CageCap = 4;

    /// <summary>入定每层：连续攻击伤害递增%（加到连续攻击递增池）。</summary>
    public const double MeditationMultistrikeIncrementPerStackPercent = 10.0;

    /// <summary>入定每层：额外 -% 受到伤害（加算）。</summary>
    public const double MeditationTakenReductionPerStackPercent = 5.0;

    /// <summary>王权每层：额外 +% 引导技能伤害（加算）。</summary>
    public const double SovereigntyChannelDamagePerStackPercent = 1.0;

    /// <summary>王权每层：额外 -% 受到伤害（加算）。</summary>
    public const double SovereigntyTakenReductionPerStackPercent = 1.0;

    /// <summary>樊笼每层：额外 +% 冰冷伤害（每层独立乘区，叠乘）。</summary>
    public const double CageColdDamagePerStackPercent = 14.0;

    /// <summary>樊笼每层：额外 -% 受到的持续伤害（每层独立乘区，叠乘）。</summary>
    public const double CageDotTakenReductionPerStackPercent = 7.0;

    /// <summary>默认快照：三个状态均启用且满层。</summary>
    public static LayerStateSnapshot Default { get; } = new();

    /// <summary>全部关闭（中性快照）。</summary>
    public static LayerStateSnapshot None { get; } = new(false, 0, false, 0, false, 0);

    /// <summary>入定有效层数（0 ~ 上限）。</summary>
    public int MeditationEffectiveStacks => MeditationEnabled ? Math.Clamp(MeditationStacks, 0, MeditationCap) : 0;

    /// <summary>王权有效层数（0 ~ 上限）。</summary>
    public int SovereigntyEffectiveStacks => SovereigntyEnabled ? Math.Clamp(SovereigntyStacks, 0, SovereigntyCap) : 0;

    /// <summary>樊笼有效层数（0 ~ 上限）。</summary>
    public int CageEffectiveStacks => CageEnabled ? Math.Clamp(CageStacks, 0, CageCap) : 0;

    /// <summary>入定：连续攻击伤害递增百分点（10% × 层数）。</summary>
    public double MeditationMultistrikeIncrementPercent
        => MeditationMultistrikeIncrementPerStackPercent * MeditationEffectiveStacks;

    /// <summary>入定：受到伤害乘区（1 − 5% × 层数）。</summary>
    public double MeditationTakenFactor
        => Math.Max(0, 1 - MeditationTakenReductionPerStackPercent / 100.0 * MeditationEffectiveStacks);

    /// <summary>王权：受到伤害乘区（1 − 1% × 层数）。</summary>
    public double SovereigntyTakenFactor
        => Math.Max(0, 1 - SovereigntyTakenReductionPerStackPercent / 100.0 * SovereigntyEffectiveStacks);

    /// <summary>王权：引导技能额外伤害乘区（1 + 1% × 层数；非引导技能为 1）。</summary>
    public double SovereigntyChannelDamageFactor(bool isChanneledSkill)
        => isChanneledSkill
            ? 1 + SovereigntyChannelDamagePerStackPercent / 100.0 * SovereigntyEffectiveStacks
            : 1.0;

    /// <summary>樊笼：冰冷伤害额外乘区（叠乘：1.14 ^ 层数）。</summary>
    public double CageColdExtraFactor
        => Math.Pow(1 + CageColdDamagePerStackPercent / 100.0, CageEffectiveStacks);

    /// <summary>樊笼：受到的持续伤害乘区（叠乘：0.93 ^ 层数）。</summary>
    public double CageDotTakenFactor
        => Math.Pow(1 - CageDotTakenReductionPerStackPercent / 100.0, CageEffectiveStacks);

    /// <summary>所选技能是否为引导技能（带「引导」标签）。</summary>
    public static bool IsChanneledSkill(Skills.Skill? skill) => skill?.HasTag("引导") == true;
}
