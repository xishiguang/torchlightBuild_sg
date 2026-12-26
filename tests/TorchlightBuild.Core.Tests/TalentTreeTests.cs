using TorchlightBuild.Core.Talents;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 天赋树数据（30 块板各自的节点 / 连线 / 核心天赋）与加点规则：
/// 列门槛（0/3/6/9/12/15/18）、前置节点、共享总池（等级 − 1 + 16）、
/// 核心天赋（不耗点、达门槛任选 1 个、组内互斥、跌破门槛自动清空）、减点合法性与 LIFO 裁剪。
/// </summary>
public class TalentTreeTests
{
    private static readonly TalentDatabase Db = TalentDatabase.Default;

    // ---------- 数据完整性 ----------

    [Fact]
    public void EveryBoard_Has_Tree_With_Nodes_Edges_And_CoreTalents()
    {
        Assert.All(Db.Boards, board =>
        {
            TalentTree tree = board.Tree;
            Assert.InRange(tree.Nodes.Count, 20, 35);
            Assert.NotEmpty(tree.Edges);
            Assert.NotEmpty(tree.CoreNodes);
            Assert.Equal(TalentTreeRules.ColumnCount, 7);
            Assert.Equal(TalentTreeRules.RowCount, 5);
        });
    }

    [Fact]
    public void Nodes_Follow_Column_Threshold_And_Kind_Rules()
    {
        Assert.All(Db.Boards, board =>
        {
            TalentTree tree = board.Tree;
            Assert.Equal(
                tree.Nodes.Count(n => n.PrerequisiteId is not null),
                tree.Edges.Count);

            Assert.All(tree.Nodes, node =>
            {
                Assert.False(string.IsNullOrWhiteSpace(node.Id));
                Assert.False(string.IsNullOrWhiteSpace(node.Name));
                Assert.False(string.IsNullOrWhiteSpace(node.Icon));
                Assert.EndsWith(".png", node.Icon);
                Assert.Equal(TalentTreeRules.ColumnThreshold(node.Column), node.RequiredPoints);
                Assert.InRange(node.Column, 0, TalentTreeRules.ColumnCount - 1);
                Assert.InRange(node.Row, 0, TalentTreeRules.RowCount - 1);

                if (node.Kind == TalentNodeKind.Legendary)
                {
                    Assert.Equal(1, node.MaxPoints);
                    Assert.NotNull(node.PrerequisiteId);
                }
                else
                {
                    Assert.Equal(TalentTreeRules.MaxPointsPerNode, node.MaxPoints);
                }

                if (node.Kind == TalentNodeKind.Small)
                {
                    Assert.Null(node.PrerequisiteId);
                }
                else
                {
                    TalentTreeNode prerequisite = tree.FindNode(node.PrerequisiteId)!;
                    Assert.NotNull(prerequisite);
                    Assert.True(prerequisite.Column < node.Column);
                    Assert.Contains(new TalentTreeEdge(prerequisite.Id, node.Id), tree.Edges);
                }

                Assert.False(string.IsNullOrWhiteSpace(node.Description));
                Assert.Equal(TalentTreeRules.KindName(node.Kind), node.Name);
            });
        });
    }

    [Fact]
    public void Gods_Have_Six_CoreTalents_Three_At_Twelve_And_Three_At_TwentyFour()
    {
        Assert.All(Db.Gods, god =>
        {
            TalentTree tree = god.Tree;
            Assert.Equal(6, tree.CoreNodes.Count);
            Assert.Equal(new[] { 12, 24 }, tree.CoreThresholds.ToArray());
            Assert.Equal(3, tree.CoreGroup(12).Count);
            Assert.Equal(3, tree.CoreGroup(24).Count);
            Assert.Equal(new[] { 0, 1, 2 }, tree.CoreGroup(12).Select(c => c.Order).ToArray());
            Assert.Equal(new[] { 0, 1, 2 }, tree.CoreGroup(24).Select(c => c.Order).ToArray());
        });
    }

    [Fact]
    public void AdvancedBoards_Have_Four_CoreTalents_All_At_TwentyFour()
    {
        Assert.All(Db.AdvancedBoards, board =>
        {
            TalentTree tree = board.Tree;
            Assert.Equal(4, tree.CoreNodes.Count);
            Assert.Equal(new[] { 24 }, tree.CoreThresholds.ToArray());
            Assert.Equal(4, tree.CoreGroup(24).Count);
            Assert.Equal(new[] { 0, 1, 2, 3 }, tree.CoreGroup(24).Select(c => c.Order).ToArray());
        });

        Assert.All(Db.Boards.SelectMany(b => b.Tree.CoreNodes), core =>
        {
            Assert.False(string.IsNullOrWhiteSpace(core.Name));
            Assert.EndsWith(".png", core.Icon);
            Assert.False(string.IsNullOrWhiteSpace(core.Description));
        });
    }

    [Fact]
    public void GodOfMight_Matches_Tlidb_Tree()
    {
        TalentTree tree = Db.Find("God_of_Might")!.Tree;
        Assert.Equal(26, tree.Nodes.Count);
        Assert.Equal(14, tree.Edges.Count);
        Assert.Equal(
            new[] { "淘汰", "借势", "坚韧", "势大力沉", "藏巧于拙", "审判" },
            tree.CoreNodes.Select(c => c.Name).ToArray());

        // 第 0 列只有一个 0 点门槛的小型天赋（+9% 伤害）
        TalentTreeNode root = Assert.Single(tree.Nodes, n => n.Column == 0);
        Assert.Equal("n-0-2", root.Id);
        Assert.Equal(TalentNodeKind.Small, root.Kind);
        Assert.Equal(0, root.RequiredPoints);
        Assert.Equal("+9% 伤害", root.Description);

        // 传奇中型天赋最多 1 点，位于最右列且需要前置
        TalentTreeNode legendary = tree.FindNode("n-6-0")!;
        Assert.Equal(TalentNodeKind.Legendary, legendary.Kind);
        Assert.Equal(1, legendary.MaxPoints);
        Assert.Equal(18, legendary.RequiredPoints);
        Assert.Equal("n-5-0", legendary.PrerequisiteId);
        Assert.Equal(new[] { "n-6-0" }, tree.DependentsOf("n-5-0").ToArray());
    }

    // ---------- 加点规则（合成小树，便于逐条验证）----------

    private static TalentTree CreateTree()
    {
        // a / d 为 0 点列的两个小型天赋；m 需要 a；l（传奇）与 s 需要本板 6 点；l 还需要 m
        TalentTreeNode a = new("a", "小型天赋", TalentNodeKind.Small, 3, 0, 0, 0, "a.png", "a");
        TalentTreeNode d = new("d", "小型天赋", TalentNodeKind.Small, 3, 0, 1, 0, "d.png", "d");
        TalentTreeNode m = new("m", "中型天赋", TalentNodeKind.Medium, 3, 1, 0, 3, "m.png", "m", "a");
        TalentTreeNode l = new("l", "传奇中型天赋", TalentNodeKind.Legendary, 1, 2, 0, 6, "l.png", "l", "m");
        TalentTreeNode s = new("s", "小型天赋", TalentNodeKind.Small, 3, 2, 1, 6, "s.png", "s");

        TalentCoreNode[] cores =
        {
            new("c-6-0", "核心甲", 6, 0, "c1.png", "c1"),
            new("c-6-1", "核心乙", 6, 1, "c2.png", "c2"),
            new("c-6-2", "核心丙", 6, 2, "c3.png", "c3"),
            new("c-12-0", "核心丁", 12, 0, "c4.png", "c4"),
            new("c-12-1", "核心戊", 12, 1, "c5.png", "c5"),
            new("c-12-2", "核心己", 12, 2, "c6.png", "c6"),
        };

        return new TalentTree(
            new[] { a, d, m, l, s },
            new[] { new TalentTreeEdge("a", "m"), new TalentTreeEdge("m", "l") },
            cores);
    }

    private static TalentBoard CreateBoard()
    {
        TalentTree tree = CreateTree();
        return new TalentBoard(
            "Test_Board", "测试板", false, "God_of_Might", "巨力之神", "Theme_Might", "传承", "测试用", "力量",
            new[] { "测试" }, "测试用", "t.png", tree);
    }

    private static TalentBoardAllocation CreateAllocation() => new(CreateBoard());

    [Fact]
    public void Fresh_Allocation_Is_Empty()
    {
        TalentBoardAllocation allocation = CreateAllocation();
        Assert.Equal(0, allocation.Spent);
        Assert.All(allocation.Tree.Nodes, n => Assert.Equal(0, allocation.PointsOf(n.Id)));
        Assert.Null(allocation.SelectedCoreFor(6));
        Assert.Null(allocation.SelectedCoreFor(12));
        Assert.False(allocation.IsCoreSelected("c-6-0"));
        Assert.True(allocation.IsPrerequisiteActive(allocation.Tree.FindNode("a")!));
    }

    [Fact]
    public void Column_Threshold_Gives_BoardPoints_Block()
    {
        TalentBoardAllocation allocation = CreateAllocation();

        Assert.Equal(TalentAllocateBlock.BoardPoints, allocation.CanAllocate("m", 16));
        Assert.Equal(TalentAllocateBlock.BoardPoints, allocation.CanAllocate("s", 16));
        Assert.Equal(TalentAllocateBlock.BoardPoints, allocation.CanAllocate("l", 16));
        Assert.False(allocation.TryAllocate("m", 16));
        Assert.Equal(0, allocation.Spent);

        // 0 点列的两个小点可直接加
        Assert.Equal(TalentAllocateBlock.None, allocation.CanAllocate("a", 16));
        Assert.Equal(TalentAllocateBlock.None, allocation.CanAllocate("d", 16));
    }

    [Fact]
    public void Medium_Requires_Prerequisite_Small_Maxed()
    {
        TalentBoardAllocation allocation = CreateAllocation();

        // 3 点全投在 d 上，达到第 1 列门槛但 a 未激活
        Assert.True(allocation.TryAllocate("d", 20));
        Assert.True(allocation.TryAllocate("d", 20));
        Assert.True(allocation.TryAllocate("d", 20));
        Assert.Equal(3, allocation.Spent);
        Assert.Equal(TalentAllocateBlock.Prerequisite, allocation.CanAllocate("m", 17));
        Assert.False(allocation.TryAllocate("m", 17));

        // a 只投 1 点（已激活但未点满 3/3）：中型天赋仍不能点
        Assert.True(allocation.TryAllocate("a", 17));
        Assert.False(allocation.IsPrerequisiteActive(allocation.Tree.FindNode("m")!));
        Assert.Equal(TalentAllocateBlock.Prerequisite, allocation.CanAllocate("m", 16));
        Assert.False(allocation.TryAllocate("m", 16));

        // a 投到 2 点同样不行
        Assert.True(allocation.TryAllocate("a", 15));
        Assert.Equal(TalentAllocateBlock.Prerequisite, allocation.CanAllocate("m", 15));

        // a 加满 3/3 后 m 可加点
        Assert.True(allocation.TryAllocate("a", 14));
        Assert.True(allocation.IsPrerequisiteActive(allocation.Tree.FindNode("m")!));
        Assert.Equal(TalentAllocateBlock.None, allocation.CanAllocate("m", 13));
        Assert.True(allocation.TryAllocate("m", 13));
        Assert.Equal(1, allocation.PointsOf("m"));
        Assert.Equal(7, allocation.Spent);

        // 前置传奇 / 非中型节点仍按「至少 1 点」判定
        Assert.Equal(1, TalentBoardAllocation.RequiredPrerequisitePoints(allocation.Tree.FindNode("l")!, allocation.Tree.FindNode("m")!));
        Assert.Equal(3, TalentBoardAllocation.RequiredPrerequisitePoints(allocation.Tree.FindNode("m")!, allocation.Tree.FindNode("a")!));
        Assert.Equal(0, TalentBoardAllocation.RequiredPrerequisitePoints(allocation.Tree.FindNode("a")!, null));
    }

    [Fact]
    public void Medium_On_Real_Board_Requires_Full_Small_Prerequisite()
    {
        // 真实天赋板：巨力之神 n-2-1（中型，列门槛 6）前置 n-1-1（小型 3 点，前置无）
        TalentBoardAllocation allocation = new(Db.Find("God_of_Might")!);
        Allocate(allocation, "n-0-2", 3, 40);
        Allocate(allocation, "n-1-3", 3, 37);
        Assert.Equal(6, allocation.Spent);
        Assert.Equal(TalentAllocateBlock.Prerequisite, allocation.CanAllocate("n-2-1", 34));

        Assert.True(allocation.TryAllocate("n-1-1", 34)); // 前置 1/3
        Assert.Equal(TalentAllocateBlock.Prerequisite, allocation.CanAllocate("n-2-1", 33));

        Assert.True(allocation.TryAllocate("n-1-1", 33)); // 前置 2/3
        Assert.Equal(TalentAllocateBlock.Prerequisite, allocation.CanAllocate("n-2-1", 32));

        Assert.True(allocation.TryAllocate("n-1-1", 32)); // 前置 3/3
        Assert.Equal(TalentAllocateBlock.None, allocation.CanAllocate("n-2-1", 31));
        Assert.True(allocation.TryAllocate("n-2-1", 31));
        Assert.Equal(1, allocation.PointsOf("n-2-1"));

        // 中型天赋已加点时，前置小型天赋不能减到未满 3 点
        Assert.False(allocation.CanDeallocate("n-1-1", out _));
        Assert.False(allocation.TryDeallocate("n-1-1"));
    }

    [Fact]
    public void Maxed_And_NoPoints_Blocks_Are_Reported()
    {
        TalentBoardAllocation allocation = CreateAllocation();
        Assert.True(allocation.TryAllocate("a", 16));
        Assert.True(allocation.TryAllocate("a", 15));
        Assert.True(allocation.TryAllocate("a", 14));

        Assert.Equal(3, allocation.PointsOf("a"));
        Assert.Equal(TalentAllocateBlock.Maxed, allocation.CanAllocate("a", 13));
        Assert.False(allocation.TryAllocate("a", 13));

        // 剩余可用为 0 时，即使节点可加也返回 NoPoints
        Assert.Equal(TalentAllocateBlock.NoPoints, allocation.CanAllocate("m", 0));
        Assert.Equal(TalentAllocateBlock.NoPoints, allocation.CanAllocate("d", -1));
        Assert.False(allocation.TryAllocate("m", 0));
        Assert.Equal(3, allocation.Spent);

        // 分配剩余的 13 点：d 3 点 + m 3 点 + s 3 点 + l 1 点 + 其余 3 点（d 已满后只能再加 s 到满? s 为 3 点）
        Assert.True(allocation.TryAllocate("m", 13)); // spent 4
        Assert.True(allocation.TryAllocate("d", 12)); // 5
        Assert.True(allocation.TryAllocate("d", 11)); // 6
        Assert.True(allocation.TryAllocate("d", 10)); // 7
        Assert.True(allocation.TryAllocate("s", 9));  // 8
        Assert.True(allocation.TryAllocate("s", 8));  // 9
        Assert.True(allocation.TryAllocate("l", 7));  // 10
        Assert.True(allocation.TryAllocate("m", 6));  // 11
        Assert.True(allocation.TryAllocate("m", 5));  // 12
        Assert.Equal(12, allocation.Spent);
        Assert.Equal(TalentAllocateBlock.Maxed, allocation.CanAllocate("m", 4));
        Assert.Equal(TalentAllocateBlock.Maxed, allocation.CanAllocate("l", 4));
        Assert.Equal(TalentAllocateBlock.None, allocation.CanAllocate("s", 4));
    }

    [Fact]
    public void Deallocate_Requires_Dependents_Removed_First()
    {
        TalentBoardAllocation allocation = CreateAllocation();
        Allocate(allocation, "a", 3);
        Assert.True(allocation.TryAllocate("m", 20)); // spent 4
        Assert.True(allocation.TryAllocate("d", 20));
        Assert.True(allocation.TryAllocate("d", 20)); // spent 6

        // 前置 a 未满 3 点会破坏已加点的中型 m：a 从 3 减到 2 被拒绝
        Assert.False(allocation.CanDeallocate("a", out string? reason));
        Assert.Contains("后续", reason);
        Assert.False(allocation.TryDeallocate("a"));
        Assert.Equal(3, allocation.PointsOf("a"));

        // 先取消后续 m（m 减到 0 后，d 门槛 0、spent 仍够）即可减 a
        Assert.True(allocation.TryDeallocate("m"));
        Assert.Equal(0, allocation.PointsOf("m"));
        Assert.True(allocation.TryDeallocate("a"));
        Assert.True(allocation.TryDeallocate("a"));
        Assert.Equal(1, allocation.PointsOf("a"));
        Assert.Equal(3, allocation.Spent);
        Assert.True(allocation.TryDeallocate("a"));
        Assert.Equal(0, allocation.PointsOf("a"));
        Assert.Equal(2, allocation.Spent);
    }

    [Fact]
    public void Deallocate_Cannot_Drop_Board_Points_Below_Other_Allocated_Nodes_Threshold()
    {
        TalentBoardAllocation allocation = CreateAllocation();
        Allocate(allocation, "d", 3, 16);
        Allocate(allocation, "a", 3); // spent 6
        Assert.True(allocation.TryAllocate("s", 10)); // spent 7，s 门槛 6

        // 减 d：spent 6 仍 ≥ s 门槛 6 → 合法
        Assert.True(allocation.CanDeallocate("d", out _));
        Assert.True(allocation.TryDeallocate("d"));
        Assert.Equal(6, allocation.Spent);

        // 再减 d：spent 5 < s 门槛 6 → 拒绝
        Assert.False(allocation.CanDeallocate("d", out string? reason));
        Assert.Contains("门槛", reason);
        Assert.False(allocation.TryDeallocate("d"));

        // 减 a 同理被 s 的门槛拦住
        Assert.False(allocation.CanDeallocate("a", out reason));
        Assert.Contains("门槛", reason);

        // 先把 s 减掉才可继续减
        Assert.True(allocation.TryDeallocate("s"));
        Assert.True(allocation.TryDeallocate("d"));
    }

    [Fact]
    public void Deallocate_On_Empty_Node_Is_Rejected()
    {
        TalentBoardAllocation allocation = CreateAllocation();
        Assert.False(allocation.CanDeallocate("a", out string? reason));
        Assert.Equal("尚未投入天赋点。", reason);
        Assert.False(allocation.TryDeallocate("a"));
        Assert.Equal(0, allocation.Spent);
    }

    [Fact]
    public void CoreTalents_Require_Threshold_Are_Mutually_Exclusive_And_Dont_Cost_Points()
    {
        TalentBoardAllocation allocation = CreateAllocation();

        // 未达 6 点：不能选
        Assert.False(allocation.TrySelectCore("c-6-0"));
        Assert.Null(allocation.SelectedCoreFor(6));

        Allocate(allocation, "a", 3);
        Allocate(allocation, "d", 3);
        Assert.Equal(6, allocation.Spent);

        Assert.True(allocation.TrySelectCore("c-6-0"));
        Assert.True(allocation.IsCoreSelected("c-6-0"));
        Assert.Equal("c-6-0", allocation.SelectedCoreFor(6)!.Id);
        Assert.Equal(6, allocation.Spent); // 核心天赋不消耗天赋点

        // 12 点组仍锁着
        Assert.False(allocation.TrySelectCore("c-12-0"));
        Assert.Null(allocation.SelectedCoreFor(12));

        // 同组互斥：选另一个直接替换
        Assert.True(allocation.TrySelectCore("c-6-1"));
        Assert.False(allocation.IsCoreSelected("c-6-0"));
        Assert.True(allocation.IsCoreSelected("c-6-1"));
        Assert.Equal("c-6-1", allocation.SelectedCoreFor(6)!.Id);

        // 取消选择
        Assert.True(allocation.TryDeselectCore("c-6-1"));
        Assert.Null(allocation.SelectedCoreFor(6));
        Assert.False(allocation.TryDeselectCore("c-6-1"));

        // 可以重新选回；再补到 12 点后可同时选 12 点组（两组互不影响）
        Assert.True(allocation.TrySelectCore("c-6-0"));
        Allocate(allocation, "s", 3);
        Allocate(allocation, "m", 3); // spent 12
        Assert.Equal(12, allocation.Spent);
        Assert.True(allocation.TrySelectCore("c-12-2"));
        Assert.Equal("c-6-0", allocation.SelectedCoreFor(6)!.Id);
        Assert.Equal("c-12-2", allocation.SelectedCoreFor(12)!.Id);
    }

    [Fact]
    public void Dropping_Below_Threshold_Clears_Core_Selection_Automatically()
    {
        TalentBoardAllocation allocation = CreateAllocation();
        Allocate(allocation, "a", 3);
        Allocate(allocation, "d", 3);
        Assert.True(allocation.TrySelectCore("c-6-0"));

        Assert.True(allocation.TryDeallocate("d"));
        Assert.Equal(5, allocation.Spent);
        Assert.Null(allocation.SelectedCoreFor(6));
        Assert.False(allocation.IsCoreSelected("c-6-0"));
        Assert.False(allocation.TrySelectCore("c-6-0"));

        // 12 点组同理
        Assert.True(allocation.TryAllocate("d", 11)); // 6
        Allocate(allocation, "m", 3);
        Allocate(allocation, "s", 3); // 12
        Assert.Equal(12, allocation.Spent);
        Assert.True(allocation.TrySelectCore("c-12-1"));
        Assert.True(allocation.TryDeallocate("s")); // 11
        Assert.Null(allocation.SelectedCoreFor(12));
    }

    [Fact]
    public void Reset_Clears_Points_And_Core_Selections_But_Keeps_Tree()
    {
        TalentBoardAllocation allocation = CreateAllocation();
        Allocate(allocation, "a", 3);
        Allocate(allocation, "d", 3);
        Assert.True(allocation.TrySelectCore("c-6-0"));

        allocation.Reset();

        Assert.Equal(0, allocation.Spent);
        Assert.All(allocation.Tree.Nodes, n => Assert.Equal(0, allocation.PointsOf(n.Id)));
        Assert.Null(allocation.SelectedCoreFor(6));
        Assert.NotNull(allocation.Board);
        Assert.True(allocation.TryAllocate("d", 16)); // 重置后仍可正常加点
    }

    [Fact]
    public void Invalid_Ids_And_Thresholds_Are_Rejected()
    {
        TalentBoardAllocation allocation = CreateAllocation();
        Assert.Throws<ArgumentException>(() => allocation.PointsOf("nope"));
        Assert.Throws<ArgumentException>(() => allocation.CanAllocate("nope", 10));
        Assert.Throws<ArgumentException>(() => allocation.TrySelectCore("nope"));
        Assert.Throws<ArgumentException>(() => allocation.IsCoreSelected("nope"));
        Assert.Throws<ArgumentException>(() => allocation.SelectedCoreFor(99));
        Assert.Throws<ArgumentException>(() => allocation.TryDeselectCore("nope"));
    }

    // ---------- 4 槽位共享总池与 LIFO 裁剪 ----------

    [Fact]
    public void Loadout_Starts_Empty_And_Validates_Slots()
    {
        var loadout = new TalentLoadout();
        for (int slot = 1; slot <= TalentRules.SlotCount; slot++)
        {
            Assert.Null(loadout.GetSlot(slot));
        }

        Assert.Equal(0, loadout.TotalSpent);
        Assert.Equal(16, loadout.Remaining(16));
        Assert.Throws<ArgumentOutOfRangeException>(() => loadout.GetSlot(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => loadout.SetBoard(5, CreateBoard()));
        Assert.Throws<ArgumentOutOfRangeException>(() => loadout.ClearBoard(-1));
        Assert.Throws<ArgumentNullException>(() => loadout.SetBoard(1, null!));
        Assert.False(loadout.TryAllocate(1, "a", 16)); // 空槽位无法加点
        Assert.False(loadout.TryDeallocate(1, "a"));
        Assert.False(loadout.TrySelectCore(1, "c-6-0"));
        Assert.False(loadout.TryDeselectCore(1, "c-6-0"));
    }

    [Fact]
    public void Loadout_Shares_Total_Pool_Across_Slots()
    {
        var loadout = new TalentLoadout();
        loadout.SetBoard(1, CreateBoard());
        loadout.SetBoard(2, CreateBoard());

        // 总池 5：槽 1 加 3 点后只剩 2 点，槽 2 最多再加 2 点
        Assert.True(loadout.TryAllocate(1, "a", 5));
        Assert.True(loadout.TryAllocate(1, "a", 5));
        Assert.True(loadout.TryAllocate(1, "a", 5));
        Assert.Equal(3, loadout.TotalSpent);
        Assert.Equal(2, loadout.Remaining(5));

        Assert.True(loadout.TryAllocate(2, "d", 5));
        Assert.True(loadout.TryAllocate(2, "d", 5));
        Assert.Equal(5, loadout.TotalSpent);
        Assert.Equal(0, loadout.Remaining(5));

        // 总池耗尽：其他槽位也无法再加
        Assert.False(loadout.TryAllocate(1, "d", 5));
        Assert.False(loadout.TryAllocate(2, "a", 5));
        Assert.Equal(3, loadout.GetSlot(1)!.PointsOf("a"));
        Assert.Equal(2, loadout.GetSlot(2)!.PointsOf("d"));

        // 减点返还到共享池
        Assert.True(loadout.TryDeallocate(1, "a"));
        Assert.Equal(4, loadout.TotalSpent);
        Assert.Equal(1, loadout.Remaining(5));
        Assert.True(loadout.TryAllocate(2, "a", 5));
        Assert.Equal(5, loadout.TotalSpent);
    }

    [Fact]
    public void Loadout_TrimToTotal_Removes_Newest_Points_First_In_Global_Order()
    {
        var loadout = new TalentLoadout();
        loadout.SetBoard(1, CreateBoard());
        loadout.SetBoard(2, CreateBoard());

        Assert.True(loadout.TryAllocate(1, "a", 20)); // #1
        Assert.True(loadout.TryAllocate(2, "d", 20)); // #2
        Assert.True(loadout.TryAllocate(1, "d", 20)); // #3
        Assert.True(loadout.TryAllocate(2, "a", 20)); // #4
        Assert.True(loadout.TryAllocate(1, "a", 20)); // #5（a 第 2 点）
        Assert.Equal(5, loadout.TotalSpent);

        // 裁剪到 3 点：撤回 #5（槽 1 a）与 #4（槽 2 a）
        Assert.True(loadout.TrimToTotal(3));
        Assert.Equal(3, loadout.TotalSpent);
        Assert.Equal(1, loadout.GetSlot(1)!.PointsOf("a"));
        Assert.Equal(1, loadout.GetSlot(2)!.PointsOf("d"));
        Assert.Equal(0, loadout.GetSlot(2)!.PointsOf("a"));
        Assert.Equal(1, loadout.GetSlot(1)!.PointsOf("d"));

        // 不需要裁剪时返回 false
        Assert.False(loadout.TrimToTotal(3));
        Assert.False(loadout.TrimToTotal(10));
        Assert.Equal(3, loadout.TotalSpent);

        // 裁剪到 0：全部撤回，历史清空
        Assert.True(loadout.TrimToTotal(0));
        Assert.Equal(0, loadout.TotalSpent);
        Assert.Equal(0, loadout.GetSlot(1)!.PointsOf("a"));
        Assert.Equal(0, loadout.GetSlot(2)!.PointsOf("d"));
        Assert.False(loadout.TrimToTotal(0));
    }

    [Fact]
    public void Loadout_TrimToTotal_Clears_Core_Selection_When_Threshold_Lost()
    {
        var loadout = new TalentLoadout();
        loadout.SetBoard(1, CreateBoard());

        Assert.True(loadout.TryAllocate(1, "a", 6));
        Assert.True(loadout.TryAllocate(1, "a", 6));
        Assert.True(loadout.TryAllocate(1, "a", 6));
        Assert.True(loadout.TryAllocate(1, "d", 6));
        Assert.True(loadout.TryAllocate(1, "d", 6));
        Assert.True(loadout.TryAllocate(1, "d", 6));
        Assert.True(loadout.TrySelectCore(1, "c-6-0"));
        Assert.Equal("c-6-0", loadout.GetSlot(1)!.SelectedCoreFor(6)!.Id);

        // 总点数裁剪到 5（< 6 门槛）：撤回最新加的 d，核心天赋自动清空
        Assert.True(loadout.TrimToTotal(5));
        Assert.Equal(5, loadout.TotalSpent);
        Assert.Null(loadout.GetSlot(1)!.SelectedCoreFor(6));
        // 核心天赋不占点数，裁剪只撤回了 1 点
        Assert.Equal(2, loadout.GetSlot(1)!.PointsOf("d"));
    }

    [Fact]
    public void Loadout_Deallocate_Keeps_History_Consistent_For_Trim()
    {
        var loadout = new TalentLoadout();
        loadout.SetBoard(1, CreateBoard());
        Assert.True(loadout.TryAllocate(1, "a", 20)); // #1
        Assert.True(loadout.TryAllocate(1, "d", 20)); // #2
        Assert.True(loadout.TryAllocate(1, "d", 20)); // #3
        Assert.True(loadout.TryDeallocate(1, "d"));   // 移除最近一次 d（#3）（#3）

        Assert.Equal(2, loadout.TotalSpent);
        Assert.True(loadout.TrimToTotal(1));
        // 剩下顺序为 a(#1)、d(#2)：裁剪撤回 d
        Assert.Equal(1, loadout.GetSlot(1)!.PointsOf("a"));
        Assert.Equal(0, loadout.GetSlot(1)!.PointsOf("d"));
    }

    [Fact]
    public void Loadout_SetBoard_ClearBoard_ResetSlot_Replace_Only_That_Slot()
    {
        var loadout = new TalentLoadout();
        TalentBoardAllocation first = loadout.SetBoard(1, CreateBoard());
        Assert.Same(first, loadout.GetSlot(1));
        Assert.True(loadout.TryAllocate(1, "a", 20));
        Assert.True(loadout.TryAllocate(1, "a", 20));
        Assert.True(loadout.TryAllocate(1, "a", 20));

        // ResetSlot：保留板与核心树，只清空加点
        loadout.ResetSlot(1);
        Assert.NotNull(loadout.GetSlot(1));
        Assert.Equal(0, loadout.TotalSpent);
        Assert.Equal(0, loadout.GetSlot(1)!.PointsOf("a"));
        loadout.ResetSlot(2); // 空槽位无操作

        // 重新加点后 SetBoard：丢弃旧加点（历史也清空）
        Assert.True(loadout.TryAllocate(1, "a", 20));
        TalentBoardAllocation replaced = loadout.SetBoard(1, CreateBoard());
        Assert.NotSame(first, replaced);
        Assert.Same(replaced, loadout.GetSlot(1));
        Assert.Equal(0, loadout.TotalSpent);
        Assert.False(loadout.TrimToTotal(0)); // 旧历史不残留

        // ClearBoard：整个槽位清空
        Assert.True(loadout.TryAllocate(1, "a", 20));
        loadout.ClearBoard(1);
        Assert.Null(loadout.GetSlot(1));
        Assert.Equal(0, loadout.TotalSpent);

        // ResetAll 清空全部槽位
        loadout.SetBoard(1, CreateBoard());
        loadout.SetBoard(2, CreateBoard());
        Assert.True(loadout.TryAllocate(2, "a", 20));
        loadout.ResetAll();
        Assert.Null(loadout.GetSlot(1));
        Assert.Null(loadout.GetSlot(2));
        Assert.Equal(0, loadout.TotalSpent);
    }

    // ---------- 真实天赋板流程（巨力之神）----------

    [Fact]
    public void GodOfMight_Allocation_Flow_Uses_Shared_Talent_Points()
    {
        TalentBoard board = Db.Find("God_of_Might")!;
        TalentTree tree = board.Tree;
        const int total = 24; // 等级 9：9 − 1 + 16

        var loadout = new TalentLoadout();
        loadout.SetBoard(1, board);

        // 初始只能加第 0 列的 n-0-2
        Assert.Equal(TalentAllocateBlock.BoardPoints, loadout.GetSlot(1)!.CanAllocate("n-1-1", total));
        for (int i = 0; i < 3; i++)
        {
            Assert.True(loadout.TryAllocate(1, "n-0-2", total));
        }

        Assert.Equal(TalentAllocateBlock.Maxed, loadout.GetSlot(1)!.CanAllocate("n-0-2", total));
        Assert.Equal(21, loadout.Remaining(total));

        // 第 1 列：n-1-2（前置 n-0-2 已激活）与 n-1-1 / n-1-3 都可加
        Assert.True(loadout.TryAllocate(1, "n-1-2", total));

        // 一路补到 24 点：按 cols 从小到大，给可加点的节点依次投点
        int guard = 0;
        while (loadout.TotalSpent < total && guard++ < 200)
        {
            TalentTreeNode? next = tree.Nodes
                .Where(n => loadout.GetSlot(1)!.CanAllocate(n.Id, loadout.Remaining(total)) == TalentAllocateBlock.None)
                .OrderBy(n => n.Column)
                .ThenBy(n => n.Row)
                .FirstOrDefault();
            Assert.NotNull(next);
            Assert.True(loadout.TryAllocate(1, next!.Id, total));
        }

        Assert.Equal(total, loadout.TotalSpent);
        Assert.Equal(0, loadout.Remaining(total));
        Assert.True(loadout.TrySelectCore(1, "c-12-0"));
        Assert.True(loadout.TrySelectCore(1, "c-24-0"));
        Assert.Equal("淘汰", loadout.GetSlot(1)!.SelectedCoreFor(12)!.Name);
        Assert.Equal("势大力沉", loadout.GetSlot(1)!.SelectedCoreFor(24)!.Name);

        // 等级下降（总点数变成 23）：裁剪最新 1 点，24 点组核心天赋自动失效
        Assert.True(loadout.TrimToTotal(23));
        Assert.Equal(23, loadout.TotalSpent);
        Assert.Equal("淘汰", loadout.GetSlot(1)!.SelectedCoreFor(12)!.Name);
        Assert.Null(loadout.GetSlot(1)!.SelectedCoreFor(24));
        Assert.False(loadout.TrySelectCore(1, "c-24-2")); // 未达 24 点门槛，无法重选

        // 升回 24 点（补 1 点）后需重新选 24 点核心天赋
        TalentTreeNode? refill = tree.Nodes
            .Where(n => loadout.GetSlot(1)!.CanAllocate(n.Id, loadout.Remaining(total)) == TalentAllocateBlock.None)
            .OrderBy(n => n.Column)
            .ThenBy(n => n.Row)
            .FirstOrDefault();
        Assert.NotNull(refill);
        Assert.True(loadout.TryAllocate(1, refill!.Id, total));
        Assert.Equal(24, loadout.TotalSpent);
        Assert.True(loadout.TrySelectCore(1, "c-24-2"));
        Assert.Equal("审判", loadout.GetSlot(1)!.SelectedCoreFor(24)!.Name);
    }

    [Fact]
    public void BuildState_Exposes_Talents_And_Raises_Changed_On_Level_Drop()
    {
        var state = new BuildState { Level = 10 }; // 25 点
        Assert.Equal(25, state.TalentPoints);
        Assert.NotNull(state.Talents);

        TalentBoard board = Db.Find("God_of_Might")!;
        state.Talents.SetBoard(1, board);
        Assert.True(state.Talents.TryAllocate(1, "n-0-2", state.TalentPoints));
        Assert.Equal(1, state.Talents.TotalSpent);

        state.Talents.TryAllocate(1, "n-0-2", state.TalentPoints);
        state.Talents.TryAllocate(1, "n-0-2", state.TalentPoints);
        Assert.Equal(3, state.Talents.TotalSpent);

        // 总点数 25 → 等级 1 的 16 点：仍足够，不裁剪
        state.Level = 1;
        Assert.Equal(16, state.TalentPoints);
        state.Talents.TrimToTotal(state.TalentPoints);
        Assert.Equal(3, state.Talents.TotalSpent);

        // 顶栏通知事件可用
        int notified = 0;
        state.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(BuildState.TalentPoints))
            {
                notified++;
            }
        };
        state.Level = 2;
        Assert.Equal(1, notified);
        state.NotifyTalentsChanged(); // 不抛异常
    }

    // ---------- 辅助 ----------

    private static void Allocate(TalentBoardAllocation allocation, string nodeId, int count = 1, int remainingPoints = 16)
    {
        for (int i = 0; i < count; i++)
        {
            Assert.True(allocation.TryAllocate(nodeId, remainingPoints));
        }
    }
}
