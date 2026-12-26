using TorchlightBuild.Core;

namespace TorchlightBuild.Core.Calculation;

/// <summary>计算入口：把 <see cref="BuildState"/> 汇总为生存 + 伤害结果。</summary>
public static class BuildCalculator
{
    public static BuildResult Calculate(BuildState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        return new BuildResult(
            Survival: SurvivalCalculator.Calculate(state),
            Damage: DamageCalculator.Calculate(state));
    }
}
