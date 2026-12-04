using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;

namespace Renaissance.Api.Auth;

public static class AuthorizationPolicies
{
    public const string Sales = "sales";
    public const string CommercialManager = "commercial-manager";
    public const string Logistics = "logistics";
    public const string CatalogRead = "catalog-read";
    public const string PaymentRelease = "payment-release";
    public const string LogisticsAlertsRead = "logistics-alerts-read";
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
        options.AddPolicy(Logistics, policy => policy.RequireAuthenticatedUser()
            .RequireAssertion(context => IsGlobalMaster(context.User) ||
                (context.User.HasClaim(JwtSessionService.DepartmentClaim, UserDepartments.Logistics) &&
                 context.User.HasClaim(JwtSessionService.ProfileClaim, UserProfiles.Logistics))));
        options.AddPolicy(CatalogRead, policy => policy.RequireAuthenticatedUser()
            .RequireAssertion(context => IsGlobalMaster(context.User) ||
                context.User.HasClaim(JwtSessionService.DepartmentClaim, UserDepartments.Sales) ||
                (context.User.HasClaim(JwtSessionService.DepartmentClaim, UserDepartments.Logistics) &&
                 context.User.HasClaim(JwtSessionService.ProfileClaim, UserProfiles.Logistics))));
        options.AddPolicy(PaymentRelease, policy => policy.RequireAuthenticatedUser()
            .RequireAssertion(context => IsGlobalMaster(context.User) ||
                (context.User.HasClaim(JwtSessionService.DepartmentClaim, UserDepartments.Admin) &&
                 context.User.HasClaim(JwtSessionService.ProfileClaim, UserProfiles.Administrator)) ||
                (context.User.HasClaim(JwtSessionService.DepartmentClaim, UserDepartments.Finance) &&
                 context.User.HasClaim(JwtSessionService.ProfileClaim, UserProfiles.Finance))));
        options.AddPolicy(LogisticsAlertsRead, policy => policy.RequireAuthenticatedUser()
            .RequireAssertion(context => IsGlobalMaster(context.User) ||
                (context.User.HasClaim(JwtSessionService.DepartmentClaim, UserDepartments.Logistics) &&
                 context.User.HasClaim(JwtSessionService.ProfileClaim, UserProfiles.Logistics)) ||
                (context.User.HasClaim(JwtSessionService.DepartmentClaim, UserDepartments.Admin) &&
                 context.User.HasClaim(JwtSessionService.ProfileClaim, UserProfiles.Administrator)) ||
                (context.User.HasClaim(JwtSessionService.DepartmentClaim, UserDepartments.Finance) &&
                 context.User.HasClaim(JwtSessionService.ProfileClaim, UserProfiles.Finance))));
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
