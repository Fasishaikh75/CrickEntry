using RegLink.Domain.Enums;

namespace RegLink.Application.Models;

public sealed class AgeCategoryRule
{
    public string Name { get; set; } = string.Empty;
    public int? MinAge { get; set; }
    public int? MaxAge { get; set; }
}

public sealed record TournamentListItem(
    int TournamentId,
    string Name,
    int EditionNumber,
    string Venue,
    DateOnly? StartDate,
    DateOnly? EndDate,
    int LinkCount,
    int RegistrationCount,
    DateTime CreatedAtUtc,
    bool HasLogo = false);

public sealed class TournamentInput
{
    public string Name { get; set; } = string.Empty;
    public int EditionNumber { get; set; } = 1;
    public string Venue { get; set; } = string.Empty;
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public bool RemoveLogo { get; set; }
}

public sealed record LinkListItem(
    int LinkId,
    int TournamentId,
    string TournamentName,
    int EditionNumber,
    string Slug,
    string Title,
    DateTime? OpensAtUtc,
    DateTime ExpiresAtUtc,
    bool IsOpen,
    bool IsArchived,
    int? MaxRegistrations,
    int ActiveRegistrationCount,
    LinkStatus ComputedStatus,
    string TimeLeftText,
    string PublicUrl,
    string WhatsAppShareUrl,
    bool HasBanner);

public sealed class LinkInput
{
    public int TournamentId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Details { get; set; } = string.Empty;
    public DateTime? OpensAtIst { get; set; }
    public DateTime ExpiresAtIst { get; set; }
    public bool IsOpen { get; set; } = true;
    public int? MaxRegistrations { get; set; }
    public string AgeCategoriesRaw { get; set; } = string.Empty;
    public DateOnly? AgeOnDate { get; set; }
    public string TshirtSizesRaw { get; set; } = "XS,S,M,L,XL,XXL,3XL";
    public IdDocMode IdDocMode { get; set; } = IdDocMode.Required;
    public string IdDocLabel { get; set; } = "Aadhaar card";
    public int? PurgeDocsAfterDays { get; set; }
    public bool RemoveBanner { get; set; }
}

public sealed record UploadFilePayload(
    Stream Content,
    string OriginalFileName,
    long Length);

public sealed record SavedFileResult(
    bool Succeeded,
    string? RelativePath,
    string? ErrorMessage)
{
    public static SavedFileResult Ok(string relativePath) => new(true, relativePath, null);
    public static SavedFileResult Fail(string error) => new(false, null, error);
}
