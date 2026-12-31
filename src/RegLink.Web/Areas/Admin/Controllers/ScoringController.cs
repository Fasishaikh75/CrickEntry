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
public sealed class ScoringController(
    IScoringService scoringService,
    ITournamentService tournamentService,
    IIpHasher ipHasher) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(int? tournamentId = null, CancellationToken cancellationToken = default)
    {
        var tournaments = await tournamentService.GetAllAsync(cancellationToken);
        var teams = await scoringService.GetAvailableTeamsAsync(cancellationToken);
        var matches = await scoringService.GetAllMatchesAsync(tournamentId, cancellationToken);

        ViewData["Tournaments"] = tournaments;
        ViewData["Teams"] = teams;
        ViewData["SelectedTournamentId"] = tournamentId;
        return View(matches);
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPost]
    public async Task<IActionResult> Create(CreateMatchInput input, CancellationToken cancellationToken)
    {
        var (result, matchId) = await scoringService.CreateMatchAsync(input, GetAdminId(), GetIpHash(), cancellationToken);
        if (!result.Succeeded || !matchId.HasValue)
        {
            TempData["Error"] = result.ErrorMessage ?? "Could not create match.";
            return RedirectToAction(nameof(Index), input.TournamentId > 0 ? new { tournamentId = input.TournamentId } : null);
        }

        TempData["Success"] = "Match created! Record the toss to start live scoring.";
        return RedirectToAction(nameof(Scorer), new { id = matchId.Value });
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPost]
    public async Task<IActionResult> GenerateFixtures(GenerateFixturesInput input, CancellationToken cancellationToken)
    {
        var (result, created, skipped) = await scoringService.GenerateFixturesAsync(input, GetAdminId(), GetIpHash(), cancellationToken);
        if (!result.Succeeded)
        {
            TempData["Error"] = result.ErrorMessage ?? "Could not generate fixtures.";
        }
        else if (created == 0 && skipped > 0)
        {
            TempData["Info"] = $"All {skipped} matching fixture(s) are already scheduled — no duplicates added.";
        }
        else
        {
            TempData["Success"] = skipped > 0
                ? $"Generated {created} new match fixture(s) ({skipped} duplicate pairing(s) skipped)."
                : $"Generated {created} match fixture(s)! Ready to score.";
        }

        return RedirectToAction(nameof(Index), new { tournamentId = input.TournamentId });
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPost]
    public async Task<IActionResult> DeleteMatch(int id, int? tournamentId = null, CancellationToken cancellationToken = default)
    {
        var result = await scoringService.DeleteScheduledMatchAsync(id, GetAdminId(), GetIpHash(), cancellationToken);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "Scheduled match deleted."
            : (result.ErrorMessage ?? "Could not delete match.");
        return RedirectToAction(nameof(Index), tournamentId.HasValue ? new { tournamentId } : null);
    }

    [HttpGet]
    public async Task<IActionResult> Scorer(int id, CancellationToken cancellationToken)
    {
        var state = await scoringService.GetLiveStateByIdAsync(id, cancellationToken);
        if (state is null) return NotFound();
        return View(state);
    }

    [HttpGet]
    public async Task<IActionResult> State(int id, CancellationToken cancellationToken)
    {
        var state = await scoringService.GetLiveStateByIdAsync(id, cancellationToken);
        return state is null ? NotFound() : Json(state);
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPost]
    public async Task<IActionResult> Start(int id, [FromBody] StartMatchInput input, CancellationToken cancellationToken)
    {
        var res = await scoringService.StartMatchAsync(id, input, GetAdminId(), GetIpHash(), cancellationToken);
        return res.Succeeded ? Json(res) : BadRequest(res);
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPost]
    public async Task<IActionResult> SetCrease(int id, [FromBody] SetCreaseInput input, CancellationToken cancellationToken)
    {
        var res = await scoringService.SetCreasePlayersAsync(id, input, cancellationToken);
        return res.Succeeded ? Json(res) : BadRequest(res);
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPost]
    public async Task<IActionResult> Ball(int id, [FromBody] RecordBallInput input, CancellationToken cancellationToken)
    {
        var res = await scoringService.RecordBallAsync(id, input, GetAdminId(), GetIpHash(), cancellationToken);
        return res.Succeeded ? Json(res) : BadRequest(res);
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPost]
    public async Task<IActionResult> Undo(int id, CancellationToken cancellationToken)
    {
        var res = await scoringService.UndoLastBallAsync(id, cancellationToken);
        return res.Succeeded ? Json(res) : BadRequest(res);
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPost]
    public async Task<IActionResult> EndInnings(int id, CancellationToken cancellationToken)
    {
        var res = await scoringService.EndInningsEarlyAsync(id, GetAdminId(), GetIpHash(), cancellationToken);
        return res.Succeeded ? Json(res) : BadRequest(res);
    }

    [HttpGet]
    public async Task<IActionResult> Standings(int tournamentId, CancellationToken cancellationToken)
    {
        var vm = await scoringService.GetStandingsAsync(tournamentId, cancellationToken);
        if (vm is null) return NotFound();
        return View(vm);
    }

    private int GetAdminId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!, CultureInfo.InvariantCulture);
    private string GetIpHash() => ipHasher.Hash(HttpContext.Connection.RemoteIpAddress?.ToString());
}
