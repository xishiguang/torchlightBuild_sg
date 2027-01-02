namespace TorchlightBuild.Core.Prisms;

/// <summary>异度棱镜物品类别：普通 / 特殊 / 逆像。材料不属于棱镜本体，单独存放。</summary>
public enum PrismItemKind
{
    /// <summary>基础异度棱镜（保留类别；朦胧删除后当前数据已无此类别）。</summary>
    Normal,

    /// <summary>特殊异度棱镜（如「诡幻」与 22 种核心替换棱镜）。</summary>
    Special,

    /// <summary>逆像（与异度棱镜各最多安装 1 个）。</summary>
    Inverse,
}

/// <summary>异度棱镜的三个随机词缀孔位。</summary>
public enum PrismAffixSlot
{
    /// <summary>第 1 个孔位：棱镜影响范围词缀。</summary>
    Range,

    /// <summary>第 2 个孔位：棱镜附加效果词缀（棱镜校尺-稀有）。</summary>
    Rare,

    /// <summary>第 3 个孔位：棱镜传奇机制效果词缀（棱镜校尺-传奇）。</summary>
    Legendary,
}

/// <summary>异度棱镜词缀类别。</summary>
public enum PrismAffixKind
{
    /// <summary>影响范围词缀（7 种矩形范围）。</summary>
    Range,

    /// <summary>稀有附加效果词缀（棱镜校尺-稀有）。</summary>
    Rare,

    /// <summary>传奇机制效果词缀（棱镜校尺-传奇）。</summary>
    Legendary,

    /// <summary>棱镜物品基础词缀。</summary>
    Base,

    /// <summary>异化核心天赋随机词缀。</summary>
    AlteredCore,
}

/// <summary>枚举的显示名与孔位兼容规则。</summary>
public static class PrismAffixKinds
{
    public static string DisplayName(this PrismAffixKind kind) => kind switch
    {
        PrismAffixKind.Range => "影响范围",
        PrismAffixKind.Rare => "稀有附加效果",
        PrismAffixKind.Legendary => "传奇机制效果",
        PrismAffixKind.Base => "基础词缀",
        PrismAffixKind.AlteredCore => "异化核心",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "未知的异度棱镜词缀类别。"),
    };

    /// <summary>指定词缀是否可放入指定孔位。</summary>
    public static bool IsCompatible(this PrismAffixKind kind, PrismAffixSlot slot) => slot switch
    {
        PrismAffixSlot.Range => kind == PrismAffixKind.Range,
        PrismAffixSlot.Rare => kind == PrismAffixKind.Rare,
        PrismAffixSlot.Legendary => kind == PrismAffixKind.Legendary,
        _ => false,
    };
}

/// <summary>异度棱镜三个孔位的显示名与校准材料。</summary>
public static class PrismAffixSlots
{
    public static IReadOnlyList<PrismAffixSlot> All { get; } = new[]
    {
        PrismAffixSlot.Range,
        PrismAffixSlot.Rare,
        PrismAffixSlot.Legendary,
    };

    public static string DisplayName(this PrismAffixSlot slot) => slot switch
    {
        PrismAffixSlot.Range => "影响范围",
        PrismAffixSlot.Rare => "附加效果",
        PrismAffixSlot.Legendary => "传奇机制",
        _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, "未知的异度棱镜词缀孔位。"),
    };

    public static string Title(this PrismAffixSlot slot) => slot switch
    {
        PrismAffixSlot.Range => "第 1 孔位 · 影响范围",
        PrismAffixSlot.Rare => "第 2 孔位 · 附加效果",
        PrismAffixSlot.Legendary => "第 3 孔位 · 传奇机制",
        _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, "未知的异度棱镜词缀孔位。"),
    };

    /// <summary>对应校准材料：第 1 / 2 孔位为棱镜校尺-稀有，第 3 孔位为棱镜校尺-传奇。</summary>
    public static string GaugeName(this PrismAffixSlot slot)
        => slot == PrismAffixSlot.Legendary ? "棱镜校尺-传奇" : "棱镜校尺-稀有";

    /// <summary>对应棱镜水平仪档位（I / II / III）。</summary>
    public static string LevelerName(this PrismAffixSlot slot) => slot switch
    {
        PrismAffixSlot.Range => "棱镜水平仪 I",
        PrismAffixSlot.Rare => "棱镜水平仪 II",
        PrismAffixSlot.Legendary => "棱镜水平仪 III",
        _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, "未知的异度棱镜词缀孔位。"),
    };
}

/// <summary>棱镜物品类别显示名。</summary>
public static class PrismItemKinds
{
    public static string DisplayName(this PrismItemKind kind) => kind switch
    {
        PrismItemKind.Normal => "基础棱镜",
        PrismItemKind.Special => "特殊棱镜",
        PrismItemKind.Inverse => "逆像",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "未知的棱镜类别。"),
    };
}
