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
    IReadOnlyList<WeaponAffixText> LocalLines)
{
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

        return new AttackWeaponSnapshot(weapon.DisplayName, inherent, local);
    }
}
