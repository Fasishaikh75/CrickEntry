using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using RegLink.Application.Models;
using RegLink.Application.Services;
using RegLink.Domain.Helpers;
using RegLink.Web.Areas.Admin.Models;

namespace RegLink.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Policy = "AdminOrStaff")]
public sealed class LinksController(
    ILinkService linkService,
    ITournamentService tournamentService,
    IQrCodeService qrCodeService,
    IPrivacyPurgeService purgeService,
    IIpHasher ipHasher) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(bool showArchived = false, CancellationToken cancellationToken = default)
    {
        var purged = await purgeService.RunLazyAutoPurgeAsync(GetIpHash(), cancellationToken);
        if (purged > 0)
        {
            TempData["Info"] = $"Auto-purge removed {purged} expired ID document file(s) per link privacy settings.";
        }

        var items = await linkService.GetListAsync(showArchived, GetRequestBaseUrl(), cancellationToken);
        ViewData["ShowArchived"] = showArchived;
        return View(items);
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpGet]
    public async Task<IActionResult> Create(int? tournamentId = null, CancellationToken cancellationToken = default)
    {
        var tournaments = await tournamentService.GetAllAsync(cancellationToken);
        if (tournaments.Count == 0)
        {
            TempData["Info"] = "Create a tournament first before creating a registration link.";
            return RedirectToAction("Create", "Tournaments", new { area = "Admin" });
        }

        var defaultExpiry = IstTime.ToIst(IstTime.UtcNow).Date.AddDays(7).AddHours(23).AddMinutes(59);
        var model = new LinkFormViewModel
        {
            TournamentId = tournamentId ?? tournaments[0].TournamentId,
            ExpiresAtIst = defaultExpiry,
            IsOpen = true,
            LogoSource = "tournament",
            TournamentIdsWithLogo = string.Join(",", tournaments.Where(t => t.HasLogo).Select(t => t.TournamentId)),
            TournamentOptions = BuildTournamentOptions(tournaments, tournamentId)
        };

        return View("Form", model);
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPost]
    public async Task<IActionResult> Create(LinkFormViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            await PopulateTournamentOptionsAsync(model, cancellationToken);
            return View("Form", model);
        }

        var useCustomLogoCreate = string.Equals(model.LogoSource, "custom", StringComparison.OrdinalIgnoreCase);
        await using var bannerStream = useCustomLogoCreate && model.BannerFile is { Length: > 0 } ? model.BannerFile.OpenReadStream() : null;
        var bannerPayload = bannerStream is not null && model.BannerFile is not null
            ? new UploadFilePayload(bannerStream, model.BannerFile.FileName, model.BannerFile.Length)
            : null;

        var (result, linkId) = await linkService.CreateAsync(MapInput(model), bannerPayload, GetAdminId(), GetIpHash(), cancellationToken);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Could not create registration link.");
            await PopulateTournamentOptionsAsync(model, cancellationToken);
            return View("Form", model);
        }

        TempData["Success"] = "Registration link created! Use Copy Link, WhatsApp, or QR Code to share it.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var entity = await linkService.GetByIdAsync(id, cancellationToken);
        if (entity is null)
        {
            return NotFound();
        }

        var tournaments = await tournamentService.GetAllAsync(cancellationToken);
        var model = new LinkFormViewModel
        {
            LinkId = entity.LinkId,
            Slug = entity.Slug,
            HasExistingBanner = entity.BannerPath is not null,
            PublicUrl = linkService.BuildPublicUrl(entity.Slug, GetRequestBaseUrl()),
            TournamentId = entity.TournamentId,
            Title = entity.Title,
            Details = entity.Details,
            OpensAtIst = entity.OpensAtUtc.HasValue ? TrimToMinute(IstTime.ToIst(entity.OpensAtUtc.Value)) : null,
            ExpiresAtIst = TrimToMinute(IstTime.ToIst(entity.ExpiresAtUtc)),
            IsOpen = entity.IsOpen,
            MaxRegistrations = entity.MaxRegistrations,
            AgeCategoriesRaw = LinkStatusCalculator.FormatAgeCategoriesRaw(entity.AgeCategoriesJson),
            AgeOnDate = entity.AgeOnDate,
            TshirtSizesRaw = string.Join(",", LinkStatusCalculator.DeserializeTshirtSizes(entity.TshirtSizesJson)),
            IdDocMode = entity.IdDocMode,
            IdDocLabel = entity.IdDocLabel,
            PurgeDocsAfterDays = entity.PurgeDocsAfterDays,
            LogoSource = entity.BannerPath is not null ? "custom" : "tournament",
            TournamentIdsWithLogo = string.Join(",", tournaments.Where(t => t.HasLogo).Select(t => t.TournamentId)),
            TournamentOptions = BuildTournamentOptions(tournaments, entity.TournamentId)
        };

        return View("Form", model);
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPost]
    public async Task<IActionResult> Edit(int id, LinkFormViewModel model, CancellationToken cancellationToken)
    {
        model.LinkId = id;
        if (!ModelState.IsValid)
        {
            await PopulateExistingMetaAsync(id, model, cancellationToken);
            return View("Form", model);
        }

        var useCustomLogoEdit = string.Equals(model.LogoSource, "custom", StringComparison.OrdinalIgnoreCase);
        if (!useCustomLogoEdit)
        {
            model.RemoveBanner = true;
        }
        await using var bannerStream = useCustomLogoEdit && model.BannerFile is { Length: > 0 } ? model.BannerFile.OpenReadStream() : null;
        var bannerPayload = bannerStream is not null && model.BannerFile is not null
            ? new UploadFilePayload(bannerStream, model.BannerFile.FileName, model.BannerFile.Length)
            : null;

        var result = await linkService.UpdateAsync(id, MapInput(model), bannerPayload, GetAdminId(), GetIpHash(), cancellationToken);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Could not update registration link.");
            await PopulateExistingMetaAsync(id, model, cancellationToken);
            return View("Form", model);
        }

        TempData["Success"] = "Registration link updated.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPost]
    public async Task<IActionResult> ExtendExpiry(int id, DateTime newExpiresAtIst, CancellationToken cancellationToken)
    {
        var result = await linkService.ExtendExpiryAsync(id, newExpiresAtIst, GetAdminId(), GetIpHash(), cancellationToken);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? $"Expiry updated to {IstTime.FormatIst(IstTime.FromIstToUtc(newExpiresAtIst))}."
            : result.ErrorMessage;
        return RedirectToAction(nameof(Edit), new { id });
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPost]
    public async Task<IActionResult> SetOpen(int id, bool isOpen, CancellationToken cancellationToken)
    {
        var result = await linkService.SetOpenStateAsync(id, isOpen, GetAdminId(), GetIpHash(), cancellationToken);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? (isOpen ? "Link reopened." : "Link closed.")
            : result.ErrorMessage;
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPost]
    public async Task<IActionResult> Duplicate(int id, CancellationToken cancellationToken)
    {
        var (result, newLinkId) = await linkService.DuplicateAsync(id, GetAdminId(), GetIpHash(), cancellationToken);
        if (!result.Succeeded || newLinkId is null)
        {
            TempData["Error"] = result.ErrorMessage ?? "Could not duplicate link.";
            return RedirectToAction(nameof(Index));
        }

        TempData["Success"] = "Link duplicated as a closed draft. Review dates and open it when ready.";
        return RedirectToAction(nameof(Edit), new { id = newLinkId });
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPost]
    public async Task<IActionResult> Archive(int id, bool archive, CancellationToken cancellationToken)
    {
        var result = await linkService.ArchiveAsync(id, archive, GetAdminId(), GetIpHash(), cancellationToken);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? (archive ? "Link archived." : "Link unarchived.")
            : result.ErrorMessage;
        return RedirectToAction(nameof(Index), new { showArchived = !archive });
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPost]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var result = await linkService.DeleteAsync(id, GetAdminId(), GetIpHash(), cancellationToken);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "Registration link deleted."
            : result.ErrorMessage;
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPost]
    public async Task<IActionResult> PurgeIdDocs(int id, CancellationToken cancellationToken)
    {
        var (result, count) = await purgeService.PurgeLinkIdDocsAsync(id, GetAdminId(), GetIpHash(), "manual_admin_purge", cancellationToken);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? $"Purged {count} ID document file(s) for this link. Action recorded in Audit Log."
            : result.ErrorMessage;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Qr(int id, CancellationToken cancellationToken)
    {
        var link = await linkService.GetByIdAsync(id, cancellationToken);
        if (link is null)
        {
            return NotFound();
        }

        var url = linkService.BuildPublicUrl(link.Slug, GetRequestBaseUrl());
        var png = qrCodeService.GeneratePng(url, pixelsPerModule: 14);
        Response.Headers.XContentTypeOptions = "nosniff";
        var safeSlug = new string(link.Slug.Where(char.IsLetterOrDigit).ToArray());
        return File(png, "image/png", $"CricEntry-QR-{safeSlug}.png");
    }

    private async Task PopulateTournamentOptionsAsync(LinkFormViewModel model, CancellationToken cancellationToken)
    {
        var tournaments = await tournamentService.GetAllAsync(cancellationToken);
        model.TournamentIdsWithLogo = string.Join(",", tournaments.Where(t => t.HasLogo).Select(t => t.TournamentId));
        model.TournamentOptions = BuildTournamentOptions(tournaments, model.TournamentId);
    }

    private async Task PopulateExistingMetaAsync(int id, LinkFormViewModel model, CancellationToken cancellationToken)
    {
        await PopulateTournamentOptionsAsync(model, cancellationToken);
        var entity = await linkService.GetByIdAsync(id, cancellationToken);
        if (entity is not null)
        {
            model.Slug = entity.Slug;
            model.HasExistingBanner = entity.BannerPath is not null;
            model.PublicUrl = linkService.BuildPublicUrl(entity.Slug, GetRequestBaseUrl());
        }
    }

    private static IEnumerable<SelectListItem> BuildTournamentOptions(
        IReadOnlyList<TournamentListItem> tournaments,
        int? selectedId)
    {
        return tournaments.Select(t => new SelectListItem(
            t.EditionNumber > 1 ? $"{t.Name} (Edition {t.EditionNumber})" : t.Name,
            t.TournamentId.ToString(CultureInfo.InvariantCulture),
            selectedId == t.TournamentId));
    }

    private static LinkInput MapInput(LinkFormViewModel model) => new()
    {
        TournamentId = model.TournamentId,
        Title = model.Title,
        Details = model.Details,
        OpensAtIst = model.OpensAtIst,
        ExpiresAtIst = model.ExpiresAtIst,
        IsOpen = model.IsOpen,
        MaxRegistrations = model.MaxRegistrations,
        AgeCategoriesRaw = model.AgeCategoriesRaw,
        AgeOnDate = model.AgeOnDate,
        TshirtSizesRaw = model.TshirtSizesRaw,
        IdDocMode = model.IdDocMode,
        IdDocLabel = model.IdDocLabel,
        PurgeDocsAfterDays = model.PurgeDocsAfterDays,
        RemoveBanner = model.RemoveBanner
    };

    private static DateTime TrimToMinute(DateTime dt) =>
        new(dt.Year, dt.Month, dt.Day, dt.Hour, dt.Minute, 0, DateTimeKind.Unspecified);

    private string GetRequestBaseUrl() => $"{Request.Scheme}://{Request.Host}";
    private int GetAdminId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!, CultureInfo.InvariantCulture);
    private string GetIpHash() => ipHasher.Hash(HttpContext.Connection.RemoteIpAddress?.ToString());
}
