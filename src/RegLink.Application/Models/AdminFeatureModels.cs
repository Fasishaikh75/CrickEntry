using RegLink.Domain.Enums;

namespace RegLink.Application.Models;

public sealed record AdminUserListItem(
    int AdminId,
    string Username,
    UserRole Role,
    bool IsActive,
    bool MustChangePassword,
    int FailedAttempts,
    DateTime? LockedUntilUtc,
    DateTime CreatedAtUtc);

public sealed class CreateUserInput
{
    public string Username { get; set; } = string.Empty;
    public string InitialPassword { get; set; } = string.Empty;
    public UserRole Role { get; set; } = UserRole.Staff;
}

public sealed record DashboardBarItem(string Label, int Count, int Percent);

public sealed record DashboardLinkSummary(
    int LinkId,
    string Title,
    string TournamentName,
    string Slug,
    LinkStatus Status,
    int ActiveCount,
    int? MaxRegistrations,
    DateTime ExpiresAtUtc,
    string TimeLeftText);

public sealed record DashboardRecentAudit(
    DateTime AtUtc,
    string Username,
    string Action,
    string EntityType,
    string? EntityId);

public sealed record DashboardViewModel(
    int TournamentCount,
    int ActiveLinkCount,
    int OpenLinkCount,
    int TotalRegistrations,
    int PendingCount,
    int ApprovedCount,
    int RejectedCount,
    int DuplicateJerseyCount,
    int ActiveStaffCount,
    int PurgedLinksNoticeCount,
    IReadOnlyList<DashboardBarItem> RoleBreakdown,
    IReadOnlyList<DashboardBarItem> StatusBreakdown,
    IReadOnlyList<DashboardLinkSummary> TopLinks,
    IReadOnlyList<DashboardRecentAudit> RecentActivity);
