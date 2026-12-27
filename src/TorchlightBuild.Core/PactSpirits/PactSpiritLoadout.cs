namespace TorchlightBuild.Core.PactSpirits;

/// <summary>
/// 一个战斗契灵槽位：战斗契灵 + 安装在其上的命运。
/// 只要槽位上安装了任意命运，该契灵原本的属性与契约点加成就被抵消（IsOffset）。
/// </summary>
public sealed class PactSpiritSlot
{
    private readonly List<DestinyDefinition> _destinies = new();

    internal PactSpiritSlot(int index)
    {
        Index = index;
    }

    /// <summary>槽位序号（0 ~ 2）。</summary>
    public int Index { get; }

    /// <summary>当前装备的战斗契灵；空槽位为 <c>null</c>。</summary>
    public PactSpiritDefinition? PactSpirit { get; internal set; }

    /// <summary>是否为空槽位。</summary>
    public bool IsEmpty => PactSpirit is null;

    /// <summary>槽位显示名（槽位 1 / 2 / 3）。</summary>
    public string DisplayName => "槽位 " + (Index + 1);

    /// <summary>安装在该契灵上的命运（按安装顺序）。</summary>
    public IReadOnlyList<DestinyDefinition> Destinies => _destinies;

    /// <summary>已安装命运数量。</summary>
    public int DestinyCount => _destinies.Count;

    /// <summary>是否安装了命运。</summary>
    public bool HasDestinies => _destinies.Count > 0;

    /// <summary>是否已抵消该契灵原本的属性与契约点加成（有战斗契灵且安装了命运）。</summary>
    public bool IsOffset => PactSpirit is not null && _destinies.Count > 0;

    /// <summary>未被命运抵消时贡献的契约点；安装命运后归零。</summary>
    public int ContractPointBonus => IsOffset ? 0 : PactSpirit?.AdvanceUnlockPoints ?? 0;

    internal void AddDestiny(DestinyDefinition destiny) => _destinies.Add(destiny);

    internal bool RemoveDestinyAt(int destinyIndex)
    {
        if (destinyIndex < 0 || destinyIndex >= _destinies.Count)
        {
            return false;
        }

        _destinies.RemoveAt(destinyIndex);
        return true;
    }

    internal void ClearDestinies() => _destinies.Clear();
}

/// <summary>一个槽位上已安装的命运（带槽位信息，便于界面汇总）。</summary>
public sealed class InstalledDestiny
{
    internal InstalledDestiny(PactSpiritSlot slot, DestinyDefinition destiny, int indexInSlot, bool isActive)
    {
        SlotIndex = slot.Index;
        SlotDisplayName = slot.DisplayName;
        Destiny = destiny;
        IndexInSlot = indexInSlot;
        IsActive = isActive;
    }

    public int SlotIndex { get; }

    public string SlotDisplayName { get; }

    public DestinyDefinition Destiny { get; }

    public int IndexInSlot { get; }

    /// <summary>双生天命需全局安装 2 个相同条目才激活；普通命运视为激活。</summary>
    public bool IsActive { get; }
}

/// <summary>
/// 角色当前结契的战斗契灵（最多 3 个），以及安装在它们上面的命运。
/// 命运占用资格：小型 9 / 中型 4 / 天命（含双生天命）5；未定宿命独立 1 个。
/// </summary>
public sealed class PactSpiritLoadout
{
    /// <summary>最多可同时结契的战斗契灵数量（3）。</summary>
    public const int MaxBattleSlots = 3;

    private readonly PactSpiritSlot[] _battleSlots;

    public PactSpiritLoadout(int maxBattleSlots = MaxBattleSlots)
    {
        if (maxBattleSlots < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(maxBattleSlots), maxBattleSlots, "战斗契灵至少需要 1 个槽位。");
        }

        _battleSlots = new PactSpiritSlot[maxBattleSlots];
        for (int i = 0; i < _battleSlots.Length; i++)
        {
            _battleSlots[i] = new PactSpiritSlot(i);
        }
    }

    /// <summary>战斗契灵槽位（按顺序）。</summary>
    public IReadOnlyList<PactSpiritSlot> BattleSlots => _battleSlots;

    /// <summary>槽位数（默认 3）。</summary>
    public int SlotCount => _battleSlots.Length;

    /// <summary>已装入的战斗契灵数量。</summary>
    public int Count => _battleSlots.Count(slot => !slot.IsEmpty);

    /// <summary>当前已经选择的战斗契灵（按槽位顺序）。</summary>
    public IReadOnlyList<PactSpiritDefinition> BattlePactspirits
        => _battleSlots.Where(slot => !slot.IsEmpty).Select(slot => slot.PactSpirit!).ToList();

    /// <summary>当前生效的契约点加成（稀有 +1 / 传奇 +2；被命运抵消的槽位归零）。</summary>
    public int ActiveContractPointBonus => _battleSlots.Sum(slot => slot.ContractPointBonus);

    /// <summary>所有槽位上已安装的命运（按槽位、安装顺序）。</summary>
    public IReadOnlyList<InstalledDestiny> InstalledDestinies
    {
        get
        {
            var result = new List<InstalledDestiny>();
            foreach (PactSpiritSlot slot in _battleSlots)
            {
                for (int i = 0; i < slot.Destinies.Count; i++)
                {
                    DestinyDefinition destiny = slot.Destinies[i];
                    result.Add(new InstalledDestiny(slot, destiny, i, IsDestinyActive(destiny)));
                }
            }

            return result;
        }
    }

    public int SmallDestinyCount => CountDestinies(DestinySlotGroup.Small);

    public int MediumDestinyCount => CountDestinies(DestinySlotGroup.Medium);

    /// <summary>天命资格占用数（包含双生天命）。</summary>
    public int KismetDestinyCount => CountDestinies(DestinySlotGroup.Kismet);

    public int UndeterminedDestinyCount => CountDestinies(DestinySlotGroup.Undetermined);

    /// <summary>
    /// 设置指定槽位的战斗契灵；<paramref name="spirit"/> 为 <c>null</c> 时清空槽位。
    /// 传入掉落契灵会抛出 <see cref="ArgumentException"/>；替换或清空战斗契灵会同时清空该槽位的命运。
    /// </summary>
    public bool SetBattle(int slotIndex, PactSpiritDefinition? spirit)
    {
        if (slotIndex < 0 || slotIndex >= _battleSlots.Length)
        {
            return false;
        }

        if (spirit is not null && !spirit.IsBattle)
        {
            throw new ArgumentException("掉落契灵只能查看数据，不能放入战斗契灵槽位。", nameof(spirit));
        }

        PactSpiritSlot slot = _battleSlots[slotIndex];
        if (ReferenceEquals(slot.PactSpirit, spirit))
        {
            return false;
        }

        slot.PactSpirit = spirit;
        slot.ClearDestinies();
        return true;
    }

    /// <summary>清空指定战斗契灵槽位（同时清空该槽位的命运）；原本为空时返回 false。</summary>
    public bool ClearBattle(int slotIndex) => SetBattle(slotIndex, null);

    /// <summary>清空全部战斗契灵槽位。</summary>
    public void Clear()
    {
        foreach (PactSpiritSlot slot in _battleSlots)
        {
            slot.PactSpirit = null;
            slot.ClearDestinies();
        }
    }

    /// <summary>检查某槽位能否安装指定命运；不可安装时给出原因。</summary>
    public bool CanInstallDestiny(int slotIndex, DestinyDefinition destiny, out string? reason)
    {
        reason = null;
        if (destiny is null)
        {
            reason = "命运不能为空。";
            return false;
        }

        if (slotIndex < 0 || slotIndex >= _battleSlots.Length)
        {
            reason = "契灵槽位无效。";
            return false;
        }

        PactSpiritSlot slot = _battleSlots[slotIndex];
        if (slot.PactSpirit is null)
        {
            reason = "请先为该槽位选择战斗契灵。";
            return false;
        }

        DestinySlotGroup group = destiny.SlotGroup;
        int count = CountDestinies(group);
        int limit = group.Limit();
        if (count >= limit)
        {
            reason = $"{group.DisplayName()}安装资格已满（{count}/{limit}）。";
            return false;
        }

        return true;
    }

    /// <summary>安装命运；成功返回 true。</summary>
    public bool InstallDestiny(int slotIndex, DestinyDefinition destiny)
        => InstallDestiny(slotIndex, destiny, out _);

    /// <summary>安装命运；失败时通过 <paramref name="reason"/> 返回原因。</summary>
    public bool InstallDestiny(int slotIndex, DestinyDefinition destiny, out string? reason)
    {
        if (!CanInstallDestiny(slotIndex, destiny, out reason))
        {
            return false;
        }

        _battleSlots[slotIndex].AddDestiny(destiny);
        return true;
    }

    /// <summary>移除指定槽位的第 <paramref name="destinyIndex"/> 个命运。</summary>
    public bool RemoveDestiny(int slotIndex, int destinyIndex)
    {
        if (slotIndex < 0 || slotIndex >= _battleSlots.Length)
        {
            return false;
        }

        return _battleSlots[slotIndex].RemoveDestinyAt(destinyIndex);
    }

    /// <summary>清空指定槽位的全部命运。</summary>
    public bool ClearDestinies(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= _battleSlots.Length)
        {
            return false;
        }

        PactSpiritSlot slot = _battleSlots[slotIndex];
        if (!slot.HasDestinies)
        {
            return false;
        }

        slot.ClearDestinies();
        return true;
    }

    /// <summary>统计某类命运占用资格的数量（双生天命归入天命资格）。</summary>
    public int CountDestinies(DestinySlotGroup group)
        => _battleSlots.Sum(slot => slot.Destinies.Count(destiny => destiny.SlotGroup == group));

    /// <summary>统计某个命运在所有战斗契灵上的安装数量（用于双生天命激活判断）。</summary>
    public int CountDestiny(DestinyDefinition destiny)
    {
        ArgumentNullException.ThrowIfNull(destiny);
        return _battleSlots.Sum(slot => slot.Destinies.Count(item => item.Id == destiny.Id));
    }

    /// <summary>双生天命需要同时安装 2 个相同条目才激活；普通命运始终视为激活。</summary>
    public bool IsDestinyActive(DestinyDefinition destiny)
    {
        ArgumentNullException.ThrowIfNull(destiny);
        return !destiny.IsDualKismet || CountDestiny(destiny) >= 2;
    }
}
