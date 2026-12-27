using System.Collections.ObjectModel;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Affix;

namespace TorchlightBuild.Core.Divinities;

/// <summary>
/// 一条冥王天赋点（冥王神格词缀）：来自 tlidb「冥王 /116」列表，一条词缀对应一个天赋点与固定效果文本。
/// 与追忆 / 装备词缀不同，冥王天赋点没有数值档位与波动区间。
/// </summary>
public sealed class NetherKingDivinityAffixDefinition
{
    // 「额外」词条写法：额外 +30% / 额外 -90% / 额外 8% 等（排除「额外造成 1 层」「额外诅咒」等普通用法）
    private static readonly Regex ExtraPattern = new(@"额外\s*[+-]?\s*\d", RegexOptions.Compiled);
    private static readonly Regex CapPattern = new(@"（神格生效上限：(\d+)）", RegexOptions.Compiled);

    public NetherKingDivinityAffixDefinition(
        string id,
        string sourceId,
        NetherKingDivinityAffixKind kind,
        string text)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("冥王天赋点词缀 id 不能为空。", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(sourceId))
        {
            throw new ArgumentException($"冥王天赋点词缀 {id} 缺少 tlidb 节点 id。", nameof(sourceId));
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException($"冥王天赋点词缀 {id} 缺少效果文本。", nameof(text));
        }

        Id = id;
        SourceId = sourceId;
        Kind = kind;
        Text = text;
        Match capMatch = CapPattern.Match(text);
        Cap = capMatch.Success && int.TryParse(capMatch.Groups[1].Value, out int cap) && cap > 0 ? cap : null;
        Lines = new ReadOnlyCollection<string>(
            text.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0).ToList());
        Tags = new ReadOnlyCollection<string>(new[] { AffixTags.Divinity, "冥王的神格", kind.DisplayName() });
    }

    /// <summary>全局唯一 id：<c>divinity.nether-king.{tlidb 节点 id}</c>（如 <c>divinity.nether-king.90000000</c>）。</summary>
    public string Id { get; }

    /// <summary>tlidb 冥王天赋点节点 id（如 <c>90000000</c>）。</summary>
    public string SourceId { get; }

    /// <summary>分类：小型 / 中型 / 传奇中型 / 至臻。</summary>
    public NetherKingDivinityAffixKind Kind { get; }

    /// <summary>分类完整显示名（小型冥王天赋点 / 中型冥王天赋点 / 传奇中型冥王天赋点 / 至臻冥王天赋点）。</summary>
    public string KindName => Kind.DisplayName();

    /// <summary>分类简称（小型 / 中型 / 传奇中型 / 至臻）。</summary>
    public string KindShortName => Kind.ShortName();

    /// <summary>名称：与天赋点一致，取分类显示名。</summary>
    public string Name => KindName;

    /// <summary>效果文本（多行用 <c>\n</c> 连接）。</summary>
    public string Text { get; }

    /// <summary>从效果文本解析的神格生效上限（无标注为 null）。</summary>
    public int? Cap { get; }

    public bool HasCap => Cap is not null;

    public string CapText => Cap is null ? string.Empty : $"神格生效上限：{Cap}";

    /// <summary>按行拆分的效果文本。</summary>
    public IReadOnlyList<string> Lines { get; }

    /// <summary>标签：<c>{ 神格, 冥王的神格, 分类显示名 }</c>。</summary>
    public IReadOnlyList<string> Tags { get; }

    /// <summary>来源类别：<c>冥王的神格 · {分类显示名}</c>。</summary>
    public string Category => $"冥王的神格 · {KindName}";

    /// <summary>是否带「额外」词条写法（文本含「额外 +N」「额外 N%」等，排除「额外造成 1 层」等普通用法）。</summary>
    public bool IsExtra => ExtraPattern.IsMatch(Text);

    public override string ToString() => $"{KindName}（{Id}）";
}
