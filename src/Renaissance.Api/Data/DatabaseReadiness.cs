using Microsoft.EntityFrameworkCore;

namespace Renaissance.Api.Data;

public sealed class DatabaseReadiness(CrmDbContext db, ILogger<DatabaseReadiness> logger) : IDatabaseReadiness
{
    public async Task<bool> CanConnectAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await db.Database.CanConnectAsync(cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogWarning("Database readiness check failed: {ErrorType}", exception.GetType().Name);
            return false;
        }
    }
}
