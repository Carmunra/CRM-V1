using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Renaissance.Api.Ai;
using Renaissance.Api.Auth;
using Renaissance.Api.Catalog;
using Renaissance.Api.Clients;
using Renaissance.Api.Company;
using Renaissance.Api.Data;
using Renaissance.Api.Documents;
using Renaissance.Api.Gamification;
using Renaissance.Api.Logistics;
using Renaissance.Api.Opportunities;
using Renaissance.Api.Proposals;
using Renaissance.Api.Reports;
using Renaissance.Api.Scripts;
using Renaissance.Api.Tasks;
using Renaissance.Api.WhatsApp;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(kestrel =>
{
    kestrel.AddServerHeader = false;
    kestrel.Limits.MaxRequestBodySize = 512 * 1024;
});
var connectionString = DatabaseConnectionString.Resolve(builder.Configuration);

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
builder.Services.AddScoped<BrandResolver>();
builder.Services.AddScoped<ProposalService>();
builder.Services.AddScoped<GamificationService>();
builder.Services.AddScoped<LogisticsService>();
builder.Services.AddScoped<LogisticsQuoteService>();
builder.Services.AddScoped<LogisticsOrderService>();
builder.Services.AddScoped<SalesScriptService>();
builder.Services.AddScoped<SellerTasksService>();
builder.Services.AddScoped<CommercialReportService>();
builder.Services.AddScoped<CommercialDocumentService>();
builder.Services.AddHttpClient("EvolutionApi");
builder.Services.AddHttpClient("GeminiApi", client => client.Timeout = TimeSpan.FromSeconds(45));
builder.Services.AddSingleton<IGeminiClient, GeminiHttpClient>();
builder.Services.AddScoped<CrmAiService>();
builder.Services.AddSingleton<IWhatsAppGateway, EvolutionWhatsAppClient>();
builder.Services.AddScoped<WhatsAppAutomationService>();
builder.Services.AddHostedService<DailyProspectDigestWorker>();
builder.Services.AddScoped<AdminBootstrapper>();
builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = builder.Configuration.GetValue<int?>("Security:ForwardLimit") ?? 1;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});
builder.Services.AddSingleton<IXmlRepository, DbDataProtectionXmlRepository>();
builder.Services.AddDataProtection()
    .SetApplicationName("Renaissance.Crm");
builder.Services.AddOptions<KeyManagementOptions>()
    .Configure<IXmlRepository>((options, repository) => options.XmlRepository = repository);
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";
    options.Cookie.Name = "crm_csrf";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
});
var loginPermitLimit = builder.Configuration.GetValue<int?>("Security:LoginRateLimitPermitLimit") ?? 10;
var loginCsrfPermitLimit = builder.Configuration.GetValue<int?>("Security:LoginCsrfRateLimitPermitLimit") ?? 30;
var pdfPermitLimit = builder.Configuration.GetValue<int?>("Security:PdfRateLimitPermitLimit") ?? 30;
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            context.HttpContext.Response.Headers.RetryAfter =
                Math.Ceiling(retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
        }

        await context.HttpContext.Response.WriteAsJsonAsync(
            new { error = "Muitas tentativas. Aguarde antes de tentar novamente." },
            cancellationToken);
    };

    options.AddPolicy("login", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = loginPermitLimit,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));

    options.AddPolicy("login-csrf", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = loginCsrfPermitLimit,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));

    options.AddPolicy("pdf-render", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.User.FindFirstValue(JwtRegisteredClaimNames.Sub)
                ?? httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = pdfPermitLimit,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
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

app.UseForwardedHeaders();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler(errorApp => errorApp.Run(async context =>
    {
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new { error = "Erro interno no servidor." });
    }));
    app.UseHsts();
}
app.Use(async (context, next) =>
{
    context.Response.OnStarting(() =>
    {
        var headers = context.Response.Headers;
        headers.TryAdd("X-Content-Type-Options", "nosniff");
        headers.TryAdd("X-Frame-Options", "DENY");
        headers.TryAdd("Referrer-Policy", "strict-origin-when-cross-origin");
        headers.TryAdd("Permissions-Policy", "camera=(), microphone=(), geolocation=()");
        headers.TryAdd("Cross-Origin-Opener-Policy", "same-origin");
        headers.TryAdd("Cross-Origin-Resource-Policy", "same-origin");
        headers.TryAdd("Content-Security-Policy",
            "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; " +
            "img-src 'self' data: https:; font-src 'self' data:; connect-src 'self'; " +
            "frame-ancestors 'none'; base-uri 'self'; form-action 'self'; object-src 'none'");
        if (context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase))
        {
            headers.CacheControl = "no-store";
            headers.Pragma = "no-cache";
        }

        return Task.CompletedTask;
    });

    await next(context);
});

app.UseDefaultFiles();
app.UseStaticFiles();
app.UseRateLimiter();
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
        var globalMasterClaim = context.User.FindFirstValue(JwtSessionService.GlobalMasterClaim);
        var securityStamp = context.User.FindFirstValue(JwtSessionService.SecurityStampClaim);
        var hasValidGlobalMaster = bool.TryParse(globalMasterClaim, out var isGlobalMaster);
        if (!Guid.TryParse(subject, out var userId) ||
            !hasValidGlobalMaster ||
            string.IsNullOrWhiteSpace(securityStamp) ||
            !UserProfilePolicy.IsValidCombination(department ?? string.Empty, profile ?? string.Empty))
        {
            context.User = new ClaimsPrincipal(new ClaimsIdentity());
        }
        else
        {
            var db = context.RequestServices.GetRequiredService<CrmDbContext>();
            var isActive = await db.Users.AsNoTracking().AnyAsync(user => user.Id == userId && user.IsActive &&
                user.Department == department && user.Profile == profile &&
                user.IsGlobalMaster == isGlobalMaster && user.SecurityStamp == securityStamp,
                context.RequestAborted);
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

app.MapGet("/api/health", async (BrandResolver brandResolver, CancellationToken cancellationToken) =>
{
    var brand = await brandResolver.ResolveAsync(cancellationToken);
    return Results.Ok(new
    {
        status = "ok",
        application = $"{brand.BrandName} CRM"
    });
});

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
app.MapGamificationEndpoints();
app.MapWhatsAppAndOrderEndpoints();
app.MapLogisticsEndpoints();
app.MapSalesScriptEndpoints();
app.MapSellerTasksEndpoints();
app.MapCommercialReportEndpoints();
app.MapCommercialDocumentEndpoints();
app.MapCrmAiEndpoints();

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

var autoMigrate = app.Configuration.GetValue<bool>("Database:AutoMigrate");
var bootstrapName = app.Configuration["BootstrapAdmin:Name"];
var bootstrapEmail = app.Configuration["BootstrapAdmin:Email"];
var bootstrapPassword = app.Configuration["BootstrapAdmin:Password"];
var hasEnvBootstrap = !string.IsNullOrWhiteSpace(bootstrapName) &&
    !string.IsNullOrWhiteSpace(bootstrapEmail) &&
    !string.IsNullOrWhiteSpace(bootstrapPassword);

if (autoMigrate || hasEnvBootstrap)
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<CrmDbContext>();
    if (autoMigrate && db.Database.IsRelational())
    {
        await db.Database.MigrateAsync();
    }

    if (hasEnvBootstrap)
    {
        try
        {
            await scope.ServiceProvider.GetRequiredService<AdminBootstrapper>()
                .CreateFirstAdminAsync(bootstrapName!, bootstrapEmail!, bootstrapPassword!);
            app.Logger.LogInformation(
                "Initial global master administrator created from BootstrapAdmin environment variables. Remove BootstrapAdmin__Password after verifying login.");
        }
        catch (UserAccountConflictException)
        {
            app.Logger.LogInformation("BootstrapAdmin skipped because at least one user already exists.");
        }
    }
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
