using Microsoft.EntityFrameworkCore;

namespace Renaissance.Api.Data;

public sealed class AuditLogRepository(CrmDbContext db) : IAuditLogRepository
{
    public async Task AddAsync(AuditLog auditLog, CancellationToken cancellationToken = default)
    {
        db.AuditLogs.Add(auditLog);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AuditLog>> GetForEntityAsync(
        string entity,
        Guid entityId,
        CancellationToken cancellationToken = default) =>
        await db.AuditLogs
            .AsNoTracking()
            .Where(log => log.Entity == entity && log.EntityId == entityId)
            .OrderBy(log => log.CreatedAt)
            .ToListAsync(cancellationToken);
}
