namespace TorchlightBuild.Core.Divinities;

/// <summary>
/// 角色当前安装的冥王神格（每名角色最多同时安装 1 枚，完整神格 3 个孔位）。
/// 新增 / 移除 / 词缀变更后，界面调用 <see cref="BuildState.NotifyDivinitiesChanged"/> 通知计算页等订阅者。
/// </summary>
public sealed class NetherKingDivinityLoadout
{
    /// <summary>每名角色可同时安装的神格数量上限。</summary>
    public const int MaxEquipped = 1;

    private int _nextSequence;
    private NetherKingDivinityInstance? _installed;

    public NetherKingDivinityLoadout(int slotCount = 3)
    {
        if (slotCount < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(slotCount), slotCount, "冥王神格至少需要 1 个孔位。");
        }

        SlotCount = slotCount;
    }

    /// <summary>完整神格的孔位数（默认 3）。</summary>
    public int SlotCount { get; }

    /// <summary>当前已安装的冥王神格；未安装时为 <c>null</c>。</summary>
    public NetherKingDivinityInstance? Installed => _installed;

    /// <summary>是否已安装冥王神格。</summary>
    public bool HasInstalled => _installed is not null;

    /// <summary>已安装数量（0 或 1）。</summary>
    public int Count => _installed is null ? 0 : 1;

    /// <summary>当前已填入词缀的孔位数量。</summary>
    public int FilledCount => _installed?.FilledCount ?? 0;

    /// <summary>当前空余孔位数量。</summary>
    public int EmptySlotCount => _installed?.EmptySlotCount ?? SlotCount;

    /// <summary>
    /// 新增并安装一枚冥王神格：类型由调用方选择，词缀槽初始全部为空。
    /// 已安装 1 枚时抛出 <see cref="InvalidOperationException"/>（需先移除，或使用 <see cref="Replace"/>）。
    /// </summary>
    public NetherKingDivinityInstance Install(NetherKingDivinityTypeDefinition type)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (_installed is not null)
        {
            throw new InvalidOperationException($"每名角色最多同时安装 {MaxEquipped} 枚冥王神格，请先移除当前已安装的神格。");
        }

        _installed = new NetherKingDivinityInstance($"divinity{++_nextSequence}", type, SlotCount);
        return _installed;
    }

    /// <summary>用新类型替换当前已安装的冥王神格（未安装时等同 <see cref="Install"/>）；词缀槽重新清空。</summary>
    public NetherKingDivinityInstance Replace(NetherKingDivinityTypeDefinition type)
    {
        ArgumentNullException.ThrowIfNull(type);
        _installed = new NetherKingDivinityInstance($"divinity{++_nextSequence}", type, SlotCount);
        return _installed;
    }

    /// <summary>移除当前已安装的冥王神格；未安装时返回 <c>false</c>。</summary>
    public bool Remove()
    {
        if (_installed is null)
        {
            return false;
        }

        _installed = null;
        return true;
    }

    /// <summary>设置当前神格指定孔位的词缀；未安装或孔位越界时返回 <c>false</c>。</summary>
    public bool SetAffix(int slotIndex, NetherKingDivinityAffixDefinition? affix)
        => _installed is not null && _installed.SetAffix(slotIndex, affix);

    /// <summary>清空当前神格指定孔位；未安装、孔位越界或原本为空时返回 <c>false</c>。</summary>
    public bool ClearAffix(int slotIndex)
        => _installed is not null && _installed.ClearAffix(slotIndex);
}
