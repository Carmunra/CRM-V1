using System.Globalization;
using System.Text;
using Renaissance.Api.Company;

namespace Renaissance.Api.Catalog;

public static class CatalogDatasheetPdfRenderer
{
    public static byte[] Render(CatalogProductView product, string? brandName = null)
    {
        var brand = string.IsNullOrWhiteSpace(brandName) ? BrandResolver.DefaultBrandName : brandName.Trim();
        var title = string.IsNullOrWhiteSpace(product.Presentation)
            ? product.Name
            : $"{product.Name} {product.Presentation}";

        var lines = new List<(string Text, int Size, bool Bold, bool Muted, int Space)>
        {
            ($"{brand.ToUpperInvariant()} · TECHNICAL DATASHEET", 9, true, true, 0),
            (title, 20, true, false, 6),
            ($"Category: {product.Category ?? "General"}   |   Status: {(product.IsActive ? "Active" : "Discontinued")}", 10, false, true, 6),
            ("--------------------------------------------------------------------------------", 9, false, true, 6),
            ("COMMERCIAL SPECIFICATIONS", 11, true, false, 10),
            ($"Product Name: {product.Name}", 10, false, false, 4),
            ($"Presentation: {product.Presentation ?? "-"}", 10, false, false, 2),
            ($"Packaging: {(product.UnitsPerBox.HasValue ? $"{product.UnitsPerBox} {(product.UnitLabel ?? "unit(s)").ToUpperInvariant()}" : product.UnitLabel ?? "-")}", 10, false, false, 2),
            ($"SKU / NCM: {product.Sku ?? "-"} / {product.Ncm ?? "-"}", 10, false, false, 2),
            ("CHARACTERISTICS & TECHNICAL DESCRIPTION", 11, true, false, 12)
        };

        var desc = string.IsNullOrWhiteSpace(product.Description)
            ? "No characteristics filled in yet."
            : product.Description;
        foreach (var wrapped in Wrap(desc, 84))
            lines.Add((wrapped, 10, false, false, 2));

        lines.Add(("PRICING TIERS (USD)", 11, true, false, 14));
        var p1 = product.FirstOffer ?? product.ReferencePrice;
        var p2 = product.SecondOffer;
        var p3 = product.SpecialOffer ?? product.MinimumPrice;
        lines.Add(($"1st Offer: USD {p1.ToString("N2", CultureInfo.InvariantCulture)}" +
                   (p2.HasValue ? $"   |   2nd Offer: USD {p2.Value.ToString("N2", CultureInfo.InvariantCulture)}" : string.Empty) +
                   $"   |   3rd / Special Offer: USD {p3.ToString("N2", CultureInfo.InvariantCulture)}", 11, true, false, 4));
        if (!string.IsNullOrWhiteSpace(product.Note))
        {
            foreach (var wrapped in Wrap($"Note: {product.Note}", 84))
                lines.Add((wrapped, 9, false, true, 3));
        }

        var stream = new StringBuilder();
        var y = 785;
        foreach (var (text, size, bold, muted, space) in lines)
        {
            y -= space;
            if (y < 70) break;
            var font = bold ? "/F2" : "/F1";
            var color = muted ? "0.42 0.45 0.48 rg" : "0.10 0.16 0.20 rg";
            stream.AppendLine($"BT {color} {font} {size} Tf 52 {y} Td ({Escape(ToAscii(text))}) Tj ET");
            y -= (size + 5);
        }

        stream.AppendLine("0.85 0.87 0.89 RG 0.6 w 52 46 m 543 46 l S");
        var footer = Escape(ToAscii($"{brand} | Technical Datasheet | {title}"));
        stream.AppendLine($"BT 0.45 0.48 0.52 rg /F1 8 Tf 52 34 Td ({footer}) Tj ET");
        stream.AppendLine("BT 0.45 0.48 0.52 rg /F1 8 Tf 510 34 Td (Page 1) Tj ET");

        var streamStr = stream.ToString();
        var streamLen = Encoding.ASCII.GetByteCount(streamStr);
        var objects = new[]
        {
            "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n",
            "2 0 obj\n<< /Type /Pages /Kids [ 5 0 R ] /Count 1 >>\nendobj\n",
            "3 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>\nendobj\n",
            "4 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold >>\nendobj\n",
            "5 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents 6 0 R >>\nendobj\n",
            $"6 0 obj\n<< /Length {streamLen} >>\nstream\n{streamStr}endstream\nendobj\n"
        };

        using var ms = new MemoryStream();
        void Write(string s) { var b = Encoding.ASCII.GetBytes(s); ms.Write(b, 0, b.Length); }
        Write("%PDF-1.4\n");
        var offsets = new List<long> { 0 };
        foreach (var obj in objects) { offsets.Add(ms.Position); Write(obj); }
        var xref = ms.Position;
        Write($"xref\n0 {offsets.Count}\n0000000000 65535 f \n");
        for (var i = 1; i < offsets.Count; i++) Write(offsets[i].ToString("D10", CultureInfo.InvariantCulture) + " 00000 n \n");
        Write($"trailer\n<< /Size {offsets.Count} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return ms.ToArray();
    }

    private static IEnumerable<string> Wrap(string text, int max)
    {
        foreach (var p in text.Replace("\r\n", "\n").Split('\n'))
        {
            var cur = p;
            while (cur.Length > max)
            {
                var s = cur.LastIndexOf(' ', max);
                if (s <= 0) s = max;
                yield return cur[..s].TrimEnd();
                cur = cur[s..].TrimStart();
            }
            yield return cur;
        }
    }

    private static string ToAscii(string v)
    {
        var n = v.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(n.Length);
        foreach (var c in n)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            sb.Append(c >= 32 && c <= 126 ? c : (c is '·' or '•' ? '*' : ' '));
        }
        return sb.ToString();
    }

    private static string Escape(string s) => s.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");
}
