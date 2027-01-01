namespace TorchlightBuild.Core.PactSpirits;

/// <summary>命运在契约盘上的安装位置类型。</summary>
public enum DestinyInstallLocationKind
{
    InnerNode,
    MiddleNode,
    UndeterminedFateSlot,
    ExtraFateSlot,
}

/// <summary>
/// 一个战斗契灵槽位：战斗契灵 + 安装在其契约盘上的命运。
/// 小型命运替换内环节点，中型命运（含天命 / 双生天命）替换中环节点；外环节点永久生效。
/// 未定宿命槽位与未定宿命提供的 5 个额外命运槽位是额外的安置位置。
/// </summary>
public sealed class PactSpiritSlot
{
    private readonly Dictionary<int, DestinyDefinition> _nodeDestinies = new();
    private readonly List<DestinyDefinition?> _extraFateSlots = new();
    private DestinyDefinition? _undeterminedFate;

    internal PactSpiritSlot(int index)
    {
        Index = index;
    }

    /// <summary>槽位序号（0 ~ 2）。</summary>
    public int Index { get; }

    /// <summary>当前装备的战斗契灵；空槽位为 <c>null</c>。</summary>
    public PactSpiritDefinition? PactSpirit { get; internal set; }

    private int _level = PactSpiritLevelRules.DefaultLevel;

    /// <summary>契灵等级（1~6 级，默认 6 级）；不同等级外环属性不同，按 tlidb「升阶奖励」表逐级累计生效。</summary>
    public int Level
    {
        get => _level;
        set => _level = PactSpiritLevelRules.Clamp(value);
    }

    public bool IsEmpty => PactSpirit is null;

    public string DisplayName => "槽位 " + (Index + 1);

    /// <summary>安装在增益节点上的命运，键为节点 Index（小型→内环，中型→中环；外环不可替换）。</summary>
    public IReadOnlyDictionary<int, DestinyDefinition> NodeDestinies => _nodeDestinies;

    /// <summary>未定宿命槽位上安装的命运（只能为未定宿命）。</summary>
    public DestinyDefinition? UndeterminedFate => _undeterminedFate;

    /// <summary>未定宿命提供的 5 个额外命运槽位（安装未定宿命后才存在，空槽为 null）。</summary>
    public IReadOnlyList<DestinyDefinition?> ExtraFateSlots => _extraFateSlots;

    public int ExtraFateSlotCount => _extraFateSlots.Count;

    /// <summary>5 个额外命运槽位中已安装的中型命运数量（最多 3 个）。</summary>
    public int ExtraMediumFateCount => _extraFateSlots.Count(destiny => destiny is not null && destiny.SlotGroup == DestinySlotGroup.Medium);

    public bool HasUndeterminedFate => _undeterminedFate is not null;

    public int NodeDestinyCount => _nodeDestinies.Count;

    /// <summary>所有已安装命运数量（含未定宿命与扩展槽位）。</summary>
    public int DestinyCount => _nodeDestinies.Count
        + (_undeterminedFate is null ? 0 : 1)
        + _extraFateSlots.Count(destiny => destiny is not null);

    public bool HasDestinies => DestinyCount > 0;

    public DestinyDefinition? GetNodeDestiny(int gainNodeIndex)
        => _nodeDestinies.TryGetValue(gainNodeIndex, out DestinyDefinition? destiny) ? destiny : null;

    public DestinyDefinition? GetExtraFate(int extraSlotIndex)
        => extraSlotIndex >= 0 && extraSlotIndex < _extraFateSlots.Count ? _extraFateSlots[extraSlotIndex] : null;

    internal void SetNodeDestiny(int gainNodeIndex, DestinyDefinition destiny) => _nodeDestinies[gainNodeIndex] = destiny;

    internal bool RemoveNodeDestiny(int gainNodeIndex) => _nodeDestinies.Remove(gainNodeIndex);

    internal void SetExtraFate(int extraSlotIndex, DestinyDefinition? destiny)
    {
        if (extraSlotIndex < 0 || extraSlotIndex >= _extraFateSlots.Count)
        {
            return;
        }

        _extraFateSlots[extraSlotIndex] = destiny;
    }

    internal void SetUndeterminedFate(DestinyDefinition? destiny)
    {
        _undeterminedFate = destiny;
        _extraFateSlots.Clear();
        if (destiny is null)
        {
            return;
        }

        for (int i = 0; i < DestinyRules.MaxExtraFateSlots; i++)
        {
            _extraFateSlots.Add(null);
        }
    }

    internal void ClearExtraFateSlots()
    {
        for (int i = 0; i < _extraFateSlots.Count; i++)
        {
            _extraFateSlots[i] = null;
        }
    }

    internal void ClearDestinies()
    {
        _nodeDestinies.Clear();
        _undeterminedFate = null;
        _extraFateSlots.Clear();
    }
}

/// <summary>一个槽位上已安装的命运（带位置与激活状态，便于界面汇总）。</summary>
public sealed class InstalledDestiny
{
    internal InstalledDestiny(
        PactSpiritSlot slot,
        DestinyDefinition destiny,
        DestinyInstallLocationKind locationKind,
        int? nodeIndex,
        string nodeName,
        int? extraSlotIndex,
        bool isActive)
    {
        SlotIndex = slot.Index;
        SlotDisplayName = slot.DisplayName;
        Destiny = destiny;
        LocationKind = locationKind;
        NodeIndex = nodeIndex;
        NodeName = nodeName;
        ExtraSlotIndex = extraSlotIndex;
        IsActive = isActive;
    }

    public int SlotIndex { get; }

    public string SlotDisplayName { get; }

    public DestinyDefinition Destiny { get; }

    public DestinyInstallLocationKind LocationKind { get; }

    /// <summary>所在增益节点的 tlidb Index（InnerNode / MiddleNode）。</summary>
    public int? NodeIndex { get; }

    public string NodeName { get; }

    /// <summary>未定宿命扩展槽位的序号（从 1 开始，仅 ExtraFateSlot）。</summary>
    public int? ExtraSlotIndex { get; }

    public bool IsActive { get; }

    /// <summary>是否占用小型 / 中型安装资格（内环 / 中环节点上的命运占用；未定宿命槽位与扩展槽位不占用）。</summary>
    public bool UsesInstallQualification
        => LocationKind is DestinyInstallLocationKind.InnerNode or DestinyInstallLocationKind.MiddleNode
            && !Destiny.IsUndetermined;

    public string LocationText => LocationKind switch
    {
        DestinyInstallLocationKind.InnerNode => "内环节点 · " + NodeName,
        DestinyInstallLocationKind.MiddleNode => "中环节点 · " + NodeName,
        DestinyInstallLocationKind.UndeterminedFateSlot => "未定宿命槽位",
        DestinyInstallLocationKind.ExtraFateSlot => $"未定宿命扩展槽位 {ExtraSlotIndex ?? 0}",
        _ => string.Empty,
    };
}

/// <summary>
/// 角色当前的战斗契灵（最多 3 个）及其契约盘命运。
/// <para>
/// 规则（帮助手册 + 游戏内规则）：
/// 1. 每个战斗契灵拥有 10 个自动生效的增益节点；外环节点永久生效、不可被命运替换。
/// 2. 小型命运只能替换内环节点（6 个）；中型命运（含天命 / 双生天命）只能替换中环节点（3 个）。
/// 3. 小型 / 中型安装资格分别为 9 / 4，只统计安装在内环 / 中环节点上的命运。
/// 4. 每个战斗契灵有一个未定宿命槽位；未定宿命固定提供 5 个额外命运槽位，其中最多 3 个可安装中型命运，
///    其余可安装小型命运；这些槽位上的命运不占小型 / 中型资格。
/// </para>
/// </summary>
public sealed class PactSpiritLoadout
{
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

    public IReadOnlyList<PactSpiritSlot> BattleSlots => _battleSlots;

    public int SlotCount => _battleSlots.Length;

    public int Count => _battleSlots.Count(slot => !slot.IsEmpty);

    public IReadOnlyList<PactSpiritDefinition> BattlePactspirits
        => _battleSlots.Where(slot => !slot.IsEmpty).Select(slot => slot.PactSpirit!).ToList();

    /// <summary>所有已安装命运（按槽位、内环节点、未定宿命、扩展槽位顺序）。</summary>
    public IReadOnlyList<InstalledDestiny> InstalledDestinies
    {
        get
        {
            var result = new List<InstalledDestiny>();
            foreach (PactSpiritSlot slot in _battleSlots)
            {
                AddSlotInstalledDestinies(slot, result);
            }

            return result;
        }
    }

    public int SmallDestinyCount => CountQualification(DestinySlotGroup.Small);

    /// <summary>中型资格占用数（含天命与双生天命，均计入中型）。</summary>
    public int MediumDestinyCount => CountQualification(DestinySlotGroup.Medium);

    public int UndeterminedDestinyCount => _battleSlots.Count(slot => slot.HasUndeterminedFate);

    public int NodeDestinyCount => _battleSlots.Sum(slot => slot.NodeDestinyCount);

    public int ExtraFateDestinyCount => _battleSlots.Sum(slot => slot.ExtraFateSlots.Count(destiny => destiny is not null));

    public int ExtraFateSlotTotalCount => _battleSlots.Sum(slot => slot.ExtraFateSlotCount);

    /// <summary>未定宿命扩展槽位中已安装的中型命运数量（含天命 / 双生天命，每个契灵最多 3 个）。</summary>
    public int ExtraMediumDestinyCount => _battleSlots.Sum(slot =>
        slot.ExtraFateSlots.Count(destiny => destiny is not null && destiny.SlotGroup == DestinySlotGroup.Medium));

    /// <summary>所有已安装命运数量（含未定宿命与扩展槽位）。</summary>
    public int TotalDestinyCount => InstalledDestinies.Count;

    /// <summary>
    /// 放入 / 更换战斗契灵；可同时指定契灵等级（1~6 级，默认 6 级）。
    /// 同一契灵仅调整等级且等级不同时会更新等级并返回 true。
    /// </summary>
    public bool SetBattle(int slotIndex, PactSpiritDefinition? spirit, int? level = null)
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
        int targetLevel = level is { } value ? PactSpiritLevelRules.Clamp(value) : PactSpiritLevelRules.DefaultLevel;
        if (ReferenceEquals(slot.PactSpirit, spirit))
        {
            if (spirit is not null && slot.Level != targetLevel && level is not null)
            {
                slot.Level = targetLevel;
                return true;
            }

            return false;
        }

        slot.PactSpirit = spirit;
        slot.Level = spirit is null ? PactSpiritLevelRules.DefaultLevel : targetLevel;
        slot.ClearDestinies();
        return true;
    }

    public bool ClearBattle(int slotIndex) => SetBattle(slotIndex, null);

    public void Clear()
    {
        foreach (PactSpiritSlot slot in _battleSlots)
        {
            slot.PactSpirit = null;
            slot.ClearDestinies();
        }
    }

    // ==================== 内环节点 ====================

    public bool CanInstallNodeDestiny(
        int slotIndex,
        int gainNodeIndex,
        DestinyDefinition? destiny,
        out string? reason)
    {
        reason = null;
        if (!TryGetSlot(slotIndex, out PactSpiritSlot slot))
        {
            reason = "契灵槽位无效。";
            return false;
        }

        if (slot.PactSpirit is null)
        {
            reason = "请先为该槽位选择战斗契灵。";
            return false;
        }

        PactContractNodeDefinition? node = slot.PactSpirit.GainNodes.FirstOrDefault(item => item.Index == gainNodeIndex);
        if (node is null)
        {
            reason = "契约盘节点不存在。";
            return false;
        }

        if (node.IsOuterNode)
        {
            reason = "外环节点永久生效，不能被命运替换。";
            return false;
        }

        if (!node.IsInnerNode && !node.IsMiddleNode)
        {
            reason = "该节点不能被命运替换。";
            return false;
        }

        if (destiny is null)
        {
            reason = "命运不能为空。";
            return false;
        }

        if (destiny.IsUndetermined)
        {
            reason = "未定宿命只能安装到未定宿命槽位。";
            return false;
        }

        DestinySlotGroup requiredGroup = node.IsInnerNode ? DestinySlotGroup.Small : DestinySlotGroup.Medium;
        if (destiny.SlotGroup != requiredGroup)
        {
            reason = destiny.SlotGroup == DestinySlotGroup.Small
                ? "小型命运只能替换内环节点。"
                : "中型命运（含天命 / 双生天命）只能替换中环节点。";
            return false;
        }

        // 替换现有命运时，先扣除旧命运占用的资格。
        int small = SmallDestinyCount;
        int medium = MediumDestinyCount;
        DestinyDefinition? old = slot.GetNodeDestiny(gainNodeIndex);
        if (old is not null)
        {
            switch (old.SlotGroup)
            {
                case DestinySlotGroup.Small:
                    small--;
                    break;
                case DestinySlotGroup.Medium:
                    medium--;
                    break;
            }
        }

        switch (destiny.SlotGroup)
        {
            case DestinySlotGroup.Small:
                small++;
                break;
            case DestinySlotGroup.Medium:
                medium++;
                break;
        }

        if (small > DestinyRules.MaxSmall)
        {
            reason = $"小型命运安装资格已满（{DestinyRules.MaxSmall}/{DestinyRules.MaxSmall}）。";
            return false;
        }

        if (medium > DestinyRules.MaxMedium)
        {
            reason = $"中型命运安装资格已满（{DestinyRules.MaxMedium}/{DestinyRules.MaxMedium}）。";
            return false;
        }

        return true;
    }

    public bool InstallNodeDestiny(
        int slotIndex,
        int gainNodeIndex,
        DestinyDefinition destiny,
        out string? reason)
    {
        if (!CanInstallNodeDestiny(slotIndex, gainNodeIndex, destiny, out reason))
        {
            return false;
        }

        _battleSlots[slotIndex].SetNodeDestiny(gainNodeIndex, destiny);
        return true;
    }

    public bool RemoveNodeDestiny(int slotIndex, int gainNodeIndex)
    {
        if (!TryGetSlot(slotIndex, out PactSpiritSlot slot))
        {
            return false;
        }

        return slot.RemoveNodeDestiny(gainNodeIndex);
    }

    // ==================== 未定宿命槽位 ====================

    public bool CanInstallUndeterminedFate(
        int slotIndex,
        DestinyDefinition? destiny,
        out string? reason)
    {
        reason = null;
        if (!TryGetSlot(slotIndex, out PactSpiritSlot slot))
        {
            reason = "契灵槽位无效。";
            return false;
        }

        if (slot.PactSpirit is null)
        {
            reason = "请先为该槽位选择战斗契灵。";
            return false;
        }

        if (slot.PactSpirit.UndeterminedFateSlot is null)
        {
            reason = "该契灵没有未定宿命槽位。";
            return false;
        }

        if (destiny is null)
        {
            reason = "未定宿命不能为空。";
            return false;
        }

        if (!destiny.IsUndetermined)
        {
            reason = "该位置只能安装未定宿命。";
            return false;
        }

        if (slot.HasUndeterminedFate)
        {
            reason = "该战斗契灵已经安装了未定宿命。";
            return false;
        }

        return true;
    }

    /// <summary>
    /// 安装未定宿命；固定预留 5 个额外命运槽位（其中最多 3 个可安装中型命运）。
    /// 这些槽位上的命运不占用小型 / 中型安装资格。
    /// </summary>
    public bool InstallUndeterminedFate(
        int slotIndex,
        DestinyDefinition destiny,
        out string? reason)
    {
        if (!CanInstallUndeterminedFate(slotIndex, destiny, out reason))
        {
            return false;
        }

        _battleSlots[slotIndex].SetUndeterminedFate(destiny);
        return true;
    }

    public bool RemoveUndeterminedFate(int slotIndex)
    {
        if (!TryGetSlot(slotIndex, out PactSpiritSlot slot) || !slot.HasUndeterminedFate)
        {
            return false;
        }

        slot.SetUndeterminedFate(null);
        return true;
    }

    // ==================== 未定宿命扩展槽位 ====================

    public bool CanInstallExtraDestiny(
        int slotIndex,
        int extraSlotIndex,
        DestinyDefinition? destiny,
        out string? reason)
    {
        reason = null;
        if (!TryGetSlot(slotIndex, out PactSpiritSlot slot))
        {
            reason = "契灵槽位无效。";
            return false;
        }

        if (slot.PactSpirit is null)
        {
            reason = "请先为该槽位选择战斗契灵。";
            return false;
        }

        if (!slot.HasUndeterminedFate)
        {
            reason = "请先安装未定宿命，解锁扩展命运槽位。";
            return false;
        }

        if (extraSlotIndex < 0 || extraSlotIndex >= slot.ExtraFateSlotCount)
        {
            reason = "未定宿命扩展槽位不存在。";
            return false;
        }

        if (destiny is null)
        {
            reason = "命运不能为空。";
            return false;
        }

        if (destiny.IsUndetermined)
        {
            reason = "未定宿命只能安装到未定宿命槽位。";
            return false;
        }

        if (destiny.SlotGroup == DestinySlotGroup.Medium)
        {
            int mediumInExtraSlots = slot.ExtraFateSlots.Count(item => item is not null && item.SlotGroup == DestinySlotGroup.Medium);
            if (slot.GetExtraFate(extraSlotIndex) is { SlotGroup: DestinySlotGroup.Medium })
            {
                mediumInExtraSlots--;
            }

            if (mediumInExtraSlots + 1 > DestinyRules.MaxExtraMediumFates)
            {
                reason = $"未定宿命扩展槽位最多安装 {DestinyRules.MaxExtraMediumFates} 个中型命运（天命 / 双生天命按中型计入）。";
                return false;
            }
        }

        return true;
    }

    public bool InstallExtraDestiny(
        int slotIndex,
        int extraSlotIndex,
        DestinyDefinition destiny,
        out string? reason)
    {
        if (!CanInstallExtraDestiny(slotIndex, extraSlotIndex, destiny, out reason))
        {
            return false;
        }

        _battleSlots[slotIndex].SetExtraFate(extraSlotIndex, destiny);
        return true;
    }

    public bool RemoveExtraDestiny(int slotIndex, int extraSlotIndex)
    {
        if (!TryGetSlot(slotIndex, out PactSpiritSlot slot))
        {
            return false;
        }

        if (slot.GetExtraFate(extraSlotIndex) is null)
        {
            return false;
        }

        slot.SetExtraFate(extraSlotIndex, null);
        return true;
    }

    public bool ClearDestinies(int slotIndex)
    {
        if (!TryGetSlot(slotIndex, out PactSpiritSlot slot) || !slot.HasDestinies)
        {
            return false;
        }

        slot.ClearDestinies();
        return true;
    }

    /// <summary>统计某类安装资格占用数；只统计安装在增益节点上的命运。</summary>
    public int CountQualification(DestinySlotGroup group)
    {
        int count = 0;
        foreach (PactSpiritSlot slot in _battleSlots)
        {
            foreach (DestinyDefinition destiny in slot.NodeDestinies.Values)
            {
                if (destiny.SlotGroup == group)
                {
                    count++;
                }
            }
        }

        return count;
    }

    /// <summary>统计某个命运在所有契约盘位置的安装数量（用于双生天命激活判断，包括未定扩展槽位）。</summary>
    public int CountDestiny(DestinyDefinition destiny)
    {
        ArgumentNullException.ThrowIfNull(destiny);
        int count = 0;
        foreach (PactSpiritSlot slot in _battleSlots)
        {
            count += slot.NodeDestinies.Values.Count(item => item.Id == destiny.Id);
            count += slot.ExtraFateSlots.Count(item => item is not null && item.Id == destiny.Id);
        }

        return count;
    }

    /// <summary>双生天命需要同时安装 2 个相同条目才激活；普通命运与未定宿命视为激活。</summary>
    public bool IsDestinyActive(DestinyDefinition destiny)
    {
        ArgumentNullException.ThrowIfNull(destiny);
        return !destiny.IsDualKismet || CountDestiny(destiny) >= 2;
    }

    private bool TryGetSlot(int slotIndex, out PactSpiritSlot slot)
    {
        if (slotIndex < 0 || slotIndex >= _battleSlots.Length)
        {
            slot = null!;
            return false;
        }

        slot = _battleSlots[slotIndex];
        return true;
    }

    private void AddSlotInstalledDestinies(PactSpiritSlot slot, List<InstalledDestiny> result)
    {
        PactSpiritDefinition? pactSpirit = slot.PactSpirit;
        if (pactSpirit is null)
        {
            return;
        }

        foreach (PactContractNodeDefinition node in pactSpirit.GainNodes)
        {
            if (slot.GetNodeDestiny(node.Index) is { } nodeDestiny)
            {
                DestinyInstallLocationKind location = node.IsMiddleNode
                    ? DestinyInstallLocationKind.MiddleNode
                    : DestinyInstallLocationKind.InnerNode;
                result.Add(new InstalledDestiny(
                    slot,
                    nodeDestiny,
                    location,
                    node.Index,
                    node.Name,
                    null,
                    IsDestinyActive(nodeDestiny)));
            }
        }

        if (slot.UndeterminedFate is { } undetermined)
        {
            result.Add(new InstalledDestiny(
                slot,
                undetermined,
                DestinyInstallLocationKind.UndeterminedFateSlot,
                null,
                string.Empty,
                null,
                true));
        }

        for (int i = 0; i < slot.ExtraFateSlots.Count; i++)
        {
            if (slot.ExtraFateSlots[i] is { } extraDestiny)
            {
                result.Add(new InstalledDestiny(
                    slot,
                    extraDestiny,
                    DestinyInstallLocationKind.ExtraFateSlot,
                    null,
                    string.Empty,
                    i + 1,
                    IsDestinyActive(extraDestiny)));
            }
        }
    }
}
