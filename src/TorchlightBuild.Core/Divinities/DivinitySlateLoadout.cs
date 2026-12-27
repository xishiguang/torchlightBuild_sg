namespace TorchlightBuild.Core.Divinities;

/// <summary>
/// 角色当前装配的神格棋盘状态：24 格石板摆放 + 每块石板的词条选择（含复制方向）。
/// 由「神格」页与「计算」页共享同一实例，变更后调用 <see cref="BuildState.NotifyDivinitySlatesChanged"/>。
/// </summary>
public sealed class DivinitySlateLoadout
{
    private readonly Dictionary<string, List<DivinityAffixReference?>> _selections = new(StringComparer.Ordinal);

    /// <summary>24 格神格石板棋盘。</summary>
    public DivinitySlateBoard Board { get; } = new();

    /// <summary>取某块石板的词条选择列表（不存在时创建空列表）。</summary>
    public List<DivinityAffixReference?> GetSelections(string instanceId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(instanceId);
        if (!_selections.TryGetValue(instanceId, out List<DivinityAffixReference?>? list))
        {
            list = new List<DivinityAffixReference?>();
            _selections[instanceId] = list;
        }

        return list;
    }

    /// <summary>设置某块石板在指定槽位上的词条引用；<paramref name="reference"/> 为 null 表示清空。</summary>
    public void SetSelection(string instanceId, int slotIndex, DivinityAffixReference? reference)
    {
        List<DivinityAffixReference?> list = GetSelections(instanceId);
        while (list.Count <= slotIndex)
        {
            list.Add(null);
        }

        list[slotIndex] = reference;
    }

    /// <summary>移除某块石板的全部词条选择（石板移除时调用）。</summary>
    public void RemoveSelections(string instanceId) => _selections.Remove(instanceId);

    /// <summary>清空棋盘与全部词条选择。</summary>
    public void Clear()
    {
        Board.Clear();
        _selections.Clear();
    }

    /// <summary>按当前棋盘与词条选择结算复制 / 生效上限，供「计算」页汇总词缀使用。</summary>
    public DivinityBoardAffixResolution Resolve()
    {
        var references = new Dictionary<string, IReadOnlyList<DivinityAffixReference?>>(StringComparer.Ordinal);
        foreach (DivinityPlacedSlate placement in Board.Placements)
        {
            references[placement.InstanceId] = GetSelections(placement.InstanceId)
                .Select(r => (DivinityAffixReference?)r)
                .ToList();
        }

        return DivinityCopyResolver.Resolve(Board, references);
    }

    /// <summary>取某块石板已结算的生效词条文本（手动 + 复制成功，排除「已复制但无效」与复制方向槽）。</summary>
    public IReadOnlyList<string> EffectiveAffixTexts(DivinitySlateAffixResolution slateResolution)
    {
        ArgumentNullException.ThrowIfNull(slateResolution);
        var texts = new List<string>();
        foreach (DivinityAffixEffect effect in slateResolution.Manual.Concat(slateResolution.Copied))
        {
            if (effect.IsEffective && !effect.Reference.IsCopyDirection && !string.IsNullOrWhiteSpace(effect.Reference.Text))
            {
                texts.Add(effect.Reference.Text);
            }
        }

        return texts;
    }
}
