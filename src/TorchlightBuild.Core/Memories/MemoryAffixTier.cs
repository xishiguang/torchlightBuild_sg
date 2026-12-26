using TorchlightBuild.Core.Affix;

namespace TorchlightBuild.Core.Memories;

/// <summary>
/// 追忆词缀的一个档位：tlidb 的档位标签（基础属性 1~40、固有 T1~T3、随机 T0~T3）、
/// 展示文本与数值区间（纯文本词缀如「免疫减速」无数值）。
/// </summary>
public sealed class MemoryAffixTier
{
    public MemoryAffixTier(string label, string text, double? min, double? max, int level = 0, int weight = 0)
    {
        if (string.IsNullOrWhiteSpace(label))
        {
            throw new ArgumentException("档位标签不能为空。", nameof(label));
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException("档位文本不能为空。", nameof(text));
        }

        if (min.HasValue != max.HasValue)
        {
            throw new ArgumentException($"档位 {label}：数值区间必须同时给出下限与上限，或同时为空。", nameof(max));
        }

        if (min.HasValue && max.HasValue)
        {
            if (min.Value > max.Value)
            {
                throw new ArgumentException($"档位 {label}：下限 {min} 不能大于上限 {max}。", nameof(min));
            }
        }

        Label = label;
        Text = text;
        Min = min;
        Max = max;
        Level = level;
        Weight = weight;
    }

    /// <summary>tlidb 原始档位标签：基础属性为 1~40（1 最好），固有词缀为 1~3（1 最好），随机词缀为 0~3（0 最好）。</summary>
    public string Label { get; }

    /// <summary>展示文本，例如 <c>+(38-42)% 暴击伤害</c>、<c>免疫减速</c>。</summary>
    public string Text { get; }

    /// <summary>数值下限（满值 = 上限）；纯文本词缀为 <c>null</c>。</summary>
    public double? Min { get; }

    /// <summary>数值上限（默认按上限参与计算）；纯文本词缀为 <c>null</c>。</summary>
    public double? Max { get; }

    /// <summary>是否是带数值的词缀（区间型如 +(38-42)% 或固定值 +32%）。</summary>
    public bool HasNumeric => Min.HasValue && Max.HasValue;

    /// <summary>是否是波动区间（下限 ≠ 上限）。</summary>
    public bool HasRange => HasNumeric && Max!.Value - Min!.Value > 1e-9;

    /// <summary>需求等级（tlidb Level 列，0 表示无门槛记录）。</summary>
    public int Level { get; }

    /// <summary>权重（tlidb Weight 列，0 表示固定词缀不参与随机）。</summary>
    public int Weight { get; }

    /// <summary>按品质比例 [0, 1] 取值：0 = 下限，1 = 上限；纯文本词缀返回 0。</summary>
    public double ValueAt(double ratio)
    {
        if (!HasNumeric)
        {
            return 0;
        }

        double clamped = double.IsNaN(ratio) ? 1 : Math.Clamp(ratio, 0.0, 1.0);
        return Min!.Value + clamped * (Max!.Value - Min!.Value);
    }

    public override string ToString() => $"{Label}: {Text}";
}
