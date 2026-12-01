using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Renaissance.Api.Data;

namespace Renaissance.Api.Auth;

public sealed class JwtSessionService
{
    public const string CookieName = "crm_session";
    public const string Issuer = "Renaissance.Crm";
    public const string Audience = "Renaissance.Crm.Api";
    public const string DepartmentClaim = "department";
    public const string ProfileClaim = "profile";
    public const string GlobalMasterClaim = "global_master";
    public const string SecurityStampClaim = "security_stamp";

    private readonly SigningCredentials _signingCredentials;

    public JwtSessionService(IConfiguration configuration)
    {
        var key = configuration["Auth:JwtSigningKey"] ?? configuration["CRM_JWT_SIGNING_KEY"];
        if (string.IsNullOrWhiteSpace(key) || Encoding.UTF8.GetByteCount(key) < 32)
        {
            throw new InvalidOperationException("Configure Auth:JwtSigningKey with at least 32 UTF-8 bytes.");
        }

        _signingCredentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
            SecurityAlgorithms.HmacSha256);
    }

    public string CreateToken(User user, DateTimeOffset now)
    {
        var claims = CreateClaims(user);
        var token = new JwtSecurityToken(
            issuer: Issuer,
            audience: Audience,
            claims: claims,
            notBefore: now.UtcDateTime,
            expires: now.AddHours(8).UtcDateTime,
            signingCredentials: _signingCredentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public ClaimsPrincipal CreatePrincipal(User user) => new(new ClaimsIdentity(
        CreateClaims(user),
        JwtBearerDefaults.AuthenticationScheme,
        ClaimTypes.Name,
        ProfileClaim));

    private static Claim[] CreateClaims(User user) =>
    [
        new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
        new Claim(ClaimTypes.Name, user.Name),
        new Claim(ClaimTypes.Email, user.Email),
        new Claim(DepartmentClaim, user.Department),
        new Claim(ProfileClaim, user.Profile),
        new Claim(GlobalMasterClaim, user.IsGlobalMaster ? "true" : "false"),
        new Claim(SecurityStampClaim, user.SecurityStamp)
    ];
}
