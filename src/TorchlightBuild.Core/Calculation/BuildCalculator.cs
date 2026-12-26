using TorchlightBuild.Core;
using TorchlightBuild.Core.Memories;

namespace TorchlightBuild.Core.Calculation;

/// <summary>计算入口：把 <see cref="BuildState"/> 汇总为生存 + 伤害 + 机动结果（含追忆汇总）。</summary>
public static class BuildCalculator
{
    public static BuildResult Calculate(BuildState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        MemorySummary memory = MemoryCalculator.Summarize(state.Memories);
        return new BuildResult(
            Survival: SurvivalCalculator.Calculate(state),
            Damage: DamageCalculator.Calculate(state),
            Character: new CharacterResult(MovementSpeed(state)),
            Memories: memory);
    }

    /// <summary>移动速度（米/秒）= 6.5 × (1 + 移动速度提高%)，移动速度提高 = 手工输入 + 追忆词条。</summary>
    public static double MovementSpeed(BuildState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        MemorySummary memory = MemoryCalculator.Summarize(state.Memories);
        double increased = state.MovementSpeedIncreasedPercent + memory.MovementSpeedIncreasedPercent;
        double multiplier = 1.0 + increased / 100.0;
        return Math.Max(0.0, GameConstants.BaseMovementSpeed * multiplier);
    }
}
