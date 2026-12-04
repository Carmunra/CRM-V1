using Microsoft.EntityFrameworkCore;
using Renaissance.Api.Data;
using Renaissance.Api.Auth;

namespace Renaissance.Api.Tests;

public sealed class UserProfileTests
{
    [Theory]
    [InlineData(UserDepartments.Sales, UserProfiles.Commercial, true)]
    [InlineData(UserDepartments.Sales, UserProfiles.CommercialManager, true)]
    [InlineData(UserDepartments.Admin, UserProfiles.Administrator, true)]
    [InlineData(UserDepartments.Logistics, UserProfiles.Logistics, true)]
    [InlineData(UserDepartments.Finance, UserProfiles.Finance, true)]
    [InlineData(UserDepartments.Finance, UserProfiles.Commercial, false)]
    [InlineData(UserDepartments.Logistics, UserProfiles.Finance, false)]
    [InlineData(UserDepartments.Logistics, UserProfiles.Commercial, false)]
    [InlineData(UserDepartments.Sales, UserProfiles.Logistics, false)]
    [InlineData(UserDepartments.Sales, UserProfiles.Administrator, false)]
    [InlineData(UserDepartments.Admin, UserProfiles.CommercialManager, false)]
    [InlineData("RH", UserProfiles.Administrator, false)]
    public void Department_and_profile_combinations_are_explicitly_validated(
        string department,
        string profile,
        bool expected)
    {
        Assert.Equal(expected, UserProfilePolicy.IsValidCombination(department, profile));
    }

    [Fact]
    public void Profile_is_persisted_in_the_core_users_table()
    {
        var options = new DbContextOptionsBuilder<CrmDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var db = new CrmDbContext(options);

        var profile = db.Model.FindEntityType(typeof(User))!.FindProperty(nameof(User.Profile));

        Assert.NotNull(profile);
        Assert.Equal("perfil", profile!.GetColumnName());
    }

    [Fact]
    public void Global_master_flag_is_persisted_and_unique()
    {
        var options = new DbContextOptionsBuilder<CrmDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var db = new CrmDbContext(options);
        var userEntity = db.Model.FindEntityType(typeof(User))!;
        var master = userEntity.FindProperty("IsGlobalMaster");

        Assert.NotNull(master);
        Assert.Equal("master_global", master!.GetColumnName());
        Assert.False(master.IsNullable);

        var masterIndex = Assert.Single(userEntity.GetIndexes(),
            index => index.Properties.Any(property => property.Name == "IsGlobalMaster"));
        Assert.True(masterIndex.IsUnique);
        Assert.Equal("master_global = TRUE", masterIndex.GetFilter());
    }
}
