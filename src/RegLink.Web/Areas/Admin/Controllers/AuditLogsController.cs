using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RegLink.Infrastructure.Persistence;

namespace RegLink.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Policy = "AdminOnly")]
public sealed class AuditLogsController(RegLinkDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(
        string? actionFilter = null,
        string? entityFilter = null,
        int page = 1,
        int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        pageSize = Math.Clamp(pageSize, 20, 200);
        page = Math.Max(1, page);

        var query = db.AuditLogs
            .AsNoTracking()
            .Include(a => a.Admin)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(actionFilter))
        {
            var af = actionFilter.Trim();
            query = query.Where(a => a.Action == af);
        }

        if (!string.IsNullOrWhiteSpace(entityFilter))
        {
            var ef = entityFilter.Trim();
            query = query.Where(a => a.EntityType == ef);
        }

        var total = await query.CountAsync(cancellationToken);
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        if (page > totalPages) page = totalPages;

        var logs = await query
            .OrderByDescending(a => a.AtUtc)
            .ThenByDescending(a => a.AuditId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var actions = await db.AuditLogs
            .AsNoTracking()
            .Select(a => a.Action)
            .Distinct()
            .OrderBy(a => a)
            .ToListAsync(cancellationToken);

        ViewData["Page"] = page;
        ViewData["PageSize"] = pageSize;
        ViewData["TotalPages"] = totalPages;
        ViewData["TotalCount"] = total;
        ViewData["ActionFilter"] = actionFilter;
        ViewData["EntityFilter"] = entityFilter;
        ViewData["Actions"] = actions;
        return View(logs);
    }
}
