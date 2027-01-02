using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Divinities;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Prisms;
using TorchlightBuild.Core.Talents;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>校验异度棱镜 / 逆像数据、范围锚点、校准与天赋加点联动规则。</summary>
public class EtherealPrismTests
{
    private static readonly PrismDatabase Db = PrismDatabase.Default;
    private static readonly TalentDatabase TalentDb = TalentDatabase.Default;
    private static readonly TalentBoard MightBoard = TalentDb.Boards.Single(b => b.Id == "God_of_Might");

    [Fact]
    public void Database_Loads_Page_Data_Counts()
    {
        Assert.Equal(24, Db.PrismCount);
        Assert.Equal(23, Db.EtherealPrisms.Count);
        Assert.Null(Db.FindPrism("ethereal-prism-haze"));
        Assert.DoesNotContain(Db.EtherealPrisms, p => p.ShortName == "朦胧");
        Assert.True(Db.InverseImage.IsInverse);
        Assert.Equal(6, Db.Materials.Count);
        Assert.Equal(8, Db.ShapeCount);
        Assert.Equal(33, Db.BaseAffixes.Count);
        Assert.Equal(7, Db.RangeAffixes.Count);
        Assert.Equal(132, Db.RareAffixes.Count);
        Assert.Equal(42, Db.LegendaryAffixes.Count);
        Assert.Equal(66, Db.AlteredCoreAffixes.Count);
        Assert.Equal(22, Db.CoreEffects.Count);
        Assert.Equal(9, Db.Rules.Count);
        Assert.Equal(1, Db.MaxEtherealPrisms);
        Assert.Equal(1, Db.MaxInverseImages);
        Assert.Equal(3, Db.DefaultAffixSlotCount);
        Assert.Equal("1x1", Db.DefaultShape.Id);
        Assert.Contains(Db.Rules, r => r.Id == "affix-slots" && r.Text.Contains("影响范围词缀"));
    }

    [Fact]
    public void Shapes_Have_Tlidb_Anchors()
    {
        AssertShape("1x1", 1, 1, 1, 1);
        AssertShape("2x2", 2, 2, 1, 1);
        AssertShape("3x3", 3, 3, 2, 2);
        AssertShape("3x4", 3, 4, 2, 2);
        AssertShape("4x3", 4, 3, 2, 2);
        AssertShape("2x4", 2, 4, 2, 1);
        AssertShape("4x2", 4, 2, 1, 2);
        AssertShape("7x1", 7, 1, 1, 4);

        // 3×3：棱镜放在第 3 列第 3 行（0 起 2,2）时，范围覆盖列 1~3、行 1~3。
        PrismRangeShape three = Db.FindShape("3x3")!;
        Assert.True(three.Contains(2, 2, 1, 1));
        Assert.True(three.Contains(2, 2, 3, 3));
        Assert.False(three.Contains(2, 2, 0, 1));
        Assert.False(three.Contains(2, 2, 1, 4));
        Assert.Equal(9, three.CellsInBoard(2, 2).Count());

        // 7×1：棱镜放在第 4 列时，范围横向铺满整块 7 列天赋板。
        PrismRangeShape row = Db.FindShape("7x1")!;
        Assert.Equal(7, row.CellsInBoard(3, 0).Count());
    }

    private static void AssertShape(string id, int width, int height, int anchorRow, int anchorColumn)
    {
        PrismRangeShape shape = Db.FindShape(id)!;
        Assert.Equal(width, shape.Width);
        Assert.Equal(height, shape.Height);
        Assert.Equal(anchorRow, shape.AnchorRow);
        Assert.Equal(anchorColumn, shape.AnchorColumn);
    }

    [Fact]
    public void Prisms_Match_Known_Items_And_Special_Cores()
    {
        PrismDefinition phantasmagoria = Db.FindPrism("ethereal-prism-phantasmagoria")!;
        Assert.Equal(PrismItemKind.Special, phantasmagoria.Kind);
        Assert.Contains("+75%", phantasmagoria.BaseEffectText);
        Assert.Equal("ethereal-prism-phantasmagoria.png", phantasmagoria.Icon);
        Assert.Same(phantasmagoria, Db.EtherealPrisms[0]);

        PrismDefinition oneForAll = Db.FindPrism("ethereal-prism-one-for-all")!;
        Assert.True(oneForAll.HasCoreReplacement);
        Assert.Equal("一荣俱荣", oneForAll.CoreName);
        Assert.Equal("One_For_All", oneForAll.CoreSlug);
        Assert.Contains("50% 火焰抗性", oneForAll.CoreEffectText);
        Assert.Contains("用一荣俱荣替换", oneForAll.BaseEffectText);

        PrismDefinition effortless = Db.FindPrism("ethereal-prism-effortless-command")!;
        Assert.Equal("运筹帷幄", effortless.CoreName);
        Assert.Equal("+1000 最大能量值", effortless.CoreEffectText);

        PrismDefinition inverse = Db.InverseImage;
        Assert.Equal("inverse-image", inverse.Id);
        Assert.True(inverse.IsInverse);
        Assert.Equal(PrismItemKind.Inverse, inverse.Kind);
        Assert.Equal(4, inverse.BaseEffectLines.Count);
        Assert.Contains("镜像映射", inverse.BaseEffectText);
        Assert.Contains("-100% 映射后的所有小型天赋效果", inverse.BaseEffectText);
        Assert.Contains("淬亮", inverse.Description);

        Assert.Equal(22, Db.BaseAffixes.Count(b => b.BaseKind == "core-replace"));
        Assert.Equal(10, Db.BaseAffixes.Count(b => b.BaseKind == "core-bonus"));
        Assert.Single(Db.BaseAffixes, b => b.BaseKind == "random-affix-bonus");
        Assert.Equal(22, Db.CoreEffects.Count);
        Assert.All(Db.CoreEffects, core =>
        {
            Assert.False(string.IsNullOrWhiteSpace(core.EffectText));
            Assert.Equal(3, core.AlteredVariants.Count);
            Assert.Equal(3, core.AlteredVariants.Select(v => v.PenaltyText).Distinct().Count());
            Assert.All(core.AlteredVariants, v => Assert.Contains("异化核心天赋", v.Text));
        });
    }

    [Fact]
    public void Range_And_Rare_Affix_Pools_Are_Valid_And_Weighted()
    {
        Assert.All(Db.RangeAffixes, affix =>
        {
            Assert.Equal(PrismAffixKind.Range, affix.Kind);
            Assert.NotNull(affix.Shape);
            Assert.Equal(3, affix.Weight);
            Assert.True(affix.IsCompatibleWith(PrismAffixSlot.Range));
            Assert.False(affix.IsCompatibleWith(PrismAffixSlot.Rare));
            Assert.False(affix.IsCompatibleWith(PrismAffixSlot.Legendary));
            Assert.NotEmpty(affix.ModifierIds);
        });

        Assert.All(Db.RareAffixes, affix =>
        {
            Assert.Equal(PrismAffixKind.Rare, affix.Kind);
            Assert.True(affix.IsCompatibleWith(PrismAffixSlot.Rare));
            Assert.NotNull(affix.TargetKind);
            Assert.False(string.IsNullOrWhiteSpace(affix.EffectText));
            Assert.StartsWith("范围内的所有", affix.Text);
            Assert.True(affix.Weight > 0);
        });

        Assert.Equal(
            new[] { TalentNodeKind.Small, TalentNodeKind.Medium, TalentNodeKind.Legendary },
            Db.RareAffixes.Select(a => a.TargetKind!.Value).Distinct().OrderBy(k => k));
    }

    [Fact]
    public void Legendary_And_Altered_Core_Pools_Expose_Rule_Fields()
    {
        PrismAffixDefinition smallOne = Db.LegendaryAffixes.Single(a => a.Text == "范围内的所有小型天赋可额外加点 1 次");
        Assert.Equal(PrismAffixKind.Legendary, smallOne.Kind);
        Assert.True(smallOne.GrantsExtraPointsTo(TalentNodeKind.Small, out int points));
        Assert.Equal(1, points);
        Assert.False(smallOne.GrantsExtraPointsTo(TalentNodeKind.Medium, out _));
        Assert.False(smallOne.IgnoresPrerequisiteFor(TalentNodeKind.Small));

        PrismAffixDefinition ignore = Db.LegendaryAffixes.Single(a => a.Id == "1214306011");
        Assert.True(ignore.IgnoresPrerequisiteFor(TalentNodeKind.Legendary));
        Assert.False(ignore.IgnoresPrerequisiteFor(TalentNodeKind.Medium));

        PrismAffixDefinition combined = Db.LegendaryAffixes.Single(a => a.Id == "1234306011");
        Assert.True(combined.IgnoresPrerequisiteFor(TalentNodeKind.Legendary));
        Assert.True(combined.IgnoresPrerequisiteFor(TalentNodeKind.Medium));
        Assert.False(combined.IgnoresPrerequisiteFor(TalentNodeKind.Small));

        PrismAffixDefinition conditional = Db.LegendaryAffixes.First(a => a.RequiresTwoLegendaryInRange);
        Assert.True(conditional.HasTwoLegendaryCondition);

        PrismAffixDefinition altered = Db.AlteredCoreAffixes.First(a => a.CoreName == "一荣俱荣");
        Assert.Equal(PrismAffixKind.AlteredCore, altered.Kind);
        Assert.False(string.IsNullOrWhiteSpace(altered.PenaltyText));
        Assert.Contains("50% 火焰抗性", altered.EffectText);
        Assert.Contains("异化核心天赋", altered.Text);
    }

    [Fact]
    public void Calibration_Pools_Expose_Eligible_Affixes_And_Phantasm_Bonus_Resolves_Higher_Values()
    {
        // 校准直接选择池：只含普通版（排除诡幻专用 122 高值重复版），范围 7 / 稀有 66 / 传奇 26。
        IReadOnlyList<PrismAffixDefinition> rangePool = Db.CalibrationPool(PrismAffixSlot.Range);
        IReadOnlyList<PrismAffixDefinition> rarePool = Db.CalibrationPool(PrismAffixSlot.Rare);
        IReadOnlyList<PrismAffixDefinition> legendaryPool = Db.CalibrationPool(PrismAffixSlot.Legendary);
        Assert.Equal(7, rangePool.Count);
        Assert.Equal(66, rarePool.Count);
        Assert.Equal(26, legendaryPool.Count);
        Assert.All(rangePool, a => Assert.Equal(PrismAffixKind.Range, a.Kind));
        Assert.All(rarePool, a => Assert.Equal(PrismAffixKind.Rare, a.Kind));
        Assert.All(legendaryPool, a => Assert.Equal(PrismAffixKind.Legendary, a.Kind));
        Assert.DoesNotContain(rangePool.Concat(rarePool).Concat(legendaryPool), a => a.Id.StartsWith("122", StringComparison.Ordinal));
        Assert.Equal(rarePool.Count, rarePool.Select(a => a.Id).Distinct().Count());

        PrismDefinition phantasmagoria = Db.FindPrism("ethereal-prism-phantasmagoria")!;
        PrismDefinition oneForAll = Db.FindPrism("ethereal-prism-one-for-all")!;
        PrismAffixDefinition normalRare = Db.FindAffix("1214300011")!; // +6% 攻击伤害（小型）
        PrismAffixDefinition phantasmRare = Db.FindAffix("1224300011")!; // 10.5% 攻击伤害（小型）
        Assert.True(PrismDatabase.HasRandomAffixBonus(phantasmagoria));
        Assert.False(PrismDatabase.HasRandomAffixBonus(oneForAll));
        Assert.Same(phantasmRare, Db.EffectiveAffix(phantasmagoria, normalRare));
        Assert.Same(normalRare, Db.EffectiveAffix(oneForAll, normalRare));
        Assert.Same(normalRare, Db.EffectiveAffix(null, normalRare));
        Assert.Null(Db.EffectiveAffix(phantasmagoria, null));

        // 范围词缀与无诡幻版词缀保持不变。
        PrismAffixDefinition range = rangePool[0];
        Assert.Same(range, Db.EffectiveAffix(phantasmagoria, range));
        PrismAffixDefinition extraPoint = Db.FindAffix("1214305011")!;
        Assert.Same(extraPoint, Db.EffectiveAffix(phantasmagoria, extraPoint));
    }

    [Fact]
    public void Loadout_Selects_Ethereal_And_Inverse_And_Applies_Slot_Validation()
    {
        var loadout = new PrismLoadout();
        PrismDefinition phantasmagoria = Db.FindPrism("ethereal-prism-phantasmagoria")!;
        PrismDefinition oneForAll = Db.FindPrism("ethereal-prism-one-for-all")!;
        PrismDefinition inverse = Db.InverseImage;

        Assert.Throws<ArgumentException>(() => loadout.Select(false, inverse));
        Assert.Throws<ArgumentException>(() => loadout.Select(true, phantasmagoria));

        PrismInstance ethereal = loadout.Select(false, phantasmagoria);
        PrismInstance inverseInstance = loadout.Select(true, inverse);
        Assert.Same(ethereal, loadout.EtherealPrism);
        Assert.Same(inverseInstance, loadout.InverseImage);
        Assert.Equal(3, ethereal.AffixSlots.Count);
        Assert.All(ethereal.AffixSlots, Assert.Null);

        PrismAffixDefinition range = Db.RangeAffixes[0];
        PrismAffixDefinition rare = Db.CalibrationPool(PrismAffixSlot.Rare)[0];
        PrismAffixDefinition legendary = Db.CalibrationPool(PrismAffixSlot.Legendary)[0];
        Assert.False(ethereal.SetAffix(PrismAffixSlot.Range, rare));
        Assert.False(ethereal.SetAffix(PrismAffixSlot.Rare, legendary));
        Assert.True(ethereal.SetAffix(PrismAffixSlot.Range, range));
        Assert.True(ethereal.SetAffix(PrismAffixSlot.Rare, rare));
        Assert.True(ethereal.SetAffix(PrismAffixSlot.Legendary, legendary));
        Assert.Equal(3, ethereal.AffixCount);
        Assert.Same(range.Shape, ethereal.RangeShape);

        // 同物品重复选择返回同一实例；切换异度棱镜类型保留安装位置与随机词缀（不重置随机词缀）。
        Assert.True(ethereal.Install(1, "n-0-2", 0, 2));
        Assert.Same(ethereal, loadout.Select(false, phantasmagoria));
        PrismInstance changed = loadout.Select(false, oneForAll);
        Assert.NotSame(ethereal, changed);
        Assert.Equal(1, changed.BoardSlotNumber);
        Assert.Equal("n-0-2", changed.NodeId);
        Assert.Equal(0, changed.PrismColumn);
        Assert.Equal(2, changed.PrismRow);
        Assert.Equal(3, changed.AffixCount);
        Assert.Same(range, changed.GetAffix(PrismAffixSlot.Range));
        Assert.Same(rare, changed.GetAffix(PrismAffixSlot.Rare));
        Assert.Same(legendary, changed.GetAffix(PrismAffixSlot.Legendary));
        Assert.Same(range.Shape, changed.RangeShape);

        Assert.True(changed.ClearAffix(PrismAffixSlot.Range));
        Assert.Null(changed.GetAffix(PrismAffixSlot.Range));
        Assert.Same(rare, changed.GetAffix(PrismAffixSlot.Rare));
        Assert.True(loadout.Remove(false));
        Assert.Null(loadout.EtherealPrism);
        Assert.NotNull(loadout.InverseImage);
    }

    [Fact]
    public void Loadout_Context_Tracks_Range_Extra_Points_And_Ignore_Prerequisite()
    {
        PrismAffixDefinition shape3x3 = Db.FindAffix("1214308011")!;
        PrismAffixDefinition rareSmall = Db.RareAffixes.First(a =>
            a.TargetKind == TalentNodeKind.Small && a.Text.Contains("+6% 攻击伤害", StringComparison.Ordinal));
        PrismAffixDefinition smallBonus = Db.FindAffix("1214305011")!;
        PrismDefinition prismDefinition = Db.FindPrism("ethereal-prism-one-for-all")!;

        var loadout = new PrismLoadout();
        PrismInstance prism = loadout.Select(false, prismDefinition);
        Assert.True(loadout.SetAffix(false, PrismAffixSlot.Range, shape3x3));
        Assert.True(loadout.SetAffix(false, PrismAffixSlot.Rare, rareSmall));
        Assert.True(loadout.SetAffix(false, PrismAffixSlot.Legendary, smallBonus));
        Assert.True(loadout.Install(false, 1, "n-1-2", 1, 2));

        PrismBoardContext context = loadout.ContextForBoard(1)!;
        Assert.Equal(1, context.BoardSlotNumber);
        Assert.Single(context.Instances);
        Assert.True(context.HasAny);

        TalentTreeNode insideSmall = MightBoard.Tree.Nodes.Single(n => n.Id == "n-1-1");
        TalentTreeNode insideMedium = MightBoard.Tree.Nodes.Single(n => n.Id == "n-1-2");
        TalentTreeNode outside = MightBoard.Tree.Nodes.Single(n => n.Id == "n-2-0");
        Assert.True(context.IsInAnyRange(insideSmall));
        Assert.True(context.IsInAnyRange(insideMedium));
        Assert.False(context.IsInAnyRange(outside));
        Assert.True(context.IsHostNode("n-1-2"));
        Assert.False(context.IsHostNode("n-1-1"));
        Assert.Equal(1, context.BonusMaxPoints(insideSmall));
        Assert.Equal(0, context.BonusMaxPoints(insideMedium));
        Assert.Equal(0, context.BonusMaxPoints(outside));
        Assert.False(context.IgnoresPrerequisite(insideMedium));

        IReadOnlyList<string> lines = context.EffectLinesFor(insideSmall);
        Assert.Contains(lines, line => line.Contains("稀有") && line.Contains("+6% 攻击伤害"));
        Assert.Contains(lines, line => line.Contains("额外加点 +1"));
        Assert.Contains(context.EffectLinesFor(insideMedium), line => line.Contains("覆盖"));
        Assert.DoesNotContain(context.EffectLinesFor(outside), line => line.Contains("异度棱镜"));

        Assert.Null(loadout.ContextForBoard(2));
        Assert.False(context.IsHostNode("n-0-2"));
        Assert.Equal(5, PrismBoardContext.MirrorColumn(1));
        Assert.Equal(0, PrismBoardContext.MirrorColumn(6));
    }

    [Fact]
    public void Allocation_Extra_Points_Require_Prism_And_Can_Be_Validated()
    {
        var loadout = new TalentLoadout();
        TalentBoardAllocation allocation = loadout.SetBoard(1, MightBoard);
        PrismAffixDefinition shape3x3 = Db.FindAffix("1214308011")!;
        PrismAffixDefinition smallBonus = Db.FindAffix("1214305011")!;
        PrismDefinition prismDefinition = Db.FindPrism("ethereal-prism-one-for-all")!;

        const string nodeId = "n-0-2";
        Assert.True(loadout.TryAllocate(1, nodeId, totalPoints: 50));
        Assert.True(loadout.TryAllocate(1, nodeId, totalPoints: 50));
        Assert.True(loadout.TryAllocate(1, nodeId, totalPoints: 50));
        Assert.Equal(3, allocation.PointsOf(nodeId));
        Assert.False(loadout.TryAllocate(1, nodeId, totalPoints: 50));

        var prismLoadout = new PrismLoadout();
        PrismInstance prism = prismLoadout.Select(false, prismDefinition);
        Assert.True(prismLoadout.SetAffix(false, PrismAffixSlot.Range, shape3x3));
        Assert.True(prismLoadout.SetAffix(false, PrismAffixSlot.Legendary, smallBonus));
        // 棱镜安装在 n-1-2（宿主位置），3×3 范围覆盖 (0,2) 的 n-0-2。
        Assert.True(prismLoadout.Install(false, 1, "n-1-2", 1, 2));
        PrismBoardContext context = prismLoadout.ContextForBoard(1, MightBoard.Tree)!;

        Assert.Equal(4, allocation.EffectiveMaxPoints(MightBoard.Tree.Nodes.Single(n => n.Id == nodeId), context));
        Assert.True(loadout.TryAllocate(1, nodeId, totalPoints: 50, prism: context));
        Assert.Equal(4, allocation.PointsOf(nodeId));
        Assert.False(loadout.TryAllocate(1, nodeId, totalPoints: 50, prism: context));
        Assert.Equal(TalentAllocateBlock.Maxed, allocation.CanAllocate(nodeId, 50, context));

        Assert.True(loadout.IsValidWithPrism(1, context));
        Assert.False(loadout.IsValidWithPrism(1, null));
        Assert.False(allocation.ValidateWithPrism());
    }

    [Fact]
    public void Allocation_Ignore_Prerequisite_Allows_Legendary_Without_Predecessor()
    {
        var loadout = new TalentLoadout();
        TalentBoardAllocation allocation = loadout.SetBoard(1, MightBoard);
        const int totalPoints = 60;

        // 先在同板的小型天赋上投满 18 点，解锁第 6 列（门槛 18）。
        foreach (string nodeId in new[] { "n-0-2", "n-1-1", "n-1-3", "n-2-0", "n-2-2", "n-2-4" })
        {
            for (int i = 0; i < 3; i++)
            {
                Assert.True(loadout.TryAllocate(1, nodeId, totalPoints), nodeId);
            }
        }

        Assert.Equal(18, allocation.Spent);
        const string legendaryId = "n-6-3";
        Assert.Equal(TalentAllocateBlock.Prerequisite, allocation.CanAllocate(legendaryId, totalPoints - allocation.Spent));

        var prismLoadout = new PrismLoadout();
        PrismInstance prism = prismLoadout.Select(false, Db.FindPrism("ethereal-prism-one-for-all")!);
        Assert.True(prismLoadout.SetAffix(false, PrismAffixSlot.Legendary, Db.FindAffix("1214306011")!));
        // 棱镜安装在 n-5-3（宿主位置），用范围形态覆盖传奇中型天赋 n-6-3（非宿主，仅受词缀影响）。
        Assert.True(prismLoadout.SetAffix(false, PrismAffixSlot.Range, Db.FindAffix("1214308011")!));
        Assert.True(prismLoadout.Install(false, 1, "n-5-3", 5, 3));
        PrismBoardContext context = prismLoadout.ContextForBoard(1, MightBoard.Tree)!;

        TalentTreeNode legendary = MightBoard.Tree.Nodes.Single(n => n.Id == legendaryId);
        Assert.False(context.IsHostNode(legendaryId));
        Assert.True(context.IgnoresPrerequisite(legendary));
        Assert.Equal(TalentAllocateBlock.None, allocation.CanAllocate(legendaryId, totalPoints - allocation.Spent, context));
        Assert.True(loadout.TryAllocate(1, legendaryId, totalPoints, context));
        Assert.Equal(1, allocation.PointsOf(legendaryId));
        Assert.True(loadout.IsValidWithPrism(1, context));

        // 去掉棱镜后，已加点的传奇中型天赋前置不满足，需要由调用方重置。
        Assert.False(loadout.IsValidWithPrism(1, null));
        Assert.False(allocation.ValidateWithPrism());
    }

    [Fact]
    public void Inverse_Mirror_Target_Ignores_Prerequisite()
    {
        var loadout = new TalentLoadout();
        TalentBoardAllocation allocation = loadout.SetBoard(1, MightBoard);
        const int totalPoints = 60;

        // 先在同板的小型天赋上投满 15 点，解锁第 5 列（门槛 15）。
        foreach (string nodeId in new[] { "n-0-2", "n-1-1", "n-1-3", "n-2-0", "n-2-2" })
        {
            for (int i = 0; i < 3; i++)
            {
                Assert.True(loadout.TryAllocate(1, nodeId, totalPoints), nodeId);
            }
        }

        Assert.Equal(15, allocation.Spent);
        const string targetId = "n-5-2";
        Assert.Equal(TalentAllocateBlock.Prerequisite, allocation.CanAllocate(targetId, totalPoints - allocation.Spent));

        var prismLoadout = new PrismLoadout();
        PrismInstance inverse = prismLoadout.Select(true, Db.InverseImage);
        // 逆像安装在 (列 1, 行 2)，默认 1×1 范围；该列镜像后的 (列 5, 行 2) 即传奇中型天赋 n-5-2。
        Assert.True(inverse.Install(1, "n-1-2", 1, 2));
        PrismBoardContext context = prismLoadout.ContextForBoard(1, MightBoard.Tree)!;

        TalentTreeNode source = MightBoard.Tree.Nodes.Single(n => n.Id == "n-1-2");
        TalentTreeNode target = MightBoard.Tree.Nodes.Single(n => n.Id == targetId);
        Assert.False(context.IsMirrorTarget(source));
        Assert.True(context.IsMirrorTarget(target));
        Assert.True(context.IgnoresPrerequisite(target));
        Assert.Contains(context.EffectLinesFor(source), line => line.Contains("映射源"));
        Assert.Contains(context.EffectLinesFor(target), line => line.Contains("映射目标") && line.Contains("无前置需求"));

        Assert.Equal(TalentAllocateBlock.None, allocation.CanAllocate(targetId, totalPoints - allocation.Spent, context));
        Assert.True(loadout.TryAllocate(1, targetId, totalPoints, context));
        Assert.Equal(1, allocation.PointsOf(targetId));
        Assert.True(loadout.IsValidWithPrism(1, context));
        Assert.False(loadout.IsValidWithPrism(1, null));

        // 未提供 tree 时只能按几何位置判断映射目标；提供 tree 后才会校验源位置确实存在天赋节点。
        PrismBoardContext geometric = prismLoadout.ContextForBoard(1)!;
        Assert.True(geometric.IsMirrorTarget(target));
    }

    [Fact]
    public void BuildState_Shares_Prisms_And_Notifies()
    {
        var state = new BuildState();
        var changed = new List<string?>();
        state.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        PrismInstance prism = state.Prisms.Select(false, Db.FindPrism("ethereal-prism-phantasmagoria")!);
        state.NotifyPrismsChanged();

        Assert.Same(prism, state.Prisms.EtherealPrism);
        Assert.Null(state.Prisms.InverseImage);
        Assert.Contains(nameof(BuildState.Prisms), changed);
    }

    [Fact]
    public void Host_Node_Is_Covered_Cannot_Allocate_And_Dependents_Ignore_Prerequisite()
    {
        var loadout = new TalentLoadout();
        TalentBoardAllocation allocation = loadout.SetBoard(1, MightBoard);
        const int totalPoints = 60;

        // n-0-2 为小型天赋（宿主位置候选），先点满它以解锁列门槛，再给它点满 3 次 n-1-1。
        for (int i = 0; i < 3; i++)
        {
            Assert.True(loadout.TryAllocate(1, "n-0-2", totalPoints));
        }

        for (int i = 0; i < 3; i++)
        {
            Assert.True(loadout.TryAllocate(1, "n-1-1", totalPoints));
        }

        Assert.Equal(6, allocation.Spent);
        Assert.Equal(3, allocation.PointsOf("n-0-2"));

        var prismLoadout = new PrismLoadout();
        prismLoadout.Select(false, Db.FindPrism("ethereal-prism-one-for-all")!);
        Assert.True(prismLoadout.Install(false, 1, "n-0-2", 0, 2));
        PrismBoardContext context = prismLoadout.ContextForBoard(1, MightBoard.Tree)!;

        // 宿主位置不能加点；已投入点数退还。
        Assert.Equal(TalentAllocateBlock.CoveredByPrism, allocation.CanAllocate("n-0-2", totalPoints - allocation.Spent, context));
        Assert.False(loadout.TryAllocate(1, "n-0-2", totalPoints, context));
        Assert.True(loadout.RefundNode(1, "n-0-2"));
        Assert.Equal(0, allocation.PointsOf("n-0-2"));
        Assert.Equal(3, allocation.Spent);
        Assert.True(loadout.IsValidWithPrism(1, context));

        // 宿主是 n-1-2 的前置：取消前置限制，可直接加点（此时已投入 3 点，满足列门槛）。
        Assert.True(context.IgnoresPrerequisite(MightBoard.Tree.Nodes.Single(n => n.Id == "n-1-2")));
        Assert.Contains(context.EffectLinesFor(MightBoard.Tree.Nodes.Single(n => n.Id == "n-1-2")), l => l.Contains("取消前置"));
        Assert.Equal(TalentAllocateBlock.None, allocation.CanAllocate("n-1-2", totalPoints - allocation.Spent, context));
        Assert.True(loadout.TryAllocate(1, "n-1-2", totalPoints, context));
        Assert.Equal(1, allocation.PointsOf("n-1-2"));
        Assert.True(loadout.IsValidWithPrism(1, context));
        Assert.False(loadout.IsValidWithPrism(1, null));

        // 宿主位置存在未退还加点时，棱镜规则校验不通过（由调用方退还 / 重置）。
        var rawLoadout = new TalentLoadout();
        TalentBoardAllocation rawAllocation = rawLoadout.SetBoard(1, MightBoard);
        Assert.True(rawLoadout.TryAllocate(1, "n-0-2", totalPoints));
        Assert.False(rawAllocation.ValidateWithPrism(context));
    }

    [Fact]
    public void Rare_Affix_Applies_Per_Talent_Point_And_Phantasm_Boosts_By_75_Percent()
    {
        var state = new BuildState();
        TalentBoardAllocation allocation = state.Talents.SetBoard(1, MightBoard);

        // 先解锁列门槛，再投点：n-0-2 (3) + n-1-1 (3) + n-2-2 (2) = 8 点，均在随后 3×3 范围内的小型天赋上。
        for (int i = 0; i < 3; i++) Assert.True(state.Talents.TryAllocate(1, "n-0-2", 100));
        for (int i = 0; i < 3; i++) Assert.True(state.Talents.TryAllocate(1, "n-1-1", 100));
        for (int i = 0; i < 2; i++) Assert.True(state.Talents.TryAllocate(1, "n-2-2", 100));
        Assert.Equal(8, allocation.Spent);

        PrismDefinition oneForAll = Db.FindPrism("ethereal-prism-one-for-all")!;
        PrismInstance prism = state.Prisms.Select(false, oneForAll);
        Assert.True(state.Prisms.SetAffix(false, PrismAffixSlot.Range, Db.FindAffix("1214308011")!)); // 3×3
        Assert.True(state.Prisms.SetAffix(false, PrismAffixSlot.Rare, Db.FindAffix("1214300011")!));  // +6% 攻击伤害（小型）
        Assert.True(state.Prisms.Install(false, 1, "n-1-2", 1, 2)); // 宿主 n-1-2（0 点），范围覆盖上述小型天赋

        BuildAffixList normalList = BuildAffixListBuilder.Build(state);
        BuildAffixLine normalLine = normalList.Groups.Single(g => g.SourceTab == "异度棱镜")
            .Lines.Single(l => l.Text == "+6% 攻击伤害");
        Assert.Equal("8/8 点", normalLine.TierBadge);
        Assert.True(normalLine.IncludeInCalculation);
        var normalResults = AffixStatCalculator.Calculate(state, normalList);
        Assert.Equal(48d, normalResults[CalcAffixStatRow.AttackDamage].ResultValue, 4); // 6% × 8 点

        // 切换为诡幻：随机词缀不重置，且基础词缀「+75% 该棱镜上的随机词缀的效果」生效（6% → 10.5%）。
        PrismInstance boosted = state.Prisms.Select(false, Db.FindPrism("ethereal-prism-phantasmagoria")!);
        Assert.Equal("1214300011", boosted.GetAffix(PrismAffixSlot.Rare)!.Id);
        Assert.Equal("1214308011", boosted.GetAffix(PrismAffixSlot.Range)!.Id);

        BuildAffixList boostedList = BuildAffixListBuilder.Build(state);
        BuildAffixLine boostedLine = boostedList.Groups.Single(g => g.SourceTab == "异度棱镜")
            .Lines.Single(l => l.Text == "10.5% 攻击伤害");
        Assert.Equal("8/8 点", boostedLine.TierBadge);
        var boostedResults = AffixStatCalculator.Calculate(state, boostedList);
        Assert.Equal(84d, boostedResults[CalcAffixStatRow.AttackDamage].ResultValue, 4); // 10.5% × 8 点
    }

    [Fact]
    public void Divinity_Feature_Remains_Present_On_Prism_Branch()
    {
        // 该分支同时包含上一项「冥王神格」功能，避免合并 / rebase 时误删。
        Assert.Equal(3, NetherKingDivinityDatabase.Default.TypeCount);
        Assert.Equal(116, NetherKingDivinityDatabase.Default.AffixCount);
    }
}
