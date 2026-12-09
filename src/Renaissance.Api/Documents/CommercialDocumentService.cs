using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Renaissance.Api.Data;

namespace Renaissance.Api.Documents;

public sealed record CommercialDocumentView(
    Guid Id,
    Guid OwnerUserId,
    string OwnerName,
    string Title,
    string? Description,
    string Category,
    string FileName,
    string MimeType,
    long SizeBytes,
    string Sha256,
    DateTimeOffset CreatedAt);

public sealed class CommercialDocumentValidationException(string message) : Exception(message);

public sealed class CommercialDocumentService(CrmDbContext db)
{
    public const int MaxFileSizeBytes = 5 * 1024 * 1024;

    private static readonly Dictionary<string, string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf",
        [".png"] = "image/png",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
    };

    public async Task<IReadOnlyList<CommercialDocumentView>> ListAsync(
        string? category,
        string? search,
        CancellationToken cancellationToken)
    {
        var query = db.CommercialDocuments.AsNoTracking()
            .Include(d => d.OwnerUser)
            .Where(d => d.ArchivedAt == null);

        if (!string.IsNullOrWhiteSpace(category))
        {
            var cat = category.Trim().ToLowerInvariant();
            query = query.Where(d => d.Category.ToLower() == cat);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            if (term.Length > 200) term = term[..200];
            query = query.Where(d =>
                d.Title.ToLower().Contains(term) ||
                d.FileName.ToLower().Contains(term) ||
                (d.Description != null && d.Description.ToLower().Contains(term)));
        }

        var items = await query
            .OrderByDescending(d => d.CreatedAt)
            .Select(d => new CommercialDocumentView(
                d.Id, d.OwnerUserId, d.OwnerUser != null ? d.OwnerUser.Name : string.Empty,
                d.Title, d.Description, d.Category, d.FileName, d.MimeType,
                d.SizeBytes, d.Sha256, d.CreatedAt))
            .ToListAsync(cancellationToken);

        return items;
    }

    public async Task<CommercialDocumentView> UploadAsync(
        Guid actorId,
        string? title,
        string? description,
        string? category,
        string fileName,
        byte[] content,
        CancellationToken cancellationToken)
    {
        var cleanTitle = title?.Trim();
        if (string.IsNullOrWhiteSpace(cleanTitle) || cleanTitle.Length > 200)
            throw new CommercialDocumentValidationException("Informe um título com até 200 caracteres.");

        var cleanDesc = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (cleanDesc?.Length > 1000)
            throw new CommercialDocumentValidationException("Descrição deve ter até 1.000 caracteres.");

        var cleanCategory = string.IsNullOrWhiteSpace(category) ? "General" : category.Trim();
        if (cleanCategory.Length > 60)
            throw new CommercialDocumentValidationException("Categoria deve ter até 60 caracteres.");

        if (content.Length == 0)
            throw new CommercialDocumentValidationException("O arquivo está vazio.");
        if (content.Length > MaxFileSizeBytes)
            throw new CommercialDocumentValidationException("O arquivo excede o limite de 5 MB.");

        var safeFileName = Path.GetFileName(fileName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(safeFileName) || safeFileName.Length > 200)
            throw new CommercialDocumentValidationException("Nome de arquivo inválido.");

        var ext = Path.GetExtension(safeFileName);
        if (!AllowedExtensions.TryGetValue(ext, out var expectedMime))
            throw new CommercialDocumentValidationException("Tipo de arquivo não permitido. Use PDF, PNG, JPG, DOCX ou XLSX.");

        if (!MatchesMagicBytes(ext, content))
            throw new CommercialDocumentValidationException("O conteúdo binário do arquivo não corresponde à extensão informada.");

        var sha256 = Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant();
        var now = DateTimeOffset.UtcNow;
        var doc = new CommercialDocument
        {
            OwnerUserId = actorId,
            Title = cleanTitle,
            Description = cleanDesc,
            Category = cleanCategory,
            FileName = safeFileName,
            MimeType = expectedMime,
            SizeBytes = content.Length,
            Sha256 = sha256,
            ContentBytes = content,
            CreatedAt = now,
            UpdatedAt = now
        };

        db.CommercialDocuments.Add(doc);
        await db.SaveChangesAsync(cancellationToken);

        var ownerName = await db.Users.AsNoTracking()
            .Where(u => u.Id == actorId)
            .Select(u => u.Name)
            .SingleOrDefaultAsync(cancellationToken) ?? string.Empty;

        return new CommercialDocumentView(
            doc.Id, doc.OwnerUserId, ownerName, doc.Title, doc.Description,
            doc.Category, doc.FileName, doc.MimeType, doc.SizeBytes, doc.Sha256, doc.CreatedAt);
    }

    public async Task<(byte[] Bytes, string MimeType, string FileName)?> DownloadAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var doc = await db.CommercialDocuments.AsNoTracking()
            .SingleOrDefaultAsync(d => d.Id == id && d.ArchivedAt == null, cancellationToken);
        return doc is null ? null : (doc.ContentBytes, doc.MimeType, doc.FileName);
    }

    public async Task<bool> ArchiveAsync(
        Guid actorId,
        bool canManageAll,
        Guid id,
        CancellationToken cancellationToken)
    {
        var doc = await db.CommercialDocuments.SingleOrDefaultAsync(d => d.Id == id && d.ArchivedAt == null, cancellationToken);
        if (doc is null) return false;
        if (!canManageAll && doc.OwnerUserId != actorId)
            throw new UnauthorizedAccessException("Você só pode remover documentos enviados por você.");

        doc.ArchivedAt = DateTimeOffset.UtcNow;
        doc.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static bool MatchesMagicBytes(string ext, byte[] bytes) => ext.ToLowerInvariant() switch
    {
        ".pdf" => bytes.Length >= 5 && bytes[0] == '%' && bytes[1] == 'P' && bytes[2] == 'D' && bytes[3] == 'F' && bytes[4] == '-',
        ".png" => bytes.Length >= 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47,
        ".jpg" or ".jpeg" => bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF,
        ".docx" or ".xlsx" => bytes.Length >= 4 && bytes[0] == 0x50 && bytes[1] == 0x4B && bytes[2] == 0x03 && bytes[3] == 0x04,
        _ => false
    };
}
