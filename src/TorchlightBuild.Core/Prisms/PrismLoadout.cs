using TorchlightBuild.Core.Talents;

namespace TorchlightBuild.Core.Prisms;

/// <summary>
/// 角色携带的异度棱镜 / 逆像（各最多 1 件）及其校准、安装状态。
/// <para>
/// 切换异度棱镜类型时保留安装位置与已校准的随机词缀（不重置随机词缀）；
/// 安装 / 更换 / 校准后由界面调用 <see cref="BuildState.NotifyPrismsChanged"/>；
/// 安装位置只影响所在天赋板的加点规则。
/// </para>
/// </summary>
public sealed class PrismLoadout
{
    private int _nextSequence;
    private PrismInstance? _ethereal;
    private PrismInstance? _inverse;

    /// <summary>当前异度棱镜（非逆像）；未选择为 <c>null</c>。</summary>
    public PrismInstance? EtherealPrism => _ethereal;

    /// <summary>当前逆像；未选择为 <c>null</c>。</summary>
    public PrismInstance? InverseImage => _inverse;

    /// <summary>按模式取棱镜实例。</summary>
    public PrismInstance? Get(bool inverse) => inverse ? _inverse : _ethereal;

    /// <summary>按模式取已安装的棱镜实例；未选择或未安装返回 <c>null</c>。</summary>
    public PrismInstance? GetInstalled(bool inverse) => Get(inverse) is { IsInstalled: true } instance ? instance : null;

    /// <summary>是否已选择异度棱镜。</summary>
    public bool HasEthereal => _ethereal is not null;

    /// <summary>是否已选择逆像。</summary>
    public bool HasInverse => _inverse is not null;

    /// <summary>
    /// 为指定模式选择一件棱镜：已有同物品实例时直接返回；
    /// 切换为另一件棱镜（同模式）时保留原安装位置与已校准的随机词缀（不重置随机词缀）。
    /// </summary>
    public PrismInstance Select(bool inverse, PrismDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (definition.IsInverse != inverse)
        {
            throw new ArgumentException($"棱镜「{definition.Name}」与当前模式不匹配。", nameof(definition));
        }

        PrismInstance? existing = Get(inverse);
        if (existing is not null && string.Equals(existing.Definition.Id, definition.Id, StringComparison.Ordinal))
        {
            return existing;
        }

        var instance = new PrismInstance($"prism{++_nextSequence}", definition);
        if (existing is not null)
        {
            foreach (PrismAffixSlot slot in PrismAffixSlots.All)
            {
                if (existing.GetAffix(slot) is { } affix)
                {
                    instance.SetAffix(slot, affix);
                }
            }
        }

        if (existing is { IsInstalled: true })
        {
            instance.Install(existing.BoardSlotNumber!.Value, existing.NodeId!, existing.PrismColumn, existing.PrismRow);
        }

        if (inverse)
        {
            _inverse = instance;
        }
        else
        {
            _ethereal = instance;
        }

        return instance;
    }

    /// <summary>设置当前模式下指定孔位的词缀；没有选择棱镜或类别不匹配时返回 <c>false</c>。</summary>
    public bool SetAffix(bool inverse, PrismAffixSlot slot, PrismAffixDefinition? affix)
        => Get(inverse)?.SetAffix(slot, affix) ?? false;

    /// <summary>清空当前模式下指定孔位词缀。</summary>
    public bool ClearAffix(bool inverse, PrismAffixSlot slot)
        => Get(inverse)?.ClearAffix(slot) ?? false;

    /// <summary>清空当前模式下全部随机词缀。</summary>
    public bool ClearAffixes(bool inverse)
        => Get(inverse)?.ClearAffixes() ?? false;

    /// <summary>把当前模式下的棱镜安装到指定天赋板槽位 / 节点。</summary>
    public bool Install(bool inverse, int boardSlotNumber, string nodeId, int column, int row)
        => Get(inverse)?.Install(boardSlotNumber, nodeId, column, row) ?? false;

    /// <summary>卸下当前模式下的棱镜（保留校准结果）。</summary>
    public bool Uninstall(bool inverse)
        => Get(inverse)?.Uninstall() ?? false;

    /// <summary>丢弃当前模式下的棱镜（同时卸下）。</summary>
    public bool Remove(bool inverse)
    {
        PrismInstance? instance = Get(inverse);
        if (instance is null)
        {
            return false;
        }

        instance.Uninstall();
        if (inverse)
        {
            _inverse = null;
        }
        else
        {
            _ethereal = null;
        }

        return true;
    }

    /// <summary>取安装在指定天赋板槽位的全部棱镜（最多 2 个）。</summary>
    public IReadOnlyList<PrismInstance> InstalledOnBoard(int boardSlotNumber)
        => new[] { _ethereal, _inverse }
            .Where(i => i is not null && i.BoardSlotNumber == boardSlotNumber)
            .Select(i => i!)
            .ToList();

    /// <summary>
    /// 获取指定天赋板的棱镜规则上下文；本板没有安装棱镜时返回 <c>null</c>。
    /// <paramref name="tree"/> 不为空时用于校验逆像映射的源位置确实存在天赋节点。
    /// </summary>
    public PrismBoardContext? ContextForBoard(int boardSlotNumber, TalentTree? tree = null)
    {
        IReadOnlyList<PrismInstance> installed = InstalledOnBoard(boardSlotNumber);
        return installed.Count == 0 ? null : new PrismBoardContext(boardSlotNumber, installed, tree);
    }

    /// <summary>某个模式是否已安装到指定天赋板槽位。</summary>
    public bool IsInstalledOnBoard(bool inverse, int boardSlotNumber)
        => Get(inverse) is { IsInstalled: true } instance && instance.BoardSlotNumber == boardSlotNumber;

    /// <summary>把指定天赋板槽位上的棱镜卸下（切换 / 重选天赋板时使用）；返回是否卸下了至少 1 件。</summary>
    public bool UninstallFromBoard(int boardSlotNumber)
    {
        bool changed = false;
        foreach (PrismInstance? instance in new[] { _ethereal, _inverse })
        {
            if (instance is { IsInstalled: true } && instance.BoardSlotNumber == boardSlotNumber)
            {
                changed |= instance.Uninstall();
            }
        }

        return changed;
    }
}
