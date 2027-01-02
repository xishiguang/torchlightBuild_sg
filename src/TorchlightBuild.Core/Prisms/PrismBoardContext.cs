using TorchlightBuild.Core.Talents;

namespace TorchlightBuild.Core.Prisms;

/// <summary>
/// 某一块天赋板上的棱镜规则上下文（最多同时有 1 个异度棱镜 + 1 个逆像）。
/// 供天赋加点校验与界面展示查询：影响范围、额外加点次数、无视前置、词缀加成文本。
/// </summary>
public sealed class PrismBoardContext
{
    private readonly TalentTree? _tree;

    public PrismBoardContext(int boardSlotNumber, IReadOnlyList<PrismInstance> instances, TalentTree? tree = null)
    {
        if (boardSlotNumber < 1 || boardSlotNumber > TalentRules.SlotCount)
        {
            throw new ArgumentOutOfRangeException(nameof(boardSlotNumber), boardSlotNumber, "天赋板槽位必须为 1 ~ 4。");
        }

        BoardSlotNumber = boardSlotNumber;
        Instances = (instances ?? throw new ArgumentNullException(nameof(instances)))
            .Where(i => i is not null && i.IsInstalled && i.BoardSlotNumber == boardSlotNumber)
            .ToList();
        _tree = tree;
    }

    /// <summary>天赋板槽位（1 ~ 4）。</summary>
    public int BoardSlotNumber { get; }

    /// <summary>安装在本板上的棱镜（异度棱镜 / 逆像，按安装顺序）。</summary>
    public IReadOnlyList<PrismInstance> Instances { get; }

    /// <summary>本板是否存在任何已安装的棱镜。</summary>
    public bool HasAny => Instances.Count > 0;

    /// <summary>指定节点是否是某个棱镜的安装宿主（原效果被覆盖）。</summary>
    public bool IsHostNode(string? nodeId)
        => Instances.Any(i => i.IsHostNode(nodeId));

    /// <summary>覆盖指定节点的棱镜列表。</summary>
    public IReadOnlyList<PrismInstance> CoveringInstances(TalentTreeNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return Instances.Where(i => i.Covers(node)).ToList();
    }

    /// <summary>指定节点是否在任一棱镜的影响范围内。</summary>
    public bool Covers(TalentTreeNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return Instances.Any(i => i.Covers(node));
    }

    /// <summary>指定节点是否在任一棱镜的影响范围内（与 <see cref="Covers"/> 同义）。</summary>
    public bool IsInAnyRange(TalentTreeNode node) => Covers(node);

    /// <summary>
    /// 棱镜提供的额外加点次数：只统计传奇机制词缀的「范围内的所有…可额外加点 N 次」。
    /// 多个棱镜同时覆盖同一节点时相加。
    /// </summary>
    public int BonusMaxPoints(TalentTreeNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        int total = 0;
        foreach (PrismInstance instance in Instances)
        {
            if (!instance.Covers(node))
            {
                continue;
            }

            if (instance.LegendaryAffix is { } legendary && legendary.GrantsExtraPointsTo(node.Kind, out int points))
            {
                total += points;
            }
        }

        return total;
    }

    /// <summary>
    /// 指定节点是否因前置被棱镜替代、棱镜传奇机制或逆像映射区域而无视前置点数要求。
    /// </summary>
    public bool IgnoresPrerequisite(TalentTreeNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        // 棱镜替代前置节点时，直接后继无须再给宿主投入点数。列门槛仍由天赋板校验。
        if (node.PrerequisiteId is { } parent && IsHostNode(parent))
        {
            return true;
        }

        foreach (PrismInstance instance in Instances)
        {
            if (instance.Covers(node)
                && instance.LegendaryAffix is { } legendary
                && legendary.IgnoresPrerequisiteFor(node.Kind))
            {
                return true;
            }
        }

        return IsMirrorTarget(node);
    }

    /// <summary>
    /// 指定节点是否是逆像的镜像映射目标：把该节点左右镜像后的源位置落在逆像影响范围内，
    /// 且源位置存在实际天赋节点（提供 <c>tree</c> 时校验）。映射区域内的天赋无前置需求。
    /// </summary>
    public bool IsMirrorTarget(TalentTreeNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        foreach (PrismInstance instance in Instances)
        {
            if (IsMirrorTargetOf(instance, node))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>指定节点是否是某个逆像实例的镜像目标。</summary>
    public bool IsMirrorTargetOf(PrismInstance instance, TalentTreeNode node)
    {
        ArgumentNullException.ThrowIfNull(instance);
        ArgumentNullException.ThrowIfNull(node);
        if (!instance.IsInverse || !instance.IsInstalled)
        {
            return false;
        }

        int sourceColumn = MirrorColumn(node.Column);
        if (!instance.RangeShape.Contains(instance.PrismColumn, instance.PrismRow, sourceColumn, node.Row))
        {
            return false;
        }

        if (_tree is null)
        {
            return true;
        }

        foreach (TalentTreeNode source in _tree.Nodes)
        {
            if (source.Column == sourceColumn && source.Row == node.Row)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 指定节点受到棱镜影响时展示的词缀说明（稀有附加效果、额外加点、无视前置、宿主覆盖）。
    /// 供节点悬停提示使用；不包含需要「范围内激活 2 个传奇中型天赋」才生效的条件效果。
    /// </summary>
    public IReadOnlyList<string> EffectLinesFor(TalentTreeNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        var lines = new List<string>();
        foreach (PrismInstance instance in Instances)
        {
            if (instance.IsInverse && IsMirrorTargetOf(instance, node))
            {
                lines.Add($"逆像（{instance.Definition.ShortName}）映射目标：无前置需求；映射后的天赋基础效果为 -100%");
            }

            // 前置节点被棱镜覆盖时，后继节点无论是否在影响范围内都取消前置要求。
            if (node.PrerequisiteId is { } parentId && instance.IsHostNode(parentId))
            {
                lines.Add("前置位置被异度棱镜覆盖，已取消前置加点要求");
            }

            if (!instance.Covers(node))
            {
                continue;
            }

            if (instance.IsInverse)
            {
                lines.Add($"逆像（{instance.Definition.ShortName}）映射源：效果映射到第 {MirrorColumn(node.Column) + 1} 列");
            }

            if (instance.RareAffix is { } rare && rare.AppliesTo(node.Kind))
            {
                lines.Add($"异度棱镜（{instance.Definition.ShortName}）稀有：{rare.EffectText.Replace('\n', ' ')}");
            }

            if (instance.LegendaryAffix is { } legendary)
            {
                if (legendary.GrantsExtraPointsTo(node.Kind, out int points))
                {
                    lines.Add($"异度棱镜（{instance.Definition.ShortName}）：额外加点 +{points} 次");
                }

                if (legendary.IgnoresPrerequisiteFor(node.Kind))
                {
                    lines.Add($"异度棱镜（{instance.Definition.ShortName}）：无视前置点数要求");
                }
            }

            if (instance.IsHostNode(node.Id))
            {
                lines.Add($"该位置被异度棱镜「{instance.Definition.ShortName}」覆盖，无法加点，原本效果失效");
            }
        }

        return lines;
    }

    /// <summary>逆像镜像映射的目标列（以天赋板中轴左右镜像）。</summary>
    public static int MirrorColumn(int column) => TalentTreeRules.ColumnCount - 1 - column;
}
