using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace TorchlightBuild.Core.Export;

/// <summary>
/// 一张 Excel 工作表：<paramref name="Columns"/> 为表头，<paramref name="Rows"/> 为数据行（全部按文本写入，保留原始符号与小数格式）。
/// </summary>
public sealed record XlsxSheet(string Name, IReadOnlyList<string> Columns, IReadOnlyList<IReadOnlyList<string>> Rows);

/// <summary>
/// 零外部依赖的最小 OpenXML（.xlsx）写入器：使用内联字符串，不依赖共享字符串表或第三方 NuGet 包。
/// 自带表头样式、自动换行、冻结首行、筛选器与按内容估算的列宽，可被 Excel / WPS 直接打开。
/// </summary>
public static class SimpleXlsxWriter
{
    private const string MainNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string RelNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string PkgRelNs = "http://schemas.openxmlformats.org/package/2006/relationships";

    public static void Write(string filePath, IReadOnlyList<XlsxSheet> sheets)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        using var stream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None);
        Write(stream, sheets);
    }

    public static void Write(Stream stream, IReadOnlyList<XlsxSheet> sheets)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(sheets);
        if (sheets.Count == 0)
        {
            throw new ArgumentException("至少需要一个工作表。", nameof(sheets));
        }

        List<XlsxSheet> normalized = NormalizeSheets(sheets);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true, Encoding.UTF8);

        WriteText(archive, "[Content_Types].xml", BuildContentTypes(normalized.Count));
        WriteText(archive, "_rels/.rels", BuildRootRels());
        WriteText(archive, "docProps/core.xml", BuildCoreProps());
        WriteText(archive, "docProps/app.xml", BuildAppProps(normalized));
        WriteText(archive, "xl/workbook.xml", BuildWorkbook(normalized));
        WriteText(archive, "xl/_rels/workbook.xml.rels", BuildWorkbookRels(normalized.Count));
        WriteText(archive, "xl/styles.xml", BuildStyles());
        for (int i = 0; i < normalized.Count; i++)
        {
            WriteText(archive, $"xl/worksheets/sheet{i + 1}.xml", BuildWorksheet(normalized[i]));
        }
    }

    private static List<XlsxSheet> NormalizeSheets(IReadOnlyList<XlsxSheet> sheets)
    {
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<XlsxSheet>(sheets.Count);
        for (int i = 0; i < sheets.Count; i++)
        {
            string name = SanitizeSheetName(sheets[i].Name, i + 1);
            string candidate = name;
            int suffix = 2;
            while (!used.Add(candidate))
            {
                string tail = "_" + suffix++.ToString(CultureInfo.InvariantCulture);
                candidate = name.Length + tail.Length > 31 ? name[..(31 - tail.Length)] + tail : name + tail;
            }

            result.Add(sheets[i] with { Name = candidate });
        }

        return result;
    }

    private static string SanitizeSheetName(string raw, int fallbackIndex)
    {
        const string invalidChars = "\\/?*[]:";
        string cleaned = new string((raw ?? string.Empty)
            .Where(c => c >= 32 && !invalidChars.Contains(c))
            .ToArray())
            .Trim()
            .Trim('\'');
        if (cleaned.Length == 0)
        {
            cleaned = "Sheet" + fallbackIndex.ToString(CultureInfo.InvariantCulture);
        }

        return cleaned.Length > 31 ? cleaned[..31] : cleaned;
    }

    private static void WriteText(ZipArchive archive, string entryName, string content)
    {
        ZipArchiveEntry entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
        using Stream es = entry.Open();
        using var writer = new StreamWriter(es, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        writer.Write(content);
    }

    private static string BuildContentTypes(int sheetCount)
    {
        var sb = new StringBuilder();
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>")
          .Append("<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">")
          .Append("<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>")
          .Append("<Default Extension=\"xml\" ContentType=\"application/xml\"/>")
          .Append("<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>")
          .Append("<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>")
          .Append("<Override PartName=\"/docProps/core.xml\" ContentType=\"application/vnd.openxmlformats-package.core-properties+xml\"/>")
          .Append("<Override PartName=\"/docProps/app.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.extended-properties+xml\"/>");
        for (int i = 1; i <= sheetCount; i++)
        {
            sb.Append("<Override PartName=\"/xl/worksheets/sheet").Append(i.ToString(CultureInfo.InvariantCulture))
              .Append(".xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>");
        }

        return sb.Append("</Types>").ToString();
    }

    private static string BuildRootRels()
        => $"<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
           + $"<Relationships xmlns=\"{PkgRelNs}\">"
           + $"<Relationship Id=\"rId1\" Type=\"{RelNs}/officeDocument\" Target=\"xl/workbook.xml\"/>"
           + "<Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/package/2006/relationships/metadata/core-properties\" Target=\"docProps/core.xml\"/>"
           + "<Relationship Id=\"rId3\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/extended-properties\" Target=\"docProps/app.xml\"/>"
           + "</Relationships>";

    private static string BuildCoreProps()
    {
        string now = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
        return "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
            + "<cp:coreProperties xmlns:cp=\"http://schemas.openxmlformats.org/package/2006/metadata/core-properties\""
            + " xmlns:dc=\"http://purl.org/dc/elements/1.1/\" xmlns:dcterms=\"http://purl.org/dc/terms/\""
            + " xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\">"
            + "<dc:title>生效词条导出</dc:title>"
            + "<dc:creator>TorchlightBuild</dc:creator>"
            + $"<dcterms:created xsi:type=\"dcterms:W3CDTF\">{now}</dcterms:created>"
            + $"<dcterms:modified xsi:type=\"dcterms:W3CDTF\">{now}</dcterms:modified>"
            + "</cp:coreProperties>";
    }

    private static string BuildAppProps(IReadOnlyList<XlsxSheet> sheets)
    {
        var titles = new StringBuilder();
        foreach (XlsxSheet sheet in sheets)
        {
            titles.Append("<vt:lpstr>").Append(Escape(sheet.Name)).Append("</vt:lpstr>");
        }

        return "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
            + "<Properties xmlns=\"http://schemas.openxmlformats.org/officeDocument/2006/extended-properties\""
            + " xmlns:vt=\"http://schemas.openxmlformats.org/officeDocument/2006/docPropsVTypes\">"
            + "<Application>TorchlightBuild</Application>"
            + "<TitlesOfParts><vt:vector size=\"" + sheets.Count.ToString(CultureInfo.InvariantCulture)
            + "\" baseType=\"lpstr\">" + titles + "</vt:vector></TitlesOfParts>"
            + "</Properties>";
    }

    private static string BuildWorkbook(IReadOnlyList<XlsxSheet> sheets)
    {
        var sb = new StringBuilder();
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>")
          .Append("<workbook xmlns=\"").Append(MainNs).Append("\" xmlns:r=\"").Append(RelNs).Append("\">")
          .Append("<sheets>");
        for (int i = 0; i < sheets.Count; i++)
        {
            sb.Append("<sheet name=\"").Append(Escape(sheets[i].Name)).Append("\" sheetId=\"")
              .Append((i + 1).ToString(CultureInfo.InvariantCulture)).Append("\" r:id=\"rId")
              .Append((i + 1).ToString(CultureInfo.InvariantCulture)).Append("\"/>");
        }

        return sb.Append("</sheets></workbook>").ToString();
    }

    private static string BuildWorkbookRels(int sheetCount)
    {
        var sb = new StringBuilder();
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>")
          .Append("<Relationships xmlns=\"").Append(PkgRelNs).Append("\">");
        for (int i = 1; i <= sheetCount; i++)
        {
            sb.Append("<Relationship Id=\"rId").Append(i.ToString(CultureInfo.InvariantCulture))
              .Append("\" Type=\"").Append(RelNs).Append("/worksheet\" Target=\"worksheets/sheet")
              .Append(i.ToString(CultureInfo.InvariantCulture)).Append(".xml\"/>");
        }

        sb.Append("<Relationship Id=\"rId").Append((sheetCount + 1).ToString(CultureInfo.InvariantCulture))
          .Append("\" Type=\"").Append(RelNs).Append("/styles\" Target=\"styles.xml\"/>");
        return sb.Append("</Relationships>").ToString();
    }

    private static string BuildStyles()
    {
        // cellXfs: 0 默认 / 1 表头（粗体 + 浅蓝底 + 居中换行 + 细边框） / 2 正文（顶端对齐 + 自动换行 + 细边框）
        return "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
            + $"<styleSheet xmlns=\"{MainNs}\">"
            + "<fonts count=\"2\">"
            + "<font><sz val=\"11\"/><name val=\"Calibri\"/></font>"
            + "<font><b/><sz val=\"11\"/><color rgb=\"FF1F2A44\"/><name val=\"Calibri\"/></font>"
            + "</fonts>"
            + "<fills count=\"3\">"
            + "<fill><patternFill patternType=\"none\"/></fill>"
            + "<fill><patternFill patternType=\"gray125\"/></fill>"
            + "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFD9E2F3\"/><bgColor indexed=\"64\"/></patternFill></fill>"
            + "</fills>"
            + "<borders count=\"2\">"
            + "<border><left/><right/><top/><bottom/><diagonal/></border>"
            + "<border><left style=\"thin\"><color rgb=\"FFD0D7DE\"/></left><right style=\"thin\"><color rgb=\"FFD0D7DE\"/></right>"
            + "<top style=\"thin\"><color rgb=\"FFD0D7DE\"/></top><bottom style=\"thin\"><color rgb=\"FFD0D7DE\"/></bottom><diagonal/></border>"
            + "</borders>"
            + "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>"
            + "<cellXfs count=\"3\">"
            + "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>"
            + "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"2\" borderId=\"1\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\" applyAlignment=\"1\">"
            + "<alignment horizontal=\"center\" vertical=\"center\" wrapText=\"1\"/></xf>"
            + "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"1\" xfId=\"0\" applyBorder=\"1\" applyAlignment=\"1\">"
            + "<alignment vertical=\"top\" wrapText=\"1\"/></xf>"
            + "</cellXfs>"
            + "<cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles>"
            + "</styleSheet>";
    }

    private static string BuildWorksheet(XlsxSheet sheet)
    {
        int colCount = Math.Max(1, sheet.Columns.Count);
        var widths = new double[colCount];
        for (int c = 0; c < colCount; c++)
        {
            string header = c < sheet.Columns.Count ? sheet.Columns[c] : string.Empty;
            double best = DisplayWidth(header) + 4;
            int scanLimit = Math.Min(sheet.Rows.Count, 300);
            for (int r = 0; r < scanLimit; r++)
            {
                if (c >= sheet.Rows[r].Count)
                {
                    continue;
                }

                string text = sheet.Rows[r][c] ?? string.Empty;
                foreach (string line in text.Split('\n'))
                {
                    best = Math.Max(best, DisplayWidth(line) + 3);
                }
            }

            widths[c] = Math.Clamp(Math.Ceiling(best), 9, 65);
        }

        var sb = new StringBuilder();
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>")
          .Append("<worksheet xmlns=\"").Append(MainNs).Append("\">")
          .Append("<sheetViews><sheetView workbookViewId=\"0\">")
          .Append("<pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" state=\"frozen\"/>")
          .Append("<selection pane=\"bottomLeft\" activeCell=\"A2\" sqref=\"A2\"/>")
          .Append("</sheetView></sheetViews>")
          .Append("<sheetFormatPr defaultRowHeight=\"18\"/>")
          .Append("<cols>");
        for (int c = 0; c < colCount; c++)
        {
            sb.Append("<col min=\"").Append((c + 1).ToString(CultureInfo.InvariantCulture))
              .Append("\" max=\"").Append((c + 1).ToString(CultureInfo.InvariantCulture))
              .Append("\" width=\"").Append(widths[c].ToString("0.#", CultureInfo.InvariantCulture))
              .Append("\" customWidth=\"1\"/>");
        }

        sb.Append("</cols><sheetData>");
        sb.Append("<row r=\"1\" ht=\"24\" customHeight=\"1\">");
        for (int c = 0; c < sheet.Columns.Count; c++)
        {
            AppendInlineCell(sb, c, 1, sheet.Columns[c], style: 1);
        }

        sb.Append("</row>");
        for (int r = 0; r < sheet.Rows.Count; r++)
        {
            int rowNum = r + 2;
            IReadOnlyList<string> row = sheet.Rows[r];
            sb.Append("<row r=\"").Append(rowNum.ToString(CultureInfo.InvariantCulture)).Append("\">");
            for (int c = 0; c < Math.Min(colCount, row.Count); c++)
            {
                AppendInlineCell(sb, c, rowNum, row[c], style: 2);
            }

            sb.Append("</row>");
        }

        sb.Append("</sheetData>");
        string lastCol = ColumnLetter(colCount - 1);
        int lastRow = Math.Max(1, sheet.Rows.Count + 1);
        sb.Append("<autoFilter ref=\"A1:").Append(lastCol).Append(lastRow.ToString(CultureInfo.InvariantCulture)).Append("\"/>");
        sb.Append("<pageMargins left=\"0.7\" right=\"0.7\" top=\"0.75\" bottom=\"0.75\" header=\"0.3\" footer=\"0.3\"/>");
        return sb.Append("</worksheet>").ToString();
    }

    private static void AppendInlineCell(StringBuilder sb, int colIndex, int rowNumber, string? text, int style)
    {
        string value = SanitizeText(text);
        sb.Append("<c r=\"").Append(ColumnLetter(colIndex)).Append(rowNumber.ToString(CultureInfo.InvariantCulture))
          .Append("\" t=\"inlineStr\" s=\"").Append(style.ToString(CultureInfo.InvariantCulture)).Append("\">")
          .Append("<is><t xml:space=\"preserve\">").Append(Escape(value)).Append("</t></is></c>");
    }

    private static string SanitizeText(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        if (text.Length > 32000)
        {
            text = text[..32000];
        }

        var sb = new StringBuilder(text.Length);
        foreach (char ch in text)
        {
            if (ch == '\t' || ch == '\n' || ch == '\r' || ch >= 32)
            {
                sb.Append(ch);
            }
        }

        return sb.ToString();
    }

    private static double DisplayWidth(string text)
    {
        double width = 0;
        foreach (char ch in text)
        {
            width += ch >= 0x2E80 ? 2 : 1;
        }

        return width;
    }

    private static string ColumnLetter(int zeroBasedIndex)
    {
        int n = zeroBasedIndex + 1;
        Span<char> buffer = stackalloc char[8];
        int pos = buffer.Length;
        while (n > 0)
        {
            n--;
            buffer[--pos] = (char)('A' + (n % 26));
            n /= 26;
        }

        return new string(buffer[pos..]);
    }

    private static string Escape(string? text)
        => (text ?? string.Empty)
            .Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal)
            .Replace("\"", "&quot;", StringComparison.Ordinal);
}
