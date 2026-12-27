namespace TorchlightBuild.Core.PactSpirits;

/// <summary>
/// 契约板上的一个手动规划节点。
/// 游戏内契约板节点数据不在 tlidb 页面中，因此名称 / 效果由用户在界面手动录入。
/// </summary>
public sealed class PactBoardNode
{
    internal PactBoardNode(string id, int regionIndex, PactBoardRing ring, int indexInRing, string label)
    {
        Id = id;
        RegionIndex = regionIndex;
        Ring = ring;
        IndexInRing = indexInRing;
        DefaultLabel = label;
        Label = label;
    }

    /// <summary>默认节点名称（用户未修改时使用）。</summary>
    public string DefaultLabel { get; }

    /// <summary>稳定节点 id（如 <c>r0-inner-0</c>）。</summary>
    public string Id { get; }

    /// <summary>区域序号（0 ~ 2）。</summary>
    public int RegionIndex { get; }

    /// <summary>环位（内 / 中 / 外）。</summary>
    public PactBoardRing Ring { get; }

    /// <summary>本环位内的序号（从 0 开始）。</summary>
    public int IndexInRing { get; }

    /// <summary>手动录入的节点名称。</summary>
    public string Label { get; set; }

    /// <summary>手动录入的节点效果。</summary>
    public string Effect { get; set; } = string.Empty;

    /// <summary>是否规划为已点亮。</summary>
    public bool IsActive { get; set; }

    /// <summary>点亮该节点消耗的契约点（1）。</summary>
    public int Cost { get; set; } = 1;

    public override string ToString() => $"{Label}（{(IsActive ? "已点亮" : "未点亮")}）";
}

/// <summary>
/// 战斗契约板的手动规划（3 个区域 × 内环 6 / 中环 3 / 外环 1，共 30 个节点）。
/// 帮助手册：契约板分为战斗契约板与掉落契约板，每个契约板包含三个区域；
/// 本类用于复刻游戏内契约板的三环三区布局并让用户手动录入节点信息。
/// </summary>
public sealed class PactBoardPlan
{
    public const int RegionCount = 3;
    public const int InnerPerRegion = 6;
    public const int MiddlePerRegion = 3;
    public const int OuterPerRegion = 1;
    public const int NodesPerRegion = InnerPerRegion + MiddlePerRegion + OuterPerRegion;
    public const int NodeCount = RegionCount * NodesPerRegion;
    public const int DefaultManualBasePoints = 24;

    private readonly List<PactBoardNode> _nodes;

    private PactBoardPlan(string name, List<PactBoardNode> nodes)
    {
        Name = name;
        _nodes = nodes;
    }

    /// <summary>契约板名称（战斗契约板）。</summary>
    public string Name { get; }

    /// <summary>全部节点（区域顺序 → 内环 → 中环 → 外环 → 环内序号）。</summary>
    public IReadOnlyList<PactBoardNode> Nodes => _nodes;

    /// <summary>手动录入的基础契约点（默认 24；由用户按角色等级 / 进度调整）。</summary>
    public int ManualBasePoints { get; set; } = DefaultManualBasePoints;

    /// <summary>已点亮节点消耗的契约点合计。</summary>
    public int UsedPoints => _nodes.Where(node => node.IsActive).Sum(node => node.Cost);

    /// <summary>已点亮节点数量。</summary>
    public int ActiveNodeCount => _nodes.Count(node => node.IsActive);

    /// <summary>区域显示名（区域一 / 区域二 / 区域三）。</summary>
    public static string RegionName(int regionIndex) => regionIndex switch
    {
        0 => "区域一",
        1 => "区域二",
        2 => "区域三",
        _ => throw new ArgumentOutOfRangeException(nameof(regionIndex), regionIndex, "契约板只有 3 个区域。"),
    };

    /// <summary>环位显示名（内环 / 中环 / 外环）。</summary>
    public static string RingName(PactBoardRing ring) => ring switch
    {
        PactBoardRing.Inner => "内环",
        PactBoardRing.Middle => "中环",
        PactBoardRing.Outer => "外环",
        _ => throw new ArgumentOutOfRangeException(nameof(ring), ring, "未知的契约板环位。"),
    };

    /// <summary>创建默认的手动规划板（节点名称为默认占位，可在界面修改）。</summary>
    public static PactBoardPlan CreateDefault(string name = "战斗契约板")
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("契约板名称不能为空。", nameof(name));
        }

        var nodes = new List<PactBoardNode>(NodeCount);
        for (int region = 0; region < RegionCount; region++)
        {
            string regionName = RegionName(region);
            for (int i = 0; i < InnerPerRegion; i++)
            {
                nodes.Add(new PactBoardNode(
                    $"r{region}-inner-{i}",
                    region,
                    PactBoardRing.Inner,
                    i,
                    $"{regionName} · 内环 {i + 1}"));
            }

            for (int i = 0; i < MiddlePerRegion; i++)
            {
                nodes.Add(new PactBoardNode(
                    $"r{region}-middle-{i}",
                    region,
                    PactBoardRing.Middle,
                    i,
                    $"{regionName} · 中环 {i + 1}"));
            }

            for (int i = 0; i < OuterPerRegion; i++)
            {
                nodes.Add(new PactBoardNode(
                    $"r{region}-outer-{i}",
                    region,
                    PactBoardRing.Outer,
                    i,
                    $"{regionName} · 外环 {i + 1}"));
            }
        }

        return new PactBoardPlan(name, nodes);
    }

    /// <summary>按 id 查找节点；找不到返回 null。</summary>
    public PactBoardNode? FindNode(string? nodeId)
        => !string.IsNullOrWhiteSpace(nodeId) ? _nodes.FirstOrDefault(node => node.Id == nodeId) : null;

    /// <summary>设置节点是否点亮；节点不存在返回 false。</summary>
    public bool SetNodeActive(string? nodeId, bool active)
    {
        PactBoardNode? node = FindNode(nodeId);
        if (node is null || node.IsActive == active)
        {
            return false;
        }

        node.IsActive = active;
        return true;
    }

    /// <summary>更新节点的名称与效果（手动录入）；节点不存在返回 false。</summary>
    public bool UpdateNode(string? nodeId, string? label, string? effect)
    {
        PactBoardNode? node = FindNode(nodeId);
        if (node is null)
        {
            return false;
        }

        string newLabel = string.IsNullOrWhiteSpace(label) ? node.Label : label.Trim();
        string newEffect = (effect ?? string.Empty).Trim();
        if (string.Equals(node.Label, newLabel, StringComparison.Ordinal)
            && string.Equals(node.Effect, newEffect, StringComparison.Ordinal))
        {
            return false;
        }

        node.Label = newLabel;
        node.Effect = newEffect;
        return true;
    }

    /// <summary>返回指定区域 / 环位已点亮数量。</summary>
    public int ActiveCount(int regionIndex, PactBoardRing ring)
        => _nodes.Count(node => node.RegionIndex == regionIndex && node.Ring == ring && node.IsActive);

    /// <summary>重置为默认：清空所有点亮与手动效果，基础点数恢复默认。</summary>
    public void Reset()
    {
        ManualBasePoints = DefaultManualBasePoints;
        foreach (PactBoardNode node in _nodes)
        {
            node.IsActive = false;
            node.Label = node.DefaultLabel;
            node.Effect = string.Empty;
        }
    }
}
