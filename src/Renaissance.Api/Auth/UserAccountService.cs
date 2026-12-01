using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Renaissance.Api.Data;

namespace Renaissance.Api.Auth;

public sealed record LoginRequest(string Email, string Password);
public sealed record CreateUserRequest(string Name, string Email, string Password, string Department, string Profile);
public sealed record UpdateUserRequest(string Name, string Email, string Department, string Profile, bool IsActive, string? Password);
public sealed record UserSummary(Guid Id, string Name, string Email, string Department, string Profile, bool IsActive, bool IsGlobalMaster, DateTimeOffset CreatedAt);

public sealed class UserAccountService(CrmDbContext db, IPasswordHasher<User> passwordHasher)
{
    public const int MaxFailedLoginAttempts = 5;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    public async Task<User?> AuthenticateAsync(string email, string password, CancellationToken cancellationToken)
    {
        var normalizedEmail = NormalizeEmail(email);
        var user = await db.Users
            .SingleOrDefaultAsync(item => item.Email == normalizedEmail, cancellationToken);
        if (user is null || !user.IsActive || !UserProfilePolicy.IsValidCombination(user.Department, user.Profile))
        {
            return null;
        }

        var now = DateTimeOffset.UtcNow;
        if (user.LockoutEnd is not null && user.LockoutEnd > now)
        {
            return null;
        }

        var result = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password);
        if (result is not (PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded))
        {
            user.FailedLoginCount++;
            if (user.FailedLoginCount >= MaxFailedLoginAttempts)
            {
                user.FailedLoginCount = 0;
                user.LockoutEnd = now.Add(LockoutDuration);
            }

            await db.SaveChangesAsync(cancellationToken);
            return null;
        }

        var changed = false;
        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = passwordHasher.HashPassword(user, password);
            changed = true;
        }

        if (user.FailedLoginCount > 0 || user.LockoutEnd is not null)
        {
            user.FailedLoginCount = 0;
            user.LockoutEnd = null;
            changed = true;
        }

        if (string.IsNullOrWhiteSpace(user.SecurityStamp))
        {
            user.SecurityStamp = Guid.NewGuid().ToString("N");
            changed = true;
        }

        if (changed)
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        return user;
    }

    public async Task RevokeSessionsAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await db.Users.SingleOrDefaultAsync(item => item.Id == userId, cancellationToken);
        if (user is null)
        {
            return;
        }

        user.SecurityStamp = Guid.NewGuid().ToString("N");
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<UserSummary>> ListAsync(CancellationToken cancellationToken) =>
        (await db.Users.AsNoTracking().OrderBy(user => user.Name)
            .ToListAsync(cancellationToken)).Select(ToSummary).ToArray();

    public async Task<UserSummary> CreateAsync(Guid actorId, CreateUserRequest request, CancellationToken cancellationToken)
    {
        ValidateUser(request.Name, request.Email, request.Password, request.Department, request.Profile);
        var email = NormalizeEmail(request.Email);
        if (await db.Users.AnyAsync(user => user.Email == email, cancellationToken))
        {
            throw new UserAccountConflictException("A user with this email already exists.");
        }

        var user = new User
        {
            Name = request.Name.Trim(),
            Email = email,
            Department = request.Department,
            Profile = request.Profile,
            PasswordHash = string.Empty
        };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
        db.Users.Add(user);
        AddAudit(actorId, user, "criado");
        await db.SaveChangesAsync(cancellationToken);
        return ToSummary(user);
    }

    public async Task<UserSummary?> UpdateAsync(Guid actorId, Guid userId, UpdateUserRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 160 ||
            string.IsNullOrWhiteSpace(request.Email) || request.Email.Trim().Length > 254 ||
            !UserProfilePolicy.IsValidCombination(request.Department, request.Profile) ||
            (request.Password is not null && request.Password.Length < 12))
        {
            throw new UserAccountValidationException("Invalid user fields or department/profile combination.");
        }

        var user = await db.Users.SingleOrDefaultAsync(item => item.Id == userId, cancellationToken);
        if (user is null)
        {
            return null;
        }

        var email = NormalizeEmail(request.Email);
        if (await db.Users.AnyAsync(item => item.Id != userId && item.Email == email, cancellationToken))
        {
            throw new UserAccountConflictException("A user with this email already exists.");
        }

        if (user.Department == UserDepartments.Admin && user.Profile == UserProfiles.Administrator &&
            user.IsActive && (!request.IsActive || request.Department != UserDepartments.Admin ||
            request.Profile != UserProfiles.Administrator) &&
            await db.Users.CountAsync(item => item.Id != userId && item.IsActive &&
                item.Department == UserDepartments.Admin && item.Profile == UserProfiles.Administrator, cancellationToken) == 0)
        {
            throw new UserAccountConflictException("The last active administrator cannot be disabled or demoted.");
        }

        var securityChanged = user.Department != request.Department ||
            user.Profile != request.Profile ||
            user.IsActive != request.IsActive ||
            !string.IsNullOrEmpty(request.Password);

        user.Name = request.Name.Trim();
        user.Email = email;
        user.Department = request.Department;
        user.Profile = request.Profile;
        user.IsActive = request.IsActive;
        if (!string.IsNullOrEmpty(request.Password))
        {
            user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
            user.FailedLoginCount = 0;
            user.LockoutEnd = null;
        }

        if (securityChanged)
        {
            user.SecurityStamp = Guid.NewGuid().ToString("N");
        }

        AddAudit(actorId, user, request.IsActive ? "atualizado" : "desativado");
        await db.SaveChangesAsync(cancellationToken);
        return ToSummary(user);
    }

    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    private static void ValidateUser(string name, string email, string password, string department, string profile)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 160 ||
            string.IsNullOrWhiteSpace(email) || email.Trim().Length > 254 ||
            string.IsNullOrWhiteSpace(password) || password.Length < 12 ||
            !UserProfilePolicy.IsValidCombination(department, profile))
        {
            throw new UserAccountValidationException("Invalid user fields or department/profile combination.");
        }
    }

    private void AddAudit(Guid actorId, User user, string action)
    {
        db.AuditLogs.Add(new AuditLog
        {
            UserId = actorId,
            Entity = "usuario",
            EntityId = user.Id,
            Action = action,
            NewData = JsonDocument.Parse(JsonSerializer.Serialize(new
            {
                user.Name,
                user.Email,
                user.Department,
                user.Profile,
                user.IsActive
            }))
        });
    }

    private static UserSummary ToSummary(User user) =>
        new(user.Id, user.Name, user.Email, user.Department, user.Profile, user.IsActive, user.IsGlobalMaster, user.CreatedAt);
}

public sealed class UserAccountValidationException(string message) : Exception(message);
public sealed class UserAccountConflictException(string message) : Exception(message);
