using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RegLink.Application.Common;
using RegLink.Application.Services;
using RegLink.Domain.Entities;
using RegLink.Domain.Enums;
using RegLink.Domain.Helpers;

namespace RegLink.Infrastructure.Persistence;

public sealed class DbSeeder(
    RegLinkDbContext db,
    IPasswordHasher<AdminUser> passwordHasher,
    IOptions<SeedAdminOptions> seedOptions,
    IIpHasher ipHasher,
    ILogger<DbSeeder> logger)
{
    public async Task SeedAdminIfEmptyAsync(CancellationToken cancellationToken = default)
    {
        var hasUsers = await db.AdminUsers.AnyAsync(cancellationToken);
        if (hasUsers)
        {
            return;
        }

        var username = (seedOptions.Value.Username ?? string.Empty).Trim();
        var password = seedOptions.Value.InitialPassword ?? string.Empty;

        if (username.Length == 0 || password.Length < 10)
        {
            logger.LogWarning(
                "No AdminUsers exist and SeedAdmin:Username / InitialPassword (min 10 chars) are not configured. Skipping initial admin seed.");
            return;
        }

        var admin = new AdminUser
        {
            Username = username,
            Role = UserRole.Admin,
            MustChangePassword = true,
            IsActive = true,
            FailedAttempts = 0,
            CreatedAtUtc = IstTime.UtcNow
        };
        admin.PasswordHash = passwordHasher.HashPassword(admin, password);

        db.AdminUsers.Add(admin);
        await db.SaveChangesAsync(cancellationToken);

        db.AuditLogs.Add(new AuditLog
        {
            AtUtc = IstTime.UtcNow,
            AdminId = admin.AdminId,
            Action = AuditActions.AdminSeeded,
            EntityType = "AdminUser",
            EntityId = admin.AdminId.ToString(CultureInfo.InvariantCulture),
            DetailsJson = "{\"source\":\"config_seed\"}",
            IpHash = ipHasher.Hash("system-seed")
        });
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Initial admin user '{Username}' seeded (password change required on first login).", username);
    }
}
