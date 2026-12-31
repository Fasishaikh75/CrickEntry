using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RegLink.Application.Models;
using RegLink.Application.Services;
using RegLink.Web.Areas.Admin.Models;

namespace RegLink.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Policy = "AdminOrStaff")]
public sealed class TournamentsController(
    ITournamentService tournamentService,
    IIpHasher ipHasher) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var items = await tournamentService.GetAllAsync(cancellationToken);
        return View(items);
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpGet]
    public IActionResult Create()
    {
        return View("Form", new TournamentFormViewModel());
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPost]
    public async Task<IActionResult> Create(TournamentFormViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View("Form", model);
        }

        await using var logoStream = model.LogoFile is { Length: > 0 } ? model.LogoFile.OpenReadStream() : null;
        var logoPayload = logoStream is not null && model.LogoFile is not null
            ? new UploadFilePayload(logoStream, model.LogoFile.FileName, model.LogoFile.Length)
            : null;

        var (result, _) = await tournamentService.CreateAsync(
            MapInput(model),
            logoPayload,
            GetAdminId(),
            GetIpHash(),
            cancellationToken);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Could not create tournament.");
            return View("Form", model);
        }

        TempData["Success"] = "Tournament created. Now create a registration link for it.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var entity = await tournamentService.GetByIdAsync(id, cancellationToken);
        if (entity is null)
        {
            return NotFound();
        }

        return View("Form", new TournamentFormViewModel
        {
            TournamentId = entity.TournamentId,
            Name = entity.Name,
            EditionNumber = entity.EditionNumber,
            Venue = entity.Venue,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate,
            HasExistingLogo = entity.LogoPath is not null
        });
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPost]
    public async Task<IActionResult> Edit(int id, TournamentFormViewModel model, CancellationToken cancellationToken)
    {
        model.TournamentId = id;
        if (!ModelState.IsValid)
        {
            return View("Form", model);
        }

        await using var logoStream = model.LogoFile is { Length: > 0 } ? model.LogoFile.OpenReadStream() : null;
        var logoPayload = logoStream is not null && model.LogoFile is not null
            ? new UploadFilePayload(logoStream, model.LogoFile.FileName, model.LogoFile.Length)
            : null;

        var result = await tournamentService.UpdateAsync(id, MapInput(model), logoPayload, GetAdminId(), GetIpHash(), cancellationToken);
        if (!result.Succeeded)
        {
            var existing = await tournamentService.GetByIdAsync(id, cancellationToken);
            model.HasExistingLogo = existing?.LogoPath is not null;
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Could not update tournament.");
            return View("Form", model);
        }

        TempData["Success"] = "Tournament updated.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPost]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var result = await tournamentService.DeleteAsync(id, GetAdminId(), GetIpHash(), cancellationToken);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "Tournament deleted."
            : result.ErrorMessage;
        return RedirectToAction(nameof(Index));
    }

    private static TournamentInput MapInput(TournamentFormViewModel model) => new()
    {
        Name = model.Name,
        EditionNumber = model.EditionNumber,
        Venue = model.Venue,
        StartDate = model.StartDate,
        EndDate = model.EndDate,
        RemoveLogo = model.RemoveLogo
    };

    private int GetAdminId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!, System.Globalization.CultureInfo.InvariantCulture);
    private string GetIpHash() => ipHasher.Hash(HttpContext.Connection.RemoteIpAddress?.ToString());
}
