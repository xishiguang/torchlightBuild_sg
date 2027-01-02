using System.IO.Compression;
using System.Xml.Linq;
using TorchlightBuild.Core;
using TorchlightBuild.Core.Divinities;
using TorchlightBuild.Core.Export;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.PactSpirits;
using TorchlightBuild.Core.Prisms;
using TorchlightBuild.Core.Skills;
using TorchlightBuild.Core.Talents;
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

    [Fact]
    public void ExportWorkbook_IncludesIneffectiveEntries_WithStatusAndReasonColumns()
    {
        var state = new BuildState();

        // 英雄：选择一名有多分支特性的英雄（未点亮分支不应导出）
        Hero hero = HeroDatabase.Default.Heroes.First(h => !h.IsTree && h.Traits.Count(t => !t.IsBase) > 1);
        state.HeroTraits = new HeroTraitSelection(hero, state.Level, state.IsMemoryCarried);

        // 天赋：装入 1 块天赋板，只给 1 个普通节点加点；其余未加点节点与未选核心天赋不应导出
        TalentBoard board = TalentDatabase.Default.Find("God_of_Might")!;
        state.Talents.SetBoard(1, board);
        TalentBoardAllocation alloc = state.Talents.GetSlot(1)!;
        TalentTreeNode? allocNode = alloc.Tree.Nodes
            .Where(n => n.Kind == TalentNodeKind.Small && n.MaxPoints >= 3)
            .FirstOrDefault(n => state.Talents.TryAllocate(1, n.Id, 32));
        Assert.NotNull(allocNode);

        // 契灵：等级设为 1 级，并在一个内环节点安装小型命运、在一个中环节点安装双生天命（仅 1 个未激活）
        PactSpiritDefinition spirit = PactSpiritDatabase.Default.Battle
            .First(d => d.AscensionRewards.Count >= 3 && d.GainNodes.Any(n => n.IsInnerNode) && d.GainNodes.Any(n => n.IsMiddleNode));
        state.PactSpiritLoadout.SetBattle(0, spirit);
        PactSpiritSlot spiritSlot = state.PactSpiritLoadout.BattleSlots[0];
        spiritSlot.Level = 1;

        PactContractNodeDefinition innerNode = spirit.GainNodes.First(n => n.IsInnerNode);
        PactContractNodeDefinition middleNode = spirit.GainNodes.First(n => n.IsMiddleNode);
        DestinyDefinition smallDestiny = DestinyDatabase.Default.All
            .First(d => d.SlotGroup == DestinySlotGroup.Small && !d.IsUndetermined);
        Assert.True(state.PactSpiritLoadout.InstallNodeDestiny(0, innerNode.Index, smallDestiny, out string? smallReason), smallReason);

        DestinyDefinition dualKismet = DestinyDatabase.Default.All.First(d => d.IsDualKismet);
        Assert.True(state.PactSpiritLoadout.InstallNodeDestiny(0, middleNode.Index, dualKismet, out string? dualReason), dualReason);

        // 棱镜：只选择并校准，不安装到天赋板
        PrismDefinition prismDef = PrismDatabase.Default.EtherealPrisms.First(d => !string.IsNullOrWhiteSpace(d.FullBaseEffectText));
        state.Prisms.Select(false, prismDef);
        PrismAffixDefinition? rareAffix = PrismDatabase.Default.RareAffixes.FirstOrDefault(a => a.IsCompatibleWith(PrismAffixSlot.Rare));
        Assert.NotNull(rareAffix);
        Assert.True(state.Prisms.SetAffix(false, PrismAffixSlot.Rare, rareAffix));

        // 技能：第 1 栏主技能、第 2 栏放一个非激发/非诅咒的其他主动技能并挂兼容辅助
        Skill mainSkill = SkillDatabase.Default.ActiveSkills.First(s => !s.HasTag("激发") && !s.HasTag("诅咒"));
        Skill otherSkill = SkillDatabase.Default.ActiveSkills.First(s =>
            s.Id != mainSkill.Id && !s.HasTag("激发") && !s.HasTag("诅咒"));
        state.Skills.SetSkill(false, 0, mainSkill.Id);
        state.Skills.SetSkill(false, 1, otherSkill.Id);
        foreach (Skill candidate in SkillDatabase.Default.SupportSkills)
        {
            try
            {
                state.Skills.SetSupport(false, 1, 0, candidate.Id);
                break;
            }
            catch (ArgumentException)
            {
                // 换下一个兼容该技能的辅助
            }
        }
        Assert.NotNull(state.Skills.GetSupport(false, 1, 0));
        state.SetSelectedCalculatorSkill(mainSkill.Id, 0);

        IReadOnlyList<XlsxSheet> sheets = EffectiveAffixExporter.BuildWorkbookSheets(state, out EffectiveAffixExportSummary summary, "测试模式");

        Assert.Equal(4, sheets.Count);
        XlsxSheet all = sheets[0];
        XlsxSheet selected = sheets[1];
        XlsxSheet defaults = sheets[2];

        Assert.Equal(13, all.Columns.Count);
        int statusCol = all.Columns.ToList().IndexOf("生效状态");
        Assert.Equal(2, statusCol);
        Assert.Contains("生效说明 / 不生效原因", all.Columns);

        Assert.Equal(summary.AllCount, all.Rows.Count);
        Assert.Equal(summary.AllCount, summary.SelectedCount + summary.DefaultCount);
        Assert.Equal(summary.AllCount, summary.EffectiveCount + summary.IneffectiveCount);
        Assert.True(summary.EffectiveCount > 0);
        Assert.True(summary.IneffectiveCount > 0);

        foreach (IReadOnlyList<string> row in all.Rows)
        {
            Assert.Equal(13, row.Count);
            Assert.True(row[statusCol] is "生效" or "不生效");
        }

        bool HasRow(Func<string[], bool> predicate) => all.Rows.Any(r => predicate(r.ToArray()));

        // 未点亮英雄特性不导出（已点亮的特性仍照常导出）
        Assert.False(HasRow(r => r[2] == "不生效" && r[4] == "特性"), "未点亮英雄特性不应出现在导出中");
        Assert.False(all.Rows.Any(r => r[5].Contains("未点亮/未选择")), "未点亮特性分组不应出现");
        // 已选天赋板中 0 点未加点节点与未选核心天赋不导出，但已加点节点正常导出
        Assert.False(HasRow(r => r[3] == "天赋" && r[8].StartsWith("0/", StringComparison.Ordinal)), "0 点未加点天赋节点不应出现在导出中");
        Assert.False(all.Rows.Any(r => r[12].Contains("未投入天赋点") || r[12].Contains("未选择该核心天赋")), "不应包含未加点天赋或未选核心天赋");
        Assert.True(HasRow(r => r[3] == "天赋" && r[9] == allocNode!.Name), "已加点天赋节点应正常导出");
        // 契灵：实际不存在「不生效」词条，被命运替换的原节点与非当前等级外环属性均不导出
        Assert.False(HasRow(r => r[2] == "不生效" && r[3] == "契灵"), "契灵不应导出不生效词条");
        Assert.False(all.Rows.Any(r => r[3] == "契灵" && (r[12].Contains("已被命运") || r[12].Contains("当前契灵等级为"))), "不应导出被命运替换的原节点或非当前等级外环属性");
        Assert.True(HasRow(r => r[2] == "生效" && r[3] == "契灵"), "当前契灵生效词条应正常导出");
        // 未激活双生命运
        Assert.True(HasRow(r => r[2] == "不生效" && r[3] == "宿命" && r[12].Contains("双生天命需安装 2 个")), "未激活双生命运应标为不生效");
        // 未安装棱镜：基础效果与校准词缀均不生效
        Assert.True(HasRow(r => r[2] == "不生效" && r[3] == "异度棱镜" && r[7] == "基础效果" && r[12].Contains("未安装")), "未安装棱镜基础效果应标为不生效");
        Assert.True(HasRow(r => r[2] == "不生效" && r[3] == "异度棱镜" && r[7] == "校准 2"), "未安装棱镜校准词缀应标为不生效");
        // 非当前主技能自身与其辅助：不生效；主技能自身：生效
        Assert.True(HasRow(r => r[2] == "不生效" && r[4] == "其他主动技能" && r[5].Contains(otherSkill.Name)), "其他主动技能应标为不生效");
        Assert.True(HasRow(r => r[2] == "不生效" && r[4] == "其他技能辅助" && r[5].Contains(otherSkill.Name) && r[12].Contains("辅助只作用于所属技能")), "其他技能的辅助应标为不生效");
        Assert.True(HasRow(r => r[2] == "生效" && r[4] == "主技能自身" && r[5].Contains(mainSkill.Name)), "主技能自身应标为生效");

        // 选择表与默认表中也都包含不生效行（可按生效状态筛选）
        Assert.Contains(selected.Rows, r => r[2] == "不生效");
        Assert.Contains(defaults.Rows, r => r[2] == "不生效");
        Assert.All(selected.Rows, r => Assert.Equal("选择词条", r[1]));
        Assert.All(defaults.Rows, r => Assert.Equal("默认词条", r[1]));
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
