using RegLink.Domain.Enums;

namespace RegLink.Domain.Entities;

public class Registration
{
    public long RegistrationId { get; set; }
    public int LinkId { get; set; }
    public int RegNumber { get; set; }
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
    public string PhotoPath { get; set; } = string.Empty;
    public string? IdDocPath { get; set; }
    public bool ConsentGiven { get; set; }
    public DateTime ConsentAtUtc { get; set; }
    public RegistrationStatus Status { get; set; } = RegistrationStatus.Pending;
    public int? ReviewedBy { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public string? ReviewReason { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime SubmittedAtUtc { get; set; }
    public string IpHash { get; set; } = string.Empty;

    public RegistrationLink Link { get; set; } = null!;
    public AdminUser? Reviewer { get; set; }
}
