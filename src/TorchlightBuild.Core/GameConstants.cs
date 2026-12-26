namespace TorchlightBuild.Core;

/// <summary>
/// 占位系数表：骨架阶段用一组可运行的简化系数让计算链路跑通，
/// 后续应按游戏实际机制与版本数值逐项校准（集中在此处便于替换）。
/// </summary>
public static class GameConstants
{
    /// <summary>每点力量提供的最大生命（占位系数，待校准）。</summary>
    public const double LifePerStrength = 1.0;

    /// <summary>每点智慧提供的最大护盾（占位系数，待校准）。</summary>
    public const double EnergyShieldPerIntelligence = 1.0;

    /// <summary>护甲减伤曲线常数：减伤率 = 护甲 / (护甲 + 常数)（占位系数，待校准）。</summary>
    public const double ArmorConstant = 5000.0;

    /// <summary>护甲物理减伤率上限（占位值）。</summary>
    public const double MaxPhysicalReduction = 0.90;

    /// <summary>抗性上限（占位值，例如 0.75 表示 75%）。</summary>
    public const double MaxResistance = 0.75;

    /// <summary>抗性下限（占位值，例如 -0.60 表示 -60%）。</summary>
    public const double MinResistance = -0.60;
}
