using TorchlightBuild.Core.Equipment;

namespace TorchlightBuild.Core.Calculation;

/// <summary>武器局部词缀文本（槽位标签 + 已按 roll 渲染的文本），供基础点伤后台计算使用。</summary>
public sealed record WeaponAffixText(string Slot, string Text);

/// <summary>
/// 攻击武器基础点伤输入的不可变快照（在 UI 线程采集一次，后台线程只读字符串，避免后台读到正在编辑的装备实例）。
/// </summary>
public sealed record AttackWeaponSnapshot(
    string WeaponName,
    IReadOnlyList<string> InherentTexts,
    IReadOnlyList<WeaponAffixText> LocalLines,
    // WeaponType：装备类型中文名（如「单手剑」「双手斧」「弓」），供技能武器要求 Skill.WeaponRestriction 匹配。
    string WeaponType = "",
    EquipmentCategory Category = EquipmentCategory.OneHand)
{
    /// <summary>
    /// 同时捕获主手 / 副手武器（双持时用于爆裂的两把武器平均值；只有一把武器时副手为 null）。
    /// 规则：武器1 与武器2 都是武器类装备时返回两份快照；否则只返回可用的一把。
    /// </summary>
    public static (AttackWeaponSnapshot? Main, AttackWeaponSnapshot? Offhand) CaptureDualWield(EquipmentLoadout loadout)
    {
        ArgumentNullException.ThrowIfNull(loadout);
        EquipmentInstance? w1 = loadout.GetEquipped(EquipmentLoadout.Weapon1Slot);
        EquipmentInstance? w2 = loadout.GetEquipped(EquipmentLoadout.Weapon2Slot);
        bool w1Valid = w1 is not null && EquipmentLoadout.IsWeaponCategory(w1.Definition.Category);
        bool w2Valid = w2 is not null && EquipmentLoadout.IsWeaponCategory(w2.Definition.Category);
        if (w1Valid && w2Valid)
        {
            return (Capture(w1), Capture(w2));
        }

        if (w1Valid)
        {
            return (Capture(w1), null);
        }

        if (w2Valid)
        {
            return (Capture(w2), null);
        }

        return (null, null);
    }

    public static AttackWeaponSnapshot? Capture(EquipmentInstance? weapon)
    {
        if (weapon is null)
        {
            return null;
        }

        var inherent = new List<string>(weapon.Base.InherentAffixes.Count);
        foreach (EquipmentInherentAffix inh in weapon.Base.InherentAffixes)
        {
            inherent.Add(inh.Text);
        }

        var local = new List<WeaponAffixText>();
        void AddChoices(IReadOnlyList<EquipmentAffixChoice?> choices, string labelPrefix)
        {
            for (int i = 0; i < choices.Count; i++)
            {
                if (choices[i] is { } choice && !string.IsNullOrWhiteSpace(choice.DisplayText))
                {
                    local.Add(new WeaponAffixText($"{labelPrefix} {i + 1}", choice.DisplayText));
                }
            }
        }

        AddChoices(weapon.BaseAffixes, "基础词条");
        AddChoices(weapon.Prefixes, "前缀");
        AddChoices(weapon.Suffixes, "后缀");
        if (weapon.IsLegendary)
        {
            IReadOnlyList<string> legendaryLines = weapon.LegendaryAffixLines;
            for (int i = 0; i < legendaryLines.Count; i++)
            {
                local.Add(new WeaponAffixText($"词缀 {i + 1}", legendaryLines[i]));
            }
        }

        return new AttackWeaponSnapshot(
            weapon.DisplayName, inherent, local, weapon.Definition.Name, weapon.Definition.Category);
    }
}
