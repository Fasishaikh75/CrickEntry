using RegLink.Domain.Enums;

namespace RegLink.Domain.Entities;

public class RegistrationLink
{
    public int LinkId { get; set; }
    public int TournamentId { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Details { get; set; } = string.Empty;
    public string? BannerPath { get; set; }
    public DateTime? OpensAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public bool IsOpen { get; set; } = true;
    public int? MaxRegistrations { get; set; }
    public string AgeCategoriesJson { get; set; } = "[]";
    public DateOnly? AgeOnDate { get; set; }
    public string TshirtSizesJson { get; set; } = "[\"XS\",\"S\",\"M\",\"L\",\"XL\",\"XXL\",\"3XL\"]";
    public IdDocMode IdDocMode { get; set; } = IdDocMode.Required;
    public string IdDocLabel { get; set; } = "Aadhaar card";
    public int NextRegNumber { get; set; } = 1;
    public bool IsArchived { get; set; }
    public int? PurgeDocsAfterDays { get; set; }
    public DateTime? DocsPurgedAtUtc { get; set; }
    public int CreatedBy { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public Tournament Tournament { get; set; } = null!;
    public AdminUser Creator { get; set; } = null!;
    public ICollection<Registration> Registrations { get; set; } = new List<Registration>();
}
