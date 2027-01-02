using TorchlightBuild.Core.Equipment;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 技能武器要求判定结果。
/// <para>
/// 用户口径（2027-01-02）：技能伤害计算必须匹配 <see cref="Skill.WeaponRestriction"/>；
/// 当前武器不符合要求时技能无法使用（双持需要主副手两把武器都符合），但技能仍「可以触发」，
/// 只是当前没有可用的伤害触发机制，因此该技能的伤害应当归零（不从可选技能列表中移除）。
/// </para>
/// </summary>
public sealed record SkillWeaponRequirementResult(
    bool IsUsable,
    string Restriction,
    string MainWeaponType,
    string OffhandWeaponType,
    bool RequiresDualWield,
    string Reason,
    string FormulaHint,
    bool IsOfficialError = false,
    string OfficialErrorNote = "")
{
    /// <summary>无武器要求或当前装备满足要求。</summary>
    public static SkillWeaponRequirementResult Unrestricted { get; } = new(
        true, string.Empty, string.Empty, string.Empty, false, string.Empty, string.Empty);

    /// <summary>技能仍可被选中 / 触发（武器不符只归零伤害，不隐藏技能）。</summary>
    public bool CanTrigger => true;

    /// <summary>是否存在可用的伤害触发机制（武器不符时为 false，伤害归零）。</summary>
    public bool HasDamageTrigger => IsUsable;
}

/// <summary>
/// 技能 <see cref="Skill.WeaponRestriction"/> 与实际装备武器的匹配规则（纯函数，供计算链路与测试共用）。
/// <para>
/// 数据来源：<c>skills.json</c> 的 <c>weaponRestriction</c> 字段，如「限定双持单手剑、爪、匕首」
/// 「限定剑、斧、锤、武杖、锡杖、空手」「限定远程武器」「限定双手斧、双手锤、武杖、锡杖」等。
/// 装备类型取自 <see cref="EquipmentDefinition.Name"/>（如「单手剑」「双手斧」「弓」）。
/// </para>
/// <list type="bullet">
///   <item>「限定双持 …」：必须同时装备主手与副手两把单手武器，且两把都属于允许类型。</item>
///   <item>非双持限制：若双持，主手与副手两把武器都必须属于允许类型；单持 / 双手武器时该武器必须属于允许类型；未装备武器时仅允许集合含「空手」才可用。</item>
///   <item>泛称展开：「剑」= 单手剑 + 双手剑，「斧」= 单手斧 + 双手斧，「锤」= 单手锤 + 双手锤，
///   「枪」= 手枪 + 火枪，「炮」= 火炮，「远程武器」= 弓 + 弩 + 火枪 + 火炮 + 手枪；其余按装备类型精确匹配。</item>
///   <item>法术技能永远没有武器类别限制（用户口径 2027-01-02）：若带「法术」标签的技能再次出现
///   <see cref="Skill.WeaponRestriction"/>，直接判定为官方失误并忽略该限制，不归零伤害。</item>
/// </list>
/// </summary>
public static class WeaponRestrictionRules
{
    private static readonly char[] TokenSeparators = { '、', ',', '，', '和', '与', '/', ' ' };

    private static readonly string[] RangedWeaponTypes = { "弓", "弩", "火枪", "火炮", "手枪" };

    /// <summary>解析武器要求文本，返回允许装备的武器类型中文名集合（「空手」以独立标记 <c>空手</c> 表示）。</summary>
    public static IReadOnlyList<string> AllowedWeaponTypes(string? restriction)
    {
        var allowed = new List<string>();
        if (string.IsNullOrWhiteSpace(restriction))
        {
            return allowed;
        }

        string text = restriction.Trim();
        if (text.StartsWith("限定", StringComparison.Ordinal))
        {
            text = text[2..];
        }

        text = text.Replace("双持", string.Empty, StringComparison.Ordinal);
        foreach (string raw in text.Split(TokenSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string token = raw.Trim();
            if (token.Length == 0)
            {
                continue;
            }

            foreach (string expanded in Expand(token))
            {
                if (!allowed.Contains(expanded, StringComparer.Ordinal))
                {
                    allowed.Add(expanded);
                }
            }
        }

        return allowed;
    }

    /// <summary>判定当前武器快照是否满足技能武器要求，并给出可读原因与说明。</summary>
    public static SkillWeaponRequirementResult Evaluate(
        string? restriction,
        AttackWeaponSnapshot? main,
        AttackWeaponSnapshot? offhand,
        bool isSpellSkill = false)
    {
        // 法术技能永远没有武器类别限制：若数据再次出现武器要求，直接判定为官方失误并忽略（不归零伤害）。
        if (isSpellSkill && !string.IsNullOrWhiteSpace(restriction))
        {
            string note = $"官方失误：技能含「法术」标签，不应存在武器类别限制（原限制「{restriction.Trim()}」已忽略）。";
            return new SkillWeaponRequirementResult(
                true,
                string.Empty,
                main?.WeaponType ?? string.Empty,
                offhand?.WeaponType ?? string.Empty,
                false,
                string.Empty,
                note,
                IsOfficialError: true,
                OfficialErrorNote: note);
        }

        // 武器类型未知（旧调用方构造的快照未填 WeaponType，或单元测试的简化快照）时不做限制判定，保持兼容。
        if (string.IsNullOrWhiteSpace(restriction)
            || (main is not null && string.IsNullOrWhiteSpace(main.WeaponType))
            || (offhand is not null && string.IsNullOrWhiteSpace(offhand.WeaponType)))
        {
            return SkillWeaponRequirementResult.Unrestricted;
        }

        string trimmed = restriction.Trim();
        IReadOnlyList<string> allowed = AllowedWeaponTypes(trimmed);
        bool requiresDual = trimmed.Contains("双持", StringComparison.Ordinal);
        string mainType = main?.WeaponType ?? string.Empty;
        string offhandType = offhand?.WeaponType ?? string.Empty;
        string equipped = DescribeEquipped(main, offhand);

        string? reason = null;
        if (requiresDual)
        {
            if (main is null || offhand is null)
            {
                reason = $"技能要求「{trimmed}」，当前未双持两把单手武器（{equipped}）。";
            }
            else if (main.Category != EquipmentCategory.OneHand || offhand.Category != EquipmentCategory.OneHand)
            {
                reason = $"技能要求「{trimmed}」，双持时两把武器都必须是单手武器（{equipped}）。";
            }
            else if (!allowed.Contains(mainType, StringComparer.Ordinal) || !allowed.Contains(offhandType, StringComparer.Ordinal))
            {
                reason = $"技能要求「{trimmed}」，双持两把武器都必须符合要求（{equipped}）。";
            }
        }
        else if (main is null && offhand is null)
        {
            if (!allowed.Contains("空手", StringComparer.Ordinal))
            {
                reason = $"技能要求「{trimmed}」，当前未装备武器（空手不可用）。";
            }
        }
        else
        {
            var bad = new List<string>();
            if (main is not null && !allowed.Contains(mainType, StringComparer.Ordinal))
            {
                bad.Add($"主手「{main.WeaponName}（{mainType}）」");
            }

            if (offhand is not null && !allowed.Contains(offhandType, StringComparer.Ordinal))
            {
                bad.Add($"副手「{offhand.WeaponName}（{offhandType}）」");
            }

            if (bad.Count > 0)
            {
                reason = $"技能要求「{trimmed}」，{string.Join("、", bad)}不符合要求。"
                    + (offhand is not null ? "（双持需要两把武器都符合）" : string.Empty);
            }
        }

        if (reason is null)
        {
            return new SkillWeaponRequirementResult(
                true, trimmed, mainType, offhandType, requiresDual, string.Empty, string.Empty);
        }

        string hint = reason + " 技能仍可触发，但当前没有可用的伤害触发机制，因此该技能伤害归零（不从技能列表中移除）。";
        return new SkillWeaponRequirementResult(
            false, trimmed, mainType, offhandType, requiresDual, reason, hint);
    }

    private static IEnumerable<string> Expand(string token) => token switch
    {
        "空手" => new[] { "空手" },
        "远程武器" => RangedWeaponTypes,
        "剑" => new[] { "单手剑", "双手剑" },
        "斧" => new[] { "单手斧", "双手斧" },
        "锤" => new[] { "单手锤", "双手锤" },
        "枪" => new[] { "手枪", "火枪" },
        "炮" => new[] { "火炮" },
        _ => new[] { token },
    };

    private static string DescribeEquipped(AttackWeaponSnapshot? main, AttackWeaponSnapshot? offhand)
    {
        if (main is null && offhand is null)
        {
            return "未装备武器";
        }

        if (main is not null && offhand is not null)
        {
            return $"主手「{main.WeaponName}（{main.WeaponType}）」+ 副手「{offhand.WeaponName}（{offhand.WeaponType}）」";
        }

        AttackWeaponSnapshot single = main ?? offhand!;
        return $"「{single.WeaponName}（{single.WeaponType}）」";
    }
}
