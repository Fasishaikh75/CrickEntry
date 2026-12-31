using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RegLink.Application.Models;
using RegLink.Application.Services;
using RegLink.Domain.Entities;
using RegLink.Domain.Enums;
using RegLink.Domain.Helpers;
using RegLink.Infrastructure.Persistence;

namespace RegLink.Infrastructure.Services;

public sealed class UserManagementService(
    RegLinkDbContext db,
    IPasswordHasher<AdminUser> passwordHasher,
    IAuditService audit) : IUserManagementService
{
    public async Task<IReadOnlyList<AdminUserListItem>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await db.AdminUsers
            .AsNoTracking()
            .OrderBy(u => u.Role)
            .ThenBy(u => u.Username)
            .Select(u => new AdminUserListItem(
                u.AdminId,
                u.Username,
                u.Role,
                u.IsActive,
                u.MustChangePassword,
                u.FailedAttempts,
                u.LockedUntilUtc,
                u.CreatedAtUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<(OperationResult Result, int? AdminId)> CreateAsync(
        CreateUserInput input,
        int actorAdminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        var username = (input.Username ?? string.Empty).Trim();
        if (username.Length is < 3 or > 64)
        {
            return (OperationResult.Fail("Username must be between 3 and 64 characters."), null);
        }

        if (username.Any(c => !char.IsLetterOrDigit(c) && c is not '.' and not '_' and not '-'))
        {
            return (OperationResult.Fail("Username can only contain letters, numbers, dots, underscores, and hyphens."), null);
        }

        if (string.IsNullOrEmpty(input.InitialPassword) || input.InitialPassword.Length < 10)
        {
            return (OperationResult.Fail("Temporary password must be at least 10 characters."), null);
        }

        var exists = await db.AdminUsers.AnyAsync(u => u.Username == username, cancellationToken);
        if (exists)
        {
            return (OperationResult.Fail("That username is already taken."), null);
        }

        var user = new AdminUser
        {
            Username = username,
            Role = input.Role,
            IsActive = true,
            MustChangePassword = true,
            FailedAttempts = 0,
            CreatedAtUtc = IstTime.UtcNow
        };
        user.PasswordHash = passwordHasher.HashPassword(user, input.InitialPassword);

        db.AdminUsers.Add(user);
        await db.SaveChangesAsync(cancellationToken);

        await audit.LogAsync(
            AuditActions.UserCreated,
            "AdminUser",
            user.AdminId.ToString(CultureInfo.InvariantCulture),
            new { user.Username, role = user.Role.ToDbValue() },
            actorAdminId,
            ipHash,
            cancellationToken);

        return (OperationResult.Ok(), user.AdminId);
    }

    public async Task<OperationResult> SetActiveAsync(
        int targetAdminId,
        bool isActive,
        int actorAdminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        if (targetAdminId == actorAdminId && !isActive)
        {
            return OperationResult.Fail("You cannot disable your own account.");
        }

        var user = await db.AdminUsers.FirstOrDefaultAsync(u => u.AdminId == targetAdminId, cancellationToken);
        if (user is null)
        {
            return OperationResult.Fail("User not found.");
        }

        if (!isActive && user.Role == UserRole.Admin)
        {
            var otherActiveAdmins = await db.AdminUsers.CountAsync(
                u => u.AdminId != targetAdminId && u.Role == UserRole.Admin && u.IsActive,
                cancellationToken);
            if (otherActiveAdmins == 0)
            {
                return OperationResult.Fail("Cannot disable the last active Admin account.");
            }
        }

        user.IsActive = isActive;
        await db.SaveChangesAsync(cancellationToken);

        await audit.LogAsync(
            AuditActions.UserUpdated,
            "AdminUser",
            user.AdminId.ToString(CultureInfo.InvariantCulture),
            new { user.Username, isActive },
            actorAdminId,
            ipHash,
            cancellationToken);

        return OperationResult.Ok();
    }

    public async Task<OperationResult> SetRoleAsync(
        int targetAdminId,
        UserRole role,
        int actorAdminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        if (targetAdminId == actorAdminId && role != UserRole.Admin)
        {
            return OperationResult.Fail("You cannot demote your own Admin account.");
        }

        var user = await db.AdminUsers.FirstOrDefaultAsync(u => u.AdminId == targetAdminId, cancellationToken);
        if (user is null)
        {
            return OperationResult.Fail("User not found.");
        }

        if (user.Role == UserRole.Admin && role != UserRole.Admin)
        {
            var otherActiveAdmins = await db.AdminUsers.CountAsync(
                u => u.AdminId != targetAdminId && u.Role == UserRole.Admin && u.IsActive,
                cancellationToken);
            if (otherActiveAdmins == 0)
            {
                return OperationResult.Fail("Cannot demote the last active Admin account.");
            }
        }

        user.Role = role;
        await db.SaveChangesAsync(cancellationToken);

        await audit.LogAsync(
            AuditActions.UserUpdated,
            "AdminUser",
            user.AdminId.ToString(CultureInfo.InvariantCulture),
            new { user.Username, role = role.ToDbValue() },
            actorAdminId,
            ipHash,
            cancellationToken);

        return OperationResult.Ok();
    }

    public async Task<OperationResult> UnlockAsync(
        int targetAdminId,
        int actorAdminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        var user = await db.AdminUsers.FirstOrDefaultAsync(u => u.AdminId == targetAdminId, cancellationToken);
        if (user is null)
        {
            return OperationResult.Fail("User not found.");
        }

        user.FailedAttempts = 0;
        user.LockedUntilUtc = null;
        await db.SaveChangesAsync(cancellationToken);

        await audit.LogAsync(
            AuditActions.UserUnlocked,
            "AdminUser",
            user.AdminId.ToString(CultureInfo.InvariantCulture),
            new { user.Username },
            actorAdminId,
            ipHash,
            cancellationToken);

        return OperationResult.Ok();
    }

    public async Task<OperationResult> ResetPasswordAsync(
        int targetAdminId,
        string newTempPassword,
        int actorAdminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(newTempPassword) || newTempPassword.Length < 10)
        {
            return OperationResult.Fail("Temporary password must be at least 10 characters.");
        }

        var user = await db.AdminUsers.FirstOrDefaultAsync(u => u.AdminId == targetAdminId, cancellationToken);
        if (user is null)
        {
            return OperationResult.Fail("User not found.");
        }

        user.PasswordHash = passwordHasher.HashPassword(user, newTempPassword);
        user.MustChangePassword = true;
        user.FailedAttempts = 0;
        user.LockedUntilUtc = null;
        await db.SaveChangesAsync(cancellationToken);

        await audit.LogAsync(
            AuditActions.UserPasswordReset,
            "AdminUser",
            user.AdminId.ToString(CultureInfo.InvariantCulture),
            new { user.Username },
            actorAdminId,
            ipHash,
            cancellationToken);

        return OperationResult.Ok();
    }
}
