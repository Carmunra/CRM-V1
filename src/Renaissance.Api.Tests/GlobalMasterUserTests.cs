using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Renaissance.Api.Auth;
using Renaissance.Api.Data;

namespace Renaissance.Api.Tests;

public sealed class GlobalMasterUserTests
{
    [Fact]
    public async Task User_created_by_administrator_cannot_become_global_master_through_user_api()
    {
        var options = new DbContextOptionsBuilder<CrmDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var db = new CrmDbContext(options);
        var actor = new User
        {
            Name = "Initial Admin",
            Email = "admin@example.test",
            PasswordHash = "hash",
            Department = UserDepartments.Admin,
            Profile = UserProfiles.Administrator,
            IsGlobalMaster = true
        };
        db.Users.Add(actor);
        await db.SaveChangesAsync();
        var service = new UserAccountService(db, new PasswordHasher<User>());

        var created = await service.CreateAsync(actor.Id, new CreateUserRequest(
            "Sales User", "sales@example.test", "Very-Strong-Password-2026",
            UserDepartments.Sales, UserProfiles.Commercial), CancellationToken.None);

        var user = await db.Users.SingleAsync(item => item.Id == created.Id);
        Assert.False(user.IsGlobalMaster);

        await service.UpdateAsync(actor.Id, actor.IsGlobalMaster, user.Id, new UpdateUserRequest(
            user.Name, user.Email, UserDepartments.Admin, UserProfiles.Administrator,
            IsActive: true, Password: null), CancellationToken.None);

        Assert.False(user.IsGlobalMaster);
    }

    [Fact]
    public void Session_claim_comes_from_the_persisted_master_flag()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Auth:JwtSigningKey"] = "test-signing-key-with-at-least-32-utf8-bytes"
            })
            .Build();
        var sessions = new JwtSessionService(configuration);
        var master = new User
        {
            Name = "Initial Admin",
            Email = "admin@example.test",
            PasswordHash = "hash",
            Department = UserDepartments.Admin,
            Profile = UserProfiles.Administrator,
            IsGlobalMaster = true
        };
        var regular = new User
        {
            Name = "Regular Admin",
            Email = "regular@example.test",
            PasswordHash = "hash",
            Department = UserDepartments.Admin,
            Profile = UserProfiles.Administrator
        };

        Assert.Equal("true", sessions.CreatePrincipal(master).FindFirst(JwtSessionService.GlobalMasterClaim)?.Value);
        Assert.Equal("false", sessions.CreatePrincipal(regular).FindFirst(JwtSessionService.GlobalMasterClaim)?.Value);
        var token = new JwtSecurityTokenHandler().ReadJwtToken(sessions.CreateToken(master, DateTimeOffset.UtcNow));
        Assert.Equal("true", token.Claims.Single(claim => claim.Type == JwtSessionService.GlobalMasterClaim).Value);
    }
}
