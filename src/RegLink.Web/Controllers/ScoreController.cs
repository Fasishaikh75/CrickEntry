using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RegLink.Application.Services;

namespace RegLink.Web.Controllers;

[AllowAnonymous]
public sealed class ScoreController(IScoringService scoringService) : Controller
{
    [HttpGet("/score/{code}")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Show(string code, CancellationToken cancellationToken)
    {
        var state = await scoringService.GetLiveStateByCodeAsync(code, cancellationToken);
        if (state is null) return NotFound();
        return View(state);
    }

    [HttpGet("/score/{code}/data")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Data(string code, CancellationToken cancellationToken)
    {
        var state = await scoringService.GetLiveStateByCodeAsync(code, cancellationToken);
        return state is null ? NotFound() : Json(state);
    }
}
