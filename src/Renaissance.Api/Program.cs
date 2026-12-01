using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Renaissance.Api.Auth;
using Renaissance.Api.Catalog;
using Renaissance.Api.Clients;
using Renaissance.Api.Company;
using Renaissance.Api.Data;
using Renaissance.Api.Opportunities;
using Renaissance.Api.Proposals;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is required.");

builder.Services.AddDbContext<CrmDbContext>(options =>
    options.UseNpgsql(connectionString, postgres =>
        postgres.MigrationsHistoryTable("__efmigrationshistory", "core")));
builder.Services.AddScoped<IDatabaseReadiness, DatabaseReadiness>();
builder.Services.AddScoped<IAuditLogRepository, AuditLogRepository>();
builder.Services.AddScoped<UserAccountService>();
builder.Services.AddScoped<ClientService>();
builder.Services.AddScoped<OpportunityService>();
builder.Services.AddScoped<CatalogService>();
builder.Services.AddScoped<CompanySettingsService>();
builder.Services.AddScoped<ProposalService>();
builder.Services.AddScoped<AdminBootstrapper>();
builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";
    options.Cookie.Name = "crm_csrf";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
});

var jwtSigningKey = builder.Configuration["Auth:JwtSigningKey"] ?? builder.Configuration["CRM_JWT_SIGNING_KEY"];
if (string.IsNullOrWhiteSpace(jwtSigningKey) || Encoding.UTF8.GetByteCount(jwtSigningKey) < 32)
{
    throw new InvalidOperationException("Set Auth:JwtSigningKey (or CRM_JWT_SIGNING_KEY) to at least 32 UTF-8 bytes.");
}

var sessions = new JwtSessionService(builder.Configuration);
builder.Services.AddSingleton(sessions);
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = JwtSessionService.Issuer,
            ValidateAudience = true,
            ValidAudience = JwtSessionService.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSigningKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,
            NameClaimType = ClaimTypes.Name,
            RoleClaimType = JwtSessionService.ProfileClaim
        };
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                context.Token = context.Request.Cookies[JwtSessionService.CookieName];
                return Task.CompletedTask;
            }
        };
    });
builder.Services.AddAuthorization(AuthorizationPolicies.AddCrmPolicies);

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.Use(async (context, next) =>
{
    if (context.User.Identity?.IsAuthenticated == true ||
        (HttpMethods.IsPost(context.Request.Method) &&
         context.Request.Path.Equals("/api/auth/login", StringComparison.OrdinalIgnoreCase)))
    {
        var subject = context.User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        var department = context.User.FindFirstValue(JwtSessionService.DepartmentClaim);
        var profile = context.User.FindFirstValue(JwtSessionService.ProfileClaim);
        if (!Guid.TryParse(subject, out var userId) ||
            !UserProfilePolicy.IsValidCombination(department ?? string.Empty, profile ?? string.Empty))
        {
            context.User = new ClaimsPrincipal(new ClaimsIdentity());
        }
        else
        {
            var db = context.RequestServices.GetRequiredService<CrmDbContext>();
            var isActive = await db.Users.AsNoTracking().AnyAsync(user => user.Id == userId && user.IsActive &&
                user.Department == department && user.Profile == profile, context.RequestAborted);
            if (!isActive)
            {
                context.User = new ClaimsPrincipal(new ClaimsIdentity());
            }
        }

        var isUnsafeMethod = !HttpMethods.IsGet(context.Request.Method) &&
            !HttpMethods.IsHead(context.Request.Method) && !HttpMethods.IsOptions(context.Request.Method);
        var loginPost = HttpMethods.IsPost(context.Request.Method) &&
            context.Request.Path.Equals("/api/auth/login", StringComparison.OrdinalIgnoreCase);
        if ((context.User.Identity?.IsAuthenticated == true && isUnsafeMethod) || loginPost)
        {
            try
            {
                await context.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(context);
            }
            catch (AntiforgeryValidationException)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(new { error = "Invalid CSRF token." });
                return;
            }
        }
    }

    await next(context);
});
app.UseAuthorization();

app.MapGet("/api/health", () => Results.Ok(new
{
    status = "ok",
    application = "Renaissance CRM"
}));

app.MapGet("/api/ready", async (IDatabaseReadiness database, CancellationToken cancellationToken) =>
{
    var isAvailable = await database.CanConnectAsync(cancellationToken);
    return DatabaseReadinessResult.Create(isAvailable);
});

app.MapCrmAuthEndpoints();
app.MapClientEndpoints();
app.MapOpportunityEndpoints();
app.MapCatalogEndpoints();
app.MapCompanySettingsEndpoints();
app.MapProposalEndpoints();

if (args.Contains("--bootstrap-admin", StringComparer.Ordinal))
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<CrmDbContext>();
    await db.Database.MigrateAsync();
    Console.Write("Nome do administrador: ");
    var name = Console.ReadLine() ?? string.Empty;
    Console.Write("E-mail do administrador: ");
    var email = Console.ReadLine() ?? string.Empty;
    Console.Write("Senha (mínimo 12 caracteres): ");
    var password = ReadSecret();
    await scope.ServiceProvider.GetRequiredService<AdminBootstrapper>()
        .CreateFirstAdminAsync(name, email, password);
    Console.WriteLine("Conta administrativa inicial criada.");
    return;
}

app.MapFallbackToFile("index.html");
app.Run();

static string ReadSecret()
{
    var password = new StringBuilder();
    while (true)
    {
        var key = Console.ReadKey(intercept: true);
        if (key.Key == ConsoleKey.Enter)
        {
            Console.WriteLine();
            return password.ToString();
        }
        if (key.Key == ConsoleKey.Backspace)
        {
            if (password.Length > 0) password.Length--;
            continue;
        }
        if (!char.IsControl(key.KeyChar)) password.Append(key.KeyChar);
    }
}

public partial class Program { }
