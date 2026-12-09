using Microsoft.EntityFrameworkCore;
using Renaissance.Api.Data;

namespace Renaissance.Api.Scripts;

public sealed record SaveSalesScriptRequest(
    string? Title,
    string? Body,
    string? Category = null);

public sealed record SalesScriptView(
    Guid Id,
    Guid OwnerUserId,
    string OwnerName,
    string Title,
    string Body,
    string Category,
    int UsageCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed class SalesScriptValidationException(string message) : Exception(message);

public sealed class SalesScriptService(CrmDbContext db)
{
    public async Task<IReadOnlyList<SalesScriptView>> ListAsync(
        string? search,
        string? category,
        CancellationToken cancellationToken)
    {
        var query = db.SalesScripts.AsNoTracking()
            .Include(script => script.OwnerUser)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(category))
        {
            var cat = category.Trim().ToLowerInvariant();
            query = query.Where(script => script.Category.ToLower() == cat);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            if (term.Length > 200) term = term[..200];
            query = query.Where(script =>
                script.Title.ToLower().Contains(term) ||
                script.Body.ToLower().Contains(term) ||
                script.Category.ToLower().Contains(term));
        }

        var items = await query
            .OrderByDescending(script => script.UsageCount)
            .ThenBy(script => script.Category)
            .ThenBy(script => script.Title)
            .ToListAsync(cancellationToken);

        return items.Select(ToView).ToArray();
    }

    public async Task<SalesScriptView> CreateAsync(
        Guid actorId,
        SaveSalesScriptRequest request,
        CancellationToken cancellationToken)
    {
        var (title, body, category) = Validate(request);
        var now = DateTimeOffset.UtcNow;
        var script = new SalesScript
        {
            OwnerUserId = actorId,
            Title = title,
            Body = body,
            Category = category,
            UsageCount = 0,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.SalesScripts.Add(script);
        await db.SaveChangesAsync(cancellationToken);
        script.OwnerUser = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == actorId, cancellationToken);
        return ToView(script);
    }

    public async Task<SalesScriptView?> UpdateAsync(
        Guid actorId,
        bool canManageAll,
        Guid id,
        SaveSalesScriptRequest request,
        CancellationToken cancellationToken)
    {
        var (title, body, category) = Validate(request);
        var script = await db.SalesScripts
            .Include(item => item.OwnerUser)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (script is null) return null;
        if (!canManageAll && script.OwnerUserId != actorId)
            throw new UnauthorizedAccessException("Você só pode editar scripts criados por você.");

        script.Title = title;
        script.Body = body;
        script.Category = category;
        script.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return ToView(script);
    }

    public async Task<bool> DeleteAsync(
        Guid actorId,
        bool canManageAll,
        Guid id,
        CancellationToken cancellationToken)
    {
        var script = await db.SalesScripts.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (script is null) return false;
        if (!canManageAll && script.OwnerUserId != actorId)
            throw new UnauthorizedAccessException("Você só pode excluir scripts criados por você.");

        db.SalesScripts.Remove(script);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<SalesScriptView?> BumpUsageAsync(Guid id, CancellationToken cancellationToken)
    {
        var script = await db.SalesScripts
            .Include(item => item.OwnerUser)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (script is null) return null;

        script.UsageCount += 1;
        script.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return ToView(script);
    }

    private static (string Title, string Body, string Category) Validate(SaveSalesScriptRequest request)
    {
        var title = request.Title?.Trim();
        if (string.IsNullOrWhiteSpace(title) || title.Length > 160)
            throw new SalesScriptValidationException("Informe um título com até 160 caracteres.");

        var body = request.Body?.Trim();
        if (string.IsNullOrWhiteSpace(body) || body.Length > 8000)
            throw new SalesScriptValidationException("Informe o texto do script (até 8.000 caracteres).");

        var category = string.IsNullOrWhiteSpace(request.Category) ? "General" : request.Category.Trim();
        if (category.Length > 60)
            throw new SalesScriptValidationException("Categoria deve ter até 60 caracteres.");

        return (title, body, category);
    }

    private static SalesScriptView ToView(SalesScript script) => new(
        script.Id,
        script.OwnerUserId,
        script.OwnerUser?.Name ?? string.Empty,
        script.Title,
        script.Body,
        script.Category,
        script.UsageCount,
        script.CreatedAt,
        script.UpdatedAt);
}
