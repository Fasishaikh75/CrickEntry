using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RegLink.Application.Common;
using RegLink.Application.Models;
using RegLink.Application.Services;
using RegLink.Domain.Entities;
using RegLink.Domain.Helpers;
using RegLink.Infrastructure.Persistence;

namespace RegLink.Infrastructure.Security;

public sealed class AuthService(
    RegLinkDbContext db,
    IPasswordHasher<AdminUser> passwordHasher,
    IAuditService audit,
    IOptions<SecurityOptions> securityOptions) : IAuthService
{
    private const string GenericLoginError = "Invalid username or password.";
    private readonly SecurityOptions _security = securityOptions.Value;

    public async Task<LoginResult> AuthenticateAsync(
        string username,
        string password,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        var normalizedUsername = (username ?? string.Empty).Trim();
        if (normalizedUsername.Length == 0 || string.IsNullOrEmpty(password))
        {
            return LoginResult.Fail(GenericLoginError);
        }

        var now = IstTime.UtcNow;
        var user = await db.AdminUsers
            .FirstOrDefaultAsync(u => u.Username == normalizedUsername, cancellationToken);

        if (user is null)
        {
            // Spend hashing work to reduce username-enumeration timing differences.
            _ = passwordHasher.HashPassword(new AdminUser(), password);
            await audit.LogAsync(
                AuditActions.LoginFailed,
                "AdminUser",
                null,
                new { reason = "unknown_user" },
                null,
                ipHash,
                cancellationToken);
            return LoginResult.Fail(GenericLoginError);
        }

        if (!user.IsActive)
        {
            await audit.LogAsync(
                AuditActions.LoginFailed,
                "AdminUser",
                user.AdminId.ToString(CultureInfo.InvariantCulture),
                new { reason = "inactive" },
                user.AdminId,
                ipHash,
                cancellationToken);
            return LoginResult.Fail(GenericLoginError);
        }

        if (user.LockedUntilUtc.HasValue && user.LockedUntilUtc.Value > now)
        {
            await audit.LogAsync(
                AuditActions.LoginLocked,
                "AdminUser",
                user.AdminId.ToString(CultureInfo.InvariantCulture),
                new { lockedUntilUtc = user.LockedUntilUtc.Value },
                user.AdminId,
                ipHash,
                cancellationToken);
            return LoginResult.Fail(GenericLoginError);
        }

        var verifyResult = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password);
        if (verifyResult == PasswordVerificationResult.Failed)
        {
            user.FailedAttempts += 1;
            var lockedNow = false;
            if (user.FailedAttempts >= _security.MaxFailedLoginAttempts)
            {
                user.LockedUntilUtc = now.AddMinutes(_security.LockoutMinutes);
                user.FailedAttempts = 0;
                lockedNow = true;
            }

            await db.SaveChangesAsync(cancellationToken);

            await audit.LogAsync(
                lockedNow ? AuditActions.LoginLocked : AuditActions.LoginFailed,
                "AdminUser",
                user.AdminId.ToString(CultureInfo.InvariantCulture),
                new { reason = lockedNow ? "max_attempts_locked" : "bad_password" },
                user.AdminId,
                ipHash,
                cancellationToken);

            return LoginResult.Fail(GenericLoginError);
        }

        user.FailedAttempts = 0;
        user.LockedUntilUtc = null;
        if (verifyResult == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = passwordHasher.HashPassword(user, password);
        }

        await db.SaveChangesAsync(cancellationToken);

        await audit.LogAsync(
            AuditActions.LoginSucceeded,
            "AdminUser",
            user.AdminId.ToString(CultureInfo.InvariantCulture),
            new { username = user.Username },
            user.AdminId,
            ipHash,
            cancellationToken);

        return LoginResult.Success(new AuthenticatedUser(
            user.AdminId,
            user.Username,
            user.Role,
            user.MustChangePassword));
    }

    public async Task<OperationResult> ChangePasswordAsync(
        int adminId,
        string currentPassword,
        string newPassword,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(newPassword) || newPassword.Length < 10)
        {
            return OperationResult.Fail("New password must be at least 10 characters long.");
        }

        if (newPassword == currentPassword)
        {
            return OperationResult.Fail("New password must be different from your current password.");
        }

        var user = await db.AdminUsers.FirstOrDefaultAsync(u => u.AdminId == adminId && u.IsActive, cancellationToken);
        if (user is null)
        {
            return OperationResult.Fail("Account not found.");
        }

        var verify = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, currentPassword);
        if (verify == PasswordVerificationResult.Failed)
        {
            return OperationResult.Fail("Current password is incorrect.");
        }

        user.PasswordHash = passwordHasher.HashPassword(user, newPassword);
        user.MustChangePassword = false;
        user.FailedAttempts = 0;
        user.LockedUntilUtc = null;
        await db.SaveChangesAsync(cancellationToken);

        await audit.LogAsync(
            AuditActions.PasswordChanged,
            "AdminUser",
            user.AdminId.ToString(CultureInfo.InvariantCulture),
            null,
            user.AdminId,
            ipHash,
            cancellationToken);

        return OperationResult.Ok();
    }

    public async Task<bool> MustChangePasswordAsync(int adminId, CancellationToken cancellationToken = default)
    {
        return await db.AdminUsers
            .AsNoTracking()
            .Where(u => u.AdminId == adminId && u.IsActive)
            .Select(u => u.MustChangePassword)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<bool> IsUserActiveAsync(int adminId, CancellationToken cancellationToken = default)
    {
        return await db.AdminUsers
            .AsNoTracking()
            .AnyAsync(u => u.AdminId == adminId && u.IsActive, cancellationToken);
    }
}
