using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using RegLink.Application.Models;
using RegLink.Application.Services;
using RegLink.Domain.Enums;
using RegLink.Domain.Helpers;
using RegLink.Infrastructure.Persistence;
using RegLink.Web.Models;

namespace RegLink.Web.Controllers;

[AllowAnonymous]
public sealed class PublicRegistrationController(
    RegLinkDbContext db,
    IRegistrationSubmissionService submissionService,
    IFormTokenService formTokens,
    ITurnstileVerifier turnstile,
    IIpHasher ipHasher) : Controller
{
    [HttpGet("/r/{slug}")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Show(string slug, CancellationToken cancellationToken)
    {
        var link = await db.RegistrationLinks
            .AsNoTracking()
            .Include(l => l.Tournament)
            .FirstOrDefaultAsync(l => l.Slug == slug, cancellationToken);

        if (link is null || link.IsArchived)
        {
            return NotFound();
        }

        var nowUtc = IstTime.UtcNow;
        var activeCount = await db.Registrations
            .CountAsync(r => r.LinkId == link.LinkId && !r.IsDeleted, cancellationToken);

        var status = LinkStatusCalculator.ComputeStatus(
            link.IsOpen, link.OpensAtUtc, link.ExpiresAtUtc, link.MaxRegistrations, activeCount, nowUtc);

        if (status != LinkStatus.Open)
        {
            return View("Unavailable", new PublicUnavailableViewModel(
                link.Tournament.Name,
                link.Title,
                status,
                link.OpensAtUtc,
                link.ExpiresAtUtc,
                link.Tournament.Venue,
                link.BannerPath is not null || link.Tournament.LogoPath is not null,
                link.Slug));
        }

        var vm = BuildViewModel(link, activeCount, nowUtc, new PublicRegistrationInput(), new Dictionary<string, string>());
        return View("Form", vm);
    }

    [HttpPost("/r/{slug}")]
    [EnableRateLimiting("public-submit")]
    [RequestSizeLimit(12 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 12 * 1024 * 1024)]
    public async Task<IActionResult> Submit(
        string slug,
        [Bind(Prefix = "Input")] PublicRegistrationInput input,
        IFormFile? photo,
        IFormFile? idDoc,
        string? formToken,
        CancellationToken cancellationToken)
    {
        if (turnstile.IsEnabled)
        {
            var cfToken = Request.Form["cf-turnstile-response"].ToString();
            var ok = await turnstile.VerifyAsync(cfToken, HttpContext.Connection.RemoteIpAddress?.ToString(), cancellationToken);
            if (!ok)
            {
                return StatusCode(StatusCodes.Status400BadRequest, "Security verification failed. Please go back and try again.");
            }
        }

        await using var photoStream = photo is { Length: > 0 } ? photo.OpenReadStream() : null;
        await using var idDocStream = idDoc is { Length: > 0 } ? idDoc.OpenReadStream() : null;

        var photoPayload = photoStream is not null && photo is not null
            ? new UploadFilePayload(photoStream, photo.FileName, photo.Length)
            : null;
        var idDocPayload = idDocStream is not null && idDoc is not null
            ? new UploadFilePayload(idDocStream, idDoc.FileName, idDoc.Length)
            : null;

        var ipHash = ipHasher.Hash(HttpContext.Connection.RemoteIpAddress?.ToString());
        var result = await submissionService.SubmitAsync(
            slug, input, photoPayload, idDocPayload, formToken, ipHash, cancellationToken);

        if (result.Outcome == SubmissionOutcome.NotFound)
        {
            return NotFound();
        }

        if (result.Outcome == SubmissionOutcome.Success && result.RegNumber.HasValue)
        {
            var linkId = await db.RegistrationLinks
                .AsNoTracking()
                .Where(l => l.Slug == slug)
                .Select(l => l.LinkId)
                .FirstAsync(cancellationToken);

            var token = formTokens.ProtectSuccessToken(new RegistrationSuccessToken(
                linkId,
                result.RegNumber.Value,
                result.SubmittedAtUtc ?? IstTime.UtcNow,
                result.TournamentName ?? string.Empty,
                result.LinkTitle ?? string.Empty));

            return RedirectToAction(nameof(Done), new { slug, t = token });
        }

        var link = await db.RegistrationLinks
            .AsNoTracking()
            .Include(l => l.Tournament)
            .FirstOrDefaultAsync(l => l.Slug == slug, cancellationToken);

        if (link is null)
        {
            return NotFound();
        }

        var nowUtc = IstTime.UtcNow;
        var activeCount = await db.Registrations
            .CountAsync(r => r.LinkId == link.LinkId && !r.IsDeleted, cancellationToken);

        if (result.Outcome == SubmissionOutcome.LinkUnavailable)
        {
            Response.StatusCode = StatusCodes.Status403Forbidden;
            return View("Unavailable", new PublicUnavailableViewModel(
                link.Tournament.Name,
                link.Title,
                result.UnavailableStatus ?? LinkStatus.Closed,
                link.OpensAtUtc,
                link.ExpiresAtUtc,
                link.Tournament.Venue,
                link.BannerPath is not null || link.Tournament.LogoPath is not null,
                link.Slug));
        }

        var fieldErrors = result.FieldErrors is not null
            ? new Dictionary<string, string>(result.FieldErrors, StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // Preserve timing token so valid users don't lose grace window on typo retry.
        var vm = BuildViewModel(link, activeCount, nowUtc, input, fieldErrors, formToken);
        vm.BannerError = result.Outcome switch
        {
            SubmissionOutcome.DuplicatePhone => result.ErrorMessage,
            SubmissionOutcome.BotRejected => result.ErrorMessage,
            SubmissionOutcome.ValidationError => "Please check the highlighted fields below and re-select your photo/document if needed.",
            _ => result.ErrorMessage ?? "Could not complete registration."
        };

        if (result.Outcome == SubmissionOutcome.ValidationError)
        {
            Response.StatusCode = StatusCodes.Status400BadRequest;
        }
        else if (result.Outcome == SubmissionOutcome.DuplicatePhone)
        {
            Response.StatusCode = StatusCodes.Status409Conflict;
        }

        return View("Form", vm);
    }

    [HttpGet("/r/{slug}/done")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Done(string slug, string? t, CancellationToken cancellationToken)
    {
        var link = await db.RegistrationLinks
            .AsNoTracking()
            .Where(l => l.Slug == slug)
            .Select(l => new { l.LinkId, l.Title, TournamentName = l.Tournament.Name })
            .FirstOrDefaultAsync(cancellationToken);

        if (link is null)
        {
            return NotFound();
        }

        var payload = formTokens.UnprotectSuccessToken(t, link.LinkId);
        if (payload is null)
        {
            return RedirectToAction(nameof(Show), new { slug });
        }

        var regCode = $"REG-{payload.RegNumber:D4}";
        var trackPath = $"/r/{slug}/status";
        var trackFullUrl = $"{Request.Scheme}://{Request.Host}{trackPath}";
        var submittedIst = IstTime.FormatIst(payload.SubmittedAtUtc);
        var waText = string.Join('\n',
        [
            $"✅ *Registration Confirmed!*",
            $"Tournament: {payload.TournamentName}",
            $"Link: {payload.LinkTitle}",
            $"Registration No: *{regCode}*",
            $"Submitted: {submittedIst}",
            $"Track Status: {trackFullUrl}"
        ]);
        var waUrl = $"https://wa.me/?text={Uri.EscapeDataString(waText)}";

        return View("Success", new PublicSuccessViewModel(
            slug,
            payload.TournamentName,
            payload.LinkTitle,
            regCode,
            submittedIst,
            trackPath,
            waUrl));
    }

    private PublicRegistrationViewModel BuildViewModel(
        RegLink.Domain.Entities.RegistrationLink link,
        int activeCount,
        DateTime nowUtc,
        PublicRegistrationInput input,
        Dictionary<string, string> fieldErrors,
        string? existingToken = null)
    {
        var categories = LinkStatusCalculator.DeserializeAgeCategories(link.AgeCategoriesJson);
        if (categories.Count == 0)
        {
            categories = [new AgeCategoryRule { Name = "Open" }];
        }

        var sizes = LinkStatusCalculator.DeserializeTshirtSizes(link.TshirtSizesJson);
        var ageOnDate = link.AgeOnDate ?? IstTime.TodayIst(nowUtc);

        return new PublicRegistrationViewModel
        {
            Slug = link.Slug,
            LinkId = link.LinkId,
            TournamentName = link.Tournament.Name,
            EditionNumber = link.Tournament.EditionNumber,
            Venue = link.Tournament.Venue,
            StartDate = link.Tournament.StartDate,
            EndDate = link.Tournament.EndDate,
            LinkTitle = link.Title,
            Details = link.Details,
            HasBanner = link.BannerPath is not null || link.Tournament.LogoPath is not null,
            ExpiresAtUtc = link.ExpiresAtUtc,
            ServerNowUtc = nowUtc,
            ActiveCount = activeCount,
            MaxRegistrations = link.MaxRegistrations,
            AgeOnDate = ageOnDate,
            AgeCategories = categories,
            TshirtSizes = sizes,
            IdDocMode = link.IdDocMode,
            IdDocLabel = link.IdDocLabel,
            FormToken = !string.IsNullOrWhiteSpace(existingToken)
                ? existingToken
                : formTokens.ProtectFormTiming(link.LinkId, nowUtc),
            Input = input,
            FieldErrors = fieldErrors
        };
    }
}
