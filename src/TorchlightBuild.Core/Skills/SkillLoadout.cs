using TorchlightBuild.Core.Talents;

namespace TorchlightBuild.Core.Skills;

/// <summary>
/// 技能页的技能装配：主动技能 5 行 + 被动技能 4 行，每行 1 个主技能（主动 / 被动）+ 5 个辅助技能槽。
/// <para>
/// 只存技能 id（未选择时为 null），并校验技能类型：主动行只能放主动技能（点出天赋「博闻强识」后还可放「贯注」被动技能，2027-01-02）、
/// 被动行只能放被动技能、辅助槽只能放辅助技能；**同一行技能为一组，组内不能重复使用相同的辅助技能**；
/// 华贵专属辅助仅限第 3 个辅助技能槽、崇高专属辅助仅限第 5 个辅助技能槽（见 <see cref="SkillSupportRules.CanEquipInSlot"/>）。
/// </para>
/// <para>
/// 能量：每位已放入的辅助技能按所在槽位提供能量 —— 主动行 0 / 10 / 15 / 50 / 100，
/// 被动行 10 / 10 / 15 / 50 / 100；能量上限 = 430 + 角色等级（见 <see cref="GameConstants.SkillEnergyCapacityForLevel"/>）。
/// 只负责数据与校验，不参与伤害 / 生存计算。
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

    /// <summary>选择技能后默认带入的技能等级（20 级）。</summary>
    public const int DefaultSkillLevel = 20;

    /// <summary>专属辅助（华贵 / 崇高）默认 Tier 档位：Tier 0（数值最好档）。</summary>
    public const int DefaultSupportTier = 0;

    private static readonly int[] ActiveEnergyCosts = { 0, 10, 15, 50, 100 };
    private static readonly int[] PassiveEnergyCosts = { 10, 10, 15, 50, 100 };

    private readonly SkillDatabase _database;
    private readonly Func<bool>? _focusInActiveSlotsUnlocked;
    private readonly string?[] _activeSkills = new string?[ActiveRowCount];
    private readonly string?[] _passiveSkills = new string?[PassiveRowCount];
    private readonly string?[,] _activeSupports = new string?[ActiveRowCount, SupportSlotCount];
    private readonly string?[,] _passiveSupports = new string?[PassiveRowCount, SupportSlotCount];
    private readonly int[] _activeSkillLevels = new int[ActiveRowCount];
    private readonly int[] _passiveSkillLevels = new int[PassiveRowCount];
    private readonly int[,] _activeSupportLevels = new int[ActiveRowCount, SupportSlotCount];
    private readonly int[,] _passiveSupportLevels = new int[PassiveRowCount, SupportSlotCount];
    private readonly int[,] _activeSupportTiers = new int[ActiveRowCount, SupportSlotCount];
    private readonly int[,] _passiveSupportTiers = new int[PassiveRowCount, SupportSlotCount];
    private readonly double[]?[,] _activeSupportRolls = new double[]?[ActiveRowCount, SupportSlotCount];
    private readonly double[]?[,] _passiveSupportRolls = new double[]?[PassiveRowCount, SupportSlotCount];
    // 枪1（荣光游侠）英雄特性提供的特殊弹药辅助槽（600011 两普通辅助 + 600032 一可装投射物专属华贵/崇高）
    private readonly string?[] _rangerAmmoSupports = new string?[RangerSpecialAmmoSupportRules.TotalSlotCount];
    private readonly int[] _rangerAmmoSupportLevels = new int[RangerSpecialAmmoSupportRules.TotalSlotCount];
    private readonly int[] _rangerAmmoSupportTiers = new int[RangerSpecialAmmoSupportRules.TotalSlotCount];
    private readonly double[]?[] _rangerAmmoSupportRolls = new double[]?[RangerSpecialAmmoSupportRules.TotalSlotCount];
    private string? _firstActiveDefaultSkillId;

    /// <param name="database">技能数据库，缺省为 <see cref="SkillDatabase.Default"/>。</param>
    /// <param name="focusInActiveSlotsUnlocked">
    /// 「主动技能槽位可装备贯注技能」解锁判定（博闻强识，见 <see cref="TalentUnlockRules.AllowsFocusInActiveSlots"/>）；
    /// 由 <see cref="BuildState"/> 传入实时查询天赋状态的委托，缺省恒为未解锁（主动槽只接受主动技能）。
    /// </param>
    public SkillLoadout(SkillDatabase? database = null, Func<bool>? focusInActiveSlotsUnlocked = null)
    {
        _database = database ?? SkillDatabase.Default;
        _focusInActiveSlotsUnlocked = focusInActiveSlotsUnlocked;
        for (int row = 0; row < ActiveRowCount; row++)
        {
            _activeSkillLevels[row] = DefaultSkillLevel;
            for (int slot = 0; slot < SupportSlotCount; slot++)
            {
                _activeSupportLevels[row, slot] = DefaultSkillLevel;
            }
        }

        for (int row = 0; row < PassiveRowCount; row++)
        {
            _passiveSkillLevels[row] = DefaultSkillLevel;
            for (int slot = 0; slot < SupportSlotCount; slot++)
            {
                _passiveSupportLevels[row, slot] = DefaultSkillLevel;
            }
        }

        for (int slot = 0; slot < RangerSpecialAmmoSupportRules.TotalSlotCount; slot++)
        {
            _rangerAmmoSupportLevels[slot] = DefaultSkillLevel;
        }
    }

    /// <summary>
    /// 是否已解锁「主动技能槽位可装备贯注技能」（实时查询：已点出核心天赋「博闻强识」时为 true）；
    /// 未传入解锁判定（如单元测试直接构造）时恒为 false。
    /// </summary>
    public bool FocusInActiveSlotsUnlocked => _focusInActiveSlotsUnlocked?.Invoke() == true;

    /// <summary>某一行当前的主技能 id（<paramref name="isPassive"/> 为 false 时是主动技能槽，true 时是被动技能槽）；未选择时为 null。</summary>
    public string? GetSkill(bool isPassive, int row)
    {
        ValidateRow(isPassive, row);
        return isPassive ? _passiveSkills[row] : _activeSkills[row];
    }

    /// <summary>
    /// 设置某一行的主技能。传非 null id 为选择 / 切换主技能（保留该行已装配的辅助技能）；
    /// 传 <c>null</c> 为清空主技能（<b>连带清空该行全部 5 个辅助技能槽</b>）；
    /// 例外：第 1 主动技能栏（<paramref name="isPassive"/> = false 且 <paramref name="row"/> = 0）设置了
    /// <see cref="FirstActiveDefaultSkillId"/> 时，清空不会留空，而是立即回填该默认技能并保留辅助技能。
    /// 主动行只接受 <see cref="SkillKind.Active"/>，被动行只接受 <see cref="SkillKind.Passive"/>；
    /// 例外（2027-01-02 博闻强识）：已点出核心天赋「博闻强识」（<see cref="FocusInActiveSlotsUnlocked"/> 为 true）时，
    /// 主动行还接受带「贯注」标签的被动技能（含第 1 行核心技能位）；类型不符或 id 不存在时抛 <see cref="ArgumentException"/>。
    /// </summary>
    public void SetSkill(bool isPassive, int row, string? skillId)
    {
        ValidateRow(isPassive, row);
        if (skillId is null && !isPassive && row == 0 && _firstActiveDefaultSkillId is not null)
        {
            skillId = _firstActiveDefaultSkillId;
        }

        if (skillId is not null)
        {
            Skill? skill = _database.Find(skillId)
                ?? throw new ArgumentException($"技能库中不存在技能：{skillId}", nameof(skillId));
            if (isPassive)
            {
                if (skill.Kind != SkillKind.Passive)
                {
                    throw new ArgumentException($"被动技能槽只能放被动技能，不能放「{skill.Name}」（{skill.KindTag}）。", nameof(skillId));
                }
            }
            else if (!TalentUnlockRules.CanEquipInActiveSlot(skill, FocusInActiveSlotsUnlocked))
            {
                // 2027-01-02 博闻强识：点出「博闻强识」后主动技能槽（含核心技能位）可装备贯注被动技能
                string message = TalentUnlockRules.IsFocusSkill(skill)
                    ? $"主动技能槽装备贯注技能「{skill.Name}」需点出天赋「{TalentUnlockRules.BroadKnowledgeName}」"
                      + $"（{TalentUnlockRules.AllowFocusInActiveSlotsText}），当前未点出。"
                    : $"主动技能槽只能放主动技能，不能放「{skill.Name}」（{skill.KindTag}）。";
                throw new ArgumentException(message, nameof(skillId));
            }
        }

        if (isPassive)
        {
            _passiveSkills[row] = skillId;
            _passiveSkillLevels[row] = DefaultSkillLevel;
            if (skillId is null)
            {
                for (int slot = 0; slot < SupportSlotCount; slot++)
                {
                    _passiveSupports[row, slot] = null;
                    _passiveSupportLevels[row, slot] = DefaultSkillLevel;
                    _passiveSupportTiers[row, slot] = DefaultSupportTier;
                    _passiveSupportRolls[row, slot] = null;
                }
            }
        }
        else
        {
            _activeSkills[row] = skillId;
            _activeSkillLevels[row] = DefaultSkillLevel;
            if (skillId is null)
            {
                for (int slot = 0; slot < SupportSlotCount; slot++)
                {
                    _activeSupports[row, slot] = null;
                    _activeSupportLevels[row, slot] = DefaultSkillLevel;
                    _activeSupportTiers[row, slot] = DefaultSupportTier;
                    _activeSupportRolls[row, slot] = null;
                }
            }
        }

        // 切换主技能时保留仍然兼容的辅助技能，并移除不再兼容的辅助（华贵 / 崇高与页面标签规则同理）。
        if (skillId is not null)
        {
            PruneIncompatibleSupports(isPassive, row, _database.Find(skillId)!);
        }
    }

    /// <summary>
    /// 未解锁「主动技能槽位可装备贯注技能」（未点出「博闻强识」）时，清空主动技能行里的贯注被动技能：
    /// 连带清空该行 5 个辅助槽；第 1 主动栏按 <see cref="SetSkill"/> 规则回填默认技能并清理不兼容辅助。
    /// 返回是否发生了清空。由 <see cref="BuildState.NotifyTalentsChanged"/> 在天赋核心选择变化后调用。
    /// </summary>
    public bool RemoveFocusFromActiveSlotsIfLocked()
    {
        if (FocusInActiveSlotsUnlocked)
        {
            return false;
        }

        bool changed = false;
        for (int row = 0; row < ActiveRowCount; row++)
        {
            string? id = _activeSkills[row];
            if (id is null)
            {
                continue;
            }

            if (!TalentUnlockRules.IsFocusSkill(_database.Find(id)))
            {
                continue;
            }

            SetSkill(false, row, null);
            changed = true;
        }

        return changed;
    }

    private void PruneIncompatibleSupports(bool isPassive, int row, Skill mainSkill)
    {
        string?[,] supports = isPassive ? _passiveSupports : _activeSupports;
        int[,] levels = isPassive ? _passiveSupportLevels : _activeSupportLevels;
        int[,] tiers = isPassive ? _passiveSupportTiers : _activeSupportTiers;
        double[]?[,] rolls = isPassive ? _passiveSupportRolls : _activeSupportRolls;
        for (int slot = 0; slot < SupportSlotCount; slot++)
        {
            string? supportId = supports[row, slot];
            if (supportId is null)
            {
                continue;
            }

            Skill? support = _database.Find(supportId);
            if (support is not null && SkillSupportRules.CanEquipInSlot(mainSkill, support, slot))
            {
                continue;
            }

            supports[row, slot] = null;
            levels[row, slot] = DefaultSkillLevel;
            tiers[row, slot] = DefaultSupportTier;
            rolls[row, slot] = null;
        }
    }

    /// <summary>第 1 主动技能栏的固定默认技能 id（未设置时为 null，清空行为回退为空槽）。</summary>
    public string? FirstActiveDefaultSkillId => _firstActiveDefaultSkillId;

    /// <summary>
    /// 设置第 1 主动技能栏的固定默认技能 id（必须为已存在的主动技能，否则抛 <see cref="ArgumentException"/>）。
    /// <paramref name="applyNow"/> 为 true 时立即把该默认技能写入第 1 主动栏（等级重置为 20，保留该行辅助技能）；
    /// 之后通过 <see cref="SetSkill"/> 传 null 清空第 1 主动栏时会自动回填此默认技能而不留空。
    /// </summary>
    public void SetFirstActiveDefaultSkill(string skillId, bool applyNow = true)
    {
        ArgumentNullException.ThrowIfNull(skillId);
        Skill skill = _database.Find(skillId)
            ?? throw new ArgumentException($"技能库中不存在技能：{skillId}", nameof(skillId));
        if (skill.Kind != SkillKind.Active)
        {
            throw new ArgumentException($"第 1 主动栏默认技能只能是主动技能，「{skill.Name}」是{skill.KindTag}技能。", nameof(skillId));
        }

        _firstActiveDefaultSkillId = skillId;
        if (applyNow)
        {
            SetSkill(false, 0, skillId);
        }
    }

    /// <summary>某一行主技能当前等级（未选择技能时返回默认 20 级；已选技能等级始终在 1 ~ MaxLevel 内）。</summary>
    public int GetSkillLevel(bool isPassive, int row)
    {
        ValidateRow(isPassive, row);
        return isPassive ? _passiveSkillLevels[row] : _activeSkillLevels[row];
    }

    /// <summary>设置某一行主技能等级：夹到 1 ~ 该技能 MaxLevel（主动 21、被动 40）；该槽位未选择技能时抛 <see cref="InvalidOperationException"/>。</summary>
    public void SetSkillLevel(bool isPassive, int row, int level)
    {
        string skillId = GetSkill(isPassive, row)
            ?? throw new InvalidOperationException($"该{(isPassive ? "被动" : "主动")}技能槽尚未选择技能，不能设置技能等级。");
        Skill skill = _database.Find(skillId)!;
        int clamped = Math.Clamp(level, 1, skill.MaxLevel);
        if (isPassive)
        {
            _passiveSkillLevels[row] = clamped;
        }
        else
        {
            _activeSkillLevels[row] = clamped;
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
    /// 放主动 / 被动技能、id 不存在、不兼容当前主技能、专属辅助槽位不符（华贵第 3 槽 / 崇高第 5 槽），
    /// 或该辅助技能已在本组其他辅助槽中使用时抛 <see cref="ArgumentException"/>。
    /// </summary>
    public void SetSupport(bool isPassive, int row, int slot, string? skillId)
    {
        ValidateRow(isPassive, row);
        ValidateSlot(slot);
        Skill? assignedSkill = null;
        if (skillId is not null)
        {
            Skill? skill = _database.Find(skillId)
                ?? throw new ArgumentException($"技能库中不存在技能：{skillId}", nameof(skillId));
            assignedSkill = skill;
            if (skill.Kind != SkillKind.Support)
            {
                throw new ArgumentException(
                    $"辅助技能槽只能放辅助技能，不能放「{skill.Name}」（{skill.KindTag}）。",
                    nameof(skillId));
            }

            string? mainSkillIdForCompatibility = GetSkill(isPassive, row);
            if (mainSkillIdForCompatibility is not null)
            {
                Skill mainSkill = _database.Find(mainSkillIdForCompatibility)
                    ?? throw new InvalidOperationException($"技能库中不存在当前主技能：{mainSkillIdForCompatibility}");
                if (!SkillSupportRules.CanSupport(mainSkill, skill))
                {
                    throw new ArgumentException(
                        $"辅助技能「{skill.Name}」不能辅助当前{(isPassive ? "被动" : "主动")}技能「{mainSkill.Name}」。",
                        nameof(skillId));
                }

                if (!SkillSupportRules.CanEquipInSlot(mainSkill, skill, slot))
                {
                    throw new ArgumentException(
                        $"专属辅助技能「{skill.Name}」仅限装备在第 {SkillSupportRules.RequiredSlotNumber(skill)} 个辅助技能槽位（当前为第 {slot + 1} 个）。",
                        nameof(skillId));
                }
            }

            for (int other = 0; other < SupportSlotCount; other++)
            {
                if (other != slot && string.Equals(GetSupport(isPassive, row, other), skillId, StringComparison.Ordinal))
                {
                    throw new ArgumentException(
                        $"同一组技能中不能重复使用相同的辅助技能：「{skill.Name}」已在本组第 {other + 1} 个辅助槽中。",
                        nameof(skillId));
                }
            }
        }

        if (isPassive)
        {
            _passiveSupports[row, slot] = skillId;
            _passiveSupportLevels[row, slot] = DefaultLevelFor(assignedSkill);
            _passiveSupportTiers[row, slot] = DefaultSupportTier;
            _passiveSupportRolls[row, slot] = null;
        }
        else
        {
            _activeSupports[row, slot] = skillId;
            _activeSupportLevels[row, slot] = DefaultLevelFor(assignedSkill);
            _activeSupportTiers[row, slot] = DefaultSupportTier;
            _activeSupportRolls[row, slot] = null;
        }
    }

    /// <summary>已装配辅助的默认等级：专属辅助（华贵 / 崇高）为 Lv.5，其余辅助为 Lv.20。</summary>
    public static int DefaultLevelFor(Skill? skill)
        => skill is { IsSpecialSupport: true } ? SkillRules.SpecialSupportDefaultLevel : DefaultSkillLevel;

    /// <summary>某一行第 <paramref name="slot"/> 个辅助槽当前技能等级（未选择时为默认 20 级）。</summary>
    public int GetSupportLevel(bool isPassive, int row, int slot)
    {
        ValidateRow(isPassive, row);
        ValidateSlot(slot);
        return isPassive ? _passiveSupportLevels[row, slot] : _activeSupportLevels[row, slot];
    }

    /// <summary>设置辅助槽技能等级：夹到 1 ~ 该辅助技能 MaxLevel（40）；该槽位未选择技能时抛 <see cref="InvalidOperationException"/>。</summary>
    public void SetSupportLevel(bool isPassive, int row, int slot, int level)
    {
        string skillId = GetSupport(isPassive, row, slot)
            ?? throw new InvalidOperationException("该辅助技能槽尚未选择技能，不能设置技能等级。");
        Skill skill = _database.Find(skillId)!;
        int clamped = Math.Clamp(level, 1, skill.MaxLevel);
        if (isPassive)
        {
            _passiveSupportLevels[row, slot] = clamped;
        }
        else
        {
            _activeSupportLevels[row, slot] = clamped;
        }
    }

    /// <summary>
    /// 某一行第 <paramref name="slot"/> 个辅助槽当前专属辅助的 Tier 档位（0 最好；普通辅助无档位，固定返回 0）。
    /// </summary>
    public int GetSupportTier(bool isPassive, int row, int slot)
    {
        ValidateRow(isPassive, row);
        ValidateSlot(slot);
        return isPassive ? _passiveSupportTiers[row, slot] : _activeSupportTiers[row, slot];
    }

    /// <summary>
    /// 设置辅助槽专属辅助（华贵 / 崇高）的 Tier 档位：夹到该辅助技能实际收录的 Tier 范围（如华贵 2 ~ 0、触媒 3 ~ 0）；
    /// 该槽位未选择技能时抛 <see cref="InvalidOperationException"/>；普通辅助（无 Tier 文本）仅允许设为 0。
    /// </summary>
    public void SetSupportTier(bool isPassive, int row, int slot, int tier)
    {
        ValidateRow(isPassive, row);
        ValidateSlot(slot);
        string skillId = GetSupport(isPassive, row, slot)
            ?? throw new InvalidOperationException("该辅助技能槽尚未选择技能，不能设置 Tier 档位。");
        Skill skill = _database.Find(skillId)!;
        int minTier = skill.HasTierTexts ? skill.TierTexts[0].Tier : 0;
        int maxTier = skill.HasTierTexts ? skill.MaxTier : 0;
        int clamped = skill.HasTierTexts ? Math.Clamp(tier, minTier, maxTier) : 0;
        if (isPassive)
        {
            _passiveSupportTiers[row, slot] = clamped;
            _passiveSupportRolls[row, slot] = null;
        }
        else
        {
            _activeSupportTiers[row, slot] = clamped;
            _activeSupportRolls[row, slot] = null;
        }
    }

    /// <summary>
    /// 某一行第 <paramref name="slot"/> 个辅助槽当前 Tier 档位文本各数值区间的 roll 比例（与
    /// <see cref="SkillTierRoll.ExtractRanges"/> 返回的区间顺序一一对应；未设置时为空，表示全部满值）。
    /// </summary>
    public IReadOnlyList<double> GetSupportRolls(bool isPassive, int row, int slot)
    {
        ValidateRow(isPassive, row);
        ValidateSlot(slot);
        double[]? stored = isPassive ? _passiveSupportRolls[row, slot] : _activeSupportRolls[row, slot];
        return stored is null ? Array.Empty<double>() : stored;
    }

    /// <summary>
    /// 设置辅助槽 Tier 档位文本各数值区间的 roll 比例（0 = 下限，1 = 上限）：每项夹到 [0, 1]；
    /// 传空表示恢复全部满值；该槽位未选择技能时抛 <see cref="InvalidOperationException"/>。
    /// </summary>
    public void SetSupportRolls(bool isPassive, int row, int slot, IReadOnlyList<double>? ratios)
    {
        ValidateRow(isPassive, row);
        ValidateSlot(slot);
        _ = GetSupport(isPassive, row, slot)
            ?? throw new InvalidOperationException("该辅助技能槽尚未选择技能，不能设置 roll 值。");
        double[]? stored = ratios is { Count: > 0 }
            ? ratios.Select(r => double.IsNaN(r) ? 1.0 : Math.Clamp(r, 0.0, 1.0)).ToArray()
            : null;
        if (isPassive)
        {
            _passiveSupportRolls[row, slot] = stored;
        }
        else
        {
            _activeSupportRolls[row, slot] = stored;
        }
    }

    /// <summary>
    /// 把全部已装配技能（主动 / 被动主技能 + 全部辅助槽）统一设置为指定等级（2026-12-31 用户口径：快捷 20 / 21 级）。
    /// 空槽位不动；每项等级各自夹到 1 ~ 该技能 MaxLevel（主动 21、被动 / 辅助 40）。
    /// </summary>
    public void SetAllLevels(int level)
    {
        for (int row = 0; row < ActiveRowCount; row++)
        {
            if (_activeSkills[row] is not null)
            {
                SetSkillLevel(false, row, level);
            }

            for (int slot = 0; slot < SupportSlotCount; slot++)
            {
                if (_activeSupports[row, slot] is not null)
                {
                    SetSupportLevel(false, row, slot, level);
                }
            }
        }

        for (int row = 0; row < PassiveRowCount; row++)
        {
            if (_passiveSkills[row] is not null)
            {
                SetSkillLevel(true, row, level);
            }

            for (int slot = 0; slot < SupportSlotCount; slot++)
            {
                if (_passiveSupports[row, slot] is not null)
                {
                    SetSupportLevel(true, row, slot, level);
                }
            }
        }
    }

    /// <summary>
    /// 判断某个辅助技能是否已在本组（同一行）的其他辅助槽中使用（用于选择弹窗标记不可重复选择）。
    /// <paramref name="exceptSlot"/> 指定要忽略的槽位（通常是当前正在编辑的槽位本身）。
    /// </summary>
    public bool IsSupportInRow(bool isPassive, int row, string? supportId, int? exceptSlot = null)
    {
        ValidateRow(isPassive, row);
        if (exceptSlot is int ignored)
        {
            ValidateSlot(ignored);
        }

        if (string.IsNullOrEmpty(supportId))
        {
            return false;
        }

        for (int slot = 0; slot < SupportSlotCount; slot++)
        {
            if (slot == exceptSlot)
            {
                continue;
            }

            if (string.Equals(GetSupport(isPassive, row, slot), supportId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>某类技能行 5 个辅助槽的能量值（主动：0 / 10 / 15 / 50 / 100；被动：10 / 10 / 15 / 50 / 100）。</summary>
    public static IReadOnlyList<int> SupportEnergyCosts(bool isPassive) => isPassive ? PassiveEnergyCosts : ActiveEnergyCosts;

    /// <summary>某一行第 <paramref name="slot"/> 个辅助槽的能量值（按主动 / 被动行取对应表）。</summary>
    public static int SupportEnergyCost(bool isPassive, int slot)
    {
        ValidateSlot(slot);
        return (isPassive ? PassiveEnergyCosts : ActiveEnergyCosts)[slot];
    }

    /// <summary>当前已装配的辅助技能提供的总能量（各已占用辅助槽位的能量值之和；空槽位不计）。</summary>
    public int EnergyUsed
    {
        get
        {
            int total = 0;
            for (int row = 0; row < ActiveRowCount; row++)
            {
                for (int slot = 0; slot < SupportSlotCount; slot++)
                {
                    if (_activeSupports[row, slot] is not null)
                    {
                        total += ActiveEnergyCosts[slot];
                    }
                }
            }

            for (int row = 0; row < PassiveRowCount; row++)
            {
                for (int slot = 0; slot < SupportSlotCount; slot++)
                {
                    if (_passiveSupports[row, slot] is not null)
                    {
                        total += PassiveEnergyCosts[slot];
                    }
                }
            }

            return total;
        }
    }

    // ==================== 枪1 特性特殊弹药辅助槽 ====================

    /// <summary>枪1 特殊弹药槽 <paramref name="slot"/> 的辅助技能 id（0 ~ 2）；未选择时为 null。</summary>
    public string? GetRangerAmmoSupport(int slot)
    {
        ValidateRangerAmmoSlot(slot);
        return _rangerAmmoSupports[slot];
    }

    /// <summary>
    /// 设置枪1 特殊弹药槽的辅助技能（传 null 清空）。只接受可辅助某一个投射物技能的辅助；
    /// 前 2 槽（弹药专家）仅限普通辅助，第 3 槽（有备无患）还可放投射物专属华贵 / 崇高辅助；
    /// 3 个特殊弹药槽之间不可重复选择同一辅助。
    /// </summary>
    public void SetRangerAmmoSupport(int slot, string? skillId)
    {
        ValidateRangerAmmoSlot(slot);
        Skill? assignedSkill = null;
        if (skillId is not null)
        {
            Skill skill = _database.Find(skillId)
                ?? throw new ArgumentException($"技能库中不存在技能：{skillId}", nameof(skillId));
            if (!RangerSpecialAmmoSupportRules.IsEligible(slot, skill, _database))
            {
                throw new ArgumentException(
                    $"辅助技能「{skill.Name}」不能装配在{RangerSpecialAmmoSupportRules.SlotTitle(slot)}：该槽位只能放"
                    + (RangerSpecialAmmoSupportRules.KindOf(slot) == RangerSpecialAmmoSlotKind.NormalOnly ? "普通辅助，" : "普通辅助或投射物专属华贵 / 崇高辅助，")
                    + "且须能辅助某一个投射物技能。",
                    nameof(skillId));
            }

            for (int other = 0; other < RangerSpecialAmmoSupportRules.TotalSlotCount; other++)
            {
                if (other != slot && string.Equals(_rangerAmmoSupports[other], skillId, StringComparison.Ordinal))
                {
                    throw new ArgumentException(
                        $"特殊弹药槽中不能重复使用相同的辅助技能：「{skill.Name}」已在{RangerSpecialAmmoSupportRules.SlotTitle(other)}。",
                        nameof(skillId));
                }
            }

            assignedSkill = skill;
        }

        _rangerAmmoSupports[slot] = skillId;
        _rangerAmmoSupportLevels[slot] = DefaultLevelFor(assignedSkill);
        _rangerAmmoSupportTiers[slot] = DefaultSupportTier;
        _rangerAmmoSupportRolls[slot] = null;
    }

    /// <summary>枪1 特殊弹药槽当前辅助等级（未选择时为默认 20 级）。</summary>
    public int GetRangerAmmoSupportLevel(int slot)
    {
        ValidateRangerAmmoSlot(slot);
        return _rangerAmmoSupportLevels[slot];
    }

    /// <summary>设置枪1 特殊弹药槽辅助等级：夹到 1 ~ 该辅助 MaxLevel。</summary>
    public void SetRangerAmmoSupportLevel(int slot, int level)
    {
        string skillId = GetRangerAmmoSupport(slot)
            ?? throw new InvalidOperationException("该特殊弹药槽尚未选择技能，不能设置技能等级。");
        Skill skill = _database.Find(skillId)!;
        _rangerAmmoSupportLevels[slot] = Math.Clamp(level, 1, skill.MaxLevel);
    }

    /// <summary>枪1 特殊弹药槽当前专属辅助 Tier 档位（0 最好；普通辅助固定 0）。</summary>
    public int GetRangerAmmoSupportTier(int slot)
    {
        ValidateRangerAmmoSlot(slot);
        return _rangerAmmoSupportTiers[slot];
    }

    /// <summary>设置枪1 特殊弹药槽专属辅助 Tier 档位。</summary>
    public void SetRangerAmmoSupportTier(int slot, int tier)
    {
        ValidateRangerAmmoSlot(slot);
        string skillId = GetRangerAmmoSupport(slot)
            ?? throw new InvalidOperationException("该特殊弹药槽尚未选择技能，不能设置 Tier 档位。");
        Skill skill = _database.Find(skillId)!;
        int minTier = skill.HasTierTexts ? skill.TierTexts[0].Tier : 0;
        int maxTier = skill.HasTierTexts ? skill.MaxTier : 0;
        _rangerAmmoSupportTiers[slot] = skill.HasTierTexts ? Math.Clamp(tier, minTier, maxTier) : 0;
        _rangerAmmoSupportRolls[slot] = null;
    }

    /// <summary>枪1 特殊弹药槽当前 Tier 档位文本各数值区间的 roll 比例（空 = 全部满值）。</summary>
    public IReadOnlyList<double> GetRangerAmmoSupportRolls(int slot)
    {
        ValidateRangerAmmoSlot(slot);
        double[]? stored = _rangerAmmoSupportRolls[slot];
        return stored is null ? Array.Empty<double>() : stored;
    }

    /// <summary>设置枪1 特殊弹药槽 Tier 档位文本各数值区间的 roll 比例。</summary>
    public void SetRangerAmmoSupportRolls(int slot, IReadOnlyList<double>? ratios)
    {
        ValidateRangerAmmoSlot(slot);
        _ = GetRangerAmmoSupport(slot)
            ?? throw new InvalidOperationException("该特殊弹药槽尚未选择技能，不能设置 roll 值。");
        _rangerAmmoSupportRolls[slot] = ratios is { Count: > 0 }
            ? ratios.Select(r => double.IsNaN(r) ? 1.0 : Math.Clamp(r, 0.0, 1.0)).ToArray()
            : null;
    }

    /// <summary>某辅助是否已在其他特殊弹药槽使用（用于选择弹窗标记不可重复）。</summary>
    public bool IsRangerAmmoSupportUsed(int slot, string? supportId)
    {
        ValidateRangerAmmoSlot(slot);
        if (string.IsNullOrEmpty(supportId))
        {
            return false;
        }

        for (int other = 0; other < RangerSpecialAmmoSupportRules.TotalSlotCount; other++)
        {
            if (other != slot && string.Equals(_rangerAmmoSupports[other], supportId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>清空全部枪1 特殊弹药辅助槽（导入配置时先清空）。</summary>
    public void ClearRangerAmmoSupports()
    {
        for (int slot = 0; slot < RangerSpecialAmmoSupportRules.TotalSlotCount; slot++)
        {
            SetRangerAmmoSupport(slot, null);
        }
    }

    private static void ValidateRangerAmmoSlot(int slot)
    {
        if (slot < 0 || slot >= RangerSpecialAmmoSupportRules.TotalSlotCount)
        {
            throw new ArgumentOutOfRangeException(nameof(slot), slot,
                $"枪1 特殊弹药槽序号应在 0 ~ {RangerSpecialAmmoSupportRules.TotalSlotCount - 1} 之间。");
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
