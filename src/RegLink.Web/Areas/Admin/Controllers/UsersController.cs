using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RegLink.Application.Models;
using RegLink.Application.Services;
using RegLink.Domain.Enums;

namespace RegLink.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Policy = "AdminOnly")]
public sealed class UsersController(
    IUserManagementService userService,
    IIpHasher ipHasher) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var users = await userService.GetAllAsync(cancellationToken);
        return View(users);
    }

    [HttpPost]
    public async Task<IActionResult> Create(CreateUserInput input, CancellationToken cancellationToken)
    {
        var (result, _) = await userService.CreateAsync(input, GetAdminId(), GetIpHash(), cancellationToken);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? $"Account '{input.Username.Trim()}' created. They will be forced to change password on first login."
            : result.ErrorMessage;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> SetActive(int id, bool isActive, CancellationToken cancellationToken)
    {
        var result = await userService.SetActiveAsync(id, isActive, GetAdminId(), GetIpHash(), cancellationToken);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? (isActive ? "Account enabled." : "Account disabled and active sessions revoked.")
            : result.ErrorMessage;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> SetRole(int id, UserRole role, CancellationToken cancellationToken)
    {
        var result = await userService.SetRoleAsync(id, role, GetAdminId(), GetIpHash(), cancellationToken);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? $"Role updated to {role.ToDbValue()}."
            : result.ErrorMessage;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Unlock(int id, CancellationToken cancellationToken)
    {
        var result = await userService.UnlockAsync(id, GetAdminId(), GetIpHash(), cancellationToken);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "Account unlocked."
            : result.ErrorMessage;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> ResetPassword(int id, string newTempPassword, CancellationToken cancellationToken)
    {
        var result = await userService.ResetPasswordAsync(id, newTempPassword, GetAdminId(), GetIpHash(), cancellationToken);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "Temporary password set. User will be required to change it on next sign-in."
            : result.ErrorMessage;
        return RedirectToAction(nameof(Index));
    }

    private int GetAdminId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!, System.Globalization.CultureInfo.InvariantCulture);
    private string GetIpHash() => ipHasher.Hash(HttpContext.Connection.RemoteIpAddress?.ToString());
}
