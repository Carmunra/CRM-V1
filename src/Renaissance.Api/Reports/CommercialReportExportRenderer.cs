using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;
using System.Text.Json;
using Renaissance.Api.Company;

namespace Renaissance.Api.Reports;

public static class CommercialReportExportRenderer
{
    private sealed record PdfLine(string Text, int Size = 10, bool Bold = false, bool Muted = false, int Indent = 0, int SpaceBefore = 0);

    public static byte[] RenderPdf(CommercialReport report, string? brandName = null)
    {
        var brand = string.IsNullOrWhiteSpace(brandName) ? BrandResolver.DefaultBrandName : brandName.Trim();
        var pdfLines = BuildPdfLines(report);

        // Paginate dynamically with A4 (595 x 842), top margin 785, bottom margin 64
        var pages = new List<List<(PdfLine Line, int Y)>>();
        var currentPage = new List<(PdfLine, int)>();
        var y = 785;
        foreach (var line in pdfLines)
        {
            var step = line.Size + 5 + line.SpaceBefore;
            if (y - step < 68 && currentPage.Count > 0)
            {
                pages.Add(currentPage);
                currentPage = [];
                y = 785;
            }
            y -= line.SpaceBefore;
            currentPage.Add((line, y));
            y -= (line.Size + 5);
        }
        if (currentPage.Count == 0) currentPage.Add((new PdfLine("(Empty report)"), 785));
        pages.Add(currentPage);

        var objects = new List<string>
        {
            "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n"
        };

        var pageObjectIds = new List<int>();
        var nextObjId = 5; // 1:Catalog, 2:Pages, 3:Helvetica, 4:Helvetica-Bold
        var pageObjects = new List<string>();
        var footerTitle = report.Kind == "Daily" ? "Daily Prospect Contact Report" : report.Title;
        var footerDate = report.ReportDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

        for (var pIdx = 0; pIdx < pages.Count; pIdx++)
        {
            var pageId = nextObjId++;
            var contentId = nextObjId++;
            pageObjectIds.Add(pageId);

            var stream = new StringBuilder();
            foreach (var (line, lineY) in pages[pIdx])
            {
                if (string.IsNullOrEmpty(line.Text)) continue;
                var font = line.Bold ? "/F2" : "/F1";
                var color = line.Muted ? "0.42 0.45 0.48 rg" : (line.Bold && line.Size >= 14 ? "0.10 0.16 0.24 rg" : "0.12 0.14 0.16 rg");
                var x = 52 + line.Indent;
                var safe = EscapePdfText(ToAsciiSafe(line.Text));
                stream.AppendLine($"BT {color} {font} {line.Size} Tf {x} {lineY} Td ({safe}) Tj ET");
            }

            // Footer separator line + dynamic brand footer
            stream.AppendLine("0.85 0.87 0.89 RG 0.6 w 52 46 m 543 46 l S");
            var leftFooter = EscapePdfText(ToAsciiSafe($"{brand} | {footerTitle} | {footerDate}"));
            var rightFooter = EscapePdfText($"Page {pIdx + 1}");
            stream.AppendLine($"BT 0.45 0.48 0.52 rg /F1 8 Tf 52 34 Td ({leftFooter}) Tj ET");
            stream.AppendLine($"BT 0.45 0.48 0.52 rg /F1 8 Tf 508 34 Td ({rightFooter}) Tj ET");

            var streamBytes = Encoding.ASCII.GetBytes(stream.ToString());
            pageObjects.Add($"{pageId} 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents {contentId} 0 R >>\nendobj\n");
            pageObjects.Add($"{contentId} 0 obj\n<< /Length {streamBytes.Length} >>\nstream\n{stream}endstream\nendobj\n");
        }

        var kids = string.Join(" ", pageObjectIds.Select(id => $"{id} 0 R"));
        objects.Add($"2 0 obj\n<< /Type /Pages /Kids [ {kids} ] /Count {pageObjectIds.Count} >>\nendobj\n");
        objects.Add("3 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>\nendobj\n");
        objects.Add("4 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold >>\nendobj\n");
        objects.AddRange(pageObjects);

        using var ms = new MemoryStream();
        void WriteAscii(string s)
        {
            var b = Encoding.ASCII.GetBytes(s);
            ms.Write(b, 0, b.Length);
        }

        WriteAscii("%PDF-1.4\n");
        var offsets = new List<long> { 0 };
        foreach (var obj in objects)
        {
            offsets.Add(ms.Position);
            WriteAscii(obj);
        }

        var xrefOffset = ms.Position;
        WriteAscii($"xref\n0 {offsets.Count}\n");
        WriteAscii("0000000000 65535 f \n");
        for (var i = 1; i < offsets.Count; i++)
        {
            WriteAscii(offsets[i].ToString("D10", CultureInfo.InvariantCulture) + " 00000 n \n");
        }

        WriteAscii($"trailer\n<< /Size {offsets.Count} /Root 1 0 R >>\nstartxref\n{xrefOffset}\n%%EOF\n");
        return ms.ToArray();
    }

    private static List<PdfLine> BuildPdfLines(CommercialReport report)
    {
        var lines = new List<PdfLine>();
        var headingTitle = report.Kind == "Daily" ? "Daily Prospect Contact Report" : report.Title;
        lines.Add(new PdfLine(headingTitle, Size: 18, Bold: true));
        lines.Add(new PdfLine($"Date: {report.ReportDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}", Size: 9, Muted: true, SpaceBefore: 6));
        lines.Add(new PdfLine($"Prepared by: {(string.IsNullOrWhiteSpace(report.PreparedBy) ? "-" : report.PreparedBy)}", Size: 9, Muted: true, SpaceBefore: 2));
        lines.Add(new PdfLine($"Department: {(string.IsNullOrWhiteSpace(report.Department) ? "Business Development / Sales" : report.Department)}", Size: 9, Muted: true, SpaceBefore: 2));

        if (TryParseJson(report.Content, out var doc))
        {
            using (doc)
            {
                var root = doc.RootElement;

                // 1. General Activities Completed & Scheduled Meetings FIRST (exact match to Image 5)
                var genAct = GetStr(root, "generalActivities");
                if (string.IsNullOrWhiteSpace(genAct)) genAct = GetStr(root, "activitiesAndMeetings");
                if (report.Kind == "Daily" || !string.IsNullOrWhiteSpace(genAct))
                {
                    lines.Add(new PdfLine("General Activities Completed", Size: 12, Bold: true, SpaceBefore: 10));
                    foreach (var raw in SplitNonEmptyLines(genAct))
                    {
                        var first = true;
                        foreach (var w in WrapLines(raw, 82))
                        {
                            lines.Add(new PdfLine(first ? $"* {w}" : w, Size: 9, Indent: first ? 10 : 18, SpaceBefore: first ? 3 : 0));
                            first = false;
                        }
                    }
                }

                var meetings = GetStr(root, "scheduledMeetings");
                if (report.Kind == "Daily" || !string.IsNullOrWhiteSpace(meetings))
                {
                    lines.Add(new PdfLine("Scheduled Meetings", Size: 12, Bold: true, SpaceBefore: 10));
                    foreach (var raw in SplitNonEmptyLines(meetings))
                    {
                        var first = true;
                        foreach (var w in WrapLines(raw, 82))
                        {
                            lines.Add(new PdfLine(first ? $"* {w}" : w, Size: 9, Indent: first ? 10 : 18, SpaceBefore: first ? 3 : 0));
                            first = false;
                        }
                    }
                }

                // 2. Country sections (exact match to Image 5: Country -> Company - Category - @social -> Their products -> Body -> Next: labelText)
                if (root.TryGetProperty("sections", out var secs) && secs.ValueKind == JsonValueKind.Array)
                {
                    foreach (var sec in secs.EnumerateArray())
                    {
                        var country = GetStr(sec, "country");
                        if (!string.IsNullOrWhiteSpace(country))
                            lines.Add(new PdfLine(country, Size: 13, Bold: true, SpaceBefore: 12));

                        if (sec.TryGetProperty("entries", out var entries) && entries.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var entry in entries.EnumerateArray())
                            {
                                var company = GetStr(entry, "company");
                                var category = GetStr(entry, "category");
                                var social = GetStr(entry, "social");
                                var theirProducts = GetStr(entry, "theirProducts");
                                var label = GetStr(entry, "label");
                                var labelText = GetStr(entry, "labelText");
                                var body = GetStr(entry, "body");
                                var situation = GetStr(entry, "situation");
                                var plan = GetStr(entry, "plan");
                                var text = !string.IsNullOrWhiteSpace(body)
                                    ? body
                                    : string.Join("\n", new[] { situation, plan }.Where(s => !string.IsNullOrWhiteSpace(s)));

                                var headerParts = new[] { company, category, social }.Where(x => !string.IsNullOrWhiteSpace(x));
                                var header = string.Join(" - ", headerParts);
                                if (!string.IsNullOrWhiteSpace(header))
                                    lines.Add(new PdfLine(header, Size: 10, Bold: true, SpaceBefore: 8));

                                if (!string.IsNullOrWhiteSpace(theirProducts))
                                {
                                    foreach (var wrapped in WrapLines($"Their products: {theirProducts}", 90))
                                        lines.Add(new PdfLine(wrapped, Size: 8, Muted: true, SpaceBefore: 2));
                                }

                                if (!string.IsNullOrWhiteSpace(text))
                                {
                                    foreach (var wrapped in WrapLines(text, 88))
                                        lines.Add(new PdfLine(wrapped, Size: 9, SpaceBefore: 2));
                                }

                                if (!string.IsNullOrWhiteSpace(labelText))
                                {
                                    var prefix = string.IsNullOrWhiteSpace(label) ? "Next:" : (label.EndsWith(':') ? label : $"{label}:");
                                    foreach (var wrapped in WrapLines($"{prefix} {labelText}", 88))
                                        lines.Add(new PdfLine(wrapped, Size: 9, SpaceBefore: 3));
                                }
                            }
                        }
                    }
                }

                // 3. Tasks
                if (root.TryGetProperty("tasks", out var tasks) && tasks.ValueKind == JsonValueKind.Array && tasks.GetArrayLength() > 0)
                {
                    lines.Add(new PdfLine("Tasks", Size: 12, Bold: true, SpaceBefore: 10));
                    foreach (var t in tasks.EnumerateArray())
                    {
                        var lineText = $"* {GetStr(t, "due")} - {GetStr(t, "company")} ({GetStr(t, "country")}): {GetStr(t, "action")}";
                        foreach (var wrapped in WrapLines(lineText, 84))
                            lines.Add(new PdfLine(wrapped, Size: 9, Indent: 10, SpaceBefore: 2));
                    }
                }

                // 4. Visit rows
                if (root.TryGetProperty("rows", out var rows) && rows.ValueKind == JsonValueKind.Array && rows.GetArrayLength() > 0)
                {
                    var visitCountry = GetStr(root, "country");
                    if (!string.IsNullOrWhiteSpace(visitCountry))
                        lines.Add(new PdfLine($"{visitCountry} Shortlist", Size: 12, Bold: true, SpaceBefore: 10));
                    foreach (var r in rows.EnumerateArray())
                    {
                        lines.Add(new PdfLine($"* {GetStr(r, "company")} ({GetStr(r, "category")}) - {GetStr(r, "phone")}", Size: 10, Bold: true, Indent: 8, SpaceBefore: 5));
                        var last = GetStr(r, "lastContact");
                        var obs = GetStr(r, "observations");
                        if (!string.IsNullOrWhiteSpace(last))
                            foreach (var w in WrapLines($"Last contact: {last}", 82)) lines.Add(new PdfLine(w, Size: 9, Indent: 18));
                        if (!string.IsNullOrWhiteSpace(obs))
                            foreach (var w in WrapLines($"Observations: {obs}", 82)) lines.Add(new PdfLine(w, Size: 9, Indent: 18));
                    }
                }

                // 5. Closing sections (Improvement Points & Assistance Needed)
                var imp = GetStr(root, "improvementPoints");
                if (!string.IsNullOrWhiteSpace(imp))
                {
                    lines.Add(new PdfLine("Improvement Points", Size: 12, Bold: true, SpaceBefore: 10));
                    foreach (var raw in SplitNonEmptyLines(imp))
                        foreach (var w in WrapLines(raw, 82)) lines.Add(new PdfLine(w, Size: 9, Indent: 10, SpaceBefore: 2));
                }

                var assist = GetStr(root, "assistanceNeeded");
                if (!string.IsNullOrWhiteSpace(assist))
                {
                    lines.Add(new PdfLine("Assistance Needed", Size: 12, Bold: true, SpaceBefore: 10));
                    foreach (var raw in SplitNonEmptyLines(assist))
                        foreach (var w in WrapLines(raw, 82)) lines.Add(new PdfLine(w, Size: 9, Indent: 10, SpaceBefore: 2));
                }

                return lines;
            }
        }

        // Plain-text fallback
        foreach (var rawLine in report.Content.Replace("\r\n", "\n").Split('\n'))
        {
            var isHeading = rawLine.StartsWith('#');
            foreach (var wrapped in WrapLines(rawLine.TrimStart('#', ' '), 84))
                lines.Add(new PdfLine(wrapped, Size: isHeading ? 12 : 10, Bold: isHeading, SpaceBefore: isHeading ? 8 : 0));
        }

        return lines;
    }

    public static byte[] RenderDocx(CommercialReport report)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteEntry(zip, "[Content_Types].xml", """
<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
  <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
  <Default Extension="xml" ContentType="application/xml"/>
  <Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/>
</Types>
""");
            WriteEntry(zip, "_rels/.rels", """
<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
  <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="word/document.xml"/>
</Relationships>
""");

            var body = new StringBuilder();
            AppendParagraph(body, report.Title, bold: true, fontSizeHalfPt: 32);
            AppendParagraph(body, string.IsNullOrWhiteSpace(report.PreparedBy) ? "—" : $"{report.PreparedBy} · {report.Department ?? "Business Development / Sales"}", bold: false, fontSizeHalfPt: 20);

            if (TryParseJson(report.Content, out var doc))
            {
                using (doc)
                {
                    var root = doc.RootElement;
                    if (report.Kind == "Weekly" && root.TryGetProperty("sections", out var secs) && secs.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var sec in secs.EnumerateArray())
                        {
                            var country = GetStr(sec, "country").ToUpperInvariant();
                            AppendWeeklyCountryTable(body, country, sec);
                            AppendParagraph(body, string.Empty, bold: false);
                        }
                    }
                    else
                    {
                        foreach (var line in BuildPdfLines(report).Skip(1))
                        {
                            AppendParagraph(body, line.Text, bold: line.Bold, fontSizeHalfPt: line.Size * 2);
                        }
                    }
                }
            }
            else
            {
                foreach (var line in report.Content.Replace("\r\n", "\n").Split('\n'))
                {
                    var isHeading = line.StartsWith('#');
                    AppendParagraph(body, line.TrimStart('#', ' '), bold: isHeading);
                }
            }

            // Landscape orientation for Weekly 5-column tables so columns match Word layout cleanly
            var sectPr = report.Kind == "Weekly"
                ? "<w:sectPr><w:pgSz w:w=\"16838\" w:h=\"11906\" w:orient=\"landscape\"/><w:pgMar w:top=\"720\" w:right=\"720\" w:bottom=\"720\" w:left=\"720\"/></w:sectPr>"
                : "<w:sectPr/>";

            var docXml = $"""
<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
  <w:body>
    {body}
    {sectPr}
  </w:body>
</w:document>
""";
            WriteEntry(zip, "word/document.xml", docXml);
        }

        return ms.ToArray();
    }

    private static void AppendWeeklyCountryTable(StringBuilder sb, string country, JsonElement sec)
    {
        sb.Append("""
<w:tbl>
  <w:tblPr>
    <w:tblW w:w="15398" w:type="dxa"/>
    <w:tblBorders>
      <w:top w:val="single" w:sz="4" w:space="0" w:color="CCCCCC"/>
      <w:left w:val="single" w:sz="4" w:space="0" w:color="CCCCCC"/>
      <w:bottom w:val="single" w:sz="4" w:space="0" w:color="CCCCCC"/>
      <w:right w:val="single" w:sz="4" w:space="0" w:color="CCCCCC"/>
      <w:insideH w:val="single" w:sz="4" w:space="0" w:color="DDDDDD"/>
      <w:insideV w:val="single" w:sz="4" w:space="0" w:color="DDDDDD"/>
    </w:tblBorders>
  </w:tblPr>
  <w:tblGrid>
    <w:gridCol w:w="2100"/>
    <w:gridCol w:w="4100"/>
    <w:gridCol w:w="3800"/>
    <w:gridCol w:w="3200"/>
    <w:gridCol w:w="2198"/>
  </w:tblGrid>
""");

        // Country banner row (colspan 5, dark green #1A432B, white bold)
        sb.Append("<w:tr><w:tc><w:tcPr><w:gridSpan w:val=\"5\"/><w:shd w:val=\"clear\" w:color=\"auto\" w:fill=\"1A432B\"/></w:tcPr>");
        AppendParagraph(sb, country, bold: true, fontSizeHalfPt: 22, colorHex: "FFFFFF");
        sb.Append("</w:tc></w:tr>");

        // Column headers row
        sb.Append("<w:tr>");
        foreach (var header in new[] { "Company Name", "ITEM", "Situation", "Plan", "Etc" })
        {
            sb.Append("<w:tc><w:tcPr><w:shd w:val=\"clear\" w:color=\"auto\" w:fill=\"EEF1EE\"/></w:tcPr>");
            AppendParagraph(sb, header, bold: true, fontSizeHalfPt: 18);
            sb.Append("</w:tc>");
        }
        sb.Append("</w:tr>");

        if (sec.TryGetProperty("entries", out var entries) && entries.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in entries.EnumerateArray())
            {
                var company = GetStr(entry, "company");
                var category = GetStr(entry, "category");
                var col1 = string.IsNullOrWhiteSpace(category) ? company : $"{company}\n({category})";

                var col2 = GetStr(entry, "item");
                if (string.IsNullOrWhiteSpace(col2))
                {
                    var parts = new[] { GetStr(entry, "ourOffer"), GetStr(entry, "contact") }.Where(x => !string.IsNullOrWhiteSpace(x));
                    col2 = string.Join("\n\n", parts);
                }
                var col3 = GetStr(entry, "situation");
                if (string.IsNullOrWhiteSpace(col3)) col3 = GetStr(entry, "body");
                var col4 = GetStr(entry, "plan");
                var col5 = GetStr(entry, "etc");

                sb.Append("<w:tr>");
                foreach (var cellText in new[] { col1, col2, col3, col4, col5 })
                {
                    sb.Append("<w:tc>");
                    AppendMultilineParagraphs(sb, cellText, fontSizeHalfPt: 17);
                    sb.Append("</w:tc>");
                }
                sb.Append("</w:tr>");
            }
        }

        sb.Append("</w:tbl>");
    }

    private static void AppendMultilineParagraphs(StringBuilder sb, string text, int fontSizeHalfPt = 18)
    {
        var lines = (text ?? string.Empty).Replace("\r\n", "\n").Split('\n');
        if (lines.Length == 0)
        {
            AppendParagraph(sb, string.Empty, bold: false, fontSizeHalfPt: fontSizeHalfPt);
            return;
        }
        foreach (var line in lines)
        {
            AppendParagraph(sb, line, bold: false, fontSizeHalfPt: fontSizeHalfPt);
        }
    }

    private static void WriteEntry(ZipArchive zip, string path, string content)
    {
        var entry = zip.CreateEntry(path, CompressionLevel.Optimal);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        writer.Write(content);
    }

    private static void AppendParagraph(StringBuilder sb, string text, bool bold, int fontSizeHalfPt = 20, string? colorHex = null)
    {
        var escaped = SecurityElement.Escape(text) ?? string.Empty;
        var props = new StringBuilder();
        if (bold) props.Append("<w:b/>");
        props.Append($"<w:sz w:val=\"{fontSizeHalfPt}\"/>");
        if (!string.IsNullOrWhiteSpace(colorHex)) props.Append($"<w:color w:val=\"{colorHex}\"/>");
        sb.Append($"<w:p><w:r><w:rPr>{props}</w:rPr><w:t xml:space=\"preserve\">{escaped}</w:t></w:r></w:p>");
    }

    private static bool TryParseJson(string content, out JsonDocument doc)
    {
        doc = null!;
        if (string.IsNullOrWhiteSpace(content) || !content.TrimStart().StartsWith('{')) return false;
        try
        {
            doc = JsonDocument.Parse(content);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string GetStr(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? string.Empty : string.Empty;

    private static IEnumerable<string> SplitNonEmptyLines(string text) =>
        (text ?? string.Empty).Replace("\r\n", "\n").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0);

    private static IEnumerable<string> WrapLines(string text, int maxWidth)
    {
        foreach (var para in (text ?? string.Empty).Replace("\r\n", "\n").Split('\n'))
        {
            if (string.IsNullOrEmpty(para))
            {
                yield return string.Empty;
                continue;
            }
            var current = para;
            while (current.Length > maxWidth)
            {
                var split = current.LastIndexOf(' ', maxWidth);
                if (split <= 0) split = maxWidth;
                yield return current[..split].TrimEnd();
                current = current[split..].TrimStart();
            }
            if (current.Length > 0) yield return current;
        }
    }

    private static string ToAsciiSafe(string value)
    {
        var normalized = value.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);
        foreach (var ch in normalized)
        {
            var cat = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (cat == UnicodeCategory.NonSpacingMark) continue;
            if (ch >= 32 && ch <= 126) sb.Append(ch);
            else if (ch is '–' or '—') sb.Append('-');
            else if (ch is '·' or '•') sb.Append('*');
            else sb.Append(' ');
        }
        return sb.ToString();
    }

    private static string EscapePdfText(string text) =>
        text.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");
}
