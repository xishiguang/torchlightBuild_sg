namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 敌人（怪物）随等级变化的数据表。
/// <para>
/// 命中值来自 tlidb 编年史 <c>Monster</c> 页的「level → hit」表（1 级 130，90 级起 680，分段常数）。
/// 怪物护甲 tlidb 未公开逐级数据，这里按「1 级 0 → 90 级 27273」线性插值，属<b>占位假设，待校准</b>。
/// </para>
/// </summary>
public static class EnemyTable
{
    /// <summary>命中值分段点：(起始等级, 该等级起的命中值)，取自 tlidb Monster 表。</summary>
    private static readonly (int Level, double Hit)[] HitBreakpoints =
    {
        (1, 130), (2, 140), (3, 150), (4, 160), (5, 170), (6, 180),
        (10, 200), (14, 220), (18, 250), (22, 270), (26, 290), (30, 320),
        (34, 350), (38, 370), (42, 390), (46, 420), (50, 440), (54, 460),
        (58, 490), (62, 510), (66, 530), (70, 560), (74, 580), (78, 600),
        (82, 630), (86, 660), (90, 680),
    };

    /// <summary>怪物等级上限（超过按 90 级档处理，与护甲公式 <c>Min(敌人等级, 90)</c> 一致）。</summary>
    public const int MaxEnemyLevel = 90;

    /// <summary>取指定等级的怪物命中值（低于 1 级按 1 级；高于 90 级按 680）。</summary>
    public static double HitRatingAt(int level)
    {
        int clamped = Math.Clamp(level, 1, MaxEnemyLevel);
        double hit = HitBreakpoints[0].Hit;
        foreach ((int startLevel, double value) in HitBreakpoints)
        {
            if (startLevel > clamped)
            {
                break;
            }

            hit = value;
        }

        return hit;
    }

    /// <summary>取指定等级的怪物护甲值（占位：1 级 0 → 90 级 27273 线性插值，范围 [0, 27273]）。</summary>
    public static double ArmorAt(int level)
    {
        int clamped = Math.Clamp(level, 1, GameConstants.MonsterArmorMaxLevel + 20);
        double t = Math.Clamp((clamped - 1) / (double)(GameConstants.MonsterArmorMaxLevel - 1), 0.0, 1.0);
        return t * GameConstants.MaxMonsterArmor;
    }
}
