namespace TorchlightBuild.Core.Skills;

/// <summary>
/// 精密技能同名规则（2027-01-01 用户口径）：
/// <para>
/// 精密技能（名称以「精密 」开头的同名版本，如「精密 狂猛」「精密 节流」「精密 法术增幅」）与非精密同名技能
/// 视为同一个技能，享有同一套效果；精密与非精密仅是技能自身词缀数值不同。
/// 对普通技能生效的词条，对其精密版本同样生效，反之亦然。
/// </para>
/// <para>
/// 所有「按技能名匹配词条 / 技能引用」的逻辑统一走本规则（专属光环效果、专属魔力封印补偿等），
/// 不得再自行比较完整技能名或写「精密优先」。
/// 注意：判断必须按名称去掉「精密 」前缀，不能用 id 前缀（普通技能「精准投射」的 id 是 <c>Precise_Projectiles</c>，
/// 其精密版本是 <c>Precise_Precise_Projectiles</c>）。
/// </para>
/// </summary>
public static class SkillNameRules
{
    /// <summary>精密技能名统一前缀（含一个半角空格）。</summary>
    public const string PrecisePrefix = "精密 ";

    /// <summary>技能名是否带「精密 」前缀。</summary>
    public static bool IsPrecise(string? name)
        => !string.IsNullOrWhiteSpace(name) && name.Trim().StartsWith(PrecisePrefix, StringComparison.Ordinal);

    /// <summary>该技能是否为精密版本。</summary>
    public static bool IsPrecise(Skill? skill) => skill is not null && IsPrecise(skill.Name);

    /// <summary>去掉「精密 」前缀后的基础技能名；非精密名称原样返回（去首尾空白）。空名称返回空串。</summary>
    public static string BaseName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return string.Empty;
        }

        string trimmed = name.Trim();
        return trimmed.StartsWith(PrecisePrefix, StringComparison.Ordinal)
            ? trimmed[PrecisePrefix.Length..].Trim()
            : trimmed;
    }

    /// <summary>技能的基础技能名（去「精密 」前缀）。</summary>
    public static string BaseName(Skill? skill) => skill is null ? string.Empty : BaseName(skill.Name);

    /// <summary>两个技能名是否指向同一个技能：同名，或一方为另一方的「精密 」版本。</summary>
    public static bool AreSameSkill(string? nameA, string? nameB)
    {
        string a = BaseName(nameA);
        string b = BaseName(nameB);
        return a.Length > 0 && b.Length > 0 && string.Equals(a, b, StringComparison.Ordinal);
    }

    /// <summary>两个技能是否指向同一个技能（按基础技能名比较）。</summary>
    public static bool AreSameSkill(Skill? a, Skill? b)
        => a is not null && b is not null && AreSameSkill(a.Name, b.Name);

    /// <summary>
    /// 词缀中的技能名标签（如「X% 坚固魔力封印补偿」的 label「坚固」、或专属光环效果的「狂猛」）是否指向给定技能：
    /// 精密技能按去掉「精密 」前缀后的基础名匹配，因此对普通技能生效的词条对其精密版本同样生效。
    /// </summary>
    public static bool LabelReferencesSkill(string? label, Skill? skill)
    {
        if (string.IsNullOrWhiteSpace(label) || skill is null)
        {
            return false;
        }

        string baseName = BaseName(skill.Name);
        return baseName.Length > 0 && label.Contains(baseName, StringComparison.Ordinal);
    }
}
