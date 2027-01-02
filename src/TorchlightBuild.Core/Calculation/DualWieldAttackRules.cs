using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Items;

namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 双持「主副手轮流攻击」规则（用户口径 2027-01-02：双持时伤害计算需考虑主副手轮流攻击）。
/// <para>
/// 交替攻击模型：一轮包含主手 1 次与副手 1 次，轮耗时 = 1 ÷ 主手自身基础攻速 + 1 ÷ 副手自身基础攻速；
/// 因此总攻击频率 = 2 ÷ (1/a + 1/b) = 2ab ÷ (a+b)（两把武器基础攻速的调和平均 × 2），
/// 主手与副手各承担 50% 的命中次数，每次命中基础点伤 = 主副手基础点伤的平均值。
/// 两把武器基础攻速相同时，2ab/(a+b) = a，与旧「双持平均」口径一致；不同时按交替节奏修正总频率。
/// </para>
/// <para>
/// 例外：核心天赋「合力」或传奇「附加 N% 副手武器伤害至主手武器最终伤害」生效时，
/// 副手不参与攻击，仅按 N% 将副手基础伤害附加到主手，攻击频率仍只取主手自身基础攻速。
/// </para>
/// </summary>
public static class DualWieldAttackRules
{
    private static readonly Regex InherentAttackSpeedPattern = new(
        @"^\s*(?<v>\d+(?:\.\d+)?)\s*攻击速度\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    public const string AlternatingFormulaNote =
        "双持主副手轮流攻击：一轮 = 主手 1 次 + 副手 1 次，轮耗时 = 1/主手自身基础攻速 + 1/副手自身基础攻速，" +
        "总频率 = 2×主手基础攻速×副手基础攻速 ÷（主手基础攻速 + 副手基础攻速）；每次命中基础点伤取主副手平均值（各占 50% 命中次数）。" +
        "「合力」或「附加 N% 副手武器伤害至主手武器最终伤害」生效时副手不参与攻击，仅主手攻击并按 N% 附加副手基础伤害。";

    /// <summary>武器固有「N 攻击速度」数值合计；无该行时返回 0。</summary>
    public static double InherentAttackSpeed(AttackWeaponSnapshot? weapon)
    {
        if (weapon is null)
        {
            return 0;
        }

        double total = 0;
        foreach (string raw in weapon.InherentTexts)
        {
            foreach (string rawLine in raw.Split('\n'))
            {
                Match m = InherentAttackSpeedPattern.Match(rawLine.Trim());
                if (m.Success && double.TryParse(m.Groups["v"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double v))
                {
                    total += v;
                }
            }
        }

        return total;
    }

    /// <summary>主副手轮流攻击的基础攻速（调和平均 × 2）；任一把为 0 时返回另一把或 0。</summary>
    public static double AlternatingBaseSpeed(double mainBaseSpeed, double offhandBaseSpeed)
    {
        if (mainBaseSpeed <= 0) return Math.Max(0, offhandBaseSpeed);
        if (offhandBaseSpeed <= 0) return Math.Max(0, mainBaseSpeed);
        return 2.0 * mainBaseSpeed * offhandBaseSpeed / (mainBaseSpeed + offhandBaseSpeed);
    }

    /// <summary>当前双持是否按主副手轮流攻击（未装备副手或「合力 / 副手附加」生效时为 false）。</summary>
    public static bool IsAlternatingDualWield(
        BuildAffixList list,
        AttackWeaponSnapshot? main,
        AttackWeaponSnapshot? offhand)
    {
        if (main is null || offhand is null)
        {
            return false;
        }

        return !BasicFlatDamageCalculator.HasOffhandMergedIntoMain(list);
    }
}
