using System.Net.Mail;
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
    public const int MinPasswordLength = 12;
    public const int MaxPasswordLength = 128;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    private static readonly User DummyUser = new()
    {
        Name = "dummy",
        Email = "dummy@invalid.local",
        Department = UserDepartments.Sales,
        Profile = UserProfiles.Commercial,
        PasswordHash = string.Empty
    };
    private readonly string _dummyHash = passwordHasher.HashPassword(DummyUser, "Constant-Time-Dummy-Password-2026!");

    public async Task<User?> AuthenticateAsync(string email, string password, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(email) || email.Length > 254 ||
            string.IsNullOrEmpty(password) || password.Length > MaxPasswordLength)
        {
            passwordHasher.VerifyHashedPassword(DummyUser, _dummyHash, "dummy-input");
            return null;
        }

        var normalizedEmail = NormalizeEmail(email);
        var user = await db.Users
            .SingleOrDefaultAsync(item => item.Email == normalizedEmail, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        if (user is null || !user.IsActive || !UserProfilePolicy.IsValidCombination(user.Department, user.Profile) ||
            (user.LockoutEnd is not null && user.LockoutEnd > now))
        {
            // Constant-time mitigation against account enumeration via response timing.
            passwordHasher.VerifyHashedPassword(DummyUser, _dummyHash, password);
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

    public async Task<UserSummary?> UpdateAsync(
        Guid actorId,
        bool actorIsGlobalMaster,
        Guid userId,
        UpdateUserRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 160 ||
            !IsValidEmail(request.Email) ||
            !UserProfilePolicy.IsValidCombination(request.Department, request.Profile) ||
            (request.Password is not null && (request.Password.Length < MinPasswordLength || request.Password.Length > MaxPasswordLength)))
        {
            throw new UserAccountValidationException("Invalid user fields or department/profile combination.");
        }

        var user = await db.Users.SingleOrDefaultAsync(item => item.Id == userId, cancellationToken);
        if (user is null)
        {
            return null;
        }

        if (user.IsGlobalMaster && !actorIsGlobalMaster)
        {
            throw new UnauthorizedAccessException("Apenas um Master Global pode alterar outra conta Master Global.");
        }

        if (user.IsGlobalMaster && user.IsActive && !request.IsActive &&
            await db.Users.CountAsync(item => item.Id != userId && item.IsActive && item.IsGlobalMaster, cancellationToken) == 0)
        {
            throw new UserAccountConflictException("The last active global master cannot be disabled.");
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

    private static bool IsValidEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return false;
        var trimmed = email.Trim();
        if (trimmed.Length > 254) return false;
        try
        {
            return string.Equals(new MailAddress(trimmed).Address, trimmed, StringComparison.OrdinalIgnoreCase);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static void ValidateUser(string name, string email, string password, string department, string profile)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 160 ||
            !IsValidEmail(email) ||
            string.IsNullOrWhiteSpace(password) || password.Length < MinPasswordLength || password.Length > MaxPasswordLength ||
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
