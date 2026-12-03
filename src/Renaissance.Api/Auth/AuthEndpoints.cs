using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Renaissance.Api.Data;

namespace Renaissance.Api.Auth;

public static class AuthEndpoints
{
    public static void MapCrmAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/auth/login-csrf", (IAntiforgery antiforgery, HttpContext context) =>
            Results.Ok(new { csrfToken = antiforgery.GetAndStoreTokens(context).RequestToken }))
            .AllowAnonymous()
            .RequireRateLimiting("login-csrf");

        endpoints.MapPost("/api/auth/login", async (
            LoginRequest request,
            UserAccountService accounts,
            JwtSessionService sessions,
            IAntiforgery antiforgery,
            IHostEnvironment environment,
            HttpContext context,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrEmpty(request.Password))
            {
                return Results.Unauthorized();
            }

            var user = await accounts.AuthenticateAsync(request.Email, request.Password, cancellationToken);
            if (user is null)
            {
                return Results.Unauthorized();
            }

            var now = DateTimeOffset.UtcNow;
            var requireSecureCookie = !environment.IsDevelopment() || context.Request.IsHttps;
            context.Response.Cookies.Append(JwtSessionService.CookieName, sessions.CreateToken(user, now), new CookieOptions
            {
                HttpOnly = true,
                Secure = requireSecureCookie,
                SameSite = SameSiteMode.Strict,
                Path = "/",
                Expires = now.AddHours(8)
            });
            context.User = sessions.CreatePrincipal(user);
            var csrf = antiforgery.GetAndStoreTokens(context).RequestToken;
            return Results.Ok(new
            {
                user = new UserSummary(user.Id, user.Name, user.Email, user.Department, user.Profile, user.IsActive, user.IsGlobalMaster, user.CreatedAt),
                csrfToken = csrf
            });
        }).AllowAnonymous().RequireRateLimiting("login");

        endpoints.MapPost("/api/auth/logout", async (
            UserAccountService accounts,
            ClaimsPrincipal actor,
            IHostEnvironment environment,
            HttpContext context,
            CancellationToken cancellationToken) =>
        {
            await accounts.RevokeSessionsAsync(GetActorId(actor), cancellationToken);
            context.Response.Cookies.Delete(JwtSessionService.CookieName, new CookieOptions
            {
                HttpOnly = true,
                Secure = !environment.IsDevelopment() || context.Request.IsHttps,
                SameSite = SameSiteMode.Strict,
                Path = "/"
            });
            return Results.NoContent();
        }).RequireAuthorization();

        endpoints.MapGet("/api/auth/me", (ClaimsPrincipal user) => Results.Ok(new
        {
            id = user.FindFirstValue(JwtRegisteredClaimNames.Sub),
            name = user.FindFirstValue(ClaimTypes.Name),
            email = user.FindFirstValue(ClaimTypes.Email),
            department = user.FindFirstValue(JwtSessionService.DepartmentClaim),
            profile = user.FindFirstValue(JwtSessionService.ProfileClaim),
            isGlobalMaster = user.FindFirstValue(JwtSessionService.GlobalMasterClaim) == "true"
        })).RequireAuthorization();

        endpoints.MapGet("/api/auth/csrf", (IAntiforgery antiforgery, HttpContext context) =>
            Results.Ok(new { csrfToken = antiforgery.GetAndStoreTokens(context).RequestToken }))
            .RequireAuthorization();

        var adminUsers = endpoints.MapGroup("/api/admin/users")
            .RequireAuthorization(AuthorizationPolicies.Administrator);

        adminUsers.MapGet("/", async (UserAccountService accounts, CancellationToken cancellationToken) =>
            Results.Ok(await accounts.ListAsync(cancellationToken)));

        adminUsers.MapPost("/", async (
            CreateUserRequest request,
            UserAccountService accounts,
            ClaimsPrincipal actor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var created = await accounts.CreateAsync(GetActorId(actor), request, cancellationToken);
                return Results.Created($"/api/admin/users/{created.Id}", created);
            }
            catch (UserAccountValidationException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
            catch (UserAccountConflictException exception)
            {
                return Results.Conflict(new { error = exception.Message });
            }
            catch (DbUpdateException)
            {
                return Results.Conflict(new { error = "A user with this email already exists." });
            }
        });

        adminUsers.MapPut("/{id:guid}", async (
            Guid id,
            UpdateUserRequest request,
            UserAccountService accounts,
            ClaimsPrincipal actor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var actorIsMaster = actor.HasClaim(JwtSessionService.GlobalMasterClaim, "true");
                var updated = await accounts.UpdateAsync(GetActorId(actor), actorIsMaster, id, request, cancellationToken);
                return updated is null ? Results.NotFound() : Results.Ok(updated);
            }
            catch (UnauthorizedAccessException)
            {
                return Results.Forbid();
            }
            catch (UserAccountValidationException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
            catch (UserAccountConflictException exception)
            {
                return Results.Conflict(new { error = exception.Message });
            }
            catch (DbUpdateException)
            {
                return Results.Conflict(new { error = "A user with this email already exists." });
            }
        });
    }

    private static Guid GetActorId(ClaimsPrincipal actor) =>
        Guid.Parse(actor.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
}
