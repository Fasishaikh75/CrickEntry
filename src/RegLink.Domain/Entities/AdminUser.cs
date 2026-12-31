using RegLink.Domain.Enums;

namespace RegLink.Domain.Entities;

public class AdminUser
{
    public int AdminId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public UserRole Role { get; set; } = UserRole.Staff;
    public int FailedAttempts { get; set; }
    public DateTime? LockedUntilUtc { get; set; }
    public bool MustChangePassword { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }

    public ICollection<RegistrationLink> CreatedLinks { get; set; } = new List<RegistrationLink>();
    public ICollection<Registration> ReviewedRegistrations { get; set; } = new List<Registration>();
    public ICollection<AuditLog> AuditLogs { get; set; } = new List<AuditLog>();
}
