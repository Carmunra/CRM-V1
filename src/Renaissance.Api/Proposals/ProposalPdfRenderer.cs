using System.Globalization;
using System.Text;

namespace Renaissance.Api.Proposals;

public static class ProposalPdfRenderer
{
    private const double PageWidth = 595.28;
    private const double PageHeight = 841.89;
    private const double Margin = 40;
    private const double ContentWidth = PageWidth - (Margin * 2);

    private static readonly CultureInfo UsdCulture = CultureInfo.GetCultureInfo("en-US");

    public static byte[] Render(ProposalVersionSnapshot snapshot)
    {
        var labels = PdfLabels.For(snapshot.Language);
        var pages = new List<StringBuilder>();
        var current = new StringBuilder();
        double y = 0;

        void StartPage(bool isFirstPage)
        {
            current = new StringBuilder();
            pages.Add(current);
            if (isFirstPage)
            {
                DrawHeader(current, snapshot, labels);
                y = PageHeight - 122;
            }
            else
            {
                DrawContinuationHeader(current, snapshot, labels);
                y = PageHeight - 76;
            }
        }

        void EnsureSpace(double neededHeight, bool redrawTableHeader = false)
        {
            if (y - neededHeight >= 56) return;
            StartPage(isFirstPage: false);
            if (redrawTableHeader)
            {
                DrawItemsTableHeader(current, labels, ref y);
            }
        }

        StartPage(isFirstPage: true);

        // Issuer & Recipient cards side by side
        var cardGap = 14.0;
        var cardWidth = (ContentWidth - cardGap) / 2.0;
        var issuerLines = BuildIssuerLines(snapshot.Issuer, labels);
        var clientLines = BuildClientLines(snapshot.Client, labels);
        var cardRows = Math.Max(issuerLines.Count, clientLines.Count);
        var cardHeight = 26 + (cardRows * 13.5) + 10;

        DrawInfoCard(current, Margin, y - cardHeight, cardWidth, cardHeight, labels.IssuerHeading, issuerLines);
        DrawInfoCard(current, Margin + cardWidth + cardGap, y - cardHeight, cardWidth, cardHeight, labels.RecipientHeading, clientLines);
        y -= cardHeight + 14;

        // Opportunity & Metadata strip
        var metaHeight = 40.0;
        FillStrokeRect(current, Margin, y - metaHeight, ContentWidth, metaHeight, "0.973 0.953 0.914", "0.922 0.875 0.784");
        DrawText(current, "F2", 8.5, Margin + 10, y - 14, "0.580 0.471 0.278", labels.OpportunityLabel);
        DrawText(current, "F1", 9.5, Margin + 10, y - 28, "0.106 0.161 0.141", Truncate(snapshot.Opportunity.Title, 44));

        var col2X = Margin + 235;
        DrawText(current, "F2", 8.5, col2X, y - 14, "0.580 0.471 0.278", labels.DestinationLabel);
        DrawText(current, "F1", 9.5, col2X, y - 28, "0.106 0.161 0.141", Truncate(snapshot.Opportunity.DestinationCountry ?? "-", 20));

        var col3X = Margin + 350;
        DrawText(current, "F2", 8.5, col3X, y - 14, "0.580 0.471 0.278", labels.IssuedLabel);
        DrawText(current, "F1", 9.5, col3X, y - 28, "0.106 0.161 0.141", snapshot.IssuedAt.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var col4X = Margin + 435;
        DrawText(current, "F2", 8.5, col4X, y - 14, "0.580 0.471 0.278", labels.ValidUntilLabel);
        DrawText(current, "F1", 9.5, col4X, y - 28, "0.106 0.161 0.141", snapshot.ValidUntil?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "-");
        y -= metaHeight + 18;

        // Items Table
        DrawItemsTableHeader(current, labels, ref y);
        foreach (var item in snapshot.Items)
        {
            var wrapped = WrapText(item.Description, 46);
            var rowHeight = Math.Max(22, (wrapped.Count * 12.5) + 10);
            EnsureSpace(rowHeight + 4, redrawTableHeader: true);

            var textY = y - 14;
            for (var lineIndex = 0; lineIndex < wrapped.Count; lineIndex++)
            {
                DrawText(current, lineIndex == 0 ? "F2" : "F1", 9.5, Margin + 8, textY - (lineIndex * 12.5), "0.106 0.161 0.141", wrapped[lineIndex]);
            }
            DrawRightText(current, "F1", 9.5, Margin + 345, textY, "0.106 0.161 0.141", item.Quantity.ToString(CultureInfo.InvariantCulture));
            DrawRightText(current, "F1", 9.5, Margin + 430, textY, "0.106 0.161 0.141", FormatUsd(item.UnitPrice));
            DrawRightText(current, "F2", 9.5, Margin + ContentWidth - 8, textY, "0.106 0.161 0.141", FormatUsd(item.LineTotal));

            y -= rowHeight;
            DrawLine(current, Margin, y, Margin + ContentWidth, y, "0.906 0.918 0.898", 0.7);
        }

        y -= 14;

        // Totals Summary Box (right aligned)
        var summaryWidth = 235.0;
        var summaryX = Margin + ContentWidth - summaryWidth;
        var summaryHeight = 88.0;
        EnsureSpace(summaryHeight + 16);

        FillStrokeRect(current, summaryX, y - summaryHeight, summaryWidth, summaryHeight, "0.984 0.988 0.980", "0.906 0.918 0.898");
        DrawText(current, "F1", 9.5, summaryX + 12, y - 18, "0.459 0.522 0.486", labels.SubtotalLabel);
        DrawRightText(current, "F2", 9.5, summaryX + summaryWidth - 12, y - 18, "0.106 0.161 0.141", FormatUsd(snapshot.Subtotal));

        DrawText(current, "F1", 9.5, summaryX + 12, y - 35, "0.459 0.522 0.486", labels.DiscountLabel);
        DrawRightText(current, "F1", 9.5, summaryX + summaryWidth - 12, y - 35, "0.106 0.161 0.141", $"- {FormatUsd(snapshot.DiscountAmount)}");

        DrawText(current, "F1", 9.5, summaryX + 12, y - 52, "0.459 0.522 0.486", labels.FreightLabel);
        DrawRightText(current, "F1", 9.5, summaryX + summaryWidth - 12, y - 52, "0.106 0.161 0.141", FormatUsd(snapshot.FreightAmount));

        // Forest green total bar
        FillRect(current, summaryX, y - summaryHeight, summaryWidth, 26, "0.063 0.169 0.145");
        DrawText(current, "F2", 10.5, summaryX + 12, y - summaryHeight + 9, "0.878 0.824 0.678", labels.TotalLabel);
        DrawRightText(current, "F2", 11.5, summaryX + summaryWidth - 12, y - summaryHeight + 8.5, "1 1 1", FormatUsd(snapshot.Total));

        // Sales representative on the left side of totals
        DrawText(current, "F2", 8.5, Margin, y - 16, "0.580 0.471 0.278", labels.SalesRepLabel);
        DrawText(current, "F1", 9.5, Margin, y - 30, "0.106 0.161 0.141", Truncate(snapshot.Opportunity.ResponsibleUserName, 36));
        DrawText(current, "F2", 8.5, Margin, y - 50, "0.580 0.471 0.278", labels.IssuedByLabel);
        DrawText(current, "F1", 9.5, Margin, y - 64, "0.106 0.161 0.141", Truncate(snapshot.IssuedByName, 36));

        y -= summaryHeight + 18;

        // Commercial Terms & International Bank Details
        if (!string.IsNullOrWhiteSpace(snapshot.CommercialTerms))
        {
            var termLines = WrapText(snapshot.CommercialTerms, 88);
            var boxHeight = 24 + (termLines.Count * 12.5) + 10;
            EnsureSpace(boxHeight + 10);
            FillStrokeRect(current, Margin, y - boxHeight, ContentWidth, boxHeight, "0.973 0.953 0.914", "0.922 0.875 0.784");
            FillRect(current, Margin, y - boxHeight, 3.5, boxHeight, "0.745 0.620 0.424");
            DrawText(current, "F2", 9, Margin + 12, y - 15, "0.580 0.471 0.278", labels.TermsHeading);
            for (var i = 0; i < termLines.Count; i++)
            {
                DrawText(current, "F1", 9, Margin + 12, y - 30 - (i * 12.5), "0.106 0.161 0.141", termLines[i]);
            }
            y -= boxHeight + 12;
        }

        if (!string.IsNullOrWhiteSpace(snapshot.Issuer.InternationalBankDetails))
        {
            var bankLines = WrapText(snapshot.Issuer.InternationalBankDetails, 88);
            var boxHeight = 24 + (bankLines.Count * 12.5) + 10;
            EnsureSpace(boxHeight + 10);
            FillStrokeRect(current, Margin, y - boxHeight, ContentWidth, boxHeight, "0.961 0.969 0.957", "0.906 0.918 0.898");
            DrawText(current, "F2", 9, Margin + 12, y - 15, "0.106 0.161 0.141", labels.BankHeading);
            for (var i = 0; i < bankLines.Count; i++)
            {
                DrawText(current, "F1", 9, Margin + 12, y - 30 - (i * 12.5), "0.329 0.420 0.369", bankLines[i]);
            }
            y -= boxHeight + 12;
        }

        // Draw footers on all pages
        for (var i = 0; i < pages.Count; i++)
        {
            DrawFooter(pages[i], snapshot, labels, i + 1, pages.Count);
        }

        return BuildPdfDocument(pages);
    }

    private static void DrawHeader(StringBuilder sb, ProposalVersionSnapshot snapshot, PdfLabels labels)
    {
        var headerHeight = 96.0;
        var headerBottom = PageHeight - headerHeight;
        FillRect(sb, 0, headerBottom, PageWidth, headerHeight, "0.063 0.169 0.145");
        FillRect(sb, 0, headerBottom, PageWidth, 3.5, "0.745 0.620 0.424");

        // Framed emblem box
        var displayName = string.IsNullOrWhiteSpace(snapshot.Issuer.TradeName)
            ? snapshot.Issuer.LegalName
            : snapshot.Issuer.TradeName;
        var initial = displayName.Trim().Length > 0 ? char.ToUpperInvariant(displayName.Trim()[0]).ToString() : "R";
        StrokeRect(sb, Margin, headerBottom + 24, 34, 42, "0.835 0.749 0.569", 1.1);
        DrawText(sb, "F3", 24, Margin + 9, headerBottom + 36, "0.871 0.816 0.694", initial);

        // Brand title & eyebrow
        DrawText(sb, "F2", 8.5, Margin + 46, headerBottom + 59, "0.745 0.620 0.424", labels.DocumentEyebrow);
        DrawText(sb, "F3", 17.5, Margin + 46, headerBottom + 38, "1 1 1", Truncate(displayName.ToUpperInvariant(), 28));
        DrawText(sb, "F1", 8.5, Margin + 46, headerBottom + 23, "0.788 0.867 0.816", Truncate(snapshot.Issuer.LegalName, 48));

        // Right version badge & public code
        var badgeW = 152.0;
        var badgeX = PageWidth - Margin - badgeW;
        FillStrokeRect(sb, badgeX, headerBottom + 22, badgeW, 48, "0.129 0.290 0.227", "0.745 0.620 0.424");
        DrawText(sb, "F2", 8, badgeX + 10, headerBottom + 56, "0.878 0.824 0.678", $"{labels.VersionLabel} v{snapshot.VersionNumber} · {snapshot.Currency}");
        DrawText(sb, "F2", 9, badgeX + 10, headerBottom + 41, "1 1 1", Truncate(snapshot.PublicCode, 26));
        DrawText(sb, "F1", 8, badgeX + 10, headerBottom + 28, "0.788 0.867 0.816", $"{labels.LanguageLabel}: {snapshot.Language}");
    }

    private static void DrawContinuationHeader(StringBuilder sb, ProposalVersionSnapshot snapshot, PdfLabels labels)
    {
        var headerBottom = PageHeight - 52;
        FillRect(sb, 0, headerBottom, PageWidth, 52, "0.063 0.169 0.145");
        FillRect(sb, 0, headerBottom, PageWidth, 2.5, "0.745 0.620 0.424");
        DrawText(sb, "F3", 12, Margin, headerBottom + 20, "1 1 1", Truncate((snapshot.Issuer.TradeName ?? snapshot.Issuer.LegalName).ToUpperInvariant(), 36));
        DrawRightText(sb, "F2", 9, PageWidth - Margin, headerBottom + 21, "0.878 0.824 0.678", $"{labels.DocumentEyebrow} · {snapshot.PublicCode}");
    }

    private static void DrawInfoCard(StringBuilder sb, double x, double yBottom, double width, double height, string heading, List<string> lines)
    {
        FillStrokeRect(sb, x, yBottom, width, height, "0.961 0.969 0.957", "0.906 0.918 0.898");
        var topY = yBottom + height;
        DrawText(sb, "F2", 8.5, x + 10, topY - 15, "0.580 0.471 0.278", heading);
        for (var i = 0; i < lines.Count; i++)
        {
            var font = i == 0 ? "F2" : "F1";
            var color = i == 0 ? "0.106 0.161 0.141" : "0.337 0.412 0.373";
            DrawText(sb, font, 9, x + 10, topY - 30 - (i * 13.5), color, lines[i]);
        }
    }

    private static void DrawItemsTableHeader(StringBuilder sb, PdfLabels labels, ref double y)
    {
        var barH = 24.0;
        FillStrokeRect(sb, Margin, y - barH, ContentWidth, barH, "0.984 0.988 0.980", "0.906 0.918 0.898");
        var textY = y - 15.5;
        DrawText(sb, "F2", 8.5, Margin + 8, textY, "0.459 0.522 0.486", labels.ItemColumn);
        DrawRightText(sb, "F2", 8.5, Margin + 345, textY, "0.459 0.522 0.486", labels.QtyColumn);
        DrawRightText(sb, "F2", 8.5, Margin + 430, textY, "0.459 0.522 0.486", labels.UnitPriceColumn);
        DrawRightText(sb, "F2", 8.5, Margin + ContentWidth - 8, textY, "0.459 0.522 0.486", labels.LineTotalColumn);
        y -= barH;
    }

    private static void DrawFooter(StringBuilder sb, ProposalVersionSnapshot snapshot, PdfLabels labels, int pageNumber, int totalPages)
    {
        DrawLine(sb, Margin, 42, PageWidth - Margin, 42, "0.906 0.918 0.898", 0.7);
        DrawText(sb, "F1", 8, Margin, 28, "0.459 0.522 0.486", $"{snapshot.PublicCode} · {labels.FooterNote}");
        DrawRightText(sb, "F2", 8, PageWidth - Margin, 28, "0.459 0.522 0.486", $"{labels.PageLabel} {pageNumber} / {totalPages}");
    }

    private static List<string> BuildIssuerLines(ProposalIssuerSnapshot issuer, PdfLabels labels)
    {
        var lines = new List<string> { Truncate(issuer.LegalName, 38) };
        if (!string.IsNullOrWhiteSpace(issuer.TaxId)) lines.Add($"{labels.TaxIdLabel}: {Truncate(issuer.TaxId, 30)}");
        if (!string.IsNullOrWhiteSpace(issuer.Address)) lines.Add(Truncate(issuer.Address, 40));
        var contact = string.Join(" · ", new[] { issuer.Phone, issuer.ContactEmail }.Where(v => !string.IsNullOrWhiteSpace(v)));
        if (!string.IsNullOrWhiteSpace(contact)) lines.Add(Truncate(contact, 40));
        return lines;
    }

    private static List<string> BuildClientLines(ProposalClientSnapshot client, PdfLabels labels)
    {
        var lines = new List<string> { Truncate(client.CompanyName, 38) };
        if (!string.IsNullOrWhiteSpace(client.ContactName))
            lines.Add($"{labels.ContactLabel}: {Truncate(client.ContactName, 32)}");
        var contact = string.Join(" · ", new[] { client.ContactEmail, client.ContactPhone }.Where(v => !string.IsNullOrWhiteSpace(v)));
        if (!string.IsNullOrWhiteSpace(contact)) lines.Add(Truncate(contact, 40));
        var location = string.Join(" · ", new[] { client.Country, string.IsNullOrWhiteSpace(client.TaxId) ? null : $"{labels.TaxIdLabel}: {client.TaxId}" }.Where(v => !string.IsNullOrWhiteSpace(v)));
        if (!string.IsNullOrWhiteSpace(location)) lines.Add(Truncate(location, 40));
        return lines;
    }

    private static byte[] BuildPdfDocument(List<StringBuilder> pageContents)
    {
        // Object layout:
        // 1: Catalog
        // 2: Pages
        // 3: Font F1 (Helvetica)
        // 4: Font F2 (Helvetica-Bold)
        // 5: Font F3 (Times-Bold)
        // For each page i:
        //   pageObj = 6 + i*2
        //   contentObj = 7 + i*2
        var objects = new List<byte[]>();
        var pageObjectIds = Enumerable.Range(0, pageContents.Count).Select(i => 6 + (i * 2)).ToArray();

        objects.Add(Latin1Bytes("<< /Type /Catalog /Pages 2 0 R >>"));
        objects.Add(Latin1Bytes($"<< /Type /Pages /Kids [{string.Join(" ", pageObjectIds.Select(id => $"{id} 0 R"))}] /Count {pageContents.Count} >>"));
        objects.Add(Latin1Bytes("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>"));
        objects.Add(Latin1Bytes("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>"));
        objects.Add(Latin1Bytes("<< /Type /Font /Subtype /Type1 /BaseFont /Times-Bold /Encoding /WinAnsiEncoding >>"));

        for (var i = 0; i < pageContents.Count; i++)
        {
            var contentObjId = 7 + (i * 2);
            objects.Add(Latin1Bytes(
                $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {F(PageWidth)} {F(PageHeight)}] " +
                $"/Resources << /Font << /F1 3 0 R /F2 4 0 R /F3 5 0 R >> >> /Contents {contentObjId} 0 R >>"));
            var streamBytes = Latin1Bytes(pageContents[i].ToString());
            using var contentMs = new MemoryStream();
            var header = Latin1Bytes($"<< /Length {streamBytes.Length} >>\nstream\n");
            var footer = Latin1Bytes("\nendstream");
            contentMs.Write(header);
            contentMs.Write(streamBytes);
            contentMs.Write(footer);
            objects.Add(contentMs.ToArray());
        }

        using var pdf = new MemoryStream();
        pdf.Write(Latin1Bytes("%PDF-1.4\n"));
        var offsets = new List<long> { 0 };

        for (var i = 0; i < objects.Count; i++)
        {
            offsets.Add(pdf.Position);
            pdf.Write(Latin1Bytes($"{i + 1} 0 obj\n"));
            pdf.Write(objects[i]);
            pdf.Write(Latin1Bytes("\nendobj\n"));
        }

        var xrefPosition = pdf.Position;
        pdf.Write(Latin1Bytes($"xref\n0 {objects.Count + 1}\n"));
        pdf.Write(Latin1Bytes("0000000000 65535 f \n"));
        for (var i = 1; i <= objects.Count; i++)
        {
            pdf.Write(Latin1Bytes($"{offsets[i]:D10} 00000 n \n"));
        }

        pdf.Write(Latin1Bytes($"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xrefPosition}\n%%EOF\n"));
        return pdf.ToArray();
    }

    private static void FillRect(StringBuilder sb, double x, double y, double w, double h, string rgb) =>
        sb.Append($"{rgb} rg {F(x)} {F(y)} {F(w)} {F(h)} re f\n");

    private static void StrokeRect(StringBuilder sb, double x, double y, double w, double h, string rgb, double lineWidth) =>
        sb.Append($"{rgb} RG {F(lineWidth)} w {F(x)} {F(y)} {F(w)} {F(h)} re S\n");

    private static void FillStrokeRect(StringBuilder sb, double x, double y, double w, double h, string fillRgb, string strokeRgb) =>
        sb.Append($"{fillRgb} rg {strokeRgb} RG 0.7 w {F(x)} {F(y)} {F(w)} {F(h)} re B\n");

    private static void DrawLine(StringBuilder sb, double x1, double y1, double x2, double y2, string rgb, double width) =>
        sb.Append($"{rgb} RG {F(width)} w {F(x1)} {F(y1)} m {F(x2)} {F(y2)} l S\n");

    private static void DrawText(StringBuilder sb, string font, double size, double x, double y, string rgb, string text)
    {
        var safe = EscapePdfString(ToWinAnsi(text));
        sb.Append($"BT /{font} {F(size)} Tf {rgb} rg {F(x)} {F(y)} Td ({safe}) Tj ET\n");
    }

    private static void DrawRightText(StringBuilder sb, string font, double size, double rightX, double y, string rgb, string text)
    {
        var normalized = ToWinAnsi(text);
        var estimatedWidth = normalized.Length * size * (font == "F2" ? 0.55 : 0.51);
        DrawText(sb, font, size, Math.Max(Margin, rightX - estimatedWidth), y, rgb, normalized);
    }

    private static string FormatUsd(decimal amount) => amount.ToString("C2", UsdCulture);

    private static string F(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static string Truncate(string text, int maxChars)
    {
        var clean = text.Replace('\r', ' ').Replace('\n', ' ').Trim();
        return clean.Length <= maxChars ? clean : clean[..(maxChars - 3)] + "...";
    }

    private static List<string> WrapText(string text, int maxChars)
    {
        var lines = new List<string>();
        foreach (var paragraph in text.Replace("\r\n", "\n").Split('\n'))
        {
            var words = paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0)
            {
                lines.Add(string.Empty);
                continue;
            }
            var current = new StringBuilder();
            foreach (var word in words)
            {
                if (current.Length == 0)
                {
                    current.Append(word.Length > maxChars ? word[..maxChars] : word);
                }
                else if (current.Length + 1 + word.Length <= maxChars)
                {
                    current.Append(' ').Append(word);
                }
                else
                {
                    lines.Add(current.ToString());
                    current.Clear();
                    current.Append(word.Length > maxChars ? word[..maxChars] : word);
                }
            }
            if (current.Length > 0) lines.Add(current.ToString());
        }
        return lines.Count == 0 ? [string.Empty] : lines;
    }

    private static string ToWinAnsi(string value)
    {
        var sb = new StringBuilder(value.Length);
        foreach (var ch in value)
        {
            if (ch is >= ' ' and <= '~') sb.Append(ch);
            else if (ch is >= '\u00A0' and <= '\u00FF') sb.Append(ch);
            else if (ch is '\u2013' or '\u2014') sb.Append('-');
            else if (ch is '\u2018' or '\u2019') sb.Append('\'');
            else if (ch is '\u201C' or '\u201D') sb.Append('"');
            else if (ch == '\u2022') sb.Append('\u00B7');
            else sb.Append(' ');
        }
        return sb.ToString();
    }

    private static string EscapePdfString(string value) =>
        value.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");

    private static byte[] Latin1Bytes(string value) => Encoding.Latin1.GetBytes(value);

    private sealed record PdfLabels(
        string DocumentEyebrow,
        string VersionLabel,
        string LanguageLabel,
        string IssuerHeading,
        string RecipientHeading,
        string TaxIdLabel,
        string ContactLabel,
        string OpportunityLabel,
        string DestinationLabel,
        string IssuedLabel,
        string ValidUntilLabel,
        string ItemColumn,
        string QtyColumn,
        string UnitPriceColumn,
        string LineTotalColumn,
        string SubtotalLabel,
        string DiscountLabel,
        string FreightLabel,
        string TotalLabel,
        string SalesRepLabel,
        string IssuedByLabel,
        string TermsHeading,
        string BankHeading,
        string FooterNote,
        string PageLabel)
    {
        public static PdfLabels For(string language) => language.ToUpperInvariant() switch
        {
            "EN" => new PdfLabels(
                "COMMERCIAL PROPOSAL", "VERSION", "Language",
                "ISSUER", "RECIPIENT", "Tax ID", "Contact",
                "OPPORTUNITY", "DESTINATION", "ISSUED ON", "VALID UNTIL",
                "ITEM / DESCRIPTION", "QTY", "UNIT PRICE (USD)", "LINE TOTAL (USD)",
                "Subtotal", "Discount (USD)", "Freight (USD)", "TOTAL (USD)",
                "SALES REPRESENTATIVE", "ISSUED BY",
                "COMMERCIAL TERMS & CONDITIONS", "INTERNATIONAL BANK DETAILS",
                "Commercial Quotation · Not a Final Invoice", "Page"),
            "ES" => new PdfLabels(
                "PROPUESTA COMERCIAL", "VERSIÓN", "Idioma",
                "EMISOR", "DESTINATARIO", "ID Fiscal", "Contacto",
                "OPORTUNIDAD", "DESTINO", "EMITIDA EL", "VÁLIDA HASTA",
                "ÍTEM / DESCRIPCIÓN", "CANT.", "PRECIO UNIT. (USD)", "TOTAL LÍNEA (USD)",
                "Subtotal", "Descuento (USD)", "Flete (USD)", "TOTAL (USD)",
                "REPRESENTANTE COMERCIAL", "EMITIDA POR",
                "CONDICIONES COMERCIALES", "DATOS BANCARIOS INTERNACIONALES",
                "Cotización Comercial · No es Invoice Final", "Página"),
            _ => new PdfLabels(
                "PROPOSTA COMERCIAL", "VERSÃO", "Idioma",
                "EMITENTE", "DESTINATÁRIO", "CNPJ / Tax ID", "Contato",
                "OPORTUNIDADE", "DESTINO", "EMITIDA EM", "VÁLIDA ATÉ",
                "ITEM / DESCRIÇÃO", "QTD.", "PREÇO UNIT. (USD)", "TOTAL ITEM (USD)",
                "Subtotal", "Desconto (USD)", "Frete (USD)", "TOTAL (USD)",
                "RESPONSÁVEL COMERCIAL", "EMITIDA POR",
                "CONDIÇÕES COMERCIAIS", "DADOS BANCÁRIOS INTERNACIONAIS",
                "Cotação Comercial · Não substitui Invoice Final", "Página")
        };
    }
}
