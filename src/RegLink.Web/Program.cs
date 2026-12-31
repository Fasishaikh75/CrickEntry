using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using RegLink.Application.Common;
using RegLink.Application.Services;
using RegLink.Domain.Enums;
using RegLink.Domain.Helpers;
using RegLink.Infrastructure;
using RegLink.Infrastructure.Persistence;
using RegLink.Web.Middleware;
using Serilog;
using Serilog.Events;

var builder = WebApplication.CreateBuilder(args);

// Allow flat environment variable overrides per hosting spec.
var envUploadDir = Environment.GetEnvironmentVariable("UPLOAD_DIR");
var envLogDir = Environment.GetEnvironmentVariable("LOG_DIR");
var envDpKeysDir = Environment.GetEnvironmentVariable("DP_KEYS_DIR");

if (!string.IsNullOrWhiteSpace(envUploadDir))
{
    builder.Configuration["Storage:UploadDir"] = envUploadDir;
}
if (!string.IsNullOrWhiteSpace(envDpKeysDir))
{
    builder.Configuration["Storage:DataProtectionKeysDir"] = envDpKeysDir;
}
if (!string.IsNullOrWhiteSpace(envLogDir))
{
    builder.Configuration["Logging:LogDir"] = envLogDir;
}

// Configure Serilog rolling file logging.
var logDir = builder.Configuration["Logging:LogDir"];
if (string.IsNullOrWhiteSpace(logDir))
{
    logDir = Path.Combine(builder.Environment.ContentRootPath, "..", "reglink_data", "logs");
}
Directory.CreateDirectory(logDir);

builder.Host.UseSerilog((ctx, services, cfg) =>
{
    cfg.MinimumLevel.Information()
       .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
       .MinimumLevel.Override("Microsoft.EntityFrameworkCore.Database.Command",
           ctx.HostingEnvironment.IsDevelopment() ? LogEventLevel.Information : LogEventLevel.Warning)
       .Enrich.FromLogContext()
       .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture)
       .WriteTo.File(
           path: Path.Combine(logDir, "reglink-.log"),
           rollingInterval: RollingInterval.Day,
           retainedFileCountLimit: 30,
           shared: true,
           formatProvider: CultureInfo.InvariantCulture,
           outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {Message:lj}{NewLine}{Exception}");
});

// Bind options.
builder.Services.Configure<StorageOptions>(builder.Configuration.GetSection(StorageOptions.SectionName));
builder.Services.Configure<SecurityOptions>(builder.Configuration.GetSection(SecurityOptions.SectionName));
builder.Services.Configure<RegistrationOptions>(builder.Configuration.GetSection(RegistrationOptions.SectionName));
builder.Services.Configure<SeedAdminOptions>(builder.Configuration.GetSection(SeedAdminOptions.SectionName));
builder.Services.Configure<TurnstileOptions>(builder.Configuration.GetSection(TurnstileOptions.SectionName));

// Guard UPLOAD_DIR & IpHashSalt in Production.
var configuredUploadDir = builder.Configuration["Storage:UploadDir"] ?? string.Empty;
if (builder.Environment.IsProduction())
{
    if (string.IsNullOrWhiteSpace(configuredUploadDir))
    {
        throw new InvalidOperationException("Storage:UploadDir (or UPLOAD_DIR env var) must be configured in Production.");
    }

    var fullUpload = Path.GetFullPath(configuredUploadDir);
    var webRoot = Path.GetFullPath(builder.Environment.WebRootPath ?? Path.Combine(builder.Environment.ContentRootPath, "wwwroot"));
    if (fullUpload.StartsWith(webRoot, StringComparison.OrdinalIgnoreCase))
    {
        throw new InvalidOperationException("Storage:UploadDir MUST be outside wwwroot.");
    }

    var salt = builder.Configuration["Security:IpHashSalt"] ?? string.Empty;
    if (salt.Length < 16)
    {
        throw new InvalidOperationException("Security:IpHashSalt must be at least 16 characters in Production.");
    }
}

// Persist Data Protection keys so cookies, antiforgery, and signed tokens survive IIS app pool recycles.
var dpKeysDir = builder.Configuration["Storage:DataProtectionKeysDir"];
var dpBuilder = builder.Services.AddDataProtection()
    .SetApplicationName("RegLink");
if (!string.IsNullOrWhiteSpace(dpKeysDir))
{
    Directory.CreateDirectory(dpKeysDir);
    dpBuilder.PersistKeysToFileSystem(new DirectoryInfo(dpKeysDir));
}

// Upload request limits (12 MB ceiling).
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 12 * 1024 * 1024;
    options.AddServerHeader = false;
});
builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = 12 * 1024 * 1024;
});

// Infrastructure (EF Core SQL Server 2019 compat, auth, audit, seeding).
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddSingleton<IFormTokenService, RegLink.Web.Security.FormTokenService>();
builder.Services.AddHttpClient("Turnstile", c => c.Timeout = TimeSpan.FromSeconds(6));
builder.Services.AddSingleton<ITurnstileVerifier, RegLink.Web.Security.TurnstileVerifier>();
builder.Services.AddLocalization(options => options.ResourcesPath = "Resources");

// Built-in ASP.NET Core rate limiter (per IP for login, per IP + slug for public form POST).
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddPolicy("login", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));

    options.AddPolicy("public-submit", httpContext =>
    {
        var ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var slug = httpContext.Request.RouteValues["slug"]?.ToString() ?? "none";
        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: $"{ip}|{slug}",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 8,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
    });

    options.AddPolicy("track-status", httpContext =>
    {
        var ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: $"track|{ip}",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 12,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
    });
});

// Cookie authentication (no ASP.NET Identity schema).
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "RegLink.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
        options.LoginPath = "/Admin/Account/Login";
        options.LogoutPath = "/Admin/Account/Logout";
        options.AccessDeniedPath = "/Admin/Account/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
        options.Events = new CookieAuthenticationEvents
        {
            OnValidatePrincipal = async context =>
            {
                var idClaim = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                if (!int.TryParse(idClaim, out var adminId))
                {
                    context.RejectPrincipal();
                    await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                    return;
                }

                var authService = context.HttpContext.RequestServices.GetRequiredService<IAuthService>();
                var isActive = await authService.IsUserActiveAsync(adminId, context.HttpContext.RequestAborted);
                if (!isActive)
                {
                    context.RejectPrincipal();
                    await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                }
            }
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", policy => policy.RequireRole(UserRoleValues.Admin));
    options.AddPolicy("AdminOrStaff", policy => policy.RequireRole(UserRoleValues.Admin, UserRoleValues.Staff));
});

builder.Services.AddAntiforgery(options =>
{
    options.Cookie.Name = "RegLink.Csrf";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
});

builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
});

builder.Services.AddHealthChecks()
    .AddDbContextCheck<RegLinkDbContext>("database", failureStatus: HealthStatus.Unhealthy);

var app = builder.Build();

// Ensure initial admin is seeded safely when DB is migrated and empty.
try
{
    using var scope = app.Services.CreateScope();
    var seeder = scope.ServiceProvider.GetRequiredService<DbSeeder>();
    await seeder.SeedAdminIfEmptyAsync();
}
catch (Exception ex)
{
    Log.Warning(ex, "Startup admin seeding skipped (ensure database exists and migrations are applied).");
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error");
    app.UseHsts();
}
else
{
    app.UseExceptionHandler("/error");
}

app.UseStatusCodePagesWithReExecute("/error/{0}");
app.UseHttpsRedirection();

var turnstileEnabled = builder.Configuration.GetValue<bool>("Turnstile:Enabled");
var turnstileScript = turnstileEnabled ? " https://challenges.cloudflare.com" : "";
var turnstileFrame = turnstileEnabled ? " https://challenges.cloudflare.com" : "";

// Baseline security headers.
app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = "DENY";
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    headers["Permissions-Policy"] = "camera=(self), geolocation=(), microphone=()";
    headers["Content-Security-Policy"] =
        "default-src 'self'; " +
        "img-src 'self' data: blob:; " +
        "style-src 'self'; " +
        $"script-src 'self'{turnstileScript}; " +
        "font-src 'self'; " +
        "connect-src 'self'; " +
        $"frame-src 'self'{turnstileFrame}; " +
        "frame-ancestors 'none'; " +
        "base-uri 'self'; " +
        "form-action 'self'";
    await next();
});

app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<ForcePasswordChangeMiddleware>();

app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json";
        var payload = new
        {
            status = report.Status.ToString(),
            checks = report.Entries.ToDictionary(
                e => e.Key,
                e => new { status = e.Value.Status.ToString() }),
            timeIst = IstTime.FormatIst(IstTime.UtcNow)
        };
        await context.Response.WriteAsync(JsonSerializer.Serialize(payload));
    }
});

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

try
{
    app.Run();
}
finally
{
    Log.CloseAndFlush();
}

// Exposed for WebApplicationFactory in integration tests (Phase 6).
public partial class Program { }
