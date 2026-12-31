using RegLink.Domain.Enums;

namespace RegLink.Application.Models;

public sealed class RegistrationFilterQuery
{
    public int LinkId { get; set; }
    public string? Search { get; set; }
    public RegistrationStatus? Status { get; set; }
    public string? Role { get; set; }
    public string? AgeCategory { get; set; }
    public string? TshirtSize { get; set; }
    public bool? PlayedBefore { get; set; }
    public bool DuplicateJerseyOnly { get; set; }
    public string? SortBy { get; set; }
    public bool SortAsc { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 50;
}

public sealed record RegistrationListItem(
    long RegistrationId,
    int RegNumber,
    string FullName,
    string PlayerRole,
    string BelongsFrom,
    string Taluka,
    string ContactNo,
    DateOnly DateOfBirth,
    int Age,
    string AgeCategory,
    bool? PlayedBefore,
    string TshirtName,
    int TshirtNumber,
    string TshirtSize,
    RegistrationStatus Status,
    DateTime SubmittedAtUtc,
    bool HasDuplicateJersey,
    bool HasIdDoc);

public sealed record RegistrationCounts(
    int Total,
    int Pending,
    int Approved,
    int Rejected,
    int DuplicateJerseyNumbers);

public sealed record RegistrationListResult(
    int LinkId,
    string LinkTitle,
    string TournamentName,
    int EditionNumber,
    string Slug,
    IReadOnlyList<string> AvailableCategories,
    IReadOnlyList<string> AvailableSizes,
    IReadOnlyList<RegistrationListItem> Items,
    RegistrationCounts Counts,
    int Page,
    int TotalPages,
    int FilteredCount);

public sealed class RegistrationEditInput
{
    public string BelongsFrom { get; set; } = string.Empty;
    public string Taluka { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string PlayerRole { get; set; } = string.Empty;
    public DateOnly DateOfBirth { get; set; }
    public string AgeCategory { get; set; } = string.Empty;
    public bool? PlayedBefore { get; set; }
    public string ContactNo { get; set; } = string.Empty;
    public bool HasCricHeroes { get; set; }
    public string? CricHeroesMobile { get; set; }
    public string? Achievements { get; set; }
    public string Address { get; set; } = string.Empty;
    public string TshirtName { get; set; } = string.Empty;
    public int TshirtNumber { get; set; }
    public string TshirtSize { get; set; } = string.Empty;
    public decimal LowerWaistSize { get; set; }
    public decimal LowerHeight { get; set; }
}

public enum ExportFilterMode
{
    Active = 1,   // All non-rejected (default)
    Approved = 2, // Approved only
    All = 3       // All non-deleted
}

public sealed record ExportFileResult(
    bool Succeeded,
    byte[]? Content,
    string? ContentType,
    string? FileName,
    string? ErrorMessage = null);
