using TorchlightBuild.Core;

namespace TorchlightBuild.Core.Calculation;

/// <summary>计算入口：把 <see cref="BuildState"/> 汇总为生存 + 伤害 + 机动结果。</summary>
public static class BuildCalculator
{
    public static BuildResult Calculate(BuildState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        return new BuildResult(
            Survival: SurvivalCalculator.Calculate(state),
            Damage: DamageCalculator.Calculate(state),
            Character: new CharacterResult(MovementSpeed(state)));
    }

    /// <summary>移动速度（米/秒）= 6.5 × (1 + 移动速度提高%)。</summary>
    public static double MovementSpeed(BuildState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        double multiplier = 1.0 + state.MovementSpeedIncreasedPercent / 100.0;
        return Math.Max(0.0, GameConstants.BaseMovementSpeed * multiplier);
    }
}
