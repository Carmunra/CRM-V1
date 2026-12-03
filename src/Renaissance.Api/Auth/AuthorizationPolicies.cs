using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;

namespace Renaissance.Api.Auth;

public static class AuthorizationPolicies
{
    public const string Sales = "sales";
    public const string CommercialManager = "commercial-manager";
    public const string Administrator = "administrator";
    public const string CompanySettingsRead = "company-settings-read";

    public static void AddCrmPolicies(AuthorizationOptions options)
    {
        options.AddPolicy(Sales, policy => policy.RequireAuthenticatedUser()
            .RequireAssertion(context => IsGlobalMaster(context.User) ||
                context.User.HasClaim(JwtSessionService.DepartmentClaim, UserDepartments.Sales)));
        options.AddPolicy(CommercialManager, policy => policy.RequireAuthenticatedUser()
            .RequireAssertion(context => IsGlobalMaster(context.User) ||
                (context.User.HasClaim(JwtSessionService.DepartmentClaim, UserDepartments.Sales) &&
                 context.User.HasClaim(JwtSessionService.ProfileClaim, UserProfiles.CommercialManager))));
        options.AddPolicy(Administrator, policy => policy.RequireAuthenticatedUser()
            .RequireAssertion(context => IsGlobalMaster(context.User) ||
                (context.User.HasClaim(JwtSessionService.DepartmentClaim, UserDepartments.Admin) &&
                 context.User.HasClaim(JwtSessionService.ProfileClaim, UserProfiles.Administrator))));
        options.AddPolicy(CompanySettingsRead, policy => policy.RequireAuthenticatedUser()
            .RequireAssertion(context => IsGlobalMaster(context.User) ||
                context.User.HasClaim(JwtSessionService.DepartmentClaim, UserDepartments.Sales) ||
                (context.User.HasClaim(JwtSessionService.DepartmentClaim, UserDepartments.Admin) &&
                 context.User.HasClaim(JwtSessionService.ProfileClaim, UserProfiles.Administrator))));
    }

    public static bool CanViewAllCommercialData(ClaimsPrincipal user) =>
        IsGlobalMaster(user) ||
        (user.HasClaim(JwtSessionService.DepartmentClaim, UserDepartments.Sales) &&
         user.HasClaim(JwtSessionService.ProfileClaim, UserProfiles.CommercialManager));

    private static bool IsGlobalMaster(ClaimsPrincipal user) =>
        user.HasClaim(JwtSessionService.GlobalMasterClaim, "true");
}
