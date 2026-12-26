namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 护甲减伤公式。
/// <list type="bullet">
///   <item>玩家：减伤率 = 护甲 / (0.9 × 护甲 + 3000 + 300 × Min(敌人等级, 90))，上限 80%。</item>
///   <item>怪物：减伤率 = 怪物护甲 / (0.9 × 怪物护甲 + 30000)。</item>
///   <item>护甲对非物理伤害的减伤率只生效 60%。</item>
/// </list>
/// 这里返回的是公式原始值（未乘 60%、未含上限），由调用方按物理 / 非物理分别封顶。
/// </summary>
public static class ArmorFormula
{
    /// <summary>玩家护甲对物理伤害的原始减伤率（未封顶）。</summary>
    public static double PlayerReduction(double armor, int enemyLevel)
    {
        if (!(armor > 0))
        {
            return 0;
        }

        int level = Math.Clamp(enemyLevel, 1, GameConstants.ArmorFormulaEnemyLevelCap);
        double denominator = GameConstants.ArmorFormulaCoefficient * armor
                             + GameConstants.ArmorFormulaConstant
                             + GameConstants.ArmorFormulaEnemyLevelFactor * level;
        return armor / denominator;
    }

    /// <summary>怪物护甲对其受到伤害的减伤率。</summary>
    public static double MonsterReduction(double monsterArmor)
    {
        if (!(monsterArmor > 0))
        {
            return 0;
        }

        return monsterArmor / (GameConstants.MonsterArmorFormulaCoefficient * monsterArmor + GameConstants.MonsterArmorFormulaConstant);
    }
}

/// <summary>
/// 闪避公式：闪避率 = 1 − [敌人命中 × 1.15 / (敌人命中 + 0.5 × 玩家闪避值^0.75)]，上限 75%。
/// 对法术伤害，闪避值额外降低 40%（调用方传入折减后的闪避值）。
/// </summary>
public static class EvasionFormula
{
    /// <summary>按给定闪避值与敌人命中值计算闪避率（已封顶 0 ~ 75%）。</summary>
    public static double Chance(double evasion, double enemyHit)
    {
        if (!(evasion > 0) || !(enemyHit > 0))
        {
            return 0;
        }

        double numerator = enemyHit * GameConstants.EnemyHitMultiplier;
        double denominator = enemyHit + GameConstants.EvasionFormulaFactor * Math.Pow(evasion, GameConstants.EvasionFormulaExponent);
        double chance = 1.0 - numerator / denominator;
        if (double.IsNaN(chance))
        {
            return 0;
        }

        return Math.Clamp(chance, 0.0, GameConstants.EvasionChanceCap);
    }
}
