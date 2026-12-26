using TorchlightBuild.Core.Affix;

namespace TorchlightBuild.Core.Memories;

/// <summary>一条「追忆属性」汇总行：属性名（如「最大生命」）+ 数值文本（如 <c>+257</c>、<c>+14%</c>）；纯文本词缀只有名称。</summary>
public sealed class MemoryAttributeLine
{
    public MemoryAttributeLine(string name, string valueText)
    {
        Name = name ?? throw new ArgumentNullException(nameof(name));
        ValueText = valueText ?? string.Empty;
    }

    /// <summary>属性名（去数值），例如「力量」「最大生命」「免疫减速」。</summary>
    public string Name { get; }

    /// <summary>数值文本，带符号与百分号，例如 <c>+70</c>、<c>+14%</c>；纯文本词缀为空串。</summary>
    public string ValueText { get; }

    /// <summary>是否带数值。</summary>
    public bool HasValue => ValueText.Length > 0;

    /// <summary>完整展示文本：带数值时为「+70 力量」，纯文本词缀直接返回名称。</summary>
    public string DisplayText => HasValue ? $"{ValueText} {Name}" : Name;

    public override string ToString() => DisplayText;
}

/// <summary>
/// 追忆属性汇总：把三个追忆槽位上已选的全部词条（基础 + 固有 + 随机）按「同名相加」合并为属性行，
/// 供角色页左侧「追忆属性」面板展示。
/// <list type="bullet">
///   <item>带数值词条按（属性键 + 数值类型）合并：基础词条取追忆稀有度对应档位，固有 / 随机词条取所选 roll 值；</item>
///   <item>纯文本词条（免疫、连携说明等）原样列出并按文本去重；</item>
///   <item>顺序按首次出现的先后排列（基础 → 固有 → 随机，槽位 1 → 2 → 3）。</item>
/// </list>
/// </summary>
public static class MemoryAttributeListBuilder
{
    public static IReadOnlyList<MemoryAttributeLine> Build(MemoryLoadout? loadout)
    {
        if (loadout is null)
        {
            return Array.Empty<MemoryAttributeLine>();
        }

        var order = new List<(string Stat, AffixValueType Type)>();
        var totals = new Dictionary<(string Stat, AffixValueType Type), double>();
        var names = new Dictionary<(string Stat, AffixValueType Type), string>();
        var texts = new List<string>();

        foreach (MemoryState memory in loadout.All)
        {
            foreach (MemoryAffixRef affix in memory.AllAffixes)
            {
                MemoryAffixDefinition definition = affix.Definition;
                if (!definition.Numeric)
                {
                    string text = affix.DisplayText;
                    if (!texts.Contains(text, StringComparer.Ordinal))
                    {
                        texts.Add(text);
                    }

                    continue;
                }

                double value = definition.Slot == MemoryAffixSlot.Base
                    ? definition.ValueAt(definition.TierIndexForRarity(memory.Rarity), affix.Ratio)
                    : affix.Value;
                (string, AffixValueType) key = (definition.Stat, definition.ValueType);
                if (!totals.TryGetValue(key, out double total))
                {
                    order.Add(key);
                    names[key] = definition.Name;
                    total = 0;
                }

                totals[key] = total + value;
            }
        }

        var lines = new List<MemoryAttributeLine>(order.Count + texts.Count);
        foreach ((string Stat, AffixValueType Type) key in order)
        {
            double value = totals[key];
            if (Math.Abs(value) < 1e-9)
            {
                continue;
            }

            string number = MemoryAffixTier.FormatNumber(value);
            string valueText = (value >= 0 ? "+" : string.Empty) + number + (key.Type == AffixValueType.Percent ? "%" : string.Empty);
            lines.Add(new MemoryAttributeLine(names[key], valueText));
        }

        foreach (string text in texts)
        {
            lines.Add(new MemoryAttributeLine(text, string.Empty));
        }

        return lines;
    }
}
