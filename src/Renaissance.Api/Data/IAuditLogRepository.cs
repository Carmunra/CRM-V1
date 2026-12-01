namespace Renaissance.Api.Data;

public interface IAuditLogRepository
{
    Task AddAsync(AuditLog auditLog, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AuditLog>> GetForEntityAsync(
        string entity,
        Guid entityId,
        CancellationToken cancellationToken = default);
}
