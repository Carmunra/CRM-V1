namespace Renaissance.Api.Auth;

public static class UserDepartments
{
    public const string Sales = "VENDAS";
    public const string Logistics = "LOGISTICA";
    public const string Finance = "FINANCEIRO";
    public const string Admin = "ADM";
}

public static class UserProfiles
{
    public const string Commercial = "COMERCIAL";
    public const string CommercialManager = "GERENTE_COMERCIAL";
    public const string Logistics = "LOGISTICA";
    public const string Finance = "FINANCEIRO";
    public const string Administrator = "ADMINISTRATIVO";
}

public static class UserProfilePolicy
{
    public static bool IsValidCombination(string department, string profile) =>
        (department, profile) switch
        {
            (UserDepartments.Sales, UserProfiles.Commercial) => true,
            (UserDepartments.Sales, UserProfiles.CommercialManager) => true,
            (UserDepartments.Logistics, UserProfiles.Logistics) => true,
            (UserDepartments.Finance, UserProfiles.Finance) => true,
            (UserDepartments.Admin, UserProfiles.Administrator) => true,
            _ => false
        };
}
