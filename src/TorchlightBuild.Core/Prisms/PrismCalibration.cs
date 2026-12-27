namespace TorchlightBuild.Core.Prisms;

/// <summary>
/// 棱镜校准的随机规则：每次校准时从对应孔位的词缀池中生成 3 个不同备选（按页面出现权重抽取）。
/// 「棱镜水平仪」允许本次校准刷新一次备选，刷新逻辑由界面 / 调用方再次调用本方法实现。
/// </summary>
public static class PrismCalibration
{
    /// <summary>每次校准生成的备选数量。</summary>
    public const int OptionCount = 3;

    /// <summary>
    /// 从 <paramref name="pool"/> 中按权重无放回抽取 <paramref name="count"/> 个不同词缀。
    /// 若池中词缀数量不足，则返回全部可用词缀。
    /// </summary>
    /// <param name="pool">对应孔位的词缀池。</param>
    /// <param name="random">随机源；测试可传入固定种子的 <see cref="Random"/>。</param>
    /// <param name="count">生成的备选数量（默认 3）。</param>
    /// <param name="excludeId">可选的排除词缀 id（例如当前已装备词缀；池中剩余不足时仍会包含）。</param>
    public static IReadOnlyList<PrismAffixDefinition> RollOptions(
        IReadOnlyList<PrismAffixDefinition> pool,
        Random random,
        int count = OptionCount,
        string? excludeId = null)
    {
        ArgumentNullException.ThrowIfNull(pool);
        ArgumentNullException.ThrowIfNull(random);
        if (count < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(count), count, "备选数量必须大于 0。");
        }

        List<PrismAffixDefinition> candidates = pool
            .Where(a => a is not null && !string.Equals(a.Id, excludeId, StringComparison.Ordinal))
            .ToList();
        if (candidates.Count < count)
        {
            candidates = pool.Where(a => a is not null).ToList();
        }

        var results = new List<PrismAffixDefinition>(Math.Min(count, candidates.Count));
        while (results.Count < count && candidates.Count > 0)
        {
            long totalWeight = 0;
            foreach (PrismAffixDefinition candidate in candidates)
            {
                totalWeight += Math.Max(1, candidate.Weight);
            }

            long roll = random.NextInt64(totalWeight);
            int selectedIndex = 0;
            foreach (PrismAffixDefinition candidate in candidates)
            {
                long weight = Math.Max(1, candidate.Weight);
                if (roll < weight)
                {
                    break;
                }

                roll -= weight;
                selectedIndex++;
            }

            if (selectedIndex >= candidates.Count)
            {
                selectedIndex = candidates.Count - 1;
            }

            results.Add(candidates[selectedIndex]);
            candidates.RemoveAt(selectedIndex);
        }

        return results;
    }
}
