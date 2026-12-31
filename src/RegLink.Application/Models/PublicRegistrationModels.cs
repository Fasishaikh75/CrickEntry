using RegLink.Domain.Enums;

namespace RegLink.Application.Models;

public sealed class PublicRegistrationInput
{
    public string BelongsFrom { get; set; } = string.Empty;
    public string Taluka { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string PlayerRole { get; set; } = string.Empty;
    public DateOnly? DateOfBirth { get; set; }
    public string AgeCategory { get; set; } = string.Empty;
    public bool? PlayedBefore { get; set; }
    public string ContactNo { get; set; } = string.Empty;
    public bool HasCricHeroes { get; set; }
    public string? CricHeroesMobile { get; set; }
    public string? Achievements { get; set; }
    public string Address { get; set; } = string.Empty;
    public string TshirtName { get; set; } = string.Empty;
    public int? TshirtNumber { get; set; }
    public string TshirtSize { get; set; } = string.Empty;
    public decimal? LowerWaistSize { get; set; }
    public decimal? LowerHeight { get; set; }
    public bool ConsentGiven { get; set; }
    public string? Website { get; set; } // Honeypot
}

public sealed record PublicRegistrationContext(
    int EditionNumber,
    IReadOnlyList<AgeCategoryRule> AgeCategories,
    DateOnly AgeOnDate,
    IReadOnlyList<string> TshirtSizes,
    IdDocMode IdDocMode,
    string IdDocLabel,
    DateOnly TodayIst);

public enum SubmissionOutcome
{
    Success = 1,
    ValidationError = 2,
    LinkUnavailable = 3,
    DuplicatePhone = 4,
    BotRejected = 5,
    NotFound = 6
}

public sealed record SubmissionResult(
    SubmissionOutcome Outcome,
    int? RegNumber = null,
    DateTime? SubmittedAtUtc = null,
    string? TournamentName = null,
    string? LinkTitle = null,
    LinkStatus? UnavailableStatus = null,
    string? DuplicateSubmittedIst = null,
    IDictionary<string, string>? FieldErrors = null,
    string? ErrorMessage = null);
