namespace TorchlightBuild.Core.Memories;

/// <summary>
/// 追忆上的一条已选词缀：词缀定义 + 选中的档位 + 品质比例（0 = 下限，1 = 上限满值）。
/// 基础词条（<see cref="MemoryAffixSlot.Base"/>）的档位由追忆稀有度决定，创建后随稀有度同步（见 <see cref="MemoryState"/>）。
/// </summary>
public sealed class MemoryAffixRef
{
    public const double DefaultRatio = 1.0;

    public MemoryAffixRef(MemoryAffixDefinition definition, int tierIndex = 0, double ratio = DefaultRatio)
    {
        Definition = definition ?? throw new ArgumentNullException(nameof(definition));
        TierIndex = Math.Clamp(tierIndex, 0, definition.TierCount - 1);
        Ratio = double.IsNaN(ratio) ? DefaultRatio : Math.Clamp(ratio, 0.0, 1.0);
    }

    /// <summary>词缀定义。</summary>
    public MemoryAffixDefinition Definition { get; }

    /// <summary>选中的档位下标（0 = 最好档；基础词条由追忆稀有度换算）。</summary>
    public int TierIndex { get; }

    /// <summary>品质比例 [0, 1]：默认 1（按该档上限满值计算）。</summary>
    public double Ratio { get; }

    /// <summary>当前档位。</summary>
    public MemoryAffixTier Tier => Definition.TierAt(TierIndex);

    /// <summary>词缀数值（基础词条请用 <see cref="MemoryState.BaseAffixValue"/> 按稀有度取值）。</summary>
    public double Value => Definition.ValueAt(TierIndex, Ratio);

    /// <summary>展示文本（原始区间文本），例如 <c>+(38-42)% 暴击伤害</c>；基础词条随稀有度变化，由界面按稀有度取值。</summary>
    public string Text => Definition.TextAt(TierIndex);

    private string? _displayText;

    /// <summary>按所选 roll 值渲染的展示文本，例如 roll=40 → <c>+40% 暴击伤害</c>；纯文本词缀原样返回。实例不可变，渲染结果缓存复用。</summary>
    public string DisplayText => _displayText ??= Tier.TextForValue(Value);

    /// <summary>按追忆复苏等规则缩放数值后的展示文本（含固定数值词缀，计算请使用 <see cref="MemoryState.EffectiveAffixValue"/>）。</summary>
    public string DisplayTextScaled(double scale)
    {
        if (Math.Abs(scale - 1.0) < 1e-9)
        {
            return DisplayText;
        }

        return Tier.TextForScaledValue(Value * scale);
    }

    /// <summary>档位徽标：固有 / 随机为 T1 / T3 等；基础词条为空（档位由稀有度决定，界面显示稀有度档位标签「稀有 / 卓越 / 至臻」）。</summary>
    public string TierBadge => Definition.Slot == MemoryAffixSlot.Base ? string.Empty : "T" + Tier.Label;

    /// <summary>取同一词缀在其他档位 / 品质下的新实例。</summary>
    public MemoryAffixRef With(int tierIndex, double? ratio = null)
        => new(Definition, tierIndex, ratio ?? Ratio);

    public override string ToString() => $"{Definition.Name} {TierBadge} {Value}";
}
