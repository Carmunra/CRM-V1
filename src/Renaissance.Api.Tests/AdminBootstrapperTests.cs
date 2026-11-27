using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Renaissance.Api.Auth;
using Renaissance.Api.Data;

namespace Renaissance.Api.Tests;

public sealed class AdminBootstrapperTests
{
    [Fact]
    public async Task Bootstrap_creates_only_the_first_administrator_with_a_hashed_password()
    {
        var options = new DbContextOptionsBuilder<CrmDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var db = new CrmDbContext(options);
        var bootstrapper = new AdminBootstrapper(db, new PasswordHasher<User>());

        await bootstrapper.CreateFirstAdminAsync("Initial Admin", "Admin@Example.test", "Very-Strong-Password-2026");

        var admin = Assert.Single(await db.Users.ToListAsync());
        Assert.Equal(UserDepartments.Admin, admin.Department);
        Assert.Equal(UserProfiles.Administrator, admin.Profile);
        Assert.True(admin.IsGlobalMaster);
        Assert.Equal("admin@example.test", admin.Email);
        Assert.NotEqual("Very-Strong-Password-2026", admin.PasswordHash);
        await Assert.ThrowsAsync<UserAccountConflictException>(() =>
            bootstrapper.CreateFirstAdminAsync("Another Admin", "other@example.test", "Another-Strong-Password-2026"));
    }
}
