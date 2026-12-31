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
public sealed class AuctionController(
    IAuctionService auctionService,
    ITournamentService tournamentService,
    IIpHasher ipHasher) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var auctions = await auctionService.GetAllAsync(cancellationToken);
        var tournaments = await tournamentService.GetAllAsync(cancellationToken);
        ViewData["Tournaments"] = tournaments;
        return View(auctions);
    }

    [HttpGet]
    public async Task<IActionResult> OpenForTournament(int tournamentId, CancellationToken cancellationToken)
    {
        var existingId = await auctionService.GetAuctionIdByTournamentAsync(tournamentId, cancellationToken);
        if (existingId.HasValue)
        {
            return RedirectToAction(nameof(Setup), new { id = existingId.Value });
        }

        if (!User.IsInRole(UserRoleValues.Admin))
        {
            TempData["Error"] = "No auction has been created for this tournament yet.";
            return RedirectToAction(nameof(Index));
        }

        var tournament = await tournamentService.GetByIdAsync(tournamentId, cancellationToken);
        if (tournament is null) return NotFound();

        var (result, auctionId) = await auctionService.CreateOrOpenForTournamentAsync(
            new CreateAuctionInput
            {
                TournamentId = tournamentId,
                Title = $"{tournament.Name} — Player Auction",
                StartingPoints = 1000,
                BaseBid = 10
            },
            GetAdminId(),
            GetIpHash(),
            cancellationToken);

        if (!result.Succeeded || !auctionId.HasValue)
        {
            TempData["Error"] = result.ErrorMessage ?? "Could not create auction.";
            return RedirectToAction(nameof(Index));
        }

        TempData["Success"] = "Auction created and registered players pulled into the bowl! Add your teams/captains below.";
        return RedirectToAction(nameof(Setup), new { id = auctionId.Value });
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPost]
    public async Task<IActionResult> Create(CreateAuctionInput input, CancellationToken cancellationToken)
    {
        var (result, auctionId) = await auctionService.CreateOrOpenForTournamentAsync(
            input, GetAdminId(), GetIpHash(), cancellationToken);

        if (!result.Succeeded || !auctionId.HasValue)
        {
            TempData["Error"] = result.ErrorMessage ?? "Could not create auction.";
            return RedirectToAction(nameof(Index));
        }

        TempData["Success"] = "Auction ready! Add teams/captains and launch the live screen.";
        return RedirectToAction(nameof(Setup), new { id = auctionId.Value });
    }

    [HttpGet]
    public async Task<IActionResult> Setup(int id, CancellationToken cancellationToken)
    {
        var vm = await auctionService.GetSetupAsync(id, cancellationToken);
        if (vm is null) return NotFound();
        return View(vm);
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPost]
    public async Task<IActionResult> UpdateSettings(int id, AuctionSettingsInput input, CancellationToken cancellationToken)
    {
        var result = await auctionService.UpdateSettingsAsync(id, input, GetAdminId(), GetIpHash(), cancellationToken);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded ? "Auction settings saved." : result.ErrorMessage;
        return RedirectToAction(nameof(Setup), new { id });
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPost]
    public async Task<IActionResult> SyncPlayers(int id, bool approvedOnly = false, CancellationToken cancellationToken = default)
    {
        var (result, added) = await auctionService.SyncPlayersIntoBowlAsync(id, approvedOnly, GetAdminId(), GetIpHash(), cancellationToken);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? (added > 0 ? $"Added {added} new player(s) to the bowl." : "All eligible players are already in the auction.")
            : result.ErrorMessage;
        return RedirectToAction(nameof(Setup), new { id });
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPost]
    public async Task<IActionResult> SaveTeam(int id, AuctionTeamInput input, CancellationToken cancellationToken)
    {
        var result = await auctionService.SaveTeamAsync(id, input, GetAdminId(), GetIpHash(), cancellationToken);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? (input.TeamId.HasValue ? "Team updated." : "Team added!")
            : result.ErrorMessage;
        return RedirectToAction(nameof(Setup), new { id });
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPost]
    public async Task<IActionResult> DeleteTeam(int id, int teamId, CancellationToken cancellationToken)
    {
        var result = await auctionService.DeleteTeamAsync(id, teamId, GetAdminId(), GetIpHash(), cancellationToken);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded ? "Team removed." : result.ErrorMessage;
        return RedirectToAction(nameof(Setup), new { id });
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPost]
    public async Task<IActionResult> SetStatus(int id, AuctionStatus status, CancellationToken cancellationToken)
    {
        var result = await auctionService.SetStatusAsync(id, status, GetAdminId(), GetIpHash(), cancellationToken);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? $"Auction status set to {status.Display()}."
            : result.ErrorMessage;

        if (result.Succeeded && status == AuctionStatus.Live)
        {
            return RedirectToAction(nameof(Live), new { id });
        }

        return RedirectToAction(nameof(Setup), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Live(int id, CancellationToken cancellationToken)
    {
        var state = await auctionService.GetLiveStateAsync(id, cancellationToken);
        if (state is null) return NotFound();
        return View(state);
    }

    [HttpGet]
    public async Task<IActionResult> State(int id, CancellationToken cancellationToken)
    {
        var state = await auctionService.GetLiveStateAsync(id, cancellationToken);
        return state is null ? NotFound() : Json(state);
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPost]
    public async Task<IActionResult> PickChit(int id, CancellationToken cancellationToken)
    {
        var res = await auctionService.PickRandomChitAsync(id, GetAdminId(), GetIpHash(), cancellationToken);
        return res.Succeeded ? Json(res) : BadRequest(res);
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPost]
    public async Task<IActionResult> Sold(int id, [FromBody] SoldRequest req, CancellationToken cancellationToken)
    {
        if (req is null) return BadRequest(new AuctionActionResult(false, "Invalid request."));
        var res = await auctionService.MarkSoldAsync(id, req.LotId, req.TeamId, req.Price, GetAdminId(), GetIpHash(), cancellationToken);
        return res.Succeeded ? Json(res) : BadRequest(res);
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPost]
    public async Task<IActionResult> Unsold(int id, [FromBody] LotRequest req, CancellationToken cancellationToken)
    {
        if (req is null) return BadRequest(new AuctionActionResult(false, "Invalid request."));
        var res = await auctionService.MarkUnsoldAsync(id, req.LotId, GetAdminId(), GetIpHash(), cancellationToken);
        return res.Succeeded ? Json(res) : BadRequest(res);
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPost]
    public async Task<IActionResult> Undo(int id, CancellationToken cancellationToken)
    {
        var res = await auctionService.UndoLastSaleAsync(id, GetAdminId(), GetIpHash(), cancellationToken);
        return res.Succeeded ? Json(res) : BadRequest(res);
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPost]
    public async Task<IActionResult> RequeueUnsold(int id, CancellationToken cancellationToken)
    {
        var res = await auctionService.PutUnsoldBackInBowlAsync(id, GetAdminId(), GetIpHash(), cancellationToken);
        return res.Succeeded ? Json(res) : BadRequest(res);
    }

    [HttpGet]
    public async Task<IActionResult> Results(int id, string? search = null, string? role = null, CancellationToken cancellationToken = default)
    {
        var vm = await auctionService.GetResultsAsync(id, search, role, cancellationToken);
        if (vm is null) return NotFound();
        ViewData["Search"] = search;
        ViewData["Role"] = role;
        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> ExportExcel(int id, CancellationToken cancellationToken)
    {
        var file = await auctionService.ExportResultsExcelAsync(id, GetAdminId(), GetIpHash(), cancellationToken);
        if (!file.Succeeded || file.Content is null)
        {
            TempData["Error"] = file.ErrorMessage ?? "Could not export auction results.";
            return RedirectToAction(nameof(Results), new { id });
        }

        Response.Headers.XContentTypeOptions = "nosniff";
        return File(file.Content, file.ContentType!, file.FileName!);
    }

    public sealed record SoldRequest(long LotId, int TeamId, int Price);
    public sealed record LotRequest(long LotId);

    private int GetAdminId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!, CultureInfo.InvariantCulture);
    private string GetIpHash() => ipHasher.Hash(HttpContext.Connection.RemoteIpAddress?.ToString());
}
