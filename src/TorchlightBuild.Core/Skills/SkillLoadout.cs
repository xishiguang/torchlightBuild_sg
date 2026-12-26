namespace TorchlightBuild.Core.Skills;

/// <summary>
/// 技能页的技能装配：主动技能 5 行 + 被动技能 4 行，每行 1 个主技能（主动 / 被动）+ 5 个辅助技能槽。
/// <para>
/// 只存技能 id（未选择时为 null），并校验技能类型：主动行只能放主动技能、被动行只能放被动技能、
/// 辅助槽只能放辅助技能。只负责数据与校验，不参与伤害 / 生存计算。
/// </para>
/// </summary>
public sealed class SkillLoadout
{
    /// <summary>主动技能行数（左侧 5 个蓝色加号槽）。</summary>
    public const int ActiveRowCount = 5;

    /// <summary>被动技能行数（左侧 4 个红色加号槽）。</summary>
    public const int PassiveRowCount = 4;

    /// <summary>每行右侧的辅助技能槽数量（列头 0 / 10 / 15 / 50 / 100）。</summary>
    public const int SupportSlotCount = 5;

    private readonly SkillDatabase _database;
    private readonly string?[] _activeSkills = new string?[ActiveRowCount];
    private readonly string?[] _passiveSkills = new string?[PassiveRowCount];
    private readonly string?[,] _activeSupports = new string?[ActiveRowCount, SupportSlotCount];
    private readonly string?[,] _passiveSupports = new string?[PassiveRowCount, SupportSlotCount];

    public SkillLoadout(SkillDatabase? database = null)
    {
        _database = database ?? SkillDatabase.Default;
    }

    /// <summary>某一行当前的主技能 id（<paramref name="isPassive"/> 为 false 时是主动技能槽，true 时是被动技能槽）；未选择时为 null。</summary>
    public string? GetSkill(bool isPassive, int row)
    {
        ValidateRow(isPassive, row);
        return isPassive ? _passiveSkills[row] : _activeSkills[row];
    }

    /// <summary>
    /// 设置某一行的主技能（传 null 清空）。主动行只接受 <see cref="SkillKind.Active"/>，
    /// 被动行只接受 <see cref="SkillKind.Passive"/>，类型不符或 id 不存在时抛 <see cref="ArgumentException"/>。
    /// </summary>
    public void SetSkill(bool isPassive, int row, string? skillId)
    {
        ValidateRow(isPassive, row);
        if (skillId is not null)
        {
            Skill? skill = _database.Find(skillId)
                ?? throw new ArgumentException($"技能库中不存在技能：{skillId}", nameof(skillId));
            SkillKind expected = isPassive ? SkillKind.Passive : SkillKind.Active;
            if (skill.Kind != expected)
            {
                throw new ArgumentException(
                    $"{(isPassive ? "被动" : "主动")}技能槽只能放{(isPassive ? "被动" : "主动")}技能，不能放「{skill.Name}」（{skill.KindTag}）。",
                    nameof(skillId));
            }
        }

        if (isPassive)
        {
            _passiveSkills[row] = skillId;
        }
        else
        {
            _activeSkills[row] = skillId;
        }
    }

    /// <summary>某一行第 <paramref name="slot"/> 个辅助技能槽的辅助技能 id（0 ~ 4）；未选择时为 null。</summary>
    public string? GetSupport(bool isPassive, int row, int slot)
    {
        ValidateRow(isPassive, row);
        ValidateSlot(slot);
        return isPassive ? _passiveSupports[row, slot] : _activeSupports[row, slot];
    }

    /// <summary>
    /// 设置某一行某个辅助技能槽的辅助技能（传 null 清空）。只接受 <see cref="SkillKind.Support"/>，
    /// 放主动 / 被动技能或 id 不存在时抛 <see cref="ArgumentException"/>。
    /// </summary>
    public void SetSupport(bool isPassive, int row, int slot, string? skillId)
    {
        ValidateRow(isPassive, row);
        ValidateSlot(slot);
        if (skillId is not null)
        {
            Skill? skill = _database.Find(skillId)
                ?? throw new ArgumentException($"技能库中不存在技能：{skillId}", nameof(skillId));
            if (skill.Kind != SkillKind.Support)
            {
                throw new ArgumentException(
                    $"辅助技能槽只能放辅助技能，不能放「{skill.Name}」（{skill.KindTag}）。",
                    nameof(skillId));
            }
        }

        if (isPassive)
        {
            _passiveSupports[row, slot] = skillId;
        }
        else
        {
            _activeSupports[row, slot] = skillId;
        }
    }

    private static void ValidateRow(bool isPassive, int row)
    {
        int count = isPassive ? PassiveRowCount : ActiveRowCount;
        if (row < 0 || row >= count)
        {
            throw new ArgumentOutOfRangeException(nameof(row), row, $"技能行号应在 0 ~ {count - 1} 之间。");
        }
    }

    private static void ValidateSlot(int slot)
    {
        if (slot < 0 || slot >= SupportSlotCount)
        {
            throw new ArgumentOutOfRangeException(nameof(slot), slot, $"辅助技能槽序号应在 0 ~ {SupportSlotCount - 1} 之间。");
        }
    }
}
