using System.Security.Claims;
using RegLink.Application.Services;

namespace RegLink.Web.Middleware;

/// <summary>
/// Forces authenticated admin/staff accounts with must_change_password = true
/// to complete password rotation before accessing any other admin endpoint.
/// </summary>
public sealed class ForcePasswordChangeMiddleware(RequestDelegate next)
{
    private static readonly string[] AllowedPaths =
    [
        "/admin/account/changepassword",
        "/admin/account/logout",
        "/admin/account/accessdenied",
        "/health",
        "/error"
    ];

    public async Task InvokeAsync(HttpContext context, IAuthService authService)
    {
        var path = context.Request.Path.Value ?? string.Empty;
        if (context.User.Identity?.IsAuthenticated == true &&
            path.StartsWith("/admin", StringComparison.OrdinalIgnoreCase) &&
            !AllowedPaths.Any(p => path.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
        {
            var idClaim = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (int.TryParse(idClaim, out var adminId) &&
                await authService.MustChangePasswordAsync(adminId, context.RequestAborted))
            {
                context.Response.Redirect("/Admin/Account/ChangePassword");
                return;
            }
        }

        await next(context);
    }
}
