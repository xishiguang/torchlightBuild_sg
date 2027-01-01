using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Skills;
using TorchlightBuild.Core.Summons;

namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 召唤物技能「造成 N% 基础伤害的 X 伤害」匹配结果（2027-01-01 第八批，用户口径）。
/// <see cref="BaseDamage"/> 为召唤物编年史 Minion 表 damage 列在技能等级上的取值，
/// <see cref="Percent"/> 为技能描述中的 N（如 110 表示 110%），<see cref="Value"/> = BaseDamage × Percent ÷ 100。
/// </summary>
public sealed record SummonSkillDamageInfo(
    string Line,
    string Kind,
    int Element,
    double Percent,
    double BaseDamage,
    string SummonName,
    int Level)
{
    /// <summary>技能描述该行的基础伤害（召唤物基础伤害 × N%）。</summary>
    public double Value => BaseDamage * Percent / 100.0;
}

/// <summary>
/// 召唤物技能基础伤害解析器（2027-01-01 第八批，用户口径）：
/// 魔灵 / 模组召唤物技能（烈焰挥舞、烈焰暴燃、压制重击、落石术、纵火…）的描述写作「造成 N% 基础伤害的（攻击|法术|持续）X 伤害」，
/// 其伤害基数不是角色武器基础伤害 / 法术面板固定区间，而是<b>召唤物基础伤害 × N%</b>。
/// <para>
/// 召唤物基础伤害取召唤物编年史 Minion 表 damage 列（Lv.1 = 10 → Lv.20/21 = 300；8 个召唤物表完全一致），
/// 模组召唤物（落石术 / 烈焰旋弹 / 审判标枪等）没有 Minion 页签，按同一张表取值（用户确认「用召唤物伤害表」）。
/// 元素取技能描述该行写明的元素（如闪电流星描述为「攻击物理伤害」→ 物理）。
/// </para>
/// <para>
/// 仅作用于主动技能且非「增益专属」技能（激发 / 防护 / 诅咒等魔灵 / 模组增益技能的正文引用召唤物技能行，不作为角色技能伤害）。
/// </para>
/// </summary>
public static class SummonSkillDamageResolver
{
    /// <summary>技能描述中的攻击类基础伤害行（「造成 N% 基础伤害的攻击 X 伤害」）。</summary>
    public const string AttackKind = "攻击";

    /// <summary>技能描述中的法术类基础伤害行（「造成 N% 基础伤害的法术 X 伤害」）。</summary>
    public const string SpellKind = "法术";

    /// <summary>技能描述中的持续类基础伤害行（「造成 N% 基础伤害的持续 X 伤害」，纵火）。</summary>
    public const string DotKind = "持续";

    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    /// <summary>「造成 N% 基础伤害的（攻击|法术|持续）X 伤害」。</summary>
    private static readonly Regex BaseDamageLineRegex = new(
        @"造成\s*(?<pct>\d+(?:\.\d+)?)\s*%\s*基础伤害的(?<kind>攻击|法术|持续)?\s*(?<elem>物理|火焰|冰冷|冰霜|闪电|腐蚀)伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>该技能是否属于「造成 N% 基础伤害的 X 伤害」召唤物技能家族（主动、非增益专属、当前等级描述匹配）。</summary>
    public static bool IsSummonMinionSkill(Skill? skill, int level)
    {
        if (skill is null || skill.Kind != SkillKind.Active) return false;
        if (SkillCalcModeRules.IsBuffOnly(skill)) return false;
        int effectiveLevel = Math.Max(1, level);
        return BaseDamageLineRegex.IsMatch(skill.TextAt(effectiveLevel));
    }

    /// <summary>
    /// 解析技能当前等级描述中指定类型（<paramref name="kind"/>：攻击 / 法术 / 持续）的基础伤害行；
    /// 非召唤物技能或该类型行不存在时返回 null。
    /// </summary>
    public static SummonSkillDamageInfo? Resolve(Skill? skill, int level, string kind)
    {
        if (skill is null || skill.Kind != SkillKind.Active) return null;
        if (SkillCalcModeRules.IsBuffOnly(skill)) return null;

        int effectiveLevel = Math.Max(1, level);
        SummonMinionDefinition? owner = FindOwner(skill.Id);
        double baseDamage = owner is not null
            ? owner.DamageAt(effectiveLevel)
            : CanonicalDamageAt(effectiveLevel);
        if (baseDamage <= 0) return null;

        string text = skill.TextAt(effectiveLevel);
        foreach (string rawLine in text.Split('\n'))
        {
            string line = rawLine.Trim();
            if (line.Length == 0) continue;
            Match m = BaseDamageLineRegex.Match(line);
            if (!m.Success) continue;

            string matchedKind = m.Groups["kind"].Success
                ? m.Groups["kind"].Value
                : skill.HasTag("攻击") ? AttackKind : SpellKind;
            if (!string.Equals(matchedKind, kind, StringComparison.Ordinal)) continue;

            int elem = BasicFlatElements.FromLabel(m.Groups["elem"].Value);
            if (elem < 0) continue;
            if (!double.TryParse(m.Groups["pct"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double pct))
            {
                continue;
            }

            return new SummonSkillDamageInfo(
                line, matchedKind, elem, pct, baseDamage, owner?.Name ?? "模组召唤物", effectiveLevel);
        }

        return null;
    }

    /// <summary>取召唤物技能当前等级对应的召唤物基础伤害（Minion 表 damage 列，Lv.20/21 = 300）。</summary>
    public static double BaseDamageAt(Skill? skill, int level)
    {
        if (skill is null) return 0;
        int effectiveLevel = Math.Max(1, level);
        SummonMinionDefinition? owner = FindOwner(skill.Id);
        return owner is not null ? owner.DamageAt(effectiveLevel) : CanonicalDamageAt(effectiveLevel);
    }

    private static SummonMinionDefinition? FindOwner(string skillId)
    {
        if (string.IsNullOrEmpty(skillId)) return null;
        foreach (SummonMinionDefinition def in SummonMinionDatabase.Default.Entries)
        {
            foreach (SummonMinionSkill s in def.MinionSkills)
            {
                if (string.Equals(s.Id, skillId, StringComparison.Ordinal))
                {
                    return def;
                }
            }
        }

        return null;
    }

    /// <summary>模组召唤物（无 Minion 页签）沿用同一张召唤物伤害表：取库中首个召唤物的表值（8 张表 damage 列完全一致）。</summary>
    private static double CanonicalDamageAt(int level)
    {
        IReadOnlyList<SummonMinionDefinition> entries = SummonMinionDatabase.Default.Entries;
        return entries.Count > 0 ? entries[0].DamageAt(level) : 0;
    }
}
