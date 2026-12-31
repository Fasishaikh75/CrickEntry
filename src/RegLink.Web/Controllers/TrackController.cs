using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using RegLink.Domain.Enums;
using RegLink.Domain.Helpers;
using RegLink.Infrastructure.Persistence;
using RegLink.Web.Models;

namespace RegLink.Web.Controllers;

[AllowAnonymous]
public sealed partial class TrackController(RegLinkDbContext db) : Controller
{
    [HttpGet("/track")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Index() => View(new TrackStatusViewModel());

    [HttpGet("/r/{slug}/status")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> LinkStatusPage(string slug, CancellationToken cancellationToken)
    {
        var link = await db.RegistrationLinks
            .AsNoTracking()
            .Where(l => l.Slug == slug && !l.IsArchived)
            .Select(l => new
            {
                l.Slug,
                l.Title,
                TournamentName = l.Tournament.Name,
                HasBanner = l.BannerPath != null || l.Tournament.LogoPath != null
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (link is null)
        {
            return NotFound();
        }

        return View("Index", new TrackStatusViewModel
        {
            Slug = link.Slug,
            ScopedTournamentName = link.TournamentName,
            ScopedLinkTitle = link.Title,
            ScopedHasBanner = link.HasBanner
        });
    }

    [HttpPost("/track")]
    [EnableRateLimiting("track-status")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public Task<IActionResult> CheckGlobal(
        string? registrationCode,
        string? mobileNumber,
        CancellationToken cancellationToken)
        => LookupAsync(null, registrationCode, mobileNumber, cancellationToken);

    [HttpPost("/r/{slug}/status")]
    [EnableRateLimiting("track-status")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public Task<IActionResult> CheckForLink(
        string slug,
        string? registrationCode,
        string? mobileNumber,
        CancellationToken cancellationToken)
        => LookupAsync(slug, registrationCode, mobileNumber, cancellationToken);

    private async Task<IActionResult> LookupAsync(
        string? slug,
        string? registrationCode,
        string? mobileNumber,
        CancellationToken cancellationToken)
    {
        var vm = new TrackStatusViewModel
        {
            Slug = slug,
            RegistrationCode = (registrationCode ?? string.Empty).Trim(),
            MobileNumber = (mobileNumber ?? string.Empty).Trim(),
            Searched = true
        };

        if (!string.IsNullOrWhiteSpace(slug))
        {
            var link = await db.RegistrationLinks
                .AsNoTracking()
                .Where(l => l.Slug == slug && !l.IsArchived)
                .Select(l => new
                {
                    l.Title,
                    TournamentName = l.Tournament.Name,
                    HasBanner = l.BannerPath != null || l.Tournament.LogoPath != null
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (link is null)
            {
                return NotFound();
            }

            vm.ScopedTournamentName = link.TournamentName;
            vm.ScopedLinkTitle = link.Title;
            vm.ScopedHasBanner = link.HasBanner;
        }

        var regNumber = ParseRegistrationNumber(vm.RegistrationCode);
        var normalizedPhone = PhoneNormalizer.Normalize(vm.MobileNumber);

        if (!regNumber.HasValue)
        {
            vm.ErrorMessage = "Please enter a valid Registration Number (for example: REG-0001 or 1).";
            return View("Index", vm);
        }

        if (!PhoneNormalizer.IsValidIndianMobile(normalizedPhone))
        {
            vm.ErrorMessage = "Please enter a valid 10-digit registered mobile number.";
            return View("Index", vm);
        }

        var query = db.Registrations
            .AsNoTracking()
            .Where(r => !r.IsDeleted && r.RegNumber == regNumber.Value && r.ContactNo == normalizedPhone);

        if (!string.IsNullOrWhiteSpace(slug))
        {
            query = query.Where(r => r.Link.Slug == slug);
        }

        var matches = await query
            .OrderByDescending(r => r.SubmittedAtUtc)
            .Take(5)
            .Select(r => new
            {
                r.RegistrationId,
                r.Link.Slug,
                r.Link.TournamentId,
                TournamentName = r.Link.Tournament.Name,
                r.Link.Tournament.EditionNumber,
                r.Link.Tournament.Venue,
                LinkTitle = r.Link.Title,
                r.RegNumber,
                r.FullName,
                r.PlayerRole,
                r.AgeCategory,
                r.TshirtName,
                r.TshirtNumber,
                r.TshirtSize,
                r.Status,
                r.ReviewReason,
                r.SubmittedAtUtc
            })
            .ToListAsync(cancellationToken);

        if (matches.Count == 0)
        {
            vm.ErrorMessage = "No matching registration found. Please verify both your Registration Number and registered mobile number.";
            return View("Index", vm);
        }

        // Load auction status if an auction exists for the matched tournament(s).
        var regIds = matches.Select(m => m.RegistrationId).ToList();
        var lots = await db.AuctionLots
            .AsNoTracking()
            .Where(l => regIds.Contains(l.RegistrationId))
            .Select(l => new
            {
                l.RegistrationId,
                l.Status,
                l.SoldPrice,
                l.SaleOrder,
                TeamName = l.SoldToTeam != null ? l.SoldToTeam.TeamName : null
            })
            .ToListAsync(cancellationToken);

        var captainTeams = await db.AuctionTeams
            .AsNoTracking()
            .Where(t => t.CaptainRegistrationId.HasValue && regIds.Contains(t.CaptainRegistrationId.Value))
            .Select(t => new { RegId = t.CaptainRegistrationId!.Value, t.TeamName })
            .ToListAsync(cancellationToken);

        var lotMap = lots.ToDictionary(l => l.RegistrationId);
        var capMap = captainTeams.ToDictionary(c => c.RegId, c => c.TeamName);

        var cards = new List<TrackedRegistrationCard>(matches.Count);
        foreach (var m in matches)
        {
            string? aucBadge = null;
            string? aucDetail = null;
            var aucTone = "neutral";

            if (capMap.TryGetValue(m.RegistrationId, out var capTeam))
            {
                aucBadge = "TEAM CAPTAIN";
                aucDetail = $"Appointed captain of {capTeam}";
                aucTone = "gold";
            }
            else if (lotMap.TryGetValue(m.RegistrationId, out var lot))
            {
                switch (lot.Status)
                {
                    case AuctionLotStatus.Sold:
                        aucBadge = "SELECTED";
                        aucDetail = lot.TeamName is not null
                            ? $"Picked by {lot.TeamName}" + (lot.SoldPrice.HasValue && lot.SoldPrice.Value > 0 ? $" ({lot.SoldPrice.Value} pts)" : string.Empty)
                            : "Selected in auction";
                        aucTone = "green";
                        break;
                    case AuctionLotStatus.InBowl:
                        aucBadge = "IN AUCTION POOL";
                        aucDetail = "Eligible for the upcoming live player draw.";
                        aucTone = "blue";
                        break;
                    case AuctionLotStatus.Unsold:
                        aucBadge = "UNSOLD";
                        aucDetail = "Not picked in the latest round — stay tuned for next round.";
                        aucTone = "amber";
                        break;
                }
            }

            cards.Add(new TrackedRegistrationCard(
                m.Slug,
                m.TournamentName,
                m.EditionNumber,
                m.Venue,
                m.LinkTitle,
                $"REG-{m.RegNumber:D4}",
                m.FullName,
                m.PlayerRole,
                m.AgeCategory,
                $"{m.TshirtName.ToUpperInvariant()} #{m.TshirtNumber} · {m.TshirtSize}",
                m.Status,
                m.Status == RegistrationStatus.Rejected ? m.ReviewReason : null,
                IstTime.FormatIst(m.SubmittedAtUtc),
                aucBadge,
                aucDetail,
                aucTone));
        }

        vm.Results = cards;
        return View("Index", vm);
    }

    private static int? ParseRegistrationNumber(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var match = RegDigitsRegex().Match(raw.Trim());
        if (!match.Success) return null;
        return int.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var num) && num > 0
            ? num
            : null;
    }

    [GeneratedRegex(@"^(?:REG[-\s]*)?0*(\d{1,7})$", RegexOptions.IgnoreCase)]
    private static partial Regex RegDigitsRegex();
}
