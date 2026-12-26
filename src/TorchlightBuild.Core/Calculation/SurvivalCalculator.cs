using TorchlightBuild.Core;

namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 生存计算（初版占位公式，系数据 <see cref="GameConstants"/>，待按游戏机制校准）：
/// <list type="bullet">
///   <item>最大生命 = 基础生命 + 力量 × LifePerStrength</item>
///   <item>最大护盾 = 基础护盾 + 智慧 × EnergyShieldPerIntelligence</item>
///   <item>有效生命池 = 最大生命 + 最大护盾</item>
///   <item>护甲物理减伤 = 护甲 / (护甲 + ArmorConstant)，并受上限约束</item>
///   <item>抗性减伤 = clamp(抗性%, MinResistance, MaxResistance)</item>
///   <item>物理等效生命 = 生命池 / (1 − 物理减伤)；元素等效生命 = 生命池 / (1 − 四系平均减伤)</item>
/// </list>
/// </summary>
public static class SurvivalCalculator
{
    public static SurvivalResult Calculate(BuildState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        double maxLife = Math.Max(0, state.BaseLife) + Math.Max(0, state.Strength) * GameConstants.LifePerStrength;
        double maxEnergyShield = Math.Max(0, state.BaseEnergyShield)
                                 + Math.Max(0, state.Intelligence) * GameConstants.EnergyShieldPerIntelligence;
        double pool = maxLife + maxEnergyShield;

        double armor = Math.Max(0, state.Armor);
        double physicalReduction = armor <= 0
            ? 0
            : Math.Min(armor / (armor + GameConstants.ArmorConstant), GameConstants.MaxPhysicalReduction);

        double fire = ClampResistance(state.FireResistancePercent);
        double ice = ClampResistance(state.IceResistancePercent);
        double lightning = ClampResistance(state.LightningResistancePercent);
        double erosion = ClampResistance(state.ErosionResistancePercent);
        double averageElemental = (fire + ice + lightning + erosion) / 4.0;

        double physicalEhp = pool / (1.0 - physicalReduction);
        double elementalEhp = pool / (1.0 - averageElemental);

        return new SurvivalResult(
            MaxLife: maxLife,
            MaxEnergyShield: maxEnergyShield,
            EffectivePool: pool,
            PhysicalReduction: physicalReduction,
            FireResistance: fire,
            IceResistance: ice,
            LightningResistance: lightning,
            ErosionResistance: erosion,
            AverageElementalReduction: averageElemental,
            PhysicalEhp: physicalEhp,
            ElementalEhp: elementalEhp);
    }

    /// <summary>把“百分点”形式的抗性输入换算为受上下限约束的小数减伤率。</summary>
    public static double ClampResistance(double percent)
    {
        double fraction = percent / 100.0;
        if (double.IsNaN(fraction))
        {
            return 0;
        }

        return Math.Clamp(fraction, GameConstants.MinResistance, GameConstants.MaxResistance);
    }
}
