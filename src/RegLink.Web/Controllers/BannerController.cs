using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RegLink.Application.Services;

namespace RegLink.Web.Controllers;

/// <summary>
/// Serves only tournament logos and link banner/custom logos stored outside wwwroot.
/// Player photos and ID documents are NEVER served here.
/// </summary>
[AllowAnonymous]
public sealed class BannerController(
    ILinkService linkService,
    ITournamentService tournamentService,
    IFileStorageService fileStorage) : Controller
{
    [HttpGet("/r/{slug}/banner")]
    [ResponseCache(Duration = 300, Location = ResponseCacheLocation.Any)]
    public async Task<IActionResult> GetBanner(string slug, CancellationToken cancellationToken)
    {
        var link = await linkService.GetBySlugAsync(slug, cancellationToken);
        var path = link?.BannerPath ?? link?.Tournament.LogoPath;
        if (path is null)
        {
            return NotFound();
        }

        return ServeBannerFile(path);
    }

    [HttpGet("/t/{id:int}/logo")]
    [ResponseCache(Duration = 300, Location = ResponseCacheLocation.Any)]
    public async Task<IActionResult> GetTournamentLogo(int id, CancellationToken cancellationToken)
    {
        var tournament = await tournamentService.GetByIdAsync(id, cancellationToken);
        if (tournament?.LogoPath is null)
        {
            return NotFound();
        }

        return ServeBannerFile(tournament.LogoPath);
    }

    private IActionResult ServeBannerFile(string relativePath)
    {
        var fullPath = fileStorage.ResolveAbsolutePath(relativePath, UploadCategory.Banner);
        if (fullPath is null || !System.IO.File.Exists(fullPath))
        {
            return NotFound();
        }

        Response.Headers.XContentTypeOptions = "nosniff";
        var contentType = fileStorage.GetContentType(relativePath);
        return PhysicalFile(fullPath, contentType);
    }
}
