using System.Collections.ObjectModel;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Affix;

namespace TorchlightBuild.Core.Talents;

/// <summary>天赋词缀的类型：天赋树上的三类节点（小型 / 中型 / 传奇中型天赋）与核心天赋。</summary>
public enum TalentAffixKind
{
    /// <summary>小型天赋（白色圆盘，最多 3 点，无前置）。</summary>
    Small,

    /// <summary>中型天赋（蓝紫圆盘，最多 3 点，需先点亮前置节点）。</summary>
    Medium,

    /// <summary>传奇中型天赋（金色圆盘，最多 1 点，需先点亮前置节点）。</summary>
    Legendary,

    /// <summary>核心天赋（12 / 24 点门槛，同组任选 1 个，不消耗天赋点）。</summary>
    Core,
}

/// <summary><see cref="TalentAffixKind"/> 的展示顺序、显示名与解析。</summary>
public static class TalentAffixKinds
{
    /// <summary>全部天赋词缀类型，顺序：小型 → 中型 → 传奇中型 → 核心天赋。</summary>
    public static IReadOnlyList<TalentAffixKind> All { get; } = new[]
    {
        TalentAffixKind.Small,
        TalentAffixKind.Medium,
        TalentAffixKind.Legendary,
        TalentAffixKind.Core,
    };

    /// <summary>类型显示名（中文）：小型天赋 / 中型天赋 / 传奇中型天赋 / 核心天赋。</summary>
    public static string DisplayName(this TalentAffixKind kind) => kind switch
    {
        TalentAffixKind.Small => "小型天赋",
        TalentAffixKind.Medium => "中型天赋",
        TalentAffixKind.Legendary => "传奇中型天赋",
        TalentAffixKind.Core => "核心天赋",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "未知的天赋词缀类型。"),
    };

    /// <summary>把天赋树节点类型（<see cref="TalentNodeKind"/>）转为天赋词缀类型。</summary>
    public static TalentAffixKind FromNodeKind(TalentNodeKind kind) => kind switch
    {
        TalentNodeKind.Small => TalentAffixKind.Small,
        TalentNodeKind.Medium => TalentAffixKind.Medium,
        TalentNodeKind.Legendary => TalentAffixKind.Legendary,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "未知的天赋节点类型。"),
    };

    /// <summary>按显示名（中文）解析类型；无法识别返回 <c>false</c>。</summary>
    public static bool TryParse(string? displayName, out TalentAffixKind kind)
    {
        if (!string.IsNullOrWhiteSpace(displayName))
        {
            string trimmed = displayName.Trim();
            foreach (TalentAffixKind candidate in All)
            {
                if (string.Equals(candidate.DisplayName(), trimmed, StringComparison.Ordinal))
                {
                    kind = candidate;
                    return true;
                }
            }
        }

        kind = default;
        return false;
    }
}

/// <summary>
/// 一条天赋词缀：天赋树上的一个天赋点（节点或核心天赋）及其效果文本（来自 talents.json 的 <c>description</c>）。
/// <para>
/// 与追忆词缀 / 装备词缀不同，天赋词缀没有档位区间：每个天赋点的效果是固定文本（多行用 <c>\n</c> 连接）。
/// 标签固定为 <c>{ 天赋, 天赋板名, 类型名 }</c>（与追忆词缀的 <c>{ 追忆, 追忆名, 词条位 }</c> 同构）。
/// </para>
/// </summary>
public sealed class TalentAffixDefinition
{
    // 「额外」词条写法：额外 +30% / 额外 -90% / 额外 8% 等（排除「额外造成 1 层」「额外诅咒」等普通用法）
    private static readonly Regex ExtraPattern = new(@"额外\s*[+-]?\s*\d", RegexOptions.Compiled);

    public TalentAffixDefinition(
        string id,
        string boardId,
        string boardName,
        bool boardIsGod,
        string nodeId,
        string name,
        TalentAffixKind kind,
        int requiredPoints,
        int maxPoints,
        string text)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("天赋词缀 id 不能为空。", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(boardId))
        {
            throw new ArgumentException($"天赋词缀 {id} 缺少天赋板 id。", nameof(boardId));
        }

        if (string.IsNullOrWhiteSpace(boardName))
        {
            throw new ArgumentException($"天赋词缀 {id} 缺少天赋板名称。", nameof(boardName));
        }

        if (string.IsNullOrWhiteSpace(nodeId))
        {
            throw new ArgumentException($"天赋词缀 {id} 缺少节点 id。", nameof(nodeId));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException($"天赋词缀 {id} 缺少名称。", nameof(name));
        }

        if (requiredPoints < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(requiredPoints), requiredPoints, $"天赋词缀 {id} 的门槛不能为负。");
        }

        if (maxPoints < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(maxPoints), maxPoints, $"天赋词缀 {id} 的可投入点数必须大于 0。");
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException($"天赋词缀 {id} 的效果文本不能为空。", nameof(text));
        }

        Id = id;
        BoardId = boardId;
        BoardName = boardName;
        BoardIsGod = boardIsGod;
        NodeId = nodeId;
        Name = name;
        Kind = kind;
        RequiredPoints = requiredPoints;
        MaxPoints = maxPoints;
        Text = text;
        Lines = new ReadOnlyCollection<string>(
            text.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0).ToList());
        EffectLines = new ReadOnlyCollection<string>(Lines.Where(line => !IsNoteLine(line)).ToList());
        Tags = new ReadOnlyCollection<string>(new[] { AffixTags.Talent, boardName, kind.DisplayName() });
    }

    /// <summary>全局唯一 id：<c>talent.{天赋板id}.{节点id}</c>（如 <c>talent.God_of_Might.n-2-0</c>、<c>talent.God_of_Might.c-12-0</c>）。</summary>
    public string Id { get; }

    /// <summary>天赋板 id（tlidb slug，如 <c>God_of_Might</c>）。</summary>
    public string BoardId { get; }

    /// <summary>天赋板名称（如「巨力之神」「勇者」）。</summary>
    public string BoardName { get; }

    /// <summary>是否为「……之神」基础天赋板（1 号槽位可选）；进阶板为 <c>false</c>。</summary>
    public bool BoardIsGod { get; }

    /// <summary>节点 id：天赋树节点形如 <c>n-列-行</c>，核心天赋形如 <c>c-12-0</c>。</summary>
    public string NodeId { get; }

    /// <summary>节点名称：天赋树节点为通用名（小型天赋 / 中型天赋 / 传奇中型天赋），核心天赋为专名（如「淘汰」）。</summary>
    public string Name { get; }

    /// <summary>天赋词缀类型。</summary>
    public TalentAffixKind Kind { get; }

    /// <summary>类型显示名（中文）。</summary>
    public string KindName => Kind.DisplayName();

    /// <summary>
    /// 门槛：天赋树节点 = 所在列的门槛（本板已投入点数达到 0 / 3 / 6 / 9 / 12 / 15 / 18 才可加点）；
    /// 核心天赋 = 解锁门槛（12 / 24 点）。
    /// </summary>
    public int RequiredPoints { get; }

    /// <summary>可投入点数：小型 / 中型天赋 3 点、传奇中型天赋 1 点；核心天赋固定 1（同组任选 1 个，不消耗天赋点）。</summary>
    public int MaxPoints { get; }

    /// <summary>效果文本（talents.json 的 description 原文，多行用 <c>\n</c> 连接，含「（神格生效上限：1）」等备注行）。</summary>
    public string Text { get; }

    /// <summary>按行拆分的效果文本（含备注行）。</summary>
    public IReadOnlyList<string> Lines { get; }

    /// <summary>效果词条行：去掉整行被括号包裹的备注行（如「（神格生效上限：1）」）后的 <see cref="Lines"/>。</summary>
    public IReadOnlyList<string> EffectLines { get; }

    /// <summary>标签：<c>{ 天赋, 天赋板名, 类型名 }</c>（如 <c>{ 天赋, 巨力之神, 小型天赋 }</c>）。</summary>
    public IReadOnlyList<string> Tags { get; }

    /// <summary>是否带「额外」词条写法（文本含「额外 +N」「额外 N%」等，排除「额外造成 1 层」等普通用法）。</summary>
    public bool IsExtra => ExtraPattern.IsMatch(Text);

    /// <summary>来源类别：<c>{天赋板名} · {类型名}</c>（如「巨力之神 · 小型天赋」「巨力之神 · 核心天赋」）。</summary>
    public string Category => $"{BoardName} · {KindName}";

    /// <summary>是否是整行被括号包裹的备注行（如「（神格生效上限：1）」）。</summary>
    public static bool IsNoteLine(string line)
    {
        if (line is null)
        {
            return false;
        }

        string trimmed = line.Trim();
        return trimmed.Length >= 2 && trimmed.StartsWith('（') && trimmed.EndsWith('）');
    }

    public override string ToString() => $"{Name}（{Id}）";
}
