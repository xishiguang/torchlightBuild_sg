using System.IO.Compression;
using System.Xml.Linq;
using TorchlightBuild.Core;
using TorchlightBuild.Core.Divinities;
using TorchlightBuild.Core.Export;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.PactSpirits;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 计算页词缀列表补全神格 / 契灵 + 导出所有生效词条（选择 / 默认）到 Excel 的口径测试。
/// </summary>
public class EffectiveAffixExportTests
{
    [Fact]
    public void BuildAffixList_PlacesUnselectedSlate_StillShowsDivinityTabAndGroup()
    {
        var state = new BuildState();
        DivinitySlateDatabase db = DivinitySlateDatabase.Default;
        Assert.True(state.DivinitySlates.Board.TryPlace(
            new DivinitySlatePlacementRequest
            {
                Kind = DivinitySlateKind.NonLegendary,
                SlateId = "hunting:L1",
                DisplayName = "狩猎之神的神格",
                Shape = db.FindShape("L1")!,
                CategoryId = "hunting",
            }, 0, 2, out DivinityPlacedSlate? placed, out string? reason), reason);

        // 尚未选词条时也应出现「神格」页签与石板分组（空位展示，不计入词缀条数）
        BuildAffixList list = BuildAffixListBuilder.Build(state);
        BuildAffixTab divinityTab = Assert.Single(list.Tabs, t => t.TabLabel == "神格");
        BuildAffixGroup group = Assert.Single(divinityTab.Groups);
        Assert.Equal(placed!.DisplayName, group.ItemTitle);
        Assert.Equal(0, group.AffixCount);
        Assert.Equal(1, group.EmptySlotCount);
        Assert.True(group.Lines[0].IsEmpty);

        // 给石板选上词条后，空位变词条且出现在神格页签下
        DivinitySlateTalentDefinition talent = db.CoreTalents.Single(t => t.Id == "divinity.core.20002200");
        state.DivinitySlates.SetSelection(placed.InstanceId, 0, DivinityAffixReference.ForTalent(talent));
        BuildAffixList filled = BuildAffixListBuilder.Build(state);
        BuildAffixTab filledTab = Assert.Single(filled.Tabs, t => t.TabLabel == "神格");
        Assert.Contains(filledTab.Groups[0].Lines, l => !l.IsEmpty && l.Text.Contains("+2 投射物数量"));
    }

    [Fact]
    public void IsDefaultAffix_DistinguishesInnateDefaultsFromSelectedChoices()
    {
        static BuildAffixGroup Group(string tab, string badge = "") => new(tab, badge, "物品", "", "#FFFFFF", Array.Empty<BuildAffixLine>());
        static BuildAffixLine Line(string slot, string name = "词条") => new(slot, "", name, "文本", false);

        Assert.True(EffectiveAffixExporter.IsDefaultAffix(Group("装备"), Line("固有 1")));
        Assert.True(EffectiveAffixExporter.IsDefaultAffix(Group("装备"), Line("基础 1")));
        Assert.False(EffectiveAffixExporter.IsDefaultAffix(Group("装备"), Line("前缀 1")));
        Assert.False(EffectiveAffixExporter.IsDefaultAffix(Group("装备"), Line("后缀 1")));

        Assert.True(EffectiveAffixExporter.IsDefaultAffix(Group("角色", "特性"), Line("基础")));
        Assert.False(EffectiveAffixExporter.IsDefaultAffix(Group("角色", "特性"), Line("45 级")));
        Assert.True(EffectiveAffixExporter.IsDefaultAffix(Group("角色", "追忆"), Line("固有 1")));
        Assert.False(EffectiveAffixExporter.IsDefaultAffix(Group("角色", "追忆"), Line("随机 1")));

        Assert.True(EffectiveAffixExporter.IsDefaultAffix(Group("神格"), Line("石板效果")));
        Assert.False(EffectiveAffixExporter.IsDefaultAffix(Group("神格"), Line("词缀")));
        Assert.False(EffectiveAffixExporter.IsDefaultAffix(Group("神格"), Line("复制")));

        Assert.True(EffectiveAffixExporter.IsDefaultAffix(Group("契灵"), Line("内环")));
        Assert.False(EffectiveAffixExporter.IsDefaultAffix(Group("宿命"), Line("内环")));
        Assert.True(EffectiveAffixExporter.IsDefaultAffix(Group("异度棱镜"), Line("基础效果")));
        Assert.False(EffectiveAffixExporter.IsDefaultAffix(Group("异度棱镜"), Line("校准 1")));
        Assert.False(EffectiveAffixExporter.IsDefaultAffix(Group("天赋"), Line("小型天赋")));
        Assert.False(EffectiveAffixExporter.IsDefaultAffix(Group("技能", "光环"), Line("效果 1")));
    }

    [Fact]
    public void ExportWorkbook_IncludesDivinityPactDestinySkills_AndProducesValidXlsx()
    {
        var state = new BuildState();
        DivinitySlateDatabase slateDb = DivinitySlateDatabase.Default;
        Assert.True(state.DivinitySlates.Board.TryPlace(
            new DivinitySlatePlacementRequest
            {
                Kind = DivinitySlateKind.NonLegendary,
                SlateId = "hunting:L1",
                DisplayName = "狩猎之神的神格",
                Shape = slateDb.FindShape("L1")!,
                CategoryId = "hunting",
            }, 0, 2, out DivinityPlacedSlate? placed, out string? reason), reason);
        DivinitySlateTalentDefinition talent = slateDb.CoreTalents.Single(t => t.Id == "divinity.core.20002200");
        state.DivinitySlates.SetSelection(placed!.InstanceId, 0, DivinityAffixReference.ForTalent(talent));

        state.PactSpiritLoadout.SetBattle(0, PactSpiritDatabase.Default.Battle[0]);
        DestinyDefinition auraDestiny = DestinyDatabase.Default.All.Single(d => d.Id == "Micro_Fate_Aura_Effect");
        PactContractNodeDefinition innerNode = state.PactSpiritLoadout.BattleSlots[0].PactSpirit!.GainNodes.First(n => n.IsInnerNode);
        Assert.True(state.PactSpiritLoadout.InstallNodeDestiny(0, innerNode.Index, auraDestiny, out string? installReason), installReason);

        // 配置主技能并挂一个辅助（< & 等字符在文本中的转义与换行一起验证）
        string activeId = state.Skills.GetSkill(false, 0) ?? SkillDatabase.Default.ActiveSkills.First().Id;
        state.Skills.SetSkill(false, 0, activeId);
        foreach (Skill candidate in SkillDatabase.Default.SupportSkills)
        {
            try
            {
                state.Skills.SetSupport(false, 0, 0, candidate.Id);
                break;
            }
            catch (ArgumentException)
            {
                // 换下一个兼容该主技能的辅助
            }
        }

        Assert.NotNull(state.Skills.GetSupport(false, 0, 0));
        state.SetSelectedCalculatorSkill(activeId, 0);

        string path = Path.Combine(Path.GetTempPath(), $"tl_export_test_{Guid.NewGuid():N}.xlsx");
        try
        {
            EffectiveAffixExportSummary summary = EffectiveAffixExporter.WriteToFile(state, path, "所有投射物");
            Assert.Equal(summary.AllCount, summary.SelectedCount + summary.DefaultCount);
            Assert.True(summary.AllCount > 0);
            Assert.True(summary.DefaultCount > 0, "契灵默认契约盘词条应计入默认词条");
            Assert.True(summary.SelectedCount > 0, "神格所选词缀/宿命/辅助应计入选择词条");

            using var archive = ZipFile.OpenRead(path);
            string[] expectedEntries =
            {
                "[Content_Types].xml", "_rels/.rels", "xl/workbook.xml", "xl/_rels/workbook.xml.rels", "xl/styles.xml",
                "xl/worksheets/sheet1.xml", "xl/worksheets/sheet2.xml", "xl/worksheets/sheet3.xml", "xl/worksheets/sheet4.xml",
            };
            foreach (string name in expectedEntries)
            {
                ZipArchiveEntry? entry = archive.GetEntry(name);
                Assert.NotNull(entry);
                using Stream es = entry!.Open();
                XDocument doc = XDocument.Load(es); // XML 良构性校验（含特殊字符转义）
                Assert.NotNull(doc.Root);
            }

            string workbookXml = ReadEntry(archive, "xl/workbook.xml");
            Assert.Contains("全部词条", workbookXml);
            Assert.Contains("选择的词条", workbookXml);
            Assert.Contains("默认词条", workbookXml);
            Assert.Contains("配置与技能选择", workbookXml);

            string sheet1 = ReadEntry(archive, "xl/worksheets/sheet1.xml");
            Assert.Contains("神格", sheet1);
            Assert.Contains("契灵", sheet1);
            Assert.Contains("宿命", sheet1);
            Assert.Contains("辅助技能", sheet1);
            Assert.Contains("+2 投射物数量", sheet1);
            Assert.Contains("选择词条", sheet1);
            Assert.Contains("默认词条", sheet1);

            string sheet4 = ReadEntry(archive, "xl/worksheets/sheet4.xml");
            Assert.Contains("所有投射物", sheet4);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Theory]
    [InlineData("含 & < > 符号\n第二行", "含 & < > 符号\n第二行")]
    [InlineData("含控制字符\u0001\u0008应被剔除", "含控制字符\u0001\u0008应被剔除")]
    public void SimpleXlsxWriter_RoundTripsInlineStrings(string input, string expectedWhenParsed)
    {
        string path = Path.Combine(Path.GetTempPath(), $"tl_xlsx_min_{Guid.NewGuid():N}.xlsx");
        try
        {
            var sheet = new XlsxSheet("测试", new[] { "A" }, new[] { new[] { input } });
            SimpleXlsxWriter.Write(path, new[] { sheet });
            using var archive = ZipFile.OpenRead(path);
            using Stream stream = archive.GetEntry("xl/worksheets/sheet1.xml")!.Open();
            XDocument doc = XDocument.Load(stream);
            string cellText = doc.Descendants("{http://schemas.openxmlformats.org/spreadsheetml/2006/main}t").Last().Value;
            if (input.Contains('\u0001'))
            {
                Assert.DoesNotContain('\u0001', cellText);
                Assert.DoesNotContain('\u0008', cellText);
                Assert.StartsWith("含控制字符", cellText);
            }
            else
            {
                Assert.Equal(expectedWhenParsed, cellText);
            }
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    private static string ReadEntry(ZipArchive archive, string entryName)
    {
        using Stream stream = archive.GetEntry(entryName)!.Open();
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
