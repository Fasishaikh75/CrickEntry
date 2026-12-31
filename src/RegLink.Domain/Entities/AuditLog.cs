namespace RegLink.Domain.Entities;

public class AuditLog
{
    public long AuditId { get; set; }
    public DateTime AtUtc { get; set; }
    public int? AdminId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public string? EntityId { get; set; }
    public string? DetailsJson { get; set; }
    public string IpHash { get; set; } = string.Empty;

    public AdminUser? Admin { get; set; }
}
