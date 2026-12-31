using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RegLink.Application.Services;

namespace RegLink.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Policy = "AdminOrStaff")]
public sealed class DashboardController(
    IDashboardService dashboardService,
    IPrivacyPurgeService purgeService,
    IIpHasher ipHasher) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var ipHash = ipHasher.Hash(HttpContext.Connection.RemoteIpAddress?.ToString());
        var purged = await purgeService.RunLazyAutoPurgeAsync(ipHash, cancellationToken);
        if (purged > 0)
        {
            TempData["Info"] = $"Auto-purge removed {purged} expired ID document file(s) per link privacy settings.";
        }

        var model = await dashboardService.GetDashboardAsync($"{Request.Scheme}://{Request.Host}", cancellationToken);
        return View(model);
    }
}
