using System.Collections.ObjectModel;

namespace TorchlightBuild.Core.Divinities;

/// <summary>
/// 一枚已加入角色构筑的冥王神格实例：类型（审判 / 侵染 / 放逐）+ 3 个冥王天赋点孔位。
/// 孔位可暂为空；每个孔位可选择词缀库中的任意一条冥王天赋点（允许重复，页面未限制同词缀不可重复写入）。
/// </summary>
public sealed class NetherKingDivinityInstance
{
    private readonly NetherKingDivinityAffixDefinition?[] _affixes;

    public NetherKingDivinityInstance(
        string instanceId,
        NetherKingDivinityTypeDefinition type,
        int slotCount,
        IEnumerable<NetherKingDivinityAffixDefinition?>? affixes = null)
    {
        if (string.IsNullOrWhiteSpace(instanceId))
        {
            throw new ArgumentException("冥王神格实例 id 不能为空。", nameof(instanceId));
        }

        if (slotCount < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(slotCount), slotCount, "冥王神格至少需要 1 个孔位。");
        }

        Type = type ?? throw new ArgumentNullException(nameof(type));
        InstanceId = instanceId;
        SlotCount = slotCount;
        _affixes = new NetherKingDivinityAffixDefinition?[slotCount];
        if (affixes is not null)
        {
            var initial = affixes.ToList();
            if (initial.Count > slotCount)
            {
                throw new ArgumentException($"冥王神格 {type.Name} 的初始词缀数量超过孔位数 {slotCount}。", nameof(affixes));
            }

            for (int i = 0; i < initial.Count; i++)
            {
                _affixes[i] = initial[i];
            }
        }

        AffixSlots = new ReadOnlyCollection<NetherKingDivinityAffixDefinition?>(_affixes);
    }

    /// <summary>实例唯一 id（由 <see cref="NetherKingDivinityLoadout"/> 生成，如 <c>divinity1</c>）。</summary>
    public string InstanceId { get; }

    /// <summary>神格类型定义（审判 / 侵染 / 放逐）。</summary>
    public NetherKingDivinityTypeDefinition Type { get; }

    /// <summary>显示名（与类型名称一致，如「冥王的神格：审判」）。</summary>
    public string DisplayName => Type.Name;

    /// <summary>孔位数（完整神格为 3）。</summary>
    public int SlotCount { get; }

    /// <summary>按孔位顺序排列的词缀（空位为 <c>null</c>）。</summary>
    public IReadOnlyList<NetherKingDivinityAffixDefinition?> AffixSlots { get; }

    /// <summary>已经填入词缀的孔位数量。</summary>
    public int FilledCount => _affixes.Count(a => a is not null);

    /// <summary>是否所有孔位均已填入词缀。</summary>
    public bool IsComplete => FilledCount == SlotCount;

    /// <summary>所有空位数量。</summary>
    public int EmptySlotCount => SlotCount - FilledCount;

    /// <summary>已经填入的词缀（按孔位顺序，跳过空位）。</summary>
    public IReadOnlyList<NetherKingDivinityAffixDefinition> Affixes
        => _affixes.Where(a => a is not null).Select(a => a!).ToList();

    /// <summary>设置指定孔位的词缀；<paramref name="affix"/> 为 <c>null</c> 时清空该孔位。</summary>
    public bool SetAffix(int slotIndex, NetherKingDivinityAffixDefinition? affix)
    {
        if (slotIndex < 0 || slotIndex >= SlotCount)
        {
            return false;
        }

        if (ReferenceEquals(_affixes[slotIndex], affix))
        {
            return false;
        }

        _affixes[slotIndex] = affix;
        return true;
    }

    /// <summary>清空指定孔位；原本为空时返回 <c>false</c>。</summary>
    public bool ClearAffix(int slotIndex) => SetAffix(slotIndex, null);

    /// <summary>复制一份独立实例（词缀槽内容一致，后续修改互不影响）。</summary>
    public NetherKingDivinityInstance CreateCopy(string? instanceId = null)
        => new(instanceId ?? InstanceId, Type, SlotCount, _affixes);

    public override string ToString() => $"{DisplayName}（{FilledCount}/{SlotCount}）";
}
