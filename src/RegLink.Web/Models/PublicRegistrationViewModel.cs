using RegLink.Application.Models;
using RegLink.Domain.Enums;

namespace RegLink.Web.Models;

public sealed class PublicRegistrationViewModel
{
    public string Slug { get; set; } = string.Empty;
    public int LinkId { get; set; }
    public string TournamentName { get; set; } = string.Empty;
    public int EditionNumber { get; set; }
    public string Venue { get; set; } = string.Empty;
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public string LinkTitle { get; set; } = string.Empty;
    public string Details { get; set; } = string.Empty;
    public bool HasBanner { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime ServerNowUtc { get; set; }
    public int ActiveCount { get; set; }
    public int? MaxRegistrations { get; set; }
    public DateOnly AgeOnDate { get; set; }
    public IReadOnlyList<AgeCategoryRule> AgeCategories { get; set; } = [];
    public IReadOnlyList<string> TshirtSizes { get; set; } = [];
    public IdDocMode IdDocMode { get; set; }
    public string IdDocLabel { get; set; } = "Aadhaar card";
    public string FormToken { get; set; } = string.Empty;
    public PublicRegistrationInput Input { get; set; } = new();
    public Dictionary<string, string> FieldErrors { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public string? BannerError { get; set; }
}

public sealed record PublicUnavailableViewModel(
    string TournamentName,
    string LinkTitle,
    LinkStatus Status,
    DateTime? OpensAtUtc,
    DateTime ExpiresAtUtc,
    string Venue,
    bool HasBanner,
    string Slug);

public sealed record PublicSuccessViewModel(
    string Slug,
    string TournamentName,
    string LinkTitle,
    string RegistrationCode,
    string SubmittedIst,
    string TrackUrl,
    string WhatsAppUrl);

public sealed class TrackStatusViewModel
{
    public string? Slug { get; set; }
    public string? ScopedTournamentName { get; set; }
    public string? ScopedLinkTitle { get; set; }
    public bool ScopedHasBanner { get; set; }
    public string RegistrationCode { get; set; } = string.Empty;
    public string MobileNumber { get; set; } = string.Empty;
    public bool Searched { get; set; }
    public string? ErrorMessage { get; set; }
    public IReadOnlyList<TrackedRegistrationCard> Results { get; set; } = [];
}

public sealed record TrackedRegistrationCard(
    string Slug,
    string TournamentName,
    int EditionNumber,
    string Venue,
    string LinkTitle,
    string RegistrationCode,
    string PlayerName,
    string PlayerRole,
    string AgeCategory,
    string JerseySummary,
    RegistrationStatus Status,
    string? ReviewReason,
    string SubmittedIst,
    string? AuctionBadge,
    string? AuctionDetail,
    string AuctionTone);
