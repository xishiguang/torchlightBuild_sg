namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 配置项「自身祝福」不可变快照：每种祝福只有勾选读取后才生效当前层数并覆盖对应层数条件词缀；
/// 未勾选时不注入该祝福基础效果，也不改写该祝福相关的条件词缀（保持默认汇总口径）。
/// </summary>
public sealed record BlessingSnapshot(
    bool IsFocusEnabled,
    int FocusStacks,
    bool IsTenacityEnabled,
    int TenacityStacks,
    bool IsAgilityEnabled,
    int AgilityStacks)
{
    public bool AutoFocusStacks { get; init; } = true;

    public static BlessingSnapshot Capture(BuildState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return new BlessingSnapshot(
            state.IsFocusBlessingEnabled, state.FocusBlessingStacks,
            state.IsTenacityBlessingEnabled, state.TenacityBlessingStacks,
            state.IsAgilityBlessingEnabled, state.AgilityBlessingStacks) { AutoFocusStacks = state.AutoFocusStacks };
    }

    public bool HasAnyEnabled => IsFocusEnabled || IsTenacityEnabled || IsAgilityEnabled;

    /// <summary>坚韧祝福 N 层对「受到的伤害」的叠乘承伤系数：0.96^N（未启用或 0 层为 1）。</summary>
    public double TenacityDamageTakenFactor
    {
        get
        {
            if (!IsTenacityEnabled || TenacityStacks <= 0)
            {
                return 1.0;
            }

            double remain = 1.0 - GameConstants.TenacityBlessingDamageReductionPerStackPercent / 100.0;
            return Math.Pow(remain, TenacityStacks);
        }
    }

    /// <summary>坚韧祝福折算为减伤百分点（1 − 0.96^N）× 100，便于作为一条合成减伤贡献进入 Π(1 − r/100) 模型。</summary>
    public double TenacityDamageReductionPercent => (1.0 - TenacityDamageTakenFactor) * 100.0;
}
