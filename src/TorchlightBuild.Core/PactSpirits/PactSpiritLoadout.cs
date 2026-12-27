namespace TorchlightBuild.Core.PactSpirits;

/// <summary>一个战斗契灵槽位；后续命运系统会在同一槽位上挂载命运并抵消原契灵属性。</summary>
public sealed class PactSpiritSlot
{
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

    /// <summary>当前槽位贡献的契约点（安装命运后会变为 0；由 <see cref="PactSpiritLoadout"/> 统一计算）。</summary>
    public int ContractPointBonus => PactSpirit?.AdvanceUnlockPoints ?? 0;
}

/// <summary>
/// 角色当前结契的战斗契灵（最多 3 个）。
/// 掉落契灵只作数据录入，不进入本配置。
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

    /// <summary>当前生效的契约点加成（稀有 +1 / 传奇 +2；命运抵消后不计）。</summary>
    public int ActiveContractPointBonus => _battleSlots.Sum(slot => slot.ContractPointBonus);

    /// <summary>
    /// 设置指定槽位的战斗契灵；<paramref name="spirit"/> 为 <c>null</c> 时清空槽位。
    /// 传入掉落契灵会抛出 <see cref="ArgumentException"/>。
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

        if (ReferenceEquals(_battleSlots[slotIndex].PactSpirit, spirit))
        {
            return false;
        }

        _battleSlots[slotIndex].PactSpirit = spirit;
        return true;
    }

    /// <summary>清空指定战斗契灵槽位；原本为空时返回 false。</summary>
    public bool ClearBattle(int slotIndex) => SetBattle(slotIndex, null);

    /// <summary>清空全部战斗契灵槽位。</summary>
    public void Clear()
    {
        foreach (PactSpiritSlot slot in _battleSlots)
        {
            slot.PactSpirit = null;
        }
    }
}
