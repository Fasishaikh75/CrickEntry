using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RegLink.Application.Services;
using RegLink.Domain.Enums;
using RegLink.Web.Areas.Admin.Models;

namespace RegLink.Web.Areas.Admin.Controllers;

[Area("Admin")]
public sealed class AccountController(
    IAuthService authService,
    IAuditService auditService,
    IIpHasher ipHasher) : Controller
{
    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Dashboard", new { area = "Admin" });
        }

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [AllowAnonymous]
    [EnableRateLimiting("login")]
    [HttpPost]
    public async Task<IActionResult> Login(LoginViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var ipHash = GetIpHash();
        var result = await authService.AuthenticateAsync(model.Username, model.Password, ipHash, cancellationToken);
        if (!result.Succeeded || result.User is null)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Invalid username or password.");
            model.Password = string.Empty;
            return View(model);
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, result.User.AdminId.ToString(CultureInfo.InvariantCulture)),
            new(ClaimTypes.Name, result.User.Username),
            new(ClaimTypes.Role, result.User.Role.ToDbValue())
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties { IsPersistent = false });

        if (result.User.MustChangePassword)
        {
            TempData["Info"] = "Please set a new password before continuing.";
            return RedirectToAction(nameof(ChangePassword));
        }

        if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
        {
            return Redirect(model.ReturnUrl);
        }

        return RedirectToAction("Index", "Dashboard", new { area = "Admin" });
    }

    [Authorize(Policy = "AdminOrStaff")]
    [HttpPost]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        var adminId = GetCurrentAdminId();
        await auditService.LogAsync(
            AuditActions.Logout,
            "AdminUser",
            adminId?.ToString(CultureInfo.InvariantCulture),
            null,
            adminId,
            GetIpHash(),
            cancellationToken);

        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    [Authorize(Policy = "AdminOrStaff")]
    [HttpGet]
    public IActionResult ChangePassword()
    {
        return View(new ChangePasswordViewModel());
    }

    [Authorize(Policy = "AdminOrStaff")]
    [HttpPost]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var adminId = GetCurrentAdminId();
        if (adminId is null)
        {
            return RedirectToAction(nameof(Login));
        }

        var result = await authService.ChangePasswordAsync(
            adminId.Value,
            model.CurrentPassword,
            model.NewPassword,
            GetIpHash(),
            cancellationToken);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Could not change password.");
            return View(model);
        }

        TempData["Success"] = "Your password has been updated.";
        return RedirectToAction("Index", "Dashboard", new { area = "Admin" });
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult AccessDenied() => View();

    private int? GetCurrentAdminId()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(raw, out var id) ? id : null;
    }

    private string GetIpHash() => ipHasher.Hash(HttpContext.Connection.RemoteIpAddress?.ToString());
}
