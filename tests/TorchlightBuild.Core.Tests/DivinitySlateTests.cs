using TorchlightBuild.Core.Divinities;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>校验神格石板数据（tlidb 六类非传奇 / 7 传奇 / 190 核心（含新神 36）/ 冥王分类）与 24 格棋盘摆放规则。</summary>
public class DivinitySlateTests
{
    private static readonly DivinitySlateDatabase Db = DivinitySlateDatabase.Default;

    [Fact]
    public void Database_Loads_All_Divinity_Slate_Categories()
    {
        Assert.Equal(6, Db.NonLegendaryTypeCount);
        Assert.Equal(6, Db.ShapeCount);
        Assert.Equal(36, Db.NonLegendaryTypes.Sum(t => t.Shapes.Count));
        Assert.Equal(36, Db.NonLegendaryTypes.SelectMany(t => t.Shapes).Select(s => s.ItemId).Distinct().Count());
        Assert.Equal(930, Db.NonLegendaryTalents.Count);
        Assert.Equal(27, Db.ExtraTalents.Count);
        Assert.Equal(190, Db.CoreTalentCount);
        Assert.Equal(7, Db.LegendarySlateCount);
        Assert.Equal(3, Db.NetherKingTypeCount);
        Assert.Equal(116, Db.NetherKingAffixCount);
        Assert.Equal(1236, Db.TotalTalentPoolCount);
        Assert.Equal(1, Db.NetherKingMaxEquipped);
        Assert.Equal(3, Db.NetherKingSlotCount);

        Assert.Equal(395, Db.NonLegendaryTalents.Count(t => t.Kind == DivinitySlateTalentKind.Small));
        Assert.Equal(285, Db.NonLegendaryTalents.Count(t => t.Kind == DivinitySlateTalentKind.Medium));
        Assert.Equal(250, Db.NonLegendaryTalents.Count(t => t.Kind == DivinitySlateTalentKind.LegendaryMedium));
        Assert.Equal(0, Db.NonLegendaryTalents.Count(t => t.IsExtra));
    }

    [Fact]
    public void Six_NonLegendary_Types_Match_Talent_Pools_And_Shape_Items()
    {
        var expected = new Dictionary<string, (string god, string attr, int small, int medium, int legendary, string itemBase)>
        {
            ["hunting"] = ("狩猎之神", "敏捷", 60, 44, 57, "260001"),
            ["deception"] = ("欺诈之神", "敏捷、智慧", 65, 47, 34, "260101"),
            ["knowledge"] = ("知识之神", "智慧", 70, 45, 50, "260201"),
            ["war"] = ("征战之神", "力量、敏捷", 65, 46, 33, "260301"),
            ["machines"] = ("机械之神", "力量、智慧", 68, 54, 27, "260401"),
            ["might"] = ("巨力之神", "力量", 67, 49, 49, "260501"),
        };

        foreach ((string id, var exp) in expected)
        {
            DivinitySlateTypeDefinition type = Db.FindType(id)!;
            Assert.Equal(exp.god, type.GodName);
            Assert.Equal(exp.attr, type.Attribute);
            Assert.Equal(exp.small, type.SmallTalentCount);
            Assert.Equal(exp.medium, type.MediumTalentCount);
            Assert.Equal(exp.legendary, type.LegendaryMediumTalentCount);
            Assert.Equal(6, type.Shapes.Count);
            Assert.Equal(new[] { "L1", "L2", "O1", "T1", "Z1", "Z2" }, type.Shapes.Select(s => s.ShapeId));
            Assert.Equal(exp.itemBase, type.Shapes.Single(s => s.ShapeId == "Z1").ItemId);

            IReadOnlyList<DivinitySlateTalentDefinition> pool = Db.TalentsForCategory(id);
            Assert.Equal(exp.small, pool.Count(t => t.Kind == DivinitySlateTalentKind.Small));
            Assert.Equal(exp.medium, pool.Count(t => t.Kind == DivinitySlateTalentKind.Medium));
            Assert.Equal(exp.legendary, pool.Count(t => t.Kind == DivinitySlateTalentKind.LegendaryMedium));
            Assert.All(pool, t => Assert.False(t.IsExtra));
            Assert.All(pool, t => Assert.Equal(id, t.CategoryId));
        }

        Assert.Contains(Db.NonLegendaryTalents, t => t.GodName == "狩猎之神" && t.CategoryId == "hunting");
        Assert.All(Db.ExtraTalents, t => Assert.True(t.IsExtra));
        Assert.All(Db.ExtraTalents, t => Assert.Equal("new-god", t.CategoryId));
        Assert.All(Db.ExtraTalents, t => Assert.Equal(DivinitySlateTalentKind.Core, t.Kind));
        Assert.Equal(36, Db.CoreTalents.Count(t => t.CategoryId == "new-god"));
        Assert.Equal(36, Db.CoreTalents.Count(t => t.GroupName == "新神"));
    }

    [Fact]
    public void Six_NonLegendary_Shapes_Are_Four_Connected_Cells()
    {
        Assert.Equal(new[] { "L1", "L2", "O1", "T1", "Z1", "Z2" }, Db.Shapes.Select(s => s.Id));
        Assert.All(Db.Shapes, shape =>
        {
            Assert.Equal(4, shape.CellCount);
            Assert.Equal(0, shape.Cells.Min(c => c.Row));
            Assert.Equal(0, shape.Cells.Min(c => c.Column));

            // 四格必须正交连通。
            var seen = new HashSet<DivinityBoardCell> { shape.Cells[0] };
            var queue = new Queue<DivinityBoardCell>();
            queue.Enqueue(shape.Cells[0]);
            while (queue.Count > 0)
            {
                DivinityBoardCell cur = queue.Dequeue();
                foreach (DivinityBoardCell next in shape.Cells)
                {
                    if (seen.Contains(next) || Math.Abs(next.Row - cur.Row) + Math.Abs(next.Column - cur.Column) != 1)
                    {
                        continue;
                    }

                    seen.Add(next);
                    queue.Enqueue(next);
                }
            }

            Assert.Equal(4, seen.Count);
        });
    }

    [Fact]
    public void Talent_Kinds_Caps_And_Extra_NewGod_Talents_Match_Tlidb()
    {
        Assert.Equal(135, Db.NonLegendaryTalents.Count(t => t.Cap == 1));
        Assert.Equal(115, Db.NonLegendaryTalents.Count(t => t.Kind == DivinitySlateTalentKind.LegendaryMedium && t.Cap is null));
        Assert.All(Db.NonLegendaryTalents.Where(t => t.Cap is not null), t => Assert.Equal(DivinitySlateTalentKind.LegendaryMedium, t.Kind));
        Assert.All(Db.NonLegendaryTalents.Where(t => t.Kind != DivinitySlateTalentKind.LegendaryMedium), t => Assert.Null(t.Cap));

        DivinitySlateTalentDefinition small = Db.NonLegendaryTalents.First(t => t.Kind == DivinitySlateTalentKind.Small && t.CategoryId == "might");
        Assert.Equal("+9% 伤害", small.Text);
        Assert.Equal("小型天赋", small.Name);

        DivinitySlateTalentDefinition capped = Db.NonLegendaryTalents.First(t => t.Kind == DivinitySlateTalentKind.LegendaryMedium && t.Cap == 1);
        Assert.Equal("神格生效上限：1", capped.CapText);
        Assert.Equal("传奇中型天赋", capped.Name);
        Assert.DoesNotContain("神格生效上限", capped.Text);
    }

    [Fact]
    public void Core_Talents_Are_Limited_To_Pedigree_Of_Gods()
    {
        Assert.Equal(190, Db.CoreTalents.Count);
        Assert.All(Db.CoreTalents, t =>
        {
            Assert.Equal(DivinitySlateTalentKind.Core, t.Kind);
            Assert.True(t.IsCore);
            Assert.Equal("核心天赋", t.KindName);
            Assert.DoesNotContain("神格生效上限", t.Text);
        });
        Assert.Equal(141, Db.CoreTalents.Count(t => t.Cap == 1));
        Assert.Equal(49, Db.CoreTalents.Count(t => t.Cap is null));
        Assert.Equal(36, Db.CoreTalents.Count(t => t.GroupName == "新神"));
        Assert.Equal(22, Db.CoreTalents.Count(t => t.GroupName.Length == 0));
        Assert.Equal(18, Db.CoreTalents.Count(t => t.CoreLevel == 1));
        Assert.Equal(136, Db.CoreTalents.Count(t => t.CoreLevel == 2));
        Assert.Equal(36, Db.CoreTalents.Count(t => t.CoreLevel is null));
        Assert.Contains(Db.CoreTalents, t => t.Name == "万界如常" && t.GroupName == "新神" && t.Cap == 1);
        Assert.Contains(Db.CoreTalents, t => t.Name == "一荣俱荣" && t.GroupName.Length == 0);
        Assert.Contains("神之谱系", Db.Rules.CoreTalentRule);
    }

    [Fact]
    public void Legendary_Slates_Load_Effects_Icons_Caps_And_Shapes()
    {
        Assert.Equal(7, Db.LegendarySlates.Count);
        Assert.Equal(7, Db.LegendarySlates.Select(s => s.Icon).Distinct().Count());
        Assert.All(Db.LegendarySlates, s =>
        {
            Assert.NotEmpty(s.Effects);
            Assert.NotEmpty(s.Shape.Cells);
            Assert.NotEmpty(s.Icon);
            Assert.NotEmpty(s.SourceUrl);
            Assert.False(string.IsNullOrWhiteSpace(s.ShapeName));
        });

        var expected = new Dictionary<string, int?>
        {
            ["sparks_of_moth_fire"] = 3,
            ["fallen_starlight"] = 3,
            ["a_corner_of_divinity"] = 3,
            ["space_rift"] = null,
            ["pedigree_of_gods"] = 1,
            ["residence_of_stars"] = null,
            ["when_sparks_set_the_prairie_ablaze"] = 1,
        };
        foreach ((string id, int? cap) in expected)
        {
            Assert.Equal(cap, Db.FindLegendarySlate(id)!.EffectCap);
        }

        Assert.Equal(1, Db.FindLegendarySlate("sparks_of_moth_fire")!.Shape.CellCount);
        Assert.Equal(2, Db.FindLegendarySlate("fallen_starlight")!.Shape.CellCount);
        Assert.Equal(3, Db.FindLegendarySlate("a_corner_of_divinity")!.Shape.CellCount);
        DivinityLegendarySlateDefinition spaceRift = Db.FindLegendarySlate("space_rift")!;
        Assert.Equal(6, spaceRift.Shape.CellCount);
        Assert.Equal("6 格直线", spaceRift.ShapeName);
        Assert.Equal(6, spaceRift.Shape.RowCount);
        Assert.Equal(1, spaceRift.Shape.ColumnCount);
        Assert.Equal(7, Db.FindLegendarySlate("pedigree_of_gods")!.Shape.CellCount);
        Assert.Equal(8, Db.FindLegendarySlate("residence_of_stars")!.Shape.CellCount);
        Assert.Equal(1, Db.FindLegendarySlate("when_sparks_set_the_prairie_ablaze")!.Shape.CellCount);

        DivinityLegendarySlateDefinition pedigree = Db.FindLegendarySlate("pedigree_of_gods")!;
        Assert.Contains(pedigree.Effects, e => e.Contains("一级核心天赋"));
        Assert.Contains(pedigree.Effects, e => e.Contains("二级核心天赋"));
        Assert.Contains(pedigree.Effects, e => e.Contains("<小型天赋或中型天赋>"));

        DivinityLegendarySlateDefinition spark = Db.FindLegendarySlate("sparks_of_moth_fire")!;
        Assert.Equal(4, spark.Effects.Count);
        Assert.Contains(spark.Effects, e => e.Contains("无法复制核心天赋"));
        Assert.Contains("该神格石板生效上限：3", spark.EffectCapText);

        DivinityLegendarySlateDefinition rift = Db.FindLegendarySlate("space_rift")!;
        Assert.Equal("未标注上限", rift.EffectCapText);
    }

    [Fact]
    public void NetherKing_Slates_Are_Three_Types_And_Rule_Is_Preserved()
    {
        Assert.Equal(3, Db.NetherKingTypes.Count);
        Assert.Equal(new[] { "审判", "侵染", "放逐" }, Db.NetherKingTypes.Select(t => t.ShortName));
        Assert.Contains("守夜", Db.Rules.NetherConcept);
        Assert.Contains(Db.NetherKingTypes, t => t.ShortName == "放逐" && t.Description.Contains("相邻"));
        Assert.Contains(Db.NetherKingTypes, t => t.ShortName == "审判" && t.Description.Contains("40%"));
    }

    [Fact]
    public void Basic_Rules_Are_Recorded_From_ManualRule()
    {
        Assert.Contains("新神的造像", Db.Rules.Overview);
        Assert.Contains("非传奇神格石板全域掉落", Db.Rules.DropRules.Single(r => r.Contains("全域掉落")));
        Assert.Contains("蛾火燎原之刻", Db.Rules.DropRules.Single(r => r.Contains("除蛾火")));
        Assert.Contains("守夜", Db.Rules.DropRules.Single(r => r.Contains("守夜")));
        Assert.NotEmpty(Db.Rules.ImprintRules);
        Assert.Contains(Db.Rules.ImprintRules, r => r.Contains("随机1~3个神格孔位"));
        Assert.Contains(Db.Rules.ImprintRules, r => r.Contains("传奇中型天赋点只能被烙印在传奇（金）神格孔位上"));
        Assert.Contains("黑色格子", Db.Rules.BoardConcept);
        Assert.Contains("L1/L2/O1/T1/Z1/Z2", Db.Rules.ShapeNote);
        Assert.Contains("神格生效上限", Db.Rules.CapNote);
        Assert.Equal(4, Db.Rules.NonLegendaryCellCount);
        Assert.Equal(6, Db.Rules.NonLegendaryShapeCount);
        Assert.Equal(6, Db.Rules.NonLegendaryCategoryCount);
        Assert.Equal(5, Db.Rules.NonLegendaryMaxTalentAffixes);
        Assert.Equal(5, Db.Rules.NonLegendaryMaxLegendaryMediumTalents);
    }

    [Fact]
    public void Board_Has_24_Cells_In_The_Reference_Shape()
    {
        Assert.Equal(24, DivinityBoardLayout.Cells.Count);
        Assert.Equal(24, DivinityBoardLayout.Cells.Distinct().Count());
        Assert.Equal(2, DivinityBoardLayout.Cells.Count(c => c.Row == 0));
        Assert.Equal(4, DivinityBoardLayout.Cells.Count(c => c.Row == 1));
        Assert.Equal(6, DivinityBoardLayout.Cells.Count(c => c.Row == 2));
        Assert.Equal(6, DivinityBoardLayout.Cells.Count(c => c.Row == 3));
        Assert.Equal(4, DivinityBoardLayout.Cells.Count(c => c.Row == 4));
        Assert.Equal(2, DivinityBoardLayout.Cells.Count(c => c.Row == 5));

        Assert.Contains(new DivinityBoardCell(0, 2), DivinityBoardLayout.Cells);
        Assert.Contains(new DivinityBoardCell(0, 3), DivinityBoardLayout.Cells);
        Assert.DoesNotContain(new DivinityBoardCell(0, 0), DivinityBoardLayout.Cells);
        Assert.DoesNotContain(new DivinityBoardCell(5, 5), DivinityBoardLayout.Cells);
        Assert.False(DivinityBoardLayout.Contains(2, 6));
        Assert.False(DivinityBoardLayout.Contains(-1, 2));
    }

    [Fact]
    public void Shape_Rotation_Returns_Normalized_FourCell_Shapes()
    {
        DivinitySlateShape l1 = Db.FindShape("L1")!;
        DivinitySlateShape rotated = l1.RotateClockwise();
        Assert.Equal(4, rotated.CellCount);
        Assert.Equal(0, rotated.Cells.Min(c => c.Row));
        Assert.Equal(0, rotated.Cells.Min(c => c.Column));
        Assert.Equal(new[]
        {
            new DivinityBoardCell(0, 0),
            new DivinityBoardCell(0, 1),
            new DivinityBoardCell(1, 0),
            new DivinityBoardCell(2, 0),
        }, rotated.Cells.OrderBy(c => c.Row).ThenBy(c => c.Column));

        DivinitySlateShape once = l1;
        for (int i = 0; i < 4; i++)
        {
            once = once.RotateClockwise();
        }

        Assert.Equal(l1.Cells.OrderBy(c => c.Row).ThenBy(c => c.Column),
            once.Cells.OrderBy(c => c.Row).ThenBy(c => c.Column));
    }

    [Fact]
    public void Shape_Options_Carry_Preview_Rotation_Degrees()
    {
        DivinitySlateShape l1 = Db.FindShape("L1")!;
        IReadOnlyList<DivinitySlateShape> rotations = DivinitySlateShapeRotations.UniqueRotations(l1);
        Assert.Equal(new[] { "L1", "L1_r1", "L1_r2", "L1_r3" }, rotations.Select(s => s.Id));
        Assert.Equal(new[] { 0, 90, 180, 270 }, rotations.Select(s => s.RotationDegrees));
        Assert.Contains("· 270°", rotations[3].Name);

        // 方形四向重合，只有 0° 一个选项；旋转工具仍按实际格子去重。
        Assert.Single(DivinitySlateShapeRotations.UniqueRotations(Db.FindShape("O1")!));

        // 冥王侵染的 3 格直线只有 0° / 90° 两个选项；审判的四个缺角位置不旋转。
        IReadOnlyList<DivinitySlateShape> contamination = DivinityNetherSlateShapes.ShapesFor(NetherKingDivinityTypeIds.Contamination);
        Assert.Equal(new[] { 0, 90 }, contamination.Select(s => s.RotationDegrees));
        Assert.All(DivinityNetherSlateShapes.JudgmentShapes, s => Assert.Equal(0, s.RotationDegrees));
    }

    [Fact]
    public void Board_Places_And_Rejects_Invalid_Shapes()
    {
        var board = new DivinitySlateBoard();
        Assert.Equal(24, board.CellCount);
        Assert.Equal(0, board.UsedCellCount);

        DivinitySlateShape l1 = Db.FindShape("L1")!;
        var request = new DivinitySlatePlacementRequest
        {
            Kind = DivinitySlateKind.NonLegendary,
            SlateId = "hunting:L1",
            DisplayName = "狩猎之神的神格 · L1",
            Shape = l1,
            CategoryId = "hunting",
        };

        Assert.True(board.TryPlace(request, 0, 2, out DivinityPlacedSlate? placed, out string? reason), reason);
        Assert.NotNull(placed);
        Assert.Equal("slate1", placed!.InstanceId);
        Assert.Equal(new[]
        {
            new DivinityBoardCell(0, 2),
            new DivinityBoardCell(1, 2),
            new DivinityBoardCell(1, 3),
            new DivinityBoardCell(1, 4),
        }, placed.Cells);
        Assert.Equal(4, board.UsedCellCount);
        Assert.Same(placed, board.GetPlacementAt(0, 2));
        Assert.Null(board.GetPlacementAt(2, 0));

        // 重叠
        Assert.False(board.TryPlace(request, 0, 2, out _, out reason));
        Assert.Contains("重叠", reason);

        // 越界（row 0 的 col 0/1 不在棋盘内）
        Assert.False(board.TryPlace(request, 0, 0, out _, out reason));
        Assert.Equal("石板超出棋盘范围。", reason);

        // 移除后可以重新放置到同一位置
        Assert.True(board.Remove(placed.InstanceId));
        Assert.False(board.IsCellOccupied(0, 2));
        Assert.True(board.TryPlace(request, 0, 2, out placed, out reason), reason);
        Assert.Equal("slate2", placed!.InstanceId);
        Assert.True(board.RemoveAt(1, 3));
        Assert.Equal(0, board.PlacementCount);

        var moveBoard = new DivinitySlateBoard();
        Assert.True(moveBoard.TryPlace(request, 0, 2, out DivinityPlacedSlate? movable, out reason), reason);
        Assert.True(moveBoard.TryMove(movable!.InstanceId, 2, 2, out reason), reason);
        Assert.Same(movable, moveBoard.GetPlacementAt(2, 2));
        Assert.Null(moveBoard.GetPlacementAt(0, 2));
        Assert.False(moveBoard.TryMove(movable.InstanceId, 0, 0, out reason));
        Assert.Contains("超出棋盘", reason);
        Assert.Same(movable, moveBoard.GetPlacementAt(2, 2));

        var blockerShape = new DivinitySlateShape("test-one-cell", "1 格", new[] { new DivinityBoardCell(0, 0) });
        var blockerRequest = new DivinitySlatePlacementRequest
        {
            Kind = DivinitySlateKind.NonLegendary,
            SlateId = "test:blocker",
            DisplayName = "阻挡石板",
            Shape = blockerShape,
            CategoryId = "hunting",
        };
        Assert.True(moveBoard.TryPlace(blockerRequest, 1, 2, out _, out reason), reason);
        Assert.False(moveBoard.TryMove(movable.InstanceId, 0, 2, out reason));
        Assert.Contains("重叠", reason);
        Assert.Same(movable, moveBoard.GetPlacementAt(2, 2));
    }

    [Fact]
    public void Board_Accepts_Large_Legendary_Shapes()
    {
        var board = new DivinitySlateBoard();
        DivinityLegendarySlateDefinition pedigree = Db.FindLegendarySlate("pedigree_of_gods")!;
        var pedigreeRequest = new DivinitySlatePlacementRequest
        {
            Kind = DivinitySlateKind.Legendary,
            SlateId = pedigree.Id,
            DisplayName = pedigree.Name,
            Shape = pedigree.Shape,
            EffectLines = pedigree.Effects,
            EffectCap = pedigree.EffectCap,
        };
        Assert.True(board.TryPlace(pedigreeRequest, 1, 1, out DivinityPlacedSlate? placed, out string? reason), reason);
        Assert.Equal(7, placed!.Cells.Count);
        Assert.All(placed.Cells, c => Assert.True(DivinityBoardLayout.Contains(c.Row, c.Column)));

        DivinityLegendarySlateDefinition residence = Db.FindLegendarySlate("residence_of_stars")!;
        var residenceRequest = new DivinitySlatePlacementRequest
        {
            Kind = DivinitySlateKind.Legendary,
            SlateId = residence.Id,
            DisplayName = residence.Name,
            Shape = residence.Shape,
            EffectLines = residence.Effects,
            EffectCap = residence.EffectCap,
        };
        // 棋盘剩余位置不足以容纳第二块 8 格形状；更换新棋盘后再放。
        var board2 = new DivinitySlateBoard();
        Assert.True(board2.TryPlace(residenceRequest, 1, 1, out placed, out reason), reason);
        Assert.Equal(8, placed!.Cells.Count);
        Assert.All(placed.Cells, c => Assert.True(DivinityBoardLayout.Contains(c.Row, c.Column)));

        DivinityLegendarySlateDefinition rift = Db.FindLegendarySlate("space_rift")!;
        var riftRequest = new DivinitySlatePlacementRequest
        {
            Kind = DivinitySlateKind.Legendary,
            SlateId = rift.Id,
            DisplayName = rift.Name,
            Shape = rift.Shape,
            EffectLines = rift.Effects,
            EffectCap = rift.EffectCap,
        };
        var riftBoard = new DivinitySlateBoard();
        Assert.True(riftBoard.TryPlace(riftRequest, 0, 2, out placed, out reason), reason);
        Assert.Equal(6, placed!.Cells.Count);
        Assert.All(placed.Cells, c => Assert.True(DivinityBoardLayout.Contains(c.Row, c.Column)));

        // 旋转后可以让锚点落在非黑色格（左上角虚线锚点），再通过拖动贴到棋盘顶端。
        var rotatedRequest = new DivinitySlatePlacementRequest
        {
            Kind = DivinitySlateKind.Legendary,
            SlateId = pedigree.Id,
            DisplayName = pedigree.Name,
            Shape = pedigree.Shape.RotateClockwise(),
            EffectLines = pedigree.Effects,
            EffectCap = pedigree.EffectCap,
        };
        var topBoard = new DivinitySlateBoard();
        Assert.True(topBoard.TryPlace(rotatedRequest, 1, 1, out placed, out reason), reason);
        Assert.True(topBoard.TryMove(placed!.InstanceId, 0, 1, out reason), reason);
        Assert.Equal(0, placed.AnchorRow);
        Assert.Equal(1, placed.AnchorColumn);
        Assert.All(placed.Cells, c => Assert.True(DivinityBoardLayout.Contains(c.Row, c.Column)));
    }

    [Fact]
    public void NetherKing_Slates_Have_Judgment_Marked_Positions_And_Icon_Shapes()
    {
        Assert.Equal(new[]
        {
            new DivinityBoardCell(1, 1),
            new DivinityBoardCell(1, 4),
            new DivinityBoardCell(4, 1),
            new DivinityBoardCell(4, 4),
        }, DivinityNetherSlateShapes.JudgmentMarkedCells);
        Assert.Equal(new DivinityBoardCell(1, 1), DivinityNetherSlateShapes.JudgmentAnchor);

        Assert.Equal(4, DivinityNetherSlateShapes.JudgmentShapes.Count);
        Assert.All(DivinityNetherSlateShapes.JudgmentShapes, shape =>
        {
            Assert.Equal(3, shape.CellCount);
            Assert.True(DivinityNetherSlateShapes.IsJudgmentShape(shape.Id));
        });
        Assert.Equal("缺左下", DivinityNetherSlateShapes.JudgmentShapes[DivinityNetherSlateShapes.DefaultJudgmentShapeIndex].Name);

        // 默认缺左下：占左上、右上、右下。
        DivinitySlateShape defaultShape = DivinityNetherSlateShapes.JudgmentShapes[DivinityNetherSlateShapes.DefaultJudgmentShapeIndex];
        Assert.Equal(new[]
        {
            new DivinityBoardCell(1, 1),
            new DivinityBoardCell(1, 4),
            new DivinityBoardCell(4, 4),
        }, defaultShape.At(1, 1).OrderBy(c => c.Row).ThenBy(c => c.Column));

        Assert.Equal(2, DivinityNetherSlateShapes.ShapesFor(NetherKingDivinityTypeIds.Contamination).Count);
        Assert.Equal(2, DivinityNetherSlateShapes.ShapesFor(NetherKingDivinityTypeIds.Banishment).Count);
        Assert.Empty(DivinityNetherSlateShapes.ShapesFor("unknown"));

        DivinitySlateShape contamination = DivinityNetherSlateShapes.ShapesFor(NetherKingDivinityTypeIds.Contamination)[0];
        Assert.Equal(new[]
        {
            new DivinityBoardCell(0, 0),
            new DivinityBoardCell(1, 0),
            new DivinityBoardCell(2, 0),
        }, contamination.Cells.OrderBy(c => c.Row).ThenBy(c => c.Column));
    }

    [Fact]
    public void NetherKing_Affix_Caps_Are_Parsed_From_Tl_Divinity_Text()
    {
        var db = NetherKingDivinityDatabase.Default;
        Assert.Equal(7, db.Affixes.Count(a => a.Cap == 1));
        Assert.All(db.Affixes.Where(a => a.Cap is not null), a => Assert.Contains("神格生效上限：1", a.Text));
        Assert.All(db.Affixes.Where(a => a.Cap is null), a => Assert.DoesNotContain("神格生效上限", a.Text));
    }

    [Fact]
    public void Affix_Slot_Rules_Follow_Tlidb_Slate_Patterns()
    {
        Assert.Equal(5, DivinitySlateAffixRules.ForNonLegendary("hunting").Count);
        Assert.All(DivinitySlateAffixRules.ForNonLegendary("hunting"), rule =>
        {
            Assert.True(rule.AllowSmall);
            Assert.True(rule.AllowMedium);
            Assert.True(rule.AllowLegendaryMedium);
            Assert.False(rule.AllowCore);
            Assert.Equal("hunting", rule.CategoryId);
        });
        var spark = DivinitySlateAffixRules.ForLegendary("sparks_of_moth_fire");
        Assert.Single(spark);
        Assert.True(spark[0].AllowCopyDirection);
        Assert.False(spark[0].AllowSmall || spark[0].AllowMedium || spark[0].AllowLegendaryMedium || spark[0].AllowCore);
        Assert.Empty(DivinitySlateAffixRules.ForLegendary("when_sparks_set_the_prairie_ablaze"));
        var spaceRiftRule = DivinitySlateAffixRules.ForLegendary("space_rift");
        Assert.Single(spaceRiftRule);
        Assert.True(spaceRiftRule[0].AllowCopyDirection);
        Assert.Equal(
            new[] { DivinityCopyDirection.Left, DivinityCopyDirection.Right },
            spaceRiftRule[0].CopyDirectionOptions);
        Assert.False(spaceRiftRule[0].AllowSmall || spaceRiftRule[0].AllowMedium || spaceRiftRule[0].AllowLegendaryMedium || spaceRiftRule[0].AllowCore);
        Assert.Empty(DivinitySlateAffixRules.ForLegendary("residence_of_stars"));
        Assert.Equal(4, DivinitySlateAffixRules.ForLegendary("fallen_starlight").Count);
        Assert.Equal(2, DivinitySlateAffixRules.ForLegendary("a_corner_of_divinity").Count);
        Assert.Equal(4, DivinitySlateAffixRules.ForLegendary("pedigree_of_gods").Count);
        Assert.Equal(3, DivinitySlateAffixRules.ForNetherKing().Count);
        Assert.All(DivinitySlateAffixRules.ForNetherKing(), rule => Assert.True(rule.AllowNetherKingAffix));

        var fallen = DivinitySlateAffixRules.ForLegendary("fallen_starlight");
        Assert.True(fallen[0].AllowSmall && !fallen[0].AllowMedium);
        Assert.True(fallen[2].AllowSmall && fallen[2].AllowMedium);
        Assert.True(fallen[3].AllowMedium && !fallen[3].AllowSmall);

        var pedigree = DivinitySlateAffixRules.ForLegendary("pedigree_of_gods");
        DivinitySlateTalentDefinition core1 = Db.CoreTalents.First(t => t.CoreLevel == 1);
        DivinitySlateTalentDefinition core2 = Db.CoreTalents.First(t => t.CoreLevel == 2);
        Assert.True(pedigree[2].AllowsTalent(core1));
        Assert.False(pedigree[2].AllowsTalent(core2));
        Assert.True(pedigree[3].AllowsTalent(core2));
        Assert.False(pedigree[3].AllowsTalent(core1));

        // 新神 36 条全部是核心天赋：只能进神之谱系的核心槽，不能进小型 / 中型槽。
        DivinitySlateTalentDefinition newGodCore = Db.CoreTalents.First(t => t.CategoryId == "new-god");
        Assert.Equal(DivinitySlateTalentKind.Core, newGodCore.Kind);
        Assert.False(pedigree[0].AllowsTalent(newGodCore));
        Assert.False(pedigree[1].AllowsTalent(newGodCore));
        Assert.True(pedigree[2].AllowsTalent(newGodCore));
        Assert.True(pedigree[3].AllowsTalent(newGodCore));
        Assert.All(DivinitySlateAffixRules.ForNonLegendary("hunting"), rule => Assert.False(rule.AllowsTalent(newGodCore)));
        Assert.All(fallen, rule => Assert.False(rule.AllowsTalent(newGodCore)));

        DivinitySlateTalentDefinition huntingSmall = Db.TalentsForCategory("hunting").First(t => t.Kind == DivinitySlateTalentKind.Small);
        DivinitySlateTalentDefinition mightSmall = Db.TalentsForCategory("might").First(t => t.Kind == DivinitySlateTalentKind.Small);
        Assert.True(DivinitySlateAffixRules.ForNonLegendary("hunting")[0].AllowsTalent(huntingSmall));
        Assert.False(DivinitySlateAffixRules.ForNonLegendary("hunting")[0].AllowsTalent(mightSmall));
    }

    [Fact]
    public void Board_Can_Replace_Judgment_Shape_On_Same_Instance()
    {
        var board = new DivinitySlateBoard();
        DivinitySlateShape defaultShape = DivinityNetherSlateShapes.JudgmentShapes[DivinityNetherSlateShapes.DefaultJudgmentShapeIndex];
        var request = new DivinitySlatePlacementRequest
        {
            Kind = DivinitySlateKind.NetherKing,
            SlateId = "judgment",
            DisplayName = "冥王的神格：审判",
            Shape = defaultShape,
            CategoryId = "judgment",
        };
        Assert.True(board.TryPlace(request, 1, 1, out DivinityPlacedSlate? placed, out string? reason), reason);
        Assert.Equal(3, board.UsedCellCount);
        Assert.All(placed!.Cells, c => Assert.Contains(c, DivinityNetherSlateShapes.JudgmentMarkedCells));

        DivinitySlateShape rotatedOut = DivinityNetherSlateShapes.JudgmentShapes[0]; // 缺左上，换入左下
        Assert.True(board.TryReplaceShape(placed.InstanceId, rotatedOut, 1, 1, out reason), reason);
        Assert.Equal("slate1", placed.InstanceId);
        Assert.Equal(3, board.UsedCellCount);
        Assert.False(board.IsCellOccupied(1, 1));
        Assert.True(board.IsCellOccupied(4, 1));

        // 与其它石板冲突时拒绝替换，并保持原状。
        var other = new DivinitySlatePlacementRequest
        {
            Kind = DivinitySlateKind.NonLegendary,
            SlateId = "might:L1",
            DisplayName = "巨力之神的神格 · L1",
            Shape = Db.FindShape("L1")!,
            CategoryId = "might",
        };
        Assert.True(board.TryPlace(other, 1, 1, out _, out reason), reason);
        Assert.False(board.TryReplaceShape(placed.InstanceId, defaultShape, 1, 1, out reason));
        Assert.Contains("重叠", reason);
        Assert.True(board.IsCellOccupied(4, 1));
    }

    [Fact]
    public void Star_Moth_Fire_Copies_Last_Talent_From_Selected_Direction_And_Never_Copies_Core()
    {
        var board = new DivinitySlateBoard();
        DivinityPlacedSlate star = PlaceOneCell(board, "sparks_of_moth_fire", "星星蛾火", 2, 2);
        DivinityPlacedSlate source = PlaceOneCell(board, "fallen_starlight", "源石板", 1, 2);
        DivinityPlacedSlate below = PlaceOneCell(board, "fallen_starlight", "下侧石板", 3, 2);

        DivinitySlateTalentDefinition small = Db.NonLegendaryTalents.First(t => t.Kind == DivinitySlateTalentKind.Small);
        DivinitySlateTalentDefinition medium = Db.NonLegendaryTalents.First(t => t.Kind == DivinitySlateTalentKind.Medium);
        DivinitySlateTalentDefinition core = Db.CoreTalents.First(t => t.Cap == 1);

        var starSelections = new DivinityAffixReference?[] { DivinityAffixReference.ForDirection(DivinityCopyDirection.Up) };
        var upSourceSelections = new DivinityAffixReference?[]
        {
            DivinityAffixReference.ForTalent(small),
            DivinityAffixReference.ForTalent(medium),
        };
        var belowSourceSelections = new DivinityAffixReference?[]
        {
            DivinityAffixReference.ForTalent(medium),
            DivinityAffixReference.ForTalent(core),
        };

        var result = DivinityCopyResolver.Resolve(board, new Dictionary<string, IReadOnlyList<DivinityAffixReference?>>
        {
            [star.InstanceId] = starSelections,
            [source.InstanceId] = upSourceSelections,
            [below.InstanceId] = belowSourceSelections,
        });

        DivinitySlateAffixResolution starResolution = result.Slates.Single(s => s.Placement.InstanceId == star.InstanceId);
        Assert.Equal(DivinityCopyDirection.Up, starResolution.CopyDirection);
        DivinityAffixEffect copied = Assert.Single(starResolution.Copied);
        Assert.True(copied.IsCopied);
        Assert.True(copied.IsEffective);
        Assert.Equal(medium.Id, copied.Reference.Id);
        Assert.Equal("源石板", copied.SourcePlacementName);
        Assert.Empty(result.Slates.Single(s => s.Placement.InstanceId == below.InstanceId).Copied);

        // 未选择方向时不复制。
        var noDirection = DivinityCopyResolver.Resolve(board, new Dictionary<string, IReadOnlyList<DivinityAffixReference?>>
        {
            [source.InstanceId] = upSourceSelections,
            [below.InstanceId] = belowSourceSelections,
        });
        Assert.Empty(noDirection.Slates.Single(s => s.Placement.InstanceId == star.InstanceId).Copied);
    }

    [Fact]
    public void Moth_Fire_Prairie_Copies_All_Adjacent_Last_Talents_And_Marks_Capped_Legendary_Ineffective()
    {
        var board = new DivinitySlateBoard();
        DivinityPlacedSlate prairie = PlaceOneCell(board, "when_sparks_set_the_prairie_ablaze", "蛾火燎原之刻", 2, 2);
        DivinityPlacedSlate diagonal = PlaceOneCell(board, "fallen_starlight", "斜邻石板", 1, 1);
        DivinityPlacedSlate right = PlaceOneCell(board, "fallen_starlight", "右侧石板", 2, 3);
        DivinityPlacedSlate coreNeighbor = PlaceOneCell(board, "fallen_starlight", "核心石板", 3, 2);

        DivinitySlateTalentDefinition small = Db.NonLegendaryTalents.First(t => t.Kind == DivinitySlateTalentKind.Small);
        DivinitySlateTalentDefinition medium = Db.NonLegendaryTalents.First(t => t.Kind == DivinitySlateTalentKind.Medium);
        DivinitySlateTalentDefinition cappedLegendary = Db.NonLegendaryTalents.First(t => t.Kind == DivinitySlateTalentKind.LegendaryMedium && t.Cap == 1);
        DivinitySlateTalentDefinition core = Db.CoreTalents.First(t => t.Cap == 1);

        var result = DivinityCopyResolver.Resolve(board, new Dictionary<string, IReadOnlyList<DivinityAffixReference?>>
        {
            [prairie.InstanceId] = Array.Empty<DivinityAffixReference?>(),
            [diagonal.InstanceId] = new DivinityAffixReference?[]
            {
                DivinityAffixReference.ForTalent(small),
                DivinityAffixReference.ForTalent(cappedLegendary),
            },
            [right.InstanceId] = new DivinityAffixReference?[]
            {
                DivinityAffixReference.ForTalent(medium),
            },
            [coreNeighbor.InstanceId] = new DivinityAffixReference?[]
            {
                DivinityAffixReference.ForTalent(core),
            },
        });

        IReadOnlyList<DivinityAffixEffect> copied = result.Slates.Single(s => s.Placement.InstanceId == prairie.InstanceId).Copied;
        Assert.Equal(2, copied.Count);
        DivinityAffixEffect capped = copied.Single(c => c.Reference.Id == cappedLegendary.Id);
        Assert.True(capped.IsCopied);
        Assert.False(capped.IsEffective);
        Assert.Contains("神格生效上限", capped.IneffectiveReason);
        Assert.Equal("斜邻石板", capped.SourcePlacementName);
        DivinityAffixEffect effective = copied.Single(c => c.Reference.Id == medium.Id);
        Assert.True(effective.IsEffective);
        Assert.Equal("右侧石板", effective.SourcePlacementName);

        // 核心不可复制，即使它是该相邻石板的最后一条天赋。
        Assert.DoesNotContain(copied, c => c.Reference.IsCore);
    }

    [Fact]
    public void Space_Rift_Copies_Only_Selected_Left_Or_Right_Side()
    {
        var board = new DivinitySlateBoard();
        DivinityPlacedSlate rift = PlaceOneCell(board, "space_rift", "寰空神隙", 2, 2);
        DivinityPlacedSlate left = PlaceOneCell(board, "fallen_starlight", "左侧石板", 2, 1);
        DivinityPlacedSlate right = PlaceOneCell(board, "fallen_starlight", "右侧石板", 2, 3);

        DivinitySlateTalentDefinition small = Db.NonLegendaryTalents.First(t => t.Kind == DivinitySlateTalentKind.Small);
        DivinitySlateTalentDefinition medium = Db.NonLegendaryTalents.First(t => t.Kind == DivinitySlateTalentKind.Medium);
        DivinitySlateTalentDefinition cappedLegendary = Db.NonLegendaryTalents.First(t => t.Kind == DivinitySlateTalentKind.LegendaryMedium && t.Cap == 1);
        DivinitySlateTalentDefinition core = Db.CoreTalents.First(t => t.Cap == 1);
        NetherKingDivinityAffixDefinition pinnacle = NetherKingDivinityDatabase.Default.Affixes.First(a => a.Kind == NetherKingDivinityAffixKind.Pinnacle);

        DivinityBoardAffixResolution ResolveWith(params DivinityAffixReference?[] direction)
            => DivinityCopyResolver.Resolve(board, new Dictionary<string, IReadOnlyList<DivinityAffixReference?>>
            {
                [rift.InstanceId] = direction,
                [left.InstanceId] = new DivinityAffixReference?[]
                {
                    DivinityAffixReference.ForTalent(small),
                    DivinityAffixReference.ForTalent(medium),
                    DivinityAffixReference.ForTalent(core),
                },
                [right.InstanceId] = new DivinityAffixReference?[]
                {
                    DivinityAffixReference.ForTalent(cappedLegendary),
                    DivinityAffixReference.ForNether(pinnacle),
                },
            });

        DivinityBoardAffixResolution leftResult = ResolveWith(DivinityAffixReference.ForDirection(DivinityCopyDirection.Left));
        DivinitySlateAffixResolution leftRift = leftResult.Slates.Single(s => s.Placement.InstanceId == rift.InstanceId);
        IReadOnlyList<DivinityAffixEffect> leftCopied = leftRift.Copied;
        Assert.Equal(DivinityCopyDirection.Left, leftRift.CopyDirection);
        Assert.Contains(leftCopied, c => c.Reference.Id == medium.Id && c.IsEffective);
        Assert.DoesNotContain(leftCopied, c => c.Reference.Id == small.Id);
        Assert.DoesNotContain(leftCopied, c => c.Reference.Id == cappedLegendary.Id);
        Assert.DoesNotContain(leftCopied, c => c.Reference.Id == pinnacle.Id);
        Assert.All(leftCopied, c => Assert.False(c.Reference.IsCore));

        DivinityBoardAffixResolution rightResult = ResolveWith(DivinityAffixReference.ForDirection(DivinityCopyDirection.Right));
        DivinitySlateAffixResolution rightRift = rightResult.Slates.Single(s => s.Placement.InstanceId == rift.InstanceId);
        IReadOnlyList<DivinityAffixEffect> rightCopied = rightRift.Copied;
        Assert.Equal(DivinityCopyDirection.Right, rightRift.CopyDirection);
        Assert.DoesNotContain(rightCopied, c => c.Reference.Id == medium.Id);
        Assert.Contains(rightCopied, c => c.Reference.Id == cappedLegendary.Id && !c.IsEffective);
        Assert.Contains(rightCopied, c => c.Reference.Id == pinnacle.Id && c.IsEffective);
        Assert.DoesNotContain(rightCopied, c => c.Reference.Id == small.Id);
        Assert.All(rightCopied, c => Assert.False(c.Reference.IsCore));

        DivinityBoardAffixResolution none = ResolveWith();
        DivinitySlateAffixResolution noneRift = none.Slates.Single(s => s.Placement.InstanceId == rift.InstanceId);
        Assert.Empty(noneRift.Copied);
        Assert.Null(noneRift.CopyDirection);
    }

    private static DivinityPlacedSlate PlaceOneCell(DivinitySlateBoard board, string slateId, string displayName, int row, int column)
    {
        var shape = new DivinitySlateShape("test-one-cell", "1 格", new[] { new DivinityBoardCell(0, 0) });
        var request = new DivinitySlatePlacementRequest
        {
            Kind = DivinitySlateKind.Legendary,
            SlateId = slateId,
            DisplayName = displayName,
            Shape = shape,
            CategoryId = "legendary",
        };
        Assert.True(board.TryPlace(request, row, column, out DivinityPlacedSlate? placed, out string? reason), reason);
        return placed!;
    }

}
