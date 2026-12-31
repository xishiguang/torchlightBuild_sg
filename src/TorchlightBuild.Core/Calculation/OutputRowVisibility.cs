using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 「计算」页输出分类下 5 个伤害行（法术伤害 / 攻击伤害 / 凋零伤害 / 点燃伤害 / 创伤伤害）的历史显示判定工具。
/// 2027-01-01 起已删除「是否显示无关属性」开关，所有行默认显示，不再做任何行显隐过滤；
/// 这里仅保留技能类型判定与基础异常伤害词缀检测（后者供汇总结果使用）。
/// </summary>
public static class OutputRowVisibility
{
    /// <summary>技能是否属于「攻击」类型（标签含「攻击」；无标签冲突，战吼 / 药水等无攻击标签的非攻击技能返回 false）。</summary>
    public static bool IsAttackSkill(Skill skill)
    {
        ArgumentNullException.ThrowIfNull(skill);
        return skill.HasTag("攻击");
    }

    /// <summary>
    /// 从词缀列表检测身上是否具备基础凋零 / 点燃 / 创伤伤害词缀（如「附加 125 - 230 基础点燃伤害」
    /// 或「基础伤害为 N 点的 凋零」），排除召唤物词条。
    /// </summary>
    public static SpecialDamagePresence DetectSpecialDamage(BuildAffixList list)
    {
        ArgumentNullException.ThrowIfNull(list);

        bool wither = false;
        bool ignite = false;
        bool trauma = false;

        foreach (BuildAffixGroup group in list.Groups)
        {
            foreach (BuildAffixLine line in group.Lines)
            {
                if (line.IsEmpty || !line.IncludeInCalculation || string.IsNullOrWhiteSpace(line.EffectiveCalculationText) || line.EffectiveCalculationText.Contains("召唤物", StringComparison.Ordinal))
                {
                    continue;
                }

                if (!wither && HasBaseDamageText(line.EffectiveCalculationText, "凋零")) wither = true;
                if (!ignite && HasBaseDamageText(line.EffectiveCalculationText, "点燃")) ignite = true;
                if (!trauma && HasBaseDamageText(line.EffectiveCalculationText, "创伤")) trauma = true;
            }
        }

        return new SpecialDamagePresence(wither, ignite, trauma);
    }

    private static bool HasBaseDamageText(string text, string keyword)
        => text.Contains($"基础{keyword}伤害", StringComparison.Ordinal)
           || (text.Contains("基础伤害为", StringComparison.Ordinal) && text.Contains(keyword, StringComparison.Ordinal));
}

/// <summary>身上是否具备基础凋零 / 点燃 / 创伤伤害词缀的检测结果。</summary>
public sealed record SpecialDamagePresence(bool Wither, bool Ignite, bool Trauma)
{
    public static SpecialDamagePresence None { get; } = new(false, false, false);
}
