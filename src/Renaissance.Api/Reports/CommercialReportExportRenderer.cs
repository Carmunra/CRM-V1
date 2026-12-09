using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;

namespace Renaissance.Api.Reports;

public static class CommercialReportExportRenderer
{
    public static byte[] RenderPdf(CommercialReport report)
    {
        var lines = new List<string>
        {
            $"RENAISSANCE BIO CRM - {report.Kind.ToUpperInvariant()} REPORT",
            report.Title,
            $"Data: {report.ReportDate:yyyy-MM-dd}" + (report.PeriodEnd.HasValue ? $" ate {report.PeriodEnd.Value:yyyy-MM-dd}" : string.Empty),
            $"Responsavel: {report.PreparedBy ?? "Equipe Comercial"}" + (string.IsNullOrWhiteSpace(report.Department) ? string.Empty : $" ({report.Department})"),
            "------------------------------------------------------------------------"
        };

        foreach (var rawLine in report.Content.Replace("\r\n", "\n").Split('\n'))
        {
            foreach (var wrapped in WrapLine(rawLine, 84))
            {
                lines.Add(wrapped);
            }
        }

        // Paginate ~48 lines per page
        const int linesPerPage = 48;
        var pages = new List<List<string>>();
        for (var i = 0; i < lines.Count; i += linesPerPage)
        {
            pages.Add(lines.Skip(i).Take(linesPerPage).ToList());
        }
        if (pages.Count == 0) pages.Add(["(Relatorio vazio)"]);

        var objects = new List<string>();
        // 1: Catalog, 2: Pages, 3: Font
        objects.Add("1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");
        var pageObjectIds = new List<int>();
        var nextObjId = 4;
        var pageObjects = new List<string>();

        foreach (var pageLines in pages)
        {
            var pageId = nextObjId++;
            var contentId = nextObjId++;
            pageObjectIds.Add(pageId);

            var stream = new StringBuilder();
            stream.AppendLine("BT");
            stream.AppendLine("/F1 10 Tf");
            stream.AppendLine("48 770 Td");
            stream.AppendLine("14 TL");
            var first = true;
            foreach (var line in pageLines)
            {
                var safe = EscapePdfText(ToAsciiSafe(line));
                if (first)
                {
                    stream.AppendLine($"({safe}) Tj");
                    first = false;
                }
                else
                {
                    stream.AppendLine($"T* ({safe}) Tj");
                }
            }
            stream.AppendLine("ET");
            var streamBytes = Encoding.ASCII.GetBytes(stream.ToString());

            pageObjects.Add($"{pageId} 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 3 0 R >> >> /Contents {contentId} 0 R >>\nendobj\n");
            pageObjects.Add($"{contentId} 0 obj\n<< /Length {streamBytes.Length} >>\nstream\n{stream}endstream\nendobj\n");
        }

        var kids = string.Join(" ", pageObjectIds.Select(id => $"{id} 0 R"));
        objects.Add($"2 0 obj\n<< /Type /Pages /Kids [ {kids} ] /Count {pageObjectIds.Count} >>\nendobj\n");
        objects.Add("3 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>\nendobj\n");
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
            AppendParagraph(body, report.Title, bold: true);
            var meta = $"Tipo: {report.Kind} | Data: {report.ReportDate:yyyy-MM-dd}" +
                       (report.PeriodEnd.HasValue ? $" a {report.PeriodEnd.Value:yyyy-MM-dd}" : string.Empty) +
                       $" | Responsável: {report.PreparedBy ?? "Equipe Comercial"}";
            AppendParagraph(body, meta, bold: false);
            AppendParagraph(body, string.Empty, bold: false);

            foreach (var line in report.Content.Replace("\r\n", "\n").Split('\n'))
            {
                var isHeading = line.StartsWith("#", StringComparison.Ordinal);
                AppendParagraph(body, line.TrimStart('#', ' '), bold: isHeading);
            }

            var docXml = $"""
<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
  <w:body>
    {body}
    <w:sectPr/>
  </w:body>
</w:document>
""";
            WriteEntry(zip, "word/document.xml", docXml);
        }

        return ms.ToArray();
    }

    private static void WriteEntry(ZipArchive zip, string path, string content)
    {
        var entry = zip.CreateEntry(path, CompressionLevel.Optimal);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        writer.Write(content);
    }

    private static void AppendParagraph(StringBuilder sb, string text, bool bold)
    {
        var escaped = SecurityElement.Escape(text) ?? string.Empty;
        var rPr = bold ? "<w:rPr><w:b/></w:rPr>" : string.Empty;
        sb.Append($"<w:p><w:r>{rPr}<w:t xml:space=\"preserve\">{escaped}</w:t></w:r></w:p>");
    }

    private static IEnumerable<string> WrapLine(string line, int maxWidth)
    {
        if (string.IsNullOrEmpty(line))
        {
            yield return string.Empty;
            yield break;
        }
        var current = line;
        while (current.Length > maxWidth)
        {
            var split = current.LastIndexOf(' ', maxWidth);
            if (split <= 0) split = maxWidth;
            yield return current[..split].TrimEnd();
            current = current[split..].TrimStart();
        }
        if (current.Length > 0) yield return current;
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
