using System.Globalization;

namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 计算页百分比显示口径（2027-01-01 用户要求：与移动速度一致，去掉最基础的 100%，见 <c>docs/计算页设计.md</c>）：
/// 结果本身包含「基础 100%」的百分比行在展示时统一换算为净百分比（ResultValue − 100%），
/// 不改变 ResultValue / PercentTotal 等参与计算的值。
/// <para>
/// 适用行：技能范围（普通角色口径，基础 100%）。
/// 攻击 / 法术 / 召唤物暴击伤害不适用：基础暴击伤害 150% 原样显示为 150%
/// （2027-01-01 追加要求：暴击伤害基础显示为 150%）。
/// 召唤物模式下核心「技能范围」合并自召唤物技能范围（本身已是净增益），不再二次扣减；
/// 召唤物技能倍率、抗性、几率、减伤等原始百分比，以及本身已按净增益计算的行不适用。
/// </para>
/// </summary>
public static class CalculatorPercentDisplay
{
    /// <summary>百分比行内含的最基础基数（100%）。</summary>
    public const double BaseHundred = 100.0;

    /// <summary>该行展示时是否应去掉最基础的 100%。</summary>
    public static bool RemovesBaseHundred(StatAffixResult row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return row.Row switch
        {
            // 仅普通角色口径的「技能范围」以 100% 为基础；召唤物模式合并后的行来自「召唤物技能范围」，本身已是净增益。
            CalcAffixStatRow.SkillRange => row.BaseLabel == "基础技能范围",
            // 暴击伤害保留基础 150% 的原始口径显示（不再扣除 100%）。
            _ => false,
        };
    }

    /// <summary>尝试取该行去掉基础 100% 后的净百分比；不适用时返回 false。</summary>
    public static bool TryGetNetPercent(StatAffixResult row, out double netPercent)
    {
        if (!RemovesBaseHundred(row))
        {
            netPercent = 0;
            return false;
        }

        netPercent = row.ResultValue - BaseHundred;
        if (double.IsNaN(netPercent) || double.IsInfinity(netPercent))
        {
            netPercent = 0;
        }

        if (Math.Abs(netPercent) < 1e-9)
        {
            netPercent = 0;
        }

        return true;
    }

    /// <summary>行值 / 明细结果卡显示文本：适用行显示净百分比（最终值 − 100%），其余行保持原 ValueText。</summary>
    public static string FormatValueText(StatAffixResult row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return TryGetNetPercent(row, out double net)
            ? net.ToString("0.##", CultureInfo.InvariantCulture) + "%"
            : row.ValueText;
    }
}
