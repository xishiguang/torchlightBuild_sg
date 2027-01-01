namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 计算页菜单内「基础伤害」行的显隐规则（2027-01-01 用户口径，见 <c>docs/计算页设计.md</c>）：
/// 同一菜单下的基础伤害相关行中，若某行基础伤害为 0 且该菜单存在其他不为 0 的基础伤害行，则隐藏该 0 值行；
/// 若同菜单所有基础伤害行均为 0（或尚未选择技能、没有结果），则全部保留显示。
/// <para>
/// 适用范围（各菜单内的基础伤害行，组内互相判定）：
/// 攻击 5 行（基础物理 / 火焰 / 冰霜 / 闪电 / 腐蚀伤害）、法术 5 行（同左）、
/// 持续 8 行（物理 / 火焰 / 冰霜 / 闪电 / 腐蚀持续伤害 + 基础创伤 / 点燃 / 凋零伤害）。
/// </para>
/// </summary>
public static class CalculatorBaseDamageRules
{
    /// <summary>判定为 0 的容差（与 <see cref="BasicFlatElementResult.HasValue"/> 保持一致）。</summary>
    public const double ZeroTolerance = 1e-9;

    /// <summary>数值是否视为非 0。</summary>
    public static bool IsNonZero(double value) => Math.Abs(value) > ZeroTolerance;

    /// <summary>
    /// 计算一组（同一菜单内）基础伤害行的显示标记，返回与输入等长：
    /// 非 0 行恒显示；0 值行仅当组内不存在非 0 行时显示（即组内存在非 0 行时隐藏全部 0 值行）。
    /// </summary>
    public static bool[] VisibleFlags(IReadOnlyList<double> baseDamageValues)
    {
        ArgumentNullException.ThrowIfNull(baseDamageValues);
        bool anyNonZero = false;
        for (int i = 0; i < baseDamageValues.Count; i++)
        {
            if (IsNonZero(baseDamageValues[i]))
            {
                anyNonZero = true;
                break;
            }
        }

        var flags = new bool[baseDamageValues.Count];
        for (int i = 0; i < baseDamageValues.Count; i++)
        {
            flags[i] = !anyNonZero || IsNonZero(baseDamageValues[i]);
        }

        return flags;
    }

    /// <summary>单个基础伤害行是否显示（<paramref name="hasNonZeroSibling"/> 表示同菜单是否存在其他非 0 基础伤害行）。</summary>
    public static bool IsRowVisible(double value, bool hasNonZeroSibling)
        => !hasNonZeroSibling || IsNonZero(value);
}
