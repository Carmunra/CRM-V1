using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Renaissance.Api.Data;

namespace Renaissance.Api.Auth;

public sealed class AdminBootstrapper(CrmDbContext db, IPasswordHasher<User> passwordHasher)
{
    public async Task CreateFirstAdminAsync(string name, string email, string password, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 160 ||
            string.IsNullOrWhiteSpace(email) || email.Trim().Length > 254 || password.Length < 12)
        {
            throw new UserAccountValidationException("Name, email and a password of at least 12 characters are required.");
        }

        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;
        if (transaction is not null && db.Database.ProviderName == "Npgsql.EntityFrameworkCore.PostgreSQL")
        {
            await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(431229003);", cancellationToken);
        }
        if (await db.Users.AnyAsync(cancellationToken))
        {
            throw new UserAccountConflictException("Bootstrap is allowed only before the first user exists.");
        }

        var user = new User
        {
            Name = name.Trim(),
            Email = UserAccountService.NormalizeEmail(email),
            Department = UserDepartments.Admin,
            Profile = UserProfiles.Administrator,
            IsGlobalMaster = true,
            PasswordHash = string.Empty
        };
        user.PasswordHash = passwordHasher.HashPassword(user, password);
        db.Users.Add(user);
        await db.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }
    }
}
