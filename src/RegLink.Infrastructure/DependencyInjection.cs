using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RegLink.Application.Services;
using RegLink.Domain.Entities;
using RegLink.Infrastructure.Exports;
using RegLink.Infrastructure.Persistence;
using RegLink.Infrastructure.Qr;
using RegLink.Infrastructure.Security;
using RegLink.Infrastructure.Services;
using RegLink.Infrastructure.Storage;

namespace RegLink.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is required.");

        services.AddDbContext<RegLinkDbContext>(options =>
            options.UseSqlServer(connectionString, sql =>
            {
                // Target SQL Server 2019 compatibility level (150) for DomainIndia Plesk.
                sql.UseCompatibilityLevel(150);
                sql.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(5), errorNumbersToAdd: null);
                sql.MigrationsAssembly(typeof(RegLinkDbContext).Assembly.FullName);
            }));

        services.AddSingleton<IPasswordHasher<AdminUser>, PasswordHasher<AdminUser>>();
        services.AddSingleton<IIpHasher, IpHasher>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IFileStorageService, LocalFileStorage>();
        services.AddSingleton<IQrCodeService, QrCodeService>();
        services.AddScoped<ITournamentService, TournamentService>();
        services.AddScoped<ILinkService, LinkService>();
        services.AddScoped<IRegistrationSubmissionService, RegistrationSubmissionService>();
        services.AddScoped<IRegistrationManagementService, RegistrationManagementService>();
        services.AddScoped<IExportService, ExportService>();
        services.AddScoped<IUserManagementService, UserManagementService>();
        services.AddScoped<IPrivacyPurgeService, PrivacyPurgeService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IAuctionService, AuctionService>();
        services.AddScoped<IScoringService, ScoringService>();
        services.AddScoped<DbSeeder>();

        return services;
    }
}
