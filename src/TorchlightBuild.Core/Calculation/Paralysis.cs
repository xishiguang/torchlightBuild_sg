namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 配置项「怪物被麻痹」+「麻痹层数」与词缀「麻痹效果」驱动的麻痹增伤快照。
/// <para>
/// 口径（2026-12-27 用户口径）：
/// 麻痹通常由闪电伤害击中引发，使敌人受到的闪电伤害额外增加；
/// 每层麻痹使敌人受到的闪电伤害额外 +5%（基础效果），实际每层 = 5% × 实际麻痹效果（基础 100% + 词缀「麻痹效果」折算）；
/// 公式：额外闪电承伤 = 5% × 实际麻痹效果 ÷ 100 × 层数（层数上限 10），为独立额外乘区，仅作用于闪电元素。
/// </para>
/// <para>
/// 静态计算按配置快照取当前层数，不模拟「闪电击中概率施加」「单次击中造成最大护盾与生命之和 10% 伤害补 1 层」「默认 2 秒逐层独立计时」等战斗时间轴过程。
/// </para>
/// </summary>
public sealed record ParalysisSnapshot(
    bool IsActive,
    int Stacks,
    double EffectPercent,
    double PerStackPercent,
    double ExtraDamagePercent,
    double Factor)
{
    public static ParalysisSnapshot Build(bool isActive, int stacks, double effectPercent)
    {
        int s = isActive ? Math.Clamp(stacks, 0, GameConstants.MaxParalysisStacks) : 0;
        double effect = Math.Max(0, effectPercent);
        double perStack = GameConstants.ParalysisExtraLightningDamagePercentPerStack * (effect / 100.0);
        double extraPercent = perStack * s;
        return new ParalysisSnapshot(isActive && s > 0, s, effect, perStack, extraPercent, 1 + extraPercent / 100.0);
    }
}
