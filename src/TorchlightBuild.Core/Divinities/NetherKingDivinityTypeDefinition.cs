using System.Collections.ObjectModel;

namespace TorchlightBuild.Core.Divinities;

/// <summary>「放逐」神格的一个放逐效果分支（如「放逐：破击」「放逐：斩击」）。</summary>
public sealed class NetherKingDivinityEffect
{
    public NetherKingDivinityEffect(string name, IReadOnlyList<string> lines)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("放逐效果名称不能为空。", nameof(name));
        }

        ArgumentNullException.ThrowIfNull(lines);
        if (lines.Count == 0 || lines.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException($"放逐效果 {name} 至少需要一行非空说明。", nameof(lines));
        }

        Name = name;
        Lines = new ReadOnlyCollection<string>(lines.ToList());
        Text = string.Join("\n", Lines);
    }

    /// <summary>效果名称（如「放逐：破击」）。</summary>
    public string Name { get; }

    /// <summary>效果说明行。</summary>
    public IReadOnlyList<string> Lines { get; }

    /// <summary>完整说明（多行用 <c>\n</c> 连接）。</summary>
    public string Text { get; }

    public override string ToString() => Name;
}

/// <summary>
/// 一种冥王神格（审判 / 侵染 / 放逐）：名称、图标、关键词、主效果描述与放逐分支。
/// 完整神格共 3 个孔位，每名角色最多安装 1 枚。
/// </summary>
public sealed class NetherKingDivinityTypeDefinition
{
    public NetherKingDivinityTypeDefinition(
        string id,
        string name,
        string shortName,
        string slug,
        string icon,
        string iconUrl,
        IReadOnlyList<string> keywords,
        string description,
        IReadOnlyList<NetherKingDivinityEffect> effects,
        string sourceUrl)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("冥王神格类型 id 不能为空。", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException($"冥王神格 {id} 缺少名称。", nameof(name));
        }

        if (string.IsNullOrWhiteSpace(shortName))
        {
            throw new ArgumentException($"冥王神格 {id} 缺少简称。", nameof(shortName));
        }

        if (string.IsNullOrWhiteSpace(description))
        {
            throw new ArgumentException($"冥王神格 {id} 缺少效果说明。", nameof(description));
        }

        ArgumentNullException.ThrowIfNull(keywords);
        ArgumentNullException.ThrowIfNull(effects);

        Id = id;
        Name = name;
        ShortName = shortName;
        Slug = slug ?? string.Empty;
        Icon = icon ?? string.Empty;
        IconUrl = iconUrl ?? string.Empty;
        Keywords = new ReadOnlyCollection<string>(keywords.ToList());
        Description = description;
        Effects = new ReadOnlyCollection<NetherKingDivinityEffect>(effects.ToList());
        SourceUrl = sourceUrl ?? string.Empty;
    }

    /// <summary>类型 id：<c>judgment</c> / <c>contamination</c> / <c>banishment</c>。</summary>
    public string Id { get; }

    /// <summary>完整名称（如「冥王的神格：审判」）。</summary>
    public string Name { get; }

    /// <summary>简称（审判 / 侵染 / 放逐）。</summary>
    public string ShortName { get; }

    /// <summary>tlidb 详情页 slug。</summary>
    public string Slug { get; }

    /// <summary>程序包内的图标文件名（Assets/Divinities 下）。</summary>
    public string Icon { get; }

    /// <summary>tlidb 原始图标地址（仅记录，不用于运行时加载）。</summary>
    public string IconUrl { get; }

    /// <summary>关键词（审判 / 侵染 / 放逐；放逐另有 10 个「效果：…」关键词）。</summary>
    public IReadOnlyList<string> Keywords { get; }

    /// <summary>主效果说明。</summary>
    public string Description { get; }

    /// <summary>附加效果分支（目前仅「放逐」有 10 条）。</summary>
    public IReadOnlyList<NetherKingDivinityEffect> Effects { get; }

    /// <summary>tlidb 详情页地址。</summary>
    public string SourceUrl { get; }

    /// <summary>关键词拼接文本。</summary>
    public string KeywordsText => string.Join(" · ", Keywords);

    public override string ToString() => Name;
}
