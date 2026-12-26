namespace TorchlightBuild.Core.Affix;

/// <summary>
/// 词条类型：
/// <list type="bullet">
///   <item><see cref="Normal"/> 普通词条：同一属性键（同名）的数值相加，进入加法池。</item>
///   <item><see cref="Extra"/> 额外词条：同一属性键（同名）的数值相乘，每个额外词条贡献一个 (1 + 数值%) 的乘数。</item>
/// </list>
/// </summary>
public enum AffixKind
{
    /// <summary>普通词条：同名相加。</summary>
    Normal,

    /// <summary>额外词条：相乘。</summary>
    Extra,
}

/// <summary>词条数值的表达方式。</summary>
public enum AffixValueType
{
    /// <summary>固定值：直接加到属性上，例如 +25 力量、+12 火焰抗性。</summary>
    Flat,

    /// <summary>百分比：数值单位为百分点（12.5 表示 12.5%），作为百分比加成参与运算。</summary>
    Percent,
}
