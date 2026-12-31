using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RegLink.Application.Models;
using RegLink.Application.Services;
using RegLink.Domain.Enums;

namespace RegLink.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Policy = "AdminOrStaff")]
public sealed class RegistrationsController(
    IRegistrationManagementService service,
    IExportService exportService,
    IFileStorageService fileStorage,
    IAuditService auditService,
    IIpHasher ipHasher) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] RegistrationFilterQuery query, CancellationToken cancellationToken)
    {
        if (query.LinkId <= 0)
        {
            return RedirectToAction("Index", "Links", new { area = "Admin" });
        }

        var result = await service.GetListAsync(query, cancellationToken);
        if (result is null)
        {
            return NotFound();
        }

        ViewData["Query"] = query;
        return View(result);
    }

    [HttpGet]
    public async Task<IActionResult> Detail(long id, CancellationToken cancellationToken)
    {
        var detail = await service.GetDetailAsync(id, cancellationToken);
        if (detail?.Entity is null)
        {
            return NotFound();
        }

        ViewData["HasDuplicateJersey"] = detail.Value.HasDuplicateJersey;
        ViewData["Age"] = detail.Value.Age;
        return View(detail.Value.Entity);
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPost]
    public async Task<IActionResult> UpdateStatus(
        long id,
        RegistrationStatus status,
        string? reason,
        string? returnTo,
        CancellationToken cancellationToken)
    {
        var result = await service.UpdateStatusAsync(id, status, reason, GetAdminId(), GetIpHash(), cancellationToken);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? $"Registration marked as {status.ToDbValue()}."
            : result.ErrorMessage;

        if (!string.IsNullOrEmpty(returnTo) && Url.IsLocalUrl(returnTo))
        {
            return Redirect(returnTo);
        }

        return RedirectToAction(nameof(Detail), new { id });
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPost]
    public async Task<IActionResult> BulkStatus(
        int linkId,
        long[] selectedIds,
        RegistrationStatus status,
        string? reason,
        CancellationToken cancellationToken)
    {
        var (result, count) = await service.BulkUpdateStatusAsync(
            linkId, selectedIds ?? [], status, reason, GetAdminId(), GetIpHash(), cancellationToken);

        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? $"{count} registration(s) marked as {status.ToDbValue()}."
            : result.ErrorMessage;

        return RedirectToAction(nameof(Index), new { linkId });
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpGet]
    public async Task<IActionResult> Edit(long id, CancellationToken cancellationToken)
    {
        var detail = await service.GetDetailAsync(id, cancellationToken);
        if (detail?.Entity is null)
        {
            return NotFound();
        }

        var r = detail.Value.Entity;
        ViewData["RegistrationId"] = r.RegistrationId;
        ViewData["RegCode"] = $"REG-{r.RegNumber:D4}";
        ViewData["LinkId"] = r.LinkId;
        ViewData["EditionNumber"] = r.Link.Tournament.EditionNumber;
        ViewData["AvailableSizes"] = detail.Value.AvailableSizes;
        ViewData["AvailableCategories"] = detail.Value.AvailableCategories;

        return View(new RegistrationEditInput
        {
            BelongsFrom = r.BelongsFrom,
            Taluka = r.Taluka,
            FullName = r.FullName,
            PlayerRole = r.PlayerRole,
            DateOfBirth = r.DateOfBirth,
            AgeCategory = r.AgeCategory,
            PlayedBefore = r.PlayedBefore,
            ContactNo = r.ContactNo,
            HasCricHeroes = r.HasCricHeroes,
            CricHeroesMobile = r.CricHeroesMobile,
            Achievements = r.Achievements,
            Address = r.Address,
            TshirtName = r.TshirtName,
            TshirtNumber = r.TshirtNumber,
            TshirtSize = r.TshirtSize,
            LowerWaistSize = r.LowerWaistSize,
            LowerHeight = r.LowerHeight
        });
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPost]
    public async Task<IActionResult> Edit(long id, RegistrationEditInput input, CancellationToken cancellationToken)
    {
        var result = await service.EditAsync(id, input, GetAdminId(), GetIpHash(), cancellationToken);
        if (!result.Succeeded)
        {
            var detail = await service.GetDetailAsync(id, cancellationToken);
            if (detail?.Entity is null) return NotFound();

            ViewData["RegistrationId"] = id;
            ViewData["RegCode"] = $"REG-{detail.Value.Entity.RegNumber:D4}";
            ViewData["LinkId"] = detail.Value.Entity.LinkId;
            ViewData["EditionNumber"] = detail.Value.Entity.Link.Tournament.EditionNumber;
            ViewData["AvailableSizes"] = detail.Value.AvailableSizes;
            ViewData["AvailableCategories"] = detail.Value.AvailableCategories;
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Could not save changes.");
            return View(input);
        }

        TempData["Success"] = "Registration updated.";
        return RedirectToAction(nameof(Detail), new { id });
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPost]
    public async Task<IActionResult> Delete(long id, int linkId, CancellationToken cancellationToken)
    {
        var result = await service.SoftDeleteAsync(id, GetAdminId(), GetIpHash(), cancellationToken);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "Registration deleted (soft-deleted)."
            : result.ErrorMessage;
        return RedirectToAction(nameof(Index), new { linkId });
    }

    [HttpGet]
    public async Task<IActionResult> Photo(long id, CancellationToken cancellationToken)
    {
        var detail = await service.GetDetailAsync(id, cancellationToken);
        if (detail?.Entity is null)
        {
            return NotFound();
        }

        var fullPath = fileStorage.ResolveAbsolutePath(detail.Value.Entity.PhotoPath, UploadCategory.Photo);
        if (fullPath is null || !System.IO.File.Exists(fullPath))
        {
            return NotFound();
        }

        await auditService.LogAsync(
            AuditActions.PhotoViewed,
            "Registration",
            id.ToString(CultureInfo.InvariantCulture),
            new { linkId = detail.Value.Entity.LinkId, regNo = detail.Value.Entity.RegNumber },
            GetAdminId(),
            GetIpHash(),
            cancellationToken);

        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, no-store";
        return PhysicalFile(fullPath, fileStorage.GetContentType(detail.Value.Entity.PhotoPath));
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpGet]
    public async Task<IActionResult> IdDoc(long id, CancellationToken cancellationToken)
    {
        var detail = await service.GetDetailAsync(id, cancellationToken);
        if (detail?.Entity?.IdDocPath is null)
        {
            return NotFound();
        }

        var fullPath = fileStorage.ResolveAbsolutePath(detail.Value.Entity.IdDocPath, UploadCategory.IdDocument);
        if (fullPath is null || !System.IO.File.Exists(fullPath))
        {
            return NotFound();
        }

        await auditService.LogAsync(
            AuditActions.IdDocViewed,
            "Registration",
            id.ToString(CultureInfo.InvariantCulture),
            new { linkId = detail.Value.Entity.LinkId, regNo = detail.Value.Entity.RegNumber },
            GetAdminId(),
            GetIpHash(),
            cancellationToken);

        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, no-store";
        var ext = Path.GetExtension(detail.Value.Entity.IdDocPath).ToLowerInvariant();
        var downloadName = $"ID-REG-{detail.Value.Entity.RegNumber:D4}{ext}";
        return PhysicalFile(fullPath, fileStorage.GetContentType(detail.Value.Entity.IdDocPath), downloadName);
    }

    [HttpGet]
    public async Task<IActionResult> ExportExcel(int linkId, ExportFilterMode filter = ExportFilterMode.Active, CancellationToken cancellationToken = default)
    {
        var result = await exportService.ExportExcelAsync(linkId, filter, GetAdminId(), GetIpHash(), cancellationToken);
        if (!result.Succeeded || result.Content is null)
        {
            TempData["Error"] = result.ErrorMessage ?? "Could not generate Excel export.";
            return RedirectToAction("Index", "Links", new { area = "Admin" });
        }

        Response.Headers.XContentTypeOptions = "nosniff";
        return File(result.Content, result.ContentType!, result.FileName!);
    }

    [HttpGet]
    public async Task<IActionResult> ExportPdf(int linkId, ExportFilterMode filter = ExportFilterMode.Active, CancellationToken cancellationToken = default)
    {
        var result = await exportService.ExportPdfAsync(linkId, filter, GetAdminId(), GetIpHash(), cancellationToken);
        if (!result.Succeeded || result.Content is null)
        {
            TempData["Error"] = result.ErrorMessage ?? "Could not generate PDF export.";
            return RedirectToAction("Index", "Links", new { area = "Admin" });
        }

        Response.Headers.XContentTypeOptions = "nosniff";
        return File(result.Content, result.ContentType!, result.FileName!);
    }

    private int GetAdminId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!, CultureInfo.InvariantCulture);
    private string GetIpHash() => ipHasher.Hash(HttpContext.Connection.RemoteIpAddress?.ToString());
}
